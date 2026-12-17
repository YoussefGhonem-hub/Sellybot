// «Claude يجهّز متجرك», the merchant's accounts (the user, 2026-12-06: «عايز يبقى يقدر يربط حساباته بتاع شوبي فاي وايزي اوردرز من كلود
// واي حاجه تانيه ينفع تتربط اوتوماتيك»). What needs no secret, Claude does itself: Shopify's quick link by the store's address, the
// pixels' numbers, the site chat's domains. Or it gives the merchant one link to approve on the other side: EasyOrders' and
// WooCommerce's own approval pages, Telegram's make-a-bot button, WhatsApp's linking code. A secret is never typed in the chat
// (a Shopify app's Client secret, a bot token, a shipping company's key). Claude gives a Sellybot page instead (/oauth/keys?t=,
// 24 hours, until it links once) and the merchant types the secret there.
// Every link runs the dashboard's own code: KnowledgeHandler.ShopifyFull, WhatsAppHandler.Act, Carriers.Post, Tg.Connect and the
// install links. When that code answers on an HttpResponse, Capture runs it on one of its own and reads the answer back.
// Messenger / Instagram stay in the dashboard: they need the merchant's own Meta app and Facebook's sign-in.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public static partial class AiTools
    {
        // ---------- running the dashboard's own code ----------
        // code that answers on an HttpResponse (Web.Json / Web.Error) runs on a response of its own; an answer of 400 or more is a refusal
        internal static async Task<Dictionary<string, object>> Capture(Func<HttpResponse, Task> run)
        {
            var sw = new StringWriter(CultureInfo.InvariantCulture);
            var res = new HttpResponse(sw);
            try { await run(res); }
            catch (ShopException ex) { throw new AiToolError(ex.Message); }
            var text = sw.ToString();
            Dictionary<string, object> d = null;
            try { if (text.Length > 0) d = ShopJson.Obj(text); } catch (Exception) { }
            d = d ?? new Dictionary<string, object>();
            if (res.StatusCode >= 400)
            {
                var m = ShopJson.Str(ShopJson.At(d, "message"), 800);
                throw new AiToolError(m.Length > 0 ? m : "مانفعش دلوقتي (" + ShopJson.Str(ShopJson.At(d, "error"), 40) + "). جرّب تاني كمان شوية.");
            }
            return d;
        }
        internal static Task<Dictionary<string, object>> Capture(Action<HttpResponse> run) { return Capture(r => { run(r); return Task.CompletedTask; }); }

        // the plan's door, in PlanGate's own words
        static async Task Gate(SqlConnection c, StoreInfo s, string feature)
        {
            if (PlanGate.Allows(c, s, feature)) return;
            await Capture(r => PlanGate.Deny(r, c, s, feature));
            throw new AiToolError("ده مش في باقة الحساب ده.");
        }
        static async Task OneSystem(SqlConnection c, StoreInfo s, string feature)
        {
            if (!PlanGate.BothBlocked(c, s, feature)) return;
            await Capture(r => PlanGate.DenyBoth(r, c, s, feature));
            throw new AiToolError("الباقة دي بتربط نظام متجر واحد بس.");
        }
        static void NotLocked(SqlConnection c, StoreInfo s) { if (Billing.Locked(c, s)) throw new AiToolError(PlanLockModule.Message); }
        static HttpRequest Req { get { var h = HttpContext.Current; return h == null ? null : h.Request; } }
        static string Dash(Ctx x, string tab) { return x.Origin + "/dashboard.html#" + tab; }

        static void AddLinkTools()
        {
            Add("get_connections", "Linked accounts", "What the merchant has linked and what can be linked: WhatsApp, Messenger/Instagram, Telegram, Shopify, EasyOrders, WooCommerce, shipping companies, the chat on their own website and the ad pixels. Each part says whether the plan allows it and how to link it. Call it before linking and after the merchant says they finished.",
                Obj(D()), false, false, false, (x, a) => Connections(x));

            Add("connect_store_platform", "Link Shopify, EasyOrders or WooCommerce", "Links the merchant's online store so the assistant answers from its products and follows its orders. shopify: give store_url (www.mystore.com or name.myshopify.com); the quick link happens now (products and policies). easyorders: returns approve_link, the merchant opens it and presses install in EasyOrders. woocommerce: give store_url; returns approve_link, the merchant opens it and presses Approve in WordPress. Linked already = it syncs again (Shopify) or says so.",
                Obj(D("platform", D("type", "string", "enum", new[] { "shopify", "easyorders", "woocommerce" }), "store_url", S("The store's address as customers open it")), "platform"),
                true, false, false, (x, a) => ConnectPlatform(x, a));

            Add("connect_whatsapp", "Link WhatsApp", "Links the store's WhatsApp number so the assistant answers customers there. Give phone (the WhatsApp number to link, e.g. 01012345678): returns an 8-character code the merchant types in WhatsApp on that phone (Linked devices > Link a device > Link with phone number instead). Without phone it checks the link and finishes it. Needs the WhatsApp service on the account.",
                Obj(D("phone", S("The WhatsApp number to link"))), true, false, false, (x, a) => ConnectWhatsApp(x, a));

            Add("connect_telegram", "Link Telegram", "Gives the merchant a button link that makes the store's own Telegram bot in one tap (or a Sellybot page to paste a @BotFather token, when one-tap isn't on). Linked already = says the bot's name and link.",
                Obj(D()), true, false, false, (x, a) => ConnectTelegram(x));

            Add("secure_key_page", "A page for secret keys", "A Sellybot page (24 hours) where the merchant types a secret key themselves: never ask for secrets in the chat. for: shopify (the full link: their own Shopify app's Client ID + secret, for order tracking and WhatsApp order confirmation), telegram (a @BotFather bot token), bosta, shipblu, jt, aramex (shipping companies' keys). Give the link with its steps; then get_connections.",
                Obj(D("for", D("type", "string", "enum", AiKeys.Order)), "for"), true, false, false, (x, a) => KeyPage(x, a));

            Add("set_site_chat", "The chat on the merchant's own website", "The chat bubble on a website the merchant already has (Shopify theme, WordPress, any site): sets the domains it may show on and returns the code to paste before </body>, with where to paste it.",
                Obj(D("domains", A(D("type", "string"), "The website's domains, e.g. mystore.com; empty list = keep"))), true, false, true, (x, a) => Done(SiteChat(x, a)));

            Add("set_ad_pixels", "Ad pixels for «متجري»", "The ad-measuring pixel numbers of the store («متجري»): Meta (Facebook) Pixel ID (digits), TikTok Pixel ID (16-24 capital letters/digits), Snapchat Pixel ID (a uuid), Google Analytics measurement ID (G-...). Only numbers the merchant gives; empty string = remove.",
                Obj(D("meta", S("Meta Pixel ID"), "tiktok", S("TikTok Pixel ID"), "snapchat", S("Snapchat Pixel ID"), "google_analytics", S("GA4 measurement ID, G-..."))), true, true, false, (x, a) => Done(Pixels(x, a)));
        }

        // ---------- get_connections ----------
        static async Task<object> Connections(Ctx x)
        {
            var c = x.C; var s = Db.StoreById(c, x.S.Id) ?? x.S;
            Func<string, bool> can = f => PlanGate.Allows(c, s, f);

            // WhatsApp: a code typed in WhatsApp links the phone; the first look afterwards finishes it (free days, «مبروك الربط»)
            string waNumber = s.WaNumber ?? "";
            if (waNumber.Length == 0 && WaAccount.IsPlatform(s) && WaAccount.HasService(s) && Req != null)
                try { var q = await Capture(r => WhatsAppHandler.Act(c, Req, r, s, "qr", D())); if (ShopJson.Bool(ShopJson.At(q, "linked"))) waNumber = ShopJson.Str(ShopJson.At(q, "number"), 30); }
                catch (AiToolError) { }
            var wa = D("service_on", WaAccount.HasService(s), "linked", waNumber.Length > 0, "number", waNumber, "assistant_answers", s.WaEnabled,
                "how", waNumber.Length > 0 ? "Linked." : WaAccount.HasService(s) ? "connect_whatsapp with the store's WhatsApp number." : "WhatsApp isn't on: it comes with every plan, nothing to buy on its own. The merchant subscribes to a plan in «باقتي» (" + Dash(x, "plan") + "), then connect_whatsapp.");

            var meta = new Dictionary<string, object>();
            using (var cmd = Db.Cmd(c, "SELECT Channel, Name FROM dbo.MetaLinks WHERE StoreId=@s", "@s", s.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) meta[(string)r[0] == "ig" ? "instagram" : "facebook_page"] = r[1] as string ?? "";
            meta["how"] = meta.Count > 0 ? "Linked in the dashboard." : "Not from here: Messenger and Instagram need the merchant's own Meta app and Facebook's sign-in. They follow the steps at " + Dash(x, "social") + ".";

            var tl = Tg.Link(c, s.Id);
            var tg = D("allowed", can(Tg.Feature), "linked", tl != null, "bot", tl == null ? null : Tg.LinkJson(tl), "one_tap", Tg.Auto(c), "how", tl != null ? "Linked." : "connect_telegram.");

            bool both = can("bothstores");
            var shopify = D("allowed", can("shopify"), "quick_link", s.ShopifyDomain ?? "", "full_link", string.IsNullOrEmpty(s.ShopifyClientId) ? "" : s.ShopifyShop ?? "", "status", s.ShopifyStatus ?? "",
                "order_tracking", s.ShopifyOrders, "missing_permissions", ShopifyAdmin.Wanted.Where(w => !string.IsNullOrEmpty(s.ShopifyClientId) && !ShopifyAdmin.Has(s.ShopifyScopes, w)).ToArray(),
                "how", !string.IsNullOrEmpty(s.ShopifyClientId) ? "Fully linked." : !string.IsNullOrEmpty(s.ShopifyDomain) ? "Quick link only (products). For orders: secure_key_page for=shopify." : "connect_store_platform platform=shopify with the store's address; for orders later secure_key_page for=shopify.");
            var eo = D("allowed", can(EasyOrders.Feature), "linked", EasyOrders.Connected(s), "status", s.EoStatus ?? "", "order_tracking", s.EoOrders, "how", EasyOrders.Connected(s) ? "Linked." : "connect_store_platform platform=easyorders.");
            var woo = D("allowed", can(WooCommerce.Feature), "linked", WooCommerce.Connected(s), "store", s.WooUrl ?? "", "status", s.WooStatus ?? "", "how", WooCommerce.Connected(s) ? "Linked." : "connect_store_platform platform=woocommerce with the store's address.");

            bool shopOpen = Shops.Visible(c, s), carriersOn = Carriers.On(c, s), outer = Carriers.OuterOn(c, s);
            var linkedCo = new Dictionary<string, string>();
            using (var cmd = Db.Cmd(c, "SELECT Company, LastError FROM dbo.Carriers WHERE StoreId=@s", "@s", s.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) linkedCo[(string)r[0]] = r[1] as string ?? "";
            var ship = D("available", carriersOn && (shopOpen || outer), "companies", Carriers.All.Select(co => (object)D("id", co.Id, "name", co.Name, "linked", linkedCo.ContainsKey(co.Id), "problem", linkedCo.ContainsKey(co.Id) ? linkedCo[co.Id] : "")).ToList(),
                "how", !carriersOn ? "Not open to this account." : !(shopOpen || outer) ? "They work with «متجري» orders or linked Shopify / EasyOrders / WooCommerce orders: link one first." : "secure_key_page for=<company id>. J&T needs the merchant's own commercial register; Aramex an API user from their rep.");

            var site = D("embed_code", Embed(x, s), "allowed_domains", (s.AllowedOrigins ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), "how", "set_site_chat with the website's domains.");

            object pixels = null;
            if (shopOpen) { var sh = Shops.ByStore(c, s.Id); var px = sh == null ? null : ShopJson.Sub(sh.Settings, "pixel"); pixels = D("meta", ShopJson.Str(ShopJson.At(px, "meta"), 30), "tiktok", ShopJson.Str(ShopJson.At(px, "tiktok"), 30), "snapchat", ShopJson.Str(ShopJson.At(px, "snap"), 40), "google_analytics", ShopJson.Str(ShopJson.At(px, "ga"), 20)); }

            return D("account_locked", Billing.Locked(c, s), "whatsapp", wa, "messenger_instagram", meta, "telegram", tg,
                "store_systems", D("one_only", !both, "note", both ? "Several store systems may be linked." : "This plan links one store system: Shopify, EasyOrders or WooCommerce.", "shopify", shopify, "easyorders", eo, "woocommerce", woo),
                "shipping_companies", ship, "site_chat", site, "store_pixels", pixels ?? (object)"«متجري» isn't open on this account.");
        }
        static string Embed(Ctx x, StoreInfo s) { return "<script src=\"" + x.Origin + "/widget.js\" data-store=\"" + s.Slug + "\" defer></script>"; }

        // ---------- connect_store_platform ----------
        static async Task<object> ConnectPlatform(Ctx x, Dictionary<string, object> a)
        {
            var c = x.C; var s = Db.StoreById(c, x.S.Id) ?? x.S;
            string p = Str(a, "platform", 20).ToLowerInvariant(), url = Str(a, "store_url", 300).Trim();
            string feature = p == "shopify" ? "shopify" : p == "easyorders" ? EasyOrders.Feature : p == "woocommerce" ? WooCommerce.Feature : null;
            if (feature == null) throw new AiToolError("platform is shopify, easyorders or woocommerce.");
            NotLocked(c, s);
            await Gate(c, s, feature);
            bool linked = p == "shopify" ? !string.IsNullOrEmpty(s.ShopifyDomain) || !string.IsNullOrEmpty(s.ShopifyClientId) : p == "easyorders" ? EasyOrders.Connected(s) : WooCommerce.Connected(s);
            if (!linked) await OneSystem(c, s, feature);

            if (p == "shopify")
            {
                if (!Web.Allow("shop:" + s.Id, 12, TimeSpan.FromHours(1))) throw new AiToolError("حدّثت كتير، استنى شوية وجرّب تاني.");
                var adm = ShopifyAdmin.For(s);   // fully linked: the Admin API
                string domain = null;
                if (adm == null)
                {
                    domain = Shopify.NormalizeDomain(url.Length > 0 ? url : s.ShopifyDomain);
                    if (domain == null) throw new AiToolError(url.Length == 0 ? "Ask the merchant for their Shopify store's address (www.mystore.com or name.myshopify.com)." : "اكتب دومين متجرك صح، مثلًا my-shop.myshopify.com أو www.mystore.com");
                }
                var early = Storage.CheckRoom(c, 0); if (early != null) throw new AiToolError(early);
                Shopify.SyncResult r;
                try { using (var cts = new CancellationTokenSource(TimeSpan.FromMinutes(4))) r = adm != null ? await ShopifyAdmin.FetchCatalog(adm, cts.Token) : await Shopify.Fetch(domain, cts.Token); }
                catch (ShopifyException ex) { throw new AiToolError(ex.Message); }
                catch (Exception ex) { Log.Error(ex); throw new AiToolError("مقدرناش نوصل لمتجرك على Shopify دلوقتي. اتأكد من الدومين وجرّب تاني."); }
                var saveErr = Shopify.Save(c, s.Id, r); if (saveErr != null) throw new AiToolError(saveErr);
                return D("done", true, "link", adm != null ? "full" : "quick", "domain", r.Domain, "products", r.Products, "policies", r.Policies, "shop_name", r.ShopName ?? "",
                    "next", adm != null ? "Synced again through the merchant's Shopify app." : "The quick link reads the public products and policies, and Sellybot syncs them by itself. Order tracking in the chat, WhatsApp order confirmation and exact stock need the full link: the merchant makes their own Shopify app (about 15 minutes, on a computer). Offer it: secure_key_page for=shopify.");
            }
            if (p == "easyorders")
            {
                if (linked) return D("done", true, "linked", true, "status", s.EoStatus ?? "");
                var link = Back(EasyOrders.InstallUrl(x.Origin, s, EasyOrders.HookKey(c, s)), "redirect_url", x.Origin + "/dashboard.html?eo=1", x.Origin + "/oauth/keys?done=easyorders");
                return D("done", false, "approve_link", link,
                    "tell_merchant", "افتح اللينك ده وادخل بحسابك على EasyOrders، ووافق على تثبيت Sellybot. المنتجات هتتسحب لوحدها في دقيقة، والأوردرات الجديدة هتوصلنا لوحدها.",
                    "then", "When the merchant says they approved, call get_connections: store_systems.easyorders.linked becomes true.");
            }
            // woocommerce
            if (linked) return D("done", true, "linked", true, "store", s.WooUrl ?? "", "status", s.WooStatus ?? "");
            if (!Web.Allow("wc-start:" + s.Id, 20, TimeSpan.FromHours(1))) throw new AiToolError("جرّبت كتير، استنى شوية وجرّب تاني.");
            bool bad; string u = WooCommerce.NormalizeUrl(url, out bad);
            if (u == null) throw new AiToolError(url.Length == 0 ? "Ask the merchant for their WooCommerce store's address (e.g. mystore.com)." : "اكتب لينك متجرك زي ما زباينك بيفتحوه، مثلًا mystore.com");
            string rest;
            try { rest = await WooCommerce.Detect(u); }
            catch (WooException ex) { throw new AiToolError(ex.Message); }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WooUrl=@u, WooRest=@r WHERE Id=@s AND WooKey IS NULL", "@u", u, "@r", rest, "@s", s.Id)) cmd.ExecuteNonQuery();
            var wl = Back(WooCommerce.InstallUrl(x.Origin, s, WooCommerce.HookKey(c, s), u, rest), "return_url", x.Origin + "/dashboard.html?woo=1#woocommerce", x.Origin + "/oauth/keys?done=woocommerce");
            return D("done", false, "approve_link", wl,
                "tell_merchant", "افتح اللينك ده، وادخل بحساب الأدمن بتاع موقعك لو طلب، ودوس Approve. المنتجات هتتسحب لوحدها، والأوردرات الجديدة هتوصلنا لوحدها.",
                "then", "When the merchant says they approved, call get_connections: store_systems.woocommerce.linked becomes true. If WordPress refuses, secure_key_page can't help here: they paste a REST API key at " + Dash(x, "woocommerce") + ".");
        }
        // the approval page sends the merchant back to a Sellybot page that says «ارجع لـ Claude» instead of the dashboard (which asks to sign in)
        static string Back(string link, string param, string from, string to)
        {
            var a = "&" + param + "=" + Uri.EscapeDataString(from); var b = "&" + param + "=" + Uri.EscapeDataString(to);
            return link.Contains(a) ? link.Replace(a, b) : link;
        }

        // ---------- connect_whatsapp ----------
        static async Task<object> ConnectWhatsApp(Ctx x, Dictionary<string, object> a)
        {
            var c = x.C; var s = Db.StoreById(c, x.S.Id) ?? x.S; var req = Req;
            if (req == null) throw new AiToolError("جرّب تاني.");
            if (!WaAccount.HasService(s)) throw new AiToolError("الواتساب مش شغال على الحساب ده: هو جوه كل الباقات، والتاجر يشترك في باقة من «باقتي» في لوحة Sellybot (" + Dash(x, "plan") + ")، وبعدها تقدر تربطها من هنا.");
            if (string.IsNullOrEmpty(s.WaInstance)) { await Capture(r => WhatsAppHandler.Act(c, req, r, s, "link", D())); s = Db.StoreById(c, s.Id); }
            if (!WaAccount.IsPlatform(s)) return D("linked", !string.IsNullOrEmpty(s.WaNumber), "number", s.WaNumber ?? "", "note", "This store links WhatsApp through its own provider account; that is managed in the dashboard (" + Dash(x, "wa") + ").");
            string phone = Str(a, "phone", 40).Trim();
            if (phone.Length == 0)
            {
                var q = await Capture(r => WhatsAppHandler.Act(c, req, r, s, "qr", D()));
                if (ShopJson.Bool(ShopJson.At(q, "linked"))) return D("linked", true, "number", ShopJson.Str(ShopJson.At(q, "number"), 30), "next", "The assistant answers on WhatsApp now. Tell the merchant to send a message from another phone to try it.");
                return D("linked", false, "need", "Ask the merchant which WhatsApp number to link (the store's number), then call connect_whatsapp with phone.");
            }
            var p = await Capture(r => WhatsAppHandler.Act(c, req, r, s, "pair", D("phone", phone)));
            if (ShopJson.Bool(ShopJson.At(p, "linked")))
            {
                var q = await Capture(r => WhatsAppHandler.Act(c, req, r, s, "qr", D()));
                return D("linked", true, "number", ShopJson.Str(ShopJson.At(q, "number"), 30));
            }
            return D("linked", false, "code", ShopJson.Str(ShopJson.At(p, "display"), 20), "phone", ShopJson.Str(ShopJson.At(p, "phone"), 30), "expires_in_seconds", ShopJson.At(p, "expiresIn"),
                "tell_merchant", "على الموبايل اللي عليه الرقم ده: افتح واتساب ← الإعدادات ← الأجهزة المرتبطة ← ربط جهاز ← «الربط برقم الهاتف بدلًا من ذلك»، واكتب الكود ده. الكود بيخلص بسرعة، فاكتبه على طول.",
                "then", "When they say they typed it, call connect_whatsapp again without phone: it checks and finishes the link. A code that expired: call it with phone again for a new one.");
        }

        // ---------- connect_telegram ----------
        static async Task<object> ConnectTelegram(Ctx x)
        {
            var c = x.C; var s = Db.StoreById(c, x.S.Id) ?? x.S;
            NotLocked(c, s);
            await Gate(c, s, Tg.Feature);
            var l = Tg.Link(c, s.Id);
            if (l != null) return D("linked", true, "bot", Tg.LinkJson(l), "customers_link", string.IsNullOrEmpty(l.Username) ? "" : "https://t.me/" + l.Username);
            if (!Web.Allow("tg:" + s.Id, 60, TimeSpan.FromHours(1))) throw new AiToolError("جرّبت كتير، استنى شوية وجرّب تاني.");
            if (Tg.Auto(c))
            {
                string code = "sb" + WhatsAppBot.NewKey().Substring(0, 30);
                using (var cmd = Db.Cmd(c, @"DELETE FROM dbo.TgStarts WHERE (StoreId=@s AND UsedAt IS NULL) OR ExpiresAt < DATEADD(DAY,-1,SYSUTCDATETIME());
                    INSERT INTO dbo.TgStarts(Code, StoreId, ExpiresAt) VALUES(@c, @s, DATEADD(MINUTE,30,SYSUTCDATETIME()));", "@s", s.Id, "@c", code)) cmd.ExecuteNonQuery();
                return D("linked", false, "make_bot_link", "https://t.me/" + Tg.ManagerUser(c) + "?start=" + code, "valid_minutes", 30,
                    "tell_merchant", "افتح اللينك ده من موبايلك (لازم يكون عليه تيليجرام)، ودوس Start، وبعدين دوس الزرار اللي هيظهرلك ووافق. بوت متجرك هيتعمل ويتربط لوحده.",
                    "then", "When they say it's done, call connect_telegram again: it shows the bot and its link for customers.");
            }
            var t = NewKeyPage(x, s, "telegram");
            return D("linked", false, "token_page", t, "valid_hours", 24, "tell_merchant", AiKeys.Kinds["telegram"].Tell, "then", "When they say it worked, call connect_telegram again.");
        }

        // ---------- secure_key_page ----------
        static async Task<object> KeyPage(Ctx x, Dictionary<string, object> a)
        {
            var c = x.C; var s = Db.StoreById(c, x.S.Id) ?? x.S;
            string k = Str(a, "for", 20).ToLowerInvariant();
            AiKeys.Kind kind; if (!AiKeys.Kinds.TryGetValue(k, out kind)) throw new AiToolError("for is one of: " + string.Join(", ", AiKeys.Order) + ".");
            NotLocked(c, s);
            await AiKeys.CanLink(c, s, k);   // the same doors the page checks, said now
            var link = NewKeyPage(x, s, k);
            return D("link", link, "valid_hours", 24, "for", kind.Title, "tell_merchant", kind.Tell, "steps_on_the_page", kind.Steps.Select(z => AiKeys.Plain(z)).ToArray(),
                "then", "The merchant types the key on that page, never in this chat. If they paste a secret here anyway, don't use it: give them this page. When they say it worked, call get_connections.");
        }
        static string NewKeyPage(Ctx x, StoreInfo s, string kind)
        {
            if (!Web.Allow("ai-keys:" + s.Id, 20, TimeSpan.FromHours(1))) throw new AiToolError("لينكات كتير، استنى شوية وجرّب تاني.");
            var t = AiConnect.NewToken("sbk_");
            using (var cmd = Db.Cmd(x.C, @"DELETE FROM dbo.AiKeyPages WHERE StoreId=@s AND Kind=@k AND UsedAt IS NULL;
                INSERT INTO dbo.AiKeyPages(Hash, StoreId, Kind, TokenId, ExpiresAt) VALUES(@h, @s, @k, @t, DATEADD(HOUR, 24, SYSUTCDATETIME()))",
                "@h", AiConnect.Hash(t), "@s", s.Id, "@k", kind, "@t", x.TokenId)) cmd.ExecuteNonQuery();
            return x.Origin + "/oauth/keys?t=" + t;
        }

        // ---------- set_site_chat ----------
        static object SiteChat(Ctx x, Dictionary<string, object> a)
        {
            var c = x.C; var s = Db.StoreById(c, x.S.Id) ?? x.S;
            NotLocked(c, s);
            if (Has(a, "domains"))
            {
                var list = ShopJson.List(a["domains"]).Select(v => ShopJson.Str(v, 200).Trim()).Where(v => v.Length > 0).ToList();
                if (list.Count > 0)
                {
                    var o = StoreHandler.NormalizeOrigins(string.Join(",", list.Concat((s.AllowedOrigins ?? "").Split(',')).Where(v => v.Length > 0)));
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AllowedOrigins=@o, DataVersion=DataVersion+1 WHERE Id=@s", "@o", (object)o ?? DBNull.Value, "@s", s.Id)) cmd.ExecuteNonQuery();
                    ChatLook.Forget(s.Slug);
                    s = Db.StoreById(c, s.Id);
                }
            }
            return D("ok", true, "allowed_domains", (s.AllowedOrigins ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), "embed_code", Embed(x, s),
                "where_to_paste", D("shopify", "Shopify: Online Store > Themes > ... > Edit code > layout/theme.liquid, paste it just before </body>, Save.",
                    "wordpress", "WordPress: a header/footer plugin (e.g. WPCode) > Footer, or the theme's footer.php before </body>.",
                    "any_site", "Any website: just before </body> on every page."),
                "note", "The bubble shows only on the domains listed here. Their «متجري» store has the chat already; this is for another website.");
        }

        // ---------- set_ad_pixels ----------
        static object Pixels(Ctx x, Dictionary<string, object> a)
        {
            var sh = ShopOf(x, true);
            var px = D(); var map = new[] { new[] { "meta", "meta" }, new[] { "tiktok", "tiktok" }, new[] { "snapchat", "snap" }, new[] { "google_analytics", "ga" } };
            foreach (var m in map) if (Has(a, m[0])) px[m[1]] = Str(a, m[0], 60).Trim();
            if (px.Count == 0) throw new AiToolError("Give at least one pixel number.");
            var old = ShopJson.Sub(sh.Settings, "pixel"); var all = D();
            foreach (var m in map) all[m[1]] = px.ContainsKey(m[1]) ? px[m[1]] : ShopJson.Str(ShopJson.At(old, m[1]), 60);
            Act(x, sh, "a", "settings", "settings", D("pixel", all));
            var now = ShopJson.Sub(Fresh(x).Settings, "pixel");
            var lost = map.Where(m => px.ContainsKey(m[1]) && ((string)px[m[1]]).Length > 0 && ShopJson.Str(ShopJson.At(now, m[1]), 60).Length == 0).Select(m => m[0] + ": not a valid id").ToList();
            return D("ok", true, "pixels", D("meta", ShopJson.Str(ShopJson.At(now, "meta"), 30), "tiktok", ShopJson.Str(ShopJson.At(now, "tiktok"), 30), "snapchat", ShopJson.Str(ShopJson.At(now, "snap"), 40), "google_analytics", ShopJson.Str(ShopJson.At(now, "ga"), 20)),
                "not_saved", lost, "note", "Server-side measuring (Meta's Conversions API token) is set in the dashboard: " + Dash(x, "shop/ads") + ".");
        }
    }

    // ---------- /oauth/keys: the merchant types a secret on Sellybot's page, not in the chat ----------
    public static class AiKeys
    {
        public class Field { public string Key, Label, Ph; public bool Secret; public int Max; }
        public class Kind { public string Title, Tell; public string[] Steps; public Field[] Fields; }
        static Field F(string key, string label, int max, bool secret = false, string ph = "") { return new Field { Key = key, Label = label, Max = max, Secret = secret, Ph = ph }; }

        public static readonly string[] Order = { "shopify", "telegram", "bosta", "shipblu", "jt", "aramex" };
        public static readonly Dictionary<string, Kind> Kinds = new Dictionary<string, Kind> {
            { "shopify", new Kind { Title = "اربط Shopify ربط كامل",
                Tell = "افتح اللينك ده من الكمبيوتر، واعمل الخطوات اللي فيه (حوالي 15 دقيقة، من غير برمجة)، وحط المفاتيح هناك مش هنا في الشات. بعد كده المساعد هيتابع أوردراتك ويأكدها على واتساب.",
                Steps = new[] {
                    "ادخل على <a href=\"https://dev.shopify.com/dashboard/\" target=\"_blank\" rel=\"noopener\" dir=\"ltr\">dev.shopify.com/dashboard</a> بنفس حساب متجرك.",
                    "دوس <b dir=\"ltr\">Create app</b> وسمّيه Sellybot.",
                    "في إعدادات النسخة (Version) حط دول في خانة <b dir=\"ltr\">Scopes</b>:<code dir=\"ltr\">read_products,read_inventory,read_orders,read_all_orders,write_orders,write_draft_orders,read_fulfillments</code>",
                    "من <b dir=\"ltr\">API access requests</b> ← <b dir=\"ltr\">Protected customer data</b> اطلب الوصول واختار Name وEmail وPhone وAddress (من غيرها Shopify بيخفي موبايل الزبون).",
                    "دوس <b dir=\"ltr\">Release</b>، وبعدين <b dir=\"ltr\">Install</b> واختار متجرك ووافق.",
                    "من <b dir=\"ltr\">Settings</b> بتاع التطبيق انسخ <b dir=\"ltr\">Client ID</b> و<b dir=\"ltr\">Client secret</b> وحطهم تحت." },
                Fields = new[] { F("shop", "دومين المتجر", 300, false, "mystore.com أو name.myshopify.com"), F("clientId", "Client ID", 200), F("secret", "Client secret", 300, true) } } },
            { "telegram", new Kind { Title = "اربط بوت تيليجرام",
                Tell = "اعمل بوت من @BotFather على تيليجرام (اكتبله /newbot واختار اسم)، وهيبعتلك توكن. افتح اللينك ده وحط التوكن هناك، مش هنا في الشات.",
                Steps = new[] { "افتح <a href=\"https://t.me/BotFather\" target=\"_blank\" rel=\"noopener\" dir=\"ltr\">@BotFather</a> على تيليجرام واكتبله <b dir=\"ltr\">/newbot</b>.", "اكتب اسم البوت، وبعده اسم مستخدم آخره <b dir=\"ltr\">bot</b>.", "هيبعتلك توكن شبه <span dir=\"ltr\">123456:ABC-...</span>. انسخه وحطه تحت." },
                Fields = new[] { F("token", "توكن البوت", 120, true, "123456789:AA...") } } },
            { "bosta", new Kind { Title = "اربط بوسطة",
                Tell = "افتح اللينك ده وحط مفتاح API بتاع بوسطة هناك، مش هنا في الشات. الشحنات هتتبعت لحسابك إنت والتحصيل بيروحلك على طول.",
                Steps = new[] { "افتح حسابك على بوسطة: Settings ثم API Integration، ودوس Request OTP واكتب الكود اللي جالك.", "دوس Create API key. اختار <b dir=\"ltr\">Full access</b> لو عايز تلغي الشحنات من Sellybot، أو <b dir=\"ltr\">Read/Write</b>.", "المفتاح بيظهر مرة واحدة بس. انسخه وحطه تحت." },
                Fields = new[] { F("key", "مفتاح API", 600, true) } } },
            { "shipblu", new Kind { Title = "اربط ShipBlu",
                Tell = "افتح اللينك ده وحط مفتاح ShipBlu هناك، مش هنا في الشات.",
                Steps = new[] { "افتح حسابك على ShipBlu، وادخل Integrations.", "دوس علامة + فوق، هيطلع المفتاح.", "انسخه وحطه تحت." },
                Fields = new[] { F("key", "المفتاح", 600, true) } } },
            { "jt", new Kind { Title = "اربط J&T",
                Tell = "J&T محتاجة سجل تجاري واعتماد على J&T Open Platform. لو عندك المفاتيح، افتح اللينك ده وحطها هناك، مش هنا في الشات.",
                Steps = new[] { "سجّل على J&T Open Platform (<span dir=\"ltr\">open.jtjms-eg.com</span>) وقدّم الاعتماد بسجلك التجاري.", "بعد الاعتماد افتح Personal center وانسخ <b dir=\"ltr\">apiAccount</b> و<b dir=\"ltr\">privateKey</b>.", "من فرع J&T بتاعك خد كود العميل والباسورد، واتأكد إن التحصيل عند الاستلام متفعّل.", "اكتبهم تحت. بعد الربط هيظهرلك في «شركات الشحن» عنوان إشعارات تسجّله عندهم." },
                Fields = new[] { F("acc", "apiAccount", 40), F("pk", "privateKey", 200, true), F("code", "كود العميل", 30), F("key", "الباسورد", 100, true) } } },
            { "aramex", new Kind { Title = "اربط أرامكس",
                Tell = "اطلب من مندوب أرامكس يوزر API للربط، وافتح اللينك ده وحط بياناته هناك، مش هنا في الشات.",
                Steps = new[] { "كلّم مندوب أرامكس واطلب <b>يوزر API</b> للربط، منفصل عن يوزر دخولك العادي.", "هيدّيك: اسم المستخدم، الباسورد، رقم الحساب، الـ PIN، كود الفرع (زي <span dir=\"ltr\">CAI</span>)، كود الدولة (<span dir=\"ltr\">EG</span>).", "اكتبهم تحت." },
                Fields = new[] { F("u", "اسم المستخدم (UserName)", 80), F("key", "الباسورد (Password)", 60, true), F("acc", "رقم الحساب (AccountNumber)", 20), F("pin", "الـ PIN (AccountPin)", 12, true), F("ent", "كود الفرع (AccountEntity)", 3, false, "CAI"), F("cc", "كود الدولة (AccountCountryCode)", 2, false, "EG") } } },
        };
        public static string Plain(string html) { return System.Text.RegularExpressions.Regex.Replace(HttpUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " ")), @"\s+", " ").Trim(); }

        // what the account must have for this kind (the tool says it before giving the page; the page checks it again)
        internal static async Task CanLink(SqlConnection c, StoreInfo s, string kind)
        {
            if (kind == "shopify")
            {
                await AiToolsGate(c, s, "shopify");
                if (string.IsNullOrEmpty(s.ShopifyDomain) && string.IsNullOrEmpty(s.ShopifyClientId) && PlanGate.BothBlocked(c, s, "shopify"))
                { await AiTools.Capture(r => PlanGate.DenyBoth(r, c, s, "shopify")); throw new AiToolError("الباقة دي بتربط نظام متجر واحد بس."); }
                return;
            }
            if (kind == "telegram") { await AiToolsGate(c, s, Tg.Feature); return; }
            if (!Carriers.On(c, s)) throw new AiToolError("شركات الشحن مش متاحة للحساب ده دلوقتي.");
            if (!(Shops.Visible(c, s) || Carriers.OuterOn(c, s))) throw new AiToolError("شركات الشحن بتشتغل مع أوردرات «متجري» أو Shopify أو EasyOrders أو WooCommerce: اربط واحد منهم الأول.");
        }
        static async Task AiToolsGate(SqlConnection c, StoreInfo s, string feature)
        {
            if (PlanGate.Allows(c, s, feature)) return;
            await AiTools.Capture(r => PlanGate.Deny(r, c, s, feature));
            throw new AiToolError("ده مش في باقة الحساب ده.");
        }

        // GET = the page; POST {fields} = link it. ?done=easyorders|woocommerce = where those approval pages send the merchant back.
        internal static async Task Serve(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.AppendHeader("X-Frame-Options", "DENY");
            var done = (req.QueryString["done"] ?? "").ToLowerInvariant();
            if (done == "easyorders" || done == "woocommerce")
            {
                bool failed = req.QueryString["success"] == "0";
                AiHandler.Page(res, 200, failed ? "الربط مااتمّش" : "تمام",
                    failed ? "<p class=\"lead\">الموافقة مااتمّتش. ارجع لـ Claude وقوله، وهو يدّيك طريقة تانية.</p>"
                           : "<p class=\"lead\">✅ وافقت على ربط " + (done == "easyorders" ? "EasyOrders" : "WooCommerce") + ". ارجع لـ Claude وقوله «خلّصت» عشان يتأكد إن المنتجات اتسحبت.</p>");
                return;
            }
            var t = req.QueryString["t"] ?? "";
            using (var c = Db.Open())
            {
                int id = 0, storeId = 0, tokenId = 0, tries = 0; string kind = null;
                using (var cmd = Db.Cmd(c, "SELECT Id, StoreId, Kind, TokenId, Tries FROM dbo.AiKeyPages WHERE Hash=@h AND ExpiresAt > SYSUTCDATETIME() AND UsedAt IS NULL", "@h", AiConnect.Hash(t)))
                using (var r = cmd.ExecuteReader()) if (r.Read()) { id = (int)r[0]; storeId = (int)r[1]; kind = (string)r[2]; tokenId = (int)r[3]; tries = (int)r[4]; }
                Kind k = null; if (kind != null) Kinds.TryGetValue(kind, out k);
                var s = id == 0 || k == null ? null : Db.StoreById(c, storeId);

                if (req.HttpMethod == "POST")
                {
                    res.Cache.SetCacheability(HttpCacheability.NoCache);
                    if (!Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    if (s == null) { Web.Error(res, 410, "expired", "اللينك ده خلص أو اتستخدم. اطلب لينك جديد من Claude."); return; }
                    if (tries >= 12 || !Web.Allow("ai-key-page:" + Web.Ip(req), 40, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "محاولات كتير. اطلب لينك جديد من Claude بعد شوية."); return; }
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.AiKeyPages SET Tries=Tries+1 WHERE Id=@i", "@i", id)) cmd.ExecuteNonQuery();
                    var b = Web.Body(req, 4000);
                    string message; bool ok = false;
                    try
                    {
                        if (Billing.Locked(c, s)) throw new AiToolError(PlanLockModule.Message);
                        await CanLink(c, s, kind);
                        message = await Link(c, req, s, kind, b);
                        ok = true;
                    }
                    catch (AiToolError ex) { message = ex.Message; }
                    catch (ShopException ex) { message = ex.Message; }
                    if (ok) using (var cmd = Db.Cmd(c, "UPDATE dbo.AiKeyPages SET UsedAt=SYSUTCDATETIME() WHERE Id=@i", "@i", id)) cmd.ExecuteNonQuery();
                    string note = k.Title + (ok ? "" : ": " + message); if (note.Length > 300) note = note.Substring(0, 300);
                    try { using (var cmd = Db.Cmd(c, "INSERT INTO dbo.AiLog(StoreId, TokenId, Tool, Ok, Note) VALUES(@s, @t, @n, @o, @x)", "@s", storeId, "@t", tokenId, "@n", "key_page", "@o", ok, "@x", note)) cmd.ExecuteNonQuery(); }
                    catch (Exception ex) { Log.Error(ex); }
                    if (ok) Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "message", message } });
                    else Web.Error(res, 400, "refused", message);
                    return;
                }

                if (s == null) { AiHandler.Page(res, 410, "اللينك ده خلص", "<p>لينك المفاتيح بيشتغل 24 ساعة، ولمرة ربط واحدة. قول لـ Claude يدّيك لينك جديد.</p>"); return; }
                var sb = new StringBuilder();
                sb.Append("<p class=\"lead\">لمتجر <b>").Append(AiHandler.Enc(s.Name)).Append("</b>. المفاتيح بتتكتب هنا بس، مش في الشات مع Claude، وبتتحفظ عندنا متشفّرة.</p>");
                sb.Append("<ol class=\"ks\">"); foreach (var st in k.Steps) sb.Append("<li>").Append(st).Append("</li>"); sb.Append("</ol>");
                sb.Append("<form id=\"kf\" autocomplete=\"off\">");
                foreach (var f in k.Fields)
                    sb.Append("<label>").Append(AiHandler.Enc(f.Label)).Append("<input dir=\"ltr\" name=\"").Append(f.Key).Append("\" type=\"").Append(f.Secret ? "password" : "text").Append("\" maxlength=\"").Append(f.Max)
                      .Append("\" placeholder=\"").Append(AiHandler.Enc(f.Ph)).Append("\" autocomplete=\"").Append(f.Secret ? "new-password" : "off").Append("\" spellcheck=\"false\" required></label>");
                sb.Append("<button type=\"submit\">اربط</button></form><p id=\"km\" role=\"status\"></p>");
                sb.Append("<p class=\"small\">بعد ما يتربط ارجع لـ Claude وقوله «خلّصت».</p>");
                sb.Append("<style>.ks{padding-inline-start:20px;margin:8px 0 6px;font-size:14.5px;color:#4a403a}.ks li{margin:6px 0}.ks b[dir],.ks a[dir],.ks span[dir]{unicode-bidi:isolate;white-space:nowrap}.ks code{display:block;margin-top:6px;padding:8px;background:#f6f1ea;border-radius:8px;font-size:12.5px;word-break:break-all;user-select:all}#km{margin:12px 0 0}#km.err{background:#fdecea;color:#a3261b;border-radius:10px;padding:9px 12px}#km.ok{background:#e8f6ee;color:#17603f;border-radius:10px;padding:9px 12px}</style>");
                sb.Append("<script>").Append(Js).Append("</script>");
                AiHandler.Page(res, 200, k.Title, sb.ToString());
            }
        }

        // the link itself, through the dashboard's own code; returns what the merchant reads, or throws a refusal
        static async Task<string> Link(SqlConnection c, HttpRequest req, StoreInfo s, string kind, Dictionary<string, object> b)
        {
            if (kind == "shopify")
            {
                var d = await AiTools.Capture(r => KnowledgeHandler.ShopifyFull(c, s, b, "https://" + req.Url.Host + req.ApplicationPath, r));
                var missing = ShopJson.List(ShopJson.At(d, "missing")).Select(v => ShopJson.Str(v, 40)).Where(v => v.Length > 0).ToList();
                return "✅ اتربط Shopify ربط كامل: " + ShopJson.Int(ShopJson.At(d, "products")) + " منتج." + (missing.Count > 0 ? " ناقص صلاحيات: " + string.Join("، ", missing) + " (ضيفها في Scopes واعمل Release ووافق عليها)." : "");
            }
            if (kind == "telegram")
            {
                var err = await Tg.Connect(s.Id, Web.Str(b, "token", 120), false, null, WaAccount.Origin(req));
                if (err != null) throw new AiToolError(err);
                TgLink l; l = Tg.Link(c, s.Id);
                return "✅ البوت اتربط" + (l != null && !string.IsNullOrEmpty(l.Username) ? ": t.me/" + l.Username : "") + ".";
            }
            // a shipping company: Carriers' own link (it checks the key with the company before saving it)
            b["c"] = kind;
            var co = Carriers.Of(kind);
            await AiTools.Capture(async r =>
            {
                Func<Task> later;
                if (!Carriers.Post(c, s, null, "ship-link", b, r, out later)) { Web.Error(r, 400, "closed", "شركات الشحن مش متاحة للحساب ده دلوقتي."); return; }
                if (later != null) await later();
            });
            return "✅ اتربطت " + (co == null ? kind : co.Name) + ". هتلاقيها في «شركات الشحن».";
        }

        const string Js = @"
var f=document.getElementById('kf'),m=document.getElementById('km');
f.addEventListener('submit',async function(e){e.preventDefault();var b={},btn=f.querySelector('button');f.querySelectorAll('input').forEach(function(i){b[i.name]=i.value.trim()});
btn.disabled=true;m.className='';m.textContent='⏳ بنربط وبنتأكد من المفاتيح…';
try{var r=await fetch(location.href,{method:'POST',headers:{'content-type':'application/json','X-Requested-With':'fetch'},body:JSON.stringify(b)});var j=await r.json().catch(function(){return{}});
if(r.ok){f.hidden=true;m.className='ok';m.textContent=(j.message||'✅ اتربط')+' ارجع لـ Claude وقوله «خلّصت».'}else{m.className='err';m.textContent=j.message||'مانفعش، جرّب تاني.';btn.disabled=false}}
catch(x){m.className='err';m.textContent='النت فصل، جرّب تاني.';btn.disabled=false}});";
    }
}
