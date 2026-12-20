// Salla after the order, and before it (the user, 2026-12-19): «📦 اتشحن» with the tracking number (ExtShip, the same message and switch
// as the other platforms), and the abandoned cart (Carts.cs, the same switch, delay and coupon as Shopify).
//  * Shipped: the order's status became shipped / delivering (order.status.updated), or its parcel is on the way (shipment.created /
//    shipment.updated). Only a label is «created» / «in_progress»: nobody is told yet. Once per order, whichever came first.
//  * Cart: Salla calls a cart abandoned by itself (abandoned.cart) and gives the customer, the link and the products' numbers only. Their
//    names, and whether it was bought meanwhile, are asked for right before the reminder goes out (GET /carts/abandoned/{id}, carts.read).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static partial class Salla
    {
        static readonly string[] ShippedSlugs = { "shipped", "delivering" };
        static readonly string[] OnTheWay = { "shipped", "in_transit", "received_at_final_hub", "delivering", "to_be_reattempted", "reattempted" };
        static readonly string[] OverSlugs = { "delivered", "completed", "canceled", "cancelled", "restoring", "restored", "payment_pending", "payment_failed" };
        const int OldDays = 10, OldCartHours = 24;

        // ---------- «📦 اتشحن» ----------
        static void ShipmentEvent(int storeId, JsonElement d)
        {
            string order = Str(d, "order_id");
            if (order != null && Str(d, "type") != "return" && Array.IndexOf(OnTheWay, Str(d, "status")) >= 0) Shipped(storeId, order, d);
        }
        static void Shipped(int storeId, string orderId, JsonElement parcel) { HostingEnvironment.QueueBackgroundWorkItem(ct => TellShipped(storeId, orderId, parcel, ct)); }
        static async Task TellShipped(int storeId, string orderId, JsonElement parcel, CancellationToken ct)
        {
            try
            {
                bool tell, follow;
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId);
                    if (s == null || s.Status != "active" || !Connected(s) || !PlanGate.Allows(c, s, Feature)) return;
                    tell = s.ExtShipOn && !ExtShip.Told(c, storeId, Src, orderId); follow = Carriers.Follows(c, s, Src, orderId);
                    if (!tell && !follow) return;
                }
                JsonElement j; try { j = Prop(await Get(storeId, "/orders/" + Uri.EscapeDataString(orderId)), "data"); } catch (SallaException ex) { Log.Error(ex); return; }
                var o = ToOrder(j);
                if (o.Id == null || o.At == null || o.At.Value < DateTime.UtcNow.AddDays(-OldDays) || Array.IndexOf(OverSlugs, Str(Prop(j, "status"), "slug")) >= 0) return;
                string tr = Tracking(parcel);
                if (tr == null)
                {
                    // the status often changes a moment before the carrier's number is written
                    bool any; parcel = Pick(await Parcels(storeId, orderId), out any); tr = Tracking(parcel);
                    if (tr == null && any) { await Task.Delay(TimeSpan.FromSeconds(20), ct); parcel = Pick(await Parcels(storeId, orderId), out any); tr = Tracking(parcel); }
                }
                string phone = o.Phone ?? OrderConfirm.Phone(Str(Prop(parcel, "ship_to"), "phone"), "SA"), link = Str(parcel, "tracking_link") ?? Str(parcel, "tracking_url");
                if (link != null && (link.Length > 500 || !Regex.IsMatch(link, @"^https://\S+$"))) link = null;
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId);
                    if (tell) await ExtShip.Tell(c, s, Src, o.Id, "#" + o.No, phone, tr, Plain(parcel, "courier_name"), link);
                    if (follow) Carriers.FromApp(c, s, Src, o.Id, "#" + o.No, phone, Plain(parcel, "courier_name"), tr);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Log.Error(ex); }
        }
        static async Task<List<JsonElement>> Parcels(int storeId, string orderId)
        {
            try { return Arr(await Get(storeId, "/shipments?order_id=" + Uri.EscapeDataString(orderId)), "data"); }
            catch (SallaException) { return new List<JsonElement>(); }   // no shipping permission: told without a number
        }
        static JsonElement Pick(List<JsonElement> all, out bool any)
        {
            var l = all.Where(x => Str(x, "type") != "return" && Str(x, "status") != "cancelled").ToList(); any = l.Count > 0;
            var one = l.LastOrDefault(x => Tracking(x) != null); return one.ValueKind == JsonValueKind.Object ? one : l.LastOrDefault();
        }
        static string Tracking(JsonElement p) { return new[] { Str(p, "tracking_number"), Str(p, "shipping_number") }.Select(x => (x ?? "").Trim()).FirstOrDefault(x => x.Length > 1 && x.Length <= 80); }   // "0" = none

        // ---------- the abandoned cart ----------
        static void CartEvent(SqlConnection c, int storeId, string e, JsonElement d)
        {
            string id = Str(d, "id"); if (string.IsNullOrEmpty(id) || id.Length > 64) return;
            if (Str(d, "status") == "purchased" || e == "abandoned.cart.purchased") { Carts.Ordered(c, storeId, Src, id, null, null); return; }
            if (e != "abandoned.cart") return;
            var s = Db.StoreById(c, storeId); if (s == null || !s.CartOn || s.Status != "active") return;
            DateTime at = CartTime(d, "updated_at") ?? CartTime(d, "created_at") ?? DateTime.UtcNow, now = DateTime.UtcNow;
            if (at < now.AddHours(-OldCartHours)) return;   // Salla sends old carts again when something in them changes
            int n = Arr(d, "items").Count; if (n == 0) return;
            var total = Money(d, "total"); var cu = Prop(d, "customer");
            string link = Str(d, "checkout_url"); if (link != null && !Regex.IsMatch(link, @"^https://\S+$")) link = null;
            var due = at.AddMinutes(Carts.Delays.Contains(s.CartDelay) ? s.CartDelay : 60); if (due < now.AddMinutes(2)) due = now.AddMinutes(2);
            Carts.Waiting(c, storeId, Src, id, CartPhone(Str(cu, "mobile")), Plain(cu, "first_name") ?? Plain(cu, "name"), Carts.CountText(n),
                total == null ? null : EasyOrders.Money(Math.Round(total.Value, 2), Cur(d, "total")), link, due);
        }
        // "+966553333333". Without the + only what is surely a Saudi mobile, or a number with its country code, is written to
        static string CartPhone(string raw)
        {
            string t = (raw ?? "").Trim(), d = Regex.Replace(ShopifyAdmin.ToLatinDigits(t), @"\D", "");
            return t.StartsWith("+") || t.StartsWith("00") || Regex.IsMatch(d, @"^0?5\d{8}$") || d.Length > 10 && d[0] != '0' ? OrderConfirm.Phone(t, "SA") : null;
        }
        // {date, timezone: "Asia/Riyadh"}, +3 all year
        static DateTime? CartTime(JsonElement e, string n)
        {
            DateTime t; return DateTime.TryParse(Str(Prop(e, n), "date") ?? "", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? DateTime.SpecifyKind(t.AddHours(-3), DateTimeKind.Utc) : (DateTime?)null;
        }

        internal class CartState : Carts.Now { }
        // right before the reminder: bought meanwhile? and what is in it, by name
        internal static async Task<CartState> CartNow(int storeId, string id)
        {
            JsonElement d;
            try { d = Prop(await Get(storeId, "/carts/abandoned/" + Uri.EscapeDataString(id)), "data"); }
            catch (SallaException ex) when (ex.Status == 404) { return new CartState { Gone = true }; }
            var r = new CartState { Bought = Str(d, "status") == "purchased" };
            var items = Arr(d, "items"); if (r.Bought) return r;
            var names = new List<string>();
            foreach (var it in items.Take(3))
            {
                string name = Plain(it, "name") ?? Plain(it, "product_name") ?? Plain(Prop(it, "product"), "name"), pid = Str(it, "product_id");
                if (name == null && pid != null) try { name = Plain(Prop(await Get(storeId, "/products/" + Uri.EscapeDataString(pid)), "data"), "name"); } catch (SallaException ex) when (!ex.Gone) { }
                var q = Num(it, "quantity") ?? 1; if (name != null) names.Add(name + (q > 1 ? " × " + q.ToString("0", CultureInfo.InvariantCulture) : ""));
            }
            if (names.Count > 0) r.Items = string.Join("، ", names) + (items.Count > names.Count ? " و" + (items.Count - names.Count) + " كمان" : "");
            return r;
        }
    }
}
