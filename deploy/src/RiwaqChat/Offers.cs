// «ابعت عرض» (2026-11-23, the user, every plan): the store owner writes an offer (text, and a picture if they want) and it goes from
// the store's WhatsApp number to its customers, one number at a time. Dashboard tab «📣 ابعت عرض», api/offers.ashx.
//
// Who it can go to (the owner ticks any of them; a number is sent to once even when it's in several):
//   wa       everyone who has written to the store's WhatsApp (BcContacts.WaLastAt, kept from their first message on)
//   wa30     the same, in the last 30 days only
//   restock  customers who asked «بلّغني لما يرجع» (RestockWaits)
//   orders   customers whose orders went through Sellybot: order confirmation (Shopify / EasyOrders), the delivery-day message,
//            orders made in the chat, abandoned carts that were bought in the end, and the store's orders in «زبايني» (Crm.cs)
//   list     the owner's own list (BcContacts.Added): numbers typed or uploaded from Excel / CSV (the owner confirms these people
//            agreed to hear from the store), and Messenger / Instagram customers who gave their number when the assistant asked
//            (Stores.BcAsk: once per customer, «تحب يوصلك جديدنا وعروضنا على الواتساب؟» with Meta's phone-number button)
//   c-…      a group from «زبايني» (Crm.cs): first order, best customers, bought and gone, left a cart, asked and didn't buy, waiting
//            for a product. Only who they are is decided there; the rest is the same (never the ones who keep returning orders)
//   tg       (2026-11-23) everyone who wrote to the store's Telegram bot or pressed Start (TgContacts), sent from the bot itself:
//            first in the offer, about one a second (no WhatsApp number to protect there), no daily cap; «وقف» or /stop ends
//            them, and a customer who blocked the bot is skipped until they write to it again
// Never to a number that sent «وقف» (WaOptOuts) or to the store's own number.
//
// WhatsApp bans numbers that blast messages, and the store's number is its business. So: one offer at a time per store, in
// one message every 1-3 minutes (GapMin / GapMax below), a small number a day for a newly linked number that grows to BcDailyCap (100) over
// two weeks (DailyCap), who wrote to the store lately first and the uploaded list last (Pick), an offer that stops by itself when many
// answer «وقف» or many numbers aren't on WhatsApp (Guard), nothing at night (WaNotify.QuietUntil), the customer's
// first name when it's known ({الاسم}), and every message ends with how to stop them («وقف»), which Egypt's data protection law
// (151/2020) asks of direct marketing too. Each message is kept in the customer's WhatsApp chat, so the assistant knows the offer
// when they answer it, and Wapilot's echo of it is known as ours.
// The sending runs in the background jobs (Jobs.cs → SendDue), outside their lease: every slot and every number is claimed in the
// database, so two runs never send the same message, and the idempotency key per number makes a resend after a crash harmless.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;
using DocumentFormat.OpenXml.Packaging;
using X = DocumentFormat.OpenXml.Spreadsheet;

namespace RiwaqChat
{
    public static class Offers
    {
        public const string Feature = "broadcast";
        public const int MaxText = 900;            // + the «وقف» line stays under WhatsApp's 1024-character picture caption
        public const int MaxImage = 1500 * 1024;   // the dashboard shrinks the picture to 1600px first
        public const int MaxPerOffer = 20000, MaxList = 50000, MaxImportRows = 20000;
        // c-…: a group from «زبايني» (Crm.Groups, plan gate "crmgroups")
        public static readonly string[] Audiences = { "wa", "wa30", "restock", "orders", "list", "tg", "fb", "c-fresh", "c-vip", "c-lost", "c-cart", "c-look", "c-ask", "c-wait" };   // + "c-look:<section>" (Browse.cs, Crm.GroupOk)
        // «📘 ماسنجر» (MetaPull.cs): who wrote to the Page in the last FbHours; «sel»: the customers ticked in «زبايني» (keys: their
        // numbers, and "fb:<psid>" for Messenger), each on their own channel. Meta lets a Page send within 24 hours of the person's own
        // last message only (Messenger Platform policy): FbHours leaves an hour for the offer to go out, and the send checks again.
        public const string FbCh = "fb", Selected = "sel";
        public const int FbHours = 23;
        public static bool IsGroup(string a) { return a != null && a.StartsWith("c-"); }
        public const string Footer = "ولو رسايلنا مش مناسبة، كلمة «وقف» هنا بتوقفها.";

        // The pace (the user, 2026-12-16, after WhatsApp restricted Sellybot's own number at ~50 messages an hour): one message every random
        // BcGapMin-BcGapMax (60-180) seconds, and a day's limit by how long the number has been linked: BcDailyStart (30) on its first day,
        // growing every day to BcDailyCap (100) over BcRampDays (14). These numbers are ours, WhatsApp publishes none. Before it: batches of 5,
        // 250 a day. The admin changes them in «📱 أرقام التجار» ← «⚙️ سرعة الإرسال» (superadmin.ashx bc-pace).
        static int Num(SqlConnection c, string key, int min, int fallback) { int v; return int.TryParse(Billing.Get(c, key), out v) && v >= min ? v : fallback; }
        public static int GapMin(SqlConnection c) { return Num(c, "BcGapMin", 5, 60); }
        public static int GapMax(SqlConnection c) { int min = GapMin(c); return Num(c, "BcGapMax", min, Math.Max(min, 180)); }
        public static int DailyMax(SqlConnection c) { return Num(c, "BcDailyCap", 1, 100); }
        public static int DailyStart(SqlConnection c) { return Math.Min(DailyMax(c), Num(c, "BcDailyStart", 1, 30)); }
        public static int RampDays(SqlConnection c) { return Num(c, "BcRampDays", 0, 14); }
        static int CapOn(int day, int start, int max, int days) { return days <= 0 || day >= days ? max : start + (max - start) * Math.Max(0, day) / days; }

