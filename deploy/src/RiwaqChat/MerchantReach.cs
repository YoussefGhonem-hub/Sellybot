// The admin reaching its merchants (the user, 2026-11-29), admin.html «👥 التجار» and the admin app's «التجار»:
//   1. «📱 أرقام التجار»: every owner's WhatsApp number (Stores.OwnerPhone, given at sign-up or changed in settings) with the store,
//      sign-up day and plan / trial. The admin filters, ticks some or all, writes one message, and it goes out from Sellybot's own
//      WhatsApp number (store «sellybot», linked by QR in «سيرفر الواتساب»). It IS an offer of the «sellybot» store (Offers.cs,
//      Broadcasts.Audience = "merchants"), so it keeps that machinery, at Sellybot's own number's pace and daily limit
//      (SellyPace.cs), nothing at night (WaQuietHours), the «وقف» line at the end, and nobody who sent «وقف» to Sellybot's number
//      (WaOptOuts of «sellybot»). {المتجر} becomes the store's name. Progress, each number's result, pause / go on / stop.
//   2. The welcome message: right after a new account with a phone number (auth.ashx signup: the website, Sellybot's own chat
//      form and the phone app all sign up there), one WhatsApp message from Sellybot's number with useful links. The admin edits
//      the text and the links and turns it on or off in «الإعدادات» (AppSettings WelcomeOn / WelcomeText / WelcomeLinks).
//      Two texts (2026-12-02): WelcomeWaitText for an account that hasn't picked «المجانية» yet (the web sign-up: pick it first,
//      with the «باقتي» link), WelcomeText for one whose trial already runs (the phone app's sign-up). The links are the same.
//      Once per account (StoreSeen.WelcomeAt is claimed before sending); it runs in the background, so a failure never touches
//      the sign-up itself; why it didn't go is kept (StoreSeen.WelcomeNote) and shown on the merchant's row.
//   3. «📈 نشاط التجار»: when each owner was last seen, how many days they came in the last 7 / 30, web or app and on what, the
//      last sign-in, what they did (data, WhatsApp, «متجري» live, orders, messages, plan requests) and days left. Recorded cheaply:
//      one row per store per Cairo day (StoreDays), touched from Me.Require on a signed-in request at most every 5 minutes per
//      store (and at once when the day or the device changes), never for the admin looking as the owner («دخول كصاحب متجر»).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class MerchantReach
    {
        const string Schema = @"
IF OBJECT_ID('dbo.StoreDays') IS NULL
BEGIN
  CREATE TABLE dbo.StoreDays(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Day DATE NOT NULL,
    FirstAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), LastAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    Hits INT NOT NULL DEFAULT 1, Web BIT NOT NULL DEFAULT 0, App BIT NOT NULL DEFAULT 0, Desk BIT NOT NULL DEFAULT 0,
    PRIMARY KEY (StoreId, Day));
  CREATE INDEX IX_StoreDays_Day ON dbo.StoreDays(Day);
