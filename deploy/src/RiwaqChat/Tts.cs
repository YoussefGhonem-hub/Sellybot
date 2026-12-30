// api/tts.ashx — سيلّي's spoken answers in a real Egyptian voice (the user, 2026-12-30: «مفيش رد بالصوت»; Chrome on a computer has no
// Arabic voice). The browser's voice is never used: when this is off or fails, the widget shows the words only.
//   POST t=<up to 400 letters>  ->  audio/wav (Google Gemini TTS, voice «Puck»: the user 2026-12-30 picked it from samples because Azure's
//   «شاكر» didn't sound Egyptian) or audio/mpeg (Azure Speech, ar-EG-ShakirNeural: used when Gemini has no key, fails or hits its limit)
// Only Sellybot's own pages (ShopByChat.OwnPage): a store's site or another site can't spend it. A day's share (TtsDailyLetters, ~16,000)
// keeps one busy day or one abuser from spending much: Gemini bills by spoken second (~$0.03 a minute from 2027-01-01), Azure's free tier
// (F0) is 0.5M letters a month and simply stops. Gemini's free tier is only 10 requests a day (one per sentence): after its 429, Azure
// speaks until Gemini is tried again. Keys: GeminiKey, AzureSpeechKey / AzureSpeechRegion in web.config (GitHub secrets GEMINI_API_KEY,
// AZURE_SPEECH_KEY / _REGION); none filled in = 404 "off", and the widget shows the words only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.Http;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Script.Serialization;

namespace RiwaqChat
{
    public static class Tts
    {
        public const string Voice = "ar-EG-ShakirNeural";
        public const string GeminiVoice = "Puck";
        // the model can be changed in web.config (GeminiTtsModel, e.g. the cheaper gemini-3.8-flash-lite-tts) without a new build
        public static string GeminiModel { get { var m = Key("GeminiTtsModel"); return System.Text.RegularExpressions.Regex.IsMatch(m, "^[a-z0-9.-]{3,60}$") ? m : "gemini-3.8-flash-tts"; } }
        // in English: an Arabic instruction was sometimes read out with the words («تمام.» came out 10 seconds long)
        const string GeminiStyle = "Read aloud in a natural, friendly Cairene Egyptian Arabic accent (not Modern Standard Arabic): ";
        public const int MaxLetters = 400;
        static string Key(string n) { var v = (Web.Setting(n) ?? "").Trim(); return v.StartsWith("PUT-", StringComparison.Ordinal) ? "" : v; }
        public static string SpeechKey { get { return Key("AzureSpeechKey"); } }
        public static string GeminiKey { get { return Key("GeminiKey"); } }
        public static string Region { get { var r = Key("AzureSpeechRegion").ToLowerInvariant(); return r.Length > 0 && System.Text.RegularExpressions.Regex.IsMatch(r, "^[a-z0-9]{3,30}$") ? r : "swedencentral"; } }
        public static bool Ready { get { return SpeechKey.Length > 0 || GeminiKey.Length > 0; } }

        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 6000000 };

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

        public class Audio { public byte[] Bytes; public string Type; }

        // Gemini first; after its limit (429) or a refusal it rests a while, so one answer doesn't keep switching between the two voices
        static DateTime geminiRest;
        public static async Task<Audio> Speak(string text, CancellationToken ct)
        {
            if (GeminiKey.Length > 0 && DateTime.UtcNow >= geminiRest)
            {
                try
                {
                    using (var g = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        g.CancelAfter(TimeSpan.FromSeconds(SpeechKey.Length > 0 ? 9 : 18));
                        var b = await Gemini(text, g.Token);
                        if (b != null && b.Length > 200) return new Audio { Bytes = b, Type = "audio/wav" };
                    }
                }
                catch (TtsFailed ex)
                {
                    if (ex.Status == 429) geminiRest = DateTime.UtcNow.AddMinutes(20);
                    else if (ex.Status == 400 || ex.Status == 401 || ex.Status == 403 || ex.Status == 404) { geminiRest = DateTime.UtcNow.AddHours(1); Log.Error(ex); }
                }
                catch (OperationCanceledException) { if (ct.IsCancellationRequested) throw; }   // Gemini slow: Azure says this one
                catch (Exception ex) { Log.Error(ex); }
                if (SpeechKey.Length == 0) throw new TtsFailed(502, "Gemini (no Azure key to fall back on)");
            }
            return new Audio { Bytes = await Azure(text, ct), Type = "audio/mpeg" };
        }

        public static string Ssml(string text)
        {
            return "<speak version=\"1.0\" xmlns=\"http://www.w3.org/2001/10/synthesis\" xml:lang=\"ar-EG\"><voice name=\"" + Voice + "\">" + SecurityElement.Escape(text) + "</voice></speak>";
        }

