// «📊 تحليلات متجري» (2026-11-29, the user): the store's numbers in one page, whatever it sells on («متجري», Shopify, EasyOrders, an
// Excel file, orders logged by hand). Dashboard tab «stats» (site/stats.js), the app's /m/stats, api/stats.ashx.
//
// Everything is read from dbo.CrmOrders («زبايني» keeps one row per order from every source) plus the products of each order:
//   - «متجري»: dbo.ShopOrderItems (price, cost, what came back), and the order's channel (the site, the chat, WhatsApp...);
//   - Shopify / EasyOrders: dbo.CrmLines, written here when an order comes in (Crm.Upsert passes OrderIn.Lines);
//   - older orders and Excel / by hand: the order's «Items» text ("قميص × 2، شنطة"), its total split by quantity (approximate).
//
// Two plan gates: "stats" (every plan: the numbers, the charts, the best products and customers) and "statsplus" (from «المتقدمة»,
// the user can move it: profit or loss, cities, hours and days, slow and returned products, custom dates, the tips, Excel).
// Profit is honest: what isn't known (a product's cost, what shipping costs) is said, and the figure is marked as estimated.
// Money is the store's main currency only (the one most of its orders are in). One answer per store and period is kept 5 minutes.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using X = DocumentFormat.OpenXml.Spreadsheet;

namespace RiwaqChat
{
    public static class Stats
    {
        public const string Feature = "stats", PlusFeature = "statsplus";
        public const int MaxDays = 1100;   // a custom period: about 3 years at most

