// «ابعتلي صور»: the assistant sends a «متجري» product's own pictures in the chat, on WhatsApp, Messenger and Instagram.
// The 2026-12-22 review: ~60 customers asked for pictures, got «مش هقدر أبعت الصور هنا» and a link, and the owner sent them by hand.
// The tool only picks the pictures; the channel sends them right after the reply's words (Take), so the words come first.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class ChatPhotos
    {
        public const string ToolName = "send_product_photos";
        // 2026-12-29 (a suit in 8 colours): 4 in the product's order meant black and burgundy never went, and her customers kept asking.
        // A product with a picture per colour sends every colour. 8 is all of one reply's: our WhatsApp server sends about 20 messages a
        // minute from a number, so more would hold up the store's other customers. Two products («القطيفة والريب») share the 8 between them.
        public const int Max = 4;                  // a product without a picture per colour
        public const int MaxReply = 8;             // one picture of each colour (Shops.MaxImages is 8 too), and all of a reply's pictures
        const int ShownHours = 6;                  // a picture sent in this chat in the last 6 h isn't sent again

        // the channels that can carry a picture ("wa:<chat>", "fb:<id>", "ig:<id>"); the site chat has its product cards (ChatCards.cs)
        public static bool ChannelOk(string ip) { return ip != null && (ip.StartsWith("wa:") || ip.StartsWith(MetaApp.Fb + ":") || ip.StartsWith(MetaApp.Ig + ":")); }

        // one product's pictures in this reply: Urls = what it would send, Say = each one's colour (null = none), Take = how many go
        class Part { public int Id, Take; public string Name; public List<string> Urls = new List<string>(), Say = new List<string>(); }
        class Pending
        {
            public readonly List<Part> Parts = new List<Part>(); public DateTime At;
            // MaxReply shared one by one, so two products get 4 and 4, and a small one leaves its room to the other
            public void Share()
            {
                foreach (var p in Parts) p.Take = 0;
                for (int left = MaxReply; left > 0;)
                {
                    int was = left;
                    foreach (var p in Parts) if (left > 0 && p.Take < p.Urls.Count) { p.Take++; left--; }
                    if (left == was) return;
                }
            }
            public List<string> Urls { get { return Parts.SelectMany(p => p.Urls.Take(p.Take)).Distinct().ToList(); } }
        }
        static readonly ConcurrentDictionary<string, Pending> Waiting = new ConcurrentDictionary<string, Pending>();   // chat#run -> its pictures
        // Two replies of one chat can be written at once (Turns.cs), and each has its own pictures: the older one, thrown away, used to take
        // the newer one's with it (2026-12-29). The channel says which reply it is writing (Start); it flows into the tools it runs.
        static readonly System.Threading.AsyncLocal<long> Run = new System.Threading.AsyncLocal<long>();
        public static void Start(long rowId)
        {
            Run.Value = rowId;
            if (Waiting.Count > 500) foreach (var k in Waiting.Where(x => DateTime.UtcNow - x.Value.At > TimeSpan.FromMinutes(5)).Select(x => x.Key).ToList()) { Pending w; Waiting.TryRemove(k, out w); }
        }
        static string Key(string ip) { return ip + "#" + Run.Value; }
        static readonly ConcurrentDictionary<string, DateTime> Sent = new ConcurrentDictionary<string, DateTime>();   // chat|url -> when
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        // in ShopBot.Prompt (its tools are added after the channel note is put together, so an ExtraTool.Prompt would not be read)
        public const string Prompt = "- صور المنتجات (لو عندك أداة " + ToolName + "): لو الزبون طلب صورة أو صور أو «ورّيني» أو «صورة على الطبيعة» لمنتج أو لون، نادي أداة " + ToolName
            + " برقم المنتج من أداة المنتجات (واللون لو حدّده). من غير لون بتبعت صورة لكل لون من ألوانه، ولو طلب صور منتجين أو لونين ناديها مرة لكل واحد. الصور بتتبعت له في الشات بعد ردك على طول: ردك يبقى سطر قصير زي «دي صور الشال الكبير 👇» من غير لينك. "
            + "ماتقولش أبدًا إنك مش قادر تبعت صور. ولو الأداة قالت إن المنتج مالوش صور، ابعتله لينك المنتج بس. ماتناديهاش لو الزبون ماطلبش صور. ولو طلب تاني صور اتبعتتله قبل كده، أو قال إنها ماوصلتش أو مش بتفتح: ناديها تاني ومعاها again = true، وماتقولوش أبدًا «مش هبعتها تاني» أو «شوفها فوق».\n";

        public static ChatHandler.ExtraTool Tool(string ip, Func<Func<ShopData, string>, string> with)
        {
            return new ChatHandler.ExtraTool
            {
                Def = new Tool
                {
                    Name = ToolName,
                    Description = "يبعت صور منتج من المتجر للزبون في الشات (بعد ردك). استخدمها بس لما الزبون يطلب صور. من غير لون = صورة لكل لون من ألوان المنتج (لحد " + MaxReply + " صور في الرد)، ومع لون = صور اللون ده.",
                    InputSchema = new InputSchema
                    {
                        Properties = new Dictionary<string, JsonElement>
                        {
                            ["product_id"] = JsonSerializer.SerializeToElement(new { type = "integer", description = "رقم المنتج زي ما أداة المنتجات رجّعته." }),
                            ["color"] = JsonSerializer.SerializeToElement(new { type = "string", description = "اللون اللي الزبون عايز يشوفه، لو قاله." }),
                            // 2027-01-01, daily review: «ابعتيها تاني» / «اللينك مش بيفتح» got «اتبعتت فوق… مش هبعتها تاني» up to 3 times, and the owner sent them by hand
                            ["again"] = JsonSerializer.SerializeToElement(new { type = "boolean", description = "true لو الزبون طلب الصور دي تاني، أو قال إنها ماوصلتش أو مش بتفتح أو مش ظاهرة. غير كده سيبها." }),
                        },
                        Required = new List<string> { "product_id" }
                    }
                },
                Run = tu => Task.FromResult(with(d => Pick(d, ip, Int(tu, "product_id"), Str(tu, "color"), Bool(tu, "again")))),
                Prompt = null
            };
        }

        static string Pick(ShopData d, string ip, int id, string color, bool again = false)
        {
            ShopProd p;
            if (!d.ById.TryGetValue(id, out p) || !p.Shown) return "مفيش منتج بالرقم ده. دوّر عليه بأداة المنتجات الأول.";
            var paths = new List<string>();
            color = (color ?? "").Trim();
            // a colour (or shape...) with its own picture, in the owner's order, the ones in stock first
            var linked = p.Vars.Where(x => x.Active && !string.IsNullOrEmpty(x.Image)).OrderBy(x => p.Can(x) ? 0 : 1).ToList();
            foreach (var v in linked.Where(x => color.Length > 0 && x.Vals.Any(o => Same(o, color)))) if (!paths.Contains(v.Image)) paths.Add(v.Image);
            bool one = paths.Count > 0; int most = Max;   // one: the colour he asked for
            if (!one)
            {
                foreach (var v in linked) if (!paths.Contains(v.Image)) paths.Add(v.Image);
                if (paths.Count > 1) most = Math.Max(Max, paths.Count); else paths.Clear();
            }
            // then the product's own pictures; when he asked for one colour, not the other colours' pictures
            var others = new HashSet<string>(one ? linked.Select(x => x.Image) : new string[0]);
            foreach (var x in p.Pics.Where(x => !string.IsNullOrEmpty(x.Path) && !others.Contains(x.Path))) if (!paths.Contains(x.Path)) paths.Add(x.Path);
            if (paths.Count == 0) return "المنتج ده مالوش صور في المتجر: ابعت لينكه بس.";
            var now = DateTime.UtcNow; DateTime t;
            var part = new Part { Id = id, Name = p.Name };
            foreach (var x in paths)
            {
                var u = d.ImgUrl(x);
                if (!again && Sent.TryGetValue(ip + "|" + u, out t) && now - t < TimeSpan.FromHours(ShownHours)) continue;   // again: he asked for them once more
                part.Urls.Add(u); part.Say.Add(ColourOf(linked, x));
                if (part.Urls.Count >= Math.Min(most, MaxReply)) break;
            }
            if (part.Urls.Count == 0) return "الصور دي اتبعتت للزبون في المحادثة دي قبل كده. لو هو طالبها تاني أو قال إنها ماوصلتش أو مش بتفتح، نادي الأداة تاني بنفس المنتج ومعاها again = true. غير كده قوله إنها فوق في الشات.";
            var w = Waiting.AddOrUpdate(Key(ip), k => new Pending { At = now }, (k, old) => now - old.At > TimeSpan.FromMinutes(3) ? new Pending { At = now } : old);
            lock (w)
            {
                var same = w.Parts.FirstOrDefault(x => x.Id == id);   // «الأسود والنبيتي»: two calls for one product
                if (same == null) w.Parts.Add(part);
                else for (int i = 0; i < part.Urls.Count; i++) if (!same.Urls.Contains(part.Urls[i])) { same.Urls.Add(part.Urls[i]); same.Say.Add(part.Say[i]); }
                w.Share();
                return Told(w);
            }
        }

        // what the assistant is told: what goes of each product, by colour, and what stays for the next message. The last call's answer is
        // the right one when a second product took half the room
        static string Told(Pending w)
        {
            var sb = new System.Text.StringBuilder(w.Parts.Count > 1 ? "الصور اللي هتتبعت في الرد ده كله (" + w.Urls.Count + "، وده بدل أي عدد اتقالك قبل كده في نفس الرد): " : "");
            sb.Append(string.Join("، و", w.Parts.Where(p => p.Take > 0).Select(p => p.Take + " من «" + p.Name + "»" + List(p.Say.Take(p.Take)))));
            sb.Append(" هتتبعت للزبون بعد ردك على طول. اكتب سطر قصير بس، من غير لينك، وماتقولش إنك مش قادر تبعت صور.");
            var rest = w.Parts.Where(p => p.Say.Skip(p.Take).Any(x => x != null)).Select(p => "«" + p.Name + "»" + List(p.Say.Skip(p.Take))).ToList();
            if (rest.Count > 0) sb.Append(" ألوان مش هتوصله دلوقتي: ").Append(string.Join("، و", rest)).Append(": قوله إن فيه الألوان دي كمان وتبعتله صورها لو حابب.");
            return sb.ToString();
        }
        static string List(IEnumerable<string> say) { var l = say.Where(x => x != null).Distinct().ToList(); return l.Count == 0 ? "" : " (" + string.Join("، ", l) + ")"; }

        // the word that names a picture: the option value that all of its variants share and that isn't on every picture («أسود», not «وان سايز»)
        static string ColourOf(List<ShopVar> linked, string path)
        {
            var mine = linked.Where(v => v.Image == path).ToList(); if (mine.Count == 0) return null;
            return mine[0].Vals.FirstOrDefault(o => mine.All(v => v.Vals.Contains(o)) && linked.Any(v => !v.Vals.Contains(o)));
        }

        // the same colour, word by word: «نبيتي غامق» is a «نبيتي», but «لبني» isn't «بني» (its letters are inside it)
        internal static bool Same(string a, string b)
        {
            var x = Norm(a).Split(Gaps, StringSplitOptions.RemoveEmptyEntries); var y = Norm(b).Split(Gaps, StringSplitOptions.RemoveEmptyEntries);
            return x.Length > 0 && y.Length > 0 && (x.All(y.Contains) || y.All(x.Contains));
        }
        static readonly char[] Gaps = { ' ', '-', '/', '،', ',', '\t', '\n' };
        internal static string Norm(string s) { return (s ?? "").Trim().ToLowerInvariant().Replace("أ", "ا").Replace("إ", "ا").Replace("ة", "ه").Replace("ى", "ي").Replace("ال", ""); }

        // the pictures this reply picked (the channel sends them after the words); null when none
        public static List<string> Take(string ip)
        {
            Pending w;
            if (ip == null || !Waiting.TryRemove(Key(ip), out w) || DateTime.UtcNow - w.At > TimeSpan.FromMinutes(5)) return null;
            lock (w) { var l = w.Urls; return l.Count == 0 ? null : l; }
        }
        public static void Drop(string ip) { Pending w; if (ip != null) Waiting.TryRemove(Key(ip), out w); }   // the reply was thrown away
        // this reply picked pictures to send (only a look: Take still takes them); a reply with pictures is never «the same reply again» (Turns.Repeat)
        public static bool Has(string ip) { Pending w; if (ip == null || !Waiting.TryGetValue(Key(ip), out w) || DateTime.UtcNow - w.At > TimeSpan.FromMinutes(5)) return false; lock (w) return w.Urls.Count > 0; }
        public static void Shown(string ip, string url)
        {
            Sent[ip + "|" + url] = DateTime.UtcNow;
            if (Sent.Count > 20000) foreach (var k in Sent.Where(x => DateTime.UtcNow - x.Value > TimeSpan.FromHours(ShownHours)).Select(x => x.Key).ToList()) { DateTime t; Sent.TryRemove(k, out t); }
        }

        // 2027-01-01, the user: «محادثاتي» showed «دي صور الشال 👇» with no picture, so the owner thought none went. Each picture the server took is
        // kept as a row of its own after the reply: Media "shop:<link>" (Inbox.Picture loads it by Load), MsgId "auto:pic-…" so it is not
        // the assistant's turn, not read by Claude, not a reply counted from the plan, and no «اتردّ عليه»
        public const string MediaPrefix = "shop:", RowText = "[صورة من المتجر]";
        static string RowId() { return WhatsAppBot.AutoPrefix + "pic-" + Guid.NewGuid().ToString("N"); }
        public static void KeepWa(int storeId, string chatKey, int line, string url)
        {
            try { using (var c = Db.Open()) WhatsAppBot.Save(c, storeId, chatKey, false, RowText, RowId(), MediaPrefix + url, line); } catch (Exception ex) { Log.Error(ex); }
        }
        public static void KeepMeta(int storeId, string ch, string chat, string url)
        {
            try { using (var c = Db.Open()) MetaBot.Save(c, storeId, ch, chat, false, RowText, RowId(), MediaPrefix + url); } catch (Exception ex) { Log.Error(ex); }
        }

        // a picture's bytes for WhatsApp (Messenger and Instagram take the link itself); only the store's own picture host
        public static async Task<Tuple<byte[], string>> Load(string url)
        {
            Uri u; var host = ShopImages.Url("x"); Uri h;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || !Uri.TryCreate(host, UriKind.Absolute, out h) || !string.Equals(u.Host, h.Host, StringComparison.OrdinalIgnoreCase)) return null;
            using (var r = await Http.GetAsync(u))
            {
                if (!r.IsSuccessStatusCode) return null;
                var b = await r.Content.ReadAsByteArrayAsync();
                if (b.Length == 0 || b.Length > 5 * 1024 * 1024) return null;
                var ct = r.Content.Headers.ContentType?.MediaType ?? "";
                if (!ct.StartsWith("image/")) ct = url.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : url.EndsWith(".webp", StringComparison.OrdinalIgnoreCase) ? "image/webp" : "image/jpeg";
                return Tuple.Create(b, ct);
            }
        }

        static bool Bool(ToolUseBlock tu, string k) { JsonElement v; return tu.Input != null && tu.Input.TryGetValue(k, out v) && (v.ValueKind == JsonValueKind.True || (v.ValueKind == JsonValueKind.String && v.GetString() == "true")); }
        static int Int(ToolUseBlock tu, string k) { JsonElement v; int n; return tu.Input != null && tu.Input.TryGetValue(k, out v) && (v.ValueKind == JsonValueKind.Number ? v.TryGetInt32(out n) : int.TryParse(v.ValueKind == JsonValueKind.String ? v.GetString() : "", out n)) ? n : 0; }
        static string Str(ToolUseBlock tu, string k) { JsonElement v; return tu.Input != null && tu.Input.TryGetValue(k, out v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "") : ""; }
    }
}
