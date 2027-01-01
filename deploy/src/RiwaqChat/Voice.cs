// Customers' voice notes -> words for the assistant, on WhatsApp, Messenger, Instagram and Telegram. The user's choice
// (2026-11-29): Whisper on our own WhatsApp server (wa-bridge/src/stt.mjs, POST /stt), so the voice never goes to an
// outside company. Every plan: it costs no Claude tokens of its own, and the reply counts from the plan like any other.
// - The channel saves the voice note at once (Body = Placeholder, Media = "voice:<where it is>"): «محادثاتي» lists it and
//   plays it. When the assistant answers on that channel, HearRow runs in the background: the words take the Placeholder's
//   place ("🎤 <words>") and the channel's normal Reply runs, with all its own checks (bot on, quota, the owner talking...).
// - Can't be heard (no Whisper on the server, busy, down, nothing said): the customer is asked to type (Unheard).
//   A server with no Whisper (503 STT_OFF) or out of reach is not asked again for 10 minutes (Ready): the old answer then.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RiwaqChat
{
    public static class Voice
    {
        public const string Placeholder = "[الزبون بعت فويس]";
        public const string Tag = "🎤 ";
        public const string Prefix = "voice:";
        public const string Unheard = "معلش، مقدرتش أسمع الفويس ده كويس 🙏 ممكن تكتبلي سؤالك، أو تبعته تاني؟";
        // 2026-12-01, two real chats on Sellybot's own number: a clear «السلام عليكم» got «الكلام اتحوّل لكلام مكتوب بشكل آلي ومش كله
        // واضح» and the question it had just asked again; 3 s of nonsense got «مش واضح قصدك من كلامك» while the customer's own text
        // («عايز أعرف أكتر») went unanswered. Talk as if you heard them, whatever the store's data says about how voice notes work.
        public const string Note = "\n\n🎤 الفويس نوت: رسايل الزبون اللي أولها 🎤 هي فويس نوت بعته، ده الكلام اللي قاله. رد كأنك سمعته بنفسك:\n" +
            "- الكلام مفهوم: رد عليه عادي، ومتعلّقش على الفويس خالص. ماتقولش إنه اتحوّل لكلام ولا إنه مكتوب بشكل آلي ولا إن جزء منه مش واضح، حتى لو داتا المتجر بتشرح إزاي الفويس بيتسمع.\n" +
            "- فيه كلمة شكلها غلط أو بالفصحى: افهم المقصود من باقي الكلام والمحادثة. ولو حاجة مهمة مش واضحة (رقم، مقاس، لون، عنوان) اسأل عليها هي بس بلطف.\n" +
            "- الكلام كله مالوش معنى أو مالوش علاقة بالمحادثة: سيبه، ورد على اللي الزبون عايزه من رسايله التانية. ولو مفيش غيره، قوله بلطف إن الصوت مكانش واضح واطلب يكتبهالك أو يبعته تاني.\n" +
            "- لو ردك اللي قبله سأل سؤال أو شرح حاجة، ماتكررهاش: كمّل من عندها (مثلًا «السلام عليكم» بعد ردك = رد السلام بس وكمّل الكلام).\n" +
            // 2027-01-01, daily review: «الصوت مش واضح… اكتبلي» 15 times to one Lavin customer (he couldn't type) and 7 times in 8 minutes in store 273
            "- لو قلت قبل كده في المحادثة دي مرتين إن الصوت مش واضح، وجه فويس تاني مش مفهوم: ماتطلبش منه يكتب تاني ولا تقول «مش واضح» تاني (غالبًا مابيعرفش يكتب). " +
            "لو معاك أداة " + Handoff.ToolName + " ناديها مرة واحدة (السبب: الزبون بيبعت فويس بس ومش مفهوم، محتاج حد يكلّمه) وقوله «حد من المتجر هيكلّمك ويسمعك بنفسه 🙏». " +
            "ولو مفيش الأداة دي، ابعتله صور أو لينك أشهر منتج مرة واحدة وقوله يختار منه. وبعد كده أي فويس مش مفهوم ردك عليه كلمة قصيرة بس زي «تمام 🙏»، من غير نفس الكلام.";
        const int MaxBytes = 8 * 1024 * 1024;
        // our WhatsApp server (it carries its secret: no redirect is followed), and the customers' voice notes (SafeMediaHandler)
        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(200) };
        static readonly HttpClient Media = new HttpClient(new SafeMediaHandler()) { Timeout = TimeSpan.FromSeconds(200) };
        static Voice() { Http.DefaultRequestHeaders.UserAgent.ParseAdd("Sellybot/1.0"); }
        static DateTime offUntil = DateTime.MinValue;

        public static bool IsAudio(string type, string mime)
        {
            type = (type ?? "").ToLowerInvariant(); mime = (mime ?? "").ToLowerInvariant();
            return type == "ptt" || type == "voice" || type == "audio" || mime.StartsWith("audio/");
        }
        public static bool Is(string media) { return media != null && media.StartsWith(Prefix, StringComparison.Ordinal); }
        public static string Where(string media) { return Is(media) ? media.Substring(Prefix.Length) : media; }
        public static bool Heard(string body) { return body != null && body.StartsWith(Tag, StringComparison.Ordinal); }
        // asked only while the server last said it can hear (or hasn't been asked)
        public static bool Ready() { return DateTime.UtcNow >= offUntil; }
        static void Off() { offUntil = DateTime.UtcNow.AddMinutes(10); }

        public class Result { public string Text; public double Seconds; public bool Cut; }
        // Words: answer it as a message. Unclear: say Unheard. Off: our server has no Whisper (or is out of reach): the old answer.
        public enum Outcome { Words, Unclear, Off }
        public static string Sorry(Outcome o) { return o == Outcome.Off ? WaImages.MediaReply("ptt", null) : Unheard; }

        // The voice note saved as row rowId of chan's table, heard: its Body becomes "🎤 <words>" (and the chat list's last line).
        // where: our WhatsApp server's own /media link, a https link (Meta's CDN; Wapilot's, which may want its token), or tg:<file_id>.
        // -> Words: the caller answers as for any message. Otherwise it says Sorry(outcome).
        public static async Task<Outcome> HearRow(int storeId, string chan, string chat, long rowId, string where, string waToken = null)
        {
            Result r;
            try { r = await Hear(storeId, where, waToken); }
            catch (Exception ex) { Log.Error(ex); return Outcome.Unclear; }
            if (r == null) return Ready() ? Outcome.Unclear : Outcome.Off;
            if (string.IsNullOrWhiteSpace(r.Text)) return Outcome.Unclear;
            string body = Tag + r.Text + (r.Cut ? " … (الفويس طويل، ده أوله بس)" : "");
            int line; bool wa = Inbox.IsWa(chan, out line);
            using (var c = Db.Open())
            {
                using (var cmd = Db.Cmd(c, (wa ? "UPDATE dbo.WaMessages" : "UPDATE dbo.MetaMessages") + " SET Body=@b WHERE Id=@id AND StoreId=@s AND Body=@p",
                    "@b", body.Length > 4000 ? body.Substring(0, 4000) : body, "@id", rowId, "@s", storeId, "@p", Placeholder))
                    if (cmd.ExecuteNonQuery() == 0) return Outcome.Unclear;   // gone (the store deleted, the chat cleared)
                Inbox.Retext(c, storeId, chan, chat, Placeholder, body);
            }
            return Outcome.Words;
        }

        // -> the words ("" = nothing said), or null when this voice note can't be heard now
        public static async Task<Result> Hear(int storeId, string where, string waToken = null)
        {
            if (!Ready() || string.IsNullOrEmpty(where)) return null;
            string url, secret; TgLink tg = null;
            using (var c = Db.Open())
            {
                // the second server when there is one (WaBridge.cs: the bigger machine, Whisper is faster there); a voice note kept on the
                // first one is downloaded below and sent over
                if (WaBridge.Url2(c) != null && !string.IsNullOrEmpty(WaBridge.Secret2(c))) { url = WaBridge.Url2(c); secret = WaBridge.Secret2(c); }
                else { url = WaBridge.Url(c); secret = WaBridge.Secret(c); }
                if (where.StartsWith("tg:")) tg = Tg.Link(c, storeId);
            }
            if (string.IsNullOrEmpty(secret)) { Off(); return null; }

            object body;
            if (where.StartsWith("tg:"))
            {
                if (tg == null || tg.Token == null) return null;
                var b = await Tg.Download(tg.Token, where.Substring(3));
                if (b == null) return null;
                body = new Dictionary<string, object> { { "base64", Convert.ToBase64String(b) } };
            }
            else if (Ours(url, where)) body = new Dictionary<string, object> { { "media", where } };   // the voice note is already there
            else
            {
                var b = await Fetch(where, waToken);
                if (b == null) return null;
                body = new Dictionary<string, object> { { "base64", Convert.ToBase64String(b) } };
            }

            using (var req = new HttpRequestMessage(HttpMethod.Post, url.TrimEnd('/') + "/stt"))
            {
                req.Headers.TryAddWithoutValidation("X-Bridge-Secret", secret);
                req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
                HttpResponseMessage res;
                try { res = await Http.SendAsync(req); }
                catch (Exception ex) { Off(); Log.Error(new Exception("Voice: WhatsApp server unreachable: " + ex.GetType().Name)); return null; }
                using (res)
                {
                    string text = await res.Content.ReadAsStringAsync();
                    JsonElement root = default(JsonElement); bool parsed = false;
                    try { using (var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text)) { root = doc.RootElement.Clone(); parsed = true; } } catch { }
                    int status = (int)res.StatusCode;
                    if (status == 200 && parsed)
                    {
                        double sec; double.TryParse(WaJson.S(root, "seconds") ?? "0", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sec);
                        return new Result { Text = (WaJson.S(root, "text") ?? "").Trim(), Seconds = sec, Cut = WaJson.B(root, "cut") ?? false };
                    }
                    string code = parsed ? WaJson.S(root, "code") : null;
                    if (status == 503 || status == 404) Off();             // no Whisper there (or an older server without /stt)
                    else if (status != 429) Log.Error(new Exception("Voice: /stt -> " + status + " " + code));
                    return null;
                }
            }
        }

        // a link to our own WhatsApp server's /media (the same host as its address)
        static bool Ours(string bridgeUrl, string where)
        {
            Uri a, b;
            return Uri.TryCreate(bridgeUrl, UriKind.Absolute, out a) && Uri.TryCreate(where, UriKind.Absolute, out b)
                && string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase) && a.Port == b.Port && b.AbsolutePath.StartsWith("/media/", StringComparison.Ordinal);
        }

        static async Task<byte[]> Fetch(string url, string token)
        {
            if (!WaImages.SafeUrl(url)) return null;
            if (WaBridge.Is(token)) token = null;
            for (int attempt = 0; attempt < 2; attempt++)
                using (var req = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    if (attempt == 1) { if (string.IsNullOrEmpty(token)) return null; req.Headers.TryAddWithoutValidation("token", token); req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token); }
                    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
                    using (var res = await Media.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token))
                    {
                        if ((res.StatusCode == HttpStatusCode.Unauthorized || res.StatusCode == HttpStatusCode.Forbidden) && attempt == 0) continue;
                        if (!res.IsSuccessStatusCode || res.Content.Headers.ContentLength > MaxBytes) return null;
                        var bytes = await res.Content.ReadAsByteArrayAsync();
                        return bytes.Length == 0 || bytes.Length > MaxBytes ? null : bytes;
                    }
                }
            return null;
        }

        // what «محادثاتي» plays: the kind of sound these bytes are
        public static string Mime(byte[] b, string said)
        {
            if (b != null && b.Length > 12)
            {
                if (b[0] == 'O' && b[1] == 'g' && b[2] == 'g' && b[3] == 'S') return "audio/ogg";
                if ((b[0] == 'I' && b[1] == 'D' && b[2] == '3') || (b[0] == 0xFF && (b[1] & 0xE0) == 0xE0)) return "audio/mpeg";
                if (b[4] == 'f' && b[5] == 't' && b[6] == 'y' && b[7] == 'p') return "audio/mp4";
                if (b[0] == '#' && b[1] == '!' && b[2] == 'A' && b[3] == 'M' && b[4] == 'R') return "audio/amr";
                if (b[0] == 0x1A && b[1] == 0x45 && b[2] == 0xDF && b[3] == 0xA3) return "audio/webm";
                if (b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'A' && b[10] == 'V' && b[11] == 'E') return "audio/wav";
            }
            said = (said ?? "").ToLowerInvariant();
            return said.StartsWith("audio/") ? said : null;
        }
    }
}
