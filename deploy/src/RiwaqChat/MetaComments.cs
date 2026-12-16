// Comments on the store's Facebook Page (2026-11-29, Sellybot's own Page first): a customer comments under a post (or an ad),
// and the same assistant answers right under their comment, publicly, from the Page. Optionally (mode 2) it also sends them one
// private message on Messenger, Facebook's "private reply" to a comment, so the talk can go on in private.
//
// Flow: Meta → api/meta-webhook.ashx (object "page", entry.changes[] with field "feed", value.item "comment", verb "add")
//       → saved in dbo.MetaMessages (Channel "fbc", ChatId = the comment thread: the top comment's id; a reply to a reply we have joins its thread) → 200 right away
//       → background: wait a few seconds, answer with the thread and the post's text → POST /<thread>/comments {message}.
// The assistant can also say SKIP: a tag of a friend, an emoji, spam... gets no reply.
// The Page's own comments come back through the same webhook: ours (MsgId "c:<id>", or the same text a moment ago) are
// dropped; anything else is the owner answering by hand, and the assistant steps aside in that thread (WhatsAppBot.PauseMinutes).
// Meta needs, besides what Messenger already has:
// - the app subscribed to the Page object's "feed" field (Check / Fix below: GET/POST /<app>/subscriptions with the app token),
//   and the Page subscribed with "feed" too (MetaApp.Subscribe, while the mode isn't 0);
// - pages_manage_engagement on the Page token to comment as the Page. Without it the answer goes as a private reply instead
//   (pages_messaging, which Messenger has already), and the link's status says so.
// Settings: dbo.MetaLinks.Comments (0 = off, 1 = answer in the comment, 2 = answer + a private message), kept across a relink of
// the same Page. The platform's own stores switch it themselves (Open); a merchant's Page gets it from the admin, on the
// store's row in «ضيفنا على صفحتك» (admin.html, the user 2026-12-06), once the owner gave our account «نشاط المجتمع».
// Public replies never use the order / store tools: a thread anybody can read is no place for a customer's order or number.
// Prices never go in a public reply (the user, 2026-12-15, every account): the assistant writes the price after the PRIVATE mark, it
// goes as the private reply to that comment (whatever the mode), and the comment only says it was answered in private. The code
// checks too (HasPrice): a public text with a price in it is sent in private and a plain line takes its place.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class MetaComments
    {
        public const string Ch = "fbc";
        public const int Off = 0, InComment = 1, WithMessage = 2;
        public const string Skip = "SKIP";
        public const string PrivateMark = "[[PRIVATE]]";
        const string InPrivate = "رديت على حضرتك في رسالة خاصة على الماسنجر 👋";
        const string PageCantGet = "10903";   // Private's answer when a Page (not a person) commented

        // an amount of money in the text: «1999 جنيه», «٤٢٠ ج.م», «500 EGP», «السعر 1999», «بـ1999 بدل 2500», «ألف جنيه». A number
        // with another unit («بـ20 سم», «خلال 3 أيام») isn't one, nor is a link or a phone number.
        static readonly Regex PriceRx = new Regex(
            @"[\d٠-٩]\s*(?:ألف|الف|آلاف|الاف)?\s*(?:جنيه|جنية|جنيها|ج\s?\.\s?م|ج(?![\p{L}\p{M}])|ريال|درهم|دينار|دولار|\$|€|EGP\b|L\.?E\b|SAR\b|AED\b|USD\b|pounds?\b)" +
            @"|(?:\$|€|\bEGP|\bL\.?E\.?|\bSAR|\bAED|\bUSD)\s*[\d٠-٩]" +
            @"|(?:ألف|الف|آلاف|الاف|ألفين|الفين|مية|ميه|مائة|ميتين|متين|مليون)\s+(?:و\S+\s+)?(?:جنيه|جنية|ريال|درهم|دينار|دولار)" +
            @"|[\d٠-٩]{2,}\s*(?:بدل|بدلا من|بدلًا من)\s*[\d٠-٩]{2,}" +
            @"|(?:سعر|اسعار|أسعار|تمن|ثمن|\bprice)[^\d٠-٩\n]{0,25}[\d٠-٩]{2,}(?![\d٠-٩]|\s*(?:سم|متر|مم|كيلو|كجم|جرام|يوم|أيام|ايام|ساعة|شهر|شهور|سنة|قطعة|قطع|لون|ألوان|الوان|%|٪))" +
            @"|(?<![\p{L}\p{M}])بـ?\s?[\d٠-٩][\d٠-٩.,٬٫]+(?![\d٠-٩.,٬٫]|\s*(?:سم|متر|مم|كيلو|كجم|جرام|يوم|أيام|ايام|ساعة|شهر|شهور|سنة|سنين|قطعة|قطع|لون|ألوان|الوان|مقاس|رسالة|رد|رقم|%|٪))",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        static readonly Regex NotMoneyRx = new Regex(@"https?://\S+|(?:\+?20|0)1[0125]\d{8}", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        public static bool HasPrice(string text) { return PriceRx.IsMatch(NotMoneyRx.Replace(text ?? "", " ")); }

        // the assistant's answer → what everybody reads (Item1) and what only the commenter gets (Item2, null = nothing in private).
        // Item1 never holds a price.
        public static Tuple<string, string> Split(string raw)
        {
            raw = raw ?? ""; string pub = raw, priv = null;
            int i = raw.IndexOf(PrivateMark, StringComparison.OrdinalIgnoreCase);
            if (i >= 0) { pub = raw.Substring(0, i); priv = raw.Substring(i + PrivateMark.Length).Replace(PrivateMark, ""); }
            pub = MetaBot.Plain(pub).Trim(); priv = priv == null ? null : MetaBot.Plain(priv).Trim();
            if (string.IsNullOrEmpty(priv)) priv = null;
            if (HasPrice(pub)) { if (priv == null) priv = pub; pub = InPrivate; }
            else if (pub.Length == 0 && priv != null) pub = InPrivate;
            return Tuple.Create(pub, priv);
        }
        static readonly TimeSpan Debounce = TimeSpan.FromSeconds(4);

        // ---------- «تفاصيل» under a post of Sellybot's own Page ----------
        // The user, 2026-12-16: a clinic's Page wrote «تفاصيل» and سيلّي answered that it knows nothing about that clinic. A comment that
        // only asks for details (or how to reach us) gets our WhatsApp link, always, with no model in between. A price still goes the
        // private way (Split), and anything with a word of its own («تفاصيل ربط شوبيفاي») is سيلّي's to answer.
        static readonly HashSet<string> AskWords = new HashSet<string>(("تفاصيل التفاصيل تفاصيلكم تفاصيله تفاصيلها تفصيل تفاصل معلومات المعلومات مهتم مهتمه مهتمين تواصل التواصل للتواصل اتواصل نتواصل " +
            "details detail detailes info information interested contact").Split(' '));
        static readonly HashSet<string> FillWords = new HashSet<string>(("عايز عايزه عايزين عاوز عاوزه عاوزين محتاج محتاجه محتاجين ممكن اريد نريد ابغي ابغا حابب حابه اعرف نعرف كل كامله اكتر اكثر لو سمحت سمحتي سمحتم " +
            "من فضلك فضلكم بعد اذنك اذنكم عن العرض الخدمه الموضوع البرنامج البوت بوت في علي انا احنا يا فندم برجاء الرجاء رجاء ارسال ارسل ابعت ابعتلي ابعتولي ابعتوا لي ليا لنا ازاي كيف كيفيه معاكم معاك معكم بيكم بكم رقم الرقم " +
            "واتس واتساب الواتس الواتساب خاص الخاص السلام عليكم سيللي سيلي سيلّي sellybot selly the a about on please pls plz more i im need want send me some for").Split(' '));
        static readonly Regex MarksRx = new Regex(@"[\p{M}\u0640]", RegexOptions.Compiled), WordsRx = new Regex(@"[\p{L}\d]+", RegexOptions.Compiled);

        public static bool AsksDetails(string text)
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
        public static string DetailsAnswer(string waNumber, long rowId) { return DetailTexts[(int)(rowId % DetailTexts.Length)] + "https://wa.me/" + waNumber; }

        // the comment without the «name»: Handle puts before it
        static string Said(string body) { int i = (body ?? "").StartsWith("«") ? body.IndexOf("»: ", StringComparison.Ordinal) : -1; return i > 0 ? body.Substring(i + 3) : body ?? ""; }

        // who may switch it on by themselves: Sellybot's own store and the admin's stores. A merchant's Page: only the admin, for them
        // (MetaHandler.Act with admin = true); whatever mode is saved on the link is what Reply follows
        public static bool Open(StoreInfo s) { return s != null && (s.IsAdmin || s.Slug == SiteBot.Slug); }

        // the thread a comment belongs to: the top comment (a reply's parent_id), or the comment itself when it's on the post
        public static string Thread(string commentId, string parentId, string postId)
        {
            return string.IsNullOrEmpty(parentId) || parentId == postId ? commentId : parentId;
        }

        // the post a comment is on: the webhook's post_id, else "<page>_<post>" from the comment id "<post>_<comment>"
        public static string PostOf(string pageId, string commentId, string postId)
        {
            if (!string.IsNullOrEmpty(postId)) return postId;
            var i = (commentId ?? "").IndexOf('_');
            return i > 0 ? pageId + "_" + commentId.Substring(0, i) : null;
        }

        // one change of entry[].changes[] (the Page's feed)
        public static void Handle(SqlConnection c, StoreInfo s, MetaLink link, JsonElement change)
        {
            if (WaJson.S(change, "field") != "feed") return;
            var v = WaJson.O(change, "value");
            if (!v.HasValue) return;
            var x = v.Value;
            if ((WaJson.S(x, "item") ?? "") != "comment" || (WaJson.S(x, "verb") ?? "") != "add") return;   // posts, reactions, edits, removals
            if (link.Comments == Off) return;   // switched off: nothing of the feed is kept (a late delivery after the switch)
            string commentId = WaJson.S(x, "comment_id"), postId = WaJson.S(x, "post_id"), parentId = WaJson.S(x, "parent_id");
            var from = WaJson.O(x, "from");
            string fromId = from.HasValue ? WaJson.S(from.Value, "id") : null, fromName = from.HasValue ? WaJson.S(from.Value, "name") : null;
            string text = (WaJson.S(x, "message") ?? "").Trim();
            if (string.IsNullOrEmpty(commentId) || string.IsNullOrEmpty(fromId)) return;
            if (text.Length > 1500) text = text.Substring(0, 1500);
            string thread = Known(c, s.Id, parentId, postId) ?? Thread(commentId, parentId, postId);

            if (fromId == link.AccountId)
            {
                // the Page itself: our own reply coming back, or the owner answering by hand (the assistant then steps aside here)
                if (Ours(c, s.Id, thread, commentId, text)) return;
                Save(c, s.Id, thread, false, text.Length > 0 ? text : "[صورة/ملصق من الصفحة]", "owner:" + commentId);
                return;
            }
            if (link.Comments == Off || !link.Enabled) return;
            if (text.Length == 0) return;   // a picture or a sticker alone: nothing to answer
            long created; if (long.TryParse(WaJson.S(x, "created_time") ?? "", out created) && created > 0
                && DateTimeOffset.FromUnixTimeSeconds(created).UtcDateTime < DateTime.UtcNow.AddDays(-1)) return;   // a late delivery of an old comment
            string who = string.IsNullOrWhiteSpace(fromName) ? "" : "«" + MetaApp.Cut(fromName.Trim(), 60) + "»: ";
            long? row = Save(c, s.Id, thread, true, who + text, commentId);
            if (row == null) return;   // Meta delivered it twice
            long rowId = row.Value; int sid = s.Id; string post = PostOf(link.AccountId, commentId, postId);
            HostingEnvironment.QueueBackgroundWorkItem(ct => Reply(sid, thread, rowId, commentId, fromId, post, ct));
        }

        // the thread of the comment this one answers, when we have it. Meta's parent_id is the comment replied to: a reply under
        // our own reply (the user, 2026-12-04: «Sellybot بيع» under «بيع ولا إيجار؟» got nothing) has our reply's id there, and
        // was a new thread with no history. Ours ("c:"), the owner's ("owner:") or a customer's comment: it joins that one's thread.
        static string Known(SqlConnection c, int storeId, string parentId, string postId)
        {
            if (string.IsNullOrEmpty(parentId) || parentId == postId) return null;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 ChatId FROM dbo.MetaMessages WHERE StoreId=@s AND Channel=@ch AND MsgId IN (@p, @c, @o)",
                "@s", storeId, "@ch", Ch, "@p", MetaApp.Cut(parentId, 150), "@c", MetaApp.Cut("c:" + parentId, 150), "@o", MetaApp.Cut("owner:" + parentId, 150)))
                return cmd.ExecuteScalar() as string;
        }

        // our own reply: its comment id (saved after the POST), or the same text in this thread a moment ago (the webhook can beat the POST).
        // The text is compared without spaces and line breaks: Facebook may give them back changed, and our own reply taken for
        // the owner's would silence the assistant in this thread for 15 minutes.
        static bool Ours(SqlConnection c, int storeId, string thread, string commentId, string text)
        {
            string t = Squash(text);
            using (var cmd = Db.Cmd(c, @"SELECT TOP 20 MsgId, Body FROM dbo.MetaMessages WHERE StoreId=@s AND Channel=@ch AND ChatId=@t AND FromCustomer=0 AND
                (MsgId=@m OR ((MsgId IS NULL OR MsgId LIKE 'c:%') AND CreatedAt > DATEADD(MINUTE,-30,SYSUTCDATETIME()))) ORDER BY Id DESC",
                "@s", storeId, "@ch", Ch, "@t", MetaApp.Cut(thread, 64), "@m", "c:" + commentId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    if ((r["MsgId"] as string) == "c:" + commentId || (t.Length > 0 && Squash(r["Body"] as string).Contains(t))) return true;
            return false;
        }
        static string Squash(string x) { return Regex.Replace(x ?? "", @"\s+", ""); }

        // null = already have it (same comment id). Not in SellyChat's list: a comment thread isn't a chat you can write into there.
        public static long? Save(SqlConnection c, int storeId, string thread, bool fromCustomer, string body, string msgId)
        {
            try
            {
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.MetaMessages(StoreId, Channel, ChatId, FromCustomer, Body, MsgId) OUTPUT INSERTED.Id VALUES(@s, @ch, @c, @fc, @b, @m)",
                    "@s", storeId, "@ch", Ch, "@c", MetaApp.Cut(thread, 64), "@fc", fromCustomer, "@b", MetaApp.Cut(body, 4000), "@m", (object)MetaApp.Cut(msgId, 150) ?? DBNull.Value))
                    return Convert.ToInt64(cmd.ExecuteScalar());
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return null; }
        }

        // the post's own words, so the assistant knows what the comment is about (an hour in memory; none when Meta won't give it)
        static readonly ConcurrentDictionary<string, Tuple<string, DateTime>> Posts = new ConcurrentDictionary<string, Tuple<string, DateTime>>();
        static async Task<string> PostText(string postId, MetaLink link, string secret)
        {
            if (string.IsNullOrEmpty(postId)) return null;
            Tuple<string, DateTime> hit;
            if (Posts.TryGetValue(postId, out hit) && hit.Item2 > DateTime.UtcNow) return hit.Item1;
            string text = null;
            try
            {
                var r = await MetaApp.Call(HttpMethod.Get, Uri.EscapeDataString(postId) + "?fields=message,story", link.Token, secret);
                text = WaJson.S(r, "message", "story");
                if (text != null && text.Length > 1200) text = text.Substring(0, 1200) + "…";
            }
            catch (MetaException) { }
            if (Posts.Count > 2000) Posts.Clear();
            Posts[postId] = Tuple.Create(text, DateTime.UtcNow.AddHours(1));
            return text;
        }

        internal static async Task Reply(int storeId, string thread, long rowId, string commentId, string fromId, string postId, CancellationToken ct)
        {
            try
            {
                await Task.Delay(Debounce, ct);
                List<MetaBot.Row> rows; StoreInfo s; MetaLink link; string secret, ready = null;
                using (var c = Db.Open())
                {
                    rows = new List<MetaBot.Row>();
                    using (var cmd = Db.Cmd(c, @"SELECT TOP 30 Id, FromCustomer, Body, MsgId, CreatedAt FROM dbo.MetaMessages
                        WHERE StoreId=@s AND Channel=@ch AND ChatId=@c AND CreatedAt > DATEADD(DAY,-7,SYSUTCDATETIME()) ORDER BY Id DESC", "@s", storeId, "@ch", Ch, "@c", thread))
                    using (var r = cmd.ExecuteReader())
                        while (r.Read()) rows.Add(new MetaBot.Row { Id = (long)r["Id"], Customer = (bool)r["FromCustomer"], Body = (string)r["Body"],
                            Owner = (r["MsgId"] as string ?? "").StartsWith("owner:"), At = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc) });
                    if (rows.Count == 0 || rows[0].Id != rowId) return;                                                 // a newer comment answers everything
                    if (rows.Any(x => x.Owner && x.At > DateTime.UtcNow.AddMinutes(-WhatsAppBot.PauseMinutes))) return;   // the owner answered here by hand

                    s = Db.StoreById(c, storeId);
                    link = MetaApp.Link(c, storeId, MetaApp.Fb);
                    if (s == null || s.Status != "active" || link == null || !link.Enabled || link.Comments == Off || link.Token == null) return;
                    var k = MetaApp.ForLink(c, link);
                    if (k == null) return;
                    secret = k.Secret;
                    if (!PlanGate.Allows(c, s, MetaApp.FbFeature) || Billing.Expired(s) || Billing.LimitReached(c, s)) return;
                    // a busy post can't burn the month: per thread, per person, per Page
                    if (!Web.Allow("fbc-thread:" + s.Id + ":" + thread, 8, TimeSpan.FromHours(1)) || !Web.Allow("fbc-user:" + s.Id + ":" + fromId, 15, TimeSpan.FromHours(1))
                        || !Web.Allow("fbc-page:" + s.Id, 200, TimeSpan.FromHours(1))) return;
                    if (NoData.Empty(c, s)) return;   // nothing to answer from yet (NoData.cs): no public answer made up from nothing
                    PlanGate.Apply(c, s);
                    if (s.Slug == SiteBot.Slug && AsksDetails(Said(rows[0].Body)))
                    {
                        string wa = Billing.WaNumber(Billing.WhatsApp(c));
                        if (wa.Length > 0) ready = DetailsAnswer(wa, rowId);
                    }
                }

                ChatHandler.LoopResult res = null;
                if (ready == null) try
                {
                    string post = await PostText(postId, link, secret);
                    ChatHandler.Prepared prep;
                    using (var c = Db.Open())
                    {
                        prep = ChatHandler.Prepare(c, s, MetaBot.History(rows, new Dictionary<long, ImageBlockParam>(), s.Id + ":" + Ch + ":" + thread), Ch + ":" + thread, Note(c, s, link, post));
                        prep.OrderStore = null; prep.Extra = null;   // no order lookup or ordering in public
                    }
                    res = await ChatHandler.Run(prep);
                }
                catch (Exception ex)
                {
                    Log.Error(ex);
                    using (var c = Db.Open()) MetaApp.SetStatus(c, storeId, MetaApp.Fb, "⚠️ حصلت مشكلة وإحنا بنجهّز رد على آخر كومنت. لو اتكررت كلّم الدعم.");
                    return;
                }
                if (res != null) using (var c = Db.Open()) Db.AddUsage(c, s.Id, 1, res.In, res.CacheRead, res.CacheWrite, res.Out);
                var two = ready != null ? Tuple.Create(ready, (string)null) : Split(res.Text);
                string answer = two.Item1, inPrivate = two.Item2;
                if (answer.Length == 0 || answer.StartsWith(Skip, StringComparison.OrdinalIgnoreCase)) return;   // nothing to say to this one
                if (answer.Length > 1500) answer = answer.Substring(0, 1500);
                answer = BotWord.ForStore(s, answer);   // Sellybot's own Page: «المساعد (البوت)» (BotWord.cs)
                if (inPrivate != null) inPrivate = BotWord.ForStore(s, inPrivate);

                // the price and its details first, in private: the comment says «رديت في الخاص» only once it really went
                string privWhy = null;
                if (inPrivate != null)
                {
                    privWhy = await Private(s.Id, link, commentId, fromId, inPrivate, secret, false);
                    if (privWhy != null) answer = "ابعتلنا رسالة على الماسنجر وهنقولك السعر وكل التفاصيل على طول 👋 " + MetaApp.ChatUrl(link);
                }

                long? mine;
                using (var c = Db.Open()) mine = Save(c, s.Id, thread, false, answer, null);   // before posting: the webhook may bring it back first
                string failed = null, posted = null; bool noRight = false;
                try
                {
                    var r = await MetaApp.Call(HttpMethod.Post, Uri.EscapeDataString(thread) + "/comments", link.Token, secret, new { message = answer });
                    posted = WaJson.S(r, "id");
                }
                catch (MetaException ex) { noRight = NoRight(ex); failed = ex.Message; }

                bool dm = link.Comments == WithMessage && posted != null && inPrivate == null;   // the price in private took the hello's place
                if (posted == null && noRight && inPrivate == null) dm = true;   // can't comment as the Page: the answer goes privately instead
                string dmFailed = privWhy == PageCantGet ? null : privWhy;
                if (dm)
                {
                    // the hello after a public answer: once per person; the answer itself (no right to comment): once per comment, Meta's own limit
                    dmFailed = posted != null ? await Private(s.Id, link, commentId, fromId, Hello(s), secret, true) : await Private(s.Id, link, commentId, fromId, answer, secret, false);
                    if (dmFailed == PageCantGet) dmFailed = "اللي كتب الكومنت صفحة مش شخص، وفيسبوك مش بيسمح برسالة خاصة لصفحة.";
                }
                using (var c = Db.Open())
                {
                    if (mine.HasValue)
                    {
                        if (posted != null) using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaMessages SET MsgId=@m WHERE Id=@id", "@m", MetaApp.Cut("c:" + posted, 150), "@id", mine.Value)) cmd.ExecuteNonQuery();
                        else if (!noRight || dmFailed != null) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.MetaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                    }
                    if (posted != null && dmFailed == null) MetaApp.SetStatus(c, s.Id, MetaApp.Fb, null);
                    else if (posted != null) MetaApp.SetStatus(c, s.Id, MetaApp.Fb, MetaApp.Cut("⚠️ الرد في الكومنت اتنشر، بس الرسالة الخاصة على الماسنجر مااتبعتتش: " + dmFailed, 400));
                    else if (posted == null && noRight)
                        MetaApp.SetStatus(c, s.Id, MetaApp.Fb, dmFailed == null
                            // a merchant's Page: the owner reads it too, and what they can fix is our account's «نشاط المجتمع» on their Page
                            ? (Open(s) ? "⚠️ فيسبوك مش مدّينا صلاحية الرد في الكومنتات (pages_manage_engagement)، فسيلّي بيرد على الكومنتات برسالة خاصة على الماسنجر. ضيف الصلاحية واربط الصفحة تاني."
                                : "⚠️ سيلّي مش قادر يرد في الكومنتات باسم الصفحة، فبيرد على أصحابها برسالة خاصة على الماسنجر. اتأكد إن حساب Sellybot على صفحتك عنده «نشاط المجتمع» (من «الوصول إلى الصفحة» ← النقط التلاتة جنب حسابنا ← «تعديل»)، والباقي علينا.")
                            : "⚠️ مقدرناش نرد على كومنت: فيسبوك مش مدّينا صلاحية الرد في الكومنتات، والرسالة الخاصة كمان مااتبعتتش: " + dmFailed);
                    else if (failed != null) MetaApp.SetStatus(c, s.Id, MetaApp.Fb, MetaApp.Cut("⚠️ آخر رد على كومنت مااتنشرش: " + failed, 400));
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Log.Error(ex); }
        }

        // a missing permission (rather than a deleted comment, a blocked person, Facebook being busy...)
        static bool NoRight(MetaException ex) { return ex.Code == 10 || ex.Code == 3 || (ex.Code >= 200 && ex.Code < 300); }

        // the private message after a public answer (mode 2): it opens a Messenger chat the assistant carries on as usual
        static string Hello(StoreInfo s)
        {
            return "أهلًا 👋 رديت على كومنتك على صفحة " + (s.Slug == SiteBot.Slug ? "Sellybot" : s.Name) + ". لو حابب نكمّل هنا أو عندك أي سؤال تاني، اكتبلي وأنا معاك.";
        }

        // Facebook's private reply to a comment: one message per comment, within 7 days. It lands in the person's Messenger;
        // kept in their Messenger chat (Meta gives back their Page-scoped id) so the assistant knows what was said when they answer.
        // null = sent (or sent before), otherwise why not. perPerson: not again to someone who got one for an earlier comment.
        static async Task<string> Private(int storeId, MetaLink link, string commentId, string fromId, string text, string secret, bool perPerson)
        {
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.MetaMessages WHERE StoreId=@s AND Channel=@ch AND MsgId LIKE @m", "@s", storeId, "@ch", MetaApp.Fb,
                "@m", "pr:" + fromId + ":" + (perPerson ? "%" : commentId)))
                if ((int)cmd.ExecuteScalar() > 0) return null;
            try
            {
                var r = await MetaApp.Call(HttpMethod.Post, Uri.EscapeDataString(link.AccountId) + "/messages", link.Token, secret,
                    new { recipient = new { comment_id = commentId }, message = new { text = text.Length > 1900 ? text.Substring(0, 1900) : text } });
                string psid = WaJson.S(r, "recipient_id");
                using (var c = Db.Open())
                    if (!string.IsNullOrEmpty(psid))
                        try
                        {
                            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.MetaMessages(StoreId, Channel, ChatId, FromCustomer, Body, MsgId) VALUES(@s, @ch, @c, 0, @b, @m)",
                                "@s", storeId, "@ch", MetaApp.Fb, "@c", MetaApp.Cut(psid, 64), "@b", MetaApp.Cut(text, 4000), "@m", MetaApp.Cut("pr:" + fromId + ":" + commentId, 150)))
                                cmd.ExecuteNonQuery();
                        }
                        catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }
                return null;
            }
            // a Page commented (as a Page): Facebook never lets a Page get a private reply (#10903). For the hello after a public
            // answer that's nothing wrong with the link, so no warning on the admin's card (the user, 2026-12-05). When the
            // private message was the answer itself (no right to comment), it still says why it didn't go.
            catch (MetaException ex) when (ex.Code == 10903 && perPerson) { return null; }
            catch (MetaException ex) when (ex.Code == 10903) { return PageCantGet; }
            catch (MetaException ex) { return ex.Message; }
        }

        static string PageName(StoreInfo s, MetaLink link)
        {
            return !string.IsNullOrWhiteSpace(link.Name) ? link.Name.Trim() : s.Slug == SiteBot.Slug ? "Sellybot" : s.Name;
        }

        static string Note(SqlConnection c, StoreInfo s, MetaLink link, string post)
        {
            var sb = new StringBuilder("دي مش محادثة خاصة: ده كومنت علني تحت بوست على صفحة المتجر على فيسبوك، وردّك هيتنشر رد على الكومنت باسم الصفحة والكل هيشوفه:\n")
                .Append("- رد قصير: من سطر لـ 3 سطور، ودود وبنفس لهجة الكومنت.\n")
                .Append("- كلام عادي من غير أي تنسيق: من غير نجوم ولا # ولا جداول.\n")
                .Append("- كل كومنت مكتوب قبله اسم صاحبه بين «»، وممكن تناديه باسمه الأول (ولو ده اسم صفحة نشاط، ناديه باسم النشاط) مكتوب عادي من غير «» حواليه، ومن غير اسمك في أول ردّك.\n")
                .Append("- الاسم ده اسم اللي كتب الكومنت، مش موضوع سؤاله، حتى لو اسم عيادة أو شركة أو متجر: هو بيسأل عنّا وعن اللي في البوست. ممنوع ترد بمعلومات عن نشاطه هو، ولا تقول إن ماعندكش معلومات عنه، ولا تقوله يتواصل معاه.\n")
                .Append("- ماتطلبش ولا تكتب أي بيانات شخصية هنا (موبايل، عنوان، إيميل، تفاصيل أوردر أو حساب). لو محتاج حاجة زي دي أو الكلام محتاج تفاصيل كتير، قوله يبعت رسالة للصفحة على الماسنجر: ")
                .Append(MetaApp.ChatUrl(link)).Append("\n")
                .Append("- ممنوع نهائيًا تكتب في الكومنت أي سعر أو مبلغ (سعر منتج أو باقة، قبل أو بعد الخصم، شحن، عربون)، حتى لو السعر مكتوب في البوست أو في تعليماتك أو في كومنت قبل كده. ")
                .Append("لو الكومنت بيسأل عن السعر (بكام، السعر، تفاصيل، الأسعار...) أو ردّك محتاج سعر، اكتب جزئين: الأول الرد العلني من غير أي رقم سعر (زي: رديت على حضرتك في الخاص. ولو تعليماتك فيها جملة محددة للرد على الكومنتات، اكتبها هي بالحرف)، وبعده سطر فيه ").Append(PrivateMark)
                .Append(" لوحده، وبعده الرسالة الخاصة اللي هتتبعت لصاحب الكومنت لوحده على الماسنجر.\n")
                .Append("- الرسالة الخاصة: سلّم عليه، وقول السعر بوضوح من الداتا اللي عندك للمنتج اللي في البوست أو اللي سأل عليه، ومعاه أهم التفاصيل، وبعدها سؤال واحد يكمّل بيه. قول السعر فيها على طول ماتأجلوش لسؤال، حتى لو تعليماتك بتقول تسأل الأول. لو مش واضح أنهي منتج، قول أسعار أقرب منتجات للبوست، ولو مفيش سعر عندك قول كده واسأله عايز أنهي منتج. ماتخترعش سعر.\n")
                .Append("- لو هتقول في الكومنت إنك رديت في الخاص، لازم تكتب الرسالة الخاصة بعد ").Append(PrivateMark).Append(" في نفس الرد. من غير الجزء ده مفيش رسالة فيها الرد بتتبعت.\n")
                .Append("- لو الكومنت مش محتاج رد (منشن لصحابه بس، إيموجي، شكر قصير من غير سؤال، كلام مالوش علاقة بالمتجر، سبام أو شتيمة)، اكتب كلمة ").Append(Skip).Append(" لوحدها ومن غير أي حاجة تانية.\n")
                .Append("- لو الكومنت فيه اسم الصفحة نفسها (").Append(PageName(s, link)).Append(") أو منشن ليها، يبقى بيكلّمنا إحنا، مش بيعمل منشن لصحابه: رد عليه.\n")
                .Append("- لو آخر رد مننا هنا كان سؤال (زي «بيع ولا إيجار؟») والكومنت ده بيجاوبه، حتى لو بكلمة واحدة، يبقى ده جواب: كمّل معاه على أساسه وماتكتبش ").Append(Skip).Append(".\n")
                .Append("- لو فيه رد في الكومنتات من الصفحة نفسها (صاحب الصفحة رد بنفسه)، كمّل على كلامه وماتناقضهوش.");
            if (s.Slug == SiteBot.Slug)
            {
                string support = Billing.WaNumber(Billing.WhatsApp(c));
                sb.Append("\n- مافيش هنا فورمز ولا بتشوف حساب حد. بدلهم ابعت اللينك: حساب جديد وتجربة مجانية https://sellybot.online/dashboard.html?signup=1 ، والأسعار https://sellybot.online/pricing.html")
                  .Append(support.Length > 0 ? " ، وللتواصل معانا والتفاصيل ولأي مشكلة في حساب أو دفع الواتساب https://wa.me/" + support : "").Append(".");
                if (support.Length > 0) sb.Append("\n- لو عايز تفاصيل أو يتواصل أو كلامه مش واضح، رد عليه بسطر واحد: يتواصل معانا على الواتساب https://wa.me/").Append(support)
                    .Append(" وهنقوله كل حاجة. ماتسألوش «تفاصيل عن إيه؟»، وماتقولش مش فاهم أو مش عندي معلومات. (لو السؤال عن السعر، امشي على قاعدة السعر اللي فوق.)");
                // the user, 2026-12-02 («عايزين نعمل إعلام مول» got «برّه نطاق Sellybot»): every business is a customer here
                sb.Append("\n- أي صاحب نشاط كاتب عن شغله أو عايز يكبّره، حتى لو طالب حاجة مش بنعملها بالظبط (إعلانات، طباعة، تصميم، مندوبين)، ده عميل: رد عليه وماتكتبش ").Append(Skip)
                  .Append(". اكتب زي واحد من فريق Sellybot بيرد بنفسه: كلمة ترحيب باسمه، وبعدها إزاي نوصّله لنفس الهدف (متجر باسمه يعرض فيه منتجاته، والمساعد يرد على زباينه 24 ساعة)، وخطوة واحدة. من غير «برّه نطاقنا» ولا «مش من خدماتنا» ولا أي نفي في أول الرد.");
            }
            if (!string.IsNullOrWhiteSpace(post)) sb.Append("\n\nالبوست اللي الكومنتات تحته:\n«").Append(post.Trim()).Append("»");
            return sb.ToString();
        }

        // ---------- the admin's card: is everything Meta needs in place? ----------
        public class Step { public bool Ok; public string Text, Fix; }

        public static async Task<List<Step>> Check(MetaLink link, MetaCreds k)
        {
            var steps = new List<Step>();
            string app = k.AppId + "|" + k.Secret;
            // 1. the Page token's permissions
            try
            {
                var r = await MetaApp.Call(HttpMethod.Get, "debug_token?input_token=" + Uri.EscapeDataString(link.Token), app, null);
                var scopes = new HashSet<string>();
                var data = WaJson.O(r, "data"); JsonElement arr;
                if (data.HasValue && data.Value.TryGetProperty("scopes", out arr) && arr.ValueKind == JsonValueKind.Array)
                    foreach (var x in arr.EnumerateArray()) if (x.ValueKind == JsonValueKind.String) scopes.Add(x.GetString());
                bool eng = scopes.Contains("pages_manage_engagement"), msg = scopes.Contains("pages_messaging");
                steps.Add(new Step { Ok = eng, Text = eng ? "صلاحية الرد في الكومنتات (pages_manage_engagement) موجودة."
                    : "ناقص صلاحية الرد في الكومنتات (pages_manage_engagement): من غيرها سيلّي بيرد برسالة خاصة على الماسنجر بدل الكومنت. ضيفها في تطبيق Meta، وبعدين اربط الصفحة تاني (الخطوات تحت).", Fix = eng ? null : "perm" });
                steps.Add(new Step { Ok = msg, Text = msg ? "صلاحية الرسايل الخاصة (pages_messaging) موجودة." : "ناقص صلاحية الرسايل (pages_messaging)." });
            }
            catch (MetaException ex) { steps.Add(new Step { Ok = false, Text = "مقدرناش نقرا صلاحيات الصفحة: " + ex.Message }); }
            // 2. the app listens to Pages' feed (comments)
            try
            {
                var fields = await AppFields(k);
                bool feed = fields != null && fields.Contains("feed");
                steps.Add(new Step { Ok = feed, Text = feed ? "تطبيق Sellybot مشترك في كومنتات الصفحات (feed)."
                    : "تطبيق Sellybot مش مشترك في كومنتات الصفحات (feed) لسه. دوس «اشترك في الكومنتات» وإحنا نعملها، أو من تطبيق Meta بنفسك: افتح Webhooks، واختار Page، واعمل Subscribe على feed.", Fix = feed ? null : "app" });
            }
            catch (MetaException ex) { steps.Add(new Step { Ok = false, Text = "مقدرناش نقرا اشتراكات التطبيق: " + ex.Message, Fix = "app" }); }
            // 3. the Page sends its feed to the app
            try
            {
                var r = await MetaApp.Call(HttpMethod.Get, Uri.EscapeDataString(link.AccountId) + "/subscribed_apps", link.Token, k.Secret);
                bool feed = false; JsonElement data;
                if (r.TryGetProperty("data", out data) && data.ValueKind == JsonValueKind.Array)
                    foreach (var a in data.EnumerateArray())
                    {
                        if ((WaJson.S(a, "id") ?? "") != k.AppId) continue;
                        JsonElement f;
                        if (a.TryGetProperty("subscribed_fields", out f) && f.ValueKind == JsonValueKind.Array)
                            feed = f.EnumerateArray().Any(y => y.ValueKind == JsonValueKind.String && y.GetString() == "feed");
                    }
                steps.Add(new Step { Ok = feed, Text = feed ? "الصفحة بتبعت كومنتاتها لـ Sellybot." : "الصفحة لسه مش بتبعت كومنتاتها. دوس «اشترك في الكومنتات».", Fix = feed ? null : "page" });
            }
            catch (MetaException ex) { steps.Add(new Step { Ok = false, Text = "مقدرناش نقرا اشتراك الصفحة: " + ex.Message, Fix = "page" }); }
            return steps;
        }

        // the fields Sellybot's app gets for the Page object (null = no Page subscription at all), and where they go
        static Task<HashSet<string>> AppFields(MetaCreds k) { return AppFields(k, _ => { }); }
        static async Task<HashSet<string>> AppFields(MetaCreds k, Action<string> callback)
        {
            var r = await MetaApp.Call(HttpMethod.Get, Uri.EscapeDataString(k.AppId) + "/subscriptions", k.AppId + "|" + k.Secret, null);
            JsonElement data;
            if (!r.TryGetProperty("data", out data) || data.ValueKind != JsonValueKind.Array) return null;
            foreach (var o in data.EnumerateArray())
            {
                if ((WaJson.S(o, "object") ?? "") != "page") continue;
                callback(WaJson.S(o, "callback_url"));
                var set = new HashSet<string>(); JsonElement f;
                if (o.TryGetProperty("fields", out f) && f.ValueKind == JsonValueKind.Array)
                    foreach (var y in f.EnumerateArray())
                    {
                        var n = y.ValueKind == JsonValueKind.String ? y.GetString() : WaJson.S(y, "name");
                        if (!string.IsNullOrEmpty(n)) set.Add(n);
                    }
                return set;
            }
            return null;
        }

        // Adds "feed" to the app's Page webhook (keeping every field it has, and its callback URL; Meta checks the URL with our verify
        // token on the spot), then subscribes the Page with feed. null = done, otherwise why not.
        public static async Task<string> Fix(MetaLink link, MetaCreds k, string hookUrl, string verifyToken)
        {
            try
            {
                string had = null;
                var fields = await AppFields(k, u => had = u) ?? new HashSet<string> { "messages", "messaging_postbacks", "message_echoes" };
                if (!fields.Contains("feed"))
                {
                    fields.Add("feed");
                    // the callback the app already has (Messenger works through it); ours only when the app has none yet
                    string cb = !string.IsNullOrEmpty(had) ? had : hookUrl;
                    if (string.IsNullOrEmpty(cb)) return "مقدرناش نعرف لينك الـ Webhook. اعملها من تطبيق Meta بنفسك: افتح Webhooks، واختار Page، واعمل Subscribe على feed.";
                    await MetaApp.Call(HttpMethod.Post, Uri.EscapeDataString(k.AppId) + "/subscriptions?object=page&callback_url=" + Uri.EscapeDataString(cb)
                        + "&fields=" + Uri.EscapeDataString(string.Join(",", fields)) + "&include_values=true&verify_token=" + Uri.EscapeDataString(verifyToken),
                        k.AppId + "|" + k.Secret, null);
                }
            }
            catch (MetaException ex) { return "فيسبوك ماوافقش نضيف الكومنتات لتطبيق Sellybot: " + ex.Message + " اعملها من تطبيق Meta بنفسك: افتح Webhooks، واختار Page، واعمل Subscribe على feed."; }
            return await MetaApp.Subscribe(MetaApp.Fb, link.AccountId, link.Token, k.Secret, true);
        }

        // for the card: threads that commented and the answers posted in the last 7 days
        public static Dictionary<string, object> Counts(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, @"SELECT COUNT(DISTINCT CASE WHEN FromCustomer=1 THEN ChatId END), ISNULL(SUM(CASE WHEN FromCustomer=0 AND MsgId LIKE 'c:%' THEN 1 ELSE 0 END),0)
                FROM dbo.MetaMessages WHERE StoreId=@s AND Channel=@ch AND CreatedAt > DATEADD(DAY,-7,SYSUTCDATETIME())", "@s", storeId, "@ch", Ch))
            using (var r = cmd.ExecuteReader())
            {
                r.Read();
                return new Dictionary<string, object> { { "threads7d", Convert.ToInt32(r[0]) }, { "replies7d", Convert.ToInt32(r[1]) } };
            }
        }
    }
}
