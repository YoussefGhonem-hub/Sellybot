// api/app-products.ashx?src=salla|zid — «المنتجات» on the Salla and Zid pages (the user, 2026-12-20): the EasyOrders tab (EoProducts.cs: the
// same cards, search, filter, sort, 10 a page, and the same details) over the products of Salla and Zid. Read-only: the edits are made there.
//   GET ?src= &p=30d|90d|all &status=all|shown|hidden &sort=store|top|low|out &q= &page=1..   GET ?src= &id= [&p=]
// The store's list is kept 10 minutes, and dropped with every sync (their webhooks start one when a product changes).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    static class AppProducts
    {
        static readonly ConcurrentDictionary<string, EoProducts.Index> Kept = new ConcurrentDictionary<string, EoProducts.Index>();
        static readonly ConcurrentDictionary<int, SemaphoreSlim> Gates = new ConcurrentDictionary<int, SemaphoreSlim>();   // one read at a time per store
        internal static void Forget(int storeId) { foreach (var k in Kept.Keys.Where(k => k.StartsWith(storeId + "|", StringComparison.Ordinal)).ToList()) { EoProducts.Index x; Kept.TryRemove(k, out x); } }

        internal static async Task<EoProducts.Index> Index(StoreInfo s, string src, CancellationToken ct)
        {
            string key = s.Id + "|" + src + "|" + (src == "salla" ? s.SallaShop : s.ZidShop); EoProducts.Index ix;
            if (Kept.TryGetValue(key, out ix) && DateTime.UtcNow - ix.At < TimeSpan.FromMinutes(10)) return ix;
            var gate = Gates.GetOrAdd(s.Id, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(ct);
            try
            {
                if (Kept.TryGetValue(key, out ix) && DateTime.UtcNow - ix.At < TimeSpan.FromMinutes(10)) return ix;   // read while this one waited
                ix = new EoProducts.Index { Items = new List<EoProducts.Item>() }; var seen = new HashSet<string>(); var until = DateTime.UtcNow.AddSeconds(60);
                for (int page = 1; ; page++)
                {
                    ct.ThrowIfCancellationRequested();
                    int fresh = 0; var r = src == "salla" ? await Salla.ProductsPage(s.Id, page) : await Zid.ProductsPage(s.Id, page);
                    foreach (var p in r.Item1)
                    {
                        string id = EasyOrders.Str(p, "id"); if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                        fresh++; var it = src == "salla" ? Salla.ToItem(p) : Zid.ToItem(p); if (it == null) continue;
                        it.Id = id; it.At = ix.Items.Count; it.Fold = Stats.Key(it.Name); it.StopAtZero = true; ix.Items.Add(it);
                        if (ix.Items.Count >= EoProducts.IndexCap) break;
                    }
                    if (r.Item2 || fresh == 0) break;
                    if (ix.Items.Count >= EoProducts.IndexCap || DateTime.UtcNow > until) { ix.Partial = true; break; }
                }
                ix.At = DateTime.UtcNow; Kept[key] = ix; return ix;
            }
            finally { gate.Release(); }
        }
        internal static string Desc(string html) { string d = Shopify.HtmlToText(html) ?? ""; return d.Length > EoProducts.MaxDesc ? d.Substring(0, EoProducts.MaxDesc) + " …" : d; }
        internal static string Https(string u) { u = (u ?? "").Trim(); return u.StartsWith("https://", StringComparison.Ordinal) ? u : ""; }
    }

    public static partial class Salla
    {
        internal static async Task<Tuple<List<JsonElement>, bool>> ProductsPage(int storeId, int page)
        {
            var r = await Get(storeId, "/products?per_page=" + PageSize + "&page=" + page); var pages = Num(Prop(r, "pagination"), "totalPages");
            return Tuple.Create(Arr(r, "data"), pages.HasValue && page >= pages.Value);
        }
        static void Two(JsonElement v, out decimal? price, out decimal? sale)   // PriceText's reading: what is paid now, and the one before it
        {
            decimal? p = Money(v, "price"), s = Money(v, "sale_price"), old = Money(v, "regular_price"); price = sale = null;
            if (!(p > 0)) p = old; if (!(p > 0)) return;
            decimal now = s > 0 && s < p ? s.Value : p.Value, was = old > now ? old.Value : p.Value;
            price = was; if (was > now) sale = now;
        }
        internal static EoProducts.Item ToItem(JsonElement p)
        {
            string name = Plain(p, "name"), st = Str(p, "status"); if (name == null || st == "deleted") return null;
            bool free = Bool(p, "unlimited_quantity"); decimal? price, sale; Two(p, out price, out sale); string sku = Plain(p, "sku") ?? "";
            var it = new EoProducts.Item { Name = name, Hidden = st == "hidden", Cur = Cur(p, "price"), Price = price, Sale = sale, Qty = free ? null : Num(p, "quantity"), Sku = sku, Desc = AppProducts.Desc(Str(p, "description")),
                Url = AppProducts.Https(Str(Prop(p, "urls"), "customer") ?? Str(p, "url")), Image = AppProducts.Https(Str(p, "main_image") ?? Str(p, "thumbnail") ?? Str(Arr(p, "images").FirstOrDefault(), "url")),
                Cats = Arr(p, "categories").Select(x => Plain(x, "name")).Where(x => x != null).Distinct().Take(8).ToList() };
            if (sku.Length > 0) it.Skus.Add(ShopifyProducts.SkuKey(sku));
            var names = new Dictionary<string, string>(); foreach (var o in Arr(p, "options")) foreach (var v in Arr(o, "values")) { string id = Str(v, "id"), n = Plain(v, "name"); if (id != null && n != null) names[id] = n; }
            foreach (var v in Arr(p, "skus").Take(EoProducts.MaxVars))
            {
                var parts = new List<string>(); var of = Prop(v, "related_option_values");
                if (of.ValueKind == JsonValueKind.Array) foreach (var x in of.EnumerateArray()) { string n; if (names.TryGetValue(x.ToString(), out n)) parts.Add(n); }
                string vs = Plain(v, "sku") ?? ""; if (vs.Length > 0) it.Skus.Add(ShopifyProducts.SkuKey(vs));
                if (parts.Count == 0) continue;
                var q = free ? null : Num(v, "stock_quantity"); Two(v, out price, out sale);
                it.Vars.Add(new EoProducts.Var { Label = string.Join(" / ", parts), Sku = vs, Price = price, Sale = sale, Qty = q, Count = q.HasValue });
            }
            it.Track = it.Vars.Count > 0 ? it.Vars.All(v => v.Count == true) : it.Qty.HasValue;
            if (st == "out" && it.Vars.Count == 0) { it.Track = true; it.Qty = 0; }
            return it;
        }
    }

    public static partial class Zid
    {
        internal static async Task<Tuple<List<JsonElement>, bool>> ProductsPage(int storeId, int page)
        {
            var r = await Call(storeId, HttpMethod.Get, "/products/?page=" + page + "&page_size=" + PageSize, null, "all-languages");
            return Tuple.Create(Arr(r, "results"), string.IsNullOrEmpty(Str(r, "next")));
        }
        static bool Counted(JsonElement v) { return !Bool(v, "is_infinite") && Num(v, "quantity").HasValue; }
        internal static EoProducts.Item ToItem(JsonElement p)
        {
            string name = Text(p, "name"); if (string.IsNullOrWhiteSpace(name) || Str(p, "structure") == "child") return null;
            string sku = (Str(p, "sku") ?? "").Trim(); var img = Prop(Arr(p, "images").FirstOrDefault(), "image");
            var it = new EoProducts.Item { Name = name.Trim(), Hidden = !Bool(p, "is_published") || Bool(p, "is_draft"), Cur = WooCommerce.CurText(Str(p, "currency")), Price = Num(p, "price"), Sale = Num(p, "sale_price"), Track = Counted(p), Qty = Counted(p) ? Num(p, "quantity") : null,
                Sku = sku.StartsWith("Z.", StringComparison.Ordinal) ? "" : sku, Url = AppProducts.Https(Str(p, "html_url")), Image = AppProducts.Https(Str(img, "medium") ?? Str(img, "full_size") ?? Str(img, "small")),
                Desc = AppProducts.Desc(Text(p, "description") ?? Text(p, "short_description")), Cats = Arr(p, "categories").Select(x => Text(x, "name")).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().Take(8).ToList() };
            if (sku.Length > 0) it.Skus.Add(ShopifyProducts.SkuKey(sku));   // "Z.…" (made by Zid) is on the order's lines too
            Options(it, p);
            // the sizes / colours are only on the product's own page of their API: read when its card is shown (MoreOf)
            if (it.Vars.Count == 0 && (Bool(p, "has_options") || Str(p, "structure") == "parent")) { it.More = true; it.Track = false; }
            return it;
        }
        static void Options(EoProducts.Item it, JsonElement p)
        {
            var l = new List<EoProducts.Var>();
            foreach (var v in Arr(p, "variants").Where(v => !Bool(v, "is_draft")).Take(EoProducts.MaxVars))
            {
                string vs = (Str(v, "sku") ?? "").Trim(); if (vs.Length > 0) it.Skus.Add(ShopifyProducts.SkuKey(vs));
                var parts = Arr(v, "attributes").Select(a => (Text(a, "value") ?? "").Trim()).Where(x => x.Length > 0).ToList(); bool n = Counted(v);
                l.Add(new EoProducts.Var { Label = parts.Count > 0 ? string.Join(" / ", parts) : "اختيار", Sku = vs.StartsWith("Z.", StringComparison.Ordinal) ? "" : vs, Price = Num(v, "price"), Sale = Num(v, "sale_price"), Qty = n ? Num(v, "quantity") : null, Count = n });
            }
            if (l.Count == 0) return;
            it.Vars = l; it.Track = l.All(v => v.Count == true);
        }
        internal static async Task MoreOf(int storeId, EoProducts.Item it)
        {
            try
            {
                var p = await Call(storeId, HttpMethod.Get, "/products/" + Uri.EscapeDataString(it.Id) + "/", null, "all-languages");
                if (Str(p, "id") == null) return;
                Options(it, p); it.More = false;
            }
            catch (ZidException ex) { if (ex.Status == 404) it.More = false; }   // the card says less; tried again when it's shown again
        }
    }

    public class AppProductsHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            string src = req.QueryString["src"] == "zid" ? "zid" : "salla", sys = src == "zid" ? "Zid" : "سلة";
            try
            {
                if (req.HttpMethod != "GET") { Web.Error(res, 405, "method_not_allowed"); return; }
                StoreInfo s; ShopifyProducts.Sales sales;
                using (var c = Db.Open())   // no connection held while Salla / Zid answers
                {
                    s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    string f = src == "zid" ? Zid.Feature : Salla.Feature;
                    if (!PlanGate.Allows(c, s, f)) { PlanGate.Deny(res, c, s, f); return; }
                    if (src == "zid" ? !Zid.Connected(s) : !Salla.Connected(s)) { Web.Error(res, 409, "not_linked", "منتجاتك بتظهر هنا بعد ما تربط متجرك على " + sys + ". اربطه من تاب «الربط»."); return; }
                    if (!Web.Allow("appprod-get:" + s.Id, 900, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "طلبات كتير، استنى شوية وجرّب تاني."); return; }
                    sales = ShopifyProducts.LoadSales(c, s.Id, req.QueryString["p"], src);
                }
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90)))
                {
                    string id = req.QueryString["id"], url = (src == "zid" ? s.ZidUrl : s.SallaUrl) ?? ""; int sid = s.Id;
                    Func<EoProducts.Item, Task> more = src == "zid" ? it => Zid.MoreOf(sid, it) : (Func<EoProducts.Item, Task>)null;
                    var ix = await AppProducts.Index(s, src, cts.Token);
                    Web.Json(res, 200, !string.IsNullOrEmpty(id) ? await EoProducts.OneOf(ix, url, sales, id, sys, more) : await EoProducts.ListOf(ix, url, sales, req.QueryString, more));
                }
            }
            catch (EoProducts.Refused ex) { Web.Error(res, ex.Status, ex.Code, ex.Message); }
            catch (SallaException ex) { Web.Error(res, 502, "store_failed", ex.Message); }
            catch (ZidException ex) { Web.Error(res, 502, "store_failed", ex.Message); }
            catch (OperationCanceledException) { if (!res.HeadersWritten) Web.Error(res, 504, "timeout", sys + " اتأخرت في الرد. جرّب تاني كمان شوية."); }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }
    }
}
