// «⭐ آراء التجار» (the user, 2026-12-02): the merchants rate Sellybot itself, 1 to 5 stars and a few words, with their name or
// without it («من غير اسم» shows «تاجر على Sellybot»). Nothing is public until the super admin approves it: every new or edited
// review waits (Status 'new') on admin.html «⭐ آراء التجار» and the admin app, and only 'approved' ones show on reviews.html, for
// everyone. One review per account (the main store: a merchant's second store reviews as its main one), edited or deleted by them.
//   - who: the owner signed in (the dashboard's cookie, the phone app), or a personal link with no sign-in (reviews.html?k=…):
//     {لينك التقييم} in a message from Sellybot's WhatsApp to the merchants (MerchantReach.Compose) is each one's own link, a random
//     key in SellyReviewKeys (only ever lets them write or remove their own review). The admin inside a store («دخول كصاحب متجر»)
//     can't write one: reviews are the merchant's own words. Or on Sellybot's own WhatsApp, from the owner's number, asked one
//     question at a time (WaRate.cs, Via "wa", 2026-12-05).
//   - api/rate.ashx: list (public), mine, save, delete. superadmin.ashx: reviews, review-set, review-delete (SuperAdmin.cs).
//   - the admin hears of it: AdminApp's badge "reviews" and event "review" (cursor V), the web nav count.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;

namespace RiwaqChat
{
    public static class SellyReviews
    {
        const string Schema = @"
IF OBJECT_ID('dbo.SellyReviews') IS NULL
BEGIN
  CREATE TABLE dbo.SellyReviews(
    Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Stars TINYINT NOT NULL, Body NVARCHAR(1000) NULL, ShowName NVARCHAR(60) NULL, Anon BIT NOT NULL DEFAULT 0,
    Status NVARCHAR(10) NOT NULL DEFAULT 'new', Via NVARCHAR(10) NULL, Edited BIT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), DecidedAt DATETIME2 NULL);
  CREATE UNIQUE INDEX UX_SellyReviews_Store ON dbo.SellyReviews(StoreId);
  CREATE INDEX IX_SellyReviews_Status ON dbo.SellyReviews(Status, UpdatedAt);
END
IF OBJECT_ID('dbo.SellyReviewKeys') IS NULL
BEGIN
  CREATE TABLE dbo.SellyReviewKeys(
    StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Phone NVARCHAR(20) NULL, Token CHAR(16) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_SellyReviewKeys_Token ON dbo.SellyReviewKeys(Token);
  CREATE INDEX IX_SellyReviewKeys_Phone ON dbo.SellyReviewKeys(Phone);
END";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public const string PageUrl = "https://sellybot.online/reviews.html";
        public const string AnonName = "تاجر على Sellybot";
        public const string LinkTag = "{لينك التقييم}";
        const string Letters = "ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";
        internal static readonly Regex Links = new Regex(@"https?://|www\.|wa\.me/|t\.me/", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // ---------- the personal link ({لينك التقييم}) ----------
        static string NewToken()
        {
            var bytes = new byte[16]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(bytes);
            var sb = new StringBuilder(); foreach (var x in bytes) sb.Append(Letters[x % Letters.Length]); return sb.ToString();
        }
        // the store's key (made once), with the owner's number kept so a message to that number finds it
        public static string KeyFor(SqlConnection c, int storeId, string phone)
        {
            using (var cmd = Db.Cmd(c, "SELECT Token FROM dbo.SellyReviewKeys WHERE StoreId=@s", "@s", storeId))
                if (cmd.ExecuteScalar() is string t)
                {
                    if (phone != null) using (var up = Db.Cmd(c, "UPDATE dbo.SellyReviewKeys SET Phone=@p WHERE StoreId=@s AND (Phone IS NULL OR Phone<>@p)", "@p", phone, "@s", storeId)) up.ExecuteNonQuery();
                    return t;
                }
            for (int i = 0; i < 4; i++)
            {
                var tok = NewToken();
                try
                {
                    using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.SellyReviewKeys WHERE StoreId=@s) INSERT INTO dbo.SellyReviewKeys(StoreId, Phone, Token) VALUES(@s, @p, @t);
                                                 SELECT Token FROM dbo.SellyReviewKeys WHERE StoreId=@s", "@s", storeId, "@p", (object)phone ?? DBNull.Value, "@t", tok))
                        return (string)cmd.ExecuteScalar();
                }
                catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // the same key by chance, or two at once: again
            }
            return null;
        }
        public static string LinkFor(SqlConnection c, int storeId, string phone)
        {
            var t = KeyFor(c, storeId, phone);
            return t == null ? PageUrl + "#rate" : PageUrl + "?k=" + t + "#rate";
        }
        // a message to a merchant's number (the queue keeps the number and the store's name, not the store): the key kept with that
        // number, or the newest account with that owner number
        public static string LinkForPhone(SqlConnection c, string phone)
        {
            if (string.IsNullOrEmpty(phone)) return PageUrl + "#rate";
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 StoreId FROM dbo.SellyReviewKeys WHERE Phone=@p ORDER BY StoreId DESC", "@p", phone))
                if (cmd.ExecuteScalar() is int k) return LinkFor(c, k, phone);
            int found = 0;
            using (var cmd = Db.Cmd(c, "SELECT Id, OwnerPhone FROM dbo.Stores WHERE IsAdmin=0 AND ParentId IS NULL AND OwnerPhone IS NOT NULL ORDER BY Id DESC"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) if (Offers.Norm(r["OwnerPhone"] as string) == phone) { found = (int)r["Id"]; break; }
            return found == 0 ? PageUrl + "#rate" : LinkFor(c, found, phone);
        }
        public static StoreInfo ByToken(SqlConnection c, string token)
        {
            token = (token ?? "").Trim();
            if (token.Length != 16 || token.Any(ch => Letters.IndexOf(ch) < 0)) return null;
            using (var cmd = Db.Cmd(c, "SELECT StoreId FROM dbo.SellyReviewKeys WHERE Token=@t", "@t", token))
                return cmd.ExecuteScalar() is int id ? Db.StoreById(c, id) : null;
        }

        // ---------- one review ----------
        public class Review { public int Id, StoreId, Stars; public string Body, ShowName, Status, Via; public bool Anon, Edited; public DateTime At, Updated; public DateTime? Decided; }
        static Review Read(SqlDataReader r)
        {
            return new Review
            {
                Id = (int)r["Id"], StoreId = (int)r["StoreId"], Stars = Convert.ToInt32(r["Stars"]), Body = r["Body"] as string ?? "", ShowName = r["ShowName"] as string ?? "",
                Anon = (bool)r["Anon"], Status = (string)r["Status"], Via = r["Via"] as string ?? "", Edited = (bool)r["Edited"],
                At = Utc(r["CreatedAt"]).Value, Updated = Utc(r["UpdatedAt"]).Value, Decided = Utc(r["DecidedAt"])
            };
        }
        static DateTime? Utc(object v) { return v is DateTime ? DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc) : (DateTime?)null; }
        static string Iso(DateTime? t) { return t.HasValue ? t.Value.ToString("o") : ""; }
        internal static Review Of(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.SellyReviews WHERE StoreId=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader()) return r.Read() ? Read(r) : null;
        }
        public static string Shown(Review v) { return v.Anon || string.IsNullOrWhiteSpace(v.ShowName) ? AnonName : v.ShowName; }

