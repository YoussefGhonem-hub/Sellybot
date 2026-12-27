// «📞 تجارب محتاجة مكالمة» (the user, 2026-12-07). The ads person found that people sign up and start «المجانية», nobody helps them
// set it up, and they leave. The user chose «Message + list»:
//   - the trial's first message gets one more line (Line): PlanTell.TrialStarted («ابدأ المجانية» from «باقتي»), the phone app's
//     welcome whose trial already runs (MerchantReach.WelcomeBody, added by code after the admin's own text unless it already says
//     «ظبطهولي»), and the «✅ حسابك اتعمل» of a sign-up on Sellybot's WhatsApp (WaSignup.cs).
//   - «ظبطهولي» (and its close spellings, Asks) from a merchant's number to Sellybot's own WhatsApp: answered here at once, before
//     سيلّي, with the one step he can do meanwhile (Step); the store is marked (dbo.TrialCalls.AskedAt) and the admin hears of it:
//     the admin app's event "setup" (AdminApp.Since: the notification, Apple's push, the 🔔) and the menu's count. Once per store a
//     day: another «ظبطهولي» within 24 hours gets a short «طلبك وصلنا» (at most every 30 minutes) and no new alert. A number with no
//     account on Sellybot: nothing here, سيلّي answers as it always did.
//   - the admin's list (superadmin.ashx trial-calls / trial-call; admin-calls.js; the app's merchants/calls_screen.dart): everyone
//     who asked and wasn't called yet, first, then the trials of the last 72 hours with no channel linked (the funnel's channel,
//     Funnel.ChannelSql). «✓ اتكلمت معاه» moves a row to «اتكلّموا» with the admin's name and time, with an optional note.
//     10 a page from the server, ?page=&f=&q=. Test and demo accounts are left out as in the funnel (Funnel.NotTestSql).
// dbo.TrialCalls cascades from dbo.Stores: a deleted store takes its row with it (StoreWipe needs nothing).
// The file the team prepares from (the user, 2026-12-12: «يجهزله ملف pdf فيه كل المنتجات… او علشان علّم المساعد… ونقوله انت ممكن
// تستعين بـ Claude او ChatGPT»): a new «ظبطهولي» is asked «عايزنا نظبطلك إيه؟ 1️⃣ «متجري» 2️⃣ المساعد (البوت) بس» (Question;
// dbo.TrialCalls.Want = 'ask', AskChat = the chat it came from). Step() only when the account is locked; an account «متجري» isn't
// open to (Shops.Visible) skips the question and gets the assistant's guide at once (Want = 'bot'). The answer (Choice, right after
// Intercept, within AskHours, from that chat; OwnerFiles' own 1 / 2 for a file waiting goes first): «1» / «متجري» → Want 'shop',
// «2» / «المساعد» / «البوت» → 'bot', then two messages: what the file must hold (ShopGuide / BotGuide, ShopOwner.Steps' «لازم»
// marked) and a ready prompt to paste into Claude / ChatGPT (ShopPrompt / BotPrompt). Anything else goes to سيلّي, told the question
// is open (NoteFor). A file on Sellybot's WhatsApp within WantDays of the choice goes where he chose without OwnerFiles' 1 / 2 (WantOf).
// The admin's card shows the choice («عايز: 🛍️ متجري» / «🤖 المساعد (البوت)»).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class TrialCalls
    {
        // the line at the end of the trial's first message (WhatsApp only: the phone app's notification can't be answered)
        public const string Line = "🤝 *تحب نظبطهولك سوا في 5 دقايق؟* رد هنا بكلمة «ظبطهولي» وحد من فريقنا هيكلمك.";
        public const int Hours = 72;          // a trial this new with no channel is on the list
        const int AskHours = 24;              // one alert per store a day
        const int PerPage = 10;
        const int CallFrom = 10, CallTo = 24; // Cairo hours the team calls in (the user, 2026-12-07: 10 الصبح لـ 12 بالليل): outside them «خلال ساعة» isn't promised
        const string Site = "https://sellybot.online/";

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"
IF OBJECT_ID('dbo.TrialCalls') IS NULL
  CREATE TABLE dbo.TrialCalls(StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    AskedAt DATETIME2 NULL, Asks INT NOT NULL DEFAULT 0, AskPhone NVARCHAR(20) NULL,
    DoneAt DATETIME2 NULL, DoneBy NVARCHAR(50) NULL, Note NVARCHAR(500) NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_TrialCalls_Asked')
  CREATE INDEX IX_TrialCalls_Asked ON dbo.TrialCalls(AskedAt);
IF COL_LENGTH('dbo.TrialCalls', 'Want') IS NULL ALTER TABLE dbo.TrialCalls ADD Want NVARCHAR(10) NULL, WantAt DATETIME2 NULL;
IF COL_LENGTH('dbo.TrialCalls', 'AskChat') IS NULL ALTER TABLE dbo.TrialCalls ADD AskChat NVARCHAR(100) NULL;", c)) cmd.ExecuteNonQuery();
        }

        // the trial's message carries the line already (an admin who wrote «ظبطهولي» into the welcome himself)
        public static bool Mentions(string text) { return Asks(text) || Norm(text).Contains("ظبطهولي"); }

        // ---------- «ظبطهولي» ----------
        // the words that may come around it: «عايز حد يظبطهولي»، «ظبطهولي لو سمحت 🙏»، «اه ظبطها لي». Anything else (a «مش», a question
        // with other words) is not this, and سيلّي answers it.
        static readonly HashSet<string> Around = new HashSet<string>(("عايز عاوز عايزه عاوزه عايزين عاوزين محتاج محتاجه محتاجين ممكن ياريت يا ريت لو سمحت سمحتو سمحتم " +
            "من فضلك فضلكم بليز please pls plz اه ايوه ايوا اكيد تمام ماشي نعم يس yes ok okay اوك حد فريقكم فريقك الفريق باشا فندم جماعه سوا سوي " +
            "معايا في 5 خمس دقايق دقائق شكرا ينفع والنبي بالله عليك انا بقي دلوقتي بسرعه الحساب حسابي المتجر متجري المساعد البوت الواتساب الربط كله كلها " +
            "و ده دا هو هي ليا تاني كمان مره").Split(' '));
        static readonly Regex Word = new Regex("^[اينت]?ظبط(و?(ه|ها)?و?)(لي+|ليا|لنا)$");

        static string Norm(string s)
        {
            s = Regex.Replace((s ?? "").ToLowerInvariant(), "[ً-ٰٟـ]", "");   // the marks and the stretching «ـ»
            s = s.Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ٱ', 'ا').Replace('ى', 'ي').Replace('ة', 'ه').Replace('ض', 'ظ');
            return Regex.Replace(s, @"[^\p{L}\p{N}]+", " ").Trim();
        }

        // «ظبطهولي», «ظبطهولى», «ظبطها لي», «عايز حد يظبطهولي», «ضبطهولي 🙏», «ظ ب ط ه و ل ي»
        public static bool Asks(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 120) return false;
            var left = Norm(text).Split(' ').Where(w => w.Length > 0 && !Around.Contains(w)).ToList();
            return left.Count > 0 && left.Count <= 8 && Word.IsMatch(string.Concat(left));
        }

        // WhatsAppBot.Handle, on Sellybot's own number, before سيلّي: true = answered here
        public static bool Intercept(SqlConnection c, StoreInfo s, string chatKey, string chat, string text, int line, long rowId)
        {
            if (s == null || s.Slug != SiteBot.Slug || !Asks(text)) return false;
            var phone = WaChat.Digits(chatKey);
            if (phone != null)
            {
                var stores = OwnerFiles.StoresOf(c, s.Id, phone);
                if (stores.Count == 0) return false;   // not a merchant: سيلّي answers
                Handle(c, s, chatKey, chat, line, phone, stores, text);
                return true;
            }
            if (!chatKey.EndsWith("@lid", StringComparison.OrdinalIgnoreCase)) return false;
            // WhatsApp hides the number: asked of it in the background; no account on it → سيلّي answers as it would have
            int siteId = s.Id; bool botOn = s.WaEnabled;
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try
                {
                    var p = await WaTicket.PhoneOf(siteId, chatKey, line);
                    using (var c2 = Db.Open())
                    {
                        var site = Db.StoreById(c2, siteId);
                        var stores = p == null || site == null ? new List<StoreInfo>() : OwnerFiles.StoresOf(c2, siteId, p);
                        if (stores.Count > 0) { Handle(c2, site, chatKey, chat, line, p, stores, text); return; }
                        if (!botOn) { WaTrace.Add(c2, siteId, line, chatKey, "text", text, "bot_off", "المساعد مقفول على الواتساب في المتجر ده"); return; }
                        WaTrace.Add(c2, siteId, line, chatKey, "text", text, "in", "«ظبطهولي» من رقم مخفي مالوش حساب: سيلّي يرد");
                    }
                    await WhatsAppBot.Reply(siteId, chatKey, chat, rowId, line, ct);
                }
                catch (Exception ex) { Log.Error(ex); }
            });
            return true;
        }

        static void Handle(SqlConnection c, StoreInfo site, string chatKey, string chat, int line, string phone, List<StoreInfo> stores, string text)
        {
            var st = stores[0];   // the newest account on the number (StoresOf: newest first)
            var now = DateTime.UtcNow;
            // a new ask: the first, a day after the last one, or after the team marked the last one handled
            int fresh; string want;
            // a new ask starts a new «عايزنا نظبطلك إيه؟» (Want back to NULL until it is really sent, below)
            using (var cmd = Db.Cmd(c, @"
MERGE dbo.TrialCalls WITH (HOLDLOCK) AS t USING (SELECT @s AS StoreId) AS x ON t.StoreId = x.StoreId
WHEN MATCHED AND (t.AskedAt IS NULL OR t.AskedAt <= DATEADD(HOUR, -@h, @now) OR (t.DoneAt IS NOT NULL AND t.DoneAt >= t.AskedAt)) THEN
  UPDATE SET AskedAt = @now, Asks = t.Asks + 1, AskPhone = @p, AskChat = @k, DoneAt = NULL, DoneBy = NULL, Want = NULL, WantAt = NULL, UpdatedAt = @now
WHEN NOT MATCHED THEN INSERT (StoreId, AskedAt, Asks, AskPhone, AskChat, UpdatedAt) VALUES (@s, @now, 1, @p, @k, @now);
DECLARE @n INT = @@ROWCOUNT;
SELECT @n, (SELECT Want FROM dbo.TrialCalls WHERE StoreId = @s);", "@s", st.Id, "@now", now, "@h", AskHours, "@p", (object)phone ?? DBNull.Value, "@k", Cut(chatKey, 100)))
            using (var r = cmd.ExecuteReader()) { r.Read(); fresh = Convert.ToInt32(r[0]); want = r[1] as string; }
            WaTrace.Add(c, site.Id, line, chatKey, "text", text, "sb_setup", fresh > 0 ? "طلب «ظبطهولي» لحساب " + st.Slug + ": الإدارة اتبلّغت" : "«ظبطهولي» تاني في نفس اليوم لحساب " + st.Slug + ": من غير تنبيه جديد");
            // the team is answering this chat by hand (SellyChat): the request is marked and the admin told, the reply is theirs
            if (WhatsAppBot.OwnerPaused(c, site.Id, chatKey, line)) return;
            string say, prompt = null;
            if (fresh > 0)
            {
                // «متجري» open to this account: which of the two he wants; otherwise the assistant's file at once
                bool shop = Shops.Visible(c, st);
                say = "تمام 🙌 حد من فريقنا هيكلمك على الرقم ده " + When() + (stores.Count > 1 ? " (لحساب «" + (st.Name ?? "").Trim() + "»)" : "") +
                      (Billing.Locked(c, st) ? "، ولو حابب تبدأ لوحدك: " + Step(c, st) : ".") + "\n\n" + (shop ? Question : BotGuide(false));
                if (!shop) prompt = BotPrompt;
                using (var cmd = Db.Cmd(c, "UPDATE dbo.TrialCalls SET Want = @w, WantAt = @wa WHERE StoreId = @s", "@s", st.Id, "@w", shop ? "ask" : "bot", "@wa", shop ? (object)DBNull.Value : now))
                    cmd.ExecuteNonQuery();
            }
            else if (Web.Allow("wa-setup-again:" + st.Id, 1, TimeSpan.FromMinutes(30)))
                say = "طلبك وصلنا ✅ حد من فريقنا هيكلمك على الرقم ده " + When() + "، مش محتاج تبعته تاني 🙏" +
                      (want == "ask" ? "\nولسه مستني ردك: اكتب 1 لـ«متجري» أو 2 للمساعد (البوت) بس." : "");
            else return;
            Send(site.Id, chatKey, chat, line, say, prompt, "sb-setup-" + st.Id + "-" + now.Ticks);
        }

        static string Cut(string s, int n) { s = s ?? ""; return s.Length > n ? s.Substring(0, n) : s; }

        // the message, then (when there is one) the ready prompt right after it, in that order
        static void Send(int siteId, string chatKey, string chat, int line, string text, string then, string idem)
        {
            if (then == null) { WaSignup.Send(siteId, chatKey, chat, line, text, idem); return; }
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try
                {
                    string token, from;
                    using (var c = Db.Open())
                    {
                        var s = Db.StoreById(c, siteId); if (s == null) return;
                        token = WaAccount.Token(c, s); from = WaLines.InstanceOf(c, s, line);
                    }
                    await WaSignup.Say(token, from, chat, siteId, chatKey, line, text, idem);
                    await Task.Delay(TimeSpan.FromSeconds(1.5), ct);   // the prompt never comes before the guide
                    await WaSignup.Say(token, from, chat, siteId, chatKey, line, then, idem + "-prompt");
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Log.Error(ex); }
            });
        }

        // ---------- «عايزنا نظبطلك إيه؟» and the file the team prepares from ----------
        public const int WantDays = 7;   // a file sent this long after the choice goes where he chose (OwnerFiles)
        const string Question = "وعشان نجهّزلك كل حاجة قبل المكالمة، عايزنا نظبطلك إيه؟\n" +
            "1️⃣ «متجري»: متجر أونلاين باسمك بمنتجاتك وأسعارك\n" +
            "2️⃣ المساعد (البوت) بس، يرد على زباينك على الواتساب والصفحة\n" +
            "اكتب 1 أو 2";
        const string Ai = "\n\n💡 ممكن تستعين بـ Claude أو ChatGPT يعملك الملف ده: ابعتله صور منتجاتك أو أسعارك وانسخله الرسالة اللي جاية";

        // «1»: what «متجري» needs (ShopOwner.Steps' must = «لازم») and what a customer asks about each product
        public const string ShopGuide = "تمام 👌 هنجهّزلك «متجري» 🛍️\n" +
            "جهّز ملف PDF (أو Excel أو Word) وابعته هنا، وحد من فريق Sellybot هيجهّزلك متجرك منه.\n\n" +
            "*المنتجات (كل اللي بتبيعه):*\n" +
            "• اسم المنتج وسعره وصورته (لازم، ومنتج واحد على الأقل)\n" +
            "• السعر القديم لو عليه خصم\n" +
            "• المقاسات والألوان أو الاختيارات\n" +
            "• وصف قصير، والكمية المتاحة، والقسم بتاعه\n" +
            "📸 الصور جوه الملف، أو ابعتها هنا صور\n\n" +
            "*عن متجرك:*\n" +
            "• اسم متجرك ونوع نشاطك (لازم)\n" +
            "• سعر الشحن لكل محافظة وأيام التوصيل (لازم)\n" +
            "• الاسترجاع والاستبدال: كام يوم وشروطه (لازم)\n" +
            "• رقم موبايل أو واتساب للتواصل (لازم)\n" +
            "• طرق الدفع اللي بتقبلها\n\n" +
            "*اختياري:* اللوجو، صفحة الفيسبوك أو الإنستجرام، عنوانك\n\n" +
            "والمساعد (البوت) هيتعلّم من نفس الملف ويرد على زباينك." + Ai;

        // «2»: one file with everything the assistant answers from. intro = the answer to «2»; else it follows «حد من فريقنا هيكلمك»
        static string BotGuide(bool intro)
        {
            return (intro ? "تمام 👌 هنجهّزلك المساعد (البوت) 🤖\n" : "وعشان نجهّزلك المساعد (البوت) 🤖 قبل المكالمة:\n") +
                "جهّز ملف واحد (PDF أو Word أو Excel) فيه كل اللي المساعد محتاج يعرفه، وابعته هنا، وحد من فريق Sellybot هيجهّزلك المساعد منه.\n\n" +
                "*حط فيه:*\n" +
                "• منتجاتك أو خدماتك بأسعارها، والمقاسات والألوان، والمتاح منها\n" +
                "• مصاريف الشحن لكل محافظة ووقت التوصيل\n" +
                "• طرق الدفع\n" +
                "• الاسترجاع والاستبدال\n" +
                "• مواعيد الشغل، والفروع أو العنوان، وأرقام التواصل\n" +
                "• العروض اللي شغالة دلوقتي\n" +
                "• الزبون يطلب إزاي\n" +
                "• أكتر الأسئلة اللي زباينك بيسألوها، ورد كل سؤال" + Ai;
        }

        // the second message: only the prompt, so a long press copies it whole
        public const string ShopPrompt = "عايزك تساعدني أعمل ملف لمتجري الأونلاين على Sellybot. هبعتلك صور منتجاتي وأسعاري ومعلومات عن شغلي.\n" +
            "اعمل منهم ملف PDF أو Word بالعربي، بعناوين واضحة، فيه:\n" +
            "1. المنتجات: لكل منتج الاسم، السعر، السعر القديم لو عليه خصم، المقاسات والألوان أو الاختيارات، وصف قصير، الكمية المتاحة، والقسم. ولو تقدر حط صورة كل منتج جنبه من صوري أنا بس.\n" +
            "2. اسم المتجر ونوع النشاط.\n" +
            "3. سعر الشحن لكل محافظة وعدد أيام التوصيل.\n" +
            "4. طرق الدفع.\n" +
            "5. سياسة الاسترجاع والاستبدال (كام يوم وشروطها).\n" +
            "6. رقم الموبايل أو الواتساب للتواصل.\n" +
            "7. لو موجودين: اللوجو، صفحة الفيسبوك أو الإنستجرام، والعنوان.\n" +
            "ماتخترعش أي سعر أو معلومة: أي حاجة ناقصة اسألني عليها الأول، وبعد ما أرد اعمل الملف.";
        public const string BotPrompt = "عايزك تساعدني أعمل ملف واحد فيه كل المعلومات اللي المساعد (البوت) بتاع متجري على Sellybot محتاج يعرفها عشان يرد على زباين متجري. هبعتلك أسعاري وصور منتجاتي ومعلومات عن شغلي.\n" +
            "اعمل منهم ملف PDF أو Word بالعربي، بعناوين واضحة، فيه:\n" +
            "1. المنتجات أو الخدمات بأسعارها، والمقاسات والألوان، والمتاح منها.\n" +
            "2. مصاريف الشحن لكل محافظة ووقت التوصيل.\n" +
            "3. طرق الدفع.\n" +
            "4. الاسترجاع والاستبدال.\n" +
            "5. مواعيد الشغل، والفروع أو العنوان، وأرقام التواصل.\n" +
            "6. العروض اللي شغالة دلوقتي.\n" +
            "7. الزبون يطلب إزاي، خطوة بخطوة.\n" +
            "8. أكتر الأسئلة اللي الزباين بتسألها، وتحت كل سؤال الرد عليه.\n" +
            "ماتخترعش أي سعر أو معلومة: أي حاجة ناقصة اسألني عليها الأول، وبعد ما أرد اعمل الملف.";

        // his answer: "shop" / "bot", null = not an answer (a question, anything else: سيلّي answers it)
        static readonly HashSet<string> Filler = new HashSet<string>(("عايز عاوز عايزه عاوزه عايزين عاوزين اه ايوه ايوا تمام ماشي اوك ok okay yes يس اكيد طيب طب " +
            "يا ياريت ريت لو سمحت من فضلك please pls plz شكرا انا رقم الرقم اختار اخترت هختار الخيار خيار بس ده دا هو").Split(' '));
        static readonly HashSet<string> ShopWords = new HashSet<string>(("1|متجر|متجري|المتجر|متجر اونلاين|1 متجري|1 متجر|الاول|اول|الاتنين|الاثنين|الاتنين مع بعض").Split('|'));
        static readonly HashSet<string> BotWords = new HashSet<string>(("2|المساعد|مساعد|البوت|بوت|المساعد البوت|علم مساعدك|علم المساعد|2 المساعد|2 البوت|2 المساعد البوت|التاني|الثاني|تاني").Split('|'));
        static readonly Regex QuestionRx = new Regex(@"(ايه|إيه|اية|إية|ازاي|إزاي|فين|ليه|يعني|هل|امتى|إمتى|مين|كام|\?|؟)", RegexOptions.IgnoreCase);
        internal static string Pick(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 60 || QuestionRx.IsMatch(text)) return null;
            var words = Norm(text.Replace('١', '1').Replace('٢', '2')).Split(' ').Where(w => w.Length > 0 && !Filler.Contains(w)).ToList();
            if (words.Count == 0 || words.Count > 4) return null;
            var t = string.Join(" ", words);
            return ShopWords.Contains(t) ? "shop" : BotWords.Contains(t) ? "bot" : null;
        }

        // WhatsAppBot.Handle, right after Intercept: «1» / «2» to «عايزنا نظبطلك إيه؟», from the chat it was asked in. true = answered here
        public static bool Choice(SqlConnection c, StoreInfo s, string chatKey, string chat, string text, int line)
        {
            if (s == null || s.Slug != SiteBot.Slug) return false;
            var want = Pick(text);
            if (want == null) return false;
            int storeId;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 StoreId FROM dbo.TrialCalls WHERE AskChat = @k AND Want = 'ask' AND AskedAt > DATEADD(HOUR, -@h, SYSUTCDATETIME()) ORDER BY AskedAt DESC",
                "@k", Cut(chatKey, 100), "@h", AskHours))
            {
                var v = cmd.ExecuteScalar(); if (!(v is int)) return false; storeId = (int)v;
            }
            if (WhatsAppBot.OwnerPaused(c, s.Id, chatKey, line)) return false;   // the team is answering this chat by hand
            var now = DateTime.UtcNow; int n;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.TrialCalls SET Want = @w, WantAt = @now, UpdatedAt = @now WHERE StoreId = @s AND Want = 'ask'", "@w", want, "@now", now, "@s", storeId))
                n = cmd.ExecuteNonQuery();
            if (n == 0) return true;   // the same answer delivered twice: the first took it
            WaTrace.Add(c, s.Id, line, chatKey, "text", text, "sb_setup", "رد على «عايزنا نظبطلك إيه؟»: " + (want == "shop" ? "«متجري»" : "المساعد (البوت) بس") + "، فاتبعتله إزاي يجهّز الملف");
            Send(s.Id, chatKey, chat, line, want == "shop" ? ShopGuide : BotGuide(true), want == "shop" ? ShopPrompt : BotPrompt, "sb-setup-want-" + storeId + "-" + now.Ticks);
            return true;
        }

        // OwnerFiles: his answer in the last WantDays ("shop" | "bot"), so his file goes there without its own 1 / 2; null = none
        public static string WantOf(SqlConnection c, int storeId)
        {
            try
            {
                using (var cmd = Db.Cmd(c, "SELECT Want FROM dbo.TrialCalls WHERE StoreId = @s AND Want IN ('shop', 'bot') AND WantAt > DATEADD(DAY, -@d, SYSUTCDATETIME())", "@s", storeId, "@d", WantDays))
                    return cmd.ExecuteScalar() as string;
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // «خلال ساعة» in the hours the team calls; at night, when they start
        static string When()
        {
            int h = Carriers.Cairo(DateTime.UtcNow).Hour;
            return h >= CallFrom && h < CallTo ? "خلال ساعة" : h < CallFrom ? "النهارده من الساعة " + CallFrom + " الصبح" : "بكرة الصبح من الساعة " + CallFrom;
        }

        // the one thing he can do now, by where his account stands
        static string Step(SqlConnection c, StoreInfo s)
        {
            bool data, linked;
            using (var cmd = Db.Cmd(c, "SELECT CASE WHEN " + Funnel.DataSql + " THEN 1 ELSE 0 END, CASE WHEN " + Funnel.ChannelSql + " THEN 1 ELSE 0 END FROM dbo.Stores s WHERE s.Id = @s",
                "@s", s.Id, "@fb", MetaApp.Fb, "@ig", MetaApp.Ig))
            using (var r = cmd.ExecuteReader()) { r.Read(); data = Convert.ToInt32(r[0]) == 1; linked = Convert.ToInt32(r[1]) == 1; }
            if (Billing.Locked(c, s))
                return !s.TrialAt.HasValue && !s.PlanId.HasValue
                    ? "ادخل «💎 باقتي» واختار «المجانية» عشان تجربتك تبدأ:\n" + Site + "dashboard.html#plan"
                    : "اختار باقة من «💎 باقتي» عشان المساعد يرجع يرد:\n" + Site + "dashboard.html#plan";
            if (!data) return "ابعتلي هنا ملف أسعارك أو منتجاتك (Excel أو PDF أو Word) وهيتضاف لمساعدك على طول.";
            if (!linked) return "اربط رقم واتساب متجرك أو صفحتك من «🔗 ربط بحساباتك»:\n" + Site + "dashboard.html#wa";
            return "جرّب مساعدك بنفسك واسأله زي ما زبونك هيسأل:\n" + Site + "?store=" + Uri.EscapeDataString(s.Slug ?? "");
        }

        // for سيلّي (MerchantState): he asked and nobody called yet
        public static string NoteFor(SqlConnection c, StoreInfo s)
        {
            try
            {
                DateTime? asked = null, wantAt = null; bool open = false; string want = null;
                using (var cmd = Db.Cmd(c, "SELECT AskedAt, CASE WHEN AskedAt IS NOT NULL AND (DoneAt IS NULL OR DoneAt < AskedAt) THEN 1 ELSE 0 END, Want, WantAt FROM dbo.TrialCalls WHERE StoreId=@s", "@s", s.Id))
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return "";
                    if (!r.IsDBNull(0)) asked = DateTime.SpecifyKind(r.GetDateTime(0), DateTimeKind.Utc);
                    open = Convert.ToInt32(r[1]) == 1; want = r[2] as string;
                    if (!r.IsDBNull(3)) wantAt = DateTime.SpecifyKind(r.GetDateTime(3), DateTimeKind.Utc);
                }
                var t = new System.Text.StringBuilder();
                if (open)
                    t.Append("  - 📞 طلب «ظبطهولي» (حد من الفريق يكلّمه ويظبطله الحساب) ").Append(ShopRent.When(asked.Value))
                     .Append(" ولسه محدش كلّمه. لو سأل امتى: الفريق هيكلّمه على رقمه في أقرب وقت في مواعيد الشغل. وساعده في اللي يقدر يعمله لوحده لحد ما يكلّموه.\n");
                if (want == "ask" && asked.HasValue && asked.Value > DateTime.UtcNow.AddHours(-AskHours))
                    t.Append("  - ❓ بعد «ظبطهولي» السيستم سأله «عايزنا نظبطلك إيه؟»: 1 «متجري» (متجر أونلاين باسمه بمنتجاته وأسعاره، والمساعد (البوت) بيتعلّم منه برضه) ")
                     .Append("ولا 2 المساعد (البوت) بس (يرد على زباينه على الواتساب والصفحة)، ولسه ماردّش. لو رسالته مش 1 ولا 2: رد عليها باختصار، وفي آخر ردك قوله يكتب 1 أو 2. ")
                     .Append("ماتكتبش شرح الملف بنفسك: السيستم بيبعتله اللي يحطه في الملف أول ما يختار.\n");
                else if ((want == "shop" || want == "bot") && wantAt.HasValue && wantAt.Value > DateTime.UtcNow.AddDays(-WantDays))
                    t.Append("  - 📄 في «ظبطهولي» اختار ").Append(want == "shop" ? "«متجري»" : "المساعد (البوت) بس").Append(" ").Append(ShopRent.When(wantAt.Value))
                     .Append("، واتبعتله يجهّز ملف واحد (PDF أو Excel أو Word) ")
                     .Append(want == "shop" ? "فيه كل منتجاته بأسعارها وصورها وتفاصيلها (المقاسات والألوان والكمية والقسم)، واسم متجره ونوع نشاطه، والشحن لكل محافظة وأيامه، والاسترجاع، ورقم التواصل، وطرق الدفع"
                                           : "فيه منتجاته أو خدماته بأسعارها، والشحن لكل محافظة، والدفع، والاسترجاع، والمواعيد والعنوان وأرقام التواصل، والعروض، وإزاي الزبون يطلب، وأكتر الأسئلة وردودها")
                     .Append("، ويبعته هنا عشان حد من فريق Sellybot يجهّزله ").Append(want == "shop" ? "متجره" : "المساعد").Append(" منه، وإنه ممكن يستعين بـ Claude أو ChatGPT يعمله الملف (اتبعتله رسالة جاهزة ينسخها). ")
                     .Append("لو سأل عنه فكّره بده باختصار. ولما يبعت الملف هنا السيستم بيضيفه على اختياره ده على طول من غير ما يسأله 1 ولا 2.\n");
                return t.ToString();
            }
            catch (Exception ex) { Log.Error(ex); return ""; }
        }

        // ---------- the admin's list ----------
        // s = dbo.Stores, t = dbo.TrialCalls (LEFT JOIN); @since = 72 hours ago, @fb / @ig = Funnel.ChannelSql's
        const string AskedSql = "(t.AskedAt IS NOT NULL AND (t.DoneAt IS NULL OR t.DoneAt < t.AskedAt))";
        const string DoneSql = "(t.DoneAt IS NOT NULL AND (t.AskedAt IS NULL OR t.AskedAt <= t.DoneAt))";
        static readonly string FreshSql = "(s.TrialAt > @since AND s.PlanId IS NULL AND s.Status = 'active' AND t.DoneAt IS NULL AND NOT " + Funnel.ChannelSql + ")";
        static readonly string WaitSql = "(" + AskedSql + " OR " + FreshSql + ")";
        static readonly string BaseSql = "s.IsAdmin = 0 AND s.ParentId IS NULL AND " + Funnel.NotTestSql;
        static readonly string[] Kinds = { "wait", "asked", "done" };
        static object[] Args(DateTime now) { return new object[] { "@since", now.AddHours(-Hours), "@fb", MetaApp.Fb, "@ig", MetaApp.Ig }; }

        // the menu's and the app's counts (AdminApp.Now, every few seconds while an app is open): waiting, asked and waiting, the last ask
        public static void Counts(SqlConnection c, out int waiting, out int asked, out long lastAsk)
        {
            using (var cmd = Db.Cmd(c, "SELECT (SELECT COUNT(*) FROM dbo.Stores s LEFT JOIN dbo.TrialCalls t ON t.StoreId = s.Id WHERE " + BaseSql + " AND " + WaitSql + @"),
  (SELECT COUNT(*) FROM dbo.TrialCalls t JOIN dbo.Stores s ON s.Id = t.StoreId WHERE " + BaseSql + " AND " + AskedSql + @"),
  (SELECT MAX(t.AskedAt) FROM dbo.TrialCalls t JOIN dbo.Stores s ON s.Id = t.StoreId WHERE " + BaseSql + ")", Args(DateTime.UtcNow)))
            using (var r = cmd.ExecuteReader())
            {
                r.Read(); waiting = r.GetInt32(0); asked = r.GetInt32(1); lastAsk = r.IsDBNull(2) ? 0 : r.GetDateTime(2).Ticks;
            }
        }

        // the asks after `ticks` (AdminApp.Since's events), oldest first: store id, name, phone, asked at
        public static List<object[]> AsksAfter(SqlConnection c, long ticks, int top, DateTime? from = null)
        {
            var l = new List<object[]>();
            var cmd = Db.Cmd(c, "SELECT TOP (@n) s.Id, s.Name, s.OwnerPhone, t.AskedAt, t.Asks, CASE WHEN " + DoneSql + " THEN 1 ELSE 0 END AS Done FROM dbo.TrialCalls t JOIN dbo.Stores s ON s.Id = t.StoreId WHERE " +
                BaseSql + " AND t.AskedAt > @k ORDER BY t.AskedAt" + (from.HasValue ? " DESC" : ""), "@n", top);
            cmd.Parameters.Add("@k", System.Data.SqlDbType.DateTime2).Value = from ?? (ticks > 0 ? new DateTime(ticks) : new DateTime(2000, 1, 1));
            using (cmd)
            using (var r = cmd.ExecuteReader())
                while (r.Read()) l.Add(new object[] { r.GetInt32(0), r["Name"] as string ?? "", r["OwnerPhone"] as string ?? "", DateTime.SpecifyKind(r.GetDateTime(3), DateTimeKind.Utc), r.GetInt32(4), r.GetInt32(5) == 1 });
            return l;
        }

        // GET trial-calls&f=wait|asked|done&q=&page=  (brief=1: the counts only; ids=1: every store in this filter and search, on every
        // page, for «علّم على الكل»: "all" = every one (for «✓ اتكلمت معاهم»), "ids" = the ones with the owner's number (for «أرقام التجار»
        // with a ready message))
        public static Dictionary<string, object> Page(SqlConnection c, string f, string q, int page, bool brief = false, bool allIds = false)
        {
            int waiting, asked; long last; Counts(c, out waiting, out asked, out last);
            if (brief) return new Dictionary<string, object> { { "waiting", waiting }, { "asked", asked } };
            if (!Kinds.Contains(f)) f = "wait";
            var now = DateTime.UtcNow;
            q = (q ?? "").Trim(); if (q.Length > 80) q = q.Substring(0, 80);
            string like = "%" + q.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
            string digits = new string((ShopJson.Digits(q) ?? "").Where(ch => ch >= '0' && ch <= '9').ToArray());
            if (digits.StartsWith("0")) digits = digits.Substring(1);   // 0100… finds 20100…
            string search = q.Length == 0 ? "1=1" : "(s.Name LIKE @q OR s.Slug LIKE @q OR s.OwnerEmail LIKE @q" + (digits.Length >= 4 ? " OR s.OwnerPhone LIKE @d" : "") + ")";
            var args = Args(now).Concat(new object[] { "@q", like, "@d", "%" + digits + "%" }).ToArray();
            string from = " FROM dbo.Stores s LEFT JOIN dbo.TrialCalls t ON t.StoreId = s.Id WHERE " + BaseSql + " AND " + search;
            string which = f == "asked" ? AskedSql : f == "done" ? DoneSql : WaitSql;
            if (allIds)
            {
                var ids = new List<int>(); var every = new List<int>();
                using (var cmd = Db.Cmd(c, "SELECT TOP 3000 s.Id, CASE WHEN ISNULL(s.OwnerPhone, '') <> '' THEN 1 ELSE 0 END" + from + " AND " + which + " ORDER BY s.Id DESC", args))
                using (var r = cmd.ExecuteReader()) while (r.Read()) { every.Add(r.GetInt32(0)); if (r.GetInt32(1) == 1) ids.Add(r.GetInt32(0)); }
                return new Dictionary<string, object> { { "ids", ids }, { "all", every }, { "f", f }, { "q", q } };
            }

            var counts = new Dictionary<string, object>();
            // (SUM can't take WaitSql's EXISTS directly: the flags first, then their sums)
            using (var cmd = Db.Cmd(c, "SELECT SUM(x.w), SUM(x.a), SUM(x.d) FROM (SELECT CASE WHEN " + WaitSql + " THEN 1 ELSE 0 END AS w, CASE WHEN " + AskedSql + " THEN 1 ELSE 0 END AS a, CASE WHEN " + DoneSql + " THEN 1 ELSE 0 END AS d" + from + ") x", args))
            using (var r = cmd.ExecuteReader()) { r.Read(); counts["wait"] = r.IsDBNull(0) ? 0 : r.GetInt32(0); counts["asked"] = r.IsDBNull(1) ? 0 : r.GetInt32(1); counts["done"] = r.IsDBNull(2) ? 0 : r.GetInt32(2); }
            int total = (int)counts[f], pages = Math.Max(1, (total + PerPage - 1) / PerPage);
            page = Math.Max(1, Math.Min(page, pages));   // past the end: the last page

            string order = f == "done" ? "t.DoneAt DESC" : "CASE WHEN " + AskedSql + " THEN 0 ELSE 1 END, CASE WHEN " + AskedSql + " THEN t.AskedAt END DESC, s.TrialAt DESC";
            var rows = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, @"SELECT s.Id, s.Name, s.Slug, s.OwnerEmail, s.OwnerPhone, s.CreatedAt, s.TrialAt, s.PlanName, s.AdIp, CASE WHEN s.AdFbc IS NULL THEN 0 ELSE 1 END AS Fbc,
  CASE WHEN " + Funnel.DataSql + @" THEN 1 ELSE 0 END AS HasData,
  CASE WHEN ISNULL(s.WaNumber, '') <> '' THEN 1 ELSE 0 END AS Wa,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Enabled = 1 AND m.Channel = @fb) THEN 1 ELSE 0 END AS Fb,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Enabled = 1 AND m.Channel = @ig) THEN 1 ELSE 0 END AS Ig,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.TgLinks g WHERE g.StoreId = s.Id AND g.Enabled = 1) THEN 1 ELSE 0 END AS Tg,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.WaSignups w WHERE w.NewStoreId = s.Id) THEN 1 ELSE 0 END AS ViaWa,
  CASE WHEN " + AskedSql + @" THEN 1 ELSE 0 END AS Asked, t.AskedAt, ISNULL(t.Asks, 0) AS Asks, t.DoneAt, t.DoneBy, t.Note, t.Want, t.WantAt" + from + " AND " + which +
                " ORDER BY " + order + ", s.Id DESC OFFSET @o ROWS FETCH NEXT @n ROWS ONLY", args.Concat(new object[] { "@o", (page - 1) * PerPage, "@n", PerPage }).ToArray()))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    string name = r["Name"] as string ?? "", phone = Offers.Norm(r["OwnerPhone"] as string) ?? (r["OwnerPhone"] as string ?? "");
                    bool isAsked = Convert.ToInt32(r["Asked"]) == 1, data = Convert.ToInt32(r["HasData"]) == 1;
                    var created = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc);
                    rows.Add(new Dictionary<string, object> {
                        { "id", r["Id"] }, { "name", name }, { "slug", r["Slug"] as string ?? "" }, { "email", r["OwnerEmail"] as string ?? "" }, { "phone", phone },
                        { "created", Billing.Iso(r["CreatedAt"]) }, { "trialAt", Billing.Iso(r["TrialAt"]) }, { "plan", r["PlanName"] as string ?? "" },
                        { "src", Source(r["AdIp"], Convert.ToInt32(r["Fbc"]) == 1, Convert.ToInt32(r["ViaWa"]) == 1, created) },
                        { "data", data }, { "wa", Convert.ToInt32(r["Wa"]) == 1 }, { "fb", Convert.ToInt32(r["Fb"]) == 1 }, { "ig", Convert.ToInt32(r["Ig"]) == 1 }, { "tg", Convert.ToInt32(r["Tg"]) == 1 },
                        { "asked", isAsked }, { "askedAt", Billing.Iso(r["AskedAt"]) }, { "asks", r["Asks"] },
                        { "doneAt", Billing.Iso(r["DoneAt"]) }, { "doneBy", r["DoneBy"] as string ?? "" }, { "note", r["Note"] as string ?? "" },
                        { "want", Wanted(r["Want"] as string) }, { "wantAt", Billing.Iso(r["WantAt"]) },
                        { "waText", Ready(name, isAsked, data) } });
                }
            return new Dictionary<string, object> {
                { "rows", rows }, { "f", f }, { "q", q }, { "page", page }, { "pages", pages }, { "total", total }, { "perPage", PerPage },
                { "counts", counts }, { "waiting", waiting }, { "asked", asked }, { "hours", Hours } };
        }

        // the card's «عايز: …»: what he answered to «عايزنا نظبطلك إيه؟» ("ask" = not answered yet: nothing shown)
        static string Wanted(string w) { return w == "shop" || w == "bot" ? w : ""; }

        // where the account was made: the funnel's rule (AdIp + AdFbc = a Facebook / Instagram visitor, AdIp alone = the website),
        // then Sellybot's WhatsApp (WaSignups), then the phone app (no AdIp since 30 Nov 2026), or older than the source
        static readonly DateTime SrcSince = new DateTime(2026, 11, 30, 21, 0, 0, DateTimeKind.Utc);
        static string Source(object adIp, bool fbc, bool viaWa, DateTime created)
        {
            if (!(adIp is DBNull) && adIp != null) return fbc ? "fb" : "web";
            if (viaWa) return "wa";
            return created >= SrcSince ? "app" : "old";
        }

        // the ready WhatsApp text the admin starts from («💬 واتساب» from his phone, or «📱 ابعتله من رقم Sellybot»). No emoji: through a wa.me
        // link one arrives as «�» (every «أهلاً 👋» sent to Sellybot's number from our pages did, 2026-12-27)
        static string Ready(string name, bool asked, bool data)
        {
            name = (name ?? "").Trim();
            return asked
                ? "أهلًا يا " + name + "، معاك فريق Sellybot، وصلنا طلبك «ظبطهولي». ينفع نكلّمك دلوقتي 5 دقايق نظبط المساعد سوا؟ ولو مش مناسب قولّي الوقت اللي يناسبك."
                : "أهلًا يا " + name + "، معاك فريق Sellybot. شفنا إنك بدأت تجربتك المجانية، تحب نظبطلك المساعد سوا في 5 دقايق؟ " +
                  (data ? "نربط رقم واتساب متجرك أو صفحتك" : "نضيف منتجاتك وأسعارك ونربط رقم واتساب متجرك") + " وانت معانا على التليفون.";
        }

        // POST trial-call {id, do: done|undo|note, note, f, q, page}: the page again, as it is now.
        // {ids: [..], do: done|undo} (the user, 2026-12-14: «طريقه احدد بيها كله واقول اتكلمت معاهم»): the ticked stores at once, from
        // every page; each keeps its own note.
        public static void Act(SqlConnection c, string admin, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id") ?? 0; var what = Web.Str(b, "do", 10) ?? "";
            object iv;
            if (b.TryGetValue("ids", out iv) && iv is System.Collections.IEnumerable && !(iv is string))
            {
                var ids = new HashSet<int>();
                foreach (var x in (System.Collections.IEnumerable)iv) { int n; if (int.TryParse(Convert.ToString(x, CultureInfo.InvariantCulture), out n) && n > 0) ids.Add(n); }
                if (ids.Count == 0) { Web.Error(res, 400, "nobody", "علّم على تاجر واحد على الأقل."); return; }
                if (ids.Count > 3000) { Web.Error(res, 400, "too_many", "كتير أوي مرة واحدة، خليهم 3000 بالكتير."); return; }
                string set = what == "done" ? "DoneAt = @now, DoneBy = @by" : what == "undo" ? "DoneAt = NULL, DoneBy = NULL" : null;
                if (set == null) { Web.Error(res, 400, "bad_request"); return; }
                string list = string.Join(",", ids.Select(n => n.ToString(CultureInfo.InvariantCulture)));   // numbers only: safe in the text
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.TrialCalls (StoreId) SELECT s.Id FROM dbo.Stores s WHERE s.Id IN (" + list + @") AND NOT EXISTS (SELECT 1 FROM dbo.TrialCalls t WHERE t.StoreId = s.Id);
UPDATE dbo.TrialCalls SET " + set + ", UpdatedAt = @now WHERE StoreId IN (" + list + ");", "@now", DateTime.UtcNow, "@by", (admin ?? "").Length > 50 ? admin.Substring(0, 50) : admin ?? ""))
                    cmd.ExecuteNonQuery();
                Web.Json(res, 200, Page(c, Web.Str(b, "f", 10), Web.Str(b, "q", 80), Web.Int(b, "page") ?? 1));
                return;
            }
            var note = (Web.Str(b, "note", 600) ?? "").Trim();
            if (note.Length > 500) { Web.Error(res, 400, "long_note", "الملاحظة طويلة، خليها 500 حرف بالكتير."); return; }
            if (id <= 0 || Db.StoreById(c, id) == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            bool hasNote = b.ContainsKey("note");
            string sql = what == "done" ? "DoneAt = @now, DoneBy = @by" + (hasNote ? ", Note = NULLIF(@note, '')" : "")
                       : what == "undo" ? "DoneAt = NULL, DoneBy = NULL"
                       : what == "note" ? "Note = NULLIF(@note, '')" : null;
            if (sql == null) { Web.Error(res, 400, "bad_request"); return; }
            using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.TrialCalls WHERE StoreId = @s) INSERT INTO dbo.TrialCalls (StoreId) VALUES (@s);
UPDATE dbo.TrialCalls SET " + sql + ", UpdatedAt = @now WHERE StoreId = @s;", "@s", id, "@now", DateTime.UtcNow, "@by", (admin ?? "").Length > 50 ? admin.Substring(0, 50) : admin ?? "", "@note", note))
                cmd.ExecuteNonQuery();
            Web.Json(res, 200, Page(c, Web.Str(b, "f", 10), Web.Str(b, "q", 80), Web.Int(b, "page") ?? 1));
        }
    }
}
