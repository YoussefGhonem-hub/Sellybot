// «أكتر من متجر للتاجر من نفس الحساب»: a merchant with a second brand opens another Sellybot store from their account («متجر جديد»). It's a
// whole store of its own (its bot, knowledge, plan, rented store and rent) linked to the first one by Stores.ParentId = the main store.
// Login doesn't change: OwnerEmail stays UNIQUE and only the main store has the merchant's email and password; a linked store gets an
// address that can't receive mail and a password nobody can type, so the only way in is the switcher: a new rc_auth for the other store,
// given only after the server checked from both ends (the target's ParentId is my main store, and mine is that same main store or I am it).
// One plan for the account (the user, 2026-12-28: «مساعدين، والتاجر بيدفع باقة واحدة»): a linked store has no trial or plan of its own.
// Loading it (Db.OneStore / AllStores) lays the main store's plan, trial and balance over it (Ride), so every check reads the main
// store's, and the balance counts the whole group's replies (Db.PlanUsage, Billing.TrialUsed / TopupUnits). Each store keeps its own
// data, assistant and channels. Plans, upgrades and extra messages are asked from the main store only; WhatsApp numbers and the
// store rent stay per store (230 each: Shops.InPlan and RentGift never count the main store's plan for it). At most Max stores in a
// group, main included. Its «متجري» follows the main store (MainOpen, 2026-12-28), and one rent request can pay for any of the
// group's stores (RentList / RentStores). The admin sees the groups (admin.html and the
// SellyStore page) and turns «متجر جديد» on (AppSettings BrandsOn, off by default). Off = nobody can open a new one; groups already made
// keep switching.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;

namespace RiwaqChat
{
    public static class ShopBrands
    {
        public const int Max = 5;
        public const string Mark = "linked$";   // PasswordHash of a linked store: never "pbkdf2$...", so no password ever matches it

        public static bool On(SqlConnection c) { return Billing.Get(c, "BrandsOn") == "1"; }

        // Db.ReadStore: the column is made by Schema at the first connection; a database without it yet reads as "not linked"
        public static int? Parent(IDataRecord r) { try { var v = r["ParentId"]; return v is int ? (int?)v : null; } catch (IndexOutOfRangeException) { return null; } }

        // the group's main store: a linked store's parent while it exists, else the store itself
        public static StoreInfo Main(SqlConnection c, StoreInfo s)
        {
            if (s == null || !s.ParentId.HasValue) return s;
            var p = Db.StoreById(c, s.ParentId.Value);
            return p != null && !p.ParentId.HasValue ? p : s;
        }

        // both ends: the two stores name the same main store, and that main store isn't linked to another
        public static bool Linked(SqlConnection c, StoreInfo me, StoreInfo to)
        {
            if (me == null || to == null || me.Id == to.Id) return false;
            var a = Main(c, me); var b = Main(c, to);
            if (a == null || b == null || a.Id != b.Id || a.ParentId.HasValue) return false;
            return (me.Id == a.Id || me.ParentId == a.Id) && (to.Id == a.Id || to.ParentId == a.Id);
        }

        static List<Dictionary<string, object>> Group(SqlConnection c, StoreInfo main, int current)
        {
            var l = new List<Dictionary<string, object>>();
            // one plan for the account (Ride): every store shows the main store's
            string plan = main.PlanId.HasValue ? main.PlanName ?? "" : ""; bool ended = main.PlanId.HasValue && Billing.Expired(main);
            using (var cmd = Db.Cmd(c, "SELECT Id, Slug, Name, Status, CreatedAt FROM dbo.Stores WHERE Id=@m OR ParentId=@m ORDER BY CASE WHEN Id=@m THEN 0 ELSE 1 END, Id", "@m", main.Id))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    l.Add(new Dictionary<string, object> { { "id", (int)r["Id"] }, { "slug", (string)r["Slug"] }, { "name", (string)r["Name"] }, { "main", (int)r["Id"] == main.Id }, { "current", (int)r["Id"] == current },
                        { "plan", plan }, { "planEnded", ended }, { "status", (string)r["Status"] }, { "created", ((DateTime)r["CreatedAt"]).ToString("o") } });
                }
            return l;
        }

        public static Dictionary<string, object> Json(SqlConnection c, StoreInfo me)
        {
            var main = Main(c, me); var g = Group(c, main, me.Id);
            return new Dictionary<string, object> { { "on", On(c) }, { "max", Max }, { "list", g }, { "canAdd", On(c) && g.Count < Max }, { "linked", me.Id != main.Id },
                { "mainLocked", Billing.Locked(c, main) } };   // the account's plan or trial is over: the assistant is off in every store
        }

