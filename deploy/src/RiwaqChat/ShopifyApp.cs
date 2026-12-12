// Sellybot's own Shopify app for one merchant («أبلكيشن شوبي فاي من حسابنا», 2026-12-12, the user): instead of the owner making an app
// in their own Dev Dashboard and pasting its keys, the admin makes an app named Sellybot for that store in Sellybot's Dev Dashboard
// (custom distribution: one store per app), and pastes its domain, Client ID, Client secret and install link in the store's box
// (admin.html / the admin app). The owner opens the link and presses Install in Shopify. Then:
//   1. Shopify (managed install: it shows the scopes and installs) opens the App URL, api/shopify-install.ashx?shop&hmac&host&timestamp.
//      We check the hmac with that store's app secret and send the browser to https://<shop>/admin/oauth/authorize (state signed, and
//      its nonce in a cookie).
//   2. The scopes are granted already, so Shopify comes straight back to the Redirect URL, api/shopify-callback.ashx?code&hmac&shop&state.
//      The code becomes an expiring offline token (1 hour) and a refresh token (90 days, a new one each refresh), both encrypted.
//   3. The store is then fully linked exactly like an owner's own app (ShopifyAdmin.For, the same webhooks and sync); only the token
//      comes from here (Access) instead of the client credentials grant, which can't reach a store outside Sellybot's organization.
// The app removed in Shopify (app/uninstalled) ends the link; «إلغاء الربط» in the dashboard drops the tokens and keeps the prepared app.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Data.SqlClient;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public static class ShopifyApp
    {
        public const string InstallPath = "/api/shopify-install.ashx", CallbackPath = "/api/shopify-callback.ashx";
        const string Cookie = "sb_shapp";
        static readonly TimeSpan StateLife = TimeSpan.FromMinutes(15);
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        static ShopifyApp() { Http.DefaultRequestHeaders.UserAgent.ParseAdd("Sellybot/1.0"); }

        // the owner sees this when the app's tokens stopped working (removed, or not used for 90 days)
        public const string Gone = "الربط مع Shopify وقف. افتح Sellybot من Settings ← Apps في Shopify (أو لينك التسطيب اللي وصلك) عشان يرجع يشتغل.";

        // ---------- the state of the prepared app ----------
        // "" none · waiting (not installed yet) · linked · expired (its tokens stopped working) · removed (uninstalled in Shopify)
        public static string State(StoreInfo s)
        {
            if (s == null || string.IsNullOrEmpty(s.ShopifyAppClientId)) return "";
            if (s.ShopifyOAuth && s.ShopifyClientId == s.ShopifyAppClientId) return s.ShopifyAppState == "expired" ? "expired" : "linked";
            return s.ShopifyAppState == "removed" ? "removed" : s.ShopifyAppState == "expired" ? "expired" : "waiting";
        }

        public static string AppUrl(string origin) { return origin + InstallPath; }
        public static string RedirectUrl(string origin) { return origin + CallbackPath; }

        // the admin's box: never the secret itself; the two URLs and the scopes to type in Sellybot's Dev Dashboard
        public static Dictionary<string, object> AdminJson(StoreInfo s, string origin)
        {
            return new Dictionary<string, object> {
                { "state", State(s) }, { "shop", s.ShopifyAppShop ?? "" }, { "clientId", s.ShopifyAppClientId ?? "" },
                { "hasSecret", !string.IsNullOrEmpty(s.ShopifyAppSecret) }, { "link", s.ShopifyInstallLink ?? "" },
                { "appUrl", AppUrl(origin) }, { "redirectUrl", RedirectUrl(origin) }, { "scopes", ShopifyAdmin.AppScopes } };
        }

        // the owner's dashboard (me.shopify.app): the install button while the app isn't linked
        public static Dictionary<string, object> OwnerJson(StoreInfo s)
        {
            var st = State(s);
            return st == "" ? null : new Dictionary<string, object> { { "state", st }, { "link", s.ShopifyInstallLink ?? "" }, { "shop", s.ShopifyAppShop ?? "" } };
        }

        // ---------- admin: shopify-app-save / shopify-app-clear ----------
        static readonly Regex ClientRx = new Regex("^[A-Za-z0-9_-]{8,100}$", RegexOptions.Compiled);

        public static void AdminSave(SqlConnection c, Dictionary<string, object> b, HttpResponse res, string origin)
        {
            var s = Web.Int(b, "id") is int id ? Db.StoreById(c, id) : null;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            string shop = ShopifyAdmin.NormalizeShop(Web.Str(b, "shop", 300));
            string clientId = (Web.Str(b, "clientId", 200) ?? "").Trim(), secret = (Web.Str(b, "secret", 300) ?? "").Trim(), link = (Web.Str(b, "link", 600) ?? "").Trim();
            if (shop == null) { Web.Error(res, 400, "bad_shop", "اكتب دومين متجره اللي آخره .myshopify.com (زي my-shop.myshopify.com)."); return; }
            if (!ClientRx.IsMatch(clientId)) { Web.Error(res, 400, "bad_client", "الـ Client ID مش مظبوط. انسخه زي ما هو من Settings بتاع الأبلكيشن في Dev Dashboard."); return; }
            bool sameApp = clientId == s.ShopifyAppClientId && !string.IsNullOrEmpty(s.ShopifyAppSecret);
            if (secret.Length == 0 && !sameApp) { Web.Error(res, 400, "bad_secret", "حط الـ Client secret بتاع الأبلكيشن ده."); return; }
            if (secret.Length > 0 && (secret.Length < 10 || secret.Length > 300 || secret.Contains(" "))) { Web.Error(res, 400, "bad_secret", "الـ Client secret مش مظبوط. انسخه زي ما هو من Settings بتاع الأبلكيشن."); return; }
            if (link.Length > 0)
            {
                Uri u;
                if (link.Length > 500 || !Uri.TryCreate(link, UriKind.Absolute, out u) || u.Scheme != "https" || !(u.Host == "shopify.com" || u.Host.EndsWith(".shopify.com") || u.Host.EndsWith(".myshopify.com")))
                { Web.Error(res, 400, "bad_link", "لينك التسطيب لازم يكون لينك Shopify (https://admin.shopify.com/...) زي ما طلع من Generate link."); return; }
            }
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Slug FROM dbo.Stores WHERE ShopifyAppShop=@sh AND Id<>@s", "@sh", shop, "@s", s.Id))
            {
                var other = cmd.ExecuteScalar() as string;
                if (other != null) { Web.Error(res, 409, "shop_taken", "الدومين ده متجهزله أبلكيشن على متجر تاني (" + other + ")."); return; }
            }
            // the live link through this same app keeps going; a new secret (rotated in Dev Dashboard) reaches it too
            bool live = s.ShopifyOAuth && s.ShopifyClientId == clientId;
            string box = secret.Length > 0 ? Secrets.Protect(secret) : null;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppShop=@sh, ShopifyAppClientId=@ci, ShopifyAppSecret=ISNULL(@se, ShopifyAppSecret), ShopifyInstallLink=@l,"
                + " ShopifyAppState=CASE WHEN @live=1 THEN ISNULL(NULLIF(ShopifyAppState,'waiting'),'linked') ELSE 'waiting' END, ShopifyAppAt=SYSUTCDATETIME(),"
                + " ShopifySecret=CASE WHEN @live=1 AND @se IS NOT NULL THEN @se ELSE ShopifySecret END WHERE Id=@s",
                "@sh", shop, "@ci", clientId, "@se", (object)box ?? DBNull.Value, "@l", link.Length > 0 ? (object)link : DBNull.Value, "@live", live, "@s", s.Id)) cmd.ExecuteNonQuery();
            if (live && box != null) ShopifyAdmin.Forget(ShopifyAdmin.For(s));
            Web.Json(res, 200, AdminJson(Db.StoreById(c, s.Id), origin));
        }

        public static void AdminClear(SqlConnection c, Dictionary<string, object> b, HttpResponse res, string origin)
        {
            var s = Web.Int(b, "id") is int id ? Db.StoreById(c, id) : null;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            if (s.ShopifyOAuth && s.ShopifyClientId == s.ShopifyAppClientId && !string.IsNullOrEmpty(s.ShopifyAppClientId))
            { Web.Error(res, 409, "linked", "المتجر متربط بالأبلكيشن ده دلوقتي. افصل الربط من لوحته الأول («🔑 ادخل كصاحب المتجر» ← Shopify ← إلغاء الربط)."); return; }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppShop=NULL, ShopifyAppClientId=NULL, ShopifyAppSecret=NULL, ShopifyInstallLink=NULL, ShopifyAppState=NULL, ShopifyAppAt=NULL WHERE Id=@s", "@s", s.Id)) cmd.ExecuteNonQuery();
            Web.Json(res, 200, AdminJson(Db.StoreById(c, s.Id), origin));
        }

        // ---------- Shopify's hmac on the App URL and the Redirect URL ----------
        // Every query parameter but hmac (and the old signature), sorted, joined as k=v&k=v, HMAC-SHA256 with the app's secret, hex.
        // Both the plain values and the URL-encoded ones are tried (Shopify's own libraries differ); nothing we send has characters
        // that the two would write differently.
        internal static bool HmacOk(NameValueCollection q, string secret)
        {
            string got = q["hmac"];
            if (string.IsNullOrEmpty(got) || string.IsNullOrEmpty(secret) || got.Length != 64) return false;
            var keys = q.AllKeys.Where(k => k != null && k != "hmac" && k != "signature").OrderBy(k => k, StringComparer.Ordinal).ToList();
            string plain = string.Join("&", keys.Select(k => k + "=" + q[k]));
            string enc = string.Join("&", keys.Select(k => Uri.EscapeDataString(k) + "=" + Uri.EscapeDataString(q[k] ?? "")));
            byte[] want = Hex(got.ToLowerInvariant());
            if (want == null) return false;
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(secret)))
                return Secrets.Same(h.ComputeHash(Encoding.UTF8.GetBytes(plain)), want) || Secrets.Same(h.ComputeHash(Encoding.UTF8.GetBytes(enc)), want);
        }
        static byte[] Hex(string s)
        {
            if (s.Length % 2 != 0 || !Regex.IsMatch(s, "^[0-9a-f]+$")) return null;
            var b = new byte[s.Length / 2];
            for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return b;
        }

        // ---------- the state through Shopify's authorize page: storeId.nonce.time.signature (signed with AuthSecret) ----------
        static string Sign(string payload)
        {
            var key = Web.Setting("AuthSecret");
            if (string.IsNullOrEmpty(key) || key.Length < 32) throw new InvalidOperationException("AuthSecret is not configured");
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(key)))
                return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes("shopify-app-state|" + payload))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
        internal static string MakeState(int storeId, out string nonce)
        {
            var b = new byte[16]; using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            nonce = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
            string payload = storeId + "." + nonce + "." + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return payload + "." + Sign(payload);
        }
        internal static bool ReadState(string state, out int storeId, out string nonce)
        {
            storeId = 0; nonce = null;
            var p = (state ?? "").Split('.');
            if (p.Length != 4) return false;
            string payload = p[0] + "." + p[1] + "." + p[2];
            if (!Secrets.Same(Encoding.ASCII.GetBytes(Sign(payload)), Encoding.ASCII.GetBytes(p[3]))) return false;
            long at; if (!int.TryParse(p[0], out storeId) || !long.TryParse(p[2], out at)) return false;
            var age = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(at);
            if (age > StateLife || age < TimeSpan.FromMinutes(-2)) return false;
            nonce = p[1];
            return true;
        }

        // ---------- the token ----------
        class Keep { public string Access, Refresh, Scopes; public DateTime? AccessExp, RefreshExp; }
        class Fresh { public string Access, Refresh, Scopes; public int? AccessSecs, RefreshSecs; }
        static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new ConcurrentDictionary<string, SemaphoreSlim>();

        // The access token for an OAuth-linked store, refreshed when it ends within 5 minutes or Shopify refused it (rejected = that
        // token; "*" = refresh anyway). One refresh at a time per app: the refresh token changes with every refresh, so two at once
        // would leave one of them with a dead token.
        public static async Task<ShopifyAdmin.TokenInfo> Access(ShopifyAdmin.Creds c, string rejected)
        {
            var gate = Gates.GetOrAdd(c.Shop + "|" + c.ClientId, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync();
            try
            {
                var k = Load(c);
                if (k == null || string.IsNullOrEmpty(k.Access)) throw new ShopifyException(Gone);
                bool live = !k.AccessExp.HasValue || k.AccessExp.Value > DateTime.UtcNow.AddMinutes(5);
                if (live && (rejected == null || (rejected != "*" && rejected != k.Access)))
                    return new ShopifyAdmin.TokenInfo { Token = k.Access, Scopes = k.Scopes ?? "", Expires = k.AccessExp ?? DateTime.UtcNow.AddHours(12) };
                if (string.IsNullOrEmpty(k.Refresh) || (k.RefreshExp.HasValue && k.RefreshExp.Value <= DateTime.UtcNow)) { Dead(c); throw new ShopifyException(Gone); }

                var t = await TokenCall(ShopifyAdmin.Base(c), new Dictionary<string, string> {
                    { "client_id", c.ClientId }, { "client_secret", c.Secret }, { "grant_type", "refresh_token" }, { "refresh_token", k.Refresh } }, true, c);
                Save(c.StoreId, c.ClientId, t);
                return Info(t);
            }
            finally { gate.Release(); }
        }

        static ShopifyAdmin.TokenInfo Info(Fresh t)
        {
            return new ShopifyAdmin.TokenInfo { Token = t.Access, Scopes = t.Scopes ?? "", Expires = t.AccessSecs.HasValue ? DateTime.UtcNow.AddSeconds(t.AccessSecs.Value) : DateTime.UtcNow.AddHours(12) };
        }

        static Keep Load(ShopifyAdmin.Creds c)
        {
            using (var db = Db.Open())
            using (var cmd = Db.Cmd(db, "SELECT ShopifyAccess, ShopifyAccessExp, ShopifyRefresh, ShopifyRefreshExp, ShopifyScopes FROM dbo.Stores WHERE Id=@s AND ShopifyClientId=@ci AND ShopifyOAuth=1", "@s", c.StoreId, "@ci", c.ClientId))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                return new Keep {
                    Access = Secrets.Unprotect(r["ShopifyAccess"] as string), Refresh = Secrets.Unprotect(r["ShopifyRefresh"] as string), Scopes = r["ShopifyScopes"] as string,
                    AccessExp = r["ShopifyAccessExp"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["ShopifyAccessExp"], DateTimeKind.Utc),
                    RefreshExp = r["ShopifyRefreshExp"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["ShopifyRefreshExp"], DateTimeKind.Utc) };
            }
        }

        // a refresh keeps the old refresh token when Shopify sends none (a non-expiring token has none)
        static void Save(int storeId, string clientId, Fresh t)
        {
            using (var db = Db.Open())
            using (var cmd = Db.Cmd(db, "UPDATE dbo.Stores SET ShopifyAccess=@a, ShopifyAccessExp=@ae, ShopifyRefresh=ISNULL(@r, ShopifyRefresh), ShopifyRefreshExp=CASE WHEN @r IS NULL THEN ShopifyRefreshExp ELSE @re END,"
                + " ShopifyScopes=ISNULL(@sc, ShopifyScopes) WHERE Id=@s AND ShopifyClientId=@ci AND ShopifyOAuth=1",
                "@a", Secrets.Protect(t.Access), "@ae", Exp(t.AccessSecs), "@r", t.Refresh != null ? (object)Secrets.Protect(t.Refresh) : DBNull.Value, "@re", Exp(t.RefreshSecs),
                "@sc", (object)t.Scopes ?? DBNull.Value, "@s", storeId, "@ci", clientId)) cmd.ExecuteNonQuery();
        }
        static object Exp(int? secs) { return secs.HasValue ? (object)DateTime.UtcNow.AddSeconds(secs.Value) : DBNull.Value; }

        // Shopify refused the refresh: the tokens are dead (the app was removed, or 90 days unused). The link stays on the store so the
        // owner sees why (Gone), and opening the app again in Shopify links it anew.
        static void Dead(ShopifyAdmin.Creds c)
        {
            try
            {
                using (var db = Db.Open())
                using (var cmd = Db.Cmd(db, "UPDATE dbo.Stores SET ShopifyAccess=NULL, ShopifyAccessExp=NULL, ShopifyRefresh=NULL, ShopifyRefreshExp=NULL, ShopifyAppState='expired', ShopifyStatus=@st WHERE Id=@s AND ShopifyClientId=@ci AND ShopifyOAuth=1",
                    "@st", "⚠️ " + Gone, "@s", c.StoreId, "@ci", c.ClientId)) cmd.ExecuteNonQuery();
                ShopifyAdmin.Forget(c);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // POST /admin/oauth/access_token (a code, or a refresh token). refresh: a refusal means the tokens are dead.
        static async Task<Fresh> TokenCall(string baseUrl, Dictionary<string, string> form, bool refresh, ShopifyAdmin.Creds c)
        {
            HttpResponseMessage resp;
            try
            {
                var req = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/admin/oauth/access_token") { Content = new FormUrlEncodedContent(form) };
                req.Headers.Accept.ParseAdd("application/json");
                resp = await Http.SendAsync(req);
            }
            catch (Exception ex) { Log.Error(ex); throw new ShopifyException("مقدرناش نوصل لـ Shopify دلوقتي. جرّب كمان شوية."); }
            using (resp)
            {
                string body = await resp.Content.ReadAsStringAsync();
                int code = (int)resp.StatusCode;
                if (!resp.IsSuccessStatusCode)
                {
                    Log.Error(new Exception("Shopify app token " + code + ": " + (body.Length > 200 ? body.Substring(0, 200) : body)));
                    if (refresh && (code == 400 || code == 401 || code == 403)) { Dead(c); throw new ShopifyException(Gone); }
                    throw new ShopifyException(refresh ? "Shopify رفضت تجديد الربط (" + code + "). جرّب كمان شوية." : "Shopify رفضت الربط (" + code + "). افتح لينك التسطيب تاني وجرّب.");
                }
                var t = new Fresh();
                try
                {
                    using (var doc = JsonDocument.Parse(body))
                    {
                        var r = doc.RootElement; JsonElement v;
                        if (r.TryGetProperty("access_token", out v) && v.ValueKind == JsonValueKind.String) t.Access = v.GetString();
                        if (r.TryGetProperty("refresh_token", out v) && v.ValueKind == JsonValueKind.String) t.Refresh = v.GetString();
                        if (r.TryGetProperty("scope", out v) && v.ValueKind == JsonValueKind.String) t.Scopes = v.GetString();
                        if (r.TryGetProperty("expires_in", out v) && v.ValueKind == JsonValueKind.Number && v.GetInt32() > 0) t.AccessSecs = v.GetInt32();
                        if (r.TryGetProperty("refresh_token_expires_in", out v) && v.ValueKind == JsonValueKind.Number && v.GetInt32() > 0) t.RefreshSecs = v.GetInt32();
                    }
                }
                catch (JsonException) { }
                if (string.IsNullOrEmpty(t.Access)) throw new ShopifyException("Shopify مارجّعتش مفتاح دخول. جرّب تاني.");
                return t;
            }
        }

        // ---------- the two pages Shopify opens ----------
        internal static StoreInfo ByShop(SqlConnection c, string shop, NameValueCollection q)
        {
            var ids = new List<int>();
            using (var cmd = Db.Cmd(c, "SELECT Id FROM dbo.Stores WHERE ShopifyAppShop=@sh AND ShopifyAppClientId IS NOT NULL", "@sh", shop))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r["Id"]);
            foreach (var id in ids)
            {
                var s = Db.StoreById(c, id);
                if (s != null && HmacOk(q, Secrets.Unprotect(s.ShopifyAppSecret))) return s;
            }
            return null;
        }

        // the store's dashboard, on its Shopify page, with how it went
        internal static void Back(HttpResponse res, string key, string message = null)
        {
            res.Redirect("../dashboard.html?shopify=" + Uri.EscapeDataString(key) + (message != null ? "&shopifyMsg=" + Uri.EscapeDataString(message.Length > 400 ? message.Substring(0, 400) : message) : "") + "#shopify", false);
        }

        internal static void Page(HttpResponse res, int status, string text)
        {
            res.StatusCode = status; res.TrySkipIisCustomErrors = true;
            res.ContentType = "text/html"; res.Charset = "utf-8";
            res.AddHeader("Referrer-Policy", "no-referrer");
            res.Write("<!doctype html><html lang=\"ar\" dir=\"rtl\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\"><title>Sellybot</title></head>"
                + "<body style=\"font-family:system-ui,sans-serif;text-align:center;margin:3em 1em;line-height:1.8\"><p>" + HttpUtility.HtmlEncode(text) + "</p>"
                + "<p><a href=\"../dashboard.html#shopify\">افتح لوحة Sellybot</a></p></body></html>");
        }

        // A plan that has no Shopify link, or another store system already linked on a one-system plan: the reason, else null
        internal static string Blocked(SqlConnection c, StoreInfo s)
        {
            if (!PlanGate.Allows(c, s, "shopify")) return "locked";
            if (PlanGate.BothBlocked(c, s, "shopify")) return "both";
            return null;
        }

        internal static void SetCookie(HttpContext ctx, string nonce)
        {
            var ck = new HttpCookie(Cookie, nonce) { HttpOnly = true, Secure = ctx.Request.IsSecureConnection, Path = "/", Expires = DateTime.UtcNow.Add(StateLife) };
            ck.SameSite = SameSiteMode.Lax;   // Shopify sends the browser back with a top-level GET: a Lax cookie goes with it
            ctx.Response.Cookies.Add(ck);
        }
        internal static string TakeCookie(HttpContext ctx)
        {
            var v = ctx.Request.Cookies[Cookie] != null ? ctx.Request.Cookies[Cookie].Value : null;
            var ck = new HttpCookie(Cookie, "") { HttpOnly = true, Secure = ctx.Request.IsSecureConnection, Path = "/", Expires = DateTime.UtcNow.AddDays(-1) };
            ck.SameSite = SameSiteMode.Lax;
            ctx.Response.Cookies.Add(ck);
            return v;
        }

        // the code from the callback -> the tokens -> the store linked through this app (then the catalog, the webhooks, «مبروك الربط»).
        // Returns null when all went well, otherwise what the owner should read (the link may already stand: a failed first sync).
        internal static async Task<string> Link(SqlConnection c, StoreInfo s, string code, string origin)
        {
            string secret = Secrets.Unprotect(s.ShopifyAppSecret);
            var probe = new ShopifyAdmin.Creds { StoreId = s.Id, Shop = s.ShopifyAppShop, ClientId = s.ShopifyAppClientId, Secret = secret, Slug = s.Slug, OAuth = true };
            var t = await TokenCall(ShopifyAdmin.Base(probe), new Dictionary<string, string> {
                { "client_id", s.ShopifyAppClientId }, { "client_secret", secret }, { "code", code }, { "expiring", "1" } }, false, probe);
            string scopes = t.Scopes ?? ShopifyAdmin.AppScopes;
            bool orders = ShopifyAdmin.Has(scopes, "read_orders") && PlanGate.Allows(c, s, "tracking");   // order tracking is on when the plan has it
            ShopifyAdmin.Forget(ShopifyAdmin.For(s));   // whatever token the store had before (the owner's own app, or an older one)
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyShop=@sh, ShopifyClientId=@ci, ShopifySecret=ShopifyAppSecret, ShopifyScopes=@sc, ShopifyOrders=@o, ShopifyWebhooks=0,"
                + " ShopifyOAuth=1, ShopifyAccess=@a, ShopifyAccessExp=@ae, ShopifyRefresh=@r, ShopifyRefreshExp=@re, ShopifyAppState='linked', ShopifyAppAt=SYSUTCDATETIME() WHERE Id=@s",
                "@sh", s.ShopifyAppShop, "@ci", s.ShopifyAppClientId, "@sc", scopes, "@o", orders, "@a", Secrets.Protect(t.Access), "@ae", Exp(t.AccessSecs),
                "@r", t.Refresh != null ? (object)Secrets.Protect(t.Refresh) : DBNull.Value, "@re", Exp(t.RefreshSecs), "@s", s.Id)) cmd.ExecuteNonQuery();

            s = Db.StoreById(c, s.Id);
            var creds = ShopifyAdmin.For(s);
            if (creds == null) return "حصلت مشكلة وإحنا بنحفظ الربط. جرّب تاني.";
            string why = null;
            try
            {
                Shopify.SyncResult r;
                using (var cts = new CancellationTokenSource(TimeSpan.FromMinutes(4))) r = await ShopifyAdmin.FetchCatalog(creds, cts.Token);
                why = Shopify.Save(c, s.Id, r);
                if (why != null) Shopify.SetStatus(c, s.Id, r.Domain, true, "⚠️ " + why);
            }
            catch (ShopifyException ex) { why = ex.Message; Shopify.SetStatus(c, s.Id, s.ShopifyAppShop, true, "⚠️ " + ex.Message); }
            catch (Exception ex) { Log.Error(ex); why = "اتربط، بس مقدرناش نسحب المنتجات دلوقتي. دوس «🔄 حدّث دلوقتي» كمان شوية."; Shopify.SetStatus(c, s.Id, s.ShopifyAppShop, true, "⚠️ " + why); }
            try { await KnowledgeHandler.ShopifyLinked(c, Db.StoreById(c, s.Id), creds, scopes, origin); } catch (Exception ex) { Log.Error(ex); }
            return why;
        }

        // app/uninstalled: the owner removed Sellybot's app in Shopify; its token is dead already. The link ends like «إلغاء الربط».
        public static void Uninstalled(SqlConnection c, StoreInfo s)
        {
            if (s == null || !s.ShopifyOAuth) return;
            ShopifyAdmin.Forget(ShopifyAdmin.For(s));
            Shopify.Disconnect(c, s.Id);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppState=CASE WHEN ShopifyAppClientId IS NULL THEN NULL ELSE 'removed' END WHERE Id=@s", "@s", s.Id)) cmd.ExecuteNonQuery();
        }
    }

    // api/shopify-install.ashx — the App URL of Sellybot's app for a store: Shopify opens it after Install (and from Settings ← Apps)
    public class ShopifyInstallHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        public override Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { res.StatusCode = 503; return Task.CompletedTask; }
            try
            {
                string raw = (req.QueryString["shop"] ?? "").Trim().ToLowerInvariant();
                string shop = ShopifyAdmin.NormalizeShop(raw);
                if (shop == null || shop != raw || string.IsNullOrEmpty(req.QueryString["hmac"]))
                { ShopifyApp.Page(res, 400, "الصفحة دي بتتفتح من Shopify بس. افتح Sellybot من Settings ← Apps في متجرك على Shopify."); return Task.CompletedTask; }
                using (var c = Db.Open())
                {
                    var s = ShopifyApp.ByShop(c, shop, req.QueryString);
                    if (s == null) { ShopifyApp.Page(res, 403, "مالقيناش الأبلكيشن ده متجهز لمتجرك. كلّم دعم Sellybot."); return Task.CompletedTask; }
                    if (ShopifyApp.State(s) == "linked") { ShopifyApp.Back(res, "ok"); return Task.CompletedTask; }   // opened from Settings ← Apps: already linked
                    var no = ShopifyApp.Blocked(c, s);
                    if (no != null) { ShopifyApp.Back(res, no); return Task.CompletedTask; }
                    if (!Web.Allow("shapp-install:" + s.Id, 30, TimeSpan.FromHours(1))) { ShopifyApp.Page(res, 429, "جرّبت كتير، استنى شوية وجرّب تاني."); return Task.CompletedTask; }
                    string nonce, state = ShopifyApp.MakeState(s.Id, out nonce);
                    ShopifyApp.SetCookie(ctx, nonce);
                    var creds = new ShopifyAdmin.Creds { Shop = shop };
                    res.Redirect(ShopifyAdmin.Base(creds) + "/admin/oauth/authorize?client_id=" + Uri.EscapeDataString(s.ShopifyAppClientId)
                        + "&scope=" + Uri.EscapeDataString(ShopifyAdmin.AppScopes) + "&redirect_uri=" + Uri.EscapeDataString(ShopifyApp.RedirectUrl(WaAccount.Origin(req)))
                        + "&state=" + Uri.EscapeDataString(state), false);
                }
            }
            catch (Exception ex) { Log.Error(ex); ShopifyApp.Page(res, 500, "حصلت مشكلة. جرّب تاني بعد شوية."); }
            return Task.CompletedTask;
        }
    }

    // api/shopify-callback.ashx — the Redirect URL: Shopify comes back with ?code&hmac&shop&state&timestamp
    public class ShopifyCallbackHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { res.StatusCode = 503; return; }
            try
            {
                int storeId; string nonce;
                string cookie = ShopifyApp.TakeCookie(ctx);
                if (!ShopifyApp.ReadState(req.QueryString["state"], out storeId, out nonce) || string.IsNullOrEmpty(cookie) || !Secrets.Same(Encoding.ASCII.GetBytes(cookie), Encoding.ASCII.GetBytes(nonce)))
                { ShopifyApp.Page(res, 403, "الرابط ده قديم أو مش سليم. افتح Sellybot تاني من Settings ← Apps في Shopify."); return; }
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId);
                    string shop = (req.QueryString["shop"] ?? "").Trim().ToLowerInvariant(), code = req.QueryString["code"] ?? "";
                    if (s == null || string.IsNullOrEmpty(s.ShopifyAppShop) || shop != s.ShopifyAppShop || code.Length == 0 || code.Length > 200
                        || !ShopifyApp.HmacOk(req.QueryString, Secrets.Unprotect(s.ShopifyAppSecret)))
                    { ShopifyApp.Page(res, 403, "Shopify رجّعت بيانات مش مطابقة. افتح Sellybot تاني من Settings ← Apps في Shopify."); return; }
                    var no = ShopifyApp.Blocked(c, s);
                    if (no != null) { ShopifyApp.Back(res, no); return; }
                    string why;
                    try { why = await ShopifyApp.Link(c, s, code, WaAccount.Origin(req)); }
                    catch (ShopifyException ex) { ShopifyApp.Back(res, "error", ex.Message); return; }
                    if (why != null) ShopifyApp.Back(res, "warn", why); else ShopifyApp.Back(res, "ok");
                }
            }
            catch (Exception ex) { Log.Error(ex); ShopifyApp.Back(res, "error", "حصلت مشكلة وإحنا بنربط. جرّب تاني."); }
        }
    }
}
