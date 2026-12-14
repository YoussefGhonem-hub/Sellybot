// «📲 ابعت ملفاتك على الواتساب» proves the account (the user, 2026-12-15: «مش هينفع البوت يطلب ارسال الملفات واصلا محصلش تسجيل دخول
// للتاجر»). A merchant signed up with his Egyptian number under the UAE code (+971 1553…), pressed the dashboard's WhatsApp button from
// his real number (+20 1553…), and سيلّي told him «ابعت الملفات هنا» though the number belonged to no account.
//
// Now the button's message carries «كود حسابي: <store>-<6 letters>», signed with AuthSecret for the day (today's or yesterday's), so
// only someone signed in to that account has it. Read here in code, before سيلّي:
//   - a right code from a number that isn't on the account: the number is added to it (dbo.OwnerPhones, Via 'dash'), then «ابعت ملفاتك»
//   - a right code from the account's own number: «ابعت ملفاتك» straight away
//   - an old or wrong one: press the button again
// The button's message without a code (an old link), from a number with no account: never «ابعت الملفات»; it asks for the registered
// number (WaVerify: a code to it) or the button again.
using System;
using System.Linq;
using System.Data.SqlClient;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RiwaqChat
{
    public static class WaFilesLink
    {
        const string Abc = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";   // no 0/O, 1/I/L
        public const string Ask = "عايز أبعت ملفات لمساعد متجري";
        static readonly Regex CodeRx = new Regex(@"كود\s*حسابي\s*[:：]?\s*(\d{1,9})\s*-\s*([A-Za-z0-9]{6})");
        static readonly Regex AskRx = new Regex(@"^\s*عايز\s+[أا]بعت\s+ملفات\s+لمساعد\s+متجري");

        // the button's whole message (dashboard + app): me.filesText
        public static string Text(StoreInfo s) { return Ask + " «" + (s.Name ?? "") + "»\nكود حسابي: " + Code(s.Id, DateTime.UtcNow); }

        internal static string Code(int storeId, DateTime day)
        {
            var key = Encoding.UTF8.GetBytes("files-link|" + Web.Setting("AuthSecret"));
            byte[] h; using (var m = new HMACSHA256(key)) h = m.ComputeHash(Encoding.UTF8.GetBytes(storeId + "|" + day.ToString("yyyy-MM-dd")));
            var sb = new StringBuilder(storeId + "-");
            for (int i = 0; i < 6; i++) sb.Append(Abc[h[i] % Abc.Length]);
            return sb.ToString();
        }
        static bool Right(int storeId, string sig)
        {
            sig = sig.ToUpperInvariant();
            foreach (var d in new[] { DateTime.UtcNow, DateTime.UtcNow.AddDays(-1) })
            {
                string want = Code(storeId, d); want = want.Substring(want.IndexOf('-') + 1);
                int x = 0; for (int i = 0; i < 6; i++) x |= want[i] ^ sig[i];
                if (x == 0) return true;
            }
            return false;
        }

        public const string FilesSay = "ابعت ملفاتك هنا 👌 PDF أو Word أو Excel أو CSV أو TXT، لحد 10 ميجا للملف، وتقدر تبعت كذا ملف ورا بعض. أول ما توصل هسألك تحب أعمل بيها إيه.";

        // Sellybot's own number, before سيلّي: true = answered here
        public static bool Intercept(SqlConnection c, StoreInfo site, string chatKey, string chat, string text, int line)
        {
            if (site == null || site.Slug != SiteBot.Slug || string.IsNullOrWhiteSpace(text) || text.Length > 400) return false;
            string phone = Regex.IsMatch(chatKey ?? "", @"^\d{8,15}$") ? chatKey : null;   // a hidden number (@lid): سيلّي and WaVerify as before
            var m = CodeRx.Match(ShopifyAdmin.ToLatinDigits(text));
            string say, trace;
            if (m.Success)
            {
                if (phone == null) return false;
                if (!Web.Allow("wa-fl:" + site.Id + ":" + chatKey, 8, TimeSpan.FromHours(1)))
                { say = "جرّبت كتير في ساعة 🙏 استنى شوية وابعت الرسالة تاني من زرار «📲 ابعت ملفاتك على الواتساب» في لوحتك."; trace = "كتير في ساعة"; }
                else
                {
                    int sid; var st = int.TryParse(m.Groups[1].Value, out sid) && Right(sid, m.Groups[2].Value) ? Db.StoreById(c, sid) : null;
                    if (st == null)
                    {
                        say = "الكود ده قديم أو مش مظبوط 🙏 افتح لوحتك ← «🎓 علّم مساعدك» ← «📲 ابعت ملفاتك على الواتساب»، وابعت الرسالة اللي هتطلع زي ما هي من غير ما تغيّر فيها.";
                        trace = "كود حساب قديم أو غلط";
                    }
                    else if (OwnerFiles.StoresOf(c, site.Id, phone).Any(x => x.Id == st.Id))
                    { say = "أهلًا بيك 👋 حساب *«" + st.Name + "»*\n" + FilesSay; trace = "رقمه على الحساب «" + st.Name + "»"; }
                    else
                    {
                        using (var cmd = Db.Cmd(c, "IF NOT EXISTS (SELECT 1 FROM dbo.OwnerPhones WHERE StoreId=@s AND Phone=@p) INSERT INTO dbo.OwnerPhones(StoreId, Phone, Via) VALUES(@s, @p, 'dash')", "@s", st.Id, "@p", phone)) cmd.ExecuteNonQuery();
                        say = "✅ تمام، رقمك ده اتربط بحساب *«" + st.Name + "»* (الحساب متسجّل برقم " + WaTicket.Ltr(WaVerify.Mask(st.OwnerPhone)) + ").\n" + FilesSay;
                        trace = "رقم " + WaVerify.Mask(phone) + " اتضاف لحساب «" + st.Name + "» بكود اللوحة";
                    }
                }
            }
            else if (AskRx.IsMatch(text) && phone != null && OwnerFiles.StoresOf(c, site.Id, phone).Count == 0)
            {
                // the old button (no code), from a number with no account: who he is first, never «ابعت الملفات»
                WaVerify.Start(c, site.Id, chatKey, line, phone);
                say = "الرقم ده مش مربوط بحساب في Sellybot لسه 🙏 فمش هقدر أستلم ملفات عليه قبل ما أعرف حسابك.\n\n" +
                      "أسهل طريقة: ادخل لوحتك ← «🎓 علّم مساعدك» ← «📲 ابعت ملفاتك على الواتساب»، وابعت الرسالة اللي هتطلع زي ما هي (فيها كود حسابك)، والرقم ده يتربط على طول.\n\n" +
                      "أو ابعتلي هنا *الرقم اللي حسابك مسجّل بيه* (أو *إيميل الحساب*)، وهبعت كود تأكيد على الرقم المسجّل.";
                trace = "طلب يبعت ملفات من رقم مالوش حساب";
            }
            else return false;

            WaTrace.Add(c, site.Id, line, chatKey, null, "📲 ملفات من اللوحة", "sb_files_link", trace);
            WaSignup.Send(site.Id, chatKey, chat, line, say, "sb-fl-" + DateTime.UtcNow.Ticks);
            return true;
        }
    }
}
