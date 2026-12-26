// Shopify / EasyOrders / WooCommerce orders (the user, 2026-12-07):
//   ExtInvoices: the invoice the customer gets in the «اتأكد» reply after «1». The order as the store system gives it at that
//     moment (EasyOrders and WooCommerce read it back anyway; Shopify is asked once), kept here as it was, behind a secret token,
//     and drawn like «متجري»'s invoice (ShopInvoice.Css, the same «اطبع» / «نزّلها صورة» / «نزّلها PDF»). Stores.ExtInvOn.
//   ExtShip: «📦 أوردرك … اتشحن» with the tracking number and the company, once per order (ExtShipTells), when a tracking number
//     becomes known: Shopify's fulfilment (orders/fulfilled, orders/partially_fulfilled, and the 3-hourly pull), or a parcel that
//     «🚚 شركات الشحن» starts following (CarrierOuter.Watch). Stores.ExtShipOn. EasyOrders gives no tracking number of its own, and
//     its «خرج للتوصيل» already has the delivery-day message (Delivery.cs).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public static class ExtInvoices
    {
        const string Schema = @"
IF OBJECT_ID('dbo.ExtInvoices') IS NULL
BEGIN
  CREATE TABLE dbo.ExtInvoices(Id BIGINT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Src NVARCHAR(10) NOT NULL,
    OrderId NVARCHAR(64) NOT NULL, Token CHAR(32) NOT NULL, Body NVARCHAR(MAX) NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_ExtInvoices_Order ON dbo.ExtInvoices(StoreId, Src, OrderId);
  CREATE UNIQUE INDEX UX_ExtInvoices_Token ON dbo.ExtInvoices(Token);
END
IF OBJECT_ID('dbo.ExtShipTells') IS NULL
  CREATE TABLE dbo.ExtShipTells(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Src NVARCHAR(10) NOT NULL, OrderId NVARCHAR(64) NOT NULL,
    Tracking NVARCHAR(80) NULL, Company NVARCHAR(60) NULL, Status NVARCHAR(10) NOT NULL, Note NVARCHAR(300) NULL, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY(StoreId, Src, OrderId));";
        static volatile bool ready;
        internal static void Ensure(SqlConnection c) { if (ready) return; using (var cmd = Db.Cmd(c, Schema)) cmd.ExecuteNonQuery(); ready = true; }

        // ---------- what an invoice holds (the same for the three systems) ----------
        class Line { public string N, O; public decimal Q, P; }
        class Inv
        {
            public string No, Name, Phone, Addr, Pay, Cur; public DateTime At = DateTime.UtcNow; public List<Line> Lines = new List<Line>(); public decimal Ship, Disc, Total; public decimal? Sub;
            public Dictionary<string, object> Json()
            {
                return new Dictionary<string, object> { { "no", No }, { "at", At.ToString("o", CultureInfo.InvariantCulture) }, { "name", Name ?? "" }, { "phone", Phone ?? "" }, { "addr", Addr ?? "" }, { "pay", Pay ?? "" }, { "cur", Cur ?? "" },
                    { "ship", Ship }, { "disc", Disc }, { "total", Total }, { "sub", Sub ?? Lines.Sum(l => l.P * l.Q) },
                    { "lines", Lines.Take(200).Select(l => new Dictionary<string, object> { { "n", l.N ?? "" }, { "o", l.O ?? "" }, { "q", l.Q }, { "p", l.P } }).ToList() } };
            }
        }
        static string J(JsonElement e, string k) { return EasyOrders.Str(e, k); }
        static decimal D(JsonElement e, string k) { return EasyOrders.Num(e, k) ?? 0; }
        static JsonElement? O(JsonElement e, string k) { JsonElement x; return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out x) && x.ValueKind == JsonValueKind.Object ? x : (JsonElement?)null; }
        static string Join(params string[] parts) { return string.Join("، ", parts.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim())); }
        static DateTime When(string iso) { DateTime t; return DateTime.TryParse(iso ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t) ? t : DateTime.UtcNow; }
        static string PayName(string p) { var x = (p ?? "").Trim().ToLowerInvariant(); return x == "cod" || x == "cash_on_delivery" || x.Contains("cash") ? "كاش عند الاستلام" : (p ?? "").Trim(); }

        // EasyOrders (the order EoConfirm.Act just read): name, the lines with their options, shipping, the total
        public static string FromEo(SqlConnection c, StoreInfo s, string orderId, string name, JsonElement o)
        {
            var v = new Inv { No = name, Name = J(o, "full_name"), Phone = J(o, "phone"), Addr = Join(J(o, "address"), J(o, "government")), Pay = PayName(J(o, "payment_method")), At = When(J(o, "created_at")), Ship = D(o, "shipping_cost"), Total = D(o, "total_cost") };
            foreach (var li in EasyOrders.Arr(o, "cart_items"))
            {
                var pr = O(li, "product"); var va = O(li, "variant");
                var props = va == null ? new List<string>() : EasyOrders.Arr(va.Value, "variation_props").Select(x => ((J(x, "variation") ?? "") + " " + (J(x, "variation_prop") ?? "")).Trim()).Where(x => x.Length > 0).ToList();
                decimal q = EasyOrders.Num(li, "quantity") ?? 1, p = EasyOrders.Num(li, "price") ?? (pr == null ? 0 : D(pr.Value, "price"));
                v.Lines.Add(new Line { N = pr == null ? "منتج" : (J(pr.Value, "name") ?? "منتج"), O = string.Join("، ", props), Q = q, P = p });
            }
            v.Disc = Math.Max(0, v.Lines.Sum(l => l.P * l.Q) + v.Ship - v.Total);   // what the lines and shipping don't explain: a discount
            return Save(c, s, "eo", orderId, v);
        }

        // WooCommerce (the order WooConfirm.Act just read): the lines before the discount, the discount, shipping, the total
        public static string FromWoo(SqlConnection c, StoreInfo s, string orderId, string name, JsonElement o)
        {
            var bi = O(o, "billing"); var sh = O(o, "shipping");
            Func<JsonElement?, string, string> g = (x, k) => x == null ? null : J(x.Value, k);
            var v = new Inv { No = name, Name = ((g(bi, "first_name") ?? "") + " " + (g(bi, "last_name") ?? "")).Trim(), Phone = g(bi, "phone") ?? g(sh, "phone"), Pay = J(o, "payment_method_title") ?? PayName(J(o, "payment_method")), Cur = J(o, "currency"),
                At = When(J(o, "date_created_gmt") ?? J(o, "date_created")), Ship = D(o, "shipping_total"), Disc = D(o, "discount_total"), Total = D(o, "total") };
            v.Addr = Join(g(sh, "address_1") ?? g(bi, "address_1"), g(sh, "address_2") ?? g(bi, "address_2"), g(sh, "city") ?? g(bi, "city"));
            foreach (var li in EasyOrders.Arr(o, "line_items"))
            {
                decimal q = EasyOrders.Num(li, "quantity") ?? 1, sub = EasyOrders.Num(li, "subtotal") ?? EasyOrders.Num(li, "total") ?? 0;
                var props = EasyOrders.Arr(li, "meta_data").Where(m => !(J(m, "key") ?? "").StartsWith("_")).Select(m => (WooCommerce.Plain(J(m, "display_key") ?? J(m, "key")) + ": " + WooCommerce.Plain(J(m, "display_value") ?? J(m, "value"))).Trim(' ', ':')).Where(x => x.Length > 0 && x.Length < 80).Take(4).ToList();
                string title = WooCommerce.Plain(J(li, "name")); if (props.Count > 0 && title.Contains(" - ")) props.Clear();
                v.Lines.Add(new Line { N = title.Length > 0 ? title : "منتج", O = string.Join("، ", props), Q = q, P = q > 0 ? Math.Round(sub / q, 2) : sub });
            }
            v.Sub = v.Lines.Sum(l => l.P * l.Q);
            return Save(c, s, "wc", orderId, v);
        }

        // Shopify: asked once at «1» (the orders/create webhook gave no prices); empty name or address when the app may not read them
        public static async Task<string> FromShopify(SqlConnection c, StoreInfo s, long orderId, string name)
        {
            var creds = ShopifyAdmin.For(s); if (creds == null) return null;
            const string q = "query($id:ID!){ order(id:$id) { name createdAt currencyCode paymentGatewayNames shippingAddress { name address1 address2 city phone } billingAddress { name phone } " +
                "lineItems(first:100) { nodes { title variantTitle quantity originalUnitPriceSet { shopMoney { amount } } } } subtotalPriceSet { shopMoney { amount } } " +
                "totalShippingPriceSet { shopMoney { amount } } totalDiscountsSet { shopMoney { amount } } totalPriceSet { shopMoney { amount } } } }";
            ShopifyAdmin.Gql g;
            try { g = await ShopifyAdmin.Query(creds, q, new { id = "gid://shopify/Order/" + orderId.ToString(CultureInfo.InvariantCulture) }, CancellationToken.None); }
            catch (Exception ex) { Log.Error(ex); return null; }
            JsonElement o; if (g.Data.ValueKind != JsonValueKind.Object || !g.Data.TryGetProperty("order", out o) || o.ValueKind != JsonValueKind.Object) return null;
            Func<string, decimal> money = k => { var x = O(o, k); var m = x == null ? null : O(x.Value, "shopMoney"); return m == null ? 0 : D(m.Value, "amount"); };
            var sa = O(o, "shippingAddress"); var ba = O(o, "billingAddress"); Func<JsonElement?, string, string> f = (x, k) => x == null ? null : J(x.Value, k);
            var gw = EasyOrders.Arr(o, "paymentGatewayNames").Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : "").FirstOrDefault(x => x.Length > 0);
            var v = new Inv { No = J(o, "name") ?? name, At = When(J(o, "createdAt")), Cur = J(o, "currencyCode"), Name = f(sa, "name") ?? f(ba, "name"), Phone = f(sa, "phone") ?? f(ba, "phone"),
                Addr = Join(f(sa, "address1"), f(sa, "address2"), f(sa, "city")), Pay = PayName(gw), Ship = money("totalShippingPriceSet"), Disc = money("totalDiscountsSet"), Total = money("totalPriceSet"), Sub = money("subtotalPriceSet") + money("totalDiscountsSet") };
            var li = O(o, "lineItems");
            if (li != null) foreach (var n in EasyOrders.Arr(li.Value, "nodes"))
                {
                    var up = O(n, "originalUnitPriceSet"); var sm = up == null ? null : O(up.Value, "shopMoney");
                    string vt = J(n, "variantTitle"); v.Lines.Add(new Line { N = J(n, "title") ?? "منتج", O = vt == "Default Title" ? "" : vt, Q = EasyOrders.Num(n, "quantity") ?? 1, P = sm == null ? 0 : D(sm.Value, "amount") });
                }
            return Save(c, s, "shopify", orderId.ToString(CultureInfo.InvariantCulture), v);
        }

        // kept once per order (a second «1» gets the same link); the link, or null
        static string Save(SqlConnection c, StoreInfo s, string src, string orderId, Inv v)
        {
            try
            {
                Ensure(c);
                using (var cmd = Db.Cmd(c, "SELECT Token FROM dbo.ExtInvoices WHERE StoreId=@s AND Src=@x AND OrderId=@o", "@s", s.Id, "@x", src, "@o", orderId))
                { var had = cmd.ExecuteScalar() as string; if (had != null) return Invoices.Base + "?x=" + had.Trim(); }
                var b = new byte[16]; using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b); string token = string.Concat(b.Select(x => x.ToString("x2")));
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.ExtInvoices(StoreId, Src, OrderId, Token, Body) VALUES(@s, @x, @o, @t, @b)", "@s", s.Id, "@x", src, "@o", orderId, "@t", token, "@b", Web.Js.Serialize(v.Json()))) cmd.ExecuteNonQuery();
                return Invoices.Base + "?x=" + token;
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)   // the same «1» twice at once: the other one's
            {
                using (var cmd = Db.Cmd(c, "SELECT Token FROM dbo.ExtInvoices WHERE StoreId=@s AND Src=@x AND OrderId=@o", "@s", s.Id, "@x", src, "@o", orderId)) { var had = cmd.ExecuteScalar() as string; return had == null ? null : Invoices.Base + "?x=" + had.Trim(); }
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // ---------- the page (api/invoice.ashx?x=) ----------
        static string H(string v) { return HttpUtility.HtmlEncode(v ?? ""); }
        static string B(string v) { return "<bdi>" + H(v) + "</bdi>"; }
        public static bool Write(SqlConnection c, string token, HttpResponse res)
        {
            Ensure(c); int storeId; string body;
            using (var cmd = Db.Cmd(c, "SELECT StoreId, Body FROM dbo.ExtInvoices WHERE Token=@t", "@t", token))
            using (var r = cmd.ExecuteReader()) { if (!r.Read()) return false; storeId = r.GetInt32(0); body = r.GetString(1); }
            var s = Db.StoreById(c, storeId); if (s == null) return false;
            var v = ShopJson.Obj(body); string cur = ShopJson.Str(ShopJson.At(v, "cur"), 10).ToUpperInvariant();
            Func<decimal, string> M = x => cur.Length == 0 || cur == "EGP" ? ShopOrders.Money(x) : x.ToString(x == Math.Floor(x) ? "#,0" : "#,0.##", CultureInfo.InvariantCulture) + " " + cur;
            Func<string, decimal> N = k => ShopJson.Dec(ShopJson.At(v, k));
            string no = ShopJson.Str(ShopJson.At(v, "no"), 40), store = s.Name ?? "";
            DateTime at; if (!DateTime.TryParse(ShopJson.Str(ShopJson.At(v, "at"), 40), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at)) at = DateTime.UtcNow;
            var h = new StringBuilder("<div class=\"pg inv\" dir=\"rtl\" lang=\"ar\" data-no=\"").Append(H(System.Text.RegularExpressions.Regex.Replace(no, "[^A-Za-z0-9-]", ""))).Append("\"><div class=\"top\"><div class=\"who\"><div><h1>").Append(B(store)).Append("</h1>");
            if (!string.IsNullOrEmpty(s.WaNumber)) h.Append("<span class=\"num\">").Append(H(ShopOrders.Local(s.WaNumber))).Append("</span>");
            h.Append("</div></div><div class=\"meta\"><b>فاتورة</b>أوردر <span class=\"num\">").Append(H(no)).Append("</span><br><span class=\"num\">").Append(Carriers.Cairo(at).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append("</span></div></div>");
            h.Append("<div class=\"pp\"><div class=\"box\"><h3>العميل</h3><b>").Append(B(ShopJson.Str(ShopJson.At(v, "name"), 120))).Append("</b><br><span class=\"num\">").Append(H(ShopJson.Str(ShopJson.At(v, "phone"), 30))).Append("</span></div>");
            string addr = ShopJson.Str(ShopJson.At(v, "addr"), 400); if (addr.Length > 0) h.Append("<div class=\"box\"><h3>التوصيل لـ</h3>").Append(B(addr)).Append("</div>");
            h.Append("</div><table><thead><tr><th>المنتج</th><th class=\"q\">الكمية</th><th class=\"m\">سعر القطعة</th><th class=\"m\">الإجمالي</th></tr></thead><tbody>");
            foreach (var l in ShopJson.List(ShopJson.At(v, "lines")).OfType<Dictionary<string, object>>())
            {
                decimal q = ShopJson.Dec(ShopJson.At(l, "q")), p = ShopJson.Dec(ShopJson.At(l, "p")); string o = ShopJson.Str(ShopJson.At(l, "o"), 200);
                h.Append("<tr><td>").Append(B(ShopJson.Str(ShopJson.At(l, "n"), 200))).Append(o.Length > 0 ? "<small>" + B(o) + "</small>" : "").Append("</td><td class=\"q num\">").Append(q.ToString("0.##", CultureInfo.InvariantCulture))
                 .Append("</td><td class=\"m\">").Append(H(M(p))).Append("</td><td class=\"m\">").Append(H(M(p * q))).Append("</td></tr>");
            }
            h.Append("</tbody></table><table class=\"tot\"><tr><td>المنتجات</td><td>").Append(H(M(N("sub")))).Append("</td></tr>");
            if (N("disc") > 0) h.Append("<tr><td>خصم</td><td>−").Append(H(M(N("disc")))).Append("</td></tr>");
            h.Append("<tr><td>الشحن</td><td>").Append(N("ship") > 0 ? H(M(N("ship"))) : "مجاني").Append("</td></tr><tr class=\"b\"><td>الإجمالي</td><td>").Append(H(M(N("total")))).Append("</td></tr></table>");
            string pay = ShopJson.Str(ShopJson.At(v, "pay"), 80); if (pay.Length > 0) h.Append("<div class=\"notes\"><p><b>الدفع: </b>").Append(H(pay)).Append("</p></div>");
            h.Append("<p class=\"foot\">").Append(B(store)).Append("</p></div>");
            res.ContentType = "text/html; charset=utf-8";
            res.Write(Invoices.Page("فاتورة أوردر " + no + " · " + store, "<style>" + ShopInvoice.Css + "</style><script src=\"../shop-admin/invoice.js?v=20261126a\" defer></script>", h.ToString()));
            return true;
        }
    }

    // «📦 أوردرك … اتشحن» for Shopify / EasyOrders / WooCommerce orders: once per order, when its tracking number is known
    public static class ExtShip
    {
        public static bool Told(SqlConnection c, int storeId, string src, string orderId)
        {
            ExtInvoices.Ensure(c);
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.ExtShipTells WHERE StoreId=@s AND Src=@x AND OrderId=@o", "@s", storeId, "@x", src, "@o", Cut(orderId, 64))) return (int)cmd.ExecuteScalar() > 0;
        }
        public static async Task Tell(SqlConnection c, StoreInfo s, string src, string orderId, string orderName, string phone, string tracking, string company, string url)
        {
            try
            {
                if (s == null || !s.ExtShipOn || string.IsNullOrWhiteSpace(phone) || string.IsNullOrWhiteSpace(orderId)) return;
                ExtInvoices.Ensure(c);
                // never an old order (a store that just turned this on, a pull that read back last week's): over 10 days, or already
                // delivered / cancelled / returned in «زبايني», is left alone
                using (var cmd = Db.Cmd(c, "SELECT TOP 1 CASE WHEN OrderedAt < DATEADD(DAY,-10,SYSUTCDATETIME()) OR Status IN ('delivered','cancelled','returned') THEN 1 ELSE 0 END FROM dbo.CrmOrders WHERE StoreId=@s AND Source=@x AND OrderId=@o", "@s", s.Id, "@x", src, "@o", Cut(orderId, 64)))
                { var old = cmd.ExecuteScalar(); if (old != null && Convert.ToInt32(old) == 1) return; }
                string why = WaNotify.CantSend(c, s) ?? (Billing.Expired(s) ? "الباقة خلصت" : null);
                // claimed: one message per order, whichever way its number came first
                try { using (var cmd = Db.Cmd(c, "INSERT INTO dbo.ExtShipTells(StoreId, Src, OrderId, Tracking, Company, Status, Note) VALUES(@s, @x, @o, @t, @co, @st, @n)", "@s", s.Id, "@x", src, "@o", Cut(orderId, 64), "@t", (object)Cut(tracking, 80) ?? DBNull.Value, "@co", (object)Cut(company, 60) ?? DBNull.Value, "@st", why == null ? "sent" : "skipped", "@n", (object)why ?? DBNull.Value)) cmd.ExecuteNonQuery(); }
                catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return; }
                if (why != null) return;
                var t = new StringBuilder("📦 أوردرك ").Append(orderName ?? "").Append(" من *").Append(s.Name).Append("* اتشحن.");
                if (!string.IsNullOrWhiteSpace(tracking)) t.Append("\nرقم التتبع: *").Append(tracking.Trim()).Append("*").Append(string.IsNullOrWhiteSpace(company) ? "" : " (" + company.Trim() + ")");
                if (!string.IsNullOrWhiteSpace(url) && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) t.Append("\nالمتابعة من هنا: ").Append(url.Trim());   // no gendered verb (Carts.StopLine)
                var err = await WaNotify.ToCustomer(c, s, phone, t.ToString(), "sb-ext-ship-" + src + "-" + orderId);
                if (err != null) using (var cmd = Db.Cmd(c, "UPDATE dbo.ExtShipTells SET Status='failed', Note=@n WHERE StoreId=@s AND Src=@x AND OrderId=@o", "@n", Cut(err, 300), "@s", s.Id, "@x", src, "@o", Cut(orderId, 64))) cmd.ExecuteNonQuery();
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        static string Cut(string v, int n) { return v == null ? null : v.Length > n ? v.Substring(0, n) : v; }

        // Shopify's orders/fulfilled and orders/partially_fulfilled (the REST order): its last fulfilment with a tracking number
        public static void OnShopify(StoreInfo s, byte[] body)
        {
            if (s == null || !s.ExtShipOn) return;
            try
            {
                JsonElement o; using (var doc = JsonDocument.Parse(body)) o = doc.RootElement.Clone();
                Func<JsonElement, string, JsonElement?> obj = (e, k) => { JsonElement x; return e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out x) && x.ValueKind == JsonValueKind.Object ? x : (JsonElement?)null; };
                Func<JsonElement?, string, string> str = (e, k) => e == null ? null : EasyOrders.Str(e.Value, k);
                var sa = obj(o, "shipping_address"); var ba = obj(o, "billing_address"); var cu = obj(o, "customer");
                string country = str(sa, "country_code") ?? str(ba, "country_code"), id = EasyOrders.Str(o, "id"), name = EasyOrders.Str(o, "name");
                string phone = new[] { str(sa, "phone"), EasyOrders.Str(o, "phone"), str(ba, "phone"), str(cu, "phone") }.Select(p => OrderConfirm.Phone(p, country)).FirstOrDefault(p => p != null);
                var fs = EasyOrders.Arr(o, "fulfillments").Where(f => (EasyOrders.Str(f, "status") ?? "") != "cancelled").ToList();
                var one = fs.LastOrDefault(f => !string.IsNullOrWhiteSpace(EasyOrders.Str(f, "tracking_number"))); if (one.ValueKind == JsonValueKind.Undefined && fs.Count > 0) one = fs[fs.Count - 1];
                if (id == null || one.ValueKind == JsonValueKind.Undefined) return;
                string tr = EasyOrders.Str(one, "tracking_number"), co = EasyOrders.Str(one, "tracking_company"), url = EasyOrders.Str(one, "tracking_url"); int sid = s.Id;
                System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct => { using (var c = Db.Open()) await Tell(c, Db.StoreById(c, sid), "shopify", id, name, phone, tr, co, url); });
            }
            catch (Exception ex) { Log.Error(ex); }
        }
    }
}
