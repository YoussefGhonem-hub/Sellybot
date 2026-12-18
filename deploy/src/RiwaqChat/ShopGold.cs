// «عيار» (gold, silver and accessories by the gram): today's gram price per karat, set by the owner, and the prices it makes.
// A piece's price = its weight in grams × its karat's gram price + the workmanship (مصنعية), per gram or per piece, rounded to the pound.
// The prices are WRITTEN to the products and their sizes (ShopProducts.Price, ShopVariants.Price), in the same transaction as the gram
// prices, so the page, the bag, the assistant and the order all read one stored number; checkout is not changed and charges the stored
// price as always (and refuses an order whose total moved since the customer saw it: ShopOrders "changed").
// The product's own fields (look meta "extras", ShopProducts.Extra): kr = karat ("24", "21", "18", "925"), gw = weight in grams,
// wk = workmanship, wkt = "g" per gram (default) or "p" per piece, wk0 = the workmanship before a discount (makes the old price),
// vw = [{ v: an option's value, g: its weight }] for sizes that weigh differently (a value not listed = the product's weight).
// A product without kr/gw, or with a karat the owner gave no price for, keeps the price the owner typed.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;

namespace RiwaqChat
{
    public static class ShopGold
    {
        public static readonly string[] Karats = { "24", "21", "18", "925" };

