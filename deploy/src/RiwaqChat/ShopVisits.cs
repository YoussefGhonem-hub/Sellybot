// «متجري»: who visits the store and what they look at, told to the owner (the store's home, the phone app, the 🔔 bell),
// and the owner's reminders (the user, 2026-11-30):
//   - where each visit came from (dbo.ShopVisitSrc, by Cairo day): the storefront sends the landing's source with the visit's first
//     hit (core.js: utm_source / fbclid / the referrer's host; nothing = direct), named the way the orders' sources are (ShopDesk.Source);
//   - who is on the store now: the visitors whose browser sent something in the last 5 minutes (in memory only, never written);
//   - the products seen most in the span, with how many put them in the cart and bought them;
//   - 22:00 Cairo: the day («يومك في متجرك»: visitors, orders, the product seen most, where they came from, what waits for the owner);
//   - 11:00 Cairo: the orders that wait for the owner (not confirmed, confirmed and not shipped, the delivery day chosen for today);
//   - an order someone else marked delivered (a shipping company, the API): a notification, never a WhatsApp (it would ring all day).
// Each of the three has its switch in «الإعدادات» › «التذكير والملخص اليومي» (alerts.daily / remind / delivered, on by default); the day
// and the reminder also go on WhatsApp from the store's number while alerts.dailyWa / remindWa are on (on by default, like the other
// alerts of «متجري»; not tied to alerts.wa, which is «ابعتلي رسالة واتساب مع كل أوردر»). The notification kinds are the old ones (store / order / ship): the 1.1.0 phone app drops new kinds.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RiwaqChat
{
    public static class ShopVisits
    {
        public const string Schema = @"
IF OBJECT_ID('dbo.ShopVisitSrc') IS NULL
  CREATE TABLE dbo.ShopVisitSrc(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Day DATE NOT NULL, Src NVARCHAR(40) NOT NULL, N INT NOT NULL DEFAULT 0, PRIMARY KEY(StoreId, Day, Src));
-- the day's summary ('d') and the morning's reminder ('r'): claimed once per store and day, sent or not
IF OBJECT_ID('dbo.ShopDigests') IS NULL
  CREATE TABLE dbo.ShopDigests(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Kind CHAR(1) NOT NULL, Day DATE NOT NULL, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY(StoreId, Kind, Day));
";
        public const string Direct = "مباشر أو مش معروف";
        const string Others = "مواقع تانية";
        public const int DayHour = 22, RemindHour = 11;

        static void Exec(SqlConnection c, string sql, params object[] a) { using (var cmd = Db.Cmd(c, sql, a)) cmd.ExecuteNonQuery(); }
        static List<T> Rows<T>(SqlConnection c, Func<SqlDataReader, T> f, string sql, params object[] a) { var l = new List<T>(); using (var cmd = Db.Cmd(c, sql, a)) using (var r = cmd.ExecuteReader()) while (r.Read()) l.Add(f(r)); return l; }
        static int Num(SqlConnection c, string sql, params object[] a) { using (var cmd = Db.Cmd(c, sql, a)) { var v = cmd.ExecuteScalar(); return v is int ? (int)v : v == null || v is DBNull ? 0 : Convert.ToInt32(v, CultureInfo.InvariantCulture); } }
        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        static string Ar(long n) { return StoreEvents.Ar(n); }

        // ---------- where a visit came from ----------
        // raw = what the storefront saw on landing ("" = nothing: typed, a bookmark, an app that hides it)
        public static string Label(string raw)
        {
            raw = Regex.Replace(raw ?? "", @"[\u0000-\u001F]", "").Trim();
            if (raw.Length == 0) return Direct;
            var s = ShopDesk.Source(raw);
            if (Regex.IsMatch(s, @"[؀-ۿ]")) return s;               // one of the names we know (فيسبوك، إنستجرام، ...)
            s = Regex.Replace(s, @"^(www|m|l|lm)\.", "");
            return Regex.IsMatch(s, @"^[a-z0-9][a-z0-9._/ -]{0,38}$") ? s : Others;
        }
        public static void Came(SqlConnection c, int storeId, string raw)
        {
            var k = Label(raw);
            // a day keeps 30 names at most: the rest is «مواقع تانية»
            Exec(c, @"DECLARE @day DATE = CAST(DATEADD(HOUR,2,SYSUTCDATETIME()) AS DATE);
                IF @k NOT IN (@d, @o) AND NOT EXISTS (SELECT 1 FROM dbo.ShopVisitSrc WHERE StoreId=@s AND Day=@day AND Src=@k) AND (SELECT COUNT(*) FROM dbo.ShopVisitSrc WHERE StoreId=@s AND Day=@day) >= 30 SET @k = @o;
                MERGE dbo.ShopVisitSrc AS t USING (SELECT @s AS StoreId, @day AS Day, @k AS Src) AS x ON t.StoreId=x.StoreId AND t.Day=x.Day AND t.Src=x.Src
                WHEN MATCHED THEN UPDATE SET N=t.N+1 WHEN NOT MATCHED THEN INSERT(StoreId, Day, Src, N) VALUES(x.StoreId, x.Day, x.Src, 1);", "@s", storeId, "@k", k, "@d", Direct, "@o", Others);
        }

        // ---------- who is on the store now ----------
        static readonly ConcurrentDictionary<int, ConcurrentDictionary<string, long>> On = new ConcurrentDictionary<int, ConcurrentDictionary<string, long>>();
        static readonly TimeSpan NowFor = TimeSpan.FromMinutes(5);
        public static void Saw(int storeId, string ip)
        {
            if (string.IsNullOrEmpty(ip) || storeId <= 0) return;
            var m = On.GetOrAdd(storeId, _ => new ConcurrentDictionary<string, long>());
            if (m.Count > 5000) Prune(m);
            m[ip] = DateTime.UtcNow.Ticks;
        }
        static void Prune(ConcurrentDictionary<string, long> m) { long old = (DateTime.UtcNow - NowFor).Ticks; long t; foreach (var k in m.Where(x => x.Value < old).Select(x => x.Key).ToList()) m.TryRemove(k, out t); }
        public static int Now(int storeId) { ConcurrentDictionary<string, long> m; if (!On.TryGetValue(storeId, out m)) return 0; Prune(m); return m.Count; }

        // ---------- the store's home: the extra numbers of a span (days = 1 today, 7, 30) ----------
        public static void More(SqlConnection c, Shop sh, Dictionary<string, object> span, int days)
        {
            var d = ShopCache.Get(c, sh);
            object[] a = { "@s", sh.StoreId, "@d", days };
            const string Today = "DECLARE @today DATE = CAST(DATEADD(HOUR,2,SYSUTCDATETIME()) AS DATE); DECLARE @from DATETIME2 = DATEADD(HOUR,-2,CAST(DATEADD(DAY,-@d+1,@today) AS DATETIME2)); ";
            // the products seen most, and what became of them in the same days
            var seen = Rows(c, r => new[] { (int)r[0], (int)r[1], (int)r[2] }, Today + "SELECT TOP 6 ProductId, SUM(Views), SUM(Carts) FROM dbo.ShopProdDaily WHERE StoreId=@s AND Day>DATEADD(DAY,-@d,@today) GROUP BY ProductId HAVING SUM(Views)>0 ORDER BY SUM(Views) DESC, SUM(Carts) DESC", a);
            var sold = seen.Count == 0 ? new Dictionary<int, int>() : Rows(c, r => new[] { (int)r[0], (int)r[1] }, Today + "SELECT i.ProductId, SUM(i.Qty) FROM dbo.ShopOrderItems i JOIN dbo.ShopOrders o ON o.Id=i.OrderId WHERE i.StoreId=@s AND o.CreatedAt>=@from AND o.Status NOT IN ('cancelled','returned') AND o.Channel<>'gift' AND i.ProductId IN (" + string.Join(",", seen.Select(x => x[0])) + ") GROUP BY i.ProductId", a).ToDictionary(x => x[0], x => x[1]);
            var list = new List<Dictionary<string, object>>();
            foreach (var x in seen) { ShopProd p; if (!d.ById.TryGetValue(x[0], out p)) continue; int q; sold.TryGetValue(x[0], out q); list.Add(D("id", p.Id, "name", p.Name, "im", p.Pics.Count == 0 ? "" : p.Pics[0].Path, "views", x[1], "carts", x[2], "sold", q)); if (list.Count == 5) break; }
            span["seen"] = list;
            // where the visits came from (counted since 2026-11-30: before that, only how many)
            var src = Rows(c, r => new object[] { (string)r[0], (int)r[1] }, Today + "SELECT Src, SUM(N) FROM dbo.ShopVisitSrc WHERE StoreId=@s AND Day>DATEADD(DAY,-@d,@today) GROUP BY Src ORDER BY SUM(N) DESC", a);
            var named = src.Where(x => (string)x[0] != Others).ToList(); var top = named.Take(5).ToList();
            int rest = named.Skip(5).Sum(x => (int)x[1]) + src.Where(x => (string)x[0] == Others).Sum(x => (int)x[1]); if (rest > 0) top.Add(new object[] { Others, rest });
            span["from"] = top;
        }
        // yesterday, for «امبارح كانوا ...» beside today
        public static Dictionary<string, object> Yesterday(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, @"DECLARE @y DATE = DATEADD(DAY,-1,CAST(DATEADD(HOUR,2,SYSUTCDATETIME()) AS DATE)); DECLARE @f DATETIME2 = DATEADD(HOUR,-2,CAST(@y AS DATETIME2));
                SELECT ISNULL(SUM(Visitors),0), ISNULL(SUM(Visits),0) FROM dbo.ShopDaily WHERE StoreId=@s AND Day=@y;
                SELECT COUNT(*), ISNULL(SUM(CASE WHEN Status NOT IN ('cancelled','returned') THEN Total ELSE 0 END),0) FROM dbo.ShopOrders WHERE StoreId=@s AND CreatedAt>=@f AND CreatedAt<DATEADD(DAY,1,@f) AND Channel<>'gift'", "@s", storeId))
            using (var r = cmd.ExecuteReader())
            {
                r.Read(); var d = D("visitors", (int)r[0], "visits", (int)r[1]);
                r.NextResult(); r.Read(); d["orders"] = (int)r[0]; d["sales"] = (decimal)r[1];
                return d;
            }
        }

        // ---------- what waits for the owner (the reminder, the day, the home's cards) ----------
        public class Waits { public int Fresh, ToShip, Today, Returns, Back; public DateTime? OldestShip; public int All { get { return Fresh + ToShip; } } }
        public static Waits Waiting(SqlConnection c, int storeId)
        {
            var w = new Waits();
            using (var cmd = Db.Cmd(c, @"DECLARE @today NVARCHAR(10) = CONVERT(NVARCHAR(10), CAST(DATEADD(HOUR,2,SYSUTCDATETIME()) AS DATE), 23);
                SELECT ISNULL(SUM(CASE WHEN Status IN ('new','noreply') THEN 1 ELSE 0 END),0), ISNULL(SUM(CASE WHEN Status='confirmed' THEN 1 ELSE 0 END),0),
                  MIN(CASE WHEN Status='confirmed' THEN ISNULL(ConfirmedAt, CreatedAt) END),
                  ISNULL(SUM(CASE WHEN Status IN ('new','noreply','confirmed','shipped','out') AND Extras LIKE '%""day"":""' + @today + '%' THEN 1 ELSE 0 END),0)
                FROM dbo.ShopOrders WHERE StoreId=@s AND Test=0 AND Channel<>'gift' AND Status IN ('new','noreply','confirmed','shipped','out');
                SELECT COUNT(*) FROM dbo.ShopReturns WHERE StoreId=@s AND Status='new';
                SELECT COUNT(*) FROM dbo.Shipments WHERE StoreId=@s AND Source='shop' AND BackAt IS NOT NULL AND GotAt IS NULL AND BackAt>DATEADD(DAY,-60,SYSUTCDATETIME())", "@s", storeId))
            using (var r = cmd.ExecuteReader())
            {
                r.Read(); w.Fresh = (int)r[0]; w.ToShip = (int)r[1]; w.OldestShip = r[2] is DateTime ? DateTime.SpecifyKind((DateTime)r[2], DateTimeKind.Utc) : (DateTime?)null; w.Today = (int)r[3];
                r.NextResult(); r.Read(); w.Returns = (int)r[0];
                r.NextResult(); r.Read(); w.Back = (int)r[0];
            }
            return w;
        }

        // ---------- «رجعت من الشحن» (the returns page): orders the customer didn't take, the last 90 days, and the ones on their way back ----------
        // way: coming (the company is bringing it back) · back (it came back, the owner hasn't said «وصلتني») · got (in the owner's hands, or
        // marked returned by the owner)
        public static Dictionary<string, object> Back(SqlConnection c, int storeId)
        {
            var list = Rows(c, r =>
            {
                bool returned = (string)r["Status"] == "returned"; bool came = r["BackAt"] is DateTime, got = r["GotAt"] is DateTime;
                return D("id", Convert.ToInt64(r["Id"]), "no", (int)r["No"], "name", (string)r["Name"], "phone", ShopOrders.Local((string)r["Phone"]), "total", (decimal)r["Total"], "ship", (decimal)r["Ship"],
                    "why", r["ReasonText"] as string ?? r["CancelReason"] as string ?? "", "carrier", r["Carrier"] as string ?? "", "at", ShopView.Unix(DateTime.SpecifyKind((DateTime)r["StatusAt"], DateTimeKind.Utc)),
                    "way", !returned ? "coming" : came && !got ? "back" : "got");
            }, @"SELECT TOP 80 o.Id, o.No, o.Name, o.Phone, o.Total, o.Ship, o.CancelReason, o.Status, o.StatusAt, o.Carrier, sp.BackAt, sp.GotAt, sp.ReasonText
                FROM dbo.ShopOrders o OUTER APPLY (SELECT TOP 1 x.BackAt, x.GotAt, x.ReasonText, x.Ours FROM dbo.Shipments x WHERE x.StoreId=o.StoreId AND x.Source='shop' AND x.OrderId=CONVERT(NVARCHAR(64), o.Id) ORDER BY x.Id DESC) sp
                WHERE o.StoreId=@s AND o.Test=0 AND ((o.Status='returned' AND o.StatusAt>DATEADD(DAY,-90,SYSUTCDATETIME())) OR (o.Status IN ('shipped','out') AND sp.Ours='returning'))
                ORDER BY CASE WHEN o.Status<>'returned' THEN 0 WHEN sp.BackAt IS NOT NULL AND sp.GotAt IS NULL THEN 1 ELSE 2 END, o.StatusAt DESC", "@s", storeId);
            // the last 30 days: how many came back out of what reached the customers, and the shipping that went for nothing
            int got30, back30; decimal lost;
            using (var cmd = Db.Cmd(c, @"SELECT ISNULL(SUM(CASE WHEN Status='delivered' THEN 1 ELSE 0 END),0), ISNULL(SUM(CASE WHEN Status='returned' THEN 1 ELSE 0 END),0), ISNULL(SUM(CASE WHEN Status='returned' THEN Ship ELSE 0 END),0)
                FROM dbo.ShopOrders WHERE StoreId=@s AND Test=0 AND Status IN ('delivered','returned') AND StatusAt>DATEADD(DAY,-30,SYSUTCDATETIME())", "@s", storeId))
            using (var r = cmd.ExecuteReader()) { r.Read(); got30 = (int)r[0]; back30 = (int)r[1]; lost = (decimal)r[2]; }
            return D("list", list, "n", list.Count(x => (string)x["way"] != "got"), "got30", got30, "back30", back30, "lost30", lost);
        }

        // ---------- the switches (Settings.alerts), on unless turned off ----------
        static bool Alert(Shop sh, string k) { return ShopJson.Bool(ShopJson.At(ShopJson.Sub(sh.Settings, "alerts"), k), true); }

        // ---------- a shipping company (or the API) delivered an order ----------
        public static void Delivered(SqlConnection c, int storeId, ShopOrder o)
        {
            try
            {
                var sh = Shops.ByStore(c, storeId); if (sh == null || o == null || o.Test || !Alert(sh, "delivered")) return;
                var co = string.IsNullOrWhiteSpace(o.Carrier) ? null : o.Carrier.Trim();   // the company's name (Carriers.Made writes it)
                StoreEvents.Fire(c, storeId, "ship", "✅ أوردر " + o.NoText + " اتسلّم للزبون",
                    (o.Name ?? "").Trim() + (ShopGeo.Name(o.Gov).Length > 0 ? " · " + ShopGeo.Name(o.Gov) : "") + " · " + StoreEvents.Money(o.Total - o.Refund) + (co == null ? "" : "\nمع " + co),
                    StoreEvents.OrderRoute(o.Id), "shop-got-" + o.Id);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- Jobs: the reminder at 11:00 and the day at 22:00 (Cairo) ----------
        static readonly TimeZoneInfo Cairo = Zone();
        static TimeZoneInfo Zone() { foreach (var id in new[] { "Egypt Standard Time", "Africa/Cairo" }) try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { } return TimeZoneInfo.CreateCustomTimeZone("Cairo", TimeSpan.FromHours(2), "Cairo", "Cairo"); }

        public static async Task Run(SqlConnection c, CancellationToken ct)
        {
            if (!Shops.Ready) return;
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Cairo); int dh, rh; Hours(c, out dh, out rh);
            // a site asleep at the hour sends it when it wakes, but not the next day (the day's numbers are the Cairo day's),
            // and the morning's reminder not after the afternoon
            if (local.Hour >= dh) await Due(c, 'd', local.Date, ct);
            if (local.Hour >= rh && local.Hour < rh + 7) await Due(c, 'r', local.Date, ct);
        }
        // AppSettings ShopDigestHours = "<the day's hour>,<the reminder's hour>" (Cairo), "22,11" when not set; read fresh each run (one row)
        static void Hours(SqlConnection c, out int day, out int remind)
        {
            day = DayHour; remind = RemindHour; string v;
            using (var cmd = Db.Cmd(c, "SELECT Value FROM dbo.AppSettings WHERE [Key]='ShopDigestHours'")) v = cmd.ExecuteScalar() as string;
            var p = (v ?? "").Split(','); int a, b;
            if (p.Length == 2 && int.TryParse(p[0].Trim(), out a) && int.TryParse(p[1].Trim(), out b) && a >= 0 && a < 24 && b >= 0 && b < 24) { day = a; remind = b; }
        }

        static async Task Due(SqlConnection c, char kind, DateTime day, CancellationToken ct)
        {
            var ids = Rows(c, r => (int)r[0], @"SELECT TOP 25 sh.StoreId FROM dbo.Shops sh JOIN dbo.Stores s ON s.Id=sh.StoreId
                WHERE sh.Status='live' AND s.Status='active' AND NOT EXISTS (SELECT 1 FROM dbo.ShopDigests g WHERE g.StoreId=sh.StoreId AND g.Kind=@k AND g.Day=@d) ORDER BY sh.StoreId", "@k", kind.ToString(), "@d", day);
            foreach (var id in ids)
            {
                if (ct.IsCancellationRequested) return;
                // claimed first: whatever happens after, a store hears it once a day
                try { Exec(c, "INSERT INTO dbo.ShopDigests(StoreId, Kind, Day) VALUES(@s, @k, @d)", "@s", id, "@k", kind.ToString(), "@d", day); }
                catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { continue; }
                try { if (kind == 'd') await Day(c, id, day); else await Remind(c, id, day); }
                catch (Exception ex) { Log.Error(ex); }
            }
        }

        // «📦 عندك 5 أوردرات مستنياك»: nothing when nothing waits
        public static async Task<bool> Remind(SqlConnection c, int storeId, DateTime day)
        {
            var s = Db.StoreById(c, storeId); var sh = Shops.ByStore(c, storeId);
            if (s == null || sh == null || !Shops.Open(c, s, sh) || !Alert(sh, "remind")) return false;
            string title; var lines = RemindText(c, sh, out title); if (lines == null) return false;
            // the app opens «محتاجة رد», or «تتشحن» when only confirmed orders wait (the web opens the orders either way)
            StoreEvents.Fire(c, storeId, "order", title, string.Join("\n", lines), Waiting(c, storeId).Fresh > 0 ? "/m/orders" : "/m/orders?st=ship", "shop-remind-" + day.ToString("yyyyMMdd"));
            if (Alert(sh, "remindWa") && !string.IsNullOrEmpty(s.OwnerPhone))
                await WaNotify.ToOwner(c, s, "*" + title + "*\n" + string.Join("\n", lines) + "\n\nافتح «متجري» › الأوردرات.", "sb-shop-remind-" + storeId + "-" + day.ToString("yyyyMMdd"));
            return true;
        }
        // null = nothing waits
        public static List<string> RemindText(SqlConnection c, Shop sh, out string title)
        {
            title = null; var w = Waiting(c, sh.StoreId); if (w.All == 0 && w.Today == 0) return null;
            var lines = new List<string>();
            if (w.Fresh > 0) lines.Add("🧾 " + Pl(w.Fresh, "أوردر جديد مستني تأكيدك", "أوردرين جداد مستنيين تأكيدك", "أوردرات جديدة مستنية تأكيدك", "أوردر جديد مستني تأكيدك"));
            if (w.ToShip > 0) lines.Add("🚚 " + Pl(w.ToShip, "أوردر متأكد مستني يتشحن", "أوردرين متأكدين مستنيين يتشحنوا", "أوردرات متأكدة مستنية تتشحن", "أوردر متأكد مستني يتشحن") + Old(w.OldestShip));
            if (w.Today > 0) lines.Add("📅 " + Pl(w.Today, "أوردر الزبون اختار يستلمه النهارده", "أوردرين الزباين اختاروا يستلموهم النهارده", "أوردرات الزباين اختاروا يستلموها النهارده", "أوردر الزباين اختاروا يستلموه النهارده"));
            int n = Math.Max(w.All, w.Today);
            title = "📦 عندك " + Pl(n, "أوردر مستنيك", "أوردرين مستنيينك", "أوردرات مستنياك", "أوردر مستنيك") + " في «" + sh.Name + "»";
            return lines;
        }
        static string Old(DateTime? at)
        {
            if (!at.HasValue) return ""; int d = (int)Math.Floor((DateTime.UtcNow - at.Value).TotalDays);
            return d < 1 ? "" : "، أقدمهم من " + (d == 1 ? "امبارح" : d == 2 ? "يومين" : Ar(d) + (d <= 10 ? " أيام" : " يوم"));
        }

        // «🌙 يومك في متجرك»: the Cairo day so far
        public static async Task<string> Day(SqlConnection c, int storeId, DateTime day)
        {
            var s = Db.StoreById(c, storeId); var sh = Shops.ByStore(c, storeId);
            if (s == null || sh == null || !Shops.Open(c, s, sh) || !Alert(sh, "daily")) return null;
            string title; var lines = DayText(c, sh, out title);
            StoreEvents.Fire(c, storeId, "store", title, string.Join("\n", lines), "/m/shop-home", "shop-day-" + day.ToString("yyyyMMdd"));
            if (Alert(sh, "dailyWa") && !string.IsNullOrEmpty(s.OwnerPhone))
                await WaNotify.ToOwner(c, s, "*" + title + "*\n" + string.Join("\n", lines) + "\n\nالتفاصيل في «متجري» › المتجر.", "sb-shop-day-" + storeId + "-" + day.ToString("yyyyMMdd"));
            return title + "\n" + string.Join("\n", lines);
        }
        public static List<string> DayText(SqlConnection c, Shop sh, out string title)
        {
            var span = new Dictionary<string, object>(); More(c, sh, span, 1);
            int visitors, visits, orders; decimal sales;
            using (var cmd = Db.Cmd(c, @"DECLARE @today DATE = CAST(DATEADD(HOUR,2,SYSUTCDATETIME()) AS DATE); DECLARE @f DATETIME2 = DATEADD(HOUR,-2,CAST(@today AS DATETIME2));
                SELECT ISNULL(SUM(Visitors),0), ISNULL(SUM(Visits),0) FROM dbo.ShopDaily WHERE StoreId=@s AND Day=@today;
                SELECT COUNT(*), ISNULL(SUM(CASE WHEN Status NOT IN ('cancelled','returned') THEN Total ELSE 0 END),0) FROM dbo.ShopOrders WHERE StoreId=@s AND CreatedAt>=@f AND Channel<>'gift' AND Test=0", "@s", sh.StoreId))
            using (var r = cmd.ExecuteReader()) { r.Read(); visitors = (int)r[0]; visits = (int)r[1]; r.NextResult(); r.Read(); orders = (int)r[0]; sales = (decimal)r[1]; }
            var y = Yesterday(c, sh.StoreId); int yv = (int)y["visitors"];
            var lines = new List<string>();
            title = visitors == 0 ? "🌙 محدش زار «" + sh.Name + "» النهارده" : "🌙 يومك في «" + sh.Name + "»: " + Pl(visitors, "زائر واحد", "زائرين", "زوار", "زائر");
            if (visitors > 0) lines.Add("👣 " + Pl(visits, "زيارة واحدة", "زيارتين", "زيارات", "زيارة") + " · امبارح " + (yv == 0 ? "محدش زار" : Pl(yv, "زائر واحد", "زائرين", "زوار", "زائر")) + (yv > 0 && visitors > yv ? " ⬆️" : visitors < yv ? " ⬇️" : ""));
            lines.Add(orders == 0 ? "🛒 مفيش أوردرات النهارده" : "🛒 " + Pl(orders, "أوردر واحد", "أوردرين", "أوردرات", "أوردر") + " · " + StoreEvents.Money(sales));
            var seen = (List<Dictionary<string, object>>)span["seen"];
            if (seen.Count > 0) lines.Add("👀 الأكتر مشاهدة: " + StoreEvents.Cut((string)seen[0]["name"], 50) + " (" + Pl((int)seen[0]["views"], "مرة", "مرتين", "مرات", "مرة") + ")");
            var from = ((List<object[]>)span["from"]).Where(x => (string)x[0] != Direct && (string)x[0] != Others).ToList();
            if (from.Count > 0) lines.Add("📣 أكتر زوار جم من " + (string)from[0][0] + " (" + Ar((int)from[0][1]) + ")");
            var w = Waiting(c, sh.StoreId);
            if (w.Fresh > 0) lines.Add("🧾 " + Pl(w.Fresh, "أوردر مستني تأكيدك", "أوردرين مستنيين تأكيدك", "أوردرات مستنية تأكيدك", "أوردر مستني تأكيدك"));
            if (w.ToShip > 0) lines.Add("🚚 " + Pl(w.ToShip, "أوردر متأكد مستني يتشحن", "أوردرين مستنيين يتشحنوا", "أوردرات مستنية تتشحن", "أوردر مستني يتشحن"));
            if (w.Returns > 0) lines.Add("↩️ " + Pl(w.Returns, "طلب استرجاع مستني ردك", "طلبين استرجاع مستنيين ردك", "طلبات استرجاع مستنية ردك", "طلب استرجاع مستني ردك"));
            if (visitors == 0) lines.Add("ابعت لينك متجرك في صفحتك والجروبات عشان الناس تعرفه.");
            return lines;
        }

        // Arabic counting: 1 = one, 2 = two, 3..10 = few, 11+ = many (the number goes before few and many)
        public static string Pl(int n, string one, string two, string few, string many)
        {
            if (n == 1) return one; if (n == 2) return two;
            int k = n % 100; return Ar(n) + " " + (k >= 3 && k <= 10 ? few : many);
        }
    }
}