        static async Task<byte[]> Azure(string text, CancellationToken ct)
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

        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }

        static async Task<byte[]> Gemini(string text, CancellationToken ct)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = 16000000 };
            var body = D("contents", new object[] { D("parts", new object[] { D("text", GeminiStyle + text) }) },
                "generationConfig", D("responseModalities", new[] { "AUDIO" },
                    "speechConfig", D("languageCode", "ar-EG", "voiceConfig", D("prebuiltVoiceConfig", D("voiceName", GeminiVoice)))));
            using (var m = new HttpRequestMessage(HttpMethod.Post, "https://generativelanguage.googleapis.com/v1beta/models/" + GeminiModel + ":generateContent"))
            {
                m.Headers.TryAddWithoutValidation("x-goog-api-key", GeminiKey);
                m.Content = new StringContent(js.Serialize(body), Encoding.UTF8, "application/json");
                using (var r = await Http.SendAsync(m, ct))
                {
                    if (!r.IsSuccessStatusCode) throw new TtsFailed((int)r.StatusCode, "Gemini");
                    var j = js.DeserializeObject(await r.Content.ReadAsStringAsync()) as Dictionary<string, object>;
                    object o;
                    var cands = j != null && j.TryGetValue("candidates", out o) ? o as IList : null;
                    var c0 = cands != null && cands.Count > 0 ? cands[0] as Dictionary<string, object> : null;
                    var content = c0 != null && c0.TryGetValue("content", out o) ? o as Dictionary<string, object> : null;
                    var parts = content != null && content.TryGetValue("parts", out o) ? o as IList : null;
                    if (parts == null) return null;
                    foreach (var p in parts)
                    {
                        var pd = p as Dictionary<string, object>;
                        var inl = pd != null && pd.TryGetValue("inlineData", out o) ? o as Dictionary<string, object> : null;
                        if (inl == null || !inl.TryGetValue("data", out o) || !(o is string)) continue;
                        var raw = Convert.FromBase64String((string)o);
                        string mime = inl.TryGetValue("mimeType", out o) ? o as string ?? "" : "";
                        if (raw.Length >= 4 && raw[0] == 'R' && raw[1] == 'I' && raw[2] == 'F' && raw[3] == 'F') return raw;   // already a WAV file
                        var mr = System.Text.RegularExpressions.Regex.Match(mime, @"rate=(\d+)");
                        return Wav(raw, mr.Success ? int.Parse(mr.Groups[1].Value) : 24000);   // raw 16-bit sound (audio/L16)
                    }
                    return null;
                }
            }
        }

        static byte[] Wav(byte[] pcm, int rate)
        {
            var o = new byte[44 + pcm.Length];
            Action<int, string> s = (at, t) => { for (int i = 0; i < 4; i++) o[at + i] = (byte)t[i]; };
            Action<int, int> i32 = (at, v) => { o[at] = (byte)v; o[at + 1] = (byte)(v >> 8); o[at + 2] = (byte)(v >> 16); o[at + 3] = (byte)(v >> 24); };
            Action<int, int> i16 = (at, v) => { o[at] = (byte)v; o[at + 1] = (byte)(v >> 8); };
            s(0, "RIFF"); i32(4, 36 + pcm.Length); s(8, "WAVE"); s(12, "fmt "); i32(16, 16); i16(20, 1); i16(22, 1); i32(24, rate); i32(28, rate * 2);
            i16(32, 2); i16(34, 16); s(36, "data"); i32(40, pcm.Length);
            Buffer.BlockCopy(pcm, 0, o, 44, pcm.Length);
            return o;
        }
    }

    public class TtsFailed : Exception
    {
        public readonly int Status;
        public TtsFailed(int s, string who = "Azure Speech") : base(who + " answered " + s) { Status = s; }
    }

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
                Tts.Audio a;
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20))) a = await Tts.Speak(text, cts.Token);
                if (a == null || a.Bytes == null || a.Bytes.Length < 200) { Web.Error(res, 502, "voice_empty"); return; }   // nothing to say: the widget shows the words only
                res.StatusCode = 200; res.ContentType = a.Type;
                res.Headers["X-Content-Type-Options"] = "nosniff";
                res.OutputStream.Write(a.Bytes, 0, a.Bytes.Length);
            }
            catch (TtsFailed ex) { if (ex.Status != 429) Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 502, "voice_failed"); }
            catch (OperationCanceledException) { if (!res.HeadersWritten) Web.Error(res, 504, "timeout"); }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error"); }
        }
    }
}
