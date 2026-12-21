// Sellybot's OWN ads (the user, 2026-11-30): Meta rated the match quality of our CompleteRegistration 6.1 of 10, because it only got the
// IP, the browser and the cookies. A new account now also goes to Meta from our server (the Conversions API) with the owner's email and
// WhatsApp number and the account's id, all SHA-256 as Meta asks, and the visitor's own IP (VisitorIp). The page's pixel (pixel.js) sends
// the same event with the same event id ("sb-reg-<id>") and the same external_id, so Meta counts it once.
// StartTrial since «المجانية» (the user, 2026-12-01, FreeTrial.cs): the moment the owner picks it, sent at once (TrialNow) with that request's
// IP, browser and cookies; the page sends its copy right after (PageTrial, the same id). Accounts made before kept the old rule below until
// their 7 days pass (their TrialAt is their sign-up).
// No Subscribe on «المجانية» (the ads person, 2026-12-15): from 2 to 15 December every StartTrial went with a Subscribe at 0 EGP, so Meta learned
// to bring people who want it free. Subscribe now means one thing: paid, and the plan was switched on.
// StartTrial (the marketer, same day; value 0 since 2026-12-01): once per account, from the server only, the first time the owner really starts:
// adds their store's data, links a channel (WhatsApp, Messenger/Instagram, Telegram), sends «متجري» for review, or their assistant answers a
// customer on their own website (the chat widget: AdBotAt, stamped by ChatHandler through BotUsed). It happens later, in the dashboard or the
// app, so the sign-up's cookies (_fbp/_fbc), IP, browser and page are kept on the store (Stores.Ad*) and go with it. The job lane looks
// every 5 minutes (Jobs.cs) at accounts made on the website in the last 7 days (Meta takes events up to 7 days old).
// Subscribe (the marketer, 2026-12-01: the ad set optimises on paying merchants): once per account, for its FIRST paid plan (a Subscriptions
// row of Kind 'plan' with money paid; renewals, upgrades, extra messages and a plan the admin gives for free don't count), value = what was
// paid, event_time = when it was recorded. Same lane and same kept data as StartTrial; only payments of the last 7 days (Meta's limit).
// The marketer's Subscribe brief (2026-12-01): content_name = the plan's name, event_source_url = «باقتي» (dashboard.html#plan), Meta's answer
// (events_received) written on the admin card, and the browser's copy too, the same way as StartTrial's: the dashboard gets
// {sub: {eid "sb-sub-<id>", value, currency, name}} from auth.ashx?action=ads once the payment is recorded (keeps asking every 2 minutes while
// a plan request waits for the admin), sends it through pixel.js and says so (ads-sent&what=sub, Stores.AdSubPxAt).
// Every plan payment (the ads person, 2026-12-16: a customer who paid by transfer after signing up on the phone app got no Subscribe): once per
// PAYMENT now, not per account, and for every account however it was made (website, phone app, WhatsApp). A payment = a Subscriptions row of
// Kind 'plan' or 'upgrade' with money in it, so approving a request and recording a plan by hand both count; a gift (0 EGP), the trial, extra
// messages, the WhatsApp service and «متجري» don't. Sent or not is kept on the payment itself (Subscriptions.AdSubAt / AdSubPxAt), id
// "sb-sub-<store>-<payment>"; Stores.AdSubAt is the old mark per account and is no longer read. What the sign-up didn't leave is not sent.
// LinkChannel and FirstBotReply (the ads person, 2026-12-07: «التتبع بيحسب اللي اختار الباقة المجانية بس، فالإعلانات بتتعلم تجيب ناس بتسجل
// مش ناس بتستخدم البوت»): two custom events, once per account each, from the server (Activations, the same lane) and then from the page
// (PageAct, the same ids sb-link-<id> / sb-reply-<id>): the first channel linked (WhatsApp, Messenger, Instagram, Telegram), and the first
// time the assistant answered a real customer (WhatsApp, Messenger, Instagram, Telegram, or the chat on the owner's own website). The ads person
// makes a custom conversion from either one and optimises on it.
// When the sign-up left no _fbp/_fbc (the pixel hadn't loaded yet), the owner's next visit to the dashboard fills them in (Cookies).
// The ad's click without its cookie (Meta's script blocked or late): pixel.js writes _fbc itself from the address's fbclid, and the server
// takes it from the sign-up page's own address when there's no cookie at all (ClickId).
// The browser's copy of StartTrial (the marketer, 2026-12-01: Test Events must show it from Browser AND Server): dashboard.html asks
// auth.ashx?action=ads (PageTrial) on load and every 2 minutes; once the account has started it gets the server's event id (sb-trial-<id>),
// sends it through pixel.js and says so (ads-sent, Stores.AdTrialPxAt), so Meta counts the two copies once. Not from an admin's browser
// (store-login), not after 7 days, and not later than 47 hours after the server's copy (Meta pairs the two within 48 hours).
// Only the web sign-up (dashboard and the site chat), but for Subscribe: the phone app and the WhatsApp sign-up have no pixel and no ad click to match.
// Off until the admin pastes a Conversions API token for the pixel (admin.html «📣 قياس تسجيلات Sellybot»); kept encrypted (Secrets).
// A test code from Events Manager > Test Events (optional) sends everything to the test tab only, for trying it out.
// Never in the way of the sign-up: it goes in the background and every failure is only written down for the admin to see.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class SellyAds
    {
        public const string Pixel = "2169409460277527";   // the same id as pixel.js
        const string TokenKey = "SellyCapiToken", LastKey = "SellyCapiLast", Last4Key = "SellyCapiLast4", TestKey = "SellyCapiTest", TrialKey = "SellyCapiTrialLast", SubKey = "SellyCapiSubLast", ActKey = "SellyCapiActLast";
        static string MetaBase { get { return (Web.Setting("MetaGraphBase") ?? "https://graph.facebook.com").TrimEnd('/') + "/" + (Web.Setting("MetaCapiVersion") ?? "v27.0"); } }
        static readonly HttpClient Http = MakeHttp();
        static HttpClient MakeHttp() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var h = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(20) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Sellybot/1.0"); return h; }

        const string Schema = @"
IF COL_LENGTH('dbo.Stores', 'AdIp') IS NULL
  ALTER TABLE dbo.Stores ADD AdIp NVARCHAR(60) NULL, AdUa NVARCHAR(500) NULL, AdFbp NVARCHAR(80) NULL, AdFbc NVARCHAR(600) NULL, AdUrl NVARCHAR(300) NULL, AdTrialAt DATETIME2 NULL;
IF COL_LENGTH('dbo.Stores', 'AdBotAt') IS NULL ALTER TABLE dbo.Stores ADD AdBotAt DATETIME2 NULL;
IF COL_LENGTH('dbo.Stores', 'AdSubAt') IS NULL ALTER TABLE dbo.Stores ADD AdSubAt DATETIME2 NULL;
IF COL_LENGTH('dbo.Stores', 'AdTrialPxAt') IS NULL ALTER TABLE dbo.Stores ADD AdTrialPxAt DATETIME2 NULL;
IF COL_LENGTH('dbo.Stores', 'AdSubPxAt') IS NULL ALTER TABLE dbo.Stores ADD AdSubPxAt DATETIME2 NULL;
IF COL_LENGTH('dbo.Stores', 'AdLinkAt') IS NULL ALTER TABLE dbo.Stores ADD AdLinkAt DATETIME2 NULL, AdLinkPxAt DATETIME2 NULL, AdReplyAt DATETIME2 NULL, AdReplyPxAt DATETIME2 NULL;
IF COL_LENGTH('dbo.Stores', 'AdAnsAt') IS NULL ALTER TABLE dbo.Stores ADD AdAnsAt DATETIME2 NULL, AdAnsKind NVARCHAR(4) NULL;
IF COL_LENGTH('dbo.Stores', 'AdPage') IS NULL ALTER TABLE dbo.Stores ADD AdPage NVARCHAR(30) NULL;
IF COL_LENGTH('dbo.Subscriptions', 'AdSubAt') IS NULL
BEGIN
  SET XACT_ABORT ON; BEGIN TRAN;
  ALTER TABLE dbo.Subscriptions ADD AdSubAt DATETIME2 NULL, AdSubPxAt DATETIME2 NULL;
  EXEC('UPDATE b SET AdSubPxAt=SYSUTCDATETIME(), AdSubAt=CASE WHEN b.CreatedAt <= s.AdSubAt THEN s.AdSubAt END
    FROM dbo.Subscriptions b JOIN dbo.Stores s ON s.Id=b.StoreId WHERE b.Kind IN (''plan'', ''upgrade'') AND b.PaidEgp > 0');
  COMMIT;
END";
        const string PlanUrl = "https://sellybot.online/dashboard.html#plan";   // «💎 باقتي», where the owner asks for a plan and pays
        const string SubUrl = "https://sellybot.online/dashboard.html";   // Subscribe's page, as the ads person asked (2026-12-16)
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public static string EventId(int storeId) { return "sb-reg-" + storeId; }
        static string H(string s) { using (var h = SHA256.Create()) { var b = h.ComputeHash(Encoding.UTF8.GetBytes(s)); var sb = new StringBuilder(64); foreach (var x in b) sb.Append(x.ToString("x2")); return sb.ToString(); } }
        static long Unix(DateTime t) { return (long)(t - new DateTime(1970, 1, 1)).TotalSeconds; }
        static string Now() { return Inbox.Iso(DateTime.UtcNow); }

        // The visitor's own address for Meta (the pixel sees the same one): Cloudflare's CF-Connecting-IP, else the first address a proxy
        // wrote in X-Forwarded-For, else the connecting one. Not Web.Ip: that one believes the headers only from Cloudflare's own servers,
        // right for rate limits; here a wrong header only costs a weaker match, and a proxy in between must not turn every visitor into it.
        // IPv6 first (Meta, 2026-12-03: «CAPI بيبعت IPv4 والبيكسل بيبعت IPv6»): with Cloudflare's «Pseudo IPv4» on, an IPv6 visitor's
        // CF-Connecting-IP is a made-up 240.x.x.x address and the real one is in CF-Connecting-IPv6; a 240.x address is never sent.
        public static string VisitorIp(HttpRequest req)
        {
            IPAddress a;
            var v6 = (req.Headers["CF-Connecting-IPv6"] ?? "").Trim();
            if (IPAddress.TryParse(v6, out a) && a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 && !a.IsIPv4MappedToIPv6 && !Private(a)) return a.ToString();
            var cf = (req.Headers["CF-Connecting-IP"] ?? "").Trim();
            if (IPAddress.TryParse(cf, out a) && !Pseudo(a)) return Plain(a);
            foreach (var part in (req.Headers["X-Forwarded-For"] ?? "").Split(','))
                if (IPAddress.TryParse(part.Trim(), out a) && !Private(a) && !Pseudo(a)) return Plain(a);
            return IPAddress.TryParse(req.UserHostAddress ?? "", out a) ? Plain(a) : null;
        }
        static string Plain(IPAddress a) { return a.IsIPv4MappedToIPv6 ? a.MapToIPv4().ToString() : a.ToString(); }
        // Cloudflare's Pseudo IPv4 (240.0.0.0/4): stands in for an IPv6 visitor, no real address
        static bool Pseudo(IPAddress a) { if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); var b = a.GetAddressBytes(); return b.Length == 4 && b[0] >= 240; }
        static bool Private(IPAddress a)
        {
            if (IPAddress.IsLoopback(a)) return true;
            if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
            var b = a.GetAddressBytes();
            if (b.Length == 4) return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254);
            return a.IsIPv6LinkLocal || a.IsIPv6SiteLocal || (b[0] & 0xFE) == 0xFC;
        }

        // who is asking, as Meta needs it: the address, the browser and Meta's own cookies (_fbc from the page's ?fbclid when there's no cookie yet)
        public static void Who(HttpRequest req, out string ip, out string ua, out string fbp, out string fbc)
        {
            ip = VisitorIp(req); ua = req.UserAgent; if (ua != null && ua.Length > 500) ua = ua.Substring(0, 500);
            fbp = Cookie(req, "_fbp", @"^fb\.\d\.\d{10,14}\.\d{1,25}$", 80); fbc = Cookie(req, "_fbc", @"^fb\.\d\.\d{10,14}\.[A-Za-z0-9_\-]{8,500}$", 600) ?? ClickId(req);
        }

        // ---------- the admin ----------
        public static Dictionary<string, object> Status(SqlConnection c)
        {
            return new Dictionary<string, object> { { "configured", !string.IsNullOrEmpty(Billing.Get(c, TokenKey)) }, { "last4", Billing.Get(c, Last4Key) ?? "" },
                { "last", Billing.Get(c, LastKey) ?? "" }, { "trialLast", Billing.Get(c, TrialKey) ?? "" }, { "subLast", Billing.Get(c, SubKey) ?? "" }, { "actLast", Billing.Get(c, ActKey) ?? "" }, { "test", Billing.Get(c, TestKey) ?? "" }, { "pixel", Pixel } };
        }
        // POST selly-capi {token?, test?} or {clear: true}. An empty token keeps the saved one (to change the test code alone).
        public static void Save(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            object cl;
            if (b.TryGetValue("clear", out cl) && cl is bool && (bool)cl)
            {
                foreach (var k in new[] { TokenKey, Last4Key, LastKey, TrialKey, SubKey, ActKey, TestKey }) Billing.Set(c, k, "");
                Web.Json(res, 200, Status(c)); return;
            }
            string token = Regex.Replace(Web.Str(b, "token", 600) ?? "", @"\s", "");
            string test = Regex.Replace(Web.Str(b, "test", 60) ?? "", @"\s", "");
            if (test.Length > 0 && !Regex.IsMatch(test, "^[A-Za-z0-9_-]{3,40}$")) { Web.Error(res, 400, "bad_test", "كود التجربة شكله غلط. انسخه من Events Manager ← Test Events (زي TEST12345)."); return; }
            if (token.Length == 0 && string.IsNullOrEmpty(Billing.Get(c, TokenKey))) { Web.Error(res, 400, "bad_token", "الصق التوكن الأول."); return; }
            if (token.Length > 0)
            {
                if (!Regex.IsMatch(token, "^[A-Za-z0-9_-]{40,600}$")) { Web.Error(res, 400, "bad_token", "ده مش شكل توكن Conversions API. انسخه كله من Events Manager ← الإعدادات ← Conversions API ← اعمل توكن."); return; }
                Billing.Set(c, TokenKey, Secrets.Protect(token)); Billing.Set(c, Last4Key, token.Substring(token.Length - 4)); Billing.Set(c, LastKey, ""); Billing.Set(c, TrialKey, ""); Billing.Set(c, SubKey, ""); Billing.Set(c, ActKey, "");
            }
            Billing.Set(c, TestKey, test);
            Web.Json(res, 200, Status(c));
        }

        static string Token(SqlConnection c) { var box = Billing.Get(c, TokenKey); return string.IsNullOrEmpty(box) ? null : Secrets.Unprotect(box); }

        static Dictionary<string, object> User(int storeId, string email, string phone, string ip, string ua, string fbp, string fbc)
        {
            var user = new Dictionary<string, object> { { "external_id", new[] { H(storeId.ToString()) } }, { "country", new[] { H("eg") } } };
            if (!string.IsNullOrWhiteSpace(email)) user["em"] = new[] { H(email.Trim().ToLowerInvariant()) };
            if (!string.IsNullOrEmpty(phone) && Regex.IsMatch(phone, @"^[1-9]\d{9,14}$")) user["ph"] = new[] { H(phone) };   // international digits: no +, no leading 0
            if (!string.IsNullOrEmpty(ip)) user["client_ip_address"] = ip;
            if (!string.IsNullOrEmpty(ua)) user["client_user_agent"] = ua;
            if (fbp != null) user["fbp"] = fbp; if (fbc != null) user["fbc"] = fbc;
            return user;
        }
        // one request to Meta with one event or more
        static string Body(SqlConnection c, params Dictionary<string, object>[] evs)
        {
            string test = Billing.Get(c, TestKey);
            var data = new List<string>(); foreach (var ev in evs) data.Add(Web.Js.Serialize(ev));
            return "{\"data\":[" + string.Join(",", data) + "]" + (string.IsNullOrEmpty(test) ? "" : ",\"test_event_code\":" + Web.Js.Serialize(test)) + "}";
        }

        // ---------- a new account from the web ----------
        // What the page's pixel needs to send the same event: {eid, xid}. The server's own copy goes to Meta in the background, and what
        // StartTrial will need later is kept on the store.
        // The page the visitor came to before signing up, by name (the ads person, 2026-12-21: «نعرف التجارب جاية منين»): home, services, shops,
        // pricing, go... From the dashboard's "lp" (the page that sent it there: dashboard.html keeps document.referrer) or the request's own page
        // (a sign-up inside سيلّي's chat). Kept in Stores.AdPage and sent as landing_page with StartTrial; the other events are as they were.
        public static string Landing(string pathOrUrl)
        {
            if (string.IsNullOrWhiteSpace(pathOrUrl)) return null;
            string p = pathOrUrl.Trim(); Uri u;
            if (Uri.TryCreate(p, UriKind.Absolute, out u)) { if (!u.Host.EndsWith("sellybot.online", StringComparison.OrdinalIgnoreCase)) return null; p = u.AbsolutePath; }
            p = p.Split('?', '#')[0].Trim('/').ToLowerInvariant(); if (p.EndsWith(".html")) p = p.Substring(0, p.Length - 5);
            if (p == "" || p == "start" || p == "index") return "home";
            return p == "dashboard" || !Regex.IsMatch(p, "^[a-z0-9_-]{1,30}$") ? null : p;
        }
        public static Dictionary<string, object> Registered(SqlConnection c, HttpRequest req, int storeId, string email, string phone, string landing = null)
        {
            var forPage = new Dictionary<string, object> { { "eid", EventId(storeId) }, { "xid", storeId.ToString() } };
            try
            {
                string ip = VisitorIp(req), ua = req.UserAgent; if (ua != null && ua.Length > 500) ua = ua.Substring(0, 500);
                string fbp = Cookie(req, "_fbp", @"^fb\.\d\.\d{10,14}\.\d{1,25}$", 80), fbc = Cookie(req, "_fbc", @"^fb\.\d\.\d{10,14}\.[A-Za-z0-9_\-]{8,500}$", 600) ?? ClickId(req);
                string kind = null; using (var cmd = Db.Cmd(c, "SELECT BizType FROM dbo.Stores WHERE Id=@s", "@s", storeId)) kind = AdVisits.Kind(cmd.ExecuteScalar() as string);
                if (kind != null) forPage["cat"] = kind;   // the page's copy says it too
                // the page they signed up on: our own address and a plain path, nothing from the query
                var r = req.UrlReferrer; string url = r != null && Regex.IsMatch(r.AbsolutePath, @"^/[A-Za-z0-9/_\-.]{0,199}$") ? r.GetLeftPart(UriPartial.Path) : "https://sellybot.online/dashboard.html";
                if (url.Length > 300) url = "https://sellybot.online/dashboard.html";
                string page = Landing(landing) ?? Landing(url);
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AdIp=@ip, AdUa=@ua, AdFbp=COALESCE(@p, AdFbp), AdFbc=COALESCE(@f, AdFbc), AdUrl=@u, AdPage=COALESCE(@pg, AdPage) WHERE Id=@s",
                    "@ip", (object)ip ?? "", "@ua", (object)ua ?? DBNull.Value, "@p", (object)fbp ?? DBNull.Value, "@f", (object)fbc ?? DBNull.Value, "@u", url, "@pg", (object)page ?? DBNull.Value, "@s", storeId)) cmd.ExecuteNonQuery();

                string token = Token(c); if (token == null) { if (!string.IsNullOrEmpty(Billing.Get(c, TokenKey))) Billing.Set(c, LastKey, "error: التوكن ماتقراش، حطه تاني|" + Now()); return forPage; }
                var ev = new Dictionary<string, object> { { "event_name", "CompleteRegistration" }, { "event_time", Unix(DateTime.UtcNow) }, { "event_id", EventId(storeId) },
                    { "action_source", "website" }, { "event_source_url", url }, { "user_data", User(storeId, email, phone, ip, ua, fbp, fbc) } };
                if (kind != null) ev["custom_data"] = new Dictionary<string, object> { { "content_category", kind } };
                string body = Body(c, ev);
                HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    int[] wait = { 0, 30, 300 };   // three tries: now, in half a minute, in 5 minutes
                    for (int i = 0; i < wait.Length && !ct.IsCancellationRequested; i++)
                    {
                        if (wait[i] > 0) { try { await Task.Delay(wait[i] * 1000, ct); } catch (TaskCanceledException) { return; } }
                        string err = await PostAsync(token, body); bool again = err != null && !err.StartsWith(Refused);
                        try { using (var c2 = Db.Open()) Billing.Set(c2, LastKey, (err == null ? "ok" : "error: " + err) + "|" + Now()); } catch (Exception ex) { Log.Error(ex); }
                        if (err == null || !again) return;
                    }
                });
            }
            catch (Exception ex) { Log.Error(ex); }
            return forPage;
        }

        // ---------- StartTrial: the first real step, once per account (Jobs.cs, every 5 minutes) ----------
        // «المجانية» picked (its TrialAt comes after the sign-up), or for an account made before it (TrialAt = its sign-up) the old first step
        // an account made on WhatsApp or by the admin from the ads' page (AdVisits.cs: its code): its trial runs from the start, so that's its StartTrial
        const string Started = @"(s.TrialAt > DATEADD(SECOND, 1, s.CreatedAt) OR (s.AdVisit IS NOT NULL AND s.TrialAt IS NOT NULL) OR (s.TrialAt <= DATEADD(SECOND, 1, s.CreatedAt) AND (EXISTS (SELECT 1 FROM dbo.KnowledgeItems k WHERE k.StoreId=s.Id) OR s.WaNumber IS NOT NULL
  OR EXISTS (SELECT 1 FROM dbo.MetaLinks m WHERE m.StoreId=s.Id) OR EXISTS (SELECT 1 FROM dbo.TgLinks t WHERE t.StoreId=s.Id)
  OR EXISTS (SELECT 1 FROM dbo.Shops h WHERE h.StoreId=s.Id AND h.SubmittedAt IS NOT NULL) OR s.AdBotAt IS NOT NULL)))";
        static Dictionary<string, object> WithCat(SqlConnection c, int id, Dictionary<string, object> ev) { AdVisits.Category(c, id, (Dictionary<string, object>)ev["custom_data"]); return ev; }
        static Dictionary<string, object> TrialEvent(int id, string email, string phone, string ip, string ua, string fbp, string fbc, string url, string page)
        {
            var ev = new Dictionary<string, object> { { "event_name", "StartTrial" }, { "event_time", Unix(DateTime.UtcNow) }, { "event_id", "sb-trial-" + id },
                { "action_source", "website" }, { "event_source_url", string.IsNullOrEmpty(url) ? "https://sellybot.online/dashboard.html" : url },
                { "user_data", User(id, email, phone, string.IsNullOrEmpty(ip) ? null : ip, ua, fbp, fbc) },
                { "custom_data", new Dictionary<string, object> { { "value", 0 }, { "currency", "EGP" }, { "content_name", "المجانية" } } } };   // value 0: the marketer, 2026-12-01
            if (!string.IsNullOrEmpty(page)) ((Dictionary<string, object>)ev["custom_data"])["landing_page"] = page;   // the page they came from (Landing)
            return ev;
        }
        // «المجانية» picked just now (FreeTrial.Start): StartTrial at once, with this request's own IP, browser and cookies (the sign-up's
        // when this one has none); a web sign-up only. Three tries; if all fail the job lane tries again (AdTrialAt back to NULL).
        public static void TrialNow(SqlConnection c, HttpRequest req, int storeId)
        {
            try
            {
                string email, phone, ip0, ua0, fbp0, fbc0, page;
                using (var cmd = Db.Cmd(c, "SELECT OwnerEmail, OwnerPhone, AdIp, AdUa, AdFbp, AdFbc, AdPage FROM dbo.Stores WHERE Id=@s AND AdIp IS NOT NULL AND AdTrialAt IS NULL AND IsAdmin=0", "@s", storeId))
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;   // not a web sign-up, or already sent
                    email = r[0] as string; phone = r[1] as string; ip0 = r[2] as string; ua0 = r[3] as string; fbp0 = r[4] as string; fbc0 = r[5] as string; page = r[6] as string;
                }
                Cookies(req, c, storeId, fbp0, fbc0);
                string token = Token(c); if (token == null) return;
                if ((Billing.Get(c, TrialKey) ?? "").StartsWith("error: " + Refused)) return;   // wait for a new token
                int n; using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AdTrialAt=SYSUTCDATETIME() WHERE Id=@s AND AdTrialAt IS NULL", "@s", storeId)) n = cmd.ExecuteNonQuery();
                if (n == 0) return;
                string ip = VisitorIp(req) ?? (string.IsNullOrEmpty(ip0) ? null : ip0), ua = req.UserAgent ?? ua0; if (ua != null && ua.Length > 500) ua = ua.Substring(0, 500);
                string fbp = Cookie(req, "_fbp", @"^fb\.\d\.\d{10,14}\.\d{1,25}$", 80) ?? fbp0, fbc = Cookie(req, "_fbc", @"^fb\.\d\.\d{10,14}\.[A-Za-z0-9_\-]{8,500}$", 600) ?? fbc0;
                string body = Body(c, WithCat(c, storeId, TrialEvent(storeId, email, phone, ip, ua, fbp, fbc, PlanUrl, page)));
                HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    int[] wait = { 0, 30, 300 };
                    for (int i = 0; i < wait.Length && !ct.IsCancellationRequested; i++)
                    {
                        if (wait[i] > 0) { try { await Task.Delay(wait[i] * 1000, ct); } catch (TaskCanceledException) { return; } }
                        string err = await PostAsync(token, body); bool again = err != null && !err.StartsWith(Refused);
                        try { using (var c2 = Db.Open()) Billing.Set(c2, TrialKey, (err == null ? "ok" : "error: " + err) + "|" + Now()); } catch (Exception ex) { Log.Error(ex); }
                        if (err == null) return;
                        if (!again || i == wait.Length - 1)
                        {
                            try { using (var c2 = Db.Open()) using (var cmd = Db.Cmd(c2, "UPDATE dbo.Stores SET AdTrialAt=NULL WHERE Id=@s", "@s", storeId)) cmd.ExecuteNonQuery(); } catch (Exception ex) { Log.Error(ex); }
                            return;
                        }
                    }
                });
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // The assistant answered a customer on the owner's own website (ChatHandler, after the reply): written once per store; the
        // stores already written are remembered so a busy chat costs no more database writes.
        static readonly System.Collections.Concurrent.ConcurrentDictionary<int, bool> BotSeen = new System.Collections.Concurrent.ConcurrentDictionary<int, bool>();
        public static void BotUsed(int storeId)
        {
            if (!BotSeen.TryAdd(storeId, true)) return;
            try { using (var c = Db.Open()) using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AdBotAt=SYSUTCDATETIME() WHERE Id=@s AND AdBotAt IS NULL", "@s", storeId)) cmd.ExecuteNonQuery(); }
            catch (Exception ex) { BotSeen.TryRemove(storeId, out _); Log.Error(ex); }
        }
        // the assistant's answer went out on a channel (WhatsApp.cs, Meta.cs, Telegram.cs): the first one is kept, once per store
        // (kind wa / fb / ig / tg), for FirstBotReply; every store, a cheap write once (the ads only read web sign-ups' stores)
        static readonly System.Collections.Concurrent.ConcurrentDictionary<int, bool> AnsSeen = new System.Collections.Concurrent.ConcurrentDictionary<int, bool>();
        public static void Answered(int storeId, string kind)
        {
            if (!AnsSeen.TryAdd(storeId, true)) return;
            try { using (var c = Db.Open()) using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AdAnsAt=SYSUTCDATETIME(), AdAnsKind=@k WHERE Id=@s AND AdAnsAt IS NULL", "@s", storeId, "@k", kind)) cmd.ExecuteNonQuery(); }
            catch (Exception ex) { AnsSeen.TryRemove(storeId, out _); Log.Error(ex); }
        }
        class Due { public int Id; public string Email, Phone, Ip, Ua, Fbp, Fbc, Url, Page; }
        public static async Task Trials(SqlConnection c, CancellationToken ct)
        {
            string token = Token(c); if (token == null) return;
            var last = Billing.Get(c, TrialKey) ?? ""; if (last.StartsWith("error: " + Refused)) return;   // wait for a new token
            try { await Subscribes(c, token, ct); } catch (Exception ex) { Log.Error(ex); }
            try { await Activations(c, token, ct); } catch (Exception ex) { Log.Error(ex); }
            var due = new List<Due>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 20 s.Id, s.OwnerEmail, s.OwnerPhone, s.AdIp, s.AdUa, s.AdFbp, s.AdFbc, s.AdUrl, s.AdPage FROM dbo.Stores s WHERE s.AdIp IS NOT NULL AND s.AdTrialAt IS NULL"
                + " AND ISNULL(s.TrialAt, s.CreatedAt) > DATEADD(DAY, -7, SYSUTCDATETIME()) AND " + Started + " ORDER BY s.Id"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) due.Add(new Due { Id = (int)r[0], Email = r[1] as string, Phone = r[2] as string, Ip = r[3] as string, Ua = r[4] as string, Fbp = r[5] as string, Fbc = r[6] as string, Url = r[7] as string, Page = r[8] as string });
            foreach (var d in due)
            {
                if (ct.IsCancellationRequested) return;
                int n; using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AdTrialAt=SYSUTCDATETIME() WHERE Id=@s AND AdTrialAt IS NULL", "@s", d.Id)) n = cmd.ExecuteNonQuery();
                if (n == 0) continue;   // another run took it
                string err = await PostAsync(token, Body(c, WithCat(c, d.Id, TrialEvent(d.Id, d.Email, d.Phone, d.Ip, d.Ua, d.Fbp, d.Fbc, d.Url, d.Page))));
                Billing.Set(c, TrialKey, (err == null ? "ok" : "error: " + err) + "|" + Now());
                if (err != null)
                {
                    // not sent: the next run tries again (Meta's id makes a second copy count once)
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AdTrialAt=NULL WHERE Id=@s", "@s", d.Id)) cmd.ExecuteNonQuery();
                    return;
                }
            }
        }

        // ---------- the page's copy of StartTrial: {} = nothing (any more), {wait} = not started yet, {eid, xid, em} = send it now ----------
        public static Dictionary<string, object> PageTrial(HttpContext ctx, SqlConnection c, StoreInfo s)
        {
            var none = new Dictionary<string, object>();
            if (s == null || AdminAuth.Current(ctx).HasValue) return none;   // the admin opened the account (store-login): not the owner's browser
            using (var cmd = Db.Cmd(c, @"SELECT CASE WHEN s.AdIp IS NULL OR s.AdTrialPxAt IS NOT NULL OR ISNULL(s.TrialAt, s.CreatedAt) <= DATEADD(DAY, -7, SYSUTCDATETIME())
    OR s.AdTrialAt < DATEADD(HOUR, -47, SYSUTCDATETIME()) THEN 0 WHEN " + Started + " THEN 2 ELSE 1 END FROM dbo.Stores s WHERE s.Id=@s", "@s", s.Id))
            {
                var v = cmd.ExecuteScalar(); int k = v == null || v is DBNull ? 0 : Convert.ToInt32(v);
                if (k == 0) return none;
                if (k == 1) return new Dictionary<string, object> { { "wait", true } };
            }
            var go = new Dictionary<string, object> { { "eid", "sb-trial-" + s.Id }, { "xid", s.Id.ToString() }, { "em", s.OwnerEmail ?? "" } };
            if (s.Cat != null) go["cat"] = s.Cat;
            using (var cmd = Db.Cmd(c, "SELECT AdPage FROM dbo.Stores WHERE Id=@s", "@s", s.Id)) { var pg = cmd.ExecuteScalar() as string; if (!string.IsNullOrEmpty(pg)) go["lp"] = pg; }   // landing_page, the same as the server's
            return go;
        }
        public static void PageTrialSent(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AdTrialPxAt=SYSUTCDATETIME() WHERE Id=@s AND AdTrialPxAt IS NULL", "@s", storeId)) cmd.ExecuteNonQuery();
        }

        // ---------- Subscribe: every payment for a plan, once (from Trials, the same lane) ----------
        class Sub : Due { public int Pay; public decimal Paid; public DateTime At; public string Plan; }
        const string PlanPaid = "x.Kind IN ('plan', 'upgrade') AND x.PaidEgp > 0 AND x.CreatedAt > DATEADD(DAY, -7, SYSUTCDATETIME())";
        static string SubId(int storeId, int pay) { return "sb-sub-" + storeId + "-" + pay; }
        static readonly ConcurrentDictionary<int, bool> SubLogged = new ConcurrentDictionary<int, bool>();   // a payment that keeps failing is one line in the log, not one every 5 minutes
        static Dictionary<string, object> SubData(decimal paid, string plan)
        {
            var d = new Dictionary<string, object> { { "value", decimal.Round(paid, 2) }, { "currency", "EGP" } };
            if (!string.IsNullOrWhiteSpace(plan)) d["content_name"] = plan.Trim();
            return d;
        }
        static async Task Subscribes(SqlConnection c, string token, CancellationToken ct)
        {
            if ((Billing.Get(c, SubKey) ?? "").StartsWith("error: " + Refused)) return;
            var due = new List<Sub>();
            // when it was paid: the owner transfers, then sends the request with the transfer's number, so the request's time is the nearest
            // to the payment (the admin may approve it much later); a plan recorded with no request: when it was recorded
            using (var cmd = Db.Cmd(c, @"SELECT TOP 20 s.Id, s.OwnerEmail, s.OwnerPhone, s.AdIp, s.AdUa, s.AdFbp, s.AdFbc, x.PaidEgp,
    ISNULL((SELECT MIN(q.CreatedAt) FROM dbo.PlanRequests q WHERE q.SubscriptionId=x.Id), x.CreatedAt), x.PlanName, x.Id
  FROM dbo.Subscriptions x JOIN dbo.Stores s ON s.Id=x.StoreId WHERE s.IsAdmin=0 AND x.AdSubAt IS NULL AND " + PlanPaid + " ORDER BY x.Id"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) due.Add(new Sub { Id = (int)r[0], Email = r[1] as string, Phone = r[2] as string, Ip = r[3] as string, Ua = r[4] as string, Fbp = r[5] as string, Fbc = r[6] as string, Paid = (decimal)r[7], At = (DateTime)r[8], Plan = r[9] as string, Pay = (int)r[10] });
            foreach (var d in due)
            {
                if (ct.IsCancellationRequested) return;
                int n; using (var cmd = Db.Cmd(c, "UPDATE dbo.Subscriptions SET AdSubAt=SYSUTCDATETIME() WHERE Id=@p AND AdSubAt IS NULL", "@p", d.Pay)) n = cmd.ExecuteNonQuery();
                if (n == 0) continue;   // another run took it
                // Meta takes nothing older than 7 days (a request approved after a week)
                DateTime now = DateTime.UtcNow, at = d.At > now ? now : d.At < now.AddDays(-7).AddHours(1) ? now.AddDays(-7).AddHours(1) : d.At;
                var ev = new Dictionary<string, object> { { "event_name", "Subscribe" }, { "event_time", Unix(at) }, { "event_id", SubId(d.Id, d.Pay) },
                    { "action_source", "website" }, { "event_source_url", SubUrl },
                    { "user_data", User(d.Id, d.Email, d.Phone, string.IsNullOrEmpty(d.Ip) ? null : d.Ip, d.Ua, d.Fbp, d.Fbc) },
                    { "custom_data", SubData(d.Paid, d.Plan) } };
                var sent = await SendAsync(token, Body(c, WithCat(c, d.Id, ev))); string err = sent.Item1;
                // Meta's answer on the admin card: "ok|when|events_received=1 · fbtrace_id=…"; taken but not counted = not sent
                if (err == null && sent.Item2 != 1) err = "ميتا ردّت بس ماعدّتش الحدث (events_received=" + sent.Item2 + ")";
                Billing.Set(c, SubKey, (err == null ? "ok" : "error: " + err) + "|" + Now() + (err == null ? "|events_received=" + sent.Item2 + (sent.Item3.Length > 0 ? " · fbtrace_id=" + sent.Item3 : "") : ""));
                if (err != null)
                {
                    if (SubLogged.TryAdd(d.Pay, true)) Log.Error(new Exception("Subscribe to Meta not sent, store " + d.Id + ", payment " + d.Pay + ": " + err));   // the plan itself is already on; no token in here
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.Subscriptions SET AdSubAt=NULL WHERE Id=@p", "@p", d.Pay)) cmd.ExecuteNonQuery();   // the next run tries again
                    if (err.StartsWith(Refused)) return;   // the token, not this payment: the others would fail too
                }
            }
        }

        // ---------- the page's copy of Subscribe (added to PageTrial's answer): {sub: {eid, value, currency, content_name}} = send it now,
        // {subWait} = a plan request waits for the admin (ask again in 2 minutes). Not from an admin's browser, the payment within 7 days,
        // not later than 47 hours after the server's copy, once per payment (Subscriptions.AdSubPxAt).
        // The owner's own visit also fills in what the sign-up didn't leave: _fbp/_fbc, and the browser (Meta asks for it with every
        // website event) of an account made on the phone app or WhatsApp. Not AdIp: having one is what says «made on the website».
        public static void PageSub(HttpContext ctx, SqlConnection c, StoreInfo s, Dictionary<string, object> page)
        {
            if (s == null || AdminAuth.Current(ctx).HasValue) return;
            string ua0, fbp, fbc, plan = null; bool pending; int pay = 0; decimal paid = 0;
            using (var cmd = Db.Cmd(c, @"SELECT s.IsAdmin, s.AdUa, s.AdFbp, s.AdFbc, f.Id, f.PaidEgp, f.PlanName,
    CASE WHEN EXISTS (SELECT 1 FROM dbo.PlanRequests q WHERE q.StoreId=s.Id AND q.Status='pending' AND q.Kind IN ('plan', 'upgrade')) THEN 1 ELSE 0 END
  FROM dbo.Stores s OUTER APPLY (SELECT TOP 1 x.Id, x.PaidEgp, x.PlanName FROM dbo.Subscriptions x WHERE x.StoreId=s.Id AND x.AdSubPxAt IS NULL
    AND (x.AdSubAt IS NULL OR x.AdSubAt > DATEADD(HOUR, -47, SYSUTCDATETIME())) AND " + PlanPaid + " ORDER BY x.Id) f WHERE s.Id=@s", "@s", s.Id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read() || (r[0] is bool && (bool)r[0])) return;
                ua0 = r[1] as string; fbp = r[2] as string; fbc = r[3] as string;
                if (!(r[4] is DBNull)) { pay = (int)r[4]; paid = (decimal)r[5]; plan = r[6] as string; }
                pending = Convert.ToInt32(r[7]) == 1;
            }
            Cookies(ctx.Request, c, s.Id, fbp, fbc);
            string ua = ctx.Request.UserAgent;
            if (string.IsNullOrEmpty(ua0) && !string.IsNullOrEmpty(ua))
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AdUa=@u WHERE Id=@s AND AdUa IS NULL", "@u", ua.Length > 500 ? ua.Substring(0, 500) : ua, "@s", s.Id)) cmd.ExecuteNonQuery();
            if (pay == 0) { if (pending) page["subWait"] = true; return; }
            var sub = SubData(paid, plan); if (s.Cat != null) sub["content_category"] = s.Cat; sub["eid"] = SubId(s.Id, pay);
            page["sub"] = sub; page["xid"] = s.Id.ToString(); page["em"] = s.OwnerEmail ?? "";
        }
        // the page sent the copy with this event id
        public static void PageSubSent(SqlConnection c, int storeId, string eid)
        {
            var m = Regex.Match(eid ?? "", @"^sb-sub-\d{1,9}-(\d{1,9})$"); if (!m.Success) return;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Subscriptions SET AdSubPxAt=SYSUTCDATETIME() WHERE Id=@p AND StoreId=@s AND AdSubPxAt IS NULL", "@p", int.Parse(m.Groups[1].Value), "@s", storeId)) cmd.ExecuteNonQuery();
        }
        // ---------- LinkChannel + FirstBotReply: the account really started using the assistant (Activations, from Trials' lane) ----------
        const string ActUrl = "https://sellybot.online/dashboard.html";
        static readonly Dictionary<string, string> ActNames = new Dictionary<string, string> { { "wa", "واتساب" }, { "fb", "ماسنجر" }, { "ig", "إنستجرام" }, { "tg", "تيليجرام" }, { "web", "موقعه" } };
        static string ActName(string k) { string n; return k != null && ActNames.TryGetValue(k, out n) ? n : (k ?? ""); }
        // the first channel: the link-hellos (MerchantHellos, written when it was linked, even if it was unlinked later), the Page/Instagram
        // and Telegram links with their own dates, else a WhatsApp number linked now (no date kept: now)
        const string FirstLink = @"(SELECT TOP 1 x.K, x.At FROM (
    SELECT h.Kind AS K, h.At FROM dbo.MerchantHellos h WHERE h.StoreId=s.Id AND h.Kind IN ('wa', 'fb', 'ig', 'tg')
    UNION ALL SELECT m.Channel, m.CreatedAt FROM dbo.MetaLinks m WHERE m.StoreId=s.Id AND m.Enabled=1
    UNION ALL SELECT 'tg', t.CreatedAt FROM dbo.TgLinks t WHERE t.StoreId=s.Id AND t.Enabled=1
    UNION ALL SELECT 'wa', SYSUTCDATETIME() WHERE ISNULL(s.WaNumber, '') <> '') x ORDER BY x.At) a";
        // the first answer to a customer: the assistant's own answer sent on WhatsApp, Messenger, Instagram or Telegram (AdAnsAt, stamped
        // where it was sent: Answered), or the chat on the owner's own website (AdBotAt). Order confirmations, offers, the owner's own
        // answers and NoData's «هنرد عليك بنفسنا» aren't answers and leave no stamp.
        const string FirstReply = @"(SELECT TOP 1 y.K, y.At FROM (SELECT s.AdAnsKind AS K, s.AdAnsAt AS At UNION ALL SELECT 'web', s.AdBotAt) y WHERE y.At IS NOT NULL ORDER BY y.At) a";
        class Act : Due { public string Kind; public DateTime At; }
        static Dictionary<string, object> ActEvent(string name, string eid, Act d)
        {
            var at = d.At > DateTime.UtcNow ? DateTime.UtcNow : d.At;
            return new Dictionary<string, object> { { "event_name", name }, { "event_time", Unix(at) }, { "event_id", eid }, { "action_source", "website" }, { "event_source_url", ActUrl },
                { "user_data", User(d.Id, d.Email, d.Phone, string.IsNullOrEmpty(d.Ip) ? null : d.Ip, d.Ua, d.Fbp, d.Fbc) },
                { "custom_data", new Dictionary<string, object> { { "content_name", ActName(d.Kind) } } } };
        }
        // web sign-ups of the last 30 days whose moment came in the last 7 days (Meta takes events up to 7 days old), not sent yet
        static List<Act> ActDue(SqlConnection c, string col, string apply)
        {
            var due = new List<Act>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP 20 s.Id, s.OwnerEmail, s.OwnerPhone, s.AdIp, s.AdUa, s.AdFbp, s.AdFbc, s.AdUrl, a.K, a.At FROM dbo.Stores s CROSS APPLY " + apply + @"
  WHERE s.AdIp IS NOT NULL AND s.IsAdmin=0 AND s." + col + @" IS NULL AND s.CreatedAt > DATEADD(DAY, -30, SYSUTCDATETIME()) AND a.At > DATEADD(DAY, -7, SYSUTCDATETIME()) ORDER BY s.Id"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) due.Add(new Act { Id = (int)r[0], Email = r[1] as string, Phone = r[2] as string, Ip = r[3] as string, Ua = r[4] as string, Fbp = r[5] as string, Fbc = r[6] as string, Url = r[7] as string, Kind = r[8] as string, At = DateTime.SpecifyKind((DateTime)r[9], DateTimeKind.Utc) });
            return due;
        }
        static async Task Activations(SqlConnection c, string token, CancellationToken ct)
        {
            if ((Billing.Get(c, ActKey) ?? "").StartsWith("error: " + Refused)) return;   // wait for a new token
            foreach (var ev in new[] { new[] { "AdLinkAt", FirstLink, "LinkChannel", "sb-link-" }, new[] { "AdReplyAt", FirstReply, "FirstBotReply", "sb-reply-" } })
                foreach (var d in ActDue(c, ev[0], ev[1]))
                {
                    if (ct.IsCancellationRequested) return;
                    int n; using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET " + ev[0] + "=SYSUTCDATETIME() WHERE Id=@s AND " + ev[0] + " IS NULL", "@s", d.Id)) n = cmd.ExecuteNonQuery();
                    if (n == 0) continue;   // another run took it
                    var sent = await SendAsync(token, Body(c, ActEvent(ev[2], ev[3] + d.Id, d))); string err = sent.Item1;
                    if (err == null && sent.Item2 != 1) err = "ميتا ردّت بس ماعدّتش الحدث (events_received=" + sent.Item2 + ")";
                    Billing.Set(c, ActKey, (err == null ? "ok" : "error: " + err) + "|" + Now() + "|" + ev[2] + (err == null && sent.Item3.Length > 0 ? " · fbtrace_id=" + sent.Item3 : ""));
                    if (err != null) { using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET " + ev[0] + "=NULL WHERE Id=@s", "@s", d.Id)) cmd.ExecuteNonQuery(); return; }   // the next run tries again
                }
        }
        // the page's copies (added to PageTrial's answer): {link: {eid, content_name}} / {reply: {...}} once the server sent its
        // own, not from an admin's browser, not later than 47 hours after the server's copy, once each (AdLinkPxAt / AdReplyPxAt)
        public static void PageAct(HttpContext ctx, SqlConnection c, StoreInfo s, Dictionary<string, object> page)
        {
            if (s == null || AdminAuth.Current(ctx).HasValue) return;
            using (var cmd = Db.Cmd(c, @"SELECT CASE WHEN s.AdLinkAt > DATEADD(HOUR, -47, SYSUTCDATETIME()) AND s.AdLinkPxAt IS NULL THEN (SELECT a.K FROM " + FirstLink + @") END,
  CASE WHEN s.AdReplyAt > DATEADD(HOUR, -47, SYSUTCDATETIME()) AND s.AdReplyPxAt IS NULL THEN (SELECT a.K FROM " + FirstReply + @") END
  , CASE WHEN s.CreatedAt > DATEADD(DAY, -7, SYSUTCDATETIME()) AND (s.AdLinkAt IS NULL OR s.AdReplyAt IS NULL) THEN 1 ELSE 0 END
  FROM dbo.Stores s WHERE s.Id=@s AND s.AdIp IS NOT NULL AND s.IsAdmin=0", "@s", s.Id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return;
                if (!(r[0] is DBNull)) page["link"] = new Dictionary<string, object> { { "eid", "sb-link-" + s.Id }, { "content_name", ActName(r[0] as string) } };
                if (Convert.ToInt32(r[2]) == 1) page["actWait"] = true;   // a new account that hasn't linked or answered yet: the page asks again in 2 minutes
                if (!(r[1] is DBNull)) page["reply"] = new Dictionary<string, object> { { "eid", "sb-reply-" + s.Id }, { "content_name", ActName(r[1] as string) } };
            }
            if (page.ContainsKey("link") || page.ContainsKey("reply")) { page["xid"] = s.Id.ToString(); page["em"] = s.OwnerEmail ?? ""; }
        }
        public static void PageActSent(SqlConnection c, int storeId, string what)
        {
            string col = what == "link" ? "AdLinkPxAt" : what == "reply" ? "AdReplyPxAt" : null; if (col == null) return;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET " + col + "=SYSUTCDATETIME() WHERE Id=@s AND " + col + " IS NULL", "@s", storeId)) cmd.ExecuteNonQuery();
        }

        // _fbp/_fbc from the owner's own browser when the sign-up had none (the pixel loads after the page; a later ad click brings _fbc)
        static void Cookies(HttpRequest req, SqlConnection c, int storeId, string hadFbp, string hadFbc)
        {
            if (hadFbp != null && hadFbc != null) return;
            string fbp = hadFbp == null ? Cookie(req, "_fbp", @"^fb\.\d\.\d{10,14}\.\d{1,25}$", 80) : null, fbc = hadFbc == null ? Cookie(req, "_fbc", @"^fb\.\d\.\d{10,14}\.[A-Za-z0-9_\-]{8,500}$", 600) : null;
            if (fbp == null && fbc == null) return;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AdFbp=COALESCE(AdFbp, @p), AdFbc=COALESCE(AdFbc, @f) WHERE Id=@s",
                "@p", (object)fbp ?? DBNull.Value, "@f", (object)fbc ?? DBNull.Value, "@s", storeId)) cmd.ExecuteNonQuery();
        }

        // the ad's click id from the sign-up page's own address (?fbclid=…), the way Meta's script writes it in _fbc
        static string ClickId(HttpRequest req)
        {
            var r = req.UrlReferrer; if (r == null || r.Query.Length < 2) return null;
            var id = HttpUtility.ParseQueryString(r.Query)["fbclid"];
            return id != null && Regex.IsMatch(id, @"^[A-Za-z0-9_\-]{8,500}$") ? "fb.1." + Unix(DateTime.UtcNow) * 1000 + "." + id : null;
        }
        static string Cookie(HttpRequest req, string name, string rx, int max)
        {
            var k = req.Cookies[name]; var v = k == null ? null : (k.Value ?? "").Trim();
            return v != null && v.Length <= max && Regex.IsMatch(v, rx) ? v : null;
        }

        // null = Meta took it; a refused token is not worth another try
        const string Refused = "ميتا مش قابلة التوكن";
        static async Task<string> PostAsync(string token, string body) { return (await SendAsync(token, body)).Item1; }
        // Item1 = null when Meta took it, else why not; Item2 = Meta's events_received, Item3 = its fbtrace_id (to look an event up with Meta)
        static async Task<Tuple<string, int, string>> SendAsync(string token, string body)
        {
            var q = new HttpRequestMessage(HttpMethod.Post, MetaBase + "/" + Pixel + "/events?access_token=" + Uri.EscapeDataString(token)) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            try
            {
                using (var r = await Http.SendAsync(q))
                {
                    if (r.IsSuccessStatusCode)
                    {
                        int got = -1; string trace = "";
                        try
                        {
                            var j = Web.Js.Deserialize<Dictionary<string, object>>(await r.Content.ReadAsStringAsync()); object v;
                            if (j != null && j.TryGetValue("events_received", out v)) int.TryParse(Convert.ToString(v), out got);
                            if (j != null && j.TryGetValue("fbtrace_id", out v)) trace = Regex.Replace(Convert.ToString(v) ?? "", @"[^A-Za-z0-9_\-]", "");
                        }
                        catch { }
                        if (trace.Length > 40) trace = trace.Substring(0, 40);
                        return Tuple.Create((string)null, got, trace);
                    }
                    var text = await r.Content.ReadAsStringAsync(); string msg = ""; int code = 0;
                    try
                    {
                        var j = Web.Js.Deserialize<Dictionary<string, object>>(text); object e;
                        if (j != null && j.TryGetValue("error", out e) && e is Dictionary<string, object>)
                        {
                            var ed = (Dictionary<string, object>)e; object m, cd;
                            if (ed.TryGetValue("message", out m)) msg = Convert.ToString(m); if (ed.TryGetValue("code", out cd)) int.TryParse(Convert.ToString(cd), out code);
                        }
                    }
                    catch { }
                    if (msg.Length > 200) msg = msg.Substring(0, 200);
                    if (code == 190 || code == 102 || (int)r.StatusCode == 401) return Fail(Refused + " (" + msg + "). اعمل توكن جديد وحطه");
                    return Fail("ميتا ردّت بـ " + (int)r.StatusCode + (msg.Length > 0 ? ": " + msg : ""));
                }
            }
            catch (TaskCanceledException) { return Fail("ميتا مارّدتش في الوقت"); }
            catch (Exception ex) { var w = (ex as HttpRequestException)?.InnerException as WebException; return Fail("مقدرناش نوصل لميتا" + (w == null ? "" : " (" + w.Status + ")")); }
        }
        static Tuple<string, int, string> Fail(string why) { return Tuple.Create(why, 0, ""); }
    }
}
