// «متجري» ببلاش أول شهر (the user, 2026-12-01): a store on a plan gets RentGiftDays (30) of its rented store's rent for free, once per store
// (dbo.RentGifts). Which plan: AppSettings RentGiftPlan, "all" = every plan (the user, the same day: «أي باقة، أول شهر بس»; the first
// version was «الاقتصادية» only, a plan id), else that one plan's id.
// The month starts the day the store opens (the admin's first approval, ShopRent.OpenFree: it takes the two free days' place), or, when
// the store is already open, it goes on the end of the rent or free days still running. After it the rent is paid as usual.
// Given from: the plan's payment (Billing.AfterPlanPayment), the store's first opening, and the owner opening «متجري» (ShopRent.Json),
// so a store that was already on the plan gets it too. It's a 'shop' payment row of 0 EGP (PaymentMethod 'gift'), so «باقتي» lists it.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;

namespace RiwaqChat
{
    public static class RentGift
    {
        const string Schema = @"
IF OBJECT_ID('dbo.RentGifts') IS NULL
  CREATE TABLE dbo.RentGifts(StoreId INT NOT NULL PRIMARY KEY, PlanId INT NOT NULL, Days INT NOT NULL, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), SubscriptionId INT NULL);
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'rent-gift-economy')
BEGIN
  -- through sp_executesql: on a new database Plans.IncludesWa is made in the same first run
  EXEC sp_executesql N'
    DECLARE @p INT = (SELECT TOP 1 Id FROM dbo.Plans WHERE IncludesWa = 1 AND IsDeleted = 0 ORDER BY SortOrder, PriceEgp);
    IF @p IS NOT NULL
    BEGIN
      MERGE dbo.AppSettings AS t USING (VALUES (N''RentGiftPlan'', CAST(@p AS NVARCHAR(20))), (N''RentGiftDays'', N''30'')) AS x([Key], [Value]) ON t.[Key] = x.[Key]
        WHEN MATCHED THEN UPDATE SET [Value] = x.[Value]
        WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (x.[Key], x.[Value]);
      UPDATE dbo.Plans SET Features = ISNULL(Features + NCHAR(10), N'''') + N''🎁 «متجري» ببلاش أول شهر''
        WHERE Id = @p AND (Features IS NULL OR Features NOT LIKE N''%«متجري» ببلاش%'');
    END';
  INSERT INTO dbo.Migrations(Name) VALUES ('rent-gift-economy');
END
-- the line again where rent-gift-economy skipped it: its check took «تحليلات متجري» for it (the live plan, 2026-12-01)
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'rent-gift-feature')
BEGIN
  DECLARE @gp INT = TRY_CAST((SELECT [Value] FROM dbo.AppSettings WHERE [Key] = N'RentGiftPlan') AS INT);
  IF @gp IS NOT NULL
    UPDATE dbo.Plans SET Features = ISNULL(Features + NCHAR(10), N'') + N'🎁 «متجري» ببلاش أول شهر'
      WHERE Id = @gp AND (Features IS NULL OR Features NOT LIKE N'%«متجري» ببلاش%');
  INSERT INTO dbo.Migrations(Name) VALUES ('rent-gift-feature');
END
-- every plan, not only «الاقتصادية» (the user, later on 2026-12-01): the setting and the line on every plan's card
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'rent-gift-all-plans')
BEGIN
  MERGE dbo.AppSettings AS t USING (VALUES (N'RentGiftPlan', N'all')) AS x([Key], [Value]) ON t.[Key] = x.[Key]
    WHEN MATCHED THEN UPDATE SET [Value] = x.[Value]
    WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (x.[Key], x.[Value]);
  IF NOT EXISTS (SELECT 1 FROM dbo.AppSettings WHERE [Key] = N'RentGiftDays') INSERT INTO dbo.AppSettings([Key], [Value]) VALUES (N'RentGiftDays', N'30');
  UPDATE dbo.Plans SET Features = ISNULL(Features + NCHAR(10), N'') + N'🎁 «متجري» ببلاش أول شهر'
    WHERE IsDeleted = 0 AND (Features IS NULL OR Features NOT LIKE N'%«متجري» ببلاش%');
  INSERT INTO dbo.Migrations(Name) VALUES ('rent-gift-all-plans');
END";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public static int PlanId(SqlConnection c) { int v; return int.TryParse(Billing.Get(c, "RentGiftPlan") ?? "", out v) && v > 0 ? v : 0; }
        public static bool AllPlans(SqlConnection c) { return (Billing.Get(c, "RentGiftPlan") ?? "").Trim() == "all"; }
        public static int Days(SqlConnection c) { int v; return int.TryParse(Billing.Get(c, "RentGiftDays") ?? "", out v) && v > 0 && v <= 400 ? v : 30; }

        public static bool Given(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.RentGifts WHERE StoreId=@s", "@s", storeId)) return (int)cmd.ExecuteScalar() > 0;
        }
        // on a plan that has it right now (any plan, or the one) and never had it
        public static bool Due(SqlConnection c, StoreInfo s)
        {
            // a merchant's second store: the plan is the main store's (ShopBrands.Ride), and its gift month went to the main store
            if (!Shops.Ready || s == null || s.IsAdmin || s.ParentId.HasValue || !s.PlanId.HasValue || Billing.Expired(s)) return false;
            int p = PlanId(c); return (AllPlans(c) || (p > 0 && s.PlanId.Value == p)) && !Given(c, s.Id);
        }

        // Gives the month now (the store is open, or opening this moment): the rent's new end, or null when it was given before.
        public static DateTime? Give(SqlConnection c, StoreInfo s)
        {
            int days = Days(c), plan = s.PlanId ?? PlanId(c);
            using (var cmd = Db.Cmd(c, "IF NOT EXISTS (SELECT 1 FROM dbo.RentGifts WHERE StoreId=@s) INSERT INTO dbo.RentGifts(StoreId, PlanId, Days) VALUES (@s, @p, @d)", "@s", s.Id, "@p", plan, "@d", days))
            {
                try { if (cmd.ExecuteNonQuery() <= 0) return null; }
                catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601) { return null; }   // the same moment from another request
            }
            int sub; var end = ShopRent.Gift(c, s, days, "🎁 هدية باقة «" + (s.PlanName ?? "") + "»: أول " + days + " يوم من «متجري» ببلاش", out sub);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.RentGifts SET SubscriptionId=@sub WHERE StoreId=@s", "@sub", sub, "@s", s.Id)) cmd.ExecuteNonQuery();
            try
            {
                var sh = Shops.ByStore(c, s.Id);
                StoreEvents.FromWa(c, s.Id, "plan", "🎁 *«متجري» ببلاش لحد " + ShopRent.When(end) + "*\nده هدية اشتراكك في باقة «" + (s.PlanName ?? "") + "». بعدها بتدفع إيجار المتجر عشان يفضل مفتوح لزباينك." + (sh != null ? "\n" + sh.Url : ""),
                    "/m/shop", "sb-shop-gift-" + s.Id);
            }
            catch (Exception ex) { Log.Error(ex); }
            return end;
        }

        // the store opened before (or is open): give it now. A store that never opened waits for its first opening (ShopRent.OpenFree).
        public static bool Try(SqlConnection c, StoreInfo s)
        {
            try
            {
                if (s == null) return false;
                s = Db.StoreById(c, s.Id);   // fresh: the plan may have just changed
                if (!Due(c, s)) return false;
                var sh = Shops.ByStore(c, s.Id);
                if (sh == null || !(sh.FreeUntil.HasValue || sh.Status == "live")) return false;
                return Give(c, s).HasValue;
            }
            catch (Exception ex) { Log.Error(ex); return false; }
        }

        // for «متجري»'s rent card: waiting = on the plan, the month starts when the store opens · given = when it was given and the rent
        // it made · offer = not on the plan and never had it (the plan's name, so the card can say it)
        public static Dictionary<string, object> Json(SqlConnection c, StoreInfo s)
        {
            int plan = PlanId(c); bool all = AllPlans(c);
            // a merchant's second store: never its own gift (Due), so «باقتي» doesn't offer it there
            if ((plan == 0 && !all) || s == null || s.IsAdmin || s.ParentId.HasValue) return null;
            var d = new Dictionary<string, object> { { "days", Days(c) } };
            // given: with the plan it came with ("" when that plan is gone)
            using (var cmd = Db.Cmd(c, "SELECT g.At, sub.EndsAt, p.Name FROM dbo.RentGifts g LEFT JOIN dbo.Subscriptions sub ON sub.Id = g.SubscriptionId LEFT JOIN dbo.Plans p ON p.Id = g.PlanId WHERE g.StoreId=@s", "@s", s.Id))
            using (var r = cmd.ExecuteReader())
                if (r.Read()) { d["state"] = "given"; d["at"] = Billing.Iso(r[0]); d["until"] = Billing.Iso(r[1]); d["plan"] = r[2] as string ?? ""; return d; }
            // every plan: waiting = the store's own plan; offer = "" (any plan, the cards say so)
            if (all) { bool due = Due(c, s); d["plan"] = due ? s.PlanName ?? "" : ""; d["any"] = true; d["state"] = due ? "waiting" : "offer"; return d; }
            var p = Billing.Plan(c, plan);
            if (p == null || !p.IsActive) return null;
            d["plan"] = p.Name;
            d["state"] = Due(c, s) ? "waiting" : "offer";
            return d;
        }
    }
}
