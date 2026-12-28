// «المجانية» (the user, 2026-12-01): a new account from the website no longer starts its free trial at sign-up. It sees the plans
// first («باقتي»; every other page is closed, PlanLock) and starts the trial itself by picking «المجانية»: FreeDays (7) days with
// every feature and up to FreeMessages (500) replies, once per store. That moment goes to Meta as StartTrial + a Subscribe at 0 (since 2026-12-02) (SellyAds.TrialNow from
// the server, and pixel.js from the page with the same event id), the ad's sign of a merchant who really wants to try.
// Stores.TrialAt = when the trial started (Billing.TrialEnds counts from it). Every way a store is made sets it at once (the column's
// default): the phone app, the WhatsApp sign-up, the admin, a demo. Only the web sign-up (the dashboard and the site chat) clears it
// (AccountHandlers). Stores made before keep the trial they had since sign-up (the trial-on-free-plan migration: TrialAt = CreatedAt).
// A merchant's second store (ParentId) has no trial at all (ShopBrands.cs), so no «المجانية» either.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Web;

namespace RiwaqChat
{
    public static class FreeTrial
    {
        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"IF COL_LENGTH('dbo.Stores', 'TrialAt') IS NULL
  ALTER TABLE dbo.Stores ADD TrialAt DATETIME2 NULL CONSTRAINT DF_Stores_TrialAt DEFAULT SYSUTCDATETIME();
-- «⏳ زوّد أيام التجربة» (the admin, 2026-12-12): when the trial ends instead of TrialAt + its days (Billing.TrialEnds); null = as usual
IF COL_LENGTH('dbo.Stores', 'TrialEndsAt') IS NULL ALTER TABLE dbo.Stores ADD TrialEndsAt DATETIME2 NULL;
-- the trial's days count from the first channel link (the user, 2026-12-27); null = still waiting for it (Billing.TrialClock)
IF COL_LENGTH('dbo.Stores', 'TrialClockAt') IS NULL ALTER TABLE dbo.Stores ADD TrialClockAt DATETIME2 NULL;", c)) cmd.ExecuteNonQuery();
            // a batch of its own: the column above is new in this run
            using (var cmd = new SqlCommand(@"IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'trial-on-free-plan')
BEGIN
  UPDATE dbo.Stores SET TrialAt = CreatedAt WHERE TrialAt IS NULL OR TrialAt > CreatedAt;
  INSERT INTO dbo.Migrations(Name) VALUES ('trial-on-free-plan');
END", c)) cmd.ExecuteNonQuery();
            // every trial that started before keeps counting from its start, as it was promised
            using (var cmd = new SqlCommand(@"IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'trial-clock-on-link')
BEGIN
  UPDATE dbo.Stores SET TrialClockAt = TrialAt WHERE TrialAt IS NOT NULL AND TrialClockAt IS NULL;
  INSERT INTO dbo.Migrations(Name) VALUES ('trial-clock-on-link');
END", c)) cmd.ExecuteNonQuery();
        }

        // The ads person, 2026-12-27 («ناس كتير بتسجل وما بتربطش، والتجربة بتخلص عليهم قبل ما يشوفوا البوت شغال»; the user chose «أول قناة»):
        // the trial's days start counting at the first WhatsApp / Messenger / Instagram / Telegram link (MerchantHello.Fire), not at «المجانية».
        // Until then the trial doesn't end (its 500 messages still do); with no link at all its days start by themselves TrialWaitDays after
        // it began (Billing.TrialClock). Once per store: a later link, or a link after that wait, changes nothing. true = it started now.
        public static bool Clock(SqlConnection c, int storeId)
        {
            // a merchant's second store linking first starts the main store's days: they share one trial (ShopBrands.Ride)
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET TrialClockAt=SYSUTCDATETIME() WHERE Id=(SELECT ISNULL(ParentId, Id) FROM dbo.Stores WHERE Id=@s) AND TrialClockAt IS NULL AND TrialAt IS NOT NULL AND TrialEndsAt IS NULL
  AND PlanId IS NULL AND ParentId IS NULL AND IsAdmin=0 AND DATEADD(DAY, @w, TrialAt) > SYSUTCDATETIME()", "@s", storeId, "@w", Billing.TrialWaitDays(c)))
                return cmd.ExecuteNonQuery() > 0;
        }
        // the words for a trial whose days haven't started yet
        public const string ClockWords = "من أول ما تربط واتساب أو ماسنجر أو إنستجرام أو تيليجرام";

        // the web sign-up: the trial waits for «المجانية»
        public static void Wait(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET TrialAt=NULL WHERE Id=@s AND PlanId IS NULL", "@s", storeId)) cmd.ExecuteNonQuery();
        }

        // Why this store can't take «المجانية» now (null = it can)
        public static string Cant(StoreInfo s)
        {
            if (s == null) return "مش مسجّل دخول.";
            if (s.IsAdmin) return "حساب الإدارة مش محتاج تجربة.";
            if (s.PlanId.HasValue) return "عندك باقة بالفعل، فمش محتاج التجربة المجانية.";
            if (s.ParentId.HasValue) return "المتجر ده ماشي على تجربة وباقة متجرك الأساسي، فمش محتاج تجربة لوحده.";
            if (s.TrialAt.HasValue) return "خدت التجربة المجانية قبل كده، وهي مرة واحدة لكل متجر.";
            return null;
        }

        // the phone app's sign-in (no plans there, no pixel): the trial starts with nothing sent to Meta
        public static void StartQuiet(SqlConnection c, int storeId)
        {
            int n; using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET TrialAt=SYSUTCDATETIME() WHERE Id=@s AND TrialAt IS NULL AND PlanId IS NULL AND ParentId IS NULL AND IsAdmin=0", "@s", storeId)) n = cmd.ExecuteNonQuery();
            if (n > 0) PlanTell.TrialStarted(c, storeId);   // «تجربتك المجانية بدأت» on WhatsApp and the phone
        }

        // (2026-12-02 to 12-03 the landing page's «ابدأ مجانًا» started the trial with the sign-up, StartWithSignup. The user took it back:
        // «دول مايشغلوش التجربة المجانية… بس يوصّلوه لصفحة التسجيل، بعدها رسالة الترحيب، بعدها يختار الباقة، بعدها رسالة تفعيل المجانية».)

        // POST api/plans.ashx?action=trial: starts it now (once), tells Meta, and answers with the owner's account as it is now
        public static void Start(HttpContext ctx, SqlConnection c, HttpResponse res)
        {
            var s = Me.Require(ctx, c);
            if (s == null) { Web.Error(res, 401, "not_logged_in", "سجّل دخول الأول، وبعدين اختار «المجانية»."); return; }
            var why = Cant(s);
            if (why != null) { Web.Error(res, 409, "trial_taken", why); return; }
            int n;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET TrialAt=SYSUTCDATETIME() WHERE Id=@s AND TrialAt IS NULL AND PlanId IS NULL AND ParentId IS NULL AND IsAdmin=0", "@s", s.Id)) n = cmd.ExecuteNonQuery();
            if (n == 0) { Web.Error(res, 409, "trial_taken", "خدت التجربة المجانية قبل كده، وهي مرة واحدة لكل متجر."); return; }
            if (!AdminAuth.Current(ctx).HasValue) SellyAds.TrialNow(c, ctx.Request, s.Id);
            PlanTell.TrialStarted(c, s.Id);   // «تجربتك المجانية بدأت» on WhatsApp and the phone (PlanTell)   // not when the admin opened the account (store-login)
            s = Db.StoreById(c, s.Id);
            var ends = Billing.TrialEnds(c, s);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "ends", ends.ToString("o") }, { "days", Billing.TrialDays(c, DateTime.SpecifyKind(s.CreatedAt, DateTimeKind.Utc)) },
                { "messages", Billing.FreeMessages(c) }, { "me", Me.Describe(c, s) } });
        }
    }
}
