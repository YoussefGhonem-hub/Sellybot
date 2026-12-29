// The assistant understands pictures customers send on WhatsApp (plan gate "waimages", on top of the WhatsApp service).
// Wapilot's webhook carries the picture as payload.media { url, mimetype }. The picture is downloaded only when the assistant
// answers, and only for the customer's newest turn (up to 10 pictures, it was 3 until 2026-12-29: a merchant sent his product's 8 colours
// and heard «وصلتني 3 صور»); older pictures stay in the history as words.
// Voice notes, videos and files still get a short "please type" reply: voice notes need a speech-to-text service the owner
// hasn't chosen yet (the user's call, 2026-11-17).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class WaImages
    {
        public const string Feature = "waimages";
        public const string Placeholder = "[الزبون بعت صورة]";
        public const int MaxPerTurn = 10;
        const int MaxTurn = 18 * 1024 * 1024;   // all of a turn's pictures together, as sent (base64): a request to Claude ends at 32 MB
        const int MaxBytes = 5 * 1024 * 1024;   // Claude's limit per image
        static readonly HttpClient Http = new HttpClient(new SafeMediaHandler()) { Timeout = TimeSpan.FromSeconds(20) };
        static readonly Dictionary<string, string> Types = new Dictionary<string, string> {
            { "image/jpeg", "image/jpeg" }, { "image/jpg", "image/jpeg" }, { "image/png", "image/png" }, { "image/webp", "image/webp" }, { "image/gif", "image/gif" } };

        public static bool IsImage(string type, string mime)
        {
            mime = (mime ?? "").ToLowerInvariant();
            if (mime.StartsWith("image/")) return Types.ContainsKey(mime.Split(';')[0].Trim());   // stickers (webp) count; svg/heic don't
            return type == "image";
        }

        // what a message with no words is, as it's kept in the chat («محادثاتي» and the assistant's history)
        public static string Label(string type, string mime)
        {
            type = type ?? ""; mime = (mime ?? "").ToLowerInvariant();
            if (type == "sticker" || mime == "image/webp") return "[ملصق]";
            if (type == "ptt" || type == "voice" || type == "audio" || mime.StartsWith("audio/")) return "[فويس]";
            if (type == "video" || mime.StartsWith("video/")) return "[فيديو]";
            if (type == "document" || mime.StartsWith("application/")) return "[ملف]";
            if (type == "image" || mime.StartsWith("image/")) return "[صورة]";
            if (type == "location") return "[لوكيشن]";
            if (type == "contact" || type == "vcard") return "[جهة اتصال]";
            return "[رسالة من غير كلام]";
        }

        // what to say when the bot can't take a message with media in it
        public static string MediaReply(string type, string mime)
        {
            type = type ?? ""; mime = (mime ?? "").ToLowerInvariant();
            if (type == "ptt" || type == "voice" || type == "audio" || mime.StartsWith("audio/"))
                return "معلش، مش بقدر أسمع الفويس نوت 🙏 اكتبلي سؤالك وأنا أرد عليك على طول.";
            if (type == "video" || mime.StartsWith("video/") || type == "document" || mime.StartsWith("application/"))
                return "معلش، مش بقدر أفتح الفيديوهات والملفات 🙏 اكتبلي سؤالك، أو ابعت صورة، وأنا أرد عليك على طول.";
            return "معلش، أنا بقرأ الرسايل المكتوبة بس 🙏 اكتبلي سؤالك وأنا أرد عليك على طول.";
        }

        // A media URL we're willing to fetch: https (or the local fake Wapilot in tests), never an address inside our own network
        public static bool SafeUrl(string url)
        {
            Uri u;
            if (string.IsNullOrEmpty(url) || url.Length > 800 || !Uri.TryCreate(url, UriKind.Absolute, out u)) return false;
            Uri testBase;
            if (Uri.TryCreate(Web.Setting("WapilotBase", "") ?? "", UriKind.Absolute, out testBase) && testBase.IsLoopback && u.IsLoopback && u.Port == testBase.Port) return true;
            // tests: our WhatsApp server running on this machine (web.config WaBridgeLocal = its http://127.0.0.1:<port>)
            if (Uri.TryCreate(Web.Setting("WaBridgeLocal", "") ?? "", UriKind.Absolute, out testBase) && testBase.IsLoopback && u.IsLoopback && u.Port == testBase.Port) return true;
            if (u.Scheme != "https" || u.IsLoopback || u.HostNameType == UriHostNameType.IPv6) return false;
            IPAddress ip;
            if (IPAddress.TryParse(u.Host, out ip))
            {
                var b = ip.GetAddressBytes();
                if (b[0] == 10 || b[0] == 127 || b[0] == 0 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 169 && b[1] == 254)) return false;
            }
            return !u.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) && !u.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
        }

        // The pictures of the customer's newest turn, by message id: the newest MaxPerTurn that load, together under MaxTurn. pics = newest first.
        public static async Task<Dictionary<long, ImageBlockParam>> Turn(IEnumerable<KeyValuePair<long, string>> pics, Func<string, Task<ImageBlockParam>> load)
        {
            var l = pics.Take(MaxPerTurn).ToList();
            var got = await Task.WhenAll(l.Select(async x => { try { return await load(x.Value); } catch (Exception ex) { Log.Error(ex); return null; } }));
            var d = new Dictionary<long, ImageBlockParam>(); int room = MaxTurn;
            for (int i = 0; i < l.Count; i++) { if (got[i] == null) continue; room -= Size(got[i]); if (room < 0) break; d[l[i].Key] = got[i]; }
            return d;
        }
        static int Size(ImageBlockParam p) { Base64ImageSource b; return p.Source.TryPickBase64Image(out b) ? b.Data.Length : 0; }

        // a turn's pictures into its message, oldest first; more than one: each under its number, so «الصورة التالتة» is the third
        public static void Add(List<ContentBlockParam> blocks, List<ImageBlockParam> pics)
        {
            for (int i = 0; i < pics.Count; i++) { if (pics.Count > 1) blocks.Add(new TextBlockParam { Text = "صورة " + (i + 1) + " من " + pics.Count + ":" }); blocks.Add(pics[i]); }
        }

        // seen = the pictures the assistant gets, sent = the ones in the customer's newest turn
        public static string NoteFor(int seen, int sent, bool owner = false)
        {
            if (seen == 0) return "";
            return (owner ? OwnerNote : Note) + (sent <= 1 ? "" : seen >= sent
                ? "\n- " + (owner ? "التاجر" : "الزبون") + " بعت " + sent + " صور ورا بعض، وكلها قدامك بالترتيب (صورة 1 هي الأقدم): بص عليها كلها قبل ما ترد، وماتقولش إن وصلك أقل من كده."
                : "\n- " + (owner ? "التاجر" : "الزبون") + " بعت " + sent + " صورة، وقدامك منهم " + seen + " بس: قوله بصراحة إنك شفت " + seen + " من " + sent + "، ولو محتاج الباقي اطلب منه يبعتهم تاني على دفعات (لحد " + MaxPerTurn + " في المرة).");
        }

        // The picture as an image block for Claude, or null (gone, too big, not a picture). Wapilot's media links may want its token.
        public static async Task<ImageBlockParam> Load(string url, string token)
        {
            if (!SafeUrl(url)) return null;
            if (WaBridge.Is(token)) token = null;   // our server's links are signed and expire: they need no header (and its secret stays home)
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    using (var req = new HttpRequestMessage(HttpMethod.Get, url))
                    {
                        if (attempt == 1 && !string.IsNullOrEmpty(token)) { req.Headers.TryAddWithoutValidation("token", token); req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token); }
                        using (var res = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead))
                        {
                            if ((res.StatusCode == HttpStatusCode.Unauthorized || res.StatusCode == HttpStatusCode.Forbidden) && attempt == 0) continue;
                            if (!res.IsSuccessStatusCode) return null;
                            var len = res.Content.Headers.ContentLength;
                            if (len.HasValue && len.Value > MaxBytes) return null;
                            string mime = (res.Content.Headers.ContentType != null ? res.Content.Headers.ContentType.MediaType : "") ?? "";
                            return FromBytes(await res.Content.ReadAsByteArrayAsync(), mime);
                        }
                    }
                }
                catch (Exception ex) { Log.Error(ex); return null; }
            }
            return null;
        }

        // A picture already downloaded (Telegram's file links carry the bot's token, so Telegram.cs fetches them itself):
        // an image block, or null (empty, too big, not a picture). mime may be null: the first bytes tell the format.
        public static ImageBlockParam FromBytes(byte[] bytes, string mime)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > MaxBytes) return null;
            string type;
            if (!Types.TryGetValue((mime ?? "").ToLowerInvariant(), out type)) type = Sniff(bytes);
            if (type == null) return null;
            return new ImageBlockParam { Source = new Base64ImageSource { Data = Convert.ToBase64String(bytes), MediaType = Media(type) } };
        }

        static MediaType Media(string type)
        {
            switch (type) { case "image/png": return MediaType.ImagePng; case "image/webp": return MediaType.ImageWebP; case "image/gif": return MediaType.ImageGif; default: return MediaType.ImageJpeg; }
        }

        // a media server that says application/octet-stream: tell the format from the first bytes
        static string Sniff(byte[] b)
        {
            if (b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
            if (b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
            if (b.Length > 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return "image/webp";
            if (b.Length > 6 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F') return "image/gif";
            return null;
        }

        // For the assistant, when the customer's newest turn has pictures in it
        // سيلّي with a merchant who has a store (2026-12-29: he sent «صوره النبيتي والاسود القطيفه» and was offered his own suit with its price)
        const string OwnerNote = "\n- صاحب المتجر بعتلك صورة لمتجره هو (موجودة في رسالته)، وهو مش زبون بيسأل عن منتج: ماترشّحلوش منتجاته ولا أسعارها. " +
            "لو قال المنتج أو اللون (زي «صورة النبيتي والأسود القطيفه»): بص على الصور واعرف كل صورة لأنهي لون بنفسك، هات المنتج بـ my_store_find، وحط كل صورة على لونها على طول بـ my_store_chat_photo (use_as=product ومعاه product_id و colour)، وبعدها قوله عملت إيه. " +
            "ماتسألوش أنهي صورة لأنهي لون لو اللون باين، واسأله سؤال واحد بس لو مش عارف الصورة لإيه أو لونين شبه بعض. " +
            "لو إيصال أو تحويل أو فاتورة أو أي ورقة: قوله إنها وصلت، من غير ما تحكم عليها. لو صورة شاشة لمشكلة: ساعده في المشكلة.";

        public const string Note = "\n- الزبون بعت صورة (موجودة في رسالته). لو صورة منتج: دوّر في منتجات المتجر على الأقرب ليها ورشّحه بالاسم والسعر واللينك، " +
            "ولو مش متأكد إنه نفس المنتج قول كده بصراحة واسأله سؤال يوضّح (اللون، المقاس، الخامة). ماتخترعش منتج مش في بيانات المتجر. " +
            "لو الصورة لمشكلة (منتج تالف، أوردر غلط): اعتذر بلطف ووضّح إن المتجر هيشوفها ويتابع معاه، وماتوعدش بحاجة. " +
            // 2026-12-18, store 242: the owner sent a file, the customer answered with a receipt, and the assistant said
            // «الإيصال ده مش من مركز باشحكيم، فممكن يكون اتبعت بالغلط» and offered a lab package
            "لو إيصال أو تحويل أو فاتورة أو أي ورقة: قوله إنها وصلت والمتجر هيراجعها ويرد عليه، من غير ما تحكم عليها. " +
            "ماتقولش أبدًا إن صورة أو إيصال «مش من المتجر» أو «اتبعت بالغلط»، وماتقارنش الاسم اللي عليها باسم المتجر (ممكن تكون لمعمل أو فرع أو حساب تبعه). " +
            "ولو المتجر نفسه بعت ملف أو صورة قبلها في الشات، يبقى صورة الزبون غالبًا رد عليه: ماتعلّقش على محتواها. وماتعرضش منتج أو عرض بعد صورة زي دي.";
    }

    // Media links come from customers' channels (WhatsApp, Messenger, Instagram, a merchant's own Meta app): every hop, the first and
    // each redirect, must pass WaImages.SafeUrl and its name must resolve to public addresses only, so a link can't send our server to
    // itself or a private network. A provider's token header never follows a redirect to another host. WaImages, Voice and «محادثاتي» use it.
    public class SafeMediaHandler : DelegatingHandler
    {
        const int MaxHops = 3;
        public SafeMediaHandler() : base(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { }

        static async Task<bool> Allowed(Uri u)
        {
            if (!WaImages.SafeUrl(u.AbsoluteUri)) return false;
            if (u.IsLoopback) return true;   // only the local test servers get past SafeUrl on this machine
            return await Shopify.IsPublicHost(u.DnsSafeHost).ConfigureAwait(false);
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var req = request; var url = req.RequestUri;
            for (int hop = 0; ; hop++)
            {
                if (!await Allowed(url).ConfigureAwait(false)) throw new HttpRequestException("media address not allowed");
                var res = await base.SendAsync(req, ct).ConfigureAwait(false);
                int code = (int)res.StatusCode;
                if (code < 300 || code > 399 || res.Headers.Location == null || hop >= MaxHops) return res;
                var next = res.Headers.Location.IsAbsoluteUri ? res.Headers.Location : new Uri(url, res.Headers.Location);
                res.Dispose();
                var again = new HttpRequestMessage(HttpMethod.Get, next);
                if (string.Equals(next.Host, url.Host, StringComparison.OrdinalIgnoreCase))
                    foreach (var h in req.Headers) again.Headers.TryAddWithoutValidation(h.Key, h.Value);
                req = again; url = next;
            }
        }
    }
}
