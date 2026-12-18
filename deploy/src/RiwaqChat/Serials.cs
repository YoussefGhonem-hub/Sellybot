// «🔢 السيريالات والضمان» (the user, 2026-12-18, after a merchant's post about an AI that keeps every piece's serial and its supplier):
// optional, for stores that sell pieces with a serial (phones, electronics, devices). The owner keeps each piece's serial with its
// product, supplier, the day it was bought and the day it was sold, to whom, and its warranty months: typed one by one or from an Excel.
// A store with no serial sees nothing change, and its assistant gets no tool.
// When a customer sends a serial (typed, or in a picture the assistant reads) or asks about the warranty, the assistant calls
// serial_check: the customer hears the product, the sale day and whether the warranty still runs; the supplier, the cost and the other
// customers never reach the customer (the tool doesn't give them to the assistant). When the customer has a problem with the piece, the
// store is told at once like «الأوردر اتأخر ليه؟» (OrderDelay.cs): WhatsApp to the owner or the team, a row in «الزبون محتاجك» and a 🔔
// of the existing kind «handoff», with the supplier, so the owner knows whom to go back to.
// api/serials.ashx: GET ?page=&q=&f=all|sold|stock · ?export=1 (Excel) · ?template=1 · POST ?action=save|delete|import
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class Serials
    {
        public const string ToolName = "serial_check";
        const string Base = "🔢 سيريال";
        public const int Per = 10, MaxRows = 50000, MaxImport = 20000;

        const string Schema = @"
IF OBJECT_ID('dbo.Serials') IS NULL
BEGIN
  CREATE TABLE dbo.Serials(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    SKey NVARCHAR(64) NOT NULL, Serial NVARCHAR(80) NOT NULL, Product NVARCHAR(200) NOT NULL,
    Supplier NVARCHAR(120) NULL, BoughtAt DATE NULL, SoldAt DATE NULL, Customer NVARCHAR(120) NULL, Phone NVARCHAR(20) NULL,
    OrderNo NVARCHAR(40) NULL, Months INT NULL, Note NVARCHAR(300) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_Serials_Key ON dbo.Serials(StoreId, SKey);
END";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public class Row
        {
            public long Id; public string Serial, Product, Supplier, Customer, Phone, OrderNo, Note; public DateTime? BoughtAt, SoldAt; public int? Months; public DateTime UpdatedAt;
            public DateTime? WarrantyEnd { get { return SoldAt.HasValue && Months.HasValue && Months.Value > 0 ? SoldAt.Value.AddMonths(Months.Value) : (DateTime?)null; } }
        }

        // the key a serial is found by: letters and digits only, upper case, Arabic digits read as Latin («SN: 35-6789 ab» = «356789AB»)
        public static string Key(string raw)
        {
            var t = ShopifyAdmin.ToLatinDigits(raw ?? "").ToUpperInvariant();
            var sb = new StringBuilder();
            foreach (var ch in t) if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
            var k = sb.ToString();
            if (k.StartsWith("SN") && k.Length > 6 && Regex.IsMatch(raw ?? "", @"^\s*S\s*/?\s*N\s*[:#.\-]", RegexOptions.IgnoreCase)) k = k.Substring(2);   // «S/N: 123» typed with its label
            return k.Length > 64 ? k.Substring(0, 64) : k;
        }

        // ---------- does this store keep serials? (the assistant gets the tool only then) ----------
        static readonly ConcurrentDictionary<int, Tuple<DateTime, int>> Counts = new ConcurrentDictionary<int, Tuple<DateTime, int>>();
        public static void Forget(int storeId) { Tuple<DateTime, int> x; Counts.TryRemove(storeId, out x); }
        public static int Count(SqlConnection c, int storeId)
        {
            Tuple<DateTime, int> hit;
            if (Counts.TryGetValue(storeId, out hit) && hit.Item1 > DateTime.UtcNow) return hit.Item2;
            int n = 0;
            try { using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Serials WHERE StoreId=@s", "@s", storeId)) n = (int)cmd.ExecuteScalar(); }
            catch (Exception ex) { Log.Error(ex); }
            Counts[storeId] = Tuple.Create(DateTime.UtcNow.AddMinutes(2), n);
            return n;
        }
        public static bool On(SqlConnection c, StoreInfo s) { return s != null && s.Slug != SiteBot.Slug && !ShopBooking.IsClinicStore(s.Id) && Count(c, s.Id) > 0; }

        // ---------- the assistant's tool ----------
        // channel "wa": chatKey = the customer's number; the others: the customer's number comes in the call when there's a problem
        public static ChatHandler.ExtraTool Tool(StoreInfo s, string channel, string chatKey, int line = 0)
        {
            bool web = channel != "wa";
            var props = new Dictionary<string, JsonElement>
            {
                ["serial"] = JsonSerializer.SerializeToElement(new { type = "string", description = "السيريال زي ما الزبون كتبه أو زي ما إنت قريته من الصورة (S/N أو Serial أو IMEI)، من غير كلام تاني." }),
                ["problem"] = JsonSerializer.SerializeToElement(new { type = "string", description = "لو الزبون عنده مشكلة في القطعة (عطل، عيب، عايز يستخدم الضمان): قال إيه بالظبط في جملة أو اتنين. سيبه فاضي لو بيسأل عن الضمان بس." }),
            };
            if (web) props["phone"] = JsonSerializer.SerializeToElement(new { type = "string", description = "رقم موبايل الزبون (واتساب) زي ما كتبه. مطلوب بس لما يكون فيه مشكلة، عشان صاحب المتجر يكلّمه." });
            return new ChatHandler.ExtraTool
            {
                Def = new Tool
                {
                    Name = ToolName,
                    Description = "بيدوّر على سيريال قطعة في سجلات المتجر: المنتج، اتباعت امتى، والضمان لسه شغال ولا خلص. ولو فيه مشكلة في القطعة بيبلّغ صاحب المتجر فورًا بكل تفاصيلها.",
                    InputSchema = new InputSchema { Properties = props, Required = new List<string> { "serial" } },
                },
                Run = tu => Check(s.Id, channel, chatKey, ChatHandler.Arg(tu, "serial"), ChatHandler.Arg(tu, "problem"), web ? ChatHandler.Arg(tu, "phone") : null, line),
                Prompt = "\n- السيريال والضمان: لو الزبون بعت سيريال (S/N أو Serial أو IMEI) مكتوب أو في صورة، أو سأل عن ضمان قطعة اشتراها، أو قال إن فيها عطل: اقرا السيريال (من الصورة لو بعتها) واستخدم أداة " + ToolName +
                         ". لو مش معاه، اطلب منه صورة واضحة للسيريال (بيبقى على ضهر الجهاز أو الكرتونة أو في الإعدادات). لو عنده مشكلة حط اللي قاله في problem" + (web ? " واطلب رقم موبايله (واتساب) لو ماقالوش" : "") +
                         ". رد عليه من نتيجة الأداة بس: ماتألفش ميعاد ضمان ولا تقول مين المورد ولا أي حاجة عن زباين تانيين، وماتوعدش بتصليح أو استبدال قبل ما صاحب المتجر يقرر."
            };
        }

        static async Task<string> Check(int storeId, string channel, string chatKey, string serialArg, string problem, string phoneArg, int line)
        {
            string key = Key(serialArg);
            problem = Cut((problem ?? "").Trim(), 300);
            if (key.Length < 4) return "السيريال ده قصير أو مش واضح. اطلب من الزبون يكتبه تاني أو يبعت صورة واضحة له.";
            try
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId);
                    if (s == null || s.Slug == SiteBot.Slug) return "مش متاح هنا.";
                    // many serials from one chat = someone guessing numbers
                    if (!Web.Allow("serial-look:" + s.Id + ":" + chatKey, 15, TimeSpan.FromHours(1))) return "اتدوّر على سيريالات كتير من المحادثة دي. قول للزبون إن فريق المتجر هيراجع ويرد عليه.";
                    var r = Find(c, s.Id, key);
                    var sb = new StringBuilder();
                    if (r == null) sb.Append("السيريال «").Append(key).Append("» مش موجود في سجلات المتجر. ممكن يكون مكتوب غلط: اطلب من الزبون يراجعه أو يبعت صورة واضحة له. ماتقولش إن القطعة مش من المتجر.");
                    else
                    {
                        sb.Append("لقيت السيريال «").Append(r.Serial).Append("»: ").Append(r.Product).Append('.');
                        if (r.SoldAt.HasValue) sb.Append(" اتباع يوم ").Append(Day(r.SoldAt.Value)).Append('.'); else sb.Append(" تاريخ بيعه مش متسجّل.");
                        var end = r.WarrantyEnd;
                        if (end.HasValue) sb.Append(end.Value >= Cairo().Date ? " الضمان شغال لحد " + Day(end.Value) + "." : " الضمان خلص يوم " + Day(end.Value) + ".");
                        else sb.Append(" مدة الضمان مش مكتوبة: ماتقولش إنه شغال أو خلص، وصاحب المتجر هيأكّد.");
                    }
                    if (problem.Length == 0) return sb.Append(" (ماتقولش للزبون مين المورد ولا أي حاجة عن زباين تانيين.)").ToString();

                    string phone = channel == "wa" ? WaChat.Digits(chatKey) : WaChat.Phone(phoneArg);
                    if (phone == null) return sb.Append(" محتاج رقم موبايل الزبون (واتساب) عشان أبلّغ صاحب المتجر بالمشكلة: اطلبه منه، وبعدين استخدم الأداة تاني ومعاها الرقم.").ToString();
                    string reason = Base + " " + (r != null ? r.Serial : key);
                    using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Handoffs WHERE StoreId=@s AND Phone=@p AND Reason LIKE @r AND CreatedAt > DATEADD(HOUR,-6,SYSUTCDATETIME())", "@s", s.Id, "@p", phone, "@r", reason + "%"))
                        if ((int)cmd.ExecuteScalar() > 0) return sb.Append(" صاحب المتجر اتبلّغ بمشكلة القطعة دي من شوية وهيتابع. طمّن الزبون.").ToString();
                    if (!Web.Allow("serial-tell:" + s.Id + ":" + phone, 3, TimeSpan.FromHours(24))) return sb.Append(" صاحب المتجر اتبلّغ أكتر من مرة النهارده وهيتابع. طمّن الزبون.").ToString();

                    long id;
                    using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Handoffs(StoreId, Channel, ChatKey, Phone, Reason, Status, Line) OUTPUT INSERTED.Id VALUES(@s, @ch, @k, @p, @r, 'pending', @l)",
                        "@s", s.Id, "@ch", channel, "@k", Cut(chatKey, 100), "@p", phone, "@r", Cut(reason + " — " + problem, 400), "@l", channel == "wa" ? (object)line : DBNull.Value))
                        id = Convert.ToInt64(cmd.ExecuteScalar());
                    if (channel != "web") Inbox.Flag(c, s.Id, channel == "wa" ? Inbox.WaChan(line) : channel, chatKey);
                    StoreEvents.Handoff(c, s, id, channel, Cut(chatKey, 100), line, "مشكلة في قطعة", (r != null ? r.Product + " — " : "") + "سيريال " + (r != null ? r.Serial : key) + " — " + problem, phone, "🔢 زبون عنده مشكلة في قطعة");
                    var sent = await Team.Send(c, s, Message(channel, r, key, problem, phone), "sb-serial-" + id);
                    string status, note = sent.Error;
                    if (sent.Name == null && string.IsNullOrEmpty(s.OwnerPhone)) { status = "noalert"; note = "مفيش رقم ليك في الإعدادات، فالتنبيه ماوصلكش على الواتساب"; }
                    else status = sent.Error == null ? "sent" : "failed";
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.Handoffs SET Status=@st, Note=@n, ToName=@tn, ToPhone=@tp WHERE Id=@id", "@st", status, "@n", (object)Cut(note, 300) ?? DBNull.Value,
                        "@tn", (object)Cut(sent.Name, 60) ?? DBNull.Value, "@tp", (object)sent.Phone ?? DBNull.Value, "@id", id)) cmd.ExecuteNonQuery();
                    return sb.Append(" ✅ صاحب المتجر اتبلّغ فورًا بالمشكلة وبتفاصيل القطعة وهيتابع معاه. قول للزبون كده بجملة قصيرة، وماتوعدش بتصليح أو استبدال، وماتقولش مين المورد.").ToString();
                }
            }
            catch (Exception ex) { Log.Error(ex); return "حصلت مشكلة وإحنا بندوّر على السيريال. اعتذر للزبون وقوله إن فريق المتجر هيراجع ويرد عليه."; }
        }

        static string Message(string channel, Row r, string key, string problem, string phone)
        {
            var sb = new StringBuilder("🔢 *زبون عنده مشكلة في قطعة*").Append(channel == "wa" ? " (على الواتساب)" : channel == "fb" ? " (على المسنجر)" : channel == "ig" ? " (على الإنستجرام)" : channel == "tg" ? " (على تيليجرام)" : " (من شات موقعك)").Append("\n\n");
            if (r == null) sb.Append("السيريال: *").Append(key).Append("*\n⚠️ مش موجود في سجلات السيريالات عندك\n");
            else
            {
                sb.Append("السيريال: *").Append(r.Serial).Append("*\n📦 المنتج: ").Append(r.Product).Append('\n');
                if (!string.IsNullOrEmpty(r.Supplier)) sb.Append("🏭 المورد: *").Append(r.Supplier).Append("*").Append(r.BoughtAt.HasValue ? " (اشتريتها يوم " + Day(r.BoughtAt.Value) + ")" : "").Append('\n');
                if (r.SoldAt.HasValue) sb.Append("🧾 اتباعت يوم ").Append(Day(r.SoldAt.Value)).Append(string.IsNullOrEmpty(r.Customer) ? "" : " لـ " + r.Customer).Append(string.IsNullOrEmpty(r.OrderNo) ? "" : " (أوردر " + r.OrderNo + ")").Append('\n');
                var end = r.WarrantyEnd;
                sb.Append("🛡️ الضمان: ").Append(end.HasValue ? (end.Value >= Cairo().Date ? "شغال لحد " : "خلص يوم ") + Day(end.Value) : "مدته مش مكتوبة").Append('\n');
                if (!string.IsNullOrEmpty(r.Phone) && r.Phone != phone) sb.Append("⚠️ رقم الزبون اللي بيكلّمك مختلف عن رقم اللي اشتراها\n");
            }
            sb.Append("📝 قال: ").Append(problem).Append("\n\n📱 رقمه: +").Append(phone).Append("\n👈 كلّمه على الواتساب: https://wa.me/").Append(phone);
            return sb.ToString();
        }

        // ---------- rows ----------
        public static Row Find(SqlConnection c, int storeId, string key)
        {
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.Serials WHERE StoreId=@s AND SKey=@k", "@s", storeId, "@k", key))
            using (var rd = cmd.ExecuteReader()) return rd.Read() ? Read(rd) : null;
        }
        static Row Read(SqlDataReader r)
        {
            Func<string, string> s = n => r[n] as string;
            Func<string, DateTime?> d = n => r[n] == DBNull.Value ? (DateTime?)null : (DateTime)r[n];
            return new Row { Id = (long)r["Id"], Serial = s("Serial"), Product = s("Product"), Supplier = s("Supplier"), Customer = s("Customer"), Phone = s("Phone"), OrderNo = s("OrderNo"), Note = s("Note"),
                BoughtAt = d("BoughtAt"), SoldAt = d("SoldAt"), Months = r["Months"] as int?, UpdatedAt = (DateTime)r["UpdatedAt"] };
        }
        static Dictionary<string, object> Json(Row r)
        {
            var end = r.WarrantyEnd;
            return new Dictionary<string, object> { { "id", r.Id }, { "serial", r.Serial }, { "product", r.Product }, { "supplier", r.Supplier ?? "" }, { "customer", r.Customer ?? "" }, { "phone", r.Phone ?? "" },
                { "order", r.OrderNo ?? "" }, { "note", r.Note ?? "" }, { "bought", Iso(r.BoughtAt) }, { "sold", Iso(r.SoldAt) }, { "months", r.Months },
                { "until", Iso(end) }, { "warranty", end.HasValue ? (end.Value >= Cairo().Date ? "on" : "off") : "" } };
        }

        const string Where = " WHERE StoreId=@s AND (@q='' OR SKey LIKE @k OR Product LIKE @l OR Supplier LIKE @l OR Customer LIKE @l OR Phone LIKE @l OR OrderNo LIKE @l)";
        static string F(string f) { return f == "sold" ? " AND SoldAt IS NOT NULL" : f == "stock" ? " AND SoldAt IS NULL" : ""; }
        public static Dictionary<string, object> Page(SqlConnection c, int storeId, int page, string f, string q)
        {
            q = (q ?? "").Trim(); if (q.Length > 80) q = q.Substring(0, 80);
            string k = Key(q); object[] ps = { "@s", storeId, "@q", q, "@k", (k.Length > 0 ? k : "\u0001") + "%", "@l", AdminPage.Like(q) };
            if (f != "sold" && f != "stock") f = "all";
            int all = 0, sold = 0;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*), ISNULL(SUM(CASE WHEN SoldAt IS NOT NULL THEN 1 ELSE 0 END),0) FROM dbo.Serials" + Where, ps))
            using (var rd = cmd.ExecuteReader()) if (rd.Read()) { all = rd.GetInt32(0); sold = rd.GetInt32(1); }
            int total = f == "sold" ? sold : f == "stock" ? all - sold : all, pages = Math.Max(1, (total + Per - 1) / Per);
            page = Math.Min(Math.Max(1, page), pages);
            var items = new List<object>();
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.Serials" + Where + F(f) + " ORDER BY UpdatedAt DESC, Id DESC OFFSET @o ROWS FETCH NEXT @n ROWS ONLY", ps.Concat(new object[] { "@o", (page - 1) * Per, "@n", Per }).ToArray()))
            using (var rd = cmd.ExecuteReader()) while (rd.Read()) items.Add(Json(Read(rd)));
            int every; using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Serials WHERE StoreId=@s", "@s", storeId)) every = (int)cmd.ExecuteScalar();
            return new Dictionary<string, object> { { "items", items }, { "page", page }, { "pages", pages }, { "total", total }, { "per", Per }, { "f", f }, { "q", q },
                { "counts", new Dictionary<string, object> { { "all", all }, { "sold", sold }, { "stock", all - sold } } }, { "every", every } };
        }

        public class Input { public string Serial, Product, Supplier, Customer, Phone, OrderNo, Note; public DateTime? BoughtAt, SoldAt; public int? Months; }

        // what the owner typed, checked; null + why when it can't be saved
        static Input Clean(SqlConnection c, int storeId, Dictionary<string, object> b, out string why)
        {
            why = null;
            var x = new Input
            {
                Serial = T(Web.Str(b, "serial", 200), 80), Product = T(Web.Str(b, "product", 400), 200), Supplier = T(Web.Str(b, "supplier", 300), 120), Customer = T(Web.Str(b, "customer", 300), 120),
                OrderNo = T(Web.Str(b, "order", 100), 40), Note = T(Web.Str(b, "note", 600), 300)
            };
            x.Serial = Regex.Replace(x.Serial, @"^\s*(S\s*/?\s*N|serial( ?(no\.?|number))?|imei|سيريال|السيريال)\s*[:#.\-]?\s*(?=[A-Za-z0-9])", "", RegexOptions.IgnoreCase);   // «S/N: 123» keeps «123»
            if (Key(x.Serial).Length < 4) { why = "اكتب السيريال (4 حروف أو أرقام على الأقل)."; return null; }
            if (x.Product.Length == 0) { why = "اكتب اسم المنتج."; return null; }
            var ph = Web.Str(b, "phone", 40) ?? "";
            if (ph.Trim().Length > 0) { x.Phone = WaChat.Phone(ph); if (x.Phone == null) { why = "رقم الموبايل مش مظبوط."; return null; } }
            string bad;
            x.BoughtAt = Date(Web.Str(b, "bought", 40), out bad); if (bad != null) { why = "تاريخ الشرا مش مظبوط."; return null; }
            x.SoldAt = Date(Web.Str(b, "sold", 40), out bad); if (bad != null) { why = "تاريخ البيع مش مظبوط."; return null; }
            var m = Web.Str(b, "months", 10) ?? ""; m = ShopifyAdmin.ToLatinDigits(m).Trim();
            if (m.Length > 0) { int mv; if (!int.TryParse(m, out mv) || mv < 0 || mv > 240) { why = "مدة الضمان بالشهور (من 0 لـ 240)."; return null; } x.Months = mv; }
            // a «متجري» order number fills the customer and the day by itself
            FromOrder(c, storeId, x);
            return x;
        }

        static void FromOrder(SqlConnection c, int storeId, Input x)
        {
            try
            {
                int no; if (string.IsNullOrEmpty(x.OrderNo) || !int.TryParse(Regex.Replace(ShopifyAdmin.ToLatinDigits(x.OrderNo), @"\D", ""), out no) || no <= 0) return;
                if (!Shops.Ready || Shops.ByStore(c, storeId) == null) return;
                var o = ShopOrders.ByNo(c, storeId, no); if (o == null) return;
                if (string.IsNullOrEmpty(x.Customer)) x.Customer = T(o.Name, 120);
                if (string.IsNullOrEmpty(x.Phone)) x.Phone = WaChat.Phone(o.Phone);
                if (!x.SoldAt.HasValue) x.SoldAt = Carriers.Cairo(o.CreatedAt).Date;
                if (!x.OrderNo.StartsWith("#")) x.OrderNo = "#" + no;
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // id 0 = new; a serial the store already has is updated (one row per serial)
        static string Save(SqlConnection c, int storeId, long id, Input x)
        {
            string key = Key(x.Serial);
            long other = 0;
            using (var cmd = Db.Cmd(c, "SELECT Id FROM dbo.Serials WHERE StoreId=@s AND SKey=@k", "@s", storeId, "@k", key)) { var v = cmd.ExecuteScalar(); if (v != null) other = (long)v; }
            if (id > 0 && other > 0 && other != id) return "السيريال ده متسجّل قبل كده في قطعة تانية.";
            if (id == 0 && other == 0 && Count(c, storeId) >= MaxRows) return "وصلت لأقصى عدد (" + MaxRows + " سيريال).";
            object[] ps = { "@s", storeId, "@k", key, "@sr", x.Serial, "@p", x.Product, "@su", N(x.Supplier), "@b", (object)x.BoughtAt ?? DBNull.Value, "@so", (object)x.SoldAt ?? DBNull.Value,
                "@cu", N(x.Customer), "@ph", N(x.Phone), "@o", N(x.OrderNo), "@m", (object)x.Months ?? DBNull.Value, "@n", N(x.Note), "@i", id > 0 ? id : other };
            if (id > 0 || other > 0)
            {
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.Serials SET SKey=@k, Serial=@sr, Product=@p, Supplier=@su, BoughtAt=@b, SoldAt=@so, Customer=@cu, Phone=@ph, OrderNo=@o, Months=@m, Note=@n, UpdatedAt=SYSUTCDATETIME()
                    WHERE Id=@i AND StoreId=@s", ps))
                    if (cmd.ExecuteNonQuery() == 0) return "القطعة دي مش موجودة.";
            }
            else using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Serials(StoreId, SKey, Serial, Product, Supplier, BoughtAt, SoldAt, Customer, Phone, OrderNo, Months, Note) VALUES(@s,@k,@sr,@p,@su,@b,@so,@cu,@ph,@o,@m,@n)", ps)) cmd.ExecuteNonQuery();
            Forget(storeId);
            return null;
        }

        // ---------- Excel ----------
        static readonly string[] Head = { "السيريال", "المنتج", "المورد", "تاريخ الشرا", "تاريخ البيع", "الزبون", "موبايل الزبون", "رقم الأوردر", "الضمان بالشهور", "ملاحظة" };
        static readonly Dictionary<string, Regex> Cols = new Dictionary<string, Regex>
        {
            { "serial", new Regex(@"^(ال)?(سيريال|سريال|رقم (ال)?سيريال|الرقم التسلسلي|رقم تسلسلي|imei|s/?n|serial( ?(no\.?|number|#))?)$", RegexOptions.IgnoreCase) },
            { "product", new Regex(@"^(ال)?(منتج|صنف|موديل|جهاز|اسم (ال)?منتج)|^(product|item|model|device)( name)?$", RegexOptions.IgnoreCase) },
            { "supplier", new Regex(@"^(ال)?(مورد|موّرد|مصدر|اسم (ال)?مورد)|^(supplier|vendor|source)$", RegexOptions.IgnoreCase) },
            { "bought", new Regex(@"(تاريخ )?(الشرا|الشراء|الاستلام|الدخول)|^(bought|purchase|received)( ?(date|at|on))?$|^date in$", RegexOptions.IgnoreCase) },
            { "sold", new Regex(@"(تاريخ )?(البيع)|^(sold|sale|sell)( ?(date|at|on))?$", RegexOptions.IgnoreCase) },
            { "customer", new Regex(@"^(اسم )?(ال)?(زبون|عميل|مشتري)$|^(customer|buyer|client)( name)?$", RegexOptions.IgnoreCase) },
            { "phone", new Regex(@"موبايل|تليفون|هاتف|^(phone|mobile)", RegexOptions.IgnoreCase) },
            { "order", new Regex(@"(رقم )?(ال)?(اوردر|أوردر|طلب|فاتوره|فاتورة)$|^(order|invoice)( ?(no\.?|number|#|id))?$", RegexOptions.IgnoreCase) },
            { "months", new Regex(@"(ال)?ضمان|warranty", RegexOptions.IgnoreCase) },
            { "note", new Regex(@"ملاحظ|^notes?$", RegexOptions.IgnoreCase) },
        };

        public class ImportResult { public int Rows, Added, Updated, Skipped, Examples; public string Error; public List<string> Bad = new List<string>(); }

        public static ImportResult Import(SqlConnection c, int storeId, byte[] data, string ext)
        {
            var res = new ImportResult();
            List<string[]> rows;
            try { rows = ext == ".xlsx" ? Crm.Sheet(data) : Crm.Csv(Extract.PlainText(data)); }
            catch (Exception) { res.Error = "مقدرناش نقرا الملف ده. احفظه Excel (xlsx) وجرّب تاني."; return res; }
            int head = -1; var col = new Dictionary<string, int>();
            for (int i = 0; i < Math.Min(rows.Count, 8) && head < 0; i++)
            {
                var m = new Dictionary<string, int>();
                for (int j = 0; j < rows[i].Length; j++)
                {
                    var h = Regex.Replace((rows[i][j] ?? "").Trim(), @"\s+", " ").Replace("ة", "ه").Replace("أ", "ا");
                    foreach (var kv in Cols) if (!m.ContainsKey(kv.Key) && (kv.Value.IsMatch(h) || kv.Value.IsMatch((rows[i][j] ?? "").Trim()))) { m[kv.Key] = j; break; }
                }
                if (m.ContainsKey("serial")) { head = i; col = m; }
            }
            if (head < 0) { res.Error = "مالقيناش عمود «السيريال» في أول صف. نزّل النموذج واملاه."; return res; }
            if (!col.ContainsKey("product")) { res.Error = "مالقيناش عمود «المنتج» في أول صف. نزّل النموذج واملاه."; return res; }
            Func<string[], string, string> cell = (r, f) => { int i; return col.TryGetValue(f, out i) && i < r.Length ? (r[i] ?? "").Trim() : ""; };
            int left = MaxRows - Count(c, storeId);
            foreach (var r in rows.Skip(head + 1).Take(MaxImport))
            {
                if (r.All(x => string.IsNullOrWhiteSpace(x))) continue;
                res.Rows++;
                var b = new Dictionary<string, object>();
                foreach (var f in new[] { "serial", "product", "supplier", "bought", "sold", "customer", "phone", "order", "months", "note" }) b[f] = cell(r, f);
                b["bought"] = XlsDate((string)b["bought"]); b["sold"] = XlsDate((string)b["sold"]);
                var mo = Months(cell(r, "months")); b["months"] = mo.HasValue ? mo.Value.ToString(CultureInfo.InvariantCulture) : "";
                if (Examples.Contains(Key((string)b["serial"]))) { res.Examples++; continue; }   // the template's own example rows
                string why; var x = Clean(c, storeId, b, out why);
                if (x == null) { res.Skipped++; if (res.Bad.Count < 5) res.Bad.Add("صف " + (rows.IndexOf(r) + 1) + ": " + why); continue; }
                bool had = Find(c, storeId, Key(x.Serial)) != null;
                if (!had && left <= 0) { res.Skipped++; continue; }
                var err = Save(c, storeId, 0, x);
                if (err != null) { res.Skipped++; if (res.Bad.Count < 5) res.Bad.Add("صف " + (rows.IndexOf(r) + 1) + ": " + err); continue; }
                if (had) res.Updated++; else { res.Added++; left--; }
            }
            Forget(storeId);
            return res;
        }

        // «12», «12 شهر», «سنة», «سنتين», «3 سنين», «6 months», «2 years» -> months; null when it says nothing
        static int? Months(string raw)
        {
            var t = ShopifyAdmin.ToLatinDigits(raw ?? "").Trim().ToLowerInvariant(); if (t.Length == 0) return null;
            var d = Regex.Match(t, @"\d+"); int n = d.Success ? int.Parse(d.Value) : 0;
            bool years = Regex.IsMatch(t, "سن[هةي]|سنين|سنوات|year");
            if (!d.Success) return Regex.IsMatch(t, "سنتين") ? 24 : Regex.IsMatch(t, "سن[هة]") ? 12 : Regex.IsMatch(t, "شهرين") ? 2 : Regex.IsMatch(t, "شهر") ? 1 : Regex.IsMatch(t, "مفيش|بدون|لا يوجد|none|no") ? 0 : (int?)null;
            return years ? n * 12 : n;
        }
        static readonly HashSet<string> Examples = new HashSet<string> { "356789104512345", "88A120931" };

        // Excel keeps a date as a number (45900); a typed one stays as it is
        static string XlsDate(string t)
        {
            t = ShopifyAdmin.ToLatinDigits(t ?? "").Trim(); double n;
            if (Regex.IsMatch(t, @"^\d{5}(\.\d+)?$") && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && n > 30000 && n < 80000) return DateTime.FromOADate(n).ToString("yyyy-MM-dd");
            return t.Length > 10 && Regex.IsMatch(t, @"^\d{4}-\d{2}-\d{2}[ T]") ? t.Substring(0, 10) : t;
        }

        static byte[] Export(SqlConnection c, int storeId)
        {
            var rows = new List<object[]>();
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.Serials WHERE StoreId=@s ORDER BY Id", "@s", storeId))
            using (var rd = cmd.ExecuteReader())
                while (rd.Read()) { var r = Read(rd); rows.Add(new object[] { r.Serial, r.Product, r.Supplier ?? "", Iso(r.BoughtAt), Iso(r.SoldAt), r.Customer ?? "", Local(r.Phone), r.OrderNo ?? "", r.Months.HasValue ? (object)r.Months.Value : "", r.Note ?? "" }); }
            return ShopExcel.Book("السيريالات", Head, rows);
        }
        static byte[] Template()
        {
            return ShopExcel.Book("السيريالات", Head, new[] {
                new object[] { "356789104512345", "iPhone 15 Pro 256GB", "مورد الأمل", "2026-11-02", "2026-12-01", "أحمد محمد", "01001234567", "1042", 12, "" },
                new object[] { "SN-88A1-20931", "سماعة JBL Tune 520", "شركة النور", "2026-11-20", "", "", "", "", 6, "لسه في المخزن" } });
        }

        // ---------- helpers ----------
        static DateTime Cairo() { return Carriers.Cairo(DateTime.UtcNow); }
        static string Day(DateTime d) { return d.ToString("d/M/yyyy", CultureInfo.InvariantCulture); }
        static string Iso(DateTime? d) { return d.HasValue ? d.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : ""; }
        static string Local(string p) { return string.IsNullOrEmpty(p) ? "" : p.StartsWith("20") && p.Length == 12 ? "0" + p.Substring(2) : "+" + p; }
        static string T(string s, int n) { s = Regex.Replace((s ?? "").Trim(), @"\s+", " "); return s.Length > n ? s.Substring(0, n) : s; }
        static object N(string s) { return string.IsNullOrEmpty(s) ? (object)DBNull.Value : s; }
        static string Cut(string s, int n) { return s == null ? null : (s.Length > n ? s.Substring(0, n) : s); }
        static DateTime? Date(string raw, out string bad)
        {
            bad = null; var t = ShopifyAdmin.ToLatinDigits(raw ?? "").Trim();
            if (t.Length == 0) return null;
            DateTime d;
            if (DateTime.TryParseExact(t, new[] { "yyyy-MM-dd", "yyyy/MM/dd", "d/M/yyyy", "d-M-yyyy", "d.M.yyyy", "yyyy-M-d" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out d) && d.Year >= 2000 && d <= DateTime.UtcNow.AddDays(2)) return d.Date;
            bad = "date"; return null;
        }

        // ---------- api/serials.ashx ----------
        public class Handler : IHttpHandler
        {
            public bool IsReusable { get { return true; } }
            public void ProcessRequest(HttpContext ctx)
            {
                var req = ctx.Request; var res = ctx.Response;
                if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
                try
                {
                    using (var c = Db.Open())
                    {
                        var s = Me.Require(ctx, c);
                        if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                        int page; int.TryParse(req.QueryString["page"], out page);
                        string f = req.QueryString["f"] ?? "all", q = req.QueryString["q"] ?? "";
                        if (req.HttpMethod == "GET")
                        {
                            if (req.QueryString["export"] == "1" || req.QueryString["template"] == "1")
                            {
                                if (!Web.Allow("serial-xls:" + s.Id, 30, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "نزّلت ملفات كتير، استنى شوية."); return; }
                                bool tpl = req.QueryString["template"] == "1";
                                var file = tpl ? Template() : Export(c, s.Id);
                                res.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                                res.AddHeader("Content-Disposition", "attachment; filename=\"" + (tpl ? "sellybot-serials-template" : "sellybot-serials") + ".xlsx\"");
                                res.AddHeader("X-Content-Type-Options", "nosniff");
                                res.BinaryWrite(file); return;
                            }
                            Web.Json(res, 200, Page(c, s.Id, page, f, q)); return;
                        }
                        if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                        if (!Web.Allow("serials:" + s.Id, 600, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "تعديلات كتير، استنى شوية."); return; }
                        string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
                        if (action == "import")
                        {
                            var file = req.Files.Count > 0 ? req.Files[0] : null;
                            if (file == null || file.ContentLength == 0) { Web.Error(res, 400, "no_file", "اختار ملف."); return; }
                            if (file.ContentLength > 5 * 1024 * 1024) { Web.Error(res, 400, "file_too_big", "الملف أكبر من 5 ميجا."); return; }
                            if (!Web.Allow("serial-import:" + s.Id, 15, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "رفعت ملفات كتير، استنى شوية."); return; }
                            string ext = Path.GetExtension(file.FileName ?? "").ToLowerInvariant();
                            if (ext == ".xls") { Web.Error(res, 400, "old_excel", "الملف ده Excel قديم (.xls). افتحه واحفظه .xlsx، أو CSV، وارفعه تاني."); return; }
                            if (ext != ".xlsx" && ext != ".csv") { Web.Error(res, 400, "bad_type", "ارفع ملف Excel (.xlsx) أو CSV."); return; }
                            var full = Storage.CheckRoom(c, 0); if (full != null) { Web.Error(res, 507, "storage_full", full); return; }
                            byte[] data; using (var ms = new MemoryStream()) { file.InputStream.CopyTo(ms); data = ms.ToArray(); }
                            var r = Import(c, s.Id, data, ext);
                            if (r.Error != null) { Web.Error(res, 400, "no_columns", r.Error); return; }
                            if (r.Added + r.Updated == 0) { Web.Error(res, 400, "nothing", r.Examples > 0 && r.Bad.Count == 0 ? "الملف فيه صفوف المثال بتاعة النموذج بس. امسحها واكتب قطعك مكانها." : r.Bad.Count > 0 ? "مفيش ولا صف اتحفظ. " + string.Join(" · ", r.Bad) : "الملف مفيهوش سيريالات."); return; }
                            var j = Page(c, s.Id, 1, "all", "");
                            j["import"] = new Dictionary<string, object> { { "rows", r.Rows }, { "added", r.Added }, { "updated", r.Updated }, { "skipped", r.Skipped }, { "bad", r.Bad } };
                            Web.Json(res, 200, j); return;
                        }
                        var b = Web.Body(req, 8000);
                        if (action == "save")
                        {
                            string why; var x = Clean(c, s.Id, b, out why);
                            if (x == null) { Web.Error(res, 400, "bad", why); return; }
                            long id = 0; object iv; if (b.TryGetValue("id", out iv) && iv != null) long.TryParse(Convert.ToString(iv, CultureInfo.InvariantCulture), out id);
                            var err = Save(c, s.Id, id, x);
                            if (err != null) { Web.Error(res, 400, "cant", err); return; }
                            Web.Json(res, 200, Page(c, s.Id, page, f, q)); return;
                        }
                        if (action == "delete")
                        {
                            var ids = new List<long>(); object v;
                            if (b.TryGetValue("ids", out v) && v is System.Collections.IEnumerable && !(v is string))
                                foreach (var o in (System.Collections.IEnumerable)v) { long l; if (long.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), out l)) ids.Add(l); }
                            ids = ids.Distinct().Take(200).ToList();
                            if (ids.Count == 0) { Web.Error(res, 400, "bad_request"); return; }
                            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.Serials WHERE StoreId=@s AND Id IN (" + string.Join(",", ids) + ")", "@s", s.Id)) cmd.ExecuteNonQuery();
                            Forget(s.Id);
                            Web.Json(res, 200, Page(c, s.Id, page, f, q)); return;
                        }
                        Web.Error(res, 404, "unknown_action");
                    }
                }
                catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
                catch (Exception ex) when (Storage.IsFull(ex)) { Log.Error(ex); Web.Error(res, 507, "storage_full", Storage.FullMessage); }
                catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
            }
        }
    }
}
