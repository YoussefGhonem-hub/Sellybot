using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    // «التقييمات» (the user, 2026-11-30): every review waits for the owner before it shows, wherever it came from.
    // Where they come from (ShopReviews.Src):
    //   site    a buyer, from their order (their account or the WhatsApp link /rate/<token>), ShopReviews.Add
    //   wa      a buyer answering the WhatsApp questions after delivery (Ask/Intercept here)
    //   page    anyone, from the product page («اكتب تقييم»), with a name or «من غير اسم»
    //   link    anyone, from the store's review link the owner shares (<store>/review)
    //   eo      EasyOrders' reviews (products?join=reviews), shopify: the standard product_review metaobjects, file: a CSV/Excel (Judge.me, Loox...)
    // ProductId 0 = a review of the store itself (its dealing and delivery), shown in the home page's «آراء الزباين».
    // Buyer = 1 only when an order proves it (site, wa); the storefront shows «اشترى فعلًا» then.
    public static class ShopRevs
    {
        public const string Schema = @"
IF COL_LENGTH('dbo.ShopReviews', 'Src') IS NULL ALTER TABLE dbo.ShopReviews ADD Src NVARCHAR(8) NOT NULL CONSTRAINT DF_ShopReviews_Src DEFAULT 'site',
  Anon BIT NOT NULL CONSTRAINT DF_ShopReviews_Anon DEFAULT 0, Buyer BIT NOT NULL CONSTRAINT DF_ShopReviews_Buyer DEFAULT 1, Title NVARCHAR(120) NULL, ExtId NVARCHAR(120) NULL;
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_ShopReviews_Order' AND object_id=OBJECT_ID('dbo.ShopReviews') AND has_filter=0)
BEGIN
  DROP INDEX UX_ShopReviews_Order ON dbo.ShopReviews;
  EXEC('CREATE UNIQUE INDEX UX_ShopReviews_Order ON dbo.ShopReviews(OrderId, ProductId) WHERE OrderId > 0');
END
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_ShopReviews_Ext' AND object_id=OBJECT_ID('dbo.ShopReviews'))
  EXEC('CREATE UNIQUE INDEX UX_ShopReviews_Ext ON dbo.ShopReviews(StoreId, ExtId) WHERE ExtId IS NOT NULL');
-- the WhatsApp questions after delivery: which product is asked now (Step = its place in Items; Items.Count = the store itself)
IF OBJECT_ID('dbo.ShopRevAsks') IS NULL
BEGIN
  CREATE TABLE dbo.ShopRevAsks(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, OrderId BIGINT NOT NULL, Phone NVARCHAR(20) NOT NULL,
    Items NVARCHAR(200) NOT NULL, Step INT NOT NULL DEFAULT 0, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), DoneAt DATETIME2 NULL);
  CREATE INDEX IX_ShopRevAsks_Phone ON dbo.ShopRevAsks(StoreId, Phone, Id);
  CREATE UNIQUE INDEX UX_ShopRevAsks_Order ON dbo.ShopRevAsks(OrderId);