END
IF OBJECT_ID('dbo.StoreSeen') IS NULL
  CREATE TABLE dbo.StoreSeen(
    StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    LastAt DATETIME2 NULL, Via NVARCHAR(8) NULL, Platform NVARCHAR(12) NULL, AppVer NVARCHAR(20) NULL,
    LoginAt DATETIME2 NULL, LoginVia NVARCHAR(8) NULL,
    WelcomeAt DATETIME2 NULL, WelcomeNote NVARCHAR(300) NULL);";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public const string Audience = "merchants";   // Broadcasts.Audience of the admin's messages (store «sellybot»)

        // ---------- Cairo's day ----------
        static readonly TimeZoneInfo Cairo = Zone();
        static TimeZoneInfo Zone()
        {
            foreach (var id in new[] { "Egypt Standard Time", "Africa/Cairo" })
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch (Exception) { }
            return TimeZoneInfo.CreateCustomTimeZone("Cairo", TimeSpan.FromHours(2), "Cairo", "Cairo");
        }
        static DateTime Today() { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Cairo).Date; }

        // ---------- where a request came from ----------
        // the phone app sends X-Sb-App: "<android|ios> <version>"; an older app build is only known by Dart's user agent;
        // the desktop app (desktop/main.js) adds "SellybotDesktop/<version>"; everything else is a browser
        public class Where { public string Via, Platform, Ver; }
        public static Where Detect(HttpRequest req)
        {
            var app = (req.Headers["X-Sb-App"] ?? "").Trim();
            var ua = req.UserAgent ?? "";
            if (app.Length > 0)
            {
                var p = app.Split(new[] { ' ', '/' }, StringSplitOptions.RemoveEmptyEntries);
                var plat = p.Length > 0 ? p[0].ToLowerInvariant() : "";
                return new Where { Via = "app", Platform = plat == "ios" || plat == "android" ? plat : "other", Ver = p.Length > 1 ? Cut(p[1], 20) : null };
            }
            if (ua.StartsWith("Dart/", StringComparison.Ordinal)) return new Where { Via = "app", Platform = "" };
            var os = ua.IndexOf("iPhone", StringComparison.Ordinal) >= 0 || ua.IndexOf("iPad", StringComparison.Ordinal) >= 0 ? "ios"
                   : ua.IndexOf("Android", StringComparison.Ordinal) >= 0 ? "android"
                   : ua.IndexOf("Windows", StringComparison.Ordinal) >= 0 ? "windows"
                   : ua.IndexOf("Macintosh", StringComparison.Ordinal) >= 0 ? "mac"
                   : ua.IndexOf("Linux", StringComparison.Ordinal) >= 0 ? "linux" : "other";
            var desk = Regex.Match(ua, @"SellybotDesktop/(\S+)");
            if (desk.Success) return new Where { Via = "desk", Platform = os, Ver = Cut(desk.Groups[1].Value, 20) };
            return new Where { Via = "web", Platform = os };
        }

        static string Cut(string s, int n) { s = (s ?? "").Trim(); return s.Length == 0 ? null : (s.Length > n ? s.Substring(0, n) : s); }

        // ---------- recording (Me.Require) ----------
        class Mark { public DateTime Day, At; public string Key; }
        static readonly ConcurrentDictionary<int, Mark> Marks = new ConcurrentDictionary<int, Mark>();
        static readonly TimeSpan Every = TimeSpan.FromMinutes(5);

        // A signed-in owner's request: today's row and the last-seen line, at most every 5 minutes per store. Never throws.
        public static void Touch(HttpContext ctx, SqlConnection c, StoreInfo s)
        {
            try
            {
                if (s == null || s.IsAdmin || ctx == null) return;
                if (AdminAuth.Current(ctx) != null) return;   // the admin looking as the owner («دخول كصاحب متجر») isn't the owner coming back
                var w = Detect(ctx.Request);
                var day = Today(); var now = DateTime.UtcNow; var key = w.Via + "|" + w.Platform + "|" + w.Ver;
                Mark m;
                if (Marks.TryGetValue(s.Id, out m) && m.Day == day && m.Key == key && now - m.At < Every) return;
                Marks[s.Id] = new Mark { Day = day, At = now, Key = key };
                if (Marks.Count > 20000) Marks.Clear();
                Save(c, s.Id, day, w, false);
                AppGift.Give(c, s.Id, w);   // «🎁 هدية الأبلكيشن»: the owner's discount code, the first time they come from the phone app (AppGift.cs)
            }
            catch (Exception ex) { Log.Error(ex); }   // never lose the owner's request over this
        }

        // A sign-in with the password (or a new account): also the last sign-in line
        public static void Login(HttpContext ctx, SqlConnection c, int storeId)
        {
            try
            {
                if (ctx == null || AdminAuth.Current(ctx) != null) return;
                var w = Detect(ctx.Request);
                Marks[storeId] = new Mark { Day = Today(), At = DateTime.UtcNow, Key = w.Via + "|" + w.Platform + "|" + w.Ver };
                Save(c, storeId, Today(), w, true);
                AppGift.Give(c, storeId, w);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        static void Save(SqlConnection c, int storeId, DateTime day, Where w, bool login)
        {
            const string sql = @"
UPDATE dbo.StoreDays SET LastAt=SYSUTCDATETIME(), Hits=Hits+1, Web=Web|@web, App=App|@app, Desk=Desk|@desk WHERE StoreId=@s AND Day=@d;
IF @@ROWCOUNT = 0 INSERT INTO dbo.StoreDays(StoreId, Day, Web, App, Desk) VALUES(@s, @d, @web, @app, @desk);
UPDATE dbo.StoreSeen SET LastAt=SYSUTCDATETIME(), Via=@via, Platform=CASE WHEN @plat = '' AND Via = @via THEN Platform ELSE @plat END, AppVer=@ver,
  LoginAt=CASE WHEN @login = 1 THEN SYSUTCDATETIME() ELSE LoginAt END, LoginVia=CASE WHEN @login = 1 THEN @via ELSE LoginVia END WHERE StoreId=@s;
IF @@ROWCOUNT = 0 INSERT INTO dbo.StoreSeen(StoreId, LastAt, Via, Platform, AppVer, LoginAt, LoginVia)
  VALUES(@s, SYSUTCDATETIME(), @via, @plat, @ver, CASE WHEN @login = 1 THEN SYSUTCDATETIME() END, CASE WHEN @login = 1 THEN @via END);";
            try
            {
                using (var cmd = Db.Cmd(c, sql, "@s", storeId, "@d", day, "@web", w.Via == "web", "@app", w.Via == "app", "@desk", w.Via == "desk",
                    "@via", w.Via, "@plat", w.Platform ?? "", "@ver", (object)w.Ver ?? DBNull.Value, "@login", login))
                    cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { }   // two requests at once: the other one saved it
        }

        // ---------- the merchants (both admin pages read this) ----------
        static int SiteId(SqlConnection c)
        {
            using (var cmd = Db.Cmd(c, "SELECT Id FROM dbo.Stores WHERE Slug=@s", "@s", SiteBot.Slug)) { var v = cmd.ExecuteScalar(); return v is int ? (int)v : 0; }
        }

        static string Iso(object v) { return v == null || v == DBNull.Value ? "" : DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc).ToString("o"); }

        // every owner's store (not Sellybot's own, not a merchant's second store): their number, plan, activity and what they did
        public static Dictionary<string, object> List(SqlConnection c)
        {
            int site = SiteId(c); var trialDays = Billing.TrialRule(c);
            var today = Today();
            var list = new List<Dictionary<string, object>>();
            var ch = Channels(c);
            var drafts = Drafts(c); var wrote = SellyPace.Wrote(c, site);
            var renting = Renting(c);
            using (var cmd = Db.Cmd(c, @"
SELECT s.Id, s.Slug, s.Name, s.OwnerEmail, s.OwnerPhone, s.Status, s.PlanId, s.PlanName, s.PlanEndsAt, s.CreatedAt, s.TrialAt, s.WaNumber, s.WaUntil, " + Billing.TrialEndsSql(c, "s.") + @" AS TrialEndsX, CASE WHEN " + Billing.TrialWaitsSql(c, "s.") + @" THEN 1 ELSE 0 END AS TrialWaitsX,
  v.LastAt, v.Via, v.Platform, v.AppVer, v.LoginAt, v.LoginVia, v.WelcomeAt, v.WelcomeNote,
  (SELECT COUNT(*) FROM dbo.StoreDays d WHERE d.StoreId=s.Id AND d.Day >= @d7) AS D7,
  (SELECT COUNT(*) FROM dbo.StoreDays d WHERE d.StoreId=s.Id AND d.Day >= @d30) AS D30,
  (SELECT COUNT(*) FROM dbo.StoreDays d WHERE d.StoreId=s.Id AND d.Day >= @d30 AND d.Web=1) AS Web30,
  (SELECT COUNT(*) FROM dbo.StoreDays d WHERE d.StoreId=s.Id AND d.Day >= @d30 AND d.App=1) AS App30,
  (SELECT COUNT(*) FROM dbo.StoreDays d WHERE d.StoreId=s.Id AND d.Day >= @d30 AND d.Desk=1) AS Desk30,
  (SELECT COUNT(*) FROM dbo.StoreDays d WHERE d.StoreId=s.Id AND d.Day >= @d7 AND d.App=1) AS App7,
  -- «📱 الأبلكيشن» (the user, 2026-12-07: «كام واحد نزل الابلكيشن»): signed in from the phone app at least once, by any trace that
  -- lasts: a day the app was used, a phone it signed in on (the desktop program's rows are windows / macos), the app's gift code
  CAST(CASE WHEN v.Via='app' OR EXISTS(SELECT 1 FROM dbo.StoreDays d WHERE d.StoreId=s.Id AND d.App=1)
    OR EXISTS(SELECT 1 FROM dbo.StoreDevices x WHERE x.StoreId=s.Id AND x.Platform IN ('android','ios'))
    OR EXISTS(SELECT 1 FROM dbo.PlanCoupons k WHERE k.StoreId=s.Id AND k.Source='app') THEN 1 ELSE 0 END AS BIT) AS AppEver,
  CAST(CASE WHEN (v.Via='app' AND v.Platform='android') OR EXISTS(SELECT 1 FROM dbo.StoreDevices x WHERE x.StoreId=s.Id AND x.Platform='android')
    OR EXISTS(SELECT 1 FROM dbo.PlanCoupons k WHERE k.StoreId=s.Id AND k.Source='app' AND k.SourceInfo LIKE 'android%') THEN 1 ELSE 0 END AS BIT) AS AppAndroid,
  CAST(CASE WHEN (v.Via='app' AND v.Platform='ios') OR EXISTS(SELECT 1 FROM dbo.StoreDevices x WHERE x.StoreId=s.Id AND x.Platform='ios')
    OR EXISTS(SELECT 1 FROM dbo.PlanCoupons k WHERE k.StoreId=s.Id AND k.Source='app' AND k.SourceInfo LIKE 'ios%') THEN 1 ELSE 0 END AS BIT) AS AppIos,
  (SELECT TOP 1 x.Platform FROM dbo.StoreDevices x WHERE x.StoreId=s.Id AND x.RevokedAt IS NULL ORDER BY x.LastAt DESC) AS DevPlat,
  (SELECT MAX(x.LastAt) FROM dbo.StoreDevices x WHERE x.StoreId=s.Id) AS DevAt,
  (SELECT COUNT(*) FROM dbo.KnowledgeItems k WHERE k.StoreId=s.Id) AS Items,
  (SELECT ISNULL(SUM(CAST(LEN(k.Content) AS BIGINT)),0) FROM dbo.KnowledgeItems k WHERE k.StoreId=s.Id) AS Chars,
  (SELECT TOP 1 h.Status FROM dbo.Shops h WHERE h.StoreId=s.Id) AS Shop,
  (SELECT COUNT(*) FROM dbo.ShopOrders o WHERE o.StoreId=s.Id AND o.Test=0) + (SELECT COUNT(*) FROM dbo.ChatOrders o WHERE o.StoreId=s.Id AND o.Status='placed') AS Orders,
  ISNULL((SELECT u.Messages FROM dbo.UsageMonthly u WHERE u.StoreId=s.Id AND u.Month=@m), 0) AS Msgs,
  (SELECT COUNT(*) FROM dbo.PlanRequests q WHERE q.StoreId=s.Id AND q.Status NOT IN ('paying','dropped')) AS Reqs,
  (SELECT TOP 1 q.Status FROM dbo.PlanRequests q WHERE q.StoreId=s.Id AND q.Status NOT IN ('paying','dropped') ORDER BY q.Id DESC) AS LastReq,
  CAST(CASE WHEN EXISTS(SELECT 1 FROM dbo.WaOptOuts o WHERE o.StoreId=@site AND o.Phone=s.OwnerPhone) THEN 1 ELSE 0 END AS BIT) AS OptOut
FROM dbo.Stores s LEFT JOIN dbo.StoreSeen v ON v.StoreId = s.Id
WHERE s.IsAdmin = 0 AND s.ParentId IS NULL AND s.Id <> @site
ORDER BY s.CreatedAt DESC", "@d7", today.AddDays(-6), "@d30", today.AddDays(-29), "@m", Db.Month, "@site", site))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    bool hasPlan = r["PlanId"] != DBNull.Value;
                    var created = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc);
                    var ends = r["PlanEndsAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["PlanEndsAt"], DateTimeKind.Utc);
                    var waUntil = r["WaUntil"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["WaUntil"], DateTimeKind.Utc);
                    // the app: its own platform when it said so, else the device it signed in on
                    string via = r["Via"] as string ?? "", plat = r["Platform"] as string ?? "";
                    if (via == "app" && plat == "") plat = r["DevPlat"] as string ?? "";
                    var last = r["LastAt"] == DBNull.Value ? (object)null : r["LastAt"];
                    // before recording started (or never since): the phone app's device is the only trace
                    if (last == null && r["DevAt"] != DBNull.Value) { last = r["DevAt"]; via = "app"; plat = r["DevPlat"] as string ?? ""; }
                    Linked k; ch.TryGetValue((int)r["Id"], out k); k = k ?? new Linked();
                    Unfinished u; drafts.TryGetValue((int)r["Id"], out u);
                    list.Add(new Dictionary<string, object>
                    {
                        { "waNumber", r["WaNumber"] as string ?? "" }, { "waLines", k.WaLines }, { "waSvc", k.WaSvc },
                        { "fb", k.Fb ?? "" }, { "ig", k.Ig ?? "" }, { "tg", k.Tg ?? "" }, { "shopify", k.Shopify }, { "eo", k.Eo }, { "wc", k.Wc },
                        { "id", r["Id"] }, { "slug", r["Slug"] }, { "name", r["Name"] }, { "email", r["OwnerEmail"] as string ?? "" }, { "phone", r["OwnerPhone"] as string ?? "" },
                        { "status", r["Status"] }, { "created", Iso(r["CreatedAt"]) },
                        { "plan", hasPlan ? r["PlanName"] as string : null }, { "planEndsAt", ends.HasValue ? ends.Value.ToString("o") : "" },
                        { "planExpired", hasPlan && ends.HasValue && ends.Value < DateTime.UtcNow },
                        { "trial", !hasPlan }, { "trialEnds", !hasPlan ? (r["TrialEndsX"] is DateTime ? DateTime.SpecifyKind((DateTime)r["TrialEndsX"], DateTimeKind.Utc) : created).ToString("o") : "" }, { "trialWaits", !hasPlan && Convert.ToInt32(r["TrialWaitsX"]) == 1 }, { "trialStarted", !hasPlan && r["TrialAt"] is DateTime },
                        { "lastAt", Iso(last) }, { "via", via }, { "platform", plat }, { "appVer", r["AppVer"] as string ?? "" },
                        { "loginAt", Iso(r["LoginAt"]) }, { "loginVia", r["LoginVia"] as string ?? "" },
                        { "d7", r["D7"] }, { "d30", r["D30"] }, { "web30", r["Web30"] }, { "app30", r["App30"] }, { "desk30", r["Desk30"] },
                        { "app7", r["App7"] }, { "appEver", r["AppEver"] }, { "appAndroid", r["AppAndroid"] }, { "appIos", r["AppIos"] },
                        { "items", r["Items"] }, { "chars", Convert.ToInt64(r["Chars"]) },
                        { "wa", !string.IsNullOrEmpty(r["WaNumber"] as string) }, { "waUntil", waUntil.HasValue ? waUntil.Value.ToString("o") : "" },
                        { "shop", r["Shop"] as string ?? "" }, { "orders", r["Orders"] }, { "messages", r["Msgs"] },
                        { "shopLeft", u == null ? -1 : u.Left }, { "shopMiss", u == null ? new string[0] : u.Miss }, { "shopBack", u != null && u.Back }, { "shopAt", u == null ? "" : u.At },
                        { "shopRent", renting.Contains((int)r["Id"]) },
                        { "requests", r["Reqs"] }, { "lastRequest", r["LastReq"] as string ?? "" },
                        { "optOut", r["OptOut"] }, { "wrote", wrote.Contains(Offers.Norm(r["OwnerPhone"] as string) ?? "") }, { "welcomeAt", Iso(r["WelcomeAt"]) }, { "welcomeNote", r["WelcomeNote"] as string ?? "" },
                    });
                }
            DateTime? since = null;
            using (var cmd = Db.Cmd(c, "SELECT MIN(Day) FROM dbo.StoreDays")) { var v = cmd.ExecuteScalar(); if (v is DateTime) since = (DateTime)v; }
            var gift = AppGift.Counts(c);
            List<Dictionary<string, object>> planIdeas;   // «💳 الباقات والعروض» ready messages, from what is live now (PlanIdeas.cs)
            try { planIdeas = PlanIdeas.Build(c); } catch (Exception ex) { Log.Error(ex); planIdeas = new List<Dictionary<string, object>>(); }
            return new Dictionary<string, object> { { "merchants", list }, { "today", today.ToString("yyyy-MM-dd") }, { "since", since.HasValue ? since.Value.ToString("yyyy-MM-dd") : "" }, { "send", SendState(c) }, { "planIdeas", planIdeas },
                { "appGift", new Dictionary<string, object> { { "made", gift[0] }, { "used", gift[1] }, { "waiting", gift[2] } } } };
        }

        // «📡 مين مستخدم إيه» on «📈 نشاط التجار»: what each store linked, and whether it has the WhatsApp service
        // WaSvc: "paid" = the monthly service or a plan that includes it · "free" = in the free WhatsApp days · "" = neither
        // Shopify / Eo: the store linked its Shopify (as the admin's store box says) or EasyOrders (2026-12-01, «أرقام التجار»'s icons)
        class Linked { public int WaLines; public string WaSvc = "", Fb, Ig, Tg; public bool Shopify, Eo, Wc; }
        static Dictionary<int, Linked> Channels(SqlConnection c)
        {
            var d = new Dictionary<int, Linked>();
            Func<int, Linked> at = id => { Linked k; if (!d.TryGetValue(id, out k)) d[id] = k = new Linked(); return k; };
            var stores = new List<StoreInfo>();
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.Stores WHERE IsAdmin=0 AND ParentId IS NULL"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) stores.Add(Db.ReadStore(r));
            var now = DateTime.UtcNow;
            foreach (var s in stores)
            {
                var k = at(s.Id);
                k.WaSvc = (s.WaUntil.HasValue && s.WaUntil.Value > now) || Billing.WaInPlan(s) ? "paid" : WaAccount.InFree(s) ? "free" : "";
                k.Shopify = !string.IsNullOrEmpty(s.ShopifyDomain) || !string.IsNullOrEmpty(s.ShopifyShop);
                k.Eo = EasyOrders.Connected(s);
                k.Wc = WooCommerce.Connected(s);
            }
            using (var cmd = Db.Cmd(c, "SELECT StoreId, Channel, ISNULL(NULLIF(Name,''), AccountId) AS Name FROM dbo.MetaLinks WHERE Enabled=1"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) { var k = at((int)r["StoreId"]); if ((string)r["Channel"] == MetaApp.Fb) k.Fb = (string)r["Name"]; else if ((string)r["Channel"] == MetaApp.Ig) k.Ig = (string)r["Name"]; }
            using (var cmd = Db.Cmd(c, "SELECT StoreId, ISNULL(NULLIF(Username,''), Name) AS U FROM dbo.TgLinks WHERE Enabled=1"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) at((int)r["StoreId"]).Tg = r["U"] as string ?? "bot";
            using (var cmd = Db.Cmd(c, "SELECT StoreId, COUNT(*) AS N FROM dbo.WaLines WHERE Number IS NOT NULL GROUP BY StoreId"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) at((int)r["StoreId"]).WaLines = (int)r["N"];
            return d;
        }

        // «🏗️ بدأ متجر ومكمّلش» (the user, 2026-12-01: «للناس اللي بدأو يعملو متجر بس لسه مكلملوش»): every «متجري» still a draft (opened
        // and never sent for review, or sent back by the admin): how many of the steps it can't be sent without are left, and which
        // (ShopOwner.Steps, what the owner sees in «خطوات تجهيز المتجر»). Drafts only, and ShopCache keeps each store's data.
        class Unfinished { public int Left; public string[] Miss; public bool Back; public string At; }
        // «🏪 متجري من غير باقة» (the user, 2026-12-02: «التجار اللي مشتركين في المتجر بس مش مشتركين في الباقات»): the stores whose «متجري»
        // rent runs, paid or days the admin gave, as the stores list's filter of the same name counts them (SuperAdmin.AddShops, state "on").
        // A plan's free month alone (RentGift.cs, never paid) isn't renting. The page adds «no plan running».
        static HashSet<int> Renting(SqlConnection c)
        {
            var set = new HashSet<int>();
            if (!Shops.Ready) return set;
            try
            {
                bool gifts; using (var cmd = Db.Cmd(c, "SELECT CASE WHEN OBJECT_ID('dbo.RentGifts') IS NULL THEN 0 ELSE 1 END")) gifts = (int)cmd.ExecuteScalar() == 1;
                using (var cmd = Db.Cmd(c, @"SELECT h.StoreId FROM dbo.Shops h WHERE h.RentUntil > SYSUTCDATETIME() AND (
  EXISTS (SELECT 1 FROM dbo.Subscriptions x WHERE x.StoreId = h.StoreId AND x.Kind = 'shop' AND x.PaidEgp > 0)" +
                    (gifts ? " OR NOT EXISTS (SELECT 1 FROM dbo.RentGifts g WHERE g.StoreId = h.StoreId)" : " OR 1 = 1") + ")"))
                using (var r = cmd.ExecuteReader()) while (r.Read()) set.Add((int)r[0]);
            }
            catch (Exception ex) { Log.Error(ex); }
            return set;
        }

        static Dictionary<int, Unfinished> Drafts(SqlConnection c)
        {
            var d = new Dictionary<int, Unfinished>();
            var ids = new List<int>();
            using (var cmd = Db.Cmd(c, "SELECT StoreId FROM dbo.Shops WHERE Status='draft'"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
            foreach (var id in ids)
            {
                try
                {
                    var sh = Shops.ByStore(c, id); var s = Db.StoreById(c, id); var data = sh == null ? null : ShopCache.Get(c, sh);
                    if (s == null || data == null) continue;
                    var miss = ShopOwner.Steps(c, s, sh, data).Where(x => (bool)x["must"] && !(bool)x["done"]).Select(x => (string)x["t"]).ToArray();
                    d[id] = new Unfinished { Left = miss.Length, Miss = miss, Back = !string.IsNullOrEmpty(sh.ReviewNote), At = sh.CreatedAt.ToString("o") };
                }
                catch (Exception ex) { Log.Error(ex); }
            }
            return d;
        }

        // ---------- 1. the admin's message to merchants ----------
        public const int MaxText = Offers.MaxText;

        // what the page shows above the list: can Sellybot's number send, the limits, the message going out now and the last ones
        public static Dictionary<string, object> SendState(SqlConnection c)
        {
            var s = Db.StoreBySlug(c, SiteBot.Slug);
            if (s == null) return new Dictionary<string, object> { { "cant", "متجر Sellybot نفسه لسه ماتعملش." } };
            int sentDay = SellyPace.Count(c, s.Id), optouts; var calm = SellyPace.CalmUntil(c);   // the automatic ones and the admin's together
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.WaOptOuts WHERE StoreId=@s", "@s", s.Id)) optouts = (int)cmd.ExecuteScalar();
            int? active = Offers.Active(c, s.Id);
            var history = new List<Dictionary<string, object>>();
            var ids = new List<int>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 8 Id FROM dbo.Broadcasts WHERE StoreId=@s AND Audience=@a AND Status IN ('done','stopped') ORDER BY Id DESC", "@s", s.Id, "@a", Audience))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(r.GetInt32(0));
            foreach (var id in ids) history.Add(Offers.OfferJson(c, id, false));
            Dictionary<string, object> current = null;
            if (active.HasValue)
            {
                current = Offers.OfferJson(c, active.Value, false);
                if (current != null) current["mine"] = ((string[])current["audience"]).Contains(Audience);   // an offer from Sellybot's own dashboard isn't ours to stop here
            }
            return new Dictionary<string, object>
            {
                { "cant", WaNotify.CantSend(c, s) ?? "" }, { "number", s.WaNumber ?? "" },
                // this number's own pace (SellyPace.cs); pace = the stores' «ابعت عرض», which «⚙️ سرعة الإرسال» changes
                { "limits", new Dictionary<string, object> { { "daily", SellyPace.Cap(c) }, { "batch", 1 }, { "gapMin", SellyPace.GapMin }, { "gapMax", SellyPace.GapMax },
                    { "restMin", SellyPace.GapMin }, { "restMax", SellyPace.GapMax }, { "maxText", MaxText }, { "quiet", Web.Setting("WaQuietHours", "23-9") } } },
                { "pace", Offers.Pace(c) }, { "autoWaiting", SellyPace.Waiting(c) }, { "calmUntil", calm.HasValue ? calm.Value.ToString("o") : "" },
                { "sentDay", sentDay }, { "optouts", optouts }, { "night", WaNotify.QuietUntil().HasValue },
                { "contacts", Contacts(c, s).Count },
                { "current", current }, { "history", history },
            };
        }

        // Everyone else who wrote to Sellybot's own WhatsApp number (BcContacts of «sellybot», as «ابعت عرض» keeps them for any store;
        // the user, 2026-11-30: «لكل الارقام اللي على الواتس»), minus the merchants (they're in the list above), «وقف» and our own number
        static List<Offers.Who> Contacts(SqlConnection c, StoreInfo s)
        {
            var skip = new HashSet<string>();
            if (!string.IsNullOrEmpty(s.WaNumber)) skip.Add(s.WaNumber);
            using (var cmd = Db.Cmd(c, "SELECT Phone FROM dbo.WaOptOuts WHERE StoreId=@s", "@s", s.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) skip.Add((string)r[0]);
            using (var cmd = Db.Cmd(c, "SELECT OwnerPhone FROM dbo.Stores WHERE IsAdmin=0 AND OwnerPhone IS NOT NULL"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) { var p = Offers.Norm(r[0] as string); if (p != null) skip.Add(p); }
            var list = new List<Offers.Who>();
            using (var cmd = Db.Cmd(c, "SELECT Phone, Name FROM dbo.BcContacts WHERE StoreId=@s AND WaLastAt IS NOT NULL ORDER BY WaLastAt DESC", "@s", s.Id))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var p = r[0] as string;
                    if (string.IsNullOrEmpty(p) || !skip.Add(p)) continue;
                    list.Add(new Offers.Who { Phone = p, Name = Cut(r[1] as string, 100), Kind = "c" });
                }
            return list;
        }

        // POST {ids:[store ids], contacts: true|false, text}: one message to those merchants' numbers, and (contacts) to everyone
        // else who wrote to Sellybot's WhatsApp number
        public static void Send(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var s = Db.StoreBySlug(c, SiteBot.Slug);
            if (s == null) { Web.Error(res, 400, "wa_off", "متجر Sellybot نفسه لسه ماتعملش."); return; }
            var text = (Web.Str(b, "text", MaxText + 50) ?? "").Trim();
            if (text.Length < 2) { Web.Error(res, 400, "no_text", "اكتب الرسالة الأول."); return; }
            if (text.Length > MaxText) { Web.Error(res, 400, "long_text", "الرسالة طويلة، خليها " + MaxText.ToString("N0") + " حرف بالكتير."); return; }
            var ids = new HashSet<int>();
            object v;
            if (b.TryGetValue("ids", out v) && v is System.Collections.IEnumerable && !(v is string))
                foreach (var x in (System.Collections.IEnumerable)v) { int id; if (int.TryParse(Convert.ToString(x, CultureInfo.InvariantCulture), out id)) ids.Add(id); }
            object cv; bool contacts = b.TryGetValue("contacts", out cv) && cv is bool && (bool)cv;
            if (ids.Count == 0 && !contacts) { Web.Error(res, 400, "nobody", "اختار تاجر واحد على الأقل، أو «كل اللي كلّمونا على الواتساب»."); return; }

            var stop = new HashSet<string>();
            using (var cmd = Db.Cmd(c, "SELECT Phone FROM dbo.WaOptOuts WHERE StoreId=@s", "@s", s.Id))
            using (var r = cmd.ExecuteReader()) while (r.Read()) stop.Add((string)r[0]);
            // WhatsApp only to who wrote to Sellybot's number before (the user, 2026-12-15, after WhatsApp restricted it); the others get it
            // on the phone app and the dashboard's bell
            var wrote = SellyPace.Wrote(c, s.Id); var bell = new List<Tuple<int, string, string>>();
            var to = new List<Offers.Who>(); var seen = new HashSet<string>(); int skipped = 0;
            using (var cmd = Db.Cmd(c, "SELECT Id, Name, OwnerPhone FROM dbo.Stores WHERE IsAdmin=0 AND ParentId IS NULL AND Id <> @site AND OwnerPhone IS NOT NULL", "@site", s.Id))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    if (!ids.Contains((int)r["Id"])) continue;
                    var p = Offers.Norm(r["OwnerPhone"] as string);
                    if (p == null || p == s.WaNumber || !seen.Add(p)) continue;
                    if (stop.Contains(p)) { skipped++; continue; }
                    if (wrote.Contains(p)) to.Add(new Offers.Who { Phone = p, Name = Cut(r["Name"] as string, 100) });
                    else bell.Add(Tuple.Create((int)r["Id"], r["Name"] as string, p));
                }
            int merchants = to.Count;
            if (contacts) foreach (var w in Contacts(c, s)) if (seen.Add(w.Phone)) to.Add(w);
            if (to.Count == 0 && bell.Count == 0) { Web.Error(res, 400, "nobody", skipped > 0 ? "كل اللي اخترتهم بعتوا «وقف»، فمش هنبعتلهم." : "مفيش أرقام في اللي اخترته."); return; }
            if (to.Count > Offers.MaxPerOffer) { Web.Error(res, 400, "too_many", "الرسالة الواحدة تروح لـ " + Offers.MaxPerOffer.ToString("N0") + " رقم بالكتير."); return; }
            if (to.Count > 0)
            {
                var why = WaNotify.CantSend(c, s);
                if (why != null) { Web.Error(res, 400, "wa_off", "رقم واتساب Sellybot مش جاهز: " + why + ". اربطه من «سيرفر الواتساب» ← «📱 رقم واتساب Sellybot نفسه»."); return; }
                if (Offers.Active(c, s.Id).HasValue) { Web.Error(res, 409, "busy", "فيه رسالة لسه بتتبعت من رقم Sellybot. استنى لما تخلص، أو وقّف الباقي منها الأول."); return; }
            }
            var mark = "sb-msg-" + DateTime.UtcNow.Ticks + "-";
            foreach (var x in bell) StoreEvents.FromWa(c, x.Item1, "store", Compose(c, text, x.Item2, x.Item3), "/m/home", mark + x.Item1);
            if (to.Count > 0)
            {
                text = AppPromo.Add(c, null, text, true);   // the app's links + «لو لسه» discount line (AppPromo.cs)
                Offers.Create(c, s, text, null, null, new List<string> { Audience }, to);
                Jobs.Kick();   // the first message goes out now, not at the next timer
            }
            var d = SendState(c); d["queued"] = to.Count; d["notified"] = bell.Count; d["skipped"] = skipped; d["merchantsQueued"] = merchants; d["contactsQueued"] = to.Count - merchants;
            Web.Json(res, 200, d);
        }

        // POST {id, text}: «📱 ابعتله واتساب» in the admin's store box (the user, 2026-11-30). One message to that store's owner, sent now from
        // Sellybot's own number (no batch: it's one person, like typing it by hand). It's saved like any WhatsApp message, so the chat and his
        // answer show in Sellybot's chats. A number that said «وقف» gets nothing.
        public static void ToOne(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var s = Db.StoreBySlug(c, SiteBot.Slug);
            var why = s == null ? "متجر Sellybot نفسه لسه ماتعملش." : WaNotify.CantSend(c, s);
            if (why != null) { Web.Error(res, 400, "wa_off", "رقم واتساب Sellybot مش جاهز: " + why + ". اربطه من «سيرفر الواتساب» ← «📱 رقم واتساب Sellybot نفسه»."); return; }
            var st = Web.Int(b, "id") is int id ? Db.StoreById(c, id) : null;
            if (st == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            var phone = Offers.Norm(st.OwnerPhone);
            if (phone == null) { Web.Error(res, 400, "no_phone", "صاحب المتجر ده مالوش رقم واتساب مظبوط في بياناته."); return; }
            if (phone == s.WaNumber) { Web.Error(res, 400, "own_number", "ده رقم واتساب Sellybot نفسه."); return; }
            if (WaOptOut.Has(c, s.Id, phone)) { Web.Error(res, 400, "opted_out", "الرقم ده بعت «وقف» لرقم Sellybot، فمش هنبعتله."); return; }
            var text = (Web.Str(b, "text", MaxText + 50) ?? "").Trim();
            if (text.Length < 2) { Web.Error(res, 400, "no_text", "اكتب الرسالة الأول."); return; }
            if (text.Length > MaxText) { Web.Error(res, 400, "long_text", "الرسالة طويلة، خليها " + MaxText.ToString("N0") + " حرف بالكتير."); return; }
            var body = Compose(text, st.Name);
            if (body.Contains(SellyReviews.LinkTag)) body = body.Replace(SellyReviews.LinkTag, SellyReviews.LinkFor(c, Root(c, st), phone));
            var idem = "sb-one-" + st.Id + "-" + DateTime.UtcNow.Ticks;
            try { why = Task.Run(() => WaNotify.ToCustomer(c, s, phone, body, idem)).GetAwaiter().GetResult(); }
            catch (Exception ex) { Log.Error(ex); why = "حصلت مشكلة وإحنا بنبعت"; }
            if (why != null) { Web.Error(res, 502, "send_failed", "الرسالة ماتبعتتش: " + why); return; }
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "phone", phone }, { "text", body } });
        }

        // A message to one owner from Sellybot's number, sent now (as ToOne): null = sent, otherwise why not
        public static string ToOwner(SqlConnection c, StoreInfo st, string text, string idem)
        {
            var s = Db.StoreBySlug(c, SiteBot.Slug);
            var why = s == null ? "متجر Sellybot نفسه لسه ماتعملش." : WaNotify.CantSend(c, s);
            if (why != null) return "رقم واتساب Sellybot مش جاهز: " + why;
            var phone = Offers.Norm(st.OwnerPhone);
            if (phone == null) return "صاحب المتجر ده مالوش رقم واتساب مظبوط في بياناته.";
            if (phone == s.WaNumber) return "ده رقم واتساب Sellybot نفسه.";
            if (WaOptOut.Has(c, s.Id, phone)) return "الرقم ده بعت «وقف» لرقم Sellybot، فمش هنبعتله.";
            try { return Task.Run(() => WaNotify.ToCustomer(c, s, phone, Compose(text, st.Name), idem)).GetAwaiter().GetResult(); }
            catch (Exception ex) { Log.Error(ex); return "حصلت مشكلة وإحنا بنبعت"; }
        }

        // GET ?id=: one message's numbers and what became of each
        public static void Results(SqlConnection c, HttpRequest req, HttpResponse res)
        {
            var s = Db.StoreBySlug(c, SiteBot.Slug);
            int id; if (s == null || !int.TryParse(req.QueryString["id"], out id)) { Web.Error(res, 400, "bad_request"); return; }
            var d = Offers.OfferJson(c, id, false);
            if (d == null || !((string[])d["audience"]).Contains(Audience)) { Web.Error(res, 404, "not_found", "الرسالة دي مش موجودة."); return; }
            var rows = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT Phone, Name, Status, Note, SentAt, StoppedAt, DeliveredAt, ReadAt, Kind FROM dbo.BcSends WHERE BroadcastId=@b AND StoreId=@s ORDER BY Id", "@b", id, "@s", s.Id))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    rows.Add(new Dictionary<string, object> { { "phone", r["Phone"] }, { "name", r["Name"] as string ?? "" }, { "status", r["Status"] }, { "note", r["Note"] as string ?? "" },
                        { "contact", (r["Kind"] as string) == "c" },
                        { "sentAt", Iso(r["SentAt"]) }, { "stopped", r["StoppedAt"] != DBNull.Value },
                        { "deliveredAt", Iso(r["DeliveredAt"]) }, { "readAt", Iso(r["ReadAt"]) } });
            d["rows"] = rows;
            Web.Json(res, 200, d);
        }

        // POST {id, do: pause|resume|stop}
        public static void Control(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var s = Db.StoreBySlug(c, SiteBot.Slug);
            int id = Web.Int(b, "id") ?? 0; var what = Web.Str(b, "do", 10) ?? "";
            if (s == null) { Web.Error(res, 404, "not_found"); return; }
            string sql = what == "pause" ? "UPDATE dbo.Broadcasts SET Status='paused', Note=NULL WHERE Id=@b AND StoreId=@s AND Audience=@a AND Status='sending'"
                : what == "resume" ? "UPDATE dbo.Broadcasts SET Status='sending', NextAt=SYSUTCDATETIME(), Note=NULL WHERE Id=@b AND StoreId=@s AND Audience=@a AND Status='paused'"
                : what == "stop" ? @"UPDATE dbo.Broadcasts SET Status='stopped', FinishedAt=SYSUTCDATETIME(), Note=NULL WHERE Id=@b AND StoreId=@s AND Audience=@a AND Status IN ('sending','paused');
                    IF @@ROWCOUNT > 0 UPDATE dbo.BcSends SET Status='skipped', Note=N'الإرسال اتوقف قبل ما يوصله' WHERE BroadcastId=@b AND Status='waiting';"
                : null;
            if (sql == null) { Web.Error(res, 400, "bad_request"); return; }
            using (var cmd = Db.Cmd(c, sql, "@b", id, "@s", s.Id, "@a", Audience)) cmd.ExecuteNonQuery();
            if (what == "resume") Jobs.Kick();
            Web.Json(res, 200, SendState(c));
        }

        // The text one merchant gets: {المتجر} = the store's name (Offers.Next calls this for Audience "merchants"). No «وقف» line under it
        // (the user, 2026-11-29: they're Sellybot's own merchants); a merchant who answers «وقف» still gets nothing more.
        // the same for a message in the queue (Offers.Next): {لينك التقييم} = that merchant's own «⭐ قيّم Sellybot» link (SellyReviews.cs)
        public static string Compose(SqlConnection c, string text, string storeName, string phone)
        {
            var t = Compose(text, storeName);
            return t.Contains(SellyReviews.LinkTag) ? t.Replace(SellyReviews.LinkTag, SellyReviews.LinkForPhone(c, phone)) : t;
        }
        static int Root(SqlConnection c, StoreInfo st) { return st.ParentId ?? st.Id; }

        public static string Compose(string text, string storeName)
        {
            var t = (text ?? "").Replace("{المتجر}", (storeName ?? "").Trim()).Replace("{الاسم}", (storeName ?? "").Trim());
            t = Regex.Replace(t, @"[ \t]+([،,.!؟?:])", "$1"); t = Regex.Replace(t, @"[ \t]{2,}", " ");
            return t.Trim();
        }

        // ---------- 2. the welcome message ----------
        // the free WhatsApp days (WaAccount.FreeDays, 2026-11-29): said here, with the store's data first
        // DefaultText = an account whose trial already runs (the phone app's sign-up starts it at once, FreeTrial.cs).
        public const string DefaultText = "أهلًا بيك في Sellybot 👋\nحساب «{المتجر}» اتعمل، والتجربة المجانية شغالة 🎁 وأيامها الـ 3 بتبدأ تتعد من أول ما تربط واتساب أو ماسنجر أو إنستجرام أو تيليجرام.\nضيف بيانات متجرك الأول عشان المساعد يرد صح، وبعدين اربط الواتساب والماسنجر والإنستجرام. دي أهم اللينكات:";
        // DefaultWaitText = a web sign-up (the dashboard, Sellybot's chat) that hasn't picked «المجانية» yet (the user, 2026-12-02): its
        // trial hasn't started and every page but «باقتي» is closed, so «شغالة من دلوقتي» was wrong. The first step is picking it.
        // {أيام التجربة} = the trial's length for a new account («3 أيام», Billing.TrialDays).
        public const string DefaultWaitText = "أهلًا بيك في Sellybot 👋\nحساب «{المتجر}» اتعمل ✅\nأول خطوة: ادخل «باقتي» واختار «المجانية» 🎁 عشان تبدأ تجربتك المجانية: {أيام التجربة} بكل المميزات، ومعاها 3 أيام واتساب ببلاش بيبدأوا من أول ما تربط رقمك.\n👈 ابدأ تجربتك المجانية من هنا:\n" + PlanLink + "\nوبعد ما تبدأ، ضيف بيانات متجرك الأول عشان المساعد يرد صح، وبعدين اربط الواتساب والماسنجر والإنستجرام. دي أهم اللينكات:";
        const string PlanLink = "https://sellybot.online/dashboard.html#plan";
        public static readonly string[][] DefaultLinks =
        {
            new[] { "لوحة التحكم بتاعتك", "https://sellybot.online/dashboard.html" },
            new[] { "تبدأ إزاي (فيديوهات قصيرة)", "https://sellybot.online/reels.html" },
            new[] { "ضيف بيانات متجرك", "https://sellybot.online/dashboard.html#data" },
            new[] { "اربط رقم الواتساب (3 أيام ببلاش)", "https://sellybot.online/dashboard.html#wa" },
            new[] { "اربط الماسنجر والإنستجرام", "https://sellybot.online/dashboard.html#social" },
            // the phone apps by their short links (CanonicalHost.AppLink: /android → Google Play, /iphone → App Store; the user, 2026-12-07)
            new[] { "أبلكيشن Sellybot للأندرويد", "https://sellybot.online/android" },
            new[] { "أبلكيشن Sellybot للآيفون", "https://sellybot.online/iphone" },
            new[] { "برنامج Sellybot للكمبيوتر", "https://sellybot.online/download.html" },
            new[] { "الدعم الفني على الواتساب", "{الدعم}" },
        };

        public static bool WelcomeOn(SqlConnection c) { return (Billing.Get(c, "WelcomeOn") ?? "1") != "0"; }
        static string WelcomeText(SqlConnection c) { var t = Billing.Get(c, "WelcomeText"); return string.IsNullOrWhiteSpace(t) ? DefaultText : t; }
        static string WaitText(SqlConnection c) { var t = Billing.Get(c, "WelcomeWaitText"); return string.IsNullOrWhiteSpace(t) ? DefaultWaitText : t; }
        // this account's trial waits for «المجانية» (a web sign-up, FreeTrial.Wait), read when the message goes
        static bool Waits(StoreInfo st) { return st != null && !st.TrialAt.HasValue && !st.PlanId.HasValue && !st.ParentId.HasValue && !st.IsAdmin; }
        // «7 أيام», «يومين», «14 يوم»: the Arabic count
        static string DaysText(int n) { return n == 1 ? "يوم واحد" : n == 2 ? "يومين" : n >= 3 && n <= 10 ? n + " أيام" : n + " يوم"; }
        static List<string[]> WelcomeLinks(SqlConnection c)
        {
            var raw = Billing.Get(c, "WelcomeLinks");
            if (raw == null) return DefaultLinks.ToList();   // "" or never saved
            if (raw.Trim() == "-") return new List<string[]>();
            var list = new List<string[]>();
            foreach (var line in raw.Split('\n'))
            {
                var i = line.IndexOf('|'); if (i <= 0) continue;
                var title = line.Substring(0, i).Trim(); var url = line.Substring(i + 1).Trim();
                if (title.Length > 0 && url.Length > 0) list.Add(new[] { title, url });
            }
            return list;
        }

        // the whole message for this store ({الدعم} = Sellybot's support WhatsApp as a wa.me link); wait = it hasn't picked «المجانية» yet.
        // A trial that already runs gets «ظبطهولي»'s line at the end (TrialCalls.cs, 2026-12-07), after the admin's own text and links,
        // unless that text says «ظبطهولي» itself. The waiting one doesn't: its «ابدأ المجانية» sends the trial's message, which has it
        // (setup = false: «المجانية» was picked in the 4 s before this went, and that message said it already).
        public static string WelcomeBody(SqlConnection c, string storeName, bool wait = false, bool setup = true)
        {
            var name = (storeName ?? "").Trim();
            var text = (wait ? WaitText(c) : WelcomeText(c)).Replace("{المتجر}", name).Replace("{الاسم}", name);
            if (text.Contains("{أيام التجربة}")) text = text.Replace("{أيام التجربة}", DaysText(Billing.TrialDays(c, DateTime.UtcNow)));
            var sb = new StringBuilder(text.Trim());
            var support = Billing.WaNumber(Billing.WhatsApp(c));
            var links = WelcomeLinks(c);
            if (links.Count > 0) sb.Append("\n");
            foreach (var l in links)
            {
                var url = l[1].Replace("{الدعم}", string.IsNullOrEmpty(support) ? "https://sellybot.online" : "https://wa.me/" + support);
                sb.Append("\n• ").Append(l[0]).Append(":\n").Append(url);
            }
            if (!wait && setup && !TrialCalls.Mentions(text)) sb.Append("\n\n").Append(TrialCalls.Line);
            return sb.ToString();
        }

        public static Dictionary<string, object> WelcomeJson(SqlConnection c)
        {
            int sent, failed;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*), SUM(CASE WHEN WelcomeNote IS NOT NULL THEN 1 ELSE 0 END) FROM dbo.StoreSeen WHERE WelcomeAt IS NOT NULL"))
            using (var r = cmd.ExecuteReader()) { r.Read(); int all = r.GetInt32(0); failed = r.IsDBNull(1) ? 0 : r.GetInt32(1); sent = all - failed; }
            var s = Db.StoreBySlug(c, SiteBot.Slug);
            return new Dictionary<string, object>
            {
                { "on", WelcomeOn(c) }, { "text", WelcomeText(c) }, { "waitText", WaitText(c) },
                { "links", WelcomeLinks(c).Select(l => new Dictionary<string, object> { { "title", l[0] }, { "url", l[1] } }).ToList() },
                { "preview", WelcomeBody(c, "متجر تجربة") }, { "waitPreview", WelcomeBody(c, "متجر تجربة", true) },
                { "trialDays", DaysText(Billing.TrialDays(c, DateTime.UtcNow)) }, { "sent", sent }, { "failed", failed },
                { "cant", s == null ? "متجر Sellybot نفسه لسه ماتعملش." : WaNotify.CantSend(c, s) ?? "" },
            };
        }

        // POST {on, text, waitText, links:[{title,url}]} (each part optional); {reset:true} = back to the default texts and links
        public static void WelcomeSave(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            object v;
            if (b.TryGetValue("reset", out v) && v is bool && (bool)v) { Billing.Set(c, "WelcomeText", ""); Billing.Set(c, "WelcomeWaitText", ""); Billing.Set(c, "WelcomeLinks", ""); Web.Json(res, 200, WelcomeJson(c)); return; }
            var save = new List<Action>();
            if (b.TryGetValue("on", out v) && v is bool) { var on = (bool)v; save.Add(() => Billing.Set(c, "WelcomeOn", on ? "1" : "0")); }
            foreach (var k in new[] { "waitText", "text" })
            {
                if (!b.ContainsKey(k)) continue;
                var t = (Web.Str(b, k, 1200) ?? "").Trim();
                if (t.Length < 5) { Web.Error(res, 400, "no_text", "اكتب نص الرسالة" + (k == "waitText" ? " للي لسه مااختارش «المجانية»." : " للي تجربته شغالة.")); return; }
                if (t.Length > 1000) { Web.Error(res, 400, "long_text", "النص طويل، خليه 1000 حرف بالكتير."); return; }
                var key = k == "waitText" ? "WelcomeWaitText" : "WelcomeText";
                save.Add(() => Billing.Set(c, key, t));
            }
            if (b.TryGetValue("links", out v) && v is System.Collections.IEnumerable && !(v is string))
            {
                var lines = new List<string>();
                foreach (var x in (System.Collections.IEnumerable)v)
                {
                    var m = x as Dictionary<string, object>; if (m == null) continue;
                    var title = (Web.Str(m, "title", 120) ?? "").Replace("|", " ").Replace("\n", " ").Trim();
                    var url = (Web.Str(m, "url", 400) ?? "").Replace("\n", "").Trim();
                    if (title.Length == 0 && url.Length == 0) continue;
                    if (title.Length == 0 || url.Length == 0) { Web.Error(res, 400, "bad_link", "كل لينك محتاج اسم ولينك."); return; }
                    if (title.Length > 80) { Web.Error(res, 400, "bad_link", "اسم اللينك طويل: «" + title.Substring(0, 30) + "…»."); return; }
                    if (url != "{الدعم}" && !Regex.IsMatch(url, @"^https?://[^\s]+$")) { Web.Error(res, 400, "bad_link", "اللينك «" + url + "» لازم يبدأ بـ https://"); return; }
                    lines.Add(title + "|" + url);
                }
                if (lines.Count > 12) { Web.Error(res, 400, "bad_link", "12 لينك بالكتير."); return; }
                save.Add(() => Billing.Set(c, "WelcomeLinks", lines.Count == 0 ? "-" : string.Join("\n", lines)));   // "-" = no links ("" = the default ones)
            }
            foreach (var a in save) a();
            Web.Json(res, 200, WelcomeJson(c));
        }

        // this account's welcome is ours to send (false = it was sent, or tried, before)
        static bool Claim(SqlConnection c, int storeId)
        {
            for (int i = 0; ; i++)
                try
                {
                    using (var cmd = Db.Cmd(c, @"IF NOT EXISTS(SELECT 1 FROM dbo.StoreSeen WHERE StoreId=@s) INSERT INTO dbo.StoreSeen(StoreId) VALUES(@s);
                        UPDATE dbo.StoreSeen SET WelcomeAt=SYSUTCDATETIME() WHERE StoreId=@s AND WelcomeAt IS NULL; SELECT @@ROWCOUNT;", "@s", storeId))
                        return Convert.ToInt32(cmd.ExecuteScalar()) == 1;
                }
                catch (SqlException ex) when ((ex.Number == 2601 || ex.Number == 2627) && i == 0) { }   // the first request's row came in between: once more
        }

        // ---------- 3. one message to one merchant from Sellybot's own number (the welcome's way) ----------
        // «متجري» approved, sent back or closed (ShopSuper.Tell): a merchant who never linked a WhatsApp number of their own still gets it,
        // and it stays in Sellybot's chat with them, so سيلّي knows what was said if they answer. Why it can't go, or null.
        public static string CantReach(SqlConnection c, StoreInfo st)
        {
            var site = Db.StoreBySlug(c, SiteBot.Slug);
            if (site == null) return "متجر Sellybot نفسه مش موجود";
            var cant = WaNotify.CantSend(c, site);
            if (cant != null) return "رقم واتساب Sellybot: " + cant;
            var phone = Offers.Norm(st == null ? null : st.OwnerPhone);
            if (phone == null) return "مفيش رقم واتساب لصاحب المتجر";
            if (WaOptOut.Has(c, site.Id, phone)) return "صاحب المتجر بعت «وقف» لرقم Sellybot";
            return null;
        }

        public static async Task<string> ToMerchant(SqlConnection c, StoreInfo st, string text, string idem)
        {
            var why = CantReach(c, st);
            if (why != null) return why;
            return await WaNotify.ToCustomer(c, Db.StoreBySlug(c, SiteBot.Slug), Offers.Norm(st.OwnerPhone), text, idem);
        }

        // auth.ashx signup, after the account is made: the welcome goes in the background. Never throws, never waits.
        public static void Welcome(int storeId)
        {
            try { HostingEnvironment.QueueBackgroundWorkItem(ct => SendWelcome(storeId)); }
            catch (Exception ex) { Log.Error(ex); }   // outside a hosted request (tests): nothing is sent
        }

        static async Task SendWelcome(int storeId)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(4));   // the sign-up's own answer goes first
                using (var c = Db.Open())
                {
                    if (!WelcomeOn(c)) return;
                    var st = Db.StoreById(c, storeId);
                    if (st == null || st.IsAdmin || st.ParentId.HasValue || string.IsNullOrEmpty(st.OwnerPhone)) return;
                    // once per account: the claim comes before the send
                    if (!Claim(c, storeId)) return;
                    var site = Db.StoreBySlug(c, SiteBot.Slug);
                    var phone = Offers.Norm(st.OwnerPhone);
                    string why = site == null ? "متجر Sellybot نفسه مش موجود" : phone == null ? "الرقم مش مظبوط" : null;
                    if (why == null && WaOptOut.Has(c, site.Id, phone)) why = "الرقم ده بعت «وقف» لرقم Sellybot";
                    bool told = false;   // «تجربتك المجانية بدأت» (PlanTell.TrialStarted) went already, with «ظبطهولي» in it
                    using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.StoreEvents WHERE StoreId=@s AND [Key]=@k", "@s", storeId, "@k", "sb-trial-start-" + storeId)) told = Convert.ToInt32(cmd.ExecuteScalar()) > 0;
                    if (why == null) why = await WaNotify.ToCustomer(c, site, phone, WelcomeBody(c, st.Name, Waits(st), !told), "sb-welcome-" + storeId);
                    if (why != null)
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.StoreSeen SET WelcomeNote=@n WHERE StoreId=@s", "@s", storeId, "@n", Cut(why, 300))) cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }
    }
}
