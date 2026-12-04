// «🚨 المساعد وقف يرد» (the user, 2026-12-04: the site chat answered «حصلت مشكلة صغيرة» to every question, a WhatsApp customer got
// no answer, and nobody could tell why). When Anthropic refuses every call for a reason of the account (the balance ran out, the
// spend limit, the key, the model setting), every assistant on every channel stops at once. Log.Error hands each exception here:
// on such a refusal the admin hears it on WhatsApp (once an hour while it lasts) and admin.html shows a red bar; the first answer
// that works again (Db.AddUsage) ends it, with a «رجع يرد» message when the admin was told.
// A busy API (429 rate limits, 529 overloaded, 5xx) isn't this: the SDK retries it and it passes by itself.
// The state is one AppSettings row ("AiSeen", each value short: the column holds 400 characters).
using System;
using System.Data.SqlClient;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Web.Hosting;
using Anthropic.Exceptions;

namespace RiwaqChat
{
    public static class AiWatch
    {
        public class Seen { public string DownSince, Kind, Error, AlertedAt; }
        static volatile int state = -1;   // -1 not read yet, 0 answering, 1 refused
        static readonly JsonSerializerOptions Opts = new JsonSerializerOptions { IncludeFields = true };

        // ---------- what kind of refusal (null: not one of the account's) ----------
        public static string Kind(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (e is InvalidOperationException && (e.Message ?? "").Contains("AnthropicApiKey")) return "nokey";
                var se = e as AnthropicServiceException;
                if (se == null) continue;
                string m = ((se.ApiMessage ?? "") + " " + (se.ErrorCode ?? "") + " " + e.GetType().Name).ToLowerInvariant();
                if (m.Contains("credit balance")) return "credit";
                if (m.Contains("usage limit") || m.Contains("spend")) return "limit";
                if (m.Contains("on hold") || m.Contains("onhold")) return "hold";
                if (e is AnthropicUnauthorizedException || e is AnthropicForbiddenException) return "key";
                if (e is AnthropicNotFoundException && m.Contains("model")) return "model";
            }
            return null;
        }

