// Sample orders for the «test» account (2026-11-29, the user): «📊 تحليلات متجري» and «زبايني» filled with about 16 months of a
// clothes shop on Shopify, EasyOrders and an Excel file, so the page can be seen full. Started with the site (Db.Open), away from
// the first request, and written once per Version (AppSettings StatsDemoSeed): a new Version removes the old sample and writes it again.
//
// Only the store whose sign-in id (Slug) is "test". Every sample order's OrderId starts with "demo-", so it can be told apart and
// removed (Clear). The phones start with 2019, which no Egyptian line has, so nothing sent from «ابعت عرض» can reach a real person.
// The EasyOrders orders are all finished (delivered, returned, cancelled): the EasyOrders job only checks open and shipped ones.
// The owner's own costs (StatsConf, StatsCosts) are written only where the owner hasn't saved any.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class StatsDemo
    {
        const string StoreSlug = "test", Key = "StatsDemoSeed", Prefix = "demo-";
        const int Version = 1;   // raise it to write the sample again

        public static void Start()
        {
            try
            {
                HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try { await Task.Delay(TimeSpan.FromSeconds(20), ct); } catch (TaskCanceledException) { return; }
                    for (int i = 0; i < 10 && !ct.IsCancellationRequested; i++)
                    {
                        try { using (var c = Db.Open()) { Seed(c); return; } } catch (Exception ex) { Log.Error(ex); }
                        try { await Task.Delay(TimeSpan.FromSeconds(60), ct); } catch (TaskCanceledException) { return; }
                    }
                });
            }
            catch (Exception ex) { Log.Error(ex); }   // never stop the site over this
        }

        public static int Seed(SqlConnection c)
        {
            object v;
            using (var cmd = Db.Cmd(c, "SELECT Id FROM dbo.Stores WHERE Slug=@s", "@s", StoreSlug)) v = cmd.ExecuteScalar();
            if (v == null) return 0;
            int storeId = (int)v; string mark = Version + ":" + storeId;
            using (var cmd = Db.Cmd(c, "SELECT [Value] FROM dbo.AppSettings WHERE [Key]=@k", "@k", Key)) if ((cmd.ExecuteScalar() as string) == mark) return 0;

            Clear(c, storeId);
            int n = Write(c, storeId);
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.AppSettings SET [Value]=@v WHERE [Key]=@k; IF @@ROWCOUNT = 0 INSERT INTO dbo.AppSettings([Key],[Value]) VALUES(@k,@v);", "@k", Key, "@v", mark)) cmd.ExecuteNonQuery();
            Stats.Forget(storeId);
            return n;
        }

        public static void Clear(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.CrmOrders WHERE StoreId=@s AND OrderId LIKE 'demo-%'", "@s", storeId)) { cmd.CommandTimeout = 120; cmd.ExecuteNonQuery(); }   // their CrmLines go with them
        }

        class P { public string Name, Sku; public decimal Price, Cost; public double W; }

        // a clothes shop: the price, what it costs the owner, how often it sells (the last three hardly sell)
        static readonly P[] Products =
        {
            new P { Name = "تيشيرت قطن أوفر سايز", Sku = "TS-01", Price = 349, Cost = 150, W = 14 },
            new P { Name = "هودي شتوي مبطن", Sku = "HD-02", Price = 749, Cost = 360, W = 9 },
            new P { Name = "بنطلون جينز سليم", Sku = "JN-03", Price = 599, Cost = 290, W = 10 },
            new P { Name = "قميص كتان", Sku = "SH-04", Price = 479, Cost = 210, W = 7 },
            new P { Name = "جاكيت جلد", Sku = "JK-05", Price = 1450, Cost = 820, W = 3.5 },
            new P { Name = "سويت شيرت", Sku = "SW-06", Price = 549, Cost = 250, W = 8 },
            new P { Name = "شورت رياضي", Sku = "SR-07", Price = 249, Cost = 95, W = 6 },
            new P { Name = "طقم ترينج", Sku = "TR-08", Price = 899, Cost = 430, W = 6.5 },
            new P { Name = "كاب قطن", Sku = "CP-09", Price = 179, Cost = 60, W = 5 },
            new P { Name = "شنطة ضهر", Sku = "BG-10", Price = 650, Cost = 300, W = 4 },
            new P { Name = "شراب قطن (3 قطع)", Sku = "SK-11", Price = 120, Cost = 40, W = 7 },
            new P { Name = "بوت شتوي", Sku = "BT-12", Price = 1199, Cost = 700, W = 3 },
            new P { Name = "فستان صيفي", Sku = "DR-13", Price = 699, Cost = 320, W = 4.5 },
            new P { Name = "إسكارف حرير", Sku = "SC-14", Price = 299, Cost = 110, W = 3 },
            new P { Name = "نضارة شمس", Sku = "GL-15", Price = 399, Cost = 260, W = 0.5 },
            new P { Name = "حزام جلد", Sku = "BL-16", Price = 259, Cost = 120, W = 0.35 },
            new P { Name = "جوانتي صوف", Sku = "GV-17", Price = 149, Cost = 70, W = 0.25 },
        };

        static readonly string[] First = { "أحمد", "محمد", "محمود", "مصطفى", "عمر", "يوسف", "كريم", "مينا", "حسن", "خالد", "إسلام", "زياد", "ياسين", "سارة", "مريم", "نور", "هبة", "آية", "منة", "ندى", "شيماء", "دينا", "رنا", "فاطمة", "سلمى", "جنا", "مارينا", "ياسمين", "إيمان", "رحمة" };
        static readonly string[] Last = { "علي", "إبراهيم", "حسن", "سعيد", "عبد الله", "فؤاد", "منصور", "شريف", "جمال", "رمضان", "عادل", "سمير", "نبيل", "توفيق", "حمدي", "صبري", "فتحي", "عزت" };
        static readonly string[] Cities = { "القاهرة", "الجيزة", "الإسكندرية", "المنصورة", "طنطا", "الزقازيق", "أسيوط", "بورسعيد", "الإسماعيلية", "سوهاج", "المنيا", "دمياط" };
        static readonly double[] CityW = { 30, 20, 14, 7, 5, 4, 3.5, 3, 3, 2.5, 2.5, 2 };
        static readonly double[] HourW = { 2, 1, .5, .3, .2, .2, .4, 1, 2, 3, 4, 4.5, 5, 4.5, 4, 4, 4.5, 5, 6, 7, 9, 10, 9, 5 };   // evenings
        static readonly double[] DayW = { 1.0, 0.95, 1.0, 1.05, 1.25, 1.45, 1.05 };   // Sunday..Saturday: Thursday and Friday sell more

        static int Pick(Random r, double[] w) { double t = r.NextDouble() * w.Sum(); for (int i = 0; i < w.Length; i++) { t -= w[i]; if (t <= 0) return i; } return w.Length - 1; }

        class Cust { public string Phone, Name, City; public double W; public int Join; }

        static int Write(SqlConnection c, int storeId)
        {
            var r = new Random(20261129);
            // customers: a few buy again and again (the «الأعلى شراءً»), most once or twice; they come over time (Join: the day they find
            // the shop) and buy most in their first weeks
            var cust = new List<Cust>(); var used = new HashSet<string>();
            for (int i = 0; i < 1100; i++)
            {
                string ph; do ph = "2019" + r.Next(10000000, 99999999).ToString(CultureInfo.InvariantCulture); while (!used.Add(ph));
                cust.Add(new Cust { Phone = ph, Name = First[r.Next(First.Length)] + " " + Last[r.Next(Last.Length)], City = Cities[Pick(r, CityW)], W = i < 15 ? 10 : i < 60 ? 4 : 1,
                    Join = i < 15 ? r.Next(0, 150) : i < 60 ? r.Next(0, 360) : (int)(485 * Math.Pow(r.NextDouble(), 0.8)) });
            }
            var pw = Products.Select(x => x.W).ToArray();

            var orders = new DataTable();
            foreach (var col in new[] { "StoreId:int", "Source", "OrderId", "OrderName", "Phone", "Customer", "City", "Total:dec", "Currency", "Items", "Status", "ByHand:bit", "Gone:bit", "OrderedAt:dt", "StatusAt:dt" })
            {
                var p = col.Split(':');
                orders.Columns.Add(p[0], p.Length == 1 ? typeof(string) : p[1] == "int" ? typeof(int) : p[1] == "dec" ? typeof(decimal) : p[1] == "bit" ? typeof(bool) : typeof(DateTime));
            }
            var lines = new Dictionary<string, List<Tuple<P, int>>>();
            var nowUtc = DateTime.UtcNow; var today = Stats.Today; var start = today.AddDays(-485);
            int shopifyNo = 1001, eoNo = 50201;
            for (var day = start; day <= today; day = day.AddDays(1))
            {
                int dn = (int)(day - start).TotalDays;
                var here = cust.Where(x => x.Join <= dn).ToList();
                if (here.Count == 0) continue;
                var cw = here.Select(x => x.W * (dn - x.Join < 30 ? 4 : 1)).ToArray();
                double age = (day - start).TotalDays / 485.0;                    // the shop grows: about 2 a day at first, 9 now
                double rate = 2 + 7 * Math.Pow(age, 1.3);
                rate *= DayW[(int)day.DayOfWeek];
                if (day.Month == 11 && day.Day >= 20) rate *= 1.9;               // Black Friday
                if (day.Month == 12 && day.Day >= 24) rate *= 1.3;
                if (day.Month == 7 || day.Month == 8) rate *= 0.8;               // a slow summer for winter clothes
                if (day.Month == 3 && day.Day >= 1 && day.Day <= 30) rate *= 1.35;   // before the feast
                int count = (int)Math.Round(rate * (0.7 + r.NextDouble() * 0.6));
                for (int k = 0; k < count; k++)
                {
                    var cu = here[Pick(r, cw)];
                    double s = r.NextDouble(); string src = s < 0.55 ? "shopify" : s < 0.9 ? "eo" : "excel";
                    var local = day.AddHours(Pick(r, HourW)).AddMinutes(r.Next(60));
                    var at = Stats.Utc(local);
                    if (at > nowUtc) continue;
                    if (src == "excel") at = local.Date;                          // a file has the day only
                    // the products: 1 to 3, now and then 2 of the same
                    var items = new List<Tuple<P, int>>(); int many = r.NextDouble() < 0.55 ? 1 : r.NextDouble() < 0.75 ? 2 : 3;
                    for (int j = 0; j < many; j++)
                    {
                        var p = Products[Pick(r, pw)];
                        if (items.Any(x => x.Item1 == p)) continue;
                        if (age < 0.35 && (p.Name == "فستان صيفي" || p.Name == "بوت شتوي") && r.NextDouble() < 0.7) continue;   // came later
                        items.Add(Tuple.Create(p, r.NextDouble() < 0.12 ? 2 : 1));
                    }
                    if (items.Count == 0) continue;
                    decimal total = items.Sum(x => x.Item1.Price * x.Item2);
                    // where it stands: the newest are still on their way, the rest delivered, some came back or were cancelled
                    double daysOld = (nowUtc - at).TotalDays, q = r.NextDouble(); string st;
                    if (daysOld < 1.5) st = q < 0.75 ? "open" : "shipped";
                    else if (daysOld < 4) st = q < 0.2 ? "open" : q < 0.7 ? "shipped" : q < 0.93 ? "delivered" : "cancelled";
                    else st = q < 0.80 ? "delivered" : q < 0.89 ? "returned" : "cancelled";
                    if (src == "eo" && (st == "open" || st == "shipped")) st = "delivered";
                    if (items.Any(x => x.Item1.Name == "بوت شتوي") && st == "delivered" && r.NextDouble() < 0.25) st = "returned";   // a product that comes back a lot
                    string id = Prefix + src + "-" + (src == "shopify" ? shopifyNo : eoNo).ToString(CultureInfo.InvariantCulture);
                    string name = src == "shopify" ? "#" + shopifyNo++ : src == "eo" ? (eoNo++).ToString(CultureInfo.InvariantCulture) : null;
                    if (src == "excel") { id = Prefix + "excel-" + orders.Rows.Count.ToString(CultureInfo.InvariantCulture); }
                    string text = string.Join("، ", items.Select(x => x.Item1.Name + (x.Item2 > 1 ? " × " + x.Item2 : "")));
                    if (text.Length > 300) text = text.Substring(0, 300);
                    orders.Rows.Add(storeId, src, id, name, cu.Phone, cu.Name, cu.City, total, "EGP", text, st, false, false, at,
                        st == "open" ? (object)DBNull.Value : at.AddDays(st == "shipped" ? 1 : st == "cancelled" ? 0.3 : 2 + r.Next(3)));
                    if (src != "excel") lines[id] = items;
                }
            }

            using (var bulk = new SqlBulkCopy(c) { DestinationTableName = "dbo.CrmOrders", BulkCopyTimeout = 300 })
            {
                foreach (DataColumn col in orders.Columns) bulk.ColumnMappings.Add(col.ColumnName, col.ColumnName);
                bulk.WriteToServer(orders);
            }
            // the products of the Shopify and EasyOrders orders, by the ids just written
            var ids = new Dictionary<string, long>();
            using (var cmd = Db.Cmd(c, "SELECT OrderId, Id FROM dbo.CrmOrders WHERE StoreId=@s AND OrderId LIKE 'demo-%'", "@s", storeId))
            using (var rd = cmd.ExecuteReader()) while (rd.Read()) ids[(string)rd[0]] = (long)rd[1];
            var lt = new DataTable();
            lt.Columns.Add("CrmId", typeof(long)); lt.Columns.Add("StoreId", typeof(int)); lt.Columns.Add("Name", typeof(string));
            lt.Columns.Add("Sku", typeof(string)); lt.Columns.Add("Qty", typeof(int)); lt.Columns.Add("Price", typeof(decimal));
            foreach (var kv in lines)
            {
                long crmId; if (!ids.TryGetValue(kv.Key, out crmId)) continue;
                foreach (var x in kv.Value) lt.Rows.Add(crmId, storeId, x.Item1.Name, x.Item1.Sku, x.Item2, x.Item1.Price);
            }
            using (var bulk = new SqlBulkCopy(c) { DestinationTableName = "dbo.CrmLines", BulkCopyTimeout = 300 })
            {
                foreach (DataColumn col in lt.Columns) bulk.ColumnMappings.Add(col.ColumnName, col.ColumnName);
                bulk.WriteToServer(lt);
            }

            // the owner's costs, only if none were saved: shipping, a return, the month's fixed costs, and every product's cost but two
            using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.StatsConf WHERE StoreId=@s)
                INSERT INTO dbo.StatsConf(StoreId, Margin, ShipCost, ReturnCost, Monthly) VALUES(@s, NULL, 45, 60, 6500);", "@s", storeId)) cmd.ExecuteNonQuery();
            foreach (var p in Products.Where(p => p.Name != "إسكارف حرير" && p.Name != "حزام جلد"))
                using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.StatsCosts WHERE StoreId=@s AND NameKey=@k)
                    INSERT INTO dbo.StatsCosts(StoreId, NameKey, Name, Cost) VALUES(@s, @k, @n, @c);", "@s", storeId, "@k", Stats.Key(p.Name), "@n", p.Name, "@c", p.Cost)) cmd.ExecuteNonQuery();
            return orders.Rows.Count;
        }
    }
}
