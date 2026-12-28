// Store owner accounts (sign up / log in), store settings, and the admin overview.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Web;

namespace RiwaqChat
{
    static class Me
    {
        public static Dictionary<string, object> Describe(SqlConnection c, StoreInfo s)
        {
            var u = Db.PlanUsage(c, s.Id);   // the plan's month: the trial's messages before it don't count
            int pct = Storage.Percent(c);
            var storage = new Dictionary<string, object> { { "percent", pct }, { "nearlyFull", pct >= 90 }, { "full", pct >= 98 } };
            if (s.IsAdmin) { storage["usedMB"] = Math.Round(Storage.UsedMB(c), 1); storage["capacityMB"] = Storage.CapacityMB; }
            int items, chars;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*), ISNULL(SUM(CAST(LEN(Content) AS BIGINT)),0) FROM dbo.KnowledgeItems WHERE StoreId=@s", "@s", s.Id))
            using (var r = cmd.ExecuteReader()) { r.Read(); items = Convert.ToInt32(r[0]); chars = Convert.ToInt32(r[1]); }
            return new Dictionary<string, object>
            {
                { "id", s.Id }, { "slug", s.Slug }, { "name", s.Name }, { "email", s.OwnerEmail }, { "isAdmin", s.IsAdmin },
                { "slugFixed", SlugChange.Fixed(s) },   // «غيّر لينك الشات» isn't offered (the platform's own stores)
                { "phone", s.OwnerPhone ?? "" },   // the owner's own WhatsApp (sign-up): the phone app sends them links there
                { "appMin", StoreApp.MinVersion(c) },   // the lowest merchant phone app version that still works (AppSettings AppMin, "" = any)
                { "deleteAsked", StoreApp.DeleteAsked(s) },   // «احذف حسابي» was asked: when (ISO), or "" (StoreApp.cs)
                { "shop", Shops.MeJson(c, s) },   // show «متجري» (SellyStore, Shop.cs): null = not open to this store
                { "meta", MetaApp.Visible(c, s) },   // show the «مسنجر وإنستجرام» tab (Meta.cs)
                { "linked", Linked(c, s.Id) },   // Messenger / Instagram / Telegram linked and on: the home's «إزاي بيشتغل» and its cards
                { "gaps", Gaps.OpenCount(c, s.Id) },   // «❓ أسئلة المساعد ماعرفش يرد عليها» waiting for the owner (Gaps.cs): the number on «🎓 علّم مساعدك»
                { "conflicts", Conflicts.OpenCount(c, s.Id) },
                { "needs", Needs.Waiting(c, s.Id) },   // «زباين محتاجينك» (Needs.cs): customers still waiting for the store, the number on its menu item   // «⚠️ حاجات مكتوبة بطريقتين» waiting (DataConflicts.cs): the banner on every page
                { "hide", Inbox.Hide(c, s, Council.Hide(c, s, PlanGate.Hidden(c, s))) },   // the features this store's plan doesn't include: the dashboard doesn't draw them
                { "lock", LockJson(c, s) },
                { "money", Money.Json(c, Money.Foreign(c, s)) },   // dollars for an account outside Egypt, and whether paying by card is on (Money.cs, XPay.cs)
                { "created", s.CreatedAt.ToString("yyyy-MM-dd") },   // the account's first day: «الجديد في Sellybot» shows only what came after it
                { "newsSeen", StoreApp.NewsSeen(c, s) },   // …and the newest of it this account has seen on any browser or phone (StoreApp.cs)
                { "appGift", AppGift.Json(c, s) },
                { "appGiftAsk", AppGift.Ask(c, s) },
                { "onceUsed", Billing.OnceUsed(c, s).ToArray() },   // «عرض الشهرين»: once-only plans this merchant already asked for («باقتي» hides them)   // …or, while this owner never had one, how much it is worth: «باقتي» says how to get it (0 = no)
                { "shipOut", Carriers.OuterOn(c, s) },   // «🚚 شركات الشحن» for Shopify / EasyOrders orders (CarrierOuter.cs)   // «🎁 هدية الأبلكيشن»: the owner's own discount code while it can be used; the website only, never the phone app (AppGift.cs)
                { "shipOutCan", Carriers.OuterCan(c, s) },   // …its tab may show before Shopify / EasyOrders is linked (says «اربط متجرك الأول»); shipOut = linked and drawn
                { "rentGift", Shops.Visible(c, s) ? RentGift.Json(c, s) : null },   // a plan's free «متجري» month: waiting / given / offer (RentGift.cs)   // the trial or the plan ended: everything closed but «باقتي», support and the account (PlanLock.cs); null = open
                { "status", s.Status }, { "paused", Pause.Json(s) }, { "botStop", BotStop.Json(s) }, { "quietMin", s.QuietMin }, { "biz", s.Biz ?? "" }, { "botName", s.BotName }, { "welcome", s.Welcome ?? "" }, { "instructions", s.Instructions ?? "" },
                { "salla", Salla.For(c, s) ? Salla.Describe(c, s) : null },   // «سلة» under «ربط بحساباتك»: null = not shown to this store (Salla.cs)
                { "siteBubble", StoreBubble.Json(s) },   // the bubble a linked Zid store shows by itself, and the owner's switch
                { "allowedOrigins", s.AllowedOrigins ?? "" }, { "bubbleStyle", s.BubbleStyle }, { "brandColor", s.BrandColor }, { "chatTitle", s.ChatTitle ?? "" }, { "suggestions", s.Suggestions ?? "" },
                { "logo", LogoHandler.Url(s) }, { "logoFit", LogoHandler.Fit(s) },   // the owner's logo as the chat bubble (StoreLogo.cs)
                { "shopify", new Dictionary<string, object> {
                    { "domain", s.ShopifyDomain ?? "" }, { "status", s.ShopifyStatus ?? "" }, { "syncedAt", s.ShopifySyncedAt.HasValue ? s.ShopifySyncedAt.Value.ToString("o") : "" },
                    // full connection (never the secret itself)
                    { "full", !string.IsNullOrEmpty(s.ShopifyClientId) }, { "shop", s.ShopifyShop ?? "" }, { "scopes", s.ShopifyScopes ?? "" },
                    { "orders", s.ShopifyOrders }, { "ordersAvailable", ShopifyAdmin.Has(s.ShopifyScopes, "read_orders") }, { "webhooks", s.ShopifyWebhooks },
                    { "missing", ShopifyAdmin.Wanted.Where(w => !ShopifyAdmin.Has(s.ShopifyScopes, w)).ToArray() },
                    { "app", ShopifyApp.OwnerJson(s) } } },   // Sellybot's own app the admin prepared for this store: the install button (ShopifyApp.cs)
                // Shopify / EasyOrders / WooCommerce orders: the invoice after «1» and «📦 اتشحن» (ExtInvoices.cs; saved by knowledge.ashx order-extras)
                { "orderExtras", new Dictionary<string, object> { { "invoice", s.ExtInvOn }, { "ship", s.ExtShipOn } } },
                { "orderConfirm", new Dictionary<string, object> {
                    { "on", s.OcOn }, { "scope", s.OcScope }, { "canCancel", ShopifyAdmin.Has(s.ShopifyScopes, OrderConfirm.Scope) },
                    { "whatsapp", !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber) },
                    { "follow", Followup.Json(c, s, "OrderConfirms") },   // the reminder / «مردّش» follow-up and the rate (Followup.cs)
                    { "recent", s.OcOn || s.OcHooked ? (object)OrderConfirm.Recent(c, s.Id, s) : new object[0] } } },
                // the delivery-day message on WhatsApp, Shopify side (EasyOrders' is in easyorders.delivery)
                { "delivery", new Dictionary<string, object> {
                    { "on", s.DnOn }, { "scope", ShopifyAdmin.Has(s.ShopifyScopes, Delivery.Scope) },
                    { "whatsapp", !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber) },
                    { "recent", s.DnOn ? (object)Delivery.Recent(c, s.Id, "shopify") : new object[0] } } },
                { "easyorders", EasyOrders.Describe(c, s) },
                { "woocommerce", WooCommerce.Describe(c, s) },
                { "zid", Zid.Describe(c, s, Zid.Open(c)) },   // its page; open = a merchant may link (until Zid approves the app: «قريب»)
                { "usage", Billing.UsageJson(c, s, u, chars) },
                { "plan", PlanWithSalla(c, s) }, { "whatsapp", Billing.WaNumber(Billing.WhatsApp(c)) },
                { "filesWa", OwnerFiles.Number(c) },   // «📲 ابعت ملفاتك على واتساب Sellybot» (OwnerFiles.cs): "" while Sellybot's own number isn't linked
                { "filesText", WaFilesLink.Text(s) },   // that button's message, with the account's code (WaFilesLink.cs): the number writing gets added to this account
                // the WhatsApp service (its own monthly subscription): on / until / price / this month's numbers, for the banners, «علّم مساعدك» and «باقتي»
                { "waService", WaAccount.ServiceJson(c, s) },
                // a request waiting for a plan that includes WhatsApp: it comes with that plan, so nothing sells the add-on meanwhile
                { "waComing", WaComing(c, s.Id) },
                // a request waiting for the admin ("plan", "upgrade", "topup", "wa", or ""), so the banners don't ask for one again
                { "pendingRequest", PendingKind(c, s.Id) },
                // the admin's latest answer to a request (last 14 days), so every page can say it was approved or rejected, and why
                { "lastReply", LastReply(c, s.Id) },
                { "supportAnswered", SupportAnswered(c, s.Id) },
                { "storage", storage },
                { "knowledge", new Dictionary<string, object> { { "items", items }, { "chars", chars }, { "maxChars", KnowledgeHandler.MaxStoreChars },
                                                                { "fullModeMaxChars", Claude.FullModeMaxChars }, { "mode", chars > Claude.FullModeMaxChars ? "search" : "full" } } },
            };
        }

        // the plan, and salla = it's paid for in Salla: {renews, endsAt, price} (SallaPlan.cs)
        static Dictionary<string, object> PlanWithSalla(SqlConnection c, StoreInfo s)
        {
            var p = Billing.StorePlan(s); var x = Salla.PlanJson(c, s); if (x != null) p["salla"] = x;
            // a merchant's second store: the plan, trial and balance are the main store's (ShopBrands.Ride); «باقتي» says so and sends
            // plans and extra messages there
            if (s.Payer != null) p["shared"] = new Dictionary<string, object> { { "id", s.Payer.Id }, { "name", s.Payer.Name ?? "" } };
            return p;
        }

        // why the account is closed, and since when; shop = «متجري» stays open (its own rent runs)
        static Dictionary<string, object> LockJson(SqlConnection c, StoreInfo s)
        {
            if (!Billing.Locked(c, s)) return null;
            bool trial = Billing.OnTrial(s); var sh = Shops.ByStore(c, s.Id);
            return new Dictionary<string, object> {
                // start = a web sign-up that hasn't picked «المجانية» yet. (Until 2026-12-03 this comment sat in the middle of the line and
                // swallowed "at" and "plan", so the lock card said «خلصت يوم —»: the CRO review.)
                { "why", trial ? (s.TrialAt.HasValue || s.ParentId.HasValue ? "trial" : "start") : "plan" },
                { "at", trial ? Billing.TrialEnds(c, s).ToString("o") : s.PlanEndsAt.HasValue ? s.PlanEndsAt.Value.ToString("o") : null },
                { "plan", trial ? "" : s.PlanName ?? "" },
                { "shop", (sh != null && (Shops.HasService(c, s, sh) || Shops.InGrace(c, s, sh) || Shops.InFree(sh))) || ShopBrands.MainOpen(c, s) }, { "message", PlanLockModule.Message } };
        }

        // any channel a customer can write on: WhatsApp, Messenger / Instagram, Telegram («محادثاتي» says when there's none: the CRO review)
        internal static bool AnyChannel(SqlConnection c, StoreInfo s)
        {
            if (!string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber)) return true;
            var l = Linked(c, s.Id); return (bool)l["fb"] || (bool)l["ig"] || (bool)l["tg"];
        }
        static Dictionary<string, object> Linked(SqlConnection c, int storeId)
        {
            bool fb = false, ig = false, tg = false;
            using (var cmd = Db.Cmd(c, "SELECT Channel FROM dbo.MetaLinks WHERE StoreId=@s AND Enabled=1", "@s", storeId))
            using (var r = cmd.ExecuteReader()) while (r.Read()) { var ch = r[0] as string; if (ch == MetaApp.Fb) fb = true; else if (ch == MetaApp.Ig) ig = true; }
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.TgLinks WHERE StoreId=@s AND Enabled=1", "@s", storeId)) tg = (int)cmd.ExecuteScalar() > 0;
            return new Dictionary<string, object> { { "fb", fb }, { "ig", ig }, { "tg", tg } };
        }

        static string PendingKind(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Kind FROM dbo.PlanRequests WHERE StoreId=@s AND Status='pending' ORDER BY Id DESC", "@s", storeId))
                return cmd.ExecuteScalar() as string ?? "";
        }

        static string WaComing(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, @"SELECT TOP 1 p.Name FROM dbo.PlanRequests r JOIN dbo.Plans p ON p.Id = r.PlanId
                WHERE r.StoreId=@s AND r.Status='pending' AND r.Kind IN ('plan','upgrade') AND p.IncludesWa = 1 ORDER BY r.Id DESC", "@s", storeId))
                return cmd.ExecuteScalar() as string ?? "";
        }

        static Dictionary<string, object> LastReply(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 * FROM dbo.PlanRequests WHERE StoreId=@s AND Status IN ('approved','rejected') AND DecidedAt > DATEADD(day, -14, SYSUTCDATETIME()) ORDER BY DecidedAt DESC, Id DESC", "@s", storeId))
            using (var r = cmd.ExecuteReader()) return r.Read() ? Billing.RequestJson(r) : null;
        }

        // tickets where support replied and the owner hasn't answered yet (badge in the dashboard)
        static int SupportAnswered(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Tickets WHERE StoreId=@s AND Status='answered'", "@s", storeId)) return (int)cmd.ExecuteScalar();
        }

        // The signed-in owner's store, or null. A cookie given before Stores.SignedOutAt (other devices out, a new password) is
        // refused here, on the store row this reads anyway: no extra query on any request.
        public static StoreInfo Require(HttpContext ctx, SqlConnection c)
        {
            DateTime issued; var id = Web.CurrentStoreId(ctx, out issued);
            var s = id == null ? null : Valid(Db.StoreById(c, id.Value), issued);
            MerchantReach.Touch(ctx, c, s);   // «📈 نشاط التجار»: today's row, at most every 5 minutes per store (MerchantReach.cs)
            return s;
        }

        // the same from the cookie's value, for what reads it outside a page request (a SignalR hub)
        public static StoreInfo FromCookie(SqlConnection c, string cookieValue)
        {
            DateTime issued; var id = Web.CheckStoreCookie(cookieValue, out issued);
            return id == null ? null : Valid(Db.StoreById(c, id.Value), issued);
        }

        static StoreInfo Valid(StoreInfo s, DateTime issued)
        {
            return s == null || (s.SignedOutAt.HasValue && issued < s.SignedOutAt.Value) ? null : s;
        }
    }

    // api/auth.ashx?action=signup|login|logout|me
    public class AuthHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }

        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
            try
            {
                using (var c = Db.Open())
                {
                    if (action == "me")
                    {
                        var s = Me.Require(ctx, c);
                        if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                        Web.Json(res, 200, Me.Describe(c, s));
                        return;
                    }
                    // Sellybot's own ads: the dashboard's copy of StartTrial, the paid Subscribe, LinkChannel and FirstBotReply (SellyAds.PageTrial/PageSub/PageAct),
                    // and that it went out (&what=sub|link|reply)
                    if (action == "ads" || action == "ads-sent")
                    {
                        var s = Me.Require(ctx, c);
                        if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                        if (action == "ads") { var page = SellyAds.PageTrial(ctx, c, s); SellyAds.PageSub(ctx, c, s, page); SellyAds.PageAct(ctx, c, s, page); Web.Json(res, 200, page); return; }
                        if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                        var what = req.QueryString["what"];
                        if (what == "sub") SellyAds.PageSubSent(c, s.Id, req.QueryString["eid"]); else if (what == "link" || what == "reply") SellyAds.PageActSent(c, s.Id, what); else SellyAds.PageTrialSent(c, s.Id);
                        Web.Json(res, 200, new { ok = true }); return;
                    }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }

                    if (action == "logout")
                    {
                        // the phone app's long sign-in ends with it when it says which device it is (StoreApp.cs); the web sends nothing
                        Dictionary<string, object> lb = null; try { lb = Web.Body(req, 5000); } catch (BadRequestException) { }
                        StoreApp.DeviceLogout(c, Web.Str(lb, "device", 100));
                        Web.SignOut(ctx); Web.Json(res, 200, new { ok = true }); return;
                    }

                    var b = Web.Body(req, 5000);
                    string email = (Web.Str(b, "email", 200) ?? "").ToLowerInvariant();
                    string password = Web.Str(b, "password", 200) ?? "";

                    if (action == "login")
                    {
                        if (!Web.Allow("login:" + Web.Ip(req), 10, TimeSpan.FromMinutes(15))) { Web.Error(res, 429, "rate_limited", "محاولات كتير، استنى شوية وجرّب تاني."); return; }
                        string acct = Web.AccountKey(email);
                        if (Web.Over(acct, Web.AccountTries, Web.AccountWindow)) { Web.Error(res, 429, "rate_limited", Web.AccountBusy); return; }
                        // a super admin (platform console) can sign in from the same form: then they go to admin.html
                        if (!email.Contains("@"))
                        {
                            int adminId = 0; string adminHash = null;
                            using (var cmd = Db.Cmd(c, "SELECT Id, PasswordHash FROM dbo.Admins WHERE Username = @u", "@u", email))
                            using (var r = cmd.ExecuteReader()) if (r.Read()) { adminId = (int)r[0]; adminHash = (string)r[1]; }
                            if (adminHash != null && Web.CheckPassword(password, adminHash))
                            {
                                using (var cmd = Db.Cmd(c, "UPDATE dbo.Admins SET LastLoginAt = SYSUTCDATETIME() WHERE Id = @id", "@id", adminId)) cmd.ExecuteNonQuery();
                                AdminAuth.SignIn(ctx, adminId);
                                Web.Json(res, 200, new Dictionary<string, object> { { "role", "superadmin" }, { "redirect", "admin.html" } });
                                return;
                            }
                        }
                        // log in with the email or with the store id (e.g. "riwaq")
                        var s = email.Contains("@") ? Db.StoreByEmail(c, email) : Db.StoreBySlug(c, email);
                        // the store's own bucket too: its email and its store id are one account
                        string mine = s == null ? null : "acct-fail:store:" + s.Id;
                        if (mine != null && Web.Over(mine, Web.AccountTries, Web.AccountWindow)) { Web.Error(res, 429, "rate_limited", Web.AccountBusy); return; }
                        if (s == null || !Web.CheckPassword(password, s.PasswordHash)) { Web.Miss(acct, Web.AccountWindow); if (mine != null) Web.Miss(mine, Web.AccountWindow); Web.Error(res, 401, "bad_login", "بيانات الدخول أو الباسورد غلط."); return; }
                        Web.SignIn(ctx, s.Id);
                        MerchantReach.Login(ctx, c, s.Id);   // «📈 نشاط التجار»: the last sign-in, and from where
                        // the phone app shows no plans: a web sign-up that never picked «المجانية» gets its trial when it signs in there (FreeTrial.cs)
                        if (!string.IsNullOrWhiteSpace(Web.Str(b, "device", 80)) && FreeTrial.Cant(s) == null) { FreeTrial.StartQuiet(c, s.Id); s = Db.StoreById(c, s.Id); }
                        Web.Json(res, 200, StoreApp.WithDevice(c, s.Id, b, Me.Describe(c, s)));   // the phone app: its long sign-in on this device
                        return;
                    }

                    if (action == "signup")
                    {
                        // two limits per address (the CRO review: one limit counted every try, a typo or «الإيميل ده عنده حساب» too, and then said
                        // «عملت حسابات كتير» to someone who made none): 10 tries an hour, and 5 accounts made an hour (just before Create)
                        if (!Web.Allow("signup-try:" + Web.Ip(req), 10, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "حاولت كتير في الساعة دي. استنى شوية وجرّب تاني، ولو فيه مشكلة كلّمنا على الواتساب " + Billing.WhatsApp(c) + "."); return; }
                        string name = Web.Str(b, "name", 100);
                        string slug = (Web.Str(b, "slug", 40) ?? "").Trim().ToLowerInvariant();
                        // the website's form has no slug field any more (the 2026-12-02 review: a must-fill English field lost sign-ups): made from the name
                        if (slug.Length == 0) slug = FreeSlug(c, name);
                        // Sign-up never makes an admin (no admin code any more); the platform is run from the super admin console.
                        const bool admin = false;
                        if (string.IsNullOrWhiteSpace(name) || name.Length < 2) { Web.Error(res, 400, "bad_name", "اكتب اسم المتجر أو النشاط."); return; }
                        if (!Web.SlugRx.IsMatch(slug)) { Web.Error(res, 400, "bad_slug", "معرّف المتجر لازم يكون حروف إنجليزي صغيرة وأرقام وشرطة (-)، من 3 لـ 30 حرف."); return; }
                        if (Web.Reserved(slug)) { Web.Error(res, 400, "reserved_slug", "المعرّف ده محجوز، اختار غيره."); return; }
                        if (!Web.ValidEmail(email)) { Web.Error(res, 400, "bad_email", "الإيميل مش صحيح."); return; }
                        if (password.Length < 8) { Web.Error(res, 400, "weak_password", "الباسورد لازم يكون 8 حروف على الأقل."); return; }
                        // the owner's own WhatsApp (Stores.OwnerPhone): the weekly report and alerts go there, and the admin can reach them
                        string phone = SignupPhone(Web.Str(b, "phone", 40));
                        if (phone == null) { Web.Error(res, 400, "bad_phone", "اكتب رقمك على الواتساب صح، مثلًا 01001234567 (أو برمز الدولة لو برّه مصر)."); return; }
                        if (Db.StoreBySlug(c, slug) != null) { Web.Error(res, 409, "slug_taken", "المعرّف ده مستخدم، اختار غيره."); return; }
                        if (Db.StoreByEmail(c, email) != null) { Web.Error(res, 409, "email_taken", "الإيميل ده عنده حساب بالفعل. ادخل بيه، ولو نسيت الباسورد هنبعتلك كود على الواتساب."); return; }
                        if (PhoneTaken(c, phone) != null) { Web.Error(res, 409, "phone_taken", PhoneTakenText(c)); return; }   // one WhatsApp number, one account
                        if (!Web.Allow("signup:" + Web.Ip(req), 5, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "اتعملت حسابات كتير من نفس النت في الساعة دي. جرّب بعد ساعة، أو كلّمنا على الواتساب " + Billing.WhatsApp(c) + "."); return; }

                        int id = Create(c, name, slug, email, password, phone);
                        // the website: the free trial starts when the owner picks «المجانية» in «باقتي» (FreeTrial.cs); the phone app keeps it from now
                        bool web = string.IsNullOrWhiteSpace(Web.Str(b, "device", 80));
                        if (web) FreeTrial.Wait(c, id);
                        string biz = AdVisits.Kind(Web.Str(b, "type", 12)); if (biz != null) AdVisits.SetKind(c, id, biz);   // dashboard.html?signup=1&type=clinic|beauty|services
                        // Sellybot's own ads (SellyAds.cs): the server tells Meta, and the page's pixel sends the same event with this id (not the phone app: no pixel there)
                        Dictionary<string, object> ads = web ? SellyAds.Registered(c, req, id, email, phone, Web.Str(b, "lp", 200)) : null;
                        // no "free" any more (the user, 2026-12-03): «ابدأ مجانًا» on the landing page only opens this form; every web account picks
                        // its plan in «باقتي» after signing up, «المجانية» among them, and that's when the trial starts and its message goes (FreeTrial.Start)
                        // «دعوة تاجر»: the store whose invite link brought this one (the browser's sb_ref cookie, or "ref" from the phone app)
                        Referral.Join(c, ctx, id, email, phone, Web.Str(b, "ref", 40));
                        Web.SignIn(ctx, id);
                        MerchantReach.Login(ctx, c, id);   // the first day of «📈 نشاط التجار»
                        MerchantReach.Welcome(id);         // the welcome on WhatsApp, in the background: it never holds or breaks the sign-up
                        SignupAlert.Fire(id, web ? "web" : "app");   // the team: «حساب جديد», call within the hour (SignupAlert.cs)
                        var made = StoreApp.WithDevice(c, id, b, Me.Describe(c, Db.StoreById(c, id)));
                        if (ads != null) made["ads"] = ads;
                        Web.Json(res, 200, made);
                        return;
                    }
                    Web.Error(res, 404, "unknown_action");
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601) { Web.Error(res, 409, "taken", "المعرّف أو الإيميل مستخدم بالفعل."); }
            catch (Exception ex) when (Storage.IsFull(ex)) { Log.Error(ex); Web.Error(res, 507, "storage_full", "⚠️ مساحة التخزين على السيرفر خلصت، فمش هنقدر نعمل حسابات جديدة دلوقتي. كلّم إدارة الموقع."); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        // A new store on its free trial (the dashboard's sign-up and the WhatsApp one, WaSignup.cs): the caller has checked every field.
        // a slug from the store's name: its latin letters and digits (or "store") and four random digits, free and not reserved.
        // The website's form, سيلّي's chat, the app and the WhatsApp sign-up (WaSignup) all leave the id to this (the CRO review,
        // 2026-12-02 / 2026-12-05)
        internal static string FreeSlug(SqlConnection c, string name)
        {
            var a = System.Text.RegularExpressions.Regex.Replace((name ?? "").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (a.Length > 20) a = a.Substring(0, 20).Trim('-');
            if (a.Length < 3) a = "store";
            var rnd = new Random();
            for (int i = 0; i < 25; i++)
            {
                var s = a + "-" + rnd.Next(1000, 10000);
                if (Web.SlugRx.IsMatch(s) && !Web.Reserved(s) && Db.StoreBySlug(c, s) == null) return s;
            }
            return "store-" + Guid.NewGuid().ToString("N").Substring(0, 10);
        }

        internal static int Create(SqlConnection c, string name, string slug, string email, string password, string phone)
        {
            const bool admin = false;
            int freeLimit;
            if (!int.TryParse(Web.Setting("FreeMonthlyTokenLimit", "300000"), out freeLimit)) freeLimit = 300000;
            int id;
            using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Stores (Slug, Name, OwnerEmail, PasswordHash, IsAdmin, MonthlyTokenLimit, Welcome, BotName, OwnerPhone)
                                         OUTPUT INSERTED.Id VALUES (@slug, @name, @email, @hash, @admin, @limit, @welcome, N'', @phone)",
                "@slug", slug, "@name", name, "@email", email, "@hash", Web.HashPassword(password), "@admin", admin, "@phone", phone,
                "@limit", admin ? 20000000 : freeLimit,
                "@welcome", "أهلاً بيك في **" + name + "**! 👋\nعندك أي سؤال؟ اسألني وأنا أساعدك على طول."))
                id = (int)cmd.ExecuteScalar();
            if (slug == Web.Setting("LegacyStore", "riwaq")) ImportLegacy(c, id);
            AdVisits.Claim(c, id, phone);   // wrote to us from the ads' page with a code: the visit's data comes with the account
            return id;
        }

        // The owner's WhatsApp at sign-up, as international digits; null when it doesn't look right.
        // A local number (leading 0) must be an Egyptian mobile (01xxxxxxxxx); with a country code anything of 10-15 digits.
        internal static string SignupPhone(string raw)
        {
            var p = WaNotify.Phone(raw);
            if (p != null && System.Text.RegularExpressions.Regex.IsMatch(p, "^1[0125][0-9]{8}$")) p = "20" + p;   // 1001234567: Egyptian without the 0
            if (p == null || p.StartsWith("0") || p.Length < 10) return null;
            if (p.StartsWith("20") && !System.Text.RegularExpressions.Regex.IsMatch(p, "^201[0125][0-9]{8}$")) return null;
            return p;
        }

        // One WhatsApp number = one account (the user, 2026-12-12: «رقم تسجيل مستخدم جديد ماينفعش يتكرر ولازم نوضح انه يبقى رقم واتس اب»).
        // A new account on the website, in سيلّي's chat, in the app or on Sellybot's WhatsApp (WaSignup) is refused when its number is
        // already the owner's WhatsApp of a main store, or a number added to one by a code (WaVerify): OwnerFiles.StoresOf, the same
        // match سيلّي uses to know who is writing. The accounts made before keep their numbers. The numbers in setting
        // SignupRepeatPhones may repeat: the user's own 01229391155 («دا رقمي وبحب اعمل بيه اكتر من اكونت علشان اجرب»).
        internal static bool RepeatOk(string phone)
        {
            var n = Offers.Norm(phone);
            if (string.IsNullOrEmpty(n)) return false;
            foreach (var x in Web.Setting("SignupRepeatPhones", "201229391155").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (Offers.Norm(x) == n) return true;
            return false;
        }

        // the account already on this WhatsApp number (the newest), or null: none, or a number that may repeat
        internal static StoreInfo PhoneTaken(SqlConnection c, string phone)
        {
            if (string.IsNullOrEmpty(phone) || RepeatOk(phone)) return null;
            var l = OwnerFiles.StoresOf(c, 0, phone);
            return l.Count > 0 ? l[0] : null;
        }

        // what the sign-up forms say then (the website, go.html, سيلّي's chat, the app); «نسيت الباسورد؟» takes the number too (StoreApp.Forgot)
        internal static string PhoneTakenText(SqlConnection c)
        {
            string help = Billing.WhatsApp(c) ?? "";
            return "رقم الواتساب ده عليه حساب على Sellybot بالفعل، وكل رقم ليه حساب واحد بس. ادخل على حسابك بإيميلك وباسوردك، " +
                   "ولو مش فاكرهم دوس «نسيت الباسورد؟» واكتب الرقم ده، وهيوصلك كود عليه." +
                   (help.Length > 0 ? " ولو الرقم ده مش بتاعك كلّمنا على واتساب " + help + "." : "");
        }

        // When the original store (riwaq) gets its account, bring over the data it was using from App_Data/products.txt.
        static void ImportLegacy(SqlConnection c, int storeId)
        {
            try
            {
                var path = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/products.txt");
                if (!System.IO.File.Exists(path)) return;
                var text = System.IO.File.ReadAllText(path, System.Text.Encoding.UTF8).Trim();
                if (text.Length == 0) return;
                if (text.Length > KnowledgeHandler.MaxItemChars) text = text.Substring(0, KnowledgeHandler.MaxItemChars);
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.KnowledgeItems (StoreId, Title, SourceType, FileName, Content) VALUES (@s, @t, 'txt', 'products.txt', @c)",
                    "@s", storeId, "@t", "بيانات المتجر (منقولة من الملف القديم)", "@c", text))
                    cmd.ExecuteNonQuery();
                Db.BumpVersion(c, storeId);
            }
            catch (Exception ex) { Log.Error(ex); }
        }
    }

    // api/store.ashx  GET = my settings, POST = update settings
    public class StoreHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }

        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (req.HttpMethod == "GET") { Web.Json(res, 200, Me.Describe(c, s)); return; }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }

                    // Only the fields that were sent are changed (each dashboard tab saves its own part).
                    var b = Web.Body(req, 60000);
                    // «غيّر لينك الشات» (SlugChange.cs): sent alone from its own box; the old id keeps working
                    if (b.ContainsKey("slug"))
                    {
                        try { SlugChange.Change(c, s, Web.Str(b, "slug", 40)); }
                        catch (SlugChange.Refused ex) { Web.Error(res, ex.Status, ex.Code, ex.Message); return; }
                    }
                    // «المساعد يسكت قد إيه لما ترد بنفسك» (QuietTime.cs)
                    if (b.ContainsKey("quietMin") && !QuietTime.Save(c, s.Id, Web.Int(b, "quietMin")))
                    { Web.Error(res, 400, "bad_quiet", "المدة لازم تكون من دقيقة لـ 24 ساعة."); return; }
                    if (b.ContainsKey("botStop") && !BotStop.Save(c, s, b["botStop"], res)) return;   // «وقّف ردود المساعد»
                    var sets = new List<string>();
                    var ps = new List<object>();
                    if (b.ContainsKey("name")) { var v = Web.Str(b, "name", 100); if (!string.IsNullOrWhiteSpace(v)) { sets.Add("Name=@name"); ps.Add("@name"); ps.Add(v); } }
                    if (b.ContainsKey("botName")) { sets.Add("BotName=@bot"); ps.Add("@bot"); ps.Add((Web.Str(b, "botName", 50) ?? "").Trim()); }
                    if (b.ContainsKey("welcome")) { sets.Add("Welcome=@welcome"); ps.Add("@welcome"); ps.Add(NullIfEmpty(Web.Str(b, "welcome", 600))); }
                    if (b.ContainsKey("instructions")) { sets.Add("Instructions=@ins"); ps.Add("@ins"); ps.Add(NullIfEmpty(Web.Str(b, "instructions", 20000))); }
                    if (b.ContainsKey("allowedOrigins")) { sets.Add("AllowedOrigins=@origins"); ps.Add("@origins"); ps.Add(NormalizeOrigins(Web.Str(b, "allowedOrigins", 1000))); }
                    if (b.ContainsKey("siteBubble") && b["siteBubble"] is bool) { sets.Add("SiteBubbleOff=@sbo"); ps.Add("@sbo"); ps.Add(!(bool)b["siteBubble"]); }
                    if (b.ContainsKey("suggestions")) { var list = Claude.CleanSuggestions(Web.Str(b, "suggestions", 2000)); sets.Add("Suggestions=@sugg"); ps.Add("@sugg"); ps.Add(list.Count == 0 ? null : string.Join("\n", list)); }
                    if (b.ContainsKey("chatTitle")) { sets.Add("ChatTitle=@title"); ps.Add("@title"); ps.Add(NullIfEmpty(Web.Str(b, "chatTitle", 80))); }
                    if (b.ContainsKey("bubbleStyle"))
                    {
                        var v = Web.Str(b, "bubbleStyle", 20);
                        if (v != s.BubbleStyle && !BubbleStyles.Contains(v)) { Web.Error(res, 400, "bad_style", "شكل الفقاعة مش معروف."); return; }
                        if (v != s.BubbleStyle && !PlanGate.FreeStyles.Contains(v) && !PlanGate.Allows(c, s, "styles")) { PlanGate.Deny(res, c, s, "styles"); return; }
                        if (v == "logo" && s.LogoVer <= 0) { Web.Error(res, 400, "no_logo", "ارفع لوجو متجرك الأول، وبعدين اختاره شكل للفقاعة."); return; }
                        sets.Add("BubbleStyle=@style"); ps.Add("@style"); ps.Add(v);
                    }
                    // the logo bubble: the logo inside a white circle (contain) or filling it (cover)
                    if (b.ContainsKey("logoFit"))
                    {
                        var v = Web.Str(b, "logoFit", 10) == "cover" ? "cover" : "contain";
                        sets.Add("LogoFit=@fit"); ps.Add("@fit"); ps.Add(v);
                    }
                    if (b.ContainsKey("brandColor"))
                    {
                        var v = (Web.Str(b, "brandColor", 9) ?? "").ToLowerInvariant();
                        if (!System.Text.RegularExpressions.Regex.IsMatch(v, "^#[0-9a-f]{6}$")) { Web.Error(res, 400, "bad_color", "كود اللون لازم يكون زي #e8774a"); return; }
                        if (v != (s.BrandColor ?? "").ToLowerInvariant() && !PlanGate.FreeColors.Contains(v) && !PlanGate.Allows(c, s, "styles")) { PlanGate.Deny(res, c, s, "styles"); return; }
                        sets.Add("BrandColor=@color"); ps.Add("@color"); ps.Add(v);
                    }
                    if (sets.Count > 0)
                    {
                        ps.Add("@id"); ps.Add(s.Id);
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET " + string.Join(", ", sets) + ", DataVersion=DataVersion+1 WHERE Id=@id", ps.ToArray()))
                            cmd.ExecuteNonQuery();
                        StoreBubble.Forget(s);
                        ChatLook.Forget(s.Slug);   // the chat on the store's website shows the change right away
                    }
                    Web.Json(res, 200, Me.Describe(c, Db.StoreById(c, s.Id)));
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) when (Storage.IsFull(ex)) { Log.Error(ex); Web.Error(res, 507, "storage_full", Storage.FullMessage); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        public static readonly HashSet<string> BubbleStyles = new HashSet<string>
        {
            "classic", "pill", "agent", "minimal", "bear", "cat", "blob", "bag", "gift", "star",
            "orb", "duo", "wave", "robot", "owl", "ghost", "bunny", "heart", "cup", "cart",
            "mail", "phone", "penguin", "fox", "panda", "frog", "shirt", "box", "diamond", "cake", "monkey",
            "logo"   // the store's own logo (StoreLogo.cs): only once one is uploaded
        };

        static string NullIfEmpty(string v) { return string.IsNullOrWhiteSpace(v) ? null : v; }

        // "mystore.com, https://shop.myshopify.com" -> "https://mystore.com,https://shop.myshopify.com"
        internal static string NormalizeOrigins(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            var list = raw.Split(new[] { ',', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(o => o.Trim().TrimEnd('/'))
                .Select(o => o.StartsWith("http://") || o.StartsWith("https://") ? o : "https://" + o)
                .Select(o => { Uri u; return Uri.TryCreate(o, UriKind.Absolute, out u) ? u.Scheme + "://" + u.Authority : null; })
                .Where(o => o != null).Distinct().Take(20);
            var joined = string.Join(",", list);
            return joined.Length == 0 ? null : joined;
        }
    }

    // api/admin.ashx  GET = all stores + usage, POST {id, monthlyTokenLimit, status}
    public class AdminHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }

        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    var me = Me.Require(ctx, c);
                    if (me == null || !me.IsAdmin) { Web.Error(res, 403, "forbidden"); return; }
                    if (req.HttpMethod == "POST")
                    {
                        if (!Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                        var b = Web.Body(req, 5000);
                        var id = Web.Int(b, "id");
                        var limit = Web.Int(b, "monthlyTokenLimit");
                        var status = Web.Str(b, "status", 20);
                        if (id == null || (status != null && status != "active" && status != "suspended")) { Web.Error(res, 400, "bad_request"); return; }
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET MonthlyTokenLimit=ISNULL(@l,MonthlyTokenLimit), Status=ISNULL(@st,Status) WHERE Id=@id",
                            "@l", limit.HasValue ? (object)Math.Max(0, limit.Value) : null, "@st", status, "@id", id.Value))
                            cmd.ExecuteNonQuery();
                    }
                    // 10 a page from the server (the user's rule for admin lists, 2026-12-13): ?page=&q= on every call, the save too;
                    // q = the store's name, link or the owner's email. The month's use is read for the page's stores only.
                    string q = AdminPage.Q(req).ToLowerInvariant();
                    var all = Db.AllStores(c);
                    var found = all.Where(s => q.Length == 0 || (s.Name ?? "").ToLowerInvariant().Contains(q) || (s.Slug ?? "").ToLowerInvariant().Contains(q)
                        || (s.OwnerEmail ?? "").ToLowerInvariant().Contains(q)).ToList();
                    int pages, page = AdminPage.Fit(AdminPage.Num(req), found.Count, out pages);
                    var stores = AdminPage.Slice(found, page).Select(s =>
                    {
                        var u = Db.Usage(c, s.Id, Db.Month);
                        return new Dictionary<string, object>
                        {
                            { "id", s.Id }, { "slug", s.Slug }, { "name", s.Name }, { "email", s.OwnerEmail }, { "isAdmin", s.IsAdmin },
                            { "status", s.Status }, { "limit", s.MonthlyTokenLimit }, { "used", u.Weighted }, { "messages", u.Messages },
                            { "created", s.CreatedAt.ToString("yyyy-MM-dd") },
                        };
                    }).ToList();
                    var ans = new Dictionary<string, object> { { "month", Db.Month }, { "stores", stores }, { "all", all.Count }, { "q", q } };
                    AdminPage.Put(ans, "", page, pages, found.Count);
                    Web.Json(res, 200, ans);
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error"); }
        }
    }
}
