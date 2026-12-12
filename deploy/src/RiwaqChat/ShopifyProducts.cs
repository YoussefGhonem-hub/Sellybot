// api/shopify-products.ashx — «منتجاتك على Shopify» (the user, 2026-12-12: «نزود تاب نظهر فيه كل المنتجات بتاعته على شوبي فاي ويعدل
// عليها وكمان نظهرله تحليلات زي كام اوردر اتعمل على كل منتج»). The store's products read live from Shopify (Admin GraphQL; nothing is
// kept here but a 10-minute light list for sorting), each with what it sold from dbo.CrmLines / dbo.CrmOrders (Source "shopify"), and
// the owner's edits sent straight to Shopify. The store needs the full link; editing needs write_products, the stock write_inventory +
// read_locations (ShopifyAdmin.EditScopes: Sellybot's own app asks for them; an owner's own app usually has the six read ones only).
//   GET  ?p=30d|90d|all &status=all|active|draft|archived &q= &sort=new|top|low|out &after=<cursor>
//        -> {canEdit, canStock, missing[], own, reauth, locations[], cur, shopCur, products[], next, total?, partial?}
//        sort=new without q: Shopify's own paging (products(first:20, after, query:"status:x", sortKey:CREATED_AT, reverse:true)).
//        q, or sort top/low/out: a light list of the whole catalog (up to IndexCap, kept 10 minutes) searched and sorted here (the
//        Arabic folded the assistant's way, Stats.Key), the page's 20 read with nodes(ids:); next = "o:<offset>"
//   GET  ?id=gid://shopify/Product/N [&loc=gid://shopify/Location/N] -> {product, canEdit, canStock, locations, loc}: the edit panel
//   POST {action:"edit", id, title?, description? (plain text -> paragraphs), status? (ACTIVE|DRAFT|ARCHIVED),
//         variants:[{id, price?, compareAtPrice? (null clears it), qty?, from (the quantity the owner saw), loc?}]} -> {ok, product, detail, saved}
//        productUpdate(product:) · productVariantsBulkUpdate(productId:, variants:) · inventorySetQuantities(input: {name:"available",
//        reason:"correction", quantities:[{…, changeFromQuantity}]}) @idempotent(key:) (required on inventory mutations from API 2026-04)
//        After it: the light list forgotten, and the assistant's catalog pulled again (ShopifyAdmin.QueueResync, the products/update path)
//   POST {action:"reauth"} -> {url}: Sellybot's own app asks Shopify again (OAuth), for the edit scopes (ShopifyApp.ReauthUrl)
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public static class ShopifyProducts
    {
        public const int PageSize = 20, IndexCap = 1200, MaxVariants = 100;
        static readonly TimeSpan IndexLife = TimeSpan.FromMinutes(10), SalesLife = TimeSpan.FromMinutes(3), PlacesLife = TimeSpan.FromMinutes(10);
        internal static readonly Regex ProductRx = new Regex(@"^gid://shopify/Product/\d{1,20}$", RegexOptions.Compiled),
            VariantRx = new Regex(@"^gid://shopify/ProductVariant/\d{1,20}$", RegexOptions.Compiled),
            LocationRx = new Regex(@"^gid://shopify/Location/\d{1,20}$", RegexOptions.Compiled),
            CursorRx = new Regex(@"^[A-Za-z0-9+/=_-]{1,400}$", RegexOptions.Compiled);

        // a refusal: the HTTP status, the code and what the owner reads
        public class Refused : Exception { public int Status; public string Code; public Refused(int status, string code, string m) : base(m) { Status = status; Code = code; } }

        // ---------- what the token may do ----------
        public class Can { public bool Edit, Stock; public string[] Missing; }
        public static async Task<Can> Rights(ShopifyAdmin.Creds c)
        {
            var sc = (await ShopifyAdmin.Token(c)).Scopes ?? "";
            return new Can {
                Edit = ShopifyAdmin.Has(sc, "write_products"),
                Stock = ShopifyAdmin.Has(sc, "write_inventory") && ShopifyAdmin.Has(sc, "read_locations"),
                Missing = ShopifyAdmin.EditScopes.Split(',').Where(x => !ShopifyAdmin.Has(sc, x)).ToArray() };
        }

        // ---------- what each product sold (dbo.CrmLines of the store's Shopify orders), kept 3 minutes per store and period ----------
        public class Line { public long Order; public string Status, Cur, Name, Sku; public int Qty; public decimal? Price; public DateTime At; }
        public class Sales { public string Cur = "ج.م"; public List<Line> Lines = new List<Line>(); public Dictionary<string, List<int>> ByName = new Dictionary<string, List<int>>(), BySku = new Dictionary<string, List<int>>(); public DateTime At; }
        static readonly ConcurrentDictionary<string, Sales> SalesKept = new ConcurrentDictionary<string, Sales>();

        public static string Period(string p) { return p == "90d" || p == "all" ? p : "30d"; }
        static string Cur(string x) { return string.IsNullOrWhiteSpace(x) || x == "EGP" || x == "ج.م" ? "ج.م" : x.Trim(); }   // as Stats.Read
        static string SkuKey(string x) { return (x ?? "").Trim().ToLowerInvariant(); }

        public static Sales LoadSales(SqlConnection c, int storeId, string p)
        {
            p = Period(p);
            string key = storeId + "|" + p;
            Sales s;
            if (SalesKept.TryGetValue(key, out s) && DateTime.UtcNow - s.At < SalesLife) return s;
            s = new Sales { At = DateTime.UtcNow };
            DateTime from = p == "all" ? new DateTime(2000, 1, 1) : DateTime.UtcNow.AddDays(p == "90d" ? -90 : -30);
            using (var cmd = Db.Cmd(c, @"SELECT o.Id, o.Status, o.Currency, o.OrderedAt, l.Name, l.Sku, l.Qty, l.Price FROM dbo.CrmLines l JOIN dbo.CrmOrders o ON o.Id=l.CrmId
                WHERE o.StoreId=@s AND o.Source='shopify' AND o.OrderedAt>=@f", "@s", storeId, "@f", from))
            {
                cmd.CommandTimeout = 60;
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        s.Lines.Add(new Line { Order = Convert.ToInt64(r[0]), Status = r[1] as string ?? "", Cur = Cur(r[2] as string), At = r[3] is DateTime ? (DateTime)r[3] : DateTime.MinValue,
                            Name = r[4] as string ?? "", Sku = SkuKey(r[5] as string), Qty = r[6] is int ? (int)r[6] : 0, Price = r[7] as decimal? });
            }
            // the main currency: most orders' (an empty one is the store's own, EGP)
            s.Cur = s.Lines.GroupBy(l => l.Order).Select(g => g.First().Cur).GroupBy(x => x).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? "ج.م";
            for (int i = 0; i < s.Lines.Count; i++)
            {
                Add(s.ByName, Stats.Key(s.Lines[i].Name), i);
                if (s.Lines[i].Sku.Length > 0) Add(s.BySku, s.Lines[i].Sku, i);
            }
            SalesKept[key] = s;
            return s;
        }
        static void Add(Dictionary<string, List<int>> d, string k, int i) { List<int> l; if (!d.TryGetValue(k, out l)) d[k] = l = new List<int>(); l.Add(i); }
        public static void ForgetSales(int storeId) { foreach (var p in new[] { "30d", "90d", "all" }) { Sales x; SalesKept.TryRemove(storeId + "|" + p, out x); } }

        // A product's lines: an order line's name is the product's title (Crm.cs: line_items.title / lineItem.title), its SKU a variant's.
        class Score { public int Orders, Qty, Returned; public decimal Sales; public DateTime Last; }
        static Score Count(Sales s, string title, IEnumerable<string> skus)
        {
            var idx = new HashSet<int>();
            List<int> l;
            if (s.ByName.TryGetValue(Stats.Key(title), out l)) idx.UnionWith(l);
            foreach (var k in skus) if (k.Length > 0 && s.BySku.TryGetValue(k, out l)) idx.UnionWith(l);
            var sold = new HashSet<long>(); var back = new HashSet<long>();
            var n = new Score { Last = DateTime.MinValue };
            foreach (var i in idx)
            {
                var x = s.Lines[i];
                if (x.Status == "cancelled") continue;
                if (x.Status == "returned") { back.Add(x.Order); continue; }
                sold.Add(x.Order); n.Qty += x.Qty;
                if (x.Price.HasValue && x.Cur == s.Cur) n.Sales += x.Price.Value * x.Qty;
                if (x.At > n.Last) n.Last = x.At;
            }
            n.Orders = sold.Count; n.Returned = back.Count;
            return n;
        }
        static Dictionary<string, object> Numbers(Score n)
        {
            return D("orders", n.Orders, "qty", n.Qty, "sales", Math.Round(n.Sales, 0), "returned", n.Returned, "last", n.Last == DateTime.MinValue ? "" : n.Last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }

        // ---------- GraphQL ----------
        const string Fields = "id title status handle onlineStoreUrl totalInventory tracksInventory createdAt variantsCount { count } "
            + "featuredMedia { preview { image { url(transform: { maxWidth: 160, maxHeight: 160 }) } } } variants(first: 10) { nodes { price compareAtPrice sku } }";
        const string ListQ = "query SbProducts($after: String, $query: String) { shop { currencyCode } products(first: 20, after: $after, query: $query, sortKey: CREATED_AT, reverse: true) "
            + "{ pageInfo { hasNextPage endCursor } nodes { " + Fields + " } } }";
        const string NodesQ = "query SbProductNodes($ids: [ID!]!) { shop { currencyCode } nodes(ids: $ids) { ... on Product { " + Fields + " } } }";
        const string IndexQ = "query SbProductIndex($after: String) { products(first: 60, after: $after, sortKey: CREATED_AT, reverse: true) "
            + "{ pageInfo { hasNextPage endCursor } nodes { id title status createdAt totalInventory tracksInventory variants(first: 10) { nodes { sku } } } } }";
        const string VariantFields = "id title price compareAtPrice sku inventoryQuantity inventoryItem { id tracked";
        const string DetailHead = "id title status handle descriptionHtml onlineStoreUrl totalInventory tracksInventory variantsCount { count } "
            + "featuredMedia { preview { image { url(transform: { maxWidth: 320, maxHeight: 320 }) } } } ";
        const string DetailQ = "query SbProduct($id: ID!) { product(id: $id) { " + DetailHead + "variants(first: 100) { nodes { " + VariantFields + " } } } } }";
        const string DetailLocQ = "query SbProductAt($id: ID!, $loc: ID!) { product(id: $id) { " + DetailHead + "variants(first: 100) { nodes { " + VariantFields
            + " inventoryLevel(locationId: $loc) { quantities(names: [\"available\"]) { name quantity } } } } } } }";
        const string PlacesQ = "query SbLocations { locations(first: 20) { nodes { id name isActive } } }";
        const string UpdateM = "mutation SbProductUpdate($product: ProductUpdateInput!) { productUpdate(product: $product) { product { id } userErrors { field message } } }";
        const string PricesM = "mutation SbVariantsUpdate($productId: ID!, $variants: [ProductVariantsBulkInput!]!) { productVariantsBulkUpdate(productId: $productId, variants: $variants) "
            + "{ productVariants { id } userErrors { field message } } }";
        // the key is new for each save and stays the same through ShopifyAdmin.Query's own retries (a 5xx / 429 / throttle): Shopify applies it once
        static string StockM(string key)
        {
            return "mutation SbStock($input: InventorySetQuantitiesInput!) { inventorySetQuantities(input: $input) @idempotent(key: \"" + key + "\") "
                + "{ inventoryAdjustmentGroup { id } userErrors { field message code } } }";
        }

        // ---------- the light list of the whole catalog (search + sort here), 10 minutes per store ----------
        class Item { public string Id, Title, Fold, Status; public DateTime At; public int Inv; public bool Tracks; public List<string> Skus; }
        class Index { public List<Item> Items; public bool Partial; public DateTime At; }
        static readonly ConcurrentDictionary<int, Index> Indexes = new ConcurrentDictionary<int, Index>();
        public static void Forget(int storeId) { Index x; Indexes.TryRemove(storeId, out x); }

        static async Task<Index> GetIndex(ShopifyAdmin.Creds c, CancellationToken ct)
        {
            Index ix;
            if (Indexes.TryGetValue(c.StoreId, out ix) && DateTime.UtcNow - ix.At < IndexLife) return ix;
            var items = new List<Item>(); string after = null; bool partial = false;
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                cts.CancelAfter(TimeSpan.FromSeconds(60));   // a big catalog: what came in by then, marked partial
                while (true)
                {
                    if (items.Count >= IndexCap) { partial = true; break; }
                    ShopifyAdmin.Gql g;
                    try { g = await ShopifyAdmin.Query(c, IndexQ, new { after }, cts.Token); }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested && items.Count > 0) { partial = true; break; }
                    var conn = Conn(g, "products");
                    foreach (var n in Nodes(conn))
                    {
                        var t = S(n, "title") ?? "";
                        items.Add(new Item { Id = S(n, "id"), Title = t, Fold = Stats.Key(t), Status = (S(n, "status") ?? "").ToLowerInvariant(), At = Date(S(n, "createdAt")),
                            Inv = I(n, "totalInventory") ?? 0, Tracks = Bo(n, "tracksInventory"),
                            Skus = Nodes(Obj(n, "variants")).Select(v => SkuKey(S(v, "sku"))).Where(k => k.Length > 0).ToList() });
                    }
                    var pi = Obj(conn, "pageInfo");
                    if (!Bo(pi, "hasNextPage")) break;
                    after = S(pi, "endCursor");
                    if (string.IsNullOrEmpty(after)) break;
                    if (g.Available < 300) await Task.Delay(1500, cts.Token);   // leave Shopify's bucket room for the rest of the page
                }
            }
            ix = new Index { Items = items, Partial = partial, At = DateTime.UtcNow };
            Indexes[c.StoreId] = ix;
            return ix;
        }

        // ---------- the list ----------
        public static async Task<Dictionary<string, object>> List(StoreInfo s, ShopifyAdmin.Creds cr, Sales sales, NameValueCollection q, CancellationToken ct)
        {
            string p = Period(q["p"]), sort = q["sort"], status = (q["status"] ?? "all").ToLowerInvariant(), text = (q["q"] ?? "").Trim(), after = q["after"];
            if (sort != "top" && sort != "low" && sort != "out") sort = "new";
            if (status != "active" && status != "draft" && status != "archived") status = "all";
            if (text.Length > 80) text = text.Substring(0, 80);
            var can = await Rights(cr);
            bool own = ShopifyApp.State(s) == "linked";
            var j = D("canEdit", can.Edit, "canStock", can.Stock, "missing", can.Missing, "own", own, "reauth", own && can.Missing.Length > 0,
                      "cur", sales.Cur, "p", p, "sort", sort, "status", status, "q", text);
            j["locations"] = can.Stock ? await Places(cr, ct) : new List<Dictionary<string, object>>();
            List<Dictionary<string, object>> rows; string next = null, shopCur = null;
            if (sort == "new" && text.Length == 0)
            {
                string cursor = !string.IsNullOrEmpty(after) && CursorRx.IsMatch(after) && !after.StartsWith("o:") ? after : null;
                var g = await ShopifyAdmin.Query(cr, ListQ, new { after = cursor, query = status == "all" ? null : "status:" + status }, ct);
                var conn = Conn(g, "products");
                shopCur = S(Obj(g.Data, "shop"), "currencyCode");
                rows = Nodes(conn).Select(n => Row(n, sales, cr.Shop)).ToList();
                var pi = Obj(conn, "pageInfo");
                next = Bo(pi, "hasNextPage") ? S(pi, "endCursor") : null;
            }
            else
            {
                var ix = await GetIndex(cr, ct);
                IEnumerable<Item> all = ix.Items;
                if (status != "all") all = all.Where(x => x.Status == status);
                if (text.Length > 0)
                {
                    string f = Stats.Key(text), low = SkuKey(text);
                    all = all.Where(x => (f.Length > 0 && x.Fold.Contains(f)) || x.Skus.Any(k => k.Contains(low)));
                }
                var list = all.ToList();
                if (sort == "top" || sort == "low")
                {
                    var sc = list.ToDictionary(x => x.Id, x => Count(sales, x.Title, x.Skus));
                    list = sort == "top"
                        ? list.OrderByDescending(x => sc[x.Id].Qty).ThenByDescending(x => sc[x.Id].Orders).ThenByDescending(x => sc[x.Id].Sales).ThenByDescending(x => x.At).ToList()
                        : list.OrderBy(x => sc[x.Id].Qty).ThenBy(x => sc[x.Id].Orders).ThenByDescending(x => x.At).ToList();
                }
                else if (sort == "out")   // what ran out first, then the least left; products that don't count their stock last
                    list = list.OrderBy(x => x.Tracks ? 0 : 1).ThenBy(x => x.Tracks ? x.Inv : 0).ThenByDescending(x => x.At).ToList();
                int off = 0;
                if (after != null && after.StartsWith("o:")) int.TryParse(after.Substring(2), out off);
                if (off < 0 || off > list.Count) off = 0;
                var ids = list.Skip(off).Take(PageSize).Select(x => x.Id).ToArray();
                rows = new List<Dictionary<string, object>>();
                if (ids.Length > 0)
                {
                    var g = await ShopifyAdmin.Query(cr, NodesQ, new { ids }, ct);
                    shopCur = S(Obj(g.Data, "shop"), "currencyCode");
                    JsonElement arr;
                    var byId = new Dictionary<string, JsonElement>();
                    if (g.Data.TryGetProperty("nodes", out arr) && arr.ValueKind == JsonValueKind.Array)
                        foreach (var n in arr.EnumerateArray()) { var id = S(n, "id"); if (id != null) byId[id] = n; }
                    foreach (var id in ids) { JsonElement n; if (byId.TryGetValue(id, out n)) rows.Add(Row(n, sales, cr.Shop)); }   // a product deleted since: left out
                }
                next = off + PageSize < list.Count ? "o:" + (off + PageSize) : null;
                j["total"] = list.Count;
                if (ix.Partial) j["partial"] = true;
            }
            j["shopCur"] = shopCur ?? "";
            j["products"] = rows; j["next"] = next;
            return j;
        }

        static Dictionary<string, object> Row(JsonElement n, Sales sales, string shop)
        {
            string id = S(n, "id"), title = S(n, "title") ?? "";
            var vs = Nodes(Obj(n, "variants")).ToList();
            var prices = vs.Select(v => Money(S(v, "price"))).Where(x => x.HasValue).Select(x => x.Value).ToList();
            var cmps = vs.Select(v => Money(S(v, "compareAtPrice"))).Where(x => x.HasValue).Select(x => x.Value).ToList();
            var skus = vs.Select(v => SkuKey(S(v, "sku"))).Where(k => k.Length > 0).ToList();
            return D("id", id, "title", title, "status", (S(n, "status") ?? "").ToLowerInvariant(), "handle", S(n, "handle") ?? "", "url", S(n, "onlineStoreUrl") ?? "",
                "admin", AdminUrl(shop, id), "image", Image(n), "inv", I(n, "totalInventory"), "tracks", Bo(n, "tracksInventory"),
                "variants", I(Obj(n, "variantsCount"), "count") ?? vs.Count, "min", prices.Count > 0 ? (object)prices.Min() : null, "max", prices.Count > 0 ? (object)prices.Max() : null,
                "cmp", cmps.Count > 0 ? (object)cmps.Max() : null, "n", Numbers(Count(sales, title, skus)));
        }

        // ---------- one product, for the edit panel ----------
        internal class Var { public string Item; public bool Tracked; public int? Avail; }
        internal class Detail { public Dictionary<string, object> Json; public Dictionary<string, Var> Vars = new Dictionary<string, Var>(); }

        internal static async Task<Detail> Read(ShopifyAdmin.Creds cr, string id, string loc, CancellationToken ct)
        {
            var g = loc != null ? await ShopifyAdmin.Query(cr, DetailLocQ, new { id, loc }, ct) : await ShopifyAdmin.Query(cr, DetailQ, new { id }, ct);
            JsonElement p;
            if (!g.Data.TryGetProperty("product", out p) || p.ValueKind != JsonValueKind.Object)
            {
                if (g.Errors.Count > 0) throw new ShopifyException("Shopify: " + g.Errors[0]);
                return null;
            }
            var d = new Detail();
            var vars = new List<Dictionary<string, object>>();
            foreach (var v in Nodes(Obj(p, "variants")))
            {
                var it = Obj(v, "inventoryItem");
                var x = new Var { Item = S(it, "id"), Tracked = Bo(it, "tracked") };
                if (loc != null)
                {
                    var lv = Obj(it, "inventoryLevel");
                    if (lv.ValueKind == JsonValueKind.Object)
                    {
                        JsonElement qs;
                        x.Avail = 0;
                        if (lv.TryGetProperty("quantities", out qs) && qs.ValueKind == JsonValueKind.Array)
                            foreach (var qq in qs.EnumerateArray()) if (S(qq, "name") == "available") x.Avail = I(qq, "quantity") ?? 0;
                    }
                }
                string vid = S(v, "id");
                if (vid != null) d.Vars[vid] = x;
                var vj = D("id", vid, "title", S(v, "title") ?? "", "price", Money(S(v, "price")), "cmp", Money(S(v, "compareAtPrice")), "sku", S(v, "sku") ?? "",
                           "qty", I(v, "inventoryQuantity"), "tracked", x.Tracked);
                if (loc != null) vj["avail"] = x.Avail;   // null: this variant isn't stocked at that location
                vars.Add(vj);
            }
            string html = S(p, "descriptionHtml") ?? "";
            d.Json = D("id", S(p, "id"), "title", S(p, "title") ?? "", "status", (S(p, "status") ?? "").ToLowerInvariant(), "handle", S(p, "handle") ?? "",
                "url", S(p, "onlineStoreUrl") ?? "", "admin", AdminUrl(cr.Shop, S(p, "id")), "image", Image(p), "text", ToText(html),
                "rich", Regex.IsMatch(html, @"<(img|table|iframe|video|h[1-6]|ul|ol|a|strong|b|em|span|font)\b", RegexOptions.IgnoreCase),
                "inv", I(p, "totalInventory"), "tracks", Bo(p, "tracksInventory"), "count", I(Obj(p, "variantsCount"), "count") ?? vars.Count, "variants", vars, "loc", loc);
            return d;
        }

        public static async Task<Dictionary<string, object>> One(ShopifyAdmin.Creds cr, string id, string loc, CancellationToken ct)
        {
            if (id == null || !ProductRx.IsMatch(id)) throw new Refused(400, "bad_id", "المنتج ده مش معروف.");
            var can = await Rights(cr);
            var places = can.Stock ? await Places(cr, ct) : new List<Dictionary<string, object>>();
            loc = PickPlace(places, can.Stock ? loc : null, false);
            var d = await Read(cr, id, loc, ct);
            if (d == null) throw new Refused(404, "not_found", "المنتج ده مش موجود في Shopify (يمكن اتمسح).");
            return D("product", d.Json, "canEdit", can.Edit, "canStock", can.Stock, "locations", places, "loc", loc);
        }

        // the location for the stock: the one asked for (it must be the shop's), else the only / first one; null without locations
        static string PickPlace(List<Dictionary<string, object>> places, string loc, bool strict)
        {
            if (places.Count == 0) return null;
            if (!string.IsNullOrEmpty(loc))
            {
                if (places.Any(x => (string)x["id"] == loc)) return loc;
                throw new Refused(400, "bad_location", "الفرع ده مش من فروع متجرك على Shopify.");
            }
            if (strict && places.Count > 1) throw new Refused(400, "pick_location", "متجرك ليه أكتر من فرع: اختار الفرع اللي هتعدّل كميته.");
            return (string)places[0]["id"];
        }

        static readonly ConcurrentDictionary<int, Tuple<DateTime, List<Dictionary<string, object>>>> PlacesKept = new ConcurrentDictionary<int, Tuple<DateTime, List<Dictionary<string, object>>>>();
        static async Task<List<Dictionary<string, object>>> Places(ShopifyAdmin.Creds cr, CancellationToken ct)
        {
            Tuple<DateTime, List<Dictionary<string, object>>> k;
            if (PlacesKept.TryGetValue(cr.StoreId, out k) && DateTime.UtcNow - k.Item1 < PlacesLife) return k.Item2;
            var g = await ShopifyAdmin.Query(cr, PlacesQ, null, ct);
            var list = Nodes(Obj(g.Data, "locations")).Where(n => !(Obj(n, "isActive").ValueKind == JsonValueKind.False))
                .Select(n => D("id", S(n, "id"), "name", S(n, "name") ?? "")).Where(x => x["id"] != null).ToList();
            PlacesKept[cr.StoreId] = Tuple.Create(DateTime.UtcNow, list);
            return list;
        }

        // ---------- the edit ----------
        class Stock { public string Variant, Loc; public int Qty, From; }

        public static async Task<Dictionary<string, object>> Edit(StoreInfo s, ShopifyAdmin.Creds cr, Sales sales, Dictionary<string, object> b, CancellationToken ct)
        {
            string id = ShopJson.Str(ShopJson.At(b, "id"), 80);
            if (!ProductRx.IsMatch(id)) throw new Refused(400, "bad_id", "المنتج ده مش معروف.");
            var prod = new Dictionary<string, object> { { "id", id } };
            if (b.ContainsKey("title"))
            {
                var t = Convert.ToString(b["title"] ?? "", CultureInfo.InvariantCulture).Trim();
                if (t.Length == 0) throw new Refused(400, "bad_title", "اسم المنتج مايبقاش فاضي.");
                if (t.Length > 255) throw new Refused(400, "bad_title", "اسم المنتج طويل أوي: 255 حرف بالكتير.");
                prod["title"] = t;
            }
            if (b.ContainsKey("description"))
            {
                var t = Convert.ToString(b["description"] ?? "", CultureInfo.InvariantCulture);
                if (t.Length > 20000) throw new Refused(400, "bad_description", "الوصف طويل أوي: 20,000 حرف بالكتير.");
                prod["descriptionHtml"] = ToHtml(t);
            }
            if (b.ContainsKey("status"))
            {
                var st = ShopJson.Str(b["status"], 20).ToUpperInvariant();
                if (st != "ACTIVE" && st != "DRAFT" && st != "ARCHIVED") throw new Refused(400, "bad_status", "الحالة لازم تبقى: ظاهر، أو مسودة، أو متأرشف.");
                prod["status"] = st;
            }
            var vs = ShopJson.List(ShopJson.At(b, "variants"));
            if (vs.Count > MaxVariants) throw new Refused(400, "too_many", "أنواع كتير في مرة واحدة: " + MaxVariants + " بالكتير.");
            var prices = new List<Dictionary<string, object>>(); var stock = new List<Stock>(); var seen = new HashSet<string>();
            foreach (var o in vs)
            {
                var v = o as Dictionary<string, object>;
                string vid = v == null ? "" : ShopJson.Str(ShopJson.At(v, "id"), 80);
                if (!VariantRx.IsMatch(vid) || !seen.Add(vid)) throw new Refused(400, "bad_variant", "نوع من أنواع المنتج مش معروف.");
                var pv = new Dictionary<string, object> { { "id", vid } };
                decimal m;
                if (v.ContainsKey("price"))
                {
                    if (!TryMoney(v["price"], out m)) throw new Refused(400, "bad_price", "السعر لازم يبقى رقم، صفر أو أكتر.");
                    pv["price"] = Fmt(m);
                }
                if (v.ContainsKey("compareAtPrice"))
                {
                    if (v["compareAtPrice"] == null || ShopJson.Str(v["compareAtPrice"]) == "") pv["compareAtPrice"] = null;   // no old price any more
                    else if (!TryMoney(v["compareAtPrice"], out m)) throw new Refused(400, "bad_price", "السعر القديم لازم يبقى رقم، صفر أو أكتر (أو فاضي).");
                    else pv["compareAtPrice"] = Fmt(m);
                }
                if (pv.Count > 1) prices.Add(pv);
                if (v.ContainsKey("qty") && v["qty"] != null && ShopJson.Str(v["qty"]) != "")
                {
                    int qn, from;
                    if (!TryInt(v["qty"], out qn) || qn < 0 || qn > 1000000) throw new Refused(400, "bad_qty", "الكمية لازم تبقى رقم صحيح من 0 لحد 1,000,000.");
                    if (!v.ContainsKey("from") || !TryInt(v["from"], out from) || from < -10000000 || from > 10000000)
                        throw new Refused(400, "bad_from", "حدّث الصفحة وجرّب تاني: مش عارفين الكمية اللي كانت قدامك.");
                    var loc = ShopJson.Str(ShopJson.At(v, "loc"), 80);
                    if (loc.Length > 0 && !LocationRx.IsMatch(loc)) throw new Refused(400, "bad_location", "الفرع ده مش معروف.");
                    if (qn != from) stock.Add(new Stock { Variant = vid, Qty = qn, From = from, Loc = loc.Length > 0 ? loc : null });
                }
            }
            if (prod.Count == 1 && prices.Count == 0 && stock.Count == 0) throw new Refused(400, "nothing", "مافيش حاجة اتغيرت عشان تتحفظ.");
            var can = await Rights(cr);
            if (!can.Edit) throw new Refused(403, "read_only", "الربط ده بيقرا منتجاتك بس، مايقدرش يعدّل عليها في Shopify.");
            if (stock.Count > 0 && !can.Stock) throw new Refused(403, "no_stock", "الربط ده مايقدرش يعدّل الكميات في Shopify. عدّل السعر والاسم، أو حدّث الصلاحيات.");
            var places = stock.Count > 0 ? await Places(cr, ct) : new List<Dictionary<string, object>>();
            if (stock.Count > 0 && places.Count == 0) throw new Refused(400, "no_location", "مالقيناش فرع (Location) في متجرك على Shopify نسجّل فيه الكمية.");
            foreach (var x in stock) x.Loc = PickPlace(places, x.Loc, true);
            // the product as Shopify has it now: its variants and their inventory items come from Shopify, never from the page
            var now = await Read(cr, id, null, ct);
            if (now == null) throw new Refused(404, "not_found", "المنتج ده مش موجود في Shopify (يمكن اتمسح).");
            foreach (var pv in prices) if (!now.Vars.ContainsKey((string)pv["id"])) throw new Refused(400, "bad_variant", "نوع من الأنواع مش تبع المنتج ده. حدّث الصفحة وجرّب تاني.");
            foreach (var x in stock)
            {
                Var nv;
                if (!now.Vars.TryGetValue(x.Variant, out nv) || string.IsNullOrEmpty(nv.Item)) throw new Refused(400, "bad_variant", "نوع من الأنواع مش تبع المنتج ده. حدّث الصفحة وجرّب تاني.");
                if (!nv.Tracked) throw new Refused(400, "not_tracked", "الكمية في Shopify مش متفعّلة للنوع ده (Track quantity). فعّلها من Shopify الأول.");
            }

            var saved = new List<string>();
            try
            {
                if (prod.Count > 1)
                {
                    var g = await ShopifyAdmin.Query(cr, UpdateM, new { product = prod }, ct);
                    var e = UserErrors(g, "productUpdate");
                    if (e.Count > 0) throw Fail(400, "shopify_refused", saved, "Shopify رفضت تعديل المنتج: " + string.Join("، ", e.Select(x => x.Item1)));
                    saved.Add("product");
                }
                if (prices.Count > 0)
                {
                    var g = await ShopifyAdmin.Query(cr, PricesM, new { productId = id, variants = prices }, ct);
                    var e = UserErrors(g, "productVariantsBulkUpdate");
                    if (e.Count > 0) throw Fail(400, "shopify_refused", saved, "Shopify رفضت الأسعار: " + string.Join("، ", e.Select(x => x.Item1)));
                    saved.Add("prices");
                }
                if (stock.Count > 0)
                {
                    string key = Guid.NewGuid().ToString();
                    var input = new Dictionary<string, object> {
                        { "name", "available" }, { "reason", "correction" }, { "referenceDocumentUri", "gid://sellybot/ProductEdit/" + key },
                        { "quantities", stock.Select(x => new Dictionary<string, object> { { "inventoryItemId", now.Vars[x.Variant].Item }, { "locationId", x.Loc }, { "quantity", x.Qty }, { "changeFromQuantity", x.From } }).ToList() } };
                    var g = await ShopifyAdmin.Query(cr, StockM(key), new { input }, ct);
                    var e = UserErrors(g, "inventorySetQuantities");
                    if (e.Any(x => x.Item2 == "CHANGE_FROM_QUANTITY_STALE"))
                        throw Fail(409, "stale", saved, "الكمية اتغيرت في Shopify من ساعة ما فتحت الصفحة (يمكن اتباع منها أو حد عدّلها). افتح المنتج تاني تشوف الكمية الجديدة، وبعدين عدّل.");
                    if (e.Count > 0) throw Fail(400, "shopify_refused", saved, "Shopify رفضت الكمية: " + string.Join("، ", e.Select(x => x.Item1)));
                    saved.Add("stock");
                }
            }
            finally
            {
                if (saved.Count > 0) { Forget(s.Id); ShopifyAdmin.QueueResync(s.Id); }   // the assistant's catalog again, 30 s later (as a products/update webhook does)
            }
            // what Shopify has now
            var loc0 = stock.Count > 0 ? stock[0].Loc : null;
            var after = await Read(cr, id, loc0, ct);
            Dictionary<string, object> row = null;
            var gr = await ShopifyAdmin.Query(cr, NodesQ, new { ids = new[] { id } }, ct);
            JsonElement arr;
            if (gr.Data.TryGetProperty("nodes", out arr) && arr.ValueKind == JsonValueKind.Array)
                foreach (var n in arr.EnumerateArray()) if (S(n, "id") == id) row = Row(n, sales, cr.Shop);
            return D("ok", true, "saved", saved, "product", row, "detail", after != null ? after.Json : null);
        }

        static Refused Fail(int status, string code, List<string> saved, string why)
        {
            if (saved.Count == 0) return new Refused(status, code, why);
            var names = saved.Select(x => x == "product" ? "الاسم والوصف والحالة" : x == "prices" ? "الأسعار" : "الكميات");
            return new Refused(status, code, "اتحفظ " + string.Join(" و", names) + "، بس " + why);
        }

        static List<Tuple<string, string>> UserErrors(ShopifyAdmin.Gql g, string field)
        {
            var list = new List<Tuple<string, string>>();
            JsonElement r, e;
            if (g.Data.TryGetProperty(field, out r) && r.ValueKind == JsonValueKind.Object)
            {
                if (r.TryGetProperty("userErrors", out e) && e.ValueKind == JsonValueKind.Array)
                    foreach (var x in e.EnumerateArray()) list.Add(Tuple.Create(S(x, "message") ?? "error", S(x, "code") ?? ""));
            }
            else list.Add(Tuple.Create(g.Errors.Count > 0 ? g.Errors[0] : "مافيش رد", "graphql"));   // the mutation itself refused (access denied …)
            return list;
        }

        // ---------- helpers ----------
        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        static string S(JsonElement e, string name)
        {
            JsonElement v;
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out v)) return null;
            return v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Number ? v.GetRawText() : null;
        }
        static int? I(JsonElement e, string name)
        {
            JsonElement v; long n;
            if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out v) || v.ValueKind != JsonValueKind.Number || !v.TryGetInt64(out n)) return null;
            return n > int.MaxValue ? int.MaxValue : n < int.MinValue ? int.MinValue : (int)n;
        }
        static bool Bo(JsonElement e, string name) { JsonElement v; return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out v) && v.ValueKind == JsonValueKind.True; }
        static JsonElement Obj(JsonElement e, string name) { JsonElement v; return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out v) ? v : default(JsonElement); }
        static IEnumerable<JsonElement> Nodes(JsonElement conn)
        {
            JsonElement n;
            if (conn.ValueKind == JsonValueKind.Object && conn.TryGetProperty("nodes", out n) && n.ValueKind == JsonValueKind.Array)
                foreach (var x in n.EnumerateArray()) if (x.ValueKind == JsonValueKind.Object) yield return x;
        }
        // a connection the token may not read comes back null with an error ("access denied")
        static JsonElement Conn(ShopifyAdmin.Gql g, string name)
        {
            var c = Obj(g.Data, name);
            if (c.ValueKind != JsonValueKind.Object) throw new ShopifyException("Shopify: " + (g.Errors.Count > 0 ? g.Errors[0] : "مافيش منتجات"));
            return c;
        }
        static string Image(JsonElement p) { return S(Obj(Obj(Obj(p, "featuredMedia"), "preview"), "image"), "url") ?? ""; }
        static DateTime Date(string iso) { DateTime d; return DateTime.TryParse(iso ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out d) ? d : DateTime.MinValue; }
        static decimal? Money(string raw) { decimal d; return raw != null && decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out d) ? d : (decimal?)null; }
        static string Fmt(decimal d) { return d.ToString("0.00", CultureInfo.InvariantCulture); }
        static string AdminUrl(string shop, string gid)
        {
            var m = Regex.Match(gid ?? "", @"/(\d+)$");
            var h = (shop ?? "").Replace(".myshopify.com", "");
            return m.Success && h.Length > 0 ? "https://admin.shopify.com/store/" + h + "/products/" + m.Groups[1].Value : "";
        }
        internal static bool TryMoney(object v, out decimal d)
        {
            d = 0;
            if (v == null || v is bool) return false;
            var t = ShopJson.Digits(Convert.ToString(v, CultureInfo.InvariantCulture).Trim()).Replace(",", "");
            if (!Regex.IsMatch(t, @"^\d{1,9}(\.\d{1,2})?$")) return false;   // 0 … 999,999,999.99, two decimals at most
            return decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out d);
        }
        internal static bool TryInt(object v, out int n)
        {
            n = 0;
            if (v == null || v is bool) return false;
            var t = ShopJson.Digits(Convert.ToString(v, CultureInfo.InvariantCulture).Trim());
            return Regex.IsMatch(t, @"^-?\d{1,9}$") && int.TryParse(t, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
        }
        // Shopify's description as text for the edit box, and the owner's text back as paragraphs
        internal static string ToText(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";
            var t = Regex.Replace(html, @"<(script|style)[\s\S]*?</\1>", "", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"</(p|div|h[1-6]|li|tr|ul|ol)>", "\n\n", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<li[^>]*>", "• ", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, "<[^>]+>", "");
            t = HttpUtility.HtmlDecode(t).Replace("\r", "");
            t = Regex.Replace(t, @"[ \t]+\n", "\n");
            t = Regex.Replace(t, @"\n{3,}", "\n\n");
            return t.Trim();
        }
        internal static string ToHtml(string text)
        {
            text = (text ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Trim();
            if (text.Length == 0) return "";
            return string.Concat(Regex.Split(text, @"\n[ \t]*\n").Select(p => p.Trim()).Where(p => p.Length > 0)
                .Select(p => "<p>" + string.Join("<br>", p.Split('\n').Select(l => HttpUtility.HtmlEncode(l.Trim()))) + "</p>"));
        }
    }

    public class ShopifyProductsHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                bool post = req.HttpMethod == "POST";
                if (!post && req.HttpMethod != "GET") { Web.Error(res, 405, "method_not_allowed"); return; }
                StoreInfo s; ShopifyAdmin.Creds cr; ShopifyProducts.Sales sales; Dictionary<string, object> b = null;
                // the database only for this part: no connection held while Shopify answers (the load rule, 030d7fa)
                using (var c = Db.Open())
                {
                    s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (post && !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    if (!PlanGate.Allows(c, s, "shopify")) { PlanGate.Deny(res, c, s, "shopify"); return; }
                    cr = ShopifyAdmin.For(s);
                    if (cr == null) { Web.Error(res, 409, "not_linked", "منتجاتك بتظهر هنا بعد الربط الكامل مع Shopify. اربط متجرك من تاب «الربط»."); return; }
                    if (!Web.Allow((post ? "shprod-post:" : "shprod-get:") + s.Id, post ? 200 : 900, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "طلبات كتير، استنى شوية وجرّب تاني."); return; }
                    if (post) b = Web.Body(req, 300000);
                    string p = post ? ShopifyProducts.Period(ShopJson.Str(ShopJson.At(b, "p"), 5)) : ShopifyProducts.Period(req.QueryString["p"]);
                    sales = ShopifyProducts.LoadSales(c, s.Id, p);
                }
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90)))
                {
                    if (!post)
                    {
                        var id = req.QueryString["id"];
                        Web.Json(res, 200, !string.IsNullOrEmpty(id) ? await ShopifyProducts.One(cr, id, req.QueryString["loc"], cts.Token) : await ShopifyProducts.List(s, cr, sales, req.QueryString, cts.Token));
                        return;
                    }
                    var a = ShopJson.Str(ShopJson.At(b, "action"), 20);
                    if (a == "edit") { Web.Json(res, 200, await ShopifyProducts.Edit(s, cr, sales, b, cts.Token)); return; }
                    if (a == "reauth")
                    {
                        if (ShopifyApp.State(s) != "linked") { Web.Error(res, 409, "not_own_app", "تحديث الصلاحيات بيشتغل مع أبلكيشن Sellybot على Shopify. اطلبه من تاب «الربط»."); return; }
                        if (!Web.Allow("shprod-reauth:" + s.Id, 20, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية."); return; }
                        Web.Json(res, 200, new Dictionary<string, object> { { "url", ShopifyApp.ReauthUrl(s, WaAccount.Origin(req)) } });
                        return;
                    }
                    Web.Error(res, 400, "bad_request");
                }
            }
            catch (ShopifyProducts.Refused ex) { Web.Error(res, ex.Status, ex.Code, ex.Message); }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (ShopifyException ex) { Web.Error(res, 502, "shopify", ex.Message); }
            catch (OperationCanceledException) { if (!res.HeadersWritten) Web.Error(res, 504, "timeout", "Shopify اتأخرت في الرد. جرّب تاني كمان شوية."); }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }
    }
}
