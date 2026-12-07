// One public address for the site (setting "CanonicalHost", e.g. sellybot.online):
//   http://sellybot.online/...      -> https://sellybot.online/...   (301)
//   http(s)://www.sellybot.online/  -> https://sellybot.online/...   (301)
//   old address (*.ftempurl.com): pages only (/, *.html) -> https://sellybot.online/... (302)
//     widget.js and api/* keep working on the old address, so stores that pasted the old code don't break.
// Let's Encrypt proof files (/.well-known/acme-challenge/) are never redirected (renewal checks them over http).
// Only GET/HEAD are redirected; an empty setting turns all of this off.
// The bare address "/" for a visitor who isn't signed in (no dashboard cookie) and isn't opening a store's chat (?store=)
// gets the landing page (start.html) right there, instead of index.html moving them to it by script. Search engines, AI
// crawlers and link previews (WhatsApp, Facebook) then read the real page at "/". A signed-in owner still gets index.html,
// which sends them to the dashboard.
// Short links to the phone app (سيلّي gives them in the chat, the footers' Google Play / App Store icons use them), so a
// store address changes in one place:
//   /android -> Google Play · /iphone (or /ios) -> App Store
//   /app     -> the store of the phone it's opened on; on a computer download.html#phone, which has both buttons
// The ads' own landing page (the ads person, 2026-12-07: the ad's promise, a live demo, the sign-up in place): /go shows go.html
// right there, with the ad's query (utm_*, fbclid) kept for the page and Meta's pixel. Sellybot's own address only (and the local copy).
using System;
using System.Web;

namespace RiwaqChat
{
    public class CanonicalHostModule : IHttpModule
    {
        public const string PlayUrl = "https://play.google.com/store/apps/details?id=online.sellybot.app";
        public const string AppStoreUrl = "https://apps.apple.com/app/id6840321578";

        public void Init(HttpApplication app) { app.BeginRequest += (s, e) => Handle(((HttpApplication)s).Context); }
        public void Dispose() { }

        static void Handle(HttpContext ctx)
        {
            if (!Redirected(ctx) && !AppLink(ctx) && !AdPage(ctx)) Landing(ctx);
        }

        static bool AppLink(HttpContext ctx)
        {
            var req = ctx.Request;
            if (req.HttpMethod != "GET" && req.HttpMethod != "HEAD") return false;
            string p = (req.Url.AbsolutePath ?? "").TrimEnd('/').ToLowerInvariant();
            if (p != "/app" && p != "/android" && p != "/iphone" && p != "/ios") return false;
            // Sellybot's own address only (and the local copy): these paths mean nothing on any other host
            string canonical = (Web.Setting("CanonicalHost") ?? "").Trim().ToLowerInvariant(), host = (req.Url.Host ?? "").ToLowerInvariant();
            if (canonical.Length > 0 && host != canonical && host != "localhost") return false;

            string target;
            if (p == "/android") target = PlayUrl;
            else if (p == "/iphone" || p == "/ios") target = AppStoreUrl;
            else
            {
                string ua = req.UserAgent ?? "";
                if (ua.IndexOf("Android", StringComparison.OrdinalIgnoreCase) >= 0) target = PlayUrl;
                else if (ua.IndexOf("iPhone", StringComparison.OrdinalIgnoreCase) >= 0 || ua.IndexOf("iPad", StringComparison.OrdinalIgnoreCase) >= 0
                    || ua.IndexOf("iPod", StringComparison.OrdinalIgnoreCase) >= 0) target = AppStoreUrl;
                else target = "/download.html#phone";
            }
            // never cached: /app answers differently per device, and a store address may change
            ctx.Response.Cache.SetCacheability(HttpCacheability.NoCache);
            ctx.Response.AppendHeader("Vary", "User-Agent");
            ctx.Response.Redirect(target, false);
            ctx.ApplicationInstance.CompleteRequest();
            return true;
        }

        static bool AdPage(HttpContext ctx)
        {
            var req = ctx.Request;
            if (req.HttpMethod != "GET" && req.HttpMethod != "HEAD") return false;
            string p = (req.Url.AbsolutePath ?? "").TrimEnd('/').ToLowerInvariant();   // go.html asks for its files from the root, so /go/ works too
            if (p != "/go") return false;
            string canonical = (Web.Setting("CanonicalHost") ?? "").Trim().ToLowerInvariant(), host = (req.Url.Host ?? "").ToLowerInvariant();
            if (canonical.Length > 0 && host != canonical && host != "localhost") return false;
            ctx.RewritePath("/go.html", "", req.Url.Query.TrimStart('?'), false);
            return true;
        }

        static void Landing(HttpContext ctx)
        {
            var req = ctx.Request;
            if (req.HttpMethod != "GET" && req.HttpMethod != "HEAD") return;
            if (req.Url.AbsolutePath != "/") return;
            if (!string.IsNullOrEmpty(req.QueryString["store"]) || req.Cookies[Web.StoreCookieName] != null) return;
            ctx.RewritePath("/start.html", "", req.Url.Query.TrimStart('?'), false);
        }

        static bool Redirected(HttpContext ctx)
        {
            string canonical = (Web.Setting("CanonicalHost") ?? "").Trim().ToLowerInvariant();
            if (canonical.Length == 0) return false;
            var req = ctx.Request;
            if (req.HttpMethod != "GET" && req.HttpMethod != "HEAD") return false;
            string path = req.Url.AbsolutePath ?? "/";
            if (path.StartsWith("/.well-known/", StringComparison.OrdinalIgnoreCase)) return false;

            string host = (req.Url.Host ?? "").ToLowerInvariant();
            bool secure = req.IsSecureConnection || string.Equals(req.Headers["X-Forwarded-Proto"], "https", StringComparison.OrdinalIgnoreCase);
            string target = null; bool permanent = true;

            if (host == "www." + canonical) target = "https://" + canonical + req.Url.PathAndQuery;
            else if (host == canonical) { if (!secure) target = "https://" + canonical + req.Url.PathAndQuery; }
            else if (host.EndsWith(".ftempurl.com") && IsPage(path)) { target = "https://" + canonical + req.Url.PathAndQuery; permanent = false; }

            if (target == null) return false;
            ctx.Response.Cache.SetCacheability(HttpCacheability.NoCache);
            if (permanent) ctx.Response.RedirectPermanent(target, false); else ctx.Response.Redirect(target, false);
            ctx.ApplicationInstance.CompleteRequest();
            return true;
        }

        static bool IsPage(string path)
        {
            return path == "/" || path.EndsWith(".html", StringComparison.OrdinalIgnoreCase);
        }
    }
}
