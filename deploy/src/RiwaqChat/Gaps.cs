// «❓ أسئلة المساعد ماعرفش يرد عليها» (the user, 2026-11-30): the questions customers asked on WhatsApp, Messenger, Instagram and
// Telegram that the assistant had no answer for, kept per store until the owner answers them. The answer goes into the store's data
// (one text part, «❓ أسئلة الزباين وإجاباتها»), so the assistant answers it from then on, on every channel.
//
// Found in the background (Jobs.cs, lane "due"): a store with new customer messages is read at most every ScanHours, from where the
// last read stopped (no further back than 3 days). One short Claude call gets the unanswered questions; it also sees the questions
// still open, so the same one asked again counts one more instead of a new row. A question the owner answered or set aside
// («مش مهم») never comes back by the same words.
// The dashboard: a card at the top of «🎓 علّم مساعدك» and a number on its tab (me.gaps); api/gaps.ashx.
// Who asked (the user, 2026-12-07: «لو الرساله دي جت من الواتس او الماسنجر نذكر اسم الشخص»): every chat is numbered for Claude, which
// says which ones asked each question (dbo.KbGapAsks). The owner sees their names (InboxChats: the name found for them, else the one
// their own WhatsApp shows), each opening the chat in «محادثاتي»; Messenger / Instagram names are asked of Meta right then.
// Sooner when the assistant said it didn't know (the user, 2026-12-26, «زين باي»: «مش متأكد… هتأكد من الإدارة وأرجعلك» at 23:38 waited for
// the next 12-hourly read; «في حاله شبه دي لازم يتضاف في الاسئله اللي البوت معرفش يرد عليها»): a reply of the assistant's with words like
// «مش متأكد» / «معنديش معلومة» / «هتأكد وأرجعلك» makes the store due again SoonMin after its last read, once the chat has been quiet
// SettleMin (the owner may still answer it by hand, and that answer is kept too).
// The owner hears of them (the user, 2026-12-12: «عايز اي تاجر يتعدى 2 اسئله تبعتله رساله واتس تنبهه ان فيه اسئله البوت ماردش عليها
// وتبعتله اللينك»): Tell, below.
// «المساعد بيتعلم منك» (the user, 2026-12-18: «هل فيه طريقه نخليه يتعلم»): the same read also finds what the owner answered by hand
// (a question he answered in a chat, Src "hand") and what the assistant said wrong (Src "fix"), and keeps his answer ready (Suggest):
// one «✓» saves it. Nothing goes into the store's data before he says so. From «محادثاتي» he can mark a reply wrong and write the
// right one (Fix): the owner's goes in at once, a team member's waits here for him. A "fix" goes into «✅ تصحيحات صاحب المتجر».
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
        const int ScanHours = 12, BackDays = 3, MaxOpen = 60, PerRun = 4, MaxAskers = 20, ShowAskers = 6, SoonMin = 30, SettleMin = 10;
        // words of a reply that had no answer (the assistant's own lines only, never the owner's «owner:…»)
        static readonly string[] UnsureWords = { "مش متأكد", "مش متأكّد", "مش عارف", "معرفش", "مااعرفش", "ماعرفش", "معنديش معلوم", "ماعنديش معلوم", "مش عندي معلوم",
            "مش عندي تفاصيل", "معنديش تفاصيل", "مفيش عندي معلوم", "هتأكد", "هتأكّد", "هاتأكد", "أرجعلك", "ارجعلك", "هرجعلك", "مش متوفر عندي" };
        static string Unsure(string alias) { return "(" + string.Join(" OR ", UnsureWords.Select(w => alias + ".Body LIKE N'%" + w + "%'")) + ")"; }
        static readonly string SoonSql = @"(g.ScannedAt < DATEADD(MINUTE, -" + SoonMin + @", SYSUTCDATETIME()) AND (
                    EXISTS (SELECT 1 FROM dbo.WaMessages w WHERE w.StoreId=s.Id AND w.FromCustomer=0 AND (w.MsgId IS NULL OR w.MsgId NOT LIKE 'owner:%') AND w.CreatedAt > g.UpTo AND " + Unsure("w") + @")
                    OR EXISTS (SELECT 1 FROM dbo.MetaMessages m WHERE m.StoreId=s.Id AND m.FromCustomer=0 AND m.Channel<>'fbc' AND (m.MsgId IS NULL OR m.MsgId NOT LIKE 'owner:%') AND m.CreatedAt > g.UpTo AND " + Unsure("m") + @"))
                  AND NOT EXISTS (SELECT 1 FROM dbo.WaMessages w WHERE w.StoreId=s.Id AND w.CreatedAt > DATEADD(MINUTE, -" + SettleMin + @", SYSUTCDATETIME()))
                  AND NOT EXISTS (SELECT 1 FROM dbo.MetaMessages m WHERE m.StoreId=s.Id AND m.Channel<>'fbc' AND m.CreatedAt > DATEADD(MINUTE, -" + SettleMin + @", SYSUTCDATETIME())))";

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
-- who asked it: «محادثاتي»'s chat (chan wa<line> / fb / ig / tg), its name read from InboxChats when shown (2026-12-07)
IF OBJECT_ID('dbo.KbGapAsks') IS NULL
  CREATE TABLE dbo.KbGapAsks(GapId INT NOT NULL REFERENCES dbo.KbGaps(Id) ON DELETE CASCADE, Chan NVARCHAR(10) NOT NULL, ChatId NVARCHAR(100) NOT NULL,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY (GapId, Chan, ChatId));
