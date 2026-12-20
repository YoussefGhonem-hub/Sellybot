// A plan paid for in Salla (the user, 2026-12-20): the app's price is set in Salla Partners, the merchant pays Salla every month, and Salla
// tells us in the app's own messages (api/salla-webhook.ashx):
//   app.subscription.started / renewed : the store gets that plan here until the end Salla says (and a day, so a renewal has time to come)
//   app.subscription.canceled          : nothing is taken away, the month is paid for
//   app.subscription.expired           : the plan ends
//   app.trial.started                  : the free trial runs at least as long as Salla's
// They may come before the owner links the account with his code: kept in dbo.SallaSubs (a row a shop) and given at the linking (Claim).
//  * Which plan: by its name (Salla may leave it empty), else by its price. "SallaPlans" (AppSettings) = "price:plan id,…" in riyals without
//    VAT. One we don't know gets the lowest plan and the admin hears about it: the merchant did pay.
//  * Days already paid for on Sellybot aren't lost: they are added after Salla's end (Bonus).
//  * A demo / development store pays nothing real: 7 days in all for an account, and no money in the books.
//  * In the books: our share ("SallaShare", 70% until Salla says otherwise) in pounds.
//  * While Salla renews it, «باقتي» doesn't sell a plan (PlansHandler) and nobody is told to renew (PlanTell, StoreEvents).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static partial class Salla
    {
        public const string PayMethod = "سلة";
        const string DefaultPlans = "129:1,159:2,199:3";
        const int DemoDays = 7, TrialMax = 14;
        static readonly TimeSpan Grace = TimeSpan.FromDays(1);

        class Sub
        {
            public long Shop, SubId; public int? StoreId; public int PlanId; public decimal Price; public string State = ""; public bool Live;
            public DateTime Start, End; public double Bonus; public DateTime? SetEnd, PaidTo; public int PaidPlan;
        }
        static DateTime Utc(object v) { return DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc); }
        static Sub ReadSub(SqlConnection c, string where, object v)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 * FROM dbo.SallaSubs WHERE " + where + " ORDER BY EndsAt DESC", "@v", v))
            using (var r = cmd.ExecuteReader())
                return !r.Read() ? null : new Sub { Shop = (long)r["Shop"], SubId = (long)r["SubId"], StoreId = r["StoreId"] as int?, PlanId = (int)r["PlanId"], Price = (decimal)r["Price"],
                    State = (string)r["State"], Live = (bool)r["Live"], Start = Utc(r["StartsAt"]), End = Utc(r["EndsAt"]), Bonus = (double)r["Bonus"],
                    SetEnd = r["SetEnd"] is DateTime ? Utc(r["SetEnd"]) : (DateTime?)null, PaidTo = r["PaidTo"] is DateTime ? Utc(r["PaidTo"]) : (DateTime?)null, PaidPlan = (int)r["PaidPlan"] };
        }
        static void SaveSub(SqlConnection c, Sub x)
        {
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.SallaSubs SET SubId=@i, StoreId=@s, PlanId=@p, Price=@m, State=@st, Live=@l, StartsAt=@a, EndsAt=@e, Bonus=@b, SetEnd=@se, PaidTo=@pt, PaidPlan=@pp, At=SYSUTCDATETIME() WHERE Shop=@z;
                IF @@ROWCOUNT=0 INSERT INTO dbo.SallaSubs(Shop, SubId, StoreId, PlanId, Price, State, Live, StartsAt, EndsAt, Bonus, SetEnd, PaidTo, PaidPlan) VALUES(@z, @i, @s, @p, @m, @st, @l, @a, @e, @b, @se, @pt, @pp);",
                "@z", x.Shop, "@i", x.SubId, "@s", (object)x.StoreId ?? DBNull.Value, "@p", x.PlanId, "@m", x.Price, "@st", x.State, "@l", x.Live, "@a", x.Start, "@e", x.End,
                "@b", x.Bonus, "@se", (object)x.SetEnd ?? DBNull.Value, "@pt", (object)x.PaidTo ?? DBNull.Value, "@pp", x.PaidPlan)) cmd.ExecuteNonQuery();
        }

        // one message at a time for a shop: Salla sends them together, and again when an answer is slow
        static void Alone(SqlConnection c, long shop, Action act)
        {
            string name = "salla-sub-" + shop;
            using (var cmd = Db.Cmd(c, "DECLARE @r INT; EXEC @r = sp_getapplock @Resource=@n, @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=20000; SELECT @r;", "@n", name))
            { cmd.CommandTimeout = 30; if (Convert.ToInt32(cmd.ExecuteScalar()) < 0) throw new SallaException("busy: " + name); }   // a 500: Salla sends it again
            try { act(); }
            finally { try { using (var cmd = Db.Cmd(c, "EXEC sp_releaseapplock @Resource=@n, @LockOwner='Session'", "@n", name)) cmd.ExecuteNonQuery(); } catch (Exception ex) { Log.Error(ex); } }
        }

        static DateTime? Day(string s)
        {
            DateTime d;
            return !string.IsNullOrWhiteSpace(s) && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out d) && d.Year > 2000 ? d : (DateTime?)null;
        }

        // the plan he pays for: null = we can't tell
        static PlanInfo PlanOf(SqlConnection c, string name, out PlanInfo lowest, params decimal?[] prices)
        {
            var map = new Dictionary<decimal, int>();
            foreach (var x in (Billing.Get(c, "SallaPlans") ?? DefaultPlans).Split(','))
            {
                var k = x.Split(':'); decimal m; int id;
                if (k.Length == 2 && decimal.TryParse(k[0].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out m) && int.TryParse(k[1].Trim(), out id)) map[m] = id;
            }
            var mine = map.Values.Distinct().Select(id => Billing.Plan(c, id)).Where(p => p != null).OrderBy(p => p.PriceEgp).ToList(); lowest = mine.FirstOrDefault();
            string n = Regex.Replace((name ?? "").ToLowerInvariant(), @"[ًٌٍَُِّْ]", "");
            if (n.Trim().Length > 0)
            {
                var hit = mine.FirstOrDefault(p => n.Contains(p.Name.Trim().ToLowerInvariant()));
                int at = n.Contains("professional") || n.Contains("pro") ? 2 : n.Contains("advanced") ? 1 : n.Contains("basic") || n.Contains("starter") ? 0 : -1;   // the English names on Salla, lowest first
                if (hit == null && at >= 0 && mine.Count == 3) hit = mine[at];
                if (hit != null) return hit;
            }
            int got; foreach (var m in prices) if (m.HasValue && map.TryGetValue(m.Value, out got)) { var p = mine.FirstOrDefault(x => x.Id == got); if (p != null) return p; }
            return null;
        }

        static void PlanEvent(SqlConnection c, long shop, string e, JsonElement d)
        {
            string item = Str(d, "item_type"); if (item != null && item != "plan") return;   // an add-on: we sell none
            bool trial = e.StartsWith("app.trial.", StringComparison.Ordinal); string what = e.Substring(e.LastIndexOf('.') + 1);
            long subId; long.TryParse(Str(d, "subscription_id") ?? "", out subId);
            DateTime? end = Day(Str(d, "end_date")), from = Day(Str(d, "renew_date")) ?? Day(Str(d, "start_date"));
            string kind = Str(d, "store_type"); bool live = string.IsNullOrEmpty(kind) || kind == "live";
            Alone(c, shop, () =>
            {
                var was = ReadSub(c, "Shop=@v", shop); var now = DateTime.UtcNow;
                if (trial)
                {
                    if (what != "started" || (was != null && was.State != "trial" && was.End > now)) return;   // a trial that ends or is cancelled closes by its own date
                    var t = was != null && was.State == "trial" ? was : new Sub { Shop = shop, StoreId = was != null ? was.StoreId : null };
                    t.State = "trial"; t.Live = live; t.PlanId = 0; t.Start = from ?? now; t.End = end ?? t.Start.AddDays(7);
                    if (t.End > now.AddDays(TrialMax)) t.End = now.AddDays(TrialMax);
                    SaveSub(c, t); Give(c, shop); return;
                }
                if (what == "started" || what == "renewed")
                {
                    int months; if (!int.TryParse(Str(d, "plan_period") ?? "", out months) || months < 1 || months > 12) months = 1;
                    var start = from ?? now; var till = end ?? start.AddMonths(months);
                    if (till <= start) till = start.AddMonths(months);
                    // a late copy of an old message: it may not bring back an older period, nor one that was cancelled
                    if (was != null && was.State != "trial" && ((subId <= was.SubId && till <= was.End && start < was.Start) || (subId == was.SubId && till <= was.End && was.State != "active"))) return;
                    decimal? price = Num(d, "price"), before = Num(d, "price_before_discount");
                    PlanInfo lowest; var p = PlanOf(c, Str(d, "plan_name"), out lowest, before > 0 ? before : null, price);
                    if (p == null)
                    {
                        p = lowest;
                        Log.Error(new Exception("Salla subscription of an unknown plan: \"" + Cut(Str(d, "plan_name") ?? "", 60) + "\" " + price + " SAR, shop " + shop));
                        string note = "⚠️ *اشتراك من سلة بباقة مش معروفة عندنا*\nمتجر سلة رقم " + shop + " دفع " + (price ?? 0).ToString("0.##", CultureInfo.InvariantCulture) + " ريال" + (string.IsNullOrWhiteSpace(Str(d, "plan_name")) ? "" : " في باقة «" + Cut(Str(d, "plan_name"), 60) + "»")
                            + ". فتحناله أقل باقة لحد ما تراجعه. اتأكد إن أسعار الباقات على سلة زي المسجّلة عندنا.", idem = "sb-salla-plan-" + shop + "-" + subId;
                        HostingEnvironment.QueueBackgroundWorkItem(async ct => { try { await WaBridge.ToAdmin(note, idem); } catch (Exception ex) { Log.Error(ex); } });
                        if (p == null) return;
                    }
                    var x1 = was ?? new Sub { Shop = shop };
                    if (was != null && was.State == "trial") x1.PaidTo = null;
                    x1.SubId = subId; x1.PlanId = p.Id; x1.Price = price ?? 0; x1.State = "active"; x1.Live = live; x1.Start = start; x1.End = till;
                    SaveSub(c, x1); Give(c, shop); return;
                }
                if (was == null || was.State == "trial" || (subId != 0 && was.SubId != 0 && subId != was.SubId)) return;   // of a period that another one replaced
                if (end.HasValue && end.Value < was.End.AddDays(-1)) return;   // the month before the last renewal
                if (what == "canceled" && was.State == "active") { was.State = "canceled"; SaveSub(c, was); }
                else if (what == "expired" && was.State != "expired")
                {
                    was.State = "expired";
                    var s = was.StoreId.HasValue ? Db.StoreById(c, was.StoreId.Value) : null;
                    // only the end we wrote ourselves is moved: whoever paid on Sellybot since keeps what he paid for
                    if (s != null && was.SetEnd.HasValue && s.PlanEndsAt.HasValue && Math.Abs((s.PlanEndsAt.Value - was.SetEnd.Value).TotalMinutes) < 2)
                    {
                        var stop = (was.End < now ? was.End : now).AddDays(was.Bonus); if (stop < now) stop = now;
                        if (stop < was.SetEnd.Value)
                        {
                            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET PlanEndsAt=@e WHERE Id=@s", "@e", stop, "@s", s.Id)) cmd.ExecuteNonQuery();
                            was.SetEnd = stop;
                        }
                    }
                    SaveSub(c, was);
                }
            });
        }

        // what the shop has in Salla goes to the Sellybot account it's linked to (the one it was on, while it isn't). Safe to call again: nothing is given twice
        static void Give(SqlConnection c, long shop)
        {
            var x = ReadSub(c, "Shop=@v", shop); var now = DateTime.UtcNow;
            if (x == null || x.State == "expired" || x.End.Add(Grace) <= now) return;
            var to = StoreOf(c, shop) ?? x.StoreId; var s = to.HasValue ? Db.StoreById(c, to.Value) : null;
            if (s == null || s.IsAdmin || s.Slug == SiteBot.Slug) return;
            bool moved = x.StoreId.HasValue && x.StoreId.Value != s.Id, again = x.PaidTo.HasValue;
            if (x.State == "trial")
            {
                // Salla's trial, once a shop: an account with a plan needs none, a merchant's second store has none
                if (again || s.PlanId.HasValue || s.ParentId.HasValue) return;
                var has = Billing.TrialEnds(c, s); var till = x.End > has ? x.End : has;
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET TrialAt=ISNULL(TrialAt, SYSUTCDATETIME()), TrialEndsAt=@e WHERE Id=@s AND PlanId IS NULL", "@e", till, "@s", s.Id)) cmd.ExecuteNonQuery();
                x.StoreId = s.Id; x.PaidTo = x.End; SaveSub(c, x); return;
            }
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
            if (x.SetEnd.HasValue && x.PaidTo.HasValue && x.Start > x.PaidTo.Value) x.Bonus = Math.Max(0, x.Bonus - (x.Start - x.PaidTo.Value).TotalDays);   // used while Salla's had stopped
            if (left > 0.01) x.Bonus += worth(cur, left);
            if (running && s.NextPlanId.HasValue) x.Bonus += worth(Billing.Plan(c, s.NextPlanId.Value), s.NextDays);

            string what = !running || cur == null ? "new" : cur.Id == p.Id ? "renew" : Billing.FinalPrice(p) > Billing.FinalPrice(cur) ? "upgrade" : "new";
            var set = end.Add(x.Live ? Grace : TimeSpan.Zero).AddDays(x.Bonus);
            decimal share; if (!decimal.TryParse(Billing.Get(c, "SallaShare") ?? "", NumberStyles.Number, CultureInfo.InvariantCulture, out share) || share <= 0 || share > 100) share = 70;
            decimal paid = x.Live && !moved ? Math.Round(x.Price * share / 100m * Billing.UsdRate(c) / 3.75m, 0) : 0;
            string notes = "اشتراك من سلة رقم " + x.SubId + "، " + x.Price.ToString("0.##", CultureInfo.InvariantCulture) + " ريال" + (moved ? "، اتنقل من حساب تاني" : paid > 0 ? "، نصيبنا " + share.ToString("0.##", CultureInfo.InvariantCulture) + "%" : "");
            int subRow = Billing.PaidElsewhere(c, s, p, x.Start < now ? x.Start : now, end, set, paid, method, notes);
            x.StoreId = s.Id; x.SetEnd = set; x.PaidTo = x.End; x.PaidPlan = p.Id; SaveSub(c, x);
            // the plan is given and kept: what comes after it must not make Salla send the message again
            try { Billing.AfterPlanPayment(c, s, p, null, now); if (paid > 0) Referral.Paid(c, s.Id, paid); } catch (Exception ex) { Log.Error(ex); }
            PlanTell.Recorded(c, s.Id, subRow, what);
        }

        // the shop has something paid (or Salla's trial) running: its code links the account whatever plan the account has now
        static bool HasSub(SqlConnection c, long shop) { var x = ReadSub(c, "Shop=@v", shop); return x != null && x.State != "expired" && x.End > DateTime.UtcNow; }

        // the account's plan is the one paid in Salla: {renews, endsAt, price} for «باقتي», else null
        static Sub Paying(SqlConnection c, StoreInfo s)
        {
            if (s == null || !s.PlanId.HasValue) return null;
            var x = ReadSub(c, "StoreId=@v AND State<>'trial' AND SetEnd IS NOT NULL", s.Id);
            return x != null && s.PlanId.Value == x.PaidPlan && s.PlanEndsAt.HasValue && s.PlanEndsAt.Value <= x.SetEnd.Value.AddMinutes(2) ? x : null;
        }
        public static Dictionary<string, object> PlanJson(SqlConnection c, StoreInfo s)
        {
            var x = Paying(c, s); if (x == null) return null;
            return new Dictionary<string, object> { { "renews", Renews(x) }, { "endsAt", x.End.ToString("o") }, { "price", x.Price } };
        }
        static bool Renews(Sub x) { return x.State == "active" && x.End.Add(Grace) > DateTime.UtcNow; }
        public static bool RenewsIt(SqlConnection c, StoreInfo s) { var x = Paying(c, s); return x != null && Renews(x); }
        public static bool PaidThere(SqlConnection c, StoreInfo s) { return Paying(c, s) != null; }
        // for the reminders' queries over many stores (s = dbo.Stores): its plan renews by itself in Salla
        public const string RenewsSql = "EXISTS (SELECT 1 FROM dbo.SallaSubs sq WHERE sq.StoreId=s.Id AND sq.State='active' AND sq.PaidPlan=s.PlanId AND DATEADD(DAY, 1, sq.EndsAt) > SYSUTCDATETIME())";
        public const string RenewThere = "اشتراكك بيتدفع من سلة. تجديده وتغييره وإلغاؤه من صفحة تطبيق Sellybot في لوحة متجرك على سلة.";
    }
}
