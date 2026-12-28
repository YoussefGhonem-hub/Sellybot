// «🎁 هدية الأبلكيشن» (the user, 2026-12-02): an owner who signs in to Sellybot's phone app (iPhone or Android) gets a discount
// code of their own: one per owner (their main store; a second store shares it), used once, on a plan request in «باقتي».
// The code is a PlanCoupons row (StoreId = the owner's main store, Source 'app', MaxUses 1), so pricing, «used» and «a rejected
// request gives it back» are the coupons' own rules (PlanCoupons.Check). A plan «من غير خصومات» («الاقتصادية») takes this code
// and no other coupon (SuperAdmin.cs plan request; the user, 2026-12-05).
//
// Where the owner sees it: a WhatsApp message from Sellybot's own number when it's made, and a one-line bar at the top of the
// dashboard on the website (me.appGift) until a request uses it. An owner already on a paid plan is told the code is for the new
// month: a renewal, which they can ask for today and which starts after the current end (the user, 2026-12-07; the dashboard too). NEVER inside the phone app: a code for paying outside the app
// is what Apple 3.1.1 and Google Play's Payments policy forbid there (../../../../mobile-app/app/lib/core/sales.dart); talking to
// owners outside the app (WhatsApp, the website) is allowed. So no StoreEvents either (the app's 🔔 reads them).
//
// «Signed in from the app» = a signed-in request with the app's X-Sb-App header (MerchantReach.Detect, via "app"). A header can
// be faked, so the worst case is one owner getting their one discount without the app (the user chose this level, 2026-12-02).
//
// The admin (admin.html «🏷️ كوبونات الخصم» → «🎁 كود هدية الأبلكيشن»): on/off, the amount (100 by default) and how many days a
// code lasts (0 = no end). A change counts for the codes made after it; a code already sent keeps the amount its owner was told.
// The plan request card says the code is the app's gift (PlanRequests.CouponApp / CouponAppAt).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Web;

namespace RiwaqChat
{
    public static class AppGift
    {
        public const string Source = "app";
        const string Site = "https://sellybot.online/";

        // ---------- the settings (AppSettings, Billing.Get) ----------
        public static bool On(SqlConnection c) { return (Billing.Get(c, "AppGiftOn") ?? "1").Trim() != "0"; }
        public static decimal Amount(SqlConnection c) { var v = Billing.Dec(Billing.Get(c, "AppGiftEgp"), 100); return v >= 1 && v <= 100000 ? Math.Round(v, 2) : 100; }
        public static int Days(SqlConnection c) { int v; return int.TryParse(Billing.Get(c, "AppGiftDays") ?? "", out v) && v > 0 && v <= 3650 ? v : 0; }

        // the owner's main store (a second store's ParentId), or the store itself
        public static int Root(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT ISNULL(ParentId, Id) FROM dbo.Stores WHERE Id=@s", "@s", storeId)) { var v = cmd.ExecuteScalar(); return v is int ? (int)v : storeId; }
        }

        static PlanCoupons.Coupon Mine(SqlConnection c, int root)
        {
            using (var cmd = Db.Cmd(c, PlanCoupons.SelectAll + " WHERE k.StoreId=@r AND k.Source=@src", "@r", root, "@src", Source))
            using (var r = cmd.ExecuteReader()) return r.Read() ? PlanCoupons.ReadRow(r) : null;
        }

        // stores whose owner already has their code: their next app requests ask nothing
        static readonly ConcurrentDictionary<int, bool> Done = new ConcurrentDictionary<int, bool>();