IF OBJECT_ID('dbo.KbGapScan') IS NULL
  CREATE TABLE dbo.KbGapScan(StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE, ScannedAt DATETIME2 NOT NULL, UpTo DATETIME2 NOT NULL);
-- the owner told on WhatsApp (Tell): when, the newest question then, how many waited, why it didn't go (2026-12-12)
IF OBJECT_ID('dbo.KbGapTells') IS NULL
  CREATE TABLE dbo.KbGapTells(StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    MaxId INT NOT NULL, N INT NOT NULL, Note NVARCHAR(300) NULL);
-- «المساعد بيتعلم منك» (the user, 2026-12-18): Src hand = the owner answered it by hand in a chat, fix = the assistant said it wrong;
-- Suggest = the answer ready for his «✓» (his own words), Wrong = what the assistant had said
IF COL_LENGTH('dbo.KbGaps', 'Src') IS NULL ALTER TABLE dbo.KbGaps ADD Src NVARCHAR(8) NULL, Suggest NVARCHAR(1500) NULL, Wrong NVARCHAR(500) NULL;";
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
                WHERE s.Status='active' AND s.IsAdmin=0 AND (g.ScannedAt IS NULL OR g.ScannedAt < DATEADD(HOUR, -@h, SYSUTCDATETIME()) OR " + SoonSql + @")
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

            // the chats since then, each one together: customer lines and the replies (the assistant's or the owner's).
            // chan = «محادثاتي»'s: wa<line> (each WhatsApp number its own chats), fb, ig, tg
            // @f / @u as DATETIME2: a plain DateTime parameter is the old DATETIME type (rounded to ~3 ms), so the newest messages were
            // read again by the next scan and their questions counted twice (found 2026-12-07 with «مين سأل»)
            var rows = new List<Tuple<string, string, bool, string, DateTime>>();   // chan, chat, customer, body, at
            var byHand = new HashSet<Tuple<string, string, DateTime>>();   // the owner's / the team's own lines (MsgId owner:…): «صاحب المتجر»
            using (var cmd = Db.Cmd(c, @"SELECT TOP 600 * FROM (
                    SELECT 'wa' + CAST(Line AS NVARCHAR(6)) AS Chan, ChatId, FromCustomer, Body, CreatedAt, Id, CASE WHEN MsgId LIKE 'owner:%' THEN 1 ELSE 0 END AS Hand FROM dbo.WaMessages WHERE StoreId=@s AND CreatedAt > @f
                    UNION ALL SELECT Channel, ChatId, FromCustomer, Body, CreatedAt, Id, CASE WHEN MsgId LIKE 'owner:%' THEN 1 ELSE 0 END FROM dbo.MetaMessages WHERE StoreId=@s AND Channel<>'fbc' AND CreatedAt > @f) x
                ORDER BY CreatedAt DESC", "@s", storeId, "@f", since))
            {
                cmd.Parameters["@f"].SqlDbType = System.Data.SqlDbType.DateTime2;
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        var row = Tuple.Create((string)r[0], (string)r[1], (bool)r[2], (string)r[3], DateTime.SpecifyKind((DateTime)r[4], DateTimeKind.Utc));
                        rows.Add(row);
                        if (!row.Item3 && Convert.ToInt32(r[6]) == 1) byHand.Add(Tuple.Create(row.Item1, row.Item2, row.Item5));
                    }
            }
            if (rows.Count == 0) return;
            var upTo = rows.Max(x => x.Item5);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.KbGapScan SET UpTo=@u WHERE StoreId=@s", "@u", upTo, "@s", storeId))
            {
                cmd.Parameters["@u"].SqlDbType = System.Data.SqlDbType.DateTime2;
                cmd.ExecuteNonQuery();
            }
            if (rows.Count(x => x.Item3) < 2 || !rows.Any(x => !x.Item3)) return;   // nothing asked, or nothing answered: no gap to find

            // each chat numbered, so Claude can say which ones asked (its number, never the customer's id, goes to Claude)
            var lines = new List<string>(); var chats = new List<Tuple<string, string>>();   // chats[k - 1] = chat number k: chan, chat id
            foreach (var chat in rows.GroupBy(x => x.Item1 + ":" + x.Item2))
            {
                chats.Add(Tuple.Create(chat.First().Item1, chat.First().Item2));
                lines.Add("--- محادثة رقم " + chats.Count + " (" + Chan(chat.First().Item1) + ")");
                foreach (var m in chat.OrderBy(x => x.Item5))
                {
                    string body = (m.Item4 ?? "").Replace("\n", " ").Trim();
                    if (body.Length == 0) continue;
                    lines.Add((m.Item3 ? "زبون: " : byHand.Contains(Tuple.Create(m.Item1, m.Item2, m.Item5)) ? "صاحب المتجر: " : "المساعد: ") + (body.Length > 260 ? body.Substring(0, 260) + "…" : body));
                }
            }
            string text = string.Join("\n", lines);
            if (text.Length > 16000) text = text.Substring(text.Length - 16000);

            var open = new List<Tuple<int, string>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 40 Id, Question FROM dbo.KbGaps WHERE StoreId=@s AND Status='open' ORDER BY LastAt DESC", "@s", storeId))
            using (var r = cmd.ExecuteReader()) while (r.Read()) open.Add(Tuple.Create((int)r[0], (string)r[1]));

            var found = await Ask(c, s, text, open);
            if (found == null) return;
            foreach (var g in found)
            {
                var asked = g.Chats.Where(k => k >= 1 && k <= chats.Count).Distinct().Select(k => chats[k - 1]).ToList();
                // where it was asked: the chats that asked it, else (Claude didn't say) every channel read this time
                string chanList = string.Join(",", (asked.Count > 0 ? asked.Select(x => x.Item1) : rows.Select(x => x.Item1)).Select(Kind).Distinct());
                int gapId;
                if (g.Same > 0 && open.Any(o => o.Item1 == g.Same))
                {
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.KbGaps SET Asks=Asks+@n, LastAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s AND Status='open'", "@n", g.N, "@id", g.Same, "@s", storeId)) cmd.ExecuteNonQuery();
                    gapId = g.Same;
                    Learnt(c, storeId, gapId, g);
                }
                else
                {
                    string key = Key(g.Q);
                    if (key.Length < 4) continue;
                    object had;   // the open one with the same words (counted here), -1 = answered or set aside: not again
                    using (var cmd = Db.Cmd(c, @"UPDATE dbo.KbGaps SET Asks=Asks+@n, LastAt=SYSUTCDATETIME() WHERE StoreId=@s AND QKey=@k AND Status='open';
                        SELECT TOP 1 CASE WHEN Status='open' THEN Id ELSE -1 END FROM dbo.KbGaps WHERE StoreId=@s AND QKey=@k ORDER BY CASE WHEN Status='open' THEN 0 ELSE 1 END",
                        "@n", g.N, "@s", storeId, "@k", key)) had = cmd.ExecuteScalar();
                    if (had is int) { gapId = (int)had; if (gapId < 0) continue; }
                    else
                    {
                        if (OpenCount(c, storeId) >= MaxOpen) break;
                        using (var cmd = Db.Cmd(c, "INSERT INTO dbo.KbGaps(StoreId, Question, QKey, Asks, Chan) OUTPUT INSERTED.Id VALUES (@s, @q, @k, @n, @ch)",
                            "@s", storeId, "@q", g.Q, "@k", key, "@n", g.N, "@ch", MetaApp.Cut(chanList, 20))) gapId = (int)cmd.ExecuteScalar();
                    }
                    Learnt(c, storeId, gapId, g);
                }
                await Askers(c, s, gapId, asked);
            }
        }

        // what the owner said by hand (A) / what the assistant said wrong (Wrong): kept on the open question, never over one already kept
        static void Learnt(SqlConnection c, int storeId, int gapId, Found g)
        {
            if (string.IsNullOrEmpty(g.A) && string.IsNullOrEmpty(g.Wrong)) return;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.KbGaps SET Src=CASE WHEN @w IS NOT NULL THEN 'fix' ELSE ISNULL(Src, 'hand') END,
                    Suggest=ISNULL(Suggest, @a), Wrong=ISNULL(Wrong, @w) WHERE Id=@id AND StoreId=@s AND Status='open'",
                "@a", (object)g.A ?? DBNull.Value, "@w", (object)g.Wrong ?? DBNull.Value, "@id", gapId, "@s", storeId)) cmd.ExecuteNonQuery();
        }

        // who asked it (the owner sees their names, each one opens its chat in «محادثاتي»), and their name looked for now
        static async Task Askers(SqlConnection c, StoreInfo s, int gapId, List<Tuple<string, string>> asked)
        {
            foreach (var x in asked.Take(MaxAskers))
            {
                try
                {
                    using (var cmd = Db.Cmd(c, @"MERGE dbo.KbGapAsks AS t USING (SELECT @g AS G, @ch AS Ch, @c AS C) AS v ON t.GapId=v.G AND t.Chan=v.Ch AND t.ChatId=v.C
                        WHEN MATCHED THEN UPDATE SET At=SYSUTCDATETIME() WHEN NOT MATCHED THEN INSERT (GapId, Chan, ChatId) VALUES (@g, @ch, @c);", "@g", gapId, "@ch", x.Item1, "@c", x.Item2)) cmd.ExecuteNonQuery();
                    await Inbox.Learn(c, s, x.Item1, x.Item2);
                }
                catch (Exception ex) { Log.Error(ex); }
            }
        }

        // wa<line> → wa: the dashboard's channel names (GAP_CH) know the kind, not the number
        static string Kind(string ch) { return ch != null && ch.StartsWith("wa") ? "wa" : ch; }
        static string Chan(string ch) { ch = Kind(ch); return ch == "wa" ? "واتساب" : ch == MetaApp.Fb ? "ماسنجر" : ch == MetaApp.Ig ? "إنستجرام" : ch == Tg.Ch ? "تيليجرام" : ch; }
        static string Key(string q) { var k = Crm.Fold(q ?? "").Trim(); return k.Length > 300 ? k.Substring(0, 300) : k; }

        internal class Found { public string Q, A, Wrong; public int Same, N; public List<int> Chats = new List<int>(); }

        static async Task<List<Found>> Ask(SqlConnection c, StoreInfo s, string text, List<Tuple<int, string>> open)
        {
            var sys = new StringBuilder()
                .Append("إنت بتساعد صاحب متجر يكمّل داتا المساعد الآلي بتاعه. قدامك محادثات زباين مع المتجر على الواتساب والمسنجر والإنستجرام وتيليجرام، كل محادثة بتبدأ بـ«--- محادثة رقم» (زبون: كلام الزبون، المساعد: رد المساعد الآلي، صاحب المتجر: رد صاحب المتجر أو فريقه بإيدهم).\n")
                .Append("طلّع الأسئلة اللي الزبون سألها عن المتجر والمساعد ماكانش عنده إجابتها: قال إنه مش عارف، أو مفيش معلومة، أو هيسأل ويرد، أو حوّله للمتجر أو لرقم تاني، أو رد بكلام عام من غير الإجابة، أو صاحب المتجر رد عليه بنفسه قبل المساعد.\n")
                .Append("وطلّع كمان الأسئلة اللي المساعد قال فيها معلومة غلط: صاحب المتجر صحّحها بعده، أو الزبون قال صراحة إن الكلام ده غلط.\n")
                .Append("بس الأسئلة اللي إجابتها واحدة لكل الزباين وصاحب المتجر يقدر يكتبها مرة: المنتجات والمقاسات والألوان والخامات والأسعار، الشحن ومدته وأماكنه، الدفع، الاستبدال والاسترجاع، المواعيد والعنوان والفروع.\n")
                .Append("ماتطلّعش: حالة أوردر زبون معيّن، شكوى شخصية، سلامات وشكر، أسئلة المساعد جاوبها صح، أو أي حاجة فيها اسم أو رقم موبايل أو عنوان حد.\n")
                .Append("اكتب كل سؤال بالعامية المصرية في جملة قصيرة واضحة لصاحب المتجر (مثلًا: «الجاكيت الجلد فيه مقاس XXL؟»)، والأسئلة اللي معناها واحد سؤال واحد.\n")
                .Append("رجّع JSON بس من غير أي كلام قبله أو بعده: {\"gaps\":[{\"q\":\"السؤال\",\"same\":0,\"n\":1,\"chats\":[3],\"a\":\"\",\"wrong\":\"\"}]}\n")
                .Append("- n: عدد الزباين اللي سألوه في المحادثات دي.\n- chats: أرقام المحادثات اللي الزبون سأل فيها السؤال ده ومالقاش إجابته.\n- same: رقم السؤال من القايمة اللي تحت لو هو نفس السؤال بالمعنى، وإلا 0.\n")
                .Append("- a: لو صاحب المتجر نفسه جاوب السؤال في المحادثة إجابة تنفع لأي زبون: إجابته هو كإجابة عامة قصيرة، بنفس المعلومة اللي قالها (من غير اسم أو رقم أو عنوان حد، ومن غير حاجة خاصة بأوردر زبون واحد). ماتكتبش في a أي حاجة من عندك أو من كلام الزبون أو المساعد، ولو صاحب المتجر ماجاوبش سيبها فاضية.\n")
                .Append("- wrong: لو المساعد قال معلومة غلط: اللي قاله باختصار، وإلا سيبها فاضية.\n")
                .Append("- بحد أقصى 8. لو مفيش رجّع {\"gaps\":[]}.");
            if (open.Count > 0) sys.Append("\n\nأسئلة مستنية إجابة من قبل كده:\n").Append(string.Concat(open.Select(o => o.Item1 + ". " + o.Item2 + "\n")));
            try
            {
                var p = new MessageCreateParams
                {
                    Model = Claude.Model, MaxTokens = 1600,   // the owner's answers (a) too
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
                    string said = Clip(WaJson.S(g, "a"), 1500), wrong = Clip(WaJson.S(g, "wrong"), 500);
                    var f = new Found { Q = q, Same = same, N = Math.Max(1, Math.Min(50, n)), A = said, Wrong = wrong };
                    if (g.TryGetProperty("chats", out v) && v.ValueKind == JsonValueKind.Array)
                        foreach (var e in v.EnumerateArray().Take(MaxAskers)) { int k; if (e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out k) && k > 0) f.Chats.Add(k); }
                    list.Add(f);
                }
            }
            return list;
        }
        // null = nothing said (Claude writes "" for none)
        static string Clip(string t, int n) { t = (t ?? "").Replace("*", "").Trim(); if (t.Length < 2) return null; return t.Length > n ? t.Substring(0, n) : t; }

        // ---------- the owner hears of them on WhatsApp ----------
        // TellMin (3: «more than 2») or more waiting: a WhatsApp message to the owner from Sellybot's number (else from the store's own,
        // as PlanTell's go), with the questions asked most and the link to «🎓 علّم مساعدك»; the bell and the phone app too (kind "store",
        // /m/data). Again only once a question came after the last message (KbGapTells.MaxId) and TellDays passed. 10:00–21:00 Cairo.
        const int TellMin = 3, TellDays = 3, TellShow = 5, TellPerRun = 20;
        public const string TellLink = "https://sellybot.online/dashboard.html#data/ask";   // «علّم مساعدك» ← «أسئلة مستنية ردّك»

        public static async Task Tell(SqlConnection c, CancellationToken ct)
        {
            int every; if (!int.TryParse(Web.Setting("GapTellEverySec"), out every) || every < 1) every = 600;   // the setting: tests only
            if (!Web.Allow("gap-tell", 1, TimeSpan.FromSeconds(every))) return;
            int h = Carriers.Cairo(DateTime.UtcNow).Hour;
            if (Web.Setting("GapTellAnyHour") != "1" && (h < 10 || h >= 21)) return;   // the setting: tests only
            var due = new List<Tuple<int, int, int>>();   // store, questions waiting, the newest one's id
            using (var cmd = Db.Cmd(c, @"SELECT TOP (@n) g.StoreId, COUNT(*), MAX(g.Id) FROM dbo.KbGaps g JOIN dbo.Stores s ON s.Id=g.StoreId
                LEFT JOIN dbo.KbGapTells t ON t.StoreId=g.StoreId
                WHERE g.Status='open' AND s.Status='active' AND s.IsAdmin=0 AND (t.StoreId IS NULL OR t.At < DATEADD(DAY, -@d, SYSUTCDATETIME()))
                GROUP BY g.StoreId, t.MaxId HAVING COUNT(*) >= @min AND MAX(g.Id) > ISNULL(t.MaxId, 0)
                ORDER BY COUNT(*) DESC", "@n", TellPerRun, "@d", TellDays, "@min", TellMin))
            using (var r = cmd.ExecuteReader()) while (r.Read()) due.Add(Tuple.Create((int)r[0], (int)r[1], (int)r[2]));
            foreach (var x in due)
            {
                if (ct.IsCancellationRequested) return;
                try { await TellOne(c, x.Item1, x.Item2, x.Item3); }
                catch (Exception ex) { Log.Error(ex); }
            }
        }

        static async Task TellOne(SqlConnection c, int storeId, int open, int newest)
        {
            if (!ClaimTell(c, storeId, newest, open)) return;   // the claim first: never twice, and a store that can't be told waits for a new question
            var s = Db.StoreById(c, storeId);
            string why = s == null || s.IsAdmin || s.Slug == SiteBot.Slug ? "متجر الإدارة" : Billing.Locked(c, s) ? "الحساب مقفول" : null;   // locked: he can't answer them
            if (why == null)
            {
                var top = new List<Tuple<string, int>>();
                using (var cmd = Db.Cmd(c, "SELECT TOP (@n) Question, Asks FROM dbo.KbGaps WHERE StoreId=@s AND Status='open' ORDER BY Asks DESC, LastAt DESC", "@n", TellShow, "@s", storeId))
                using (var r = cmd.ExecuteReader()) while (r.Read()) top.Add(Tuple.Create((string)r[0], (int)r[1]));
                int learnt; using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.KbGaps WHERE StoreId=@s AND Status='open' AND Suggest IS NOT NULL", "@s", storeId)) learnt = (int)cmd.ExecuteScalar();
                string key = "sb-gaps-" + storeId + "-" + newest, text = TellText(s.Name, open, top, learnt);
                StoreEvents.Fire(c, storeId, "store", "❓ " + Many(open) + " المساعد ماعرفش يرد عليها",
                    "زباينك سألوها ومالقوش إجابة. اكتب إجابة كل سؤال مرة واحدة، والمساعد هيرد بيها بعد كده.", "/m/data?tab=ask", key);
                why = await MerchantReach.ToMerchant(c, s, text, key);
                // Sellybot's number couldn't: the store's own, but never after «وقف» to Sellybot (that's his no to these messages)
                var site = Db.StoreBySlug(c, SiteBot.Slug); var phone = Offers.Norm(s.OwnerPhone);
                if (why != null && !(site != null && phone != null && WaOptOut.Has(c, site.Id, phone))) { var own = await WaNotify.ToOwner(c, s, text, key); why = own == null ? null : why + " · " + own; }
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.KbGapTells SET Note=@w WHERE StoreId=@s", "@w", (object)MetaApp.Cut(why, 300) ?? DBNull.Value, "@s", storeId)) cmd.ExecuteNonQuery();
        }

        static bool ClaimTell(SqlConnection c, int storeId, int newest, int open)
        {
            try
            {
                using (var cmd = Db.Cmd(c, @"DECLARE @k INT;
                    UPDATE dbo.KbGapTells SET At=SYSUTCDATETIME(), MaxId=@m, N=@n, Note=NULL WHERE StoreId=@s AND MaxId < @m AND At < DATEADD(DAY, -@d, SYSUTCDATETIME());
                    SET @k = @@ROWCOUNT;
                    IF @k = 0 AND NOT EXISTS (SELECT 1 FROM dbo.KbGapTells WHERE StoreId=@s) BEGIN INSERT INTO dbo.KbGapTells(StoreId, MaxId, N) VALUES (@s, @m, @n); SET @k = 1; END
                    SELECT @k;", "@s", storeId, "@m", newest, "@n", open, "@d", TellDays)) return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return false; }   // the same store at the same moment
        }

        // the message: how many, the ones asked most (and how often), what to do, the link
        internal static string TellText(string store, int open, List<Tuple<string, int>> top, int learnt = 0)
        {
            var sb = new StringBuilder("❓ *زباينك سألوا " + Many(open) + " والمساعد (البوت) ماعرفش يرد عليها*");
            store = (store ?? "").Trim();
            if (store.Length > 0) sb.Append(" يا ").Append(store);
            sb.Append('\n');
            foreach (var q in top) sb.Append("\n• ").Append(q.Item1).Append(q.Item2 == 2 ? " (اتسأل مرتين)" : q.Item2 >= 3 && q.Item2 <= 10 ? " (اتسأل " + q.Item2 + " مرات)" : q.Item2 > 10 ? " (اتسأل " + q.Item2 + " مرة)" : "");
            int more = open - top.Count;
            if (more > 0) sb.Append("\nو").Append(more == 1 ? "سؤال تاني" : Many(more) + " كمان").Append(" في لوحتك.");
            if (learnt > 0) sb.Append("\n\n🧠 ").Append(learnt == 1 ? "سؤال منهم إنت رديت عليه" : learnt == 2 ? "سؤالين منهم إنت رديت عليهم" : learnt + " منهم إنت رديت عليهم").Append(" بنفسك أو صحّحت فيه المساعد، وإجابتك مكتوبة جاهزة. دوس «احفظها للمساعد» بس.");
            sb.Append("\n\nاكتب إجابة كل سؤال مرة واحدة، والمساعد هيرد بيها على أي زبون يسأله بعد كده.\n\n• جاوب عليها من «🎓 علّم مساعدك» ← «أسئلة مستنية ردّك»:\n").Append(TellLink);
            return sb.ToString();
        }
        static string Many(int n) { return n == 1 ? "سؤال" : n == 2 ? "سؤالين" : n <= 10 ? n + " أسئلة" : n + " سؤال"; }

        // ---------- the owner ----------
        public static Dictionary<string, object> Json(SqlConnection c, int storeId)
        {
            var list = new List<Dictionary<string, object>>();
            // the ones with his answer ready first: one «✓» each (src hand / fix, suggest = the answer, wrong = what the assistant had said)
            using (var cmd = Db.Cmd(c, "SELECT TOP 60 Id, Question, Asks, Chan, FirstAt, LastAt, Src, Suggest, Wrong FROM dbo.KbGaps WHERE StoreId=@s AND Status='open' ORDER BY CASE WHEN Suggest IS NULL THEN 1 ELSE 0 END, Asks DESC, LastAt DESC", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    list.Add(new Dictionary<string, object> { { "id", r["Id"] }, { "q", r["Question"] }, { "asks", r["Asks"] }, { "chan", r["Chan"] as string ?? "" },
                        { "first", Billing.Iso(r["FirstAt"]) }, { "last", Billing.Iso(r["LastAt"]) },
                        { "src", r["Src"] as string ?? "" }, { "suggest", r["Suggest"] as string ?? "" }, { "wrong", r["Wrong"] as string ?? "" } });
            // who asked (the latest first): their name in «محادثاتي», else what their WhatsApp shows, else the number / «زبون على المسنجر»
            var who = new Dictionary<int, List<Dictionary<string, object>>>();
            using (var cmd = Db.Cmd(c, @"SELECT a.GapId, a.Chan, a.ChatId, i.Name, i.ProfileName FROM dbo.KbGapAsks a JOIN dbo.KbGaps g ON g.Id=a.GapId
                LEFT JOIN dbo.InboxChats i ON i.StoreId=g.StoreId AND i.Chan=a.Chan AND i.ChatId=a.ChatId
                WHERE g.StoreId=@s AND g.Status='open' ORDER BY a.At DESC", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    int id = (int)r["GapId"]; string ch = (string)r["Chan"], chat = (string)r["ChatId"];
                    List<Dictionary<string, object>> l; if (!who.TryGetValue(id, out l)) who[id] = l = new List<Dictionary<string, object>>();
                    l.Add(new Dictionary<string, object> { { "name", Inbox.Label(ch, chat, r["Name"] as string, r["ProfileName"] as string) }, { "kind", Kind(ch) }, { "chan", ch }, { "chat", chat } });
                }
            foreach (var g in list)
            {
                List<Dictionary<string, object>> l; who.TryGetValue(Convert.ToInt32(g["id"]), out l);
                g["who"] = l == null ? new List<Dictionary<string, object>>() : l.Take(ShowAskers).ToList();
                g["whoN"] = l == null ? 0 : l.Count;
            }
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
            string q = null, src = null;
            using (var cmd = Db.Cmd(c, "SELECT Question, Src FROM dbo.KbGaps WHERE Id=@id AND StoreId=@s AND Status='open'", "@id", id, "@s", s.Id))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { q = (string)r[0]; src = r[1] as string; }
            if (q == null) return "السؤال ده مش موجود، أو اتجاوب قبل كده.";
            // the assistant had said it wrong: into «✅ تصحيحات صاحب المتجر», which it takes over anything else written
            if (src == "fix")
            {
                var bad = Conflicts.AddLine(c, s, "• " + q + " ← " + answer);
                if (bad != null) return bad;
                using (var cmd = Db.Cmd(c, "UPDATE dbo.KbGaps SET Status='done', Answer=@a, DoneAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s", "@a", answer, "@id", id, "@s", s.Id)) cmd.ExecuteNonQuery();
                Db.BumpVersion(c, s.Id);
                return null;
            }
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

        // «✗ الرد ده غلط» in «محادثاتي» (api/inbox.ashx?action=fix): one of the assistant's replies, and the right answer. The question is
        // what the customer wrote just before it. The owner's goes into «✅ تصحيحات صاحب المتجر» at once (saved = true); a team member's
        // waits on «أسئلة مستنية ردّك» with the answer ready, for the owner's «✓». null = done, else what to tell him.
        public static string Fix(SqlConnection c, StoreInfo s, string chan, string chat, long rowId, string answer, bool owner, out bool saved)
        {
            saved = false;
            answer = (answer ?? "").Trim();
            if (answer.Length < 2) return "اكتب الرد الصح الأول.";
            if (answer.Length > 1500) return "الرد طويل أوي، اختصره في 1500 حرف.";
            if (s.IsAdmin || s.Slug == SiteBot.Slug) return "ده متاح لمتاجر التجار بس.";
            int line; bool wa = Inbox.IsWa(chan, out line);
            string table = wa ? "WaMessages" : "MetaMessages", where = "StoreId=@s AND ChatId=@c AND " + (wa ? "Line=@l" : "Channel=@ch");
            string wrong = null, asked = null;
            using (var cmd = Db.Cmd(c, "SELECT Body FROM dbo." + table + " WHERE Id=@id AND " + where + " AND FromCustomer=0 AND (MsgId IS NULL OR MsgId NOT LIKE 'owner:%')",
                "@id", rowId, "@s", s.Id, "@c", chat, "@l", line, "@ch", chan)) wrong = cmd.ExecuteScalar() as string;
            if (wrong == null) return "الرسالة دي مش من ردود المساعد.";
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Body FROM dbo." + table + " WHERE Id<@id AND " + where + " AND FromCustomer=1 ORDER BY Id DESC",
                "@id", rowId, "@s", s.Id, "@c", chat, "@l", line, "@ch", chan)) asked = cmd.ExecuteScalar() as string;
            string q = System.Text.RegularExpressions.Regex.Replace(asked ?? "", @"\s+", " ").Replace("*", "").Trim();
            if (q.Length < 2 || q == WaImages.Placeholder || q == Voice.Placeholder) q = "سؤال الزبون اللي المساعد رد عليه: «" + MetaApp.Cut(System.Text.RegularExpressions.Regex.Replace(wrong, @"\s+", " "), 120) + "»";
            if (q.Length > 200) q = q.Substring(0, 200);
            wrong = MetaApp.Cut(System.Text.RegularExpressions.Regex.Replace(wrong, @"\s+", " ").Trim(), 500);
            int id;
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.KbGaps(StoreId, Question, QKey, Asks, Chan, Src, Suggest, Wrong) OUTPUT INSERTED.Id VALUES (@s, @q, @k, 1, @ch, 'fix', @a, @w)",
                "@s", s.Id, "@q", q, "@k", Key(q), "@ch", Kind(chan), "@a", answer, "@w", wrong)) id = (int)cmd.ExecuteScalar();
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.KbGapAsks(GapId, Chan, ChatId) VALUES (@g, @ch, @c)", "@g", id, "@ch", chan, "@c", MetaApp.Cut(chat, 100))) cmd.ExecuteNonQuery();
            if (!owner) return null;
            var err = Answer(c, s, id, answer);
            if (err != null) { using (var cmd = Db.Cmd(c, "DELETE FROM dbo.KbGaps WHERE Id=@id AND StoreId=@s", "@id", id, "@s", s.Id)) cmd.ExecuteNonQuery(); return err; }
            saved = true;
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
