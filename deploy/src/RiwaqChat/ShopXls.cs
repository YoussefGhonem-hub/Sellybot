// «متجري»'s products sheet, a big one: imported in the background with progress, so 20,000 lines don't wait inside one request
// (Cloudflare gives a request 100 s; each product is about a dozen round trips to the database). A sheet up to Inline lines is
// still imported at once. One sheet at a time per store (two runs of the same file would make the same new products twice).
// A run that stopped (the site restarted) starts again from the top: the products it already made are found by name or code
// and updated, so nothing is doubled. From WhatsApp (OwnerFiles) the result goes back to the chat when it ends (Reply).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class ShopXls
    {
        public const int Inline = 300;   // lines imported inside the request

        const string Schema = @"
IF OBJECT_ID('dbo.ShopXlsJobs') IS NULL
BEGIN
  CREATE TABLE dbo.ShopXlsJobs(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, FileName NVARCHAR(120) NULL,
    Who NVARCHAR(8) NOT NULL DEFAULT 'web', State NVARCHAR(8) NOT NULL DEFAULT 'queued', Rows NVARCHAR(MAX) NULL, Total INT NOT NULL DEFAULT 0, Done INT NOT NULL DEFAULT 0,
    Result NVARCHAR(MAX) NULL, Error NVARCHAR(400) NULL, Reply NVARCHAR(400) NULL, Tries INT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), StartedAt DATETIME2 NULL, BeatAt DATETIME2 NULL, EndedAt DATETIME2 NULL);
  CREATE INDEX IX_ShopXlsJobs_Store ON dbo.ShopXlsJobs(StoreId, Id);
