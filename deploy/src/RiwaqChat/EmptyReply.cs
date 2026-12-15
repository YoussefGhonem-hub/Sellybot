// An answer that came back with no words. It used to send «رسالتك ماوصلتنيش كويس، ممكن تكتبهالي تاني؟», which blamed the customer's message
// and told nobody (2026-12-15, a dentist's patient wrote his name to finish a booking and got that). Now:
//   • ChatHandler asks Claude once more with Again, on any round and on every channel;
//   • still nothing: the customer hears that the problem is ours and that the team will answer, and the owner really is told, the way
//     call_owner tells him (Handoff.cs) or, when that is off, in the app / 🔔 and from Sellybot's WhatsApp (like NoData.cs);
//   • where nobody can be told (the site's chat, سيلّي, the owner trying his own bot) the customer is only asked to send it again;
//   • why it was empty (the rounds, the tools, Claude's stop reason) is kept: WaTrace's Detail and App_Data/empty-replies.log.
using System;
using System.Data.SqlClient;
using System.Threading.Tasks;

namespace RiwaqChat
{
    public static class EmptyReply
    {
        public const string Again = "[ملاحظة من النظام، مش من الزبون: ردك اللي فات طلع فاضي. اكتب دلوقتي رد قصير وواضح على آخر رسالة من الزبون. ماتقولش إن حاجة اتسجّلت أو اتأكدت إلا لو أداة رجّعت كده، وماتذكرش الملاحظة دي.]";
        public const string Ask = "معلش، حصلت مشكلة عندي وأنا بكتب الرد 🙏 ممكن تبعت رسالتك تاني؟";
        const string Told = "معلش، حصلت مشكلة عندي وأنا بكتب الرد 🙏 بلّغت فريق المتجر وهيردوا عليك هنا في أقرب وقت.";
        const string Reason = "المساعد ماعرفش يرد";
        const int OwnerWaHours = 6;

        public static void Note(StoreInfo s, string channel, string why)
        {
            Log.Note("empty-replies.log", (s == null ? "-" : s.Id.ToString()) + "\t" + channel + "\t" + why);
        }

        // what the customer gets. channel: wa | fb | ig | tg; preview = what the customer wrote last
        public static async Task<string> Text(StoreInfo s, string channel, string chatKey, int line, string preview, string why)
        {
            Note(s, channel, why);
            try { return await Tell(s, channel, chatKey, line, (preview ?? "").Trim()) ? (ShopBooking.IsClinicStore(s.Id) ? ShopBooking.Words(Told) : Told) : Ask; }
            catch (Exception ex) { Log.Error(ex); return Ask; }
        }

        static async Task<bool> Tell(StoreInfo s, string channel, string chatKey, int line, string preview)
        {
            if (s == null || s.Slug == SiteBot.Slug) return false;
            var said = StoreEvents.Cut(preview, 200); bool clinic = ShopBooking.IsClinicStore(s.Id), handoff;
            using (var c = Db.Open())
            {
                if (channel == "wa" && NoData.Ours(c, s, chatKey)) return false;
                handoff = channel == "wa" && WaChat.Digits(chatKey) != null && Handoff.On(c, s);   // the other channels don't know the customer's number
            }
            if (handoff && await Handoff.Tell(s.Id, channel, chatKey, Reason, "آخر رسالة منه: «" + said + "». افتح المحادثة ورد عليه بنفسك.", line)) return true;

            string chan = channel == "wa" ? Inbox.WaChan(line) : channel;
            string where = channel == "wa" ? "الواتساب" : channel == "fb" ? "المسنجر" : channel == "ig" ? "الإنستجرام" : "تيليجرام";
            string title = "🙋 زبون مستني ردك (على " + where + ")", body = "المساعد ماعرفش يرد على الرسالة دي، فقال للزبون إنك هترد عليه بنفسك: «";
            using (var c = Db.Open())
            {
                Inbox.Flag(c, s.Id, chan, chatKey);
                StoreEvents.Add(c, s.Id, "handoff", clinic ? ShopBooking.Words(title) : title, (clinic ? ShopBooking.Words(body) : body) + said + "».",
                    Inbox.On(c, s) ? StoreEvents.ChatRoute(chan, chatKey) : "/m/home", "empty-" + chan + "-" + chatKey + "-" + DateTime.UtcNow.ToString("yyyyMMddHH"));
            }
            if (!string.IsNullOrEmpty(s.OwnerPhone) && Web.Allow("empty-wa:" + s.Id, 1, TimeSpan.FromHours(OwnerWaHours)))
            {
                var head = "🙋 زبون مستني ردك على " + where + " عند";
                NoData.Queue(s.Id, s.OwnerPhone, (clinic ? ShopBooking.Words(head) : head) + " «" + (s.Name ?? "").Trim() + "»:\n«" + said + "»\n\nالمساعد ماعرفش يرد عليه، فقاله إنكم هتردوا عليه بنفسكم. رد عليه انت دلوقتي.", "sb-empty-");
            }
            return true;
        }
    }
}