        // the account a review belongs to: a merchant's second store reviews as the main one; Sellybot's own stores never
        internal static StoreInfo Root(SqlConnection c, StoreInfo s)
        {
            if (s != null && s.ParentId.HasValue) s = Db.StoreById(c, s.ParentId.Value);
            return s == null || s.IsAdmin ? null : s;
        }

        static Dictionary<string, object> Mine(SqlConnection c, StoreInfo s, string via)
        {
            var v = Of(c, s.Id);
            return new Dictionary<string, object> {
                { "ok", true }, { "store", new Dictionary<string, object> { { "name", s.Name ?? "" } } }, { "via", via }, { "anonName", AnonName }, { "page", PageUrl },
                { "review", v == null ? null : new Dictionary<string, object> {
                    { "id", v.Id }, { "stars", v.Stars }, { "text", v.Body }, { "name", v.ShowName }, { "anon", v.Anon }, { "status", v.Status }, { "at", Iso(v.At) }, { "updated", Iso(v.Updated) } } } };
        }

        internal static string Clean(string v)
        {
            v = Regex.Replace(v ?? "", @"[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F​-‏‪-‮⁦-⁩]", "");
            v = Regex.Replace(v.Replace("\r\n", "\n").Replace("\r", "\n"), @"\n{3,}", "\n\n");
            return Regex.Replace(v, @"[ \t]{2,}", " ").Trim();
        }

