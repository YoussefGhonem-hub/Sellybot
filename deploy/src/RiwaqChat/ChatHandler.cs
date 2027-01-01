// api/chat.ashx?store=<slug> — the public chat. Each store gets its own data, bot name, welcome and monthly limit.
// - GET  -> {ok, name, botName, welcome}  (used by the page to set itself up)
// - POST -> {messages:[...]} streams the reply as SSE (same chunk shape the page already reads)
// The Anthropic key stays in web.config; the system prompt is always built here, never taken from the browser.
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public class ChatHandler : HttpTaskAsyncHandler
    {
        const int MaxUserChars = 600;
        const int MaxHistory = 12;
        const string Oops = "حصلت مشكلة صغيرة 😕 جرّب تاني بعد شوية.";

        // The owner's (or the team's) own messages in a channel's history (WhatsApp, Messenger, Instagram, Telegram) go in as the store's
        // turn, next to the assistant's, so they are marked: without it the assistant took them for its own words, «corrected» them and
        // apologised for them, and asked again what the owner had settled (2026-12-11, «لافين فاشون»: «تم الحجز» called «غلط»).
        public const string OwnerMark = "[صاحب المتجر كتب بنفسه]";
        public static string OwnerSaid(string body) { return OwnerMark + " " + body; }
        public const string OwnerNote = "\n- الرسايل اللي أولها " + OwnerMark + " مش من كلامك: ده صاحب المتجر (أو فريقه) رد بنفسه. كلامه هو الصح: كمّل عليه، وماتصحّحوش ولا تعتذر عنه ولا تناقضه، وماتسألش تاني عن حاجة هو جاوبها. " +
            "لو قال إن الطلب اتسجّل أو اتحجز أو اتشحن، يبقى ده اللي حصل: ماتسجّلوش تاني ولا تطلب من الزبون يأكّد تاني. لو بعت صور، الصور وصلت للزبون. " +
            // 2026-12-22, Lavin: the owner wrote «الأسود متاح في الكبير» / «وافق على 360» / «مقاس واحد لحد 90 كيلو» and the assistant went on with the old text
            "اللي قاله عن متاح أو خلصان، سعر اتفق عليه، مقاس، أو ميعاد هو آخر كلام وأصح من أي نص أو أداة في نفس المحادثة. ولو هو اللي ماسك الكلام (طلب عنوان، بيكلّم الزبون عن شحنة أو فلوس، قال «لحظة» أو «هتأكد»)، ماتكمّلش مكانه: رد بس على سؤال الزبون الجديد لو ليه إجابة، من غير ما تعيد خطوة هو عملها. وماتكتبش العلامة دي ولا أي ملاحظة بين قوسين [ ] في ردك." + OfferNote;

        // 2027-01-01, daily review (Lavin, 5+ chats): the owner's «ابعت عرض» «السوت الريب بـ 350» is saved in the chat as the store's turn, and the
        // assistant went on quoting the product's 400, once «أنا ما قلتش 350» to a customer answering that very offer, and the sale was lost.
        // An offer message starts with «📷 [صورة العرض]» (Offers.Kept) or ends with its «وقف» line (Offers.Footer, old and new wording)
        public const string OfferNote = "\n- رسالة في المحادثة أولها «📷 [صورة العرض]» أو آخرها سطر فيه كلمة «وقف» هي رسالة بعتها المتجر نفسه للزبون ده، عرض أو تذكير (مش ردك، ومش نص قديم): " +
            "السعر والهدية والمدة اللي فيها هي الصح للزبون ده وأصح من أداة المنتجات ومن أي نص، طول ما مدة العرض المكتوبة فيها ماخلصتش. لو طلب بالعرض، اديهوله بسعره، وماتقولش أبدًا «ماقلتش كده» أو إن السعر غير كده. " +
            "لو هتسجّل الأوردر والأداة حسبت سعر غير سعر العرض، اكتب في ملاحظة الأوردر «بسعر العرض …» وقول للزبون إن سعر العرض هو اللي هيتحسب، ولو معاك أداة " + Handoff.ToolName + " ناديها عشان صاحب المتجر يظبطه. ولو مدة العرض خلصت، قوله بلطف إن العرض خلص وقوله السعر دلوقتي.";

        // 2026-12-22, Lavin: «[تحذير: الرد ده مش مبني على تعليمات واضحة…]» and «[الرد هنا بيتكتب بالعربي المصري…]» reached customers: the model copied
        // OwnerMark's [ ] form to write itself a note. A whole line in [ ] is dropped (a [text](link) is not a whole line).
        static readonly System.Text.RegularExpressions.Regex NoteLine = new System.Text.RegularExpressions.Regex(@"^[ \t]*\[[^\]\n]{4,300}\][ \t]*(\r?\n|$)", System.Text.RegularExpressions.RegexOptions.Multiline);
        // 2026-12-26, daily review: an English note to itself in ( ) inside an Arabic reply reached a customer, and a reply that was only
        // «[» went out. A ( ) with nothing but ASCII inside, 3 words or more and a word about the reply or the chat itself
        // (response, owner, tool, context…) is the model talking to itself: dropped. Product words in brackets stay («(Free Size)», «(XL)»,
        // «(Oversize Fit)»: fewer words, no such word). Whatever is left with no letter or digit is no reply at all, "" (a reply that was only
        // a note too, which used to go out as it was): the empty-reply path asks again (EmptyReply.cs).
        static readonly System.Text.RegularExpressions.Regex NoteParen = new System.Text.RegularExpressions.Regex(@"[ \t]*\(([\x20-\x27\x2A-\x7E]{3,300})\)");
        static readonly System.Text.RegularExpressions.Regex NoteWord = new System.Text.RegularExpressions.Regex(@"\b(respon\w*|repl(y|ies|ied|ying)\b|acknowledg\w*|notes?\b|customers?\b|owners?\b|assistants?\b|tools?\b|internal\w*|needed\b|context\w*|translat\w*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        public static string Tidy(string t)
        {
            t = (t ?? "").Replace(OwnerMark, "");
            var u = NoteLine.Replace(t, "");
            var v = NoteParen.Replace(u, m => m.Groups[1].Value.IndexOf('/') < 0 && m.Groups[1].Value.IndexOf("www.", StringComparison.OrdinalIgnoreCase) < 0   // a link in ( ) stays, whatever words its path has
                && System.Text.RegularExpressions.Regex.Matches(m.Groups[1].Value, "[A-Za-z]{2,}").Count >= 3 && NoteWord.IsMatch(m.Groups[1].Value) ? "" : m.Value);
            if (v != u) u = System.Text.RegularExpressions.Regex.Replace(v, @"(\r?\n[ \t]*){3,}", "\n\n");   // a note on its own line leaves no hole
            // an emoji alone («🌷» to a thank-you) is a reply; only brackets, dots and spaces are not
            return u.Any(ch => char.IsLetterOrDigit(ch) || char.IsSurrogate(ch) || char.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.OtherSymbol) ? u.Trim() : "";
        }

        // Customer care, the same rules on every channel. In Lavin's 377 chats (2026-12-11) the assistant told customers on the store's own
        // WhatsApp to «كلّم خدمة العملاء» or sent them that very number, said «مالكش طلب» about orders the owner had made by hand, asked again
        // and again for an order number nobody has, called a courier's message fake and refused cancellations. web = the site chat.
        public static string CareNote(StoreInfo s, List<ExtraTool> extra, bool web = false)
        {
            if (s == null) return "";
            string details = Details.Note(s);   // «تفاصيل» and nothing else (Details.cs)
            if (s.Slug == SiteBot.Slug) return details;
            if (ShopBooking.IsClinicStore(s.Id)) return details + ShopBooking.CareNote(extra != null && extra.Any(x => x.Def.Name == Handoff.ToolName), web);   // no orders, couriers or returns
            bool ho = extra != null && extra.Any(x => x.Def.Name == Handoff.ToolName);
            bool late = extra != null && extra.Any(x => x.Def.Name == OrderDelay.ToolName);
            string tell = ho ? "بلّغ فريق المتجر بأداة " + Handoff.ToolName + (web ? " (بعد ما تاخد رقم موبايله)" : "") + " وقول للزبون إنهم هيتابعوا معاه" + (web ? "" : " هنا")
                             : web ? "وجّهه لطريقة التواصل مع المتجر المكتوبة" : "قول للزبون إن فريق المتجر هيشوف رسالته ويرد عليه هنا";
            var sb = new StringBuilder(details).Append("\n\nخدمة الزباين (مهم):");
            if (!web) sb.Append("\n- المحادثة دي هي نفسها خدمة عملاء المتجر: ماتقولش للزبون «كلّم المتجر» ولا «تواصل مع خدمة العملاء» ولا تبعتله رقم واتساب أو تليفون يكلّم عليه. أي حاجة في المعلومات أو في رد أداة بتقول كده معناها هنا: ").Append(tell).Append(".");
            if (ShopTemplates.IsBuyStore(s.Id))   // «وكالة»: people selling to the store, not orders, couriers or returns
                return sb.Append("\n- الزبون هنا بيبيع للمحل: لما يقول عنده إيه وكميته تقريبًا ومنطقته، أو يطلب معاينة أو نقل أو حد يكلّمه، ").Append(tell).Append(". ماتوعدش بسعر نهائي ولا بميعاد نقل أو معاينة.")
                    .Append("\n- لو سأل عن حاجة باعها قبل كده أو فلوسها أو ميعاد اتفق عليه: ماتقولش إنك مش لاقي حاجة عنه، خد التفاصيل، وبعدين ").Append(tell).Append(".")
                    .Append("\n- شكوى (الوزن، السعر، التعامل، الميعاد): اعتذر بجملة واحدة، خد التفاصيل، وبعدين ").Append(tell).Append(". ماتدافعش عن المحل وماتلومش الزبون.").ToString();
            sb.Append("\n- لو سأل عن طلبه: دوّر عليه بالأداة لو عندك. لو مالقيتهوش ماتقولش «مالكش طلب» ولا «الطلب ده مش موجود» ولا تشكّك فيه: ممكن صاحب المتجر سجّله بإيده أو برقم تاني. ")
              .Append("ماتطلبش «رقم الأوردر» أكتر من مرة (أغلب الزباين مايعرفوهوش): اسأله مرة واحدة عن الاسم أو الرقم اللي طلب بيه وطلب امتى تقريبًا، وبعدين ").Append(tell).Append(".");
            if (late) sb.Append("\n- لو بيشتكي إن طلبه اتأخر: اعتذر بجملة واحدة، وقوله مدة التوصيل العادية لو مكتوبة، واستخدم أداة ").Append(OrderDelay.ToolName).Append(".");
            sb.Append("\n- لو بعت رسالة أو صورة من شركة شحن أو مندوب (رقم بوليصة، كود تتبع، ميعاد توصيل): دي حقيقية. ماتقولش إنها مزيفة أو مش من المتجر.")
              .Append("\n- إلغاء أو تعديل طلب (العنوان، المقاس، اللون، الميعاد) أو استرجاع أو استبدال: ماترفضش وماتقولش «مينفعش». خد التفاصيل، وبعدين ").Append(tell)
              .Append(". ماتقولش إن الطلب اتلغى أو اتعدّل إلا لو أداة أو صاحب المتجر قال كده.")
              .Append("\n- شكوى (منتج غلط أو فيه عيب، مقاس مش مظبوط، تعامل مش كويس): اعتذر بجملة واحدة، اسأل عن اللي ناقص (صورة لو فيه عيب)، وبعدين ").Append(tell).Append(". ماتدافعش عن المتجر وماتلومش الزبون ولا شركة الشحن.");
            return sb.ToString();
        }

        public override bool IsReusable { get { return true; } }

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            HttpRequest req = ctx.Request;
            HttpResponse res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (Claude.ApiKey == null) { Web.Error(res, 503, "not_configured"); return; }

            string legacySlug = Web.Setting("LegacyStore", "riwaq");
            string slug = (req.QueryString["store"] ?? legacySlug).Trim().ToLowerInvariant();
            if (slug.Length > 40) { Web.Error(res, 404, "no_store"); return; }

            // ---- the chat's look (GET) and the browser's cross-site check (OPTIONS): from memory (ChatLook) ----
            // Every page of every store website asks for this when the chat loads, even when nobody opens the chat,
            // so it mustn't be a database query each time.
            if (req.HttpMethod == "GET" || req.HttpMethod == "OPTIONS")
            {
                try
                {
                    var look = ChatLook.Get(slug, Web.Ip(req));
                    if (look == null) { Web.Error(res, 429, "rate_limited"); return; }
                    if (!look.Found && slug != legacySlug) { Web.Error(res, 404, "no_store"); return; }
                    var allowed = look.Origins;
                    // the first time the chat loads on an EasyOrders store's own link (<name>.myeasyorders.com): kept when that page is this store's (EasyOrders.LearnOrigin)
                    if (look.EoStoreId != null && Blocked(req, allowed) && await EasyOrders.LearnOrigin(slug, look.EoStoreId, req.Headers["Origin"]))
                        allowed = allowed.Concat(new[] { req.Headers["Origin"].TrimEnd('/') }).ToArray();
                    if (!Embed(req, res, allowed)) return;
                    if (look.Found && (look.Status != "active" || look.Stopped)) { Web.Error(res, 403, "store_off"); return; }
                    if (req.HttpMethod == "GET") Web.Json(res, 200, ctx.Items["shop"] == null ? look.Json : ShopBot.Look(ctx, look.Json));   // a store on SellyStore offers its own questions
                    else Web.Error(res, 405, "method");
                }
                catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error"); }
                return;
            }
            if (req.HttpMethod != "POST") { Web.Error(res, 405, "method"); return; }

            // before the database, so a flood of messages from one place never reaches it
            if (!Web.Allow("chat-m:" + Web.Ip(req), 8, TimeSpan.FromMinutes(1)) || !Web.Allow("chat-h:" + Web.Ip(req), 60, TimeSpan.FromHours(1)))
            { Web.Error(res, 429, "rate_limited"); return; }

            // ---- the chat itself (POST): the store is read fresh ----
            SqlConnection conn = null;
            StoreInfo store = null;
            try
            {
                if (Db.Configured)
                {
                    conn = Db.Open();
                    store = Db.StoreBySlug(conn, slug);
                    PlanGate.Apply(conn, store);   // what the store's plan doesn't include is off (styles, order tracking)
                }
                if (store == null && slug != legacySlug) { Web.Error(res, 404, "no_store"); return; }
                if (!Embed(req, res, store == null || store.AllowedOrigins == null ? new string[0] : store.AllowedOrigins.Split(','))) return;
                if (store != null && (store.Status != "active" || BotStop.On(store))) { Web.Error(res, 403, "store_off"); return; }   // BotStop: «وقّف ردود المساعد»
                // the chat on the owner's own website (another site's Origin, not their SellyStore page): its first answer is a real start (SellyAds.BotUsed)
                string from = req.Headers["Origin"]; bool theirSite = store != null && !string.IsNullOrEmpty(from) && !SameSite(req, from) && ctx.Items["shop"] == null;

                // ---- monthly limit per store ----
                // (a plan whose end date passed allows nothing until the super admin renews it)
                // subscription ended: the chat stops until the super admin renews it (the widget says "not available, contact the store")
                if (store != null && Billing.Expired(store)) { Web.Error(res, 403, "plan_expired"); return; }
                // the free trial is one month from signing up, once: after it the chat stops the same way until the store subscribes
                if (store != null && Billing.TrialEnded(conn, store)) { Web.Error(res, 403, "trial_ended"); return; }
                if (store != null && Billing.LimitReached(conn, store)) { Web.Error(res, 402, "limit_reached"); return; }

                // keep the store's Shopify data fresh (refreshes in the background when it is older than a few hours)
                if (store != null) { try { Shopify.RefreshIfOld(store); } catch (Exception ex) { Log.Error(ex); } }
                if (store != null) { try { EasyOrders.RefreshIfOld(store); WooCommerce.RefreshIfOld(store); Zid.RefreshIfOld(store); Salla.RefreshIfOld(store); } catch (Exception ex) { Log.Error(ex); } }

                // ---- read the conversation ----
                ArrayList incoming;
                var shopCtx = ctx.Items["shop"] as ShopFrontHandler.Ctx;   // the chat inside the store's own page (SellyStore)
                Dictionary<string, object> shopPage = null;                 // what the customer is looking at there
                string chatSid = null;   // the widget's chat session (ordering from the chat keeps its cart per session)
                try
                {
                    var input = Web.Body(req, 40000);   // 40,000: سيلّي's chat also sends what the owner's screen shows (SiteBotCommands page_do)
                    object m;
                    if (!input.TryGetValue("messages", out m) || !(m is ArrayList)) throw new Exception();
                    incoming = (ArrayList)m;
                    object sidVal; if (input.TryGetValue("sid", out sidVal)) chatSid = ChatOrders.WebSid(sidVal as string);
                    object pageVal; if (shopCtx != null && input.TryGetValue("shop", out pageVal)) shopPage = pageVal as Dictionary<string, object>;
                    object vv; if (input.TryGetValue("voice", out vv) && vv is bool && (bool)vv) ctx.Items["chatVoice"] = true;   // talking by voice (widget.js): short spoken answers
                    object sv; if (input.TryGetValue("screen", out sv) && sv is string) ctx.Items["sbScreen"] = sv;   // سيلّي in the dashboard/admin: what the page shows
                }
                catch { Web.Error(res, 400, "bad_request"); return; }

                var messages = new List<MessageParam>();
                int start = HistoryWindow.Start(incoming.Count);   // still for a few turns: the history is read from the prompt cache
                string lastRole = "", lastUser = null;
                for (int i = start; i < incoming.Count; i++)
                {
                    var item = incoming[i] as Dictionary<string, object>;
                    if (item == null) continue;
                    string role = item.ContainsKey("role") ? item["role"] as string : null;
                    string content = item.ContainsKey("content") ? item["content"] as string : null;
                    if ((role != "user" && role != "assistant") || string.IsNullOrEmpty(content)) continue;
                    if (role == "user" && content.Length > MaxUserChars) { Web.Error(res, 400, "message_too_long"); return; }
                    if (content.Length > 4000) content = content.Substring(0, 4000);
                    if (messages.Count == 0 && role != "user") continue;
                    if (role == lastRole) continue;
                    if (role == "user") { messages.Add(new UserMessageParam { Content = content }); lastUser = content; }
                    else messages.Add(new AssistantMessageParam { Content = content });
                    lastRole = role;
                }
                if (lastRole != "user") { Web.Error(res, 400, "bad_request"); return; }
                // by voice: the short-answer rule again right after the question (far up in the system prompt, Haiku kept writing paragraphs,
                // bold and links: the user 2026-12-30). Only in this request; lastUser (logs, traces) stays what was said.
                if (ctx.Items["chatVoice"] != null) messages[messages.Count - 1] = new UserMessageParam { Content = lastUser + VoiceTail };

                int maxTokens;
                if (!int.TryParse(Web.Setting("MaxReplyTokens", "1500"), out maxTokens)) maxTokens = 1500;
                if (store != null && store.Slug == SiteBot.Slug) maxTokens = Math.Max(maxTokens, 3500);   // سيلّي explains a task step by step: a long how-to must not be cut in the middle
                StoreIndex idx = null;
                // the store's own page (SellyStore): its products, shipping, offers and orders, read when asked (ShopBot.cs).
                // While it's open it is THE store: no Shopify / EasyOrders data, ordering or order tracking next to it (Claude.StorePrompt).
                var shop = ShopBot.For(conn, store, shopCtx != null && shopCtx.Preview);
                string system = store == null ? Claude.LegacyPrompt() : Claude.StorePrompt(conn, store, out idx, shop != null);
                var sysBlocks = new List<TextBlockParam> { new TextBlockParam { Text = system, CacheControl = new CacheControlEphemeral() } };
                // ordering from the chat (Shopify): its instructions + this chat's order so far, after the cached prompt
                var octx = store == null || shop != null ? null : ChatOrders.ForChannel(conn, store, chatSid, Web.Ip(req));
                if (octx != null) sysBlocks.Add(new TextBlockParam { Text = ChatOrders.PromptPart(store) + "\n\n" + ChatOrders.StateNote(octx) });
                ShopData sd = null;   // also for the product cards under the reply (ChatCards.cs)
                if (shop != null)
                {
                    sd = ShopCache.Get(conn, shop);
                    sysBlocks.Add(new TextBlockParam { Text = ShopBot.Prompt(conn, store, shop, sd, null) + ShopBot.PageNote(sd, shopPage) });
                }
                else if (store != null && octx == null) sysBlocks.Add(new TextBlockParam { Text = ChatOrders.NoOrderNote(store) });   // where the order is really made
                // handoff to the owner from the site chat (the assistant asks for the customer's number first)
                List<ExtraTool> extra = null;
                if (store != null && Handoff.On(conn, store)) extra = new List<ExtraTool> { Handoff.Tool(store, "web", chatSid ?? "ip:" + Web.Ip(req)) };
                if (store != null && store.Slug != SiteBot.Slug && !ShopBooking.IsClinicStore(store.Id) && !ShopTemplates.IsBuyStore(store.Id)) { if (extra == null) extra = new List<ExtraTool>(); extra.Add(OrderDelay.Tool(store, "web", chatSid ?? "ip:" + Web.Ip(req))); }   // «الأوردر اتأخر ليه؟»: the store is told at once
                if (store != null && Serials.On(conn, store)) { if (extra == null) extra = new List<ExtraTool>(); extra.Add(Serials.Tool(store, "web", chatSid ?? "ip:" + Web.Ip(req))); }   // «🔢 السيريالات والضمان»
                if (shop != null) { if (extra == null) extra = new List<ExtraTool>(); object affV = null; if (shopPage != null) shopPage.TryGetValue("a", out affV); extra.AddRange(ShopBot.Tools(store.Id, null, Web.Ip(req), shopCtx != null && shopCtx.Preview, chatSid, affV as string));   /* «المسوّقين»: the code the store page keeps */ }
                // Sellybot's own chat: forms the visitor fills inside the chat (sign up, log in, subscribe...) and their own account
                var siteBot = SiteBotActions.For(conn, ctx, store);
                if (siteBot != null) { if (extra == null) extra = new List<ExtraTool>(); extra.AddRange(siteBot.Tools); }
                if (extra != null) sysBlocks.Add(new TextBlockParam { Text = "المحادثة دي على موقع " + (ShopBooking.IsClinicStore(store.Id) ? "العيادة." : "المتجر.") + string.Concat(extra.Select(x => x.Prompt)) + CareNote(store, extra, true) });
                Earlier(conn, store, messages, sysBlocks);
                if (conn != null && store != null && store.Slug == SiteBot.Slug && Money.Visitor(ctx, conn)) sysBlocks.Add(new TextBlockParam { Text = Money.BotNote(conn) });   // dollars for a visitor outside Egypt
                if (store != null && store.Slug == SiteBot.Slug) { string hint = null; try { hint = AdVisits.ChatHint(req.UrlReferrer); } catch (UriFormatException) { } if (hint != null) sysBlocks.Add(new TextBlockParam { Text = hint }); }   // the ads' page for clinics / beauty / services
                Cache(sysBlocks);
                // after the cached blocks (they change every turn): the owner's screen and the voice rule
                if (siteBot != null && siteBot.Screen != null) sysBlocks.Add(new TextBlockParam { Text = siteBot.Screen });
                if (ctx.Items["chatVoice"] != null) sysBlocks.Add(new TextBlockParam { Text = VoiceNote });
                var parameters = new MessageCreateParams
                {
                    Model = Claude.Model,
                    MaxTokens = maxTokens,
                    CacheControl = new CacheControlEphemeral(),
                    System = sysBlocks,
                    Messages = messages,
                };
                bool orderTool = store != null && shop == null && OrderTracking.On(store);   // Shopify or EasyOrders (never next to the store's own)

                // Everything the reply needs from the database is read: the connection goes back to the pool before Claude writes.
                // A reply takes seconds, and holding a connection for it let ~100 chats at once empty the pool and stop the whole
                // site (dashboard included). The tools open their own short connections, and SaveUsage opens a new one at the end.
                if (conn != null) { conn.Dispose(); conn = null; }

                res.StatusCode = 200;
                res.ContentType = "text/event-stream; charset=utf-8";
                res.BufferOutput = false;
                res.AddHeader("X-Accel-Buffering", "no");

                long inTok = 0, outTok = 0, cacheRead = 0, cacheWrite = 0;
                bool wrote = false; var said = new StringBuilder();

                // ---- big store (search) and/or order tracking (Shopify): let Claude use its tools, then send the answer ----
                if (Claude.UseSearch(idx) || orderTool || octx != null || extra != null)
                {
                    try
                    {
                        var u = await ToolLoop(parameters, messages, Claude.UseSearch(idx) ? idx : null, orderTool ? store : null, Web.Ip(req), octx, extra);
                        inTok = u.In; cacheRead = u.CacheRead; cacheWrite = u.CacheWrite; outTok = u.Out;
                        string answer = BotWord.ForStore(store, string.IsNullOrWhiteSpace(u.Text) ? EmptyReply.Ask : u.Text);   // سيلّي on the site: «المساعد (البوت)» (BotWord.cs)
                        if (string.IsNullOrWhiteSpace(u.Text)) EmptyReply.Note(store, "web", u.Why);
                        for (int i = 0; i < answer.Length; i += 60) Send(res, answer.Substring(i, Math.Min(60, answer.Length - i)));
                        await Cards(res, store, sd, idx, answer);
                        if (siteBot != null && siteBot.Action != null) SendEvent(res, "action", siteBot.Action);   // the widget opens that form
                    }
                    catch (Exception ex) { Log.Error(ex); Send(res, Oops); Trace(store, chatSid, lastUser, ex); }
                    Done(res);
                    SaveUsage(store, inTok, cacheRead, cacheWrite, outTok); if (theirSite) SellyAds.BotUsed(store.Id);
                    return;
                }

                // ---- normal store: all data is in the prompt, stream the reply ----
                try
                {
                    await foreach (RawMessageStreamEvent ev in Claude.Client().Messages.CreateStreaming(parameters))
                    {
                        if (!res.IsClientConnected) break;
                        if (ev.TryPickContentBlockDelta(out var delta) && delta.Delta.TryPickText(out var text))
                        {
                            if (!string.IsNullOrEmpty(text.Text)) { Send(res, text.Text); said.Append(text.Text); wrote = true; }
                        }
                        else if (ev.TryPickStart(out var started))
                        {
                            inTok = started.Message.Usage.InputTokens;
                            cacheRead = started.Message.Usage.CacheReadInputTokens ?? 0;
                            cacheWrite = started.Message.Usage.CacheCreationInputTokens ?? 0;
                        }
                        else if (ev.TryPickDelta(out var md)) outTok = md.Usage.OutputTokens;
                    }
                    if (!wrote)   // no words: once more, then the neutral line (EmptyReply.cs)
                    {
                        var u = await Once(parameters, messages, true); inTok += u.In; cacheRead += u.CacheRead; cacheWrite += u.CacheWrite; outTok += u.Out;
                        if (u.Text.Length == 0) EmptyReply.Note(store, "web", u.Why);
                        Send(res, u.Text.Length > 0 ? u.Text : EmptyReply.Ask); said.Append(u.Text); wrote = true;
                    }
                    await Cards(res, store, sd, idx, said.ToString());
                }
                catch (Exception ex)
                {
                    Log.Error(ex);
                    if (!wrote) Send(res, Oops);
                    Trace(store, chatSid, lastUser, ex);
                }
                Done(res);

                SaveUsage(store, inTok, cacheRead, cacheWrite, outTok); if (theirSite) SellyAds.BotUsed(store.Id);
            }
            catch (Exception ex)
            {
                Log.Error(ex);
                if (!res.HeadersWritten) Web.Error(res, 500, "server_error");
            }
            finally
            {
                if (conn != null) conn.Dispose();
            }
        }

        public class LoopResult
        {
            public string Text, Why = ""; public long In, CacheRead, CacheWrite, Out;   // Why: each call to Claude, its tools or stop reason (read when Text is empty)
            internal void Add(Message m, string what)
            {
                In += m.Usage.InputTokens; CacheRead += m.Usage.CacheReadInputTokens ?? 0; CacheWrite += m.Usage.CacheCreationInputTokens ?? 0; Out += m.Usage.OutputTokens;
                Why += (Why.Length > 0 ? " > " : "") + (what.Length > 0 ? what : m.StopReason == null ? "?" : m.StopReason.Raw()) + " (" + m.Usage.OutputTokens + ")";
            }
        }

        // A tool a feature adds to the conversation (Restock: notify_when_back, Handoff: call_owner), with its line for the prompt
        public class ExtraTool { public Tool Def; public Func<ToolUseBlock, Task<string>> Run; public string Prompt; }

        // What one reply needs from the database (Prepare, while the caller has a connection open), then the reply itself
        // (Run, with no connection held: Claude takes seconds, and many chats at once holding connections emptied the pool).
        public class Prepared
        {
            internal MessageCreateParams Params; internal List<MessageParam> Messages; internal StoreIndex Idx;
            internal StoreInfo OrderStore; internal string Ip; internal OrderCtx Octx; internal List<ExtraTool> Extra;
        }

        // The same assistant as the site chat, without streaming (WhatsApp and other channels).
        // channelNote is added after the cached system prompt, so the prompt cache still works.
        public static async Task<LoopResult> Answer(SqlConnection conn, StoreInfo store, List<MessageParam> messages, string ip, string channelNote, List<ExtraTool> extra = null)
        {
            return await Run(Prepare(conn, store, messages, ip, channelNote, extra));
        }

        public static Prepared Prepare(SqlConnection conn, StoreInfo store, List<MessageParam> messages, string ip, string channelNote, List<ExtraTool> extra = null, bool shopPreview = false)
        {
            int maxTokens;
            if (!int.TryParse(Web.Setting("MaxReplyTokens", "1500"), out maxTokens)) maxTokens = 1500;
            if (store != null && store.Slug == SiteBot.Slug) maxTokens = Math.Max(maxTokens, 3500);   // سيلّي: long step-by-step answers
            StoreIndex idx;
            // the store's own page (SellyStore), on every channel: ShopBot.cs. While it's open it is THE store: no Shopify /
            // EasyOrders data, ordering or order tracking next to it (Claude.StorePrompt, and the callers leave out their own tools)
            var shop = ShopBot.For(conn, store, shopPreview);
            string system = Claude.StorePrompt(conn, store, out idx, shop != null);
            var sys = new List<TextBlockParam> { new TextBlockParam { Text = system, CacheControl = new CacheControlEphemeral() } };
            if (extra != null && extra.Count > 0) channelNote = (channelNote ?? "") + string.Concat(extra.Select(x => x.Prompt ?? ""));
            if (!string.IsNullOrEmpty(channelNote)) sys.Add(new TextBlockParam { Text = channelNote });
            Earlier(conn, store, messages, sys);
            // «المساعد يعرف الزبون»: who this customer is in «زبايني» (WhatsApp; "" otherwise), after the cached part
            var who = Crm.BotNote(conn, store, ip);
            if (who.Length > 0) sys.Add(new TextBlockParam { Text = who });
            // WhatsApp ("wa:<chat>"): the chat is the customer's own number, so ordering (Shopify) needs no extra code
            var octx = shop == null && ip != null && ip.StartsWith("wa:") ? ChatOrders.ForChannel(conn, store, ip, ip) : null;
            if (octx != null) sys.Add(new TextBlockParam { Text = ChatOrders.PromptPart(store) + "\n\n" + ChatOrders.StateNote(octx) });
            if (shop != null)
            {
                string own = ip != null && ip.StartsWith("wa:") ? WaChat.Digits(ip.Substring(3)) : null;
                sys.Add(new TextBlockParam { Text = ShopBot.Prompt(conn, store, shop, ShopCache.Get(conn, shop), own) });
                extra = extra == null ? new List<ExtraTool>() : new List<ExtraTool>(extra);
                extra.AddRange(ShopBot.Tools(store.Id, own, ip, shopPreview));
            }
            else if (octx == null) sys.Add(new TextBlockParam { Text = ChatOrders.NoOrderNote(store) });   // where the order is really made
            Cache(sys);
            var parameters = new MessageCreateParams { Model = Claude.Model, MaxTokens = maxTokens, CacheControl = new CacheControlEphemeral(), System = sys, Messages = messages };
            bool orderTool = shop == null && OrderTracking.On(store);   // Shopify or EasyOrders (never next to the store's own)
            return new Prepared { Params = parameters, Messages = messages, Idx = idx, OrderStore = orderTool ? store : null, Ip = ip, Octx = octx, Extra = extra };
        }

        public static async Task<LoopResult> Run(Prepared p)
        {
            var parameters = p.Params; var idx = p.Idx; var extra = p.Extra;
            if (Claude.UseSearch(idx) || p.OrderStore != null || p.Octx != null || (extra != null && extra.Count > 0))
                return await ToolLoop(parameters, p.Messages, Claude.UseSearch(idx) ? idx : null, p.OrderStore, p.Ip, p.Octx, extra);

            var r = await Once(parameters, p.Messages, false);
            if (r.Text.Length > 0) return r;
            var r2 = await Once(parameters, p.Messages, true);   // no words: once more (EmptyReply.cs)
            r2.In += r.In; r2.CacheRead += r.CacheRead; r2.CacheWrite += r.CacheWrite; r2.Out += r.Out; r2.Why = r.Why + " > " + r2.Why;
            return r2;
        }

        // one call with no tools; again = the last one came back with no words, so it is told to write
        static async Task<LoopResult> Once(MessageCreateParams first, List<MessageParam> messages, bool again)
        {
            Message resp = await Claude.Client().Messages.Create(again
                ? new MessageCreateParams { Model = first.Model, MaxTokens = first.MaxTokens, CacheControl = first.CacheControl, System = first.System, Messages = Nudged(messages) }
                : first);
            var r = new LoopResult(); r.Add(resp, "");
            var sb = new StringBuilder();
            foreach (ContentBlock block in resp.Content) if (block.TryPickText(out TextBlock t)) sb.Append(t.Text);
            r.Text = Tidy(sb.ToString());
            return r;
        }

        static List<MessageParam> Nudged(List<MessageParam> messages) { return new List<MessageParam>(messages) { new UserMessageParam { Content = EmptyReply.Again } }; }

        // Up to 3 tool rounds (data search and/or order lookup), then the answer.
        // Thinking and tool calls are echoed back unchanged, as the API requires.
        static async Task<LoopResult> ToolLoop(MessageCreateParams first, List<MessageParam> conversation, StoreIndex idx, StoreInfo orderStore, string ip, OrderCtx octx = null, List<ExtraTool> extra = null)
        {
            var tools = new List<ToolUnion>();
            if (octx != null) foreach (var t in ChatOrders.Tools(octx)) tools.Add(t);
            if (extra != null) foreach (var x in extra) tools.Add(x.Def);
            if (idx != null) tools.Add(SearchTool());
            string own = ip != null && ip.StartsWith("wa:") ? WaChat.Digits(ip.Substring(3)) : null;   // WhatsApp: the customer's own number
            if (orderStore != null) tools.Add(new Tool
            {
                Name = ShopifyAdmin.OrderToolName,
                Description = "يجيب حالة أوردر الزبون من المتجر: اتشحن ولا لأ، حالة الدفع، شركة الشحن ولينك التتبع، ومعاد التوصيل المتوقع، ولينك متابعة الأوردر لو موجود. " +
                              "برقم الأوردر والإيميل أو الموبايل اللي الطلب اتعمل بيه: التفاصيل واللينك بس لو الاتنين مطابقين لنفس الأوردر. " +
                              "برقم الموبايل لوحده (من غير رقم أوردر): أرقام الأوردرات اللي اتعملت بيه وحالاتها بس." +
                              (own != null ? " رقم واتساب الزبون معروف: من غير أي حاجة بيرجّع أوردراته هو بتفاصيلها ولينكاتها." : ""),
                InputSchema = new InputSchema
                {
                    Properties = new Dictionary<string, JsonElement>
                    {
                        ["order_number"] = JsonSerializer.SerializeToElement(new { type = "string", description = "رقم الأوردر زي ما الزبون كتبه، مثلًا 1052 أو #1052، أو رقم البوليصة / الشحنة زي HG1234567، لو قاله." }),
                        ["contact"] = JsonSerializer.SerializeToElement(new { type = "string", description = "الإيميل أو رقم الموبايل اللي الزبون قال إنه طلب بيه، زي ما كتبه." }),
                    },
                    Required = new List<string>(),
                },
            });
            var result = new LoopResult();
            var msgs = new List<MessageParam>(conversation);
            int maxRounds = octx != null || (extra != null && extra.Any(x => x.Def.Name == ShopBot.TProducts)) ? 5 : 4; // up to 3 tool rounds (4 while ordering) + the final answer
            if (extra != null && extra.Any(x => x.Def.Name.StartsWith(ShopByChat.Prefix, StringComparison.Ordinal))) maxRounds = ShopByChat.Rounds;   // سيلّي setting up a merchant's store: a picture, then the product, then a look
            if (ShopBooking.Books(extra)) maxRounds = ShopBooking.ChatRounds;   // «العيادة»: a patient's name finishing a booking got no words at all (2026-12-15)
            // a reply that comes back with no words (2026-12-11, «لافين فاشون»: a customer's «أيوه» to an order got «مقدرش أساعد في ده»;
            // 2026-12-15: on the first round too): once more and told to write, then the words it wrote next to an earlier tool call
            bool retried = false, again = false, claimed = false; string said = "", all = "";
            bool selly = extra != null && extra.Any(x => x.Def.Name.StartsWith(ShopByChat.Prefix, StringComparison.Ordinal));
            var think = selly ? ShopByChat.Thinking() : null;   // سيلّي with a merchant thinks harder (ShopByChat.Thinking); the rest as before
            for (int round = 0; round < maxRounds; round++)
            {
                bool last = round == maxRounds - 1;
                var p = new MessageCreateParams
                {
                    Model = first.Model,
                    MaxTokens = first.MaxTokens,
                    CacheControl = first.CacheControl,   // each round reads the round before it from the cache
                    System = first.System,
                    Messages = again ? Nudged(msgs) : msgs,
                    Tools = tools,
                    ToolChoice = last ? (ToolChoice)new ToolChoiceNone() : new ToolChoiceAuto(),
                };
                if (think != null) p = p with { OutputConfig = think, MaxTokens = Math.Max(first.MaxTokens, ShopByChat.ThinkTokens) };
                Message resp = await Claude.Client().Messages.Create(p);
                again = false; string used = "";

                var text = new StringBuilder();
                var assistant = new List<ContentBlockParam>();
                var toolResults = new List<ContentBlockParam>();
                foreach (ContentBlock block in resp.Content)
                {
                    if (block.TryPickText(out TextBlock t)) { text.Append(t.Text); assistant.Add(new TextBlockParam { Text = t.Text }); }
                    else if (block.TryPickThinking(out ThinkingBlock th)) assistant.Add(new ThinkingBlockParam { Thinking = th.Thinking, Signature = th.Signature });
                    else if (block.TryPickRedactedThinking(out RedactedThinkingBlock rt)) assistant.Add(new RedactedThinkingBlockParam { Data = rt.Data });
                    else if (block.TryPickToolUse(out ToolUseBlock tu))
                    {
                        used += (used.Length > 0 ? "+" : "") + tu.Name;
                        assistant.Add(new ToolUseBlockParam { ID = tu.ID, Name = tu.Name, Input = tu.Input });
                        string found;
                        if (tu.Name == Claude.SearchToolName && idx != null) found = Search.Run(idx, Arg(tu, "query"));
                        else if (octx != null && ChatOrders.ToolNames.Contains(tu.Name)) found = await ChatOrders.Run(tu.Name, tu.Input, octx);
                        else if (extra != null && extra.Any(x => x.Def.Name == tu.Name))
                        {
                            try { found = await extra.First(x => x.Def.Name == tu.Name).Run(tu); }
                            catch (Exception ex) { Log.Error(ex); found = "حصلت مشكلة. اعتذر للزبون بلطف."; }
                        }
                        else if (tu.Name == ShopifyAdmin.OrderToolName && orderStore != null)
                        {
                            try { found = await OrderTracking.Lookup(orderStore, ip, Arg(tu, "order_number"), Arg(tu, "contact"), own); }
                            catch (Exception ex) { Log.Error(ex); found = "مقدرناش نوصل لبيانات الأوردرات دلوقتي. اعتذر للزبون وانصحه يكلّم المتجر."; }
                        }
                        else found = "أداة غير معروفة.";
                        toolResults.Add(new ToolResultBlockParam { ToolUseID = tu.ID, Content = found });
                    }
                }
                result.Add(resp, used); all += "+" + used;
                if (toolResults.Count == 0)
                {
                    var final = Tidy(text.ToString());   // a reply that was only a note or «[» is no words too (2026-12-26)
                    if (final.Length == 0 && !retried) { retried = again = true; round--; continue; }
                    // 2026-12-25, Lavin: «اتضافت القاعدة لتعليمات مساعدك» with no tool called, so nothing was saved
                    if (selly && !claimed && ShopByChat.SaidSaved(final, all))
                    {
                        claimed = true; maxRounds = Math.Max(maxRounds, round + 3);
                        msgs.Add(new AssistantMessageParam { Content = assistant });
                        msgs.Add(new UserMessageParam { Content = ShopByChat.SaveFirst });
                        continue;
                    }
                    result.Text = Tidy(final.Length > 0 ? final : said); return result;
                }
                if (Tidy(text.ToString()).Length > 0) said = text.ToString().Trim();
                msgs.Add(new AssistantMessageParam { Content = assistant });
                msgs.Add(new UserMessageParam { Content = toolResults });
            }
            return result;
        }

        // Prompt cache (the user, 2026-12-10: replies cost 2.5x what the plans assumed). Three read points: the store's prompt (system[0],
        // the same for every chat), the end of the system part (this channel's notes, «متجري», the customer: the same for this chat from
        // one message to the next), and the conversation itself (the request's top-level automatic marker). Anything after a change is
        // written again; nothing before it is.
        // سيلّي from the second turn on: today's prices beat any price in its own earlier replies (SiteBot.EarlierNote)
        static void Earlier(SqlConnection conn, StoreInfo store, List<MessageParam> messages, List<TextBlockParam> sys)
        {
            if (conn == null || store == null || store.Slug != SiteBot.Slug || messages == null || messages.Count < 2) return;
            var note = SiteBot.EarlierNote(conn);
            if (note.Length > 0) sys.Add(new TextBlockParam { Text = note });
        }

        // the user talks by voice and the answer is read out (widget.js speaker, Tts.cs): the user 2026-12-30 «لما بقوله اهلا بيرد ردود
        // طويله… المفروض يرد على اد السؤال»
        const string VoiceTail = "\n\n[ملحوظة من النظام، مش من المستخدم: هو بيكلمك بصوته وردك هيتقري بصوت عالي. رد على قد السؤال بس، في جملة أو اتنين قصيرين بالعامية المصرية زي مكالمة تليفون. من غير نجوم ولا عناوين ولا قوايم ولا فقرات ولا لينكات ولا إيموجي، ومن غير ما تعرّف نفسك أو تسأله بيبيع إيه. لو ده سلام بس: «أهلاً بيك! محتاج إيه؟» وخلاص.]";
        const string VoiceNote = "المستخدم بيكلمك بصوته دلوقتي، وردك هيتقري بصوت عالي. رد على قد السؤال بالظبط، زي واحد مصري بيرد في مكالمة: جملة أو اتنين قصيرين (أقل من 30 كلمة)، إلا لو طلب شرح أو خطوات، وساعتها برضه باختصار. " +
            "لو سلّم أو قال «أهلاً» أو «إزيك»: رد السلام في جملة واحدة قصيرة واسأله محتاج إيه، زي «أهلاً بيك! محتاج إيه؟» بالظبط. متقولش «أنا سيلّي» ولا «المساعد بتاع Sellybot» ولا تسأله بيبيع إيه: هو عارفك ومستني منك سؤال، مش تعريف. " +
            "ممنوع القوايم والنقط والعناوين والجداول واللينكات والإيموجي. اكتب بالعامية المصرية زي ما بتتنطق بالظبط (دلوقتي، عايز، إزيك، كده، ليه)، مش فصحى، ومن غير كلام إنجليزي إلا الأسامي زي Sellybot. الأرقام بالكلام بالنطق المصري مش الفصحى: واحد، اتنين، تلاتة، أربعة، خمسة، ستة، سبعة، تمانية، تسعة، عشرة، حداشر، اتناشر، عشرين، تلاتين، مية، ألف (يعني «تمانية أرقام» مش «٨ أرقام» ولا «ثمانية»). اكتب الكلمات بنطقها المصري: «تلاتة» مش «ثلاثة»، «كده» مش «هكذا»، «دي» و«ده» مش «هذه» و«هذا»، «مش» مش «ليس»، «فين» مش «أين»، «إمتى» مش «متى»، «عشان» مش «لأن». الصوت اللي بيقرا ردك صوت راجل، فاتكلم عن نفسك بصيغة محايدة أو مذكر (أنا سامعك، أنا جاهز).";

        static void Cache(List<TextBlockParam> sys)
        {
            if (sys.Count > 1 && sys[sys.Count - 1].CacheControl == null) sys[sys.Count - 1] = new TextBlockParam { Text = sys[sys.Count - 1].Text, CacheControl = new CacheControlEphemeral() };
        }

        // a number counts too: the clinic tools ask for the doctor as an integer, and reading only text made every one of their calls
        // «الدكتور ده مش موجود» (found 2026-12-15: a clinic whose assistant had never made a booking)
        internal static string Arg(ToolUseBlock tu, string name)
        {
            JsonElement v;
            if (tu.Input == null || !tu.Input.TryGetValue(name, out v)) return "";
            return v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Number ? v.GetRawText() : "";
        }

        static Tool SearchTool()
        {
            return new Tool
            {
                Name = Claude.SearchToolName,
                Description = "يدوّر في بيانات المتجر (المنتجات، الأسعار، المواصفات، الشحن، السياسات، الأسئلة الشائعة) ويرجّع أقرب الأجزاء للبحث، ومع كل جزء اسم الملف وتاريخ آخر تحديث.",
                InputSchema = new InputSchema
                {
                    Properties = new Dictionary<string, JsonElement>
                    {
                        ["query"] = JsonSerializer.SerializeToElement(new { type = "string", description = "كلمات البحث: اسم المنتج أو الموضوع، ممكن بأكتر من صيغة (عربي/إنجليزي، مفرد/جمع)." }),
                    },
                    Required = new List<string> { "query" },
                },
            };
        }

        // The usage of one reply, on its own short connection (the chat's connection was given back before Claude wrote).
        static void SaveUsage(StoreInfo store, long inTok, long cacheRead, long cacheWrite, long outTok)
        {
            if (store == null) return;
            try { using (var c = Db.Open()) Db.AddUsage(c, store.Id, 1, inTok, cacheRead, cacheWrite, outTok); }
            catch (Exception ex) { Log.Error(ex); }
        }

        // The site chat's «حصلت مشكلة صغيرة» in «🩺 مشاكل الواتساب» too (the user, 2026-12-04: it said that to every question, and
        // nothing showed why): the chat as "web:<sid>", the question, and what Claude said.
        static void Trace(StoreInfo store, string sid, string question, Exception ex)
        {
            if (store == null) return;
            try { using (var c = Db.Open()) WaTrace.Add(c, store.Id, 0, "web:" + (sid ?? "?"), null, question, "ai_error", AiWatch.Detail(ex)); }
            catch (Exception e) { Log.Error(e); }
        }

        // Cross-site embedding: only the store's own sites (same-site requests carry no Origin, or our own).
        // false = already answered (403, or the browser's OPTIONS check).
        static bool Embed(HttpRequest req, HttpResponse res, string[] allowed)
        {
            string origin = req.Headers["Origin"];
            if (HttpContext.Current != null && HttpContext.Current.Items["shop"] != null) return true;   // the store's own page on SellyStore (ShopFront.cs)
            if (string.IsNullOrEmpty(origin) || SameSite(req, origin)) return true;
            if (!allowed.Contains(origin.TrimEnd('/'), StringComparer.OrdinalIgnoreCase)) { Web.Error(res, 403, "origin_not_allowed"); return false; }
            res.AddHeader("Access-Control-Allow-Origin", origin);
            res.AddHeader("Vary", "Origin");
            if (req.HttpMethod != "OPTIONS") return true;
            res.AddHeader("Access-Control-Allow-Methods", "GET, POST");
            res.AddHeader("Access-Control-Allow-Headers", "Content-Type");
            res.StatusCode = 204;
            return false;
        }

        // What the chat shows before the first message (GET): name, look, welcome, suggestions. null store = the old built-in store.
        internal static Dictionary<string, object> LookJson(StoreInfo store)
        {
            return new Dictionary<string, object>
            {
                { "ok", true },
                { "name", store == null ? "رِواق" : store.Name },
                { "botName", store == null ? "" : store.BotName },
                { "welcome", store == null ? null : store.Welcome },
                { "bubbleStyle", store == null ? "classic" : store.BubbleStyle },
                { "brandColor", store == null ? "#e8774a" : store.BrandColor }, { "chatTitle", store == null ? null : store.ChatTitle },
                { "logo", LogoHandler.Url(store) }, { "logoFit", LogoHandler.Fit(store) },   // the "logo" bubble style (StoreLogo.cs)
                { "suggestions", store == null || string.IsNullOrEmpty(store.Suggestions) ? new string[0] : store.Suggestions.Split('\n') },
            };
        }

        // another site's page whose Origin isn't on the store's list: Embed would answer 403
        static bool Blocked(HttpRequest req, string[] allowed)
        {
            string origin = req.Headers["Origin"];
            if (HttpContext.Current != null && HttpContext.Current.Items["shop"] != null) return false;
            if (string.IsNullOrEmpty(origin) || SameSite(req, origin)) return false;
            return !allowed.Contains(origin.TrimEnd('/'), StringComparer.OrdinalIgnoreCase);
        }

        static bool SameSite(HttpRequest req, string origin)
        {
            Uri o;
            return Uri.TryCreate(origin, UriKind.Absolute, out o) && string.Equals(o.Authority, req.Url.Authority, StringComparison.OrdinalIgnoreCase);
        }

        static void Send(HttpResponse res, string text)
        {
            var chunk = new Dictionary<string, object>
            {
                { "choices", new object[] { new Dictionary<string, object> { { "delta", new Dictionary<string, object> { { "content", text } } } } } }
            };
            res.Write("data: " + Web.Js.Serialize(chunk) + "\n\n");
            res.Flush();
        }

        // a named SSE event (the widget ignores names it doesn't know), e.g. "action" for Sellybot's own chat forms
        // the product cards for the links in the reply (ChatCards.cs): the store's own «متجري», else its Shopify / EasyOrders / Woo pages
        static async Task Cards(HttpResponse res, StoreInfo store, ShopData sd, StoreIndex idx, string answer)
        {
            if (store == null || store.Slug == SiteBot.Slug || string.IsNullOrEmpty(answer) || answer.IndexOf("http", StringComparison.Ordinal) < 0) return;
            try
            {
                var cards = sd != null ? ChatCards.Shop(sd, answer) : await ChatCards.Platform(idx, answer);
                if (cards.Count > 0 && res.IsClientConnected) SendEvent(res, "cards", Web.Js.Serialize(cards));
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        static void SendEvent(HttpResponse res, string name, string json)
        {
            try { res.Write("event: " + name + "\ndata: " + json + "\n\n"); res.Flush(); } catch { }
        }

        static void Done(HttpResponse res)
        {
            try { res.Write("data: [DONE]\n\n"); res.Flush(); } catch { }
        }
    }

    // The chat's look and the sites allowed to show it, per store, kept in memory for a minute.
    // Every page of every store website asks for it when the chat loads (most visitors never open the chat), so without
    // this each page view was a database query. Saving the settings in the dashboard forgets the store's copy at once;
    // other changes (the plan, a pause by the admin) show within the minute. The real chat (POST) always reads the store fresh.
    public static class ChatLook
    {
        public class Entry { public bool Found, Stopped; public string Status, EoStoreId; public string[] Origins; public Dictionary<string, object> Json; public DateTime Until; }

        static readonly ConcurrentDictionary<string, Entry> Cache = new ConcurrentDictionary<string, Entry>();
        static readonly TimeSpan Keep = TimeSpan.FromMinutes(1);
        const int MaxEntries = 20000;   // ids nobody has (someone guessing) are kept too, so they don't reach the database again
        static long nextSweep;

        // null = this visitor asked for too many stores that weren't in memory (someone guessing ids)
        public static Entry Get(string slug, string ip)
        {
            var now = DateTime.UtcNow;
            Entry e;
            if (Cache.TryGetValue(slug, out e) && e.Until > now) return e;
            if (!Web.Allow("chat-look:" + ip, 120, TimeSpan.FromMinutes(1))) return null;
            e = Load(slug);
            e.Until = now + Keep;
            Sweep(now);
            Cache[slug] = e;
            return e;
        }

        public static void Forget(string slug)
        {
            Entry e;
            if (!string.IsNullOrEmpty(slug)) Cache.TryRemove(slug.ToLowerInvariant(), out e);
        }

        static Entry Load(string slug)
        {
            StoreInfo store = null;
            if (Db.Configured)
                using (var c = Db.Open())
                {
                    store = Db.StoreBySlug(c, slug);
                    PlanGate.Apply(c, store);   // a style the plan doesn't include shows as the default
                }
            return new Entry
            {
                Found = store != null,
                Status = store == null ? null : store.Status, Stopped = BotStop.On(store),
                EoStoreId = EasyOrders.Connected(store) && !string.IsNullOrEmpty(store.EoStoreId) ? store.EoStoreId : null,   // its own link may be learnt (EasyOrders.LearnOrigin)
                Origins = store == null || store.AllowedOrigins == null ? new string[0] : store.AllowedOrigins.Split(','),
                Json = ChatHandler.LookJson(store),
            };
        }

        // drops the old copies every few minutes, and everything when someone fills it with made-up ids
        static void Sweep(DateTime now)
        {
            long due = Interlocked.Read(ref nextSweep);
            if (now.Ticks < due && Cache.Count < MaxEntries) return;
            if (Interlocked.CompareExchange(ref nextSweep, now.AddMinutes(5).Ticks, due) != due) return;   // another request is on it
            foreach (var kv in Cache) { Entry x; if (kv.Value.Until <= now) Cache.TryRemove(kv.Key, out x); }
            if (Cache.Count >= MaxEntries) Cache.Clear();
        }
    }
}
