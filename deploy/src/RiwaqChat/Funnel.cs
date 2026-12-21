using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;

namespace RiwaqChat
{
    // «🎯 من الإعلان للاشتراك» (the user, 2026-12-03: «صفحه بتوضح الاحصائيات دي بشكل مفصل وعايز حاجه اوتوماتيك تظهرلي لو فيه
    // مشكلة في الـ CRO تظهرلي الاسباب», web + app). Every owner who signed up in the chosen days, step by step: where they came from,
    // «المجانية», data, a channel, the assistant answered, a plan asked, paid. Plus visits to start / pricing / go / the sign-up form and the
    // form's errors (dbo.FunnelHits, counted by the pages themselves: no cookie, no IP kept, one a day per visitor's browser, robots left out).
    // Alerts(): fixed rules over those numbers → what's wrong, why (the store's own numbers first, then the likely causes found in the
    // 2026-12-03 review, data/sellybot-website-problems.md), what to do, and the stores to message when it's about people.
    // superadmin.ashx?action=funnel&days=7|14|30[&brief=1] ; plans.ashx?action=hit (public). Web: admin-funnel.js; app: merchants/funnel_screen.dart
    public static class Funnel
    {
        // ---- the lines the alerts judge by (one place) ----
        const int MinBase = 5;                  // fewer people than this in a step = too few to judge
        const double VisitRed = 1.5, VisitAmber = 3;      // % of landing visits that become an account
        const double FormRed = 30, FormAmber = 50;        // % of sign-up form views that become an account
        const double TrialRed = 60, TrialAmber = 80;      // % of web sign-ups that pick «المجانية»
        const double DataRed = 30, DataAmber = 50;        // % with data in their first 24 hours
        const double LinkRed = 20, LinkAmber = 40;        // % with a channel linked after 48 hours
        const double PayRed = 10, PayAmber = 25;          // % of ended trials that asked for a plan or paid
        static readonly DateTime PlanFirst = new DateTime(2026, 12, 3);   // from this Cairo day a web sign-up picks «المجانية» itself (80282aa)

        // ---- what the funnel counts, in SQL over dbo.Stores s (one place: the trials' call list, TrialCalls.cs, uses the same) ----
        // test and demo accounts, left out
        internal const string NotTestSql = "s.OwnerEmail NOT LIKE '%@sellybot.online' AND s.OwnerEmail NOT LIKE '%.test' AND s.OwnerEmail NOT LIKE '%.local' AND s.OwnerEmail NOT LIKE '%@example.com'" +
            " AND s.Slug NOT IN ('test', 'sellybot') AND s.Slug NOT LIKE 'sellystore-demo%'";
        // a store system linked: Shopify, EasyOrders or WooCommerce (their products are the assistant's data)
        internal const string StoreLinkedSql = "(ISNULL(s.ShopifyDomain, '') <> '' OR ISNULL(s.ShopifyShop, '') <> '' OR s.EoKey IS NOT NULL OR s.WooKey IS NOT NULL)";
        // «data»: a file or text in «علّم مساعدك», a «متجري» product, or a store system
        internal const string DataSql = "(" + StoreLinkedSql + " OR EXISTS (SELECT 1 FROM dbo.KnowledgeItems k WHERE k.StoreId = s.Id) OR EXISTS (SELECT 1 FROM dbo.ShopProducts p WHERE p.StoreId = s.Id))";
        // «a channel»: a WhatsApp number, a Messenger page or an Instagram account (@fb / @ig = MetaApp.Fb / MetaApp.Ig), a Telegram bot
        internal const string ChannelSql = "(ISNULL(s.WaNumber, '') <> '' OR EXISTS (SELECT 1 FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Enabled = 1 AND m.Channel IN (@fb, @ig))" +
            " OR EXISTS (SELECT 1 FROM dbo.TgLinks g WHERE g.StoreId = s.Id AND g.Enabled = 1))";

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"IF OBJECT_ID('dbo.FunnelHits') IS NULL
  CREATE TABLE dbo.FunnelHits(Day DATE NOT NULL, Page NVARCHAR(16) NOT NULL, Src NVARCHAR(24) NOT NULL, N INT NOT NULL DEFAULT 0,
    CONSTRAINT PK_FunnelHits PRIMARY KEY (Day, Page, Src));
IF NOT EXISTS (SELECT 1 FROM dbo.AppSettings WHERE [Key] = 'FunnelSince')
  INSERT INTO dbo.AppSettings([Key], [Value]) VALUES ('FunnelSince', CONVERT(NVARCHAR(40), SYSUTCDATETIME(), 126));", c)) cmd.ExecuteNonQuery();
        }

