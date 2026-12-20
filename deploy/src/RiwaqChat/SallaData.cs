// Salla, the second half of Salla.cs: the catalog as one data part, "where is my order?", and the three endpoints.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static partial class Salla
    {
        const int PageSize = 50, MaxPages = 60, MaxDescriptionChars = 1200;

        class Sync { public string Text, Url, Currency; public int Products; }
        static async Task<Sync> Fetch(StoreInfo s, CancellationToken ct)
        {
            var res = new Sync(); var sb = new StringBuilder(); var seen = new HashSet<string>();
            var info = default(JsonElement);   // the link and the currency only: refused for a permission, the products still come
            try { info = Prop(await Get(s.Id, "/store/info"), "data"); } catch (SallaException ex) when ((ex.Status == 401 || ex.Status == 403) && !ex.Gone) { }
            string url = (Str(info, "domain") ?? "").Trim().TrimEnd('/'); Uri u;
            res.Url = Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == "https" ? Cut(url, 300) : null; res.Currency = Cut(Str(info, "currency"), 10);
            for (int page = 1; page <= MaxPages; page++)
            {
                ct.ThrowIfCancellationRequested();
                var r = await Get(s.Id, "/products?per_page=" + PageSize + "&page=" + page);
                int fresh = 0;
                foreach (var p in Arr(r, "data"))
                {
                    string id = Str(p, "id"), st = Str(p, "status");
                    if (id == null || !seen.Add(id)) continue;
                    fresh++;
                    if (st != "hidden" && st != "deleted" && Append(sb, p)) res.Products++;
                }
                var pages = Num(Prop(r, "pagination"), "totalPages");
                if (fresh == 0 || (pages.HasValue && page >= pages.Value)) break;
            }
            var all = new StringBuilder("دي داتا المتجر على سلة. بتتحدث تلقائيًا من سلة نفسها، والكميات اللي فيها هي المتاح في المخزون.");
            if (res.Url != null) all.Append("\nموقع المتجر: ").Append(res.Url);
            all.Append("\nعدد المنتجات: ").Append(res.Products).Append("\nتكلفة الشحن بتتحسب في صفحة الدفع في المتجر: ماتقولش رقم مش مكتوب في ملفات صاحب المتجر.");
            if (sb.Length > 0) all.Append("\n\n# المنتجات").Append(sb);
            res.Text = all.Length > KnowledgeHandler.MaxItemChars ? all.ToString(0, KnowledgeHandler.MaxItemChars) : all.ToString();
            return res;
        }

        static bool Append(StringBuilder sb, JsonElement p)
        {
            string name = Plain(p, "name"); if (name == null) return false;
            sb.Append("\n\n## ").Append(name);
            var cats = Arr(p, "categories").Select(x => Plain(x, "name")).Where(x => x != null).Distinct().Take(8).ToList();
            if (cats.Count > 0) sb.Append("\nالتصنيف: ").Append(string.Join("، ", cats));
            string brand = Plain(Prop(p, "brand"), "name"); if (brand != null) sb.Append("\nالماركة: ").Append(brand);
            string sku = Plain(p, "sku"); if (sku != null) sb.Append("\nالكود: ").Append(sku);
            var opts = Arr(p, "options"); var names = new Dictionary<string, string>();
            foreach (var o in opts) foreach (var v in Arr(o, "values")) { string id = Str(v, "id"), n = Plain(v, "name"); if (id != null && n != null) names[id] = ((Plain(o, "name") ?? "") + " " + n).Trim(); }
            var rows = new List<string>(); bool hide = Bool(p, "hide_quantity");
            foreach (var v in Arr(p, "skus"))
            {
                var parts = new List<string>(); var of = Prop(v, "related_option_values");
                if (of.ValueKind == JsonValueKind.Array) foreach (var x in of.EnumerateArray()) { string n; if (names.TryGetValue(x.ToString(), out n)) parts.Add(n); }
                if (parts.Count > 0 && rows.Count < 100) rows.Add("\n- " + string.Join("، ", parts) + ": السعر " + PriceText(Money(v, "price") > 0 ? v : p) + " · " + StockText(p, Num(v, "stock_quantity"), hide));
            }
            if (rows.Count > 0) foreach (var r in rows) sb.Append(r);
            else
            {
                sb.Append("\nالسعر ").Append(PriceText(p)).Append(" · ").Append(Str(p, "status") == "out" ? "خلصان" : StockText(p, Num(p, "quantity"), hide));
                foreach (var o in opts.Take(8))
                {
                    var vs = new List<string>();
                    foreach (var v in Arr(o, "values").Take(60))
                    {
                        string n = Plain(v, "name"); if (n == null) continue; var x = Money(v, "price");
                        vs.Add(n + (x > 0 ? " (+" + EasyOrders.Money(x, Cur(v, "price")) + ")" : "") + (Bool(v, "is_out_of_stock") ? " (خلصان)" : ""));
                    }
                    if (vs.Count > 0) sb.Append("\n").Append(Plain(o, "name") ?? "اختيارات").Append(": ").Append(string.Join("، ", vs));
                }
            }
            string d = Shopify.HtmlToText(Str(p, "description")) ?? "";
            if (d.Length > MaxDescriptionChars) d = d.Substring(0, MaxDescriptionChars) + " …";
            if (d.Length > 0) sb.Append("\nالوصف: ").Append(d);
            string link = (Str(Prop(p, "urls"), "customer") ?? Str(p, "url") ?? "").Trim();
            if (link.StartsWith("https://", StringComparison.Ordinal))
            {
                sb.Append("\nاللينك: ").Append(link);
                ChatCards.Remember(link, name, Str(p, "main_image") ?? Str(p, "thumbnail") ?? Str(Arr(p, "images").FirstOrDefault(), "url"), PriceText(p, true));
            }
            return true;
        }
        // "price" is what is paid now; "regular_price" is the one before a running discount
        static string PriceText(JsonElement v, bool nowOnly = false)
        {
            decimal? price = Money(v, "price"), sale = Money(v, "sale_price"), old = Money(v, "regular_price"); string cur = Cur(v, "price");
            if (!(price > 0)) price = old;
            if (!(price > 0)) return nowOnly ? null : "مش محدد";
            decimal now = sale > 0 && sale < price ? sale.Value : price.Value, was = old > now ? old.Value : price.Value;
            return EasyOrders.Money(now, cur) + (was > now && !nowOnly ? " (بدل " + EasyOrders.Money(was, cur) + ")" : "");
        }
        static string StockText(JsonElement p, decimal? q, bool hide)
        {
            if (Bool(p, "unlimited_quantity") || q == null) return "متاح";
            return q <= 0 ? "خلصان" : hide ? "متاح" : "متاح (فاضل " + q.Value.ToString("0", CultureInfo.InvariantCulture) + ")";   // hide = the merchant hides the number on his own site
        }

        static void SetStatus(SqlConnection c, int storeId, string status)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET SallaStatus=@t, SallaSyncedAt=SYSUTCDATETIME() WHERE Id=@s AND SallaShop IS NOT NULL", "@t", Cut(status, 400), "@s", storeId)) cmd.ExecuteNonQuery();
        }
        static string Save(SqlConnection c, StoreInfo s, Sync r)
        {
            int? old = null;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.KnowledgeItems WHERE StoreId=@s AND SourceType=@t", "@s", s.Id, "@t", SourceType)) { var v = cmd.ExecuteScalar(); if (v is int) old = (int)v; }
            var err = KnowledgeHandler.CheckSize(c, s.Id, old ?? 0, r.Text) ?? Storage.CheckRoom(c, r.Text.Length);
            if (err != null) return err;
            string file = r.Url == null ? "Salla" : Cut(Regex.Replace(r.Url, "^https?://", ""), 200);
            if (old == null) KnowledgeHandler.Insert(c, s.Id, ItemTitle, SourceType, file, r.Text);
            else
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.KnowledgeItems SET Title=@ti, FileName=@f, Content=@c, UpdatedAt=SYSUTCDATETIME() WHERE Id=@id", "@ti", ItemTitle, "@f", file, "@c", r.Text, "@id", old.Value)) cmd.ExecuteNonQuery();
                Db.BumpVersion(c, s.Id);
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET SallaUrl=@u, SallaCurrency=@cu WHERE Id=@s", "@u", (object)r.Url ?? DBNull.Value, "@cu", (object)r.Currency ?? DBNull.Value, "@s", s.Id)) cmd.ExecuteNonQuery();
            SetStatus(c, s.Id, r.Products + " منتج");
            return null;
        }

        static readonly ConcurrentDictionary<int, bool> Running = new ConcurrentDictionary<int, bool>(), Pending = new ConcurrentDictionary<int, bool>();
        public static void RefreshIfOld(StoreInfo s)
        {
            if (!Connected(s) || (s.SallaSyncedAt.HasValue && DateTime.UtcNow - s.SallaSyncedAt.Value < RefreshEvery)) return;
            Started(s.Id);
        }
        static void QueueResync(int storeId, int seconds)
        {
            if (!Pending.TryAdd(storeId, true)) return;
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try { await Task.Delay(TimeSpan.FromSeconds(Test.Length > 0 ? 1 : seconds), ct); } catch { } finally { bool x; Pending.TryRemove(storeId, out x); }
                await SyncNow(storeId, ct);
            });
        }
        public static async Task SyncNow(int storeId, CancellationToken ct)
        {
            if (!Running.TryAdd(storeId, true)) return;
            try
            {
                StoreInfo s;
                using (var c = Db.Open())
                {
                    s = Db.StoreById(c, storeId);
                    if (!Connected(s)) return;
                    using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.SallaLinks WHERE StoreId=@s AND Auth IS NULL AND AuthUntil IS NULL", "@s", storeId))
                        if ((int)cmd.ExecuteScalar() > 0) return;   // the code came before the tokens: Authorized starts this again
                }
                Sync r;
                try { r = await Fetch(s, ct); }
                catch (SallaException ex) { using (var c = Db.Open()) SetStatus(c, storeId, "⚠️ " + (ex.Gone ? "" : "آخر تحديث تلقائي فشل: ") + ex.Message); return; }
                using (var c = Db.Open())
                {
                    var now = Db.StoreById(c, storeId);
                    if (!Connected(now) || now.SallaShop != s.SallaShop) return;   // unlinked, or another shop, meanwhile
                    var err = Save(c, now, r);
                    if (err != null) SetStatus(c, storeId, "⚠️ " + err);
                    EasyOrders.AddOrigin(c, storeId, r.Url);   // the chat bubble may open on the store itself
                }
                AppProducts.Forget(storeId);   // «المنتجات» reads its list again
                HostingEnvironment.QueueBackgroundWorkItem(t => PullOrders(storeId, t));   // «زبايني» (SallaOrders.cs)
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Log.Error(ex); try { using (var c = Db.Open()) SetStatus(c, storeId, "⚠️ آخر تحديث تلقائي فشل"); } catch { } }
            finally { bool x; Running.TryRemove(storeId, out x); }
        }

        // ---------- "where is my order?" ----------
        const string NoMatch = "البيانات دي مش مطابقة لأي أوردر. ماتقولش أي تفاصيل عن أي أوردر. اطلب من الزبون بلطف يتأكد من رقم الأوردر ورقم الموبايل أو الإيميل اللي طلب بيه. لو المشكلة فضلت، ماتقولش إن مالوش أوردر (ممكن يكون اتسجّل بإيد صاحب المتجر)، واعمل زي ما مكتوب في «خدمة الزباين».";
        const string Down = "مقدرناش نوصل لبيانات الأوردرات دلوقتي. اعتذر للزبون وانصحه يجرّب كمان شوية أو يكلّم المتجر.";
        static bool His(JsonElement o, string contact)
        {
            var cu = Prop(o, "customer"); var to = Prop(Prop(o, "shipping"), "receiver");
            return ShopifyAdmin.ContactMatches(contact, Str(cu, "email"), new[] { Str(cu, "mobile"), Str(to, "phone") });
        }
        public static async Task<string> LookupOrder(StoreInfo s, string ip, string orderNumber, string contact, bool countAttempt = true)
        {
            if (!Connected(s)) return "تتبع الأوردرات مش متاح في المتجر ده. انصح الزبون يكلّم المتجر مباشرة.";
            var blocked = countAttempt ? ShopifyAdmin.LookupBlocked(s.Id, ip) : null;
            if (blocked != null) return blocked;
            string num = Regex.Replace(ShopifyAdmin.ToLatinDigits(orderNumber ?? ""), @"\D", ""), want = (contact ?? "").Trim();
            if (num.Length == 0 || num.Length > 15 || want.Length < 5) return "محتاج رقم الأوردر (الرقم اللي ظهر للزبون لما طلب) ورقم الموبايل أو الإيميل اللي الطلب اتعمل بيه. اطلبهم من الزبون.";
            JsonElement o; string id; List<JsonElement> items = new List<JsonElement>(), ships = new List<JsonElement>();
            try
            {
                // the customer's number is reference_id; "id" is Salla's own
                o = Arr(await Get(s.Id, "/orders?per_page=30&reference_id=" + num), "data").FirstOrDefault(x => Str(x, "reference_id") == num);
                if (Str(o, "id") == null) o = Arr(await Get(s.Id, "/orders?per_page=30&keyword=" + num), "data").FirstOrDefault(x => Str(x, "reference_id") == num);
                id = Str(o, "id"); if (id == null) return NoMatch;
                var full = Prop(await Get(s.Id, "/orders/" + Uri.EscapeDataString(id)), "data"); if (Str(full, "reference_id") == num) o = full;
            }
            catch (SallaException ex) { return ex.Status == 404 || ex.Status == 422 ? NoMatch : Down; }
            if (!His(o, want)) return NoMatch;
            try { items = Arr(await Get(s.Id, "/orders/items?order_id=" + Uri.EscapeDataString(id)), "data"); } catch (SallaException) { }
            try { ships = Arr(await Get(s.Id, "/shipments?order_id=" + Uri.EscapeDataString(id)), "data"); } catch (SallaException) { }

            var sb = new StringBuilder("البيانات مطابقة. ده الأوردر #").Append(num);
            var at = When(o); if (at.HasValue) sb.Append(" (اتعمل يوم ").Append(at.Value.AddHours(3).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(")");
            sb.Append(":\n- الحالة: ").Append(StatusText(o));
            string pay = PayText(Str(o, "payment_method")); if (pay != null) sb.Append("\n- طريقة الدفع: ").Append(pay);
            var lines = items.Where(p => Plain(p, "name") != null).Select(p => Plain(p, "name") + (Num(p, "quantity") > 1 ? " ×" + Num(p, "quantity").Value.ToString("0", CultureInfo.InvariantCulture) : "")).Take(10).ToList();
            if (lines.Count > 0) sb.Append("\n- المنتجات: ").Append(string.Join("، ", lines));
            var am = Prop(o, "amounts"); var total = Money(am, "total"); if (total != null) sb.Append("\n- الإجمالي: ").Append(EasyOrders.Money(Math.Round(total.Value, 2), Cur(am, "total")));
            var sh = ships.LastOrDefault(x => Str(x, "type") != "return");
            string by = Str(sh, "courier_name") ?? Str(Prop(sh, "courier"), "name"), tn = Str(sh, "tracking_number") ?? Str(sh, "shipping_number"), tu = Str(sh, "tracking_link") ?? Str(sh, "tracking_url");
            if (!string.IsNullOrWhiteSpace(by)) sb.Append("\n- الشحن: ").Append(by);
            if (!string.IsNullOrWhiteSpace(tn) && tn != "0") sb.Append("\n- رقم الشحنة: ").Append(tn);
            if (tu != null && tu.StartsWith("https://", StringComparison.Ordinal)) sb.Append("\n- لينك متابعة الشحنة: ").Append(tu);
            return sb.Append("\nقول للزبون الحالة دي بكلام بسيط، ولو فيه لينك ابعته زي ما هو. ماتذكرش العنوان ولا أي حاجة مش مكتوبة هنا.").ToString();
        }
        public static async Task<List<OrderTracking.Found>> OrdersByPhone(StoreInfo s, string phone)
        {
            string d = Regex.Replace(ShopifyAdmin.ToLatinDigits(phone ?? ""), @"\D", "");
            // Salla keeps the number without the country code and the first 0 (553333333, 1229391155) and finds it only whole
            string local = Regex.Replace(d, "^00", ""); if (local.Length > 10) local = Regex.Replace(local, "^(966|971|965|974|973|968|962|964|20)", ""); local = local.TrimStart('0');
            // the orders' own search doesn't find a phone (tried live, 2026-12-19): the customer first, then their orders; else the newest orders
            var hits = new List<JsonElement>();
            if (local.Length >= 8)
                try
                {
                    var who = Arr(await Get(s.Id, "/customers?keyword=" + local), "data").Where(x => ShopifyAdmin.ContactMatches(d, null, new[] { Str(x, "mobile") })).Select(x => Str(x, "id")).Where(x => x != null).Distinct().Take(2).ToList();
                    foreach (var id in who) hits.AddRange(Arr(await Get(s.Id, "/orders?per_page=30&sort_by=created_at-desc&customer_id=" + Uri.EscapeDataString(id)), "data").Where(o => Str(Prop(o, "customer"), "id") == id || His(o, d)));
                }
                catch (SallaException ex) when (!ex.Gone && ex.Status != 429) { }   // no customers permission
            if (hits.Count == 0) hits = Arr(await Get(s.Id, "/orders?per_page=30&sort_by=created_at-desc"), "data").Where(o => His(o, d)).ToList();
            return hits.Take(5).Select(o => new OrderTracking.Found { Sys = Src, No = "#" + Str(o, "reference_id"), Status = StatusText(o), At = When(o) }).ToList();
        }
        // {"date": "2026-08-02 18:08:47.000000", "timezone": "Asia/Riyadh"}: Riyadh is +3 all year
        static DateTime? When(JsonElement o, string field = "date")
        {
            DateTime d; return DateTime.TryParse(Str(Prop(o, field), "date") ?? "", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? DateTime.SpecifyKind(d.AddHours(-3), DateTimeKind.Utc) : (DateTime?)null;
        }
        static string StatusText(JsonElement o)
        {
            var st = Prop(o, "status");
            switch (Str(st, "slug"))
            {
                case "payment_pending": return "مستني الدفع";
                case "waiting_for_payment_confirmation": return "مستني المتجر يأكد الدفع";
                case "payment_failed": return "الدفع مانجحش";
                case "under_review": return "وصل للمتجر وبيتراجع";
                case "in_progress": return "بيتجهز";
                case "shipped": return "اتشحن";
                case "delivering": return "خرج مع شركة الشحن للتوصيل";
                case "delivered": return "اتسلّم";
                case "canceled": case "cancelled": return "اتلغى";
                case "restoring": return "بيترجع";
                case "restored": return "راجع";
                default: return Plain(Prop(st, "customized"), "name") ?? Plain(st, "name") ?? "مش معروفة";   // "completed" too: the store's own word for it
            }
        }
        static string PayText(string m)
        {
            switch (m) { case null: case "": return null; case "cod": return "الدفع عند الاستلام"; case "bank": return "تحويل بنكي"; case "credit_card": case "mada": return "كارت"; default: return m.Replace('_', ' '); }
        }

        // ---------- the pages the link goes through (LinkPage.cs) ----------
        internal static void Page(HttpResponse res, int status, string tone, string title, string html) { LinkPage.Write(res, status, "salla", tone, title, html); }
        internal static string E(string s) { return HttpUtility.HtmlEncode(s ?? ""); }
    }

    // api/salla-link.ashx — the link code and the state (the owner's own store, or the admin's ?store=<number>)
    public class SallaLinkHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; res.Cache.SetCacheability(HttpCacheability.NoCache);
            try
            {
                using (var c = Db.Open())
                {
                    if (!Salla.Ready) { Salla.Page(res, 404, LinkPage.Soon, "الصفحة دي مش متاحة دلوقتي", ""); return; }
                    // the super admin has a sign-in of their own (AdminAuth, SameSite=Strict: it stays behind when a link on another site opens this page, so go once more from here)
                    bool admin = AdminAuth.Valid(ctx, c) != null;
                    if (!admin && req.QueryString["b"] != "1")
                    {
                        int n; string to = "?b=1" + (int.TryParse(req.QueryString["store"], out n) ? "&store=" + n : "");
                        Salla.Page(res, 200, LinkPage.Wait, "لحظة…", LinkPage.Button("كمّل", to, true) + "<script>location.replace('" + to + "')</script>"); return;
                    }
                    var me = admin ? null : Me.Require(ctx, c);
                    if (!admin && me == null) { Salla.Page(res, 401, LinkPage.Lock, "سجّل دخولك الأول", "<p>ادخل بحسابك على Sellybot، وهنرجّعك هنا لوحدنا تكمّل الربط.</p>" + LinkPage.Button("سجّل دخولك", "../dashboard.html?back=api/salla-link.ashx")); return; }
                    if (!admin && !Salla.For(c, me)) { Salla.Page(res, 403, LinkPage.Soon, "قريب", "<p>الربط مع سلة لسه بيتجرّب، وهيتفتح قريب.</p>" + LinkPage.Button("ارجع للوحة التحكم", "../dashboard.html")); return; }
                    var s = me;
                    if (admin)
                    {
                        int id;
                        if (!int.TryParse(req.QueryString["store"] ?? "", out id))
                        { LinkPage.Pick(res, c, req.QueryString["store"], "salla"); return; }
                        s = Db.StoreById(c, id);
                        // Sellybot's own assistant must never learn a merchant's products
                        if (s == null || s.IsAdmin || s.Slug == SiteBot.Slug) { Salla.Page(res, 404, LinkPage.Bad, "مفيش متجر بالرقم ده", LinkPage.Button("دوّر بالاسم", "?b=1")); return; }
                    }
                    string q = admin ? "store=" + s.Id : "";
                    if (Salla.Connected(s))
                    {
                        string st = s.SallaStatus ?? ""; bool pulling = st.StartsWith("⏳", StringComparison.Ordinal), warn = st.StartsWith("⚠", StringComparison.Ordinal);
                        Salla.Page(res, 200, pulling ? LinkPage.Wait : warn ? LinkPage.Bad : LinkPage.Ok, pulling ? "بنسحب المنتجات" : warn ? "مربوط، بس فيه مشكلة" : "المتجر مربوط",
                            "<p><b>" + Salla.E(s.Name) + "</b> مربوط بـ " + Salla.E(s.SallaUrl == null ? "متجر " + s.SallaShop : Regex.Replace(s.SallaUrl, "^https?://", "")) + "</p><div class=\"state\">" + Salla.E(st.TrimStart('⏳', '⚠', '\uFE0F', ' ')) + "</div>" + (pulling ? "<script>setTimeout(function(){location.reload()},6000)</script>" : "")
                            + Salla.ConfirmBox(c, s) + "<button data-a=\"sync\">اسحب المنتجات دلوقتي</button><button class=\"ghost\" data-a=\"unlink\">افصل</button><p id=\"m\" role=\"status\"></p>"
                            + "<script>document.querySelectorAll('button').forEach(function(b){b.onclick=function(){"
                            + "if(b.dataset.a==='unlink'&&!b.dataset.s){b.dataset.s=1;b.textContent='متأكد؟ دوس تاني عشان تفصل';return}"
                            + "var m=document.getElementById('m');b.disabled=true;m.textContent=b.dataset.a==='sync'?'بنسحب المنتجات…':b.dataset.a==='unlink'?'بنفصل…':'بنحفظ…';"
                            + "fetch('salla.ashx?action='+b.dataset.a+'&" + q + "',{method:'POST',headers:{'X-Requested-With':'fetch'}}).then(function(r){if(!r.ok)throw 0;location.reload()}).catch(function(){b.disabled=false;m.textContent='ماتمّش، جرّب تاني.'})}})</script>");
                        return;
                    }
                    var no = Salla.Blocked(c, s, Salla.SellsHere(c));
                    if (no != null) { Salla.Page(res, 403, LinkPage.Bad, "مش هينفع نربط دلوقتي", "<p>" + Salla.E(no) + "</p>"); return; }
                    // the page moves on by itself once the code is saved in Salla
                    Salla.Page(res, 200, LinkPage.Ask, "كود الربط", "<p>الكود ده بتاع <b>" + Salla.E(s.Name) + "</b></p>" + (string.IsNullOrEmpty(s.SallaStatus) ? "" : "<div class=\"state\">" + Salla.E(s.SallaStatus.TrimStart('⚠', '\uFE0F', ' ')) + "</div>")
                        + "<code id=\"c\">" + Salla.E(Salla.Code(c, s.Id)) + "</code><button id=\"k\">انسخ الكود</button>"
                        + "<ol><li>ركّب تطبيق Sellybot على متجرك في سلة.</li><li>افتح إعدادات التطبيق هناك، والصق الكود في خانة «كود الربط»، واحفظ.</li><li>سيب الصفحة دي مفتوحة، وهتتحدث لوحدها لما الربط يتم.</li></ol>"
                        + "<p id=\"m\" role=\"status\">الكود بيشتغل مرة واحدة ولمدة يومين. ماتدّيهوش لحد.</p>"
                        + "<script>var k=document.getElementById('k'),c=document.getElementById('c');k.onclick=function(){navigator.clipboard.writeText(c.textContent).then(function(){k.textContent='اتنسخ'},function(){getSelection().selectAllChildren(c)})};"
                        + "setInterval(function(){if(document.hidden)return;fetch('salla.ashx?action=status&" + q + "').then(function(r){return r.ok?r.json():{}}).then(function(j){if(j.connected)location.reload()}).catch(function(){})},5000)</script>");
                }
            }
            catch (Exception ex) { Log.Error(ex); Salla.Page(res, 500, LinkPage.Bad, "حصلت مشكلة", "<p>جرّب تاني بعد شوية.</p>"); }
        }
    }

    // api/salla.ashx?action=status|sync|unlink|code|confirm (&on=1|0&scope=cod|all) — the owner's own store, or &store=<number> for the admin
    public class SallaHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }
        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; string a = (req.QueryString["action"] ?? "status").ToLowerInvariant();
            try
            {
                StoreInfo s;
                using (var c = Db.Open())
                {
                    bool admin = req.QueryString["store"] != null && AdminAuth.Valid(ctx, c) != null; int id;   // an admin who is also signed in as an owner: no ?store= = the owner
                    s = !admin ? Me.Require(ctx, c) : int.TryParse(req.QueryString["store"] ?? "", out id) ? Db.StoreById(c, id) : null;
                    if (admin && (s == null || s.IsAdmin || s.Slug == SiteBot.Slug)) { Web.Error(res, 404, "not_found"); return; }
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (!admin && !Salla.For(c, s)) { Web.Error(res, 404, "not_found"); return; }
                }
                if (a == "status") { using (var c = Db.Open()) Web.Json(res, 200, Salla.Describe(c, s)); return; }
                if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                if (a == "code")   // the owner's page: the code he writes in the app's settings in Salla
                {
                    using (var c = Db.Open())
                    {
                        string no = Salla.Connected(s) ? "متجرك مربوط بالفعل." : Salla.Blocked(c, s, Salla.SellsHere(c));
                        if (no != null) Web.Error(res, 400, "blocked", no); else Web.Json(res, 200, new { code = Salla.Code(c, s.Id) });
                    }
                    return;
                }
                if (!Salla.Connected(s)) { Web.Error(res, 400, "not_linked", "متجرك مش مربوط بسلة."); return; }
                if (!Web.Allow("salla-act:" + s.Id, 20, TimeSpan.FromHours(1))) { Web.Error(res, 429, "too_many"); return; }
                if (a == "sync") await Salla.SyncNow(s.Id, CancellationToken.None);
                else if (a == "unlink") { using (var c = Db.Open()) Salla.Disconnect(c, s.Id); }
                else if (a == "confirm") { using (var c = Db.Open()) AppConfirm.Turn(c, s.Id, req.QueryString["on"] == "1", req.QueryString["scope"]); }
                else { Web.Error(res, 400, "bad_request"); return; }
                using (var c = Db.Open()) Web.Json(res, 200, Salla.Describe(c, Db.StoreById(c, s.Id)));
            }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error"); }
        }
    }

    // api/salla-webhook.ashx — the app's one Webhook URL: every store's messages, signed with the app's webhook secret
    public class SallaWebhookHandler : IHttpHandler
    {
        const int MaxBody = 2 * 1024 * 1024;
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (req.HttpMethod != "POST") { res.StatusCode = 405; return; }
            if (!Salla.Ready) { res.StatusCode = 404; return; }
            if (req.ContentLength > MaxBody) { res.StatusCode = 413; return; }
            try
            {
                byte[] body; using (var ms = new MemoryStream()) { req.InputStream.CopyTo(ms); body = ms.ToArray(); }
                if (!Salla.SignedBySalla(body, req.Headers["X-Salla-Signature"]) && !Salla.TokenOk(req.Headers["Authorization"])) { if (!string.IsNullOrEmpty(req.Headers["X-Salla-Signature"])) Salla.Refused(); res.StatusCode = 401; res.SuppressFormsAuthenticationRedirect = true; return; }
                JsonElement root;
                try { using (var d = JsonDocument.Parse(body)) root = d.RootElement.Clone(); } catch (JsonException) { res.StatusCode = 400; return; }
                using (var c = Db.Open()) Salla.Event(c, root);
                res.StatusCode = 200;
            }
            catch (Exception ex) { Log.Error(ex); res.StatusCode = 500; }
        }
    }
}
