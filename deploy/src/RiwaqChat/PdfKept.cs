// «📕 ملفات PDF» in the admin (the user, 2026-12-05: "no files kept for the space; once read in full it goes; one with a problem is kept
// with us, and from the admin I see why, read it again, and if it needs the AI it's on our tokens, not the merchant's").
//   - A PDF that went into the store's data in full is never kept (its text is in «🎓 علّم مساعدك»; the file goes at once).
//   - One that didn't (the code couldn't read it and then: the store's balance or the day's ten AI files ended, the assistant couldn't
//     read it either or read only part, or it didn't fit the store's data) is kept on the server's disk (App_Data\pdf-kept\<id>.pdf,
//     never in the database) with a row here: the store, where it was sent (the assistant, from the site / the app / WhatsApp), why
//     the code didn't read it (PdfText's reason) and why it didn't go in (what the owner was told).
//   - «🔁 اقراه تاني»: by code first (PdfText may read it now); else by the assistant in the background (PdfReads, Ours: Sellybot's own
//     balance, never the store's). In full → into the store's data (in place of the part read before), the owner hears it where the
//     file came from, and the file goes. The same file sent again by the owner and read in full ends its row too.
//   - Kept 30 days and 500 MB at most (the oldest go first); a row stays 30 days after its file went, for the list.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class PdfKept
    {
        const string Schema = @"
IF OBJECT_ID('dbo.PdfKept') IS NULL
BEGIN
  CREATE TABLE dbo.PdfKept(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL, FileName NVARCHAR(260) NOT NULL, Title NVARCHAR(200) NOT NULL,
    Source NVARCHAR(12) NOT NULL, Dest NVARCHAR(12) NOT NULL DEFAULT 'assistant', ReplyTo NVARCHAR(300) NULL, Bytes INT NOT NULL, Pages INT NULL,
    CodeWhy NVARCHAR(300) NULL, Code NVARCHAR(20) NOT NULL, Note NVARCHAR(600) NULL, ItemId INT NULL,
    Status NVARCHAR(12) NOT NULL DEFAULT 'kept', Tries INT NOT NULL DEFAULT 0, TryNote NVARCHAR(600) NULL, TriedAt DATETIME2 NULL,
    SolvedBy NVARCHAR(12) NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), DoneAt DATETIME2 NULL);
  CREATE INDEX IX_PdfKept_Status ON dbo.PdfKept(Status, Id DESC);
  CREATE INDEX IX_PdfKept_Store ON dbo.PdfKept(StoreId, FileName);
