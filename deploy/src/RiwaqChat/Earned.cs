using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    // «المساعد كسّبك كام»: the money the assistant brought a store in a period, from what is already recorded.
    //  chat    = orders the assistant made in the chat («متجري» bot channels + Shopify ChatOrders placed)
    //  cart    = abandoned carts that bought after the reminder (CartReminders recovered; its Total is text, so parsed)
    //  restock = a «بلّغني لما يرجع» customer who ordered that product within 7 days of the message (phone + product match)
    //  fake    = orders the customer cancelled on the confirmation message, before shipping; saved = their shipping + return
    //           cost from «⚙️ حساب المكسب» (StatsConf), when the owner wrote it
    public static class Earned
    {
        public class Sum
        {
            public int ChatN, CartN, RestockN, FakeN;
            public decimal Chat, Cart, Restock, FakeValue, Saved;
            public decimal Total { get { return Chat + Cart + Restock + Saved; } }
            public bool Any { get { return ChatN + CartN + RestockN + FakeN > 0; } }
        }

        const int RestockDays = 7;

        public static Sum Get(SqlConnection c, int storeId, DateTime from, DateTime to)
        {
            var e = new Sum();
            Read(c, @"SELECT COUNT(*), ISNULL(SUM(Total),0) FROM dbo.ShopOrders WHERE StoreId=@s AND Channel IN ('chat','wa','msgr','ig','tg') AND Test=0
                      AND Status NOT IN ('cancelled','returned') AND CreatedAt>=@f AND CreatedAt<@t", storeId, from, to, (n, v) => { e.ChatN += n; e.Chat += v; }, shop: true);
            Read(c, @"SELECT COUNT(*), ISNULL(SUM(Total),0) FROM dbo.ChatOrders WHERE StoreId=@s AND Status='placed' AND CreatedAt>=@f AND CreatedAt<@t",
                 storeId, from, to, (n, v) => { e.ChatN += n; e.Chat += v; });
            using (var cmd = Db.Cmd(c, "SELECT Total FROM dbo.CartReminders WHERE StoreId=@s AND Status='recovered' AND SentAt IS NOT NULL AND OrderedAt>=@f AND OrderedAt<@t", "@s", storeId, "@f", from, "@t", to))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) { e.CartN++; e.Cart += Parse(r.IsDBNull(0) ? null : r.GetString(0)); }
            // one order counts once even if two waits match it
            Read(c, @"SELECT COUNT(*), ISNULL(SUM(v),0) FROM (
                        SELECT o.Id, SUM(i.Price * i.Qty) v FROM dbo.ShopOrders o JOIN dbo.ShopOrderItems i ON i.OrderId=o.Id
                        WHERE o.StoreId=@s AND o.Test=0 AND o.Status NOT IN ('cancelled','returned') AND o.CreatedAt>=@f AND o.CreatedAt<@t
                          AND EXISTS (SELECT 1 FROM dbo.RestockWaits w WHERE w.StoreId=@s AND w.Status='sent' AND w.Source='shop'
                                      AND w.ProductKey=CAST(i.ProductId AS NVARCHAR(20)) AND RIGHT(w.Phone,10)=RIGHT(o.Phone,10)
                                      AND o.CreatedAt>=w.SentAt AND o.CreatedAt<DATEADD(day," + RestockDays + @",w.SentAt))
                        GROUP BY o.Id) x", storeId, from, to, (n, v) => { e.RestockN += n; e.Restock += v; }, shop: true);
            Read(c, @"SELECT COUNT(*), ISNULL(SUM(v),0) FROM (
                        SELECT o.Id, ISNULL(SUM(l.Price * l.Qty), MAX(o.Total)) v FROM dbo.CrmOrders o JOIN dbo.CrmLines l ON l.CrmId=o.Id
                        WHERE o.StoreId=@s AND o.Source<>'shop' AND o.Status NOT IN ('cancelled','returned') AND o.OrderedAt>=@f AND o.OrderedAt<@t AND o.Phone IS NOT NULL
                          AND EXISTS (SELECT 1 FROM dbo.RestockWaits w WHERE w.StoreId=@s AND w.Status='sent' AND w.Source<>'shop'
                                      AND l.Name LIKE w.Product + '%' AND RIGHT(w.Phone,10)=RIGHT(o.Phone,10)
                                      AND o.OrderedAt>=w.SentAt AND o.OrderedAt<DATEADD(day," + RestockDays + @",w.SentAt))
                        GROUP BY o.Id) x", storeId, from, to, (n, v) => { e.RestockN += n; e.Restock += v; });
            // the customer's own «لأ» on the confirmation (AnsweredAt set; an owner's cancel leaves it empty)
            Read(c, @"SELECT COUNT(*), ISNULL(SUM(o.Total),0) FROM dbo.ShopConfirms k JOIN dbo.ShopOrders o ON o.Id=k.OrderId AND o.StoreId=k.StoreId
                      WHERE k.StoreId=@s AND k.Status='cancelled' AND k.AnsweredAt>=@f AND k.AnsweredAt<@t AND o.ShippedAt IS NULL", storeId, from, to,
                 (n, v) => { e.FakeN += n; e.FakeValue += v; }, shop: true);
            foreach (var t in new[] { new[] { "OrderConfirms", "shopify" }, new[] { "EoConfirms", "eo" }, new[] { "WooConfirms", "wc" }, new[] { "AppConfirms", null } })
                Read(c, "SELECT COUNT(*), ISNULL(SUM(o.Total),0) FROM dbo." + t[0] + @" k LEFT JOIN dbo.CrmOrders o ON o.StoreId=k.StoreId AND o.Source=" + (t[1] == null ? "k.Src" : "'" + t[1] + "'") + @" AND o.OrderId=CAST(k.OrderId AS NVARCHAR(64))
                      WHERE k.StoreId=@s AND k.Status='cancelled' AND k.AnsweredAt>=@f AND k.AnsweredAt<@t", storeId, from, to, (n, v) => { e.FakeN += n; e.FakeValue += v; });
            if (e.FakeN > 0)
                using (var cmd = Db.Cmd(c, "IF OBJECT_ID('dbo.StatsConf') IS NOT NULL SELECT ISNULL(ShipCost,0) + ISNULL(ReturnCost,0) FROM dbo.StatsConf WHERE StoreId=@s", "@s", storeId))
                {
                    var o = cmd.ExecuteScalar();
                    if (o != null && o != DBNull.Value) e.Saved = e.FakeN * Convert.ToDecimal(o);
                }
            return e;
        }

        static void Read(SqlConnection c, string sql, int storeId, DateTime from, DateTime to, Action<int, decimal> add, bool shop = false)
        {
            if (shop && !Shops.Ready) return;
            try
            {
                using (var cmd = Db.Cmd(c, sql, "@s", storeId, "@f", from, "@t", to))
                using (var r = cmd.ExecuteReader())
                    if (r.Read()) add(Convert.ToInt32(r[0]), r.IsDBNull(1) ? 0 : Convert.ToDecimal(r[1]));
            }
            catch (SqlException ex) { Log.Error(ex); }   // a table this server doesn't have yet: that part is just 0
        }

        // «1,250 ج.م» / «EGP 1250.50» -> 1250.50
        public static decimal Parse(string t)
        {
            if (string.IsNullOrEmpty(t)) return 0;
            var m = Regex.Match(t.Replace("٬", ",").Replace("٫", "."), @"\d[\d,]*(\.\d+)?");
            decimal v;
            return m.Success && decimal.TryParse(m.Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        // the weekly / daily report's lines; empty when there is nothing to say
        public static string Lines(Sum e, bool daily)
        {
            if (!e.Any) return "";
            var sb = new StringBuilder();
            if (e.Total > 0) sb.Append("💰 *المساعد كسّبك ").Append(ShopOrders.Money(e.Total)).Append("* ").Append(daily ? "امبارح" : "الأسبوع ده").Append('\n');
            else sb.Append("💰 *المساعد كسّبك كام:*\n");
            if (e.ChatN > 0) sb.Append("   🤖 ").Append(e.ChatN).Append(" أوردر من الشات: ").Append(ShopOrders.Money(e.Chat)).Append('\n');
            if (e.CartN > 0) sb.Append("   🛒 ").Append(e.CartN).Append(" سلة متروكة رجعت اشترت: ").Append(ShopOrders.Money(e.Cart)).Append('\n');
            if (e.RestockN > 0) sb.Append("   🔔 ").Append(e.RestockN).Append(" أوردر بعد «بلّغني لما يرجع»: ").Append(ShopOrders.Money(e.Restock)).Append('\n');
            if (e.FakeN > 0)
            {
                sb.Append("   🚫 ").Append(e.FakeN).Append(" أوردر وهمي اتلغى قبل الشحن");
                if (e.Saved > 0) sb.Append("، وفّر عليك شحن ومرتجع ").Append(ShopOrders.Money(e.Saved));
                else if (e.FakeValue > 0) sb.Append(" (قيمتهم ").Append(ShopOrders.Money(e.FakeValue)).Append(")");
                sb.Append('\n');
            }
            return sb.ToString();
        }

        public static Dictionary<string, object> Json(Sum e, int days)
        {
            return new Dictionary<string, object> {
                { "days", days }, { "total", e.Total },
                { "chatN", e.ChatN }, { "chat", e.Chat }, { "cartN", e.CartN }, { "cart", e.Cart },
                { "restockN", e.RestockN }, { "restock", e.Restock },
                { "fakeN", e.FakeN }, { "fakeValue", e.FakeValue }, { "saved", e.Saved } };
        }
    }

    // GET api/earned.ashx?days=7|30 -> the owner's own sums
    public class EarnedHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        public override Task ProcessRequestAsync(HttpContext ctx)
        {
            var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return Task.CompletedTask; }
            try
            {
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return Task.CompletedTask; }
                    int days; if (!int.TryParse(ctx.Request.QueryString["days"], out days) || (days != 7 && days != 30)) days = 30;
                    var to = DateTime.UtcNow;
                    Web.Json(res, 200, Earned.Json(Earned.Get(c, s.Id, to.AddDays(-days), to), days));
                }
            }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
            return Task.CompletedTask;
        }
    }
}
