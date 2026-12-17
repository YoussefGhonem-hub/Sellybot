// api/shop-admin.ashx: the super admin's «المتاجر»: opening the feature, the rent's price, the Worker's secret, reviewing a store before it
// opens, closing one, reports, and the numbers of every store. Signed in as the admin only.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Net.Http;
using System.Web;

namespace RiwaqChat
{
    public class ShopAdminHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    if (!MetaAdminHandler.SignedIn(ctx, c)) { Web.Error(res, 401, "not_logged_in"); return; }   // the super admin's own sign-in, like the other admin pages
                    if (!Shops.Ready) { Web.Error(res, 503, "not_ready", "جداول المتاجر لسه مااتعملتش."); return; }
                    var pg = Pg.Of(req);
                    if (req.HttpMethod == "GET") { Get(c, req, res, pg); return; }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    Post(c, Web.Body(req, 60000), res, pg);
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (ShopException ex) { Web.Error(res, 400, ex.Code, ex.Message); }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        // (2026-12-13, the user: every list 10 a page) the lists here grow with the stores, so they come 10 a page from the server, and every
        // call (POSTs too) carries the pages on screen: ?page=&q= «كل المتاجر» (q: the name, the link, the Sellybot store, the e-mail),
        // &rp= «🚩 بلاغات الزباين» (the new ones), &fp= «اللي فشل في آخر 7 أيام». A page past the end moves back to the last one.
        // The numbers on top (sum) are of every store; «review» = every store waiting for review or for a change, whole (a queue).
        // (2026-12-17, the user: «افصل دا عن التجار الحقيقيين») the list and the numbers are the merchants' stores; &own=1 = Sellybot's own ones
        // instead: the sample stores (ShopDemo.cs) and the admin accounts' (sum.own = how many).
        // One store: ?id= (its first 10 products), ?id=&products=1&page=&q= = only its products, 10 a page.
        public const int PerPage = 10;
        public class Pg
        {
            public int Page = 1, Rp = 1, Fp = 1; public string Q = ""; public bool Own;
            public static Pg Of(HttpRequest req)
            {
                Func<string, int> n = k => { int v; return int.TryParse(req.QueryString[k], out v) && v > 0 ? v : 1; };
                var q = (req.QueryString["q"] ?? "").Trim(); if (q.Length > 80) q = q.Substring(0, 80);
                return new Pg { Page = n("page"), Rp = n("rp"), Fp = n("fp"), Q = q, Own = req.QueryString["own"] == "1" };
            }
        }
        static int Pages(int total) { return Math.Max(1, (total + PerPage - 1) / PerPage); }
        static int Clamp(int page, int total) { return Math.Max(1, Math.Min(page, Pages(total))); }

        static void Get(SqlConnection c, HttpRequest req, HttpResponse res, Pg pg)
        {
            int id; int.TryParse(req.QueryString["id"], out id);
            if (id > 0 && req.QueryString["products"] == "1") { Web.Json(res, 200, Products(c, id, pg.Q, pg.Page)); return; }
            if (id > 0) { Web.Json(res, 200, One(c, id)); return; }
            // what waits for the admin: stores to look at before they open, changes, reports
            // (2026-12-01) the stores to review are counted on «طلبات الاشتراك» now, the reports on «المتاجر المؤجرة»; "waiting" stays the sum
            if (req.QueryString["count"] == "1")
            {
                int review, reports;
                using (var cmd = Db.Cmd(c, "SELECT (SELECT COUNT(*) FROM dbo.Shops WHERE Status='review' OR (Status='live' AND ReviewChange=1)), (SELECT COUNT(*) FROM dbo.ShopReports WHERE Status='new')"))
                using (var r = cmd.ExecuteReader()) { r.Read(); review = r.GetInt32(0); reports = r.GetInt32(1); }
                Web.Json(res, 200, new Dictionary<string, object> { { "waiting", review + reports }, { "review", review }, { "reports", reports } }); return;
            }
            Web.Json(res, 200, All(c, pg));
        }
        static string Iso(DateTime? t) { return t.HasValue ? t.Value.ToString("o") : ""; }