END
-- the one reminder (two days after the question, when nothing was answered)
IF COL_LENGTH('dbo.ShopRevAsks', 'RemindedAt') IS NULL ALTER TABLE dbo.ShopRevAsks ADD RemindedAt DATETIME2 NULL;
";
        public static readonly string[] Srcs = { "site", "wa", "page", "link", "eo", "shopify", "file" };
        const int AskDays = 7;      // a WhatsApp answer later than this is the assistant's again
        const int MaxAskItems = 3;  // the products asked about one by one, then the store

        static string T(ShopFrontHandler.Ctx x, string ar, string en) { return x.Lang == "en" ? en : ar; }
        static object Nz(string s) { return string.IsNullOrWhiteSpace(s) ? null : s; }
        static string Clean(string s, int max) { s = Regex.Replace(s ?? "", @"[\u0000-\u0008\u000B\u000C\u000E-\u001F]", "").Trim(); return s.Length > max ? s.Substring(0, max) : s; }
        static string CleanName(string s) { s = Regex.Replace(s ?? "", @"[\u0000-\u001F<>]", "").Trim(); return s.Length > 40 ? s.Substring(0, 40) : s; }
        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }

        public static bool AnyoneOn(Shop sh) { return ShopJson.Bool(ShopJson.At(ShopJson.Sub(sh.Settings, "reviews"), "anyone"), true); }
        public static bool StoreOn(Shop sh) { return ShopJson.Bool(ShopJson.At(ShopJson.Sub(sh.Settings, "reviews"), "store"), true); }

        // ---------- the owner hears of a review that waits ----------
        public static void Waits(SqlConnection c, int storeId, int id, int stars, string about, string name, string text)
        {
            try
            {
                StoreEvents.Fire(c, storeId, "store", "⭐ تقييم " + stars + " من 5 مستني موافقتك", (about ?? "المتجر") + " · " + name + (string.IsNullOrEmpty(text) ? "" : "\n«" + (text.Length > 120 ? text.Substring(0, 120) + "…" : text) + "»"), "/m/reviews", "shop-rev-" + id);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- the storefront: anyone writes a review (do=rv) ----------
        public static void Front(SqlConnection c, ShopFrontHandler.Ctx x, Dictionary<string, object> b, HttpResponse res)
        {
            if (!ShopAccount.ReviewsOn(x.Row) || !AnyoneOn(x.Row)) throw new ShopException("off", T(x, "التقييمات مقفولة في المتجر ده.", "Reviews are off in this store."));
            int pid = Math.Max(0, ShopJson.Int(ShopJson.At(b, "p"))), stars = ShopJson.Int(ShopJson.At(b, "r"));
            ShopProd p = null;
            if (pid > 0 && !x.Data.ById.TryGetValue(pid, out p)) throw new ShopException("not_found", T(x, "المنتج ده مش موجود.", "This product isn't there."));
            if (pid == 0 && !StoreOn(x.Row)) throw new ShopException("off", T(x, "تقييم المتجر مقفول.", "Store reviews are off."));
            if (stars < 1 || stars > 5) throw new ShopException("stars", T(x, "اختار عدد النجوم.", "Choose how many stars."));
            bool anon = ShopJson.Bool(ShopJson.At(b, "anon"));
            string name = CleanName(ShopJson.Str(ShopJson.At(b, "name"), 60)), text = Clean(ShopJson.Str(ShopJson.At(b, "t"), 1200), 1000), title = Clean(ShopJson.Str(ShopJson.At(b, "ti"), 160), 120);
            if (!anon && name.Length < 2) throw new ShopException("name", T(x, "اكتب اسمك، أو علّم على «من غير اسم».", "Write your name, or tick “without my name”."));
            if (x.Preview) { Web.Json(res, 200, D("ok", true, "wait", true)); return; }
            // a robot fills every field it sees, a person never sees this one: said yes, kept nothing
            if (ShopJson.Str(ShopJson.At(b, "hp"), 50).Length > 0) { Web.Json(res, 200, D("ok", true, "wait", true)); return; }
            int sid = x.Row.StoreId;
            if (!Web.Allow("shop-rvp:" + sid + ":" + x.Ip, 6, TimeSpan.FromHours(1)) || !Web.Allow("shop-rvp:" + sid, 300, TimeSpan.FromDays(1)))
                throw new ShopException("too_many", T(x, "تقييمات كتير من هنا. جرّب بعد شوية.", "Too many reviews from here. Try again later."));
            string src = ShopJson.Str(ShopJson.At(b, "src"), 8) == "link" ? "link" : "page";
            int id;
            using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.ShopReviews(StoreId, ProductId, OrderId, Phone, Name, Stars, Text, Title, Status, Src, Anon, Buyer) OUTPUT INSERTED.Id
                VALUES(@s, @p, 0, '', @n, @r, @t, @ti, 'new', @src, @a, 0)", "@s", sid, "@p", pid, "@n", anon && name.Length < 2 ? "زبون" : name, "@r", stars, "@t", Nz(text), "@ti", Nz(title), "@src", src, "@a", anon))
                id = (int)cmd.ExecuteScalar();
            Waits(c, sid, id, stars, p == null ? "المتجر" : "«" + p.Name + "»", anon ? "من غير اسم" : name, text);
            if (stars <= 2) ShopHooks.Tell(sid, "review", "⭐ *تقييم " + stars + " من 5* على " + (p == null ? "المتجر" : "«" + p.Name + "»") + " من صفحة المتجر\n" + (anon ? "من غير اسم" : name) + (text.Length > 0 ? "\n«" + (text.Length > 300 ? text.Substring(0, 300) + "…" : text) + "»" : "") + "\n\nمش هيظهر غير لما توافق عليه من «متجري» › «التقييمات».", "rv-" + id);
            Web.Json(res, 200, D("ok", true, "wait", true));
        }

        // ---------- what the storefront shows ----------
        // the store's own reviews (ProductId 0): its numbers, for the home page and the /review page
        public static void LoadStore(SqlConnection c, ShopData d)
        {
            var s = new int[5]; bool any = false;
            using (var cmd = Db.Cmd(c, "SELECT Stars, COUNT(*) FROM dbo.ShopReviews WHERE StoreId=@s AND ProductId=0 AND Status='shown' GROUP BY Stars", "@s", d.Row.StoreId)) using (var r = cmd.ExecuteReader())
                while (r.Read()) { int k = (int)r[0]; if (k >= 1 && k <= 5) { s[k - 1] = (int)r[1]; any = true; } }
            d.StoreStars = any ? s : null;
            // every shown review (the store's and the products'): the home page lists both, so its numbers count both
            var a = new int[5]; bool anyA = false;
            using (var cmd = Db.Cmd(c, "SELECT Stars, COUNT(*) FROM dbo.ShopReviews WHERE StoreId=@s AND Status='shown' GROUP BY Stars", "@s", d.Row.StoreId)) using (var r = cmd.ExecuteReader())
                while (r.Read()) { int k = (int)r[0]; if (k >= 1 && k <= 5) { a[k - 1] = (int)r[1]; anyA = true; } }
            d.AllStars = anyA ? a : null;
        }
        public static Dictionary<string, object> StoreJson(ShopData d)
        {
            var s = d.StoreStars; int n = s == null ? 0 : s.Sum(); double avg = n == 0 ? 0 : Math.Round(s.Select((v, i) => (double)v * (i + 1)).Sum() / n, 1);
            var al = d.AllStars; int an = al == null ? 0 : al.Sum(); double aavg = an == 0 ? 0 : Math.Round(al.Select((v, i) => (double)v * (i + 1)).Sum() / an, 1);
            return D("rt", avg, "rv", n, "rs", s ?? new int[5], "at", aavg, "av", an, "as", al ?? new int[5], "on", ShopAccount.ReviewsOn(d.Row) && StoreOn(d.Row), "any", ShopAccount.ReviewsOn(d.Row) && AnyoneOn(d.Row));
        }
        // /_d/rvs-<product (0 = the store)>-<page>-<sort n|h|l|p>-<version>.json: ten at a time
        public static Dictionary<string, object> Page(SqlConnection c, int storeId, int productId, int page, string sort)
        {
            string order = sort == "h" ? "Stars DESC, Id DESC" : sort == "l" ? "Stars ASC, Id DESC" : sort == "p" ? "CASE WHEN Pics IS NULL THEN 1 ELSE 0 END, Id DESC" : "Id DESC";
            var l = new List<object>(); int n = 0;
            using (var cmd = Db.Cmd(c, "SELECT Name, Opts, Stars, Text, Pics, Reply, CreatedAt, Anon, Buyer, Title, Src FROM dbo.ShopReviews WHERE StoreId=@s AND ProductId=@p AND Status='shown' ORDER BY " + order + " OFFSET @o ROWS FETCH NEXT 11 ROWS ONLY",
                "@s", storeId, "@p", productId, "@o", Math.Max(0, page - 1) * 10)) using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    if (++n > 10) break;
                    bool anon = (bool)r["Anon"];
                    l.Add(D("n", anon ? "" : (string)r["Name"], "anon", anon, "b", (bool)r["Buyer"], "ti", r["Title"] as string ?? "", "o", r["Opts"] as string ?? "", "r", (int)r["Stars"], "t", r["Text"] as string ?? "",
                        "im", (r["Pics"] as string ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), "re", r["Reply"] as string ?? "", "at", ShopView.Unix(DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc))));
                }
            return D("l", l, "more", n > 10);
        }

        // ---------- the owner: «التقييمات» ----------
        const int Per = 10;
        public static object List(SqlConnection c, Shop sh, Func<string, string> q)
        {
            string st = q("st") ?? "", k = q("k") ?? "", src = q("src") ?? "", text = (q("q") ?? "").Trim(); int stars = 0, page = 1;
            int.TryParse(q("r") ?? "", out stars); int.TryParse(q("pg") ?? "", out page); page = Math.Max(1, page);
            if (st != "new" && st != "shown" && st != "hidden") st = ""; if (k != "p" && k != "s") k = ""; if (!Srcs.Contains(src)) src = ""; if (stars < 1 || stars > 5) stars = 0; if (text.Length > 60) text = text.Substring(0, 60);
            var d = ShopCache.Get(c, sh);
            // a search by a product's name: its ids
            var pids = text.Length >= 2 ? d.Products.Where(p => (p.Name ?? "").IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0).Select(p => p.Id).Take(200).ToList() : new List<int>();
            string where = "r.StoreId=@s AND (@st='' OR r.Status=@st) AND (@k='' OR (@k='s' AND r.ProductId=0) OR (@k='p' AND r.ProductId>0)) AND (@src='' OR r.Src=@src) AND (@r=0 OR r.Stars=@r)" +
                (text.Length > 0 ? " AND (r.Name LIKE @q OR r.Text LIKE @q OR r.Title LIKE @q OR r.Phone LIKE @q" + (pids.Count > 0 ? " OR r.ProductId IN (" + string.Join(",", pids) + ")" : "") + ")" : "");
            var args = new object[] { "@s", sh.StoreId, "@st", st, "@k", k, "@src", src, "@r", stars, "@q", "%" + text.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%", "@o", 0 };
            var l = new List<object>(); int found = 0;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.ShopReviews r WHERE " + where, args)) found = (int)cmd.ExecuteScalar();
            // 10 a page (the user, 2026-12-13); a page past the end (the last ones were hidden or deleted) is the last page
            int pages = Math.Max(1, (found + Per - 1) / Per); page = Math.Min(page, pages); args[args.Length - 1] = (page - 1) * Per;
            using (var cmd = Db.Cmd(c, "SELECT r.*, o.No AS No FROM dbo.ShopReviews r LEFT JOIN dbo.ShopOrders o ON o.Id=r.OrderId WHERE " + where +
                " ORDER BY CASE WHEN r.Status='new' THEN 0 ELSE 1 END, r.Id DESC OFFSET @o ROWS FETCH NEXT " + Per + " ROWS ONLY", args)) using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    int pid = (int)r["ProductId"]; ShopProd p = null; if (pid > 0) d.ById.TryGetValue(pid, out p);
                    l.Add(D("id", (int)r["Id"], "product", pid, "pn", pid == 0 ? "" : p == null ? "منتج اتمسح" : p.Name, "im", p == null || p.Pics.Count == 0 ? "" : p.Pics[0].Path,
                        "name", (string)r["Name"], "anon", (bool)r["Anon"], "buyer", (bool)r["Buyer"], "src", (string)r["Src"], "phone", (string)r["Phone"], "opts", r["Opts"] as string ?? "",
                        "r", (int)r["Stars"], "ti", r["Title"] as string ?? "", "t", r["Text"] as string ?? "", "pics", (r["Pics"] as string ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                        "st", (string)r["Status"], "reply", r["Reply"] as string ?? "", "no", r["No"] is int ? r["No"] : 0, "order", Convert.ToInt64(r["OrderId"]),
                        "at", ShopView.Unix(DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc))));
                }
            // the tiles: every review, shown, waiting, hidden, the average of the shown ones and how many of each star
            int all = 0, shown = 0, waiting = 0, hidden = 0; double avg = 0; var hist = new int[5]; var bySrc = new Dictionary<string, object>();
            using (var cmd = Db.Cmd(c, @"SELECT COUNT(*), SUM(CASE WHEN Status='shown' THEN 1 ELSE 0 END), SUM(CASE WHEN Status='new' THEN 1 ELSE 0 END), SUM(CASE WHEN Status='hidden' THEN 1 ELSE 0 END),
                AVG(CASE WHEN Status='shown' THEN CAST(Stars AS FLOAT) END) FROM dbo.ShopReviews WHERE StoreId=@s", "@s", sh.StoreId)) using (var r = cmd.ExecuteReader())
                if (r.Read()) { all = (int)r[0]; shown = r[1] is int ? (int)r[1] : 0; waiting = r[2] is int ? (int)r[2] : 0; hidden = r[3] is int ? (int)r[3] : 0; avg = r[4] is double ? (double)r[4] : 0; }
            using (var cmd = Db.Cmd(c, "SELECT Stars, COUNT(*) FROM dbo.ShopReviews WHERE StoreId=@s AND Status='shown' GROUP BY Stars", "@s", sh.StoreId)) using (var r = cmd.ExecuteReader())
                while (r.Read()) { int s = (int)r[0]; if (s >= 1 && s <= 5) hist[s - 1] = (int)r[1]; }
            using (var cmd = Db.Cmd(c, "SELECT Src, COUNT(*) FROM dbo.ShopReviews WHERE StoreId=@s GROUP BY Src", "@s", sh.StoreId)) using (var r = cmd.ExecuteReader())
                while (r.Read()) bySrc[(string)r[0]] = (int)r[1];
            var s0 = Db.StoreById(c, sh.StoreId);
            return D("list", l, "found", found, "page", page, "pages", pages, "size", Per, "n", shown, "avg", Math.Round(avg, 1), "all", all, "waiting", waiting, "hidden", hidden, "hist", hist, "bySrc", bySrc,
                "link", sh.Url + "/review", "eo", s0 != null && EasyOrders.Connected(s0), "shopify", s0 != null && ShopifyAdmin.For(s0) != null);
        }
        // one or many: shown / hidden, a reply, or deleted (never a buyer's: the owner hides it instead)
        public static void Do(SqlConnection c, Shop sh, Dictionary<string, object> b)
        {
            var ids = ShopJson.List(ShopJson.At(b, "ids")).Select(v => ShopJson.Int(v)).Where(v => v > 0).Take(500).ToList();
            int one = ShopJson.Int(ShopJson.At(b, "id")); if (one > 0) ids.Add(one);
            if (ids.Count == 0) return;
            string st = ShopJson.Str(ShopJson.At(b, "st"), 8), inList = string.Join(",", ids.Distinct());
            if (st == "shown" || st == "hidden")
                using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopReviews SET Status=@t, ShownAt=CASE WHEN @t='shown' THEN SYSUTCDATETIME() ELSE ShownAt END WHERE StoreId=@s AND Id IN (" + inList + ")", "@t", st, "@s", sh.StoreId)) cmd.ExecuteNonQuery();
            if (st == "del")
                using (var cmd = Db.Cmd(c, "DELETE FROM dbo.ShopReviews WHERE StoreId=@s AND Buyer=0 AND Id IN (" + inList + ")", "@s", sh.StoreId)) cmd.ExecuteNonQuery();
            if (b.ContainsKey("reply") && ids.Count == 1)
                using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopReviews SET Reply=@r WHERE Id=@i AND StoreId=@s", "@r", Nz(Clean(ShopJson.Str(ShopJson.At(b, "reply"), 600), 500)), "@i", ids[0], "@s", sh.StoreId)) cmd.ExecuteNonQuery();
            Shops.Bump(c, sh.StoreId);
        }

        // ---------- imports: EasyOrders, Shopify, a file ----------
        public class Ext { public string Id, Product, Handle, Name, Title, Text, Reply; public int Stars; public DateTime? At; }

        static string Norm(string s) { s = Regex.Replace((s ?? "").ToLowerInvariant(), @"[ً-ْـ]", ""); s = s.Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ة', 'ه').Replace('ى', 'ي'); return Regex.Replace(s, @"[^\p{L}\p{N}]+", " ").Trim(); }
        // the «متجري» product a review of another store's product belongs to: the same name, else the same slug or handle
        static int Match(ShopData d, string name, string handle)
        {
            string n = Norm(name), h = (handle ?? "").Trim().ToLowerInvariant();
            if (n.Length > 0) { var p = d.Products.FirstOrDefault(x => Norm(x.Name) == n || (!string.IsNullOrEmpty(x.NameEn) && Norm(x.NameEn) == n)); if (p != null) return p.Id; }
            if (h.Length > 0) { var p = d.Products.FirstOrDefault(x => string.Equals(x.Slug, h, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Sku, h, StringComparison.OrdinalIgnoreCase)); if (p != null) return p.Id; }
            return -1;
        }
        // kept waiting for the owner; the same review twice is never added (ExtId); store = a review with no product (only files have those)
        public static Dictionary<string, object> Save(SqlConnection c, Shop sh, string src, List<Ext> list)
        {
            ShopCache.Forget(sh.StoreId); var d = ShopCache.Get(c, sh);
            int added = 0, had = 0, noProduct = 0; var missing = new List<string>();
            foreach (var e in list.Take(5000))
            {
                if (e.Stars < 1 || e.Stars > 5) continue;
                int pid = (string.IsNullOrWhiteSpace(e.Product) && string.IsNullOrWhiteSpace(e.Handle)) ? (src == "file" ? 0 : -1) : Match(d, e.Product, e.Handle);
                if (pid < 0) { noProduct++; var m = (e.Product ?? e.Handle ?? "").Trim(); if (m.Length > 0 && missing.Count < 8 && !missing.Contains(m)) missing.Add(m); continue; }
                string ext = src + ":" + (string.IsNullOrEmpty(e.Id) ? Sha(pid + "|" + e.Name + "|" + e.Stars + "|" + e.Text + "|" + e.Title) : e.Id);
                if (ext.Length > 120) ext = ext.Substring(0, 120);
                string name = CleanName(e.Name); bool anon = name.Length < 2;
                using (var cmd = Db.Cmd(c, @"IF EXISTS (SELECT 1 FROM dbo.ShopReviews WHERE StoreId=@s AND ExtId=@x) SELECT 0 ELSE BEGIN
                    INSERT INTO dbo.ShopReviews(StoreId, ProductId, OrderId, Phone, Name, Stars, Text, Title, Reply, Status, Src, Anon, Buyer, ExtId, CreatedAt) VALUES(@s, @p, 0, '', @n, @r, @t, @ti, @re, 'new', @src, @a, 0, @x, @at); SELECT 1 END",
                    "@s", sh.StoreId, "@x", ext, "@p", pid, "@n", anon ? "زبون" : name, "@r", e.Stars, "@t", Nz(Clean(e.Text, 1000)), "@ti", Nz(Clean(e.Title, 120)), "@re", Nz(Clean(e.Reply, 500)), "@src", src, "@a", anon,
                    "@at", e.At.HasValue && e.At.Value < DateTime.UtcNow && e.At.Value > new DateTime(2000, 1, 1) ? e.At.Value : DateTime.UtcNow))
                    if ((int)cmd.ExecuteScalar() == 1) added++; else had++;
            }
            if (added > 0) StoreEvents.Fire(c, sh.StoreId, "store", "⭐ " + added + " تقييم اتنقلوا ومستنيين موافقتك", src == "eo" ? "من إيزي أوردرز" : src == "shopify" ? "من شوبيفاي" : "من الملف", "/m/reviews", "shop-rev-imp-" + src + "-" + DateTime.UtcNow.Ticks);
            return D("ok", true, "added", added, "had", had, "noProduct", noProduct, "missing", missing);
        }
        static string Sha(string s) { using (var h = System.Security.Cryptography.SHA256.Create()) return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(s ?? "")).Take(12).Select(x => x.ToString("x2"))); }

        // «انقل التقييمات»: from the store's EasyOrders or Shopify; the network first, with no connection held
        public static Func<Task> Import(SqlConnection c, StoreInfo s, Shop sh, Dictionary<string, object> b, HttpResponse res)
        {
            string from = ShopJson.Str(ShopJson.At(b, "from"), 10);
            if (!Web.Allow("shop-rvimp:" + s.Id, 10, TimeSpan.FromHours(1))) throw new ShopException("many", "نقلت كتير في ساعة. استنى شوية.");
            if (from == "eo")
            {
                var k = EasyOrders.For(s); if (k == null) throw new ShopException("no_eo", "متجرك مش مربوط بإيزي أوردرز. اربطه الأول من «ربط متجرك».");
                int sid = s.Id;
                return async () =>
                {
                    var list = new List<Ext>();
                    try
                    {
                        for (int page = 1; page <= 60; page++)
                        {
                            var j = await EasyOrders.ReviewsPage(k, page);
                            JsonElement data; if (!j.TryGetProperty("data", out data) || data.ValueKind != JsonValueKind.Array) break;
                            foreach (var p in data.EnumerateArray())
                            {
                                JsonElement rv; if (!p.TryGetProperty("reviews", out rv) || rv.ValueKind != JsonValueKind.Array) continue;
                                foreach (var r in rv.EnumerateArray())
                                    list.Add(new Ext { Id = Js(r, "id"), Product = Js(p, "name"), Handle = Js(p, "slug"), Name = Js(r, "user_name"), Text = Js(r, "comment"), Stars = JsInt(r, "rating"), At = JsDate(r, "created_at") });
                            }
                            JsonElement tp; int pages = j.TryGetProperty("totalPages", out tp) && tp.ValueKind == JsonValueKind.Number ? tp.GetInt32() : 1;
                            if (page >= pages) break;
                        }
                    }
                    catch (EoException ex) { throw new ShopException("eo", "إيزي أوردرز مارضيش يدّينا التقييمات: " + ex.Message); }
                    using (var c2 = Db.Open()) { var sh2 = Shops.ByStore(c2, sid); var r2 = Save(c2, sh2, "eo", list); r2["read"] = list.Count; Web.Json(res, 200, r2); }
                };
            }
            if (from == "shopify")
            {
                var k = ShopifyAdmin.For(s); if (k == null) throw new ShopException("no_shopify", "متجرك مش مربوط بشوبيفاي ربط كامل (Client ID والـ secret). اربطه الأول.");
                int sid = s.Id;
                return async () =>
                {
                    var list = new List<Ext>();
                    var tok = await ShopifyAdmin.Token(k);
                    if (!ShopifyAdmin.Has(tok.Scopes, "read_metaobjects"))
                        throw new ShopException("scope", "تطبيقك على شوبيفاي ناقصه صلاحية read_metaobjects عشان نقرا التقييمات. ضيفها في «Scopes» واعمل Release للنسخة ووافق عليها، وجرّب تاني. ولو تطبيق التقييمات عندك مش بيبعت تقييماته لشوبيفاي، نزّلها منه ملف CSV وارفعه هنا.");
                    const string q = "query($cursor:String){ metaobjects(type:\"product_review\", first:100, after:$cursor) { pageInfo { hasNextPage endCursor } nodes { id " +
                        "rating: field(key:\"rating\") { value } title: field(key:\"title\") { value } body: field(key:\"body\") { value } name: field(key:\"author_display_name\") { value } " +
                        "at: field(key:\"submitted_at\") { value } reply: field(key:\"merchant_reply\") { value } product: field(key:\"product\") { reference { ... on Product { title handle } } } } } }";
                    string cursor = null;
                    for (int page = 0; page < 60; page++)
                    {
                        var g = await ShopifyAdmin.Query(k, q, new { cursor }, CancellationToken.None);
                        JsonElement mo; if (!g.Data.TryGetProperty("metaobjects", out mo) || mo.ValueKind != JsonValueKind.Object) break;
                        foreach (var n in mo.GetProperty("nodes").EnumerateArray())
                        {
                            var e = new Ext { Id = Js(n, "id"), Title = Fv(n, "title"), Text = Fv(n, "body"), Name = Fv(n, "name"), Reply = Fv(n, "reply") };
                            DateTime at; if (DateTime.TryParse(Fv(n, "at"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at)) e.At = at;
                            // rating = {"scale_min":"1.0","scale_max":"5.0","value":"4.0"}: put on 1..5
                            try { using (var rj = JsonDocument.Parse(Fv(n, "rating") ?? "{}")) { double v = double.Parse(Js(rj.RootElement, "value") ?? "0", CultureInfo.InvariantCulture), mx = double.Parse(Js(rj.RootElement, "scale_max") ?? "5", CultureInfo.InvariantCulture); e.Stars = (int)Math.Round(mx > 0 ? v * 5 / mx : v); } } catch (Exception) { }
                            JsonElement pf, rf; if (n.TryGetProperty("product", out pf) && pf.ValueKind == JsonValueKind.Object && pf.TryGetProperty("reference", out rf) && rf.ValueKind == JsonValueKind.Object) { e.Product = Js(rf, "title"); e.Handle = Js(rf, "handle"); }
                            list.Add(e);
                        }
                        var pi = mo.GetProperty("pageInfo"); if (pi.GetProperty("hasNextPage").ValueKind != JsonValueKind.True) break; cursor = Js(pi, "endCursor");
                    }
                    using (var c2 = Db.Open()) { var sh2 = Shops.ByStore(c2, sid); var r2 = Save(c2, sh2, "shopify", list); r2["read"] = list.Count; Web.Json(res, 200, r2); }
                };
            }
            throw new ShopException("from", "اختار تنقل منين.");
        }
        static string Js(JsonElement e, string k) { JsonElement v; if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(k, out v)) return null; return v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Number ? v.GetRawText() : null; }
        static int JsInt(JsonElement e, string k) { double v; return double.TryParse(Js(e, k) ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? (int)Math.Round(v) : 0; }
        static DateTime? JsDate(JsonElement e, string k) { DateTime t; return DateTime.TryParse(Js(e, k) ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t) ? t : (DateTime?)null; }
        static string Fv(JsonElement n, string k) { JsonElement f; return n.TryGetProperty(k, out f) && f.ValueKind == JsonValueKind.Object ? Js(f, "value") : null; }

        // a CSV or Excel the owner exported from Judge.me, Loox, Shopify's Product Reviews or wrote: the columns found by their names
        static readonly Dictionary<string, string[]> Cols = new Dictionary<string, string[]>
        {
            { "r", new[] { "rating", "stars", "star", "score", "review_score", "التقييم", "النجوم", "نجوم" } },
            { "t", new[] { "body", "review", "review_body", "content", "comment", "review_content", "text", "الرأي", "الرأى", "التعليق", "الكلام", "التقييم بالكلام" } },
            { "ti", new[] { "title", "review_title", "headline", "العنوان" } },
            { "n", new[] { "reviewer_name", "author", "name", "full_name", "nickname", "customer", "customer_name", "الاسم", "اسم الزبون" } },
            { "p", new[] { "product_title", "product", "product_name", "productname", "المنتج", "اسم المنتج" } },
            { "h", new[] { "product_handle", "handle", "product_id", "sku", "productid", "كود المنتج" } },
            { "d", new[] { "review_date", "created_at", "date", "submitted_at", "التاريخ" } },
            { "re", new[] { "reply", "merchant_reply", "store_reply", "رد المتجر", "الرد" } },
            { "s", new[] { "state", "status", "published", "curated" } },
        };
        public static void ImportFile(SqlConnection c, StoreInfo s, Shop sh, byte[] data, string ext, HttpResponse res)
        {
            List<string[]> rows;
            try { rows = ext == ".xlsx" ? Crm.Sheet(data) : Crm.Csv(Extract.PlainText(data)); } catch (Exception) { throw new ShopException("bad", "الملف مش بيتقري. احفظه CSV أو Excel (xlsx) وجرّب تاني."); }
            var col = new Dictionary<string, int>(); int head = -1;
            for (int i = 0; i < Math.Min(8, rows.Count) && head < 0; i++)
            {
                col.Clear();
                for (int j = 0; j < rows[i].Length; j++) { var h = Regex.Replace((rows[i][j] ?? "").Trim().ToLowerInvariant(), @"\s+", "_").Replace("_", " ").Trim(); foreach (var kv in Cols) if (!col.ContainsKey(kv.Key) && kv.Value.Any(x => x.Replace("_", " ") == h)) col[kv.Key] = j; }
                if (col.ContainsKey("r")) head = i;
            }
            if (head < 0) throw new ShopException("head", "الملف محتاج عمود للتقييم بالنجوم (rating أو «التقييم»)، ومعاه الكلام واسم الزبون واسم المنتج.");
            Func<string[], string, string> cell = (r, k) => { int j; return col.TryGetValue(k, out j) && j < r.Length ? (r[j] ?? "").Trim() : ""; };
            var list = new List<Ext>();
            foreach (var r in rows.Skip(head + 1))
            {
                if (r.All(string.IsNullOrWhiteSpace)) continue;
                var st = cell(r, "s").ToLowerInvariant(); if (st == "spam" || st == "rejected" || st == "archived") continue;
                double v; if (!double.TryParse(ShopJson.Digits(cell(r, "r")), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue;
                var e = new Ext { Stars = (int)Math.Round(v > 5 ? v / 20 : v), Text = cell(r, "t"), Title = cell(r, "ti"), Name = cell(r, "n"), Product = cell(r, "p"), Handle = cell(r, "h"), Reply = cell(r, "re") };
                DateTime at; if (DateTime.TryParse(cell(r, "d"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at)) e.At = at;
                list.Add(e);
            }
            if (list.Count == 0) throw new ShopException("empty", "مالقيناش في الملف تقييمات بنجوم من 1 لـ 5.");
            var r2 = Save(c, sh, "file", list); r2["read"] = list.Count; Web.Json(res, 200, r2);
        }

        // ---------- WhatsApp: the questions after delivery, answered in the chat ----------
        // The first question goes with the job (ShopReviews.Asks): the order's first product. Each answer with a number 1..5
        // is that product's review (the rest of the message = its words); then the next product, then the store; then thanks.
        // A message with no number while asked goes to the assistant as usual.
        public static string FirstQuestion(Shop sh, ShopOrder o, List<ShopOrderItem> items, string link, bool en)
        {
            string name = en && !string.IsNullOrEmpty(sh.NameEn) ? sh.NameEn : sh.Name, first = o.Name.Trim().Split(' ')[0];
            var it = items[0];
            return en
                ? "Hi " + first + " 👋\nYour order " + o.NoText + " from *" + name + "* arrived. Your opinion matters to us 🙏\n\n🛍️ *" + it.Name + "*" + (string.IsNullOrEmpty(it.Opts) ? "" : " (" + it.Opts + ")") +
                  "\nRate it from 1 to 5 ⭐ and write what you think in the same message, e.g. *5 great quality*" + (items.Count > 1 ? "\nThen we'll ask about the rest of your order." : "") + "\n\nTo add pictures: " + link + "\n\n_Reply “stop” if you don't want such messages._"
                : "أهلًا " + first + " 👋\nأوردرك " + o.NoText + " من *" + name + "* وصلك. يهمنا رأيك 🙏\n\n🛍️ *" + it.Name + "*" + (string.IsNullOrEmpty(it.Opts) ? "" : " (" + it.Opts + ")") +
                  "\nالتقييم من 1 لـ 5 ⭐ ومعاه رأيك في نفس الرسالة، مثلًا: *5 الخامة حلوة والمقاس مظبوط*" + (items.Count > 1 ? "\nوبعده هنسألك عن باقي أوردرك." : "") + "\n\nولإضافة صور: " + link + "\n\n" + Carts.StopLine;   // no gendered verb (Carts.StopLine)
        }
        public static List<ShopOrderItem> AskItems(ShopOrder o) { return o.Items.Where(i => i.ProductId > 0 && i.Qty > i.Returned).GroupBy(i => i.ProductId).Select(g => g.First()).Take(MaxAskItems).ToList(); }
        public static void Asked(SqlConnection c, ShopOrder o, List<ShopOrderItem> items)
        {
            using (var cmd = Db.Cmd(c, "IF NOT EXISTS (SELECT 1 FROM dbo.ShopRevAsks WHERE OrderId=@o) INSERT INTO dbo.ShopRevAsks(StoreId, OrderId, Phone, Items) VALUES(@s, @o, @p, @i)",
                "@s", o.StoreId, "@o", o.Id, "@p", o.Phone, "@i", string.Join(",", items.Select(i => i.ProductId)))) cmd.ExecuteNonQuery();
        }

        // «ولو نسي، بيفكّره مرة»: two days after the first question, nothing answered (no review of that order at all, not even
        // from the /rate/ link): one reminder, the same question. Never a second one; claimed before sending, like the ask.
        public static async Task Remind(SqlConnection c, CancellationToken ct)
        {
            var due = new List<int>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP 40 a.Id FROM dbo.ShopRevAsks a WHERE a.DoneAt IS NULL AND a.Step=0 AND a.RemindedAt IS NULL
                AND a.At < DATEADD(DAY,-2,SYSUTCDATETIME()) AND a.At > DATEADD(DAY,-6,SYSUTCDATETIME())
                AND NOT EXISTS (SELECT 1 FROM dbo.ShopReviews r WHERE r.OrderId=a.OrderId) ORDER BY a.Id")) using (var r = cmd.ExecuteReader()) while (r.Read()) due.Add((int)r[0]);
            foreach (var id in due)
            {
                if (ct.IsCancellationRequested) return;
                int sid; long oid; string items;
                using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopRevAsks SET RemindedAt=SYSUTCDATETIME() OUTPUT INSERTED.StoreId, INSERTED.OrderId, INSERTED.Items WHERE Id=@i AND RemindedAt IS NULL", "@i", id))
                using (var r = cmd.ExecuteReader()) { if (!r.Read()) continue; sid = (int)r[0]; oid = Convert.ToInt64(r[1]); items = (string)r[2]; }
                var s = Db.StoreById(c, sid); var sh = Shops.ByStore(c, sid); if (s == null || sh == null) continue;
                if (!Shops.Open(c, s, sh) || !ShopAccount.ReviewsOn(sh) || !ShopJson.Bool(ShopJson.At(ShopJson.Sub(sh.Settings, "reviews"), "ask"), true) || WaNotify.CantSend(c, s) != null || Billing.Expired(s)) continue;
                var o = ShopOrders.ById(c, sid, oid); if (o == null || WaOptOut.Has(c, sid, o.Phone)) continue;
                int pid; int.TryParse(items.Split(',')[0], out pid); var it = o.Items.FirstOrDefault(x => x.ProductId == pid); if (it == null) continue;
                bool en = o.Lang == "en"; string first = o.Name.Trim().Split(' ')[0];
                string text = en
                    ? "Hi " + first + " 👋 a small reminder: how was *" + it.Name + "*? Rate it from 1 to 5 ⭐ and write a word if you like, e.g. *5 great*\n\n_Reply “stop” if you don't want such messages._"
                    : "أهلًا " + first + " 👋 فكرة صغيرة: إيه رأيك في *" + it.Name + "*؟ التقييم من 1 لـ 5 ⭐، ومعاه كلمة لو فيه، مثلًا: *5 حلو جدًا*\n\n" + Carts.StopLine;
                var why = await WaNotify.ToCustomer(c, s, o.Phone, text, "sb-shop-rvrem-" + id);
                if (why == null) ShopOrders.Log_(c, null, sid, oid, "system", "اتبعتله تذكير بالتقييم على الواتساب");
            }
        }

        // "5 حلو جدًا", "٤", "⭐⭐⭐⭐", "3/5 كويس": the stars and the words; null = no rating in it
        public static int? Stars(string text, out string words)
        {
            words = null; var t = ShopJson.Digits(text ?? "").Trim(); if (t.Length == 0) return null;
            var m = Regex.Match(t, @"(?<![\d.,])([1-5])(?:\s*(?:/|من|of|out of)\s*5)?(?![\d.,])");
            int? n = null;
            if (m.Success && m.Index <= 40) { n = int.Parse(m.Groups[1].Value); words = (t.Substring(0, m.Index) + " " + t.Substring(m.Index + m.Length)).Trim(); }
            else
            {
                int stars = Regex.Matches(t, "⭐|🌟|★").Count;
                if (stars >= 1 && stars <= 5) { n = stars; words = Regex.Replace(t, "⭐|🌟|★|☆", "").Trim(); }
            }
            if (n == null) return null;
            words = Regex.Replace(words ?? "", @"^[\s\-–—:،,.!]+|[\s\-–—:،,]+$", "").Trim();
            if (Regex.IsMatch(words, @"^(نجوم|نجمة|نجمه|نجمات|stars?|⭐)$", RegexOptions.IgnoreCase)) words = "";
            return n;
        }

        class Open { public int Id, Step; public long OrderId; public List<int> Items; }
        public static bool Intercept(SqlConnection c, StoreInfo s, string chatKey, string chat, string text)
        {
            string words; var stars = Stars(text, out words); if (stars == null) return false;
            string phone = WaChat.Digits(chatKey); if (phone == null) return false;
            string tail = phone.Length > 9 ? phone.Substring(phone.Length - 9) : phone;
            Open a = null;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id, OrderId, Items, Step FROM dbo.ShopRevAsks WHERE StoreId=@s AND DoneAt IS NULL AND ISNULL(RemindedAt, At) > DATEADD(DAY,-@d,SYSUTCDATETIME()) AND RIGHT(Phone, 9)=@t ORDER BY Id DESC",
                "@s", s.Id, "@d", AskDays, "@t", tail)) using (var r = cmd.ExecuteReader())
                if (r.Read()) a = new Open { Id = (int)r["Id"], OrderId = Convert.ToInt64(r["OrderId"]), Step = (int)r["Step"], Items = ((string)r["Items"]).Split(',').Select(x => { int v; return int.TryParse(x, out v) ? v : 0; }).Where(v => v > 0).ToList() };
            if (a == null) return false;
            var sh = Shops.ByStore(c, s.Id); if (sh == null) return false;
            var o = ShopOrders.ById(c, s.Id, a.OrderId); if (o == null) return false;
            // claimed for this answer: a second message a moment later is the next question's
            using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopRevAsks SET Step=Step+1, DoneAt=CASE WHEN Step+1 > @n THEN SYSUTCDATETIME() ELSE NULL END WHERE Id=@i AND Step=@st AND DoneAt IS NULL", "@n", StoreOn(sh) ? a.Items.Count : a.Items.Count - 1, "@i", a.Id, "@st", a.Step))
                if (cmd.ExecuteNonQuery() == 0) return false;
            int pid = a.Step < a.Items.Count ? a.Items[a.Step] : 0;
            var it = pid > 0 ? o.Items.FirstOrDefault(i => i.ProductId == pid) : null;
            string first = o.Name.Trim().Split(' ')[0], text2 = Clean(words, 1000); if (text2.Length > 0 && text2.Length < 2) text2 = "";
            int id = 0;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.ShopReviews SET Stars=@r, Text=ISNULL(@t, Text), Status=CASE WHEN Status='hidden' THEN 'hidden' ELSE 'new' END OUTPUT INSERTED.Id WHERE OrderId=@o AND ProductId=@p AND StoreId=@s;
                IF @@ROWCOUNT=0 INSERT INTO dbo.ShopReviews(StoreId, ProductId, OrderId, Phone, Name, Opts, Stars, Text, Status, Src, Anon, Buyer) OUTPUT INSERTED.Id VALUES(@s, @p, @o, @ph, @n, @op, @r, @t, 'new', 'wa', 0, 1)",
                "@s", s.Id, "@p", pid, "@o", o.Id, "@ph", o.Phone, "@n", first.Length > 1 ? first : "زبون", "@op", it == null ? null : Nz(it.Opts), "@r", stars.Value, "@t", Nz(text2)))
            using (var r = cmd.ExecuteReader()) { do { if (r.Read()) id = (int)r[0]; } while (id == 0 && r.NextResult()); }
            Waits(c, s.Id, id, stars.Value, it == null ? "المتجر" : "«" + it.Name + "»", o.Name + " (واتساب)", text2);
            if (stars.Value <= 2) ShopHooks.Tell(s.Id, "review", "⭐ *تقييم " + stars.Value + " من 5* على " + (it == null ? "المتجر" : "«" + it.Name + "»") + " على الواتساب\n" + o.Name + " · " + ShopOrders.Local(o.Phone) + " · أوردر " + o.NoText + (text2.Length > 0 ? "\n«" + (text2.Length > 300 ? text2.Substring(0, 300) + "…" : text2) + "»" : "") + "\n\nكلّمه وشوف إيه اللي حصل.", "rvwa-" + id);
            // the next question, or thanks
            bool en = o.Lang == "en"; int next = a.Step + 1; string say;
            string store = en && !string.IsNullOrEmpty(sh.NameEn) ? sh.NameEn : sh.Name;
            string got = text2.Length == 0 && stars.Value >= 4 ? (en ? "Thanks 🙏 Anything you'd add about it? Just write it any time.\n\n" : "شكرًا 🙏 ولو فيه رأي بالكلام كمان، مستنيينه هنا في أي وقت.\n\n") : (en ? "Thanks 🙏\n\n" : "شكرًا 🙏\n\n");
            if (next < a.Items.Count)
            {
                var nx = o.Items.FirstOrDefault(i => i.ProductId == a.Items[next]);
                say = got + (en ? "And *" + (nx == null ? "the next product" : nx.Name) + "*: from 1 to 5 ⭐ and what you think?" : "وإيه رأيك في *" + (nx == null ? "المنتج اللي بعده" : nx.Name) + "*؟ من 1 لـ 5 ⭐ ومعاه كلمة عنه.");
            }
            else if (next == a.Items.Count && StoreOn(sh)) say = got + (en ? "Last one: how was *" + store + "* itself (dealing and delivery), from 1 to 5 ⭐?" : "وآخر سؤال: تقييمك لـ *" + store + "* نفسه (التعامل والتوصيل) من 1 لـ 5 ⭐؟");
            else say = en ? "Thank you " + first + " for your opinion 🙏 It shows in the store once the store reviews it." : "شكرًا يا " + first + " على رأيك 🙏 هيظهر في المتجر بعد ما يتراجع.";
            ShopOrders.Log_(c, null, s.Id, o.Id, "system", "الزبون قيّم " + (it == null ? "المتجر" : "«" + it.Name + "»") + " على الواتساب: " + stars.Value + " من 5");
            int sid = s.Id; string ph = o.Phone, idem = "sb-shop-rvq-" + a.Id + "-" + next;
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try { using (var c2 = Db.Open()) { var s2 = Db.StoreById(c2, sid); if (s2 != null) await WaNotify.ToCustomer(c2, s2, ph, say, idem); } }
                catch (Exception ex) { Log.Error(ex); }
            });
            return true;
        }
    }
}