END";
        static volatile bool ready;
        static void Ensure(SqlConnection c) { if (ready) return; using (var cmd = Db.Cmd(c, Schema)) cmd.ExecuteNonQuery(); ready = true; }

        // a sheet waiting or running for this store (a run that stopped beating 3 minutes ago is not)
        public static bool Busy(SqlConnection c, int storeId)
        {
            Ensure(c);
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.ShopXlsJobs WHERE StoreId=@s AND (State='queued' OR (State='run' AND BeatAt>DATEADD(MINUTE,-3,SYSUTCDATETIME())))", "@s", storeId))
                return (int)cmd.ExecuteScalar() > 0;
        }
        public const string BusyText = "فيه ملف منتجات تاني بيترفع على «متجري» دلوقتي. استنى لما يخلص وبعدين ارفع ده.";

        // the job for these rows (already read and checked: a «الاسم» and a «السعر»); who: web / app / wa; reply: OwnerFiles' chat
        public static int Start(SqlConnection c, StoreInfo s, string fileName, List<string[]> rows, string who, string reply)
        {
            Ensure(c);
            if (Busy(c, s.Id)) throw new ShopException("busy", BusyText);
            int total = Math.Max(0, rows.Count(r => r.Any(x => !string.IsNullOrWhiteSpace(x))) - 1), id;
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.ShopXlsJobs(StoreId, FileName, Who, Rows, Total, Reply) OUTPUT INSERTED.Id VALUES(@s, @f, @w, @r, @t, @rp)",
                "@s", s.Id, "@f", Cut(fileName, 120), "@w", who, "@r", Web.Js.Serialize(rows), "@t", total, "@rp", (object)Cut(reply, 400) ?? DBNull.Value))
                id = (int)cmd.ExecuteScalar();
            HostingEnvironment.QueueBackgroundWorkItem(ct => Run(id, ct));
            return id;
        }

        // the latest job (id 0) or this one, for the owner's page to follow
        public static Dictionary<string, object> Status(SqlConnection c, Shop sh, int id)
        {
            Ensure(c);
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id, FileName, State, Total, Done, Result, Error, CreatedAt, EndedAt FROM dbo.ShopXlsJobs WHERE StoreId=@s AND (@i=0 OR Id=@i) ORDER BY Id DESC", "@s", sh.StoreId, "@i", id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                var d = new Dictionary<string, object> { { "id", (int)r["Id"] }, { "file", r["FileName"] as string ?? "" }, { "state", (string)r["State"] }, { "total", (int)r["Total"] }, { "done", (int)r["Done"] }, { "error", r["Error"] as string ?? "" } };
                var res = ShopJson.Obj(r["Result"] as string); if (res != null) foreach (var kv in res) d[kv.Key] = kv.Value;   // added, updated, cats, errors, errorCount, note
                return d;
            }
        }

        // one that waited or stopped beating (the site restarted): run again (the catalog lane, ShopGoods.Run)
        public static void Resume()
        {
            var ids = new List<int>();
            using (var c = Db.Open())
            {
                Ensure(c);
                // three tries, then it's failed (a sheet that stops the site every time mustn't run forever)
                using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopXlsJobs SET State='failed', Error=N'الرفع وقف أكتر من مرة', EndedAt=SYSUTCDATETIME() WHERE State='run' AND BeatAt<DATEADD(MINUTE,-3,SYSUTCDATETIME()) AND Tries>=3")) cmd.ExecuteNonQuery();
                using (var cmd = Db.Cmd(c, "SELECT TOP 5 Id FROM dbo.ShopXlsJobs WHERE (State='queued' AND CreatedAt<DATEADD(MINUTE,-1,SYSUTCDATETIME())) OR (State='run' AND BeatAt<DATEADD(MINUTE,-3,SYSUTCDATETIME())) ORDER BY Id"))
                using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(r.GetInt32(0));
            }
            foreach (var id in ids) { int i = id; HostingEnvironment.QueueBackgroundWorkItem(ct => Run(i, ct)); }
        }

        static async Task Run(int id, CancellationToken ct)
        {
            int storeId = 0; string file = "", reply = null; ShopExcel.Imported done = null; string fail = null;
            try
            {
                List<string[]> rows;
                using (var c = Db.Open())
                {
                    // claimed: the one that changes the row runs it
                    using (var cmd = Db.Cmd(c, @"UPDATE dbo.ShopXlsJobs SET State='run', StartedAt=ISNULL(StartedAt, SYSUTCDATETIME()), BeatAt=SYSUTCDATETIME(), Tries=Tries+1, Done=0
                        OUTPUT INSERTED.StoreId, INSERTED.FileName, INSERTED.Rows, INSERTED.Reply
                        WHERE Id=@i AND (State='queued' OR (State='run' AND BeatAt<DATEADD(MINUTE,-3,SYSUTCDATETIME())))", "@i", id))
                    using (var r = cmd.ExecuteReader())
                    {
                        if (!r.Read()) return;
                        storeId = r.GetInt32(0); file = r["FileName"] as string ?? ""; reply = r["Reply"] as string;
                        rows = Web.Js.Deserialize<List<string[]>>(r["Rows"] as string ?? "[]") ?? new List<string[]>();
                    }
                    var s = Db.StoreById(c, storeId); var sh = s == null ? null : Shops.ByStore(c, storeId);
                    if (sh == null) { fail = "المتجر مش موجود"; }
                    else
                    {
                        DateTime last = DateTime.UtcNow;
                        done = ShopExcel.ImportRows(c, s, sh, rows, false, (n, total) =>
                        {
                            ct.ThrowIfCancellationRequested();
                            if ((DateTime.UtcNow - last).TotalSeconds < 2 && n < total) return;
                            last = DateTime.UtcNow;
                            using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopXlsJobs SET Done=@d, BeatAt=SYSUTCDATETIME() WHERE Id=@i", "@d", n, "@i", id)) cmd.ExecuteNonQuery();
                        });
                    }
                }
            }
            catch (ShopException ex) { fail = ex.Message; }
            catch (OperationCanceledException) { return; }   // the site is stopping: Resume runs it again
            catch (Exception ex) { Log.Error(ex); fail = "حصلت مشكلة وإحنا بنرفع الملف"; }

            try
            {
                using (var c = Db.Open())
                {
                    var result = done == null ? null : Web.Js.Serialize(new Dictionary<string, object> { { "added", done.Added }, { "updated", done.Updated }, { "cats", done.Cats },
                        { "errors", done.Errors.Take(40).ToArray() }, { "errorCount", done.Errors.Count }, { "note", done.Note() ?? "" } });
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopXlsJobs SET State=@st, Done=CASE WHEN @st='done' THEN Total ELSE Done END, Result=@r, Error=@e, Rows=NULL, EndedAt=SYSUTCDATETIME() WHERE Id=@i",
                        "@st", fail == null ? "done" : "failed", "@r", (object)result ?? DBNull.Value, "@e", (object)Cut(fail, 400) ?? DBNull.Value, "@i", id)) cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex) { Log.Error(ex); }
            if (!string.IsNullOrEmpty(reply))
                try { await OwnerFiles.SheetDone(reply, storeId, file, done, fail, "sb-xls-done-" + id); } catch (Exception ex) { Log.Error(ex); }
        }

        static string Cut(string v, int n) { return v == null ? null : v.Length > n ? v.Substring(0, n) : v; }
    }
}
