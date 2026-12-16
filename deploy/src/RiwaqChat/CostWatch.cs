// «تكلفة Claude عدّت رصيد الباقة» (the user, 2026-12-10). Since 2cb6675 a plan counts replies (the number on its card), whatever each
// reply costs; the plan's Claude budget (Plans.UsdBudget, e.g. 5$ on «الاحترافية») is now the admin's to watch, not a wall the merchant
// hits. When a store's replies this month have cost more than its plan's units (+ top-ups), the admin hears it once a month on
// Sellybot's WhatsApp, with the numbers to see who is expensive and why; «💰 المكسب والتكلفة» has the whole picture.
// The merchant sees nothing of this. The trial is left out (500 replies, its own limit), and so are the admin's stores.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace RiwaqChat
{
    public static class CostWatch
    {
        const string Schema = @"
IF OBJECT_ID('dbo.CostAlerts') IS NULL
  CREATE TABLE dbo.CostAlerts(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Month CHAR(7) NOT NULL,
    Units BIGINT NOT NULL, Limit BIGINT NOT NULL, Messages INT NOT NULL, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY (StoreId, Month));";
        static bool ready;

        // from the jobs' round (Jobs.cs): one cheap query; a store already told this month isn't looked at again
        public static async Task Run(SqlConnection c, CancellationToken ct)
        {
            if (!ready) { using (var cmd = Db.Cmd(c, Schema)) cmd.ExecuteNonQuery(); ready = true; }
            foreach (var x in Over(c))
            {
                if (ct.IsCancellationRequested) return;
                using (var cmd = Db.Cmd(c, "IF NOT EXISTS (SELECT 1 FROM dbo.CostAlerts WHERE StoreId=@s AND Month=@m) INSERT INTO dbo.CostAlerts(StoreId, Month, Units, Limit, Messages) VALUES (@s, @m, @u, @l, @n)",
                    "@s", x.Store.Id, "@m", Db.Month, "@u", x.Units, "@l", x.Limit, "@n", x.Messages))
                    if (cmd.ExecuteNonQuery() != 1) continue;   // told already this month
                try { await WaBridge.ToAdmin(Text(c, x), "cost-" + x.Store.Id + "-" + Db.Month); } catch (Exception ex) { Log.Error(ex); }
            }
        }

        public class Row { public StoreInfo Store; public long Units, Limit; public int Messages, MsgLimit; }

        // plan stores whose replies this month (since the plan started, Db.PlanUsage) cost more than the plan's units + top-ups
        public static List<Row> Over(SqlConnection c)
        {
            if (!ready) { using (var cmd = Db.Cmd(c, Schema)) cmd.ExecuteNonQuery(); ready = true; }
            var ids = new List<int>();
            using (var cmd = Db.Cmd(c, @"SELECT s.Id FROM dbo.Stores s JOIN dbo.UsageMonthly u ON u.StoreId = s.Id AND u.Month = @m
LEFT JOIN dbo.CostAlerts a ON a.StoreId = s.Id AND a.Month = @m
WHERE a.StoreId IS NULL AND s.IsAdmin = 0 AND s.PlanId IS NOT NULL AND s.PlanEndsAt > SYSUTCDATETIME() AND u.InputTokens + u.CacheWriteTokens * 1.25 + u.CacheReadTokens * 0.1 + u.OutputTokens * 5 > CASE WHEN s.PoolFrom IS NULL THEN s.MonthlyTokenLimit ELSE 0 END", "@m", Db.Month))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
            var list = new List<Row>();
            foreach (var id in ids)
            {
                var s = Db.StoreById(c, id); if (s == null) continue;
                var u = Db.PlanUsage(c, id); long lim = Billing.TotalLimit(c, s);
                if (lim <= 0 || u.Weighted <= lim) continue;
                list.Add(new Row { Store = s, Units = u.Weighted, Limit = lim, Messages = u.Messages, MsgLimit = Billing.PlanMsgLimit(c, s) });
            }
            return list;
        }

        static string Text(SqlConnection c, Row x)
        {
            var rate = Billing.UsdRate(c);
            decimal usd = Billing.UsdForUnits(x.Units), budget = Billing.UsdForUnits(x.Limit);
            long per = x.Messages > 0 ? x.Units / x.Messages : 0;
            Func<decimal, string> d = v => v.ToString("0.##", CultureInfo.InvariantCulture);
            return "💸 *تكلفة Claude عدّت رصيد الباقة*\n" +
                   "متجر *" + x.Store.Name + "* (" + x.Store.Slug + ") على باقة «" + (x.Store.PlanName ?? "") + "»\n" +
                   "• اتكلّف " + (x.Store.PoolFrom.HasValue ? "من أول الباقة " : "الشهر ده ") + d(usd) + "$ (≈ " + Math.Round(usd * rate) + " ج) من رصيد " + d(budget) + "$\n" +
                   "• في " + x.Messages + " رد من " + x.MsgLimit + " في باقته، يعني حوالي " + per + " وحدة للرد\n" +
                   "التاجر مش بيشوف حاجة ولا المساعد بيقف: الباقة بتتعد بالردود. التفاصيل في «💰 المكسب والتكلفة»:\nhttps://sellybot.online/admin.html#money";
        }
    }
}
