using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text.RegularExpressions;

namespace RiwaqChat
{
    // «تفاصيل» and nothing else (2026-12-16). A clinic's Page wrote it under a post and سيلّي answered that it knows nothing about that
    // clinic; others got «تفاصيل عن إيه بالظبط؟». The user: say what we do, with the links; under a Facebook comment, the WhatsApp link;
    // and the same for every store, not only Sellybot's own.
    // - a chat (WhatsApp, Messenger, Instagram, Telegram, every store): Note() in the prompt, from ChatHandler.CareNote
    // - Sellybot's own chats, when it's the first thing somebody writes: Overview(), word for word, no model
    // - a Facebook comment (MetaComments.cs): the store's WhatsApp link. Sellybot's own Page: CommentAnswer() alone; a merchant's: the
    //   assistant's answer (the price goes in private) and the link under it
    public static class Details
    {
        static readonly HashSet<string> AskWords = new HashSet<string>(("تفاصيل التفاصيل تفاصيلكم تفاصيله تفاصيلها تفصيل تفاصل معلومات المعلومات مهتم مهتمه مهتمين تواصل التواصل للتواصل اتواصل نتواصل " +
            "details detail detailes info information interested contact").Split(' '));
        static readonly HashSet<string> FillWords = new HashSet<string>(("عايز عايزه عايزين عاوز عاوزه عاوزين محتاج محتاجه محتاجين ممكن اريد نريد ابغي ابغا حابب حابه اعرف نعرف كل كامله اكتر اكثر لو سمحت سمحتي سمحتم " +
            "من فضلك فضلكم بعد اذنك اذنكم عن العرض الخدمه الموضوع البرنامج البوت بوت في علي انا احنا يا فندم برجاء الرجاء رجاء ارسال ارسل ابعت ابعتلي ابعتولي ابعتوا لي ليا لنا ازاي كيف كيفيه معاكم معاك معكم بيكم بكم رقم الرقم " +
            "واتس واتساب الواتس الواتساب خاص الخاص السلام عليكم سيللي سيلي سيلّي sellybot selly the a about on please pls plz more i im need want send me some for").Split(' '));
        static readonly Regex MarksRx = new Regex(@"[\p{M}\u0640]", RegexOptions.Compiled), WordsRx = new Regex(@"[\p{L}\d]+", RegexOptions.Compiled);

        public static bool Asks(string text)
        {
            string t = MarksRx.Replace(text ?? "", "").ToLowerInvariant().Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ى', 'ي').Replace('ة', 'ه');
            var words = WordsRx.Matches(t).Cast<Match>().Select(m => m.Value)
                .Select(w => w.Length > 3 && w[0] == 'و' && !AskWords.Contains(w) && !FillWords.Contains(w) ? w.Substring(1) : w).ToList();   // «والتفاصيل»
            return words.Count > 0 && words.Count <= 10 && words.Any(w => AskWords.Contains(w)) && words.All(w => AskWords.Contains(w) || FillWords.Contains(w));
        }

        // a few wordings, so the Page doesn't repeat one comment word for word under a busy post
        static readonly string[] DetailTexts = {
            "أهلًا بيك 👋 تواصل معانا على الواتساب وهنقولك كل التفاصيل:\n",
            "نوّرتنا 👋 كل التفاصيل معانا على الواتساب، ابعتلنا رسالة هنا:\n",
            "أهلًا وسهلًا 👋 ابعتلنا على الواتساب وهنشرحلك كل حاجة خطوة بخطوة:\n" };
        public static string CommentAnswer(string waNumber, long rowId) { return DetailTexts[(int)(rowId % DetailTexts.Length)] + "https://wa.me/" + waNumber; }
        // under a comment on Sellybot's own Page: the WhatsApp link, then the sign-up one (the user, 2026-12-16)
        public static string SiteCommentAnswer(string waNumber, long rowId) { return CommentAnswer(waNumber, rowId) + "\n\n🎁 ولو حابب تسجّل وتجرّب مجانًا: " + Signup; }
        public static string ContactLine(string waNumber) { return "وللتواصل على الواتساب: https://wa.me/" + waNumber; }

