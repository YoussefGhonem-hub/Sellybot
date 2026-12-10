// «💳 الباقات والعروض» ready messages for the admin's «رسالة للتجار على الواتساب» (the user, 2026-12-11: «عايزك تضيف قسم خاص بالباقات
// ولو عاملين عروض تتضاف اوتوماتيك»). Built from what is live right now, so a new plan, a plan's own offer, «عرض الشهرين», a general
// coupon or «السعر القديم» shows up here by itself and leaves when it ends. Returned with superadmin.ashx?action=merchants as "planIdeas";
// the web (admin-growth.js) and the app (phones_screen.dart) add the app's links under each text, like the fixed ready messages.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RiwaqChat
{
    public static class PlanIdeas
    {
        // Offers.MaxText is 900 with the app's links (about 110 characters) added by the page
        public const int MaxText = 780;
        const string PlanLink = "https://sellybot.online/dashboard.html#plan";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static List<Dictionary<string, object>> Build(SqlConnection c)
        {
            var list = new List<Dictionary<string, object>>();
            var plans = Billing.Plans(c, false);
            if (plans.Count == 0) return list;

            // 1) every plan with today's price
            list.Add(Idea("💳", "باقاتنا وأسعارها", Fit(k => AllPlans(plans, k))));

            // 2) each plan's own offer, and «مرة واحدة» plans («عرض الشهرين»)
            foreach (var p in plans.Where(p => Billing.DiscountActive(p) || p.OncePerStore))
                list.Add(Idea(Billing.DiscountActive(p) ? "🔥" : "🎯", (p.Name.Contains("عرض") ? "" : "عرض ") + "«" + p.Name + "»", Fit(k => PlanOffer(p, k))));

            // 3) general coupons the admin made («أكواد الخصم»), still open
            var fixedNames = plans.Where(p => p.NoDiscounts).Select(p => "«" + p.Name + "»").ToList();
            foreach (var k in Coupons(c))
                list.Add(Idea("🏷️", "كود خصم " + k.Item1, CouponText(k.Item1, k.Item2, k.Item3, fixedNames)));

            // 4) «السعر القديم» while its last day hasn't passed
            var cut = Billing.OldPriceCutoff(c);
            if (cut.HasValue && cut.Value > DateTime.UtcNow)
                list.Add(Idea("⏳", "آخر فرصة للسعر القديم", OldPrice(cut.Value, Billing.OldPriceMonths(c), fixedNames)));

            return list.Where(x => ((string)x["text"]).Length <= MaxText).ToList();
        }

        static Dictionary<string, object> Idea(string icon, string name, string text)
        {
            return new Dictionary<string, object> { { "icon", icon }, { "name", name }, { "text", text } };
        }

        // the longest version that fits: k = how many feature lines each plan may show, from 4 down to 0
        static string Fit(Func<int, string> make)
        {
            for (int k = 4; k >= 0; k--) { var t = make(k); if (t.Length <= MaxText) return t; }
            return make(0);
        }

        static string N(decimal v) { return Math.Round(v, 0, MidpointRounding.AwayFromZero).ToString("#,0", Inv); }

        static string Per(PlanInfo p)
        {
            int d = p.DurationDays;
            return d == 30 ? "في الشهر" : d == 60 ? "للشهرين" : d == 1 ? "ليوم واحد" : d == 2 ? "ليومين" : d <= 10 ? "لـ " + d + " أيام" : "لـ " + d + " يوم";
        }

        static string[] Features(PlanInfo p)
        {
            return (p.Features ?? "").Split('\n').Select(x => x.Trim().TrimStart('-', '•', '✓', '*').Trim()).Where(x => x.Length > 0).ToArray();
        }

        static string Day(DateTime utc)
        {
            DateTime cairo;
            try { cairo = TimeZoneInfo.ConvertTimeFromUtc(utc, TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time")); }
            catch { cairo = utc.AddHours(2); }
            return cairo.Day + "/" + cairo.Month;
        }

        static string PriceLine(PlanInfo p)
        {
            decimal fin = Billing.FinalPrice(p);
            var t = new StringBuilder(N(fin) + " ج.م " + Per(p));
            if (fin < p.PriceEgp) t.Append(" بدل ").Append(N(p.PriceEgp));
            return t.ToString();
        }

        static string AllPlans(List<PlanInfo> plans, int k)
        {
            var t = new StringBuilder("أهلًا يا {المتجر} 👋\nدي باقات Sellybot وأسعارها النهاردة:\n");
            // a line every plan has (like «مساعد ذكي يرد 24 ساعة») says nothing about the difference: each plan shows its own ones
            var common = new HashSet<string>(plans.Count > 1 ? plans.Skip(1).Aggregate((IEnumerable<string>)Features(plans[0]), (a, p) => a.Intersect(Features(p))) : new string[0]);
            foreach (var p in plans)
            {
                t.Append("\n• «").Append(p.Name).Append("»: ").Append(PriceLine(p));
                if (Billing.DiscountActive(p) && !string.IsNullOrWhiteSpace(p.DiscountLabel)) t.Append(" 🔥 ").Append(p.DiscountLabel.Trim());
                if (p.IncludesWa) t.Append("، والواتساب جوه الباقة");
                if (p.OncePerStore) t.Append("، مرة واحدة لكل تاجر");
                var f = Features(p).Where(x => !common.Contains(x)).Take(Math.Min(k, 2)).ToArray();
                if (f.Length > 0) t.Append("\n  ✓ ").Append(string.Join(" · ", f));
            }
            t.Append("\n\nاختار باقتك واشترك من هنا:\n").Append(PlanLink).Append("\n\nمحتار تاخد أنهي باقة؟ ابعتلنا هنا ونقولك الأنسب لمتجرك 🙏");
            return t.ToString();
        }

        static string PlanOffer(PlanInfo p, int k)
        {
            var t = new StringBuilder("أهلًا يا {المتجر} 👋\n");
            if (Billing.DiscountActive(p))
            {
                t.Append("🔥 عرض على باقة «").Append(p.Name).Append("»: ").Append(PriceLine(p));
                if (!string.IsNullOrWhiteSpace(p.DiscountLabel)) t.Append(" (").Append(p.DiscountLabel.Trim()).Append(')');
                t.Append('\n');
                if (p.DiscountEndsAt.HasValue) t.Append("⏳ العرض لحد يوم ").Append(Day(p.DiscountEndsAt.Value.AddSeconds(-1))).Append('\n');
            }
            else t.Append("🎯 باقة «").Append(p.Name).Append("»: ").Append(PriceLine(p)).Append('\n');
            if (p.OncePerStore) t.Append("الباقة دي بتتاخد مرة واحدة بس لكل تاجر، وبعدها تكمّل على أي باقة تانية.\n");
            if (p.IncludesWa) t.Append("والواتساب جوه الباقة من غير اشتراك لوحده.\n");
            var f = Features(p).Take(k).ToArray();
            if (f.Length > 0) { t.Append("\nفيها:\n"); foreach (var x in f) t.Append("✓ ").Append(x).Append('\n'); }
            t.Append("\nاشترك من هنا:\n").Append(PlanLink).Append("\n\nلو عندك أي سؤال ابعتلنا هنا 🙏");
            return t.ToString();
        }

        // (code, amount, until) for each active general coupon with uses left; the app's own one-owner codes stay out
        static List<Tuple<string, decimal, DateTime?>> Coupons(SqlConnection c)
        {
            var res = new List<Tuple<string, decimal, DateTime?>>();
            try
            {
                PlanCoupons.Ensure(c);
                using (var cmd = Db.Cmd(c, @"SELECT k.Code, k.AmountEgp, k.Until, k.MaxUses,
  (SELECT COUNT(*) FROM dbo.PlanRequests r WHERE r.CouponId = k.Id AND r.Status IN ('pending','approved')) AS Used
FROM dbo.PlanCoupons k
WHERE k.Active = 1 AND k.StoreId IS NULL AND ISNULL(k.Source, '') <> 'app' AND (k.Until IS NULL OR k.Until > SYSUTCDATETIME())
ORDER BY k.CreatedAt DESC"))
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        var max = r["MaxUses"] as int?;
                        if (max.HasValue && Convert.ToInt32(r["Used"]) >= max.Value) continue;
                        DateTime? until = r["Until"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["Until"], DateTimeKind.Utc);
                        res.Add(Tuple.Create((string)r["Code"], (decimal)r["AmountEgp"], until));
                        if (res.Count >= 5) break;
                    }
            }
            catch (Exception ex) { Log.Error(ex); }
            return res;
        }

        static string CouponText(string code, decimal amount, DateTime? until, List<string> fixedNames)
        {
            var t = new StringBuilder("أهلًا يا {المتجر} 👋\nعندك كود خصم من Sellybot 🎁\n\n");
            t.Append("الكود: ").Append(code).Append('\n');
            t.Append("الخصم: ").Append(N(amount)).Append(" ج.م على اشتراكك في الباقة");
            if (fixedNames.Count > 0) t.Append(" (ماعدا ").Append(string.Join(" و", fixedNames)).Append(" لأن سعرها ثابت)");
            t.Append('\n');
            if (until.HasValue) t.Append("⏳ الكود شغال لحد يوم ").Append(Day(until.Value.AddSeconds(-1))).Append('\n');
            t.Append("\nاختار باقتك واكتب الكود في خانة «كود خصم» وانت بتطلبها:\n").Append(PlanLink).Append("\n\nلو وقفت في حاجة ابعتلنا هنا 🙏");
            return t.ToString();
        }

        static string OldPrice(DateTime cut, int months, List<string> fixedNames)
        {
            var t = new StringBuilder("أهلًا يا {المتجر} 👋\n⏳ آخر فرصة للسعر القديم!\n\n");
            t.Append("لو اشتركت في أي باقة لحد يوم ").Append(Day(cut.AddSeconds(-1)))
             .Append("، بتفضل على نفس السعر ده أول ").Append(months).Append(months >= 3 && months <= 10 ? " شهور" : " شهر").Append(" حتى لو الأسعار زادت");
            if (fixedNames.Count > 0) t.Append(" (ماعدا ").Append(string.Join(" و", fixedNames)).Append(")");
            t.Append(".\n\nاشترك من هنا:\n").Append(PlanLink).Append("\n\nلو عندك أي سؤال ابعتلنا هنا 🙏");
            return t.ToString();
        }
    }
}
