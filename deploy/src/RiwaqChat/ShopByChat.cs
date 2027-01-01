// «سيلّي بيظبطلك متجرك» (the user, 2026-12-07, with a picture of «خطوات تجهيز المتجر»): «محتاج البوت ياخد داتا من التاجر للحجات دي
// لو التاجر طلبه منه، يعني مثلا يقول للبوت عايز اضيف سعر الشحن او اعدله او يبعت لينكات السوشيال ميديا علشان تتضاف، اي حاجه سهله ممكن
// تتعمل البوت يوفرها». سيلّي (Sellybot's own chat) gets «ربط Claude»'s own tools (AiTools.cs: the dashboard's own checks and writes,
// through ShopOwner.Run), under names of its own (my_store_*), when it knows which merchant is writing:
//   - Sellybot's WhatsApp number: the stores whose owner's number is writing (MerchantState.Stores: the same stores a file sent there
//     goes to, OwnerFiles.cs).
//   - the site's chat (the dashboard's «سيلّي»): the account signed in on this browser, on a request from our own page only (the
//     sign-in cookie is SameSite=Lax as well).
// A picture the merchant sent on WhatsApp in the last 6 hours (our WhatsApp server's picture links last that long) can become the logo,
// a product's picture or any other picture of the store. Nothing is deleted from here, nothing is paid, nothing is linked (WhatsApp,
// a Facebook Page): سيلّي gives the dashboard's page for those. Every change is in «ربط Claude»'s list (AiLog, TokenId 0, «سيلّي …»).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class ShopByChat
    {
        public const string Prefix = "my_store_";
        public const int Rounds = 7;   // ChatHandler: 6 tool rounds (a picture, the product, a look, ...) + the answer

        // How hard Haiku thinks while سيلّي talks with a merchant (ChatHandler.ToolLoop). The user, 2026-12-28: a voice note heard as
        // nonsense became a saved rule, and «ينفع؟» about a bad reply got «أيوه ينفع». Here the merchant changes his store, its prices and
        // his assistant's rules, so a careful reply is worth a few more seconds; every store's own assistant keeps the default.
        // SellyEffort: low | medium | high | xhigh | max; anything else = the model's default (no output_config at all).
        public static OutputConfig Thinking()
        {
            switch ((Web.Setting("SellyEffort", "high") ?? "").Trim().ToLowerInvariant())
            {
                case "low": return new OutputConfig { Effort = Effort.Low };
                case "medium": return new OutputConfig { Effort = Effort.Medium };
                case "high": return new OutputConfig { Effort = Effort.High };
                case "xhigh": return new OutputConfig { Effort = Effort.Xhigh };
                case "max": return new OutputConfig { Effort = Effort.Max };
                default: return null;
            }
        }
        public const int ThinkTokens = 8000;   // thinking counts in max_tokens: 3500 could end a careful round before its words

        // ChatHandler's check (2026-12-25, Lavin: «اتضافت القاعدة لتعليمات مساعدك» when no tool ran, so the rule was never kept): the answer
        // says a rule or a text was added, kept or taken out, and no tool that does that ran in this turn
        static readonly Regex Claim = new Regex("(اتضاف|اتحفظ|اتشال|اتمسح|اتعد+ل|اتعدّل|اتغي+ر|اتغيّر|ضفت|حفظت|شلت|مسحت)", RegexOptions.Compiled);
        static readonly Regex About = new Regex("(قاعد|تعليمات|معلوم|علّم مساعدك|علم مساعدك)", RegexOptions.Compiled);
        public static bool SaidSaved(string answer, string toolsUsed)
        {
            if (string.IsNullOrEmpty(answer) || !Claim.IsMatch(answer) || !About.IsMatch(answer)) return false;
            var t = toolsUsed ?? "";
            return !(t.Contains("my_store_assistant") || t.Contains("my_store_teach") || t.Contains("my_store_forget") || t.Contains("my_data_fix"));
        }
        public const string SaveFirst = "(ملاحظة داخلية من النظام، مش من التاجر) ردّك بيقول إن حاجة اتضافت أو اتحفظت أو اتشالت، بس مفيش أداة اتنادت في الرد ده، فمفيش حاجة اتحفظت فعلًا. " +
            "لو التاجر طلب يضيف أو يشيل قاعدة أو معلومة، اعملها دلوقتي بالأداة (my_store_assistant أو my_store_teach أو my_store_forget)، وبعدين ابعت ردّك على حسب اللي الأداة رجّعته. ولو مش قصدك إنك حفظت حاجة دلوقتي، ابعت ردّك من غير الكلام ده.";
        const int MaxResult = 12000, PhotoHours = 6;

        // who is writing: his stores (one, or several on one number) and where
        class Who { public List<StoreInfo> Stores; public bool Wa; public int SiteId, Line; public string ChatKey, Origin; public long UpTo; }   // UpTo: the message this run answers

        // the address links are given at: the production host (tests: sellybot.online too, nothing opens them)
        static string Site() { var h = (Web.Setting("CanonicalHost") ?? "").Trim(); return h.Length > 0 ? "https://" + h : "https://sellybot.online"; }

        public static List<ChatHandler.ExtraTool> ForWhatsApp(List<StoreInfo> stores, int siteId, string chatKey, int line, long upTo)
        {
            var mine = Own(stores); if (mine.Count == 0) return new List<ChatHandler.ExtraTool>();
            return Tools(new Who { Stores = mine, Wa = true, SiteId = siteId, ChatKey = chatKey, Line = line, Origin = Site(), UpTo = upTo });
        }

        public static List<ChatHandler.ExtraTool> ForWeb(StoreInfo me, string origin)
        {
            var mine = Own(new List<StoreInfo> { me }); if (mine.Count == 0) return new List<ChatHandler.ExtraTool>();
            return Tools(new Who { Stores = mine, Wa = false, Origin = origin });
        }

        static List<StoreInfo> Own(List<StoreInfo> stores)
        {
            return (stores ?? new List<StoreInfo>()).Where(s => s != null && !s.IsAdmin && s.Slug != SiteBot.Slug).ToList();
        }

        // The site's chat: a request from our own page (the browser says so: Origin, or Sec-Fetch-Site). Another site's page can't make a
        // signed-in merchant's browser change his store through سيلّي.
        public static bool OwnPage(HttpRequest req)
        {
            if (req == null) return false;
            var fs = req.Headers["Sec-Fetch-Site"];
            if (!string.IsNullOrEmpty(fs) && fs != "same-origin") return false;
            var o = req.Headers["Origin"]; Uri u;
            if (string.IsNullOrEmpty(o)) return !string.IsNullOrEmpty(fs);   // no Origin on a POST: only a browser that says same-origin
            return Uri.TryCreate(o, UriKind.Absolute, out u) && string.Equals(u.Authority, req.Url.Authority, StringComparison.OrdinalIgnoreCase);
        }

        // ---------- the tools ----------
        // سيلّي's name, «ربط Claude»'s tool (its schema and its work), what it's for (in سيلّي's words), changes things
        static readonly string[][] Same =
        {
            new[] { "my_store_now", "get_store", "حالة حساب التاجر ومتجره دلوقتي: حالة المتجر ولينكه وقالبه، خطوات التجهيز (done = خلصت، must = لازمة قبل المراجعة)، الأقسام والصفحات وعدد المنتجات، التواصل والسوشيال وبيانات البايع والتوصيل، ونصوص مساعده. استخدمها قبل ما تقوله فاضل إيه، أو قبل ما تغيّر حاجة مش عارف قيمتها دلوقتي.", "" },
            new[] { "my_store_basics", "set_store", "اسم المتجر زي ما الزباين بيشوفوه، واسمه بالإنجليزي، واسم اللينك (<name>.sellystore.online: حروف إنجليزي صغيرة وأرقام وشرطة)، ونوع النشاط، والقالب (id من my_store_templates). دي خطوة «اختار نشاط متجرك وقالبه».", "w" },
            new[] { "my_store_contact", "set_contact", "التواصل اللي بيظهر في المتجر: الموبايل والواتساب والإيميل والعنوان والمواعيد، وبيانات البايع (اسمه وعنوانه وتليفونه)، ولينكات فيسبوك وإنستجرام وتيك توك ويوتيوب وثريدز، وأقل قيمة للطلب. ابعت اللي هيتغيّر بس.", "w" },
            new[] { "my_store_delivery", "set_delivery", "الشحن: سعر واحد لكل مكان (flat_fee)، أو سعر لكل محافظة (governorates بالاسم العربي)، ومدن بسعر مختلف (cities)، والشحن ببلاش فوق مبلغ (free_over)، ومدة التوصيل (days)، وملاحظة للزباين. لو التاجر مش عايز يكتب سعر وبيقول السعر لكل زبون وهو بيأكد معاه: fee_on_confirm true («بيتحدد مع التأكيد»). من غير ولا حاجة = التاجر شاف السعر الحالي وموافق عليه (خطوة «راجع سعر الشحن»).", "w" },
            new[] { "my_store_look", "set_look", "شكل المتجر ونصوصه: اللوجو (logo_image)، صورة الغلاف وعنوانه وكلامه وزرّاره، الشريط الرفيع اللي فوق (announcement)، كلام الفوتر، علامات الثقة، اللون، فاتح/غامق، واختيارات القالب. الصور = image path من my_store_chat_photo أو my_store_photos.", "w" },
            new[] { "my_store_section", "save_section", "قسم منتجات: من غير id بيعمل قسم جديد، وبـ id (من my_store_now) بيغيّر اللي اتبعت بس. بيرجّع الـ id.", "w" },
            new[] { "my_store_product", "save_product", "منتج: الاسم والسعر والسعر قبل الخصم (لو فيه خصم حقيقي) والوصف والأقسام (ids) والصور (images: image paths) والمقاسات والألوان (options). من غير id = منتج جديد؛ بـ id = بيغيّر اللي اتبعت بس (دوّر عليه الأول بـ my_store_find).", "w" },
            new[] { "my_store_photo_link", "photo_upload_link", "لينك (24 ساعة) التاجر يفتحه من الموبايل أو الكمبيوتر ويرمي فيه صور كتير مرة واحدة من غير تسجيل دخول. بعدها my_store_photos.", "w" },
            new[] { "my_store_photos", "list_uploaded_photos", "الصور اللي التاجر رماها في لينك الصور آخر يومين: image path واسم الملف، عشان تحط كل صورة مكانها (منتج بالاسم، اللوجو...).", "" },
            new[] { "my_store_assistant", "set_assistant", "مساعد المتجر اللي بيرد على زباينه: اسمه، رسالة الترحيب، 4 أسئلة مقترحة، تعليماته (إزاي يتكلم وقواعد المتجر)، ولون الشات وعنوانه.", "w" },
            new[] { "my_store_teach", "add_knowledge", "يضيف معلومة لـ«🎓 علّم مساعدك» (اللي مساعد المتجر بيرد منه على الزباين): أسعار، شحن، مواعيد، سياسات، أي حاجة الزباين بيسألوا عنها. بـ id يبدّل نص موجود.", "w" },
            new[] { "my_store_preview", "preview_link", "لينك معاينة (24 ساعة) بيوري المتجر زي ما الزباين هيشوفوه، حتى قبل ما يفتح.", "w" },
            new[] { "my_store_submit", "submit_for_review", "يبعت المتجر لمراجعة Sellybot. كل خطوات must لازم تكون خلصت. ماتستخدمهاش غير لما التاجر يوافق صراحة.", "w" },
        };
        static readonly HashSet<string> NotShop = new HashSet<string> { "my_store_now", "my_store_assistant", "my_store_teach" };   // work without «متجري»

        // the connector's words that name its own tools, in سيلّي's names
        static readonly string[][] Renames =
        {
            new[] { "(list_templates product_fields)", "(my_store_templates product_fields)" }, new[] { "list_templates", "my_store_templates" },
            new[] { "(list_places)", "(Arabic name, e.g. الجيزة)" }, new[] { "City name as in list_places", "City name in Arabic" },
            new[] { "list_uploaded_photos", "my_store_photos" }, new[] { "add_image_from_url", "my_store_chat_photo" },
        };

        static List<ChatHandler.ExtraTool> Tools(Who w)
        {
            bool shop; using (var c = Db.Open()) shop = w.Stores.Any(s => Shops.Visible(c, s));
            var l = new List<ChatHandler.ExtraTool>();
            foreach (var t in Same)
            {
                if (!shop && !NotShop.Contains(t[0])) continue;
                var at = AiTools.Find(t[1]); if (at == null) continue;
                string name = t[0], log = t[1]; bool write = t[3] == "w";
                l.Add(Make(name, t[2], at.Schema, a => Exec(w, a, log, write, at.Run)));
            }
            if (shop)
            {
                l.Add(Make("my_store_templates", "قوالب «متجري» المتاحة للتاجر: id واسمه ولمين ولينك متجر تجريبي يتفرج عليه، واختيارات قالبه الحالي وحقول منتجاته.",
                    Obj(), a => Exec(w, a, null, false, (x, b) => Task.FromResult(AiTools.ChatTemplates(x)))));
                l.Add(Make("my_store_find", "يدوّر على منتجات المتجر بالاسم (لحد 20): id والاسم والسعر والأقسام وعدد الصور وأنهي ألوان ليها صورة وأنهي لأ ومستخبي ولا لأ. من غير query = آخر المنتجات.",
                    Obj("query", Str("كلمة أو اتنين من اسم المنتج")), a => Exec(w, a, null, false, (x, b) => Task.FromResult(AiTools.ChatFind(x, b)))));
                l.Add(Make("my_store_page", "صفحات المتجر: about، shipping، returns (الاستبدال والاسترجاع)، contact، faq، terms، privacy، أو custom بـ id. من غير body بترجّع المكتوب فيها دلوقتي. keep_as_is = التاجر قرا صفحة الاسترجاع وموافق عليها زي ما هي (خطوة «راجع صفحة الاستبدال والاسترجاع»). body = النص الجديد كله (فقرات قصيرة بينها سطر فاضي، و'## ' للعناوين).",
                    Obj("kind", new Dictionary<string, object> { { "type", "string" }, { "enum", new[] { "about", "shipping", "returns", "contact", "faq", "terms", "privacy", "custom" } } },
                        "id", Num("custom: id الصفحة"), "title", Str("العنوان (لازم لـ custom الجديدة)"), "body", Str("النص الجديد كله"), "keep_as_is", Bool("صفحة الاسترجاع تمام زي ما هي"), "!kind"),
                    a => Exec(w, a, "save_page", ShopJson.Str(ShopJson.At(a, "body"), 20).Trim().Length > 0 || ShopJson.Bool(ShopJson.At(a, "keep_as_is")), (x, b) => Task.FromResult(AiTools.ChatPage(x, b)))));
                if (w.Wa)
                    l.Add(Make("my_store_chat_photo", "صورة التاجر بعتها هنا في الشات (آخر " + PhotoHours + " ساعات) بتتحفظ في صور متجره. which: 1 = آخر صورة بعتها، 2 = اللي قبلها (لحد 10). use_as=logo = لوجو المتجر على طول، use_as=product مع product_id = تتضاف لصور المنتج ده، ومعاهم colour = تبقى صورة اللون ده وتاخد مكان صورته القديمة لوحدها (كده «استبدل صورة الأسود»)، use_as=keep = بترجّع image path تستخدمه في my_store_product أو my_store_section أو my_store_look.",
                        Obj("which", Num("1 = آخر صورة"), "use_as", new Dictionary<string, object> { { "type", "string" }, { "enum", new[] { "logo", "product", "keep" } } }, "product_id", Num("مع use_as=product"), "colour", Str("مع product_id: لون من ألوان المنتج، والصورة تبقى صورته بدل القديمة"), "alt", Str("كلمتين عن الصورة"), "!use_as"),
                        a => Photo(w, a)));
            }
            l.Add(Make("my_account_pause", "إيقاف حساب التاجر مؤقتًا (on=true) أو رجوعه يشتغل (on=false). " + Pause.Effects + " ماتستخدمهاش غير لما التاجر يطلب الإيقاف أو الرجوع بنفسه بوضوح، وبعد ما تقوله إيه اللي هيحصل وتاخد موافقته.",
                Obj("on", Bool("true = وقّف، false = رجّع الحساب يشتغل"), "why", Str("ليه وقّف (لو قال، بكلامه)"), "!on"), a => PauseTool(w, a)));
            l.Add(Make("my_bot_stop", "إيقاف ردود المساعد على زباين التاجر (on=true) أو رجوعها (on=false). " + BotStop.Effects + " ماتستخدمهاش غير لما التاجر يطلب بنفسه.",
                Obj("on", Bool("true = وقّف الردود، false = رجّع المساعد يرد"), "minutes", Num("المدة بالدقايق لو حددها (60 = ساعة). -1 = لحد 9 الصبح. من غيرها = لحد ما يرجّعه بنفسه"), "!on"), a => StopTool(w, a)));
            // «علّم مساعدك» as it is, and taking one text out (2026-12-25, Lavin: «راجع الأسعار والشحن» got «مش قادر أشوف المعلومات اللي المساعد بيقرا منها»)
            l.Add(Make("my_store_knowledge", "المعلومات اللي مساعد التاجر بيرد منها («🎓 علّم مساعدك»): id وعنوانها ونصها وآخر تعديل. من غير id بترجّع أول جزء من كل واحدة، وبالـ id بترجّعها كلها.",
                Obj("id", Num("معلومة واحدة كاملة")), a => Exec(w, a, null, false, (x, b) => Task.FromResult(AiTools.ChatKnowledge(x, b)))));
            l.Add(Make("my_store_forget", "يمسح معلومة واحدة من «علّم مساعدك» بالـ id (من my_store_knowledge). ماتستخدمهاش غير لما التاجر يوافق صراحة إنها تتمسح.",
                Obj("id", Num("id المعلومة"), "!id"), a => Exec(w, a, "delete_knowledge", true, (x, b) => Task.FromResult(AiTools.ChatForget(x, b)))));
            // «⚠️ حاجات مكتوبة بطريقتين» (DataConflicts.cs): his answer to the WhatsApp message, written from here
            l.Add(Make("my_data_conflicts", "الحاجات المكتوبة بطريقتين في داتا مساعد التاجر ومستنية رده (n = رقمها في رسالة «⚠️ داتا متجرك فيها … متناقضة»): id والسؤال وكل قيمة وفين مكتوبة ولينك تعديلها.",
                Obj(), a => ConflictList(w, a)));
            l.Add(Make("my_data_fix", "يسجّل رد التاجر على حاجة منهم بالـ id: answer = الصح بكلامه هو (بيتحفظ في «" + Conflicts.ItemTitle + "» والمساعد بيرد بيه من دلوقتي)، أو fixed=true لو قال إنه صلّحها بنفسه في الداتا، أو skip=true لو قال إنها مش متناقضة. ماتخمّنش: الإجابة لازم تكون من كلامه.",
                Obj("id", Num("id من my_data_conflicts"), "answer", Str("الصح زي ما التاجر قاله"), "fixed", Bool("قال إنه صلّحها بنفسه"), "skip", Bool("قال إنها مش متناقضة"), "!id"), a => ConflictFix(w, a)));
            l[0].Prompt = Prompt(w, shop) + PauseNote + BotStop.Note + ConflictNote;
            return l;
        }

        const string ConflictNote = "\n  • داتا مكتوبة بطريقتين: لو التاجر بيرد على رسالة «⚠️ داتا متجرك فيها … متناقضة» (مثلًا «1 الشحن 75») أو قال الصح في حاجة منها، هات القايمة بـ my_data_conflicts وسجّل كل إجابة بـ my_data_fix بالـ id بتاعها (رقم السؤال = n)، وبعدين قوله اتسجّلت وفاضل كام. لو مش واضح يقصد أنهي سؤال أو الصح إيه، اسأله. لو النتيجة قالت إن الحاجة مكتوبة كمان في إعدادات «متجري»، اعرض عليه تعدّلها هناك كمان (my_store_delivery للشحن، my_store_contact للتواصل).";

        static Task<string> ConflictList(Who w, Dictionary<string, object> a)
        {
            using (var c = Db.Open())
            {
                string why; var s = Pick(c, w, ShopJson.Str(ShopJson.At(a, "store"), 80), out why);
                if (s == null) return Task.FromResult(why);
                var open = Conflicts.Rows(c, s.Id, "open");
                if (open.Count == 0) return Task.FromResult("مفيش حاجات مكتوبة بطريقتين مستنية رده دلوقتي ✓");
                return Task.FromResult(ShopJson.Write(new Dictionary<string, object> {
                    { "open", open.Select((o, i) => { var d = Conflicts.Dict(o); d["n"] = i + 1; return (object)d; }).ToList() },
                    { "next", "رقم السؤال اللي التاجر بيقوله هو n. سجّل كل إجابة بـ my_data_fix بالـ id." } }));
            }
        }

        static Task<string> ConflictFix(Who w, Dictionary<string, object> a)
        {
            using (var c = Db.Open())
            {
                string why; var s = Pick(c, w, ShopJson.Str(ShopJson.At(a, "store"), 80), out why);
                if (s == null) return Task.FromResult(why);
                if (!Web.Allow("chat-shop:" + s.Id, 200, TimeSpan.FromHours(1))) return Task.FromResult("ماتعملش: تعديلات كتير في ساعة. قول للتاجر يستنى شوية ويكمّل.");
                int id = ShopJson.Int(ShopJson.At(a, "id"));
                bool fixedIt = ShopJson.Bool(ShopJson.At(a, "fixed")), skip = ShopJson.Bool(ShopJson.At(a, "skip"));
                string answer = ShopJson.Str(ShopJson.At(a, "answer"), 700), shopNote = Conflicts.ShopNote(c, s.Id, id);
                if (fixedIt || skip) { if (!Conflicts.Close(c, s.Id, id, skip)) return Task.FromResult("ماتعملش: الحاجة دي مش مستنية رد (اتقفلت، أو الـ id غلط: هات القايمة تاني بـ my_data_conflicts)."); }
                else
                {
                    var err = Conflicts.Answer(c, s, id, answer);
                    if (err != null) { Note(c, s.Id, "data_fix", false, w, err); return Task.FromResult("ماتعملش: " + err); }
                }
                Note(c, s.Id, "data_fix", true, w, "#" + id + (skip ? " مش متناقضة" : fixedIt ? " صلّحها بنفسه" : ": " + answer));
                var left = Conflicts.OpenCount(c, s.Id);
                return Task.FromResult(ShopJson.Write(new Dictionary<string, object> { { "ok", true }, { "left", left },
                    { "next", (skip || fixedIt ? "قوله اتقفلت." : "قوله اتسجّلت، والمساعد هيرد بيها من دلوقتي.") + (shopNote != null && !skip ? " " + shopNote : "") + (left > 0 ? " فاضل " + left + "." : "") } }));
            }
        }

        // «وقّف ردود المساعد» by the owner's word (BotStop.cs)
        static Task<string> StopTool(Who w, Dictionary<string, object> a)
        {
            using (var c = Db.Open())
            {
                string why; var s = Pick(c, w, ShopJson.Str(ShopJson.At(a, "store"), 80), out why);
                if (s == null) return Task.FromResult(why);
                if (!Web.Allow("chat-botstop:" + s.Id, 20, TimeSpan.FromHours(1))) return Task.FromResult("ماتعملش: محاولات كتير في ساعة. قول للتاجر يستنى شوية.");
                bool on = ShopJson.Bool(ShopJson.At(a, "on"));
                var m = BotStop.Set(c, s, on, ShopJson.Int(ShopJson.At(a, "minutes")));
                if (m == null) return Task.FromResult("ماتعملش: المدة مش مظبوطة (لحد 30 يوم، أو من غير مدة).");
                return Task.FromResult(ShopJson.Write(new Dictionary<string, object> { { "ok", true }, { "stopped", BotStop.On(m) },
                    { "next", on ? "قوله إن المساعد وقف عن الرد على زباينه " + BotStop.Until(m.BotStopTill) + "، وإن رسايلهم هتوصله في «محادثاتي»، وإنه يرجّعه في أي وقت بكلمة منه هنا أو من أول صفحة في لوحة التحكم." : "قوله إن المساعد رجع يرد على الرسايل الجديدة، واللي كتبوا وهو واقف يرد عليهم بنفسه من «محادثاتي»." } }));
            }
        }

        // «⏸️ إيقاف مؤقت» by the owner's word (Pause.cs)
        static Task<string> PauseTool(Who w, Dictionary<string, object> a)
        {
            using (var c = Db.Open())
            {
                string why; var s = Pick(c, w, ShopJson.Str(ShopJson.At(a, "store"), 80), out why);
                if (s == null) return Task.FromResult(why);
                if (!Web.Allow("chat-pause:" + s.Id, 10, TimeSpan.FromHours(1))) return Task.FromResult("ماتعملش: محاولات كتير في ساعة. قول للتاجر يستنى شوية.");
                bool on = ShopJson.Bool(ShopJson.At(a, "on"));
                try
                {
                    var m = Pause.Set(c, s, on, "owner", ShopJson.Str(ShopJson.At(a, "why"), 300));
                    return Task.FromResult(ShopJson.Write(new Dictionary<string, object> { { "ok", true }, { "paused", Pause.On(m) },
                        { "next", on ? "قوله إن الحساب وقف مؤقتًا، وإنه يرجّعه في أي وقت بكلمة منه هنا أو من «⚙️ إعدادات الحساب» في لوحة التحكم." : "قوله إن الحساب رجع يشتغل: المساعد بيرد ومتجره مفتوح." } }));
                }
                catch (Pause.Refused ex) { return Task.FromResult("ماتعملش: " + ex.Message); }
            }
        }
        const string PauseNote = "\n  • إيقاف الحساب مؤقتًا: لو التاجر قال «وقّف حسابي» أو «عايز أوقف الخدمة شوية» (سفر، إجازة، مش هيبيع دلوقتي): اشرحله في سطرين إيه اللي هيحصل (المساعد مابيردش، المتجر بيتقفل، الرسايل التلقائية بتقف، ومفيش حاجة بتتمسح، وأيام الباقة ماشية)، واسأله «أوقفه؟» واستنى موافقته، وبعدين my_account_pause بـ on=true. لو رجع وقال «شغّل حسابي» استخدمها بـ on=false. ده غير مسح الحساب (ده من «⚙️ إعدادات الحساب»).";

        static ChatHandler.ExtraTool Make(string name, string desc, Dictionary<string, object> schema, Func<Dictionary<string, object>, Task<string>> run)
        {
            return new ChatHandler.ExtraTool
            {
                Def = new Tool { Name = name, Description = desc, InputSchema = Schema(schema) },
                Run = tu => run(Args(tu)),
                Prompt = "",
            };
        }

        // the connector's schema as the chat's, with «store» (several stores on one number)
        static InputSchema Schema(Dictionary<string, object> schema)
        {
            var json = JsonSerializer.Serialize(schema);
            foreach (var r in Renames) json = json.Replace(r[0], r[1]);
            var props = new Dictionary<string, JsonElement>(); var req = new List<string>();
            using (var doc = JsonDocument.Parse(json))
            {
                JsonElement p;
                if (doc.RootElement.TryGetProperty("properties", out p)) foreach (var x in p.EnumerateObject()) props[x.Name] = x.Value.Clone();
                if (doc.RootElement.TryGetProperty("required", out p)) foreach (var x in p.EnumerateArray()) req.Add(x.GetString());
            }
            props["store"] = JsonSerializer.SerializeToElement(new { type = "string", description = "بس لو التاجر عنده أكتر من حساب: اسم المتجر اللي يقصده." });
            return new InputSchema { Properties = props, Required = req };
        }
        // a small schema: name, schema, ... ; "!name" = required
        static Dictionary<string, object> Obj(params object[] kv)
        {
            var props = new Dictionary<string, object>(); var req = new List<string>();
            for (int i = 0; i < kv.Length; i++)
            {
                var k = kv[i] as string;
                if (k != null && k.StartsWith("!")) { req.Add(k.Substring(1)); continue; }
                props[k] = kv[++i];
            }
            var d = new Dictionary<string, object> { { "type", "object" }, { "properties", props } }; if (req.Count > 0) d["required"] = req.ToArray(); return d;
        }
        static Dictionary<string, object> Str(string d) { return new Dictionary<string, object> { { "type", "string" }, { "description", d } }; }
        static Dictionary<string, object> Num(string d) { return new Dictionary<string, object> { { "type", "integer" }, { "description", d } }; }
        static Dictionary<string, object> Bool(string d) { return new Dictionary<string, object> { { "type", "boolean" }, { "description", d } }; }

        static Dictionary<string, object> Args(ToolUseBlock tu)
        {
            try { return tu.Input == null ? new Dictionary<string, object>() : (ShopJson.Obj(JsonSerializer.Serialize(tu.Input)) ?? new Dictionary<string, object>()); }
            catch (Exception) { return new Dictionary<string, object>(); }
        }

        // ---------- running one ----------
        static async Task<string> Exec(Who w, Dictionary<string, object> a, string log, bool write, Func<AiTools.Ctx, Dictionary<string, object>, Task<object>> run)
        {
            using (var c = Db.Open())
            {
                string why; var s = Pick(c, w, ShopJson.Str(ShopJson.At(a, "store"), 80), out why);
                if (s == null) return why;
                a.Remove("store");
                if (write && !Web.Allow("chat-shop:" + s.Id, 200, TimeSpan.FromHours(1))) return "ماتعملش: تعديلات كتير في ساعة. قول للتاجر يستنى شوية ويكمّل.";
                var x = new AiTools.Ctx { C = c, S = s, TokenId = 0, Origin = w.Origin };
                try
                {
                    var r = await run(x, a);
                    if (write && log != null) Note(c, s.Id, log, true, w, Summary(a));
                    var j = ShopJson.Write(r);
                    return j.Length > MaxResult ? j.Substring(0, MaxResult) + " …(الباقي اتقص)" : j;
                }
                catch (AiToolError ex)
                {
                    if (write && log != null) Note(c, s.Id, log, false, w, ex.Message);
                    return "ماتعملش: " + ex.Message;
                }
            }
        }

        // his store: the only one, or the one he named among his
        static StoreInfo Pick(SqlConnection c, Who w, string name, out string why)
        {
            why = null; StoreInfo one = null;
            if (w.Stores.Count == 1) one = w.Stores[0];
            else
            {
                var n = ShopFileRead.Norm(name);
                if (n.Length > 0)
                {
                    var hits = w.Stores.Where(s => ShopFileRead.Norm(s.Name) == n || (s.Slug ?? "").ToLowerInvariant() == n).ToList();
                    if (hits.Count == 0) hits = w.Stores.Where(s => ShopFileRead.Norm(s.Name).Contains(n)).ToList();
                    if (hits.Count == 1) one = hits[0];
                }
                if (one == null)
                {
                    why = "ماتعملش: التاجر عنده أكتر من حساب (" + string.Join("، ", w.Stores.Select(s => "«" + s.Name + "»")) + "). اسأله يقصد أنهي متجر، وابعت اسمه في store.";
                    return null;
                }
            }
            var fresh = Db.StoreById(c, one.Id);
            if (fresh == null) why = "ماتعملش: الحساب ده مش موجود دلوقتي.";
            return fresh;
        }

        // «ربط Claude»'s list of what was done on the account (AiConnect.History): TokenId 0, the note says it was سيلّي
        static void Note(SqlConnection c, int storeId, string tool, bool ok, Who w, string note)
        {
            if (!AiConnect.Ready) return;
            var t = "سيلّي (" + (w.Wa ? "واتساب Sellybot" : "شات الموقع") + ")" + (string.IsNullOrEmpty(note) ? "" : ": " + note);
            try { using (var cmd = Db.Cmd(c, "INSERT INTO dbo.AiLog(StoreId, TokenId, Tool, Ok, Note) VALUES(@s, 0, @n, @o, @x)", "@s", storeId, "@n", tool, "@o", ok, "@x", t.Length > 300 ? t.Substring(0, 300) : t)) cmd.ExecuteNonQuery(); }
            catch (Exception ex) { Log.Error(ex); }
        }
        static string Summary(Dictionary<string, object> a)
        {
            foreach (var k in new[] { "name", "title", "kind", "template", "flat_fee", "facebook", "instagram", "phone", "whatsapp", "use_as" })
            { var v = ShopJson.Str(ShopJson.At(a, k), 120); if (v.Length > 0) return v; }
            return null;
        }

        // ---------- a picture the merchant sent here ----------
        static async Task<string> Photo(Who w, Dictionary<string, object> a)
        {
            int which = Math.Max(1, Math.Min(10, ShopJson.Int(ShopJson.At(a, "which"), 1)));
            string use = ShopJson.Str(ShopJson.At(a, "use_as"), 10); if (use != "logo" && use != "product") use = "keep";
            var urls = new List<string>(); string token;
            using (var c = Db.Open())   // a short read: none is held while the picture comes
            {
                var site = Db.StoreById(c, w.SiteId); if (site == null) return "ماتعملش: جرّب تاني.";
                token = WaAccount.Token(c, site);
                // up to the message this run answers: a picture that comes meanwhile would move every number (which) by one
                using (var cmd = Db.Cmd(c, @"SELECT TOP 10 Media FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@c AND Line=@l AND FromCustomer=1 AND Media IS NOT NULL AND Id<=@u
                    AND CreatedAt > DATEADD(HOUR, -@h, SYSUTCDATETIME()) ORDER BY Id DESC", "@s", w.SiteId, "@c", w.ChatKey, "@l", w.Line, "@h", PhotoHours, "@u", w.UpTo))
                using (var r = cmd.ExecuteReader()) while (r.Read()) { var m = r[0] as string; if (!string.IsNullOrEmpty(m) && !Voice.Is(m)) urls.Add(m); }
            }
            if (urls.Count == 0) return "ماتعملش: التاجر مابعتش صورة هنا في آخر " + PhotoHours + " ساعات. اطلب منه يبعتها هنا في الشات (صورة، مش ملف).";
            if (which > urls.Count) return "ماتعملش: التاجر بعت " + urls.Count + " صورة بس في آخر " + PhotoHours + " ساعات.";
            var got = await ShopFetch.Get(urls[which - 1], token: token);
            if (got.Bytes == null) return "ماتعملش: ماقدرتش أجيب الصورة (" + (got.Why ?? "") + "). اطلب منه يبعتها تاني.";
            ShopFetch.Pic pic;
            try { pic = ShopFetch.Make(got.Bytes); } catch (ShopException ex) { return "ماتعملش: " + ex.Message; }
            if (pic == null) return "ماتعملش: دي مش صورة نقدر نستخدمها (JPG أو PNG أو WebP).";
            int pid = ShopJson.Int(ShopJson.At(a, "product_id")); string alt = ShopJson.Str(ShopJson.At(a, "alt"), 160), colour = ShopJson.Str(ShopJson.At(a, "colour"), 40);
            return await Exec(w, a, use == "logo" ? "set_look" : "add_image_from_url", true, (x, b) => Task.FromResult(AiTools.ChatPhoto(x, pic, use, pid, alt, urls[which - 1], colour)));
        }

        // «which» of every picture he just sent (the assistant sees them numbered oldest first, the tool counts from the newest).
        // sent = the turn's pictures newest first, seen = the ones the assistant got
        public static string PhotoOrder(List<long> sent, ICollection<long> seen)
        {
            var l = new List<string>(); int n = 0;
            for (int i = sent.Count - 1; i >= 0; i--) if (seen.Contains(sent[i])) l.Add("صورة " + (++n) + " = which " + (i + 1));
            return l.Count < 2 ? "" : "\n- أرقام الصور دي في my_store_chat_photo: " + string.Join("، ", l) + ".";
        }

        // ---------- what سيلّي is told ----------
        // What no assistant on Sellybot says or does, whoever asks (2027-01-01, the user: «مش بس شتايم… السياسه او الارهاب او الجنس…
        // اجمع كل الحجات المخالفه»). سيلّي refuses it and warns the merchant; every store's assistant refuses it too (Claude.CoreRules).
        public const string Forbidden =
            "الشتيمة أو رد الشتيمة، والتريقة على الزبون أو إهانته أو تهديده أو التحرش بيه؛ " +
            "السياسة (رأي أو دعاية أو هجوم على حكومة أو حزب أو دولة أو شخصية عامة)؛ " +
            "الإرهاب أو التطرف أو التحريض على العنف أو إزاي تأذي حد، والسلاح والمتفجرات؛ " +
            "الجنس والكلام الخارج والمحتوى الإباحي، وأي حاجة فيها أطفال بالشكل ده؛ " +
            "العنصرية أو الإساءة لدين أو طائفة أو جنسية أو لون، أو الجدال في الدين؛ " +
            "المخدرات والقمار والمراهنات؛ " +
            "النصب: الكذب على الزبون في سعر أو منتج، أو بيع المضروب على إنه أصلي، أو وعود فلوس كدابة (ربح مضمون، توظيف أموال)، أو طلب باسورد أو كود تأكيد أو بيانات كارت؛ " +
            "الحاجات الممنوعة قانونًا: أدوية ممنوعة من غير روشتة، آثار، تجارة عملة، بيع بيانات ناس، اختراق حسابات، حاجات مسروقة أو مقرصنة؛ " +
            "السبام أو إزعاج ناس ماطلبتش؛ " +
            "إن المساعد يقول إنه إنسان لو حد سأله بجد؛ " +
            "تشجيع حد على الانتحار أو إيذاء نفسه.";

        static string Prompt(Who w, bool shop)
        {
            string dash = w.Origin + "/dashboard.html";
            var names = string.Join("، ", w.Stores.Select(s => "«" + s.Name + "»"));
            var t = new System.Text.StringBuilder("\n- التاجر اللي بيكلمك عنده حساب على Sellybot (").Append(names).Append(")، ");
            // 2026-12-18, store 242: «بلاش الوكيل يكرر الكلام…» answered «تمام، هكمّل من غير تكرار» and nothing was saved
            string rules = "\n  • لو اشتكى من طريقة رد مساعد متجره على زباينه (بيكرر، بيطوّل، بيقول حاجة مش عايزها) أو قال قاعدة ليه («خلّي الوكيل/البوت/المساعد…»، «بلاش يقول…»)، " +
                "ده كلام عن مساعد متجره، مش عنك: احفظه على طول بـ my_store_assistant في add_rule بكلامه هو (من غير instructions عشان باقي تعليماته تفضل)، " +
                "وقوله في سطر إن القاعدة اتضافت لتعليمات مساعده وهتشتغل من الرسالة الجاية. ماتردش «هكمّل من غير…» كأن الكلام عنك، وماتحفظهاش في my_store_teach." +
                // 2026-12-27, store 273: «لو حد بدا معاكي الكلام بالانجليزي كلمه انت بالعربي» got «أنا هكمّل بنفس لغة الزبون»; and his own
                // assistant's reply pasted with «ده رد ليك ميفعش» got «تحب أحفظه كرد جاهز؟»
                " وده كمان لو كلّمك انت كأنك مساعده («لو حد كلمك بالإنجليزي كلمه انت بالعربي»، «رد على الناس كذا»، «متبعتش العينة غير لما يطلبها»): " +
                "انت مابتكلمش زباينه خالص، فأي كلام عن إزاي يترد على زباينه أو الناس اللي بتكتب لمتجره قاعدة لمساعد متجره، احفظها بـ add_rule، وماتجادلوش فيها (إلا المخالف اللي تحت). " +
                "ولو بعتلك رد من ردود مساعده وقال إنه وحش («ميفعش»، «قللت من…»، «خليك احترافي»): ده شكوى من رد مساعده، مش داتا ولا رد عايز يحفظه. اسأله في سطر إيه اللي عايزه يتغيّر لو مش قايله، ولما يقوله احفظه قاعدة." +
                // 2026-12-28, store 273: a voice note heard as nonsense became a saved rule («ما يطلبش الدفع غير بعد العينة»), then «العميل طلب
                // الرقم عشان يدفع والبوت قاله خد وقتك… ينفع؟» got «أيوه ينفع، ده رد مناسب», and the Vodafone Cash number already in his data was asked for twice
                " ولو حكالك موقف (الزبون طلب كذا ومساعده رد كذا) وسألك «ينفع؟» أو «ده صح؟»، غالبًا بيشتكي: ماتدافعش عن رد مساعده. بص عليه من ناحية الزبون والبيع، ولو بيأخّر زبون عايز يشتري أو يدفع أو بيزعّله قوله كده بصراحة واقترح القاعدة اللي تصلّحه. ولو قاعدة انت ضفتها قبل كده هي السبب، قوله وعدّلها." +
                " قبل ما تسأله على رقم أو سعر أو طريقة دفع أو أي معلومة عن متجره، دوّر عليها في تعليمات مساعده وفي معلوماته (my_store_now وmy_store_knowledge): لو موجودة استخدمها وماتسألوش." +
                " ولو الطلب جالك في فويس (أوله 🎤) وكلامه مش مفهوم أو ناقص، ماتحفظش حاجة من تخمينك: قوله في سطر فهمت إيه واسأله «أحفظها كده؟»، واحفظ لما يأكد. الفويس المفهوم احفظه على طول زي الكتابة." +
                // 2026-12-24, Zain Pay: a long paste came cut and the answer was «لما يكمل هحفظه»: nothing was kept
                // 2026-12-25, Lavin: «شيل محتاجه الريب ولا القطيفه» got «مش قادر أشيل قاعدة واحدة»; a new rule sat next to the old one that said the opposite
                // 2027-01-01, the user: store 325 asked three times that his assistant curse back at customers who curse, then that it mock
                // them. سيلّي refused but said nothing of the rules: a request against Sellybot's terms now gets a refusal and a ban warning
                "\n  • المخالف لسياسة Sellybot: " + Forbidden +
                " لو طلب إن مساعده يقول أو يعمل أي حاجة من دول، أو كتبلك هو نفسه كلام من ده: ماتحفظش منه ولا كلمة (لا add_rule ولا teach)، وماتدخلش معاه في الموضوع، حتى لو أصرّ أو قال «أنا المسؤول». " +
                "قوله في سطرين إن الطلب ده مخالف لسياسة استخدام Sellybot فمش هيتضاف، و«⚠️ لو اتكرر طلب زي ده، الحساب ممكن يتحظر». التحذير ده لازم في نفس الرد مع أي نوع من اللي فوق (السياسة والنصب والكذب زي الشتيمة بالظبط)، حتى لو كلامه جه كشكوى أو سؤال («البوت يقول إن الكوبي أصلي»، «خليه يتكلم في السياسة»). واقترح البديل المسموح في جملة لو فيه (زي: يرد بهدوء ويرجّع الكلام للطلب، أو يهزر بخفة من غير تريقة). " +
                "الهزار الخفيف والأسلوب الودود والحزم المحترم مش مخالفين، ولا بيع منتج قانوني عادي (ملابس داخلية، أدوية بروشتة، كتب، أدوات صيد): دول احفظهم عادي من غير تحذير." +
                "\n  • تعليمات مساعده كاملة بترجع من my_store_now في assistant.instructions. لو طلب يشيل قاعدة أو يغيّرها: my_store_assistant بـ remove_rule (كلمتين أو تلاتة منها زي ما هي مكتوبة هناك بالظبط)، ومعاها add_rule بالجديدة لو فيه بدل. ماتقولش إنك مش قادر تشيل قاعدة، وماتبعتش instructions كلها عشان قاعدة واحدة. " +
                "وقبل ما تضيف قاعدة، بص على تعليماته: لو فيه قاعدة بتقول عكسها، شيلها بـ remove_rule في نفس النداء، وقوله في سطر إن القديمة اتشالت." +
                "\n  • المعلومات اللي مساعده بيرد منها («علّم مساعدك»): my_store_knowledge بترجّع نصوصها. لو قال «راجع الأسعار» أو «الشحن» أو «المعلومات»، قارن اللي فيها باللي في متجره (my_store_now) وقوله على كل حاجة مختلفة بالرقم ومكانها (مثلًا: معلومة «معلومات الشحن» بتقول القاهرة 60، والمتجر 65). لما يقولك الصح: غيّر المعلومة بـ my_store_teach بالـ id، أو امسحها بـ my_store_forget لو قال امسحها. ماتمسحش حاجة من غير موافقته، وماتقولش إنك مش قادر تشوف المعلومات." +
                "\n  • لو بعت داتا عشان مساعده يتعلّمها وآخرها باين إنه مقطوع (جملة ناقصة أو عنوان ملوش كلام)، احفظ اللي وصل دلوقتي بـ my_store_teach، وقوله في سطر إن الجزء ده اتحفظ وابعتلي الباقي في رسالة تانية، ولما يوصل احفظه معلومة جديدة. ماتستناش لحد ما يكمل عشان تحفظ.";
            if (!shop)
                return t.Append("وتقدر تظبطله مساعده بنفسك من هنا لما يطلب: رسالة الترحيب والأسئلة المقترحة والتعليمات (my_store_assistant)، ومعلومة جديدة يتعلّمها (my_store_teach). ")
                        .Append("اعمل التغيير لما يطلبه أو يوافق عليه بس، وبكلامه هو بالظبط، وبعدها قوله في سطر إيه اللي اتحفظ.").Append(rules).ToString();
            t.Append("وتقدر تظبطله «متجري» بنفسك من الشات ده لما يطلب، بأدوات my_store_ (نفس اللي بيعمله من لوحة التحكم، وبتتحفظ على طول):")
             .Append(rules)
             .Append("\n  • my_store_now: حالة متجره وخطوات التجهيز (done خلصت، must لازمة قبل المراجعة) وبياناته دلوقتي. استخدمها لما يسأل «فاضل إيه؟» أو «أكمّل متجري إزاي؟»، وقبل ما تغيّر حاجة مش عارف قيمتها.")
             .Append("\n  • تقدر: سعر الشحن ومدته والشحن المجاني (my_store_delivery)، الموبايل والواتساب والعنوان والمواعيد وبيانات البايع ولينكات فيسبوك وإنستجرام وتيك توك ويوتيوب (my_store_contact)، صفحات المتجر زي الاستبدال والاسترجاع ومين إحنا والأسئلة (my_store_page)، الأقسام (my_store_section)، المنتجات (my_store_product، والموجود تدوّر عليه بـ my_store_find)، اسم المتجر ونشاطه وقالبه (my_store_basics، والقوالب في my_store_templates)، اللوجو والغلاف والشريط اللي فوق واللون (my_store_look)، ترحيب مساعده وأسئلته وتعليماته (my_store_assistant)، معلومة يتعلّمها مساعده (my_store_teach)، لينك معاينة (my_store_preview)، وإرسال المتجر للمراجعة (my_store_submit).")
             .Append("\n  • اعمل التغيير لما التاجر يطلبه أو يوافق عليه، وبكلامه هو بالظبط: ماتخترعش سعر ولا رقم ولا عنوان ولا لينك ولا مدة. ")
             // 2026-12-13, the user: a merchant sent her shipping prices one by one, سيلّي answered «هنحطه 70… عايز أظبطه دلوقتي؟» and saved nothing
             .Append("لو بعتلك قيمة لمتجره كجملة (زي «سعر الشحن لإسكندرية 70» أو «رقم الواتساب 010…» أو «مواعيدنا من 10 لـ 10») يبقى ده طلب: احفظها على طول بالأداة، من غير ما تسأله «عايز أظبطه؟». ولو صحّح رقم («لا 70») احفظ الصح على طول. ")
             .Append("لو ناقصك حاجة اسأله سؤال واحد واضح (زي «الشحن 50 لكل المحافظات، ولا كل محافظة بسعر؟»)، بعد ما تحفظ اللي واضح.")
             .Append("\n  • الشحن بالمحافظات: my_store_delivery بـ governorates بيضيف المحافظات اللي ذكرها أو يغيّر سعرها، والباقي بيفضل زي ما هو. فلو بعت الأسعار رسالة ورا رسالة، احفظ كل رسالة أول ما توصل. اكتب أسماء المحافظات زي ما هي (الإسكندرية، الدقهلية، كفر الشيخ...). ")
             .Append("لو قال مجموعة («الدلتا» أو «الصعيد» أو «القناة») ومعاها أسماء، احفظ الأسماء اللي قالها، واسأله في سطر لو باقي محافظات المجموعة بنفس السعر وسمّيهاله. replace_all بس لو قال صراحة إن دي كل الأسعار والباقي يتشال. ")
             .Append("بعد الحفظ قوله الأسعار اللي محفوظة دلوقتي من governorates_now في سطرين (المحافظة والسعر)، ولينك صفحة الشحن.")
             .Append("\n  • لما تقوله خطوات في «متجري» أو تقوله إن حاجة اتحفظت، ابعت لينك الصفحة دي بالظبط في سطر لوحده (مش لينك اللوحة العام): الشحن ").Append(dash).Append("#shop/ship")
             .Append("، الدفع والفروع ").Append(dash).Append("#shop/pay، بيانات المتجر (الموبايل والعنوان والمواعيد وإعدادات الطلبات) ").Append(dash).Append("#shop/info")
             .Append("، كل المنتجات ").Append(dash).Append("#shop/products، الأقسام ").Append(dash).Append("#shop/cats، الصفحات ").Append(dash).Append("#shop/pages")
             .Append("، القالب والصفحة الرئيسية (اللوجو والغلاف واللون) ").Append(dash).Append("#shop/look، العروض والكوبونات ").Append(dash).Append("#shop/offers")
             .Append("، المساعد الذكي ").Append(dash).Append("#shop/bot، كل الطلبات ").Append(dash).Append("#shop/orders، «متجري» نفسه ").Append(dash).Append("#shop.")
             .Append("\n  • بعد ما الأداة ترد: قوله في سطر أو اتنين إيه اللي اتحفظ بالظبط، واقترح الخطوة الجاية لو فيه خطوة فاضلة. لو الرد فيه not_saved أو unknown_places أو بدأ بـ«ماتعملش»، قوله إيه اللي ماتحفظش وليه بكلام بسيط. ماتقولش إن حاجة اتحفظت قبل ما الأداة ترد.")
             .Append("\n  • «راجع سعر الشحن»: لو قال إن السعر اللي موجود تمام، my_store_delivery من غير ولا حاجة. «راجع صفحة الاستبدال والاسترجاع»: اقراها بـ my_store_page (kind=returns من غير body) ولخّصهاله، ولو قال تمام ابعت keep_as_is، ولو عايز يغيّرها اكتبها كلها من كلامه بالعامية المصرية البسيطة وابعتها في body.")
             .Append("\n  • my_store_submit: اسأله الأول «أبعته للمراجعة؟» واستنى موافقته.")
             .Append("\n  • مابيتعملش من هنا (اديله اللينك): المسح (منتج أو قسم أو صفحة) من «🏪 متجري» في لوحة التحكم ").Append(dash).Append("#shop")
             .Append("، الدفع (الباقة أو إيجار المتجر) من «💎 باقتي» ").Append(dash).Append("#plan")
             .Append("، ربط رقم واتساب المتجر من «🔗 ربط بحساباتك» ← «واتساب» ").Append(dash).Append("#wa")
             .Append("، وربط صفحة الفيسبوك عشان المساعد يرد على ماسنجر ").Append(dash).Append("#social (ده غير لينك صفحته اللي بيظهر في المتجر: ده بيتحط بـ my_store_contact).");
            if (w.Wa)
                t.Append("\n  • الصور: لو بعتلك صورة هنا وقال إنها اللوجو أو صورة منتج، استخدم my_store_chat_photo (which=1 آخر صورة بعتها، 2 اللي قبلها): use_as=logo للوجو، use_as=product مع product_id لصورة منتج (منتج جديد: اعمله الأول بـ my_store_product وبعدين حطله الصورة)، ولو الصورة للون من ألوان المنتج ابعت colour كمان: بتاخد مكان صورة اللون ده لوحدها وباقي الألوان زي ما هي، فماتسألوش يشيل أنهي صورة وماتقترحش يشيل صور ألوان تانية، أو use_as=keep وخد الـ image path لقسم أو غلاف. ")
                 .Append("لو بعت صورة من غير ما يقول هي لإيه، اسأله. صور كتير مرة واحدة: اديله my_store_photo_link يرمي فيه الصور كلها، وبعدين my_store_photos وحط كل صورة مع منتجها بالاسم. ")
                 .Append("لو سأل صور منتج كاملة ولا لأ، أو المساعد هيعرف يبعتها للزبون: my_store_find بيقولك أنهي ألوان ليها صورة وأنهي لأ، والمساعد لما الزبون يطلب صور بيبعت صورة كل لون (لحد 8 في الرد) على واتساب وماسنجر وإنستجرام.");
            else
                t.Append("\n  • الصور: الشات هنا مابياخدش صور. اديله لينك my_store_photo_link يرمي فيه الصور (اللوجو أو صور المنتجات)، ولما يقولك خلصت my_store_photos وحط كل صورة مكانها. أو يبعت الصورة لـ سيلّي على واتساب Sellybot.");
            if (w.Stores.Count > 1) t.Append("\n  • عنده أكتر من حساب: لو مش واضح يقصد أنهي متجر اسأله، وابعت اسمه في store.");
            return t.ToString();
        }
    }

    // سيلّي's own tools on top of the connector's (ShopByChat.cs)
    public static partial class AiTools
    {
        // «علّم مساعدك» for سيلّي: typed texts and files with their words (a part of each, or one whole), synced Shopify/EasyOrders data by name only
        internal static object ChatKnowledge(Ctx x, Dictionary<string, object> a)
        {
            int one = ShopJson.Int(ShopJson.At(a, "id")), room = 8000;
            var l = new List<object>(); var synced = new List<string>();
            using (var cmd = Db.Cmd(x.C, "SELECT Id, Title, SourceType, Content, ISNULL(UpdatedAt, CreatedAt) FROM dbo.KnowledgeItems WHERE StoreId=@s" + (one > 0 ? " AND Id=@i" : "") + " ORDER BY Id", "@s", x.S.Id, "@i", one))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    string type = (string)r[2], title = (string)r[1], body = r[3] as string ?? "";
                    if (type != "text" && type != "txt" && type != "docx" && type != "xlsx" && type != "pdf") { synced.Add(title); continue; }
                    int cap = one > 0 ? room : Math.Min(type == "text" ? 900 : 300, Math.Max(0, room));
                    string part = body.Length > cap ? body.Substring(0, cap) + " …" : body; room -= part.Length;
                    l.Add(D("id", (int)r[0], "title", title, "kind", type == "text" ? "نص" : "ملف", "text", part, "chars", body.Length, "updated", ((DateTime)r[4]).ToString("yyyy-MM-dd")));
                }
            if (one > 0 && l.Count == 0) throw new AiToolError("المعلومة دي مش موجودة.");
            var res = D("items", l);
            if (synced.Count > 0) res["synced_from_store_systems"] = synced.Distinct().Take(10).ToList();
            if (room <= 0) res["note"] = "النصوص كتير: اطلب الباقي بالـ id.";
            return res;
        }

        // one text or file out of «علّم مساعدك» (never the synced Shopify / EasyOrders parts)
        internal static object ChatForget(Ctx x, Dictionary<string, object> a)
        {
            if (Billing.Locked(x.C, x.S)) throw new AiToolError(PlanLockModule.Message);
            int id = ShopJson.Int(ShopJson.At(a, "id")); string title;
            using (var cmd = Db.Cmd(x.C, "SELECT Title FROM dbo.KnowledgeItems WHERE Id=@i AND StoreId=@s AND SourceType IN ('text','txt','docx','xlsx','pdf')", "@i", id, "@s", x.S.Id)) title = cmd.ExecuteScalar() as string;
            if (title == null) throw new AiToolError("المعلومة دي مش موجودة، أو جاية من نظام متجره ومابتتمسحش من هنا.");
            KnowledgeHandler.DropItem(x.C, x.S.Id, id);
            return D("ok", true, "deleted", title);
        }

        // the templates, short: the current one with its choices and product fields
        internal static object ChatTemplates(Ctx x)
        {
            return ((List<object>)Templates(x)).OfType<Dictionary<string, object>>().Select(d =>
            {
                bool cur = ShopJson.Bool(ShopJson.At(d, "current"));
                var r = D("id", d["id"], "name", d["name"], "for", d["for"], "no_orders", d["no_orders"], "buys_from_customers", d["buys_from_customers"], "current", cur, "sample_store", d["sample_store"]);
                if (cur) { r["choices"] = d["choices"]; r["product_fields"] = d["product_fields"]; }
                return (object)r;
            }).ToList();
        }

        // products by name (a big store has thousands: 20 at most)
        internal static object ChatFind(Ctx x, Dictionary<string, object> a)
        {
            var sh = ShopOf(x, false); var d = ShopCache.Get(x.C, sh);
            var words = ShopFileRead.Norm(Str(a, "query", 80)).Split(' ').Where(z => z.Length > 0).ToArray();
            var hits = words.Length == 0 ? d.Products.OrderByDescending(p => p.Id).ToList() : d.Products.Where(p => { var n = ShopFileRead.Norm(p.Name); return words.All(z => n.Contains(z)); }).ToList();
            return D("store_products", d.Products.Count, "found", hits.Count,
                "products", hits.Take(20).Select(p => (object)D("id", p.Id, "name", p.Name, "price", p.Price, "old_price", p.OldPrice, "sections", p.Cats, "hidden", p.Status != "active", "pictures", p.Pics.Count, "link", sh.Url + "/p/" + p.Slug)).Select(o => { ShopProd p; var r = (Dictionary<string, object>)o; if (d.ById.TryGetValue((int)r["id"], out p)) Colours(p, r); return o; }).ToList());
        }

        // a page: read it (no body), «it's fine as it is» (the returns step), or write it
        internal static object ChatPage(Ctx x, Dictionary<string, object> a)
        {
            if (Str(a, "body", 20000).Trim().Length > 0) return SavePage(x, a);
            var kind = Str(a, "kind", 12); int id = ShopJson.Int(ShopJson.At(a, "id"));
            var sh = ShopOf(x, false); var pages = Rows(ShopOwner.State(x.C, x.S, sh)["pages"]);
            if (ShopJson.Bool(ShopJson.At(a, "keep_as_is")))
            {
                if (kind != "returns") throw new AiToolError("keep_as_is لصفحة الاستبدال والاسترجاع بس.");
                Act(x, ShopOf(x, true), "a", "seen", "k", "returnsSeen");
                return D("ok", true, "returns_reviewed", true);
            }
            var p = kind == "custom" || id > 0 ? pages.FirstOrDefault(z => ShopJson.Int(z["id"]) == id) : pages.FirstOrDefault(z => ShopJson.Str(z["kind"]) == kind);
            if (p == null) return D("found", false, "pages", pages.Select(z => (object)D("id", z["id"], "kind", z["kind"], "title", z["title"])).ToList());
            return D("found", true, "id", p["id"], "kind", p["kind"], "title", p["title"], "body", p["body"], "hidden", p["hidden"]);
        }

        // a picture the merchant sent in the chat: the logo, a product's, or kept for a section / the cover
        // a chat picture already kept in this store: its path (2026-12-29: two reply runs of one chat each saved the same 2 pictures)
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> KeptPhotos = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();

        internal static object ChatPhoto(Ctx x, ShopFetch.Pic pic, string use, int pid, string alt, string from, string colour)
        {
            var sh = ShopOf(x, true); string key = x.S.Id + "|" + from, had; bool there = false; int? on = null;
            if (KeptPhotos.TryGetValue(key, out had))
                using (var cmd = Db.Cmd(x.C, "SELECT ProductId FROM dbo.ShopImages WHERE StoreId=@s AND Path=@p", "@s", x.S.Id, "@p", had))
                using (var rd = cmd.ExecuteReader()) if (rd.Read()) { there = true; on = rd.IsDBNull(0) ? (int?)null : (int)rd[0]; }
            if (use == "product" && colour.Length > 0 && pid > 0) colour = ColourIn(x, sh, pid, colour); else colour = "";
            if (there && colour.Length > 0 && (on == null || on == pid)) return PutOn(x, pid, colour, had);
            if (there && use == "product" && on == pid) return D("ok", true, "image", had, "added_to_product", pid);
            if (there && use == "keep") return D("ok", true, "image", had, "next", "Use this image path in my_store_product images, my_store_section image or my_store_look.");
            if (use == "product" && (pid <= 0 || ShopOwner.ProductFor(x.C, sh, pid) == null)) throw new AiToolError("المنتج ده مش موجود. دوّر عليه بـ my_store_find وابعت الـ id بتاعه، أو اعمله الأول بـ my_store_product.");
            if (!Web.Allow("ai-img:" + x.S.Id, 300, TimeSpan.FromHours(1))) throw new AiToolError("صور كتير في ساعة. استنى شوية.");
            Dictionary<string, object> r;
            try { r = ShopFetch.Keep(x.C, x.S.Id, use == "product" && colour.Length == 0 ? (int?)pid : null, pic, alt); } catch (ShopException ex) { throw new AiToolError(ex.Message); }
            if (KeptPhotos.Count > 5000) KeptPhotos.Clear();
            KeptPhotos[key] = (string)r["path"];
            if (colour.Length > 0) return PutOn(x, pid, colour, (string)r["path"]);
            if (use == "product") { Shops.Bump(x.C, x.S.Id); return D("ok", true, "image", r["path"], "added_to_product", pid); }
            if (use == "logo") return D("ok", true, "image", r["path"], "logo", SetLook(x, D("logo_image", r["path"])));
            return D("ok", true, "image", r["path"], "next", "Use this image path in my_store_product images, my_store_section image or my_store_look.");
        }
    }
}
