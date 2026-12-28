// «👀 اتفرجوا ومشتروش» (the user, 2026-12-23): a customer opens the same product again and again (4 times by default) and leaves
// without buying it. Once we know his number, he goes into a «زبايني» group by the product's category (Crm "look" / "look:<category>",
// an «ابعت عرض» audience too) and gets ONE WhatsApp message from the store's number about that product.
//   - «متجري»: each product page sends "p<id>|<device>" to /_a/hit (core.js dev(): the same id an order keeps in ShopOrders.Device).
//   - Shopify: Sellybot's own app carries a web pixel (the VM's new-app.mjs, extension "sellybot-pixel") that posts product views and
//     checkout steps to api/px.ashx. Shopify's own segments only count customers it already knows (logged in, or bought before), so
//     the pixel's own visitor id (clientId) is kept, and joined to a number once the visitor writes it (a checkout, an order).
//   - A view counts once per 5 minutes (a refresh isn't a second look); the count starts again after 14 quiet days.
//   - A number: «متجري» from the device's orders, its cart, the «بلّغني لما يرجع» and offer pop-up forms; Shopify from the checkout
//     (its token = the abandoned-cart webhook's, or the phone the pixel itself got) and the order (CrmOrders).
//   - Jobs (Run): 2 hours after the last look, if he didn't order it since he started looking, no cart reminder went to him in 3
//     days, and nothing like it in 7 days. Never at night, «وقف» stops it, 20 an hour per store. Plan gate "carts" (the same family).
//   - The owner's switch, the count (3-6) and an optional code: «🚀 مميزات الواتساب» (api/growth.ashx ?action=browse). Off = the
//     customers still go into the group, only no message goes.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public static class Browse
    {
        public const string Feature = "carts";   // the plan gate: «استرجاع السلة المتروكة» and this are one family
        public const string Shop = "shop", Shopify = "shopify";
        public const int Usual = 4;
        public static readonly int[] Counts = { 3, 4, 5, 6 };
        const int WindowDays = 14, LeftHours = 2, OldDays = 3, GapDays = 7, CartDays = 3, PerHour = 20, RecentDays = 30;

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"
IF COL_LENGTH('dbo.Stores', 'BrowseOn') IS NULL ALTER TABLE dbo.Stores ADD BrowseOn BIT NOT NULL CONSTRAINT DF_Stores_BrowseOn DEFAULT 1, BrowseMin INT NULL, BrowseCoupon NVARCHAR(40) NULL, BrowsePixel NVARCHAR(120) NULL;
IF OBJECT_ID('dbo.BrowseViews') IS NULL
BEGIN
  CREATE TABLE dbo.BrowseViews(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Src VARCHAR(8) NOT NULL, Vis VARCHAR(64) NOT NULL, Pkey NVARCHAR(40) NOT NULL,
    Title NVARCHAR(200) NULL, Cat NVARCHAR(100) NULL, Url NVARCHAR(600) NULL, Price NVARCHAR(40) NULL, N INT NOT NULL DEFAULT 1,
    FirstAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), LastAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), DoneAt DATETIME2 NULL, PRIMARY KEY(StoreId, Src, Vis, Pkey));
  CREATE INDEX IX_BrowseViews_Due ON dbo.BrowseViews(LastAt) INCLUDE(N, DoneAt);
END
IF OBJECT_ID('dbo.BrowseLinks') IS NULL
  CREATE TABLE dbo.BrowseLinks(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Src VARCHAR(8) NOT NULL, Vis VARCHAR(64) NOT NULL, Phone NVARCHAR(20) NOT NULL,
    Name NVARCHAR(100) NULL, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY(StoreId, Src, Vis));
IF OBJECT_ID('dbo.BrowseNudges') IS NULL
BEGIN
  CREATE TABLE dbo.BrowseNudges(Id BIGINT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Src VARCHAR(8) NOT NULL,
    Phone NVARCHAR(20) NOT NULL, Name NVARCHAR(100) NULL, Pkey NVARCHAR(40) NOT NULL, Title NVARCHAR(200) NULL, Cat NVARCHAR(100) NULL, Url NVARCHAR(600) NULL,
    Price NVARCHAR(40) NULL, Views INT NOT NULL, Status VARCHAR(12) NOT NULL, Note NVARCHAR(300) NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    SentAt DATETIME2 NULL, BoughtAt DATETIME2 NULL);
  CREATE INDEX IX_BrowseNudges_Phone ON dbo.BrowseNudges(StoreId, Phone);
