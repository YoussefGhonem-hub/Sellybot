// The one look of the pages a store link passes through outside the dashboard (the user, 2026-12-19): Zid, Salla, Shopify, and the
// «لحظة…» step of Facebook's. Sellybot's logo next to the platform's, a sign of what happened, a title, a line or two, then the buttons.
// LinkPage.Write(res, status, "zid", LinkPage.Lock, "سجّل دخولك الأول", "<p>…</p>" + LinkPage.Button("…", "…"))
// The html is the caller's: anything that isn't ours goes through LinkPage.E first. Colours follow the dashboard's light / dark choice.
using System.Data.SqlClient;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;

namespace RiwaqChat
{
    static class LinkPage
    {
        public const string Ok = "ok", Wait = "wait", Lock = "lock", Ask = "ask", Bad = "bad", Soon = "soon";

        public static string E(string s) { return HttpUtility.HtmlEncode(s ?? ""); }
        // a main button (a link); ghost = the quieter one
        public static string Button(string text, string href, bool ghost = false) { return "<a class=\"btn" + (ghost ? " ghost" : "") + "\" href=\"" + E(href) + "\">" + E(text) + "</a>"; }

        static string Name(string p) { return p == "zid" ? "Zid" : p == "salla" ? "سلة" : p == "shopify" ? "Shopify" : p == "meta" ? "فيسبوك" : ""; }
        static string Mark(string p)
        {
            if (p == "shopify") return "<span class=\"tile\"><img src=\"../logo-shopify.svg\" alt=\"Shopify\" width=\"34\" height=\"34\"></span>";
            if (p == "zid") return "<span class=\"tile\"><img src=\"../logo-zid.png\" alt=\"Zid\" width=\"38\" height=\"38\"></span>";
            return "<span class=\"tile word " + E(p) + "\">" + E(Name(p)) + "</span>";
        }
        static string Icon(string tone)
        {
            string d = tone == Ok ? "<path d=\"M5 12.5l4.5 4.5L19 7.5\"/>" : tone == Lock ? "<rect x=\"5\" y=\"11\" width=\"14\" height=\"9\" rx=\"2.5\"/><path d=\"M8 11V8a4 4 0 0 1 8 0v3\"/>"
                : tone == Ask ? "<circle cx=\"11\" cy=\"11\" r=\"6\"/><path d=\"M20 20l-4.5-4.5\"/>" : tone == Soon ? "<circle cx=\"12\" cy=\"12\" r=\"8\"/><path d=\"M12 8v4.5l3 2\"/>"
                : "<path d=\"M12 7v6\"/><path d=\"M12 17h.01\"/>";
            return tone == Wait ? "<span class=\"sign wait\"><i></i></span>" : "<span class=\"sign " + tone + "\"><svg viewBox=\"0 0 24 24\" aria-hidden=\"true\">" + d + "</svg></span>";
        }

        public static void Write(HttpResponse res, int status, string platform, string tone, string title, string html)
        {
            res.StatusCode = status; res.TrySkipIisCustomErrors = true; res.ContentType = "text/html"; res.Charset = "utf-8";
            res.AddHeader("Referrer-Policy", "no-referrer");
            res.Write("<!doctype html><html lang=\"ar\" dir=\"rtl\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><meta name=\"robots\" content=\"noindex\">"
                + "<title>ربط " + E(Name(platform)) + " · Sellybot</title><link rel=\"icon\" href=\"../sellybot-icon.svg\">"
                + "<script>try{if(localStorage.getItem('sb-theme')==='dark')document.documentElement.setAttribute('data-theme','dark')}catch(e){}</script><style>" + Css + "</style></head><body><main>"
                + "<div class=\"pair\"><span class=\"tile\"><img src=\"../sellybot-icon.svg\" alt=\"Sellybot\" width=\"58\" height=\"58\"></span><span class=\"dots\" aria-hidden=\"true\"></span>" + Mark(platform) + "</div>"
                + "<h1>" + Icon(tone) + "<span>" + E(title) + "</span></h1>" + html + "</main></body></html>");
        }

        // the admin picks a store by its name or number: Sellybot's own stores and the closed ones aren't offered
        public static void Pick(HttpResponse res, SqlConnection c, string find, string platform)
        {
            find = (find ?? "").Trim(); var sb = new StringBuilder("<p>اكتب اسم المتجر على Sellybot اللي هتربطه بـ " + E(Name(platform)) + "، واختاره من النتايج.</p><form method=\"get\"><label for=\"f\">اسم المتجر أو رقمه</label><input id=\"f\" name=\"store\" required maxlength=\"60\" autocomplete=\"off\" value=\"").Append(E(find)).Append("\"><button>دوّر</button></form>");
            if (find.Length > 0)
            {
                int n = 0;
                using (var cmd = Db.Cmd(c, "SELECT TOP 8 Id, Name FROM dbo.Stores WHERE IsAdmin=0 AND Status='active' AND Slug<>@bot AND (Name LIKE @q OR Slug LIKE @q) ORDER BY Id DESC",
                    "@bot", SiteBot.Slug, "@q", "%" + Regex.Replace(find.Length > 60 ? find.Substring(0, 60) : find, @"([\[%_])", "[$1]") + "%"))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) sb.Append(n++ == 0 ? "<ul class=\"pick\">" : "").Append("<li><a href=\"?store=").Append((int)r[0]).Append("\"><b>").Append(E((string)r[1])).Append("</b><small>#").Append((int)r[0]).Append("</small></a></li>");
                sb.Append(n > 0 ? "</ul>" : "<p id=\"m\">مفيش متجر بالاسم ده. جرّب جزء من الاسم.</p>");
            }
            Write(res, 200, platform, Ask, "اختار المتجر", sb.ToString());
        }

