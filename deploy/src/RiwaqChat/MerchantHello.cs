// «رسايل الترحيب بعد الربط» (the user, 2026-12-01): when a merchant links an account or starts their «متجري» store, Sellybot's own
// WhatsApp number sends them one message: well done, what works now, the next step. Like the sign-up welcome (MerchantReach.Welcome),
// each kind is sent once per store, ever (MerchantHellos), and the admin switches each one off or rewrites it in «الإعدادات»
// (web: admin-growth.js hellos; app: settings/hellos). It never holds or breaks the link itself: it runs in the background.
//   wa       the store's WhatsApp number linked (the phone scanned the code)
//   shopify  Shopify linked (the catalogue came in)
//   eo       EasyOrders linked (by key, or the EasyOrders app)
//   fb / ig  the Facebook Page / the Instagram account linked
//   tg       the store's Telegram bot linked
//   shop     the merchant opened «متجري» for the first time (their store was made)
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class MerchantHello
    {
        public class Kind { public string Key, Icon, Title, When, Text; }

        const string Tail = "\n\nأي سؤال ابعتهولنا هنا 👋";
        public static readonly Kind[] Kinds =
        {
            new Kind { Key = "wa", Icon = "💬", Title = "ربط رقم الواتساب", When = "أول ما موبايل المتجر يمسح الكود ويتربط (ولو المتجر لسه مالوش داتا، بيتزوّد سطر «⚠️ المساعد لسه مايعرفش حاجة عن متجرك» وإزاي يبعت ملفاته)",
                Text = "مبروك يا {المتجر} 🎉 رقم واتساب متجرك اتربط بـ Sellybot، والمساعد بقى بيرد على زباينك عليه 24 ساعة.\n\n" +
                       "عشان ردوده تبقى صح:\n1️⃣ اتأكد إن بيانات متجرك كاملة (المنتجات والأسعار والشحن والاستبدال):\nhttps://sellybot.online/dashboard.html#data\n" +
                       "2️⃣ ابعت لرقم متجرك رسالة من موبايل تاني وشوف بيرد إزاي.\n\nولو رديت بنفسك على زبون من الموبايل، المساعد بيسيبلك المحادثة دي." + Tail },
            new Kind { Key = "shopify", Icon = "🛍️", Title = "ربط Shopify", When = "أول ما متجره على Shopify يتربط ومنتجاته تتسحب",
                Text = "مبروك يا {المتجر} 🎉 متجرك على Shopify اتربط بـ Sellybot، والمنتجات والأسعار وصلت للمساعد وبتتحدّث لوحدها.\n\n" +
                       "الخطوة الجاية: خلي المساعد يوصل لزباينك. حط الشات على متجرك:\nhttps://sellybot.online/dashboard.html#install\nأو اربط رقم واتساب متجرك:\nhttps://sellybot.online/dashboard.html#wa" + Tail },
            new Kind { Key = "eo", Icon = "🧾", Title = "ربط EasyOrders", When = "أول ما متجره على EasyOrders يتربط",
                Text = "مبروك يا {المتجر} 🎉 متجرك على EasyOrders اتربط بـ Sellybot، والمنتجات والأسعار بتوصل للمساعد لوحدها.\n\n" +
                       "الخطوة الجاية: خلي المساعد يوصل لزباينك. حط الشات على متجرك:\nhttps://sellybot.online/dashboard.html#install\nأو اربط رقم واتساب متجرك:\nhttps://sellybot.online/dashboard.html#wa" + Tail },
            new Kind { Key = "woo", Icon = "🟣", Title = "ربط WooCommerce", When = "أول ما متجره على WooCommerce يتربط",
                Text = "مبروك يا {المتجر} 🎉 متجرك على WooCommerce اتربط بـ Sellybot، والمنتجات والأسعار وأسعار الشحن بتوصل للمساعد لوحدها.\n\n" +
                       "الخطوة الجاية: خلي المساعد يوصل لزباينك. حط الشات على متجرك:\nhttps://sellybot.online/dashboard.html#woocommerce/chat\nأو اربط رقم واتساب متجرك:\nhttps://sellybot.online/dashboard.html#wa" + Tail },
            new Kind { Key = "fb", Icon = "📘", Title = "ربط صفحة الفيسبوك", When = "أول ما صفحته على فيسبوك تتربط (ولو المتجر لسه مالوش داتا، بيتزوّد سطر «⚠️ المساعد لسه مايعرفش حاجة عن متجرك» وإزاي يبعت ملفاته)",
                Text = "مبروك يا {المتجر} 🎉 صفحة الفيسبوك بتاعتك اتربطت بـ Sellybot، والمساعد بقى بيرد على رسايل المسنجر 24 ساعة.\n\n" +
                       "جرّب: ابعت رسالة لصفحتك من حساب تاني وشوف الرد.\nوكل ما بيانات متجرك تبقى كاملة، ردوده بتبقى أحسن:\nhttps://sellybot.online/dashboard.html#data" + Tail },
            new Kind { Key = "ig", Icon = "📸", Title = "ربط الإنستجرام", When = "أول ما حسابه على إنستجرام يتربط (ولو المتجر لسه مالوش داتا، بيتزوّد سطر «⚠️ المساعد لسه مايعرفش حاجة عن متجرك» وإزاي يبعت ملفاته)",
                Text = "مبروك يا {المتجر} 🎉 حساب الإنستجرام بتاعك اتربط بـ Sellybot، والمساعد بقى بيرد على الدايركت 24 ساعة.\n\n" +
                       "جرّب: ابعت رسالة لحسابك من حساب تاني وشوف الرد.\nوكل ما بيانات متجرك تبقى كاملة، ردوده بتبقى أحسن:\nhttps://sellybot.online/dashboard.html#data" + Tail },
            new Kind { Key = "tg", Icon = "✈️", Title = "ربط بوت تيليجرام", When = "أول ما بوت متجره على تيليجرام يشتغل (ولو المتجر لسه مالوش داتا، بيتزوّد سطر «⚠️ المساعد لسه مايعرفش حاجة عن متجرك» وإزاي يبعت ملفاته)",
                Text = "مبروك يا {المتجر} 🎉 بوت تيليجرام بتاع متجرك اشتغل، والمساعد بيرد على اللي بيكلّمه 24 ساعة.\n\n" +
                       "الخطوة الجاية: ابعت لينك البوت لزباينك وحطه على صفحاتك. اللينك موجود هنا:\nhttps://sellybot.online/dashboard.html#telegram" + Tail },
            new Kind { Key = "shop", Icon = "🏪", Title = "متجر جديد على «متجري»", When = "أول ما يفتح «متجري» ويتعمله متجر",
                Text = "أهلًا بيك في «متجري» يا {المتجر} 🎉 متجرك الأونلاين اتعمل، ودي الخطوات عشان يفتح للزباين:\n\n" +
                       "1️⃣ ضيف منتجاتك بالصور والأسعار\n2️⃣ اختار شكل المتجر، واظبط الشحن والدفع\n3️⃣ ابعته للمراجعة، وأول ما نوافق بيفتح: أول 3 أيام ببلاش، ولو مشترك في أي باقة أول شهر ببلاش\n\n" +
                       "ابدأ من هنا:\nhttps://sellybot.online/dashboard.html#shop" + Tail },
        };

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"
IF OBJECT_ID('dbo.MerchantHellos') IS NULL
  CREATE TABLE dbo.MerchantHellos(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Kind VARCHAR(10) NOT NULL,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), Note NVARCHAR(300) NULL, PRIMARY KEY (StoreId, Kind));", c)) cmd.ExecuteNonQuery();
        }

        static Kind Of(string k) { return Kinds.FirstOrDefault(x => x.Key == k); }
        public static bool On(SqlConnection c, string k) { return (Billing.Get(c, "Hello_" + k + "_On") ?? "1") != "0"; }
        static string Text(SqlConnection c, Kind k) { var t = Billing.Get(c, "Hello_" + k.Key + "_Text"); return string.IsNullOrWhiteSpace(t) ? k.Text : t; }

        public static string Body(SqlConnection c, Kind k, string storeName)
        {
            var support = Billing.WaNumber(Billing.WhatsApp(c));
            return Text(c, k).Replace("{المتجر}", (storeName ?? "").Trim()).Replace("{الاسم}", (storeName ?? "").Trim())
                .Replace("{الدعم}", string.IsNullOrEmpty(support) ? "https://sellybot.online" : "https://wa.me/" + support).Trim();
        }

        // a channel linked while the assistant knows nothing yet (the CRO review: «بيرد 24 ساعة» with no data): one more line, after the
        // admin's text, saying so, and that a file sent back here is added at once (OwnerFiles.cs)
        static string NoData(SqlConnection c, StoreInfo st, string kind)
        {
            if (kind != "wa" && kind != "fb" && kind != "ig" && kind != "tg") return "";
            if (!string.IsNullOrEmpty(st.ShopifyDomain) || !string.IsNullOrEmpty(st.EoKey)) return "";
            using (var cmd = Db.Cmd(c, "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.KnowledgeItems WHERE StoreId=@s) OR EXISTS (SELECT 1 FROM dbo.Shops WHERE StoreId=@s AND Status='live') THEN 1 ELSE 0 END", "@s", st.Id))
                if (Convert.ToInt32(cmd.ExecuteScalar()) == 1) return "";
            return "\n\n⚠️ بس المساعد لسه مايعرفش حاجة عن متجرك، فمش هيعرف يقول لزباينك أسعار ولا منتجات. ابعتلي هنا ملف أسعارك أو منتجاتك (Excel أو PDF أو Word) وهيتضاف على طول، أو ضيفها من «🎓 علّم مساعدك»:\nhttps://sellybot.online/dashboard.html#data";
        }

        // the first channel's hello says the trial's days start now, and until when (FreeTrial.Clock); a later channel's doesn't
        static string Clock(SqlConnection c, StoreInfo st, string kind)
        {
            if (kind != "wa" && kind != "fb" && kind != "ig" && kind != "tg") return "";
            if (!Billing.OnTrial(st) || !st.TrialClockAt.HasValue || st.TrialEndsAt.HasValue || st.TrialClockAt.Value < DateTime.UtcNow.AddMinutes(-15)) return "";
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.MerchantHellos WHERE StoreId=@s AND Kind IN ('wa', 'fb', 'ig', 'tg')", "@s", st.Id))
                if ((int)cmd.ExecuteScalar() > 1) return "";
            int days = Billing.TrialDays(c, DateTime.SpecifyKind(st.CreatedAt, DateTimeKind.Utc));
            return "\n\n⏱️ تجربتك المجانية (" + (days == 1 ? "يوم" : days == 2 ? "يومين" : days + " أيام") + ") ابتدت تتعد من دلوقتي، لحد " + PlanTell.Day(Billing.TrialEnds(c, st)) + ".";
        }

        // the link happened: the message goes in the background (a few seconds later, after the page's own answer)
        public static void Fire(int storeId, string kind)
        {
            // the first channel link starts the free trial's days (FreeTrial.Clock, 2026-12-27), whatever happens to the message
            if (kind == "wa" || kind == "fb" || kind == "ig" || kind == "tg")
                try { using (var c = Db.Open()) FreeTrial.Clock(c, storeId); } catch (Exception ex) { Log.Error(ex); }
            if (Of(kind) == null || !Web.Allow("hello:" + storeId + ":" + kind, 1, TimeSpan.FromMinutes(10))) return;
            try { HostingEnvironment.QueueBackgroundWorkItem(ct => Send(storeId, kind)); }
            catch (Exception ex) { Log.Error(ex); }   // outside a hosted request (tests): nothing is sent
        }

        static async Task Send(int storeId, string kind)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3));
                using (var c = Db.Open())
                {
                    var k = Of(kind);
                    if (!On(c, kind)) return;
                    var st = Db.StoreById(c, storeId);
                    if (st == null || st.IsAdmin || st.ParentId.HasValue || st.Slug == SiteBot.Slug || string.IsNullOrEmpty(st.OwnerPhone)) return;
                    // once per store and kind, ever: the claim comes before the send
                    try { using (var cmd = Db.Cmd(c, "INSERT INTO dbo.MerchantHellos(StoreId, Kind) VALUES(@s, @k)", "@s", storeId, "@k", kind)) cmd.ExecuteNonQuery(); }
                    catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return; }
                    var site = Db.StoreBySlug(c, SiteBot.Slug);
                    var phone = Offers.Norm(st.OwnerPhone);
                    string why = site == null ? "متجر Sellybot نفسه مش موجود" : phone == null ? "الرقم مش مظبوط" : null;
                    if (why == null && WaOptOut.Has(c, site.Id, phone)) why = "الرقم ده بعت «وقف» لرقم Sellybot";
                    if (why == null) why = await WaNotify.ToCustomer(c, site, phone, Body(c, k, st.Name) + NoData(c, st, kind) + Clock(c, st, kind), "sb-hello-" + kind + "-" + storeId);
                    if (why != null)
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.MerchantHellos SET Note=@n WHERE StoreId=@s AND Kind=@k", "@n", why.Length > 300 ? why.Substring(0, 300) : why, "@s", storeId, "@k", kind)) cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- the admin: GET hellos / POST hellos {k, on} | {k, text} | {k, reset:true} ----------
        public static Dictionary<string, object> Json(SqlConnection c)
        {
            var counts = new Dictionary<string, int[]>();
            using (var cmd = Db.Cmd(c, "SELECT Kind, COUNT(*), SUM(CASE WHEN Note IS NOT NULL THEN 1 ELSE 0 END) FROM dbo.MerchantHellos GROUP BY Kind"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) counts[r.GetString(0)] = new[] { r.GetInt32(1), r.IsDBNull(2) ? 0 : r.GetInt32(2) };
            var s = Db.StoreBySlug(c, SiteBot.Slug);
            return new Dictionary<string, object>
            {
                { "kinds", Kinds.Select(k =>
                {
                    int[] n; counts.TryGetValue(k.Key, out n); n = n ?? new[] { 0, 0 };
                    var own = Billing.Get(c, "Hello_" + k.Key + "_Text");
                    return new Dictionary<string, object> { { "k", k.Key }, { "icon", k.Icon }, { "title", k.Title }, { "when", k.When }, { "on", On(c, k.Key) },
                        { "text", Text(c, k) }, { "mine", !string.IsNullOrWhiteSpace(own) }, { "preview", Body(c, k, "متجر تجربة") }, { "sent", n[0] - n[1] }, { "failed", n[1] } };
                }).ToList() },
                { "cant", s == null ? "متجر Sellybot نفسه لسه ماتعملش." : WaNotify.CantSend(c, s) ?? "" },
            };
        }

        public static void Save(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var k = Of(Web.Str(b, "k", 20) ?? "");
            if (k == null) { Web.Error(res, 400, "bad_kind", "الرسالة دي مش موجودة."); return; }
            object v;
            if (b.TryGetValue("reset", out v) && v is bool && (bool)v) Billing.Set(c, "Hello_" + k.Key + "_Text", "");
            if (b.TryGetValue("on", out v) && v is bool) Billing.Set(c, "Hello_" + k.Key + "_On", (bool)v ? "1" : "0");
            if (b.ContainsKey("text"))
            {
                var t = (Web.Str(b, "text", 1600) ?? "").Trim();
                if (t.Length < 5) { Web.Error(res, 400, "no_text", "اكتب نص الرسالة."); return; }
                if (t.Length > 1500) { Web.Error(res, 400, "long_text", "النص طويل، خليه 1500 حرف بالكتير."); return; }
                Billing.Set(c, "Hello_" + k.Key + "_Text", t == k.Text ? "" : t);
            }
            Web.Json(res, 200, Json(c));
        }
    }
}
