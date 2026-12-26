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
        public const int Max = 4;                  // pictures in one reply
        const int ShownHours = 6;                  // a picture sent in this chat in the last 6 h isn't sent again

        // the channels that can carry a picture ("wa:<chat>", "fb:<id>", "ig:<id>"); the site chat has its product cards (ChatCards.cs)
        public static bool ChannelOk(string ip) { return ip != null && (ip.StartsWith("wa:") || ip.StartsWith(MetaApp.Fb + ":") || ip.StartsWith(MetaApp.Ig + ":")); }

        class Pending { public List<string> Urls = new List<string>(); public DateTime At; }
        static readonly ConcurrentDictionary<string, Pending> Waiting = new ConcurrentDictionary<string, Pending>();
        static readonly ConcurrentDictionary<string, DateTime> Sent = new ConcurrentDictionary<string, DateTime>();   // chat|url -> when
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        // in ShopBot.Prompt (its tools are added after the channel note is put together, so an ExtraTool.Prompt would not be read)
        public const string Prompt = "- صور المنتجات (لو عندك أداة " + ToolName + "): لو الزبون طلب صورة أو صور أو «ورّيني» أو «صورة على الطبيعة» لمنتج أو لون، نادي أداة " + ToolName
            + " برقم المنتج من أداة المنتجات (واللون لو حدّده). الصور بتتبعت له في الشات بعد ردك على طول: ردك يبقى سطر قصير زي «دي صور الشال الكبير 👇» من غير لينك. "
            + "ماتقولش أبدًا إنك مش قادر تبعت صور. ولو الأداة قالت إن المنتج مالوش صور، ابعتله لينك المنتج بس. ماتناديهاش لو الزبون ماطلبش صور.\n";

        public static ChatHandler.ExtraTool Tool(string ip, Func<Func<ShopData, string>, string> with)
        {
            return new ChatHandler.ExtraTool
            {
                Def = new Tool
                {
                    Name = ToolName,
                    Description = "يبعت صور منتج من المتجر للزبون في الشات (بعد ردك). استخدمها بس لما الزبون يطلب صور. لو فيه لون، صورة اللون ده الأول.",
                    InputSchema = new InputSchema
                    {
                        Properties = new Dictionary<string, JsonElement>
                        {
                            ["product_id"] = JsonSerializer.SerializeToElement(new { type = "integer", description = "رقم المنتج زي ما أداة المنتجات رجّعته." }),
                            ["color"] = JsonSerializer.SerializeToElement(new { type = "string", description = "اللون اللي الزبون عايز يشوفه، لو قاله." }),
                        },
                        Required = new List<string> { "product_id" }
                    }
                },
                Run = tu => Task.FromResult(with(d => Pick(d, ip, Int(tu, "product_id"), Str(tu, "color")))),
                Prompt = null
            };
        }

        static string Pick(ShopData d, string ip, int id, string color)
        {
            ShopProd p;
            if (!d.ById.TryGetValue(id, out p) || !p.Shown) return "مفيش منتج بالرقم ده. دوّر عليه بأداة المنتجات الأول.";
            var paths = new List<string>();
            color = (color ?? "").Trim();
            if (color.Length > 0)
                foreach (var v in p.Vars.Where(x => x.Active && !string.IsNullOrEmpty(x.Image) && x.Vals.Any(o => Same(o, color))))
                    if (!paths.Contains(v.Image)) paths.Add(v.Image);
            foreach (var x in p.Pics.Where(x => !string.IsNullOrEmpty(x.Path))) if (!paths.Contains(x.Path)) paths.Add(x.Path);
            if (paths.Count == 0) return "المنتج ده مالوش صور في المتجر: ابعت لينكه بس.";
            var now = DateTime.UtcNow; DateTime t;
            var urls = paths.Select(x => d.ImgUrl(x)).Where(u => !(Sent.TryGetValue(ip + "|" + u, out t) && now - t < TimeSpan.FromHours(ShownHours))).ToList();
            if (urls.Count == 0) return "الصور دي اتبعتت للزبون في المحادثة دي قبل كده: ماتبعتهاش تاني، وقوله إنها فوق في الشات.";
            var w = Waiting.AddOrUpdate(ip, k => new Pending { At = now }, (k, old) => now - old.At > TimeSpan.FromMinutes(3) ? new Pending { At = now } : old);
            lock (w) { foreach (var u in urls) if (w.Urls.Count < Max && !w.Urls.Contains(u)) w.Urls.Add(u); }
            return w.Urls.Count + " صورة من «" + p.Name + "» هتتبعت للزبون بعد ردك على طول. اكتب سطر قصير بس، من غير لينك، وماتقولش إنك مش قادر تبعت صور.";
        }

        static bool Same(string a, string b)
        {
            a = Norm(a); b = Norm(b);
            return a.Length > 0 && b.Length > 0 && (a == b || a.Contains(b) || b.Contains(a));
        }
        static string Norm(string s) { return (s ?? "").Trim().ToLowerInvariant().Replace("أ", "ا").Replace("إ", "ا").Replace("ة", "ه").Replace("ى", "ي").Replace("ال", ""); }

        // the pictures this reply picked (the channel sends them after the words); null when none
        public static List<string> Take(string ip)
        {
            Pending w;
            if (ip == null || !Waiting.TryRemove(ip, out w) || DateTime.UtcNow - w.At > TimeSpan.FromMinutes(5)) return null;
            lock (w) return w.Urls.Count == 0 ? null : w.Urls.ToList();
        }
        public static void Drop(string ip) { Pending w; if (ip != null) Waiting.TryRemove(ip, out w); }   // the reply was thrown away
        // this reply picked pictures to send (only a look: Take still takes them); a reply with pictures is never «the same reply again» (Turns.Repeat)
        public static bool Has(string ip) { Pending w; if (ip == null || !Waiting.TryGetValue(ip, out w) || DateTime.UtcNow - w.At > TimeSpan.FromMinutes(5)) return false; lock (w) return w.Urls.Count > 0; }
        public static void Shown(string ip, string url)
        {
            Sent[ip + "|" + url] = DateTime.UtcNow;
            if (Sent.Count > 20000) foreach (var k in Sent.Where(x => DateTime.UtcNow - x.Value > TimeSpan.FromHours(ShownHours)).Select(x => x.Key).ToList()) { DateTime t; Sent.TryRemove(k, out t); }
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

        static int Int(ToolUseBlock tu, string k) { JsonElement v; int n; return tu.Input != null && tu.Input.TryGetValue(k, out v) && (v.ValueKind == JsonValueKind.Number ? v.TryGetInt32(out n) : int.TryParse(v.ValueKind == JsonValueKind.String ? v.GetString() : "", out n)) ? n : 0; }
        static string Str(ToolUseBlock tu, string k) { JsonElement v; return tu.Input != null && tu.Input.TryGetValue(k, out v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "") : ""; }
    }
}