        public static Dictionary<string, object> All(SqlConnection c, Pg pg)
        {
            pg = pg ?? new Pg();
            var list = new List<object>(); var orders = new Dictionary<int, int[]>(); var visits = new Dictionary<int, int>(); var reports = new Dictionary<int, int>(); var prods = new Dictionary<int, int>();
            using (var cmd = Db.Cmd(c, @"SELECT StoreId, COUNT(*), SUM(CASE WHEN CreatedAt>DATEADD(DAY,-30,SYSUTCDATETIME()) THEN 1 ELSE 0 END) FROM dbo.ShopOrders GROUP BY StoreId;
                SELECT StoreId, SUM(Visits) FROM dbo.ShopDaily WHERE Day>DATEADD(DAY,-30,SYSUTCDATETIME()) GROUP BY StoreId; SELECT StoreId, COUNT(*) FROM dbo.ShopReports WHERE Status='new' GROUP BY StoreId; SELECT StoreId, COUNT(*) FROM dbo.ShopProducts GROUP BY StoreId"))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read()) orders[(int)r[0]] = new[] { (int)r[1], (int)r[2] }; r.NextResult(); while (r.Read()) visits[(int)r[0]] = (int)r[1]; r.NextResult(); while (r.Read()) reports[(int)r[0]] = (int)r[1]; r.NextResult(); while (r.Read()) prods[(int)r[0]] = (int)r[1];
            }
            // every store for the numbers on top, the queue and the search; the whole row only for the page on screen and the queue
            var all = new List<KeyValuePair<Shop, StoreInfo>>(); int live = 0, wait = 0, chg = 0, o30 = 0, v30 = 0, own = 0; var queue = new List<object>();
            string ql = pg.Q.ToLowerInvariant();
            var hits = new List<KeyValuePair<Shop, StoreInfo>>();
            foreach (var sh in Shops.All(c))
            {
                var s = Db.StoreById(c, sh.StoreId); if (s == null) continue;
                if (s.IsAdmin) own++;
                else
                {
                    all.Add(new KeyValuePair<Shop, StoreInfo>(sh, s));
                    if (Shops.Open(c, s, sh)) live++;
                    int[] o; int v; if (orders.TryGetValue(sh.StoreId, out o)) o30 += o[1]; if (visits.TryGetValue(sh.StoreId, out v)) v30 += v;
                }
                bool inQueue = sh.Status == "review" || (sh.Status == "live" && sh.ReviewChange);
                if (sh.Status == "review") wait++; else if (inQueue) chg++;
                if (inQueue) queue.Add(Row(c, sh, s, orders, visits, reports, prods));
                if (s.IsAdmin == pg.Own && (ql.Length == 0 || string.Join(" ", sh.Name, sh.Slug, s.Name, s.OwnerEmail).ToLowerInvariant().Contains(ql))) hits.Add(new KeyValuePair<Shop, StoreInfo>(sh, s));
            }
            int page = Clamp(pg.Page, hits.Count);
            foreach (var x in hits.Skip((page - 1) * PerPage).Take(PerPage)) list.Add(Row(c, x.Key, x.Value, orders, visits, reports, prods));
            int newReports, failsN;
            using (var cmd = Db.Cmd(c, "SELECT (SELECT COUNT(*) FROM dbo.ShopReports r JOIN dbo.Shops s ON s.StoreId=r.StoreId WHERE r.Status='new'), (SELECT COUNT(*) FROM dbo.ShopFails WHERE At>DATEADD(DAY,-7,SYSUTCDATETIME()))"))
            using (var r = cmd.ExecuteReader()) { r.Read(); newReports = r.GetInt32(0); failsN = r.GetInt32(1); }
            int rpage = Clamp(pg.Rp, newReports), fpage = Clamp(pg.Fp, failsN);
            var rep = new List<object>(); using (var cmd = Db.Cmd(c, "SELECT r.Id, r.StoreId, r.Reason, r.Text, r.Contact, r.Page, r.Status, r.At, s.Name, s.Slug FROM dbo.ShopReports r JOIN dbo.Shops s ON s.StoreId=r.StoreId WHERE r.Status='new' ORDER BY r.Id DESC OFFSET @o ROWS FETCH NEXT @n ROWS ONLY", "@o", (rpage - 1) * PerPage, "@n", PerPage)) using (var r = cmd.ExecuteReader())
                while (r.Read()) rep.Add(new Dictionary<string, object> { { "id", (int)r[0] }, { "store", (int)r[1] }, { "reason", (string)r[2] }, { "text", r[3] as string ?? "" }, { "contact", r[4] as string ?? "" }, { "page", r[5] as string ?? "" }, { "status", (string)r[6] }, { "at", Iso(DateTime.SpecifyKind((DateTime)r[7], DateTimeKind.Utc)) }, { "name", (string)r[8] }, { "slug", (string)r[9] } });
            var fails = new List<object>(); using (var cmd = Db.Cmd(c, "SELECT f.StoreId, f.What, f.Detail, f.At, s.Name FROM dbo.ShopFails f LEFT JOIN dbo.Shops s ON s.StoreId=f.StoreId WHERE f.At>DATEADD(DAY,-7,SYSUTCDATETIME()) ORDER BY f.Id DESC OFFSET @o ROWS FETCH NEXT @n ROWS ONLY", "@o", (fpage - 1) * PerPage, "@n", PerPage)) using (var r = cmd.ExecuteReader())
                while (r.Read()) fails.Add(new Dictionary<string, object> { { "store", (int)r[0] }, { "what", (string)r[1] }, { "detail", r[2] as string ?? "" }, { "at", Iso(DateTime.SpecifyKind((DateTime)r[3], DateTimeKind.Utc)) }, { "name", r[4] as string ?? "" } });
            int disk = 0, r2 = 0; long bytes = 0; using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(CASE WHEN Place='disk' THEN 1 ELSE 0 END),0), ISNULL(SUM(CASE WHEN Place='r2' THEN 1 ELSE 0 END),0), ISNULL(SUM(CAST(Bytes AS BIGINT)),0) FROM dbo.ShopImages")) using (var r = cmd.ExecuteReader()) { r.Read(); disk = (int)r[0]; r2 = (int)r[1]; bytes = Convert.ToInt64(r[2]); }
            return new Dictionary<string, object>
            {
                { "shops", list }, { "page", page }, { "pages", Pages(hits.Count) }, { "total", hits.Count }, { "q", pg.Q }, { "own", pg.Own }, { "perPage", PerPage },
                { "sum", new Dictionary<string, object> { { "all", all.Count }, { "own", own }, { "live", live }, { "review", wait }, { "change", chg }, { "orders30", o30 }, { "visits30", v30 }, { "reports", newReports }, { "fails", failsN } } },
                { "review", queue },
                { "reports", rep }, { "rp", rpage }, { "rpages", Pages(newReports) }, { "rtotal", newReports },
                { "fails", fails }, { "fp", fpage }, { "fpages", Pages(failsN) }, { "ftotal", failsN },
                { "domain", Shops.Domain },
                { "settings", new Dictionary<string, object> { { "on", Billing.Get(c, "ShopOn") == "1" }, { "admin", Billing.Get(c, "ShopAdmin") == "1" }, { "testers", Billing.Get(c, "ShopTesters") ?? "" }, { "price", ShopRent.Price(c) }, { "key", !string.IsNullOrEmpty(Billing.Get(c, "ShopKey")) }, { "img", Billing.Get(c, "ShopImgMode") ?? "disk" }, { "tplOff", Billing.Get(c, "ShopTplOff") ?? "" }, { "templates", ShopLook.Templates.Select(t => new Dictionary<string, object> { { "id", t }, { "name", (ShopTemplates.Cards().FirstOrDefault(x => x.Id == t) ?? new ShopTemplates.Card { Name = new[] { t, t } }).Name[0] }, { "there", ShopPages.Has("t/" + t + ".js") }, { "open", ShopTemplates.IsOpen(c, t) } }).ToArray() } } },
                { "images", new Dictionary<string, object> { { "disk", disk }, { "r2", r2 }, { "mb", Math.Round(bytes / 1048576.0, 1) } } }
            };
        }

