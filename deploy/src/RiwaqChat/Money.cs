// Which currency an account sees and pays in (the user, 2026-12-17: ads in Saudi Arabia and the Gulf: «اي حد من مصر يدفع بالمصري ويظهرله
// الباقات بالمصري، وفي السعودية او دول الخليج يبقى بالدولار»).
//   an account   by its owner's WhatsApp number: +20 = Egyptian pounds, any other country = dollars. Not by where they browse from, so the
//                price doesn't move with a trip or a VPN
//   a visitor    by the country Cloudflare says they're in (CF-IPCountry); unknown = Egypt. ?cc=SA shows another country's prices
// Every price and payment is still kept in pounds (Plans.PriceEgp, PlanRequests.AmountEgp, Subscriptions.PaidEgp): dollars are worked out
// from it at the dollar's rate in the admin's settings (UsdRate), rounded up to a whole dollar.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Web;

namespace RiwaqChat
{
    public static class Money
    {
        public static decimal Rate(SqlConnection c) { var r = Billing.UsdRate(c); return r > 0 ? r : 53; }
        public static decimal Usd(decimal egp, decimal rate) { return egp <= 0 ? 0 : Math.Ceiling(egp / rate); }

        // the owner's number is another country's (a second store: its main store's number)
        public static bool Foreign(SqlConnection c, StoreInfo s)
        {
            if (s == null) return false;
            string phone = s.OwnerPhone;
            if (string.IsNullOrWhiteSpace(phone) && s.ParentId.HasValue) { var p = Db.StoreById(c, s.ParentId.Value); phone = p == null ? null : p.OwnerPhone; }
            return ForeignPhone(phone);
        }
        public static bool ForeignPhone(string phone)
        {
            var n = Offers.Norm(phone);
            return !string.IsNullOrEmpty(n) && !n.StartsWith("20", StringComparison.Ordinal) && !n.StartsWith("0", StringComparison.Ordinal);
        }

        // the visitor's country: two letters, or "" when nobody says
        public static string Country(HttpRequest req)
        {
            var asked = (req.QueryString["cc"] ?? "").Trim().ToUpperInvariant();
            if (Two(asked)) return asked;
            var v = (req.Headers["CF-IPCountry"] ?? "").Trim().ToUpperInvariant();
            return Two(v) && v != "XX" && v != "T1" && Web.FromCloudflare(req.UserHostAddress) ? v : "";
        }
        static bool Two(string v) { return v.Length == 2 && v.All(ch => (ch >= 'A' && ch <= 'Z') || ch == '1'); }

        public static Dictionary<string, object> Json(SqlConnection c, bool foreign)
        {
            return new Dictionary<string, object> { { "cur", foreign ? "USD" : "EGP" }, { "rate", Rate(c) }, { "card", XPay.On }, { "feePct", XPay.On ? XPay.FeePct(foreign) : 0 }, { "feeFixed", XPay.FeeFixed } };
        }

        // api/plans.ashx?m=1 (the public pages): the same answer with every price in dollars for a visitor outside Egypt. The dashboard and
        // the phone app don't send m=1: they get pounds, as before.
        public static void Public(HttpContext ctx, SqlConnection c, Dictionary<string, object> d)
        {
            var me = Me.Require(ctx, c); string cc = Country(ctx.Request);
            bool f = ctx.Request.QueryString["cc"] != null && cc.Length > 0 || me == null ? cc.Length > 0 && cc != "EG" : Foreign(c, me);
            var mj = Json(c, f); mj["cc"] = cc; d["money"] = mj;
            if (!f) return;
            decimal rate = Rate(c);
            foreach (var p in (IEnumerable<Dictionary<string, object>>)d["plans"])
            {
                Put(p, rate, "priceEgp", "finalPrice");
                p["description"] = Text(p["description"] as string, rate);
                var off = p["discount"] as Dictionary<string, object>;
                if (off != null && off["type"] as string == "amount") off["value"] = (decimal)p["priceEgp"] - (decimal)p["finalPrice"];
                foreach (var q in (IEnumerable<Dictionary<string, object>>)p["periods"]) { Put(q, rate, "total", "perMonth", "price"); q["save"] = Math.Max(0, (decimal)q["price"] - (decimal)q["total"]); }
            }
            Put(d["waAddon"] as Dictionary<string, object>, rate, "price", "multi");
            Put(d, rate, "shopRent", "appGift");
        }
        // a price inside a sentence: «شهرين بـ 700 ج.م» → «شهرين بـ 14 دولار»
        public static string Text(string s, decimal rate)
        {
            return s == null ? null : System.Text.RegularExpressions.Regex.Replace(s, @"(\d[\d,]*)\s*ج\.م", m => Usd(decimal.Parse(m.Groups[1].Value.Replace(",", "")), rate).ToString("0") + " دولار");
        }

        // سيلّي, for somebody outside Egypt: today's prices in dollars and how they pay, after the prices in pounds its prompt holds
        public static string BotNote(SqlConnection c)
        {
            decimal r = Rate(c); var t = new System.Text.StringBuilder("\n\nالزائر ده من برّه مصر. الأسعار بالنسباله بالدولار بس، ومتقولش له أي سعر بالجنيه ولا InstaPay ولا أورانج كاش:\n");
            foreach (var p in Billing.Plans(c, false))
            {
                decimal fin = Billing.FinalPrice(p);
                t.Append("- ").Append(p.Name).Append(": ").Append(Usd(fin, r).ToString("0")).Append(" دولار ").Append(p.DurationDays == 30 ? "في الشهر" : p.DurationDays == 60 ? "لشهرين" : "لـ " + p.DurationDays + " يوم");
                if (fin < p.PriceEgp) t.Append(" بدل ").Append(Usd(p.PriceEgp, r).ToString("0"));
                t.Append('\n');
            }
            t.Append("أي سعر تاني بالجنيه عندك اقسمه على ").Append(r.ToString("0.##")).Append(" وقرّبه لأعلى رقم صحيح.\n");
            t.Append(XPay.On ? "الدفع: بالكارت أونلاين (فيزا أو ماستركارد) من «باقتي» في لوحته، والباقة بتشتغل لوحدها أول ما الدفع يتم. الكارت بيتسحب منه بالجنيه المصري، والرقم بيظهرله قبل ما يدفع، وبنكه بيحوّله لعملته." : "الدفع: تحويل من تطبيق التحويل بتاعك (زي urpay أو الراجحي أو STC Bank) على InstaPay بتاعنا. بيانات التحويل في «باقتي» في لوحته: يحوّل، ويكتب رقم العملية، والإدارة بتفعّل الباقة أول ما التحويل يوصل. مفيش دفع بالكارت دلوقتي، ومتوعدش بيه. ولو محتاج مساعدة في التحويل يكلّمنا على الواتساب.");
            return t.Append(" و«متجري» (المتجر الأونلاين الجاهز) شغال للبيع جوه مصر بس: محافظات مصر وبالجنيه.").ToString();
        }
        // the visitor of the site's chat: their account's currency, or their country's
        public static bool Visitor(HttpContext ctx, SqlConnection c) { var me = Me.Require(ctx, c); var cc = Country(ctx.Request); return me != null ? Foreign(c, me) : cc.Length > 0 && cc != "EG"; }

        static void Put(Dictionary<string, object> d, decimal rate, params string[] keys)
        {
            if (d != null) foreach (var k in keys) { object v; if (d.TryGetValue(k, out v) && v != null) d[k] = Usd(Convert.ToDecimal(v), rate); }
        }
    }
}
