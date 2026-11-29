// «❓ أسئلة المساعد ماعرفش يرد عليها» (the user, 2026-11-30): the questions customers asked on WhatsApp, Messenger, Instagram and
// Telegram that the assistant had no answer for, kept per store until the owner answers them. The answer goes into the store's data
// (one text part, «❓ أسئلة الزباين وإجاباتها»), so the assistant answers it from then on, on every channel.
//
// Found in the background (Jobs.cs, lane "due"): a store with new customer messages is read at most every ScanHours, from where the
// last read stopped (no further back than 3 days). One short Claude call gets the unanswered questions; it also sees the questions
// still open, so the same one asked again counts one more instead of a new row. A question the owner answered or set aside
// («مش مهم») never comes back by the same words.
// The dashboard: a card at the top of «📚 داتا المتجر» and a number on its tab (me.gaps); api/gaps.ashx.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class Gaps
    {
        public const string ItemTitle = "❓ أسئلة الزباين وإجاباتها";
        const int ScanHours = 12, BackDays = 3, MaxOpen = 60, PerRun = 4;

        const string Schema = @"
IF OBJECT_ID('dbo.KbGaps') IS NULL
BEGIN
  CREATE TABLE dbo.KbGaps(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Question NVARCHAR(300) NOT NULL, QKey NVARCHAR(300) NOT NULL,
    Asks INT NOT NULL DEFAULT 1, Chan NVARCHAR(20) NULL,
    FirstAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), LastAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    Status NVARCHAR(8) NOT NULL DEFAULT 'open', Answer NVARCHAR(2000) NULL, DoneAt DATETIME2 NULL);
  CREATE INDEX IX_KbGaps_Store ON dbo.KbGaps(StoreId, Status);
