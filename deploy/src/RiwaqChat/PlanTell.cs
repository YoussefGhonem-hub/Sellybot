// The merchant hears of every plan decision (the user, 2026-12-01: «لما اي تاجر يتشترك في باقه جديده يتبعتله رساله ترحيب على الواتس
// ونوتفكيشن موبيل، وبردو لو اترفض ويتبعت معاه سبب الرفض»):
//   approved  a WhatsApp message from Sellybot's own number: a welcome on a new plan (its dates, what's in it, the WhatsApp line, the
//             «متجري» gift, where to start), a thank-you on a renewal, and so on for every kind of request; and the phone app + the bell
//   rejected  the same two ways, with the admin's reason and how to send the request again
//   the admin recording a plan by hand («تسجيل اشتراك» on the store) sends the same welcome
// WhatsApp goes the welcome's way (MerchantReach.ToMerchant: Sellybot's number to Stores.OwnerPhone, skipped after «وقف»), and when
// Sellybot's number can't send, from the store's own number (like ShopSuper.Tell). It runs in the background and never holds the
// decision. Send returns why no WhatsApp message can go (the admin's toast), or null.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RiwaqChat
{
    public static class PlanTell
    {
        const string Site = "https://sellybot.online/";

        // the request's type (PlanRequests.What) as the merchant says it
        static readonly Dictionary<string, string> What = new Dictionary<string, string> {
            { "new", "الاشتراك" }, { "renew", "تجديد الباقة" }, { "upgrade", "الترقية لباقة أعلى" }, { "downgrade", "النزول لباقة أقل" },
            { "wa-new", "أرقام الواتساب الزيادة" }, { "wa-renew", "تجديد أرقام الواتساب الزيادة" }, { "wa-add", "أرقام الواتساب الزيادة" },
            { "shop-new", "إيجار «متجري»" }, { "shop-renew", "تجديد إيجار «متجري»" }, { "topup", "الرسايل الإضافية" } };

        public class Msg { public string Wa, Title, Body, Route, Key; }

        // ---------- the two ways in ----------

        // SuperAdmin.RequestDecide, after the request is approved or rejected
        public static string Decided(SqlConnection c, int requestId)
        {
            try
            {
                var m = ForRequest(c, requestId);
                return m == null ? null : Send(c, m.Item1, m.Item2);
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // SuperAdmin.Subscribe: the admin recorded a plan by hand (kind = ChangeFor's: new / renew / upgrade / downgrade)
        public static string Recorded(SqlConnection c, int storeId, int subscriptionId, string kind)
        {
            try
            {
                var s = Db.StoreById(c, storeId); if (s == null) return null;
                int planId = 0; DateTime? start = null, end = null;
                using (var cmd = Db.Cmd(c, "SELECT PlanId, StartsAt, EndsAt FROM dbo.Subscriptions WHERE Id=@id AND StoreId=@s", "@id", subscriptionId, "@s", storeId))
                using (var r = cmd.ExecuteReader())
                    if (r.Read()) { planId = r[0] == DBNull.Value ? 0 : (int)r[0]; start = r[1] as DateTime?; end = r[2] as DateTime?; }
                var p = planId > 0 ? Billing.Plan(c, planId) : null;
                if (p == null) return null;
                var m = Approved(c, s, kind ?? "new", p, p.Name, start, end, null, false, 1, 0);
                m.Key = "sb-plan-sub-" + subscriptionId;
                return Send(c, s, m);
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // «المجانية» started (the user, 2026-12-02: «رساله الترحيب هي اللي بتوصل للتاجر بس مفيش رساله بتوصله بعد ما يشترك في الباقه
        // المجانيه او اي باقه تانيه»): FreeTrial.Start («ابدأ المجانية» in «باقتي») and FreeTrial.StartQuiet (the phone app's first sign-in).
        // Not the sign-ups that start it themselves (the app, Sellybot's WhatsApp): their own welcome already says it began. The website's
        // sign-up never does (since 2026-12-03 not even «ابدأ مجانًا» on the landing page): its welcome says «اختار باقتك»; this one follows the pick.
        // Since 2026-12-07 it ends with «تحب نظبطهولك سوا في 5 دقايق؟ رد هنا بكلمة «ظبطهولي»…» (TrialCalls.Line), as the other two do.
        public static string TrialStarted(SqlConnection c, int storeId)
        {
            try
            {
                var s = Db.StoreById(c, storeId); if (s == null || !s.TrialAt.HasValue || s.PlanId.HasValue) return null;
                var ends = Billing.TrialEnds(c, s);
                int days = Billing.TrialDays(c, DateTime.SpecifyKind(s.CreatedAt, DateTimeKind.Utc)), msgs = Billing.FreeMessages(c), waDays = WaAccount.FreeDays(c);
                string store = (s.Name ?? "").Trim(), dayWord = days == 1 ? "يوم" : days == 2 ? "يومين" : days <= 10 ? days + " أيام" : days + " يوم";
                var t = new StringBuilder(); var links = new List<string[]>();
                t.Append("🎁 *تجربتك المجانية بدأت يا " + store + "!*\n")
                 .Append("اشتركت في «المجانية»: " + dayWord + " بكل مميزات Sellybot" + (Billing.TrialWaits(c, s) ? "، بيبدأوا يتعدّوا " + FreeTrial.ClockWords : "، لحد " + Day(ends)) + (msgs > 0 ? "، وفيها " + msgs.ToString("#,0", CultureInfo.InvariantCulture) + " رسالة" : "") + ".");
                t.Append("\n\n*ابدأ من هنا:*\n1️⃣ علّم مساعدك منتجاتك وأسعارك والشحن عشان يرد على زباينك صح. أسهل حاجة: *ابعتلي ملف أسعارك أو منتجاتك هنا* (Excel أو PDF أو Word) وهيتضاف على طول.");
                links.Add(new[] { "أو ضيفها من «🎓 علّم مساعدك»", Site + "dashboard.html#data" });
                // the CRO review: the message never said «try it yourself», the moment the merchant sees what they'd pay for
                t.Append("\n2️⃣ جرّبه بنفسك: اسأله زي ما زبونك هيسأل وشوف بيرد إزاي.");
                links.Add(new[] { "جرّب مساعدك", Site + "?store=" + Uri.EscapeDataString(s.Slug ?? "") });
                int n = 3;
                if (!Linked(s))
                {
                    t.Append("\n" + Num(n++) + " اربط رقم واتساب متجرك" + (waDays > 0 ? " (" + (waDays == 1 ? "يوم" : waDays == 2 ? "يومين" : waDays + " أيام") + " ببلاش من أول ما تربطه)" : "") + ".");
                    links.Add(new[] { "اربط رقم الواتساب", Site + "dashboard.html#wa" });
                }
                t.Append("\n" + Num(n) + " اربط الماسنجر والإنستجرام.");
                links.Add(new[] { "اربط الماسنجر والإنستجرام", Site + "dashboard.html#social" });
                links.Add(new[] { "فيديوهات قصيرة بتشرح كل حاجة", Site + "reels.html" });
                // the ads person, 2026-12-07: new trials leave because nobody helps them set it up. «ظبطهولي» here → TrialCalls.cs
                t.Append("\n\n" + TrialCalls.Line);
                t.Append("\n\nولما التجربة تخلص، اشترك في باقة من «باقتي» والمساعد يفضل شغال من غير ما يقف.");
                links.Add(new[] { "«باقتي»: أيامك ورصيد رسايلك", Site + "dashboard.html#plan" });
                links.Add(new[] { "محتاج مساعدة؟ كلّمنا على الواتساب", Support(c) });
                var m = new Msg { Wa = t + Links(links), Title = "🎁 تجربتك المجانية بدأت", Route = "/m/home", Key = "sb-trial-start-" + s.Id,
                    Body = "بكل المميزات " + (Billing.TrialWaits(c, s) ? dayWord + " " + FreeTrial.ClockWords : "لحد " + Day(ends)) + (msgs > 0 ? "، و" + StoreEvents.Ar(msgs) + " رسالة" : "") + ". ابدأ بإضافة بيانات متجرك." };
                return Send(c, s, m);
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // a request sent from «باقتي» (SuperAdmin's plan-request): «وصلنا طلبك» at once, so the merchant isn't left waiting in silence until
        // the admin decides (Decided then sends the welcome to the plan, or the reason it was refused)
        public static string Received(SqlConnection c, int requestId)
        {
            try
            {
                int storeId; string what, plan, kind, shopIds; decimal amount;
                using (var cmd = Db.Cmd(c, "SELECT StoreId, What, PlanName, Kind, AmountEgp, ShopIds FROM dbo.PlanRequests WHERE Id=@id AND Status='pending'", "@id", requestId))
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    storeId = (int)r[0]; what = r[1] as string ?? "new"; plan = r[2] as string; kind = r[3] as string ?? "plan"; amount = r[4] == DBNull.Value ? 0 : Convert.ToDecimal(r[4]); shopIds = r[5] as string;
                }
                var s = Db.StoreById(c, storeId); if (s == null) return null;
                string w; if (!What.TryGetValue(what, out w)) w = "الاشتراك";
                string about = w + (string.IsNullOrWhiteSpace(plan) || kind == "wa" || kind == "shop" || kind == "topup" ? "" : " في باقة «" + plan.Trim() + "»")
                    + (kind == "shop" && shopIds != null ? " لـ " + ShopBrands.Names(c, ShopBrands.RentIds(shopIds, storeId)) : "");   // more than one store (ShopBrands.cs)
                var t = "📩 *وصلنا طلب " + about + " يا " + (s.Name ?? "").Trim() + "*\n" +
                        (amount > 0 ? "المبلغ: " + (Money.Foreign(c, s) ? Money.Usd(amount, Money.Rate(c)).ToString("#,0", CultureInfo.InvariantCulture) + " دولار (" + amount.ToString("#,0", CultureInfo.InvariantCulture) + " ج.م)" : amount.ToString("#,0", CultureInfo.InvariantCulture) + " ج.م") + ".\nهنراجع التحويل ونفعّل طلبك في أسرع وقت، " : "هنراجعه ونفعّله في أسرع وقت، ") +
                        "وأول ما يتفعّل هيوصلك رسالة هنا." +
                        Links(new[] { new[] { "تابع طلبك من «باقتي»", Site + "dashboard.html#plan" }, new[] { "عندك سؤال؟ كلّمنا على الواتساب", Support(c) } });
                return Send(c, s, new Msg { Wa = t, Title = "📩 وصلنا طلب " + w, Body = "هنراجعه ونفعّله في أسرع وقت، ويوصلك إشعار أول ما يتفعّل.", Route = "/m/plan", Key = "req-" + requestId + "-received" });
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // ---------- the trial's WhatsApp nudges (Jobs, at most every 10 minutes; the CRO review, 2026-12-03) ----------
        // Sellybot's own number to the owner, once each (dbo.TrialNudges), 10:00-21:00 Cairo only, never while a request waits:
        //   nodata  the trial started 3-72 hours ago and the assistant still knows nothing (no file or text, no «متجري» product, no
        //           Shopify / EasyOrders / WooCommerce: the funnel's «data», Funnel.cs). 9 in 10 new merchants never add data, so the
        //           assistant never answers anyone and nobody sees what they'd pay for. It was 24 hours until 2026-12-05, when the user
        //           chose to move it: the admin funnel's «📚 ضافوا داتا في أول 24 ساعة» counts the first day, so the message has to come
        //           inside it (10:00-21:00 only: a sign-up at night gets it in the morning, still within the day). A store whose channel
        //           hello said «ابعتلي ملفك» (MerchantHello.NoData) in the last 20 hours waits, so the two don't come together.
        //   2d      2 days before the trial ends: what the assistant did, the cheapest plan, the activation the same day
        //   end     the day it ended: the data is kept, and how to get the assistant back
        //   first   (the CRO review) a customer wrote on WhatsApp / Messenger / Instagram / Telegram for the first time and the assistant
        //           answered: «🎉 مبروك», where to read it, and what to do when it didn't know (trials of the last 14 days)
        // The bell already has the trial's end 3 days and 1 day before (StoreEvents.Ending): «2d» is WhatsApp only.
        public static void TrialNudges(SqlConnection c)
        {
            int every; if (!int.TryParse(Web.Setting("TrialNudgesEverySec"), out every) || every < 1) every = 600;   // the setting: tests only
            if (!Web.Allow("trial-nudges", 1, TimeSpan.FromSeconds(every))) return;
            int h = Carriers.Cairo(DateTime.UtcNow).Hour; bool anyHour = Web.Setting("TrialNudgesAnyHour") == "1";   // tests
            if (!anyHour && (h < 10 || h >= 21)) return;
            EnsureNudges(c);
            var now = DateTime.UtcNow; var rows = new List<Tuple<int, string>>();
            string ends = Billing.TrialEndsSql(c, "");
            using (var cmd = Db.Cmd(c, @"
SELECT Id, K FROM (
  SELECT Id, 'nodata' AS K FROM dbo.Stores s WHERE TrialAt <= DATEADD(HOUR, -3, @now) AND TrialAt > DATEADD(HOUR, -72, @now) AND " + ends + @" > @now
    AND ISNULL(ShopifyDomain, '') = '' AND ISNULL(ShopifyShop, '') = '' AND ISNULL(EoKey, '') = '' AND WooKey IS NULL
    AND NOT EXISTS (SELECT 1 FROM dbo.KnowledgeItems k WHERE k.StoreId=s.Id) AND NOT EXISTS (SELECT 1 FROM dbo.ShopProducts p WHERE p.StoreId=s.Id)
    AND NOT EXISTS (SELECT 1 FROM dbo.MerchantHellos h WHERE h.StoreId=s.Id AND h.Kind IN ('wa', 'fb', 'ig', 'tg') AND h.Note IS NULL AND h.At > DATEADD(HOUR, -20, @now))
  UNION ALL SELECT Id, '2d' FROM dbo.Stores s WHERE " + ends + @" > DATEADD(HOUR, 6, @now) AND " + ends + @" <= DATEADD(DAY, 2, @now)
  UNION ALL SELECT Id, 'end' FROM dbo.Stores s WHERE " + ends + @" <= @now AND " + ends + @" > DATEADD(DAY, -1, @now)
  UNION ALL SELECT Id, 'first' FROM dbo.Stores s WHERE TrialAt > DATEADD(DAY, -14, @now) AND " + ends + @" > @now
    AND EXISTS (SELECT 1 FROM dbo.InboxChats i WHERE i.StoreId=s.Id AND i.LastCustomerAt IS NOT NULL AND i.BotOff=0)
) x WHERE EXISTS (SELECT 1 FROM dbo.Stores s WHERE s.Id=x.Id AND s.Status='active' AND s.IsAdmin=0 AND s.PlanId IS NULL AND s.ParentId IS NULL
    AND s.TrialAt IS NOT NULL AND ISNULL(s.OwnerPhone, '') <> '')
  AND NOT EXISTS (SELECT 1 FROM dbo.PlanRequests r WHERE r.StoreId=x.Id AND r.Status='pending')
  AND NOT EXISTS (SELECT 1 FROM dbo.TrialNudges n WHERE n.StoreId=x.Id AND n.Kind=x.K)", "@now", now))
            using (var r = cmd.ExecuteReader()) while (r.Read()) rows.Add(Tuple.Create((int)r[0], (string)r[1]));
            foreach (var x in rows.Take(40))
            {
                try
                {
                    // the claim first: a second run (another server, a retry) never sends it twice
                    try { using (var cmd = Db.Cmd(c, "INSERT INTO dbo.TrialNudges (StoreId, Kind) VALUES (@s, @k)", "@s", x.Item1, "@k", x.Item2)) cmd.ExecuteNonQuery(); }
                    catch (SqlException) { continue; }
                    var s = Db.StoreById(c, x.Item1); if (s == null || s.IsAdmin || s.Slug == SiteBot.Slug) continue;
                    var m = Nudge(c, s, x.Item2); if (m == null) continue;
                    if (x.Item2 == "2d") SendWaOnly(c, s, m); else Send(c, s, m);
                }
                catch (Exception ex) { Log.Error(ex); }
            }
        }

        // A paid plan's end on WhatsApp (the user, 2026-12-07: «نتاكد بردو ان فيه رساله بتتبعت للتاجر لما الباقه بتاعته تخلص»; until
        // then only the bell said it, 3 days and a day before, StoreEvents.Ending). Like the trial's: 2 days before (WhatsApp only, the
        // bell has its own) and the end (WhatsApp + the bell), from Sellybot's number, 10:00–21:00 Cairo. Not when a plan waits after it
        // (NextPlanId) or a plan request waits for the admin (he renewed). Once per plan end: TrialNudges' Kind "p2d"/"pend" + its date.
        public static void PlanNudges(SqlConnection c)
        {
            int every; if (!int.TryParse(Web.Setting("TrialNudgesEverySec"), out every) || every < 1) every = 600;   // the trial nudges' test settings
            if (!Web.Allow("plan-nudges", 1, TimeSpan.FromSeconds(every))) return;
            int h = Carriers.Cairo(DateTime.UtcNow).Hour;
            if (Web.Setting("TrialNudgesAnyHour") != "1" && (h < 10 || h >= 21)) return;
            EnsureNudges(c);
            var now = DateTime.UtcNow; var rows = new List<Tuple<int, string>>();
            using (var cmd = Db.Cmd(c, @"
SELECT Id, K + CONVERT(char(6), PlanEndsAt, 12) FROM (
  SELECT Id, PlanEndsAt, 'p2d' AS K FROM dbo.Stores WHERE PlanEndsAt > DATEADD(HOUR, 6, @now) AND PlanEndsAt <= DATEADD(DAY, 2, @now)
  UNION ALL SELECT Id, PlanEndsAt, 'pend' FROM dbo.Stores WHERE PlanEndsAt <= @now AND PlanEndsAt > DATEADD(DAY, -1, @now)
) x WHERE EXISTS (SELECT 1 FROM dbo.Stores s WHERE s.Id=x.Id AND s.Status='active' AND s.IsAdmin=0 AND s.PlanId IS NOT NULL AND s.NextPlanId IS NULL AND ISNULL(s.OwnerPhone, '') <> '' AND NOT " + Salla.RenewsSql + @" AND NOT " + Zid.RenewsSql + @")
  AND NOT EXISTS (SELECT 1 FROM dbo.PlanRequests r WHERE r.StoreId=x.Id AND r.Status='pending' AND ISNULL(r.Kind,'plan') NOT IN ('wa','shop','topup'))
  AND NOT EXISTS (SELECT 1 FROM dbo.TrialNudges n WHERE n.StoreId=x.Id AND n.Kind=x.K + CONVERT(char(6), x.PlanEndsAt, 12))", "@now", now))
            using (var r = cmd.ExecuteReader()) while (r.Read()) rows.Add(Tuple.Create((int)r[0], (string)r[1]));
            foreach (var x in rows.Take(40))
            {
                try
                {
                    try { using (var cmd = Db.Cmd(c, "INSERT INTO dbo.TrialNudges (StoreId, Kind) VALUES (@s, @k)", "@s", x.Item1, "@k", x.Item2)) cmd.ExecuteNonQuery(); }
                    catch (SqlException) { continue; }   // the claim: never twice
                    var s = Db.StoreById(c, x.Item1); if (s == null || s.IsAdmin || s.Slug == SiteBot.Slug || !s.PlanEndsAt.HasValue) continue;
                    bool end = x.Item2.StartsWith("pend");
                    var m = PlanNudge(c, s, end);
                    if (end) Send(c, s, m); else SendWaOnly(c, s, m);
                }
                catch (Exception ex) { Log.Error(ex); }
            }
        }

        static Msg PlanNudge(SqlConnection c, StoreInfo s, bool end)
        {
            string store = (s.Name ?? "").Trim(), plan = (s.PlanName ?? "").Trim(), stamp = s.PlanEndsAt.Value.ToString("yyMMdd", CultureInfo.InvariantCulture);
            var links = Links(new[] { new[] { "جدّد من «💎 باقتي»", Site + "dashboard.html#plan" }, new[] { "عندك سؤال؟ كلّمنا على الواتساب", Support(c) } });
            bool zid = !Salla.PaidThere(c, s) && Zid.PaidThere(c, s);
            if (zid || Salla.PaidThere(c, s))   // bought in Salla (or Zid), and it doesn't renew there any more (cancelled, or the payment didn't go through)
            {
                string there = zid ? "Zid" : "سلة";
                string how = "اشتراكك كان من " + there + "، فتجديده من هناك: افتح صفحة تطبيق Sellybot في لوحة متجرك على " + there + " واشترك تاني، والباقة بتتفعّل هنا لوحدها." + Links(new[] { new[] { "عندك سؤال؟ كلّمنا على الواتساب", Support(c) } });
                return !end
                    ? new Msg { Key = "sb-plan-2d-" + s.Id + "-" + stamp, Wa = "⏰ *باقتك «" + plan + "» بتخلص يوم " + Day(s.PlanEndsAt) + "* يا " + store + "\nبعدها المساعد هيوقف يرد على زباينك. " + how }
                    : new Msg { Key = "sb-plan-end-" + s.Id + "-" + stamp, Route = "/m/plan", Title = "🔒 باقتك خلصت", Body = "المساعد وقف يرد. جدّد اشتراكك من متجرك على " + there + " ويرجع لوحده.",
                        Wa = "🔒 *باقتك «" + plan + "» خلصت* يا " + store + "\nالمساعد وقف يرد على زباينك، بس كل داتاك ومحادثاتك محفوظة زي ما هي.\n" + how };
            }
            if (!end)
                return new Msg { Key = "sb-plan-2d-" + s.Id + "-" + stamp,
                    Wa = "⏰ *باقتك «" + plan + "» بتخلص يوم " + Day(s.PlanEndsAt) + "* يا " + store + "\n" +
                         "بعدها المساعد هيوقف يرد على زباينك (الواتساب والصفحة والموقع). جدّد من «باقتي» وحوّل، وبنفعّل التجديد خلال 3 ساعات من التحويل. " +
                         "المدة الجديدة بتبدأ بعد آخر يوم في باقتك، فمش هتخسر ولا يوم." + links };
            return new Msg { Key = "sb-plan-end-" + s.Id + "-" + stamp, Route = "/m/plan",
                Title = "🔒 باقتك خلصت", Body = "المساعد وقف يرد. جدّد من «باقتي» ويرجع يرد أول ما التجديد يتفعّل.",
                Wa = "🔒 *باقتك «" + plan + "» خلصت* يا " + store + "\n" +
                     "المساعد وقف يرد على زباينك، بس كل داتاك ومحادثاتك محفوظة زي ما هي.\n" +
                     "جدّد من «باقتي» وحوّل، وبنفعّل التجديد خلال 3 ساعات من التحويل، والمساعد بيرجع يرد على طول بعدها." + links };
        }

        static bool nudgesReady;
        static void EnsureNudges(SqlConnection c)
        {
            if (nudgesReady) return;
            using (var cmd = Db.Cmd(c, "IF OBJECT_ID('dbo.TrialNudges') IS NULL CREATE TABLE dbo.TrialNudges (StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Kind NVARCHAR(10) NOT NULL, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY (StoreId, Kind))")) cmd.ExecuteNonQuery();
            nudgesReady = true;
        }

        static Msg Nudge(SqlConnection c, StoreInfo s, string kind)
        {
            string store = (s.Name ?? "").Trim();
            var ends = Billing.TrialEnds(c, s);
            if (kind == "nodata")
            {
                var t = "👋 *أهلاً يا " + store + "!*\nمساعدك جاهز، بس لسه مايعرفش حاجة عن متجرك، فمش هيعرف يرد على زباينك.\n" +
                        "*ابعتلي هنا ملف أسعارك أو منتجاتك* (Excel أو PDF أو Word) وهيتضاف لمساعدك على طول، أو ضيفها من لوحتك (فيه نموذج جاهز تملاه). وبعدها اسأله أي سؤال بنفسك وشوف هيرد إزاي." +
                        Links(new[] { new[] { "«🎓 علّم مساعدك» في لوحتك", Site + "dashboard.html#data" }, new[] { "محتاج مساعدة؟ كلّمنا على الواتساب", Support(c) } });
                return new Msg { Wa = t, Title = "👋 مساعدك لسه مايعرفش متجرك", Body = "ضيف منتجاتك وأسعارك في دقيقتين، وبعدها جرّبه بنفسك.", Route = "/m/data", Key = "sb-nodata-" + s.Id };
            }
            if (kind == "first")
            {
                string chan = null;
                using (var cmd = Db.Cmd(c, "SELECT TOP 1 Chan FROM dbo.InboxChats WHERE StoreId=@s AND LastCustomerAt IS NOT NULL AND BotOff=0 ORDER BY LastCustomerAt", "@s", s.Id))
                    chan = cmd.ExecuteScalar() as string;
                string where = chan == null ? "" : chan.StartsWith("wa") ? " على الواتساب" : chan == MetaApp.Fb ? " على المسنجر" : chan == MetaApp.Ig ? " على الإنستجرام" : chan == Tg.Ch ? " على تيليجرام" : "";
                var t = "🎉 *مبروك يا " + store + "!*\nأول زبون كلّم متجرك" + where + "، والمساعد رد عليه لوحده.\n" +
                        "اقرا المحادثة من «💬 محادثاتي»، ولو المساعد ماعرفش يرد على سؤال هتلاقيه في «🎓 علّم مساعدك» تكتب إجابته مرة واحدة." +
                        Links(new[] { new[] { "«💬 محادثاتي»", Site + "dashboard.html#sellychat" }, new[] { "«🎓 علّم مساعدك»", Site + "dashboard.html#data" } });
                return new Msg { Wa = t, Title = "🎉 أول زبون اترد عليه", Body = "المساعد رد على أول زبون" + where + ". اقرا المحادثة.", Route = "/m/chats", Key = "sb-first-" + s.Id };
            }
            int used = Billing.TrialUsed(c, s);
            decimal min = 0; try { min = Billing.Plans(c, false).Select(p => Billing.FinalPrice(p)).Where(p => p > 0).DefaultIfEmpty(0).Min(); } catch (Exception ex) { Log.Error(ex); }
            string from = min > 0 ? " الباقات من " + min.ToString("#,0", CultureInfo.InvariantCulture) + " ج.م في الشهر." : "";
            if (Money.Foreign(c, s)) from = Money.Text(from, Money.Rate(c));   // an owner abroad reads dollars, as in «باقتي»
            string did = used > 0 ? "المساعد رد على " + used.ToString("#,0", CultureInfo.InvariantCulture) + " رسالة لحد دلوقتي." : "";
            var links = new[] { new[] { "اختار باقتك من «باقتي»", Site + "dashboard.html#plan" }, new[] { "عندك سؤال؟ كلّمنا على الواتساب", Support(c) } };
            if (kind == "2d")
            {
                var t = "⏰ *تجربتك المجانية بتخلص يوم " + Day(ends) + "* يا " + store + "\n" + (did.Length > 0 ? did + "\n" : "") +
                        "عشان المساعد يفضل يرد على زباينك من غير ما يقف، اختار باقة من «باقتي» وحوّل." + from + "\nبنفعّل الباقة خلال 3 ساعات من التحويل." + Links(links);
                return new Msg { Wa = t, Title = "⏰ التجربة المجانية بتخلص قريب", Body = "", Route = "/m/plan", Key = "sb-trial-2d-" + s.Id };
            }
            var e = "🔒 *تجربتك المجانية خلصت* يا " + store + "\nالمساعد وقف يرد على زباينك، بس كل داتاك محفوظة زي ما هي.\n" + (did.Length > 0 ? did + "\n" : "") +
                    "اختار باقة من «باقتي» وحوّل، وبنفعّل الباقة خلال 3 ساعات من التحويل، والمساعد بيرجع يرد على طول بعدها." + from + Links(links);
            return new Msg { Wa = e, Title = "🔒 التجربة المجانية خلصت", Body = "داتاك محفوظة. اختار باقة والمساعد يرجع يرد أول ما تتفعّل.", Route = "/m/plan", Key = "sb-trial-end-" + s.Id };
        }

        // WhatsApp alone, for a message that isn't a plan's (Meta.cs MetaEasy.TellProblem: the phone app has its own event already):
        // why it can't go (the admin's toast), or null
        public static string WaOnly(SqlConnection c, StoreInfo s, string text, string idem)
        {
            if (s.IsAdmin || s.Slug == SiteBot.Slug) return "ده متجر الإدارة";
            string why = MerchantReach.CantReach(c, s);
            if (why != null && WaNotify.CantSend(c, s) == null && !string.IsNullOrEmpty(s.OwnerPhone)) why = null;   // the store's own number will
            SendWaOnly(c, s, new Msg { Wa = text, Key = idem });
            return why;
        }

        // WhatsApp alone (the bell has its own reminder already)
        static void SendWaOnly(SqlConnection c, StoreInfo s, Msg m)
        {
            int sid = s.Id; string text = m.Wa, idem = m.Key;
            try
            {
                System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try { using (var c2 = Db.Open()) { var x = Db.StoreById(c2, sid); if (x != null && await MerchantReach.ToMerchant(c2, x, text, idem) != null) await WaNotify.ToOwner(c2, x, text, idem); } }
                    catch (Exception ex) { Log.Error(ex); }
                });
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- sending ----------

        // the phone app at once (one insert), WhatsApp in the background; why WhatsApp can't go, or null
        static string Send(SqlConnection c, StoreInfo s, Msg m)
        {
            StoreEvents.Fire(c, s.Id, "plan", m.Title, m.Body, m.Route, m.Key);
            if (s.IsAdmin || s.Slug == SiteBot.Slug) return "ده متجر الإدارة";
            string why = MerchantReach.CantReach(c, s);
            if (why != null && WaNotify.CantSend(c, s) == null && !string.IsNullOrEmpty(s.OwnerPhone)) why = null;   // the store's own number will
            int sid = s.Id; string text = m.Wa, idem = m.Key;
            try
            {
                System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try
                    {
                        using (var c2 = Db.Open())
                        {
                            var x = Db.StoreById(c2, sid); if (x == null) return;
                            // from the store's own number «رد هنا بكلمة ظبطهولي» would reach his own assistant: the line stays out there
                            if (await MerchantReach.ToMerchant(c2, x, text, idem) != null) await WaNotify.ToOwner(c2, x, text.Replace("\n\n" + TrialCalls.Line, ""), idem);
                        }
                    }
                    catch (Exception ex) { Log.Error(ex); }
                });
            }
            catch (Exception ex) { Log.Error(ex); }   // outside a hosted request: nothing is sent
            return why;
        }

        // ---------- the messages ----------

        static Tuple<StoreInfo, Msg> ForRequest(SqlConnection c, int id)
        {
            int storeId = 0, planId = 0, months = 0, waCount = 1, msgs = 0, subId = 0; string status = null, kind = null, what = null, plan = null, note = null, shopIds = null; bool waAddon = false;
            using (var cmd = Db.Cmd(c, "SELECT StoreId, PlanId, Months, WaCount, Msgs, SubscriptionId, Status, Kind, What, PlanName, AdminNote, WaAddon, ShopIds FROM dbo.PlanRequests WHERE Id=@id", "@id", id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                storeId = (int)r[0]; planId = (int)r[1]; months = (int)r[2]; waCount = r[3] is int ? Math.Max(1, (int)r[3]) : 1; msgs = r[4] is int ? (int)r[4] : 0;
                subId = r[5] is int ? (int)r[5] : 0; status = r[6] as string; kind = r[7] as string ?? "plan"; what = r[8] as string; plan = r[9] as string; note = r[10] as string;
                waAddon = r[11] is bool && (bool)r[11]; shopIds = r[12] as string;
            }
            if (status != "approved" && status != "rejected") return null;
            var s = Db.StoreById(c, storeId); if (s == null) return null;
            what = what ?? (kind == "topup" ? "topup" : kind == "shop" ? "shop-new" : kind == "wa" ? "wa-new" : kind == "upgrade" ? "upgrade" : "new");
            Msg m;
            if (status == "rejected") m = Rejected(c, s, what, kind == "wa" || kind == "shop" ? null : plan, note);
            else
            {
                DateTime? start = null, end = null;
                if (subId > 0)
                    using (var cmd = Db.Cmd(c, "SELECT StartsAt, EndsAt FROM dbo.Subscriptions WHERE Id=@id", "@id", subId))
                    using (var r = cmd.ExecuteReader()) if (r.Read()) { start = r[0] as DateTime?; end = r[1] as DateTime?; }
                m = Approved(c, s, what, Billing.Plan(c, planId), plan, start, end, note, waAddon, waCount, msgs, shopIds);
            }
            m.Key = "req-" + id + "-" + status;   // the phone app's key since 2026-11-29 (the same decision is never told twice)
            return Tuple.Create(s, m);
        }

        static Msg Approved(SqlConnection c, StoreInfo s, string what, PlanInfo p, string planName, DateTime? start, DateTime? end, string note, bool waAddon, int waCount, int msgs, string shopIds = null)
        {
            s = Db.StoreById(c, s.Id) ?? s;   // fresh: the plan, the WhatsApp service and the gift just changed
            string name = (planName ?? (p == null ? "" : p.Name) ?? "").Trim(), store = (s.Name ?? "").Trim();
            bool later = start.HasValue && start.Value > DateTime.UtcNow.AddMinutes(2);
            var t = new StringBuilder(); var links = new List<string[]>();
            var m = new Msg { Route = "/m/plan" };
            switch (what)
            {
                case "renew":
                    t.Append("🔁 *جدّدنا باقتك «" + name + "»* ✅\n").Append(later
                        ? "التجديد بيبدأ " + Day(start) + " أول ما اشتراكك الحالي يخلص، وشغال لحد " + Day(end) + "، فمش هتخسر ولا يوم."
                        : "باقتك شغالة لحد " + Day(end) + ".");
                    t.Append("\nشكرًا إنك مكمّل معانا يا " + store + " 🙏");
                    m.Title = "🔁 جدّدنا باقتك «" + name + "»"; m.Body = later ? "بتبدأ " + Day(start) + " ولحد " + Day(end) + "." : "شغالة لحد " + Day(end) + ".";
                    WaLine(c, s, p, waAddon, t, links);
                    break;
                case "upgrade":
                    t.Append("🚀 *مبروك يا " + store + "! باقتك بقت «" + name + "»*\nكل مميزاتها شغالة من دلوقتي، ولحد " + Day(end) + ".");
                    Features(p, t);
                    m.Title = "🚀 باقتك بقت «" + name + "»"; m.Body = "مميزاتها شغالة من دلوقتي لحد " + Day(end) + ".";
                    WaLine(c, s, p, waAddon, t, links);
                    break;
                case "downgrade":
                    t.Append("✅ *طلبك اتقبل: باقة «" + name + "» هتبدأ " + Day(start) + "*\nلحد اليوم ده بتفضل على باقتك الحالية" + (string.IsNullOrWhiteSpace(s.PlanName) ? "" : " «" + s.PlanName.Trim() + "»") +
                             " بكل مميزاتها، وبعده «" + name + "» شغالة لحد " + Day(end) + ".");
                    m.Title = "✅ باقة «" + name + "» هتبدأ " + Day(start); m.Body = "ولحد " + Day(end) + ". لحد ما تبدأ، باقتك الحالية شغالة زي ما هي.";
                    break;
                case "wa-new": case "wa-renew":
                    t.Append(what == "wa-renew" ? "📱 *جدّدنا أرقام الواتساب الزيادة* ✅\n" : "📱 *أرقام الواتساب الزيادة اتفعّلت يا " + store + "* ✅\n")
                     .Append("شغالة لحد " + Day(end) + (waCount > 1 ? "، لـ " + waCount + " أرقام واتساب" : "") + ".");
                    if (what != "wa-renew") { t.Append(Linked(s) ? "\nافتح اللينك، ومن «أرقام الواتساب» دوس «ضيف رقم واتساب» واربطه من موبايله، والمساعد يرد عليه بنفس داتا متجرك." : "\nافتح اللينك واربط رقم متجرك الأساسي الأول، وبعدها دوس «ضيف رقم واتساب» واربط الرقم الجديد."); links.Add(new[] { "اربط الرقم", Site + "dashboard.html#wa" }); }
                    m.Title = what == "wa-renew" ? "📱 جدّدنا أرقام الواتساب الزيادة" : "📱 أرقام الواتساب الزيادة اتفعّلت"; m.Body = "شغالة لحد " + Day(end) + "." + (what == "wa-renew" ? "" : " اربط الرقم الجديد من «واتساب».");
                    m.Route = Linked(s) ? "/m/wa-lines" : "/m/wa";
                    break;
                case "wa-add":
                    t.Append("📱 *اتضافلك " + Count(waCount, "رقم واتساب", "رقمين واتساب", "أرقام واتساب") + "* ✅\nشغالين لحد ميعاد تجديد أرقامك الزيادة (" + Day(end) + ").\nاربطهم من «واتساب» في لوحتك: كل رقم بيمسح الكود من موبايله.");
                    links.Add(new[] { "اربط الأرقام", Site + "dashboard.html#wa" });
                    m.Title = "📱 اتضافلك " + Count(waCount, "رقم واتساب", "رقمين واتساب", "أرقام واتساب"); m.Body = "اربطهم من «واتساب»، كل رقم بيمسح الكود من موبايله."; m.Route = "/m/wa-lines";
                    break;
                case "shop-new": case "shop-renew":
                if (shopIds != null)
                {
                    // more than one of the merchant's stores in one rent (ShopBrands.cs): each store's new end, and its link when it's open
                    var ids = ShopBrands.RentIds(shopIds, s.Id);
                    t.Append("🛍️ *اتدفع إيجار " + Count(ids.Count, "متجر", "متجرين", "متاجر") + " على «متجري»* ✅");
                    foreach (var x in ids)
                    {
                        var h = Shops.ByStore(c, x); if (h == null) continue;
                        t.Append("\n• «" + h.Name + "»: " + (h.Status == "live" ? "مفتوح لزباينك" : "إيجاره شغال") + (h.RentUntil.HasValue ? " لحد " + Day(h.RentUntil) : "") + (h.Status == "live" ? "\n" + h.Url : ""));
                    }
                    t.Append("\nتتنقل بينهم من قايمة حسابك في اللوحة.");
                    links.Add(new[] { "«متجري»: أوردراتك ومنتجاتك", Site + "dashboard.html#shop/home" });
                    m.Title = "🛍️ اتدفع إيجار " + Count(ids.Count, "متجر", "متجرين", "متاجر"); m.Body = ShopBrands.Names(c, ids) + "."; m.Route = "/m/shop-home";
                    break;
                }
                else
                {
                    var sh = Shops.ByStore(c, s.Id);
                    t.Append("🛍️ *" + (what == "shop-renew" ? "جدّدنا إيجار" : "اتدفع إيجار") + " «متجري»* ✅\n").Append((sh != null && sh.Status == "live" ? "متجرك مفتوح لزباينك" : "إيجار متجرك شغال") + " لحد " + Day(end) + ".");
                    if (sh != null && sh.Status == "live") t.Append("\n").Append(sh.Url);
                    links.Add(new[] { "«متجري»: أوردراتك ومنتجاتك", Site + "dashboard.html#shop/home" });
                    m.Title = what == "shop-renew" ? "🛍️ جدّدنا إيجار «متجري»" : "🛍️ إيجار «متجري» اتدفع"; m.Body = "شغال لحد " + Day(end) + "."; m.Route = "/m/shop-home";
                    break;
                }
                case "topup":
                    t.Append("➕ *اتضافلك " + (msgs > 0 ? msgs.ToString("#,0", CultureInfo.InvariantCulture) + " رسالة" : "رصيد رسايل إضافي") + "* ✅\nعلى رصيد " + (s.PoolFrom.HasValue ? "باقتك" : "الشهر ده") + "، والمساعد مكمّل يرد على زباينك.");
                    m.Title = "➕ اتضافلك " + (msgs > 0 ? StoreEvents.Ar(msgs) + " رسالة" : "رصيد رسايل إضافي"); m.Body = s.PoolFrom.HasValue ? "على رصيد باقتك." : "على رصيد الشهر ده.";
                    break;
                default:   // new: the welcome
                    t.Append("🎉 *أهلًا بيك في باقة «" + name + "» يا " + store + "!*\n")
                     .Append(later ? "اشتراكك اتسجّل، وبيبدأ " + Day(start) + " ولحد " + Day(end) + "." : "اشتراكك اتفعّل، والمساعد شغال بكل مميزات الباقة من دلوقتي لحد " + Day(end) + ".");
                    Features(p, t);
                    m.Title = "🎉 أهلًا بيك في باقة «" + name + "»"; m.Body = later ? "بتبدأ " + Day(start) + " ولحد " + Day(end) + "." : "اشتراكك اتفعّل لحد " + Day(end) + ".";
                    WaLine(c, s, p, waAddon, t, links);
                    Gift(c, s, t, links);
                    links.Add(new[] { "ضيف بيانات متجرك عشان المساعد يرد صح", Site + "dashboard.html#data" });
                    links.Add(new[] { "فيديوهات قصيرة بتشرح كل حاجة", Site + "reels.html" });
                    break;
            }
            if (!string.IsNullOrWhiteSpace(note)) { t.Append("\n\n💬 *ملاحظة من فريق Sellybot:*\n").Append(note.Trim()); m.Body += "\n" + note.Trim(); }
            if (what != "wa-add" && what != "shop-new" && what != "shop-renew") links.Add(new[] { "«باقتي»: مواعيدك ورصيد رسايلك", Site + "dashboard.html#plan" });
            links.Add(new[] { "محتاج مساعدة؟ كلّمنا على الواتساب", Support(c) });
            m.Wa = t + Links(links);
            return m;
        }

        static Msg Rejected(SqlConnection c, StoreInfo s, string what, string plan, string reason)
        {
            string w; if (!What.TryGetValue(what ?? "", out w)) w = "الاشتراك";
            string about = w + (string.IsNullOrWhiteSpace(plan) || what == "topup" ? "" : " في باقة «" + plan.Trim() + "»");
            reason = (reason ?? "").Trim();
            var t = "❌ *طلب " + about + " اترفض يا " + (s.Name ?? "").Trim() + "*\n\n*السبب:*\n" + reason +
                    "\n\nلو محتاج تعدّل حاجة في الطلب، افتح «باقتي» ودوس «✏️ عدّل وابعت الطلب تاني»، وهنراجعه تاني في أسرع وقت." +
                    Links(new[] { new[] { "«باقتي»", Site + "dashboard.html#plan" }, new[] { "محتاج توضيح؟ كلّمنا على الواتساب", Support(c) } });
            return new Msg { Wa = t, Title = "❌ الإدارة رفضت طلب " + w, Body = "السبب: " + reason + "\nعدّل الطلب وابعته تاني من «باقتي».", Route = "/m/plan" };
        }

        // ---------- pieces ----------

        // the plan's own lines from its card (the gift's line is said apart, with its dates)
        static void Features(PlanInfo p, StringBuilder t)
        {
            if (p == null || string.IsNullOrWhiteSpace(p.Features)) return;
            var lines = p.Features.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.Contains("«متجري» ببلاش")).Take(12).ToList();
            if (lines.Count == 0) return;
            t.Append("\n\n*اللي في باقتك:*");
            foreach (var l in lines) t.Append("\n").Append(char.IsLetterOrDigit(l[0]) || l[0] == '«' ? "✅ " + l : l);
        }

        static string Num(int n) { return n == 3 ? "3️⃣" : n == 4 ? "4️⃣" : n.ToString(CultureInfo.InvariantCulture) + "."; }
        static bool Linked(StoreInfo s) { return !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber); }

        // WhatsApp inside the plan, or the service bought with it: is the number linked, and where to link it
        static void WaLine(SqlConnection c, StoreInfo s, PlanInfo p, bool waAddon, StringBuilder t, List<string[]> links)
        {
            bool inPlan = p != null && p.IncludesWa;
            if (!inPlan && !waAddon) return;
            t.Append("\n\n📱 *" + (inPlan ? "الواتساب جوه باقتك" : "وخدمة الواتساب اشتغلت معاها" + (s.WaUntil.HasValue ? " لحد " + Day(s.WaUntil) : "")) + "*");
            if (Linked(s)) t.Append("\nرقم متجرك مربوط، والمساعد بيرد عليه.");
            else { t.Append("\nاربط رقم متجرك: افتح اللينك وامسح الكود من واتساب موبايل المتجر."); links.Add(new[] { "اربط رقم الواتساب", Site + "dashboard.html#wa" }); }
        }

        // «متجري» ببلاش أول شهر (RentGift.cs): given just now with this plan, or waiting for the store to open
        static void Gift(SqlConnection c, StoreInfo s, StringBuilder t, List<string[]> links)
        {
            try
            {
                var g = RentGift.Json(c, s); if (g == null) return;
                var state = g.ContainsKey("state") ? g["state"] as string : null; DateTime at, until;
                if (state == "given" && DateTime.TryParse(g["at"] as string ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at) && at > DateTime.UtcNow.AddMinutes(-10)
                    && DateTime.TryParse(g["until"] as string ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out until))
                    t.Append("\n\n🎁 *ومعاها «متجري» (متجرك الأونلاين) ببلاش لحد " + Day(until) + "*");
                else if (state == "waiting")
                {
                    t.Append("\n\n🎁 *ومعاها أول شهر من «متجري» (متجرك الأونلاين) ببلاش*\nبيبدأ أول ما متجرك يتنشر. اعمله من «متجري» وابعته للمراجعة.");
                    links.Add(new[] { "اعمل متجرك على «متجري»", Site + "dashboard.html#shop" });
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        static string Support(SqlConnection c) { var n = Billing.WaNumber(Billing.WhatsApp(c)); return string.IsNullOrEmpty(n) ? Site : "https://wa.me/" + n; }
        static string Links(IEnumerable<string[]> list) { return "\n" + string.Concat(list.Select(l => "\n• " + l[0] + ":\n" + l[1])); }
        static string Count(int n, string one, string two, string many) { return n <= 1 ? one : n == 2 ? two : n + " " + many; }

        static readonly string[] Days = { "الحد", "الاتنين", "التلات", "الأربع", "الخميس", "الجمعة", "السبت" };
        // «الخميس 31/12/2026» in Cairo's time
        internal static string Day(DateTime? utc)
        {
            if (!utc.HasValue) return "";
            var t = DateTime.ParseExact(ShopPromo.Local(utc.Value), "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            return Days[(int)t.DayOfWeek] + " " + t.Day + "/" + t.Month + "/" + t.Year;
        }
    }
}