        // the WhatsApp number a store shows its customers: the one its assistant answers on, else the one written in «متجري». Never the
        // owner's own sign-up number, which nobody agreed to publish. null = none
        public static string WaOf(SqlConnection c, StoreInfo s)
        {
            if (s == null) return null;
            string n = null;
            if (s.Slug == SiteBot.Slug) n = Billing.WhatsApp(c);
            else if (s.WaEnabled && !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber) && WaAccount.HasService(s)) n = s.WaNumber;
            else
            {
                var sh = ShopBot.For(c, s);
                if (sh != null) n = ShopJson.Str(ShopJson.At(ShopJson.Sub(sh.Settings, "contact"), "wa"));
            }
            n = Billing.WaNumber(n);
            return n.Length >= 8 && n.Length <= 15 ? n : null;
        }

        // a store whose instructions say how its comments are answered (Super Scan: one exact sentence) keeps its own way
        public static bool OwnCommentRule(StoreInfo s) { return Regex.IsMatch(s.Instructions ?? "", "كومنت|تعليق"); }

        // ---------- the chats ----------
        // Sellybot's own: the first message is only «تفاصيل» (a «السلام عليكم» before it counts with it). Anything of ours said before
        // gives the word its meaning, so the assistant answers then; the hello after a comment isn't such a thing.
        // rows: (from the customer, its text)
        public static bool First(IEnumerable<KeyValuePair<bool, string>> rows)
        {
            var l = rows.ToList();
            if (l.Any(x => !x.Key && !(x.Value ?? "").StartsWith(MetaComments.HelloStart, StringComparison.Ordinal))) return false;
            return Asks(string.Join(" ", l.Where(x => x.Key).Select(x => x.Value)));
        }

        public const string Signup = "https://sellybot.online/dashboard.html?signup=1", Prices = "https://sellybot.online/pricing.html", Looks = "https://sellystore.online/templates";
        // what we do: one text for the welcome on Sellybot's WhatsApp (SellyWelcome.cs), «تفاصيل» (Overview) and a sign-up on WhatsApp
        // before its questions (SignupIntro). Mark finds it in a chat (WaSignup.Told: the details aren't said twice).
        // svc = a services ad (clinic / beauty / services): «عملاء» and «الحجز», the bookings first. foreign = a number outside Egypt:
        // no «متجري» and no booking page, which sell inside Egypt only (Money.BotNote). No price in here: the welcome adds them.
        public const string Mark = "دي أهم الحاجات اللي بنعملها لشغلك";
        public static string Services(SqlConnection c, bool svc, bool foreign)
        {
            string systems = "Shopify أو EasyOrders أو WooCommerce";
            try { if (c != null) { if (Zid.Open(c)) systems += " أو Zid"; if (Salla.Open(c)) systems += " أو سلة"; } }   // only once merchants can link them
            catch (Exception ex) { Log.Error(ex); }
            string booking = foreign ? "" : "🩺 *عيادة أو مركز؟* صفحة حجز مواعيد باسمك، والمريض يحجز منها أو من البوت، وكل حجز بيوصلك على الواتساب.\n\n";
            return "أهلًا بيك في *Sellybot* 👋 " + Mark + ":\n\n" +
                "🤖 *المساعد الذكي (البوت):* بيرد على " + (svc ? "عملاءك" : "زباينك") + " 24 ساعة على الواتساب والماسنجر والإنستجرام وتيليجرام وموقعك، من " + (svc ? "خدماتك" : "منتجاتك") +
                " وأسعارك، وبياخد " + (svc ? "الحجز" : "الأوردر") + " كامل ويبعتهولك. بيفهم الصور اللي بتتبعتله، ولو اتسأل حاجة مايعرفهاش بيبلّغك وتعلّمهاله مرة واحدة.\n\n" +
                (svc ? booking : "") +
                (foreign ? "" : "🛍️ *«متجري»: متجر إلكتروني باسمك:* لينك باسمك على sellystore.online وأشكال جاهزة لكل نشاط، والزبون يطلب منه على طول ويدفع عند الاستلام، والبوت بيعرف منتجاته وأسعاره لوحده. شوف الأشكال: " + Looks + "\n\n") +
                "🔗 *عندك متجر؟* بنربط البوت بـ " + systems + "، وبيرد من منتجاته.\n\n" +
                (svc ? "" : booking) +
                "⭐ *ومعاهم:* كل محادثاتك في مكان واحد، وملف لكل زبون بطلباته، ومتابعة الأوردرات والشحن، وإرسال عروضك لزباينك على الواتساب، وأبلكيشن Sellybot على الموبايل.\n\n";
        }
        static string Features()
        {
            try { using (var c = Db.Open()) return Services(c, false, false); }
            catch (Exception ex) { Log.Error(ex); return Services(null, false, false); }
        }
        // before a sign-up's first question (WaSignup.cs): the details, then he confirms. again = he has read them: only the question
        public const string ConfirmMark = "ابعت *1* أو «اه»";
        public static string SignupIntro(SqlConnection c, bool again)
        {
            string ask = "*أعملك الحساب هنا دلوقتي؟* " + ConfirmMark + " ونبدأ.\n_ولو عندك أي سؤال اكتبه الأول وأنا معاك._";
            int wa = WaAccount.FreeDays(c);
            string trial = "🎁 *تجربة مجانية " + Billing.TrialDays(c, DateTime.UtcNow) + " أيام* من غير كارت ولا دفع" + (wa > 0 ? " (الواتساب فيها " + wa + " أيام من أول ما تربط رقمك)" : "") + ".\n";
            return again ? trial + "\n" + ask : Features() + trial + "💎 الباقات والأسعار: " + Prices + "\n\n" + ask;
        }
        public static ChatHandler.LoopResult Overview()
        {
            return new ChatHandler.LoopResult { Text = Features() +
                "🎁 سجّل وجرّب مجانًا: " + Signup + "\n" +
                "💎 الباقات والأسعار: " + Prices + "\n\n" +
                "قولّي شغلك إيه، وأنا أقولك تبدأ منين." };
        }

