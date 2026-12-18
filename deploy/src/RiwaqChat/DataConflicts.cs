// «⚠️ داتا متجرك فيها حاجات متناقضة» (the user, 2026-12-12: «عايز طريقه لما البوت يلاقي تناقضات في الداتا يبعتله على الواتس اب التاجر
// الاسئله دي علشان يعدلها ويبعتله روابط علشان تساعده في التعديل او البوت نفسه يسأله السؤال والتاجر يجاوب عليه ويعمل alert في كل صفحاته
// انه لازم يعدل الداتا علشان البوت مايردش غلط على الزباين»). Seen in «لافين فاشون»'s chats: the shipping to Alexandria 70 in one text and
// 75 in another, returns 14 days and 3 days, Kafr El-Sheikh 7 in «متجري» and 70 in a text; the assistant picked one, then «صحّح».
//
// Found in the background (Jobs.cs, lane "due"): a store whose data changed (Stores.DataVersion) is read again, at most every ScanHours
// (RecheckMin while some wait for the owner), and Claude is asked only when what it reads changed (a hash). One short call reads the
// owner's own parts: his texts and files, his instructions, «متجري»'s shipping / payment / returns / contact. Shopify / EasyOrders /
// WooCommerce's synced parts stay out (the owner's word beats them already, Claude.StorePrompt), and so do the customers' chats.
// The owner hears it:
//   - WhatsApp from Sellybot's number (else his store's own, never after «وقف»): the questions, where each side is written with the link
//     that opens it, and «رد عليا هنا»: سيلّي writes his answer (ShopByChat: my_data_conflicts / my_data_fix);
//   - a banner on every page of the dashboard and the phone app (me.conflicts) and a card at the top of «🎓 علّم مساعدك»
//     («✓ دي الصح» with his answer, «صلّحتها بنفسي», «مش متناقضة»); the bell and the phone app (kind "store", /m/data).
// His answer goes into one text part, «✅ تصحيحات صاحب المتجر», which the assistant takes over anything else written. Until then the
// assistant doesn't pick a side: it tells the customer it'll check with the store (PromptNote, in every channel's prompt).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class Conflicts
    {
        public const string ItemTitle = "✅ تصحيحات صاحب المتجر";
        const int ScanHours = 6, RecheckMin = 20, PerRun = 3, MaxChars = 60000, PartChars = 15000, MinChars = 200, MaxOpen = 15, Found = 10;
        const int TellDays = 2, TellShow = 5, TellPerRun = 20, TellLinks = 3;
        const string Dash = "https://sellybot.online/dashboard.html";
        internal const string OwnerTypes = "'text','txt','docx','xlsx','pdf'";   // the owner's own parts (KnowledgeHandler); synced ones are other types

        const string Schema = @"
IF OBJECT_ID('dbo.KbConflicts') IS NULL
BEGIN
  CREATE TABLE dbo.KbConflicts(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Topic NVARCHAR(150) NOT NULL, TKey NVARCHAR(150) NOT NULL, Question NVARCHAR(300) NOT NULL,
    Sides NVARCHAR(MAX) NOT NULL,
    Status NVARCHAR(8) NOT NULL DEFAULT 'open', Answer NVARCHAR(1000) NULL,
    FirstAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), LastAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), DoneAt DATETIME2 NULL);
  CREATE INDEX IX_KbConflicts_Store ON dbo.KbConflicts(StoreId, Status);