END
-- a Shopify checkout's token -> the visitor who started it (the abandoned-cart webhook or the order brings the number later)
IF OBJECT_ID('dbo.BrowseTokens') IS NULL
  CREATE TABLE dbo.BrowseTokens(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Token VARCHAR(64) NOT NULL, Vis VARCHAR(64) NOT NULL,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY(StoreId, Token));", c)) cmd.ExecuteNonQuery();
        }

        // ---------- the owner's settings ----------
        public class Set { public bool On; public int Min; public string Coupon, Pixel; }
        public static Set Get(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT BrowseOn, BrowseMin, BrowseCoupon, BrowsePixel FROM dbo.Stores WHERE Id=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return new Set { On = false, Min = Usual };
                int m = r["BrowseMin"] is int ? (int)r["BrowseMin"] : Usual;
                return new Set { On = (bool)r["BrowseOn"], Min = Counts.Contains(m) ? m : Usual, Coupon = r["BrowseCoupon"] as string, Pixel = r["BrowsePixel"] as string };
            }
        }
        public static void Save(SqlConnection c, int storeId, bool on, int min, string coupon)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET BrowseOn=@o, BrowseMin=@m, BrowseCoupon=@k WHERE Id=@s", "@o", on, "@m", Counts.Contains(min) ? min : Usual,
                "@k", string.IsNullOrWhiteSpace(coupon) ? (object)DBNull.Value : coupon.Trim(), "@s", storeId)) cmd.ExecuteNonQuery();
        }

        // ---------- 1. a look ----------
        static string Cut(string s, int n) { s = s == null ? null : Regex.Replace(s, @"[\u0000-\u001F]", " ").Trim(); return string.IsNullOrEmpty(s) ? null : s.Length > n ? s.Substring(0, n) : s; }
        public static bool VisOk(string v) { return v != null && Regex.IsMatch(v, "^[A-Za-z0-9_-]{8,64}$"); }

        public static void Saw(SqlConnection c, int storeId, string src, string vis, string pkey, string title = null, string cat = null, string url = null, string price = null)
        {
            if (!VisOk(vis) || string.IsNullOrEmpty(pkey) || pkey.Length > 40) return;
            if (!Web.Allow("browse-v:" + storeId + ":" + vis, 120, TimeSpan.FromHours(1))) return;
            // a refresh (5 minutes) isn't a second look; after 14 quiet days the count starts again
            // (one UPDATE: a MERGE may not have two WHEN MATCHED ... UPDATE; SET reads the row as it was)
            const string sql = @"
UPDATE dbo.BrowseViews SET
  N = CASE WHEN LastAt < DATEADD(DAY,-@w,SYSUTCDATETIME()) THEN 1 ELSE N+1 END,
  FirstAt = CASE WHEN LastAt < DATEADD(DAY,-@w,SYSUTCDATETIME()) THEN SYSUTCDATETIME() ELSE FirstAt END,
  DoneAt = CASE WHEN LastAt < DATEADD(DAY,-@w,SYSUTCDATETIME()) THEN NULL ELSE DoneAt END,
  LastAt = SYSUTCDATETIME(), Title=ISNULL(@t,Title), Cat=ISNULL(@c,Cat), Url=ISNULL(@u,Url), Price=ISNULL(@p,Price)
WHERE StoreId=@s AND Src=@src AND Vis=@v AND Pkey=@k AND LastAt < DATEADD(MINUTE,-5,SYSUTCDATETIME());
IF @@ROWCOUNT=0 AND NOT EXISTS (SELECT 1 FROM dbo.BrowseViews WHERE StoreId=@s AND Src=@src AND Vis=@v AND Pkey=@k)
  INSERT INTO dbo.BrowseViews(StoreId, Src, Vis, Pkey, Title, Cat, Url, Price) VALUES(@s, @src, @v, @k, @t, @c, @u, @p);";
            try
            {
                using (var cmd = Db.Cmd(c, sql, "@s", storeId, "@src", src, "@v", vis, "@k", pkey, "@w", WindowDays, "@t", (object)Cut(title, 200) ?? DBNull.Value, "@c", (object)Cut(cat, 100) ?? DBNull.Value,
                    "@u", (object)Cut(url, 600) ?? DBNull.Value, "@p", (object)Cut(price, 40) ?? DBNull.Value)) cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // two looks at the same moment: one row
        }

        // ---------- 2. who he is ----------
        public static void Link(SqlConnection c, int storeId, string src, string vis, string phone, string name = null)
        {
            phone = ShopOrders.Mobile(phone) ?? Offers.Norm(phone);
            if (!VisOk(vis) || phone == null || phone.Length < 10 || phone.Length > 15) return;
            try
            {
                using (var cmd = Db.Cmd(c, @"MERGE dbo.BrowseLinks AS t USING (SELECT @s AS StoreId, @src AS Src, @v AS Vis) AS x ON t.StoreId=x.StoreId AND t.Src=x.Src AND t.Vis=x.Vis
WHEN MATCHED THEN UPDATE SET Phone=@p, Name=ISNULL(@n, t.Name), At=SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT(StoreId, Src, Vis, Phone, Name) VALUES(@s, @src, @v, @p, @n);", "@s", storeId, "@src", src, "@v", vis, "@p", phone, "@n", (object)Cut(FirstName(name), 100) ?? DBNull.Value)) cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }
        }
        // Shopify: a checkout began on this visitor; the abandoned-cart webhook or the order tells the number
        public static void Token(SqlConnection c, int storeId, string vis, string token)
        {
            if (!VisOk(vis) || token == null || !Regex.IsMatch(token, "^[A-Za-z0-9_-]{8,64}$")) return;
            try
            {
                using (var cmd = Db.Cmd(c, "IF NOT EXISTS (SELECT 1 FROM dbo.BrowseTokens WHERE StoreId=@s AND Token=@t) INSERT INTO dbo.BrowseTokens(StoreId, Token, Vis) VALUES(@s, @t, @v)", "@s", storeId, "@t", token, "@v", vis)) cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }
            // the webhook may have come first
            string phone = null, name = null;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Phone, Customer FROM dbo.CartReminders WHERE StoreId=@s AND Source='shopify' AND CheckoutId=@t AND Phone IS NOT NULL", "@s", storeId, "@t", token))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { phone = r[0] as string; name = r[1] as string; }
            if (phone != null) Link(c, storeId, Shopify, vis, phone, name);
        }
        // the abandoned-cart webhook / an order with this checkout's token and a number
        public static void TokenPhone(SqlConnection c, int storeId, string token, string phone, string name)
        {
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(phone)) return;
            string vis = null;
            using (var cmd = Db.Cmd(c, "SELECT Vis FROM dbo.BrowseTokens WHERE StoreId=@s AND Token=@t", "@s", storeId, "@t", token)) vis = cmd.ExecuteScalar() as string;
            if (vis != null) Link(c, storeId, Shopify, vis, phone, name);
        }

        // an order from this number: what he was looking at is bought (a message that went = a sale it brought back)
        public static void Bought(SqlConnection c, int storeId, string phone)
        {
            phone = ShopOrders.Mobile(phone) ?? Offers.Norm(phone);
            if (phone == null) return;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.BrowseNudges SET BoughtAt=SYSUTCDATETIME() WHERE StoreId=@s AND Phone=@p AND BoughtAt IS NULL AND CreatedAt > DATEADD(DAY,-@d,SYSUTCDATETIME())",
                "@s", storeId, "@p", phone, "@d", WindowDays)) cmd.ExecuteNonQuery();
        }

        // ---------- 3. the ones due (Jobs) ----------
        class Cand { public int StoreId, N; public string Src, Vis, Pkey, Title, Cat, Url, Price, Phone, Name; public DateTime FirstAt, LastAt; }

        public static async Task Run(SqlConnection c, CancellationToken ct)
        {
            if (WaNotify.QuietUntil().HasValue) return;   // night: the morning sends them (two short queries when nothing is due)
            // «متجري»: a device that ordered before already says who it is
            using (var cmd = Db.Cmd(c, @"
INSERT INTO dbo.BrowseLinks(StoreId, Src, Vis, Phone, Name)
SELECT d.StoreId, 'shop', d.Vis, o.Phone, LEFT(o.Name, 100) FROM (SELECT DISTINCT v.StoreId, v.Vis FROM dbo.BrowseViews v JOIN dbo.Stores s ON s.Id=v.StoreId
    WHERE v.Src='shop' AND v.DoneAt IS NULL AND v.N >= ISNULL(s.BrowseMin, @u) AND v.LastAt < DATEADD(HOUR,-@h,SYSUTCDATETIME())
      AND NOT EXISTS (SELECT 1 FROM dbo.BrowseLinks l WHERE l.StoreId=v.StoreId AND l.Src='shop' AND l.Vis=v.Vis)) d
CROSS APPLY (SELECT TOP 1 Phone, Name FROM dbo.ShopOrders o WHERE o.StoreId=d.StoreId AND o.Device=d.Vis AND o.Phone<>'' ORDER BY o.Id DESC) o", "@u", Usual, "@h", LeftHours)) { cmd.CommandTimeout = 60; cmd.ExecuteNonQuery(); }

            var list = new List<Cand>();
            using (var cmd = Db.Cmd(c, @"
SELECT TOP 300 v.StoreId, v.Src, v.Vis, v.Pkey, v.Title, v.Cat, v.Url, v.Price, v.N, v.FirstAt, v.LastAt, l.Phone, l.Name
FROM dbo.BrowseViews v JOIN dbo.Stores s ON s.Id=v.StoreId JOIN dbo.BrowseLinks l ON l.StoreId=v.StoreId AND l.Src=v.Src AND l.Vis=v.Vis
WHERE v.DoneAt IS NULL AND v.N >= ISNULL(s.BrowseMin, @u) AND v.LastAt < DATEADD(HOUR,-@h,SYSUTCDATETIME()) AND v.LastAt > DATEADD(DAY,-@o,SYSUTCDATETIME()) AND s.Status='active'
ORDER BY v.LastAt", "@u", Usual, "@h", LeftHours, "@o", OldDays))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    list.Add(new Cand { StoreId = (int)r["StoreId"], Src = (string)r["Src"], Vis = (string)r["Vis"], Pkey = (string)r["Pkey"], Title = r["Title"] as string, Cat = r["Cat"] as string,
                        Url = r["Url"] as string, Price = r["Price"] as string, N = (int)r["N"], FirstAt = Utc(r["FirstAt"]), LastAt = Utc(r["LastAt"]), Phone = (string)r["Phone"], Name = r["Name"] as string });
            // too old to write about now: done, quietly
            using (var cmd = Db.Cmd(c, "UPDATE dbo.BrowseViews SET DoneAt=SYSUTCDATETIME() WHERE DoneAt IS NULL AND LastAt < DATEADD(DAY,-@o,SYSUTCDATETIME()) AND N >= 3", "@o", OldDays)) cmd.ExecuteNonQuery();
            if (list.Count == 0) return;

            var stores = new Dictionary<int, StoreInfo>(); var datas = new Dictionary<int, ShopData>(); var sets = new Dictionary<int, Set>();
            // one message per number: the product he looked at most
            foreach (var g in list.GroupBy(x => x.StoreId + "|" + x.Phone))
            {
                if (ct.IsCancellationRequested) return;
                var one = g.OrderByDescending(x => x.N).ThenByDescending(x => x.LastAt).First();
                StoreInfo s; if (!stores.TryGetValue(one.StoreId, out s)) stores[one.StoreId] = s = Db.StoreById(c, one.StoreId);
                Set set; if (!sets.TryGetValue(one.StoreId, out set)) sets[one.StoreId] = set = Get(c, one.StoreId);
                try { await One(c, s, set, one, datas); }
                catch (Exception ex) { Log.Error(ex); }
                foreach (var x in g) using (var cmd = Db.Cmd(c, "UPDATE dbo.BrowseViews SET DoneAt=SYSUTCDATETIME() WHERE StoreId=@s AND Src=@src AND Vis=@v AND Pkey=@k", "@s", x.StoreId, "@src", x.Src, "@v", x.Vis, "@k", x.Pkey)) cmd.ExecuteNonQuery();
            }
        }

        static async Task One(SqlConnection c, StoreInfo s, Set set, Cand d, Dictionary<int, ShopData> datas)
        {
            if (s == null) return;
            // «متجري»: the product as it is now (its name, section, price and link)
            Shop sh = null;
            if (d.Src == Shop)
            {
                sh = Shops.ByStore(c, s.Id); if (sh == null || ShopTemplates.Buys(sh.Look(false))) return;   // «وكالة»: the store buys, nothing to sell him
                ShopData data; if (!datas.TryGetValue(s.Id, out data)) datas[s.Id] = data = ShopCache.Get(c, sh);
                int pid; ShopProd p;
                if (data == null || !int.TryParse(d.Pkey, out pid) || !data.ById.TryGetValue(pid, out p) || !p.Shown) return;   // not there any more
                d.Title = p.Name; d.Url = sh.Url + "/p/" + p.Slug; d.Price = ShopOrders.Money(p.Price);
                ShopCat k; int cat = p.MainCat > 0 ? p.MainCat : p.Cats.FirstOrDefault();
                d.Cat = cat > 0 && data.CatById.TryGetValue(cat, out k) ? k.Name : null;
                // he bought it since he started looking
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.ShopOrderItems i JOIN dbo.ShopOrders o ON o.Id=i.OrderId WHERE o.StoreId=@s AND o.Phone=@p AND i.ProductId=@k AND o.CreatedAt >= @f",
                    "@s", s.Id, "@p", d.Phone, "@k", pid, "@f", d.FirstAt.AddDays(-1))) if ((int)cmd.ExecuteScalar() > 0) return;
            }
            else
            {
                if (string.IsNullOrEmpty(d.Title)) return;
                using (var cmd = Db.Cmd(c, @"SELECT COUNT(*) FROM dbo.CrmOrders o WHERE o.StoreId=@s AND o.Source='shopify' AND o.Phone=@p AND o.OrderedAt >= @f
                    AND (o.Items LIKE @t OR EXISTS (SELECT 1 FROM dbo.CrmLines l WHERE l.CrmId=o.Id AND l.Name LIKE @t))", "@s", s.Id, "@p", d.Phone, "@f", d.FirstAt.AddDays(-1), "@t", "%" + Like(d.Title) + "%"))
                    if ((int)cmd.ExecuteScalar() > 0) return;
            }
            // any order since his last look: he just bought, don't write about something else
            if (OrderedSince(c, s.Id, d.Phone, d.LastAt.AddMinutes(-30))) return;
            // nothing like it lately: this, or a cart reminder
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.BrowseNudges WHERE StoreId=@s AND Phone=@p AND CreatedAt > DATEADD(DAY,-@g,SYSUTCDATETIME())", "@s", s.Id, "@p", d.Phone, "@g", GapDays))
                if ((int)cmd.ExecuteScalar() > 0) return;
            bool cart;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.CartReminders WHERE StoreId=@s AND Phone=@p AND (Status='waiting' OR SentAt > DATEADD(DAY,-@g,SYSUTCDATETIME()))", "@s", s.Id, "@p", d.Phone, "@g", CartDays))
                cart = (int)cmd.ExecuteScalar() > 0;

            string status = "sent", note = null;
            if (cart) { status = "skipped"; note = "اتبعتله تذكير بالسلة"; }
            else if (!set.On) { status = "off"; note = "الرسالة مقفولة من الإعدادات"; }
            else if (Billing.Expired(s)) { status = "skipped"; note = "الباقة خلصت"; }
            else if (!PlanGate.Allows(c, s, Feature)) { status = "skipped"; note = "باقتك الحالية مش شاملة الميزة دي"; }
            else if (sh != null && !Shops.Open(c, s, sh)) { status = "skipped"; note = "المتجر مقفول"; }
            else if (WaOptOut.Has(c, s.Id, d.Phone)) { status = "skipped"; note = "الزبون طلب مايوصلهوش رسايل زي دي"; }
            else { var cant = WaNotify.CantSend(c, s); if (cant != null) { status = "skipped"; note = cant; } }
            if (status == "sent" && !Web.Allow("browse:" + s.Id, PerHour, TimeSpan.FromHours(1))) { status = "skipped"; note = "اتبعت كتير في الساعة دي"; }

            long id;
            using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.BrowseNudges(StoreId, Src, Phone, Name, Pkey, Title, Cat, Url, Price, Views, Status, Note) OUTPUT INSERTED.Id
                VALUES(@s, @src, @p, @n, @k, @t, @c, @u, @pr, @v, @st, @no)", "@s", s.Id, "@src", d.Src, "@p", d.Phone, "@n", (object)d.Name ?? DBNull.Value, "@k", d.Pkey,
                "@t", (object)Cut(d.Title, 200) ?? DBNull.Value, "@c", (object)Cut(d.Cat, 100) ?? DBNull.Value, "@u", (object)Cut(d.Url, 600) ?? DBNull.Value,
                "@pr", (object)Cut(d.Price, 40) ?? DBNull.Value, "@v", d.N, "@st", status == "sent" ? "sending" : status, "@no", (object)note ?? DBNull.Value))
                id = (long)cmd.ExecuteScalar();
            Crm.Forget(s.Id);
            if (status != "sent") return;
            var why = await WaNotify.ToCustomer(c, s, d.Phone, Message(sh != null ? sh.Name : s.Name, d, set.Coupon), "sb-look-" + id);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.BrowseNudges SET Status=@st, Note=@n, SentAt=CASE WHEN @st='sent' THEN SYSUTCDATETIME() ELSE NULL END WHERE Id=@id",
                "@st", why == null ? "sent" : "failed", "@n", (object)Cut(why, 300) ?? DBNull.Value, "@id", id)) cmd.ExecuteNonQuery();
        }

        static bool OrderedSince(SqlConnection c, int storeId, string phone, DateTime since)
        {
            using (var cmd = Db.Cmd(c, @"SELECT (SELECT COUNT(*) FROM dbo.ShopOrders WHERE StoreId=@s AND Phone=@p AND CreatedAt >= @f) + (SELECT COUNT(*) FROM dbo.CrmOrders WHERE StoreId=@s AND Phone=@p AND OrderedAt >= @f)",
                "@s", storeId, "@p", phone, "@f", since)) return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        public static string Message(string shop, string name, string title, string price, string url, string coupon)
        {
            var sb = new StringBuilder();
            sb.Append("أهلًا").Append(string.IsNullOrWhiteSpace(name) ? "" : " " + name).Append(" 👋\n");
            sb.Append("شكل *").Append(title).Append("* عاجبك 👀").Append(string.IsNullOrWhiteSpace(shop) ? "" : "\nإحنا *" + shop + "*،").Append(" وحبينا نقولك إنه لسه متاح");
            sb.Append(string.IsNullOrWhiteSpace(price) ? "." : " بـ *" + price + "*.").Append('\n');
            sb.Append("\nلو فيه حيرة في المقاس أو اللون أو سؤال عن الشحن، إحنا هنا ونرد عليك على طول.\n");   // no gendered verb (Carts.StopLine)
            if (!string.IsNullOrWhiteSpace(coupon)) sb.Append("\n🎁 كود خصم لو الطلب النهارده: *").Append(coupon.Trim()).Append("*\n");
            if (!string.IsNullOrWhiteSpace(url)) sb.Append("\nوالطلب من هنا 👇\n").Append(url).Append('\n');
            sb.Append("\n").Append(Carts.StopLine);
            return sb.ToString();
        }
        static string Message(string shop, Cand d, string coupon) { return Message(shop, d.Name, d.Title, d.Price, d.Url, coupon); }

        // A line for the assistant when he answers: what the message was about
        public static string Note(SqlConnection c, int storeId, string chatKey)
        {
            var phone = WaChat.Digits(chatKey);
            if (phone == null) return "";
            using (var cmd = Db.Cmd(c, @"SELECT TOP 1 Title, Price, Url FROM dbo.BrowseNudges WHERE StoreId=@s AND Phone=@p AND Status='sent' AND SentAt > DATEADD(DAY,-3,SYSUTCDATETIME()) ORDER BY SentAt DESC", "@s", storeId, "@p", phone))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return "";
                return "\n- الزبون ده اتبعتله رسالة إن «" + (r["Title"] as string) + "» لسه متاح" + (r["Price"] is string ? " بـ " + r["Price"] : "") + " (كان بيتفرج عليه كذا مرة)" +
                       (r["Url"] is string ? "، لينكه: " + r["Url"] : "") + ". لو ردّ ساعده يختار ويطلب. ماتقولش إننا كنا بنراقبه أو إننا شايفين بيتفرج على إيه، وماتضغطش عليه.";
            }
        }

        // ---------- 4. «زبايني»: the group, by section ----------
        public class Look { public string Phone, Name, Title, Cat; public DateTime At; public bool Bought; }
        public static List<Look> Recent(SqlConnection c, int storeId)
        {
            var list = new List<Look>();
            using (var cmd = Db.Cmd(c, "SELECT Phone, Name, Title, Cat, CreatedAt, BoughtAt FROM dbo.BrowseNudges WHERE StoreId=@s AND CreatedAt > DATEADD(DAY,-@d,SYSUTCDATETIME()) ORDER BY CreatedAt", "@s", storeId, "@d", RecentDays))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add(new Look { Phone = (string)r[0], Name = r[1] as string, Title = r[2] as string, Cat = r[3] as string, At = Utc(r[4]), Bought = !(r[5] is DBNull) });
            return list;
        }
        public const string NoCat = "من غير قسم";
        public static string CatOf(string cat) { return string.IsNullOrWhiteSpace(cat) ? NoCat : cat; }

        // ---------- 5. the owner's page (the «🚀 مميزات الواتساب» card) ----------
        public static Dictionary<string, object> State(SqlConnection c, StoreInfo s)
        {
            var set = Get(c, s.Id);
            int sent = 0, bought = 0, all = 0; var last = new List<object>(); var cats = new Dictionary<string, int>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP 200 Name, Title, Cat, Views, Status, Note, CreatedAt, SentAt, BoughtAt, Phone FROM dbo.BrowseNudges WHERE StoreId=@s AND CreatedAt > DATEADD(DAY,-@d,SYSUTCDATETIME()) ORDER BY CreatedAt DESC", "@s", s.Id, "@d", RecentDays))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    all++; string st = (string)r["Status"]; bool b = !(r["BoughtAt"] is DBNull);
                    if (st == "sent") sent++; if (b && st == "sent") bought++;
                    if (!b) { var k = CatOf(r["Cat"] as string); int n; cats.TryGetValue(k, out n); cats[k] = n + 1; }
                    if (last.Count < 10) last.Add(new Dictionary<string, object> { { "name", r["Name"] as string ?? "" }, { "phone", ShopOrders.Local((string)r["Phone"]) }, { "title", r["Title"] as string ?? "" }, { "cat", r["Cat"] as string ?? "" },
                        { "views", (int)r["Views"] }, { "status", b && st == "sent" ? "bought" : st }, { "note", r["Note"] as string ?? "" }, { "at", Iso(r["CreatedAt"]) } });
                }
            bool shopify = ShopifyAdmin.For(s) != null && s.ShopifyOAuth;
            return new Dictionary<string, object> {
                { "on", set.On }, { "min", set.Min }, { "counts", Counts }, { "coupon", set.Coupon ?? "" },
                { "shop", Shops.ByStore(c, s.Id) != null }, { "shopify", shopify }, { "pixel", !string.IsNullOrEmpty(set.Pixel) }, { "pixelScopes", shopify && PixelScopes(s.ShopifyScopes) },
                { "days", RecentDays }, { "all", all }, { "sent", sent }, { "bought", bought },
                { "cats", cats.OrderByDescending(x => x.Value).Select(x => new Dictionary<string, object> { { "name", x.Key }, { "n", x.Value } }).ToList() }, { "last", last },
                { "sample", Message(s.Name, "أحمد", "الجاكيت الجلد", "1,250 ج.م", "https://…", set.Coupon) }
            };
        }

        // ---------- 6. Shopify: the app's web pixel ----------
        public const string PixelScopesText = "write_pixels,read_customer_events";
        public static bool PixelScopes(string scopes) { return ShopifyAdmin.Has(scopes, "write_pixels") && ShopifyAdmin.Has(scopes, "read_customer_events"); }
        // the pixel's account id: the store and a signature (the pixel posts it back with each event)
        public static string Account(int storeId) { return storeId + "." + Sig(storeId); }
        static string Sig(int storeId)
        {
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes("browse-pixel|" + (Web.Setting("AuthSecret") ?? ""))))
                return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(storeId.ToString(CultureInfo.InvariantCulture))).Take(10).Select(b => b.ToString("x2")));
        }
        public static int StoreOf(string account)
        {
            var m = Regex.Match(account ?? "", @"^(\d{1,9})\.([a-f0-9]{20})$"); int id;
            if (!m.Success || !int.TryParse(m.Groups[1].Value, out id)) return 0;
            string a = Sig(id), b = m.Groups[2].Value; int diff = a.Length ^ b.Length; for (int i = 0; i < a.Length && i < b.Length; i++) diff |= a[i] ^ b[i]; return diff == 0 ? id : 0;
        }

        // the store's app has the pixel's scopes: turn the pixel on (webPixelCreate, or update when it's there already). Jobs and the link.
        public static async Task<string> PixelOn(SqlConnection c, StoreInfo s, CancellationToken ct)
        {
            var creds = ShopifyAdmin.For(s);
            if (creds == null || !s.ShopifyOAuth || !PixelScopes(s.ShopifyScopes)) return "no_scopes";
            var settings = JsonSerializer.Serialize(new { accountID = Account(s.Id) });
            const string create = "mutation($p: WebPixelInput!) { webPixelCreate(webPixel: $p) { webPixel { id } userErrors { code field message } } }";
            var g = await ShopifyAdmin.Query(creds, create, new { p = new { settings } }, ct);
            string id = PixelId(g.Data, "webPixelCreate"), err = Errors(g.Data, "webPixelCreate");
            if (id == null && err != null && err.IndexOf("TAKEN", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // already there (an older settings): read it and update it
                var q = await ShopifyAdmin.Query(creds, "{ webPixel { id } }", null, ct);
                JsonElement wp, v; if (q.Data.TryGetProperty("webPixel", out wp) && wp.ValueKind == JsonValueKind.Object && wp.TryGetProperty("id", out v)) id = v.GetString();
                if (id != null)
                {
                    var u = await ShopifyAdmin.Query(creds, "mutation($id: ID!, $p: WebPixelInput!) { webPixelUpdate(id: $id, webPixel: $p) { webPixel { id } userErrors { code field message } } }", new { id, p = new { settings } }, ct);
                    err = Errors(u.Data, "webPixelUpdate"); if (err != null) id = null;
                }
            }
            if (id == null) return err ?? "no_pixel";
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET BrowsePixel=@p WHERE Id=@s", "@p", id, "@s", s.Id)) cmd.ExecuteNonQuery();
            return null;
        }
        static string PixelId(JsonElement data, string op)
        {
            JsonElement o, wp, v;
            return data.ValueKind == JsonValueKind.Object && data.TryGetProperty(op, out o) && o.ValueKind == JsonValueKind.Object && o.TryGetProperty("webPixel", out wp) && wp.ValueKind == JsonValueKind.Object && wp.TryGetProperty("id", out v) ? v.GetString() : null;
        }
        static string Errors(JsonElement data, string op)
        {
            JsonElement o, e;
            if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(op, out o) || o.ValueKind != JsonValueKind.Object || !o.TryGetProperty("userErrors", out e) || e.ValueKind != JsonValueKind.Array || e.GetArrayLength() == 0) return null;
            return string.Join("; ", e.EnumerateArray().Select(x => { JsonElement m, k; return (x.TryGetProperty("code", out k) && k.ValueKind == JsonValueKind.String ? k.GetString() + ": " : "") + (x.TryGetProperty("message", out m) ? m.GetString() : ""); }));
        }
        // Jobs, every hour: an app that has the scopes now (a new version + «حدّث الصلاحيات») and no pixel yet
        public static async Task Pixels(SqlConnection c, CancellationToken ct)
        {
            if (!Web.Allow("browse-pixels", 1, TimeSpan.FromMinutes(55))) return;
            var ids = new List<int>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 20 Id FROM dbo.Stores WHERE ShopifyOAuth=1 AND BrowsePixel IS NULL AND ShopifyScopes LIKE '%write_pixels%' AND ShopifyScopes LIKE '%read_customer_events%' AND Status='active'"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(r.GetInt32(0));
            foreach (var id in ids)
            {
                if (ct.IsCancellationRequested) return;
                try { var why = await PixelOn(c, Db.StoreById(c, id), ct); if (why != null && why != "no_scopes") Log.Error(new Exception("browse pixel " + id + ": " + why)); }
                catch (Exception ex) { Log.Error(ex); }
            }
        }

        static string Like(string s) { return Regex.Replace(s ?? "", @"[\[\]%_]", "[$0]"); }
        static string FirstName(string full) { var f = (full ?? "").Trim().Split(' ')[0]; return f.Length > 0 ? f : null; }
        static DateTime Utc(object v) { return DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc); }
        static string Iso(object v) { return v == null || v == DBNull.Value ? "" : Utc(v).ToString("o"); }
    }

    // api/px.ashx — Sellybot's Shopify web pixel posts here (no cookies, any origin: it runs in Shopify's sandbox).
    //   {a: account, e: "v"|"k"|"o", cid: the visitor, p: {id, title, type, url, price}, t: the checkout token, ph: a phone, n: a name, o: the order id}
    public class PixelHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.AddHeader("Access-Control-Allow-Origin", "*"); res.AddHeader("Access-Control-Allow-Headers", "Content-Type"); res.AddHeader("Access-Control-Allow-Methods", "POST, OPTIONS");
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (req.HttpMethod == "OPTIONS") { res.StatusCode = 204; return; }
            if (req.HttpMethod != "POST" || !Db.Configured || req.ContentLength > 4000) { res.StatusCode = 400; return; }
            string ip = Web.Ip(req);
            if (!Web.Allow("px:" + ip, 240, TimeSpan.FromMinutes(10))) { res.StatusCode = 429; return; }
            Dictionary<string, object> b;
            try { b = Web.Body(req, 4000); } catch { res.StatusCode = 400; return; }
            int storeId = Browse.StoreOf(Web.Str(b, "a", 40));
            string vis = Web.Str(b, "cid", 80), ev = Web.Str(b, "e", 4);
            if (storeId == 0 || !Browse.VisOk(vis)) { res.StatusCode = 204; return; }
            try
            {
                using (var c = Db.Open())
                {
                    if (ev == "v")
                    {
                        object po; var p = b.TryGetValue("p", out po) ? po as Dictionary<string, object> : null;
                        if (p == null) { res.StatusCode = 204; return; }
                        string id = Regex.Match(Web.Str(p, "id", 80) ?? "", @"\d{3,20}$").Value;
                        if (id.Length > 0) Browse.Saw(c, storeId, Browse.Shopify, vis, id, Web.Str(p, "title", 200), Web.Str(p, "type", 100), SafeUrl(Web.Str(p, "url", 600)), Web.Str(p, "price", 40));
                        // a customer signed in to the store: Shopify gives the pixel his number
                        string cph = Web.Str(b, "ph", 30); if (!string.IsNullOrEmpty(cph)) { var n = OrderConfirm.Phone(cph, "EG"); if (n != null) Browse.Link(c, storeId, Browse.Shopify, vis, n, Web.Str(b, "n", 100)); }
                    }
                    else if (ev == "k" || ev == "o")
                    {
                        string tok = Web.Str(b, "t", 64), ph = Web.Str(b, "ph", 30), name = Web.Str(b, "n", 100);
                        if (!string.IsNullOrEmpty(tok)) Browse.Token(c, storeId, vis, tok);
                        if (!string.IsNullOrEmpty(ph)) { var n = OrderConfirm.Phone(ph, "EG"); if (n != null) Browse.Link(c, storeId, Browse.Shopify, vis, n, name); }
                        if (ev == "o")
                        {
                            // the order: its number from what «زبايني» pulled (the order webhook may be faster than the pixel, or slower)
                            string oid = Regex.Match(Web.Str(b, "o", 80) ?? "", @"\d{3,20}$").Value;
                            if (oid.Length > 0)
                                using (var cmd = Db.Cmd(c, "SELECT TOP 1 Phone, Customer FROM dbo.CrmOrders WHERE StoreId=@s AND Source='shopify' AND (OrderId=@o OR OrderId LIKE '%/' + @o) AND Phone IS NOT NULL", "@s", storeId, "@o", oid))
                                using (var r = cmd.ExecuteReader()) if (r.Read()) { var n = r[0] as string; var nm = r[1] as string; r.Close(); Browse.Link(c, storeId, Browse.Shopify, vis, n, nm); Browse.Bought(c, storeId, n); }
                        }
                    }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
            res.StatusCode = 204;
        }
        static string SafeUrl(string u) { return u != null && Regex.IsMatch(u, @"^https://[^\s<>""']+$") ? u.Split('?')[0] : null; }
    }
}
