// Messenger and Instagram (Meta): the store's Facebook Page and Instagram professional account answer customers'
// messages with the same assistant as the site chat and WhatsApp (same data, rules, tools and monthly quota).
//
// Two kinds of Meta app:
// - Sellybot's own app: the super admin saves its App ID, App Secret and the Facebook Login for Business configuration
//   IDs in admin.html → «مسنجر وإنستجرام» (AppSettings; the secret encrypted). Until Meta approves it (App Review) it only
//   works for people with a role on it, so only the platform's stores (Sellybot's own Page) and the testers use it.
// - Each store's own app (2026-11-20, dbo.MetaApps): the owner makes an app on developers.facebook.com with the same
//   steps and pastes its numbers in the dashboard tab. They're an admin of that app, so their Page answers everyone.
//   Its webhook URL carries the store (api/meta-webhook.ashx?s=<StoreId>) so we know whose secret signs the body.
// - «ضيفنا على صفحتك» (2026-11-23, MetaEasy below): no app of the owner's own. They add Sellybot's Facebook account to their
//   Page (messages only) and ask; the super admin links the Page for them through Sellybot's app.
// A link remembers the app its token came from (MetaLinks.AppId): webhooks and replies go through that app.
// - Messenger: the owner presses «اربط صفحتك» → Facebook login (configuration MetaFbConfig, or plain scopes when there's
//   none) → the Pages they manage (me/accounts) → we keep the chosen Page's access token and subscribe the Page to the
//   app's webhooks (messages, postbacks, echoes).
// - Instagram: "Instagram API with Unified Login", the only setup Meta gives new apps (2026). The owner logs in with
//   Instagram or Facebook (configuration MetaIgConfig) → a Business Integration System User token for their business
//   portfolio → their Instagram account (me/assigned_instagram_accounts) → subscribed to the webhooks. graph.facebook.com.
//   That's a store's own app now. Sellybot's app (since 2026-12-04, the user: a merchant's Instagram didn't show in Meta's
//   picker) links Instagram THROUGH ITS FACEBOOK PAGE, like Messenger: the same Messenger configuration (with instagram_basic +
//   instagram_manage_messages added), the Page's «instagram_business_account», the Page's token. The Page's «الرسائل» task
//   is what lets a person grant instagram_manage_messages (Meta's Page tasks), so «ضيفنا على صفحتك» covers both. Such a link
//   keeps "page:<PageId>" in BusinessId: it's subscribed through the Page and answers through /<PageId>/messages.
// Flow: Meta → api/meta-webhook.ashx (signed with the App Secret: X-Hub-Signature-256) → message saved (MetaMessages,
//       duplicates dropped) → 200 right away → background: wait a few seconds (customers send 2-3 short messages),
//       answer with the recent conversation, send with the Send API.
// Meta lets a business answer only within 24 hours of the customer's last message, and that's all the bot does.
// When the owner answers a customer by hand (an echo that isn't ours), the bot steps aside in that chat for a while.
// Plan gates "messenger" and "instagram" (open to every plan until the super admin picks a minimum).
// Built from Meta's docs (2026-11-19) and tested with a fake Graph API (settings MetaGraphBase / MetaDialogBase).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public class MetaException : Exception
    {
        public int Status, Code, Subcode;
        public MetaException(string message, int status = 0, int code = 0, int subcode = 0) : base(message) { Status = status; Code = code; Subcode = subcode; }
        public bool TokenDead { get { return Code == 190 || Code == 102; } }   // the owner removed the app, changed their password, ...
    }

    public class MetaLink
    {
        public int StoreId; public string Channel, AccountId, Name, Token, BusinessId, Status, AppId;
        public bool Enabled, Subscribed; public DateTime? LastAt;
        public int Comments;   // Facebook Page comments (MetaComments.cs): 0 off, 1 answer in the comment, 2 + a private message
    }

    // A Meta app: Sellybot's (StoreId null, AppSettings) or a store's own (dbo.MetaApps)
    public class MetaCreds { public int? StoreId; public string AppId, Secret, FbConfig, IgConfig; }

    // ---------- the platform's Meta app and the Graph API ----------
    public static class MetaApp
    {
        public const string Fb = "fb", Ig = "ig";
        public const string FbFeature = "messenger", IgFeature = "instagram";
        public static string Feature(string ch) { return ch == Fb ? FbFeature : IgFeature; }
        public static string Label(string ch) { return ch == Fb ? "المسنجر" : "الإنستجرام"; }
        public static bool Valid(string ch) { return ch == Fb || ch == Ig; }

        public static string Version { get { var v = (Web.Setting("MetaApiVersion", "v27.0") ?? "").Trim(); return v.Length == 0 ? "v27.0" : v; } }
        static string GraphBase { get { return (Web.Setting("MetaGraphBase", "https://graph.facebook.com/") ?? "").TrimEnd('/') + "/"; } }   // settings only for local tests
        static string DialogBase { get { return (Web.Setting("MetaDialogBase", "https://www.facebook.com/") ?? "").TrimEnd('/') + "/"; } }
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        static MetaApp() { Http.DefaultRequestHeaders.UserAgent.ParseAdd("Sellybot/1.0"); }

        public static string AppId(SqlConnection c) { return Billing.Get(c, "MetaAppId"); }
        public static string Secret(SqlConnection c) { var box = Billing.Get(c, "MetaAppSecret"); return string.IsNullOrEmpty(box) ? null : Secrets.Unprotect(box); }
        public static string Config(SqlConnection c, string ch) { return Billing.Get(c, ch == Fb ? "MetaFbConfig" : "MetaIgConfig"); }
        public static MetaCreds Shared(SqlConnection c) { return new MetaCreds { AppId = AppId(c), Secret = Secret(c), FbConfig = Config(c, Fb), IgConfig = Config(c, Ig) }; }

        // The store's own app, once its App ID and secret are saved
        public static MetaCreds Own(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT AppId, Secret, FbConfig, IgConfig FROM dbo.MetaApps WHERE StoreId=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read() || string.IsNullOrEmpty(r["AppId"] as string) || string.IsNullOrEmpty(r["Secret"] as string)) return null;
                var secret = Secrets.Unprotect((string)r["Secret"]);
                if (string.IsNullOrEmpty(secret)) return null;
                return new MetaCreds { StoreId = storeId, AppId = (string)r["AppId"], Secret = secret, FbConfig = r["FbConfig"] as string, IgConfig = r["IgConfig"] as string };
            }
        }

        // Sellybot's app answers only people with a role on it until App Review: the platform's own stores and the testers use it
        public static bool SharedOk(SqlConnection c, StoreInfo s) { return s != null && (s.IsAdmin || s.Slug == SiteBot.Slug || Tester(c, s)); }
        // The app a new link goes through: the store's own, or else Sellybot's for the stores above. null = none yet.
        public static MetaCreds For(SqlConnection c, StoreInfo s)
        {
            if (s == null) return null;
            return Own(c, s.Id) ?? (SharedOk(c, s) ? Shared(c) : null);
        }
        // The app a link was made with (its token belongs to that app). null = that app is gone: link again.
        public static MetaCreds ForLink(SqlConnection c, MetaLink l)
        {
            if (l == null) return null;
            var shared = Shared(c);
            if (string.IsNullOrEmpty(l.AppId) || l.AppId == shared.AppId) return shared;
            var own = Own(c, l.StoreId);
            return own != null && own.AppId == l.AppId ? own : null;
        }
        // Messenger works with plain scopes too; Instagram through Sellybot's app goes through the Page (the Messenger configuration);
        // a store's own app links Instagram with Unified Login, which needs its own configuration
        public static bool Ready(MetaCreds k, string ch) { return k != null && !string.IsNullOrEmpty(k.AppId) && k.Secret != null && (ch == Fb || IgByPage(k) || !string.IsNullOrEmpty(k.IgConfig)); }
        public static bool IgByPage(MetaCreds k) { return k != null && !k.StoreId.HasValue; }
        // An Instagram link made through its Facebook Page: BusinessId = "page:<PageId>"
        public const string ViaPage = "page:";
        public static string PageOf(string businessId) { return businessId != null && businessId.StartsWith(ViaPage) && businessId.Length > ViaPage.Length ? businessId.Substring(ViaPage.Length) : null; }
        public static string PageOf(MetaLink l) { return l != null && l.Channel == Ig ? PageOf(l.BusinessId) : null; }

        // Testers (MetaTesters): stores that may link through Sellybot's app without one of their own (SharedOk).
        // The tab used to stay hidden until the super admin ticked MetaLive; since 2026-11-21 it's open to every store (the
        // user: "عايزها تكون ظاهره لكله"), and the MetaLive setting is no longer read.
        public static string Testers(SqlConnection c) { return Billing.Get(c, "MetaTesters") ?? ""; }
        static bool Tester(SqlConnection c, StoreInfo s)
        {
            return Testers(c).Split(new[] { ',', ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Any(t => string.Equals(t.Trim(), s.Slug, StringComparison.OrdinalIgnoreCase));
        }
        // A store can link once the app it would link through is set up (its own, or Sellybot's for SharedOk stores)
        public static bool OpenFor(SqlConnection c, StoreInfo s, string ch) { return s != null && Ready(For(c, s), ch); }
        // What's missing before this store can link: "app" = its own Meta app, "config" = the Instagram Configuration ID, null = nothing
        public static string Missing(SqlConnection c, StoreInfo s, string ch)
        {
            var k = For(c, s);
            return k == null ? "app" : !Ready(k, ch) ? "config" : null;
        }

        // The numbers an owner or the super admin pastes: null = fine, else {error code, message}
        public static string[] CheckNumbers(string appId, string secret, string fbConfig, string igConfig)
        {
            Func<string, bool> digits = v => v.Length == 0 || Regex.IsMatch(v, "^[0-9]{5,30}$");
            if (appId.Length == 0 || !digits(appId)) return new[] { "bad_app", "الـ App ID أرقام بس. هتلاقيه في App settings ← Basic." };
            if (!digits(fbConfig) || !digits(igConfig)) return new[] { "bad_config", "الـ Configuration ID أرقام بس. هتلاقيه في Facebook Login for Business ← Configurations." };
            if (fbConfig.Length > 0 && fbConfig == igConfig) return new[] { "same_config", "نفس الـ Configuration ID في خانة المسنجر وخانة الإنستجرام. كل واحد ليه Configuration لوحده: بتاع الإنستجرام هو اللي فيه instagram_basic و instagram_manage_messages." };
            if (secret.Length > 0 && !Regex.IsMatch(secret, "^[0-9a-fA-F]{20,64}$")) return new[] { "bad_secret", "الـ App Secret مش مظبوط. انسخه زي ما هو من App settings ← Basic (Show)." };
            return null;
        }
        // Whether the owner sees the «مسنجر وإنستجرام» tab: every store (it was hidden until MetaLive before 2026-11-21)
        public static bool Visible(SqlConnection c, StoreInfo s) { return s != null; }

        public static string VerifyToken(SqlConnection c, bool create)
        {
            var v = Billing.Get(c, "MetaVerifyToken");
            if (string.IsNullOrEmpty(v) && create) { v = WhatsAppBot.NewKey().Substring(0, 32); Billing.Set(c, "MetaVerifyToken", v); }
            return v;
        }

        // A store's own webhook handshake token. Its MetaApps row starts with it, the first time the owner's tab asks.
        public static string OwnVerifyToken(SqlConnection c, int storeId, bool create)
        {
            using (var cmd = Db.Cmd(c, "SELECT VerifyToken FROM dbo.MetaApps WHERE StoreId=@s", "@s", storeId))
            {
                var v = cmd.ExecuteScalar() as string;
                if (v != null || !create) return v;
            }
            try
            {
                using (var cmd = Db.Cmd(c, "IF NOT EXISTS (SELECT 1 FROM dbo.MetaApps WHERE StoreId=@s) INSERT INTO dbo.MetaApps(StoreId, VerifyToken) VALUES(@s, @t)",
                    "@s", storeId, "@t", WhatsAppBot.NewKey().Substring(0, 32))) cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // two requests at once: the other one made it
            return OwnVerifyToken(c, storeId, false);
        }

        public static string RedirectUri(HttpRequest req) { return WaAccount.Origin(req) + "/api/meta-connect.ashx"; }
        // Sellybot's app: no store; a store's own app: ?s=<StoreId>
        public static string HookUrl(HttpRequest req, int? storeId = null) { return WaAccount.Origin(req) + "/api/meta-webhook.ashx" + (storeId.HasValue ? "?s=" + storeId.Value : ""); }

        public static string DialogUrl(MetaCreds k, HttpRequest req, string ch, string state)
        {
            var q = new StringBuilder(DialogBase).Append(Version).Append("/dialog/oauth?client_id=").Append(Uri.EscapeDataString(k.AppId))
                .Append("&redirect_uri=").Append(Uri.EscapeDataString(RedirectUri(req))).Append("&state=").Append(Uri.EscapeDataString(state))
                .Append("&response_type=code");
            bool byPage = ch == Ig && IgByPage(k);
            var config = ch == Fb || byPage ? k.FbConfig : k.IgConfig;
            if (!string.IsNullOrEmpty(config)) q.Append("&config_id=").Append(Uri.EscapeDataString(config)).Append("&override_default_response_type=true");
            else q.Append("&scope=").Append(Uri.EscapeDataString("pages_show_list,pages_messaging,pages_manage_metadata,business_management" + (byPage ? ",instagram_basic,instagram_manage_messages" : "")));
            return q.ToString();
        }

        // appsecret_proof: Meta accepts it always and requires it when "Require App Secret" is on in the app's settings
        static string Proof(string secret, string token)
        {
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(secret)))
                return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(token)).Select(b => b.ToString("x2")));
        }

        // path is relative to the version ("me/accounts?fields=..."); token goes as access_token (+ appsecret_proof)
        // host: another Graph host (MetaPosts: graph-video.facebook.com for Page videos); null = the usual one
        public static async Task<JsonElement> Call(HttpMethod method, string path, string token, string secret, object body = null, string host = null)
        {
            var url = new StringBuilder(host ?? GraphBase).Append(Version).Append('/').Append(path);
            if (token != null)
            {
                url.Append(path.Contains("?") ? "&" : "?").Append("access_token=").Append(Uri.EscapeDataString(token));
                if (!string.IsNullOrEmpty(secret) && !token.Contains("|")) url.Append("&appsecret_proof=").Append(Proof(secret, token));
            }
            var req = new HttpRequestMessage(method, url.ToString());
            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            if (body != null) req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            HttpResponseMessage resp;
            try { resp = await Http.SendAsync(req); }
            catch (Exception ex) { Log.Error(ex); throw new MetaException("مقدرناش نوصل لفيسبوك دلوقتي. جرّب تاني كمان شوية."); }
            using (resp)
            {
                string text = await resp.Content.ReadAsStringAsync();
                JsonElement root = default(JsonElement); bool parsed = false;
                try { using (var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text)) { root = doc.RootElement.Clone(); parsed = true; } } catch { }
                int status = (int)resp.StatusCode;
                if (status >= 200 && status < 300 && parsed) return root;
                int code = 0, sub = 0; string msg = null;
                JsonElement err;
                if (parsed && root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out err) && err.ValueKind == JsonValueKind.Object)
                {
                    msg = WaJson.S(err, "error_user_msg", "message");
                    int.TryParse(WaJson.S(err, "code") ?? "", out code); int.TryParse(WaJson.S(err, "error_subcode") ?? "", out sub);
                }
                Log.Error(new Exception("Meta " + method + " " + path.Split('?')[0] + " -> " + status + " #" + code + "/" + sub + " " + (msg ?? "")));
                throw Friendly(status, code, sub, msg);
            }
        }

        public const string NoPermission = "ناقص صلاحية من فيسبوك. اربط تاني ووافق على كل الصلاحيات اللي بتتطلب.";
        // Meta subscribes a Page to an app's webhooks only for someone who can moderate it: MANAGE, CREATE_CONTENT or MODERATE
        // (the Page Subscribed Apps reference). «ضيفنا على صفحتك» asks for «الرسائل والمكالمات» + «نشاط المجتمع» (MESSAGING +
        // MODERATE); with the messages alone the link is made and nothing arrives (the user, 2026-12-04). tasks = me/accounts' tasks.
        public static bool MessagesOnly(string tasks)
        {
            if (string.IsNullOrEmpty(tasks)) return false;   // not known (an older pick list): say nothing
            var t = tasks.Split(',');
            return !t.Contains("MANAGE") && !t.Contains("CREATE_CONTENT") && !t.Contains("MODERATE");
        }
        public const string NeedsModerate = "حساب Sellybot عنده «الرسائل» بس على الصفحة دي، وفيسبوك مش بيبعت رسايل الصفحة غير لحد عنده «نشاط المجتمع» كمان."
            + " فعّل «نشاط المجتمع» لحساب Sellybot من «الوصول إلى الصفحة» ← «الأشخاص الذين لديهم حق الوصول إلى المهام»، وبعدها دوس «🔄 جدّد الربط».";

        static MetaException Friendly(int status, int code, int sub, string msg)
        {
            string why = (msg ?? "").Trim(); if (why.Length > 160) why = why.Substring(0, 160);
            string text;
            if (code == 190 || code == 102) text = "الربط بفيسبوك وقف (الصلاحية اتشالت، أو الباسورد اتغيّر). اربط تاني من «مسنجر وإنستجرام».";
            else if (code == 10 && sub == 2018278) text = "عدّى أكتر من 24 ساعة على آخر رسالة من الزبون، وفيسبوك مش بيسمح بالرد بعدها.";
            else if (code == 551 || sub == 1545041) text = "الشخص ده مش متاح يستقبل رسايل دلوقتي.";
            else if (code == 10903) text = "صاحب الكومنت صفحة فيسبوك مش شخص، وفيسبوك مش بيسمح برسالة خاصة لصفحة.";
            else if (code == 10 || code == 200 || (code >= 200 && code < 300)) text = NoPermission;
            else if (code == 4 || code == 17 || code == 32 || code == 613 || status == 429) text = "فيسبوك بيقول الطلبات كتير دلوقتي، هنحاول تاني بعد شوية.";
            else text = "فيسبوك رفض الطلب" + (why.Length > 0 ? ": " + why : "") + " (" + status + (code > 0 ? " #" + code : "") + ").";
            return new MetaException(text, status, code, sub);
        }

        // ---- the OAuth state: which store and which channel, who started it (o = the owner's dashboard, a = the super admin
        // linking Sellybot's own Page from admin.html), signed, good for 20 minutes ----
        public static string State(int storeId, string ch, bool admin = false)
        {
            string payload = storeId + "." + ch + "." + DateTimeOffset.UtcNow.AddMinutes(20).ToUnixTimeSeconds() + "." + WhatsAppBot.NewKey().Substring(0, 12) + "." + (admin ? "a" : "o");
            return payload + "." + StateSig(payload);
        }

        public static bool ReadState(string state, out int storeId, out string ch, out bool admin)
        {
            storeId = 0; ch = null; admin = false;
            var p = (state ?? "").Split('.');
            if (p.Length != 6) return false;
            string payload = string.Join(".", p.Take(5));
            if (!Secrets.Same(Encoding.UTF8.GetBytes(StateSig(payload)), Encoding.UTF8.GetBytes(p[5]))) return false;
            long exp;
            if (!long.TryParse(p[2], out exp) || exp < DateTimeOffset.UtcNow.ToUnixTimeSeconds()) return false;
            if (!int.TryParse(p[0], out storeId) || !Valid(p[1]) || (p[4] != "a" && p[4] != "o")) return false;
            ch = p[1]; admin = p[4] == "a";
            return true;
        }

        static string StateSig(string payload)
        {
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes((Web.Setting("AuthSecret") ?? "") + "|meta-state")))
                return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(payload)).Select(b => b.ToString("x2"))).Substring(0, 32);
        }

        // Webhook bodies are signed with the App Secret: X-Hub-Signature-256: sha256=<hex of HMAC-SHA256(secret, raw body)>
        public static bool SignatureOk(string secret, byte[] body, string header)
        {
            if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(header) || !header.StartsWith("sha256=")) return false;
            byte[] mac; using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(secret))) mac = h.ComputeHash(body);
            string want = string.Concat(mac.Select(b => b.ToString("x2")));
            return Secrets.Same(Encoding.UTF8.GetBytes(want), Encoding.UTF8.GetBytes(header.Substring(7).Trim().ToLowerInvariant()));
        }

        // ---- the links (one Page / one Instagram account per store) ----
        public static MetaLink Link(SqlConnection c, int storeId, string ch) { return One(c, "StoreId=@a AND Channel=@b", storeId, ch); }
        public static MetaLink LinkFor(SqlConnection c, string ch, string accountId) { return One(c, "Channel=@b AND AccountId=@a", accountId, ch); }

        static MetaLink One(SqlConnection c, string where, object a, string ch)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 * FROM dbo.MetaLinks WHERE " + where, "@a", a, "@b", ch))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                return new MetaLink
                {
                    StoreId = (int)r["StoreId"], Channel = (string)r["Channel"], AccountId = (string)r["AccountId"], Name = r["Name"] as string,
                    Token = Secrets.Unprotect((string)r["Token"]), BusinessId = r["BusinessId"] as string, Status = r["Status"] as string, AppId = r["AppId"] as string,
                    Enabled = (bool)r["Enabled"], Subscribed = (bool)r["Subscribed"], Comments = Convert.ToInt32(r["Comments"]),
                    LastAt = r["LastAt"] is DateTime ? DateTime.SpecifyKind((DateTime)r["LastAt"], DateTimeKind.Utc) : (DateTime?)null,
                };
            }
        }

        public static void SetStatus(SqlConnection c, int storeId, string ch, string status)
        {
            if (status != null && status.Length > 400) status = status.Substring(0, 400);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaLinks SET Status=@st" + (status == null ? ", LastAt=SYSUTCDATETIME()" : "") + " WHERE StoreId=@s AND Channel=@ch",
                "@st", (object)status ?? DBNull.Value, "@s", storeId, "@ch", ch)) cmd.ExecuteNonQuery();
        }

        // Subscribes the account to the app's webhooks; null = done, otherwise why not. feed: the Page's comments too (MetaComments.cs)
        // page: an Instagram account linked through its Page (PageOf): the Page's subscription brings its Instagram messages too, so the
        // Page is subscribed with its own Messenger fields (and its comments when this store's Messenger link of that Page has them on)
        public static async Task<string> Subscribe(string ch, string accountId, string token, string secret, bool feed = false, string page = null, int storeId = 0)
        {
            try
            {
                if (page != null)
                {
                    bool f = false;
                    if (storeId > 0) using (var c = Db.Open()) { var fl = Link(c, storeId, Fb); f = fl != null && fl.AccountId == page && fl.Comments > 0; }
                    ch = Fb; accountId = page; feed = f;
                }
                string fields = ch == Fb ? "messages,messaging_postbacks,message_echoes," + MetaAds.Field + (feed ? ",feed" : "") : "messages";   // the ad a customer came from (MetaAds.cs)
                await Call(HttpMethod.Post, Uri.EscapeDataString(accountId) + "/subscribed_apps?subscribed_fields=" + fields, token, secret);
                return null;
            }
            catch (MetaException ex) { return ex.Message; }
        }

        // Saves the link (replacing this store's old one on that channel) and subscribes it to the app k it came through.
        // Returns an error, or null.
        public static async Task<string> Save(int storeId, string ch, string accountId, string name, string token, string businessId, MetaCreds k, string tasks = null)
        {
            int comments = 0;
            using (var c = Db.Open())
            {
                var other = LinkFor(c, ch, accountId);
                // another store of the same merchant (ShopBrands.cs): say which one, and that a Page answers for one store
                var sibling = other != null && other.StoreId != storeId ? ShopBrands.LinkedInGroup(c, storeId, other.StoreId) : null;
                if (sibling != null)
                    return (ch == Fb ? "الصفحة دي" : "حساب الإنستجرام ده") + " مربوط بمتجرك «" + sibling + "». كل " + (ch == Fb ? "صفحة" : "حساب") +
                           " بيرد لمتجر واحد بس ببياناته: اربط هنا " + (ch == Fb ? "صفحة" : "حساب") + " النشاط ده، أو شيل الربط من «" + sibling + "» الأول.";
                if (other != null && other.StoreId != storeId)
                    return ch == Fb ? "الصفحة دي مربوطة بمتجر تاني على Sellybot. لو ده متجرك القديم، شيل الربط منه الأول." : "حساب الإنستجرام ده مربوط بمتجر تاني على Sellybot. لو ده متجرك القديم، شيل الربط منه الأول.";
                // linking the same Page again (a new token, e.g. after adding a permission) keeps its comments setting
                if (other != null) comments = other.Comments;
                // a Page linked for the first time answers its comments too, under the comment and in one private message (the user,
                // 2026-12-08: «عايز يبقى شغال في الكومنتات و الرسايل لو عطيني صلاحيه»), when the Page gave the comments' task (MODERATE)
                else if (ch == Fb && !MessagesOnly(tasks)) comments = MetaComments.WithMessage;
            }
            var why = await Subscribe(ch, accountId, token, k.Secret, comments > 0, ch == Ig ? PageOf(businessId) : null, storeId);
            // Facebook refused the Page's posts (feed) but may take its messages: the messages linked, the comments stay off
            if (why != null && ch == Fb && comments > 0 && await Subscribe(ch, accountId, token, k.Secret, false) == null) { why = null; comments = MetaComments.Off; }
            if (why != null && (ch == Fb || PageOf(businessId) != null) && MessagesOnly(tasks)) why = NeedsModerate;   // what to change, not «اربط تاني»
            using (var c = Db.Open())
            {
                using (var cmd = Db.Cmd(c, @"DELETE FROM dbo.MetaLinks WHERE StoreId=@s AND Channel=@ch;
                    INSERT INTO dbo.MetaLinks(StoreId, Channel, AccountId, Name, Token, BusinessId, Enabled, Subscribed, Status, AppId, Comments) VALUES(@s, @ch, @a, @n, @t, @b, 1, @sub, @st, @app, @cm);
                    DELETE FROM dbo.MetaConnects WHERE StoreId=@s AND Channel IN (@ch, @ach);",
                    "@s", storeId, "@ch", ch, "@ach", MetaEasy.AdminKey(ch), "@a", accountId, "@n", (object)Cut(name, 200) ?? DBNull.Value, "@t", Secrets.Protect(token),
                    "@b", (object)businessId ?? DBNull.Value, "@sub", why == null, "@app", k.AppId, "@cm", comments,
                    "@st", why == null ? (object)DBNull.Value : Cut("⚠️ الربط تم، بس فيسبوك ماوافقش يبعتلنا الرسايل: " + why, 400)))
                    cmd.ExecuteNonQuery();
            }
            if (why == null) MerchantHello.Fire(storeId, ch == Fb ? "fb" : "ig");   // «مبروك الربط», once (MerchantHello.cs)
            if (ch == Fb) MetaPull.Queue(storeId);   // everyone who wrote to the Page before: into «زبايني» and «ابعت عرض» (MetaPull.cs)
            return null;
        }

        public static string Cut(string s, int n) { return s == null ? null : (s.Length > n ? s.Substring(0, n) : s); }

        // Where a customer opens a chat with this account
        public static string ChatUrl(MetaLink l)
        {
            if (l == null) return null;
            if (l.Channel == Fb) return "https://m.me/" + l.AccountId;
            return string.IsNullOrEmpty(l.Name) ? null : "https://ig.me/m/" + l.Name.TrimStart('@');
        }
    }

    // ---------- «ضيفنا على صفحتك» (2026-11-23): linking without a Meta app of the owner's own ----------
    // Sellybot can't get Business Verification yet (no سجل تجاري), so its app can't pass App Review, and an owner can't link their
    // Page through it by themselves. The way agencies do it instead: the owner adds Sellybot's Facebook account (MetaAgentName /
    // MetaAgentUrl, an admin of Sellybot's app) to their Page with only the «الرسائل» + «نشاط المجتمع» tasks (Meta wants MESSAGING +
    // MODERATE from whoever's token answers), and asks here. The super admin accepts that on Facebook, then links the Page for the
    // store from admin.html (meta-connect.ashx?start=fb&for=<StoreId>): Facebook's login as that account, through Sellybot's app.
    // The Page token is a role user's, like Sellybot's own Page, which answers everyone (2026-11-20). Whether a merchant's Page
    // does too was not tried on real Meta when this was written.
    // That login's pick list holds every Page the account manages, so it waits in MetaConnects under "a"+channel: the owner's
    // tab reads only "fb" / "ig" and never sees the other stores' Pages.
    public static class MetaEasy
    {
        public const string Pending = "pending", Problem = "problem", Done = "done";
        public static string AgentName(SqlConnection c) { return (Billing.Get(c, "MetaAgentName") ?? "").Trim(); }
        public static string AgentUrl(SqlConnection c) { return (Billing.Get(c, "MetaAgentUrl") ?? "").Trim(); }
        // Owners see it once the admin named the account to add and Sellybot's app can link Pages
        public static bool Open(SqlConnection c) { return AgentName(c).Length > 0 && MetaApp.Ready(MetaApp.Shared(c), MetaApp.Fb); }
        public static string AdminKey(string ch) { return "a" + ch; }

        public class Ask { public int StoreId; public string PageUrl, IgUser, Status, Note; public DateTime CreatedAt, UpdatedAt; }

        public static Ask Get(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.MetaRequests WHERE StoreId=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                return r.Read() ? Read(r) : null;
        }

        static Ask Read(SqlDataReader r)
        {
            return new Ask { StoreId = (int)r["StoreId"], PageUrl = (string)r["PageUrl"], IgUser = r["IgUser"] as string, Status = (string)r["Status"], Note = r["Note"] as string,
                CreatedAt = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc), UpdatedAt = DateTime.SpecifyKind((DateTime)r["UpdatedAt"], DateTimeKind.Utc) };
        }

        public static Dictionary<string, object> Json(Ask a)
        {
            if (a == null) return null;
            return new Dictionary<string, object> { { "pageUrl", a.PageUrl }, { "igUser", a.IgUser ?? "" }, { "status", a.Status }, { "note", a.Note ?? "" },
                { "createdAt", a.CreatedAt.ToString("o") }, { "updatedAt", a.UpdatedAt.ToString("o") } };
        }

        // A Facebook link as people paste it (www. / m. / web. / business.facebook.com, fb.com, fb.me, profile.php?id=…), or just
        // the Page's name. Comes back as https://<host><path>, without tracking parameters. null = not a Facebook link.
        public static string FacebookUrl(string raw)
        {
            string v = (raw ?? "").Trim();
            if (v.Length == 0 || v.Length > 300) return null;
            if (!v.Contains("://"))
                v = Regex.IsMatch(v, @"^@?[A-Za-z0-9.\-]{3,80}$") && !v.ToLowerInvariant().Contains("facebook.") && !v.ToLowerInvariant().StartsWith("fb.")
                    ? "https://www.facebook.com/" + v.TrimStart('@') : "https://" + v;
            Uri u;
            if (!Uri.TryCreate(v, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http")) return null;
            string host = u.Host.ToLowerInvariant();
            if (!(host == "facebook.com" || host.EndsWith(".facebook.com") || host == "fb.com" || host == "www.fb.com" || host == "fb.me")) return null;
            string path = u.AbsolutePath, id = HttpUtility.ParseQueryString(u.Query)["id"];
            bool hasId = !string.IsNullOrEmpty(id) && Regex.IsMatch(id, "^[0-9]{5,30}$");
            if (path.Trim('/').Length == 0 && !hasId) return null;
            return MetaApp.Cut("https://" + host + path + (hasId ? "?id=" + id : ""), 300);
        }

        // An Instagram username, or its link: "" = none given, null = not a username
        public static string IgUser(string raw)
        {
            string v = (raw ?? "").Trim();
            if (v.Length == 0) return "";
            var m = Regex.Match(v, @"instagram\.com/([^/?#\s]+)", RegexOptions.IgnoreCase);
            if (m.Success) v = m.Groups[1].Value;
            v = v.TrimStart('@').Trim();
            return Regex.IsMatch(v, @"^[A-Za-z0-9._]{1,30}$") ? v.ToLowerInvariant() : null;
        }

        public static void Set(SqlConnection c, int storeId, string status, string note)
        {
            note = MetaApp.Cut(note, 400);
            var was = Get(c, storeId);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaRequests SET Status=@st, Note=@n, UpdatedAt=SYSUTCDATETIME() WHERE StoreId=@s",
                "@st", status, "@n", (object)note ?? DBNull.Value, "@s", storeId)) cmd.ExecuteNonQuery();
            // the owner's phone app: done, or a new problem (not the same one again)
            if (was != null && (was.Status != status || (status == Problem && (was.Note ?? "") != (note ?? "")))) StoreEvents.MetaAsk(c, storeId, status, note);
        }

        // «قول للتاجر إن فيه مشكلة» (the user, 2026-12-04: «محتاج ان الرساله دي بردو تتبعت لرقم الواتس»): besides the dashboard and the
        // phone app (Set), the admin's note goes on WhatsApp from Sellybot's own number, the plan messages' way (PlanTell.WaOnly).
        // Why it can't go (the admin's toast), or null.
        public static string TellProblem(SqlConnection c, StoreInfo s, string note)
        {
            string store = (s.Name ?? "").Trim();
            var t = "⚠️ *لسه مقدرناش نربط صفحتك" + (store.Length > 0 ? " يا " + store : "") + "*\n" + MetaApp.Cut(note, 400).Trim() +
                    "\n\nاعمل اللي فوق، وبعدين دوس «✅ ابعت الطلب تاني» في صفحة «مسنجر وإنستجرام» في لوحتك." +
                    "\n\n• افتح «مسنجر وإنستجرام»:\nhttps://sellybot.online/dashboard.html#social";
            return PlanTell.WaOnly(c, s, t, "meta-problem-" + s.Id + "-" + DateTime.UtcNow.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        // After the admin links a channel for the store: done once the Page (and the Instagram account, when asked for) are linked
        public static void Settle(SqlConnection c, int storeId)
        {
            var a = Get(c, storeId);
            if (a == null || a.Status == Done) return;
            bool fb = MetaApp.Link(c, storeId, MetaApp.Fb) != null, ig = string.IsNullOrEmpty(a.IgUser) || MetaApp.Link(c, storeId, MetaApp.Ig) != null;
            if (fb && ig) Set(c, storeId, Done, null);
        }

        // The admin's pick list from linking a store's Page / account (MetaConnects "a"+ch): id, name, and the store that already has it
        public static List<Dictionary<string, object>> AdminChoices(SqlConnection c, int storeId, string ch)
        {
            string box;
            using (var cmd = Db.Cmd(c, "SELECT Choices FROM dbo.MetaConnects WHERE StoreId=@s AND Channel=@ch AND ExpiresAt > SYSUTCDATETIME()", "@s", storeId, "@ch", AdminKey(ch)))
                box = cmd.ExecuteScalar() as string;
            var json = box == null ? null : Secrets.Unprotect(box);
            if (json == null) return null;
            var list = new List<Dictionary<string, object>>();
            foreach (var x in JsonSerializer.Deserialize<List<Dictionary<string, string>>>(json))
            {
                string id = x.ContainsKey("id") ? x["id"] : "", taken = null;
                using (var cmd = Db.Cmd(c, "SELECT TOP 1 s.Slug FROM dbo.MetaLinks l JOIN dbo.Stores s ON s.Id = l.StoreId WHERE l.Channel=@ch AND l.AccountId=@a AND l.StoreId<>@s",
                    "@ch", ch, "@a", id, "@s", storeId)) taken = cmd.ExecuteScalar() as string;
                list.Add(new Dictionary<string, object> { { "id", id }, { "name", x.ContainsKey("name") ? x["name"] : "" }, { "taken", taken },
                    { "weak", ch == MetaApp.Fb && MetaApp.MessagesOnly(x.ContainsKey("tasks") ? x["tasks"] : null) } });
            }
            return list;
        }

        // admin.html: the asks still open, the ones settled in the last week, and every store still linked (so it can be unlinked).
        // 10 a page from the server (the user, 2026-12-04, the same as «سيرفر الواتساب»): which kind (f), a store's name / link /
        // Page / Instagram (q), and the page; the counts of each kind for the filter's buttons (with the search, without the kind).
        // The kinds are the web's askSt: pending / problem / done (its Page still linked) / off (settled, the Page unlinked since,
        // only under «الكل»). Waiting ones first, oldest on top (a queue); settled ones newest first.
        public const int PerPage = 10;
        static readonly string[] Kinds = { "pending", "problem", "done", "all" };
        public static Dictionary<string, object> ForAdmin(SqlConnection c, string f, string q, int page)
        {
            q = (q ?? "").Trim(); if (q.Length > 80) q = q.Substring(0, 80);
            f = (f ?? "").ToLowerInvariant();
            string like = "%" + q.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
            const string Set = @"WITH a AS (SELECT r.*, s.Slug, s.Name AS StoreName,
                    CASE WHEN r.Status = 'pending' THEN 0 WHEN r.Status = 'problem' THEN 1
                         WHEN r.Status = 'done' AND EXISTS (SELECT 1 FROM dbo.MetaLinks l WHERE l.StoreId = r.StoreId AND l.Channel = 'fb') THEN 2
                         WHEN r.Status = 'done' THEN 3 ELSE 4 END AS K
                FROM dbo.MetaRequests r JOIN dbo.Stores s ON s.Id = r.StoreId
                WHERE (r.Status <> 'done' OR r.UpdatedAt > DATEADD(DAY,-7,SYSUTCDATETIME()) OR EXISTS (SELECT 1 FROM dbo.MetaLinks l WHERE l.StoreId = r.StoreId))
                  AND (@q = '' OR s.Name LIKE @l OR s.Slug LIKE @l OR r.PageUrl LIKE @l OR r.IgUser LIKE @l)) ";
            var counts = Kinds.ToDictionary(k => k, k => 0);
            using (var cmd = Db.Cmd(c, Set + "SELECT K, COUNT(*) AS N FROM a GROUP BY K", "@q", q, "@l", like))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    int k = (int)r["K"], n = (int)r["N"];
                    counts["all"] += n;
                    if (k < 3) counts[Kinds[k]] += n;
                }
            // the first look (no kind asked for yet): the ones waiting for us, or everything when none is
            if (Array.IndexOf(Kinds, f) < 0) f = counts["pending"] > 0 ? "pending" : "all";
            int want = f == "all" ? -1 : Array.IndexOf(Kinds, f), total = counts[f];
            int pages = Math.Max(1, (total + PerPage - 1) / PerPage);
            page = Math.Max(1, Math.Min(page, pages));
            var asks = new List<Tuple<Ask, string, string>>();
            using (var cmd = Db.Cmd(c, Set + @"SELECT * FROM a WHERE @k < 0 OR K = @k
                ORDER BY K, CASE WHEN Status = 'done' THEN UpdatedAt END DESC, UpdatedAt, StoreId
                OFFSET @o ROWS FETCH NEXT @n ROWS ONLY", "@q", q, "@l", like, "@k", want, "@o", (page - 1) * PerPage, "@n", PerPage))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) asks.Add(Tuple.Create(Read(r), (string)r["Slug"], (string)r["StoreName"]));
            var list = new List<Dictionary<string, object>>();
            foreach (var t in asks)
            {
                var d = Json(t.Item1);
                d["store"] = t.Item1.StoreId; d["slug"] = t.Item2; d["storeName"] = t.Item3;
                foreach (var ch in new[] { MetaApp.Fb, MetaApp.Ig })
                {
                    var l = MetaApp.Link(c, t.Item1.StoreId, ch);
                    var one = new Dictionary<string, object> { { "allowed", PlanGate.Allows(c, Db.StoreById(c, t.Item1.StoreId), MetaApp.Feature(ch)) } };
                    if (l != null) one["link"] = new Dictionary<string, object> { { "id", l.AccountId }, { "name", l.Name ?? "" }, { "enabled", l.Enabled }, { "status", l.Status ?? "" } };
                    // the comments on the Page's posts and ads (MetaComments.cs): the admin switches them for the owner, from this row
                    if (l != null && ch == MetaApp.Fb)
                        ((Dictionary<string, object>)one["link"])["comments"] = new Dictionary<string, object>(MetaComments.Counts(c, t.Item1.StoreId)) { { "mode", l.Comments } };
                    var choices = AdminChoices(c, t.Item1.StoreId, ch);
                    if (choices != null) one["choices"] = choices;
                    d[ch] = one;
                }
                list.Add(d);
            }
            int waiting;   // the menu's count: every ask waiting for us, whatever the search
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.MetaRequests r JOIN dbo.Stores s ON s.Id = r.StoreId WHERE r.Status = 'pending'")) waiting = (int)cmd.ExecuteScalar();
            return new Dictionary<string, object> { { "asks", list }, { "asksF", f }, { "asksQ", q }, { "asksPage", page }, { "asksPages", pages }, { "asksTotal", total },
                { "asksPerPage", PerPage }, { "asksCounts", counts }, { "asksWaiting", waiting } };
        }
    }

    // ---------- the assistant on Messenger / Instagram ----------
    public static class MetaBot
    {
        static readonly TimeSpan Debounce = TimeSpan.FromSeconds(4);

        // QuickReply: the payload of a quick-reply button the customer pressed (the phone-number button carries their number)
        public class Incoming { public string Customer, Text, Mid, AppId, ImageUrl, AudioUrl, MediaType, QuickReply; public bool Echo, Deleted, HasMedia; public MetaAds.Ad Ad; }

        // one entry of entry[].messaging[]
        public static Incoming Parse(JsonElement ev)
        {
            var x = new Incoming();
            var msg = WaJson.O(ev, "message");
            var post = WaJson.O(ev, "postback");
            string sender = WaJson.O(ev, "sender").HasValue ? WaJson.S(WaJson.O(ev, "sender").Value, "id") : null;
            string recipient = WaJson.O(ev, "recipient").HasValue ? WaJson.S(WaJson.O(ev, "recipient").Value, "id") : null;
            if (msg.HasValue)
            {
                var m = msg.Value;
                x.Echo = WaJson.B(m, "is_echo") ?? false;
                x.Deleted = WaJson.B(m, "is_deleted") ?? false;
                x.Mid = WaJson.S(m, "mid");
                x.AppId = WaJson.S(m, "app_id");
                x.Text = WaJson.S(m, "text");
                var qr = WaJson.O(m, "quick_reply");
                if (qr.HasValue) x.QuickReply = WaJson.S(qr.Value, "payload");
                JsonElement atts;
                if (m.TryGetProperty("attachments", out atts) && atts.ValueKind == JsonValueKind.Array)
                    foreach (var a in atts.EnumerateArray())
                    {
                        x.HasMedia = true;
                        string type = (WaJson.S(a, "type") ?? "").ToLowerInvariant();
                        var payload = WaJson.O(a, "payload");
                        string url = payload.HasValue ? WaJson.S(payload.Value, "url") : null;
                        if (type == "image" && x.ImageUrl == null && !string.IsNullOrEmpty(url)) x.ImageUrl = url;
                        if (type == "audio" && x.AudioUrl == null && !string.IsNullOrEmpty(url)) x.AudioUrl = url;   // a voice note (Voice.cs)
                        else if (x.MediaType == null && type != "image") x.MediaType = type;
                        // a shared post / story mention arrives with a link and no text: its title, if any, is enough to talk about
                        if (x.Text == null && (type == "share" || type == "story_mention" || type == "ig_reel" || type == "reel" || type == "fallback"))
                            x.Text = payload.HasValue ? WaJson.S(payload.Value, "title") : null;
                    }
            }
            else if (post.HasValue)
            {
                x.Mid = WaJson.S(post.Value, "mid");
                x.Text = WaJson.S(post.Value, "title", "payload");   // a button or ice-breaker the customer pressed
            }
            x.Customer = x.Echo ? recipient : sender;
            if (!x.Echo) x.Ad = MetaAds.Read(ev, msg);   // a click on a Click-to-Messenger ad (MetaAds.cs)
            return x;
        }

        public static void Handle(SqlConnection c, StoreInfo s, MetaLink link, Incoming m, string appId)
        {
            if (string.IsNullOrEmpty(m.Customer) || m.Customer == link.AccountId || m.Deleted) return;
            string ch = link.Channel, chat = m.Customer;
            string text = (m.Text ?? "").Trim();
            if (text.Length > 2000) text = text.Substring(0, 2000);

            if (m.Echo)
            {
                // what we sent ourselves comes back as an echo: ignore it. Anything else is the owner answering by hand
                // (from the Page inbox / the Instagram app): the bot steps aside in this chat for a while.
                if (!string.IsNullOrEmpty(m.AppId) && m.AppId == appId) return;
                if (text.Length > 0 && IsOurs(c, s.Id, ch, chat, text)) return;
                if (text.Length == 0 && m.HasMedia && Inbox.SentPicture(c, s.Id, ch, chat)) return;   // a picture sent from SellyChat
                Save(c, s.Id, ch, chat, false, text.Length > 0 ? text : "[ملف/صورة من المتجر]", "owner:" + (m.Mid ?? Guid.NewGuid().ToString("N")));
                return;
            }

            // «📣 جاي من إعلان» (MetaAds.cs): a click with no words yet waits for the customer's first message; the ad goes under it
            var ad = m.Ad;
            if (ad != null && text.Length == 0 && !m.HasMedia) { MetaAds.Remember(s.Id, ch, chat, ad); return; }
            if (ad == null && text.Length > 0) ad = MetaAds.Take(s.Id, ch, chat);
            if (ad != null && text.Length == 0) { MetaAds.Remember(s.Id, ch, chat, ad); ad = null; }   // a picture first: the ad waits for the words
            if (ad != null) text = text + "\n\n" + MetaAds.Note(ad);

            // «⏸️ إيقاف مؤقت» (Pause.cs): kept for «محادثاتي», no answer of any kind
            if (s.Status != "active") { if (text.Length > 0) Save(c, s.Id, ch, chat, true, text, m.Mid); return; }

            // Messenger: kept for «زبايني» and the «📘 ماسنجر» audience (his own message opens the 24 hours), and «وقف» after an offer
            if (ch == MetaApp.Fb)
            {
                Offers.FbSeen(c, s.Id, chat);
                if (text.Length > 0 && Offers.FbStop(c, s, link, chat, text)) return;
            }

            // «ابعت عرض»: the answer to «تحب يوصلك جديدنا وعروضنا على الواتساب؟» (their number, or «لأ، شكرًا»)
            if ((text.Length > 0 || !string.IsNullOrEmpty(m.QuickReply)) && Offers.AskAnswer(c, s, link, chat, m.QuickReply, text, m.Mid)) return;

            bool image = !string.IsNullOrEmpty(m.ImageUrl) && WaImages.SafeUrl(m.ImageUrl);

            // a voice note (Voice.cs): kept at once («محادثاتي» plays it), heard in the background, then answered like any message
            if (text.Length == 0 && !image && !string.IsNullOrEmpty(m.AudioUrl) && WaImages.SafeUrl(m.AudioUrl))
            {
                long? vrow = Save(c, s.Id, ch, chat, true, Voice.Placeholder, m.Mid, Voice.Prefix + m.AudioUrl);
                if (vrow == null || !link.Enabled) return;   // a duplicate delivery / the bot is off here (kept for the owner)
                if (Voice.Ready() && Web.Allow("meta-voice:" + s.Id + ":" + ch + ":" + chat, 20, TimeSpan.FromHours(1)))
                {
                    long vid = vrow.Value; int vs = s.Id; string vurl = m.AudioUrl; var vl = link;
                    HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                    {
                        try
                        {
                            var heard = await Voice.HearRow(vs, ch, chat, vid, vurl);
                            if (heard == Voice.Outcome.Words) { await Reply(vs, ch, chat, vid, ct); return; }
                            if (BotStop.On(vs)) return;
                            if (!Web.Allow("meta-media:" + vs + ":" + ch + ":" + chat, 1, TimeSpan.FromHours(1))) return;
                            MetaCreds k; using (var c2 = Db.Open()) k = MetaApp.ForLink(c2, vl);
                            if (k != null) await Send(vl, chat, Voice.Sorry(heard), k.Secret);
                        }
                        catch (Exception ex) { Log.Error(ex); }
                    });
                    return;
                }
                // no Whisper on our server right now: the old «اكتبلي سؤالك» below
            }

            if (text.Length == 0 && !image)
            {
                if (!m.HasMedia) return;   // reactions, reads...
                if (BotStop.On(s)) { Save(c, s.Id, ch, chat, true, WaImages.Label(m.MediaType, null), m.Mid); return; }   // nobody asks them to write it: the owner sees that something came
                if (!link.Enabled || !Web.Allow("meta-media:" + s.Id + ":" + ch + ":" + chat, 1, TimeSpan.FromHours(1))) return;
                string say = WaImages.MediaReply(m.MediaType == "audio" ? "audio" : m.MediaType == "video" ? "video" : m.MediaType == "file" ? "document" : "", null);
                int storeId = s.Id; var l = link;
                HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try
                    {
                        MetaCreds k; using (var c2 = Db.Open()) k = MetaApp.ForLink(c2, l);
                        if (k != null) await Send(l, chat, say, k.Secret);
                    }
                    catch (Exception ex) { Log.Error(ex); }
                });
                return;
            }

            long? row = Save(c, s.Id, ch, chat, true, text.Length > 0 ? text : WaImages.Placeholder, m.Mid, image ? m.ImageUrl : null);
            if (row == null || !link.Enabled) return;   // a duplicate delivery / the bot is off here (the message stays as context)
            long rowId = row.Value; int sid = s.Id; var adNow = ad; var lk = link;
            HostingEnvironment.QueueBackgroundWorkItem(async ct => { if (adNow != null) await MetaAds.Fill(sid, lk, rowId, adNow); await Reply(sid, ch, chat, rowId, ct); });
        }

        // null = already have it (same message id, or the same text from the same customer in the last minute)
        public static long? Save(SqlConnection c, int storeId, string ch, string chat, bool fromCustomer, string body, string msgId, string media = null)
        {
            const string sql = @"
IF @fc = 1 AND @md IS NULL AND EXISTS (SELECT 1 FROM dbo.MetaMessages WHERE StoreId=@s AND Channel=@ch AND ChatId=@c AND FromCustomer=1 AND Body=@b AND CreatedAt > DATEADD(SECOND,-60,SYSUTCDATETIME()))
  SELECT CAST(NULL AS BIGINT);
ELSE
  INSERT INTO dbo.MetaMessages(StoreId, Channel, ChatId, FromCustomer, Body, MsgId, Media) OUTPUT INSERTED.Id VALUES(@s, @ch, @c, @fc, @b, @m, @md);";
            try
            {
                using (var cmd = Db.Cmd(c, sql, "@s", storeId, "@ch", ch, "@c", MetaApp.Cut(chat, 64), "@fc", fromCustomer, "@b", MetaApp.Cut(body, 4000),
                    "@m", (object)MetaApp.Cut(msgId, 150) ?? DBNull.Value, "@md", (object)MetaApp.Cut(media, 800) ?? DBNull.Value))
                {
                    var v = cmd.ExecuteScalar();
                    if (v == null || v == DBNull.Value) return null;
                    Inbox.Touch(c, storeId, ch, chat, fromCustomer, body, msgId);   // SellyChat's list of chats
                    return Convert.ToInt64(v);
                }
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return null; }
        }

        // what we sent ourselves: the assistant's replies, and the answers written in SellyChat (MsgId owner:in-<staff>-<random>)
        static bool IsOurs(SqlConnection c, int storeId, string ch, string chat, string text)
        {
            using (var cmd = Db.Cmd(c, @"SELECT COUNT(*) FROM dbo.MetaMessages WHERE StoreId=@s AND Channel=@ch AND ChatId=@c AND FromCustomer=0 AND (MsgId IS NULL OR MsgId LIKE 'owner:in-%')
                AND CreatedAt > DATEADD(MINUTE,-30,SYSUTCDATETIME()) AND CHARINDEX(@t, Body) > 0", "@s", storeId, "@ch", ch, "@c", chat, "@t", text))
                return (int)cmd.ExecuteScalar() > 0;
        }

        internal class Row { public long Id; public bool Customer, Owner; public string Body, Media; public DateTime At; }

        // The last day of one chat, newest first (Telegram.cs reads its chats the same way)
        internal static List<Row> Recent(SqlConnection c, int storeId, string ch, string chat)
        {
            var rows = new List<Row>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP 40 Id, FromCustomer, Body, MsgId, Media, CreatedAt FROM dbo.MetaMessages
                WHERE StoreId=@s AND Channel=@ch AND ChatId=@c AND CreatedAt > DATEADD(HOUR,-24,SYSUTCDATETIME()) AND (MsgId IS NULL OR MsgId NOT LIKE 'auto:%') ORDER BY Id DESC", "@s", storeId, "@ch", ch, "@c", chat))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(new Row { Id = (long)r["Id"], Customer = (bool)r["FromCustomer"], Body = (string)r["Body"], Media = r["Media"] as string,
                    Owner = (r["MsgId"] as string ?? "").StartsWith("owner:"), At = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc) });
            return rows;
        }

        internal static async Task Reply(int storeId, string ch, string chat, long rowId, CancellationToken ct)
        {
            string turn = "meta:" + storeId + ":" + ch + ":" + chat;
            Turns.Mark(turn, rowId); ChatPhotos.Start(rowId);
            try
            {
                await Task.Delay(Debounce, ct);
                // the database in short steps, never while waiting on the network (see WhatsAppBot.Reply)
                List<Row> rows; StoreInfo s; MetaLink link; string secret; List<ChatHandler.ExtraTool> extra; string nd = null;
                using (var c = Db.Open())
                {
                    rows = new List<Row>();
                    using (var cmd = Db.Cmd(c, @"SELECT TOP 40 Id, FromCustomer, Body, MsgId, Media, CreatedAt FROM dbo.MetaMessages
                        WHERE StoreId=@s AND Channel=@ch AND ChatId=@c AND CreatedAt > DATEADD(HOUR,-24,SYSUTCDATETIME()) AND (MsgId IS NULL OR MsgId NOT LIKE 'auto:%') ORDER BY Id DESC", "@s", storeId, "@ch", ch, "@c", chat))
                    using (var r = cmd.ExecuteReader())
                        while (r.Read()) rows.Add(new Row { Id = (long)r["Id"], Customer = (bool)r["FromCustomer"], Body = (string)r["Body"], Media = r["Media"] as string,
                            Owner = (r["MsgId"] as string ?? "").StartsWith("owner:"), At = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc) });
                    if (rows.Count == 0 || rows[0].Id != rowId) return;                                           // a newer message answers everything
                    if (Inbox.PausedUntil(c, storeId, ch, chat) != null) { QuietTime.Wait(c, storeId, ch, chat, rowId); return; }
                    QuietTime.Over(c, storeId, ch, chat);   // the owner is talking to them («خلّي المساعد يرد دلوقتي» ends it early)
                    if (Inbox.Quiet(c, storeId, ch, chat)) return;   // «وقّف المساعد هنا» in SellyChat

                    s = Db.StoreById(c, storeId);
                    link = MetaApp.Link(c, storeId, ch);
                    if (s == null || s.Status != "active" || link == null || !link.Enabled || link.Token == null) return;
                    string where = MetaApp.Label(ch);
                    var k = MetaApp.ForLink(c, link);
                    if (k == null) { MetaApp.SetStatus(c, s.Id, ch, "⚠️ تطبيق Meta اللي الربط اتعمل بيه اتغيّر، فالمساعد مش بيرد على " + where + ". اربط تاني من «مسنجر وإنستجرام»."); return; }
                    secret = k.Secret;
                    if (!PlanGate.Allows(c, s, MetaApp.Feature(ch))) { MetaApp.SetStatus(c, s.Id, ch, "⚠️ باقتك مش فيها المساعد على " + where + "، فهو مش بيرد هناك لحد ما ترقّي من «باقتي»."); return; }
                    if (Billing.Expired(s)) { MetaApp.SetStatus(c, s.Id, ch, "⚠️ الباقة خلصت، فالمساعد مش بيرد على " + where + " لحد ما تجدّدها."); return; }
                    if (Billing.LimitReached(c, s)) { MetaApp.SetStatus(c, s.Id, ch, Billing.OverStatus(s, where)); return; }
                    if (!Web.Allow("meta-chat:" + s.Id + ":" + ch + ":" + chat, 30, TimeSpan.FromHours(1))) return;   // one customer can't burn the quota
                    PlanGate.Apply(c, s);
                    try { Shopify.RefreshIfOld(s); } catch (Exception ex) { Log.Error(ex); }
                    try { EasyOrders.RefreshIfOld(s); WooCommerce.RefreshIfOld(s); Zid.RefreshIfOld(s); Salla.RefreshIfOld(s); } catch (Exception ex) { Log.Error(ex); }
                    extra = new List<ChatHandler.ExtraTool>();
                    if (Handoff.On(c, s)) extra.Add(Handoff.Tool(s, ch, chat));   // the customer's number isn't known here: the assistant asks for it
                    if (s.Slug != SiteBot.Slug && !ShopBooking.IsClinicStore(s.Id) && !ShopTemplates.IsBuyStore(s.Id)) extra.Add(OrderDelay.Tool(s, ch, chat));   // «الأوردر اتأخر ليه؟»: the store is told at once (the number is asked for)
                    if (Serials.On(c, s)) extra.Add(Serials.Tool(s, ch, chat));   // «🔢 السيريالات والضمان»: only for a store that keeps serials
                    // nothing to answer from yet (NoData.cs): one polite line instead of the assistant, once a day per chat, and the owner told
                    if (NoData.Empty(c, s))
                    {
                        nd = NoData.Text(s);
                        if (rows.Any(x => !x.Customer && x.Body == nd && x.At > DateTime.UtcNow.AddHours(-20))) { return; }
                        NoData.Tell(c, s, ch, chat, where, rows[0].Body);
                    }
                }

                if (nd != null)
                {
                    long? said; using (var c = Db.Open()) said = Save(c, s.Id, ch, chat, false, nd, null);
                    string bad = null;
                    try { await Send(link, chat, nd, secret); }
                    catch (MetaException ex) { bad = "⚠️ " + ex.Message; }
                    if (bad != null) using (var c = Db.Open()) { if (said.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.MetaMessages WHERE Id=@id", "@id", said.Value)) cmd.ExecuteNonQuery(); MetaApp.SetStatus(c, s.Id, ch, bad); }
                    return;
                }
                var shot = rows.TakeWhile(x => x.Customer).Where(x => x.Media != null && !Voice.Is(x.Media)).ToList();
                var imgs = await WaImages.Turn(shot.Select(x => new KeyValuePair<long, string>(x.Id, x.Media)), u => WaImages.Load(u, null));

                ChatHandler.LoopResult res; bool fixedText;
                try
                {
                    ChatHandler.Prepared prep = null;
                    // Sellybot's own Page and account: «تفاصيل» as the first word gets what we do and the links (Details.cs)
                    var ready = s.Slug == SiteBot.Slug && Details.First(rows.Select(x => new KeyValuePair<bool, string>(x.Customer, x.Body))) ? Details.Overview() : null;
                    fixedText = ready != null;
                    if (ready == null) using (var c = Db.Open())
                        prep = ChatHandler.Prepare(c, s, History(rows, imgs, s.Id + ":" + ch + ":" + chat), ch + ":" + chat, ChannelNote(ch, s) + ChatHandler.CareNote(s, extra) + WaImages.NoteFor(imgs.Count, shot.Count) + (rows.Any(x => x.Customer && Voice.Heard(x.Body)) ? Voice.Note : ""), extra);
                    res = ready ?? await ChatHandler.Run(prep);
                }
                catch (Exception ex)
                {
                    Log.Error(ex);
                    using (var c = Db.Open()) MetaApp.SetStatus(c, s.Id, ch, "⚠️ حصلت مشكلة وإحنا بنجهّز رد على آخر رسالة. لو اتكررت كلّم الدعم.");
                    return;
                }

                string answer = BotWord.ForStore(s, Plain(res.Text ?? ""));   // Sellybot's own Page: «المساعد (البوت)» (BotWord.cs)
                // the customer wrote again while this was being written: that message's run answers all of it (Turns.cs)
                if (Turns.Stale(turn, rowId))
                {
                    ChatPhotos.Drop(ch + ":" + chat);
                    using (var c = Db.Open()) { Db.AddUsage(c, s.Id, 0, res.In, res.CacheRead, res.CacheWrite, res.Out); }
                    return;
                }
                Turns.Said(turn, rowId);
                // the very same reply was already sent in this chat lately (Turns.Repeat, 2026-12-26): not again (see WhatsAppBot.Reply)
                if (!fixedText && !string.IsNullOrWhiteSpace(res.Text) && !ChatPhotos.Has(ch + ":" + chat)
                    && Turns.Repeat(answer, rows.Where(x => !x.Customer && !x.Owner && x.At > DateTime.UtcNow.AddHours(-Turns.RepeatHours)).Select(x => x.Body)))
                {
                    using (var c = Db.Open()) { Db.AddUsage(c, s.Id, 0, res.In, res.CacheRead, res.CacheWrite, res.Out); WaTrace.Add(c, s.Id, 0, ch + ":" + chat, null, answer, "repeat", Turns.RepeatWhy); }
                    return;
                }
                if (string.IsNullOrWhiteSpace(res.Text)) answer = await EmptyReply.Text(s, ch, chat, 0, rows[0].Body, res.Why);   // no words, twice
                long? mine;
                using (var c = Db.Open())
                {
                    Db.AddUsage(c, s.Id, 1, res.In, res.CacheRead, res.CacheWrite, res.Out);
                    mine = Save(c, s.Id, ch, chat, false, answer, null);   // saved before sending: the echo may come back before Send returns
                }
                string failed = null;
                try { await Send(link, chat, answer, secret); }
                catch (MetaException ex) { failed = "⚠️ " + ex.Message; }
                // the product pictures this reply picked (ChatPhotos.cs), after its words, by their link
                var pics = ChatPhotos.Take(ch + ":" + chat);
                if (failed == null && pics != null)
                    foreach (var u in pics)
                        try { await SendPicture(link, chat, u, secret); ChatPhotos.Shown(ch + ":" + chat, u); ChatPhotos.KeepMeta(s.Id, ch, chat, u); }
                        catch (Exception ex) { Log.Error(ex); }
                using (var c = Db.Open())
                {
                    if (failed != null && mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.MetaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                    MetaApp.SetStatus(c, s.Id, ch, failed);
                    if (new Random().Next(200) == 0) using (var cmd = Db.Cmd(c, "DELETE TOP (5000) FROM dbo.MetaMessages WHERE CreatedAt < DATEADD(DAY,-60,SYSUTCDATETIME())")) cmd.ExecuteNonQuery();
                }
                if (failed == null) SellyAds.Answered(s.Id, ch);   // FirstBotReply
                // «ابعت عرض»: once per customer, ask for their WhatsApp number for the store's offers (when the owner switched it on)
                if (failed == null) try { await Offers.MaybeAsk(s, link, chat, secret, rows.Count(x => x.Customer), answer); } catch (Exception ex) { Log.Error(ex); }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Log.Error(ex); }
            finally { Turns.Done(turn, rowId); }
        }

        // Messenger: /<page>/messages with the Page token; Instagram: /<ig account>/messages with the business's token, or through its
        // Page (/<page>/messages with the Page token, the customer's Instagram-scoped id as the recipient)
        public static async Task Send(MetaLink link, string chat, string text, string secret)
        {
            foreach (var part in Split(text, link.Channel))
            {
                object body = link.Channel == MetaApp.Fb
                    ? (object)new { recipient = new { id = chat }, messaging_type = "RESPONSE", message = new { text = part } }
                    : new { recipient = new { id = chat }, message = new { text = part } };
                await MetaApp.Call(HttpMethod.Post, Uri.EscapeDataString(MetaApp.PageOf(link) ?? link.AccountId) + "/messages", link.Token, secret, body);
            }
        }

        public static async Task SendPicture(MetaLink link, string chat, string url, string secret)
        {
            var msg = new { attachment = new { type = "image", payload = new { url = url, is_reusable = true } } };
            object body = link.Channel == MetaApp.Fb ? (object)new { recipient = new { id = chat }, messaging_type = "RESPONSE", message = msg } : new { recipient = new { id = chat }, message = msg };
            await MetaApp.Call(HttpMethod.Post, Uri.EscapeDataString(MetaApp.PageOf(link) ?? link.AccountId) + "/messages", link.Token, secret, body);
        }

        // Messenger takes up to 2000 characters a message; Instagram up to 1000 bytes (UTF-8: an Arabic letter is 2)
        public static List<string> Split(string text, string ch)
        {
            Func<string, bool> fits = ch == MetaApp.Fb ? (Func<string, bool>)(t => t.Length <= 1900) : (t => Encoding.UTF8.GetByteCount(t) <= 950);
            var parts = new List<string>();
            var cur = new StringBuilder();
            foreach (var para in text.Replace("\r", "").Split('\n'))
            {
                var line = para;
                while (!fits(line))
                {
                    int cut = line.Length;
                    while (cut > 1 && !fits(line.Substring(0, cut))) cut = (int)(cut * 0.9);
                    int sp = line.LastIndexOf(' ', Math.Max(0, cut - 1));
                    if (sp > cut / 2) cut = sp;
                    if (cur.Length > 0) { parts.Add(cur.ToString().Trim()); cur.Clear(); }
                    parts.Add(line.Substring(0, cut).Trim());
                    line = line.Substring(cut);
                }
                string next = cur.Length == 0 ? line : cur + "\n" + line;
                if (fits(next)) { cur.Clear(); cur.Append(next); }
                else { parts.Add(cur.ToString().Trim()); cur.Clear(); cur.Append(line); }
            }
            if (cur.ToString().Trim().Length > 0) parts.Add(cur.ToString().Trim());
            return parts.Where(p => p.Length > 0).ToList();
        }

        // Messenger and Instagram show text as is: no Markdown
        public static string Plain(string md)
        {
            var t = (md ?? "").Replace("\r", "");
            t = Regex.Replace(t, @"\[([^\]\n]+)\]\((https?://[^)\s]+)\)", m => m.Groups[1].Value.Trim() == m.Groups[2].Value ? m.Groups[2].Value : m.Groups[1].Value + ": " + m.Groups[2].Value);
            t = Regex.Replace(t, @"\*\*(.+?)\*\*|__(.+?)__", m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
            t = Regex.Replace(t, @"(?<![\w*])\*(?=\S)([^*\n]+?)(?<=\S)\*(?![\w*])", "$1");   // *emphasis* (a lone * in "5 * 2" stays)
            t = Regex.Replace(t, @"(?m)^#{1,6}\s*", "");
            t = Regex.Replace(t, @"(?m)^(\s*)[-*]\s+", "$1• ");
            t = Regex.Replace(t, @"`([^`\n]+)`", "$1");
            t = Regex.Replace(t, @"\n{3,}", "\n\n");
            return t.Trim();
        }

        class Turn { public bool Customer; public string Text; public long FirstId; public List<ImageBlockParam> Images = new List<ImageBlockParam>(); }

        internal static List<MessageParam> History(List<Row> newestFirst, Dictionary<long, ImageBlockParam> imgs, string key = null)
        {
            var turns = new List<Turn>();
            foreach (var r in Enumerable.Reverse(newestFirst))
            {
                Turn t;
                var rb = !r.Customer && r.Owner ? ChatHandler.OwnerSaid(r.Body) : r.Body;   // the owner by hand: marked (ChatHandler.OwnerMark)
                if (turns.Count > 0 && turns[turns.Count - 1].Customer == r.Customer) { t = turns[turns.Count - 1]; t.Text += "\n" + rb; }
                else turns.Add(t = new Turn { Customer = r.Customer, FirstId = r.Id, Text = rb });
                ImageBlockParam img;
                if (r.Customer && imgs.TryGetValue(r.Id, out img)) t.Images.Add(img);
            }
            // a window that stays still for a few turns, so the history is read from the prompt cache (HistoryWindow.cs)
            int from = HistoryWindow.Start(key, turns.Select(x => x.FirstId).ToList(), turns.Select(x => x.Customer).ToList());
            if (from > 0) turns = turns.Skip(from).ToList();
            while (turns.Count > 0 && !turns[0].Customer) turns.RemoveAt(0);
            var list = new List<MessageParam>();
            foreach (var t in turns)
            {
                var body = t.Text.Length > 4000 ? t.Text.Substring(t.Text.Length - 4000) : t.Text;
                if (!t.Customer) list.Add(new AssistantMessageParam { Content = body });
                else if (t.Images.Count == 0) list.Add(new UserMessageParam { Content = body });
                else
                {
                    var blocks = new List<ContentBlockParam>();
                    WaImages.Add(blocks, t.Images);
                    blocks.Add(new TextBlockParam { Text = body });
                    list.Add(new UserMessageParam { Content = blocks });
                }
            }
            return list;
        }

        static string ChannelNote(string ch, StoreInfo s)
        {
            var sb = new StringBuilder("المحادثة دي على ").Append(ch == MetaApp.Fb ? "ماسنجر (صفحة المتجر على فيسبوك)" : "إنستجرام (رسايل حساب المتجر)").Append("، مش على الموقع:\n")
                .Append("- خلي ردودك قصيرة زي رسايل الشات العادية.\n")
                .Append("- اكتب كلام عادي من غير أي تنسيق: من غير نجوم ولا # ولا جداول. للقوائم استخدم • أو أرقام.\n")
                .Append("- اكتب اللينكات كاملة (https://...) مش [نص](لينك).\n")
                .Append("- مش معاك رقم الزبون. لو احتجته (تتبع أوردر، أو صاحب المتجر يكلّمه) اطلبه منه.\n")
                .Append(ChatHandler.OwnerNote);
            // Sellybot's own Page: its instructions talk about forms inside the site chat (sign up, plans, tickets) and the visitor's
            // own account, and neither exists here. Links instead.
            if (s != null && s.Slug == SiteBot.Slug)
                sb.Append("\n- مافيش هنا فورمز جوه الشات، ومش بتشوف حساب حد. بدل الفورم ابعت اللينك:\n")
                  .Append("  • حساب جديد وتجربة مجانية: https://sellybot.online/dashboard.html?signup=1\n")
                  .Append("  • الأسعار والباقات: https://sellybot.online/pricing.html (والاشتراك من «باقتي» في لوحة التحكم بعد تسجيل الدخول)\n")
                  .Append("  • مشكلة في حسابه أو دفع أو أي حاجة محتاجة متابعة: واتساب الدعم https://wa.me/201041775955");
            return sb.ToString();
        }
    }

    // api/meta-webhook.ashx — Meta posts every Messenger / Instagram message here (GET = the verification handshake).
    // No ?s = Sellybot's app; ?s=<StoreId> = that store's own app (its own verify token and secret, its own links only).
    public class MetaWebhookHandler : IHttpHandler
    {
        static DateTime lastBadSig = DateTime.MinValue;
        public bool IsReusable { get { return true; } }

        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { res.StatusCode = 503; return; }
            if (!Web.Allow("meta-hook:" + Web.Ip(req), 1200, TimeSpan.FromMinutes(1))) { res.StatusCode = 429; return; }
            try
            {
                string sq = req.QueryString["s"];
                int own = 0;
                if (sq != null && (!int.TryParse(sq, out own) || own <= 0)) { res.StatusCode = 404; return; }
                using (var c = Db.Open())
                {
                    if (req.HttpMethod == "GET")
                    {
                        string want = own > 0 ? MetaApp.OwnVerifyToken(c, own, false) : MetaApp.VerifyToken(c, false), got = req.QueryString["hub.verify_token"] ?? "";
                        if (req.QueryString["hub.mode"] == "subscribe" && !string.IsNullOrEmpty(want) && Secrets.Same(Encoding.UTF8.GetBytes(want), Encoding.UTF8.GetBytes(got)))
                        {
                            res.ContentType = "text/plain";
                            res.Write(req.QueryString["hub.challenge"] ?? "");
                            return;
                        }
                        res.StatusCode = 403; return;
                    }
                    if (req.HttpMethod != "POST") { res.StatusCode = 405; return; }

                    byte[] raw;
                    using (var ms = new MemoryStream()) { req.InputStream.CopyTo(ms); raw = ms.ToArray(); }
                    if (raw.Length > 1024 * 1024) { res.StatusCode = 413; return; }
                    var app = own > 0 ? MetaApp.Own(c, own) : MetaApp.Shared(c);
                    if (app == null || !MetaApp.SignatureOk(app.Secret, raw, req.Headers["X-Hub-Signature-256"]))
                    {
                        if (DateTime.UtcNow - lastBadSig > TimeSpan.FromMinutes(10)) { lastBadSig = DateTime.UtcNow; Log.Error(new Exception("Meta webhook: bad or missing signature")); }
                        res.StatusCode = 401; return;
                    }
                    JsonElement root;
                    try { using (var doc = JsonDocument.Parse(raw)) root = doc.RootElement.Clone(); }
                    catch { res.StatusCode = 400; return; }

                    string obj = WaJson.S(root, "object") ?? "";
                    string ch = obj == "page" ? MetaApp.Fb : obj == "instagram" ? MetaApp.Ig : null;
                    JsonElement entries;
                    if (ch != null && root.TryGetProperty("entry", out entries) && entries.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var entry in entries.EnumerateArray().Take(50))
                        {
                            var link = MetaApp.LinkFor(c, ch, WaJson.S(entry, "id") ?? "");
                            if (link == null) continue;                 // an account no store has linked (any more)
                            if (own > 0 && link.StoreId != own) continue;   // a store's app speaks for that store's accounts only
                            var linkApp = MetaApp.ForLink(c, link);
                            if (linkApp == null || linkApp.AppId != app.AppId) continue;   // linked through another app than the one that signed this
                            var s = Db.StoreById(c, link.StoreId);
                            if (s == null) continue;
                            JsonElement changes;
                            if (ch == MetaApp.Fb && entry.TryGetProperty("changes", out changes) && changes.ValueKind == JsonValueKind.Array)
                                foreach (var change in changes.EnumerateArray().Take(50))
                                    try { MetaComments.Handle(c, s, link, change); } catch (Exception ex) { Log.Error(ex); }
                            JsonElement events;
                            if (!entry.TryGetProperty("messaging", out events) || events.ValueKind != JsonValueKind.Array) continue;
                            foreach (var ev in events.EnumerateArray().Take(50))
                                try { MetaBot.Handle(c, s, link, MetaBot.Parse(ev), app.AppId); } catch (Exception ex) { Log.Error(ex); }
                        }
                    }
                    Web.Json(res, 200, new { ok = true });
                }
            }
            catch (Exception ex) { Log.Error(ex); res.StatusCode = 500; }
        }
    }

    // api/meta-connect.ashx — ?start=fb|ig sends the signed-in owner to Meta's login; Meta sends them back here with a code
    public class MetaConnectHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        // back to the owner's «مسنجر وإنستجرام» tab, or to admin.html when the super admin linked Sellybot's own Page
        static void Back(HttpResponse res, bool admin, string key, string message = null)
        {
            res.Redirect((admin ? "../admin.html" : "../dashboard.html") + "?meta=" + Uri.EscapeDataString(key)
                + (message != null ? "&metaMsg=" + Uri.EscapeDataString(MetaApp.Cut(message, 500)) : "") + (admin ? "#meta" : "#social"), false);
        }

        // ?start=fb|ig — from the owner's dashboard; ?start=fb|ig&site=1 — the super admin links Sellybot's own store (SiteBot.cs),
        // which nobody signs in to; ?start=fb|ig&for=<StoreId> — the super admin links a store's Page for «ضيفنا على صفحتك»
        // (MetaEasy). Meta comes back here with ?code&state, and the signed state says which store and who started it.
        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { res.StatusCode = 503; return; }
            bool admin = false;
            try
            {
                string start = (req.QueryString["start"] ?? "").ToLowerInvariant();
                int stateStore = 0, forStore = 0; string ch = null;
                if (start.Length > 0) admin = req.QueryString["site"] == "1" || (int.TryParse(req.QueryString["for"], out forStore) && forStore > 0);
                else if (!MetaApp.ReadState(req.QueryString["state"], out stateStore, out ch, out admin)) { Back(res, false, "error", "الرابط ده قديم أو مش سليم. ابدأ الربط تاني من «مسنجر وإنستجرام»."); return; }

                StoreInfo s; MetaCreds k;
                using (var c = Db.Open())
                {
                    if (admin)
                    {
                        if (!MetaAdminHandler.SignedIn(ctx, c))
                        {
                            // the admin cookie is SameSite=Strict, so it stays behind when Facebook sends the browser back: go once more from our own page
                            if (start.Length == 0 && req.QueryString["again"] != "1") { Again(req, res); return; }
                            res.Redirect("../admin.html", false); return;
                        }
                        // the admin always links through Sellybot's app: Sellybot's own store, or a store that asked (MetaEasy)
                        s = start.Length == 0 ? Db.StoreById(c, stateStore) : forStore > 0 ? Db.StoreById(c, forStore) : Db.StoreBySlug(c, SiteBot.Slug);
                        if (s == null) { Back(res, true, "error", forStore > 0 || stateStore > 0 ? "المتجر ده مش موجود." : "متجر Sellybot لسه مااتعملش. افتح الموقع مرة وجرّب تاني."); return; }
                        k = MetaApp.Shared(c);
                    }
                    else
                    {
                        s = Me.Require(ctx, c);
                        if (s == null) { res.Redirect("../dashboard.html", false); return; }
                        k = MetaApp.For(c, s);
                    }

                    if (start.Length > 0)
                    {
                        if (!MetaApp.Valid(start)) { Back(res, admin, "error", "طلب مش مفهوم."); return; }
                        if (admin ? !MetaApp.Ready(k, start) : !MetaApp.OpenFor(c, s, start))
                        {
                            string missing = MetaApp.Missing(c, s, start);
                            Back(res, admin, "error", admin ? "كمّل إعدادات تطبيق Meta الأول (App ID و Secret و Configuration ID)."
                                : missing == "app" ? "حط أرقام «تطبيق Meta بتاعك» الأول، وبعدها اربط."
                                : missing == "config" ? "حط Configuration ID بتاع الإنستجرام في «تطبيق Meta بتاعك» الأول، وبعدها اربط."
                                : "الربط بـ" + MetaApp.Label(start) + " لسه مش متاح. هيتفتح قريب.");
                            return;
                        }
                        if (!PlanGate.Allows(c, s, MetaApp.Feature(start))) { Back(res, admin, "locked"); return; }
                        if (!Web.Allow("meta-start:" + s.Id, 20, TimeSpan.FromHours(1))) { Back(res, admin, "error", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
                        res.Redirect(MetaApp.DialogUrl(k, req, start, MetaApp.State(s.Id, start, admin)), false);
                        return;
                    }
                }
                if (k == null) { Back(res, admin, "error", "حط أرقام «تطبيق Meta بتاعك» الأول، وبعدها اربط."); return; }
                string appId = k.AppId, secret = k.Secret;
                // the admin linking a store that asked (not Sellybot's own): its own result keys, and its pick list kept apart
                bool forStoreFlow = admin && s.Slug != SiteBot.Slug;
                string pre = forStoreFlow ? "s" : "", connectKey = forStoreFlow ? MetaEasy.AdminKey(ch) : ch;

                if (stateStore != s.Id) { Back(res, admin, "error", "انت داخل بحساب متجر غير اللي بدأ الربط. ادخل بالمتجر الصح وابدأ تاني."); return; }
                if (!string.IsNullOrEmpty(req.QueryString["error"])) { Back(res, admin, "cancel"); return; }
                string code = (req.QueryString["code"] ?? "").Trim();
                if (code.EndsWith("#_")) code = code.Substring(0, code.Length - 2);
                if (code.Length == 0) { Back(res, admin, "cancel"); return; }

                try
                {
                    var tok = await MetaApp.Call(HttpMethod.Get, "oauth/access_token?client_id=" + Uri.EscapeDataString(appId) + "&client_secret=" + Uri.EscapeDataString(secret)
                        + "&redirect_uri=" + Uri.EscapeDataString(MetaApp.RedirectUri(req)) + "&code=" + Uri.EscapeDataString(code), null, null);
                    string token = WaJson.S(tok, "access_token");
                    if (string.IsNullOrEmpty(token)) { Back(res, admin, "error", "فيسبوك مارجّعش صلاحية. جرّب تاني."); return; }
                    bool byPage = ch == MetaApp.Ig && MetaApp.IgByPage(k);
                    var choices = ch == MetaApp.Fb ? await Pages(token, appId, secret) : byPage ? await IgOfPages(await Pages(token, appId, secret), secret) : await IgAccounts(token, appId, secret);
                    if (choices.Count == 0)
                    {
                        Back(res, admin, "error", ch == MetaApp.Fb
                            ? "مالقيناش صفحة فيسبوك انت أدمن عليها. لو عندك صفحة، ابدأ تاني واختارها لما فيسبوك يسألك."
                            : byPage ? "مالقيناش حساب إنستجرام مربوط بالصفحات اللي اخترتها. الإنستجرام لازم يكون حساب Professional (Business أو Creator) ومربوط بصفحة الفيسبوك (إعدادات الصفحة ← الحسابات المرتبطة ← إنستجرام)، واختار الصفحة دي لما فيسبوك يسألك."
                            : "مالقيناش حساب إنستجرام. لازم يكون حساب Professional (Business أو Creator)، واختاره لما فيسبوك يسألك.");
                        return;
                    }
                    if (choices.Count == 1)
                    {
                        var one = choices[0];
                        var err = await MetaApp.Save(s.Id, ch, one.Id, one.Name, one.Token, one.Business, k, one.Tasks);
                        if (err != null) { Back(res, admin, "error", err); return; }
                        if (ch == MetaApp.Fb) await AlsoInstagram(s, one, k, forStoreFlow);
                        if (forStoreFlow) using (var c = Db.Open()) MetaEasy.Settle(c, s.Id);
                        Back(res, admin, pre + "ok_" + ch);
                        return;
                    }
                    // several Pages / accounts: the owner (or the admin) picks one (the tokens wait here, encrypted, for 30 minutes)
                    using (var c = Db.Open())
                    using (var cmd = Db.Cmd(c, @"DELETE FROM dbo.MetaConnects WHERE StoreId=@s AND Channel=@ch;
                        INSERT INTO dbo.MetaConnects(StoreId, Channel, Choices, ExpiresAt) VALUES(@s, @ch, @j, DATEADD(MINUTE,30,SYSUTCDATETIME()));",
                        "@s", s.Id, "@ch", connectKey, "@j", Secrets.Protect(JsonSerializer.Serialize(choices.Take(100).Select(x => new { id = x.Id, name = x.Name, token = x.Token, business = x.Business, tasks = x.Tasks })))))
                        cmd.ExecuteNonQuery();
                    Back(res, admin, pre + "pick_" + ch);
                }
                catch (MetaException ex) { Back(res, admin, "error", ex.Message); }
            }
            catch (Exception ex) { Log.Error(ex); Back(res, admin, "error", "حصلت مشكلة وإحنا بنربط. جرّب تاني."); }
        }

        // A page of ours that opens the same callback again: a navigation that starts on our own site carries the strict admin cookie
        static void Again(HttpRequest req, HttpResponse res)
        {
            string a = req.Url.AbsolutePath + req.Url.Query + (req.Url.Query.Length > 0 ? "&" : "?") + "again=1";
            LinkPage.Write(res, 200, "meta", LinkPage.Wait, "لحظة…", "<meta http-equiv=\"refresh\" content=\"0;url=" + LinkPage.E(a) + "\"><p>لو الصفحة ماتحركتش دوس «كمّل».</p>" + LinkPage.Button("كمّل", a, true));
        }

        public class Choice { public string Id, Name, Token, Business, Tasks; }

        // The Pages this person manages, each with its own token (from a long-lived user token, so the Page token doesn't expire)
        static async Task<List<Choice>> Pages(string userToken, string appId, string secret)
        {
            string token = userToken;
            try
            {
                var ll = await MetaApp.Call(HttpMethod.Get, "oauth/access_token?grant_type=fb_exchange_token&client_id=" + Uri.EscapeDataString(appId)
                    + "&client_secret=" + Uri.EscapeDataString(secret) + "&fb_exchange_token=" + Uri.EscapeDataString(userToken), null, null);
                token = WaJson.S(ll, "access_token") ?? userToken;
            }
            catch (MetaException) { }   // a system-user token (Login for Business) doesn't exchange: it's long-lived already
            var list = new List<Choice>();
            JsonElement data;
            var r = await MetaApp.Call(HttpMethod.Get, "me/accounts?fields=id,name,access_token,tasks&limit=100", token, secret);
            if (r.TryGetProperty("data", out data) && data.ValueKind == JsonValueKind.Array)
                foreach (var p in data.EnumerateArray())
                {
                    string id = WaJson.S(p, "id"), name = WaJson.S(p, "name"), pt = WaJson.S(p, "access_token"), tasks = null;
                    JsonElement ta;
                    if (p.TryGetProperty("tasks", out ta) && ta.ValueKind == JsonValueKind.Array)
                        tasks = string.Join(",", ta.EnumerateArray().Where(t => t.ValueKind == JsonValueKind.String).Select(t => t.GetString()));
                    if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(pt)) list.Add(new Choice { Id = id, Name = name ?? id, Token = pt, Tasks = tasks });
                }
            return list;
        }

        // Instagram through the Page: each chosen Page's connected Instagram professional account, answered with that Page's token.
        // A Page token without the instagram_* permissions (the configuration doesn't have them yet) can't read the field: say so.
        internal static async Task<List<Choice>> IgOfPages(List<Choice> pages, string secret)
        {
            var list = new List<Choice>(); string why = null;
            foreach (var p in pages.Take(50))
                try
                {
                    var r = await MetaApp.Call(HttpMethod.Get, Uri.EscapeDataString(p.Id) + "?fields=instagram_business_account{id,username}", p.Token, secret);
                    JsonElement ig;
                    if (!r.TryGetProperty("instagram_business_account", out ig) || ig.ValueKind != JsonValueKind.Object) continue;
                    string id = WaJson.S(ig, "id"), user = WaJson.S(ig, "username");
                    if (!string.IsNullOrEmpty(id) && id.All(char.IsDigit))
                        list.Add(new Choice { Id = id, Name = string.IsNullOrEmpty(user) ? id : "@" + user, Token = p.Token, Business = MetaApp.ViaPage + p.Id, Tasks = p.Tasks });
                }
                catch (MetaException ex) { why = ex.Message; }
            if (list.Count == 0 && why != null)
                throw new MetaException("فيسبوك ماادّاناش حساب الإنستجرام المربوط بالصفحة (" + MetaApp.Cut(why, 160) + ")."
                    + " اتأكد إن Configuration المسنجر في تطبيق Meta فيه instagram_basic و instagram_manage_messages، واربط تاني.");
            return list;
        }

        // Linking a Page through Sellybot's app links its Instagram too, when it has one, the store hasn't one linked, and its plan
        // has Instagram. Quiet: Messenger is linked either way.
        // forAsk: the admin links the Page for a «ضيفنا على صفحتك» ask: its Instagram only when the owner asked for Instagram too
        // (the user, 2026-12-05: a store that asked for Messenger only got «حساب الإنستجرام بتاعك اتربط» from Sellybot's number)
        internal static async Task AlsoInstagram(StoreInfo s, Choice page, MetaCreds k, bool forAsk = false)
        {
            try
            {
                if (!MetaApp.IgByPage(k)) return;
                using (var c = Db.Open())
                {
                    if (MetaApp.Link(c, s.Id, MetaApp.Ig) != null || !PlanGate.Allows(c, s, MetaApp.IgFeature)) return;
                    if (forAsk && string.IsNullOrEmpty(MetaEasy.Get(c, s.Id)?.IgUser)) return;
                }
                var ig = await IgOfPages(new List<Choice> { page }, k.Secret);
                if (ig.Count == 1) await MetaApp.Save(s.Id, MetaApp.Ig, ig[0].Id, ig[0].Name, ig[0].Token, ig[0].Business, k, ig[0].Tasks);
            }
            catch (MetaException) { }
            catch (Exception ex) { Log.Error(ex); }
        }

        // Unified Login: the business's system-user token reaches the Instagram accounts the owner picked in Facebook's dialog.
        // Those accounts are the target_ids of the token's instagram_* grants (debug_token), which needs no extra permission.
        // me/assigned_instagram_accounts is only the fallback: on the real app it answered "(#100) Requires instagram_basic
        // permission to manage the object" (it wants business_management on the configuration).
        static async Task<List<Choice>> IgAccounts(string token, string appId, string secret)
        {
            string business = null;
            try { business = WaJson.S(await MetaApp.Call(HttpMethod.Get, "me?fields=client_business_id", token, secret), "client_business_id"); }
            catch (MetaException) { }
            var ids = new List<string>(); var scopes = new List<string>();
            try
            {
                JsonElement d, arr, t;
                var dbg = await MetaApp.Call(HttpMethod.Get, "debug_token?input_token=" + Uri.EscapeDataString(token), appId + "|" + secret, null);
                if (dbg.TryGetProperty("data", out d) && d.ValueKind == JsonValueKind.Object)
                {
                    if (d.TryGetProperty("scopes", out arr) && arr.ValueKind == JsonValueKind.Array)
                        foreach (var x in arr.EnumerateArray()) if (x.ValueKind == JsonValueKind.String) scopes.Add(x.GetString());
                    if (d.TryGetProperty("granular_scopes", out arr) && arr.ValueKind == JsonValueKind.Array)
                        foreach (var g in arr.EnumerateArray())
                        {
                            string scope = WaJson.S(g, "scope");
                            if ((scope == "instagram_basic" || scope == "instagram_manage_messages") && g.TryGetProperty("target_ids", out t) && t.ValueKind == JsonValueKind.Array)
                                foreach (var x in t.EnumerateArray())
                                {
                                    string id = x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText();
                                    if (!string.IsNullOrEmpty(id) && id.All(char.IsDigit) && !ids.Contains(id)) ids.Add(id);
                                }
                        }
                }
            }
            catch (MetaException) { }

            var list = new List<Choice>();
            foreach (var id in ids.Take(50))
            {
                string user = null;
                try { user = WaJson.S(await MetaApp.Call(HttpMethod.Get, id + "?fields=id,username", token, secret), "username"); }
                catch (MetaException) { }
                list.Add(new Choice { Id = id, Name = string.IsNullOrEmpty(user) ? id : "@" + user, Token = token, Business = business });
            }
            if (list.Count > 0) return list;

            string why = null;
            try
            {
                JsonElement data;
                var r = await MetaApp.Call(HttpMethod.Get, "me/assigned_instagram_accounts?fields=id,username&limit=100", token, secret);
                if (r.TryGetProperty("data", out data) && data.ValueKind == JsonValueKind.Array)
                    foreach (var a in data.EnumerateArray())
                    {
                        string id = WaJson.S(a, "id"), user = WaJson.S(a, "username");
                        if (!string.IsNullOrEmpty(id)) list.Add(new Choice { Id = id, Name = string.IsNullOrEmpty(user) ? id : "@" + user, Token = token, Business = business });
                    }
            }
            catch (MetaException ex) { why = ex.Message; }
            if (list.Count > 0) return list;
            // nothing: say what Facebook did give us, so the fix (the configuration's permissions, or picking the account) is clear
            if (!scopes.Any(x => x.StartsWith("instagram_")) && scopes.Any(x => x.StartsWith("pages_")))
                throw new MetaException("فيسبوك ادّانا صلاحيات المسنجر (" + string.Join("، ", scopes) + ") مش صلاحيات الإنستجرام."
                    + " يعني الـ Configuration ID اللي في خانة الإنستجرام في «إعدادات تطبيق Meta» هو بتاع المسنجر، أو الـ Configuration نفسه مافيهوش instagram_basic و instagram_manage_messages."
                    + " حط في خانة الإنستجرام رقم الـ Configuration اللي فيه صلاحيات الإنستجرام (Facebook Login for Business ← Configurations) وجرّب تاني.");
            throw new MetaException("فيسبوك مابعتش حساب إنستجرام. لازم تختار حساب الإنستجرام في شاشة فيسبوك، والحساب يكون Professional."
                + " الصلاحيات اللي وصلت: " + (scopes.Count > 0 ? string.Join("، ", scopes) : "مش معروفة") + "."
                + (scopes.Contains("instagram_basic") && scopes.Contains("instagram_manage_messages") ? "" : " ناقص instagram_basic و instagram_manage_messages في الـ Configuration بتاع الإنستجرام.")
                + (why != null ? " (" + MetaApp.Cut(why, 160) + ")" : ""));
        }
    }

    // api/meta.ashx — the owner's «مسنجر وإنستجرام» tab: GET = state; POST ?action=app (their own Meta app's numbers)
    // | pick | enable | unlink | resubscribe
    public class MetaHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                StoreInfo s;
                using (var c = Db.Open())
                {
                    s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (!MetaApp.Visible(c, s)) { Web.Error(res, 404, "not_found"); return; }   // the tab is hidden from this owner
                    if (req.HttpMethod == "GET") { Web.Json(res, 200, State(c, s, req)); return; }
                }
                if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                if (!Web.Allow("meta:" + s.Id, 60, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
                string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
                var body = Web.Body(req, 2000);
                if (!(action == "app" ? await SaveApp(res, s, body) : action == "easy" ? SaveEasy(res, s, body) : action == "easy-cancel" ? CancelEasy(s)
                    : await Act(res, s, action, body))) return;
                using (var c = Db.Open()) Web.Json(res, 200, State(c, Db.StoreById(c, s.Id), req));
            }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة. جرّب تاني."); }
        }

        // The owner's own Meta app: App ID, secret, the two Configuration IDs. Each one can come on its own, as the steps on
        // developers.facebook.com get to it: the App ID right after Create App, the secret from Basic, each Configuration ID
        // once it's made. A new secret is checked with Meta together with the App ID; until then the App ID is only a claim
        // (it doesn't keep another store from the same app: UX_MetaApps_Checked). false = an error was written.
        static async Task<bool> SaveApp(HttpResponse res, StoreInfo s, Dictionary<string, object> b)
        {
            string appId = (Web.Str(b, "appId", 40) ?? "").Trim(), secret = (Web.Str(b, "secret", 200) ?? "").Trim();
            string fbConfig = (Web.Str(b, "fbConfig", 40) ?? "").Trim(), igConfig = (Web.Str(b, "igConfig", 40) ?? "").Trim();
            if (appId.Length == 0) { Web.Error(res, 400, "no_app", "حط الـ App ID الأول (الخطوة 1). هتلاقيه فوق في صفحة تطبيقك على developers.facebook.com أول ما يتعمل."); return false; }
            var bad = MetaApp.CheckNumbers(appId, secret, fbConfig, igConfig);
            if (bad != null) { Web.Error(res, 400, bad[0], bad[1]); return false; }
            string useSecret;
            using (var c = Db.Open())
            {
                if (appId == MetaApp.AppId(c)) { Web.Error(res, 400, "sellybot_app", "ده رقم تطبيق Sellybot نفسه. اعمل تطبيق لمتجرك على developers.facebook.com وحط رقمه هو."); return false; }
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.MetaApps WHERE AppId=@a AND StoreId<>@s AND Secret IS NOT NULL", "@a", appId, "@s", s.Id))
                    if ((int)cmd.ExecuteScalar() > 0) { Web.Error(res, 400, "taken_app", "التطبيق ده متسجّل في متجر تاني على Sellybot. كل متجر ليه تطبيق لوحده."); return false; }
                string oldApp = null, oldSecret = null;
                using (var cmd = Db.Cmd(c, "SELECT AppId, Secret FROM dbo.MetaApps WHERE StoreId=@s", "@s", s.Id))
                using (var r = cmd.ExecuteReader())
                    if (r.Read()) { oldApp = r["AppId"] as string; var box = r["Secret"] as string; oldSecret = string.IsNullOrEmpty(box) ? null : Secrets.Unprotect(box); }
                // the links made with the old app hold its tokens: they'd stop answering under another app
                if (!string.IsNullOrEmpty(oldApp) && oldApp != appId)
                    using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.MetaLinks WHERE StoreId=@s AND AppId=@a", "@s", s.Id, "@a", oldApp))
                        if ((int)cmd.ExecuteScalar() > 0) { Web.Error(res, 400, "linked", "المسنجر أو الإنستجرام مربوطين بالتطبيق القديم. دوس «إلغاء الربط» عليهم الأول، وبعدين غيّر التطبيق واربط تاني."); return false; }
                // the saved secret stays as long as the App ID does (it was checked with that one); another App ID drops it
                useSecret = secret.Length > 0 ? secret : oldApp == appId ? oldSecret : null;
            }
            // the App ID and secret go together: an app token (id|secret) can read the app itself
            if (secret.Length > 0)
                try { await MetaApp.Call(HttpMethod.Get, Uri.EscapeDataString(appId) + "?fields=id,name", appId + "|" + secret, null); }
                catch (MetaException ex) { Web.Error(res, 400, "meta", "فيسبوك ماقبلش الـ App ID والـ Secret مع بعض: " + ex.Message); return false; }
            using (var c = Db.Open())
            {
                MetaApp.OwnVerifyToken(c, s.Id, true);
                try
                {
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaApps SET AppId=@a, Secret=@k, FbConfig=@f, IgConfig=@i, UpdatedAt=SYSUTCDATETIME() WHERE StoreId=@s",
                        "@a", appId, "@k", useSecret == null ? (object)DBNull.Value : Secrets.Protect(useSecret), "@f", fbConfig, "@i", igConfig, "@s", s.Id)) cmd.ExecuteNonQuery();
                }
                catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { Web.Error(res, 400, "taken_app", "التطبيق ده متسجّل في متجر تاني على Sellybot. كل متجر ليه تطبيق لوحده."); return false; }
            }
            return true;
        }

        // «ضيفنا على صفحتك» (MetaEasy): the owner added Sellybot's account to their Page and asks us to link it. Their Page link, and
        // their Instagram username when they want the direct too. Sending again (after a «problem» note) puts it back in the queue.
        static bool SaveEasy(HttpResponse res, StoreInfo s, Dictionary<string, object> b)
        {
            string page = MetaEasy.FacebookUrl(Web.Str(b, "pageUrl", 400)), ig = MetaEasy.IgUser(Web.Str(b, "igUser", 120));
            if (page == null) { Web.Error(res, 400, "bad_page", "حط لينك صفحتك على فيسبوك، زي https://www.facebook.com/اسم-صفحتك. افتح صفحتك وانسخ اللينك من فوق."); return false; }
            if (ig == null) { Web.Error(res, 400, "bad_ig", "يوزر الإنستجرام حروف إنجليزي وأرقام و . و _ بس، زي my.store. ولو مش عايز الإنستجرام سيبه فاضي."); return false; }
            using (var c = Db.Open())
            {
                // the same Page for two of the merchant's stores: one Page answers for one store (ShopBrands.Channels)
                var sibling = ShopBrands.PageAskedBy(c, s, page);
                if (sibling != null) { Web.Error(res, 409, "page_in_group", "اللينك ده بعتّه لمتجرك «" + sibling + "». كل صفحة بترد لمتجر واحد بس ببياناته: حط هنا لينك صفحة النشاط ده. ولو النشاطين على نفس الصفحة، اربطها بمتجر واحد بس."); return false; }
                if (!MetaEasy.Open(c)) { Web.Error(res, 400, "closed", "الطريقة دي مش متاحة دلوقتي. كلّمنا من «الدعم الفني» ونربطها لك."); return false; }
                if (!PlanGate.Allows(c, s, MetaApp.FbFeature)) { PlanGate.Deny(res, c, s, MetaApp.FbFeature); return false; }
                try
                {
                    using (var cmd = Db.Cmd(c, @"IF EXISTS (SELECT 1 FROM dbo.MetaRequests WHERE StoreId=@s)
                          UPDATE dbo.MetaRequests SET PageUrl=@p, IgUser=@i, Note=NULL, UpdatedAt=SYSUTCDATETIME(),
                            CreatedAt = CASE WHEN Status='done' THEN SYSUTCDATETIME() ELSE CreatedAt END, Status='pending' WHERE StoreId=@s
                        ELSE INSERT INTO dbo.MetaRequests(StoreId, PageUrl, IgUser) VALUES(@s, @p, @i);",
                        "@s", s.Id, "@p", page, "@i", ig.Length == 0 ? (object)DBNull.Value : ig)) cmd.ExecuteNonQuery();
                }
                catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // the same ask twice at once: the other one made it
            }
            return true;
        }

        static bool CancelEasy(StoreInfo s)
        {
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.MetaRequests WHERE StoreId=@s", "@s", s.Id)) cmd.ExecuteNonQuery();
            return true;
        }

        // pick | enable | unlink | resubscribe for one channel of a store: the owner's tab, and admin.html for Sellybot's own store.
        // false = an error was already written.
        // what «comments-check» / «comments-fix» found, for the caller to add to its answer (set on the request: HttpContext.Items)
        internal static List<MetaComments.Step> LastCheck
        {
            get { return HttpContext.Current == null ? null : HttpContext.Current.Items["metaCheck"] as List<MetaComments.Step>; }
            set { if (HttpContext.Current != null) HttpContext.Current.Items["metaCheck"] = value; }
        }

        // admin: the admin acting for this store (meta-admin.ashx), who may switch comments on for a merchant's Page
        internal static async Task<bool> Act(HttpResponse res, StoreInfo s, string action, Dictionary<string, object> b, bool admin = false)
        {
            string ch = (Web.Str(b, "channel", 4) ?? "").ToLowerInvariant();
            if (!MetaApp.Valid(ch)) { Web.Error(res, 400, "bad_request"); return false; }

            if (action == "pick")
            {
                string id = Web.Str(b, "id", 40) ?? "";
                MetaConnectHandler.Choice pick = null; MetaCreds k;
                using (var c = Db.Open())
                {
                    if (!PlanGate.Allows(c, s, MetaApp.Feature(ch))) { PlanGate.Deny(res, c, s, MetaApp.Feature(ch)); return false; }
                    k = MetaApp.For(c, s);
                    using (var cmd = Db.Cmd(c, "SELECT Choices FROM dbo.MetaConnects WHERE StoreId=@s AND Channel=@ch AND ExpiresAt > SYSUTCDATETIME()", "@s", s.Id, "@ch", ch))
                    {
                        var box = cmd.ExecuteScalar() as string;
                        var json = box == null ? null : Secrets.Unprotect(box);
                        if (json != null)
                            pick = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(json)
                                .Where(x => x.ContainsKey("id") && x["id"] == id)
                                .Select(x => new MetaConnectHandler.Choice { Id = x["id"], Name = x.ContainsKey("name") ? x["name"] : null, Token = x.ContainsKey("token") ? x["token"] : null, Business = x.ContainsKey("business") ? x["business"] : null, Tasks = x.ContainsKey("tasks") ? x["tasks"] : null })
                                .FirstOrDefault();
                    }
                }
                if (pick == null || string.IsNullOrEmpty(pick.Token) || k == null) { Web.Error(res, 400, "expired", "الاختيار ده انتهى. ابدأ الربط تاني."); return false; }
                var err = await MetaApp.Save(s.Id, ch, pick.Id, pick.Name, pick.Token, pick.Business, k, pick.Tasks);
                if (err != null) { Web.Error(res, 400, "taken", err); return false; }
                if (ch == MetaApp.Fb) await MetaConnectHandler.AlsoInstagram(s, pick, k);
            }
            else if (action == "enable")
            {
                object en; bool on = b.TryGetValue("enabled", out en) && en is bool && (bool)en;
                using (var c = Db.Open())
                {
                    if (on && !PlanGate.Allows(c, s, MetaApp.Feature(ch))) { PlanGate.Deny(res, c, s, MetaApp.Feature(ch)); return false; }
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaLinks SET Enabled=@e, Status=NULL WHERE StoreId=@s AND Channel=@ch", "@e", on, "@s", s.Id, "@ch", ch)) cmd.ExecuteNonQuery();
                }
            }
            else if (action == "comments" || action == "comments-check" || action == "comments-fix")
            {
                // Facebook Page comments (MetaComments.cs): {channel: "fb", mode: 0|1|2} / the checklist / subscribe what's missing
                if (ch != MetaApp.Fb || !(admin || MetaComments.Open(s))) { Web.Error(res, 400, "bad_request"); return false; }
                string hookUrl = HttpContext.Current != null ? MetaApp.HookUrl(HttpContext.Current.Request) : null, verify;
                MetaLink link; MetaCreds k;
                using (var c = Db.Open()) { link = MetaApp.Link(c, s.Id, ch); k = MetaApp.ForLink(c, link); verify = MetaApp.VerifyToken(c, true); }
                if (link == null || link.Token == null) { Web.Error(res, 400, "not_linked", "اربط الصفحة الأول."); return false; }
                if (k == null) { Web.Error(res, 400, "relink", "تطبيق Meta اللي الربط اتعمل بيه اتغيّر. اربط تاني."); return false; }
                if (action == "comments-check") { LastCheck = await MetaComments.Check(link, k); return true; }
                if (action == "comments-fix")
                {
                    var err = await MetaComments.Fix(link, k, hookUrl, verify);
                    if (err != null) { Web.Error(res, 400, "meta", err); return false; }
                    using (var c = Db.Open()) using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaLinks SET Subscribed=1, Status=NULL WHERE StoreId=@s AND Channel=@ch", "@s", s.Id, "@ch", ch)) cmd.ExecuteNonQuery();
                    LastCheck = await MetaComments.Check(link, k);
                    return true;
                }
                int mode; object mv;
                if (!b.TryGetValue("mode", out mv) || mv == null || !int.TryParse(Convert.ToString(mv, System.Globalization.CultureInfo.InvariantCulture), out mode) || mode < 0 || mode > 2)
                { Web.Error(res, 400, "bad_request"); return false; }
                // the Page sends its feed only while comments are on (every like and share of a busy Page would come too)
                var why = await MetaApp.Subscribe(ch, link.AccountId, link.Token, k.Secret, mode > 0);
                using (var c = Db.Open())
                using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaLinks SET Comments=@m, Subscribed=@sub, Status=@st WHERE StoreId=@s AND Channel=@ch",
                    "@m", mode, "@sub", why == null, "@st", why == null ? (object)DBNull.Value : MetaApp.Cut("⚠️ " + why, 400), "@s", s.Id, "@ch", ch))
                    cmd.ExecuteNonQuery();
                if (why != null) { Web.Error(res, 400, "meta", why); return false; }
            }
            else if (action == "unlink")
            {
                MetaLink link; MetaCreds k;
                using (var c = Db.Open()) { link = MetaApp.Link(c, s.Id, ch); k = MetaApp.ForLink(c, link); }
                if (link != null && link.Token != null && MetaApp.PageOf(link) == null)   // through its Page: the Page's subscription stays (Messenger)
                    try { await MetaApp.Call(HttpMethod.Delete, Uri.EscapeDataString(link.AccountId) + "/subscribed_apps", link.Token, k != null ? k.Secret : null); }
                    catch (MetaException) { }   // the owner may have removed the app on Facebook already
                using (var c = Db.Open())
                // the token and every message we kept from this account go (privacy.html#meta-delete)
                using (var cmd = Db.Cmd(c, @"DELETE FROM dbo.MetaLinks WHERE StoreId=@s AND Channel=@ch; DELETE FROM dbo.MetaConnects WHERE StoreId=@s AND Channel=@ch;
                    DELETE FROM dbo.MetaMessages WHERE StoreId=@s AND Channel IN (@ch, @cc); DELETE FROM dbo.MetaContacts WHERE StoreId=@s AND Channel=@ch;", "@s", s.Id, "@ch", ch, "@cc", ch == MetaApp.Fb ? MetaComments.Ch : ch))
                    cmd.ExecuteNonQuery();
                Crm.Forget(s.Id);   // «زبايني» without its Messenger customers at once
            }
            else if (action == "pull")
            {
                // «🔄 اسحبهم تاني»: the Page's chats again, from the start
                if (ch != MetaApp.Fb) { Web.Error(res, 400, "bad_request"); return false; }
                using (var c = Db.Open()) if (MetaApp.Link(c, s.Id, ch) == null) { Web.Error(res, 400, "not_linked", "اربط صفحتك الأول."); return false; }
                if (!Web.Allow("meta-pull:" + s.Id, 6, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "سحبت كتير في الساعة دي، استنى شوية."); return false; }
                MetaPull.Queue(s.Id);
            }
            else if (action == "resubscribe")
            {
                MetaLink link; MetaCreds k;
                using (var c = Db.Open()) { link = MetaApp.Link(c, s.Id, ch); k = MetaApp.ForLink(c, link); }
                if (link == null || link.Token == null) { Web.Error(res, 400, "not_linked", "مفيش ربط. اربط الأول."); return false; }
                if (k == null) { Web.Error(res, 400, "relink", "تطبيق Meta اللي الربط اتعمل بيه اتغيّر. اربط تاني."); return false; }
                var why = await MetaApp.Subscribe(ch, link.AccountId, link.Token, k.Secret, link.Comments > 0, MetaApp.PageOf(link), s.Id);
                if (why == MetaApp.NoPermission && (link.Status ?? "").Contains("«نشاط المجتمع»")) why = MetaApp.NeedsModerate;
                using (var c = Db.Open())
                using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaLinks SET Subscribed=@sub, Status=@st WHERE StoreId=@s AND Channel=@ch",
                    "@sub", why == null, "@st", why == null ? (object)DBNull.Value : MetaApp.Cut("⚠️ " + why, 400), "@s", s.Id, "@ch", ch))
                    cmd.ExecuteNonQuery();
                if (why != null) { Web.Error(res, 400, "meta", why); return false; }
            }
            else { Web.Error(res, 400, "bad_request"); return false; }
            return true;
        }

        // req = the owner's tab, which also gets their own Meta app (the links to copy into it, the numbers saved, never the
        // secret); none = admin.html's card for Sellybot's own store, which runs on Sellybot's app
        internal static Dictionary<string, object> State(SqlConnection c, StoreInfo s, HttpRequest req = null)
        {
            var d = new Dictionary<string, object>();
            if (req != null)
            {
                string appId = null, fbConfig = null, igConfig = null; bool hasSecret = false;
                using (var cmd = Db.Cmd(c, "SELECT AppId, Secret, FbConfig, IgConfig FROM dbo.MetaApps WHERE StoreId=@s", "@s", s.Id))
                using (var r = cmd.ExecuteReader())
                    if (r.Read()) { appId = r["AppId"] as string; hasSecret = !string.IsNullOrEmpty(r["Secret"] as string); fbConfig = r["FbConfig"] as string; igConfig = r["IgConfig"] as string; }
                d["app"] = new Dictionary<string, object> {
                    { "own", MetaApp.Own(c, s.Id) != null }, { "appId", appId ?? "" }, { "hasSecret", hasSecret }, { "fbConfig", fbConfig ?? "" }, { "igConfig", igConfig ?? "" },
                    { "hookUrl", MetaApp.HookUrl(req, s.Id) }, { "verifyToken", MetaApp.OwnVerifyToken(c, s.Id, true) }, { "redirectUri", MetaApp.RedirectUri(req) },
                    // App settings ← Basic asks for these two before the app can be published
                    { "privacyUrl", WaAccount.Origin(req) + "/privacy.html" }, { "deleteUrl", WaAccount.Origin(req) + "/privacy.html#meta-delete" },
                    // a platform store / tester can link through Sellybot's app without one of its own
                    { "shared", MetaApp.SharedOk(c, s) && MetaApp.Ready(MetaApp.Shared(c), MetaApp.Fb) } };
                // «ضيفنا على صفحتك»: the account to add to their Page, and their ask so far
                var ask = MetaEasy.Get(c, s.Id);
                if (MetaEasy.Open(c) || ask != null)
                    d["easy"] = new Dictionary<string, object> { { "open", MetaEasy.Open(c) }, { "agentName", MetaEasy.AgentName(c) }, { "agentUrl", MetaEasy.AgentUrl(c) }, { "request", MetaEasy.Json(ask) } };
            }
            d["stores"] = ShopBrands.Channels(c, s);   // the merchant's stores and the Page / account each one answers on (empty for one store)
            foreach (var ch in new[] { MetaApp.Fb, MetaApp.Ig })
            {
                var l = MetaApp.Link(c, s.Id, ch);
                var one = new Dictionary<string, object> { { "ready", MetaApp.OpenFor(c, s, ch) }, { "need", MetaApp.Missing(c, s, ch) }, { "allowed", PlanGate.Allows(c, s, MetaApp.Feature(ch)) } };
                if (l != null)
                    one["link"] = new Dictionary<string, object> {
                        { "id", l.AccountId }, { "name", l.Name ?? "" }, { "enabled", l.Enabled }, { "subscribed", l.Subscribed }, { "status", l.Status ?? "" },
                        { "lastAt", l.LastAt.HasValue ? l.LastAt.Value.ToString("o") : null }, { "chatUrl", MetaApp.ChatUrl(l) }, { "tokenOk", l.Token != null } };
                if (l != null && ch == MetaApp.Fb) ((Dictionary<string, object>)one["link"])["pull"] = MetaPull.State(c, s.Id);   // the Page's customers pulled so far
                if (l != null && ch == MetaApp.Fb && MetaComments.Open(s))
                    ((Dictionary<string, object>)one["link"])["comments"] = new Dictionary<string, object>(MetaComments.Counts(c, s.Id)) { { "mode", l.Comments } };
                using (var cmd = Db.Cmd(c, "SELECT Choices FROM dbo.MetaConnects WHERE StoreId=@s AND Channel=@ch AND ExpiresAt > SYSUTCDATETIME()", "@s", s.Id, "@ch", ch))
                {
                    var box = cmd.ExecuteScalar() as string;
                    var json = box == null ? null : Secrets.Unprotect(box);
                    if (json != null)
                        one["choices"] = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(json)
                            .Select(x => new Dictionary<string, object> { { "id", x.ContainsKey("id") ? x["id"] : "" }, { "name", x.ContainsKey("name") ? x["name"] : "" } }).ToList();
                }
                using (var cmd = Db.Cmd(c, @"SELECT COUNT(DISTINCT ChatId) FROM dbo.MetaMessages WHERE StoreId=@s AND Channel=@ch AND FromCustomer=1
                    AND CreatedAt > DATEADD(DAY,-7,SYSUTCDATETIME())", "@s", s.Id, "@ch", ch))
                    one["chats7d"] = (int)cmd.ExecuteScalar();
                d[ch] = one;
            }
            return d;
        }
    }

    // api/meta-admin.ashx — the super admin's Meta app settings, every linked Page / Instagram account, and Sellybot's own
    // Page / account (the store SiteBot.cs runs, which nobody signs in to): POST ?action=site with {do: pick|enable|unlink|resubscribe}.
    // «ضيفنا على صفحتك» (MetaEasy): POST ?action=agent {name, url} = the account owners add; ?action=ask {store, do: pick|problem|done}
    public class MetaAdminHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        internal static bool SignedIn(HttpContext ctx, SqlConnection c)
        {
            return AdminAuth.Valid(ctx, c).HasValue;
        }

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    if (!SignedIn(ctx, c)) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (req.HttpMethod == "GET") { Web.Json(res, 200, State(c, req)); return; }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
                    var b = Web.Body(req, 4000);

                    if (action == "settings")
                    {
                        string appId = (Web.Str(b, "appId", 40) ?? "").Trim(), secret = (Web.Str(b, "secret", 200) ?? "").Trim();
                        string fbConfig = (Web.Str(b, "fbConfig", 40) ?? "").Trim(), igConfig = (Web.Str(b, "igConfig", 40) ?? "").Trim();
                        var bad = MetaApp.CheckNumbers(appId, secret, fbConfig, igConfig);
                        if (bad != null) { Web.Error(res, 400, bad[0], bad[1]); return; }
                        using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.MetaApps WHERE AppId=@a AND Secret IS NOT NULL", "@a", appId))
                            if ((int)cmd.ExecuteScalar() > 0) { Web.Error(res, 400, "taken_app", "التطبيق ده متسجّل كتطبيق متجر من المتاجر. تطبيق Sellybot لازم يبقى تطبيق لوحده."); return; }
                        string useSecret = secret.Length > 0 ? secret : MetaApp.Secret(c);
                        if (useSecret != null)
                        {
                            // the App ID and secret go together: an app token (id|secret) can read the app itself
                            try { await MetaApp.Call(HttpMethod.Get, Uri.EscapeDataString(appId) + "?fields=id,name", appId + "|" + useSecret, null); }
                            catch (MetaException ex) { Web.Error(res, 400, "meta", "فيسبوك ماقبلش الـ App ID والـ Secret مع بعض: " + ex.Message); return; }
                        }
                        Billing.Set(c, "MetaAppId", appId);
                        if (secret.Length > 0) Billing.Set(c, "MetaAppSecret", Secrets.Protect(secret));
                        Billing.Set(c, "MetaFbConfig", fbConfig);
                        Billing.Set(c, "MetaIgConfig", igConfig);
                        string testers = string.Join(",", (Web.Str(b, "testers", 1000) ?? "").Split(new[] { ',', ' ', '\n', '،' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(t => t.Trim().ToLowerInvariant()).Where(t => Web.SlugRx.IsMatch(t)).Distinct().Take(50));
                        Billing.Set(c, "MetaTesters", testers);
                        MetaApp.VerifyToken(c, true);
                        Web.Json(res, 200, State(c, req));
                        return;
                    }
                    if (action == "site")
                    {
                        var site = Db.StoreBySlug(c, SiteBot.Slug);
                        if (site == null) { Web.Error(res, 400, "no_site", "متجر Sellybot لسه مااتعملش."); return; }
                        if (!await MetaHandler.Act(res, site, (Web.Str(b, "do", 20) ?? "").ToLowerInvariant(), b)) return;
                        var st = State(c, req);
                        var check = MetaHandler.LastCheck;
                        if (check != null) st["check"] = check.Select(x => new Dictionary<string, object> { { "ok", x.Ok }, { "text", x.Text }, { "fix", x.Fix ?? "" } }).ToList();
                        Web.Json(res, 200, st);
                        return;
                    }
                    // «ضيفنا على صفحتك»: the Facebook account owners add to their Page (name to search for, and its link)
                    if (action == "agent")
                    {
                        string name = (Web.Str(b, "name", 120) ?? "").Trim(), rawUrl = (Web.Str(b, "url", 400) ?? "").Trim();
                        if (name.Length > 80) { Web.Error(res, 400, "bad_name", "الاسم طويل. اكتبه زي ما بيظهر على فيسبوك."); return; }
                        string url = rawUrl.Length == 0 ? "" : MetaEasy.FacebookUrl(rawUrl);
                        if (url == null) { Web.Error(res, 400, "bad_url", "ده مش لينك حساب على فيسبوك. افتح الحساب وانسخ اللينك من فوق."); return; }
                        Billing.Set(c, "MetaAgentName", name);
                        Billing.Set(c, "MetaAgentUrl", url);
                        Web.Json(res, 200, State(c, req));
                        return;
                    }
                    // «فك الربط» from «الصفحات والحسابات المربوطة» (the user, 2026-12-14): any store's Page or account, {store, channel}.
                    // The same as the owner's «إلغاء الربط»: Meta stops sending us its messages, its token and the messages we kept go.
                    if (action == "link-off")
                    {
                        int offId; object ov;
                        if (!b.TryGetValue("store", out ov) || ov == null || !int.TryParse(Convert.ToString(ov, System.Globalization.CultureInfo.InvariantCulture), out offId)) { Web.Error(res, 400, "bad_request"); return; }
                        var os = Db.StoreById(c, offId);
                        if (os == null) { Web.Error(res, 404, "not_found", "المتجر ده مش موجود."); return; }
                        if (!await MetaHandler.Act(res, os, "unlink", b, true)) return;
                        var oa = MetaEasy.Get(c, offId); if (oa != null && oa.Status == MetaEasy.Done) MetaEasy.Set(c, offId, MetaEasy.Done, null);
                        Web.Json(res, 200, State(c, req));
                        return;
                    }
                    // a store's ask: {store, do: pick (channel, id) | problem (note, the owner sees it) | done | unlink (channel) | resub (channel)}
                    if (action == "ask")
                    {
                        int storeId; object sv;
                        if (!b.TryGetValue("store", out sv) || sv == null || !int.TryParse(Convert.ToString(sv, System.Globalization.CultureInfo.InvariantCulture), out storeId)) { Web.Error(res, 400, "bad_request"); return; }
                        var s = Db.StoreById(c, storeId);
                        if (s == null || MetaEasy.Get(c, storeId) == null) { Web.Error(res, 404, "not_found", "الطلب ده مش موجود. يمكن التاجر لغاه."); return; }
                        string what = (Web.Str(b, "do", 20) ?? "").ToLowerInvariant(), waWhy = null;
                        if (what == "pick")
                        {
                            string ch = (Web.Str(b, "channel", 4) ?? "").ToLowerInvariant(), id = Web.Str(b, "id", 40) ?? "";
                            if (!MetaApp.Valid(ch)) { Web.Error(res, 400, "bad_request"); return; }
                            if (!PlanGate.Allows(c, s, MetaApp.Feature(ch))) { Web.Error(res, 400, "plan_locked", "باقة المتجر ده مافيهاش " + MetaApp.Label(ch) + "."); return; }
                            MetaConnectHandler.Choice pick = null;
                            using (var cmd = Db.Cmd(c, "SELECT Choices FROM dbo.MetaConnects WHERE StoreId=@s AND Channel=@ch AND ExpiresAt > SYSUTCDATETIME()", "@s", storeId, "@ch", MetaEasy.AdminKey(ch)))
                            {
                                var box = cmd.ExecuteScalar() as string;
                                var json = box == null ? null : Secrets.Unprotect(box);
                                if (json != null)
                                    pick = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(json)
                                        .Where(x => x.ContainsKey("id") && x["id"] == id)
                                        .Select(x => new MetaConnectHandler.Choice { Id = x["id"], Name = x.ContainsKey("name") ? x["name"] : null, Token = x.ContainsKey("token") ? x["token"] : null, Business = x.ContainsKey("business") ? x["business"] : null, Tasks = x.ContainsKey("tasks") ? x["tasks"] : null })
                                        .FirstOrDefault();
                            }
                            if (pick == null || string.IsNullOrEmpty(pick.Token)) { Web.Error(res, 400, "expired", "الاختيار ده انتهى (بيفضل نص ساعة). دوس «اربط» تاني."); return; }
                            var err = await MetaApp.Save(storeId, ch, pick.Id, pick.Name, pick.Token, pick.Business, MetaApp.Shared(c), pick.Tasks);
                            if (err != null) { Web.Error(res, 400, "taken", err); return; }
                            if (ch == MetaApp.Fb) await MetaConnectHandler.AlsoInstagram(s, pick, MetaApp.Shared(c), true);   // the Page brings its Instagram, when the owner asked for it
                            MetaEasy.Settle(c, storeId);
                        }
                        else if (what == "problem")
                        {
                            string note = (Web.Str(b, "note", 600) ?? "").Trim();
                            if (note.Length == 0) { Web.Error(res, 400, "no_note", "اكتب للتاجر إيه المشكلة وهو يعمل إيه."); return; }
                            MetaEasy.Set(c, storeId, MetaEasy.Problem, note);
                            waWhy = MetaEasy.TellProblem(c, s, note);
                        }
                        else if (what == "done") MetaEasy.Set(c, storeId, MetaEasy.Done, null);
                        else if (what == "resub") { if (!await MetaHandler.Act(res, s, "resubscribe", b)) return; }   // after the owner fixed the Page's access
                        // the comments on the owner's Page (the user, 2026-12-06): {channel: "fb", mode: 0|1|2} / the checklist / subscribe what's missing
                        else if (what == "comments" || what == "comments-check" || what == "comments-fix") { if (!await MetaHandler.Act(res, s, what, b, true)) return; }
                        else if (what == "unlink")
                        {
                            // the same as the owner's «إلغاء الربط»: Meta stops sending us the Page's messages, its token and the messages we kept go.
                            // A settled ask stays settled (the owner then sees the ask form again, dashboard.html), touched so it stays in the list a week.
                            if (!await MetaHandler.Act(res, s, "unlink", b)) return;
                            var a = MetaEasy.Get(c, storeId); if (a != null && a.Status == MetaEasy.Done) MetaEasy.Set(c, storeId, MetaEasy.Done, null);
                        }
                        else { Web.Error(res, 400, "bad_request"); return; }
                        var state = State(c, req);
                        if (what == "problem") state["waWhy"] = waWhy ?? "";
                        var askCheck = MetaHandler.LastCheck;
                        if (askCheck != null) { state["check"] = askCheck.Select(x => new Dictionary<string, object> { { "ok", x.Ok }, { "text", x.Text }, { "fix", x.Fix ?? "" } }).ToList(); state["checkStore"] = storeId; }
                        Web.Json(res, 200, state);
                        return;
                    }
                    Web.Error(res, 400, "bad_request");
                }
            }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة. جرّب تاني."); }
        }

        static Dictionary<string, object> State(SqlConnection c, HttpRequest req)
        {
            int page; if (!int.TryParse(req.QueryString["page"], out page)) page = 1;
            var asks = MetaEasy.ForAdmin(c, req.QueryString["f"], req.QueryString["q"], page);   // every call carries ?page=&f=&q= (the asks on screen)
            var site = Db.StoreBySlug(c, SiteBot.Slug);   // Sellybot's own Page / account, linked from here
            var links = new List<Dictionary<string, object>>();
            string sharedApp = MetaApp.AppId(c) ?? "";
            // «الصفحات والحسابات المربوطة»: 10 a page from the server (2026-12-13), its own page and search (?lpage=&lq=: page/f/q are the
            // asks'): the store's name / link, the Page's or account's name, or its id
            string lq = AdminPage.Q(req, "lq");
            string lFrom = " FROM dbo.MetaLinks l JOIN dbo.Stores s ON s.Id = l.StoreId WHERE (@q = '' OR s.Name LIKE @l OR s.Slug LIKE @l OR l.Name LIKE @l OR l.AccountId LIKE @l)";
            int lTotal, lAll, lPages, lPage;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*)" + lFrom, "@q", lq, "@l", AdminPage.Like(lq))) lTotal = (int)cmd.ExecuteScalar();
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.MetaLinks")) lAll = (int)cmd.ExecuteScalar();
            lPage = AdminPage.Fit(AdminPage.Num(req, "lpage"), lTotal, out lPages);
            using (var cmd = Db.Cmd(c, @"SELECT l.StoreId, l.Channel, l.AccountId, l.Name, l.Enabled, l.Subscribed, l.Status, l.LastAt, l.CreatedAt, l.AppId, s.Slug, s.Name AS StoreName" + lFrom +
                " ORDER BY l.CreatedAt DESC, l.StoreId DESC, l.Channel OFFSET @o ROWS FETCH NEXT @n ROWS ONLY", "@q", lq, "@l", AdminPage.Like(lq), "@o", (lPage - 1) * AdminPage.Per, "@n", AdminPage.Per))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var linkApp = r["AppId"] as string;
                    links.Add(new Dictionary<string, object> {
                        { "channel", r["Channel"] }, { "account", r["AccountId"] }, { "name", r["Name"] as string ?? "" }, { "enabled", r["Enabled"] }, { "subscribed", r["Subscribed"] },
                        { "status", r["Status"] as string ?? "" }, { "lastAt", r["LastAt"] is DateTime ? ((DateTime)r["LastAt"]).ToString("o") + "Z" : null },
                        { "storeId", r["StoreId"] }, { "store", r["StoreName"] }, { "slug", r["Slug"] }, { "ownApp", !string.IsNullOrEmpty(linkApp) && linkApp != sharedApp } });
                }
            var st = new Dictionary<string, object> {
                { "appId", MetaApp.AppId(c) ?? "" }, { "hasSecret", MetaApp.Secret(c) != null },
                { "fbConfig", MetaApp.Config(c, MetaApp.Fb) ?? "" }, { "igConfig", MetaApp.Config(c, MetaApp.Ig) ?? "" },
                { "verifyToken", MetaApp.VerifyToken(c, true) }, { "hookUrl", MetaApp.HookUrl(req) }, { "redirectUri", MetaApp.RedirectUri(req) },
                { "testers", MetaApp.Testers(c) },
                { "version", MetaApp.Version }, { "links", links }, { "site", site != null ? MetaHandler.State(c, site) : null },
                { "agentName", MetaEasy.AgentName(c) }, { "agentUrl", MetaEasy.AgentUrl(c) }, { "easyOpen", MetaEasy.Open(c) }, { "linksAll", lAll } };
            AdminPage.Put(st, "links", lPage, lPages, lTotal);
            foreach (var kv in asks) st[kv.Key] = kv.Value;
            return st;
        }
    }
}