        // CrmLines: an order's products as Shopify / EasyOrders sent them (no name or number of the customer in here).
        // StatsConf: what the owner told us about costs. StatsCosts: a product's cost, for products that aren't in «متجري».
        const string Schema = @"
IF OBJECT_ID('dbo.CrmLines') IS NULL
BEGIN
  CREATE TABLE dbo.CrmLines(Id BIGINT IDENTITY(1,1) PRIMARY KEY, CrmId BIGINT NOT NULL REFERENCES dbo.CrmOrders(Id) ON DELETE CASCADE, StoreId INT NOT NULL,
    Name NVARCHAR(150) NOT NULL, Sku NVARCHAR(60) NULL, Qty INT NOT NULL, Price DECIMAL(12,2) NULL);
  CREATE INDEX IX_CrmLines_Order ON dbo.CrmLines(CrmId);
END
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_CrmOrders_At' AND object_id = OBJECT_ID('dbo.CrmOrders'))
  CREATE INDEX IX_CrmOrders_At ON dbo.CrmOrders(StoreId, OrderedAt) INCLUDE (Source, Status, Total, Currency, Phone);
IF OBJECT_ID('dbo.StatsConf') IS NULL
  CREATE TABLE dbo.StatsConf(StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Margin DECIMAL(5,2) NULL, ShipCost DECIMAL(10,2) NULL, ReturnCost DECIMAL(10,2) NULL, Monthly DECIMAL(12,2) NULL, UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.StatsCosts') IS NULL
  CREATE TABLE dbo.StatsCosts(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, NameKey NVARCHAR(150) NOT NULL, Name NVARCHAR(150) NOT NULL,
    Cost DECIMAL(12,2) NOT NULL, UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY(StoreId, NameKey));
-- the owner's sales goal for a month, one per page: '' = every source («📊 تحليلات متجري»), 'shopify', 'eo' (their pages' «📊 التحليلات»)
IF OBJECT_ID('dbo.StatsGoals') IS NULL
  CREATE TABLE dbo.StatsGoals(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Src NVARCHAR(10) NOT NULL, Goal DECIMAL(14,2) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY(StoreId, Src));
-- once: the full analytics from «المتقدمة» (the super admin can change it), and a line on the plans' cards
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'stats')
BEGIN
  DECLARE @advPlan INT = (SELECT TOP 1 Id FROM dbo.Plans WHERE Name = N'المتقدمة' AND IsDeleted = 0 ORDER BY Id);
  IF @advPlan IS NOT NULL
    MERGE dbo.AppSettings AS t USING (VALUES (N'MinPlan_statsplus')) AS x([Key]) ON t.[Key] = x.[Key]
      WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (x.[Key], CAST(@advPlan AS NVARCHAR(20)));
  UPDATE dbo.Plans SET Features = ISNULL(Features + NCHAR(10), N'') + N'«تحليلات متجري»: مبيعاتك وأحسن منتجاتك وزباينك'
    WHERE IsDeleted = 0 AND (Features IS NULL OR (Features NOT LIKE N'%«تحليلات متجري»%' AND Features NOT LIKE N'%كل مميزات%'));
  INSERT INTO dbo.Migrations(Name) VALUES('stats');
END";

        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) { cmd.CommandTimeout = 120; cmd.ExecuteNonQuery(); } }

        // ---------- an order's products in (Shopify / EasyOrders) ----------
        public class Line { public string Name, Sku; public int Qty; public decimal? Price; }

        public static void SaveLines(SqlConnection c, int storeId, string source, string orderId, List<Line> lines)
        {
            try
            {
                lines = (lines ?? new List<Line>()).Where(l => l != null && !string.IsNullOrWhiteSpace(l.Name) && l.Qty > 0).Take(30).ToList();
                if (lines.Count == 0) return;
                var sql = new System.Text.StringBuilder("DECLARE @id BIGINT = (SELECT Id FROM dbo.CrmOrders WHERE StoreId=@s AND Source=@src AND OrderId=@o);\nIF @id IS NOT NULL BEGIN DELETE FROM dbo.CrmLines WHERE CrmId=@id; INSERT INTO dbo.CrmLines(CrmId, StoreId, Name, Sku, Qty, Price) VALUES ");
                var args = new List<object> { "@s", storeId, "@src", source, "@o", orderId.Length > 64 ? orderId.Substring(0, 64) : orderId };
                for (int i = 0; i < lines.Count; i++)
                {
                    var l = lines[i];
                    sql.Append(i == 0 ? "" : ",").Append("(@id, @s, @n" + i + ", @k" + i + ", @q" + i + ", @p" + i + ")");
                    string n = l.Name.Trim(), k = string.IsNullOrWhiteSpace(l.Sku) ? null : l.Sku.Trim();
                    args.AddRange(new object[] { "@n" + i, n.Length > 150 ? n.Substring(0, 150) : n, "@k" + i, k == null ? (object)DBNull.Value : (k.Length > 60 ? k.Substring(0, 60) : k),
                        "@q" + i, Math.Min(l.Qty, 100000), "@p" + i, l.Price.HasValue && l.Price.Value >= 0 && l.Price.Value < 10000000 ? (object)l.Price.Value : DBNull.Value });
                }
                sql.Append("; END");
                using (var cmd = Db.Cmd(c, sql.ToString(), args.ToArray())) cmd.ExecuteNonQuery();
            }
            catch (Exception ex) { Log.Error(ex); }   // never lose the order over its products
        }

        // ---------- the owner's costs ----------
        public class Conf { public decimal? Margin, ShipCost, ReturnCost, Monthly; }

        public static Conf ConfOf(SqlConnection c, int storeId)
        {
            var f = new Conf();
            using (var cmd = Db.Cmd(c, "SELECT Margin, ShipCost, ReturnCost, Monthly FROM dbo.StatsConf WHERE StoreId=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                if (r.Read()) { f.Margin = r[0] as decimal?; f.ShipCost = r[1] as decimal?; f.ReturnCost = r[2] as decimal?; f.Monthly = r[3] as decimal?; }
            return f;
        }

        public static void SaveConf(SqlConnection c, int storeId, Conf f)
        {
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.StatsConf SET Margin=@m, ShipCost=@sh, ReturnCost=@re, Monthly=@mo, UpdatedAt=SYSUTCDATETIME() WHERE StoreId=@s;
                IF @@ROWCOUNT = 0 INSERT INTO dbo.StatsConf(StoreId, Margin, ShipCost, ReturnCost, Monthly) VALUES(@s, @m, @sh, @re, @mo);", "@s", storeId,
                "@m", (object)f.Margin ?? DBNull.Value, "@sh", (object)f.ShipCost ?? DBNull.Value, "@re", (object)f.ReturnCost ?? DBNull.Value, "@mo", (object)f.Monthly ?? DBNull.Value)) cmd.ExecuteNonQuery();
            Forget(storeId);
        }

        public static void SaveCost(SqlConnection c, int storeId, string name, decimal? cost)
        {
            string key = Key(name); name = (name ?? "").Trim(); if (name.Length > 150) name = name.Substring(0, 150);
            if (key.Length == 0) return;
            if (cost.HasValue)
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.StatsCosts SET Cost=@c, Name=@n, UpdatedAt=SYSUTCDATETIME() WHERE StoreId=@s AND NameKey=@k;
                    IF @@ROWCOUNT = 0 INSERT INTO dbo.StatsCosts(StoreId, NameKey, Name, Cost) VALUES(@s, @k, @n, @c);", "@s", storeId, "@k", key, "@n", name, "@c", cost.Value)) cmd.ExecuteNonQuery();
            else using (var cmd = Db.Cmd(c, "DELETE FROM dbo.StatsCosts WHERE StoreId=@s AND NameKey=@k", "@s", storeId, "@k", key)) cmd.ExecuteNonQuery();
            Forget(storeId);
        }

        public static decimal? GoalOf(SqlConnection c, int storeId, string src)
        {
            using (var cmd = Db.Cmd(c, "SELECT Goal FROM dbo.StatsGoals WHERE StoreId=@s AND Src=@src", "@s", storeId, "@src", src ?? ""))
            { var v = cmd.ExecuteScalar(); return v is decimal ? (decimal?)v : null; }
        }

        public static void SaveGoal(SqlConnection c, int storeId, string src, decimal? goal)
        {
            if (goal.HasValue && goal.Value > 0)
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.StatsGoals SET Goal=@g, UpdatedAt=SYSUTCDATETIME() WHERE StoreId=@s AND Src=@src;
                    IF @@ROWCOUNT = 0 INSERT INTO dbo.StatsGoals(StoreId, Src, Goal) VALUES(@s, @src, @g);", "@s", storeId, "@src", src ?? "", "@g", goal.Value)) cmd.ExecuteNonQuery();
            else using (var cmd = Db.Cmd(c, "DELETE FROM dbo.StatsGoals WHERE StoreId=@s AND Src=@src", "@s", storeId, "@src", src ?? "")) cmd.ExecuteNonQuery();
            Forget(storeId);
        }

        static Dictionary<string, decimal> Costs(SqlConnection c, int storeId)
        {
            var d = new Dictionary<string, decimal>();
            using (var cmd = Db.Cmd(c, "SELECT NameKey, Cost FROM dbo.StatsCosts WHERE StoreId=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader()) while (r.Read()) d[(string)r[0]] = (decimal)r[1];
            return d;
        }

        // ---------- the rows ----------
        class Row
        {
            public long Id; public string Src, Ch, OrderId, Phone, Name, City, Items, Status, Cur; public decimal Total; public DateTime At; public bool NoTime;
            public List<Item> Lines;
            public bool Live { get { return Status == "open" || Status == "shipped" || Status == "delivered"; } }
        }
        class Item { public string Key, Name; public int Qty, Back; public decimal Sales; public decimal? Cost; public int ProductId; public bool Guess; }

        static readonly TimeZoneInfo Zone = FindZone();
        static TimeZoneInfo FindZone() { foreach (var id in new[] { "Egypt Standard Time", "Africa/Cairo" }) try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { } return TimeZoneInfo.CreateCustomTimeZone("Cairo", TimeSpan.FromHours(2), "Cairo", "Cairo"); }
        public static DateTime Local(DateTime utc) { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone); }
        public static DateTime Utc(DateTime local) { return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone); }
        public static DateTime Today { get { return Local(DateTime.UtcNow).Date; } }

        // a product's name as a key: the same product under small differences in writing is one product
        public static string Key(string name)
        {
            var t = (name ?? "").Trim();
            t = Regex.Replace(t, @"\s*\([^)]*\)\s*$", "");   // EasyOrders' "(المقاس M)"
            t = Crm.Fold(t);
            t = Regex.Replace(t, @"\s+", " ").Trim();
            return t.Length > 150 ? t.Substring(0, 150) : t;
        }

        static readonly Regex TimesRx = new Regex(@"\s*(?:×|x|X|\*)\s*(\d{1,4})\s*$", RegexOptions.Compiled);

        // the «Items» text of an order that has no product rows: "قميص × 2، شنطة" → the products, the total split by quantity
        static List<Item> Guess(Row o)
        {
            var list = new List<Item>();
            if (string.IsNullOrWhiteSpace(o.Items)) return list;
            foreach (var part in o.Items.Split(new[] { "، ", "," , "\n", "؛", " + " }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = part.Trim(); if (p.Length < 2 || p == "…") continue;
                int q = 1; var m = TimesRx.Match(p);
                if (m.Success) { q = Math.Max(1, int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)); p = p.Substring(0, m.Index).Trim(); }
                var k = Key(p); if (k.Length == 0) continue;
                list.Add(new Item { Key = k, Name = Regex.Replace(p, @"\s*\([^)]*\)\s*$", ""), Qty = q, Guess = true });
            }
            int all = list.Sum(i => i.Qty);
            foreach (var i in list) i.Sales = all > 0 ? Math.Round(o.Total * i.Qty / all, 2) : 0;
            return list;
        }

        class Data
        {
            public List<Row> Rows = new List<Row>();
            public Dictionary<string, DateTime> First = new Dictionary<string, DateTime>();   // a customer's first order ever (not cancelled)
            public string Cur = "ج.م"; public int OtherCur;
            public List<Tuple<DateTime, DateTime, decimal>> Subs = new List<Tuple<DateTime, DateTime, decimal>>();   // what the store paid Sellybot (from, to, EGP)
            public List<Dictionary<string, object>> ShopIdle;   // «متجري»'s products: in stock, sold nothing (with their views)
            public Dictionary<string, decimal> ShopCost = new Dictionary<string, decimal>();   // «متجري»'s cost of a product, by name: the same product sold on Shopify / EasyOrders
            public DateTime? FirstEver;   // the store's first order (a period before it isn't a fair comparison)
            public bool HasShop;
        }

        static List<Row> Rows(SqlConnection c, int storeId, DateTime fromUtc, DateTime toUtc)
        {
            var rows = new List<Row>();
            using (var cmd = Db.Cmd(c, @"SELECT o.Id, o.Source, o.OrderId, o.Phone, o.Customer, o.City, o.Total, o.Currency, o.Items, o.Status, o.OrderedAt, so.Channel
                FROM dbo.CrmOrders o LEFT JOIN dbo.ShopOrders so ON o.Source='shop' AND so.StoreId=o.StoreId AND CAST(so.Id AS NVARCHAR(64))=o.OrderId
                WHERE o.StoreId=@s AND o.OrderedAt>=@f AND o.OrderedAt<@t AND (so.Test IS NULL OR so.Test=0)", "@s", storeId, "@f", fromUtc, "@t", toUtc))
            {
                cmd.CommandTimeout = 60;
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        var at = (DateTime)r["OrderedAt"]; string src = (string)r["Source"];
                        rows.Add(new Row
                        {
                            Id = (long)r["Id"], Src = src, Ch = r["Channel"] as string, OrderId = (string)r["OrderId"], Phone = r["Phone"] as string, Name = r["Customer"] as string,
                            City = r["City"] as string, Items = r["Items"] as string, Status = (string)r["Status"], Cur = r["Currency"] as string,
                            Total = r["Total"] as decimal? ?? 0, At = Local(at), NoTime = (src == "excel" || src == "hand") && at.TimeOfDay == TimeSpan.Zero
                        });
                    }
            }
            return rows;
        }

        static Data Read(SqlConnection c, StoreInfo s, DateTime fromUtc, DateTime toUtc, DateTime linesFromUtc, DateTime periodFrom, DateTime periodTo)
        {
            var d = new Data();
            var all = Rows(c, s.Id, fromUtc, toUtc);
            // the main currency: most orders' (an empty one is the store's own, EGP)
            Func<string, string> cur = x => string.IsNullOrWhiteSpace(x) || x == "EGP" || x == "ج.م" ? "ج.م" : x.Trim();
            var main = all.GroupBy(r => cur(r.Cur)).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? "ج.م";
            d.Cur = main;
            d.Rows = all.Where(r => cur(r.Cur) == main).ToList();
            var pEnd = periodTo.AddDays(1);
            d.OtherCur = all.Count(r => cur(r.Cur) != main && r.At >= periodFrom && r.At < pEnd);   // in the period shown
            var byId = d.Rows.ToDictionary(r => r.Id);
            var shopById = new Dictionary<string, Row>();
            foreach (var r in d.Rows) if (r.Src == "shop") shopById[r.OrderId] = r;
            // products: Shopify / EasyOrders
            using (var cmd = Db.Cmd(c, @"SELECT l.CrmId, l.Name, l.Qty, l.Price FROM dbo.CrmLines l JOIN dbo.CrmOrders o ON o.Id=l.CrmId
                WHERE o.StoreId=@s AND o.OrderedAt>=@f AND o.OrderedAt<@t", "@s", s.Id, "@f", linesFromUtc, "@t", toUtc))
            {
                cmd.CommandTimeout = 60;
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        Row o; if (!byId.TryGetValue((long)r[0], out o)) continue;
                        if (o.Lines == null) o.Lines = new List<Item>();
                        string n = (string)r[1]; int q = (int)r[2]; var p = r[3] as decimal?;
                        o.Lines.Add(new Item { Key = Key(n), Name = n, Qty = q, Sales = p.HasValue ? p.Value * q : 0, Guess = !p.HasValue });
                    }
            }
            // «متجري»: its own order rows (the price after the line's discount, the cost when the order was made, what came back)
            var sh = Shops.ByStore(c, s.Id);
            d.HasShop = sh != null;
            if (sh != null)
            {
                using (var cmd = Db.Cmd(c, @"SELECT i.OrderId, i.ProductId, i.Name, i.Qty, i.Price, i.Discount, i.Cost, i.Returned FROM dbo.ShopOrderItems i JOIN dbo.ShopOrders so ON so.Id=i.OrderId
                    WHERE i.StoreId=@s AND so.CreatedAt>=@f AND so.CreatedAt<@t AND so.Test=0", "@s", s.Id, "@f", linesFromUtc, "@t", toUtc))
                {
                    cmd.CommandTimeout = 60;
                    using (var r = cmd.ExecuteReader())
                        while (r.Read())
                        {
                            Row o; if (!shopById.TryGetValue(Convert.ToString(r[0], CultureInfo.InvariantCulture), out o)) continue;
                            if (o.Lines == null) o.Lines = new List<Item>();
                            int q = (int)r["Qty"]; var cost = r["Cost"] as decimal?;
                            o.Lines.Add(new Item { Key = Key((string)r["Name"]), Name = (string)r["Name"], ProductId = (int)r["ProductId"], Qty = q, Back = (int)r["Returned"],
                                Sales = (decimal)r["Price"] * q - (decimal)r["Discount"], Cost = cost.HasValue ? cost.Value * q : (decimal?)null });
                        }
                }
                // in stock and active, and how many looked at it in the period
                d.ShopIdle = new List<Dictionary<string, object>>();
                var pf = periodFrom.Date; var pt = periodTo.Date.AddDays(1);
                using (var cmd = Db.Cmd(c, "SELECT Name, Cost FROM dbo.ShopProducts WHERE StoreId=@s AND Cost IS NOT NULL AND Cost > 0", "@s", s.Id))
                using (var r = cmd.ExecuteReader()) while (r.Read()) d.ShopCost[Key((string)r[0])] = (decimal)r[1];
                using (var cmd = Db.Cmd(c, @"SELECT p.Id, p.Name, p.Price, ISNULL((SELECT SUM(v.Stock) FROM dbo.ShopVariants v WHERE v.ProductId=p.Id AND v.Active=1),0) AS Stock, p.Track,
                    ISNULL((SELECT SUM(x.Views) FROM dbo.ShopProdDaily x WHERE x.StoreId=p.StoreId AND x.ProductId=p.Id AND x.Day>=@f AND x.Day<@t),0) AS Views,
                    ISNULL((SELECT SUM(x.Carts) FROM dbo.ShopProdDaily x WHERE x.StoreId=p.StoreId AND x.ProductId=p.Id AND x.Day>=@f AND x.Day<@t),0) AS Carts
                    FROM dbo.ShopProducts p WHERE p.StoreId=@s AND p.Status='active' AND p.CreatedAt < @t", "@s", s.Id, "@f", pf, "@t", pt))
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        d.ShopIdle.Add(new Dictionary<string, object> { { "id", (int)r["Id"] }, { "name", (string)r["Name"] }, { "price", (decimal)r["Price"] }, { "stock", Convert.ToInt32(r["Stock"]) },
                            { "track", (bool)r["Track"] }, { "views", Convert.ToInt32(r["Views"]) }, { "carts", Convert.ToInt32(r["Carts"]) } });
            }
            // the rest: guessed from the order's text; and Shopify's line prices brought down to the order's total (its discounts)
            foreach (var o in d.Rows)
            {
                if (o.Lines == null) { o.Lines = Guess(o); continue; }
                if (o.Src == "shop") continue;
                decimal sum = o.Lines.Sum(l => l.Sales);
                if (o.Lines.All(l => l.Guess)) { int q = o.Lines.Sum(l => l.Qty); foreach (var l in o.Lines) l.Sales = q > 0 ? Math.Round(o.Total * l.Qty / q, 2) : 0; }
                else if (sum > o.Total && sum > 0) foreach (var l in o.Lines) l.Sales = Math.Round(l.Sales * o.Total / sum, 2);
            }
            // customers' first order ever, for those who ordered in the period
            using (var cmd = Db.Cmd(c, @"SELECT Phone, MIN(OrderedAt) FROM dbo.CrmOrders WHERE StoreId=@s AND Phone IS NOT NULL AND Status<>'cancelled'
                AND Phone IN (SELECT Phone FROM dbo.CrmOrders WHERE StoreId=@s AND OrderedAt>=@f AND OrderedAt<@t AND Phone IS NOT NULL) GROUP BY Phone", "@s", s.Id, "@f", Utc(periodFrom), "@t", Utc(periodTo.AddDays(1))))
            {
                cmd.CommandTimeout = 60;
                using (var r = cmd.ExecuteReader()) while (r.Read()) d.First[(string)r[0]] = Local((DateTime)r[1]);
            }
            using (var cmd = Db.Cmd(c, "SELECT MIN(OrderedAt) FROM dbo.CrmOrders WHERE StoreId=@s", "@s", s.Id)) { var v = cmd.ExecuteScalar(); if (v is DateTime) d.FirstEver = Local((DateTime)v); }
            // what the store paid Sellybot (every kind: the plan, WhatsApp, extra messages, the rent)
            using (var cmd = Db.Cmd(c, "SELECT StartsAt, EndsAt, PaidEgp FROM dbo.Subscriptions WHERE StoreId=@s AND EndsAt > @f AND StartsAt < @t AND PaidEgp > 0", "@s", s.Id, "@f", fromUtc, "@t", toUtc))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) d.Subs.Add(Tuple.Create(Local((DateTime)r[0]), Local((DateTime)r[1]), (decimal)r[2]));
            return d;
        }

        // ---------- the answer ----------
        static readonly ConcurrentDictionary<string, Tuple<DateTime, Dictionary<string, object>>> Cache = new ConcurrentDictionary<string, Tuple<DateTime, Dictionary<string, object>>>();
        public static void Forget(int storeId) { foreach (var k in Cache.Keys.Where(k => k.StartsWith(storeId + "|")).ToList()) { Tuple<DateTime, Dictionary<string, object>> x; Cache.TryRemove(k, out x); } }

        public static readonly string[] Sources = { "shop", "shopify", "eo", "wc", "zid", "salla", "excel", "hand" };

        public class Ask { public DateTime From, To; public string Src = ""; public bool Plus, NoSales; public string Preset = ""; public string Unit = ""; }

        public static Dictionary<string, object> Get(SqlConnection c, StoreInfo s, Ask a)
        {
            string key = s.Id + "|" + a.From.ToString("yyyyMMdd") + "|" + a.To.ToString("yyyyMMdd") + "|" + a.Src + "|" + (a.Plus ? 1 : 0) + "|" + (a.NoSales ? 1 : 0) + "|" + a.Unit;
            Tuple<DateTime, Dictionary<string, object>> hit;
            if (Cache.TryGetValue(key, out hit) && DateTime.UtcNow - hit.Item1 < TimeSpan.FromMinutes(5)) return hit.Item2;
            var ans = Build(c, s, a);
            if (Cache.Count > 400) foreach (var k in Cache.Where(x => DateTime.UtcNow - x.Value.Item1 > TimeSpan.FromMinutes(5)).Select(x => x.Key).ToList()) { Tuple<DateTime, Dictionary<string, object>> x; Cache.TryRemove(k, out x); }
            if (Cache.Count > 400) Cache.Clear();
            Cache[key] = Tuple.Create(DateTime.UtcNow, ans);
            return ans;
        }

        // the period before: the same days of the month before for a period inside one month, else as many days right before
        public static void Before(DateTime from, DateTime to, out DateTime pf, out DateTime pt)
        {
            if (from.Day == 1 && from.Year == to.Year && from.Month == to.Month)
            {
                pf = from.AddMonths(-1);
                int last = DateTime.DaysInMonth(pf.Year, pf.Month);
                pt = to.Day >= DateTime.DaysInMonth(to.Year, to.Month) ? new DateTime(pf.Year, pf.Month, last) : new DateTime(pf.Year, pf.Month, Math.Min(to.Day, last));
                return;
            }
            int days = (int)(to - from).TotalDays + 1;
            pt = from.AddDays(-1); pf = pt.AddDays(-(days - 1));
        }

        class Kpi
        {
            public int Orders, Live, Delivered, Returned, Cancelled, Open, Customers, New, Back, Repeat;
            public decimal Sales, Got, Lost;
            public decimal Aov { get { return Live > 0 ? Sales / Live : 0; } }
        }

        static Kpi Count(IEnumerable<Row> rows, Dictionary<string, DateTime> first, DateTime from)
        {
            var k = new Kpi(); var per = new Dictionary<string, int>();
            foreach (var o in rows)
            {
                k.Orders++;
                switch (o.Status)
                {
                    case "delivered": k.Delivered++; k.Got += o.Total; break;
                    case "returned": k.Returned++; k.Lost += o.Total; break;
                    case "cancelled": k.Cancelled++; break;
                    default: k.Open++; break;
                }
                if (o.Live) { k.Live++; k.Sales += o.Total; }
                if (o.Status != "cancelled" && o.Phone != null) { int n; per.TryGetValue(o.Phone, out n); per[o.Phone] = n + 1; }
            }
            k.Customers = per.Count; k.Repeat = per.Count(x => x.Value >= 2);
            foreach (var p in per.Keys) { DateTime f; if (first != null && first.TryGetValue(p, out f) && f.Date < from) k.Back++; else k.New++; }
            return k;
        }

        static Dictionary<string, object> KpiJson(Kpi k)
        {
            return new Dictionary<string, object> { { "orders", k.Orders }, { "live", k.Live }, { "delivered", k.Delivered }, { "returned", k.Returned }, { "cancelled", k.Cancelled }, { "open", k.Open },
                { "sales", R(k.Sales) }, { "got", R(k.Got) }, { "lost", R(k.Lost) }, { "aov", R(k.Aov) }, { "customers", k.Customers }, { "new", k.New }, { "back", k.Back }, { "repeat", k.Repeat } };
        }

        static decimal R(decimal v) { return Math.Round(v, 0, MidpointRounding.AwayFromZero); }
        static string Day(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
        static double? Change(decimal now, decimal before) { return before == 0 ? (double?)null : Math.Round((double)((now - before) / before * 100), 1); }

        public static readonly string[] DayNames = { "الحد", "الاتنين", "التلات", "الأربع", "الخميس", "الجمعة", "السبت" };   // by DayOfWeek
        static readonly int[] WeekOrder = { 6, 0, 1, 2, 3, 4, 5 };   // السبت first

        static string SourceKey(Row o)
        {
            if (o.Src != "shop") return o.Src;
            switch (o.Ch) { case "chat": return "shop-chat"; case "wa": return "shop-wa"; case "msgr": return "shop-msgr"; case "ig": return "shop-ig"; case "tg": return "shop-tg"; default: return "shop"; }
        }
        public static string SourceName(string k)
        {
            switch (k)
            {
                case "shop": return "«متجري»"; case "shop-chat": return "«متجري» من الشات"; case "shop-wa": return "«متجري» من الواتساب"; case "shop-msgr": return "«متجري» من المسنجر";
                case "shop-ig": return "«متجري» من إنستجرام"; case "shop-tg": return "«متجري» من تيليجرام"; case "shopify": return "Shopify"; case "eo": return "EasyOrders"; case "wc": return "WooCommerce"; case "zid": return "Zid"; case "salla": return "سلة";
                case "excel": return "من ملف Excel"; default: return "متسجل بإيدك";
            }
        }

        class Money { public decimal Revenue, Cogs, CostKnown, CostUnknown, Ship, Returns, Sellybot, Fixed; public bool ShipGuess, ReturnGuess, MarginUsed; public int NoCostProducts; public decimal Profit { get { return Revenue - Cogs - Ship - Returns - Sellybot - Fixed; } } }

        // profit on what reached the customer (delivered): its price − its products' cost − shipping − returns − Sellybot − the owner's monthly costs
        static Money Profit(List<Row> rows, Conf f, Dictionary<string, decimal> costs, Dictionary<string, decimal> shopCost, List<Tuple<DateTime, DateTime, decimal>> subs, DateTime from, DateTime to)
        {
            var m = new Money(); var missing = new HashSet<string>();
            foreach (var o in rows)
            {
                if (o.Status == "returned") { m.Returns += f.ReturnCost ?? f.ShipCost ?? 0; continue; }
                if (o.Status != "delivered") continue;
                m.Revenue += o.Total;
                m.Ship += f.ShipCost ?? 0;
                decimal covered = 0;
                foreach (var l in o.Lines)
                {
                    int kept = Math.Max(0, l.Qty - l.Back);
                    decimal part = l.Qty > 0 ? l.Sales * kept / l.Qty : 0, unit;
                    if (l.Cost.HasValue && l.Qty > 0) { m.Cogs += l.Cost.Value * kept / l.Qty; m.CostKnown += part; covered += part; }
                    else if (costs.TryGetValue(l.Key, out unit) || shopCost.TryGetValue(l.Key, out unit)) { m.Cogs += unit * kept; m.CostKnown += part; covered += part; }
                    else if (f.Margin.HasValue) { m.Cogs += part * (1 - f.Margin.Value / 100m); m.CostKnown += part; covered += part; m.MarginUsed = true; }
                    else { m.CostUnknown += part; covered += part; missing.Add(l.Key); }
                }
                decimal rest = o.Total - covered;   // shipping the customer paid, or an order without products
                if (rest > 0 && o.Lines.Count == 0)
                {
                    if (f.Margin.HasValue) { m.Cogs += rest * (1 - f.Margin.Value / 100m); m.CostKnown += rest; m.MarginUsed = true; }
                    else m.CostUnknown += rest;
                }
            }
            m.NoCostProducts = missing.Count;
            m.ShipGuess = !f.ShipCost.HasValue; m.ReturnGuess = !f.ReturnCost.HasValue;
            var end = to.AddDays(1);
            foreach (var x in subs)
            {
                double all = (x.Item2 - x.Item1).TotalDays; if (all <= 0) continue;
                var a = x.Item1 > from ? x.Item1 : from; var b = x.Item2 < end ? x.Item2 : end;
                if (b > a) m.Sellybot += x.Item3 * (decimal)((b - a).TotalDays / all);
            }
            if (f.Monthly.HasValue) m.Fixed = f.Monthly.Value * (decimal)((end - from).TotalDays / 30.4375);
            return m;
        }

        static Dictionary<string, object> MoneyJson(Money m, Conf f, Kpi k, bool noSales)
        {
            var miss = new List<string>();
            if (m.CostUnknown > 0) miss.Add(m.NoCostProducts > 0 ? "سعر الشرا لـ " + m.NoCostProducts + " منتج" : "سعر شرا المنتجات");
            if (!f.ShipCost.HasValue && k.Delivered + k.Returned > 0) miss.Add("تكلفة الشحن على الأوردر");
            decimal sellybot = noSales ? 0 : m.Sellybot, fixedCost = noSales ? m.Fixed + m.Sellybot : m.Fixed;
            decimal profit = m.Revenue - m.Cogs - m.Ship - m.Returns - sellybot - fixedCost;
            bool sure = miss.Count == 0;
            decimal pct = m.Revenue > 0 ? Math.Round(profit / m.Revenue * 100, 1) : 0;
            return new Dictionary<string, object> {
                { "revenue", R(m.Revenue) }, { "cogs", R(m.Cogs) }, { "unknown", R(m.CostUnknown) }, { "ship", R(m.Ship) }, { "returns", R(m.Returns) },
                { "sellybot", R(sellybot) }, { "fixed", R(fixedCost) }, { "profit", R(profit) }, { "pct", pct }, { "sure", sure }, { "missing", miss },
                { "marginUsed", m.MarginUsed }, { "returnGuess", m.ReturnGuess && f.ShipCost.HasValue && k.Returned > 0 },
                { "verdict", m.Revenue == 0 && profit == 0 ? "none" : profit > 0 ? "win" : profit < 0 ? "loss" : "even" },
                { "expected", R(k.Sales - k.Got) }, { "openOrders", k.Open } };
        }

        static Dictionary<string, object> Build(SqlConnection c, StoreInfo s, Ask a)
        {
            DateTime pf, pt; Before(a.From, a.To, out pf, out pt);
            var today = Today;
            var m12 = new DateTime(today.Year, today.Month, 1).AddMonths(-11);
            DateTime yf = a.From.AddYears(-1), yt = a.To.AddYears(-1);   // the same days last year
            var winFrom = new[] { pf, m12, a.From, yf }.Min();
            var winTo = (a.To > today ? a.To : today).AddDays(1);
            var linesFrom = new[] { pf, a.From.AddDays(-90) }.Min();
            if (!a.Plus) linesFrom = a.From;
            if (a.Plus && m12 < linesFrom) linesFrom = m12;   // the months' profit needs each month's products
            var d = Read(c, s, Utc(winFrom), Utc(winTo), Utc(linesFrom), a.From, a.To);
            Func<Row, bool> src = o => a.Src.Length == 0 || o.Src == a.Src;
            var end = a.To.AddDays(1);
            var cur = d.Rows.Where(o => src(o) && o.At >= a.From && o.At < end).ToList();
            var prev = d.Rows.Where(o => src(o) && o.At >= pf && o.At < pt.AddDays(1)).ToList();
            var k = Count(cur, d.First, a.From); var kp = Count(prev, null, pf);
            bool fair = d.FirstEver.HasValue && d.FirstEver.Value <= pf.AddDays(3);   // the store sold through the period before: comparing is fair
            Func<decimal, decimal, double?> cmp = (x, y) => fair ? Change(x, y) : null;
            var conf = ConfOf(c, s.Id); var costs = a.Plus ? Costs(c, s.Id) : new Dictionary<string, decimal>();
            var j = new Dictionary<string, object>
            {
                { "from", Day(a.From) }, { "to", Day(a.To) }, { "prevFrom", Day(pf) }, { "prevTo", Day(pt) }, { "today", Day(today) }, { "src", a.Src }, { "plus", a.Plus },
                { "cur", d.Cur }, { "otherCur", d.OtherCur }, { "kpi", KpiJson(k) }, { "prev", KpiJson(kp) },
                { "change", new Dictionary<string, object> { { "orders", cmp(k.Orders, kp.Orders) }, { "sales", cmp(k.Sales, kp.Sales) }, { "got", cmp(k.Got, kp.Got) },
                    { "aov", cmp(k.Aov, kp.Aov) }, { "customers", cmp(k.Customers, kp.Customers) } } }, { "fair", fair },
                { "hasShop", d.HasShop }, { "everOrders", d.Rows.Count(src) }
            };
            // which sources this store has at all (the filter's buttons)
            j["sources"] = Sources.Where(x => d.Rows.Any(o => o.Src == x)).ToList();
            // ---- the same days last year (the hero number's second comparison) ----
            var ky = Count(d.Rows.Where(o => src(o) && o.At >= yf && o.At < yt.AddDays(1)), null, yf);
            bool yfair = d.FirstEver.HasValue && d.FirstEver.Value <= yf.AddDays(3);
            j["yoy"] = new Dictionary<string, object> { { "from", Day(yf) }, { "to", Day(yt) }, { "fair", yfair }, { "sales", R(ky.Sales) }, { "orders", ky.Orders }, { "got", R(ky.Got) },
                { "change", new Dictionary<string, object> { { "sales", yfair ? Change(k.Sales, ky.Sales) : null }, { "orders", yfair ? Change(k.Orders, ky.Orders) : null } } } };
            // ---- this month against the owner's goal (always this month, whatever the period shown) ----
            var gm = new DateTime(today.Year, today.Month, 1);
            decimal gSales = d.Rows.Where(o => src(o) && o.Live && o.At >= gm && o.At < today.AddDays(1)).Sum(o => o.Total);
            decimal lastSales = d.Rows.Where(o => src(o) && o.Live && o.At >= gm.AddMonths(-1) && o.At < gm).Sum(o => o.Total);
            int dim = DateTime.DaysInMonth(today.Year, today.Month);
            j["goal"] = new Dictionary<string, object> { { "goal", GoalOf(c, s.Id, a.Src) }, { "month", gm.ToString("yyyy-MM", CultureInfo.InvariantCulture) }, { "sales", R(gSales) },
                { "day", today.Day }, { "days", dim }, { "pace", R(gSales / today.Day * dim) }, { "lastMonth", R(lastSales) } };
            // ---- sales over time: by day / week / month, the owner's pick when it fits the period ----
            int days = (int)(a.To - a.From).TotalDays + 1;
            var units = new List<string>();
            if (days <= 92) units.Add("day");
            if (days >= 14 && days <= 740) units.Add("week");
            if (days >= 28) units.Add("month");
            string unit = units.Contains(a.Unit) ? a.Unit : days <= 62 ? "day" : days <= 200 ? "week" : "month";
            Func<DateTime, DateTime> bucket = t => unit == "day" ? t.Date : unit == "week" ? t.Date.AddDays(-(((int)t.DayOfWeek + 1) % 7)) : new DateTime(t.Year, t.Month, 1);
            // the products in the stacked chart: the 4 that brought the most money, the rest in one
            var prods = Products(cur);
            var top = prods.Values.Where(p => p.Sales > 0).OrderByDescending(p => p.Sales).Take(4).ToList();
            var topIx = new Dictionary<string, int>(); for (int i = 0; i < top.Count; i++) topIx[top[i].Key] = i;
            var series = new List<object>(); var mixSeries = new List<object>();
            var groups = cur.GroupBy(o => bucket(o.At)).ToDictionary(g => g.Key);
            for (var t = bucket(a.From); t <= a.To; t = unit == "day" ? t.AddDays(1) : unit == "week" ? t.AddDays(7) : t.AddMonths(1))
            {
                IGrouping<DateTime, Row> g; groups.TryGetValue(t, out g);
                var rows = g == null ? new List<Row>() : g.ToList();
                series.Add(new object[] { Day(t), rows.Count, R(rows.Where(o => o.Live).Sum(o => o.Total)), R(rows.Where(o => o.Status == "delivered").Sum(o => o.Total)) });
                var mix = new decimal[top.Count + 1];
                foreach (var o in rows)
                {
                    if (o.Status == "cancelled" || o.Status == "returned") continue;   // what was sold, as in Products()
                    foreach (var l in o.Lines)
                    {
                        int kept = Math.Max(0, l.Qty - l.Back), ix;
                        mix[topIx.TryGetValue(l.Key, out ix) ? ix : top.Count] += l.Qty > 0 ? l.Sales * kept / l.Qty : 0;
                    }
                }
                var mrow = new List<object> { Day(t) }; mrow.AddRange(mix.Select(v => (object)R(v)));
                mixSeries.Add(mrow);
            }
            j["unit"] = unit; j["units"] = units; j["series"] = series;
            decimal allSales = prods.Values.Sum(p => p.Sales); int allQty = prods.Values.Sum(p => p.Qty);
            j["mix"] = new Dictionary<string, object> {
                { "names", top.Select(p => p.Name).ToList() }, { "guess", top.Any(p => p.Guess) },
                { "sales", top.Select(p => R(p.Sales)).Concat(new[] { R(allSales - top.Sum(p => p.Sales)) }).ToList() },
                { "qty", top.Select(p => p.Qty).Concat(new[] { allQty - top.Sum(p => p.Qty) }).ToList() },
                { "series", mixSeries } };
            // ---- the last 12 months ----
            var months = new List<object>();
            for (int i = 0; i < 12; i++)
            {
                var ms = m12.AddMonths(i); var me = ms.AddMonths(1);
                var rows = d.Rows.Where(o => src(o) && o.At >= ms && o.At < me).ToList();
                var mk = Count(rows, null, ms);
                var row = new Dictionary<string, object> { { "m", ms.ToString("yyyy-MM", CultureInfo.InvariantCulture) }, { "orders", mk.Orders }, { "sales", R(mk.Sales) }, { "got", R(mk.Got) }, { "returned", mk.Returned }, { "cancelled", mk.Cancelled } };
                if (a.Plus) { var pm = Profit(rows, conf, costs, d.ShopCost, d.Subs, ms, me.AddDays(-1)); row["profit"] = R(pm.Revenue - pm.Cogs - pm.Ship - pm.Returns - pm.Sellybot - pm.Fixed); row["sure"] = pm.CostUnknown == 0 && (conf.ShipCost.HasValue || mk.Delivered + mk.Returned == 0); }
                months.Add(row);
            }
            j["months"] = months;
            // ---- statuses ----
            j["statuses"] = new[] { "open", "shipped", "delivered", "returned", "cancelled" }.Select(st => new Dictionary<string, object> { { "k", st }, { "n", cur.Count(o => o.Status == st) }, { "egp", R(cur.Where(o => o.Status == st).Sum(o => o.Total)) } }).ToList();
            // ---- sources ----
            j["bySource"] = cur.GroupBy(SourceKey).Select(g => new Dictionary<string, object> { { "k", g.Key }, { "name", SourceName(g.Key) }, { "orders", g.Count() }, { "sales", R(g.Where(o => o.Live).Sum(o => o.Total)) },
                { "returned", g.Count(o => o.Status == "returned") } }).OrderByDescending(x => (int)x["orders"]).ToList();
            // ---- products ----
            j["topQty"] = prods.Values.Where(p => p.Qty > 0).OrderByDescending(p => p.Qty).ThenByDescending(p => p.Sales).Take(10).Select(ProdJson).ToList();
            j["topSales"] = prods.Values.Where(p => p.Sales > 0).OrderByDescending(p => p.Sales).Take(10).Select(ProdJson).ToList();
            j["prodCount"] = prods.Count;
            j["guessed"] = cur.Count(o => o.Lines.Count > 0 && o.Lines.All(l => l.Guess));
            // ---- customers ----
            var people = cur.Where(o => o.Phone != null && o.Status != "cancelled").GroupBy(o => o.Phone).Select(g => new Dictionary<string, object> {
                { "phone", g.Key }, { "name", g.Select(o => o.Name).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "" }, { "orders", g.Count() },
                { "sales", R(g.Where(o => o.Live).Sum(o => o.Total)) }, { "returned", g.Count(o => o.Status == "returned") }, { "last", Day(g.Max(o => o.At)) },
                { "isNew", !d.First.ContainsKey(g.Key) || d.First[g.Key].Date >= a.From } }).ToList();
            j["topSpend"] = people.OrderByDescending(p => (decimal)p["sales"]).Take(10).ToList();
            j["topOrders"] = people.OrderByDescending(p => (int)p["orders"]).ThenByDescending(p => (decimal)p["sales"]).Take(10).ToList();
            decimal top10 = people.OrderByDescending(p => (decimal)p["sales"]).Take(10).Sum(p => (decimal)p["sales"]);
            j["top10Share"] = k.Sales > 0 ? Math.Round(top10 / k.Sales * 100, 0) : 0;

            if (a.Plus)
            {
                // ---- profit ----
                var mo = Profit(cur, conf, costs, d.ShopCost, d.Subs, a.From, a.To); var mp = Profit(prev, conf, costs, d.ShopCost, d.Subs, pf, pt);
                var money = MoneyJson(mo, conf, k, a.NoSales);
                var moneyPrev = MoneyJson(mp, conf, kp, a.NoSales);
                money["prevProfit"] = moneyPrev["profit"];
                money["conf"] = new Dictionary<string, object> { { "margin", conf.Margin }, { "ship", conf.ShipCost }, { "ret", conf.ReturnCost }, { "monthly", conf.Monthly } };
                j["money"] = money;
                // ---- cities ----
                j["cities"] = cur.Where(o => !string.IsNullOrWhiteSpace(o.City)).GroupBy(o => Crm.Fold(o.City.Trim())).Select(g => new Dictionary<string, object> {
                    { "name", g.GroupBy(o => o.City.Trim()).OrderByDescending(x => x.Count()).First().Key }, { "orders", g.Count() }, { "sales", R(g.Where(o => o.Live).Sum(o => o.Total)) },
                    { "delivered", g.Count(o => o.Status == "delivered") }, { "returned", g.Count(o => o.Status == "returned") } }).OrderByDescending(x => (int)x["orders"]).Take(15).ToList();
                j["noCity"] = cur.Count(o => string.IsNullOrWhiteSpace(o.City));
                // ---- when orders come (Cairo time); orders from a file or by hand often have no time ----
                var timed = cur.Where(o => !o.NoTime).ToList();
                var hours = new int[24]; var wd = new int[7]; var wdSales = new decimal[7];
                foreach (var o in timed) hours[o.At.Hour]++;
                foreach (var o in cur) { wd[(int)o.At.DayOfWeek]++; if (o.Live) wdSales[(int)o.At.DayOfWeek] += o.Total; }
                j["hours"] = hours; j["timed"] = timed.Count;
                j["weekdays"] = WeekOrder.Select(i => new Dictionary<string, object> { { "name", DayNames[i] }, { "orders", wd[i] }, { "sales", R(wdSales[i]) } }).ToList();
                // ---- slow and returned products ----
                var before = Products(d.Rows.Where(o => src(o) && o.At >= a.From.AddDays(-90) && o.At < a.From));
                j["stopped"] = before.Values.Where(p => p.Qty >= 2 && !prods.ContainsKey(p.Key)).OrderByDescending(p => p.Qty).Take(10).Select(ProdJson).ToList();
                j["returnedProds"] = prods.Values.Where(p => p.Out >= 3 && p.Back > 0).OrderByDescending(p => (double)p.Back / p.Out).ThenByDescending(p => p.Back).Take(10).Select(ProdJson).ToList();
                j["slowest"] = prods.Values.Where(p => p.Qty > 0).OrderBy(p => p.Qty).ThenBy(p => p.Sales).Take(10).Select(ProdJson).ToList();
                if (d.ShopIdle != null)
                {
                    var soldIds = new HashSet<int>(cur.Where(o => o.Src == "shop" && o.Status != "cancelled").SelectMany(o => o.Lines).Select(l => l.ProductId));
                    j["idle"] = d.ShopIdle.Where(p => !soldIds.Contains((int)p["id"]) && (!(bool)p["track"] || (int)p["stock"] > 0)).OrderByDescending(p => (int)p["views"]).Take(15).ToList();
                }
                // ---- tips ----
                if (!fair) money["prevProfit"] = null;
                j["tips"] = Tips(k, fair ? kp : new Kpi(), mo, conf, prods, before, cur, timed, hours, wd, people, d, a, money);
            }
            return j;
        }

        class Prod { public string Key, Name; public int Qty, Orders, Back, Out; public decimal Sales; public bool Guess; public int ProductId; }

        static Dictionary<string, Prod> Products(IEnumerable<Row> rows)
        {
            var map = new Dictionary<string, Prod>();
            foreach (var o in rows)
            {
                if (o.Status == "cancelled") continue;
                foreach (var l in o.Lines)
                {
                    Prod p; if (!map.TryGetValue(l.Key, out p)) map[l.Key] = p = new Prod { Key = l.Key, Name = l.Name, ProductId = l.ProductId };
                    if (!l.Guess && p.Guess) { p.Name = l.Name; }
                    p.Guess |= l.Guess; p.Orders++;
                    if (o.Status == "returned") { p.Back += l.Qty; p.Out += l.Qty; continue; }   // came back: not sold
                    int kept = Math.Max(0, l.Qty - l.Back);
                    p.Qty += kept; p.Back += l.Back; p.Sales += l.Qty > 0 ? l.Sales * kept / l.Qty : 0;
                    if (o.Status == "delivered") p.Out += l.Qty;
                }
            }
            return map;
        }

        static Dictionary<string, object> ProdJson(Prod p)
        {
            return new Dictionary<string, object> { { "key", p.Key }, { "name", p.Name }, { "qty", p.Qty }, { "orders", p.Orders }, { "sales", R(p.Sales) }, { "back", p.Back }, { "out", p.Out },
                { "backPct", p.Out > 0 ? Math.Round(100.0 * p.Back / p.Out, 0) : 0 }, { "guess", p.Guess }, { "pid", p.ProductId } };
        }

        static string N(decimal v) { return R(v).ToString("#,0", CultureInfo.InvariantCulture); }
        static string N(double v) { return Math.Round(v).ToString("#,0", CultureInfo.InvariantCulture); }
        static string HourName(int h)
        {
            int x = h % 12 == 0 ? 12 : h % 12;
            string part = h < 5 ? "بالليل" : h < 12 ? "الصبح" : h < 16 ? "الضهر" : h < 19 ? "العصر" : "بالليل";
            return x + " " + part;
        }

        // the tips: a few plain sentences, the strongest first. kind: good / bad / idea
        static List<Dictionary<string, object>> Tips(Kpi k, Kpi kp, Money mo, Conf conf, Dictionary<string, Prod> prods, Dictionary<string, Prod> before, List<Row> cur, List<Row> timed,
            int[] hours, int[] wd, List<Dictionary<string, object>> people, Data d, Ask a, Dictionary<string, object> money)
        {
            var t = new List<Tuple<int, string, string, string>>();   // weight, kind, icon, text
            Action<int, string, string, string> add = (w, kind, ic, text) => t.Add(Tuple.Create(w, kind, ic, text));
            string period = a.Preset == "month" ? "الشهر ده" : a.Preset == "last" ? "الشهر اللي فات" : "الفترة دي";
            string than = a.Preset == "month" ? "نفس الأيام من الشهر اللي فات" : a.Preset == "last" ? "الشهر اللي قبله" : "الفترة اللي قبلها";
            if (k.Orders == 0) { add(100, "idea", "🌱", kp.Orders > 0 ? "مفيش أوردرات " + period + " لسه. آخر فترة كان عندك " + kp.Orders + " أوردر، جرّب تبعت عرض لزباينك القدام من «ابعت عرض»." : "لسه مفيش أوردرات في الفترة دي. أول ما الأوردرات تيجي هتظهر هنا لوحدها."); return Pack(t); }
            var ch = Change(k.Sales, kp.Sales);
            if (ch.HasValue && Math.Abs(ch.Value) >= 10 && kp.Live >= 3)
                add(90, ch.Value < 0 ? "bad" : "good", ch.Value < 0 ? "📉" : "📈", "مبيعاتك " + period + " " + (ch.Value < 0 ? "أقل" : "أكتر") + " " + N(Math.Abs(ch.Value)) + "% من " + than + " (" + N(k.Sales) + " " + d.Cur + " قصاد " + N(kp.Sales) + ").");
            var verdict = (string)money["verdict"]; decimal profit = (decimal)money["profit"]; bool sure = (bool)money["sure"];
            if (verdict == "loss") add(95, "bad", "🔻", "متجرك " + (sure ? "خسران" : "غالبًا خسران") + " " + period + ": " + N(-profit) + " " + d.Cur + ". بص على تكلفة الشحن والمرتجع وسعر الشرا تحت.");
            else if (verdict == "win" && sure) add(60, "good", "💰", "متجرك كسبان " + period + ": " + N(profit) + " " + d.Cur + " صافي (" + N((decimal)money["pct"]) + "% من اللي اتسلّم).");
            if (!sure && verdict != "none") add(55, "idea", "✍️", "عشان نقولك مكسبك بالظبط، اكتب " + string.Join(" و", (List<string>)money["missing"]) + " في «حساب المكسب».");
            int finished = k.Delivered + k.Returned;
            if (finished >= 8)
            {
                double rr = 100.0 * k.Returned / finished;
                if (rr >= 20) add(85, "bad", "↩️", N(rr) + "% من الأوردرات اللي خرجت رجعت (" + k.Returned + " من " + finished + "). أكّد الأوردر بمكالمة أو رسالة قبل الشحن، و«زبايني» بينبّهك على اللي بيرجّعوا.");
                else if (rr <= 5) add(30, "good", "✅", "المرتجع عندك قليل: " + N(rr) + "% بس. كمّل كده.");
            }
            if (k.Orders >= 10 && 100.0 * k.Cancelled / k.Orders >= 20) add(70, "bad", "❌", N(100.0 * k.Cancelled / k.Orders) + "% من أوردراتك اتلغت قبل الشحن. تأكيد الطلب على الواتساب بيقلّل ده.");
            foreach (var p in prods.Values.Where(p => p.Out >= 5 && p.Back * 100 >= p.Out * 30).OrderByDescending(p => (double)p.Back / p.Out).Take(2))
                add(80, "bad", "📦", "«" + p.Name + "» بيترجع كتير: " + p.Back + " من " + p.Out + ". شوف المقاسات أو الصور أو الوصف.");
            var best = prods.Values.OrderByDescending(p => p.Sales).FirstOrDefault();
            if (best != null && k.Sales > 0 && best.Sales > 0 && prods.Count >= 3) add(50, "good", "🏆", "أكتر منتج جاب فلوس: «" + best.Name + "»، " + N(best.Sales) + " " + d.Cur + " (" + N(best.Sales / k.Sales * 100) + "% من مبيعاتك). خليه في أول متجرك وفي عروضك.");
            foreach (var p in before.Values.Where(p => p.Qty >= 4 && !prods.ContainsKey(p.Key)).OrderByDescending(p => p.Qty).Take(1))
                add(65, "idea", "💤", "«" + p.Name + "» كان بيتباع (" + p.Qty + " قطعة في الـ 90 يوم اللي قبل) ووقف " + period + ". اتأكد إنه موجود في المخزن وظاهر.");
            if (d.ShopIdle != null)
            {
                var soldIds = new HashSet<int>(cur.Where(o => o.Src == "shop").SelectMany(o => o.Lines).Select(l => l.ProductId));
                var seen = d.ShopIdle.Where(p => !soldIds.Contains((int)p["id"]) && (int)p["views"] >= 30).OrderByDescending(p => (int)p["views"]).FirstOrDefault();
                if (seen != null) add(62, "idea", "👀", "«" + seen["name"] + "» اتشاف " + seen["views"] + " مرة ومحدش اشتراه. جرّب سعر أقل شوية أو صور أوضح.");
            }
            if (cur.Count >= 20)
            {
                int bi = Enumerable.Range(0, 7).OrderByDescending(i => wd[i]).First(); int sum = wd.Sum();
                if (sum > 0 && wd[bi] * 7.0 / sum >= 1.25) add(45, "idea", "📅", "أحسن يوم عندك " + DayNames[bi] + ": " + N(100.0 * wd[bi] / sum) + "% من أوردراتك. ابعت عروضك يوم قبله أو الصبح بدري.");
            }
            if (timed.Count >= 20)
            {
                int bh = 0, bs = -1;
                for (int h = 0; h < 24; h++) { int s3 = hours[h] + hours[(h + 1) % 24] + hours[(h + 2) % 24]; if (s3 > bs) { bs = s3; bh = h; } }
                if (bs * 8.0 / timed.Count >= 1.4) add(44, "idea", "⏰", "أغلب الأوردرات بتيجي من " + HourName(bh) + " لـ " + HourName((bh + 3) % 24) + " (" + N(100.0 * bs / timed.Count) + "%). ده أحسن وقت تنزّل فيه بوست أو تبعت عرض.");
            }
            if (k.Customers >= 10)
            {
                double rep = 100.0 * k.Back / k.Customers;
                if (rep < 15) add(58, "idea", "🔁", "زباين قليلين بيرجعوا يشتروا تاني (" + N(rep) + "% بس). ابعت عرض لـ «أول أوردر ليهم» من «زبايني».");
                else if (rep >= 35) add(35, "good", "🧡", N(rep) + "% من زباينك " + period + " اشتروا منك قبل كده. زباينك بيثقوا فيك.");
            }
            var share = people.Count >= 15 && k.Sales > 0 ? people.OrderByDescending(p => (decimal)p["sales"]).Take(10).Sum(p => (decimal)p["sales"]) / k.Sales * 100 : 0;
            if (share >= 40) add(40, "idea", "⭐", "أحسن 10 زباين جابولك " + N(share) + "% من مبيعاتك. اهتم بيهم: عرض خاص أو هدية صغيرة.");
            var aovCh = Change(k.Aov, kp.Aov);
            if (aovCh.HasValue && aovCh.Value <= -15 && kp.Live >= 5) add(42, "idea", "🧺", "متوسط الأوردر نزل " + N(-aovCh.Value) + "% (" + N(k.Aov) + " " + d.Cur + "). جرّب «اشتري 2 وخد خصم» أو شحن مجاني فوق مبلغ معيّن.");
            if (a.Plus && money.ContainsKey("returns") && (decimal)money["returns"] > 0 && mo.Revenue > 0 && (decimal)money["returns"] >= mo.Revenue * 0.08m)
                add(75, "bad", "🚚", "المرتجع كلّفك حوالي " + N((decimal)money["returns"]) + " " + d.Cur + " شحن " + period + ".");
            return Pack(t);
        }

        static List<Dictionary<string, object>> Pack(List<Tuple<int, string, string, string>> t)
        {
            return t.OrderByDescending(x => x.Item1).Take(8).Select(x => new Dictionary<string, object> { { "kind", x.Item2 }, { "icon", x.Item3 }, { "text", x.Item4 } }).ToList();
        }

        // ---------- the cost sheet: the products sold lately, with the cost the owner wrote (or «متجري»'s own) ----------
        public static Dictionary<string, object> CostSheet(SqlConnection c, StoreInfo s)
        {
            var today = Today; var from = today.AddDays(-180);
            var d = Read(c, s, Utc(from), Utc(today.AddDays(1)), Utc(from), from, today);
            var prods = Products(d.Rows);
            var costs = Costs(c, s.Id);
            var shopCost = new HashSet<string>(d.Rows.Where(o => o.Src == "shop").SelectMany(o => o.Lines).Where(l => l.Cost.HasValue).Select(l => l.Key).Concat(d.ShopCost.Keys));
            var conf = ConfOf(c, s.Id);
            var list = prods.Values.OrderByDescending(p => p.Sales).Take(120).Select(p =>
            {
                decimal v; bool has = costs.TryGetValue(p.Key, out v);
                return new Dictionary<string, object> { { "name", p.Name }, { "qty", p.Qty }, { "sales", R(p.Sales) }, { "avg", p.Qty > 0 ? Math.Round(p.Sales / p.Qty, 0) : 0 },
                    { "cost", has ? (object)v : null }, { "shop", shopCost.Contains(p.Key) } };
            }).ToList();
            return new Dictionary<string, object> { { "conf", new Dictionary<string, object> { { "margin", conf.Margin }, { "ship", conf.ShipCost }, { "ret", conf.ReturnCost }, { "monthly", conf.Monthly } } },
                { "products", list }, { "cur", d.Cur } };
        }

        // ---------- Excel ----------
        public static byte[] Export(Dictionary<string, object> j)
        {
            using (var ms = new MemoryStream())
            {
                using (var doc = SpreadsheetDocument.Create(ms, SpreadsheetDocumentType.Workbook))
                {
                    var wb = doc.AddWorkbookPart(); wb.Workbook = new X.Workbook(); var sheets = new X.Sheets(); wb.Workbook.AppendChild(sheets); uint id = 1;
                    Func<object, X.Cell> cell = v =>
                    {
                        if (v is int || v is decimal || v is double || v is long)
                            return new X.Cell { DataType = X.CellValues.Number, CellValue = new X.CellValue(Convert.ToDecimal(v).ToString("0.##", CultureInfo.InvariantCulture)) };
                        var tx = new string((Convert.ToString(v, CultureInfo.InvariantCulture) ?? "").Where(ch => ch >= 0x20 || ch == '\n' || ch == '\t').ToArray());
                        if (tx.Length > 0 && "=+-@".IndexOf(tx[0]) >= 0) tx = "'" + tx;   // never a formula
                        return new X.Cell { DataType = X.CellValues.InlineString, InlineString = new X.InlineString(new X.Text(tx) { Space = SpaceProcessingModeValues.Preserve }) };
                    };
                    Action<string, string[], IEnumerable<object[]>> sheet = (name, head, rows) =>
                    {
                        var ws = wb.AddNewPart<WorksheetPart>(); var data = new X.SheetData();
                        ws.Worksheet = new X.Worksheet(new X.SheetViews(new X.SheetView { WorkbookViewId = 0, RightToLeft = true }), new X.SheetFormatProperties { DefaultRowHeight = 16 },
                            new X.Columns(new X.Column { Min = 1, Max = (uint)head.Length, Width = 20, CustomWidth = true }), data);
                        sheets.Append(new X.Sheet { Id = wb.GetIdOfPart(ws), SheetId = id++, Name = name });
                        data.Append(new X.Row(head.Select(h => cell(h))));
                        foreach (var r in rows) data.Append(new X.Row(r.Select(cell)));
                    };
                    var k = (Dictionary<string, object>)j["kpi"]; var p = (Dictionary<string, object>)j["prev"];
                    string[] names = { "orders", "live", "delivered", "returned", "cancelled", "sales", "got", "aov", "customers", "new", "back" };
                    string[] labels = { "كل الأوردرات", "من غير الملغي والمرتجع", "اتسلّم", "رجع", "اتلغى", "المبيعات", "اللي اتسلّم فعلًا", "متوسط الأوردر", "الزباين", "زباين جداد", "زباين رجعوا" };
                    sheet("الملخص", new[] { "", (string)j["from"] + " لـ " + (string)j["to"], (string)j["prevFrom"] + " لـ " + (string)j["prevTo"] }, names.Select((n, i) => new object[] { labels[i], k[n], p[n] }));
                    sheet("الشهور", new[] { "الشهر", "أوردرات", "المبيعات", "اتسلّم", "رجع", "اتلغى", "المكسب" }, ((List<object>)j["months"]).Cast<Dictionary<string, object>>().Select(m => new object[] { m["m"], m["orders"], m["sales"], m["got"], m["returned"], m["cancelled"], m.ContainsKey("profit") ? m["profit"] : "" }));
                    sheet("المنتجات", new[] { "المنتج", "الكمية", "المبيعات", "أوردرات", "رجع" }, ((List<Dictionary<string, object>>)j["topSales"]).Select(x => new object[] { x["name"], x["qty"], x["sales"], x["orders"], x["back"] }));
                    sheet("الزباين", new[] { "الاسم", "الموبايل", "أوردرات", "المبيعات", "رجع", "آخر أوردر" }, ((List<Dictionary<string, object>>)j["topSpend"]).Select(x => new object[] { x["name"], LocalPhone((string)x["phone"]), x["orders"], x["sales"], x["returned"], x["last"] }));
                    if (j.ContainsKey("cities")) sheet("المدن", new[] { "المدينة", "أوردرات", "المبيعات", "اتسلّم", "رجع" }, ((List<Dictionary<string, object>>)j["cities"]).Select(x => new object[] { x["name"], x["orders"], x["sales"], x["delivered"], x["returned"] }));
                    sheet("المصادر", new[] { "المصدر", "أوردرات", "المبيعات", "رجع" }, ((List<Dictionary<string, object>>)j["bySource"]).Select(x => new object[] { x["name"], x["orders"], x["sales"], x["returned"] }));
                    wb.Workbook.Save();
                }
                return ms.ToArray();
            }
        }

        static string LocalPhone(string p) { return p == null ? "" : p.Length == 12 && p.StartsWith("20") ? "0" + p.Substring(2) : "+" + p; }
    }

    // api/stats.ashx (the store's owner, signed in)
    //   GET ?p=month|last|3m|6m|12m|x &from=yyyy-mm-dd&to=yyyy-mm-dd (x only) &src=shop|shopify|eo|excel|hand   → the numbers
    //   GET ?export=1 (+ the same)   → Excel (statsplus)  ·  GET ?a=costs → the cost sheet (statsplus)
    //   POST ?action=conf {margin, ship, ret, monthly} (empty = not known) · ?action=cost {name, cost (empty = remove)}
    public class StatsHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        public override Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return Task.CompletedTask; }
            try
            {
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return Task.CompletedTask; }
                    if (!Crm.Shown(c, s, Stats.Feature)) { PlanGate.Deny(res, c, s, Stats.Feature); return Task.CompletedTask; }
                    bool plus = Crm.Shown(c, s, Stats.PlusFeature);
                    if (req.HttpMethod == "GET") Get(c, s, req, res, plus);
                    else if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) Web.Error(res, 400, "bad_request");
                    else if (!plus && (req.QueryString["action"] ?? "").ToLowerInvariant() != "goal") PlanGate.Deny(res, c, s, Stats.PlusFeature);   // the month's goal: every plan with «تحليلات»
                    else if (!Web.Allow("stats-post:" + s.Id, 600, TimeSpan.FromHours(1))) Web.Error(res, 429, "rate_limited", "تعديلات كتير، استنى شوية وجرّب تاني.");
                    else Post(c, s, req, res);
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
            return Task.CompletedTask;
        }

        static DateTime? Date(string v)
        {
            DateTime d;
            return DateTime.TryParseExact(ShopifyAdmin.ToLatinDigits(v ?? "").Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d.Date : (DateTime?)null;
        }

        public static Stats.Ask Period(HttpRequest req, bool plus)
        {
            var today = Stats.Today; var month = new DateTime(today.Year, today.Month, 1);
            var a = new Stats.Ask { Plus = plus, Preset = (req.QueryString["p"] ?? "month").ToLowerInvariant() };
            switch (a.Preset)
            {
                case "30d": a.From = today.AddDays(-29); a.To = today; break;   // the dashboard's first look: always a whole month of days
                case "last": a.From = month.AddMonths(-1); a.To = month.AddDays(-1); break;
                case "3m": a.From = month.AddMonths(-2); a.To = today; break;
                case "6m": a.From = month.AddMonths(-5); a.To = today; break;
                case "12m": a.From = month.AddMonths(-11); a.To = today; break;
                case "x":
                    var f = Date(req.QueryString["from"]); var t = Date(req.QueryString["to"]);
                    if (!plus || f == null || t == null) goto default;
                    if (t < f) { var x = f; f = t; t = x; }
                    if (t.Value > today) t = today;
                    if ((t.Value - f.Value).TotalDays > Stats.MaxDays) f = t.Value.AddDays(-Stats.MaxDays);
                    a.From = f.Value; a.To = t.Value; break;
                default: a.Preset = "month"; a.From = month; a.To = today; break;
            }
            var src = (req.QueryString["src"] ?? "").ToLowerInvariant();
            a.Src = Stats.Sources.Contains(src) ? src : "";
            var g = (req.QueryString["g"] ?? "").ToLowerInvariant();   // the chart by day / week / month (Build keeps it only when it fits the period)
            a.Unit = g == "day" || g == "week" || g == "month" ? g : "";
            a.NoSales = (req.Headers["X-Sb-App"] ?? "").StartsWith("ios", StringComparison.OrdinalIgnoreCase) || req.QueryString["ns"] == "1";
            return a;
        }

        static void Get(SqlConnection c, StoreInfo s, HttpRequest req, HttpResponse res, bool plus)
        {
            if (!Web.Allow("stats:" + s.Id, 1500, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "طلبات كتير، استنى شوية وجرّب تاني."); return; }
            if (req.QueryString["a"] == "costs")
            {
                if (!plus) { PlanGate.Deny(res, c, s, Stats.PlusFeature); return; }
                Web.Json(res, 200, Stats.CostSheet(c, s)); return;
            }
            var a = Period(req, plus);
            var j = Stats.Get(c, s, a);
            if (req.QueryString["export"] == "1")
            {
                if (!plus) { PlanGate.Deny(res, c, s, Stats.PlusFeature); return; }
                if (!Web.Allow("stats-xls:" + s.Id, 30, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "نزّلت ملفات كتير، استنى شوية."); return; }
                var file = Stats.Export(j);
                res.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                res.AddHeader("Content-Disposition", "attachment; filename=\"sellybot-stats-" + a.From.ToString("yyyyMMdd") + "-" + a.To.ToString("yyyyMMdd") + ".xlsx\"");
                res.AddHeader("X-Content-Type-Options", "nosniff");
                res.BinaryWrite(file);
                return;
            }
            Web.Json(res, 200, j);
        }

        static decimal? Money(Dictionary<string, object> b, string key, decimal max, out bool bad)
        {
            bad = false;
            var raw = ShopifyAdmin.ToLatinDigits(Web.Str(b, key, 20) ?? "").Replace(",", "").Replace("%", "").Trim();
            if (raw.Length == 0) return null;
            decimal v;
            if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out v) || v < 0 || v > max) { bad = true; return null; }
            return Math.Round(v, 2);
        }

        static void Post(SqlConnection c, StoreInfo s, HttpRequest req, HttpResponse res)
        {
            string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
            var b = Web.Body(req, 4000);
            bool bad;
            switch (action)
            {
                case "conf":
                {
                    var f = new Stats.Conf();
                    f.Margin = Money(b, "margin", 95, out bad); if (bad) { Web.Error(res, 400, "bad_margin", "نسبة المكسب لازم تبقى رقم من 0 لـ 95."); return; }
                    f.ShipCost = Money(b, "ship", 100000, out bad); if (bad) { Web.Error(res, 400, "bad_ship", "اكتب تكلفة الشحن أرقام بس، مثلًا 60."); return; }
                    f.ReturnCost = Money(b, "ret", 100000, out bad); if (bad) { Web.Error(res, 400, "bad_ret", "اكتب تكلفة المرتجع أرقام بس، مثلًا 80."); return; }
                    f.Monthly = Money(b, "monthly", 100000000, out bad); if (bad) { Web.Error(res, 400, "bad_monthly", "اكتب المصاريف الشهرية أرقام بس، مثلًا 5000."); return; }
                    Stats.SaveConf(c, s.Id, f);
                    Web.Json(res, 200, new { ok = true });
                    return;
                }
                case "goal":
                {
                    string src = (Web.Str(b, "src", 10) ?? "").Trim().ToLowerInvariant();
                    if (src.Length > 0 && !Stats.Sources.Contains(src)) { Web.Error(res, 400, "bad_src"); return; }
                    var v = Money(b, "goal", 10000000000m, out bad); if (bad) { Web.Error(res, 400, "bad_goal", "اكتب الهدف أرقام بس، مثلًا 50000."); return; }
                    Stats.SaveGoal(c, s.Id, src, v);
                    Web.Json(res, 200, new { ok = true, goal = v });
                    return;
                }
                case "cost":
                {
                    string name = (Web.Str(b, "name", 150) ?? "").Trim();
                    if (Stats.Key(name).Length == 0) { Web.Error(res, 400, "bad_name"); return; }
                    var v = Money(b, "cost", 10000000, out bad); if (bad) { Web.Error(res, 400, "bad_cost", "اكتب سعر الشرا أرقام بس، مثلًا 150."); return; }
                    Stats.SaveCost(c, s.Id, name, v);
                    Web.Json(res, 200, new { ok = true });
                    return;
                }
            }
            Web.Error(res, 400, "bad_action");
        }
    }
}
