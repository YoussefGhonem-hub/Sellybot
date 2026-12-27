// «🎧 تذكرة دعم» from Sellybot's own WhatsApp (the user, 2026-12-05: «عايز ... البوت يعمل تيكيت للادمن ويبعت المشكله برقم الواتس بتاع
// التاجر»). A merchant who couldn't sign in and wanted the account deleted was given the support link twice, and it was this very
// chat (wa.me/201041775955 is Sellybot's own number).
//
// Now سيلّي opens a support ticket (tool support_ticket): the problem in his words, the WhatsApp number he wrote from, the account(s)
// on that number (none = said so, the team checks first), and what he wrote here lately. It is a ticket like the dashboard's
// (dbo.Tickets, Via 'wa'), so the admin sees it on admin.html «🎧 الدعم الفني» and in the admin app (badge + «🎧 تذكرة جديدة من …»).
//   - no account on the number: StoreId NULL (the ticket shows the number instead of a store).
//   - another message about it while it is open: added to the same ticket (one conversation per chat), and it is open again.
//   - the admin's reply goes to him here, from Sellybot's number (TellReply), as well as to his account's bell when there is one.
//   - the store deleted on his request: the ticket stays (StoreWipe puts StoreId NULL), so the admin can still tell him it's done.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class WaTicket
    {
        public const string ToolName = "support_ticket";
        public const string Via = "wa";
        static readonly string[] Cats = { "technical", "billing", "data", "suggestion", "other" };
        const int OpenDays = 14;   // a later message is added to the ticket opened here in the last two weeks, unless it was closed

        // each step its own batch: the new columns can't be named in the batch that adds them
        public static void Ensure(SqlConnection c)
        {
            foreach (var sql in new[] {
                @"IF COL_LENGTH('dbo.Tickets', 'Via') IS NULL
  ALTER TABLE dbo.Tickets ADD Via NVARCHAR(10) NULL, Phone NVARCHAR(20) NULL, WaChat NVARCHAR(100) NULL, WaTo NVARCHAR(120) NULL, WaLine INT NULL;",
                // a merchant with no account on his number still gets a ticket (the foreign key stays)
                @"IF COLUMNPROPERTY(OBJECT_ID('dbo.Tickets'), 'StoreId', 'AllowsNull') = 0
BEGIN
  DROP INDEX IX_Tickets_Store ON dbo.Tickets;
  ALTER TABLE dbo.Tickets ALTER COLUMN StoreId INT NULL;
  CREATE INDEX IX_Tickets_Store ON dbo.Tickets(StoreId);
END",
                @"IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Tickets_WaChat')
  CREATE INDEX IX_Tickets_WaChat ON dbo.Tickets(WaChat);" })
                using (var cmd = new SqlCommand(sql, c)) cmd.ExecuteNonQuery();
        }

        public static ChatHandler.ExtraTool Tool(StoreInfo s, string chatKey, string chat, int line)
        {
            var props = new Dictionary<string, JsonElement>
            {
                ["subject"] = JsonSerializer.SerializeToElement(new { type = "string", description = "عنوان قصير للمشكلة (لحد 100 حرف)، مثلًا «عايز يمسح حساب Luna store» أو «حوّل الفلوس والباقة ماتفعّلتش»." }),
                ["problem"] = JsonSerializer.SerializeToElement(new { type = "string", description = "المشكلة بالتفصيل زي ما التاجر قالها: هو عايز إيه، وحصل إيه، وأي اسم متجر أو إيميل أو لينك أو رقم تحويل أو تاريخ قاله. من غير ما تضيف حاجة ماقالهاش." }),
                ["category"] = JsonSerializer.SerializeToElement(new { type = "string", @enum = Cats, description = "technical = مشكلة تقنية أو في الحساب والدخول، billing = اشتراك ودفع وفلوس، data = «علّم مساعدك» وداتا المتجر، suggestion = اقتراح، other = حاجة تانية (زي مسح الحساب)." }),
            };
            return new ChatHandler.ExtraTool
            {
                Def = new Tool
                {
                    Name = ToolName,
                    Description = "يفتح تذكرة دعم لفريق Sellybot فيها مشكلة التاجر ورقم الواتساب اللي بيكلّمنا منه (وحسابه لو فيه حساب على الرقم ده)، وردّ الفريق بيوصله هنا على نفس الواتساب. لو عنده تذكرة مفتوحة، الكلام الجديد بيتضاف لها.",
                    InputSchema = new InputSchema { Properties = props, Required = new List<string> { "subject", "problem" } },
                },
                Run = tu => Open(s.Id, chatKey, chat, line, ChatHandler.Arg(tu, "subject"), ChatHandler.Arg(tu, "problem"), ChatHandler.Arg(tu, "category")),
                Prompt = "\n- لو التاجر عنده مشكلة أو طلب محتاج حد من فريق Sellybot (يمسح حسابه، نسي الإيميل أو مش عارف يدخل، حوّل فلوس والباقة ماتفعّلتش، استرجاع فلوس، عرض خاص، " +
                         "مشكلة تقنية فضلت بعد ما شرحتله الحل، أو طلب يكلّم حد من الفريق): افتحله تذكرة دعم بأداة " + ToolName + " على طول، فيها المشكلة بكلامه وأي اسم متجر أو إيميل أو لينك قاله. " +
                         // 2026-12-13, the user: «محتاج اكلم أيوسف» got «أيوسف مش موجود عندنا» and this very number; يوسف is Sellybot's owner and reads this chat
                         "لو طلب يكلّم يوسف («أيوسف» أو «ا يوسف» أو «أستاذ يوسف» أو «مستر يوسف»): ده صاحب Sellybot وبيتابع الرقم ده بنفسه، فافتح التذكرة على طول (subject «عايز يكلّم يوسف»، والموضوع لو قاله) وقوله إنك بلّغته وهيرد عليه هنا. ماتقولش أبدًا إن يوسف مش موجود. " +
                         "لو المشكلة مش مفهومة اسأله سؤال واحد الأول. السؤال اللي انت تعرف إجابته جاوبه انت من غير تذكرة. " +
                         // 2026-12-27, store 273: «لو ما اتحلّش أفتحلك تذكرة» in four replies in a row, then «كل شويه تذكرة تذكرة» opened ticket #42
                         "ماتعرضش التذكرة في كل رد («ولو ما اتحلّش قولي وأفتحلك تذكرة»): قولها مرة واحدة بالكتير في المحادثة. " +
                         "لو اشتكى من التذاكر أو من إنك بتكرر نفس الكلام، أو قال «متعملش تذكرة» أو «لا خلاص»: ماتفتحش تذكرة. اعتذر في جملة وجاوبه على مشكلته نفسها باللي تعرفه عن حسابه. " +
                         "ماتبعتلوش لينك واتساب الدعم ولا رقمه ولا تقوله «كلّم الدعم»: هو بيكلّمنا عليه دلوقتي، والتذكرة بتوصل للفريق برقمه، وردهم بيوصله هنا. وماتقولش إن التذكرة اتفتحت قبل ما الأداة تقول.",
            };
        }

        // the merchant's number: the chat's, or the one WhatsApp hides behind an @lid (null when it can't be known)
        internal static async Task<string> PhoneOf(int siteId, string chatKey, int line)
        {
            string phone = WaChat.Digits(chatKey);
            if (phone != null || !chatKey.EndsWith("@lid", StringComparison.OrdinalIgnoreCase)) return phone;
            string token, from;
            using (var c = Db.Open()) { var site = Db.StoreById(c, siteId); token = site == null ? null : WaAccount.Token(c, site); from = site == null ? null : WaLines.InstanceOf(c, site, line); }
            if (token == null || string.IsNullOrEmpty(from)) return null;
            try { return await Wapilot.LidPhone(token, from, chatKey.Substring(0, chatKey.Length - 4)); } catch (Exception) { return null; }
        }

        static string Cut(string s, int n) { s = (s ?? "").Trim(); return s.Length > n ? s.Substring(0, n).TrimEnd() + "…" : s; }
        // a number / an English name inside Arabic text keeps its own direction («+2010…», not «2010…+»)
        public static string Ltr(string s) { return "⁦" + s + "⁩"; }
        static string Iso(string s) { return "⁨" + s + "⁩"; }

        static async Task<string> Open(int siteId, string chatKey, string chat, int line, string subject, string problem, string category)
        {
            subject = Cut((subject ?? "").Replace("\n", " "), 100); problem = Cut(problem, 2500);
            if (problem.Length < 3) return "اكتب المشكلة بكلام التاجر في problem (هو عايز إيه وحصل إيه). لو مش واضحة اسأله سؤال واحد الأول.";
            if (subject.Length < 3) subject = Cut(problem.Replace("\n", " "), 100);
            category = (category ?? "").Trim().ToLowerInvariant();
            if (!Cats.Contains(category)) category = "other";
            try
            {
                string phone = await PhoneOf(siteId, chatKey, line);
                using (var c = Db.Open())
                {
                    // already one open from this chat: what he added goes there, and it needs an answer again
                    int open = 0;
                    using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.Tickets WHERE WaChat=@c AND Via=@v AND Status<>'closed' AND UpdatedAt > DATEADD(DAY,-@d,SYSUTCDATETIME()) ORDER BY Id DESC",
                        "@c", chatKey, "@v", Via, "@d", OpenDays))
                    { var o = cmd.ExecuteScalar(); if (o != null) open = (int)o; }
                    if (open > 0)
                    {
                        if (!Web.Allow("wa-tk-add:" + siteId + ":" + chatKey, 10, TimeSpan.FromHours(1)))
                            return "ضاف على تذكرته رقم #" + open + " كتير الساعة دي. قوله إن كلامه وصل الفريق ومستني ردهم هنا.";
                        using (var cmd = Db.Cmd(c, "INSERT INTO dbo.TicketMessages(TicketId, FromAdmin, Body) VALUES (@t, 0, @b); UPDATE dbo.Tickets SET Status='open', UpdatedAt=SYSUTCDATETIME() WHERE Id=@t",
                            "@t", open, "@b", Cut(problem, 3900))) cmd.ExecuteNonQuery();
                        WaTrace.Add(c, siteId, line, chatKey, null, null, "sb_ticket", "سيلّي ضاف كلام التاجر لتذكرة الدعم #" + open);
                        return "تمام: كلامه اتضاف لتذكرته المفتوحة رقم #" + open + " عند فريق Sellybot. ردك دلوقتي قصير: قوله إنه وصل الفريق على نفس التذكرة (#" + open + ")، " +
                               "وإن ردهم هيوصله هنا على الواتساب. ماتوعدش بميعاد، وماتبعتلوش لينك ولا رقم دعم.";
                    }
                    if (!Web.Allow("wa-tk:" + siteId + ":" + chatKey, 3, TimeSpan.FromDays(1)))
                        return "فتح 3 تذاكر النهارده من الرقم ده. قوله إن طلباته وصلت الفريق وهيردوا عليه هنا، ومش محتاج يفتح تذكرة تانية.";

                    var stores = phone == null ? new List<StoreInfo>() : OwnerFiles.StoresOf(c, siteId, phone);
                    var store = stores.FirstOrDefault();
                    var body = new StringBuilder(problem).Append("\n\n—\n");
                    body.Append(phone != null ? "📱 واتساب التاجر: " + Ltr("+" + phone) + "\n" : "📱 واتساب التاجر: رقمه مخفي (واتساب بيخفيه)، والرد من هنا بيوصله على نفس المحادثة.\n");
                    if (store != null)
                        body.Append("🏪 الحساب على الرقم ده: ").Append(string.Join(" و", stores.Take(4).Select(x => "«" + Iso(x.Name) + "» " + Ltr("(" + x.Slug + ")")))).Append(stores.Count > 4 ? " وغيرهم" : "").Append('\n');
                    else
                        body.Append("⚠️ مفيش حساب على Sellybot برقم الواتساب ده، فاتأكد إن الحساب اللي بيتكلم عنه بتاعه قبل أي تغيير فيه.\n");
                    var said = Said(c, siteId, chatKey);
                    if (said.Count > 0) body.Append("💬 آخر كلامه هنا:\n").Append(string.Join("\n", said.Select(x => "• " + x)));

                    int id;
                    using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Tickets(StoreId, Subject, Category, Via, Phone, WaChat, WaTo, WaLine) OUTPUT INSERTED.Id VALUES (@s, @sub, @cat, @v, @p, @c, @to, @l)",
                        "@s", store == null ? (object)DBNull.Value : store.Id, "@sub", subject, "@cat", category, "@v", Via, "@p", (object)phone ?? DBNull.Value,
                        "@c", chatKey, "@to", chat ?? chatKey, "@l", line)) id = (int)cmd.ExecuteScalar();
                    using (var cmd = Db.Cmd(c, "INSERT INTO dbo.TicketMessages(TicketId, FromAdmin, Body) VALUES (@t, 0, @b)", "@t", id, "@b", Cut(body.ToString(), 3990))) cmd.ExecuteNonQuery();
                    WaTrace.Add(c, siteId, line, chatKey, null, null, "sb_ticket", "سيلّي فتح تذكرة دعم #" + id + ": " + subject);

                    return "تمام: اتفتحت تذكرة دعم رقم #" + id + " عند فريق Sellybot، فيها مشكلته ورقم الواتساب اللي بيكلّمنا منه" + (store != null ? " وحسابه «" + store.Name + "»" : "") + ". " +
                           "ردك دلوقتي قصير: قوله إن طلبه وصل فريق Sellybot برقم #" + id + "، وإنهم هيردوا عليه هنا على نفس الواتساب. ماتوعدش بميعاد ولا بإن طلبه هيتعمل، وماتبعتلوش لينك ولا رقم دعم." +
                           (store == null ? " (معلومة ليك: مفيش حساب على Sellybot بالرقم ده، فالفريق هيتأكد الأول إن الحساب بتاعه. لو ماقالش اسم متجره أو الإيميل اللي سجّل بيه، اطلبهم منه في نفس الرد، " +
                                            "ولما يبعتهم استخدم الأداة تاني بيهم وهيتضافوا لنفس التذكرة.)" : "");
                }
            }
            catch (Exception ex) { Log.Error(ex); return "حصلت مشكلة والتذكرة ماتفتحتش. قوله يكتب مشكلته هنا تاني بعد شوية، أو يفتح تذكرة من «الدعم الفني» في لوحة التحكم لو يقدر يدخل."; }
        }

        // what he wrote here the last 3 hours, oldest first (passwords never reach WaMessages: WaSignup keeps «🔒 …»)
        static List<string> Said(SqlConnection c, int siteId, string chatKey)
        {
            var l = new List<string>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 8 Body FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@c AND FromCustomer=1 AND CreatedAt > DATEADD(HOUR,-3,SYSUTCDATETIME()) ORDER BY Id DESC",
                "@s", siteId, "@c", chatKey))
            using (var r = cmd.ExecuteReader()) while (r.Read()) { var b = Cut((r[0] as string ?? "").Replace("\n", " "), 300); if (b.Length > 0) l.Add(b); }
            l.Reverse();
            return l;
        }

        // for the assistant (WhatsAppBot.Reply): his ticket from this chat and where it stands. A closed one is said too
        // (2026-12-09, the user: the team closed #7 and the assistant, seeing only its own «اتضاف لتذكرتك #7» in the chat, told the
        // merchant it was still with the team).
        public static string Note(SqlConnection c, int siteId, string chatKey)
        {
            try
            {
                int id; string subject, status; string last = null;
                using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id, Subject, Status FROM dbo.Tickets WHERE WaChat=@c AND Via=@v AND UpdatedAt > DATEADD(DAY,-@d,SYSUTCDATETIME()) ORDER BY Id DESC",
                    "@c", chatKey, "@v", Via, "@d", OpenDays))
                using (var r = cmd.ExecuteReader()) { if (!r.Read()) return ""; id = (int)r[0]; subject = r[1] as string ?? ""; status = r[2] as string ?? ""; }
                if (status == "answered" || status == "closed")
                    using (var cmd = Db.Cmd(c, "SELECT TOP 1 Body FROM dbo.TicketMessages WHERE TicketId=@t AND FromAdmin=1 ORDER BY Id DESC", "@t", id)) last = cmd.ExecuteScalar() as string;
                if (status == "closed")
                    return "\n- تذكرة الدعم بتاعة التاجر ده رقم #" + id + " («" + Cut(subject, 80) + "») فريق Sellybot قفلها، يعني اتحلّت" +
                           (last != null ? "، وآخر رد من الفريق كان: «" + Cut(last, 300) + "»" : "") + ". ده أحدث من أي كلام عنها فوق في المحادثة. " +
                           "لو سأل عنها قوله إن الفريق قفلها على إنها اتحلّت، واسأله لو المشكلة لسه موجودة عنده. لو قال إنها لسه موجودة أو عنده مشكلة جديدة استخدم " + ToolName + " (هتفتح تذكرة جديدة). ماتبعتلوش لينك ولا رقم دعم.";
                return "\n- التاجر ده عنده تذكرة دعم مفتوحة رقم #" + id + " («" + Cut(subject, 80) + "»)، " +
                       (last != null ? "والفريق رد عليها ووصله الرد هنا: «" + Cut(last, 300) + "». " : "ولسه مستنية رد فريق Sellybot. ") +
                       "لو سأل عنها قوله حالتها، وإن الرد بيوصله هنا. لو ضاف معلومة أو مشكلة جديدة استخدم " + ToolName + " وهي هتتضاف لنفس التذكرة. ماتبعتلوش لينك ولا رقم دعم.";
            }
            catch (Exception ex) { Log.Error(ex); return ""; }
        }

        // the admin answered (SuperAdmin ticket-reply): a ticket from Sellybot's WhatsApp gets it there too, from Sellybot's number.
        // null = not a WhatsApp ticket; "" = on its way; anything else = why it can't go (the admin's toast says it)
        public static string TellReply(SqlConnection c, int ticketId, long messageId, string body)
        {
            string chatKey = null, to = null; int line = 0;
            using (var cmd = Db.Cmd(c, "SELECT WaChat, WaTo, ISNULL(WaLine, 0) FROM dbo.Tickets WHERE Id=@t AND Via=@v", "@t", ticketId, "@v", Via))
            using (var r = cmd.ExecuteReader()) { if (!r.Read()) return null; chatKey = r[0] as string; to = r[1] as string; line = Convert.ToInt32(r[2]); }
            if (string.IsNullOrEmpty(chatKey)) return null;
            var site = Db.StoreBySlug(c, SiteBot.Slug);
            if (site == null || WaAccount.Token(c, site) == null || string.IsNullOrEmpty(WaLines.InstanceOf(c, site, line)))
                return "رقم واتساب Sellybot مش مربوط دلوقتي، فالرد ماوصلهوش على الواتساب (بس اتحفظ في التذكرة).";
            string text = "🎧 *رد فريق Sellybot على طلبك #" + ticketId + "*\n\n" + body.Trim() + "\n\n_لو عندك حاجة تانية في نفس الموضوع اكتبها هنا._";
            WaSignup.Send(site.Id, chatKey, string.IsNullOrEmpty(to) ? chatKey : to, line, text, "sb-tk-" + ticketId + "-" + messageId);
            WaTrace.Add(c, site.Id, line, chatKey, null, null, "sb_ticket", "رد الفريق على تذكرة الدعم #" + ticketId + " اتبعت على الواتساب");
            return "";
        }
    }
}
