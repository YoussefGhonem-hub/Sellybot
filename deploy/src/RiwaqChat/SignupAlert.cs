// «أي حد يسجل، كلّمه في أول ساعة» (the ads person, 2026-12-27; the user chose a WhatsApp alert): every new account (the website's form,
// سيلّي's chat, the phone app, the WhatsApp sign-up: all go through AuthHandler.Create) sends the team one message at once, from
// Sellybot's own number to «رقم واتساب التنبيهات (الأدمن)» (WaBridge.ToAdmin): the name, a one-tap link to the number, where it came
// from. It waits a little first, so the ad's data (SellyAds.Registered, AdVisits.Claim) is already saved. AppSettings SignupAlert = "0"
// switches it off. Never a merchant's message: it goes to the team only, so it isn't in SellyPace's line.
using System;
using System.Data.SqlClient;
using System.Globalization;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class SignupAlert
    {
        // via: "web" (the dashboard / سيلّي's chat), "app" (the phone app), "wa" (Sellybot's WhatsApp), "zid" (made by itself when a new shop installs the app in Zid)
        public static void Fire(int storeId, string via)
        {
            try { HostingEnvironment.QueueBackgroundWorkItem(ct => Send(storeId, via)); }
            catch (Exception ex) { Log.Error(ex); }   // outside a hosted request (tests): nothing is sent
        }

        static async Task Send(int storeId, string via)
        {
            try
            {
                int wait; if (!int.TryParse(Web.Setting("SignupAlertWaitSec"), out wait) || wait < 0) wait = 30;   // the setting: tests only
                await Task.Delay(TimeSpan.FromSeconds(wait));
                string text;
                using (var c = Db.Open())
                {
                    if (Billing.Get(c, "SignupAlert") == "0") return;
                    text = Text(c, storeId, via);
                }
                if (text != null && !await WaBridge.ToAdmin(text, "sb-signup-alert-" + storeId)) Log.Error(new Exception("«حساب جديد» (store " + storeId + ") didn't go: no team number can send now"));
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        internal static string Text(SqlConnection c, int storeId, string via)
        {
            string name, phone, fbc, page;
            using (var cmd = Db.Cmd(c, "SELECT Name, OwnerPhone, AdFbc, AdPage FROM dbo.Stores WHERE Id=@s AND IsAdmin=0", "@s", storeId))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                name = (r["Name"] as string ?? "").Trim(); phone = r["OwnerPhone"] as string ?? "";
                fbc = r["AdFbc"] as string; page = r["AdPage"] as string;
            }
            string how = via == "app" ? "📱 الأبلكيشن" : via == "wa" ? "💬 واتساب Sellybot" : via == "zid" ? "🟣 تطبيق Zid" : "🌐 الموقع";
            string from = !string.IsNullOrEmpty(fbc) ? "إعلان فيسبوك أو إنستجرام" + (string.IsNullOrEmpty(page) ? "" : " (" + page + ")") : null;
            var t = "🎉 *حساب جديد على Sellybot:* «" + name + "»\n" +
                    "• رقمه: " + (phone.Length > 0 ? "+" + phone + "\n  كلّمه على الواتساب: https://wa.me/" + phone : "مكتبش رقم") + "\n" +
                    "• سجّل من: " + how + "\n" +
                    (from != null ? "• جاي من: " + from + "\n" : "") +
                    "• الساعة: " + Carriers.Cairo(DateTime.UtcNow).ToString("h:mm tt", CultureInfo.InvariantCulture).Replace("AM", "ص").Replace("PM", "م") + "\n\n" +
                    "كلّمه في أول ساعة وساعده يربط الواتساب. قايمة التجارب: لوحة الأدمن › 👥 التجار › 📞 تجارب محتاجة مكالمة.";
            return t;
        }
    }
}
