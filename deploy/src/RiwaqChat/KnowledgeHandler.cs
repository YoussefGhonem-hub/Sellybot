// api/knowledge.ashx — a store owner's data: add text, upload files (txt/md/csv/pdf/docx/xlsx), edit, delete.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public class KnowledgeHandler : HttpTaskAsyncHandler
    {
        // One part (a file or a text) and the whole store. Above Claude.FullModeMaxChars the store uses search mode,
        // so big catalogs (thousands of products) are fine; the cap only protects the server's memory.
        public const int MaxItemChars = 3000000;
        public static int MaxStoreChars
        {
            get { int v; return int.TryParse(Web.Setting("MaxStoreChars", "5000000"), out v) ? v : 5000000; }
        }
        const int MaxFileBytes = 10 * 1024 * 1024;

        public override bool IsReusable { get { return true; } }

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }

                    if (req.HttpMethod == "GET")
                    {
                        int id;
                        if (int.TryParse(req.QueryString["id"], out id)) { var one = Item(c, s.Id, id, true); if (one == null) Web.Error(res, 404, "not_found"); else Web.Json(res, 200, one); }
                        else Web.Json(res, 200, new Dictionary<string, object> { { "items", List(c, s.Id) }, { "reads", PdfReads.List(c, s.Id) } });
                        return;
                    }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    if (!Web.Allow("kn:" + s.Id, 60, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "تعديلات كتير، استنى شوية."); return; }

                    string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
                    if ((action == "shopify-connect" || action == "shopify-sync" || action == "shopify-admin-connect" || action == "shopify-app-request") && !PlanGate.Allows(c, s, "shopify")) { PlanGate.Deny(res, c, s, "shopify"); return; }
                    if ((action == "shopify-connect" || action == "shopify-admin-connect" || action == "shopify-app-request") && PlanGate.BothBlocked(c, s, "shopify")) { PlanGate.DenyBoth(res, c, s, "shopify"); return; }   // EasyOrders already linked
                    // «سطّب Sellybot على Shopify بضغطة واحدة»: the owner asks for Sellybot's own app with the shop's domain (ShopifyApp.Request)
                    if (action == "shopify-app-request") { await ShopifyApp.Request(c, s, Web.Body(req, 1000), res); return; }
                    if (action == "shopify-app-cancel") { ShopifyApp.Cancel(c, s, res); return; }   // «إلغاء الطلب»: asked / made / uninstalled, not linked through it

                    // ---- Shopify: connect (and sync now), sync again, disconnect ----
                    if (action == "shopify-connect" || action == "shopify-sync")
                    {
                        if (!Web.Allow("shop:" + s.Id, 12, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "حدّثت كتير، استنى شوية وجرّب تاني."); return; }
                        string domain;
                        if (action == "shopify-connect")
                        {
                            var body = Web.Body(req, 2000);
                            domain = Shopify.NormalizeDomain(Web.Str(body, "domain", 300));
                            if (domain == null) { Web.Error(res, 400, "bad_domain", "اكتب دومين متجرك صح، مثلًا my-shop.myshopify.com أو www.mystore.com"); return; }
                        }
                        else
                        {
                            domain = s.ShopifyDomain;
                            if (string.IsNullOrEmpty(domain)) { Web.Error(res, 400, "not_connected", "اربط متجرك على Shopify الأول."); return; }
                        }
                        var early = Storage.CheckRoom(c, 0);
                        if (early != null) { Web.Error(res, 507, "storage_full", early); return; }
                        Shopify.SyncResult r;
                        var adm = action == "shopify-sync" ? ShopifyAdmin.For(s) : null;   // full connection -> Admin API
                        try { using (var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(4))) r = adm != null ? await ShopifyAdmin.FetchCatalog(adm, cts.Token) : await Shopify.Fetch(domain, cts.Token); }
                        catch (ShopifyException ex) { Web.Error(res, 400, "shopify_failed", ex.Message); return; }
                        catch (Exception ex) { Log.Error(ex); Web.Error(res, 502, "shopify_failed", "مقدرناش نوصل لمتجرك على Shopify دلوقتي. اتأكد من الدومين وجرّب تاني."); return; }
                        var saveErr = Shopify.Save(c, s.Id, r);
                        if (saveErr != null) { Web.Error(res, 400, "too_much", saveErr); return; }
                        Web.Json(res, 200, new Dictionary<string, object> { { "domain", r.Domain }, { "products", r.Products }, { "policies", r.Policies }, { "shopName", r.ShopName ?? "" }, { "chars", r.Text.Length } });
                        return;
                    }
                    // Full connection: the owner's own Shopify app (Client ID + secret) -> Admin API.
                    if (action == "shopify-admin-connect") { await ShopifyFull(c, s, Web.Body(req, 4000), "https://" + req.Url.Host + req.ApplicationPath, res); return; }
                    if (action == "shopify-orders")
                    {
                        var body = Web.Body(req, 500);
                        object en; bool on = body.TryGetValue("enabled", out en) && en is bool && (bool)en;
                        if (on && !PlanGate.Allows(c, s, "tracking")) { PlanGate.Deny(res, c, s, "tracking"); return; }
                        if (on && !ShopifyAdmin.Has(s.ShopifyScopes, "read_orders")) { Web.Error(res, 400, "no_scope", "التطبيق ناقصه صلاحية read_orders. ضيفها في Scopes واعمل Release للنسخة ووافق عليها، وبعدين اربط تاني."); return; }
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyOrders=@o WHERE Id=@s", "@o", on, "@s", s.Id)) cmd.ExecuteNonQuery();
                        Db.BumpVersion(c, s.Id);   // the assistant's instructions change with it
                        Web.Json(res, 200, new { ok = true, orders = on });
                        return;
                    }
                    // Order confirmation on WhatsApp: on/off and which orders (all, or cash on delivery only)
                    // Shopify / EasyOrders / WooCommerce orders: «ابعت الفاتورة بعد التأكيد» and «📦 اتشحن برقم التتبع» (ExtInvoices.cs)
                    if (action == "order-extras")
                    {
                        var body = Web.Body(req, 300); object v; bool inv = s.ExtInvOn, ship = s.ExtShipOn;
                        if (body.TryGetValue("invoice", out v) && v is bool) inv = (bool)v;
                        if (body.TryGetValue("ship", out v) && v is bool) ship = (bool)v;
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ExtInvOn=@i, ExtShipOn=@sh WHERE Id=@s", "@i", inv, "@sh", ship, "@s", s.Id)) cmd.ExecuteNonQuery();
                        var cr = ShopifyAdmin.For(s);
                        if (ship && !s.ExtShipOn && cr != null && ShopifyAdmin.Has(s.ShopifyScopes, "read_orders")) try { await ShopifyAdmin.RegisterShipWebhooks(cr, "https://" + req.Url.Host + req.ApplicationPath); } catch (Exception ex) { Log.Error(ex); }
                        Web.Json(res, 200, new { ok = true, invoice = inv, ship });
                        return;
                    }
                    if (action == "order-confirm")
                    {
                        var body = Web.Body(req, 500);
                        object en; bool on = body.TryGetValue("enabled", out en) && en is bool && (bool)en;
                        string scope = Web.Str(body, "scope", 10) == "cod" ? "cod" : "all";
                        var creds = ShopifyAdmin.For(s);
                        bool hooked = s.OcHooked;
                        if (on)
                        {
                            if (!PlanGate.Allows(c, s, "shopify")) { PlanGate.Deny(res, c, s, "shopify"); return; }
                            if (creds == null) { Web.Error(res, 400, "no_shopify", "اعمل ربط كامل لمتجرك على Shopify الأول (بالـ Client ID والـ secret)."); return; }
                            if (!ShopifyAdmin.Has(s.ShopifyScopes, "read_orders")) { Web.Error(res, 400, "no_scope", "التطبيق ناقصه صلاحية read_orders. ضيفها في Scopes واعمل Release للنسخة ووافق عليها، وبعدين اربط تاني."); return; }
                            if (string.IsNullOrEmpty(s.WaInstance) || string.IsNullOrEmpty(s.WaNumber)) { Web.Error(res, 400, "no_whatsapp", "اربط واتساب المتجر الأول من صفحة الواتساب، عشان الرسايل تتبعت من رقمك."); return; }
                            if (!hooked)
                            {
                                if (!Web.Allow("oc-hook:" + s.Id, 10, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
                                hooked = await ShopifyAdmin.RegisterOrderWebhook(creds, "https://" + req.Url.Host + req.ApplicationPath);
                                if (!hooked) { Web.Error(res, 502, "hook_failed", "Shopify مارضيتش تبعتلنا الأوردرات الجديدة. اتأكد إن التطبيق فيه صلاحية read_orders واربط تاني، ولو فضلت كلّم الدعم."); return; }
                            }
                        }
                        // «📦 اتشحن» with the tracking number (ExtShip): Shopify tells us when the order is fulfilled
                        if (on && s.ExtShipOn && creds != null) try { await ShopifyAdmin.RegisterShipWebhooks(creds, "https://" + req.Url.Host + req.ApplicationPath); } catch (Exception ex) { Log.Error(ex); }
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET OcOn=@o, OcScope=@sc, OcHooked=@h WHERE Id=@s", "@o", on, "@sc", scope, "@h", hooked, "@s", s.Id)) cmd.ExecuteNonQuery();
                        Web.Json(res, 200, new { ok = true, enabled = on, scope, canCancel = ShopifyAdmin.Has(s.ShopifyScopes, OrderConfirm.Scope) });
                        return;
                    }
                    // The delivery-day message on WhatsApp (Delivery.cs): Shopify tells us when a shipment is out for delivery
                    if (action == "delivery-msg")
                    {
                        var body = Web.Body(req, 500);
                        object en; bool on = body.TryGetValue("enabled", out en) && en is bool && (bool)en;
                        var creds = ShopifyAdmin.For(s);
                        bool hooked = s.DnHooked;
                        if (on)
                        {
                            if (!PlanGate.Allows(c, s, "shopify")) { PlanGate.Deny(res, c, s, "shopify"); return; }
                            if (!PlanGate.Allows(c, s, Delivery.Feature)) { PlanGate.Deny(res, c, s, Delivery.Feature); return; }
                            if (creds == null) { Web.Error(res, 400, "no_shopify", "اعمل ربط كامل لمتجرك على Shopify الأول (بالـ Client ID والـ secret)."); return; }
                            var need = new List<string>();
                            foreach (var sc in new[] { "read_orders", Delivery.Scope }) if (!ShopifyAdmin.Has(s.ShopifyScopes, sc)) need.Add(sc);
                            if (need.Count > 0) { Web.Error(res, 400, "no_scope", "التطبيق ناقصه صلاحية " + string.Join(" و ", need) + ". ضيفها في Scopes واعمل Release للنسخة ووافق عليها، وبعدين اربط تاني."); return; }
                            if (string.IsNullOrEmpty(s.WaInstance) || string.IsNullOrEmpty(s.WaNumber)) { Web.Error(res, 400, "no_whatsapp", "اربط واتساب المتجر الأول من صفحة الواتساب، عشان الرسايل تتبعت من رقمك."); return; }
                            if (!hooked)
                            {
                                if (!Web.Allow("dn-hook:" + s.Id, 10, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
                                hooked = await ShopifyAdmin.RegisterDeliveryWebhook(creds, "https://" + req.Url.Host + req.ApplicationPath);
                                if (!hooked) { Web.Error(res, 502, "hook_failed", "Shopify مارضيتش تبعتلنا تحديثات الشحن. اتأكد إن التطبيق فيه صلاحية read_fulfillments واربط تاني، ولو فضلت كلّم الدعم."); return; }
                            }
                        }
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET DnOn=@o, DnHooked=@h WHERE Id=@s", "@o", on, "@h", hooked, "@s", s.Id)) cmd.ExecuteNonQuery();
                        Web.Json(res, 200, new { ok = true, enabled = on });
                        return;
                    }
                    if (action == "shopify-disconnect")
                    {
                        ShopifyAdmin.Forget(ShopifyAdmin.For(s));
                        Shopify.Disconnect(c, s.Id);
                        Web.Json(res, 200, new { ok = true });
                        return;
                    }

                    // Suggested questions written by Claude from the store's data (not saved: the owner reviews them, then saves).
                    if (action == "suggest")
                    {
                        if (!Web.Allow("sg:" + s.Id, 15, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
                        if (Billing.LimitReached(c, s)) { Web.Error(res, 403, "limit", Billing.OverText(s) + "."); return; }   // Claude writes them: from the plan's balance
                        var idx = Search.For(c, s);
                        if (idx.TotalChars < 40) { Web.Error(res, 400, "no_data", "ضيف معلومات متجرك الأول في «علّم مساعدك»، وبعدين نقترح أسئلة منها."); return; }
                        var sr = await Claude.SuggestQuestions(s, idx);
                        Db.AddUsage(c, s.Id, 0, sr.In, sr.CacheRead, sr.CacheWrite, sr.Out);
                        if (sr.Items.Count == 0) { Web.Error(res, 502, "no_suggestions", "مقدرناش نطلع أسئلة دلوقتي، جرّب تاني."); return; }
                        Web.Json(res, 200, new Dictionary<string, object> { { "suggestions", sr.Items } });
                        return;
                    }

                    if (action == "upload")
                    {
                        var file = req.Files.Count > 0 ? req.Files[0] : null;
                        if (file == null || file.ContentLength == 0) { Web.Error(res, 400, "no_file", "اختار ملف."); return; }
                        if (file.ContentLength > MaxFileBytes) { Web.Error(res, 400, "file_too_big", "الملف أكبر من 10 ميجا."); return; }
                        string fileName = Path.GetFileName(file.FileName);
                        string type = Extract.TypeOf(fileName);
                        if (type == null) { Web.Error(res, 400, "bad_type", BadTypeWhy(fileName)); return; }
                        if (PlanGate.LockedFileTypes.Contains(type) && !PlanGate.Allows(c, s, "files")) { PlanGate.Deny(res, c, s, "files"); return; }
                        byte[] data;
                        using (var ms = new MemoryStream()) { file.InputStream.CopyTo(ms); data = ms.ToArray(); }
                        int replace; int.TryParse(req.Form["replace"], out replace);   // «🔄 بدّله بالجديد»: the old copy goes once the new one is in
                        var add = await AddFile(c, s, data, fileName, req.Form["title"], replace, null, 60, req.Headers["X-Sb-App"] != null ? "app" : "site");
                        if (add.Error != null) { Web.Error(res, add.Status, add.Code, add.Error); return; }
                        if (add.Ship != null) { Web.Json(res, 200, new Dictionary<string, object> { { "ship", true }, { "say", add.Ship }, { "title", add.Title }, { "id", 0 }, { "chars", 0 } }); return; }   // a shipments sheet (ShipSheet.cs)
                        // a long PDF still being read (PdfReads.cs): the dashboard shows it reading and hears when it's in
                        if (add.Pending) { Web.Json(res, 200, new Dictionary<string, object> { { "pending", true }, { "readId", add.ReadId }, { "title", add.Title }, { "id", 0 }, { "chars", 0 } }); return; }
                        var item = Item(c, s.Id, add.Id, true);
                        item["replaced"] = add.Replaced > 0;
                        if (add.Partial != null) item["partial"] = add.Partial;
                        Web.Json(res, 200, item);
                        return;
                    }

                    var b = Web.Body(req, MaxItemChars * 3 + 5000);
                    if (action == "add")
                    {
                        string title = Web.Str(b, "title", 200);
                        string content = Web.Str(b, "content", MaxItemChars);
                        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(content)) { Web.Error(res, 400, "empty", "اكتب عنوان ومحتوى."); return; }
                        var err = CheckSize(c, s.Id, 0, content);
                        if (err != null) { Web.Error(res, 400, "too_much", err); return; }
                        var room = Storage.CheckRoom(c, content.Length);
                        if (room != null) { Web.Error(res, 507, "storage_full", room); return; }
                        int id = Insert(c, s.Id, title, "text", null, content);
                        Web.Json(res, 200, Item(c, s.Id, id, true));
                        return;
                    }
                    if (action == "update")
                    {
                        var id = Web.Int(b, "id");
                        string title = Web.Str(b, "title", 200);
                        string content = Web.Str(b, "content", MaxItemChars);
                        if (id == null || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(content)) { Web.Error(res, 400, "empty", "اكتب عنوان ومحتوى."); return; }
                        if (IsShopifyItem(c, s.Id, id.Value)) { Web.Error(res, 400, "shopify_item", ShopifyItemMessage); return; }
                        var err = CheckSize(c, s.Id, id.Value, content);
                        if (err != null) { Web.Error(res, 400, "too_much", err); return; }
                        var room = Storage.CheckRoom(c, content.Length);
                        if (room != null) { Web.Error(res, 507, "storage_full", room); return; }
                        int n;
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.KnowledgeItems SET Title=@t, Content=@c, UpdatedAt=SYSUTCDATETIME() WHERE Id=@id AND StoreId=@s",
                            "@t", title, "@c", content, "@id", id.Value, "@s", s.Id)) n = cmd.ExecuteNonQuery();
                        if (n == 0) { Web.Error(res, 404, "not_found"); return; }
                        Db.BumpVersion(c, s.Id);
                        Web.Json(res, 200, Item(c, s.Id, id.Value, true));
                        return;
                    }
                    if (action == "delete")
                    {
                        var id = Web.Int(b, "id");
                        if (id == null) { Web.Error(res, 400, "bad_request"); return; }
                        if (IsShopifyItem(c, s.Id, id.Value)) { Web.Error(res, 400, "shopify_item", ShopifyItemMessage); return; }
                        using (var cmd = Db.Cmd(c, "DELETE FROM dbo.KnowledgeItems WHERE Id=@id AND StoreId=@s", "@id", id.Value, "@s", s.Id)) cmd.ExecuteNonQuery();
                        Db.BumpVersion(c, s.Id);
                        Web.Json(res, 200, new { ok = true });
                        return;
                    }
                    Web.Error(res, 404, "unknown_action");
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) when (Storage.IsFull(ex)) { Log.Error(ex); Web.Error(res, 507, "storage_full", Storage.FullMessage); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        const string ShopifyItemMessage = "الجزء ده بيتحدث تلقائيًا من متجرك (Shopify أو EasyOrders)، فمش بيتعدّل من هنا. عدّل المنتج من هناك ودوس \"حدّث دلوقتي\"، ولو مش عايزه دوس \"إلغاء الربط\".";
        // The Shopify full link: the owner's own Shopify app (Client ID + secret) -> Admin API, catalog, webhooks. The dashboard and the
        // key page Claude gives the merchant (AiLinks.cs) both come here; the plan checks are the caller's. body: {shop, clientId, secret}.
        internal static async Task ShopifyFull(SqlConnection c, StoreInfo s, Dictionary<string, object> body, string siteBase, HttpResponse res)
        {
            if (!Web.Allow("shopadm:" + s.Id, 10, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }
            string shop = ShopifyAdmin.NormalizeShop(Web.Str(body, "shop", 300));
            string clientId = (Web.Str(body, "clientId", 200) ?? "").Trim();
            string secret = (Web.Str(body, "secret", 300) ?? "").Trim();
            if (shop == null) shop = await Shopify.MyshopifyOf(Web.Str(body, "shop", 300));   // www.mystore.com: its .myshopify.com name from the storefront
            if (shop == null) { Web.Error(res, 400, "bad_shop", "مالقيناش متجر Shopify بالدومين ده. اكتب دومين متجرك (زي www.mystore.com) أو اللي آخره .myshopify.com (تلاقيه في Shopify: Settings ← Domains)."); return; }
            if (!System.Text.RegularExpressions.Regex.IsMatch(clientId, "^[A-Za-z0-9_-]{8,100}$")) { Web.Error(res, 400, "bad_client", "الـ Client ID مش مظبوط. انسخه زي ما هو من إعدادات التطبيق."); return; }
            if (secret.Length < 10 || secret.Length > 300 || secret.Contains(" ")) { Web.Error(res, 400, "bad_secret", "الـ Client secret مش مظبوط. انسخه زي ما هو من إعدادات التطبيق."); return; }
            var early = Storage.CheckRoom(c, 0);
            if (early != null) { Web.Error(res, 507, "storage_full", early); return; }

            var creds = new ShopifyAdmin.Creds { StoreId = s.Id, Shop = shop, ClientId = clientId, Secret = secret, Slug = s.Slug };
            ShopifyAdmin.Forget(creds);
            ShopifyAdmin.TokenInfo tok;
            Shopify.SyncResult r;
            try
            {
                tok = await ShopifyAdmin.Token(creds, true);
                using (var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(4))) r = await ShopifyAdmin.FetchCatalog(creds, cts.Token);
            }
            catch (ShopifyException ex) { Web.Error(res, 400, "shopify_failed", ex.Message); return; }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 502, "shopify_failed", "مقدرناش نوصل لـ Shopify دلوقتي. جرّب تاني كمان شوية."); return; }

            bool orders = ShopifyAdmin.Has(tok.Scopes, "read_orders") && PlanGate.Allows(c, s, "tracking");   // order tracking is on when the plan has it
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyShop=@sh, ShopifyClientId=@ci, ShopifySecret=@se, ShopifyScopes=@sc, ShopifyOrders=@o, ShopifyWebhooks=0,"
                + " ShopifyOAuth=0, ShopifyAccess=NULL, ShopifyAccessExp=NULL, ShopifyRefresh=NULL, ShopifyRefreshExp=NULL, ShopifyAppState=CASE WHEN ShopifyAppState='linked' THEN 'waiting' ELSE ShopifyAppState END WHERE Id=@s",   // the owner's own app now, not Sellybot's (ShopifyApp.cs)
                "@sh", shop, "@ci", clientId, "@se", Secrets.Protect(secret), "@sc", tok.Scopes, "@o", orders, "@s", s.Id)) cmd.ExecuteNonQuery();
            var saveErr = Shopify.Save(c, s.Id, r);
            if (saveErr != null) { Web.Error(res, 400, "too_much", saveErr); return; }
            int hooks = await ShopifyLinked(c, s, creds, tok.Scopes, siteBase);

            var missing = new List<string>();
            foreach (var w in ShopifyAdmin.Wanted) if (!ShopifyAdmin.Has(tok.Scopes, w)) missing.Add(w);
            Web.Json(res, 200, new Dictionary<string, object> {
                { "shop", shop }, { "products", r.Products }, { "policies", r.Policies }, { "shopName", r.ShopName ?? "" },
                { "orders", orders }, { "webhooks", hooks }, { "missing", missing } });
            return;
        }

        // After a full link (the owner's own app, or Sellybot's own app through ShopifyApp.cs): «مبروك الربط» once, and the webhooks.
        // Returns how many product/stock topics are subscribed.
        internal static async Task<int> ShopifyLinked(SqlConnection c, StoreInfo s, ShopifyAdmin.Creds creds, string scopes, string siteBase)
        {
            MerchantHello.Fire(s.Id, "shopify");   // «مبروك الربط» from Sellybot's number, once (MerchantHello.cs)

            // instant updates: Shopify calls us when a product or its stock changes (needs our site to be reachable over https)
            int hooks = await ShopifyAdmin.RegisterWebhooks(creds, siteBase, scopes);
            bool ocHooked = s.OcOn && ShopifyAdmin.Has(scopes, "read_orders") && await ShopifyAdmin.RegisterOrderWebhook(creds, siteBase);   // re-connecting keeps order confirmation going
            bool dnHooked = s.DnOn && ShopifyAdmin.Has(scopes, Delivery.Scope) && await ShopifyAdmin.RegisterDeliveryWebhook(creds, siteBase);   // ...and the delivery-day message
            if (s.ExtShipOn && ShopifyAdmin.Has(scopes, "read_orders")) try { await ShopifyAdmin.RegisterShipWebhooks(creds, siteBase); } catch (Exception ex) { Log.Error(ex); }   // ...and «📦 اتشحن» (ExtShip)
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET ShopifyWebhooks=@w, OcHooked=@oh, DnHooked=@dh WHERE Id=@s", "@w", hooks, "@oh", ocHooked, "@dh", dnHooked, "@s", s.Id)) cmd.ExecuteNonQuery();
            return hooks;
        }

        static bool IsShopifyItem(SqlConnection c, int storeId, int id)
        {
            // synced parts (Shopify, EasyOrders) are rewritten by the next sync, so they aren't edited or deleted by hand
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.KnowledgeItems WHERE Id=@id AND StoreId=@s AND SourceType IN (@t, @t2, @t3, @t4, @t5)", "@id", id, "@s", storeId, "@t", Shopify.SourceType, "@t2", EasyOrders.SourceType, "@t3", WooCommerce.SourceType, "@t4", Zid.SourceType, "@t5", Salla.SourceType))
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        internal static string CheckSize(SqlConnection c, int storeId, int exceptId, string content)
        {
            if (content.Length > MaxItemChars) return "الجزء ده أكبر من " + MaxItemChars.ToString("N0") + " حرف. قسّمه لأكتر من جزء.";
            long others;
            using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(CAST(LEN(Content) AS BIGINT)),0) FROM dbo.KnowledgeItems WHERE StoreId=@s AND Id<>@id", "@s", storeId, "@id", exceptId))
                others = Convert.ToInt64(cmd.ExecuteScalar());
            if (others + content.Length > MaxStoreChars)
                return "كده الداتا هتعدّي الحد (" + MaxStoreChars.ToString("N0") + " حرف للمتجر). امسح أو اختصر حاجات قديمة الأول.";
            return null;
        }

        // A file's words into the store's data: the dashboard's upload, and a file the owner sends Sellybot's own WhatsApp number
        // (OwnerFiles.cs). The caller checked the size, the kind (Extract.TypeOf) and the plan's file kinds (PlanGate.LockedFileTypes).
        // Error = what to tell the owner, with the dashboard's status and code.
        //   replaceId: the dashboard's «🔄 بدّله بالجديد» (that item goes once the new one is in); replyTo: a file that came on WhatsApp
        //   (PdfReads tells the owner there when a long PDF ends after the wait). A PDF is read in the background (PdfReads.cs): the
        //   answer waits up to `wait`, then Pending (the read goes on, ReadId), else the end as for any file, Partial = what was missing.
        public class FileAdd { public int Id, Chars, Status = 200, ReadId, Replaced; public bool Pending; public string Title, Type, Code, Error, Partial, Ship; }   // Ship: a shipments sheet went to ShipSheet (what it did)
        //   source: where it came from, for «📕 ملفات PDF» in the admin (PdfKept.cs): site | app | whatsapp (a file with replyTo)
        public static async Task<FileAdd> AddFile(SqlConnection c, StoreInfo s, byte[] data, string fileName, string title, int replaceId = 0, string replyTo = null, int waitSec = 60, string source = null)
        {
            var a = new FileAdd { Type = Extract.TypeOf(fileName) };
            Func<int, string, string, FileAdd> no = (st, code, msg) => { a.Status = st; a.Code = code; a.Error = msg; return a; };
            if (a.Type == null) return no(400, "bad_type", BadTypeWhy(fileName));
            var unsafeWhy = Scan.Refuse(data, fileName);   // a virus check, and the rules for archives and PDFs, before it's read or kept (Scan.cs)
            if (unsafeWhy != null) return no(400, "unsafe", unsafeWhy);
            // a shipping company's sheet (ShipSheet.cs): its shipments, never the assistant's data (every customer's phone is in it)
            if (fileName != null && System.Text.RegularExpressions.Regex.IsMatch(fileName, @"\.(xlsx|csv)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                var ship = ShipSheet.FromUpload(c, s, data, fileName, string.IsNullOrWhiteSpace(title) ? null : title.Trim());
                if (ship != null)
                {
                    a.Title = Path.GetFileNameWithoutExtension(fileName); a.Type = "ship";
                    if (ship.Error != null) return no(400, "ship_sheet", ship.Error);
                    a.Ship = ShipSheet.Say(a.Title, ship); return a;
                }
            }
            // stop early if the database is already full (before spending time or Claude tokens reading the file)
            var early = Storage.CheckRoom(c, 0);
            if (early != null) return no(507, "storage_full", early);
            a.Title = Web.Str(new Dictionary<string, object> { { "t", title } }, "t", 200);
            if (string.IsNullOrWhiteSpace(a.Title)) a.Title = Path.GetFileNameWithoutExtension(fileName);
            if (replaceId > 0 && !IsFileItem(c, s.Id, replaceId)) replaceId = 0;

            // a PDF is read by code first (PdfText.cs: its letters, tables and Arabic put right, in a few seconds, no tokens); one it
            // can't read well (a scan, a font whose letters don't map) is read by Claude: from the plan's balance,
            // and a few a day; in passes, in the background (PdfReads.cs). One that doesn't go in whole is kept for the admin (PdfKept.cs);
            // one read in full never is.
            if (a.Type == "pdf")
            {
                if (!Web.Allow("kn-pdfcode:" + s.Id, 60, TimeSpan.FromHours(1))) return no(429, "rate_limited", "رفعت ملفات PDF كتير في الساعة دي. استنى شوية وجرّب تاني.");
                string src = source ?? (replyTo != null ? "whatsapp" : "site"), codeWhy = null;
                PdfText.Result pt = null;
                try { pt = await Task.Run(() => PdfText.Read(data)); }
                catch (Exception ex) { Log.Error(ex); codeWhy = PdfKept.Oops(ex); }
                if (pt != null) { PdfLog(s.Id, src, pt); if (!pt.Ok) codeWhy = pt.Why; }
                int pages = pt != null ? pt.Pages : 0;
                Func<int, string, string, FileAdd> kept = (st, code, msg) => { PdfKept.Keep(c, s.Id, data, fileName, a.Title, src, replyTo, pages, codeWhy, code, msg, replaceId); return no(st, code, msg); };
                if (pt != null && pt.Ok)
                {
                    var perr = CheckSize(c, s.Id, replaceId, pt.Text);
                    if (perr != null) return kept(400, "too_much", perr);
                    var proom = Storage.CheckRoom(c, pt.Text.Length);
                    if (proom != null) return kept(507, "storage_full", proom);
                    a.Id = Insert(c, s.Id, a.Title, "pdf", fileName, pt.Text); a.Chars = pt.Text.Length;
                    if (replaceId > 0) a.Replaced = DropItem(c, s.Id, replaceId);
                    else if (replyTo != null) a.Replaced = DropSameName(c, s.Id, a.Id, fileName);
                    PdfKept.Solved(c, s.Id, fileName);
                    return a;
                }
                if (Billing.LimitReached(c, s)) return kept(403, "limit", Billing.OverText(s) + "، فمش هنقدر نقرا ملفات PDF. ارفعه Word أو نص، أو زوّد الرصيد.");
                if (!Web.Allow("kn-pdf:" + s.Id, 10, TimeSpan.FromDays(1))) return kept(429, "rate_limited", "قريت ١٠ ملفات PDF النهارده. كمّل بكرة، أو ارفع الملف Word أو نص.");
                int rid = PdfReads.Begin(c, s, data, fileName, a.Title, replaceId, replyTo, src, codeWhy, pages);
                var d = await PdfReads.WaitFor(rid, TimeSpan.FromSeconds(waitSec));
                if (d == null) { a.Pending = true; a.ReadId = rid; return a; }
                if (d.Status == "failed") return no(d.Code == "storage_full" ? 507 : 400, d.Code, d.Note);
                a.Id = d.ItemId; a.Chars = d.Chars; a.Replaced = d.Replaced; a.Partial = d.Status == "partial" ? d.Note : null;
                return a;
            }
            string text;
            try
            {
                if (a.Type == "txt") text = Extract.PlainText(data);
                else if (a.Type == "docx") text = Extract.Word(data);
                else text = Extract.Excel(data);
            }
            catch (Exception ex)
            {
                Log.Error(ex);
                return no(400, "unreadable", "مقدرناش نقرا الملف ده. اتأكد إنه مش تالف أو محمي بباسورد.");
            }

            if (string.IsNullOrWhiteSpace(text)) return no(400, "empty", "الملف مافيهوش نص نقدر نقراه.");
            var err = CheckSize(c, s.Id, replaceId, text);
            if (err != null) return no(400, "too_much", err);
            var room = Storage.CheckRoom(c, text.Length);
            if (room != null) return no(507, "storage_full", room);
            a.Id = Insert(c, s.Id, a.Title, a.Type, fileName, text); a.Chars = text.Length;
            if (replaceId > 0) a.Replaced = DropItem(c, s.Id, replaceId);
            return a;
        }

        // the files and texts an owner added (never a store system's synced data)
        internal static bool IsFileItem(SqlConnection c, int storeId, int id)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.KnowledgeItems WHERE Id=@id AND StoreId=@s AND SourceType IN ('text','txt','docx','xlsx','pdf')", "@id", id, "@s", storeId))
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }
        internal static int DropItem(SqlConnection c, int storeId, int id)
        {
            int n;
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.KnowledgeItems WHERE Id=@id AND StoreId=@s AND SourceType IN ('text','txt','docx','xlsx','pdf')", "@id", id, "@s", storeId)) n = cmd.ExecuteNonQuery();
            if (n > 0) Db.BumpVersion(c, storeId);
            return n;
        }
        // the same file name again (a file sent on WhatsApp): the new copy takes the old one's place, so the assistant doesn't read two
        internal static int DropSameName(SqlConnection c, int storeId, int newId, string fileName)
        {
            int n;
            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.KnowledgeItems WHERE StoreId=@s AND Id<>@id AND LOWER(FileName)=LOWER(@f) AND SourceType IN ('txt','docx','xlsx','pdf')", "@s", storeId, "@id", newId, "@f", fileName))
                n = cmd.ExecuteNonQuery();
            if (n > 0) Db.BumpVersion(c, storeId);
            return n;
        }

        // App_Data\pdftext.log: every PDF, how the code read it (the admin's «📕 ملفات PDF» counts the last 7 days)
        //   <time> <store> <source> <pages>p <chars>c <ms>ms <loose>loose code|ai:<why>
        internal static void PdfLog(int storeId, string source, PdfText.Result pt)
        {
            try   // past 4 MB it starts again (the one before kept as pdftext.old.log)
            {
                var path = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/pdftext.log");
                if (path != null && File.Exists(path) && new FileInfo(path).Length > 4 * 1024 * 1024)
                    lock (typeof(Log)) { var old = Path.ChangeExtension(path, ".old.log"); if (File.Exists(old)) File.Delete(old); File.Move(path, old); }
            }
            catch (Exception ex) { Log.Error(ex); }
            Log.Note("pdftext.log", storeId + "\t" + source + "\t" + pt.Pages + "p\t" + pt.Chars + "c\t" + pt.Ms + "ms\t" + pt.Loose + "loose\t" + (pt.Ok ? "code" : "ai:" + pt.Why));
        }

        internal static int Insert(SqlConnection c, int storeId, string title, string type, string fileName, string content)
        {
            int id;
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.KnowledgeItems (StoreId, Title, SourceType, FileName, Content) OUTPUT INSERTED.Id VALUES (@s,@t,@ty,@f,@c)",
                "@s", storeId, "@t", title, "@ty", type, "@f", fileName, "@c", content))
                id = (int)cmd.ExecuteScalar();
            Db.BumpVersion(c, storeId);
            return id;
        }

        // a file we can't read, said for what it is (it was «المسموح: txt, md, csv…» in English: the CRO review)
        internal static string BadTypeWhy(string fileName)
        {
            var ext = (Path.GetExtension(fileName ?? "") ?? "").TrimStart('.').ToLowerInvariant();
            if (ext == "xls") return "ده ملف Excel قديم (xls). افتحه واحفظه Excel جديد (xlsx)، وارفعه تاني.";
            if (ext == "doc") return "ده ملف Word قديم (doc). افتحه واحفظه Word جديد (docx)، وارفعه تاني.";
            if (ext == "jpg" || ext == "jpeg" || ext == "png" || ext == "webp" || ext == "heic" || ext == "gif")
                return "دي صورة، والصور مش بتترفع كملف هنا. لو فيها منتجاتك وأسعارك، اكتبها في «✍️ اكتب نص».";
            return "الملف ده مش من الأنواع اللي بنقراها. ارفعه Word أو Excel أو PDF أو ملف نص.";
        }

        static List<Dictionary<string, object>> List(SqlConnection c, int storeId)
        {
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT Id, Title, SourceType, FileName, LEN(Content) AS Chars, UpdatedAt FROM dbo.KnowledgeItems WHERE StoreId=@s ORDER BY Id DESC", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    list.Add(new Dictionary<string, object>
                    {
                        { "id", r["Id"] }, { "title", r["Title"] }, { "type", r["SourceType"] }, { "fileName", r["FileName"] as string },
                        { "chars", r["Chars"] }, { "updated", Carriers.Cairo((DateTime)r["UpdatedAt"]).ToString("yyyy-MM-dd HH:mm") },   // Cairo time (it showed UTC: 2 hours early)
                    });
            return list;
        }

        static Dictionary<string, object> Item(SqlConnection c, int storeId, int id, bool withContent)
        {
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.KnowledgeItems WHERE Id=@id AND StoreId=@s", "@id", id, "@s", storeId))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                var d = new Dictionary<string, object>
                {
                    { "id", r["Id"] }, { "title", r["Title"] }, { "type", r["SourceType"] }, { "fileName", r["FileName"] as string },
                    { "chars", ((string)r["Content"]).Length }, { "updated", ((DateTime)r["UpdatedAt"]).ToString("yyyy-MM-dd HH:mm") },
                };
                if (withContent) d["content"] = r["Content"];
                return d;
            }
        }
    }

    public static class Log
    {
        public static void Error(Exception ex)
        {
            try
            {
                var path = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/errors.log");
                lock (typeof(Log)) File.AppendAllText(path, DateTime.UtcNow.ToString("o") + "\t" + ex.GetType().Name + "\t" + ex.Message + Environment.NewLine);
            }
            catch { }
            AiWatch.Saw(ex);   // Claude refusing every call (the balance, the key, the model): the admin hears it at once
        }

        // a line in App_Data/<file> (how each PDF was read: by code or by Claude, and why)
        public static void Note(string file, string line)
        {
            try
            {
                var path = System.Web.Hosting.HostingEnvironment.MapPath("~/App_Data/" + file);
                if (path == null) return;
                lock (typeof(Log)) File.AppendAllText(path, DateTime.UtcNow.ToString("o") + "\t" + line + Environment.NewLine);
            }
            catch { }
        }
    }
}
