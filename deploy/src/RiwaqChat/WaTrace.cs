// «🩺 مشاكل الواتساب» (the user, 2026-11-30: a customer's sticker got no answer and nobody could tell why): every WhatsApp message
// that reaches us leaves a line here, and so does the assistant's answer or the reason there was none (the service ended, the
// owner is talking, the month's balance, another bot, the send failed...). admin.html reads it per store (SuperAdmin "wa-trace").
// A message that isn't here at all never reached us: our WhatsApp server or Wapilot didn't pass it on.
// Kept 14 days. Never in the way of the message itself: every write swallows its own errors.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;

namespace RiwaqChat
{
    public static class WaTrace
    {
        const string Schema = @"
IF OBJECT_ID('dbo.WaTrace') IS NULL
BEGIN
  CREATE TABLE dbo.WaTrace(Id BIGINT IDENTITY(1,1) PRIMARY KEY, StoreId INT NULL, Line INT NOT NULL DEFAULT 0, ChatId NVARCHAR(100) NULL,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), Kind NVARCHAR(20) NULL, Preview NVARCHAR(120) NULL, Outcome NVARCHAR(24) NOT NULL, Detail NVARCHAR(400) NULL);
  CREATE INDEX IX_WaTrace_Store ON dbo.WaTrace(StoreId, Id DESC);
END
-- once (2026-12-09): another bot no longer switches the assistant off in a chat (BotLoop.cs), so the chats it switched off come back on
IF OBJECT_ID('dbo.Migrations') IS NOT NULL AND OBJECT_ID('dbo.InboxChats') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'botloop-on')
BEGIN
  UPDATE i SET BotOff = 0 FROM dbo.InboxChats i
    WHERE i.BotOff = 1 AND EXISTS (SELECT 1 FROM dbo.WaTrace t WHERE t.StoreId = i.StoreId AND t.ChatId = i.ChatId AND i.Chan = 'wa' + CAST(t.Line AS NVARCHAR(10)) AND t.Outcome = 'bot_loop');
  INSERT INTO dbo.Migrations(Name) VALUES ('botloop-on');
END";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        // what isn't a problem: the message came in and went to the assistant, it answered, or it was meant to stay quiet
        public static readonly HashSet<string> Fine = new HashSet<string> { "in", "sent", "confirm", "optout", "owner", "shop_add", "voice", "closing", "repeat" };   // repeat: the same reply not sent twice (Turns.Repeat)

        public static void Add(SqlConnection c, int? storeId, int line, string chat, string kind, string preview, string outcome, string detail = null)
        {
            try
            {
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.WaTrace(StoreId, Line, ChatId, Kind, Preview, Outcome, Detail) VALUES (@s, @l, @c, @k, @p, @o, @d)",
                    "@s", (object)storeId ?? DBNull.Value, "@l", line, "@c", (object)Cut(chat, 100) ?? DBNull.Value, "@k", (object)Cut(kind, 20) ?? DBNull.Value,
                    "@p", (object)Cut((preview ?? "").Replace("\n", " "), 120) ?? DBNull.Value, "@o", Cut(outcome, 24), "@d", (object)Cut(detail, 400) ?? DBNull.Value))
                    cmd.ExecuteNonQuery();
                if (new Random().Next(400) == 0)
                    using (var cmd = Db.Cmd(c, "DELETE TOP (5000) FROM dbo.WaTrace WHERE At < DATEADD(DAY, -14, SYSUTCDATETIME())")) cmd.ExecuteNonQuery();
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        // from the background reply, with its own short connection
        public static void Add(int storeId, int line, string chat, string outcome, string detail = null)
        {
            try { using (var c = Db.Open()) Add(c, storeId, line, chat, null, null, outcome, detail); }
            catch (Exception ex) { Log.Error(ex); }
        }

        static string Cut(string s, int n) { return s == null ? null : s.Length > n ? s.Substring(0, n) : s; }

        // the admin: a store's last lines (all, or the problems only), optionally one chat (digits of the number)
        public static Dictionary<string, object> Json(SqlConnection c, int storeId, bool problems, string q)
        {
            string digits = System.Text.RegularExpressions.Regex.Replace(ShopifyAdmin.ToLatinDigits(q ?? ""), @"\D", "").TrimStart('0');
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 300 Id, Line, ChatId, At, Kind, Preview, Outcome, Detail FROM dbo.WaTrace WHERE StoreId=@s"
                + (problems ? " AND Outcome NOT IN ('in','sent','confirm','optout','owner','shop_add','voice')" : "")
                + (digits.Length >= 3 ? " AND ChatId LIKE @q" : "") + " ORDER BY Id DESC", "@s", storeId, "@q", "%" + digits + "%"))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    list.Add(new Dictionary<string, object> { { "id", r["Id"] }, { "line", r["Line"] }, { "chat", r["ChatId"] as string ?? "" }, { "at", Billing.Iso(r["At"]) },
                        { "kind", r["Kind"] as string ?? "" }, { "text", r["Preview"] as string ?? "" }, { "outcome", (string)r["Outcome"] }, { "detail", r["Detail"] as string ?? "" } });
            int unrouted;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.WaTrace WHERE StoreId IS NULL AND At > DATEADD(DAY, -1, SYSUTCDATETIME())")) unrouted = (int)cmd.ExecuteScalar();
            return new Dictionary<string, object> { { "rows", list }, { "unrouted24h", unrouted } };
        }
    }
}
