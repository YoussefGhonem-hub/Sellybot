// «العيادة» (the appointments template, meta "clinic": true): a clinic's bookings, not a store's orders.
// A doctor is one of the shop's products (photo, name, specialty = section, visit types = options with prices); when each one
// sees patients is kept here. A booking is a row in dbo.ShopBookings and its time is locked, so two patients can't take it.
// Three ways to book: a time («بالميعاد»), a turn number («بالدور»), or a request without a time when the doctor has no
// schedule, the day is full or off: the clinic is told on WhatsApp and arranges it.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static partial class ShopBooking
    {
        public const string Schema = @"
IF OBJECT_ID('dbo.ShopBookSet') IS NULL
  CREATE TABLE dbo.ShopBookSet(StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Json NVARCHAR(MAX) NOT NULL);
IF OBJECT_ID('dbo.ShopBookSched') IS NULL
  CREATE TABLE dbo.ShopBookSched(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, ProductId INT NOT NULL, Json NVARCHAR(MAX) NOT NULL, PRIMARY KEY(StoreId, ProductId));
IF OBJECT_ID('dbo.ShopBookings') IS NULL
BEGIN
  CREATE TABLE dbo.ShopBookings(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    No INT NOT NULL, Code NVARCHAR(10) NOT NULL,
    ProductId INT NULL, Doctor NVARCHAR(150) NOT NULL, Spec NVARCHAR(80) NULL, Visit NVARCHAR(80) NULL, Price DECIMAL(10,2) NULL,
    Day DATE NULL, Time NVARCHAR(5) NULL, Turn INT NULL, Period NVARCHAR(4) NULL,
    Name NVARCHAR(80) NOT NULL, Phone NVARCHAR(20) NOT NULL, Note NVARCHAR(400) NULL, StaffNote NVARCHAR(400) NULL,
    Status NVARCHAR(10) NOT NULL, CancelBy NVARCHAR(8) NULL, Source NVARCHAR(8) NOT NULL, Test BIT NOT NULL DEFAULT 0,
    Alert NVARCHAR(200) NULL, Log NVARCHAR(MAX) NULL, Reminded DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_ShopBookings_No ON dbo.ShopBookings(StoreId, No);
  CREATE INDEX IX_ShopBookings_Day ON dbo.ShopBookings(StoreId, Day, ProductId);
  CREATE INDEX IX_ShopBookings_Phone ON dbo.ShopBookings(StoreId, Phone);
END";

        public const int MaxActivePerPhone = 5;
        static readonly string[] Active = { "new", "ok", "done" };   // what holds a time
        const string ActiveSql = "('new','ok','done')";

        // ---------- which shops ----------
        public static bool IsClinicLook(Dictionary<string, object> look)
        {
            var t = ShopJson.Str(ShopJson.At(look, "template"), 20);
            return t.Length > 0 && ShopTemplates.Cards().Any(x => x.Id == t && x.Clinic);
        }
        // the owner's side (and the public page of a shop that isn't live yet): the draft's template
        public static bool IsClinic(Shop sh) { return sh != null && IsClinicLook(sh.Look(true)); }

        // what the customers see (the live look, or the draft of one that isn't live yet), by the store's number; kept a minute
        static readonly Dictionary<int, KeyValuePair<DateTime, bool>> kinds = new Dictionary<int, KeyValuePair<DateTime, bool>>();
        public static bool IsClinicStore(int storeId)
        {
            KeyValuePair<DateTime, bool> k; var now = DateTime.UtcNow;
            lock (kinds) if (kinds.TryGetValue(storeId, out k) && k.Key > now) return k.Value;
            bool yes = false;
            try { if (Shops.Ready) using (var c = Db.Open()) { var sh = Shops.ByStore(c, storeId); yes = sh != null && IsClinicLook(sh.Look(sh.LiveJson == null)); } }
            catch (Exception ex) { Log.Error(ex); }
            lock (kinds) { if (kinds.Count > 5000) kinds.Clear(); kinds[storeId] = new KeyValuePair<DateTime, bool>(now.AddSeconds(60), yes); }
            return yes;
        }
        // a sentence written for a shop, said by a clinic
        public static string Words(string s)
        {
            return s.Replace("صاحب المتجر", "مسؤول العيادة").Replace("فريق المتجر", "فريق العيادة").Replace("المتجر", "العيادة").Replace("الزبون", "المريض").Replace("زبون", "مريض").Replace("موقعك", "صفحة العيادة");
        }

        // ---------- Cairo ----------
        public static DateTime Now { get { return Carriers.Cairo(DateTime.UtcNow); } }
        static readonly string[] DayNames = { "الحد", "الاتنين", "التلات", "الأربع", "الخميس", "الجمعة", "السبت" };
        static readonly string[] MonthNames = { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };
        public static string DayText(DateTime d) { return DayNames[(int)d.DayOfWeek] + " " + d.Day + " " + MonthNames[d.Month - 1]; }
        public static string TimeText(int m)
        {
            int h = (m / 60) % 24, mm = m % 60, h12 = h % 12 == 0 ? 12 : h % 12;
            return h12 + (mm == 0 ? "" : ":" + mm.ToString("00")) + (h < 12 ? " ص" : " م");
        }
        static string Hm(int m) { return (m / 60).ToString("00") + ":" + (m % 60).ToString("00"); }
        public static int Minutes(string hm)
        {
            var x = Regex.Match(ShopJson.Str(hm, 8), @"^(\d{1,2}):(\d{2})$");
            if (!x.Success) return -1;
            int h = int.Parse(x.Groups[1].Value), m = int.Parse(x.Groups[2].Value);
            return h > 24 || m > 59 || (h == 24 && m > 0) ? -1 : h * 60 + m;
        }
        public static DateTime? Date(string s)
        {
            DateTime d;
            return DateTime.TryParseExact(ShopJson.Str(s, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d.Date : (DateTime?)null;
        }
        static string Ymd(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        // ---------- the clinic's settings ----------
        public class Settings
        {
            public bool Auto = true;      // a chosen time is confirmed at once (else it waits for the clinic)
            public bool Request = true;   // a request without a time, when there's no time to pick
            public int Ahead = 14, Lead = 60, Cancel = 3, Remind = 3;   // days, minutes, hours, hours (0 = no reminder)
            public string Phone = "";     // who is told about bookings ("" = the account's number)
            public int Daily = 9;         // «تقرير الصبح»: the hour (Cairo) the day's bookings go out on WhatsApp; -1 = off
            public List<string> Off = new List<string>();   // days the whole clinic is closed, yyyy-MM-dd
            public string Away;   // «إجازة» in the information page is on: closed through this day (not saved here)
            public bool Closed(DateTime d) { var k = Ymd(d); return Off.Contains(k) || (Away != null && string.CompareOrdinal(k, Away) <= 0); }
            public Dictionary<string, object> Json()
            {
                return new Dictionary<string, object> { { "auto", Auto }, { "request", Request }, { "ahead", Ahead }, { "lead", Lead }, { "cancel", Cancel }, { "remind", Remind }, { "daily", Daily }, { "phone", ShopOrders.Local(Phone) }, { "off", Off.ToArray() } };
            }
        }
        static List<string> Dates(object v)
        {
            var today = Now.Date.AddDays(-1);
            return ShopJson.List(v).Select(x => Date(ShopJson.Str(x, 10))).Where(x => x.HasValue && x.Value >= today).Select(x => Ymd(x.Value)).Distinct().OrderBy(x => x, StringComparer.Ordinal).Take(200).ToList();
        }
        static Settings ReadSettings(Dictionary<string, object> j)
        {
            var s = new Settings();
            s.Auto = ShopJson.Bool(ShopJson.At(j, "auto"), true); s.Request = ShopJson.Bool(ShopJson.At(j, "request"), true);
            s.Ahead = Math.Max(1, Math.Min(90, ShopJson.Int(ShopJson.At(j, "ahead"), 14)));
            s.Lead = Math.Max(0, Math.Min(2880, ShopJson.Int(ShopJson.At(j, "lead"), 60)));
            s.Cancel = Math.Max(0, Math.Min(72, ShopJson.Int(ShopJson.At(j, "cancel"), 3)));
            s.Remind = Math.Max(0, Math.Min(48, ShopJson.Int(ShopJson.At(j, "remind"), 3)));
            s.Phone = ShopOrders.Mobile(ShopJson.Str(ShopJson.At(j, "phone"), 24)) ?? "";
            var dl = ShopJson.Int(ShopJson.At(j, "daily"), 9); s.Daily = dl < 0 ? -1 : Math.Max(6, Math.Min(12, dl));
            s.Off = Dates(ShopJson.At(j, "off"));
            return s;
        }
        public static Settings Get(SqlConnection c, int storeId, SqlTransaction tx = null)
        {
            using (var cmd = Db.Cmd(c, "SELECT Json FROM dbo.ShopBookSet WHERE StoreId=@s", "@s", storeId))
            {
                cmd.Transaction = tx;
                return ReadSettings(ShopJson.Obj(cmd.ExecuteScalar() as string));
            }
        }
        // the settings as a patient meets them: the clinic's vacation closes its days too
        static Settings For(SqlConnection c, Shop sh, SqlTransaction tx = null)
        {
            var set = Get(c, sh.StoreId, tx);
            var va = ShopJson.Sub(sh.Settings, "vacation");
            if (ShopJson.Bool(ShopJson.At(va, "on"))) { var until = Date(ShopJson.Str(ShopJson.At(va, "until"), 10)); set.Away = until.HasValue ? Ymd(until.Value) : "9999-12-31"; }
            return set;
        }
        static void SaveSettings(SqlConnection c, int storeId, Settings s)
        {
            var j = s.Json(); j["phone"] = s.Phone;
            Upsert(c, "UPDATE dbo.ShopBookSet SET Json=JSON_MODIFY(@j, '$.dailyAt', JSON_VALUE(Json, '$.dailyAt')) WHERE StoreId=@s; IF @@ROWCOUNT=0 INSERT INTO dbo.ShopBookSet(StoreId, Json) VALUES(@s, @j)", "@s", storeId, "@j", ShopJson.Write(j));
        }
        static void Upsert(SqlConnection c, string sql, params object[] p) { using (var cmd = Db.Cmd(c, sql, p)) cmd.ExecuteNonQuery(); }

        // ---------- a doctor's schedule ----------
        public class Sched
        {
            public string Mode = "ask";   // time / turn / ask (no times: requests only)
            public Dictionary<int, List<int[]>> Days = new Dictionary<int, List<int[]>>();   // 0 = Sunday .. 6 = Saturday: periods in minutes
            public int Slot = 20, Cap = 1, Max;   // a time's length, patients per time, patients per day (0 = no cap; a turn day: 30)
            public List<string> Off = new List<string>();
            public string Phone = "";   // the doctor's own number: told too
            public List<int[]> On(DateTime d) { List<int[]> l; return Days.TryGetValue((int)d.DayOfWeek, out l) ? l : new List<int[]>(); }
            public Dictionary<string, object> Json()
            {
                var days = new Dictionary<string, object>();
                foreach (var kv in Days) days[kv.Key.ToString(CultureInfo.InvariantCulture)] = kv.Value.Select(p => new[] { Hm(p[0]), Hm(p[1]) }).ToArray();
                return new Dictionary<string, object> { { "mode", Mode }, { "days", days }, { "slot", Slot }, { "cap", Cap }, { "max", Max }, { "off", Off.ToArray() }, { "phone", ShopOrders.Local(Phone) } };
            }
            // «السبت والاتنين: 1 م - 4 م»: the hours as the page and the assistant say them
            public string Text()
            {
                if (Days.Count == 0) return "";
                var order = new[] { 6, 0, 1, 2, 3, 4, 5 };
                var groups = order.Where(Days.ContainsKey).GroupBy(d => string.Join(" و", Days[d].Select(p => TimeText(p[0]) + " - " + TimeText(p[1]))));
                return string.Join("، ", groups.Select(g => string.Join(" و", g.Select(d => DayNames[d])) + ": " + g.Key));
            }
        }
        static Sched ReadSched(Dictionary<string, object> j)
        {
            var s = new Sched();
            var mode = ShopJson.Str(ShopJson.At(j, "mode"), 4);
            s.Mode = mode == "time" || mode == "turn" ? mode : "ask";
            foreach (var kv in ShopJson.Sub(j, "days"))
            {
                int d; if (!int.TryParse(kv.Key, out d) || d < 0 || d > 6) continue;
                var l = new List<int[]>();
                foreach (var p in ShopJson.List(kv.Value).Take(3))
                {
                    var two = ShopJson.List(p); if (two.Count < 2) continue;
                    int from = Minutes(ShopJson.Str(two[0], 5)), to = Minutes(ShopJson.Str(two[1], 5));
                    if (to == 0) to = 1440;
                    if (from >= 0 && to > from) l.Add(new[] { from, to });
                }
                l = l.OrderBy(x => x[0]).ToList();
                // periods that overlap are one period
                for (int i = l.Count - 1; i > 0; i--) if (l[i][0] < l[i - 1][1]) { l[i - 1][1] = Math.Max(l[i - 1][1], l[i][1]); l.RemoveAt(i); }
                if (l.Count > 0) s.Days[d] = l;
            }
            s.Slot = Math.Max(5, Math.Min(240, ShopJson.Int(ShopJson.At(j, "slot"), 20)));
            s.Cap = Math.Max(1, Math.Min(50, ShopJson.Int(ShopJson.At(j, "cap"), 1)));
            s.Max = Math.Max(0, Math.Min(500, ShopJson.Int(ShopJson.At(j, "max"))));
            s.Off = Dates(ShopJson.At(j, "off"));
            s.Phone = ShopOrders.Mobile(ShopJson.Str(ShopJson.At(j, "phone"), 24)) ?? "";
            if (s.Mode != "ask" && s.Days.Count == 0) s.Mode = "ask";   // no days written: nothing to pick from
            return s;
        }
        public static Dictionary<int, Sched> Scheds(SqlConnection c, int storeId, SqlTransaction tx = null)
        {
            var d = new Dictionary<int, Sched>();
            using (var cmd = Db.Cmd(c, "SELECT ProductId, Json FROM dbo.ShopBookSched WHERE StoreId=@s", "@s", storeId))
            {
                cmd.Transaction = tx;
                using (var r = cmd.ExecuteReader()) while (r.Read()) d[(int)r[0]] = ReadSched(ShopJson.Obj((string)r[1]));
            }
            return d;
        }
        static Sched SchedOf(Dictionary<int, Sched> all, int productId) { Sched s; return all.TryGetValue(productId, out s) ? s : new Sched(); }
        static void SaveSched(SqlConnection c, int storeId, int productId, Sched s)
        {
            var j = s.Json(); j["phone"] = s.Phone;
            Upsert(c, "UPDATE dbo.ShopBookSched SET Json=@j WHERE StoreId=@s AND ProductId=@p; IF @@ROWCOUNT=0 INSERT INTO dbo.ShopBookSched(StoreId, ProductId, Json) VALUES(@s, @p, @j)", "@s", storeId, "@p", productId, "@j", ShopJson.Write(j));
        }

        // a sample clinic (ShopDemo.cs): its settings and each doctor's hours, in place of what an older copy had
        public static void SeedDemo(SqlConnection c, int storeId, Dictionary<string, object> book, List<KeyValuePair<int, Dictionary<string, object>>> scheds)
        {
            Upsert(c, "DELETE FROM dbo.ShopBookings WHERE StoreId=@s; DELETE FROM dbo.ShopBookSched WHERE StoreId=@s; DELETE FROM dbo.ShopBookSet WHERE StoreId=@s", "@s", storeId);
            if (scheds.Count == 0) return;
            SaveSettings(c, storeId, ReadSettings(book));
            foreach (var kv in scheds) SaveSched(c, storeId, kv.Key, ReadSched(kv.Value));
        }

        // ---------- what's free ----------
        public class Taken { public DateTime Day; public int Time = -1; public int Turn; }
        public class DayState
        {
            public DateTime Day;
            public string State;   // open (times / a turn) · full · off (not one of the doctor's days) · closed (the clinic's holiday) · past (today's hours are over) · ask (no schedule)
            public List<int> Times = new List<int>();   // free times (time mode)
            public int Turn;        // the next number (turn mode)
            public string Hours = "";   // the day's periods, as said
        }
        static List<Taken> TakenOf(SqlConnection c, int storeId, int productId, DateTime from, long except, SqlTransaction tx = null)
        {
            var l = new List<Taken>();
            using (var cmd = Db.Cmd(c, "SELECT Day, Time, Turn FROM dbo.ShopBookings WHERE StoreId=@s AND ProductId=@p AND Day>=@d AND Id<>@x AND Status IN " + ActiveSql, "@s", storeId, "@p", productId, "@d", from, "@x", except))
            {
                cmd.Transaction = tx;
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) l.Add(new Taken { Day = (DateTime)r[0], Time = Minutes(r[1] as string ?? ""), Turn = r[2] as int? ?? 0 });
            }
            return l;
        }
        static List<int> Slots(Sched sc, DateTime day)
        {
            var l = new List<int>();
            foreach (var p in sc.On(day)) for (int t = p[0]; t + sc.Slot <= p[1]; t += sc.Slot) l.Add(t);
            return l;
        }
        public static DayState StateOf(Settings set, Sched sc, List<Taken> taken, DateTime day, DateTime now)
        {
            var d = new DayState { Day = day };
            d.Hours = string.Join(" و", sc.On(day).Select(p => TimeText(p[0]) + " - " + TimeText(p[1])));
            if (set.Closed(day)) { d.State = "closed"; return d; }
            if (sc.Mode == "ask") { d.State = "ask"; return d; }
            if (sc.Off.Contains(Ymd(day)) || sc.On(day).Count == 0) { d.State = "off"; return d; }
            var there = taken.Where(x => x.Day == day).ToList();
            var from = now.AddMinutes(set.Lead);
            if (sc.Mode == "turn")
            {
                if (day.AddMinutes(sc.On(day).Max(p => p[1])) <= from) { d.State = "past"; return d; }
                int max = sc.Max > 0 ? sc.Max : 30;
                if (there.Count >= max) { d.State = "full"; return d; }
                d.State = "open"; d.Turn = there.Count == 0 ? 1 : Math.Max(there.Count, there.Max(x => x.Turn)) + 1; return d;
            }
            var later = Slots(sc, day).Where(t => day.AddMinutes(t) >= from).ToList();
            if (later.Count == 0) { d.State = "past"; return d; }
            if (sc.Max > 0 && there.Count >= sc.Max) { d.State = "full"; return d; }
            d.Times = later.Where(t => there.Count(x => x.Time == t) < sc.Cap).ToList();
            d.State = d.Times.Count == 0 ? "full" : "open";
            return d;
        }
        public static List<DayState> Days(SqlConnection c, int storeId, Settings set, Sched sc, int productId, long except = 0)
        {
            var now = Now; var taken = TakenOf(c, storeId, productId, now.Date, except);
            return Enumerable.Range(0, set.Ahead + 1).Select(i => StateOf(set, sc, taken, now.Date.AddDays(i), now)).ToList();
        }
        // «أقرب ميعاد»: the first day with a free time or turn (null = none inside the window, or no schedule)
        public static string NextText(Settings set, Sched sc, List<Taken> taken)
        {
            if (sc.Mode == "ask") return null;
            var now = Now;
            for (int i = 0; i <= set.Ahead; i++)
            {
                var d = StateOf(set, sc, taken, now.Date.AddDays(i), now);
                if (d.State != "open") continue;
                var day = i == 0 ? "النهارده" : i == 1 ? "بكرة" : DayText(d.Day);
                return sc.Mode == "turn" ? day + " · الدور " + d.Turn : day + " " + TimeText(d.Times[0]);
            }
            return null;
        }

        // ---------- a booking ----------
        public class Booking
        {
            public long Id; public int StoreId, No; public string Code, Doctor, Spec, Visit, Name, Phone, Note, StaffNote, Status, CancelBy, Source, Alert, Time, Period;
            public int? ProductId, Turn; public decimal? Price; public DateTime? Day, Reminded; public DateTime CreatedAt; public bool Test;
        }
        static Booking Read(System.Data.IDataRecord r)
        {
            return new Booking
            {
                Id = (long)r["Id"], StoreId = (int)r["StoreId"], No = (int)r["No"], Code = (string)r["Code"], ProductId = r["ProductId"] as int?, Doctor = (string)r["Doctor"], Spec = r["Spec"] as string ?? "",
                Visit = r["Visit"] as string ?? "", Price = r["Price"] as decimal?, Day = r["Day"] as DateTime?, Time = r["Time"] as string ?? "", Turn = r["Turn"] as int?, Period = r["Period"] as string ?? "",
                Name = (string)r["Name"], Phone = (string)r["Phone"], Note = r["Note"] as string ?? "", StaffNote = r["StaffNote"] as string ?? "", Status = (string)r["Status"], CancelBy = r["CancelBy"] as string ?? "",
                Source = (string)r["Source"], Test = (bool)r["Test"], Alert = r["Alert"] as string ?? "", Reminded = r["Reminded"] as DateTime?, CreatedAt = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc),
            };
        }
        static List<Booking> List(SqlConnection c, string where, SqlTransaction tx, params object[] p)
        {
            var l = new List<Booking>();
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.ShopBookings " + where, p))
            {
                cmd.Transaction = tx;
                using (var r = cmd.ExecuteReader()) while (r.Read()) l.Add(Read(r));
            }
            return l;
        }
        public static Booking ById(SqlConnection c, int storeId, long id, SqlTransaction tx = null) { return List(c, "WHERE StoreId=@s AND Id=@i", tx, "@s", storeId, "@i", id).FirstOrDefault(); }

        // when it starts (a turn: the first period of its day); null = no day or no time yet
        public static DateTime? Starts(Booking b, Dictionary<int, Sched> scheds)
        {
            if (!b.Day.HasValue) return null;
            var t = Minutes(b.Time);
            if (t >= 0) return b.Day.Value.AddMinutes(t);
            if (!b.Turn.HasValue || !b.ProductId.HasValue) return null;
            var on = SchedOf(scheds, b.ProductId.Value).On(b.Day.Value);
            return on.Count == 0 ? (DateTime?)null : b.Day.Value.AddMinutes(on[0][0]);
        }
        public static string When(Booking b)
        {
            var sb = new StringBuilder();
            if (b.Day.HasValue) sb.Append(DayText(b.Day.Value)); else sb.Append("أي يوم");
            if (b.Time.Length > 0) sb.Append("، الساعة ").Append(TimeText(Minutes(b.Time)));
            if (b.Turn.HasValue) sb.Append("، الدور رقم ").Append(b.Turn.Value);
            if (b.Time.Length == 0 && !b.Turn.HasValue && b.Period.Length > 0) sb.Append(b.Period == "am" ? " (الصبح)" : " (بعد الضهر)");
            return sb.ToString();
        }
        public static string StatusText(Booking b)
        {
            switch (b.Status)
            {
                case "new": return b.Time.Length > 0 || b.Turn.HasValue ? "مستني تأكيد العيادة" : "طلب حجز: العيادة هتتواصل معاك";
                case "ok": return "متأكد";
                case "done": return "تم الكشف";
                case "noshow": return "ماحضرش";
                default: return b.CancelBy == "patient" ? "اتلغى منك" : "اتلغى من العيادة";
            }
        }

        // ---------- making one ----------
        public class In
        {
            public int Product, Variant; public string Day, Time, Period, Name, Phone, Note, Kind, Source = "web", Ip;
            public bool Staff, Force, Test;
        }
        static string Clean(string s, int max) { return Regex.Replace(ShopJson.Str(s, max), @"[\u0000-\u001F]", " ").Trim(); }
        static void Lock(SqlConnection c, SqlTransaction tx, int storeId)
        {
            using (var cmd = Db.Cmd(c, "DECLARE @r INT; EXEC @r = sp_getapplock @Resource=@res, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=8000; SELECT @r", "@res", "book:" + storeId))
            {
                cmd.Transaction = tx;
                if (Convert.ToInt32(cmd.ExecuteScalar()) < 0) throw new ShopException("busy", "فيه حجوزات كتير دلوقتي. جرّب تاني بعد ثواني.");
            }
        }
        static string NewCode()
        {
            const string a = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var b = new byte[6]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(b);
            return new string(b.Select(x => a[x % a.Length]).ToArray());
        }
        static string LogLine(string who, string what) { return Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " " + who + ": " + what + "\n"; }

        public static Booking Create(SqlConnection c, StoreInfo s, Shop sh, In x)
        {
            var d = ShopCache.Get(c, sh);
            ShopProd doc; if (d == null || !d.ById.TryGetValue(x.Product, out doc) || (!x.Staff && !doc.Shown)) throw new ShopException("doctor", "الدكتور ده مش متاح للحجز دلوقتي.");
            var name = Clean(x.Name, 80); if (name.Length < 2) throw new ShopException("name", "اكتب اسمك.");
            var phone = ShopOrders.Mobile(x.Phone); if (phone == null) throw new ShopException("phone", "اكتب رقم موبايل مصري صح، زي 01012345678.");
            var v = doc.Vars.FirstOrDefault(y => y.Id == x.Variant && y.Active) ?? doc.Vars.FirstOrDefault(y => y.Active);
            string visit = v != null && v.Label.Length > 0 ? v.Label : "كشف";
            // a clinic that hides its prices keeps none on the booking either (its alerts and dashboard show no price)
            decimal? price = ShopTemplates.HidesPrices(sh.Look(sh.LiveJson == null)) ? (decimal?)null : v != null ? doc.PriceOf(v) : doc.Price;
            string spec = d.CatById.ContainsKey(doc.MainCat) ? d.CatById[doc.MainCat].Name : "";
            var now = Now; DateTime today = now.Date;
            DateTime? day = Date(x.Day);
            if (!string.IsNullOrEmpty(x.Day) && !day.HasValue) throw new ShopException("day", "اختار اليوم من التقويم.");
            string period = x.Period == "am" || x.Period == "pm" ? x.Period : null;

            using (var tx = c.BeginTransaction())
            {
                Lock(c, tx, s.Id);
                var set = For(c, sh, tx); var scheds = Scheds(c, s.Id, tx); var sc = SchedOf(scheds, doc.Id);
                var kind = x.Kind == "time" || x.Kind == "turn" || x.Kind == "ask" ? x.Kind
                    : !string.IsNullOrEmpty(x.Time) && sc.Mode == "time" ? "time" : sc.Mode == "turn" && day.HasValue ? "turn" : "ask";
                int time = -1; int? turn = null; string status;
                if (day.HasValue && day.Value < today) throw new ShopException("day", "اليوم ده فات. اختار يوم تاني.");
                if (!x.Staff && day.HasValue && set.Closed(day.Value)) throw new ShopException("closed_day", "العيادة إجازة يوم " + DayText(day.Value) + ". اختار يوم تاني.");

                if (kind == "time" || kind == "turn")
                {
                    if (!day.HasValue) throw new ShopException("day", "اختار اليوم.");
                    if (kind == "time") { time = Minutes(x.Time); if (time < 0) throw new ShopException("time", "اختار الميعاد."); }
                    if (!x.Staff)
                    {
                        if (sc.Mode != kind) throw new ShopException("changed", "مواعيد الدكتور اتغيّرت. حدّث الصفحة واختار تاني.");
                        if ((day.Value - today).Days > set.Ahead) throw new ShopException("day", "الحجز متاح لحد " + set.Ahead + " يوم قدام بس.");
                        var st = StateOf(set, sc, TakenOf(c, s.Id, doc.Id, today, 0, tx), day.Value, now);
                        if (kind == "time" && !(st.State == "open" && st.Times.Contains(time))) throw new ShopException("taken", "الميعاد ده اتحجز أو عدّى. اختار ميعاد تاني.");
                        if (kind == "turn" && st.State != "open") throw new ShopException("full", "مفيش دور متاح اليوم ده. اختار يوم تاني أو ابعت طلب حجز.");
                        if (kind == "turn") turn = st.Turn;
                    }
                    else
                    {
                        var there = TakenOf(c, s.Id, doc.Id, day.Value, 0, tx).Where(t => t.Day == day.Value).ToList();
                        if (kind == "time" && !x.Force && there.Count(t => t.Time == time) >= sc.Cap) throw new ShopException("busy_time", "فيه حجز في الميعاد ده بالفعل. تأكد إنك عايز تضيف معاه.", new { force = true });
                        if (kind == "turn") turn = there.Count == 0 ? 1 : Math.Max(there.Count, there.Max(t => t.Turn)) + 1;
                    }
                    status = x.Staff || set.Auto ? "ok" : "new";
                }
                else
                {
                    if (!x.Staff && !set.Request && sc.Mode != "ask") throw new ShopException("no_request", "مفيش مواعيد متاحة اليوم ده. كلّم العيادة.");
                    if (day.HasValue && (day.Value - today).Days > 60) throw new ShopException("day", "اختار يوم خلال شهرين.");
                    status = x.Staff ? "ok" : "new";
                }

                if (!x.Staff)
                {
                    var mine = List(c, "WHERE StoreId=@s AND Phone=@ph AND Status IN ('new','ok') AND (Day IS NULL OR Day>=@t)", tx, "@s", s.Id, "@ph", phone, "@t", today);
                    if (mine.Any(b => b.ProductId == doc.Id && (!IsSvc(doc) || b.Visit == visit) && (!day.HasValue || !b.Day.HasValue || b.Day.Value == day.Value) && string.Equals(b.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)))
                        throw new ShopException("duplicate", (IsSvc(doc) ? "فيه حجز بالاسم والرقم ده لنفس الخدمة بالفعل." : "فيه حجز بالاسم والرقم ده عند الدكتور بالفعل.") + " لو عايز تغيّره افتح «حجزي» بكود الحجز.");
                    if (mine.Count >= MaxActivePerPhone) throw new ShopException("too_many", "فيه " + MaxActivePerPhone + " حجوزات مفتوحة على الرقم ده. كلّم العيادة.");
                }

                int no;
                using (var cmd = Db.Cmd(c, "SELECT ISNULL(MAX(No), 100) + 1 FROM dbo.ShopBookings WHERE StoreId=@s", "@s", s.Id)) { cmd.Transaction = tx; no = Convert.ToInt32(cmd.ExecuteScalar()); }
                var code = NewCode(); long id;
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.ShopBookings(StoreId, No, Code, ProductId, Doctor, Spec, Visit, Price, Day, Time, Turn, Period, Name, Phone, Note, Status, Source, Test, Log)
                    OUTPUT INSERTED.Id VALUES(@s, @no, @code, @p, @doc, @spec, @visit, @price, @day, @time, @turn, @period, @name, @phone, @note, @status, @src, @test, @log)",
                    "@s", s.Id, "@no", no, "@code", code, "@p", doc.Id, "@doc", doc.Name, "@spec", spec, "@visit", visit, "@price", price.HasValue ? (object)price.Value : null,
                    "@day", day.HasValue ? (object)day.Value : null, "@time", time >= 0 ? Hm(time) : null, "@turn", turn.HasValue ? (object)turn.Value : null, "@period", time < 0 && !turn.HasValue ? period : null,
                    "@name", name, "@phone", phone, "@note", Clean(x.Note, 400), "@status", status, "@src", x.Source, "@test", x.Test, "@log", LogLine(x.Staff ? "الاستقبال" : "المريض", "حجز")))
                { cmd.Transaction = tx; id = (long)cmd.ExecuteScalar(); }
                tx.Commit();
                return ById(c, s.Id, id);
            }
        }

        // ---------- changing one ----------
        static void Set(SqlConnection c, SqlTransaction tx, long id, string sql, params object[] p)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopBookings SET " + sql + ", UpdatedAt=SYSUTCDATETIME() WHERE Id=@i", p.Concat(new object[] { "@i", id }).ToArray()))
            { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
        }
        // can the patient still cancel or move it? null = yes, else why not
        public static string CantChange(Booking b, Settings set, Dictionary<int, Sched> scheds)
        {
            if (b.Status != "new" && b.Status != "ok") return "الحجز ده " + StatusText(b) + ".";
            var at = Starts(b, scheds);
            if (b.Day.HasValue && b.Day.Value < Now.Date) return "ميعاد الحجز فات.";
            if (at.HasValue && at.Value <= Now.AddHours(set.Cancel)) return set.Cancel == 0 ? "ميعاد الحجز بدأ. كلّم العيادة." : "التغيير من هنا لحد " + set.Cancel + " ساعة قبل الميعاد. كلّم العيادة.";
            return null;
        }
        public static Booking PatientCancel(SqlConnection c, StoreInfo s, long id)
        {
            using (var tx = c.BeginTransaction())
            {
                Lock(c, tx, s.Id);
                var b = ById(c, s.Id, id, tx); if (b == null) throw new ShopException("not_found", "الحجز مش موجود.");
                var why = CantChange(b, Get(c, s.Id, tx), Scheds(c, s.Id, tx)); if (why != null) throw new ShopException("late", why);
                Set(c, tx, id, "Status='cancelled', CancelBy='patient', Log=ISNULL(Log,'')+@l", "@l", LogLine("المريض", "لغى الحجز"));
                tx.Commit();
            }
            return ById(c, s.Id, id);
        }
        // the patient picks another time / turn / day; the old one is freed in the same step
        public static Booking PatientMove(SqlConnection c, StoreInfo s, Shop sh, long id, string dayS, string timeS, out string was)
        {
            var d = ShopCache.Get(c, sh); var day = Date(dayS); was = "";
            if (!day.HasValue) throw new ShopException("day", "اختار اليوم.");
            using (var tx = c.BeginTransaction())
            {
                Lock(c, tx, s.Id);
                var set = For(c, sh, tx); var scheds = Scheds(c, s.Id, tx);
                var b = ById(c, s.Id, id, tx); if (b == null) throw new ShopException("not_found", "الحجز مش موجود.");
                var why = CantChange(b, set, scheds); if (why != null) throw new ShopException("late", why);
                ShopProd doc = null; if (b.ProductId.HasValue) d.ById.TryGetValue(b.ProductId.Value, out doc);
                if (doc == null || !doc.Shown) throw new ShopException("doctor", "الدكتور ده مش متاح للحجز دلوقتي. كلّم العيادة.");
                var sc = SchedOf(scheds, doc.Id); var now = Now; was = When(b);
                if (day.Value < now.Date) throw new ShopException("day", "اليوم ده فات. اختار يوم تاني.");
                if (set.Closed(day.Value)) throw new ShopException("closed_day", "العيادة إجازة اليوم ده. اختار يوم تاني.");
                var st = StateOf(set, sc, TakenOf(c, s.Id, doc.Id, now.Date, b.Id, tx), day.Value, now);
                int time = Minutes(timeS ?? ""); int? turn = null; string status;
                if (sc.Mode == "time" && time >= 0)
                {
                    if ((day.Value - now.Date).Days > set.Ahead || !(st.State == "open" && st.Times.Contains(time))) throw new ShopException("taken", "الميعاد ده اتحجز أو عدّى. اختار ميعاد تاني.");
                    status = set.Auto ? "ok" : "new";
                }
                else if (sc.Mode == "turn" && st.State == "open" && (day.Value - now.Date).Days <= set.Ahead)
                {
                    if (b.Day.HasValue && b.Day.Value == day.Value && b.Turn.HasValue) throw new ShopException("same", "حجزك في اليوم ده بالفعل.");
                    turn = st.Turn; time = -1; status = set.Auto ? "ok" : "new";
                }
                else
                {
                    if (!set.Request && sc.Mode != "ask") throw new ShopException("no_request", "مفيش مواعيد متاحة اليوم ده. اختار يوم تاني.");
                    time = -1; status = "new";
                }
                Set(c, tx, id, "Day=@d, Time=@t, Turn=@u, Period=NULL, Status=@st, Reminded=NULL, Log=ISNULL(Log,'')+@l",
                    "@d", day.Value, "@t", time >= 0 ? Hm(time) : null, "@u", turn.HasValue ? (object)turn.Value : null, "@st", status, "@l", LogLine("المريض", "غيّر الميعاد"));
                tx.Commit();
            }
            return ById(c, s.Id, id);
        }

        // ---------- the clinic's moves ----------
        public static Booking StaffStatus(SqlConnection c, StoreInfo s, long id, string what, string dayS, string timeS, string reason, bool force, out string tell)
        {
            tell = null;
            using (var tx = c.BeginTransaction())
            {
                Lock(c, tx, s.Id);
                var b = ById(c, s.Id, id, tx); if (b == null) throw new ShopException("not_found", "الحجز مش موجود.");
                var scheds = Scheds(c, s.Id, tx); var sc = b.ProductId.HasValue ? SchedOf(scheds, b.ProductId.Value) : new Sched();
                var day = Date(dayS) ?? b.Day; int time = Minutes(timeS ?? "");
                if (what == "move" && b.Status == "new" && b.Time.Length == 0 && !b.Turn.HasValue) what = "confirm";   // a request: its first time
                if (what == "confirm" || what == "move")
                {
                    if (what == "confirm" && b.Status != "new") throw new ShopException("state", "الحجز ده " + StatusText(b) + " خلاص.");
                    if (what == "move" && b.Status != "new" && b.Status != "ok") throw new ShopException("state", "الحجز ده " + StatusText(b) + ".");
                    if (!day.HasValue) throw new ShopException("day", "حدد اليوم.");
                    if (day.Value < Now.Date) throw new ShopException("day", "اليوم ده فات.");
                    if (time < 0 && string.IsNullOrEmpty(timeS) && what == "confirm") time = Minutes(b.Time);
                    int? turn = null;
                    var there = b.ProductId.HasValue ? TakenOf(c, s.Id, b.ProductId.Value, day.Value, b.Id, tx).Where(t => t.Day == day.Value).ToList() : new List<Taken>();
                    if (time >= 0)
                    {
                        if (!force && there.Count(t => t.Time == time) >= sc.Cap) throw new ShopException("busy_time", "فيه حجز في الميعاد ده بالفعل. تأكد إنك عايز تضيف معاه.", new { force = true });
                    }
                    else if (sc.Mode == "turn")
                        turn = b.Turn.HasValue && b.Day == day ? b.Turn : there.Count == 0 ? 1 : Math.Max(there.Count, there.Max(t => t.Turn)) + 1;
                    Set(c, tx, id, "Day=@d, Time=@t, Turn=@u, Status='ok', Reminded=NULL, Log=ISNULL(Log,'')+@l",
                        "@d", day.Value, "@t", time >= 0 ? Hm(time) : null, "@u", turn.HasValue ? (object)turn.Value : null, "@l", LogLine("العيادة", what == "move" ? "غيّرت الميعاد" : "أكدت الحجز"));
                    tell = what == "move" ? "move" : "ok";
                }
                else if (what == "cancel")
                {
                    if (b.Status != "new" && b.Status != "ok") throw new ShopException("state", "الحجز ده " + StatusText(b) + ".");
                    Set(c, tx, id, "Status='cancelled', CancelBy='clinic', Log=ISNULL(Log,'')+@l", "@l", LogLine("العيادة", "لغت الحجز" + (reason.Length > 0 ? ": " + reason : "")));
                    tell = "cancel";
                }
                else if (what == "done" || what == "noshow")
                {
                    if (b.Status != "ok" && b.Status != "done" && b.Status != "noshow" && b.Status != "new") throw new ShopException("state", "الحجز ده " + StatusText(b) + ".");
                    if (b.Day.HasValue && b.Day.Value > Now.Date) throw new ShopException("early", "ميعاد الحجز لسه ماجاش.");
                    Set(c, tx, id, "Status=@st, Day=ISNULL(Day, @d), Log=ISNULL(Log,'')+@l", "@st", what, "@d", Now.Date, "@l", LogLine("العيادة", what == "done" ? "تم الكشف" : "ماحضرش"));
                }
                else if (what == "reopen")
                {
                    if (b.Status == "new" || b.Status == "ok") throw new ShopException("state", "الحجز ده شغال بالفعل.");
                    if (!force && b.Status == "cancelled" && b.Day.HasValue && b.Time.Length > 0 && b.ProductId.HasValue
                        && TakenOf(c, s.Id, b.ProductId.Value, b.Day.Value, b.Id, tx).Count(t => t.Day == b.Day.Value && t.Time == Minutes(b.Time)) >= sc.Cap)
                        throw new ShopException("busy_time", "الميعاد ده اتحجز لحد تاني. ترجّعه معاه؟", new { force = true });
                    Set(c, tx, id, "Status='ok', CancelBy=NULL, Log=ISNULL(Log,'')+@l", "@l", LogLine("العيادة", "رجّعت الحجز"));
                }
                else if (what == "delete")
                {
                    if (!b.Test && b.Status != "cancelled") throw new ShopException("state", "امسح الملغي والتجربة بس.");
                    using (var cmd = Db.Cmd(c, "DELETE FROM dbo.ShopBookings WHERE Id=@i", "@i", id)) { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                }
                else throw new ShopException("action", "الطلب مش معروف.");
                tx.Commit();
            }
            return ById(c, s.Id, id);
        }
        // a day off for one doctor (or the whole clinic): no new bookings, and the ones there can be cancelled with a message each
        public static List<Booking> DayOff(SqlConnection c, StoreInfo s, int productId, DateTime day, bool cancel, bool off)
        {
            var hit = new List<Booking>();
            using (var tx = c.BeginTransaction())
            {
                Lock(c, tx, s.Id);
                var key = Ymd(day);
                if (productId == 0)
                {
                    var set = Get(c, s.Id, tx);
                    if (off) { if (!set.Off.Contains(key)) set.Off.Add(key); } else set.Off.Remove(key);
                    var j = set.Json(); j["phone"] = set.Phone;
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopBookSet SET Json=@j WHERE StoreId=@s; IF @@ROWCOUNT=0 INSERT INTO dbo.ShopBookSet(StoreId, Json) VALUES(@s, @j)", "@s", s.Id, "@j", ShopJson.Write(j))) { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                }
                else
                {
                    var sc = SchedOf(Scheds(c, s.Id, tx), productId);
                    if (off) { if (!sc.Off.Contains(key)) sc.Off.Add(key); } else sc.Off.Remove(key);
                    var j = sc.Json(); j["phone"] = sc.Phone;
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopBookSched SET Json=@j WHERE StoreId=@s AND ProductId=@p; IF @@ROWCOUNT=0 INSERT INTO dbo.ShopBookSched(StoreId, ProductId, Json) VALUES(@s, @p, @j)", "@s", s.Id, "@p", productId, "@j", ShopJson.Write(j))) { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                }
                if (off && cancel)
                {
                    hit = List(c, "WHERE StoreId=@s AND Day=@d AND Status IN ('new','ok') AND (@p=0 OR ProductId=@p) ORDER BY Time, Turn", tx, "@s", s.Id, "@d", day, "@p", productId);
                    foreach (var b in hit) Set(c, tx, b.Id, "Status='cancelled', CancelBy='clinic', Log=ISNULL(Log,'')+@l", "@l", LogLine("العيادة", "اعتذرت عن اليوم"));
                }
                tx.Commit();
            }
            return hit;
        }

        // ---------- the messages ----------
        public static string Link(Shop sh, Booking b) { return sh.Url + "/?b=" + b.No + "-" + b.Code; }
        static string SourceText(string s)
        {
            switch (s) { case "chat": return "شات الصفحة"; case "wa": return "الواتساب"; case "fb": return "المسنجر"; case "ig": return "الإنستجرام"; case "tg": return "تيليجرام"; case "staff": return "الاستقبال"; default: return "صفحة العيادة"; }
        }
        // to the clinic (and the doctor): kind new / ask / cancel / move. byClinic: the dashboard did it, not the patient
        public static string ClinicText(Booking b, string kind, string was = null, bool byClinic = false)
        {
            var ask = kind == "ask";
            var sb = new StringBuilder();
            sb.Append(b.Test ? "🧪 تجربة\n" : "").Append(kind == "cancel" ? (byClinic ? "❌ *الحجز اتلغى من العيادة*" : "❌ *المريض لغى الحجز*") : kind == "move" ? (byClinic ? "🔁 *الميعاد اتغيّر من العيادة*" : "🔁 *المريض غيّر ميعاده*") : ask ? "📩 *فيه حد عايز يحجز*" : b.Status == "new" ? "📅 *حجز جديد مستني تأكيدك*" : "📅 *حجز جديد*")
              .Append(" · رقم ").Append(b.No).Append(" (من ").Append(SourceText(b.Source)).Append(")\n");
            sb.Append("👤 ").Append(b.Name).Append("\n📱 ").Append(ShopOrders.Local(b.Phone)).Append('\n');
            sb.Append("🩺 ").Append(b.Doctor).Append(b.Spec.Length > 0 ? " (" + b.Spec + ")" : "").Append(" · ").Append(b.Visit).Append('\n');
            if (kind == "move" && was != null) sb.Append("كان: ").Append(was).Append('\n');
            sb.Append(ask ? "🗓️ اليوم اللي عايزه: " : "🗓️ ").Append(When(b)).Append('\n');
            if (b.Note.Length > 0) sb.Append("📝 ").Append(b.Note).Append('\n');
            sb.Append("\n👈 كلّمه على الواتساب: https://wa.me/").Append(b.Phone);
            if (ask || (b.Status == "new" && kind != "cancel")) sb.Append("\nوبعدين أكّد الحجز من صفحة «الحجوزات».");
            return sb.ToString();
        }
        // to the patient: kind ok / wait / move / cancel / remind
        public static string PatientText(Shop sh, Booking b, string kind, string reason = null)
        {
            var sb = new StringBuilder();
            sb.Append(b.Test ? "🧪 تجربة\n" : "");
            sb.Append(kind == "cancel" ? "❌ بنعتذر يا " + b.Name + "، حجزك في " + sh.Name + " اتلغى."
                : kind == "move" ? "🔁 يا " + b.Name + "، ميعادك في " + sh.Name + " اتغيّر."
                : kind == "remind" ? "⏰ تذكير يا " + b.Name + " بميعادك في " + sh.Name + "."
                : kind == "wait" ? "📩 وصلنا طلب حجزك يا " + b.Name + " في " + sh.Name + "، وهنتواصل معاك نأكد الميعاد."
                : "✅ اتأكد حجزك يا " + b.Name + " في " + sh.Name + ".");
            sb.Append("\n\n🩺 ").Append(b.Doctor).Append(b.Spec.Length > 0 ? " (" + b.Spec + ")" : "").Append(" · ").Append(b.Visit);
            sb.Append("\n🗓️ ").Append(When(b)).Append("\nرقم الحجز: ").Append(b.No);
            if (kind == "cancel")
            {
                if (!string.IsNullOrEmpty(reason)) sb.Append("\nالسبب: ").Append(reason);
                sb.Append("\n\nتقدر تحجز ميعاد تاني من هنا:\n").Append(sh.Url);
            }
            else sb.Append("\n\nتفاصيل حجزك (وتقدر تلغيه أو تغيّر الميعاد):\n").Append(Link(sh, b));
            return sb.ToString();
        }
        public static string WaLink(string phone, string text) { return "https://wa.me/" + phone + "?text=" + Uri.EscapeDataString(text); }

        public static List<string> ClinicPhones(StoreInfo s, Settings set, Dictionary<int, Sched> scheds, Booking b)
        {
            var l = new List<string>();
            var main = set.Phone.Length > 0 ? set.Phone : ShopOrders.Mobile(s.OwnerPhone) ?? s.OwnerPhone;
            if (!string.IsNullOrEmpty(main)) l.Add(main);
            var sc = b.ProductId.HasValue ? SchedOf(scheds, b.ProductId.Value) : null;
            if (sc != null && sc.Phone.Length > 0 && !l.Contains(sc.Phone)) l.Add(sc.Phone);
            return l;
        }
        // To a doctor or the reception. From the clinic's own WhatsApp when it can and it isn't that very number (a message to
        // yourself makes no sound), else from Sellybot's number: a booking must never go unseen.
        // Sellybot's own number stands in only while the account runs (trial or plan) or its «متجري» is open (rent, grace, free days):
        // never for a locked account (the user, 2026-12-19: «ازاي بيتبعتله رساله وهو باقه الواتس اتقفلت»), and then with a line saying
        // why the patients hear nothing and where to fix it, so the stand-in is a reason to subscribe, not a free service.
        public static async Task<string> TellClinic(SqlConnection c, StoreInfo s, string phone, string text, string idem)
        {
            var cant = WaNotify.CantSend(c, s);
            if (cant == null && phone != s.WaNumber && await WaNotify.ToCustomer(c, s, phone, text, idem) == null) return null;
            if (!Stands(c, s, null)) return "الحساب مقفول من غير اشتراك";
            var site = Db.StoreBySlug(c, SiteBot.Slug);
            return site == null ? "الرسالة ماتبعتتش" : await WaNotify.ToCustomer(c, site, phone, text + WhyLine(cant), idem + "-s");
        }
        internal static bool Stands(SqlConnection c, StoreInfo s, Shop sh)
        {
            return s != null && (!Billing.Locked(c, s) || Shops.Open(c, s, sh ?? Shops.ByStore(c, s.Id)));
        }
        internal static string WhyLine(string cant)
        {
            if (cant == WaNotify.NotLinked) return "\n\n⚠️ رقم واتساب العيادة مش مربوط، فالمرضى مش بيوصلهم تأكيد الحجز ولا التذكير بالميعاد. اربطه من هنا: https://sellybot.online/dashboard.html#wa";
            if (cant != null && cant.StartsWith("خدمة الواتساب", StringComparison.Ordinal)) return "\n\n⚠️ الواتساب مش شغال على حسابك، فالمرضى مش بيوصلهم تأكيد الحجز ولا التذكير بالميعاد. اشترك من «باقتي»: https://sellybot.online/dashboard.html#plan";
            return "";
        }
        // The dashboard's own booking, move or cancel: the doctor hears it on their own number. A doctor without one hears it on the
        // clinic's number when a team member did it (the owner knows what they did themselves).
        public static void TellDoctor(int storeId, long id, string kind, bool byMember, string was = null)
        {
            Run(async () =>
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId); var b = ById(c, storeId, id);
                    if (s == null || b == null) return;
                    var set = Get(c, storeId); var scheds = Scheds(c, storeId);
                    var sc = b.ProductId.HasValue ? SchedOf(scheds, b.ProductId.Value) : null;
                    var phones = sc != null && sc.Phone.Length > 0 ? new List<string> { sc.Phone } : byMember ? ClinicPhones(s, set, scheds, b) : new List<string>();
                    foreach (var p in phones)
                    {
                        var why = await TellClinic(c, s, p, ClinicText(b, kind, was, true), "sb-bkd-" + id + "-" + kind + "-" + p + "-" + DateTime.UtcNow.ToString("HHmmss", CultureInfo.InvariantCulture));
                        if (why != null) Set(c, null, id, "Alert=@a", "@a", Cut("رسالة الدكتور ماوصلتش: " + why, 200));
                    }
                }
            });
        }

        // after a booking is made or changed by the patient: the clinic is told, and the patient gets theirs from the clinic's WhatsApp
        public static void Announce(int storeId, long id, string kind, string was = null, bool toPatient = true)
        {
            Run(async () =>
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId); var sh = Shops.ByStore(c, storeId); var b = ById(c, storeId, id);
                    if (s == null || sh == null || b == null) return;
                    var set = Get(c, storeId); var scheds = Scheds(c, storeId);
                    var ck = kind == "cancel" || kind == "move" ? kind : b.Time.Length == 0 && !b.Turn.HasValue ? "ask" : "new";
                    var title = ck == "cancel" ? "❌ حجز اتلغى" : ck == "move" ? "🔁 ميعاد اتغيّر" : ck == "ask" ? "📩 فيه حد عايز يحجز" : "📅 حجز جديد";
                    StoreEvents.Fire(c, storeId, "order", (b.Test ? "🧪 " : "") + title, b.Name + " · " + b.Doctor + " · " + When(b), "/m/shop/bookings", "bk-" + id + "-" + ck);
                    string bad = null; var phones = ClinicPhones(s, set, scheds, b);
                    if (phones.Count == 0) bad = "مفيش رقم للعيادة في الإعدادات";
                    foreach (var p in phones)
                    {
                        var why = await TellClinic(c, s, p, ClinicText(b, ck, was), "sb-bk-" + id + "-" + ck + "-" + p + "-" + DateTime.UtcNow.ToString("HHmm", CultureInfo.InvariantCulture));
                        if (why != null) bad = why;
                    }
                    Set(c, null, id, "Alert=@a", "@a", bad == null ? null : Cut(bad, 200));
                    if (toPatient && kind != "cancel")
                        await WaNotify.ToCustomer(c, s, b.Phone, PatientText(sh, b, b.Status == "ok" ? (kind == "move" ? "move" : "ok") : "wait"), "sb-bkp-" + id + "-" + kind + "-" + DateTime.UtcNow.ToString("HHmm", CultureInfo.InvariantCulture));
                }
            });
        }
        static string Cut(string s, int n) { return s == null || s.Length <= n ? s : s.Substring(0, n); }
        static void Run(Func<Task> f)
        {
            try { HostingEnvironment.QueueBackgroundWorkItem(async (CancellationToken ct) => { try { await f(); } catch (Exception ex) { Log.Error(ex); } }); }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- reminders (Jobs.cs) ----------
        // the patient, from the clinic's own WhatsApp, some hours before; a morning appointment the evening before
        // «تقرير الصبح»: once a day, at the clinic's hour, the day's bookings and the requests that wait go to the clinic's number
        // (and to each doctor with a number of their own, only theirs). Only clinics that have had a real booking in the last 60 days.
        public static async Task Daily(SqlConnection c, CancellationToken ct)
        {
            var now = Now; if (now.Hour < 6 || now.Hour >= 16) return;
            var day = now.Date; var key = Ymd(day);
            var ids = new List<int>();
            using (var cmd = Db.Cmd(c, "SELECT DISTINCT StoreId FROM dbo.ShopBookings WHERE Test=0 AND CreatedAt > DATEADD(day, -60, SYSUTCDATETIME())"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
            foreach (var id in ids)
            {
                if (ct.IsCancellationRequested) return;
                var set = Get(c, id); if (set.Daily < 0 || now.Hour < set.Daily || now.Hour > set.Daily + 3) continue;
                var sh = Shops.ByStore(c, id); if (sh == null || !IsClinicLook(sh.Look(sh.LiveJson == null))) continue;
                var s = Db.StoreById(c, id); if (s == null || !Stands(c, s, sh)) continue;   // a locked account: no report (TellClinic)
                // the claim: one report a day, whichever server or loop gets here first
                int got; using (var cmd = Db.Cmd(c, "IF NOT EXISTS(SELECT 1 FROM dbo.ShopBookSet WHERE StoreId=@s) INSERT INTO dbo.ShopBookSet(StoreId, Json) VALUES(@s, '{}'); UPDATE dbo.ShopBookSet SET Json=JSON_MODIFY(Json, '$.dailyAt', @d) WHERE StoreId=@s AND ISNULL(JSON_VALUE(Json, '$.dailyAt'), '')<>@d", "@s", id, "@d", key)) got = cmd.ExecuteNonQuery();
                if (got < 1) continue;
                var today = List(c, "WHERE StoreId=@s AND Test=0 AND Day=@t AND Status IN ('new','ok') ORDER BY ISNULL(Time,''), ISNULL(Turn,0), Id", null, "@s", id, "@t", day);
                var asks = List(c, "WHERE StoreId=@s AND Test=0 AND Status='new' AND Time IS NULL AND Turn IS NULL AND (Day IS NULL OR Day>@t) ORDER BY CreatedAt", null, "@s", id, "@t", day);
                int late, next;
                using (var cmd = Db.Cmd(c, "SELECT SUM(CASE WHEN Day<@t AND Status='ok' THEN 1 ELSE 0 END), SUM(CASE WHEN Day=@n AND Status IN ('new','ok') THEN 1 ELSE 0 END) FROM dbo.ShopBookings WHERE StoreId=@s AND Test=0", "@s", id, "@t", day, "@n", day.AddDays(1)))
                using (var r = cmd.ExecuteReader()) { r.Read(); late = r.IsDBNull(0) ? 0 : Convert.ToInt32(r[0]); next = r.IsDBNull(1) ? 0 : Convert.ToInt32(r[1]); }
                var scheds = Scheds(c, id);
                var main = set.Phone.Length > 0 ? set.Phone : ShopOrders.Mobile(s.OwnerPhone) ?? s.OwnerPhone;
                if (!string.IsNullOrEmpty(main)) await TellClinic(c, s, main, DayReport(day, today, asks, late, next, true), "sb-bkday-" + id + "-" + key);
                foreach (var g in today.Concat(asks).Where(b => b.ProductId.HasValue).GroupBy(b => b.ProductId.Value))
                {
                    var sc = SchedOf(scheds, g.Key);
                    if (sc.Phone.Length == 0 || sc.Phone == main) continue;
                    await TellClinic(c, s, sc.Phone, DayReport(day, g.Where(b => b.Day == day).ToList(), g.Where(b => b.Day != day).ToList(), 0, 0, false), "sb-bkday-" + id + "-" + key + "-" + g.Key);
                }
            }
        }
        static string DayReport(DateTime day, List<Booking> today, List<Booking> asks, int late, int next, bool all)
        {
            var sb = new StringBuilder("📋 حجوزات النهارده، " + DayText(day) + "\n");
            Func<Booking, string> who = b => b.Name + (b.Visit.Length > 0 ? " (" + b.Visit + ")" : "") + " · " + ShopOrders.Local(b.Phone);
            Func<Booking, string> at = b => b.Time.Length > 0 ? TimeText(Minutes(b.Time)) : b.Turn.HasValue ? "الدور " + b.Turn.Value : "من غير ميعاد";
            if (today.Count == 0) sb.Append("\nمفيش حجوزات النهارده.\n");
            else
            {
                bool many = today.Select(b => b.Doctor).Distinct().Count() > 1;
                foreach (var g in today.GroupBy(b => b.Doctor))
                {
                    if (many) sb.Append("\n").Append(g.Key).Append(":\n"); else sb.Append("\n");
                    foreach (var b in g.Take(40)) sb.Append("• ").Append(at(b)).Append(" — ").Append(who(b)).Append(b.Status == "new" ? " ⏳ مستني تأكيدك" : "").Append("\n");
                    if (g.Count() > 40) sb.Append("و").Append(g.Count() - 40).Append(" كمان\n");
                }
            }
            if (asks.Count > 0)
            {
                sb.Append("\n📩 طلبات حجز مستنية تكلّمهم (").Append(asks.Count).Append("):\n");
                foreach (var b in asks.Take(15)) sb.Append("• ").Append(who(b)).Append(" — ").Append(b.Day.HasValue ? DayText(b.Day.Value) : "أي يوم").Append(all && b.Doctor.Length > 0 ? " — " + b.Doctor : "").Append("\n");
                if (asks.Count > 15) sb.Append("و").Append(asks.Count - 15).Append(" كمان\n");
            }
            if (late > 0) sb.Append("\n🕑 ").Append(late).Append(late == 1 ? " حجز فات ميعاده ومستني تقول حضر ولا لأ" : " حجوزات فات ميعادها ومستنية تقول حضروا ولا لأ").Append("\n");
            if (next > 0) sb.Append("\nبكره: ").Append(next).Append(next == 1 ? " حجز" : next == 2 ? " حجزين" : " حجوزات").Append("\n");
            sb.Append("\nكل الحجوزات: https://sellybot.online/dashboard.html#shop/book");
            return sb.ToString();
        }

        public static async Task Remind(SqlConnection c, CancellationToken ct)
        {
            var now = Now; if (now.Hour < 9 || now.Hour >= 22) return;
            var due = List(c, "WHERE Status='ok' AND Reminded IS NULL AND Test=0 AND Day>=@a AND Day<=@b ORDER BY StoreId", null, "@a", now.Date, "@b", now.Date.AddDays(3));
            foreach (var g in due.GroupBy(x => x.StoreId))
            {
                if (ct.IsCancellationRequested) return;
                var set = Get(c, g.Key); if (set.Remind == 0) continue;
                var s = Db.StoreById(c, g.Key); var sh = Shops.ByStore(c, g.Key);
                if (s == null || sh == null || WaNotify.CantSend(c, s) != null) continue;
                var scheds = Scheds(c, g.Key);
                foreach (var b in g.Take(50))
                {
                    var at = Starts(b, scheds); if (!at.HasValue || at.Value <= now) continue;
                    var when = at.Value.AddHours(-set.Remind);
                    if (at.Value.Hour < 12 || when.Hour < 9) when = at.Value.Date.AddDays(-1).AddHours(19);   // the evening before
                    if (now < when || (b.CreatedAt > DateTime.UtcNow.AddHours(-1))) continue;   // just booked: the confirmation is enough
                    Set(c, null, b.Id, "Reminded=SYSUTCDATETIME()");
                    await WaNotify.ToCustomer(c, s, b.Phone, PatientText(sh, b, "remind"), "sb-bkr-" + b.Id);
                }
            }
        }
    }
}