END";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        const int KeepDays = 30;
        const long MaxBytes = 500L * 1024 * 1024;
        static string Dir { get { return HostingEnvironment.MapPath("~/App_Data/pdf-kept"); } }
        static string PathOf(int id) { var d = Dir; return d == null ? null : Path.Combine(d, id.ToString(CultureInfo.InvariantCulture) + ".pdf"); }
        static void DropFile(int id) { try { var p = PathOf(id); if (p != null && File.Exists(p)) File.Delete(p); } catch (Exception ex) { Log.Error(ex); } }

        // ---------- a PDF that didn't go in whole (KnowledgeHandler.AddFile, PdfReads.Finish) ----------
        //   source: site | app | whatsapp; codeWhy: PdfText's reason (null = the code read it); code + note: why it didn't go in (the owner's
        //   message); itemId: the part that went in (a partial read), or the item a «🔄 بدّله بالجديد» meant to replace
        public static void Keep(SqlConnection c, int storeId, byte[] pdf, string fileName, string title, string source, string replyTo,
                                int pages, string codeWhy, string code, string note, int itemId)
        {
            if (pdf == null || pdf.Length == 0 || Dir == null) return;
            try
            {
                // the same file failing again: one row, the newest copy
                int id = 0;
                using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.PdfKept WHERE StoreId=@s AND FileName=@f AND Status='kept' ORDER BY Id DESC", "@s", storeId, "@f", Cut(fileName, 260)))
                { var o = cmd.ExecuteScalar(); if (o != null) id = (int)o; }
                object pg = pages > 0 ? (object)pages : DBNull.Value, why = (object)Cut(codeWhy, 300) ?? DBNull.Value, it = itemId > 0 ? (object)itemId : DBNull.Value,
                       to = (object)replyTo ?? DBNull.Value, nt = (object)Cut(note, 600) ?? DBNull.Value;
                if (id > 0)
                    using (var cmd = Db.Cmd(c, @"UPDATE dbo.PdfKept SET Title=@t, Source=@src, ReplyTo=@to, Bytes=@b, Pages=@p, CodeWhy=@w, Code=@code, Note=@n, ItemId=@it,
                                                 CreatedAt=SYSUTCDATETIME() WHERE Id=@i",
                        "@t", Cut(title, 200), "@src", source, "@to", to, "@b", pdf.Length, "@p", pg, "@w", why, "@code", Cut(code, 20), "@n", nt, "@it", it, "@i", id)) cmd.ExecuteNonQuery();
                else
                    using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.PdfKept(StoreId, FileName, Title, Source, ReplyTo, Bytes, Pages, CodeWhy, Code, Note, ItemId) OUTPUT INSERTED.Id
                                                 VALUES (@s, @f, @t, @src, @to, @b, @p, @w, @code, @n, @it)",
                        "@s", storeId, "@f", Cut(fileName, 260), "@t", Cut(title, 200), "@src", source, "@to", to, "@b", pdf.Length, "@p", pg, "@w", why,
                        "@code", Cut(code, 20), "@n", nt, "@it", it)) id = Convert.ToInt32(cmd.ExecuteScalar());
                Directory.CreateDirectory(Dir);
                File.WriteAllBytes(PathOf(id), pdf);
                Trim(c);
            }
            catch (Exception ex) { Log.Error(ex); }   // never in the owner's way
        }

        // the owner's own new copy of the file went in whole: nothing left to read again
        public static void Solved(SqlConnection c, int storeId, string fileName)
        {
            try
            {
                var ids = new List<int>();
                using (var cmd = Db.Cmd(c, "SELECT Id FROM dbo.PdfKept WHERE StoreId=@s AND FileName=@f AND Status='kept'", "@s", storeId, "@f", Cut(fileName, 260)))
                using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
                foreach (var id in ids) Done(c, id, "owner", "التاجر بعت الملف تاني واتقرا كله.");
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- the end of a read again ----------
        public static void Done(SqlConnection c, int id, string by, string note)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfKept SET Status='done', SolvedBy=@by, TryNote=@n, DoneAt=SYSUTCDATETIME() WHERE Id=@i", "@by", by, "@n", Cut(note, 600), "@i", id)) cmd.ExecuteNonQuery();
            DropFile(id);
        }
        // the assistant's read again (PdfReads.Finish) ended short: kept as it was, with what happened; itemId = the part in now
        public static void Short(SqlConnection c, int id, string note, int itemId)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfKept SET Status='kept', TryNote=@n, ItemId=CASE WHEN @it > 0 THEN @it ELSE ItemId END WHERE Id=@i",
                "@n", Cut(note, 600), "@it", itemId, "@i", id)) cmd.ExecuteNonQuery();
        }

        // ---------- the 30 days and the 500 MB ----------
        public static void Trim(SqlConnection c)
        {
            try
            {
                var gone = new List<int>(); long sum = 0;
                using (var cmd = Db.Cmd(c, "SELECT Id, Bytes, CreatedAt FROM dbo.PdfKept WHERE Status IN ('kept','reading') ORDER BY Id DESC"))
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        sum += (int)r["Bytes"];
                        if (sum > MaxBytes || (DateTime)r["CreatedAt"] < DateTime.UtcNow.AddDays(-KeepDays)) gone.Add((int)r["Id"]);
                    }
                foreach (var id in gone)
                {
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfKept SET Status='gone', SolvedBy='old', DoneAt=SYSUTCDATETIME() WHERE Id=@i", "@i", id)) cmd.ExecuteNonQuery();
                    DropFile(id);
                }
                // a read again whose worker never came back (PdfReads keeps going after a restart; this is for one that lost its row)
                using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfKept SET Status='kept', TryNote=N'القراية التانية وقفت من غير نتيجة. جرّب تاني.' WHERE Status='reading' AND TriedAt < DATEADD(HOUR, -3, SYSUTCDATETIME())")) cmd.ExecuteNonQuery();
                using (var cmd = Db.Cmd(c, "DELETE FROM dbo.PdfKept WHERE Status IN ('done','gone') AND DoneAt < DATEADD(DAY, -@d, SYSUTCDATETIME())", "@d", KeepDays)) cmd.ExecuteNonQuery();
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- the admin: «📕 ملفات PDF» ----------
        // (2026-12-13, the user: every list 10 a page) GET pdf-kept&f=wait|ended|recent&page=&q=: one of the three lists, 10 a page (wait =
        // the kept files, ended = closed in the last 30 days, recent = every PDF of the last 7 days from the log). The counts of the three
        // follow the search (the store's name or link, the file's name); «waiting», the bytes and the week's numbers are of everything.
        static readonly string[] Lists = { "wait", "ended", "recent" };
        public const int AdminPerPage = 10;
        public static Dictionary<string, object> Admin(SqlConnection c, bool brief, string f = "wait", string q = "", int page = 1)
        {
            int waiting;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.PdfKept WHERE Status IN ('kept','reading')")) waiting = Convert.ToInt32(cmd.ExecuteScalar());
            var o = new Dictionary<string, object> { { "waiting", waiting } };
            if (brief) return o;
            Trim(c);
            if (!Lists.Contains(f)) f = "wait";
            q = (q ?? "").Trim(); if (q.Length > 80) q = q.Substring(0, 80);
            string like = "%" + q.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
            string search = q.Length == 0 ? "1=1" : "(k.Title LIKE @q OR k.FileName LIKE @q OR s.Name LIKE @q OR s.Slug LIKE @q)";
            long bytes;
            using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(CAST(Bytes AS BIGINT)), 0) FROM dbo.PdfKept WHERE Status IN ('kept','reading')")) bytes = Convert.ToInt64(cmd.ExecuteScalar());
            int wait = 0, ended = 0;
            using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(CASE WHEN k.Status IN ('kept','reading') THEN 1 ELSE 0 END), 0), ISNULL(SUM(CASE WHEN k.Status IN ('kept','reading') THEN 0 ELSE 1 END), 0) FROM dbo.PdfKept k LEFT JOIN dbo.Stores s ON s.Id = k.StoreId WHERE " + search, "@q", like))
            using (var r = cmd.ExecuteReader()) { r.Read(); wait = r.GetInt32(0); ended = r.GetInt32(1); }
            var log = LogWeek(c, q);
            var recent = (List<Dictionary<string, object>>)log["recent"];
            var counts = new Dictionary<string, object> { { "wait", wait }, { "ended", ended }, { "recent", recent.Count } };
            int total = (int)counts[f], pages = Math.Max(1, (total + AdminPerPage - 1) / AdminPerPage);
            page = Math.Max(1, Math.Min(page, pages));
            log["recent"] = f == "recent" ? recent.Skip((page - 1) * AdminPerPage).Take(AdminPerPage).ToList() : new List<Dictionary<string, object>>();
            var items = new List<Dictionary<string, object>>();
            if (f != "recent")
            using (var cmd = Db.Cmd(c, @"SELECT k.*, s.Name AS StoreName, s.Slug AS StoreSlug FROM dbo.PdfKept k LEFT JOIN dbo.Stores s ON s.Id = k.StoreId
                                         WHERE k.Status " + (f == "wait" ? "IN" : "NOT IN") + " ('kept','reading') AND " + search + @"
                                         ORDER BY " + (f == "wait" ? "k.Id DESC" : "k.DoneAt DESC, k.Id DESC") + " OFFSET @o ROWS FETCH NEXT @n ROWS ONLY",
                                         "@q", like, "@o", (page - 1) * AdminPerPage, "@n", AdminPerPage))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    string st = (string)r["Status"]; int id = (int)r["Id"];
                    var p = PathOf(id);
                    items.Add(new Dictionary<string, object> {
                        { "id", id }, { "storeId", r["StoreId"] }, { "store", r["StoreName"] as string ?? "(متجر اتمسح)" }, { "slug", r["StoreSlug"] as string ?? "" },
                        { "title", r["Title"] }, { "fileName", r["FileName"] }, { "source", r["Source"] }, { "dest", r["Dest"] }, { "whatsapp", r["ReplyTo"] != DBNull.Value },
                        { "bytes", r["Bytes"] }, { "pages", r["Pages"] == DBNull.Value ? 0 : (int)r["Pages"] }, { "codeWhy", r["CodeWhy"] as string ?? "" },
                        { "code", r["Code"] }, { "note", r["Note"] as string ?? "" }, { "partId", r["ItemId"] == DBNull.Value ? 0 : (int)r["ItemId"] },
                        { "status", st }, { "tries", r["Tries"] }, { "tryNote", r["TryNote"] as string ?? "" }, { "triedAt", Billing.Iso(r["TriedAt"]) },
                        { "solvedBy", r["SolvedBy"] as string ?? "" }, { "at", Billing.Iso(r["CreatedAt"]) }, { "doneAt", Billing.Iso(r["DoneAt"]) },
                        { "file", p != null && File.Exists(p) } });
                }
            o["items"] = items; o["bytes"] = bytes; o["maxBytes"] = MaxBytes; o["keepDays"] = KeepDays;
            o["log"] = log;
            o["f"] = f; o["q"] = q; o["counts"] = counts; o["page"] = page; o["pages"] = pages; o["total"] = total; o["perPage"] = AdminPerPage;
            return o;
        }
        public static Dictionary<string, object> Admin(SqlConnection c, HttpRequest req)
        {
            int p; if (!int.TryParse(req.QueryString["page"], out p)) p = 1;
            return Admin(c, req.QueryString["brief"] == "1", req.QueryString["f"], req.QueryString["q"], p);
        }

        // the last 7 days of App_Data\pdftext.log (every PDF: read by code, or sent to the assistant and why), with the stores' names;
        // «recent» = every one of them, newest first, or the ones whose store's name has q
        static Dictionary<string, object> LogWeek(SqlConnection c, string q)
        {
            var o = new Dictionary<string, object>(); var lines = new List<string[]>();
            try
            {
                var path = HostingEnvironment.MapPath("~/App_Data/pdftext.log");
                if (path != null && File.Exists(path))
                {
                    string text;
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        long from = Math.Max(0, fs.Length - 512 * 1024); fs.Seek(from, SeekOrigin.Begin);
                        using (var sr = new StreamReader(fs)) text = sr.ReadToEnd();
                    }
                    var since = DateTime.UtcNow.AddDays(-7);
                    foreach (var l in text.Split('\n'))
                    {
                        var f = l.TrimEnd('\r').Split('\t'); DateTime at;
                        if (f.Length < 7 || !DateTime.TryParse(f[0], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at) || at < since) continue;
                        lines.Add(f);
                    }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
            // the result is the last field: "code" or "ai:<why>"
            int code = lines.Count(f => f[f.Length - 1] == "code");
            o["total"] = lines.Count; o["code"] = code; o["ai"] = lines.Count - code;
            o["why"] = lines.Where(f => f[f.Length - 1] != "code").GroupBy(f => Kind(f[f.Length - 1])).ToDictionary(g => g.Key, g => (object)g.Count());
            var ids = lines.Select(f => { int i; return int.TryParse(f[1], out i) ? i : 0; }).Where(i => i > 0).Distinct().Take(2000).ToList();
            var names = new Dictionary<int, string>(); var slugs = new Dictionary<int, string>();
            if (ids.Count > 0)
                using (var cmd = Db.Cmd(c, "SELECT Id, Name, Slug FROM dbo.Stores WHERE Id IN (" + string.Join(",", ids) + ")"))
                using (var r = cmd.ExecuteReader()) while (r.Read()) { names[(int)r[0]] = (string)r[1]; slugs[(int)r[0]] = r[2] as string ?? ""; }
            q = (q ?? "").Trim().ToLowerInvariant();
            Func<string[], bool> hit = f =>
            {
                if (q.Length == 0) return true;
                int sid; int.TryParse(f[1], out sid); string nm, sl; names.TryGetValue(sid, out nm); slugs.TryGetValue(sid, out sl);
                return (nm ?? "").ToLowerInvariant().Contains(q) || (sl ?? "").ToLowerInvariant().Contains(q);
            };
            o["recent"] = lines.AsEnumerable().Reverse().Where(hit).Select(f =>
            {
                int sid; int.TryParse(f[1], out sid); string nm; names.TryGetValue(sid, out nm);
                // 2026-12-05 on: "<at> <store> <source> <pages>p ..."; before it there was no source
                bool hasSrc = f.Length >= 8;
                return new Dictionary<string, object> { { "at", f[0] }, { "storeId", sid }, { "store", nm ?? "" }, { "source", hasSrc ? f[2] : "" },
                    { "pages", f[hasSrc ? 3 : 2].TrimEnd('p') }, { "ms", f[f.Length - 3].Replace("ms", "") }, { "result", f[f.Length - 1] } };
            }).ToList();
            return o;
        }
        static string Kind(string result) { var w = result.StartsWith("ai:") ? result.Substring(3) : result; int k = w.IndexOf(':'); return k > 0 ? w.Substring(0, k) : w; }

        // «⬇️ نزّل الملف»
        public static void Serve(SqlConnection c, HttpRequest req, HttpResponse res)
        {
            int id; int.TryParse(req.QueryString["id"], out id);
            var p = id > 0 ? PathOf(id) : null;
            if (p == null || !File.Exists(p)) { Web.Error(res, 404, "not_found", "الملف مش موجود على السيرفر."); return; }
            res.ContentType = "application/pdf"; res.AddHeader("X-Content-Type-Options", "nosniff");
            res.AddHeader("Content-Disposition", "attachment; filename=pdf-" + id + ".pdf");
            res.TransmitFile(p);
        }

        // «🗑 امسح»: the file goes, the row says so
        public static void Delete(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            int id = Web.Int(b, "id") ?? 0;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfKept SET Status='gone', SolvedBy='deleted', DoneAt=SYSUTCDATETIME() WHERE Id=@i AND Status IN ('kept','reading')", "@i", id))
                if (cmd.ExecuteNonQuery() == 0) { Web.Error(res, 404, "not_found", "الملف ده مش محفوظ."); return; }
            DropFile(id);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true } });
        }

        // «🔁 اقراه تاني»: by code first; else by the assistant on Sellybot's own balance (PdfReads, in the background)
        public static void Reread(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            int id = Web.Int(b, "id") ?? 0;
            int storeId, itemId; string fileName, title, replyTo, status;
            using (var cmd = Db.Cmd(c, "SELECT StoreId, FileName, Title, ReplyTo, ItemId, Status FROM dbo.PdfKept WHERE Id=@i", "@i", id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) { Web.Error(res, 404, "not_found", "الملف ده مش موجود."); return; }
                storeId = (int)r["StoreId"]; fileName = (string)r["FileName"]; title = (string)r["Title"]; replyTo = r["ReplyTo"] as string;
                itemId = r["ItemId"] == DBNull.Value ? 0 : (int)r["ItemId"]; status = (string)r["Status"];
            }
            if (status == "reading") { Web.Error(res, 409, "reading", "الملف بيتقري دلوقتي. استنى لما يخلص."); return; }
            if (status != "kept") { Web.Error(res, 409, "done", "الملف ده خلص ومبقاش محفوظ."); return; }
            var p = PathOf(id);
            if (p == null || !File.Exists(p))
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfKept SET Status='gone', SolvedBy='old', DoneAt=SYSUTCDATETIME() WHERE Id=@i", "@i", id)) cmd.ExecuteNonQuery();
                Web.Error(res, 404, "no_file", "الملف مش موجود على السيرفر."); return;
            }
            var s = Db.StoreById(c, storeId);
            if (s == null) { Web.Error(res, 404, "no_store", "المتجر بتاع الملف ده اتمسح."); return; }
            if (!Web.Allow("pdf-reread", 60, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "قريت ملفات كتير في الساعة دي. استنى شوية."); return; }
            // one read again at a time (two admins, a double click)
            using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfKept SET Status='reading', Tries=Tries+1, TriedAt=SYSUTCDATETIME() WHERE Id=@i AND Status='kept'", "@i", id))
                if (cmd.ExecuteNonQuery() == 0) { Web.Error(res, 409, "reading", "الملف بيتقري دلوقتي. استنى لما يخلص."); return; }
            try { ReadAgain(c, id, s, storeId, itemId, fileName, title, replyTo, File.ReadAllBytes(p), res); }
            catch (Exception ex)
            {
                Log.Error(ex);
                using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfKept SET Status='kept', TryNote=@n WHERE Id=@i", "@n", Cut("حصلت مشكلة وإحنا بنقراه: " + ex.Message, 600), "@i", id)) cmd.ExecuteNonQuery();
                Web.Error(res, 500, "error", "حصلت مشكلة وإحنا بنقرا الملف. جرّب تاني.");
            }
        }
        static void ReadAgain(SqlConnection c, int id, StoreInfo s, int storeId, int itemId, string fileName, string title, string replyTo, byte[] pdf, HttpResponse res)
        {
            // the part read before goes once the whole is in (it, or the item a «🔄 بدّله بالجديد» meant)
            int replaceId = itemId > 0 && KnowledgeHandler.IsFileItem(c, storeId, itemId) ? itemId : 0;

            PdfText.Result pt = null; string why = null;
            try { pt = PdfText.Read(pdf); } catch (Exception ex) { Log.Error(ex); why = Oops(ex); }
            if (pt != null) { why = pt.Ok ? null : pt.Why; KnowledgeHandler.PdfLog(storeId, "admin", pt); }

            if (pt != null && pt.Ok)
            {
                var err = KnowledgeHandler.CheckSize(c, storeId, replaceId, pt.Text) ?? Storage.CheckRoom(c, pt.Text.Length);
                if (err != null)
                {
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfKept SET Status='kept', TryNote=@n WHERE Id=@i", "@n", Cut("الكود قراه كله، بس ماتضافش: " + err, 600), "@i", id)) cmd.ExecuteNonQuery();
                    Web.Json(res, 200, new Dictionary<string, object> { { "ok", false }, { "by", "code" }, { "note", err } }); return;
                }
                var d = new PdfReads.Done { Status = "done", Title = title, Chars = pt.Text.Length };
                d.ItemId = KnowledgeHandler.Insert(c, storeId, title, "pdf", fileName, pt.Text);
                d.Replaced = replaceId > 0 ? KnowledgeHandler.DropItem(c, storeId, replaceId) : KnowledgeHandler.DropSameName(c, storeId, d.ItemId, fileName);
                Done(c, id, "code", "اتقرا كله بالكود (" + N(d.Chars) + " حرف) واتضاف لداتا التاجر.");
                PdfReads.Tell(storeId, "k" + id, replyTo, d);
                Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "by", "code" }, { "chars", d.Chars } }); return;
            }

            // the assistant, on our balance: the file goes into PdfReads (the database) for the read, and stays here until it ends
            using (var cmd = Db.Cmd(c, "UPDATE dbo.PdfKept SET TryNote=@n WHERE Id=@i",
                "@n", Cut("الكود ماقراهوش" + (why != null ? " (" + why + ")" : "") + "، فالمساعد بيقراه على حسابنا…", 600), "@i", id)) cmd.ExecuteNonQuery();
            PdfReads.Begin(c, s, pdf, fileName, title, replaceId, replyTo, "admin", why, pt != null ? pt.Pages : 0, id);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "by", "ai" }, { "pending", true }, { "codeWhy", why ?? "" } });
        }

        internal static string Oops(Exception ex) { return Cut("error: " + ex.GetType().Name + ": " + ex.Message, 300); }
        static string Cut(string s, int n) { return s == null ? null : s.Length > n ? s.Substring(0, n) : s; }
        static string N(long n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }
    }
}
