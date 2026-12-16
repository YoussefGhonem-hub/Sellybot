// «المساعد يسكت قد إيه لما ترد بنفسك» (the user, 2026-12-16): after the owner or the team answers a customer by hand, the assistant stays out
// of that chat for this long. Each store picks its own (Stores.QuietMin, minutes; NULL = the usual quarter of an hour) in «المساعد», on the
// web and in the app (POST api/store.ashx {quietMin}). One value for WhatsApp, Messenger, Instagram, Telegram and Page comments.
// Read live by Inbox.PauseFrom / PausedUntil, so a change counts at once, for the chats quiet right now too.
// What the customer wrote meanwhile isn't lost (the user, 2026-12-16: «لو التاجر ماردش البوت يرد بعد ما الربع ساعه دي تخلص»): a Reply that
// finds the chat quiet leaves a row in dbo.QuietWaits (Wait); when the time is over and nobody answered, Sweep (every half a minute) starts
// the same Reply for it. The owner answered meanwhile: nothing. Only «شكرًا» / «تمام» / an emoji: nothing to answer.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Hosting;
using System.Data;
using System.Data.SqlClient;

namespace RiwaqChat
{
    public static class QuietTime
    {
        public const int Usual = 15, Min = 1, Max = 1440;   // Max: the replies read a chat's last 24 hours

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"IF COL_LENGTH('dbo.Stores', 'QuietMin') IS NULL ALTER TABLE dbo.Stores ADD QuietMin INT NULL;
IF OBJECT_ID('dbo.QuietWaits') IS NULL
BEGIN
  CREATE TABLE dbo.QuietWaits(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Chan NVARCHAR(10) NOT NULL, ChatId NVARCHAR(100) NOT NULL,
    RowId BIGINT NOT NULL,          -- the customer's message (WaMessages / MetaMessages)
    Ref NVARCHAR(500) NULL,         -- a Page comment: comment id|who|post
    NextAt DATETIME2 NOT NULL, PRIMARY KEY (StoreId, Chan, ChatId));
  CREATE INDEX IX_QuietWaits_Next ON dbo.QuietWaits(NextAt);
END", c)) cmd.ExecuteNonQuery();
        }

        public static int Clean(object v) { return v is int && (int)v >= Min && (int)v <= Max ? (int)v : Usual; }

        // a query without the column (or the very first start, before Ensure): the usual time
        public static int Read(IDataRecord r) { try { return Clean(r["QuietMin"]); } catch (IndexOutOfRangeException) { return Usual; } }

        // what the store picked, for words on a screen
        public static int Picked(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT QuietMin FROM dbo.Stores WHERE Id=@s", "@s", storeId)) return Clean(cmd.ExecuteScalar());
        }

        // what counts: 10 minutes short of the day at most, so a message that waited is still in the 24 hours Reply (and Meta) look at
        public static int Of(SqlConnection c, int storeId) { return Math.Min(Picked(c, storeId), Max - 10); }

        // false = not a whole number of minutes between Min and Max
        public static bool Save(SqlConnection c, int storeId, int? min)
        {
            if (!min.HasValue || min.Value < Min || min.Value > Max) return false;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET QuietMin=@q WHERE Id=@s; UPDATE dbo.QuietWaits SET NextAt=SYSUTCDATETIME() WHERE StoreId=@s;", "@q", min.Value, "@s", storeId)) cmd.ExecuteNonQuery();
            return true;
        }