        // ---- Cairo days ----
        static TimeZoneInfo zone;
        static TimeZoneInfo Zone()
        {
            if (zone != null) return zone;
            foreach (var id in new[] { "Egypt Standard Time", "Africa/Cairo" }) try { return zone = TimeZoneInfo.FindSystemTimeZoneById(id); } catch { }
            return zone = TimeZoneInfo.CreateCustomTimeZone("EG", TimeSpan.FromHours(2), "Egypt", "Egypt");
        }
        static DateTime Cairo(DateTime utc) { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone()); }
        static DateTime UtcOf(DateTime cairo) { return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(cairo, DateTimeKind.Unspecified), Zone()); }
        static string Day(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        static readonly string[] Months = { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };
        static string ArDay(DateTime d) { return d.Day.ToString(CultureInfo.InvariantCulture) + " " + Months[d.Month - 1]; }   // «3 ديسمبر» (the pages turn the digits Arabic)
        static string Iso(DateTime utc) { return DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture); }

        // ---- POST plans.ashx?action=hit {page: start|pricing|go|form|err, src: ad|other (err: the error's code)} ----
        // go = the ads' landing page (go.html, /go): a landing visit like start and pricing; its sign-up form counts as "form" and "err"
        static readonly string[] Pages = { "start", "pricing", "go", "services", "shops", "form", "err" };
        static readonly string[] Landings = { "start", "pricing", "go", "services", "shops" };
        // robots and link previews aren't visitors (the ads person, 2026-12-21: «استبعد زيارات روبوت فيسبوك (facebookexternalhit)»)
        static readonly Regex Robot = new Regex(@"bot\b|bot/|crawl|spider|slurp|facebookexternalhit|facebot|meta-external|headless|lighthouse|pagespeed|preview|python|curl|wget|java/|go-http|okhttp|axios|node-fetch|phantom|puppeteer|playwright", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        internal static bool IsRobot(string ua) { return string.IsNullOrWhiteSpace(ua) || Robot.IsMatch(ua); }
        public static void Hit(HttpContext ctx, SqlConnection c, HttpResponse res)
        {
            var req = ctx.Request;
            if (!Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
            var b = Web.Body(req, 400);
            string page = (Web.Str(b, "page", 16) ?? "").ToLowerInvariant(), src = (Web.Str(b, "src", 24) ?? "").ToLowerInvariant();
            if (Array.IndexOf(Pages, page) < 0 || !Regex.IsMatch(src, "^[a-z_]{2,24}$")) { Web.Error(res, 400, "bad_request"); return; }
            if (page != "err" && src != "ad") src = "other";
            if (IsRobot(req.UserAgent)) { res.StatusCode = 204; return; }
            if (Web.Allow("hit:" + Web.Ip(req), 30, TimeSpan.FromMinutes(10)))
                using (var cmd = Db.Cmd(c, @"MERGE dbo.FunnelHits WITH (HOLDLOCK) AS t USING (SELECT @d AS Day, @p AS Page, @s AS Src) AS x
  ON t.Day = x.Day AND t.Page = x.Page AND t.Src = x.Src
  WHEN MATCHED THEN UPDATE SET N = t.N + 1 WHEN NOT MATCHED THEN INSERT (Day, Page, Src, N) VALUES (x.Day, x.Page, x.Src, 1);",
                    "@d", Cairo(DateTime.UtcNow).Date, "@p", page, "@s", src)) cmd.ExecuteNonQuery();
            res.StatusCode = 204;
        }

        // ---- one store, as the funnel sees it ----
        class Row
        {
            public int Id; public string Name, Slug, Src, Phone;
            public DateTime Created; public DateTime? TrialAt, DataAt, TrialEnds;
            public bool HasPlan, StoreLinked, Wa, WaTried, Fb, Ig, Tg, Sfy, Eo, Woo, Answered, Asked, Paid; public decimal PaidEgp; public string ShopSt;
            // what this merchant linked, for the icons on «📅 اللي سجّلوا» (the user, 2026-12-08: «اعمل ايكونز للحجات اللي ربطها التاجر واتس ماسنجر او متجر»)
            public List<string> Links { get { var l = new List<string>(); if (Wa) l.Add("wa"); if (Fb) l.Add("fb"); if (Ig) l.Add("ig"); if (Tg) l.Add("tg");
                    if (Sfy) l.Add("shopify"); if (Eo) l.Add("eo"); if (Woo) l.Add("woo"); if (ShopSt == "live") l.Add("shop"); else if (ShopSt == "review") l.Add("shop-review"); return l; } }
            public bool Data { get { return DataAt.HasValue || StoreLinked; } }
            public bool Data24 { get { return StoreLinked || (DataAt.HasValue && DataAt.Value <= Created.AddHours(24)); } }
            public bool Linked { get { return Wa || Fb || Ig || Tg; } }
            public bool Web { get { return Src != "other"; } }
        }

        static List<Row> Load(SqlConnection c, DateTime sinceUtc)
        {
            var list = new List<Row>();
            string trialDays = Billing.TrialDaysSql(c, "s.CreatedAt");
            using (var cmd = Db.Cmd(c, @"SELECT s.Id, s.Name, s.Slug, s.OwnerPhone, s.CreatedAt, s.TrialAt, s.PlanId, s.AdIp, CASE WHEN s.AdFbc IS NULL THEN 0 ELSE 1 END AS Fbc,
  CASE WHEN ISNULL(s.WaNumber, '') <> '' THEN 1 ELSE 0 END AS Wa, CASE WHEN s.WaInstance IS NOT NULL THEN 1 ELSE 0 END AS WaTried,
  CASE WHEN " + StoreLinkedSql + @" THEN 1 ELSE 0 END AS StoreLinked,
  CASE WHEN ISNULL(s.ShopifyDomain, '') <> '' OR ISNULL(s.ShopifyShop, '') <> '' THEN 1 ELSE 0 END AS Sfy,
  CASE WHEN s.EoKey IS NOT NULL THEN 1 ELSE 0 END AS Eo, CASE WHEN s.WooKey IS NOT NULL THEN 1 ELSE 0 END AS Woo,
  (SELECT TOP 1 sh.Status FROM dbo.Shops sh WHERE sh.StoreId = s.Id) AS ShopSt,
  (SELECT MIN(x.At) FROM (SELECT MIN(k.CreatedAt) AS At FROM dbo.KnowledgeItems k WHERE k.StoreId = s.Id
                          UNION ALL SELECT MIN(p.CreatedAt) FROM dbo.ShopProducts p WHERE p.StoreId = s.Id) x) AS DataAt,
  (SELECT COUNT(*) FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Enabled = 1 AND m.Channel = @fb) AS Fb,
  (SELECT COUNT(*) FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Enabled = 1 AND m.Channel = @ig) AS Ig,
  (SELECT COUNT(*) FROM dbo.TgLinks t WHERE t.StoreId = s.Id AND t.Enabled = 1) AS Tg,
  (SELECT ISNULL(SUM(u.Messages), 0) FROM dbo.UsageMonthly u WHERE u.StoreId = s.Id) AS Msgs,
  (SELECT COUNT(*) FROM dbo.PlanRequests r WHERE r.StoreId = s.Id AND r.Kind = 'plan') AS Asked,
  (SELECT COUNT(*) FROM dbo.Subscriptions x WHERE x.StoreId = s.Id AND x.Kind = 'plan' AND x.PaidEgp > 0) AS PaidN,
  (SELECT ISNULL(SUM(x.PaidEgp), 0) FROM dbo.Subscriptions x WHERE x.StoreId = s.Id AND x.Kind = 'plan' AND x.PaidEgp > 0) AS PaidEgp,
  CASE WHEN s.TrialAt IS NULL THEN NULL ELSE ISNULL(s.TrialEndsAt, DATEADD(DAY, " + trialDays + @", s.TrialAt)) END AS TrialEnds
FROM dbo.Stores s
WHERE s.IsAdmin = 0 AND s.ParentId IS NULL AND s.CreatedAt >= @a
  AND " + NotTestSql, "@a", sinceUtc, "@fb", MetaApp.Fb, "@ig", MetaApp.Ig))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var w = new Row
                    {
                        Id = (int)r["Id"], Name = r["Name"] as string ?? "", Slug = r["Slug"] as string ?? "", Phone = r["OwnerPhone"] as string ?? "",
                        Created = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc),
                        TrialAt = r["TrialAt"] is DateTime ? (DateTime?)DateTime.SpecifyKind((DateTime)r["TrialAt"], DateTimeKind.Utc) : null,
                        DataAt = r["DataAt"] is DateTime ? (DateTime?)DateTime.SpecifyKind((DateTime)r["DataAt"], DateTimeKind.Utc) : null,
                        TrialEnds = r["TrialEnds"] is DateTime ? (DateTime?)DateTime.SpecifyKind((DateTime)r["TrialEnds"], DateTimeKind.Utc) : null,
                        HasPlan = !(r["PlanId"] is DBNull),
                        Src = r["AdIp"] is DBNull ? "other" : Convert.ToInt32(r["Fbc"]) == 1 ? "fb" : "web",
                        Wa = Convert.ToInt32(r["Wa"]) == 1, WaTried = Convert.ToInt32(r["WaTried"]) == 1, StoreLinked = Convert.ToInt32(r["StoreLinked"]) == 1,
                        Fb = Convert.ToInt32(r["Fb"]) > 0, Ig = Convert.ToInt32(r["Ig"]) > 0, Tg = Convert.ToInt32(r["Tg"]) > 0,
                        Sfy = Convert.ToInt32(r["Sfy"]) == 1, Eo = Convert.ToInt32(r["Eo"]) == 1, Woo = Convert.ToInt32(r["Woo"]) == 1, ShopSt = r["ShopSt"] as string ?? "",
                        Answered = Convert.ToInt32(r["Msgs"]) > 0, Asked = Convert.ToInt32(r["Asked"]) > 0,
                        Paid = Convert.ToInt32(r["PaidN"]) > 0, PaidEgp = Convert.ToDecimal(r["PaidEgp"]),
                    };
                    list.Add(w);
                }
            return list;
        }

        // visits per Cairo day and page: {day → {page → {src → n}}}
        static Dictionary<DateTime, Dictionary<string, Dictionary<string, int>>> Hits(SqlConnection c, DateTime fromDay, DateTime toDay)
        {
            var d = new Dictionary<DateTime, Dictionary<string, Dictionary<string, int>>>();
            using (var cmd = Db.Cmd(c, "SELECT Day, Page, Src, N FROM dbo.FunnelHits WHERE Day >= @a AND Day <= @b", "@a", fromDay, "@b", toDay))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var day = (DateTime)r["Day"]; string page = (string)r["Page"], src = (string)r["Src"];
                    if (!d.ContainsKey(day)) d[day] = new Dictionary<string, Dictionary<string, int>>();
                    if (!d[day].ContainsKey(page)) d[day][page] = new Dictionary<string, int>();
                    d[day][page][src] = (d[day][page].ContainsKey(src) ? d[day][page][src] : 0) + (int)r["N"];
                }
            return d;
        }
        static int Sum(Dictionary<DateTime, Dictionary<string, Dictionary<string, int>>> h, DateTime a, DateTime b, string page, string src)
        {
            int n = 0;
            foreach (var kv in h) if (kv.Key >= a && kv.Key <= b && kv.Value.ContainsKey(page))
                    foreach (var s in kv.Value[page]) if (src == null || s.Key == src) n += s.Value;
            return n;
        }

        // the landing visits (start + pricing + go) of those days
        static int Visits(Dictionary<DateTime, Dictionary<string, Dictionary<string, int>>> h, DateTime a, DateTime b, string src)
        {
            int n = 0; foreach (var p in Landings) n += Sum(h, a, b, p, src); return n;
        }

        static double Pct(int part, int whole) { return whole <= 0 ? 0 : Math.Round(100.0 * part / whole, 1); }
        static string P(double v) { return v.ToString("0.#", CultureInfo.InvariantCulture) + "%"; }

        static Dictionary<string, object> Totals(List<Row> rows)
        {
            return new Dictionary<string, object> {
                { "signups", rows.Count }, { "fb", rows.Count(x => x.Src == "fb") }, { "web", rows.Count(x => x.Src == "web") }, { "other", rows.Count(x => x.Src == "other") },
                { "trial", rows.Count(x => x.TrialAt.HasValue) }, { "data", rows.Count(x => x.Data) }, { "linked", rows.Count(x => x.Linked) },
                { "wa", rows.Count(x => x.Wa) }, { "fbLinked", rows.Count(x => x.Fb) }, { "ig", rows.Count(x => x.Ig) }, { "tg", rows.Count(x => x.Tg) },
                { "answered", rows.Count(x => x.Answered) }, { "asked", rows.Count(x => x.Asked) }, { "paid", rows.Count(x => x.Paid) },
                { "paidEgp", Math.Round(rows.Sum(x => x.PaidEgp)) },
            };
        }

        public static Dictionary<string, object> Json(SqlConnection c, int days, bool brief)
        {
            if (days < 1) days = 14; if (days > 90) days = 90;
            var nowUtc = DateTime.UtcNow; var today = Cairo(nowUtc).Date;
            DateTime fromDay = today.AddDays(1 - days), prevDay = fromDay.AddDays(-days);
            DateTime fromUtc = UtcOf(fromDay), prevUtc = UtcOf(prevDay);
            var all = Load(c, new[] { prevUtc, nowUtc.AddDays(-32) }.Min());
            var cur = all.Where(x => x.Created >= fromUtc).ToList();
            var prev = all.Where(x => x.Created >= prevUtc && x.Created < fromUtc).ToList();
            var hits = Hits(c, prevDay, today);
            DateTime funnelSince; bool tracking = DateTime.TryParse(Billing.Get(c, "FunnelSince") ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out funnelSince);
            DateTime? srcSince = null;
            using (var cmd = Db.Cmd(c, "SELECT MIN(CreatedAt) FROM dbo.Stores WHERE AdIp IS NOT NULL AND IsAdmin = 0"))
            { var v = cmd.ExecuteScalar(); if (v is DateTime) srcSince = DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc); }

            int visits = Visits(hits, fromDay, today, null);
            int adVisits = Visits(hits, fromDay, today, "ad");
            int form = Sum(hits, fromDay, today, "form", null);
            int prevVisits = Visits(hits, prevDay, fromDay.AddDays(-1), null);
            var errs = new Dictionary<string, int>();
            foreach (var kv in hits) if (kv.Key >= fromDay && kv.Value.ContainsKey("err")) foreach (var s in kv.Value["err"]) errs[s.Key] = (errs.ContainsKey(s.Key) ? errs[s.Key] : 0) + s.Value;

            // trials ending in the next 3 days (on the trial, no plan asked) and trials that ended in the chosen days
            var soon = all.Where(x => !x.HasPlan && x.TrialEnds.HasValue && x.TrialEnds > nowUtc && x.TrialEnds <= nowUtc.AddDays(3) && !x.Asked).OrderBy(x => x.TrialEnds).ToList();
            var ended = all.Where(x => x.TrialEnds.HasValue && x.TrialEnds >= fromUtc && x.TrialEnds <= nowUtc).ToList();

            // what's waiting on the admin
            int planWait = 0, metaWait = 0; double planOldest = 0, metaOldest = 0;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*), MIN(CreatedAt) FROM dbo.PlanRequests WHERE Status = 'pending' AND CreatedAt < @t", "@t", nowUtc.AddHours(-12)))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { planWait = r.GetInt32(0); if (!r.IsDBNull(1)) planOldest = (nowUtc - r.GetDateTime(1)).TotalHours; }
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*), MIN(CreatedAt) FROM dbo.MetaRequests WHERE Status = 'pending' AND CreatedAt < @t", "@t", nowUtc.AddHours(-12)))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { metaWait = r.GetInt32(0); if (!r.IsDBNull(1)) metaOldest = (nowUtc - r.GetDateTime(1)).TotalHours; }

            var alerts = Alerts(cur, prev, visits, prevVisits, form, errs, soon, ended, planWait, planOldest, metaWait, metaOldest, nowUtc, fromDay, tracking ? (DateTime?)funnelSince : null);
            string status = alerts.Any(a => (string)a["level"] == "red") ? "red" : alerts.Any(a => (string)a["level"] == "amber") ? "amber" : "green";
            var d = new Dictionary<string, object> {
                { "days", days }, { "from", Day(fromDay) }, { "to", Day(today) }, { "status", status },
                { "problems", alerts.Count(a => (string)a["level"] == "red" || (string)a["level"] == "amber") }, { "alerts", alerts },
                { "totals", Totals(cur) }, { "prev", Totals(prev) },
                { "visits", new Dictionary<string, object> { { "total", visits }, { "ad", adVisits }, { "form", form }, { "prev", prevVisits },
                    { "start", Sum(hits, fromDay, today, "start", null) }, { "pricing", Sum(hits, fromDay, today, "pricing", null) },
                    { "go", Sum(hits, fromDay, today, "go", null) }, { "goAd", Sum(hits, fromDay, today, "go", "ad") } } },
            };
            if (brief) return d;

            d["since"] = new Dictionary<string, object> { { "visits", tracking ? (object)Iso(funnelSince) : null }, { "source", srcSince.HasValue ? (object)Iso(srcSince.Value) : null } };
            d["errors"] = errs.OrderByDescending(kv => kv.Value).Select(kv => new Dictionary<string, object> { { "code", kv.Key }, { "n", kv.Value }, { "text", ErrText(kv.Key) } }).ToList();
            // the steps, each over the one before it
            var t = cur; int web = t.Count(x => x.Web);
            d["steps"] = new List<object> {
                Step("visits", "👀 زيارات الصفحة الرئيسية والأسعار وصفحة الإعلان", visits, null),
                Step("form", "📝 فتحوا فورم التسجيل", form, visits),
                Step("signups", "🙋 عملوا حساب (من الموقع)", web, form > 0 ? form : visits),
                Step("trial", "🎁 بدأوا «المجانية»", t.Count(x => x.TrialAt.HasValue), t.Count),
                Step("data", "📚 ضافوا داتا", t.Count(x => x.Data), t.Count(x => x.TrialAt.HasValue)),
                Step("linked", "🔗 ربطوا قناة (واتساب/ماسنجر/إنستجرام/تيليجرام)", t.Count(x => x.Linked), t.Count(x => x.TrialAt.HasValue)),
                Step("answered", "💬 المساعد رد (ولو تجربة)", t.Count(x => x.Answered), t.Count(x => x.TrialAt.HasValue)),
                Step("asked", "📥 طلبوا باقة", t.Count(x => x.Asked), t.Count(x => x.TrialAt.HasValue)),
                Step("paid", "💎 دفعوا", t.Count(x => x.Paid), t.Count(x => x.Asked)),
            };
            d["sources"] = new[] { "fb", "web", "other" }.Select(k =>
            {
                var g = cur.Where(x => x.Src == k).ToList();
                return new Dictionary<string, object> { { "key", k }, { "signups", g.Count }, { "trial", g.Count(x => x.TrialAt.HasValue) }, { "data", g.Count(x => x.Data) },
                    { "linked", g.Count(x => x.Linked) }, { "answered", g.Count(x => x.Answered) }, { "asked", g.Count(x => x.Asked) }, { "paid", g.Count(x => x.Paid) } };
            }).ToList();
            var daily = new List<object>();
            for (var day = fromDay; day <= today; day = day.AddDays(1))
            {
                DateTime a = UtcOf(day), b = UtcOf(day.AddDays(1));
                var g = cur.Where(x => x.Created >= a && x.Created < b).ToList();
                daily.Add(new Dictionary<string, object> { { "day", Day(day) },
                    { "visits", Visits(hits, day, day, null) }, { "go", Sum(hits, day, day, "go", null) }, { "form", Sum(hits, day, day, "form", null) },
                    { "signups", g.Count }, { "fb", g.Count(x => x.Src == "fb") }, { "web", g.Count(x => x.Src == "web") }, { "other", g.Count(x => x.Src == "other") },
                    { "trial", g.Count(x => x.TrialAt.HasValue) }, { "data", g.Count(x => x.Data) }, { "linked", g.Count(x => x.Linked) },
                    { "asked", g.Count(x => x.Asked) }, { "paid", g.Count(x => x.Paid) } });
            }
            d["daily"] = daily;
            var trialGaps = cur.Where(x => x.Web && x.TrialAt.HasValue).Select(x => (x.TrialAt.Value - x.Created).TotalMinutes).ToList();
            d["timing"] = new Dictionary<string, object> {
                { "trial5m", trialGaps.Count(m => m <= 5) }, { "trialLater", trialGaps.Count(m => m > 5) },
                { "data24", cur.Count(x => x.Data24) }, { "dataLater", cur.Count(x => x.Data && !x.Data24) },
            };
            d["ending"] = soon.Select(x => new Dictionary<string, object> { { "id", x.Id }, { "name", x.Name }, { "slug", x.Slug }, { "ends", Iso(x.TrialEnds.Value) },
                { "data", x.Data }, { "linked", x.Linked }, { "answered", x.Answered } }).ToList();
            d["ended"] = new Dictionary<string, object> { { "n", ended.Count }, { "asked", ended.Count(x => x.Asked || x.Paid) }, { "paid", ended.Count(x => x.Paid) }, { "noData", ended.Count(x => !x.Data) } };
            d["waits"] = new Dictionary<string, object> { { "plan", planWait }, { "planHours", Math.Round(planOldest) }, { "meta", metaWait }, { "metaHours", Math.Round(metaOldest) } };
            return d;
        }

        // «📅 اللي سجّلوا يوم بيوم» on the admin's home (the user, 2026-12-05: «في الصفحه الرئيسيه عند الادمن عايزك تعمل ارقام اللي سجلو يوميا»):
        // the same people this page counts (no tests, no second stores), per Cairo day, with who they are and how far they got.
        public static Dictionary<string, object> Signups(SqlConnection c, int days)
        {
            if (days < 7) days = 7; if (days > 31) days = 31;
            var nowUtc = DateTime.UtcNow; var today = Cairo(nowUtc).Date; var fromDay = today.AddDays(1 - days);
            var rows = Load(c, UtcOf(fromDay)).OrderByDescending(x => x.Created).ToList();
            var list = new List<object>();
            for (var day = fromDay; day <= today; day = day.AddDays(1))
            {
                DateTime a = UtcOf(day), b = UtcOf(day.AddDays(1));
                var g = rows.Where(x => x.Created >= a && x.Created < b).ToList();
                list.Add(new Dictionary<string, object> {
                    { "day", Day(day) }, { "label", ArDay(day) }, { "n", g.Count },
                    { "fb", g.Count(x => x.Src == "fb") }, { "web", g.Count(x => x.Src == "web") }, { "other", g.Count(x => x.Src == "other") },
                    { "trial", g.Count(x => x.TrialAt.HasValue) }, { "paid", g.Count(x => x.Paid) },
                    { "people", g.Select(x => new Dictionary<string, object> {
                        { "id", x.Id }, { "name", x.Name }, { "slug", x.Slug }, { "phone", x.Phone }, { "at", Iso(x.Created) }, { "src", x.Src },
                        { "trial", x.TrialAt.HasValue }, { "data", x.Data }, { "linked", x.Linked }, { "links", x.Links }, { "asked", x.Asked }, { "paid", x.Paid } }).ToList() } });
            }
            DateTime todayUtc = UtcOf(today), yestUtc = UtcOf(today.AddDays(-1)), weekUtc = UtcOf(today.AddDays(-6));
            return new Dictionary<string, object> {
                { "days", list }, { "today", rows.Count(x => x.Created >= todayUtc) }, { "yesterday", rows.Count(x => x.Created >= yestUtc && x.Created < todayUtc) },
                { "week", rows.Count(x => x.Created >= weekUtc) }, { "total", rows.Count },
            };
        }

        static Dictionary<string, object> Step(string key, string label, int n, int? of)
        {
            return new Dictionary<string, object> { { "key", key }, { "label", label }, { "n", n }, { "of", of.HasValue ? (object)of.Value : null }, { "pct", of.HasValue && of.Value > 0 ? (object)Pct(n, of.Value) : null } };
        }

        // the sign-up form's error codes (dashboard.html sends them), in words
        static string ErrText(string code)
        {
            switch (code)
            {
                case "email_taken": return "الإيميل عنده حساب بالفعل";
                case "rate_limited": return "محاولات كتير من نفس الشبكة";
                case "bad_email": return "الإيميل مش مظبوط";
                case "bad_phone": return "رقم الموبايل مش مظبوط";
                case "weak_password": case "bad_password": return "الباسورد قصير أو ضعيف";
                case "bad_name": return "اسم المتجر مش مظبوط";
                case "slug_taken": case "bad_slug": case "reserved_slug": return "معرّف المتجر محجوز أو مش مظبوط";
                case "server": return "مشكلة عندنا في السيرفر";
                case "network": return "النت فصل وهو بيسجّل";
                default: return code;
            }
        }

        // idea: the ready message «ابعتلهم رسالة واتساب» puts in the box (admin-growth.js MP_IDEAS / msg_ideas.dart ideaText), "" = none
        static Dictionary<string, object> Alert(string key, string level, string title, string value, string target, List<string> why, List<string> fix, string go, IEnumerable<int> ids, string idea = "")
        {
            return new Dictionary<string, object> { { "key", key }, { "level", level }, { "title", title }, { "value", value ?? "" }, { "target", target ?? "" },
                { "why", why }, { "fix", fix }, { "go", go ?? "" }, { "ids", ids == null ? new List<int>() : ids.Take(200).ToList() }, { "idea", idea ?? "" } };
        }
        static string Lv(double pct, double red, double amber) { return pct < red ? "red" : pct < amber ? "amber" : "green"; }
        static string N(int n) { return n.ToString(CultureInfo.InvariantCulture); }

        static List<Dictionary<string, object>> Alerts(List<Row> cur, List<Row> prev, int visits, int prevVisits, int form, Dictionary<string, int> errs,
            List<Row> soon, List<Row> ended, int planWait, double planOldest, int metaWait, double metaOldest, DateTime nowUtc, DateTime fromDay, DateTime? funnelSince)
        {
            var L = new List<Dictionary<string, object>>();
            int webNow = cur.Count(x => x.Web);

            // 1. someone paid and waits for the admin
            if (planWait > 0)
                L.Add(Alert("planWait", "red", "💸 " + N(planWait) + " طلب اشتراك مستني موافقتك من أكتر من 12 ساعة", "أقدم طلب من " + N((int)planOldest) + " ساعة", "الطبيعي: نفس اليوم",
                    new List<string> { "التاجر حوّل الفلوس، وحسابه لسه مقفول أو المساعد لسه واقف.", "كل ساعة استنا بتقلّل ثقته، وممكن يطلب فلوسه." },
                    new List<string> { "راجع التحويلات ووافق، أو ارفض وقول السبب.", "لو التحويل مش واضح، كلّمه على الواتساب." }, "reqs", null));

            // 2. trials about to end with nothing tried
            var cold = soon.Where(x => !x.Data || !x.Linked).ToList();
            if (cold.Count > 0)
                L.Add(Alert("ending", cold.Count >= 3 ? "red" : "amber", "⏳ " + N(cold.Count) + " تجربة بتخلص خلال 3 أيام وأصحابها ماجربوش المساعد بجد",
                    N(cold.Count(x => !x.Data)) + " من غير داتا · " + N(cold.Count(x => !x.Linked)) + " من غير قناة", "",
                    new List<string> { "لما التجربة تخلص الحساب بيتقفل، واللي ماشافش المساعد بيرد على زبون حقيقي مش هيدفع.",
                        N(cold.Count(x => !x.Data)) + " منهم مفيش عندهم داتا خالص، فالمساعد مش هيعرف يرد بحاجة.",
                        N(cold.Count(x => !x.Linked)) + " منهم مش رابطين واتساب ولا ماسنجر، فمحدش من زباينهم وصله." },
                    new List<string> { "ابعتلهم رسالة واتساب: اللي من غير داتا يبعت ملف أسعاره (Excel أو PDF أو Word) على واتساب Sellybot من رقمه ويتضاف لمساعده في ساعتها، واللي من غير قناة يربط الواتساب أو الماسنجر.", "اللي رد عليك، ساعده بنفسه على مكالمة قصيرة." },
                    "message", cold.Select(x => x.Id)));

            // 3. landing visits → accounts
            if (visits >= 40)
            {
                double pct = Pct(webNow, visits); string lv = Lv(pct, VisitRed, VisitAmber);
                if (lv != "green")
                {
                    var why = new List<string>();
                    if (form > 0 && Pct(form, visits) < 15) why.Add(P(Pct(form, visits)) + " بس من الزوار فتحوا فورم التسجيل: الصفحة مش مقنعاهم يدوسوا «ابدأ».");
                    else if (form > 0) why.Add(P(Pct(form, visits)) + " من الزوار فتحوا الفورم، والمشكلة بعدها: شوف تنبيه الفورم.");
                    why.Add("أول سطر في الصفحة بيتكلم عن «موقعك و Shopify»، وأغلب اللي جايين من الإعلان بيبيعوا على ماسنجر وإنستجرام (تخمين من المراجعة).");
                    why.Add("على النت البطيء شاشة اللوجو بتغطي الصفحة ثانية زيادة وهي جاهزة.");
                    why.Add("فقاعة الشات بتغطي «7 أيام ببلاش» وزرار الواتساب، ومفيش آراء تجار في الصفحة.");
                    L.Add(Alert("visits", lv, "👀 " + P(pct) + " بس من زوار الصفحة عملوا حساب", N(webNow) + " حساب من " + N(visits) + " زيارة", "الطبيعي " + P(VisitAmber) + " أو أكتر",
                        why, new List<string> { "افتح sellybot.online من موبايل زي الزبون: أول شاشة بتقول إيه؟", "خلّي أول سطر يقول واتساب وماسنجر وإنستجرام، وشيل شاشة اللوجو من الصفحة الرئيسية.", "قارن كلام الإعلان بكلام أول شاشة: لازم يبقوا نفس الوعد." },
                        "", null));
                }
            }

            // 4. the sign-up form
            if (form >= 20)
            {
                double pct = Pct(webNow, form); string lv = Lv(pct, FormRed, FormAmber);
                if (lv != "green")
                {
                    var why = errs.OrderByDescending(kv => kv.Value).Take(3).Select(kv => N(kv.Value) + " مرة: " + ErrText(kv.Key) + ".").ToList();
                    why.Add("الفورم مابيقولش إن الحساب ببلاش، ولا إن الخطوة الجاية اختيار باقة.");
                    why.Add("على الموبايلات اللي لغتها إنجليزي التحقق بيظهر بالإنجليزي («Please fill in this field»).");
                    L.Add(Alert("form", lv, "📝 " + P(pct) + " بس من اللي فتحوا الفورم كمّلوا التسجيل", N(webNow) + " حساب من " + N(form) + " مرة اتفتح فيها الفورم", "الطبيعي " + P(FormAmber) + " أو أكتر",
                        why, new List<string> { "عنوان الفورم: «اعمل حساب لمتجرك ببلاش في أقل من دقيقة».", "لو أكتر خطأ «الإيميل عنده حساب»: حط زرار «ادخل بالإيميل ده» جنب الرسالة." }, "", null));
                }
            }

            // 5. web sign-ups that never picked «المجانية» (since 3 Dec the owner picks it)
            var pf = cur.Where(x => x.Web && Cairo(x.Created).Date >= PlanFirst && x.Created < nowUtc.AddHours(-1)).ToList();
            if (pf.Count >= MinBase)
            {
                double pct = Pct(pf.Count(x => x.TrialAt.HasValue || x.HasPlan), pf.Count); string lv = Lv(pct, TrialRed, TrialAmber);
                if (lv != "green")
                    L.Add(Alert("trial", lv, "🎁 " + P(pct) + " بس من اللي سجّلوا من الموقع بدأوا «المجانية»", N(pf.Count(x => !x.TrialAt.HasValue && !x.HasPlan)) + " حساب ماختارش حاجة", "الطبيعي " + P(TrialAmber) + " أو أكتر",
                        new List<string> { "من 3 ديسمبر التاجر بيشوف صفحة الباقات بالأسعار قبل ما التجربة تبدأ، ولازم يختار «المجانية» بنفسه.",
                            "الباقات المدفوعة في «باقتي» بزراير بنفس قوة زرار التجربة، والصفحة شكلها صفحة دفع.", "لينك «باقتي» في رسالة الترحيب ممكن يفتح صفحة دخول لو فتحه من متصفح تاني." },
                        new List<string> { "خلّي «ابدأ 7 أيام ببلاش» هو الزرار الأوضح في «باقتي»، والباقات المدفوعة أهدى.", "ابعت للي ماختاروش رسالة فيها لينك يفتح «باقتي» على طول." },
                        "message", pf.Where(x => !x.TrialAt.HasValue && !x.HasPlan).Select(x => x.Id)));
            }

            // 6. data in the first day (the assistant knows nothing without it)
            var d24 = cur.Where(x => x.TrialAt.HasValue && x.Created < nowUtc.AddHours(-24)).ToList();
            if (d24.Count >= MinBase)
            {
                double pct = Pct(d24.Count(x => x.Data24), d24.Count); string lv = Lv(pct, DataRed, DataAmber);
                if (lv != "green")
                {
                    var none = d24.Where(x => !x.Data).ToList();
                    L.Add(Alert("data", lv, "📚 " + P(pct) + " بس ضافوا داتا في أول 24 ساعة", N(none.Count) + " من " + N(d24.Count) + " لسه مفيش عندهم داتا خالص", "الطبيعي " + P(DataAmber) + " أو أكتر",
                        new List<string> { "من غير داتا المساعد مايعرفش أسعار ولا منتجات، فمش هيرد بحاجة مفيدة ومحدش هيدفع.",
                            "أغلب التجار على الموبايل، والملف بيبقى عندهم على الواتساب مش على الموبايل نفسه، فرفعه من اللوحة بيوقّفهم.",
                            "كتير منهم مايعرفش إنه يقدر يبعت الملف على واتساب Sellybot ويتضاف لوحده." },
                        new List<string> { "التجار الجداد مش محتاجين منك حاجة: رسالة «👋 مساعدك لسه مايعرفش متجرك» بتوصلهم لوحدها من رقم Sellybot بعد 3 ساعات من بداية التجربة لو لسه ماضافوش داتا (من 10 الصبح لـ 9 بالليل، مرة واحدة).",
                            "النسبة دي بتحسب أول 24 ساعة بس، فالتنبيه بيختفي لما التجار الجداد يضيفوا داتا في يومهم الأول. اللي عدّى عليهم اليوم الأول مش هيغيّروها حتى لو ضافوا دلوقتي.",
                            "اللي فاتهم: ابعتلهم رسالة «📎 ابعتلنا ملفاتك» (الزرار تحت بيحطها جاهزة) عشان مساعدهم يبدأ يرد: يبعت ملفاته على نفس الشات من رقمه وتتضاف في ساعتها ويوصله رد بالنتيجة.",
                            "اللي بعت صورة بدل الملف أو ماعرفش، كلّمه مكالمة قصيرة وساعده يضيف أول ملف." },
                        "message", none.Select(x => x.Id), "files"));
                }
            }

            // 7. a channel after two days
            var l48 = cur.Where(x => x.TrialAt.HasValue && x.Created < nowUtc.AddHours(-48)).ToList();
            if (l48.Count >= MinBase)
            {
                double pct = Pct(l48.Count(x => x.Linked), l48.Count); string lv = Lv(pct, LinkRed, LinkAmber);
                if (lv != "green")
                {
                    var why = new List<string>();
                    int tried = l48.Count(x => x.WaTried && !x.Wa);
                    if (tried > 0) why.Add(N(tried) + " حاولوا يربطوا الواتساب ومارتبطش.");
                    if (metaWait > 0) why.Add(N(metaWait) + " طلب ربط ماسنجر مستنيك من أكتر من 12 ساعة.");
                    why.Add("الواتساب بيطلب يمسح QR ظاهر على نفس الموبايل، والربط بكود موجود في الأبلكيشن بس مش في الموقع.");
                    why.Add("ماسنجر حوالي 25 خطوة في فيسبوك وإنستجرام وبعدها انتظار، و Shopify بيبدأ بخطوات المبرمجين.");
                    var none = l48.Where(x => !x.Linked).ToList();
                    L.Add(Alert("linked", lv, "🔗 " + P(pct) + " بس ربطوا واتساب أو ماسنجر بعد يومين", N(none.Count) + " من " + N(l48.Count) + " مش رابطين أي قناة", "الطبيعي " + P(LinkAmber) + " أو أكتر",
                        why, new List<string> { "ابعتلهم: «ابعتلنا وقت يناسبك ونربط الواتساب معاك على مكالمة في دقيقتين».", "ضيف الربط بكود على الموقع (السيرفر جاهز)." },
                        "message", none.Select(x => x.Id)));
                }
            }

            // 8. the paywall: trials that ended in these days
            if (ended.Count >= MinBase)
            {
                double pct = Pct(ended.Count(x => x.Asked || x.Paid), ended.Count); string lv = Lv(pct, PayRed, PayAmber);
                if (lv != "green")
                {
                    var lost = ended.Where(x => !x.Asked && !x.Paid).ToList();
                    L.Add(Alert("paywall", lv, "🔒 " + P(pct) + " بس من التجارب اللي خلصت طلبوا باقة", N(ended.Count) + " تجربة خلصت في الفترة دي", "الطبيعي " + P(PayAmber) + " أو أكتر",
                        new List<string> { N(ended.Count(x => !x.Data)) + " منهم ماضافوش داتا خالص، يعني ماشافوش المساعد بيشتغل.",
                            "زرار «اختار باقتك» في شاشة القفل بيفتح ملخص التجربة اللي خلصت، مش الباقات.",
                            "مفيش رسالة واتساب قبل التجربة ما تخلص ولا يوم القفل، والتنبيه في الجرس بس.",
                            "شاشة القفل مافيهاش السعر ولا عرض 10 ديسمبر." },
                        new List<string> { "ابعت للي اتقفلوا رسالة فيها عرض 10 ديسمبر ولينك «باقتي».", "صلّح بنود «باقتي والقفل والدفع» في ملف المشاكل." },
                        "message", lost.Select(x => x.Id)));
                }
            }

            // 9. fewer sign-ups than the days before
            if (prev.Count >= 8 && cur.Count < 0.6 * prev.Count)
            {
                var why = new List<string>();
                if (prevVisits > 0 && visits > 0)
                    why.Add(visits < 0.6 * prevVisits ? "الزيارات كمان قلّت (" + N(visits) + " بدل " + N(prevVisits) + "): غالبًا الإعلانات قلّت أو وقفت، مش الصفحة."
                        : "الزيارات زي ما هي (" + N(visits) + " بدل " + N(prevVisits) + ") والتسجيلات قلّت: حاجة في الصفحة أو الفورم.");
                why.Add("لو غيّرت الإعلان أو الميزانية أو الجمهور في الفترة دي، ده غالبًا السبب.");
                L.Add(Alert("drop", cur.Count < 0.3 * prev.Count ? "red" : "amber", "📉 التسجيلات قلّت: " + N(cur.Count) + " بدل " + N(prev.Count) + " في الفترة اللي قبلها", "", "",
                    why, new List<string> { "افتح Ads Manager واتأكد إن الحملة شغالة وميزانيتها زي ما هي.", "افتح sellybot.online من موبايل وجرّب تعمل حساب بنفسك." }, "", null));
            }

            // 10. Messenger links waiting on the admin
            if (metaWait > 0)
                L.Add(Alert("metaWait", "amber", "📨 " + N(metaWait) + " طلب ربط ماسنجر مستني من أكتر من 12 ساعة", "أقدم طلب من " + N((int)metaOldest) + " ساعة", "",
                    new List<string> { "التاجر عمل كل خطوات «ضيفنا على صفحتك» ومستني، والتجربة 7 أيام بس." },
                    new List<string> { "اقبل الإضافة من فيسبوك واربط الصفحة." }, "meta", null));

            // too few to judge / what isn't counted yet
            if (cur.Count < MinBase)
                L.Add(Alert("few", "info", "ℹ️ لسه الأرقام قليلة في الفترة دي (" + N(cur.Count) + " تسجيل)", "", "", new List<string> { "التنبيهات بتشتغل لما يبقى فيه " + N(MinBase) + " تجار على الأقل في كل خطوة." }, new List<string>(), "", null));
            if (funnelSince.HasValue && Cairo(funnelSince.Value).Date > fromDay)
                L.Add(Alert("tracking", "info", "ℹ️ الزيارات بتتسجل من " + ArDay(Cairo(funnelSince.Value).Date), "", "", new List<string> { "قبل التاريخ ده مفيش أرقام زيارات، فنسبة الزيارة للتسجيل هتظبط مع الأيام." }, new List<string>(), "", null));
            if (!L.Any(a => (string)a["level"] == "red" || (string)a["level"] == "amber"))
                L.Insert(0, Alert("ok", "green", "✅ مفيش مشكلة واضحة في الفترة دي", "", "", new List<string>(), new List<string>(), "", null));

            var order = new Dictionary<string, int> { { "red", 0 }, { "amber", 1 }, { "green", 2 }, { "info", 3 } };
            return L.OrderBy(a => order[(string)a["level"]]).ToList();
        }
    }
}
