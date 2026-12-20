// api/easyorders-products.ashx — «منتجاتك على EasyOrders» (the user, 2026-12-13: «ضيف تاب المنتجات»): the EasyOrders twin of the Shopify
// page's «المنتجات» (ShopifyProducts.cs). The store's products read from EasyOrders (GET /products 100 a page, the call «نقل منتجات» makes),
// kept 10 minutes per store as one list of up to IndexCap, dropped on every catalog pull (the link, «حدّث دلوقتي», the 6-hour one:
// EasyOrders.FetchCatalog) and on «فك الربط»; each product with what it sold from dbo.CrmLines of the store's EasyOrders orders (Source "eo":
// the order's cart_items product name / sku, Crm.EoLines), counted the Shopify tab's way (ShopifyProducts.LoadSales / Count).
// Read-only: the link asks products:read only, and EasyOrders' PATCH /products/:id isn't checked against the live API yet (its docs page
// shows the create body and doesn't say whether a part of it is accepted), so a product opens its details and its page on the store.
//   GET ?p=30d|90d|all &status=all|shown|hidden &sort=store|top|low|out &q= &page=1..
//        -> {cur, p, sort, status, q, store, products[], total, page, pages, per, partial?, plain?}   10 a page with page numbers
//   GET ?id=<EasyOrders product id> [&p=] -> {product}: the details window (each option with its price and stock, categories, the description as text)
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public static class EoProducts
    {
        public const int PageSize = 10, IndexCap = 1200, MaxVars = 100, MaxDesc = 1500;
        static readonly TimeSpan IndexLife = TimeSpan.FromMinutes(10);
        static readonly Regex IdRx = new Regex(@"^[A-Za-z0-9_\-]{1,64}$", RegexOptions.Compiled);

        public class Refused : Exception { public int Status; public string Code; public Refused(int status, string code, string m) : base(m) { Status = status; Code = code; } }

        // ---------- the store's list: everything the cards and the details window show, read once per 10 minutes ----------
        // AppProducts.cs fills the same ones from Zid and Salla (Url whole, Count per option, More = the options are still to be read)
        internal class Var { public string Label, Sku; public decimal? Price, Sale, Qty; public bool? Count; }
        internal class Item
        {
            public string Id, Name, Fold, Slug, Image, Cur, Desc, Sku, Url;
            public bool More, Hidden, Track, StopAtZero, HideQty, FreeShip;
            public decimal? Price, Sale, Qty;
            public int At;   // its place in EasyOrders' own list («زي ترتيب متجرك»)
            public List<Var> Vars = new List<Var>();
            public List<string> Skus = new List<string>(), Cats = new List<string>();
        }
        internal class Index { public List<Item> Items; public bool Partial, Plain; public DateTime At; }
        static readonly ConcurrentDictionary<int, Index> Indexes = new ConcurrentDictionary<int, Index>();
        static readonly ConcurrentDictionary<int, SemaphoreSlim> Gates = new ConcurrentDictionary<int, SemaphoreSlim>();   // one read at a time per store (EasyOrders allows 40 calls a minute)
        public static void Forget(int storeId) { Index x; Indexes.TryRemove(storeId, out x); }

        static async Task<Index> GetIndex(EasyOrders.Creds k, CancellationToken ct)
        {
            Index ix;
            if (Indexes.TryGetValue(k.StoreId, out ix) && DateTime.UtcNow - ix.At < IndexLife) return ix;
            var gate = Gates.GetOrAdd(k.StoreId, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                if (Indexes.TryGetValue(k.StoreId, out ix) && DateTime.UtcNow - ix.At < IndexLife) return ix;   // read while this one waited
                var items = new List<Item>(); var seen = new HashSet<string>();
                bool partial = false, plain = false;
                var until = DateTime.UtcNow.AddSeconds(60);   // a big catalog: what came in by then, marked partial
                for (int page = 1; ; page++)
                {
                    if (items.Count >= IndexCap) { partial = true; break; }
                    ct.ThrowIfCancellationRequested();
                    JsonElement r;
                    try { r = await EasyOrders.ProductsPage(k, page); }
                    catch (EoException ex) when (page == 1 && ex.Status == 400 && !ex.NotActive && !ex.BadKey)
                    {
                        plain = true;   // the paging / fields / join params weren't accepted: the plain list (as FetchCatalog)
                        r = await EasyOrders.ProductsPlain(k);
                    }
                    int fresh = 0;
                    foreach (var p in EasyOrders.Items(r))
                    {
                        string id = EasyOrders.Str(p, "id");
                        if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                        fresh++;
                        var it = Make(p, items.Count);
                        if (it != null) items.Add(it);
                        if (items.Count >= IndexCap) break;
                    }
                    JsonElement next;
                    bool last = r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("next_page", out next) || next.ValueKind == JsonValueKind.Null;
                    if (plain || last || fresh == 0) break;
                    if (DateTime.UtcNow > until) { partial = true; break; }
                }
                ix = new Index { Items = items, Partial = partial, Plain = plain, At = DateTime.UtcNow };
                Indexes[k.StoreId] = ix;
                return ix;
            }
            finally { gate.Release(); }
        }

        static Item Make(JsonElement p, int at)
        {
            string name = (EasyOrders.Str(p, "name") ?? "").Trim();
            if (name.Length == 0) return null;
            var it = new Item {
                Id = EasyOrders.Str(p, "id"), Name = name, Fold = Stats.Key(name), Slug = (EasyOrders.Str(p, "slug") ?? "").Trim(), Cur = EasyOrders.Str(p, "custom_currency"),
                Hidden = EasyOrders.Bool(p, "hidden"), Track = EasyOrders.Bool(p, "track_stock"), StopAtZero = EasyOrders.Bool(p, "disable_orders_for_no_stock"),
                HideQty = EasyOrders.Bool(p, "is_quantity_hidden"), FreeShip = EasyOrders.Bool(p, "is_free_shipping"),
                Price = EasyOrders.Num(p, "price"), Sale = EasyOrders.Num(p, "sale_price"), Qty = EasyOrders.Num(p, "quantity"), At = at, Image = Pic(p) };
            it.Sku = (EasyOrders.Str(p, "sku") ?? "").Trim();
            if (it.Sku.Length > 0) it.Skus.Add(ShopifyProducts.SkuKey(it.Sku));
            foreach (var c in EasyOrders.Arr(p, "categories"))
            {
                string cn = (EasyOrders.Str(c, "name") ?? "").Trim();
                if (cn.Length > 0 && it.Cats.Count < 8) it.Cats.Add(cn);
            }
            // an option value can be a code (a color's #hex): its label, as EasyOrders.AppendProduct reads it
            var labels = new Dictionary<string, string>();
            foreach (var v in EasyOrders.Arr(p, "variations"))
            {
                string vn = (EasyOrders.Str(v, "name") ?? "").Trim();
                foreach (var pr in EasyOrders.Arr(v, "props"))
                {
                    string label = EasyOrders.Str(pr, "name"), value = EasyOrders.Str(pr, "value");
                    if (!string.IsNullOrWhiteSpace(value)) labels[vn + "|" + value.Trim()] = !string.IsNullOrWhiteSpace(label) ? label.Trim() : value.Trim();
                }
            }
            foreach (var v in EasyOrders.Arr(p, "variants").Take(MaxVars))
            {
                var parts = new List<string>();
                foreach (var vp in EasyOrders.Arr(v, "variation_props"))
                {
                    string vn = (EasyOrders.Str(vp, "variation") ?? "").Trim(), val = (EasyOrders.Str(vp, "variation_prop") ?? "").Trim(), lbl;
                    if (labels.TryGetValue(vn + "|" + val, out lbl)) val = lbl;
                    if (val.Length > 0) parts.Add(val);
                }
                string vsku = (EasyOrders.Str(v, "sku") ?? EasyOrders.Str(v, "taager_code") ?? "").Trim();
                if (vsku.Length > 0) it.Skus.Add(ShopifyProducts.SkuKey(vsku));
                it.Vars.Add(new Var { Label = string.Join(" / ", parts), Sku = vsku, Price = EasyOrders.Num(v, "price"), Sale = EasyOrders.Num(v, "sale_price"), Qty = EasyOrders.Num(v, "quantity") });
            }
            string d = Shopify.HtmlToText(EasyOrders.Str(p, "description"));
            it.Desc = d.Length > MaxDesc ? d.Substring(0, MaxDesc) + " …" : d;
            return it;
        }

        // the card's picture: thumb, else the first of images (a string, or {url} / {src}), as ShopMove reads them; a bare path
        // ("/demo/p2.jpg" on a new store's sample products) made whole the storefront's way (EasyOrders.ImageUrl)
        static string Pic(JsonElement p)
        {
            string t = EasyOrders.ImageUrl(EasyOrders.Str(p, "thumb"));
            if (t.Length > 0) return t;
            JsonElement im;   // strings or {url} / {src} (EasyOrders.Arr keeps objects only)
            if (p.ValueKind == JsonValueKind.Object && p.TryGetProperty("images", out im) && im.ValueKind == JsonValueKind.Array)
                foreach (var x in im.EnumerateArray())
                {
                    string u = EasyOrders.ImageUrl(x.ValueKind == JsonValueKind.String ? x.GetString() : EasyOrders.Str(x, "url") ?? EasyOrders.Str(x, "src"));
                    if (u.Length > 0) return u;
                }
            return "";
        }

        // "price" is the original price, "sale_price" the price it sells at (when lower): EasyOrders.PriceText's reading
        static decimal? Sell(decimal? price, decimal? sale) { return sale > 0 && (!(price > 0) || sale < price) ? sale : price > 0 ? price : (decimal?)null; }
        static decimal? Was(decimal? price, decimal? sale) { return sale > 0 && price > sale ? price : (decimal?)null; }
        // a variant without its own price takes the product's
        static void VarPrice(Item it, Var v, out decimal? price, out decimal? sale) { price = v.Price; sale = v.Sale; if (price == null) { price = it.Price; if (sale == null) sale = it.Sale; } }
        static decimal Inv(Item it) { return it.Vars.Count == 0 ? (it.Qty ?? 0) : it.Vars.Sum(v => v.Qty ?? 0); }
        static string Cur(string x) { return string.IsNullOrWhiteSpace(x) || x == "EGP" || x == "ج.م" ? "ج.م" : x.Trim(); }
        static string Url(string store, string slug) { return string.IsNullOrEmpty(store) || string.IsNullOrEmpty(slug) ? "" : store.TrimEnd('/') + "/products/" + Uri.EscapeDataString(slug); }
        static int Whole(decimal d) { return (int)Math.Max(-1000000m, Math.Min(1000000m, Math.Floor(d))); }

        static Dictionary<string, object> Row(Item it, ShopifyProducts.Sales sales, string store)
        {
            var sells = new List<decimal>(); var was = new List<decimal>();
            if (it.Vars.Count == 0) { var x = Sell(it.Price, it.Sale); if (x.HasValue) sells.Add(x.Value); var w = Was(it.Price, it.Sale); if (w.HasValue) was.Add(w.Value); }
            foreach (var v in it.Vars)
            {
                decimal? pr, sa; VarPrice(it, v, out pr, out sa);
                var x = Sell(pr, sa); if (x.HasValue) sells.Add(x.Value);
                var w = Was(pr, sa); if (w.HasValue) was.Add(w.Value);
            }
            return D("id", it.Id, "title", it.Name, "hidden", it.Hidden, "image", it.Image, "url", it.Url ?? Url(store, it.Slug), "cur", Cur(it.Cur),
                "tracks", it.Track, "inv", Whole(Inv(it)), "stop", it.StopAtZero, "variants", it.Vars.Count,
                "min", sells.Count > 0 ? (object)sells.Min() : null, "max", sells.Count > 0 ? (object)sells.Max() : null, "cmp", was.Count > 0 ? (object)was.Max() : null,
                "n", ShopifyProducts.Numbers(ShopifyProducts.Count(sales, it.Name, it.Skus)));
        }

        // ---------- the list ----------
        public static async Task<Dictionary<string, object>> List(StoreInfo s, EasyOrders.Creds k, ShopifyProducts.Sales sales, NameValueCollection q, CancellationToken ct)
        {
            return await ListOf(await GetIndex(k, ct), s.EoUrl ?? "", sales, q, null);
        }
        // more = reads the options of a product on the page that didn't come with the list (Zid)
        internal static async Task<Dictionary<string, object>> ListOf(Index ix, string store, ShopifyProducts.Sales sales, NameValueCollection q, Func<Item, Task> more)
        {
            string p = ShopifyProducts.Period(q["p"]), sort = q["sort"], status = (q["status"] ?? "all").ToLowerInvariant(), text = (q["q"] ?? "").Trim();
            if (sort != "top" && sort != "low" && sort != "out") sort = "store";
            if (status != "shown" && status != "hidden") status = "all";
            if (text.Length > 80) text = text.Substring(0, 80);
            int page; if (!int.TryParse(q["page"], NumberStyles.None, CultureInfo.InvariantCulture, out page) || page < 1) page = 1;
            IEnumerable<Item> all = ix.Items;
            if (status != "all") all = all.Where(x => x.Hidden == (status == "hidden"));
            if (text.Length > 0)
            {
                string f = Stats.Key(text), low = ShopifyProducts.SkuKey(text);
                all = all.Where(x => (f.Length > 0 && x.Fold.Contains(f)) || x.Skus.Any(y => y.Contains(low)));
            }
            var list = all.ToList();
            if (sort == "top" || sort == "low")
            {
                var sc = list.ToDictionary(x => x.Id, x => ShopifyProducts.Count(sales, x.Name, x.Skus));
                list = sort == "top"
                    ? list.OrderByDescending(x => sc[x.Id].Qty).ThenByDescending(x => sc[x.Id].Orders).ThenByDescending(x => sc[x.Id].Sales).ThenBy(x => x.At).ToList()
                    : list.OrderBy(x => sc[x.Id].Qty).ThenBy(x => sc[x.Id].Orders).ThenBy(x => x.At).ToList();
            }
            else if (sort == "out")   // what ran out first, then the least left; products that don't count their stock last
                list = list.OrderBy(x => x.Track ? 0 : 1).ThenBy(x => x.Track ? Inv(x) : 0).ThenBy(x => x.At).ToList();
            else list = list.OrderBy(x => x.At).ToList();   // EasyOrders' own order
            int pages = Math.Max(1, (list.Count + PageSize - 1) / PageSize);
            if (page > pages) page = pages;   // a page past the end (a filter made the list shorter): the last one
            var shown = list.Skip((page - 1) * PageSize).Take(PageSize).ToList();
            if (more != null) await Task.WhenAll(shown.Where(x => x.More).Select(more));
            var j = D("cur", sales.Cur, "p", p, "sort", sort, "status", status, "q", text, "store", store,
                "products", shown.Select(x => Row(x, sales, store)).ToList(),
                "total", list.Count, "page", page, "pages", pages, "per", PageSize);
            if (ix.Partial) j["partial"] = true;
            if (ix.Plain) j["plain"] = true;
            return j;
        }

        // ---------- one product, for the details window ----------
        public static async Task<Dictionary<string, object>> One(StoreInfo s, EasyOrders.Creds k, ShopifyProducts.Sales sales, string id, CancellationToken ct)
        {
            if (!IdRx.IsMatch(id ?? "")) throw new Refused(400, "bad_request", "المنتج ده مش مظبوط.");
            return await OneOf(await GetIndex(k, ct), s.EoUrl ?? "", sales, id, "EasyOrders", null);
        }
        internal static async Task<Dictionary<string, object>> OneOf(Index ix, string store, ShopifyProducts.Sales sales, string id, string sys, Func<Item, Task> more)
        {
            if (!IdRx.IsMatch(id ?? "")) throw new Refused(400, "bad_request", "المنتج ده مش مظبوط.");
            var it = ix.Items.FirstOrDefault(x => x.Id == id);
            if (it == null) throw new Refused(404, "not_found", "المنتج ده مش موجود على " + sys + " دلوقتي. حدّث الصفحة.");
            if (more != null && it.More) await more(it);
            var row = Row(it, sales, store);
            row["desc"] = it.Desc ?? ""; row["cats"] = it.Cats; row["free"] = it.FreeShip; row["hideQty"] = it.HideQty;
            if (it.Vars.Count == 0) { row["qty"] = it.Qty.HasValue ? (object)Whole(it.Qty.Value) : null; row["sku"] = it.Sku ?? ""; }
            row["vars"] = it.Vars.Select(v =>
            {
                decimal? pr, sa; VarPrice(it, v, out pr, out sa);
                var d = D("label", v.Label, "sku", v.Sku ?? "", "price", Sell(pr, sa), "cmp", Was(pr, sa), "qty", v.Qty.HasValue ? (object)Whole(v.Qty.Value) : null);
                if (v.Count.HasValue) d["count"] = v.Count.Value;
                return d;
            }).ToList();
            return D("product", row);
        }

        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
    }

    public class EoProductsHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                if (req.HttpMethod != "GET") { Web.Error(res, 405, "method_not_allowed"); return; }
                StoreInfo s; EasyOrders.Creds k; ShopifyProducts.Sales sales;
                // the database only for this part: no connection held while EasyOrders answers (the load rule, 030d7fa)
                using (var c = Db.Open())
                {
                    s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (!PlanGate.Allows(c, s, "easyorders")) { PlanGate.Deny(res, c, s, "easyorders"); return; }
                    k = EasyOrders.For(s);
                    if (k == null) { Web.Error(res, 409, "not_linked", "منتجاتك بتظهر هنا بعد ما تربط متجرك على EasyOrders. اربطه من تاب «الربط»."); return; }
                    if (!Web.Allow("eoprod-get:" + s.Id, 900, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "طلبات كتير، استنى شوية وجرّب تاني."); return; }
                    sales = ShopifyProducts.LoadSales(c, s.Id, req.QueryString["p"], "eo");
                }
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90)))
                {
                    var id = req.QueryString["id"];
                    Web.Json(res, 200, !string.IsNullOrEmpty(id) ? await EoProducts.One(s, k, sales, id, cts.Token) : await EoProducts.List(s, k, sales, req.QueryString, cts.Token));
                }
            }
            catch (EoProducts.Refused ex) { Web.Error(res, ex.Status, ex.Code, ex.Message); }
            catch (EoException ex) { Web.Error(res, 502, "eo_failed", ex.Message); }
            catch (OperationCanceledException) { if (!res.HeadersWritten) Web.Error(res, 504, "timeout", "EasyOrders اتأخرت في الرد. جرّب تاني كمان شوية."); }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }
    }
}
