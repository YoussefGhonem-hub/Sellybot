// Plans (with discounts), manual subscriptions (no online payment), support tickets and the super admin console API.
//   api/superadmin.ashx  the super admin console (own login: user + password, separate from store owners)
//   api/plans.ashx       public: the active plans for the pricing page and the store dashboard
//   api/support.ashx     store owners: their support tickets
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace RiwaqChat
{
    public class PlanInfo
    {
        public int Id, TokenLimit, DurationDays, SortOrder;
        public string Name, Description, Features, DiscountType, DiscountLabel;
        public decimal PriceEgp, UsdBudget;
        public decimal? DiscountValue;
        public DateTime? DiscountEndsAt;
        public bool IsActive, IsFeatured;
        // «الاقتصادية» (2026-11-23): the WhatsApp service is in the plan's price (no separate monthly service while it runs),
        // and the plan never gets a discount of any kind: its own offer, a longer period, «السعر القديم», «دعوة تاجر».
        public bool IncludesWa, NoDiscounts;
        // «عرض الشهرين» (2026-12-09): OncePerStore = each merchant buys it once (one period, no renewal; Billing.UsedOnce);
        // NoAppGift = the «🎁 هدية الأبلكيشن» code doesn't apply to it
        public bool OncePerStore, NoAppGift;
    }

    public static class Billing
    {
        // One cost-weighted unit = one Haiku 5.5 input token ($0.10 per million): 1$ = 10,000,000 units.
        public const decimal UsdPerMillionUnits = 0.10m;
        public static long UnitsForUsd(decimal usd) { return (long)Math.Round(usd / UsdPerMillionUnits * 1000000m); }
        public static decimal UsdForUnits(long units) { return units / 1000000m * UsdPerMillionUnits; }

        // ---------- settings kept in the database (editable from the console) ----------
        static Dictionary<string, string> cache;
        static DateTime cachedAt = DateTime.MinValue;
        static readonly object Lock = new object();
        public static readonly Dictionary<string, string> Defaults = new Dictionary<string, string>
        {
            { "UsdRate", "53" }, { "WhatsApp", "01041775955" },
            { "UnitsSmall", "3700" }, { "UnitsMedium", "7000" }, { "UnitsLarge", "26000" },
            // the free trial (a store with no plan): this many chat replies a month
            { "FreeMessages", "500" },
            // ...within this many days of signing up, once (it doesn't come back every month). 3 since 2026-12-24 (7 since 2026-12-01);
            // who signed up before keeps TrialMidDays / TrialOldDays (Billing.TrialDays)
            { "FreeDays", "3" },
            // ...counted from the first channel link (FreeTrial.Clock, 2026-12-27); with no link they start by themselves this many days after the trial began
            { "TrialWaitDays", "14" },
            // discount % for paying several months at once ("months:percent")
            { "PeriodDiscounts", "4:5,6:10,12:20" },
            // «السعر القديم»: who pays for a plan by the end of this day keeps that price for its first OldPriceMonths months on it ("" = off)
            { "OldPriceUntil", "2026-12-10" }, { "OldPriceMonths", "6" },
            // «دعوة تاجر» (Referral.cs): each invited store that pays for a plan = this many pounds off for the store that invited it (0 = off)
            { "ReferralEgp", "50" },
            // the number owners send the money to (shown with InstaPay's QR in the plan request form)
            { "PayNumber", "01229391155" },
            // «ضيفنا على صفحتك» (Meta.cs MetaEasy): the personal Facebook account owners add to their Page (the user, 2026-11-23)
            { "MetaAgentName", "Yousef Ghoniem" },
            // shown to store owners in the plan request form
            { "PaymentInfo", "حوّل المبلغ على InstaPay أو أورانج كاش على رقم التحويل اللي هنا (ده للتحويل بس، مش رقم التواصل)، وبعدين اكتب في الطلب «الرقم المرجعي» اللي ظهرلك بعد التحويل، والرقم أو الحساب اللي حوّلت منه." },
        };

        public static string Get(SqlConnection c, string key)
        {
            lock (Lock)
            {
                if (cache == null || DateTime.UtcNow - cachedAt > TimeSpan.FromSeconds(30))
                {
                    var d = new Dictionary<string, string>();
                    using (var cmd = Db.Cmd(c, "SELECT [Key], [Value] FROM dbo.AppSettings"))
                    using (var r = cmd.ExecuteReader()) while (r.Read()) d[(string)r[0]] = r[1] as string;
                    cache = d; cachedAt = DateTime.UtcNow;
                }
                string v;
                if (cache.TryGetValue(key, out v) && !string.IsNullOrWhiteSpace(v)) return v;
                return Defaults.TryGetValue(key, out v) ? v : null;
            }
        }

        public static void Set(SqlConnection c, string key, string value)
        {
            using (var cmd = Db.Cmd(c, @"MERGE dbo.AppSettings AS t USING (SELECT @k AS [Key]) AS s ON t.[Key] = s.[Key]
                                         WHEN MATCHED THEN UPDATE SET [Value] = @v WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (@k, @v);", "@k", key, "@v", value))
                cmd.ExecuteNonQuery();
            lock (Lock) cache = null;
        }

        // ---------- InstaPay's QR, shown to owners next to the number they pay to (a picture in dbo.AppFiles) ----------
        const string PayQrKey = "PayQr";
        // changes whenever a new picture is uploaded ("" = none), so the page can ask for the new one
        public static string PayQrVersion(SqlConnection c)
        {
            using (var cmd = Db.Cmd(c, "SELECT UpdatedAt FROM dbo.AppFiles WHERE [Key] = @k", "@k", PayQrKey))
            { var v = cmd.ExecuteScalar(); return v is DateTime ? ((DateTime)v).Ticks.ToString(CultureInfo.InvariantCulture) : ""; }
        }
        public static bool PayQrRead(SqlConnection c, out byte[] data, out string type)
        {
            data = null; type = null;
            using (var cmd = Db.Cmd(c, "SELECT ContentType, Data FROM dbo.AppFiles WHERE [Key] = @k", "@k", PayQrKey))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { type = (string)r[0]; data = (byte[])r[1]; }
            return data != null;
        }
        public static void PayQrSave(SqlConnection c, byte[] data, string type)
        {
            using (var cmd = Db.Cmd(c, @"MERGE dbo.AppFiles AS t USING (SELECT @k AS [Key]) AS s ON t.[Key] = s.[Key]
                                         WHEN MATCHED THEN UPDATE SET ContentType = @t, Data = @d, UpdatedAt = SYSUTCDATETIME()
                                         WHEN NOT MATCHED THEN INSERT ([Key], ContentType, Data) VALUES (@k, @t, @d);", "@k", PayQrKey, "@t", type, "@d", data))
                cmd.ExecuteNonQuery();
        }
        public static void PayQrDelete(SqlConnection c) { using (var cmd = Db.Cmd(c, "DELETE FROM dbo.AppFiles WHERE [Key] = @k", "@k", PayQrKey)) cmd.ExecuteNonQuery(); }
        // sends the picture as itself (its type was checked from its bytes when it was uploaded)
        public static bool PayQrServe(SqlConnection c, HttpResponse res)
        {
            byte[] data; string type;
            if (!PayQrRead(c, out data, out type)) return false;
            res.ContentType = type; res.AddHeader("X-Content-Type-Options", "nosniff"); res.BinaryWrite(data);
            return true;
        }

        public static decimal Dec(string s, decimal fallback)
        {
            decimal d;
            return decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out d) ? d : fallback;
        }
        public static decimal UsdRate(SqlConnection c) { return Dec(Get(c, "UsdRate"), 53); }
        public static int Units(SqlConnection c, string key) { int v; return int.TryParse(Get(c, key), out v) && v > 0 ? v : int.Parse(Defaults[key]); }
        // A plan is counted in replies (the user, 2026-12-10: «13 الف رساله دي يعني 13 الف فعليا»): the plan card's number for the store's
        // data size = its units ÷ UnitsSmall / UnitsMedium / UnitsLarge. Every reply counts one, whatever it cost; the cost side is the
        // admin's («💰 المكسب والتكلفة» still compares Claude's real spend with the plan).
        public static int UnitsPerMsg(SqlConnection c, long chars) { return Units(c, chars <= 40000 ? "UnitsSmall" : chars <= 150000 ? "UnitsMedium" : "UnitsLarge"); }
        public static long DataChars(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(CAST(LEN(Content) AS BIGINT)),0) FROM dbo.KnowledgeItems WHERE StoreId=@s", "@s", storeId)) return Convert.ToInt64(cmd.ExecuteScalar());
        }
        public static int MsgLimit(SqlConnection c, long units, long chars) { return (int)Math.Min(int.MaxValue, units / Math.Max(1, UnitsPerMsg(c, chars))); }
        // What people read for small data is a round number (the user, 2026-12-16: «13 ألف فقط»): 13,513 is written 13,000. The assistant
        // still stops at the exact number (MsgLimit), so nobody gets less than before; medium and large stay as they are.
        public const long SmallChars = 40000;
        public static long Round(long msgs, long chars) { return chars <= SmallChars && msgs >= 1000 ? msgs / 1000 * 1000 : msgs; }
        // What a store reads is always its plan card's number (the user, 2026-12-28, store 67 read «363 من 427» on «الاقتصادية»: «مش عايز
        // اغير رقم 3,000 … نزود الاستهلاك»). A «رسالة» shown is UnitsSmall units, so «الاقتصادية» reads 3,000 whatever the data size, and
        // one reply on bigger data counts Weight() of them (medium ≈ 1.9, large ≈ 7). The assistant still stops where it did
        // (LimitReached: replies against MsgLimit for the data size): replies × Weight reaches the shown limit at that same reply.
        public static double Weight(SqlConnection c, long chars) { return (double)UnitsPerMsg(c, chars) / Math.Max(1, Units(c, "UnitsSmall")); }
        public static int ShownUsed(SqlConnection c, long chars, int replies) { return chars <= SmallChars ? replies : (int)Math.Min(int.MaxValue, Math.Round(replies * Weight(c, chars))); }
        // «رسالة واحدة» / «رسالتين» / «7 رسايل»: what one reply counts
        public static string WeightWords(double w) { int n = (int)Math.Round(w); return n <= 1 ? "رسالة واحدة" : n == 2 ? "رسالتين" : n <= 10 ? n + " رسايل" : n + " رسالة"; }
        // the limit a store reads («استخدمت X من Y»): its plan's written number + the top-ups, in those «رسالة»; past it, the exact one,
        // so it never reads «خلصت» while the assistant still answers. shownUsed = ShownUsed(...)
        public static int ShownLimit(SqlConnection c, StoreInfo s, int shownUsed)
        {
            long total = TotalLimit(c, s), per = Math.Max(1, Units(c, "UnitsSmall")); int real = (int)Math.Min(int.MaxValue, total / per); if (total <= 0) return real;
            long extra = TopupUnits(c, s);
            long shown = Math.Min(real, Round((total - extra) / per, 0) + extra / per);
            return shownUsed < shown ? (int)shown : real;
        }
        // used and limit as the store reads them; once the assistant stopped nothing is left, whatever the rounding
        public static void Shown(SqlConnection c, StoreInfo s, long chars, int replies, out int used, out int limit)
        {
            used = ShownUsed(c, chars, replies); limit = ShownLimit(c, s, used);
            long total = TotalLimit(c, s);
            if (total > 0 && replies >= MsgLimit(c, total, chars)) used = Math.Max(used, limit);
        }
        // this month's replies allowed on the plan (its card's number + top-ups), and the replies used since it started
        public static int PlanMsgLimit(SqlConnection c, StoreInfo s) { return MsgLimit(c, TotalLimit(c, s), DataChars(c, s.Id)); }
        public static string WhatsApp(SqlConnection c) { return Get(c, "WhatsApp"); }

        // 01041775955 -> 201041775955 (wa.me needs the country code)
        public static string WaNumber(string local)
        {
            var d = new string((local ?? "").Where(char.IsDigit).ToArray());
            if (d.StartsWith("00")) d = d.Substring(2);
            if (d.Length == 11 && d.StartsWith("01")) d = "2" + d;
            return d;
        }

        // ---------- plans ----------
        public static List<PlanInfo> Plans(SqlConnection c, bool includeInactive)
        {
            var list = new List<PlanInfo>();
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.Plans WHERE IsDeleted = 0" + (includeInactive ? "" : " AND IsActive = 1") + " ORDER BY SortOrder, PriceEgp"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) list.Add(ReadPlan(r));
            return list;
        }

        public static PlanInfo Plan(SqlConnection c, int id)
        {
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.Plans WHERE Id = @id AND IsDeleted = 0", "@id", id))
            using (var r = cmd.ExecuteReader()) return r.Read() ? ReadPlan(r) : null;
        }

        static PlanInfo ReadPlan(SqlDataReader r)
        {
            return new PlanInfo
            {
                Id = (int)r["Id"], Name = (string)r["Name"], Description = r["Description"] as string, Features = r["Features"] as string,
                PriceEgp = (decimal)r["PriceEgp"], UsdBudget = (decimal)r["UsdBudget"], TokenLimit = (int)r["TokenLimit"], DurationDays = (int)r["DurationDays"],
                IsActive = (bool)r["IsActive"], IsFeatured = (bool)r["IsFeatured"], SortOrder = (int)r["SortOrder"],
                DiscountType = r["DiscountType"] as string, DiscountValue = r["DiscountValue"] == DBNull.Value ? (decimal?)null : (decimal)r["DiscountValue"],
                DiscountEndsAt = r["DiscountEndsAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["DiscountEndsAt"], DateTimeKind.Utc),
                DiscountLabel = r["DiscountLabel"] as string,
                IncludesWa = (bool)r["IncludesWa"], NoDiscounts = (bool)r["NoDiscounts"], OncePerStore = (bool)r["OncePerStore"], NoAppGift = (bool)r["NoAppGift"],
            };
        }

        // Plans whose price includes the WhatsApp service (Plans.IncludesWa, deleted ones too: a store can still be on one), kept in
        // memory for a minute: WaAccount.HasService runs on every WhatsApp message and has no connection of its own.
        static HashSet<int> waPlans;
        static DateTime waPlansAt = DateTime.MinValue;
        public static bool PlanHasWa(int? planId)
        {
            if (!planId.HasValue || !Db.Configured) return false;
            var set = waPlans;
            if (set == null || DateTime.UtcNow - waPlansAt > TimeSpan.FromMinutes(1))
            {
                try
                {
                    var fresh = new HashSet<int>();
                    using (var c = Db.Open())
                    using (var cmd = Db.Cmd(c, "SELECT Id FROM dbo.Plans WHERE IncludesWa = 1"))
                    using (var r = cmd.ExecuteReader()) while (r.Read()) fresh.Add((int)r[0]);
                    waPlans = set = fresh; waPlansAt = DateTime.UtcNow;
                }
                catch (Exception ex) { Log.Error(ex); if (set == null) return false; }
            }
            return set.Contains(planId.Value);
        }
        public static void ForgetWaPlans() { waPlansAt = DateTime.MinValue; }
        // The store's running plan includes WhatsApp (the WhatsApp service is on through it). A paid plan with WhatsApp inside that
        // waits for a higher plan to end (a lower plan starts later, Stores.Next*) counts too: whoever paid for «الاقتصادية» has WhatsApp
        // from the day it's approved (the user, 2026-11-29), as the request form says.
        public static bool WaInPlan(StoreInfo s) { return s != null && Running(s) && (PlanHasWa(s.PlanId) || PlanHasWa(s.NextPlanId)); }
        // WhatsApp comes with the plan waiting after the running one (not with the running one)
        public static bool WaFromNext(StoreInfo s) { return s != null && Running(s) && !PlanHasWa(s.PlanId) && PlanHasWa(s.NextPlanId); }
        // until when the plan that includes WhatsApp runs: its own end, or the end of the waiting one
        public static DateTime WaPlanEnds(StoreInfo s) { return WaFromNext(s) ? s.PlanEndsAt.Value.AddDays(s.NextDays) : s.PlanEndsAt.Value; }

        public static bool DiscountActive(PlanInfo p)
        {
            // NoDiscounts («سعر ثابت») refuses coupons, «دعوة تاجر», «السعر القديم» and longer periods, not the plan's own offer
            // (the user, 2026-12-01: «الاقتصادية» at 550 instead of 850 for a while, with no end date said)
            return p.DiscountValue.HasValue && p.DiscountValue.Value > 0 && (p.DiscountType == "percent" || p.DiscountType == "amount")
                && (!p.DiscountEndsAt.HasValue || p.DiscountEndsAt.Value > DateTime.UtcNow);
        }

        public static decimal FinalPrice(PlanInfo p)
        {
            if (!DiscountActive(p)) return p.PriceEgp;
            var v = p.DiscountValue.Value;
            var f = p.DiscountType == "percent" ? p.PriceEgp * (1 - Math.Min(100, v) / 100m) : p.PriceEgp - v;
            return Math.Max(0, Math.Round(f, 0));
        }

        public static Dictionary<string, object> PlanJson(SqlConnection c, PlanInfo p, bool forAdmin)
        {
            int small = Units(c, "UnitsSmall"), medium = Units(c, "UnitsMedium"), large = Units(c, "UnitsLarge");
            var final = FinalPrice(p);
            var d = new Dictionary<string, object>
            {
                { "id", p.Id }, { "name", p.Name }, { "description", p.Description ?? "" },
                { "features", (p.Features ?? "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray() },
                { "priceEgp", p.PriceEgp }, { "finalPrice", final }, { "durationDays", p.DurationDays }, { "isFeatured", p.IsFeatured },
                { "discount", DiscountActive(p) ? new Dictionary<string, object> {
                    { "type", p.DiscountType }, { "value", p.DiscountValue.Value }, { "label", p.DiscountLabel ?? "" },
                    { "endsAt", p.DiscountEndsAt.HasValue ? p.DiscountEndsAt.Value.ToString("o") : "" } } : null },
                { "messages", new Dictionary<string, object> { { "small", Round(p.TokenLimit / small, 0) }, { "medium", p.TokenLimit / medium }, { "large", p.TokenLimit / large } } },
                { "periods", QuotesJson(c, p) },
                { "includesWa", p.IncludesWa }, { "noDiscounts", p.NoDiscounts }, { "once", p.OncePerStore }, { "pool", p.OncePerStore }, { "noAppGift", p.NoAppGift },
                // the channels the assistant answers on in this plan, besides the store's own chat (the cards' one line)
                { "channels", ((Func<List<PlanInfo>, string[]>)(all => new[] { "messenger", "instagram", "telegram" }.Where(f => PlanGate.PlanHas(c, p.Id, f, all)).ToArray()))(Billing.Plans(c, true)) },
            };
            if (forAdmin)
            {
                var rate = UsdRate(c);
                // the plan's worst month: its whole Claude budget, plus the WhatsApp number when the plan includes it (FinWaCostEgp)
                decimal waNumber = Math.Max(0, Dec(Get(c, "FinWaCostEgp"), 0)), waCost = p.IncludesWa ? waNumber : 0;
                var cost = Math.Round(p.UsdBudget * rate + waCost, 0);
                d["usdBudget"] = p.UsdBudget; d["tokenLimit"] = p.TokenLimit; d["isActive"] = p.IsActive; d["sortOrder"] = p.SortOrder;
                d["maxCostEgp"] = cost; d["minProfitEgp"] = final - cost; d["waCostEgp"] = waCost; d["waNumberEgp"] = waNumber;   // the plan editor's sum
                d["discountRaw"] = new Dictionary<string, object> {
                    { "type", p.DiscountType ?? "" }, { "value", p.DiscountValue.HasValue ? (object)p.DiscountValue.Value : "" }, { "label", p.DiscountLabel ?? "" },
                    { "endsAt", p.DiscountEndsAt.HasValue ? p.DiscountEndsAt.Value.ToString("yyyy-MM-dd") : "" } };
            }
            return d;
        }

        // ---------- paying for several months at once: 1, 4, 6 or 12 months, with a discount per period ----------
        // Owners see only the open periods (the user, 2026-12-01: 4 / 6 months and a year «ملهاش لازمه»); the super admin can still record any by hand.
        public static readonly int[] Periods = { 1, 4, 6, 12 };
        // Periods owners can request right now; the others show as "قريبًا" (coming soon). The super admin can still record any period by hand.
        public static readonly int[] OpenPeriods = { 1 };

        public static Dictionary<int, decimal> PeriodDiscounts(SqlConnection c)
        {
            var d = Periods.ToDictionary(m => m, m => 0m);
            foreach (var part in (Get(c, "PeriodDiscounts") ?? "").Split(','))
            {
                var kv = part.Split(':');
                int m; decimal pct;
                if (kv.Length == 2 && int.TryParse(kv[0].Trim(), out m) && d.ContainsKey(m) && m > 1
                    && decimal.TryParse(kv[1].Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out pct) && pct >= 0 && pct < 90) d[m] = pct;
            }
            return d;
        }

        public class Quote { public int Months; public decimal Price, Discount, Total, Pct; }

        // Price for N months: the plan's current monthly price (after its own discount) x N, minus the period discount.
        public static Quote QuoteFor(SqlConnection c, PlanInfo p, int months)
        {
            decimal pct = 0; if (!p.NoDiscounts) PeriodDiscounts(c).TryGetValue(months, out pct);   // a plan with no discounts: N x its price
            decimal list = p.PriceEgp * months;
            decimal total = Math.Max(0, Math.Round(FinalPrice(p) * months * (1 - pct / 100m), 0));
            return new Quote { Months = months, Price = list, Discount = Math.Max(0, list - total), Total = total, Pct = pct };
        }

        public static List<Dictionary<string, object>> QuotesJson(SqlConnection c, PlanInfo p)
        {
            // «عرض الشهرين» (OncePerStore): one period only
            return Periods.Where(m => OpenPeriods.Contains(m) && (m == 1 || !p.OncePerStore)).Select(m => { var q = QuoteFor(c, p, m); return new Dictionary<string, object> {
                { "months", m }, { "total", q.Total }, { "perMonth", Math.Round(q.Total / m, 0) }, { "pct", q.Pct }, { "price", q.Price }, { "save", q.Discount },
                { "soon", !OpenPeriods.Contains(m) } }; }).ToList();
        }

        // ---------- «السعر القديم»: a store's first months at the price it paid before a cut-off date ----------
        // Settings: OldPriceUntil (yyyy-MM-dd, the last day; "off" = off) and OldPriceMonths (default 6; was 3 until the offer moved to 10 Dec).
        // A store that pays for a plan before the end of that day keeps paying that monthly price for its first OldPriceMonths
        // months on the plan (months before the cut-off count too). It still holds if the plan ran out and the store comes back
        // to the same plan before ExpiresAt (its first start + those months). Another plan after the cut-off = that plan's price.
        // One row per store (dbo.PriceLocks); each request keeps what it got (PlanRequests.OldPrice / OldLeft) for the admin.
        public class PriceLock
        {
            public int PlanId, MonthsUsed, Months; public string PlanName; public decimal Price; public DateTime StartsAt, ExpiresAt;
            public int Left { get { return Math.Max(0, Months - MonthsUsed); } }
            public bool Holds { get { return Left > 0 && DateTime.UtcNow < ExpiresAt; } }
        }
        // What a request gets at the old price: the monthly price, how many of its months, and how many are left after it
        public class OldInfo { public decimal Price; public int Months, LeftAfter; }

        // The end of the OldPriceUntil day (null = off). Like a plan discount's last day (PlanSave): through 23:59:59 UTC, so the two end together.
        public static DateTime? OldPriceCutoff(SqlConnection c)
        {
            var v = (Get(c, "OldPriceUntil") ?? "").Trim(); DateTime d;
            if (v.Length == 0 || !DateTime.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return null;
            return DateTime.SpecifyKind(d.Date.AddDays(1), DateTimeKind.Utc);
        }
        public static int OldPriceMonths(SqlConnection c) { int m; return int.TryParse(Get(c, "OldPriceMonths"), out m) && m >= 0 && m <= 24 ? m : 6; }
        // A new number of months also reaches the stores that already have an old price: each one's window becomes its first
        // old-price month + the new count (like AfterPlanPayment), and a request still waiting keeps the right months left after it
        // (OldLeft), so approving it counts its months right (AfterPlanPayment: used = months - left after).
        public static void SetOldPriceMonths(SqlConnection c, int months)
        {
            int was = OldPriceMonths(c);
            Set(c, "OldPriceMonths", months.ToString(CultureInfo.InvariantCulture));
            if (months == was) return;
            using (var cmd = Db.Cmd(c, @"
UPDATE l SET ExpiresAt = DATEADD(DAY, @m * CASE WHEN p.DurationDays > 1 THEN p.DurationDays ELSE 1 END, l.StartsAt), UpdatedAt = SYSUTCDATETIME()
  FROM dbo.PriceLocks l JOIN dbo.Plans p ON p.Id = l.PlanId;
UPDATE dbo.PlanRequests SET OldLeft = CASE WHEN ISNULL(OldLeft, 0) + @d > 0 THEN ISNULL(OldLeft, 0) + @d ELSE 0 END
  WHERE Status = 'pending' AND OldPrice IS NOT NULL;", "@m", months, "@d", months - was)) cmd.ExecuteNonQuery();
        }
        public static bool BeforeCutoff(SqlConnection c, DateTime whenUtc) { var cut = OldPriceCutoff(c); return cut.HasValue && whenUtc < cut.Value; }

        public static PriceLock LockOf(SqlConnection c, int storeId)
        {
            // read the setting before the reader opens: when the settings cache is old, Get queries this same connection,
            // and a second command while a reader is open fails ("already an open DataReader") -> «باقتي» answered 500
            int months = OldPriceMonths(c);
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.PriceLocks WHERE StoreId=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                if (r.Read())
                    return new PriceLock {
                        PlanId = (int)r["PlanId"], PlanName = r["PlanName"] as string ?? "", Price = (decimal)r["PriceEgp"], MonthsUsed = (int)r["MonthsUsed"], Months = months,
                        StartsAt = DateTime.SpecifyKind((DateTime)r["StartsAt"], DateTimeKind.Utc), ExpiresAt = DateTime.SpecifyKind((DateTime)r["ExpiresAt"], DateTimeKind.Utc) };
            return null;
        }

        // The store's old price for plan p, while it holds (null = it pays the plan's price)
        public static PriceLock ActiveLock(SqlConnection c, StoreInfo s, PlanInfo p)
        {
            if (s == null || p == null || p.NoDiscounts) return null;
            var l = LockOf(c, s.Id);
            return l != null && l.PlanId == p.Id && l.Holds && l.Price < FinalPrice(p) ? l : null;
        }

        // What this store pays a month for plan p now: its old price while it holds, else the plan's price (after the plan's own discount)
        public static decimal PriceFor(SqlConnection c, StoreInfo s, PlanInfo p)
        {
            var l = ActiveLock(c, s, p);
            return l != null ? l.Price : FinalPrice(p);
        }

        // What a request for plan p (months; 0 = an upgrade) made now gets at the old price, or null.
        //  - the store keeps an old price for this plan: those months, at that price
        //  - before the cut-off: the plan's price now becomes its old price (a store that switches plans before the cut-off carries its months on)
        public static OldInfo OldFor(SqlConnection c, StoreInfo s, PlanInfo p, int months)
        {
            int total = OldPriceMonths(c);
            if (s == null || p == null || total <= 0 || p.NoDiscounts) return null;   // a plan with no discounts has no old price either
            var l = LockOf(c, s.Id);
            if (l != null && l.PlanId == p.Id)
            {
                if (!l.Holds) return null;   // its first months are over (or it came back too late)
                int use = Math.Min(months, l.Left);
                return new OldInfo { Price = Math.Min(l.Price, FinalPrice(p)), Months = use, LeftAfter = l.Left - use };
            }
            if (!BeforeCutoff(c, DateTime.UtcNow)) return null;
            int left = Math.Max(0, total - (l != null && l.Holds ? l.MonthsUsed : 0));
            if (left <= 0) return null;
            int u = Math.Min(months, left);
            return new OldInfo { Price = FinalPrice(p), Months = u, LeftAfter = left - u };
        }

        // Price for N months of plan p for this store: its old price for the months it still has, the plan's price for the rest
        public static Quote QuoteFor(SqlConnection c, PlanInfo p, int months, OldInfo old)
        {
            var q = QuoteFor(c, p, months);
            if (old == null || old.Months <= 0 || old.Price >= FinalPrice(p)) return q;
            decimal pct = 0; if (!p.NoDiscounts) PeriodDiscounts(c).TryGetValue(months, out pct);
            q.Total = Math.Max(0, Math.Round((old.Price * old.Months + FinalPrice(p) * (months - old.Months)) * (1 - pct / 100m), 0));
            q.Discount = Math.Max(0, q.Price - q.Total);
            return q;
        }

        // After a plan payment is approved: keep (or start) the store's old price, or drop it when it moved to another plan after the cut-off.
        // old: what the request got (null = nothing); start: when the new plan time begins.
        public static void AfterPlanPayment(SqlConnection c, StoreInfo s, PlanInfo p, OldInfo old, DateTime start)
        {
            RentGift.Try(c, s);   // any plan: «متجري» free for a month, once (the store already open; else when it opens)
            int total = OldPriceMonths(c);
            var l = LockOf(c, s.Id);
            if (old == null)
            {
                if (l != null && l.PlanId != p.Id)
                    using (var cmd = Db.Cmd(c, "DELETE FROM dbo.PriceLocks WHERE StoreId=@s", "@s", s.Id)) cmd.ExecuteNonQuery();
                return;
            }
            int used = Math.Max(0, total - old.LeftAfter);
            // the old price runs from the first month paid at it; a store that switched plans before the cut-off keeps its window
            var from = l != null && l.Holds ? l.StartsAt : start;
            var until = from.AddDays(total * Math.Max(1, p.DurationDays));
            using (var cmd = Db.Cmd(c, @"
MERGE dbo.PriceLocks AS t USING (SELECT @s AS StoreId) AS x ON t.StoreId = x.StoreId
WHEN MATCHED THEN UPDATE SET PlanId=@p, PlanName=@n, PriceEgp=@price, MonthsUsed=@used, StartsAt=@from, ExpiresAt=@until, UpdatedAt=SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT (StoreId, PlanId, PlanName, PriceEgp, MonthsUsed, StartsAt, ExpiresAt) VALUES (@s, @p, @n, @price, @used, @from, @until);",
                "@s", s.Id, "@p", p.Id, "@n", p.Name, "@price", old.Price, "@used", used, "@from", from, "@until", until)) cmd.ExecuteNonQuery();
        }

        // Once (2026-11-29, the user): Sellybot's contact WhatsApp moved to 01041775995; the money still goes to 01229391155 (PayNumber),
        // so the old «pay on our WhatsApp number» text is replaced too. Only values still on the old ones are touched.
        public static void EnsureContactNumber(SqlConnection c)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Migrations WHERE Name='contact-01041775995'")) if ((int)cmd.ExecuteScalar() > 0) return;
            string wa = null, pay = null, info = null;
            using (var cmd = Db.Cmd(c, "SELECT [Key], [Value] FROM dbo.AppSettings WHERE [Key] IN ('WhatsApp','PayNumber','PaymentInfo')"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) { var k = (string)r[0]; var v = r[1] as string; if (k == "WhatsApp") wa = v; else if (k == "PayNumber") pay = v; else info = v; }
            if (string.IsNullOrWhiteSpace(pay)) Set(c, "PayNumber", "01229391155");
            if (string.IsNullOrWhiteSpace(wa) || AsciiDigitsOnly(wa).EndsWith("1229391155")) Set(c, "WhatsApp", Defaults["WhatsApp"]);
            if (info != null && info.Contains("رقم الواتساب بتاعنا")) Set(c, "PaymentInfo", Defaults["PaymentInfo"]);
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Migrations(Name) VALUES ('contact-01041775995')")) cmd.ExecuteNonQuery();
        }

        // Once (2026-11-30, the user): the contact WhatsApp is 01041775955 now, not 01041775995. Every saved setting that still says the
        // old one (the number itself, the welcome message, the payment text...) gets the new one; the transfer number 01229391155 stays.
        public static void EnsureContactNumber2(SqlConnection c)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Migrations WHERE Name='contact-01041775955'")) if ((int)cmd.ExecuteScalar() > 0) return;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.AppSettings SET [Value]=REPLACE([Value], N'1041775995', N'1041775955') WHERE [Value] LIKE N'%1041775995%'")) cmd.ExecuteNonQuery();
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Migrations(Name) VALUES ('contact-01041775955')")) cmd.ExecuteNonQuery();
            lock (Lock) cache = null;
        }
        // Once (2026-12-03, the CRO review): the payment text said «رقم العملية (أو الرقم اللي حوّلت منه)» while the request wants both the
        // reference number and the account paid from, so merchants got an error after paying. Only the old default sentence is touched.
        public static void EnsurePayInfoRef(SqlConnection c)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Migrations WHERE Name='payinfo-refno'")) if ((int)cmd.ExecuteScalar() > 0) return;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.AppSettings SET [Value]=REPLACE([Value], @a, @b) WHERE [Key]='PaymentInfo' AND [Value] LIKE N'%' + @a + N'%'",
                "@a", "وبعدين اكتب رقم العملية (أو الرقم اللي حوّلت منه) في الطلب.", "@b", "وبعدين اكتب في الطلب «الرقم المرجعي» اللي ظهرلك بعد التحويل، والرقم أو الحساب اللي حوّلت منه.")) cmd.ExecuteNonQuery();
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Migrations(Name) VALUES ('payinfo-refno')")) cmd.ExecuteNonQuery();
            lock (Lock) cache = null;
        }
        static string AsciiDigitsOnly(string s) { return new string((s ?? "").Where(ch => ch >= '0' && ch <= '9').ToArray()); }

        // Once, when this shipped: every store already on a running plan gets its old price (its first months counted from its first payment on that plan)
        public static void EnsurePriceLocks(SqlConnection c)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Migrations WHERE Name='price-locks'")) if ((int)cmd.ExecuteScalar() > 0) return;
            int total = OldPriceMonths(c);
            var rows = new List<Tuple<int, int>>();
            using (var cmd = Db.Cmd(c, "SELECT Id, PlanId FROM dbo.Stores WHERE PlanId IS NOT NULL AND PlanEndsAt > SYSUTCDATETIME() AND Id NOT IN (SELECT StoreId FROM dbo.PriceLocks)"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) rows.Add(Tuple.Create((int)r["Id"], (int)r["PlanId"]));
            foreach (var row in rows)
            {
                var p = Plan(c, row.Item2);
                if (p == null) continue;
                int months = 0; DateTime? first = null;
                using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(Months),0) m, MIN(StartsAt) f FROM dbo.Subscriptions WHERE StoreId=@s AND PlanId=@p AND Kind='plan'", "@s", row.Item1, "@p", p.Id))
                using (var r = cmd.ExecuteReader())
                    if (r.Read()) { months = Convert.ToInt32(r["m"]); if (r["f"] != DBNull.Value) first = DateTime.SpecifyKind((DateTime)r["f"], DateTimeKind.Utc); }
                var from = first ?? DateTime.UtcNow;
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.PriceLocks(StoreId, PlanId, PlanName, PriceEgp, MonthsUsed, StartsAt, ExpiresAt) VALUES (@s, @p, @n, @price, @used, @from, @until)",
                    "@s", row.Item1, "@p", p.Id, "@n", p.Name, "@price", FinalPrice(p), "@used", Math.Max(1, months), "@from", from, "@until", from.AddDays(total * Math.Max(1, p.DurationDays))))
                    cmd.ExecuteNonQuery();
            }
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Migrations(Name) VALUES ('price-locks')")) cmd.ExecuteNonQuery();
        }

        // For «باقتي», the admin's store page and the pricing pages
        public static Dictionary<string, object> LockJson(SqlConnection c, PriceLock l, PlanInfo p)
        {
            if (l == null) return null;
            return new Dictionary<string, object> {
                { "planId", l.PlanId }, { "plan", l.PlanName }, { "price", l.Price }, { "regular", p != null ? FinalPrice(p) : 0m },
                { "used", Math.Min(l.MonthsUsed, l.Months) }, { "months", l.Months }, { "left", l.Left }, { "holds", l.Holds && (p == null || l.Price < FinalPrice(p)) },
                { "startsAt", l.StartsAt.ToString("o") }, { "expiresAt", l.ExpiresAt.ToString("o") } };
        }
        public static Dictionary<string, object> OldOfferJson(SqlConnection c)
        {
            var cut = OldPriceCutoff(c); int m = OldPriceMonths(c);
            if (!cut.HasValue || m <= 0 || DateTime.UtcNow >= cut.Value) return null;
            return new Dictionary<string, object> { { "until", cut.Value.ToString("o") }, { "day", Get(c, "OldPriceUntil") }, { "months", m } };
        }

        // ---------- changing plans ----------
        // What picking plan p means for this store right now:
        //   new        no running plan: starts today
        //   renew      the same plan: the new time starts after the current end
        //   upgrade    a pricier plan (per day): starts now, same end date, pays the price difference for the days left
        //   downgrade  a cheaper plan: starts when the current one ends (Stores.Next*, Db.RollOverPlans)
        // Blocked: a lower plan is already waiting and this pick would clash with it (the super admin can cancel the waiting one).
        public class Change { public string Kind, Blocked, CurName; public int Days, CurDuration, NewDuration; public decimal Amount, CurPrice, NewPrice, Regular, Credit; public DateTime StartsAt; public PriceLock Old; }

        // «عرض الشهرين» (Plans.OncePerStore): did this merchant (any store with the same owner e-mail) already send or get plan planId?
        // A rejected or cancelled request doesn't count.
        public static bool UsedOnce(SqlConnection c, StoreInfo s, int planId) { return OnceUsed(c, s).Contains(planId); }
        public static HashSet<int> OnceUsed(SqlConnection c, StoreInfo s)
        {
            var set = new HashSet<int>();
            if (s == null) return set;
            using (var cmd = Db.Cmd(c, @"SELECT DISTINCT x.PlanId FROM (
                    SELECT r.PlanId, r.StoreId FROM dbo.PlanRequests r WHERE r.Status IN ('pending', 'approved')
                    UNION ALL SELECT u.PlanId, u.StoreId FROM dbo.Subscriptions u WHERE u.PlanId IS NOT NULL) x
                  JOIN dbo.Plans p ON p.Id = x.PlanId AND p.OncePerStore = 1
                  JOIN dbo.Stores st ON st.Id = x.StoreId
                  WHERE x.StoreId = @s OR (@e <> '' AND st.OwnerEmail = @e)", "@s", s.Id, "@e", s.OwnerEmail ?? ""))
            using (var r = cmd.ExecuteReader()) while (r.Read()) set.Add((int)r[0]);
            return set;
        }

        public static bool Running(StoreInfo s) { return s.PlanId.HasValue && s.PlanEndsAt.HasValue && s.PlanEndsAt.Value > DateTime.UtcNow; }

        public static Change ChangeFor(SqlConnection c, StoreInfo s, PlanInfo p)
        {
            var now = DateTime.UtcNow;
            // NewPrice: what this store pays a month for p (its old price while it holds); Regular: the plan's price for everyone
            var old = ActiveLock(c, s, p);
            var ch = new Change { NewPrice = old != null ? old.Price : FinalPrice(p), Regular = FinalPrice(p), Old = old, NewDuration = p.DurationDays, StartsAt = now, Kind = "new" };
            if (!Running(s)) return ch;
            var end = s.PlanEndsAt.Value;
            ch.CurName = s.PlanName; ch.Days = Math.Max(1, (int)Math.Ceiling((end - now).TotalDays));
            string waiting = s.NextPlanId.HasValue
                ? "باقة " + s.NextPlanName + " هتبدأ يوم " + end.ToString("yyyy-MM-dd") + " بدل الباقة الحالية. عشان تختار حاجة تانية لازم التغيير ده يتلغي الأول، كلّم الإدارة." : null;
            // one balance for the whole period (PoolFrom): used up = nothing is left of that plan, so any plan is a new one from today with its
            // full balance; with some left, what he still has counts as the smaller of its days and its messages
            decimal leftShare = decimal.MaxValue;
            if (s.PoolFrom.HasValue)
            {
                int lim = PlanMsgLimit(c, s), used = Db.PlanUsage(c, s.Id).Messages;
                if (used >= lim) { ch.Blocked = waiting; return ch; }
                leftShare = (decimal)(lim - used) / lim;
            }
            if (s.PlanId.Value == p.Id) { ch.Kind = "renew"; ch.StartsAt = end; ch.Blocked = waiting; return ch; }
            if (s.NextPlanId == p.Id) { ch.Kind = "downgrade"; ch.StartsAt = end.AddDays(s.NextDays); return ch; }   // more time on the plan that's already waiting
            var cur = Plan(c, s.PlanId.Value);
            if (cur == null) return ch;   // the current plan was deleted: a fresh start, as before
            ch.CurPrice = PriceFor(c, s, cur); ch.CurDuration = cur.DurationDays;
            decimal curDaily = ch.CurPrice / Math.Max(1, cur.DurationDays), newDaily = ch.NewPrice / Math.Max(1, p.DurationDays);
            ch.Blocked = waiting;
            if (newDaily >= curDaily) { ch.Kind = "upgrade"; ch.Credit = Math.Min(curDaily * ch.Days, s.PoolFrom.HasValue ? ch.CurPrice * leftShare : decimal.MaxValue); ch.Amount = Math.Max(0, Math.Round(newDaily * ch.Days - ch.Credit, 0)); }
            else { ch.Kind = "downgrade"; ch.StartsAt = end; }
            return ch;
        }

        public static Dictionary<string, object> ChangeJson(Change ch, PlanInfo p)
        {
            return new Dictionary<string, object> {
                { "planId", p.Id }, { "kind", ch.Kind }, { "blocked", ch.Blocked }, { "days", ch.Days }, { "amount", ch.Amount }, { "credit", Math.Round(ch.Credit, 0) },
                { "curName", ch.CurName ?? "" }, { "curPrice", ch.CurPrice }, { "curDuration", ch.CurDuration }, { "newPrice", ch.NewPrice }, { "newDuration", ch.NewDuration },
                { "startsAt", ch.StartsAt.ToString("o") },
                // the store's old price for this plan (renewing it, or coming back to it): the regular price, and months left at the old one
                { "regular", ch.Regular }, { "oldLeft", ch.Old != null ? ch.Old.Left : 0 } };
        }

        // the store's plan counts from this moment: what was used before it this month isn't its own (Db.PlanUsage). The merchant's other
        // stores ride this plan (ShopBrands.Ride), so their use so far this month is left out the same way.
        static void CountFromNow(SqlConnection c, SqlTransaction tx, int storeId)
        {
            using (var cmd = Db.Cmd(c, @"MERGE dbo.PlanUsageBase AS b
USING (SELECT g.Id AS StoreId, @m AS Month, ISNULL(u.Messages,0) AS Messages, ISNULL(u.InputTokens,0) AS InputTokens, ISNULL(u.CacheReadTokens,0) AS CacheReadTokens,
         ISNULL(u.CacheWriteTokens,0) AS CacheWriteTokens, ISNULL(u.OutputTokens,0) AS OutputTokens
       FROM dbo.Stores g LEFT JOIN dbo.UsageMonthly u ON u.StoreId = g.Id AND u.Month = @m WHERE g.Id = @s OR g.ParentId = @s) AS x ON b.StoreId = x.StoreId AND b.Month = x.Month
WHEN MATCHED THEN UPDATE SET Messages=x.Messages, InputTokens=x.InputTokens, CacheReadTokens=x.CacheReadTokens,
     CacheWriteTokens=x.CacheWriteTokens, OutputTokens=x.OutputTokens, At=SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT (StoreId, Month, Messages, InputTokens, CacheReadTokens, CacheWriteTokens, OutputTokens)
     VALUES (x.StoreId, x.Month, x.Messages, x.InputTokens, x.CacheReadTokens, x.CacheWriteTokens, x.OutputTokens);", "@s", storeId, "@m", Db.Month))
            { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
        }

        // Starts, extends or schedules a period of plan p (see ChangeFor): history row + the store's plan, end date and monthly limit.
        // A lower plan only waits (Stores.Next*). Returns the new period's end date; startsAt is when it begins.
        public static DateTime Activate(SqlConnection c, StoreInfo s, PlanInfo p, int months, decimal price, decimal paid, string method, string notes, out int subscriptionId, out DateTime startsAt)
        {
            var ch = ChangeFor(c, s, p);
            if (ch.Blocked != null) throw new BadRequestException(ch.Blocked);
            // a full period of a pricier plan (requests sent before upgrades existed) still starts today, as it always did
            var start = startsAt = ch.Kind == "renew" || ch.Kind == "downgrade" ? ch.StartsAt : DateTime.UtcNow;
            int days = p.DurationDays * months;
            var end = start.AddDays(days);
            // leaving a plan that includes WhatsApp for one that doesn't, before it ends: the service keeps the time already paid for
            bool keepWa = ch.Kind == "upgrade" && s.PlanEndsAt.HasValue && WaInPlan(s) && !p.IncludesWa;
            var waKeep = keepWa ? s.PlanEndsAt.Value : DateTime.UtcNow;
            // «عرض الشهرين» (OncePerStore): its balance is for the whole period, from now (PoolFrom). More time on it adds to the balance; a store
            // that has it with a balance a month (before 2026-12-16) keeps that
            int limit = p.TokenLimit; DateTime? pool = p.OncePerStore ? DateTime.UtcNow : (DateTime?)null;
            if (p.OncePerStore)
            {
                limit = p.TokenLimit * Math.Max(1, months);
                if (ch.Kind == "renew") { pool = s.PoolFrom; limit = pool.HasValue ? s.MonthlyTokenLimit + limit : s.MonthlyTokenLimit; }
            }
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Subscriptions(StoreId, PlanId, PlanName, Months, PriceEgp, DiscountEgp, PaidEgp, PaymentMethod, Notes, StartsAt, EndsAt, Kind)
                                             OUTPUT INSERTED.Id VALUES (@s, @p, @n, @m, @price, @disc, @paid, @method, @notes, @start, @end, 'plan')",
                    "@s", s.Id, "@p", p.Id, "@n", p.Name, "@m", months, "@price", price, "@disc", Math.Max(0, price - paid), "@paid", paid,
                    "@method", (object)method ?? DBNull.Value, "@notes", (object)notes ?? DBNull.Value, "@start", start, "@end", end))
                { cmd.Transaction = tx; subscriptionId = (int)cmd.ExecuteScalar(); }
                using (var cmd = ch.Kind == "downgrade"
                    ? Db.Cmd(c, "UPDATE dbo.Stores SET NextPlanId=@p, NextPlanName=@n, NextDays=ISNULL(NextDays,0)+@d WHERE Id=@s", "@p", p.Id, "@n", p.Name, "@d", days, "@s", s.Id)
                    : Db.Cmd(c, @"UPDATE dbo.Stores SET PlanId=@p, PlanName=@n, PlanEndsAt=@end, MonthlyTokenLimit=@l, PoolFrom=@pool, Status='active',
                                    WaUntil=CASE WHEN @kw=1 AND (WaUntil IS NULL OR WaUntil < @wk) THEN @wk ELSE WaUntil END WHERE Id=@s",
                        "@p", p.Id, "@n", p.Name, "@end", end, "@l", limit, "@pool", (object)pool ?? DBNull.Value, "@kw", keepWa, "@wk", waKeep, "@s", s.Id))
                { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                // a plan from nothing (the trial, or after a plan ended): its month starts now, what was used before doesn't count on it
                if (ch.Kind == "new" || (ch.Kind == "upgrade" && (pool.HasValue || s.PoolFrom.HasValue))) CountFromNow(c, tx, s.Id);
                // the note the assistant left on the WhatsApp card when it stopped answering goes with the payment: "the plan ended"
                // (a plan that starts now), "the WhatsApp service ended" (a plan with WhatsApp inside, now or waiting: WaInPlan)
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaStatus=NULL WHERE Id=@s AND ((@now=1 AND WaStatus LIKE @planEnded) OR (@iw=1 AND WaStatus LIKE @waEnded))",
                    "@s", s.Id, "@now", ch.Kind != "downgrade", "@planEnded", "%الباقة خلصت%", "@iw", p.IncludesWa, "@waEnded", "%" + WaAccount.ServiceName + " خلصت%"))
                { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                tx.Commit();
            }
            if (keepWa && (!s.WaUntil.HasValue || s.WaUntil.Value < waKeep)) s.WaUntil = waKeep;
            return end;
        }

        // A period paid for outside Sellybot (Salla's app store, SallaPlan.cs): the plan runs from now to keep, whatever was running or waiting
        // (what that was worth is already in keep). end: the period's own end, for the history. Returns the history row.
        internal static int PaidElsewhere(SqlConnection c, StoreInfo s, PlanInfo p, DateTime start, DateTime end, DateTime keep, decimal paid, string method, string notes)
        {
            int id; bool fresh = !Running(s) || s.PoolFrom.HasValue;
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Subscriptions(StoreId, PlanId, PlanName, Months, PriceEgp, DiscountEgp, PaidEgp, PaymentMethod, Notes, StartsAt, EndsAt, Kind)
                                             OUTPUT INSERTED.Id VALUES (@s, @p, @n, @m, @paid, 0, @paid, @method, @notes, @start, @end, 'plan')",
                    "@s", s.Id, "@p", p.Id, "@n", p.Name, "@m", Math.Max(1, (int)Math.Round((end - start).TotalDays / 30.4)), "@paid", paid, "@method", method, "@notes", notes, "@start", start, "@end", end))
                { cmd.Transaction = tx; id = (int)cmd.ExecuteScalar(); }
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET PlanId=@p, PlanName=@n, PlanEndsAt=@end, MonthlyTokenLimit=@l, PoolFrom=NULL, Status='active', NextPlanId=NULL, NextPlanName=NULL, NextDays=NULL,
                                               WaStatus=CASE WHEN WaStatus LIKE @planEnded OR (@iw=1 AND WaStatus LIKE @waEnded) THEN NULL ELSE WaStatus END WHERE Id=@s",
                    "@p", p.Id, "@n", p.Name, "@end", keep, "@l", p.TokenLimit, "@planEnded", "%الباقة خلصت%", "@iw", p.IncludesWa, "@waEnded", "%" + WaAccount.ServiceName + " خلصت%", "@s", s.Id))
                { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                if (fresh) CountFromNow(c, tx, s.Id);
                tx.Commit();
            }
            return id;
        }

        // A pricier plan right away: same end date, the store pays the price difference for the days left (ChangeFor). Returns the end date.
        public static DateTime Upgrade(SqlConnection c, StoreInfo s, PlanInfo p, decimal amount, decimal paid, string method, string notes, out int subscriptionId)
        {
            var ch = ChangeFor(c, s, p);
            if (ch.Blocked != null) throw new BadRequestException(ch.Blocked);
            // asked while some of a one-balance plan was left (PoolFrom), approved after it ran out: still the plan he paid for
            if (ch.Kind != "upgrade" && !(ch.Kind == "new" && s.PoolFrom.HasValue && Running(s)))
                throw new BadRequestException(ch.Kind == "new" ? "باقة المتجر خلصت، فدي مش ترقية. ارفض الطلب وخلّي صاحب المتجر يطلب الباقة كاشتراك جديد."
                                                                : "الباقة دي مش أعلى من باقة المتجر الحالية.");
            var now = DateTime.UtcNow; var end = s.PlanEndsAt.Value;
            // from a plan that includes WhatsApp to one that doesn't: the service keeps running to the end date already paid for,
            // then it's the monthly service like on any plan
            bool keepWa = WaInPlan(s) && !p.IncludesWa;
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Subscriptions(StoreId, PlanId, PlanName, Months, PriceEgp, DiscountEgp, PaidEgp, PaymentMethod, Notes, StartsAt, EndsAt, Kind)
                                             OUTPUT INSERTED.Id VALUES (@s, @p, @n, 0, @price, @disc, @paid, @method, @notes, @start, @end, 'upgrade')",
                    "@s", s.Id, "@p", p.Id, "@n", p.Name, "@price", amount, "@disc", Math.Max(0, amount - paid), "@paid", paid,
                    "@method", (object)method ?? DBNull.Value, "@notes", (object)notes ?? DBNull.Value, "@start", now, "@end", end))
                { cmd.Transaction = tx; subscriptionId = (int)cmd.ExecuteScalar(); }
                // the balance of a one-balance plan was counted in the price (ChangeFor): the new plan starts with its own, full
                if (s.PoolFrom.HasValue || p.OncePerStore) CountFromNow(c, tx, s.Id);
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET PlanId=@p, PlanName=@n, MonthlyTokenLimit=@l, PoolFrom=@pool, Status='active',
                                             WaUntil=CASE WHEN @kw=1 AND (WaUntil IS NULL OR WaUntil < @end) THEN @end ELSE WaUntil END WHERE Id=@s",
                    "@p", p.Id, "@n", p.Name, "@l", p.TokenLimit, "@pool", p.OncePerStore ? (object)now : DBNull.Value, "@kw", keepWa, "@end", end, "@s", s.Id))
                { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                tx.Commit();
            }
            if (keepWa && (!s.WaUntil.HasValue || s.WaUntil.Value < end)) s.WaUntil = end;
            return end;
        }

        // Drops a lower plan that was waiting, and its payment rows (they never started).
        public static bool CancelNext(SqlConnection c, StoreInfo s)
        {
            if (!s.NextPlanId.HasValue || !s.PlanEndsAt.HasValue) return false;
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = Db.Cmd(c, "DELETE FROM dbo.Subscriptions WHERE StoreId=@s AND Kind='plan' AND PlanId=@p AND StartsAt >= DATEADD(SECOND, -1, @end)",
                    "@s", s.Id, "@p", s.NextPlanId.Value, "@end", s.PlanEndsAt.Value)) { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET NextPlanId=NULL, NextPlanName=NULL, NextDays=NULL WHERE Id=@s", "@s", s.Id)) { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                tx.Commit();
            }
            return true;
        }

        // ---------- extra quota for the current month (when the monthly quota runs out before the month ends) ----------
        public static readonly int[] TopupPcts = { 25, 50, 100 };

        // +X% of the plan's monthly quota for X% of the plan's current monthly price.
        public static Quote TopupQuote(PlanInfo p, int pct, out long units) { return TopupQuote(p, pct, out units, FinalPrice(p)); }
        public static Quote TopupQuote(PlanInfo p, int pct, out long units, decimal monthPrice)
        {
            units = (long)p.TokenLimit * pct / 100;
            decimal total = Math.Max(0, Math.Round(monthPrice * pct / 100m, 0));
            return new Quote { Months = 0, Price = total, Discount = 0, Total = total, Pct = pct };
        }

        // Extra units approved for this store in the current month.
        // A plan with one balance for its whole period (StoreInfo.PoolFrom): everything approved since it started, whatever the month.
        // Messages bought before the count started again this month (PlanUsageBase.At: a new plan) went with the old balance.
        // A merchant's second store: the main store's (one balance for the account, ShopBrands.Ride).
        public static long TopupUnits(SqlConnection c, StoreInfo s)
        {
            int id = s.Payer != null ? s.Payer.Id : s.Id;
            using (var cmd = s.PoolFrom.HasValue
                ? Db.Cmd(c, "SELECT ISNULL(SUM(Units), 0) FROM dbo.PlanRequests WHERE StoreId=@s AND Kind='topup' AND Status='approved' AND DecidedAt>=@f", "@s", id, "@f", s.PoolFrom.Value)
                : Db.Cmd(c, @"SELECT ISNULL(SUM(r.Units), 0) FROM dbo.PlanRequests r WHERE r.StoreId=@s AND r.Kind='topup' AND r.Status='approved' AND r.Month=@m
                              AND NOT EXISTS (SELECT 1 FROM dbo.PlanUsageBase b WHERE b.StoreId=r.StoreId AND b.Month=@m AND b.At > r.DecidedAt)", "@s", id, "@m", Db.Month))
                return Convert.ToInt64(cmd.ExecuteScalar());
        }

        // What the store may use this month: its plan's monthly quota (0 when the plan ended) + extra quota bought for this month.
        public static long TotalLimit(SqlConnection c, StoreInfo s)
        {
            if (Expired(s)) return 0;
            return s.MonthlyTokenLimit + TopupUnits(c, s);
        }

        // ---------- extra messages worked out from the store's own use: enough to reach the end of the month ----------
        // Pace = this month's messages per day (last month's when it's too early to tell and last month was busier),
        // need = pace x days left (+10% to spare) - what's left now, rounded up. Priced at the plan's own rate per unit, in the «رسالة»
        // the store reads (UnitsSmall units, ShownLimit): a reply on bigger data counts Weight() of them.
        public class TopupCalc
        {
            public long Per;                                    // units one «رسالة» takes (UnitsSmall, as ShownLimit counts)
            public int Used, Left, DaysPassed, DaysLeft, Rate, Need, Suggest, Min, Max;
            public decimal PricePerMsg, SuggestPrice;
            public DateTime Until;                              // what the extra messages cover: the month's end, or the plan's end when sooner
            public bool FromLastMonth;
        }
        public const int TopupMinMsgs = 50;

        public static TopupCalc TopupNeed(SqlConnection c, StoreInfo s, PlanInfo p)
        {
            var now = DateTime.UtcNow;
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var monthEnd = monthStart.AddMonths(1);
            var until = s.PlanEndsAt.HasValue && s.PlanEndsAt.Value < monthEnd ? s.PlanEndsAt.Value : monthEnd;
            DateTime? since; var u = Db.PlanUsage(c, s.Id, out since);   // from the plan's start when it started this month
            if (since.HasValue && (s.PoolFrom.HasValue || since.Value > monthStart)) monthStart = since.Value;
            if (s.PoolFrom.HasValue && s.PlanEndsAt.HasValue) until = s.PlanEndsAt.Value;   // one balance: it has to last to the plan's end
            long chars;
            using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(CAST(LEN(Content) AS BIGINT)),0) FROM dbo.KnowledgeItems WHERE StoreId=@s", "@s", s.Id)) chars = Convert.ToInt64(cmd.ExecuteScalar());
            long per = Math.Max(1, Units(c, "UnitsSmall")); double w = Weight(c, chars);   // in the «رسالة» the store reads: a reply on bigger data counts w
            double passed = Math.Max(1, (now - monthStart).TotalDays), rate = u.Messages * w / passed;
            bool last = false;
            if (passed < 5)
            {
                var pm = monthStart.AddMonths(-1);
                var prev = Db.Usage(c, s.Id, pm.ToString("yyyy-MM"));
                double prevRate = prev.Messages * w / DateTime.DaysInMonth(pm.Year, pm.Month);
                if (prevRate > rate) { rate = prevRate; last = true; }
            }
            double daysLeft = Math.Max(0, (until - now).TotalDays);
            int shownUsed, shownLim; Shown(c, s, chars, u.Messages, out shownUsed, out shownLim);
            int left = Math.Max(0, shownLim - shownUsed);
            int need = (int)Math.Ceiling(rate * daysLeft * 1.1) - left;
            int suggest = RoundMsgs(Math.Max(need, TopupMinMsgs));
            decimal ppm = PriceFor(c, s, p) * per / Math.Max(1, p.TokenLimit);   // the store's own monthly price (its old price while it holds)
            return new TopupCalc {
                Per = per, Used = shownUsed, Left = left, DaysPassed = (int)Math.Floor(passed), DaysLeft = (int)Math.Ceiling(daysLeft), Rate = (int)Math.Round(rate),
                Need = Math.Max(0, need), Suggest = suggest, Min = TopupMinMsgs, Max = Math.Max(suggest * 3, (int)Math.Min(int.MaxValue / 2, p.TokenLimit * 2L / per)),
                PricePerMsg = ppm, SuggestPrice = TopupPrice(ppm, suggest), Until = until, FromLastMonth = last };
        }

        // 50s up to 500, 100s up to 3000, then 500s
        public static int RoundMsgs(int n) { int step = n <= 500 ? 50 : n <= 3000 ? 100 : 500; return (Math.Max(1, n) + step - 1) / step * step; }
        // rounded up to 5 EGP, at least 10
        public static decimal TopupPrice(decimal pricePerMsg, int msgs) { return Math.Max(10, Math.Ceiling(pricePerMsg * msgs / 5m) * 5m); }

        public static Dictionary<string, object> NeedJson(TopupCalc n)
        {
            // three ready choices around the suggestion; the owner can also type any number between Min and Max
            var opts = new[] { RoundMsgs(Math.Max(n.Min, n.Suggest / 2)), n.Suggest, RoundMsgs(n.Suggest * 3 / 2) }.Distinct().ToList();
            return new Dictionary<string, object> {
                { "per", n.Per }, { "used", n.Used }, { "left", n.Left }, { "daysPassed", n.DaysPassed }, { "daysLeft", n.DaysLeft }, { "rate", n.Rate },
                { "need", n.Need }, { "suggest", n.Suggest }, { "min", n.Min }, { "max", n.Max }, { "pricePerMsg", Math.Round(n.PricePerMsg, 10) },   // the dashboard prices a typed number the same way (TopupPrice)
                { "until", n.Until.ToString("o") }, { "fromLastMonth", n.FromLastMonth },
                { "options", opts.Select(m => new Dictionary<string, object> { { "msgs", m }, { "price", TopupPrice(n.PricePerMsg, m) }, { "suggest", m == n.Suggest } }).ToList() } };
        }

        // How the suggestion was worked out, in words, kept with the request for the admin
        public static string NeedText(TopupCalc n, int asked)
        {
            var t = "استخدم " + n.Used + " رسالة في " + n.DaysPassed + " يوم (≈ " + n.Rate + " في اليوم" + (n.FromLastMonth ? "، حسب الشهر اللي فات" : "") + ")، " +
                    "وفاضل " + n.DaysLeft + " يوم لحد " + n.Until.ToString("yyyy-MM-dd") + "، وفاضله " + n.Left + " رسالة. " +
                    "محتاج حوالي " + n.Need + " رسالة، واقترحنا " + n.Suggest + (asked != n.Suggest ? "، وهو اختار " + asked : "") + ".";
            return t.Length > 400 ? t.Substring(0, 400) : t;
        }

        // ---------- the free trial counts messages, a plan counts units ----------
        // The trial is one time only: FreeMessages replies within FreeDays of signing up. After that (or once the
        // messages are used) the assistant stops until the store subscribes; it does not come back the next month.
        public static int FreeMessages(SqlConnection c) { return Units(c, "FreeMessages"); }
        // FreeDays = a new sign-up's trial (3 since 2026-12-24, 7 since 2026-12-01, the user). Whoever signed up before TrialOldBefore
        // (the moment the trial-7-days migration ran) keeps the month they were promised: TrialOldDays (30); whoever signed up before
        // TrialMidBefore (the start of 24 Dec 2026, Cairo: migration trial-3-days) keeps the 7 days: TrialMidDays.
        public static int FreeDays(SqlConnection c) { return Units(c, "FreeDays"); }
        public static int TrialDays(SqlConnection c, DateTime createdUtc) { return TrialRule(c)(createdUtc); }
        // the rule read once, for a loop over a reader (no query on the connection while the reader is open)
        public static Func<DateTime, int> TrialRule(SqlConnection c)
        {
            var steps = TrialSteps(c); int now = FreeDays(c);
            return at => { foreach (var st in steps) if (at < st.Key) return st.Value; return now; };
        }
        // the older trials, earliest cutoff first: (signed up before this moment, got this many days)
        static List<KeyValuePair<DateTime, int>> TrialSteps(SqlConnection c)
        {
            var list = new List<KeyValuePair<DateTime, int>>();
            foreach (var k in new[] { "TrialOld", "TrialMid" })
            {
                DateTime before; int days;
                if (DateTime.TryParse(Get(c, k + "Before") ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out before)
                    && int.TryParse(Get(c, k + "Days") ?? "", out days) && days > 0) list.Add(new KeyValuePair<DateTime, int>(before, days));
            }
            list.Sort((a, b) => a.Key.CompareTo(b.Key));
            return list;
        }
        // the same in SQL, for a query over many stores: (CASE WHEN <col> < '...' THEN 30 ELSE 7 END), built from parsed numbers only
        public static string TrialDaysSql(SqlConnection c, string col)
        {
            var steps = TrialSteps(c); string now = FreeDays(c).ToString(CultureInfo.InvariantCulture);
            if (steps.Count == 0) return now;
            var sb = new StringBuilder("(CASE");
            foreach (var st in steps) sb.Append(" WHEN ").Append(col).Append(" < '").Append(st.Key.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)).Append("' THEN ").Append(st.Value.ToString(CultureInfo.InvariantCulture));
            return sb.Append(" ELSE ").Append(now).Append(" END)").ToString();
        }
        // a store with no plan is on the free trial (the admin's own store keeps its unit limit)
        public static bool OnTrial(StoreInfo s) { return !s.PlanId.HasValue && !s.IsAdmin; }
        // from when it started (FreeTrial.cs: picking «المجانية»); not started yet = over at sign-up, so the account stays closed but «باقتي»
        public static DateTime TrialEnds(SqlConnection c, StoreInfo s)
        {
            if (s.Payer != null) return TrialEnds(c, s.Payer);   // a merchant's second store: the main store's trial (ShopBrands.Ride)
            var made = DateTime.SpecifyKind(s.CreatedAt, DateTimeKind.Utc);
            if (!s.TrialAt.HasValue || s.ParentId.HasValue) return made;
            if (s.TrialEndsAt.HasValue) return DateTime.SpecifyKind(s.TrialEndsAt.Value, DateTimeKind.Utc);   // the admin gave it more days
            return TrialClock(c, s).AddDays(TrialDays(c, made));
        }   // a second store not loaded through Db (no Payer) has no trial of its own
        // when its days start counting (FreeTrial.Clock): the first channel link, or TrialWaitDays after it began when nothing was linked
        public static int TrialWaitDays(SqlConnection c) { return Units(c, "TrialWaitDays"); }
        public static DateTime TrialClock(SqlConnection c, StoreInfo s)
        {
            if (s.TrialClockAt.HasValue) return DateTime.SpecifyKind(s.TrialClockAt.Value, DateTimeKind.Utc);
            return DateTime.SpecifyKind(s.TrialAt ?? s.CreatedAt, DateTimeKind.Utc).AddDays(TrialWaitDays(c));
        }
        // a trial whose days haven't started yet: no channel linked, and the wait isn't over (the pages say «من أول ما تربط…», not a date)
        public static bool TrialWaits(SqlConnection c, StoreInfo s)
        {
            if (s.Payer != null) return TrialWaits(c, s.Payer);
            return OnTrial(s) && s.TrialAt.HasValue && !s.TrialClockAt.HasValue && !s.TrialEndsAt.HasValue && !s.ParentId.HasValue && DateTime.UtcNow < TrialClock(c, s);
        }
        // the same in SQL over many stores (p = the table's alias with its dot, or ""): its moved end, or its clock + its days
        public static string TrialEndsSql(SqlConnection c, string p)
        {
            return "ISNULL(" + p + "TrialEndsAt, DATEADD(DAY, " + TrialDaysSql(c, p + "CreatedAt") + ", ISNULL(" + p + "TrialClockAt, DATEADD(DAY, " + TrialWaitDays(c).ToString(CultureInfo.InvariantCulture) + ", " + p + "TrialAt))))";
        }
        public static string TrialWaitsSql(SqlConnection c, string p)
        {
            return "(" + p + "PlanId IS NULL AND " + p + "TrialAt IS NOT NULL AND " + p + "TrialClockAt IS NULL AND " + p + "TrialEndsAt IS NULL AND " + p + "ParentId IS NULL AND DATEADD(DAY, " +
                   TrialWaitDays(c).ToString(CultureInfo.InvariantCulture) + ", " + p + "TrialAt) > SYSUTCDATETIME())";
        }
        public static bool TrialEnded(SqlConnection c, StoreInfo s) { return OnTrial(s) && DateTime.UtcNow >= TrialEnds(c, s); }
        // «محدش يستخدم أي ميزة من غير اشتراك» (the user, 2026-12-01): the trial ended with no plan, or the plan ended. Everything is closed
        // then but «باقتي», support and the account (PlanLock.cs); «متجري» stays open while its own rent runs.
        public static bool Locked(SqlConnection c, StoreInfo s)
        {
            if (s == null || s.IsAdmin) return false;
            return OnTrial(s) ? TrialEnded(c, s) : Expired(s);
        }
        // the trial's replies so far: every month since signing up (30 days can span two calendar months); a merchant's stores share one
        // trial, so it counts the whole group (ShopBrands.Ride)
        public static int TrialUsed(SqlConnection c, StoreInfo s)
        {
            var t = s.Payer ?? s;
            using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(Messages), 0) FROM dbo.UsageMonthly WHERE StoreId IN (SELECT Id FROM dbo.Stores WHERE Id=@s OR ParentId=@s) AND Month >= @m",
                "@s", t.Id, "@m", (t.TrialAt ?? t.CreatedAt).ToString("yyyy-MM", CultureInfo.InvariantCulture)))
                return Convert.ToInt32(cmd.ExecuteScalar());
        }

        // Nothing left? Trial: its days are over or its FreeMessages are used. Plan: this month's units + top-ups (0 once it ended).
        // Sellybot's own assistant (سيلّي, store «sellybot») has no monthly limit (the user, 2026-12-11: «الاكونت بتاعي ملهوش ليميت»);
        // the sample stores are admin stores too but keep their 0 limit, so their chat stays off
        public static bool Unlimited(string slug) { return string.Equals(slug, SiteBot.Slug, StringComparison.OrdinalIgnoreCase); }

        // what a refusal says when the balance is used up: a month's, or the plan's one balance (PoolFrom)
        public static string OverText(StoreInfo s) { return s.PoolFrom.HasValue ? "رصيد باقتك خلص" : "رصيد باقتك خلص الشهر ده"; }
        public static string OverStatus(StoreInfo s, string where)
        {
            return s.PoolFrom.HasValue ? "⚠️ رصيد الباقة خلص، فالمساعد مش بيرد على " + where + " لحد ما تزوّد الرصيد أو تشترك في باقة جديدة."
                : "⚠️ رصيد الشهر خلص، فالمساعد مش بيرد على " + where + " لحد ما تزوّد الرصيد أو يبدأ شهر جديد.";
        }

        public static bool LimitReached(SqlConnection c, StoreInfo s)
        {
            if (Unlimited(s.Slug)) return false;
            if (OnTrial(s)) return TrialEnded(c, s) || TrialUsed(c, s) >= FreeMessages(c);
            return Db.PlanUsage(c, s.Id).Messages >= PlanMsgLimit(c, s);
        }

        // This month for the dashboard, in messages. On a plan the units left are turned into messages at this store's
        // own cost per message: its real average after 10 messages, before that by its data size (as on the plans tab).
        public static Dictionary<string, object> UsageJson(SqlConnection c, StoreInfo s, UsageInfo u, long chars)
        {
            long limit = TotalLimit(c, s);
            bool trial = OnTrial(s);
            int msgLimit, left, shownUsed = 0; double pct;
            Dictionary<string, object> trialInfo = null;
            if (trial)
            {
                int used = TrialUsed(c, s);
                var ends = TrialEnds(c, s);
                var t = s.Payer ?? s;   // a merchant's second store: the main store's trial (ShopBrands.Ride)
                bool ended = DateTime.UtcNow >= ends;
                msgLimit = FreeMessages(c);
                left = ended ? 0 : Math.Max(0, msgLimit - used);
                pct = ended ? 100 : used * 100.0 / msgLimit;
                trialInfo = new Dictionary<string, object> {
                    { "trialUsed", used }, { "trialEnds", ends.ToString("o") }, { "trialEnded", ended }, { "trialDays", t.ParentId.HasValue ? 0 : TrialDays(c, DateTime.SpecifyKind(t.CreatedAt, DateTimeKind.Utc)) },
                    // its days wait for the first channel link (FreeTrial.Clock): all of them are still ahead
                    { "trialWaits", TrialWaits(c, s) },
                    { "trialDaysLeft", ended ? 0 : TrialWaits(c, s) ? TrialDays(c, DateTime.SpecifyKind(t.CreatedAt, DateTimeKind.Utc)) : t.TrialEndsAt.HasValue ? (int)Math.Ceiling((ends - DateTime.UtcNow).TotalDays) : Math.Min(TrialDays(c, DateTime.SpecifyKind(t.CreatedAt, DateTimeKind.Utc)), (int)Math.Ceiling((ends - DateTime.UtcNow).TotalDays)) },   // never more than the trial (it starts 2 s after a «ابدأ مجانًا» sign-up)
                    // «المجانية» (FreeTrial.cs): started, or still to pick (a web sign-up; once per store)
                    { "trialStarted", s.TrialAt.HasValue }, { "trialCan", FreeTrial.Cant(s) == null } };
            }
            else
            {
                // in the plan card's «رسالة» («استخدمت 2,551 من 3,000»): a reply on bigger data counts Weight() of them
                Shown(c, s, chars, u.Messages, out shownUsed, out msgLimit);
                left = Math.Max(0, msgLimit - shownUsed);
                pct = msgLimit > 0 ? shownUsed * 100.0 / msgLimit : 100;
            }
            var d = new Dictionary<string, object> {
                { "month", Db.Month }, { "messages", u.Messages }, { "used", u.Weighted }, { "limit", limit }, { "extra", TopupUnits(c, s) },
                { "trial", trial }, { "msgLimit", msgLimit }, { "msgLeft", left }, { "pct", Math.Min(100, Math.Round(pct, 1)) },
                // «messages» = the assistant's replies; «msgUsed» = what they took of the balance (more than one each on bigger data: weight)
                { "msgUsed", trial ? TrialUsed(c, s) : shownUsed }, { "weight", trial ? 1.0 : Math.Round(Weight(c, chars), 2) },
                { "dataSize", chars <= SmallChars ? "small" : chars <= 150000 ? "medium" : "large" },
                // one balance for the plan's whole period (StoreInfo.PoolFrom), not a month's: every page says it so
                { "pool", !trial && s.PoolFrom.HasValue }, { "poolFrom", !trial && s.PoolFrom.HasValue ? s.PoolFrom.Value.ToString("o") : "" } };
            if (trialInfo != null) foreach (var kv in trialInfo) d[kv.Key] = kv.Value;
            return d;
        }

        public static Dictionary<string, object> RequestJson(SqlDataReader r)
        {
            return new Dictionary<string, object>
            {
                { "kind", r["Kind"] as string ?? "plan" }, { "units", r["Units"] == DBNull.Value ? 0L : Convert.ToInt64(r["Units"]) }, { "month", r["Month"] as string ?? "" },
                { "id", r["Id"] }, { "storeId", r["StoreId"] }, { "planId", r["PlanId"] }, { "plan", r["PlanName"] }, { "months", r["Months"] },
                { "price", r["PriceEgp"] }, { "discount", r["DiscountEgp"] }, { "amount", r["AmountEgp"] },
                { "method", r["PaymentMethod"] as string ?? "" }, { "ref", r["PaymentRef"] as string ?? "" }, { "refNo", r["RefNo"] as string ?? "" }, { "note", r["Note"] as string ?? "" },
                { "status", r["Status"] }, { "adminNote", r["AdminNote"] as string ?? "" },
                { "at", Iso(r["CreatedAt"]) }, { "decidedAt", Iso(r["DecidedAt"]) },
                // what an approval made (Subscriptions.Id), so «باقتي» can show its dates next to the request
                { "subscriptionId", r["SubscriptionId"] == DBNull.Value ? 0 : Convert.ToInt32(r["SubscriptionId"]) },
                // the WhatsApp service with this request (or the whole request, kind "wa"): its share of the amount and the number to link
                { "wa", r["WaAddon"] is bool && (bool)r["WaAddon"] }, { "waAmount", r["WaEgp"] == DBNull.Value ? 0m : (decimal)r["WaEgp"] }, { "waPhone", r["WaPhone"] as string ?? "" },
                // how many WhatsApp numbers it's for (WaLines.cs; 0 = from before, one number)
                { "waCount", r["WaCount"] is int ? (int)r["WaCount"] : 0 },
                // its type when it was sent (new / renew / upgrade / downgrade / wa-new / wa-renew / topup); extra messages: how many, and how we worked them out
                { "what", r["What"] as string ?? "" }, { "msgs", r["Msgs"] == DBNull.Value ? 0 : (int)r["Msgs"] }, { "calc", r["Calc"] as string ?? "" },
                // a rent for more than one of the merchant's stores (ShopBrands.cs): ",12,15,", and how many
                { "shopIds", ShopBrands.Col(r, "ShopIds") ?? "" }, { "shopCount", (ShopBrands.Col(r, "ShopIds") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Length },
                // «دعوة تاجر»: how many invites it took (RefMonths, the name from when each was a month), and how much it took off (Referral.cs)
                // «كوبون خصم» (PlanCoupons.cs): its code and how much it took off
                { "couponCode", r["CouponCode"] as string ?? "" }, { "couponAmount", r["CouponEgp"] == DBNull.Value ? 0m : (decimal)r["CouponEgp"] },
                // «🎁 هدية الأبلكيشن» (AppGift.cs): the code was the owner's own app gift: the phone and app version ("ios 1.1.1"), and when it was made
                { "couponApp", r["CouponApp"] as string ?? "" }, { "couponAppAt", Iso(r["CouponAppAt"]) },
                { "refMonths", r["RefMonths"] == DBNull.Value ? 0 : (int)r["RefMonths"] }, { "refAmount", r["RefEgp"] == DBNull.Value ? 0m : (decimal)r["RefEgp"] },
                // «السعر القديم»: the monthly old price this request got (0 = none), and how many months are left at it after this one
                { "oldPrice", r["OldPrice"] == DBNull.Value ? 0m : (decimal)r["OldPrice"] }, { "oldLeft", r["OldLeft"] == DBNull.Value ? 0 : (int)r["OldLeft"] },
                // paid by card (XPay.cs): the currency and amount on the card's page, and when it was paid
                { "payCur", r["PayCur"] as string ?? "" }, { "payAmount", r["PayAmount"] == DBNull.Value ? 0m : (decimal)r["PayAmount"] }, { "cardPaidAt", Iso(r["XpPaidAt"]) },
            };
        }

        // ---------- the payment's reference number (الرقم المرجعي) ----------
        // As typed: Arabic-Indic digits become 0-9, letters go upper case, spaces/dashes/anything else drop out.
        public static string NormRef(string v)
        {
            var sb = new StringBuilder();
            foreach (var ch in v ?? "")
            {
                if (ch >= '٠' && ch <= '٩') sb.Append((char)('0' + (ch - '٠')));
                else if (ch >= '۰' && ch <= '۹') sb.Append((char)('0' + (ch - '۰')));
                else if (ch < 128 && char.IsLetterOrDigit(ch)) sb.Append(char.ToUpperInvariant(ch));
            }
            return sb.ToString();
        }
        public static bool RefLooksRight(string norm) { return norm.Length >= 6 && norm.Length <= 30; }   // English letters and/or digits
        // A phone number typed where the reference goes (the user, 2026-11-30: several merchants sent a request before paying, with our own
        // transfer number 01229391155 as «الرقم المرجعي»). null = fine, otherwise what to tell them. An 11-digit 01x number is always a phone;
        // the 20… form only when it's one of Sellybot's numbers or the owner's own (a real 12-digit reference may start with 201).
        // The known numbers are caught with a digit more, less or wrong too (the user, 2026-12-15: request 16 came with 012293911550, our
        // transfer number and a 0 after it). Only against known numbers: a real reference is often 12 digits that start with 0.
        static bool NearPhone(string norm, string known)
        {
            if (!norm.All(ch => ch >= '0' && ch <= '9') || norm.Length < 9 || norm.Length > 15) return false;
            var d = new string((known ?? "").Where(ch => ch >= '0' && ch <= '9').ToArray());
            if (d.Length < 10) return false;
            var core = d.Substring(d.Length - 10); var k = "0" + core;
            if (norm.Contains(core)) return true;
            int min = Math.Min(norm.Length, k.Length), p = 0, t = 0;
            while (p < min && norm[p] == k[p]) p++;
            while (t < min - p && norm[norm.Length - 1 - t] == k[k.Length - 1 - t]) t++;
            return Math.Max(norm.Length, k.Length) - p - t <= 1;
        }
        public static string RefPhoneWhy(SqlConnection c, string norm, string ownerPhone)
        {
            if (string.IsNullOrEmpty(norm)) return null;
            Func<string, string> local = p =>
            {
                var d = new string((p ?? "").Where(char.IsDigit).ToArray());
                if (d.StartsWith("0020")) d = d.Substring(2);
                if (d.Length == 12 && d.StartsWith("201")) d = "0" + d.Substring(2);
                else if (d.Length == 10 && d.StartsWith("1")) d = "0" + d;
                return d;
            };
            bool mobile = norm.Length == 11 && norm.StartsWith("01") && "0125".IndexOf(norm[2]) >= 0 && norm.All(char.IsDigit);
            var mine = local(norm);
            var pay = local(Get(c, "PayNumber")); var wa = local(Get(c, "WhatsApp"));
            bool isPay = NearPhone(norm, pay), ours = isPay || NearPhone(norm, wa);
            if (isPay)
                return pay + " ده رقمنا اللي بتحوّل عليه، مش الرقم المرجعي. حوّل المبلغ الأول، وبعد التحويل هيظهرلك «الرقم المرجعي» في InstaPay أو في رسالة التحويل: اكتبه هنا وابعت الطلب.";
            if (ours || mobile || (mine.Length == 11 && mine == local(ownerPhone)) || NearPhone(norm, ownerPhone))
                return "ده رقم موبايل، مش الرقم المرجعي. الرقم المرجعي بيظهرلك بعد ما التحويل يتم، في InstaPay أو في رسالة التحويل. لو لسه ماحوّلتش، حوّل الأول وبعدين ابعت الطلب.";
            return null;
        }
        // already backing a request that is waiting or was approved (UX_PlanRequests_RefNo enforces the same)
        public static bool RefUsed(SqlConnection c, string norm)
        {
            // plan requests and the council's top-ups share it: one transfer pays for one thing
            using (var cmd = Db.Cmd(c, @"SELECT (SELECT COUNT(*) FROM dbo.PlanRequests WHERE RefNo = @r AND Status IN ('pending', 'approved'))
                                              + (SELECT COUNT(*) FROM dbo.CouncilTopups WHERE RefNo = @r AND Status IN ('pending', 'approved'))", "@r", norm)) return (int)cmd.ExecuteScalar() > 0;
        }
        public const string RefUsedMessage = "الرقم المرجعي ده اتسجل قبل كده في طلب تاني، وكل دفعة ليها رقم واحد بس. اتأكد إنك كاتبه صح، ولو متأكد منه كلّمنا.";

        // ---------- what a store may use ----------
        public static bool Expired(StoreInfo s) { return s.PlanId.HasValue && s.PlanEndsAt.HasValue && s.PlanEndsAt.Value < DateTime.UtcNow; }
        public static int EffectiveLimit(StoreInfo s) { return Expired(s) ? 0 : s.MonthlyTokenLimit; }

        public static Dictionary<string, object> StorePlan(StoreInfo s)
        {
            if (!s.PlanId.HasValue) return new Dictionary<string, object> { { "name", null } };
            int days = s.PlanEndsAt.HasValue ? (int)Math.Ceiling((s.PlanEndsAt.Value - DateTime.UtcNow).TotalDays) : 0;
            return new Dictionary<string, object>
            {
                { "id", s.PlanId.Value }, { "name", s.PlanName ?? "" }, { "endsAt", s.PlanEndsAt.HasValue ? s.PlanEndsAt.Value.ToString("o") : "" },
                { "daysLeft", Math.Max(0, days) }, { "expired", Expired(s) },
                // a lower plan waiting for this one to end
                { "next", s.NextPlanId.HasValue && s.PlanEndsAt.HasValue ? new Dictionary<string, object> {
                    { "id", s.NextPlanId.Value }, { "name", s.NextPlanName ?? "" }, { "startsAt", s.PlanEndsAt.Value.ToString("o") },
                    { "endsAt", s.PlanEndsAt.Value.AddDays(s.NextDays).ToString("o") }, { "days", s.NextDays } } : null },
            };
        }

        public static string Iso(object v) { return v == null || v == DBNull.Value ? "" : DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc).ToString("o"); }
    }

    // ---------- super admin login cookie (separate from store owners' cookie and signing key) ----------
    static class AdminAuth
    {
        const string Cookie = "sb_admin";
        static string Sign(string payload)
        {
            var s = Web.Setting("AuthSecret");
            if (s == null || s.Length < 32) throw new InvalidOperationException("AuthSecret is not configured");
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes("superadmin|" + s))) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(payload)));
        }

        public static void SignIn(HttpContext ctx, int id)
        {
            long exp = DateTimeOffset.UtcNow.AddHours(12).ToUnixTimeSeconds();
            string payload = id + "|" + exp;
            var c = new HttpCookie(Cookie, payload + "|" + Sign(payload)) { HttpOnly = true, Secure = ctx.Request.IsSecureConnection, Path = "/", Expires = DateTime.UtcNow.AddHours(12) };
            c.SameSite = SameSiteMode.Strict;
            ctx.Response.Cookies.Add(c);
        }

        public static void SignOut(HttpContext ctx) { ctx.Response.Cookies.Add(new HttpCookie(Cookie, "") { HttpOnly = true, Path = "/", Expires = DateTime.UtcNow.AddDays(-1) }); }

        public static int? Current(HttpContext ctx) { DateTime issued; return Current(ctx, out issued); }

        // The one check every admin endpoint uses: a signed cookie, the admin still there, and the sign-in not ended since it was
        // given («اخرج من الأجهزة التانية» or a new password set Admins.SignedOutAt).
        public static int? Valid(HttpContext ctx, SqlConnection c)
        {
            DateTime issued; var id = Current(ctx, out issued); if (!id.HasValue) return null;
            using (var cmd = Db.Cmd(c, "SELECT SignedOutAt FROM dbo.Admins WHERE Id=@id", "@id", id.Value))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                if (r[0] is DateTime && issued < (DateTime)r[0]) return null;
            }
            return id;
        }
        public static int? Current(HttpContext ctx, out DateTime issued)
        {
            var c = ctx.Request.Cookies[Cookie];
            return Check(c == null ? null : c.Value, out issued);
        }

        // the cookie's value -> the admin's id while it's signed and not expired; issued = when it was given (12 hours before it ends).
        // The admin app's SignalR hub (AdminLive.cs) checks the same cookie.
        public const string CookieName = Cookie;
        public static int? Check(string value, out DateTime issued)
        {
            issued = DateTime.MinValue;
            if (string.IsNullOrEmpty(value)) return null;
            var p = value.Split('|');
            if (p.Length != 3) return null;
            var expected = Sign(p[0] + "|" + p[1]);
            if (expected.Length != p[2].Length) return null;
            int diff = 0;
            for (int i = 0; i < expected.Length; i++) diff |= expected[i] ^ p[2][i];
            long exp; int id;
            if (diff != 0 || !long.TryParse(p[1], out exp) || exp < DateTimeOffset.UtcNow.ToUnixTimeSeconds() || !int.TryParse(p[0], out id)) return null;
            issued = DateTimeOffset.FromUnixTimeSeconds(exp).UtcDateTime.AddHours(-12);
            return id;
        }
    }

    // api/superadmin.ashx?action=...
    public class SuperAdminHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }

        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
            bool post = req.HttpMethod == "POST";
            if (post && !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    var b = post ? Web.Body(req, action == "pay-qr" ? 1500000 : action == "merchants-send" ? 400000 : 30000) : new Dictionary<string, object>();   // pay-qr carries a picture

                    if (action == "login" && post)
                    {
                        if (!Web.Allow("sa-login:" + Web.Ip(req), 8, TimeSpan.FromMinutes(15))) { Web.Error(res, 429, "rate_limited", "محاولات كتير، استنى ربع ساعة وجرّب تاني."); return; }
                        var user = (Web.Str(b, "username", 50) ?? "").ToLowerInvariant();
                        var pass = Web.Str(b, "password", 200) ?? "";
                        int id = 0; string hash = null;
                        using (var cmd = Db.Cmd(c, "SELECT Id, PasswordHash FROM dbo.Admins WHERE Username = @u", "@u", user))
                        using (var r = cmd.ExecuteReader()) if (r.Read()) { id = (int)r[0]; hash = (string)r[1]; }
                        string acct = Web.AccountKey(user);
                        if (Web.Over(acct, Web.AccountTries, Web.AccountWindow)) { Web.Error(res, 429, "rate_limited", Web.AccountBusy); return; }
                        if (hash == null || !Web.CheckPassword(pass, hash)) { Web.Miss(acct, Web.AccountWindow); Web.Error(res, 401, "bad_login", "اسم المستخدم أو الباسورد غلط."); return; }
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.Admins SET LastLoginAt = SYSUTCDATETIME() WHERE Id = @id", "@id", id)) cmd.ExecuteNonQuery();
                        AdminAuth.SignIn(ctx, id);
                        bool isDefault;
                        using (var cmd = Db.Cmd(c, "SELECT DefaultPassword FROM dbo.Admins WHERE Id = @id", "@id", id)) isDefault = (bool)cmd.ExecuteScalar();
                        var ok = new Dictionary<string, object> { { "ok", true }, { "username", user }, { "defaultPassword", isDefault } };
                        // the admin app asks for its own long sign-in on this device (AdminApp.cs); the web page doesn't send "device"
                        var dev = Web.Str(b, "device", 80);
                        if (!string.IsNullOrWhiteSpace(dev)) { ok["deviceToken"] = AdminApp.NewDevice(c, id, dev, Web.Str(b, "platform", 12), Web.Str(b, "version", 20)); ok["appMin"] = AdminApp.MinVersion(c); }
                        Web.Json(res, 200, ok);
                        return;
                    }
                    if (action == "logout" && post) { AdminApp.DeviceLogout(c, Web.Str(b, "device", 100)); AdminAuth.SignOut(ctx); Web.Json(res, 200, new { ok = true }); return; }
                    // the admin app (mobile-app/): its own long sign-in per device, and the errors it hits (AdminApp.cs)
                    if (action == "device-login" && post) { AdminApp.DeviceLogin(ctx, c, b, res); return; }
                    if (action == "app-error" && post) { AdminApp.AppError(req, b, res); return; }

                    // ---- everything below needs a signed-in super admin ----
                    DateTime issued;
                    var adminId = AdminAuth.Current(ctx, out issued);
                    string adminName = null; bool defaultPassword = false;
                    if (adminId.HasValue)
                        using (var cmd = Db.Cmd(c, "SELECT Username, DefaultPassword, SignedOutAt FROM dbo.Admins WHERE Id = @id", "@id", adminId.Value))
                        using (var r = cmd.ExecuteReader())
                            // «اخرج من الأجهزة التانية» (AdminApp.cs) ends every sign-in given before it
                            if (r.Read() && !(r["SignedOutAt"] is DateTime && issued < (DateTime)r["SignedOutAt"])) { adminName = (string)r[0]; defaultPassword = (bool)r[1]; }
                    if (adminName == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    Db.RollOverPlans(c);   // lower plans whose turn came show as the store's plan in every list

                    switch (action)
                    {
                        case "me": Web.Json(res, 200, new Dictionary<string, object> { { "username", adminName }, { "defaultPassword", defaultPassword }, { "appMin", AdminApp.MinVersion(c) } }); return;
                        // the admin app (AdminApp.cs): badge counts, what's new since it last looked, its devices, Apple's push service
                        case "badges": Web.Json(res, 200, AdminApp.Badges(c)); return;
                        case "events": Web.Json(res, 200, AdminApp.Since(c, req.QueryString["since"]).Json()); return;
                        case "feed": Web.Json(res, 200, AdminApp.Recent(c)); return;   // the app's bell
                        case "devices": Web.Json(res, 200, AdminApp.Devices(c, adminId.Value, req.QueryString["device"])); return;
                        case "device-revoke": if (!post) break; AdminApp.Revoke(c, adminId.Value, b, res); return;
                        case "devices-out": if (!post) break; AdminApp.OthersOut(ctx, c, adminId.Value, b, res); return;
                        case "device-push": if (!post) break; AdminApp.SetPush(c, adminId.Value, b, res); return;
                        case "apns": if (post) Apns.Save(c, b, res); else Web.Json(res, 200, Apns.Status(c)); return;
                        case "selly-capi": if (post) SellyAds.Save(c, b, res); else Web.Json(res, 200, SellyAds.Status(c)); return;   // «📣 قياس تسجيلات Sellybot» (SellyAds.cs)
                        case "apns-test": if (!post) break; Apns.Test(c, adminId.Value, res); return;
                        case "overview": Web.Json(res, 200, Overview(c)); return;
                        case "jobs": Web.Json(res, 200, Jobs.Stats(c)); return;
                        // «📕 ملفات PDF» (PdfKept.cs): the PDFs that didn't go in whole, why, read again on our balance, the file, delete
                        case "pdf-kept": Web.Json(res, 200, PdfKept.Admin(c, req)); return;
                        case "pdf-file": PdfKept.Serve(c, req, res); return;
                        case "pdf-reread": if (!post) break; PdfKept.Reread(c, b, res); return;
                        case "pdf-delete": if (!post) break; PdfKept.Delete(c, b, res); return;   // «⏱️ الشغل التلقائي» (Jobs.cs)
                        case "money": Web.Json(res, 200, Finance.Report(c, AdminPage.Num(req), req.QueryString["f"], req.QueryString["q"])); return;   // «💰 المكسب والتكلفة» (Finance.cs)
                        case "money-settings": if (!post) break; Finance.Save(c, b, res, AdminPage.Num(req), req.QueryString["f"], req.QueryString["q"]); return;
                        case "plans": Web.Json(res, 200, new Dictionary<string, object> { { "plans", Billing.Plans(c, true).Select(p => Billing.PlanJson(c, p, true)).ToList() }, { "usdRate", Billing.UsdRate(c) } }); return;
                        case "plan-save": if (!post) break; PlanSave(c, b, res); return;
                        case "plan-delete": if (!post) break; PlanDelete(c, b, res); return;
                        case "coupons": Web.Json(res, 200, PlanCoupons.List(c)); return;                      // «🏷️ كوبونات الخصم» (PlanCoupons.cs)
                        case "coupon-make": if (!post) break; PlanCoupons.Make(c, b, res); return;
                        case "coupon-active": if (!post) break; PlanCoupons.SetActive(c, b, res); return;
                        case "app-gift": if (post) AppGift.Save(c, b, res, AdminPage.Num(req), AdminPage.Q(req)); else Web.Json(res, 200, AppGift.Admin(c, AdminPage.Num(req), AdminPage.Q(req))); return;   // «🎁 كود هدية الأبلكيشن» (AppGift.cs)
                        case "stores": Web.Json(res, 200, Stores(c)); return;
                        case "store": StoreDetail(c, req, res); return;
                        case "shopify-app-save": if (!post) break; ShopifyApp.AdminSave(c, b, res, WaAccount.Origin(req)); return;   // «أبلكيشن شوبي فاي من حسابنا» (ShopifyApp.cs)
                        case "shopify-app-clear": if (!post) break; ShopifyApp.AdminClear(c, b, res, WaAccount.Origin(req)); return;
                        case "store-create": if (!post) break; StoreCreate(c, b, res); return;
                        case "store-update": if (!post) break; StoreUpdate(c, b, res); return;
                        case "store-bot": if (!post) break; BotStop.Admin(c, b, res); return;   // «وقّف ردود المساعد» in the store's box
                        case "store-pause": if (!post) break; Pause.Admin(c, b, res); return;   // «⏸️ إيقاف مؤقت» in the store's box
                        case "stores-pause": if (!post) break; Pause.AdminMany(c, b, res); return;   // the ticked stores together
                        case "stores-wipe": if (!post) break; Web.Json(res, 200, new Dictionary<string, object> { { "stores", StoreWipe.Many(c, StoreWipe.Ids(b)) } }); return;   // what «احذفهم» takes, a line per store
                        case "store-password": if (!post) break; StorePassword(c, b, res); return;
                        case "store-delete": if (!post) break; StoreDelete(c, b, res); return;
                        case "store-wipe": { var ws = Web.Int(b, "id") is int wi ? Db.StoreById(c, wi) : null; if (ws == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; } Web.Json(res, 200, StoreWipe.Info(c, ws)); return; }   // what «حذف المتجر» takes with it
                        case "store-login": if (!post) break; StoreLogin(ctx, c, b, res); return;
                        case "subscribe": if (!post) break; Subscribe(c, b, res); return;
                        case "subscription-cancel": if (!post) break; SubscriptionCancel(c, b, res); return;
                        case "next-cancel": if (!post) break; NextCancel(c, b, res); return;
                        case "ad-visit": if (!post) break; AdVisits.Admin(c, b, res); return;   // what kind of business it is, and the code from the ads' page (AdVisits.cs)
                        case "wa-free": if (!post) break; WaFree(c, b, res); return;   // «🎁 أيام الواتساب ببلاش»: more days, or end them
                        case "shop-free": if (!post) break; ShopFree(c, b, res); return;   // «🛍️ متجري ببلاش» in the store's box: more free days, or end them
                        case "trial-extend": if (!post) break; TrialExtend(c, b, res); return;   // «⏳ زوّد أيام التجربة» in the store's box
                        case "wa-trace":   // «🩺 مشاكل الواتساب» (WaTrace.cs): ?store=<slug> (default Sellybot's own) &problems=1 &q=<number>
                        {
                            var ts = Db.StoreBySlug(c, (req.QueryString["store"] ?? "").Trim().ToLowerInvariant() is string tsl && tsl.Length > 0 ? tsl : SiteBot.Slug);
                            if (ts == null) { Web.Error(res, 404, "not_found", "مفيش متجر باللينك ده."); return; }
                            var tj = WaTrace.Json(c, ts.Id, req.QueryString["problems"] == "1", req.QueryString["q"]);
                            tj["store"] = new Dictionary<string, object> { { "slug", ts.Slug }, { "name", ts.Name }, { "number", ts.WaNumber ?? "" }, { "status", ts.WaStatus ?? "" }, { "on", ts.WaEnabled } };
                            Web.Json(res, 200, tj); return;
                        }
                        case "subscription-delete": if (!post) break; SubscriptionDelete(c, b, res); return;
                        case "subscriptions": Web.Json(res, 200, Subscriptions(c, req.QueryString["q"], req.QueryString["f"], AdminPage.Num(req))); return;
                        case "requests": { int rid; Web.Json(res, 200, Requests(c, req.QueryString["status"], req.QueryString["q"], int.TryParse(req.QueryString["id"], out rid) ? rid : (int?)null, req.QueryString["f"], AdminPage.Num(req))); return; }
                        // the owner hears of the decision on WhatsApp and in the phone app (PlanTell, from RequestDecide's answer)
                        case "request-approve": if (!post) break; RequestDecide(c, b, res, true); return;
                        case "request-reject": if (!post) break; RequestDecide(c, b, res, false); return;
                        case "tickets": { int tp; if (!int.TryParse(req.QueryString["page"], out tp)) tp = 1; Web.Json(res, 200, TicketsPage(c, req.QueryString["status"], req.QueryString["q"], tp)); return; }
                        case "ticket": TicketDetail(c, req, res); return;
                        case "ticket-reply": if (!post) break; TicketReply(c, b, res); return;
                        case "ticket-status": if (!post) break; TicketStatus(c, b, res); return;
                        case "settings": if (post) SettingsSave(c, b, res); else Web.Json(res, 200, SettingsGet(c)); return;
                        case "app-version": if (post) AppVersion.AdminSave(c, b, res); else Web.Json(res, 200, AppVersion.AdminJson(c)); return;   // «📱 تحديث الأبلكيشن»
                        case "pay-qr": if (post) PayQrUpload(c, b, res); else if (!Billing.PayQrServe(c, res)) Web.Error(res, 404, "not_found"); return;
                        // «👥 التجار» (MerchantReach.cs): their numbers and activity, a message to them from Sellybot's WhatsApp, the welcome message
                        case "merchants": Web.Json(res, 200, MerchantReach.List(c)); return;
                        // «🎯 من الإعلان للاشتراك» (Funnel.cs): the steps from a visit to a paid plan, and what's wrong with them
                        case "funnel": { int fd; Web.Json(res, 200, Funnel.Json(c, int.TryParse(req.QueryString["days"], out fd) ? fd : 14, req.QueryString["brief"] == "1")); return; }
                        case "merchants-send": if (!post) break; MerchantReach.Send(c, b, res); return;
                        case "app-notify": if (post) AppNotify.Send(c, adminId, b, res); else Web.Json(res, 200, AppNotify.State(c)); return;   // «🔔 إشعار للأبلكيشن»
                        case "merchants-results": MerchantReach.Results(c, req, res); return;
                        case "store-wa": if (!post) break; MerchantReach.ToOne(c, b, res); return;   // «📱 ابعتله واتساب» in the store's box
                        case "merchants-control": if (!post) break; MerchantReach.Control(c, b, res); return;
                        // the WhatsApp offers' pace for every store and Sellybot's own number: batches, the gap inside one, the rest, a day's cap
                        case "bc-pace": Offers.PaceApi(c, post ? b : null, res); return;
                        case "welcome": if (post) MerchantReach.WelcomeSave(c, b, res); else Web.Json(res, 200, MerchantReach.WelcomeJson(c)); return;
                        case "hellos": if (post) MerchantHello.Save(c, b, res); else Web.Json(res, 200, MerchantHello.Json(c)); return;   // «رسايل الترحيب بعد الربط»
                        // «⭐ آراء التجار» (SellyReviews.cs): the merchants' reviews of Sellybot, public only once approved here
                        case "reviews": Web.Json(res, 200, SellyReviews.AdminGet(c, req)); return;
                        case "review-set": if (!post) break; SellyReviews.AdminSet(c, b, req, res); return;
                        case "review-delete": if (!post) break; SellyReviews.AdminDelete(c, b, req, res); return;
                        // «📞 تجارب محتاجة مكالمة» (TrialCalls.cs): new trials with no channel and the «ظبطهولي» asks, 10 a page; «✓ اتكلمت معاه»
                        case "trial-calls": { int cp; Web.Json(res, 200, TrialCalls.Page(c, req.QueryString["f"], req.QueryString["q"], int.TryParse(req.QueryString["page"], out cp) ? cp : 1, req.QueryString["brief"] == "1", req.QueryString["ids"] == "1")); return; }
                        case "trial-call": if (!post) break; TrialCalls.Act(c, adminName, b, res); return;
                        case "password": if (!post) break; ChangePassword(ctx, c, adminId.Value, b, res); return;
                    }
                    Web.Error(res, 404, "unknown_action");
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601) { Web.Error(res, 409, "taken", "المعرّف أو الإيميل مستخدم بالفعل."); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        static decimal? DecOf(Dictionary<string, object> b, string key)
        {
            object v;
            if (!b.TryGetValue(key, out v) || v == null || Convert.ToString(v).Trim() == "") return null;
            decimal d;
            return decimal.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Number, CultureInfo.InvariantCulture, out d) ? d : (decimal?)null;
        }
        static bool BoolOf(Dictionary<string, object> b, string key) { object v; return b.TryGetValue(key, out v) && v is bool && (bool)v; }
        static int FreeLimit() { int v; return int.TryParse(Web.Setting("FreeMonthlyTokenLimit", "300000"), out v) ? v : 300000; }
        static string MonthStart() { var n = DateTime.UtcNow; return new DateTime(n.Year, n.Month, 1).ToString("yyyy-MM-dd"); }

        // ---------- overview ----------
        static Dictionary<string, object> Overview(SqlConnection c)
        {
            var rate = Billing.UsdRate(c);
            var now = DateTime.UtcNow;
            Func<string, object[], object> scalar = (sql, ps) => { using (var cmd = Db.Cmd(c, sql, ps)) return cmd.ExecuteScalar(); };
            // the merchants only: not Sellybot's own account nor the sample stores (ShopDemo.cs), as in the stores list (the user, 2026-12-17)
            int stores = Convert.ToInt32(scalar("SELECT COUNT(*) FROM dbo.Stores WHERE IsAdmin = 0", new object[0]));
            int newStores = Convert.ToInt32(scalar("SELECT COUNT(*) FROM dbo.Stores WHERE IsAdmin = 0 AND CreatedAt >= @m", new object[] { "@m", MonthStart() }));
            int active = Convert.ToInt32(scalar("SELECT COUNT(*) FROM dbo.Stores WHERE PlanId IS NOT NULL AND PlanEndsAt >= SYSUTCDATETIME()", new object[0]));
            int expiring = Convert.ToInt32(scalar("SELECT COUNT(*) FROM dbo.Stores WHERE PlanId IS NOT NULL AND PlanEndsAt >= SYSUTCDATETIME() AND PlanEndsAt < DATEADD(day, 7, SYSUTCDATETIME())", new object[0]));
            int expired = Convert.ToInt32(scalar("SELECT COUNT(*) FROM dbo.Stores WHERE PlanId IS NOT NULL AND PlanEndsAt < SYSUTCDATETIME()", new object[0]));
            decimal revMonth = Convert.ToDecimal(scalar("SELECT ISNULL(SUM(PaidEgp),0) FROM dbo.Subscriptions WHERE CreatedAt >= @m", new object[] { "@m", MonthStart() }));
            decimal revTotal = Convert.ToDecimal(scalar("SELECT ISNULL(SUM(PaidEgp),0) FROM dbo.Subscriptions", new object[0]));
            int openTickets = Convert.ToInt32(scalar("SELECT COUNT(*) FROM dbo.Tickets WHERE Status = 'open'", new object[0]));

            // usage per month (last 6) -> cost; revenue per month
            var months = Enumerable.Range(0, 6).Select(i => now.AddMonths(-5 + i).ToString("yyyy-MM")).ToList();
            var usage = months.ToDictionary(m => m, m => new UsageInfo());
            using (var cmd = Db.Cmd(c, @"SELECT Month, SUM(Messages), SUM(InputTokens), SUM(CacheReadTokens), SUM(CacheWriteTokens), SUM(OutputTokens)
                                         FROM dbo.UsageMonthly WHERE Month >= @from GROUP BY Month", "@from", months[0]))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var m = (string)r[0];
                    if (usage.ContainsKey(m)) usage[m] = new UsageInfo { Messages = Convert.ToInt32(r[1]), InputTokens = Convert.ToInt64(r[2]), CacheReadTokens = Convert.ToInt64(r[3]), CacheWriteTokens = Convert.ToInt64(r[4]), OutputTokens = Convert.ToInt64(r[5]) };
                }
            var revenue = months.ToDictionary(m => m, m => 0m);
            using (var cmd = Db.Cmd(c, "SELECT CONVERT(CHAR(7), CreatedAt, 126), SUM(PaidEgp) FROM dbo.Subscriptions WHERE CreatedAt >= @from GROUP BY CONVERT(CHAR(7), CreatedAt, 126)", "@from", months[0] + "-01"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) { var m = (string)r[0]; if (revenue.ContainsKey(m)) revenue[m] = Convert.ToDecimal(r[1]); }
            var series = months.Select(m => new Dictionary<string, object>
            {
                { "month", m }, { "revenue", revenue[m] }, { "messages", usage[m].Messages },
                { "costEgp", Math.Round(Billing.UsdForUnits(usage[m].Weighted) * rate, 2) },
            }).ToList();
            var thisMonth = usage[months[5]];
            var costUsd = Billing.UsdForUnits(thisMonth.Weighted);

            // «أكتر المتاجر استهلاكًا»: the same numbers as the stores list (StoreSelect): a store on a plan shows its plan's messages only, never
            // the trial's before it (the user, 2026-12-17: «Super Scan Egypt» paid and the card still showed the trial's 220 messages)
            int free = Billing.FreeMessages(c); var freeDays = Billing.TrialRule(c); int trialWait = Billing.TrialWaitDays(c);
            int us = Billing.Units(c, "UnitsSmall"), um = Billing.Units(c, "UnitsMedium"), ul = Billing.Units(c, "UnitsLarge"); Func<long, int> per = ch => ch <= 40000 ? us : ch <= 150000 ? um : ul;
            var top = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, StoreSelect + @"WHERE s.Id IN (SELECT TOP 40 t.StoreId FROM dbo.UsageMonthly t WHERE t.Month = @m
                                           ORDER BY t.InputTokens + t.CacheWriteTokens * 1.25 + t.CacheReadTokens * 0.1 + t.OutputTokens * 5.0 DESC)", "@m", Db.Month))
            using (var r = cmd.ExecuteReader()) while (r.Read()) top.Add(StoreRow(r, rate, free, freeDays, per, trialWait));
            top = top.Where(x => Convert.ToInt64(x["used"]) > 0).OrderByDescending(x => Convert.ToInt64(x["used"])).Take(6)
                .Select(x => new[] { "id", "name", "slug", "plan", "trial", "pool", "messages", "used", "limit", "costEgp", "msgLimit", "unlimited" }.ToDictionary(k => k, k => x[k])).ToList();

            var subs = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 6 x.Id, x.PlanName, x.PaidEgp, x.CreatedAt, s.Name FROM dbo.Subscriptions x JOIN dbo.Stores s ON s.Id = x.StoreId ORDER BY x.CreatedAt DESC"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) subs.Add(new Dictionary<string, object> { { "id", r["Id"] }, { "plan", r["PlanName"] }, { "paid", r["PaidEgp"] }, { "at", Billing.Iso(r["CreatedAt"]) }, { "store", r["Name"] } });

            return new Dictionary<string, object>
            {
                { "usdRate", rate }, { "month", Db.Month },
                { "stores", stores }, { "newStores", newStores }, { "activeSubs", active }, { "expiringSoon", expiring }, { "expired", expired },
                { "revenueMonth", revMonth }, { "revenueTotal", revTotal }, { "openTickets", openTickets },
                { "messagesMonth", thisMonth.Messages }, { "costUsdMonth", Math.Round(costUsd, 4) }, { "costEgpMonth", Math.Round(costUsd * rate, 2) },
                { "profitMonth", Math.Round(revMonth - costUsd * rate, 2) },
                { "series", series }, { "topStores", top }, { "recentSubs", subs }, { "recentTickets", Tickets(c, "active", 5)["tickets"] }, { "jobs", Jobs.Stats(c) }, { "waBridge", WaBridge.On(c) ? WaBridge.WatchJson(c) : null },
                { "ai", AiWatch.Json(c) },   // Claude refusing every call: the red bar on top (AiWatch.cs)
                { "signups", SignupsOrNull(c) },   // «📅 اللي سجّلوا يوم بيوم»: the last 14 Cairo days (Funnel.Signups)
            };
        }

        static object SignupsOrNull(SqlConnection c)
        {
            try { return Funnel.Signups(c, 14); }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // ---------- plans ----------
        static void PlanSave(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id");
            string name = Web.Str(b, "name", 100), desc = Web.Str(b, "description", 400), features = Web.Str(b, "features", 2000);
            var price = DecOf(b, "priceEgp"); var usd = DecOf(b, "usdBudget");
            int days = Web.Int(b, "durationDays") ?? 30, sort = Web.Int(b, "sortOrder") ?? 0;
            if (string.IsNullOrWhiteSpace(name) || name.Length < 2) { Web.Error(res, 400, "bad_name", "اكتب اسم الباقة."); return; }
            if (price == null || price < 0 || price > 1000000) { Web.Error(res, 400, "bad_price", "اكتب سعر الباقة بالجنيه."); return; }
            if (usd == null || usd <= 0 || usd > 200) { Web.Error(res, 400, "bad_usd", "رصيد Claude لازم يكون بين 0.01 و 200 دولار."); return; }
            if (days < 1 || days > 366) { Web.Error(res, 400, "bad_days", "مدة الباقة لازم تكون من 1 لـ 366 يوم."); return; }
            features = string.Join("\n", (features ?? "").Replace("\r", "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Take(12));

            // discount: none, a percentage (1-100) or an amount in EGP below the price; optional end date
            string dType = (Web.Str(b, "discountType", 10) ?? "").ToLowerInvariant();
            var dVal = DecOf(b, "discountValue");
            string dLabel = Web.Str(b, "discountLabel", 60);
            DateTime? dEnds = null;
            var endsRaw = Web.Str(b, "discountEndsAt", 20);
            if (!string.IsNullOrEmpty(endsRaw))
            {
                DateTime e;
                if (!DateTime.TryParseExact(endsRaw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out e)) { Web.Error(res, 400, "bad_date", "تاريخ نهاية الخصم مش مظبوط."); return; }
                dEnds = e.AddDays(1).AddSeconds(-1);   // through the end of that day
            }
            if (dType != "percent" && dType != "amount") { dType = null; dVal = null; dEnds = null; dLabel = null; }
            else
            {
                if (dVal == null || dVal <= 0) { Web.Error(res, 400, "bad_discount", "اكتب قيمة الخصم."); return; }
                if (dType == "percent" && dVal > 100) { Web.Error(res, 400, "bad_discount", "نسبة الخصم لازم تكون من 1 لـ 100%."); return; }
                if (dType == "amount" && dVal >= price) { Web.Error(res, 400, "bad_discount", "قيمة الخصم لازم تكون أقل من سعر الباقة."); return; }
            }
            var limit = Billing.UnitsForUsd(usd.Value);
            var ps = new object[] {
                "@n", name.Trim(), "@d", desc, "@f", features.Length == 0 ? null : features, "@p", price.Value, "@u", usd.Value, "@l", (int)limit, "@days", days,
                "@a", BoolOf(b, "isActive"), "@feat", BoolOf(b, "isFeatured"), "@sort", sort, "@dt", dType, "@dv", dVal, "@de", dEnds, "@dl", dLabel,
                // WhatsApp is inside every plan, whatever a page from before sends (the user, 2026-12-17) / no discounts of any kind: left as it is when
                // the form doesn't send it
                "@iw", true, "@nd", b.ContainsKey("noDiscounts") ? (object)BoolOf(b, "noDiscounts") : DBNull.Value,
                "@op", b.ContainsKey("once") ? (object)BoolOf(b, "once") : DBNull.Value, "@ng", b.ContainsKey("noAppGift") ? (object)BoolOf(b, "noAppGift") : DBNull.Value };
            if (id.HasValue)
            {
                var all = ps.ToList(); all.Add("@id"); all.Add(id.Value);
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.Plans SET Name=@n, Description=@d, Features=@f, PriceEgp=@p, UsdBudget=@u, TokenLimit=@l, DurationDays=@days, IsActive=@a,
                                             IsFeatured=@feat, SortOrder=@sort, DiscountType=@dt, DiscountValue=@dv, DiscountEndsAt=@de, DiscountLabel=@dl,
                                             IncludesWa=ISNULL(@iw, IncludesWa), NoDiscounts=ISNULL(@nd, NoDiscounts), OncePerStore=ISNULL(@op, OncePerStore), NoAppGift=ISNULL(@ng, NoAppGift) WHERE Id=@id AND IsDeleted=0", all.ToArray()))
                    if (cmd.ExecuteNonQuery() == 0) { Web.Error(res, 404, "not_found", "الباقة مش موجودة."); return; }
                // stores on this plan get the new allowance right away
                // (a once-only plan is one balance for its period: a store that has it with a balance a month, from before that, keeps its own)
                using (var cmd = Db.Cmd(c, @"UPDATE s SET MonthlyTokenLimit=CASE WHEN p.OncePerStore=1 AND s.PoolFrom IS NULL THEN s.MonthlyTokenLimit ELSE @l END, PlanName=@n
                                             FROM dbo.Stores s JOIN dbo.Plans p ON p.Id=s.PlanId WHERE s.PlanId=@id", "@l", (int)limit, "@n", name.Trim(), "@id", id.Value)) cmd.ExecuteNonQuery();
            }
            else
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Plans(Name, Description, Features, PriceEgp, UsdBudget, TokenLimit, DurationDays, IsActive, IsFeatured, SortOrder, DiscountType, DiscountValue, DiscountEndsAt, DiscountLabel, IncludesWa, NoDiscounts, OncePerStore, NoAppGift)
                                             VALUES (@n, @d, @f, @p, @u, @l, @days, @a, @feat, @sort, @dt, @dv, @de, @dl, ISNULL(@iw, 0), ISNULL(@nd, 0), ISNULL(@op, 0), ISNULL(@ng, 0))", ps)) cmd.ExecuteNonQuery();
            Billing.ForgetWaPlans();   // WhatsApp in a plan may have changed: WaAccount.HasService reads it fresh
            SiteBot.Ensure(c);         // «الأسعار دلوقتي» in what سيلّي knows
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "plans", Billing.Plans(c, true).Select(p => Billing.PlanJson(c, p, true)).ToList() } });
        }

        static void PlanDelete(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id");
            if (id == null) { Web.Error(res, 400, "bad_request"); return; }
            // kept in the database (hidden) so old subscriptions keep their history; stores on it keep their allowance until their end date
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Plans SET IsDeleted=1, IsActive=0 WHERE Id=@id", "@id", id.Value)) cmd.ExecuteNonQuery();
            SiteBot.Ensure(c);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "plans", Billing.Plans(c, true).Select(p => Billing.PlanJson(c, p, true)).ToList() } });
        }

        // ---------- stores ----------
        static Dictionary<string, object> StoreRow(SqlDataReader r, decimal rate, int freeMessages, Func<DateTime, int> trialDays, Func<long, int> perMsg, int trialWait)
        {
            var u = new UsageInfo { Messages = Math.Max(0, Convert.ToInt32(r["Messages"])), InputTokens = Math.Max(0, Convert.ToInt64(r["I"])), CacheReadTokens = Math.Max(0, Convert.ToInt64(r["CR"])), CacheWriteTokens = Math.Max(0, Convert.ToInt64(r["CW"])), OutputTokens = Math.Max(0, Convert.ToInt64(r["O"])) };
            var ends = r["PlanEndsAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["PlanEndsAt"], DateTimeKind.Utc);
            bool hasPlan = r["PlanId"] != DBNull.Value, trial = !hasPlan && !(bool)r["IsAdmin"];
            return new Dictionary<string, object>
            {
                { "id", r["Id"] }, { "slug", r["Slug"] }, { "name", r["Name"] }, { "email", r["OwnerEmail"] }, { "phone", r["OwnerPhone"] as string ?? "" }, { "status", r["Status"] }, { "paused", Pause.Json(r) }, { "botStop", BotStop.Json(r) }, { "isAdmin", r["IsAdmin"] }, { "demo", (bool)r["IsAdmin"] && ShopDemo.IsAccount(r["Slug"] as string) },
                { "limit", r["MonthlyTokenLimit"] }, { "limitUsd", Billing.UsdForUnits(Convert.ToInt64(r["MonthlyTokenLimit"])) }, { "unlimited", Billing.Unlimited(r["Slug"] as string) },
                { "plan", hasPlan ? r["PlanName"] as string : null }, { "planId", hasPlan ? r["PlanId"] : null }, { "planEndsAt", ends.HasValue ? ends.Value.ToString("o") : "" },
                { "planExpired", hasPlan && ends.HasValue && ends.Value < DateTime.UtcNow },
                // free trial: its allowance is a number of messages, not units
                { "trial", trial }, { "msgLimit", trial ? freeMessages : hasPlan ? (int)Math.Min(int.MaxValue, Billing.Round(Convert.ToInt64(r["MonthlyTokenLimit"]) / Math.Max(1, perMsg(Convert.ToInt64(r["Chars"]))), Convert.ToInt64(r["Chars"]))) : 0 },
                { "trialWaits", trial && r["TrialAt"] is DateTime && !(r["TrialClockAt"] is DateTime) && !(r["TrialEndsAt"] is DateTime) && !(r["ParentId"] is int) && DateTime.SpecifyKind((DateTime)r["TrialAt"], DateTimeKind.Utc).AddDays(trialWait) > DateTime.UtcNow },
                { "trialEnds", trial && r["TrialAt"] is DateTime && r["TrialEndsAt"] is DateTime && !(r["ParentId"] is int) ? DateTime.SpecifyKind((DateTime)r["TrialEndsAt"], DateTimeKind.Utc).ToString("o") : trial ? (r["TrialAt"] is DateTime ? (r["TrialClockAt"] is DateTime ? DateTime.SpecifyKind((DateTime)r["TrialClockAt"], DateTimeKind.Utc) : DateTime.SpecifyKind((DateTime)r["TrialAt"], DateTimeKind.Utc).AddDays(trialWait)) : DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc)).AddDays(r["ParentId"] is int || !(r["TrialAt"] is DateTime) ? 0 : trialDays(DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc))).ToString("o") : "" },
                { "trialStarted", trial && r["TrialAt"] is DateTime }, { "pool", hasPlan && r["PoolFrom"] is DateTime },   // pool: the plan's one balance, not a month's
                { "parentId", r["ParentId"] is int ? r["ParentId"] : null }, { "parentName", r["ParentName"] as string ?? "" },   // a merchant's second store and its main one (ShopBrands.cs)
                { "messages", u.Messages }, { "used", u.Weighted }, { "costEgp", Math.Round(Billing.UsdForUnits(u.Weighted) * rate, 2) },
                { "chars", Convert.ToInt64(r["Chars"]) }, { "openTickets", r["OpenTickets"] }, { "created", Billing.Iso(r["CreatedAt"]) },
                { "shopify", !string.IsNullOrEmpty(r["ShopifyDomain"] as string) || !string.IsNullOrEmpty(r["ShopifyShop"] as string) },
            };
        }

        // Each store's «متجري» for the admin's list (the user, 2026-12-02: «هل مشترك في باقه المتجر ولا لا», and a filter for the stores that
        // rent it with no plan). shop = { state, until, status, paid }, absent when the store never made one:
        //   on = its rent runs (paid, or days the admin gave) · gift = a plan's free month (RentGift.cs) · plan = the plan includes it ·
        //   free = its free days after the first opening · grace = the rent ended, still open a few days · ended · none = made, never opened or paid.
        // A query of its own, so a database without «متجري»'s tables still lists its stores.
        static void AddShops(SqlConnection c, List<Dictionary<string, object>> list)
        {
            if (!Shops.Ready || list.Count == 0) return;
            try
            {
                var byId = list.ToDictionary(x => Convert.ToInt32(x["id"]));
                bool gifts; using (var cmd = Db.Cmd(c, "SELECT CASE WHEN OBJECT_ID('dbo.RentGifts') IS NULL THEN 0 ELSE 1 END")) gifts = (int)cmd.ExecuteScalar() == 1;
                var now = DateTime.UtcNow;
                using (var cmd = Db.Cmd(c, @"SELECT h.StoreId, h.Status, h.RentUntil, h.FreeUntil, s.IsAdmin, s.PlanId, s.PlanEndsAt,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.Subscriptions x WHERE x.StoreId = h.StoreId AND x.Kind = 'shop' AND x.PaidEgp > 0) THEN 1 ELSE 0 END AS Paid,
  " + (gifts ? "CASE WHEN EXISTS (SELECT 1 FROM dbo.RentGifts g WHERE g.StoreId = h.StoreId) THEN 1 ELSE 0 END" : "0") + @" AS Gift,
  (SELECT COUNT(*) FROM dbo.ShopProducts p WHERE p.StoreId = h.StoreId) AS Products
FROM dbo.Shops h JOIN dbo.Stores s ON s.Id = h.StoreId"))
                // read them all first: Shops.PlanIncludes may ask the database itself, and the connection can't while a reader is open
                using (var t = new System.Data.DataTable()) { using (var rd = cmd.ExecuteReader()) t.Load(rd);
                    foreach (System.Data.DataRow r in t.Rows)
                    {
                        Dictionary<string, object> row; if (!byId.TryGetValue(Convert.ToInt32(r["StoreId"]), out row)) continue;
                        DateTime? rent = r["RentUntil"] is DateTime ? DateTime.SpecifyKind((DateTime)r["RentUntil"], DateTimeKind.Utc) : (DateTime?)null;
                        DateTime? freeTo = r["FreeUntil"] is DateTime ? DateTime.SpecifyKind((DateTime)r["FreeUntil"], DateTimeKind.Utc) : (DateTime?)null;
                        DateTime? planEnds = r["PlanEndsAt"] is DateTime ? DateTime.SpecifyKind((DateTime)r["PlanEndsAt"], DateTimeKind.Utc) : (DateTime?)null;
                        bool planOn = r["PlanId"] is int && !(planEnds.HasValue && planEnds.Value < now);
                        bool inPlan = planOn && Shops.PlanIncludes(c, (int)r["PlanId"]);
                        bool paid = Convert.ToInt32(r["Paid"]) == 1, gift = Convert.ToInt32(r["Gift"]) == 1;
                        DateTime? until = rent; if (inPlan && planEnds.HasValue && (!until.HasValue || planEnds.Value > until.Value)) until = planEnds;
                        string state; DateTime? at = until;
                        if ((bool)r["IsAdmin"]) state = "own";
                        else if (until.HasValue && until.Value > now) state = !(rent.HasValue && rent.Value > now) ? "plan" : paid ? "on" : gift ? "gift" : "on";
                        else if (freeTo.HasValue && freeTo.Value > now) { state = "free"; at = freeTo; }
                        else if (until.HasValue && until.Value.AddDays(Shops.GraceDays) > now) state = "grace";
                        else if (until.HasValue || freeTo.HasValue) { state = "ended"; at = until ?? freeTo; }
                        else state = "none";
                        row["shop"] = new Dictionary<string, object> { { "state", state }, { "until", at.HasValue ? at.Value.ToString("o") : "" }, { "status", r["Status"] as string ?? "" }, { "paid", paid }, { "products", Convert.ToInt32(r["Products"]) } };   // «متجري»'s products, shown or hidden (the filter «🛍️ متجر فيه منتجات», the user 2026-12-13)
                    }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // The channels each store has linked, for the admin's stores list (the user, 2026-12-08: «عمود خاص ب ايه القنوات المربوطه»):
        // ch = { wa = WhatsApp numbers (the main one + linked WaLines), fb = Messenger, ig = Instagram, tg = Telegram, web = the chat on its own site }.
        // The same tests as the funnel's «a channel» (Funnel.ChannelSql), plus the site. A query of its own: a database without a table still lists.
        static void AddChannels(SqlConnection c, List<Dictionary<string, object>> list)
        {
            if (list.Count == 0) return;
            try
            {
                var byId = list.ToDictionary(x => Convert.ToInt32(x["id"]));
                using (var cmd = Db.Cmd(c, @"SELECT s.Id,
  (CASE WHEN ISNULL(s.WaNumber, '') <> '' THEN 1 ELSE 0 END) +
    (CASE WHEN OBJECT_ID('dbo.WaLines') IS NULL THEN 0 ELSE (SELECT COUNT(*) FROM dbo.WaLines l WHERE l.StoreId = s.Id AND ISNULL(l.Number, '') <> '') END) AS Wa,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Enabled = 1 AND m.Channel = @fb) THEN 1 ELSE 0 END AS Fb,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Enabled = 1 AND m.Channel = @ig) THEN 1 ELSE 0 END AS Ig,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.TgLinks g WHERE g.StoreId = s.Id AND g.Enabled = 1) THEN 1 ELSE 0 END AS Tg,
  CASE WHEN LEN(LTRIM(RTRIM(ISNULL(s.AllowedOrigins, '')))) > 0 THEN 1 ELSE 0 END AS Web
FROM dbo.Stores s", "@fb", MetaApp.Fb, "@ig", MetaApp.Ig))
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        Dictionary<string, object> row; if (!byId.TryGetValue(Convert.ToInt32(r["Id"]), out row)) continue;
                        row["ch"] = new Dictionary<string, object> { { "wa", Convert.ToInt32(r["Wa"]) }, { "fb", Convert.ToInt32(r["Fb"]) == 1 }, { "ig", Convert.ToInt32(r["Ig"]) == 1 },
                            { "tg", Convert.ToInt32(r["Tg"]) == 1 }, { "web", Convert.ToInt32(r["Web"]) == 1 } };
                    }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        const string StoreSelect = @"SELECT s.Id, s.Slug, s.Name, s.OwnerEmail, s.Status, s.IsAdmin, s.MonthlyTokenLimit, s.PoolFrom, s.PlanId, s.PlanName, s.PlanEndsAt, s.CreatedAt,
  s.ShopifyDomain, s.ShopifyShop, s.AllowedOrigins, s.BubbleStyle, s.BrandColor, s.OwnerPhone, s.PausedAt, s.PausedBy, s.PauseWhy, s.BotStopAt, s.BotStopTill, s.ParentId, s.TrialAt, s.TrialEndsAt, s.TrialClockAt, (SELECT p.Name FROM dbo.Stores p WHERE p.Id = s.ParentId) AS ParentName,
  -- the plan's part of the month: what the trial used before the plan started this month is left out (PlanUsageBase)
  ISNULL(u.Messages,0) - ISNULL(b.Messages,0) AS Messages, ISNULL(u.InputTokens,0) - ISNULL(b.InputTokens,0) AS I, ISNULL(u.CacheReadTokens,0) - ISNULL(b.CacheReadTokens,0) AS CR,
  ISNULL(u.CacheWriteTokens,0) - ISNULL(b.CacheWriteTokens,0) AS CW, ISNULL(u.OutputTokens,0) - ISNULL(b.OutputTokens,0) AS O,
  (SELECT ISNULL(SUM(CAST(LEN(k.Content) AS BIGINT)),0) FROM dbo.KnowledgeItems k WHERE k.StoreId = s.Id) AS Chars,
  (SELECT COUNT(*) FROM dbo.Tickets t WHERE t.StoreId = s.Id AND t.Status = 'open') AS OpenTickets
FROM dbo.Stores s
  -- this month, or every month since a one-balance plan started (PoolFrom), as Db.PlanUsage counts it
  OUTER APPLY (SELECT SUM(x.Messages) AS Messages, SUM(x.InputTokens) AS InputTokens, SUM(x.CacheReadTokens) AS CacheReadTokens, SUM(x.CacheWriteTokens) AS CacheWriteTokens, SUM(x.OutputTokens) AS OutputTokens
    FROM dbo.UsageMonthly x WHERE x.StoreId = s.Id AND x.Month >= ISNULL(CONVERT(CHAR(7), s.PoolFrom, 126), @m) AND x.Month <= @m) u
  LEFT JOIN dbo.PlanUsageBase b ON b.StoreId = s.Id AND b.Month = ISNULL(CONVERT(CHAR(7), s.PoolFrom, 126), @m) ";

        static Dictionary<string, object> Stores(SqlConnection c)
        {
            var rate = Billing.UsdRate(c); int free = Billing.FreeMessages(c); var freeDays = Billing.TrialRule(c); int trialWait = Billing.TrialWaitDays(c);
            int us = Billing.Units(c, "UnitsSmall"), um = Billing.Units(c, "UnitsMedium"), ul = Billing.Units(c, "UnitsLarge"); Func<long, int> per = ch => ch <= 40000 ? us : ch <= 150000 ? um : ul;
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, StoreSelect + "ORDER BY s.CreatedAt DESC", "@m", Db.Month))
            using (var r = cmd.ExecuteReader()) while (r.Read()) list.Add(StoreRow(r, rate, free, freeDays, per, trialWait));
            AddShops(c, list);
            AddChannels(c, list);
            return new Dictionary<string, object> { { "stores", list }, { "plans", Billing.Plans(c, true).Select(p => new Dictionary<string, object> { { "id", p.Id }, { "name", p.Name }, { "finalPrice", Billing.FinalPrice(p) }, { "priceEgp", p.PriceEgp }, { "durationDays", p.DurationDays }, { "isActive", p.IsActive } }).ToList() } };
        }

        static void StoreDetail(SqlConnection c, HttpRequest req, HttpResponse res)
        {
            int id; if (!int.TryParse(req.QueryString["id"], out id)) { Web.Error(res, 400, "bad_request"); return; }
            var rate = Billing.UsdRate(c); int free = Billing.FreeMessages(c); var freeDays = Billing.TrialRule(c); int trialWait = Billing.TrialWaitDays(c);
            int us = Billing.Units(c, "UnitsSmall"), um = Billing.Units(c, "UnitsMedium"), ul = Billing.Units(c, "UnitsLarge"); Func<long, int> per = ch => ch <= 40000 ? us : ch <= 150000 ? um : ul;
            Dictionary<string, object> store = null; string origins = null, style = null, color = null;
            using (var cmd = Db.Cmd(c, StoreSelect + "WHERE s.Id = @id", "@m", Db.Month, "@id", id))
            using (var r = cmd.ExecuteReader())
                if (r.Read()) { store = StoreRow(r, rate, free, freeDays, per, trialWait); origins = r["AllowedOrigins"] as string; style = r["BubbleStyle"] as string; color = r["BrandColor"] as string; }
            if (store == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            store["origins"] = origins ?? ""; store["bubbleStyle"] = style ?? ""; store["brandColor"] = color ?? "";
            // the WhatsApp service: its own monthly renewal date (the admin's own store always has it)
            using (var cmd = Db.Cmd(c, "SELECT WaUntil, IsAdmin FROM dbo.Stores WHERE Id=@s", "@s", id))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { store["waUntil"] = Billing.Iso(r["WaUntil"]); store["waAlways"] = (bool)r["IsAdmin"]; }
            // the free WhatsApp days (WaAccount.FreeDays): still to start, running, or over
            var fs = Db.StoreById(c, id);
            if (fs != null) { store["waFreeUntil"] = Billing.Iso(fs.WaFreeUntil); store["waFreeAvail"] = WaAccount.FreeAvail(fs); store["waFreeDays"] = WaAccount.FreeDays(c); store["waFreeNumber"] = fs.WaFreeNumber ?? ""; }
            AdVisits.Json(c, id, store);
            // «متجري» once it was published (the user, 2026-12-15): its link (his own domain when that is live); open = customers can open it now
            var shop = Shops.ByStore(c, id);
            if (shop != null && shop.Status == "live") store["shopPage"] = new Dictionary<string, object> { { "url", shop.Url }, { "open", ShopDemo.Is(c, shop) || Shops.Open(c, fs, shop) } };
            // «🛍️ متجري ببلاش» (ShopFree): paid = the rent or the plan covers it now, till until; used = the free days started once, ending free
            if (shop != null && fs != null && !fs.IsAdmin)
            {
                var rentTo = Shops.Until(c, fs, shop);
                store["shopFree"] = new Dictionary<string, object> { { "paid", Shops.HasService(c, fs, shop) }, { "until", rentTo.HasValue ? rentTo.Value.ToString("o") : "" },
                    { "used", shop.FreeUntil.HasValue }, { "free", shop.FreeUntil.HasValue ? shop.FreeUntil.Value.ToString("o") : "" }, { "on", Shops.InFree(shop) }, { "days", Shops.FreeDays } };
            }
            // every request the store sent (any status), for its history timeline next to the payments
            var storeReqs = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 200 * FROM dbo.PlanRequests WHERE StoreId=@s AND Status NOT IN " + XPay.Hidden + " ORDER BY CreatedAt DESC", "@s", id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) storeReqs.Add(Billing.RequestJson(r));
            foreach (var x in storeReqs)
                if (string.IsNullOrEmpty(x["what"] as string)) x["what"] = (string)x["kind"] == "plan" ? "new" : (string)x["kind"] == "wa" ? "wa-new" : x["kind"];
            store["requests"] = storeReqs;

            var subs = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.Subscriptions WHERE StoreId = @s ORDER BY CreatedAt DESC", "@s", id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) subs.Add(SubRow(r));
            var months = new List<Dictionary<string, object>>();
            // the user, 2026-12-10: the merchant sees his plan's month only; the admin sees what the trial used and every month, each split
            // into the trial's part and the plan's part. A month before the first plan is the trial's; the month a plan started from nothing
            // is split at PlanUsageBase.
            object firstPlan; using (var cmd = Db.Cmd(c, "SELECT MIN(StartsAt) FROM dbo.Subscriptions WHERE StoreId=@s AND Kind='plan' AND StartsAt <= SYSUTCDATETIME()", "@s", id)) firstPlan = cmd.ExecuteScalar();
            string firstMonth = firstPlan is DateTime ? ((DateTime)firstPlan).ToString("yyyy-MM", CultureInfo.InvariantCulture) : null;
            // a plan with no payment rows (set by hand): when its trial ended is unknown, so nothing is called the trial's
            bool hadTrial = fs != null && fs.TrialAt.HasValue && !fs.IsAdmin && (firstMonth != null || Billing.OnTrial(fs));
            var trialSum = new UsageInfo(); int trialMonths = 0;
            Func<UsageInfo, decimal> egp = x => Math.Round(Billing.UsdForUnits(x.Weighted) * rate, 2);
            using (var cmd = Db.Cmd(c, @"SELECT TOP 12 u.*, b.Messages AS BM, b.InputTokens AS BI, b.CacheReadTokens AS BCR, b.CacheWriteTokens AS BCW, b.OutputTokens AS BO, b.At AS BAt
FROM dbo.UsageMonthly u LEFT JOIN dbo.PlanUsageBase b ON b.StoreId = u.StoreId AND b.Month = u.Month WHERE u.StoreId = @s ORDER BY u.Month DESC", "@s", id))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var u = new UsageInfo { Messages = (int)r["Messages"], InputTokens = (long)r["InputTokens"], CacheReadTokens = (long)r["CacheReadTokens"], CacheWriteTokens = (long)r["CacheWriteTokens"], OutputTokens = (long)r["OutputTokens"] };
                    string month = (string)r["Month"];
                    var tr = new UsageInfo();
                    // the count started again later on (a plan after another one): what came before is the old plan's, not the trial's
                    if (r["BM"] != DBNull.Value && !(firstPlan is DateTime && (DateTime)r["BAt"] > ((DateTime)firstPlan).AddHours(1))) tr = new UsageInfo { Messages = Math.Min(u.Messages, (int)r["BM"]), InputTokens = Math.Min(u.InputTokens, (long)r["BI"]), CacheReadTokens = Math.Min(u.CacheReadTokens, (long)r["BCR"]), CacheWriteTokens = Math.Min(u.CacheWriteTokens, (long)r["BCW"]), OutputTokens = Math.Min(u.OutputTokens, (long)r["BO"]) };
                    else if (hadTrial && (firstMonth == null || string.CompareOrdinal(month, firstMonth) < 0)) tr = u;
                    var pl = new UsageInfo { Messages = u.Messages - tr.Messages, InputTokens = u.InputTokens - tr.InputTokens, CacheReadTokens = u.CacheReadTokens - tr.CacheReadTokens, CacheWriteTokens = u.CacheWriteTokens - tr.CacheWriteTokens, OutputTokens = u.OutputTokens - tr.OutputTokens };
                    if (tr.Messages > 0 || tr.Weighted > 0) { trialSum.Messages += tr.Messages; trialSum.InputTokens += tr.InputTokens; trialSum.CacheReadTokens += tr.CacheReadTokens; trialSum.CacheWriteTokens += tr.CacheWriteTokens; trialSum.OutputTokens += tr.OutputTokens; trialMonths++; }
                    months.Add(new Dictionary<string, object> { { "month", month }, { "messages", u.Messages }, { "used", u.Weighted }, { "costEgp", egp(u) },
                        { "trialMessages", tr.Messages }, { "trialUsed", tr.Weighted }, { "trialCostEgp", egp(tr) },
                        { "planMessages", pl.Messages }, { "planUsed", pl.Weighted }, { "planCostEgp", egp(pl) }, { "planFrom", Billing.Iso(r["BAt"]) } });
                }
            months.Reverse();
            // the whole free trial in one line (when it started; it ended at the first plan, or at its own end)
            object trialJson = null;
            if (hadTrial)
                trialJson = new Dictionary<string, object> { { "messages", trialSum.Messages }, { "used", trialSum.Weighted }, { "costEgp", egp(trialSum) },
                    { "from", Billing.Iso(fs.TrialAt.Value) }, { "to", firstPlan is DateTime ? Billing.Iso(firstPlan) : Billing.Iso(Billing.TrialEnds(c, fs)) }, { "toPlan", firstPlan is DateTime } };
            var tickets = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT Id, Subject, Status, UpdatedAt FROM dbo.Tickets WHERE StoreId = @s ORDER BY UpdatedAt DESC", "@s", id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) tickets.Add(new Dictionary<string, object> { { "id", r["Id"] }, { "subject", r["Subject"] }, { "status", r["Status"] }, { "updated", Billing.Iso(r["UpdatedAt"]) } });
            // what picking each plan would do for this store (upgrade now / lower plan after the current one / renew / new), and a lower plan already waiting
            var si = Db.StoreById(c, id);
            var changes = si == null ? new List<Dictionary<string, object>>() : Billing.Plans(c, false).Select(p => Billing.ChangeJson(Billing.ChangeFor(c, si, p), p)).ToList();
            // a store with no plan (on trial) has no "next" in StorePlan: indexing it threw and the admin's store page answered 500
            object nextPlan = null; if (si != null) Billing.StorePlan(si).TryGetValue("next", out nextPlan);
            store["next"] = nextPlan;
            if (si != null) store["shopifyApp"] = ShopifyApp.AdminJson(si, WaAccount.Origin(req));   // «أبلكيشن شوبي فاي من حسابنا» (ShopifyApp.cs)
            var lk = si == null ? null : Billing.LockOf(c, si.Id);
            Web.Json(res, 200, new Dictionary<string, object> { { "store", store }, { "subscriptions", subs }, { "usage", months }, { "trialUsage", trialJson }, { "tickets", tickets }, { "changes", changes },
                { "priceLock", lk == null ? null : Billing.LockJson(c, lk, Billing.Plan(c, lk.PlanId)) }, { "referral", Referral.AdminJson(c, id) } });
        }

        static void StoreCreate(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            string name = Web.Str(b, "name", 100), slug = (Web.Str(b, "slug", 40) ?? "").ToLowerInvariant(), email = (Web.Str(b, "email", 200) ?? "").ToLowerInvariant(), pass = Web.Str(b, "password", 200) ?? "";
            if (string.IsNullOrWhiteSpace(name) || name.Length < 2) { Web.Error(res, 400, "bad_name", "اكتب اسم المتجر."); return; }
            if (!Web.SlugRx.IsMatch(slug)) { Web.Error(res, 400, "bad_slug", "المعرّف لازم يكون حروف إنجليزي صغيرة وأرقام وشرطة (-)، من 3 لـ 30 حرف."); return; }
            if (!Web.ValidEmail(email)) { Web.Error(res, 400, "bad_email", "الإيميل مش صحيح."); return; }
            if (pass.Length < 8) { Web.Error(res, 400, "weak_password", "الباسورد لازم يكون 8 حروف على الأقل."); return; }
            if (Db.StoreBySlug(c, slug) != null) { Web.Error(res, 409, "slug_taken", "المعرّف ده مستخدم."); return; }
            if (Db.StoreByEmail(c, email) != null) { Web.Error(res, 409, "email_taken", "الإيميل ده عليه حساب بالفعل."); return; }
            int id;
            using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Stores (Slug, Name, OwnerEmail, PasswordHash, IsAdmin, MonthlyTokenLimit, Welcome, BotName)
                                         OUTPUT INSERTED.Id VALUES (@slug, @name, @email, @hash, 0, @limit, @welcome, N'')",
                "@slug", slug, "@name", name.Trim(), "@email", email, "@hash", Web.HashPassword(pass), "@limit", FreeLimit(),
                "@welcome", "أهلاً بيك في **" + name.Trim() + "**! 👋\nعندك أي سؤال؟ اسألني وأنا أساعدك على طول."))
                id = (int)cmd.ExecuteScalar();
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "id", id } });
        }

        static void StoreUpdate(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id");
            if (id == null || Db.StoreById(c, id.Value) == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            var sets = new List<string>(); var ps = new List<object>();
            if (b.ContainsKey("name")) { var v = Web.Str(b, "name", 100); if (string.IsNullOrWhiteSpace(v)) { Web.Error(res, 400, "bad_name", "اكتب اسم المتجر."); return; } sets.Add("Name=@name"); ps.Add("@name"); ps.Add(v); }
            if (b.ContainsKey("email"))
            {
                var v = (Web.Str(b, "email", 200) ?? "").ToLowerInvariant();
                if (!Web.ValidEmail(v)) { Web.Error(res, 400, "bad_email", "الإيميل مش صحيح."); return; }
                var other = Db.StoreByEmail(c, v);
                if (other != null && other.Id != id.Value) { Web.Error(res, 409, "email_taken", "الإيميل ده عليه حساب تاني."); return; }
                sets.Add("OwnerEmail=@email"); ps.Add("@email"); ps.Add(v);
            }
            if (b.ContainsKey("status")) { var v = Web.Str(b, "status", 20); if (v != "active" && v != "suspended") { Web.Error(res, 400, "bad_status"); return; } sets.Add("Status=@st"); ps.Add("@st"); ps.Add(v); sets.Add(v == "active" ? "PausedAt=NULL, PausedBy=NULL, PauseWhy=NULL" : "PausedAt=ISNULL(PausedAt, SYSUTCDATETIME()), PausedBy=ISNULL(PausedBy, 'admin')"); }
            if (b.ContainsKey("limitUsd"))
            {
                var v = DecOf(b, "limitUsd");
                if (v == null || v < 0 || v > 200) { Web.Error(res, 400, "bad_limit", "الحد لازم يكون بين 0 و 200 دولار."); return; }
                sets.Add("MonthlyTokenLimit=@l"); ps.Add("@l"); ps.Add((int)Billing.UnitsForUsd(v.Value));
            }
            if (b.ContainsKey("planEndsAt"))
            {
                DateTime e; var raw = Web.Str(b, "planEndsAt", 20);
                if (!DateTime.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out e)) { Web.Error(res, 400, "bad_date", "التاريخ مش مظبوط."); return; }
                sets.Add("PlanEndsAt=@pe"); ps.Add("@pe"); ps.Add(e.AddDays(1).AddSeconds(-1));
            }
            if (sets.Count > 0)
            {
                ps.Add("@id"); ps.Add(id.Value);
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET " + string.Join(", ", sets) + " WHERE Id=@id", ps.ToArray())) cmd.ExecuteNonQuery();
                if (b.ContainsKey("status")) { var st = Db.StoreById(c, id.Value); if (st != null) ChatLook.Forget(st.Slug); }
            }
            Web.Json(res, 200, new { ok = true });
        }

        static void StorePassword(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id"); var pass = Web.Str(b, "password", 200) ?? "";
            if (id == null) { Web.Error(res, 400, "bad_request"); return; }
            if (pass.Length < 8) { Web.Error(res, 400, "weak_password", "الباسورد لازم يكون 8 حروف على الأقل."); return; }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET PasswordHash=@h WHERE Id=@id", "@h", Web.HashPassword(pass), "@id", id.Value)) cmd.ExecuteNonQuery();
            StoreApp.EndSessions(c, id.Value, null);   // a new password: the owner's old cookies and phone sign-ins end (StoreApp.cs)
            Web.Json(res, 200, new { ok = true });
        }

        static void StoreDelete(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id"); var confirm = (Web.Str(b, "confirm", 40) ?? "").ToLowerInvariant();
            var s = id.HasValue ? Db.StoreById(c, id.Value) : null;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            if (confirm != s.Slug) { Web.Error(res, 400, "confirm", "اكتب معرّف المتجر بالظبط عشان تأكد الحذف."); return; }
            var no = StoreWipe.Refuse(s); if (no != null) { Web.Error(res, 400, "protected", no); return; }
            // every row, its rented store with its files and domain, its links outside, and its linked stores (StoreWipe.cs)
            Web.Json(res, 200, StoreWipe.Delete(c, s));
        }

        // Open the store owner's dashboard as that store (to help with support).
        static void StoreLogin(HttpContext ctx, SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id");
            if (id == null || Db.StoreById(c, id.Value) == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            Web.SignIn(ctx, id.Value);
            Web.Json(res, 200, new { ok = true });
        }

        // ---------- subscriptions (recorded by hand: cash, InstaPay, Vodafone Cash...) ----------
        static Dictionary<string, object> SubRow(SqlDataReader r)
        {
            return new Dictionary<string, object>
            {
                { "id", r["Id"] }, { "storeId", r["StoreId"] }, { "plan", r["PlanName"] }, { "months", r["Months"] }, { "kind", r["Kind"] as string ?? "plan" }, { "price", r["PriceEgp"] }, { "discount", r["DiscountEgp"] },
                { "paid", r["PaidEgp"] }, { "method", r["PaymentMethod"] as string ?? "" }, { "notes", r["Notes"] as string ?? "" },
                { "startsAt", Billing.Iso(r["StartsAt"]) }, { "endsAt", Billing.Iso(r["EndsAt"]) }, { "at", Billing.Iso(r["CreatedAt"]) },
            };
        }

        static void Subscribe(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var storeId = Web.Int(b, "storeId"); var planId = Web.Int(b, "planId");
            int months = Web.Int(b, "months") ?? 1;
            var s = storeId.HasValue ? Db.StoreById(c, storeId.Value) : null;
            if (s != null && s.Payer != null) s = s.Payer;   // a merchant's second store: the plan is the main store's (ShopBrands.Ride)
            var p = planId.HasValue ? Billing.Plan(c, planId.Value) : null;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            if (p == null) { Web.Error(res, 404, "no_plan", "الباقة مش موجودة."); return; }
            int subId;
            var ch = Billing.ChangeFor(c, s, p);
            if (ch.Kind == "upgrade")
            {
                // a pricier plan now: same end date, the price difference for the days left (the admin can change the amount)
                var paidUp = DecOf(b, "paidEgp") ?? ch.Amount;
                if (paidUp < 0 || paidUp > Math.Max(ch.Amount, Billing.FinalPrice(p)) * 10) { Web.Error(res, 400, "bad_paid", "المبلغ المدفوع مش منطقي."); return; }
                var oldUp = Billing.OldFor(c, s, p, 0);
                var endUp = Billing.Upgrade(c, s, p, ch.Amount, paidUp, Web.Str(b, "method", 40), Web.Str(b, "notes", 500), out subId);
                Billing.AfterPlanPayment(c, s, p, oldUp, DateTime.UtcNow);
                Referral.Paid(c, s.Id, paidUp);
                Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "kind", "upgrade" }, { "startsAt", DateTime.UtcNow.ToString("o") }, { "endsAt", endUp.ToString("o") },
                    { "waWhy", PlanTell.Recorded(c, s.Id, subId, "upgrade") ?? "" } });   // the owner's welcome to the plan (PlanTell)
                return;
            }
            if (months < 1 || months > 12) { Web.Error(res, 400, "bad_months", "المدة من شهر لـ 12 شهر."); return; }
            var oldM = Billing.OldFor(c, s, p, months);   // the store's old price for its first months, if it has one
            decimal price = p.PriceEgp * months, offer = Billing.QuoteFor(c, p, months, oldM).Total;
            var paid = DecOf(b, "paidEgp") ?? offer;
            if (paid < 0 || paid > price * 10) { Web.Error(res, 400, "bad_paid", "المبلغ المدفوع مش منطقي."); return; }
            DateTime start;
            var end = Billing.Activate(c, s, p, months, price, paid, Web.Str(b, "method", 40), Web.Str(b, "notes", 500), out subId, out start);
            Billing.AfterPlanPayment(c, s, p, oldM, start);
            Referral.Paid(c, s.Id, paid);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "kind", ch.Kind }, { "startsAt", start.ToString("o") }, { "endsAt", end.ToString("o") },
                { "waWhy", PlanTell.Recorded(c, s.Id, subId, ch.Kind) ?? "" } });   // the owner's welcome to the plan (PlanTell)
        }

        // «⏳ زوّد أيام التجربة» (the user, 2026-12-12: «Zara men» asked for two more days): {storeId, days 1..30[, tell]}.
        // The free trial ends days later (Stores.TrialEndsAt, Billing.TrialEnds); one that already ended runs again from now, so a
        // closed account opens at once. tell: the owner hears it on WhatsApp from Sellybot's number, with the new end.
        static void TrialExtend(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "storeId");
            var s = id.HasValue ? Db.StoreById(c, id.Value) : null;
            if (s != null && s.Payer != null) s = s.Payer;   // a second store: the trial is the main store's (ShopBrands.Ride)
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            string why = s.IsAdmin ? "متجر الإدارة مالوش تجربة." : s.PlanId.HasValue ? "المتجر ده عنده باقة، فمش على التجربة المجانية."
                : s.ParentId.HasValue ? "المتجر ده بيشتغل على تجربة متجره الأساسي: زوّد أيامها من هناك." : !s.TrialAt.HasValue ? "لسه مابدأش التجربة: بتبدأ لما يختار «المجانية» من «باقتي»." : null;
            if (why != null) { Web.Error(res, 409, "not_trial", why); return; }
            int days = Web.Int(b, "days") ?? 0;
            if (days < 1 || days > 30) { Web.Error(res, 400, "bad_days", "اكتب عدد أيام من 1 لـ 30."); return; }
            DateTime now = DateTime.UtcNow, was = Billing.TrialEnds(c, s), end = (was > now ? was : now).AddDays(days);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET TrialEndsAt=@e WHERE Id=@s", "@e", end, "@s", s.Id)) cmd.ExecuteNonQuery();
            object tell; string waWhy = null;
            if (b.TryGetValue("tell", out tell) && tell is bool && (bool)tell)
            {
                string d = days == 1 ? "يوم" : days == 2 ? "يومين" : days <= 10 ? days + " أيام" : days + " يوم";
                waWhy = MerchantReach.ToOwner(c, s, "أهلاً 👋 زوّدنالك الفترة المجانية بتاعة «{المتجر}» على Sellybot " + d + "، فبقت لحد " + ShopRent.When(end)
                    + ". لو محتاج مساعدة في أي حاجة، ابعتلنا هنا.", "sb-trial-more-" + s.Id + "-" + end.Ticks);
            }
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "was", was.ToString("o") }, { "ends", end.ToString("o") },
                { "told", tell is bool && (bool)tell && waWhy == null }, { "waWhy", waWhy ?? "" } });
        }

        // «متجري»'s free days alone (the user, 2026-12-15): {storeId, days 1..60 (0 = end them now)[, tell]}. Only a store that was opened
        // once and has no rent or plan running for it: before the first opening they haven't started, and while the rent runs they add nothing.
        static void ShopFree(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "storeId");
            var s = id.HasValue ? Db.StoreById(c, id.Value) : null;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            var sh = Shops.Ready ? Shops.ByStore(c, s.Id) : null;
            string why = sh == null ? "التاجر ده لسه ماعملش «متجري»." : s.IsAdmin ? "متجر الإدارة شغال دايمًا."
                : Shops.HasService(c, s, sh) ? "«متجري» شغال عنده باشتراك لحد " + ShopRent.When(Shops.Until(c, s, sh).Value) + "، فمش محتاج أيام مجانية."
                : !sh.FreeUntil.HasValue ? "متجره لسه ما اتفتحش: الأيام المجانية بتبدأ لوحدها لما توافق عليه." : null;
            if (why != null) { Web.Error(res, 409, "no_free", why); return; }
            int days = Web.Int(b, "days") ?? -1;
            if (days < 0 || days > 60) { Web.Error(res, 400, "bad_days", "اكتب عدد أيام من 1 لـ 60، أو 0 عشان توقفها."); return; }
            var end = ShopRent.FreeMore(c, s.Id, days);
            bool open = Shops.Open(c, s, Shops.ByStore(c, s.Id));   // closed by the admin or a paused account: the days count, the store stays closed
            object t; bool tell = days > 0 && open && b.TryGetValue("tell", out t) && t is bool && (bool)t; string waWhy = null;
            if (tell)
            {
                string d = days == 1 ? "يوم" : days == 2 ? "يومين" : days <= 10 ? days + " أيام" : days + " يوم";
                waWhy = MerchantReach.ToOwner(c, s, "أهلاً 👋 زوّدنالك الأيام المجانية لمتجرك «" + sh.Name + "» " + d + "، فهو مفتوح لزباينك ببلاش لحد " + ShopRent.When(end)
                    + ".\n" + sh.Url + "\nبعدها محتاج إيجار «متجري» عشان يفضل مفتوح. لو محتاج مساعدة في أي حاجة، ابعتلنا هنا.", "sb-shopfree-more-" + s.Id + "-" + end.Ticks);
                // told just now with the end less than about a day away: the «بكرة بتخلص» reminder (ShopRent.Run) would only repeat it
                if (waWhy == null && end < DateTime.UtcNow.AddHours(26))
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.Shops SET RemindAt=SYSUTCDATETIME() WHERE StoreId=@s", "@s", s.Id)) cmd.ExecuteNonQuery();
            }
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "ends", end.ToString("o") }, { "open", open }, { "told", tell && waWhy == null }, { "waWhy", waWhy ?? "" } });
        }

        // the free WhatsApp days of one store: {storeId, days}: days more (1..60), or 0 = end them now
        static void WaFree(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "storeId");
            var s = id.HasValue ? Db.StoreById(c, id.Value) : null;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            if (s.IsAdmin) { Web.Error(res, 400, "always", "متجر الإدارة الواتساب شغال عنده دايمًا."); return; }
            int days = Web.Int(b, "days") ?? -1;
            if (days < 0 || days > 60) { Web.Error(res, 400, "bad_days", "اكتب عدد أيام من 1 لـ 60، أو 0 عشان توقفها."); return; }
            var end = WaAccount.FreeGrant(c, s, days);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "until", end.ToString("o") } });
        }

        static void NextCancel(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "storeId");
            var s = id.HasValue ? Db.StoreById(c, id.Value) : null;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            if (!Billing.CancelNext(c, s)) { Web.Error(res, 404, "no_next", "مفيش باقة مستنية تبدأ للمتجر ده."); return; }
            Web.Json(res, 200, new { ok = true });
        }

        // ---------- plan requests from store owners ----------
        // q: search by the reference number (any part of it, typed any way) or the store's name / link, across every status; also
        // matches the "transferred from" number.
        // 10 a page from the server (the user's rule for admin lists, 2026-12-13): f = the type the admin thinks in (RqGroups: renew,
        // new, wa, shop, topup, change; all), page; the counts per type follow the status and the search, not the type.
        static readonly string[] RqGroups = { "all", "renew", "new", "wa", "shop", "topup", "change" };
        static bool RqIn(string g, string what, string kind, bool wa)
        {
            switch (g)
            {
                case "renew": return what == "renew";
                case "new": return what == "new";
                case "wa": return what == "wa-new" || what == "wa-renew" || what == "wa-add" || wa;
                case "shop": return kind == "shop";
                case "topup": return what == "topup";
                case "change": return what == "upgrade" || what == "downgrade";
                default: return true;
            }
        }
        static Dictionary<string, object> Requests(SqlConnection c, string status, string q = null, int? id = null, string f = null, int page = 1)
        {
            string where = status == "pending" || status == "approved" || status == "rejected" || status == "cancelled" ? "WHERE r.Status = @st" : "WHERE r.Status NOT IN " + XPay.Hidden;   // a payment page nobody paid on isn't a request
            string raw = AdminPage.Cut(q), norm = Billing.NormRef(raw);
            if (raw.Length > 0) where = "WHERE r.Status NOT IN " + XPay.Hidden + " AND (r.RefNo LIKE @q OR r.PaymentRef LIKE @q2 OR s.Name LIKE @q2 OR s.Slug LIKE @q2)";
            if (id.HasValue) where = "WHERE r.Id = @id";   // one request, however old (the admin app opens a request by its number)
            var args = new object[] { "@st", status ?? "", "@q", norm.Length > 0 ? "%" + norm + "%" : "", "@q2", AdminPage.Like(raw), "@id", id ?? 0 };
            if (Array.IndexOf(RqGroups, f) < 0) f = "all";

            // every request of this status and search, light: its type (kept from when it was sent; older ones worked out from
            // kind/change), for the counts per type and the page
            var light = new List<Tuple<int, string, string, bool>>();
            var plansCache = new Dictionary<int, PlanInfo>(); var storesCache = new Dictionary<int, StoreInfo>();
            using (var cmd = Db.Cmd(c, @"SELECT r.Id, r.Kind, r.What, r.WaAddon, r.Status, r.StoreId, r.PlanId FROM dbo.PlanRequests r JOIN dbo.Stores s ON s.Id = r.StoreId " + where +
                                       " ORDER BY CASE r.Status WHEN 'pending' THEN 0 ELSE 1 END, r.CreatedAt DESC, r.Id DESC", args))
            using (var r = cmd.ExecuteReader())
            {
                var rows = new List<object[]>();
                while (r.Read()) { var v = new object[7]; r.GetValues(v); rows.Add(v); }
                r.Close();
                foreach (var v in rows)
                {
                    string kind = v[1] as string ?? "plan", what = v[2] as string ?? "";
                    if (what.Length == 0)
                    {
                        string change = null;
                        if (kind == "plan" && (v[4] as string) == "pending" && v[6] is int)
                        {
                            int sid = (int)v[5], pid = (int)v[6]; StoreInfo st; PlanInfo pl;
                            if (!storesCache.TryGetValue(sid, out st)) storesCache[sid] = st = Db.StoreById(c, sid);
                            if (!plansCache.TryGetValue(pid, out pl)) plansCache[pid] = pl = Billing.Plan(c, pid);
                            if (st != null && pl != null) change = Billing.ChangeFor(c, st, pl).Kind;
                        }
                        what = kind == "plan" ? change ?? "new" : kind == "wa" ? "wa-new" : kind;
                    }
                    light.Add(Tuple.Create((int)v[0], what, kind, v[3] is bool && (bool)v[3]));
                }
            }
            var counts = RqGroups.ToDictionary(g => g, g => (object)light.Count(x => RqIn(g, x.Item2, x.Item3, x.Item4)));
            var inGroup = light.Where(x => RqIn(f, x.Item2, x.Item3, x.Item4)).ToList();
            int pages; page = AdminPage.Fit(page, inGroup.Count, out pages);
            var ids = id.HasValue ? inGroup.Select(x => x.Item1).ToList() : AdminPage.Slice(inGroup, page).Select(x => x.Item1).ToList();

            var list = new List<Dictionary<string, object>>();
            if (ids.Count > 0)
                using (var cmd = Db.Cmd(c, @"SELECT r.*, s.Name AS StoreName, s.Slug, s.OwnerEmail, s.PlanName AS CurPlan, s.PlanEndsAt AS CurEnds
                                             FROM dbo.PlanRequests r JOIN dbo.Stores s ON s.Id = r.StoreId WHERE r.Id IN (" + string.Join(",", ids) + ")"))
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        var d = Billing.RequestJson(r);
                        d["store"] = r["StoreName"]; d["slug"] = r["Slug"]; d["email"] = r["OwnerEmail"];
                        d["currentPlan"] = r["CurPlan"] as string ?? ""; d["currentEnds"] = Billing.Iso(r["CurEnds"]);
                        list.Add(d);
                    }
            list = list.OrderBy(d => ids.IndexOf(Convert.ToInt32(d["id"]))).ToList();   // the page in the list's order
            // pending plan requests: what approving would do now (new / renew / downgrade later / a full period of a pricier plan)
            foreach (var d in list.Where(x => (string)x["status"] == "pending" && (string)x["kind"] == "plan"))
            {
                var st = Db.StoreById(c, Convert.ToInt32(d["storeId"])); var pl = Billing.Plan(c, Convert.ToInt32(d["planId"]));
                if (st != null && pl != null) { var ch = Billing.ChangeFor(c, st, pl); d["change"] = ch.Kind; d["changeStarts"] = ch.StartsAt.ToString("o"); d["blocked"] = ch.Blocked; }
            }
            // «دعوة تاجر»: the stores that subscribed from this store's link and gave this request its discount
            foreach (var d in list.Where(x => Convert.ToInt32(x["refMonths"]) > 0)) d["refStores"] = Referral.Behind(c, Convert.ToInt32(d["id"]));
            // ...and whether the requesting store itself signed up from another store's invite link (null = it didn't)
            var invitedBy = Referral.InvitedBy(c, list.Select(x => Convert.ToInt32(x["storeId"])));
            foreach (var d in list) { Dictionary<string, object> v; d["invitedBy"] = invitedBy.TryGetValue(Convert.ToInt32(d["storeId"]), out v) ? v : null; }
            // a plan that includes WhatsApp (the number the owner will link comes in waPhone, with no separate WhatsApp amount)
            foreach (var d in list.Where(x => (string)x["kind"] == "plan" || (string)x["kind"] == "upgrade")) d["waInPlan"] = Billing.PlanHasWa(Convert.ToInt32(d["planId"]));
            int pending;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.PlanRequests WHERE Status = 'pending'")) pending = (int)cmd.ExecuteScalar();
            // every request: its type (kept from when it was sent; older ones worked out from kind/change), and for a pending one
            // where the store stands now and what approving does on the calendar
            var stores = new Dictionary<int, StoreInfo>();
            foreach (var d in list)
            {
                if (string.IsNullOrEmpty(d["what"] as string))
                    d["what"] = (string)d["kind"] == "plan" ? (d.ContainsKey("change") ? (string)d["change"] : "new") : (string)d["kind"] == "wa" ? "wa-new" : (string)d["kind"];
                if ((string)d["status"] != "pending") continue;
                int sid = Convert.ToInt32(d["storeId"]); StoreInfo st;
                if (!stores.TryGetValue(sid, out st)) stores[sid] = st = Db.StoreById(c, sid);
                if (st == null) continue;
                d["now"] = StoreNow(c, st);
                d["outcome"] = Outcome(c, st, d);
            }
            var res = new Dictionary<string, object> { { "requests", list }, { "pending", pending }, { "f", f }, { "counts", counts } };
            AdminPage.Put(res, "", page, pages, inGroup.Count);
            return res;
        }

        // Where a store stands right now: its plan, the WhatsApp service, and this month's use (for the request cards)
        static Dictionary<string, object> StoreNow(SqlConnection c, StoreInfo st)
        {
            var u = Db.PlanUsage(c, st.Id); int used = u.Messages, lim = 0; if (!Billing.OnTrial(st)) Billing.Shown(c, st, Billing.DataChars(c, st.Id), u.Messages, out used, out lim);
            double pct = Billing.OnTrial(st) ? (Billing.TrialEnded(c, st) ? 100 : Billing.TrialUsed(c, st) * 100.0 / Math.Max(1, Billing.FreeMessages(c))) : lim > 0 ? used * 100.0 / lim : 100;
            return new Dictionary<string, object> {
                { "plan", st.PlanName ?? "" }, { "planEnds", st.PlanEndsAt.HasValue ? st.PlanEndsAt.Value.ToString("o") : "" }, { "planExpired", Billing.Expired(st) },
                { "trial", Billing.OnTrial(st) }, { "waOn", WaAccount.HasService(st) }, { "waInPlan", Billing.WaInPlan(st) },
                { "waUntil", WaAccount.Until(st).HasValue ? WaAccount.Until(st).Value.ToString("o") : "" },
                { "messages", u.Messages }, { "usagePct", Math.Round(Math.Min(999, pct), 0) }, { "pool", st.PoolFrom.HasValue && !Billing.OnTrial(st) } };
        }

        // What approving a pending request does on the calendar (the same rules as Activate / Upgrade / AddService / the top-up)
        static Dictionary<string, object> Outcome(SqlConnection c, StoreInfo st, Dictionary<string, object> d)
        {
            var o = new Dictionary<string, object>(); var now = DateTime.UtcNow;
            string kind = (string)d["kind"]; int months = Convert.ToInt32(d["months"]);
            if (kind == "plan" || kind == "upgrade")
            {
                var p = Billing.Plan(c, Convert.ToInt32(d["planId"]));
                if (p != null)
                {
                    var ch = Billing.ChangeFor(c, st, p);
                    DateTime start = kind == "upgrade" || ch.Kind == "upgrade" || ch.Kind == "new" ? now : ch.StartsAt;
                    DateTime end = kind == "upgrade" && st.PlanEndsAt.HasValue ? st.PlanEndsAt.Value : start.AddDays(p.DurationDays * Math.Max(1, months));
                    o["planStarts"] = start.ToString("o"); o["planEnds"] = end.ToString("o");
                    // a plan that includes WhatsApp: the service runs with it, nothing to add on Wapilot's side but a number for this store
                    // (waiting after a higher plan: WhatsApp still opens the day it's approved, Billing.WaInPlan)
                    if (p.IncludesWa) { o["waInPlan"] = true; o["waStarts"] = (ch.Kind == "downgrade" ? now : start).ToString("o"); o["waEnds"] = end.ToString("o"); }
                    // leaving it for a plan without WhatsApp: the service keeps the time already paid for
                    else if (Billing.WaInPlan(st) && (kind == "upgrade" || ch.Kind == "upgrade")) o["waKeptUntil"] = st.PlanEndsAt.Value.ToString("o");
                }
            }
            if (kind == "wa" && (d["what"] as string) == "wa-add" && st.WaUntil.HasValue)
            {
                // more numbers on the running service (WaLines.cs): from now until its own renewal date, which doesn't move
                o["waStarts"] = now.ToString("o"); o["waEnds"] = st.WaUntil.Value.ToString("o"); o["waAdd"] = true;
            }
            else if (kind == "wa" || (d["wa"] is bool && (bool)d["wa"]))
            {
                var ws = st.WaUntil.HasValue && st.WaUntil.Value > now ? st.WaUntil.Value : now;
                o["waStarts"] = ws.ToString("o"); o["waEnds"] = ws.AddDays(WaAccount.ServiceDays).ToString("o");
            }
            if (kind == "shop")
            {
                // the store's rent (SellyStore): 30 days from today, or after the end of the month still running
                var sr = Shops.ByStore(c, st.Id); var ss = sr != null && sr.RentUntil.HasValue && sr.RentUntil.Value > now ? sr.RentUntil.Value : now;
                o["shopStarts"] = ss.ToString("o"); o["shopEnds"] = ss.AddDays(Shops.RentDays * Math.Max(1, months)).ToString("o");
                // more than one store in the request: each one's month
                var key = d.ContainsKey("shopIds") ? d["shopIds"] as string : null;
                if (!string.IsNullOrEmpty(key))
                    o["shops"] = ShopBrands.RentIds(key, st.Id).Select(x =>
                    {
                        var h = Shops.ByStore(c, x); var a = h != null && h.RentUntil.HasValue && h.RentUntil.Value > now ? h.RentUntil.Value : now;
                        return new Dictionary<string, object> { { "name", h != null ? h.Name : "#" + x }, { "starts", a.ToString("o") }, { "ends", a.AddDays(Shops.RentDays * Math.Max(1, months)).ToString("o") } };
                    }).ToList();
            }
            if (kind == "topup") o["topupUntil"] = st.PoolFrom.HasValue && st.PlanEndsAt.HasValue ? st.PlanEndsAt.Value.ToString("o") : new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1).AddSeconds(-1).ToString("o");
            return o;
        }

        // the admin's answer, once the owner is told (PlanTell: WhatsApp from Sellybot's number + the phone app); waWhy = why no WhatsApp
        // message can go to the owner ("" = it goes)
        static Decision Decided(SqlConnection c, int requestId, Dictionary<string, object> d)
        {
            d["waWhy"] = PlanTell.Decided(c, requestId) ?? "";
            return new Decision { Ok = true, Data = d };
        }
        // an answer to a request: what it made, or why it couldn't (XPay.cs approves a paid card request the same way, with no admin page waiting)
        public class Decision { public bool Ok; public int Status; public string Code, Message; public Dictionary<string, object> Data; }
        static Decision No(int status, string code, string message = null) { return new Decision { Status = status, Code = code, Message = message }; }

        static void RequestDecide(SqlConnection c, Dictionary<string, object> b, HttpResponse res, bool approve)
        {
            var d = Decide(c, b, approve);
            if (d.Ok) Web.Json(res, 200, d.Data); else if (d.Message == null) Web.Error(res, d.Status, d.Code); else Web.Error(res, d.Status, d.Code, d.Message);
        }

        internal static Decision Decide(SqlConnection c, Dictionary<string, object> b, bool approve)
        {
            var id = Web.Int(b, "id");
            if (id == null) return No(400, "bad_request");
            int storeId = 0, planId = 0, months = 0; decimal price = 0, amount = 0; string status = null, method = null, refNo = null, note = null, kind = "plan"; long units = 0;
            bool waAddon = false; decimal waEgp = 0;   // the WhatsApp service asked for with this request, and its share of the amount
            int waCount = 1; string reqWhat = null;    // how many WhatsApp numbers (WaLines.cs), and "wa-add" = more numbers on the running service
            int reqMsgs = 0;                           // extra messages: how many were asked for (0 = an older +% request)
            Billing.OldInfo old = null;                 // «السعر القديم»: what the request got at the store's old price
            string payRef = null;                       // the payment's reference number (الرقم المرجعي), kept with the payment record
            string shopIds = null;                      // a rent for more than one of the merchant's stores (ShopBrands.cs)
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.PlanRequests WHERE Id = @id", "@id", id.Value))
            using (var r = cmd.ExecuteReader())
                if (r.Read())
                {
                    storeId = (int)r["StoreId"]; planId = (int)r["PlanId"]; months = (int)r["Months"]; price = (decimal)r["PriceEgp"]; amount = (decimal)r["AmountEgp"];
                    status = (string)r["Status"]; method = r["PaymentMethod"] as string; refNo = r["PaymentRef"] as string; note = r["Note"] as string; payRef = r["RefNo"] as string;
                    kind = r["Kind"] as string ?? "plan"; units = r["Units"] == DBNull.Value ? 0 : Convert.ToInt64(r["Units"]);
                    waAddon = r["WaAddon"] is bool && (bool)r["WaAddon"]; waEgp = r["WaEgp"] == DBNull.Value ? 0 : (decimal)r["WaEgp"];
                    waCount = r["WaCount"] is int ? Math.Max(1, (int)r["WaCount"]) : 1; reqWhat = r["What"] as string;
                    reqMsgs = r["Msgs"] == DBNull.Value ? 0 : (int)r["Msgs"]; shopIds = ShopBrands.Col(r, "ShopIds");
                    if (r["OldPrice"] != DBNull.Value) old = new Billing.OldInfo { Price = (decimal)r["OldPrice"], LeftAfter = r["OldLeft"] == DBNull.Value ? 0 : (int)r["OldLeft"] };
                }
            if (status == null) return No(404, "not_found", "الطلب مش موجود.");
            if (status != "pending") return No(409, "decided", "الطلب ده اتراجع قبل كده.");
            string adminNote = Web.Str(b, approve ? "note" : "reason", 500);

            if (!approve)
            {
                if (string.IsNullOrWhiteSpace(adminNote)) return No(400, "need_reason", "اكتب سبب الرفض عشان يظهر لصاحب المتجر.");
                using (var cmd = Db.Cmd(c, "UPDATE dbo.PlanRequests SET Status='rejected', AdminNote=@n, DecidedAt=SYSUTCDATETIME() WHERE Id=@id AND Status='pending'", "@n", adminNote, "@id", id.Value)) cmd.ExecuteNonQuery();
                Referral.Release(c, id.Value);   // its invites go back to the store
                return Decided(c, id.Value, new Dictionary<string, object> { { "ok", true } });
            }

            var s = Db.StoreById(c, storeId);
            var p = Billing.Plan(c, planId);
            if (s == null) return No(404, "not_found", "المتجر مش موجود.");
            if (p == null && kind != "wa" && kind != "shop") return No(404, "no_plan", "الباقة دي اتمسحت. ارفض الطلب واطلب من صاحب المتجر يختار باقة تانية.");
            var paid = DecOf(b, "paidEgp") ?? amount;
            if (paid < 0 || paid > price * 10) return No(400, "bad_paid", "المبلغ المدفوع مش منطقي.");
            string notes = string.Join(" · ", new[] { string.IsNullOrWhiteSpace(payRef) ? null : "الرقم المرجعي: " + payRef,
                string.IsNullOrWhiteSpace(refNo) || refNo == "—" ? null : (payRef == null ? "رقم العملية: " : "من: ") + refNo, note, adminNote }.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (notes.Length > 500) notes = notes.Substring(0, 500);
            int subId;
            if (kind == "wa" && reqWhat == "wa-add")
            {
                // more numbers on the running service (WaLines.cs): paid for the days left, so its renewal date stays where it is
                if (!(s.WaUntil.HasValue && s.WaUntil.Value > DateTime.UtcNow)) return No(400, "wa_ended", "أرقام الواتساب الزيادة عند المتجر ده خلصت قبل الموافقة، فالمبلغ كان على أيام خلاص عدّت. ارفض الطلب وخليه يطلب عدد الأرقام اللي عايزه من جديد.");
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Subscriptions(StoreId, PlanId, PlanName, Months, PriceEgp, DiscountEgp, PaidEgp, PaymentMethod, Notes, StartsAt, EndsAt, Kind, WaCount)
                                             OUTPUT INSERTED.Id VALUES (@s, @p, @n, 0, @price, @disc, @paid, @method, @notes, SYSUTCDATETIME(), @end, 'wa', @k)",
                    "@s", s.Id, "@p", planId > 0 ? (object)planId : DBNull.Value, "@n", WaAccount.ServiceName + " · " + waCount + " رقم إضافي", "@price", price, "@disc", Math.Max(0, price - paid),
                    "@paid", paid, "@method", (object)method ?? DBNull.Value, "@notes", (object)notes ?? DBNull.Value, "@end", s.WaUntil.Value, "@k", waCount)) subId = (int)cmd.ExecuteScalar();
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaCount = WaCount + @k WHERE Id=@s; UPDATE dbo.PlanRequests SET Status='approved', AdminNote=@n, SubscriptionId=@sub, DecidedAt=SYSUTCDATETIME() WHERE Id=@id",
                    "@k", waCount, "@s", s.Id, "@n", (object)adminNote ?? DBNull.Value, "@sub", subId, "@id", id.Value)) cmd.ExecuteNonQuery();
                return Decided(c, id.Value, new Dictionary<string, object> { { "ok", true }, { "kind", "wa" }, { "endsAt", s.WaUntil.Value.ToString("o") } });
            }
            if (kind == "wa")
            {
                // the WhatsApp service alone: its months from today, or after the end of the service that's still running, for this many numbers
                var waEnd = WaAccount.AddService(c, s, planId, Math.Max(1, months), price, paid, method, notes, out subId);
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.Subscriptions SET WaCount=@k WHERE Id=@sub; UPDATE dbo.Stores SET WaCount=@k WHERE Id=@s;
                    UPDATE dbo.PlanRequests SET Status='approved', AdminNote=@n, SubscriptionId=@sub, DecidedAt=SYSUTCDATETIME() WHERE Id=@id",
                    "@k", waCount, "@s", s.Id, "@n", (object)adminNote ?? DBNull.Value, "@sub", subId, "@id", id.Value)) cmd.ExecuteNonQuery();
                return Decided(c, id.Value, new Dictionary<string, object> { { "ok", true }, { "kind", "wa" }, { "endsAt", waEnd.ToString("o") } });
            }
            if (kind == "shop" && shopIds != null)
            {
                // the rent of more than one of the merchant's stores in one transfer: a month for each, every store its own payment row,
                // the amount split evenly (the request's own store takes what's left of the pounds). A store deleted meanwhile is skipped.
                var ids = ShopBrands.RentIds(shopIds, s.Id); var shops = new List<Dictionary<string, object>>();
                decimal each = Math.Round(price / ids.Count, 2), eachPaid = Math.Round(paid / ids.Count, 2);
                int firstSub = 0; DateTime firstEnd = DateTime.UtcNow;
                for (int i = ids.Count - 1; i >= 0; i--)
                {
                    var x = ids[i] == s.Id ? s : Db.StoreById(c, ids[i]); if (x == null) continue;
                    bool own = i == 0; int sid;
                    var xEnd = ShopRent.Add(c, x, Math.Max(1, months), own ? price - each * (ids.Count - 1) : each, own ? paid - eachPaid * (ids.Count - 1) : eachPaid, method, notes, out sid);
                    if (own) { firstSub = sid; firstEnd = xEnd; }
                    shops.Insert(0, new Dictionary<string, object> { { "id", x.Id }, { "endsAt", xEnd.ToString("o") } });
                }
                using (var cmd = Db.Cmd(c, "UPDATE dbo.PlanRequests SET Status='approved', AdminNote=@n, SubscriptionId=@sub, DecidedAt=SYSUTCDATETIME() WHERE Id=@id", "@n", (object)adminNote ?? DBNull.Value, "@sub", firstSub > 0 ? (object)firstSub : DBNull.Value, "@id", id.Value)) cmd.ExecuteNonQuery();
                return Decided(c, id.Value, new Dictionary<string, object> { { "ok", true }, { "kind", "shop" }, { "endsAt", firstEnd.ToString("o") }, { "shops", shops } });
            }
            if (kind == "shop")
            {
                var shopEnd = ShopRent.Add(c, s, Math.Max(1, months), price, paid, method, notes, out subId);
                using (var cmd = Db.Cmd(c, "UPDATE dbo.PlanRequests SET Status='approved', AdminNote=@n, SubscriptionId=@sub, DecidedAt=SYSUTCDATETIME() WHERE Id=@id", "@n", (object)adminNote ?? DBNull.Value, "@sub", subId, "@id", id.Value)) cmd.ExecuteNonQuery();
                return Decided(c, id.Value, new Dictionary<string, object> { { "ok", true }, { "kind", "shop" }, { "endsAt", shopEnd.ToString("o") } });
            }
            if (kind == "topup")
            {
                // extra quota counts for the month it is approved in; recorded with the payments (Months = 0) for the revenue page
                if (Billing.Expired(s)) return No(400, "expired", "باقة المتجر ده خلصت. الرصيد الإضافي مش هيفيده، ارفض الطلب وخليه يجدد الباقة الأول.");
                var now = DateTime.UtcNow;
                var monthEnd = s.PoolFrom.HasValue && s.PlanEndsAt.HasValue ? s.PlanEndsAt.Value : new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1).AddSeconds(-1);
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Subscriptions(StoreId, PlanId, PlanName, Months, PriceEgp, DiscountEgp, PaidEgp, PaymentMethod, Notes, StartsAt, EndsAt, Kind)
                                             OUTPUT INSERTED.Id VALUES (@s, @p, @n, 0, @price, @disc, @paid, @method, @notes, @start, @end, 'topup')",
                    "@s", s.Id, "@p", p.Id, "@n", "رصيد إضافي · " + (reqMsgs > 0 ? reqMsgs + " رسالة · " : "") + p.Name, "@price", price, "@disc", Math.Max(0, price - paid), "@paid", paid,
                    "@method", (object)method ?? DBNull.Value, "@notes", notes, "@start", now, "@end", monthEnd)) subId = (int)cmd.ExecuteScalar();
                using (var cmd = Db.Cmd(c, "UPDATE dbo.PlanRequests SET Status='approved', AdminNote=@n, SubscriptionId=@sub, Month=@m, DecidedAt=SYSUTCDATETIME() WHERE Id=@id",
                    "@n", (object)adminNote ?? DBNull.Value, "@sub", subId, "@m", Db.Month, "@id", id.Value)) cmd.ExecuteNonQuery();
                return Decided(c, id.Value, new Dictionary<string, object> { { "ok", true }, { "kind", "topup" }, { "units", units }, { "endsAt", monthEnd.ToString("o") } });
            }
            // the WhatsApp service bought with the plan: the plan's payment row gets the plan's share, the service its own row (below)
            decimal waPaid = 0;
            if (waAddon && waEgp > 0) { waPaid = Math.Min(waEgp, paid); price = Math.Max(0, price - waEgp); paid -= waPaid; }
            // upgrade: the higher plan now, same end date (the amount was the price difference when the owner asked)
            DateTime start = DateTime.UtcNow;
            var end = kind == "upgrade" ? Billing.Upgrade(c, s, p, price, paid, method, notes, out subId)
                                        : Billing.Activate(c, s, p, months, price, paid, method, notes, out subId, out start);
            Billing.AfterPlanPayment(c, s, p, old, start);   // keep, start or drop the store's old price
            Referral.Use(c, id.Value);                       // the invites this request took are used
            Referral.Paid(c, s.Id, paid);                    // the store that invited this one earns its pounds (its first paid plan)
            // after the plan (a plan that can't start leaves the service alone): a month from today, or after the running service
            if (waAddon && waEgp > 0)   // always one month: it renews on its own
            {
                int waSub; WaAccount.AddService(c, s, p.Id, 1, waEgp, waPaid, method, notes, out waSub);
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Subscriptions SET WaCount=@k WHERE Id=@sub; UPDATE dbo.Stores SET WaCount=@k WHERE Id=@s;", "@k", waCount, "@sub", waSub, "@s", s.Id)) cmd.ExecuteNonQuery();
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.PlanRequests SET Status='approved', AdminNote=@n, SubscriptionId=@sub, DecidedAt=SYSUTCDATETIME() WHERE Id=@id",
                "@n", (object)adminNote ?? DBNull.Value, "@sub", subId, "@id", id.Value)) cmd.ExecuteNonQuery();
            return Decided(c, id.Value, new Dictionary<string, object> { { "ok", true }, { "kind", kind }, { "startsAt", start.ToString("o") }, { "endsAt", end.ToString("o") } });
        }

        static void SubscriptionCancel(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "storeId");
            if (id == null) { Web.Error(res, 400, "bad_request"); return; }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET PlanId=NULL, PlanName=NULL, PlanEndsAt=NULL, NextPlanId=NULL, NextPlanName=NULL, NextDays=NULL, PoolFrom=NULL, MonthlyTokenLimit=@l WHERE Id=@id", "@l", FreeLimit(), "@id", id.Value)) cmd.ExecuteNonQuery();
            Web.Json(res, 200, new { ok = true });
        }

        static void SubscriptionDelete(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id");
            if (id == null) { Web.Error(res, 400, "bad_request"); return; }
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.Subscriptions WHERE Id=@id", "@id", id.Value)) cmd.ExecuteNonQuery();
            Web.Json(res, 200, new { ok = true });
        }

        // «🧾 الاشتراكات»: 10 a page from the server (the user's rule for admin lists, 2026-12-13). q = the store's name / link or the
        // plan, f = a month ("2026-11", "" = every month); the KPIs (paid, how many, discounts) count everything the search and
        // month find, not one page; months = every month that has a payment, for the month picker.
        static Dictionary<string, object> Subscriptions(SqlConnection c, string q, string month, int page)
        {
            q = AdminPage.Cut(q); month = (month ?? "").Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(month, @"^\d{4}-\d{2}$")) month = "";
            string where = " FROM dbo.Subscriptions x JOIN dbo.Stores s ON s.Id = x.StoreId WHERE (@q = '' OR s.Name LIKE @l OR s.Slug LIKE @l OR x.PlanName LIKE @l)" +
                           " AND (@m = '' OR CONVERT(CHAR(7), x.CreatedAt, 126) = @m)";
            var args = new object[] { "@q", q, "@l", AdminPage.Like(q), "@m", month };
            int total; decimal paid, disc;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*), ISNULL(SUM(x.PaidEgp), 0), ISNULL(SUM(x.DiscountEgp), 0)" + where, args))
            using (var r = cmd.ExecuteReader()) { r.Read(); total = r.GetInt32(0); paid = Convert.ToDecimal(r[1]); disc = Convert.ToDecimal(r[2]); }
            int pages; page = AdminPage.Fit(page, total, out pages);
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT x.*, s.Name AS StoreName, s.Slug" + where + " ORDER BY x.CreatedAt DESC, x.Id DESC OFFSET @o ROWS FETCH NEXT @n ROWS ONLY",
                args.Concat(new object[] { "@o", (page - 1) * AdminPage.Per, "@n", AdminPage.Per }).ToArray()))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) { var d = SubRow(r); d["store"] = r["StoreName"]; d["slug"] = r["Slug"]; list.Add(d); }
            var months = new List<string>();
            using (var cmd = Db.Cmd(c, "SELECT DISTINCT CONVERT(CHAR(7), CreatedAt, 126) AS M FROM dbo.Subscriptions ORDER BY M DESC"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) months.Add((string)r[0]);
            var res = new Dictionary<string, object> { { "subscriptions", list }, { "q", q }, { "f", month }, { "months", months },
                { "sum", new Dictionary<string, object> { { "paid", paid }, { "count", total }, { "discount", disc } } } };
            AdminPage.Put(res, "", page, pages, total);
            return res;
        }

        // ---------- support tickets ----------
        // the home's latest (status "active" = not closed)
        public static Dictionary<string, object> Tickets(SqlConnection c, string status, int top = 300)
        {
            string where = status == "open" ? "WHERE t.Status = 'open'" : status == "answered" ? "WHERE t.Status = 'answered'" : status == "closed" ? "WHERE t.Status = 'closed'"
                         : status == "active" ? "WHERE t.Status <> 'closed'" : "";
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP (@top) " + TicketCols + " FROM dbo.Tickets t LEFT JOIN dbo.Stores s ON s.Id = t.StoreId " + where + " ORDER BY CASE t.Status WHEN 'open' THEN 0 WHEN 'answered' THEN 1 ELSE 2 END, t.UpdatedAt DESC", "@top", top))
            using (var r = cmd.ExecuteReader()) while (r.Read()) list.Add(TicketRow(r));
            return new Dictionary<string, object> { { "tickets", list } };
        }

        const string TicketCols = @"t.*, s.Name AS StoreName, s.Slug,
                  (SELECT COUNT(*) FROM dbo.TicketMessages m WHERE m.TicketId = t.Id) AS Msgs,
                  (SELECT TOP 1 Body FROM dbo.TicketMessages m WHERE m.TicketId = t.Id ORDER BY m.Id DESC) AS LastBody";

        // a ticket from Sellybot's WhatsApp may have no store (WaTicket.cs): its number stands for it
        static string TicketWho(object storeName, object phone)
        {
            var n = storeName as string; if (!string.IsNullOrEmpty(n)) return n;
            var p = phone as string; return string.IsNullOrEmpty(p) ? "واتساب Sellybot" : "واتساب " + WaTicket.Ltr("+" + p);
        }

        static Dictionary<string, object> TicketRow(SqlDataReader r)
        {
            var last = r["LastBody"] as string ?? "";
            return new Dictionary<string, object> {
                { "id", r["Id"] }, { "storeId", r["StoreId"] is DBNull ? 0 : (int)r["StoreId"] }, { "store", TicketWho(r["StoreName"], r["Phone"]) }, { "slug", r["Slug"] as string ?? "" },
                { "subject", r["Subject"] }, { "category", r["Category"] }, { "via", r["Via"] as string ?? "" }, { "phone", r["Phone"] as string ?? "" },
                { "status", r["Status"] }, { "messages", r["Msgs"] }, { "last", last.Length > 140 ? last.Substring(0, 140) + "…" : last },
                { "created", Billing.Iso(r["CreatedAt"]) }, { "updated", Billing.Iso(r["UpdatedAt"]) } };
        }

        // «🎧 الدعم الفني»: 10 a page from the server (the user's rule for admin lists, 2026-12-04), the ones needing an answer first.
        // q = words of the subject, the store's name / id / email, a WhatsApp number, or #12; the counts per status follow q, «open» doesn't (the badge).
        public const int TicketsPerPage = 10;
        static readonly string[] TicketKinds = { "open", "answered", "closed", "all" };
        public static Dictionary<string, object> TicketsPage(SqlConnection c, string status, string q, int page)
        {
            if (!TicketKinds.Contains(status)) status = "open";
            q = (q ?? "").Trim(); if (q.Length > 80) q = q.Substring(0, 80);
            string like = "%" + q.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
            string digits = new string((ShopJson.Digits(q) ?? "").Where(ch => ch >= '0' && ch <= '9').ToArray());
            int idQ; if (digits.Length > 9 || !int.TryParse(digits, out idQ)) idQ = 0;
            string search = q.Length == 0 ? "1=1" : q.StartsWith("#") && idQ > 0 ? "t.Id = @id"
                : "(t.Subject LIKE @q OR s.Name LIKE @q OR s.Slug LIKE @q OR s.OwnerEmail LIKE @q" + (digits.Length >= 4 ? " OR t.Phone LIKE @d OR s.OwnerPhone LIKE @d" : "") + ")";
            var args = new object[] { "@q", like, "@d", "%" + (digits.Length > 10 ? digits.Substring(digits.Length - 10) : digits) + "%", "@id", idQ };

            var counts = new Dictionary<string, object> { { "open", 0 }, { "answered", 0 }, { "closed", 0 }, { "all", 0 } };
            int all = 0;
            using (var cmd = Db.Cmd(c, "SELECT t.Status, COUNT(*) FROM dbo.Tickets t LEFT JOIN dbo.Stores s ON s.Id = t.StoreId WHERE " + search + " GROUP BY t.Status", args))
            using (var r = cmd.ExecuteReader()) while (r.Read()) { var k = r[0] as string ?? ""; int n = (int)r[1]; all += n; if (counts.ContainsKey(k)) counts[k] = n; }
            counts["all"] = all;
            int total = (int)counts[status];
            int pages = Math.Max(1, (total + TicketsPerPage - 1) / TicketsPerPage);
            page = Math.Max(1, Math.Min(page, pages));

            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT " + TicketCols + " FROM dbo.Tickets t LEFT JOIN dbo.Stores s ON s.Id = t.StoreId WHERE " + search + (status == "all" ? "" : " AND t.Status = @st") +
                " ORDER BY CASE t.Status WHEN 'open' THEN 0 WHEN 'answered' THEN 1 ELSE 2 END, t.UpdatedAt DESC, t.Id DESC OFFSET @o ROWS FETCH NEXT @n ROWS ONLY",
                args.Concat(new object[] { "@st", status, "@o", (page - 1) * TicketsPerPage, "@n", TicketsPerPage }).ToArray()))
            using (var r = cmd.ExecuteReader()) while (r.Read()) list.Add(TicketRow(r));
            int open;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Tickets WHERE Status = 'open'")) open = (int)cmd.ExecuteScalar();
            return new Dictionary<string, object> {
                { "tickets", list }, { "status", status }, { "q", q }, { "page", page }, { "pages", pages }, { "total", total }, { "perPage", TicketsPerPage },
                { "counts", counts }, { "open", open } };
        }

        public static List<Dictionary<string, object>> Messages(SqlConnection c, int ticketId)
        {
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.TicketMessages WHERE TicketId = @t ORDER BY Id", "@t", ticketId))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add(new Dictionary<string, object> { { "id", r["Id"] }, { "fromAdmin", r["FromAdmin"] }, { "body", r["Body"] }, { "at", Billing.Iso(r["CreatedAt"]) } });
            return list;
        }

        static void TicketDetail(SqlConnection c, HttpRequest req, HttpResponse res)
        {
            int id; if (!int.TryParse(req.QueryString["id"], out id)) { Web.Error(res, 400, "bad_request"); return; }
            Dictionary<string, object> t = null;
            using (var cmd = Db.Cmd(c, "SELECT t.*, s.Name AS StoreName, s.Slug, s.OwnerEmail, s.PlanName FROM dbo.Tickets t LEFT JOIN dbo.Stores s ON s.Id = t.StoreId WHERE t.Id = @id", "@id", id))
            using (var r = cmd.ExecuteReader())
                if (r.Read()) t = new Dictionary<string, object> {
                    { "id", r["Id"] }, { "storeId", r["StoreId"] is DBNull ? 0 : (int)r["StoreId"] }, { "store", TicketWho(r["StoreName"], r["Phone"]) }, { "slug", r["Slug"] as string ?? "" },
                    { "email", r["OwnerEmail"] as string ?? "" }, { "plan", r["PlanName"] as string ?? "" },
                    { "subject", r["Subject"] }, { "category", r["Category"] }, { "status", r["Status"] }, { "created", Billing.Iso(r["CreatedAt"]) },
                    // from Sellybot's WhatsApp (WaTicket.cs): his number, and the reply goes to him there
                    { "via", r["Via"] as string ?? "" }, { "phone", r["Phone"] as string ?? "" }, { "wa", !(r["WaChat"] is DBNull) } };
            if (t == null) { Web.Error(res, 404, "not_found", "التذكرة مش موجودة."); return; }
            t["messages"] = Messages(c, id);
            Web.Json(res, 200, t);
        }

        static void TicketReply(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id"); var body = Web.Str(b, "body", 4000);
            if (id == null || string.IsNullOrWhiteSpace(body)) { Web.Error(res, 400, "bad_request", "اكتب الرد."); return; }
            if (!TicketExists(c, id.Value)) { Web.Error(res, 404, "not_found", "التذكرة مش موجودة."); return; }
            long mid;
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.TicketMessages(TicketId, FromAdmin, Body) OUTPUT INSERTED.Id VALUES (@t, 1, @b); UPDATE dbo.Tickets SET Status='answered', UpdatedAt=SYSUTCDATETIME() WHERE Id=@t", "@t", id.Value, "@b", body)) mid = Convert.ToInt64(cmd.ExecuteScalar());
            StoreEvents.SupportReply(c, id.Value, mid, body);   // the owner's phone app
            string wa;   // a ticket from Sellybot's WhatsApp: the reply goes to him there too
            try { wa = WaTicket.TellReply(c, id.Value, mid, body); } catch (Exception ex) { Log.Error(ex); wa = "الرد ماوصلهوش على الواتساب (حصلت مشكلة)، بس اتحفظ في التذكرة."; }
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "wa", wa == null ? "" : wa.Length == 0 ? "sent" : "failed" }, { "waWhy", wa ?? "" } });
        }

        static bool TicketExists(SqlConnection c, int id) { using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Tickets WHERE Id=@id", "@id", id)) return (int)cmd.ExecuteScalar() > 0; }

        static void TicketStatus(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id"); var st = Web.Str(b, "status", 20);
            if (id == null || (st != "open" && st != "answered" && st != "closed")) { Web.Error(res, 400, "bad_request"); return; }
            if (!TicketExists(c, id.Value)) { Web.Error(res, 404, "not_found", "التذكرة مش موجودة."); return; }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Tickets SET Status=@s, UpdatedAt=SYSUTCDATETIME() WHERE Id=@id", "@s", st, "@id", id.Value)) cmd.ExecuteNonQuery();
            Web.Json(res, 200, new { ok = true });
        }

        // ---------- settings ----------
        static Dictionary<string, object> SettingsGet(SqlConnection c)
        {
            return new Dictionary<string, object>
            {
                { "usdRate", Billing.UsdRate(c) }, { "whatsapp", Billing.WhatsApp(c) },
                { "adminPhone", Billing.Get(c, "AdminPhone") ?? "" },   // «رقم واتساب التنبيهات (الأدمن)» (WaBridge.ToAdmin)
                { "unitsSmall", Billing.Units(c, "UnitsSmall") }, { "unitsMedium", Billing.Units(c, "UnitsMedium") }, { "unitsLarge", Billing.Units(c, "UnitsLarge") },
                { "freeLimitUsd", Billing.UsdForUnits(FreeLimit()) }, { "freeMessages", Billing.FreeMessages(c) }, { "freeDays", Billing.FreeDays(c) },
                { "paymentInfo", Billing.Get(c, "PaymentInfo") ?? "" },
                { "payNumber", Billing.Get(c, "PayNumber") ?? "" }, { "payQr", Billing.PayQrVersion(c) },
                { "periodDiscounts", Billing.PeriodDiscounts(c).Where(kv => kv.Key > 1).ToDictionary(kv => kv.Key.ToString(CultureInfo.InvariantCulture), kv => (object)kv.Value) },
                // «السعر القديم»: the last day to pay at today's price ("" = off), and for how many first months
                { "oldPriceUntil", Billing.OldPriceCutoff(c).HasValue ? Billing.Get(c, "OldPriceUntil") : "" }, { "oldPriceMonths", Billing.OldPriceMonths(c) }, { "referralEgp", Referral.Egp(c) },
            };
        }

        // InstaPay's QR for the plan request form: { data: "data:image/png;base64,..." } or { remove: true }
        static void PayQrUpload(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            if (BoolOf(b, "remove")) { Billing.PayQrDelete(c); Web.Json(res, 200, SettingsGet(c)); return; }
            var s = Web.Str(b, "data", 1450000) ?? "";
            var m = System.Text.RegularExpressions.Regex.Match(s, @"^data:(image/(?:png|jpeg|webp));base64,([A-Za-z0-9+/=]+)$");
            if (!m.Success) { Web.Error(res, 400, "bad_image", "ارفع صورة PNG أو JPG."); return; }
            byte[] d;
            try { d = Convert.FromBase64String(m.Groups[2].Value); } catch (FormatException) { Web.Error(res, 400, "bad_image", "الصورة دي مش سليمة."); return; }
            if (d.Length < 100 || d.Length > 1000000) { Web.Error(res, 400, "bad_image_size", "الصورة لازم تكون أقل من 1 ميجا."); return; }
            string type = m.Groups[1].Value;
            // the bytes must really be that kind of picture
            bool real = type == "image/png" ? d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47
                      : type == "image/jpeg" ? d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF
                      : d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F' && d[8] == 'W' && d[9] == 'E' && d[10] == 'B' && d[11] == 'P';
            if (!real) { Web.Error(res, 400, "bad_image", "الصورة دي مش سليمة."); return; }
            Billing.PayQrSave(c, d, type);
            Web.Json(res, 200, SettingsGet(c));
        }

        // ٠١٢٣ / ۰۱۲۳ typed on a phone -> 0123 (owners' wa.me links and the transfer number need plain digits)
        static string AsciiDigits(string v)
        {
            var sb = new StringBuilder();
            foreach (var ch in v ?? "")
                sb.Append(ch >= '٠' && ch <= '٩' ? (char)('0' + (ch - '٠')) : ch >= '۰' && ch <= '۹' ? (char)('0' + (ch - '۰')) : ch);
            return sb.ToString();
        }

        static void SettingsSave(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            // every value is checked first and saved only when all of them are right (one bad field used to keep the fields before it and drop the rest)
            var save = new List<Action>();
            // a number field that has something in it but isn't a number is a mistake, not "leave it as it is"
            Func<string, bool> typedWrong = k => { object o; return b.TryGetValue(k, out o) && o != null && Convert.ToString(o, CultureInfo.InvariantCulture).Trim() != "" && DecOf(b, k) == null; };
            Func<string, bool> notWhole = k => { var d = DecOf(b, k); return d != null && d.Value != Math.Floor(d.Value); };
            var rate = DecOf(b, "usdRate");
            if (typedWrong("usdRate")) { Web.Error(res, 400, "bad_rate", "سعر الدولار مش منطقي."); return; }
            if (rate != null) { if (rate < 1 || rate > 1000) { Web.Error(res, 400, "bad_rate", "سعر الدولار مش منطقي."); return; } save.Add(() => Billing.Set(c, "UsdRate", rate.Value.ToString(CultureInfo.InvariantCulture))); }
            if (b.ContainsKey("whatsapp"))
            {
                var w = new string(AsciiDigits(Web.Str(b, "whatsapp", 30)).Where(ch => (ch >= '0' && ch <= '9') || ch == '+').ToArray());
                if (w.Length < 8) { Web.Error(res, 400, "bad_whatsapp", "اكتب رقم واتساب صحيح."); return; }
                save.Add(() => Billing.Set(c, "WhatsApp", w));
            }
            foreach (var k in new[] { "unitsSmall", "unitsMedium", "unitsLarge" })
            {
                if (typedWrong(k) || notWhole(k)) { Web.Error(res, 400, "bad_units", "استهلاك الرسالة رقم صحيح من 100 لمليون وحدة."); return; }
                var v = Web.Int(b, k);
                if (v == null) continue;
                if (v < 100 || v > 1000000) { Web.Error(res, 400, "bad_units", "استهلاك الرسالة لازم يكون بين 100 و مليون وحدة."); return; }
                save.Add(() => Billing.Set(c, "U" + k.Substring(1), v.Value.ToString(CultureInfo.InvariantCulture)));
            }
            // «السعر القديم»: the last day (yyyy-MM-dd, empty = off) and how many first months keep the price
            if (b.ContainsKey("oldPriceUntil"))
            {
                var day = (Web.Str(b, "oldPriceUntil", 20) ?? "").Trim(); DateTime dd;
                if (day.Length > 0 && !DateTime.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dd)) { Web.Error(res, 400, "bad_date", "آخر يوم للسعر القديم مش مظبوط."); return; }
                save.Add(() => Billing.Set(c, "OldPriceUntil", day.Length > 0 ? day : "off"));
            }
            if (typedWrong("oldPriceMonths") || notWhole("oldPriceMonths")) { Web.Error(res, 400, "bad_months", "عدد الشهور بالسعر القديم رقم صحيح من 0 لـ 24."); return; }
            var oldMonths = Web.Int(b, "oldPriceMonths");
            if (oldMonths != null)
            {
                if (oldMonths < 0 || oldMonths > 24) { Web.Error(res, 400, "bad_months", "عدد الشهور بالسعر القديم من 0 لـ 24."); return; }
                save.Add(() => Billing.SetOldPriceMonths(c, oldMonths.Value));
            }
            if (typedWrong("referralEgp") || notWhole("referralEgp")) { Web.Error(res, 400, "bad_ref_egp", "خصم الدعوة رقم صحيح بالجنيه من 0 لـ " + Referral.MaxEgp + "."); return; }
            var refEgpSet = Web.Int(b, "referralEgp");   // «دعوة تاجر»: pounds off for each invited store that pays (0 = off)
            if (refEgpSet != null)
            {
                if (refEgpSet < 0 || refEgpSet > Referral.MaxEgp) { Web.Error(res, 400, "bad_ref_egp", "خصم الدعوة من 0 لـ " + Referral.MaxEgp + " جنيه."); return; }
                save.Add(() => Billing.Set(c, "ReferralEgp", refEgpSet.Value.ToString(CultureInfo.InvariantCulture)));
            }
            if (b.ContainsKey("paymentInfo"))
            {
                var pi = (Web.Str(b, "paymentInfo", 400) ?? "").Trim();
                if (pi.Length < 5) { Web.Error(res, 400, "bad_payment_info", "اكتب طريقة الدفع اللي هتظهر لأصحاب المتاجر."); return; }
                save.Add(() => Billing.Set(c, "PaymentInfo", pi));
            }
            if (b.ContainsKey("adminPhone"))   // «رقم واتساب التنبيهات (الأدمن)»: empty = off (the old way: the admin stores' own numbers)
            {
                var raw = (Web.Str(b, "adminPhone", 40) ?? "").Trim();
                var ap = raw.Length == 0 ? "" : WaChat.Phone(raw);
                if (ap == null) { Web.Error(res, 400, "bad_admin_phone", "اكتب رقم واتساب التنبيهات صح، مثلًا 01001234567 أو 201001234567."); return; }
                save.Add(() => Billing.Set(c, "AdminPhone", ap));
            }
            if (b.ContainsKey("payNumber"))
            {
                var pn = AsciiDigits(Web.Str(b, "payNumber", 40)).Trim();
                if (pn.Count(ch => ch >= '0' && ch <= '9') < 8) { Web.Error(res, 400, "bad_pay_number", "اكتب رقم التحويل صح، مثلًا 01001234567."); return; }
                save.Add(() => Billing.Set(c, "PayNumber", pn));
            }
            object pd;
            if (b.TryGetValue("periodDiscounts", out pd) && pd is Dictionary<string, object>)
            {
                var parts = new List<string>();
                foreach (var kv in (Dictionary<string, object>)pd)
                {
                    int m; decimal pct;
                    if (!int.TryParse(kv.Key, out m) || !Billing.Periods.Contains(m) || m == 1) continue;
                    if (!decimal.TryParse(Convert.ToString(kv.Value, CultureInfo.InvariantCulture), NumberStyles.Number, CultureInfo.InvariantCulture, out pct) || pct < 0 || pct >= 90)
                    { Web.Error(res, 400, "bad_discount", "خصم المدة لازم يكون من 0 لـ 89%."); return; }
                    parts.Add(m + ":" + pct.ToString(CultureInfo.InvariantCulture));
                }
                save.Add(() => Billing.Set(c, "PeriodDiscounts", string.Join(",", parts)));
            }
            foreach (var a in save) a();
            Web.Json(res, 200, SettingsGet(c));
        }

        static void ChangePassword(HttpContext ctx, SqlConnection c, int adminId, Dictionary<string, object> b, HttpResponse res)
        {
            var cur = Web.Str(b, "current", 200) ?? ""; var nw = Web.Str(b, "password", 200) ?? "";
            string hash;
            using (var cmd = Db.Cmd(c, "SELECT PasswordHash FROM dbo.Admins WHERE Id=@id", "@id", adminId)) hash = cmd.ExecuteScalar() as string;
            if (hash == null || !Web.CheckPassword(cur, hash)) { Web.Error(res, 400, "bad_current", "الباسورد الحالي غلط."); return; }
            if (nw.Length < 8) { Web.Error(res, 400, "weak_password", "الباسورد الجديد لازم يكون 8 حروف على الأقل."); return; }
            if (nw == cur) { Web.Error(res, 400, "same_password", "اختار باسورد مختلف عن الحالي."); return; }
            // a new password ends every other sign-in: the cookies given before now and the phone app's devices (this one stays in)
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.Admins SET PasswordHash=@h, DefaultPassword=0, SignedOutAt=DATEADD(SECOND, DATEDIFF(SECOND, '2020-01-01', SYSUTCDATETIME()), '2020-01-01') WHERE Id=@id;
                                         UPDATE dbo.AdminDevices SET RevokedAt=SYSUTCDATETIME(), PushToken=NULL WHERE AdminId=@id AND RevokedAt IS NULL AND TokenHash<>@mine;",
                "@h", Web.HashPassword(nw), "@id", adminId, "@mine", AdminApp.TokenHash(Web.Str(b, "device", 100) ?? ""))) cmd.ExecuteNonQuery();
            AdminAuth.SignIn(ctx, adminId);
            Web.Json(res, 200, new { ok = true });
        }
    }

    // api/plans.ashx  public list of plans (pricing page + store dashboard)
    //   GET ?mine=1              the signed-in store's requests + subscription history
    //   POST action=request      ask for a plan (planId, months, method, ref, note) -> waits for the super admin
    //   POST action=cancel       cancel my pending request (id)
    public class PlansHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    bool post = req.HttpMethod == "POST";
                    // InstaPay's QR: only for a signed-in store owner (it's on the plan request form)
                    if (!post && req.QueryString["payqr"] == "1")
                    {
                        if (Me.Require(ctx, c) == null) { Web.Error(res, 401, "not_logged_in"); return; }
                        if (!Billing.PayQrServe(c, res)) Web.Error(res, 404, "not_found");
                        return;
                    }
                    if (post && req.QueryString["action"] == "trial") { FreeTrial.Start(ctx, c, res); return; }
                    // a visit to start / pricing / the sign-up form, or the form's error (Funnel.cs): counted per Cairo day, nothing about the visitor kept
                    if (post && req.QueryString["action"] == "hit") { Funnel.Hit(ctx, c, res); return; }
                    if (post && req.QueryString["action"] == "visit") { AdVisits.Tap(ctx, c, res); return; }   // services.html: its WhatsApp button, with the visit's code
                    if (post || req.QueryString["mine"] == "1") { Mine(ctx, c, post); return; }
                    var wa = Billing.WhatsApp(c);
                    var all = new Dictionary<string, object>
                    {
                        { "plans", Billing.Plans(c, false).Select(p => Billing.PlanJson(c, p, false)).ToList() },
                        { "whatsapp", wa }, { "wa", Billing.WaNumber(wa) },
                        { "units", new Dictionary<string, object> { { "small", Billing.Units(c, "UnitsSmall") }, { "medium", Billing.Units(c, "UnitsMedium") }, { "large", Billing.Units(c, "UnitsLarge") } } },
                        { "shopRent", ShopRent.Price(c) },   // «متجري» a month (services.html: a clinic's booking page after its free month)
                        { "paymentInfo", Billing.Get(c, "PaymentInfo") ?? "" },
                        // where owners send the money: the number, and whether there's an InstaPay QR (its version; the picture itself is ?payqr=1)
                        { "payNumber", Billing.Get(c, "PayNumber") ?? "" }, { "payQr", Billing.PayQrVersion(c) },
                        // the lowest plan that includes each locked feature (0 = every plan), for the features list on the pricing page
                        { "gates", PlanGate.Features.ToDictionary(f => f, f => (object)PlanGate.MinPlanId(c, f)) },
                        // WhatsApp isn't in any plan: it's a service added to any plan, for this much a month
                        { "waAddon", new Dictionary<string, object> { { "price", WaLines.MultiPrice(c) }, { "days", WaAccount.ServiceDays },
                            { "multi", WaLines.MultiPrice(c) } } },   // each number's month with more than one (WaLines.cs)
                        // «السعر القديم» while it's open: pay before the end of that day and the first months stay at today's price (null = off / over)
                        { "oldOffer", Billing.OldOfferJson(c) },
                        { "council", Council.On(c) },   // «فكّر معانا» is open (about.html lists it then)
                        // a new sign-up's free trial now (7 days since 2026-12-01; older accounts keep theirs, me.usage.trialDays): «باقتي»'s card
                        { "trial", new Dictionary<string, object> { { "days", Billing.FreeDays(c) }, { "messages", Billing.FreeMessages(c) } } },
                        { "inbox", Inbox.All(c) },   // «💬 محادثاتي» is open to every store (about.html lists it then)
                        // «🎁 هدية الأبلكيشن» (AppGift.cs): a new account made from the phone app gets a code worth this much (0 = off); the plans show it
                        { "appGift", AppGift.On(c) ? AppGift.Amount(c) : 0 },
                    };
                    if (req.QueryString["m"] == "1") Money.Public(ctx, c, all);   // a public page: dollars for a visitor outside Egypt (Money.cs)
                    Web.Json(res, 200, all);
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error"); }
        }

        // no «كاش»: every request wants the reference number of a transfer, which cash never has (the CRO review, 2026-12-03)
        static readonly string[] Methods = { "InstaPay", "أورانج كاش" };
        // an account outside Egypt while cards are off (XPay.On): a transfer from its own country to our InstaPay (the user, 2026-12-17)
        static readonly string[] AbroadMethods = { "urpay", "الراجحي", "STC Bank", "تحويل تاني من برّه مصر" };
        static string[] MethodsOf(SqlConnection c, StoreInfo s) { return Money.Foreign(c, s) ? AbroadMethods : Methods; }

        static void Mine(HttpContext ctx, SqlConnection c, bool post)
        {
            var req = ctx.Request; var res = ctx.Response;
            var s = Me.Require(ctx, c);
            if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
            if (!post)
            {
                var requests = new List<Dictionary<string, object>>();
                using (var cmd = Db.Cmd(c, "SELECT TOP 100 * FROM dbo.PlanRequests WHERE StoreId=@s AND Status NOT IN " + XPay.Hidden + " ORDER BY CreatedAt DESC", "@s", s.Id))
                using (var r = cmd.ExecuteReader()) while (r.Read()) requests.Add(Billing.RequestJson(r));
                var subs = new List<Dictionary<string, object>>();
                using (var cmd = Db.Cmd(c, "SELECT TOP 100 * FROM dbo.Subscriptions WHERE StoreId=@s ORDER BY StartsAt DESC, Id DESC", "@s", s.Id))
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        subs.Add(new Dictionary<string, object> {
                            { "id", r["Id"] }, { "plan", r["PlanName"] }, { "months", r["Months"] }, { "paid", r["PaidEgp"] }, { "kind", r["Kind"] as string ?? "plan" },
                            { "topup", (r["Kind"] as string) == "topup" }, { "startsAt", Billing.Iso(r["StartsAt"]) }, { "endsAt", Billing.Iso(r["EndsAt"]) } });
                // what picking each plan means for this store right now (upgrade / lower plan later / renew / new), for the plan cards and the request form
                var changes = Billing.Plans(c, false).Select(p => Billing.ChangeJson(Billing.ChangeFor(c, s, p), p)).ToList();
                // extra quota options for the running plan (none when there's no plan or it ended)
                var topups = new List<Dictionary<string, object>>();
                var cur = s.PlanId.HasValue && !Billing.Expired(s) ? Billing.Plan(c, s.PlanId.Value) : null;
                if (cur != null)
                    foreach (var pct in Billing.TopupPcts)
                    {
                        long u; var tq = Billing.TopupQuote(cur, pct, out u, Billing.PriceFor(c, s, cur));
                        topups.Add(new Dictionary<string, object> { { "pct", pct }, { "units", u }, { "total", tq.Total } });
                    }
                // extra messages worked out from this store's own pace, with a suggested number and its price
                var topupNeed = cur != null ? Billing.NeedJson(Billing.TopupNeed(c, s, cur)) : null;
                // «السعر القديم»: this store's old price (if it has one), and the offer while it's still open
                var lk = Billing.LockOf(c, s.Id);
                var priceLock = lk == null ? null : Billing.LockJson(c, lk, Billing.Plan(c, lk.PlanId));
                Web.Json(res, 200, new Dictionary<string, object> { { "requests", requests }, { "subscriptions", subs }, { "methods", MethodsOf(c, s) }, { "topups", topups }, { "changes", changes }, { "topupNeed", topupNeed },
                    { "priceLock", priceLock }, { "oldOffer", Billing.OldOfferJson(c) }, { "referral", Referral.OwnerJson(c, req, s) } });
                return;
            }
            if (!Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
            string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
            var b = Web.Body(req, 4000);

            if (action == "card-check")   // the owner is back from XPay's page (XPay.cs)
            {
                if (!Web.Allow("cardcheck:" + s.Id, 30, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "استنى شوية وحدّث الصفحة."); return; }
                Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "state", XPay.Check(c, s.Id, (Web.Str(b, "session", 100) ?? "").Trim()) } });
                return;
            }
            if (action == "cancel")
            {
                var id = Web.Int(b, "id");
                int n;
                using (var cmd = Db.Cmd(c, "UPDATE dbo.PlanRequests SET Status='cancelled', DecidedAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s AND Status='pending'", "@id", id ?? 0, "@s", s.Id)) n = cmd.ExecuteNonQuery();
                if (n == 0) { Web.Error(res, 404, "not_found", "مالقيناش طلب مستني مراجعة نلغيه."); return; }
                Referral.Release(c, id.Value);   // its invites go back
                Web.Json(res, 200, new { ok = true });
                return;
            }
            if (action != "request") { Web.Error(res, 404, "unknown_action"); return; }

            // dry: only what it comes to (Sellybot's own chat says it before the owner transfers, sitebot-flows.js); nothing is saved
            object dryAsk; bool dry = b.TryGetValue("dry", out dryAsk) && dryAsk is bool && (bool)dryAsk;
            if (!Web.Allow((dry ? "planquote:" : "planreq:") + s.Id, dry ? 40 : 6, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "بعت طلبات كتير، استنى شوية."); return; }
            // a payment page left open is closed first (its invites go back before this one is priced); paid meanwhile, it counts and this request isn't sent
            if (!dry && XPay.PutAway(c, s)) { Web.Error(res, 409, "just_paid", "دفعتك اللي فاتت وصلت وباقتك اتفعّلت. حدّث الصفحة."); return; }
            // a merchant's second store rides the main store's plan (ShopBrands.Ride): plans and extra messages are asked from the main
            // store; its own WhatsApp numbers and store rent stay here
            var askKind = Web.Str(b, "kind", 10) ?? "";
            var fromMain = askKind == "wa" || askKind == "shop" ? null : ShopBrands.PlanAskFromMain(s);
            if (fromMain != null) { Web.Error(res, 409, "main_store_plan", fromMain); return; }
            bool topup = (Web.Str(b, "kind", 10) ?? "") == "topup";
            PlanInfo p; int months; Billing.Quote q; long units = 0; string kind = topup ? "topup" : "plan";
            bool waOnly = (Web.Str(b, "kind", 10) ?? "") == "wa";
            bool shopOnly = (Web.Str(b, "kind", 10) ?? "") == "shop";   // the store's rent (SellyStore, ShopRent.cs): a month at a time, on its own
            Shop shopRow = null; string shopIds = null;   // ShopIds: more than one of the merchant's stores in one rent request (ShopBrands.cs)
            // the WhatsApp service for how many numbers (WaLines.cs): count, and "add" = more numbers on the running service (paid for the days left)
            bool waAdd = waOnly && (Web.Str(b, "mode", 10) ?? "") == "add";
            // a renewal that doesn't say how many: all the numbers the store has now (a lower number would cut the others off)
            int waNow = waOnly && !waAdd && !Billing.WaInPlan(s) && s.WaUntil.HasValue ? Math.Max(s.WaCount, string.IsNullOrEmpty(s.WaInstance) ? 1 : 1 + WaLines.Extra(c, s.Id)) : 1;
            int waCount = Math.Max(1, Math.Min(WaLines.Max, Web.Int(b, "count") ?? waNow));
            WaLines.WaQuote waQ = null;
            int topupMsgs = 0; string topupCalc = null;   // extra messages: how many, and how the suggestion was worked out
            Billing.OldInfo old = null;                  // «السعر القديم»: what this plan request gets at the store's old price (kept for the admin)
            if (waOnly)
            {
                // WhatsApp on its own (more numbers) goes on top of a running plan only (the user, 2026-12-15: «ماينفعش حد يعمل طلب وهو الباقة
                // بتاعته مش معمولة»): WhatsApp is inside every plan, and with no plan the account locks after the trial whatever was paid here.
                if (!s.IsAdmin && !Billing.Running(s))
                {
                    Web.Error(res, 400, "need_plan", s.PlanId.HasValue
                        ? "باقتك خلصت. جدّدها الأول من «باقتي»، وبعدها تقدر تضيف أرقام واتساب."
                        : "اشترك في باقة الأول من «باقتي». رقم الواتساب الأول جوه كل الباقات، وبعد ما باقتك تتفعّل تقدر تضيف أرقام زيادة.");
                    return;
                }
                // The request keeps the store's current plan for reference (0 = the admin's own store, with no plan).
                p = s.PlanId.HasValue ? (Billing.Plan(c, s.PlanId.Value) ?? new PlanInfo { Id = s.PlanId.Value, Name = s.PlanName ?? "" }) : new PlanInfo { Id = 0, Name = "" };
                kind = "wa"; months = 1;
                q = new Billing.Quote { Months = 1 };   // the service's price is added below
            }
            else if (shopOnly)
            {
                if (!Shops.Visible(c, s)) { Web.Error(res, 404, "not_open", "المتاجر لسه مافتحتش."); return; }
                var rent = ShopRent.Price(c);
                if (rent <= 0) { Web.Error(res, 400, "no_price", "سعر المتجر لسه ماتحددش. كلّمنا."); return; }
                // the stores it pays for (the ones ticked, ShopBrands.RentStores; none = this one). The request goes on the first of
                // them, the signed-in store when it's ticked: its «باقتي» shows it and its owner hears about it (the same merchant)
                List<StoreInfo> rentFor;
                try { rentFor = ShopBrands.RentStores(c, s, b); }
                catch (ShopException ex) { Web.Error(res, 400, ex.Code, ex.Message); return; }
                if (rentFor.Count == 1 && Shops.InPlan(c, rentFor[0])) { Web.Error(res, 400, "in_plan", "المتجر جوه باقتك، مش محتاج إيجار لوحده."); return; }
                s = rentFor[0]; shopIds = ShopBrands.RentKey(rentFor);
                shopRow = Shops.ByStore(c, s.Id);
                p = s.PlanId.HasValue ? (Billing.Plan(c, s.PlanId.Value) ?? new PlanInfo { Id = s.PlanId.Value, Name = s.PlanName ?? "" }) : new PlanInfo { Id = 0, Name = "" };
                kind = "shop"; months = 1;
                var all = rent * rentFor.Count;
                q = new Billing.Quote { Months = 1, Price = all, Discount = 0, Total = all, Pct = 0 };   // no discounts on it (old price, invites, periods)
                // for the admin's card and the store's history: which stores, and how the amount was worked out
                if (shopIds != null) topupCalc = ShopBrands.Names(c, rentFor.Select(x => x.Id).ToList()) + ": " + rentFor.Count + " × " + rent.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " ج.م";
            }
            else if (topup)
            {
                // extra quota for this month: only on a running plan, priced from that plan
                if (!s.PlanId.HasValue || Billing.Expired(s)) { Web.Error(res, 400, "no_active_plan", "الرصيد الإضافي للباقات الشغالة بس. لو باقتك خلصت، جدّدها الأول."); return; }
                p = Billing.Plan(c, s.PlanId.Value);
                if (p == null) { Web.Error(res, 404, "no_plan", "باقتك مش متاحة دلوقتي، كلّمنا."); return; }
                int askMsgs = Web.Int(b, "msgs") ?? 0;
                if (askMsgs > 0)
                {
                    // a number of messages (suggested from the store's own pace, or typed), priced at the plan's rate per unit
                    var nd = Billing.TopupNeed(c, s, p);
                    if (askMsgs < nd.Min || askMsgs > nd.Max) { Web.Error(res, 400, "bad_msgs", "اختار من " + nd.Min + " لـ " + nd.Max + " رسالة."); return; }
                    units = askMsgs * nd.Per;
                    var tp = Billing.TopupPrice(nd.PricePerMsg, askMsgs);
                    q = new Billing.Quote { Months = 0, Price = tp, Discount = 0, Total = tp, Pct = 0 }; months = 0;
                    topupMsgs = askMsgs; topupCalc = Billing.NeedText(nd, askMsgs);
                }
                else
                {
                    int pct = Web.Int(b, "pct") ?? 0;   // the older choice: +25/50/100% of the plan's quota
                    if (!Billing.TopupPcts.Contains(pct)) { Web.Error(res, 400, "bad_pct", "اختار كمية الرصيد الإضافي."); return; }
                    q = Billing.TopupQuote(p, pct, out units, Billing.PriceFor(c, s, p)); months = 0;
                }
            }
            else
            {
                var planId = Web.Int(b, "planId"); months = Web.Int(b, "months") ?? 1;
                p = planId.HasValue ? Billing.Plan(c, planId.Value) : null;
                if (p == null || !p.IsActive) { Web.Error(res, 404, "no_plan", "الباقة دي مش متاحة دلوقتي."); return; }
                if (Salla.RenewsIt(c, s)) { Web.Error(res, 409, "pays_in_salla", Salla.RenewThere); return; }   // he'd pay twice
                if (Zid.RenewsIt(c, s)) { Web.Error(res, 409, "pays_in_zid", Zid.RenewThere); return; }
                var ch = Billing.ChangeFor(c, s, p);
                if (ch.Blocked != null) { Web.Error(res, 409, "next_waiting", ch.Blocked); return; }
                // «عرض الشهرين»: once per merchant (any of their stores, sent or approved), one period, never renewed
                if (p.OncePerStore)
                {
                    if (Billing.UsedOnce(c, s, p.Id)) { Web.Error(res, 409, "once_used", "عرض «" + p.Name + "» بيتاخد مرة واحدة بس لكل تاجر، وانت طلبته قبل كده. اختار باقة تانية من «باقتي»."); return; }
                    months = 1;
                }
                if (ch.Kind == "upgrade")
                {
                    // a higher plan from now on: same end date, the price difference for the days left
                    kind = "upgrade"; months = 0;
                    q = new Billing.Quote { Months = 0, Price = ch.Amount, Discount = 0, Total = ch.Amount, Pct = 0 };
                    old = Billing.OldFor(c, s, p, 0);   // before the cut-off, the higher plan's price now becomes its old price
                }
                else
                {
                    if (!Billing.Periods.Contains(months)) { Web.Error(res, 400, "bad_months", "اختار مدة: شهر أو 4 أو 6 أو 12 شهر."); return; }
                    if (!Billing.OpenPeriods.Contains(months)) { Web.Error(res, 400, "period_soon", "الاشتراك لأكتر من شهر هيكون متاح قريب. اختار شهر دلوقتي."); return; }
                    old = Billing.OldFor(c, s, p, months);
                    q = Billing.QuoteFor(c, p, months, old);
                }
            }
            // «دعوة تاجر»: a plan (new / renew / lower plan later) takes the store's earned invites, ReferralEgp pounds each, as many as
            // its price holds (not the WhatsApp service added below, not an upgrade's difference)
            int refK = 0, refEach = Referral.Egp(c); decimal refEgp = 0;
            if (kind == "plan" && !p.NoDiscounts)   // a plan with no discounts doesn't take them: they wait for a plan that does
            {
                refK = Referral.Take(q.Total, Referral.Available(c, s.Id), refEach);
                refEgp = refK * (decimal)refEach;
                if (refEgp <= 0) refK = 0; else { q.Discount += refEgp; q.Total -= refEgp; }
            }
            // «كوبون خصم» (PlanCoupons.cs): the admin's fixed amount off a plan (new / renewal / later / upgrade), after the invite discount,
            // never below 0 and never on the WhatsApp service added below. A plan with no discounts («الاقتصادية») takes only the owner's
            // «🎁 هدية الأبلكيشن» code (AppGift.cs; the user, 2026-12-05: «عايزها تطبق على الاقتصادية»), never another coupon
            string cpTyped = (Web.Str(b, "coupon", 40) ?? "").Trim(); PlanCoupons.Coupon cp = null; decimal cpEgp = 0;
            if (cpTyped.Length > 0)
            {
                if (kind != "plan" && kind != "upgrade") { Web.Error(res, 400, "coupon_kind", "كوبون الخصم بيتطبق على طلب باقة بس."); return; }
                string cpWhy; cp = PlanCoupons.Check(c, s.Id, cpTyped, out cpWhy);
                if (cp == null) { Web.Error(res, 400, "bad_coupon", cpWhy); return; }
                if (p.NoDiscounts && cp.Source != AppGift.Source)
                { Web.Error(res, 400, "coupon_plan", "باقة «" + p.Name + "» سعرها ثابت ومن غير خصومات، فالكوبون ده مش بيتطبق عليها."); return; }
                if (p.NoAppGift && cp.Source == AppGift.Source)
                { Web.Error(res, 400, "coupon_plan", "كود هدية الأبلكيشن مش بيتطبق على «" + p.Name + "». تقدر تستخدمه على أي باقة تانية."); return; }
                cpEgp = Math.Min(cp.Amount, Math.Max(0, q.Total));
                q.Discount += cpEgp; q.Total -= cpEgp;
            }
            // kind "wa": more WhatsApp numbers on top of a running plan (the first one is inside every plan, nothing to ask for with it)
            bool wantWa = waOnly;
            string waPhone = null; decimal waEgp = 0;
            // a running plan that includes WhatsApp: its one number comes and renews with that plan; what's bought on its own is more numbers
            // (WaLines.cs, at the "more than one" price). Adding numbers needs the paid service running (else it's a month of them).
            if (waAdd && !(s.WaUntil.HasValue && s.WaUntil.Value > DateTime.UtcNow)) waAdd = false;
            // a plan (new, renewed, or later): approving it turns WhatsApp on (Billing.WaInPlan) and the owner links the number from «واتساب»
            // (the user, 2026-11-23). The number they'll link is optional, so the admin can see it.
            if (!waOnly && !topup && !shopOnly)
            {
                var ph = Web.Str(b, "waPhone", 40);
                if (!dry && !string.IsNullOrWhiteSpace(ph)) { waPhone = WaChat.Phone(ph); if (waPhone == null) { Web.Error(res, 400, "bad_wa_phone", "رقم الواتساب ده مش مظبوط، اكتبه كده مثلًا 01001234567."); return; } }
            }
            if (wantWa)
            {
                // the number they'll link: needed for a first number; more numbers (added, or on top of a plan with WhatsApp inside) may skip it
                var rawPhone = Web.Str(b, "waPhone", 40);
                bool phoneOptional = waOnly && (waAdd || Billing.WaInPlan(s));
                waPhone = WaChat.Phone(rawPhone);
                if (!dry && waPhone == null && !(phoneOptional && string.IsNullOrWhiteSpace(rawPhone))) { Web.Error(res, 400, "bad_wa_phone", "اكتب رقم الواتساب اللي هتربطه بالمساعد، مثلًا 01001234567."); return; }
                // one month of the extra numbers (they renew monthly on their own), each at the same price;
                // added numbers pay only the days left until their renewal date
                waQ = WaLines.Quote(c, s, waCount, waAdd);
                waEgp = waQ.Amount;
                q.Price += waEgp; q.Total += waEgp;
            }
            if (dry)
            {
                bool pl = kind == "plan" || kind == "upgrade";
                Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "dry", true }, { "kind", kind }, { "total", q.Total }, { "planName", pl ? p.Name : "" }, { "includesWa", pl && p.IncludesWa },
                    { "regular", pl ? (object)Billing.FinalPrice(p) : null }, { "oldPrice", pl && old != null ? (object)old.Price : null }, { "refAmount", refEgp }, { "refCount", refK }, { "refEach", refK > 0 ? refEach : 0 }, { "couponCode", cp != null ? cp.Code : "" }, { "couponAmount", cpEgp }, { "couponValue", cp != null ? cp.Amount : 0m },
                    { "waAmount", waEgp }, { "waCount", waQ != null ? waQ.Count : 0 }, { "waUnit", waQ != null ? waQ.Unit : 0 }, { "waDays", waQ != null ? waQ.Days : 0 }, { "waTotal", waQ != null ? waQ.Total : 0 }, { "waAdd", waQ != null && waQ.Add } });
                return;
            }
            // nothing to pay (a plan at the same price): no transfer to check
            bool free = q.Total <= 0;
            string method = (Web.Str(b, "method", 40) ?? "").Trim();
            // by card on XPay's page (XPay.cs): nothing to type, the payment proves itself. The only way for an account outside Egypt
            bool card = !free && (Web.Str(b, "pay", 10) ?? "") == "card" && XPay.On, abroad = Money.Foreign(c, s);
            if (!free && !card && abroad && XPay.On) { Web.Error(res, 400, "card_only", "الدفع من برّه مصر بالكارت بس."); return; }
            var methods = abroad ? AbroadMethods : Methods;
            if (!free && !card && !methods.Contains(method)) { Web.Error(res, 400, "bad_method", "اختار طريقة الدفع."); return; }
            string refNo = (Web.Str(b, "ref", 100) ?? "").Trim();
            if (!free && !card && refNo.Length < 3) { Web.Error(res, 400, "need_ref", "اكتب رقم العملية أو الرقم اللي حوّلت منه، عشان نقدر نتأكد من الدفع."); return; }
            if (free) { method = methods.Contains(method) ? method : "—"; refNo = refNo.Length > 0 ? refNo : "—"; }
            // the reference number InstaPay shows after the transfer: required, and one payment backs one request only
            string payRef = Billing.NormRef(Web.Str(b, "refNo", 80));
            if (card) { method = XPay.Method; refNo = "—"; payRef = null; }
            if (!free && !card && !Billing.RefLooksRight(payRef)) { Web.Error(res, 400, "need_refno", abroad ? "اكتب رقم العملية اللي ظهرلك بعد التحويل (من 6 لـ 30 حرف أو رقم)." : "اكتب الرقم المرجعي اللي ظهرلك في InstaPay بعد التحويل (من 6 لـ 30 حرف أو رقم)."); return; }
            var phoneWhy = free || card ? null : Billing.RefPhoneWhy(c, payRef, s.OwnerPhone);
            if (phoneWhy != null) { Web.Error(res, 400, "ref_is_phone", phoneWhy); return; }
            if (!free && !card && Billing.RefUsed(c, payRef)) { Web.Error(res, 409, "ref_used", Billing.RefUsedMessage); return; }
            string note = (Web.Str(b, "note", 500) ?? "").Trim();
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.PlanRequests WHERE StoreId=@s AND Status='pending'", "@s", s.Id))
                if ((int)cmd.ExecuteScalar() > 0) { Web.Error(res, 409, "has_pending", "عندك طلب لسه بيتراجع. استنى الرد عليه، أو الغيه وابعت طلب جديد."); return; }

            // what the request means right now, kept for the admin's cards and the store's history
            string what = kind == "topup" ? "topup" : kind == "upgrade" ? "upgrade" : kind == "wa" ? (waAdd ? "wa-add" : s.WaUntil.HasValue ? "wa-renew" : "wa-new") : kind == "shop" ? (shopRow != null && shopRow.RentUntil.HasValue ? "shop-renew" : "shop-new") : Billing.ChangeFor(c, s, p).Kind;
            // added numbers: how the amount was worked out, for the admin's card and the store's history
            if (waAdd && waQ != null) topupCalc = waQ.Count + " رقم × " + waQ.Unit.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " ج.م × " + waQ.Days + " يوم من " + WaAccount.ServiceDays;
            int newId;
            try
            {
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.PlanRequests(StoreId, PlanId, PlanName, Months, PriceEgp, DiscountEgp, AmountEgp, PaymentMethod, PaymentRef, Note, Kind, Units, WaAddon, WaEgp, WaPhone, RefNo, What, Msgs, Calc, OldPrice, OldLeft, RefMonths, RefEgp, WaCount, CouponId, CouponCode, CouponEgp, CouponApp, CouponAppAt, ShopIds, Status)
                                             OUTPUT INSERTED.Id VALUES (@s, @p, @n, @m, @price, @disc, @amt, @method, @ref, @note, @kind, @units, @wa, @waEgp, @waPhone, @refNo, @what, @msgs, @calc, @oldP, @oldL, @refM, @refE, @waN, @cpId, @cpCode, @cpEgp, @cpApp, @cpAppAt, @shopIds, @status)",
                    "@status", card ? "paying" : "pending", "@shopIds", (object)shopIds ?? DBNull.Value,
                    "@cpId", cp != null ? (object)cp.Id : DBNull.Value, "@cpCode", cp != null ? (object)cp.Code : DBNull.Value, "@cpEgp", cp != null ? (object)cpEgp : DBNull.Value,
                    // «🎁 هدية الأبلكيشن» (AppGift.cs): the card says it's the app's gift, from which phone and since when
                    "@cpApp", cp != null && cp.Source == AppGift.Source ? (object)(cp.SourceInfo ?? "app") : DBNull.Value, "@cpAppAt", cp != null && cp.Source == AppGift.Source ? (object)cp.CreatedAt : DBNull.Value,
                    "@waN", wantWa && waQ != null ? (object)waQ.Count : DBNull.Value,
                    "@refM", refK > 0 ? (object)refK : DBNull.Value, "@refE", refK > 0 ? (object)refEgp : DBNull.Value,
                    "@oldP", old != null ? (object)old.Price : DBNull.Value, "@oldL", old != null ? (object)old.LeftAfter : DBNull.Value,
                    "@s", s.Id, "@p", p.Id, "@n", p.Name, "@m", months, "@price", q.Price, "@disc", q.Discount, "@amt", q.Total,
                    "@wa", wantWa, "@waEgp", wantWa ? (object)waEgp : DBNull.Value, "@waPhone", (object)waPhone ?? DBNull.Value,   // WaPhone without WaAddon = a plan that includes WhatsApp
                    "@what", what, "@msgs", topupMsgs > 0 ? (object)topupMsgs : DBNull.Value, "@calc", (object)topupCalc ?? DBNull.Value,
                    "@method", method, "@ref", refNo, "@note", note.Length == 0 ? (object)DBNull.Value : note,
                    "@kind", kind, "@units", topup ? (object)units : DBNull.Value, "@refNo", free || card ? DBNull.Value : (object)payRef)) newId = (int)cmd.ExecuteScalar();
            }
            // two requests with the same reference at the same moment: the unique index lets only one in
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { Web.Error(res, 409, "ref_used", Billing.RefUsedMessage); return; }
            if (refK > 0) Referral.Hold(c, s.Id, newId, refK);
            if (card)
            {
                string why, title = kind == "topup" ? topupMsgs + " رسالة زيادة" : kind == "wa" ? "أرقام الواتساب" : kind == "shop" ? (shopIds != null ? "إيجار " + ShopBrands.RentIds(shopIds, s.Id).Count + " متاجر، شهر" : "إيجار المتجر، شهر")
                    : kind == "upgrade" ? "ترقية لباقة " + p.Name : "باقة " + p.Name + (months > 1 ? "، " + months + " شهور" : p.DurationDays == 60 ? "، شهرين" : "، شهر");
                var url = XPay.Start(c, req, s, newId, title + " من Sellybot", q.Total, out why);
                if (url == null) { Web.Error(res, 502, "pay_failed", why); return; }
                Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "id", newId }, { "pay", url } });
                return;
            }
            PlanTell.Received(c, newId);   // «📩 وصلنا طلبك» on WhatsApp and the phone, before the admin decides
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "id", newId }, { "amount", q.Total }, { "refMonths", refK }, { "refAmount", refEgp } });
        }
    }

    // api/support.ashx  store owner's support tickets: GET list | GET ?id= | POST action=create|reply|close
    public class SupportHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (req.HttpMethod == "GET")
                    {
                        int id;
                        if (int.TryParse(req.QueryString["id"], out id))
                        {
                            Dictionary<string, object> t = null;
                            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.Tickets WHERE Id=@id AND StoreId=@s", "@id", id, "@s", s.Id))
                            using (var r = cmd.ExecuteReader())
                                if (r.Read()) t = new Dictionary<string, object> { { "id", r["Id"] }, { "subject", r["Subject"] }, { "category", r["Category"] }, { "status", r["Status"] }, { "created", Billing.Iso(r["CreatedAt"]) } };
                            if (t == null) { Web.Error(res, 404, "not_found", "التذكرة مش موجودة."); return; }
                            t["messages"] = SuperAdminHandler.Messages(c, id);
                            Web.Json(res, 200, t);
                            return;
                        }
                        var list = new List<Dictionary<string, object>>();
                        using (var cmd = Db.Cmd(c, @"SELECT t.*, (SELECT COUNT(*) FROM dbo.TicketMessages m WHERE m.TicketId=t.Id) AS Msgs FROM dbo.Tickets t
                                                     WHERE t.StoreId=@s ORDER BY CASE t.Status WHEN 'answered' THEN 0 WHEN 'open' THEN 1 ELSE 2 END, t.UpdatedAt DESC", "@s", s.Id))
                        using (var r = cmd.ExecuteReader())
                            while (r.Read()) list.Add(new Dictionary<string, object> { { "id", r["Id"] }, { "subject", r["Subject"] }, { "category", r["Category"] }, { "status", r["Status"] }, { "messages", r["Msgs"] }, { "updated", Billing.Iso(r["UpdatedAt"]) } });
                        Web.Json(res, 200, new Dictionary<string, object> { { "tickets", list } });
                        return;
                    }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    var b = Web.Body(req, 20000);
                    var action = (req.QueryString["action"] ?? "").ToLowerInvariant();
                    if (action == "create")
                    {
                        if (!Web.Allow("tk:" + s.Id, 6, TimeSpan.FromDays(1))) { Web.Error(res, 429, "rate_limited", "فتحت تذاكر كتير النهارده، كمّل في تذكرة مفتوحة أو كلّمنا واتساب."); return; }
                        var subject = Web.Str(b, "subject", 150); var body = Web.Str(b, "body", 4000);
                        var cat = Web.Str(b, "category", 30) ?? "other";
                        if (!new[] { "technical", "billing", "data", "suggestion", "other" }.Contains(cat)) cat = "other";
                        if (string.IsNullOrWhiteSpace(subject) || subject.Length < 3) { Web.Error(res, 400, "bad_subject", "اكتب عنوان للمشكلة."); return; }
                        if (string.IsNullOrWhiteSpace(body) || body.Length < 5) { Web.Error(res, 400, "bad_body", "اكتب تفاصيل المشكلة."); return; }
                        int id;
                        using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Tickets(StoreId, Subject, Category) OUTPUT INSERTED.Id VALUES (@s, @sub, @cat)", "@s", s.Id, "@sub", subject, "@cat", cat)) id = (int)cmd.ExecuteScalar();
                        using (var cmd = Db.Cmd(c, "INSERT INTO dbo.TicketMessages(TicketId, FromAdmin, Body) VALUES (@t, 0, @b)", "@t", id, "@b", body)) cmd.ExecuteNonQuery();
                        Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "id", id } });
                        return;
                    }
                    var tid = Web.Int(b, "id");
                    bool mine = false;
                    if (tid.HasValue) using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Tickets WHERE Id=@id AND StoreId=@s", "@id", tid.Value, "@s", s.Id)) mine = (int)cmd.ExecuteScalar() > 0;
                    if (!mine) { Web.Error(res, 404, "not_found", "التذكرة مش موجودة."); return; }
                    if (action == "reply")
                    {
                        if (!Web.Allow("tkr:" + s.Id, 40, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "استنى شوية وجرّب تاني."); return; }
                        var body = Web.Str(b, "body", 4000);
                        if (string.IsNullOrWhiteSpace(body)) { Web.Error(res, 400, "bad_body", "اكتب ردك."); return; }
                        using (var cmd = Db.Cmd(c, "INSERT INTO dbo.TicketMessages(TicketId, FromAdmin, Body) VALUES (@t, 0, @b); UPDATE dbo.Tickets SET Status='open', UpdatedAt=SYSUTCDATETIME() WHERE Id=@t", "@t", tid.Value, "@b", body)) cmd.ExecuteNonQuery();
                        Web.Json(res, 200, new { ok = true });
                        return;
                    }
                    if (action == "close")
                    {
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.Tickets SET Status='closed', UpdatedAt=SYSUTCDATETIME() WHERE Id=@t", "@t", tid.Value)) cmd.ExecuteNonQuery();
                        Web.Json(res, 200, new { ok = true });
                        return;
                    }
                    Web.Error(res, 404, "unknown_action");
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }
    }
}
