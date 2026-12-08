// «زبايني» phase 2 (the user, 2026-12-08: «CRM للتاجر يتابع بيه زباينه»): the customer's stage, who in the team looks after him,
// and follow-ups («كلّم الزبون ده يوم كذا») with a WhatsApp reminder to the owner when they're due.
//
//   Stages: مهتم (lead) · بنتكلم (talk) · مستني رده (wait) · اشترى (won) · مااشتراش (lost). Nobody has to file anyone: a customer
//   with an order is «اشترى», anyone else «مهتم», until the owner moves him. The owner's move holds until the next order, which makes him
//   «اشترى» again (StageAt older than the last order). CrmPeople keeps the owner's move and the person in charge.
//   In charge (StaffId): one of «محادثاتي»'s team (InboxStaff). Setting it hands his chats to that person (InboxChats.AssignedTo), and
//   a new chat from him goes to them too (Inbox.Touch). 0 / null = the owner.
//   Follow-ups (CrmTasks): what to do, when, for whom. At the time (outside the quiet hours) the owner gets one WhatsApp from the store's
//   number and a 🔔 («handoff», the kind for «a customer needs you»); the team member sees it in «محادثاتي» over the chat.
// Keys are «زبايني»'s: the number (2010…) or «fb:<psid>» for a Messenger customer. Nothing here is shared between stores.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RiwaqChat
{
    public static class CrmPlus
    {
        public static readonly string[] Stages = { "lead", "talk", "wait", "won", "lost" };
        public static readonly Dictionary<string, string> StageNames = new Dictionary<string, string> {
            { "lead", "مهتم" }, { "talk", "بنتكلم" }, { "wait", "مستني رده" }, { "won", "اشترى" }, { "lost", "مااشتراش" } };
        public const int MaxOpenTasks = 30, TaskText = 300;

        const string Schema = @"
IF OBJECT_ID('dbo.CrmPeople') IS NULL
  CREATE TABLE dbo.CrmPeople(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Pkey NVARCHAR(40) NOT NULL,
    Stage NVARCHAR(10) NULL, StageAt DATETIME2 NULL, StaffId INT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY (StoreId, Pkey));
IF OBJECT_ID('dbo.CrmTasks') IS NULL
BEGIN
  CREATE TABLE dbo.CrmTasks(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Pkey NVARCHAR(40) NOT NULL,
    Text NVARCHAR(300) NOT NULL, DueAt DATETIME2 NOT NULL, StaffId INT NULL,
    Done BIT NOT NULL DEFAULT 0, DoneAt DATETIME2 NULL, DoneBy NVARCHAR(100) NULL,
    Reminded NVARCHAR(10) NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_CrmTasks_Open ON dbo.CrmTasks(StoreId, Done, DueAt) INCLUDE (Pkey, StaffId);
  CREATE INDEX IX_CrmTasks_Due ON dbo.CrmTasks(DueAt) INCLUDE (StoreId) WHERE Done = 0 AND Reminded IS NULL;
END";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        // ---------- keys ----------
        // a key as the page sends it: a number (any way it's written) or fb:<digits>; null when it's neither
        public static string Key(string raw)
        {
            raw = (raw ?? "").Trim();
            if (raw.StartsWith("fb:")) return Regex.IsMatch(raw, @"^fb:\d{5,30}$") ? raw : null;
            return Crm.Norm(raw);
        }
        static string Digits(string key) { return key != null && !key.StartsWith("fb:") ? key : null; }

        // the stage people see: the owner's move until a newer order; else an order = «اشترى», anyone else «مهتم»
        public static string StageOf(Crm.Person p)
        {
            if (!string.IsNullOrEmpty(p.Stage) && (p.LastOrder == null || (p.StageAt.HasValue && p.StageAt.Value >= p.LastOrder.Value))) return p.Stage;
            return p.Orders > 0 ? "won" : "lead";
        }

        // ---------- what Crm.Load adds to everyone ----------
        public static void Fill(SqlConnection c, int storeId, List<Crm.Person> list)
        {
            var by = new Dictionary<string, Crm.Person>();
            foreach (var p in list) by[p.Phone] = p;
            using (var cmd = Db.Cmd(c, "SELECT Pkey, Stage, StageAt, StaffId FROM dbo.CrmPeople WHERE StoreId=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    Crm.Person p; if (!by.TryGetValue((string)r["Pkey"], out p)) continue;
                    p.Stage = r["Stage"] as string; p.StageAt = Utc(r["StageAt"]); p.StaffId = r["StaffId"] == DBNull.Value ? (int?)null : (int)r["StaffId"];
                }
            using (var cmd = Db.Cmd(c, "SELECT Pkey, COUNT(*) AS N, MIN(DueAt) AS D FROM dbo.CrmTasks WHERE StoreId=@s AND Done=0 GROUP BY Pkey", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    Crm.Person p; if (!by.TryGetValue((string)r["Pkey"], out p)) continue;
                    p.TasksOpen = Convert.ToInt32(r["N"]); p.TaskDue = Utc(r["D"]);
                }
        }

        // ---------- the owner's moves ----------
        public static void SetStage(SqlConnection c, int storeId, string key, string stage)
        {
            if (stage.Length > 0 && !Stages.Contains(stage)) throw new BadRequestException("المرحلة دي مش موجودة.");
            using (var cmd = Db.Cmd(c, @"MERGE dbo.CrmPeople WITH (HOLDLOCK) AS t USING (SELECT @s AS S, @k AS K) AS x ON t.StoreId=x.S AND t.Pkey=x.K
                WHEN MATCHED THEN UPDATE SET Stage=@st, StageAt=CASE WHEN @st IS NULL THEN NULL ELSE SYSUTCDATETIME() END, UpdatedAt=SYSUTCDATETIME()
                WHEN NOT MATCHED AND @st IS NOT NULL THEN INSERT (StoreId, Pkey, Stage, StageAt) VALUES (@s, @k, @st, SYSUTCDATETIME());",
                "@s", storeId, "@k", key, "@st", stage.Length == 0 ? (object)DBNull.Value : stage)) cmd.ExecuteNonQuery();
            Crm.Forget(storeId);
        }

        // who in the team looks after him (0 = the owner): his chats go to them now, and new ones later (Inbox.Touch)
        public static void Assign(SqlConnection c, int storeId, string key, int staff)
        {
            if (staff > 0 && !Inbox.Team(c, storeId).Any(x => x.Id == staff)) throw new BadRequestException("الشخص ده مش في فريق «محادثاتي».");
            object v = staff > 0 ? (object)staff : DBNull.Value;
            using (var cmd = Db.Cmd(c, @"MERGE dbo.CrmPeople WITH (HOLDLOCK) AS t USING (SELECT @s AS S, @k AS K) AS x ON t.StoreId=x.S AND t.Pkey=x.K
                WHEN MATCHED THEN UPDATE SET StaffId=@f, UpdatedAt=SYSUTCDATETIME()
                WHEN NOT MATCHED THEN INSERT (StoreId, Pkey, StaffId) VALUES (@s, @k, @f);", "@s", storeId, "@k", key, "@f", v)) cmd.ExecuteNonQuery();
            // his chats: every WhatsApp line by his number, or his Messenger chat
            string d = Digits(key);
            using (var cmd = d != null
                ? Db.Cmd(c, "UPDATE dbo.InboxChats SET AssignedTo=@f WHERE StoreId=@s AND Chan LIKE 'wa%' AND ChatId=@c", "@s", storeId, "@c", d, "@f", v)
                : Db.Cmd(c, "UPDATE dbo.InboxChats SET AssignedTo=@f WHERE StoreId=@s AND Chan='fb' AND ChatId=@c", "@s", storeId, "@c", key.Substring(3), "@f", v)) cmd.ExecuteNonQuery();
            Crm.Forget(storeId);
        }

        // the person in charge of a new chat (Inbox.Touch): null = nobody set
        // the «زبايني» key of an inbox chat: fb:<psid> or the phone; null for channels without one
        public static string ChatKey(string chan, string chat)
        {
            if (string.IsNullOrEmpty(chan) || string.IsNullOrEmpty(chat)) return null;
            if (chan == "fb") return "fb:" + chat;
            if (chan.StartsWith("wa")) { var n = Crm.Norm(chat); return string.IsNullOrEmpty(n) ? null : n; }
            return null;
        }

        public static int? StaffFor(SqlConnection c, int storeId, string chan, string chat)
        {
            string key = ChatKey(chan, chat);
            if (key == null) return null;
            using (var cmd = Db.Cmd(c, "SELECT StaffId FROM dbo.CrmPeople WHERE StoreId=@s AND Pkey=@k AND StaffId IS NOT NULL", "@s", storeId, "@k", key))
            { var v = cmd.ExecuteScalar(); return v is int ? (int?)v : null; }
        }

        // ---------- «محادثاتي»: the stage and the open follow-ups over the chat (owner and team) ----------
        public static Dictionary<string, object> ChatBox(SqlConnection c, Inbox.Who w, string chan, string chat)
        {
            if (w.Admin) return null;
            var key = ChatKey(chan, chat); if (key == null) return null;
            var s = w.Store; if (!PlanGate.Allows(c, s, Crm.Feature)) return null;
            var p = Crm.Load(c, s).FirstOrDefault(x => x.Phone == key);
            string stage = p != null ? StageOf(p) : "lead";
            if (p == null)
                using (var cmd = Db.Cmd(c, "SELECT Stage FROM dbo.CrmPeople WHERE StoreId=@s AND Pkey=@k", "@s", s.Id, "@k", key))
                { var v = cmd.ExecuteScalar() as string; if (!string.IsNullOrEmpty(v)) stage = v; }
            var open = TasksOf(c, s.Id, key).Where(t => !(bool)t["done"]).ToList();
            foreach (var t in open) t["mine"] = w.Owner || (int)t["staff"] == 0 || (int)t["staff"] == w.Id;
            return new Dictionary<string, object> { { "key", key }, { "stage", stage }, { "stageName", StageNames[stage] }, { "tasks", open },
                { "stages", Stages.Select(x => new Dictionary<string, object> { { "id", x }, { "name", StageNames[x] } }).ToList() } };
        }

        // ---------- follow-ups ----------
        public static long AddTask(SqlConnection c, int storeId, string key, string text, DateTime dueUtc, int staff)
        {
            text = (text ?? "").Trim(); if (text.Length == 0) throw new BadRequestException("اكتب هتعمل إيه، مثلًا «كلّمه عن العرض الجديد».");
            if (text.Length > TaskText) text = text.Substring(0, TaskText);
            if (dueUtc < DateTime.UtcNow.AddDays(-1) || dueUtc > DateTime.UtcNow.AddYears(1)) throw new BadRequestException("اختار ميعاد من النهارده لحد سنة قدّام.");
            if (staff > 0 && !Inbox.Team(c, storeId).Any(x => x.Id == staff)) throw new BadRequestException("الشخص ده مش في فريق «محادثاتي».");
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.CrmTasks WHERE StoreId=@s AND Pkey=@k AND Done=0", "@s", storeId, "@k", key))
                if ((int)cmd.ExecuteScalar() >= MaxOpenTasks) throw new BadRequestException("الزبون ده عليه متابعات كتير مفتوحة. علّم على اللي خلص الأول.");
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.CrmTasks(StoreId, Pkey, Text, DueAt, StaffId) OUTPUT INSERTED.Id VALUES (@s, @k, @t, @d, @f)",
                "@s", storeId, "@k", key, "@t", text, "@d", dueUtc, "@f", staff > 0 ? (object)staff : DBNull.Value))
            {
                var id = (long)cmd.ExecuteScalar(); Crm.Forget(storeId); return id;
            }
        }

        // done / open again (by: who did it, for the record); false = no such follow-up in this store (or not theirs, for a team member)
        public static bool SetDone(SqlConnection c, int storeId, long id, bool done, string by, int? onlyStaff = null)
        {
            int n;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.CrmTasks SET Done=@d, DoneAt=CASE WHEN @d=1 THEN SYSUTCDATETIME() END, DoneBy=CASE WHEN @d=1 THEN @b END WHERE Id=@i AND StoreId=@s" +
                (onlyStaff.HasValue ? " AND (StaffId=@f OR StaffId IS NULL)" : ""), "@d", done, "@b", (object)by ?? DBNull.Value, "@i", id, "@s", storeId, "@f", onlyStaff ?? 0)) n = cmd.ExecuteNonQuery();
            Crm.Forget(storeId); return n > 0;
        }
        public static bool Delete(SqlConnection c, int storeId, long id)
        {
            int n; using (var cmd = Db.Cmd(c, "DELETE FROM dbo.CrmTasks WHERE Id=@i AND StoreId=@s", "@i", id, "@s", storeId)) n = cmd.ExecuteNonQuery();
            Crm.Forget(storeId); return n > 0;
        }

        static Dictionary<int, string> Names(SqlConnection c, int storeId) { return Inbox.Team(c, storeId).ToDictionary(x => x.Id, x => x.Name); }
        public static List<Dictionary<string, object>> StaffList(SqlConnection c, int storeId) { return Inbox.Team(c, storeId).Select(x => new Dictionary<string, object> { { "id", x.Id }, { "name", x.Name } }).ToList(); }

        static Dictionary<string, object> TaskJson(SqlDataReader r, Dictionary<int, string> names, DateTime now)
        {
            int? f = r["StaffId"] == DBNull.Value ? (int?)null : (int)r["StaffId"]; string n;
            var due = Utc(r["DueAt"]).Value; bool done = (bool)r["Done"];
            return new Dictionary<string, object> { { "id", r["Id"] }, { "key", r["Pkey"] }, { "text", r["Text"] }, { "due", Iso(due) }, { "late", !done && due <= now },
                { "staff", f ?? 0 }, { "staffName", f.HasValue ? (names.TryGetValue(f.Value, out n) ? n : "حد من الفريق") : "" }, { "done", done },
                { "doneAt", Iso(Utc(r["DoneAt"])) }, { "doneBy", r["DoneBy"] as string ?? "" } };
        }

        // one customer's follow-ups: the open ones (soonest first), then the last 5 done
        public static List<Dictionary<string, object>> TasksOf(SqlConnection c, int storeId, string key)
        {
            var names = Names(c, storeId); var now = DateTime.UtcNow; var l = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, @"SELECT * FROM (SELECT TOP 30 * FROM dbo.CrmTasks WHERE StoreId=@s AND Pkey=@k AND Done=0 ORDER BY DueAt) a
                UNION ALL SELECT * FROM (SELECT TOP 5 * FROM dbo.CrmTasks WHERE StoreId=@s AND Pkey=@k AND Done=1 ORDER BY DoneAt DESC) b", "@s", storeId, "@k", key))
            using (var r = cmd.ExecuteReader()) while (r.Read()) l.Add(TaskJson(r, names, now));
            return l;
        }

        // the follow-ups due by the end of today (Cairo) and the late ones; staff = only theirs (and nobody's)
        public static List<Dictionary<string, object>> Today(SqlConnection c, StoreInfo s, List<Crm.Person> all, int? staff = null, int max = 50)
        {
            var names = Names(c, s.Id); var now = DateTime.UtcNow; var l = new List<Dictionary<string, object>>();
            var by = all == null ? null : all.GroupBy(p => p.Phone).ToDictionary(g => g.Key, g => g.First());
            using (var cmd = Db.Cmd(c, "SELECT TOP (@m) * FROM dbo.CrmTasks WHERE StoreId=@s AND Done=0 AND DueAt < @e" + (staff.HasValue ? " AND (StaffId=@f OR StaffId IS NULL)" : "") + " ORDER BY DueAt",
                "@m", max, "@s", s.Id, "@e", EndOfToday(), "@f", staff ?? 0))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var t = TaskJson(r, names, now); string key = (string)t["key"]; Crm.Person p = null;
                    if (by != null) by.TryGetValue(key, out p);
                    t["name"] = p != null && !string.IsNullOrEmpty(p.Name) ? p.Name : key.StartsWith("fb:") ? "زبون ماسنجر" : WaLine.Local(key);
                    t["fb"] = key.StartsWith("fb:");
                    l.Add(t);
                }
            return l;
        }

        // the end of today in Cairo, as UTC
        public static DateTime EndOfToday()
        {
            var next = DateTime.ParseExact(ShopPromo.Local(DateTime.UtcNow).Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(1);
            return ShopPromo.Time(next.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00") ?? DateTime.UtcNow.Date.AddDays(1);
        }

        // ---------- the reminder at the time (Jobs.Due, every 5 minutes) ----------
        public static async Task SendDue(SqlConnection c, CancellationToken ct)
        {
            if (WaNotify.QuietUntil().HasValue) return;   // the morning
            var due = new List<Tuple<long, int, string, string, int?>>();
            // claimed once; a follow-up more than 2 days late when the job wakes is only shown, not sent
            using (var cmd = Db.Cmd(c, @"UPDATE TOP (40) dbo.CrmTasks SET Reminded = CASE WHEN DueAt < DATEADD(DAY,-2,SYSUTCDATETIME()) THEN 'old' ELSE 'sending' END
                OUTPUT INSERTED.Id, INSERTED.StoreId, INSERTED.Pkey, INSERTED.Text, INSERTED.StaffId, INSERTED.Reminded
                WHERE Done=0 AND Reminded IS NULL AND DueAt <= SYSUTCDATETIME()"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) if ((string)r["Reminded"] == "sending") due.Add(Tuple.Create((long)r["Id"], (int)r["StoreId"], (string)r["Pkey"], (string)r["Text"], r["StaffId"] == DBNull.Value ? (int?)null : (int)r["StaffId"]));
            foreach (var d in due)
            {
                if (ct.IsCancellationRequested) return;
                string state = "sent";
                try
                {
                    var s = Db.StoreById(c, d.Item2);
                    if (s == null || !PlanGate.Allows(c, s, Crm.Feature)) throw new OperationCanceledException("off");   // a locked account: shown in the page, not sent
                    var p = Crm.Load(c, s).FirstOrDefault(x => x.Phone == d.Item3);
                    string who = p != null && !string.IsNullOrEmpty(p.Name) ? p.Name : d.Item3.StartsWith("fb:") ? "زبون الماسنجر" : WaLine.Local(d.Item3);
                    string staff = null; if (d.Item5.HasValue) { string n; if (Names(c, s.Id).TryGetValue(d.Item5.Value, out n)) staff = n; }
                    var t = new StringBuilder("⏰ *متابعة دلوقتي*: ").Append(who);
                    if (!d.Item3.StartsWith("fb:")) t.Append(" (").Append(WaLine.Local(d.Item3)).Append(')');
                    t.Append("\n📝 ").Append(d.Item4);
                    if (staff != null) t.Append("\n👤 على ").Append(staff);
                    t.Append("\n\nملفه في «زبايني»: https://sellybot.online/dashboard.html#customers/").Append(d.Item3);
                    StoreEvents.Fire(c, s.Id, "handoff", "⏰ متابعة: " + who, d.Item4, "/m/customer?phone=" + Uri.EscapeDataString(d.Item3), "crm-task-" + d.Item1);
                    var why = await WaNotify.ToOwner(c, s, t.ToString(), "sb-crmtask-" + d.Item1);
                    if (why != null) state = "failed";
                }
                catch (OperationCanceledException ex) when (ex.Message == "off") { state = "off"; }
                catch (Exception ex) { Log.Error(ex); state = "failed"; }
                using (var cmd = Db.Cmd(c, "UPDATE dbo.CrmTasks SET Reminded=@r WHERE Id=@i", "@r", state, "@i", d.Item1)) cmd.ExecuteNonQuery();
            }
        }

        static DateTime? Utc(object v) { return v == null || v == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc); }
        static string Iso(DateTime? t) { return t.HasValue ? t.Value.ToString("o") : ""; }
    }
}
