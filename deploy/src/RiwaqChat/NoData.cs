// «اربط الأول، والمنتجات بعدها» (the ads person, 2026-12-07: «الإعداد بعد التسجيل صعب»; the user picked: one clear step after sign-up,
// link the page or number first, send the products next): a channel can now be linked before the assistant knows anything about the
// store. Until it does, it never answers from nothing (no made-up prices or products) on WhatsApp, Messenger, Instagram or Telegram:
//   • the customer gets one polite line that the store will answer them itself (Text), once per chat a day; anything more they write
//     that day waits for the owner;
//   • the owner gets «🙋 زبون مستني ردك» in the app and the dashboard's 🔔 (the "handoff" kind, once per chat a day), and a WhatsApp
//     from Sellybot's own number (once every 6 hours) asking for the products file, which goes in as soon as it's sent back there
//     (OwnerFiles.cs).
// Page comments get no answer at all while it knows nothing (MetaComments.cs). The chat on the store's link and the owner's own
// website still answer as before: that's where the owner tries the assistant.
// «Knows something» = anything in «🎓 علّم مساعدك», «متجري» open, a Shopify / EasyOrders / WooCommerce store linked, or the
// assistant's own instructions long enough to hold the store's details.
using System;
using System.Data.SqlClient;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class NoData
    {
        const int OwnerWaHours = 6, InstructionsChars = 200;

        public static bool Empty(SqlConnection c, StoreInfo s)
        {
            if (s == null || s.IsAdmin || s.ParentId.HasValue || s.Slug == SiteBot.Slug) return false;
            if (!string.IsNullOrEmpty(s.ShopifyDomain) || EasyOrders.Connected(s) || WooCommerce.Connected(s) || Zid.Connected(s) || Salla.Connected(s)) return false;
            if ((s.Instructions ?? "").Trim().Length >= InstructionsChars) return false;
            using (var cmd = Db.Cmd(c, "SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.KnowledgeItems WHERE StoreId=@s) OR EXISTS (SELECT 1 FROM dbo.Shops WHERE StoreId=@s AND Status='live') THEN 0 ELSE 1 END", "@s", s.Id))
                return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
        }

        // Our own numbers aren't customers (the user, 2026-12-09, after writing to a merchant from Sellybot's number: «استبعد رقمي»):
        // Sellybot's contact WhatsApp, the transfers number, سيلّي's linked number, and the owner himself trying his own bot.
        // They still get the polite line; only the owner's «زبون كتب لمتجرك» / «🙋 زبون مستني ردك» is skipped.
        public static bool Ours(SqlConnection c, StoreInfo s, string chatKey)
        {
            var d = WaChat.Digits(chatKey); if (d == null) return false;
            Func<string, bool> same = x => { var p = WaChat.Phone(x); return p != null && p == d; };
            try
            {
                if (same(s.OwnerPhone) || same(Billing.Get(c, "WhatsApp")) || same(Billing.Get(c, "PayNumber"))) return true;
                var me = Db.StoreBySlug(c, SiteBot.Slug); return me != null && same(me.WaNumber);
            }
            catch (Exception ex) { Log.Error(ex); return false; }
        }

        // what the customer is told (the same words every time: a chat that has it today gets nothing more)
        public static string Text(StoreInfo s)
        {
            var name = (s.Name ?? "").Trim();
            return "أهلاً بيك" + (name.Length > 0 ? " في " + name : "") + " 👋\nوصلتنا رسالتك، وهنرد عليك بنفسنا في أقرب وقت 🙏";
        }

        // the owner: the chat in the app / 🔔 (once per chat a day), and Sellybot's WhatsApp (once every 6 hours, in the background)
        // chan = the inbox channel (Inbox.WaChan(line), fb, ig, tg); where = «الواتساب» / «المسنجر» ...; preview = what the customer wrote
        public static void Tell(SqlConnection c, StoreInfo s, string chan, string chat, string where, string preview)
        {
            try
            {
                StoreEvents.Add(c, s.Id, "handoff", "🙋 زبون مستني ردك (على " + where + ")",
                    "المساعد لسه مايعرفش منتجاتك، فقال للزبون إنك هترد عليه بنفسك: «" + StoreEvents.Cut(preview, 200) + "». رد عليه، وابعت منتجاتك للمساعد من «علّم مساعدك».",
                    Inbox.On(c, s) ? StoreEvents.ChatRoute(chan, chat) : "/m/home", "nodata-" + chan + "-" + chat + "-" + DateTime.UtcNow.ToString("yyyyMMdd"));
            }
            catch (Exception ex) { Log.Error(ex); }
            if (string.IsNullOrEmpty(s.OwnerPhone) || !Web.Allow("nodata-wa:" + s.Id, 1, TimeSpan.FromHours(OwnerWaHours))) return;
            Queue(s.Id, s.OwnerPhone, OwnerText(s.Name, where, StoreEvents.Cut(preview, 200)), "sb-nodata-");
        }

        // a WhatsApp to the owner from Sellybot's own number, in the background (also EmptyReply.cs)
        internal static void Queue(int storeId, string phone, string text, string idem)
        {
            try { HostingEnvironment.QueueBackgroundWorkItem(ct => ToOwner(storeId, phone, text, idem)); }
            catch (Exception ex) { Log.Error(ex); }   // outside a hosted request (tests): nothing is sent
        }

        public static string OwnerText(string storeName, string where, string said)
        {
            return "👋 زبون كتب لمتجرك «" + (storeName ?? "").Trim() + "» على " + where + ":\n«" + said + "»\n\n" +
                "المساعد لسه مايعرفش منتجاتك، فرحّب بيه وقاله إنكم هتردوا عليه بنفسكم. رد عليه انت دلوقتي.\n\n" +
                "📎 وعشان المساعد يرد هو على زباينك بعد كده: ابعتلي هنا ملف منتجاتك وأسعارك (Excel أو PDF أو Word)، وأنا أعلّمهوله على طول.";
        }

        static async System.Threading.Tasks.Task ToOwner(int storeId, string ownerPhone, string text, string idem)
        {
            try
            {
                using (var c = Db.Open())
                {
                    var site = Db.StoreBySlug(c, SiteBot.Slug); var phone = Offers.Norm(ownerPhone);
                    if (site == null || phone == null || WaOptOut.Has(c, site.Id, phone)) return;
                    await WaNotify.ToCustomer(c, site, phone, text, idem + storeId + "-" + DateTime.UtcNow.ToString("yyyyMMddHH"));
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }
    }
}
