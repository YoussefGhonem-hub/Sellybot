// A plan paid for in Zid (the user, 2026-12-31, after Zid refused the app on 2026-12-20: it must have plans billed through Zid, and a
// merchant must not need another paid subscription with us). The same three plans as in Salla (129 / 159 / 199 SAR a month before VAT,
// a 7-day free trial); the merchant pays Zid, and Zid tells us in its app events, sent to api/zid-market.ashx for every store:
//   app.market.subscription.active / renew / upgrade : the store gets that plan here until the end Zid says (and a day, so a renewal has time)
//   app.market.subscription.warning                  : nothing (Zid reminds the merchant itself)
//   app.market.subscription.suspended / expired      : the plan ends (it ended already, a day after its end: this only makes sure)
//   app.market.subscription.refunded                 : the plan ends now
//   app.market.application.uninstall                 : the tokens are dead; what is paid for stays until its end
// Zid's events carry no subscription id and no trial end: a trial ("Free Trial", nothing paid yet) is TrialDays from its start, and a
// late copy of an old message is known by its start date. They may come before the shop is linked to an account: kept in dbo.ZidSubs
// (a row a shop) and given at the linking (Link). The same rules as Salla's (SallaPlan.cs):
//  * Which plan: by its name (Arabic or English), else by its price. "ZidPlans" (AppSettings) = "price:plan id,…" in riyals without VAT;
//    Zid's amount_paid has the VAT in it. One we don't know gets the lowest plan and the admin hears about it: the merchant did pay.
//  * Days already paid for on Sellybot aren't lost: they are added after Zid's end (Bonus).
//  * Nothing paid (the trial, a development store): 7 days in all for an account, and no money in the books.
//  * In the books: our share ("ZidShare", 70% until Zid's payout says otherwise) in pounds.
//  * While Zid renews it, «باقتي» doesn't sell a plan and nobody is told to renew.
// The events carry no signature: the webhook group sends our own header X-Sellybot-Key, compared with AppSettings "ZidMarketKey".
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static partial class Zid
    {
        public const string PayMethod = "Zid", MarketPath = "/api/zid-market.ashx";
        const string DefaultPlans = "129:1,159:2,199:3";
        const int DemoDays = 7, TrialDays = 7;
        const decimal Vat = 1.15m;
        static readonly TimeSpan Grace = TimeSpan.FromDays(1);
        public static readonly string[] MarketEvents = { "app.market.subscription.active", "app.market.subscription.renew", "app.market.subscription.upgrade",
            "app.market.subscription.warning", "app.market.subscription.suspended", "app.market.subscription.expired", "app.market.subscription.refunded",
            "app.market.application.install", "app.market.application.uninstall" };

        class Sub
        {
            public long Shop, SubId; public int? StoreId; public int PlanId; public decimal Price; public string State = ""; public bool Live;
            public DateTime Start, End; public double Bonus; public DateTime? SetEnd, PaidTo; public int PaidPlan;
        }
        static DateTime Utc(object v) { return DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc); }
        static Sub ReadSub(SqlConnection c, string where, object v)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 * FROM dbo.ZidSubs WHERE " + where + " ORDER BY EndsAt DESC", "@v", v))
            using (var r = cmd.ExecuteReader())
                return !r.Read() ? null : new Sub { Shop = (long)r["Shop"], SubId = (long)r["SubId"], StoreId = r["StoreId"] as int?, PlanId = (int)r["PlanId"], Price = (decimal)r["Price"],
                    State = (string)r["State"], Live = (bool)r["Live"], Start = Utc(r["StartsAt"]), End = Utc(r["EndsAt"]), Bonus = (double)r["Bonus"],
                    SetEnd = r["SetEnd"] is DateTime ? Utc(r["SetEnd"]) : (DateTime?)null, PaidTo = r["PaidTo"] is DateTime ? Utc(r["PaidTo"]) : (DateTime?)null, PaidPlan = (int)r["PaidPlan"] };
        }
        static void SaveSub(SqlConnection c, Sub x)
        {
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.ZidSubs SET SubId=@i, StoreId=@s, PlanId=@p, Price=@m, State=@st, Live=@l, StartsAt=@a, EndsAt=@e, Bonus=@b, SetEnd=@se, PaidTo=@pt, PaidPlan=@pp, At=SYSUTCDATETIME() WHERE Shop=@z;
                IF @@ROWCOUNT=0 INSERT INTO dbo.ZidSubs(Shop, SubId, StoreId, PlanId, Price, State, Live, StartsAt, EndsAt, Bonus, SetEnd, PaidTo, PaidPlan) VALUES(@z, @i, @s, @p, @m, @st, @l, @a, @e, @b, @se, @pt, @pp);",
                "@z", x.Shop, "@i", x.SubId, "@s", (object)x.StoreId ?? DBNull.Value, "@p", x.PlanId, "@m", x.Price, "@st", x.State, "@l", x.Live, "@a", x.Start, "@e", x.End,
                "@b", x.Bonus, "@se", (object)x.SetEnd ?? DBNull.Value, "@pt", (object)x.PaidTo ?? DBNull.Value, "@pp", x.PaidPlan)) cmd.ExecuteNonQuery();
        }

        // one message at a time for a shop: Zid may send them together, and again when an answer is slow
        static void Alone(SqlConnection c, long shop, Action act)
        {
            string name = "zid-sub-" + shop;
            using (var cmd = Db.Cmd(c, "DECLARE @r INT; EXEC @r = sp_getapplock @Resource=@n, @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=20000; SELECT @r;", "@n", name))
            { cmd.CommandTimeout = 30; if (Convert.ToInt32(cmd.ExecuteScalar()) < 0) throw new ZidException("busy: " + name, 503); }   // a 500: Zid sends it again
            try { act(); }
            finally { try { using (var cmd = Db.Cmd(c, "EXEC sp_releaseapplock @Resource=@n, @LockOwner='Session'", "@n", name)) cmd.ExecuteNonQuery(); } catch (Exception ex) { Log.Error(ex); } }
        }

        // ISO 8601, or "YYYY-MM-DD HH:MM:SS" (Zid sends both), in UTC
        static DateTime? Day(string s)
        {
            DateTime d;
            return !string.IsNullOrWhiteSpace(s) && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out d) && d.Year > 2000 ? d : (DateTime?)null;
        }

        // the plan he pays for: null = we can't tell
        static PlanInfo PlanOf(SqlConnection c, string name, out PlanInfo lowest, params decimal?[] prices)
        {
            var map = new Dictionary<decimal, int>();
            foreach (var x in (Billing.Get(c, "ZidPlans") ?? DefaultPlans).Split(','))
            {
                var k = x.Split(':'); decimal m; int id;
                if (k.Length == 2 && decimal.TryParse(k[0].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out m) && int.TryParse(k[1].Trim(), out id)) map[m] = id;
            }
            var mine = map.Values.Distinct().Select(id => Billing.Plan(c, id)).Where(p => p != null).OrderBy(p => p.PriceEgp).ToList(); lowest = mine.FirstOrDefault();
            string n = Regex.Replace((name ?? "").ToLowerInvariant(), @"[ًٌٍَُِّْ]", "");
            if (n.Trim().Length > 0)
            {
                var hit = mine.FirstOrDefault(p => n.Contains(p.Name.Trim().ToLowerInvariant()));
                int at = n.Contains("professional") || n.Contains("pro") ? 2 : n.Contains("advanced") ? 1 : n.Contains("basic") || n.Contains("starter") ? 0 : -1;   // the English names, lowest first
                if (hit == null && at >= 0 && mine.Count == 3) hit = mine[at];
                if (hit != null) return hit;
            }
            int got;
            foreach (var m in prices)
            {
                if (!m.HasValue) continue;
                // the price with VAT, or without it; a halala off either way
                foreach (var kv in map) if (Math.Abs(kv.Key - m.Value) < 0.6m || Math.Abs(kv.Key * Vat - m.Value) < 0.6m) { got = kv.Value; var p = mine.FirstOrDefault(x => x.Id == got); if (p != null) return p; }
            }
            return null;
        }

        static int AppId(SqlConnection c) { int id; return int.TryParse(Billing.Get(c, "ZidAppId") ?? "", out id) && id > 0 ? id : 9431; }

        // api/zid-market.ashx: one of Zid's app events (its own flat JSON). false = not ours / not understood (answered 200 all the same)
        public static bool MarketEvent(SqlConnection c, JsonElement d)
        {
            if (d.ValueKind != JsonValueKind.Object) return false;
            string e = Str(d, "event_name") ?? ""; long shop; int app;
            if (!long.TryParse(Str(d, "store_id") ?? "", out shop) || shop <= 0) return false;
            if (int.TryParse(Str(d, "app_id") ?? "", out app) && app != AppId(c)) return false;   // another app's event sent here by mistake
            const string sub = "app.market.subscription.", appEv = "app.market.application.";
            if (e == appEv + "uninstall") { Uninstalled(c, shop); return true; }
            if (!e.StartsWith(sub, StringComparison.Ordinal)) return e.StartsWith(appEv, StringComparison.Ordinal);
            string what = e.Substring(sub.Length);
            if (what != "active" && what != "renew" && what != "upgrade" && what != "suspended" && what != "expired" && what != "refunded") return true;   // warning: Zid reminds him itself
            string type = Str(d, "plan_type") ?? "", plan = Str(d, "plan_name");
            decimal paid = Num(d, "amount_paid") ?? 0;
            DateTime? from = Day(Str(d, "start_date")), end = Day(Str(d, "end_date"));
            Alone(c, shop, () =>
            {
                var was = ReadSub(c, "Shop=@v", shop); var now = DateTime.UtcNow;
                if (what == "active" || what == "renew" || what == "upgrade")
                {
                    if (type.StartsWith("Free", StringComparison.Ordinal) && type != "Free Trial") return;   // a free plan: we have none
                    bool trial = type == "Free Trial" && paid <= 0 && what == "active";
                    var start = from ?? now; var till = trial ? start.AddDays(TrialDays) : end ?? start.AddMonths(1);
                    if (till <= start) till = start.AddMonths(1);
                    long subId = new DateTimeOffset(start).ToUnixTimeSeconds();
                    // a late copy of an old message: it may not bring back an older period, nor one that ended
                    if (was != null && ((subId < was.SubId && till <= was.End) || (subId == was.SubId && till <= was.End && was.State != "active"))) return;
                    PlanInfo lowest; var p = PlanOf(c, plan, out lowest, paid > 0 ? paid : (decimal?)null);
                    if (p == null)
                    {
                        p = lowest;
                        Log.Error(new Exception("Zid subscription of an unknown plan: \"" + Cut(plan ?? "", 60) + "\" " + paid + " SAR, shop " + shop));
                        string note = "⚠️ *اشتراك من Zid بباقة مش معروفة عندنا*\nمتجر Zid رقم " + shop + " دفع " + paid.ToString("0.##", CultureInfo.InvariantCulture) + " ريال" + (string.IsNullOrWhiteSpace(plan) ? "" : " في باقة «" + Cut(plan, 60) + "»")
                            + ". فتحناله أقل باقة لحد ما تراجعه. اتأكد إن أسعار الباقات على Zid زي المسجّلة عندنا.", idem = "sb-zid-plan-" + shop + "-" + subId;
                        HostingEnvironment.QueueBackgroundWorkItem(async ct => { try { await WaBridge.ToAdmin(note, idem); } catch (Exception ex) { Log.Error(ex); } });
                        if (p == null) return;
                    }
                    var x1 = was ?? new Sub { Shop = shop };
                    bool live = paid > 0 || (was != null && was.Live && was.State == "active" && !trial && was.End > now);   // a renewal that paid nothing new (an offer ended): as it was
                    if (was != null && was.State == "active" && !was.Live && live) x1.PaidTo = null;   // the trial became paid: given again
                    x1.SubId = subId; x1.PlanId = p.Id; x1.Price = paid > 0 ? Math.Round(paid / Vat, 2) : was != null && live ? was.Price : 0;
                    x1.State = "active"; x1.Live = live; x1.Start = start; x1.End = till;
                    SaveSub(c, x1); Give(c, shop); return;
                }
                if (was == null || was.State == "expired") return;
                if (what != "refunded" && end.HasValue && end.Value < was.End.AddDays(-1)) return;   // the period before the last renewal
                was.State = "expired";
                var s = was.StoreId.HasValue ? Db.StoreById(c, was.StoreId.Value) : null;
                // only the end we wrote ourselves is moved: whoever paid on Sellybot since keeps what he paid for
                if (s != null && was.SetEnd.HasValue && s.PlanEndsAt.HasValue && Math.Abs((s.PlanEndsAt.Value - was.SetEnd.Value).TotalMinutes) < 2)
                {
                    var stop = (what == "refunded" || was.End > now ? now : was.End).AddDays(was.Bonus); if (stop < now) stop = now;
                    if (stop < was.SetEnd.Value)
                    {
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET PlanEndsAt=@e WHERE Id=@s", "@e", stop, "@s", s.Id)) cmd.ExecuteNonQuery();
                        was.SetEnd = stop;
                    }
                }
                SaveSub(c, was);
            });
            return true;
        }

        // the app was removed in Zid: its tokens are revoked already, so the link is dead (the shop stays known: installing again comes
        // back to the same account). What is paid for stays until its end; Zid sends "expired" if it doesn't renew.
        static void Uninstalled(SqlConnection c, long shop)
        {
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.ZidLinks SET Auth=NULL, Token=NULL, Refresh=NULL WHERE Shop=@z;
                UPDATE dbo.Stores SET ZidStatus=@t WHERE Id IN (SELECT StoreId FROM dbo.ZidLinks WHERE Shop=@z)", "@z", shop, "@t", "⚠️ التطبيق اتشال من Zid. ثبّته تاني من متجر تطبيقات Zid عشان يرجع يشتغل.")) cmd.ExecuteNonQuery();
        }

        // the account this shop belongs to: its link, else the one its subscription went to last
        static int? StoreOf(SqlConnection c, long shop)
        {
            using (var cmd = Db.Cmd(c, "SELECT StoreId FROM dbo.ZidLinks WHERE Shop=@z", "@z", shop)) { var v = cmd.ExecuteScalar(); if (v is int) return (int)v; }
            using (var cmd = Db.Cmd(c, "SELECT StoreId FROM dbo.ZidSubs WHERE Shop=@z", "@z", shop)) { var v = cmd.ExecuteScalar(); return v is int ? (int)v : (int?)null; }
        }

        // what the shop has in Zid goes to the Sellybot account it's linked to (the one it was on, while it isn't). Safe to call again: nothing is given twice
        static void Give(SqlConnection c, long shop)
        {
            var x = ReadSub(c, "Shop=@v", shop); var now = DateTime.UtcNow;
            if (x == null || x.State == "expired" || x.End.Add(Grace) <= now) return;
            int? to; using (var cmd = Db.Cmd(c, "SELECT StoreId FROM dbo.ZidLinks WHERE Shop=@z", "@z", shop)) { var v = cmd.ExecuteScalar(); to = v is int ? (int)v : x.StoreId; }
            var s = to.HasValue ? Db.StoreById(c, to.Value) : null;
            if (s == null || s.IsAdmin || s.Slug == SiteBot.Slug) return;
            bool moved = x.StoreId.HasValue && x.StoreId.Value != s.Id;
            var p = Billing.Plan(c, x.PlanId); if (p == null) return;
            if (moved)
            {
                // the same payment can't run two accounts: the plan leaves the old one
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET PlanEndsAt=@e WHERE Id=@s AND ABS(DATEDIFF(MINUTE, PlanEndsAt, @was)) < 2", "@e", now.AddDays(x.Bonus), "@s", x.StoreId.Value, "@was", (object)x.SetEnd ?? DBNull.Value)) cmd.ExecuteNonQuery();
                x.SetEnd = null; x.Bonus = 0;
            }
            else if (x.StoreId == s.Id && x.PaidTo == x.End && x.PaidPlan == x.PlanId) return;

            var end = x.End; string method = x.Live ? PayMethod : PayMethod + " (تجريبي)";
            if (!x.Live)
            {
                DateTime first = now;
                using (var cmd = Db.Cmd(c, "SELECT MIN(StartsAt) FROM dbo.Subscriptions WHERE StoreId=@s AND PaymentMethod=@m", "@s", s.Id, "@m", method)) { var v = cmd.ExecuteScalar(); if (v is DateTime) first = Utc(v); }
                if (end > first.AddDays(DemoDays)) end = first.AddDays(DemoDays);
                if (end <= now) { x.StoreId = s.Id; SaveSub(c, x); return; }
            }
            // days he has from elsewhere: what's left of a plan paid on Sellybot (worth the same money on this one), and what was added since
            bool running = Billing.Running(s); var cur = s.PlanId.HasValue ? Billing.Plan(c, s.PlanId.Value) : null;
            decimal daily = Billing.FinalPrice(p) / Math.Max(1, p.DurationDays);
            Func<PlanInfo, double, double> worth = (o, days) => o == null || daily <= 0 ? days : Math.Min(days * 2, days * (double)(Billing.FinalPrice(o) / Math.Max(1, o.DurationDays) / daily));
            double left = !running ? 0 : x.SetEnd.HasValue && x.SetEnd.Value > now ? Math.Max(0, (s.PlanEndsAt.Value - x.SetEnd.Value).TotalDays) : (s.PlanEndsAt.Value - now).TotalDays;
            if (x.SetEnd.HasValue && x.PaidTo.HasValue && x.Start > x.PaidTo.Value) x.Bonus = Math.Max(0, x.Bonus - (x.Start - x.PaidTo.Value).TotalDays);   // used while Zid's had stopped
            if (left > 0.01) x.Bonus += worth(cur, left);
            if (running && s.NextPlanId.HasValue) x.Bonus += worth(Billing.Plan(c, s.NextPlanId.Value), s.NextDays);

            string what = !running || cur == null ? "new" : cur.Id == p.Id ? "renew" : Billing.FinalPrice(p) > Billing.FinalPrice(cur) ? "upgrade" : "new";
            var set = end.Add(x.Live ? Grace : TimeSpan.Zero).AddDays(x.Bonus);
            decimal share; if (!decimal.TryParse(Billing.Get(c, "ZidShare") ?? "", NumberStyles.Number, CultureInfo.InvariantCulture, out share) || share <= 0 || share > 100) share = 70;
            decimal paid = x.Live && !moved && x.PaidTo != x.End ? Math.Round(x.Price * share / 100m * Billing.UsdRate(c) / 3.75m, 0) : 0;
            string notes = "اشتراك من Zid، " + x.Price.ToString("0.##", CultureInfo.InvariantCulture) + " ريال من غير الضريبة" + (moved ? "، اتنقل من حساب تاني" : paid > 0 ? "، نصيبنا " + share.ToString("0.##", CultureInfo.InvariantCulture) + "%" : x.Live ? "" : "، فترة التجربة");
            int subRow = Billing.PaidElsewhere(c, s, p, x.Start < now ? x.Start : now, end, set, paid, method, notes);
            x.StoreId = s.Id; x.SetEnd = set; x.PaidTo = x.End; x.PaidPlan = p.Id; SaveSub(c, x);
            // the plan is given and kept: what comes after it must not make Zid send the message again
            try { Billing.AfterPlanPayment(c, s, p, null, now); if (paid > 0) Referral.Paid(c, s.Id, paid); } catch (Exception ex) { Log.Error(ex); }
            PlanTell.Recorded(c, s.Id, subRow, what);
        }

        // the shop has something running in Zid (paid, or its trial)
        static bool HasSub(SqlConnection c, long shop) { var x = ReadSub(c, "Shop=@v", shop); return x != null && x.State != "expired" && x.End > DateTime.UtcNow; }

        // the account's plan is the one paid in Zid
        static Sub Paying(SqlConnection c, StoreInfo s)
        {
            if (s == null || !s.PlanId.HasValue) return null;
            var x = ReadSub(c, "StoreId=@v AND SetEnd IS NOT NULL", s.Id);
            return x != null && s.PlanId.Value == x.PaidPlan && s.PlanEndsAt.HasValue && s.PlanEndsAt.Value <= x.SetEnd.Value.AddMinutes(2) ? x : null;
        }
        // {renews, endsAt, price, via} for «باقتي», else null
        public static Dictionary<string, object> PlanJson(SqlConnection c, StoreInfo s)
        {
            var x = Paying(c, s); if (x == null) return null;
            return new Dictionary<string, object> { { "renews", Renews(x) }, { "endsAt", x.End.ToString("o") }, { "price", x.Price }, { "via", "Zid" } };
        }
        static bool Renews(Sub x) { return x.State == "active" && x.End.Add(Grace) > DateTime.UtcNow; }
        public static bool RenewsIt(SqlConnection c, StoreInfo s) { var x = Paying(c, s); return x != null && Renews(x); }
        public static bool PaidThere(SqlConnection c, StoreInfo s) { return Paying(c, s) != null; }
        // for the reminders' queries over many stores (s = dbo.Stores): its plan renews by itself in Zid
        public const string RenewsSql = "EXISTS (SELECT 1 FROM dbo.ZidSubs zq WHERE zq.StoreId=s.Id AND zq.State='active' AND zq.PaidPlan=s.PlanId AND DATEADD(DAY, 1, zq.EndsAt) > SYSUTCDATETIME())";
        public const string RenewThere = "اشتراكك بيتدفع من Zid. تجديده وتغييره وإلغاؤه من صفحة تطبيق Sellybot في لوحة متجرك على Zid.";

        // the store's subscription read from Zid itself (GET market/app/subscription), right after linking: the events may come later than
        // the merchant. Fed to MarketEvent as the event it stands for; nothing happens when the scope is missing or Zid is down.
        public static async System.Threading.Tasks.Task PullSub(int storeId)
        {
            try
            {
                var root = await Call(storeId, System.Net.Http.HttpMethod.Get, "/market/app/subscription", null, "ar");
                var x = Prop(root, "subscription"); if (x.ValueKind != JsonValueKind.Object) return;
                string st = Str(x, "subscription_status") ?? "";
                if (st != "active" && st != "renew" && st != "upgrade") return;
                var k = Load(storeId); if (k == null) return;
                var d = new Dictionary<string, object> { { "event_name", "app.market.subscription.active" }, { "store_id", k.Shop }, { "plan_name", Str(x, "plan_name") },
                    { "plan_type", "Paid" }, { "start_date", Str(x, "start_date") }, { "end_date", Str(x, "end_date") }, { "amount_paid", 0 } };
                using (var c = Db.Open())
                {
                    var was = ReadSub(c, "Shop=@v", k.Shop);
                    if (was != null && was.State == "active" && was.End > DateTime.UtcNow) { Alone(c, k.Shop, () => Give(c, k.Shop)); return; }   // the events got here first
                    // nothing paid is known from this answer (no amount): a period with no event yet counts as the trial until Zid's event says it was paid
                    d["plan_type"] = "Free Trial";
                    using (var doc = JsonDocument.Parse(JsonSerializer.Serialize(d))) MarketEvent(c, doc.RootElement.Clone());
                }
            }
            catch (ZidException ex) { if (ex.Status != 403 && ex.Status != 401) Log.Error(ex); }
            catch (Exception ex) { Log.Error(ex); }
        }
    }

    // api/zid-market.ashx — Zid's app events for every store (the Webhooks tab of the app in the Partner Dashboard)
    public class ZidMarketHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (req.HttpMethod != "POST") { res.StatusCode = 405; return; }
            try
            {
                using (var c = Db.Open())
                {
                    string key = Billing.Get(c, "ZidMarketKey") ?? "", got = req.Headers["X-Sellybot-Key"] ?? "";
                    // a 401 is not sent again by Zid: a wrong key is ours to fix, and the event can be replayed from the dashboard
                    if (key.Length < 24 || !Secrets.Same(System.Text.Encoding.UTF8.GetBytes(key), System.Text.Encoding.UTF8.GetBytes(got))) { res.StatusCode = 401; return; }
                    if (!Web.Allow("zid-market", 3000, TimeSpan.FromHours(1))) { res.StatusCode = 429; return; }
                    if (req.ContentLength > 256 * 1024) { res.StatusCode = 413; return; }
                    JsonElement root;
                    try { using (var ms = new System.IO.MemoryStream()) { req.InputStream.CopyTo(ms); using (var d = JsonDocument.Parse(ms.ToArray())) root = d.RootElement.Clone(); } }
                    catch (JsonException) { res.StatusCode = 400; return; }
                    Zid.MarketEvent(c, root);
                    res.StatusCode = 200;
                }
            }
            catch (Exception ex) { Log.Error(ex); res.StatusCode = 500; }   // Zid tries again (1, 5, 15 and 60 minutes)
        }
    }
}
