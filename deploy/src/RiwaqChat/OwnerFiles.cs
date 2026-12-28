// «ابعت ملفاتك هنا»: a merchant sends Sellybot's own WhatsApp number a file (products, prices, shipping, returns, anything) and it is
// in their account as soon as they say where (the user, 2026-12-04: «كل حاجة تترفع للتاجر في ساعتها»; 2026-12-06: ask first, the
// file may be meant for «متجري» too, not only for the assistant):
//   • an account that can have «متجري» is asked «تحب أعمل بيه إيه؟ 1️⃣ المنتجات اللي فيه على «متجري» والمساعد يتعلّم منه برضه،
//     2️⃣ «🎓 علّم مساعدك» بس». The file waits for the answer in OwnerFileAsks (AskHours at most). «1» / «2» (or «متجري» /
//     «علّم مساعدك», «إلغاء») is taken here (Choice); anything else goes to the assistant, told what is waiting (Note), and the
//     question stays. Files sent before the answer join the same question.
//       1 → products in «متجري» (made when the account has none yet): a sheet in the ready Excel's shape (a «الاسم» and a «السعر»
//           column: the file send_products_excel sends, or any sheet like it) exactly (ShopExcel.ImportData); any other file read by
//           Claude (ShopFileRead.cs: new products only, hidden while the store is open). And the file into «🎓 علّم مساعدك» too, so
//           the assistant knows it before the store opens (once it is open it sells from the store's own rows, ShopBot).
//       2 → its words into «🎓 علّم مساعدك» only (KnowledgeHandler.AddFile: the dashboard's own checks and reading). The same file
//           name again takes the old copy's place (two copies with different prices: the assistant read both).
//     Products come without pictures: they are uploaded from the site (the reply links the products with none), the store shows
//     ours until then, and it can't go to review before (ShopOwner.Steps «pics»).
//   • an account with no «متجري» here, or a locked one: no question, as before it: a products sheet → «متجري» when the store can
//     take it, anything else → «🎓 علّم مساعدك».
//   • a merchant who answered «ظبطهولي»'s «عايزنا نظبطلك إيه؟» in the last TrialCalls.WantDays (TrialCalls.WantOf, 2026-12-12):
//     no question either: «متجري» → what «1» does (ToShop), the assistant → what «2» does, and the answer starts by saying so.
// The merchant is the store whose owner's number (Stores.OwnerPhone) sent it; a hidden (@lid) number is asked of WhatsApp first.
// Files that come together get one answer, a few seconds after the last; the file and the answer are in the chat («محادثاتي», and
// the assistant reads them there). Pictures are not taken here: the assistant says where they go.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class OwnerFiles
    {
        public const string ToolName = "send_products_excel";
        const int MaxBytes = 10 * 1024 * 1024;   // the dashboard's own limit
        const string DataLink = "https://sellybot.online/dashboard.html#data";
        const string ItemsLink = DataLink + "/items";   // «علّم مساعدك» ← «ملفاتك ونصوصك»: what was added
        const string PicsLink = "https://sellybot.online/dashboard.html#shop/nopic";
        public const string ExampleLink = "https://sellybot.online/api/files.ashx?f=sellystore-example";
        static readonly TimeSpan Quiet = TimeSpan.FromSeconds(5);   // the answer waits this long after the last file of a batch
        const int AskHours = 24;                                     // a file waits this long for «1» or «2», then it is dropped
        static readonly HashSet<string> DocTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "application/pdf", "text/csv", "text/comma-separated-values", "text/plain", "text/markdown", "application/vnd.ms-excel", "application/msword",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" };
        static readonly Dictionary<string, string> ExtOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "application/pdf", ".pdf" }, { "text/csv", ".csv" }, { "text/comma-separated-values", ".csv" }, { "text/plain", ".txt" }, { "text/markdown", ".md" },
            { "application/vnd.ms-excel", ".xls" }, { "application/msword", ".doc" },
            { "application/vnd.openxmlformats-officedocument.wordprocessingml.document", ".docx" }, { "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ".xlsx" } };

        // Asked: a file of it waits for «1» or «2»; Hidden: products came in hidden (the store is open)
        class Batch
        {
            public int Pending; public readonly List<string> Lines = new List<string>(); public bool Data, Shop, ShopLive, Hidden, Asked, Big, Acked; public string Store, Followed; public int Stores, StoreId;   // Big: the store is over ShopOwner.PicsAll products (the pictures line says so); Followed: «shop» / «bot» from «ظبطهولي» (no question asked)
            public Batch Take()
            {
                var t = new Batch { Data = Data, Shop = Shop, ShopLive = ShopLive, Hidden = Hidden, Asked = Asked, Big = Big, Store = Store, Stores = Stores, StoreId = StoreId, Followed = Followed };
                t.Lines.AddRange(Lines); Lines.Clear(); Data = Shop = ShopLive = Hidden = Asked = Big = false; Followed = null;
                return t;
            }
        }
        class Did { public string Say; public int ItemId; public bool Pending; }
        static readonly ConcurrentDictionary<string, Batch> Batches = new ConcurrentDictionary<string, Batch>();
        static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new ConcurrentDictionary<string, SemaphoreSlim>();
        static string Cut(string s, int n) { s = (s ?? "").Trim(); return s.Length > n ? s.Substring(0, n) : s; }
        static string N(int n) { return n.ToString("N0", CultureInfo.InvariantCulture); }

        // the number merchants send their files to: Sellybot's own, when it's linked ("" otherwise: the dashboard hides the line)
        static string number; static DateTime numberAt;
        public static string Number(SqlConnection c)
        {
            if (number != null && DateTime.UtcNow - numberAt < TimeSpan.FromMinutes(5)) return number;
            var site = Db.StoreBySlug(c, SiteBot.Slug);
            number = site != null && !string.IsNullOrEmpty(site.WaInstance) && !string.IsNullOrEmpty(site.WaNumber) ? WaChat.Digits(site.WaNumber) ?? "" : "";
            numberAt = DateTime.UtcNow;
            return number;
        }

        static bool IsDoc(WhatsAppBot.Incoming m)
        {
            if (m.Type == "document") return true;
            var mime = (m.Mime ?? "").Split(';')[0].Trim();
            return DocTypes.Contains(mime) || (!string.IsNullOrEmpty(m.FileName) && Extract.TypeOf(m.FileName) != null);
        }

        // WhatsAppBot.Handle, for a message to Sellybot's own number that isn't ours: true = a file, taken here
        public static bool Intercept(SqlConnection c, StoreInfo s, string key, WhatsAppBot.Incoming m, string text, int line)
        {
            if (s == null || s.Slug != SiteBot.Slug || m.FromMe || !m.HasMedia || !IsDoc(m)) return false;
            string name = Cut(Path.GetFileName(m.FileName ?? ""), 150);
            long? row = WhatsAppBot.Save(c, s.Id, key, true, "📎 ملف: " + (name.Length > 0 ? name : "من غير اسم") + (text.Length > 0 ? "\n" + text : ""), m.Id, null, line, false);
            if (row == null) return true;   // the same delivery twice
            var b = Batches.GetOrAdd(s.Id + "|" + key, _ => new Batch());
            lock (b) b.Pending++;
            int sid = s.Id; string chat = m.Chat, url = m.MediaUrl, mime = m.Mime, caption = text;
            HostingEnvironment.QueueBackgroundWorkItem(ct => Work(b, sid, key, chat, line, url, name, mime, caption, row.Value, ct));
            return true;
        }

        // the store(s) whose owner's number this is: the newest first
        internal static List<StoreInfo> StoresOf(SqlConnection c, int siteId, string phone)
        {
            var l = new List<StoreInfo>(); var norm = Offers.Norm(phone); if (string.IsNullOrEmpty(norm) || norm.Length < 9) return l;
            var ids = new List<int>();
            var added = WaVerify.StoreIdsOf(c, norm);   // a number added to an account by a code (WaVerify.cs) counts as the owner's
            using (var cmd = Db.Cmd(c, "SELECT Id, OwnerPhone FROM dbo.Stores WHERE IsAdmin=0 AND ParentId IS NULL AND Id<>@site AND (OwnerPhone LIKE @tail OR Id IN (SELECT StoreId FROM dbo.OwnerPhones WHERE Phone=@norm)) ORDER BY CreatedAt DESC",
                "@site", siteId, "@tail", "%" + norm.Substring(norm.Length - 9), "@norm", norm))
            using (var r = cmd.ExecuteReader()) while (r.Read()) if (Offers.Norm(r["OwnerPhone"] as string) == norm || added.Contains((int)r["Id"])) ids.Add((int)r["Id"]);
            foreach (var id in ids) { var st = Db.StoreById(c, id); if (st != null) l.Add(st); }
            return l;
        }

        static async Task Work(Batch b, int siteId, string key, string chat, int line, string url, string name, string mime, string caption, long rowId, CancellationToken ct)
        {
            var gate = Gates.GetOrAdd(siteId + "|" + key, _ => new SemaphoreSlim(1, 1));
            string say = null;
            await gate.WaitAsync(ct);
            try { say = await One(siteId, key, chat, line, url, name, mime, caption, b, ct); }
            catch (Exception ex) { Log.Error(ex); say = "⚠️ «" + (name.Length > 0 ? name : "الملف") + "»: حصلت مشكلة وأنا بضيفه. جرّب تبعته تاني بعد شوية، أو ارفعه من «🎓 علّم مساعدك» في لوحتك: " + DataLink; }
            finally { gate.Release(); }
            lock (b) { if (say != null) b.Lines.Add(say); b.Pending--; }
            // one answer for the files that came together: the last one to finish writes it
            try { await Task.Delay(Quiet, ct); } catch (TaskCanceledException) { }
            Batch done;
            lock (b)
            {
                if (b.Pending > 0 || (b.Lines.Count == 0 && !b.Asked)) return;
                done = b.Take();
                ((ICollection<KeyValuePair<string, Batch>>)Batches).Remove(new KeyValuePair<string, Batch>(siteId + "|" + key, b));   // only this one: a newer batch stays
            }
            string text;
            // the question lists every file still waiting in this chat (one sent before, not answered yet, too)
            using (var c = Db.Open()) text = Answer(done, done.Asked ? Waiting(c, siteId, key) : null, done.Asked && done.StoreId > 0 && Shops.ByStore(c, done.StoreId) != null);
            if (text.Length > 0) await Send(siteId, key, chat, line, text, "sb-files-" + rowId);
        }

        //   ask: the files waiting for «1» or «2» (null = none); hasShop: the account has «متجري» already
        static string Answer(Batch b, List<string> ask, bool hasShop)
        {
            var t = new StringBuilder();
            bool asking = ask != null && ask.Count > 0;
            if (b.Followed != null && b.Lines.Count > 0) t.Append("📌 على اختيارك في «ظبطهولي»: ").Append(b.Followed == "shop" ? "1️⃣ «متجري»" : "2️⃣ المساعد (البوت) بس").Append("\n");
            if (b.Stores > 1 && b.Store != null) t.Append("متجر «").Append(b.Store).Append("»:\n");
            t.Append(string.Join("\n", b.Lines));
            if (b.Data && b.Shop) t.Append("\n\nالمساعد بيرد من الملف على زباينك من دلوقتي. تشوفه أو تعدّله من «🎓 علّم مساعدك» ← «ملفاتك ونصوصك»: ").Append(ItemsLink);
            else if (b.Data) t.Append("\n\nالمساعد بيرد منها على زباينك من دلوقتي. عندك ملفات تانية (أسعار، شحن، استرجاع، أسئلة)؟ ابعتها هنا في أي وقت وهتتضاف على طول.\nتشوف اللي اتضاف أو تعدّله من «🎓 علّم مساعدك» ← «ملفاتك ونصوصك»: ").Append(ItemsLink);
            if (b.Shop) Pics(t, b);
            if (asking) t.Append(t.Length > 0 ? "\n\n" : "").Append(Question(ask, hasShop));
            if (b.Stores > 1) t.Append("\n\n(الرقم ده عليه أكتر من متجر، ").Append(b.Data || b.Shop ? "فضفتها لـ«" : "والملفات هتروح لـ«").Append(b.Store).Append("» لأنه أحدث واحد. لو تقصد متجر تاني ارفعها من لوحته.)");
            return t.ToString().Trim();
        }
        // over ShopOwner.PicsAll shown products: the review needs the first ones only (ShopOwner.PicsFirst)
        static bool Big(SqlConnection c, Shop sh) { return ShopOwner.PicsFirst(ShopCache.Get(c, sh)) != null; }

        static void Pics(StringBuilder t, Batch b)
        {
            // a few pictures: one by one here, سيلّي puts each on its product (ShopByChat.cs); a big store's: the site's page
            t.Append("\n\n📸 فاضل صور المنتجات: ").Append(b.Big ? "ارفعها من الموقع من هنا " : "ابعتلي هنا صورة كل منتج واكتب معاها اسمه وأنا أحطهاله، أو ارفعها كلها من الموقع من هنا ").Append(PicsLink)
             .Append(b.Hidden ? "\nالمنتجات الجديدة مخفية عشان متجرك مفتوح للزباين: راجع أسعارها وارفع صورها، وبعدها اظهرها من «متجري»."
                   : b.ShopLive ? "\nلحد ما ترفعها، المنتج بيظهر في متجرك بصورة مؤقتة من عندنا."
                   : b.Big ? "\nلحد ما ترفعها المنتج بيظهر بصورة مؤقتة من عندنا. متجرك كبير، فقبل ما تبعته للمراجعة محتاج صور لأول منتجاتك بس: المميزة والأحدث وأول منتجات كل قسم."
                   : "\nلحد ما ترفعها المنتج بيظهر بصورة مؤقتة من عندنا، ومش هينفع تبعت المتجر للمراجعة قبل ما كل منتج ظاهر يبقى ليه صورة.");
        }

        // «تحب أعمل بيه إيه؟»: the files by name, and the two answers
        static string Question(List<string> names, bool hasShop)
        {
            bool many = names.Count > 1; string fi = many ? "فيهم" : "فيه", mi = many ? "منهم" : "منه";
            var t = new StringBuilder("📎 وصلني ");
            if (many) t.Append(names.Count == 2 ? "ملفين" : N(names.Count) + (names.Count <= 10 ? " ملفات" : " ملف")).Append(": ").Append(string.Join("، ", names.Select(x => "«" + x + "»")));
            else t.Append("«").Append(names[0]).Append("»");
            t.Append(" 👍\nتحب أعمل ").Append(many ? "بيهم" : "بيه").Append(" إيه؟\n")
             .Append("1️⃣ ").Append(hasShop ? "أرفع المنتجات اللي " + fi + " على «متجري»" : "أجهّزلك «متجري» وأرفع عليه المنتجات اللي " + fi).Append("، والمساعد يتعلّم ").Append(mi).Append(" برضه\n")
             .Append("2️⃣ ").Append(many ? "أضيفهم" : "أضيفه").Append(" لـ«🎓 علّم مساعدك» بس (المساعد يرد ").Append(mi).Append(" على زباينك)\n")
             .Append("ابعت 1 أو 2.");
            return t.ToString();
        }

        // one file: what to say about it (one line), and the batch learns what to add at the end
        static async Task<string> One(int siteId, string key, string chat, int line, string url, string name, string mime, string caption, Batch b, CancellationToken ct)
        {
            string shown = name.Length > 0 ? name : "الملف";
            // the merchant: the owner's number, or the number WhatsApp hides behind an @lid
            string phone = WaChat.Digits(key);
            StoreInfo site; string token, from;
            using (var c = Db.Open()) { site = Db.StoreById(c, siteId); if (site == null) return null; token = WaAccount.Token(c, site); from = WaLines.InstanceOf(c, site, line); }
            if (phone == null && key.EndsWith("@lid", StringComparison.OrdinalIgnoreCase) && token != null && from != null)
                try { phone = await Wapilot.LidPhone(token, from, key.Substring(0, key.Length - 4)); } catch (Exception) { phone = null; }

            List<StoreInfo> stores;
            using (var c = Db.Open()) stores = phone == null ? new List<StoreInfo>() : StoresOf(c, siteId, phone);
            if (stores.Count == 0)
            {
                // a number with no account: if his account is on another number, a code to that number adds this one (WaVerify.cs)
                var norm = Offers.Norm(phone);
                if (norm != null)
                {
                    using (var c = Db.Open()) WaVerify.Start(c, siteId, key, line, norm);
                    return "الرقم ده مش متسجل عليه حساب في Sellybot، فمعرفتش أضيف «" + shown + "» لمتجر مين 🙏\nلو حسابك مسجّل برقم تاني: ابعتلي هنا *الرقم المسجّل* (أو *إيميل الحساب*)، وهبعت كود تأكيد عليه وأضيف رقمك ده على نفس الحساب، وبعدها ابعت الملف تاني." +
                           "\nولو لسه ماعندكش حساب، ابعت «اعملي حساب» وأعملهولك هنا.";
                }
                return "الرقم ده مش متسجل عليه حساب في Sellybot، فمعرفتش أضيف «" + shown + "» لمتجر مين 🙏\nابعته من رقم الواتساب اللي سجّلت بيه، أو ارفعه من «🎓 علّم مساعدك» في لوحتك: " + DataLink +
                       "\nولو لسه ماعندكش حساب، ابعت «اعملي حساب» وأعملهولك هنا.";
            }
            var st = stores[0];
            lock (b) { b.Store = st.Name; b.Stores = stores.Count; }

            if (!Web.Allow("owner-files:" + st.Id, 40, TimeSpan.FromHours(1))) return "⚠️ «" + shown + "»: بعتّ ملفات كتير في ساعة. استنى شوية وابعته تاني.";
            if (string.IsNullOrEmpty(url) || !WaImages.SafeUrl(url))
                return "⚠️ «" + shown + "» ماوصلنيش (ممكن يكون أكبر من 10 ميجا أو نوعه مش بنقراه). ابعته Excel أو PDF أو Word، أو ارفعه من «🎓 علّم مساعدك» في لوحتك: " + DataLink;

            // the file's kind: its name, or its type when WhatsApp sent no name
            string ext = Path.GetExtension(name).ToLowerInvariant(), m0 = (mime ?? "").Split(';')[0].Trim(), e2;
            if (ext.Length == 0 && ExtOf.TryGetValue(m0, out e2)) { ext = e2; name = (name.Length > 0 ? name : "ملف") + ext; }
            if (Extract.TypeOf(name) == null) return "⚠️ «" + shown + "»: " + KnowledgeHandler.BadTypeWhy(name);

            var got = await ShopFetch.Get(url, MaxBytes, token, ct);
            if (got.Bytes == null || got.Bytes.Length == 0)
                return "⚠️ «" + shown + "» مقدرتش أفتحه 🙏 ابعته تاني، أو ارفعه من «🎓 علّم مساعدك» في لوحتك: " + DataLink;
            var data = got.Bytes;
            var unsafeWhy = Scan.Refuse(data, name);   // a virus check before it waits here or goes anywhere (Scan.cs)
            if (unsafeWhy != null) return "⚠️ " + unsafeWhy;

            using (var c = Db.Open())
            {
                st = Db.StoreById(c, st.Id); if (st == null) return null;
                // a shipping company's sheet: straight to its shipments, no «1» / «2» question (ShipSheet.cs)
                if (!Billing.Locked(c, st) && (ext == ".xlsx" || ext == ".csv"))
                {
                    var ship = ShipSheet.FromUpload(c, st, data, name, null);
                    if (ship != null) { AckSoon(b, siteId, key, chat, line); return ShipSheet.Say(Path.GetFileNameWithoutExtension(name), ship); }
                }
                // «متجري» too, or «🎓 علّم مساعدك» only? the merchant says (Choice): the file waits for the answer
                if (!Billing.Locked(c, st) && Shops.Visible(c, st))
                {
                    // ...unless he said it already, to «ظبطهولي»'s «عايزنا نظبطلك إيه؟» in the last days (TrialCalls.WantOf): his «1» / «2» then
                    var want = TrialCalls.WantOf(c, st.Id);
                    if (want == null)
                    {
                        Keep(c, siteId, key, chat, line, st.Id, name, ext, caption, data);
                        lock (b) { b.Asked = true; b.StoreId = st.Id; }
                        return null;
                    }
                    lock (b) b.Followed = want;
                    AckSoon(b, siteId, key, chat, line);
                    if (want == "bot") return (await ToData(c, st, data, name, caption, Reply(siteId, line, key, chat, false), b, false)).Say;
                }
                else
                {
                    // no «متجري» here, or a locked account: as before the question. A products sheet → «متجري»'s products, when the store has one
                    var sh = (ext == ".xlsx" || ext == ".csv") && Shops.Visible(c, st) ? Shops.ByStore(c, st.Id) : null;
                    if (!Billing.Locked(c, st)) AckSoon(b, siteId, key, chat, line);   // a locked account hears «حسابك مقفول» only
                    if (sh != null && ShopExcel.IsProducts(data, ext))
                    {
                        if (Billing.Locked(c, st) && !ShopUsable(c, st, sh)) return Locked(shown);
                        bool ok; return Sheet(c, st, sh, data, ext, shown, b, Reply(siteId, line, key, chat, false), out ok);
                    }
                    // anything else → the assistant's data
                    return (await ToData(c, st, data, name, caption, Reply(siteId, line, key, chat, false), b, false)).Say;
                }
            }
            // «ظبطهولي»'s «1»: what the answer «1» does (ToShop; no connection held while Claude reads the products)
            return await ToShop(siteId, key, chat, line, st.Id, name, ext, caption, data, b, ct);
        }

        static bool ShopUsable(SqlConnection c, StoreInfo st, Shop sh) { return Shops.HasService(c, st, sh) || Shops.InGrace(c, st, sh) || Shops.InFree(sh) || ShopBrands.MainOpen(c, st); }
        // where a long PDF's end is told (PdfReads → Later): "site|line|key|chat", and "|shop" when its products go to «متجري» after
        static string Reply(int siteId, int line, string key, string chat, bool shop) { return siteId + "|" + line + "|" + key + "|" + chat + (shop ? "|shop" : ""); }

        // a sheet in the ready Excel's shape → «متجري»'s products, read exactly (no Claude). ok = products came in (or are coming:
        // a sheet longer than ShopXls.Inline runs in the background, and its result comes to this chat by itself, reply)
        static string Sheet(SqlConnection c, StoreInfo st, Shop sh, byte[] data, string ext, string shown, Batch b, string reply, out bool ok)
        {
            ok = false;
            if (!Web.Allow("shop-imp:" + st.Id, 12, TimeSpan.FromHours(1))) return "⚠️ «" + shown + "»: رفعت ملفات منتجات كتير في ساعة. استنى شوية وابعته تاني.";
            if (ShopXls.Busy(c, st.Id)) return "⚠️ «" + shown + "»: " + ShopXls.BusyText;
            ShopExcel.Imported r;
            try
            {
                var rows = ShopExcel.SheetRows(data, ext); int lines = Math.Max(0, rows.Count(x => x.Any(y => !string.IsNullOrWhiteSpace(y))) - 1);
                if (lines > ShopXls.Inline)
                {
                    ShopXls.Start(c, st, shown + ext, rows, "wa", reply); ok = true;
                    return "⏳ «" + shown + "» فيه " + N(lines) + " سطر، فبرفعه على «متجري» في الخلفية، وده بياخد كام دقيقة. هبعتلك هنا أول ما أخلص بعدد المنتجات اللي اترفعت.";
                }
                r = ShopExcel.ImportRows(c, st, sh, rows);
            }
            catch (ShopException ex) { return "⚠️ «" + shown + "»: " + ex.Message; }
            lock (b) if (r.Added + r.Updated > 0) { b.Shop = true; b.ShopLive = Shops.Open(c, st, sh); b.Big = b.Big || Big(c, sh); ok = true; }
            return SheetSay(shown, r);
        }

        // what a sheet did, said in the chat
        static string SheetSay(string shown, ShopExcel.Imported r)
        {
            var say = new StringBuilder();
            if (r.Added + r.Updated == 0) say.Append("⚠️ «").Append(shown).Append("»: مفيش منتج اترفع.");
            else
            {
                if (r.Added > 0) say.Append("✅ رفعت ").Append(r.Added == 1 ? "منتج جديد" : N(r.Added) + " منتج جديد").Append(" على «متجري»");
                if (r.Updated > 0) say.Append(r.Added > 0 ? "، وحدّثت " : "✅ حدّثت ").Append(N(r.Updated)).Append(r.Updated == 1 ? " منتج كان موجود" : " كانوا موجودين").Append(r.Added > 0 ? "" : " في «متجري»");
                say.Append(" من «").Append(shown).Append("».");
            }
            var note = r.Note(); if (note != null) say.Append("\n⚠️ ").Append(note);
            if (r.Errors.Count > 0) say.Append("\n⚠️ ").Append(r.Errors.Count == 1 ? "سطر واحد ماترفعش: " : N(r.Errors.Count) + " سطور ماترفعتش، أولها: ").Append(r.Errors[0]);
            return say.ToString();
        }

        // a big sheet ended in the background (ShopXls.Run): its result, and the pictures' link, to the chat it came from
        public static async Task SheetDone(string reply, int storeId, string file, ShopExcel.Imported r, string fail, string idem)
        {
            string shown = Path.GetFileNameWithoutExtension(file ?? ""); if (shown.Length == 0) shown = "الملف";
            var t = new StringBuilder();
            if (r == null) t.Append("⚠️ «").Append(shown).Append("»: مقدرتش أكمّل رفع المنتجات على «متجري»").Append(string.IsNullOrEmpty(fail) ? "" : " (" + fail + ")").Append(". ابعته تاني، والمنتجات اللي اترفعت منه مش هتتكرر.");
            else
            {
                t.Append(SheetSay(shown, r));
                if (r.Added > 0)
                {
                    var b = new Batch { Shop = true };
                    using (var c = Db.Open()) { var st = Db.StoreById(c, storeId); var sh = st == null ? null : Shops.ByStore(c, storeId); b.Big = sh != null && Big(c, sh); b.ShopLive = st != null && sh != null && Shops.Open(c, st, sh); }
                    Pics(t, b);
                }
            }
            await Later(reply, t.ToString(), idem);
        }

        // a file's words → «🎓 علّم مساعدك». shopLater: its products go to «متجري» once a long PDF is read (Later)
        static async Task<Did> ToData(SqlConnection c, StoreInfo st, byte[] data, string name, string caption, string replyTo, Batch b, bool shopLater)
        {
            string shown = name.Length > 0 ? name : "الملف";
            if (Billing.Locked(c, st)) return new Did { Say = Locked(shown) };
            string type = Extract.TypeOf(name);
            if (PlanGate.LockedFileTypes.Contains(type) && !PlanGate.Allows(c, st, "files"))
                return new Did { Say = "⚠️ «" + shown + "»: باقتك بترفع ملفات TXT و CSV بس. احفظه CSV وابعته تاني، أو اكتب اللي فيه في «✍️ اكتب نص جديد» في «🎓 علّم مساعدك»: " + DataLink };
            string title = Path.GetFileNameWithoutExtension(name);
            if (Vague(title) && caption.Length >= 3 && caption.Length <= 60) title = caption;   // «IMG-2026…» / «document»: the words he sent with it
            // a long PDF is read in the background (PdfReads.cs): its end comes here later, in this chat (Later)
            var add = await KnowledgeHandler.AddFile(c, st, data, name, title, 0, replyTo, 45);
            if (add.Error != null) return new Did { Say = "⚠️ «" + shown + "»: " + add.Error };
            if (add.Ship != null) return new Did { Say = add.Ship };   // a shipments sheet (ShipSheet.cs)
            if (add.Pending)
                return new Did { Pending = true, Say = "⏳ بقرا «" + add.Title + "»… الملف كبير وبيتقري على أجزاء، وده بياخد كام دقيقة. هبعتلك هنا أول ما أخلص" + (shopLater ? "، وساعتها أرفع المنتجات اللي فيه على «متجري»." : ".") + "\n💡 " + PdfReads.ExcelTip };
            // the same file again: the new copy takes the old one's place (a PDF's read did it already)
            int old = add.Type == "pdf" ? add.Replaced : KnowledgeHandler.DropSameName(c, st.Id, add.Id, name);
            lock (b) b.Data = true;
            return new Did
            {
                ItemId = add.Id,
                Say = (old > 0 ? "✅ بدّلت «" + add.Title + "» بالنسخة الجديدة في «🎓 علّم مساعدك» (القديمة اتشالت عشان المساعد مايقراش نسختين)."
                               : "✅ ضفت «" + add.Title + "» لـ«🎓 علّم مساعدك» (" + N(add.Chars) + " حرف).") +
                      (add.Partial != null ? "\n⚠️ بس الملف اتضاف ناقص: " + add.Partial : ""),
            };
        }

        // ---------- the file waits for «1» or «2» ----------
        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"
IF OBJECT_ID('dbo.OwnerFileAsks') IS NULL
BEGIN
  CREATE TABLE dbo.OwnerFileAsks(Id BIGINT IDENTITY(1,1) PRIMARY KEY, SiteId INT NOT NULL, ChatId NVARCHAR(100) NOT NULL, Chat NVARCHAR(200) NOT NULL,
    Line INT NOT NULL DEFAULT 0, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, FileName NVARCHAR(200) NOT NULL, Ext NVARCHAR(10) NOT NULL,
    Caption NVARCHAR(200) NULL, Data VARBINARY(MAX) NULL, Status NVARCHAR(8) NOT NULL DEFAULT 'ask', At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_OwnerFileAsks_Chat ON dbo.OwnerFileAsks(SiteId, ChatId, Status);
END", c)) cmd.ExecuteNonQuery();
        }

        // the same name again before the answer takes the old copy's place; anything older than two days goes (answered or not)
        static void Keep(SqlConnection c, int siteId, string key, string chat, int line, int storeId, string name, string ext, string caption, byte[] data)
        {
            using (var cmd = Db.Cmd(c, @"DELETE FROM dbo.OwnerFileAsks WHERE At < DATEADD(DAY,-2,SYSUTCDATETIME());
DELETE FROM dbo.OwnerFileAsks WHERE SiteId=@s AND ChatId=@k AND Status='ask' AND FileName=@n;
INSERT INTO dbo.OwnerFileAsks(SiteId, ChatId, Chat, Line, StoreId, FileName, Ext, Caption, Data) VALUES(@s, @k, @ch, @l, @st, @n, @e, @cap, @d);",
                "@s", siteId, "@k", key, "@ch", Cut(chat, 200), "@l", line, "@st", storeId, "@n", Cut(name, 200), "@e", Cut(ext, 10), "@cap", Cut(caption, 200), "@d", data))
                cmd.ExecuteNonQuery();
        }

        // the names of the files waiting in this chat, oldest first (without the extension, as the replies name them)
        static List<string> Waiting(SqlConnection c, int siteId, string key)
        {
            var l = new List<string>();
            using (var cmd = Db.Cmd(c, "SELECT FileName FROM dbo.OwnerFileAsks WHERE SiteId=@s AND ChatId=@k AND Status='ask' AND At > DATEADD(HOUR,-@h,SYSUTCDATETIME()) ORDER BY Id", "@s", siteId, "@k", key, "@h", AskHours))
            using (var r = cmd.ExecuteReader()) while (r.Read()) { var n = Path.GetFileNameWithoutExtension(r.GetString(0)); l.Add(n.Length > 0 ? n : r.GetString(0)); }
            return l;
        }

        // the assistant, while a file waits: what he wrote isn't «1» or «2»
        public static string Note(SqlConnection c, int siteId, string chatKey)
        {
            List<string> w;
            try { w = Waiting(c, siteId, chatKey); } catch (Exception ex) { Log.Error(ex); return ""; }
            if (w.Count == 0) return "";
            return "\n- التاجر بعت هنا " + (w.Count == 1 ? "ملف «" + w[0] + "»" : "ملفات (" + string.Join("، ", w.Select(x => "«" + x + "»")) + ")") +
                   " والسيستم سأله يعمل بيه إيه: 1 يرفع المنتجات اللي فيه على «متجري» (والمساعد يتعلّم منه برضه)، أو 2 يضيفه لـ«🎓 علّم مساعدك» بس، ولسه ماردّش. " +
                   "رسالته الأخيرة مش 1 ولا 2: رد عليها باختصار (لو بيتكلم عن أسعار أو منتجات «في الملف»، يقصد ملفه هو مش أسعار Sellybot)، وفي آخر ردك قوله يبعت 1 أو 2، أو «إلغاء» لو مش عايزه. " +
                   "ماتقولش إن الملف اتضاف أو اترفع: السيستم هو اللي بيقول بعد ما يرد.";
        }

        // his answer: shop / data / gone (no file), null = not an answer (a question, or anything else: the assistant answers it)
        static readonly Regex CancelRx = new Regex(@"^\s*(إلغاء|الغاء|الغي|إلغي|كانسل|cancel|مش عايزه|مش عايزها|مش عايزهم|ماتضيفوش|ماتضيفهوش|متضيفهوش|ماتضيفهمش|متضيفهمش|سيبك منه|سيبك منهم)\s*[.!…\p{Cs}️‍]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex AskRx = new Regex(@"(ايه|إيه|اية|إية|ازاي|إزاي|فين|ليه|يعني|هل|امتى|إمتى|مين|كام|\?|؟)", RegexOptions.IgnoreCase);
        static string Pick(string text)
        {
            if (CancelRx.IsMatch(text)) return "gone";
            var t = Regex.Replace(text.Replace('١', '1').Replace('٢', '2'), @"[\p{Cs}⃣️‍.!…،,]", " ").Trim();
            t = Regex.Replace(t, @"\s+", " ");
            if (t == "1" || t == "الاول" || t == "الأول" || t == "اول" || t == "أول") return "shop";
            if (t == "2" || t == "التاني" || t == "الثاني" || t == "تاني") return "data";
            if (t.Length > 40 || AskRx.IsMatch(t)) return null;
            var n = ShopFileRead.Norm(t);
            if (n.Contains("متجر") || n.Contains("منتجات") || n.Contains("الاتنين") || n.Contains("الاثنين")) return "shop";
            if (n.Contains("مساعد") || n.Contains("علم") || n.Contains("بوت") || n.Contains("داتا")) return "data";
            return null;
        }

        // a file waits in this chat: WhatsAppBot.Save then takes «1» again within the minute (it drops the same text as a delivery twice)
        public static bool Waits(SqlConnection c, StoreInfo s, string key)
        {
            if (s == null || s.Slug != SiteBot.Slug) return false;
            try { return Waiting(c, s.Id, key).Count > 0; } catch (Exception ex) { Log.Error(ex); return false; }
        }
        // the same WhatsApp message delivered twice (its id): answered once
        static readonly ConcurrentDictionary<string, DateTime> Answered = new ConcurrentDictionary<string, DateTime>();

        // WhatsAppBot.Handle, a text to Sellybot's own number: true = it answered the file question (the assistant doesn't answer it)
        public static bool Choice(SqlConnection c, StoreInfo s, string key, string chat, string text, int line, string msgId)
        {
            if (s == null || s.Slug != SiteBot.Slug || string.IsNullOrWhiteSpace(text)) return false;
            if (!string.IsNullOrEmpty(msgId) && Answered.ContainsKey(s.Id + "|" + msgId)) return true;
            List<string> names;
            try { names = Waiting(c, s.Id, key); } catch (Exception ex) { Log.Error(ex); return false; }
            if (names.Count == 0) return false;
            if (WhatsAppBot.OwnerPaused(c, s.Id, key, line)) return false;   // the team is answering this chat by hand
            string pick = Pick(text.Trim());
            if (pick == null) return false;
            if (!string.IsNullOrEmpty(msgId))
            {
                var now = DateTime.UtcNow;
                if (!Answered.TryAdd(s.Id + "|" + msgId, now)) return true;
                if (Answered.Count > 500) foreach (var kv in Answered) if (now - kv.Value > TimeSpan.FromHours(1)) { DateTime x; Answered.TryRemove(kv.Key, out x); }
            }
            int sid = s.Id;
            if (pick == "gone")
            {
                using (var cmd = Db.Cmd(c, "DELETE FROM dbo.OwnerFileAsks WHERE SiteId=@s AND ChatId=@k AND Status='ask'", "@s", s.Id, "@k", key)) cmd.ExecuteNonQuery();
                string say = names.Count == 1 ? "تمام، ماضفتش «" + names[0] + "» 👍 ولو احتجته ابعته تاني في أي وقت." : "تمام، ماضفتش الملفات 👍 ولو احتجتهم ابعتهم تاني في أي وقت.";
                HostingEnvironment.QueueBackgroundWorkItem(ct => Send(sid, key, chat, line, say, "sb-files-no-" + sid + "-" + key + "-" + DateTime.UtcNow.Ticks));
                return true;
            }
            var ids = new List<long>();
            using (var cmd = Db.Cmd(c, "UPDATE dbo.OwnerFileAsks SET Status=@p OUTPUT INSERTED.Id WHERE SiteId=@s AND ChatId=@k AND Status='ask' AND At > DATEADD(HOUR,-@h,SYSUTCDATETIME())",
                "@p", pick, "@s", s.Id, "@k", key, "@h", AskHours))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(r.GetInt64(0));
            if (ids.Count == 0) return true;   // the same answer delivered twice: the first took them
            ids.Sort();
            HostingEnvironment.QueueBackgroundWorkItem(ct => Do(sid, key, chat, line, ids, pick, ct));
            return true;
        }

        // the answer, file by file, then one reply
        static async Task Do(int siteId, string key, string chat, int line, List<long> ids, string pick, CancellationToken ct)
        {
            var gate = Gates.GetOrAdd(siteId + "|" + key, _ => new SemaphoreSlim(1, 1));
            var b = new Batch { Acked = true };
            await Send(siteId, key, chat, line, AckText, "sb-files-ack-" + ids[0]);   // «جاري رفع الداتا» before the work, the answer after it
            await gate.WaitAsync(ct);
            try
            {
                foreach (var id in ids)
                {
                    string say;
                    try { say = await DoOne(siteId, key, chat, line, id, pick, b, ct); }
                    catch (Exception ex) { Log.Error(ex); say = "⚠️ حصلت مشكلة وأنا بضيف ملف. جرّب تبعته تاني بعد شوية، أو ارفعه من «🎓 علّم مساعدك» في لوحتك: " + DataLink; }
                    if (!string.IsNullOrEmpty(say)) b.Lines.Add(say);
                }
            }
            finally { gate.Release(); }
            if (b.Lines.Count > 0) await Send(siteId, key, chat, line, Answer(b, null, false), "sb-files-do-" + ids[0]);
        }

        static async Task<string> DoOne(int siteId, string key, string chat, int line, long id, string pick, Batch b, CancellationToken ct)
        {
            int storeId; string name, ext, caption; byte[] data;
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.OwnerFileAsks OUTPUT DELETED.StoreId, DELETED.FileName, DELETED.Ext, DELETED.Caption, DELETED.Data WHERE Id=@i", "@i", id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                storeId = r.GetInt32(0); name = r.GetString(1); ext = r.GetString(2); caption = r.IsDBNull(3) ? "" : r.GetString(3); data = r.IsDBNull(4) ? null : (byte[])r[4];
            }
            if (data == null) return null;
            if (pick == "shop") return await ToShop(siteId, key, chat, line, storeId, name, ext, caption, data, b, ct);
            using (var c = Db.Open())
            {
                var st = Db.StoreById(c, storeId); if (st == null) return null;
                return (await ToData(c, st, data, name, caption, Reply(siteId, line, key, chat, false), b, false)).Say;
            }
        }

        // «1»: the products into «متجري» (made when there's none yet), and the file into «🎓 علّم مساعدك» too
        static async Task<string> ToShop(int siteId, string key, string chat, int line, int storeId, string name, string ext, string caption, byte[] data, Batch b, CancellationToken ct)
        {
            string shown = Path.GetFileNameWithoutExtension(name), prod = null; bool exact; Did did;
            if (shown.Length == 0) shown = name;
            using (var c = Db.Open())
            {
                var st = Db.StoreById(c, storeId); if (st == null) return null;
                if (!Shops.Visible(c, st)) return "«متجري» مش متاح لحسابك دلوقتي.\n" + (await ToData(c, st, data, name, caption, Reply(siteId, line, key, chat, false), b, false)).Say;
                var sh = Shops.Create(c, st, true);
                if (sh == null) return "⚠️ «" + shown + "»: مقدرتش أجهّز «متجري» دلوقتي. ابعت الملف تاني كمان شوية.";
                if (Billing.Locked(c, st) && !ShopUsable(c, st, sh)) return Locked(shown);
                exact = (ext == ".xlsx" || ext == ".csv") && ShopExcel.IsProducts(data, ext);
                if (exact)
                {
                    bool ok; prod = Sheet(c, st, sh, data, ext, shown, b, Reply(siteId, line, key, chat, false), out ok);
                    if (!ok) return prod;   // the example sheet as it is, or nothing readable: not the assistant's data either
                }
                did = await ToData(c, st, data, name, caption, Reply(siteId, line, key, chat, !exact), b, !exact);
            }
            if (!exact && !did.Pending) prod = await Read(storeId, did.ItemId, data, name, b, ct, () => SendForm(siteId, key, chat, line));
            return string.Join("\n", new[] { prod, did.Say }.Where(x => !string.IsNullOrEmpty(x)));
        }

        // a file of any shape → «متجري»'s new products, read by Claude (ShopFileRead.cs). No connection is held while Claude reads.
        //   itemId: the file's words already in «🎓 علّم مساعدك» (a PDF read there by Claude too); else read from the file here
        //   form: sends «متجري»'s ready Excel in this chat (true = it went). A file longer than Claude reads whole gets it instead of
        //   a part of its products: the owner moves the products into it and sends it once, and it goes up whole (2026-12-07)
        static async Task<string> Read(int storeId, int itemId, byte[] data, string name, Batch b, CancellationToken ct, Func<Task<bool>> form)
        {
            string shown = Path.GetFileNameWithoutExtension(name), text = null; if (shown.Length == 0) shown = name;
            var names = new HashSet<string>(); var codes = new HashSet<string>(); bool live;
            using (var c = Db.Open())
            {
                var st = Db.StoreById(c, storeId); var sh = st == null ? null : Shops.ByStore(c, st.Id); if (sh == null) return null;
                string why = ShopFileRead.Cant(c, st);
                if (why.Length > 0) return "⚠️ «" + shown + "»: " + why + "، فمقدرتش أقرا المنتجات اللي فيه. ابعتلي «ابعتلي ملف المنتجات» وأبعتلك ملف Excel جاهز تكتبها فيه، وده بيترفع من غير رصيد.";
                if (!Web.Allow("shop-read:" + st.Id, 12, TimeSpan.FromHours(1))) return "⚠️ «" + shown + "»: قريت منتجات من ملفات كتير في ساعة. استنى شوية وابعته تاني.";
                if (itemId > 0) using (var cmd = Db.Cmd(c, "SELECT Content FROM dbo.KnowledgeItems WHERE Id=@i AND StoreId=@s", "@i", itemId, "@s", st.Id)) text = cmd.ExecuteScalar() as string;
                ShopFileRead.Known(ShopCache.Get(c, sh), names, codes);
                live = Shops.Open(c, st, sh);
            }
            if (string.IsNullOrWhiteSpace(text) && data != null) text = TextOf(data, name);
            if (string.IsNullOrWhiteSpace(text)) return "⚠️ «" + shown + "»: مقدرتش أقرا الكلام اللي فيه عشان أطلّع منه منتجات. ابعته Excel أو Word، أو اطلب «ابعتلي ملف المنتجات».";
            if (!ShopFileRead.Fits(text)) return await TooLong(shown, data == null ? 0 : ShopExcel.DataRows(data, Path.GetExtension(name).ToLowerInvariant()), form);
            ShopFileRead.Read r;
            try { r = await ShopFileRead.Products(storeId, text, names, codes, live, ct); }
            catch (Exception ex) { Log.Error(ex); return "⚠️ «" + shown + "»: حصلت مشكلة وأنا بقرا المنتجات اللي فيه. ابعته تاني بعد شوية."; }
            if (r.Found == 0)
                return r.Known > 0 ? "«" + shown + "»: كل المنتجات اللي فيه موجودة في «متجري» أصلًا (" + N(r.Known) + ")، فسبتها زي ما هي. أسعارها بتتغيّر من «متجري» نفسه."
                                   : "⚠️ «" + shown + "»: مالقيتش فيه منتجات بأسعار أرفعها على «متجري». لو فيه منتجات، اطلب «ابعتلي ملف المنتجات» وأبعتلك ملف Excel جاهز تكتبها فيه.";
            ShopExcel.Imported im;
            using (var c = Db.Open())
            {
                var st = Db.StoreById(c, storeId); var sh = st == null ? null : Shops.ByStore(c, st.Id); if (sh == null) return null;
                try { im = ShopExcel.ImportRows(c, st, sh, r.Rows, true); }
                catch (ShopException ex) { return "⚠️ «" + shown + "»: " + ex.Message; }
            }
            var say = new StringBuilder();
            if (im.Added == 0) say.Append("⚠️ «").Append(shown).Append("»: مفيش منتج اترفع.");
            else
            {
                say.Append("✅ رفعت ").Append(im.Added == 1 ? "منتج جديد" : N(im.Added) + " منتج جديد").Append(" على «متجري» من «").Append(shown).Append("»")
                   .Append(live ? (im.Added == 1 ? " (مخفي لحد ما تراجعه)" : " (مخفيين لحد ما تراجعهم)") : "").Append(".");
                lock (b) { b.Shop = true; b.ShopLive = live; b.Hidden = b.Hidden || live; }
                using (var c2 = Db.Open()) { var sh2 = Shops.ByStore(c2, storeId); if (sh2 != null && Big(c2, sh2)) lock (b) b.Big = true; }
            }
            if (r.Known > 0) say.Append("\n").Append(r.Known == 1 ? "منتج واحد كان موجود في متجرك سبته زي ما هو" : N(r.Known) + " منتجات كانوا موجودين في متجرك سبتهم زي ما هما").Append(" (أسعارها بتتغيّر من «متجري» نفسه).");
            var note = im.Note(); if (note != null) say.Append("\n⚠️ ").Append(note);
            if (im.Errors.Count > 0) say.Append("\n⚠️ ").Append(im.Errors.Count == 1 ? "منتج واحد ماترفعش: " : N(im.Errors.Count) + " منتجات ماترفعتش، أولها: ").Append(im.Errors[0]);
            return say.ToString();
        }

        // a file too long to read whole (ShopFileRead.Fits): none of its products go up, «متجري»'s ready Excel comes instead (above
        // this answer, or its link). rows: the lines of a sheet (0 = not a sheet)
        static async Task<string> TooLong(string shown, int rows, Func<Task<bool>> form)
        {
            bool sent = false; try { sent = form != null && await form(); } catch (Exception ex) { Log.Error(ex); }
            var t = new StringBuilder("📊 «").Append(shown).Append("» كبير").Append(rows > 0 ? " (" + N(rows) + " سطر)" : "")
                .Append(" ومش على شكل ملف «متجري»، فمش هقدر أطلّع منتجاته كلها وأرفعها صح، ومارفعتش منه منتجات على المتجر.\n");
            if (sent) t.Append("بعتلك ملف منتجات «متجري» 👆");
            else t.Append("نزّل ملف منتجات «متجري» من هنا: ").Append(ExampleLink).Append("\n");
            t.Append(sent ? ": " : "").Append("انقل منتجاتك فيه (الاسم والسعر لازم، والقسم والكمية والكود اختياري) وابعتهولي هنا واختار 1، وهرفعه كله مرة واحدة.");
            if (rows > Shops.MaxProducts) t.Append("\n«متجري» بيشيل لحد ").Append(N(Shops.MaxProducts)).Append(" منتج، فلو منتجاتك أكتر حط فيه اللي عايز تبيعه أونلاين.");
            return t.ToString();
        }

        // the words of a file, when they aren't in «🎓 علّم مساعدك» (it didn't take it): what the dashboard's reading gives
        static string TextOf(byte[] data, string name)
        {
            try
            {
                switch (Extract.TypeOf(name))
                {
                    case "txt": return Extract.PlainText(data);
                    case "docx": return Extract.Word(data);
                    case "xlsx": return Extract.Excel(data);
                    case "pdf": var p = PdfText.Read(data); return p != null && p.Ok ? p.Text : null;
                }
            }
            catch (Exception ex) { Log.Error(ex); }
            return null;
        }

        static string Locked(string shown)
        {
            return "⚠️ «" + shown + "» ماتضافش: حسابك مقفول لحد ما تشترك في باقة. كل حاجة عندك محفوظة، وأول ما تشترك ابعته تاني.\nاختار باقتك: https://sellybot.online/dashboard.html#plan";
        }

        static bool Vague(string t)
        {
            t = (t ?? "").Trim().ToLowerInvariant();
            return t.Length < 3 || t.StartsWith("img") || t.StartsWith("doc-") || t.StartsWith("whatsapp") || t == "document" || t == "file" || t == "untitled" || t == "new" || t == "book1" || t.All(ch => char.IsDigit(ch) || ch == '-' || ch == '_' || ch == ' ');
        }

        // a long PDF's read ended after the answer went (PdfReads.Tell): its end, in the chat the file came from ("site|line|key|chat"),
        // and with "|shop" (the merchant answered «1») its products into «متجري» now that its words are there (itemId)
        public static async Task Later(string replyTo, string text, string idem, int itemId = 0)
        {
            var p = (replyTo ?? "").Split('|');
            int siteId, line;
            if (p.Length < 4 || p.Length > 5 || !int.TryParse(p[0], out siteId) || !int.TryParse(p[1], out line)) return;
            if (p.Length == 5 && p[4] == "shop" && itemId > 0)
            {
                var b = new Batch(); string say = null, title = "الملف";
                try
                {
                    int storeId = 0;
                    using (var c = Db.Open()) using (var cmd = Db.Cmd(c, "SELECT StoreId, Title FROM dbo.KnowledgeItems WHERE Id=@i", "@i", itemId)) using (var r = cmd.ExecuteReader()) if (r.Read()) { storeId = r.GetInt32(0); title = r.GetString(1); }
                    if (storeId > 0) say = await Read(storeId, itemId, null, title, b, CancellationToken.None, () => SendForm(siteId, p[2], p[3], line));
                }
                catch (Exception ex) { Log.Error(ex); say = "⚠️ مقدرتش أرفع المنتجات اللي في «" + title + "» على «متجري». ابعته تاني بعد شوية."; }
                if (!string.IsNullOrEmpty(say)) { var t = new StringBuilder(text).Append("\n\n").Append(say); if (b.Shop) Pics(t, b); text = t.ToString(); }
            }
            await Send(siteId, p[2], p[3], line, text, idem);
        }

        // «جاري رفع الداتا» (2026-12-22, the user: «التاجر مش بياخد باله هل سكوت البوت دا معناه ايه»): the moment a merchant's files or data
        // start going up on Sellybot's number, one line says so, and the answer at the end is the confirmation. Once per batch of files.
        internal const string AckText = "⏳ تمام، جاري رفع الداتا بتاعتك دلوقتي. لما نخلص هبعتلك تأكيد هنا 👍";
        static void AckSoon(Batch b, int siteId, string key, string chat, int line)
        {
            lock (b) { if (b.Acked) return; b.Acked = true; }
            HostingEnvironment.QueueBackgroundWorkItem(ct => Send(siteId, key, chat, line, AckText, "sb-files-ack-" + siteId + "-" + key + "-" + DateTime.UtcNow.Ticks));
        }
        // a long text from a merchant (his data pasted in the chat, WhatsAppBot.Reply): the same line before سيلّي reads and adds it
        internal const int DataLen = 300;
        // 2026-12-26, daily review: the line went out for long texts that were no data at all (a merchant's WhatsApp Business auto-reply,
        // a restaurant's greeting, an assistant reply he pasted to complain about it), and سيلّي then had to say nothing was uploaded.
        // It goes only for a text that looks like data: DataLines lines or more that each carry a number (a price, a count: a phone
        // number's long run of digits doesn't count), start like a list item (- • * ■ 1.) or read «label: value». A greeting, a
        // complaint or a question has one or two such lines at most, however long it is.
        const int DataLines = 3;
        static readonly Regex DataLine = new Regex(@"^([-–•*·■□▪◾◼●○◦✓✔➖]|\d{1,3}\s*[.)\-]\s)|(?<!\d)\d{1,6}(?!\d)|^(?!https?:)[^:\n]{2,30}:\s*\S");
        public static bool LooksLikeData(string text)
        {
            int n = 0;
            foreach (var l in (text ?? "").Split('\n')) if (l.Trim().Length >= 3 && DataLine.IsMatch(ShopifyAdmin.ToLatinDigits(l.Trim())) && ++n >= DataLines) return true;
            return false;
        }
        public static void AckData(int siteId, string key, string chat, int line, long rowId)
        {
            HostingEnvironment.QueueBackgroundWorkItem(ct => Send(siteId, key, chat, line, AckText, "sb-data-ack-" + siteId + "-" + rowId));
        }

        static async Task Send(int siteId, string key, string chat, int line, string text, string idem)
        {
            StoreInfo site; string token, from; bool works; long? mine;
            using (var c = Db.Open())
            {
                site = Db.StoreById(c, siteId); if (site == null) return;
                token = WaAccount.Token(c, site); from = WaLines.InstanceOf(c, site, line); works = WaLines.Works(c, site, line);
                if (token == null || from == null || !works) { WaTrace.Add(c, siteId, line, key, "document", "[ملف]", "no_line", "رد الملفات ماتبعتش: الرقم مش جاهز يبعت"); return; }
                text = BotWord.ForStore(site, text);   // «المساعد (البوت)» (BotWord.cs)
                mine = WhatsAppBot.Save(c, siteId, key, false, text, null, null, line);
            }
            try { await Wapilot.Send(token, from, chat, text, idem); }
            catch (WaException ex)
            {
                using (var c = Db.Open()) if (mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                WaTrace.Add(siteId, line, key, "send_failed", ex.Message);
            }
        }

        // ---------- the assistant's tool: «متجري»'s ready Excel, sent as a file (a link where the number can't send files) ----------
        public static ChatHandler.ExtraTool Tool(StoreInfo s, string chatKey, string chat, int line)
        {
            return new ChatHandler.ExtraTool
            {
                Def = new Tool
                {
                    Name = ToolName,
                    Description = "يبعت للتاجر هنا على الواتساب ملف Excel جاهز لمنتجات «متجري» (فيه سطور مثال وصفحة بشرح كل عمود). ماتستخدمهاش لو التاجر بيتكلم عن «مساعد متجري» أو «المساعد» أو ملفات للمساعد: ده «🎓 علّم مساعدك» مش «متجري». التاجر يكتب منتجاته مكان سطور المثال ويبعت الملف هنا، والمنتجات بتترفع على متجره لوحدها من غير صور.",
                    InputSchema = new InputSchema { Properties = new Dictionary<string, System.Text.Json.JsonElement>(), Required = new List<string>() },
                },
                Run = async tu =>
                {
                    // a number with no account has no «متجري» to fill: its way in is the code to the registered number (WaVerify.cs)
                    var who = await MerchantState.Stores(s.Id, chatKey, line);
                    if (who != null && who.Count == 0) return "الرقم ده مش متسجّل عليه حساب، فمفيش «متجري» يتملى. لو حسابه على رقم تاني استخدم أداة " + WaVerify.ToolName + "، ولو معندوش حساب استخدم start_signup.";
                    return await SendExample(s.Id, chatKey, chat, line);
                },
                Prompt = "\n- انتبه للفرق: «مساعد متجري» أو «مساعد المتجر» أو «ملفات للمساعد» أو «داتا للمساعد» (حتى لو ذكر اسم متجره) معناه «🎓 علّم مساعدك»: المساعد اللي بيرد على زباينه، مش «متجري» (متجرنا اللي بنأجّره للتاجر). ماتبعتلوش ملف منتجات «متجري» ولا تردّ بكلام «متجري» غير لما يطلب صراحة إنه يرفع منتجات على متجره في Sellybot أو يعمل متجر. لو طلب يبعت ملفات للمساعد قوله يبعتها هنا ويختار 2 لما السيستم يسأله." +
                         "\n- التاجر اللي عنده حساب يقدر يبعت هنا أي ملف (Excel أو PDF أو Word أو CSV أو نص) فيه منتجاته وأسعاره والشحن والاسترجاع والأسئلة: السيستم بيستلمه وبيسأله الأول يعمل بيه إيه (1 يرفع المنتجات اللي فيه على «متجري» والمساعد يتعلّم منه برضه، أو 2 يضيفه لـ«🎓 علّم مساعدك» بس، اللي المساعد بتاعه بيرد منه)، وبعد ما يرد بيعمل ده وبيرد عليه بالنتيجة، وملفات كتير أو على فترات عادي. ماتقولش أبدًا إنك مش بتستقبل ملفات أو إنك مش بتقدر تفتحها، ولو قال إنه هيبعت ملفات قوله «ابعتها هنا». ماتقولش إن ملف اتضاف: السيستم هو اللي بيقول." +
                         "\n- لو تاجر عايز يضيف منتجاته على «متجري» أو يرفع منتجات كتير مرة واحدة: لو عنده ملف بيها بأي شكل (Excel أو PDF أو Word، قايمة أسعار أو ملف من منصة تانية) يبعته هنا ويختار 1 لما السيستم يسأله، والمنتجات اللي ليها سعر مكتوب بتترفع على متجره. الملف الكبير (أكتر من حوالي 400 منتج) اللي مش على شكل ملف «متجري» مابيترفعش منه حاجة: السيستم بيبعتله ملف «متجري» الجاهز ينقل فيه منتجاته ويبعته مرة واحدة، فلو قالك إن منتجاته كتير ابعتله الملف الجاهز من الأول. «متجري» بيشيل لحد " + Shops.MaxProducts.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " منتج. لو ماعندوش ملف، استخدم أداة " + ToolName + " تبعتله ملف الإكسيل الجاهز، يملاه ويبعته هنا ويختار 1. الصور مش بتيجي من الملف: بعدها يبعت هنا صورة كل منتج ومعاها اسمه وانت تحطها بـ my_store_chat_photo (لو الأداة معاك)، أو يرفعها من صفحة المنتجات في الموقع (" + PicsLink + ")، ولحد ما يرفعها المنتج بيظهر بصورة مؤقتة، والمتجر مش بيتبعت للمراجعة من غيرها." +
                         "\n- صورة قايمة أسعار أو منيو فيها منتجات كتير مابتتحوّلش لمنتجات لوحدها: قوله يبعت الملف نفسه (Excel أو PDF أو Word) هنا، أو يكتبها في «✍️ اكتب نص جديد» في «🎓 علّم مساعدك» (" + DataLink + "). أما منتج واحد بصورته واسمه وسعره فتقدر تضيفه بأدوات my_store_ لو معاك.",
            };
        }

        static async Task<string> SendExample(int siteId, string chatKey, string chat, int line)
        {
            var why = await SendFile(siteId, chatKey, chat, line);
            if (why == null) return "الملف اتبعتله ومعاه شرح قصير. ردك سطر واحد بس (زي «بعتلك الملف 👆 املاه وابعتهولي هنا»)، وماتبعتش الملف تاني.";
            if (why == "now") return "ماقدرتش أبعت الملف نفسه دلوقتي. ابعتله اللينك ده ينزّل منه الملف: " + ExampleLink + " ، ويملاه ويبعته هنا.";
            if (why == "nofiles") return "الرقم ده مش بيبعت ملفات. ابعتله اللينك ده ينزّل منه الملف: " + ExampleLink + " ، ويملاه ويبعته هنا.";
            return "ماقدرتش أبعت الملف. ابعتله اللينك ده ينزّل منه الملف: " + ExampleLink;
        }
        // the same file, sent by the system itself (a products file too long to read whole, Read): true = it went
        static async Task<bool> SendForm(int siteId, string chatKey, string chat, int line)
        {
            var why = await SendFile(siteId, chatKey, chat, line);
            if (why != null) WaTrace.Add(siteId, line, chatKey, "send_failed", "ملف «منتجات-متجري.xlsx» ماتبعتش (" + why + ")، فالرد فيه اللينك بداله");
            return why == null;
        }

        // «متجري»'s ready Excel into this chat with its short how-to. null = it went; else why not: "now" (no number, or 3 already
        // this hour), "nofiles" (the number doesn't send files), "error"
        static async Task<string> SendFile(int siteId, string chatKey, string chat, int line)
        {
            const string caption = "📊 ملف منتجات «متجري»: اكتب منتجاتك مكان سطور المثال (اسم المنتج والسعر لازم، والباقي اختياري، وشرح كل عمود في صفحة «اقرا الأول»)، وابعتهولي هنا تاني واختار 1، وهرفعها على متجرك على طول. الصور بعدها: ابعتهالي هنا مع اسم كل منتج، أو ارفعها من الموقع.";
            try
            {
                StoreInfo site; string token, from; bool works;
                using (var c = Db.Open()) { site = Db.StoreById(c, siteId); if (site == null) return "now"; token = WaAccount.Token(c, site); from = WaLines.InstanceOf(c, site, line); works = WaLines.Works(c, site, line); }
                if (token == null || from == null || !works || !Web.Allow("wa-xls:" + siteId + ":" + chatKey, 3, TimeSpan.FromHours(1))) return "now";
                var id = await Wapilot.SendDocument(token, from, chat, ShopExcel.ExampleFile(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "منتجات-متجري.xlsx", caption, "sb-xls-" + siteId + "-" + chatKey + "-" + DateTime.UtcNow.Ticks);
                if (id == null) return "nofiles";
                using (var c = Db.Open()) WhatsAppBot.Save(c, siteId, chatKey, false, "📎 ملف: منتجات-متجري.xlsx\n" + caption, null, null, line);
                return null;
            }
            catch (Exception ex) { Log.Error(ex); return "error"; }
        }
    }

    // api/files.ashx?f=sellystore-example: «متجري»'s example Excel for anyone (a link where WhatsApp can't carry the file itself)
    public class FilesHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var res = ctx.Response;
            if (!Web.Allow("files:" + Web.Ip(ctx.Request), 30, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited"); return; }
            if (ctx.Request.QueryString["f"] != "sellystore-example") { Web.Error(res, 404, "not_found"); return; }
            res.ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            res.AddHeader("Content-Disposition", "attachment; filename=sellystore-example.xlsx; filename*=UTF-8''" + Uri.EscapeDataString("منتجات-متجري.xlsx"));
            res.Cache.SetCacheability(HttpCacheability.Public); res.Cache.SetMaxAge(TimeSpan.FromHours(6));
            res.BinaryWrite(ShopExcel.ExampleFile());
        }
    }
}
