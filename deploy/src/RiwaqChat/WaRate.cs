// «⭐ آراء التجار» on Sellybot's own WhatsApp (the user, 2026-12-05: «يقدر التاجر يبعت تقييمه ورأيه من خلال الواتساب والبوت بتاعنا
// يعمل حفظ للرأي بتاعه ويبعته للادمن علشان يوافق عليه»).
//
// Like WaSignup: سيلّي only starts it (tool rate_sellybot, with the stars and his own words when his message already had them), and
// the code asks what's missing, one question at a time: 1 the stars (1 to 5), 2 his words (or «تخطي»), 3 the name it shows under
// (the store's, «من غير اسم», or one he types). Then it is saved exactly as the website's review (SellyReviews.Upsert, Via "wa"):
// Status 'new', nothing public until the super admin approves it on admin.html «⭐ آراء التجار» or in the admin app, which hear of
// it as of any review (the badge and the "review" event: «⭐ تقييم جديد من …»).
//   - the merchant: the account whose owner's number is writing (a hidden "...@lid" number is asked of WhatsApp), the newest when
//     the number has several (one review per account, SellyReviews.Root). Someone with no account gets nothing started.
//   - his words reach the review only as he wrote them: a «text» the assistant passes must be in his own recent messages.
//   - «إلغاء» stops it. A question in the middle goes to the assistant (Note), and the same question waits. Ends by itself after
//     an hour of silence.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class WaRate
    {
        public const string ToolName = "rate_sellybot";
        const int OpenMinutes = 60;

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"
IF OBJECT_ID('dbo.WaRates') IS NULL
  CREATE TABLE dbo.WaRates(Id INT IDENTITY(1,1) PRIMARY KEY, SiteId INT NOT NULL, ChatId NVARCHAR(100) NOT NULL, Line INT NOT NULL DEFAULT 0,
    StoreId INT NOT NULL, Step TINYINT NOT NULL DEFAULT 1, Stars TINYINT NULL, Body NVARCHAR(1000) NULL,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), DoneAt DATETIME2 NULL, ReviewId INT NULL);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_WaRates_Chat')
  CREATE INDEX IX_WaRates_Chat ON dbo.WaRates(SiteId, ChatId, DoneAt);", c)) cmd.ExecuteNonQuery();
        }

        // Step: 1 the stars, 2 his words, 3 the name shown
        class Open { public int Id, Step, Line, StoreId; public int? Stars; public string Body; }

        static Open Find(SqlConnection c, int siteId, string chatKey)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id, Step, Line, StoreId, Stars, Body FROM dbo.WaRates WHERE SiteId=@s AND ChatId=@c AND DoneAt IS NULL AND At > DATEADD(MINUTE,-@m,SYSUTCDATETIME()) ORDER BY Id DESC",
                "@s", siteId, "@c", chatKey, "@m", OpenMinutes))
            using (var r = cmd.ExecuteReader())
                return r.Read() ? new Open { Id = (int)r[0], Step = Convert.ToInt32(r[1]), Line = (int)r[2], StoreId = (int)r[3], Stars = r[4] is DBNull ? (int?)null : Convert.ToInt32(r[4]), Body = r[5] as string } : null;
        }

        static string Stars(int n) { return string.Concat(Enumerable.Repeat("⭐", Math.Max(1, Math.Min(5, n)))); }

        // the questions («*n/3*» as the sign-up's)
        const string Stop = "\n\n_لو حبيت توقف في أي وقت ابعت «إلغاء»._";
        static string Ask(int step, string storeName)
        {
            if (step == 1) return "*1/3* تدّي Sellybot كام نجمة من 5؟ ⭐\nابعت رقم من 1 لـ 5 (5 = ممتاز).";
            if (step == 2) return "*2/3* اكتب رأيك في Sellybot بكلامك ✍️ إيه اللي عجبك؟ وإيه اللي تحب نحسّنه؟\n_(لو مش حابب تكتب حاجة ابعت «تخطي»)_";
            return "*3/3* آخر خطوة: تقييمك يظهر باسم إيه؟\n*1* باسم «" + storeName + "»\n*2* من غير اسم (هيظهر «" + SellyReviews.AnonName + "»)\nأو اكتب الاسم اللي تحب يظهر.";
        }

        // ---------- the assistant starts it ----------
        // the first question goes right after the assistant's own short line (AfterReply)
        static readonly ConcurrentDictionary<string, string> starting = new ConcurrentDictionary<string, string>();

        public static ChatHandler.ExtraTool Tool(StoreInfo s, string chatKey, int line)
        {
            var props = new Dictionary<string, JsonElement>
            {
                ["stars"] = JsonSerializer.SerializeToElement(new { type = "integer", description = "عدد النجوم من 1 لـ 5، بس لو هو كتبه بنفسه (رقم أو ⭐). لو ماقالش سيبه." }),
                ["text"] = JsonSerializer.SerializeToElement(new { type = "string", description = "رأيه في Sellybot بكلامه هو بالظبط زي ما كتبه (انسخه من غير تعديل ولا تلخيص)، بس لو كتب رأي فعلًا. لو ماكتبش سيبه." }),
            };
            return new ChatHandler.ExtraTool
            {
                Def = new Tool
                {
                    Name = ToolName,
                    Description = "يبدأ تقييم التاجر لـ Sellybot هنا على الواتساب: السيستم بيسأله اللي ناقص واحدة واحدة (كام نجمة من 5، رأيه، ويظهر باسمه ولا من غير اسم)، ويحفظ التقييم ويبعته لفريق Sellybot يراجعه قبل ما يظهر في صفحة آراء التجار.",
                    InputSchema = new InputSchema { Properties = props, Required = new List<string>() },
                },
                Run = tu => Start(s.Id, chatKey, line, IntArg(tu, "stars"), ChatHandler.Arg(tu, "text")),
                Prompt = "\n- لو تاجر عايز يقيّم Sellybot أو يقول رأيه فيه علشان يتنشر، أو رد على رسالة «قيّم Sellybot» بنجوم أو رقم أو رأي: استخدم أداة " + ToolName + " على طول " +
                         "(ومعاها النجوم لو كتب رقم، ورأيه بكلامه هو لو كتبه)، وهي اللي بتسأله الباقي وتحفظ التقييم. انت ماتسألش أسئلة التقييم بنفسك، " +
                         "وماتقولش إن التقييم اتحفظ أو اتنشر: السيستم هو اللي بيقول. لو حابب يقيّم من الموقع: https://sellybot.online/reviews.html#rate",
            };
        }

        static int? IntArg(ToolUseBlock tu, string name)
        {
            JsonElement v; int n;
            if (tu.Input == null || !tu.Input.TryGetValue(name, out v)) return null;
            if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out n)) return n;
            if (v.ValueKind == JsonValueKind.String && int.TryParse(ShopJson.Digits(v.GetString() ?? "").Trim(), out n)) return n;
            return null;
        }

        static async Task<string> Start(int siteId, string chatKey, int line, int? stars, string text)
        {
            try
            {
                // the merchant: the number writing, or the one WhatsApp hides behind an @lid
                string phone = WaChat.Digits(chatKey);
                if (phone == null && chatKey.EndsWith("@lid", StringComparison.OrdinalIgnoreCase))
                {
                    string token, from;
                    using (var c = Db.Open()) { var site = Db.StoreById(c, siteId); token = site == null ? null : WaAccount.Token(c, site); from = site == null ? null : WaLines.InstanceOf(c, site, line); }
                    if (token != null && !string.IsNullOrEmpty(from))
                        try { phone = await Wapilot.LidPhone(token, from, chatKey.Substring(0, chatKey.Length - 4)); } catch (Exception) { phone = null; }
                }
                using (var c = Db.Open())
                {
                    StoreInfo store = null; int count = 0;
                    if (phone != null)
                        foreach (var st in OwnerFiles.StoresOf(c, siteId, phone)) { var root = SellyReviews.Root(c, st); if (root == null) continue; count++; if (store == null) store = root; }
                    if (store == null)
                        return "مفيش حساب تاجر على Sellybot بالرقم اللي بيكلّمنا ده، والتقييم بيكتبه التجار اللي بيستخدموا Sellybot بس، فماتبدأش تقييم. " +
                               "لو عنده حساب برقم تاني: يدخل حسابه ويقيّم من https://sellybot.online/reviews.html#rate . ولو لسه ماعندوش حساب اعرض عليه يجرّب Sellybot مجانًا.";
                    if (!Web.Allow("wa-rate-start:" + store.Id, 6, TimeSpan.FromHours(1)))
                        return "بدأ تقييم كذا مرة في الساعة اللي فاتت. قوله يقيّم من هنا براحته: https://sellybot.online/reviews.html#rate";

                    if (stars.HasValue && (stars < 1 || stars > 5)) stars = null;
                    string body = Words(c, siteId, chatKey, text);
                    int step = !stars.HasValue ? 1 : body == null ? 2 : 3;
                    using (var cmd = Db.Cmd(c, @"UPDATE dbo.WaRates SET DoneAt=SYSUTCDATETIME() WHERE SiteId=@s AND ChatId=@c AND DoneAt IS NULL;
                        INSERT INTO dbo.WaRates(SiteId, ChatId, Line, StoreId, Step, Stars, Body) VALUES(@s, @c, @l, @st, @p, @n, @b);",
                        "@s", siteId, "@c", chatKey, "@l", line, "@st", store.Id, "@p", step, "@n", (object)stars ?? DBNull.Value, "@b", (object)body ?? DBNull.Value)) cmd.ExecuteNonQuery();

                    var old = SellyReviews.Of(c, store.Id);
                    string first = (old != null ? "عندك تقييم قبل كده (" + Stars(old.Stars) + ")، واللي هتبعته دلوقتي هيحل محله.\n\n" : "")
                        + (step == 2 ? "سجّلت " + Stars(stars.Value) + "\n\n" : step == 3 ? "سجّلت " + Stars(stars.Value) + " ورأيك 👌\n\n" : "")
                        + Ask(step, store.Name) + Stop;
                    starting[siteId + "|" + chatKey] = first;
                    return "تمام: السيستم هيبعتله أسئلة التقييم لوحده بعد ردك على طول" + (count > 1 ? " (التقييم لحساب «" + store.Name + "»، أحدث حساب على رقمه)" : "") +
                           ". ردك دلوقتي سطر واحد قصير زي «تسلم يا فندم، رأيك يهمنا جدًا 🙏». ماتسألش انت أي سؤال من أسئلة التقييم، وماتقولش إنه اتحفظ.";
                }
            }
            catch (Exception ex) { Log.Error(ex); return "حصلت مشكلة. ابعتله لينك التقييم يقيّم منه: https://sellybot.online/reviews.html#rate"; }
        }

        // the words the assistant passed, only when they are his own (in what he wrote here the last half hour); cleaned as the site does
        static string Words(SqlConnection c, int siteId, string chatKey, string text)
        {
            text = SellyReviews.Clean(text);
            if (text.Length < 2 || text.Length > 1000 || SellyReviews.Links.IsMatch(text)) return null;
            var said = new List<string>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 10 Body FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@c AND FromCustomer=1 AND CreatedAt > DATEADD(MINUTE,-30,SYSUTCDATETIME()) ORDER BY Id DESC",
                "@s", siteId, "@c", chatKey))
            using (var r = cmd.ExecuteReader()) while (r.Read()) said.Add(r[0] as string ?? "");
            string all = Norm(string.Join(" ", said)), mine = Norm(text);
            return mine.Length > 0 && all.Contains(mine) ? text : null;
        }
        static string Norm(string s)
        {
            s = Regex.Replace(ShopJson.Digits(s ?? "").ToLowerInvariant(), @"[ً-ْـ]", "");
            s = s.Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ة', 'ه').Replace('ى', 'ي');
            return Regex.Replace(s, @"[^\p{L}\p{N}]+", "");
        }

        // after the assistant's reply went out (WhatsAppBot.Reply): the first question
        public static async Task AfterReply(string token, string from, string chat, int siteId, string chatKey, int line)
        {
            string first;
            if (!starting.TryRemove(siteId + "|" + chatKey, out first)) return;
            await WaSignup.Say(token, from, chat, siteId, chatKey, line, first, "sb-rate-" + siteId + "-" + chatKey + "-" + DateTime.UtcNow.Ticks);
        }

        // ---------- each answer ----------
        static readonly Regex CancelRx = new Regex(@"^\s*(إلغاء|الغاء|الغي|إلغي|كانسل|cancel|stop|وقف|خلاص مش عايز|مش عايز اقيم|مش عايز أقيم|مش عايز أقيّم)\s*[.!]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex SkipRx = new Regex(@"^\s*(تخطي|تخطى|تخطّي|سكيب|skip|لا|لأ|لاء|مفيش|مافيش|ولا حاجة|ولا حاجه|مش عايز اكتب|مش عايز أكتب|-|\.)\s*[.!…\p{Cs}️‍]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex WaitRx = new Regex(@"^\s*(ثواني|ثوانى|لحظة|لحظه|دقيقة|دقيقه|استنى|استني|هكتب|هكتبه|بكتب|جاي|حاضر|تمام|ماشي|اوك|أوك|ok|okay|طيب)\s*[.!…\p{Cs}️‍]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex NameMineRx = new Regex(@"^\s*(1|باسمي|بإسمي|اسمي|إسمي|باسم المتجر|اسم المتجر|اه|آه|ايوه|أيوه|ايوة|أيوة|تمام|ماشي|اوك|ok|yes)\s*[.!…\p{Cs}️‍]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex NameAnonRx = new Regex(@"^\s*(2|من غير اسم|من غير إسم|بدون اسم|بدون إسم|من غير|مجهول|لا|لأ|لاء|مش عايز اسمي|مش عايز إسمي|anonymous|anon)\s*[.!…\p{Cs}️‍]*\s*$", RegexOptions.IgnoreCase);
        // a question about the rating rather than an answer: «هيظهر فين؟», «يعني إيه؟» (his words at step 2 may have a «؟» in them too)
        static readonly Regex QuestionRx = new Regex(@"(فين|ازاي|إزاي|امتى|إمتى|ليه|هل|يعني|هيظهر|هيتنشر|مين|ايه|إيه|اية|إية|كام)", RegexOptions.IgnoreCase);
        static readonly Regex NotSureRx = new Regex(@"^\s*(انا\s+|أنا\s+)?(مش عارف|معرفش|ماعرفش|مش متأكد|مش متاكد|مش فاهم|مفهمتش|مش فاكر|يعني (ايه|إيه|اية|إية))", RegexOptions.IgnoreCase);
        static bool IsQuestion(string t) { return ((t.Contains("?") || t.Contains("؟")) && t.Length < 80 && QuestionRx.IsMatch(t)) || (t.Length < 40 && NotSureRx.IsMatch(t)); }

        static string What(int step) { return step == 1 ? "عدد النجوم (رقم من 1 لـ 5)" : step == 2 ? "رأيه في Sellybot (أو «تخطي»)" : "الاسم اللي يظهر بيه (1 باسم متجره، 2 من غير اسم، أو يكتب اسم)"; }

        static void Touch(SqlConnection c, int id) { using (var cmd = Db.Cmd(c, "UPDATE dbo.WaRates SET At=SYSUTCDATETIME() WHERE Id=@i", "@i", id)) cmd.ExecuteNonQuery(); }

        // for the assistant (WhatsAppBot.Reply): a rating is open here and what he said isn't its answer
        public static string Note(SqlConnection c, int siteId, string chatKey)
        {
            Open o;
            try { o = Find(c, siteId, chatKey); } catch (Exception ex) { Log.Error(ex); return ""; }
            if (o == null) return "";
            return "\n- التاجر في نص تقييمه لـ Sellybot هنا على الواتساب، والسيستم مستني منه " + What(o.Step) + ". رسالته الأخيرة سؤال مش إجابة: رد عليه باختصار " +
                   "(التقييم بيظهر في https://sellybot.online/reviews.html بعد ما فريق Sellybot يراجعه ويوافق عليه، ويقدر يخليه من غير اسم، ويعدّله أو يمسحه بعدين)، " +
                   "وفي آخر ردك قوله يبعت " + What(o.Step) + " هنا، أو «إلغاء» لو مش عايز يكمّل. ماتستخدمش أداة " + ToolName + " تاني، وماتسألش انت باقي الأسئلة.";
        }

        // true = the message was an answer here (the assistant doesn't answer it)
        public static bool Intercept(SqlConnection c, StoreInfo s, string chatKey, string chat, string text, int line)
        {
            if (s == null || s.Slug != SiteBot.Slug || string.IsNullOrWhiteSpace(text)) return false;
            var o = Find(c, s.Id, chatKey); if (o == null) return false;
            // the team is answering this chat by hand (SellyChat): the questions wait like the assistant does
            if (WhatsAppBot.OwnerPaused(c, s.Id, chatKey, line)) return false;
            text = text.Trim();
            var store = Db.StoreById(c, o.StoreId);
            if (store == null) { Done(c, o.Id, null); return false; }   // the account was deleted in the meantime
            string say;
            if (CancelRx.IsMatch(text))
            {
                Done(c, o.Id, null);
                say = "تمام، وقفت التقييم 👍 ولو حبيت تقيّمنا بعدين قولّي «عايز أقيّم Sellybot».";
            }
            else if (IsQuestion(text)) { Touch(c, o.Id); return false; }   // the assistant answers it (Note) and asks for the same thing again
            else if (o.Step == 1)
            {
                string words;
                int? n = ShopRevs.Stars(text, out words);
                if (n.HasValue)
                {
                    // «5 ممتاز جدًا»: the stars, and the words with them when there are none yet
                    string body = o.Body;
                    if (string.IsNullOrEmpty(body)) { words = SellyReviews.Clean(words); if (words.Length >= 2 && words.Length <= 1000 && !SellyReviews.Links.IsMatch(words) && !SkipRx.IsMatch(words)) body = words; }
                    int next = string.IsNullOrEmpty(body) ? 2 : 3;
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.WaRates SET Step=@n, Stars=@st, Body=@b, At=SYSUTCDATETIME() WHERE Id=@i AND Step=1",
                        "@n", next, "@st", n.Value, "@b", (object)body ?? DBNull.Value, "@i", o.Id)) if (cmd.ExecuteNonQuery() == 0) return true;
                    say = Stars(n.Value) + " تمام ✅\n\n" + Ask(next, store.Name);
                }
                else if (WaitRx.IsMatch(text))
                {
                    Touch(c, o.Id);
                    if (!Web.Allow("wa-rate-wait:" + o.Id + ":1", 1, TimeSpan.FromMinutes(OpenMinutes))) return true;
                    say = "تمام، مستنيك 👌 ابعت رقم من 1 لـ 5.";
                }
                else if (string.IsNullOrEmpty(o.Body) && text.Length >= 8 && text.Trim().Contains(" ") && !SellyReviews.Links.IsMatch(text) && text.Length <= 1000)
                {
                    // his words first («البرنامج حلو جدًا»): kept, and the stars asked again
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.WaRates SET Body=@b, At=SYSUTCDATETIME() WHERE Id=@i", "@b", SellyReviews.Clean(text), "@i", o.Id)) cmd.ExecuteNonQuery();
                    say = "حلو 👌 سجّلت رأيك. وتدّي Sellybot كام نجمة من 5؟ ابعت رقم من 1 لـ 5.";
                }
                else say = "ابعت رقم من 1 لـ 5 بس (5 = ممتاز) ⭐\n_أو «إلغاء» لو مش عايز تكمّل._";
            }
            else if (o.Step == 2)
            {
                string body = null;
                if (WaitRx.IsMatch(text))
                {
                    Touch(c, o.Id);
                    if (!Web.Allow("wa-rate-wait:" + o.Id + ":2", 1, TimeSpan.FromMinutes(OpenMinutes))) return true;
                    Send(s.Id, chatKey, chat, line, "تمام، مستنيك ✍️ اكتب رأيك هنا لما تجهز، أو «تخطي».", o.Id, "wait2");
                    return true;
                }
                if (!SkipRx.IsMatch(text)) body = SellyReviews.Clean(text);
                if (body != null && SellyReviews.Links.IsMatch(body)) say = "من غير لينكات من فضلك 🙏 اكتب رأيك بس:";
                else if (body != null && body.Length > 1000) say = "رأيك طويل شوية 😅 خليه 1000 حرف بالكتير، وابعته تاني:";
                else if (body != null && body.Length < 2) say = "اكتب رأيك في كلمتين، أو ابعت «تخطي»:";
                else
                {
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.WaRates SET Step=3, Body=@b, At=SYSUTCDATETIME() WHERE Id=@i AND Step=2", "@b", (object)body ?? DBNull.Value, "@i", o.Id))
                        if (cmd.ExecuteNonQuery() == 0) return true;
                    say = (body != null ? "شكرًا على كلامك 🙏" : "تمام 👌") + "\n\n" + Ask(3, store.Name);
                }
            }
            else // 3: the name shown, then saved
            {
                string name = null; bool anon = false;
                if (NameMineRx.IsMatch(ShopJson.Digits(text))) name = store.Name;
                else if (NameAnonRx.IsMatch(ShopJson.Digits(text))) anon = true;
                else
                {
                    var typed = SellyReviews.Clean(text).Replace("\n", " ");
                    if (typed.Length >= 2 && typed.Length <= 60 && !SellyReviews.Links.IsMatch(typed)) name = typed;
                }
                if (name == null && !anon) say = "ابعت *1* علشان يظهر باسم «" + store.Name + "»، أو *2* من غير اسم، أو اكتب الاسم اللي تحبه (من حرفين لـ 60 حرف):";
                else if (!Web.Allow("rate-save:" + store.Id, 12, TimeSpan.FromHours(1)))
                {
                    Done(c, o.Id, null);
                    say = "عدّلت تقييمك كتير الساعة دي 😅 جرّب تاني بعد شوية.";
                }
                else
                {
                    // claimed before saving: a second message at the same moment can't save it twice
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.WaRates SET Step=4, At=SYSUTCDATETIME() WHERE Id=@i AND Step=3", "@i", o.Id)) if (cmd.ExecuteNonQuery() == 0) return true;
                    int stars = o.Stars ?? 5; string body = o.Body ?? "";
                    SellyReviews.Upsert(c, store.Id, stars, body, anon ? "" : name, anon, "wa");
                    var saved = SellyReviews.Of(c, store.Id);
                    Done(c, o.Id, saved == null ? (int?)null : saved.Id);
                    WaTrace.Add(c, s.Id, line, chatKey, null, null, "sb_rate", "تاجر قيّم Sellybot من الواتساب (" + stars + " نجوم)، ومستني موافقة الإدارة: " + store.Slug);
                    string phone = Offers.Norm(WaChat.Digits(chatKey) ?? store.OwnerPhone);
                    say ="✅ *شكرًا يا " + (anon ? "فندم" : name) + "!* تقييمك وصلنا:\n" + Stars(stars) + (body.Length > 0 ? "\n«" + (body.Length > 300 ? body.Substring(0, 300) + "…" : body) + "»" : "") +
                          "\nهيظهر باسم: " + (anon ? SellyReviews.AnonName : name) + "\n\n" +
                          "فريق Sellybot هيراجعه، وأول ما يتوافق عليه هيظهر في صفحة آراء التجار: " + SellyReviews.PageUrl + "\n" +
                          "ولو حبيت تعدّله أو تمسحه بعدين، من هنا: " + SellyReviews.LinkFor(c, store.Id, string.IsNullOrEmpty(phone) ? null : phone);
                }
            }
            Send(s.Id, chatKey, chat, line, say, o.Id, o.Step.ToString());
            return true;
        }

        static void Send(int siteId, string chatKey, string chat, int line, string text, int id, string tag)
        {
            WaSignup.Send(siteId, chatKey, chat, line, text, "sb-rate-" + id + "-" + tag + "-" + DateTime.UtcNow.Ticks);
        }

        static void Done(SqlConnection c, int id, int? review)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.WaRates SET DoneAt=SYSUTCDATETIME(), ReviewId=@r WHERE Id=@i", "@r", (object)review ?? DBNull.Value, "@i", id)) cmd.ExecuteNonQuery();
        }
    }
}