END
IF OBJECT_ID('dbo.KbConflictScan') IS NULL
  CREATE TABLE dbo.KbConflictScan(StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    ScannedAt DATETIME2 NOT NULL, Ver INT NOT NULL, Hash NVARCHAR(64) NULL,
    TellAt DATETIME2 NULL, TellMax INT NULL, Note NVARCHAR(300) NULL);";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        // Status: open (waiting) · done (he answered: «✅ تصحيحات صاحب المتجر») · fixed (he says he fixed the texts) · skip («مش متناقضة»)
        // · gone (the next read didn't find it: the texts were fixed). done / skip never come back by the same topic; fixed / gone may.
        public static int OpenCount(SqlConnection c, int storeId)
        {
            try { using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.KbConflicts WHERE StoreId=@s AND Status='open'", "@s", storeId)) return (int)cmd.ExecuteScalar(); }
            catch (SqlException) { return 0; }   // before Ensure ran
        }

        // one place a side is written: the part Claude read, where the owner changes it
        internal class Src { public string Kind, Title, Link; public int Item; }
        internal class Side { public string Said; public Src Src; }
        internal class Row { public int Id; public string Topic, Q, Status, Answer; public List<Side> Sides = new List<Side>(); public DateTime First, Last; }

        // ---------- what the assistant reads ----------
        // the owner's parts, numbered for Claude («--- جزء رقم N: …»); parts[N - 1] = where it is
        internal static string Input(SqlConnection c, StoreInfo s, List<Src> parts)
        {
            var sb = new StringBuilder();
            Action<Src, string> add = (src, body) =>
            {
                body = (body ?? "").Trim();
                if (body.Length == 0 || sb.Length >= MaxChars) return;
                if (body.Length > PartChars) body = body.Substring(0, PartChars) + "…";
                parts.Add(src);
                sb.Append("--- جزء رقم ").Append(parts.Count).Append(": ").Append(src.Title).Append('\n').Append(body).Append("\n\n");
            };
            if (!string.IsNullOrWhiteSpace(s.Instructions))
                add(new Src { Kind = "instr", Title = "تعليمات صاحب المتجر للمساعد", Link = Dash + "#settings" }, s.Instructions);
            try
            {
                var sh = ShopBot.For(c, s); var d = sh == null ? null : ShopCache.Get(c, sh);
                if (d != null)
                {
                    add(new Src { Kind = "shop", Title = "«متجري» ← الشحن", Link = Dash + "#shop/ship" }, ShopBot.Info(c, sh, d, "shipping", null));
                    var ways = ShopPrice.PayWays(sh).Select(w => ShopPay.WayName(ShopJson.Str(ShopJson.At(w, "k")))).ToList(); if (ShopPrice.Cod(sh)) ways.Insert(0, "كاش عند الاستلام");
                    var branches = ShopPrice.Branches(sh);
                    add(new Src { Kind = "shop", Title = "«متجري» ← الدفع والفروع", Link = Dash + "#shop/pay" }, "الدفع: " + string.Join("، ", ways) + "\n" +
                        (branches.Count > 0 ? "الفروع: " + string.Join("، ", branches.Take(8).Select(b => ShopJson.Str(ShopJson.At(b, "n")) + " (" + ShopJson.Str(ShopJson.At(b, "ad")) + ")")) : ""));
                    add(new Src { Kind = "shop", Title = "«متجري» ← بيانات المتجر (التواصل والاسترجاع)", Link = Dash + "#shop/info" },
                        ShopBot.Info(c, sh, d, "contact", null) + "\n" + ShopBot.Info(c, sh, d, "returns", null));
                }
            }
            catch (Exception ex) { Log.Error(ex); }
            using (var cmd = Db.Cmd(c, "SELECT Id, Title, Content, UpdatedAt FROM dbo.KnowledgeItems WHERE StoreId=@s AND SourceType IN (" + OwnerTypes + ") ORDER BY Id DESC", "@s", s.Id))
            using (var r = cmd.ExecuteReader())
                while (r.Read() && sb.Length < MaxChars)
                {
                    string title = (string)r["Title"];
                    add(new Src { Kind = title == ItemTitle ? "fix" : "item", Item = (int)r["Id"], Title = "«" + title + "»", Link = Dash + "#data/item/" + r["Id"] },
                        (string)r["Content"]);
                }
            return sb.ToString();
        }

        static string Hash(string text)
        {
            using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""))).Replace("-", "").ToLowerInvariant();
        }
        static string Key(string topic) { var k = Crm.Fold(topic ?? "").Trim(); return k.Length > 150 ? k.Substring(0, 150) : k; }

        // ---------- the background read ----------
        // due: never read, or changed since, or its last read never finished (Claude failed, or the account was locked then: read once it opens)
        public static async Task Run(SqlConnection c, CancellationToken ct)
        {
            var due = new List<int>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP (@n) s.Id FROM dbo.Stores s LEFT JOIN dbo.KbConflictScan k ON k.StoreId=s.Id
                WHERE s.Status='active' AND s.IsAdmin=0
                  AND (k.StoreId IS NULL OR ((k.Ver <> s.DataVersion OR k.Hash IS NULL) AND k.ScannedAt < DATEADD(MINUTE,
                        -CASE WHEN EXISTS (SELECT 1 FROM dbo.KbConflicts x WHERE x.StoreId=s.Id AND x.Status='open') THEN @r ELSE @h * 60 END, SYSUTCDATETIME())))
                  AND (ISNULL(s.Instructions, '') <> '' OR EXISTS (SELECT 1 FROM dbo.KnowledgeItems i WHERE i.StoreId=s.Id AND i.SourceType IN (" + OwnerTypes + @"))
                    OR EXISTS (SELECT 1 FROM dbo.Shops p WHERE p.StoreId=s.Id))
                ORDER BY k.ScannedAt", "@n", PerRun, "@r", RecheckMin, "@h", ScanHours))
            using (var r = cmd.ExecuteReader()) while (r.Read()) due.Add((int)r[0]);
            foreach (var id in due)
            {
                if (ct.IsCancellationRequested) return;
                try { await Scan(c, id); }
                catch (Exception ex) { Log.Error(ex); }
            }
        }

        internal static async Task Scan(SqlConnection c, int storeId)
        {
            var s = Db.StoreById(c, storeId);
            if (s == null) return;
            // claimed first, at the version read now: a failure below waits for the next change instead of trying every few minutes
            string had = null;
            using (var cmd = Db.Cmd(c, @"MERGE dbo.KbConflictScan AS t USING (SELECT @s AS StoreId) AS v ON t.StoreId=v.StoreId
                WHEN MATCHED THEN UPDATE SET ScannedAt=SYSUTCDATETIME(), Ver=@v WHEN NOT MATCHED THEN INSERT (StoreId, ScannedAt, Ver) VALUES (@s, SYSUTCDATETIME(), @v);
                SELECT Hash FROM dbo.KbConflictScan WHERE StoreId=@s;", "@s", storeId, "@v", s.DataVersion)) had = cmd.ExecuteScalar() as string;
            if (Billing.Locked(c, s)) return;   // the assistant is off: nothing to answer wrong

            var parts = new List<Src>();
            string text = Input(c, s, parts), hash = Hash(text);
            if (hash == had) return;   // the same as last time: nothing new to find
            var open = Rows(c, storeId, "open");
            List<Found1> found;
            if (text.Length < MinChars || parts.Count(p => p.Kind != "fix") == 0) found = new List<Found1>();   // too little to say anything two ways
            else
            {
                found = await Ask(c, s, text, open);
                if (found == null)
                {   // Claude failed or its answer couldn't be read: again after the wait (RecheckMin / ScanHours), not only after his next change
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.KbConflictScan SET Ver=-1 WHERE StoreId=@s", "@s", storeId)) cmd.ExecuteNonQuery();
                    return;
                }
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.KbConflictScan SET Hash=@h WHERE StoreId=@s", "@h", hash, "@s", storeId)) cmd.ExecuteNonQuery();
            if (Save(c, storeId, found, parts, open)) Changed(c, storeId);
        }

        // the result into KbConflicts: true = what's open changed
        static bool Save(SqlConnection c, int storeId, List<Found1> found, List<Src> parts, List<Row> open)
        {
            bool changed = false; var seen = new HashSet<int>();
            foreach (var f in found)
            {
                var sides = f.Sides.Where(x => x.Part >= 1 && x.Part <= parts.Count && x.Said.Length > 0)
                    .Select(x => new Side { Said = x.Said, Src = parts[x.Part - 1] }).ToList();
                if (sides.Count < 2 || sides.All(x => x.Src.Kind == "fix")) continue;   // a conflict has two places, not only his own answers
                string json = SidesJson(sides), key = Key(f.Topic);
                if (key.Length < 3) continue;
                var same = f.Same > 0 ? open.FirstOrDefault(o => o.Id == f.Same) : null;
                if (same != null)
                {
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.KbConflicts SET Question=@q, Sides=@j, LastAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s",
                        "@q", f.Q, "@j", json, "@id", same.Id, "@s", storeId)) cmd.ExecuteNonQuery();
                    seen.Add(same.Id); continue;
                }
                int id = 0; string st = null;
                using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id, Status FROM dbo.KbConflicts WHERE StoreId=@s AND TKey=@k ORDER BY CASE Status WHEN 'open' THEN 0 WHEN 'done' THEN 1 WHEN 'skip' THEN 2 ELSE 3 END, Id DESC", "@s", storeId, "@k", key))
                using (var r = cmd.ExecuteReader()) if (r.Read()) { id = (int)r[0]; st = (string)r[1]; }
                if (st == "done" || st == "skip") continue;   // he answered it, or said it isn't one
                if (st != null)
                {   // open by the same words, or «صلّحتها» / gone and still there: open again
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.KbConflicts SET Status='open', Question=@q, Sides=@j, LastAt=SYSUTCDATETIME(), DoneAt=NULL WHERE Id=@id",
                        "@q", f.Q, "@j", json, "@id", id)) cmd.ExecuteNonQuery();
                    if (st != "open") changed = true;
                    seen.Add(id); continue;
                }
                if (OpenCount(c, storeId) >= MaxOpen) break;
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.KbConflicts(StoreId, Topic, TKey, Question, Sides) OUTPUT INSERTED.Id VALUES (@s, @t, @k, @q, @j)",
                    "@s", storeId, "@t", f.Topic, "@k", key, "@q", f.Q, "@j", json)) seen.Add((int)cmd.ExecuteScalar());
                changed = true;
            }
            // the open ones not found this time: their texts were fixed
            foreach (var o in open.Where(o => !seen.Contains(o.Id)))
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.KbConflicts SET Status='gone', DoneAt=SYSUTCDATETIME() WHERE Id=@id AND Status='open'", "@id", o.Id)) cmd.ExecuteNonQuery();
                changed = true;
            }
            return changed;
        }

        // what's open changed: the assistant's prompt (cached by DataVersion) has to see it, without reading the data again for it
        static void Changed(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET DataVersion = DataVersion + 1 WHERE Id=@s;
                UPDATE dbo.KbConflictScan SET Ver=(SELECT DataVersion FROM dbo.Stores WHERE Id=@s) WHERE StoreId=@s", "@s", storeId)) cmd.ExecuteNonQuery();
        }

        static readonly JsonSerializerOptions Plain = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };   // Arabic as it is, not \u0645…
        static string SidesJson(List<Side> sides)
        {
            return JsonSerializer.Serialize(sides.Select(x => new Dictionary<string, object> {
                { "said", x.Said }, { "kind", x.Src.Kind }, { "title", x.Src.Title }, { "link", x.Src.Link }, { "item", x.Src.Item } }).ToList(), Plain);
        }

        internal static List<Row> Rows(SqlConnection c, int storeId, string status)
        {
            var list = new List<Row>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 40 Id, Topic, Question, Sides, Status, Answer, FirstAt, LastAt FROM dbo.KbConflicts WHERE StoreId=@s AND Status=@st ORDER BY Id", "@s", storeId, "@st", status))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var row = new Row { Id = (int)r["Id"], Topic = (string)r["Topic"], Q = (string)r["Question"], Status = (string)r["Status"], Answer = r["Answer"] as string,
                        First = DateTime.SpecifyKind((DateTime)r["FirstAt"], DateTimeKind.Utc), Last = DateTime.SpecifyKind((DateTime)r["LastAt"], DateTimeKind.Utc) };
                    try
                    {
                        using (var doc = JsonDocument.Parse((string)r["Sides"]))
                            foreach (var e in doc.RootElement.EnumerateArray())
                            {
                                int item = 0; JsonElement v; if (e.TryGetProperty("item", out v) && v.ValueKind == JsonValueKind.Number) v.TryGetInt32(out item);
                                row.Sides.Add(new Side { Said = WaJson.S(e, "said") ?? "", Src = new Src { Kind = WaJson.S(e, "kind") ?? "", Title = WaJson.S(e, "title") ?? "", Link = WaJson.S(e, "link") ?? "", Item = item } });
                            }
                    }
                    catch (Exception ex) { Log.Error(ex); }
                    list.Add(row);
                }
            return list;
        }

        internal class Found1 { public string Topic, Q; public int Same; public List<FoundSide> Sides = new List<FoundSide>(); }
        internal class FoundSide { public string Said; public int Part; }

        static async Task<List<Found1>> Ask(SqlConnection c, StoreInfo s, string text, List<Row> open)
        {
            var sys = new StringBuilder()
                .Append("إنت بتراجع داتا متجر مصري قبل ما المساعد الآلي بتاعه يرد منها على الزباين. قدامك أجزاء الداتا، كل جزء بيبدأ بـ«--- جزء رقم».\n")
                .Append("طلّع التناقضات: نفس المعلومة مكتوبة بقيمتين مختلفتين (في جزئين، أو في نفس الجزء)، بحيث المساعد ممكن يقول للزبون حاجة غلط. زي: سعر الشحن لنفس المكان، مدة التوصيل، سعر نفس المنتج، متاح ولا خلصان، المقاسات أو الألوان المتاحة، المواعيد، العنوان، أرقام التواصل، مدة الاستبدال والاسترجاع وشروطه، طرق الدفع، العروض.\n")
                .Append("ماتطلّعش: قيم مختلفة لحاجات مختلفة (سعر لمحافظة وسعر لمحافظة تانية، أو لمنتجين)، معلومة عامة ومعلومة أدق منها، فرق في الصياغة بس، أو مكان فاضي «___».\n")
                .Append("جزء «").Append(ItemTitle).Append("» هو إجابات صاحب المتجر نفسه: لو فيه إجابة بتحسم التناقض ماتطلّعوش.\n")
                .Append("لكل تناقض:\n- topic: اسم المعلومة في كلمات قليلة (مثلًا «سعر الشحن لإسكندرية»).\n")
                .Append("- q: سؤال واحد قصير بالعامية المصرية لصاحب المتجر يختار منه الصح (مثلًا «سعر الشحن لإسكندرية 70 ولا 75؟»).\n")
                .Append("- sides: كل قيمة زي ما هي مكتوبة باختصار (said)، ورقم الجزء اللي هي فيه (part).\n")
                .Append("- same: رقم التناقض من القايمة اللي تحت لو هو نفسه، وإلا 0.\n")
                .Append("رجّع JSON بس من غير أي كلام قبله أو بعده: {\"conflicts\":[{\"topic\":\"...\",\"q\":\"...\",\"same\":0,\"sides\":[{\"said\":\"70 ج\",\"part\":2},{\"said\":\"75 ج\",\"part\":5}]}]}\n")
                .Append("بحد أقصى ").Append(Found).Append("، الأهم للزباين الأول. لو مفيش رجّع {\"conflicts\":[]}.");
            if (open.Count > 0) sys.Append("\n\nتناقضات اتلقت قبل كده (لو لسه موجودة رجّعها برقمها في same، ولو اتصلّحت ماترجّعهاش):\n")
                .Append(string.Concat(open.Select(o => o.Id + ". " + o.Topic + ": " + string.Join(" / ", o.Sides.Select(x => x.Said)) + "\n")));
            try
            {
                var p = new MessageCreateParams
                {
                    Model = Claude.Model, MaxTokens = 4000,
                    System = new List<TextBlockParam> { new TextBlockParam { Text = sys.ToString() } },
                    Messages = new List<MessageParam> { new UserMessageParam { Content = text } },
                };
                Message resp = await Claude.Client().Messages.Create(p);
                Db.AddUsage(c, s.Id, 0, resp.Usage.InputTokens, resp.Usage.CacheReadInputTokens ?? 0, resp.Usage.CacheCreationInputTokens ?? 0, resp.Usage.OutputTokens);
                var sb = new StringBuilder();
                foreach (ContentBlock block in resp.Content) if (block.TryPickText(out TextBlock t)) sb.Append(t.Text);
                var list = Parse(sb.ToString());
                string stop = resp.StopReason == null ? "" : resp.StopReason.Raw();
                if (list == null || stop == "max_tokens")
                    Log.Error(new Exception("Conflicts: store " + s.Id + (list == null ? " unreadable answer" : " answer cut, kept " + list.Count) + " (" + stop + "): " + MetaApp.Cut(sb.ToString(), 300)));
                return list;
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        internal static List<Found1> Parse(string raw)
        {
            int a = (raw ?? "").IndexOf('{'), b = (raw ?? "").LastIndexOf('}');
            if (a < 0 || b <= a) return null;
            string json = raw.Substring(a, b - a + 1);
            try { using (JsonDocument.Parse(json)) { } }
            catch (JsonException)
            {   // cut in the middle (max_tokens): up to the last whole conflict («…]}» closes its sides and itself), then close the list
                int end = raw.LastIndexOf("]}", StringComparison.Ordinal);
                if (end <= a) return null;
                json = raw.Substring(a, end - a + 2) + "]}";
            }
            var list = new List<Found1>();
            try
            {
                using (var doc = JsonDocument.Parse(json))
                {
                    JsonElement arr;
                    if (!doc.RootElement.TryGetProperty("conflicts", out arr) || arr.ValueKind != JsonValueKind.Array) return list;
                    foreach (var g in arr.EnumerateArray().Take(Found))
                    {
                        if (g.ValueKind != JsonValueKind.Object) continue;
                        var f = new Found1 { Topic = Clean(WaJson.S(g, "topic"), 140), Q = Clean(WaJson.S(g, "q"), 280) };
                        if (f.Topic.Length < 3 || f.Q.Length < 4) continue;
                        JsonElement v;
                        if (g.TryGetProperty("same", out v) && v.ValueKind == JsonValueKind.Number) v.TryGetInt32(out f.Same);
                        if (g.TryGetProperty("sides", out v) && v.ValueKind == JsonValueKind.Array)
                            foreach (var e in v.EnumerateArray().Take(4))
                            {
                                if (e.ValueKind != JsonValueKind.Object) continue;
                                int part = 0; JsonElement pv; if (e.TryGetProperty("part", out pv) && pv.ValueKind == JsonValueKind.Number) pv.TryGetInt32(out part);
                                f.Sides.Add(new FoundSide { Said = Clean(WaJson.S(e, "said"), 200), Part = part });
                            }
                        list.Add(f);
                    }
                }
            }
            catch (JsonException) { return null; }
            return list;
        }
        static string Clean(string t, int n) { t = (t ?? "").Replace("*", "").Replace("\n", " ").Trim(); return t.Length > n ? t.Substring(0, n) : t; }

        // ---------- the assistant, until the owner answers ----------
        // every channel's prompt (Claude.StorePrompt, cached by DataVersion: Changed bumps it)
        public static string PromptNote(SqlConnection c, int storeId)
        {
            List<Row> open;
            try { open = Rows(c, storeId, "open"); } catch (SqlException) { return ""; }
            var sb = new StringBuilder();
            if (open.Count > 0)
                sb.Append("\n\nحاجات مكتوبة في بيانات المتجر بطريقتين، وصاحب المتجر لسه ماقالش الصح فيها:\n")
                  .Append(string.Concat(open.Select(o => "- " + o.Topic + " (" + string.Join(" / ", o.Sides.Select(x => x.Said)) + ")\n")))
                  .Append("لو الزبون سأل عن حاجة منهم: ماتختارش قيمة منهم وماتقولش إن فيه تناقض. قوله إنك هتتأكدله من المتجر وهيتردّ عليه في نفس المحادثة، ولو عندك أداة تبلّغ بيها صاحب المتجر استخدمها مرة واحدة.");
            return sb.ToString();
        }

        // ---------- the owner hears of them on WhatsApp ----------
        // a new one (Id > KbConflictScan.TellMax) and TellDays since the last message; 10:00–21:00 Cairo
        public static async Task Tell(SqlConnection c, CancellationToken ct)
        {
            int every; if (!int.TryParse(Web.Setting("ConflictTellEverySec"), out every) || every < 1) every = 600;   // the setting: tests only
            if (!Web.Allow("conflict-tell", 1, TimeSpan.FromSeconds(every))) return;
            int h = Carriers.Cairo(DateTime.UtcNow).Hour;
            if (Web.Setting("ConflictTellAnyHour") != "1" && (h < 10 || h >= 21)) return;   // the setting: tests only
            var due = new List<Tuple<int, int>>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP (@n) x.StoreId, MAX(x.Id) FROM dbo.KbConflicts x JOIN dbo.Stores s ON s.Id=x.StoreId JOIN dbo.KbConflictScan k ON k.StoreId=x.StoreId
                WHERE x.Status='open' AND s.Status='active' AND s.IsAdmin=0 AND (k.TellAt IS NULL OR k.TellAt < DATEADD(DAY, -@d, SYSUTCDATETIME()))
                GROUP BY x.StoreId, k.TellMax HAVING MAX(x.Id) > ISNULL(k.TellMax, 0)", "@n", TellPerRun, "@d", TellDays))
            using (var r = cmd.ExecuteReader()) while (r.Read()) due.Add(Tuple.Create((int)r[0], (int)r[1]));
            foreach (var x in due)
            {
                if (ct.IsCancellationRequested) return;
                try { await TellOne(c, x.Item1, x.Item2); }
                catch (Exception ex) { Log.Error(ex); }
            }
        }

        static async Task TellOne(SqlConnection c, int storeId, int newest)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.KbConflictScan SET TellAt=SYSUTCDATETIME(), TellMax=@m, Note=NULL WHERE StoreId=@s AND ISNULL(TellMax, 0) < @m", "@m", newest, "@s", storeId))
                if (cmd.ExecuteNonQuery() == 0) return;   // the claim: never twice
            var s = Db.StoreById(c, storeId);
            string why = s == null || s.IsAdmin || s.Slug == SiteBot.Slug ? "متجر الإدارة" : Billing.Locked(c, s) ? "الحساب مقفول" : null;
            if (why == null)
            {
                var open = Rows(c, storeId, "open");
                string key = "sb-conflicts-" + storeId + "-" + newest;
                StoreEvents.Fire(c, storeId, "store", "⚠️ داتا متجرك فيها " + Many(open.Count),
                    "المساعد ممكن يقول للزبون حاجة غلط فيها. قول الصح مرة واحدة من «علّم مساعدك».", "/m/data?tab=ask", key);
                why = await MerchantReach.ToMerchant(c, s, TellText(s.Name, open, true), key);
                // Sellybot's number couldn't: the store's own (no «رد عليا هنا»: his own assistant would get the answer), never after «وقف»
                var site = Db.StoreBySlug(c, SiteBot.Slug); var phone = Offers.Norm(s.OwnerPhone);
                if (why != null && !(site != null && phone != null && WaOptOut.Has(c, site.Id, phone)))
                {
                    var own = await WaNotify.ToOwner(c, s, TellText(s.Name, open, false), key);
                    why = own == null ? null : why + " · " + own;
                }
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.KbConflictScan SET Note=@w WHERE StoreId=@s", "@w", (object)MetaApp.Cut(why, 300) ?? DBNull.Value, "@s", storeId)) cmd.ExecuteNonQuery();
        }

        // the message: what it means, the questions (where each side is written), «رد عليا هنا» from Sellybot's number, the links
        internal static string TellText(string store, List<Row> open, bool reply)
        {
            var sb = new StringBuilder("⚠️ *داتا متجرك فيها " + Many(open.Count) + "*");
            store = (store ?? "").Trim();
            if (store.Length > 0) sb.Append(" يا ").Append(store);
            sb.Append("\nيعني نفس المعلومة مكتوبة بطريقتين، فالمساعد (البوت) ممكن يقول للزبون حاجة غلط. ولحد ما تقول الصح، بيقول للزبون إنه هيتأكدله منك.\n");
            int n = 0;
            foreach (var o in open.Take(TellShow))
            {
                sb.Append("\n*").Append(++n).Append(". ").Append(o.Q).Append("*");
                foreach (var x in o.Sides) sb.Append("\n   • «").Append(x.Said).Append("» في ").Append(x.Src.Title);
                sb.Append('\n');
            }
            if (open.Count > TellShow) sb.Append("\nو").Append(open.Count - TellShow == 1 ? "حاجة تانية" : (open.Count - TellShow) + " كمان").Append(" في لوحتك.\n");
            if (reply) sb.Append("\n✍️ *رد عليا هنا* برقم السؤال والإجابة الصح (مثلًا: «1 الشحن 75»)، وأنا أسجّلها لمساعدك على طول.\n\nأو صلّحها بنفسك:");
            else sb.Append("\nصلّحها من هنا:");
            sb.Append("\n• «⚠️ حاجات مكتوبة بطريقتين» في «🎓 علّم مساعدك» ← «أسئلة مستنية ردّك»:\n").Append(Dash).Append("#data/ask");
            foreach (var src in open.Take(TellShow).SelectMany(o => o.Sides.Select(x => x.Src)).Where(x => x.Kind != "fix" && x.Link.Length > 0).GroupBy(x => x.Link).Select(g => g.First()).Take(TellLinks))
                sb.Append("\n• ").Append(src.Title).Append(":\n").Append(src.Link);
            return sb.ToString();
        }
        public static string Many(int n) { return n == 1 ? "حاجة متناقضة" : n == 2 ? "حاجتين متناقضين" : n <= 10 ? n + " حاجات متناقضة" : n + " حاجة متناقضة"; }

        // ---------- the owner answers ----------
        public static Dictionary<string, object> Json(SqlConnection c, int storeId)
        {
            var list = Rows(c, storeId, "open").Select(o => (object)Dict(o)).ToList();
            int done;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.KbConflicts WHERE StoreId=@s AND Status IN ('done','fixed','gone')", "@s", storeId)) done = (int)cmd.ExecuteScalar();
            return new Dictionary<string, object> { { "open", list }, { "done", done }, { "item", ItemTitle } };
        }
        internal static Dictionary<string, object> Dict(Row o)
        {
            return new Dictionary<string, object> { { "id", o.Id }, { "topic", o.Topic }, { "q", o.Q }, { "first", Billing.Iso(o.First) }, { "last", Billing.Iso(o.Last) },
                { "sides", o.Sides.Select(x => new Dictionary<string, object> { { "said", x.Said }, { "kind", x.Src.Kind }, { "title", x.Src.Title }, { "link", x.Src.Link }, { "item", x.Src.Item } }).ToList() } };
        }

        // «✓ دي الصح»: his answer joins «✅ تصحيحات صاحب المتجر» (one text part), which the assistant takes over the rest. null = done.
        public static string Answer(SqlConnection c, StoreInfo s, int id, string answer)
        {
            answer = (answer ?? "").Trim();
            if (answer.Length < 1) return "اكتب الصح الأول.";
            if (answer.Length > 600) return "الإجابة طويلة أوي، اختصرها في 600 حرف.";
            string topic;
            using (var cmd = Db.Cmd(c, "SELECT Topic FROM dbo.KbConflicts WHERE Id=@id AND StoreId=@s AND Status='open'", "@id", id, "@s", s.Id)) topic = cmd.ExecuteScalar() as string;
            if (topic == null) return "الحاجة دي مش موجودة، أو اتقال الصح فيها قبل كده.";
            var err = AddLine(c, s, "• " + topic + ": " + answer);
            if (err != null) return err;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.KbConflicts SET Status='done', Answer=@a, DoneAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s", "@a", answer, "@id", id, "@s", s.Id)) cmd.ExecuteNonQuery();
            Db.BumpVersion(c, s.Id);
            return null;
        }

        // one line into «✅ تصحيحات صاحب المتجر» (here, and Gaps' «الرد ده غلط»); null = done. The caller bumps the store's version.
        public static string AddLine(SqlConnection c, StoreInfo s, string line)
        {
            int itemId = 0; string content = null;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id, Content FROM dbo.KnowledgeItems WHERE StoreId=@s AND Title=@t AND SourceType='text' ORDER BY Id", "@s", s.Id, "@t", ItemTitle))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { itemId = (int)r[0]; content = (string)r[1]; }
            string full = content == null
                ? "صاحب المتجر قال الصح في حاجات كانت مكتوبة بطريقتين في البيانات. الكلام ده هو الصح، حتى لو مكتوب غيره في أي جزء تاني:\n\n" + line
                : content.TrimEnd() + "\n" + line;
            var err = KnowledgeHandler.CheckSize(c, s.Id, itemId, full) ?? Storage.CheckRoom(c, line.Length);
            if (err != null) return err;
            if (itemId == 0) KnowledgeHandler.Insert(c, s.Id, ItemTitle, "text", null, full);
            else using (var cmd = Db.Cmd(c, "UPDATE dbo.KnowledgeItems SET Content=@c, UpdatedAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s", "@c", full, "@id", itemId, "@s", s.Id)) cmd.ExecuteNonQuery();
            return null;
        }

        // «صلّحتها بنفسي» (fixed) / «مش متناقضة» (skip): false = not open
        public static bool Close(SqlConnection c, int storeId, int id, bool skip)
        {
            int n;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.KbConflicts SET Status=@st, DoneAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s AND Status='open'", "@st", skip ? "skip" : "fixed", "@id", id, "@s", storeId)) n = cmd.ExecuteNonQuery();
            if (n > 0) Db.BumpVersion(c, storeId);
            return n > 0;
        }

        // a side in «متجري»: the answer alone doesn't change what an order is charged, so he's told where to change it too
        public static string ShopNote(SqlConnection c, int storeId, int id)
        {
            using (var cmd = Db.Cmd(c, "SELECT Sides FROM dbo.KbConflicts WHERE Id=@id AND StoreId=@s", "@id", id, "@s", storeId))
            {
                var j = cmd.ExecuteScalar() as string;
                return j != null && j.Contains("\"kind\":\"shop\"") ? "ده كمان مكتوب في إعدادات «متجري»، فعدّله هناك عشان الطلب يتحسب صح." : null;
            }
        }
    }

    // api/conflicts.ashx: GET the open ones · POST ?action=answer {id, answer} · ?action=fixed {id} · ?action=skip {id}
    public class ConflictsHandler : IHttpHandler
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
                    if (req.HttpMethod == "GET") { Web.Json(res, 200, Conflicts.Json(c, s.Id)); return; }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    if (!Web.Allow("conflicts:" + s.Id, 120, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "تعديلات كتير، استنى شوية."); return; }
                    var b = Web.Body(req, 4000);
                    var id = Web.Int(b, "id");
                    if (id == null) { Web.Error(res, 400, "bad_request"); return; }
                    string action = (req.QueryString["action"] ?? "").ToLowerInvariant(), note = Conflicts.ShopNote(c, s.Id, id.Value);
                    if (action == "answer")
                    {
                        var err = Conflicts.Answer(c, s, id.Value, Web.Str(b, "answer", 700));
                        if (err != null) { Web.Error(res, 400, "cant", err); return; }
                    }
                    else if (action == "fixed" || action == "skip") { if (!Conflicts.Close(c, s.Id, id.Value, action == "skip")) { Web.Error(res, 404, "not_found", "الحاجة دي مش موجودة."); return; } }
                    else { Web.Error(res, 404, "unknown_action"); return; }
                    var json = Conflicts.Json(c, s.Id);
                    if (action == "answer" && note != null) json["shopNote"] = note;
                    Web.Json(res, 200, json);
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) when (Storage.IsFull(ex)) { Log.Error(ex); Web.Error(res, 507, "storage_full", Storage.FullMessage); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }
    }
}