        // one row of «كل المتاجر» (and of the queue)
        static Dictionary<string, object> Row(SqlConnection c, Shop sh, StoreInfo s, Dictionary<int, int[]> orders, Dictionary<int, int> visits, Dictionary<int, int> reports, Dictionary<int, int> prods)
        {
            int[] o; int v, rp, pc; orders.TryGetValue(sh.StoreId, out o); visits.TryGetValue(sh.StoreId, out v); reports.TryGetValue(sh.StoreId, out rp); prods.TryGetValue(sh.StoreId, out pc); var until = Shops.Until(c, s, sh);
            return new Dictionary<string, object> { { "id", sh.StoreId }, { "slug", sh.Slug }, { "name", sh.Name }, { "store", s.Name }, { "storeSlug", s.Slug }, { "email", s.OwnerEmail }, { "demo", s.IsAdmin && ShopDemo.IsAccount(s.Slug) }, { "status", sh.Status }, { "url", sh.Url }, { "biz", sh.Biz ?? "" }, { "until", Iso(until) }, { "days", until.HasValue ? (int)Math.Ceiling((until.Value - DateTime.UtcNow).TotalDays) : 0 }, { "on", Shops.HasService(c, s, sh) }, { "open", Shops.Open(c, s, sh) }, { "inPlan", Shops.InPlan(c, s) }, { "free", Iso(sh.FreeUntil) }, { "inFree", Shops.InFree(sh) },
                { "orders", o == null ? 0 : o[0] }, { "orders30", o == null ? 0 : o[1] }, { "visits30", v }, { "reports", rp }, { "products", pc }, { "submitted", Iso(sh.SubmittedAt) }, { "change", sh.ReviewChange }, { "pendSlug", sh.PendSlug ?? "" }, { "pendName", sh.PendName ?? "" }, { "note", sh.Status == "closed" ? sh.CloseNote ?? "" : sh.ReviewNote ?? "" }, { "created", Iso(sh.CreatedAt) }, { "tester", Shops.Tester(c, s) }, { "wipe", (until ?? sh.FreeUntil).HasValue && (until ?? sh.FreeUntil).Value.AddDays(Shops.KeepDays) < DateTime.UtcNow } };
        }

