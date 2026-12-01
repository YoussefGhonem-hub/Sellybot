// What's new for a store owner, as notifications on the merchant's phone app (mobile-app/app, lib/merchant):
//   - StoreEvents.Fire(...) is called where the thing happens (a new order, a customer who needs the owner, a reply from support, ...)
//     and keeps a row in dbo.StoreEvents (one per key: the same thing is never notified twice)
//   - the app reads them through api/app.ashx?action=events&since=<cursor> (the Android check every 15 minutes), through the SignalR
//     hub "store" while it is open (StoreLive.cs), and an iPhone gets them through Apple's push service (Apns.cs, sent from StoreLive)
// These come on top of the WhatsApp alerts to the owner's number, never instead of them: «متجري»'s alerts.<kind> switches still decide
// the WhatsApp ones, and the app's own choices (StoreDevices.Prefs) decide what a phone shows. A store without WhatsApp gets these too.
// The helpers below say what each event says (title, body, the app's screen), so the places that fire them only add one line.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RiwaqChat
{
    public static class StoreEvents
    {
        // the kinds an owner picks from in the app (الإعدادات > الإشعارات); every event has one
        //   order    🛒 أوردرات جديدة            handoff  🙋 زبون محتاجك           chat   💬 رسايل الزباين
        //   pay      💳 مدفوعات وتحويلات         ship     🚚 شحن ومرتجعات          support 🎧 رد الإدارة والدعم
        //   wa       📵 الواتساب اتفصل            plan     💎 الباقة والإيجار         store  🛍️ «متجري» وحاجات تانية
        public static readonly string[] Kinds = { "order", "handoff", "chat", "pay", "ship", "support", "wa", "plan", "store" };

        const string Schema = @"
IF OBJECT_ID('dbo.StoreEvents') IS NULL
BEGIN
  CREATE TABLE dbo.StoreEvents(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Kind VARCHAR(10) NOT NULL,
    [Key] NVARCHAR(120) NOT NULL,                 -- the same thing never twice (e.g. order-123)
    Title NVARCHAR(150) NOT NULL, Body NVARCHAR(400) NOT NULL,
    Route NVARCHAR(300) NOT NULL,                 -- the app's screen, e.g. /m/orders/123
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_StoreEvents_Key ON dbo.StoreEvents(StoreId, [Key]);
  CREATE INDEX IX_StoreEvents_Store ON dbo.StoreEvents(StoreId, Id);
END
IF INDEXPROPERTY(OBJECT_ID('dbo.StoreEvents'), 'IX_StoreEvents_Route', 'IndexID') IS NULL
  CREATE INDEX IX_StoreEvents_Route ON dbo.StoreEvents(StoreId, Route, Id);
-- the stock each product / size was last seen at (Stock below): 0 enough, 1 running low, 2 ran out. Told once each time it gets worse.
IF OBJECT_ID('dbo.StockMarks') IS NULL
  CREATE TABLE dbo.StockMarks(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Src VARCHAR(10) NOT NULL,                     -- shop («متجري») / shopify / eo
    [Key] NVARCHAR(200) NOT NULL,                 -- the size's id (or the product's handle + the size's name)
    Lvl TINYINT NOT NULL, Qty INT NOT NULL,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_StockMarks PRIMARY KEY(StoreId, Src, [Key]));";

        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public const int KeepDays = 45;   // older rows go (StoreLive's watcher)
        const int MaxPerHour = 600;       // per store: a runaway loop can't fill the table or the owner's phone

        public class Result
        {
            public string Cursor = ""; public List<Dictionary<string, object>> Events = new List<Dictionary<string, object>>(); public Dictionary<string, object> Badges;
            public Dictionary<string, object> Json() { return new Dictionary<string, object> { { "cursor", Cursor }, { "events", Events }, { "badges", Badges } }; }
        }

        // one event for a store: kind (one of Kinds), title and body as the notification shows them, route = the app's screen
        // (e.g. "/m/orders/12"); key = the same thing never notified twice (null = a new key)
        // Cheap (one insert) and never throws: whatever goes wrong is logged, and the caller goes on.
        public static void Fire(SqlConnection c, int storeId, string kind, string title, string body, string route, string key = null)
        {
            Add(c, storeId, kind, title, body, route, key);
        }

        // the same, from a place that has no connection open
        public static void Fire(int storeId, string kind, string title, string body, string route, string key = null)
        {
            try { using (var c = Db.Open()) Add(c, storeId, kind, title, body, route, key); }
            catch (Exception ex) { Log.Error(ex); }
        }

        // true = a new row (false: known already, or it failed)
        internal static bool Add(SqlConnection c, int storeId, string kind, string title, string body, string route, string key)
        {
            try
            {
                if (c == null || storeId <= 0) return false;
                if (Array.IndexOf(Kinds, kind) < 0) kind = "store";
                title = Clean(title, 150); body = Clean(body, 400);
                if (title.Length == 0) return false;
                route = string.IsNullOrWhiteSpace(route) ? "/m/home" : route.Trim();
                if (route.Length > 300) route = route.Substring(0, 300);
                key = string.IsNullOrEmpty(key) ? "x" + Guid.NewGuid().ToString("N") : KeyOf(key);
                if (!Web.Allow("store-ev:" + storeId, MaxPerHour, TimeSpan.FromHours(1))) return false;
                int n;
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.StoreEvents(StoreId, Kind, [Key], Title, Body, Route)
                    SELECT @s, @k, @key, @t, @b, @r WHERE NOT EXISTS (SELECT 1 FROM dbo.StoreEvents WHERE StoreId=@s AND [Key]=@key)",
                    "@s", storeId, "@k", kind, "@key", key, "@t", title, "@b", body, "@r", route)) n = cmd.ExecuteNonQuery();
                if (n > 0) StoreLive.Poke();
                return n > 0;
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return false; }   // the same key at the same moment
            catch (Exception ex) { Log.Error(ex); return false; }
        }

        static string KeyOf(string key)
        {
            key = key.Trim();
            if (key.Length <= 120) return key;
            using (var h = SHA256.Create()) return key.Substring(0, 56) + "~" + BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "").Substring(0, 63);
        }

        // plain text: WhatsApp's *bold* without its stars, spaces tidied, empty lines out, cut with "…"
        static string Clean(string s, int n)
        {
            s = Regex.Replace(s ?? "", @"\*([^*\n]+)\*", "$1").Replace("\r", "");
            s = string.Join("\n", s.Split('\n').Select(l => Regex.Replace(l, @"[ \t]+", " ").Trim()).Where(l => l.Length > 0));
            return Cut(s, n);
        }
        public static string Cut(string s, int n) { s = (s ?? "").Trim(); return s.Length > n ? s.Substring(0, n - 1).TrimEnd() + "…" : s; }

        // numbers the way the app shows them (ar-EG): ٣٬٤٢٠ ج.م, like AdminApp
        public static string Ar(string s) { var b = new StringBuilder(); foreach (var ch in s ?? "") b.Append(ch >= '0' && ch <= '9' ? (char)('٠' + (ch - '0')) : ch == ',' ? '٬' : ch == '.' ? '٫' : ch); return b.ToString(); }
        public static string Ar(long n) { return Ar(n.ToString("#,0", CultureInfo.InvariantCulture)); }
        public static string Money(decimal v) { return Ar(Math.Round(v).ToString("#,0", CultureInfo.InvariantCulture)) + " ج.م"; }

        // A WhatsApp alert's text as a notification: its first line is the title, the next few lines the body (links and «👈 كلّمه»
        // left out: the notification opens the right screen in the app instead)
        public static void FromWa(SqlConnection c, int storeId, string kind, string waText, string route, string key)
        {
            var lines = Clean(waText, 2000).Split('\n').Where(l => l.Length > 0).ToList();
            if (lines.Count == 0) return;
            var body = lines.Skip(1).Where(l => !l.Contains("http://") && !l.Contains("https://") && !l.StartsWith("👈")).Take(3);
            Add(c, storeId, kind, lines[0], string.Join("\n", body), route, key);
        }
        public static void FromWa(int storeId, string kind, string waText, string route, string key)
        {
            try { using (var c = Db.Open()) FromWa(c, storeId, kind, waText, route, key); }
            catch (Exception ex) { Log.Error(ex); }
        }

        // «متجري»'s WhatsApp alert kinds (ShopHooks.Tell, the owner's alerts.<kind> switches) -> the app's kinds, and where each opens
        public static string OfAlert(string alert)
        {
            switch (alert)
            {
                case "pay": case "gcard": return "pay";
                case "ship": case "return": return "ship";
                case "cancel": case "edit": return "order";
                default: return "store";   // review, low, wipe, ...
            }
        }
        public static string AlertRoute(string alert)
        {
            switch (alert) { case "return": return "/m/returns"; case "review": return "/m/reviews"; default: return "/m/shop-home"; }
        }
        public static string OrderRoute(object orderId) { return "/m/orders/" + Convert.ToString(orderId, CultureInfo.InvariantCulture); }
        public static string ChatRoute(string chan, string chat) { return "/m/chat?chan=" + Uri.EscapeDataString(chan ?? "") + "&chat=" + Uri.EscapeDataString(chat ?? ""); }

        // ---------- reading ----------
        // the cursor: "<store id>.<the last event id seen>". A missing or broken cursor, or another store's (the app switched stores),
        // gives no events, only the current cursor: the app starts from now.
        static bool ParseCursor(string since, int storeId, out long last)
        {
            last = 0;
            var m = Regex.Match((since ?? "").Trim(), @"^(\d{1,9})\.(\d{1,18})$");
            int sid; return m.Success && int.TryParse(m.Groups[1].Value, out sid) && sid == storeId && long.TryParse(m.Groups[2].Value, out last);
        }
        public static string CursorOf(int storeId, long last) { return storeId.ToString(CultureInfo.InvariantCulture) + "." + last.ToString(CultureInfo.InvariantCulture); }

        // the event as the app reads it: the same shape as the admin's (AdminApp.Ev); type = the kind
        internal static Dictionary<string, object> Ev(long id, string kind, string title, string body, string route, object at)
        {
            return new Dictionary<string, object> { { "key", "e" + id.ToString(CultureInfo.InvariantCulture) }, { "type", kind }, { "title", title }, { "body", body },
                { "at", at is DateTime ? Billing.Iso(at) : DateTime.UtcNow.ToString("o") }, { "route", route } };
        }

        // what came since the cursor (nothing for a missing or old cursor: the app starts from now), oldest first, with the badges.
        // At most 30: after a long time away, the newest 30.
        public static Result Since(SqlConnection c, StoreInfo s, string since)
        {
            var res = new Result { Badges = StoreApp.Badges(c, s) };
            long now;
            using (var cmd = Db.Cmd(c, "SELECT ISNULL(MAX(Id), 0) FROM dbo.StoreEvents WHERE StoreId=@s", "@s", s.Id)) now = Convert.ToInt64(cmd.ExecuteScalar());
            res.Cursor = CursorOf(s.Id, now);
            long was;
            if (!ParseCursor(since, s.Id, out was) || was >= now) return res;
            using (var cmd = Db.Cmd(c, "SELECT TOP 30 Id, Kind, Title, Body, Route, At FROM dbo.StoreEvents WHERE StoreId=@s AND Id > @w AND Id <= @n ORDER BY Id DESC",
                "@s", s.Id, "@w", was, "@n", now))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) res.Events.Add(Ev(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r[5]));
            res.Events.Reverse();
            return res;
        }

        // the dashboard's bell (dashboard.html): no cursor = the newest 40 (fresh false: nothing to pop up), a cursor = what came
        // after it (fresh true), oldest first either way. No badges: the page asks every 30 seconds.
        public static Dictionary<string, object> Feed(SqlConnection c, StoreInfo s, string since)
        {
            long was; bool known = ParseCursor(since, s.Id, out was);
            var list = new List<Dictionary<string, object>>(); long top = known ? was : 0;
            using (var cmd = Db.Cmd(c, "SELECT TOP 40 Id, Kind, Title, Body, Route, At FROM dbo.StoreEvents WHERE StoreId=@s AND Id > @w ORDER BY Id DESC", "@s", s.Id, "@w", known ? was : 0))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) { top = Math.Max(top, r.GetInt64(0)); list.Add(Ev(r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r[5])); }
            list.Reverse();
            return new Dictionary<string, object> { { "cursor", CursorOf(s.Id, top) }, { "events", list }, { "fresh", known } };
        }

        // ================= what each event says =================

        // a new «متجري» order (ShopHooks.Placed: the storefront, a card order once paid, a chat order; OnPlacedByOwner: a phone order)
        //   🛒 أوردر جديد #1001 · ١٬٦٥٠ ج.م
        public static void Order(SqlConnection c, int storeId, ShopOrder o)
        {
            if (o == null) return;
            try
            {
                string how = o.Channel == "owner" ? "📞 بالتليفون: " : o.Channel == "wa" ? "💬 من شات الواتساب: " : o.Channel == "msgr" ? "💬 من المسنجر: "
                    : o.Channel == "ig" ? "💬 من الإنستجرام: " : o.Channel == "tg" ? "💬 من تيليجرام: " : o.Channel == "chat" ? "💬 من شات المتجر: " : "";
                var items = string.Join("، ", o.Items.Take(3).Select(i => i.Name + (i.Qty > 1 ? " × " + Ar(i.Qty) : ""))) + (o.Items.Count > 3 ? "، و" + Ar(o.Items.Count - 3) + " كمان" : "");
                var gov = ShopGeo.Name(o.Gov);
                Add(c, storeId, "order", (o.Test ? "🧪 تجربة: " : "") + "🛒 أوردر جديد " + o.NoText + " · " + Money(o.Total),
                    how + (o.Name ?? "").Trim() + (gov.Length > 0 ? " · " + gov : "") + (items.Length > 0 ? "\n" + items : "") + (o.Dup ? "\n⚠️ ممكن يكون مكرر" : ""),
                    OrderRoute(o.Id), "order-" + o.Id);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // the customer answered the confirmation on WhatsApp with «1» or «2» (OrderConfirm.Act for Shopify, EoConfirm.Act for
        // EasyOrders, ShopHooks.Act for «متجري»); trouble = what the owner still has to do by hand (null = nothing)
        public static void Answered(SqlConnection c, int storeId, string source, string orderName, bool yes, string trouble, string route, string key)
        {
            var title = (yes ? "✅ الزبون أكّد طلبه " : "❌ الزبون لغى طلبه ") + (orderName ?? "").Trim();
            var body = "من رسالة التأكيد على الواتساب" + (string.IsNullOrEmpty(source) ? "" : " (" + source + ")") + (string.IsNullOrEmpty(trouble) ? "" : "\n⚠️ " + trouble);
            Add(c, storeId, "order", title, body, route, key);
        }

        // nobody answered the confirmation nor its reminder (Followup.Alert)
        public static void NoReply(SqlConnection c, int storeId, string table, long id, string orderName, string customer, string total, string source, string phone)
        {
            try
            {
                string route = "/m/home";
                if (table == "ShopConfirms")
                    using (var cmd = Db.Cmd(c, "SELECT OrderId FROM dbo.ShopConfirms WHERE Id=@i AND StoreId=@s", "@i", id, "@s", storeId)) { var v = cmd.ExecuteScalar(); if (v != null && v != DBNull.Value) route = OrderRoute(v); }
                Add(c, storeId, "order", "📵 أوردر مردّش على التأكيد",
                    "طلب " + orderName + (string.IsNullOrWhiteSpace(customer) ? "" : " · " + customer.Trim()) + (string.IsNullOrEmpty(total) ? "" : " · " + total) + " (" + source + ")\nكلّمه وأكّد معاه: " + ShopOrders.Local(phone),
                    route, "ocn-" + table + "-" + id);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // «زبايني»: an order from a customer who returns orders (Crm.SendAlert)
        public static void Risky(SqlConnection c, int storeId, long crmId, string source, string orderId, string orderName, string customer, string total, string sourceName, string why)
        {
            Add(c, storeId, "ship", "⚠️ خد بالك من الأوردر ده قبل ما تشحنه",
                "طلب " + orderName + (string.IsNullOrEmpty(customer) ? "" : " · " + customer) + (string.IsNullOrEmpty(total) ? "" : " · " + total) + " (" + sourceName + ")\n↩️ الزبون ده " + why,
                source == "shop" ? OrderRoute(orderId) : "/m/home", "crm-" + crmId);
        }

        // «زبون محتاجك» (Handoff.Alert): channel wa / fb / ig / tg / web
        public static void Handoff(SqlConnection c, StoreInfo s, long handoffId, string channel, string chatKey, int line, string reason, string summary, string phone)
        {
            try
            {
                string where = channel == "wa" ? "على الواتساب" : channel == "fb" ? "على المسنجر" : channel == "ig" ? "على الإنستجرام" : channel == "tg" ? "على تيليجرام" : "من شات موقعك";
                string chan = channel == "wa" ? Inbox.WaChan(line) : channel;
                string route = channel == "web" || !Inbox.On(c, s) ? "/m/home" : ChatRoute(chan, chatKey);
                Add(c, s.Id, "handoff", "🙋 زبون محتاجك (" + where + ")",
                    (string.IsNullOrEmpty(reason) ? "" : reason + ": ") + summary + (channel != "wa" && !string.IsNullOrEmpty(phone) ? "\n📱 " + ShopOrders.Local(phone) : ""),
                    route, "hand-" + handoffId);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // a customer wrote in a chat (Inbox.Touch). One notification per chat until someone from the store reads or answers it
        // (its unread count back to 0), then the next message notifies again; a chat left unread notifies again at most every hour.
        // A bare «1» / «2» / «تمام» is left out: it answers an order confirmation (its own "order" event) or says nothing new.
        const int ChatAgainMinutes = 60;
        public static void CustomerWrote(SqlConnection c, int storeId, string chan, string chat, string preview)
        {
            try
            {
                if (OrderConfirm.Decide(preview) != null) return;
                int unread; string name;
                using (var cmd = Db.Cmd(c, "SELECT Unread, Name FROM dbo.InboxChats WHERE StoreId=@s AND Chan=@ch AND ChatId=@c", "@s", storeId, "@ch", chan, "@c", chat))
                using (var r = cmd.ExecuteReader()) { if (!r.Read()) return; unread = (int)r[0]; name = r[1] as string; }
                var route = ChatRoute(chan, chat);
                if (unread > 1)
                    using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.StoreEvents WHERE StoreId=@s AND Route=@r AND At > DATEADD(MINUTE,-@m,SYSUTCDATETIME())", "@s", storeId, "@r", route, "@m", ChatAgainMinutes))
                        if ((int)cmd.ExecuteScalar() > 0) return;
                var s = Db.StoreById(c, storeId);
                if (s == null || !Inbox.On(c, s)) return;   // no «محادثاتي» on this plan: nothing in the app to open
                int line; bool wa = Inbox.IsWa(chan, out line);
                string where = wa ? "الواتساب" : chan == MetaApp.Fb ? "المسنجر" : chan == MetaApp.Ig ? "الإنستجرام" : chan == Tg.Ch ? "تيليجرام" : "";
                string who = !string.IsNullOrWhiteSpace(name) ? name.Trim() : wa && WaChat.Digits(chat) != null ? ShopOrders.Local(WaChat.Digits(chat)) : "زبون";
                Add(c, storeId, "chat", "💬 " + Cut(who, 60) + (where.Length > 0 ? " على " + where : ""), preview, route, null);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // a WhatsApp number of the store lost its link (the phone removed it) or was refused (WaBridge.Apply)
        public static void WaLost(SqlConnection c, int storeId, int line, string number, bool refused, string key)
        {
            var num = string.IsNullOrEmpty(number) ? "" : " " + WaLine.Local(number);
            Add(c, storeId, "wa", refused ? "🚫 واتساب رفض الربط على رقمك" + num : "📵 واتساب متجرك اتفصل" + (line > 0 ? " (رقم إضافي)" : ""),
                refused ? "ممكن يكون الرقم اتحظر من واتساب، فالمساعد مش بيرد عليه. كلّم الدعم."
                        : "الرقم" + num + " اتشال من «الأجهزة المرتبطة»، فالمساعد مش بيرد عليه. اربطه تاني من نفس الموبايل.",
                line > 0 ? "/m/wa-lines" : "/m/wa", key);
        }

        // the admin decided a plan request (SuperAdmin request-approve / request-reject)
        static readonly Dictionary<string, string> What = new Dictionary<string, string> {
            { "new", "اشتراكك" }, { "renew", "تجديد الباقة" }, { "upgrade", "الترقية لباقة أعلى" }, { "downgrade", "النزول لباقة أقل" },
            { "wa-new", "باقة الواتساب" }, { "wa-renew", "تجديد باقة الواتساب" }, { "wa-add", "أرقام الواتساب الزيادة" },
            { "shop-new", "إيجار المتجر" }, { "shop-renew", "تجديد إيجار المتجر" }, { "topup", "الرسايل الإضافية" } };
        public static void PlanDecided(SqlConnection c, int? requestId)
        {
            if (requestId == null) return;
            try
            {
                int storeId; string status, kind, what, plan, note; decimal amount; DateTime? at;
                using (var cmd = Db.Cmd(c, "SELECT StoreId, Status, Kind, What, PlanName, AdminNote, AmountEgp, DecidedAt FROM dbo.PlanRequests WHERE Id=@id", "@id", requestId.Value))
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return;
                    storeId = (int)r[0]; status = r[1] as string; kind = r[2] as string; what = r[3] as string; plan = r[4] as string; note = r[5] as string;
                    amount = r[6] == DBNull.Value ? 0 : (decimal)r[6]; at = r[7] as DateTime?;
                }
                if ((status != "approved" && status != "rejected") || !at.HasValue || at.Value < DateTime.UtcNow.AddMinutes(-5)) return;
                what = what ?? (kind == "topup" ? "topup" : kind == "shop" ? "shop-new" : kind == "wa" ? "wa-new" : "new");
                string w; if (!What.TryGetValue(what, out w)) w = "طلبك";
                bool ok = status == "approved";
                string detail = string.Join(" · ", new[] { string.IsNullOrWhiteSpace(plan) || kind == "wa" || kind == "shop" ? null : plan.Trim(), amount > 0 ? Money(amount) : null }.Where(x => x != null));
                string body = ok ? (detail.Length > 0 ? detail + "\n" : "") + "اتفعّل خلاص." + (string.IsNullOrWhiteSpace(note) ? "" : "\n" + note.Trim())
                                 : "السبب: " + (note ?? "").Trim();
                Add(c, storeId, "plan", ok ? "✅ الإدارة وافقت على " + w : "❌ الإدارة رفضت " + w, body, "/m/plan", "req-" + requestId.Value + "-" + status);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // support answered the owner's ticket (SuperAdmin ticket-reply)
        public static void SupportReply(SqlConnection c, int ticketId, long messageId, string body)
        {
            try
            {
                int storeId; string subject;
                using (var cmd = Db.Cmd(c, "SELECT StoreId, Subject FROM dbo.Tickets WHERE Id=@t", "@t", ticketId))
                using (var r = cmd.ExecuteReader()) { if (!r.Read()) return; storeId = (int)r[0]; subject = r[1] as string ?? ""; }
                Add(c, storeId, "support", "🎧 رد من الدعم: " + Cut(subject, 60), Cut(body, 300), "/m/support/" + ticketId, "tm-" + messageId);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // «فكّر معانا»: the admin decided a top-up (Council.Decide)
        public static void CouncilDecided(SqlConnection c, int topupId)
        {
            try
            {
                int storeId; string status, note; long tokens;
                using (var cmd = Db.Cmd(c, "SELECT StoreId, Status, AdminNote, Tokens FROM dbo.CouncilTopups WHERE Id=@id", "@id", topupId))
                using (var r = cmd.ExecuteReader())
                { if (!r.Read()) return; storeId = (int)r[0]; status = r[1] as string; note = r[2] as string; tokens = r[3] == DBNull.Value ? 0 : Convert.ToInt64(r[3]); }
                if (status == "approved")
                    Add(c, storeId, "store", "🧠 رصيد «فكّر معانا» اتشحن", "اتضاف " + Ar(tokens) + " توكن لرصيدك.", "/m/council", "council-" + topupId + "-ok");
                else if (status == "rejected")
                    Add(c, storeId, "store", "❌ طلب شحن «فكّر معانا» اترفض", "السبب: " + (note ?? "").Trim(), "/m/council", "council-" + topupId + "-no");
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // «ابعت عرض»: an offer went to everyone (Offers.Next), or its sending stopped by itself and waits (WhatsApp unlinked, the plan, ...)
        public static void OfferDone(SqlConnection c, int storeId, int offerId)
        {
            try
            {
                int sent, total;
                using (var cmd = Db.Cmd(c, "SELECT SUM(CASE WHEN Status IN ('sent','delivered') THEN 1 ELSE 0 END), COUNT(*) FROM dbo.BcSends WHERE BroadcastId=@b", "@b", offerId))
                using (var r = cmd.ExecuteReader()) { r.Read(); sent = r[0] == DBNull.Value ? 0 : Convert.ToInt32(r[0]); total = Convert.ToInt32(r[1]); }
                Add(c, storeId, "store", "📣 العرض خلص إرسال", "وصل لـ " + Ar(sent) + " من " + Ar(total) + " زبون.", "/m/offers/" + offerId, "offer-" + offerId + "-done");
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        public static void OfferWaiting(SqlConnection c, int storeId, int offerId, string why)
        {
            Add(c, storeId, "store", "⏸️ إرسال العرض واقف", why + "\nوبيكمّل لوحده أول ما يتحل.", "/m/offers/" + offerId, "offer-" + offerId + "-wait-" + Cut(why, 60));
        }

        // «ضيفنا على صفحتك»: the admin linked the Page (done) or found a problem (MetaEasy.Set)
        public static void MetaAsk(SqlConnection c, int storeId, string status, string note)
        {
            if (status == MetaEasy.Done)
                Add(c, storeId, "store", "✅ صفحتك اتربطت بالمساعد", "المساعد بقى بيرد على رسايل صفحتك.", "/m/meta", null);
            else if (status == MetaEasy.Problem)
                Add(c, storeId, "store", "⚠️ طلب ربط صفحتك محتاج منك حاجة", string.IsNullOrWhiteSpace(note) ? "افتح «ربط بحساباتك» وشوف المطلوب." : note.Trim(), "/m/meta", null);
        }

        // ---------- stock: a product / size ran out or is running low ----------
        // «متجري» after each order (ShopPay.Low: the order's sizes), Shopify and EasyOrders after each catalog sync (every tracked size).
        // dbo.StockMarks keeps the last level of each size that isn't "enough" (no row = enough), so each one is told once when it gets
        // worse (enough -> low -> out), and again only after it was refilled. at = "low" from this many down (the owner's lowAt, 3 by default).
        // quiet = the first time a store's list is seen, only remember it: linking a store whose 40 sizes are out already isn't news.
        public class StockItem { public string Key, Name; public int Qty, ProductId; }
        public static void Stock(SqlConnection c, int storeId, string src, IList<StockItem> items, int at, bool quiet)
        {
            try
            {
                if (c == null || storeId <= 0 || items == null || items.Count == 0) return;
                at = Math.Max(0, at);
                var was = new Dictionary<string, int>(StringComparer.Ordinal); var wasQty = new Dictionary<string, int>(StringComparer.Ordinal);
                using (var cmd = Db.Cmd(c, "SELECT [Key], Lvl, Qty FROM dbo.StockMarks WHERE StoreId=@s AND Src=@src", "@s", storeId, "@src", src))
                using (var r = cmd.ExecuteReader()) while (r.Read()) { was[r.GetString(0)] = r.GetByte(1); wasQty[r.GetString(0)] = r.GetInt32(2); }
                bool first = quiet && !was.ContainsKey("*");   // "*" = this store's list was seen before
                var worse = new List<Tuple<StockItem, int>>();
                var done = new HashSet<string>(StringComparer.Ordinal);
                foreach (var x in items)
                {
                    if (x == null || string.IsNullOrEmpty(x.Key)) continue;
                    var key = x.Key.Length > 200 ? x.Key.Substring(0, 200) : x.Key;
                    if (!done.Add(key)) continue;
                    int lvl = x.Qty <= 0 ? 2 : x.Qty <= at ? 1 : 0, stored;
                    bool has = was.TryGetValue(key, out stored); int storedQty = has ? wasQty[key] : 0;
                    // more than last time = refilled since (out -> 6 -> sold down to 3 is news again), even when no look saw it "enough"
                    int from = has && x.Qty > storedQty && x.Qty > 0 ? 0 : stored;
                    if (lvl > from && !first) worse.Add(Tuple.Create(x, lvl));
                    if (has ? lvl == stored && x.Qty == storedQty : lvl == 0) continue;   // nothing to write
                    using (var cmd = Db.Cmd(c, lvl == 0 ? "DELETE FROM dbo.StockMarks WHERE StoreId=@s AND Src=@src AND [Key]=@k"
                        : @"UPDATE dbo.StockMarks SET Lvl=@l, Qty=@q, At=SYSUTCDATETIME() WHERE StoreId=@s AND Src=@src AND [Key]=@k;
                            IF @@ROWCOUNT = 0 INSERT INTO dbo.StockMarks(StoreId, Src, [Key], Lvl, Qty) VALUES(@s, @src, @k, @l, @q)",
                        "@s", storeId, "@src", src, "@k", key, "@l", (byte)lvl, "@q", x.Qty)) cmd.ExecuteNonQuery();
                }
                if (!was.ContainsKey("*"))
                    using (var cmd = Db.Cmd(c, "IF NOT EXISTS (SELECT 1 FROM dbo.StockMarks WHERE StoreId=@s AND Src=@src AND [Key]='*') INSERT INTO dbo.StockMarks(StoreId, Src, [Key], Lvl, Qty) VALUES(@s, @src, '*', 0, 0)",
                        "@s", storeId, "@src", src)) cmd.ExecuteNonQuery();
                if (worse.Count == 0) return;

                var outs = worse.Count(w => w.Item2 == 2); var lows = worse.Count - outs;
                Func<Tuple<StockItem, int>, string> left = w => w.Item2 == 2 ? "خلص" : "باقي " + Ar(w.Item1.Qty);
                string where = src == "shopify" ? "من Shopify" : src == "eo" ? "من EasyOrders" : "من «المنتجات»";
                string title, body;
                if (worse.Count == 1)
                {
                    var w = worse[0]; var name = "«" + Cut(w.Item1.Name, 70) + "»";
                    title = w.Item2 == 2 ? "🚫 " + name + " خلص من المخزن" : "📉 " + name + " قرّب يخلص";
                    body = (w.Item2 == 2 ? "الكمية بقت صفر" + (src == "shop" ? "، فالزباين مش هيقدروا يطلبوه." : ".") : "باقي " + Ar(w.Item1.Qty) + " بس.") + "\nزوّد الكمية " + where + ".";
                }
                else
                {
                    title = outs > 0 && lows > 0 ? "📉 " + Products(worse.Count) + " خلصت أو قربت تخلص" : outs > 0 ? "🚫 " + Products(outs) + " خلصت من المخزن" : "📉 " + Products(lows) + " قربت تخلص";
                    var lines = worse.OrderByDescending(w => w.Item2).ThenBy(w => w.Item1.Qty).Take(4).Select(w => "• " + Cut(w.Item1.Name, 60) + ": " + left(w)).ToList();
                    if (worse.Count > 4) lines.Add("و" + Products(worse.Count - 4) + " كمان");
                    body = string.Join("\n", lines) + "\nزوّد الكمية " + where + ".";
                }
                string route = src == "shopify" ? "/m/shopify" : src == "eo" ? "/m/easyorders"
                    : worse.Select(w => w.Item1.ProductId).Distinct().Count() == 1 && worse[0].Item1.ProductId > 0 ? "/m/products/" + worse[0].Item1.ProductId
                    : "/m/products?st=" + (lows == 0 ? "out" : "low");
                Add(c, storeId, "store", title, body, route, null);
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        // «منتجين» · «٣ منتجات» · «١٥ منتج»
        static string Products(int n) { return n == 1 ? "منتج واحد" : n == 2 ? "منتجين" : Ar(n) + (n <= 10 ? " منتجات" : " منتج"); }

        // ---------- a new order on Shopify or EasyOrders (their webhooks; «متجري»'s own orders are Order above) ----------
        //   🛒 أوردر جديد على Shopify #1052 · ١٬٢٥٠ EGP
        public static void OuterOrder(SqlConnection c, int storeId, string src, string id, string name, string customer, string total, IList<string> items)
        {
            try
            {
                if (string.IsNullOrEmpty(id)) return;
                string from = src == "shopify" ? "Shopify" : "EasyOrders";
                var list = (items ?? new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList();
                var what = string.Join("، ", list.Take(3)) + (list.Count > 3 ? "، و" + Ar(list.Count - 3) + " كمان" : "");
                Add(c, storeId, "order", "🛒 أوردر جديد على " + from + " " + (name ?? "").Trim() + (string.IsNullOrEmpty(total) ? "" : " · " + Ar(total)),
                    string.Join("\n", new[] { (customer ?? "").Trim(), what }.Where(x => x.Length > 0)),
                    src == "shopify" ? "/m/shopify" : "/m/easyorders", "out-" + src + "-" + id);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- the morning summary and the week's report (WeeklyReport, for the owners who turned them on) ----------
        public static void Summary(SqlConnection c, int storeId, string waText, string key)
        {
            try
            {
                var lines = Clean(waText, 3000).Split('\n').Where(l => l.Length > 0 && !l.StartsWith("📤") && !l.StartsWith("👈") && !l.Contains("http")).ToList();
                if (lines.Count == 0) return;
                Add(c, storeId, "store", lines[0], string.Join("\n", lines.Skip(1).Take(5)), "/m/home", key);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- this month's messages: 80% used, and all used (Jobs, at most every 10 minutes) ----------
        // Once each per month (the trial: once each). A store whose replies stopped hears it, and can add messages from «باقتي».
        public static void Balance(SqlConnection c)
        {
            int every; if (!int.TryParse(Web.Setting("StoreEndingEverySec"), out every) || every < 1) every = 600;   // the same setting as Ending (tests only)
            if (!Web.Allow("store-balance", 1, TimeSpan.FromSeconds(every))) return;
            var ids = new List<int>();
            // only stores that answered something since the last look (UsageMonthly is written with every reply)
            using (var cmd = Db.Cmd(c, @"SELECT u.StoreId FROM dbo.UsageMonthly u JOIN dbo.Stores s ON s.Id=u.StoreId
                WHERE u.Month=@m AND s.Status='active' AND s.IsAdmin=0 AND u.Messages > 0", "@m", Db.Month))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(r.GetInt32(0));
            foreach (var id in ids)
            {
                try
                {
                    var s = Db.StoreById(c, id);
                    if (s == null || Billing.Expired(s)) continue;   // an ended plan is told by Ending / the plan page
                    double pct; string key;
                    if (Billing.OnTrial(s))
                    {
                        if (Billing.TrialEnded(c, s)) continue;
                        int free = Billing.FreeMessages(c); if (free <= 0) continue;
                        pct = Billing.TrialUsed(c, s) * 100.0 / free; key = "bal-trial";
                    }
                    else
                    {
                        long limit = Billing.TotalLimit(c, s); if (limit <= 0) continue;
                        pct = Db.Usage(c, s.Id, Db.Month).Weighted * 100.0 / limit; key = "bal-" + Db.Month;
                    }
                    if (pct >= 100)
                        Add(c, s.Id, "plan", Billing.OnTrial(s) ? "⛔ رسايل التجربة المجانية خلصت" : "⛔ رسايل الشهر خلصت",
                            Billing.OnTrial(s) ? "المساعد وقف يرد على زباينك. اختار باقة من «باقتي» عشان يرجع يرد." : "المساعد وقف يرد على زباينك لحد أول الشهر. زوّد رسايل من «باقتي» عشان يرجع يرد دلوقتي.",
                            "/m/plan", key + "-100");
                    else if (pct >= 80)
                        Add(c, s.Id, "plan", Billing.OnTrial(s) ? "⚠️ رسايل التجربة قربت تخلص" : "⚠️ رسايل الشهر قربت تخلص",
                            "استخدمت " + Ar(((int)pct).ToString(CultureInfo.InvariantCulture)) + "٪ منها. " + (Billing.OnTrial(s) ? "اختار باقة من «باقتي» قبل ما المساعد يقف." : "زوّد رسايل من «باقتي» قبل ما المساعد يقف."),
                            "/m/plan", key + "-80");
                }
                catch (Exception ex) { Log.Error(ex); }
            }
        }

        // ---------- the plan, the free trial and the WhatsApp service about to end (Jobs, at most every 10 minutes) ----------
        // 3 days and 1 day before, once each (the key holds the end date: after a renewal the next end is told again).
        // Nothing while a renewal waits for the admin (paid already), nor for a plan that moves to a lower one by itself.
        public static void Ending(SqlConnection c)
        {
            int every; if (!int.TryParse(Web.Setting("StoreEndingEverySec"), out every) || every < 1) every = 600;   // the setting: tests only
            if (!Web.Allow("store-ending", 1, TimeSpan.FromSeconds(every))) return;
            var now = DateTime.UtcNow;
            var rows = new List<Tuple<int, string, DateTime, string>>();   // store, what, ends, plan name
            int freeDays = Billing.FreeDays(c);
            using (var cmd = Db.Cmd(c, @"
SELECT Id, 'plan' AS W, PlanEndsAt AS E, PlanName FROM dbo.Stores s WHERE Status='active' AND IsAdmin=0 AND PlanId IS NOT NULL AND NextPlanId IS NULL
  AND PlanEndsAt > @now AND PlanEndsAt <= DATEADD(DAY, 3, @now)
  AND NOT EXISTS (SELECT 1 FROM dbo.PlanRequests r WHERE r.StoreId=s.Id AND r.Status='pending' AND ISNULL(r.Kind,'plan') NOT IN ('wa','shop','topup'))
UNION ALL
SELECT Id, 'trial', DATEADD(DAY, " + Billing.TrialDaysSql(c, "CreatedAt") + @", CreatedAt), NULL FROM dbo.Stores s WHERE Status='active' AND IsAdmin=0 AND PlanId IS NULL AND ParentId IS NULL AND @fd > 0
  AND DATEADD(DAY, " + Billing.TrialDaysSql(c, "CreatedAt") + @", CreatedAt) > @now AND DATEADD(DAY, " + Billing.TrialDaysSql(c, "CreatedAt") + @", CreatedAt) <= DATEADD(DAY, 3, @now)
  AND NOT EXISTS (SELECT 1 FROM dbo.PlanRequests r WHERE r.StoreId=s.Id AND r.Status='pending')
UNION ALL
SELECT Id, 'wa', WaUntil, NULL FROM dbo.Stores s WHERE Status='active' AND IsAdmin=0 AND WaUntil > @now AND WaUntil <= DATEADD(DAY, 3, @now)
  AND NOT (PlanEndsAt IS NOT NULL AND ABS(DATEDIFF(HOUR, PlanEndsAt, WaUntil)) < 24)
  AND NOT EXISTS (SELECT 1 FROM dbo.PlanRequests r WHERE r.StoreId=s.Id AND r.Status='pending' AND r.Kind='wa')", "@now", now, "@fd", freeDays))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(Tuple.Create((int)r[0], (string)r[1], DateTime.SpecifyKind((DateTime)r[2], DateTimeKind.Utc), r[3] as string));
            foreach (var x in rows)
            {
                double left = (x.Item3 - now).TotalDays;
                int mark = left <= 1 ? 1 : 3;
                int n = Math.Max(2, (int)Math.Ceiling(left));
                string days = mark == 1 ? (Day(x.Item3) == Day(now) ? "النهارده" : "بكرة") : n == 2 ? "بعد يومين" : "بعد " + Ar(n) + " أيام";
                string title, body;
                if (x.Item2 == "plan") { title = "⏰ باقتك بتخلص " + days; body = "«" + (x.Item4 ?? "").Trim() + "» بتخلص يوم " + Day(x.Item3) + ". جدّدها من «باقتي» عشان المساعد يفضل شغال."; }
                else if (x.Item2 == "trial") { title = "⏰ التجربة المجانية بتخلص " + days; body = "اختار باقة من «باقتي» قبل يوم " + Day(x.Item3) + " عشان المساعد يفضل يرد على زباينك."; }
                else { title = "⏰ اشتراك الواتساب بيخلص " + days; body = "بيخلص يوم " + Day(x.Item3) + "، وبعدها المساعد مش هيرد على الواتساب. جدّده من «باقتي»."; }
                Add(c, x.Item1, "plan", title, body, "/m/plan", "end-" + x.Item2 + "-" + x.Item3.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "-" + mark);
            }
        }

        static readonly string[] Days = { "الحد", "الاتنين", "التلات", "الأربع", "الخميس", "الجمعة", "السبت" };
        // «الخميس ٣/١٢» in Cairo's time
        static string Day(DateTime utc)
        {
            var t = DateTime.ParseExact(ShopPromo.Local(utc), "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            return Days[(int)t.DayOfWeek] + " " + Ar(t.Day + "/" + t.Month);
        }
    }
}