        // 15 -> «ربع ساعة», 90 -> «ساعة ونص», 200 -> «3 ساعات و20 دقيقة» (dashboard.html quietWords and quiet_time.dart say the same)
        public static string Words(int min)
        {
            int h = min / 60, m = min % 60;
            if (h == 0) return m == 15 ? "ربع ساعة" : m == 30 ? "نص ساعة" : Count(m, "دقيقة", "دقيقتين", "دقايق");
            var t = Count(h, "ساعة", "ساعتين", "ساعات");
            return m == 0 ? t : t + (m == 15 ? " وربع" : m == 30 ? " ونص" : " و" + Count(m, "دقيقة", "دقيقتين", "دقايق"));
        }
        // ---------- what the customer wrote while it was quiet ----------
        // from every Reply that finds the chat quiet
        public static void Wait(SqlConnection c, int storeId, string chan, string chat, long rowId, string refs = null)
        {
            var until = Inbox.PausedUntil(c, storeId, chan, chat) ?? DateTime.UtcNow;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.QuietWaits SET RowId=@r, Ref=@x, NextAt=@t WHERE StoreId=@s AND Chan=@ch AND ChatId=@c;
                IF @@ROWCOUNT=0 INSERT INTO dbo.QuietWaits(StoreId, Chan, ChatId, RowId, Ref, NextAt) VALUES(@s, @ch, @c, @r, @x, @t);",
                "@s", storeId, "@ch", chan, "@c", chat, "@r", rowId, "@x", (object)refs ?? DBNull.Value, "@t", until)) cmd.ExecuteNonQuery();
        }

        // from every Reply that goes on to answer, and «خلّي المساعد يرد دلوقتي»: nothing waits in this chat
        public static void Over(SqlConnection c, int storeId, string chan, string chat)
        {
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.QuietWaits WHERE StoreId=@s AND Chan=@ch AND ChatId=@c", "@s", storeId, "@ch", chan, "@c", chat)) cmd.ExecuteNonQuery();
        }

        static Timer timer; static int busy;
        public static void Start()
        {
            int sec; if (!int.TryParse(Web.Setting("QuietSweepSec"), out sec) || sec < 1) sec = 30;   // a setting only for tests
            timer = new Timer(_ => { try { HostingEnvironment.QueueBackgroundWorkItem(ct => Sweep(ct)); } catch (Exception ex) { Log.Error(ex); } }, null, TimeSpan.FromSeconds(sec), TimeSpan.FromSeconds(sec));
        }

        class Waiting { public int StoreId; public string Chan, Chat, Ref; public long RowId; public DateTime NextAt; }

        static async Task Sweep(CancellationToken ct)
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            try
            {
                var due = new List<Waiting>();
                using (var c = Db.Open())
                using (var cmd = Db.Cmd(c, "SELECT TOP 200 * FROM dbo.QuietWaits WHERE NextAt <= SYSUTCDATETIME() ORDER BY NextAt"))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) due.Add(new Waiting { StoreId = (int)r["StoreId"], Chan = (string)r["Chan"], Chat = (string)r["ChatId"], Ref = r["Ref"] as string, RowId = (long)r["RowId"], NextAt = (DateTime)r["NextAt"] });
                // a few per store each time: a shorter time picked with many chats waiting doesn't send them all in one second
                foreach (var g in due.GroupBy(x => x.StoreId)) foreach (var w in g.Take(3))
                {
                    if (ct.IsCancellationRequested) return;
                    try { await One(w); } catch (Exception ex) { Log.Error(ex); }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
            finally { Interlocked.Exchange(ref busy, 0); }
        }

        static async Task One(Waiting w)
        {
            int line; bool wa = Inbox.IsWa(w.Chan, out line);
            if (wa) await WhatsAppBot.LearnPhone(w.StoreId, line, w.Chat);   // a hidden number: the owner may have answered under the real one
            using (var c = Db.Open())
            {
                string alt = wa ? WhatsAppBot.KnownPhone(w.StoreId, line, w.Chat) ?? w.Chat : w.Chat;
                long last = 0; bool answered = false, customer = false; DateTime at = DateTime.MinValue; string owner = null; var said = new List<string>();
                using (var cmd = Db.Cmd(c, "SELECT TOP 40 Id, ChatId, FromCustomer, Body, MsgId, Media, CreatedAt FROM dbo." + (wa ? "WaMessages" : "MetaMessages") + " WHERE StoreId=@s AND ChatId IN (@c, @p) AND "
                    + (wa ? "Line=@l" : "Channel=@ch") + " AND CreatedAt > DATEADD(HOUR,-24,SYSUTCDATETIME()) ORDER BY Id DESC", "@s", w.StoreId, "@c", w.Chat, "@p", alt, "@l", line, "@ch", w.Chan))
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        long id = (long)r["Id"]; bool from = (bool)r["FromCustomer"];
                        if (last == 0) { last = id; customer = from; at = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc); }
                        if (!from && id > w.RowId) answered = true;
                        if (!from) { owner = (string)r["Body"]; break; }
                        said.Add(r["Media"] is string ? "[صورة]" : (string)r["Body"]);
                    }
                if (last == 0 || !customer || answered || Closing(said, owner)) { Over(c, w.StoreId, w.Chan, w.Chat); return; }
                var until = Inbox.PausedUntil(c, w.StoreId, w.Chan, w.Chat);
                // a message that came this minute has its own Reply on the way
                if (until == null && last != w.RowId && at > DateTime.UtcNow.AddMinutes(-1)) until = DateTime.UtcNow.AddMinutes(1);
                // an old message isn't answered in the middle of the night, when it can still wait for the morning
                if (until == null && at < DateTime.UtcNow.AddHours(-1)) { var morning = WaNotify.QuietUntil(); if (morning.HasValue && morning.Value < at.AddHours(23)) until = morning; }
                // ours to answer: held 5 minutes, so one worker takes it and a restart half way tries again (Reply itself removes the row)
                int got; using (var cmd = Db.Cmd(c, "UPDATE dbo.QuietWaits SET NextAt=@t WHERE StoreId=@s AND Chan=@ch AND ChatId=@c AND RowId=@r AND NextAt=@was",
                    "@t", until ?? DateTime.UtcNow.AddMinutes(5), "@s", w.StoreId, "@ch", w.Chan, "@c", w.Chat, "@r", w.RowId)) { cmd.Parameters.Add("@was", SqlDbType.DateTime2).Value = w.NextAt; got = cmd.ExecuteNonQuery(); }
                if (got == 0 || until != null) return;
                if (w.Chan == MetaComments.Ch) { var x = (w.Ref ?? "").Split('|'); if (x.Length == 3) HostingEnvironment.QueueBackgroundWorkItem(ct => MetaComments.Reply(w.StoreId, w.Chat, w.RowId, x[0], x[1], x[2].Length == 0 ? null : x[2], ct)); return; }
                HostingEnvironment.QueueBackgroundWorkItem(ct => Inbox.Answer(w.StoreId, w.Chan, w.Chat, last, ct));
            }
        }

        // the customer only closed the talk: «شكرًا», an emoji; «تمام» too, unless the owner had asked something
        static readonly Regex NotLetters = new Regex(@"[^\p{L}\p{Nd}\[\]]+"), Same = new Regex(@"(.)\1{2,}");
        static readonly HashSet<string> Thanks = new HashSet<string>(("شكرا شكرًا شكراا متشكر متشكره متشكرة متشكرين ميرسي مرسي تسلم تسلمي تسلموا العفو ربنا يخليك يخليكي يخليكم يبارك يكرمك يكرمكم فيك فيكي فيكم الله "
            + "جزيلا جدا ليك ليكي ليكم لك لحضرتك حضرتك يا فندم استاذ استاذي حبيبي باشا ريس غالي كتير اوي thanks thank you thx ty").Split(' ')),
            Fine = new HashSet<string>("تمام ماشي اوك اوكي اوكيه أوك أوكي ok okay حاضر طيب حلو كويس خلاص".Split(' '));
        public static bool Closing(IEnumerable<string> said, string owner)
        {
            bool asked = owner != null && (owner.Contains("؟") || owner.Contains("?"));
            foreach (var t in said)
                foreach (var word in NotLetters.Replace(Regex.Replace((t ?? "").ToLowerInvariant(), "[\u064B-\u0652]", ""), " ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var x = Same.Replace(word, "$1");
                    if (!Thanks.Contains(x) && (asked || !Fine.Contains(x))) return false;
                }
            return true;
        }
        static string Count(int n, string one, string two, string few) { return n == 1 ? one : n == 2 ? two : n + " " + (n <= 10 ? few : one); }
    }
}
