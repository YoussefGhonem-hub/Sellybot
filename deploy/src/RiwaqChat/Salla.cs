// Salla (salla.sa), the Saudi store platform (the user, 2026-12-19): the first part, the same shape as Zid.cs and hidden from merchants
// until it has worked on a demo store (Salla.Open: AppSettings "SallaOpen"=1). Until then only the admin makes a link code.
//  * Connect («Easy Mode», the only one Salla allows in its app store): there is no page of ours in the middle. The merchant installs the
//    app from Salla, and Salla sends the tokens by itself to salla-webhook.ashx (app.store.authorize). That message names the Salla store
//    only, so the owner proves which Sellybot account it is for: api/salla-link.ashx shows a one-time code, and he writes it in the app's
//    settings inside Salla (the field "sellybot_code" -> app.settings.updated). The two messages may come in any order.
//  * Tokens: the access token lives 14 days, the refresh token a month and works ONCE (used twice, Salla kills the link). So a renewal
//    takes a lock in the database, and Renew (Jobs.cs) renews the stores nobody chats with.
//  * Data: products, prices, options and stock become one data part (SourceType "salla"); order tracking in the chat (lookup_order).
//  * The confirmation on WhatsApp: SallaConfirm.cs + AppConfirm.cs (off until it is turned on). The chat bubble: StoreBubble.cs.
//  * «📦 اتشحن» with the tracking number and the abandoned cart (Carts.cs): SallaAfter.cs.
// Not here yet: «زبايني».
// Tokens are in dbo.SallaLinks, encrypted. Keys: SALLA_CLIENT_ID / SALLA_CLIENT_SECRET / SALLA_WEBHOOK_SECRET (web.config).
// Docs: https://docs.salla.dev (every page also as .md). "SallaTestBase" = a local fake (tests only).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    public class SallaException : Exception
    {
        public int Status; public bool Gone;   // Gone = the tokens are dead: the merchant installs the app again
        public SallaException(string m, int status = 0, bool gone = false) : base(m) { Status = status; Gone = gone; }
    }

    public static partial class Salla
    {
        public const string SourceType = "salla", Src = "salla";
        public const string Feature = "woocommerce";   // the same plans as the other store links, until it opens to merchants
        public const string ItemTitle = "داتا سلة: المنتجات والأسعار والمخزون (بتتحدث تلقائيًا)";
        public const string CodeField = "sellybot_code";   // the field's name in the app's settings form (Salla Partners)
        const string Dead = "الربط مع سلة وقف. شيل تطبيق Sellybot من متجرك على سلة وركّبه تاني.", CodeAbc = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        static readonly TimeSpan RefreshEvery = TimeSpan.FromHours(6), RenewBefore = TimeSpan.FromDays(4), CodeLife = TimeSpan.FromDays(2);
        const int PerMinute = 100;

        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(30) };
        static Salla()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("Sellybot/1.0 (+https://sellybot.online)");
        }
        static string Test { get { return (Web.Setting("SallaTestBase") ?? "").TrimEnd('/'); } }
        static string TokenUrl { get { return (Test.Length > 0 ? Test : "https://accounts.salla.sa") + "/oauth2/token"; } }
        static string Api { get { return (Test.Length > 0 ? Test : "https://api.salla.dev") + "/admin/v2"; } }
        static string ClientId { get { return (Web.Setting("SallaClientId") ?? "").Trim(); } }
        static string ClientSecret { get { return (Web.Setting("SallaClientSecret") ?? "").Trim(); } }
        static string HookSecret { get { return (Web.Setting("SallaHookSecret") ?? "").Trim(); } }
        public static bool Ready { get { return ClientId.Length > 0 && ClientSecret.Length > 0 && HookSecret.Length > 0; } }
        // the app has its prices in Salla's store: the merchant subscribes there, and the code is for an account with no plan too
        public static bool SellsHere(SqlConnection c) { return Ready && Billing.Get(c, "SallaPay") == "1"; }
        public static bool Open(SqlConnection c) { return Ready && Billing.Get(c, "SallaOpen") == "1"; }
        // the owner's page and its calls: everyone once it opens; until then only a store the admin already linked
        public static bool For(SqlConnection c, StoreInfo s) { return Ready && (Connected(s) || Open(c) || Shown(c, s)); }
        // a store the admin lets see the page before it opens (AppSettings "SallaShow" = store ids, "14,250"): Salla's reviewer's test account
        public static bool Shown(SqlConnection c, StoreInfo s) { return s != null && ("," + Regex.Replace(Billing.Get(c, "SallaShow") ?? "", @"\s", "") + ",").Contains("," + s.Id + ","); }
        public static bool Connected(StoreInfo s) { return s != null && s.SallaShop.HasValue; }
        public static bool TrackingOn(StoreInfo s) { return Connected(s) && s.SallaOrders; }   // off when the plan has no order tracking (PlanGate)

        // ---------- the tokens ----------
        class Creds { public long Shop; public string Auth, Refresh; public DateTime Until; }
        static Creds Load(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT Shop, Auth, Refresh, AuthUntil FROM dbo.SallaLinks WHERE StoreId=@s AND Auth IS NOT NULL", "@s", storeId))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                var k = new Creds { Shop = (long)r["Shop"], Auth = Secrets.Unprotect(r["Auth"] as string), Refresh = Secrets.Unprotect(r["Refresh"] as string),
                    Until = r["AuthUntil"] == DBNull.Value ? DateTime.MinValue : DateTime.SpecifyKind((DateTime)r["AuthUntil"], DateTimeKind.Utc) };
                return string.IsNullOrEmpty(k.Auth) ? null : k;
            }
        }
        static bool Good(Creds k, string rejected) { return rejected == null ? k.Until - DateTime.UtcNow > RenewBefore : k.Auth != rejected; }

        // ready to use: renewed 4 days before its end. rejected = the token Salla just refused, so it is renewed once (unless another call did).
        static async Task<Creds> Live(int storeId, string rejected = null)
        {
            Creds k; using (var c = Db.Open()) k = Load(c, storeId);
            if (k == null) throw new SallaException(Dead, 401, true);
            if (Good(k, rejected)) return k;
            // one renewal at a time over every worker of the site: the refresh token works once. The lock lives as long as this connection.
            using (var c = Db.Open())
            {
                string name = "salla-renew-" + k.Shop;
                using (var cmd = Db.Cmd(c, "DECLARE @r INT; EXEC @r = sp_getapplock @Resource=@n, @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=45000; SELECT @r;", "@n", name))
                {
                    cmd.CommandTimeout = 60;
                    if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) < 0) { if (rejected == null) return k; throw new SallaException("سلة مشغولة دلوقتي، جرّب كمان دقيقة.", 429); }
                }
                try
                {
                    k = Load(c, storeId);
                    if (k == null) throw new SallaException(Dead, 401, true);
                    if (Good(k, rejected)) return k;
                    Creds f;
                    try { f = await Refresh(k); }
                    catch (SallaException ex)
                    {
                        if (!ex.Gone) { if (rejected == null && k.Until > DateTime.UtcNow) return k; throw; }   // Salla is down: the old one still works
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.SallaLinks SET Auth=NULL, Refresh=NULL WHERE StoreId=@s; UPDATE dbo.Stores SET SallaStatus=@t WHERE Id=@s", "@s", storeId, "@t", "⚠️ " + Dead)) cmd.ExecuteNonQuery();
                        throw;
                    }
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.SallaLinks SET Auth=@a, Refresh=@r, AuthUntil=@u WHERE Shop=@z",
                        "@a", Secrets.Protect(f.Auth), "@r", Secrets.Protect(f.Refresh), "@u", f.Until, "@z", k.Shop)) cmd.ExecuteNonQuery();
                    return f;
                }
                finally { try { using (var cmd = Db.Cmd(c, "EXEC sp_releaseapplock @Resource=@n, @LockOwner='Session'", "@n", name)) cmd.ExecuteNonQuery(); } catch (Exception ex) { Log.Error(ex); } }
            }
        }

        static async Task<Creds> Refresh(Creds k)
        {
            HttpResponseMessage resp;
            try
            {
                var req = new HttpRequestMessage(HttpMethod.Post, TokenUrl) { Content = new FormUrlEncodedContent(new Dictionary<string, string> {
                    { "grant_type", "refresh_token" }, { "refresh_token", k.Refresh ?? "" }, { "client_id", ClientId }, { "client_secret", ClientSecret } }) };
                req.Headers.Accept.ParseAdd("application/json");
                resp = await Http.SendAsync(req);
            }
            catch (Exception ex) { Log.Error(ex); throw new SallaException("مقدرناش نوصل لسلة دلوقتي. جرّب كمان شوية."); }
            using (resp)
            {
                int code = (int)resp.StatusCode; string body = await resp.Content.ReadAsStringAsync(); var root = Parse(body);
                var f = new Creds { Shop = k.Shop, Auth = Str(root, "access_token"), Refresh = Str(root, "refresh_token"), Until = UntilOf(Num(root, "expires_in") ?? Num(root, "expires")) };
                if (code >= 200 && code < 300 && !string.IsNullOrEmpty(f.Auth) && !string.IsNullOrEmpty(f.Refresh)) return f;
                // never the body of a success (it holds tokens)
                string err = Str(root, "error") ?? "";
                Log.Error(new Exception("Salla token refresh -> " + code + ": " + (code >= 200 && code < 300 ? "no tokens" : Why(root, body))));
                throw new SallaException(err == "invalid_grant" ? Dead : "سلة رفضت تجديد الربط (" + code + ").", code, err == "invalid_grant");
            }
        }
        // "expires" is a moment (unix seconds) in the app's event and a length (seconds) in the token answer
        static DateTime UntilOf(decimal? n)
        {
            if (!(n > 0)) return DateTime.UtcNow.AddDays(13);
            return n > 1000000000m && n < 100000000000m ? DateTimeOffset.FromUnixTimeSeconds((long)n.Value).UtcDateTime : DateTime.UtcNow.AddSeconds((double)Math.Min(n.Value, 1209600m));
        }

        // Jobs.cs, once an hour: the links whose token ends soon (a store nobody chats with), and what was left unclaimed past its refresh token's month
        public static async Task Renew(SqlConnection c, CancellationToken ct)
        {
            if (!Ready || !Web.Allow("salla-renew", 1, TimeSpan.FromHours(1))) return;
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.SallaLinks WHERE StoreId IS NULL AND At < DATEADD(DAY,-30,SYSUTCDATETIME()); DELETE FROM dbo.SallaCodes WHERE Until < SYSUTCDATETIME();")) cmd.ExecuteNonQuery();
            var ids = new List<int>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 50 StoreId FROM dbo.SallaLinks WHERE StoreId IS NOT NULL AND Auth IS NOT NULL AND AuthUntil < @u ORDER BY AuthUntil", "@u", DateTime.UtcNow.Add(RenewBefore)))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
            foreach (var id in ids) { ct.ThrowIfCancellationRequested(); try { await Live(id); } catch (SallaException) { } }
        }

        // ---------- calls ----------
        static readonly ConcurrentDictionary<int, Queue<DateTime>> Calls = new ConcurrentDictionary<int, Queue<DateTime>>();
        static async Task Throttle(int storeId)
        {
            var q = Calls.GetOrAdd(storeId, _ => new Queue<DateTime>());
            for (int i = 0; i < 120; i++)
            {
                lock (q)
                {
                    var now = DateTime.UtcNow;
                    while (q.Count > 0 && now - q.Peek() >= TimeSpan.FromMinutes(1)) q.Dequeue();
                    if (q.Count < PerMinute) { q.Enqueue(now); return; }
                }
                await Task.Delay(1000);
            }
            throw new SallaException("سلة مشغولة دلوقتي، جرّب كمان دقيقة.", 429);
        }
        static Task<JsonElement> Get(int storeId, string path) { return Send(storeId, HttpMethod.Get, path, null); }
        static Task<JsonElement> Post(int storeId, string path, object body) { return Send(storeId, HttpMethod.Post, path, JsonSerializer.Serialize(body)); }
        static async Task<JsonElement> Send(int storeId, HttpMethod how, string path, string json)
        {
            string rejected = null;
            for (int attempt = 0; ; attempt++)
            {
                var k = await Live(storeId, rejected);
                await Throttle(storeId);
                var req = new HttpRequestMessage(how, Api + path);
                if (json != null) req.Content = new StringContent(json, Encoding.UTF8, "application/json");
                req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + k.Auth);
                req.Headers.TryAddWithoutValidation("Accept", "application/json"); req.Headers.TryAddWithoutValidation("Accept-Language", "ar");
                HttpResponseMessage resp;
                try { resp = await Http.SendAsync(req); }
                catch (TaskCanceledException) { throw new SallaException("سلة اتأخرت في الرد. جرّب كمان شوية."); }
                catch (Exception ex) { Log.Error(ex); throw new SallaException("مقدرناش نوصل لسلة دلوقتي. جرّب كمان شوية."); }
                using (resp)
                {
                    int code = (int)resp.StatusCode; string text = await resp.Content.ReadAsStringAsync();
                    if (code == 429 && attempt < 2)
                    {
                        var ra = resp.Headers.RetryAfter; var wait = ra != null && ra.Delta.HasValue ? ra.Delta.Value : TimeSpan.FromSeconds(20);
                        await Task.Delay(wait > TimeSpan.FromSeconds(65) ? TimeSpan.FromSeconds(65) : wait); continue;
                    }
                    if (code >= 500 && attempt < 1 && json == null) { await Task.Delay(2000); continue; }
                    var root = Parse(text);
                    if (code >= 200 && code < 300)
                    {
                        if (root.ValueKind != JsonValueKind.Object) throw new SallaException("سلة رجّعت رد مش مفهوم.", code);
                        return root;
                    }
                    string why = Why(root, text);
                    // an ended token is renewed once. A missing scope is a 401 too, and a new token doesn't help it.
                    if (code == 401 && rejected == null && why.IndexOf("scope", StringComparison.OrdinalIgnoreCase) < 0) { rejected = k.Auth; continue; }
                    if (code != 404) Log.Error(new Exception("Salla " + how + " " + Regex.Replace(path, @"\?.*$", "") + " -> " + code + ": " + why));
                    throw new SallaException(code == 401 || code == 403 ? Refused(why)
                        : code == 404 ? "مالقيناش ده في المتجر." : code == 429 ? "سلة مشغولة دلوقتي. جرّب كمان دقيقة." : "سلة رجّعت خطأ (" + code + ").", code);
                }
            }
        }
        static readonly Dictionary<string, string> ScopeName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "products", "المنتجات (Products)" }, { "orders", "الطلبات (Orders)" }, { "customers", "العملاء (Customers)" }, { "categories", "التصنيفات (Categories)" }, { "carts", "السلات (Carts)" },
            { "shipping", "الشحن (Shipping)" }, { "shippings", "الشحن (Shipping)" }, { "shipments", "الشحن (Shipping)" }, { "branches", "الفروع (Branches)" }, { "settings", "الإعدادات (Settings)" }, { "metadata", "البيانات الإضافية (Metadata)" } };
        // Salla names the missing permission in its answer («... one of those scopes: products.read»): say which one, else say its own words
        static string Refused(string why)
        {
            why = why ?? ""; int at = why.IndexOf("scope", StringComparison.OrdinalIgnoreCase); string n;
            var miss = at < 0 ? new List<string>() : Regex.Matches(why.Substring(at), @"([a-z_]+)\.read(_write)?", RegexOptions.IgnoreCase).Cast<Match>().Select(m => m.Groups[1].Value).Select(x => ScopeName.TryGetValue(x, out n) ? n : x).Distinct().Take(4).ToList();
            if (miss.Count > 0) return "التطبيق ناقصه صلاحية " + string.Join(" أو ", miss) + " على سلة. بعد ما تتضاف، شيل التطبيق من المتجر وركّبه تاني عشان الصلاحية الجديدة توصل.";
            string said = Cut(Regex.Replace(why, @"[<>\r\n]", " ").Trim(), 160);
            return "سلة رفضت الطلب: التطبيق ناقصه صلاحية، أو التاجر شال التطبيق من متجره." + (said.Length > 0 ? " رد سلة: " + said : "");
        }
        static JsonElement Parse(string text)
        {
            try { using (var d = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "null" : text)) return d.RootElement.Clone(); }
            catch (JsonException) { return default(JsonElement); }
        }
        static string Why(JsonElement root, string text)
        {
            var e = Prop(root, "error");
            string t = e.ValueKind == JsonValueKind.Object ? ((Str(e, "code") ?? "") + " " + (Str(e, "message") ?? "")).Trim() : ((Str(root, "error") ?? "") + " " + (Str(root, "error_description") ?? "")).Trim();
            return Cut(t.Length == 0 ? Regex.Replace(text ?? "", @"\s+", " ").Trim() : t, 200);
        }

        // ---------- linking ----------
        // null = fine, else why this store can't be linked
        // paid: the plan is bought in Salla, so what the account has now doesn't matter
        public static string Blocked(SqlConnection c, StoreInfo s, bool paid = false)
        {
            if (!paid && !PlanGate.Allows(c, s, Feature)) return "ربط سلة مش في الباقة الحالية.";
            if (PlanGate.BothBlocked(c, s, "salla")) return "المتجر مربوط بـ " + PlanGate.OtherStore(s, "salla") + "، والباقة بتسمح بنظام متجر واحد. افصله الأول.";
            return null;
        }
        // the code the owner writes in the app's settings in Salla: works once, for two days; the same one until then
        public static string Code(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT Code FROM dbo.SallaCodes WHERE StoreId=@s AND Until > DATEADD(HOUR,1,SYSUTCDATETIME())", "@s", storeId)) { var old = cmd.ExecuteScalar() as string; if (old != null) return old; }
            var sb = new StringBuilder("SB-"); var b = new byte[1];
            using (var rng = RandomNumberGenerator.Create())
                while (sb.Length < 13) { rng.GetBytes(b); if (b[0] < 256 / CodeAbc.Length * CodeAbc.Length) sb.Append(CodeAbc[b[0] % CodeAbc.Length]); }
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.SallaCodes WHERE StoreId=@s; INSERT INTO dbo.SallaCodes(StoreId, Code, Until) VALUES(@s, @c, @u)", "@s", storeId, "@c", sb.ToString(), "@u", DateTime.UtcNow.Add(CodeLife))) cmd.ExecuteNonQuery();
            return sb.ToString();
        }

        // «التوقيع»: HMAC-SHA256 of the body with the app's webhook secret
        public static bool SignedBySalla(byte[] body, string signature)
        {
            if (HookSecret.Length == 0 || string.IsNullOrWhiteSpace(signature)) return false;
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(HookSecret)))
                return Secrets.Same(Encoding.UTF8.GetBytes(string.Concat(h.ComputeHash(body).Select(x => x.ToString("x2")))), Encoding.UTF8.GetBytes(signature.Trim().ToLowerInvariant()));
        }

        // «Token», the portal's other choice: the secret itself in Authorization, with or without "Bearer"
        public static bool TokenOk(string authorization)
        {
            string a = (authorization ?? "").Trim(); if (a.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) a = a.Substring(7).Trim();
            return HookSecret.Length > 0 && a.Length > 0 && Secrets.Same(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(HookSecret));
        }

        // one signed message of Salla's. An error here = a 500, and Salla sends it again (3 times, 5 minutes apart).
        public static void Event(SqlConnection c, JsonElement root)
        {
            string e = Str(root, "event") ?? ""; long shop; var data = Prop(root, "data");
            if (!long.TryParse(Str(root, "merchant") ?? "", out shop) || shop <= 0) return;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.SallaLinks SET HeardAt=SYSUTCDATETIME() WHERE Shop=@z", "@z", shop)) cmd.ExecuteNonQuery();
            if (e == "app.store.authorize") Authorized(c, shop, data);
            else if (e == "app.settings.updated") Claim(c, shop, Str(Prop(data, "settings"), CodeField));
            else if (e.StartsWith("app.subscription.", StringComparison.Ordinal) || e.StartsWith("app.trial.", StringComparison.Ordinal)) PlanEvent(c, shop, e, data);   // SallaPlan.cs
            else if (e == "app.uninstalled") Uninstalled(c, shop);
            else if (e.StartsWith("abandoned.cart", StringComparison.Ordinal) || e == "shipment.created" || e == "shipment.updated")
            {
                var id = StoreOf(c, shop); if (!id.HasValue) return;
                if (e[0] == 'a') CartEvent(c, id.Value, e, data); else ShipmentEvent(id.Value, data);
            }
            else if (e.StartsWith("product.", StringComparison.Ordinal) || e.StartsWith("order.", StringComparison.Ordinal))
            {
                var id = StoreOf(c, shop); if (!id.HasValue) return;
                if (e[0] == 'p' || e == "order.created" || e == "order.cancelled") QueueResync(id.Value, 30);   // what changed is read from Salla itself
                if (e == "order.created" || e == "order.updated" || e == "order.status.updated" || e == "order.payment.updated" || e == "order.cancelled") OrderEvent(c, id.Value, e, data);
            }
        }
        // what the owner's page says about Salla's messages: when the last one came, and what became of the last order in them
        static void NoteHeard(SqlConnection c, int storeId, string note)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.SallaLinks SET OrderAt=SYSUTCDATETIME(), OrderNote=@n WHERE StoreId=@s", "@s", storeId, "@n", Cut(note, 300))) cmd.ExecuteNonQuery();
        }
        // a message whose signature didn't match ours: kept in memory only, and shown only while Salla is on trial (anyone can post here)
        static long _refused;
        internal static void Refused() { Interlocked.Exchange(ref _refused, DateTime.UtcNow.Ticks); }
        static Dictionary<string, object> Heard(SqlConnection c, StoreInfo s)
        {
            Func<object, string> iso = v => v is DateTime ? DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc).ToString("o") : "";
            long r = Interlocked.Read(ref _refused); var d = new Dictionary<string, object> { { "at", "" }, { "orderAt", "" }, { "order", "" }, { "refusedAt", r > 0 && !Open(c) ? new DateTime(r, DateTimeKind.Utc).ToString("o") : "" } };
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 HeardAt, OrderAt, OrderNote FROM dbo.SallaLinks WHERE StoreId=@s", "@s", s.Id))
            using (var q = cmd.ExecuteReader()) if (q.Read()) { d["at"] = iso(q["HeardAt"]); d["orderAt"] = iso(q["OrderAt"]); d["order"] = q["OrderNote"] as string ?? ""; }
            return d;
        }
        static int? StoreOf(SqlConnection c, long shop)
        {
            using (var cmd = Db.Cmd(c, "SELECT StoreId FROM dbo.SallaLinks WHERE Shop=@z", "@z", shop)) { var v = cmd.ExecuteScalar(); return v is int ? (int)v : (int?)null; }
        }
        static void Authorized(SqlConnection c, long shop, JsonElement data)
        {
            string a = Str(data, "access_token"), r = Str(data, "refresh_token");
            if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(r)) { Log.Error(new Exception("Salla app.store.authorize came without tokens")); return; }
            // a late second copy of an old message must not put back a refresh token that was already used
            using (var cmd = Db.Cmd(c, @"MERGE dbo.SallaLinks WITH (HOLDLOCK) AS t USING (SELECT @z AS Shop) AS x ON t.Shop=x.Shop
                WHEN MATCHED AND (t.Auth IS NULL OR t.AuthUntil <= @u) THEN UPDATE SET Auth=@a, Refresh=@r, AuthUntil=@u, At=SYSUTCDATETIME()
                WHEN NOT MATCHED THEN INSERT(Shop, Auth, Refresh, AuthUntil) VALUES(@z, @a, @r, @u);",
                "@z", shop, "@a", Secrets.Protect(a), "@r", Secrets.Protect(r), "@u", UntilOf(Num(data, "expires")))) cmd.ExecuteNonQuery();
            var id = StoreOf(c, shop); if (id.HasValue) Started(id.Value);
        }
        static void Claim(SqlConnection c, long shop, string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length != 13 || !Web.Allow("salla-code:" + shop, 20, TimeSpan.FromHours(1))) return;
            int store;
            using (var cmd = Db.Cmd(c, "SELECT StoreId FROM dbo.SallaCodes WHERE Code=@c AND Until > SYSUTCDATETIME()", "@c", code)) { var v = cmd.ExecuteScalar(); if (!(v is int)) return; store = (int)v; }
            var s = Db.StoreById(c, store);
            if (s == null || s.IsAdmin || s.Slug == SiteBot.Slug) return;
            string no = Blocked(c, s, HasSub(c, shop));
            if (no != null) { using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET SallaStatus=@t WHERE Id=@s", "@t", Cut("⚠️ " + no, 400), "@s", store)) cmd.ExecuteNonQuery(); return; }
            // the Salla owner wrote a fresh code of this account: the shop moves here, from any other account it was on
            var was = StoreOf(c, shop);
            using (var cmd = Db.Cmd(c, @"SET XACT_ABORT ON; BEGIN TRAN;
                DELETE FROM dbo.SallaCodes WHERE StoreId=@s;
                DELETE FROM dbo.KnowledgeItems WHERE SourceType=@k AND StoreId IN (SELECT Id FROM dbo.Stores WHERE SallaShop=@z AND Id<>@s);
                UPDATE dbo.Stores SET SallaShop=NULL, SallaUrl=NULL, SallaStatus=NULL, SallaSyncedAt=NULL, SallaCurrency=NULL WHERE SallaShop=@z AND Id<>@s;
                UPDATE dbo.SallaLinks SET StoreId=NULL WHERE StoreId=@s AND Shop<>@z;
                UPDATE dbo.SallaLinks SET StoreId=@s, CrmAt=CASE WHEN StoreId=@s THEN CrmAt END WHERE Shop=@z; IF @@ROWCOUNT=0 INSERT INTO dbo.SallaLinks(Shop, StoreId) VALUES(@z, @s);
                UPDATE dbo.Stores SET SallaShop=@z, SallaUrl=NULL, SallaStatus=@t, SallaSyncedAt=NULL, SallaCurrency=NULL WHERE Id=@s; COMMIT;",
                "@s", store, "@z", shop, "@k", SourceType, "@t", "⏳ بنسحب المنتجات…")) cmd.ExecuteNonQuery();
            Alone(c, shop, () => Give(c, shop));   // what he already pays for in Salla (SallaPlan.cs)
            Db.BumpVersion(c, store); if (was.HasValue && was.Value != store) Db.BumpVersion(c, was.Value);
            Started(store);
        }
        static void Started(int storeId) { HostingEnvironment.QueueBackgroundWorkItem(ct => SyncNow(storeId, ct)); }

        const string Clear = @"DELETE FROM dbo.KnowledgeItems WHERE StoreId=@s AND SourceType=@t;
            UPDATE dbo.Stores SET SallaShop=NULL, SallaUrl=NULL, SallaStatus=@st, SallaSyncedAt=NULL, SallaCurrency=NULL, AppOcOn=CASE WHEN ZidShop IS NULL THEN 0 ELSE AppOcOn END WHERE Id=@s; COMMIT;";
        // the merchant removed the app in Salla
        static void Uninstalled(SqlConnection c, long shop)
        {
            var id = StoreOf(c, shop);
            using (var cmd = Db.Cmd(c, "SET XACT_ABORT ON; BEGIN TRAN; DELETE FROM dbo.SallaLinks WHERE Shop=@z; UPDATE dbo.SallaSubs SET State='canceled' WHERE Shop=@z AND State='active'; " + (id.HasValue ? Clear : "COMMIT;"),
                "@z", shop, "@s", id ?? 0, "@t", SourceType, "@st", "التطبيق اتشال من متجرك على سلة.")) cmd.ExecuteNonQuery();
            if (id.HasValue) Db.BumpVersion(c, id.Value);
        }
        // the owner unlinks here: the app is still installed there, so its tokens wait a month for a new code
        public static void Disconnect(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SET XACT_ABORT ON; BEGIN TRAN; UPDATE dbo.SallaLinks SET StoreId=NULL, At=SYSUTCDATETIME() WHERE StoreId=@s; " + Clear, "@s", storeId, "@t", SourceType, "@st", DBNull.Value)) cmd.ExecuteNonQuery();
            Db.BumpVersion(c, storeId);
        }

        public static Dictionary<string, object> Describe(SqlConnection c, StoreInfo s)
        {
            return new Dictionary<string, object> { { "connected", Connected(s) }, { "shop", s.SallaShop.HasValue ? (object)s.SallaShop.Value : null }, { "url", s.SallaUrl ?? "" }, { "status", s.SallaStatus ?? "" },
                { "syncedAt", s.SallaSyncedAt.HasValue ? s.SallaSyncedAt.Value.ToString("o") : "" }, { "currency", s.SallaCurrency ?? "" },
                { "orders", TrackingOn(s) }, { "heard", Connected(s) ? Heard(c, s) : null }, { "blocked", Connected(s) ? null : Blocked(c, s, SellsHere(c)) }, { "pay", SellsHere(c) },   // pay: the plan is bought in Salla. why this store can't link now (its plan)
                { "confirm", new Dictionary<string, object> {
                    { "on", s.AppOcOn }, { "scope", s.AppOcScope }, { "whatsapp", !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber) },
                    { "follow", Followup.Json(c, s, "AppConfirms", Src) }, { "recent", Connected(s) ? (object)AppConfirm.Recent(c, s, Src) : new object[0] } } } };
        }

        // ---------- JSON ----------
        static string Str(JsonElement e, string n) { return EasyOrders.Str(e, n); }
        static decimal? Num(JsonElement e, string n) { return EasyOrders.Num(e, n); }
        static bool Bool(JsonElement e, string n) { return EasyOrders.Bool(e, n); }
        static List<JsonElement> Arr(JsonElement e, string n) { return EasyOrders.Arr(e, n); }
        static JsonElement Prop(JsonElement e, string n) { JsonElement v; return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out v) ? v : default(JsonElement); }
        static string Plain(JsonElement e, string n) { string t = Str(e, n); return string.IsNullOrWhiteSpace(t) ? null : WebUtility.HtmlDecode(t).Trim(); }
        static string Cut(string s, int n) { return EasyOrders.Cut(s, n); }
        static decimal? Money(JsonElement e, string n) { var v = Prop(e, n); return v.ValueKind == JsonValueKind.Object ? Num(v, "amount") : Num(e, n); }
        static string Cur(JsonElement e, string n) { return WooCommerce.CurText(Str(Prop(e, n), "currency")); }
    }
}
