// «المنيو» (the user, 2026-12-17: «منيو اوتوماتيك لقالب المطاعم، وليه لينك خاص بيه و QR»): <store>/menu, for the restaurant templates
// (meta "menu": {...} in site/shop/t/<id>.meta.json: «سُفرة», «قعدة», «عزومة», «ع الماشي» and «لقطة»). Nothing to type: it is written here from the sections and products
// as they are now (names, short lines, every size with its price, offers, what ran out), so a change in the store is on the menu within
// a minute and the printed QR never changes. One light page written whole by the server (it works with no script): menu.css, and menu.js
// for the tab on screen, the big picture and the visit's count. The template's colours and fonts come from its meta; the store's own
// colour and font win, as in core.js (tokens()).
// The owner: «متجري» > «المنيو والـ QR» (shop-admin/menu.js; settings.menu {pics, order, note}). The QR opens /menu?utm_source=qr-menu,
// so the visits say «كود المنيو (QR)» (ShopDesk.Source). The assistant sends the link when someone asks for the menu (BotLine).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;

namespace RiwaqChat
{
    public static class ShopMenu
    {
        public const string QrSrc = "qr-menu", QrName = "كود المنيو (QR)";
        const int Most = 800;   // dishes on one page; a longer menu ends with a link to the store

        static Dictionary<string, object> Meta(Dictionary<string, object> look)
        {
            var t = ShopJson.Str(ShopJson.At(look, "template"), 20); if (t.Length == 0) return null;
            var k = ShopTemplates.Cards().FirstOrDefault(x => x.Id == t); return k == null ? null : k.Menu;
        }
        public static bool On(Dictionary<string, object> look) { return Meta(look) != null; }

        // what the dashboard and the app show; null = the store's template has no menu page
        public static Dictionary<string, object> State(SqlConnection c, StoreInfo s, Shop sh, ShopData d)
        {
            var look = sh.Look(true); if (!On(look)) return null;
            bool pub = sh.LiveJson != null && On(sh.Look(false)); int scans;
            using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(N),0) FROM dbo.ShopVisitSrc WHERE StoreId=@s AND Src=@k AND Day>DATEADD(DAY,-30,CAST(DATEADD(HOUR,2,SYSUTCDATETIME()) AS DATE))", "@s", sh.StoreId, "@k", QrName)) scans = Convert.ToInt32(cmd.ExecuteScalar());
            var k = CardColors(look);
            return new Dictionary<string, object>
            {
                { "url", sh.Url + "/menu" }, { "qr", sh.Url + "/menu?utm_source=" + QrSrc }, { "open", pub && Shops.Open(c, s, sh) }, { "published", pub }, { "items", d.Shown.Count() }, { "scans", scans },
                { "colors", new Dictionary<string, object> { { "bg", Paper(look, k) }, { "fg", k["fg"] }, { "mut", k["mut"] }, { "ac", k["ac"] }, { "on", k["on"] }, { "trim", k["trim"] }, { "pic", CardPic(look, d, k) } } }
            };
        }

        // the assistant's line: the link it sends when someone asks for the menu
        public static string BotLine(Shop sh)
        {
            return !On(sh.Look(sh.LiveJson == null)) ? "" : "المنيو كله بالأسعار في صفحة واحدة: " + sh.Url + "/menu . لو الزبون طلب المنيو، ابعتله اللينك ده زي ما هو ومعاه سطر بأهم الأقسام، وماتكتبش المنيو كله في الرسالة.\n";
        }

