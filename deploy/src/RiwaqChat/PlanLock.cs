// «محدش يستخدم أي ميزة من غير اشتراك» (the user, 2026-12-01): once the free trial ended with no plan, or the plan ended
// (Billing.Locked), the store owner can't change anything on their account but what gets them a plan again:
//   - open: «باقتي» (plans.ashx: plan requests, coupons, the WhatsApp service, the store's rent), support, the account
//     (auth.ashx, app.ashx: password, devices, delete), switching stores (brands.ashx), and reading (GET) anything;
//   - «متجري» (shop.ashx, team.ashx) stays open while its own rent runs (or its free days, or the grace after the rent), and a merchant's
//     second store's while the main store's trial or plan runs (ShopBrands.MainOpen);
//   - every other owner endpoint answers a write with 403 account_locked.
// The assistant itself already stopped (Billing.LimitReached), and the gated features with it (PlanGate.Allows); «محادثاتي» checks its own
// plan (Inbox.On). The dashboard and the phone app show the lock before anything gets here (me.lock, Me.Describe).
using System;
using System.Collections.Generic;
using System.Web;

namespace RiwaqChat
{
    public class PlanLockModule : IHttpModule
    {
        public void Init(HttpApplication app) { app.PostAuthorizeRequest += (s, e) => Check(((HttpApplication)s).Context); }
        public void Dispose() { }

        // the owner's features: a write here needs a running trial or plan
        static readonly HashSet<string> Locked = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "store", "knowledge", "whatsapp", "wa-lines", "meta", "meta-connect", "telegram", "easyorders", "woocommerce", "chatorders", "customers",
            "growth", "offers", "council", "gaps", "conflicts", "stats", "logo", "ship-out" };
        // «متجري»: open while the rent runs
        static readonly HashSet<string> ShopOnes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "shop", "team", "ship-size" };   // ship-size: «📏 حجم الشحنات», «متجري»'s and Shopify / EasyOrders'

        public const string Message = "حسابك مقفول لحد ما تشترك في باقة. كل حاجة محفوظة زي ما هي، وأول ما الاشتراك يتفعّل كل المميزات بترجع.";

        static void Check(HttpContext ctx)
        {
            var req = ctx.Request;
            if (req.HttpMethod == "GET" || req.HttpMethod == "HEAD" || req.HttpMethod == "OPTIONS") return;
            // FilePath, not Url.AbsolutePath: /api/knowledge.ashx/x runs knowledge.ashx too (ASP.NET path info), and the name must come
            // from the handler that runs, whatever is added after it
            string path = req.FilePath ?? "";
            int slash = path.LastIndexOf('/');
            if (slash < 0 || !path.EndsWith(".ashx", StringComparison.OrdinalIgnoreCase) || path.IndexOf("/api/", StringComparison.OrdinalIgnoreCase) < 0) return;
            string name = path.Substring(slash + 1, path.Length - slash - 1 - 5);
            bool shop = ShopOnes.Contains(name);
            if (!shop && !Locked.Contains(name)) return;
            if (!Db.Configured || Web.CurrentStoreId(ctx) == null) return;   // no owner signed in: the handler answers as it always did
            try
            {
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null || !Billing.Locked(c, s)) return;
                    if (shop)
                    {
                        var sh = Shops.ByStore(c, s.Id);
                        if (sh != null && (Shops.HasService(c, s, sh) || Shops.InGrace(c, s, sh) || Shops.InFree(sh))) return;
                        if (ShopBrands.MainOpen(c, s)) return;   // a second store is built while the main store's trial or plan runs (ShopBrands.cs)
                    }
                    var res = ctx.Response;
                    res.Cache.SetCacheability(HttpCacheability.NoCache);
                    Web.Error(res, 403, "account_locked", Message);
                    ctx.ApplicationInstance.CompleteRequest();
                }
            }
            catch (Exception ex)
            {
                // an owner's write on a locked-kind endpoint we couldn't check: stop it (try again) rather than let it through
                Log.Error(ex);
                try { Web.Error(ctx.Response, 503, "try_again", "حصلت مشكلة، جرّب تاني بعد شوية."); ctx.ApplicationInstance.CompleteRequest(); } catch { }
            }
        }
    }
}
