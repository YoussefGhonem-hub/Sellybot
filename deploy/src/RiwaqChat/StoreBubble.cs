// The chat bubble on a Zid store by itself (the user, 2026-12-19: «نقدر نضع فقاعة الشات بتاعتنا عند التاجر؟»). The app's snippet in
// Zid is one for all the merchants, so it only loads this script with the page's address:
//   (function(){var s=document.createElement("script");s.async=true;s.src="https://sellybot.online/api/store-bubble.ashx?p=zid&h="+encodeURIComponent(location.hostname);document.head.appendChild(s)})()
// and this answers with widget.js for the linked store, or nothing (not linked, stopped, or the owner hid it). The store is known by the
// address Zid itself gave us (Stores.ZidUrl), never by what an owner typed: nobody can put his assistant on another merchant's store.
// The owner's switch: POST api/store.ashx {siteBubble} (Stores.SiteBubbleOff), in «موقع تاني» on the web and in the app.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Caching;

namespace RiwaqChat
{
    public static class StoreBubble
    {
        // for the dashboard and the app: null = no store that shows it by itself
        public static Dictionary<string, object> Json(StoreInfo s)
        {
            return s.ZidShop.HasValue && Host(s.ZidUrl) != null ? new Dictionary<string, object> { { "name", "زد" }, { "url", s.ZidUrl }, { "on", !s.SiteBubbleOff } } : null;
        }
        // "www.x.com/ar" -> "x.com"; null = not an address
        internal static string Host(string u)
        {
            string h = Regex.Replace((u ?? "").Trim().ToLowerInvariant(), "^https?://", "").Split('/', '?', '#', ':')[0];
            if (h.StartsWith("www.", StringComparison.Ordinal)) h = h.Substring(4);
            return h.Length <= 200 && Regex.IsMatch(h, @"^[a-z0-9.-]+\.[a-z0-9-]{2,}$") ? h : null;
        }
        static string Key(string host) { return "site-bubble:" + host; }
        public static void Forget(StoreInfo s) { var h = Host(s.ZidUrl); if (h != null) HttpRuntime.Cache.Remove(Key(h)); }
        // the store's slug, or "" = no bubble here. Kept a minute: every page of every linked store asks
        internal static string Slug(string host)
        {
            var hit = HttpRuntime.Cache[Key(host)] as string; if (hit != null) return hit;
            string slug = "";
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, "SELECT Slug, ZidUrl FROM dbo.Stores WHERE ZidShop IS NOT NULL AND Status='active' AND SiteBubbleOff=0 AND ZidUrl LIKE @h", "@h", "%" + host.Replace("_", "[_]") + "%"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) if (Host(r[1] as string) == host) slug = (string)r[0];
            HttpRuntime.Cache.Insert(Key(host), slug, null, DateTime.UtcNow.AddMinutes(1), Cache.NoSlidingExpiration);
            return slug;
        }
    }

    public class StoreBubbleHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.ContentType = "application/javascript"; res.ContentEncoding = System.Text.Encoding.UTF8;
            string slug = "";
            try { var h = req.QueryString["p"] == "zid" ? StoreBubble.Host(req.QueryString["h"]) : null; if (h != null) slug = StoreBubble.Slug(h); }
            catch (Exception ex) { Log.Error(ex); }   // a store's page never sees our errors
            res.Cache.SetCacheability(HttpCacheability.Public); res.Cache.SetMaxAge(TimeSpan.FromMinutes(1));
            if (!Web.SlugRx.IsMatch(slug)) { res.Write("/* Sellybot: no chat here */"); return; }
            // a page that has the pasted code keeps its one bubble: widget.js itself shows a store once
            res.Write("(function(){var d=document;if(d.querySelector('script[src*=\"/widget.js\"][data-store=\"" + slug + "\"]'))return;"
                + "var s=d.createElement('script');s.src=new URL('../widget.js',d.currentScript.src).href;s.setAttribute('data-store','" + slug + "');s.async=true;(d.body||d.head).appendChild(s)})();");
        }
    }
}