        static string ApiText(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                var se = e as AnthropicServiceException;
                if (se != null && !string.IsNullOrWhiteSpace(se.ApiMessage)) return se.ApiMessage;
            }
            return ex.GetBaseException().Message;
        }

        // in the admin's words: what happened, and where it is fixed
        public static string Why(string kind)
        {
            switch (kind)
            {
                case "credit": return "رصيد حساب Anthropic (اللي بيشغّل Claude) خلص";
                case "limit": return "حساب Anthropic وصل لحد الصرف الشهري اللي متحدد له";
                case "hold": return "Anthropic موقّفين الحساب من عندهم";
                case "key": return "مفتاح Claude مرفوض: اتلغى أو اتغيّر";
                case "nokey": return "مفيش مفتاح Claude في إعدادات الموقع";
                case "model": return "اسم موديل Claude في إعدادات الموقع مش موجود";
                default: return "Claude رافض الطلبات";
            }
        }
        public static string Fix(string kind)
        {
            switch (kind)
            {
                case "credit": return "اشحن الرصيد من console.anthropic.com ← Billing، والمساعد بيرجع يرد لوحده من غير ما تعمل حاجة تانية.";
                case "limit": return "ارفع الحد من console.anthropic.com ← Limits، أو استنى لحد ما الحد يتجدد.";
                case "hold": return "ادخل console.anthropic.com واقرا رسالتهم، أو كلّم الدعم بتاعهم.";
                case "key":
                case "nokey": return "اعمل مفتاح جديد من console.anthropic.com ← API Keys، وحطه في GitHub ← Settings ← Secrets باسم ANTHROPIC_API_KEY، وبعدين انشر الموقع تاني.";
                case "model": return "صلّح AnthropicModel في web.template.config (الافتراضي claude-haiku-5-5) وانشر الموقع تاني.";
                default: return "";
            }
        }

        // for «🩺»: the reason in words when it's the account's, then what Anthropic said
        public static string Detail(Exception ex)
        {
            string k = null; try { k = Kind(ex); } catch { }
            string api = ApiText(ex);
            return k == null ? api : Why(k) + ". " + api;
        }

        // ---------- from Log.Error: every exception passes here (never throws, never slow) ----------
        public static void Saw(Exception ex)
        {
            string k;
            try { k = Kind(ex); } catch { return; }
            if (k == null) return;
            if (!Web.Allow("ai-watch-down", 1, TimeSpan.FromMinutes(1))) return;   // every failing message lands here: one write a minute
            string api = ApiText(ex);
            try { HostingEnvironment.QueueBackgroundWorkItem(async ct => { try { await Down(k, api); } catch (Exception e) { Log.Error(e); } }); } catch { }
        }

        static async System.Threading.Tasks.Task Down(string kind, string api)
        {
            string text = null, idem = null;
            using (var c = Db.Open())
            {
                var s = Load(c);
                var now = DateTime.UtcNow;
                if (s.DownSince == null) s.DownSince = now.ToString("o");
                s.Kind = kind; s.Error = Cut(api, 120);
                DateTime last;
                bool tell = s.AlertedAt == null || !DateTime.TryParse(s.AlertedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out last) || now - last >= TimeSpan.FromHours(1);
                if (tell) s.AlertedAt = now.ToString("o");
                Keep(c, s); state = 1;
                if (tell)
                {
                    text = "🚨 *المساعد وقف يرد في كل المتاجر*\n" + Why(kind) + "، فكل رسالة بتوصل لأي متجر (واتساب وماسنجر وإنستجرام وشات الموقع) مش بيترد عليها.\n\n" +
                           "*الحل:* " + Fix(kind) + "\n\nرسالة Anthropic: " + Cut(api, 160) + "\n\nهبعتلك تاني كل ساعة لحد ما يرجع، وأول ما يرجع يرد هقولك.";
                    idem = "sb-ai-down-" + now.ToString("yyyyMMddHH", CultureInfo.InvariantCulture);
                }
            }
            if (text != null) await WaBridge.ToAdmin(text, idem);
        }

        // ---------- from Db.AddUsage: an answer worked ----------
        public static void Ok(SqlConnection c)
        {
            if (state == 0) return;
            try
            {
                var s = Load(c);
                if (s.DownSince == null) { state = 0; return; }
                Keep(c, new Seen()); state = 0;
                if (s.AlertedAt == null) return;
                DateTime since; string took = "";
                if (DateTime.TryParse(s.DownSince, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out since)) took = " بعد " + Took(DateTime.UtcNow - since);
                string text = "✅ *المساعد رجع يرد*" + took + ".\nClaude بيقبل الطلبات تاني، والرسايل الجديدة بيترد عليها عادي.";
                string idem = "sb-ai-up-" + DateTime.UtcNow.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture);
                HostingEnvironment.QueueBackgroundWorkItem(async ct => { try { await WaBridge.ToAdmin(text, idem); } catch (Exception e) { Log.Error(e); } });
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- the admin page ----------
        public static Dictionary<string, object> Json(SqlConnection c)
        {
            var s = Load(c);
            if (s.DownSince == null) return null;
            return new Dictionary<string, object> { { "since", s.DownSince }, { "kind", s.Kind ?? "" }, { "why", Why(s.Kind) }, { "fix", Fix(s.Kind) }, { "error", s.Error ?? "" } };
        }

        static Seen Load(SqlConnection c)
        {
            var v = Billing.Get(c, "AiSeen");
            if (string.IsNullOrEmpty(v)) return new Seen();
            try { return JsonSerializer.Deserialize<Seen>(v, Opts) ?? new Seen(); } catch { return new Seen(); }
        }
        static void Keep(SqlConnection c, Seen s)
        {
            Billing.Set(c, "AiSeen", s.DownSince == null ? "" : JsonSerializer.Serialize(s, Opts));
        }
        static string Cut(string s, int n) { s = (s ?? "").Replace("\n", " ").Trim(); return s.Length > n ? s.Substring(0, n) + "…" : s; }
        static string Took(TimeSpan t)
        {
            if (t.TotalMinutes < 2) return "دقيقة";
            if (t.TotalMinutes < 60) return ((int)t.TotalMinutes).ToString(CultureInfo.InvariantCulture) + " دقيقة";
            if (t.TotalHours < 48) return ((int)t.TotalHours).ToString(CultureInfo.InvariantCulture) + " ساعة";
            return ((int)t.TotalDays).ToString(CultureInfo.InvariantCulture) + " يوم";
        }
    }
}
