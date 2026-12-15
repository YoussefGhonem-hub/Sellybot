// The pace of what Sellybot's own WhatsApp number starts by itself (2026-12-15: WhatsApp restricted the number for a day after ~20 automatic
// messages in one minute and 48 of the admin's message in 48 minutes). One daily limit for everything it starts, whoever asked for it:
//   - automatic messages that can wait (Slow: the trial's and the plan's nudges, the free WhatsApp days' end, the gaps and conflicts alerts) go into a line
//     (dbo.SellyOut, Status 'waiting') and leave one at a time, spread over 10:00-21:00 Cairo. The most important first, and the merchants
//     who wrote to us before the others. One that waited too long, or isn't true any more (he subscribed, he added data), is dropped.
//   - the admin's message to merchants (Offers.Next / After): one every 3-8 minutes, inside the same limit.
//   - what follows something the person just did (the welcome, «وصلنا طلبك», an approval, the admin typing to one merchant) goes at once,
//     and is counted.
// Answers to someone who wrote, and sign-in codes, aren't counted: the person is waiting for them.
// The limit: SellyCapCalm (20) for 7 days after the number comes back from being unlinked, then SellyCap (40). Both in AppSettings.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace RiwaqChat
{
    public static class SellyPace
    {
        public const int GapMin = 180, GapMax = 480, CalmDays = 7;
        const int FromHour = 10, ToHour = 21;

        const string Schema = @"
IF OBJECT_ID('dbo.SellyOut') IS NULL
BEGIN
  CREATE TABLE dbo.SellyOut(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY, Phone NVARCHAR(40) NOT NULL, Body NVARCHAR(MAX) NULL, Idem NVARCHAR(150) NOT NULL, Prio INT NOT NULL DEFAULT 0,
    Status VARCHAR(10) NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), ExpiresAt DATETIME2 NULL, ClaimedAt DATETIME2 NULL, SentAt DATETIME2 NULL, Note NVARCHAR(300) NULL);
  CREATE INDEX IX_SellyOut_Status ON dbo.SellyOut(Status, Prio, Id);
  CREATE INDEX IX_SellyOut_Sent ON dbo.SellyOut(SentAt);
END";
        static bool ready;
        static void Ensure(SqlConnection c)
        {
            if (ready) return;
            using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery();
            ready = true;
        }

        // the automatic messages that can wait, by their key; the smaller number goes first
        static readonly Dictionary<string, int> Kinds = new Dictionary<string, int>
        {
            { "sb-plan-end-", 1 }, { "sb-plan-2d-", 1 }, { "sb-trial-end-", 2 }, { "sb-trial-2d-", 2 }, { "sb-unlink-auto-", 2 },
            { "sb-nodata-", 3 }, { "sb-empty-", 3 }, { "sb-first-", 3 }, { "sb-gaps-", 4 }, { "sb-conflicts-", 4 },
        };
        static int PrioOf(string idem) { foreach (var k in Kinds) if ((idem ?? "").StartsWith(k.Key, StringComparison.Ordinal)) return k.Value; return -1; }
        public static bool Slow(string idem) { return PrioOf(idem) >= 0; }

        // into the line (once per key). It counts as sent for whoever asked: the line takes it from here.
        public static void Queue(SqlConnection c, string phone, string text, string idem)
        {
            Ensure(c);
            int hours = idem.Contains("-2d-") ? 24 : 48;   // «بتخلص يوم …» is old news after a day
            using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.SellyOut WHERE Idem=@i)
                INSERT INTO dbo.SellyOut(Phone, Body, Idem, Prio, Status, ExpiresAt) VALUES(@p, @b, @i, @r, 'waiting', DATEADD(HOUR, @h, SYSUTCDATETIME()));",
                "@i", idem, "@p", phone, "@b", text, "@r", PrioOf(idem), "@h", hours)) cmd.ExecuteNonQuery();
        }

        // one that went at once: counted in the day
        public static void Sent(SqlConnection c, string phone, string idem)
        {
            try
            {
                Ensure(c);
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.SellyOut(Phone, Idem, Status, SentAt) VALUES(@p, @i, 'sent', SYSUTCDATETIME());", "@p", phone, "@i", idem ?? "")) cmd.ExecuteNonQuery();
                Any(c, new Random());
            }
            catch (Exception ex) { Log.Error(ex); }   // it went: the count never turns that into a failure
        }

        // ---------- the limit ----------
        static int Num(SqlConnection c, string key, int fallback) { int v; return int.TryParse(Billing.Get(c, key), out v) && v > 0 ? v : fallback; }
        static DateTime? Time(SqlConnection c, string key)
        {
            // straight from the table: Billing.Get keeps its answer half a minute
            using (var cmd = Db.Cmd(c, "SELECT [Value] FROM dbo.AppSettings WHERE [Key]=@k", "@k", key))
            {
                DateTime t; var v = cmd.ExecuteScalar() as string;
                return DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t) ? t : (DateTime?)null;
            }
        }
        static void Put(SqlConnection c, string key, DateTime t) { Billing.Set(c, key, t.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)); }

        // until when the number stays at the small limit (null = the usual one)
        public static DateTime? CalmUntil(SqlConnection c)
        {
            var from = Time(c, "SellyCalmFrom"); if (from == null) return null;
            var until = from.Value.AddDays(CalmDays);
            return until > DateTime.UtcNow ? until : (DateTime?)null;
        }
        public static int Cap(SqlConnection c) { return CalmUntil(c).HasValue ? Num(c, "SellyCapCalm", 20) : Num(c, "SellyCap", 40); }

        // everything the number started in the last 24 hours
        public static int Count(SqlConnection c, int siteId)
        {
            Ensure(c);
            using (var cmd = Db.Cmd(c, @"SELECT (SELECT COUNT(*) FROM dbo.SellyOut WHERE SentAt > DATEADD(HOUR,-24,SYSUTCDATETIME()))
                + (SELECT COUNT(*) FROM dbo.BcSends WHERE StoreId=@s AND Channel='wa' AND SentAt > DATEADD(HOUR,-24,SYSUTCDATETIME()))", "@s", siteId)) return Convert.ToInt32(cmd.ExecuteScalar());
        }
        static DateTime Oldest(SqlConnection c, int siteId)
        {
            using (var cmd = Db.Cmd(c, @"SELECT MIN(At) FROM (SELECT MIN(SentAt) AS At FROM dbo.SellyOut WHERE SentAt > DATEADD(HOUR,-24,SYSUTCDATETIME())
                UNION ALL SELECT MIN(SentAt) FROM dbo.BcSends WHERE StoreId=@s AND Channel='wa' AND SentAt > DATEADD(HOUR,-24,SYSUTCDATETIME())) x", "@s", siteId))
            {
                var v = cmd.ExecuteScalar();
                return v is DateTime ? DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc) : DateTime.UtcNow;
            }
        }
        public static int Waiting(SqlConnection c)
        {
            Ensure(c);
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.SellyOut WHERE Status='waiting' AND ExpiresAt > SYSUTCDATETIME()")) return (int)cmd.ExecuteScalar();
        }

        // ---------- the gaps ----------
        static int TestGap { get { int v; return int.TryParse(Web.Setting("SellyGapSec"), out v) && v >= 0 ? v : -1; } }   // tests only
        static void Any(SqlConnection c, Random rnd) { Put(c, "SellyAnyAt", DateTime.UtcNow.AddSeconds(TestGap >= 0 ? TestGap : rnd.Next(GapMin, GapMax + 1))); }

        // the admin's message: null = it may send now, else when, and why for the page
        public static DateTime? Broadcast(SqlConnection c, int siteId, out string note)
        {
            note = null; int cap = Cap(c);
            if (Count(c, siteId) >= cap)
            {
                note = "📅 رقم Sellybot وصل لحده في اليوم (" + cap + " رسالة، التلقائية والجماعية مع بعض)، وهنكمّل لوحدنا أول ما مكان يفضى.";
                return Oldest(c, siteId).AddHours(24).AddMinutes(1);
            }
            var any = Time(c, "SellyAnyAt");
            if (any.HasValue && any.Value > DateTime.UtcNow) { note = "☕ رسالة كل 3 لـ 8 دقايق، عشان الرقم يفضل في أمان."; return any; }
            return null;
        }
        // after one of its messages: when the next may go
        public static DateTime AfterBroadcast(SqlConnection c, Random rnd) { Any(c, rnd); return Time(c, "SellyAnyAt") ?? DateTime.UtcNow.AddSeconds(GapMax); }

        // ---------- who wrote to us ----------
        // the numbers that wrote to Sellybot's WhatsApp at least once (BcContacts keeps them after WaMessages are cleared)
        public static HashSet<string> Wrote(SqlConnection c, int siteId)
        {
            var set = new HashSet<string>();
            using (var cmd = Db.Cmd(c, @"SELECT Phone FROM dbo.BcContacts WHERE StoreId=@s AND WaLastAt IS NOT NULL
                UNION SELECT ChatId FROM dbo.WaMessages WHERE StoreId=@s AND FromCustomer=1", "@s", siteId))
            using (var r = cmd.ExecuteReader()) while (r.Read()) set.Add(r.GetString(0));
            return set;
        }

        // ---------- the line (Jobs, every run: at most one message) ----------
        public static async Task Run(SqlConnection c, CancellationToken ct)
        {
            Ensure(c);
            var site = Db.StoreBySlug(c, SiteBot.Slug); if (site == null) return;
            var now = DateTime.UtcNow;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.SellyOut SET Status='waiting' WHERE Status='sending' AND ClaimedAt < DATEADD(MINUTE,-10,SYSUTCDATETIME());
                UPDATE dbo.SellyOut SET Status='dropped', Body=NULL, Note=N'استنت كتير' WHERE Status='waiting' AND ExpiresAt <= SYSUTCDATETIME();
                DELETE FROM dbo.SellyOut WHERE Status NOT IN ('waiting','sending') AND CreatedAt < DATEADD(DAY,-30,SYSUTCDATETIME());")) cmd.ExecuteNonQuery();
            bool off = WaNotify.CantSend(c, site) != null;
            // unlinked: the calm week starts again, and counts from the day it's back
            var from = Time(c, "SellyCalmFrom");
            if (off ? from == null || now - from.Value > TimeSpan.FromMinutes(4) : from == null) Put(c, "SellyCalmFrom", now);
            if (off) return;
            int hour = Carriers.Cairo(now).Hour;
            if (Web.Setting("TrialNudgesAnyHour") != "1" && (hour < FromHour || hour >= ToHour)) return;
            DateTime? auto = Time(c, "SellyAutoAt"), any = Time(c, "SellyAnyAt");
            if (auto > now || any > now) return;
            int cap = Cap(c); if (Count(c, site.Id) >= cap) return;
            var rnd = new Random();
            for (int i = 0; i < 40 && !ct.IsCancellationRequested; i++)
            {
                long id; string phone, body, idem;
                using (var cmd = Db.Cmd(c, @";WITH n AS (SELECT TOP 1 o.* FROM dbo.SellyOut o WITH (ROWLOCK, UPDLOCK, READPAST) WHERE o.Status='waiting'
                        ORDER BY o.Prio, CASE WHEN EXISTS (SELECT 1 FROM dbo.BcContacts b WHERE b.StoreId=@s AND b.Phone=o.Phone AND b.WaLastAt IS NOT NULL) THEN 0 ELSE 1 END, o.Id)
                    UPDATE n SET Status='sending', ClaimedAt=SYSUTCDATETIME() OUTPUT INSERTED.Id, INSERTED.Phone, INSERTED.Body, INSERTED.Idem;", "@s", site.Id))
                using (var r = cmd.ExecuteReader()) { if (!r.Read()) return; id = r.GetInt64(0); phone = r.GetString(1); body = r.IsDBNull(2) ? "" : r.GetString(2); idem = r.GetString(3); }
                var old = Stale(c, idem) ?? (WaOptOut.Has(c, site.Id, phone) ? "بعت «وقف»" : null);
                if (old != null) { End(c, id, "dropped", old); continue; }
                var why = await WaNotify.ToCustomer(c, site, phone, body, idem, true);
                if (why == null) End(c, id, "sent", null);
                else if (WaNotify.CantSend(c, Db.StoreBySlug(c, SiteBot.Slug)) != null) { using (var cmd = Db.Cmd(c, "UPDATE dbo.SellyOut SET Status='waiting' WHERE Id=@id", "@id", id)) cmd.ExecuteNonQuery(); return; }
                else End(c, id, "failed", why);
                // the day's messages spread over its hours: 20 a day = one every half hour or so
                int spread = TestGap >= 0 ? TestGap : Math.Max(GapMin, (int)((ToHour - FromHour) * 3600.0 / cap * (0.7 + rnd.NextDouble() * 0.6)));
                Put(c, "SellyAutoAt", DateTime.UtcNow.AddSeconds(spread));
                Any(c, rnd);
                return;
            }
        }

        static void End(SqlConnection c, long id, string status, string note)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.SellyOut SET Status=@t, Body=NULL, Note=@n, SentAt=CASE WHEN @t='sent' THEN SYSUTCDATETIME() END WHERE Id=@id",
                "@id", id, "@t", status, "@n", note == null ? (object)DBNull.Value : note.Length > 300 ? note.Substring(0, 300) : note)) cmd.ExecuteNonQuery();
        }

        // what it says isn't true any more: why, or null
        static string Stale(SqlConnection c, string idem)
        {
            var m = Regex.Match(idem, @"^sb-(trial-2d|trial-end|plan-2d|plan-end|nodata)-(\d+)"); if (!m.Success) return null;
            var s = Db.StoreById(c, int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
            if (s == null || s.Status != "active") return "الحساب مش شغال";
            var k = m.Groups[1].Value;
            if (k.StartsWith("trial", StringComparison.Ordinal)) return s.PlanId.HasValue ? "اشترك في باقة" : null;
            if (k.StartsWith("plan", StringComparison.Ordinal)) return s.PlanEndsAt.HasValue && s.PlanEndsAt.Value > DateTime.UtcNow.AddDays(3) ? "جدّد الباقة" : null;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.KnowledgeItems WHERE StoreId=@s", "@s", s.Id)) return (int)cmd.ExecuteScalar() > 0 ? "ضاف داتا" : null;
        }
    }
}
