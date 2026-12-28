// A new Sellybot account from Sellybot's own WhatsApp number (2026-11-30). A merchant asked the bot there to sign him up: there was
// no form on WhatsApp, so the assistant made up the questions itself, asked for the password in the chat (it reached Claude) and
// then could not create anything; the many replies also tripped BotLoop's «too many replies» and the chat went silent.
//
// Now the assistant only starts it (tool start_signup); the questions are asked here, by code, one by one, with the same checks as
// the dashboard's sign-up (AuthHandler.Create): 1 email, 2 store name, 3 store id (a free one suggested), 4 password. The password
// never reaches Claude, and it is kept in the chat (WaMessages, SellyChat, the bell) as «🔒 …» only. The owner's WhatsApp is the
// number that is writing. «إلغاء» stops it; an open sign-up ends by itself after 30 minutes of silence.
// 2026-12-02: a merchant writing from a WhatsApp username (WhatsApp hides the number, the chat is "...@lid") was told
// «مش قادر أعمل الحساب من الشات ده». Now a hidden number is one more question, after the store id: his WhatsApp number, checked as
// the dashboard's sign-up checks it (AuthHandler.SignupPhone, not confirmed by a code there either). 5 steps instead of 4.
// 2026-12-05 (the CRO review: an English-only must-answer scares a phone owner off): no «معرّف المتجر» question. The id is made
// from the name right after it (AuthHandler.FreeSlug, as on the website, in سيلّي's chat and in the app), so 3 questions (4 with
// the hidden number's); one taken in the meantime is swapped for a new one at the password. The step-3 code stays only for a
// sign-up begun before this.
// 2026-12-12: one WhatsApp number, one account (AuthHandler.PhoneTaken; the user's own number may repeat). The number writing is
// checked when the assistant starts it, a typed one at its question (he can type another), and both again just before the account.
// 2026-12-20 (the user: no sign-up before he confirms he wants one, the details first): the ads' ready message «عايز أجرب Sellybot. كود
// SB-…» got «1/3 اكتب إيميلك» at once, and 11 of the month's 14 sign-ups stopped at that question. start_signup now sends what we do
// and asks «أعملك الحساب؟» (Details.SignupIntro; step 0); the questions begin at his yes. Somebody who read the details already is only
// asked, and one who confirmed before and stopped goes straight on.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Hosting;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class WaSignup
    {
        public const string ToolName = "start_signup";
        public const string Hidden = "🔒 (باسورد الحساب، مخفي)";
        const int OpenMinutes = 30, ToldDays = 3;   // ToldDays: how long the details he read and his yes still count
        const string Login = "https://sellybot.online/dashboard.html";

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"
IF OBJECT_ID('dbo.WaSignups') IS NULL
  CREATE TABLE dbo.WaSignups(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL, ChatId NVARCHAR(100) NOT NULL, Line INT NOT NULL DEFAULT 0,
    Step TINYINT NOT NULL DEFAULT 1, Email NVARCHAR(200) NULL, Name NVARCHAR(100) NULL, Slug NVARCHAR(40) NULL, Suggest NVARCHAR(40) NULL,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), DoneAt DATETIME2 NULL, NewStoreId INT NULL);
