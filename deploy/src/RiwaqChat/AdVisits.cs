// The ads' page for clinics, beauty centres and service businesses (site/services.html, the ads person's brief, 2026-12-16). Two things:
//
// 1. What kind of business the account is: Stores.BizType = clinic / beauty / services, from dashboard.html?signup=1&type=…, from the visit below,
//    or set by the admin. NULL = a shop, as always. It goes to Meta as content_category with CompleteRegistration, StartTrial and Subscribe
//    (SellyAds.cs), puts «ارفع خدماتك وأسعارك» first and leaves the shop systems and couriers out (PlanGate.Hidden), and gives a clinic's
//    assistant its fixed medical rules (Rules / CommentRules).
//    Four kinds of shop have their own page (site/shops.html, the user, 2026-12-17): restaurant / fashion / accessories / supplements. They are told to Meta
//    the same way and stay shops in everything else (StoreInfo.Biz is null for them, StoreInfo.Cat has the kind); a supplements shop's and a restaurant's
//    assistant get their fixed safety rules.
//
// 2. The visit behind a tap on that page's WhatsApp button. The message says «كود SB-48213»; the page makes the code and posts it here as the
//    visitor taps (nothing is kept about a visitor who doesn't tap), with the cookies, IP and browser Meta needs. The same code arriving on
//    Sellybot's own WhatsApp number ties it to that number (Seen), so an account made with it later, on WhatsApp, the app or by the admin,
//    takes the visit by itself (Claim); the admin can also type the code on the store's page (Admin). Kept 90 days.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Text.RegularExpressions;
using System.Web;

namespace RiwaqChat
{
    public static class AdVisits
    {
        const string Site = "https://sellybot.online/";
        const int KeepDays = 90;
        static readonly Regex CodeRx = new Regex(@"(?<![A-Za-z0-9])SB\s?-\s?(\d{5})(?!\d)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"IF COL_LENGTH('dbo.Stores', 'BizType') IS NULL ALTER TABLE dbo.Stores ADD BizType NVARCHAR(12) NULL, AdVisit INT NULL;
IF OBJECT_ID('dbo.AdVisits') IS NULL
  CREATE TABLE dbo.AdVisits(Code INT NOT NULL PRIMARY KEY, Kind NVARCHAR(12) NOT NULL, Ip NVARCHAR(60) NULL, Ua NVARCHAR(500) NULL, Fbp NVARCHAR(80) NULL, Fbc NVARCHAR(600) NULL,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), ChatKey NVARCHAR(100) NULL, StoreId INT NULL);
DELETE FROM dbo.AdVisits WHERE At < DATEADD(DAY, -90, SYSUTCDATETIME());", c)) cmd.ExecuteNonQuery();
        }