        // dbo.BcNumbers: since when this number has been linked to this store. Every linked number gets its row in the background jobs (SendDue),
        // or here when it's asked for first. PauseLost starts it over: a number that fell off in the middle of an offer is a new one again.
        static int DaysOf(SqlConnection c, StoreInfo s)
        {
            if (string.IsNullOrEmpty(s.WaNumber)) return 0;
            using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.BcNumbers WHERE StoreId=@s AND Phone=@p) INSERT INTO dbo.BcNumbers(StoreId, Phone) VALUES(@s, @p);
                SELECT DATEDIFF(HOUR, Since, SYSUTCDATETIME()) / 24 FROM dbo.BcNumbers WHERE StoreId=@s AND Phone=@p;", "@s", s.Id, "@p", s.WaNumber))
                try { return Convert.ToInt32(cmd.ExecuteScalar()); }
                catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return 0; }   // two at once: the other one saved it just now
        }
        static void NoteNumbers(SqlConnection c)
        {
            using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.BcNumbers(StoreId, Phone) SELECT s.Id, s.WaNumber FROM dbo.Stores s WITH (NOLOCK)
                WHERE s.WaNumber <> '' AND NOT EXISTS (SELECT 1 FROM dbo.BcNumbers n WHERE n.StoreId=s.Id AND n.Phone=s.WaNumber)")) cmd.ExecuteNonQuery();
        }
        public static int DailyCap(SqlConnection c, StoreInfo s) { return CapOn(DaysOf(c, s), DailyStart(c), DailyMax(c), RampDays(c)); }

        // the admin's numbers. batch / restMin / restMax are for phone apps from before 2026-12-16, which work out the time from them.
        public static Dictionary<string, object> Pace(SqlConnection c)
        {
            return new Dictionary<string, object> { { "daily", DailyMax(c) }, { "start", DailyStart(c) }, { "days", RampDays(c) }, { "gapMin", GapMin(c) }, { "gapMax", GapMax(c) },
                { "batch", 1 }, { "restMin", GapMin(c) }, { "restMax", GapMax(c) } };
        }
        // what a store's page shows: its own limit today (daily), where it's going (dailyMax), and the coming days' limits until then (ramp)
        public static Dictionary<string, object> Pace(SqlConnection c, StoreInfo s)
        {
            var d = Pace(c); int day = DaysOf(c, s), start = DailyStart(c), max = DailyMax(c), days = RampDays(c);
            var ramp = new List<int> { CapOn(day, start, max, days) };
            while (ramp[ramp.Count - 1] < max && ramp.Count < 100) ramp.Add(CapOn(day + ramp.Count, start, max, days));
            d["daily"] = ramp[0]; d["dailyMax"] = max; d["ramp"] = ramp;
            return d;
        }

        // GET (b == null): the pace; POST {daily, start, days, gapMin, gapMax}: the admin sets it for every store (not Sellybot's own number: SellyPace.cs)
        public static void PaceApi(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            if (b == null) { Web.Json(res, 200, Pace(c)); return; }
            var rules = new[]
            {
                Tuple.Create("gapMin", "BcGapMin", 20, 3600, "الفرق بين رسالة والتانية من 20 ثانية لـ 3600 ثانية (ساعة)."),
                Tuple.Create("gapMax", "BcGapMax", 20, 3600, "الفرق بين رسالة والتانية من 20 ثانية لـ 3600 ثانية (ساعة)."),
                Tuple.Create("start", "BcDailyStart", 5, 1000, "حد أول يوم للرقم الجديد من 5 لـ 1000 رسالة."),
                Tuple.Create("daily", "BcDailyCap", 20, 1000, "عدد الرسايل في اليوم من 20 لـ 1000."),
                Tuple.Create("days", "BcRampDays", 0, 90, "أيام الزيادة من 0 لـ 90 يوم."),
            };
            var vals = new Dictionary<string, int>();
            foreach (var r in rules)
            {
                var v = Web.Int(b, r.Item1);
                if (v == null || v < r.Item3 || v > r.Item4) { Web.Error(res, 400, "bad_" + r.Item1, r.Item5); return; }
                vals[r.Item1] = v.Value;
            }
            if (vals["gapMax"] < vals["gapMin"]) { Web.Error(res, 400, "bad_gap", "أكبر فرق لازم يكون أكبر من أصغر فرق أو قدّه."); return; }
            if (vals["daily"] < vals["start"]) { Web.Error(res, 400, "bad_start", "حد أول يوم لازم يكون أقل من أقصى عدد في اليوم أو قدّه."); return; }
            foreach (var r in rules) Billing.Set(c, r.Item2, vals[r.Item1].ToString(CultureInfo.InvariantCulture));
            Web.Json(res, 200, Pace(c));
        }

        // after one WhatsApp message of the offer (sent or failed): when the next may go
        static void After(SqlConnection c, int storeId, int bid, Random rnd, bool clearNote)
        {
            var own = Db.StoreById(c, storeId);
            // Sellybot's own number: one message every few minutes, inside its own daily limit (SellyPace.cs)
            var next = own != null && own.Slug == SiteBot.Slug ? SellyPace.AfterBroadcast(c, rnd) : DateTime.UtcNow.AddSeconds(rnd.Next(GapMin(c), GapMax(c) + 1));
            Set(c, bid, "NextAt=@t" + (clearNote ? ", Note=NULL" : ""), "@t", next);
        }

        // Customers who don't want it, or a list of dead numbers: what gets a number restricted. Looked at before each WhatsApp message, over what
        // went since the owner last pressed «كمّل» (Broadcasts.GuardAt): StopMin «وقف» that are StopPct% of the sent ones, or FailMin numbers it
        // didn't reach that are FailPct% of the tried ones. Returns why to stop, or null.
        const int StopMin = 3, StopPct = 5, FailMin = 5, FailPct = 20;
        static string Guard(SqlConnection c, int bid)
        {
            int tried, sent, stops, failed;
            using (var cmd = Db.Cmd(c, @"SELECT COUNT(*), ISNULL(SUM(CASE WHEN x.SentAt IS NOT NULL AND x.Status<>'failed' THEN 1 ELSE 0 END),0),
                    ISNULL(SUM(CASE WHEN x.StoppedAt IS NOT NULL THEN 1 ELSE 0 END),0), ISNULL(SUM(CASE WHEN x.Status='failed' THEN 1 ELSE 0 END),0)
                FROM dbo.BcSends x JOIN dbo.Broadcasts b ON b.Id=x.BroadcastId
                WHERE x.BroadcastId=@b AND x.Channel='wa' AND x.Status IN ('sent','delivered','failed') AND (b.GuardAt IS NULL OR x.ClaimedAt > b.GuardAt)", "@b", bid))
            using (var r = cmd.ExecuteReader()) { r.Read(); tried = r.GetInt32(0); sent = r.GetInt32(1); stops = r.GetInt32(2); failed = r.GetInt32(3); }
            const string then = " دوس «كمّل» لو عايز الباقي يتبعت، أو إلغي الباقي.";
            if (stops >= StopMin && stops * 100 >= sent * StopPct)
                return "🛑 وقّفنا العرض عشان رقمك يفضل في أمان: " + stops + " من " + sent + " وصلهم العرض بعتوا «وقف». راجع الرسالة واللي بتبعتلهم." + then;
            if (failed >= FailMin && failed * 100 >= tried * FailPct)
                return "🛑 وقّفنا العرض عشان رقمك يفضل في أمان: " + failed + " رقم من " + tried + " الرسالة ماوصلتهمش. راجع الأرقام اللي في قايمتك." + then;
            return null;
        }

        // The number was unlinked (or WhatsApp refused it) with an offer on its way: the offer stops there and goes on only when its owner says
        // so (the user, 2026-12-15: the offer itself may be why the number was unlinked, and it used to go on alone once linked again)
        public const string LostNote = "📵 الرقم اتفصل، فالإرسال وقف. مش هيكمّل لوحده: اربط الرقم، وبعدين دوس «كمّل» لو لسه عايز الباقي يتبعت.";
        public static void PauseLost(SqlConnection c, int storeId)
        {
            try
            {
                var ids = new List<int>();
                using (var cmd = Db.Cmd(c, @"UPDATE b SET Status='paused', Note=@n OUTPUT INSERTED.Id FROM dbo.Broadcasts b WHERE b.StoreId=@s AND b.Status='sending'
                    AND EXISTS (SELECT 1 FROM dbo.BcSends x WHERE x.BroadcastId=b.Id AND x.Channel='wa' AND x.Status IN ('waiting','sending'))", "@s", storeId, "@n", LostNote))
                using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(r.GetInt32(0));
                foreach (var id in ids) StoreEvents.OfferPaused(c, storeId, id);
                // it fell off while sending: once it's linked again it starts from a new number's limit (DailyCap)
                if (ids.Count > 0) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.BcNumbers WHERE StoreId=@s", "@s", storeId)) cmd.ExecuteNonQuery();
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- numbers ----------
        // A number as typed or as Excel kept it -> international digits ("01001234567", "1001234567" (Excel drops the 0),
        // "+20 100 123 4567", "00201001234567", "2.01001234567E+11") -> "201001234567"; null when it isn't a phone number
        public static string Norm(string raw)
        {
            var t = ShopifyAdmin.ToLatinDigits(raw ?? "").Trim();
            decimal sci;
            if (Regex.IsMatch(t, @"^\d(\.\d+)?[eE]\+?\d+$") && decimal.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out sci)) t = sci.ToString("0", CultureInfo.InvariantCulture);
            var d = Regex.Replace(t, @"\D", "");
            if (d.StartsWith("00")) d = d.Substring(2);
            if (d.Length == 10 && d[0] == '1' && "0125".IndexOf(d[1]) >= 0) d = "20" + d;   // an Egyptian mobile without its 0
            if (d.Length == 11 && d.StartsWith("01")) d = "2" + d;                          // 01001234567
            if (d.Length == 13 && d.StartsWith("2001")) d = "20" + d.Substring(3);          // +20 01001234567
            return d.Length >= 10 && d.Length <= 15 ? d : null;
        }

        static string Cut(string s, int n) { s = (s ?? "").Trim(); return s.Length == 0 ? null : (s.Length > n ? s.Substring(0, n) : s); }
        static string FirstName(string full)
        {
            var f = (full ?? "").Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            return f != null && f.Length >= 2 && f.Length <= 20 && f.Any(char.IsLetter) && !f.Any(char.IsDigit) ? f : null;
        }

        // Phone = the WhatsApp number, or (Ch "tg") the Telegram chat id
        public class Who { public string Phone, Name, Ch = "wa", Kind; public bool Listed; }   // Kind "c": in the admin's message, someone who wrote to Sellybot's number (not a merchant)

        // Everyone a store's WhatsApp customer wrote: kept for the «wa» audiences (WaMessages themselves are cleared after 60 days)
        public static void Seen(SqlConnection c, int storeId, string chatKey)
        {
            if (string.IsNullOrEmpty(chatKey) || chatKey.Length < 8 || chatKey.Length > 15 || !chatKey.All(char.IsDigit)) return;
            try
            {
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.BcContacts SET WaLastAt=SYSUTCDATETIME() WHERE StoreId=@s AND Phone=@p;
                    IF @@ROWCOUNT = 0 INSERT INTO dbo.BcContacts(StoreId, Phone, WaLastAt) VALUES(@s, @p, SYSUTCDATETIME());", "@s", storeId, "@p", chatKey))
                    cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // two messages at once: the other one saved it
            catch (Exception ex) { Log.Error(ex); }   // never lose a customer's message over this
        }

        static List<Who> Read(SqlConnection c, string sql, int storeId)
        {
            var list = new List<Who>();
            using (var cmd = Db.Cmd(c, sql, "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add(new Who { Phone = r[0] as string, Name = r.FieldCount > 1 ? r[1] as string : null });
            return list;
        }

        static List<Who> Audience(SqlConnection c, int storeId, string a)
        {
            switch (a)
            {
                case "wa": return Read(c, "SELECT Phone, Name FROM dbo.BcContacts WHERE StoreId=@s AND WaLastAt IS NOT NULL", storeId);
                case "wa30": return Read(c, "SELECT Phone, Name FROM dbo.BcContacts WHERE StoreId=@s AND WaLastAt > DATEADD(DAY,-30,SYSUTCDATETIME())", storeId);
                case "restock": return Read(c, "SELECT DISTINCT Phone, CAST(NULL AS NVARCHAR(100)) FROM dbo.RestockWaits WHERE StoreId=@s", storeId);
                case "list": return Read(c, "SELECT Phone, Name FROM dbo.BcContacts WHERE StoreId=@s AND Added IS NOT NULL", storeId);
                case "orders": return Read(c, @"
SELECT Phone, Customer FROM dbo.OrderConfirms WHERE StoreId=@s AND Phone IS NOT NULL
UNION ALL SELECT Phone, Customer FROM dbo.EoConfirms WHERE StoreId=@s AND Phone IS NOT NULL
UNION ALL SELECT Phone, Customer FROM dbo.WooConfirms WHERE StoreId=@s AND Phone IS NOT NULL
UNION ALL SELECT Phone, Customer FROM dbo.AppConfirms WHERE StoreId=@s AND Phone IS NOT NULL
UNION ALL SELECT Phone, Customer FROM dbo.DeliveryNotices WHERE StoreId=@s AND Phone IS NOT NULL
UNION ALL SELECT Phone, Name FROM dbo.ChatOrders WHERE StoreId=@s AND Status='placed' AND Phone IS NOT NULL
UNION ALL SELECT Phone, Customer FROM dbo.CartReminders WHERE StoreId=@s AND Status IN ('ordered','recovered') AND Phone IS NOT NULL
UNION ALL SELECT Phone, Customer FROM dbo.CrmOrders WHERE StoreId=@s AND Status <> 'cancelled' AND Phone IS NOT NULL", storeId);
                default: return IsGroup(a) ? Crm.Who(c, storeId, a.Substring(2)) : new List<Who>();
            }
        }

        static HashSet<string> OptOuts(SqlConnection c, int storeId)
        {
            var set = new HashSet<string>();
            using (var cmd = Db.Cmd(c, "SELECT Phone FROM dbo.WaOptOuts WHERE StoreId=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader()) while (r.Read()) set.Add((string)r[0]);
            return set;
        }

        // The numbers an offer to these audiences goes to: normalised, once each (with a name when any source has one), without
        // the ones who said «وقف» and the store's own number
        public static List<Who> Pick(SqlConnection c, StoreInfo s, IEnumerable<string> audiences, ICollection<string> keys = null)
        {
            var stop = OptOuts(c, s.Id);
            var map = new Dictionary<string, Who>();
            foreach (var a in audiences.Distinct())
            {
                if (a == "tg")
                {
                    // the store's bot's chats ("tg:<id>" keys never meet a phone number)
                    foreach (var w in TgAudience(c, s.Id)) if (!map.ContainsKey("tg:" + w.Phone)) map["tg:" + w.Phone] = w;
                    continue;
                }
                IEnumerable<Who> from;
                if (a == FbCh || a == Selected)
                {
                    // Messenger: in the 24 hours, not «وقف»; «sel»: only the ones ticked
                    var only = a == Selected ? new HashSet<string>((keys ?? new string[0]).Where(k => k.StartsWith("fb:")).Select(k => k.Substring(3))) : null;
                    if (only == null || only.Count > 0)
                        foreach (var w in FbAudience(c, s.Id, only)) if (!map.ContainsKey("fb:" + w.Phone)) map["fb:" + w.Phone] = w;
                    if (a == FbCh) continue;
                    // their numbers, with the names «زبايني» knows
                    var names = new Dictionary<string, string>();
                    foreach (var p in Crm.Load(c, s)) if (p.Psid == null && !string.IsNullOrWhiteSpace(p.Name)) names[p.Phone] = p.Name;
                    from = (keys ?? new string[0]).Where(k => !k.StartsWith("fb:")).Select(k => { var n = Norm(k); string nm; return new Who { Phone = k, Name = n != null && names.TryGetValue(n, out nm) ? nm : null }; });
                }
                else from = Audience(c, s.Id, a);
                foreach (var w in from)
                {
                    var p = Norm(w.Phone);
                    if (p == null || stop.Contains(p) || p == s.WaNumber) continue;
                    Who have;
                    if (!map.TryGetValue(p, out have)) map[p] = have = new Who { Phone = p, Name = Cut(w.Name, 100), Listed = true };
                    else if (have.Name == null) have.Name = Cut(w.Name, 100);
                    if (a != "list") have.Listed = false;   // known some other way too: he bought, he asked for a product…
                }
            }
            // who wrote to the store's WhatsApp, and when last
            var wrote = new Dictionary<string, DateTime>();
            using (var cmd = Db.Cmd(c, "SELECT Phone, WaLastAt FROM dbo.BcContacts WHERE StoreId=@s AND WaLastAt IS NOT NULL", "@s", s.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) wrote[r.GetString(0)] = r.GetDateTime(1);
            DateTime at;
            // Telegram first: it goes out in a minute or two; then Messenger, before its 24 hours run out; then WhatsApp at its slow, safe pace:
            // who wrote to the store, the latest first, then who bought or asked, and the owner's own list (who may not know the number) last
            return map.Values.OrderBy(w => w.Ch == Tg.Ch ? 0 : w.Ch == FbCh ? 1 : wrote.ContainsKey(w.Phone) ? 2 : w.Listed ? 4 : 3)
                .ThenByDescending(w => wrote.TryGetValue(w.Phone, out at) ? at : DateTime.MinValue).ToList();
        }

        // Everyone who wrote to the store's bot or pressed Start, minus «وقف» and blocks; nobody while no bot is linked
        static List<Who> TgAudience(SqlConnection c, int storeId)
        {
            var list = Read(c, @"SELECT ChatId, Name FROM dbo.TgContacts WHERE StoreId=@s AND StoppedAt IS NULL
                AND EXISTS (SELECT 1 FROM dbo.TgLinks WHERE StoreId=@s)", storeId);
            foreach (var w in list) { w.Ch = Tg.Ch; w.Name = Cut(w.Name, 100); }
            return list;
        }

        // Who wrote to the store's Page in the last FbHours (their own message), minus «وقف»; nobody while the Page isn't linked and on
        static List<Who> FbAudience(SqlConnection c, int storeId, ICollection<string> only)
        {
            var list = new List<Who>();
            using (var cmd = Db.Cmd(c, @"SELECT m.Psid, COALESCE(m.Name, (SELECT TOP 1 i.Name FROM dbo.InboxChats i WHERE i.StoreId=m.StoreId AND i.Chan='fb' AND i.ChatId=m.Psid))
                FROM dbo.MetaContacts m WHERE m.StoreId=@s AND m.Channel='fb' AND m.StoppedAt IS NULL AND m.LastAt > DATEADD(HOUR,-" + FbHours + @",SYSUTCDATETIME())
                  AND EXISTS (SELECT 1 FROM dbo.MetaLinks l WHERE l.StoreId=@s AND l.Channel='fb' AND l.Enabled=1)", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var id = r.GetString(0);
                    if (only == null || only.Contains(id)) list.Add(new Who { Phone = id, Name = Cut(r[1] as string, 100), Ch = FbCh });
                }
            return list;
        }

        static bool FbOn(SqlConnection c, int storeId) { var l = MetaApp.Link(c, storeId, MetaApp.Fb); return l != null && l.Token != null && l.Enabled; }
        static int FbAll(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.MetaContacts WHERE StoreId=@s AND Channel='fb' AND StoppedAt IS NULL", "@s", storeId)) return (int)cmd.ExecuteScalar();
        }

        // ---------- Messenger: everyone who writes to the Page (MetaPull.cs pulls the ones before), and «وقف» there ----------
        // Every message the customer sends: his 24 hours start again; writing again after «مش متاح» undoes it (not «وقف»)
        public static void FbSeen(SqlConnection c, int storeId, string psid)
        {
            if (string.IsNullOrEmpty(psid) || psid.Length > 20) return;
            try
            {
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.MetaContacts SET LastAt=SYSUTCDATETIME(), SeenAt=SYSUTCDATETIME(),
                        StoppedAt = CASE WHEN StopWhy='gone' THEN NULL ELSE StoppedAt END, StopWhy = CASE WHEN StopWhy='gone' THEN NULL ELSE StopWhy END
                    WHERE StoreId=@s AND Channel='fb' AND Psid=@p;
                    IF @@ROWCOUNT = 0 INSERT INTO dbo.MetaContacts(StoreId, Channel, Psid, LastAt, SeenAt) VALUES(@s, 'fb', @p, SYSUTCDATETIME(), SYSUTCDATETIME());", "@s", storeId, "@p", psid))
                    cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // two messages at once: the other one saved it
            catch (Exception ex) { Log.Error(ex); }   // never lose a customer's message over this
        }

        // «وقف» within 14 days of an offer on Messenger (otherwise it's a message for the assistant): no more offers there. True = handled.
        public static bool FbStop(SqlConnection c, StoreInfo s, MetaLink link, string psid, string text)
        {
            var t = (text ?? "").Trim().Trim('.', '!', '«', '»', '"').ToLowerInvariant();
            if (!StopWords.Contains(t)) return false;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.BcSends WHERE StoreId=@s AND Channel='fb' AND Phone=@c AND SentAt > DATEADD(DAY,-14,SYSUTCDATETIME())", "@s", s.Id, "@c", psid))
                if ((int)cmd.ExecuteScalar() == 0) return false;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.MetaContacts SET StoppedAt=SYSUTCDATETIME(), StopWhy='stop' WHERE StoreId=@s AND Channel='fb' AND Psid=@c;
                UPDATE dbo.BcSends SET StoppedAt=SYSUTCDATETIME() WHERE Id = (SELECT TOP 1 Id FROM dbo.BcSends WHERE StoreId=@s AND Channel='fb' AND Phone=@c AND SentAt IS NOT NULL ORDER BY SentAt DESC);
                UPDATE dbo.BcSends SET Status='skipped', Note=N'بعت «وقف»' WHERE StoreId=@s AND Channel='fb' AND Phone=@c AND Status='waiting';", "@s", s.Id, "@c", psid))
                cmd.ExecuteNonQuery();
            MetaBot.Save(c, s.Id, MetaApp.Fb, psid, true, text, null);
            MetaCreds k = MetaApp.ForLink(c, link);
            if (link != null && link.Token != null && k != null)
            {
                MetaBot.Save(c, s.Id, MetaApp.Fb, psid, false, TgStopped, null);
                HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try { await MetaBot.Send(link, psid, TgStopped, k.Secret); }
                    catch (MetaException) { }
                    catch (Exception ex) { Log.Error(ex); }
                });
            }
            Crm.Forget(s.Id);
            return true;
        }

        // ---------- Telegram: who the store's bot may send offers to, and «وقف» there ----------
        // Every message to the bot (or Start): kept for the «tg» audience. Writing again after blocking the bot undoes the block.
        public static void TgSeen(SqlConnection c, int storeId, string chat, string name)
        {
            if (string.IsNullOrEmpty(chat) || chat.Length > 20) return;
            try
            {
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.TgContacts SET LastAt=SYSUTCDATETIME(), Name=ISNULL(@n, Name),
                        StoppedAt = CASE WHEN StopWhy='blocked' THEN NULL ELSE StoppedAt END, StopWhy = CASE WHEN StopWhy='blocked' THEN NULL ELSE StopWhy END
                    WHERE StoreId=@s AND ChatId=@c;
                    IF @@ROWCOUNT = 0 INSERT INTO dbo.TgContacts(StoreId, ChatId, Name) VALUES(@s, @c, @n);", "@s", storeId, "@c", chat, "@n", (object)Cut(name, 100) ?? DBNull.Value))
                    cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // two messages at once: the other one saved it
            catch (Exception ex) { Log.Error(ex); }   // never lose a customer's message over this
        }

        static readonly string[] StopWords = { "وقف", "stop", "الغاء", "إلغاء", "ستوب", "unsubscribe" };
        const string TgStopped = "تمام 🙏 مش هنبعتلك عروض تاني. ولو احتجت أي حاجة، ابعتلنا هنا في أي وقت.";

        // «وقف» (like WhatsApp: only within 14 days of an offer, otherwise it's a message for the assistant), or Telegram's /stop
        // any time: no more offers from this store on Telegram. True = handled (the assistant doesn't answer it).
        public static bool TgStop(SqlConnection c, StoreInfo s, TgLink link, string chat, string text)
        {
            var t = (text ?? "").Trim().Trim('.', '!', '«', '»', '"').ToLowerInvariant();
            bool slash = t == "/stop" || t.StartsWith("/stop@");
            if (!slash && !StopWords.Contains(t)) return false;
            if (!slash)
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.BcSends WHERE StoreId=@s AND Channel='tg' AND Phone=@c AND SentAt > DATEADD(DAY,-14,SYSUTCDATETIME())", "@s", s.Id, "@c", chat))
                    if ((int)cmd.ExecuteScalar() == 0) return false;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.TgContacts SET StoppedAt=SYSUTCDATETIME(), StopWhy='stop' WHERE StoreId=@s AND ChatId=@c;
                IF @@ROWCOUNT = 0 INSERT INTO dbo.TgContacts(StoreId, ChatId, StoppedAt, StopWhy) VALUES(@s, @c, SYSUTCDATETIME(), 'stop');
                UPDATE dbo.BcSends SET StoppedAt=SYSUTCDATETIME() WHERE Id = (SELECT TOP 1 Id FROM dbo.BcSends WHERE StoreId=@s AND Channel='tg' AND Phone=@c AND SentAt IS NOT NULL ORDER BY SentAt DESC);
                UPDATE dbo.BcSends SET Status='skipped', Note=N'بعت «وقف»' WHERE StoreId=@s AND Channel='tg' AND Phone=@c AND Status='waiting';", "@s", s.Id, "@c", chat))
                cmd.ExecuteNonQuery();
            MetaBot.Save(c, s.Id, Tg.Ch, chat, true, text, null);
            if (link != null && link.Token != null)
            {
                MetaBot.Save(c, s.Id, Tg.Ch, chat, false, TgStopped, null);
                string token = link.Token;
                HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try { await TgBot.Send(token, chat, TgStopped); }
                    catch (TgException) { }
                    catch (Exception ex) { Log.Error(ex); }
                });
            }
            return true;
        }

        static Dictionary<string, object> Counts(SqlConnection c, StoreInfo s)
        {
            var d = new Dictionary<string, object>();
            bool groups = Crm.Shown(c, s, Crm.GroupsFeature);
            foreach (var a in Audiences) d[a] = IsGroup(a) && !groups ? 0 : Pick(c, s, new[] { a }).Count;
            return d;
        }

        // ---------- the owner's own list ----------
        static readonly Regex PhoneRx = new Regex(@"\+?\d[\d \-().]{6,22}\d|\d(\.\d+)?[eE]\+?\d+", RegexOptions.Compiled);

        // Lines of "number" or "name - number" (any order, any separator); bad = lines with digits but no number we can use
        public static List<Who> FromText(string text, out int bad)
        {
            bad = 0;
            var list = new List<Who>();
            foreach (var raw in (text ?? "").Split('\n'))
            {
                var line = ShopifyAdmin.ToLatinDigits(raw).Trim();
                if (line.Length == 0) continue;
                bool any = false;
                var ms = PhoneRx.Matches(line);
                foreach (Match m in ms)
                {
                    var p = Norm(m.Value);
                    if (p == null) continue;
                    any = true;
                    string rest = PhoneRx.Replace(line, " ");
                    rest = Regex.Replace(rest, @"[|,;:\t\-_/\\""'()\[\]]+", " ");
                    rest = Regex.Replace(rest, @"\s+", " ").Trim();
                    list.Add(new Who { Phone = p, Name = rest.Length >= 2 && rest.Length <= 60 && rest.Any(char.IsLetter) ? rest : null });
                }
                if (!any && line.Any(char.IsDigit)) bad++;
            }
            return list;
        }

        // An Excel sheet: every row is read like a line of text (its cells side by side), numbers stored as numbers included
        public static string ExcelText(byte[] data)
        {
            var sb = new StringBuilder();
            using (var ms = new MemoryStream(data))
            using (var doc = SpreadsheetDocument.Open(Extract.Safe(ms), false, Extract.Limits))
            {
                var wb = doc.WorkbookPart;
                var shared = wb.SharedStringTablePart?.SharedStringTable?.Elements<X.SharedStringItem>().Select(x => x.InnerText).ToList() ?? new List<string>();
                int rows = 0;
                foreach (var sheet in wb.Workbook.Sheets.Elements<X.Sheet>())
                {
                    var part = (WorksheetPart)wb.GetPartById(sheet.Id);
                    foreach (var row in part.Worksheet.Descendants<X.Row>())
                    {
                        if (++rows > MaxImportRows) return sb.ToString();
                        var cells = new List<string>();
                        foreach (var cell in row.Elements<X.Cell>())
                        {
                            string v;
                            if (cell.DataType != null && cell.DataType.Value == X.CellValues.SharedString)
                            {
                                int i; v = int.TryParse(cell.CellValue?.Text, out i) && i >= 0 && i < shared.Count ? shared[i] : null;
                            }
                            else if (cell.DataType != null && cell.DataType.Value == X.CellValues.InlineString) v = cell.InlineString?.InnerText;
                            else
                            {
                                v = cell.CellValue?.Text;
                                decimal num;   // a number cell: 201001234567 may be kept as 2.01001234567E+11
                                if (v != null && (cell.DataType == null || cell.DataType.Value == X.CellValues.Number)
                                    && decimal.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out num) && num == Math.Floor(num) && num > 0)
                                    v = num.ToString("0", CultureInfo.InvariantCulture);
                            }
                            if (!string.IsNullOrWhiteSpace(v)) cells.Add(v.Replace('\n', ' ').Trim());
                        }
                        if (cells.Count > 0) sb.AppendLine(string.Join(" | ", cells));
                    }
                }
            }
            return sb.ToString();
        }

        public class AddResult { public int Found, Added, Already, Stopped, Bad; }

        public static AddResult AddToList(SqlConnection c, int storeId, List<Who> found, string source, int bad)
        {
            var res = new AddResult { Bad = bad };
            var uniq = new Dictionary<string, Who>();
            foreach (var w in found) { Who h; if (!uniq.TryGetValue(w.Phone, out h)) uniq[w.Phone] = w; else if (h.Name == null) h.Name = w.Name; }
            res.Found = uniq.Count;
            if (uniq.Count == 0) return res;
            var t = new DataTable();
            t.Columns.Add("Phone", typeof(string)); t.Columns.Add("Name", typeof(string));
            foreach (var w in uniq.Values) t.Rows.Add(w.Phone, (object)Cut(w.Name, 100) ?? DBNull.Value);
            using (var cmd = Db.Cmd(c, "CREATE TABLE #in(Phone NVARCHAR(20) NOT NULL PRIMARY KEY, Name NVARCHAR(100) NULL)")) cmd.ExecuteNonQuery();
            try
            {
                using (var bulk = new SqlBulkCopy(c) { DestinationTableName = "#in" }) bulk.WriteToServer(t);
                using (var cmd = Db.Cmd(c, @"
DECLARE @already INT = (SELECT COUNT(*) FROM #in i JOIN dbo.BcContacts b ON b.StoreId=@s AND b.Phone=i.Phone AND b.Added IS NOT NULL);
DECLARE @stopped INT = (SELECT COUNT(*) FROM #in i JOIN dbo.WaOptOuts o ON o.StoreId=@s AND o.Phone=i.Phone);
UPDATE b SET Name = ISNULL(b.Name, i.Name), Added = ISNULL(b.Added, @src), AddedAt = ISNULL(b.AddedAt, SYSUTCDATETIME())
  FROM dbo.BcContacts b JOIN #in i ON b.StoreId=@s AND b.Phone=i.Phone;
INSERT INTO dbo.BcContacts(StoreId, Phone, Name, Added, AddedAt)
  SELECT @s, i.Phone, i.Name, @src, SYSUTCDATETIME() FROM #in i WHERE NOT EXISTS (SELECT 1 FROM dbo.BcContacts b WHERE b.StoreId=@s AND b.Phone=i.Phone);
SELECT @already, @stopped;", "@s", storeId, "@src", source))
                using (var r = cmd.ExecuteReader())
                    if (r.Read()) { res.Already = r.GetInt32(0); res.Stopped = r.GetInt32(1); }
            }
            finally { using (var cmd = Db.Cmd(c, "DROP TABLE #in")) cmd.ExecuteNonQuery(); }
            res.Added = res.Found - res.Already;
            return res;
        }

        public static int ListCount(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.BcContacts WHERE StoreId=@s AND Added IS NOT NULL", "@s", storeId)) return (int)cmd.ExecuteScalar();
        }

        // ---------- the message ----------
        // {الاسم} -> the customer's first name, or nothing ("أهلًا {الاسم}،" -> "أهلًا،"); then the «وقف» line
        public static string Compose(string text, string name)
        {
            var first = FirstName(name);
            var t = (text ?? "").Replace("{الاسم}", first ?? "").Replace("{name}", first ?? "");
            if (first == null) { t = Regex.Replace(t, @"[ \t]+([،,.!؟?:])", "$1"); t = Regex.Replace(t, @"[ \t]{2,}", " "); }
            return t.Trim() + "\n\n" + Footer;
        }

        static async Task<string> SendTo(string token, string instance, string phone, string body, byte[] image, string type, string idem)
        {
            if (image != null) return await Wapilot.SendImage(token, instance, phone + "@c.us", image, type, body, idem);
            return await Wapilot.Send(token, instance, phone + "@c.us", body, idem);
        }

        // what the customer's chat keeps (the assistant sees it; Wapilot's echo of the caption is recognised as ours)
        static string Kept(string body, bool image) { return image ? "📷 [صورة العرض]\n" + body : body; }

        // A test from the dashboard to one number (the owner's): sent now, not queued. null = sent, otherwise why not.
        public static async Task<string> Test(SqlConnection c, StoreInfo s, string phone, string text, byte[] image, string type)
        {
            var why = WaNotify.CantSend(c, s);
            if (why != null) return why;
            if (phone == s.WaNumber) return "ده رقم المتجر نفسه، اكتب رقم تاني (رقمك انت مثلًا).";
            var body = Compose(text, null);
            long? mine = WhatsAppBot.Save(c, s.Id, phone, false, Kept(body, image != null), null);
            try { await SendTo(WaAccount.Token(c, s), s.WaInstance, phone, body, image, type, "sb-bctest-" + s.Id + "-" + DateTime.UtcNow.Ticks); return null; }
            catch (WaException ex)
            {
                if (mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                return ex.Message;
            }
        }

        // ---------- an offer ----------
        public static int? Active(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.Broadcasts WHERE StoreId=@s AND Status IN ('sending','paused') ORDER BY Id DESC", "@s", storeId))
            { var v = cmd.ExecuteScalar(); return v == null || v == DBNull.Value ? (int?)null : (int)v; }
        }

        public static int Create(SqlConnection c, StoreInfo s, string text, byte[] image, string type, List<string> audiences, List<Who> to)
        {
            int id;
            using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Broadcasts(StoreId, Text, Image, ImageType, Audience, Total, Status) OUTPUT INSERTED.Id
                VALUES(@s, @t, @img, @it, @a, @n, 'sending')", "@s", s.Id, "@t", text, "@img", image != null ? (object)image : System.Data.SqlTypes.SqlBinary.Null, "@it", (object)type ?? DBNull.Value,
                "@a", string.Join(",", audiences), "@n", to.Count))
                id = (int)cmd.ExecuteScalar();
            var t = new DataTable();
            foreach (var col in new[] { "BroadcastId", "StoreId", "Phone", "Name", "Status", "Channel", "Kind" }) t.Columns.Add(col, col.EndsWith("Id") ? typeof(int) : typeof(string));
            foreach (var w in to) t.Rows.Add(id, s.Id, w.Phone, (object)w.Name ?? DBNull.Value, "waiting", w.Ch ?? "wa", (object)w.Kind ?? DBNull.Value);
            using (var bulk = new SqlBulkCopy(c) { DestinationTableName = "dbo.BcSends", BulkCopyTimeout = 120 })
            {
                foreach (DataColumn col in t.Columns) bulk.ColumnMappings.Add(col.ColumnName, col.ColumnName);
                bulk.WriteToServer(t);
            }
            return id;
        }

        // ---------- sending (background jobs) ----------
        class Step
        {
            public TimeSpan Wait; public bool Go;
            public int StoreId, Bid; public long RowId; public long? Mine;
            public string Token, Instance, Phone, Body, Type; public byte[] Image;
            public string Ch = "wa", TgPhoto;   // Telegram: Token = the bot's, Phone = the chat id, TgPhoto = the picture's file_id once known
            public string FbPic, FbSecret;      // Messenger: Token = the Page's, Instance = the Page, Phone = the PSID, FbPic = the picture's address here
        }

        static readonly Dictionary<int, Tuple<byte[], string>> Pictures = new Dictionary<int, Tuple<byte[], string>>();

        public static async Task SendDue(CancellationToken ct)
        {
            var until = DateTime.UtcNow.AddMinutes(4);
            using (var c = Db.Open())
                using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='waiting', ClaimedAt=NULL WHERE Status='sending' AND ClaimedAt < DATEADD(MINUTE,-10,SYSUTCDATETIME())"))
                    cmd.ExecuteNonQuery();   // a run that died mid-send: the same idempotency key makes sending it again safe
            try { using (var c = Db.Open()) NoteNumbers(c); } catch (Exception ex) { Log.Error(ex); }
            try { await CheckSent(60); } catch (Exception ex) { Log.Error(ex); }
            var rnd = new Random();
            while (!ct.IsCancellationRequested && DateTime.UtcNow < until)
            {
                Step st;
                using (var c = Db.Open()) st = Next(c);
                if (st == null) return;
                if (!st.Go)
                {
                    if (st.Wait <= TimeSpan.Zero) continue;
                    if (DateTime.UtcNow + st.Wait >= until) return;
                    // looks again every 10 seconds: another store's offer may start meanwhile, and it doesn't wait for this one's minutes
                    await Task.Delay(st.Wait < TimeSpan.FromSeconds(10) ? st.Wait : TimeSpan.FromSeconds(10), ct);
                    continue;
                }
                if (st.Ch == Tg.Ch)
                {
                    var tr = await TgSendOne(st);
                    using (var c = Db.Open()) DoneTg(c, st, tr, rnd);
                    continue;
                }
                if (st.Ch == FbCh)
                {
                    var fr = await FbSendOne(st);
                    using (var c = Db.Open()) DoneFb(c, st, fr, rnd);
                    continue;
                }
                string msgId = null; WaException fail = null;
                try { msgId = await SendTo(st.Token, st.Instance, st.Phone, st.Body, st.Image, st.Type, "sb-bc-" + st.Bid + "-" + st.RowId); }
                catch (WaException ex) { fail = ex; }
                catch (Exception ex) { Log.Error(ex); fail = new WaException("حصلت مشكلة في الإرسال."); }
                using (var c = Db.Open()) Done(c, st, msgId, fail, rnd);
            }
        }

        static void Set(SqlConnection c, int bid, string sql, params object[] args)
        {
            var all = new List<object> { "@b", bid }; all.AddRange(args);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Broadcasts SET " + sql + " WHERE Id=@b", all.ToArray())) cmd.ExecuteNonQuery();
        }

        // The next thing to do: null = nothing to send; Wait = nothing due yet; Go = send Step to Phone
        static Step Next(SqlConnection c)
        {
            int bid, storeId; DateTime next; string type;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id, StoreId, NextAt, ImageType FROM dbo.Broadcasts WHERE Status='sending' ORDER BY NextAt, Id"))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                bid = (int)r["Id"]; storeId = (int)r["StoreId"]; next = DateTime.SpecifyKind((DateTime)r["NextAt"], DateTimeKind.Utc); type = r["ImageType"] as string;
            }
            var now = DateTime.UtcNow;
            if (next > now) return new Step { Wait = next - now };
            // this slot is ours (another run moving the same offer finds NextAt changed); Done() sets the real next time
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Broadcasts SET NextAt=DATEADD(MINUTE,3,SYSUTCDATETIME()) WHERE Id=@b AND Status='sending' AND NextAt <= SYSUTCDATETIME()", "@b", bid))
                if (cmd.ExecuteNonQuery() == 0) return new Step();

            // the next row says where it goes (Telegram rows come first): each channel has its own checks
            string ch;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Channel FROM dbo.BcSends WHERE BroadcastId=@b AND Status='waiting' ORDER BY Id", "@b", bid))
                ch = cmd.ExecuteScalar() as string;
            if (ch == null)
            {
                // nobody left: done once nothing is in flight
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.BcSends WHERE BroadcastId=@b AND Status='sending'", "@b", bid))
                    if ((int)cmd.ExecuteScalar() == 0) { Set(c, bid, "Status='done', FinishedAt=SYSUTCDATETIME(), Note=NULL"); lock (Pictures) Pictures.Remove(bid); StoreEvents.OfferDone(c, storeId, bid); }
                    else Set(c, bid, "NextAt=DATEADD(MINUTE,1,SYSUTCDATETIME())");
                return new Step();
            }
            bool tg = ch == Tg.Ch, fb = ch == FbCh;
            var s = Db.StoreById(c, storeId);
            TgLink bot = null; MetaLink page = null; MetaCreds pageApp = null;
            string why = s == null ? "المتجر مش موجود" : null;
            if (why == null && tg)
            {
                bot = Tg.Link(c, storeId);
                if (bot == null || bot.Token == null) why = "بوت التيليجرام مش مربوط. اربطه من صفحة «تيليجرام»";
            }
            if (why == null && fb)
            {
                page = MetaApp.Link(c, storeId, MetaApp.Fb); pageApp = page == null ? null : MetaApp.ForLink(c, page);
                if (page == null || page.Token == null || pageApp == null) why = "صفحة الفيسبوك مش مربوطة. اربطها من «مسنجر وإنستجرام»";
                else if (!page.Enabled) why = "المساعد مقفول على المسنجر. شغّله من «مسنجر وإنستجرام»";
            }
            if (why == null && !tg && !fb)
            {
                why = WaNotify.CantSend(c, s);
                if (why == WaNotify.NotLinked) { PauseLost(c, storeId); return new Step(); }   // paused, not waiting: linking it again doesn't send the rest
            }
            if (why == null && s.Status != "active") why = "الحساب واقف مؤقتًا";   // Telegram and Messenger offers wait too (Pause.cs)
            if (why == null && !PlanGate.Allows(c, s, Feature)) why = "باقتك مش فيها «ابعت عرض»";
            if (why != null)
            {
                // waits (shown on the offer) and goes on by itself once WhatsApp / the bot is linked or renewed
                Set(c, bid, "NextAt=DATEADD(MINUTE,15,SYSUTCDATETIME()), Note=@n", "@n", "⏸️ الإرسال مستني: " + why);
                if (s != null) StoreEvents.OfferWaiting(c, storeId, bid, why);   // the owner's phone app, once per reason
                return new Step();
            }
            var quiet = WaNotify.QuietUntil();   // nobody gets an offer at night, on either channel
            if (quiet.HasValue)
            {
                Set(c, bid, "NextAt=@t, Note=@n", "@t", quiet.Value.AddMinutes(new Random().Next(0, 15)), "@n", "🌙 مش بنبعت بالليل، هنكمّل الصبح.");
                return new Step();
            }
            if (!tg && !fb && s.Slug == SiteBot.Slug)
            {
                string note; var at = SellyPace.Broadcast(c, storeId, out note);
                if (at.HasValue) { Set(c, bid, "NextAt=@t, Note=@n", "@t", at.Value, "@n", note); return new Step(); }
            }
            else if (!tg && !fb)
            {
                // the daily cap keeps the store's WhatsApp number safe; Telegram goes from the bot and doesn't count, nor Messenger
                var stop = Guard(c, bid);
                if (stop != null)
                {
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.Broadcasts SET Status='paused', Note=@n WHERE Id=@b AND Status='sending'", "@b", bid, "@n", stop))
                        if (cmd.ExecuteNonQuery() > 0) StoreEvents.OfferGuarded(c, storeId, bid, stop);
                    return new Step();
                }
                int cap = DailyCap(c, s), max = DailyMax(c), sent; DateTime? oldest;
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*), MIN(SentAt) FROM dbo.BcSends WHERE StoreId=@s AND Channel='wa' AND SentAt > DATEADD(HOUR,-24,SYSUTCDATETIME())", "@s", storeId))
                using (var r = cmd.ExecuteReader()) { r.Read(); sent = r.GetInt32(0); oldest = r.IsDBNull(1) ? (DateTime?)null : DateTime.SpecifyKind(r.GetDateTime(1), DateTimeKind.Utc); }
                if (sent >= cap)
                {
                    Set(c, bid, "NextAt=@t, Note=@n", "@t", (oldest ?? DateTime.UtcNow).AddHours(24).AddMinutes(1),
                        "@n", "📅 بعتنا " + cap + " رسالة في آخر 24 ساعة (" + (cap < max ? "حد رقمك دلوقتي، وبيزيد كل يوم لحد " + max : "الحد اليومي عشان رقمك يفضل في أمان") + ")، هنكمّل بعدها لوحدنا.");
                    return new Step();
                }
            }
            long rowId; string phone, name, kind;
            using (var cmd = Db.Cmd(c, @";WITH n AS (SELECT TOP 1 * FROM dbo.BcSends WITH (ROWLOCK, UPDLOCK, READPAST) WHERE BroadcastId=@b AND Status='waiting' AND Channel=@ch ORDER BY Id)
                UPDATE n SET Status='sending', ClaimedAt=SYSUTCDATETIME() OUTPUT INSERTED.Id, INSERTED.Phone, INSERTED.Name, INSERTED.Kind;", "@b", bid, "@ch", ch))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) { rowId = 0; phone = name = kind = null; }
                else { rowId = r.GetInt64(0); phone = r.GetString(1); name = r.IsDBNull(2) ? null : r.GetString(2); kind = r.IsDBNull(3) ? null : r.GetString(3); }
            }
            if (rowId == 0) { Set(c, bid, "NextAt=SYSUTCDATETIME()"); return new Step(); }   // another run took it: look again
            bool stopped;
            if (tg)
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.TgContacts WHERE StoreId=@s AND ChatId=@c AND StoppedAt IS NOT NULL", "@s", storeId, "@c", phone))
                    stopped = (int)cmd.ExecuteScalar() > 0;
            else if (fb)
            {
                // Messenger: still in his 24 hours right now (a couple of minutes' margin), else Facebook won't take it
                DateTime? last; string stopWhy;
                using (var cmd = Db.Cmd(c, "SELECT LastAt, StopWhy FROM dbo.MetaContacts WHERE StoreId=@s AND Channel='fb' AND Psid=@c", "@s", storeId, "@c", phone))
                using (var r = cmd.ExecuteReader()) { if (r.Read()) { last = r.IsDBNull(0) ? (DateTime?)null : DateTime.SpecifyKind(r.GetDateTime(0), DateTimeKind.Utc); stopWhy = r.IsDBNull(1) ? null : r.GetString(1); } else { last = null; stopWhy = null; } }
                stopped = stopWhy == "stop";
                if (!stopped && (last == null || last.Value < DateTime.UtcNow.AddHours(-24).AddMinutes(3)))
                {
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='skipped', Note=@n WHERE Id=@id", "@id", rowId, "@n", OutOfWindow)) cmd.ExecuteNonQuery();
                    Set(c, bid, "NextAt=SYSUTCDATETIME()");
                    return new Step();
                }
            }
            else stopped = WaOptOut.Has(c, storeId, phone);
            if (stopped)
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='skipped', Note=N'بعت «وقف»' WHERE Id=@id", "@id", rowId)) cmd.ExecuteNonQuery();
                Set(c, bid, "NextAt=SYSUTCDATETIME()");
                return new Step();
            }
            string text, tgPhoto, audience;
            using (var cmd = Db.Cmd(c, "SELECT Text, TgPhoto, Audience FROM dbo.Broadcasts WHERE Id=@b", "@b", bid))
            using (var r = cmd.ExecuteReader()) { r.Read(); text = r.GetString(0); tgPhoto = r.IsDBNull(1) ? null : r.GetString(1); audience = r.GetString(2); }
            byte[] image = null;
            if (type != null)
            {
                Tuple<byte[], string> pic;
                lock (Pictures) Pictures.TryGetValue(bid, out pic);
                if (pic == null)
                {
                    using (var cmd = Db.Cmd(c, "SELECT Image FROM dbo.Broadcasts WHERE Id=@b", "@b", bid)) pic = Tuple.Create(cmd.ExecuteScalar() as byte[], type);
                    lock (Pictures) { if (Pictures.Count > 5) Pictures.Clear(); Pictures[bid] = pic; }
                }
                image = pic.Item1;
            }
            // the admin's message to merchants (MerchantReach.cs): Name is the store's name, {المتجر} in the text; the people who wrote
            // to Sellybot's number in the same message (Kind "c") get it like any offer: their first name and the «وقف» line
            var body = audience == MerchantReach.Audience && kind != "c" ? MerchantReach.Compose(c, text, name, phone)
                     : Compose(audience == MerchantReach.Audience ? text.Replace("{المتجر}", "").Replace(SellyReviews.LinkTag, SellyReviews.PageUrl) : text, name);
            if (audience == MerchantReach.Audience) body = BotWord.Mark(body);   // from Sellybot's own number: «المساعد (البوت)» (BotWord.cs)
            if (fb)
            {
                // the picture by its address here (Facebook fetches it), put away once per offer; kept in the chat like Telegram's
                string pic = null;
                if (image != null)
                {
                    string key;
                    using (var cmd = Db.Cmd(c, "SELECT FbPic FROM dbo.Broadcasts WHERE Id=@b", "@b", bid)) key = cmd.ExecuteScalar() as string;
                    if (key == null) { key = Inbox.PutFile(c, storeId, image, type ?? "image/jpeg"); Set(c, bid, "FbPic=@k", "@k", key); }
                    pic = SiteUrl + "/api/inbox-file.ashx?k=" + key;
                }
                long? keptFb = MetaBot.Save(c, storeId, MetaApp.Fb, phone, false, Kept(body, image != null), null);
                return new Step { Go = true, Ch = FbCh, StoreId = storeId, Bid = bid, RowId = rowId, Mine = keptFb, Token = page.Token, Instance = MetaApp.PageOf(page) ?? page.AccountId,
                    Phone = phone, Body = MetaBot.Plain(body), FbPic = pic, FbSecret = pageApp.Secret };
            }
            if (tg)
            {
                // kept in the customer's Telegram chat too, so the assistant knows the offer when they answer it
                long? kept = MetaBot.Save(c, storeId, Tg.Ch, phone, false, Kept(body, image != null), null);
                return new Step { Go = true, Ch = Tg.Ch, StoreId = storeId, Bid = bid, RowId = rowId, Mine = kept, Token = bot.Token, Phone = phone,
                    Body = body, Image = image, Type = type, TgPhoto = image != null ? tgPhoto : null };
            }
            long? mine = WhatsAppBot.Save(c, storeId, phone, false, Kept(body, image != null), null);
            return new Step { Go = true, StoreId = storeId, Bid = bid, RowId = rowId, Mine = mine, Token = WaAccount.Token(c, s), Instance = s.WaInstance,
                Phone = phone, Body = body, Image = image, Type = type };
        }

        // ---------- sending on Telegram ----------
        class TgResult { public bool Ok; public string FileId; public TgException Fail; }

        // From the store's bot: the text, or the picture with the text as its caption (uploaded once, then Telegram's file_id)
        static async Task<TgResult> TgSendOne(Step st)
        {
            try
            {
                if (st.Image == null) { await TgBot.Send(st.Token, st.Phone, st.Body); return new TgResult { Ok = true }; }
                var m = st.TgPhoto != null
                    ? await Tg.Call(st.Token, "sendPhoto", new { chat_id = st.Phone, photo = st.TgPhoto, caption = st.Body })
                    : await Tg.SendPhoto(st.Token, st.Phone, st.Image, st.Type, st.Body);
                return new TgResult { Ok = true, FileId = PhotoId(m) };
            }
            catch (TgException ex) { return new TgResult { Fail = ex }; }
            catch (Exception ex) { Log.Error(ex); return new TgResult { Fail = new TgException("حصلت مشكلة في الإرسال.") }; }
        }

        // the largest size of the photo Telegram keeps (the last one in photo[])
        static string PhotoId(System.Text.Json.JsonElement m)
        {
            System.Text.Json.JsonElement ph; string id = null;
            if (m.ValueKind == System.Text.Json.JsonValueKind.Object && m.TryGetProperty("photo", out ph) && ph.ValueKind == System.Text.Json.JsonValueKind.Array)
                foreach (var p in ph.EnumerateArray()) id = WaJson.S(p, "file_id") ?? id;
            return id;
        }

        static void DoneTg(SqlConnection c, Step st, TgResult r, Random rnd)
        {
            int gap = rnd.Next(1000, 2001);   // ms: a bot may send ~30 a second; about one a second is calm and still quick
            if (r.Ok)
            {
                // Telegram took it into the customer's chat: that's delivered (there's no later status to ask for)
                using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='delivered', SentAt=SYSUTCDATETIME() WHERE Id=@id", "@id", st.RowId)) cmd.ExecuteNonQuery();
                if (r.FileId != null && st.TgPhoto == null) Set(c, st.Bid, "TgPhoto=@f", "@f", Cut(r.FileId, 300));
                Set(c, st.Bid, "NextAt=DATEADD(MILLISECOND,@g,SYSUTCDATETIME()), Note=NULL", "@g", gap);
                return;
            }
            var fail = r.Fail;
            if (st.Mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.MetaMessages WHERE Id=@id", "@id", st.Mine.Value)) cmd.ExecuteNonQuery();
            if (fail.Code == 400 && st.TgPhoto != null)
            {
                // the kept file_id may be what Telegram didn't take: upload the picture again for this one
                Set(c, st.Bid, "TgPhoto=NULL, NextAt=SYSUTCDATETIME()");
                using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='waiting', ClaimedAt=NULL WHERE Id=@id", "@id", st.RowId)) cmd.ExecuteNonQuery();
                return;
            }
            if (fail.Blocked || fail.Code == 400)
            {
                // this customer's fault, not the store's: blocked the bot, or the chat is gone
                using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='failed', Note=@n WHERE Id=@id", "@id", st.RowId,
                    "@n", fail.Blocked ? "قفل البوت" : "المحادثة دي مش موجودة على تيليجرام")) cmd.ExecuteNonQuery();
                if (fail.Blocked)
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.TgContacts SET StoppedAt=SYSUTCDATETIME(), StopWhy='blocked' WHERE StoreId=@s AND ChatId=@c AND StoppedAt IS NULL",
                        "@s", st.StoreId, "@c", st.Phone)) cmd.ExecuteNonQuery();
                Set(c, st.Bid, "NextAt=DATEADD(MILLISECOND,@g,SYSUTCDATETIME())", "@g", gap);
                return;
            }
            // the bot's token, Telegram busy, the connection: not this customer's fault. Back in line; the offer waits a while.
            int wait = fail.Code == 429 ? Math.Max(5, fail.RetryAfter) : fail.TokenDead ? 15 * 60 : 5 * 60;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='waiting', ClaimedAt=NULL WHERE Id=@id", "@id", st.RowId)) cmd.ExecuteNonQuery();
            Set(c, st.Bid, "NextAt=DATEADD(SECOND,@w,SYSUTCDATETIME()), Note=@n", "@w", wait, "@n", "⏸️ الإرسال مستني: " + Cut(fail.Message, 250));
        }

        // ---------- sending on Messenger ----------
        public const string OutOfWindow = "عدّى 24 ساعة على آخر رسالة منه، وفيسبوك مش بيسمح نبعتله غير لما يكتبلك تاني";
        static string SiteUrl { get { return Web.Setting("SiteUrl", "https://sellybot.online").TrimEnd('/'); } }

        // From the store's Page: the picture first, then the words (UPDATE: not an answer to something he just asked, inside his 24 hours)
        static async Task<MetaException> FbSendOne(Step st)
        {
            try
            {
                string path = Uri.EscapeDataString(st.Instance) + "/messages";
                if (st.FbPic != null)
                    await MetaApp.Call(System.Net.Http.HttpMethod.Post, path, st.Token, st.FbSecret, new { recipient = new { id = st.Phone }, messaging_type = "UPDATE",
                        message = new { attachment = new { type = "image", payload = new { url = st.FbPic, is_reusable = true } } } });
                foreach (var part in MetaBot.Split(st.Body, MetaApp.Fb))
                    await MetaApp.Call(System.Net.Http.HttpMethod.Post, path, st.Token, st.FbSecret, new { recipient = new { id = st.Phone }, messaging_type = "UPDATE", message = new { text = part } });
                return null;
            }
            catch (MetaException ex) { return ex; }
            catch (Exception ex) { Log.Error(ex); return new MetaException("حصلت مشكلة في الإرسال."); }
        }

        static void DoneFb(SqlConnection c, Step st, MetaException fail, Random rnd)
        {
            int gap = rnd.Next(1000, 2001);   // ms: calm, and still well inside the 24 hours
            if (fail == null)
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='delivered', SentAt=SYSUTCDATETIME() WHERE Id=@id", "@id", st.RowId)) cmd.ExecuteNonQuery();
                Set(c, st.Bid, "NextAt=DATEADD(MILLISECOND,@g,SYSUTCDATETIME()), Note=NULL", "@g", gap);
                return;
            }
            if (st.Mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.MetaMessages WHERE Id=@id", "@id", st.Mine.Value)) cmd.ExecuteNonQuery();
            bool busy = fail.Code == 4 || fail.Code == 17 || fail.Code == 32 || fail.Code == 613 || fail.Code == 80006 || fail.Status == 429 || fail.Status == 0 || fail.Status >= 500;
            bool store = fail.TokenDead || fail.Message == MetaApp.NoPermission;
            if (busy || store)
            {
                // Facebook busy, the connection, the Page's token or permission: not this customer's fault. Back in line; the offer waits a while.
                using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='waiting', ClaimedAt=NULL WHERE Id=@id", "@id", st.RowId)) cmd.ExecuteNonQuery();
                Set(c, st.Bid, "NextAt=DATEADD(MINUTE,@m,SYSUTCDATETIME()), Note=@n", "@m", busy ? 5 : 15, "@n", "⏸️ الإرسال مستني: " + Cut(fail.Message, 250));
                return;
            }
            // this person: out of his 24 hours, not available to messages, ... (the next ones go on)
            string note = fail.Code == 10 && fail.Subcode == 2018278 ? OutOfWindow : fail.Message;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='failed', Note=@n WHERE Id=@id", "@id", st.RowId, "@n", Cut(note, 300))) cmd.ExecuteNonQuery();
            if (fail.Code == 551 || fail.Subcode == 1545041)
                using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaContacts SET StoppedAt=SYSUTCDATETIME(), StopWhy='gone' WHERE StoreId=@s AND Channel='fb' AND Psid=@p AND StoppedAt IS NULL",
                    "@s", st.StoreId, "@p", st.Phone)) cmd.ExecuteNonQuery();
            Set(c, st.Bid, "NextAt=DATEADD(MILLISECOND,@g,SYSUTCDATETIME())", "@g", gap);
        }

        static void Done(SqlConnection c, Step st, string msgId, WaException fail, Random rnd)
        {
            if (fail == null)
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='sent', SentAt=SYSUTCDATETIME(), WaMsgId=@m WHERE Id=@id", "@id", st.RowId, "@m", (object)msgId ?? DBNull.Value))
                    cmd.ExecuteNonQuery();
                After(c, st.StoreId, st.Bid, rnd, true);
                return;
            }
            if (st.Mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", st.Mine.Value)) cmd.ExecuteNonQuery();
            // the connection, the account or Wapilot itself: not this number's fault. It goes back in line and the offer waits a while.
            bool ours = fail.Status == 0 || fail.Status == 401 || fail.Status == 403 || fail.Status == 404 || fail.Status == 429 || fail.Status >= 500
                        || fail.Code == "INSTANCE_NOT_READY" || fail.Code == "TOKEN_INVALID" || fail.Code == "INSTANCE_FORBIDDEN";
            if (ours)
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='waiting', ClaimedAt=NULL WHERE Id=@id", "@id", st.RowId)) cmd.ExecuteNonQuery();
                Set(c, st.Bid, "NextAt=DATEADD(MINUTE,@m,SYSUTCDATETIME()), Note=@n", "@m", fail.Status == 429 ? 5 : 15, "@n", "⏸️ الإرسال مستني: " + Cut(fail.Message, 250));
                return;
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.BcSends SET Status='failed', Note=@n WHERE Id=@id", "@id", st.RowId, "@n", Cut(fail.Message, 300))) cmd.ExecuteNonQuery();
            After(c, st.StoreId, st.Bid, rnd, false);
        }

        // Wapilot only queues a message: a few minutes later, ask what became of it (went out, or not, e.g. a number not on WhatsApp)
        static async Task CheckSent(int max)
        {
            var rows = new List<Tuple<long, int, string>>();
            var creds = new Dictionary<int, Tuple<string, string>>();
            using (var c = Db.Open())
            {
                // 'sent' until it reaches the phone, then 'delivered' until it's read (our own server tells both; Wapilot only "went out")
                using (var cmd = Db.Cmd(c, @"SELECT TOP (@n) Id, StoreId, WaMsgId FROM dbo.BcSends WHERE (Status='sent' OR (Status='delivered' AND ReadAt IS NULL)) AND WaMsgId IS NOT NULL
                    AND SentAt < DATEADD(MINUTE,-2,SYSUTCDATETIME()) AND SentAt > DATEADD(DAY,-2,SYSUTCDATETIME())
                    AND (CheckedAt IS NULL OR CheckedAt < DATEADD(MINUTE,-20,SYSUTCDATETIME())) ORDER BY CheckedAt, Id", "@n", max))
                using (var r = cmd.ExecuteReader()) while (r.Read()) rows.Add(Tuple.Create(r.GetInt64(0), r.GetInt32(1), r.GetString(2)));
                foreach (var sid in rows.Select(x => x.Item2).Distinct())
                {
                    var s = Db.StoreById(c, sid);
                    var token = s == null || string.IsNullOrEmpty(s.WaInstance) ? null : WaAccount.Token(c, s);
                    if (token != null) creds[sid] = Tuple.Create(token, s.WaInstance);
                }
            }
            var results = new List<Tuple<long, Wapilot.Sent>>();
            foreach (var row in rows)
            {
                Tuple<string, string> k;
                if (!creds.TryGetValue(row.Item2, out k)) { results.Add(Tuple.Create(row.Item1, (Wapilot.Sent)null)); continue; }
                Wapilot.Sent got = null;
                try { got = await Wapilot.MessageStatus(k.Item1, k.Item2, row.Item3); } catch (WaException) { }
                results.Add(Tuple.Create(row.Item1, got));
            }
            if (results.Count == 0) return;
            using (var c = Db.Open())
                foreach (var x in results)
                {
                    string st = x.Item2 == null ? "pending" : x.Item2.Status;
                    string sql = st == "pending" || st == "sent" ? "UPDATE dbo.BcSends SET CheckedAt=SYSUTCDATETIME() WHERE Id=@id"
                        : st == "delivered" ? "UPDATE dbo.BcSends SET Status='delivered', DeliveredAt=ISNULL(DeliveredAt,SYSUTCDATETIME()), CheckedAt=SYSUTCDATETIME() WHERE Id=@id"
                        : st == "read" ? "UPDATE dbo.BcSends SET Status='delivered', DeliveredAt=ISNULL(DeliveredAt,SYSUTCDATETIME()), ReadAt=ISNULL(ReadAt,SYSUTCDATETIME()), CheckedAt=SYSUTCDATETIME() WHERE Id=@id"
                        : "UPDATE dbo.BcSends SET Status='failed', Note=@n, CheckedAt=SYSUTCDATETIME() WHERE Id=@id";
                    using (var cmd = Db.Cmd(c, sql, "@id", x.Item1, "@n", x.Item2 == null ? "" : FailNote(x.Item2.Error))) cmd.ExecuteNonQuery();
                }
        }

        static string FailNote(string code)
        {
            var k = (code ?? "").ToUpperInvariant();
            if (k.Contains("NOT_REGISTERED") || k.Contains("NOT_ON_WHATSAPP") || k.Contains("NOT_EXIST") || k.Contains("INVALID") || k.Contains("UNSUPPORTED"))
                return "الرقم ده مش على واتساب";
            return Cut("الرسالة ماوصلتش" + (k.Length > 0 ? " (" + code + ")" : ""), 300);
        }

        // ---------- what the dashboard shows ----------
        static string Iso(object v) { return v == null || v == DBNull.Value ? "" : DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc).ToString("o"); }

        public static Dictionary<string, object> OfferJson(SqlConnection c, int id, bool details)
        {
            Dictionary<string, object> d = null;
            using (var cmd = Db.Cmd(c, "SELECT Id, Text, ImageType, Audience, Total, Status, Note, NextAt, CreatedAt, FinishedAt FROM dbo.Broadcasts WHERE Id=@b", "@b", id))
            using (var r = cmd.ExecuteReader())
                if (r.Read())
                    d = new Dictionary<string, object> {
                        { "id", r["Id"] }, { "text", r["Text"] }, { "image", r["ImageType"] != DBNull.Value }, { "audience", ((string)r["Audience"]).Split(',') },
                        { "total", r["Total"] }, { "status", r["Status"] }, { "note", r["Note"] as string ?? "" }, { "nextAt", Iso(r["NextAt"]) },
                        { "createdAt", Iso(r["CreatedAt"]) }, { "finishedAt", Iso(r["FinishedAt"]) } };
            if (d == null) return null;
            var counts = new Dictionary<string, object> { { "waiting", 0 }, { "sending", 0 }, { "sent", 0 }, { "delivered", 0 }, { "failed", 0 }, { "skipped", 0 }, { "stopped", 0 } };
            using (var cmd = Db.Cmd(c, "SELECT Status, COUNT(*) FROM dbo.BcSends WHERE BroadcastId=@b GROUP BY Status", "@b", id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) counts[r.GetString(0)] = r.GetInt32(1);
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.BcSends WHERE BroadcastId=@b AND StoppedAt IS NOT NULL", "@b", id)) counts["stopped"] = (int)cmd.ExecuteScalar();
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.BcSends WHERE BroadcastId=@b AND ReadAt IS NOT NULL", "@b", id)) counts["read"] = (int)cmd.ExecuteScalar();   // of the delivered ones
            d["counts"] = counts;
            if (details)
            {
                var bad = new List<Dictionary<string, object>>();
                using (var cmd = Db.Cmd(c, "SELECT TOP 30 Phone, Name, Note, Channel FROM dbo.BcSends WHERE BroadcastId=@b AND Status='failed' ORDER BY Id DESC", "@b", id))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) bad.Add(new Dictionary<string, object> { { "phone", r["Phone"] }, { "name", r["Name"] as string ?? "" }, { "note", r["Note"] as string ?? "" }, { "channel", r["Channel"] } });
                // how many went where (an offer can go to WhatsApp and Telegram together)
                var byCh = new Dictionary<string, object> { { "wa", 0 }, { "tg", 0 }, { "fb", 0 } };
                using (var cmd = Db.Cmd(c, "SELECT Channel, COUNT(*) FROM dbo.BcSends WHERE BroadcastId=@b GROUP BY Channel", "@b", id))
                using (var r = cmd.ExecuteReader()) while (r.Read()) byCh[r.GetString(0)] = r.GetInt32(1);
                d["channels"] = byCh;
                d["failures"] = bad;
            }
            return d;
        }

        public static Dictionary<string, object> State(SqlConnection c, StoreInfo s)
        {
            int? active = Active(c, s.Id);
            var history = new List<Dictionary<string, object>>();
            var ids = new List<int>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 10 Id FROM dbo.Broadcasts WHERE StoreId=@s AND Status IN ('done','stopped') ORDER BY Id DESC", "@s", s.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(r.GetInt32(0));
            foreach (var id in ids) history.Add(OfferJson(c, id, true));   // with the numbers it didn't reach: they stay after it ends

            var bySource = new Dictionary<string, object> { { "manual", 0 }, { "excel", 0 }, { "messenger", 0 }, { "instagram", 0 } };
            using (var cmd = Db.Cmd(c, "SELECT Added, COUNT(*) FROM dbo.BcContacts WHERE StoreId=@s AND Added IS NOT NULL GROUP BY Added", "@s", s.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) bySource[r.GetString(0)] = r.GetInt32(1);
            var recent = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 100 Phone, Name, Added, AddedAt FROM dbo.BcContacts WHERE StoreId=@s AND Added IS NOT NULL ORDER BY AddedAt DESC, Phone", "@s", s.Id))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) recent.Add(new Dictionary<string, object> { { "phone", r["Phone"] }, { "name", r["Name"] as string ?? "" }, { "source", r["Added"] }, { "at", Iso(r["AddedAt"]) } });

            var ask = new Dictionary<string, object> { { "on", s.BcAsk }, { "asked", 0 }, { "yes", 0 }, { "no", 0 } };
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*), SUM(CASE WHEN Answer='yes' THEN 1 ELSE 0 END), SUM(CASE WHEN Answer='no' THEN 1 ELSE 0 END) FROM dbo.BcAsks WHERE StoreId=@s", "@s", s.Id))
            using (var r = cmd.ExecuteReader())
                if (r.Read()) { ask["asked"] = r.GetInt32(0); ask["yes"] = r.IsDBNull(1) ? 0 : r.GetInt32(1); ask["no"] = r.IsDBNull(2) ? 0 : r.GetInt32(2); }
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.MetaLinks WHERE StoreId=@s", "@s", s.Id)) ask["linked"] = (int)cmd.ExecuteScalar() > 0;

            int optouts, sentDay;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.WaOptOuts WHERE StoreId=@s", "@s", s.Id)) optouts = (int)cmd.ExecuteScalar();
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.BcSends WHERE StoreId=@s AND Channel='wa' AND SentAt > DATEADD(HOUR,-24,SYSUTCDATETIME())", "@s", s.Id)) sentDay = (int)cmd.ExecuteScalar();
            var bot = Tg.Link(c, s.Id);
            return new Dictionary<string, object> {
                { "plan", PlanGate.Allows(c, s, Feature) }, { "service", WaAccount.HasService(s) },
                // the store's Telegram bot: offers go out from it too («tg» audience)
                { "telegram", bot != null && bot.Token != null }, { "telegramBot", bot != null ? bot.Username ?? "" : "" },
                // the store's Facebook Page: offers on Messenger («fb») to who wrote in the last 24 hours; fbAll = everyone pulled from it
                { "messenger", FbOn(c, s.Id) }, { "fbAll", FbAll(c, s.Id) },
                { "whatsapp", !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber) }, { "cant", WaNotify.CantSend(c, s) ?? "" },
                { "storeNumber", s.WaNumber ?? "" }, { "ownerPhone", s.OwnerPhone ?? "" },
                { "limits", new Dictionary<string, object>(Pace(c, s)) { { "maxText", MaxText }, { "maxList", MaxList }, { "maxOffer", MaxPerOffer } } },
                { "sentDay", sentDay }, { "optouts", optouts }, { "audiences", Counts(c, s) },
                { "list", new Dictionary<string, object> { { "total", ListCount(c, s.Id) }, { "bySource", bySource }, { "recent", recent } } },
                { "ask", ask },
                { "current", active.HasValue ? OfferJson(c, active.Value, true) : null },
                { "history", history } };
        }

        // ---------- Messenger / Instagram: «تحب يوصلك جديدنا وعروضنا على الواتساب؟» ----------
        public const string AskText = "🎁 تحب يوصلك جديدنا وعروضنا على الواتساب؟ دوس على رقمك تحت، أو اكتبه.";
        public const string NoPayload = "SB_BC_NO";
        static readonly Regex Busy = new Regex("رقم|موبايل|تليفون|واتساب|عنوان|اوردر|أوردر|الطلب|طلبك|تأكيد", RegexOptions.Compiled);

        // After the assistant answered on Messenger / Instagram: ask once per customer, at a calm moment (their 2nd message or later,
        // and not while the answer itself is about their number, address or an order)
        public static async Task MaybeAsk(StoreInfo s, MetaLink link, string chat, string secret, int customerMessages, string answer)
        {
            if (!s.BcAsk || customerMessages < 2 || Busy.IsMatch(answer ?? "")) return;
            using (var c = Db.Open())
            {
                if (!PlanGate.Allows(c, s, Feature) || !WaAccount.HasService(s)) return;
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.ChatOrders WHERE StoreId=@s AND Sid=@sid AND Status<>'placed' AND UpdatedAt > DATEADD(HOUR,-2,SYSUTCDATETIME())",
                    "@s", s.Id, "@sid", link.Channel + ":" + chat))
                    if ((int)cmd.ExecuteScalar() > 0) return;   // ordering in the chat right now
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.BcAsks(StoreId, Channel, ChatId) SELECT @s, @ch, @c WHERE NOT EXISTS (SELECT 1 FROM dbo.BcAsks WHERE StoreId=@s AND Channel=@ch AND ChatId=@c)",
                    "@s", s.Id, "@ch", link.Channel, "@c", chat))
                    if (cmd.ExecuteNonQuery() == 0) return;   // asked before
                MetaBot.Save(c, s.Id, link.Channel, chat, false, AskText, null);
            }
            await Task.Delay(1500);
            var quick = new object[] { new Dictionary<string, object> { { "content_type", "user_phone_number" } },
                new Dictionary<string, object> { { "content_type", "text" }, { "title", "لأ، شكرًا" }, { "payload", NoPayload } } };
            object body = link.Channel == MetaApp.Fb
                ? (object)new Dictionary<string, object> { { "recipient", new { id = chat } }, { "messaging_type", "RESPONSE" }, { "message", new Dictionary<string, object> { { "text", AskText }, { "quick_replies", quick } } } }
                : new Dictionary<string, object> { { "recipient", new { id = chat } }, { "message", new Dictionary<string, object> { { "text", AskText }, { "quick_replies", quick } } } };
            try { await MetaApp.Call(HttpMethod.Post, Uri.EscapeDataString(MetaApp.PageOf(link) ?? link.AccountId) + "/messages", link.Token, secret, body); }
            catch (MetaException ex)
            {
                Log.Error(new Exception("BcAsk " + link.Channel + ": " + ex.Message));
                using (var c = Db.Open())
                using (var cmd = Db.Cmd(c, "DELETE FROM dbo.BcAsks WHERE StoreId=@s AND Channel=@ch AND ChatId=@c AND Answer IS NULL", "@s", s.Id, "@ch", link.Channel, "@c", chat)) cmd.ExecuteNonQuery();
            }
        }

        // The customer's answer to the question: the phone-number button (or the number typed right after the question), or «لأ، شكرًا».
        // True = handled here (the assistant doesn't answer it).
        public static bool AskAnswer(SqlConnection c, StoreInfo s, MetaLink link, string chat, string quick, string text, string mid)
        {
            string ch = link.Channel;
            bool no = quick == NoPayload;
            string phone = null;
            if (!no)
            {
                if (!string.IsNullOrEmpty(quick)) phone = Norm(quick);
                else
                {
                    // typed: only a lone number, and only as the answer to the question (our last message in the chat)
                    var t = ShopifyAdmin.ToLatinDigits(text ?? "").Trim();
                    if (!Regex.IsMatch(t, @"^\+?[\d \-()]{8,20}$")) return false;
                    phone = Norm(t);
                    if (phone == null) return false;
                    using (var cmd = Db.Cmd(c, "SELECT TOP 1 Body FROM dbo.MetaMessages WHERE StoreId=@s AND Channel=@ch AND ChatId=@c AND FromCustomer=0 ORDER BY Id DESC", "@s", s.Id, "@ch", ch, "@c", chat))
                        if (cmd.ExecuteScalar() as string != AskText) return false;
                }
                if (phone == null) return false;
            }
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.BcAsks WHERE StoreId=@s AND Channel=@ch AND ChatId=@c AND Answer IS NULL AND AskedAt > DATEADD(DAY,-7,SYSUTCDATETIME())",
                "@s", s.Id, "@ch", ch, "@c", chat))
                if ((int)cmd.ExecuteScalar() == 0) return false;
            if (MetaBot.Save(c, s.Id, ch, chat, true, (text ?? "").Length > 0 ? text : (phone ?? "لأ، شكرًا"), mid) == null) return true;   // a repeat delivery
            string reply;
            if (no)
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.BcAsks SET Answer='no', AnsweredAt=SYSUTCDATETIME() WHERE StoreId=@s AND Channel=@ch AND ChatId=@c", "@s", s.Id, "@ch", ch, "@c", chat)) cmd.ExecuteNonQuery();
                reply = "تمام 👍 ولو احتجت أي حاجة، أنا موجود هنا.";
            }
            else
            {
                // they asked for it themselves: on the list, and an old «وقف» from them no longer holds
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.BcContacts SET Added=ISNULL(Added, @src), AddedAt=ISNULL(AddedAt, SYSUTCDATETIME()) WHERE StoreId=@s AND Phone=@p;
                    IF @@ROWCOUNT = 0 INSERT INTO dbo.BcContacts(StoreId, Phone, Added, AddedAt) VALUES(@s, @p, @src, SYSUTCDATETIME());
                    DELETE FROM dbo.WaOptOuts WHERE StoreId=@s AND Phone=@p;
                    UPDATE dbo.BcAsks SET Answer='yes', Phone=@p, AnsweredAt=SYSUTCDATETIME() WHERE StoreId=@s AND Channel=@ch AND ChatId=@c;",
                    "@s", s.Id, "@p", phone, "@src", ch == MetaApp.Fb ? "messenger" : "instagram", "@ch", ch, "@c", chat)) cmd.ExecuteNonQuery();
                reply = "تمام ✅ هيوصلك جديدنا وعروضنا على الواتساب على رقم +" + phone + ". ولو حبيت توقفها في أي وقت، ابعت «وقف» على الواتساب.";
            }
            MetaBot.Save(c, s.Id, ch, chat, false, reply, null);
            var l = link;
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try { MetaCreds k; using (var c2 = Db.Open()) k = MetaApp.ForLink(c2, l); if (k != null) await MetaBot.Send(l, chat, reply, k.Secret); }
                catch (Exception ex) { Log.Error(ex); }
            });
            return true;
        }
    }

    // api/offers.ashx — the «📣 ابعت عرض» tab.
    //   GET                    the state (audiences with their counts, the owner's list, the offer being sent, past offers)
    //   GET ?image=<offer id>  that offer's picture (its owner only)
    //   GET ?id=<offer id>     that offer with its counts and failed list (its owner only; 404 not_found otherwise)
    //   POST ?action=count     {audiences}                         -> {count}: how many numbers they make together
    //        ?action=test      {text, image, phone}                -> sends it now to that number (the owner's)
    //        ?action=create    {text, image, audiences}            -> starts sending (one offer at a time)
    //        ?action=pause|resume|cancel {id}
    //        ?action=add       {text, consent}                     -> numbers typed by the owner on their list
    //        ?action=import    (multipart: file, consent)          -> numbers from an Excel / CSV / text file
    //        ?action=remove    {phone} · ?action=clear {source}    -> off the owner's list
    //        ?action=ask       {enabled}                           -> ask Messenger / Instagram customers for their number
    public class OffersHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        const int MaxFileBytes = 5 * 1024 * 1024;

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (req.HttpMethod == "GET")
                    {
                        int img;
                        if (int.TryParse(req.QueryString["image"], out img)) { Picture(c, s, img, res); return; }
                        // ?id=<n>: one offer with its failed list (the phone app's /m/offers/<id>, where its notification opens), this store's only
                        int one;
                        if (int.TryParse(req.QueryString["id"], out one))
                        {
                            bool mine;
                            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Broadcasts WHERE Id=@b AND StoreId=@s", "@b", one, "@s", s.Id)) mine = (int)cmd.ExecuteScalar() > 0;
                            var o = mine ? Offers.OfferJson(c, one, true) : null;
                            if (o == null) { Web.Error(res, 404, "not_found", "العرض ده مش موجود."); return; }
                            Web.Json(res, 200, o);
                            return;
                        }
                        Web.Json(res, 200, Offers.State(c, s));
                        return;
                    }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    if (!Web.Allow("offers:" + s.Id, 200, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
                    string action = (req.QueryString["action"] ?? "").ToLowerInvariant();

                    if (action == "import") { Import(c, s, req, res); return; }
                    var b = Web.Body(req, 2600000);

                    if (action == "count")
                    {
                        var aud = Audiences(b); var keys = Keys(b);
                        var to = aud.Count == 0 ? new List<Offers.Who>() : Offers.Pick(c, s, aud, keys);
                        int tgN = to.Count(w => w.Ch == Tg.Ch), fbN = to.Count(w => w.Ch == Offers.FbCh);
                        var d = new Dictionary<string, object> { { "count", to.Count }, { "wa", to.Count - tgN - fbN }, { "tg", tgN }, { "fb", fbN } };
                        if (aud.Contains(Offers.Selected))
                        {
                            // of the ticked ones: who it reaches on each channel, and who it can't (Messenger out of its 24 hours, «وقف», no number)
                            var sel = Offers.Pick(c, s, new[] { Offers.Selected }, keys);
                            int selFb = sel.Count(w => w.Ch == Offers.FbCh), fbKeys = keys.Count(k => k.StartsWith("fb:"));
                            d["picked"] = keys.Count; d["selWa"] = sel.Count - selFb; d["selFb"] = selFb;
                            d["fbOut"] = fbKeys - selFb; d["waOut"] = keys.Count - fbKeys - (sel.Count - selFb);
                        }
                        Web.Json(res, 200, d);
                        return;
                    }
                    if (action == "test")
                    {
                        var stop = Needs(c, s);
                        if (stop != null) { Deny(res, c, s, stop); return; }
                        string text; byte[] image; string type;
                        if (!Message(res, b, out text, out image, out type)) return;
                        var phone = Offers.Norm(Web.Str(b, "phone", 40) ?? s.OwnerPhone ?? "");
                        if (phone == null) { Web.Error(res, 400, "bad_phone", "اكتب رقم واتساب صح للتجربة، مثلًا 01001234567."); return; }
                        if (!Web.Allow("offers-test:" + s.Id, 15, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير في الساعة دي، استنى شوية."); return; }
                        var why = await Offers.Test(c, s, phone, text, image, type);
                        if (why != null) { Web.Error(res, 502, "not_sent", "الرسالة ماتبعتتش: " + why); return; }
                        Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "phone", phone } });
                        return;
                    }
                    if (action == "create")
                    {
                        var aud = Audiences(b); var keys = Keys(b);
                        if (aud.Count == 0) { Web.Error(res, 400, "no_audience", "اختار العرض يروح لمين."); return; }
                        var stop = Needs(c, s, aud, keys);
                        if (stop != null) { Deny(res, c, s, stop); return; }
                        if (Offers.Active(c, s.Id).HasValue) { Web.Error(res, 409, "busy", "فيه عرض لسه بيتبعت. استنى لما يخلص، أو ألغي الباقي منه الأول."); return; }
                        string text; byte[] image; string type;
                        if (!Message(res, b, out text, out image, out type)) return;
                        var to = Offers.Pick(c, s, aud, keys);
                        if (to.Count == 0) { Web.Error(res, 400, "nobody", aud.Contains(Offers.Selected) || aud.Contains(Offers.FbCh)
                            ? "مفيش حد العرض يقدر يوصله من اللي اخترتهم. زباين الماسنجر بيوصلهم بس لو كتبولك في آخر 24 ساعة." : "مفيش حد في اللي اخترته. اختار مجموعة تانية، أو ضيف أرقام لقايمتك."); return; }
                        if (to.Count > Offers.MaxPerOffer) { Web.Error(res, 400, "too_many", "العرض الواحد يروح لـ " + Offers.MaxPerOffer.ToString("N0") + " رقم بالكتير. اختار مجموعة أصغر."); return; }
                        if (!Web.Allow("offers-create:" + s.Id, 10, TimeSpan.FromDays(1))) { Web.Error(res, 429, "rate_limited", "بعت عروض كتير النهارده، كمّل بكرة."); return; }
                        Offers.Create(c, s, text, image, type, aud, to);
                        Jobs.Kick();   // the first messages go out now, not at the next timer
                        Web.Json(res, 200, Offers.State(c, s));
                        return;
                    }
                    if (action == "pause" || action == "resume" || action == "cancel")
                    {
                        int id = Web.Int(b, "id") ?? 0;
                        if (action == "resume")
                        {
                            string had;
                            using (var cmd = Db.Cmd(c, "SELECT Audience FROM dbo.Broadcasts WHERE Id=@b AND StoreId=@s", "@b", id, "@s", s.Id)) had = cmd.ExecuteScalar() as string;
                            var stop = Needs(c, s, (had ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList());
                            if (stop != null) { Deny(res, c, s, stop); return; }
                        }
                        string sql = action == "pause" ? "UPDATE dbo.Broadcasts SET Status='paused', Note=NULL WHERE Id=@b AND StoreId=@s AND Status='sending'"
                            : action == "resume" ? "UPDATE dbo.Broadcasts SET Status='sending', NextAt=SYSUTCDATETIME(), GuardAt=SYSUTCDATETIME(), Note=NULL WHERE Id=@b AND StoreId=@s AND Status='paused'"
                            : @"UPDATE dbo.Broadcasts SET Status='stopped', FinishedAt=SYSUTCDATETIME(), Note=NULL WHERE Id=@b AND StoreId=@s AND Status IN ('sending','paused');
                                IF @@ROWCOUNT > 0 UPDATE dbo.BcSends SET Status='skipped', Note=N'العرض اتلغى قبل ما يوصله' WHERE BroadcastId=@b AND Status='waiting';";
                        using (var cmd = Db.Cmd(c, sql, "@b", id, "@s", s.Id)) cmd.ExecuteNonQuery();
                        if (action == "resume") Jobs.Kick();
                        Web.Json(res, 200, Offers.State(c, s));
                        return;
                    }
                    if (action == "add")
                    {
                        if (!Consent(res, b.ContainsKey("consent") && b["consent"] is bool && (bool)b["consent"])) return;
                        int bad;
                        var found = Offers.FromText(Web.Str(b, "text", 400000), out bad);
                        Added(c, s, res, found, "manual", bad);
                        return;
                    }
                    if (action == "remove")
                    {
                        var phone = Offers.Norm(Web.Str(b, "phone", 30));
                        // off the list; someone who also wrote on WhatsApp stays in the WhatsApp audiences
                        using (var cmd = Db.Cmd(c, @"UPDATE dbo.BcContacts SET Added=NULL, AddedAt=NULL WHERE StoreId=@s AND Phone=@p;
                            DELETE FROM dbo.BcContacts WHERE StoreId=@s AND Phone=@p AND WaLastAt IS NULL AND Added IS NULL;", "@s", s.Id, "@p", phone ?? "")) cmd.ExecuteNonQuery();
                        Web.Json(res, 200, Offers.State(c, s));
                        return;
                    }
                    if (action == "clear")
                    {
                        var src = (Web.Str(b, "source", 12) ?? "").ToLowerInvariant();
                        if (src != "all" && src != "manual" && src != "excel" && src != "messenger" && src != "instagram") { Web.Error(res, 400, "bad_request"); return; }
                        using (var cmd = Db.Cmd(c, @"UPDATE dbo.BcContacts SET Added=NULL, AddedAt=NULL WHERE StoreId=@s AND Added IS NOT NULL AND (@src='all' OR Added=@src);
                            DELETE FROM dbo.BcContacts WHERE StoreId=@s AND WaLastAt IS NULL AND Added IS NULL;", "@s", s.Id, "@src", src)) cmd.ExecuteNonQuery();
                        Web.Json(res, 200, Offers.State(c, s));
                        return;
                    }
                    if (action == "ask")
                    {
                        object en; bool on = b.TryGetValue("enabled", out en) && en is bool && (bool)en;
                        if (on && !PlanGate.Allows(c, s, Offers.Feature)) { PlanGate.Deny(res, c, s, Offers.Feature); return; }
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET BcAsk=@o WHERE Id=@s", "@o", on, "@s", s.Id)) cmd.ExecuteNonQuery();
                        Web.Json(res, 200, Offers.State(c, Db.StoreById(c, s.Id)));
                        return;
                    }
                    Web.Error(res, 400, "bad_action");
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) when (Storage.IsFull(ex)) { Log.Error(ex); Web.Error(res, 507, "storage_full", Storage.FullMessage); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        static List<string> Audiences(Dictionary<string, object> b)
        {
            object v; var list = new List<string>();
            if (b.TryGetValue("audiences", out v) && v is System.Collections.IEnumerable && !(v is string))
                foreach (var x in (System.Collections.IEnumerable)v) { var a = Convert.ToString(x); if ((Offers.Audiences.Contains(a) || (a.StartsWith("c-look:") && Crm.GroupOk(a.Substring(2)).Length > 0)) && !list.Contains(a)) list.Add(a); }
            if (list.Contains("wa")) list.Remove("wa30");   // everyone on WhatsApp already has the last 30 days
            if (Keys(b).Count > 0) list.Add(Offers.Selected);   // the customers ticked in «زبايني»
            return list;
        }

        // «زبايني»: the ticked customers, their numbers and "fb:<psid>" for Messenger ones
        static List<string> Keys(Dictionary<string, object> b)
        {
            object v; var list = new List<string>(); var seen = new HashSet<string>();
            if (b.TryGetValue("keys", out v) && v is System.Collections.IEnumerable && !(v is string))
                foreach (var x in (System.Collections.IEnumerable)v)
                {
                    var k = (Convert.ToString(x) ?? "").Trim();
                    bool ok = k.StartsWith("fb:") ? k.Length > 3 && k.Length <= 23 && k.Substring(3).All(char.IsDigit) : k.Length >= 8 && k.Length <= 20 && Offers.Norm(k) != null;
                    if (ok && seen.Add(k)) list.Add(k);
                    if (list.Count >= Offers.MaxPerOffer) break;
                }
            return list;
        }

        // the offer's text and picture from the body; false = answered with the error
        static bool Message(HttpResponse res, Dictionary<string, object> b, out string text, out byte[] image, out string type)
        {
            image = null; type = null;
            text = (Web.Str(b, "text", 5000) ?? "").Replace("\r\n", "\n").Trim();
            if (text.Length == 0) { Web.Error(res, 400, "no_text", "اكتب رسالة العرض."); return false; }
            if (text.Length > Offers.MaxText) { Web.Error(res, 400, "too_long", "الرسالة طويلة، خليها " + Offers.MaxText + " حرف بالكتير."); return false; }
            var data = Web.Str(b, "image", 2500000);
            if (string.IsNullOrEmpty(data)) return true;
            int comma = data.IndexOf(',');
            try { image = Convert.FromBase64String(data.StartsWith("data:") && comma > 0 ? data.Substring(comma + 1) : data); }
            catch (FormatException) { image = null; }
            type = image == null ? null : Sniff(image);
            if (type == null) { Web.Error(res, 400, "bad_image", "الصورة دي مش مدعومة. اختار صورة JPG أو PNG أو WebP."); image = null; return false; }
            if (image.Length > Offers.MaxImage) { Web.Error(res, 400, "too_big", "الصورة كبيرة، اختار صورة أصغر."); image = null; type = null; return false; }
            return true;
        }

        static string Sniff(byte[] d)
        {
            if (d.Length > 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47) return "image/png";
            if (d.Length > 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF) return "image/jpeg";
            if (d.Length > 12 && d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F' && d[8] == 'W' && d[9] == 'E' && d[10] == 'B' && d[11] == 'P') return "image/webp";
            return null;
        }

        static bool Consent(HttpResponse res, bool ok)
        {
            if (!ok) Web.Error(res, 400, "no_consent", "أكّد الأول إن الأرقام دي لزباين متجرك ووافقوا يوصلهم رسايل منه.");
            return ok;
        }

        static void Import(SqlConnection c, StoreInfo s, HttpRequest req, HttpResponse res)
        {
            if (!Consent(res, req.Form["consent"] == "1")) return;
            var file = req.Files.Count > 0 ? req.Files[0] : null;
            if (file == null || file.ContentLength == 0) { Web.Error(res, 400, "no_file", "اختار ملف."); return; }
            if (file.ContentLength > MaxFileBytes) { Web.Error(res, 400, "file_too_big", "الملف أكبر من 5 ميجا."); return; }
            if (!Web.Allow("offers-import:" + s.Id, 30, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "رفعت ملفات كتير، استنى شوية."); return; }
            string ext = Path.GetExtension(file.FileName ?? "").ToLowerInvariant();
            if (ext == ".xls") { Web.Error(res, 400, "old_excel", "الملف ده Excel قديم (.xls). افتحه واحفظه .xlsx، أو CSV، وارفعه تاني."); return; }
            if (ext != ".xlsx" && ext != ".csv" && ext != ".txt") { Web.Error(res, 400, "bad_type", "ارفع ملف Excel (.xlsx) أو CSV أو TXT فيه الأرقام."); return; }
            byte[] data;
            using (var ms = new MemoryStream()) { file.InputStream.CopyTo(ms); data = ms.ToArray(); }
            string text;
            try { text = ext == ".xlsx" ? Offers.ExcelText(data) : Extract.PlainText(data); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 400, "unreadable", "مقدرناش نقرا الملف ده. اتأكد إنه مش تالف أو محمي بباسورد."); return; }
            int bad;
            var found = Offers.FromText(text, out bad);
            if (found.Count == 0) { Web.Error(res, 400, "no_numbers", "مالقيناش أرقام موبايل في الملف ده. خلّي الأرقام في عمود لوحدها، زي 01001234567."); return; }
            Added(c, s, res, found, ext == ".xlsx" ? "excel" : "manual", bad);
        }

        static void Added(SqlConnection c, StoreInfo s, HttpResponse res, List<Offers.Who> found, string source, int bad)
        {
            if (found.Count == 0) { Web.Error(res, 400, "no_numbers", "مالقيناش أرقام موبايل. اكتب كل رقم في سطر، زي 01001234567."); return; }
            if (Offers.ListCount(c, s.Id) + found.Count > Offers.MaxList) { Web.Error(res, 400, "list_full", "قايمتك توصل لـ " + Offers.MaxList.ToString("N0") + " رقم بالكتير."); return; }
            var r = Offers.AddToList(c, s.Id, found, source, bad);
            var state = Offers.State(c, s);
            state["added"] = new Dictionary<string, object> { { "found", r.Found }, { "added", r.Added }, { "already", r.Already }, { "stopped", r.Stopped }, { "bad", r.Bad } };
            Web.Json(res, 200, state);
        }

        static void Picture(SqlConnection c, StoreInfo s, int id, HttpResponse res)
        {
            using (var cmd = Db.Cmd(c, "SELECT Image, ImageType FROM dbo.Broadcasts WHERE Id=@b AND StoreId=@s AND Image IS NOT NULL", "@b", id, "@s", s.Id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) { res.StatusCode = 404; return; }
                res.ContentType = (string)r["ImageType"];
                res.AddHeader("Content-Security-Policy", "default-src 'none'");
                res.Cache.SetCacheability(HttpCacheability.Private);
                res.Cache.SetMaxAge(TimeSpan.FromDays(7));
                res.BinaryWrite((byte[])r["Image"]);
            }
        }

        // What stands in the way of sending: "plan", "telegram", "service", "whatsapp", or null (like GrowthHandler.Needs).
        // aud = who the offer goes to: WhatsApp's needs only when it goes to WhatsApp numbers, the bot only for «tg»; none = the
        // WhatsApp test message.
        static string Needs(SqlConnection c, StoreInfo s, List<string> aud = null, List<string> keys = null)
        {
            if (!PlanGate.Allows(c, s, Offers.Feature)) return "plan";
            if (aud != null && aud.Any(Offers.IsGroup) && !PlanGate.Allows(c, s, Crm.GroupsFeature)) return "groups";
            keys = keys ?? new List<string>();
            bool tg = aud != null && aud.Contains(Tg.Ch), fb = aud != null && (aud.Contains(Offers.FbCh) || keys.Any(k => k.StartsWith("fb:"))),
                 wa = aud == null || aud.Any(a => a != Tg.Ch && a != Offers.FbCh && a != Offers.Selected) || keys.Any(k => !k.StartsWith("fb:"));
            if (tg) { var bot = Tg.Link(c, s.Id); if (bot == null || bot.Token == null) return "telegram"; }
            if (fb) { var page = MetaApp.Link(c, s.Id, MetaApp.Fb); if (page == null || page.Token == null || !page.Enabled) return "messenger"; }
            if (wa && !WaAccount.HasService(s)) return "service";
            if (wa && (string.IsNullOrEmpty(s.WaInstance) || string.IsNullOrEmpty(s.WaNumber))) return "whatsapp";
            return null;
        }

        static void Deny(HttpResponse res, SqlConnection c, StoreInfo s, string stop)
        {
            if (stop == "plan") { PlanGate.Deny(res, c, s, Offers.Feature); return; }
            if (stop == "groups") { PlanGate.Deny(res, c, s, Crm.GroupsFeature); return; }
            if (stop == "telegram") { Web.Error(res, 400, "no_telegram", "اربط بوت التيليجرام بتاع متجرك الأول من صفحة «تيليجرام»، أو شيل «تيليجرام» من اللي العرض رايح لهم."); return; }
            if (stop == "messenger") { Web.Error(res, 400, "no_messenger", "اربط صفحة الفيسبوك وشغّل المساعد عليها من «مسنجر وإنستجرام» الأول، أو شيل زباين الماسنجر من اللي العرض رايحلهم."); return; }
            if (stop == "service") { Web.Error(res, 400, "no_service", "العروض بتتبعت من رقم واتساب متجرك. " + WaAccount.Subscribe); return; }
            Web.Error(res, 400, "no_whatsapp", "اربط واتساب المتجر الأول من صفحة «واتساب»، عشان العروض تتبعت من رقمك.");
        }
    }
}