IF COL_LENGTH('dbo.WaSignups', 'Phone') IS NULL ALTER TABLE dbo.WaSignups ADD Phone NVARCHAR(20) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_WaSignups_Chat')
  CREATE INDEX IX_WaSignups_Chat ON dbo.WaSignups(StoreId, ChatId, DoneAt);", c)) cmd.ExecuteNonQuery();
        }

        // Step: 0 the details sent, his yes awaited (the assistant goes on answering him); 1 email, 2 store name, (3 store id: only a sign-up begun before 2026-12-05), AskPhone (only when WhatsApp hides the
        // number), 4 password, 5 being made
        const int AskPhone = 6;
        class Open { public int Id, Step, Line; public string Email, Name, Slug, Suggest, Phone; }

        // the number writing, or null when WhatsApp hides it (a username / "...@lid" chat)
        static string ChatPhone(string chatKey) { return AuthHandler.SignupPhone(WaChat.Digits(chatKey)); }
        static int Steps(string chatKey) { return ChatPhone(chatKey) == null ? 4 : 3; }
        // «*2/3*», or «*2/4*» with the number's question
        static string Of(int n, string chatKey) { return "*" + n + "/" + Steps(chatKey) + "*"; }
        static string PasswordAsk(string chatKey) { return Of(Steps(chatKey), chatKey) + " آخر خطوة: اكتب *باسورد* للحساب، 8 حروف أو أرقام على الأقل.\n🔒 بيتحفظ متشفّر، ومش بيظهر في المحادثة عندنا."; }
        const string PhoneAsk = "*3/4* اكتب *رقم الواتساب* بتاعك (عليه هتوصلك تنبيهات متجرك وتقريرك)، مثلًا 01001234567 أو برمز الدولة لو برّه مصر.\n" +
                                "_الواتساب مش بيورّينا رقمك في المحادثة دي (انت داخل باسم مستخدم)، عشان كده بنسألك عليه._";

        static Open Find(SqlConnection c, int storeId, string chatKey)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id, Step, Line, Email, Name, Slug, Suggest, Phone FROM dbo.WaSignups WHERE StoreId=@s AND ChatId=@c AND DoneAt IS NULL AND At > DATEADD(MINUTE, CASE WHEN Step=0 THEN -@d ELSE -@m END, SYSUTCDATETIME()) ORDER BY Id DESC",
                "@s", storeId, "@c", chatKey, "@m", OpenMinutes, "@d", ToldDays * 1440))
            using (var r = cmd.ExecuteReader())
                return r.Read() ? new Open { Id = (int)r[0], Step = Convert.ToInt32(r[1]), Line = (int)r[2], Email = r[3] as string, Name = r[4] as string, Slug = r[5] as string, Suggest = r[6] as string, Phone = r[7] as string } : null;
        }

        // Before the message is saved: the answer to «اكتب باسورد» is kept as «🔒 …» everywhere (chat, SellyChat, the bell)
        public static bool WantsPassword(SqlConnection c, StoreInfo s, string chatKey)
        {
            if (s == null || s.Slug != SiteBot.Slug) return false;
            try { var o = Find(c, s.Id, chatKey); return o != null && o.Step == 4; } catch (Exception ex) { Log.Error(ex); return false; }
        }

        // the name is asked (step 2): the same words twice within the minute are an answer (NotAName takes them the second time), not one
        // delivery twice (WhatsApp.cs; a real re-delivery is still caught by its message id)
        public static bool WantsName(SqlConnection c, StoreInfo s, string chatKey)
        {
            if (s == null || s.Slug != SiteBot.Slug) return false;
            try { var o = Find(c, s.Id, chatKey); return o != null && o.Step == 2; } catch (Exception ex) { Log.Error(ex); return false; }
        }

        // Sellybot's number, a chat whose number already owns a store (MerchantState.Stores): start_signup isn't offered, and this says why
        public const string KnownNote = "\n- الرقم ده عليه حساب عندنا بالفعل (مكتوب فوق). ماتعملّوش حساب جديد، وماتطلبش منه إيميل ولا باسورد عشان يسجّل. " +
            "لو قال «عايز أجرب المجاني» أو «أعمل حساب» أو «إيه الخطوات»: قوله إن حسابه موجود، وحالته زي ما مكتوبة فوق (التجربة شغالة لحد يوم كذا، أو خلصت وإزاي يكمّل)، " +
            "وإنه بيدخل عليه بإيميله وباسورده من " + Login + " (ولو مش فاكر الباسورد يدوس «نسيت الباسورد؟» في صفحة الدخول)، وبعدين كمّل معاه في الخطوة الجاية: " +
            "يعلّم مساعده (يبعت ملفاته أو منتجاته هنا)، أو يجهّز «متجري»، أو يربط الواتساب. " +
            "وكل رقم واتساب ليه حساب واحد بس: لو قال صريح إنه عايز حساب تاني منفصل لمتجر تاني، قوله إن الحساب التاني لازم يتسجّل برقم واتساب تاني " +
            "(رقم عليه واتساب، عليه بتوصله تنبيهات المتجر ده وكود «نسيت الباسورد؟»)، من " + Login + "?signup=1";

        // the same, for a number that may have more than one account (AuthHandler.RepeatOk: the user's own, for his tests)
        public const string RepeatNote = "\n- الرقم ده من أرقام فريق Sellybot اللي مسموحلها بأكتر من حساب (للتجربة): لو طلب حساب جديد اعمله بأداة " + ToolName + " عادي.";

        // a sign-up open in this chat (its questions still coming)
        public static bool IsOpen(int storeId, string chatKey)
        {
            try { using (var c = Db.Open()) { var o = Find(c, storeId, chatKey); return o != null && o.Step > 0; } }
            catch (Exception ex) { Log.Error(ex); return false; }
        }

        // he has read what we do in this chat lately (the details of SignupIntro or of «تفاصيل»)
        static bool Told(SqlConnection c, int storeId, string chatKey)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@c AND FromCustomer=0 AND CreatedAt > DATEADD(DAY,-@d,SYSUTCDATETIME()) AND Body LIKE N'%' + @m + N'%'",
                "@s", storeId, "@c", chatKey, "@d", ToldDays, "@m", Details.Mark)) return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }
        // a sign-up he confirmed lately and stopped in the middle
        static bool Began(SqlConnection c, int storeId, string chatKey)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.WaSignups WHERE StoreId=@s AND ChatId=@c AND Step>0 AND At > DATEADD(DAY,-@d,SYSUTCDATETIME())", "@s", storeId, "@c", chatKey, "@d", ToldDays)) return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }
        // the last thing we said here is «أعملك الحساب؟»: only then a bare «اه» is its answer, not one to another question of the assistant's
        static bool JustAsked(SqlConnection c, int storeId, string chatKey)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Body FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@c AND FromCustomer=0 ORDER BY Id DESC", "@s", storeId, "@c", chatKey))
                return ((cmd.ExecuteScalar() as string) ?? "").Contains(Details.ConfirmMark);
        }

        // ---------- the assistant starts it ----------
        // what goes right after the assistant's own short line (AfterReply): true = the first question, false = the details and «أعملك الحساب؟»
        static readonly ConcurrentDictionary<string, bool> starting = new ConcurrentDictionary<string, bool>();

        public static ChatHandler.ExtraTool Tool(StoreInfo s, string chatKey, int line)
        {
            return new ChatHandler.ExtraTool
            {
                Def = new Tool
                {
                    Name = ToolName,
                    Description = "إنشاء حساب Sellybot جديد (تجربة مجانية) هنا على الواتساب. أول مرة السيستم بيبعتله تفاصيل Sellybot ويسأله «أعملك الحساب؟»، ومابيبدأش غير لما يأكد. بعد التأكيد السيستم بيسأله الإيميل واسم المتجر والباسورد واحدة واحدة (ورقم الواتساب لو الواتساب مخبّيه، زي اللي داخل باسم مستخدم) ويعمل الحساب بنفسه.",
                    InputSchema = new InputSchema { Properties = new Dictionary<string, JsonElement>(), Required = new List<string>() },
                },
                Run = tu => Task.FromResult(Start(s.Id, chatKey, line)),
                Prompt = "\n- لو عايز يعمل حساب جديد أو يجرب Sellybot أو يبدأ التجربة المجانية (ومنها الرسالة الجاهزة بتاعة الإعلانات «… وعايز أجرب Sellybot. كود SB-…»): استخدم أداة " + ToolName + ". " +
                         "أول مرة السيستم بيبعتله بعد ردك تفاصيل المميزات والربط ويسأله يأكد إنه عايز حساب، وبعد ما يأكد بيسأله الأسئلة واحدة واحدة ويعمل الحساب. فماتكتبش انت التفاصيل دي، ولو سأل سؤال محدد في نفس الرسالة جاوبه في سطر. " +
                         "انت ماتسألش الإيميل ولا اسم المتجر ولا الباسورد بنفسك، وماتطلبش باسورد في الشات أبدًا، وماتقولش إن الحساب اتعمل: السيستم هو اللي بيقوله. " +
                         "ولو هو حابب يعمله بنفسه من الموقع ابعتله https://sellybot.online/dashboard.html?signup=1",
            };
        }

        static string Start(int storeId, string chatKey, int line)
        {
            try
            {
                using (var c = Db.Open())
                {
                    // the number writing already has an account (one WhatsApp number, one account): nothing to open
                    var mine = ChatPhone(chatKey);
                    if (mine != null && AuthHandler.PhoneTaken(c, mine) != null)
                        return "مافيش حساب جديد اتفتح: الرقم اللي بيكتب منه عليه حساب عندنا بالفعل، وكل رقم واتساب ليه حساب واحد بس. قوله ده بلطف، وإنه يدخل على حسابه من " + Login +
                               " (ولو مش فاكر الإيميل أو الباسورد يدوس «نسيت الباسورد؟» ويكتب رقمه ده، وهيوصله كود عليه)، ولو عايز حساب تاني لمتجر تاني يسجّله برقم واتساب تاني. ماتستخدمش الأداة دي تاني.";
                    // not confirmed yet: the details and the question go after the reply, and nothing is opened
                    var o = Find(c, storeId, chatKey); bool told = Told(c, storeId, chatKey);
                    if (o == null && !(told && Began(c, storeId, chatKey)))
                    {
                        starting[storeId + "|" + chatKey] = false;
                        return "لسه مابدأناش الحساب: السيستم هيبعتله لوحده بعد ردك على طول " + (told ? "سؤال" : "رسالة فيها مميزات Sellybot وقنوات الربط والتجربة المجانية، وفي آخرها سؤال") + " «أعملك الحساب؟»، ولما يأكد هيبدأ. " +
                               "ردك دلوقتي سطر واحد قصير يرحّب بيه (ولو سأل سؤال محدد جاوبه فيه). ماتقولش إنك بتعمل الحساب، وماتكتبش المميزات، وماتسألش أي سؤال.";
                    }
                    using (var cmd = Db.Cmd(c, @"UPDATE dbo.WaSignups SET DoneAt=SYSUTCDATETIME() WHERE StoreId=@s AND ChatId=@c AND DoneAt IS NULL;
                        INSERT INTO dbo.WaSignups(StoreId, ChatId, Line) VALUES(@s, @c, @l);", "@s", storeId, "@c", chatKey, "@l", line)) cmd.ExecuteNonQuery();
                }
                starting[storeId + "|" + chatKey] = true;   // confirmed
                return "تمام: أول سؤال (الإيميل) هيتبعتله لوحده بعد ردك على طول، والباقي واحدة واحدة. ردك دلوقتي سطر واحد قصير زي «تمام، هعملك الحساب هنا في " + Steps(chatKey) + " خطوات سريعة 👇». ماتسألش انت أي سؤال منها.";
            }
            catch (Exception ex) { Log.Error(ex); return "حصلت مشكلة. ابعتله اللينك يعمل الحساب منه: https://sellybot.online/dashboard.html?signup=1"; }
        }

        static string EmailAsk(string chatKey) { return Of(1, chatKey) + " اكتب إيميلك (هتدخل بيه على حسابك):\n\n_لو حبيت توقف في أي وقت ابعت «إلغاء»._"; }

        // after the assistant's reply went out (WhatsAppBot.Reply): the first question, or the details and «أعملك الحساب؟»
        public static async Task AfterReply(string token, string from, string chat, int storeId, string chatKey, int line)
        {
            bool confirmed;
            if (!starting.TryRemove(storeId + "|" + chatKey, out confirmed)) return;
            string text;
            if (confirmed) text = EmailAsk(chatKey);
            else
                using (var c = Db.Open())
                {
                    text = Details.SignupIntro(c, Told(c, storeId, chatKey));
                    // step 0 before it is sent: a quick «اه» finds it
                    using (var cmd = Db.Cmd(c, "INSERT INTO dbo.WaSignups(StoreId, ChatId, Line, Step) VALUES(@s, @c, @l, 0)", "@s", storeId, "@c", chatKey, "@l", line)) cmd.ExecuteNonQuery();
                }
            await Say(token, from, chat, storeId, chatKey, line, text, "sb-signup-" + storeId + "-" + chatKey + (confirmed ? "-1-" : "-0-") + DateTime.UtcNow.Ticks);
            // it didn't go out (Say took it off the chat): nobody read it, so nothing waits for a yes
            if (!confirmed)
                using (var c = Db.Open())
                    if (!JustAsked(c, storeId, chatKey))
                        using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaSignups WHERE StoreId=@s AND ChatId=@c AND Step=0 AND DoneAt IS NULL", "@s", storeId, "@c", chatKey)) cmd.ExecuteNonQuery();
        }

        // ---------- each answer ----------
        static readonly Regex CancelRx = new Regex(@"^\s*(إلغاء|الغاء|الغي|إلغي|كانسل|cancel|stop|وقف|خلاص مش عايز)\s*[.!]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex YesRx = new Regex(@"^\s*(1|١|اه|آه|أه|ايوه|أيوه|ايوة|أيوة|تمام|ماشي|اوك|أوك|ok|okay|yes|موافق|حلو)\s*[.!]*\s*$", RegexOptions.IgnoreCase);

        // a clear yes to «أعملك الحساب؟» (step 0). Anything else is the assistant's to answer («حلو», «بكام؟», «لأ»)
        static readonly Regex ConfirmRx = new Regex(@"^\s*(?=[\p{L}\d])(?!من فضلك|لو سمحت|يا |جديد|معاك)(1|١|((اه|آه|أه|ايوه|أيوه|ايوة|أيوة|تمام|ماشي|موافق|اوك|أوك|ok|okay|yes|نعم|اكيد|أكيد|يلا)\s*[,،]?\s*)?" +
            @"(اعمل|اعملي|اعملى|اعملّي|اعملهولي|ابدأ|ابدا|نبدأ|نبدا|سجل|سجّل|سجلني|يلا|(انا\s+|أنا\s+)?(عايز|عايزة|عايزه|عاوز|عاوزة|عاوزه|حابب|حابة)\s+(اعمل|أعمل|ابدأ|أبدأ|ابدا|اسجل|أسجل|أسجّل))?" +
            @"(\s*(الحساب|حساب|دلوقتي|دلوقت|بقى|بقا|جديد|معاك|من فضلك|لو سمحت|يا باشا|يا فندم))*)\s*[.!\p{Cs}\uFE0F\u200D]*\s*$", RegexOptions.IgnoreCase);

        // 2026-12-03: «1/4 اكتب إيميلك» → «مش حافظه» → «الإيميل ده شكله مش مظبوط», then «ثواني» → the same again. A short «ثواني» /
        // «تمام» is now «تمام، مستنيك» (once per question), and words that aren't an answer (a question, «مش حافظه») go to the assistant,
        // which answers them and asks for the same thing again (Note).
        static readonly Regex WaitRx = new Regex(@"^\s*((طيب|اوك|أوك|ok|okay|ماشي|تمام|حاضر|معلش)\s*[,،]?\s*)?" +
            @"(ثواني|ثوانى|ثانية|ثانيه|لحظة|لحظه|لحظات|دقيقة|دقيقه|دقايق|استنى|استني|استنا|اصبر|wait|sec|a sec|one sec|1 sec|hold on|" +
            @"هشوف|هدور|بدور|بشوف|هجيبه|هجيبهولك|هبعته|هبعتهولك|هكتبه|جاي|جايلك)" +
            @"(\s+(بس|كده|كدا|واحدة|واحده|معلش|يا باشا|يا فندم|من فضلك|لو سمحت|عليا|عليه|وراجع|وجاي))*\s*[.!…\p{Cs}\uFE0F\u200D]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex AckRx = new Regex(@"^\s*(تمام|ماشي|اوك|أوك|ok|okay|حاضر|طيب|حلو|اه|آه|ايوه|أيوه|ايوة|أيوة)\s*[.!…\p{Cs}\uFE0F\u200D]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex NotSureRx = new Regex(@"مش حافظ|مش فاكر|مش عارف|معرفش|ماعرفش|مااعرفش|ناسي|نسيت|مش متأكد|مش متاكد|يعني (ايه|إيه|اية|إية)|مش فاهم|مفهمتش|" +
            @"ماعنديش|معنديش|مش عندي|ماليش|مليش|ليس لدي|لا يوجد|مفيش (متجر|محل|اسم|براند)|" +
            // «مش عندي متجر» was taken for the store's name (2026-12-03), and so would «لسه بفكر في اسم»
            @"لسه (مفيش|ماعملتش|معملتش|ماعملتوش|معملتوش|بفكر|بفكّر|هبدأ|هبتدي|هعمل|بادئ|ببدأ|مختارتش|ماخترتش|ماختارتش|مسمّيتش|مسميتش)", RegexOptions.IgnoreCase);
        static readonly Regex ArabicRx = new Regex(@"\p{IsArabic}");

        // not an answer to the question asked: a question, «مش حافظه», or Arabic words where an email or a store id is asked (neither has
        // any; «خليه كاشف معادن بالانجليزي» at the store id got «المعرّف لازم يكون حروف إنجليزي» twice, 2026-12-03)
        static bool NotAnAnswer(int step, string text)
        {
            if (text.Contains("?") || text.Contains("؟") || NotSureRx.IsMatch(text)) return true;
            if (step == 1) return !text.Contains("@") && ArabicRx.IsMatch(text);
            if (step == 3) return ArabicRx.IsMatch(text) && !YesRx.IsMatch(text);   // «١» / «ايوه» still take the suggested one
            return false;
        }

        // 2026-12-28, store 299: «2/3 اسم متجرك أو نشاطك إيه؟» → «الجيميل ده انا عامل بيه كذا نشاط وكذا فيسبوك وصفحات مموله» became the
        // store's name, and its assistant introduces itself with it. Words about the email / the password, a link, or a sentence (5+ words
        // with «انا», «ده», «عشان»…; or more than 10 words) aren't a name: the assistant answers them (Note) and asks for the name again.
        // The same text sent a second time is taken as it is (a real name the rule got wrong never loops).
        static readonly Regex AboutAccountRx = new Regex(@"@|https?://|www\.|(^|\s)(ال|و)?(ايميل|إيميل|اميل|إميل|ايميلي|إيميلي|جيميل|جيميلي|جي ميل|gmail|email|e-mail|باسورد|الباسورد|password)(\s|$)", RegexOptions.IgnoreCase);
        static readonly Regex TalkRx = new Regex(@"(^|\s)(و)?(انا|أنا|احنا|إحنا|ده|دي|دا|عامل|عاملة|عامله|عندي|عندنا|بيه|بيها|كذا|عشان|علشان|لان|لأن|بس|يعني|ممكن|ازاي|إزاي|ليه|كنت|كان|مش|لازم|محتاج|عايز|عاوز|حضرتك)(\s|$)", RegexOptions.IgnoreCase);
        static bool NotAName(string t)
        {
            int words = t.Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
            return AboutAccountRx.IsMatch(t) || words > 10 || (words >= 5 && TalkRx.IsMatch(t));
        }
        // «اسمه جزارة النور» / «اسم المحل: جزارة النور» → «جزارة النور»
        static readonly Regex NamePrefixRx = new Regex(@"^\s*((هو|هي)\s+)?(اسمه|اسمها|اسمو|الاسم|اسم\s+(المحل|المتجر|النشاط|البراند|الصفحة|الصفحه|الشركة|الشركه|البيدج|البيج))(\s*[:\-–]\s*|\s+)(?=\S)", RegexOptions.IgnoreCase);
        // at the password: «الاسم غلط» / «عايز أغيّر اسم المتجر» goes back to the name (now that «حلو 👌» shows the name kept)
        static readonly Regex FixNameRx = new Regex(@"(^|\s)(الاسم|اسم المتجر|اسم النشاط|اسم المحل)(\s|$)", RegexOptions.IgnoreCase);

        static string What(int step) { return step == 1 ? "الإيميل" : step == 2 ? "اسم المتجر أو النشاط" : step == 3 ? "المعرّف" : step == AskPhone ? "رقم الواتساب" : "الباسورد"; }

        // the open sign-up stays open while he talks (it ends by itself after 30 minutes of silence)
        static void Touch(SqlConnection c, int id) { using (var cmd = Db.Cmd(c, "UPDATE dbo.WaSignups SET At=SYSUTCDATETIME() WHERE Id=@i", "@i", id)) cmd.ExecuteNonQuery(); }

        // for the assistant (WhatsAppBot.Reply): a sign-up is open here and what he said isn't its answer
        public static string Note(SqlConnection c, int storeId, string chatKey)
        {
            Open o;
            try { o = Find(c, storeId, chatKey); } catch (Exception ex) { Log.Error(ex); return ""; }
            if (o == null || o.Step == 4 || o.Step == 5) return "";
            if (o.Step == 0)
            {
                // an account made meanwhile (the website): nothing to confirm
                try { var mine = ChatPhone(chatKey); if (mine != null && AuthHandler.PhoneTaken(c, mine) != null) return ""; } catch (Exception ex) { Log.Error(ex); }
                return "\n- بعتناله مميزات Sellybot وسألناه «أعملك الحساب هنا دلوقتي؟» ولسه ماأكّدش. رد على كلامه عادي من غير ما تعيد المميزات كلها. " +
                       "لو أكّد بوضوح إنه عايز الحساب (زي «اه اعمله» أو «عايز أعمل حساب») استخدم أداة " + ToolName + " وهي تبدأ. لو بيسأل أو بيفكر أو قال لأ، ماتستخدمهاش وماتضغطش عليه: جاوبه، وفي الآخر سطر واحد بالكتير إنه لما يحب يبدأ يقول «اعملي حساب».";
            }
            string what = What(o.Step);
            return "\n- العميل في نص إنشاء حساب هنا على الواتساب، والسيستم مستني منه " + what + ". رسالته الأخيرة مش إجابة السؤال ده: رد عليها باختصار وبشكل طبيعي" +
                   (o.Step == 1 ? " (لو مش فاكر إيميله: يفتح تطبيق Gmail على موبايله ويدوس على صورته فوق، هيلاقي الإيميل مكتوب. ولو مالوش إيميل يعمل واحد من gmail.com في دقيقة)" : "") +
                   (o.Step == 2 ? " (لو قال إن معندوش متجر لسه، أو لسه بيبدأ، أو مش عارف يسمّيه إيه: طمّنه إن ده عادي وكتير بيبدأوا كده، واسم المتجر هو أي اسم هيبيع بيه: اسم البراند، أو اسمه، أو حاجة بسيطة زي «متجر أحمد»، ويقدر يغيّره بعدين من «إعدادات المساعد». " +
                                  "ولو بيتكلم عن الإيميل اللي كتبه (زي إنه مستخدمه في كذا نشاط أو كذا صفحة): طمّنه في جملة إن ده عادي والإيميل اتسجّل خلاص، وإن الحساب ده لنشاط واحد، فيكتب اسم النشاط اللي المساعد هيرد باسمه على زباينه. " +
                                  "ولو نشاطه باين من كلامه قبل كده في الشات (زي «محل جزارة» أو اسم صفحته)، اديله مثال من نشاطه هو، بس ماتسألوش «اسمه كذا؟» عشان يرد باه أو لأ: قوله يكتب الاسم نفسه هنا)" : "") +
                   (o.Step == 3 ? " (المعرّف كلمة إنجليزي قصيرة بتبقى في لينك الشات بتاع متجره: حروف إنجليزي صغيرة وأرقام وشرطة (-) بس، من 3 لـ 30 حرف. " +
                                  "لو كتب اسم بالعربي أو طلب يتكتب بالإنجليزي: اقترح عليه معرّف بالمعنى، زي «كاشف معادن» ← metal-detector، وقوله يبعته هنا زي ما هو. ولو " +
                                  (string.IsNullOrEmpty(o.Suggest) ? "مش عارف يختار، أي كلمة إنجليزي بسيطة تنفع)" : "المقترح «" + o.Suggest + "» عاجبه يبعت 1)") : "") +
                   "، وفي آخر ردك قوله يبعت " + what + " هنا لما يجهز، أو «إلغاء» لو مش عايز يكمّل دلوقتي. ماتستخدمش أداة " + ToolName + " تاني، وماتسألش انت باقي الأسئلة، وماتطلبش الباسورد في الشات.";
        }

        // true = the message was an answer here (the assistant doesn't answer it)
        public static bool Intercept(SqlConnection c, StoreInfo s, string chatKey, string chat, string text, int line)
        {
            if (s == null || s.Slug != SiteBot.Slug || string.IsNullOrWhiteSpace(text)) return false;
            var o = Find(c, s.Id, chatKey); if (o == null) return false;
            // the owner (on the phone) or the team (SellyChat) is answering this customer by hand: the questions wait like the assistant
            // does (WhatsAppBot.Reply writes «owner_paused»), and go on from the same step after 15 minutes (2026-12-03)
            if (o.Step != 5 && WhatsAppBot.OwnerPaused(c, s.Id, chatKey, line)) return false;
            text = text.Trim();
            string say;
            if (o.Step == 0)
            {
                // «أعملك الحساب؟»: only a clear yes, right after that question, opens it; the assistant answers everything else (Note)
                if (text.Length == 0 || !ConfirmRx.IsMatch(text) || !JustAsked(c, s.Id, chatKey)) return false;
                var mine = ChatPhone(chatKey);
                if (mine != null && AuthHandler.PhoneTaken(c, mine) != null) { Done(c, o.Id, null); return false; }
                using (var cmd = Db.Cmd(c, "UPDATE dbo.WaSignups SET Step=1, At=SYSUTCDATETIME() WHERE Id=@i AND Step=0", "@i", o.Id)) if (cmd.ExecuteNonQuery() == 0) return true;
                Send(s.Id, chatKey, chat, line, "تمام، هعملك الحساب هنا في " + Steps(chatKey) + " خطوات سريعة 👇\n\n" + EmailAsk(chatKey), "sb-signup-" + o.Id + "-1");
                return true;
            }
            bool asking = o.Step != 5;   // 5: the account is being made right now
            if (CancelRx.IsMatch(text))
            {
                Done(c, o.Id, null);
                say = "تمام، وقفت إنشاء الحساب 👍 ولو حبيت تكمّله بعدين قولّي «عايز أعمل حساب»، أو اعمله من هنا: https://sellybot.online/dashboard.html?signup=1";
            }
            else if (asking && (WaitRx.IsMatch(text) || (AckRx.IsMatch(text) && !(o.Step == 3 && !string.IsNullOrEmpty(o.Suggest)))))
            {
                // «ثواني» / «تمام»: he is getting it. Said once per question; after that we wait quietly (the sign-up stays open)
                Touch(c, o.Id);
                if (!Web.Allow("wa-signup-wait:" + o.Id + ":" + o.Step, 1, TimeSpan.FromMinutes(OpenMinutes))) return true;
                say = "تمام، مستنيك 👌 ابعت " + What(o.Step) + " هنا لما تجهز.";
            }
            else if (asking && o.Step != 4 && NotAnAnswer(o.Step, text))
            {
                // a question, «مش حافظه»: the assistant answers it (with Note below) and asks for the same thing again.
                // Never at the password: whatever is typed there may be the password, and it never reaches Claude.
                Touch(c, o.Id);
                return false;
            }
            else if (o.Step == 4 && text.Contains(" ") && FixNameRx.IsMatch(text))
            {
                // «الاسم غلط»: words with «الاسم» are not a password; the name is asked again
                using (var cmd = Db.Cmd(c, "UPDATE dbo.WaSignups SET Step=2, At=SYSUTCDATETIME() WHERE Id=@i AND Step=4", "@i", o.Id)) if (cmd.ExecuteNonQuery() == 0) return true;
                say = "تمام 👍 اكتب *اسم متجرك أو نشاطك* الصح، زي ما الزباين يعرفوه:";
            }
            else if (o.Step == 4 && text.Contains(" ") && NotAnAnswer(4, text))
            {
                // «إزاي أختار باسورد؟» was taken for the password (8+ letters). Words with a question are not one.
                Touch(c, o.Id);
                say = "ده شكله سؤال مش باسورد 🙂 اكتب *الباسورد* بس (8 حروف أو أرقام على الأقل).\n_ولو عندك سؤال ابعت «إلغاء» الأول واسأل براحتك._";
            }
            else if (o.Step == 1)
            {
                string email = text.ToLowerInvariant().Replace(" ", "");
                if (!Web.ValidEmail(email)) say = "الإيميل ده شكله مش مظبوط 🤔 اكتبه كامل، مثلًا name@gmail.com\n\n_أو ابعت «إلغاء» لو مش عايز تكمّل دلوقتي._";
                else if (Db.StoreByEmail(c, email) != null)
                {
                    Done(c, o.Id, null);
                    say = "الإيميل ده عنده حساب على Sellybot بالفعل 👌 ادخل من هنا: " + Login + "\nولو نسيت الباسورد دوس «نسيت الباسورد؟» وهيوصلك كود على الواتساب.";
                }
                else
                {
                    if (!Step(c, o, 2, "Email", email, null)) return true;
                    say = "تمام ✅\n\n" + Of(2, chatKey) + " اسم متجرك أو نشاطك إيه؟ (بالعربي أو الإنجليزي، زي ما الزباين يعرفوه)";
                }
            }
            else if (o.Step == 2 && NotAName(Regex.Replace(text, @"\s+", " ")) && Web.Allow("wa-signup-name:" + o.Id + ":" + Regex.Replace(text, @"\s+", " "), 1, TimeSpan.FromMinutes(OpenMinutes)))
            {
                // not a name (the email, a sentence): the assistant answers it (Note) and asks for the name again
                Touch(c, o.Id);
                return false;
            }
            else if (o.Step == 2)
            {
                string name = NamePrefixRx.Replace(Regex.Replace(text, @"\s+", " "), "").Trim();
                if (name.Length < 2 || name.Length > 100) say = "اكتب اسم المتجر أو النشاط (من 2 لـ 100 حرف):";
                else
                {
                    // the store id is made here from the name (no question since 2026-12-05), then the number if WhatsApp hides it, or the password
                    bool hidden = ChatPhone(chatKey) == null;
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.WaSignups SET Step=@n, Name=@v, Slug=@sl, At=SYSUTCDATETIME() WHERE Id=@i AND Step=2",
                        "@n", hidden ? AskPhone : 4, "@v", name, "@sl", AuthHandler.FreeSlug(c, name), "@i", o.Id)) if (cmd.ExecuteNonQuery() == 0) return true;
                    say = "حلو 👌 متجرك اسمه «" + name + "» (تقدر تغيّره بعدين من «إعدادات المساعد»).\n\n" + (hidden ? PhoneAsk : PasswordAsk(chatKey));
                }
            }
            else if (o.Step == 3)
            {
                string slug = YesRx.IsMatch(text) && !string.IsNullOrEmpty(o.Suggest) ? o.Suggest : text.ToLowerInvariant().Replace(" ", "-");
                if (!Web.SlugRx.IsMatch(slug))
                    say = "المعرّف لازم يكون حروف إنجليزي صغيرة وأرقام وشرطة (-) بس، من 3 لـ 30 حرف. مثلًا: my-store" + (o.Suggest != null ? "\nأو ابعت *1* وخد *" + o.Suggest + "*" : "");
                else if (Web.Reserved(slug) || slug == SiteBot.Slug || Db.StoreBySlug(c, slug) != null)
                {
                    var free = Free(c, slug);
                    string sug = free.FirstOrDefault();
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.WaSignups SET Suggest=@g, At=SYSUTCDATETIME() WHERE Id=@i", "@g", (object)sug ?? DBNull.Value, "@i", o.Id)) cmd.ExecuteNonQuery();
                    say = "المعرّف «" + slug + "» مستخدم 😅" + (free.Count > 0 ? " الفاضي: " + string.Join("، ", free.Select(x => "*" + x + "*")) + "\nابعت *1* وخد *" + sug + "*، أو اكتب غيره." : " اكتب غيره:");
                }
                else
                {
                    bool hidden = ChatPhone(chatKey) == null;
                    if (!Step(c, o, hidden ? AskPhone : 4, "Slug", slug, null)) return true;
                    say = "تمام ✅\n\n" + (hidden ? PhoneAsk : PasswordAsk(chatKey));
                }
            }
            else if (o.Step == AskPhone)
            {
                string phone = AuthHandler.SignupPhone(text);
                if (phone == null) say = "اكتب رقمك على الواتساب صح، مثلًا 01001234567 (أو برمز الدولة لو برّه مصر):";
                else if (AuthHandler.PhoneTaken(c, phone) != null)
                {
                    // one WhatsApp number, one account: his own → he signs in; a slip → he types the right one (the question stays open)
                    Touch(c, o.Id);
                    say = "الرقم ده عليه حساب على Sellybot بالفعل 👌 وكل رقم واتساب ليه حساب واحد بس.\n" +
                          "لو ده رقمك ادخل على حسابك من هنا: " + Login + "\nولو مش فاكر الإيميل أو الباسورد دوس «نسيت الباسورد؟» واكتب الرقم ده، وهيوصلك كود عليه.\n\n" +
                          "ولو كتبته غلط، ابعت رقم الواتساب الصح بتاعك، أو «إلغاء».";
                }
                else
                {
                    if (!Step(c, o, 4, "Phone", phone, null)) return true;
                    say = "تمام ✅\n\n" + PasswordAsk(chatKey);
                }
            }
            else // 4: the password
            {
                if (text.Length < 8) say = "الباسورد لازم يكون 8 حروف أو أرقام على الأقل. اكتبه تاني:";
                else if (text.Length > 200) say = "الباسورد طويل أوي، اكتب واحد أقصر:";
                else
                {
                    string phone = ChatPhone(chatKey) ?? o.Phone;
                    if (phone == null)   // hidden, and no number typed (a sign-up begun before the number's question existed): ask it now
                    {
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.WaSignups SET Step=@p, At=SYSUTCDATETIME() WHERE Id=@i AND Step=4", "@p", AskPhone, "@i", o.Id)) if (cmd.ExecuteNonQuery() == 0) return true;
                        Send(s.Id, chatKey, chat, line, PhoneAsk, "sb-signup-" + o.Id + "-phone");
                        return true;
                    }
                    // claimed before creating: a second message at the same moment can't make two stores
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.WaSignups SET Step=5, At=SYSUTCDATETIME() WHERE Id=@i AND Step=4", "@i", o.Id)) if (cmd.ExecuteNonQuery() == 0) return true;
                    if (!Web.Allow("wa-signup:" + phone, 3, TimeSpan.FromDays(1)) || (ChatPhone(chatKey) == null && !Web.Allow("wa-signup:" + chatKey, 3, TimeSpan.FromDays(1))))
                    {
                        Done(c, o.Id, null);
                        say = "عملت حسابات كتير من الرقم ده النهارده. لو محتاج حساب تاني كلّمنا هنا وحد من الفريق هيساعدك.";
                    }
                    else if (Db.StoreByEmail(c, o.Email) != null)
                    {
                        // the email got an account between the questions
                        Done(c, o.Id, null); say = "الإيميل ده اتعمل بيه حساب لسه حالًا 🤔 ادخل من هنا: " + Login;
                    }
                    else if (AuthHandler.PhoneTaken(c, phone) != null)
                    {
                        // the number got an account between the questions (one WhatsApp number, one account)
                        Done(c, o.Id, null);
                        say = "رقم الواتساب ده اتعمل عليه حساب على Sellybot 🤔 وكل رقم ليه حساب واحد بس. ادخل من هنا: " + Login +
                              "\nولو مش فاكر الإيميل أو الباسورد دوس «نسيت الباسورد؟» واكتب الرقم ده.";
                    }
                    else
                    {
                        // the id made at the name, taken in the meantime (or none yet): a new free one, nothing to ask
                        if (string.IsNullOrEmpty(o.Slug) || Db.StoreBySlug(c, o.Slug) != null) o.Slug = AuthHandler.FreeSlug(c, o.Name);
                        int id;
                        try { id = AuthHandler.Create(c, o.Name, o.Slug, o.Email, text, phone); SignupAlert.Fire(id, "wa"); }   // the team: «حساب جديد» (SignupAlert.cs)
                        catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
                        {
                            // another sign-up took the id or the email in the same second: the password once more, and then a new id
                            // (or «الإيميل ده اتعمل بيه حساب» above)
                            using (var cmd = Db.Cmd(c, "UPDATE dbo.WaSignups SET Step=4, Slug=NULL, At=SYSUTCDATETIME() WHERE Id=@i", "@i", o.Id)) cmd.ExecuteNonQuery();
                            Send(s.Id, chatKey, chat, line, "حصلت لخبطة صغيرة وانا بعمل الحساب 😅 ابعت *الباسورد* تاني:", "sb-signup-" + o.Id + "-dup");
                            return true;
                        }
                        Done(c, o.Id, id);
                        if (ChatPhone(chatKey) == null) AdVisits.Claim(c, id, chatKey);   // a hidden number: the ads' code came from this chat (Create looked by the number)
                        // no MerchantReach.Welcome here: the «✅» below is the welcome, and a second message 4 s later made the assistant skip
                        // the customer's next message (WhatsAppBot.Reply sees something newer than it and stops)
                        WaTrace.Add(c, s.Id, line, chatKey, null, null, "signup", "اتعمل حساب جديد من الواتساب: " + o.Slug);
                        say = "✅ *حسابك اتعمل وتجربتك المجانية بدأت!*\n" +
                              "• المتجر: " + o.Name + "\n" +
                              "• لينك الشات بتاعك: https://sellybot.online/?store=" + o.Slug + "\n" +
                              "• ادخل من هنا: " + Login + "\n  بالإيميل *" + o.Email + "* والباسورد اللي لسه كاتبه.\n" +
                              "• أيام التجربة بتبدأ تتعد " + FreeTrial.ClockWords + ".\n\n" +   // FreeTrial.Clock
                              "أول حاجة: ضيف بيانات متجرك (المنتجات والأسعار والشحن والاستبدال) عشان المساعد يرد على زباينك صح.\n" +
                              "ولو حابب امسح رسالة الباسورد من عندك. وأي سؤال اكتبهولي هنا 👋\n\n" + TrialCalls.Line;   // «ظبطهولي» (TrialCalls.cs)
                    }
                }
            }
            Send(s.Id, chatKey, chat, line, say, "sb-signup-" + o.Id + "-" + o.Step + "-" + DateTime.UtcNow.Ticks);
            return true;
        }

        // the step moves on only once (two quick messages: the second one is the next step's answer)
        static bool Step(SqlConnection c, Open o, int next, string col, string value, string suggest)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.WaSignups SET Step=@n, " + col + "=@v, Suggest=ISNULL(@g, Suggest), At=SYSUTCDATETIME() WHERE Id=@i AND Step=@st",
                "@n", next, "@v", value, "@g", (object)suggest ?? DBNull.Value, "@i", o.Id, "@st", o.Step)) return cmd.ExecuteNonQuery() > 0;
        }

        static void Done(SqlConnection c, int id, int? store)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.WaSignups SET DoneAt=SYSUTCDATETIME(), NewStoreId=@n WHERE Id=@i", "@n", (object)store ?? DBNull.Value, "@i", id)) cmd.ExecuteNonQuery();
        }

        // up to 3 free store ids close to `wanted` (the same as the site's sign-up form)
        static List<string> Free(SqlConnection c, string wanted)
        {
            var list = new List<string>();
            foreach (var x in new[] { wanted, wanted + "-store", wanted + "-shop", wanted + "1", wanted + "-eg", wanted + "2" })
            {
                if (list.Count == 3) break;
                if (x.Length <= 30 && Web.SlugRx.IsMatch(x) && !Web.Reserved(x) && x != SiteBot.Slug && Db.StoreBySlug(c, x) == null) list.Add(x);
            }
            return list;
        }

        // our message: kept in the chat (the assistant reads it next time), then sent from the number it came to, in the background
        internal static void Send(int storeId, string chatKey, string chat, int line, string text, string idem)
        {
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try
                {
                    string token, from;
                    using (var c = Db.Open())
                    {
                        var s = Db.StoreById(c, storeId); if (s == null) return;
                        token = WaAccount.Token(c, s); from = WaLines.InstanceOf(c, s, line);
                    }
                    await Say(token, from, chat, storeId, chatKey, line, text, idem);
                }
                catch (Exception ex) { Log.Error(ex); }
            });
        }

        internal static async Task Say(string token, string from, string chat, int storeId, string chatKey, int line, string text, string idem)
        {
            if (token == null || string.IsNullOrEmpty(from)) { WaTrace.Add(storeId, line, chatKey, "no_line", "سؤال إنشاء الحساب ماتبعتش: الرقم مش جاهز"); return; }
            long? mine;
            using (var c = Db.Open()) { text = BotWord.ForStore(c, storeId, text); mine = WhatsAppBot.Save(c, storeId, chatKey, false, text, null, null, line); }   // Sellybot's own: «المساعد (البوت)» (BotWord.cs)
            try { await Wapilot.Send(token, from, chat, text, idem); }
            catch (WaException ex)
            {
                using (var c = Db.Open()) if (mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                WaTrace.Add(storeId, line, chatKey, "send_failed", ex.Message);
            }
        }
    }
}