        // ---------- making it: a signed-in request from the phone app (MerchantReach.Touch / Login). Never throws. ----------
        public static void Give(SqlConnection c, int storeId, MerchantReach.Where w)
        {
            try
            {
                if (w == null || w.Via != "app" || Done.ContainsKey(storeId) || !On(c)) return;
                int root = Root(c, storeId);
                var main = Db.StoreById(c, root);
                if (main == null || main.IsAdmin || main.Slug == SiteBot.Slug || Mine(c, root) != null) { Mark(storeId, root); return; }
                decimal amount = Amount(c); int days = Days(c);
                DateTime? until = days > 0 ? DateTime.UtcNow.AddDays(days) : (DateTime?)null;
                string info = ((w.Platform ?? "") + " " + (w.Ver ?? "")).Trim(); if (info.Length == 0) info = "app"; if (info.Length > 60) info = info.Substring(0, 60);
                string code = null;
                for (int i = 0; i < 6 && code == null; i++)
                {
                    var tryCode = PlanCoupons.NewCode();
                    try
                    {
                        using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.PlanCoupons(Code, AmountEgp, MaxUses, OncePerStore, Until, Note, StoreId, Source, SourceInfo)
                                                     VALUES(@c, @a, 1, 1, @u, @n, @s, @src, @i)",
                            "@c", tryCode, "@a", amount, "@u", until.HasValue ? (object)until.Value : DBNull.Value, "@n", "🎁 هدية الأبلكيشن",
                            "@s", root, "@src", Source, "@i", info))
                            cmd.ExecuteNonQuery();
                        code = tryCode;
                    }
                    catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
                    {
                        if (Mine(c, root) != null) { Mark(storeId, root); return; }   // another request of this owner made it a moment ago
                    }                                                                 // else the same code by chance: another one
                }
                if (code == null) return;
                Mark(storeId, root);
                Tell(c, main, code, amount, until);
            }
            catch (Exception ex) { Log.Error(ex); }   // never lose the owner's request over this
        }

        static void Mark(int storeId, int root)
        {
            if (Done.Count > 50000) Done.Clear();
            Done[storeId] = true; Done[root] = true;
        }

        // the WhatsApp message from Sellybot's own number (MerchantReach.ToMerchant: not after «وقف», not without a number)
        static void Tell(SqlConnection c, StoreInfo s, string code, decimal amount, DateTime? until)
        {
            var fixedPlans = Billing.Plans(c, false).Where(p => p.NoDiscounts && !p.NoAppGift).Select(p => "«" + p.Name + "»").ToList();
            var noPlans = Billing.Plans(c, false).Where(p => p.NoAppGift).Select(p => "«" + p.Name + "»").ToList();   // «عرض الشهرين» (the user, 2026-12-28)
            var t = new StringBuilder();
            t.Append("🎁 *هدية الأبلكيشن يا ").Append(s.Name).Append("!*\n");
            t.Append("شكرًا إنك بتستخدم أبلكيشن Sellybot على موبايلك 🙏\n\n");
            if (Billing.Running(s))
            {
                // already on a paid plan (the user, 2026-12-07): the code is for the next period, a renewal that starts after the
                // current end (Billing.ChangeFor "renew"), which the owner can ask for today («🔁 جدّد قبل ميعادها»)
                var cur = Billing.Plan(c, s.PlanId.Value);
                string next = cur != null && cur.DurationDays > 31 ? "المدة الجديدة" : "الشهر الجديد";
                t.Append("ده كود خصم *").Append(Crm.Money(amount, "ج.م")).Append("* ليك انت بس:\n");
                t.Append("*").Append(code).Append("*\n\n");
                t.Append("انت مشترك دلوقتي في باقة «").Append(s.PlanName).Append("» لحد يوم ").Append(PlanTell.Day(s.PlanEndsAt))
                 .Append("، فالكود ده هيبقى على ").Append(next).Append(" وتقدر تستخدمه:\n");
                if (cur != null && cur.OncePerStore)
                    // «عرض الشهرين» is never renewed: the code waits for the plan they pick after it
                    t.Append("العرض ده مابيتجددش، فاختار الباقة اللي بعده من «باقتي» على الموقع واكتب الكود في الطلب، والخصم بينزل من المبلغ على طول.\n")
                     .Append("• تقدر تطلبها من دلوقتي، وبتبدأ بعد آخر يوم في العرض، فمش هتخسر ولا يوم.\n");
                else
                {
                    t.Append("جدّد باقتك من «باقتي» على الموقع واكتبه في الطلب، والخصم بينزل من مبلغ التجديد على طول.\n");
                    t.Append("• تقدر تجدّد من دلوقتي، و").Append(next).Append(cur != null && cur.DurationDays > 31 ? " بتبدأ" : " بيبدأ").Append(" بعد آخر يوم في باقتك، فمش هتخسر ولا يوم.\n");
                }
            }
            else
            {
                t.Append("ده كود خصم *").Append(Crm.Money(amount, "ج.م")).Append("* ليك انت بس، على اشتراكك في باقة:\n");
                t.Append("*").Append(code).Append("*\n\n");
                t.Append("اكتبه في «باقتي» على الموقع وانت بتطلب الباقة، والخصم بينزل من المبلغ على طول.\n");
            }
            t.Append("• بيتستخدم مرة واحدة بس.\n");
            t.Append(until.HasValue ? "• شغال لحد يوم " + PlanTell.Day(until) + ".\n" : "• مالوش ميعاد انتهاء.\n");
            // every plan takes it, the fixed-price ones too (the user, 2026-12-05)
            t.Append("• بيتطبق على أي باقة").Append(fixedPlans.Count > 0 ? "، حتى " + string.Join(" و", fixedPlans) : "")
             .Append(noPlans.Count > 0 ? "، ماعدا " + string.Join(" و", noPlans) : "").Append(".\n");
            t.Append("\n• «باقتي»:\n").Append(Site).Append("dashboard.html#plan");
            int sid = s.Id; string text = t.ToString(), idem = "sb-appgift-" + sid.ToString(CultureInfo.InvariantCulture);
            try
            {
                System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try { using (var c2 = Db.Open()) { var x = Db.StoreById(c2, sid); if (x != null) await MerchantReach.ToMerchant(c2, x, text, idem); } }
                    catch (Exception ex) { Log.Error(ex); }
                });
            }
            catch (Exception ex) { Log.Error(ex); }   // outside a hosted request: the dashboard's bar still shows it
        }

        // ---------- the dashboard's bar (Me.Describe → me.appGift): the code while it can still be used; null otherwise ----------
        public static Dictionary<string, object> Json(SqlConnection c, StoreInfo s)
        {
            try
            {
                if (s == null || s.IsAdmin) return null;
                var ctx = HttpContext.Current;
                // never to the phone app, whatever it would do with it (sales.dart)
                if (ctx == null || MerchantReach.Detect(ctx.Request).Via == "app") return null;
                var k = Mine(c, s.ParentId ?? s.Id);
                if (k == null || !k.Active || (k.Until.HasValue && k.Until.Value <= DateTime.UtcNow) || k.Used >= (k.MaxUses ?? 1)) return null;
                return new Dictionary<string, object> { { "code", k.Code }, { "amount", k.Amount }, { "until", k.Until.HasValue ? k.Until.Value.ToString("o") : "" } };
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // ---------- the WhatsApp footer's line (AppPromo): what the code is worth while this owner never had one, else 0. No request needed. ----------
        public static decimal Offer(SqlConnection c, StoreInfo s)
        {
            try
            {
                if (s == null || s.IsAdmin || s.Slug == SiteBot.Slug || !On(c)) return 0;
                int root = s.ParentId ?? s.Id;
                if (Done.ContainsKey(root)) return 0;
                return Mine(c, root) == null ? Amount(c) : 0;
            }
            catch (Exception ex) { Log.Error(ex); return 0; }
        }

        // ---------- «باقتي»'s invitation (me.appGiftAsk): what the code is worth while this owner never had one; 0 = off, had it, or the phone app itself ----------
        public static decimal Ask(SqlConnection c, StoreInfo s)
        {
            try
            {
                if (s == null || s.IsAdmin || s.Slug == SiteBot.Slug || !On(c)) return 0;
                var ctx = HttpContext.Current;
                if (ctx == null || MerchantReach.Detect(ctx.Request).Via == "app") return 0;   // never in the phone app (sales.dart)
                int root = s.ParentId ?? s.Id;
                if (Done.ContainsKey(root)) return 0;
                return Mine(c, root) == null ? Amount(c) : 0;
            }
            catch (Exception ex) { Log.Error(ex); return 0; }
        }

        // ---------- the super admin (SuperAdminHandler "app-gift": GET = the card, POST = save) ----------
        // the codes made, used on an approved plan request, and held by a pending one (also «📈 نشاط التجار»'s «📱 الأبلكيشن» card)
        public static int[] Counts(SqlConnection c)
        {
            using (var cmd = Db.Cmd(c, @"SELECT COUNT(*), ISNULL(SUM(x.Ap), 0), ISNULL(SUM(x.Pe), 0) FROM (
                SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.PlanRequests q WHERE q.CouponId=k.Id AND q.Status='approved') THEN 1 ELSE 0 END AS Ap,
                       CASE WHEN EXISTS (SELECT 1 FROM dbo.PlanRequests q WHERE q.CouponId=k.Id AND q.Status='pending') THEN 1 ELSE 0 END AS Pe
                FROM dbo.PlanCoupons k WHERE k.Source=@src) x", "@src", Source))
            using (var r = cmd.ExecuteReader()) return r.Read() ? new[] { r.GetInt32(0), r.GetInt32(1), r.GetInt32(2) } : new[] { 0, 0, 0 };
        }

        // the codes made: 10 a page from the server (the user's rule for admin lists, 2026-12-13), q = the code or the store's name / link
        public static Dictionary<string, object> Admin(SqlConnection c, int page = 1, string q = "")
        {
            var n = Counts(c); int made = n[0], used = n[1], waiting = n[2];
            var list = new List<Dictionary<string, object>>();
            q = AdminPage.Cut(q);
            string from = " FROM dbo.PlanCoupons k LEFT JOIN dbo.Stores s ON s.Id = k.StoreId WHERE k.Source=@src AND (@q = '' OR k.Code LIKE @l OR s.Name LIKE @l OR s.Slug LIKE @l)";
            int total, pages;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*)" + from, "@src", Source, "@q", q, "@l", AdminPage.Like(q))) total = (int)cmd.ExecuteScalar();
            page = AdminPage.Fit(page, total, out pages);
            using (var cmd = Db.Cmd(c, @"SELECT k.Code, k.AmountEgp, k.SourceInfo, k.CreatedAt, k.Until, s.Name, s.Slug,
                (SELECT TOP 1 q.Status FROM dbo.PlanRequests q WHERE q.CouponId=k.Id AND q.Status IN ('pending','approved') ORDER BY q.Id DESC) AS St" + from +
                " ORDER BY k.Id DESC OFFSET @o ROWS FETCH NEXT @n ROWS ONLY", "@src", Source, "@q", q, "@l", AdminPage.Like(q), "@o", (page - 1) * AdminPage.Per, "@n", AdminPage.Per))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var until = r["Until"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["Until"], DateTimeKind.Utc);
                    var st = r["St"] as string;
                    list.Add(new Dictionary<string, object> {
                        { "code", r["Code"] }, { "amount", r["AmountEgp"] }, { "info", r["SourceInfo"] as string ?? "" }, { "at", Billing.Iso(r["CreatedAt"]) },
                        { "until", until.HasValue ? until.Value.ToString("o") : "" }, { "store", r["Name"] as string ?? "" }, { "slug", r["Slug"] as string ?? "" },
                        { "state", st == "approved" ? "used" : st == "pending" ? "waiting" : until.HasValue && until.Value <= DateTime.UtcNow ? "expired" : "open" } });
                }
            var d = new Dictionary<string, object> {
                { "on", On(c) }, { "amount", Amount(c) }, { "days", Days(c) }, { "made", made }, { "used", used }, { "waiting", waiting }, { "list", list }, { "q", q } };
            AdminPage.Put(d, "", page, pages, total);
            return d;
        }

        public static void Save(SqlConnection c, Dictionary<string, object> b, HttpResponse res, int page = 1, string q = "")
        {
            decimal amount;
            var typed = (Web.Str(b, "amount", 20) ?? "").Trim();
            if (!decimal.TryParse(typed, NumberStyles.Number, CultureInfo.InvariantCulture, out amount) || amount < 1 || amount > 100000)
            { Web.Error(res, 400, "bad_amount", "اكتب قيمة الخصم بالجنيه (رقم من 1 لـ 100,000)."); return; }
            int days = Web.Int(b, "days") ?? 0; if (days < 0) days = 0;
            if (days > 3650) { Web.Error(res, 400, "bad_days", "المدة كبيرة أوي (أقصاها 10 سنين)."); return; }
            object on; bool isOn = !b.TryGetValue("on", out on) || !(on is bool) || (bool)on;
            Billing.Set(c, "AppGiftOn", isOn ? "1" : "0");
            Billing.Set(c, "AppGiftEgp", Math.Round(amount, 2).ToString(CultureInfo.InvariantCulture));
            Billing.Set(c, "AppGiftDays", days.ToString(CultureInfo.InvariantCulture));
            SiteBot.Ensure(c);   // what سيلّي says about the gift follows it («الأسعار دلوقتي», {{app_gift}})
            Web.Json(res, 200, Admin(c, page, q));
        }
    }
}
