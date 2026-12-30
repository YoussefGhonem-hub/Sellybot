// api/tts.ashx — سيلّي's spoken answers in a real Egyptian voice (the user, 2026-12-30: «مفيش رد بالصوت»; Chrome on a computer has no
// Arabic voice). The browser's voice is never used: when this is off or fails, the widget shows the words only.
//   POST t=<up to 400 letters>  ->  audio/mpeg (Azure Speech, ar-EG-ShakirNeural: the user 2026-12-30 asked for a man's voice instead of «سلمى»)
// Only Sellybot's own pages (ShopByChat.OwnPage): a store's site or another site can't spend it. Azure's free tier (F0) is 0.5M letters a
// month and simply stops when that is used up (no bill), so a day's share (TtsDailyLetters, ~16,000) keeps one busy day or one abuser
// from using the whole month. Keys: AzureSpeechKey / AzureSpeechRegion in web.config (GitHub secrets AZURE_SPEECH_KEY / _REGION);
// not filled in = 404 "off", and the widget shows the words only.
using System;
using System.Net.Http;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public static class Tts
    {
        public const string Voice = "ar-EG-ShakirNeural";
        public const int MaxLetters = 400;
        static string Key(string n) { var v = (Web.Setting(n) ?? "").Trim(); return v.StartsWith("PUT-", StringComparison.Ordinal) ? "" : v; }
        public static string SpeechKey { get { return Key("AzureSpeechKey"); } }
        public static string Region { get { var r = Key("AzureSpeechRegion").ToLowerInvariant(); return r.Length > 0 && System.Text.RegularExpressions.Regex.IsMatch(r, "^[a-z0-9]{3,30}$") ? r : "swedencentral"; } }
        public static bool Ready { get { return SpeechKey.Length > 0; } }

        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 4000000 };

        // the day's letters (Cairo day); in memory: a restart gives a fresh share, which Azure's own monthly stop still bounds
        static readonly object DayLock = new object();
        static DateTime day; static int used;
        public static int DailyLetters { get { int n; return int.TryParse(Web.Setting("TtsDailyLetters", "16000"), out n) && n > 0 ? n : 16000; } }
        public static bool Spend(int letters)
        {
            var today = Carriers.Cairo(DateTime.UtcNow).Date;
            lock (DayLock)
            {
                if (today != day) { day = today; used = 0; }
                if (used + letters > DailyLetters) return false;
                used += letters; return true;
            }
        }

        public static string Ssml(string text)
        {
            return "<speak version=\"1.0\" xmlns=\"http://www.w3.org/2001/10/synthesis\" xml:lang=\"ar-EG\"><voice name=\"" + Voice + "\">" + SecurityElement.Escape(text) + "</voice></speak>";
        }

        public static async Task<byte[]> Speak(string text, CancellationToken ct)
        {
            using (var m = new HttpRequestMessage(HttpMethod.Post, "https://" + Region + ".tts.speech.microsoft.com/cognitiveservices/v1"))
            {
                m.Headers.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", SpeechKey);
                m.Headers.TryAddWithoutValidation("X-Microsoft-OutputFormat", "audio-24khz-48kbitrate-mono-mp3");
                m.Headers.TryAddWithoutValidation("User-Agent", "sellybot");
                m.Content = new StringContent(Ssml(text), Encoding.UTF8, "application/ssml+xml");
                using (var r = await Http.SendAsync(m, ct))
                {
                    if (!r.IsSuccessStatusCode) throw new TtsFailed((int)r.StatusCode);
                    return await r.Content.ReadAsByteArrayAsync();
                }
            }
        }
    }

    public class TtsFailed : Exception { public readonly int Status; public TtsFailed(int s) : base("Azure Speech answered " + s) { Status = s; } }

    public class TtsHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; res.Cache.SetCacheability(HttpCacheability.NoCache);
            try
            {
                if (req.HttpMethod != "POST") { Web.Error(res, 405, "method_not_allowed"); return; }
                if (!Tts.Ready) { Web.Error(res, 404, "off"); return; }
                if (!ShopByChat.OwnPage(req)) { Web.Error(res, 403, "forbidden"); return; }
                // the body read as UTF-8 by hand: the host's Request.Form turned the Arabic into marks Azure had nothing to say for (0 bytes)
                if (req.ContentLength > 16000) { Web.Error(res, 413, "too_long"); return; }
                string raw; using (var sr = new System.IO.StreamReader(req.InputStream, Encoding.UTF8)) raw = sr.ReadToEnd();
                var text = (HttpUtility.ParseQueryString(raw, Encoding.UTF8)["t"] ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
                if (text.Length == 0) { Web.Error(res, 400, "empty"); return; }
                if (text.Length > Tts.MaxLetters) text = text.Substring(0, Tts.MaxLetters);
                var ip = Web.Ip(req);
                if (!Web.Allow("tts:" + ip, 90, TimeSpan.FromMinutes(10)) || !Web.Allow("tts-day:" + ip, 400, TimeSpan.FromDays(1))) { Web.Error(res, 429, "rate_limited"); return; }
                if (!Tts.Spend(text.Length)) { Web.Error(res, 429, "day_used"); return; }
                byte[] mp3;
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(12))) mp3 = await Tts.Speak(text, cts.Token);
                if (mp3 == null || mp3.Length < 200) { Web.Error(res, 502, "voice_empty"); return; }   // nothing to say: the widget shows the words only
                res.StatusCode = 200; res.ContentType = "audio/mpeg";
                res.Headers["X-Content-Type-Options"] = "nosniff";
                res.OutputStream.Write(mp3, 0, mp3.Length);
            }
            catch (TtsFailed ex) { if (ex.Status != 429) Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 502, "voice_failed"); }
            catch (OperationCanceledException) { if (!res.HeadersWritten) Web.Error(res, 504, "timeout"); }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error"); }
        }
    }
}