        // ---------- colours (the same sums as core.js: an accent that can always be read on the page) ----------
        static double[] Rgb(string h) { return new[] { 1, 3, 5 }.Select(i => (double)int.Parse(h.Substring(i, 2), NumberStyles.HexNumber)).ToArray(); }
        static double Lum(string h) { var a = Rgb(h).Select(v => { v /= 255; return v <= .03928 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }).ToArray(); return .2126 * a[0] + .7152 * a[1] + .0722 * a[2]; }
        static double Con(string a, string b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
        static string Fit(string h, string bg, double want)
        {
            bool dark = Lum(bg) < .2;
            for (int i = 0; i < 40 && Con(h, bg) < want; i++) h = "#" + string.Concat(Rgb(h).Select(v => ((int)Math.Round(dark ? v + (255 - v) * .06 : v * .94)).ToString("x2")));
            return h;
        }
        static readonly Regex Hex = new Regex("^#[0-9a-fA-F]{6}$");
        static Dictionary<string, string> Colors(Dictionary<string, object> look, bool dark)
        {
            var m = ShopJson.Sub(Meta(look), dark ? "dark" : "light"); var k = new Dictionary<string, string>();
            foreach (var x in new[] { "bg", "fg", "mut", "line", "card", "ac", "tile" })
            {
                var v = ShopJson.Str(ShopJson.At(m, x), 9); bool back = x == "bg" || x == "card" || x == "tile" || x == "line";
                k[x] = Hex.IsMatch(v) ? v : back == dark ? "#1c1611" : "#ffffff";
            }
            var own = ShopJson.Str(ShopJson.At(look, "color"), 9); if (Hex.IsMatch(own)) k["ac"] = own;
            k["ac"] = Fit(k["ac"], k["bg"], 1.6); k["on"] = Con(k["ac"], "#ffffff") >= 4.3 ? "#ffffff" : "#15120f";
            k["ai"] = Fit(Fit(k["ac"], k["bg"], 4.7), k["card"], 4.7);   // the accent as text
            return k;
        }
        // the table card's own ground, when the template has one (meta menu.light.paper), else the page's
        static string Paper(Dictionary<string, object> look, Dictionary<string, string> k) { var v = ShopJson.Str(ShopJson.At(ShopJson.Sub(Meta(look), "light"), "paper"), 9); return Hex.IsMatch(v) ? v : k["bg"]; }
        // the table card: the page's own colours, or the painted ones the template asks for (meta menu.card {bg, fg, mut, ac}; «ع الماشي»),
        // with its row of painted triangles (trim), or, with menu.card.trim "shot" («لقطة»), a photo on top like a story's first frame.
        // The store's own colour stays the accent, made to read on the card.
        static Dictionary<string, string> CardColors(Dictionary<string, object> look)
        {
            var k = Colors(look, false); k["trim"] = ""; var m = ShopJson.Sub(Meta(look), "card");
            foreach (var x in new[] { "bg", "fg", "mut", "ac" }) if (!Hex.IsMatch(ShopJson.Str(ShopJson.At(m, x), 9))) return k;
            foreach (var x in new[] { "bg", "fg", "mut" }) k[x] = ShopJson.Str(ShopJson.At(m, x), 9);
            var own = ShopJson.Str(ShopJson.At(look, "color"), 9); k["ac"] = Fit(Hex.IsMatch(own) ? own : ShopJson.Str(ShopJson.At(m, "ac"), 9), k["bg"], 1.6);
            k["on"] = Con(k["ac"], "#ffffff") >= 4.3 ? "#ffffff" : "#15120f"; k["trim"] = ShopJson.Str(ShopJson.At(m, "trim"), 10) == "shot" ? "shot" : "1"; return k;
        }
        // the photo of a "shot" card: the owner's «الصورة الكبيرة», else the first dish with a picture; nothing for the other cards
        static string CardPic(Dictionary<string, object> look, ShopData d, Dictionary<string, string> k)
        {
            if (k["trim"] != "shot") return ""; var p = ShopJson.Str(ShopJson.At(ShopJson.Sub(look, "hero"), "img"));
            if (p.Length == 0 && d != null) p = d.Shown.SelectMany(y => y.Pics).Select(y => y.Path).FirstOrDefault() ?? "";
            return p.Length > 0 ? ShopImages.Url(p) : "";
        }
        static string Vars(Dictionary<string, object> look, bool dark) { return string.Concat(Colors(look, dark).Select(x => "--" + x.Key + ":" + x.Value + ";")) + "color-scheme:" + (dark ? "dark" : "light"); }
        static readonly Dictionary<string, string[]> Fonts = new Dictionary<string, string[]>
        {
            { "a", new[] { "Cairo", "family=Cairo:wght@400;600;700;800" } }, { "b", new[] { "Tajawal", "family=Tajawal:wght@400;500;700;800" } }, { "c", new[] { "Almarai", "family=Almarai:wght@400;700;800" } }
        };

        // ---------- open now? the owner's hours in the template's choices, Cairo time (as the templates' state()) ----------
        static readonly string[][] Days = { new[] { "الحد", "Sunday" }, new[] { "الاتنين", "Monday" }, new[] { "التلات", "Tuesday" }, new[] { "الأربع", "Wednesday" }, new[] { "الخميس", "Thursday" }, new[] { "الجمعة", "Friday" }, new[] { "السبت", "Saturday" } };
        static string Hour(int h, bool en)
        {
            if (en) return (h % 12 == 0 ? 12 : h % 12) + (h < 12 ? " am" : " pm");
            return h == 0 ? "12 بالليل" : h < 3 ? h + " بالليل" : h < 5 ? h + " الفجر" : h < 12 ? h + " الصبح" : h == 12 ? "12 الضهر" : h < 15 ? (h - 12) + " الضهر" : h < 18 ? (h - 12) + " العصر" : (h - 12) + " بالليل";
        }
        static int Opt(Dictionary<string, object> o, string k) { int n; return int.TryParse(ShopJson.Str(ShopJson.At(o, k), 4), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : -1; }
        public static string Pill(Dictionary<string, object> look, DateTime utc, bool en)
        {
            var t = ShopJson.Str(ShopJson.At(look, "template"), 20); var o = ShopJson.Sub(look, "opts"); bool all = ShopJson.Bool(ShopJson.At(o, t + ".h24"));
            int open = all ? 0 : Opt(o, t + ".open"), close = all ? 0 : Opt(o, t + ".close"), off = Opt(o, t + ".off");
            if (open < 0 || close < 0 || open > 23 || close > 23) return "";
            var now = Carriers.Cairo(utc); int h = now.Hour, d = (int)now.DayOfWeek;
            Func<int, int, bool> isOpen = (hh, dd) =>
            {
                bool after = close < open && hh < close;   // past midnight belongs to the day before
                return (open == close || (close < open ? hh >= open || hh < close : hh >= open && hh < close)) && (after ? (dd + 6) % 7 : dd) != off;
            };
            if (isOpen(h, d)) return "<p class=\"pl on\"><i></i>" + (en ? "Open now" : "مفتوح دلوقتي") + (open == close ? (en ? " · 24 hours" : " · 24 ساعة") : (en ? " · until " : " · لحد ") + Hour(close, en)) + "</p>";
            for (int i = 1; i <= 24 * 8; i++)
            {
                int hh = (h + i) % 24, days = (h + i) / 24, dd = (d + days) % 7; if (!isOpen(hh, dd)) continue;
                return "<p class=\"pl\"><i></i>" + (en ? "Closed now · opens " : "مقفول دلوقتي · بنفتح ") + (days == 0 ? (en ? "today" : "النهارده") : days == 1 ? (en ? "tomorrow" : "بكرة") : (en ? "on " : "يوم ") + Days[dd][en ? 1 : 0]) + (en ? " at " : " الساعة ") + Hour(hh, en) + "</p>";
            }
            return "<p class=\"pl\"><i></i>" + (en ? "Closed now" : "مقفول دلوقتي") + "</p>";
        }

        // ---------- the sections, as the template's groups(): each category (its sub-categories as their own), then what has none ----------
        public class Group { public string Id, Name, NameEn, Descr, DescrEn; public List<ShopProd> List; }
        static bool Yes(object v) { return v is bool ? (bool)v : ShopJson.Str(v, 5) == "true"; }
        static Group Of(ShopCat k, List<ShopProd> l) { return new Group { Id = k.Id.ToString(CultureInfo.InvariantCulture), Name = k.Name, NameEn = k.NameEn, Descr = k.Descr, DescrEn = k.DescrEn, List = l }; }
        static List<ShopProd> InCat(ShopData d, List<ShopProd> all, int id)
        {
            var under = d.Under(id); var l = all.Where(p => p.Cats.Any(under.Contains)).ToList(); List<int> ord;
            if (!d.CatOrder.TryGetValue(id, out ord) || ord.Count == 0) return l;
            var rank = new Dictionary<int, int>(); for (int i = 0; i < ord.Count; i++) rank[ord[i]] = i;
            return l.OrderBy(p => { int r; return rank.TryGetValue(p.Id, out r) ? r : int.MaxValue; }).ToList();   // OrderBy keeps the rest as they were
        }
        public static List<Group> Groups(ShopData d)
        {
            var all = d.Shown.ToList(); var list = new List<Group>();
            // «قعدة»: «حطه في العروض» comes first, and isn't written again under its section
            var deals = all.Where(p => p.ExtraJson != null && p.ExtraJson.Contains("\"deal\"") && Yes(ShopJson.At(ShopJson.Obj(p.ExtraJson), "deal"))).ToList();
            if (deals.Count > 0)
            {
                list.Add(new Group { Id = "deals", Name = "العروض", NameEn = "Offers", List = deals.OrderByDescending(p => p.Available).ThenByDescending(p => p.Feat).ToList() });
                var set = new HashSet<ShopProd>(deals); all = all.Where(p => !set.Contains(p)).ToList();
            }
            var seen = new HashSet<ShopProd>();
            foreach (var k in d.Cats.Where(x => !x.ParentId.HasValue && d.CatShown(x)))
            {
                var mine = InCat(d, all, k.Id); if (mine.Count == 0) continue;
                var subs = d.Cats.Where(x => x.ParentId == k.Id && d.CatShown(x)).Select(x => Of(x, InCat(d, all, x.Id))).Where(g => g.List.Count > 0).ToList();
                var inSub = new HashSet<ShopProd>(subs.SelectMany(g => g.List)); var rest = mine.Where(p => !inSub.Contains(p)).ToList();
                if (rest.Count > 0) list.Add(Of(k, rest));
                list.AddRange(subs); foreach (var p in mine) seen.Add(p);
            }
            var left = all.Where(p => !seen.Contains(p)).ToList();
            if (left.Count > 0) list.Add(new Group { Id = "0", Name = list.Count > 0 ? "أصناف تانية" : "المنيو", NameEn = list.Count > 0 ? "More" : "Menu", List = left });
            return list;
        }

        // ---------- one dish ----------
        static string H(string s) { return HttpUtility.HtmlEncode(s ?? ""); }
        static string Num(decimal v) { return v.ToString(v == Math.Floor(v) ? "#,0" : "#,0.##", CultureInfo.InvariantCulture); }
        static string Mon(decimal v, bool en) { return "<span class=\"mny\">" + (en ? "<i>EGP</i> " + Num(v) : Num(v) + " <i>ج.م</i>") + "</span>"; }
        static string Was(decimal? old, decimal now) { return old.HasValue && old.Value > now ? "<s>" + Num(old.Value) + "</s> " : ""; }
        static string Two(object v, bool en) { var l = ShopJson.List(v); if (l.Count == 0) return ShopJson.Str(v, 200); string a = ShopJson.Str(l[0], 200), b = l.Count > 1 ? ShopJson.Str(l[1], 200) : ""; return en && b.Length > 0 ? b : a; }
        static readonly string[][] Hot = { null, new[] { "حار شوية", "A little spicy" }, new[] { "حار", "Spicy" }, new[] { "حار نار", "Very spicy" } };
        class Size { public ShopVar V; public decimal Now; public decimal? Old; public bool Can; }

        static void Dish(StringBuilder h, ShopFrontHandler.Ctx x, ShopProd p, bool pics, bool order)
        {
            bool en = x.Lang == "en"; var d = x.Data; var e = ShopJson.Obj(p.ExtraJson);
            string name = ShopPages.Pick(p.Name, p.NameEn, x.Lang), line = Two(ShopJson.At(e, "sh"), en);
            if (line.Length == 0) line = ShopPages.Plain(ShopPages.Pick(p.Descr, p.DescrEn, x.Lang), 110);
            var all = p.Vars.Where(v => v.Active).Select(v => { decimal? o; ShopOffer f; var u = ShopPrice.Unit(d, p, v, x.Now, out o, out f); return new Size { V = v, Now = u, Old = o, Can = p.Can(v) }; }).ToList();
            bool many = all.Select(v => v.Now).Distinct().Count() > 1, sizes = many && p.Options.Count == 1 && all.Count <= 12;
            h.Append("<li class=\"it").Append(p.Available ? "" : " out").Append("\">");
            if (pics && p.Pics.Count > 0)
                h.Append("<button type=\"button\" class=\"ip\" data-big=\"").Append(H(ShopImages.Url(p.Pics[0].Path))).Append("\" aria-label=\"").Append(en ? "Picture of " : "صورة ").Append(H(name)).Append("\"><img src=\"").Append(H(ShopImages.Url(p.Pics[0].Path, true))).Append("\" alt=\"\" width=\"84\" height=\"84\" loading=\"lazy\" decoding=\"async\"></button>");
            h.Append("<div class=\"ib\"><div class=\"ir\"><h3>");
            if (order && p.Available) h.Append("<a href=\"").Append(x.Prefix).Append("/p/").Append(H(p.Slug)).Append("\">").Append(H(name)).Append("</a>"); else h.Append(H(name));
            h.Append("</h3>"); if (!p.Available || !sizes) h.Append("<i class=\"dt\" aria-hidden=\"true\"></i>");
            if (!p.Available) h.Append("<b class=\"so\">").Append(en ? "Sold out" : "خلص النهارده").Append("</b>");
            else if (!sizes)
            {
                var low = all.Where(v => v.Can).OrderBy(v => v.Now).First();
                h.Append("<b class=\"pr\">").Append(many ? "<small>" + (en ? "from" : "من") + "</small> " : Was(low.Old, low.Now)).Append(Mon(low.Now, en)).Append("</b>");
            }
            h.Append("</div>");
            if (line.Length > 0) h.Append("<p class=\"ds\">").Append(H(line)).Append("</p>");
            // «قعدة»: what an offer has in it
            var inc = ShopJson.List(ShopJson.At(e, "inc")).OfType<Dictionary<string, object>>().Select(r => Two(new object[] { ShopJson.Str(ShopJson.At(r, "i"), 80), ShopJson.Str(ShopJson.At(r, "ie"), 80) }, en)).Where(a => a.Length > 0).Take(20).ToList();
            if (inc.Count > 0) h.Append("<p class=\"inc\">").Append(string.Join(" + ", inc.Select(H))).Append("</p>");
            if (p.Available && sizes)
            {
                h.Append("<ul class=\"sz\">");
                foreach (var v in all)
                {
                    var o = p.Options[0].Vals.FirstOrDefault(y => y.Ar == v.V.Opts); string n = o != null && en && !string.IsNullOrEmpty(o.En) ? o.En : v.V.Label;
                    h.Append(v.Can ? "<li>" : "<li class=\"no\">").Append("<span>").Append(H(n)).Append("</span><b>").Append(!v.Can ? (en ? "Sold out" : "خلص") : Was(v.Old, v.Now) + Mon(v.Now, en)).Append("</b></li>");
                }
                h.Append("</ul>");
            }
            var tags = new List<string>(); int hot = Math.Min(3, ShopJson.Int(ShopJson.At(e, "hot"))), ppl = ShopJson.Int(ShopJson.At(e, "ppl")), kcal = ShopJson.Int(ShopJson.At(e, "kcal"));
            if (Yes(ShopJson.At(e, "veg"))) tags.Add("<span class=\"v\">" + (en ? "Vegetarian" : "نباتي") + "</span>");
            if (hot > 0) tags.Add("<span class=\"h\">" + Hot[hot][en ? 1 : 0] + "</span>");
            if (ppl > 0) tags.Add("<span>" + (en ? "Serves " : "يكفي ") + ppl + "</span>");
            if (kcal > 0) tags.Add("<span>" + Num(kcal) + (en ? " kcal" : " سعر حراري") + "</span>");
            if (tags.Count > 0) h.Append("<p class=\"tg\">").Append(string.Concat(tags)).Append("</p>");
            h.Append("</div></li>");
        }

        // ---------- <store>/menu/qr: the QR card for the table, open without signing in (its link is in the WhatsApp message when the store opens) ----------
        public static void QrPage(ShopFrontHandler.Ctx x, HttpResponse res)
        {
            var look = x.Look; var k = CardColors(look); string shop = x.Row.Name, logo = ShopJson.Str(ShopJson.At(look, "logo")), url = x.Row.Url + "/menu";
            Func<string, string, string> d = (n, v) => " data-" + n + "=\"" + H(v) + "\"";
            var h = new StringBuilder(4000);
            h.Append("<!doctype html><html lang=\"ar\" dir=\"rtl\" data-th=\"light\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><meta name=\"robots\" content=\"noindex\"><title>كود المنيو | ").Append(H(shop))
             .Append("</title><link rel=\"icon\" href=\"/favicon.ico\"><link rel=\"stylesheet\" href=\"/_s/menu.css?v=").Append(ShopPages.Ver("menu.css")).Append("\"><link rel=\"stylesheet\" href=\"https://fonts.googleapis.com/css2?family=IBM+Plex+Sans+Arabic:wght@400;600;700&amp;display=swap\">")
             .Append("<style>@page{size:A4 portrait;margin:0}:root{").Append(Vars(look, false)).Append(";--fd:'IBM Plex Sans Arabic',Tahoma,sans-serif;--ft:'IBM Plex Sans Arabic',Tahoma,sans-serif}</style>")
             .Append("<script src=\"/_s/qr.js?v=").Append(ShopPages.Ver("../shop-admin/qr.js")).Append("\" defer></script><script src=\"/_s/menu-qr.js?v=").Append(ShopPages.Ver("menu-qr.js")).Append("\" defer></script></head><body class=\"qr\"")
             .Append(d("qr", url + "?utm_source=" + QrSrc)).Append(d("url", url)).Append(d("name", shop)).Append(d("slug", x.Row.Slug)).Append(d("logo", logo.Length > 0 ? ShopImages.Url(logo, true) : ""))
             .Append(d("bg", Paper(look, k))).Append(d("fg", k["fg"])).Append(d("mut", k["mut"])).Append(d("ac", k["ac"])).Append(d("trim", k["trim"])).Append(d("pic", CardPic(look, x.Data, k))).Append(">")
             .Append("<main class=\"qp\"><h1>كود المنيو بتاع ").Append(H(shop)).Append("</h1><p>اطبعه وحطّه على الترابيزات. الزبون يصوّره بالموبايل والمنيو يفتح.</p><div class=\"qc\" aria-live=\"polite\">بنجهّز الكارت...</div>")
             .Append("<div class=\"qb\"><button type=\"button\" data-do=\"card\" disabled>نزّل الكارت</button><button type=\"button\" data-do=\"print\" disabled>اطبع 4 كروت في ورقة</button><button type=\"button\" data-do=\"qr\" disabled>نزّل الكود لوحده</button><a href=\"").Append(H(url)).Append("\">شوف المنيو</a></div></main><div class=\"q4\" aria-hidden=\"true\"></div></body></html>");
            res.ContentType = "text/html; charset=utf-8"; ShopPages.Secure(res, x.Preview, x.Row.Settings); ShopPages.Keep(res, x.Preview ? 0 : 60); res.Write(h.ToString());
        }

        // ---------- the page ----------
        public static void Page(ShopFrontHandler.Ctx x, HttpResponse res)
        {
            var d = x.Data; var look = x.Look; var meta = Meta(look); bool en = x.Lang == "en"; var set = ShopJson.Sub(x.Row.Settings, "menu"); int li = en ? 1 : 0;
            Func<string, string> lk = k => ShopJson.Str(ShopJson.At(look, k));
            bool pics = ShopJson.Bool(ShopJson.At(set, "pics"), true), order = ShopJson.Bool(ShopJson.At(set, "order"), true), both = lk("langs") == "both";
            string shop = ShopPages.Pick(x.Row.Name, x.Row.NameEn, x.Lang), title = (en ? "Menu" : "المنيو") + " | " + shop, note = Two(ShopJson.At(set, "note"), en), logo = lk("logo"), logoDark = lk("logoDark"), mode = lk("mode");
            var groups = Groups(d); var dn = ShopJson.List(ShopJson.At(meta, "deals")); if (dn != null && dn.Count == 2) foreach (var g in groups.Where(g => g.Id == "deals")) { g.Name = ShopJson.Str(dn[0], 40); g.NameEn = ShopJson.Str(dn[1], 40); }
            int total = groups.Sum(g => g.List.Count), left = Most; string url = x.Row.Url + x.Prefix + "/menu";
            string desc = ShopPages.Plain(en ? "The full menu of " + shop + " with prices." : "منيو " + shop + " كامل بالأسعار" + (groups.Count > 1 ? ": " + string.Join("، ", groups.Take(6).Select(g => g.Name)) : "") + ".", 200);
            string share = lk("share"); if (share.Length == 0) share = ShopJson.Str(ShopJson.At(ShopJson.Sub(look, "hero"), "img")); if (share.Length == 0) share = d.Shown.SelectMany(y => y.Pics).Select(y => y.Path).FirstOrDefault() ?? logo;
            string[] font; Fonts.TryGetValue(lk("font"), out font);
            Func<string, string> face = k => { var l = ShopJson.List(ShopJson.At(meta, k)); return l.Count > li ? ShopJson.Str(l[li], 80) : "Tahoma,sans-serif"; };
            string fam = font != null ? font[1] : ShopJson.Str(ShopJson.At(meta, "f"), 200);

            var h = new StringBuilder(40000);
            h.Append("<!doctype html><html lang=\"").Append(x.Lang).Append("\" dir=\"").Append(en ? "ltr" : "rtl").Append("\" data-th=\"").Append(mode == "dark" ? "dark" : "light").Append("\"").Append(mode == "light" || mode == "dark" ? "" : " data-auto").Append("><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1,viewport-fit=cover\">");
            h.Append("<title>").Append(H(title)).Append("</title><meta name=\"description\" content=\"").Append(H(desc)).Append("\">").Append(x.Preview ? "<meta name=\"robots\" content=\"noindex\">" : "<link rel=\"canonical\" href=\"" + H(url) + "\">");
            h.Append("<meta property=\"og:type\" content=\"website\"><meta property=\"og:title\" content=\"").Append(H(title)).Append("\"><meta property=\"og:description\" content=\"").Append(H(desc)).Append("\"><meta property=\"og:url\" content=\"").Append(H(url)).Append("\">");
            if (share.Length > 0) h.Append("<meta property=\"og:image\" content=\"").Append(H(ShopImages.Url(share))).Append("\"><meta name=\"twitter:card\" content=\"summary_large_image\">");
            h.Append("<link rel=\"icon\" href=\"/favicon.ico\"><link rel=\"stylesheet\" href=\"/_s/menu.css?v=").Append(ShopPages.Ver("menu.css")).Append("\">");
            if (fam.Length > 0) h.Append("<link rel=\"preconnect\" href=\"https://fonts.gstatic.com\" crossorigin><link rel=\"stylesheet\" href=\"https://fonts.googleapis.com/css2?").Append(H(fam)).Append("&amp;display=swap\">");
            h.Append("<style>:root{").Append(Vars(look, false)).Append(";--fd:").Append(font != null ? font[0] + ",sans-serif" : face("fd")).Append(";--ft:").Append(font != null ? font[0] + ",Tahoma,sans-serif" : face("ft")).Append("}:root[data-th=dark]{").Append(Vars(look, true)).Append("}</style>");
            if (!x.Preview) h.Append("<script type=\"application/ld+json\">").Append(ShopPages.Safe(Web.Js.Serialize(new Dictionary<string, object> { { "@context", "https://schema.org" }, { "@type", "Menu" }, { "name", title }, { "url", url }, { "inLanguage", x.Lang },
                { "hasMenuSection", groups.Take(40).Select(g => new Dictionary<string, object> { { "@type", "MenuSection" }, { "name", ShopPages.Pick(g.Name, g.NameEn, x.Lang) } }).ToArray() } }))).Append("</script>");
            h.Append("<script src=\"/_s/menu.js?v=").Append(ShopPages.Ver("menu.js")).Append("\" defer></script></head><body class=\"t-").Append(lk("template")).Append(order ? " od" : "").Append("\"").Append(x.Preview ? " data-pv=\"1\"" : "").Append(">");

            h.Append("<header class=\"mh\">");
            // the other language: the store's first one has no prefix
            if (both) { string other = en ? "ar" : "en", first = lk("first") == "en" ? "en" : "ar"; h.Append("<a class=\"lg\" href=\"").Append(other == first ? "" : "/" + other).Append("/menu\" lang=\"").Append(other).Append("\">").Append(en ? "عربي" : "English").Append("</a>"); }
            if (logo.Length > 0) h.Append("<img class=\"lo").Append(logoDark.Length > 0 ? " ll" : "").Append("\" src=\"").Append(H(ShopImages.Url(logo))).Append("\" alt=\"\" height=\"72\">");
            if (logo.Length > 0 && logoDark.Length > 0) h.Append("<img class=\"lo ld\" src=\"").Append(H(ShopImages.Url(logoDark))).Append("\" alt=\"\" height=\"72\">");
            h.Append("<h1>").Append(H(shop)).Append("</h1>").Append(Pill(look, x.Now, en)); if (note.Length > 0) h.Append("<p class=\"nt\">").Append(H(note)).Append("</p>");
            h.Append("</header>");

            if (groups.Count > 1)
            {
                h.Append("<nav class=\"mt\" aria-label=\"").Append(en ? "Menu sections" : "أقسام المنيو").Append("\"><div>");
                foreach (var g in groups) h.Append("<a href=\"#s-").Append(g.Id).Append("\">").Append(H(ShopPages.Pick(g.Name, g.NameEn, x.Lang))).Append("</a>");
                h.Append("</div></nav>");
            }
            h.Append("<main>");
            if (total == 0) h.Append("<p class=\"em\">").Append(en ? "The menu is being prepared." : "المنيو لسه بيتجهّز.").Append("</p>");
            foreach (var g in groups)
            {
                if (left <= 0) break; var gd = ShopPages.Plain(ShopPages.Pick(g.Descr, g.DescrEn, x.Lang), 200);
                h.Append("<section id=\"s-").Append(g.Id).Append("\"").Append(g.Id == "deals" ? " class=\"dl\"" : "").Append("><h2>").Append(H(ShopPages.Pick(g.Name, g.NameEn, x.Lang))).Append("</h2>"); if (gd.Length > 0) h.Append("<p class=\"sd\">").Append(H(gd)).Append("</p>");
                h.Append("<ul class=\"il\">"); foreach (var p in g.List.Take(left)) Dish(h, x, p, pics, order); h.Append("</ul></section>"); left -= g.List.Count;
            }
            if (total > Most) h.Append("<p class=\"em\"><a href=\"").Append(x.Prefix).Append("/\">").Append(en ? "The rest is in the store" : "باقي الأصناف في المتجر").Append("</a></p>");
            h.Append("</main><footer class=\"mf\">");

            var ct = ShopPages.ContactOf(x); string phone = ShopJson.Str(ShopJson.At(ct, "phone"), 30), wa = Regex.Replace(ShopJson.Str(ShopJson.At(ct, "wa"), 30), @"\D", ""), addr = ShopJson.Str(ShopJson.At(ct, "address"), 200), hours = ShopJson.Str(ShopJson.At(ct, "hours"), 100);
            if (hours.Length > 0) h.Append("<p>").Append(H(hours)).Append("</p>"); if (addr.Length > 0) h.Append("<p>").Append(H(addr)).Append("</p>");
            if (phone.Length > 0 || wa.Length > 0)
                h.Append("<p>").Append(phone.Length > 0 ? "<a href=\"tel:" + H(Regex.Replace(phone, @"[^\d+]", "")) + "\">" + (en ? "Call " : "اتصل ") + "<bdi dir=\"ltr\">" + H(ShopOrders.Local(phone) ?? phone) + "</bdi></a>" : "").Append(wa.Length > 0 ? "<a href=\"https://wa.me/" + wa + "\" rel=\"noopener\">" + (en ? "WhatsApp" : "واتساب") + "</a>" : "").Append("</p>");
            h.Append("<p class=\"cu\">").Append(en ? "Prices are in Egyptian pounds." : "الأسعار بالجنيه المصري.").Append("</p></footer>");
            if (order) h.Append("<div class=\"ob\"><a href=\"").Append(x.Prefix).Append("/\">").Append(en ? "Order online" : "اطلب أونلاين").Append("</a></div>");
            h.Append("</body></html>");

            res.ContentType = "text/html; charset=utf-8"; ShopPages.Secure(res, x.Preview, x.Row.Settings);
            int sec = 60; var next = d.NextChange(x.Now); if (next.HasValue) sec = Math.Max(5, Math.Min(60, (int)(next.Value - x.Now).TotalSeconds));
            ShopPages.Keep(res, x.Preview ? 0 : sec); res.Write(h.ToString());
        }
    }
}
