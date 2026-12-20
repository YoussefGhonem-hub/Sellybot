// Zid's orders, after the link (the user, 2026-12-20): four things fed by two webhooks families and one pull.
//  * The confirmation on WhatsApp: ZidSide for AppConfirm.cs (off until the owner turns it on). «1» = a comment on the order, «2» = cancelled there.
//  * «📦 اتشحن» with the tracking number (ExtShip): the order became indelivery.
//  * The abandoned cart (Carts.cs, the same switch, delay and coupon as Shopify): Zid calls a cart abandoned after 10 quiet minutes.
//    Its products, and whether it was bought meanwhile, are read right before the reminder goes out. Needs the abandoned carts scope.
//  * «زبايني»: every order by webhook, the old ones (newest 4,000) after linking, and what changed since with each sync.
// A webhook only names the order: the order itself is read from Zid (the webhook's copy is used when Zid doesn't answer).
// Calls: GET /managers/store/orders/{id}/view, POST .../{id}/add-order-comment {comment, 100 letters}, POST .../{id}/change-order-status {order_status},
// GET /managers/store/orders, GET /managers/store/abandoned-carts[/{id}].
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static partial class Zid
    {
        const int OldDays = 10, PullPages = 40;
        static string Code(JsonElement o) { return (Str(Prop(o, "order_status"), "code") ?? "").ToLowerInvariant(); }
        static string PayCode(JsonElement o) { return (Str(Prop(Prop(o, "payment"), "method"), "code") ?? "").ToLowerInvariant(); }
        static bool IsCod(JsonElement o) { string p = PayCode(o); return p == "zid_cod" || p == "cod"; }
        // "966500000005", whole with its country; a short one is taken as Saudi
        static string PhoneOf(string raw)
        {
            string d = Regex.Replace(ShopifyAdmin.ToLatinDigits(raw ?? ""), @"\D", ""); if (d.Length < 7) return null;
            return d.Length > 10 && d[0] != '0' ? OrderConfirm.Phone("+" + d, null) : OrderConfirm.Phone(raw, "SA");
        }
        static string Https(string u) { return u != null && u.Length <= 800 && Regex.IsMatch(u, @"^https://\S+$") ? u : null; }
        static string City(JsonElement o) { return Text(Prop(Prop(Prop(o, "shipping"), "address"), "city"), "name"); }
        static string Line(JsonElement p)
        {
            var opts = Arr(p, "options").Select(x => ((Text(x, "name") ?? "") + " " + (Text(x, "value") ?? "")).Trim()).Where(x => x.Length > 0 && x.Length < 80).Take(4).ToList(); var q = Num(p, "quantity") ?? 1;
            return (Text(p, "name") ?? "منتج") + (opts.Count > 0 ? " (" + string.Join("، ", opts) + ")" : "") + (q > 1 ? " × " + q.ToString("0", CultureInfo.InvariantCulture) : "");
        }

        static AppOrder ToOrder(JsonElement j)
        {
            var cu = Prop(j, "customer"); var ad = Prop(Prop(j, "shipping"), "address"); string st = Code(j), id = Str(j, "id");
            var o = new AppOrder { Id = id, No = id, StatusText = StatusText(j), Cod = IsCod(j), At = When(j), Open = st == "new" || st == "preparing", First = (Text(cu, "name") ?? "").Split(' ')[0],
                Phone = PhoneOf(Str(cu, "mobile")), Link = Https(Str(j, "order_url")) };
            var total = Num(j, "order_total"); if (total != null) o.Total = EasyOrders.Money(Math.Round(total.Value, 2), WooCommerce.CurText(Str(j, "currency_code")));
            o.Address = string.Join("، ", new[] { Text(ad, "street"), Text(ad, "district"), City(j) }.Where(x => x != null).Distinct());
            if (o.Address.Length == 0) o.Address = Text(ad, "formatted_address");
            foreach (var p in Arr(j, "products").Take(15)) o.Items.Add(Line(p));
            return o;
        }
        static async Task<JsonElement> View(int storeId, string id) { return Prop(await Call(storeId, HttpMethod.Get, "/managers/store/orders/" + Uri.EscapeDataString(id) + "/view"), "order"); }
        internal static async Task<AppOrder> ReadOrder(int storeId, string id)
        {
            var j = await View(storeId, id); if (j.ValueKind != JsonValueKind.Object) throw new ZidException("Zid رجّع رد مش مفهوم.");
            return ToOrder(j);
        }
        internal static Task NoteOrder(int storeId, string id, string note) { return Call(storeId, HttpMethod.Post, "/managers/store/orders/" + Uri.EscapeDataString(id) + "/add-order-comment", new Dictionary<string, object> { { "comment", Cut(note, 100) } }); }
        internal static Task CancelOrder(int storeId, string id, string note) { return Call(storeId, HttpMethod.Post, "/managers/store/orders/" + Uri.EscapeDataString(id) + "/change-order-status", new Dictionary<string, object> { { "order_status", "cancelled" }, { "comment", Cut(note, 100) } }); }

        // ---------- the webhooks ----------
        // true = the products have to be read again too (an order takes from the stock, a cancelled one gives it back)
        internal static bool Event(SqlConnection c, StoreInfo s, string ev, JsonElement body)
        {
            if (ev.StartsWith("abandoned_cart.", StringComparison.Ordinal)) { CartEvent(c, s, ev, body); return false; }
            if (!ev.StartsWith("order.", StringComparison.Ordinal)) return true;
            var copy = Prop(body, "order").ValueKind == JsonValueKind.Object ? Prop(body, "order") : body; string id = Str(copy, "id"), st = Code(copy); int sid = s.Id;
            if (id != null && Regex.IsMatch(id, @"^\d{1,18}$")) HostingEnvironment.QueueBackgroundWorkItem(ct => OnOrder(sid, ev, id, copy, ct));
            return ev == "order.create" || st == "cancelled" || st == "canceled" || st == "reversed";
        }
        static async Task OnOrder(int storeId, string ev, string id, JsonElement copy, CancellationToken ct)
        {
            try
            {
                JsonElement j;
                try { j = await View(storeId, id); } catch (ZidException ex) when (ex.Status != 404 && !ex.Gone) { j = copy; }
                if (Str(j, "id") == null) j = copy;
                var o = ToOrder(j); bool shipped = Code(j) == "indelivery", follow;
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId); if (!Connected(s) || s.Status != "active") return;
                    ToCrm(c, s, j);
                    AppConfirm.Status(c, storeId, Src, o);
                    if (ev == "order.create" && o.Phone != null) Carts.Ordered(c, storeId, Src, null, o.Phone, "#" + o.No);
                    follow = shipped && Carriers.Follows(c, s, Src, id);
                    shipped = shipped && s.ExtShipOn && PlanGate.Allows(c, s, Feature) && o.At != null && o.At.Value > DateTime.UtcNow.AddDays(-OldDays) && !ExtShip.Told(c, storeId, Src, id);
                }
                if (shipped || follow) await TellShipped(storeId, o, j, shipped, follow, ct);
                // an online payment that hasn't come: order.payment_status.update asks again
                string pay = PayCode(j); if (!o.Open || (Str(j, "payment_status") ?? "") != "paid" && !o.Cod && pay.IndexOf("transfer", StringComparison.Ordinal) < 0 && pay.IndexOf("cop", StringComparison.Ordinal) < 0) return;
                AppConfirm.Order(storeId, Src, o);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!(ex is ZidException)) Log.Error(ex); }
        }
        static async Task TellShipped(int storeId, AppOrder o, JsonElement j, bool tell, bool follow, CancellationToken ct)
        {
            var m = Prop(Prop(j, "shipping"), "method"); string tr = Tracking(m);
            if (tr == null)   // the status often changes a moment before the carrier's number is written
            {
                await Task.Delay(TimeSpan.FromSeconds(20), ct);
                try { var again = await View(storeId, o.Id); if (Str(again, "id") != null) { m = Prop(Prop(again, "shipping"), "method"); tr = Tracking(m); } } catch (ZidException) { }
            }
            string by = Text(Prop(m, "courier"), "name") ?? Text(m, "name");
            using (var c = Db.Open())
            {
                var s = Db.StoreById(c, storeId);
                if (tell) await ExtShip.Tell(c, s, Src, o.Id, "#" + o.No, o.Phone, tr, by, Https(Str(Prop(m, "tracking"), "url")));
                if (follow) Carriers.FromApp(c, s, Src, o.Id, "#" + o.No, o.Phone, by, tr);   // CarrierOuter.cs
            }
        }
        static string Tracking(JsonElement m) { string t = (Str(Prop(m, "tracking"), "number") ?? "").Trim(); return t.Length > 1 && t.Length <= 80 ? t : null; }

        // ---------- the abandoned cart ----------
        static void CartEvent(SqlConnection c, StoreInfo s, string ev, JsonElement b)
        {
            var d = Prop(b, "abandoned_cart").ValueKind == JsonValueKind.Object ? Prop(b, "abandoned_cart") : b;
            string id = Str(d, "id"); if (string.IsNullOrEmpty(id) || id.Length > 64) return;
            if (ev == "abandoned_cart.completed" || Bought(d)) { Carts.Ordered(c, s.Id, Src, id, null, null); return; }
            int n = (int)Math.Min(1000, Num(d, "products_count") ?? 0); if (ev != "abandoned_cart.created" || !s.CartOn || s.Status != "active" || n == 0) return;
            var total = Num(d, "cart_total"); string cur = Str(d, "currency_code") ?? s.ZidCurrency;
            Carts.Waiting(c, s.Id, Src, id, PhoneOf(Str(d, "customer_mobile")), Text(d, "customer_name"), Carts.CountText(n), total == null ? null : EasyOrders.Money(Math.Round(total.Value, 2), WooCommerce.CurText(cur)),
                Https(Str(d, "url")), DateTime.UtcNow.AddMinutes(Carts.Delays.Contains(s.CartDelay) ? s.CartDelay : 60));
        }
        static bool Bought(JsonElement d) { return Str(d, "phase") == "completed" || !string.IsNullOrEmpty(Str(d, "order_id")); }
        // right before the reminder: bought meanwhile? and what is in it, by name
        internal static async Task<Carts.Now> CartNow(int storeId, string id, string phone)
        {
            var d = default(JsonElement);
            try { d = Prop(await Call(storeId, HttpMethod.Get, "/managers/store/abandoned-carts/" + Uri.EscapeDataString(id)), "abandoned_cart"); }
            catch (ZidException ex) when (ex.Status == 404 || ex.Status == 400 || ex.Status == 422) { }
            if (d.ValueKind != JsonValueKind.Object)   // not by its own page: look for it among this customer's carts
                d = Arr(await Call(storeId, HttpMethod.Get, "/managers/store/abandoned-carts?page=1&page_size=50&with_products=1&search_term=" + Uri.EscapeDataString(phone ?? "")), "abandoned-carts").FirstOrDefault(x => Str(x, "id") == id);
            if (d.ValueKind != JsonValueKind.Object) return new Carts.Now { Gone = true };
            if (Bought(d)) return new Carts.Now { Bought = true };
            var items = Arr(d, "products"); var names = items.Where(x => Text(x, "name") != null).Take(3).Select(Line).ToList();
            return new Carts.Now { Items = names.Count == 0 ? null : string.Join("، ", names) + (items.Count > names.Count ? " و" + (items.Count - names.Count) + " كمان" : "") };
        }
        // null = the app may read this store's carts; else what the owner has to do (linked before the app had that permission)
        internal static async Task<string> CartsBlocked(int storeId)
        {
            try { await Call(storeId, HttpMethod.Get, "/managers/store/abandoned-carts?page=1&page_size=1"); }
            catch (ZidException ex) { return ex.Status == 401 || ex.Status == 403 ? "التطبيق محتاج صلاحية «السلال المتروكة» على متجرك. اربط متجرك على Zid تاني ووافق عليها، وبعدين شغّل التذكير." : ex.Message; }
            try { await SetupHooks(storeId); } catch (ZidException ex) { return ex.Message; }
            return null;
        }

        // ---------- «زبايني» ----------
        static string CrmStatus(string code)
        {
            switch (code)
            {
                case "indelivery": return "shipped";
                case "delivered": case "partially_reversed": return "delivered";
                case "cancelled": case "canceled": return "cancelled";
                case "reversed": case "reverse_in_progress": return "returned";
                default: return "open";   // new, preparing, ready, and the store's own ones
            }
        }
        static void ToCrm(SqlConnection c, StoreInfo s, JsonElement o)
        {
            try
            {
                string id = Str(o, "id"); if (id == null) return; var cu = Prop(o, "customer"); var ps = Arr(o, "products"); var lines = new List<Stats.Line>();
                foreach (var p in ps.Take(30))
                {
                    string name = Text(p, "name"); if (name == null) continue;
                    lines.Add(new Stats.Line { Name = name, Sku = Str(p, "sku"), Qty = (int)Math.Max(1, Math.Min(100000, Num(p, "quantity") ?? 1)), Price = Num(p, "price") });
                }
                Crm.FromShop(c, s, new Crm.OrderIn { Source = Src, Id = id, Name = "#" + id, Phone = PhoneOf(Str(cu, "mobile")), Customer = Text(cu, "name"), City = City(o), Total = Num(o, "order_total"),
                    Currency = WooCommerce.CurText(Str(o, "currency_code") ?? s.ZidCurrency), Items = ps.Count == 0 ? null : string.Join("، ", ps.Take(5).Select(Line)), Lines = ps.Count == 0 ? null : lines, Status = CrmStatus(Code(o)), At = When(o) ?? DateTime.UtcNow });
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        // after a sync: the old orders once, then what changed since the last time (a webhook that never came)
        static readonly System.Collections.Concurrent.ConcurrentDictionary<int, bool> Pulling = new System.Collections.Concurrent.ConcurrentDictionary<int, bool>();
        static async Task PullOrders(int storeId, CancellationToken ct)
        {
            if (!Pulling.TryAdd(storeId, true)) return;
            try
            {
                DateTime? last; DateTime start = DateTime.UtcNow; StoreInfo s;
                using (var c = Db.Open())
                {
                    s = Db.StoreById(c, storeId); if (!Connected(s)) return;
                    using (var cmd = Db.Cmd(c, "SELECT CrmAt FROM dbo.ZidLinks WHERE StoreId=@s", "@s", storeId)) { var v = cmd.ExecuteScalar(); last = v is DateTime ? (DateTime)v : (DateTime?)null; }
                }
                if (last.HasValue && last.Value > start.AddHours(-3)) return;
                string q = "/managers/store/orders?payload_type=default&per_page=100&sort_by=desc" + (last == null ? "" : "&date_attribute=updated_at&date_from=" + Uri.EscapeDataString(last.Value.AddHours(-4).ToString("yyyy-MM-dd'T'HH:mm:ss'.000+0000'", CultureInfo.InvariantCulture)));
                var seen = new HashSet<string>();
                for (int page = 1; page <= PullPages; page++)
                {
                    var list = Arr(await Call(storeId, HttpMethod.Get, q + "&page=" + page), "orders"); int fresh = 0;
                    using (var c = Db.Open())
                    {
                        var now = Db.StoreById(c, storeId); if (!Connected(now) || now.ZidShop != s.ZidShop) return;   // unlinked, or another shop, meanwhile
                        foreach (var o in list) if (seen.Add(Str(o, "id") ?? "")) { fresh++; ToCrm(c, now, o); }
                    }
                    if (list.Count < 100 || fresh == 0) break;
                    await Task.Delay(2000, ct);   // the customers' questions share the same 60 calls a minute
                }
                using (var c = Db.Open()) using (var cmd = Db.Cmd(c, "UPDATE dbo.ZidLinks SET CrmAt=@t WHERE StoreId=@s", "@t", start, "@s", storeId)) cmd.ExecuteNonQuery();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!(ex is ZidException)) Log.Error(ex); }   // the next sync tries again
            finally { bool x; Pulling.TryRemove(storeId, out x); }
        }
    }

    class ZidSide : AppSide
    {
        public override string Src { get { return Zid.Src; } }
        public override string Name { get { return "Zid"; } }
        public override string Feature { get { return Zid.Feature; } }
        public override bool Connected(StoreInfo s) { return Zid.Connected(s); }
        public override Task<AppOrder> Read(int storeId, string orderId) { return Zid.ReadOrder(storeId, orderId); }
        public override Task Note(int storeId, string orderId, string text) { return Zid.NoteOrder(storeId, orderId, text); }
        public override Task Cancel(int storeId, string orderId, string note) { return Zid.CancelOrder(storeId, orderId, note); }
        public override string Say(Exception ex) { if (ex is ZidException) return ex.Message; Log.Error(ex); return "حصلت مشكلة عندنا."; }
    }
}
