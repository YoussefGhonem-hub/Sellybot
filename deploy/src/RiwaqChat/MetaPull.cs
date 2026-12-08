// Messenger customers for «زبايني» and «ابعت عرض» (the user, 2026-12-07: «نسحب كل الزباين اللي كلموه على الماسنجر ونضيفها اوتوماتيك
// بعد ما يربط الماسنجر علشان لو عايز يبعت عرض يبعته»). dbo.MetaContacts keeps everyone who ever wrote to the store's Page:
//   - pulled once the Page is linked (MetaApp.Save → Queue): GET /<page>/conversations?platform=messenger, 50 a page, following the
//     cursor; Meta's «too many requests» or a run's end keeps the cursor (MetaLinks.PullAfter) and the jobs go on later (Due)
//   - every message the customer sends after that (Offers.FbSeen from the webhook)
//   - unlinking the Page deletes them (privacy.html#meta-delete), like its messages
// LastAt = the customer's OWN last message, never the Page's reply: Meta lets a Page send something (an offer too) only within
// 24 hours of it (the standard messaging window, Messenger Platform policy), so the «📘 ماسنجر» audience is who wrote in the last
// 23 hours and the send checks again (Offers). A pulled chat whose last 5 messages are all the Page's has no LastAt: never in it.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class MetaPull
    {
        const int PerPage = 50, PagesPerRun = 40;   // 2,000 chats a run; the rest in the next one
        const int Msgs = 20;                        // each chat's last messages, for «محادثاتي»
        static readonly ConcurrentDictionary<int, byte> Running = new ConcurrentDictionary<int, byte>();

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = Db.Cmd(c, @"IF OBJECT_ID('dbo.MetaContacts') IS NULL
  CREATE TABLE dbo.MetaContacts(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Channel NVARCHAR(4) NOT NULL, Psid NVARCHAR(20) NOT NULL, Name NVARCHAR(100) NULL,
    LastAt DATETIME2 NULL, SeenAt DATETIME2 NULL, AddedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), Source NVARCHAR(6) NOT NULL DEFAULT 'msg',
    StoppedAt DATETIME2 NULL, StopWhy NVARCHAR(8) NULL,
    PRIMARY KEY (StoreId, Channel, Psid));
IF COL_LENGTH('dbo.MetaLinks', 'PullAfter') IS NULL ALTER TABLE dbo.MetaLinks ADD PullAt DATETIME2 NULL, PullAfter NVARCHAR(400) NULL, PullCount INT NULL, PullNote NVARCHAR(300) NULL;
IF COL_LENGTH('dbo.Broadcasts', 'FbPic') IS NULL ALTER TABLE dbo.Broadcasts ADD FbPic NVARCHAR(40) NULL;"))
                cmd.ExecuteNonQuery();
            // once: the Messenger chats there already are, and every linked Page pulled by the jobs
            using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'fb-contacts')
BEGIN
  INSERT INTO dbo.MetaContacts(StoreId, Channel, Psid, Name, LastAt, SeenAt)
    SELECT StoreId, 'fb', ChatId, LEFT(Name, 100), LastCustomerAt, LastAt FROM dbo.InboxChats WHERE Chan = 'fb' AND LEN(ChatId) <= 20 AND LastCustomerAt IS NOT NULL;
  UPDATE dbo.MetaLinks SET PullAfter = '' WHERE Channel = 'fb';
  INSERT INTO dbo.Migrations(Name) VALUES ('fb-contacts');
END")) cmd.ExecuteNonQuery();
            // once (2026-12-08, «اول ما يتم ربط الماسنجر كل اللي على الماسنجر يظهروا» in «محادثاتي», «ويظهر اسم الزبون»): the names
            // already pulled on the chats there are, and every linked Page pulled again so its chats come in with their messages
            using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'fb-inbox')
BEGIN
  UPDATE i SET ProfileName = m.Name FROM dbo.InboxChats i JOIN dbo.MetaContacts m ON m.StoreId = i.StoreId AND m.Channel = 'fb' AND m.Psid = i.ChatId
    WHERE i.Chan = 'fb' AND i.ProfileName IS NULL AND m.Name IS NOT NULL;
  UPDATE dbo.MetaLinks SET PullAfter = '', PullAt = NULL WHERE Channel = 'fb';
  INSERT INTO dbo.Migrations(Name) VALUES ('fb-inbox');
