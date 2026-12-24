// «ملف شحنات» from a shipping company Sellybot has no link with (the user, 2026-12-24: «لافين فاشون» works with Hashtag Express).
// The owner uploads the company's Excel / CSV in «🎓 علّم مساعدك» (site, app, or a file on Sellybot's WhatsApp): it never goes to the
// assistant's data (every customer's phone and address are in it). Its columns are found by their names (Arabic or English, any
// company's words, ShipSheet.Fields) and, for the tracking number and the phone, by what the cells hold. A file with no status, or
// with no phone or tracking column, is refused with the columns it needs.
//   dbo.ShipSheetRows: one shipment per (store, tracking number); a newer file updates it. Kept 120 days from its last file.
//   dbo.ShipSheetFiles: each file read, what it held and the columns found («آخر ملف» for the owner).
// The order tool (OrderTracking.Lookup, ShopBot.OrderOf) reads it: the customer's own WhatsApp number or the tracking number with
// the phone = the shipment's status and what the company wrote; the phone alone = tracking numbers and statuses only.
// Plan: the same as order tracking ("tracking").
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RiwaqChat
{
    public static class ShipSheet
    {
        const string Schema = @"
IF OBJECT_ID('dbo.ShipSheetRows') IS NULL
BEGIN
  CREATE TABLE dbo.ShipSheetRows(Id BIGINT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Company NVARCHAR(60) NOT NULL, Tracking NVARCHAR(60) NOT NULL, OrderNo NVARCHAR(60) NULL, Phones NVARCHAR(120) NOT NULL,
    Info NVARCHAR(MAX) NOT NULL, MadeAt DATETIME2 NULL, FileAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_ShipSheetRows ON dbo.ShipSheetRows(StoreId, Tracking);
END
IF OBJECT_ID('dbo.ShipSheetFiles') IS NULL
  CREATE TABLE dbo.ShipSheetFiles(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    FileName NVARCHAR(200) NULL, Company NVARCHAR(60) NOT NULL, Added INT NOT NULL, Updated INT NOT NULL, Cols NVARCHAR(2000) NULL,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());";
        static volatile bool ready;
        internal static void Ensure(SqlConnection c) { if (ready) return; using (var cmd = Db.Cmd(c, Schema)) cmd.ExecuteNonQuery(); ready = true; }

        public const int KeepDays = 120, MaxRows = 20000, MaxStore = 60000;

        // ---------- the columns ----------
        // key, what the assistant calls it, the names companies give it (matched after Norm). "phone" may be several columns.
        public class Field { public string Key, Label; public string[] Names; public bool Date; }
        public static readonly Field[] Fields =
        {
            F("tracking", "رقم البوليصة", false, "رقم البوليصة", "رقم البوليصه", "البوليصة", "بوليصة", "رقم الشحنة", "كود الشحنة", "رقم التتبع", "كود التتبع", "awb", "awb number", "awb no", "tracking", "tracking number", "tracking no", "tracking id", "waybill", "waybill number", "barcode", "shipment id", "shipment number", "shipment no", "consignment number"),
            F("order", "رقم الطلب", false, "رقم الطلب", "رقم الأوردر", "رقم الاوردر", "رقم الطلبية", "رقم المرجع", "المرجع", "order", "order id", "order number", "order no", "reference", "reference number", "ref", "ref no"),
            F("phone", "الموبايل", false, "موبايل", "الموبايل", "موبايل 1", "موبايل 2", "رقم الموبايل", "تليفون", "التليفون", "رقم التليفون", "هاتف", "الهاتف", "رقم الهاتف", "جوال", "الجوال", "رقم الجوال", "phone", "phone 1", "phone 2", "mobile", "mobile 1", "mobile 2", "phone number", "mobile number", "receiver phone", "consignee phone", "customer phone", "tel"),
            F("status", "حالة الشحنة", false, "حالة الشحنة", "حالة الشحنه", "الحالة", "حالة", "حالة الطلب", "status", "shipment status", "delivery status", "state"),
            F("final", "الحالة النهائية", false, "الحالة النهائية", "الحالة النهائيه", "final status"),
            F("statusAt", "آخر تغيير في الحالة", true, "اخر تغيير بالحالة", "آخر تغيير بالحالة", "اخر تغيير", "آخر تغيير", "اخر تحديث", "آخر تحديث", "تاريخ اخر حالة", "تاريخ آخر حالة", "last update", "last updated", "last status date", "status date", "updated at"),
            F("reason", "سبب فشل التسليم", false, "اسباب فشل التسليم", "أسباب فشل التسليم", "سبب فشل التسليم", "سبب الفشل", "سبب الرفض", "سبب الارتجاع", "سبب المرتجع", "reason", "failure reason", "return reason", "fail reason"),
            F("postponed", "موعد التأجيل", true, "موعد التأجيل", "موعد التاجيل", "تاريخ التأجيل", "تاريخ التاجيل", "postponed to", "postpone date", "reschedule date", "rescheduled to"),
            F("tries", "عدد محاولات التوصيل", false, "عدد مرات قيد التوصيل", "عدد المحاولات", "عدد محاولات التوصيل", "attempts", "delivery attempts", "no of attempts"),
            F("cod", "مبلغ التحصيل", false, "مبلغ التحصيل", "التحصيل", "المبلغ المطلوب", "المطلوب تحصيله", "cod", "cod amount", "collect amount", "collection amount", "cash on delivery"),
            F("service", "نوع الخدمة", false, "نوع الخدمة", "نوع الخدمه", "service", "service type"),
            F("product", "المنتج", false, "اسم المنتج", "المنتج", "المنتجات", "product", "product name", "products", "items", "item"),
            F("desc", "وصف الشحنة", false, "الوصف", "وصف الشحنة", "المحتوى", "محتوى الشحنة", "description", "content", "contents"),
            F("qty", "عدد القطع", false, "العدد", "الكمية", "عدد القطع", "qty", "quantity", "pieces", "no of pieces"),
            F("city", "المدينة", false, "المدينة", "المدينه", "المحافظة", "المحافظه", "city", "governorate"),
            F("area", "المنطقة", false, "المنطقة", "المنطقه", "الحي", "area", "zone", "district"),
            F("made", "تاريخ إنشاء الشحنة", true, "تاريخ إنشاء الشحنة", "تاريخ انشاء الشحنة", "تاريخ الإنشاء", "تاريخ الانشاء", "تاريخ الشحنة", "تاريخ الشحن", "created", "created at", "creation date", "shipment date", "date"),
            F("pickup", "تاريخ استلام الشركة للشحنة", true, "تاريخ استلام البيك أب", "تاريخ استلام البيك اب", "تاريخ البيك اب", "تاريخ الاستلام من الراسل", "pickup date", "picked up at", "pickup at"),
        };
        static Field F(string k, string l, bool date, params string[] n) { return new Field { Key = k, Label = l, Names = n.Select(Norm).Distinct().ToArray(), Date = date }; }
        // the delivery tries («محاولة الاولى» … «محاولة الرابعة», «attempt 1»): the last one with a date
        static bool TryCol(string h) { return h.StartsWith("محاوله") || h.StartsWith("attempt") || h.EndsWith("محاوله"); }
        // never a customer's phone: the courier's, the sender's, a branch's
        static readonly string[] NotCustomer = { "مندوب", "الراسل", "راسل", "المرسل", "sender", "shipper", "courier", "driver", "فرع", "branch", "موظف", "agent" };

        // Arabic / English header words, one way: no diacritics or tatweel, أ/إ/آ = ا, ة = ه, ى = ي, lower case, single spaces
        public static string Norm(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch0 in (s ?? "").Trim().ToLowerInvariant())
            {
                char ch = ch0;
                if (ch >= '\u064B' && ch <= '\u0652' || ch == '\u0640') continue;
                if (ch == 'أ' || ch == 'إ' || ch == 'آ') ch = 'ا'; else if (ch == 'ة') ch = 'ه'; else if (ch == 'ى') ch = 'ي';
                sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
            }
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        public class Map
        {
            public int Head = -1; public Dictionary<string, int> Col = new Dictionary<string, int>(); public List<int> Phones = new List<int>(), Tries = new List<int>();
            public bool ByName(string k) { return Named.Contains(k); }
            public HashSet<string> Named = new HashSet<string>();
            public bool Has(string k) { return k == "phone" ? Phones.Count > 0 : Col.ContainsKey(k); }
        }

        // the header line (in the first 8) and what each column is; null = not a shipments sheet at all
        public static Map Find(List<string[]> rows)
        {
            Map best = null; int bestScore = 0;
            for (int i = 0; i < Math.Min(8, rows.Count); i++)
            {
                var m = new Map { Head = i }; var h = rows[i].Select(Norm).ToArray(); var used = new HashSet<int>();
                // 1) the exact names, 2) a header that starts with a name (4 letters or more): «حالة الشحنة الحالية»
                for (int pass = 0; pass < 2; pass++)
                    foreach (var f in Fields)
                        for (int j = 0; j < h.Length; j++)
                        {
                            if (used.Contains(j) || h[j].Length == 0) continue;
                            if (f.Key != "phone" && m.Col.ContainsKey(f.Key)) break;
                            bool hit = pass == 0 ? f.Names.Contains(h[j]) : f.Names.Any(n => n.Length >= 4 && h[j].StartsWith(n + " "));
                            if (!hit) continue;
                            if (f.Key == "phone") { if (NotCustomer.Any(x => h[j].Contains(x))) continue; m.Phones.Add(j); }
                            else m.Col[f.Key] = j;
                            used.Add(j); m.Named.Add(f.Key);
                        }
                for (int j = 0; j < h.Length; j++) if (!used.Contains(j) && TryCol(h[j])) { m.Tries.Add(j); used.Add(j); }
                // by what the cells hold, when no name said it: the phone (mobile numbers) and the tracking number (letters + digits, each once)
                var data = rows.Skip(i + 1).Take(300).ToList();
                if (data.Count > 0)
                {
                    if (m.Phones.Count == 0)
                        for (int j = 0; j < h.Length; j++)
                            if (!used.Contains(j) && Share(data, j, v => Phone(v) != null) >= 0.6 && !NotCustomer.Any(x => h[j].Contains(x))) { m.Phones.Add(j); used.Add(j); }
                    if (!m.Col.ContainsKey("tracking"))
                        for (int j = 0; j < h.Length; j++)
                        {
                            if (used.Contains(j)) continue;
                            var vals = data.Select(r => j < r.Length ? (r[j] ?? "").Trim() : "").Where(v => v.Length > 0).ToList();
                            if (vals.Count >= 2 && vals.Count(v => Regex.IsMatch(v, @"^[A-Za-z]{1,5}-?\d{5,}[-A-Za-z0-9]*$")) >= vals.Count * 0.8 && vals.Distinct().Count() >= vals.Count * 0.9) { m.Col["tracking"] = j; used.Add(j); break; }
                        }
                }
                int score = m.Col.Count + m.Phones.Count + (m.ByName("status") ? 5 : 0) + (m.ByName("tracking") ? 5 : 0);
                if (score > bestScore) { best = m; bestScore = score; }
            }
            if (best == null) return null;
            // a shipments sheet: a status column by its name, and a tracking number or an order number by its name (or a tracking
            // number and a phone by their cells). Anything else is not one (a price list, a products sheet).
            bool named = best.ByName("status") && (best.ByName("tracking") || best.ByName("order"));
            bool looks = (best.ByName("tracking") || best.ByName("status")) && best.Has("tracking") && best.Has("phone");
            return named || looks ? best : null;
        }
        static double Share(List<string[]> data, int j, Func<string, bool> ok)
        {
            var vals = data.Select(r => j < r.Length ? (r[j] ?? "").Trim() : "").Where(v => v.Length > 0 && v != "0").ToList();
            return vals.Count < 2 ? 0 : (double)vals.Count(ok) / vals.Count;
        }

        // what a shipments sheet must have, said to the owner (null = all there)
        public static string Missing(Map m)
        {
            var need = new List<string>();
            if (!m.Has("tracking") && !m.Has("order")) need.Add("«رقم البوليصة» (أو «رقم الطلب»)");
            if (!m.Has("phone")) need.Add("«موبايل» الزبون");
            if (!m.Has("status")) need.Add("«حالة الشحنة»");
            return need.Count == 0 ? null : "ملف الشحنات ده ناقصه عمود " + string.Join(" و", need) + ". " + Needs;
        }
        public const string Needs = "الملف لازم يبقى فيه الأعمدة دي في أول سطر: «رقم البوليصة» و«موبايل» و«حالة الشحنة»، ولو موجودين كمان: «رقم الطلب» و«آخر تغيير بالحالة» و«أسباب فشل التسليم» و«موعد التأجيل» و«مبلغ التحصيل». نزّله من موقع شركة الشحن زي ما هو (Excel)، أو سمّي الأعمدة بالأسامي دي.";

        // a mobile number, as its last 9 digits (ShopifyAdmin.ContactMatches' rule), or null. Excel drops the 0 of «01…»: 10 digits from 1.
        public static string Phone(string v)
        {
            var d = Regex.Replace(ShopifyAdmin.ToLatinDigits(v ?? ""), @"\D", "");
            if (d.Length == 10 && d[0] == '1') d = "0" + d;
            if (!Regex.IsMatch(d, @"^(?:(?:00)?20|0)?1[0125]\d{8}$") && !Regex.IsMatch(d, @"^(?:(?:00)?9(?:66|71|65|73|74|68)|0)?5\d{7,8}$")) return null;
            return d.Substring(d.Length - 9);
        }
        static string Tail(string given) { var d = Regex.Replace(ShopifyAdmin.ToLatinDigits(given ?? ""), @"\D", ""); return d.Length < 8 ? null : d.Substring(d.Length - Math.Min(9, d.Length)); }
        public static string Ref(string v) { return Regex.Replace(ShopifyAdmin.ToLatinDigits(v ?? ""), @"[^A-Za-z0-9\-]", "").TrimStart('#').ToUpperInvariant(); }

        // an Excel date number (46373.71) as a date and time; anything else as it was
        static string When(string v, out DateTime? at)
        {
            at = null; v = (v ?? "").Trim(); double d;
            if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d > 20000 && d < 80000)
            { var t = DateTime.FromOADate(d); at = t; return t.ToString(t.TimeOfDay.TotalMinutes < 1 ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture); }
            DateTime p;
            if (DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out p)) at = p;
            return v;
        }

        // the company: a known name in the cells (Hashtag Express wrote «Hashtag Express» / «Hashtag Return» in its own columns),
        // else the file's title when it says something, else «شركة الشحن»
        static readonly string[][] Known =
        {
            new[] { "hashtag", "Hashtag Express" }, new[] { "هاشتاج", "Hashtag Express" }, new[] { "bosta", "Bosta" }, new[] { "بوسطه", "Bosta" }, new[] { "aramex", "Aramex" }, new[] { "ارامكس", "Aramex" },
            new[] { "j t", "J&T" }, new[] { "shipblu", "ShipBlu" }, new[] { "mylerz", "Mylerz" }, new[] { "مايلرز", "Mylerz" }, new[] { "r2s", "R2S" }, new[] { "smsa", "SMSA" },
            new[] { "turbo", "Turbo" }, new[] { "تيربو", "Turbo" }, new[] { "fedex", "FedEx" }, new[] { "dhl", "DHL" }, new[] { "egypt post", "البريد المصري" }, new[] { "البريد المصري", "البريد المصري" },
            new[] { "imile", "iMile" }, new[] { "naqel", "Naqel" }, new[] { "zajil", "Zajil" }, new[] { "flash", "Flash Express" }, new[] { "سبيد", "Speed" },
        };
        static string Company(List<string[]> rows, Map m, string title)
        {
            var count = new Dictionary<string, int>();
            foreach (var r in rows.Skip(m.Head + 1).Take(200))
                foreach (var cell in r)
                {
                    var n = Norm(cell); if (n.Length < 3) continue;
                    foreach (var k in Known) if ((" " + n + " ").Contains(" " + k[0])) { int x; count.TryGetValue(k[1], out x); count[k[1]] = x + 1; }
                }
            if (count.Count > 0) return count.OrderByDescending(x => x.Value).First().Key;
            var t = (title ?? "").Trim();
            return t.Length >= 2 && t.Length <= 40 && !Regex.IsMatch(t, @"^[\d\s\-_.:()]+$|shipments|شحنات|^document|^img", RegexOptions.IgnoreCase) ? t : "شركة الشحن";
        }

        // ---------- reading a file ----------
        public class Result { public int Added, Updated, Skipped, Rows; public string Company, Error; public List<string> Cols = new List<string>(); public bool More; }

        // a shipments sheet? (an .xlsx / .csv whose columns say so); m = its columns
        public static bool Is(byte[] data, string ext, out List<string[]> rows, out Map m)
        {
            rows = null; m = null;
            if (ext != ".xlsx" && ext != ".csv" && ext != "xlsx" && ext != "csv") return false;
            try { rows = ext.EndsWith("xlsx") ? Crm.Sheet(data) : Crm.Csv(Extract.PlainText(data)); } catch (Exception) { return false; }
            m = Find(rows);
            return m != null;
        }

        // an uploaded file («علّم مساعدك» on the site or the app, or a file on Sellybot's WhatsApp) that is a shipments sheet: into the
        // shipments, never the assistant's data. null = not one (it goes on as any file).
        public static Result FromUpload(SqlConnection c, StoreInfo s, byte[] data, string fileName, string title)
        {
            List<string[]> rows; Map m;
            if (s == null || !Is(data, System.IO.Path.GetExtension(fileName ?? "").ToLowerInvariant(), out rows, out m)) return null;
            if (!PlanGate.Allows(c, s, "tracking")) return new Result { Error = PlanNote };
            return Import(c, s.Id, rows, m, fileName, title);
        }
        public const string PlanNote = "ده ملف شحنات، وقراية الشحنات علشان المساعد يرد على «طلبي فين؟» من «تتبع الأوردرات في الشات»، وده مش في باقتك. رقّي باقتك من «باقتي». الملف ماتحطّش في معلومات المساعد علشان فيه بيانات الزباين.";

        public static Result Import(SqlConnection c, int storeId, List<string[]> rows, Map m, string fileName, string title)
        {
            var res = new Result();
            res.Error = Missing(m); if (res.Error != null) return res;
            Ensure(c);
            res.Company = Company(rows, m, title);
            foreach (var f in Fields) if (m.Has(f.Key)) res.Cols.Add(f.Label);
            if (m.Tries.Count > 0) res.Cols.Add("تواريخ محاولات التوصيل");
            var t = new DataTable();
            foreach (var n in new[] { "Tracking", "OrderNo", "Phones", "Info" }) t.Columns.Add(n, typeof(string));
            t.Columns.Add("MadeAt", typeof(DateTime));
            var seen = new HashSet<string>();
            foreach (var r in rows.Skip(m.Head + 1))
            {
                if (r.All(x => string.IsNullOrWhiteSpace(x))) continue;
                if (t.Rows.Count >= MaxRows) { res.More = true; break; }
                Func<string, string> cell = k => { int j; return m.Col.TryGetValue(k, out j) && j < r.Length ? (r[j] ?? "").Trim() : ""; };
                string tr = Ref(cell("tracking")), on = Ref(cell("order"));
                if (tr.Length == 0) tr = on.Length > 0 ? "#" + on : "";   // no tracking number: the order number keeps the row apart
                var phones = m.Phones.Where(j => j < r.Length).Select(j => Phone(r[j])).Where(p => p != null).Distinct().ToList();
                if (tr.Length == 0 || tr.Length > 60 || phones.Count == 0 || !seen.Add(tr)) { res.Skipped++; continue; }
                var info = new Dictionary<string, string>(); DateTime? made = null;
                foreach (var f in Fields)
                {
                    if (f.Key == "tracking" || f.Key == "order" || f.Key == "phone") continue;
                    var v = cell(f.Key); if (v.Length == 0 || v == "0" && f.Key != "cod") continue;
                    DateTime? at = null; if (f.Date) v = When(v, out at);
                    if (f.Key == "made") made = at;
                    info[f.Key] = v.Length > 300 ? v.Substring(0, 300) : v;
                }
                var last = m.Tries.Where(j => j < r.Length && !string.IsNullOrWhiteSpace(r[j])).Select(j => { DateTime? a; return When(r[j], out a); }).LastOrDefault();
                if (last != null) { info["lastTry"] = last; info["triesN"] = m.Tries.Count(j => j < r.Length && !string.IsNullOrWhiteSpace(r[j])).ToString(CultureInfo.InvariantCulture); }
                if (on.Length > 0) info["order"] = on;
                t.Rows.Add(tr, on.Length > 0 ? (on.Length > 60 ? on.Substring(0, 60) : on) : null, "," + string.Join(",", phones.Take(4)) + ",", JsonSerializer.Serialize(info), made.HasValue ? (object)made.Value : DBNull.Value);
            }
            res.Rows = t.Rows.Count;
            if (res.Rows == 0) { res.Error = "مالقيتش في الملف ولا شحنة فيها رقم بوليصة ورقم موبايل. " + Needs; return res; }
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SqlCommand("CREATE TABLE #ss(Tracking NVARCHAR(60), OrderNo NVARCHAR(60), Phones NVARCHAR(120), Info NVARCHAR(MAX), MadeAt DATETIME2)", c, tx)) cmd.ExecuteNonQuery();
                using (var bulk = new SqlBulkCopy(c, SqlBulkCopyOptions.Default, tx) { DestinationTableName = "#ss" }) bulk.WriteToServer(t);
                using (var cmd = new SqlCommand(@"
UPDATE x SET Company=@co, OrderNo=s.OrderNo, Phones=s.Phones, Info=s.Info, MadeAt=ISNULL(s.MadeAt, x.MadeAt), FileAt=SYSUTCDATETIME()
  FROM dbo.ShipSheetRows x JOIN #ss s ON x.StoreId=@s AND x.Tracking=s.Tracking;
SELECT @@ROWCOUNT;
INSERT INTO dbo.ShipSheetRows(StoreId, Company, Tracking, OrderNo, Phones, Info, MadeAt)
  SELECT @s, @co, s.Tracking, s.OrderNo, s.Phones, s.Info, s.MadeAt FROM #ss s WHERE NOT EXISTS (SELECT 1 FROM dbo.ShipSheetRows x WHERE x.StoreId=@s AND x.Tracking=s.Tracking);
SELECT @@ROWCOUNT;
DELETE FROM dbo.ShipSheetRows WHERE StoreId=@s AND FileAt < DATEADD(DAY, -@keep, SYSUTCDATETIME());
DELETE x FROM (SELECT Id, ROW_NUMBER() OVER (ORDER BY FileAt DESC, Id DESC) n FROM dbo.ShipSheetRows WHERE StoreId=@s) y JOIN dbo.ShipSheetRows x ON x.Id=y.Id WHERE y.n > @max;
UPDATE dbo.Stores SET DataVersion = DataVersion + 1 WHERE Id=@s;   -- the store's prompt says the tool reads a file now (Claude.StorePrompt's cache)
DROP TABLE #ss;", c, tx))
                {
                    cmd.Parameters.AddWithValue("@s", storeId); cmd.Parameters.AddWithValue("@co", res.Company); cmd.Parameters.AddWithValue("@keep", KeepDays); cmd.Parameters.AddWithValue("@max", MaxStore);
                    using (var rd = cmd.ExecuteReader()) { rd.Read(); res.Updated = Convert.ToInt32(rd[0]); rd.NextResult(); rd.Read(); res.Added = Convert.ToInt32(rd[0]); }
                }
                using (var cmd = new SqlCommand("INSERT INTO dbo.ShipSheetFiles(StoreId, FileName, Company, Added, Updated, Cols) VALUES(@s, @f, @co, @a, @u, @cols)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@s", storeId); cmd.Parameters.AddWithValue("@f", (object)Cut(fileName, 200) ?? DBNull.Value); cmd.Parameters.AddWithValue("@co", res.Company);
                    cmd.Parameters.AddWithValue("@a", res.Added); cmd.Parameters.AddWithValue("@u", res.Updated); cmd.Parameters.AddWithValue("@cols", Cut(string.Join("، ", res.Cols), 2000));
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
            Has.TryRemove(storeId, out _);
            return res;
        }
        static string Cut(string s, int n) { return s == null ? null : s.Length > n ? s.Substring(0, n) : s; }

        // what a file did, in the owner's words (site, app and WhatsApp say the same)
        public static string Say(string shown, Result r)
        {
            if (r.Error != null) return "⚠️ «" + shown + "»: " + r.Error;
            var sb = new StringBuilder("🚚 «").Append(shown).Append("» ملف شحنات من ").Append(r.Company).Append(": ");
            sb.Append(N(r.Rows)).Append(r.Rows == 1 ? " شحنة" : " شحنة");
            if (r.Updated > 0) sb.Append(" (").Append(N(r.Added)).Append(" جديدة و").Append(N(r.Updated)).Append(" اتحدّثت حالتها)");
            sb.Append(". المساعد بقى يرد على «الأوردر بتاعي فين؟» منه: رقم البوليصة وحالة الشحنة وآخر تحديث، للزبون صاحب الرقم بس.");
            if (r.Skipped > 0) sb.Append(" ").Append(N(r.Skipped)).Append(" سطر اتساب (من غير رقم بوليصة أو موبايل، أو متكرر).");
            if (r.More) sb.Append(" الملف أطول من ").Append(N(MaxRows)).Append(" شحنة، فاتقرا أول ").Append(N(MaxRows)).Append(" بس.");
            sb.Append("\n📋 الأعمدة اللي اتعرفت: ").Append(string.Join("، ", r.Cols)).Append(".");
            sb.Append("\n💡 الملف ده مش بيتحط في معلومات المساعد، ومحدش بيشوف بيانات زبون غير صاحبها. ارفع ملف جديد من شركة الشحن كل يوم أو يومين علشان الحالات تفضل محدّثة.");
            return sb.ToString();
        }
        static string N(int n) { return n.ToString("N0", CultureInfo.InvariantCulture); }

        // ---------- the assistant's side ----------
        // does the store have shipments from a file (5 minutes cached; an import clears it)
        static readonly ConcurrentDictionary<int, Tuple<DateTime, bool>> Has = new ConcurrentDictionary<int, Tuple<DateTime, bool>>();
        public static bool Any(SqlConnection c, int storeId)
        {
            Tuple<DateTime, bool> hit;
            if (Has.TryGetValue(storeId, out hit) && hit.Item1 > DateTime.UtcNow) return hit.Item2;
            bool any = false;
            try { using (var cmd = Db.Cmd(c, "IF OBJECT_ID('dbo.ShipSheetRows') IS NULL SELECT 0 ELSE SELECT COUNT(*) FROM (SELECT TOP 1 Id FROM dbo.ShipSheetRows WHERE StoreId=@s) x", "@s", storeId)) any = Convert.ToInt32(cmd.ExecuteScalar()) > 0; }
            catch (Exception ex) { Log.Error(ex); }
            Has[storeId] = Tuple.Create(DateTime.UtcNow.AddMinutes(5), any);
            return any;
        }
        // on for this store: shipments in, and a plan with order tracking
        public static bool On(SqlConnection c, StoreInfo s) { return s != null && Any(c, s.Id) && PlanGate.Allows(c, s, "tracking"); }

        public class Row { public string Company, Tracking, OrderNo; public List<string> Phones; public Dictionary<string, string> Info; public DateTime? MadeAt; public DateTime FileAt; }
        static List<Row> Read(SqlConnection c, string where, params object[] args)
        {
            var list = new List<Row>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 5 Company, Tracking, OrderNo, Phones, Info, MadeAt, FileAt FROM dbo.ShipSheetRows WHERE " + where + " ORDER BY ISNULL(MadeAt, FileAt) DESC, Id DESC", args))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    Dictionary<string, string> info; try { info = JsonSerializer.Deserialize<Dictionary<string, string>>((string)r[4]); } catch (Exception) { info = new Dictionary<string, string>(); }
                    list.Add(new Row { Company = (string)r[0], Tracking = (string)r[1], OrderNo = r[2] as string, Phones = ((string)r[3]).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList(), Info = info, MadeAt = r[5] as DateTime?, FileAt = DateTime.SpecifyKind((DateTime)r[6], DateTimeKind.Utc) });
                }
            return list;
        }

        // the answer for the order tool. Found false: nothing in the file for this (the caller says its own «not found»).
        public class Answer { public bool Found; public string Text; }
        public const string Verified = "من ملف شركة الشحن: البيانات مطابقة";
        public static Answer Look(SqlConnection c, StoreInfo s, string number, string said, string own, string ip)
        {
            if (!On(c, s)) return null;
            if (!Web.Allow("ship-file:" + s.Id + ":" + (ip ?? ""), 8, TimeSpan.FromMinutes(30)))
                return new Answer { Found = true, Text = "الزبون جرّب كذا مرة ورا بعض. قوله بلطف يستنى شوية ويجرّب تاني، أو يكلّم المتجر مباشرة." };
            string re = Ref(number), mine = Tail(own), given = Tail(said);
            if (re.Length > 0)
            {
                var rows = Read(c, "StoreId=@s AND (Tracking=@t OR Tracking LIKE @tp OR OrderNo=@t OR Tracking=@h)", "@s", s.Id, "@t", re, "@tp", re + "-%", "@h", "#" + re);
                if (rows.Count == 0) return new Answer();
                var who = given ?? mine;
                if (who == null) return new Answer { Found = true, Text = "الشحنة دي موجودة في ملف شركة الشحن، بس محتاج رقم الموبايل اللي الطلب اتعمل بيه عشان أتأكد إنها بتاعته. اسأله عنه." };
                var ok = rows.Where(x => x.Phones.Contains(who)).ToList();
                if (ok.Count == 0) return new Answer { Found = true, Text = "البيانات دي مش مطابقة لأي شحنة في ملف شركة الشحن. ماتقولش أي تفاصيل، واطلب منه يتأكد من رقم البوليصة أو الطلب ورقم الموبايل اللي طلب بيه." };
                return new Answer { Found = true, Text = string.Join("\n\n", ok.Take(3).Select(Full)) + Note(ok) };
            }
            var tail = given ?? mine;
            if (tail == null) return new Answer();
            var list = Read(c, "StoreId=@s AND Phones LIKE @p", "@s", s.Id, "@p", "%," + tail + ",%");
            if (list.Count == 0) return new Answer();
            if (mine != null && tail == mine) return new Answer { Found = true, Text = string.Join("\n\n", list.Take(3).Select(Full)) + Note(list) };
            var sb = new StringBuilder("من ملف شركة الشحن: لقيت ").Append(list.Count).Append(list.Count == 1 ? " شحنة" : " شحنات").Append(" بالرقم ده (الأحدث الأول):");
            foreach (var x in list)
            {
                sb.Append("\n- شحنة رقم البوليصة ").Append(Shown(x)).Append(" مع ").Append(x.Company).Append(": ").Append(Status(x));
                string at; if (x.Info.TryGetValue("statusAt", out at)) sb.Append(" (آخر تغيير ").Append(at).Append(")");
            }
            return new Answer { Found = true, Text = sb.Append("\nده كل اللي ينفع يتقال من رقم الموبايل لوحده: رقم البوليصة والحالة بس، من غير منتجات ولا مبالغ ولا عناوين. لو عايز التفاصيل يبعت رقم البوليصة مع نفس الموبايل.").Append(Note(list)).ToString() };
        }
        static string Shown(Row x) { return x.Tracking.StartsWith("#") ? "(من غير رقم، رقم الطلب " + x.Tracking.Substring(1) + ")" : x.Tracking; }
        static string Status(Row x)
        {
            string st, fin; x.Info.TryGetValue("status", out st); x.Info.TryGetValue("final", out fin);
            return "«" + (st ?? fin ?? "مش مكتوبة") + "»" + (fin != null && st != null && fin != st ? "، والحالة النهائية «" + fin + "»" : "");
        }
        // a verified shipment: all the company wrote that is the customer's own business (no address, no fees the store pays)
        static string Full(Row x)
        {
            var sb = new StringBuilder(Verified).Append(": شحنة رقم البوليصة ").Append(Shown(x)).Append(" مع ").Append(x.Company);
            if (!string.IsNullOrEmpty(x.OrderNo)) sb.Append("، رقم الطلب ").Append(x.OrderNo);
            sb.Append("\n- حالة الشحنة: ").Append(Status(x));
            foreach (var k in new[] { "statusAt", "reason", "postponed", "tries", "lastTry", "cod", "service", "product", "desc", "qty", "city", "area", "made", "pickup" })
            {
                string v; if (!x.Info.TryGetValue(k, out v) || string.IsNullOrWhiteSpace(v)) continue;
                var label = k == "lastTry" ? "آخر محاولة توصيل" : Fields.First(f => f.Key == k).Label;
                sb.Append("\n- ").Append(label).Append(": ").Append(v);
            }
            return sb.ToString();
        }
        // how old the file is: the company may have moved the parcel since
        static string Note(List<Row> rows)
        {
            var at = rows.Max(r => r.FileAt); int days = (int)(DateTime.UtcNow - at).TotalDays;
            var sb = new StringBuilder("\n(الحالات دي من ملف رفعه صاحب المتجر من شركة الشحن ").Append(days <= 0 ? "النهارده" : days == 1 ? "امبارح" : "من " + days + " أيام")
                .Append(". اشرحها للزبون بكلام بسيط: «Return Scaned» أو «تم الارتجاع للمخزن» معناها الشحنة رجعت، «مرتجع استبدال» يعني بتاعة استبدال، وهكذا. ماتخمّنش حاجة مش مكتوبة، ومافيش لينك تتبع لشركة الشحن دي فماتألفش لينك.");
            if (days >= 3) sb.Append(" الملف عمره ").Append(days).Append(" أيام، فالحالة ممكن تكون اتغيرت: لو الزبون قال غير كده صدّقه وقوله إن المتجر هيتابع معاه.");
            return sb.Append(")").ToString();
        }

        // the system's answer and the file's, as one: the file's alone when the system found nothing
        public static string Merge(string sys, Answer file)
        {
            if (file == null || !file.Found) return sys;
            if (string.IsNullOrEmpty(sys) || NotFound(sys)) return file.Text;
            return sys + "\n\n" + file.Text;
        }
        internal static bool NotFound(string t)
        {
            return t.StartsWith("البيانات دي مش مطابقة", StringComparison.Ordinal) || t.StartsWith("دوّرت فعلًا", StringComparison.Ordinal) || t.StartsWith("محتاج", StringComparison.Ordinal)
                || t.StartsWith("تتبع الأوردرات مش متاح", StringComparison.Ordinal);
        }

        // the last file, for «علّم مساعدك»
        public static Dictionary<string, object> Last(SqlConnection c, int storeId)
        {
            try
            {
                using (var cmd = Db.Cmd(c, "IF OBJECT_ID('dbo.ShipSheetFiles') IS NULL SELECT TOP 0 1 ELSE SELECT TOP 1 FileName, Company, Added, Updated, At, (SELECT COUNT(*) FROM dbo.ShipSheetRows WHERE StoreId=@s) FROM dbo.ShipSheetFiles WHERE StoreId=@s ORDER BY Id DESC", "@s", storeId))
                using (var r = cmd.ExecuteReader())
                    if (r.Read() && r.FieldCount > 1)
                        return new Dictionary<string, object> { { "file", r[0] as string ?? "" }, { "company", (string)r[1] }, { "added", r.GetInt32(2) }, { "updated", r.GetInt32(3) },
                            { "at", DateTime.SpecifyKind(r.GetDateTime(4), DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture) }, { "rows", r.GetInt32(5) } };
            }
            catch (Exception ex) { Log.Error(ex); }
            return null;
        }
        // «امسح الشحنات»: every shipment of the store from files
        public static int Clear(SqlConnection c, int storeId)
        {
            Ensure(c); int n;
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.ShipSheetRows WHERE StoreId=@s; SELECT @@ROWCOUNT; DELETE FROM dbo.ShipSheetFiles WHERE StoreId=@s;", "@s", storeId)) n = Convert.ToInt32(cmd.ExecuteScalar());
            Has.TryRemove(storeId, out _);
            return n;
        }
    }
}
