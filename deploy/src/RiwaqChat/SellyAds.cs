// Sellybot's OWN ads (the user, 2026-11-30): Meta rated the match quality of our CompleteRegistration 6.1 of 10, because it only got the
// IP, the browser and the cookies. A new account now also goes to Meta from our server (the Conversions API) with the owner's email and
// WhatsApp number and the account's id, all SHA-256 as Meta asks, and the visitor's own IP (Web.Ip: Cloudflare's CF-Connecting-IP, never
// ours). The page's pixel (pixel.js) sends the same event with the same event id ("sb-reg-<id>") and the same external_id, so Meta counts
// it once. Only the web sign-up (dashboard and the site chat): the phone app and the WhatsApp sign-up have no pixel and no ad click to match.
// Off until the admin pastes a Conversions API token for the pixel (admin.html «📣 قياس تسجيلات Sellybot»); kept encrypted (Secrets).
// Never in the way of the sign-up: it goes in the background and every failure is only written down for the admin to see.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class SellyAds
    {
        public const string Pixel = "2169409460277527";   // the same id as pixel.js
        const string TokenKey = "SellyCapiToken", LastKey = "SellyCapiLast", Last4Key = "SellyCapiLast4";
        static string MetaBase { get { return (Web.Setting("MetaGraphBase") ?? "https://graph.facebook.com").TrimEnd('/') + "/" + (Web.Setting("MetaCapiVersion") ?? "v27.0"); } }
        static readonly HttpClient Http = MakeHttp();
        static HttpClient MakeHttp() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var h = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(20) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Sellybot/1.0"); return h; }

        public static string EventId(int storeId) { return "sb-reg-" + storeId; }
        static string H(string s) { using (var h = SHA256.Create()) { var b = h.ComputeHash(Encoding.UTF8.GetBytes(s)); var sb = new StringBuilder(64); foreach (var x in b) sb.Append(x.ToString("x2")); return sb.ToString(); } }

        // ---------- the admin ----------
        public static Dictionary<string, object> Status(SqlConnection c)
        {
            return new Dictionary<string, object> { { "configured", !string.IsNullOrEmpty(Billing.Get(c, TokenKey)) }, { "last4", Billing.Get(c, Last4Key) ?? "" },
                { "last", Billing.Get(c, LastKey) ?? "" }, { "pixel", Pixel } };
        }
        // POST selly-capi {token} or {clear: true}
        public static void Save(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            object cl;
            if (b.TryGetValue("clear", out cl) && cl is bool && (bool)cl) { Billing.Set(c, TokenKey, ""); Billing.Set(c, Last4Key, ""); Billing.Set(c, LastKey, ""); Web.Json(res, 200, Status(c)); return; }
            string token = Regex.Replace(Web.Str(b, "token", 600) ?? "", @"\s", "");
            if (!Regex.IsMatch(token, "^[A-Za-z0-9_-]{40,600}$")) { Web.Error(res, 400, "bad_token", "ده مش شكل توكن Conversions API. انسخه كله من Events Manager ← الإعدادات ← Conversions API ← اعمل توكن."); return; }
            Billing.Set(c, TokenKey, Secrets.Protect(token)); Billing.Set(c, Last4Key, token.Substring(token.Length - 4)); Billing.Set(c, LastKey, "");
            Web.Json(res, 200, Status(c));
        }

        // ---------- a new account from the web ----------
        // What the page's pixel needs to send the same event: {eid, xid}. The server's own copy goes to Meta in the background.
        public static Dictionary<string, object> Registered(SqlConnection c, HttpRequest req, int storeId, string email, string phone)
        {
            var forPage = new Dictionary<string, object> { { "eid", EventId(storeId) }, { "xid", storeId.ToString() } };
            try
            {
                string box = Billing.Get(c, TokenKey); if (string.IsNullOrEmpty(box)) return forPage;
                string token = Secrets.Unprotect(box); if (token == null) { Billing.Set(c, LastKey, "error: التوكن ماتقراش، حطه تاني|" + Inbox.Iso(DateTime.UtcNow)); return forPage; }
                var user = new Dictionary<string, object> { { "external_id", new[] { H(storeId.ToString()) } }, { "country", new[] { H("eg") } } };
                if (!string.IsNullOrWhiteSpace(email)) user["em"] = new[] { H(email.Trim().ToLowerInvariant()) };
                if (!string.IsNullOrEmpty(phone) && Regex.IsMatch(phone, @"^\d{10,15}$")) user["ph"] = new[] { H(phone) };   // international digits, no +
                string ip = Web.Ip(req); if (!string.IsNullOrEmpty(ip) && ip != "unknown") user["client_ip_address"] = ip;
                if (!string.IsNullOrEmpty(req.UserAgent)) user["client_user_agent"] = req.UserAgent.Length > 500 ? req.UserAgent.Substring(0, 500) : req.UserAgent;
                string fbp = Cookie(req, "_fbp", @"^fb\.\d\.\d{10,14}\.\d{1,25}$", 80), fbc = Cookie(req, "_fbc", @"^fb\.\d\.\d{10,14}\.[A-Za-z0-9_\-]{8,500}$", 600);
                if (fbp != null) user["fbp"] = fbp; if (fbc != null) user["fbc"] = fbc;
                // the page they signed up on: our own address and a plain path, nothing from the query
                var r = req.UrlReferrer; string url = r != null && Regex.IsMatch(r.AbsolutePath, @"^/[A-Za-z0-9/_\-.]{0,199}$") ? r.GetLeftPart(UriPartial.Path) : "https://sellybot.online/dashboard.html";
                var ev = new Dictionary<string, object> { { "event_name", "CompleteRegistration" }, { "event_time", (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds },
                    { "event_id", EventId(storeId) }, { "action_source", "website" }, { "event_source_url", url }, { "user_data", user } };
                string body = "{\"data\":[" + Web.Js.Serialize(ev) + "]}";
                HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    int[] wait = { 0, 30, 300 };   // three tries: now, in half a minute, in 5 minutes
                    for (int i = 0; i < wait.Length && !ct.IsCancellationRequested; i++)
                    {
                        if (wait[i] > 0) { try { await Task.Delay(wait[i] * 1000, ct); } catch (TaskCanceledException) { return; } }
                        string err = await PostAsync(token, body); bool again = err != null && !err.StartsWith(Refused);
                        try { using (var c2 = Db.Open()) Billing.Set(c2, LastKey, (err == null ? "ok" : "error: " + err) + "|" + Inbox.Iso(DateTime.UtcNow)); } catch (Exception ex) { Log.Error(ex); }
                        if (err == null || !again) return;
                    }
                });
            }
            catch (Exception ex) { Log.Error(ex); }
            return forPage;
        }

        static string Cookie(HttpRequest req, string name, string rx, int max)
        {
            var k = req.Cookies[name]; var v = k == null ? null : (k.Value ?? "").Trim();
            return v != null && v.Length <= max && Regex.IsMatch(v, rx) ? v : null;
        }

        // null = Meta took it; a refused token is not worth another try
        const string Refused = "ميتا مش قابلة التوكن";
        static async Task<string> PostAsync(string token, string body)
        {
            var q = new HttpRequestMessage(HttpMethod.Post, MetaBase + "/" + Pixel + "/events?access_token=" + Uri.EscapeDataString(token)) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            try
            {
                using (var r = await Http.SendAsync(q))
                {
                    if (r.IsSuccessStatusCode) return null;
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
                    if (code == 190 || code == 102 || (int)r.StatusCode == 401) return Refused + " (" + msg + "). اعمل توكن جديد وحطه";
                    return "ميتا ردّت بـ " + (int)r.StatusCode + (msg.Length > 0 ? ": " + msg : "");
                }
            }
            catch (TaskCanceledException) { return "ميتا مارّدتش في الوقت"; }
            catch (Exception ex) { var w = (ex as HttpRequestException)?.InnerException as WebException; return "مقدرناش نوصل لميتا" + (w == null ? "" : " (" + w.Status + ")"); }
        }
    }
}