END")) cmd.ExecuteNonQuery();
        }

        // after a Page is linked, or the owner's «🔄 اسحبهم تاني»: from the start, now (the jobs go on if this run stops)
        public static void Queue(int storeId)
        {
            try
            {
                using (var c = Db.Open())
                using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaLinks SET PullAfter='', PullNote=NULL WHERE StoreId=@s AND Channel='fb'", "@s", storeId)) cmd.ExecuteNonQuery();
                HostingEnvironment.QueueBackgroundWorkItem(ct => Run(storeId, ct));
            }
            catch (Exception ex) { Log.Error(ex); }   // outside a hosted request: the jobs pick it up
        }

        // the jobs (Jobs.cs, lane "due"): Pages still being pulled, 20 minutes after their last try
        public static async Task Due(CancellationToken ct)
        {
            var ids = new List<int>();
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, "SELECT TOP 3 StoreId FROM dbo.MetaLinks WHERE Channel='fb' AND PullAfter IS NOT NULL AND (PullAt IS NULL OR PullAt < DATEADD(MINUTE,-20,SYSUTCDATETIME())) ORDER BY PullAt"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
            foreach (var id in ids) { if (ct.IsCancellationRequested) return; await Run(id, ct); }
        }

        // One run: up to PagesPerRun pages from the kept cursor. No database connection is held while Facebook answers (030d7fa).
        public static async Task Run(int storeId, CancellationToken ct)
        {
            if (!Running.TryAdd(storeId, 0)) return;
            try
            {
                MetaLink link; MetaCreds k; string after;
                using (var c = Db.Open())
                {
                    link = MetaApp.Link(c, storeId, MetaApp.Fb); k = link == null ? null : MetaApp.ForLink(c, link);
                    using (var cmd = Db.Cmd(c, "SELECT PullAfter FROM dbo.MetaLinks WHERE StoreId=@s AND Channel='fb'", "@s", storeId)) after = cmd.ExecuteScalar() as string;
                    if (link == null || after == null) return;
                    if (link.Token == null || k == null) { Stop(c, storeId, "المسنجر مش مربوط صح. اربطه تاني من «مسنجر وإنستجرام»."); return; }
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaLinks SET PullAt=SYSUTCDATETIME() WHERE StoreId=@s AND Channel='fb'", "@s", storeId)) cmd.ExecuteNonQuery();
                }
                string page = MetaApp.PageOf(link) ?? link.AccountId;
                for (int n = 0; n < PagesPerRun && !ct.IsCancellationRequested; n++)
                {
                    JsonElement root;
                    try
                    {
                        root = await MetaApp.Call(HttpMethod.Get, Uri.EscapeDataString(page) + "/conversations?platform=messenger&limit=" + PerPage +
                            "&fields=" + Uri.EscapeDataString("participants,updated_time,messages.limit(" + Msgs + "){id,message,from,created_time}") +
                            (after.Length > 0 ? "&after=" + Uri.EscapeDataString(after) : ""), link.Token, k.Secret);
                    }
                    catch (MetaException ex)
                    {
                        using (var c = Db.Open())
                        {
                            bool busy = ex.Code == 4 || ex.Code == 17 || ex.Code == 32 || ex.Code == 613 || ex.Code == 80006 || ex.Status == 429 || ex.Status >= 500 || ex.Status == 0;
                            if (busy) Note(c, storeId, "فيسبوك بيقول الطلبات كتير دلوقتي، هنكمّل سحب الزباين لوحدنا بعد شوية.");
                            else Stop(c, storeId, ex.Message);   // a permission, the token: «اربط تاني» says what to do
                        }
                        return;
                    }
                    var people = Read(root, page);
                    string next = null; JsonElement paging, cursors;
                    if (root.TryGetProperty("paging", out paging) && paging.ValueKind == JsonValueKind.Object && paging.TryGetProperty("next", out _)
                        && paging.TryGetProperty("cursors", out cursors) && cursors.ValueKind == JsonValueKind.Object) next = WaJson.S(cursors, "after");
                    using (var c = Db.Open())
                    {
                        foreach (var p in people) { Keep(c, storeId, p); Inbox.Pulled(c, storeId, p.Psid, p.Name, p.LastAt, p.SeenAt, p.Msgs); }
                        using (var cmd = Db.Cmd(c, @"UPDATE dbo.MetaLinks SET PullAfter=@a, PullAt=SYSUTCDATETIME(), PullNote=NULL,
                                PullCount=(SELECT COUNT(*) FROM dbo.MetaContacts WHERE StoreId=@s AND Channel='fb') WHERE StoreId=@s AND Channel='fb'",
                            "@s", storeId, "@a", (object)next ?? DBNull.Value)) cmd.ExecuteNonQuery();
                    }
                    if (string.IsNullOrEmpty(next)) { Crm.Forget(storeId); return; }   // all of them
                    after = next;
                }
                Crm.Forget(storeId);
            }
            catch (Exception ex) { Log.Error(ex); }
            finally { byte b; Running.TryRemove(storeId, out b); }
        }

        public class Person { public string Psid, Name; public DateTime? LastAt, SeenAt; public List<Inbox.PulledMsg> Msgs = new List<Inbox.PulledMsg>(); }

        // a page of conversations: the person in each (not the Page), their name, the chat's last activity and their own last message
        public static List<Person> Read(JsonElement root, string page)
        {
            var list = new List<Person>(); JsonElement data;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("data", out data) || data.ValueKind != JsonValueKind.Array) return list;
            foreach (var conv in data.EnumerateArray())
            {
                JsonElement parts, pd, msgs, md;
                if (!conv.TryGetProperty("participants", out parts) || !parts.TryGetProperty("data", out pd) || pd.ValueKind != JsonValueKind.Array) continue;
                var who = pd.EnumerateArray().Select(x => new { Id = WaJson.S(x, "id"), Name = WaJson.S(x, "name") }).FirstOrDefault(x => !string.IsNullOrEmpty(x.Id) && x.Id != page);
                if (who == null || who.Id.Length > 20) continue;
                var p = new Person { Psid = who.Id, Name = MetaApp.Cut((who.Name ?? "").Trim(), 100), SeenAt = Time(WaJson.S(conv, "updated_time")) };
                if (string.IsNullOrEmpty(p.Name)) p.Name = null;
                if (conv.TryGetProperty("messages", out msgs) && msgs.TryGetProperty("data", out md) && md.ValueKind == JsonValueKind.Array)
                    foreach (var m in md.EnumerateArray())   // newest first: the first one he wrote is his last
                    {
                        JsonElement from;
                        bool his = m.TryGetProperty("from", out from) && from.ValueKind == JsonValueKind.Object && WaJson.S(from, "id") == p.Psid;
                        var at = Time(WaJson.S(m, "created_time"));
                        if (his && !p.LastAt.HasValue) p.LastAt = at;
                        if (at.HasValue) p.Msgs.Add(new Inbox.PulledMsg { Mid = WaJson.S(m, "id"), Text = WaJson.S(m, "message"), FromCustomer = his, At = at.Value });
                    }
                list.Add(p);
            }
            return list;
        }

        static DateTime? Time(string iso)
        {
            DateTimeOffset t;
            return !string.IsNullOrEmpty(iso) && DateTimeOffset.TryParse(iso, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal, out t) ? t.UtcDateTime : (DateTime?)null;
        }

        // a pulled person: new ones in, known ones keep the newest times and a name they had
        static void Keep(SqlConnection c, int storeId, Person p)
        {
            try
            {
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.MetaContacts SET Name=ISNULL(Name, @n),
                        LastAt=CASE WHEN @l IS NOT NULL AND (LastAt IS NULL OR @l > LastAt) THEN @l ELSE LastAt END,
                        SeenAt=CASE WHEN @v IS NOT NULL AND (SeenAt IS NULL OR @v > SeenAt) THEN @v ELSE SeenAt END
                    WHERE StoreId=@s AND Channel='fb' AND Psid=@p;
                    IF @@ROWCOUNT = 0 INSERT INTO dbo.MetaContacts(StoreId, Channel, Psid, Name, LastAt, SeenAt, Source) VALUES(@s, 'fb', @p, @n, @l, @v, 'pull');",
                    "@s", storeId, "@p", p.Psid, "@n", (object)p.Name ?? DBNull.Value, "@l", (object)p.LastAt ?? DBNull.Value, "@v", (object)p.SeenAt ?? DBNull.Value))
                    cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // the same person's message came in that moment
        }

        static void Note(SqlConnection c, int storeId, string note)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaLinks SET PullNote=@n, PullAt=SYSUTCDATETIME() WHERE StoreId=@s AND Channel='fb'", "@s", storeId, "@n", MetaApp.Cut(note, 300))) cmd.ExecuteNonQuery();
        }
        static void Stop(SqlConnection c, int storeId, string note)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaLinks SET PullAfter=NULL, PullNote=@n, PullAt=SYSUTCDATETIME() WHERE StoreId=@s AND Channel='fb'", "@s", storeId, "@n", MetaApp.Cut(note, 300))) cmd.ExecuteNonQuery();
        }

        // for the Messenger page: how many are kept, whether a pull is still going, and why it stopped
        public static Dictionary<string, object> State(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, @"SELECT l.PullAfter, l.PullAt, l.PullNote, (SELECT COUNT(*) FROM dbo.MetaContacts m WHERE m.StoreId=@s AND m.Channel='fb'),
                    (SELECT COUNT(*) FROM dbo.MetaContacts m WHERE m.StoreId=@s AND m.Channel='fb' AND m.StoppedAt IS NULL AND m.LastAt > DATEADD(HOUR,-23,SYSUTCDATETIME()))
                FROM dbo.MetaLinks l WHERE l.StoreId=@s AND l.Channel='fb'", "@s", storeId))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                return new Dictionary<string, object> { { "pulling", !r.IsDBNull(0) }, { "at", r.IsDBNull(1) ? "" : DateTime.SpecifyKind(r.GetDateTime(1), DateTimeKind.Utc).ToString("o") },
                    { "note", r.IsDBNull(2) ? "" : r.GetString(2) }, { "count", r.GetInt32(3) }, { "now", r.GetInt32(4) } };
            }
        }
    }
}
