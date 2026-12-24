// Features that only some plans include. The super admin picks, per feature, the lowest plan that has it
// (AppSettings "MinPlan_<feature>"; Seed() set them once to match the pricing-page cards). WhatsApp isn't gated by plan:
// it's inside every plan (WaAccount.HasService).
// Who gets what (the user's rule, 2026-11-17):
//   - the free trial (while it lasts): every feature;
//   - a store on an active plan: the features whose minimum is its plan or a lower one (no minimum = every plan);
//   - no active plan (trial over, or the plan ended): every feature is locked.
//   shopify : linking a Shopify store (quick or full)
//   easyorders : linking an EasyOrders store and its order confirmation (follows shopify's minimum until set)
//   tracking: order tracking in the chat ("where's my order?"), Shopify and EasyOrders
//   bothstores : Shopify AND EasyOrders linked together (one of them is the norm: two catalogs cost more of the quota);
//                until the super admin picks a minimum it's the top active plan, never "open to everyone"
//   files   : uploading PDF, Word and Excel files (typed text, .txt, .csv and .md stay open); from «الاقتصادية» up since 2026-12-04
//             (the files-economy migration; it was from «الأساسية»)
//   styles  : the fun and "any store" bubble styles and custom colors (classic styles, the bear and the 12 swatches stay open)
//   delivery: the delivery-day message on WhatsApp (Delivery.cs), on top of the store link and the WhatsApp plan
//   carts / waimages / restock / report / handoff: the WhatsApp growth features (Carts.cs, the bot reading images, Restock.cs,
//            WeeklyReport.cs, Handoff.cs). They need the WhatsApp service; open to every plan until the super admin picks a minimum.
//   messenger / instagram: the assistant answering the store's Facebook Page / Instagram account (Meta.cs); open to every plan until set
//   broadcast: «ابعت عرض», an offer from the store's WhatsApp number to its customers (Offers.cs). Needs the WhatsApp service; open to every
//              plan («الاقتصادية» too, the user 2026-11-23) until the super admin picks a minimum
//   telegram: the assistant answering on the store's own Telegram bot (Telegram.cs); open to every plan until set
//   crm: «زبايني», a file per customer (Crm.cs); open to every plan · crmgroups / returns: the ready-made groups and the returns alert,
//        from «المتقدمة» (the crm migration set it; the super admin can change it)
//   carriers: Bosta, ShipBlu, J&T, Aramex for a rented store's orders (Carriers.cs): no minimum means open to every store (Carriers.On; the admin may close it)
//   inbox: SellyChat («💬 محادثاتي»), one inbox where the owner and their team answer every channel (Inbox.cs): closed too until a minimum (Inbox.On)
// The dashboard hides what the store's plan doesn't include (Hidden(), sent as "hide" in the store's data), and asks
// api/locks.ashx which features are locked right now (an ended plan: the renew card).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public static class PlanGate
    {
        public static readonly string[] Features = { "shopify", "files", "styles", "chatorders", "easyorders", "woocommerce", "tracking", "bothstores", "delivery", "carts", "waimages", "restock", "report", "handoff", "messenger", "instagram", "broadcast", "telegram", "crm", "crmgroups", "returns", "carriers", "inbox", "stats", "statsplus" };
        public static readonly HashSet<string> FreeStyles = new HashSet<string> { "classic", "pill", "agent", "minimal", "orb", "duo", "wave", "mail", "phone", "bear" };
        public static readonly HashSet<string> FreeColors = new HashSet<string> { "#e8774a", "#e8a33d", "#d64545", "#e84a8a", "#9b5de5", "#5b5bd6", "#1a73e8", "#0ea5a4", "#2f8f5b", "#6b8e23", "#1f3a5f", "#222222" };
        public static readonly HashSet<string> LockedFileTypes = new HashSet<string> { "pdf", "docx", "xlsx" };
        public const string DefaultStyle = "classic", DefaultColor = "#e8774a";

        static readonly Dictionary<string, string> Names = new Dictionary<string, string> {
            { "shopify", "ربط Shopify" }, { "tracking", "تتبع الأوردرات في الشات" }, { "files", "رفع ملفات PDF و Word و Excel" }, { "styles", "أشكال الشات والألوان ولوجو متجرك" }, { "chatorders", "الطلب من الشات" },
            { "easyorders", "ربط EasyOrders" }, { "woocommerce", "ربط WooCommerce" },
            { "bothstores", "ربط أكتر من متجر مع بعض (Shopify و EasyOrders و WooCommerce)" }, { "delivery", "رسالة يوم التوصيل على واتساب" },
            { "carts", "استرجاع السلة المتروكة على واتساب" }, { "waimages", "المساعد يفهم الصور على واتساب" }, { "restock", "«بلّغني لما يرجع»" },
            { "report", "التقرير الأسبوعي على واتساب" }, { "handoff", "التحويل ليك لما الزبون يحتاجك" },
            { "messenger", "المساعد على المسنجر" }, { "instagram", "المساعد على الإنستجرام" }, { "broadcast", "«ابعت عرض» على الواتساب" }, { "telegram", "المساعد على تيليجرام" },
            { "crm", "«زبايني»" }, { "crmgroups", "مجموعات الزباين الجاهزة" }, { "returns", "تنبيه المرتجع" }, { "carriers", "ربط شركات الشحن" }, { "inbox", "SellyChat: رسايل كل القنوات في مكان واحد" }, { "stats", "«تحليلات متجري»" }, { "statsplus", "التحليلات الكاملة: المكسب والخسارة والنصايح" } };

        static readonly string[] ShopOnly = { "shopify", "easyorders", "woocommerce", "bothstores", "tracking", "delivery", "carts", "restock", "returns", "carriers" };

        public static int MinPlanId(SqlConnection c, string feature)
        {
            int id;
            if (int.TryParse(Billing.Get(c, "MinPlan_" + feature) ?? "", out id) && id > 0) return id;
            // EasyOrders is the same kind of feature as Shopify: until the super admin picks its own minimum, it follows Shopify's
            if (feature == "easyorders" || feature == "woocommerce") return MinPlanId(c, "shopify");
            // both stores at once is an upsell: until a minimum is picked, only the top active plan has it
            if (feature == "bothstores") { var top = Billing.Plans(c, true).LastOrDefault(p => p.IsActive); return top != null ? top.Id : 0; }
            return 0;
        }

        // Once: each feature's minimum plan as the pricing-page cards say (plans by rank: الأساسية, المتقدمة, الاحترافية).
        // The super admin can change any of them afterwards; this never runs again. A plan that includes WhatsApp («الاقتصادية», below
        // الأساسية) is left out of the ranks: its gated features are Messenger and Instagram (open to every plan) and, since 2026-12-04, the
        // PDF / Word / Excel files, which start at it. Since 2026-11-23
        // الأساسية has the Shopify / EasyOrders link too (the plan-economy migration moved it there on databases seeded before).
        public static void Seed(SqlConnection c)
        {
            try
            {
                if (Billing.Get(c, "PlanGateSeed") == "1") return;
                var plans = Billing.Plans(c, false).Where(p => !p.NoDiscounts).ToList();   // all but «الاقتصادية» (every plan has WhatsApp since 2026-12-01)
                if (plans.Count == 0) return;
                Func<int, string> rank = i => plans[Math.Min(i, plans.Count - 1)].Id.ToString();
                var first = Billing.Plans(c, false).FirstOrDefault();   // the cheapest plan, «الاقتصادية» when there is one
                var min = new Dictionary<string, string> {
                    { "files", first != null ? first.Id.ToString() : rank(0) }, { "styles", rank(0) },   // files: «الاقتصادية» too since 2026-12-04
                    { "carts", rank(0) }, { "waimages", rank(0) }, { "restock", rank(0) }, { "report", rank(0) }, { "handoff", rank(0) },
                    { "shopify", rank(0) }, { "easyorders", rank(0) }, { "chatorders", rank(1) }, { "delivery", rank(1) },
                    { "tracking", rank(2) }, { "bothstores", rank(2) } };
                foreach (var kv in min) Billing.Set(c, "MinPlan_" + kv.Key, kv.Value);
                Billing.Set(c, "PlanGateSeed", "1");
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---- one store system per plan: Shopify, EasyOrders or WooCommerce; more than one together needs "bothstores" ----
        public static bool ShopifyLinked(StoreInfo s) { return !string.IsNullOrEmpty(s.ShopifyDomain) || !string.IsNullOrEmpty(s.ShopifyClientId); }
        public static string SystemName(string key) { return key == "shopify" ? "Shopify" : key == "easyorders" ? "EasyOrders" : key == "woocommerce" ? "WooCommerce" : key == "zid" ? "Zid" : key == "salla" ? "سلة" : key; }

        // The system(s) already linked that stand in the way of linking `linking` ("shopify" / "easyorders" / "woocommerce"), or null
        public static string OtherStore(StoreInfo s, string linking)
        {
            var other = new List<string>();
            if (linking != "shopify" && ShopifyLinked(s)) other.Add("Shopify");
            if (linking != "easyorders" && EasyOrders.Connected(s)) other.Add("EasyOrders");
            if (linking != "woocommerce" && WooCommerce.Connected(s)) other.Add("WooCommerce");
            if (linking != "zid" && Zid.Connected(s)) other.Add("Zid");
            if (linking != "salla" && Salla.Connected(s)) other.Add("سلة");
            return other.Count == 0 ? null : string.Join(" و ", other);
        }

        public static bool BothBlocked(SqlConnection c, StoreInfo s, string linking) { return OtherStore(s, linking) != null && !Allows(c, s, "bothstores"); }

        public static void DenyBoth(HttpResponse res, SqlConnection c, StoreInfo s, string linking)
        {
            PlanInfo offer; Allows(c, s, "bothstores", out offer);
            string other = OtherStore(s, linking), mine = SystemName(linking);
            Web.Error(res, 403, "plan_locked", "متجرك مربوط بـ " + other + "، وباقتك بتسمح بمتجر واحد بس. ربط " + mine + " و " + other + " مع بعض"
                + (offer != null ? " متاح من باقة «" + offer.Name + "». رقّي باقتك من «باقتي»، أو ألغي ربط " + other + " الأول." : " مش متاح في باقتك. ألغي ربط " + other + " الأول."));
        }

        public static bool Allows(SqlConnection c, StoreInfo s, string feature) { PlanInfo o; return Allows(c, s, feature, out o); }

        public static bool Allows(SqlConnection c, StoreInfo s, string feature, out PlanInfo offer)
        {
            offer = null;
            if (s == null) return false;
            if (s.IsAdmin) return true;   // the platform's own stores (Sellybot's chat) have everything
            if (Billing.OnTrial(s) && !Billing.TrialEnded(c, s)) return true;   // the free trial has every feature
            return Check(c, s, MinPlanId(c, feature), out offer);   // minimum 0 = any active plan; no active plan = locked
        }

        // Is the store on minId's plan or a higher one (active, not expired)? When not, offer = the plan to suggest:
        // its own plan to renew if that one qualifies, otherwise the first active plan from the minimum up.
        // Plans rank by SortOrder, then price. minId 0 = any paid plan.
        public static bool Check(SqlConnection c, StoreInfo s, int minId, out PlanInfo offer)
        {
            offer = null;
            var all = Billing.Plans(c, true);
            int minRank = minId > 0 ? all.FindIndex(p => p.Id == minId) : -1;   // a deleted minimum = any paid plan
            int myRank = s.PlanId.HasValue ? all.FindIndex(p => p.Id == s.PlanId.Value) : -1;
            bool paid = s.PlanId.HasValue && !Billing.Expired(s);
            if (paid && (minRank < 0 || myRank >= minRank)) return true;
            if (!paid && myRank >= 0 && myRank >= minRank && all[myRank].IsActive && !all[myRank].OncePerStore) { offer = all[myRank]; return false; }   // «عرض الشهرين» is never renewed
            for (int i = Math.Max(0, Math.Max(minRank, paid ? myRank + 1 : 0)); i < all.Count; i++)
                if (all[i].IsActive && !all[i].OncePerStore) { offer = all[i]; break; }
            return false;
        }

        // Does this plan include the feature (its minimum is this plan or a lower one; no minimum = every plan)? The pricing cards say
        // the channels from it (the CRO review, 2026-12-04: «الاقتصادية» listed Messenger and Instagram and «الأساسية» didn't).
        public static bool PlanHas(SqlConnection c, int planId, string feature, List<PlanInfo> all = null)
        {
            all = all ?? Billing.Plans(c, true);
            int minId = MinPlanId(c, feature), minRank = minId > 0 ? all.FindIndex(p => p.Id == minId) : -1, rank = all.FindIndex(p => p.Id == planId);
            return minRank < 0 || (rank >= 0 && rank >= minRank);
        }

        // What the dashboard shows (the user's rule, 2026-11-23): each store sees only its own plan's features, in the menu and inside
        // the pages; a feature its plan doesn't include is hidden, not shown locked (plans are compared and upgraded from «باقتي» alone).
        //   - the free trial: everything;
        //   - a plan, running or ended: that plan's features (an ended plan keeps its pages, and the assistant stays stopped until renewal);
        //   - the trial over with no plan: only what every plan has.
        // Allows() still decides what actually works; this only decides what's drawn.
        public static List<string> Hidden(SqlConnection c, StoreInfo s)
        {
            var hidden = new List<string>();
            // a clinic, a beauty centre, a service business (AdVisits.cs): the shop systems and the couriers aren't theirs, unless one is already linked
            if (s != null && !s.IsAdmin && s.Biz != null && !ShopifyLinked(s) && !EasyOrders.Connected(s) && !WooCommerce.Connected(s) && !Zid.Connected(s) && !Salla.Connected(s)) hidden.AddRange(ShopOnly);
            if (s == null || s.IsAdmin || (Billing.OnTrial(s) && !Billing.TrialEnded(c, s))) return hidden;
            var all = Billing.Plans(c, true);
            int myRank = s.PlanId.HasValue ? all.FindIndex(p => p.Id == s.PlanId.Value) : -1;
            if (myRank < 0) myRank = all.FindIndex(p => p.IsActive);   // no plan (or a deleted one): what the cheapest plan has
            foreach (var f in Features)
            {
                int minId = MinPlanId(c, f), minRank = minId > 0 ? all.FindIndex(p => p.Id == minId) : -1;
                if (minRank >= 0 && (myRank < 0 || myRank < minRank) && !hidden.Contains(f)) hidden.Add(f);
            }
            return hidden;
        }

        // What the dashboard needs to draw an upgrade card for this plan
        public static Dictionary<string, object> OfferJson(SqlConnection c, StoreInfo s, PlanInfo offer)
        {
            var cur = s.PlanId.HasValue ? Billing.Plan(c, s.PlanId.Value) : null;
            return new Dictionary<string, object> {
                { "id", offer.Id }, { "name", offer.Name }, { "price", Billing.FinalPrice(offer) }, { "listPrice", offer.PriceEgp }, { "days", offer.DurationDays },
                { "renew", s.PlanId == offer.Id }, { "expired", Billing.Expired(s) }, { "current", cur != null ? cur.Name : "" } };
        }

        // feature -> offer (locked) or null (open), for every gated feature
        public static Dictionary<string, object> Locks(SqlConnection c, StoreInfo s)
        {
            var d = new Dictionary<string, object>();
            foreach (var f in Features)
            {
                PlanInfo offer;
                if (Allows(c, s, f, out offer)) d[f] = null;
                else d[f] = offer != null ? OfferJson(c, s, offer) : (object)new Dictionary<string, object> { { "id", 0 }, { "name", "" } };
            }
            return d;
        }

        // The error a locked action returns (the dashboard shows the upgrade card before it gets here)
        public static void Deny(HttpResponse res, SqlConnection c, StoreInfo s, string feature)
        {
            PlanInfo offer; Allows(c, s, feature, out offer);
            Web.Error(res, 403, "plan_locked", Names[feature] + (offer != null ? " متاح من باقة «" + offer.Name + "». رقّي باقتك من «باقتي»." : " مش متاح في باقتك."));
        }

        // Applied to a store before it answers customers: what its plan doesn't include is switched off
        // (a store that moved to a lower plan keeps its settings; they come back when it upgrades).
        public static void Apply(SqlConnection c, StoreInfo s)
        {
            if (s == null) return;
            try
            {
                if (s.ShopifyOrders && !Allows(c, s, "shopify")) s.ShopifyOrders = false;
                if (s.EoOrders && !Allows(c, s, "easyorders")) s.EoOrders = false;
                if (s.WooOrders && !Allows(c, s, "woocommerce")) s.WooOrders = false;
                if ((s.ShopifyOrders || s.EoOrders || s.WooOrders || s.ZidOrders || s.SallaOrders) && !Allows(c, s, "tracking")) { s.SallaOrders = false; s.ZidOrders = false; s.ShopifyOrders = false; s.EoOrders = false; s.WooOrders = false; }
                s.ShipFile = ShipSheet.On(c, s);   // a shipping company's file (ShipSheet.cs): the same plan rule as the order tracking
                bool lockedStyle = !FreeStyles.Contains(s.BubbleStyle ?? ""), lockedColor = !FreeColors.Contains((s.BrandColor ?? "").ToLowerInvariant());
                if ((lockedStyle || lockedColor) && !Allows(c, s, "styles"))
                {
                    if (lockedStyle) s.BubbleStyle = DefaultStyle;
                    if (lockedColor) s.BrandColor = DefaultColor;
                }
            }
            catch (Exception ex) { Log.Error(ex); }   // never stop a chat over this
        }
    }

    // api/locks.ashx
    //   store owner (GET): { shopify, files, styles } -> null when open, or the plan to offer
    //   super admin (GET ?admin=1): { features: [{key, name, minPlan}], plans: [...] };  (POST ?admin=1) { feature, minPlan }
    public class LocksHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        public override Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return Task.CompletedTask; }
            try
            {
                using (var c = Db.Open())
                {
                    if (req.QueryString["admin"] == "1")
                    {
                        var adminId = AdminAuth.Valid(ctx, c);
                        bool ok = false;
                        ok = adminId.HasValue;
                        if (!ok) { Web.Error(res, 401, "not_logged_in"); return Task.CompletedTask; }
                        if (req.HttpMethod == "POST")
                        {
                            if (!Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return Task.CompletedTask; }
                            var b = Web.Body(req, 1000);
                            var f = (Web.Str(b, "feature", 20) ?? "").ToLowerInvariant();
                            if (!PlanGate.Features.Contains(f)) { Web.Error(res, 400, "bad_request"); return Task.CompletedTask; }
                            int mp; Billing.Set(c, "MinPlan_" + f, int.TryParse(Web.Str(b, "minPlan", 12) ?? "", out mp) && mp > 0 ? mp.ToString() : "");
                        }
                        Web.Json(res, 200, AdminState(c));
                        return Task.CompletedTask;
                    }

                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return Task.CompletedTask; }
                    Web.Json(res, 200, PlanGate.Locks(c, s));
                }
            }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
            return Task.CompletedTask;
        }

        // The admin's «المميزات حسب الباقة» table (admin.html renderGates), drawn in this order: { group, key, icon, name, hint }
        static readonly string[][] Groups = {
            new[] { "store", "🛍️ ربط المتجر والطلبات", "" },
            new[] { "bot", "🤖 المساعد وشكله", "" },
            new[] { "wa", "📱 على الواتساب", "الواتساب نفسه جوه كل الباقات" },
            new[] { "chan", "💬 قنوات تانية", "" },
            new[] { "crm", "👥 الزباين", "" },
            new[] { "shop", "📦 «متجري»", "" } };
        static readonly string[][] Rows = {
            new[] { "store", "shopify", "🛍️", "ربط Shopify", "" },
            new[] { "store", "easyorders", "🧡", "ربط EasyOrders وتأكيد طلباته", "" },
            new[] { "store", "woocommerce", "🟣", "ربط WooCommerce وتأكيد طلباته", "" },
            new[] { "store", "bothstores", "🔗", "أكتر من متجر مع بعض", "متجر واحد هو الطبيعي (Shopify أو EasyOrders أو WooCommerce)، وأكتر من واحد بياكل من الرصيد أكتر" },
            new[] { "store", "chatorders", "🛒", "الطلب من الشات على Shopify", "على «متجري» الطلب من الشات في كل الباقات" },
            new[] { "store", "tracking", "📦", "تتبع الأوردرات في الشات", "«طلبي فين؟» من Shopify و EasyOrders و WooCommerce، أو من ملف شركة الشحن" },
            new[] { "bot", "files", "📄", "رفع ملفات PDF و Word و Excel", "الكتابة وملفات txt و csv مفتوحة للكل" },
            new[] { "bot", "styles", "🎨", "أشكال الشات المميزة والألوان الخاصة واللوجو", "الأشكال العادية والدبدوب و١٢ لون مفتوحين للكل" },
            new[] { "bot", "handoff", "🙋", "التحويل لصاحب المتجر", "لما الزبون يحتاج حد يكلّمه" },
            new[] { "wa", "delivery", "📅", "رسالة يوم التوصيل", "" },
            new[] { "wa", "carts", "🧺", "استرجاع السلة المتروكة", "" },
            new[] { "wa", "waimages", "📷", "المساعد يفهم الصور", "" },
            new[] { "wa", "restock", "🔔", "«بلّغني لما يرجع»", "" },
            new[] { "wa", "report", "📊", "التقرير الأسبوعي", "" },
            new[] { "wa", "broadcast", "📣", "«ابعت عرض»", "" },
            new[] { "chan", "messenger", "💬", "المساعد على المسنجر", "" },
            new[] { "chan", "instagram", "📸", "المساعد على الإنستجرام", "" },
            new[] { "chan", "telegram", "✈️", "المساعد على تيليجرام", "" },
            new[] { "chan", "inbox", "📥", "«محادثاتي» (SellyChat)", "رسايل كل القنوات والفريق في مكان واحد" },
            new[] { "crm", "crm", "👥", "«زبايني»", "ملف لكل زبون" },
            new[] { "crm", "crmgroups", "🎯", "مجموعات الزباين الجاهزة", "" },
            new[] { "crm", "returns", "↩️", "تنبيه المرتجع", "" },
            new[] { "shop", "carriers", "🚚", "شركات الشحن", "Bosta و ShipBlu و J&T و Aramex لطلبات «متجري»" } };

        // What «no plan picked» (an empty MinPlan_<f>) means, per feature:
        //   all = every plan (and the trial) · open = every store, plan or not (Carriers.On) · closed = nobody (Inbox.On)
        //   follow = whatever Shopify's minimum is (MinPlanId) · none = the top active plan, so the table offers no «everyone» for it
        static string Zero(string f) { return f == "carriers" ? "open" : f == "inbox" ? "closed" : f == "easyorders" || f == "woocommerce" ? "follow" : f == "bothstores" ? "none" : "all"; }

        static Dictionary<string, object> AdminState(SqlConnection c)
        {
            var rows = Rows.Where(r => PlanGate.Features.Contains(r[1])).ToList();
            foreach (var f in PlanGate.Features) if (!rows.Any(r => r[1] == f)) rows.Add(new[] { "other", f, "✨", f, "" });   // a feature added without a row here still shows
            var features = rows.Select(r =>
            {
                string f = r[1], force = null, note = null;
                // switches elsewhere that override this table: force = what really happens now, so a plan picked here never looks like it decides
                if (f == "carriers" && Billing.Get(c, "CarriersOff") == "1") { force = "closed"; note = "اختيارك هنا بيرجع يشتغل لما تفتحها من كارت «شركات الشحن» في «المتاجر المؤجرة»"; }
                if (f == "inbox" && Billing.Get(c, "InboxAll") == "1") { force = "all"; note = "اختيارك هنا مش بيفرق طول ما هي مفتوحة لكل المتاجر من كارت «محادثاتي»"; }
                return new Dictionary<string, object> { { "key", f }, { "group", r[0] }, { "icon", r[2] }, { "name", r[3] }, { "hint", r[4] },
                    { "minPlan", PlanGate.MinPlanId(c, f) }, { "set", !string.IsNullOrEmpty(Billing.Get(c, "MinPlan_" + f)) }, { "zero", Zero(f) }, { "force", force }, { "note", note } };
            }).ToList();
            var groups = Groups.Select(g => new Dictionary<string, object> { { "key", g[0] }, { "name", g[1] }, { "hint", g[2] } }).ToList();
            if (rows.Any(r => r[0] == "other")) groups.Add(new Dictionary<string, object> { { "key", "other" }, { "name", "✨ تانية" }, { "hint", "" } });
            // every plan in rank order (PlanGate.Check ranks hidden plans too); the page shows a hidden one only when a feature starts from it
            return new Dictionary<string, object> { { "features", features }, { "groups", groups },
                { "plans", Billing.Plans(c, true).Select(p => new Dictionary<string, object> { { "id", p.Id }, { "name", p.Name }, { "price", Billing.FinalPrice(p) }, { "active", p.IsActive } }).ToList() } };
        }
    }
}
