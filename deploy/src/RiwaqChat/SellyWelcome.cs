// Sellybot's own WhatsApp, somebody new (the ads person, 2026-12-22: «ناس كتير بتكلمنا على الواتساب من الإعلانات، بس أغلبهم مش فاهمين المنتج
// ومش ناويين يدفعوا … من آخر 20 تجربة، 3 بس ربطوا البوت. فمحتاجين نفلتر الناس من الأول»).
// - the first reply, to a number with no account that nobody of ours ever wrote to here, is this text, word for word, no model: what
//   we do (Details.Services: the bot, «متجري», linking his store, the booking page, the rest), the gifts and the plans' offers as they
//   are now (2026-12-27; every number read live, never typed), and 3 questions: his page, messages a day, who answers them now.
//   From a services ad (AdVisits: clinic / beauty / services) «عملاء» and «الحجز» instead of «زباين» and «الأوردر», the bookings first.
// - his answers (WaMessages since the welcome, 3 days): a page link and many messages a day (Many, or «كتير») → the team on WhatsApp
//   (WaBridge.ToAdmin, AdminPhone) to talk to him themselves, once per chat. Everybody else goes on with سيلّي as before (Note()).
// dbo.SellyLeads: one row per chat that got the welcome.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RiwaqChat
{
    public static class SellyWelcome
    {
        public const string Mark = "عشان أفيدك صح:";
        public const int Many = 20;          // messages a day that are «رسايل كتير»
        const int AnswerDays = 3;            // his answers count this long after the welcome

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"IF OBJECT_ID('dbo.SellyLeads') IS NULL
  CREATE TABLE dbo.SellyLeads(ChatId NVARCHAR(100) NOT NULL PRIMARY KEY, StoreId INT NOT NULL, Line INT NOT NULL DEFAULT 0,
    WelcomedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), ToldAt DATETIME2 NULL, Page NVARCHAR(300) NULL, PerDay INT NULL);", c)) cmd.ExecuteNonQuery();
        }

        // nobody of ours has written in this chat yet, and it never had the welcome
        public static bool New(SqlConnection c, int storeId, string chatKey)
        {
            using (var cmd = Db.Cmd(c, "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@k AND FromCustomer=0) OR EXISTS (SELECT 1 FROM dbo.SellyLeads WHERE ChatId=@k) THEN 1 ELSE 0 END",
                "@s", storeId, "@k", chatKey)) return Convert.ToInt32(cmd.ExecuteScalar()) == 0;
        }

        static string N(decimal v) { return Math.Round(v, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture); }
        static string Days(int n) { return n == 1 ? "يوم واحد" : n == 2 ? "يومين" : n >= 3 && n <= 10 ? n + " أيام" : n + " يوم"; }

        // the lowest plan by the month, as it costs now (an offer included); 0 = none
        static decimal From(SqlConnection c)
        {
            var l = Billing.Plans(c, false).Where(p => !p.OncePerStore && p.DurationDays == 30).Select(p => Billing.FinalPrice(p)).Where(v => v > 0).ToList();
            return l.Count == 0 ? 0 : l.Min();
        }

        static bool FromServicesAd(SqlConnection c, string chatKey)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Kind FROM dbo.AdVisits WHERE ChatKey=@k ORDER BY At DESC", "@k", chatKey))
            { var k = cmd.ExecuteScalar() as string; return k == "clinic" || k == "beauty" || k == "services"; }
        }

        // the new-year gifts of the home page's bar (start.html #nyBar) end with 10 Jan 2027, Cairo; after it the same gifts, by their own rules
        static readonly DateTime NewYearEnd = new DateTime(2027, 1, 10, 22, 0, 0, DateTimeKind.Utc);
        static string Months(int days) { int m = (int)Math.Round(days / 30.0); return m <= 1 ? "في الشهر" : m == 2 ? "لشهرين" : "لـ " + m + " شهور"; }

        // the user, 2026-12-27 («عايز يبعتله تفاصيل عن متجري وعن خدمات البوت وعن العروض وعن اهم مميزات عندنا»): what we do (Details.Services),
        // the offers as they are now, then the 3 questions. Every number is read live; dollars for a number outside Egypt, and no «متجري»
        // there (it sells inside Egypt only), so no rent and no app code (a coupon in pounds) either.
        public static string Text(SqlConnection c, string chatKey, bool foreign)
        {
            bool svc = FromServicesAd(c, chatKey);
            decimal rate = foreign ? Money.Rate(c) : 1;
            Func<decimal, string> P = v => foreign ? N(Money.Usd(v, rate)) + " دولار" : N(v) + " ج.م";
            var t = new StringBuilder(Details.Services(c, svc, foreign));

            // the gifts: «متجري» free the first month, the app's code, the free trial
            var gifts = new List<string>();
            if (!foreign)
            {
                bool shopOpen = false; try { shopOpen = Shops.On(c); } catch (Exception ex) { Log.Error(ex); }
                decimal rent = ShopRent.Price(c);
                if (shopOpen && rent > 0)
                {
                    string with = RentGift.AllPlans(c) ? "مع أي باقة" : Billing.Plans(c, false).Where(p => p.Id == RentGift.PlanId(c)).Select(p => "مع باقة «" + p.Name + "»").FirstOrDefault();
                    gifts.Add(with != null ? "«متجري» ببلاش أول شهر " + with + "، وبعده " + P(rent) + " في الشهر" : "«متجري» بـ " + P(rent) + " في الشهر");
                }
                if (AppGift.On(c) && AppGift.Amount(c) > 0)
                {
                    var no = Billing.Plans(c, false).Where(p => p.NoAppGift).Select(p => "«" + p.Name + "»").ToList();
                    gifts.Add("كود خصم " + P(AppGift.Amount(c)) + " على باقتك لما تدخل من أبلكيشن Sellybot على الموبايل" + (no.Count > 0 ? " (ماعدا " + string.Join(" و", no) + ")" : "") + ": https://sellybot.online/app");
                }
            }
            int trial = Billing.TrialDays(c, DateTime.UtcNow), wa = WaAccount.FreeDays(c);
            decimal msgs = Billing.FreeMessages(c);
            if (trial > 0)
            {
                var tr = new StringBuilder("تجربة ").Append(Days(trial)).Append(" ببلاش بكل المميزات");
                if (wa > 0 && wa < trial) tr.Append(" (منهم ").Append(Days(wa)).Append(" واتساب)");
                if (msgs > 0) tr.Append(" ولحد ").Append(N(msgs)).Append(" رسالة");
                if (Billing.TrialWaitDays(c) > 0) tr.Append("، والأيام بتبدأ تتعد من أول ما تربط");
                gifts.Add(tr.ToString());
            }
            if (gifts.Count > 0)
                t.Append(DateTime.UtcNow < NewYearEnd ? "🎁 *هدايا رأس السنة لحد 10 يناير:*\n" : "🎁 *هدايا ليك:*\n").Append(string.Join("\n", gifts.Select(g => "• " + g))).Append("\n\n");

            // the plans on an offer (a lower price now, or once per merchant); else the lowest by the month
            var offers = Billing.Plans(c, false).Where(p => Billing.FinalPrice(p) > 0 && (Billing.FinalPrice(p) < p.PriceEgp || p.OncePerStore)).ToList();
            if (offers.Count > 0)
            {
                t.Append("💎 *عروض الباقات:*\n");
                foreach (var p in offers)
                {
                    decimal fin = Billing.FinalPrice(p);
                    t.Append("• «").Append(p.Name).Append("» بـ ").Append(P(fin)).Append(' ').Append(Months(p.DurationDays));
                    if (fin < p.PriceEgp) t.Append(" بدل ").Append(foreign ? N(Money.Usd(p.PriceEgp, rate)) : N(p.PriceEgp));
                    if (p.OncePerStore) t.Append("، مرة واحدة لكل تاجر");
                    t.Append('\n');
                }
                t.Append("وكل الباقات وأسعارها: ").Append(Details.Prices).Append("\n\n");
            }
            else
            {
                decimal from = From(c);
                t.Append("💎 ").Append(from > 0 ? "الباقات من " + P(from) + " في الشهر: " : "الباقات والأسعار: ").Append(Details.Prices).Append("\n\n");
            }

            t.Append(Mark).Append("\n1. ابعتلي لينك صفحتك\n2. بيجيلك كام رسالة في اليوم؟\n3. مين بيرد عليهم دلوقتي؟");
            return t.ToString();
        }

        // the welcome chosen as this chat's reply (a failed send keeps the row: the chat is never welcomed twice, سيلّي answers next time)
        public static void Sent(SqlConnection c, int storeId, string chatKey, int line)
        {
            using (var cmd = Db.Cmd(c, "IF NOT EXISTS (SELECT 1 FROM dbo.SellyLeads WHERE ChatId=@k) INSERT INTO dbo.SellyLeads(ChatId, StoreId, Line) VALUES (@k, @s, @l)",
                "@k", chatKey, "@s", storeId, "@l", line)) cmd.ExecuteNonQuery();
        }

        // ---------- his answers ----------
        static readonly Regex LinkRx = new Regex(@"(?:https?://|www\.)\S+|(?:facebook\.com|fb\.com|fb\.me|m\.me|instagram\.com|instagr\.am|tiktok\.com)/\S*", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex NumRx = new Regex(@"\d+", RegexOptions.Compiled);
        static readonly Regex ManyRx = new Regex(@"كتير|كثير|مئات|بالمية|بالميه|بالمئات|الاف|آلاف|ألوف", RegexOptions.Compiled);
        static readonly Regex FewRx = new Regex(@"مش كتير|مش كثير|قليل|قليله|مفيش|ولا رسال", RegexOptions.Compiled);
        static string Digits(string s)
        {
            var b = new StringBuilder(s.Length);
            foreach (var ch in s) b.Append(ch >= '\u0660' && ch <= '\u0669' ? (char)('0' + ch - '\u0660') : ch >= '\u06F0' && ch <= '\u06F9' ? (char)('0' + ch - '\u06F0') : ch);
            return b.ToString();
        }

        public class Read { public string Page; public int PerDay; public bool Many; public string Who; }
        // what he answered, from his messages after the welcome (a link anywhere; the biggest number outside links and phone numbers)
        public static Read Answers(IEnumerable<string> texts)
        {
            var r = new Read();
            foreach (var raw in texts)
            {
                var s = Digits(raw ?? "");
                var m = LinkRx.Match(s);
                if (m.Success && r.Page == null) r.Page = m.Value.TrimEnd('.', '،', ',', ')');
                var rest = LinkRx.Replace(s, " ");
                foreach (Match x in NumRx.Matches(rest)) { if (x.Value.Length > 5) continue; int v; if (int.TryParse(x.Value, out v) && v > r.PerDay) r.PerDay = v; }
                if (ManyRx.IsMatch(rest) && !FewRx.IsMatch(rest)) r.Many = true;
                if (Regex.IsMatch(rest, @"انا|أنا|بنفسي|موظف|حد بيرد|محدش|مفيش حد|بيرد|برد|بنرد|ادمن|أدمن|اخويا|مراتي|جوزي|فريق|خدمه العملاء|خدمة العملاء")) r.Who = (r.Who == null ? "" : r.Who + " / ") + raw.Trim();
            }
            if (r.PerDay >= Many) r.Many = true;
            return r;
        }
        public static bool Hot(Read r) { return r.Page != null && r.Many; }

        // a chat welcomed lately, and the team not told yet: read his answers, tell them when it's somebody to talk to. Never holds the reply.
        public static void Check(int storeId, string chatKey, int line, string phone)
        {
            try
            {
                Read r; DateTime at;
                using (var c = Db.Open())
                {
                    object o; using (var cmd = Db.Cmd(c, "SELECT WelcomedAt FROM dbo.SellyLeads WHERE ChatId=@k AND ToldAt IS NULL AND WelcomedAt > DATEADD(DAY, -" + AnswerDays + ", SYSUTCDATETIME())", "@k", chatKey)) o = cmd.ExecuteScalar();
                    if (!(o is DateTime)) return;
                    at = (DateTime)o;
                    var texts = new List<string>();
                    using (var cmd = Db.Cmd(c, "SELECT Body FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@k AND FromCustomer=1 AND CreatedAt >= @a ORDER BY Id", "@s", storeId, "@k", chatKey, "@a", at))
                    using (var x = cmd.ExecuteReader()) while (x.Read()) texts.Add(x[0] as string ?? "");
                    r = Answers(texts);
                    if (!Hot(r)) return;
                    int n; using (var cmd = Db.Cmd(c, "UPDATE dbo.SellyLeads SET ToldAt=SYSUTCDATETIME(), Page=@p, PerDay=@d WHERE ChatId=@k AND ToldAt IS NULL",
                        "@p", r.Page.Length > 300 ? r.Page.Substring(0, 300) : r.Page, "@d", r.PerDay > 0 ? (object)r.PerDay : DBNull.Value, "@k", chatKey)) n = cmd.ExecuteNonQuery();
                    if (n == 0) return;   // another message's run told them
                }
                var t = new StringBuilder("🔥 *حد يستاهل تكلمه بنفسك* (جه على واتساب Sellybot)\n");
                t.Append("صفحته: ").Append(r.Page).Append('\n');
                t.Append("رسايله في اليوم: ").Append(r.PerDay >= Many ? r.PerDay.ToString(CultureInfo.InvariantCulture) : "كتير (كده كتب)").Append('\n');
                if (!string.IsNullOrEmpty(r.Who)) t.Append("مين بيرد: ").Append(r.Who.Length > 200 ? r.Who.Substring(0, 200) : r.Who).Append('\n');
                t.Append(phone != null ? "كلمه: https://wa.me/" + phone : "رقمه مخفي على الواتساب: رد عليه من «💬 محادثاتي»").Append('\n');
                t.Append("سيلّي مكمّل معاه لحد ما ترد.");
                string text = t.ToString(), idem = "sb-lead-" + chatKey;
                System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct => { try { await WaBridge.ToAdmin(text, idem); } catch (Exception ex) { Log.Error(ex); } });
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // for سيلّي, while the welcome is fresh: it was sent, so no second hello, no repeat of the 3 questions
        public static string Note(SqlConnection c, string chatKey)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.SellyLeads WHERE ChatId=@k AND WelcomedAt > DATEADD(DAY, -" + AnswerDays + ", SYSUTCDATETIME())", "@k", chatKey))
                if (Convert.ToInt32(cmd.ExecuteScalar()) == 0) return "";
            return "\n\nأول رسالة ليه في المحادثة دي كانت رسالة ترحيب ثابتة فيها خدماتنا (البوت، و«متجري»، وربط متجره، وصفحة الحجز للعيادات، وباقي المميزات)، والعروض الشغالة دلوقتي وأسعارها، والتجربة المجانية، " +
                "وسألته 3 أسئلة: لينك صفحته، بيجيله كام رسالة في اليوم، ومين بيرد عليهم دلوقتي. " +
                "ماترحّبش بيه تاني، وماتعيدش الأسئلة التلاتة، وماتعيدش قايمة الخدمات والعروض كلها: لو سأل عن حاجة منهم اشرحها هي بالتفصيل. رد على اللي كتبه، ولو جاوب عليهم قوله إزاي سيلّي هيفيده في شغله ده بالظبط، والخطوة الجاية (التسجيل والتجربة المجانية). " +
                "لو سأل سؤال تاني جاوبه الأول. لو فيه سؤال من التلاتة مجاوبش عليه وهو مهم للرد، اسأله عليه هو بس، مرة واحدة.";
        }
    }
}
