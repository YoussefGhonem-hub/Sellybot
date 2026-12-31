// Zid (zid.sa), the Saudi store platform (the user, 2026-12-19): the first part, hidden from merchants until it has worked on the
// development store (Zid.Open: AppSettings "ZidOpen"=1). Until then only the admin links a store: api/zid-install.ashx.
//  * Connect (OAuth 2, Sellybot's own public app in the Zid Partner Dashboard): zid-install.ashx -> oauth.zid.sa/oauth/authorize ->
//    the merchant approves -> zid-callback.ashx?code&state -> POST oauth/token. «تفعيل» in Zid opens zid-install.ashx, which goes to
//    Zid's approval at once (Zid's rules for public apps, the second reason of its refusal on 2026-12-20): the account comes after it.
//    A shop we know comes back to its account; a new one gets a new account made from what Zid says (Provision), unless its email or
//    number is an account's already, or somebody is signed in here: then the owner signs in and says yes (Hold). The dashboard's own
//    button (?mine=1) links the account that is signed in.
//  * The plan is paid in Zid: ZidPlan.cs. Two tokens go with every call: "authorization"
//    (Authorization: Bearer) and "access_token" (X-Manager-Token; the products' API reads the same one as Access-Token).
//    The refresh token lives 1 year and changes with every refresh, so a link is renewed after 9 months, before it dies.
//  * Data: products, prices, options, stock and the shipping options' names become one data part (SourceType "zid"), refreshed by
//    our webhooks and every few hours while the chat is used.
//  * Order tracking in the chat (lookup_order), by the order's number or the phone.
//  * The confirmation on WhatsApp, «اتشحن», the abandoned carts and «زبايني»: ZidOrders.cs.
// Tokens are in dbo.ZidLinks, encrypted; the app's keys come from the GitHub secrets ZID_CLIENT_ID / ZID_CLIENT_SECRET (web.config).
// Docs: https://docs.zid.sa (every page also as .md). 60 calls a minute per store. "ZidTestBase" = a local fake (tests only).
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
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public class ZidException : Exception
    {
        public int Status; public bool Gone;   // Gone = the tokens are dead: the merchant has to link again
        public ZidException(string m, int status = 0, bool gone = false) : base(m) { Status = status; Gone = gone; }
    }

    public static partial class Zid
    {
        public const string SourceType = "zid", Src = "zid";
        public const string Feature = "woocommerce";   // the same plans as the other store links, until it opens to merchants
        public const string ItemTitle = "داتا Zid: المنتجات والأسعار والمخزون (بتتحدث تلقائيًا)";
        public const string CallbackPath = "/api/zid-callback.ashx", HookPath = "/api/zid-webhook.ashx";
        const string Cookie = "sb_zid", Dead = "الربط مع Zid اتلغى. اربط المتجر تاني.";
        static readonly TimeSpan RefreshEvery = TimeSpan.FromHours(6), RenewAfter = TimeSpan.FromDays(270), StateLife = TimeSpan.FromMinutes(15);
        const int PageSize = 50, MaxPages = 60, PerMinute = 50, MaxDescriptionChars = 1200, MaxVariable = 200;
        static readonly string[] Events = { "product.create", "product.update", "product.publish", "product.delete", "product.stock.update", "order.create", "order.status.update", "order.payment_status.update" };
        static readonly string[] CartEvents = { "abandoned_cart.created", "abandoned_cart.completed" };   // only with the abandoned carts scope: a store without it still gets the rest

        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(30) };
        static Zid()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("Sellybot/1.0 (+https://sellybot.online)");
        }
        static string Test { get { return (Web.Setting("ZidTestBase") ?? "").TrimEnd('/'); } }
        static string OAuth { get { return Test.Length > 0 ? Test : "https://oauth.zid.sa"; } }
        static string Api { get { return Test.Length > 0 ? Test : "https://api.zid.sa"; } }
        static string Key(string n) { var v = (Web.Setting(n) ?? "").Trim(); return v.StartsWith("PUT-", StringComparison.Ordinal) ? "" : v; }   // PUT-… = a config nobody filled in
        static string ClientId { get { return Key("ZidClientId"); } }
        static string ClientSecret { get { return Key("ZidClientSecret"); } }
        public static bool Ready { get { return ClientId.Length > 0 && ClientSecret.Length > 0; } }
        public static bool Open(SqlConnection c) { return Ready && Billing.Get(c, "ZidOpen") == "1"; }   // the dashboard offers it
        // the install link Zid itself sends a merchant (and its reviewer) to: works while the app is in review too, when the dashboard still says «قريب». "0" = shut
        public static bool Linkable(SqlConnection c) { return Ready && Billing.Get(c, "ZidOpen") != "0"; }

        public static bool Connected(StoreInfo s) { return s != null && s.ZidShop.HasValue; }
        public static bool TrackingOn(StoreInfo s) { return Connected(s) && s.ZidOrders; }   // ZidOrders: off only when the plan has no tracking (PlanGate.Apply)

        // ---------- the tokens ----------
        public class Creds { public int StoreId; public long Shop; public string Auth, Token, Refresh; public DateTime At; }
        static readonly ConcurrentDictionary<int, SemaphoreSlim> Gates = new ConcurrentDictionary<int, SemaphoreSlim>();

        public static Creds Saved(int storeId) { return Load(storeId); }   // StoreWipe: read before the rows go
        static Creds Load(int storeId)
        {
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, "SELECT Shop, Auth, Token, Refresh, TokenAt FROM dbo.ZidLinks WHERE StoreId=@s AND Auth IS NOT NULL", "@s", storeId))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                var k = new Creds { StoreId = storeId, Shop = (long)r["Shop"], Auth = Secrets.Unprotect(r["Auth"] as string), Token = Secrets.Unprotect(r["Token"] as string),
                    Refresh = Secrets.Unprotect(r["Refresh"] as string), At = DateTime.SpecifyKind((DateTime)r["TokenAt"], DateTimeKind.Utc) };
                return string.IsNullOrEmpty(k.Auth) || string.IsNullOrEmpty(k.Token) ? null : k;
            }
        }

        // ready to use: renewed when it is old. rejected = the token Zid just refused, so it is renewed once (unless another call did).
        static async Task<Creds> Live(int storeId, string rejected = null)
        {
            var k = Load(storeId);
            if (k == null) throw new ZidException(Dead, 401, true);
            if (rejected == null ? DateTime.UtcNow - k.At < RenewAfter : k.Auth != rejected) return k;
            var gate = Gates.GetOrAdd(storeId, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync();
            try
            {
                k = Load(storeId);
                if (k == null) throw new ZidException(Dead, 401, true);
                if (rejected == null ? DateTime.UtcNow - k.At < RenewAfter : k.Auth != rejected) return k;
                Creds f;
                try { f = await TokenCall(new Dictionary<string, string> { { "grant_type", "refresh_token" }, { "refresh_token", k.Refresh ?? "" } }); }
                catch (ZidException ex)
                {
                    if (!ex.Gone) { if (rejected == null) return k; throw; }   // Zid is down: an old token may still work
                    using (var c = Db.Open())
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.ZidLinks SET Auth=NULL, Token=NULL, Refresh=NULL WHERE StoreId=@s; UPDATE dbo.Stores SET ZidStatus=@t WHERE Id=@s", "@s", storeId, "@t", "⚠️ " + Dead)) cmd.ExecuteNonQuery();
                    throw;
                }
                f.StoreId = storeId; f.Shop = k.Shop;
                using (var c = Db.Open())
                using (var cmd = Db.Cmd(c, "UPDATE dbo.ZidLinks SET Auth=@a, Token=@t, Refresh=@r, TokenAt=SYSUTCDATETIME() WHERE StoreId=@s",
                    "@a", Secrets.Protect(f.Auth), "@t", Secrets.Protect(f.Token), "@r", Secrets.Protect(f.Refresh ?? k.Refresh ?? ""), "@s", storeId)) cmd.ExecuteNonQuery();
                return f;
            }
            finally { gate.Release(); }
        }

        // POST oauth/token (a code, or the refresh token): everything in the body, never in the address
        static async Task<Creds> TokenCall(Dictionary<string, string> form)
        {
            bool refresh = form["grant_type"] == "refresh_token";
            form["client_id"] = ClientId; form["client_secret"] = ClientSecret; form["redirect_uri"] = RedirectUri;
            HttpResponseMessage resp;
            try
            {
                var req = new HttpRequestMessage(HttpMethod.Post, OAuth + "/oauth/token") { Content = new FormUrlEncodedContent(form) };
                req.Headers.Accept.ParseAdd("application/json"); req.Headers.TryAddWithoutValidation("Accept-Language", "en");
                resp = await Http.SendAsync(req);
            }
            catch (Exception ex) { Log.Error(ex); throw new ZidException("مقدرناش نوصل لـ Zid دلوقتي. جرّب كمان شوية."); }
            using (resp)
            {
                int code = (int)resp.StatusCode; string body = await resp.Content.ReadAsStringAsync();
                JsonElement root = Parse(body);
                var k = new Creds { Auth = Str(root, "authorization") ?? Str(root, "Authorization"), Token = Str(root, "access_token"), Refresh = Str(root, "refresh_token"), At = DateTime.UtcNow };
                if (code >= 200 && code < 300 && !string.IsNullOrEmpty(k.Auth) && !string.IsNullOrEmpty(k.Token)) return k;
                // never the body of a success (it holds tokens): only its field names
                string why = code >= 200 && code < 300 ? "fields: " + (root.ValueKind == JsonValueKind.Object ? string.Join(",", root.EnumerateObject().Select(p => p.Name)) : "none") : Why(root, body);
                Log.Error(new Exception("Zid token " + form["grant_type"] + " -> " + code + ": " + why));
                bool deadToken = refresh && code == 400 && why.IndexOf("refresh token", StringComparison.OrdinalIgnoreCase) >= 0;
                bool badKeys = why.IndexOf("Client authentication", StringComparison.OrdinalIgnoreCase) >= 0;
                throw new ZidException(deadToken ? Dead : "Zid رفض الربط (" + code + (badKeys ? ": مفاتيح التطبيق مش مظبوطة" : "") + "). جرّب تاني.", code, deadToken);
            }
        }

        static string Origin
        {
            get
            {
                var h = (Web.Setting("CanonicalHost") ?? "").Trim();
                if (Test.Length > 0 && h.Length == 0) return (Web.Setting("ZidTestOrigin") ?? "http://localhost").TrimEnd('/');
                return "https://" + (h.Length > 0 ? h : "sellybot.online");
            }
        }
        static string RedirectUri { get { return Origin + CallbackPath; } }   // one of the app's URLs in the Partner Dashboard, letter by letter

        // ---------- calls ----------
        static readonly ConcurrentDictionary<int, Queue<DateTime>> Calls = new ConcurrentDictionary<int, Queue<DateTime>>();
        static async Task Throttle(int storeId)
        {
            var q = Calls.GetOrAdd(storeId, _ => new Queue<DateTime>());
            for (int i = 0; i < 180; i++)
            {
                lock (q)
                {
                    var now = DateTime.UtcNow;
                    while (q.Count > 0 && now - q.Peek() >= TimeSpan.FromMinutes(1)) q.Dequeue();
                    if (q.Count < PerMinute) { q.Enqueue(now); return; }
                }
                await Task.Delay(1000);
            }
            throw new ZidException("Zid مشغول دلوقتي، جرّب كمان دقيقة.", 429);
        }

        static Task<JsonElement> Call(int storeId, HttpMethod method, string path, object body = null, string lang = "ar") { return CallWith(storeId, null, method, path, body, lang); }
        // given = the tokens of a link being made (not saved yet)
        static async Task<JsonElement> CallWith(int storeId, Creds given, HttpMethod method, string path, object body, string lang)
        {
            string rejected = null;
            for (int attempt = 0; ; attempt++)
            {
                var k = given ?? await Live(storeId, rejected);
                await Throttle(storeId);
                var req = new HttpRequestMessage(method, Api + "/v1" + path);
                var h = req.Headers;
                h.TryAddWithoutValidation("Authorization", "Bearer " + k.Auth); h.TryAddWithoutValidation("X-Manager-Token", k.Token);
                h.TryAddWithoutValidation("Accept", "application/json"); h.TryAddWithoutValidation("Accept-Language", lang);
                if (path.StartsWith("/products", StringComparison.Ordinal))
                { h.TryAddWithoutValidation("Access-Token", k.Token); h.TryAddWithoutValidation("Store-Id", k.Shop.ToString(CultureInfo.InvariantCulture)); h.TryAddWithoutValidation("Role", "Manager"); }
                if (body != null) req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
                HttpResponseMessage resp;
                try { resp = await Http.SendAsync(req); }
                catch (TaskCanceledException) { throw new ZidException("Zid اتأخر في الرد. جرّب كمان شوية."); }
                catch (Exception ex) { Log.Error(ex); throw new ZidException("مقدرناش نوصل لـ Zid دلوقتي. جرّب كمان شوية."); }
                using (resp)
                {
                    int code = (int)resp.StatusCode; string text = await resp.Content.ReadAsStringAsync();
                    if (code == 429 && attempt < 2)
                    {
                        var ra = resp.Headers.RetryAfter; var wait = ra != null && ra.Delta.HasValue ? ra.Delta.Value : TimeSpan.FromSeconds(20);
                        await Task.Delay(wait > TimeSpan.FromSeconds(65) ? TimeSpan.FromSeconds(65) : wait); continue;
                    }
                    if (code >= 500 && attempt < 1 && method == HttpMethod.Get) { await Task.Delay(2000); continue; }
                    var root = Parse(text);
                    if (code >= 200 && code < 300)
                    {
                        if (root.ValueKind != JsonValueKind.Object && method == HttpMethod.Get) throw new ZidException("Zid رجّع رد مش مفهوم.", code);
                        return root;
                    }
                    string why = Why(root, text);
                    // an expired session: renewed once. A missing scope is a 401 too, and a new token doesn't help it.
                    if (code == 401 && given == null && rejected == null && why.IndexOf("scope", StringComparison.OrdinalIgnoreCase) < 0) { rejected = k.Auth; continue; }
                    if (code != 404) Log.Error(new Exception("Zid " + method + " " + Regex.Replace(path, @"\?.*$", "") + " -> " + code + ": " + why));
                    throw new ZidException(code == 401 || code == 403 ? "Zid رفض الطلب: التطبيق ناقصه صلاحية، أو التاجر شال التطبيق من متجره."
                        : code == 404 ? "مالقيناش ده في المتجر." : code == 429 ? "Zid مشغول دلوقتي. جرّب كمان دقيقة." : "Zid رجّع خطأ (" + code + ").", code);
                }
            }
        }

        static JsonElement Parse(string text)
        {
            try { using (var d = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "null" : text)) return d.RootElement.Clone(); }
            catch (JsonException) { return default(JsonElement); }
        }
        // the reason in an error's body (Zid's envelope, its validation form, or OAuth's own)
        static string Why(JsonElement root, string text)
        {
            var m = Prop(root, "message");
            string t = m.ValueKind == JsonValueKind.Object
                ? ((Str(m, "code") ?? "") + " " + (Str(m, "description") ?? "") + " " + string.Join("; ", Arr(m, "validations").Select(v => Str(v, "field")))).Trim()
                : Str(root, "error_description") ?? Str(root, "message") ?? Str(root, "error");
            return Cut(string.IsNullOrWhiteSpace(t) ? Regex.Replace(text ?? "", @"\s+", " ").Trim() : t, 200);
        }

        // ---------- linking ----------
        static string Sign(string payload)
        {
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes("zid-oauth|" + (Web.Setting("AuthSecret") ?? "")))) return B64(h.ComputeHash(Encoding.UTF8.GetBytes(payload)));
        }
        static string Rand() { var b = new byte[24]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return B64(b); }
        static string B64(byte[] b) { return Convert.ToBase64String(b).Replace('+', '-').Replace('/', '_').TrimEnd('='); }
        static bool Same(string a, string b) { return a != null && b != null && Secrets.Same(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b)); }

        // id = the account to link; 0 = whoever turns out to own the shop (the link started in Zid itself)
        public static void Authorize(HttpContext ctx, int id, bool admin)
        {
            string nonce = Rand(), payload = (admin ? "a" : "") + id + "." + nonce + "." + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            PutCookie(ctx, nonce, DateTime.UtcNow.Add(StateLife));
            ctx.Response.Redirect(OAuth + "/oauth/authorize?client_id=" + Uri.EscapeDataString(ClientId) + "&redirect_uri=" + Uri.EscapeDataString(RedirectUri)
                + "&response_type=code&state=" + Uri.EscapeDataString(payload + "." + Sign(payload)), false);
        }
        static void PutCookie(HttpContext ctx, string v, DateTime until)
        {
            ctx.Response.Cookies.Add(new HttpCookie(Cookie, v) { HttpOnly = true, Secure = ctx.Request.IsSecureConnection, Path = "/", Expires = until, SameSite = SameSiteMode.Lax });
        }
        // the store this answer is for (0 = not known yet), or -1: our signature, fresh, and the same browser that started it. admin = the super admin started it:
        // known from here, since the admin's own cookie (SameSite=Strict) doesn't come along when Zid sends the browser back
        public static int ReadState(HttpContext ctx, string state, out bool admin)
        {
            admin = false;
            var ck = ctx.Request.Cookies[Cookie]; string mine = ck == null ? null : ck.Value;
            PutCookie(ctx, "", DateTime.UtcNow.AddDays(-1));
            var p = (state ?? "").Split('.'); long at; int id;
            if (p.Length != 4 || string.IsNullOrEmpty(mine) || !Same(Sign(p[0] + "." + p[1] + "." + p[2]), p[3]) || !Same(mine, p[1])) return -1;
            bool a = p[0].StartsWith("a", StringComparison.Ordinal);
            if (!int.TryParse(a ? p[0].Substring(1) : p[0], out id) || id < 0 || (a && id == 0) || !long.TryParse(p[2], out at)) return -1;
            var age = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(at);
            if (age > StateLife || age < TimeSpan.FromMinutes(-2)) return -1;
            admin = a; return id;
        }

        // null = fine, else why this store can't be linked
        public static string Blocked(SqlConnection c, StoreInfo s)
        {
            if (!PlanGate.Allows(c, s, Feature)) return "ربط المتجر مش في باقة المتجر ده.";
            if (PlanGate.BothBlocked(c, s, "zid")) return "المتجر ده مربوط بـ " + PlanGate.OtherStore(s, "zid") + "، وباقته بتسمح بنظام واحد. افصله الأول.";
            return null;
        }

        // what Zid gave for one approval: the tokens, the shop, and who approved it
        public class Granted { public Creds K; public long Shop; public string Url, Currency, StoreName, UserName, Email, Mobile; }

        // the code becomes tokens at once, inside the callback (it lives 10 minutes and works once), and the shop is read with them
        public static async Task<Granted> Exchange(string code)
        {
            var k = await TokenCall(new Dictionary<string, string> { { "grant_type", "authorization_code" }, { "code", code } });
            var root = await CallWith(0, k, HttpMethod.Get, "/managers/account/profile", null, "ar");
            var user = Prop(root, "user"); var shop = Prop(user.ValueKind == JsonValueKind.Object ? user : root, "store");
            long id; if (!long.TryParse(Str(shop, "id") ?? "", out id)) throw new ZidException("Zid مابعتش بيانات المتجر. اتأكد إن صلاحية «الحساب» متفعلة في التطبيق.");
            string url = (Str(shop, "url") ?? Str(shop, "ssl") ?? "").Trim().TrimEnd('/'); Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != "https") url = null;
            k.Shop = id;
            return new Granted { K = k, Shop = id, Url = url, Currency = Cut(Str(Prop(shop, "currency"), "code"), 10),
                StoreName = Cut((Str(shop, "title") ?? Str(shop, "name") ?? "").Trim(), 80), UserName = Cut((Str(user, "name") ?? "").Trim(), 80),
                Email = Cut((Str(user, "email") ?? "").Trim(), 200), Mobile = Str(user, "mobile") ?? Str(shop, "phone") };
        }

        public static async Task Link(StoreInfo s, string code) { Bind(s, await Exchange(code)); }

        // the shop's tokens go to this account (a shop linked to another account is refused); what the shop pays for in Zid comes with it
        public static void Bind(StoreInfo s, Granted g)
        {
            var k = g.K;
            using (var c = Db.Open())
            {
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.ZidLinks WHERE Shop=@z AND StoreId<>@s", "@z", g.Shop, "@s", s.Id))
                    if ((int)cmd.ExecuteScalar() > 0) throw new ZidException("متجر Zid ده مربوط بحساب تاني على Sellybot. افصله من هناك الأول.");
                using (var cmd = Db.Cmd(c, @"SET XACT_ABORT ON; BEGIN TRAN;
                    DELETE FROM dbo.ZidLinks WHERE StoreId=@s;
                    INSERT INTO dbo.ZidLinks(StoreId, Shop, Auth, Token, Refresh, HookKey) VALUES(@s, @z, @a, @t, @r, @h);
                    UPDATE dbo.Stores SET ZidShop=@z, ZidUrl=@u, ZidStatus=@st, ZidSyncedAt=NULL, ZidCurrency=@cu WHERE Id=@s; COMMIT;",
                    "@s", s.Id, "@z", g.Shop, "@a", Secrets.Protect(k.Auth), "@t", Secrets.Protect(k.Token), "@r", Secrets.Protect(k.Refresh ?? ""), "@h", Rand(),
                    "@u", (object)Cut(g.Url, 300) ?? DBNull.Value, "@st", "⏳ بنسحب المنتجات…", "@cu", (object)g.Currency ?? DBNull.Value)) cmd.ExecuteNonQuery();
                Db.BumpVersion(c, s.Id);
                try { Alone(c, g.Shop, () => Give(c, g.Shop)); } catch (Exception ex) { Log.Error(ex); }   // what he already pays for in Zid (ZidPlan.cs)
            }
            int sid = s.Id;
            HostingEnvironment.QueueBackgroundWorkItem(async ct => { await PullSub(sid); await SyncNow(sid, ct, true); });
        }

        // the account a shop already belongs to (its link, or where its subscription went), or null
        public static StoreInfo OwnerOf(SqlConnection c, long shop)
        {
            var id = StoreOf(c, shop); var s = id.HasValue ? Db.StoreById(c, id.Value) : null;
            return s == null || s.IsAdmin || s.Slug == SiteBot.Slug ? null : s;
        }

        // a new shop: a new account on its free start, made from what Zid says (name, email, number), signed in on this browser.
        // null = it can't be made by itself (its email or number has an account already): Hold it for the owner to sign in.
        static readonly Regex EmailRx = new Regex(@"^[^@\s]{1,64}@[^@\s]+\.[^@\s]{2,}$");
        public static StoreInfo Provision(SqlConnection c, Granted g)
        {
            string email = EmailRx.IsMatch(g.Email ?? "") ? g.Email.ToLowerInvariant() : null, phone = AuthHandler.SignupPhone(g.Mobile ?? "");
            if (email != null) using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Stores WHERE OwnerEmail=@e", "@e", email)) if ((int)cmd.ExecuteScalar() > 0) return null;
            if (phone != null && AuthHandler.PhoneTaken(c, phone) != null) return null;
            string name = (g.StoreName ?? "").Length > 1 ? g.StoreName : (g.UserName ?? "").Length > 1 ? g.UserName : "متجري على Zid";
            int id = AuthHandler.Create(c, Cut(name, 60), AuthHandler.FreeSlug(c, name), email ?? "zid-" + g.Shop + "@sellybot.online", Rand() + Rand(), phone);
            SignupAlert.Fire(id, "zid");   // the team: «حساب جديد»
            return Db.StoreById(c, id);
        }

        // ---------- an approval waiting for its account: nothing is linked by a matching email or number (Zid's rules). The owner signs in
        // and says yes on zid-install.ashx?pending=1. 30 minutes; the tokens encrypted, the cookie only for this browser ----------
        const string HoldCookie = "sb_zidp";
        public static void Hold(HttpContext ctx, SqlConnection c, Granted g)
        {
            string nonce = Rand();
            string data = JsonSerializer.Serialize(new Dictionary<string, string> { { "a", g.K.Auth }, { "t", g.K.Token }, { "r", g.K.Refresh }, { "u", g.Url }, { "cu", g.Currency }, { "n", g.StoreName } });
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.ZidHolds WHERE Shop=@z OR At < DATEADD(MINUTE, -30, SYSUTCDATETIME()); INSERT INTO dbo.ZidHolds(Nonce, Shop, Data) VALUES(@n, @z, @d)",
                "@n", nonce, "@z", g.Shop, "@d", Secrets.Protect(data))) cmd.ExecuteNonQuery();
            ctx.Response.Cookies.Add(new HttpCookie(HoldCookie, nonce) { HttpOnly = true, Secure = ctx.Request.IsSecureConnection, Path = "/", Expires = DateTime.UtcNow.AddMinutes(30), SameSite = SameSiteMode.Lax });
        }
        public static Granted Held(HttpContext ctx, SqlConnection c)
        {
            var ck = ctx.Request.Cookies[HoldCookie]; string nonce = ck == null ? "" : ck.Value ?? "";
            if (nonce.Length < 20) return null;
            using (var cmd = Db.Cmd(c, "SELECT Shop, Data FROM dbo.ZidHolds WHERE Nonce=@n AND At > DATEADD(MINUTE, -30, SYSUTCDATETIME())", "@n", nonce))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                Dictionary<string, string> d;
                try { d = JsonSerializer.Deserialize<Dictionary<string, string>>(Secrets.Unprotect(r["Data"] as string) ?? ""); } catch (Exception) { return null; }
                if (d == null) return null;
                string v; Func<string, string> get = n => d.TryGetValue(n, out v) ? v : null;
                long shop = (long)r["Shop"];
                return new Granted { Shop = shop, Url = get("u"), Currency = get("cu"), StoreName = get("n"), K = new Creds { Shop = shop, Auth = get("a"), Token = get("t"), Refresh = get("r"), At = DateTime.UtcNow } };
            }
        }
        public static void Unhold(HttpContext ctx, SqlConnection c, long shop)
        {
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.ZidHolds WHERE Shop=@z", "@z", shop)) cmd.ExecuteNonQuery();
            ctx.Response.Cookies.Add(new HttpCookie(HoldCookie, "") { HttpOnly = true, Secure = ctx.Request.IsSecureConnection, Path = "/", Expires = DateTime.UtcNow.AddDays(-1), SameSite = SameSiteMode.Lax });
        }

        // ---------- our webhooks: each carries our own user and password (Basic), and a key of its own in the address in case that header is lost ----------
        static string HookSign(string key) { using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(key))) return B64(h.ComputeHash(Encoding.UTF8.GetBytes("zid-hook"))).Substring(0, 24); }
        static async Task SetupHooks(int storeId)
        {
            string slug, key;
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, "SELECT s.Slug, z.HookKey FROM dbo.Stores s JOIN dbo.ZidLinks z ON z.StoreId=s.Id WHERE s.Id=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader()) { if (!r.Read()) return; slug = (string)r[0]; key = (string)r[1]; }
            string target = Origin + HookPath + "?store=" + slug + "&k=" + HookSign(key);
            var have = await Hooks(storeId, null);
            Func<JsonElement, bool> good = w => Str(w, "target_url") == target && Str(w, "active") != "false" && Str(w, "active") != "0" && Str(w, "health_status") != "broken";
            var all = Events.Concat(CartEvents).ToList(); var miss = all.Where(e => !have.Any(w => Str(w, "event") == e && good(w))).ToList();
            if (miss.Count > 0)
            {
                await DropHooks(storeId, null, have.Where(w => !good(w) || !all.Contains(Str(w, "event"))).ToList());
                foreach (var e in miss)
                    try
                    {
                        await Call(storeId, HttpMethod.Post, "/managers/webhooks", new Dictionary<string, object> {
                            { "event", e }, { "target_url", target }, { "original_id", "sb-" + e }, { "username", "sellybot" }, { "password", key } }, "en");
                    }
                    catch (ZidException ex) when (!ex.Gone && Array.IndexOf(CartEvents, e) >= 0) { }
                have = await Hooks(storeId, null);
            }
            NoteHooks(storeId, true, Events.Count(e => have.Any(w => Str(w, "event") == e && good(w))) + "/" + Events.Length + " · " + string.Join("، ", have.Select(w => Str(w, "event") + " " + (Str(w, "health_status") ?? Str(w, "active")))));
        }
        static async Task<List<JsonElement>> Hooks(int storeId, Creds k) { return Arr(await CallWith(storeId, k, HttpMethod.Get, "/managers/webhooks", null, "en"), "data"); }   // only the ones our app made
        static async Task DropHooks(int storeId, Creds k, List<JsonElement> have)
        {
            foreach (var id in have.Select(w => Str(w, "original_id")).Where(x => !string.IsNullOrEmpty(x)).Distinct())
                try { await CallWith(storeId, k, HttpMethod.Delete, "/managers/webhooks?original_id=" + Uri.EscapeDataString(id), null, "en"); } catch (ZidException ex) when (!ex.Gone) { }
        }
        // what the last check found (check) or the last notice that came (HookAt + HookNote)
        internal static void NoteHooks(int storeId, bool check, string text)
        {
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, check ? "UPDATE dbo.ZidLinks SET HookCheckAt=SYSUTCDATETIME(), HookInfo=@t WHERE StoreId=@s" : "UPDATE dbo.ZidLinks SET HookAt=SYSUTCDATETIME(), HookNote=@t WHERE StoreId=@s", "@t", Cut(text, 400), "@s", storeId)) cmd.ExecuteNonQuery();
        }
        static async Task CheckHooks(int storeId, bool now)
        {
            if (!now)
                using (var c = Db.Open())
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.ZidLinks WHERE StoreId=@s AND HookCheckAt > DATEADD(HOUR, -6, SYSUTCDATETIME())", "@s", storeId)) if ((int)cmd.ExecuteScalar() > 0) return;
            try { await SetupHooks(storeId); }
            catch (Exception ex) { if (!(ex is ZidException)) Log.Error(ex); NoteHooks(storeId, true, "⚠️ " + ex.Message); }   // the products still come every few hours
        }
        public static async Task DropSaved(Creds k) { await DropHooks(k.StoreId, k, await Hooks(k.StoreId, k)); }
        // null = it's ours, else what was wrong
        public static string HookBad(SqlConnection c, StoreInfo s, string auth, string sign)
        {
            string key; using (var cmd = Db.Cmd(c, "SELECT HookKey FROM dbo.ZidLinks WHERE StoreId=@s", "@s", s.Id)) key = cmd.ExecuteScalar() as string;
            if (string.IsNullOrEmpty(key)) return "no key";
            if (Same(sign ?? "", HookSign(key))) return null;
            if (string.IsNullOrEmpty(auth)) return "no password";
            return Same(Regex.Replace(auth, "^Basic ", "", RegexOptions.IgnoreCase).Trim(), Convert.ToBase64String(Encoding.UTF8.GetBytes("sellybot:" + key))) ? null : "wrong password";
        }

        public static async Task Disconnect(int storeId)
        {
            try { var k = Load(storeId); if (k != null) await DropSaved(k); } catch (Exception ex) { if (!(ex is ZidException)) Log.Error(ex); }
            using (var c = Db.Open())
            {
                using (var cmd = Db.Cmd(c, @"DELETE FROM dbo.ZidLinks WHERE StoreId=@s; DELETE FROM dbo.KnowledgeItems WHERE StoreId=@s AND SourceType=@t;
                    UPDATE dbo.Stores SET ZidShop=NULL, ZidUrl=NULL, ZidStatus=NULL, ZidSyncedAt=NULL, ZidCurrency=NULL,
                      AppOcOn=CASE WHEN SallaShop IS NULL THEN 0 ELSE AppOcOn END WHERE Id=@s", "@s", storeId, "@t", SourceType)) cmd.ExecuteNonQuery();
                Db.BumpVersion(c, storeId);
            }
        }

        // ---------- the catalog ----------
        class Sync { public string Text; public int Products; }
        static async Task<Sync> Fetch(StoreInfo s, CancellationToken ct)
        {
            var res = new Sync(); var sb = new StringBuilder(); var seen = new HashSet<string>(); int variable = 0;
            for (int page = 1; page <= MaxPages; page++)
            {
                ct.ThrowIfCancellationRequested();
                var r = await Call(s.Id, HttpMethod.Get, "/products/?page=" + page + "&page_size=" + PageSize, null, "all-languages");
                int fresh = 0;
                foreach (var row in Arr(r, "results"))
                {
                    var p = row; string id = Str(p, "id");
                    if (id == null || !seen.Add(id)) continue;
                    fresh++;
                    if (!Bool(p, "is_published") || Bool(p, "is_draft") || Str(p, "structure") == "child") continue;
                    // the sizes / colours with their own prices and stock are only on the product's own page of the API
                    if ((Bool(p, "has_options") || Str(p, "structure") == "parent") && variable++ < MaxVariable)
                        try
                        {
                            var full = await Call(s.Id, HttpMethod.Get, "/products/" + Uri.EscapeDataString(id) + "/", null, "all-languages");
                            if (Str(full, "id") != null) p = full;
                        }
                        catch (ZidException ex) when (ex.Status != 401 && ex.Status != 403) { }
                    if (Append(sb, p)) res.Products++;
                }
                if (fresh == 0 || string.IsNullOrEmpty(Str(r, "next"))) break;
            }
            string ship = null;
            try { ship = await Shipping(s.Id); } catch (ZidException ex) when (!ex.Gone) { }
            var all = new StringBuilder("دي داتا المتجر على Zid. بتتحدث تلقائيًا من Zid نفسه، والكميات اللي فيها هي المتاح في المخزون.");
            if (!string.IsNullOrEmpty(s.ZidUrl)) all.Append("\nموقع المتجر: ").Append(s.ZidUrl);
            all.Append("\nعدد المنتجات: ").Append(res.Products);
            if (!string.IsNullOrEmpty(ship)) all.Append("\n\n# الشحن (من خيارات الشحن في Zid)").Append(ship);
            if (sb.Length > 0) all.Append("\n\n# المنتجات").Append(sb);
            res.Text = all.Length > KnowledgeHandler.MaxItemChars ? all.ToString(0, KnowledgeHandler.MaxItemChars) : all.ToString();
            return res;
        }

        static bool Append(StringBuilder sb, JsonElement p)
        {
            string name = Text(p, "name"); if (string.IsNullOrWhiteSpace(name)) return false;
            string cur = WooCommerce.CurText(Str(p, "currency"));
            sb.Append("\n\n## ").Append(name);
            var cats = Arr(p, "categories").Select(x => Text(x, "name")).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().Take(8).ToList();
            if (cats.Count > 0) sb.Append("\nالتصنيف: ").Append(string.Join("، ", cats));
            string sku = Str(p, "sku"); if (!string.IsNullOrWhiteSpace(sku) && !sku.StartsWith("Z.", StringComparison.Ordinal)) sb.Append("\nالكود: ").Append(sku.Trim());   // "Z.…" = made by Zid
            var vars = Arr(p, "variants").Where(v => !Bool(v, "is_draft")).ToList();
            if (vars.Count > 0)
                foreach (var v in vars.Take(100))
                {
                    var parts = Arr(v, "attributes").Select(a => ((Text(a, "name") ?? "") + " " + (Text(a, "value") ?? "")).Trim()).Where(x => x.Length > 0).ToList();
                    sb.Append("\n- ").Append(parts.Count > 0 ? string.Join("، ", parts) : "اختيار").Append(": السعر ").Append(PriceText(v, cur)).Append(" · ").Append(StockText(v));
                }
            else sb.Append("\nالسعر ").Append(PriceText(p, cur)).Append(" · ").Append(StockText(p));
            string sd = Shopify.HtmlToText(Text(p, "short_description")) ?? "", d = Shopify.HtmlToText(Text(p, "description")) ?? "";
            if (sd.Length > 0 && d.IndexOf(sd, StringComparison.Ordinal) < 0) d = sd + (d.Length > 0 ? "\n" + d : "");
            if (d.Length > MaxDescriptionChars) d = d.Substring(0, MaxDescriptionChars) + " …";
            if (d.Length > 0) sb.Append("\nالوصف: ").Append(d);
            string link = (Str(p, "html_url") ?? "").Trim();
            if (link.StartsWith("https://", StringComparison.Ordinal))
            {
                sb.Append("\nاللينك: ").Append(link);
                var img = Prop(Arr(p, "images").FirstOrDefault(), "image");
                ChatCards.Remember(link, name, Str(img, "medium") ?? Str(img, "full_size") ?? Str(img, "small"), PriceText(vars.Count > 0 && !(Num(p, "price") > 0) ? vars[0] : p, cur, true));
            }
            return true;
        }
        static string PriceText(JsonElement v, string cur, bool nowOnly = false)
        {
            decimal? price = Num(v, "price"), sale = Num(v, "sale_price");
            if (!(price > 0) && !(sale > 0)) return nowOnly ? null : "مش محدد";
            if (sale > 0 && (price == null || sale < price)) return EasyOrders.Money(sale, cur) + (price > 0 && !nowOnly ? " (بدل " + EasyOrders.Money(price, cur) + ")" : "");
            return EasyOrders.Money(price, cur);
        }
        static string StockText(JsonElement v)
        {
            if (Bool(v, "is_infinite")) return "متاح";
            var q = Num(v, "quantity"); if (q == null) return "متاح";
            return q <= 0 ? "خلصان" : "متاح (فاضل " + q.Value.ToString("0", CultureInfo.InvariantCulture) + ")";
        }
        // the options' names and where they reach. Their prices are worked out in Zid's own checkout, so none is written here.
        static async Task<string> Shipping(int storeId)
        {
            var sb = new StringBuilder();
            foreach (var o in Arr(await Call(storeId, HttpMethod.Get, "/managers/store/delivery-options?payload_type=simple"), "delivery_options").Take(20))
            {
                string n = Text(o, "name"); if (string.IsNullOrWhiteSpace(n) || Str(o, "shipping_method_status") == "disabled") continue;
                var cities = Arr(o, "select_cities").Select(x => Str(x, "ar_name") ?? Text(x, "name")).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
                sb.Append("\n- ").Append(n).Append(cities.Count == 0 ? "" : cities.Count > 40 ? " (" + cities.Count + " مدينة، منها: " + string.Join("، ", cities.Take(40)) + ")" : " (" + string.Join("، ", cities) + ")");
            }
            return sb.Length == 0 ? null : sb.Append("\nتكلفة الشحن بتتحسب في صفحة الدفع في المتجر: ماتقولش رقم مش مكتوب في ملفات صاحب المتجر.").ToString();
        }

        static void SetStatus(SqlConnection c, int storeId, bool synced, string status)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ZidStatus=@t" + (synced ? ", ZidSyncedAt=SYSUTCDATETIME()" : "") + " WHERE Id=@s AND ZidShop IS NOT NULL", "@t", Cut(status, 400), "@s", storeId)) cmd.ExecuteNonQuery();
        }
        static string Save(SqlConnection c, StoreInfo s, Sync r)
        {
            int? old = null;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.KnowledgeItems WHERE StoreId=@s AND SourceType=@t", "@s", s.Id, "@t", SourceType)) { var v = cmd.ExecuteScalar(); if (v is int) old = (int)v; }
            var err = KnowledgeHandler.CheckSize(c, s.Id, old ?? 0, r.Text) ?? Storage.CheckRoom(c, r.Text.Length);
            if (err != null) return err;
            string file = string.IsNullOrEmpty(s.ZidUrl) ? "Zid" : Regex.Replace(s.ZidUrl, "^https?://", "");
            if (old == null) KnowledgeHandler.Insert(c, s.Id, ItemTitle, SourceType, file, r.Text);
            else
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.KnowledgeItems SET Title=@ti, FileName=@f, Content=@c, UpdatedAt=SYSUTCDATETIME() WHERE Id=@id",
                    "@ti", ItemTitle, "@f", file, "@c", r.Text, "@id", old.Value)) cmd.ExecuteNonQuery();
                Db.BumpVersion(c, s.Id);
            }
            SetStatus(c, s.Id, true, r.Products + " منتج");
            return null;
        }

        static readonly ConcurrentDictionary<int, bool> Running = new ConcurrentDictionary<int, bool>(), Pending = new ConcurrentDictionary<int, bool>();
        public static void RefreshIfOld(StoreInfo s)
        {
            if (!Connected(s) || (s.ZidSyncedAt.HasValue && DateTime.UtcNow - s.ZidSyncedAt.Value < RefreshEvery)) return;
            int id = s.Id; HostingEnvironment.QueueBackgroundWorkItem(ct => SyncNow(id, ct));
        }
        public static void QueueResync(int storeId, int seconds)
        {
            if (!Pending.TryAdd(storeId, true)) return;
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try { await Task.Delay(TimeSpan.FromSeconds(seconds), ct); } catch { } finally { bool x; Pending.TryRemove(storeId, out x); }
                await SyncNow(storeId, ct);
            });
        }
        // hooks = look at our webhooks now too (else every few hours)
        public static async Task SyncNow(int storeId, CancellationToken ct, bool hooks = false)
        {
            if (!Running.TryAdd(storeId, true)) return;
            try
            {
                StoreInfo s; using (var c = Db.Open()) s = Db.StoreById(c, storeId);
                if (!Connected(s)) return;
                await CheckHooks(storeId, hooks);
                Sync r;
                try { r = await Fetch(s, ct); }
                catch (ZidException ex) { using (var c = Db.Open()) SetStatus(c, storeId, true, "⚠️ " + (ex.Gone ? "" : "آخر تحديث تلقائي فشل: ") + ex.Message); return; }
                using (var c = Db.Open())
                {
                    var now = Db.StoreById(c, storeId);
                    if (!Connected(now) || now.ZidShop != s.ZidShop) return;   // unlinked, or another shop, meanwhile
                    var err = Save(c, now, r);
                    if (err != null) SetStatus(c, storeId, true, "⚠️ " + err);
                    EasyOrders.AddOrigin(c, storeId, now.ZidUrl);   // the chat bubble may open on the store itself
                }
                AppProducts.Forget(storeId);   // «المنتجات» reads its list again
                HostingEnvironment.QueueBackgroundWorkItem(t => PullOrders(storeId, t));   // «زبايني» (ZidOrders.cs)
            }
            catch (Exception ex) { Log.Error(ex); try { using (var c = Db.Open()) SetStatus(c, storeId, true, "⚠️ آخر تحديث تلقائي فشل"); } catch { } }
            finally { bool x; Running.TryRemove(storeId, out x); }
        }

        // ---------- "where is my order?" ----------
        const string NoMatch = "البيانات دي مش مطابقة لأي أوردر. ماتقولش أي تفاصيل عن أي أوردر. اطلب من الزبون بلطف يتأكد من رقم الأوردر ورقم الموبايل أو الإيميل اللي طلب بيه. لو المشكلة فضلت، ماتقولش إن مالوش أوردر (ممكن يكون اتسجّل بإيد صاحب المتجر)، واعمل زي ما مكتوب في «خدمة الزباين».";
        const string Down = "مقدرناش نوصل لبيانات الأوردرات دلوقتي. اعتذر للزبون وانصحه يجرّب كمان شوية أو يكلّم المتجر.";

        static bool His(JsonElement o, string contact)
        {
            var cu = Prop(o, "customer"); var co = Prop(o, "consignee");
            return ShopifyAdmin.ContactMatches(contact, Str(cu, "email"), new[] { Str(cu, "mobile"), Str(co, "mobile") });
        }
        public static async Task<string> LookupOrder(StoreInfo s, string ip, string orderNumber, string contact, bool countAttempt = true)
        {
            if (!TrackingOn(s)) return "تتبع الأوردرات مش متاح في المتجر ده. انصح الزبون يكلّم المتجر مباشرة.";
            var blocked = countAttempt ? ShopifyAdmin.LookupBlocked(s.Id, ip) : null;
            if (blocked != null) return blocked;
            string num = Regex.Replace(ShopifyAdmin.ToLatinDigits(orderNumber ?? ""), @"\D", ""), want = (contact ?? "").Trim();
            if (num.Length == 0 || num.Length > 12 || want.Length < 5) return "محتاج رقم الأوردر (الرقم اللي ظهر للزبون لما طلب) ورقم الموبايل أو الإيميل اللي الطلب اتعمل بيه. اطلبهم من الزبون.";
            JsonElement o;
            try { o = Prop(await Call(s.Id, HttpMethod.Get, "/managers/store/orders/" + num + "/view"), "order"); }
            catch (ZidException ex) { return ex.Status == 404 || ex.Status == 400 || ex.Status == 422 ? NoMatch : Down; }
            if (o.ValueKind != JsonValueKind.Object || !His(o, want)) return NoMatch;

            var sb = new StringBuilder("البيانات مطابقة. ده الأوردر #").Append(Str(o, "id") ?? num);
            var at = When(o); if (at.HasValue) sb.Append(" (اتعمل يوم ").Append(at.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(")");
            sb.Append(":\n- الحالة: ").Append(StatusText(o));
            string ps = Str(o, "payment_status"), pn = Str(Prop(Prop(o, "payment"), "method"), "name");
            sb.Append("\n- الدفع: ").Append(ps == "paid" ? "مدفوع" : ps == "refunded" ? "الفلوس اترجعت" : "لسه ماتدفعش").Append(string.IsNullOrWhiteSpace(pn) ? "" : " (" + pn + ")");
            var items = Arr(o, "products").Select(p => Text(p, "name") + (Num(p, "quantity") > 1 ? " ×" + Num(p, "quantity").Value.ToString("0", CultureInfo.InvariantCulture) : "")).Take(10).ToList();
            if (items.Count > 0) sb.Append("\n- المنتجات: ").Append(string.Join("، ", items));
            var total = Num(o, "order_total"); if (total != null) sb.Append("\n- الإجمالي: ").Append(EasyOrders.Money(Math.Round(total.Value, 2), WooCommerce.CurText(Str(o, "currency_code"))));
            var m = Prop(Prop(o, "shipping"), "method"); var tr = Prop(m, "tracking");
            string by = Str(Prop(m, "courier"), "name") ?? Str(m, "name"), tn = Str(tr, "number"), tu = Str(tr, "url");
            if (!string.IsNullOrWhiteSpace(by)) sb.Append("\n- الشحن: ").Append(by);
            if (!string.IsNullOrWhiteSpace(tn)) sb.Append("\n- رقم الشحنة: ").Append(tn);
            if (tu != null && tu.StartsWith("https://", StringComparison.Ordinal)) sb.Append("\n- لينك متابعة الشحنة: ").Append(tu);
            return sb.Append("\nقول للزبون الحالة دي بكلام بسيط، ولو فيه لينك ابعته زي ما هو. ماتذكرش العنوان ولا أي حاجة مش مكتوبة هنا.").ToString();
        }
        public static async Task<List<OrderTracking.Found>> OrdersByPhone(StoreInfo s, string phone)
        {
            string d = Regex.Replace(phone ?? "", @"\D", "").TrimStart('0');
            // Zid finds an order by the whole number with its country (966500000005), never by a part of it: 05… and 5… = Saudi, 01… and 1… = Egyptian
            var terms = new List<string> { d.Length == 9 && d[0] == '5' ? "966" + d : d.Length == 10 && d[0] == '1' ? "20" + d : d }; if (terms[0] != d) terms.Add(d);
            var list = new List<JsonElement>();
            foreach (var t in terms)
            {
                list = Arr(await Call(s.Id, HttpMethod.Get, "/managers/store/orders?page=1&per_page=20&payload_type=simple&search_term=" + Uri.EscapeDataString(t)), "orders").Where(o => His(o, d)).ToList();
                if (list.Count > 0) break;
            }
            // another country's number typed without its code: the last 100 orders
            if (list.Count == 0) list = Arr(await Call(s.Id, HttpMethod.Get, "/managers/store/orders?page=1&per_page=100&payload_type=simple"), "orders").Where(o => His(o, d)).ToList();
            return list.Take(5).Select(o => new OrderTracking.Found { Sys = Src, No = "#" + Str(o, "id"), Status = StatusText(o), At = When(o) }).ToList();
        }
        static DateTime? When(JsonElement o)
        {
            DateTime d; return DateTime.TryParse(Str(o, "created_at") ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out d) ? d : (DateTime?)null;
        }
        static string StatusText(JsonElement o)
        {
            var st = Prop(o, "order_status");
            switch (Str(st, "code"))
            {
                case "new": return "وصل للمتجر ولسه ماتجهزش";
                case "preparing": return "بيتجهز";
                case "ready": return "جاهز ومستني الشحن";
                case "indelivery": return "خرج مع شركة الشحن للتوصيل";
                case "delivered": return "اتسلّم";
                case "cancelled": case "canceled": return "اتلغى";
                case "reversed": case "partially_reversed": return "راجع";
                case "reverse_in_progress": return "بيترجع";
                default: return Text(st, "name") ?? "مش معروفة";
            }
        }

        public static Dictionary<string, object> Describe(SqlConnection c, StoreInfo s, bool open = true)
        {
            bool on = Connected(s);
            return new Dictionary<string, object> { { "open", open }, { "connected", Connected(s) }, { "shop", s.ZidShop.HasValue ? (object)s.ZidShop.Value : null }, { "url", s.ZidUrl ?? "" }, { "status", s.ZidStatus ?? "" },
                { "syncedAt", s.ZidSyncedAt.HasValue ? s.ZidSyncedAt.Value.ToString("o") : "" }, { "currency", s.ZidCurrency ?? "" },
                { "orders", TrackingOn(s) }, { "confirm", !on ? null : new Dictionary<string, object> {   // the same shape as Salla's
                    { "on", s.AppOcOn }, { "scope", s.AppOcScope }, { "whatsapp", !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber) },
                    { "follow", Followup.Json(c, s, "AppConfirms", Src) }, { "recent", AppConfirm.Recent(c, s, Src) } } } };
        }

        // ---------- JSON ----------
        static string Str(JsonElement e, string n) { return EasyOrders.Str(e, n); }
        static decimal? Num(JsonElement e, string n) { return EasyOrders.Num(e, n); }
        static bool Bool(JsonElement e, string n) { return EasyOrders.Bool(e, n); }
        static List<JsonElement> Arr(JsonElement e, string n) { return EasyOrders.Arr(e, n); }
        static JsonElement Prop(JsonElement e, string n) { JsonElement v; return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out v) ? v : default(JsonElement); }
        // a text that is either plain or {"ar": ..., "en": ...}: the Arabic one first
        static string Text(JsonElement e, string n)
        {
            var v = Prop(e, n); string t = v.ValueKind == JsonValueKind.Object ? Str(v, "ar") : Str(e, n);
            if (string.IsNullOrWhiteSpace(t) && v.ValueKind == JsonValueKind.Object) t = Str(v, "en");
            return string.IsNullOrWhiteSpace(t) ? null : WebUtility.HtmlDecode(t).Trim();
        }
        static string Cut(string s, int n) { return EasyOrders.Cut(s, n); }

        // the look of every page below (LinkPage.cs)
        internal static void Page(HttpResponse res, int status, string tone, string title, string html) { LinkPage.Write(res, status, "zid", tone, title, html); }
        internal static string E(string s) { return LinkPage.E(s); }

        // the admin picks a store by its name or number: Sellybot's own stores, the sample ones and the closed ones aren't offered
        internal static void Pick(HttpResponse res, SqlConnection c, string find) { LinkPage.Pick(res, c, find, "zid"); }
    }

    // api/zid-install.ashx — where a link starts (the app's Redirection URL in Zid, or the admin's own ?store=<number>)
    public class ZidInstallHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; res.Cache.SetCacheability(HttpCacheability.NoCache);
            try
            {
                using (var c = Db.Open())
                {
                    if (!Zid.Ready) { Zid.Page(res, 404, LinkPage.Soon, "الصفحة دي مش متاحة دلوقتي", ""); return; }
                    // the super admin has a sign-in of their own (AdminAuth, SameSite=Strict): it only comes along from our own pages, where the admin
                    // opens ?store=<number>. Everyone else, «تفعيل» in Zid included, goes to Zid's approval at once: no page of ours before it
                    bool admin = AdminAuth.Valid(ctx, c) != null;
                    if (!admin)
                    {
                        var me = Me.Require(ctx, c);
                        if (req.QueryString["pending"] == "1") { Pending(ctx, c, me); return; }
                        if (!Zid.Linkable(c) && !Zid.Connected(me)) { Zid.Page(res, 403, LinkPage.Soon, "قريب", "<p>الربط مع Zid لسه بيتجرّب، وهيتفتح قريب.</p>" + LinkPage.Button("ارجع للوحة التحكم", "../dashboard.html")); return; }
                        if (!Web.Allow("zid-install:" + (me != null ? me.Id.ToString() : Web.FullIp(req)), 30, TimeSpan.FromHours(1))) { Zid.Page(res, 429, LinkPage.Bad, "استنى شوية", "<p>جرّبت كتير ورا بعض. استنى شوية وجرّب تاني.</p>"); return; }
                        // the dashboard's own button links the account signed in here; from Zid, the shop decides the account after the approval
                        bool mine = me != null && (req.QueryString["mine"] == "1" || req.QueryString["again"] == "1");
                        if (mine) { var no1 = Zid.Blocked(c, me); if (no1 != null && !Zid.Connected(me)) { Zid.Page(res, 403, LinkPage.Bad, "مش هينفع نربط دلوقتي", "<p>" + Zid.E(no1) + "</p>"); return; } }
                        Zid.Authorize(ctx, mine ? me.Id : 0, false);
                        return;
                    }
                    StoreInfo s;
                    {
                        int id;
                        if (!int.TryParse(req.QueryString["store"] ?? "", out id))
                        { Zid.Pick(res, c, req.QueryString["store"]); return; }
                        s = Db.StoreById(c, id);
                        // Sellybot's own assistant must never learn a merchant's products
                        if (s == null || s.IsAdmin || s.Slug == SiteBot.Slug) { Zid.Page(res, 404, LinkPage.Bad, "مفيش متجر بالرقم ده", LinkPage.Button("دوّر بالاسم", "?b=1")); return; }
                    }
                    string q = "store=" + s.Id;
                    if (Zid.Connected(s) && req.QueryString["again"] != "1")
                    {
                        bool pulling = (s.ZidStatus ?? "").StartsWith("⏳", StringComparison.Ordinal), warn = (s.ZidStatus ?? "").StartsWith("⚠", StringComparison.Ordinal);
                        Zid.Page(res, 200, pulling ? LinkPage.Wait : warn ? LinkPage.Bad : LinkPage.Ok, pulling ? "بنسحب المنتجات" : warn ? "مربوط، بس فيه مشكلة" : "المتجر مربوط",
                            "<p><b>" + Zid.E(s.Name) + "</b> مربوط بـ " + Zid.E(s.ZidUrl == null ? "متجر " + s.ZidShop : Regex.Replace(s.ZidUrl, "^https?://", "")) + "</p><div class=\"state\">" + Zid.E((s.ZidStatus ?? "").TrimStart('⏳', '⚠', '\uFE0F', ' ')) + "</div>" + (pulling ? "<script>setTimeout(function(){location.reload()},6000)</script>" : "")
                            + "<button data-a=\"sync\">اسحب المنتجات دلوقتي</button><button class=\"ghost\" data-go=\"?again=1&amp;" + q + "\">اربط تاني</button><button class=\"ghost\" data-a=\"unlink\">افصل</button><p id=\"m\" role=\"status\"></p>"
                            + "<script>document.querySelectorAll('button').forEach(function(b){b.onclick=function(){if(b.dataset.go){location=b.dataset.go;return}"
                            + "if(b.dataset.a==='unlink'&&!b.dataset.s){b.dataset.s=1;b.textContent='متأكد؟ دوس تاني عشان تفصل';return}"
                            + "var m=document.getElementById('m');b.disabled=true;m.textContent=b.dataset.a==='sync'?'بنسحب المنتجات…':'بنفصل…';"
                            + "fetch('zid.ashx?action='+b.dataset.a+'&" + q + "',{method:'POST',headers:{'X-Requested-With':'fetch'}}).then(function(r){if(!r.ok)throw 0;"
                            + "if(b.dataset.a==='unlink'){m.textContent='اتفصل.';return}location.href=location.pathname+'?" + q + "'}).catch(function(){b.disabled=false;m.textContent='ماتمّش، جرّب تاني.'})}})</script>");
                        return;
                    }
                    var no = Zid.Blocked(c, s);
                    if (no != null) { Zid.Page(res, 403, LinkPage.Bad, "مش هينفع نربط دلوقتي", "<p>" + Zid.E(no) + "</p>"); return; }
                    if (!Web.Allow("zid-install:admin", 30, TimeSpan.FromHours(1))) { Zid.Page(res, 429, LinkPage.Bad, "استنى شوية", "<p>جرّبت كتير ورا بعض. استنى شوية وجرّب تاني.</p>"); return; }
                    Zid.Authorize(ctx, s.Id, true);
                }
            }
            catch (Exception ex) { Log.Error(ex); Zid.Page(res, 500, LinkPage.Bad, "حصلت مشكلة", "<p>جرّب تاني بعد شوية.</p>"); }
        }

        // ?pending=1: an approval waiting for its account (Zid.Hold). GET asks the signed-in owner; POST (fetch) links it
        static void Pending(HttpContext ctx, SqlConnection c, StoreInfo me)
        {
            var res = ctx.Response; var g = Zid.Held(ctx, c);
            if (g == null) { Zid.Page(res, 410, LinkPage.Bad, "اللينك ده قديم", "<p>ابدأ من الأول: افتح Sellybot من صفحة التطبيقات في لوحة Zid.</p>"); return; }
            if (me == null) { Zid.Page(res, 401, LinkPage.Lock, "سجّل دخولك عشان نربط متجرك", "<p>إيميل أو رقم متجر Zid ده عليه حساب على Sellybot. ادخل بحسابك، وهنرجّعك هنا تأكد الربط.</p>" + LinkPage.Button("سجّل دخولك", "../dashboard.html?back=api/zid-install.ashx%3Fpending%3D1")); return; }
            var owner = Zid.OwnerOf(c, g.Shop);
            if (owner != null && owner.Id != me.Id) { Zid.Page(res, 403, LinkPage.Bad, "المتجر ده مربوط بحساب تاني", "<p>متجر Zid ده مربوط بحساب تاني على Sellybot. ادخل بالحساب ده، أو افصله من هناك الأول.</p>"); return; }
            if (ctx.Request.HttpMethod == "POST")
            {
                if (!Web.CsrfOk(ctx.Request)) { Web.Error(res, 400, "bad_request"); return; }
                try { Zid.Bind(me, g); } catch (ZidException ex) { Web.Error(res, 409, "zid", ex.Message); return; }
                Zid.Unhold(ctx, c, g.Shop);
                Web.Json(res, 200, new Dictionary<string, object> { { "ok", true } });
                return;
            }
            string shop = (g.StoreName ?? "").Length > 0 ? g.StoreName : g.Url != null ? Regex.Replace(g.Url, "^https?://", "") : "متجر " + g.Shop;
            Zid.Page(res, 200, LinkPage.Wait, "نربط متجرك بالحساب ده؟", "<p>متجر Zid: <b>" + Zid.E(shop) + "</b><br>حسابك على Sellybot: <b>" + Zid.E(me.Name) + "</b></p>"
                + "<button id=\"go\">أيوه، اربطهم</button><p id=\"m\" role=\"status\"></p>"
                + "<script>document.getElementById('go').onclick=function(){var b=this,m=document.getElementById('m');b.disabled=true;m.textContent='بنربط…';"
                + "fetch('zid-install.ashx?pending=1',{method:'POST',headers:{'X-Requested-With':'fetch'}}).then(function(r){if(!r.ok)throw 0;location.href='../dashboard.html#zid'})"
                + ".catch(function(){b.disabled=false;m.textContent='ماتمّش، جرّب تاني.'})}</script>");
        }
    }

    // api/zid-callback.ashx — Zid comes back with ?code&state
    public class ZidCallbackHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; res.Cache.SetCacheability(HttpCacheability.NoCache);
            try
            {
                if (!Zid.Ready) { Zid.Page(res, 404, LinkPage.Soon, "الصفحة دي مش متاحة دلوقتي", ""); return; }
                bool admin; int id = Zid.ReadState(ctx, req.QueryString["state"], out admin); string code = req.QueryString["code"] ?? "";
                if (id < 0) { Zid.Page(res, 403, LinkPage.Bad, "اللينك ده قديم", "<p>ابدأ الربط من الأول.</p>" + LinkPage.Button("ابدأ الربط", "zid-install.ashx")); return; }
                if (code.Length == 0 || code.Length > 14000) { Zid.Page(res, 400, LinkPage.Bad, "الربط ماتمّش", "<p>الموافقة ماوصلتش من Zid.</p>" + LinkPage.Button("جرّب تاني", "zid-install.ashx")); return; }
                if (id == 0) { await FromZid(ctx, code); return; }
                StoreInfo s;
                using (var c = Db.Open())
                {
                    var me = admin ? null : Me.Require(ctx, c); s = Db.StoreById(c, id);
                    if (s == null || (!admin && (me == null || me.Id != s.Id || !Zid.Linkable(c)))) { Zid.Page(res, 403, LinkPage.Lock, "سجّل دخولك الأول", "<p>ادخل بحسابك على Sellybot وابدأ الربط من الأول.</p>" + LinkPage.Button("سجّل دخولك", "../dashboard.html?back=api/zid-install.ashx")); return; }
                    var no = Zid.Blocked(c, s); if (no != null) { Zid.Page(res, 403, LinkPage.Bad, "مش هينفع نربط دلوقتي", "<p>" + Zid.E(no) + "</p>"); return; }
                }
                try { await Zid.Link(s, code); }
                catch (ZidException ex) { Zid.Page(res, 502, LinkPage.Bad, "الربط ماتمّش", "<p>" + Zid.E(ex.Message) + "</p>" + LinkPage.Button("جرّب تاني", "zid-install.ashx" + (admin ? "?store=" + s.Id : ""))); return; }
                Zid.Page(res, 200, LinkPage.Ok, "اتربط", "<p><b>" + Zid.E(s.Name) + "</b> بقى مربوط بـ Zid. بنسحب المنتجات دلوقتي، استنى دقيقة.</p>" + (admin ? LinkPage.Button("شوف الحالة", "zid-install.ashx?store=" + s.Id) : LinkPage.Button("افتح لوحة التحكم", "../dashboard.html#zid")));
            }
            catch (Exception ex) { Log.Error(ex); Zid.Page(res, 500, LinkPage.Bad, "حصلت مشكلة وإحنا بنربط", "<p>جرّب تاني بعد شوية.</p>"); }
        }

        // the link started in Zid (or with nobody signed in): the shop decides the account
        static async Task FromZid(HttpContext ctx, string code)
        {
            var res = ctx.Response; Zid.Granted g;
            try { g = await Zid.Exchange(code); }
            catch (ZidException ex) { Zid.Page(res, 502, LinkPage.Bad, "الربط ماتمّش", "<p>" + Zid.E(ex.Message) + "</p><p>افتح Sellybot تاني من صفحة التطبيقات في لوحة Zid.</p>"); return; }
            StoreInfo s; bool made = false;
            using (var c = Db.Open())
            {
                s = Zid.OwnerOf(c, g.Shop);
                if (s == null)
                {
                    // somebody signed in here, or an account with the same email or number: never linked without its owner saying so
                    if (Me.Require(ctx, c) == null) s = Zid.Provision(c, g);
                    if (s == null) { Zid.Hold(ctx, c, g); res.Redirect("zid-install.ashx?pending=1", false); return; }
                    made = true;
                }
            }
            try { Zid.Bind(s, g); }
            catch (ZidException ex) { Zid.Page(res, 502, LinkPage.Bad, "الربط ماتمّش", "<p>" + Zid.E(ex.Message) + "</p>"); return; }
            Web.SignIn(ctx, s.Id);
            string shop = (g.StoreName ?? "").Length > 0 ? g.StoreName : "متجرك";
            Zid.Page(res, 200, LinkPage.Ok, made ? "حسابك على Sellybot جاهز" : "متجرك مربوط",
                "<p>" + (made ? "عملنالك حساب على Sellybot باسم <b>" + Zid.E(s.Name) + "</b> وربطناه بـ <b>" + Zid.E(shop) + "</b>." : "<b>" + Zid.E(shop) + "</b> مربوط بحسابك <b>" + Zid.E(s.Name) + "</b>.")
                + " بنسحب منتجاتك دلوقتي، ودي بتاخد دقيقة.</p>"
                + "<p>الخطوة الجاية: اربط رقم واتساب متجرك من لوحة التحكم، عشان تأكيد الطلبات وتذكير السلة يشتغلوا.</p>"
                + (made ? "<p>عشان تدخل تاني: افتح Sellybot من صفحة التطبيقات في لوحة Zid، أو ادخل بإيميلك واعمل باسورد من «نسيت الباسورد؟».</p>" : "")
                + LinkPage.Button("افتح لوحة التحكم", "../dashboard.html#zid"));
        }
    }

    // api/zid.ashx?action=status|sync|unlink — the owner's own store, or &store=<number> for the admin
    public class ZidHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; string a = (req.QueryString["action"] ?? "status").ToLowerInvariant();
            try
            {
                StoreInfo s;
                using (var c = Db.Open())
                {
                    bool admin = req.QueryString["store"] != null && AdminAuth.Valid(ctx, c) != null;   // an admin who is also signed in as an owner: no ?store= = the owner
                    s = admin ? null : Me.Require(ctx, c);
                    if (!admin && s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (!admin && !Zid.Connected(s) && !Zid.Open(c)) { Web.Error(res, 404, "not_found"); return; }
                    int id; if (admin) s = int.TryParse(req.QueryString["store"] ?? "", out id) ? Db.StoreById(c, id) : null;
                    if (s == null) { Web.Error(res, 404, "not_found"); return; }
                }
                if (a == "status") { using (var c = Db.Open()) Web.Json(res, 200, Zid.Describe(c, s)); return; }
                if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                if (!Zid.Connected(s)) { Web.Error(res, 400, "not_linked"); return; }
                if (!Web.Allow("zid-act:" + s.Id, 40, TimeSpan.FromHours(1))) { Web.Error(res, 429, "too_many"); return; }
                if (a == "sync") await Zid.SyncNow(s.Id, CancellationToken.None, true);
                else if (a == "unlink") await Zid.Disconnect(s.Id);
                else if (a == "confirm") { using (var c = Db.Open()) AppConfirm.Turn(c, s.Id, req.QueryString["on"] == "1", req.QueryString["scope"]); }
                else { Web.Error(res, 400, "bad_request"); return; }
                using (var c = Db.Open()) Web.Json(res, 200, Zid.Describe(c, Db.StoreById(c, s.Id)));
            }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error"); }
        }
    }

    // api/zid-webhook.ashx?store=<slug> — a product, its stock or an order changed: the data is read again a little later
    public class ZidWebhookHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (req.HttpMethod != "POST") { res.StatusCode = 405; return; }
            string slug = (req.QueryString["store"] ?? "").ToLowerInvariant();
            try
            {
                using (var c = Db.Open())
                {
                    var s = Web.SlugRx.IsMatch(slug) ? Db.StoreBySlug(c, slug) : null;
                    if (!Zid.Connected(s)) { res.StatusCode = 401; return; }
                    if (!Web.Allow("zid-hook:" + s.Id, 900, TimeSpan.FromHours(1))) { res.StatusCode = 429; return; }
                    string bad = Zid.HookBad(c, s, req.Headers["Authorization"], req.QueryString["k"]), ev = Regex.Replace(req.Headers["Webhook-Event"] ?? "", @"[^\w.]", "");
                    Zid.NoteHooks(s.Id, false, (ev.Length > 60 ? ev.Substring(0, 60) : ev) + (bad == null ? " ok" : " refused: " + bad));
                    if (bad != null) { res.StatusCode = 401; return; }
                    JsonElement root = default(JsonElement);
                    if (req.ContentLength <= 2 * 1024 * 1024)
                        try { byte[] body; using (var ms = new System.IO.MemoryStream()) { req.InputStream.CopyTo(ms); body = ms.ToArray(); } using (var d = JsonDocument.Parse(body)) root = d.RootElement.Clone(); } catch (JsonException) { }
                    if (Zid.Event(c, s, ev, root)) Zid.QueueResync(s.Id, 30);   // the products are read from Zid itself
                    res.StatusCode = 200;
                }
            }
            catch (Exception ex) { Log.Error(ex); res.StatusCode = 500; }
        }
    }
}
