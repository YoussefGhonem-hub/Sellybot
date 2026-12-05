// «كوبونات الخصم» on Sellybot's plans (the user, 2026-11-29). The super admin makes a coupon in admin.html («🏷️ كوبونات الخصم»):
// the system makes up its code, the admin says how much it takes off (a fixed amount in EGP), and optionally how many times it can
// be used, until when, and whether one store can use it once only. An owner types the code in «باقتي» when asking for a plan
// (new, renewal, a lower plan later, or an upgrade): the request is priced with it (PlansHandler, dry first to show it) and the
// admin's request card says which code and how much it took off (PlanRequests.CouponCode / CouponEgp).
// A code counts as used by a request that's waiting or approved; a rejected or cancelled request gives it back. A plan sold
// «من غير خصومات» (Plans.NoDiscounts) takes none but the owner's «🎁 هدية الأبلكيشن» code (AppGift.cs, 2026-12-05). Never more than what the plan part costs (never below 0).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace RiwaqChat
{
    public static class PlanCoupons
    {
        const string Schema = @"
IF OBJECT_ID('dbo.PlanCoupons') IS NULL
BEGIN
  CREATE TABLE dbo.PlanCoupons(
    Id INT IDENTITY(1,1) PRIMARY KEY, Code NVARCHAR(20) NOT NULL, AmountEgp DECIMAL(12,2) NOT NULL,
    MaxUses INT NULL, OncePerStore BIT NOT NULL DEFAULT 1, Until DATETIME2 NULL, Active BIT NOT NULL DEFAULT 1,
    Note NVARCHAR(200) NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_PlanCoupons_Code ON dbo.PlanCoupons(Code);
END
IF COL_LENGTH('dbo.PlanRequests', 'CouponId') IS NULL ALTER TABLE dbo.PlanRequests ADD CouponId INT NULL, CouponCode NVARCHAR(20) NULL, CouponEgp DECIMAL(12,2) NULL;
-- a code for one owner only (AppGift.cs «🎁 هدية الأبلكيشن»): StoreId = the owner's main store, Source = 'app', SourceInfo = the phone and app version
IF COL_LENGTH('dbo.PlanCoupons', 'StoreId') IS NULL ALTER TABLE dbo.PlanCoupons ADD StoreId INT NULL, Source NVARCHAR(20) NULL, SourceInfo NVARCHAR(60) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_PlanCoupons_App' AND object_id = OBJECT_ID('dbo.PlanCoupons'))
  EXEC(N'CREATE UNIQUE INDEX UX_PlanCoupons_App ON dbo.PlanCoupons(StoreId) WHERE Source = N''app''');
-- the request card says the code was the app's gift, from which phone and since when
IF COL_LENGTH('dbo.PlanRequests', 'CouponApp') IS NULL ALTER TABLE dbo.PlanRequests ADD CouponApp NVARCHAR(60) NULL, CouponAppAt DATETIME2 NULL;";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public class Coupon { public int Id, Used; public string Code, Note, Source, SourceInfo; public decimal Amount; public int? MaxUses, StoreId; public bool OncePerStore, Active; public DateTime? Until; public DateTime CreatedAt; }

        // requests that hold a use: waiting for the admin, or approved
        const string Holding = "Status IN ('pending','approved')";
        const string Letters = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";   // no 0/O, 1/I/L: easy to read out and type

        // as typed: Arabic digits -> 0-9, upper case, spaces and dashes out
        public static string Norm(string v)
        {
            var sb = new StringBuilder();
            foreach (var ch in v ?? "")
            {
                char x = ch >= '٠' && ch <= '٩' ? (char)('0' + (ch - '٠')) : ch >= '۰' && ch <= '۹' ? (char)('0' + (ch - '۰')) : char.ToUpperInvariant(ch);
                if ((x >= 'A' && x <= 'Z') || (x >= '0' && x <= '9')) sb.Append(x);
            }
            return sb.Length > 20 ? sb.ToString(0, 20) : sb.ToString();
        }

        static Coupon Read(SqlDataReader r)
        {
            return new Coupon
            {
                Id = (int)r["Id"], Code = (string)r["Code"], Amount = (decimal)r["AmountEgp"], MaxUses = r["MaxUses"] as int?, OncePerStore = (bool)r["OncePerStore"],
                Until = r["Until"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["Until"], DateTimeKind.Utc), Active = (bool)r["Active"],
                Note = r["Note"] as string, CreatedAt = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc), Used = (int)r["Used"],
                StoreId = r["StoreId"] as int?, Source = r["Source"] as string, SourceInfo = r["SourceInfo"] as string
            };
        }
        internal static Coupon ReadRow(SqlDataReader r) { return Read(r); }
        internal const string SelectAll = Select;
        const string Select = "SELECT k.*, (SELECT COUNT(*) FROM dbo.PlanRequests q WHERE q.CouponId=k.Id AND q." + Holding + ") AS Used FROM dbo.PlanCoupons k";

        // the coupon this store may use now, or null with the reason in the owner's words
        public static Coupon Check(SqlConnection c, int storeId, string typed, out string why)
        {
            why = null; string code = Norm(typed);
            Coupon k = null;
            if (code.Length >= 4)
                using (var cmd = Db.Cmd(c, Select + " WHERE k.Code=@c", "@c", code))
                using (var r = cmd.ExecuteReader()) if (r.Read()) k = Read(r);
            if (k == null || !k.Active) { why = "الكوبون ده مش موجود أو اتوقف. اتأكد إنك كاتبه صح."; return null; }
            // one owner's own code (AppGift.cs): only their stores (the main one or a second one) can use it
            if (k.StoreId.HasValue && k.StoreId.Value != AppGift.Root(c, storeId)) { why = "الكود ده خاص بحساب تاني، ومش بيتطبق على متجرك."; return null; }
            if (k.Until.HasValue && k.Until.Value <= DateTime.UtcNow) { why = k.Source == AppGift.Source ? "كود هدية الأبلكيشن ده انتهى." : "الكوبون ده انتهى."; return null; }
            if (k.MaxUses.HasValue && k.Used >= k.MaxUses.Value)
            { why = k.Source == AppGift.Source ? "كود هدية الأبلكيشن بيتستخدم مرة واحدة بس، واستخدمته قبل كده." : "الكوبون ده اتستخدم كل المرات المتاحة ليه."; return null; }
            if (k.OncePerStore)
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.PlanRequests WHERE CouponId=@k AND StoreId=@s AND " + Holding, "@k", k.Id, "@s", storeId))
                    if ((int)cmd.ExecuteScalar() > 0) { why = "استخدمت الكوبون ده قبل كده، وهو بيتستخدم مرة واحدة بس لكل متجر."; return null; }
            return k;
        }

        public static Dictionary<string, object> Json(Coupon k)
        {
            return new Dictionary<string, object> {
                { "id", k.Id }, { "code", k.Code }, { "amount", k.Amount }, { "maxUses", k.MaxUses.HasValue ? (object)k.MaxUses.Value : null }, { "used", k.Used },
                { "oncePerStore", k.OncePerStore }, { "until", k.Until.HasValue ? k.Until.Value.ToString("o") : "" }, { "active", k.Active }, { "note", k.Note ?? "" },
                { "at", k.CreatedAt.ToString("o") }, { "expired", k.Until.HasValue && k.Until.Value <= DateTime.UtcNow } };
        }

        // ---------- the super admin's part (SuperAdminHandler: coupons, coupon-make, coupon-active) ----------
        public static object List(SqlConnection c)
        {
            var l = new List<Dictionary<string, object>>();
            // the admin's own coupons; the owners' personal ones (the app's gift) have their own card (AppGift.cs)
            using (var cmd = Db.Cmd(c, Select + " WHERE k.StoreId IS NULL ORDER BY k.Id DESC"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) l.Add(Json(Read(r)));
            return new Dictionary<string, object> { { "coupons", l } };
        }

        public static void Make(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            decimal amount;
            if (!decimal.TryParse(Norm2(Web.Str(b, "amount", 20)), NumberStyles.Number, CultureInfo.InvariantCulture, out amount) || amount < 1 || amount > 100000)
            { Web.Error(res, 400, "bad_amount", "اكتب قيمة الخصم بالجنيه (رقم من 1 لـ 100,000)."); return; }
            amount = Math.Round(amount, 2);
            int? max = Web.Int(b, "maxUses"); if (max.HasValue && max.Value <= 0) max = null;
            if (max.HasValue && max.Value > 100000) { Web.Error(res, 400, "bad_max", "عدد المرات كبير أوي."); return; }
            int? days = Web.Int(b, "days"); if (days.HasValue && days.Value <= 0) days = null;
            if (days.HasValue && days.Value > 3650) { Web.Error(res, 400, "bad_days", "المدة كبيرة أوي (أقصاها 10 سنين)."); return; }
            object once; bool oncePerStore = !b.TryGetValue("oncePerStore", out once) || !(once is bool) || (bool)once;
            string note = (Web.Str(b, "note", 200) ?? "").Trim();
            for (int i = 0; i < 6; i++)
            {
                string code = "SB" + Random(6);
                try
                {
                    using (var cmd = Db.Cmd(c, "INSERT INTO dbo.PlanCoupons(Code, AmountEgp, MaxUses, OncePerStore, Until, Note) OUTPUT INSERTED.Id VALUES(@c, @a, @m, @o, @u, @n)",
                        "@c", code, "@a", amount, "@m", max.HasValue ? (object)max.Value : DBNull.Value, "@o", oncePerStore,
                        "@u", days.HasValue ? (object)DateTime.UtcNow.AddDays(days.Value) : DBNull.Value, "@n", note.Length == 0 ? (object)DBNull.Value : note))
                        cmd.ExecuteScalar();
                    var l = (Dictionary<string, object>)List(c); l["made"] = code;
                    Web.Json(res, 200, l); return;
                }
                catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // the same code by chance: another one
            }
            Web.Error(res, 500, "server_error");
        }

        public static void SetActive(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            object on; bool active = b.TryGetValue("active", out on) && on is bool && (bool)on;
            int n; using (var cmd = Db.Cmd(c, "UPDATE dbo.PlanCoupons SET Active=@a WHERE Id=@i AND StoreId IS NULL", "@a", active, "@i", Web.Int(b, "id") ?? 0)) n = cmd.ExecuteNonQuery();
            if (n == 0) { Web.Error(res, 404, "not_found", "الكوبون ده مش موجود."); return; }
            Web.Json(res, 200, List(c));
        }

        internal static string NewCode() { return "SB" + Random(6); }
        static string Random(int n)
        {
            var bytes = new byte[n]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(bytes);
            var sb = new StringBuilder(); foreach (var x in bytes) sb.Append(Letters[x % Letters.Length]); return sb.ToString();
        }
        static string Norm2(string v)   // a typed amount: Arabic digits and separators
        {
            var sb = new StringBuilder();
            foreach (var ch in v ?? "") { if (ch >= '٠' && ch <= '٩') sb.Append((char)('0' + (ch - '٠'))); else if (ch == '٫') sb.Append('.'); else if (ch != ',' && ch != '٬' && ch != ' ') sb.Append(ch); }
            return sb.ToString();
        }
    }
}
