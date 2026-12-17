// «فيه نسخة جديدة» (the user, 2026-12-02): the phone app asks on every launch which version is the latest for its platform, and when its
// own is older it shows a window it can close («بعدين»); it asks again on the next launch (mobile-app lib/core/update.dart). Not forced:
// AppSettings AppMin / AdminAppMin still lock an old app out (UpdateScreen).
//   AppLatest_ios / AppLatest_android: "1.1.1+1072" (version + build; the build may be left out) · "" = no window
//   AppUrl_ios / AppUrl_android: where «حدّث دلوقتي» goes (the App Store / Google Play by default)
//   AppNotes: a line or two of what's new in it, shown in the window
//   iPhone: ios-testflight.yml tells the site each build that reached TestFlight (app.ashx?action=version-built&key=..., the key is
//   derived from AuthSecret like the cron's). AppBuilt_ios keeps it; only while AppAuto_ios is "1" it becomes the latest right away
//   (off by default since the app is on the App Store, 2026-12-14: a TestFlight build isn't there for its users yet).
//   For the App Store or Google Play (a review between the upload and the users) the admin turns that off and sets the version by hand.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;

namespace RiwaqChat
{
    public static class AppVersion
    {
        static readonly string[] Platforms = { "ios", "android" };
        static readonly Dictionary<string, string> DefaultUrl = new Dictionary<string, string> {
            { "ios", CanonicalHostModule.AppStoreUrl }, { "android", "https://play.google.com/store/apps/details?id=online.sellybot.app" } };
        static readonly Regex Ver = new Regex(@"^\d{1,4}\.\d{1,4}\.\d{1,4}(\+\d{1,7})?$");

        static string Url(SqlConnection c, string p) { var u = (Billing.Get(c, "AppUrl_" + p) ?? "").Trim(); return u.Length > 0 ? u : DefaultUrl[p]; }

        // what the app reads (no sign-in: the login screen asks too)
        public static Dictionary<string, object> Json(SqlConnection c)
        {
            var d = new Dictionary<string, object>();
            foreach (var p in Platforms) d[p] = new Dictionary<string, object> { { "latest", Billing.Get(c, "AppLatest_" + p) ?? "" }, { "url", Url(c, p) } };
            d["notes"] = Billing.Get(c, "AppNotes") ?? "";
            return d;
        }

        // the key ios-testflight.yml computes from the same AuthSecret (no new secret to keep)
        public static string BuiltKey()
        {
            var master = Web.Setting("AuthSecret");
            if (string.IsNullOrEmpty(master) || master.Length < 32) return null;
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(master)))
                return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes("sellybot-app-version")).Select(x => x.ToString("x2"))).Substring(0, 32);
        }

        // POST app.ashx?action=version-built&key=... {platform, version}: a build reached its testers
        public static void Built(HttpContext ctx, SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var want = BuiltKey(); var got = ctx.Request.QueryString["key"] ?? "";
            if (want == null || !Secrets.Same(Encoding.UTF8.GetBytes(want), Encoding.UTF8.GetBytes(got))) { res.StatusCode = 404; return; }
            string p = (Web.Str(b, "platform", 10) ?? "").ToLowerInvariant(), v = (Web.Str(b, "version", 20) ?? "").Trim();
            if (!Platforms.Contains(p) || !Ver.IsMatch(v)) { Web.Error(res, 400, "bad_request"); return; }
            Billing.Set(c, "AppBuilt_" + p, v + "|" + DateTime.UtcNow.ToString("o"));
            bool auto = Billing.Get(c, "AppAuto_" + p) == "1" && p == "ios";   // Android has no upload from GitHub yet: by hand
            if (auto) Billing.Set(c, "AppLatest_" + p, v);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "latest", auto } });
        }

        // admin.html «📱 تحديث الأبلكيشن»
        public static Dictionary<string, object> AdminJson(SqlConnection c)
        {
            var d = new Dictionary<string, object> { { "notes", Billing.Get(c, "AppNotes") ?? "" } };
            foreach (var p in Platforms)
            {
                var built = (Billing.Get(c, "AppBuilt_" + p) ?? "").Split('|');
                d[p] = new Dictionary<string, object> {
                    { "latest", Billing.Get(c, "AppLatest_" + p) ?? "" }, { "url", Billing.Get(c, "AppUrl_" + p) ?? "" }, { "defaultUrl", DefaultUrl[p] },
                    { "auto", p == "ios" && Billing.Get(c, "AppAuto_" + p) == "1" }, { "built", built[0] }, { "builtAt", built.Length > 1 ? built[1] : "" } };
            }
            return d;
        }

        public static void AdminSave(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var save = new List<Action>();
            foreach (var p in Platforms)
            {
                var o = b.ContainsKey(p) ? b[p] as Dictionary<string, object> : null;
                if (o == null) continue;
                var v = (Web.Str(o, "latest", 20) ?? "").Trim();
                if (v.Length > 0 && !Ver.IsMatch(v)) { Web.Error(res, 400, "bad_version", "اكتب النسخة كده: 1.1.2 أو 1.1.2+1080"); return; }
                var u = (Web.Str(o, "url", 300) ?? "").Trim();
                if (u.Length > 0 && !(u.StartsWith("https://") || u.StartsWith("itms-beta://") || u.StartsWith("itms-apps://") || u.StartsWith("market://"))) { Web.Error(res, 400, "bad_url", "اللينك لازم يبدأ بـ https://"); return; }
                string pp = p; bool auto = o.ContainsKey("auto") && o["auto"] is bool && (bool)o["auto"];
                save.Add(() => { Billing.Set(c, "AppLatest_" + pp, v); Billing.Set(c, "AppUrl_" + pp, u); if (pp == "ios") Billing.Set(c, "AppAuto_ios", auto ? "1" : "0"); });
            }
            if (b.ContainsKey("notes")) { var n = (Web.Str(b, "notes", 300) ?? "").Trim(); save.Add(() => Billing.Set(c, "AppNotes", n)); }
            foreach (var a in save) a();
            Web.Json(res, 200, AdminJson(c));
        }
    }
}
