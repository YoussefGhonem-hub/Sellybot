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
        // "" none · requested (the owner asked for it with the shop's domain; no app yet) · waiting (made, not installed yet) · linked ·
        // expired (its tokens stopped working) · removed (uninstalled in Shopify)
        public static string State(StoreInfo s)
        {
            if (s == null) return "";
            if (string.IsNullOrEmpty(s.ShopifyAppClientId)) return s.ShopifyAppState == "requested" && !string.IsNullOrEmpty(s.ShopifyAppShop) ? "requested" : "";
            if (s.ShopifyOAuth && s.ShopifyClientId == s.ShopifyAppClientId) return s.ShopifyAppState == "expired" ? "expired" : "linked";
            return s.ShopifyAppState == "removed" ? "removed" : s.ShopifyAppState == "expired" ? "expired" : "waiting";
        }

        public static string AppUrl(string origin) { return origin + InstallPath; }
        public static string RedirectUrl(string origin) { return origin + CallbackPath; }

        // the admin's box: never the secret itself; the two URLs and the version's scopes to type in Sellybot's Dev Dashboard (VersionScopes)
        public static Dictionary<string, object> AdminJson(StoreInfo s, string origin)
        {
            return new Dictionary<string, object> {
                { "state", State(s) }, { "shop", s.ShopifyAppShop ?? "" }, { "clientId", s.ShopifyAppClientId ?? "" },
                { "hasSecret", !string.IsNullOrEmpty(s.ShopifyAppSecret) }, { "link", s.ShopifyInstallLink ?? "" },
                { "appUrl", AppUrl(origin) }, { "redirectUrl", RedirectUrl(origin) }, { "scopes", ShopifyAdmin.VersionScopes } };
        }

        // the owner's dashboard (me.shopify.app): the install button while the app isn't linked
        public static Dictionary<string, object> OwnerJson(StoreInfo s)
        {
            var st = State(s);
            if (st == "") return null;
            var j = new Dictionary<string, object> { { "state", st }, { "link", s.ShopifyInstallLink ?? "" }, { "shop", s.ShopifyAppShop ?? "" } };
            var embed = st == "linked" ? EmbedUrl(s) : null;
            if (embed != null) j["embedUrl"] = embed;   // «شغّل الفقاعة على شوبي فاي»
            return j;
        }

        // The chat bubble in one click (the user, 2026-12-12): the app the tool made carries a theme app extension whose app embed block
        // (Stores.ShopifyAppEmbed, e.g. "chat") loads widget.js for this store; Shopify's documented deep link opens the theme editor with
        // it switched on, and the owner presses Save. Only once linked through that app; null otherwise.
        static readonly Regex EmbedRx = new Regex("^[a-z0-9-]{1,50}$", RegexOptions.Compiled);
        internal static bool EmbedOk(string handle) { return handle != null && EmbedRx.IsMatch(handle); }
        public static string EmbedUrl(StoreInfo s)
        {
            if (s == null || !EmbedOk(s.ShopifyAppEmbed) || string.IsNullOrEmpty(s.ShopifyAppClientId) || ShopifyAdmin.NormalizeShop(s.ShopifyAppShop) == null) return null;
            return "https://" + s.ShopifyAppShop + "/admin/themes/current/editor?context=apps&activateAppId=" + Uri.EscapeDataString(s.ShopifyAppClientId) + "/" + s.ShopifyAppEmbed;
        }

        // After the store links through its own app: its Shopify storefront may open the chat (ChatHandler.Embed wants the exact Origin in
        // AllowedOrigins): https://<x>.myshopify.com and the shop's primary domain with its www / non-www twin, added to what's there.
        // Never fails the link (logged only).
        internal static async Task AddOrigins(SqlConnection c, int storeId, ShopifyAdmin.Creds creds)
        {
            try
            {
                string mys = creds.Shop, host = null;
                try
                {
                    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
                    {
                        var g = await ShopifyAdmin.Query(creds, "{ shop { myshopifyDomain primaryDomain { url host } } }", null, cts.Token);
                        JsonElement shop, pd, v;
                        if (g.Data.ValueKind == JsonValueKind.Object && g.Data.TryGetProperty("shop", out shop) && shop.ValueKind == JsonValueKind.Object)
                        {
                            if (shop.TryGetProperty("myshopifyDomain", out v) && v.ValueKind == JsonValueKind.String) mys = v.GetString();
                            if (shop.TryGetProperty("primaryDomain", out pd) && pd.ValueKind == JsonValueKind.Object && pd.TryGetProperty("host", out v) && v.ValueKind == JsonValueKind.String) host = v.GetString();
                        }
                    }
                }
                catch (Exception ex) { if (!(ex is ShopifyException)) Log.Error(ex); }   // the myshopify domain still goes in
                var add = new List<string>();
                if (!string.IsNullOrWhiteSpace(mys)) add.Add("https://" + mys.Trim().ToLowerInvariant());
                if (!string.IsNullOrWhiteSpace(host))
                {
                    host = host.Trim().ToLowerInvariant();
                    add.Add("https://" + host);
                    if (!host.EndsWith(".myshopify.com")) add.Add("https://" + (host.StartsWith("www.") ? host.Substring(4) : "www." + host));
                }
                if (add.Count == 0) return;
                var s = Db.StoreById(c, storeId); if (s == null) return;
                var o = StoreHandler.NormalizeOrigins(string.Join(",", (s.AllowedOrigins ?? "").Split(',').Concat(add).Where(x => x.Trim().Length > 0)));
                if (o == null || o == (s.AllowedOrigins ?? "")) return;
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AllowedOrigins=@o, DataVersion=DataVersion+1 WHERE Id=@s", "@o", o, "@s", storeId)) cmd.ExecuteNonQuery();
                ChatLook.Forget(s.Slug);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- admin: shopify-app-save / shopify-app-clear ----------
        static readonly Regex ClientRx = new Regex("^[A-Za-z0-9_-]{8,100}$", RegexOptions.Compiled);

        // why a save was refused: the HTTP status, the error code and what to read
        public class No { public int Status; public string Code, Message; public No(int status, string code, string message) { Status = status; Code = code; Message = message; } }
        // after a save: whether the install link went to the owner on WhatsApp (Sent), or why it can't (Wa); both empty = nothing to send
        public class Told { public bool Sent; public string Wa = ""; }

        // the admin's box (admin.html / the admin app): {id, shop, clientId, secret?, link} — an empty link field = no link
        public static void AdminSave(SqlConnection c, Dictionary<string, object> b, HttpResponse res, string origin)
        {
            var s = Web.Int(b, "id") is int id ? Db.StoreById(c, id) : null;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            Told told;
            var no = Save(c, s, Web.Str(b, "shop", 300), Web.Str(b, "clientId", 200), Web.Str(b, "secret", 300), Web.Str(b, "link", 600) ?? "", out told);
            if (no != null) { Web.Error(res, no.Status, no.Code, no.Message); return; }
            Web.Json(res, 200, SavedJson(c, s.Id, origin, told));
        }

        internal static Dictionary<string, object> SavedJson(SqlConnection c, int storeId, string origin, Told told)
        {
            var s = Db.StoreById(c, storeId);
            var j = AdminJson(s, origin);
            j["id"] = s.Id; j["slug"] = s.Slug; j["sent"] = told != null && told.Sent; j["wa"] = told == null ? "" : told.Wa ?? "";
            return j;
        }

        // The prepared app's details, from the admin's box or the local tool (api/shopify-app-auto.ashx «save»): one set of checks and
        // one write for both. link: null = keep the saved one (when it's the same app), "" = none. A new or changed install link on an
        // app that isn't linked goes to the owner on WhatsApp (TellLink). Returns why it was refused, or null.
        internal static No Save(SqlConnection c, StoreInfo s, string shopIn, string clientIdIn, string secretIn, string linkIn, out Told told)
        {
            told = new Told();
            string shop = ShopifyAdmin.NormalizeShop(shopIn);
            string clientId = (clientIdIn ?? "").Trim(), secret = (secretIn ?? "").Trim();
            if (shop == null) return new No(400, "bad_shop", "اكتب دومين متجره اللي آخره .myshopify.com (زي my-shop.myshopify.com).");
            if (!ClientRx.IsMatch(clientId)) return new No(400, "bad_client", "الـ Client ID مش مظبوط. انسخه زي ما هو من Settings بتاع الأبلكيشن في Dev Dashboard.");
            bool sameApp = clientId == s.ShopifyAppClientId && !string.IsNullOrEmpty(s.ShopifyAppSecret);
            if (secret.Length == 0 && !sameApp) return new No(400, "bad_secret", "حط الـ Client secret بتاع الأبلكيشن ده.");
            if (secret.Length > 0 && (secret.Length < 10 || secret.Length > 300 || secret.Contains(" "))) return new No(400, "bad_secret", "الـ Client secret مش مظبوط. انسخه زي ما هو من Settings بتاع الأبلكيشن.");
            string link = linkIn == null ? (clientId == s.ShopifyAppClientId ? s.ShopifyInstallLink ?? "" : "") : linkIn.Trim();
            var bad = BadLink(link, false, clientId, shop, link == (s.ShopifyInstallLink ?? "")); if (bad != null) return bad;
            var other = TakenBy(c, shop, s.Id);
            if (other != null) return new No(409, "shop_taken", "الدومين ده متجهزله أبلكيشن أو متربط على متجر تاني (" + other + ").");
            // the live link through this same app keeps going; a new secret (rotated in Dev Dashboard) reaches it too
            bool live = s.ShopifyOAuth && s.ShopifyClientId == clientId;
            string box = secret.Length > 0 ? Secrets.Protect(secret) : null;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppShop=@sh, ShopifyAppClientId=@ci, ShopifyAppSecret=ISNULL(@se, ShopifyAppSecret), ShopifyInstallLink=@l,"
                + " ShopifyAppState=CASE WHEN @live=1 THEN ISNULL(NULLIF(ShopifyAppState,'waiting'),'linked') ELSE 'waiting' END, ShopifyAppAt=SYSUTCDATETIME(),"
                + " ShopifyAppEmbed=CASE WHEN ShopifyAppClientId=@ci THEN ShopifyAppEmbed ELSE NULL END,"
                + " ShopifySecret=CASE WHEN @live=1 AND @se IS NOT NULL THEN @se ELSE ShopifySecret END WHERE Id=@s",
                "@sh", shop, "@ci", clientId, "@se", (object)box ?? DBNull.Value, "@l", link.Length > 0 ? (object)link : DBNull.Value, "@live", live, "@s", s.Id)) cmd.ExecuteNonQuery();
            if (live && box != null) ShopifyAdmin.Forget(ShopifyAdmin.For(s));
            told = Tell(c, s.Id, s.ShopifyInstallLink, link);
            return null;
        }

        // just the install link (the local tool's «link», after Shopify's Generate link): the app must be saved already
        internal static No SaveLink(SqlConnection c, StoreInfo s, string linkIn, out Told told)
        {
            told = new Told();
            if (string.IsNullOrEmpty(s.ShopifyAppClientId)) return new No(409, "no_app", "مفيش أبلكيشن متحفظ للمتجر ده لسه: احفظ الـ Client ID والـ secret الأول (save).");
            string link = (linkIn ?? "").Trim();
            var bad = BadLink(link, true, s.ShopifyAppClientId, s.ShopifyAppShop, false); if (bad != null) return bad;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyInstallLink=@l WHERE Id=@s", "@l", link, "@s", s.Id)) cmd.ExecuteNonQuery();
            told = Tell(c, s.Id, s.ShopifyInstallLink, link);
            return null;
        }

        // The install link Generate link gives: https://admin.shopify.com/oauth/install_custom_app?client_id=<the app>&signature=<…>, at most
        // 500 characters, for this app (clientId) and this shop. Its signature says what it's for (Facts): another shop or an expired link
        // is refused with what to do (the user, 2026-12-12: «لازم يحصل فاليديشن على اللينك انه صح»). kept = the link already saved (no expiry check).
        const string LinkStart = "https://admin.shopify.com/oauth/install_custom_app";
        static No BadLink(string link, bool required, string clientId, string shop, bool kept)
        {
            if (link.Length == 0) return required ? new No(400, "bad_link", "حط لينك التسطيب اللي طلع من Generate link.") : null;
            Uri u;
            if (link.Length > 500 || !Uri.TryCreate(link, UriKind.Absolute, out u) || u.Scheme != "https")
                return new No(400, "bad_link", "ده مش لينك تسطيب. لينك التسطيب بيطلع من Distribution ← Generate link، وبيبدأ بـ " + LinkStart);
            if (u.Host == "dev.shopify.com" || u.Host == "partners.shopify.com")
                return new No(400, "bad_link", "ده لينك صفحة الأبلكيشن في Dev Dashboard، مش لينك التسطيب. افتحه وادخل Distribution ← Generate link، وانسخ اللينك اللي بيبدأ بـ " + LinkStart);
            if (!(u.Host == "admin.shopify.com" || u.Host.EndsWith(".myshopify.com")) || u.AbsolutePath.IndexOf("install_custom_app", StringComparison.OrdinalIgnoreCase) < 0)
                return new No(400, "bad_link", "ده مش لينك تسطيب. لينك التسطيب بيطلع من Distribution ← Generate link، وبيبدأ بـ " + LinkStart);
            var q = HttpUtility.ParseQueryString(u.Query);
            string ci = q["client_id"] ?? "", sig = (q["signature"] ?? "").Replace(' ', '+');
            if (ci.Length == 0 || sig.Length == 0) return new No(400, "bad_link", "اللينك ناقص: انسخه كله تاني من Generate link (لحد آخر حرف).");
            if (!string.IsNullOrEmpty(clientId) && ci != clientId)
                return new No(400, "bad_link", "اللينك ده لأبلكيشن تاني (Client ID بيبدأ بـ " + Head(ci) + ")، مش أبلكيشن المتجر ده (بيبدأ بـ " + Head(clientId) + "). اعمل Generate link من صفحة الأبلكيشن الصح.");
            var f = Facts(sig);
            if (f == null) return null;   // Shopify changed what it signs: the checks above are enough
            if (!string.IsNullOrEmpty(f.ClientId) && f.ClientId != ci) return new No(400, "bad_link", "اللينك ده متلخبط (الـ Client ID اللي جواه غير اللي في أوله): انسخه تاني من Generate link.");
            if (!string.IsNullOrEmpty(shop) && !string.IsNullOrEmpty(f.Shop) && !string.Equals(f.Shop, shop, StringComparison.OrdinalIgnoreCase))
                return new No(400, "bad_link", "اللينك ده متعمل لمتجر " + f.Shop + "، والمتجر ده دومينه " + shop + ". في Distribution اعمل Generate link تاني بالدومين " + shop + ".");
            if (!kept && f.Expires.HasValue && f.Expires.Value <= DateTime.UtcNow)
                return new No(400, "bad_link", "اللينك ده خلص (كان شغال لحد " + Day(f.Expires.Value) + "). اعمل Generate link تاني من Distribution.");
            return null;
        }

        static string Head(string ci) { ci = ci ?? ""; return ci.Length > 6 ? ci.Substring(0, 6) : ci; }
        static readonly string[] MonthsAr = { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };
        internal static string Day(DateTime utc) { var d = utc.AddHours(2); return d.Day + " " + MonthsAr[d.Month - 1]; }   // Egypt's day

        // What the install link's signature says about itself: base64(JSON) + "--" + a hex digest, the JSON (2026-12-12)
        // {"expires_at":<unix>,"permanent_domain":"x.myshopify.com","client_id":"…","purpose":"custom_app","merchant_organization_id":…}.
        // null = not readable (then nothing is checked from it).
        internal class LinkFacts { public string Shop, ClientId; public DateTime? Expires; }
        internal static LinkFacts Facts(string sig)
        {
            try
            {
                if (string.IsNullOrEmpty(sig)) return null;
                int i = sig.LastIndexOf("--", StringComparison.Ordinal);
                string b = (i > 0 ? sig.Substring(0, i) : sig).Replace('-', '+').Replace('_', '/').TrimEnd('=');
                b = b.PadRight(b.Length + (4 - b.Length % 4) % 4, '=');
                using (var doc = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(b))))
                {
                    var r = doc.RootElement; if (r.ValueKind != JsonValueKind.Object) return null;
                    JsonElement e; var f = new LinkFacts();
                    if (r.TryGetProperty("permanent_domain", out e) && e.ValueKind == JsonValueKind.String) f.Shop = e.GetString();
                    if (r.TryGetProperty("client_id", out e) && e.ValueKind == JsonValueKind.String) f.ClientId = e.GetString();
                    long x; if (r.TryGetProperty("expires_at", out e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt64(out x) && x > 0) f.Expires = DateTimeOffset.FromUnixTimeSeconds(x).UtcDateTime;
                    return f.Shop == null && f.ClientId == null && f.Expires == null ? null : f;
                }
            }
            catch (Exception) { return null; }
        }

        // another store with this shop: asked for, prepared, or linked to it already (its slug), or null
        static string TakenBy(SqlConnection c, string shop, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Slug FROM dbo.Stores WHERE (ShopifyAppShop=@sh OR ShopifyShop=@sh) AND Id<>@s", "@sh", shop, "@s", storeId))
                return cmd.ExecuteScalar() as string;
        }

        // ---------- the install link to the owner on WhatsApp (step 6, by itself) ----------
        // A new or changed link on an app that isn't linked: from Sellybot's own number (MerchantReach.ToMerchant, the «متجري» approval's
        // way: the app links footer comes with it from WaNotify), else from the store's own number; and the phone app («store», the
        // kind «متجري» and other things use). Once per link: the same link saved again sends nothing.
        static Told Tell(SqlConnection c, int storeId, string before, string link)
        {
            var t = new Told();
            if (string.IsNullOrEmpty(link) || link == (before ?? "")) return t;
            var s = Db.StoreById(c, storeId);
            if (s == null || State(s) == "linked" || s.IsAdmin || s.Slug == SiteBot.Slug) return t;
            string why = MerchantReach.CantReach(c, s);
            if (why != null && WaNotify.CantSend(c, s) == null && !string.IsNullOrEmpty(s.OwnerPhone)) why = null;   // the store's own number will
            if (why != null) { t.Wa = why; return t; }
            string text = LinkText(s, link), idem = "sb-shapp-link-" + s.Id + "-" + Short(link);
            int sid = s.Id;
            try
            {
                System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try
                    {
                        using (var c2 = Db.Open())
                        {
                            StoreEvents.FromWa(c2, sid, "store", text, "/m/shopify", idem);
                            var x = Db.StoreById(c2, sid); if (x == null) return;
                            if (await MerchantReach.ToMerchant(c2, x, text, idem) != null) await WaNotify.ToOwner(c2, x, text, idem);
                        }
                    }
                    catch (Exception ex) { Log.Error(ex); }
                });
                t.Sent = true;
            }
            catch (Exception ex) { Log.Error(ex); t.Wa = "مقدرناش نبعت دلوقتي"; }   // outside a hosted request
            return t;
        }

        internal static string LinkText(StoreInfo s, string link)
        {
            string name = (s.Name ?? "").Trim();
            return "🛍️ *أبلكيشن Sellybot على Shopify جاهز لمتجرك" + (name.Length > 0 ? " يا " + name : "") + "!*\n"
                + "افتح اللينك ده وإنت داخل على حسابك في Shopify، ودوس *Install*، وهترجع على Sellybot ومتجرك متربط ربط كامل:\n" + link;
        }

        static string Short(string v)
        {
            using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(v ?? ""))).Replace("-", "").Substring(0, 12).ToLowerInvariant();
        }

        // ---------- step 1 by the owner: «سطّب Sellybot على Shopify بضغطة واحدة» (knowledge.ashx shopify-app-request {shop}) ----------
        // The shop's domain and «requested»; the admin hears once by WhatsApp (per domain) and the local tool lists it («pending»).
        // The plan checks are the caller's (knowledge.ashx, the same as Blocked()).
        public static async Task Request(SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res)
        {
            if (!Web.Allow("shapp-req:" + s.Id, 10, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
            if (!string.IsNullOrEmpty(s.ShopifyClientId)) { Web.Error(res, 409, "linked", "متجرك متربط بـ Shopify ربط كامل خلاص."); return; }
            var st = State(s);
            if (st != "" && st != "requested") { Web.Error(res, 409, "prepared", "أبلكيشن Sellybot متجهز لمتجرك خلاص: دوس «سطّب أبلكيشن Sellybot على شوبي فاي»."); return; }
            string raw = Web.Str(b, "shop", 300);
            string shop = ShopifyAdmin.NormalizeShop(raw);
            if (shop == null && !string.IsNullOrWhiteSpace(raw)) shop = await Shopify.MyshopifyOf(raw);   // www.mystore.com: its .myshopify.com name from the storefront
            if (shop == null) { Web.Error(res, 400, "bad_shop", "مالقيناش متجر Shopify بالدومين ده. اكتب دومين متجرك (زي www.mystore.com) أو اللي آخره .myshopify.com (تلاقيه في Shopify: Settings ← Domains)."); return; }
            if (TakenBy(c, shop, s.Id) != null) { Web.Error(res, 409, "shop_taken", "متجر Shopify ده متربط بحساب تاني على Sellybot. لو ده متجرك، كلّمنا وإحنا نظبطها."); return; }
            bool fresh = st != "requested" || s.ShopifyAppShop != shop;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppShop=@sh, ShopifyAppState='requested', ShopifyAppAt=CASE WHEN @f=1 OR ShopifyAppAt IS NULL THEN SYSUTCDATETIME() ELSE ShopifyAppAt END, ShopifyAppTold=CASE WHEN @f=1 THEN NULL ELSE ShopifyAppTold END"
                + " WHERE Id=@s AND ShopifyAppClientId IS NULL", "@sh", shop, "@f", fresh, "@s", s.Id)) cmd.ExecuteNonQuery();
            if (fresh)
            {
                string text = "🛍️ *تاجر طالب أبلكيشن Sellybot على Shopify*\nالمتجر: " + (s.Name ?? "").Trim() + " (" + s.Slug + ")\nالدومين: " + shop
                    + "\n\nالسيرفر بيعمل الأبلكيشن لوحده خلال 10 دقايق، وبعدها يجيلك هنا لينك صفحته والخطوات اللي فاضلة.", idem = "sb-shapp-req-" + s.Id + "-" + Short(shop);
                try { System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct => { try { await WaBridge.ToAdmin(text, idem); } catch (Exception ex) { Log.Error(ex); } }); }
                catch (Exception ex) { Log.Error(ex); }
            }
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "app", OwnerJson(Db.StoreById(c, s.Id)) },
                { "message", "طلبك وصل، هيوصلك لينك التسطيب على الواتساب في أقرب وقت" } });
        }

        // ---------- nobody made the app (Jobs): asked more than 30 minutes ago, still no app → the admin hears once ----------
        // The WhatsApp VM's tool runs every 10 minutes and tells its own failures (notify); this catches the rest: the VM or its cron down,
        // the tool unable to reach us. Already told by the tool for that store (or a lost Shopify login) in 6 hours = marked, no second
        // message. Stores.ShopifyAppTold = "late" marks it; the app saved (its Client ID), «إلغاء الطلب», the admin's clear or a new domain replace it.
        internal static async Task Late(SqlConnection c, CancellationToken ct)
        {
            var list = new List<Tuple<int, string, string, string>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 20 Id, Slug, Name, ShopifyAppShop FROM dbo.Stores WHERE ShopifyAppState='requested' AND ShopifyAppClientId IS NULL AND ShopifyAppShop IS NOT NULL"
                + " AND ShopifyClientId IS NULL AND ShopifyAppTold IS NULL AND ShopifyAppAt < DATEADD(MINUTE,-30,SYSUTCDATETIME()) ORDER BY ShopifyAppAt"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add(Tuple.Create((int)r["Id"], r["Slug"] as string ?? "", r["Name"] as string ?? "", r["ShopifyAppShop"] as string ?? ""));
            var now = DateTime.UtcNow;
            foreach (var x in list)
            {
                if (ct.IsCancellationRequested) return;
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppTold='late' WHERE Id=@s AND ShopifyAppTold IS NULL AND ShopifyAppClientId IS NULL", "@s", x.Item1))
                    if (cmd.ExecuteNonQuery() == 0) continue;
                if (Notes.Any(kv => now - kv.Value < TimeSpan.FromHours(6) && (kv.Key.StartsWith("fail-" + x.Item2 + "-") || kv.Key.StartsWith("login-")))) continue;   // the tool said why already
                string text = "⚠️ *أبلكيشن شوبي فاي ما اتعملش*\nالمتجر: " + x.Item3.Trim() + " (" + x.Item2 + ")\nالدومين: " + x.Item4
                    + "\n\nالطلب مستني من أكتر من نص ساعة والسيرفر ما عملوش: غالبًا سيرفر الواتساب واقف أو مش بيوصلنا. قول لـ Claude: «الأبلكيشن ما اتعملش لـ " + x.Item2 + "».";
                bool went = false;
                try { went = await WaBridge.ToAdmin(text, "sb-shapp-late-" + x.Item1 + "-" + Short(x.Item4)); } catch (Exception ex) { Log.Error(ex); }
                if (!went) using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppTold=NULL WHERE Id=@s AND ShopifyAppTold='late'", "@s", x.Item1)) cmd.ExecuteNonQuery();   // the next run tries again
            }
        }

        // ---------- the owner changes their mind: «إلغاء الطلب» (knowledge.ashx shopify-app-cancel) ----------
        // Asked, made or uninstalled, but not linked through it (that's «إلغاء الربط»): the store forgets the app (as the admin's clear) and
        // the admin hears once — an app made for it is left in Sellybot's Dev Dashboard with nobody to install it. No plan check: anyone can cancel.
        public static void Cancel(SqlConnection c, StoreInfo s, HttpResponse res)
        {
            if (!Web.Allow("shapp-cancel:" + s.Id, 10, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
            var st = State(s);
            if (st == "linked" || st == "expired") { Web.Error(res, 409, "linked", "متجرك متربط بأبلكيشن Sellybot. لو عايز توقفه، دوس «إلغاء الربط» تحت."); return; }
            if (st != "")
            {
                string shop = s.ShopifyAppShop ?? "", ci = s.ShopifyAppClientId ?? "";
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppShop=NULL, ShopifyAppClientId=NULL, ShopifyAppSecret=NULL, ShopifyInstallLink=NULL, ShopifyAppState=NULL, ShopifyAppAt=NULL, ShopifyAppTold=NULL, ShopifyAppEmbed=NULL"
                    + " WHERE Id=@s AND (ShopifyClientId IS NULL OR ShopifyAppClientId IS NULL OR ShopifyClientId<>ShopifyAppClientId)", "@s", s.Id)) cmd.ExecuteNonQuery();
                string text = "🛍️ *التاجر لغى طلب أبلكيشن Sellybot على Shopify*\nالمتجر: " + (s.Name ?? "").Trim() + " (" + s.Slug + ")" + (shop != "" ? "\nالدومين: " + shop : "")
                    + (ci != "" ? "\n\nالأبلكيشن اللي اتعمله (Client ID بيبدأ بـ " + (ci.Length > 6 ? ci.Substring(0, 6) : ci) + ") مبقاش له لازمة: تقدر تمسحه من Dev Dashboard، أو تسيبه ولو طلب تاني بنفس الدومين بيرجعله هو." : "");
                string idem = "sb-shapp-cancel-" + s.Id + "-" + Short(shop + "|" + ci) + "-" + DateTime.UtcNow.ToString("yyyyMMdd");
                try { System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct => { try { await WaBridge.ToAdmin(text, idem); } catch (Exception ex) { Log.Error(ex); } }); }
                catch (Exception ex) { Log.Error(ex); }
            }
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "app", OwnerJson(Db.StoreById(c, s.Id)) }, { "message", "اتلغى الطلب. تقدر تطلبه تاني في أي وقت." } });
        }

        // ---------- the local tool (api/shopify-app-auto.ashx «pending») ----------
        // asked for by the owner, or made with no install link yet; not the stores linked to Shopify already
        internal static List<Dictionary<string, object>> Pending(SqlConnection c)
        {
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 200 Id, Slug, Name, ShopifyAppShop, ShopifyAppState, ShopifyAppAt, ShopifyAppClientId FROM dbo.Stores"
                + " WHERE ShopifyClientId IS NULL AND ShopifyAppShop IS NOT NULL AND (ShopifyAppState='requested' OR (ShopifyAppState='waiting' AND ShopifyAppClientId IS NOT NULL AND ShopifyInstallLink IS NULL))"
                + " ORDER BY ShopifyAppAt, Id"))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    list.Add(new Dictionary<string, object> {
                        { "id", (int)r["Id"] }, { "slug", r["Slug"] as string ?? "" }, { "name", r["Name"] as string ?? "" }, { "shop", r["ShopifyAppShop"] as string ?? "" },
                        { "state", r["ShopifyAppClientId"] == DBNull.Value ? "requested" : "waiting" }, { "clientId", r["ShopifyAppClientId"] as string ?? "" },
                        { "requestedAt", r["ShopifyAppAt"] == DBNull.Value ? "" : DateTime.SpecifyKind((DateTime)r["ShopifyAppAt"], DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ") } });
            return list;
        }

        // ---------- the local tool made the app: the admin hears what's left in Dev Dashboard (save {appPage}) ----------
        static readonly Regex AppPageRx = new Regex(@"^https://dev\.shopify\.com/dashboard/\d{1,20}/apps/\d{1,20}$", RegexOptions.Compiled);
        internal static bool AppPageOk(string page) { return page != null && AppPageRx.IsMatch(page); }

        // Once per app (Stores.ShopifyAppTold = its Client ID): its Dev Dashboard page and the three steps only a person can do there, then
        // «ابعت لينك التسطيب هنا»: the link sent back to Sellybot's number goes to the owner (AdminLinks). true = queued now.
        internal static bool ReadyToAdmin(SqlConnection c, int storeId, string appPage)
        {
            var s = Db.StoreById(c, storeId);
            if (s == null || string.IsNullOrEmpty(s.ShopifyAppClientId) || !AppPageOk(appPage)) return false;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppTold=@ci WHERE Id=@s AND ISNULL(ShopifyAppTold,'')<>@ci", "@ci", s.ShopifyAppClientId, "@s", s.Id))
                if (cmd.ExecuteNonQuery() == 0) return false;
            string shop = s.ShopifyAppShop ?? "", text = "🛍️ *أبلكيشن Sellybot جاهز لمتجر " + (s.Name ?? "").Trim() + " (" + shop + ")*\n" + appPage
                + "\n\nفاضل 3 خطوات في الصفحة دي:"
                + "\n1️⃣ Distribution ← Custom distribution ← اكتب " + shop + " ← Generate link"
                + "\n2️⃣ Settings ← Access requests ← Protected customer data ← Level 1 + الأربعة (Name و Email و Phone و Address) ← Save"
                + "\n3️⃣ Settings ← App icon ← اللوجو"
                + "\n\nوبعدين ابعت لينك التسطيب هنا في الشات ده، وأنا أبعته للتاجر.", idem = "sb-shapp-ready-" + s.Id + "-" + Short(s.ShopifyAppClientId);
            int sid = s.Id; string ci = s.ShopifyAppClientId;
            Action unmark = () => { try { using (var c2 = Db.Open()) using (var cmd = Db.Cmd(c2, "UPDATE dbo.Stores SET ShopifyAppTold=NULL WHERE Id=@s AND ShopifyAppTold=@ci", "@s", sid, "@ci", ci)) cmd.ExecuteNonQuery(); } catch (Exception ex) { Log.Error(ex); } };
            try
            {
                System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    bool went = false;
                    try { went = await WaBridge.ToAdmin(text, idem); } catch (Exception ex) { Log.Error(ex); }
                    if (!went) unmark();   // it didn't reach the admin: the tool's next save tells again
                });
                return true;
            }
            catch (Exception ex) { Log.Error(ex); unmark(); return false; }
        }

        // ---------- the tool's own news to the admin (notify {text, key}): one WhatsApp per key per 6 hours ----------
        static readonly ConcurrentDictionary<string, DateTime> Notes = new ConcurrentDictionary<string, DateTime>();
        static readonly Regex NoteKeyRx = new Regex(@"^[\w.:\-]{1,80}$", RegexOptions.Compiled);
        internal static async Task Notify(Dictionary<string, object> b, HttpResponse res)
        {
            string text = (Web.Str(b, "text", 2000) ?? "").Trim(), key = (Web.Str(b, "key", 200) ?? "").Trim();
            if (text.Length == 0 || text.Length > 600) { Web.Error(res, 400, "bad_text", "text: 1 to 600 characters"); return; }
            if (!NoteKeyRx.IsMatch(key)) { Web.Error(res, 400, "bad_key_name", "key: 1 to 80 letters, digits, . : _ -"); return; }
            var now = DateTime.UtcNow; DateTime at;
            if (Notes.TryGetValue(key, out at) && now - at < TimeSpan.FromHours(6)) { Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "sent", false }, { "why", "sent within 6 hours" } }); return; }
            if (Notes.Count > 1000) foreach (var kv in Notes) if (now - kv.Value >= TimeSpan.FromHours(6)) Notes.TryRemove(kv.Key, out at);
            Notes[key] = now;   // held while it sends: a second call for the same key now isn't a second message
            bool sent = false;
            try { sent = await WaBridge.ToAdmin("🛍️ أداة شوبي فاي: " + text, "sb-shapp-note-" + Short(key) + "-" + now.Ticks); }
            catch (Exception ex) { Log.Error(ex); }
            if (!sent) Notes.TryRemove(key, out at);   // didn't go: the tool's next run tries again
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "sent", sent }, { "why", sent ? "" : "the admin's WhatsApp couldn't be reached" } });
        }

        // ---------- the install link sent to Sellybot's own WhatsApp by the admin (WhatsAppBot.Handle) ----------
        // Before سيلّي answers: from AdminPhone, a message with one or more install links (…/oauth/install_custom_app?client_id=…) → each
        // saved on the store whose app it is, like the tool's «link» (so the owner gets it on WhatsApp), and one answer to the admin here;
        // سيلّي doesn't answer that message. A hidden sender ("…@lid") is asked for its number first (WaTicket.PhoneOf); not the admin =
        // the usual answer. true = taken here.
        static readonly Regex InstallRx = new Regex(@"https://admin\.shopify\.com/[^\s<>""']*install_custom_app\?[^\s<>""']+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        internal static List<string> InstallLinks(string text)
        {
            var list = new List<string>();
            foreach (Match m in InstallRx.Matches(text ?? ""))
            {
                var l = m.Value.TrimEnd('.', ',', ')', ']', '!', '؟', '،', '?', '*', '_');
                if (!list.Contains(l)) list.Add(l);
            }
            return list;
        }

        public static bool AdminLinks(SqlConnection c, StoreInfo s, string key, string chat, string text, int line, long rowId)
        {
            if (s.Slug != SiteBot.Slug || string.IsNullOrEmpty(text)) return false;
            // an install link, or another Shopify admin / Dev Dashboard link (the app's own page sent by mistake: what to send instead)
            bool install = text.IndexOf("install_custom_app", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!install && !OtherShopifyRx.IsMatch(text)) return false;
            string admin = WaBridge.AdminPhone(c);
            if (admin == null) return false;
            var links = InstallLinks(text);
            bool hidden = key.EndsWith("@lid", StringComparison.OrdinalIgnoreCase);
            if (!hidden && key != admin) return false;
            int sid = s.Id; bool botOn = s.WaEnabled;
            WaTrace.Add(c, sid, line, key, "text", text, "shapp_link", hidden ? "لينك تسطيب شوبي فاي من رقم مخفي: بنتأكد إنه الأدمن" : "لينك تسطيب شوبي فاي من الأدمن: بيتبعت للتاجر");
            System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try
                {
                    if (hidden && await WaTicket.PhoneOf(sid, key, line) != admin)
                    {
                        // not the admin: the usual answer, as if this never looked at it
                        if (botOn) await WhatsAppBot.Reply(sid, key, chat, rowId, line, ct); else WaTrace.Add(sid, line, key, "bot_off", "المساعد مقفول على الواتساب في المتجر ده");
                        return;
                    }
                    string answer;
                    if (links.Count == 0) answer = NotInstallAnswer(text);
                    else using (var c2 = Db.Open()) answer = LinksAnswer(c2, links);
                    await SayHere(sid, key, chat, line, answer, "sb-shapp-links-" + rowId);
                }
                catch (Exception ex) { Log.Error(ex); }
            });
            return true;
        }

        // « (اللينك شغال لحد 19 ديسمبر)» from the link's signature, or nothing
        static string Until(string link)
        {
            try { var f = Facts((HttpUtility.ParseQueryString(new Uri(link).Query)["signature"] ?? "").Replace(' ', '+')); return f != null && f.Expires.HasValue ? " (اللينك شغال لحد " + Day(f.Expires.Value) + ")" : ""; }
            catch (Exception) { return ""; }
        }

        static readonly Regex OtherShopifyRx = new Regex(@"https?://(dev|admin|partners)\.shopify\.com/", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static string NotInstallAnswer(string text)
        {
            return text.IndexOf("dev.shopify.com", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("partners.shopify.com", StringComparison.OrdinalIgnoreCase) >= 0
                ? "ده لينك صفحة الأبلكيشن في Dev Dashboard، مش لينك التسطيب. افتحه وادخل Distribution ← Generate link، وابعتلي هنا اللينك اللي بيبدأ بـ " + LinkStart
                : "ده مش لينك تسطيب. لينك التسطيب بيطلع من Distribution ← Generate link في صفحة الأبلكيشن، وبيبدأ بـ " + LinkStart;
        }

        // one line per link: sent to the owner / already sent / linked / no such app / couldn't reach the owner
        internal static string LinksAnswer(SqlConnection c, List<string> links)
        {
            var lines = new List<string>();
            foreach (var link in links.Take(10))
            {
                string ci = null;
                try { ci = HttpUtility.ParseQueryString(new Uri(link).Query)["client_id"]; } catch (Exception) { }
                StoreInfo s = null;
                if (!string.IsNullOrEmpty(ci) && ClientRx.IsMatch(ci))
                    using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.Stores WHERE ShopifyAppClientId=@ci ORDER BY Id DESC", "@ci", ci))
                    { var o = cmd.ExecuteScalar(); if (o != null) s = Db.StoreById(c, (int)o); }
                if (s == null) { lines.Add("الأبلكيشن ده مش متجهز لأي متجر" + (ci != null ? " (" + ci + ")" : "")); continue; }
                string name = (s.Name ?? s.Slug ?? "").Trim();
                if (State(s) == "linked") { lines.Add(name + ": متربط خلاص ✓"); continue; }
                if (link == (s.ShopifyInstallLink ?? "")) { lines.Add("اللينك ده اتبعت لـ " + name + " قبل كده ✓"); continue; }
                Told told;
                var no = SaveLink(c, s, link, out told);
                if (no != null) lines.Add(name + ": " + no.Message);
                else if (told.Sent) lines.Add("✅ اتبعت لـ " + name + " على الواتساب" + Until(link));
                else lines.Add("مقدرتش أوصل لـ " + name + " (" + (string.IsNullOrEmpty(told.Wa) ? "مفيش رقم واتساب" : told.Wa) + "): ابعتهوله بإيدك");
            }
            return string.Join("\n", lines);
        }

        // our answer in this chat: kept with it (its echo is ours), then sent from the number it came to
        static async Task SayHere(int siteId, string key, string chat, int line, string text, string idem)
        {
            string token, from; long? mine;
            using (var c = Db.Open())
            {
                var site = Db.StoreById(c, siteId); if (site == null) return;
                token = WaAccount.Token(c, site); from = WaLines.InstanceOf(c, site, line);
                if (token == null || string.IsNullOrEmpty(from)) { WaTrace.Add(siteId, line, key, "no_line", "رد لينك شوبي فاي ماتبعتش: الرقم مش جاهز"); return; }
                mine = WhatsAppBot.Save(c, siteId, key, false, text, null, null, line, same: false);
            }
            try { await Wapilot.Send(token, from, chat, text, idem); }
            catch (WaException ex)
            {
                using (var c = Db.Open()) if (mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                WaTrace.Add(siteId, line, key, "send_failed", ex.Message);
            }
        }

        // the key the local tool sends (X-Sellybot-Key): from AuthSecret, the way Jobs.CronKey is, so there's no new secret to keep
        public static string AutoKey()
        {
            var master = Web.Setting("AuthSecret");
            if (string.IsNullOrEmpty(master) || master.Length < 32) return null;
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(master)))
                return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes("sellybot-shopify-apps")).Select(x => x.ToString("x2"))).Substring(0, 32);
        }

        public static void AdminClear(SqlConnection c, Dictionary<string, object> b, HttpResponse res, string origin)
        {
            var s = Web.Int(b, "id") is int id ? Db.StoreById(c, id) : null;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            if (s.ShopifyOAuth && s.ShopifyClientId == s.ShopifyAppClientId && !string.IsNullOrEmpty(s.ShopifyAppClientId))
            { Web.Error(res, 409, "linked", "المتجر متربط بالأبلكيشن ده دلوقتي. افصل الربط من لوحته الأول («🔑 ادخل كصاحب المتجر» ← Shopify ← إلغاء الربط)."); return; }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppShop=NULL, ShopifyAppClientId=NULL, ShopifyAppSecret=NULL, ShopifyInstallLink=NULL, ShopifyAppState=NULL, ShopifyAppAt=NULL, ShopifyAppTold=NULL, ShopifyAppEmbed=NULL WHERE Id=@s", "@s", s.Id)) cmd.ExecuteNonQuery();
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
        // «حدّث الصلاحيات» (the products tab, ShopifyProducts.cs): a linked store asks Shopify again, for the edit scopes. The owner's
        // dashboard (web or app) gets a link to the App URL with ?reauth=storeId.time.signature (15 minutes), opened in any browser:
        // ShopifyInstallHandler sets the state's cookie there and sends it to Shopify's authorize page; the callback links as usual.
        public static string ReauthUrl(StoreInfo s, string origin)
        {
            string payload = "reauth." + s.Id + "." + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            return origin + InstallPath + "?reauth=" + Uri.EscapeDataString(payload.Substring(7) + "." + Sign(payload));
        }
        internal static bool ReadReauth(string token, out int storeId)
        {
            storeId = 0;
            var p = (token ?? "").Split('.');
            if (p.Length != 3) return false;
            string payload = "reauth." + p[0] + "." + p[1];
            if (!Secrets.Same(Encoding.ASCII.GetBytes(Sign(payload)), Encoding.ASCII.GetBytes(p[2]))) return false;
            long at; if (!int.TryParse(p[0], out storeId) || !long.TryParse(p[1], out at)) return false;
            var age = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(at);
            return age <= StateLife && age >= TimeSpan.FromMinutes(-2);
        }
        // to Shopify's authorize page for this store's app, with the state and its cookie
        internal static void Authorize(HttpContext ctx, StoreInfo s)
        {
            string nonce, state = MakeState(s.Id, out nonce);
            SetCookie(ctx, nonce);
            var creds = new ShopifyAdmin.Creds { Shop = s.ShopifyAppShop };
            ctx.Response.Redirect(ShopifyAdmin.Base(creds) + "/admin/oauth/authorize?client_id=" + Uri.EscapeDataString(s.ShopifyAppClientId)
                + "&scope=" + Uri.EscapeDataString(ShopifyAdmin.OwnAppScopes) + "&redirect_uri=" + Uri.EscapeDataString(RedirectUrl(WaAccount.Origin(ctx.Request)))
                + "&state=" + Uri.EscapeDataString(state), false);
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
            string scopes = t.Scopes ?? ShopifyAdmin.OwnAppScopes;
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
            await AddOrigins(c, s.Id, creds);   // the chat may open on its storefront (the bubble in one click: EmbedUrl)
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
                // «حدّث الصلاحيات» from the owner's products tab: a signed link instead of Shopify's hmac (ShopifyApp.ReauthUrl)
                string re = req.QueryString["reauth"];
                if (!string.IsNullOrEmpty(re))
                {
                    int sid;
                    if (!ShopifyApp.ReadReauth(re, out sid)) { ShopifyApp.Page(res, 403, "اللينك ده قديم. ارجع لصفحة المنتجات في Sellybot ودوس «حدّث الصلاحيات» تاني."); return Task.CompletedTask; }
                    using (var c = Db.Open())
                    {
                        var s = Db.StoreById(c, sid);
                        if (s == null || ShopifyApp.State(s) != "linked") { ShopifyApp.Back(res, "error", "متجرك مش مربوط بأبلكيشن Sellybot دلوقتي. اربطه الأول من تاب «الربط»."); return Task.CompletedTask; }
                        var no = ShopifyApp.Blocked(c, s);
                        if (no != null) { ShopifyApp.Back(res, no); return Task.CompletedTask; }
                        if (!Web.Allow("shapp-install:" + s.Id, 30, TimeSpan.FromHours(1))) { ShopifyApp.Page(res, 429, "جرّبت كتير، استنى شوية وجرّب تاني."); return Task.CompletedTask; }
                        ShopifyApp.Authorize(ctx, s);
                    }
                    return Task.CompletedTask;
                }
                string raw = (req.QueryString["shop"] ?? "").Trim().ToLowerInvariant();
                string shop = ShopifyAdmin.NormalizeShop(raw);
                if (shop == null || shop != raw || string.IsNullOrEmpty(req.QueryString["hmac"]))
                { ShopifyApp.Page(res, 400, "الصفحة دي بتتفتح من Shopify بس. افتح Sellybot من Settings ← Apps في متجرك على Shopify."); return Task.CompletedTask; }
                using (var c = Db.Open())
                {
                    var s = ShopifyApp.ByShop(c, shop, req.QueryString);
                    if (s == null) { ShopifyApp.Page(res, 403, "مالقيناش الأبلكيشن ده متجهز لمتجرك. كلّم دعم Sellybot."); return Task.CompletedTask; }
                    // opened from Settings ← Apps: already linked (a store without the edit scopes asks again with «حدّث الصلاحيات»: ?reauth above)
                    if (ShopifyApp.State(s) == "linked") { ShopifyApp.Back(res, "ok"); return Task.CompletedTask; }
                    var no = ShopifyApp.Blocked(c, s);
                    if (no != null) { ShopifyApp.Back(res, no); return Task.CompletedTask; }
                    if (!Web.Allow("shapp-install:" + s.Id, 30, TimeSpan.FromHours(1))) { ShopifyApp.Page(res, 429, "جرّبت كتير، استنى شوية وجرّب تاني."); return Task.CompletedTask; }
                    ShopifyApp.Authorize(ctx, s);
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

    // api/shopify-app-auto.ashx — the admin's local tool that makes the per-store apps with the Shopify CLI (outside the repo).
    // POST, header X-Sellybot-Key = ShopifyApp.AutoKey() (never in the URL), JSON {action, ...}:
    //   {"action":"pending"}                                         -> {"stores":[{id, slug, name, shop, state, clientId, requestedAt}]}
    //   {"action":"save", "store":<id|slug>, "shop", "clientId", "secret", "link"?}  -> the admin box's JSON + {id, slug, sent, wa}
    //   {"action":"link", "store":<id|slug>, "link"}                 -> the same
    //   save may carry "appPage" (https://dev.shopify.com/dashboard/<n>/apps/<n>): the admin hears once per app what's left there (+ "adminTold");
    //   "requestedOnly": true = 409 not_requested unless the owner still asks for it (the tool's «auto»)
    //   "embed": the app's chat bubble block handle (its theme app extension, e.g. "chat") = Stores.ShopifyAppEmbed (ShopifyApp.EmbedUrl)
    //   {"action":"notify", "text"(<=600), "key"(<=80)}              -> {ok, sent, why}: one WhatsApp to the admin per key per 6 hours
    // Refusals: {"error":code, "message"} with 401 (key), 400, 404 (store), 409, 429. Same checks and writes as the admin's box (ShopifyApp.Save).
    public class ShopifyAppAutoHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            try
            {
                if (req.HttpMethod != "POST") { Web.Error(res, 405, "method", "POST only"); return; }
                if (!Web.Allow("shapp-auto-ip:" + Web.Ip(req), 120, TimeSpan.FromHours(1)) || !Web.Allow("shapp-auto", 600, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "too many calls, wait a little"); return; }
                if (!Db.Configured) { res.StatusCode = 503; return; }
                var want = ShopifyApp.AutoKey(); var got = req.Headers["X-Sellybot-Key"] ?? "";
                bool keyOk = got.Length >= 32 && got.Length <= 128 && want != null && Secrets.Same(Encoding.UTF8.GetBytes(want), Encoding.UTF8.GetBytes(got));
                if (!keyOk && got.Length >= 32 && got.Length <= 128)
                {
                    // or the tool's own key: AppSettings ShopifyAppsKeyHash = SHA-256 hex of it (the tool's machine doesn't have the live AuthSecret)
                    string hash; using (var c0 = Db.Open()) hash = (Billing.Get(c0, "ShopifyAppsKeyHash") ?? "").Trim().ToLowerInvariant();
                    if (hash.Length == 64)
                        using (var sha = SHA256.Create())
                            keyOk = Secrets.Same(Encoding.ASCII.GetBytes(string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(got)).Select(x => x.ToString("x2")))), Encoding.ASCII.GetBytes(hash));
                }
                if (!keyOk) { Web.Error(res, 401, "bad_key", "unauthorized"); return; }
                var b = Web.Body(req, 4000);
                string action = (Web.Str(b, "action", 20) ?? "").ToLowerInvariant();
                if (action == "notify") { await ShopifyApp.Notify(b, res); return; }
                using (var c = Db.Open())
                {
                    if (action == "pending") { Web.Json(res, 200, new Dictionary<string, object> { { "stores", ShopifyApp.Pending(c) } }); return; }
                    if (action != "save" && action != "link") { Web.Error(res, 400, "bad_action", "action: pending, save, link or notify"); return; }
                    var s = Find(c, b);
                    if (s == null) { Web.Error(res, 404, "not_found", "no such store"); return; }
                    string page = action == "save" ? Web.Str(b, "appPage", 300) : null;
                    if (!string.IsNullOrEmpty(page) && !ShopifyApp.AppPageOk(page)) { Web.Error(res, 400, "bad_app_page", "appPage: https://dev.shopify.com/dashboard/<n>/apps/<n>"); return; }
                    string embed = action == "save" ? Web.Str(b, "embed", 60) : null;   // the app's chat bubble block (EmbedUrl)
                    if (embed != null && !ShopifyApp.EmbedOk(embed)) { Web.Error(res, 400, "bad_embed", "embed: 1 to 50 of a-z 0-9 -"); return; }
                    object ro;   // the tool's «auto»: only while the owner still asks for it (they may have pressed «إلغاء الطلب» while the app was being made)
                    if (action == "save" && b.TryGetValue("requestedOnly", out ro) && ro is bool && (bool)ro && ShopifyApp.State(s) != "requested")
                    { Web.Error(res, 409, "not_requested", "the owner isn't asking for the app any more (cancelled, or it was saved already)"); return; }
                    ShopifyApp.Told told;
                    var no = action == "save"
                        ? ShopifyApp.Save(c, s, Web.Str(b, "shop", 300), Web.Str(b, "clientId", 200), Web.Str(b, "secret", 300), Web.Str(b, "link", 600), out told)
                        : ShopifyApp.SaveLink(c, s, Web.Str(b, "link", 600), out told);
                    if (no != null) { Web.Error(res, no.Status, no.Code, no.Message); return; }
                    if (embed != null) using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyAppEmbed=@e WHERE Id=@s", "@e", embed, "@s", s.Id)) cmd.ExecuteNonQuery();
                    var j = ShopifyApp.SavedJson(c, s.Id, WaAccount.Origin(req), told);
                    if (action == "save") j["adminTold"] = !string.IsNullOrEmpty(page) && ShopifyApp.ReadyToAdmin(c, s.Id, page);
                    Web.Json(res, 200, j);
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "error", "something went wrong"); }
        }

        // "store": a number (or digits) = the id, else the slug
        static StoreInfo Find(SqlConnection c, Dictionary<string, object> b)
        {
            var id = Web.Int(b, "store");
            if (id.HasValue) return Db.StoreById(c, id.Value);
            var slug = (Web.Str(b, "store", 100) ?? "").ToLowerInvariant();
            return slug.Length == 0 ? null : Db.StoreBySlug(c, slug);
        }
    }
}