        public static string Note(StoreInfo s)
        {
            if (s == null) return "";
            const string head = "\n\nلو كتب «تفاصيل» أو «معلومات» أو «مهتم» وبس، من غير ما يحدد على إيه:" +
                "\n- لو الكلام قبلها كان عن حاجة معينة (منتج، خدمة، عرض بعتناه له)، يبقى قصده هي: قول تفاصيلها." +
                "\n- غير كده ماتسألوش «تفاصيل عن إيه؟»، وماتقولش مش فاهم ولا مش عندي معلومات. عرّفه بينا في رسالة قصيرة: ";
            if (s.Slug == SiteBot.Slug)
                return head + "المساعد الذكي (البوت) اللي بيرد على زباينه 24 ساعة على كل قنواته، ومتجر إلكتروني باسمه (الأشكال: " + Looks + ")، وربط البوت بمتجره على Shopify أو EasyOrders أو WooCommerce، " +
                    "وإرسال العروض لزباينه على الواتساب، ومتابعة الأوردرات والزباين. وبعدها لينك التسجيل والتجربة المجانية " + Signup + " ولينك الباقات " + Prices + " (لو عنده حساب عندنا فعلًا، ماتبعتلوش لينك التسجيل)، وفي الآخر سؤال واحد: شغله إيه.";
            if (ShopBooking.IsClinicStore(s.Id))
                return head + "أهم خدمات العيادة وأسعارها لو مكتوبة، والمواعيد والعنوان، وإزاي يحجز (ولينك الحجز لو عندك)، وفي الآخر سؤال واحد عن الخدمة اللي محتاجها. من الداتا اللي عندك بس، واللي مش مكتوب ماتذكروش.";
            if (ShopTemplates.IsBuyStore(s.Id))   // «وكالة»: the store buys from him
                return head + "المحل بيشتري إيه (أهم الأقسام أو كام حاجة بأسعار الشراء من الأداة)، وبيشتري فين لو مكتوب، وإزاي يبيع (يبعت اللي عنده وكميته على الواتساب من صفحة الحاجة)، وإن السعر النهائي بعد الوزن والمعاينة، وفي الآخر سؤال واحد: عنده إيه عايز يبيعه. من الداتا اللي عندك بس، واللي مش مكتوب ماتذكروش.";
            return head + "بنبيع إيه (أهم الأقسام أو كام منتج بأسعارهم)، والعروض الشغالة لو فيه، والتوصيل والدفع باختصار، ولينك المتجر أو الطلب لو عندك، وفي الآخر سؤال واحد عن اللي بيدوّر عليه. من الداتا اللي عندك بس، واللي مش مكتوب ماتذكروش.";
        }
    }
}
