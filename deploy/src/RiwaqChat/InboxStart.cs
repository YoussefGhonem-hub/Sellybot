// «💬 محادثاتي» (the user, 2026-11-30): the team follows up with a customer from inside the inbox.
//   - Start: a WhatsApp chat the team opens to a number (typed in the search, or «💬 كلّمه في محادثاتي» on an order or a customer's
//     file). An old chat with that number on any of the store's numbers opens instead. The chat starts empty; the first message goes
//     like any reply (Inbox.Send). WhatsApp only: Messenger and Instagram never let a page write first. 100 new chats a day per store.
//   - Orders: the customer's orders from every source («متجري», Shopify, EasyOrders, Excel, by hand: dbo.CrmOrders), beside the chat.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;

namespace RiwaqChat
{
    public static class InboxStart
    {
        public const int PerDay = 100;

        // a number of the store that can send now: the main one (0) or an extra one (WaLines), linked
        static bool Usable(SqlConnection c, StoreInfo s, int line) { return line >= 0 && WaLines.Works(c, s, line) && !string.IsNullOrEmpty(WaLines.InstanceOf(c, s, line)); }
        public static int FirstUsable(SqlConnection c, StoreInfo s)
        {
            if (Usable(c, s, 0)) return 0;
            var ids = new List<int>(); using (var cmd = Db.Cmd(c, "SELECT Id FROM dbo.WaLines WHERE StoreId=@s ORDER BY Id", "@s", s.Id)) using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
            foreach (var id in ids) if (Usable(c, s, id)) return id;
            return -1;
        }