        // a new store in my group. Two presses at once can't pass the limit (the main store's row is locked while counting)
        public static int Create(SqlConnection c, HttpContext ctx, StoreInfo me, Dictionary<string, object> b)
        {
            string name = (Web.Str(b, "name", 100) ?? "").Trim(), slug = (Web.Str(b, "slug", 40) ?? "").ToLowerInvariant();
            if (name.Length < 2) throw new ShopException("name", "اكتب اسم المتجر الجديد.");
            if (!Web.SlugRx.IsMatch(slug)) throw new ShopException("slug", "معرّف المتجر لازم يكون حروف إنجليزي صغيرة وأرقام وشرطة (-)، من 3 لـ 30 حرف.");
            if (Web.Reserved(slug)) throw new ShopException("slug", "المعرّف ده محجوز، اختار غيره.");
            if (Db.StoreBySlug(c, slug) != null) throw new ShopException("slug", "المعرّف ده مستخدم، اختار غيره.");
            var main = Main(c, me); int id;
            using (var tx = c.BeginTransaction(IsolationLevel.Serializable))
            {
                Func<string, object[], object> one = (q, a) => { using (var cmd = Db.Cmd(c, q, a)) { cmd.Transaction = tx; return cmd.ExecuteScalar(); } };
                one("SELECT Id FROM dbo.Stores WITH (UPDLOCK, HOLDLOCK) WHERE Id=@m", new object[] { "@m", main.Id });
                if (Convert.ToInt32(one("SELECT COUNT(*) FROM dbo.Stores WITH (UPDLOCK, HOLDLOCK) WHERE Id=@m OR ParentId=@m", new object[] { "@m", main.Id })) >= Max)
                    throw new ShopException("max", "عندك " + Max + " متاجر، ده الحد. كلّمنا لو محتاج أكتر.");
                id = Convert.ToInt32(one(@"INSERT INTO dbo.Stores (Slug, Name, OwnerEmail, PasswordHash, IsAdmin, MonthlyTokenLimit, Welcome, BotName, OwnerPhone, ParentId)
                    OUTPUT INSERTED.Id VALUES (@slug, @name, @email, @hash, 0, 0, @welcome, N'', @phone, @main)", new object[] {
                    "@slug", slug, "@name", name, "@email", slug + "." + Shops.Token(4) + "@linked.invalid", "@hash", Mark + Shops.Token(16), "@phone", main.OwnerPhone, "@main", main.Id,
                    "@welcome", "أهلاً بيك في **" + name + "**! 👋\nعندك أي سؤال؟ اسألني وأنا أساعدك على طول." }));
                tx.Commit();
            }
            return id;
        }

        // «متجري» of a second store that never had a plan of its own follows the main store (the user, 2026-12-28: «ضيف متجر خاص بالخرده
        // لنفس الحساب»): while the main store's trial or plan runs, the owner builds it and sends it for review like the first one. Its
        // assistant still needs its own plan (Billing.Locked stays true for it), and customers see it once the admin opens it (its free
        // days, then its rent).
        public static bool MainOpen(SqlConnection c, StoreInfo s)
        {
            if (s == null || !s.ParentId.HasValue || (s.PlanId.HasValue && s.Payer == null)) return false;
            var m = s.Payer ?? Main(c, s); return m != null && m.Id != s.Id && !Billing.Locked(c, m);
        }

        // ---------- the free days (ShopRent.OpenFree / FreeMore) ----------
        // the main store's free days, while they run: a second store opened for the first time gets at least them
        public static DateTime? MainFreeUntil(SqlConnection c, StoreInfo s)
        {
            if (s == null || !s.ParentId.HasValue) return null;
            var sh = Shops.ByStore(c, s.ParentId.Value); return Shops.InFree(sh) ? sh.FreeUntil : null;
        }
        // the admin gave the main store more free days: its second stores still in their own free days go on with it. Returns their ids.
        public static List<int> FreeWithMain(SqlConnection c, int mainId, DateTime end)
        {
            var l = new List<int>();
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.Shops SET FreeUntil=@e, RemindAt=NULL OUTPUT INSERTED.StoreId
                WHERE FreeUntil > SYSUTCDATETIME() AND FreeUntil < @e AND StoreId IN (SELECT Id FROM dbo.Stores WHERE ParentId=@s)", "@e", end, "@s", mainId))
            using (var r = cmd.ExecuteReader()) while (r.Read()) l.Add((int)r[0]);
            return l;
        }

        // ---------- one plan for the account ----------
        // A linked store, just loaded: the main store's plan, trial and balance in its place (its own Stores row keeps none of them).
        public static void Ride(SqlConnection c, StoreInfo s)
        {
            if (s == null || !s.ParentId.HasValue || s.Payer != null) return;
            var m = Db.StoreById(c, s.ParentId.Value);
            if (m != null && !m.ParentId.HasValue) Take(s, m);
        }
        public static void RideAll(List<StoreInfo> list)
        {
            var byId = new Dictionary<int, StoreInfo>();
            foreach (var s in list) byId[s.Id] = s;
            foreach (var s in list)
            {
                StoreInfo m;
                if (s.ParentId.HasValue && byId.TryGetValue(s.ParentId.Value, out m) && !m.ParentId.HasValue) Take(s, m);
            }
        }
        static void Take(StoreInfo s, StoreInfo m)
        {
            s.Payer = m;
            s.PlanId = m.PlanId; s.PlanName = m.PlanName; s.PlanEndsAt = m.PlanEndsAt;
            s.NextPlanId = m.NextPlanId; s.NextPlanName = m.NextPlanName; s.NextDays = m.NextDays;
            s.PoolFrom = m.PoolFrom; s.MonthlyTokenLimit = m.MonthlyTokenLimit;
            s.TrialAt = m.TrialAt; s.TrialEndsAt = m.TrialEndsAt; s.TrialClockAt = m.TrialClockAt;
        }
        // ---------- which store each channel answers for ----------
        // (the user, 2026-12-28: «ازاي بنخليه يعرف المساعد دا للجزاره ودا للخرده؟ لازم نظبط دا في ال ui»). A Page, an Instagram account and a
        // WhatsApp number each answer for one store, with that store's data (MetaLinks / Stores.WaNumber), so the Messenger and WhatsApp
        // pages show every store of the group with what it has linked, and which one is open now. Empty for a store alone.
        public static List<Dictionary<string, object>> Channels(SqlConnection c, StoreInfo me)
        {
            var l = new List<Dictionary<string, object>>();
            if (me == null) return l;
            var main = Main(c, me); if (main == null) return l;
            bool asks = false;
            using (var cmd = Db.Cmd(c, "SELECT CASE WHEN OBJECT_ID('dbo.MetaRequests') IS NULL THEN 0 ELSE 1 END")) asks = (int)cmd.ExecuteScalar() == 1;
            using (var cmd = Db.Cmd(c, @"SELECT s.Id, s.Name, s.WaNumber,
    (SELECT TOP 1 m.Name FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Channel = 'fb') AS Fb,
    (SELECT TOP 1 m.Name FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Channel = 'ig') AS Ig, " +
    (asks ? "(SELECT TOP 1 q.Status FROM dbo.MetaRequests q WHERE q.StoreId = s.Id)" : "CAST(NULL AS NVARCHAR(12))") + @" AS Ask
  FROM dbo.Stores s WHERE s.Id = @m OR s.ParentId = @m ORDER BY CASE WHEN s.Id = @m THEN 0 ELSE 1 END, s.Id", "@m", main.Id))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    l.Add(new Dictionary<string, object> { { "id", (int)r["Id"] }, { "name", (string)r["Name"] }, { "current", (int)r["Id"] == me.Id }, { "main", (int)r["Id"] == main.Id },
                        { "wa", r["WaNumber"] as string ?? "" }, { "fb", r["Fb"] as string ?? "" }, { "ig", r["Ig"] as string ?? "" },
                        { "asked", (r["Ask"] as string) == "pending" } });
            return l.Count > 1 ? l : new List<Dictionary<string, object>>();
        }
        // «ضيفنا على صفحتك»: the Page link another store of the group already sent (one Page answers for one store), or null
        public static string PageAskedBy(SqlConnection c, StoreInfo me, string pageUrl)
        {
            if (me == null || string.IsNullOrEmpty(pageUrl)) return null;
            var main = Main(c, me); if (main == null) return null;
            using (var cmd = Db.Cmd(c, @"SELECT TOP 1 s.Name FROM dbo.MetaRequests q JOIN dbo.Stores s ON s.Id = q.StoreId
  WHERE q.PageUrl = @p AND q.StoreId <> @me AND (s.Id = @m OR s.ParentId = @m)", "@p", pageUrl, "@me", me.Id, "@m", main.Id))
                return cmd.ExecuteScalar() as string;
        }
        // the Page or account is linked to another store of the same merchant: its name, or null
        public static string LinkedInGroup(SqlConnection c, int storeId, int otherStoreId)
        {
            using (var cmd = Db.Cmd(c, @"SELECT TOP 1 o.Name FROM dbo.Stores me JOIN dbo.Stores o ON o.Id = @o
  WHERE me.Id = @s AND ISNULL(me.ParentId, me.Id) = ISNULL(o.ParentId, o.Id)", "@s", storeId, "@o", otherStoreId))
                return cmd.ExecuteScalar() as string;
        }

        // the store that pays: the main one for a linked store
        public static int PayerId(StoreInfo s) { return s.Payer != null ? s.Payer.Id : s.ParentId ?? s.Id; }
        // «اشترك / زوّد الرصيد» from a linked store: refused, it's the main store's (null = this store may ask)
        public static string PlanAskFromMain(StoreInfo s)
        {
            if (s == null || !s.ParentId.HasValue) return null;
            var name = s.Payer != null && !string.IsNullOrEmpty(s.Payer.Name) ? "«" + s.Payer.Name + "»" : "الأساسي";
            return "المتجر ده ماشي على باقة متجرك " + name + "، والرصيد واحد للمتجرين. الاشتراك والتجديد وزيادة الرصيد من المتجر " + name +
                   ": غيّر للمتجر ده من قايمة حسابك فوق.";
        }

        // ---------- «إيجار المتجر» for more than one of my stores ----------
        // (the user, 2026-12-28: «الايجار للمتجرين يبقى 460ج، وممكن يعمل ايجار لمتجر واحد ومايدفعش للمتجر التاني، فيختار المتجر اللي
        // هيدفع فيه»). One request, one transfer: PlanRequests.ShopIds lists the stores (",12,15,") when it's more than the request's own
        // store, and the approval adds a month to each, every store its own payment row (ShopRent.Add). The amount = the rent × the stores.

        // every store in my group that has «متجري», and whether its rent can go in a request now; empty when I have one store only
        public static List<Dictionary<string, object>> RentList(SqlConnection c, StoreInfo me)
        {
            var l = new List<Dictionary<string, object>>(); var main = Main(c, me); if (main == null) return l;
            var ids = new List<int>();
            using (var cmd = Db.Cmd(c, "SELECT s.Id FROM dbo.Stores s JOIN dbo.Shops h ON h.StoreId = s.Id WHERE s.Id=@m OR s.ParentId=@m ORDER BY CASE WHEN s.Id=@m THEN 0 ELSE 1 END, s.Id", "@m", main.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
            if (ids.Count < 2) return l;
            foreach (var id in ids)
            {
                var s = id == me.Id ? me : Db.StoreById(c, id); var sh = s == null ? null : Shops.ByStore(c, id);
                if (s == null || sh == null || s.IsAdmin) continue;
                bool inPlan = Shops.InPlan(c, s), pending = ShopRent.Pending(c, id); var until = Shops.Until(c, s, sh);
                l.Add(new Dictionary<string, object> { { "id", id }, { "name", sh.Name ?? s.Name ?? "" }, { "current", id == me.Id }, { "inPlan", inPlan }, { "pending", pending },
                    { "on", Shops.HasService(c, s, sh) }, { "until", until.HasValue ? until.Value.ToString("o") : "" }, { "status", sh.Status ?? "" },
                    { "can", !inPlan && !pending && Shops.Visible(c, s) } });
            }
            return l;
        }

        // the stores a rent request pays for: the ones ticked (b.stores), each once, only mine and only ones that can pay now. No list = my
        // store alone, as before. Throws the reason it can't.
        public static List<StoreInfo> RentStores(SqlConnection c, StoreInfo me, Dictionary<string, object> b)
        {
            object raw; var want = new List<int>();
            if (b != null && b.TryGetValue("stores", out raw) && raw is System.Collections.IEnumerable && !(raw is string))
                foreach (var v in (System.Collections.IEnumerable)raw)
                {
                    int id; if (v == null || !int.TryParse(Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture), out id)) throw new ShopException("bad_stores", "اختار المتاجر تاني.");
                    if (!want.Contains(id)) want.Add(id);
                }
            if (want.Count == 0) return new List<StoreInfo> { me };
            if (want.Count > Max) throw new ShopException("bad_stores", "اختار " + Max + " متاجر بالكتير.");
            var l = new List<StoreInfo>();
            foreach (var id in want)
            {
                var s = id == me.Id ? me : Db.StoreById(c, id);
                if (s == null || (s.Id != me.Id && !Linked(c, me, s))) throw new ShopException("not_linked", "المتجر ده مش من متاجرك.");
                var sh = Shops.ByStore(c, s.Id); string n = "«" + (sh != null ? sh.Name : s.Name) + "»";
                if (s.IsAdmin || !Shops.Visible(c, s)) throw new ShopException("not_open", "«متجري» مش مفتوح لـ " + n + ".");
                if (sh == null && s.Id != me.Id) throw new ShopException("no_shop", n + " لسه مالوش متجر على «متجري».");
                if (Shops.InPlan(c, s)) throw new ShopException("in_plan", n + " جوه باقته، مش محتاج إيجار لوحده.");
                if (ShopRent.Pending(c, s.Id)) throw new ShopException("has_pending", "إيجار " + n + " في طلب لسه بيتراجع. استنى الرد عليه.");
                l.Add(s);
            }
            // the request's own store first: the one signed in when it's ticked
            return l.OrderBy(x => x.Id == me.Id ? 0 : 1).ToList();
        }
        public static string RentKey(List<StoreInfo> l) { return l.Count < 2 ? null : "," + string.Join(",", l.Select(x => x.Id)) + ","; }
        public static List<int> RentIds(string key, int storeId)
        {
            var l = new List<int>(); int id;
            foreach (var p in (key ?? "").Split(',')) if (int.TryParse(p, out id) && !l.Contains(id)) l.Add(id);
            if (!l.Contains(storeId)) l.Insert(0, storeId);
            return l.OrderBy(x => x == storeId ? 0 : 1).ToList();
        }
        // a column added later, read as null on a row from before it (SELECT *)
        public static string Col(IDataRecord r, string name) { try { return r[name] as string; } catch (IndexOutOfRangeException) { return null; } }
        // the stores' names, «أ» و«ب»
        public static string Names(SqlConnection c, List<int> ids)
        {
            var n = ids.Select(id => { var sh = Shops.ByStore(c, id); var s = sh == null ? Db.StoreById(c, id) : null; return "«" + (sh != null ? sh.Name : s != null ? s.Name : "#" + id) + "»"; }).ToList();
            return n.Count < 2 ? string.Join("", n) : string.Join("، ", n.Take(n.Count - 1)) + " و" + n[n.Count - 1];
        }

        public const string Schema = @"
IF COL_LENGTH('dbo.Stores', 'ParentId') IS NULL ALTER TABLE dbo.Stores ADD ParentId INT NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Stores_Parent') EXEC sp_executesql N'CREATE INDEX IX_Stores_Parent ON dbo.Stores(ParentId) WHERE ParentId IS NOT NULL';
IF COL_LENGTH('dbo.PlanRequests', 'ShopIds') IS NULL ALTER TABLE dbo.PlanRequests ADD ShopIds NVARCHAR(200) NULL;";
    }

    // api/brands.ashx  owner: GET = my group; POST {a:"new", name, slug} | {a:"switch", id}
    //                  admin (?admin=1): GET = the switch and every group; POST {on}
    public class ShopBrandsHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }

        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    if (req.HttpMethod != "GET" && (req.HttpMethod != "POST" || !Web.CsrfOk(req))) { Web.Error(res, 400, "bad_request"); return; }
                    var b = req.HttpMethod == "POST" ? Web.Body(req, 3000) : null;
                    if (req.QueryString["admin"] == "1") { Admin(c, ctx, b); return; }
                    var me = Me.Require(ctx, c);
                    if (me == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (b != null)
                    {
                        var a = Web.Str(b, "a", 20);
                        if (!Web.Allow("brands:" + Web.Ip(req), 60, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "محاولات كتير، استنى شوية."); return; }
                        if (a == "new")
                        {
                            if (!ShopBrands.On(c)) { Web.Error(res, 403, "off", "فتح متجر تاني مش متاح لسه."); return; }
                            if (!Web.Allow("brands-new:" + ShopBrands.Main(c, me).Id, 20, TimeSpan.FromDays(1))) { Web.Error(res, 429, "rate_limited", "عملت متاجر كتير النهارده، جرّب بكرة."); return; }
                            int id = ShopBrands.Create(c, ctx, me, b);
                            Web.SignIn(ctx, id);   // straight into the new store: it was made in this group just now
                            // the phone app says which device it is: its long sign-in moves along, so it opens this store next time (StoreApp.cs)
                            bool moved = StoreApp.MoveDevice(c, Web.Str(b, "device", 100), me, id);
                            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "id", id }, { "device", moved } }); return;
                        }
                        if (a == "switch")
                        {
                            var id = Web.Int(b, "id"); var to = id.HasValue ? Db.StoreById(c, id.Value) : null;
                            if (!ShopBrands.Linked(c, me, to)) { Web.Error(res, 403, "not_linked", "المتجر ده مش من متاجرك."); return; }
                            Web.SignIn(ctx, to.Id);
                            bool moved = StoreApp.MoveDevice(c, Web.Str(b, "device", 100), me, to.Id);
                            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "id", to.Id }, { "device", moved } }); return;
                        }
                        Web.Error(res, 404, "unknown_action"); return;
                    }
                    Web.Json(res, 200, ShopBrands.Json(c, me));
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (ShopException ex) { Web.Error(res, 400, ex.Code, ex.Message); }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601) { Web.Error(res, 409, "taken", "المعرّف ده مستخدم، اختار غيره."); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        static void Admin(SqlConnection c, HttpContext ctx, Dictionary<string, object> b)
        {
            var res = ctx.Response; var adminId = AdminAuth.Valid(ctx, c); bool ok = false;
            ok = adminId.HasValue;
            if (!ok) { Web.Error(res, 401, "not_logged_in"); return; }
            if (b != null) Billing.Set(c, "BrandsOn", ShopJson.Bool(ShopJson.At(b, "on")) ? "1" : "0");
            // (2026-12-13, the user: every list 10 a page) the groups grow with the stores: ?page=&q= on every call (the POST too), 10 groups a
            // page; q = a name, link or e-mail of any store in the group. «all» = every group, «total» = the ones found.
            var req = ctx.Request; int page; if (!int.TryParse(req.QueryString["page"], out page)) page = 1;
            string qs = (req.QueryString["q"] ?? "").Trim(); if (qs.Length > 80) qs = qs.Substring(0, 80); string q = qs.ToLowerInvariant();
            var groups = new Dictionary<int, List<Dictionary<string, object>>>(); var mails = new Dictionary<int, string>();
            using (var cmd = Db.Cmd(c, @"SELECT s.Id, s.Slug, s.Name, s.OwnerEmail, s.ParentId, s.PlanName, s.PlanId FROM dbo.Stores s
                WHERE s.ParentId IS NOT NULL OR EXISTS (SELECT 1 FROM dbo.Stores k WHERE k.ParentId = s.Id) ORDER BY s.Id"))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    int key = r["ParentId"] is int ? (int)r["ParentId"] : (int)r["Id"];
                    if (!groups.ContainsKey(key)) groups[key] = new List<Dictionary<string, object>>();
                    mails[(int)r["Id"]] = r["OwnerEmail"] as string ?? "";
                    groups[key].Add(new Dictionary<string, object> { { "id", (int)r["Id"] }, { "slug", (string)r["Slug"] }, { "name", (string)r["Name"] }, { "main", !(r["ParentId"] is int) },
                        { "email", r["ParentId"] is int ? "" : (string)r["OwnerEmail"] }, { "plan", r["PlanId"] is int ? r["PlanName"] as string ?? "" : "" } });
                }
            Func<List<Dictionary<string, object>>, bool> hit = g => q.Length == 0 || g.Any(x => string.Join(" ", x["name"], x["slug"], mails[(int)x["id"]]).ToLowerInvariant().Contains(q));
            var found = groups.OrderByDescending(kv => kv.Key).Where(kv => hit(kv.Value)).ToList();
            int pages = Math.Max(1, (found.Count + 9) / 10); page = Math.Max(1, Math.Min(page, pages));
            Web.Json(res, 200, new Dictionary<string, object> { { "on", ShopBrands.On(c) }, { "max", ShopBrands.Max },
                { "groups", found.Skip((page - 1) * 10).Take(10).Select(kv => new Dictionary<string, object> { { "main", kv.Key }, { "stores", kv.Value.OrderBy(x => (bool)x["main"] ? 0 : 1).ToList() } }).ToList() },
                { "page", page }, { "pages", pages }, { "total", found.Count }, { "all", groups.Count }, { "q", qs }, { "perPage", 10 } });
        }
    }
}
