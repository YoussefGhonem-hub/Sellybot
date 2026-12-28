// Product cards under the assistant's reply in the site chat (widget.js; the user, 2026-12-18: «شات الموقع بيبعت لينكات منتجات في نص،
// من غير كروت بصورة وسعر وزرار أضف للسلة»). The reply keeps its words; the product links in it are looked up in the store's own data and
// sent after it as one SSE event "cards": [{id?, name, price?, old?, img, url, add}]. Nothing is made up: a link that isn't the store's
// own product gets no card.
//   «متجري» (ShopData): /p/<slug> on the store's address -> the product's first picture, its lowest price now (offers in), the price it
//     replaces, and add = 1 when it can be bought (the widget on the store's own page puts it in the real cart, SellyShop.add in
//     shop/core.js; a product with choices opens its chooser there). Prices hidden («معرض») -> no price.
//   Shopify / EasyOrders / WooCommerce: only a link written in the store's synced data («اللينك: <url>» in its knowledge), read from the
//     product page's own Open Graph tags (og:title, og:image, og:price:amount / product:price:amount), public hosts only, no redirects,
//     4 seconds, 512 KB, kept 6 hours. No picture -> no card. The button opens the product page («شوف المنتج»).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public static class ChatCards
    {
        public const int Max = 6;
        static readonly Regex LinkRx = new Regex(@"https?://[^\s<>""'`()\[\]]+", RegexOptions.Compiled);

        // the links in the reply, in order, each once, without the punctuation after them
        public static List<string> Links(string text)
        {
            var list = new List<string>();
            foreach (Match m in LinkRx.Matches(text ?? ""))
            {
                var u = Regex.Replace(m.Value, @"[.,،؛:!?؟»*]+$", "");
                if (u.Length > 8 && !list.Contains(u)) list.Add(u);
                if (list.Count >= 20) break;
            }
            return list;
        }

        // ---------- «متجري» ----------
        public static List<Dictionary<string, object>> Shop(ShopData d, string text)
        {
            var cards = new List<Dictionary<string, object>>();
            if (d == null || d.Row == null) return cards;
            Uri home; if (!Uri.TryCreate(d.Row.Url, UriKind.Absolute, out home)) return cards;
            bool noPr = ShopTemplates.HidesPrices(d.Row.Look(false)), buy = ShopTemplates.Buys(d.Row.Look(false));   // buy: «وكالة», what the store pays
            var now = DateTime.UtcNow; var seen = new HashSet<int>();
            foreach (var link in Links(text))
            {
                Uri u; if (!Uri.TryCreate(link, UriKind.Absolute, out u)) continue;
                if (!string.Equals(u.Host, home.Host, StringComparison.OrdinalIgnoreCase)) continue;
                var m = Regex.Match(u.AbsolutePath, @"^/p/([a-z0-9-]+)/?$"); ShopProd p;
                if (!m.Success || !d.BySlug.TryGetValue(m.Groups[1].Value, out p) || !p.Shown || !seen.Add(p.Id)) continue;
                var pic = p.Pics.FirstOrDefault(x => !string.IsNullOrEmpty(x.Path));
                decimal lo = decimal.MaxValue, hi = 0, strike = 0; decimal? old; ShopOffer of;
                foreach (var v in p.Vars.Where(x => x.Active)) { var un = ShopPrice.Unit(d, p, v, now, out old, out of); if (un < lo) { lo = un; strike = old ?? 0; } if (un > hi) hi = un; }
                if (lo == decimal.MaxValue) { lo = p.Price; hi = p.Price; }
                var c = new Dictionary<string, object> { { "id", p.Id }, { "name", p.Name }, { "url", home.GetLeftPart(UriPartial.Authority) + "/p/" + p.Slug },
                    { "img", pic == null ? "" : d.ImgUrl(pic.Path, true) }, { "add", p.Available ? 1 : 0 }, { "out", p.Available ? 0 : 1 } };
                if (buy) { c["price"] = ShopTemplates.BuyText(p, lo); c["add"] = 0; }   // no «أضف للسلة»: the card opens its page, where the quantity is sent
                else if (!noPr && lo > 0) { c["price"] = (hi > lo ? "من " : "") + ShopOrders.Money(lo); if (strike > lo) c["old"] = ShopOrders.Money(strike); }
                cards.Add(c);
                if (cards.Count >= Max) break;
            }
            return cards;
        }

        // ---------- Shopify / EasyOrders / WooCommerce ----------
        class Og { public string Name, Img, Price; public DateTime At; }
        static readonly ConcurrentDictionary<string, Og> Cache = new ConcurrentDictionary<string, Og>();
        static readonly HttpClient Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(4) };
        static ChatCards() { Http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; SellybotCards/1.0)"); Http.DefaultRequestHeaders.Accept.ParseAdd("text/html"); }

        public static async Task<List<Dictionary<string, object>>> Platform(StoreIndex idx, string text)
        {
            var cards = new List<Dictionary<string, object>>();
            if (idx == null || string.IsNullOrEmpty(idx.FullText)) return cards;
            var links = Links(text).Where(l => l.StartsWith("https://", StringComparison.Ordinal) && idx.FullText.Contains("اللينك: " + l)).Take(Max).ToList();
            if (links.Count == 0) return cards;
            var got = await Task.WhenAll(links.Select(Read));
            for (int i = 0; i < links.Count; i++)
            {
                var o = got[i]; if (o == null || string.IsNullOrEmpty(o.Img) || string.IsNullOrEmpty(o.Name)) continue;
                var c = new Dictionary<string, object> { { "name", o.Name }, { "url", links[i] }, { "img", o.Img }, { "add", 0 } };
                if (!string.IsNullOrEmpty(o.Price)) c["price"] = o.Price;
                cards.Add(c);
            }
            return cards;
        }

        // Shopify's sync knows the picture and price already (Shopify.AppendProduct): kept here until the next sync, no page to read
        static readonly ConcurrentDictionary<string, Og> Known = new ConcurrentDictionary<string, Og>();
        public static void Remember(string url, string name, string img, string price)
        {
            if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(name) || string.IsNullOrEmpty(img)) return;
            if (img.StartsWith("//", StringComparison.Ordinal)) img = "https:" + img;
            if (!img.StartsWith("https://", StringComparison.Ordinal)) return;
            if (Known.Count > 200000) Known.Clear();
            Known[url] = new Og { Name = name.Length > 120 ? name.Substring(0, 120) : name, Img = img, Price = price, At = DateTime.UtcNow };
        }

        static async Task<Og> Read(string url)
        {
            Og hit; if (Known.TryGetValue(url, out hit)) return hit;
            if (Cache.TryGetValue(url, out hit) && hit.At > DateTime.UtcNow.AddHours(-6)) return hit;
            var o = new Og { At = DateTime.UtcNow };
            try
            {
                var u = new Uri(url);
                if (u.Scheme == "https" && u.IsDefaultPort && await Shopify.IsPublicHost(u.IdnHost))
                    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4)))
                    using (var r = await Http.GetAsync(u, HttpCompletionOption.ResponseHeadersRead, cts.Token))
                    {
                        if (r.IsSuccessStatusCode && (r.Content.Headers.ContentType == null || (r.Content.Headers.ContentType.MediaType ?? "").Contains("html")))
                        {
                            var html = await Head(r, cts.Token);
                            o.Name = Meta(html, "og:title"); o.Img = Meta(html, "og:image:secure_url") ?? Meta(html, "og:image");
                            if (o.Img != null) { Uri iu; o.Img = Uri.TryCreate(u, o.Img, out iu) && iu.Scheme == "https" ? iu.AbsoluteUri : null; }
                            o.Price = PriceOf(Meta(html, "product:price:amount") ?? Meta(html, "og:price:amount"), Meta(html, "product:price:currency") ?? Meta(html, "og:price:currency"));
                            if (o.Name != null && o.Name.Length > 120) o.Name = o.Name.Substring(0, 120);
                        }
                    }
            }
            catch (Exception) { }
            if (Cache.Count > 5000) Cache.Clear();
            Cache[url] = o;
            return o;
        }

        // the page's first 512 KB (the meta tags are in its head)
        static async Task<string> Head(HttpResponseMessage r, CancellationToken ct)
        {
            using (var s = await r.Content.ReadAsStreamAsync())
            {
                var buf = new byte[512 * 1024]; int n = 0, k;
                while (n < buf.Length && (k = await s.ReadAsync(buf, n, buf.Length - n, ct)) > 0) { n += k; if (n > 4096 && Encoding.UTF8.GetString(buf, 0, n).IndexOf("</head>", StringComparison.OrdinalIgnoreCase) >= 0) break; }
                return Encoding.UTF8.GetString(buf, 0, n);
            }
        }

        static string Meta(string html, string prop)
        {
            foreach (Match m in Regex.Matches(html, @"<meta\b[^>]*>", RegexOptions.IgnoreCase))
            {
                var tag = m.Value;
                var p = Regex.Match(tag, @"\b(?:property|name)\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase);
                if (!p.Success || !string.Equals(p.Groups[1].Value.Trim(), prop, StringComparison.OrdinalIgnoreCase)) continue;
                var c = Regex.Match(tag, @"\bcontent\s*=\s*(?:""([^""]*)""|'([^']*)')", RegexOptions.IgnoreCase);
                if (!c.Success) continue;
                var v = HttpUtility.HtmlDecode(c.Groups[1].Success ? c.Groups[1].Value : c.Groups[2].Value).Trim();
                if (v.Length > 0) return v;
            }
            return null;
        }

        static string PriceOf(string amount, string cur)
        {
            decimal n; if (string.IsNullOrEmpty(amount) || !decimal.TryParse(amount.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out n) || n <= 0) return null;
            cur = (cur ?? "").Trim().ToUpperInvariant();
            string num = n.ToString(n == Math.Floor(n) ? "#,0" : "#,0.##", CultureInfo.InvariantCulture);
            if (cur == "" || cur == "EGP") return num + " ج.م";
            if (cur == "SAR") return num + " ر.س"; if (cur == "AED") return num + " د.إ"; if (cur == "USD") return "$" + num;
            return num + " " + cur;
        }
    }
}