        // null = done (chan / chat are the chat to open); otherwise why not
        public static string Start(SqlConnection c, Inbox.Who w, string input, int line, out string chan, out string chat)
        {
            chan = chat = null; var s = w.Store;
            var d = WaChat.Phone(input); if (d == null) return "اكتب رقم موبايل صحيح، زي 01001234567.";
            if (d == s.WaNumber) return "ده رقم واتساب المتجر نفسه.";
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Chan FROM dbo.InboxChats WHERE StoreId=@s AND Chan LIKE 'wa%' AND ChatId=@c ORDER BY LastAt DESC", "@s", s.Id, "@c", d))
            { var old = cmd.ExecuteScalar() as string; if (old != null) { chan = old; chat = d; return null; } }
            if (!Usable(c, s, line)) line = FirstUsable(c, s);
            if (line < 0) return "واتساب المتجر مش مربوط أو مش شغال دلوقتي. اربطه الأول من «🔗 ربط بحساباتك» ← «واتساب» في لوحة التحكم.";
            if (!Web.Allow("inbox-start:" + s.Id, PerDay, TimeSpan.FromDays(1))) return "فتحتوا محادثات جديدة كتير النهارده. كمّلوا بكرة.";
            chan = Inbox.WaChan(line); chat = d;
            try
            {
                // the name from their orders (or the offers' list), so the chat shows who it is from the first moment
                using (var cmd = Db.Cmd(c, @"DECLARE @n NVARCHAR(100) = (SELECT TOP 1 Customer FROM dbo.CrmOrders WHERE StoreId=@s AND Phone=@c AND Customer IS NOT NULL AND Customer<>'' ORDER BY OrderedAt DESC);
                    IF @n IS NULL SET @n = (SELECT TOP 1 Name FROM dbo.BcContacts WHERE StoreId=@s AND Phone=@c AND Name IS NOT NULL AND Name<>'');
                    IF NOT EXISTS (SELECT 1 FROM dbo.InboxChats WHERE StoreId=@s AND Chan=@ch AND ChatId=@c)
                    INSERT INTO dbo.InboxChats(StoreId, Chan, ChatId, Name, LastAt, LastText, LastFrom, Unread, Status, AssignedTo) VALUES(@s, @ch, @c, @n, SYSUTCDATETIME(), N'', 3, 0, 'open', @a)",
                    "@s", s.Id, "@ch", chan, "@c", d, "@a", w.Owner ? (object)DBNull.Value : w.Id)) cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // the same click twice
            return null;
        }

        // what the search says about a number: who it is (from their orders), and whether a chat can start
        public static Dictionary<string, object> Suggest(SqlConnection c, Inbox.Who w, string q)
        {
            var digits = System.Text.RegularExpressions.Regex.Replace(ShopifyAdmin.ToLatinDigits(q ?? ""), @"\D", "");
            if (digits.Length < 10) return null;
            var d = WaChat.Phone(q); if (d == null || d == w.Store.WaNumber) return null;
            string name; int n;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Customer FROM dbo.CrmOrders WHERE StoreId=@s AND Phone=@p AND Customer IS NOT NULL AND Customer<>'' ORDER BY OrderedAt DESC; SELECT COUNT(*) FROM dbo.CrmOrders WHERE StoreId=@s AND Phone=@p AND Gone=0", "@s", w.Store.Id, "@p", d))
            using (var r = cmd.ExecuteReader()) { name = r.Read() ? r[0] as string : null; r.NextResult(); r.Read(); n = (int)r[0]; }
            return new Dictionary<string, object> { { "phone", d }, { "local", WaLine.Local(d) }, { "name", name }, { "orders", n }, { "can", FirstUsable(c, w.Store) >= 0 } };
        }

        // the customer's orders, newest first (6), with how many in all, delivered and returned
        public static Dictionary<string, object> Orders(SqlConnection c, Inbox.Who w, string chan, string chat)
        {
            int line; if (!Inbox.IsWa(chan, out line)) return null;
            var d = WaChat.Digits(chat); if (d == null) return null;
            var s = w.Store; var list = new List<Dictionary<string, object>>(); int all = 0, got = 0, back = 0; decimal paid = 0;
            using (var cmd = Db.Cmd(c, @"SELECT TOP 6 o.Source, o.OrderId, o.OrderName, o.Total, o.Currency, o.Status, o.OrderedAt, o.Items, so.Status AS ShopStatus
                FROM dbo.CrmOrders o LEFT JOIN dbo.ShopOrders so ON o.Source='shop' AND so.StoreId=o.StoreId AND so.Id=TRY_CAST(o.OrderId AS BIGINT)
                WHERE o.StoreId=@s AND o.Phone=@p AND o.Gone=0 ORDER BY o.OrderedAt DESC;
                SELECT COUNT(*), ISNULL(SUM(CASE WHEN Status='delivered' THEN 1 ELSE 0 END),0), ISNULL(SUM(CASE WHEN Status='returned' THEN 1 ELSE 0 END),0), ISNULL(SUM(CASE WHEN Status='delivered' THEN Total ELSE 0 END),0) FROM dbo.CrmOrders WHERE StoreId=@s AND Phone=@p AND Gone=0", "@s", s.Id, "@p", d))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    string src = (string)r["Source"], id = (string)r["OrderId"];
                    var x = new Dictionary<string, object> {
                        { "src", src }, { "id", id }, { "name", r["OrderName"] as string ?? ("#" + id) }, { "total", r["Total"] is decimal ? (object)(decimal)r["Total"] : null }, { "cur", r["Currency"] as string ?? "" },
                        { "st", r["ShopStatus"] as string ?? (string)r["Status"] }, { "at", Inbox.Iso((DateTime)r["OrderedAt"]) }, { "items", r["Items"] as string ?? "" } };
                    // where the owner opens it in the dashboard (an employee of the inbox has no dashboard)
                    if (w.Owner && !w.Admin) x["link"] = src == "shop" ? "dashboard.html#order/" + id : "dashboard.html#customers/" + d;
                    list.Add(x);
                }
                r.NextResult(); r.Read(); all = (int)r[0]; got = (int)r[1]; back = (int)r[2]; paid = (decimal)r[3];
            }
            // «زبايني» beside the chat (the user, 2026-12-08): the owner's mark and note on this customer, and why to look before shipping
            // (the returns, when the plan has them). The team sees them too: they're the ones answering him.
            string mark = null, note = null, risk = "";
            if (!w.Admin && PlanGate.Allows(c, s, Crm.Feature))
            {
                var key = Crm.Norm(d) ?? d;
                using (var cmd = Db.Cmd(c, "SELECT Mark, Note FROM dbo.CrmNotes WHERE StoreId=@s AND Phone=@p", "@s", s.Id, "@p", key))
                using (var r = cmd.ExecuteReader()) if (r.Read()) { mark = r["Mark"] as string; note = r["Note"] as string; }
                if (string.IsNullOrWhiteSpace(note)) note = null;
                risk = Crm.RiskLine(c, s, d);
            }
            bool known = all > 0 || mark != null || note != null;
            return new Dictionary<string, object> { { "list", list }, { "all", all }, { "got", got }, { "back", back }, { "paid", paid },
                { "mark", mark }, { "note", note }, { "risk", risk },
                { "file", w.Owner && !w.Admin && known ? "dashboard.html#customers/" + d : null } };
        }
    }
}