END
IF OBJECT_ID('dbo.KbGapScan') IS NULL
  CREATE TABLE dbo.KbGapScan(StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE, ScannedAt DATETIME2 NOT NULL, UpTo DATETIME2 NOT NULL);";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public static int OpenCount(SqlConnection c, int storeId)
        {
            try { using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.KbGaps WHERE StoreId=@s AND Status='open'", "@s", storeId)) return (int)cmd.ExecuteScalar(); }
            catch (SqlException) { return 0; }   // before Ensure ran
        }

        // ---------- the background read ----------
        public static async Task Run(SqlConnection c, CancellationToken ct)
        {
            var due = new List<Tuple<int, DateTime>>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP (@n) s.Id, ISNULL(g.UpTo, DATEADD(DAY, -@b, SYSUTCDATETIME())) AS Since FROM dbo.Stores s LEFT JOIN dbo.KbGapScan g ON g.StoreId=s.Id
                WHERE s.Status='active' AND s.IsAdmin=0 AND (g.ScannedAt IS NULL OR g.ScannedAt < DATEADD(HOUR, -@h, SYSUTCDATETIME()))
                  AND (EXISTS (SELECT 1 FROM dbo.WaMessages w WHERE w.StoreId=s.Id AND w.FromCustomer=1 AND w.CreatedAt > ISNULL(g.UpTo, DATEADD(DAY, -@b, SYSUTCDATETIME())))
                    OR EXISTS (SELECT 1 FROM dbo.MetaMessages m WHERE m.StoreId=s.Id AND m.FromCustomer=1 AND m.Channel<>'fbc' AND m.CreatedAt > ISNULL(g.UpTo, DATEADD(DAY, -@b, SYSUTCDATETIME()))))
                ORDER BY g.ScannedAt", "@n", PerRun, "@b", BackDays, "@h", ScanHours))
            using (var r = cmd.ExecuteReader()) while (r.Read()) due.Add(Tuple.Create((int)r[0], DateTime.SpecifyKind((DateTime)r[1], DateTimeKind.Utc)));
            foreach (var x in due)
            {
                if (ct.IsCancellationRequested) return;
                try { await Scan(c, x.Item1, x.Item2); }
                catch (Exception ex) { Log.Error(ex); }
            }
        }

        static async Task Scan(SqlConnection c, int storeId, DateTime since)
        {
            var now = DateTime.UtcNow; var floor = now.AddDays(-BackDays);
            if (since < floor) since = floor;
            // claimed first: a failure below waits for the next read instead of trying every few minutes
            using (var cmd = Db.Cmd(c, @"MERGE dbo.KbGapScan AS t USING (SELECT @s AS StoreId) AS v ON t.StoreId=v.StoreId
                WHEN MATCHED THEN UPDATE SET ScannedAt=@now WHEN NOT MATCHED THEN INSERT (StoreId, ScannedAt, UpTo) VALUES (@s, @now, @since);", "@s", storeId, "@now", now, "@since", since)) cmd.ExecuteNonQuery();
            var s = Db.StoreById(c, storeId);
            if (s == null || Billing.Expired(s)) return;

            // the chats since then, each one together: customer lines and the replies (the assistant's or the owner's)
            var rows = new List<Tuple<string, string, bool, string, DateTime>>();   // chan, chat, customer, body, at
            using (var cmd = Db.Cmd(c, @"SELECT TOP 600 * FROM (
                    SELECT 'wa' AS Chan, ChatId, FromCustomer, Body, CreatedAt, Id FROM dbo.WaMessages WHERE StoreId=@s AND CreatedAt > @f
                    UNION ALL SELECT Channel, ChatId, FromCustomer, Body, CreatedAt, Id FROM dbo.MetaMessages WHERE StoreId=@s AND Channel<>'fbc' AND CreatedAt > @f) x
                ORDER BY CreatedAt DESC", "@s", storeId, "@f", since))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) rows.Add(Tuple.Create((string)r[0], (string)r[1], (bool)r[2], (string)r[3], DateTime.SpecifyKind((DateTime)r[4], DateTimeKind.Utc)));
            if (rows.Count == 0) return;
            var upTo = rows.Max(x => x.Item5);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.KbGapScan SET UpTo=@u WHERE StoreId=@s", "@u", upTo, "@s", storeId)) cmd.ExecuteNonQuery();
            if (rows.Count(x => x.Item3) < 2 || !rows.Any(x => !x.Item3)) return;   // nothing asked, or nothing answered: no gap to find

            var lines = new List<string>(); var chans = new Dictionary<string, string>();
            foreach (var chat in rows.GroupBy(x => x.Item1 + ":" + x.Item2))
            {
                lines.Add("--- محادثة " + Chan(chat.First().Item1));
                foreach (var m in chat.OrderBy(x => x.Item5))
                {
                    string body = (m.Item4 ?? "").Replace("\n", " ").Trim();
                    if (body.Length == 0) continue;
                    lines.Add((m.Item3 ? "زبون: " : "الرد: ") + (body.Length > 260 ? body.Substring(0, 260) + "…" : body));
                }
            }
            string text = string.Join("\n", lines);
            if (text.Length > 16000) text = text.Substring(text.Length - 16000);

            var open = new List<Tuple<int, string>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 40 Id, Question FROM dbo.KbGaps WHERE StoreId=@s AND Status='open' ORDER BY LastAt DESC", "@s", storeId))
            using (var r = cmd.ExecuteReader()) while (r.Read()) open.Add(Tuple.Create((int)r[0], (string)r[1]));

            var found = await Ask(c, s, text, open);
            if (found == null) return;
            string chanList = string.Join(",", rows.Select(x => x.Item1).Distinct());
            foreach (var g in found)
            {
                if (g.Same > 0 && open.Any(o => o.Item1 == g.Same))
                {
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.KbGaps SET Asks=Asks+@n, LastAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s AND Status='open'", "@n", g.N, "@id", g.Same, "@s", storeId)) cmd.ExecuteNonQuery();
                    continue;
                }
                string key = Key(g.Q);
                if (key.Length < 4) continue;
                int had;
                using (var cmd = Db.Cmd(c, "UPDATE dbo.KbGaps SET Asks=Asks+@n, LastAt=SYSUTCDATETIME() WHERE StoreId=@s AND QKey=@k AND Status='open'; SELECT COUNT(*) FROM dbo.KbGaps WHERE StoreId=@s AND QKey=@k",
                    "@n", g.N, "@s", storeId, "@k", key)) had = (int)cmd.ExecuteScalar();
                if (had > 0) continue;   // the same words: counted above while open; answered or set aside: not again
                if (OpenCount(c, storeId) >= MaxOpen) break;
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.KbGaps(StoreId, Question, QKey, Asks, Chan) VALUES (@s, @q, @k, @n, @ch)",
                    "@s", storeId, "@q", g.Q, "@k", key, "@n", g.N, "@ch", MetaApp.Cut(chanList, 20))) cmd.ExecuteNonQuery();
            }
        }

        static string Chan(string ch) { return ch == "wa" ? "واتساب" : ch == MetaApp.Fb ? "ماسنجر" : ch == MetaApp.Ig ? "إنستجرام" : ch == Tg.Ch ? "تيليجرام" : ch; }
        static string Key(string q) { var k = Crm.Fold(q ?? "").Trim(); return k.Length > 300 ? k.Substring(0, 300) : k; }

        internal class Found { public string Q; public int Same, N; }

        static async Task<List<Found>> Ask(SqlConnection c, StoreInfo s, string text, List<Tuple<int, string>> open)
        {
            var sys = new StringBuilder()
                .Append("إنت بتساعد صاحب متجر يكمّل داتا المساعد الآلي بتاعه. قدامك محادثات زباين مع المتجر على الواتساب والمسنجر والإنستجرام وتيليجرام (زبون: كلام الزبون، الرد: رد المساعد أو صاحب المتجر).\n")
                .Append("طلّع الأسئلة اللي الزبون سألها عن المتجر والرد ماكانش فيه إجابتها: قال إنه مش عارف، أو مفيش معلومة، أو هيسأل ويرد، أو حوّله للمتجر أو لرقم تاني، أو رد بكلام عام من غير الإجابة.\n")
                .Append("بس الأسئلة اللي إجابتها واحدة لكل الزباين وصاحب المتجر يقدر يكتبها مرة: المنتجات والمقاسات والألوان والخامات والأسعار، الشحن ومدته وأماكنه، الدفع، الاستبدال والاسترجاع، المواعيد والعنوان والفروع.\n")
                .Append("ماتطلّعش: حالة أوردر زبون معيّن، شكوى شخصية، سلامات وشكر، أسئلة المساعد جاوبها، أو أي حاجة فيها اسم أو رقم موبايل أو عنوان حد.\n")
                .Append("اكتب كل سؤال بالعامية المصرية في جملة قصيرة واضحة لصاحب المتجر (مثلًا: «الجاكيت الجلد فيه مقاس XXL؟»)، والأسئلة اللي معناها واحد سؤال واحد.\n")
                .Append("رجّع JSON بس من غير أي كلام قبله أو بعده: {\"gaps\":[{\"q\":\"السؤال\",\"same\":0,\"n\":1}]}\n")
                .Append("- n: عدد الزباين اللي سألوه في المحادثات دي.\n- same: رقم السؤال من القايمة اللي تحت لو هو نفس السؤال بالمعنى، وإلا 0.\n- بحد أقصى 8. لو مفيش رجّع {\"gaps\":[]}.");
            if (open.Count > 0) sys.Append("\n\nأسئلة مستنية إجابة من قبل كده:\n").Append(string.Concat(open.Select(o => o.Item1 + ". " + o.Item2 + "\n")));
            try
            {
                var p = new MessageCreateParams
                {
                    Model = Claude.Model, MaxTokens = 900,
                    System = new List<TextBlockParam> { new TextBlockParam { Text = sys.ToString() } },
                    Messages = new List<MessageParam> { new UserMessageParam { Content = text } },
                };
                Message resp = await Claude.Client().Messages.Create(p);
                Db.AddUsage(c, s.Id, 0, resp.Usage.InputTokens, resp.Usage.CacheReadInputTokens ?? 0, resp.Usage.CacheCreationInputTokens ?? 0, resp.Usage.OutputTokens);
                var sb = new StringBuilder();
                foreach (ContentBlock block in resp.Content) if (block.TryPickText(out TextBlock t)) sb.Append(t.Text);
                return Parse(sb.ToString());
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        internal static List<Found> Parse(string raw)
        {
            int a = (raw ?? "").IndexOf('{'), b = (raw ?? "").LastIndexOf('}');
            if (a < 0 || b <= a) return null;
            var list = new List<Found>();
            using (var doc = JsonDocument.Parse(raw.Substring(a, b - a + 1)))
            {
                JsonElement arr;
                if (!doc.RootElement.TryGetProperty("gaps", out arr) || arr.ValueKind != JsonValueKind.Array) return list;
                foreach (var g in arr.EnumerateArray().Take(8))
                {
                    if (g.ValueKind != JsonValueKind.Object) continue;
                    string q = (WaJson.S(g, "q") ?? "").Replace("*", "").Replace("\n", " ").Trim();
                    if (q.Length < 4) continue;
                    if (q.Length > 200) q = q.Substring(0, 200);
                    int same = 0, n = 1; JsonElement v;
                    if (g.TryGetProperty("same", out v) && v.ValueKind == JsonValueKind.Number) v.TryGetInt32(out same);
                    if (g.TryGetProperty("n", out v) && v.ValueKind == JsonValueKind.Number) v.TryGetInt32(out n);
                    list.Add(new Found { Q = q, Same = same, N = Math.Max(1, Math.Min(50, n)) });
                }
            }
            return list;
        }

        // ---------- the owner ----------
        public static Dictionary<string, object> Json(SqlConnection c, int storeId)
        {
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 60 Id, Question, Asks, Chan, FirstAt, LastAt FROM dbo.KbGaps WHERE StoreId=@s AND Status='open' ORDER BY Asks DESC, LastAt DESC", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    list.Add(new Dictionary<string, object> { { "id", r["Id"] }, { "q", r["Question"] }, { "asks", r["Asks"] }, { "chan", r["Chan"] as string ?? "" },
                        { "first", Billing.Iso(r["FirstAt"]) }, { "last", Billing.Iso(r["LastAt"]) } });
            int done;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.KbGaps WHERE StoreId=@s AND Status='done'", "@s", storeId)) done = (int)cmd.ExecuteScalar();
            return new Dictionary<string, object> { { "open", list }, { "done", done }, { "item", ItemTitle } };
        }

        // The answer joins the store's data (one text part for all of them), so the assistant knows it from now on. null = done.
        public static string Answer(SqlConnection c, StoreInfo s, int id, string answer)
        {
            answer = (answer ?? "").Trim();
            if (answer.Length < 2) return "اكتب الإجابة الأول.";
            if (answer.Length > 1500) return "الإجابة طويلة أوي، اختصرها في 1500 حرف.";
            string q;
            using (var cmd = Db.Cmd(c, "SELECT Question FROM dbo.KbGaps WHERE Id=@id AND StoreId=@s AND Status='open'", "@id", id, "@s", s.Id)) q = cmd.ExecuteScalar() as string;
            if (q == null) return "السؤال ده مش موجود، أو اتجاوب قبل كده.";
            string block = "س: " + q + "\nج: " + answer;
            int itemId = 0; string content = null;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id, Content FROM dbo.KnowledgeItems WHERE StoreId=@s AND Title=@t AND SourceType='text' ORDER BY Id", "@s", s.Id, "@t", ItemTitle))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { itemId = (int)r[0]; content = (string)r[1]; }
            string full = content == null ? "أسئلة زباين المتجر وإجاباتها (صاحب المتجر كتبها):\n\n" + block : content.TrimEnd() + "\n\n" + block;
            var err = KnowledgeHandler.CheckSize(c, s.Id, itemId, full) ?? Storage.CheckRoom(c, block.Length);
            if (err != null) return err;
            if (itemId == 0) KnowledgeHandler.Insert(c, s.Id, ItemTitle, "text", null, full);
            else
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.KnowledgeItems SET Content=@c, UpdatedAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s", "@c", full, "@id", itemId, "@s", s.Id)) cmd.ExecuteNonQuery();
                Db.BumpVersion(c, s.Id);
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.KbGaps SET Status='done', Answer=@a, DoneAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s", "@a", answer, "@id", id, "@s", s.Id)) cmd.ExecuteNonQuery();
            return null;
        }

        public static bool Skip(SqlConnection c, int storeId, int id)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.KbGaps SET Status='skip', DoneAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s AND Status='open'", "@id", id, "@s", storeId)) return cmd.ExecuteNonQuery() > 0;
        }
    }

    // api/gaps.ashx: GET the open questions · POST ?action=answer {id, answer} · ?action=skip {id}
    public class GapsHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (req.HttpMethod == "GET") { Web.Json(res, 200, Gaps.Json(c, s.Id)); return; }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    if (!Web.Allow("gaps:" + s.Id, 120, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "تعديلات كتير، استنى شوية."); return; }
                    var b = Web.Body(req, 8000);
                    var id = Web.Int(b, "id");
                    if (id == null) { Web.Error(res, 400, "bad_request"); return; }
                    string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
                    if (action == "answer")
                    {
                        var err = Gaps.Answer(c, s, id.Value, Web.Str(b, "answer", 1600));
                        if (err != null) { Web.Error(res, 400, "cant", err); return; }
                    }
                    else if (action == "skip") { if (!Gaps.Skip(c, s.Id, id.Value)) { Web.Error(res, 404, "not_found", "السؤال ده مش موجود."); return; } }
                    else { Web.Error(res, 404, "unknown_action"); return; }
                    Web.Json(res, 200, Gaps.Json(c, s.Id));
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) when (Storage.IsFull(ex)) { Log.Error(ex); Web.Error(res, 507, "storage_full", Storage.FullMessage); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }
    }
}
