// Paying a plan (or extra messages, WhatsApp numbers, a store's rent) by card on XPay's own page: https://docs.xpay.app, Hosted Checkout.
// For accounts outside Egypt it's the only way to pay (InstaPay is Egyptian); Egyptian accounts can pay by card in pounds too,
// next to InstaPay / Orange Cash. Every payment is asked for in pounds, the plan's price and XPay's fee on it (WithFee; the user, 2026-12-17): XPay pays out pounds
// only, and a payment taken in dollars would stay in the balance there. An account abroad sees dollars on our pages and, next to them, the
// pounds its card is charged.
//   1. the owner presses «ادفع بالكارت»: PlansHandler works the request out as always, keeps it with Status 'paying' (nobody sees it
//      yet) and Start opens a Checkout Session for its amount; the browser goes to XPay's page
//   2. paid: XPay calls api/xpay-webhook.ashx (signed), and the owner comes back to dashboard?xpay=<session>, which asks once
//      (Check). Whichever comes first takes the request ('paying' -> 'pending', with the payment's number) and approves it the way the
//      admin does (SuperAdminHandler.Decide), so the plan starts by itself
//   3. never paid: the next request, or the session's end, puts it away ('dropped'). A payment that still lands on it counts
// Only a session we opened, read from XPay (or signed by them), paid in full in its own currency, starts anything.
// web.config: XPaySecret (sk_test_… / sk_live_…) and XPayHookSecret (whsec_…). Without the first, nothing about cards shows anywhere.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using System.Web.Script.Serialization;

namespace RiwaqChat
{
    public static class XPay
    {
        public const string Method = "كارت (XPay)";
        const string Version = "2026-12-10";
        static string Secret { get { return Web.Setting("XPaySecret"); } }
        static string Base { get { return (Web.Setting("XPayBase") ?? "https://api.xpay.app").TrimEnd('/'); } }
        public static bool On { get { return !string.IsNullOrEmpty(Secret); } }
        static bool Live { get { return (Secret ?? "").StartsWith("sk_live_", StringComparison.Ordinal); } }
        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(20) };

        const string Schema = @"
IF COL_LENGTH('dbo.PlanRequests', 'XpSession') IS NULL
  ALTER TABLE dbo.PlanRequests ADD XpSession NVARCHAR(100) NULL, PayCur CHAR(3) NULL, PayAmount DECIMAL(12,2) NULL, XpPaidAt DATETIME2 NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_PlanRequests_XpSession' AND object_id = OBJECT_ID('dbo.PlanRequests'))
  EXEC sp_executesql N'CREATE UNIQUE INDEX UX_PlanRequests_XpSession ON dbo.PlanRequests(XpSession) WHERE XpSession IS NOT NULL;';";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        // the requests nobody has paid yet, or ever will: not in any list
        public const string Hidden = "('paying','dropped')";

        class Answer { public int Status; public Dictionary<string, object> Body; public string Code, Message; public bool Ok { get { return Status >= 200 && Status < 300 && Body != null; } } }