        const string Css =
            "@font-face{font-family:Plex;font-weight:400;font-display:swap;src:url(../fonts/plex-arabic-400.woff2) format('woff2')}@font-face{font-family:Plex;font-weight:600;font-display:swap;src:url(../fonts/plex-arabic-600.woff2) format('woff2')}" +
            ":root{--bg:#f7f4f0;--card:#fff;--ink:#221a14;--muted:#6f6359;--line:#e5dbd0;--soft:#fbf7f3;--brand:#b9501f;--on:#fff;--ok:#1f7d47;--okb:#e6f5ec;--bad:#a3261b;--badb:#fdecea;--sb:#fdefe6;color-scheme:light}" +
            ":root[data-theme=dark]{--bg:#16110d;--card:#211a15;--ink:#f4ebe2;--muted:#b3a496;--line:#3d3127;--soft:#2a211a;--brand:#f0905f;--on:#221a14;--ok:#4cc27e;--okb:#17301f;--bad:#ff8a7a;--badb:#3a1d19;--sb:#35241a;color-scheme:dark}" +
            "*{box-sizing:border-box}body{margin:0;min-height:100vh;display:grid;place-items:center;padding:24px 16px;background:var(--bg);color:var(--ink);font:16px/1.8 Plex,system-ui,'Segoe UI',Tahoma,sans-serif}" +
            "main{width:100%;max-width:460px;background:var(--card);border:1px solid var(--line);border-radius:22px;padding:30px 26px;box-shadow:0 10px 30px rgba(40,25,10,.07)}" +
            ".pair{display:flex;align-items:center;justify-content:center;margin-bottom:24px}.tile{width:58px;height:58px;border-radius:16px;display:grid;place-items:center;overflow:hidden;border:1px solid var(--line);background:#fff;flex:none}" +
            ".word{font-weight:600;font-size:19px;color:#fff;border:0;background:#5b21b6}.word.salla{background:#0b6b5c}.word.meta{background:#1463c8;font-size:13px}.dots{width:56px;margin:0 10px;border-top:3px dotted var(--line)}" +
            "h1{display:flex;align-items:center;justify-content:center;gap:10px;font-size:21px;line-height:1.5;margin:0 0 10px;font-weight:600}p{margin:0 0 12px;color:var(--muted);text-align:center;overflow-wrap:anywhere}p b{color:var(--ink);font-weight:600}" +
            ".sign{width:32px;height:32px;border-radius:50%;display:grid;place-items:center;flex:none;background:var(--sb);color:var(--brand)}.sign svg{width:19px;height:19px;fill:none;stroke:currentColor;stroke-width:2.2;stroke-linecap:round;stroke-linejoin:round}" +
            ".sign.ok{background:var(--okb);color:var(--ok)}.sign.bad{background:var(--badb);color:var(--bad)}.sign.wait i{width:17px;height:17px;border-radius:50%;border:2.5px solid currentColor;border-top-color:transparent;animation:s .8s linear infinite}@keyframes s{to{transform:rotate(1turn)}}" +
            "@media(prefers-reduced-motion:reduce){.sign.wait i{animation-duration:3s}}" +
            ".btn,button{display:block;width:100%;margin-top:10px;padding:12px 16px;border-radius:13px;border:1px solid transparent;background:var(--brand);color:var(--on);font:inherit;font-weight:600;text-align:center;text-decoration:none;cursor:pointer}.ghost{background:none;border-color:var(--line);color:var(--ink)}" +
            ".btn:hover,button:hover{filter:brightness(1.07)}button:disabled{opacity:.55;cursor:default}a:focus-visible,button:focus-visible,input:focus-visible{outline:3px solid var(--brand);outline-offset:2px}" +
            "label{display:block;font-size:14.5px;font-weight:600;margin-top:16px}input{display:block;width:100%;margin-top:6px;padding:12px 14px;border-radius:13px;border:1.5px solid var(--line);background:var(--soft);color:inherit;font:inherit;font-size:16px}" +
            ".pick{list-style:none;margin:16px 0 0;padding:0}.pick a{display:flex;justify-content:space-between;align-items:center;gap:12px;padding:11px 14px;border:1px solid var(--line);border-radius:13px;margin-top:8px;color:inherit;text-decoration:none}.pick a:hover{background:var(--soft);border-color:var(--brand)}" +
            ".pick b{font-weight:600;overflow-wrap:anywhere}.pick small{color:var(--muted);direction:ltr;flex:none}.state{border:1px solid var(--line);background:var(--soft);border-radius:14px;padding:12px 16px;margin:4px 0 14px;text-align:center;overflow-wrap:anywhere}" +
            "ol{margin:14px 0 0;padding-inline-start:22px;color:var(--muted)}code{display:block;direction:ltr;text-align:center;font-size:24px;letter-spacing:2px;padding:14px;border:1.5px dashed var(--line);border-radius:14px;user-select:all;background:var(--soft)}#m{margin:12px 0 0;min-height:1.8em}";
    }
}