        static readonly string[] Services = { "clinic", "beauty", "services" }, ShopKinds = { "restaurant", "fashion", "accessories", "supplements" };
        /// one of the seven, or null
        public static string Kind(string v) { v = (v ?? "").Trim().ToLowerInvariant(); return Array.IndexOf(Services, v) >= 0 || Array.IndexOf(ShopKinds, v) >= 0 ? v : null; }
        public static string ReadAny(IDataRecord r) { try { return Kind(r["BizType"] as string); } catch (IndexOutOfRangeException) { return null; } }
        /// clinic / beauty / services only: null for every shop
        public static string Read(IDataRecord r) { var k = ReadAny(r); return Array.IndexOf(Services, k) >= 0 ? k : null; }
        static string Of(SqlConnection c, int storeId) { using (var cmd = Db.Cmd(c, "SELECT BizType FROM dbo.Stores WHERE Id=@s", "@s", storeId)) return Kind(cmd.ExecuteScalar() as string); }
        /// Meta's content_category in an event's data: only for an account whose kind is known
        public static void Category(SqlConnection c, int storeId, Dictionary<string, object> data) { var k = Of(c, storeId); if (k != null) data["content_category"] = k; }
        public static void SetKind(SqlConnection c, int storeId, string kind)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET BizType=@k, DataVersion=DataVersion+1 WHERE Id=@s", "@k", (object)Kind(kind) ?? DBNull.Value, "@s", storeId)) cmd.ExecuteNonQuery();
        }

        static int Code(string text) { var m = CodeRx.Match(text ?? ""); return m.Success ? int.Parse(m.Groups[1].Value) : 0; }

        // POST plans.ashx?action=visit {code: "SB-48213", type}: the WhatsApp button was tapped. The first visitor with a code keeps it.
        public static void Tap(HttpContext ctx, SqlConnection c, HttpResponse res)
        {
            var req = ctx.Request;
            if (!Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
            var b = Web.Body(req, 400);
            int code = Code(Web.Str(b, "code", 16)); string kind = Kind(Web.Str(b, "type", 12));
            if (code < 10000 || kind == null) { Web.Error(res, 400, "bad_request"); return; }
            if (Web.Allow("visit:" + Web.Ip(req), 12, TimeSpan.FromMinutes(10)))
            {
                string ip, ua, fbp, fbc; SellyAds.Who(req, out ip, out ua, out fbp, out fbc);
                // a second tap fills in only what the first one didn't have yet (Meta's script writes _fbp a moment after the page opens)
                using (var cmd = Db.Cmd(c, @"MERGE dbo.AdVisits WITH (HOLDLOCK) AS t USING (SELECT @c AS Code) AS x ON t.Code=x.Code
  WHEN MATCHED AND t.StoreId IS NULL AND ISNULL(t.Ip, '')=ISNULL(@ip, '') AND ISNULL(t.Ua, '')=ISNULL(@ua, '') THEN UPDATE SET Fbp=COALESCE(t.Fbp, @p), Fbc=COALESCE(t.Fbc, @f)
  WHEN NOT MATCHED THEN INSERT (Code, Kind, Ip, Ua, Fbp, Fbc) VALUES (@c, @k, @ip, @ua, @p, @f);",
                    "@c", code, "@k", kind, "@ip", (object)ip ?? DBNull.Value, "@ua", (object)ua ?? DBNull.Value, "@p", (object)fbp ?? DBNull.Value, "@f", (object)fbc ?? DBNull.Value)) cmd.ExecuteNonQuery();
            }
            res.StatusCode = 204;
        }

        // a message on Sellybot's own WhatsApp number: «… كود SB-48213» ties the visit to the number writing (the first one to send it)
        public static void Seen(SqlConnection c, string chatKey, string text)
        {
            int code = Code(text); if (code == 0 || string.IsNullOrEmpty(chatKey)) return;
            try
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.AdVisits SET ChatKey=@k WHERE Code=@c AND ChatKey IS NULL AND StoreId IS NULL", "@k", chatKey.Length > 100 ? chatKey.Substring(0, 100) : chatKey, "@c", code)) cmd.ExecuteNonQuery();
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // a new account (any way it was made) whose owner's number, or WhatsApp chat, sent a code before: the visit is theirs
        public static void Claim(SqlConnection c, int storeId, string phoneOrChat)
        {
            if (string.IsNullOrEmpty(phoneOrChat)) return;
            try
            {
                object o; using (var cmd = Db.Cmd(c, "SELECT TOP 1 Code FROM dbo.AdVisits WHERE ChatKey=@k AND StoreId IS NULL AND At > DATEADD(DAY, -90, SYSUTCDATETIME()) ORDER BY At DESC", "@k", phoneOrChat)) o = cmd.ExecuteScalar();
                if (o is int) Attach(c, storeId, (int)o);
            }
            catch (Exception ex) { Log.Error(ex); }   // never holds the sign-up
        }

        // the visit's data on the store, filling only what it doesn't have; false = no such visit, or another store's
        static bool Attach(SqlConnection c, int storeId, int code)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.AdVisits SET StoreId=@s WHERE Code=@c AND (StoreId IS NULL OR StoreId=@s)", "@s", storeId, "@c", code)) if (cmd.ExecuteNonQuery() == 0) return false;
            using (var cmd = Db.Cmd(c, @"UPDATE s SET AdVisit=v.Code, BizType=COALESCE(s.BizType, v.Kind), DataVersion=s.DataVersion+1, AdUrl=COALESCE(s.AdUrl, @u + CASE WHEN v.Kind IN ('restaurant','fashion','accessories','supplements') THEN 'shops.html' ELSE 'services.html' END),
    AdPage=COALESCE(s.AdPage, CASE WHEN v.Kind IN ('restaurant','fashion','accessories','supplements') THEN 'shops' ELSE 'services' END),
    AdIp=COALESCE(NULLIF(s.AdIp, ''), v.Ip, ''), AdUa=CASE WHEN ISNULL(s.AdIp, '')='' THEN COALESCE(v.Ua, s.AdUa) ELSE COALESCE(s.AdUa, v.Ua) END, AdFbp=COALESCE(s.AdFbp, v.Fbp), AdFbc=COALESCE(s.AdFbc, v.Fbc)
  FROM dbo.Stores s JOIN dbo.AdVisits v ON v.Code=@c WHERE s.Id=@s", "@u", Site, "@c", code, "@s", storeId)) cmd.ExecuteNonQuery();
            return true;
        }

        // سيلّي's chat opened on services.html (the ads person, 2026-12-21: the live chat there like the home page's): the visitor is most likely a
        // clinic, a beauty centre or a services business, not a shop. Only what the page itself says works (its FAQ).
        public static string ChatHint(Uri page)
        {
            if (page == null || !page.AbsolutePath.Equals("/services.html", StringComparison.OrdinalIgnoreCase)) return null;
            var m = Regex.Match(page.Query, @"[?&]t=(clinic|beauty|services)(&|$)"); string t = m.Success ? m.Groups[1].Value : "services";
            string who = t == "clinic" ? "عيادة" : t == "beauty" ? "سنتر تجميل" : "بيزنس خدمات", where = t == "clinic" ? "العيادات" : t == "beauty" ? "مراكز التجميل" : "الخدمات";
            string his = t == "clinic" ? "عيادتك" : t == "beauty" ? "السنتر بتاعك" : "شغلك";
            return "مهم، وده أولى من أي كلام عام عن Sellybot فوق: الزائر ده فاتح الشات من صفحة إعلان Sellybot لـ" + where + "، يعني غالبًا صاحب " + who + "، مش تاجر بيبيع منتجات. "
                + "كل ردودك ليه تبقى عن " + his + " هو: المساعد بيرد على رسايل صفحته وكومنتاتها والواتساب، بأسعاره ومواعيده وعنوانه هو، 24 ساعة، وبيجاوب أسئلة زي «الكشف بكام؟» و«فين العنوان؟» و«شغالين امتى؟». "
                + "ماتعرضش عليه متجر أونلاين، ولا ربط Shopify أو EasyOrders أو WooCommerce، ولا منتجات أو أوردرات أو شحن أو عروض للزباين، إلا لو هو اللي سأل عنهم. وقول «" + his + "» أو «حسابك»، مش «متجرك». "
                + (t == "clinic" ? "ولو سأل عن الحجز: المساعد بيقول المواعيد والأسعار ومش بيأكد حجز من نفسه، ولو عايز حجز أونلاين فيه صفحة حجز باسم عيادته، المريض بيختار منها الدكتور والميعاد."
                                 : "ولو سأل عن الحجز: المساعد بيقول المواعيد والأسعار ومش بيأكد حجز من نفسه.");
        }

        // ---------- the admin, on the store's page: {storeId, kind: ""|one of the seven} or {storeId, code: "SB-48213"} ----------
        public static void Json(SqlConnection c, int storeId, Dictionary<string, object> store)
        {
            using (var cmd = Db.Cmd(c, "SELECT BizType, AdVisit FROM dbo.Stores WHERE Id=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                if (r.Read()) { store["biz"] = Kind(r[0] as string) ?? ""; store["adVisit"] = r[1] is int ? "SB-" + r[1] : ""; }
        }
        public static void Admin(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "storeId"); var s = id.HasValue ? Db.StoreById(c, id.Value) : null;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            if (b.ContainsKey("kind"))
            {
                var k = (Web.Str(b, "kind", 12) ?? "").Trim();
                if (k.Length > 0 && Kind(k) == null) { Web.Error(res, 400, "bad_kind", "نوع النشاط مش معروف."); return; }
                SetKind(c, s.Id, k);
            }
            else
            {
                var raw = (Web.Str(b, "code", 20) ?? "").Trim(); int code = Code(raw); if (code == 0 && Regex.IsMatch(raw, @"^\d{5}$")) code = int.Parse(raw);
                if (code == 0) { Web.Error(res, 400, "bad_code", "الكود بيبقى زي SB-48213. انسخه من رسالة العميل على الواتساب."); return; }
                if (!Attach(c, s.Id, code)) { Web.Error(res, 404, "no_visit", "الكود ده مش مسجّل عندنا، أو متسجّل على حساب تاني. راجعه من رسالة العميل (الأكواد بتتحفظ " + KeepDays + " يوم)."); return; }
            }
            var d = new Dictionary<string, object> { { "ok", true } }; Json(c, s.Id, d); Web.Json(res, 200, d);
        }

        // ---------- a clinic's fixed rules: not the owner's text, so they can't be deleted by mistake ----------
        static bool Clinic(StoreInfo s) { return s != null && (s.Biz == "clinic" || ShopBooking.IsClinicStore(s.Id)); }
        public static string Rules(StoreInfo s)
        {
            if (s == null) return "";
            if (s.Cat == "supplements") return "\n\nقواعد ثابتة لأن المتجر ده بيبيع مكملات غذائية (أهم من أي تعليمات تانية):\n" +
                "- قول المكتوب في بيانات المنتج بس: المكونات والحصة والسعرات وطريقة الاستخدام. ماتقترحش جرعة من عندك ولا تزوّدها، وماتقترحش تركيبة لحد بعينه.\n" +
                "- أي سؤال عن مرض أو ضغط أو سكر أو قلب أو كلى أو كبد أو حساسية، أو دوا بياخده، أو حمل أو رضاعة، أو سن تحت 18: قول إن ده سؤال للدكتور وإنك مش هتقدر تنصحه فيه، وماتشجّعوش يشتري قبل ما يسأله.\n" +
                "- ماتوعدش بنتيجة (وزن، عضل، تخسيس، مدة)، وماتقولش إن المنتج بيعالج حاجة، وماتعلّقش على شكل جسم حد.\n" +
                "- ماتقولش «أصلي» ولا «مرخّص» ولا «معتمد» إلا لو مكتوبة في بيانات المتجر.\n" +
                "- لو حد سأل على هرمونات أو منشطات أو ستيرويد، قول إنها مش عندنا وماتتكلمش عن استخدامها.\n" +
                "- لو حد قال إنه تعب بعد ما خد منتج (ألم في الصدر، صعوبة تنفس، تورّم، إغماء)، قوله قبل أي كلام تاني يوقفه ويتصل بالإسعاف 123 أو يروح أقرب طوارئ.";
            if (s.Cat == "restaurant") return "\n\nقاعدة ثابتة لأن ده نشاط أكل (أهم من أي تعليمات تانية): لو الزبون قال إن عنده حساسية أو مرض من أكل معين، قول المكونات المكتوبة بس، وقوله يتأكد من المطعم نفسه قبل ما يطلب. ماتقولش إن صنف «آمن» أو «خالي من» حاجة إلا لو مكتوبة.";
            if (s.Biz == null && !Clinic(s)) return "";
            if (!Clinic(s)) return "\n\nالنشاط ده " + (s.Biz == "beauty" ? "سنتر تجميل" : "بيقدّم خدمات") + ": اتكلم عن خدمات وأسعار ومواعيد، وماتقولش «متجر» ولا «أوردر» ولا «شحن» إلا لو مكتوبين في بياناته. ماتأكدش ميعاد ولا حجز من نفسك من غير أداة أكّدته: قول الأسعار والمواعيد المكتوبة، ووجّهه يأكد بطريقة التواصل المكتوبة.";
            return "\n\nقواعد ثابتة لأن ده نشاط طبي (أهم من أي تعليمات تانية):\n" +
                "- قول «العيادة» و«حضرتك»، وماتقولش «متجر» ولا «أوردر» ولا «زبون».\n" +
                "- ماتشخّصش، وماترشّحش علاج ولا دوا ولا جرعة، وماتقيّمش صورة ولا تحليل ولا أشعة. رد على الأسعار والمواعيد والعنوان والخدمات المكتوبة بس، وأي سؤال طبي قول إن الدكتور هو اللي يجاوبه في الكشف.\n" +
                "- في أي حالة طارئة (ألم في الصدر، صعوبة تنفس، نزيف شديد، إغماء، تورّم في الوش أو الزور، علامات جلطة، تسمم، أو كلام عن إيذاء نفسه) قوله فورًا، وقبل أي كلام تاني، يتصل بالعيادة أو بالإسعاف 123 أو يروح أقرب طوارئ.\n" +
                "- ماتأكدش حجز ولا ميعاد من نفسك من غير أداة أكّدته.\n" +
                "- بيانات أي مريض ماتتقالش لحد غيره.";
        }
        public static string CommentRules(StoreInfo s)
        {
            return !Clinic(s) ? "" : "\n- دي عيادة والكومنت قدام الناس كلها: ماتتكلمش عن حالة المريض ولا أعراضه ولا علاجه، ولا تعيد اللي كتبه عنها، ولا تسأله عنها هنا. قوله يكمّل في رسالة خاصة للصفحة. ولو الكلام عن حالة طارئة، رد بسطر واحد: يتصل بالعيادة أو بالإسعاف 123 فورًا.";
        }
    }
}