        static Answer Call(HttpMethod m, string path, object body, string idem)
        {
            return Task.Run(async () =>
            {
                var a = new Answer();
                try
                {
                    using (var q = new HttpRequestMessage(m, Base + path))
                    {
                        q.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Secret);
                        q.Headers.TryAddWithoutValidation("X-API-Version", Version);
                        if (idem != null) q.Headers.TryAddWithoutValidation("Idempotency-Key", idem);
                        if (body != null) q.Content = new StringContent(new JavaScriptSerializer().Serialize(body), Encoding.UTF8, "application/json");
                        using (var r = await Http.SendAsync(q).ConfigureAwait(false))
                        {
                            a.Status = (int)r.StatusCode;
                            a.Body = Parse(await r.Content.ReadAsStringAsync().ConfigureAwait(false));
                            var e = Sub(a.Body, "error"); a.Code = Text(e, "code"); a.Message = Text(e, "message");
                        }
                    }
                }
                catch (Exception ex) { a.Message = ex.GetBaseException().Message; }
                return a;
            }).GetAwaiter().GetResult();
        }
        static Dictionary<string, object> Parse(string t) { try { return new JavaScriptSerializer { MaxJsonLength = 4000000 }.DeserializeObject(t) as Dictionary<string, object>; } catch (Exception) { return null; } }
        static Dictionary<string, object> Sub(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) ? v as Dictionary<string, object> : null; }
        static string Text(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }

        // XPay's own fee on top of the price (the user, 2026-12-17), so what reaches us after it is the plan's price: (price + 2.50) / (1 - 2.75%),
        // up to a whole pound. The rates are XPay's answer that day, VAT included: 2.5% + 2.50 an Egyptian card, 2.75% + 2.50 a Gulf one.
        // Abroad the card is the only way to pay, so it's simply the price there. In Egypt it would be a fee for choosing the card over a
        // transfer, and XPay's docs say passing the fee on needs their approval: off until web.config has XPayFeeEgypt=1.
        // The request and the subscription keep the plan's price (AmountEgp, PaidEgp); PayAmount is what the card paid.
        public static decimal FeePct(bool foreign)
        {
            if (!foreign && Web.Setting("XPayFeeEgypt") != "1") return 0;
            decimal v; return decimal.TryParse(Web.Setting(foreign ? "XPayFeePctAbroad" : "XPayFeePctLocal"), NumberStyles.Number, CultureInfo.InvariantCulture, out v) && v >= 0 && v < 20 ? v : foreign ? 2.75m : 2.5m;
        }
        public const decimal FeeFixed = 2.5m;
        public static decimal WithFee(decimal egp, bool foreign)
        {
            decimal p = FeePct(foreign); return egp <= 0 || p <= 0 ? egp : Math.Ceiling((egp + FeeFixed) / (1 - p / 100));
        }

        // ---------- 1. open the page ----------
        // requestId: kept just now with Status 'paying'. Returns XPay's page, or null with the reason (the request is put away then)
        public static string Start(SqlConnection c, HttpRequest req, StoreInfo s, int requestId, string title, decimal egp, out string why)
        {
            const string cur = "EGP"; bool abroad = Money.Foreign(c, s); decimal amount = WithFee(egp, abroad); why = null;
            string back = req.Url.GetLeftPart(UriPartial.Authority) + "/dashboard.html?xpay=";
            if (Live) back = back.Replace("http://", "https://");
            var body = new Dictionary<string, object> {
                { "uiMode", "hosted" }, { "currency", cur }, { "locale", "ar" }, { "expiresAfterMinutes", 60 },
                { "afterCompletion", new Dictionary<string, object> { { "type", "redirect" }, { "redirect", new Dictionary<string, object> { { "url", back + "{CHECKOUT_SESSION_ID}" } } } } },
                { "lineItems", new object[] { new Dictionary<string, object> { { "quantity", 1 }, { "priceData", new Dictionary<string, object> {
                    { "currency", cur }, { "unitAmount", (long)Math.Round(amount * 100m) }, { "productData", new Dictionary<string, object> { { "name", title } } } } } } } },
                { "metadata", new Dictionary<string, object> { { "request", requestId.ToString(CultureInfo.InvariantCulture) }, { "store", s.Id.ToString(CultureInfo.InvariantCulture) } } } };
            // a page in pounds offers Fawry and ValU too: nothing a customer abroad can use. Apple Pay only where the account has it on
            if (abroad) body["paymentMethodTypes"] = new[] { "card", "apple_pay" };
            var a = Call(HttpMethod.Post, "/checkout/sessions", body, "sb-req-" + requestId + "-" + Guid.NewGuid().ToString("N"));
            if (!a.Ok && a.Status == 400 && body.ContainsKey("paymentMethodTypes")) { body["paymentMethodTypes"] = new[] { "card" }; a = Call(HttpMethod.Post, "/checkout/sessions", body, "sb-req-" + requestId + "-" + Guid.NewGuid().ToString("N")); }
            string id = Text(a.Body, "id"), url = Text(a.Body, "url");
            if (!a.Ok || id.Length == 0 || !url.StartsWith("https://", StringComparison.Ordinal))
            {
                Log.Error(new Exception("XPay session: " + a.Status + " " + a.Code + " " + a.Message));
                Drop(c, requestId);
                why = "صفحة الدفع مافتحتش دلوقتي. جرّب تاني بعد شوية، ولو فضلت كده كلّمنا على الواتساب.";
                return null;
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.PlanRequests SET XpSession=@x, PayCur=@cur, PayAmount=@amt WHERE Id=@id", "@x", id, "@cur", cur, "@amt", amount, "@id", requestId)) cmd.ExecuteNonQuery();
            return url;
        }

        static void Drop(SqlConnection c, int requestId)
        {
            int n;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.PlanRequests SET Status='dropped', DecidedAt=SYSUTCDATETIME() WHERE Id=@id AND Status='paying'", "@id", requestId)) n = cmd.ExecuteNonQuery();
            if (n > 0) Referral.Release(c, requestId);   // its invite months go back
        }

        // the store starts another request: the payment page it left open is closed at XPay too, so it can't be paid twice. When XPay says the
        // old one was paid meanwhile, that payment counts and nothing new is opened (true)
        public static bool PutAway(SqlConnection c, StoreInfo s)
        {
            var open = new List<Tuple<int, string>>();
            using (var cmd = Db.Cmd(c, "SELECT Id, XpSession FROM dbo.PlanRequests WHERE StoreId=@s AND Status='paying'", "@s", s.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) open.Add(Tuple.Create((int)r[0], r[1] as string));
            foreach (var o in open)
            {
                if (On && !string.IsNullOrEmpty(o.Item2))
                {
                    var a = Call(HttpMethod.Post, "/checkout/sessions/" + Uri.EscapeDataString(o.Item2) + "/expire", new Dictionary<string, object>(), null);
                    if (!a.Ok && Check(c, s.Id, o.Item2) == "paid") return true;
                }
                Drop(c, o.Item1);
            }
            return false;
        }

        // ---------- 2. paid ----------
        // the owner is back from XPay's page: read the session once. "paid" (the plan is on), "review" (paid, and waiting for the admin), "wait", "expired", "" = not ours
        public static string Check(SqlConnection c, int storeId, string session)
        {
            if (string.IsNullOrEmpty(session) || session.Length > 100) return "";
            string status = null;
            using (var cmd = Db.Cmd(c, "SELECT Status FROM dbo.PlanRequests WHERE XpSession=@x AND StoreId=@s", "@x", session, "@s", storeId)) status = cmd.ExecuteScalar() as string;
            if (status == null) return "";
            if (status == "approved") return "paid";
            if (status == "pending") return "review";
            if (!On) return "wait";
            var a = Call(HttpMethod.Get, "/checkout/sessions/" + Uri.EscapeDataString(session), null, null);
            return a.Ok ? Settle(c, a.Body) : "wait";
        }

        // a Checkout Session as XPay tells it: starts what it paid for, once
        static string Settle(SqlConnection c, Dictionary<string, object> x)
        {
            string id = Text(x, "id"), status = Text(x, "status"), paid = Text(x, "paymentStatus");
            int reqId = 0, storeId = 0; string st = null, cur = null; decimal amount = 0;
            using (var cmd = Db.Cmd(c, "SELECT Id, StoreId, Status, PayCur, PayAmount FROM dbo.PlanRequests WHERE XpSession=@x", "@x", id))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { reqId = (int)r[0]; storeId = (int)r[1]; st = (string)r[2]; cur = r[3] as string; amount = r[4] is decimal ? (decimal)r[4] : 0; }
            if (reqId == 0) return "";
            if (st == "approved") return "paid";
            if (st != "paying" && st != "dropped") return "review";
            if (paid != "paid") { if (status == "expired") { Drop(c, reqId); return "expired"; } return "wait"; }
            long total; long.TryParse(Text(x, "amountTotal"), NumberStyles.Integer, CultureInfo.InvariantCulture, out total);
            bool live = Text(x, "livemode").Equals("True", StringComparison.OrdinalIgnoreCase);
            if (total != (long)Math.Round(amount * 100m) || !string.Equals(Text(x, "currency"), cur, StringComparison.OrdinalIgnoreCase) || live != Live)
            { Log.Error(new Exception("XPay " + id + ": paid " + total + " " + Text(x, "currency") + " live=" + live + ", asked " + amount + " " + cur)); return "wait"; }
            string pi = Text(Sub(x, "paymentIntent"), "id"); if (pi.Length == 0) pi = Text(x, "paymentIntentId");
            // one of the webhook and the return page takes it; a crash after this line leaves it waiting for the admin, with its payment number
            int n;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.PlanRequests SET Status='pending', DecidedAt=NULL, XpPaidAt=SYSUTCDATETIME(), PaymentRef=@pi WHERE Id=@id AND Status IN ('paying','dropped')",
                "@pi", pi.Length > 0 ? pi : id, "@id", reqId)) n = cmd.ExecuteNonQuery();
            if (n == 0) { System.Threading.Thread.Sleep(1500); return StatusOf(c, reqId) == "approved" ? "paid" : "review"; }
            var d = SuperAdminHandler.Decide(c, new Dictionary<string, object> { { "id", reqId } }, true);
            if (!d.Ok) Log.Error(new Exception("XPay " + id + ": request " + reqId + " is paid but not started: " + d.Code + " " + d.Message));
            return d.Ok ? "paid" : "review";
        }
        static string StatusOf(SqlConnection c, int id) { using (var cmd = Db.Cmd(c, "SELECT Status FROM dbo.PlanRequests WHERE Id=@id", "@id", id)) return cmd.ExecuteScalar() as string; }

        // ---------- the webhook ----------
        // XPay-Signature: t=<unix seconds>,v1=<hex HMAC-SHA256 of "t.body" with the endpoint's secret>; older than 5 minutes is refused
        public static bool Signed(string raw, string header, string secret, DateTime nowUtc)
        {
            if (string.IsNullOrEmpty(header) || string.IsNullOrEmpty(secret)) return false;
            string t = null, v1 = null;
            foreach (var part in header.Split(',')) { int i = part.IndexOf('='); if (i < 0) continue; var k = part.Substring(0, i).Trim(); if (k == "t") t = part.Substring(i + 1).Trim(); else if (k == "v1") v1 = part.Substring(i + 1).Trim(); }
            long at; if (v1 == null || !long.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out at)) return false;
            if (Math.Abs((nowUtc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds - at) > 300) return false;
            byte[] h; using (var m = new HMACSHA256(Encoding.UTF8.GetBytes(secret))) h = m.ComputeHash(Encoding.UTF8.GetBytes(t + "." + raw));
            var mine = string.Concat(h.Select(b => b.ToString("x2"))); v1 = v1.ToLowerInvariant();
            if (mine.Length != v1.Length) return false;
            int diff = 0; for (int i = 0; i < mine.Length; i++) diff |= mine[i] ^ v1[i];
            return diff == 0;
        }

        public static void Event(SqlConnection c, string raw)
        {
            var e = Parse(raw); string type = Text(e, "type");
            if (!type.StartsWith("checkout.session.", StringComparison.Ordinal)) return;
            var x = Sub(Sub(e, "data"), "object"); if (x != null && Text(x, "id").Length > 0) Settle(c, x);
        }
    }

    // api/xpay-webhook.ashx  from XPay only
    public class XPayWebhookHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; res.Cache.SetCacheability(HttpCacheability.NoCache);
            var secret = Web.Setting("XPayHookSecret");
            if (req.HttpMethod != "POST" || !XPay.On || string.IsNullOrEmpty(secret)) { Web.Error(res, 404, "not_found"); return; }
            if (req.ContentLength > 1000000) { Web.Error(res, 413, "too_big"); return; }
            string raw; using (var r = new StreamReader(req.InputStream, new UTF8Encoding(false))) raw = r.ReadToEnd();
            if (!XPay.Signed(raw, req.Headers["XPay-Signature"], secret, DateTime.UtcNow)) { Web.Error(res, 400, "bad_signature"); return; }
            try { using (var c = Db.Open()) XPay.Event(c, raw); Web.Json(res, 200, new { ok = true }); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error"); }   // XPay sends it again
        }
    }
}
