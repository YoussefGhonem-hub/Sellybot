// «ربط Claude» (the user, 2026-12-06): the merchant's own Claude (or any AI app) sets up «متجري» and «علّم مساعدك» by itself, through the
// tools here. AiConnect.cs serves them twice: as an MCP server (/mcp, for Claude's connectors) and as a plain JSON API (/api/ai/<tool>),
// both behind the merchant's OAuth sign-in. Every «متجري» change goes through ShopOwner.Run: the dashboard's own actions, checks and writes.
// What a tool may not do: delete anything the merchant made, touch orders, the plan, payments, the password or the account.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    // a tool's refusal, in words the AI can pass on to the merchant
    public class AiToolError : Exception { public AiToolError(string message) : base(message) { } }

    public static partial class AiTools
    {
        public class Ctx { public SqlConnection C; public StoreInfo S; public int TokenId; public string Origin; }
        public class Tool
        {
            public string Name, Title, Desc; public Dictionary<string, object> Schema; public bool Write, Shop, Bot;
            public Func<Ctx, Dictionary<string, object>, Task<object>> Run;
        }

        // ---------- what Claude is told when it connects ----------
        public const string Instructions =
"Sellybot runs online stores («متجري», at <name>.sellystore.online) and a store assistant that answers the store's customers («علّم مساعدك»).\n" +
"You are connected to ONE merchant's account. Set up their store and assistant from the files and words they give you, so they never have to open the website.\n\n" +
"How to work:\n" +
"1. Call get_store first: it says what is done, what is missing (steps with must=true block sending for review) and what the store already has. Don't make duplicates: reuse what exists (list_products, sections in get_store).\n" +
"2. Read the merchant's files (Excel, PDF, menu photos, catalogue). Use their real names, prices and words only. Never invent a price, a size, a delivery time, a guarantee or what a dish/package includes; leave it out or ask.\n" +
"3. Call list_templates and pick the template that fits the business (its 'for' line). Set it with set_store, with the store's name and a short English link name.\n" +
"4. set_contact (phone/WhatsApp, address, hours, seller name+address+phone, and a Facebook or Instagram link: one of them is required), set_delivery (list_places has the governorate ids and city names).\n" +
"5. Sections with save_section, then every product with save_product (sections by id, the template's own fields from list_templates in template_fields).\n" +
"6. Pictures: a picture that has a public link -> add_image_from_url. Pictures on the merchant's device -> photo_upload_link: give the merchant the link, they drop all the photos there at once, then list_uploaded_photos and attach each one to its product (match by file name). Logo: set_look logo_image (and set_assistant chat_logo_url when it has a link).\n" +
"7. set_look: the template's choices, the top bar, the cover's title/text/button, the footer's short about text. save_page: about, shipping, returns (cooked food or perishables: say they can't be returned unless faulty, with the phone), contact, faq.\n" +
"8. The assistant: set_assistant (welcome, 4 suggested questions, instructions in the merchant's voice) and add_knowledge (everything a customer may ask: products and prices, delivery, hours, payment, policies).\n" +
"9. get_store again until no must step is left, then preview_link (show it to the merchant) and submit_for_review when they agree.\n\n" +
"Linking the merchant's accounts (when they ask, or when it helps): get_connections says what is linked, what the plan allows and how. Shopify: connect_store_platform with the store's address links it now (products); for orders and WhatsApp confirmation secure_key_page for=shopify. EasyOrders / WooCommerce: connect_store_platform gives an approve_link the merchant opens and approves. WhatsApp: connect_whatsapp with the store's number gives a code they type in WhatsApp, then connect_whatsapp again finishes it. Telegram: connect_telegram. Shipping companies: secure_key_page. The chat on their own website: set_site_chat. Ad pixels: set_ad_pixels. Messenger / Instagram are done in the dashboard only.\n" +
"Secrets (API keys, tokens, Client secrets, passwords) are never typed in the chat: give secure_key_page and let the merchant type them there. If they paste one in the chat anyway, don't use it.\n\n" +
"Write every text the customers see in the merchant's language; for Egypt that is simple Egyptian Arabic. Tell the merchant briefly what you did and what is left for them (the plan or the store's rent, the admin's approval, an approval link they still have to open).";

        // ---------- the schema helpers ----------
        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        static Dictionary<string, object> Obj(Dictionary<string, object> props, params string[] req) { var d = D("type", "object", "properties", props); if (req.Length > 0) d["required"] = req; return d; }
        static Dictionary<string, object> S(string desc) { return D("type", "string", "description", desc); }
        static Dictionary<string, object> N(string desc) { return D("type", "number", "description", desc); }
        static Dictionary<string, object> I(string desc) { return D("type", "integer", "description", desc); }
        static Dictionary<string, object> B(string desc) { return D("type", "boolean", "description", desc); }
        static Dictionary<string, object> A(object items, string desc) { return D("type", "array", "items", items, "description", desc); }
        static Dictionary<string, object> Any(string desc) { return D("type", "object", "description", desc, "additionalProperties", true); }

        // ---------- small helpers ----------
        static string Str(Dictionary<string, object> a, string k, int max = 400) { return ShopJson.Str(ShopJson.At(a, k), max); }
        static bool Has(Dictionary<string, object> a, string k) { return a != null && a.ContainsKey(k) && a[k] != null; }
        static Task<object> Done(object o) { return Task.FromResult(o); }
        static string Pair0(object v) { var l = ShopJson.List(v); return l.Count > 0 ? ShopJson.Str(l[0], 2000) : ShopJson.Str(v, 2000); }

        static Shop ShopOf(Ctx x, bool write)
        {
            if (!Shops.Visible(x.C, x.S)) throw new AiToolError("«متجري» مش مفتوح للحساب ده لسه.");
            var sh = Shops.Create(x.C, x.S, true); if (sh == null) throw new AiToolError("مقدرناش نجهّز «متجري» دلوقتي. جرّب تاني كمان شوية.");
            if (write && Billing.Locked(x.C, x.S) && !(Shops.HasService(x.C, x.S, sh) || Shops.InGrace(x.C, x.S, sh) || Shops.InFree(sh) || ShopBrands.MainOpen(x.C, x.S))) throw new AiToolError(PlanLockModule.Message);
            return sh;
        }
        static Dictionary<string, object> Act(Ctx x, Shop sh, params object[] kv)
        {
            try { return ShopOwner.Run(x.C, x.S, sh, D(kv)); }
            catch (ShopException ex) { throw new AiToolError(ex.Message); }
        }
        static Shop Fresh(Ctx x) { return Shops.ByStore(x.C, x.S.Id); }
        // the rows of a list of any kind (State gives List<Dictionary<...>> for some parts, object[] for others)
        static List<Dictionary<string, object>> Rows(object v) { var e = v as System.Collections.IEnumerable; return e == null || v is string ? new List<Dictionary<string, object>>() : e.Cast<object>().OfType<Dictionary<string, object>>().ToList(); }

        // a governorate from its id or its Arabic / English name
        static int Gov(object v)
        {
            int id = ShopJson.Int(v); if (id > 0 && ShopGeo.Get(id) != null) return id;
            var n = ShopGeo.Fold(ShopJson.Str(v, 60)); if (n.Length < 2) return 0;
            var g = ShopGeo.All.FirstOrDefault(x => ShopGeo.Fold(x.Ar) == n || ShopGeo.Fold(x.En) == n || ShopGeo.Fold("محافظة " + x.Ar) == n);
            return g == null ? 0 : g.Id;
        }

        static Dictionary<string, object> Meta(string tpl)
        {
            try { var f = HostingEnvironment.MapPath("~/shop/t/" + tpl + ".meta.json"); return f != null && File.Exists(f) ? ShopJson.Obj(File.ReadAllText(f, System.Text.Encoding.UTF8)) : new Dictionary<string, object>(); }
            catch (Exception ex) { Log.Error(ex); return new Dictionary<string, object>(); }
        }

        // ---------- the tools ----------
        public static readonly List<Tool> All = new List<Tool>();
        static void Add(string name, string title, string desc, Dictionary<string, object> schema, bool write, bool shop, bool bot, Func<Ctx, Dictionary<string, object>, Task<object>> run)
        { All.Add(new Tool { Name = name, Title = title, Desc = desc, Schema = schema, Write = write, Shop = shop, Bot = bot, Run = run }); }
        public static Tool Find(string name) { return All.FirstOrDefault(t => t.Name == name); }

        static AiTools()
        {
            Add("get_store", "The store now", "Everything about the merchant's account and store right now: names and links, plan/trial, the store's status and template, its setup steps (done / must), sections, pages, contact, delivery and the assistant's texts and knowledge. Call it first and after big changes.",
                Obj(D()), false, false, false, (x, a) => Done(GetStore(x)));

            Add("list_templates", "Store templates", "The store designs the merchant can pick, each with who it is for, its choices (set with set_look template_choices) and the extra fields its products take (save_product template_fields).",
                Obj(D()), false, true, false, (x, a) => Done(Templates(x)));

            Add("list_places", "Governorates and cities", "Egypt's governorates with their ids and city names, for set_delivery.",
                Obj(D()), false, false, false, (x, a) => Done(ShopGeo.All.Select(g => (object)D("id", g.Id, "name", g.Ar, "name_en", g.En, "cities", g.Cities)).ToList()));

            Add("set_store", "Name, link, business and template", "The store's name (as customers see it), its English name, the link name (<link>.sellystore.online: small English letters, digits and dashes), the business type and the template.",
                Obj(D("name", S("The store's name"), "name_en", S("English name, optional"), "store_link", S("Link name, e.g. akl-beity"), "business_type", D("type", "string", "enum", ShopLook.Bizzes, "description", "Business type"), "template", S("A template id from list_templates"))),
                true, true, false, (x, a) => Done(SetStore(x, a)));

            Add("set_contact", "Contact, seller and social links", "Phone, WhatsApp, email, address, opening hours (as words), the seller's legal name + address + phone (required), Facebook / Instagram / TikTok / YouTube links (Facebook or Instagram is required) and the smallest order.",
                Obj(D("phone", S("Mobile, e.g. 01012345678"), "whatsapp", S("WhatsApp number"), "email", S("Email"), "address", S("Address or area"), "hours", S("Opening hours in words"),
                    "seller_name", S("The seller's legal name"), "seller_address", S("The seller's address"), "seller_phone", S("The seller's phone"),
                    "facebook", S("Facebook page link"), "instagram", S("Instagram link or @name"), "tiktok", S("TikTok link"), "youtube", S("YouTube link"), "threads", S("Threads link or @name"),
                    "whatsapp_button", B("Show a WhatsApp button in the store (default true)"), "min_order", N("Smallest order total, 0 = none"))),
                true, true, false, (x, a) => Done(SetContact(x, a)));

            Add("set_delivery", "Delivery prices", "Delivery: one price for everywhere (flat_fee), or a base price plus a price per governorate (governorates: the ones named are added to the store's table or change their price, the others keep theirs; replace_all true = this list is the whole table), plus cities that cost something else (cities: e.g. the store's own city cheaper). Optional: free over a total, delivery days text, a note customers see. No price at all (the owner tells each customer when confirming): fee_on_confirm true.",
                Obj(D("flat_fee", N("One delivery price for every place"), "base_fee", N("With governorates: the price shown on the store's cover and for unlisted places"),
                    "governorates", A(Obj(D("governorate", S("Id or name (list_places)"), "fee", N("Price"), "closed", B("No delivery there"), "min_order", N("Smallest order there"), "days", S("Days text, e.g. 2-4")), "governorate"), "A price per governorate: added to the table, or a new price for one already there"),
                    "replace_all", B("true = the governorates list is the whole table: the ones not in it are removed. Leave it out to add or change only the ones named"),
                    "cities", A(Obj(D("governorate", S("Id or name"), "city", S("City name as in list_places"), "fee", N("Price")), "governorate", "city", "fee"), "Cities with their own price"),
                    "free_over", N("Free delivery over this total, 0 = never"), "days", S("Delivery time text, e.g. 2-4 (leave empty for restaurants that show minutes)"), "note", S("A short note customers see"),
                    "fee_on_confirm", B("true = no delivery price in the store: the store tells each customer the fee when confirming the order («بيتحدد مع التأكيد»). false = back to a price"))),
                true, true, false, (x, a) => Done(SetDelivery(x, a)));

            Add("set_look", "Design and texts", "The template's choices and the store's texts and pictures: top bar, cover title/text/button, footer about, trust badges, colour, light/dark, logo and cover pictures (image paths from add_image_from_url / list_uploaded_photos).",
                Obj(D("template_choices", Any("The template's choices by key, from list_templates (e.g. {\"h24\": true, \"eta\": 30})"), "announcement", S("The thin top bar text"),
                    "cover_title", S("Cover title"), "cover_text", S("Cover text, one sentence"), "cover_button", S("Cover button words"), "footer_about", S("Footer about text, one or two sentences"),
                    "trust", A(Obj(D("icon", D("type", "string", "enum", new[] { "check", "cash", "back", "truck", "shield", "gift", "star", "phone" }), "text", S("Short words")), "icon", "text"), "Up to 6 trust badges"),
                    "color", S("Main colour #rrggbb, empty = the template's"), "mode", D("type", "string", "enum", new[] { "auto", "light", "dark" }),
                    "logo_image", S("Image path of the logo (transparent PNG best)"), "logo_dark_image", S("Logo for dark mode"), "icon_image", S("Square icon"), "share_image", S("Picture shown when the link is shared (1200x630)"),
                    "cover_image", S("Wide cover picture for computers"), "cover_image_phone", S("Cover picture for phones"), "logo_height", I("Logo height in px, 20-90"))),
                true, true, false, (x, a) => Done(SetLook(x, a)));

            Add("save_section", "Add or change a section", "A product section (category). Without id it makes a new one; with id it changes only the fields given. Returns its id.",
                Obj(D("id", I("Section id to change"), "name", S("Name"), "description", S("One line under the name"), "image", S("Image path"), "hidden", B("Hide it"), "parent", I("Parent section id for a sub-section"))),
                true, true, false, (x, a) => Done(SaveSection(x, a)));

            Add("save_product", "Add or change a product", "A product with its price, sections, description, pictures and options. Without id it makes a new one; with id it changes only the fields given. options + variants for sizes/colours. template_fields = the template's own product fields (list_templates).",
                Obj(D("id", I("Product id to change"), "name", S("Name"), "price", N("Price"), "old_price", N("Price before discount (only a real one)"), "description", S("Description"),
                    "sections", A(D("type", "integer"), "Section ids"), "images", A(D("type", "string"), "Image paths, the first is the main one. On an existing product they are added to its pictures (8 at most)"), "only_these_images", B("With images on an existing product: every other picture comes off it. Only when the merchant asked for that"), "featured", B("Featured"), "hidden", B("Hidden from customers"),
                    "track_stock", B("Count stock (false for food made to order)"), "stock", I("Quantity, when tracking"), "unit", S("Unit, e.g. kilo"), "brand", S("Brand"), "link_name", S("English link name, optional"),
                    "options", A(Obj(D("name", S("e.g. المقاس"), "values", A(D("type", "string"), "e.g. S, M, L")), "name", "values"), "Up to 3 options"),
                    "variants", A(Obj(D("values", A(D("type", "string"), "One value per option, in order"), "price", N("Its own price"), "old_price", N("Its own old price"), "stock", I("Its stock")), "values"), "Prices/stock of some option mixes (others use the product's)"),
                    "template_fields", Any("The template's product fields by key (list_templates product_fields), e.g. {\"sh\": \"...\", \"deal\": true, \"inc\": [{\"i\": \"نص فرخة\"}]}"))),
                true, true, false, (x, a) => Done(SaveProduct(x, a)));

            Add("list_products", "The store's products", "Every product: id, name, price, sections, shown or hidden, pictures count.",
                Obj(D()), false, true, false, (x, a) => Done(ListProducts(x)));

            Add("add_image_from_url", "A picture from a link", "Downloads a picture from a public link (JPG, PNG or WebP), resizes it and keeps it as the store's own. Returns its image path, for save_product images, save_section image or set_look. With product_id it is added to that product too; with product_id and colour it takes the place of that colour's picture.",
                Obj(D("url", S("Picture link"), "alt", S("A few words about it"), "product_id", I("Add it to this product"), "colour", S("One of the product's colours, as written in its options: the picture becomes this colour's, instead of its old one")), "url"),
                true, true, false, (x, a) => AddImage(x, a));

            Add("photo_upload_link", "A page to drop photos", "A link (valid 24 hours) the merchant opens on their phone or computer to drop all their photos at once, no sign-in. Give it to them; then list_uploaded_photos.",
                Obj(D()), true, true, false, (x, a) => Done(UploadLink(x)));

            Add("list_uploaded_photos", "Photos the merchant dropped", "The photos dropped on the upload page in the last 2 days: image path and the file's name, to attach to products by name.",
                Obj(D()), false, true, false, (x, a) => Done(Uploaded(x)));

            Add("save_page", "A store page", "The text of a store page: about, shipping, returns, contact, faq, terms, privacy, or a new page with its own title. Body: short paragraphs separated by a blank line, '## ' for headings.",
                Obj(D("kind", D("type", "string", "enum", new[] { "about", "shipping", "returns", "contact", "faq", "terms", "privacy", "custom" }), "title", S("Title (needed for custom)"), "body", S("The page text"), "id", I("A custom page's id to change")), "kind", "body"),
                true, true, false, (x, a) => Done(SavePage(x, a)));

            Add("set_assistant", "The store assistant", "The assistant that answers the store's customers in the chat, WhatsApp, Messenger...: its name, welcome message, 4 suggested questions, instructions (how to talk, rules), the chat colour/title/logo and the chat link name.",
                Obj(D("assistant_name", S("Optional name, e.g. سارة; empty = speaks as the store"), "welcome", S("First message, up to 600 characters, **bold** allowed"), "suggestions", A(D("type", "string"), "Up to 4 short questions"),
                    "instructions", S("How to talk and the store's rules, in the merchant's voice. Replaces ALL of them (read the current ones in get_store first): to add one rule use add_rule, to take one out use remove_rule"),
                    "add_rule", S("One more rule for the assistant, in the merchant's words, added at the end of its instructions (the rest stays)"),
                    "remove_rule", S("A few words of a rule to take out, copied as written in get_store's assistant.instructions: the sentence that has them goes, the rest stays. With add_rule too, the new rule takes its place"), "chat_color", S("#rrggbb"), "chat_title", S("Chat window title"), "chat_logo_url", S("Logo link for the chat bubble"),
                    "chat_link", S("Chat link name: small English letters, digits, dashes (sellybot.online/?store=<name>)"))),
                true, false, true, (x, a) => SetAssistant(x, a));

            Add("add_knowledge", "Teach the assistant", "Adds a text the assistant answers from («علّم مساعدك»): products and prices, delivery, hours, payment, policies, anything customers ask. With id it replaces that text (one this connector or the merchant typed).",
                Obj(D("title", S("Title"), "text", S("The text"), "id", I("A text to replace")), "title", "text"),
                true, false, true, (x, a) => Done(AddKnowledge(x, a)));

            Add("list_knowledge", "What the assistant knows", "The assistant's texts and files: id, title, type and size.",
                Obj(D()), false, false, false, (x, a) => Done(ListKnowledge(x)));

            Add("preview_link", "A preview link", "A link (24 hours) that shows the store as customers will see it, even before it opens. Show it to the merchant.",
                Obj(D()), true, true, false, (x, a) => Done(Preview(x)));

            Add("submit_for_review", "Send for review", "Sends the store to Sellybot's review. Every must step in get_store has to be done first. Do it when the merchant agrees.",
                Obj(D()), true, true, false, (x, a) => Done(Submit(x)));

            AddLinkTools();   // the merchant's accounts: AiLinks.cs
        }

        // ---------- get_store ----------
        static object GetStore(Ctx x)
        {
            var s = x.S; var c = x.C;
            var store = D("name", s.Name, "chat_link", x.Origin + "/?store=" + s.Slug, "plan", s.PlanId.HasValue ? (object)(s.PlanName ?? "") : "free trial", "account_locked", Billing.Locked(c, s));
            if (!s.PlanId.HasValue && !s.IsAdmin) { if (Billing.TrialWaits(c, s)) store["trial_starts"] = "at the first WhatsApp / Messenger / Instagram / Telegram link"; else store["trial_ends"] = Billing.TrialEnds(c, s).ToString("yyyy-MM-dd"); }
            var bot = D("assistant_name", s.BotName ?? "", "welcome", s.Welcome ?? "", "suggestions", (s.Suggestions ?? "").Split('\n').Where(z => z.Trim().Length > 0).ToArray(), "instructions", s.Instructions ?? "", "knowledge", ListKnowledge(x));
            var r = D("account", store, "assistant", bot);
            if (Shops.Visible(c, s))
            {
                var sh = Shops.Create(c, s, true);
                if (sh != null)
                {
                    var st = ShopOwner.State(c, s, sh); var look = sh.Look(true);
                    r["store"] = D("status", st["status"], "link", st["url"], "template", ShopJson.At(look, "template"), "business_type", sh.Biz ?? "",
                        "steps", Rows(st["steps"]).Select(z => (object)D("step", z["t"], "done", z["done"], "must", z["must"])).ToList(),
                        "counts", st["counts"], "sections", Rows(st["cats"]).Select(z => (object)D("id", z["id"], "name", z["name"], "hidden", z["hidden"], "products", ShopJson.At(z, "count"))).ToList(),
                        "pages", Rows(st["pages"]).Select(z => (object)D("kind", z["kind"], "title", z["title"], "id", z["id"])).ToList(),
                        "contact", ShopJson.Sub(sh.Settings, "contact"), "social", ShopJson.Sub(sh.Settings, "social"), "seller", ShopJson.Sub(sh.Settings, "legal"), "delivery", ShopJson.Sub(sh.Settings, "ship"), "delivery_governorates", ZonesNow(x),
                        "template_choices", ShopJson.Sub(look, "opts"), "cover", ShopJson.Sub(look, "hero"), "has_logo", ShopJson.Str(ShopJson.At(look, "logo")).Length > 0);
                }
            }
            else r["store"] = D("status", "«متجري» isn't open for this account");
            return r;
        }

        // ---------- list_templates ----------
        static object Templates(Ctx x)
        {
            var sh = ShopOf(x, false); var now = ShopJson.Str(ShopJson.At(sh.Look(true), "template"));
            return ShopTemplates.Cards().Where(k => k.Id == now || ShopTemplates.IsOpen(x.C, k.Id)).Select(k =>
            {
                var m = Meta(k.Id);
                Func<object, object> fld = v => { var f = v as Dictionary<string, object>; if (f == null) return null; var o = D("key", ShopJson.At(f, "k"), "type", ShopJson.At(f, "t"), "name", ShopJson.At(f, "n"));
                    if (Has(f, "hint")) o["hint"] = f["hint"]; if (Has(f, "opts")) o["values"] = ShopJson.List(f["opts"]).Select(z => (object)Pair0(z)).ToList(); if (Has(f, "cols")) o["row_fields"] = f["cols"]; return o; };
                return (object)D("id", k.Id, "name", k.Name[0], "for", k.For, "about", ShopJson.Str(ShopJson.At(m, "about"), 1200), "no_orders", k.Catalog, "buys_from_customers", k.Buy, "current", k.Id == now,
                    "sample_store", "https://demo." + Shops.Domain + "/?t=" + k.Id,
                    "choices", ShopJson.List(ShopJson.At(m, "opts")).Select(fld).Where(z => z != null).ToList(),
                    "product_fields", ShopJson.List(ShopJson.At(m, "extras")).Select(fld).Where(z => z != null).ToList());
            }).ToList();
        }

        // ---------- set_store ----------
        static object SetStore(Ctx x, Dictionary<string, object> a)
        {
            var sh = ShopOf(x, true);
            var b = D("a", "info");
            if (Has(a, "name")) b["name"] = Str(a, "name", 80); if (Has(a, "name_en")) b["nameEn"] = Str(a, "name_en", 80);
            if (Has(a, "store_link")) b["slug"] = Str(a, "store_link", 30).ToLowerInvariant(); if (Has(a, "business_type")) b["biz"] = Str(a, "business_type", 20);
            if (b.Count > 1) { try { ShopOwner.Run(x.C, x.S, sh, b); } catch (ShopException ex) { throw new AiToolError(ex.Message); } }
            string note = null;
            if (Has(a, "template"))
            {
                var t = Str(a, "template", 20); sh = Fresh(x);
                if (ShopJson.Str(ShopJson.At(sh.Look(true), "template")) != t)
                {
                    if (!ShopTemplates.Cards().Any(k => k.Id == t)) throw new AiToolError("القالب ده مش موجود. شوف list_templates.");
                    if (!ShopTemplates.IsOpen(x.C, t)) throw new AiToolError("القالب ده لسه مش متاح للتجار.");
                    Act(x, sh, "a", "template", "t", t);
                }
            }
            sh = Fresh(x);
            return D("ok", true, "name", sh.Name, "link", sh.Url, "link_waits_for_review", !string.IsNullOrEmpty(sh.PendSlug), "template", ShopJson.At(sh.Look(true), "template"), "note", note);
        }

        // ---------- set_contact ----------
        static object SetContact(Ctx x, Dictionary<string, object> a)
        {
            var sh = ShopOf(x, true);
            var ct = D(); var so = D(); var lg = D(); var or = D();
            if (Has(a, "phone")) ct["phone"] = Str(a, "phone", 30); if (Has(a, "whatsapp")) ct["wa"] = Str(a, "whatsapp", 30); if (Has(a, "email")) ct["email"] = Str(a, "email", 100);
            if (Has(a, "address")) ct["address"] = Str(a, "address", 200); if (Has(a, "hours")) ct["hours"] = Str(a, "hours", 100); if (Has(a, "whatsapp_button")) ct["waBtn"] = ShopJson.Bool(a["whatsapp_button"], true);
            if (Has(a, "facebook")) so["fb"] = Str(a, "facebook", 200); if (Has(a, "instagram")) so["ig"] = Str(a, "instagram", 200); if (Has(a, "tiktok")) so["tt"] = Str(a, "tiktok", 200); if (Has(a, "youtube")) so["yt"] = Str(a, "youtube", 200); if (Has(a, "threads")) so["th"] = Str(a, "threads", 200);
            if (Has(a, "seller_name")) lg["seller"] = Str(a, "seller_name", 120); if (Has(a, "seller_address")) lg["address"] = Str(a, "seller_address", 200); if (Has(a, "seller_phone")) lg["phone"] = Str(a, "seller_phone", 30);
            if (Has(a, "min_order")) or["min"] = ShopJson.Dec(a["min_order"]);
            var set = D(); if (ct.Count > 0) set["contact"] = ct; if (so.Count > 0) set["social"] = so; if (lg.Count > 0) set["legal"] = lg; if (or.Count > 0) set["order"] = or;
            if (set.Count > 0) Act(x, sh, "a", "settings", "settings", set);
            sh = Fresh(x);
            var lost = new List<string>();
            if (Has(a, "facebook") && ShopJson.Str(ShopJson.At(sh.Settings, "social", "fb")).Length == 0) lost.Add("facebook: not a facebook.com link");
            if (Has(a, "instagram") && ShopJson.Str(ShopJson.At(sh.Settings, "social", "ig")).Length == 0) lost.Add("instagram: not an instagram.com link or @name");
            return D("ok", true, "contact", ShopJson.Sub(sh.Settings, "contact"), "social", ShopJson.Sub(sh.Settings, "social"), "seller", ShopJson.Sub(sh.Settings, "legal"), "not_saved", lost);
        }

        // ---------- set_delivery ----------
        static object SetDelivery(Ctx x, Dictionary<string, object> a)
        {
            var sh = ShopOf(x, true); var old = ShopJson.Sub(sh.Settings, "ship");
            var ship = new Dictionary<string, object>(old);
            if (Has(a, "free_over")) ship["freeOver"] = ShopJson.Dec(a["free_over"]); if (Has(a, "days")) ship["days"] = Str(a, "days", 30); if (Has(a, "note")) ship["note"] = new object[] { Str(a, "note", 200), "" };
            var govs = ShopJson.List(ShopJson.At(a, "governorates")).OfType<Dictionary<string, object>>().ToList();
            var bad = new List<string>();
            if (govs.Count > 0)
            {
                ship["mode"] = "zones"; ship["fee"] = Has(a, "base_fee") ? ShopJson.Dec(a["base_fee"]) : Has(a, "flat_fee") ? ShopJson.Dec(a["flat_fee"]) : ShopJson.Dec(ShopJson.At(old, "fee"));
                // the governorates named join the ones already priced (2026-12-13, the user: a merchant sent her prices on Sellybot's WhatsApp
                // one message at a time, and each call kept only its own governorates); replace_all: the list is the whole table
                var zones = new Dictionary<int, object>();
                if (!ShopJson.Bool(ShopJson.At(a, "replace_all"))) foreach (var z in Zones(x)) zones[z.Gov] = D("g", z.Gov, "f", z.Fee, "d", z.Days ?? "", "m", z.MinSub, "off", z.Off);
                foreach (var z in govs) { int g = Gov(ShopJson.At(z, "governorate")); if (g == 0) { bad.Add(ShopJson.Str(ShopJson.At(z, "governorate"), 40)); continue; }
                    zones[g] = D("g", g, "f", Has(z, "fee") ? (object)ShopJson.Dec(z["fee"]) : null, "d", ShopJson.Str(ShopJson.At(z, "days"), 30), "m", Has(z, "min_order") ? (object)ShopJson.Dec(z["min_order"]) : null, "off", ShopJson.Bool(ShopJson.At(z, "closed"))); }
                Act(x, sh, "a", "zones", "zones", zones.Values.ToList(), "ship", ship);
            }
            else if (Has(a, "flat_fee") || Has(a, "free_over") || Has(a, "days") || Has(a, "note") || Has(a, "fee_on_confirm"))
            {
                if (Has(a, "flat_fee")) { ship["mode"] = "flat"; ship["fee"] = ShopJson.Dec(a["flat_fee"]); }
                if (Has(a, "fee_on_confirm")) { if (ShopJson.Bool(a["fee_on_confirm"])) ship["mode"] = "ask"; else if (ShopJson.Str(ShopJson.At(ship, "mode")) == "ask") ship["mode"] = "flat"; }
                Act(x, sh, "a", "settings", "settings", D("ship", ship));
            }
            var cities = ShopJson.List(ShopJson.At(a, "cities")).OfType<Dictionary<string, object>>().ToList();
            if (cities.Count > 0)
            {
                sh = Fresh(x); var s2 = new Dictionary<string, object>(ShopJson.Sub(sh.Settings, "ship2")); var rate = new Dictionary<string, object>(ShopJson.Sub(s2, "srate"));
                var list = new List<object>();
                foreach (var z in cities) { int g = Gov(ShopJson.At(z, "governorate")); var cn = ShopJson.Str(ShopJson.At(z, "city"), 60); if (g == 0 || cn.Length < 2) { bad.Add(cn); continue; } list.Add(D("g", g, "c", cn, "f", ShopJson.Dec(ShopJson.At(z, "fee")))); }
                rate["on"] = true; rate["cities"] = list; if (!rate.ContainsKey("zones")) rate["zones"] = new object[0];
                s2["srate"] = rate; Act(x, sh, "a", "settings", "settings", D("ship2", s2));
            }
            Act(x, Fresh(x), "a", "seen", "k", "shipSeen");
            sh = Fresh(x);
            return D("ok", true, "delivery", ShopJson.Sub(sh.Settings, "ship"), "governorates_now", ZonesNow(x), "cities", ShopJson.At(sh.Settings, "ship2", "srate", "cities"), "unknown_places", bad);
        }
        // the store's price per governorate, as saved
        static List<ShopZone> Zones(Ctx x)
        {
            var l = new List<ShopZone>();
            using (var cmd = Db.Cmd(x.C, "SELECT Gov, Fee, Days, MinSub, Closed FROM dbo.ShopZones WHERE StoreId=@s ORDER BY Gov", "@s", x.S.Id))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) l.Add(new ShopZone { Gov = (int)r["Gov"], Fee = r["Fee"] is DBNull ? (decimal?)null : Convert.ToDecimal(r["Fee"]), Days = r["Days"] as string,
                    MinSub = r["MinSub"] is DBNull ? (decimal?)null : Convert.ToDecimal(r["MinSub"]), Off = (bool)r["Closed"] });
            return l;
        }
        // the same with the governorates' names, for the merchant to read back
        static List<object> ZonesNow(Ctx x)
        {
            return Zones(x).Select(z => { var g = ShopGeo.Get(z.Gov); return (object)D("governorate", g != null ? g.Ar : z.Gov.ToString(), "fee", z.Fee, "closed", z.Off, "days", z.Days ?? "", "min_order", z.MinSub); }).ToList();
        }

        // ---------- set_look ----------
        static object SetLook(Ctx x, Dictionary<string, object> a)
        {
            var sh = ShopOf(x, true); var L = sh.Look(true); var tpl = ShopJson.Str(ShopJson.At(L, "template"));
            Func<string, object[]> P = k => new object[] { Str(a, k, 600), "" };
            if (Has(a, "template_choices"))
            {
                var opts = new Dictionary<string, object>(ShopJson.Sub(L, "opts"));
                foreach (var kv in ShopJson.Sub(a, "template_choices")) opts[kv.Key.Contains(".") ? kv.Key : tpl + "." + kv.Key] = kv.Value;
                L["opts"] = opts;
            }
            if (Has(a, "announcement")) L["ann"] = D("on", Str(a, "announcement").Length > 0, "text", P("announcement"), "link", "");
            var hero = new Dictionary<string, object>(ShopJson.Sub(L, "hero"));
            if (Has(a, "cover_title")) hero["title"] = P("cover_title"); if (Has(a, "cover_text")) hero["text"] = P("cover_text"); if (Has(a, "cover_button")) hero["btn"] = P("cover_button");
            if (Has(a, "cover_image")) hero["img"] = Str(a, "cover_image", 160); if (Has(a, "cover_image_phone")) hero["imgM"] = Str(a, "cover_image_phone", 160);
            if (!Has(hero, "link") || ShopJson.Str(hero["link"]).Length == 0) hero["link"] = "/c/all";
            L["hero"] = hero;
            if (Has(a, "footer_about")) { var f = new Dictionary<string, object>(ShopJson.Sub(L, "footer")); f["about"] = P("footer_about"); L["footer"] = f; }
            if (Has(a, "trust")) L["trust"] = ShopJson.List(a["trust"]).OfType<Dictionary<string, object>>().Take(6).Select(t => (object)D("i", ShopJson.Str(ShopJson.At(t, "icon"), 10), "t", new object[] { ShopJson.Str(ShopJson.At(t, "text"), 60), "" })).ToArray();
            if (Has(a, "color")) L["color"] = Str(a, "color", 9); if (Has(a, "mode")) L["mode"] = Str(a, "mode", 8);
            foreach (var m in new[] { new[] { "logo_image", "logo" }, new[] { "logo_dark_image", "logoDark" }, new[] { "icon_image", "icon" }, new[] { "share_image", "share" } }) if (Has(a, m[0])) L[m[1]] = Str(a, m[0], 160);
            if (Has(a, "logo_height")) L["logoH"] = ShopJson.Int(a["logo_height"], 40);
            Act(x, sh, "a", "look", "look", L);
            var now = Fresh(x).Look(true);
            var lost = new List<string>();
            foreach (var m in new[] { new[] { "logo_image", "logo" }, new[] { "logo_dark_image", "logoDark" }, new[] { "icon_image", "icon" }, new[] { "share_image", "share" } }) if (Has(a, m[0]) && Str(a, m[0]).Length > 0 && ShopJson.Str(ShopJson.At(now, m[1])).Length == 0) lost.Add(m[0] + ": not one of this store's pictures");
            if (Has(a, "cover_image") && Str(a, "cover_image").Length > 0 && ShopJson.Str(ShopJson.At(now, "hero", "img")).Length == 0) lost.Add("cover_image: not one of this store's pictures");
            return D("ok", true, "template", ShopJson.At(now, "template"), "template_choices", ShopJson.Sub(now, "opts"), "cover", ShopJson.Sub(now, "hero"), "not_saved", lost);
        }

        // ---------- sections ----------
        static object SaveSection(Ctx x, Dictionary<string, object> a)
        {
            var sh = ShopOf(x, true); int id = ShopJson.Int(ShopJson.At(a, "id"));
            Dictionary<string, object> b;
            if (id > 0)
            {
                var st = ShopOwner.State(x.C, x.S, sh);
                var cur = Rows(st["cats"]).FirstOrDefault(z => ShopJson.Int(z["id"]) == id);
                if (cur == null) throw new AiToolError("القسم ده مش موجود.");
                b = new Dictionary<string, object>(cur);
            }
            else b = D("inMenu", true, "inHome", true);
            b["a"] = "cat-save"; b["id"] = id;
            if (Has(a, "name")) b["name"] = Str(a, "name", 80); if (Has(a, "description")) b["descr"] = Str(a, "description", 1000); if (Has(a, "image")) b["image"] = Str(a, "image", 160);
            if (Has(a, "hidden")) { bool h = ShopJson.Bool(a["hidden"]); b["hidden"] = h; if (h) { b["inMenu"] = false; b["inHome"] = false; } else { b["inMenu"] = true; b["inHome"] = true; } }
            if (Has(a, "parent")) b["parent"] = ShopJson.Int(a["parent"]); else if (!b.ContainsKey("parent")) b["parent"] = 0;
            var r = Act(x, sh, b.SelectMany(kv => new object[] { kv.Key, kv.Value }).ToArray());
            return D("ok", true, "id", r.ContainsKey("id") ? r["id"] : id);
        }

        // ---------- products ----------
        static object SaveProduct(Ctx x, Dictionary<string, object> a)
        {
            var sh = ShopOf(x, true); int id = ShopJson.Int(ShopJson.At(a, "id"));
            Dictionary<string, object> b;
            if (id > 0)
            {
                var cur = ShopOwner.ProductFor(x.C, sh, id); if (cur == null) throw new AiToolError("المنتج ده مش موجود.");
                // through JSON: ShopJson.List reads lists as the site sends them, not a List<int>. Without it every edit here took the product out of
                // its sections (2026-12-29)
                b = ShopJson.Obj(ShopJson.Write(cur)); cur = b;
                b["images"] = ShopJson.List(cur["images"]).Select(z => z is Dictionary<string, object> ? ShopJson.At((Dictionary<string, object>)z, "path") : z).ToArray();
            }
            else b = D("track", false, "out", "show", "status", "active", "stock", 0, "images", new object[0]);
            b["a"] = "prod-save"; b["id"] = id;
            if (Has(a, "name")) b["name"] = Str(a, "name", 150); if (Has(a, "price")) b["price"] = ShopJson.Dec(a["price"]); if (Has(a, "old_price")) b["old"] = ShopJson.Dec(a["old_price"]);
            if (Has(a, "description")) b["descr"] = Str(a, "description", 8000); if (Has(a, "unit")) b["unit"] = Str(a, "unit", 20); if (Has(a, "brand")) b["brand"] = Str(a, "brand", 60);
            if (Has(a, "link_name")) b["slug"] = Str(a, "link_name", 80).ToLowerInvariant();
            if (Has(a, "featured")) b["feat"] = ShopJson.Bool(a["featured"]); if (Has(a, "hidden")) b["status"] = ShopJson.Bool(a["hidden"]) ? "hidden" : "active";
            if (Has(a, "track_stock")) b["track"] = ShopJson.Bool(a["track_stock"]); if (Has(a, "stock")) { b["stock"] = ShopJson.Int(a["stock"]); if (!Has(a, "track_stock")) b["track"] = true; }
            if (Has(a, "sections")) { var cs = ShopJson.List(a["sections"]).Select(z => (object)ShopJson.Int(z)).Where(z => (int)z > 0).ToArray(); b["cats"] = cs; b["main"] = cs.Length > 0 ? cs[0] : 0; }
            if (Has(a, "images")) b["images"] = ShopJson.List(a["images"]).Select(z => (object)ShopJson.Str(z, 160)).Where(z => ((string)z).Length > 0).Take(Shops.MaxImages).ToArray();
            bool only = id > 0 && Has(a, "images") && ShopJson.Bool(ShopJson.At(a, "only_these_images"));
            if (id > 0 && Has(a, "images")) PicturesFit(x, sh, id, ShopJson.List(b["images"]).Select(z => ShopJson.Str(z, 160)).Distinct().ToList(), only);
            if (Has(a, "template_fields")) { var ex = new Dictionary<string, object>(ShopJson.Sub(b, "extra")); foreach (var kv in ShopJson.Sub(a, "template_fields")) ex[kv.Key] = kv.Value; b["extra"] = ex; }
            if (Has(a, "options"))
            {
                var opts = ShopJson.List(a["options"]).OfType<Dictionary<string, object>>().Take(3).Select(o => new { n = ShopJson.Str(ShopJson.At(o, "name"), 30), v = ShopJson.List(ShopJson.At(o, "values")).Select(z => ShopJson.Str(z, 40)).Where(z => z.Length > 0).Distinct().Take(40).ToList() }).Where(o => o.n.Length > 0 && o.v.Count > 0).ToList();
                b["options"] = opts.Select(o => (object)D("n", new object[] { o.n, "" }, "v", o.v.Select(z => (object)new object[] { z, "", "" }).ToArray())).ToArray();
                var given = ShopJson.List(ShopJson.At(a, "variants")).OfType<Dictionary<string, object>>().ToList();
                var combos = new List<List<string>> { new List<string>() };
                foreach (var o in opts) combos = combos.SelectMany(cmb => o.v.Select(v => cmb.Concat(new[] { v }).ToList())).ToList();
                bool track = ShopJson.Bool(b["track"]);
                b["vars"] = opts.Count == 0 ? new object[0] : combos.Take(100).Select(cmb =>
                {
                    var g = given.FirstOrDefault(z => ShopJson.List(ShopJson.At(z, "values")).Select(v => ShopJson.Str(v, 40)).SequenceEqual(cmb));
                    var v2 = D("o", cmb.Cast<object>().ToArray(), "active", true, "stock", g != null && Has(g, "stock") ? ShopJson.Int(g["stock"]) : (track ? ShopJson.Int(ShopJson.At(b, "stock")) : 0));
                    if (g != null && Has(g, "price")) v2["price"] = ShopJson.Dec(g["price"]); if (g != null && Has(g, "old_price")) v2["old"] = ShopJson.Dec(g["old_price"]);
                    return (object)v2;
                }).ToArray();
            }
            var r = Act(x, sh, b.SelectMany(kv => new object[] { kv.Key, kv.Value }).ToArray());
            int nid = ShopJson.Int(ShopJson.At(r, "id"));
            var p = ShopJson.Sub(r, "product");
            if (only) TakeOff(x, sh, id, ShopJson.List(b["images"]).Select(z => ShopJson.Str(z, 160)).ToList());
            var now = ShopCache.Get(x.C, Fresh(x)); ShopProd np; if (!now.ById.TryGetValue(nid, out np)) return D("ok", true, "id", nid, "link", ShopJson.At(p, "url"));
            var res = D("ok", true, "id", nid, "link", ShopJson.At(p, "url"), "sections", np.Cats, "pictures", np.Pics.Count); Colours(np, res);
            return res;
        }

        static object ListProducts(Ctx x)
        {
            var sh = ShopOf(x, false); var d = ShopCache.Get(x.C, sh);
            return d.Products.Select(p => (object)D("id", p.Id, "name", p.Name, "price", p.Price, "old_price", p.OldPrice, "sections", p.Cats, "hidden", p.Status != "active", "pictures", p.Pics.Count, "link", sh.Url + "/p/" + p.Slug)).ToList();
        }

        // ---------- pictures ----------
        // ---------- a product's pictures ----------
        // A list of pictures for a product it already has pictures on: they are added to them. More than the product takes = nothing is saved
        // (8 + 2 = 10 was, 2026-12-29); a path that isn't this store's = nothing either, or «only these» would leave the product with none.
        static void PicturesFit(Ctx x, Shop sh, int id, List<string> paths, bool only)
        {
            ShopProd p; if (!ShopCache.Get(x.C, sh).ById.TryGetValue(id, out p)) return;
            foreach (var path in paths)
                using (var cmd = Db.Cmd(x.C, "SELECT COUNT(*) FROM dbo.ShopImages WHERE StoreId=@s AND Path=@p AND (ProductId IS NULL OR ProductId=@i)", "@s", x.S.Id, "@p", path, "@i", id))
                    if ((int)cmd.ExecuteScalar() == 0) throw new AiToolError("الصورة دي مش من صور المتجر، أو على منتج تاني: " + path + ". مفيش حاجة اتغيّرت.");
            if (only) { if (paths.Count == 0) throw new AiToolError("only_these_images محتاجة الصور اللي هتفضل في images."); return; }
            int all = p.Pics.Select(z => z.Path).Union(paths).Count();
            if (all > Shops.MaxImages) throw new AiToolError("المنتج عليه " + p.Pics.Count + " صور، وأقصى عدد " + Shops.MaxImages + ". مفيش حاجة اتغيّرت. لو الصورة الجديدة بدل صورة لون: ابعتها مع colour وهي تاخد مكان صورة اللون ده بس. ولو التاجر عايز الصور دي بس وباقي الصور تتشال: only_these_images=true.");
        }

        // the product keeps only these pictures. The others stay in the store's pictures (an old order may show one), off the product
        static void TakeOff(Ctx x, Shop sh, int id, List<string> keep)
        {
            var k = keep.Select((z, i) => new KeyValuePair<string, object>("@k" + i, z)).ToList(); string names = string.Join(",", k.Select(z => z.Key));
            var args = new object[] { "@s", x.S.Id, "@i", id }.Concat(k.SelectMany(z => new[] { z.Key, z.Value })).ToArray();
            using (var cmd = Db.Cmd(x.C, "UPDATE dbo.ShopVariants SET Image=NULL WHERE StoreId=@s AND ProductId=@i AND Image NOT IN (" + names + "); UPDATE dbo.ShopImages SET ProductId=NULL, Used=0 WHERE StoreId=@s AND ProductId=@i AND Path NOT IN (" + names + ")", args)) cmd.ExecuteNonQuery();
            Shops.Bump(x.C, x.S.Id);
        }

        // the one colour (or shape...) of the product that he means
        static string ColourIn(Ctx x, Shop sh, int id, string colour)
        {
            ShopProd p; if (!ShopCache.Get(x.C, sh).ById.TryGetValue(id, out p)) throw new AiToolError("المنتج ده مش موجود.");
            var all = p.Vars.SelectMany(v => v.Vals).Distinct().ToList();
            var hit = all.Where(v => ChatPhotos.Norm(v) == ChatPhotos.Norm(colour)).ToList(); if (hit.Count != 1) hit = all.Where(v => ChatPhotos.Same(v, colour)).ToList();
            if (hit.Count == 1) return hit[0];
            throw new AiToolError(all.Count == 0 ? "المنتج ده مالوش ألوان: ابعت الصورة من غير colour." : "«" + colour + "» مش لون واحد من ألوان المنتج ده. اختياراته: " + string.Join("، ", all.Take(40)) + ".");
        }

        // «استبدل» (2026-12-29): a picture takes the place of that colour's picture, and the other colours keep theirs. Before, new pictures could only
        // be added, so a product with its 8 colours had to lose some of them first
        static Dictionary<string, object> PutOn(Ctx x, int id, string colour, string path)
        {
            var p = ShopCache.Get(x.C, Fresh(x)).ById[id]; int s = x.S.Id;
            var mine = p.Vars.Where(v => v.Vals.Contains(colour)).ToList();
            var old = mine.Select(v => v.Image).Where(i => !string.IsNullOrEmpty(i) && i != path && !p.Vars.Any(v => v.Image == i && !v.Vals.Contains(colour))).Distinct().ToList();
            if (p.Pics.All(i => i.Path != path) && p.Pics.Count(i => !old.Contains(i.Path)) >= Shops.MaxImages) throw new AiToolError("المنتج عليه " + p.Pics.Count + " صور (أقصى عدد " + Shops.MaxImages + ") واللون ده مالوش صورة قديمة تتشال مكانها. اسأل التاجر يشيل أنهي صورة. مفيش حاجة اتغيّرت.");
            using (var tx = x.C.BeginTransaction())
            {
                int sort = -1;
                foreach (var o in old)
                    using (var cmd = Db.Cmd(x.C, "UPDATE dbo.ShopImages SET ProductId=NULL, Used=0 OUTPUT DELETED.Sort WHERE StoreId=@s AND ProductId=@i AND Path=@p", "@s", s, "@i", id, "@p", o)) { cmd.Transaction = tx; var v = cmd.ExecuteScalar(); if (v != null && (sort < 0 || (int)v < sort)) sort = (int)v; }
                using (var cmd = Db.Cmd(x.C, @"UPDATE dbo.ShopImages SET Used=1, Sort=CASE WHEN @so>=0 THEN @so WHEN ProductId=@i THEN Sort ELSE (SELECT ISNULL(MAX(Sort),-1)+1 FROM dbo.ShopImages WHERE StoreId=@s AND ProductId=@i) END, ProductId=@i
                    WHERE StoreId=@s AND Path=@p AND (ProductId IS NULL OR ProductId=@i)", "@s", s, "@i", id, "@p", path, "@so", sort)) { cmd.Transaction = tx; if (cmd.ExecuteNonQuery() == 0) throw new AiToolError("الصورة دي على منتج تاني. مفيش حاجة اتغيّرت."); }
                foreach (var v in mine) using (var cmd = Db.Cmd(x.C, "UPDATE dbo.ShopVariants SET Image=@p WHERE StoreId=@s AND Id=@v", "@s", s, "@p", path, "@v", v.Id)) { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                tx.Commit();
            }
            Shops.Bump(x.C, s);
            p = ShopCache.Get(x.C, Fresh(x)).ById[id];
            var r = D("ok", true, "image", path, "product_id", id, "colour", colour, "replaced_old_picture", old.Count > 0, "pictures", p.Pics.Count); Colours(p, r);
            return r;
        }

        // which colours have their own picture: what the store's assistant sends when a customer asks for pictures
        static void Colours(ShopProd p, Dictionary<string, object> r)
        {
            for (int i = 0; i < p.Options.Count; i++)
            {
                var of = p.Vars.Where(v => v.Active && v.Vals.Length > i).ToList(); var have = of.Where(v => !string.IsNullOrEmpty(v.Image)).ToList();
                if (!p.Options[i].Ar.Contains("لون") && !p.Options[i].Ar.Contains("ألوان") && (have.Count == 0 || have.Select(v => v.Vals[i]).Distinct().Count() < 2)) continue;
                var yes = have.Select(v => v.Vals[i]).Distinct().ToList();
                r["colours_with_picture"] = yes; r["colours_without_picture"] = of.Select(v => v.Vals[i]).Distinct().Where(v => !yes.Contains(v)).ToList();
                return;
            }
        }

        static async Task<object> AddImage(Ctx x, Dictionary<string, object> a)
        {
            var sh = ShopOf(x, true); int pid = ShopJson.Int(ShopJson.At(a, "product_id"));
            if (pid > 0 && ShopOwner.ProductFor(x.C, sh, pid) == null) throw new AiToolError("المنتج ده مش موجود.");
            string colour = pid > 0 && Str(a, "colour", 40).Length > 0 ? ColourIn(x, sh, pid, Str(a, "colour", 40)) : null;
            if (!Web.Allow("ai-img:" + x.S.Id, 300, TimeSpan.FromHours(1))) throw new AiToolError("صور كتير في ساعة. استنى شوية.");
            var got = await ShopFetch.Get(Str(a, "url", 2000));
            if (got.Bytes == null) throw new AiToolError("مقدرناش ننزّل الصورة: " + (got.Why ?? "اللينك مش شغال"));
            ShopFetch.Pic pic; try { pic = ShopFetch.Make(got.Bytes); } catch (ShopException ex) { throw new AiToolError(ex.Message); }
            if (pic == null) throw new AiToolError("ده مش ملف صورة (JPG أو PNG أو WebP).");
            Dictionary<string, object> r; try { r = ShopFetch.Keep(x.C, x.S.Id, pid > 0 && colour == null ? (int?)pid : null, pic, Str(a, "alt", 160)); } catch (ShopException ex) { throw new AiToolError(ex.Message); }
            if (colour != null) return PutOn(x, pid, colour, (string)r["path"]);
            if (pid > 0) Shops.Bump(x.C, x.S.Id);
            return D("ok", true, "image", r["path"], "url", r["url"], "width", r["w"], "height", r["h"]);
        }

        static object UploadLink(Ctx x)
        {
            ShopOf(x, true);
            var t = AiConnect.NewToken("sbup_");
            using (var cmd = Db.Cmd(x.C, "INSERT INTO dbo.AiUploads(Hash, StoreId, TokenId, ExpiresAt) VALUES(@h, @s, @t, DATEADD(HOUR, 24, SYSUTCDATETIME()))", "@h", AiConnect.Hash(t), "@s", x.S.Id, "@t", x.TokenId)) cmd.ExecuteNonQuery();
            return D("ok", true, "link", x.Origin + "/oauth/photos?t=" + t, "valid_hours", 24, "tell_the_merchant", "افتح اللينك ده من موبايلك أو الكمبيوتر وارمي فيه صور منتجاتك كلها مرة واحدة. خلّي اسم كل صورة اسم المنتج لو تقدر.");
        }
        static object Uploaded(Ctx x)
        {
            var l = new List<object>();
            using (var cmd = Db.Cmd(x.C, "SELECT TOP 300 p.Path, p.FileName, p.At FROM dbo.AiPhotos p WHERE p.StoreId=@s AND p.At > DATEADD(DAY, -2, SYSUTCDATETIME()) ORDER BY p.Id", "@s", x.S.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) l.Add(D("image", (string)r[0], "file_name", r[1] as string ?? "", "url", ShopImages.Url((string)r[0])));
            return l;
        }

        // ---------- pages ----------
        static object SavePage(Ctx x, Dictionary<string, object> a)
        {
            var sh = ShopOf(x, true); var kind = Str(a, "kind", 12); var body = Str(a, "body", 20000);
            var st = ShopOwner.State(x.C, x.S, sh); var pages = Rows(st["pages"]).ToList();
            Dictionary<string, object> p = null;
            if (kind == "custom") { int id = ShopJson.Int(ShopJson.At(a, "id")); if (id > 0) { p = pages.FirstOrDefault(z => ShopJson.Int(z["id"]) == id); if (p == null) throw new AiToolError("الصفحة دي مش موجودة."); } }
            else { p = pages.FirstOrDefault(z => ShopJson.Str(z["kind"]) == kind); if (p == null) throw new AiToolError("الصفحة دي مش موجودة في المتجر."); }
            var title = Has(a, "title") ? Str(a, "title", 100) : p != null ? ShopJson.Str(p["title"], 100) : "";
            if (title.Length < 2) throw new AiToolError("اكتب عنوان الصفحة.");
            var r = Act(x, sh, "a", "page-save", "id", p == null ? 0 : ShopJson.Int(p["id"]), "title", title, "titleEn", p == null ? "" : ShopJson.At(p, "titleEn"), "body", body, "bodyEn", p == null ? "" : ShopJson.At(p, "bodyEn"),
                "hidden", false, "inMenu", p != null && ShopJson.Bool(ShopJson.At(p, "inMenu")), "inFooter", true);
            if (kind == "returns") Act(x, Fresh(x), "a", "seen", "k", "returnsSeen");
            return D("ok", true, "id", r.ContainsKey("id") ? r["id"] : (object)ShopJson.Int(ShopJson.At(p, "id")));
        }

        // ---------- the assistant ----------
        static async Task<object> SetAssistant(Ctx x, Dictionary<string, object> a)
        {
            var s = x.S; var c = x.C;
            if (Billing.Locked(c, s)) throw new AiToolError(PlanLockModule.Message);
            var sets = new List<string>(); var ps = new List<object>(); var lost = new List<string>();
            if (Has(a, "assistant_name")) { sets.Add("BotName=@bot"); ps.Add("@bot"); ps.Add(Str(a, "assistant_name", 50)); }
            if (Has(a, "welcome")) { sets.Add("Welcome=@w"); ps.Add("@w"); var v = Str(a, "welcome", 600); ps.Add(v.Length == 0 ? null : v); }
            string ins = Has(a, "instructions") ? ShopJson.Str(a["instructions"], 20000) : null;
            // remove_rule: the sentence that has these words goes, the rest stays (2026-12-25, Lavin: «شيل محتاجه الريب ولا القطيفه» got
            // «مش قادر أشيل قاعدة واحدة، الأداة بتستبدل التعليمات كلها»)
            string drop = Has(a, "remove_rule") ? Regex.Replace(Str(a, "remove_rule", 300), @"\s+", " ").Trim() : "", removed = null;
            if (drop.Length > 0)
            {
                string cur = ins;
                if (cur == null) using (var q = Db.Cmd(c, "SELECT Instructions FROM dbo.Stores WHERE Id=@id", "@id", s.Id)) cur = q.ExecuteScalar() as string;
                var left = DropRule(cur ?? "", drop, out removed);
                if (removed == null) lost.Add("remove_rule: no rule has the words «" + drop + "»; copy a few words exactly as they are in get_store's assistant.instructions");
                else ins = left;
            }
            // add_rule: one more line at the end, the merchant's other instructions kept (2026-12-18: «بلاش الوكيل يكرر الكلام» to سيلّي saved nothing)
            string rule = Has(a, "add_rule") ? Regex.Replace(Str(a, "add_rule", 1000), @"\s+", " ").Trim() : "";
            if (rule.Length > 0)
            {
                // read them fresh: x.S was loaded when the turn began, so a rule saved since (two messages close together,
                // store 273 on 2026-12-22 lost «200 شخص بدأوا الكورس») was written over by the next one
                string cur = ins;
                if (cur == null) using (var q = Db.Cmd(c, "SELECT Instructions FROM dbo.Stores WHERE Id=@id", "@id", s.Id)) cur = q.ExecuteScalar() as string;
                cur = cur ?? "";
                if (cur.IndexOf(rule, StringComparison.Ordinal) < 0)
                {
                    string next = cur.TrimEnd() + (cur.Trim().Length > 0 ? "\n" : "") + "- " + rule;
                    if (next.Length > 20000) lost.Add("add_rule: the instructions are full (20000 characters)");
                    else ins = next;
                }
            }
            if (ins != null) { sets.Add("Instructions=@i"); ps.Add("@i"); ps.Add(ins.Length == 0 ? null : ins); }
            if (Has(a, "suggestions")) { var raw = string.Join("\n", ShopJson.List(a["suggestions"]).Select(z => ShopJson.Str(z, 120))); var l = Claude.CleanSuggestions(raw); sets.Add("Suggestions=@sg"); ps.Add("@sg"); ps.Add(l.Count == 0 ? null : string.Join("\n", l)); }
            if (Has(a, "chat_title")) { sets.Add("ChatTitle=@t"); ps.Add("@t"); var v = Str(a, "chat_title", 80); ps.Add(v.Length == 0 ? null : v); }
            if (Has(a, "chat_color"))
            {
                var v = Str(a, "chat_color", 9).ToLowerInvariant();
                if (!Regex.IsMatch(v, "^#[0-9a-f]{6}$")) lost.Add("chat_color: use #rrggbb");
                else if (v != (s.BrandColor ?? "").ToLowerInvariant() && !PlanGate.FreeColors.Contains(v) && !PlanGate.Allows(c, s, "styles")) lost.Add("chat_color: this plan has only the ready colours");
                else { sets.Add("BrandColor=@col"); ps.Add("@col"); ps.Add(v); }
            }
            if (sets.Count > 0)
            {
                ps.Add("@id"); ps.Add(s.Id);
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET " + string.Join(", ", sets) + ", DataVersion=DataVersion+1 WHERE Id=@id", ps.ToArray())) cmd.ExecuteNonQuery();
                ChatLook.Forget(s.Slug);
            }
            if (Has(a, "chat_link"))
            {
                try { SlugChange.Change(c, s, Str(a, "chat_link", 40).ToLowerInvariant()); }
                catch (SlugChange.Refused ex) { lost.Add("chat_link: " + ex.Message); }
            }
            if (Has(a, "chat_logo_url") && Str(a, "chat_logo_url").Length > 0)
            {
                if (!PlanGate.Allows(c, s, "styles")) lost.Add("chat_logo_url: the plan has no special chat looks");
                else
                {
                    var got = await ShopFetch.Get(Str(a, "chat_logo_url", 2000));
                    ShopFetch.Pic pic = null; try { if (got.Bytes != null) pic = ShopFetch.Make(got.Bytes); } catch (ShopException) { }
                    var data = pic == null ? null : (pic.Small ?? pic.Big);
                    if (data == null || data.Length > 300 * 1024) lost.Add("chat_logo_url: " + (got.Why ?? "not a usable picture"));
                    else
                    {
                        int ver = (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds(); var me = Db.StoreById(c, s.Id); if (ver <= me.LogoVer) ver = me.LogoVer + 1;
                        using (var cmd = Db.Cmd(c, @"UPDATE dbo.StoreLogos SET ContentType=@t, Data=@d, UpdatedAt=SYSUTCDATETIME() WHERE StoreId=@s;
                            IF @@ROWCOUNT = 0 INSERT INTO dbo.StoreLogos(StoreId, ContentType, Data) VALUES(@s, @t, @d);
                            UPDATE dbo.Stores SET LogoVer=@v, BubbleStyle='logo' WHERE Id=@s;", "@s", s.Id, "@t", pic.Ext == "webp" ? "image/webp" : "image/jpeg", "@d", data, "@v", ver)) cmd.ExecuteNonQuery();
                        LogoHandler.Forget(me.Slug); ChatLook.Forget(me.Slug);
                    }
                }
            }
            var now = Db.StoreById(c, s.Id);
            var back = D("ok", true, "chat_link", x.Origin + "/?store=" + now.Slug, "welcome", now.Welcome ?? "", "suggestions", (now.Suggestions ?? "").Split('\n').Where(z => z.Trim().Length > 0).ToArray(), "not_saved", lost);
            if (removed != null) back["removed"] = removed;
            if (drop.Length > 0 || rule.Length > 0) back["instructions_now"] = now.Instructions ?? "";
            return back;
        }

        // the instructions without the sentence(s) that have these words: a line of one sentence goes whole, a longer one loses only that sentence.
        // removed = what went (null = nothing matched). Matching forgives hamza, ta marbuta, alef maqsura, tatweel, diacritics and spaces.
        internal static string DropRule(string text, string words, out string removed)
        {
            removed = null;
            string want = RuleNorm(words); if (want.Length < 3) return text;
            var gone = new List<string>(); var keep = new List<string>();
            foreach (var line in (text ?? "").Replace("\r", "").Split('\n'))
            {
                if (!RuleNorm(line).Contains(want)) { keep.Add(line); continue; }
                var parts = Regex.Split(line, @"(?<=[.!؟?])\s+").Where(z => z.Trim().Length > 0).ToList();
                var rest = parts.Where(z => !RuleNorm(z).Contains(want)).ToList();
                if (parts.Count < 2 || rest.Count == 0) { gone.Add(line.Trim()); continue; }   // the words run across sentences, or it is all one
                gone.AddRange(parts.Where(z => RuleNorm(z).Contains(want)).Select(z => z.Trim()));
                var kept = string.Join(" ", rest);
                if (line.TrimStart().StartsWith("-") && !kept.TrimStart().StartsWith("-")) kept = "- " + kept.TrimStart();   // still a rule of the list
                keep.Add(kept);
            }
            if (gone.Count == 0) return text;
            removed = string.Join("\n", gone);
            return string.Join("\n", keep).Trim();
        }
        static string RuleNorm(string s)
        {
            s = Regex.Replace(s ?? "", "[\u064B-\u0652\u0640]", "");
            s = s.Replace("أ", "ا").Replace("إ", "ا").Replace("آ", "ا").Replace("ة", "ه").Replace("ى", "ي").Replace("«", "").Replace("»", "").Replace("\"", "");
            return Regex.Replace(s, @"\s+", " ").Trim().ToLowerInvariant();
        }

        static object AddKnowledge(Ctx x, Dictionary<string, object> a)
        {
            if (Billing.Locked(x.C, x.S)) throw new AiToolError(PlanLockModule.Message);
            var title = Str(a, "title", 200); var text = ShopJson.Str(ShopJson.At(a, "text"), KnowledgeHandler.MaxItemChars);
            if (title.Length == 0 || text.Length == 0) throw new AiToolError("اكتب عنوان ومحتوى.");
            int id = ShopJson.Int(ShopJson.At(a, "id"));
            if (id > 0)
            {
                string type; using (var cmd = Db.Cmd(x.C, "SELECT SourceType FROM dbo.KnowledgeItems WHERE Id=@i AND StoreId=@s", "@i", id, "@s", x.S.Id)) type = cmd.ExecuteScalar() as string;
                if (type == null) throw new AiToolError("النص ده مش موجود.");
                if (type != "text") throw new AiToolError("ده ملف مرفوع، مش نص. ضيف نص جديد بدل ما تغيّره.");
            }
            var err = KnowledgeHandler.CheckSize(x.C, x.S.Id, id, text); if (err != null) throw new AiToolError(err);
            var room = Storage.CheckRoom(x.C, text.Length); if (room != null) throw new AiToolError(room);
            if (id > 0)
            {
                using (var cmd = Db.Cmd(x.C, "UPDATE dbo.KnowledgeItems SET Title=@t, Content=@c, UpdatedAt=SYSUTCDATETIME() WHERE Id=@i AND StoreId=@s", "@t", title, "@c", text, "@i", id, "@s", x.S.Id)) cmd.ExecuteNonQuery();
                Db.BumpVersion(x.C, x.S.Id);
            }
            else id = KnowledgeHandler.Insert(x.C, x.S.Id, title, "text", null, text);
            return D("ok", true, "id", id, "chars", text.Length);
        }

        static List<object> ListKnowledge(Ctx x)
        {
            var l = new List<object>();
            using (var cmd = Db.Cmd(x.C, "SELECT Id, Title, SourceType, LEN(Content) FROM dbo.KnowledgeItems WHERE StoreId=@s ORDER BY Id", "@s", x.S.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) l.Add(D("id", (int)r[0], "title", (string)r[1], "type", (string)r[2], "chars", r[3] is int ? (int)r[3] : Convert.ToInt32(r[3])));
            return l;
        }

        // ---------- preview and review ----------
        static object Preview(Ctx x)
        {
            var sh = ShopOf(x, false); var r = Act(x, sh, "a", "preview", "share", true);
            return D("ok", true, "preview", r["url"], "valid_hours", 24, "link_after_opening", r["live"]);
        }
        static object Submit(Ctx x)
        {
            var sh = ShopOf(x, true); var r = Act(x, sh, "a", "submit");
            var st = ShopJson.Sub(r, "state");
            return D("ok", true, "status", ShopJson.At(st, "status"), "next", "Sellybot's team reviews the store, then it opens at " + sh.Url + ". The merchant still links WhatsApp by QR and pays the store's rent or a plan.");
        }
    }
}
