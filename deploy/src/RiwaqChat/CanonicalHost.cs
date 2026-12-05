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
using System;
using System.Web;

namespace RiwaqChat
{
    public class CanonicalHostModule : IHttpModule
    {
        public void Init(HttpApplication app) { app.BeginRequest += (s, e) => Handle(((HttpApplication)s).Context); }
        public void Dispose() { }

        static void Handle(HttpContext ctx)
        {
            if (!Redirected(ctx)) Landing(ctx);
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