        // ---------- the public page (reviews.html): approved only, kept a minute ----------
        static Dictionary<string, object> pub; static DateTime pubAt;
        static readonly object pubLock = new object();
        public static void Forget() { lock (pubLock) pub = null; }
        public static Dictionary<string, object> Public(SqlConnection c)
        {
            lock (pubLock) if (pub != null && DateTime.UtcNow - pubAt < TimeSpan.FromSeconds(60)) return pub;
            var list = new List<Dictionary<string, object>>(); var dist = new int[5]; int sum = 0;
            using (var cmd = Db.Cmd(c, "SELECT TOP 500 v.* FROM dbo.SellyReviews v JOIN dbo.Stores s ON s.Id=v.StoreId WHERE v.Status='approved' ORDER BY ISNULL(v.DecidedAt, v.UpdatedAt) DESC, v.Id DESC"))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var v = Read(r);
                    dist[v.Stars - 1]++; sum += v.Stars;
                    list.Add(new Dictionary<string, object> { { "id", v.Id }, { "stars", v.Stars }, { "text", v.Body }, { "name", Shown(v) }, { "anon", v.Anon || string.IsNullOrWhiteSpace(v.ShowName) }, { "at", Iso(v.Decided ?? v.Updated) } });
                }
            var d = new Dictionary<string, object> { { "count", list.Count }, { "avg", list.Count == 0 ? 0 : Math.Round((double)sum / list.Count, 1) }, { "dist", dist }, { "reviews", list } };
            lock (pubLock) { pub = d; pubAt = DateTime.UtcNow; }
            return d;
        }

        // ---------- api/rate.ashx ----------
        public static void Handle(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
            bool post = req.HttpMethod == "POST";
            try
            {
                using (var c = Db.Open())
                {
                    if (action == "list" && !post)
                    {
                        res.Cache.SetCacheability(HttpCacheability.Public); res.Cache.SetMaxAge(TimeSpan.FromSeconds(60));
                        Web.Json(res, 200, Public(c)); return;
                    }
                    if (post && !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    var b = post ? Web.Body(req, 8000) : new Dictionary<string, object>();
                    // who: the personal link's key, or the owner signed in
                    string key = post ? Web.Str(b, "k", 40) : req.QueryString["k"];
                    StoreInfo s; string via;
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        if (!Web.Allow("rate-k:" + Web.Ip(req), 60, TimeSpan.FromMinutes(10))) { Web.Error(res, 429, "rate_limited", "محاولات كتير، استنى شوية وجرّب تاني."); return; }
                        s = Root(c, ByToken(c, key)); via = "link";
                        if (s == null) { Web.Error(res, 404, "bad_link", "اللينك ده مش شغال. ادخل حسابك على Sellybot وقيّمنا من هناك."); return; }
                    }
                    else
                    {
                        var me = Me.Require(ctx, c);
                        if (me == null) { Web.Error(res, 401, "not_logged_in", "ادخل حسابك على Sellybot الأول."); return; }
                        if (AdminAuth.Current(ctx) != null) { Web.Error(res, 403, "admin_view", "انت داخل المتجر من لوحة الإدارة، والتقييم لازم يكتبه التاجر بنفسه."); return; }
                        s = Root(c, me); via = string.IsNullOrEmpty(req.Headers["X-Sb-App"]) && (req.UserAgent ?? "").IndexOf("Dart", StringComparison.OrdinalIgnoreCase) < 0 ? "login" : "app";
                        if (s == null) { Web.Error(res, 403, "not_merchant", "الحساب ده مش حساب تاجر."); return; }
                    }
                    if (action == "mine" && !post) { Web.Json(res, 200, Mine(c, s, via)); return; }
                    if (!post) { Web.Error(res, 404, "unknown_action"); return; }
                    if (action == "delete")
                    {
                        using (var cmd = Db.Cmd(c, "DELETE FROM dbo.SellyReviews WHERE StoreId=@s", "@s", s.Id)) cmd.ExecuteNonQuery();
                        Forget(); Web.Json(res, 200, Mine(c, s, via)); return;
                    }
                    if (action != "save") { Web.Error(res, 404, "unknown_action"); return; }
                    if (!Web.Allow("rate-save:" + s.Id, 12, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "عدّلت كتير، استنى شوية وجرّب تاني."); return; }
                    int stars = Web.Int(b, "stars") ?? 0;
                    if (stars < 1 || stars > 5) { Web.Error(res, 400, "bad_stars", "اختار من نجمة لـ 5 نجوم."); return; }
                    string text = Clean(Web.Str(b, "text", 1400));
                    if (text.Length > 1000) { Web.Error(res, 400, "long_text", "رأيك طويل شوية، خليه 1000 حرف بالكتير."); return; }
                    object ao; bool anon = b.TryGetValue("anon", out ao) && ao is bool && (bool)ao;
                    string name = Clean(Web.Str(b, "name", 120)).Replace("\n", " ");
                    if (!anon && (name.Length < 2 || name.Length > 60)) { Web.Error(res, 400, "bad_name", "اكتب الاسم اللي يظهر (من حرفين لـ 60 حرف)، أو اختار «من غير اسم»."); return; }
                    if (name.Length > 60) name = name.Substring(0, 60);
                    if (Links.IsMatch(text) || Links.IsMatch(name)) { Web.Error(res, 400, "no_links", "من غير لينكات من فضلك، اكتب رأيك بس."); return; }
                    Upsert(c, s.Id, stars, text, name, anon, via);
                    Web.Json(res, 200, Mine(c, s, via));
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { Web.Error(res, 409, "try_again", "حصلت مشكلة، جرّب تاني."); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        // the account's one review, new or replacing the old one: back to 'new' (waits for the admin), checked by the caller
        // (rate.ashx save, and WhatsApp: WaRate.cs). via: login / link / app / wa
        internal static void Upsert(SqlConnection c, int storeId, int stars, string text, string name, bool anon, string via)
        {
            text = text ?? ""; name = name ?? "";
            using (var cmd = Db.Cmd(c, @"
UPDATE dbo.SellyReviews SET Stars=@st, Body=@b, ShowName=@n, Anon=@a, Via=@v, Status='new', DecidedAt=NULL, UpdatedAt=SYSUTCDATETIME(),
  Edited=CASE WHEN Edited=1 OR Status<>'new' OR Stars<>@st OR ISNULL(Body,'')<>ISNULL(@b,'') THEN 1 ELSE 0 END WHERE StoreId=@s;
IF @@ROWCOUNT = 0 BEGIN DECLARE @now DATETIME2 = SYSUTCDATETIME(); INSERT INTO dbo.SellyReviews(StoreId, Stars, Body, ShowName, Anon, Via, CreatedAt, UpdatedAt) VALUES(@s, @st, @b, @n, @a, @v, @now, @now); END",
                "@s", storeId, "@st", stars, "@b", text.Length == 0 ? (object)DBNull.Value : text, "@n", name.Length == 0 ? (object)DBNull.Value : name, "@a", anon, "@v", via))
                cmd.ExecuteNonQuery();
            Forget();
        }

        // ---------- the super admin (superadmin.ashx: reviews, review-set, review-delete) ----------
        // (2026-12-13, the user: every list 10 a page) GET reviews&status=&page=&q=, and the POSTs carry the same in the query, so each
        // answer is the page on screen: «pg» is the page number («page» stays reviews.html's link), the counts follow the search, and
        // «waiting» is every review waiting, for the menu's count. A page past the end moves back to the last one.
        static readonly string[] Shows = { "new", "approved", "rejected", "all" };
        public const int AdminPerPage = 10;
        public static Dictionary<string, object> AdminList(SqlConnection c, string show, string q = "", int page = 1)
        {
            show = Shows.Contains(show) ? show : "new";
            q = (q ?? "").Trim(); if (q.Length > 80) q = q.Substring(0, 80);
            string like = "%" + q.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
            string digits = new string((ShopJson.Digits(q) ?? "").Where(ch => ch >= '0' && ch <= '9').ToArray());
            if (digits.StartsWith("0")) digits = digits.Substring(1);   // 0100… finds 20100…
            string search = q.Length == 0 ? "1=1" : "(s.Name LIKE @q OR s.Slug LIKE @q OR s.OwnerEmail LIKE @q OR v.ShowName LIKE @q OR v.Body LIKE @q" + (digits.Length >= 4 ? " OR s.OwnerPhone LIKE @d" : "") + ")";
            var args = new object[] { "@q", like, "@d", "%" + digits + "%" };
            var counts = new Dictionary<string, object> { { "new", 0 }, { "approved", 0 }, { "rejected", 0 }, { "all", 0 } };
            using (var cmd = Db.Cmd(c, "SELECT v.Status, COUNT(*) FROM dbo.SellyReviews v JOIN dbo.Stores s ON s.Id=v.StoreId WHERE " + search + " GROUP BY v.Status", args))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) { var st = (string)r[0]; int n = (int)r[1]; if (counts.ContainsKey(st)) counts[st] = n; counts["all"] = (int)counts["all"] + n; }
            int total = (int)counts[show], pages = Math.Max(1, (total + AdminPerPage - 1) / AdminPerPage);
            page = Math.Max(1, Math.Min(page, pages));
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, @"SELECT v.*, s.Name AS SName, s.Slug, s.OwnerPhone FROM dbo.SellyReviews v JOIN dbo.Stores s ON s.Id=v.StoreId
                                         WHERE (@w='all' OR v.Status=@w) AND " + search + @" ORDER BY CASE WHEN v.Status='new' THEN 0 ELSE 1 END, v.UpdatedAt DESC, v.Id DESC
                                         OFFSET @o ROWS FETCH NEXT @n ROWS ONLY", args.Concat(new object[] { "@w", show, "@o", (page - 1) * AdminPerPage, "@n", AdminPerPage }).ToArray()))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var v = Read(r);
                    list.Add(new Dictionary<string, object> {
                        { "id", v.Id }, { "storeId", v.StoreId }, { "store", new Dictionary<string, object> { { "name", r["SName"] as string ?? "" }, { "slug", r["Slug"] as string ?? "" }, { "phone", r["OwnerPhone"] as string ?? "" } } },
                        { "stars", v.Stars }, { "text", v.Body }, { "name", v.ShowName }, { "shown", Shown(v) }, { "anon", v.Anon }, { "status", v.Status }, { "via", v.Via },
                        { "at", Iso(v.At) }, { "updated", Iso(v.Updated) }, { "decided", Iso(v.Decided) }, { "edited", v.Edited } });
                }
            // the published average and the waiting ones, of every review (not the search)
            double avg = 0; int approved = 0, waiting = 0;
            using (var cmd = Db.Cmd(c, "SELECT Status, COUNT(*), AVG(CAST(Stars AS FLOAT)) FROM dbo.SellyReviews WHERE Status IN ('new','approved') GROUP BY Status"))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    if ((string)r[0] == "approved") { approved = (int)r[1]; avg = Math.Round((double)r[2], 1); }
                    else waiting = (int)r[1];
                }
            return new Dictionary<string, object> { { "show", show }, { "reviews", list }, { "counts", counts }, { "avg", avg }, { "approved", approved }, { "waiting", waiting }, { "page", PageUrl },
                { "pg", page }, { "pages", pages }, { "total", total }, { "perPage", AdminPerPage }, { "q", q } };
        }
        static int PageOf(HttpRequest req) { int p; return int.TryParse(req.QueryString["page"], out p) ? p : 1; }
        // the list on screen after a change: the filter, the search and the page from the query (the body's «show» for an older app)
        static Dictionary<string, object> AdminAgain(SqlConnection c, Dictionary<string, object> b, HttpRequest req)
        {
            return AdminList(c, req.QueryString["status"] ?? Web.Str(b, "show", 12), req.QueryString["q"], PageOf(req));
        }
        public static Dictionary<string, object> AdminGet(SqlConnection c, HttpRequest req) { return AdminList(c, req.QueryString["status"], req.QueryString["q"], PageOf(req)); }

        public static void AdminSet(SqlConnection c, Dictionary<string, object> b, HttpRequest req, HttpResponse res)
        {
            var st = Web.Str(b, "status", 12);
            if (st != "approved" && st != "rejected" && st != "new") { Web.Error(res, 400, "bad_status"); return; }
            int n;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.SellyReviews SET Status=@st, DecidedAt=CASE WHEN @st='new' THEN NULL ELSE SYSUTCDATETIME() END WHERE Id=@i", "@st", st, "@i", Web.Int(b, "id") ?? 0)) n = cmd.ExecuteNonQuery();
            if (n == 0) { Web.Error(res, 404, "not_found", "التقييم ده مش موجود، يمكن صاحبه مسحه."); return; }
            Forget();
            Web.Json(res, 200, AdminAgain(c, b, req));
        }

        public static void AdminDelete(SqlConnection c, Dictionary<string, object> b, HttpRequest req, HttpResponse res)
        {
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.SellyReviews WHERE Id=@i", "@i", Web.Int(b, "id") ?? 0)) cmd.ExecuteNonQuery();
            Forget();
            Web.Json(res, 200, AdminAgain(c, b, req));
        }
    }

    public class RateHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx) { SellyReviews.Handle(ctx); }
    }
}
