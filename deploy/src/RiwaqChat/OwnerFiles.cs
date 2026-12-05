// «ابعت ملفاتك هنا»: a merchant sends Sellybot's own WhatsApp number a file (products, prices, shipping, returns, anything) and it is
// in their account at once (the user, 2026-12-04: «كل حاجة تترفع للتاجر في ساعتها»):
//   • a products sheet of «متجري» (a «الاسم» and a «السعر» column: the ready Excel the assistant sends with send_products_excel, or
//     any sheet like it) from a store that has «متجري» → products in that store (ShopExcel.ImportData), without pictures: they are
//     uploaded from the site (the reply links the products with none), the store shows ours until then, and it can't go to review
//     before (ShopOwner.Steps «pics»)
//   • any other file → its words into «🎓 علّم مساعدك» (KnowledgeHandler.AddFile: the dashboard's own checks and reading). The same
//     file name again takes the old copy's place (two copies with different prices: the assistant read both).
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
        const string PicsLink = "https://sellybot.online/dashboard.html#shop/nopic";
        public const string ExampleLink = "https://sellybot.online/api/files.ashx?f=sellystore-example";
        static readonly TimeSpan Quiet = TimeSpan.FromSeconds(5);   // the answer waits this long after the last file of a batch
        static readonly HashSet<string> DocTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "application/pdf", "text/csv", "text/comma-separated-values", "text/plain", "text/markdown", "application/vnd.ms-excel", "application/msword",
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" };
        static readonly Dictionary<string, string> ExtOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "application/pdf", ".pdf" }, { "text/csv", ".csv" }, { "text/comma-separated-values", ".csv" }, { "text/plain", ".txt" }, { "text/markdown", ".md" },
            { "application/vnd.ms-excel", ".xls" }, { "application/msword", ".doc" },
            { "application/vnd.openxmlformats-officedocument.wordprocessingml.document", ".docx" }, { "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", ".xlsx" } };

        class Batch { public int Pending; public readonly List<string> Lines = new List<string>(); public bool Data, Shop, ShopLive; public string Store; public int Stores; }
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
            using (var cmd = Db.Cmd(c, "SELECT Id, OwnerPhone FROM dbo.Stores WHERE IsAdmin=0 AND ParentId IS NULL AND Id<>@site AND OwnerPhone LIKE @tail ORDER BY CreatedAt DESC",
                "@site", siteId, "@tail", "%" + norm.Substring(norm.Length - 9)))
            using (var r = cmd.ExecuteReader()) while (r.Read()) if (Offers.Norm(r["OwnerPhone"] as string) == norm) ids.Add((int)r["Id"]);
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
            string text = null;
            lock (b)
            {
                if (b.Pending > 0 || b.Lines.Count == 0) return;
                text = Answer(b);
                b.Lines.Clear(); b.Data = b.Shop = b.ShopLive = false;
                ((ICollection<KeyValuePair<string, Batch>>)Batches).Remove(new KeyValuePair<string, Batch>(siteId + "|" + key, b));   // only this one: a newer batch stays
            }
            await Send(siteId, key, chat, line, text, "sb-files-" + rowId);
        }

        static string Answer(Batch b)
        {
            var t = new System.Text.StringBuilder();
            if (b.Stores > 1 && b.Store != null) t.Append("متجر «").Append(b.Store).Append("»:\n");
            t.Append(string.Join("\n", b.Lines));
            if (b.Data) t.Append("\n\nالمساعد بيرد منها على زباينك من دلوقتي. عندك ملفات تانية (أسعار، شحن، استرجاع، أسئلة)؟ ابعتها هنا في أي وقت وهتتضاف على طول.\nتشوف اللي اتضاف أو تعدّله من «🎓 علّم مساعدك»: ").Append(DataLink);
            if (b.Shop) t.Append("\n\n📸 فاضل صور المنتجات: ارفعها من الموقع من هنا ").Append(PicsLink)
                .Append(b.ShopLive ? "\nلحد ما ترفعها، المنتج بيظهر في متجرك بصورة مؤقتة من عندنا." : "\nلحد ما ترفعها المنتج بيظهر بصورة مؤقتة من عندنا، ومش هينفع تبعت المتجر للمراجعة قبل ما كل منتج ظاهر يبقى ليه صورة.");
            if (b.Stores > 1) t.Append("\n\n(الرقم ده عليه أكتر من متجر، فضفتها لـ«").Append(b.Store).Append("» لأنه أحدث واحد. لو تقصد متجر تاني ارفعها من لوحته.)");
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
                return "الرقم ده مش متسجل عليه حساب في Sellybot، فمعرفتش أضيف «" + shown + "» لمتجر مين 🙏\nابعته من رقم الواتساب اللي سجّلت بيه، أو ارفعه من «🎓 علّم مساعدك» في لوحتك: " + DataLink +
                       "\nولو لسه ماعندكش حساب، ابعت «اعملي حساب» وأعملهولك هنا.";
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

            using (var c = Db.Open())
            {
                st = Db.StoreById(c, st.Id); if (st == null) return null;
                bool locked = Billing.Locked(c, st);
                // a products sheet → «متجري»'s products, when the store has one
                var sh = (ext == ".xlsx" || ext == ".csv") && Shops.Visible(c, st) ? Shops.ByStore(c, st.Id) : null;
                if (sh != null && ShopExcel.IsProducts(data, ext))
                {
                    if (locked && !Shops.HasService(c, st, sh) && !Shops.InGrace(c, st, sh) && !Shops.InFree(sh)) return Locked(shown);
                    if (!Web.Allow("shop-imp:" + st.Id, 12, TimeSpan.FromHours(1))) return "⚠️ «" + shown + "»: رفعت ملفات منتجات كتير في ساعة. استنى شوية وابعته تاني.";
                    ShopExcel.Imported r;
                    try { r = ShopExcel.ImportData(c, st, sh, data, ext); }
                    catch (ShopException ex) { return "⚠️ «" + shown + "»: " + ex.Message; }
                    var say = new System.Text.StringBuilder();
                    if (r.Added + r.Updated == 0) say.Append("⚠️ «").Append(shown).Append("»: مفيش منتج اترفع.");
                    else
                    {
                        say.Append("✅ رفعت ").Append(r.Added == 1 ? "منتج جديد" : N(r.Added) + " منتج جديد").Append(" على «متجري»");
                        if (r.Updated > 0) say.Append("، وحدّثت ").Append(N(r.Updated)).Append(r.Updated == 1 ? " منتج كان موجود" : " كانوا موجودين");
                        say.Append(" من «").Append(shown).Append("».");
                        lock (b) { b.Shop = true; b.ShopLive = Shops.Open(c, st, sh); }
                    }
                    if (r.Errors.Count > 0) say.Append("\n⚠️ ").Append(r.Errors.Count == 1 ? "سطر واحد ماترفعش: " : N(r.Errors.Count) + " سطور ماترفعتش، أولها: ").Append(r.Errors[0]);
                    return say.ToString();
                }
                // anything else → the assistant's data
                if (locked) return Locked(shown);
                string type = Extract.TypeOf(name);
                if (PlanGate.LockedFileTypes.Contains(type) && !PlanGate.Allows(c, st, "files"))
                    return "⚠️ «" + shown + "»: باقتك بترفع ملفات TXT و CSV بس. احفظه CSV وابعته تاني، أو اكتب اللي فيه في «✍️ اكتب نص جديد» في «🎓 علّم مساعدك»: " + DataLink;
                string title = Path.GetFileNameWithoutExtension(name);
                if (Vague(title) && caption.Length >= 3 && caption.Length <= 60) title = caption;   // «IMG-2026…» / «document»: the words he sent with it
                // a long PDF is read in the background (PdfReads.cs): its end comes here later, in this chat (Later)
                var add = await KnowledgeHandler.AddFile(c, st, data, name, title, 0, siteId + "|" + line + "|" + key + "|" + chat, 45);
                if (add.Error != null) return "⚠️ «" + shown + "»: " + add.Error;
                if (add.Pending)
                    return "⏳ بقرا «" + add.Title + "»… الملف كبير وبيتقري على أجزاء، وده بياخد كام دقيقة. هبعتلك هنا أول ما أخلص.\n💡 " + PdfReads.ExcelTip;
                // the same file again: the new copy takes the old one's place (a PDF's read did it already)
                int old = add.Type == "pdf" ? add.Replaced : KnowledgeHandler.DropSameName(c, st.Id, add.Id, name);
                lock (b) b.Data = true;
                return (old > 0 ? "✅ بدّلت «" + add.Title + "» بالنسخة الجديدة في «🎓 علّم مساعدك» (القديمة اتشالت عشان المساعد مايقراش نسختين)."
                                : "✅ ضفت «" + add.Title + "» لـ«🎓 علّم مساعدك» (" + N(add.Chars) + " حرف).") +
                       (add.Partial != null ? "\n⚠️ بس الملف اتضاف ناقص: " + add.Partial : "");
            }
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

        // a long PDF's read ended after the answer went (PdfReads.Tell): its end, in the chat the file came from ("site|line|key|chat")
        public static async Task Later(string replyTo, string text, string idem)
        {
            var p = (replyTo ?? "").Split('|');
            int siteId, line;
            if (p.Length != 4 || !int.TryParse(p[0], out siteId) || !int.TryParse(p[1], out line)) return;
            await Send(siteId, p[2], p[3], line, text, idem);
        }

        static async Task Send(int siteId, string key, string chat, int line, string text, string idem)
        {
            StoreInfo site; string token, from; bool works; long? mine;
            using (var c = Db.Open())
            {
                site = Db.StoreById(c, siteId); if (site == null) return;
                token = WaAccount.Token(c, site); from = WaLines.InstanceOf(c, site, line); works = WaLines.Works(c, site, line);
                if (token == null || from == null || !works) { WaTrace.Add(c, siteId, line, key, "document", "[ملف]", "no_line", "رد الملفات ماتبعتش: الرقم مش جاهز يبعت"); return; }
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
                    Description = "يبعت للتاجر هنا على الواتساب ملف Excel جاهز لمنتجات «متجري» (فيه سطور مثال وصفحة بشرح كل عمود). التاجر يكتب منتجاته مكان سطور المثال ويبعت الملف هنا، والمنتجات بتترفع على متجره لوحدها من غير صور.",
                    InputSchema = new InputSchema { Properties = new Dictionary<string, System.Text.Json.JsonElement>(), Required = new List<string>() },
                },
                Run = tu => SendExample(s.Id, chatKey, chat, line),
                Prompt = "\n- التاجر اللي عنده حساب يقدر يبعت هنا أي ملف (Excel أو PDF أو Word أو CSV أو نص) فيه منتجاته وأسعاره والشحن والاسترجاع والأسئلة: السيستم بيضيفه لوحده لـ«🎓 علّم مساعدك» في حسابه (اللي المساعد بتاعه بيرد منه) وبيرد عليه بالنتيجة، وملفات كتير أو على فترات عادي. ماتقولش أبدًا إنك مش بتستقبل ملفات أو إنك مش بتقدر تفتحها، ولو قال إنه هيبعت ملفات قوله «ابعتها هنا وهتتضاف على طول». ماتقولش إن ملف اتضاف: السيستم هو اللي بيقول." +
                         "\n- لو تاجر عايز يضيف منتجاته على «متجري» أو يرفع منتجات كتير مرة واحدة: استخدم أداة " + ToolName + " تبعتله ملف الإكسيل الجاهز، يملاه ويبعته هنا والمنتجات بتترفع على متجره لوحدها. الصور مش بتتبعت هنا: بيرفعها بعدها من صفحة المنتجات في الموقع (" + PicsLink + ")، ولحد ما يرفعها المنتج بيظهر بصورة مؤقتة، والمتجر مش بيتبعت للمراجعة من غيرها." +
                         "\n- الصور مش بتتضاف لوحدها: لو تاجر بعت صورة قايمة أسعار أو منتجات عشان تضيفها، قوله يبعت الملف نفسه (Excel أو PDF أو Word) هنا، أو يكتبها في «✍️ اكتب نص جديد» في «🎓 علّم مساعدك» (" + DataLink + ")، وصور منتجات «متجري» بيرفعها من الموقع.",
            };
        }

        static async Task<string> SendExample(int siteId, string chatKey, string chat, int line)
        {
            const string caption = "📊 ملف منتجات «متجري»: اكتب منتجاتك مكان سطور المثال (اسم المنتج والسعر لازم، والباقي اختياري، وشرح كل عمود في صفحة «اقرا الأول»)، وابعتهولي هنا تاني وهرفعها على متجرك على طول. الصور بترفعها بعدها من الموقع.";
            try
            {
                StoreInfo site; string token, from; bool works;
                using (var c = Db.Open()) { site = Db.StoreById(c, siteId); if (site == null) return "ابعتله اللينك ده ينزّل منه الملف: " + ExampleLink; token = WaAccount.Token(c, site); from = WaLines.InstanceOf(c, site, line); works = WaLines.Works(c, site, line); }
                if (token == null || from == null || !works || !Web.Allow("wa-xls:" + siteId + ":" + chatKey, 3, TimeSpan.FromHours(1))) return "ماقدرتش أبعت الملف نفسه دلوقتي. ابعتله اللينك ده ينزّل منه الملف: " + ExampleLink + " ، ويملاه ويبعته هنا.";
                var id = await Wapilot.SendDocument(token, from, chat, ShopExcel.ExampleFile(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "منتجات-متجري.xlsx", caption, "sb-xls-" + siteId + "-" + chatKey + "-" + DateTime.UtcNow.Ticks);
                if (id == null) return "الرقم ده مش بيبعت ملفات. ابعتله اللينك ده ينزّل منه الملف: " + ExampleLink + " ، ويملاه ويبعته هنا.";
                using (var c = Db.Open()) WhatsAppBot.Save(c, siteId, chatKey, false, "📎 ملف: منتجات-متجري.xlsx\n" + caption, null, null, line);
                return "الملف اتبعتله ومعاه شرح قصير. ردك سطر واحد بس (زي «بعتلك الملف 👆 املاه وابعتهولي هنا»)، وماتبعتش الملف تاني.";
            }
            catch (Exception ex) { Log.Error(ex); return "ماقدرتش أبعت الملف. ابعتله اللينك ده ينزّل منه الملف: " + ExampleLink; }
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
