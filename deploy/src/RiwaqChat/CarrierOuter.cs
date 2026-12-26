// «🚚 شركات الشحن» for Shopify and EasyOrders orders (the user, 2026-12-02): the same links to Bosta, ShipBlu, J&T and Aramex as «متجري»
// (Carriers.cs), for the orders «زبايني» keeps from Shopify and EasyOrders (dbo.CrmOrders). The merchant ships those from their own account
// (the company's Shopify app, EasyOrders' button, the company's dashboard); Sellybot only follows the parcel:
//   - Shopify: an order's fulfillments carry the tracking number and the company (Crm.FromShopify reads trackingInfo) -> FromShopify / Watch;
//   - EasyOrders: its API has no tracking number, so an order that went «في الشحن» is looked for at the company (OuterFind: Carrier.FindOuter,
//     Bosta and ShipBlu); J&T and Aramex only answer a waybill number, which the owner types («ship-watch»);
//   - each parcel is a dbo.Shipments row with Source 'shopify' / 'eo' and OrderId = CrmOrders.OrderId. It is polled like «متجري»'s (an hour
//     at most: the companies only notify for parcels we create) and CarrierTrack.Happened moves it, handing the order's part to OuterMoved:
//     «زبايني» follows (shipped / delivered / returned; a status the owner set by hand stays), the owner hears a failed attempt with the
//     company's reason, a return, a lost or held parcel (Team.Send from the store's WhatsApp, and the app's 🔔: OuterTell), and the customer
//     gets «رسالة الإنقاذ» from the store's number (the link's «rescue» switch, never at night); their answer reaches the owner.
// api/ship-out.ashx (CarrierOuterHandler): the dashboard's «🚚 شركات الشحن» (site/ship-out.js) and the app's /m/ship-out.
// Not tried on real accounts yet: Bosta's and ShipBlu's search for an EasyOrders order is built on what their docs and our fakes say.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static partial class Carriers
    {
        public static bool Outer(string src) { return Array.IndexOf(OuterSrcs, src) >= 0; }
        internal static readonly string[] OuterSrcs = { "shopify", "eo", "wc", "zid", "salla" };   // Zid and Salla since 2026-12-20: both give the parcel's number (FromApp), else OuterFind
        internal const string OuterIn = "('shopify','eo','wc','zid','salla')";
        static bool HasShopify(StoreInfo s) { return ShopifyAdmin.Has(s.ShopifyScopes, "read_orders"); }

        // the store sees «🚚 شركات الشحن» outside «متجري»: the companies are open to it and Shopify or EasyOrders brings its orders
        public static bool OuterOn(SqlConnection c, StoreInfo s)
        {
            try { return s != null && !s.IsAdmin && (HasShopify(s) || EasyOrders.Connected(s) || WooCommerce.Connected(s) || Zid.Connected(s) || Salla.Connected(s)) && On(c, s); }
            catch (Exception ex) { Log.Error(ex); return false; }
        }

        // the store may see the «🚚 شركات الشحن» tab of the Shopify / EasyOrders page, linked or not: before the link it says what it will do (me.shipOutCan)
        public static bool OuterCan(SqlConnection c, StoreInfo s)
        {
            try { return s != null && !s.IsAdmin && On(c, s); }
            catch (Exception ex) { Log.Error(ex); return false; }
        }

        // two ways of writing one Egyptian mobile («01001234567», «201001234567», «+20 100 123 4567»)
        internal static bool SamePhone(string a, string b)
        {
            string x = Regex.Replace(a ?? "", @"\D", ""), y = Regex.Replace(b ?? "", @"\D", "");
            return x.Length >= 9 && y.Length >= 9 && x.Substring(x.Length - 9) == y.Substring(y.Length - 9);
        }

        // the company a Shopify fulfillment names (its app writes «Bosta», «J&T Express», ...); none written and one company linked = that one
        internal static string CompanyOf(string name, List<CarrierLink> links)
        {
            var n = (name ?? "").Trim().ToLowerInvariant();
            string id = Regex.IsMatch(n, "bosta|بوسطة|بوسطه") ? "bosta" : Regex.IsMatch(n, @"ship\s*blu|شيب ?بلو") ? "shipblu"
                      : Regex.IsMatch(n, @"j\s*&\s*t|\bjt\b|jt\s*express|jtexpress|جي ?اند ?تي") ? "jt" : Regex.IsMatch(n, "aramex|أرامكس|ارامكس") ? "aramex" : null;
            if (id != null) return links.Any(k => k.Company == id) ? id : null;
            return n.Length == 0 && links.Count == 1 ? links[0].Company : null;
        }

        // ---------- following a parcel ----------
        const int OuterDays = 21;   // an order shipped longer ago than this isn't picked up any more

        // Crm.PullShopify: an order that is on its way, with its parcels' numbers
        public static void FromShopify(SqlConnection c, StoreInfo s, Crm.OrderIn o)
        {
            try
            {
                if (o.Status != "shipped" || o.At < DateTime.UtcNow.AddDays(-OuterDays) || !On(c, s)) return;
                var links = Links(c, s.Id); if (links.Count == 0) return;
                foreach (var t in o.Tracks)
                {
                    var co = CompanyOf(t[0], links); if (co == null) continue;
                    long id; Watch(c, s.Id, "shopify", o.Id, o.Name, o.Phone, o.Total ?? 0, co, t[1], out id);
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // Zid / Salla: is it worth asking for this order's number? (a company is linked here, and the order has no parcel yet)
        internal static bool Follows(SqlConnection c, StoreInfo s, string src, string orderId)
        {
            try
            {
                return !string.IsNullOrEmpty(orderId) && On(c, s) && Links(c, s.Id).Count > 0
                    && Num(c, "SELECT COUNT(*) FROM dbo.Shipments WHERE StoreId=@s AND Source=@src AND OrderId=@o", "@s", s.Id, "@src", src, "@o", Cut(orderId, 64)) == 0;
            }
            catch (Exception ex) { Log.Error(ex); return false; }
        }
        // the number Zid / Salla wrote on the order, when its company is one of ours (Zid's or Salla's own contract with another company isn't)
        internal static void FromApp(SqlConnection c, StoreInfo s, string src, string orderId, string orderName, string phone, string company, string tracking)
        {
            try
            {
                if (s == null || string.IsNullOrEmpty(tracking) || string.IsNullOrWhiteSpace(company)) return;
                var co = CompanyOf(company, Links(c, s.Id)); if (co == null) return;
                decimal total = 0;
                using (var cmd = Db.Cmd(c, "SELECT TOP 1 ISNULL(Total,0) FROM dbo.CrmOrders WHERE StoreId=@s AND Source=@src AND OrderId=@o", "@s", s.Id, "@src", src, "@o", Cut(orderId, 64))) { var v = cmd.ExecuteScalar(); if (v is decimal) total = (decimal)v; }
                long id; Watch(c, s.Id, src, orderId, orderName, phone, total, co, tracking, out id);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // one open parcel per order (UX_Shipments_Open). null = followed (or already was); otherwise why not, in the owner's words
        public static string Watch(SqlConnection c, int storeId, string src, string orderId, string orderName, string phone, decimal cod, string company, string tracking, out long id)
        {
            id = 0; var co = Of(company); tracking = Regex.Replace(tracking ?? "", @"\s+", "");
            if (!Outer(src) || co == null) return "شركة الشحن دي مش موجودة.";
            if (tracking.Length < 4 || tracking.Length > 60) return "رقم الشحنة مش مظبوط.";
            if (Link(c, storeId, company) == null) return "اربط حسابك على " + co.Name + " الأول.";
            var same = Ships(c, 1, "StoreId=@s AND Company=@c AND Tracking=@t ORDER BY Id DESC", "@s", storeId, "@c", company, "@t", tracking).FirstOrDefault();
            if (same != null)
            {
                id = same.Id;
                return same.Source == src && same.OrderId == orderId ? null : "رقم الشحنة ده متابَع على أوردر تاني (" + same.OrderName + ").";
            }
            // the order went again with another number: the old one stops, and stays in the list
            Exec(c, "UPDATE dbo.Shipments SET State='off', Error=N'اتبعت بشحنة تانية' WHERE StoreId=@s AND Source=@src AND OrderId=@o AND State IN ('making','unsure','live')", "@s", storeId, "@src", src, "@o", orderId);
            try
            {
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Shipments(StoreId, Source, OrderId, OrderName, Company, Ref, Phone, Tracking, State, Ours, Cod)
                    OUTPUT INSERTED.Id VALUES(@s, @src, @o, @n, @c, @r, @p, @t, 'live', 'made', @cod)",
                    "@s", storeId, "@src", src, "@o", Cut(orderId, 64), "@n", Cut(string.IsNullOrWhiteSpace(orderName) ? orderId : orderName.Trim(), 40), "@c", company,
                    "@r", Cut("OUT-" + src + "-" + orderId, 50), "@p", Nz(Cut(phone, 20)), "@t", tracking, "@cod", Math.Max(0, Math.Min(cod, 9999999))))
                    id = Convert.ToInt64(cmd.ExecuteScalar());
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return "الأوردر ده بيتابَع دلوقتي."; }
            long sid = id;
            try { HostingEnvironment.QueueBackgroundWorkItem(ct => AskOne(storeId, sid)); } catch (Exception ex) { Log.Error(ex); }   // its state now, not in an hour
            // «📦 اتشحن» with this number, once per order (ExtShip, Stores.ExtShipOn)
            string src1 = src, oid1 = orderId, name1 = string.IsNullOrWhiteSpace(orderName) ? orderId : orderName.Trim(), phone1 = phone, tr1 = tracking, coName = co.Name;
            try { HostingEnvironment.QueueBackgroundWorkItem(async ct => { using (var c2 = Db.Open()) await ExtShip.Tell(c2, Db.StoreById(c2, storeId), src1, oid1, name1, phone1, tr1, coName, null); }); } catch (Exception ex) { Log.Error(ex); }
            return null;
        }
        static async Task AskOne(int storeId, long id)
        {
            try
            {
                CarrierLink k; CarrierShip x;
                using (var c = Db.Open()) { x = ById(c, storeId, id); k = x == null ? null : Link(c, storeId, x.Company); }
                if (k == null || string.IsNullOrEmpty(k.Key)) return;
                await Ask(k, new List<CarrierShip> { x });
            }
            catch (CarrierException) { }   // asked again with the others
            catch (Exception ex) { Log.Error(ex); }
        }

        // EasyOrders / WooCommerce orders that went «في الشحن» and have no parcel yet (neither gives a tracking number): looked for at the
        // companies that can be searched, every 3 hours, 8 times; Zid's and Salla's too, when no number came with the order.
        // ShipFinds has no Source: the key there is "<source>-<id>", an EasyOrders order's is its number alone.
        static async Task OuterFind(CancellationToken ct, DateTime until)
        {
            var due = new List<Tuple<int, string, string, string, decimal, DateTime, string>>();
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, @"SELECT TOP 20 o.StoreId, o.OrderId, o.OrderName, o.Phone, ISNULL(o.Total,0), o.OrderedAt, o.Source FROM dbo.CrmOrders o
                WHERE o.Source IN ('eo','wc','zid','salla') AND o.Status='shipped' AND ISNULL(o.StatusAt, o.OrderedAt) > DATEADD(DAY,-@d,SYSUTCDATETIME())
                  AND EXISTS (SELECT 1 FROM dbo.Carriers k WHERE k.StoreId=o.StoreId AND k.Company IN ('bosta','shipblu'))
                  AND NOT EXISTS (SELECT 1 FROM dbo.Shipments s WHERE s.StoreId=o.StoreId AND s.Source=o.Source AND s.OrderId=o.OrderId)
                  AND NOT EXISTS (SELECT 1 FROM dbo.ShipFinds f WHERE f.StoreId=o.StoreId AND f.OrderId=(CASE WHEN o.Source='eo' THEN o.OrderId ELSE o.Source + '-' + o.OrderId END) AND (f.Tries>=8 OR f.At>DATEADD(HOUR,-3,SYSUTCDATETIME())))
                ORDER BY ISNULL(o.StatusAt, o.OrderedAt) DESC", "@d", OuterDays))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) due.Add(Tuple.Create((int)r[0], (string)r[1], r[2] as string ?? "", r[3] as string, Convert.ToDecimal(r[4]), r[5] is DateTime ? (DateTime)r[5] : DateTime.UtcNow, (string)r[6]));
            foreach (var d in due)
            {
                if (ct.IsCancellationRequested || DateTime.UtcNow > until) return;
                List<CarrierLink> links;
                using (var c = Db.Open())
                {
                    // claimed: two runs never ask twice
                    if (Num(c, @"MERGE dbo.ShipFinds AS t USING (SELECT @s AS StoreId, @o AS OrderId) AS x ON t.StoreId=x.StoreId AND t.OrderId=x.OrderId
                        WHEN MATCHED AND t.At<=DATEADD(HOUR,-3,SYSUTCDATETIME()) AND t.Tries<8 THEN UPDATE SET Tries=t.Tries+1, At=SYSUTCDATETIME()
                        WHEN NOT MATCHED THEN INSERT(StoreId, OrderId, Tries) VALUES(@s, @o, 1); SELECT @@ROWCOUNT;", "@s", d.Item1, "@o", d.Item7 == "eo" ? d.Item2 : d.Item7 + "-" + d.Item2) == 0) continue;
                    var s = Db.StoreById(c, d.Item1); if (s == null || s.Status != "active" || !On(c, s)) continue;
                    links = Links(c, d.Item1).Where(k => Of(k.Company).CanFindOuter && !string.IsNullOrEmpty(k.Key)).ToList();
                }
                foreach (var k in links)
                {
                    CarrierMade m = null;
                    try { m = await Of(k.Company).FindOuter(k, new[] { d.Item2, d.Item3 }, d.Item4, d.Item6.AddDays(-1)); }
                    catch (CarrierException ex) { if (ex.BadKey) using (var c = Db.Open()) Fault(c, k, ex.Message); continue; }
                    catch (Exception ex) { Log.Error(ex); continue; }
                    if (m == null || string.IsNullOrEmpty(m.Tracking)) continue;
                    using (var c = Db.Open()) { long id; Watch(c, d.Item1, d.Item7, d.Item2, d.Item3, d.Item4, d.Item5, k.Company, m.Tracking, out id); }
                    break;
                }
            }
        }

        // ---------- what happens: the order's part (CarrierTrack.Happened has saved the parcel's) ----------
        class OuterOrder { public string Name, Customer, Phone, Total; }
        static OuterOrder OrderOf(SqlConnection c, CarrierShip x)
        {
            var o = new OuterOrder { Name = x.OrderName, Phone = x.Phone, Customer = "", Total = x.Cod > 0 ? Crm.Money(x.Cod, "ج.م") : "" };
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 OrderName, Customer, Phone, Total, Currency FROM dbo.CrmOrders WHERE StoreId=@s AND Source=@src AND OrderId=@o", "@s", x.StoreId, "@src", x.Source, "@o", x.OrderId))
            using (var r = cmd.ExecuteReader())
                if (r.Read())
                {
                    o.Name = r["OrderName"] as string ?? o.Name; o.Customer = (r["Customer"] as string ?? "").Trim(); o.Phone = r["Phone"] as string ?? o.Phone;
                    if (r["Total"] != DBNull.Value) o.Total = Crm.Money((decimal)r["Total"], r["Currency"] as string);
                }
            return o;
        }
        static string Who(OuterOrder o) { return string.Join(" · ", new[] { o.Customer, ShopOrders.Local(o.Phone), o.Total }.Where(v => !string.IsNullOrEmpty(v))); }
        static string Src(string src) { return Outer(src) ? Crm.SourceName(src) : "EasyOrders"; }
        // that page's «🚚 شركات الشحن» tab
        internal static string OuterRoute(string src) { return "/m/" + (src == "shopify" || src == "zid" || src == "salla" ? src : src == "wc" ? "woocommerce" : "easyorders") + "?tab=ship"; }

        static void OuterMoved(SqlConnection c, int storeId, CarrierShip x, CarrierEvent e, string ours, bool moves, bool again, int tries)
        {
            // «زبايني», «تحليلات متجري» and the customer's delivery rate follow the company; never back from delivered / returned, never over the owner's hand
            string st = ours == "delivered" ? "delivered" : ours == "returned" ? "returned" : ours == "picked" || ours == "transit" || ours == "out" || ours == "attempt" || ours == "returning" ? "shipped" : null;
            if (moves && st != null)
                Exec(c, @"UPDATE dbo.CrmOrders SET Status=@st, StatusAt=SYSUTCDATETIME() WHERE StoreId=@s AND Source=@src AND OrderId=@o AND ByHand=0 AND Status<>@st
                    AND (@st<>'shipped' OR Status='open') AND Status NOT IN ('delivered','returned')", "@st", st, "@s", storeId, "@src", x.Source, "@o", x.OrderId);
            if (again) { long id = x.Id; string rs = e.Reason ?? "", said = e.Text; try { HostingEnvironment.QueueBackgroundWorkItem(ct => OuterAttempt(storeId, id, rs, said, tries)); } catch (Exception ex) { Log.Error(ex); } return; }
            bool first = string.IsNullOrEmpty(x.Status);   // the parcel was just found: what's already over isn't news
            if (!moves && !(e.Ours == "hold" && e.Loud)) return;
            var co = Of(x.Company); var o = OrderOf(c, x);
            string why = string.IsNullOrEmpty(e.Text) ? "" : "\nالسبب: " + e.Text, track = "\nرقم التتبع: " + x.Tracking, who = Who(o), idem = "sb-ship-" + x.Id + "-",
                   head = " (" + co.Name + "، " + Src(x.Source) + ")\n" + (who.Length > 0 ? who : "");
            if (moves && ours == "returning") OuterTell(storeId, x, "↩️ *أوردر " + o.Name + " راجع ليك*" + head + why + track, idem + "back");
            else if (moves && ours == "returned" && !first) OuterTell(storeId, x, "📦 *أوردر " + o.Name + " رجع*" + head + why + track + "\n\nاتسجّل في «زبايني» إنه رجع.", idem + "returned");
            else if (moves && ours == "cancelled" && !first) OuterTell(storeId, x, "❌ *شحنة أوردر " + o.Name + " اتلغت عند " + co.Name + "*" + why + track, idem + "off");
            else if (moves && ours == "lost" && !first) OuterTell(storeId, x, "⚠️ *أوردر " + o.Name + ": " + (e.Text ?? "ضاع أو اتكسر") + "*\nكلّم " + co.Name + "." + track, idem + "lost");
            else if (e.Ours == "hold" && e.Loud) OuterTell(storeId, x, "⚠️ *أوردر " + o.Name + " محتاجك*" + head + why + track, idem + "hold-" + Regex.Replace(e.Code ?? "", @"\W", "_"));
        }

        // a failed attempt: «رسالة الإنقاذ» to the customer when it fits the reason, and the owner hears it all
        static async Task OuterAttempt(int storeId, long shipId, string reason, string said, int tries)
        {
            try
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId); var x = ById(c, storeId, shipId); if (s == null || x == null) return;
                    var co = Of(x.Company); var k = Link(c, storeId, x.Company); var o = OrderOf(c, x);
                    string kind = Kind(reason), did; var night = WaNotify.QuietUntil();
                    if (kind == null) did = "مابعتناش حاجة للزبون.";
                    else if (!On(c, s) || (k != null && !k.B("rescue", true))) did = "رسالة الإنقاذ متوقفة، فكلّمه إنت.";
                    else if (night.HasValue) { Exec(c, "UPDATE dbo.Shipments SET RescueDue=@d WHERE Id=@i AND Rescued<@n", "@d", night.Value, "@i", x.Id, "@n", tries); did = "هنبعت للزبون الصبح، ولو ردّ هنقولك."; }
                    else { var no = await OuterRescue(c, s, x, o, tries); did = no == "" ? null : no == null ? "بعتنا للزبون على الواتساب، ولو ردّ هنقولك." : "ماقدرناش نبعتله (" + no + ")، فكلّمه إنت."; }
                    if (did == null) return;
                    string who = Who(o);
                    OuterTell(storeId, x, "🚚 *محاولة تسليم فشلت: أوردر " + o.Name + "* (" + co.Name + "، المحاولة " + tries + "، " + Src(x.Source) + ")\n" + (who.Length > 0 ? who + "\n" : "") +
                        (string.IsNullOrEmpty(said) ? "" : "السبب: " + said + "\n") + did + (string.IsNullOrEmpty(o.Phone) ? "" : "\n👈 كلّمه: https://wa.me/" + o.Phone) + "\nرقم التتبع: " + x.Tracking,
                        "sb-ship-" + x.Id + "-try-" + tries);
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        // null = sent, "" = another run has it, otherwise why not. One for an attempt, whoever gets here first.
        static async Task<string> OuterRescue(SqlConnection c, StoreInfo s, CarrierShip x, OuterOrder o, int tries)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Shipments SET Rescued=@n, RescueDue=NULL WHERE Id=@i AND Rescued<@n AND State='live' AND Ours='attempt'", "@n", tries, "@i", x.Id)) if (cmd.ExecuteNonQuery() == 0) return "";
            x = ById(c, s.Id, x.Id); string why = null;
            if (string.IsNullOrEmpty(x.Phone)) why = "رقم الزبون مش عندنا";
            else if (Billing.Expired(s)) why = "الباقة خلصت";
            else if (!Web.Allow("ship-rescue:" + s.Id, 200, TimeSpan.FromHours(1))) why = "رسايل كتير في ساعة واحدة";
            if (why == null) why = await WaNotify.ToCustomer(c, s, x.Phone, OuterRescueText(s, o, Of(x.Company).Name, Kind(x.Reason ?? "") ?? "any", x.Reason ?? ""), "sb-ship-rescue-" + x.Id + "-" + tries);
            if (why == null) Exec(c, "UPDATE dbo.Shipments SET RescuedAt=SYSUTCDATETIME(), AnsweredAt=NULL WHERE Id=@i", "@i", x.Id);
            return why;
        }
        static string OuterRescueText(StoreInfo s, OuterOrder o, string company, string kind, string reason)
        {
            string first = (o.Customer ?? "").Trim().Split(' ')[0];
            string a = "أهلًا" + (first.Length > 0 ? " " + first : "") + " 👋\nبخصوص أوردرك *" + o.Name + "* من *" + s.Name + "*: ";
            switch (kind)   // no gendered verb (2026-12-26, Carts.StopLine), as in CarrierTrack.RescueText
            {
                case "where": return a + "مندوب " + company + " حاول يوصّله ومالقاش حد في العنوان.\n\nمحتاجين العنوان بالتفصيل وعلامة مميزة، أو رقم تاني نكلّمك عليه، هنا في الشات، والمندوب يجيلك تاني 🙏";
                case "when": return a + (reason == "later" ? "التسليم اتأجّل." : "مندوب " + company + " كلّمك ومقدرش يوصلك.") + "\n\nإيه اليوم والوقت اللي يناسبوك؟ ويا ريت الموبايل يكون جنبك 🙏";
                case "why": return a + (reason == "open" ? "المندوب بيقول إن فيه طلب بفتح الشحنة قبل الاستلام." : "المندوب بلّغنا إن الاستلام اترفض.") + "\n\nلو فيه حاجة مش مظبوطة في المنتج أو السعر أو التوصيل، إحنا هنا وهنحاول نحلّها قبل ما يرجع 🙏";
                default: return a + "مندوب " + company + " حاول يوصّله ومقدرش.\n\nإيه الميعاد اللي يناسبك؟ ولو العنوان محتاج تعديل، التعديل هنا في الشات 🙏";
            }
        }
        // CarrierTrack.RescueDue: the messages that waited for the morning
        static async Task OuterDue(SqlConnection c, CarrierShip x)
        {
            var s = Db.StoreById(c, x.StoreId); var k = s == null ? null : Link(c, x.StoreId, x.Company);
            if (s == null || !On(c, s) || x.State != "live" || x.Ours != "attempt" || (k != null && !k.B("rescue", true))) { Exec(c, "UPDATE dbo.Shipments SET RescueDue=NULL WHERE Id=@i", "@i", x.Id); return; }
            var o = OrderOf(c, x); var no = await OuterRescue(c, s, x, o, x.Attempts);
            if (!string.IsNullOrEmpty(no)) OuterTell(x.StoreId, x, "🚚 أوردر " + o.Name + ": ماقدرناش نبعت للزبون رسالة الإنقاذ (" + no + ")، فكلّمه إنت.", "sb-ship-" + x.Id + "-mno-" + x.Attempts);
        }
        // CarrierTrack.Take: the customer answered
        static void OuterAnswered(SqlConnection c, int sid, CarrierShip x, string phone, string text)
        {
            Event(c, sid, x.Id, "answer:" + x.Rescued, "", "الزبون ردّ: " + text, DateTime.UtcNow, "own");
            OuterTell(sid, x, "💬 *الزبون ردّ على رسالة الإنقاذ: أوردر " + x.OrderName + "* (" + Of(x.Company).Name + "، " + Src(x.Source) + ")\n«" + text + "»\n\n👈 كلّمه: https://wa.me/" + phone +
                "\nرقم التتبع: " + x.Tracking + "\n\nلو اتفقتوا على ميعاد أو عنوان، بلّغ " + Of(x.Company).Name + " برقم التتبع ده.", "sb-ship-" + x.Id + "-ans-" + x.Rescued);
        }

        // the owner (or the team's next one) on WhatsApp from the store's own number, and the app's 🔔; each link's «tell» switch
        internal static void OuterTell(int storeId, CarrierShip x, string text, string idem) { OuterTellStore(storeId, x.Company, text, idem, OuterRoute(x.Source)); }
        internal static void OuterTellStore(int storeId, string company, string text, string idem, string route)
        {
            try
            {
                HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try
                    {
                        using (var c = Db.Open())
                        {
                            var s = Db.StoreById(c, storeId); if (s == null || s.Status != "active") return;
                            StoreEvents.FromWa(c, storeId, "ship", text, route, "tell-" + idem);   // the app's 🔔 always; WhatsApp when the switch is on
                            var k = Link(c, storeId, company); if (k != null && !k.B("tell", true)) return;
                            if (!Web.Allow("ship-out-tell:" + storeId, 60, TimeSpan.FromHours(1))) return;
                            await Team.Send(c, s, text, idem);
                        }
                    }
                    catch (Exception ex) { Log.Error(ex); }
                });
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- the owner's page (api/ship-out.ashx) ----------
        const string OuterRows = "StoreId=@s AND Source IN " + OuterIn + " AND (@src='' OR Source=@src) AND State<>'failed'";
        static string SrcOf(string v) { return Outer(v) ? v : ""; }
        internal static Dictionary<string, object> OuterTab(SqlConnection c, StoreInfo s, string src)
        {
            var t = Tab(c, s);
            t["outer"] = D("shopify", HasShopify(s), "eo", EasyOrders.Connected(s), "wc", WooCommerce.Connected(s), "zid", Zid.Connected(s), "salla", Salla.Connected(s),
                "open", Num(c, "SELECT COUNT(*) FROM dbo.Shipments WHERE " + OuterRows + " AND State='live'", "@s", s.Id, "@src", SrcOf(src)),
                "look", Num(c, "SELECT COUNT(*) FROM dbo.Shipments WHERE " + OuterRows + " AND " + NeedsLook, "@s", s.Id, "@src", SrcOf(src)),
                "find", All.Where(co => co.CanFindOuter).Select(co => co.Id).ToArray(),
                "whatsapp", WaNotify.CantSend(c, s) == null);
            return t;
        }
        // the parcels, 10 a page (the user, 2026-12-13); page counts from 0, and a page past the end is the last one
        internal const int OuterPer = 10;
        internal static Dictionary<string, object> OuterList(SqlConnection c, StoreInfo s, string f, int page, string src)
        {
            string where = OuterRows + (f == "look" ? " AND " + NeedsLook : f == "open" ? " AND State='live'" : "");
            int total = Num(c, "SELECT COUNT(*) FROM dbo.Shipments WHERE " + where, "@s", s.Id, "@src", SrcOf(src));
            page = Math.Max(0, Math.Min(page, (total - 1) / OuterPer));
            var l = Ships(c, 0, where + " ORDER BY Id DESC OFFSET " + page * OuterPer + " ROWS FETCH NEXT " + OuterPer + " ROWS ONLY", "@s", s.Id, "@src", SrcOf(src));
            return D("total", total, "page", page, "size", OuterPer, "list", SizeRows(c, s.Id, l.Select(x =>
            {
                var d = ShipJson(c, x, false); var o = OrderOf(c, x);
                d["src"] = x.Source; d["customer"] = o.Customer; d["phone"] = o.Phone ?? ""; d["reason"] = x.ReasonText ?? ""; d["attempts"] = x.Attempts;
                return d;
            }).ToList()));
        }
        // this page's two switches, kept next to «متجري»'s own settings of the same link (ship-set would reset those)
        internal static void OuterPrefs(SqlConnection c, StoreInfo s, Dictionary<string, object> b)
        {
            var co = Of(Str(b, "c", 10)); var k = co == null ? null : Link(c, s.Id, co.Id); if (k == null) throw new ShopException("link", "اربط الشركة الأول.");
            object v;
            if (b.TryGetValue("rescue", out v) && v is bool) k.Set["rescue"] = (bool)v;   // «رسالة الإنقاذ» to the customer after a failed attempt
            if (b.TryGetValue("tell", out v) && v is bool) k.Set["tell"] = (bool)v;       // the owner hears it on WhatsApp
            Exec(c, "UPDATE dbo.Carriers SET Defaults=@d WHERE StoreId=@s AND Company=@c", "@d", ShopJson.Write(k.Set), "@s", s.Id, "@c", co.Id);
        }
        // a waybill the owner typed for one of their orders: by the order's number, or the customer's phone (the newest order)
        internal static string OuterWatchByHand(SqlConnection c, StoreInfo s, Dictionary<string, object> b, out long id)
        {
            id = 0; string q = Str(b, "order", 60).Trim(), company = Str(b, "c", 10), tracking = Str(b, "tracking", 80);
            if (q.Length == 0) return "اكتب رقم الأوردر أو رقم موبايل الزبون.";
            string digits = Regex.Replace(q, @"\D", ""), name = q.TrimStart('#');
            string src = null, oid = null, oname = null, phone = null; decimal total = 0;
            using (var cmd = Db.Cmd(c, @"SELECT TOP 1 Source, OrderId, OrderName, Phone, ISNULL(Total,0) FROM dbo.CrmOrders WHERE StoreId=@s AND Source IN " + OuterIn + @"
                AND (OrderName=@q OR OrderName=@h OR REPLACE(OrderName,'#','')=@n OR OrderId=@q OR (LEN(@d)>=9 AND RIGHT(Phone,9)=RIGHT(@d,9))) ORDER BY OrderedAt DESC",
                "@s", s.Id, "@q", q, "@h", "#" + name, "@n", name, "@d", digits))
            using (var r = cmd.ExecuteReader())
                if (r.Read()) { src = (string)r[0]; oid = (string)r[1]; oname = r[2] as string; phone = r[3] as string; total = Convert.ToDecimal(r[4]); }
            if (oid == null) return "مالقيناش أوردر من متجرك بالرقم ده في «زبايني».";
            return Watch(c, s.Id, src, oid, oname, phone, total, company, tracking, out id);
        }
    }

    // api/ship-out.ashx: the owner's «🚚 شركات الشحن» outside «متجري» (Shopify / EasyOrders). The links themselves are Carriers.Post's.
    public class CarrierOuterHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        static readonly HashSet<string> Posts = new HashSet<string> { "ship-link", "ship-unlink", "ship-ask" };

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                Func<Task> later = null; string a = (req.QueryString["a"] ?? "").ToLowerInvariant();
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (!Shops.Ready || !Carriers.OuterOn(c, s)) { Web.Error(res, 403, "not_open", "شركات الشحن بتشتغل مع أوردرات متجرك: اربطه الأول."); return; }
                    if (req.HttpMethod == "GET")
                    {
                        if (!Web.Allow("ship-out-get:" + s.Id, 1500, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "طلبات كتير، استنى شوية."); return; }
                        int page; int.TryParse(req.QueryString["page"], out page);
                        if (a == "ship-list") Web.Json(res, 200, Carriers.OuterList(c, s, req.QueryString["f"] ?? "", page, req.QueryString["src"] ?? ""));
                        else Web.Json(res, 200, Carriers.OuterTab(c, s, req.QueryString["src"] ?? ""));
                        return;
                    }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    if (!Web.Allow("ship-out-post:" + s.Id, 300, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "تعديلات كتير، استنى شوية وجرّب تاني."); return; }
                    var b = Web.Body(req, 20000); a = ShopJson.Str(ShopJson.At(b, "a"), 20).ToLowerInvariant();
                    if (a == "ship-watch")
                    {
                        long id; var why = Carriers.OuterWatchByHand(c, s, b, out id);
                        if (why != null) { Web.Error(res, 400, "watch", why); return; }
                        Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "id", id } }); return;
                    }
                    if (a == "ship-prefs") { Carriers.OuterPrefs(c, s, b); Web.Json(res, 200, Carriers.OuterTab(c, s, ShopJson.Str(ShopJson.At(b, "src"), 10))); return; }
                    if (a == "ship-stop")
                    {
                        long id; long.TryParse(ShopJson.Str(ShopJson.At(b, "id"), 20), out id);
                        Carriers.Exec(c, "UPDATE dbo.Shipments SET State='off', Error=N'وقّفت متابعتها' WHERE StoreId=@s AND Id=@i AND Source IN " + Carriers.OuterIn + " AND State='live'", "@s", s.Id, "@i", id);
                        Web.Json(res, 200, Carriers.OuterList(c, s, "", 0, ShopJson.Str(ShopJson.At(b, "src"), 10))); return;
                    }
                    if (!Posts.Contains(a) || !Carriers.Post(c, s, null, a, b, res, out later)) { Web.Error(res, 400, "bad_request"); return; }
                }
                if (later != null) await later();
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (ShopException ex) { Web.Json(res, 400, new Dictionary<string, object> { { "error", ex.Code }, { "message", ex.Message } }); }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }
    }
}
