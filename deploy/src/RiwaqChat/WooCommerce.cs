// WooCommerce (WordPress), the same idea as the Shopify and EasyOrders connections (the user, 2026-12-03):
//  * Connect: one click = the owner types the store's link, we check it runs WooCommerce, and send them to WooCommerce's own
//    approval page (/wc-auth/v1/authorize). WooCommerce then POSTs us a read/write REST key (callback) and we create the
//    webhooks ourselves. Or the owner makes a key by hand (WooCommerce > Settings > Advanced > REST API) and pastes both halves.
//  * Data: products, prices, options (variations), stock and the shipping zones' prices become one data part (SourceType
//    "woocommerce"). It refreshes on every product webhook, a little after every new order, and every few hours while the chat is used.
//  * Order tracking in the chat (lookup_order): the order number WooCommerce shows; details only when the phone / email matches, with the
//    invoice page and the parcel's tracking link when Sellybot has them (WooCommerce's own «view order» page needs the customer's login,
//    so it is never sent). The phone alone: OrdersByPhone (numbers and statuses only).
//  * Order confirmation on WhatsApp (WooConfirm below): 1 = a note on the order; 2 = the order is cancelled (WooCommerce puts the
//    stock back itself).
//  * The delivery-day message: WooCommerce has no "out for delivery" of its own, so the owner picks which of the store's statuses
//    means it (a shipping plugin's status); a status named like "out for delivery" is picked by itself.
// API: {store}/wp-json/wc/v3/... (or {store}/?rest_route=/wc/v3/... when the site has plain permalinks), HTTP Basic with the key.
// Docs: https://woocommerce.github.io/woocommerce-rest-api-docs/ . "WooTestAllowHttp" lets a local fake run over http (tests only).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public class WooException : Exception
    {
        public int Status; public string Raw, Code;
        public WooException(string message, int status = 0, string raw = null, string code = null) : base(message) { Status = status; Raw = raw; Code = code; }
        public bool NotFound { get { return Status == 404 && (Code ?? "").IndexOf("invalid_id", StringComparison.OrdinalIgnoreCase) >= 0 || (Code ?? "") == "woocommerce_rest_shop_order_invalid_id"; } }
        public bool BadKey { get { return Status == 401 || (Code ?? "").IndexOf("authentication", StringComparison.OrdinalIgnoreCase) >= 0 || (Code ?? "") == "woocommerce_rest_cannot_view"; } }
    }

    public static class WooCommerce
    {
        public const string SourceType = "woo";           // KnowledgeItems.SourceType is NVARCHAR(10)
        public const string Feature = "woocommerce";   // PlanGate feature
        public const string Src = "wc";                // the order source everywhere else (Crm, Stats, StoreEvents, Delivery, CarrierOuter)
        public const string ItemTitle = "داتا WooCommerce: المنتجات والأسعار والمخزون والشحن (بتتحدث تلقائيًا)";
        public static readonly TimeSpan RefreshEvery = TimeSpan.FromHours(6);
        const int PageSize = 100, MaxPages = 40, PerMinute = 90, MaxDescriptionChars = 1200, MaxVariable = 150, MaxZones = 20;
        public static readonly string[] Topics = { "order.created", "order.updated", "product.created", "product.updated", "product.deleted" };

        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) };
        static WooCommerce()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("Sellybot/1.0 (+https://sellybot.online)");
        }
        static bool AllowHttp { get { return Web.Setting("WooTestAllowHttp") == "1"; } }

        // Rest: "json" = /wp-json/..., "route" = /?rest_route=/...; Q: the key goes in the query string (hosts that drop the Authorization header)
        public class Creds { public int StoreId; public string Url, Key, Secret, Rest = "json"; public bool Q; }

        public static bool Connected(StoreInfo s) { return s != null && !string.IsNullOrEmpty(s.WooKey) && !string.IsNullOrEmpty(s.WooSecret) && !string.IsNullOrEmpty(s.WooUrl); }
        public static bool TrackingOn(StoreInfo s) { return Connected(s) && s.WooOrders; }

        public static Creds For(StoreInfo s)
        {
            if (!Connected(s)) return null;
            string key = Secrets.Unprotect(s.WooKey), secret = Secrets.Unprotect(s.WooSecret);
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(secret)) return null;
            var rest = s.WooRest ?? "json";
            return new Creds { StoreId = s.Id, Url = s.WooUrl, Key = key, Secret = secret, Rest = rest.StartsWith("route") ? "route" : "json", Q = rest.EndsWith("-q") };
        }
        public static string RestValue(Creds k) { return k.Rest + (k.Q ? "-q" : ""); }

        public static bool ValidKey(string key) { return key != null && Regex.IsMatch(key, @"^ck_[A-Za-z0-9]{20,80}$"); }
        public static bool ValidSecret(string secret) { return secret != null && Regex.IsMatch(secret, @"^cs_[A-Za-z0-9]{20,80}$"); }

        // ---------- the store's link: https://shop.com or https://site.com/shop (WordPress in a folder) ----------
        public static string NormalizeUrl(string input, out bool bad)
        {
            bad = false;
            if (string.IsNullOrWhiteSpace(input)) return null;
            string t = input.Trim();
            if (!Regex.IsMatch(t, "^https?://", RegexOptions.IgnoreCase)) t = "https://" + t;
            Uri u;
            if (!Uri.TryCreate(t, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http") || !u.Host.Contains(".") && u.Host != "localhost" && !AllowHttp)
            { bad = true; return null; }
            if (u.Scheme == "http" && !AllowHttp) t = "https://" + u.Authority + u.AbsolutePath;   // the key must never travel in the clear
            else t = u.Scheme + "://" + u.Authority + u.AbsolutePath;
            t = Regex.Replace(t, @"/(wp-admin|wp-json|shop|cart|checkout|my-account|product)(/.*)?$", "", RegexOptions.IgnoreCase).TrimEnd('/');
            t = Regex.Replace(t, @"/index\.php$", "", RegexOptions.IgnoreCase);
            return t.Length > 290 ? null : t;
        }

        // Is WooCommerce there? The site's REST index lists "wc/v3" among its namespaces. Returns "json" or "route".
        public static async Task<string> Detect(string url)
        {
            foreach (var rest in new[] { "json", "route" })
            {
                string u = rest == "json" ? url + "/wp-json/" : url + "/?rest_route=/";
                HttpResponseMessage resp;
                try { resp = await Http.GetAsync(u); }
                catch (Exception) { throw new WooException("مقدرناش نفتح " + url + ". اتأكد إن اللينك صح وإن الموقع شغال."); }
                using (resp)
                {
                    int code = (int)resp.StatusCode;
                    string text = await resp.Content.ReadAsStringAsync();
                    if (code >= 300 && code < 400 && rest == "json") continue;   // a redirect (another host, http/https): the query form next
                    if (LooksBlocked(code, text)) throw new WooException(BlockedText, code);
                    if (code != 200) continue;
                    try
                    {
                        using (var doc = JsonDocument.Parse(text))
                        {
                            JsonElement arr = default(JsonElement);
                            bool hasWp = doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("namespaces", out arr) && arr.ValueKind == JsonValueKind.Array;
                            if (!hasWp) continue;
                            if (arr.EnumerateArray().Any(x => x.ValueKind == JsonValueKind.String && x.GetString() == "wc/v3")) return rest;
                            throw new WooException("الموقع ده WordPress بس WooCommerce مش متفعّل عليه (أو نسخته قديمة). فعّل إضافة WooCommerce وجرّب تاني.");
                        }
                    }
                    catch (JsonException) { continue; }
                }
            }
            throw new WooException("مالقيناش WooCommerce على اللينك ده. اكتب لينك متجرك الأساسي (الصفحة الرئيسية)، ولو الموقع عليه حماية زي Cloudflare اسمح لـ Sellybot.");
        }

        const string BlockedText = "الموقع رافض طلبات Sellybot (غالبًا حماية زي Cloudflare أو Wordfence أو إعدادات الاستضافة). اسمح للـ REST API من إعدادات الحماية (wp-json)، أو كلّمنا ونساعدك.";
        static bool LooksBlocked(int code, string text)
        {
            if (code != 403 && code != 503 && code != 429 && code != 406) return false;
            var t = text ?? "";
            return t.IndexOf("<html", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("cloudflare", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("wordfence", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ---------- calls ----------
        static readonly ConcurrentDictionary<int, Queue<DateTime>> Calls = new ConcurrentDictionary<int, Queue<DateTime>>();
        static async Task Throttle(int storeId)
        {
            var q = Calls.GetOrAdd(storeId, _ => new Queue<DateTime>());
            for (int i = 0; i < 120; i++)
            {
                TimeSpan wait;
                lock (q)
                {
                    var now = DateTime.UtcNow;
                    while (q.Count > 0 && now - q.Peek() >= TimeSpan.FromMinutes(1)) q.Dequeue();
                    if (q.Count < PerMinute) { q.Enqueue(now); return; }
                    wait = q.Peek().AddMinutes(1) - now;
                }
                await Task.Delay(wait < TimeSpan.FromMilliseconds(250) ? TimeSpan.FromMilliseconds(250) : wait > TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : wait);
            }
            throw new WooException("متجرك مشغول دلوقتي، جرّب كمان دقيقة.", 429);
        }

        public class Resp { public JsonElement Root; public int Pages = 1; }

        static string Address(Creds k, string path)
        {
            // path: "/products?per_page=100" -> /wp-json/wc/v3/products?per_page=100  or  /?rest_route=/wc/v3/products&per_page=100
            string p = path, query = "";
            int qi = p.IndexOf('?'); if (qi >= 0) { query = p.Substring(qi + 1); p = p.Substring(0, qi); }
            if (k.Q) query = (query.Length > 0 ? query + "&" : "") + "consumer_key=" + Uri.EscapeDataString(k.Key) + "&consumer_secret=" + Uri.EscapeDataString(k.Secret);
            if (k.Rest == "route") return k.Url + "/?rest_route=" + Uri.EscapeDataString("/wc/v3" + p).Replace("%2F", "/") + (query.Length > 0 ? "&" + query : "");
            return k.Url + "/wp-json/wc/v3" + p + (query.Length > 0 ? "?" + query : "");
        }

        public static async Task<Resp> Call(Creds k, HttpMethod method, string path, object body = null)
        {
            for (int attempt = 0; ; attempt++)
            {
                await Throttle(k.StoreId);
                var req = new HttpRequestMessage(method, Address(k, path));
                if (!k.Q) req.Headers.TryAddWithoutValidation("Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(k.Key + ":" + k.Secret)));
                req.Headers.TryAddWithoutValidation("Accept", "application/json");
                if (body != null) req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
                HttpResponseMessage resp;
                try { resp = await Http.SendAsync(req); }
                catch (TaskCanceledException) { throw new WooException("متجرك اتأخر في الرد. جرّب تاني كمان شوية."); }
                catch (Exception ex) { Log.Error(ex); throw new WooException("مقدرناش نوصل لمتجرك دلوقتي. جرّب تاني كمان شوية."); }
                using (resp)
                {
                    int code = (int)resp.StatusCode;
                    string text = await resp.Content.ReadAsStringAsync();
                    if (code == 429 && attempt < 2) { await Task.Delay(TimeSpan.FromSeconds(20)); continue; }
                    if (code >= 500 && attempt < 1 && method == HttpMethod.Get) { await Task.Delay(TimeSpan.FromSeconds(2)); continue; }
                    if (code >= 300 && code < 400) throw new WooException("متجرك بيحوّل الطلبات لعنوان تاني (" + (resp.Headers.Location != null ? resp.Headers.Location.Host : "") + "). اكتب لينك المتجر زي ما بيفتح في المتصفح بالظبط.", code);
                    if (LooksBlocked(code, text)) throw new WooException(BlockedText, code);
                    JsonElement root = default(JsonElement);
                    try { using (var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "null" : text)) root = doc.RootElement.Clone(); }
                    catch (JsonException) { if (code >= 200 && code < 300) throw new WooException("متجرك رجّع رد مش مفهوم (مش JSON). غالبًا إضافة في الموقع بتغيّر الرد، أو الصفحة دي مش WooCommerce.", code); }
                    if (code >= 200 && code < 300)
                    {
                        int pages = 1; IEnumerable<string> h;
                        if (resp.Headers.TryGetValues("X-WP-TotalPages", out h)) int.TryParse(h.FirstOrDefault(), out pages);
                        return new Resp { Root = root, Pages = Math.Max(1, pages) };
                    }
                    string wcCode = Str(root, "code"), raw = Str(root, "message") ?? Cut(Regex.Replace(text ?? "", @"\s+", " ").Trim(), 200);
                    if (code != 404) Log.Error(new Exception("WooCommerce " + method + " " + Regex.Replace(path, @"\?.*$", "") + " -> " + code + " " + wcCode + ": " + raw));
                    throw new WooException(Friendly(code, wcCode, raw), code, raw, wcCode);
                }
            }
        }

        static string Friendly(int code, string wcCode, string raw)
        {
            var c = wcCode ?? "";
            if (c == "rest_no_route") return "متجرك مش لاقي عنوان الـ API ده. اتأكد إن WooCommerce متحدث ومتفعّل.";
            if (code == 401 || c.IndexOf("authentication", StringComparison.OrdinalIgnoreCase) >= 0 || c == "woocommerce_rest_cannot_view")
                return "المفتاح ده مش شغال. اتأكد إنك نسخت الـ Consumer key والـ Consumer secret كاملين، وإن المفتاح لسه موجود في WooCommerce (الإعدادات ← متقدم ← REST API).";
            if (code == 403 || c.IndexOf("cannot", StringComparison.OrdinalIgnoreCase) >= 0)
                return "المفتاح ده ناقصه صلاحية. اعمل مفتاح جديد في WooCommerce صلاحيته «قراءة/كتابة» (Read/Write)، ومن حساب أدمن.";
            if (code == 404) return "مالقيناش ده في متجرك.";
            if (code == 429) return "متجرك مشغول دلوقتي. جرّب كمان دقيقة.";
            return "متجرك رجّع خطأ (" + code + (string.IsNullOrEmpty(raw) ? "" : ": " + Cut(raw, 120)) + ").";
        }

        static List<JsonElement> Items(JsonElement r)
        {
            var list = new List<JsonElement>();
            if (r.ValueKind == JsonValueKind.Array) foreach (var x in r.EnumerateArray()) if (x.ValueKind == JsonValueKind.Object) list.Add(x);
            return list;
        }

        // The key works and may write (orders): read one order page, and try the query-string form when the host dropped the header.
        public static async Task Check(Creds k)
        {
            try { await Call(k, HttpMethod.Get, "/orders?per_page=1"); }
            catch (WooException ex) when (ex.BadKey && !k.Q && k.Url.StartsWith("https://"))
            {
                k.Q = true;   // Apache / CGI hosts drop "Authorization"; WooCommerce reads the key from the query string over HTTPS
                try { await Call(k, HttpMethod.Get, "/orders?per_page=1"); }
                catch (WooException) { k.Q = false; throw ex; }
            }
        }

        public static async Task<JsonElement> GetOrder(Creds k, string orderId) { return (await Call(k, HttpMethod.Get, "/orders/" + Uri.EscapeDataString(orderId))).Root; }
        public static async Task SetOrderStatus(Creds k, string orderId, string status) { await Call(k, HttpMethod.Put, "/orders/" + Uri.EscapeDataString(orderId), new { status }); }
        // a private note on the order in the owner's WooCommerce (best effort)
        public static async Task AddNote(Creds k, string orderId, string note)
        {
            try { await Call(k, HttpMethod.Post, "/orders/" + Uri.EscapeDataString(orderId) + "/notes", new { note, customer_note = false }); }
            catch (Exception ex) { if (!(ex is WooException)) Log.Error(ex); }
        }
        // a page of orders (newest first), for «زبايني» on linking
        public static Task<Resp> OrdersPage(Creds k, DateTime after, int page)
        {
            return Call(k, HttpMethod.Get, "/orders?per_page=100&orderby=date&order=desc&page=" + page + "&after=" + Uri.EscapeDataString(after.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)));
        }
        // every status the store has (its own and a shipping plugin's): [{slug, name}]
        public static async Task<List<KeyValuePair<string, string>>> Statuses(Creds k)
        {
            var list = new List<KeyValuePair<string, string>>();
            var r = await Call(k, HttpMethod.Get, "/reports/orders/totals");
            foreach (var x in Items(r.Root))
            {
                string slug = Str(x, "slug"), name = Str(x, "name");
                if (!string.IsNullOrEmpty(slug)) list.Add(new KeyValuePair<string, string>(slug, string.IsNullOrWhiteSpace(name) ? slug : name.Trim()));
            }
            return list;
        }

        // ---------- catalog ----------
        public class Sync { public string Text, Currency; public int Products; public List<StoreEvents.StockItem> Stocks = new List<StoreEvents.StockItem>(); }

        public static async Task<Sync> FetchCatalog(Creds k, CancellationToken ct)
        {
            var res = new Sync();
            try { var cur = await Call(k, HttpMethod.Get, "/data/currencies/current"); res.Currency = Cut(Str(cur.Root, "code"), 10); }
            catch (WooException ex) when (!ex.BadKey) { }
            string cur2 = CurText(res.Currency);

            var products = new List<JsonElement>();
            var seen = new HashSet<string>();
            for (int page = 1, pages = 1; page <= Math.Min(pages, MaxPages); page++)
            {
                ct.ThrowIfCancellationRequested();
                var r = await Call(k, HttpMethod.Get, "/products?status=publish&per_page=" + PageSize + "&page=" + page);
                pages = r.Pages;
                int fresh = 0;
                foreach (var p in Items(r.Root)) { string id = Str(p, "id"); if (id != null && seen.Add(id)) { products.Add(p); fresh++; } }
                if (fresh == 0) break;
            }

            var sb = new StringBuilder();
            int variable = 0;
            foreach (var p in products)
            {
                ct.ThrowIfCancellationRequested();
                if (Str(p, "catalog_visibility") == "hidden") continue;
                List<JsonElement> vars = null;
                if (Str(p, "type") == "variable" && Arr(p, "variations").Count + Ids(p, "variations").Count > 0 && variable++ < MaxVariable)
                {
                    try { vars = Items((await Call(k, HttpMethod.Get, "/products/" + Str(p, "id") + "/variations?per_page=100")).Root); }
                    catch (WooException ex) when (!ex.BadKey) { vars = null; }
                }
                if (AppendProduct(sb, p, vars, cur2, res.Stocks)) res.Products++;
            }

            string ship = null;
            try { ship = await ShippingText(k, cur2); } catch (WooException ex) when (!ex.BadKey) { }

            var all = new StringBuilder("دي داتا المتجر على WooCommerce. بتتحدث تلقائيًا من WooCommerce نفسه، والكميات اللي فيها هي المتاح في المخزن.");
            all.Append("\nموقع المتجر: ").Append(k.Url);
            all.Append("\nعدد المنتجات: ").Append(res.Products);
            if (!string.IsNullOrEmpty(ship)) all.Append("\n\n# الشحن (من إعدادات الشحن في WooCommerce)").Append(ship);
            if (sb.Length > 0) all.Append("\n\n# المنتجات").Append(sb);
            res.Text = all.ToString();
            if (res.Text.Length > KnowledgeHandler.MaxItemChars) res.Text = res.Text.Substring(0, KnowledgeHandler.MaxItemChars);
            return res;
        }

        static List<string> Ids(JsonElement e, string name)
        {
            JsonElement v; var list = new List<string>();
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out v) && v.ValueKind == JsonValueKind.Array)
                foreach (var x in v.EnumerateArray()) if (x.ValueKind == JsonValueKind.Number) list.Add(x.GetRawText());
            return list;
        }

        static bool AppendProduct(StringBuilder sb, JsonElement p, List<JsonElement> vars, string cur, List<StoreEvents.StockItem> stocks)
        {
            string name = Plain(Str(p, "name"));
            if (string.IsNullOrWhiteSpace(name)) return false;
            sb.Append("\n\n## ").Append(name);
            var cats = Arr(p, "categories").Select(x => Plain(Str(x, "name"))).Where(x => !string.IsNullOrWhiteSpace(x) && x != "Uncategorized" && x != "غير مصنف").Take(8).ToList();
            if (cats.Count > 0) sb.Append("\nالتصنيف: ").Append(string.Join("، ", cats));
            string sku = Str(p, "sku"); if (!string.IsNullOrWhiteSpace(sku)) sb.Append("\nالكود: ").Append(sku.Trim());
            string pid = Str(p, "id") ?? name;
            Action<string, string, decimal?, bool> mark = (key, label, q, managed) =>
            {
                if (stocks != null && managed && q.HasValue)
                    stocks.Add(new StoreEvents.StockItem { Key = key, Name = name + (string.IsNullOrEmpty(label) ? "" : " (" + label + ")"), Qty = (int)Math.Max(-1000000m, Math.Min(1000000m, Math.Floor(q.Value))) });
            };
            bool pManaged = Bool(p, "manage_stock");

            // the options the customer picks from (size, color...)
            var opts = Arr(p, "attributes").Where(a => Bool(a, "visible") || Bool(a, "variation"))
                .Select(a => new { n = Plain(Str(a, "name")), v = StrList(a, "options").Select(Plain).Where(x => x.Length > 0).ToList() })
                .Where(a => !string.IsNullOrEmpty(a.n) && a.v.Count > 0).ToList();
            if (opts.Count > 0) sb.Append("\nالاختيارات: ").Append(string.Join(" · ", opts.Select(a => a.n + ": " + string.Join(" / ", a.v))));

            string type = Str(p, "type");
            if (vars != null && vars.Count > 0)
            {
                var lines = new List<string>();
                foreach (var v in vars.Take(100))
                {
                    var parts = Arr(v, "attributes").Select(a => (Plain(Str(a, "name")) + " " + Plain(Str(a, "option"))).Trim()).Where(x => x.Length > 0).ToList();
                    string label = parts.Count > 0 ? string.Join("، ", parts) : "اختيار";
                    bool managed = Bool(v, "manage_stock") || (Str(v, "manage_stock") == "parent" && pManaged);
                    decimal? qty = Num(v, "stock_quantity") ?? (Str(v, "manage_stock") == "parent" ? Num(p, "stock_quantity") : null);
                    lines.Add(label + ": السعر " + PriceText(v, cur) + " · " + StockText(Str(v, "stock_status"), managed, qty));
                    mark(pid + "|" + (Str(v, "id") ?? label), label, qty, managed);
                }
                sb.Append("\n- ").Append(string.Join("\n- ", lines));
            }
            else
            {
                sb.Append("\nالسعر ").Append(PriceText(p, cur)).Append(" · ").Append(StockText(Str(p, "stock_status"), pManaged, Num(p, "stock_quantity")));
                mark(pid, null, Num(p, "stock_quantity"), pManaged);
            }
            if (type == "external") sb.Append("\nالمنتج ده بيتطلب من موقع تاني (لينك برّه المتجر).");
            string shortD = Shopify.HtmlToText(Str(p, "short_description")), desc = Shopify.HtmlToText(Str(p, "description"));
            string d = shortD.Length > 0 && desc.IndexOf(shortD, StringComparison.Ordinal) < 0 ? shortD + (desc.Length > 0 ? "\n" + desc : "") : (desc.Length > 0 ? desc : shortD);
            if (d.Length > MaxDescriptionChars) d = d.Substring(0, MaxDescriptionChars) + " …";
            if (d.Length > 0) sb.Append("\nالوصف: ").Append(d);
            string link = Str(p, "permalink");
            if (!string.IsNullOrWhiteSpace(link)) sb.Append("\nاللينك: ").Append(link.Trim());
            return true;
        }

        // "price" is what it sells at; "regular_price" the price before a sale
        static string PriceText(JsonElement v, string cur)
        {
            decimal? price = Num(v, "price"), regular = Num(v, "regular_price"), sale = Num(v, "sale_price");
            decimal? now = sale > 0 ? sale : price;
            if (now == null || now <= 0) return regular > 0 ? Money(regular, cur) : "مش محدد";
            if (regular > 0 && now < regular) return Money(now, cur) + " (بدل " + Money(regular, cur) + ")";
            return Money(now, cur);
        }

        static string StockText(string status, bool managed, decimal? qty)
        {
            if (status == "outofstock") return "خلصان";
            if (status == "onbackorder") return "متاح بالطلب";
            if (managed && qty.HasValue) return qty.Value <= 0 ? "متاح بالطلب" : "متاح (فاضل " + qty.Value.ToString("0", CultureInfo.InvariantCulture) + ")";
            return "متاح";
        }

        // the shipping zones' prices: "- القاهرة والجيزة: شحن ثابت 50 ج.م · شحن مجاني (من 1,000 ج.م)"
        static async Task<string> ShippingText(Creds k, string cur)
        {
            var zones = Items((await Call(k, HttpMethod.Get, "/shipping/zones")).Root).Take(MaxZones).ToList();
            var sb = new StringBuilder();
            foreach (var z in zones)
            {
                string zid = Str(z, "id"), zn = Plain(Str(z, "name"));
                if (zid == null) continue;
                var ms = new List<string>();
                foreach (var m in Items((await Call(k, HttpMethod.Get, "/shipping/zones/" + zid + "/methods")).Root))
                {
                    if (!Bool(m, "enabled")) continue;
                    string kind = Str(m, "method_id"), title = Plain(Str(m, "title")) ?? kind;
                    JsonElement set; var settings = m.TryGetProperty("settings", out set) && set.ValueKind == JsonValueKind.Object ? set : default(JsonElement);
                    Func<string, string> sv = n => { JsonElement o; return settings.ValueKind == JsonValueKind.Object && settings.TryGetProperty(n, out o) ? Str(o, "value") : null; };
                    if (kind == "flat_rate")
                    {
                        string cost = (sv("cost") ?? "").Trim(); decimal c;
                        ms.Add(title + " " + (decimal.TryParse(cost, NumberStyles.Any, CultureInfo.InvariantCulture, out c) ? (c == 0 ? "ببلاش" : Money(c, cur)) : cost.Length > 0 ? "(" + Cut(cost, 40) + ")" : ""));
                    }
                    else if (kind == "free_shipping")
                    {
                        decimal min; string mn = sv("min_amount");
                        ms.Add(title + (decimal.TryParse(mn ?? "", NumberStyles.Any, CultureInfo.InvariantCulture, out min) && min > 0 ? " (لو الطلب " + Money(min, cur) + " أو أكتر)" : ""));
                    }
                    else if (kind == "local_pickup" || kind == "pickup_location") ms.Add(title + " (استلام من المكان)");
                    else ms.Add(title);
                }
                if (ms.Count == 0) continue;
                string place = string.IsNullOrWhiteSpace(zn) || zid == "0" ? "باقي الأماكن" : zn;
                sb.Append("\n- ").Append(place).Append(": ").Append(string.Join(" · ", ms.Select(x => x.Trim())));
            }
            return sb.ToString();
        }

        // «بلّغني لما يرجع» (Restock.cs): every product / variation and whether it can be ordered now
        public class StockItem { public string Id, VariantId, Name, Variant, Url; public bool Available; }
        public static async Task<List<StockItem>> StockList(Creds k)
        {
            var list = new List<StockItem>();
            int variable = 0;
            for (int page = 1, pages = 1; page <= Math.Min(pages, MaxPages); page++)
            {
                var r = await Call(k, HttpMethod.Get, "/products?status=publish&per_page=" + PageSize + "&page=" + page);
                pages = r.Pages;
                var ps = Items(r.Root);
                if (ps.Count == 0) break;
                foreach (var p in ps)
                {
                    string id = Str(p, "id"), name = Plain(Str(p, "name")), url = Str(p, "permalink");
                    if (id == null || string.IsNullOrEmpty(name)) continue;
                    if (Str(p, "type") == "variable" && variable++ < MaxVariable)
                    {
                        List<JsonElement> vars;
                        try { vars = Items((await Call(k, HttpMethod.Get, "/products/" + id + "/variations?per_page=100")).Root); } catch (WooException) { vars = new List<JsonElement>(); }
                        foreach (var v in vars)
                        {
                            string label = string.Join(" / ", Arr(v, "attributes").Select(a => Plain(Str(a, "option"))).Where(x => x.Length > 0));
                            list.Add(new StockItem { Id = id, VariantId = Str(v, "id") ?? label, Name = name, Variant = label, Url = url, Available = Str(v, "stock_status") != "outofstock" });
                        }
                        if (vars.Count > 0) continue;
                    }
                    list.Add(new StockItem { Id = id, Name = name, Url = url, Available = Str(p, "stock_status") != "outofstock" });
                }
            }
            return list;
        }

        // ---------- save ----------
        public static string Save(SqlConnection c, int storeId, Sync r, string fileName)
        {
            int? existing = null;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.KnowledgeItems WHERE StoreId=@s AND SourceType=@t", "@s", storeId, "@t", SourceType))
            {
                var v = cmd.ExecuteScalar();
                if (v != null && v != DBNull.Value) existing = (int)v;
            }
            var err = KnowledgeHandler.CheckSize(c, storeId, existing ?? 0, r.Text);
            if (err != null) return err;
            var room = Storage.CheckRoom(c, r.Text.Length);
            if (room != null) return room;
            if (existing == null) KnowledgeHandler.Insert(c, storeId, ItemTitle, SourceType, fileName, r.Text);
            else
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.KnowledgeItems SET Title=@ti, FileName=@f, Content=@c, UpdatedAt=SYSUTCDATETIME() WHERE Id=@id",
                    "@ti", ItemTitle, "@f", fileName, "@c", r.Text, "@id", existing.Value)) cmd.ExecuteNonQuery();
                Db.BumpVersion(c, storeId);
            }
            SetStatus(c, storeId, true, r.Products + " منتج");
            if (!string.IsNullOrEmpty(r.Currency))
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooCurrency=@cu WHERE Id=@s", "@cu", r.Currency, "@s", storeId)) cmd.ExecuteNonQuery();
            return null;
        }

        public static string FileName(string url) { return string.IsNullOrEmpty(url) ? "WooCommerce" : Regex.Replace(url, "^https?://", ""); }

        public static void SetStatus(SqlConnection c, int storeId, bool synced, string status)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooStatus=@st" + (synced ? ", WooSyncedAt=SYSUTCDATETIME()" : "") + " WHERE Id=@s",
                "@st", (object)Cut(status, 400) ?? DBNull.Value, "@s", storeId)) cmd.ExecuteNonQuery();
        }

        // ---------- the webhooks: ours on the store (made by us, with our secret) ----------
        public static string HookUrl(string origin, StoreInfo s) { return origin + "/api/woocommerce-webhook.ashx?store=" + s.Slug; }

        public static async Task<string> SetupHooks(SqlConnection c, StoreInfo s, Creds k, string origin)
        {
            string secret = HookKey(c, s), url = HookUrl(origin, s);
            await DropHooks(k, s, origin, null);
            var ids = new List<string>();
            foreach (var topic in Topics)
            {
                var r = await Call(k, HttpMethod.Post, "/webhooks", new Dictionary<string, object> {
                    { "name", "Sellybot · " + topic }, { "topic", topic }, { "delivery_url", url }, { "secret", secret }, { "status", "active" } });
                var id = Str(r.Root, "id"); if (id != null) ids.Add(id);
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooHookIds=@i WHERE Id=@s", "@i", Cut(string.Join(",", ids), 200), "@s", s.Id)) cmd.ExecuteNonQuery();
            return null;
        }

        // the store is being deleted (StoreWipe): the saved ones only
        public static async Task DropSaved(Creds k, string savedIds)
        {
            foreach (var id in (savedIds ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                try { await Call(k, HttpMethod.Delete, "/webhooks/" + id + "?force=true"); } catch (WooException) { }
        }

        // ours: the ones we saved, and any other pointing at this store's link (an older connection)
        static async Task DropHooks(Creds k, StoreInfo s, string origin, string savedIds)
        {
            var ids = new HashSet<string>((savedIds ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            try
            {
                var r = await Call(k, HttpMethod.Get, "/webhooks?per_page=100&search=Sellybot");
                string mine = HookUrl(origin, s);
                foreach (var h in Items(r.Root))
                    if (string.Equals(Str(h, "delivery_url"), mine, StringComparison.OrdinalIgnoreCase) && Str(h, "id") != null) ids.Add(Str(h, "id"));
            }
            catch (WooException ex) when (!ex.BadKey) { }
            foreach (var id in ids)
            {
                try { await Call(k, HttpMethod.Delete, "/webhooks/" + id + "?force=true"); }
                catch (WooException) { }
            }
        }

        // the webhooks' secret, and (hashed) the key in the one-click callback link
        public static string HookKey(SqlConnection c, StoreInfo s)
        {
            if (!string.IsNullOrEmpty(s.WooHookKey)) return s.WooHookKey;
            var b = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            string k = B64Url(b);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooHookKey=@k WHERE Id=@s AND WooHookKey IS NULL", "@k", k, "@s", s.Id))
                if (cmd.ExecuteNonQuery() == 0) k = Db.StoreById(c, s.Id).WooHookKey ?? k;
            s.WooHookKey = k;
            return k;
        }
        static string CallbackKey(string hookKey)
        {
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes("woocommerce-callback|" + (Web.Setting("AuthSecret") ?? ""))))
                return B64Url(h.ComputeHash(Encoding.UTF8.GetBytes(hookKey ?? ""))).Substring(0, 24);
        }
        public static bool CallbackOk(StoreInfo s, string key) { return s != null && !string.IsNullOrEmpty(s.WooHookKey) && SameText(CallbackKey(s.WooHookKey), key); }
        // WooCommerce signs every delivery: base64(HMAC-SHA256(body, secret)) in X-WC-Webhook-Signature
        public static bool SignatureOk(StoreInfo s, byte[] body, string signature)
        {
            if (s == null || string.IsNullOrEmpty(s.WooHookKey) || string.IsNullOrEmpty(signature)) return false;
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(s.WooHookKey)))
                return SameText(Convert.ToBase64String(h.ComputeHash(body)), signature.Trim());
        }

        public static string Origin(HttpRequest req) { return EasyOrders.Origin(req); }
        static string CallbackUrl(string origin, StoreInfo s, string key) { return origin + "/api/woocommerce.ashx?action=callback&store=" + s.Slug + "&key=" + CallbackKey(key); }

        // WooCommerce's own approval page: the owner logs in to their WordPress and presses «Approve»; the key comes to callback_url
        public static string InstallUrl(string origin, StoreInfo s, string key, string storeUrl, string rest)
        {
            Func<string, string> E = Uri.EscapeDataString;
            string q = "app_name=" + E("Sellybot") + "&scope=read_write&user_id=" + E(s.Slug) +
                       "&return_url=" + E(origin + "/dashboard.html?woo=1#woocommerce") + "&callback_url=" + E(CallbackUrl(origin, s, key));
            return rest == "route" ? storeUrl + "/?wc-auth-version=1&wc-auth-route=authorize&" + q : storeUrl + "/wc-auth/v1/authorize?" + q;
        }

        public static async Task Disconnect(SqlConnection c, StoreInfo s, string origin)
        {
            var k = For(s);
            if (k != null) { try { await DropHooks(k, s, origin, s.WooHookIds); } catch (Exception ex) { if (!(ex is WooException)) Log.Error(ex); } }
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.KnowledgeItems WHERE StoreId=@s AND SourceType=@t", "@s", s.Id, "@t", SourceType)) cmd.ExecuteNonQuery();
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET WooKey=NULL, WooSecret=NULL, WooMode=NULL, WooRest=NULL, WooUrl=NULL, WooStatus=NULL, WooSyncedAt=NULL,
                WooOrders=0, WooOcOn=0, WooDnOn=0, WooDnStatus=NULL, WooHookKey=NULL, WooHookAt=NULL, WooHookIds=NULL, WooCurrency=NULL WHERE Id=@s", "@s", s.Id)) cmd.ExecuteNonQuery();
            Db.BumpVersion(c, s.Id);
        }

        // ---------- refresh ----------
        static readonly ConcurrentDictionary<int, bool> Running = new ConcurrentDictionary<int, bool>();
        static readonly ConcurrentDictionary<int, bool> Pending = new ConcurrentDictionary<int, bool>();

        public static void RefreshIfOld(StoreInfo s)
        {
            if (!Connected(s)) return;
            if (s.WooSyncedAt.HasValue && DateTime.UtcNow - s.WooSyncedAt.Value < RefreshEvery) return;
            int id = s.Id;
            HostingEnvironment.QueueBackgroundWorkItem(ct => SyncNow(id, ct));
        }

        public static void QueueResync(int storeId, int seconds = 90)
        {
            if (!Pending.TryAdd(storeId, true)) return;
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try { await Task.Delay(TimeSpan.FromSeconds(seconds), ct); }
                catch { }
                finally { bool x; Pending.TryRemove(storeId, out x); }
                await SyncNow(storeId, ct);
            });
        }

        public static async Task SyncNow(int storeId, CancellationToken ct)
        {
            if (!Running.TryAdd(storeId, true)) return;
            try
            {
                StoreInfo s;
                using (var c = Db.Open()) s = Db.StoreById(c, storeId);
                var k = For(s);
                if (k == null) return;
                Sync r;
                try { r = await FetchCatalog(k, ct); }
                catch (WooException ex) { using (var c = Db.Open()) SetStatus(c, storeId, true, "⚠️ آخر تحديث تلقائي فشل: " + ex.Message); return; }
                using (var c = Db.Open())
                {
                    var now = Db.StoreById(c, storeId);
                    if (!Connected(now)) return;
                    var err = Save(c, storeId, r, FileName(now.WooUrl));
                    if (err != null) SetStatus(c, storeId, true, "⚠️ " + err);
                    else StoreEvents.Stock(c, storeId, Src, r.Stocks, 3, true);
                    // the chat bubble may open on the store itself: its link (and the www twin) in the domains, now that its key has
                    // worked there. The one-click link, every 6 hours, and stores linked before this get it here.
                    if (k.Url == now.WooUrl) EasyOrders.AddOrigin(c, storeId, now.WooUrl);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex);
                try { using (var c = Db.Open()) SetStatus(c, storeId, true, "⚠️ آخر تحديث تلقائي فشل: متجرك ماكانش متاح"); } catch { }
            }
            finally { bool x; Running.TryRemove(storeId, out x); }
        }

        // after the key arrives (one click or pasted): our webhooks, the catalog, and the last 60 days' orders into «زبايني»
        public static void QueueSetup(int storeId, string origin)
        {
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try
                {
                    StoreInfo s; Creds k;
                    using (var c = Db.Open()) { s = Db.StoreById(c, storeId); k = For(s); }
                    if (k == null) return;
                    string hookErr = null;
                    try { using (var c = Db.Open()) await SetupHooks(c, s, k, origin); }
                    catch (WooException ex) { hookErr = ex.Message; }
                    await SyncNow(storeId, ct);
                    if (hookErr != null) using (var c = Db.Open()) SetStatus(c, storeId, false, "⚠️ المنتجات اتسحبت، بس مقدرناش نعمل الـ Webhooks: " + hookErr);
                    await Backfill(storeId, ct);
                }
                catch (Exception ex) { Log.Error(ex); }
            });
        }

        public static async Task Backfill(int storeId, CancellationToken ct)
        {
            StoreInfo s; Creds k;
            using (var c = Db.Open()) { s = Db.StoreById(c, storeId); k = For(s); }
            if (k == null) return;
            var after = DateTime.UtcNow.AddDays(-60);
            for (int page = 1, pages = 1; page <= Math.Min(pages, 8); page++)
            {
                ct.ThrowIfCancellationRequested();
                Resp r;
                try { r = await OrdersPage(k, after, page); } catch (WooException) { return; }
                pages = r.Pages;
                var os = Items(r.Root);
                if (os.Count == 0) break;
                using (var c = Db.Open()) foreach (var o in os) { try { Crm.FromWoo(c, s, o); } catch (Exception ex) { Log.Error(ex); } }
            }
        }

        // ---------- order tracking ("where is my order?") ----------
        public static async Task<string> LookupOrder(StoreInfo s, string ip, string orderNumber, string contact, bool countAttempt = true)
        {
            const string NoMatch = "البيانات دي مش مطابقة لأي أوردر. ماتقولش أي تفاصيل عن أي أوردر. اطلب من الزبون بلطف يتأكد من رقم الأوردر ورقم الموبايل أو الإيميل اللي طلب بيه. لو المشكلة فضلت، ماتقولش إن مالوش أوردر (ممكن يكون اتسجّل بإيد صاحب المتجر)، واعمل زي ما مكتوب في «خدمة الزباين».";
            var k = For(s);
            if (k == null || !s.WooOrders) return "تتبع الأوردرات مش متاح في المتجر ده. انصح الزبون يكلّم المتجر مباشرة.";
            var blocked = countAttempt ? ShopifyAdmin.LookupBlocked(s.Id, ip) : null;
            if (blocked != null) return blocked;
            string num = Regex.Replace(ShopifyAdmin.ToLatinDigits(orderNumber ?? ""), @"\D", "");
            string want = (contact ?? "").Trim();
            if (num.Length == 0 || num.Length > 12 || want.Length < 5) return "محتاج رقم الأوردر (الرقم اللي ظهر للزبون لما طلب) ورقم الموبايل أو الإيميل اللي الطلب اتعمل بيه. اطلبهم من الزبون.";

            JsonElement o = default(JsonElement);
            try { o = await FindByNumber(k, num); }
            catch (WooException ex) when (!ex.BadKey) { return "مقدرناش نوصل لبيانات الأوردرات دلوقتي. اعتذر للزبون وانصحه يجرّب كمان شوية أو يكلّم المتجر."; }
            catch (WooException) { return "مقدرناش نوصل لبيانات الأوردرات دلوقتي. اعتذر للزبون وانصحه يجرّب كمان شوية أو يكلّم المتجر."; }
            if (o.ValueKind != JsonValueKind.Object) return NoMatch;
            JsonElement bill, shipTo;
            o.TryGetProperty("billing", out bill); o.TryGetProperty("shipping", out shipTo);
            if (!ShopifyAdmin.ContactMatches(want, Str(bill, "email"), new[] { Str(bill, "phone"), Str(shipTo, "phone") })) return NoMatch;

            var sb = new StringBuilder("البيانات مطابقة. ده الأوردر #").Append(Str(o, "number") ?? num);
            var created = EasyOrders.Date(Str(o, "date_created_gmt") ?? Str(o, "date_created")); if (created != null) sb.Append(" (اتعمل يوم ").Append(created).Append(")");
            sb.Append(":\n- الحالة: ").Append(StatusText(Str(o, "status")));
            sb.Append("\n- الدفع: ").Append(PayText(o));
            var items = ItemLines(o);
            if (items.Count > 0) sb.Append("\n- المنتجات: ").Append(string.Join("، ", items));
            string cur = CurText(Str(o, "currency"));
            var total = Num(o, "total");
            if (total != null) sb.Append("\n- الإجمالي: ").Append(Money(total, cur)).Append(Num(o, "shipping_total") > 0 ? " (منه " + Money(Num(o, "shipping_total"), cur) + " شحن)" : "");
            sb.Append(OrderTracking.Links(s.Id, Src, Str(o, "id")));
            sb.Append("\nقول للزبون الحالة دي بكلام بسيط، ولو فيه لينك ابعته زي ما هو. ماتذكرش العنوان ولا أي حاجة مش مكتوبة هنا.");
            return sb.ToString();
        }

        // the phone alone: WooCommerce's order search (it reads the billing / shipping address, phone included), checked here digit by
        // digit; nothing there (a phone typed with spaces), the last 50 orders
        public static async Task<List<OrderTracking.Found>> OrdersByPhone(StoreInfo s, string phone)
        {
            var k = For(s); var list = new List<OrderTracking.Found>();
            if (k == null) return list;
            string d = Regex.Replace(phone ?? "", @"\D", ""); string tail = d.Length > 9 ? d.Substring(d.Length - 9) : d;
            Func<JsonElement, bool> his = o => { JsonElement b, sh; o.TryGetProperty("billing", out b); o.TryGetProperty("shipping", out sh); return Str(o, "status") != "checkout-draft" && ShopifyAdmin.ContactMatches(d, null, new[] { Str(b, "phone"), Str(sh, "phone") }); };
            var hits = Items((await Call(k, HttpMethod.Get, "/orders?per_page=20&orderby=date&order=desc&search=" + Uri.EscapeDataString(tail))).Root).Where(his).ToList();
            if (hits.Count == 0) hits = Items((await Call(k, HttpMethod.Get, "/orders?per_page=50&orderby=date&order=desc")).Root).Where(his).ToList();
            foreach (var o in hits.Take(5))
            {
                DateTime at; bool has = DateTime.TryParse(Str(o, "date_created_gmt") ?? Str(o, "date_created") ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at);
                list.Add(new OrderTracking.Found { Sys = Src, No = "#" + (Str(o, "number") ?? Str(o, "id")), Status = StatusText(Str(o, "status")), At = has ? at : (DateTime?)null });
            }
            return list;
        }

        // the number the customer saw: usually the order's id; with an order-number plugin it isn't, so search
        public static async Task<JsonElement> FindByNumber(Creds k, string num)
        {
            try
            {
                var o = await GetOrder(k, num);
                if (o.ValueKind == JsonValueKind.Object && (Str(o, "number") ?? num) == num) return o;
            }
            catch (WooException ex) when (ex.Status == 404 || ex.Status == 400) { }
            var r = await Call(k, HttpMethod.Get, "/orders?per_page=10&search=" + Uri.EscapeDataString(num));
            return Items(r.Root).FirstOrDefault(x => Str(x, "number") == num);
        }

        public static string StatusText(string v)
        {
            switch (v)
            {
                case "pending": return "مستني الدفع";
                case "processing": return "بيتجهز";
                case "on-hold": return "مستني التأكيد";
                case "completed": return "اكتمل";
                case "cancelled": return "اتلغى";
                case "refunded": return "الفلوس اترجعت";
                case "failed": return "الدفع مانجحش";
                case "checkout-draft": return "لسه ماكملش الطلب";
                default:
                    if (string.IsNullOrEmpty(v)) return "مش معروفة";
                    if (IsOutForDelivery(v)) return "خرج مع شركة الشحن للتوصيل";
                    if (Regex.IsMatch(v, "shipped|shipping|courier", RegexOptions.IgnoreCase)) return "اتشحن";
                    if (Regex.IsMatch(v, "deliver", RegexOptions.IgnoreCase)) return "اتسلّم";
                    if (Regex.IsMatch(v, "return|rto", RegexOptions.IgnoreCase)) return "راجع";
                    return v.Replace('-', ' ');
            }
        }
        public static bool IsOutForDelivery(string slug) { return slug != null && Regex.IsMatch(slug, @"out[-_ ]?for[-_ ]?deliver|in[-_ ]?delivery|with[-_ ]?courier|delivering|on[-_ ]?the[-_ ]?way", RegexOptions.IgnoreCase); }

        public static bool IsCod(JsonElement o) { var m = Str(o, "payment_method") ?? ""; return m == "cod" || EasyOrders.IsCod(Str(o, "payment_method_title")); }
        static string PayText(JsonElement o) { if (IsCod(o)) return "كاش عند الاستلام"; var t = Plain(Str(o, "payment_method_title")); return string.IsNullOrEmpty(t) ? "مش محدد" : t; }

        // "تيشيرت (المقاس: L) × 2"
        public static List<string> ItemLines(JsonElement o)
        {
            var list = new List<string>();
            foreach (var li in Arr(o, "line_items").Take(15))
            {
                string title = Plain(Str(li, "name")); if (string.IsNullOrWhiteSpace(title)) title = "منتج";
                var props = Arr(li, "meta_data").Where(m => !(Str(m, "key") ?? "").StartsWith("_"))
                    .Select(m => (Plain(Str(m, "display_key") ?? Str(m, "key")) + ": " + Plain(Str(m, "display_value") ?? Str(m, "value"))).Trim(' ', ':'))
                    .Where(x => x.Length > 0 && x.Length < 80).Take(4).ToList();
                if (props.Count > 0 && title.Contains(" - ")) props.Clear();   // WooCommerce already wrote the options into the name ("تيشيرت - L")
                var q = Num(li, "quantity") ?? 1;
                list.Add(title + (props.Count > 0 ? " (" + string.Join("، ", props) + ")" : "") + (q > 1 ? " × " + q.ToString("0", CultureInfo.InvariantCulture) : ""));
            }
            return list;
        }

        // ---------- the dashboard ----------
        public static Dictionary<string, object> Describe(SqlConnection c, StoreInfo s)
        {
            var ctx = HttpContext.Current;
            string origin = Origin(ctx != null ? ctx.Request : null);
            bool on = Connected(s);
            bool wa = !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber);
            return new Dictionary<string, object> {
                { "connected", on }, { "mode", s.WooMode ?? "" }, { "url", s.WooUrl ?? "" }, { "status", s.WooStatus ?? "" },
                { "syncedAt", Iso(s.WooSyncedAt) }, { "hookAt", Iso(s.WooHookAt) }, { "hooks", !string.IsNullOrEmpty(s.WooHookIds) }, { "orders", s.WooOrders },
                { "currency", s.WooCurrency ?? "" },
                { "confirm", new Dictionary<string, object> {
                    { "on", s.WooOcOn }, { "scope", s.WooOcScope ?? "all" }, { "whatsapp", wa },
                    { "follow", Followup.Json(c, s, "WooConfirms") },
                    { "recent", on ? (object)WooConfirm.Recent(c, s.Id, s) : new object[0] } } },
                { "delivery", new Dictionary<string, object> {
                    { "on", s.WooDnOn }, { "status", s.WooDnStatus ?? "" }, { "whatsapp", wa },
                    { "recent", on && s.WooDnOn ? (object)Delivery.Recent(c, s.Id, Src) : new object[0] } } } };
        }

        // ---------- helpers ----------
        internal static string Str(JsonElement e, string name) { return EasyOrders.Str(e, name); }
        internal static decimal? Num(JsonElement e, string name) { return EasyOrders.Num(e, name); }
        internal static bool Bool(JsonElement e, string name) { return EasyOrders.Bool(e, name); }
        internal static List<JsonElement> Arr(JsonElement e, string name) { return EasyOrders.Arr(e, name); }
        static List<string> StrList(JsonElement e, string name)
        {
            JsonElement v; var list = new List<string>();
            if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out v) && v.ValueKind == JsonValueKind.Array)
                foreach (var x in v.EnumerateArray()) if (x.ValueKind == JsonValueKind.String) list.Add(x.GetString());
            return list;
        }
        internal static string Money(decimal? n, string cur) { return EasyOrders.Money(n, cur); }
        internal static string Cut(string s, int n) { return EasyOrders.Cut(s, n); }
        // WooCommerce sends names HTML-escaped ("Shirt &amp; Pants")
        internal static string Plain(string s) { return s == null ? "" : WebUtility.HtmlDecode(Regex.Replace(s, "<[^>]+>", "")).Trim(); }
        public static string CurText(string code)
        {
            switch ((code ?? "").ToUpperInvariant())
            {
                case "": return null;
                case "EGP": return "ج.م";
                case "SAR": return "ر.س";
                case "AED": return "د.إ";
                case "KWD": return "د.ك";
                default: return code.ToUpperInvariant();
            }
        }
        static string Iso(DateTime? d) { return d.HasValue ? d.Value.ToString("o") : ""; }
        static string B64Url(byte[] b) { return Convert.ToBase64String(b).Replace('+', '-').Replace('/', '_').TrimEnd('='); }
        static bool SameText(string a, string b) { return a != null && b != null && Secrets.Same(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b)); }
    }
    // ---------- order confirmation on WhatsApp (WooCommerce) ----------
    // A new order (order.created, or order.updated when it only now became an order to confirm: paid, or out of the checkout draft)
    // -> a WhatsApp message from the store's number. The webhook's body is signed with our own secret, so it is the order as it is.
    // The answer "1"/"2" (ConfirmAnswers in OrderConfirm.cs, key "wc") adds a note, or cancels the order (WooCommerce puts the stock back).
    public static class WooConfirm
    {
        const int AnswerDays = 7;
        static readonly string[] Open = { "pending", "processing", "on-hold" };

        // is this order one to ask about now? (not a checkout draft; an online payment that hasn't come yet waits for order.updated)
        public static bool Ready(JsonElement o)
        {
            string st = WooCommerce.Str(o, "status");
            if (st == "checkout-draft" || st == null) return false;
            if (st == "pending" && !WooCommerce.IsCod(o)) return false;
            return true;
        }

        public static void Queue(int storeId, JsonElement o)
        {
            HostingEnvironment.QueueBackgroundWorkItem(ct => OnOrder(storeId, o));
        }

        static async Task OnOrder(int storeId, JsonElement o)
        {
            try
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId);
                    if (s == null || !s.WooOcOn || s.Status != "active" || !WooCommerce.Connected(s)) return;
                    string orderId = WooCommerce.Str(o, "id");
                    if (string.IsNullOrEmpty(orderId) || !Ready(o)) return;
                    using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.WooConfirms WHERE StoreId=@s AND OrderId=@o", "@s", storeId, "@o", orderId))
                        if ((int)cmd.ExecuteScalar() > 0) return;

                    JsonElement bill, shipTo; o.TryGetProperty("billing", out bill); o.TryGetProperty("shipping", out shipTo);
                    string name = "#" + (WooCommerce.Str(o, "number") ?? orderId);
                    string first = WooCommerce.Plain(WooCommerce.Str(bill, "first_name")).Split(' ')[0];
                    string phone = OrderConfirm.Phone(WooCommerce.Str(bill, "phone") ?? WooCommerce.Str(shipTo, "phone"), null);
                    string cur = WooCommerce.CurText(WooCommerce.Str(o, "currency"));
                    string total = WooCommerce.Money(WooCommerce.Num(o, "total"), cur);
                    bool cod = WooCommerce.IsCod(o);
                    string current = WooCommerce.Str(o, "status");

                    string status = "pending", note = null;
                    if (Array.IndexOf(Open, current) < 0) { status = "skipped"; note = "حالته في WooCommerce: " + WooCommerce.StatusText(current); }
                    else if (s.WooOcScope == "cod" && !cod) { status = "skipped"; note = "مش دفع عند الاستلام (التأكيد شغال على الدفع عند الاستلام بس)"; }
                    else if (phone == null) { status = "skipped"; note = "الأوردر مفيهوش رقم موبايل"; }
                    else if (Billing.Expired(s)) { status = "skipped"; note = "الباقة خلصت"; }
                    else if (!PlanGate.Allows(c, s, WooCommerce.Feature) || !WaAccount.PlanAllows(c, s, out _)) { status = "skipped"; note = "باقتك الحالية مش شاملة ربط WooCommerce والواتساب"; }
                    else if (!Web.Allow("wc-oc:" + s.Id, 300, TimeSpan.FromHours(1))) { status = "skipped"; note = "أوردرات كتير في ساعة واحدة"; }

                    long rowId;
                    try
                    {
                        using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.WooConfirms(StoreId, OrderId, OrderName, Customer, Phone, Total, Status, Note)
                            OUTPUT INSERTED.Id VALUES(@s, @o, @n, @cu, @p, @t, @st, @no)",
                            "@s", s.Id, "@o", orderId, "@n", WooCommerce.Cut(name, 40), "@cu", WooCommerce.Cut(first, 100), "@p", phone, "@t", WooCommerce.Cut(total, 40),
                            "@st", status, "@no", WooCommerce.Cut(note, 300)))
                            rowId = Convert.ToInt64(cmd.ExecuteScalar());
                    }
                    catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return; }
                    if (status != "pending") return;

                    string token = WaAccount.Token(c, s);
                    if (string.IsNullOrEmpty(s.WaInstance) || token == null || string.IsNullOrEmpty(s.WaNumber)) { Mark(c, rowId, "failed", "واتساب المتجر مش مربوط، فالرسالة ماتبعتتش"); return; }
                    string text = Message(s, o, name, first, total, cod, bill, shipTo);
                    long? mine = WhatsAppBot.Save(c, s.Id, phone, false, text, null);
                    try { await Wapilot.Send(token, s.WaInstance, phone + "@c.us", text, "sb-wc-" + rowId); }
                    catch (WaException ex)
                    {
                        if (mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                        Mark(c, rowId, "failed", ex.Message);
                    }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        static string Message(StoreInfo s, JsonElement o, string name, string first, string total, bool cod, JsonElement bill, JsonElement shipTo)
        {
            var sb = new StringBuilder();
            sb.Append("أهلًا").Append(string.IsNullOrWhiteSpace(first) ? "" : " " + first).Append(" 👋\n");
            sb.Append("شكرًا إنك طلبت من *").Append(s.Name).Append("*!\n\n");
            sb.Append("🧾 *طلب رقم ").Append(name).Append("*\n");
            foreach (var line in WooCommerce.ItemLines(o)) sb.Append("• ").Append(line).Append("\n");
            if (!string.IsNullOrEmpty(total)) sb.Append("💰 الإجمالي: *").Append(total).Append("*\n");
            if (cod) sb.Append("💵 الدفع: كاش عند الاستلام\n");
            Func<JsonElement, string> addr = a => string.Join("، ", new[] { WooCommerce.Str(a, "address_1"), WooCommerce.Str(a, "address_2"), WooCommerce.Str(a, "city") }
                .Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => WooCommerce.Plain(x)));
            string where = addr(shipTo); if (where.Length == 0) where = addr(bill);
            if (where.Length > 0) sb.Append("📍 التوصيل: ").Append(where.Length > 200 ? where.Substring(0, 200) : where).Append("\n");
            sb.Append("\nمن فضلك أكّد طلبك عشان نبدأ نجهّزه:\n");
            sb.Append("اكتب *1* لتأكيد الطلب ✅\n");
            sb.Append("اكتب *2* لإلغاء الطلب ❌");
            return sb.ToString();
        }

        // the order moved on in WooCommerce (the owner, or a shipping plugin) before the customer answered: stop waiting
        public static void OnStatus(SqlConnection c, StoreInfo s, string orderId, string newStatus)
        {
            if (string.IsNullOrEmpty(orderId) || string.IsNullOrEmpty(newStatus) || Array.IndexOf(Open, newStatus) >= 0) return;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.WooConfirms SET Status='skipped', Note=@n WHERE StoreId=@s AND OrderId=@o AND Status='pending'",
                "@n", WooCommerce.Cut("اتغيّرت حالته في WooCommerce لـ «" + WooCommerce.StatusText(newStatus) + "» قبل ما الزبون يرد", 300), "@s", s.Id, "@o", orderId))
                cmd.ExecuteNonQuery();
        }

        static long? Pending(SqlConnection c, int storeId, string phone)
        {
            string tail = phone.Length > 9 ? phone.Substring(phone.Length - 9) : phone;
            using (var cmd = Db.Cmd(c, @"SELECT TOP 1 Id FROM dbo.WooConfirms WHERE StoreId=@s AND Status='pending' AND Phone IS NOT NULL
                AND RIGHT(Phone, 9) = @t AND CreatedAt > DATEADD(DAY,-@d,SYSUTCDATETIME()) ORDER BY Id DESC", "@s", storeId, "@t", tail, "@d", AnswerDays))
            {
                var v = cmd.ExecuteScalar();
                return v == null || v == DBNull.Value ? (long?)null : Convert.ToInt64(v);
            }
        }

        internal static bool Claim(SqlConnection c, long id, bool yes)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.WooConfirms SET Status=@st, AnsweredAt=SYSUTCDATETIME() WHERE Id=@id AND Status='pending'",
                "@st", yes ? "confirmed" : "cancelled", "@id", id))
                return cmd.ExecuteNonQuery() == 1;
        }

        internal static async Task Act(int storeId, long id, bool yes, string chat, string chatKey)   // ConfirmAnswers
        {
            try
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId);
                    if (s == null) return;
                    string orderId, name;
                    using (var cmd = Db.Cmd(c, "SELECT OrderId, OrderName FROM dbo.WooConfirms WHERE Id=@id", "@id", id))
                    using (var r = cmd.ExecuteReader()) { if (!r.Read()) return; orderId = (string)r["OrderId"]; name = r["OrderName"] as string ?? ""; }
                    var k = WooCommerce.For(s);
                    string current = null, err = null; JsonElement? full = null;   // full: the order, for the invoice (ExtInvoices)
                    if (k == null) err = "WooCommerce مش مربوط";
                    else
                    {
                        try { var o = await WooCommerce.GetOrder(k, orderId); full = o; current = WooCommerce.Str(o, "status"); }
                        catch (WooException ex) { err = ex.Message; }
                    }

                    string reply;
                    if (yes)
                    {
                        if (err == null) await WooCommerce.AddNote(k, orderId, "✅ الزبون أكد الطلب على واتساب (Sellybot)");
                        else Mark(c, id, "failed", "الزبون أكد الطلب، بس مقدرناش نكتب ده على الأوردر في WooCommerce: " + err);
                        reply = "تمام ✅ طلبك " + name + " اتأكد، وهنبدأ نجهّزه على طول. شكرًا لثقتك في *" + s.Name + "* 🙏";
                        // «ابعت الفاتورة بعد التأكيد» (Stores.ExtInvOn): the order as WooCommerce gave it just now
                        if (s.ExtInvOn && full != null) { var inv = ExtInvoices.FromWoo(c, s, orderId, name, full.Value); if (inv != null) reply += "\n🧾 فاتورتك: " + inv; }
                    }
                    else
                    {
                        if (err == null && Array.IndexOf(Open, current) < 0)
                            err = "الطلب حالته «" + WooCommerce.StatusText(current) + "»، فمالغيناهوش لوحدنا";
                        if (err == null)
                        {
                            try { await WooCommerce.SetOrderStatus(k, orderId, "cancelled"); } catch (WooException ex) { err = ex.Message; }
                        }
                        if (err == null)
                        {
                            await WooCommerce.AddNote(k, orderId, "❌ الزبون لغى الطلب من رسالة التأكيد على واتساب (Sellybot)");
                            reply = "تم إلغاء طلبك " + name + " ❌\nلو غيّرت رأيك أو محتاج أي حاجة، ابعتلنا هنا في أي وقت.";
                        }
                        else
                        {
                            Mark(c, id, "failed", "الزبون رفض الطلب، بس الإلغاء في WooCommerce مانجحش: " + err + ". الغيه بإيدك.");
                            reply = "وصلنا إنك عايز تلغي طلبك " + name + "، وهنتواصل معاك نأكد الإلغاء 🙏";
                        }
                    }
                    StoreEvents.Answered(c, storeId, "WooCommerce", name, yes, err == null ? null : (yes ? "مقدرناش نكتب التأكيد على الأوردر في WooCommerce (" + err + ")." : "الإلغاء في WooCommerce مانجحش (" + err + ")، الغيه بإيدك."), "/m/home", "ans-wc-" + id);

                    var token = WaAccount.Token(c, s);
                    if (token == null || string.IsNullOrEmpty(s.WaInstance)) return;
                    long? mine = WhatsAppBot.Save(c, s.Id, chatKey, false, reply, null);
                    try { await Wapilot.Send(token, s.WaInstance, chat, reply, "sb-wc-ans-" + id); }
                    catch (WaException ex)
                    {
                        Log.Error(ex);
                        if (mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        public static string PendingNote(SqlConnection c, int storeId, string chatKey)
        {
            var phone = WaChat.Digits(chatKey);
            if (phone == null) return "";
            var id = Pending(c, storeId, phone);
            if (id == null) return "";
            using (var cmd = Db.Cmd(c, "SELECT OrderName FROM dbo.WooConfirms WHERE Id=@id", "@id", id.Value))
            {
                var name = cmd.ExecuteScalar() as string;
                return "\n- الزبون ده عنده طلب " + name + " مستني تأكيده (اتبعتله رسالة بتفاصيله). لو كلامه معناه إنه موافق أو عايز يلغي، قوله يكتب 1 للتأكيد أو 2 للإلغاء. ماتقولش إن الطلب اتأكد أو اتلغى بنفسك.";
            }
        }

        public static List<Dictionary<string, object>> Recent(SqlConnection c, int storeId, StoreInfo s = null, int n = 15)
        {
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP (@n) OrderName, Customer, Phone, Total, Status, Note, CreatedAt, AnsweredAt, RemindedAt, AlertedAt, AlertTo FROM dbo.WooConfirms WHERE StoreId=@s ORDER BY Id DESC", "@n", n, "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var row = new Dictionary<string, object> {
                        { "order", r["OrderName"] as string ?? "" }, { "customer", r["Customer"] as string ?? "" }, { "phone", r["Phone"] as string ?? "" }, { "total", r["Total"] as string ?? "" },
                        { "status", r["Status"] as string }, { "note", r["Note"] as string ?? "" },
                        { "at", DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc).ToString("o") },
                        { "answeredAt", r["AnsweredAt"] == DBNull.Value ? "" : DateTime.SpecifyKind((DateTime)r["AnsweredAt"], DateTimeKind.Utc).ToString("o") } };
                    Followup.Decorate(row, r);
                    list.Add(row);
                }
            if (s != null) Crm.Decorate(c, s, list);
            return list;
        }

        static void Mark(SqlConnection c, long id, string status, string note)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.WooConfirms SET Status=@st, Note=@n WHERE Id=@id", "@st", status, "@n", WooCommerce.Cut(note, 300), "@id", id)) cmd.ExecuteNonQuery();
        }
    }

    // api/woocommerce.ashx
    //   POST ?action=callback&store=&key=        WooCommerce's approval page posts {consumer_key, consumer_secret, key_permissions} (no login)
    //   GET                                       the store's WooCommerce state (the same as "woocommerce" in auth.ashx?action=me)
    //   GET  ?action=statuses                     the store's order statuses (for «رسالة يوم التوصيل»)
    //   POST ?action=start {url}                  one click: checks the link runs WooCommerce, returns {installUrl} (WooCommerce's approval page)
    //   POST ?action=connect {url, key, secret}   a key made by hand: test, pull the products, make our webhooks
    //   POST ?action=sync                         pull again (and make the webhooks again if they're missing)
    //   POST ?action=orders {enabled}             order tracking in the chat on/off
    //   POST ?action=confirm {enabled, scope}     order confirmation on WhatsApp on/off; scope "all" or "cod"
    //   POST ?action=delivery {enabled, status}   the delivery-day message; status = the store's "out for delivery" status ("" = by its name)
    //   POST ?action=disconnect
    public class WooCommerceHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
            string origin = WooCommerce.Origin(req);
            try
            {
                using (var c = Db.Open())
                {
                    if (action == "callback") { Callback(req, res, c, origin); return; }

                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (req.HttpMethod == "GET" && action == "statuses")
                    {
                        var k0 = WooCommerce.For(s);
                        if (k0 == null) { Web.Error(res, 400, "not_connected", "اربط متجرك على WooCommerce الأول."); return; }
                        try { Web.Json(res, 200, new { statuses = (await WooCommerce.Statuses(k0)).Select(x => new { slug = x.Key, name = x.Value }).ToList() }); }
                        catch (WooException ex) { Web.Error(res, 400, "woo_failed", ex.Message); }
                        return;
                    }
                    if (req.HttpMethod == "GET") { Web.Json(res, 200, WooCommerce.Describe(c, s)); return; }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    if (!Web.Allow("wc:" + s.Id, 60, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "تعديلات كتير، استنى شوية."); return; }
                    var body = Web.Body(req, 4000);
                    object en; bool enabled = body.TryGetValue("enabled", out en) && en is bool && (bool)en;
                    bool gated = action == "start" || action == "connect" || action == "sync" || ((action == "orders" || action == "confirm" || action == "delivery") && enabled);
                    if (gated && !PlanGate.Allows(c, s, WooCommerce.Feature)) { PlanGate.Deny(res, c, s, WooCommerce.Feature); return; }
                    if (action == "orders" && enabled && !PlanGate.Allows(c, s, "tracking")) { PlanGate.Deny(res, c, s, "tracking"); return; }
                    if (action == "delivery" && enabled && !PlanGate.Allows(c, s, Delivery.Feature)) { PlanGate.Deny(res, c, s, Delivery.Feature); return; }
                    if ((action == "start" || action == "connect") && PlanGate.BothBlocked(c, s, "woocommerce")) { PlanGate.DenyBoth(res, c, s, "woocommerce"); return; }
                    if (action != "start" && action != "connect" && action != "disconnect" && !WooCommerce.Connected(s)) { Web.Error(res, 400, "not_connected", "اربط متجرك على WooCommerce الأول."); return; }

                    switch (action)
                    {
                        case "start":
                        {
                            if (!Web.Allow("wc-start:" + s.Id, 20, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
                            bool bad; string url = WooCommerce.NormalizeUrl(Web.Str(body, "url", 300), out bad);
                            if (url == null) { Web.Error(res, 400, "bad_url", "اكتب لينك متجرك زي ما زباينك بيفتحوه، مثلًا mystore.com"); return; }
                            string rest;
                            try { rest = await WooCommerce.Detect(url); }
                            catch (WooException ex) { Web.Error(res, 400, "not_woo", ex.Message); return; }
                            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooUrl=@u, WooRest=@r WHERE Id=@s AND WooKey IS NULL", "@u", url, "@r", rest, "@s", s.Id)) cmd.ExecuteNonQuery();
                            string key = WooCommerce.HookKey(c, s);
                            Web.Json(res, 200, new { url, installUrl = WooCommerce.InstallUrl(origin, s, key, url, rest) });
                            return;
                        }
                        case "connect":
                        case "sync":
                        {
                            if (!Web.Allow("wc-sync:" + s.Id, 12, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
                            WooCommerce.Creds k;
                            if (action == "connect")
                            {
                                bool bad; string url = WooCommerce.NormalizeUrl(Web.Str(body, "url", 300), out bad);
                                if (url == null) { Web.Error(res, 400, "bad_url", "اكتب لينك متجرك زي ما زباينك بيفتحوه، مثلًا mystore.com"); return; }
                                string key = (Web.Str(body, "key", 120) ?? "").Trim(), secret = (Web.Str(body, "secret", 120) ?? "").Trim();
                                if (!WooCommerce.ValidKey(key)) { Web.Error(res, 400, "bad_key", "الـ Consumer key مش مظبوط: بيبدأ بـ ck_ . انسخه كامل من WooCommerce (الإعدادات ← متقدم ← REST API)."); return; }
                                if (!WooCommerce.ValidSecret(secret)) { Web.Error(res, 400, "bad_secret", "الـ Consumer secret مش مظبوط: بيبدأ بـ cs_ . انسخه كامل، وهو بيظهر مرة واحدة بس لما تعمل المفتاح."); return; }
                                string rest;
                                try { rest = await WooCommerce.Detect(url); }
                                catch (WooException ex) { Web.Error(res, 400, "not_woo", ex.Message); return; }
                                k = new WooCommerce.Creds { StoreId = s.Id, Url = url, Key = key, Secret = secret, Rest = rest };
                                try { await WooCommerce.Check(k); }
                                catch (WooException ex) { Web.Error(res, 400, "woo_failed", ex.Message); return; }
                            }
                            else k = WooCommerce.For(s);
                            if (k == null) { Web.Error(res, 400, "not_connected", "اربط متجرك على WooCommerce الأول."); return; }
                            var early = Storage.CheckRoom(c, 0);
                            if (early != null) { Web.Error(res, 507, "storage_full", early); return; }

                            WooCommerce.Sync r;
                            try { using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(150))) r = await WooCommerce.FetchCatalog(k, cts.Token); }
                            catch (WooException ex) { Web.Error(res, 400, "woo_failed", ex.Message); return; }
                            catch (OperationCanceledException) { Web.Error(res, 504, "woo_slow", "سحب المنتجات أخد وقت طويل. جرّب تاني كمان شوية."); return; }
                            if (action == "connect")
                                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooKey=@k, WooSecret=@x, WooMode='key', WooUrl=@u, WooRest=@r WHERE Id=@s",
                                    "@k", Secrets.Protect(k.Key), "@x", Secrets.Protect(k.Secret), "@u", k.Url, "@r", WooCommerce.RestValue(k), "@s", s.Id)) cmd.ExecuteNonQuery();
                            var saveErr = WooCommerce.Save(c, s.Id, r, WooCommerce.FileName(k.Url));
                            if (saveErr != null) { Web.Error(res, 400, "too_much", saveErr); return; }
                            EasyOrders.AddOrigin(c, s.Id, k.Url);   // the chat bubble may open on the store itself (its key worked there)
                            // our webhooks (new orders, status changes, product changes): made now, so a problem shows on this answer
                            string hookErr = null;
                            if (action == "connect" || string.IsNullOrEmpty(s.WooHookIds))
                            {
                                var now = Db.StoreById(c, s.Id);
                                try { await WooCommerce.SetupHooks(c, now, k, origin); }
                                catch (WooException ex) { hookErr = ex.Message; WooCommerce.SetStatus(c, s.Id, false, "⚠️ المنتجات اتسحبت، بس مقدرناش نعمل الـ Webhooks: " + ex.Message); }
                            }
                            if (action == "connect")
                            {
                                int sid = s.Id;
                                HostingEnvironment.QueueBackgroundWorkItem(ct => WooCommerce.Backfill(sid, ct));   // «زبايني»: the last 60 days
                                MerchantHello.Fire(s.Id, "woo");
                            }
                            Web.Json(res, 200, new Dictionary<string, object> { { "products", r.Products }, { "chars", r.Text.Length }, { "hookError", hookErr ?? "" } });
                            return;
                        }
                        case "orders":
                            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooOrders=@o WHERE Id=@s", "@o", enabled, "@s", s.Id)) cmd.ExecuteNonQuery();
                            Db.BumpVersion(c, s.Id);
                            Web.Json(res, 200, new { ok = true, orders = enabled });
                            return;
                        case "confirm":
                        {
                            string scope = Web.Str(body, "scope", 10) == "cod" ? "cod" : "all";
                            if (enabled && (string.IsNullOrEmpty(s.WaInstance) || string.IsNullOrEmpty(s.WaNumber)))
                            { Web.Error(res, 400, "no_whatsapp", "اربط واتساب المتجر الأول من صفحة الواتساب، عشان الرسايل تتبعت من رقمك."); return; }
                            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooOcOn=@o, WooOcScope=@sc WHERE Id=@s", "@o", enabled, "@sc", scope, "@s", s.Id)) cmd.ExecuteNonQuery();
                            Web.Json(res, 200, new { ok = true, enabled, scope });
                            return;
                        }
                        case "delivery":
                        {
                            if (enabled && (string.IsNullOrEmpty(s.WaInstance) || string.IsNullOrEmpty(s.WaNumber)))
                            { Web.Error(res, 400, "no_whatsapp", "اربط واتساب المتجر الأول من صفحة الواتساب، عشان الرسايل تتبعت من رقمك."); return; }
                            string st = body.ContainsKey("status") ? (Web.Str(body, "status", 60) ?? "").Trim().ToLowerInvariant() : s.WooDnStatus ?? "";
                            if (st.Length > 0 && !Regex.IsMatch(st, "^[a-z0-9_-]{1,60}$")) { Web.Error(res, 400, "bad_status", "الحالة دي مش مظبوطة."); return; }
                            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooDnOn=@o, WooDnStatus=@st WHERE Id=@s", "@o", enabled, "@st", st.Length > 0 ? (object)st : DBNull.Value, "@s", s.Id)) cmd.ExecuteNonQuery();
                            Web.Json(res, 200, new { ok = true, enabled, status = st });
                            return;
                        }
                        case "disconnect":
                            await WooCommerce.Disconnect(c, s, origin);
                            Web.Json(res, 200, new { ok = true });
                            return;
                    }
                    Web.Error(res, 400, "bad_request");
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        // WooCommerce posts the new key after the owner presses «Approve»; answered at once (WooCommerce shows an error page when we're
        // slow or not 200), the webhooks, products and the last orders come in the background.
        static void Callback(HttpRequest req, HttpResponse res, SqlConnection c, string origin)
        {
            if (req.HttpMethod != "POST") { res.StatusCode = 405; return; }
            if (!Web.Allow("wc-cb:" + Web.Ip(req), 30, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited"); return; }
            string slug = (req.QueryString["store"] ?? "").ToLowerInvariant();
            var s = Web.SlugRx.IsMatch(slug) ? Db.StoreBySlug(c, slug) : null;
            if (!WooCommerce.CallbackOk(s, req.QueryString["key"])) { Web.Error(res, 401, "bad_key"); return; }
            if (string.IsNullOrEmpty(s.WooUrl)) { Web.Error(res, 400, "no_url"); return; }
            var b = Web.Body(req, 4000);
            string key = (Web.Str(b, "consumer_key", 120) ?? "").Trim(), secret = (Web.Str(b, "consumer_secret", 120) ?? "").Trim(), perms = Web.Str(b, "key_permissions", 20) ?? "";
            if (!WooCommerce.ValidKey(key) || !WooCommerce.ValidSecret(secret)) { Web.Error(res, 400, "bad_key"); return; }
            if (!PlanGate.Allows(c, s, WooCommerce.Feature)) { PlanGate.Deny(res, c, s, WooCommerce.Feature); return; }
            if (PlanGate.BothBlocked(c, s, "woocommerce")) { PlanGate.DenyBoth(res, c, s, "woocommerce"); return; }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooKey=@k, WooSecret=@x, WooMode='app', WooStatus=@st, WooSyncedAt=NULL WHERE Id=@s",
                "@k", Secrets.Protect(key), "@x", Secrets.Protect(secret), "@st", perms == "read_write" ? "⏳ بنسحب المنتجات…" : "⚠️ المفتاح اللي اتعمل صلاحيته «" + perms + "»، ومحتاجين «قراءة/كتابة». اربط تاني.", "@s", s.Id))
                cmd.ExecuteNonQuery();
            WooCommerce.QueueSetup(s.Id, origin);
            MerchantHello.Fire(s.Id, "woo");
            Web.Json(res, 200, new { ok = true });
        }
    }

    // api/woocommerce-webhook.ashx?store=<slug> — our webhooks on the store (WooCommerce.SetupHooks), signed with the store's own secret.
    public class WooCommerceWebhookHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }

        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (req.HttpMethod != "POST") { res.StatusCode = 405; return; }
            byte[] body;
            using (var ms = new MemoryStream()) { req.InputStream.CopyTo(ms); body = ms.ToArray(); }
            if (body.Length > 1024 * 1024) { res.StatusCode = 413; return; }
            // WooCommerce pings a new webhook with "webhook_id=N" (form): answered 200 so it stays active
            string text = Encoding.UTF8.GetString(body);
            if (Regex.IsMatch(text, @"^webhook_id=\d+$")) { res.StatusCode = 200; return; }
            string slug = (req.QueryString["store"] ?? "").ToLowerInvariant();
            try
            {
                using (var c = Db.Open())
                {
                    var s = Web.SlugRx.IsMatch(slug) ? Db.StoreBySlug(c, slug) : null;
                    if (!WooCommerce.Connected(s) || !WooCommerce.SignatureOk(s, body, req.Headers["X-WC-Webhook-Signature"])) { res.StatusCode = 401; return; }
                    if (!Web.Allow("wc-hook:" + s.Id, 900, TimeSpan.FromHours(1))) { res.StatusCode = 429; return; }
                    JsonElement o;
                    try { using (var doc = JsonDocument.Parse(body)) o = doc.RootElement.Clone(); }
                    catch (JsonException) { res.StatusCode = 400; return; }
                    if (o.ValueKind != JsonValueKind.Object) { res.StatusCode = 400; return; }
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooHookAt=SYSUTCDATETIME() WHERE Id=@s", "@s", s.Id)) cmd.ExecuteNonQuery();

                    string topic = (req.Headers["X-WC-Webhook-Topic"] ?? "").ToLowerInvariant();
                    if (topic.StartsWith("product.")) { WooCommerce.QueueResync(s.Id, 20); res.StatusCode = 200; return; }
                    string id = WooCommerce.Str(o, "id"), status = WooCommerce.Str(o, "status");
                    if (id == null || !Regex.IsMatch(id, @"^\d{1,12}$")) { res.StatusCode = 200; return; }

                    if (topic == "order.updated")
                    {
                        WooConfirm.OnStatus(c, s, id, status);
                        Crm.OnWooOrder(c, s, o);   // «زبايني»: completed, cancelled, a shipping plugin's status...
                        if (s.WooDnOn && Delivery.WooOut(s, status)) Delivery.QueueWoo(s.Id, o);
                    }
                    else if (topic != "order.created") { res.StatusCode = 200; return; }

                    // a new order (or one that only now became one: paid, out of the checkout draft) -> the 🔔, the confirmation, «زبايني»
                    if (WooConfirm.Ready(o) && (topic == "order.created" || Recent(o)))
                    {
                        JsonElement bill; o.TryGetProperty("billing", out bill);
                        string who = (WooCommerce.Plain(WooCommerce.Str(bill, "first_name")) + " " + WooCommerce.Plain(WooCommerce.Str(bill, "last_name"))).Trim();
                        var total = WooCommerce.Num(o, "total");
                        StoreEvents.OuterOrder(c, s.Id, WooCommerce.Src, id, "#" + (WooCommerce.Str(o, "number") ?? id), who,
                            total > 0 ? WooCommerce.Money(total, WooCommerce.CurText(WooCommerce.Str(o, "currency"))) : null, WooCommerce.ItemLines(o).Take(10).ToList());
                        if (s.WooOcOn) WooConfirm.Queue(s.Id, o);
                        if (topic == "order.created") { Crm.FromWoo(c, s, o); WooCommerce.QueueResync(s.Id); }   // the stock changed
                    }
                    res.StatusCode = 200;
                }
            }
            catch (Exception ex) { Log.Error(ex); res.StatusCode = 500; }
        }

        // made in the last 3 hours: an order.updated that turns it into a real order still gets the confirmation
        static bool Recent(JsonElement o)
        {
            DateTime d; string g = WooCommerce.Str(o, "date_created_gmt");
            return g != null && DateTime.TryParse(g + "Z", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out d) && DateTime.UtcNow - d < TimeSpan.FromHours(3);
        }
    }
}
