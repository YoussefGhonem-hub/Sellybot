// Salla's half of the order confirmation (AppConfirm.cs): its webhook's order -> AppOrder, and the three calls the answer needs.
// Calls: GET /orders/{id}, POST /orders/{id}/histories {note}, POST /orders/{id}/status {slug: "canceled"} (scope orders.read_write).
using System;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace RiwaqChat
{
    public static partial class Salla
    {
        static readonly string[] OpenSlugs = { "under_review", "in_progress", "payment_pending", "waiting_for_payment_confirmation" };

        // order.* from the webhook. «order.status.updated» carries the order inside "order"; the others are the order itself
        static void OrderEvent(SqlConnection c, int storeId, string e, JsonElement data)
        {
            var j = Prop(data, "order"); if (j.ValueKind != JsonValueKind.Object) j = data;
            var o = ToOrder(j); if (o.Id == null) return;
            if (e == "order.cancelled") { o.Open = false; o.StatusText = "اتلغى"; }
            ToCrm(c, Db.StoreById(c, storeId), j, e == "order.cancelled" ? "cancelled" : null, e == "order.created");   // SallaOrders.cs
            AppConfirm.Status(c, storeId, Src, o);
            if (e == "order.created") Carts.Ordered(c, storeId, Src, null, o.Phone, "#" + o.No);
            if (e == "order.status.updated" && Array.IndexOf(ShippedSlugs, Str(Prop(j, "status"), "slug")) >= 0) Shipped(storeId, o.Id, default(JsonElement));   // SallaAfter.cs
            // a draft, or an online payment that hasn't come: its next message asks again
            string wait = !o.Open ? "حالته في سلة «" + o.StatusText + "»، فمابنسألش الزبون عنه" : Bool(j, "draft") ? "لسه مسودة" : Bool(j, "is_pending_payment") || Str(Prop(j, "status"), "slug") == "payment_pending" ? "مستني الدفع" : null;
            if (wait != null) { NoteHeard(c, storeId, "#" + o.No + ": " + wait); return; }
            // the order's own "date" can come 3 hours early (UTC marked «Asia/Riyadh»: the order.status.updated sample in Salla's docs), and an
            // order made right after the switch was turned on then looked older than it. order.created is now; later messages carry first_complete_at
            var done = When(j, "first_complete_at");
            if (e == "order.created") o.At = DateTime.UtcNow; else if (done.HasValue && (o.At == null || done > o.At)) o.At = done;
            var s = Db.StoreById(c, storeId);
            NoteHeard(c, storeId, "#" + o.No + ": " + (s == null || !s.AppOcOn ? "التأكيد مقفول" : AppConfirm.TooOld(s, o) ? "اتعمل قبل ما التأكيد يتفعّل، فمابنسألش الزبون عنه" : "دخل على التأكيد"));
            AppConfirm.Order(storeId, Src, o);
        }

        static AppOrder ToOrder(JsonElement j)
        {
            var am = Prop(j, "amounts"); var cu = Prop(j, "customer"); var ship = Prop(j, "shipping"); var ad = Prop(ship, "address"); var to = Prop(ship, "receiver");
            var o = new AppOrder { Id = Str(j, "id"), No = Str(j, "reference_id") ?? Str(j, "id"), StatusText = StatusText(j), Cod = Str(j, "payment_method") == "cod", At = When(j),
                Open = Array.IndexOf(OpenSlugs, Str(Prop(j, "status"), "slug")) >= 0, First = Plain(cu, "first_name") ?? (Plain(to, "name") ?? "").Split(' ')[0] };
            var total = Money(am, "total"); if (total != null) o.Total = EasyOrders.Money(Math.Round(total.Value, 2), Cur(am, "total"));
            // "mobile" 553333333 + "mobile_code" +966; some messages have it whole
            string m = Regex.Replace(Str(cu, "mobile") ?? "", @"\D", ""), code = Regex.Replace(Str(cu, "mobile_code") ?? "", @"\D", "");
            if (m.Length >= 7 && code.Length > 0) o.Phone = OrderConfirm.Phone("+" + (m.StartsWith(code, StringComparison.Ordinal) && m.Length > 10 ? m : code + m.TrimStart('0')), null);
            if (o.Phone == null) o.Phone = OrderConfirm.Phone(m.Length >= 7 ? m : Str(to, "phone"), Str(cu, "country_code") ?? Str(ad, "country_code") ?? "SA");
            o.Address = Plain(ad, "shipping_address") ?? Plain(ad, "city");
            if (o.Address != null) o.Address = Regex.Replace(Regex.Replace(o.Address, @"\s*[,،](\s*[,،])*\s*", "، "), @"\s+", " ").Trim(' ', '،');
            foreach (var it in Arr(j, "items").Take(15))
            {
                var opts = Arr(it, "options").Select(Option).Where(x => x != null && x.Length < 80).Take(4).ToList(); var q = Num(it, "quantity") ?? 1;
                o.Items.Add((Plain(it, "name") ?? "منتج") + (opts.Count > 0 ? " (" + string.Join("، ", opts) + ")" : "") + (q > 1 ? " × " + q.ToString("0", CultureInfo.InvariantCulture) : ""));
            }
            string link = Str(Prop(j, "urls"), "customer"); if (link != null && link.Length <= 500 && Regex.IsMatch(link, @"^https://\S+$")) o.Link = link;
            return o;
        }
        // {name: "المقاس", value: [{name: "M"}]}, or value as one object, or as text
        static string Option(JsonElement x)
        {
            var v = Prop(x, "value");
            string t = v.ValueKind == JsonValueKind.Array ? string.Join("، ", v.EnumerateArray().Select(y => Plain(y, "name")).Where(y => y != null)) : v.ValueKind == JsonValueKind.Object ? Plain(v, "name") : Plain(x, "value");
            return string.IsNullOrEmpty(t) ? null : ((Plain(x, "name") ?? "") + ": " + t).Trim(' ', ':');
        }

        internal static async Task<AppOrder> ReadOrder(int storeId, string id) { return ToOrder(Prop(await Get(storeId, "/orders/" + Uri.EscapeDataString(id)), "data")); }
        internal static Task NoteOrder(int storeId, string id, string note) { return Post(storeId, "/orders/" + Uri.EscapeDataString(id) + "/histories", new { note }); }
        // Salla's own text message stays off: the customer is answered on WhatsApp
        internal static Task CancelOrder(int storeId, string id, string note) { return Post(storeId, "/orders/" + Uri.EscapeDataString(id) + "/status", new { slug = "canceled", note, restore_items = true, send_status_sms = false }); }

        // the switch on the link page (the owner's own page comes later), with the last orders it asked about
        internal static string ConfirmBox(SqlConnection c, StoreInfo s)
        {
            Func<string, string, string> b = (t, q) => "<button class=\"ghost\" data-a=\"confirm&amp;" + q + "\">" + t + "</button>";
            var sb = new StringBuilder("<div class=\"state\">تأكيد الأوردرات على واتساب: " + (!s.AppOcOn ? "مقفول" : s.AppOcScope == "all" ? "شغال على كل الأوردرات" : "شغال على الدفع عند الاستلام"));
            string no = WaNotify.CantSend(c, s); if (no != null) sb.Append("<br>خد بالك: ").Append(E(no)).Append("، فالرسايل مش هتتبعت");
            foreach (var r in AppConfirm.Recent(c, s, Src, 5))
                sb.Append("<br>").Append(E((string)r["order"])).Append(": ").Append(Word((string)r["status"])).Append(((string)r["note"]).Length > 0 ? " (" + E((string)r["note"]) + ")" : "");
            return sb.Append("</div>").Append(s.AppOcOn ? b("اقفل تأكيد الأوردرات", "on=0&amp;scope=" + s.AppOcScope) : b("شغّل التأكيد للدفع عند الاستلام", "on=1&amp;scope=cod") + b("شغّله لكل الأوردرات", "on=1&amp;scope=all")).ToString();
        }
        static string Word(string st) { return st == "pending" ? "مستني رد الزبون" : st == "reminded" ? "اتبعتله تذكير" : st == "silent" ? "مردّش" : st == "confirmed" ? "اتأكد" : st == "cancelled" ? "اتلغى" : st == "failed" ? "فيه مشكلة" : "ماتبعتلوش"; }
    }

    class SallaSide : AppSide
    {
        public override string Src { get { return Salla.Src; } }
        public override string Name { get { return "سلة"; } }
        public override string Feature { get { return Salla.Feature; } }
        public override bool Connected(StoreInfo s) { return Salla.Connected(s); }
        public override Task<AppOrder> Read(int storeId, string orderId) { return Salla.ReadOrder(storeId, orderId); }
        public override Task Note(int storeId, string orderId, string text) { return Salla.NoteOrder(storeId, orderId, text); }
        public override Task Cancel(int storeId, string orderId, string note) { return Salla.CancelOrder(storeId, orderId, note); }
        public override string Say(Exception ex) { if (ex is SallaException) return ex.Message; Log.Error(ex); return "حصلت مشكلة عندنا."; }
    }
}
