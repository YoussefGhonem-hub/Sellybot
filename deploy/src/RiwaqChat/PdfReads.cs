// «📕 ملفات PDF الكبيرة» (the user, 2026-12-04: a 100-page price list made in Excel kept its first quarter only, and nobody was told).
// Claude reads a PDF in passes (Claude.PdfPass), each one going on after the last lines of the one before, until the file's end:
//   - KnowledgeHandler.AddFile makes a row here with the file and starts reading at once. The upload waits up to a minute, so a short
//     PDF answers as it always did; a longer one answers «بنقرا»: the dashboard shows it reading (List) and says when it's in, the
//     phone app gets a notice (StoreEvents), and a file sent on Sellybot's WhatsApp gets its answer there (OwnerFiles.Later).
//   - After each pass the text so far is kept, so a restart (every deploy) loses one pass at most: the "pdf" lane (Jobs.cs) takes up a
//     read nobody has touched for 10 minutes and goes on from where it stopped.
//   - It ends with the whole file in «🎓 علّم مساعدك», or with the part that was read when it stopped early (MaxPasses, the plan's
//     balance, three failed passes in a row): then the owner is told plainly, and to send the Excel / Word instead.
// Each pass is charged to the plan's balance like any PDF; the file is cached for the later passes (a tenth of the price).
// The file itself is dropped from here when the read ends (one that ended short is kept on disk for the admin: PdfKept.cs); the
// row stays 3 days for the dashboard's note.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class PdfReads
    {
        const string Schema = @"
IF OBJECT_ID('dbo.PdfReads') IS NULL
BEGIN
  CREATE TABLE dbo.PdfReads(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL, FileName NVARCHAR(260) NOT NULL, Title NVARCHAR(200) NOT NULL,
    ReplaceId INT NULL, ReplyTo NVARCHAR(300) NULL, Pdf VARBINARY(MAX) NULL, Body NVARCHAR(MAX) NULL, Passes INT NOT NULL DEFAULT 0,
    Fails INT NOT NULL DEFAULT 0, Status NVARCHAR(12) NOT NULL DEFAULT 'reading', Note NVARCHAR(600) NULL, ItemId INT NULL, Chars INT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), BeatAt DATETIME2 NULL, DoneAt DATETIME2 NULL);
  CREATE INDEX IX_PdfReads_Store ON dbo.PdfReads(StoreId, Id DESC);