        // settings "gold": { p: { "21": 4200, ... }, at: "2026-12-10T09:00:00Z" }; for the page: { p, at (unix) } or null
        public static Dictionary<string, decimal> Prices(Dictionary<string, object> settings)
        {
            var p = ShopJson.Sub(ShopJson.Sub(settings, "gold"), "p"); var d = new Dictionary<string, decimal>();
            foreach (var k in Karats) { var v = ShopJson.Dec(ShopJson.At(p, k)); if (v > 0) d[k] = v; }
            return d;
        }
        public static object Public(Dictionary<string, object> settings)
        {
            var d = Prices(settings); if (d.Count == 0) return null;
            DateTime at; var s = ShopJson.Str(ShopJson.At(ShopJson.Sub(settings, "gold"), "at"), 40);
            long u = DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at) ? ShopView.Unix(at) : 0;
            return new Dictionary<string, object> { { "p", d.ToDictionary(x => x.Key, x => (object)x.Value) }, { "at", u } };
        }
        // the assistant (ShopBot.Prompt): today's gram prices and when they were set, so «الجرام بكام النهارده؟» has its answer.
        // "" when the owner set none (any store: only «عيار» has the box). The piece prices themselves come from the products tool.
        public static string BotLine(Shop sh)
        {
            var d = Prices(sh.Settings); if (d.Count == 0) return "";
            DateTime at; var s = ShopJson.Str(ShopJson.At(ShopJson.Sub(sh.Settings, "gold"), "at"), 40);
            var when = DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at) ? ShopPromo.Local(at).Replace("T", " ") : "";
            return "سعر الجرام اللي صاحب المتجر كاتبه" + (when.Length > 0 ? " (آخر تحديث " + when + ")" : "") + ": "
                + string.Join("، ", d.Select(x => (x.Key == "925" ? "فضة 925" : "عيار " + x.Key) + " " + ShopOrders.Money(x.Value)))
                + ". سعر كل قطعة محسوب منه (الوزن × سعر جرام العيار + المصنعية) ومكتوب عليها في أداة المنتجات: قول سعر القطعة من الأداة، وماتحسبش سعر بنفسك.\n";
        }

        // the settings keep "gold" whatever else the owner saves (only Save changes it)
        public static object Keep(Dictionary<string, object> old) { var g = ShopJson.Sub(old, "gold"); return g.Count > 0 ? g : null; }

        public static decimal Price(decimal grams, decimal gram, decimal work, bool perPiece)
        {
            var v = grams * gram + (perPiece ? work : work * grams);
            return Math.Round(v, 0, MidpointRounding.AwayFromZero);
        }

        // «حدّث سعر الجرام»: the owner's new gram prices, then every gold piece priced again. Returns how many products changed.
        public static int Save(SqlConnection c, Shop sh, Dictionary<string, object> b)
        {
            var src = ShopJson.Sub(b, "p"); var p = new Dictionary<string, object>();
            foreach (var k in Karats)
            {
                var v = ShopJson.Dec(ShopJson.At(src, k)); if (v <= 0) continue;
                if (v > 100000) throw new ShopException("gold", "سعر الجرام ده كبير أوي. راجعه.");
                p[k] = Math.Round(v, 2);
            }
            if (p.Count == 0) throw new ShopException("gold", "اكتب سعر جرام عيار واحد على الأقل.");
            var set = sh.Settings; set["gold"] = new Dictionary<string, object> { { "p", p }, { "at", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) } };
            int n;
            using (var tx = c.BeginTransaction())
            {
                sh.SettingsJson = ShopJson.Write(set);
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Shops SET Settings=@v WHERE StoreId=@s", "@v", sh.SettingsJson, "@s", sh.StoreId)) { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                n = Reprice(c, tx, sh.StoreId, Prices(set), 0);
                tx.Commit();
            }
            Shops.Bump(c, sh.StoreId);
            return n;
        }

        // inside a product's save (the owner's form, a file, the chat, the sample store), before it commits: a gold piece takes its price
        // from the gram price, so the row is never stored with another one
        public static void InSave(SqlConnection c, SqlTransaction tx, Shop sh, int productId)
        {
            var g = Prices(sh.Settings); if (g.Count > 0 && productId > 0) Reprice(c, tx, sh.StoreId, g, productId);
        }

        class Row { public int Id; public decimal Price; public decimal? Old; public Dictionary<string, object> X; }
        static int Reprice(SqlConnection c, SqlTransaction tx, int storeId, Dictionary<string, decimal> gram, int only)
        {
            var rows = new List<Row>();
            using (var cmd = Db.Cmd(c, "SELECT Id, Price, OldPrice, Extra FROM dbo.ShopProducts WITH (UPDLOCK) WHERE StoreId=@s AND Extra LIKE '%\"kr\"%'" + (only > 0 ? " AND Id=@p" : ""), "@s", storeId, "@p", only))
            {
                cmd.Transaction = tx;
                using (var r = cmd.ExecuteReader()) while (r.Read()) rows.Add(new Row { Id = (int)r[0], Price = (decimal)r[1], Old = r.IsDBNull(2) ? (decimal?)null : (decimal)r[2], X = ShopJson.Obj(r.IsDBNull(3) ? "" : (string)r[3]) });
            }
            int n = 0;
            foreach (var p in rows)
            {
                string kr = ShopJson.Str(ShopJson.At(p.X, "kr"), 6); decimal gw = ShopJson.Dec(ShopJson.At(p.X, "gw")), gp;
                if (gw <= 0 || gw > 100000 || !gram.TryGetValue(kr, out gp)) continue;
                decimal wk = Math.Max(0, ShopJson.Dec(ShopJson.At(p.X, "wk"))), wk0 = Math.Max(0, ShopJson.Dec(ShopJson.At(p.X, "wk0"))); bool per = ShopJson.Str(ShopJson.At(p.X, "wkt"), 2) == "p";
                Func<decimal, decimal> now = g => Clamp(Price(g, gp, wk, per)); Func<decimal, decimal?> was = g => { if (wk0 <= wk) return null; var o = Clamp(Price(g, gp, wk0, per)); return o > now(g) ? o : (decimal?)null; };
                decimal price = now(gw); decimal? old = was(gw);
                using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopProducts SET Price=@p, OldPrice=@o, UpdatedAt=SYSUTCDATETIME() WHERE StoreId=@s AND Id=@i", "@p", price, "@o", old.HasValue ? (object)old.Value : null, "@s", storeId, "@i", p.Id)) { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                // sizes: one that weighs its own (vw) gets its own price, the rest the product's (NULL = the product's price)
                var w = new Dictionary<string, decimal>();
                foreach (var x in ShopJson.List(ShopJson.At(p.X, "vw")).OfType<Dictionary<string, object>>()) { var v = ShopJson.Str(ShopJson.At(x, "v"), 40); var g = ShopJson.Dec(ShopJson.At(x, "g")); if (v.Length > 0 && g > 0 && g <= 100000 && !w.ContainsKey(v)) w[v] = g; }
                var vars = new List<KeyValuePair<int, string>>();
                using (var cmd = Db.Cmd(c, "SELECT Id, Opts FROM dbo.ShopVariants WHERE StoreId=@s AND ProductId=@p", "@s", storeId, "@p", p.Id)) { cmd.Transaction = tx; using (var r = cmd.ExecuteReader()) while (r.Read()) vars.Add(new KeyValuePair<int, string>((int)r[0], r.IsDBNull(1) ? "" : (string)r[1])); }
                foreach (var v in vars)
                {
                    decimal g = 0; foreach (var part in v.Value.Split('|')) { decimal x; if (w.TryGetValue(part, out x)) { g = x; break; } }
                    object vp = g > 0 ? (object)now(g) : null, vo = g > 0 && was(g).HasValue ? (object)was(g).Value : null;
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopVariants SET Price=@p, OldPrice=@o WHERE StoreId=@s AND Id=@i", "@p", vp, "@o", vo, "@s", storeId, "@i", v.Key)) { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                }
                n++;
            }
            return n;
        }
        static decimal Clamp(decimal v) { return Math.Max(1, Math.Min(5000000, v)); }
    }
}