        static Dictionary<string, object> One(SqlConnection c, int id)
        {
            var sh = Shops.ByStore(c, id); var s = Db.StoreById(c, id); if (sh == null || s == null) throw new ShopException("not_found", "المتجر ده مش موجود.");
            var d = ShopCache.Get(c, sh); var set = sh.Settings; string test; int score; using (var cmd = Db.Cmd(c, "SELECT BotTest, ISNULL(BotScore,-1) FROM dbo.Shops WHERE StoreId=@s", "@s", id)) using (var r = cmd.ExecuteReader()) { r.Read(); test = r[0] as string; score = (int)r[1]; }
            return new Dictionary<string, object> { { "id", id }, { "name", sh.Name }, { "slug", sh.Slug }, { "status", sh.Status }, { "url", sh.Url }, { "email", s.OwnerEmail }, { "plan", s.PlanName ?? "" }, { "contact", ShopJson.Sub(set, "contact") }, { "social", ShopJson.Sub(set, "social") }, { "legal", ShopJson.Sub(set, "legal") }, { "wa", s.WaNumber ?? "" }, { "steps", ShopOwner.Steps(c, s, sh, d) }, { "flags", ShopReview.Check(sh, d) },
                { "products", d.Products.Take(PerPage).Select(Product).ToArray() }, { "count", d.Products.Count }, { "ppages", Pages(d.Products.Count) }, { "cats", d.Cats.Select(k => k.Name).ToArray() },
                { "test", ShopJson.Arr(test) }, { "score", score }, { "template", ShopJson.Str(ShopJson.At(sh.Look(true), "template")) }, { "pendSlug", sh.PendSlug ?? "" }, { "pendName", sh.PendName ?? "" }, { "change", sh.ReviewChange }, { "logoNew", sh.ReviewChange ? Logo(sh) : "" }, { "service", ShopRent.Json(c, s, sh) } };
        }
        static Dictionary<string, object> Product(ShopProd p) { return new Dictionary<string, object> { { "name", p.Name }, { "price", p.Price }, { "img", p.Pics.Count > 0 ? ShopImages.Url(p.Pics[0].Path, true) : "" }, { "descr", ShopPages.Plain(p.Descr, 160) }, { "hidden", p.Status != "active" } }; }
        // ?id=&products=1&page=&q=: one store's products, 10 a page (q: in the name)
        static Dictionary<string, object> Products(SqlConnection c, int id, string q, int page)
        {
            var sh = Shops.ByStore(c, id); if (sh == null) throw new ShopException("not_found", "المتجر ده مش موجود.");
            var d = ShopCache.Get(c, sh); q = (q ?? "").Trim();
            var hits = q.Length == 0 ? d.Products : d.Products.Where(p => (p.Name ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            page = Clamp(page, hits.Count);
            return new Dictionary<string, object> { { "products", hits.Skip((page - 1) * PerPage).Take(PerPage).Select(Product).ToArray() }, { "count", d.Products.Count }, { "total", hits.Count }, { "page", page }, { "pages", Pages(hits.Count) }, { "q", q } };
        }
        static string Logo(Shop sh) { string a = ShopJson.Str(ShopJson.At(sh.Look(false), "logo")), b = ShopJson.Str(ShopJson.At(sh.Look(true), "logo")); return a == b || b.Length == 0 ? "" : ShopImages.Url(b); }

        static void Post(SqlConnection c, Dictionary<string, object> b, HttpResponse res, Pg pg)
        {
            string a = ShopJson.Str(ShopJson.At(b, "a"), 20); int id = ShopJson.Int(ShopJson.At(b, "id")); Action<string, object[]> run = (sql, args) => { using (var cmd = Db.Cmd(c, sql, args)) cmd.ExecuteNonQuery(); };
            Shop sh = id > 0 ? Shops.ByStore(c, id) : null; StoreInfo s = id > 0 ? Db.StoreById(c, id) : null;
            if (id > 0 && (s == null || (sh == null && a != "grant"))) throw new ShopException("not_found", "المتجر ده مش موجود.");
            switch (a)
            {
                case "settings":
                    if (b.ContainsKey("on")) Billing.Set(c, "ShopOn", ShopJson.Bool(b["on"]) ? "1" : "0");
                    if (b.ContainsKey("admin")) Billing.Set(c, "ShopAdmin", ShopJson.Bool(b["admin"]) ? "1" : "0");
                    if (b.ContainsKey("testers")) Billing.Set(c, "ShopTesters", ShopJson.Str(b["testers"], 1000).ToLowerInvariant());
                    if (b.ContainsKey("price")) { Billing.Set(c, "ShopPrice", Math.Max(0, Math.Min(100000, ShopJson.Dec(b["price"]))).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)); SiteBot.Ensure(c); }   // what سيلّي says about the rent follows it
                    if (b.ContainsKey("tpl"))   // one template, open or not
                    {
                        string t = ShopJson.Str(b["tpl"], 20); bool open = ShopJson.Bool(ShopJson.At(b, "open")); var card = ShopTemplates.Cards().FirstOrDefault(x => x.Id == t); if (card == null) throw new ShopException("tpl", "القالب ده مش موجود.");
                        string key = card.Hold ? "ShopTplOn" : "ShopTplOff"; var set = new HashSet<string>((Billing.Get(c, key) ?? "").Split(',').Where(x => x.Length > 0)); if (open == card.Hold) set.Add(t); else set.Remove(t);
                        Billing.Set(c, key, string.Join(",", set));
                    }
                    if (b.ContainsKey("tplOff")) Billing.Set(c, "ShopTplOff", string.Join(",", ShopJson.Str(b["tplOff"], 400).Split(',').Where(t => ShopLook.Templates.Contains(t))));
                    Web.Json(res, 200, All(c, pg)); return;
                case "key": { var k = ShopJson.Bool(ShopJson.At(b, "fresh")) ? Shops.NewKey(c) : Shops.Key(c, true); Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "key", k } }); return; }
                case "worker": Web.Json(res, 200, Worker(c)); return;
                case "img":
                    if (ShopJson.Str(ShopJson.At(b, "mode"), 5) == "r2")
                    {
                        // a small picture goes to R2 and back before the stores' pictures do
                        var px = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="); string path = "0/" + Shops.Token(8) + ".png"; string err = null;
                        try { if (!ShopImages.R2(c, "PUT", path, px)) err = "الـ Worker رفض الصورة. راجع ربط R2 (IMAGES) والمفتاح."; else { var back = Http.GetByteArrayAsync(ShopImages.Url(path)).GetAwaiter().GetResult(); if (back.Length != px.Length) err = "الصورة رجعت غلط."; ShopImages.R2(c, "DELETE", path, null); } } catch (Exception ex) { err = "ماوصلناش لـ R2: " + ex.Message; }
                        if (err != null) throw new ShopException("r2", err);
                        Billing.Set(c, "ShopImgMode", "r2");
                    }
                    else Billing.Set(c, "ShopImgMode", "disk");
                    Web.Json(res, 200, All(c, pg)); return;
                case "approve":
                    if (sh.Status != "review") throw new ShopException("state", "المتجر ده مش مستني مراجعة.");
                    // the first opening of a store that hasn't paid starts its free days; once they were used, the rent must run
                    if (ShopRent.OpenFree(c, s, sh) == null) throw new ShopException("rent", "الأيام المجانية اتاخدت قبل كده، والإيجار مش شغال. وافق على طلب الإيجار أو ادّيله أيام الأول.");
                    ShopOwner.SaveVersion(c, id, sh.DraftJson, "أول نشر");
                    run("UPDATE dbo.Shops SET Status='live', Live=Draft, DraftAt=NULL, ApprovedAt=SYSUTCDATETIME(), PublishedAt=SYSUTCDATETIME(), ReviewNote=NULL, ReviewChange=0 WHERE StoreId=@s", new object[] { "@s", id }); Shops.Bump(c, id);
                    {
                        var opened = Shops.ByStore(c, id); bool freeDays = Shops.InFree(opened) && !Shops.HasService(c, s, opened);
                        Answer(res, c, Tell(c, s, Opened(c, s, opened, freeDays), "sb-shop-ok-" + id), pg); return;
                    }
                case "reject":
                    { var why = ShopJson.Str(ShopJson.At(b, "why"), 400); if (why.Length < 3) throw new ShopException("why", "اكتب السبب عشان صاحب المتجر يعدّله."); run("UPDATE dbo.Shops SET Status='draft', ReviewNote=@n WHERE StoreId=@s AND Status='review'", new object[] { "@n", why, "@s", id }); Answer(res, c, Tell(c, s, Returned(c, sh.Name, why), "sb-shop-no-" + id + "-" + DateTime.UtcNow.Ticks), pg); return; }
                case "close":
                    { var why = ShopJson.Str(ShopJson.At(b, "why"), 400); if (why.Length < 3) throw new ShopException("why", "اكتب سبب القفل، صاحب المتجر هيشوفه."); run("UPDATE dbo.Shops SET Status='closed', CloseNote=@n, ClosedAt=SYSUTCDATETIME() WHERE StoreId=@s", new object[] { "@n", why, "@s", id }); Shops.Bump(c, id); Purge(c, sh.Slug); Answer(res, c, Tell(c, s, "⛔ *متجرك «" + sh.Name + "» اتقفل*\n\n*السبب:*\n" + why + Links(new[] { new[] { "محتاج توضيح؟ كلّمنا على الواتساب", Support(c) } }), "sb-shop-close-" + id + "-" + DateTime.UtcNow.Ticks), pg); return; }
                case "reopen": run("UPDATE dbo.Shops SET Status=CASE WHEN Live IS NULL THEN 'draft' ELSE 'live' END, CloseNote=NULL, ClosedAt=NULL WHERE StoreId=@s AND Status='closed'", new object[] { "@s", id }); Shops.Bump(c, id); Web.Json(res, 200, All(c, pg)); return;
                case "change":   // the name, the link or the logo of an open store
                    if (ShopJson.Bool(ShopJson.At(b, "ok")))
                    {
                        if (sh.PendSlug != null) { if (!Shops.SlugFree(c, sh.PendSlug, id)) throw new ShopException("slug", "اللينك ده اتاخد."); run("DELETE FROM dbo.ShopRedirects WHERE Kind='s' AND OldSlug=@n; INSERT INTO dbo.ShopRedirects(StoreId, Kind, OldSlug, TargetId) VALUES(@s, 's', @o, 0)", new object[] { "@n", sh.PendSlug, "@o", sh.Slug, "@s", id }); }
                        string live = sh.LiveJson, logo = ShopJson.Str(ShopJson.At(sh.Look(true), "logo")); if (Logo(sh).Length > 0 && live != null) { var l = sh.Look(false); l["logo"] = logo; live = ShopJson.Write(l); }
                        run("UPDATE dbo.Shops SET Slug=ISNULL(PendSlug, Slug), Name=ISNULL(PendName, Name), PendSlug=NULL, PendName=NULL, ReviewChange=0, Live=@l WHERE StoreId=@s", new object[] { "@l", live, "@s", id });
                    }
                    else run("UPDATE dbo.Shops SET PendSlug=NULL, PendName=NULL, ReviewChange=0, ReviewNote=@n WHERE StoreId=@s", new object[] { "@n", ShopJson.Str(ShopJson.At(b, "why"), 400), "@s", id });
                    Shops.Bump(c, id); Web.Json(res, 200, All(c, pg)); return;
                case "grant": { ShopRent.Grant(c, s, ShopJson.Int(ShopJson.At(b, "days"))); Web.Json(res, 200, All(c, pg)); return; }
                case "slug": { var slug = ShopJson.Str(ShopJson.At(b, "slug"), 30).ToLowerInvariant(); var bad = Shops.BadSlug(slug, true); if (bad != null) throw new ShopException("slug", bad); if (!Shops.SlugFree(c, slug, id)) throw new ShopException("slug", "الاسم ده متاخد."); run("UPDATE dbo.Shops SET Slug=@v WHERE StoreId=@s", new object[] { "@v", slug, "@s", id }); Shops.Bump(c, id); Web.Json(res, 200, All(c, pg)); return; }
                case "report": run("UPDATE dbo.ShopReports SET Status='done' WHERE Id=@i", new object[] { "@i", ShopJson.Int(ShopJson.At(b, "report")) }); Web.Json(res, 200, All(c, pg)); return;
                case "preview": { var t = Shops.Token(16); run("INSERT INTO dbo.ShopPreviews(Token, StoreId, Kind, ExpiresAt) VALUES(@t, @s, 'admin', DATEADD(HOUR, 24, SYSUTCDATETIME()))", new object[] { "@t", t, "@s", id }); Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "url", sh.Url + "/_preview/" + t } }); return; }
                default: Web.Error(res, 404, "not_found"); return;
            }
        }

        // The store opened, sent back for changes, or closed: a WhatsApp message to the owner, and the phone app (StoreEvents) either way.
        // It goes from Sellybot's own number (the welcome's way, MerchantReach.ToMerchant): a merchant who rents a store usually has no
        // WhatsApp number of their own linked, and before 2026-12-01 these went only from that number, so most never arrived. When
        // Sellybot's number can't send, the store's own number does. Returns why no WhatsApp message can go (the admin's toast), or null.
        static string Tell(SqlConnection c, StoreInfo s, string text, string idem)
        {
            string why = MerchantReach.CantReach(c, s);
            if (why != null && WaNotify.CantSend(c, s) == null && !string.IsNullOrEmpty(s.OwnerPhone)) why = null;
            int sid = s.Id;
            System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try
                {
                    using (var c2 = Db.Open())
                    {
                        StoreEvents.FromWa(c2, sid, "store", text, "/m/shop-home", idem);
                        var x = Db.StoreById(c2, sid); if (x == null) return;
                        if (await MerchantReach.ToMerchant(c2, x, text, idem) != null) await WaNotify.ToOwner(c2, x, text, idem);
                    }
                }
                catch (Exception ex) { Log.Error(ex); }
            });
            return why;
        }
        static void Answer(HttpResponse res, SqlConnection c, string waWhy, Pg pg) { var a = All(c, pg); a["wa"] = waWhy ?? ""; Web.Json(res, 200, a); }

        const string Site = "https://sellybot.online/";
        static string Support(SqlConnection c) { var n = Billing.WaNumber(Billing.WhatsApp(c)); return string.IsNullOrEmpty(n) ? Site : "https://wa.me/" + n; }
        static string Links(IEnumerable<string[]> list) { return "\n" + string.Concat(list.Select(l => "\n• " + l[0] + ":\n" + l[1])); }
        static string DaysAr(int n) { return n == 1 ? "يوم واحد" : n == 2 ? "يومين" : n + " أيام"; }

        // the approval: the store's link to share, the free days and what happens after them, and where to pay
        static string Opened(SqlConnection c, StoreInfo s, Shop sh, bool freeDays)
        {
            var rent = ShopRent.Price(c);
            var t = "🎉 *مبروك! وافقنا على متجرك «" + sh.Name + "» واتنشر*\nده لينك متجرك، شاركه مع زباينك على الواتساب والفيسبوك والإنستجرام:\n" + sh.Url;
            // a restaurant template: its menu page and the QR card (ShopMenu.cs; the user, 2026-12-17)
            if (ShopMenu.On(sh.Look(false)))
                t += "\n\n🍽️ *المنيو بتاعك جاهز*\nلينك المنيو، ابعته لزباينك:\n" + sh.Url + "/menu\nكود الـ QR، نزّله أو اطبعه للترابيزات:\n" + sh.Url + "/menu/qr";
            if (freeDays)
                t += "\n\n🎁 *قدامك " + DaysAr(Shops.FreeDays) + " استخدام ببلاش*، لحد " + ShopRent.When(sh.FreeUntil.Value) + ".\nبعدها المتجر بيتقفل قدام الزباين لحد ما تدفع الإيجار" +
                     (rent > 0 ? " (" + rent.ToString("0.##") + " ج في الشهر)" : "") + "، ومنتجاتك وأوردراتك بتفضل محفوظة. الشهر بيبدأ بعد الأيام المجانية، فلو دفعت بدري مش هتخسر ولا يوم.";
            else if (Shops.InPlan(c, s)) t += "\n\n✅ متجرك جوه باقتك، وشغال طول ما باقتك شغالة.";
            else if (RentGift.Given(c, s.Id) && sh.RentUntil.HasValue && sh.RentUntil.Value > DateTime.UtcNow)   // a plan's free month (RentGift.cs)
                t += "\n\n🎁 *متجرك ببلاش لحد " + ShopRent.When(sh.RentUntil.Value) + "*، هدية باقة «" + (s.PlanName ?? "") + "».\nبعدها المتجر محتاج الإيجار" +
                     (rent > 0 ? " (" + rent.ToString("0.##") + " ج في الشهر)" : "") + " عشان يفضل مفتوح لزباينك، ومنتجاتك وأوردراتك بتفضل محفوظة.";
            else { var u = Shops.Until(c, s, sh); if (u.HasValue && u.Value > DateTime.UtcNow) t += "\n\n✅ إيجار متجرك مدفوع، وشغال لحد " + ShopRent.When(u.Value) + "."; }
            var links = new List<string[]>();
            if (freeDays && rent > 0) links.Add(new[] { "ادفع الإيجار", Site + "dashboard.html#shop/rent" });
            links.Add(new[] { "«متجري»: أوردراتك ومنتجاتك", Site + "dashboard.html#shop/home" });
            links.Add(new[] { "فيديوهات شرح «متجري»", Site + "reels.html?list=matjari" });
            links.Add(new[] { "محتاج مساعدة؟ كلّمنا على الواتساب", Support(c) });
            return t + Links(links);
        }

        // sent back for changes: the admin's reason, what to do next, and the links for it
        static string Returned(SqlConnection c, string name, string why)
        {
            return "📝 *متجرك «" + name + "» لسه مااتنشرش، محتاج تعديل الأول*\n\n*السبب:*\n" + why +
                "\n\nاعمل التعديل ده من «متجري»، وبعدين دوس «ابعته للمراجعة» تاني، وهنراجعه في أسرع وقت. ولو حابب تشوفه زي الزبون قبل ما تبعته، دوس «معاينة خاصة»." +
                Links(new[] {
                    new[] { "افتح «متجري» واعمل التعديل", Site + "dashboard.html#shop/home" },
                    new[] { "فيديوهات شرح «متجري» خطوة بخطوة", Site + "reels.html?list=matjari" },
                    new[] { "محتاج مساعدة؟ كلّمنا على الواتساب", Support(c) } });
        }

        // the pages Cloudflare keeps for a closed store go at once (the Worker forgets them when it's told)
        internal static void Purge(SqlConnection c, string slug)
        {
            try { var key = Shops.Key(c); if (key == null) return; using (var m = new HttpRequestMessage(HttpMethod.Post, Shops.Address(slug) + "/_purge")) { m.Headers.TryAddWithoutValidation("X-Shop-Key", key); Http.SendAsync(m); } } catch (Exception ex) { Log.Error(ex); }
        }

        // is the Worker there, with the same secret, and can it reach us?
        static Dictionary<string, object> Worker(SqlConnection c)
        {
            var d = new Dictionary<string, object>(); var key = Shops.Key(c, true);
            try
            {
                using (var m = new HttpRequestMessage(HttpMethod.Get, Shops.Address("status") + "/_status")) { m.Headers.TryAddWithoutValidation("X-Shop-Key", key); using (var r = Http.SendAsync(m).GetAwaiter().GetResult()) { var t = r.Content.ReadAsStringAsync().GetAwaiter().GetResult(); d["code"] = (int)r.StatusCode; d["answer"] = t.Length > 400 ? t.Substring(0, 400) : t; d["ok"] = r.IsSuccessStatusCode && t.Contains("\"ok\":true"); } }
            }
            catch (Exception ex) { d["ok"] = false; d["answer"] = ex.Message; }
            return d;
        }
    }
}