END
-- 2026-12-05 «📕 ملفات PDF» (PdfKept.cs): where the file came from, why the code didn't read it, and a read again from the admin (Ours)
IF COL_LENGTH('dbo.PdfReads', 'KeptId') IS NULL
  ALTER TABLE dbo.PdfReads ADD Source NVARCHAR(12) NULL, CodeWhy NVARCHAR(300) NULL, Pages INT NULL, KeptId INT NULL, Ours BIT NOT NULL CONSTRAINT DF_PdfReads_Ours DEFAULT 0;";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public const int MaxPasses = 12;   // 12 passes of 32,000 words-pieces: far beyond any price list
        // one pass takes 2 to 4 minutes; a read untouched this long lost its worker (the setting only for tests)
        static TimeSpan Stale { get { int v; return TimeSpan.FromSeconds(int.TryParse(Web.Setting("PdfStaleSec", "600"), out v) && v >= 10 ? v : 600); } }
        public const string ExcelTip = "لو الملف ده أصله Excel أو Word، ارفعه هو بدل الـ PDF: بيتقري كله في ساعتها.";

        public class Done { public string Status, Note, Code, Title; public int ItemId, Chars, Replaced; }
        static readonly ConcurrentDictionary<int, TaskCompletionSource<Done>> Waiting = new ConcurrentDictionary<int, TaskCompletionSource<Done>>();

        // ---------- the start (KnowledgeHandler.AddFile) ----------
        //   source: site | app | whatsapp | admin; codeWhy, pages: what the code made of it (PdfKept keeps the file if the read ends short);
        //   keptId: the admin's «🔁 اقراه تاني» (PdfKept.cs): on Sellybot's own balance, never the store's, and nobody waits for it
        public static int Begin(SqlConnection c, StoreInfo s, byte[] pdf, string fileName, string title, int replaceId, string replyTo,
                                string source = null, string codeWhy = null, int pages = 0, int keptId = 0)
        {
            int id;
            using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.PdfReads(StoreId, FileName, Title, ReplaceId, ReplyTo, Pdf, Source, CodeWhy, Pages, KeptId, Ours) OUTPUT INSERTED.Id
                                         VALUES (@s, @f, @t, @r, @to, @p, @src, @w, @pg, @k, @o)",
                "@s", s.Id, "@f", Cut(fileName, 260), "@t", Cut(title, 200), "@r", replaceId > 0 ? (object)replaceId : DBNull.Value, "@to", (object)replyTo ?? DBNull.Value, "@p", pdf,
                "@src", (object)source ?? DBNull.Value, "@w", (object)Cut(codeWhy, 300) ?? DBNull.Value, "@pg", pages > 0 ? (object)pages : DBNull.Value,
                "@k", keptId > 0 ? (object)keptId : DBNull.Value, "@o", keptId > 0))
                id = Convert.ToInt32(cmd.ExecuteScalar());
            if (keptId == 0) Waiting[id] = new TaskCompletionSource<Done>(TaskCreationOptions.RunContinuationsAsynchronously);
            Kick(id);
            return id;
        }

        // the read's end when it comes within the wait, else null (then whoever finishes it tells the owner)
        public static async Task<Done> WaitFor(int id, TimeSpan wait)
        {
            TaskCompletionSource<Done> t;
            if (!Waiting.TryGetValue(id, out t)) return null;
            if (wait > TimeSpan.Zero && await Task.WhenAny(t.Task, Task.Delay(wait)) == t.Task) return t.Task.Result;
            if (Waiting.TryRemove(id, out t)) return null;   // nobody waits now: the end goes to the owner
            return await t.Task;                              // it ended this very moment and took the waiter: the answer is here
        }

        static void Kick(int id)
        {
            try { HostingEnvironment.QueueBackgroundWorkItem(ct => Work(id, ct)); }
            catch (Exception ex) { Log.Error(ex); }   // outside a hosted request: the lane takes it up
        }

        // ---------- the "pdf" lane (Jobs.cs): reads whose worker stopped ----------
        public static async Task Run(CancellationToken ct)
        {
            var ids = new List<int>();
            using (var c = Db.Open())
            {
                using (var cmd = Db.Cmd(c, "SELECT TOP 5 Id FROM dbo.PdfReads WHERE Status='reading' AND (BeatAt IS NULL OR BeatAt < DATEADD(SECOND, -@st, SYSUTCDATETIME())) ORDER BY Id", "@st", (int)Stale.TotalSeconds))
                using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
                if (new Random().Next(50) == 0)
                {
                    using (var cmd = Db.Cmd(c, "DELETE FROM dbo.PdfReads WHERE Status<>'reading' AND DoneAt < DATEADD(DAY, -3, SYSUTCDATETIME())")) cmd.ExecuteNonQuery();
                    PdfKept.Trim(c);   // the kept files' 30 days and 500 MB
                }
            }
            foreach (var id in ids) { if (ct.IsCancellationRequested) return; await Work(id, ct); }
        }

        // ---------- one read, pass after pass ----------
        static async Task Work(int id, CancellationToken ct)
        {
            try
            {
                int storeId, passes, fails; byte[] pdf; string text; bool ours;
                using (var c = Db.Open())
                {
                    // claim it: one worker at a time (a beat older than Stale means its worker is gone)
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfReads SET BeatAt=SYSUTCDATETIME() WHERE Id=@i AND Status='reading' AND (BeatAt IS NULL OR BeatAt < DATEADD(SECOND, -@st, SYSUTCDATETIME()))",
                        "@i", id, "@st", (int)Stale.TotalSeconds))
                        if (cmd.ExecuteNonQuery() == 0) return;
                    using (var cmd = Db.Cmd(c, "SELECT StoreId, Pdf, Body, Passes, Fails, Ours FROM dbo.PdfReads WHERE Id=@i", "@i", id))
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return;
                        storeId = (int)r["StoreId"]; pdf = r["Pdf"] as byte[]; text = r["Body"] as string ?? ""; passes = (int)r["Passes"]; fails = (int)r["Fails"]; ours = (bool)r["Ours"];
                    }
                }
                while (true)
                {
                    if (ct.IsCancellationRequested) return;   // the site is stopping: the lane goes on after the restart
                    StoreInfo s;
                    using (var c = Db.Open())
                    {
                        s = Db.StoreById(c, storeId);
                        if (s == null || pdf == null) { Finish(c, id, "failed", null, "unreadable"); return; }
                        if (passes >= MaxPasses) { Finish(c, id, "partial", "الملف طويل جدًا، فاتقرا منه أول " + N(text.Length) + " حرف بس.", null); return; }
                        if (passes > 0 && !ours && Billing.LimitReached(c, s)) { Finish(c, id, "partial", "رصيد باقتك خلص وإحنا بنقرا الملف، فاتقرا منه أول " + N(text.Length) + " حرف بس.", null); return; }
                    }
                    Claude.ExtractResult r;
                    try { r = await Claude.PdfPass(pdf, Tail(text), ct); }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                    catch (Exception ex)
                    {
                        Log.Error(ex);
                        fails++;
                        using (var c = Db.Open())
                        {
                            if (fails >= 3)
                            {
                                if (text.Trim().Length > 0) Finish(c, id, "partial", "حصلت مشكلة وإحنا بنقرا الملف، فاتقرا منه أول " + N(text.Length) + " حرف بس.", null);
                                else Finish(c, id, "failed", null, "unreadable");
                                return;
                            }
                            // try again in a few minutes (the lane): the beat goes back so it counts as stopped soon
                            using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfReads SET Fails=@f, BeatAt=DATEADD(SECOND, -@back, SYSUTCDATETIME()) WHERE Id=@i",
                                "@f", fails, "@back", (int)Stale.TotalSeconds - 120, "@i", id)) cmd.ExecuteNonQuery();
                        }
                        return;
                    }
                    string chunk = r.Text;
                    if (r.Full) { int nl = chunk.LastIndexOf('\n'); if (nl > 0) chunk = chunk.Substring(0, nl); }   // the cut line is written again next pass
                    chunk = DropOverlap(text, chunk).Trim();
                    if (chunk.Length > 0) text = text.Length > 0 ? text.TrimEnd() + "\n" + chunk : chunk;
                    passes++; fails = 0;
                    using (var c = Db.Open())
                    {
                        // the admin's read again is Sellybot's own cost (its own store, «المكسب والتكلفة»), never the store's balance
                        int payer = ours ? Payer(c) : storeId;
                        if (payer > 0) Db.AddUsage(c, payer, 0, r.In, r.CacheRead, r.CacheWrite, r.Out);
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfReads SET Body=@b, Passes=@p, Fails=0, BeatAt=SYSUTCDATETIME() WHERE Id=@i", "@b", text, "@p", passes, "@i", id)) cmd.ExecuteNonQuery();
                        if (!r.Full) { Finish(c, id, "done", null, null); return; }
                        if (chunk.Length == 0) { Finish(c, id, "partial", "جزء من الملف ماتقراش، فاتقرا منه أول " + N(text.Length) + " حرف بس.", null); return; }   // no progress: stop, don't loop
                    }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        static int Payer(SqlConnection c) { var own = Db.StoreBySlug(c, SiteBot.Slug); return own != null ? own.Id : 0; }

        // the last lines written, for the next pass to go on after them
        static string Tail(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var lines = text.TrimEnd().Split('\n');
            var t = string.Join("\n", lines.Skip(Math.Max(0, lines.Length - 6)));
            return t.Length > 1500 ? t.Substring(t.Length - 1500) : t;
        }

        // a pass may start by writing again the last lines of the one before: they go
        static string DropOverlap(string text, string chunk)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(chunk)) return chunk ?? "";
            var had = text.TrimEnd().Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            var last = new HashSet<string>(had.Skip(Math.Max(0, had.Count - 30)));
            var lines = chunk.Split('\n').ToList();
            int k = 0;
            while (k < lines.Count && (lines[k].Trim().Length == 0 || last.Contains(lines[k].Trim()))) k++;
            return string.Join("\n", lines.Skip(k));
        }

        // ---------- the end ----------
        static void Finish(SqlConnection c, int id, string status, string note, string code)
        {
            int storeId, replaceId, keptId, pages; string fileName, title, replyTo, text, source, codeWhy; byte[] pdf;
            using (var cmd = Db.Cmd(c, "SELECT StoreId, FileName, Title, ReplaceId, ReplyTo, Body, Pdf, Source, CodeWhy, Pages, KeptId FROM dbo.PdfReads WHERE Id=@i", "@i", id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return;
                storeId = (int)r["StoreId"]; fileName = (string)r["FileName"]; title = (string)r["Title"];
                replaceId = r["ReplaceId"] is int ? (int)r["ReplaceId"] : 0; replyTo = r["ReplyTo"] as string; text = (r["Body"] as string ?? "").Trim();
                pdf = r["Pdf"] as byte[]; source = r["Source"] as string; codeWhy = r["CodeWhy"] as string;
                pages = r["Pages"] is int ? (int)r["Pages"] : 0; keptId = r["KeptId"] is int ? (int)r["KeptId"] : 0;
            }
            var d = new Done { Status = status, Title = title };
            if (status != "failed" && text.Length == 0) { status = "failed"; code = "empty"; }
            if (status == "failed")
            {
                d.Code = code ?? "unreadable";
                d.Note = d.Code == "empty" ? "الملف مافيهوش نص نقدر نقراه."
                       : "مقدرناش نقرا الـ PDF ده دلوقتي. جرّب ترفعه تاني بعد شوية. ولو نفس الرسالة رجعت، يبقى الملف غالبًا محمي بباسورد أو صور من غير نص: احفظه Word، أو اكتب اللي فيه في «✍️ اكتب نص».";
            }
            else
            {
                var err = KnowledgeHandler.CheckSize(c, storeId, replaceId, text); string room = err == null ? Storage.CheckRoom(c, text.Length) : null;
                if (err != null || room != null) { status = "failed"; d.Code = err != null ? "too_much" : "storage_full"; d.Note = err ?? room; }
                else
                {
                    d.ItemId = KnowledgeHandler.Insert(c, storeId, title, "pdf", fileName, text); d.Chars = text.Length;
                    if (replaceId > 0) d.Replaced = KnowledgeHandler.DropItem(c, storeId, replaceId);
                    else if (replyTo != null || keptId > 0) d.Replaced = KnowledgeHandler.DropSameName(c, storeId, d.ItemId, fileName);
                    d.Note = status == "partial" ? note + " " + ExcelTip : null;
                }
            }
            d.Status = status;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfReads SET Status=@st, Note=@n, ItemId=@it, Chars=@ch, Pdf=NULL, Body=NULL, DoneAt=SYSUTCDATETIME() WHERE Id=@i",
                "@st", status, "@n", (object)Cut(d.Note, 600) ?? DBNull.Value, "@it", d.ItemId > 0 ? (object)d.ItemId : DBNull.Value, "@ch", d.Chars, "@i", id))
                cmd.ExecuteNonQuery();

            // «📕 ملفات PDF» (PdfKept.cs): a file read in full is never kept; one that ended short is, for the admin to see and read again
            if (keptId > 0)
            {
                if (status == "done") PdfKept.Done(c, keptId, "ai", "اتقرا كله بالمساعد على حسابنا (" + N(d.Chars) + " حرف) واتضاف لداتا التاجر.");
                else PdfKept.Short(c, keptId, "المساعد كمان " + (status == "partial" ? "قرا جزء بس: " : "ماقدرش: ") + d.Note, d.ItemId);
                if (status != "done") return;   // the owner isn't bothered with our tries
            }
            else if (status == "done") PdfKept.Solved(c, storeId, fileName);
            else PdfKept.Keep(c, storeId, pdf, fileName, title, source ?? (replyTo != null ? "whatsapp" : "site"), replyTo, pages, codeWhy,
                              status == "partial" ? "partial" : d.Code, d.Note, d.ItemId > 0 ? d.ItemId : replaceId);

            TaskCompletionSource<Done> t;
            if (Waiting.TryRemove(id, out t)) { t.TrySetResult(d); return; }   // the upload is still waiting: it answers
            Tell(storeId, id.ToString(CultureInfo.InvariantCulture), replyTo, d);
        }

        // nobody waited for the end: the owner hears it where the file came from
        //   id: the read's id (a read again from the admin: "k" + PdfKept's id)
        internal static void Tell(int storeId, string id, string replyTo, Done d)
        {
            string head = d.Status == "done" ? "✅ «" + d.Title + "» اتقرا كله واتضاف لـ«🎓 علّم مساعدك» (" + N(d.Chars) + " حرف)."
                        : d.Status == "partial" ? "⚠️ «" + d.Title + "» اتضاف لـ«🎓 علّم مساعدك» بس ناقص: " + d.Note
                        : "⚠️ «" + d.Title + "» ماتضافش: " + d.Note;
            if (replyTo != null)
            {
                string text = head + (d.Status == "done" && d.Replaced > 0 ? " (النسخة القديمة اتشالت عشان المساعد مايقراش نسختين)" : "") +
                              (d.Status != "failed" ? "\nالمساعد بيرد منه على زباينك من دلوقتي." : "") + "\nتشوفه أو تعدّله من «🎓 علّم مساعدك» ← «ملفاتك ونصوصك»: https://sellybot.online/dashboard.html#data/items";
                HostingEnvironment.QueueBackgroundWorkItem(async ct => { try { await OwnerFiles.Later(replyTo, text, "sb-pdf-" + id, d.Status != "failed" ? d.ItemId : 0); } catch (Exception ex) { Log.Error(ex); } });
            }
            else StoreEvents.Fire(storeId, "store", d.Status == "done" ? "📕 الملف اتقرا كله" : d.Status == "partial" ? "⚠️ الملف اتقرا ناقص" : "⚠️ الملف ماتضافش", head, "/m/data?tab=items", "pdf-read-" + id);
        }

        // ---------- the dashboard: reads going on, and the ones that ended short in the last 2 days ----------
        public static List<Dictionary<string, object>> List(SqlConnection c, int storeId)
        {
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP 10 Id, Title, Status, Note, Passes, LEN(Body) AS Got, CreatedAt FROM dbo.PdfReads WHERE StoreId=@s
                                         AND Ours=0 AND (Status='reading' OR (Status IN ('partial','failed') AND DoneAt > DATEADD(DAY, -2, SYSUTCDATETIME()))) ORDER BY Id DESC", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    list.Add(new Dictionary<string, object> { { "id", r["Id"] }, { "title", r["Title"] }, { "status", r["Status"] }, { "note", r["Note"] as string ?? "" },
                        { "passes", r["Passes"] }, { "chars", r["Got"] == DBNull.Value ? 0L : Convert.ToInt64(r["Got"]) }, { "at", Billing.Iso(r["CreatedAt"]) } });
            return list;
        }

        static string Cut(string s, int n) { return s == null ? null : s.Length > n ? s.Substring(0, n) : s; }
        static string N(long n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }
    }
}
