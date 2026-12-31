// Database access (SQL Server). Tables are created automatically on first use.
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;

namespace RiwaqChat
{
    public class StoreInfo
    {
        public int Id;
        public string Slug, Name, OwnerEmail, PasswordHash, Status, BotName, Welcome, Instructions, AllowedOrigins, BubbleStyle, BrandColor, ChatTitle, Suggestions, ShopifyDomain, ShopifyStatus;
        public DateTime? ShopifySyncedAt;
        // full Shopify connection (Admin API): shop = x.myshopify.com, secret is encrypted (Secrets.Protect)
        public string ShopifyShop, ShopifyClientId, ShopifySecret, ShopifyScopes;
        public bool ShopifyOrders;
        public int ShopifyWebhooks;
        // Sellybot's own Shopify app for this store (ShopifyApp.cs): the one the admin prepared, and whether the live link goes through it
        public bool ShopifyOAuth;
        public string ShopifyAppShop, ShopifyAppClientId, ShopifyAppSecret, ShopifyInstallLink, ShopifyAppState, ShopifyAppEmbed;
        // WhatsApp through Wapilot: instance = Wapilot's instance_uniquename, token is encrypted (Secrets.Protect),
        // hook key = the secret part of the webhook URL the owner pastes into Wapilot
        public string WaInstance, WaToken, WaHookKey, WaNumber, WaStatus;
        public bool WaEnabled;
        public DateTime? WaLastAt;
        public DateTime? WaUntil;          // the WhatsApp service (an add-on on any plan) runs until then (WaAccount.HasService)
        public DateTime? TrialAt;          // when the free trial started (FreeTrial.cs: null = a web sign-up that hasn't picked «المجانية» yet)
        public DateTime? TrialEndsAt;      // the admin moved its end («⏳ زوّد أيام التجربة», SuperAdmin.TrialExtend); null = TrialAt + its days
        public DateTime? TrialClockAt;     // when the trial's days started to count: the first WhatsApp / Messenger / Instagram / Telegram link (FreeTrial.Clock); null = still waiting
        public DateTime? WaFreeUntil;      // the free WhatsApp days (WaAccount.InFree): set once, when the first number is linked
        public string WaFreeNumber;        // the number that took them: one free try per number, on any store
        public bool CoOn;                  // ordering from the chat (Shopify draft orders)
        public string CoPay;               // "cod", "card" or "both"
        public bool OcOn, OcHooked;        // order confirmation on WhatsApp
        public string OcScope;             // "all" or "cod" (cash on delivery only)
        // EasyOrders (EasyOrders.cs): key = Public API key, encrypted (Secrets.Protect); mode "app" (install link) or "key" (pasted);
        // hook key = the secret part of our webhook URL; EoOcOn/EoOcScope = order confirmation on WhatsApp
        public string EoKey, EoMode, EoStoreId, EoUrl, EoStatus, EoOcScope, EoHookKey;
        public DateTime? EoSyncedAt, EoHookAt;
        public bool EoOrders, EoOcOn;
        // the delivery-day message on WhatsApp (Delivery.cs): DnOn/DnHooked for Shopify, EoDnOn for EasyOrders
        public bool DnOn, DnHooked, EoDnOn;
        // WooCommerce (WooCommerce.cs): key / secret = the REST key's two halves, encrypted; mode "app" (WooCommerce's approval page) or "key";
        // rest "json" | "route" (+ "-q": the key goes in the query string); hook key = our webhooks' secret (hashed: the one-click callback's key);
        // WooDnStatus = the store's status that means "out for delivery" (empty: found by its name)
        public string WooUrl, WooKey, WooSecret, WooMode, WooRest, WooStatus, WooOcScope, WooDnStatus, WooHookKey, WooHookIds, WooCurrency;
        public DateTime? WooSyncedAt, WooHookAt;
        public bool WooOrders, WooOcOn, WooDnOn;
        // Zid (Zid.cs): the shop's number there (null = not linked); the tokens are in dbo.ZidLinks
        public bool ShipFile;   // shipments from a company's file are in, and the plan has order tracking (ShipSheet.cs; set by PlanGate.Apply)
        public long? ZidShop; public bool ZidOrders; public string ZidUrl, ZidStatus, ZidCurrency; public DateTime? ZidSyncedAt; public bool SiteBubbleOff;   // the owner hid the chat bubble the app puts on his store (StoreBubble.cs)
        // Salla (Salla.cs): the same; the tokens are in dbo.SallaLinks
        public long? SallaShop; public bool SallaOrders; public string SallaUrl, SallaStatus, SallaCurrency; public DateTime? SallaSyncedAt;
        public bool AppOcOn; public string AppOcScope; public DateTime? AppOcAt;   // the order confirmation of the app platforms, Salla and Zid (AppConfirm.cs)
        public bool ExtInvOn = true, ExtShipOn = true;   // Shopify / EasyOrders / WooCommerce: the invoice after «1», «📦 اتشحن» (ExtInvoices.cs)
        // WhatsApp growth features: the owner's own number (report + handoff alerts), abandoned carts (Carts.cs),
        // «بلّغني لما يرجع» (Restock.cs), the weekly report (WeeklyReport.cs), handoff to the owner (Handoff.cs)
        public string OwnerPhone, CartCoupon;
        public bool CartOn, CartHooked, RestockOn, ReportOn, HandoffOn;
        public bool BcAsk;   // «ابعت عرض»: ask Messenger / Instagram customers for their WhatsApp number (Offers.cs)
        public int CartDelay;
        public DateTime? ReportAt;
        // more than one WhatsApp number (WaLines.cs): who holds the main number, how many numbers are paid for, the line the
        // owner's reports come from (0 = main); following up an unanswered confirmation (Followup.cs, hours, 0 = off);
        // the morning summary (WeeklyReport.cs)
        public string WaStaff;
        public int WaCount = 1, ReportLine, OcFollow = 3;
        public bool ReportDaily;
        public DateTime? ReportDayAt;
        // the store's own logo as its chat bubble (style "logo", StoreLogo.cs): when it was uploaded (0 = none), contain / cover
        public int LogoVer; public string LogoFit;
        public bool IsAdmin;
        public int MonthlyTokenLimit, DataVersion;
        // «عرض الشهرين» (the user, 2026-12-16: «6,000 رصيد واحد من يوم الاشتراك»): MonthlyTokenLimit is one balance for the plan's whole
        // period, counted from here; null = the balance is a month's, as on every other plan (and on the offer before that day)
        public DateTime? PoolFrom;
        public DateTime CreatedAt;
        // subscription (set by the super admin; no online payment): null PlanId = no plan (free / custom limit)
        public int? PlanId;
        public string PlanName;
        public DateTime? PlanEndsAt;
        // a move to a lower plan waits for the current one to end: then NextPlan runs for NextDays (Db.RollOverPlans)
        public int? NextPlanId;
        public string NextPlanName;
        public int NextDays;
        public int? ParentId;   // a second store of the same merchant: its main store (ShopBrands.cs)
        public StoreInfo Payer;   // set on loading a second store: the main store whose plan, trial and balance it uses (ShopBrands.Ride)
        public DateTime? SignedOutAt;   // every owner cookie given before it is ended (StoreApp.cs: other devices out, a new password)
        public DateTime? PausedAt; public string PausedBy, PauseWhy;   // «⏸️ إيقاف مؤقت» (Pause.cs): Status is 'suspended' meanwhile
        public DateTime? BotStopAt, BotStopTill;   // «وقّف ردود المساعد» (BotStop.cs)
        public string Biz;   // clinic / beauty / services (AdVisits.cs); null = a shop
        public string Cat;   // the same, and the kind of shop too: restaurant / fashion / accessories / supplements; null = not known
        public int QuietMin = QuietTime.Usual;   // how long the assistant stays out after the owner answers by hand (QuietTime.cs)
        public DateTime? DeleteAskedAt; // the owner asked for the account to be deleted (StoreApp.cs); the admin deletes it (StoreWipe.cs)
    }

    public class UsageInfo
    {
        public int Messages;
        public long InputTokens, CacheReadTokens, CacheWriteTokens, OutputTokens;
        // Cost-weighted tokens (Haiku price ratios): cache writes cost 1.25x, cache reads 0.1x, output 5x an input token.
        public long Weighted { get { return InputTokens + (long)(CacheWriteTokens * 1.25) + (long)(CacheReadTokens * 0.1) + OutputTokens * 5; } }
    }

    // Database space: a configured limit (DbCapacityMB, from the hosting control panel) plus detection of "database full" errors.
    public static class Storage
    {
        public const string FullMessage = "⚠️ مساحة التخزين على السيرفر خلصت، فمش هنقدر نحفظ داتا جديدة دلوقتي. امسح ملفات قديمة مش محتاجها، أو كلّم إدارة الموقع عشان يزوّدوا المساحة.";
        public const string NearlyFullMessage = "⚠️ مساحة التخزين على السيرفر مش هتكفي الملف ده. جرّب ملف أصغر، أو امسح ملفات قديمة، أو كلّم إدارة الموقع.";
        static double cachedUsed = -1;
        static DateTime cachedAt = DateTime.MinValue;

        public static long CapacityMB { get { long v; return long.TryParse(Web.Setting("DbCapacityMB", "0"), out v) ? v : 0; } }

        // Space used by the data in this database, in MB (cached for a minute).
        public static double UsedMB(SqlConnection c, bool fresh = false)
        {
            if (!fresh && cachedUsed >= 0 && DateTime.UtcNow - cachedAt < TimeSpan.FromMinutes(1)) return cachedUsed;
            double mb;
            try
            {
                using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(CAST(FILEPROPERTY(name,'SpaceUsed') AS BIGINT)),0) * 8.0 / 1024 FROM sys.database_files WHERE type = 0"))
                    mb = Convert.ToDouble(cmd.ExecuteScalar());
            }
            catch
            {
                using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(CAST(DATALENGTH(Content) AS BIGINT)),0) / 1048576.0 FROM dbo.KnowledgeItems"))
                    mb = Convert.ToDouble(cmd.ExecuteScalar());
            }
            cachedUsed = mb; cachedAt = DateTime.UtcNow;
            return mb;
        }

        public static int Percent(SqlConnection c)
        {
            var cap = CapacityMB;
            return cap <= 0 ? -1 : (int)Math.Min(100, Math.Round(UsedMB(c) * 100 / cap));
        }

        // null = there is room; otherwise a message for the user. Arabic text is stored as 2 bytes per character (+ index overhead).
        public static string CheckRoom(SqlConnection c, long newChars)
        {
            var cap = CapacityMB;
            if (cap <= 0) return null;
            double used = UsedMB(c, fresh: true);
            double adding = newChars * 2.2 / 1048576.0;
            if (used >= cap * 0.98) return FullMessage;
            if (used + adding > cap * 0.98) return NearlyFullMessage;
            return null;
        }

        // SQL Server errors that mean "no more space": filegroup full, log full, size quota, disk full.
        public static bool IsFull(Exception ex)
        {
            var sql = ex as SqlException;
            if (sql == null) return false;
            foreach (SqlError e in sql.Errors)
            {
                if (e.Number == 1101 || e.Number == 1105 || e.Number == 9002 || e.Number == 1827 || e.Number == 5149 || e.Number == 1133) return true;
                var m = (e.Message ?? "").ToLowerInvariant();
                if (m.Contains("quota") || m.Contains("disk is full") || m.Contains("not enough space")) return true;
            }
            return false;
        }
    }

    public static class Db
    {
        static readonly object Lock = new object();
        static bool ensured;

        static string Cs
        {
            get { var c = ConfigurationManager.ConnectionStrings["ChatDb"]; return c == null ? null : c.ConnectionString; }
        }

        public static bool Configured { get { var cs = Cs; return !string.IsNullOrEmpty(cs) && !cs.Contains("PUT-"); } }

        public static SqlConnection Open()
        {
            var c = new SqlConnection(Cs);
            c.Open();
            if (!ensured)
            {
                lock (Lock)
                {
                    if (!ensured) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); ensured = true; try { Shops.Ensure(c); try { RentGift.Ensure(c); } catch (Exception ex) { Log.Error(ex); } PlanGate.Seed(c); Billing.EnsurePriceLocks(c); Billing.EnsureContactNumber(c); Billing.EnsureContactNumber2(c); try { Billing.EnsurePayInfoRef(c); } catch (Exception ex) { Log.Error(ex); } try { WaTrace.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { PdfReads.Ensure(c); PdfKept.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { SellyAds.Ensure(c); AdVisits.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { Funnel.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { FreeTrial.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { AppNotify.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { WaSignup.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { SellyWelcome.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { SlugChange.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { AiConnect.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { WaRate.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { OwnerFiles.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { MetaPull.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { WaTicket.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { MerchantHello.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { SellyReviews.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { TrialCalls.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { WaVerify.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { CrmPlus.Ensure(c); } catch (Exception ex) { Log.Error(ex); } AdminApp.Ensure(c); StoreApp.Ensure(c); Pause.Ensure(c); QuietTime.Ensure(c); BotStop.Ensure(c); PlanCoupons.Ensure(c); XPay.Ensure(c); try { MetaPosts.Ensure(c); } catch (Exception ex) { Log.Error(ex); } StoreEvents.Ensure(c); MerchantReach.Ensure(c); SiteBot.Ensure(c); try { Gaps.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { Serials.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { Conflicts.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { Stats.Ensure(c); } catch (Exception ex) { Log.Error(ex); } try { Browse.Ensure(c); } catch (Exception ex) { Log.Error(ex); } ShopDemo.Start(); StatsDemo.Start(); } finally { Jobs.Start(); AdminLive.Start(); StoreLive.Start(); } }
                }
            }
            return c;
        }

        public static SqlCommand Cmd(SqlConnection c, string sql, params object[] nameValuePairs)
        {
            var cmd = new SqlCommand(sql, c);
            for (int i = 0; i + 1 < nameValuePairs.Length; i += 2)
                cmd.Parameters.AddWithValue((string)nameValuePairs[i], nameValuePairs[i + 1] ?? DBNull.Value);
            return cmd;
        }

        public static string Month { get { return DateTime.UtcNow.ToString("yyyy-MM"); } }

        public static StoreInfo StoreBySlug(SqlConnection c, string slug)
        {
            var s = OneStore(c, "WHERE Slug=@v", slug);
            if (s != null || !SlugChange.Ready || string.IsNullOrEmpty(slug)) return s;
            // an id the store had before «غيّر لينك الشات» (SlugChange.cs): the old links, codes and webhooks still reach it
            return OneStore(c, "WHERE Id=(SELECT StoreId FROM dbo.StoreSlugs WHERE OldSlug=@v)", slug);
        }
        public static StoreInfo StoreById(SqlConnection c, int id) { return OneStore(c, "WHERE Id=@v", id); }
        public static StoreInfo StoreByEmail(SqlConnection c, string email) { return OneStore(c, "WHERE OwnerEmail=@v", email); }

        static StoreInfo OneStore(SqlConnection c, string where, object v, bool rolled = false)
        {
            StoreInfo s;
            using (var cmd = Cmd(c, "SELECT TOP 1 * FROM dbo.Stores " + where, "@v", v))
            using (var r = cmd.ExecuteReader())
                s = r.Read() ? ReadStore(r) : null;
            // a scheduled lower plan whose turn has come: switch first, so every check sees the plan that runs now
            if (!rolled && s != null && s.NextPlanId.HasValue && s.PlanEndsAt.HasValue && s.PlanEndsAt.Value <= DateTime.UtcNow)
            {
                RollOverPlans(c);
                return OneStore(c, where, v, true);
            }
            if (s != null && s.ParentId.HasValue) ShopBrands.Ride(c, s);   // a second store: the main store's plan (ShopBrands.cs)
            return s;
        }

        // Starts every scheduled plan (Stores.Next*) whose current plan has ended. The new period starts where the old one ended.
        public static void RollOverPlans(SqlConnection c)
        {
            // a plan with one balance for its whole period (Stores.PoolFrom), starting or ending here: what was used so far isn't the new plan's
            using (var cmd = Cmd(c, @"MERGE dbo.PlanUsageBase WITH (HOLDLOCK) AS b
USING (SELECT g.Id AS StoreId, ISNULL(u.Messages,0) AS Messages, ISNULL(u.InputTokens,0) AS InputTokens, ISNULL(u.CacheReadTokens,0) AS CacheReadTokens,
         ISNULL(u.CacheWriteTokens,0) AS CacheWriteTokens, ISNULL(u.OutputTokens,0) AS OutputTokens
       FROM dbo.Stores s JOIN dbo.Stores g ON g.Id = s.Id OR g.ParentId = s.Id   -- the merchant's other stores ride the plan (ShopBrands.Ride)
       LEFT JOIN dbo.Plans p ON p.Id = s.NextPlanId LEFT JOIN dbo.UsageMonthly u ON u.StoreId = g.Id AND u.Month = @m
       WHERE s.NextPlanId IS NOT NULL AND s.PlanEndsAt <= SYSUTCDATETIME() AND (s.PoolFrom IS NOT NULL OR p.OncePerStore = 1)) AS x ON b.StoreId = x.StoreId AND b.Month = @m
WHEN MATCHED THEN UPDATE SET Messages=x.Messages, InputTokens=x.InputTokens, CacheReadTokens=x.CacheReadTokens, CacheWriteTokens=x.CacheWriteTokens, OutputTokens=x.OutputTokens, At=SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT (StoreId, Month, Messages, InputTokens, CacheReadTokens, CacheWriteTokens, OutputTokens)
     VALUES (x.StoreId, @m, x.Messages, x.InputTokens, x.CacheReadTokens, x.CacheWriteTokens, x.OutputTokens);", "@m", Month)) cmd.ExecuteNonQuery();
            using (var cmd = Cmd(c, @"UPDATE s SET PlanId = s.NextPlanId, PlanName = s.NextPlanName, PlanEndsAt = DATEADD(DAY, s.NextDays, s.PlanEndsAt),
                                             MonthlyTokenLimit = ISNULL(p.TokenLimit, s.MonthlyTokenLimit), PoolFrom = CASE WHEN p.OncePerStore = 1 THEN SYSUTCDATETIME() END,
                                             NextPlanId = NULL, NextPlanName = NULL, NextDays = NULL
                                      FROM dbo.Stores s LEFT JOIN dbo.Plans p ON p.Id = s.NextPlanId
                                      WHERE s.NextPlanId IS NOT NULL AND s.PlanEndsAt <= SYSUTCDATETIME()")) cmd.ExecuteNonQuery();
        }

        public static List<StoreInfo> AllStores(SqlConnection c)
        {
            RollOverPlans(c);
            var list = new List<StoreInfo>();
            using (var cmd = Cmd(c, "SELECT * FROM dbo.Stores ORDER BY CreatedAt"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add(ReadStore(r));
            ShopBrands.RideAll(list);   // second stores: their main store's plan
            return list;
        }

        internal static StoreInfo ReadStore(IDataRecord r)
        {
            return new StoreInfo
            {
                Id = (int)r["Id"],
                Slug = (string)r["Slug"],
                Name = (string)r["Name"],
                OwnerEmail = (string)r["OwnerEmail"],
                PasswordHash = (string)r["PasswordHash"],
                IsAdmin = (bool)r["IsAdmin"],
                Status = (string)r["Status"],
                BotName = (string)r["BotName"],
                Welcome = r["Welcome"] as string,
                Instructions = r["Instructions"] as string,
                AllowedOrigins = r["AllowedOrigins"] as string,
                BubbleStyle = r["BubbleStyle"] as string ?? "classic",
                BrandColor = r["BrandColor"] as string ?? "#e8774a",
                ChatTitle = r["ChatTitle"] as string,
                ShopifyDomain = r["ShopifyDomain"] as string,
                ShopifyStatus = r["ShopifyStatus"] as string,
                ShopifySyncedAt = r["ShopifySyncedAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["ShopifySyncedAt"], DateTimeKind.Utc),
                ShopifyShop = r["ShopifyShop"] as string,
                ShopifyClientId = r["ShopifyClientId"] as string,
                ShopifySecret = r["ShopifySecret"] as string,
                ShopifyScopes = r["ShopifyScopes"] as string,
                ShopifyOrders = r["ShopifyOrders"] is bool && (bool)r["ShopifyOrders"],
                ShopifyWebhooks = r["ShopifyWebhooks"] is int ? (int)r["ShopifyWebhooks"] : 0,
                ShopifyOAuth = r["ShopifyOAuth"] is bool && (bool)r["ShopifyOAuth"],
                ShopifyAppShop = r["ShopifyAppShop"] as string, ShopifyAppClientId = r["ShopifyAppClientId"] as string, ShopifyAppSecret = r["ShopifyAppSecret"] as string,
                ShopifyInstallLink = r["ShopifyInstallLink"] as string, ShopifyAppState = r["ShopifyAppState"] as string, ShopifyAppEmbed = r["ShopifyAppEmbed"] as string,
                WaInstance = r["WaInstance"] as string,
                WaToken = r["WaToken"] as string,
                WaHookKey = r["WaHookKey"] as string,
                WaNumber = r["WaNumber"] as string,
                WaStatus = r["WaStatus"] as string,
                WaEnabled = r["WaEnabled"] is bool && (bool)r["WaEnabled"],
                WaLastAt = r["WaLastAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["WaLastAt"], DateTimeKind.Utc),
                WaUntil = r["WaUntil"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["WaUntil"], DateTimeKind.Utc),
                WaFreeUntil = r["WaFreeUntil"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["WaFreeUntil"], DateTimeKind.Utc),
                WaFreeNumber = r["WaFreeNumber"] as string,
                CoOn = r["CoOn"] is bool && (bool)r["CoOn"],
                CoPay = r["CoPay"] as string ?? "cod",
                OcOn = r["OcOn"] is bool && (bool)r["OcOn"],
                OcScope = r["OcScope"] as string ?? "all",
                OcHooked = r["OcHooked"] is bool && (bool)r["OcHooked"],
                EoKey = r["EoKey"] as string,
                EoMode = r["EoMode"] as string,
                EoStoreId = r["EoStoreId"] as string,
                EoUrl = r["EoUrl"] as string,
                EoStatus = r["EoStatus"] as string,
                EoSyncedAt = r["EoSyncedAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["EoSyncedAt"], DateTimeKind.Utc),
                EoOrders = r["EoOrders"] is bool && (bool)r["EoOrders"],
                EoOcOn = r["EoOcOn"] is bool && (bool)r["EoOcOn"],
                DnOn = r["DnOn"] is bool && (bool)r["DnOn"],
                DnHooked = r["DnHooked"] is bool && (bool)r["DnHooked"],
                EoDnOn = r["EoDnOn"] is bool && (bool)r["EoDnOn"],
                OwnerPhone = r["OwnerPhone"] as string,
                CartOn = r["CartOn"] is bool && (bool)r["CartOn"],
                CartDelay = r["CartDelay"] is int ? (int)r["CartDelay"] : 60,
                CartCoupon = r["CartCoupon"] as string,
                CartHooked = r["CartHooked"] is bool && (bool)r["CartHooked"],
                RestockOn = r["RestockOn"] is bool && (bool)r["RestockOn"],
                ReportOn = r["ReportOn"] is bool && (bool)r["ReportOn"],
                ReportAt = r["ReportAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["ReportAt"], DateTimeKind.Utc),
                HandoffOn = r["HandoffOn"] is bool && (bool)r["HandoffOn"],
                WaStaff = r["WaStaff"] as string,
                WaCount = r["WaCount"] is int ? Math.Max(1, (int)r["WaCount"]) : 1,
                ReportLine = r["ReportLine"] is int ? (int)r["ReportLine"] : 0,
                OcFollow = r["OcFollow"] is int ? (int)r["OcFollow"] : 3,
                ReportDaily = r["ReportDaily"] is bool && (bool)r["ReportDaily"],
                ReportDayAt = r["ReportDayAt"] is DateTime ? DateTime.SpecifyKind((DateTime)r["ReportDayAt"], DateTimeKind.Utc) : (DateTime?)null,
                BcAsk = r["BcAsk"] is bool && (bool)r["BcAsk"],
                LogoVer = r["LogoVer"] is int ? (int)r["LogoVer"] : 0,
                LogoFit = r["LogoFit"] as string,
                EoOcScope = r["EoOcScope"] as string ?? "all",
                EoHookKey = r["EoHookKey"] as string,
                EoHookAt = r["EoHookAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["EoHookAt"], DateTimeKind.Utc),
                SallaShop = r["SallaShop"] as long?, SallaOrders = r["SallaShop"] is long, SallaUrl = r["SallaUrl"] as string, SallaStatus = r["SallaStatus"] as string, SallaCurrency = r["SallaCurrency"] as string,
                SallaSyncedAt = r["SallaSyncedAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["SallaSyncedAt"], DateTimeKind.Utc),
                AppOcOn = r["AppOcOn"] is bool && (bool)r["AppOcOn"], AppOcScope = r["AppOcScope"] as string ?? "cod", AppOcAt = r["AppOcAt"] as DateTime?,
                SiteBubbleOff = r["SiteBubbleOff"] is bool && (bool)r["SiteBubbleOff"], ZidShop = r["ZidShop"] as long?, ZidOrders = r["ZidShop"] is long, ZidUrl = r["ZidUrl"] as string, ZidStatus = r["ZidStatus"] as string, ZidCurrency = r["ZidCurrency"] as string,
                ZidSyncedAt = r["ZidSyncedAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["ZidSyncedAt"], DateTimeKind.Utc),
                WooUrl = r["WooUrl"] as string, WooKey = r["WooKey"] as string, WooSecret = r["WooSecret"] as string, WooMode = r["WooMode"] as string,
                WooRest = r["WooRest"] as string, WooStatus = r["WooStatus"] as string, WooOcScope = r["WooOcScope"] as string ?? "all",
                WooDnStatus = r["WooDnStatus"] as string, WooHookKey = r["WooHookKey"] as string, WooHookIds = r["WooHookIds"] as string, WooCurrency = r["WooCurrency"] as string,
                WooSyncedAt = r["WooSyncedAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["WooSyncedAt"], DateTimeKind.Utc),
                WooHookAt = r["WooHookAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["WooHookAt"], DateTimeKind.Utc),
                ExtInvOn = !(r["ExtInvOn"] is bool) || (bool)r["ExtInvOn"], ExtShipOn = !(r["ExtShipOn"] is bool) || (bool)r["ExtShipOn"],
                WooOrders = r["WooOrders"] is bool && (bool)r["WooOrders"], WooOcOn = r["WooOcOn"] is bool && (bool)r["WooOcOn"], WooDnOn = r["WooDnOn"] is bool && (bool)r["WooDnOn"],
                Suggestions = r["Suggestions"] as string,
                MonthlyTokenLimit = (int)r["MonthlyTokenLimit"],
                DataVersion = (int)r["DataVersion"],
                CreatedAt = (DateTime)r["CreatedAt"],
                PlanId = r["PlanId"] is int ? (int)r["PlanId"] : (int?)null,
                PlanName = r["PlanName"] as string,
                PlanEndsAt = r["PlanEndsAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["PlanEndsAt"], DateTimeKind.Utc),
                NextPlanId = r["NextPlanId"] is int ? (int)r["NextPlanId"] : (int?)null,
                NextPlanName = r["NextPlanName"] as string,
                NextDays = r["NextDays"] is int ? (int)r["NextDays"] : 0,
                PoolFrom = StoreApp.When(r, "PoolFrom"),
                ParentId = ShopBrands.Parent(r),
                TrialAt = StoreApp.When(r, "TrialAt"), TrialEndsAt = StoreApp.When(r, "TrialEndsAt"), TrialClockAt = StoreApp.When(r, "TrialClockAt"),
                SignedOutAt = StoreApp.When(r, "SignedOutAt"), DeleteAskedAt = StoreApp.When(r, "DeleteAskedAt"),
                PausedAt = StoreApp.When(r, "PausedAt"), PausedBy = StoreApp.Str(r, "PausedBy"), PauseWhy = StoreApp.Str(r, "PauseWhy"),
                BotStopAt = StoreApp.When(r, "BotStopAt"), BotStopTill = StoreApp.When(r, "BotStopTill"),
                QuietMin = QuietTime.Read(r), Biz = AdVisits.Read(r), Cat = AdVisits.ReadAny(r),
            };
        }

        public static UsageInfo Usage(SqlConnection c, int storeId, string month)
        {
            using (var cmd = Cmd(c, "SELECT * FROM dbo.UsageMonthly WHERE StoreId=@s AND Month=@m", "@s", storeId, "@m", month))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return new UsageInfo();
                return new UsageInfo
                {
                    Messages = (int)r["Messages"],
                    InputTokens = (long)r["InputTokens"],
                    CacheReadTokens = (long)r["CacheReadTokens"],
                    CacheWriteTokens = (long)r["CacheWriteTokens"],
                    OutputTokens = (long)r["OutputTokens"],
                };
            }
        }

        // This month on the store's plan: the month's usage less what was used before the plan started this month (PlanUsageBase:
        // the trial's messages don't count on the plan). Whatever counts against a plan's limit reads this; cost reports read Usage.
        public static UsageInfo PlanUsage(SqlConnection c, int storeId) { DateTime? at; return PlanUsage(c, storeId, out at); }
        // A merchant's stores share the main store's plan (ShopBrands.Ride, 2026-12-28): its balance counts every store in the group, so
        // a second store reads the same numbers as the main one. A store alone: its own rows, as before.
        public static UsageInfo PlanUsage(SqlConnection c, int storeId, out DateTime? since)
        {
            since = null; DateTime? pool = null; string from = Month; int main = storeId;
            using (var cmd = Cmd(c, "SELECT ISNULL(ParentId, Id) FROM dbo.Stores WHERE Id=@s", "@s", storeId)) { var v = cmd.ExecuteScalar(); if (v is int) main = (int)v; }
            const string group = "StoreId IN (SELECT Id FROM dbo.Stores WHERE Id=@s OR ParentId=@s)";
            using (var cmd = Cmd(c, "SELECT PoolFrom FROM dbo.Stores WHERE Id=@s", "@s", main)) { var v = cmd.ExecuteScalar(); if (v is DateTime) pool = DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc); }
            UsageInfo u;
            // this month, or (one balance for the whole period) every month since the plan started, less what was used before it in its first month
            if (pool != null) { since = pool; from = pool.Value.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture); }
            using (var cmd = Cmd(c, @"SELECT ISNULL(SUM(Messages),0), ISNULL(SUM(InputTokens),0), ISNULL(SUM(CacheReadTokens),0), ISNULL(SUM(CacheWriteTokens),0), ISNULL(SUM(OutputTokens),0)
                                      FROM dbo.UsageMonthly WHERE " + group + (pool == null ? " AND Month=@f" : " AND Month>=@f"), "@s", main, "@f", from))
            using (var r = cmd.ExecuteReader())
            { r.Read(); u = new UsageInfo { Messages = Convert.ToInt32(r[0]), InputTokens = Convert.ToInt64(r[1]), CacheReadTokens = Convert.ToInt64(r[2]), CacheWriteTokens = Convert.ToInt64(r[3]), OutputTokens = Convert.ToInt64(r[4]) }; }
            using (var cmd = Cmd(c, @"SELECT COUNT(*), ISNULL(SUM(Messages),0), ISNULL(SUM(InputTokens),0), ISNULL(SUM(CacheReadTokens),0), ISNULL(SUM(CacheWriteTokens),0), ISNULL(SUM(OutputTokens),0),
                                      MAX(CASE WHEN StoreId=@s THEN At END) FROM dbo.PlanUsageBase WHERE " + group + " AND Month=@m", "@s", main, "@m", from))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read() || Convert.ToInt32(r[0]) == 0) return u;
                if (pool == null && r[6] is DateTime) since = DateTime.SpecifyKind((DateTime)r[6], DateTimeKind.Utc);
                return new UsageInfo
                {
                    Messages = Math.Max(0, u.Messages - Convert.ToInt32(r[1])),
                    InputTokens = Math.Max(0, u.InputTokens - Convert.ToInt64(r[2])),
                    CacheReadTokens = Math.Max(0, u.CacheReadTokens - Convert.ToInt64(r[3])),
                    CacheWriteTokens = Math.Max(0, u.CacheWriteTokens - Convert.ToInt64(r[4])),
                    OutputTokens = Math.Max(0, u.OutputTokens - Convert.ToInt64(r[5])),
                };
            }
        }

        public static void AddUsage(SqlConnection c, int storeId, int messages, long input, long cacheRead, long cacheWrite, long output)
        {
            const string sql = @"
MERGE dbo.UsageMonthly AS t
USING (SELECT @s AS StoreId, @m AS Month) AS src ON t.StoreId = src.StoreId AND t.Month = src.Month
WHEN MATCHED THEN UPDATE SET Messages = Messages + @n, InputTokens = InputTokens + @i, CacheReadTokens = CacheReadTokens + @cr,
     CacheWriteTokens = CacheWriteTokens + @cw, OutputTokens = OutputTokens + @o
WHEN NOT MATCHED THEN INSERT (StoreId, Month, Messages, InputTokens, CacheReadTokens, CacheWriteTokens, OutputTokens)
     VALUES (@s, @m, @n, @i, @cr, @cw, @o);
-- answers and cost-weighted units per day (UTC): the weekly report counts the answers, «المكسب والتكلفة» the daily spend
MERGE dbo.UsageDaily AS d USING (SELECT @s AS StoreId, CAST(SYSUTCDATETIME() AS DATE) AS Day) AS x ON d.StoreId = x.StoreId AND d.Day = x.Day
WHEN MATCHED THEN UPDATE SET Messages = Messages + @n, Units = Units + @w
WHEN NOT MATCHED THEN INSERT (StoreId, Day, Messages, Units) VALUES (@s, x.Day, @n, @w);";
            long weighted = new UsageInfo { InputTokens = input, CacheReadTokens = cacheRead, CacheWriteTokens = cacheWrite, OutputTokens = output }.Weighted;
            using (var cmd = Cmd(c, sql, "@s", storeId, "@m", Month, "@n", messages, "@i", input, "@cr", cacheRead, "@cw", cacheWrite, "@o", output, "@w", weighted))
                cmd.ExecuteNonQuery();
            if (input + output > 0) AiWatch.Ok(c);   // Claude answered: a refusal the admin was told about is over
        }

        public static void BumpVersion(SqlConnection c, int storeId)
        {
            using (var cmd = Cmd(c, "UPDATE dbo.Stores SET DataVersion = DataVersion + 1 WHERE Id=@s", "@s", storeId)) cmd.ExecuteNonQuery();
        }

        const string Schema = @"
IF OBJECT_ID('dbo.Stores') IS NULL
BEGIN
  CREATE TABLE dbo.Stores(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Slug NVARCHAR(40) NOT NULL UNIQUE,
    Name NVARCHAR(100) NOT NULL,
    OwnerEmail NVARCHAR(200) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(300) NOT NULL,
    IsAdmin BIT NOT NULL DEFAULT 0,
    Status NVARCHAR(20) NOT NULL DEFAULT 'active',
    BotName NVARCHAR(50) NOT NULL DEFAULT N'',
    Welcome NVARCHAR(600) NULL,
    Instructions NVARCHAR(MAX) NULL,
    AllowedOrigins NVARCHAR(1000) NULL,
    MonthlyTokenLimit INT NOT NULL DEFAULT 300000,
    DataVersion INT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
END
IF OBJECT_ID('dbo.KnowledgeItems') IS NULL
BEGIN
  CREATE TABLE dbo.KnowledgeItems(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Title NVARCHAR(200) NOT NULL,
    SourceType NVARCHAR(10) NOT NULL,
    FileName NVARCHAR(260) NULL,
    Content NVARCHAR(MAX) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_KnowledgeItems_Store ON dbo.KnowledgeItems(StoreId);
END
IF OBJECT_ID('dbo.UsageMonthly') IS NULL
BEGIN
  CREATE TABLE dbo.UsageMonthly(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Month CHAR(7) NOT NULL,
    Messages INT NOT NULL DEFAULT 0,
    InputTokens BIGINT NOT NULL DEFAULT 0,
    CacheReadTokens BIGINT NOT NULL DEFAULT 0,
    CacheWriteTokens BIGINT NOT NULL DEFAULT 0,
    OutputTokens BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY(StoreId, Month));
END
IF COL_LENGTH('dbo.Stores', 'BubbleStyle') IS NULL ALTER TABLE dbo.Stores ADD BubbleStyle NVARCHAR(20) NOT NULL CONSTRAINT DF_Stores_BubbleStyle DEFAULT 'classic';
IF EXISTS (SELECT 1 FROM sys.default_constraints WHERE name='DF_Stores_BubbleStyle' AND definition LIKE '%bear%')   -- new stores start with «كلاسيك», not the bear (the user, 2026-12-17)
BEGIN ALTER TABLE dbo.Stores DROP CONSTRAINT DF_Stores_BubbleStyle; ALTER TABLE dbo.Stores ADD CONSTRAINT DF_Stores_BubbleStyle DEFAULT 'classic' FOR BubbleStyle; END
IF COL_LENGTH('dbo.Stores', 'BrandColor') IS NULL ALTER TABLE dbo.Stores ADD BrandColor NVARCHAR(9) NOT NULL CONSTRAINT DF_Stores_BrandColor DEFAULT '#e8774a';
IF COL_LENGTH('dbo.Stores', 'ChatTitle') IS NULL ALTER TABLE dbo.Stores ADD ChatTitle NVARCHAR(80) NULL;
IF COL_LENGTH('dbo.Stores', 'Suggestions') IS NULL ALTER TABLE dbo.Stores ADD Suggestions NVARCHAR(400) NULL;
IF COL_LENGTH('dbo.Stores', 'ShopifyDomain') IS NULL ALTER TABLE dbo.Stores ADD ShopifyDomain NVARCHAR(200) NULL, ShopifySyncedAt DATETIME2 NULL, ShopifyStatus NVARCHAR(400) NULL;
IF COL_LENGTH('dbo.Stores', 'ShopifyShop') IS NULL ALTER TABLE dbo.Stores ADD ShopifyShop NVARCHAR(200) NULL, ShopifyClientId NVARCHAR(100) NULL, ShopifySecret NVARCHAR(1000) NULL,
  ShopifyScopes NVARCHAR(600) NULL, ShopifyOrders BIT NOT NULL CONSTRAINT DF_Stores_ShopifyOrders DEFAULT 0, ShopifyWebhooks INT NOT NULL CONSTRAINT DF_Stores_ShopifyWebhooks DEFAULT 0;
-- WhatsApp (Wapilot): the connection on the store, and the conversation per customer (the bot needs the history; WhatsApp doesn't send it)
IF COL_LENGTH('dbo.Stores', 'WaInstance') IS NULL ALTER TABLE dbo.Stores ADD WaInstance NVARCHAR(100) NULL, WaToken NVARCHAR(1000) NULL, WaHookKey NVARCHAR(64) NULL,
  WaNumber NVARCHAR(60) NULL, WaStatus NVARCHAR(400) NULL, WaEnabled BIT NOT NULL CONSTRAINT DF_Stores_WaEnabled DEFAULT 0, WaLastAt DATETIME2 NULL;
IF OBJECT_ID('dbo.WaMessages') IS NULL
BEGIN
  CREATE TABLE dbo.WaMessages(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    ChatId NVARCHAR(100) NOT NULL,
    FromCustomer BIT NOT NULL,
    Body NVARCHAR(4000) NOT NULL,
    MsgId NVARCHAR(150) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_WaMessages_Chat ON dbo.WaMessages(StoreId, ChatId, Id);
  -- Wapilot may deliver the same message twice: answer it once
  CREATE UNIQUE INDEX UX_WaMessages_MsgId ON dbo.WaMessages(StoreId, MsgId) WHERE MsgId IS NOT NULL;
END
-- the WhatsApp service (WaAccount.HasService): an add-on on any plan, paid by the month; WhatsApp works while WaUntil is ahead
IF COL_LENGTH('dbo.Stores', 'WaUntil') IS NULL ALTER TABLE dbo.Stores ADD WaUntil DATETIME2 NULL;
-- the free WhatsApp days (WaAccount.InFree, 2026-11-29): from the first linked number, once per store and once per number.
-- WaFreeSent: 1 = the owner was told they end soon, 2 = told they ended
IF COL_LENGTH('dbo.Stores', 'WaFreeUntil') IS NULL ALTER TABLE dbo.Stores ADD WaFreeUntil DATETIME2 NULL, WaFreeNumber NVARCHAR(40) NULL, WaFreeSent TINYINT NOT NULL CONSTRAINT DF_Stores_WaFreeSent DEFAULT 0;
-- Order confirmation on WhatsApp: a new Shopify order -> a message to the customer; their answer confirms it or cancels it in Shopify
IF COL_LENGTH('dbo.Stores', 'OcOn') IS NULL ALTER TABLE dbo.Stores ADD OcOn BIT NOT NULL CONSTRAINT DF_Stores_OcOn DEFAULT 0,
  OcScope NVARCHAR(10) NOT NULL CONSTRAINT DF_Stores_OcScope DEFAULT 'all', OcHooked BIT NOT NULL CONSTRAINT DF_Stores_OcHooked DEFAULT 0;
IF OBJECT_ID('dbo.OrderConfirms') IS NULL
BEGIN
  CREATE TABLE dbo.OrderConfirms(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    OrderId BIGINT NOT NULL,
    OrderName NVARCHAR(40) NOT NULL,
    Customer NVARCHAR(100) NULL,
    Phone NVARCHAR(20) NULL,
    Total NVARCHAR(40) NULL,
    Status NVARCHAR(12) NOT NULL,          -- pending / confirmed / cancelled / failed / skipped
    Note NVARCHAR(300) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    AnsweredAt DATETIME2 NULL);
  CREATE UNIQUE INDEX UX_OrderConfirms_Order ON dbo.OrderConfirms(StoreId, OrderId);   -- Shopify may deliver a webhook twice
  CREATE INDEX IX_OrderConfirms_Pending ON dbo.OrderConfirms(StoreId, Status, Id);
END
-- Delivery-day message on WhatsApp (Delivery.cs): an order goes out for delivery -> the courier is coming, have the cash ready
IF COL_LENGTH('dbo.Stores', 'DnOn') IS NULL ALTER TABLE dbo.Stores ADD DnOn BIT NOT NULL CONSTRAINT DF_Stores_DnOn DEFAULT 0,
  DnHooked BIT NOT NULL CONSTRAINT DF_Stores_DnHooked DEFAULT 0, EoDnOn BIT NOT NULL CONSTRAINT DF_Stores_EoDnOn DEFAULT 0;
IF OBJECT_ID('dbo.DeliveryNotices') IS NULL
BEGIN
  CREATE TABLE dbo.DeliveryNotices(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Source NVARCHAR(10) NOT NULL,          -- shopify / eo
    OrderId NVARCHAR(64) NOT NULL,
    OrderName NVARCHAR(40) NULL, Customer NVARCHAR(100) NULL, Phone NVARCHAR(20) NULL, Due NVARCHAR(40) NULL,
    Status NVARCHAR(12) NOT NULL,          -- sent / failed / skipped
    Note NVARCHAR(300) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_DeliveryNotices_Order ON dbo.DeliveryNotices(StoreId, Source, OrderId);   -- one message per order
  CREATE INDEX IX_DeliveryNotices_Store ON dbo.DeliveryNotices(StoreId, Source, Id);
END
IF OBJECT_ID('dbo.Migrations') IS NULL CREATE TABLE dbo.Migrations(Name NVARCHAR(100) NOT NULL PRIMARY KEY, RanAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'drop-default-bot-name')
BEGIN
  -- The chat used to call every assistant N'دبدوب' by default; stores now speak with their own name.
  UPDATE dbo.Stores SET BotName = N'' WHERE BotName = N'دبدوب';
  UPDATE dbo.Stores SET Welcome = REPLACE(Welcome, N'أنا **دبدوب** 🐻، ', N'') WHERE CHARINDEX(N'أنا **دبدوب** 🐻، ', Welcome) > 0;
  UPDATE dbo.Stores SET DataVersion = DataVersion + 1;
  INSERT INTO dbo.Migrations(Name) VALUES ('drop-default-bot-name');
END
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'riwaq-suggestions')
BEGIN
  -- Suggested questions used to be built into the chat; Riwaq keeps the ones it had.
  -- Run as its own statement: the column is added in this same batch, so a direct UPDATE would not compile.
  DECLARE @riwaqQ NVARCHAR(400) = N'عندي بقع عرق في القميص، أستخدم إيه؟ 👕' + NCHAR(10) + N'بكام ملمع الأخشاب؟ 🪵' + NCHAR(10) + N'الشحن بكام؟ 🚚';
  EXEC sp_executesql N'UPDATE dbo.Stores SET Suggestions = @q WHERE Slug = ''riwaq'' AND Suggestions IS NULL;', N'@q NVARCHAR(400)', @q = @riwaqQ;
  INSERT INTO dbo.Migrations(Name) VALUES ('riwaq-suggestions');
END
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'neutral-welcome')
BEGIN
  -- The old default welcome talked about products, which doesn't fit apps, platforms or services. Only untouched defaults change.
  UPDATE dbo.Stores SET Welcome = REPLACE(REPLACE(Welcome, N'اسألني عن أي منتج وأنا أساعدك تختار الأنسب.', N'عندك أي سؤال؟ اسألني وأنا أساعدك على طول.'), N'**! 🛍️', N'**! 👋')
    WHERE CHARINDEX(N'اسألني عن أي منتج وأنا أساعدك تختار الأنسب.', Welcome) > 0;
  INSERT INTO dbo.Migrations(Name) VALUES ('neutral-welcome');
END
-- ---------- plans, subscriptions, support, super admin ----------
IF COL_LENGTH('dbo.Stores', 'PlanId') IS NULL ALTER TABLE dbo.Stores ADD PlanId INT NULL, PlanName NVARCHAR(100) NULL, PlanEndsAt DATETIME2 NULL;
IF OBJECT_ID('dbo.Admins') IS NULL
  CREATE TABLE dbo.Admins(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Username NVARCHAR(50) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(300) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    LastLoginAt DATETIME2 NULL);
IF COL_LENGTH('dbo.Admins', 'DefaultPassword') IS NULL ALTER TABLE dbo.Admins ADD DefaultPassword BIT NOT NULL CONSTRAINT DF_Admins_DefaultPassword DEFAULT 1;
IF OBJECT_ID('dbo.Plans') IS NULL
  CREATE TABLE dbo.Plans(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    Name NVARCHAR(100) NOT NULL,
    Description NVARCHAR(400) NULL,
    Features NVARCHAR(2000) NULL,
    PriceEgp DECIMAL(12,2) NOT NULL,
    UsdBudget DECIMAL(10,2) NOT NULL,
    TokenLimit INT NOT NULL,
    DurationDays INT NOT NULL DEFAULT 30,
    IsActive BIT NOT NULL DEFAULT 1,
    IsFeatured BIT NOT NULL DEFAULT 0,
    IsDeleted BIT NOT NULL DEFAULT 0,
    SortOrder INT NOT NULL DEFAULT 0,
    DiscountType NVARCHAR(10) NULL,
    DiscountValue DECIMAL(12,2) NULL,
    DiscountEndsAt DATETIME2 NULL,
    DiscountLabel NVARCHAR(60) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.Subscriptions') IS NULL
BEGIN
  CREATE TABLE dbo.Subscriptions(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    PlanId INT NULL,
    PlanName NVARCHAR(100) NOT NULL,
    Months INT NOT NULL DEFAULT 1,
    PriceEgp DECIMAL(12,2) NOT NULL,
    DiscountEgp DECIMAL(12,2) NOT NULL DEFAULT 0,
    PaidEgp DECIMAL(12,2) NOT NULL,
    PaymentMethod NVARCHAR(40) NULL,
    Notes NVARCHAR(500) NULL,
    StartsAt DATETIME2 NOT NULL,
    EndsAt DATETIME2 NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_Subscriptions_Store ON dbo.Subscriptions(StoreId);
END
-- a store owner asks for a plan (after paying); the super admin approves it (-> Subscriptions) or rejects it
IF OBJECT_ID('dbo.PlanRequests') IS NULL
BEGIN
  CREATE TABLE dbo.PlanRequests(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    PlanId INT NOT NULL,
    PlanName NVARCHAR(100) NOT NULL,
    Months INT NOT NULL,
    PriceEgp DECIMAL(12,2) NOT NULL,
    DiscountEgp DECIMAL(12,2) NOT NULL DEFAULT 0,
    AmountEgp DECIMAL(12,2) NOT NULL,
    PaymentMethod NVARCHAR(40) NULL,
    PaymentRef NVARCHAR(100) NULL,
    Note NVARCHAR(500) NULL,
    Status NVARCHAR(12) NOT NULL DEFAULT 'pending',
    AdminNote NVARCHAR(500) NULL,
    SubscriptionId INT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    DecidedAt DATETIME2 NULL);
  CREATE INDEX IX_PlanRequests_Store ON dbo.PlanRequests(StoreId);
END
-- a request is either a plan (Kind 'plan') or extra quota for the current month (Kind 'topup', Units added to Month when approved)
IF COL_LENGTH('dbo.PlanRequests', 'Kind') IS NULL
  ALTER TABLE dbo.PlanRequests ADD Kind NVARCHAR(10) NOT NULL CONSTRAINT DF_PlanRequests_Kind DEFAULT 'plan', Units BIGINT NULL, Month CHAR(7) NULL;
-- the WhatsApp service asked for with a plan (WaAddon = 1), or alone (Kind 'wa'): its share of AmountEgp and the number the owner will link
IF COL_LENGTH('dbo.PlanRequests', 'WaAddon') IS NULL
  ALTER TABLE dbo.PlanRequests ADD WaAddon BIT NOT NULL CONSTRAINT DF_PlanRequests_WaAddon DEFAULT 0, WaEgp DECIMAL(12,2) NULL, WaPhone NVARCHAR(20) NULL;
-- what the request meant when it was sent (new / renew / upgrade / downgrade / wa-new / wa-renew / topup), and for extra messages
-- how many were asked for and how the suggestion was worked out (the admin sees both)
IF COL_LENGTH('dbo.PlanRequests', 'What') IS NULL
  ALTER TABLE dbo.PlanRequests ADD What NVARCHAR(20) NULL, Msgs INT NULL, Calc NVARCHAR(400) NULL;
IF OBJECT_ID('dbo.Tickets') IS NULL
BEGIN
  CREATE TABLE dbo.Tickets(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Subject NVARCHAR(150) NOT NULL,
    Category NVARCHAR(30) NOT NULL DEFAULT 'other',
    Status NVARCHAR(20) NOT NULL DEFAULT 'open',
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_Tickets_Store ON dbo.Tickets(StoreId);
END
IF OBJECT_ID('dbo.TicketMessages') IS NULL
  CREATE TABLE dbo.TicketMessages(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    TicketId INT NOT NULL REFERENCES dbo.Tickets(Id) ON DELETE CASCADE,
    FromAdmin BIT NOT NULL DEFAULT 0,
    Body NVARCHAR(4000) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.AppSettings') IS NULL
  CREATE TABLE dbo.AppSettings([Key] NVARCHAR(60) NOT NULL PRIMARY KEY, [Value] NVARCHAR(400) NULL);
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'seed-super-admin')
BEGIN
  -- The first super admin: user ""admin"". Only a PBKDF2 hash is stored; change the password from the console's settings.
  IF NOT EXISTS (SELECT 1 FROM dbo.Admins WHERE Username = N'admin')
    INSERT INTO dbo.Admins(Username, PasswordHash) VALUES (N'admin', N'pbkdf2$100000$3iQZqYUUaiU1pvtuEHhFKw==$YwyN/etSIi3/KvXpkgKsBVJlZR3AL8mKvtZvegtOuMA=');
  INSERT INTO dbo.Migrations(Name) VALUES ('seed-super-admin');
END
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'seed-plans')
BEGIN
  -- Starting plans: price in EGP, a monthly Claude budget in USD (1$ = 10,000,000 cost-weighted units at Haiku 5.5 prices).
  IF NOT EXISTS (SELECT 1 FROM dbo.Plans)
    INSERT INTO dbo.Plans(Name, Description, Features, PriceEgp, UsdBudget, TokenLimit, DurationDays, IsFeatured, SortOrder) VALUES
    (N'الأساسية', N'بداية مثالية لمتجر صغير', N'مساعد ذكي بيرد 24 ساعة' + NCHAR(10) + N'رفع ملفات PDF و Word و Excel' + NCHAR(10) + N'20 شكل للشات وأي لون' + NCHAR(10) + N'دعم فني', 1000, 2, 20000000, 30, 0, 1),
    (N'المتقدمة', N'الأنسب لأغلب المتاجر', N'كل مميزات الأساسية' + NCHAR(10) + N'رسايل أكتر بـ 50%' + NCHAR(10) + N'ربط متجر Shopify أو EasyOrders' + NCHAR(10) + N'أولوية في الدعم', 1300, 3, 30000000, 30, 1, 2),
    (N'الاحترافية', N'للمتاجر الكبيرة والزحمة', N'كل مميزات المتقدمة' + NCHAR(10) + N'أكبر عدد رسايل' + NCHAR(10) + N'تتبع الأوردرات في الشات' + NCHAR(10) + N'ربط Shopify و EasyOrders مع بعض' + NCHAR(10) + N'دعم مباشر على واتساب', 1600, 5, 50000000, 30, 0, 3);
  INSERT INTO dbo.Migrations(Name) VALUES ('seed-plans');
END
-- The starting plans' lines learn about EasyOrders (once). A plan whose text the admin already changed is left alone.
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'plans-easyorders')
BEGIN
  UPDATE dbo.Plans SET Features = REPLACE(Features, N'ربط متجر Shopify', N'ربط متجر Shopify أو EasyOrders')
    WHERE Features LIKE N'%ربط متجر Shopify%' AND Features NOT LIKE N'%EasyOrders%';
  UPDATE dbo.Plans SET Features = REPLACE(Features, N'تتبع الأوردرات في الشات', N'تتبع الأوردرات في الشات' + NCHAR(10) + N'ربط Shopify و EasyOrders مع بعض')
    WHERE Name = N'الاحترافية' AND Features LIKE N'%تتبع الأوردرات في الشات%' AND Features NOT LIKE N'%EasyOrders%';
  INSERT INTO dbo.Migrations(Name) VALUES ('plans-easyorders');
END
-- the delivery-day message in the plan lines (next to the store link), and the 30 bubble styles
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'plans-delivery')
BEGIN
  UPDATE dbo.Plans SET Features = REPLACE(Features, N'ربط متجر Shopify أو EasyOrders', N'ربط متجر Shopify أو EasyOrders' + NCHAR(10) + N'رسالة يوم التوصيل على واتساب')
    WHERE Features LIKE N'%ربط متجر Shopify أو EasyOrders%' AND Features NOT LIKE N'%يوم التوصيل%';
  UPDATE dbo.Plans SET Features = REPLACE(Features, N'20 شكل للشات', N'30 شكل للشات') WHERE Features LIKE N'%20 شكل للشات%';
  INSERT INTO dbo.Migrations(Name) VALUES ('plans-delivery');
END
-- ---------- ordering from the chat (Shopify draft orders), one row per order being built in a chat ----------
IF COL_LENGTH('dbo.Stores', 'CoOn') IS NULL ALTER TABLE dbo.Stores ADD CoOn BIT NOT NULL CONSTRAINT DF_Stores_CoOn DEFAULT 0,
  CoPay NVARCHAR(10) NOT NULL CONSTRAINT DF_Stores_CoPay DEFAULT 'cod';
IF OBJECT_ID('dbo.ChatOrders') IS NULL
BEGIN
  CREATE TABLE dbo.ChatOrders(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Sid NVARCHAR(110) NOT NULL,
    Status NVARCHAR(20) NOT NULL DEFAULT 'draft',
    Items NVARCHAR(MAX) NULL,
    Name NVARCHAR(120) NULL, Phone NVARCHAR(20) NULL, Province NVARCHAR(60) NULL, ProvinceCode NVARCHAR(5) NULL,
    City NVARCHAR(80) NULL, Address NVARCHAR(300) NULL,
    Rates NVARCHAR(MAX) NULL, ShipTitle NVARCHAR(150) NULL, ShipPrice DECIMAL(12,2) NULL, Payment NVARCHAR(10) NULL, Currency NVARCHAR(5) NULL,
    Subtotal DECIMAL(12,2) NULL, Shipping DECIMAL(12,2) NULL, Discounts DECIMAL(12,2) NULL, Tax DECIMAL(12,2) NULL, Total DECIMAL(12,2) NULL,
    CodeHash NVARCHAR(100) NULL, CodeExpires DATETIME2 NULL, CodeTries INT NOT NULL DEFAULT 0, CodeSends INT NOT NULL DEFAULT 0,
    DraftGid NVARCHAR(100) NULL, OrderName NVARCHAR(40) NULL, InvoiceUrl NVARCHAR(500) NULL, Note NVARCHAR(300) NULL, Ip NVARCHAR(60) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_ChatOrders_Sid ON dbo.ChatOrders(StoreId, Sid, Id);
END
-- ---------- EasyOrders: connection, data sync, order tracking, order confirmation on WhatsApp (EasyOrders.cs) ----------
IF COL_LENGTH('dbo.Stores', 'EoKey') IS NULL ALTER TABLE dbo.Stores ADD EoKey NVARCHAR(1000) NULL, EoMode NVARCHAR(10) NULL, EoStoreId NVARCHAR(64) NULL,
  EoUrl NVARCHAR(200) NULL, EoStatus NVARCHAR(400) NULL, EoSyncedAt DATETIME2 NULL,
  EoOrders BIT NOT NULL CONSTRAINT DF_Stores_EoOrders DEFAULT 0, EoOcOn BIT NOT NULL CONSTRAINT DF_Stores_EoOcOn DEFAULT 0,
  EoOcScope NVARCHAR(10) NOT NULL CONSTRAINT DF_Stores_EoOcScope DEFAULT 'all', EoHookKey NVARCHAR(40) NULL, EoHookAt DATETIME2 NULL;
IF OBJECT_ID('dbo.EoConfirms') IS NULL
BEGIN
  CREATE TABLE dbo.EoConfirms(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    OrderId NVARCHAR(64) NOT NULL,
    OrderName NVARCHAR(40) NULL, Customer NVARCHAR(100) NULL, Phone NVARCHAR(20) NULL, Total NVARCHAR(40) NULL,
    Status NVARCHAR(20) NOT NULL, Note NVARCHAR(300) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), AnsweredAt DATETIME2 NULL);
  CREATE UNIQUE INDEX UX_EoConfirms_Order ON dbo.EoConfirms(StoreId, OrderId);   -- EasyOrders may deliver a webhook twice
  CREATE INDEX IX_EoConfirms_Pending ON dbo.EoConfirms(StoreId, Status, Id);
END
-- ---------- changing plans: a lower plan waits for the current one to end (Stores.Next*), a payment row says what it was for ----------
IF COL_LENGTH('dbo.Stores', 'NextPlanId') IS NULL ALTER TABLE dbo.Stores ADD NextPlanId INT NULL, NextPlanName NVARCHAR(100) NULL, NextDays INT NULL;
-- Subscriptions.Kind: 'plan' (a period), 'topup' (extra quota for one month), 'upgrade' (price difference for a higher plan, same end date)
IF COL_LENGTH('dbo.Subscriptions', 'Kind') IS NULL
BEGIN
  ALTER TABLE dbo.Subscriptions ADD Kind NVARCHAR(10) NOT NULL CONSTRAINT DF_Subscriptions_Kind DEFAULT 'plan';
  -- own statement: the column is added in this same batch
  EXEC sp_executesql N'UPDATE dbo.Subscriptions SET Kind = ''topup'' WHERE Months = 0;';
END
-- the reference number InstaPay shows after a transfer (normalized: A-Z 0-9). One payment backs one request:
-- no two pending or approved requests may share it (a cancelled or rejected one frees it to be sent again)
IF COL_LENGTH('dbo.PlanRequests', 'RefNo') IS NULL ALTER TABLE dbo.PlanRequests ADD RefNo NVARCHAR(40) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UX_PlanRequests_RefNo' AND object_id = OBJECT_ID('dbo.PlanRequests'))
  EXEC sp_executesql N'CREATE UNIQUE INDEX UX_PlanRequests_RefNo ON dbo.PlanRequests(RefNo) WHERE RefNo IS NOT NULL AND Status IN (''pending'', ''approved'');';
-- pictures the super admin uploads (InstaPay's QR for owners who pay): kept here, never in the (public) code
IF OBJECT_ID('dbo.AppFiles') IS NULL
  CREATE TABLE dbo.AppFiles([Key] NVARCHAR(60) NOT NULL PRIMARY KEY, ContentType NVARCHAR(40) NOT NULL, Data VARBINARY(MAX) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
-- ---- the store's own logo as its chat bubble (style logo, StoreLogo.cs, 2026-11-17) ----
-- LogoVer: when it was uploaded, in Unix seconds, so its address changes with every upload (0 = no logo) · LogoFit: contain / cover
-- The picture itself is in StoreLogos, so reading a store (SELECT *) never pulls it.
IF COL_LENGTH('dbo.Stores', 'LogoVer') IS NULL ALTER TABLE dbo.Stores ADD LogoVer INT NOT NULL CONSTRAINT DF_Stores_LogoVer DEFAULT 0, LogoFit NVARCHAR(10) NULL;
IF OBJECT_ID('dbo.StoreLogos') IS NULL
  CREATE TABLE dbo.StoreLogos(StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    ContentType NVARCHAR(20) NOT NULL, Data VARBINARY(MAX) NOT NULL, UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
-- ---- WhatsApp growth features (2026-11-17) ----
-- OwnerPhone: the owner's own WhatsApp (the weekly report and handoff alerts go there from the store's number)
-- Cart*: abandoned-cart reminder (Carts.cs) on/off, minutes to wait, an optional coupon, Shopify's checkout webhooks registered
-- RestockOn: «بلّغني لما يرجع» (Restock.cs) · ReportOn/ReportAt: the weekly report and when it last went out · HandoffOn: handoff alerts
IF COL_LENGTH('dbo.Stores', 'OwnerPhone') IS NULL ALTER TABLE dbo.Stores ADD OwnerPhone NVARCHAR(20) NULL,
  CartOn BIT NOT NULL CONSTRAINT DF_Stores_CartOn DEFAULT 0, CartDelay INT NOT NULL CONSTRAINT DF_Stores_CartDelay DEFAULT 60,
  CartCoupon NVARCHAR(40) NULL, CartHooked BIT NOT NULL CONSTRAINT DF_Stores_CartHooked DEFAULT 0,
  RestockOn BIT NOT NULL CONSTRAINT DF_Stores_RestockOn DEFAULT 0,
  ReportOn BIT NOT NULL CONSTRAINT DF_Stores_ReportOn DEFAULT 0, ReportAt DATETIME2 NULL,
  HandoffOn BIT NOT NULL CONSTRAINT DF_Stores_HandoffOn DEFAULT 0;
IF OBJECT_ID('dbo.CartReminders') IS NULL
BEGIN
  CREATE TABLE dbo.CartReminders(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Source NVARCHAR(10) NOT NULL,          -- shopify / eo
    CheckoutId NVARCHAR(64) NOT NULL,
    Phone NVARCHAR(20) NULL, Customer NVARCHAR(100) NULL, Items NVARCHAR(500) NULL, Total NVARCHAR(40) NULL, Url NVARCHAR(800) NULL,
    Status NVARCHAR(12) NOT NULL,          -- waiting / sent / ordered (bought before or after the message) / skipped / failed
    Note NVARCHAR(300) NULL,
    DueAt DATETIME2 NOT NULL, SentAt DATETIME2 NULL, OrderedAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_CartReminders_Checkout ON dbo.CartReminders(StoreId, Source, CheckoutId);   -- one reminder per checkout
  CREATE INDEX IX_CartReminders_Due ON dbo.CartReminders(Status, DueAt);
  CREATE INDEX IX_CartReminders_Store ON dbo.CartReminders(StoreId, Id);
END
IF OBJECT_ID('dbo.RestockWaits') IS NULL
BEGIN
  CREATE TABLE dbo.RestockWaits(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Source NVARCHAR(10) NOT NULL,          -- shopify / eo / site (a product typed in the store's own data)
    ProductKey NVARCHAR(100) NOT NULL,     -- the product id in its store system
    Product NVARCHAR(200) NOT NULL, Variant NVARCHAR(100) NULL, Url NVARCHAR(600) NULL,
    Phone NVARCHAR(20) NOT NULL,
    Status NVARCHAR(12) NOT NULL,          -- waiting / sent / expired / failed
    Note NVARCHAR(300) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), SentAt DATETIME2 NULL, CheckedAt DATETIME2 NULL);
  CREATE INDEX IX_RestockWaits_Product ON dbo.RestockWaits(StoreId, ProductKey, Status);
  CREATE INDEX IX_RestockWaits_Store ON dbo.RestockWaits(StoreId, Id);
END
IF OBJECT_ID('dbo.Handoffs') IS NULL
BEGIN
  CREATE TABLE dbo.Handoffs(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Channel NVARCHAR(8) NOT NULL,          -- wa / web
    ChatKey NVARCHAR(100) NOT NULL,        -- the customer's number (wa) or the site chat's session (web)
    Phone NVARCHAR(20) NULL, Reason NVARCHAR(400) NOT NULL,
    Status NVARCHAR(12) NOT NULL,          -- sent (the owner got the alert) / failed / noalert (no owner number)
    Note NVARCHAR(300) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_Handoffs_Store ON dbo.Handoffs(StoreId, Id);
END
IF COL_LENGTH('dbo.RestockWaits', 'CheckedAt') IS NULL ALTER TABLE dbo.RestockWaits ADD CheckedAt DATETIME2 NULL;   -- when the stock was last looked at
-- answers per day (site + WhatsApp), so the weekly report can say how many this week (UsageMonthly is per month)
IF OBJECT_ID('dbo.UsageDaily') IS NULL
  CREATE TABLE dbo.UsageDaily(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Day DATE NOT NULL, Messages INT NOT NULL DEFAULT 0,
    PRIMARY KEY (StoreId, Day));
-- the day's cost-weighted units too (2026-11-21, «المكسب والتكلفة»: the Claude spend per day). Days before it show 0 and are estimated.
IF COL_LENGTH('dbo.UsageDaily', 'Units') IS NULL ALTER TABLE dbo.UsageDaily ADD Units BIGINT NOT NULL CONSTRAINT DF_UsageDaily_Units DEFAULT 0;
-- what the store had used this month when a plan started from nothing (the trial or an ended plan): the plan's month counts from
-- there (Db.PlanUsage; the user, 2026-12-10: «لافين فاشون» saw the trial's 490 messages on his new plan)
IF OBJECT_ID('dbo.PlanUsageBase') IS NULL
  CREATE TABLE dbo.PlanUsageBase(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Month CHAR(7) NOT NULL,
    Messages INT NOT NULL DEFAULT 0, InputTokens BIGINT NOT NULL DEFAULT 0, CacheReadTokens BIGINT NOT NULL DEFAULT 0, CacheWriteTokens BIGINT NOT NULL DEFAULT 0,
    OutputTokens BIGINT NOT NULL DEFAULT 0, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY (StoreId, Month));
-- a picture the customer sent on WhatsApp (its URL at Wapilot), for the assistant to look at (WaImages)
IF COL_LENGTH('dbo.WaMessages', 'Media') IS NULL ALTER TABLE dbo.WaMessages ADD Media NVARCHAR(800) NULL;
-- a merchant's pasted data on Sellybot's number is longer than 4000 (2026-12-22, store 273)
IF COL_LENGTH('dbo.WaMessages', 'Body') = 8000 ALTER TABLE dbo.WaMessages ALTER COLUMN Body NVARCHAR(MAX) NOT NULL;
-- customers who sent «وقف» after one of Sellybot's own messages (abandoned cart, back in stock): no more of those from this store
IF OBJECT_ID('dbo.WaOptOuts') IS NULL
  CREATE TABLE dbo.WaOptOuts(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Phone NVARCHAR(20) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY (StoreId, Phone));
-- «السعر القديم» (2026-11-18): a store that paid for a plan before the cut-off day (setting OldPriceUntil) keeps that monthly price
-- for its first OldPriceMonths months on the plan (Billing.OldFor). One row per store; each request keeps what it got.
IF OBJECT_ID('dbo.PriceLocks') IS NULL
  CREATE TABLE dbo.PriceLocks(StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    PlanId INT NOT NULL, PlanName NVARCHAR(100) NOT NULL, PriceEgp DECIMAL(12,2) NOT NULL,
    MonthsUsed INT NOT NULL DEFAULT 0,      -- months paid at the old price so far (the first ones on this plan)
    StartsAt DATETIME2 NOT NULL, ExpiresAt DATETIME2 NOT NULL,   -- the first old-price month, and the last moment to come back to it
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF COL_LENGTH('dbo.PlanRequests', 'OldPrice') IS NULL ALTER TABLE dbo.PlanRequests ADD OldPrice DECIMAL(12,2) NULL, OldLeft INT NULL;
-- «دعوة تاجر» (Referral.cs, 2026-11-22): one row per store that signed up from another store's invite link. PaidAt = its first paid
-- plan, which earns the inviter ReferralEgp pounds off (one month at 50% before 2026-12-26); RequestId = the inviter's plan request holding (pending) or using
-- (approved, UsedAt) that month. No foreign key on ReferrerId (a second cascade path to Stores); deleting a store clears its rows.
IF OBJECT_ID('dbo.Referrals') IS NULL
BEGIN
  CREATE TABLE dbo.Referrals(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    ReferrerId INT NOT NULL,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    PaidAt DATETIME2 NULL, RequestId INT NULL, UsedAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_Referrals_Store ON dbo.Referrals(StoreId);
  CREATE INDEX IX_Referrals_Referrer ON dbo.Referrals(ReferrerId, PaidAt);
END
-- a plan request's invite discount: how many invites it took (RefMonths), and how much that took off
IF COL_LENGTH('dbo.PlanRequests', 'RefMonths') IS NULL ALTER TABLE dbo.PlanRequests ADD RefMonths INT NULL, RefEgp DECIMAL(12,2) NULL;
-- ---- Messenger and Instagram (Meta.cs, 2026-11-19) ----
-- MetaLinks: one Facebook Page (fb) and one Instagram professional account (ig) per store. AccountId = the Page ID /
-- the Instagram account ID (entry.id in the webhooks); Token = the Page access token / the business's system-user token,
-- encrypted (Secrets.Protect). Subscribed = the account posts its messages to our webhook.
IF OBJECT_ID('dbo.MetaLinks') IS NULL
BEGIN
  CREATE TABLE dbo.MetaLinks(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Channel NVARCHAR(4) NOT NULL,
    AccountId NVARCHAR(40) NOT NULL, Name NVARCHAR(200) NULL,
    Token NVARCHAR(2000) NOT NULL, BusinessId NVARCHAR(40) NULL,
    Enabled BIT NOT NULL DEFAULT 1, Subscribed BIT NOT NULL DEFAULT 0,
    Status NVARCHAR(400) NULL, LastAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    PRIMARY KEY (StoreId, Channel));
  CREATE UNIQUE INDEX UX_MetaLinks_Account ON dbo.MetaLinks(Channel, AccountId);   -- a Page / account answers for one store only
END
-- the chats on Messenger / Instagram (ChatId = the customer's page-scoped / Instagram-scoped id), like WaMessages
IF OBJECT_ID('dbo.MetaMessages') IS NULL
BEGIN
  CREATE TABLE dbo.MetaMessages(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Channel NVARCHAR(4) NOT NULL, ChatId NVARCHAR(64) NOT NULL,
    FromCustomer BIT NOT NULL, Body NVARCHAR(4000) NOT NULL,
    MsgId NVARCHAR(150) NULL,     -- Meta's mid; owner:<mid> when the owner answered by hand; NULL for the bot's own replies
    Media NVARCHAR(800) NULL,     -- a picture the customer sent (its URL at Meta), for the assistant to look at
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_MetaMessages_Chat ON dbo.MetaMessages(StoreId, Channel, ChatId, Id);
  CREATE UNIQUE INDEX UX_MetaMessages_MsgId ON dbo.MetaMessages(StoreId, MsgId) WHERE MsgId IS NOT NULL;   -- Meta may deliver twice
END
-- an owner who manages several Pages / Instagram accounts picks one in the dashboard; the choices (with tokens) wait here, encrypted
IF OBJECT_ID('dbo.MetaConnects') IS NULL
  CREATE TABLE dbo.MetaConnects(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Channel NVARCHAR(4) NOT NULL,
    Choices NVARCHAR(MAX) NOT NULL, ExpiresAt DATETIME2 NOT NULL, PRIMARY KEY (StoreId, Channel));
-- ---- each store's own Meta app (2026-11-20) ----
-- The owner makes an app on developers.facebook.com with the same steps as Sellybot's and pastes its numbers in the
-- dashboard. Being an admin of their own app, their Page answers everyone without App Review. Secret encrypted
-- (Secrets.Protect). VerifyToken = the handshake for this store's webhook URL (api/meta-webhook.ashx?s=<StoreId>); the
-- row is made with it the first time the owner opens the tab, AppId comes when they save.
IF OBJECT_ID('dbo.MetaApps') IS NULL
BEGIN
  CREATE TABLE dbo.MetaApps(
    StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    AppId NVARCHAR(40) NULL, Secret NVARCHAR(1000) NULL,
    FbConfig NVARCHAR(40) NULL, IgConfig NVARCHAR(40) NULL,
    VerifyToken NVARCHAR(64) NOT NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
END
-- one app answers for one store only. The App ID can be saved before its secret (right after Create App), but until Meta
-- has checked the two together it's only a claim, so it doesn't keep the app's real owner out: the index covers checked
-- apps only (2026-11-20; it was every saved App ID).
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_MetaApps_App' AND object_id=OBJECT_ID('dbo.MetaApps')) DROP INDEX UX_MetaApps_App ON dbo.MetaApps;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_MetaApps_Checked' AND object_id=OBJECT_ID('dbo.MetaApps'))
  CREATE UNIQUE INDEX UX_MetaApps_Checked ON dbo.MetaApps(AppId) WHERE AppId IS NOT NULL AND Secret IS NOT NULL;
-- the app a link's token came from (NULL = Sellybot's, links made before 2026-11-20)
IF COL_LENGTH('dbo.MetaLinks', 'AppId') IS NULL ALTER TABLE dbo.MetaLinks ADD AppId NVARCHAR(40) NULL;
-- Facebook Page comments (MetaComments.cs, 2026-11-29): 0 off, 1 the assistant answers under the comment, 2 that + one private message.
-- The comment threads go in dbo.MetaMessages with Channel 'fbc' (ChatId = the top comment's id).
IF COL_LENGTH('dbo.MetaLinks', 'Comments') IS NULL ALTER TABLE dbo.MetaLinks ADD Comments TINYINT NOT NULL CONSTRAINT DF_MetaLinks_Comments DEFAULT 0;
-- the hello to a Page that commented (#10903) isn't a link problem since 2026-12-05: the warnings saved for it go
UPDATE dbo.MetaLinks SET Status=NULL WHERE Status LIKE N'%الرد في الكومنت اتنشر%#10903)%';
-- «ضيفنا على صفحتك» (2026-11-23): the owner adds Sellybot's Facebook account to their Page (messages only) and asks here;
-- the super admin links that Page through Sellybot's app. One row per store, its latest ask.
-- Status: pending (waiting for the admin) | problem (Note says what the owner should fix, then they send again) | done.
IF OBJECT_ID('dbo.MetaRequests') IS NULL
  CREATE TABLE dbo.MetaRequests(
    StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    PageUrl NVARCHAR(300) NOT NULL, IgUser NVARCHAR(60) NULL,
    Status NVARCHAR(12) NOT NULL DEFAULT 'pending', Note NVARCHAR(400) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
-- ---------- «الاقتصادية» (2026-11-23, the user): the first plan. WhatsApp in its price (no separate monthly service while it runs),
-- Messenger, Instagram, the chat link and the store's own site; 3000 messages a month for a small store (11,100,000 units = $1.11);
-- 850 EGP a month with no discount of any kind (its own offer, longer periods, «السعر القديم», «دعوة تاجر»).
-- «الأساسية» gets the Shopify / EasyOrders link (it was from «المتقدمة»); every other plan stays as it was, WhatsApp still its own service.
IF COL_LENGTH('dbo.Plans', 'IncludesWa') IS NULL ALTER TABLE dbo.Plans ADD IncludesWa BIT NOT NULL CONSTRAINT DF_Plans_IncludesWa DEFAULT 0,
  NoDiscounts BIT NOT NULL CONSTRAINT DF_Plans_NoDiscounts DEFAULT 0;
-- «عرض الشهرين» (2026-12-09, the user): a plan each merchant buys once, one period, never renewed (Plans.OncePerStore), and a plan
-- the «🎁 هدية الأبلكيشن» code doesn't take (Plans.NoAppGift)
IF COL_LENGTH('dbo.Plans', 'OncePerStore') IS NULL ALTER TABLE dbo.Plans ADD OncePerStore BIT NOT NULL CONSTRAINT DF_Plans_OncePerStore DEFAULT 0,
  NoAppGift BIT NOT NULL CONSTRAINT DF_Plans_NoAppGift DEFAULT 0;
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'plan-economy')
BEGIN
  -- through sp_executesql: the two columns are added in this same batch
  EXEC sp_executesql N'
    IF NOT EXISTS (SELECT 1 FROM dbo.Plans WHERE Name = N''الاقتصادية'' AND IsDeleted = 0)
      INSERT INTO dbo.Plans(Name, Description, Features, PriceEgp, UsdBudget, TokenLimit, DurationDays, IsActive, IsFeatured, SortOrder, IncludesWa, NoDiscounts)
      SELECT N''الاقتصادية'', N''كل قنواتك في مكان واحد بسعر ثابت'',
             N''مساعد ذكي بيرد 24 ساعة'' + NCHAR(10) + N''الواتساب جوه الباقة من غير اشتراك زيادة'' + NCHAR(10) + N''المسنجر والإنستجرام'' + NCHAR(10) + N''لينك الشات وتركيبه على موقعك'',
             850, 1.11, 11100000, 30, 1, 0, ISNULL(MIN(SortOrder), 1) - 1, 1, 1
        FROM dbo.Plans WHERE IsDeleted = 0;';
  DECLARE @basicPlan INT = (SELECT TOP 1 Id FROM dbo.Plans WHERE Name = N'الأساسية' AND IsDeleted = 0 ORDER BY Id);
  IF @basicPlan IS NOT NULL
  BEGIN
    UPDATE dbo.Plans SET Features = REPLACE(Features, N'رفع ملفات PDF و Word و Excel', N'رفع ملفات PDF و Word و Excel' + NCHAR(10) + N'ربط متجر Shopify أو EasyOrders')
      WHERE Id = @basicPlan AND Features LIKE N'%رفع ملفات PDF و Word و Excel%' AND Features NOT LIKE N'%Shopify%';
    UPDATE dbo.Plans SET Features = ISNULL(Features + NCHAR(10), N'') + N'ربط متجر Shopify أو EasyOrders'
      WHERE Id = @basicPlan AND (Features IS NULL OR Features NOT LIKE N'%Shopify%');
    MERGE dbo.AppSettings AS t USING (VALUES (N'MinPlan_shopify'), (N'MinPlan_easyorders')) AS x([Key]) ON t.[Key] = x.[Key]
      WHEN MATCHED THEN UPDATE SET [Value] = CAST(@basicPlan AS NVARCHAR(20))
      WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (x.[Key], CAST(@basicPlan AS NVARCHAR(20)));
  END
  INSERT INTO dbo.Migrations(Name) VALUES ('plan-economy');
END
-- ---------- «ابعت عرض» (Offers.cs, 2026-11-23): the store sends an offer (text, and a picture if it wants) from its WhatsApp number ----------
-- BcContacts: the numbers an offer can go to. One row per number: Added = the owner put it on their own list (manual / excel), or the
-- customer gave it on Messenger / Instagram (messenger / instagram); WaLastAt = the last time it wrote to the store's WhatsApp.
IF OBJECT_ID('dbo.BcContacts') IS NULL
BEGIN
  CREATE TABLE dbo.BcContacts(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Phone NVARCHAR(20) NOT NULL, Name NVARCHAR(100) NULL,
    Added NVARCHAR(12) NULL, AddedAt DATETIME2 NULL,
    WaLastAt DATETIME2 NULL,
    PRIMARY KEY (StoreId, Phone));
  CREATE INDEX IX_BcContacts_Added ON dbo.BcContacts(StoreId, AddedAt) WHERE Added IS NOT NULL;
END
-- an offer: sent one number at a time, slowly (NextAt = when the next one may go), only while Status = 'sending'.
-- Status: sending / paused / stopped (the owner cancelled the rest) / done
IF OBJECT_ID('dbo.Broadcasts') IS NULL
BEGIN
  CREATE TABLE dbo.Broadcasts(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Text NVARCHAR(1200) NOT NULL, Image VARBINARY(MAX) NULL, ImageType NVARCHAR(20) NULL,
    Audience NVARCHAR(100) NOT NULL, Total INT NOT NULL DEFAULT 0,
    Status NVARCHAR(10) NOT NULL, Note NVARCHAR(300) NULL,
    NextAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), FinishedAt DATETIME2 NULL);
  CREATE INDEX IX_Broadcasts_Store ON dbo.Broadcasts(StoreId, Id);
  CREATE INDEX IX_Broadcasts_Due ON dbo.Broadcasts(Status, NextAt);
END
-- one row per number an offer goes to. Status: waiting / sending (being sent now) / sent (queued at Wapilot) / delivered / failed /
-- skipped (not sent: said «وقف», the offer was cancelled…). WaMsgId = Wapilot's message_id, to learn if it went out.
-- StoppedAt = the customer sent «وقف» after this message.
IF OBJECT_ID('dbo.BcSends') IS NULL
BEGIN
  CREATE TABLE dbo.BcSends(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    BroadcastId INT NOT NULL REFERENCES dbo.Broadcasts(Id) ON DELETE CASCADE,
    StoreId INT NOT NULL,
    Phone NVARCHAR(20) NOT NULL, Name NVARCHAR(100) NULL,
    Status NVARCHAR(10) NOT NULL, Note NVARCHAR(300) NULL, WaMsgId NVARCHAR(100) NULL,
    ClaimedAt DATETIME2 NULL, SentAt DATETIME2 NULL, CheckedAt DATETIME2 NULL, StoppedAt DATETIME2 NULL);
  CREATE INDEX IX_BcSends_Queue ON dbo.BcSends(BroadcastId, Status, Id);
  CREATE INDEX IX_BcSends_Phone ON dbo.BcSends(StoreId, Phone, SentAt);
  CREATE INDEX IX_BcSends_Sent ON dbo.BcSends(StoreId, SentAt) WHERE SentAt IS NOT NULL;
END
-- Messenger / Instagram: «تحب توصلك عروضنا على الواتساب؟» asked once per customer (Stores.BcAsk on). Answer: yes (Phone) / no
IF COL_LENGTH('dbo.Stores', 'BcAsk') IS NULL ALTER TABLE dbo.Stores ADD BcAsk BIT NOT NULL CONSTRAINT DF_Stores_BcAsk DEFAULT 0;
IF OBJECT_ID('dbo.BcAsks') IS NULL
  CREATE TABLE dbo.BcAsks(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Channel NVARCHAR(4) NOT NULL, ChatId NVARCHAR(64) NOT NULL,
    AskedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), Answer NVARCHAR(4) NULL, Phone NVARCHAR(20) NULL, AnsweredAt DATETIME2 NULL,
    PRIMARY KEY (StoreId, Channel, ChatId));
-- once: everyone who wrote to a store's WhatsApp in the chats kept so far (60 days) goes on its list of WhatsApp customers,
-- and every plan's card says it has «ابعت عرض» (the user: every plan, «الاقتصادية» too)
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'offers')
BEGIN
  INSERT INTO dbo.BcContacts(StoreId, Phone, WaLastAt)
    SELECT m.StoreId, m.ChatId, MAX(m.CreatedAt) FROM dbo.WaMessages m
    WHERE m.FromCustomer = 1 AND LEN(m.ChatId) BETWEEN 8 AND 15 AND m.ChatId NOT LIKE '%[^0-9]%'
      AND NOT EXISTS (SELECT 1 FROM dbo.BcContacts b WHERE b.StoreId = m.StoreId AND b.Phone = m.ChatId)
    GROUP BY m.StoreId, m.ChatId;
  UPDATE dbo.Plans SET Features = ISNULL(Features + NCHAR(10), N'') + N'ابعت عروضك لزباينك على الواتساب'
    WHERE IsDeleted = 0 AND (Features IS NULL OR Features NOT LIKE N'%ابعت عروضك%');
  INSERT INTO dbo.Migrations(Name) VALUES ('offers');
END
-- ---------- Telegram (Telegram.cs, 2026-11-23): the store's own Telegram bot answers its customers ----------
-- TgLinks: one bot per store. Token encrypted (Secrets.Protect); Secret = what Telegram sends back in X-Telegram-Bot-Api-Secret-Token
-- on this bot's webhook (api/tg-webhook.ashx?b=<BotId>). Managed = made through Sellybot's manager bot (OwnerTgId = the Telegram
-- account that made it), else the owner's own bot from @BotFather. Its chats go in dbo.MetaMessages with Channel 'tg'.
IF OBJECT_ID('dbo.TgLinks') IS NULL
BEGIN
  CREATE TABLE dbo.TgLinks(
    StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    BotId BIGINT NOT NULL, Username NVARCHAR(64) NULL, Name NVARCHAR(200) NULL,
    Token NVARCHAR(1000) NOT NULL, Secret NVARCHAR(64) NOT NULL,
    Managed BIT NOT NULL DEFAULT 0, OwnerTgId BIGINT NULL,
    Enabled BIT NOT NULL DEFAULT 1, Status NVARCHAR(400) NULL, LastAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_TgLinks_Bot ON dbo.TgLinks(BotId);   -- a bot answers for one store only
END
-- «اعمل بوت متجرك»: the link t.me/<manager>?start=<Code>, good for 30 minutes. TgUserId = the Telegram account that pressed
-- Start with it (only that account's new bot counts); UsedAt = its bot came; Error = why that bot wasn't linked.
IF OBJECT_ID('dbo.TgStarts') IS NULL
BEGIN
  CREATE TABLE dbo.TgStarts(
    Code NVARCHAR(64) NOT NULL PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    TgUserId BIGINT NULL, StartedAt DATETIME2 NULL, UsedAt DATETIME2 NULL, Error NVARCHAR(400) NULL,
    ExpiresAt DATETIME2 NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_TgStarts_User ON dbo.TgStarts(TgUserId, UsedAt);
  CREATE INDEX IX_TgStarts_Store ON dbo.TgStarts(StoreId, CreatedAt);
END
-- once: every plan's card says Telegram too (open to every plan, like Messenger and Instagram)
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'telegram')
BEGIN
  UPDATE dbo.Plans SET Features = REPLACE(Features, N'المسنجر والإنستجرام', N'المسنجر والإنستجرام وتيليجرام')
    WHERE IsDeleted = 0 AND Features LIKE N'%المسنجر والإنستجرام%' AND Features NOT LIKE N'%تيليجرام%';
  UPDATE dbo.Plans SET Features = ISNULL(Features + NCHAR(10), N'') + N'المساعد على تيليجرام'
    WHERE IsDeleted = 0 AND (Features IS NULL OR Features NOT LIKE N'%تيليجرام%');
  INSERT INTO dbo.Migrations(Name) VALUES ('telegram');
END
-- ---------- «ابعت عرض» on Telegram (2026-11-23, the user): the offer goes to the store's bot's chats too ----------
-- TgContacts: everyone who wrote to the store's bot or pressed Start (kept, like BcContacts.WaLastAt; MetaMessages go after
-- 60 days). StoppedAt + StopWhy: 'stop' = sent «وقف» / /stop after an offer; 'blocked' = blocked the bot (cleared when they write again).
IF OBJECT_ID('dbo.TgContacts') IS NULL
  CREATE TABLE dbo.TgContacts(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    ChatId NVARCHAR(20) NOT NULL, Name NVARCHAR(100) NULL,
    LastAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), StoppedAt DATETIME2 NULL, StopWhy NVARCHAR(8) NULL,
    PRIMARY KEY (StoreId, ChatId));
-- an offer's row says where it goes: 'wa' (Phone = the number) or 'tg' (Phone = the Telegram chat id)
IF COL_LENGTH('dbo.BcSends', 'Channel') IS NULL ALTER TABLE dbo.BcSends ADD Channel NVARCHAR(4) NOT NULL CONSTRAINT DF_BcSends_Channel DEFAULT 'wa';
-- our own WhatsApp server's ticks (2026-11-30): Status 'sent' = one grey tick, 'delivered' = reached the phone (two ticks), ReadAt = blue ticks
IF COL_LENGTH('dbo.BcSends', 'DeliveredAt') IS NULL ALTER TABLE dbo.BcSends ADD DeliveredAt DATETIME2 NULL, ReadAt DATETIME2 NULL;
-- the admin's message (MerchantReach.cs, 2026-11-30): 'c' = someone who wrote to Sellybot's number, not a merchant (gets the «وقف» line)
IF COL_LENGTH('dbo.BcSends', 'Kind') IS NULL ALTER TABLE dbo.BcSends ADD Kind NVARCHAR(2) NULL;
-- the offer's picture as Telegram keeps it after the first send (file_id), so it's uploaded once per offer
IF COL_LENGTH('dbo.Broadcasts', 'TgPhoto') IS NULL ALTER TABLE dbo.Broadcasts ADD TgPhoto NVARCHAR(300) NULL;
-- once: the chats the bots had before this (customers' messages still kept)
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'tg-offers')
BEGIN
  INSERT INTO dbo.TgContacts(StoreId, ChatId, LastAt)
    SELECT StoreId, ChatId, MAX(CreatedAt) FROM dbo.MetaMessages WHERE Channel = 'tg' AND FromCustomer = 1 AND LEN(ChatId) <= 20 GROUP BY StoreId, ChatId;
  INSERT INTO dbo.Migrations(Name) VALUES ('tg-offers');
END
-- ---------- more than one WhatsApp number + the store's team (WaLines.cs, 2026-11-24, the user) ----------
-- WaLines: the store's extra WhatsApp numbers (the main one stays in Stores.WaInstance / WaNumber, line 0). Each is a number on
-- Sellybot's Wapilot account linked by QR. Want = the number the owner said they'll link; Number = the phone actually linked;
-- Staff = who holds it (optional). The bot answers on every line the subscription covers (WaLines.Allowed).
IF OBJECT_ID('dbo.WaLines') IS NULL
BEGIN
  CREATE TABLE dbo.WaLines(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Instance NVARCHAR(150) NULL, Number NVARCHAR(20) NULL, Want NVARCHAR(20) NULL, Staff NVARCHAR(60) NULL,
    Status NVARCHAR(400) NULL, LastAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_WaLines_Store ON dbo.WaLines(StoreId, Id);
  CREATE UNIQUE INDEX UX_WaLines_Instance ON dbo.WaLines(Instance) WHERE Instance IS NOT NULL;
END
-- WaStaff: who holds the main number · WaCount: how many WhatsApp numbers are paid for on top of the plan's own (WaLines.cs)
-- ReportLine: the line the reports and the owner's alerts go out from (0 = the main number) · TeamTurn: whose turn the next alert is
IF COL_LENGTH('dbo.Stores', 'WaStaff') IS NULL ALTER TABLE dbo.Stores ADD WaStaff NVARCHAR(60) NULL,
  WaCount INT NOT NULL CONSTRAINT DF_Stores_WaCount DEFAULT 1, ReportLine INT NOT NULL CONSTRAINT DF_Stores_ReportLine DEFAULT 0,
  TeamTurn INT NOT NULL CONSTRAINT DF_Stores_TeamTurn DEFAULT 0;
-- when the store took a number on our WhatsApp server for its QR (WaBridge.Watch gives back one no phone linked)
IF COL_LENGTH('dbo.Stores', 'WaPickedAt') IS NULL
BEGIN
  ALTER TABLE dbo.Stores ADD WaPickedAt DATETIME2 NULL;
  EXEC sp_executesql N'UPDATE dbo.Stores SET WaPickedAt = SYSUTCDATETIME() WHERE WaInstance IS NOT NULL;';
END
-- which number a message came to / went out from (0 = the main number)
IF COL_LENGTH('dbo.WaMessages', 'Line') IS NULL ALTER TABLE dbo.WaMessages ADD Line INT NOT NULL CONSTRAINT DF_WaMessages_Line DEFAULT 0;
-- a handoff: the number the customer wrote to, and who on the team the alert went to
IF COL_LENGTH('dbo.Handoffs', 'Line') IS NULL ALTER TABLE dbo.Handoffs ADD Line INT NULL, ToName NVARCHAR(60) NULL, ToPhone NVARCHAR(20) NULL;
-- «زباين محتاجينك» (Needs.cs): a handoff the store dealt with (DoneHow: button / reply / chat / old). The ones older than 3 days when the page came count as done
IF COL_LENGTH('dbo.Handoffs', 'DoneAt') IS NULL
BEGIN
  ALTER TABLE dbo.Handoffs ADD DoneAt DATETIME2 NULL, DoneBy NVARCHAR(60) NULL, DoneHow VARCHAR(10) NULL;
  EXEC sp_executesql N'UPDATE dbo.Handoffs SET DoneAt = SYSUTCDATETIME(), DoneHow = ''old'' WHERE CreatedAt < DATEADD(DAY, -3, SYSUTCDATETIME());';
END
-- how many numbers a WhatsApp request / payment is for
IF COL_LENGTH('dbo.PlanRequests', 'WaCount') IS NULL ALTER TABLE dbo.PlanRequests ADD WaCount INT NULL;
IF COL_LENGTH('dbo.Subscriptions', 'WaCount') IS NULL ALTER TABLE dbo.Subscriptions ADD WaCount INT NULL;
-- ---------- following up an order confirmation nobody answered (Followup.cs, 2026-11-24) ----------
-- Stores.OcFollow: hours before the reminder, and again before the team is told to call (0 = off). RemindedAt: the reminder went;
-- AlertedAt / AlertTo: still no answer, and who was told to call the customer
IF COL_LENGTH('dbo.Stores', 'OcFollow') IS NULL ALTER TABLE dbo.Stores ADD OcFollow INT NOT NULL CONSTRAINT DF_Stores_OcFollow DEFAULT 3;
IF COL_LENGTH('dbo.OrderConfirms', 'RemindedAt') IS NULL ALTER TABLE dbo.OrderConfirms ADD RemindedAt DATETIME2 NULL, AlertedAt DATETIME2 NULL, AlertTo NVARCHAR(80) NULL;
IF COL_LENGTH('dbo.EoConfirms', 'RemindedAt') IS NULL ALTER TABLE dbo.EoConfirms ADD RemindedAt DATETIME2 NULL, AlertedAt DATETIME2 NULL, AlertTo NVARCHAR(80) NULL;
-- ---------- the morning summary on WhatsApp (WeeklyReport.cs): every day at 9, next to the weekly report ----------
IF COL_LENGTH('dbo.Stores', 'ReportDaily') IS NULL ALTER TABLE dbo.Stores ADD ReportDaily BIT NOT NULL CONSTRAINT DF_Stores_ReportDaily DEFAULT 0, ReportDayAt DATETIME2 NULL;
-- ---------- «فكّر معانا» (Council.cs, 2026-11-24, the user): its own prepaid tokens, apart from the plan ----------
-- CouncilWallets: what's left (Balance, never below 0, no expiry) and the free tokens it started with · CouncilLedger: every change
-- (free / topup / session / follow / gift) · CouncilSessions: an idea and the council's answer, or (ParentId) a follow-up on one and
-- its reply; Tokens = what Claude used, Charged = what the wallet paid (0 without an answer), Units = Claude's cost the way Finance counts it · CouncilTopups: paid by transfer, approved by the
-- super admin (-> Subscriptions, Kind 'council'). One payment backs one request, here and in PlanRequests (Billing.RefUsed).
IF OBJECT_ID('dbo.CouncilWallets') IS NULL
  CREATE TABLE dbo.CouncilWallets(
    StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Balance BIGINT NOT NULL DEFAULT 0, Free BIGINT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.CouncilLedger') IS NULL
BEGIN
  CREATE TABLE dbo.CouncilLedger(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Kind NVARCHAR(10) NOT NULL, Tokens BIGINT NOT NULL, RefId INT NULL, Note NVARCHAR(200) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_CouncilLedger_Store ON dbo.CouncilLedger(StoreId, Id);
END
IF OBJECT_ID('dbo.CouncilSessions') IS NULL
BEGIN
  CREATE TABLE dbo.CouncilSessions(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Idea NVARCHAR(3000) NOT NULL, UseData BIT NOT NULL DEFAULT 1, ParentId INT NULL,   -- ParentId: the idea this message follows up on
    Status NVARCHAR(10) NOT NULL DEFAULT 'running',     -- running / done / failed / no (not a decision, not about this idea)
    Answer NVARCHAR(MAX) NULL,
    InTok INT NOT NULL DEFAULT 0, CacheWrite INT NOT NULL DEFAULT 0, CacheRead INT NOT NULL DEFAULT 0, OutTok INT NOT NULL DEFAULT 0,
    Tokens INT NOT NULL DEFAULT 0, Charged INT NOT NULL DEFAULT 0, Units BIGINT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), DoneAt DATETIME2 NULL);
  CREATE INDEX IX_CouncilSessions_Store ON dbo.CouncilSessions(StoreId, Id);
END
IF COL_LENGTH('dbo.CouncilSessions', 'ParentId') IS NULL ALTER TABLE dbo.CouncilSessions ADD ParentId INT NULL;
IF OBJECT_ID('dbo.CouncilTopups') IS NULL
BEGIN
  CREATE TABLE dbo.CouncilTopups(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    AmountEgp DECIMAL(12,2) NOT NULL, Tokens BIGINT NOT NULL, Per1k DECIMAL(12,4) NOT NULL,   -- the price per 1000 tokens the owner saw
    PaymentMethod NVARCHAR(40) NULL, PaymentRef NVARCHAR(100) NULL, RefNo NVARCHAR(40) NOT NULL, Note NVARCHAR(500) NULL,
    Status NVARCHAR(12) NOT NULL DEFAULT 'pending', AdminNote NVARCHAR(400) NULL, SubscriptionId INT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), DecidedAt DATETIME2 NULL);
  CREATE INDEX IX_CouncilTopups_Store ON dbo.CouncilTopups(StoreId, Id);
  EXEC sp_executesql N'CREATE UNIQUE INDEX UX_CouncilTopups_RefNo ON dbo.CouncilTopups(RefNo) WHERE Status IN (''pending'', ''approved'');';
END
-- Every run of the background jobs (Jobs.cs), kept 8 days: when it started, what started it (timer / health / cron / now), how long it took
IF OBJECT_ID('dbo.JobRuns') IS NULL
BEGIN
  CREATE TABLE dbo.JobRuns(Id BIGINT IDENTITY(1,1) PRIMARY KEY, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), Src NVARCHAR(10) NOT NULL, Ms INT NULL);
  CREATE INDEX IX_JobRuns_At ON dbo.JobRuns(At) INCLUDE (Src, Ms);
END
-- ---------- «زبايني» (Crm.cs, 2026-11-25, the user): a file per customer, ready-made groups, the returns alert ----------
-- CrmOrders: the store's orders (shopify / eo / excel / hand), one row each. Status: open / shipped / delivered / returned / cancelled.
-- ByHand = the owner set the status (the store's system doesn't change it any more) · Gone = the customer was erased (no name or
-- number is kept, nor brought back) · Alert: due / shown / sent / failed / late (the returns alert), ok = the owner checked it.
IF OBJECT_ID('dbo.CrmOrders') IS NULL
BEGIN
  CREATE TABLE dbo.CrmOrders(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Source NVARCHAR(10) NOT NULL, OrderId NVARCHAR(64) NOT NULL,
    OrderName NVARCHAR(40) NULL, Phone NVARCHAR(20) NULL, Customer NVARCHAR(100) NULL, City NVARCHAR(80) NULL,
    Total DECIMAL(12,2) NULL, Currency NVARCHAR(8) NULL, Items NVARCHAR(300) NULL,
    Status NVARCHAR(10) NOT NULL DEFAULT 'open', ByHand BIT NOT NULL DEFAULT 0, Gone BIT NOT NULL DEFAULT 0,
    Alert NVARCHAR(10) NULL, AlertNote NVARCHAR(200) NULL,
    OrderedAt DATETIME2 NOT NULL, StatusAt DATETIME2 NULL, CheckedAt DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_CrmOrders_Order ON dbo.CrmOrders(StoreId, Source, OrderId);   -- a webhook may come twice, and the pull sees it again
  CREATE INDEX IX_CrmOrders_Phone ON dbo.CrmOrders(StoreId, Phone) INCLUDE (Status, Total, OrderedAt);
  CREATE INDEX IX_CrmOrders_Alert ON dbo.CrmOrders(Alert) WHERE Alert IS NOT NULL;
END
-- what the owner wrote about a customer. Mark: star (مهم) / follow (محتاج متابعة) / whole (جملة) / block (ماتشحنلوش)
IF OBJECT_ID('dbo.CrmNotes') IS NULL
  CREATE TABLE dbo.CrmNotes(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Phone NVARCHAR(20) NOT NULL,
    Name NVARCHAR(100) NULL, Note NVARCHAR(1000) NULL, Mark NVARCHAR(10) NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY (StoreId, Phone));
-- CrmAlert: the returns alert on WhatsApp · CrmShopAt: Shopify's orders are known up to here · CrmTryAt: the last pull started ·
-- CrmHooked: new Shopify orders come by webhook. WaOptOuts.ByOwner: the owner stopped this number's messages, not the customer («وقف»)
IF COL_LENGTH('dbo.Stores', 'CrmAlert') IS NULL ALTER TABLE dbo.Stores ADD CrmAlert BIT NOT NULL CONSTRAINT DF_Stores_CrmAlert DEFAULT 1,
  CrmShopAt DATETIME2 NULL, CrmTryAt DATETIME2 NULL, CrmHooked BIT NOT NULL CONSTRAINT DF_Stores_CrmHooked DEFAULT 0;
-- CrmFull: Shopify's whole order history, once the owner allows read_all_orders: 0 not yet · 1 being brought · 2 done
IF COL_LENGTH('dbo.Stores', 'CrmFull') IS NULL ALTER TABLE dbo.Stores ADD CrmFull TINYINT NOT NULL CONSTRAINT DF_Stores_CrmFull DEFAULT 0;
IF COL_LENGTH('dbo.WaOptOuts', 'ByOwner') IS NULL ALTER TABLE dbo.WaOptOuts ADD ByOwner BIT NOT NULL CONSTRAINT DF_WaOptOuts_ByOwner DEFAULT 0;
-- a merchant's second store and its main one (ShopBrands.cs): made here, not with the stores' tables, because the admin's list reads it
IF COL_LENGTH('dbo.Stores', 'ParentId') IS NULL ALTER TABLE dbo.Stores ADD ParentId INT NULL;
-- once: the orders the confirmation messages know already, and the plans (the file: every plan; the groups and the returns alert: from «المتقدمة»)
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'crm')
BEGIN
  BEGIN TRY   -- best effort: the site starts either way
  INSERT INTO dbo.CrmOrders(StoreId, Source, OrderId, OrderName, Phone, Customer, Total, Currency, Status, OrderedAt, StatusAt)
    SELECT o.StoreId, 'shopify', CAST(o.OrderId AS NVARCHAR(64)), o.OrderName, CASE WHEN LEN(o.Phone)=10 AND o.Phone LIKE '1%' THEN '20' + o.Phone ELSE o.Phone END, o.Customer,
      CASE WHEN v.N LIKE '[0-9]%' AND v.N NOT LIKE '%[^0-9.]%' AND LEN(v.N) < 11 THEN CAST(v.N AS DECIMAL(12,2)) END, CASE WHEN o.Total LIKE N'% EGP' THEN N'ج.م' ELSE NULLIF(LEFT(LTRIM(SUBSTRING(o.Total, CHARINDEX(' ', o.Total + ' '), 20)), 8), '') END, CASE WHEN o.Status='cancelled' THEN 'cancelled' ELSE 'open' END, o.CreatedAt, o.AnsweredAt
    FROM dbo.OrderConfirms o CROSS APPLY (SELECT REPLACE(LEFT(o.Total, CHARINDEX(' ', o.Total + ' ') - 1), ',', '') AS N) v
    WHERE NOT EXISTS (SELECT 1 FROM dbo.CrmOrders x WHERE x.StoreId=o.StoreId AND x.Source='shopify' AND x.OrderId=CAST(o.OrderId AS NVARCHAR(64)));
  INSERT INTO dbo.CrmOrders(StoreId, Source, OrderId, OrderName, Phone, Customer, Total, Status, OrderedAt, StatusAt)
    SELECT o.StoreId, 'eo', o.OrderId, o.OrderName, CASE WHEN LEN(o.Phone)=10 AND o.Phone LIKE '1%' THEN '20' + o.Phone ELSE o.Phone END, o.Customer,
      CASE WHEN v.N LIKE '[0-9]%' AND v.N NOT LIKE '%[^0-9.]%' AND LEN(v.N) < 11 THEN CAST(v.N AS DECIMAL(12,2)) END, CASE WHEN o.Status='cancelled' THEN 'cancelled' ELSE 'open' END, o.CreatedAt, o.AnsweredAt
    FROM dbo.EoConfirms o CROSS APPLY (SELECT REPLACE(LEFT(o.Total, CHARINDEX(' ', o.Total + ' ') - 1), ',', '') AS N) v
    WHERE NOT EXISTS (SELECT 1 FROM dbo.CrmOrders x WHERE x.StoreId=o.StoreId AND x.Source='eo' AND x.OrderId=o.OrderId);
  END TRY BEGIN CATCH END CATCH
  DECLARE @advPlan INT = (SELECT TOP 1 Id FROM dbo.Plans WHERE Name = N'المتقدمة' AND IsDeleted = 0 ORDER BY Id);
  IF @advPlan IS NOT NULL
    MERGE dbo.AppSettings AS t USING (VALUES (N'MinPlan_crmgroups'), (N'MinPlan_returns')) AS x([Key]) ON t.[Key] = x.[Key]
      WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (x.[Key], CAST(@advPlan AS NVARCHAR(20)));
  UPDATE dbo.Plans SET Features = ISNULL(Features + NCHAR(10), N'') + N'«زبايني»: ملف لكل زبون بأوردراته'
    WHERE IsDeleted = 0 AND (Features IS NULL OR (Features NOT LIKE N'%«زبايني»%' AND Features NOT LIKE N'%كل مميزات%'));
  UPDATE p SET Features = p.Features + NCHAR(10) + N'مجموعات زباين جاهزة وتنبيه المرتجع'
    FROM dbo.Plans p WHERE p.IsDeleted = 0 AND p.IncludesWa = 0 AND p.Features NOT LIKE N'%تنبيه المرتجع%' AND p.Features NOT LIKE N'%كل مميزات المتقدمة%'
      AND (@advPlan IS NULL OR p.SortOrder >= (SELECT SortOrder FROM dbo.Plans WHERE Id = @advPlan));
  INSERT INTO dbo.Migrations(Name) VALUES ('crm');
END
-- «الاقتصادية» at 550 instead of 850 for a limited time, its end not said (the user, 2026-12-01): its own offer, 300 off, no end
-- date. The admin ends it from «🏷️ خصم» on the plan.
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'economy-550')
BEGIN
  UPDATE dbo.Plans SET DiscountType = 'amount', DiscountValue = PriceEgp - 550, DiscountLabel = N'عرض لفترة محدودة', DiscountEndsAt = NULL
    WHERE Name = N'الاقتصادية' AND IsDeleted = 0 AND PriceEgp > 550;
  INSERT INTO dbo.Migrations(Name) VALUES ('economy-550');
END
-- «عرض الشهرين» (the user, 2026-12-10): the plan itself. The code for it (once per merchant, no app-gift code) went live on 2026-12-09, but the plan
-- was never created, so nobody saw it. It copies «الاقتصادية» (features, allowance, WhatsApp in the price), 60 days for 700 EGP (1100 with a 400 offer
-- that shows struck through; 800 = a 300 offer since 2026-12-26, the user: «عرض الشهرين بقا ب 800ج مش ب 700ج», set on the live row by hand). Through sp_executesql: the OncePerStore / NoAppGift columns are added earlier in this same batch. The admin can edit or hide it in «الباقات».
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'two-months-plan')
BEGIN
  EXEC sp_executesql N'
    IF NOT EXISTS (SELECT 1 FROM dbo.Plans WHERE Name = N''عرض الشهرين'' AND IsDeleted = 0)
      INSERT INTO dbo.Plans(Name, Description, Features, PriceEgp, UsdBudget, TokenLimit, DurationDays, IsActive, IsFeatured, SortOrder,
                            DiscountType, DiscountValue, DiscountLabel, DiscountEndsAt, IncludesWa, NoDiscounts, OncePerStore, NoAppGift)
      SELECT TOP 1 N''عرض الشهرين'', N''شهرين بـ 800 ج.م، مرة واحدة لكل تاجر'', Features, 1100, UsdBudget, TokenLimit, 60, 1, 0, SortOrder,
             ''amount'', 300, N''عرض الشهرين'', NULL, 1, 1, 1, 1
        FROM dbo.Plans WHERE Name = N''الاقتصادية'' AND IsDeleted = 0 ORDER BY Id;';
  INSERT INTO dbo.Migrations(Name) VALUES ('two-months-plan');
END
-- «عرض الشهرين» is one balance of 6,000 messages from the day it starts, not 3,000 a month (the user, 2026-12-16). Stores.PoolFrom = when
-- that balance started (Billing.Activate); a store that took the offer before keeps its 3,000 a month (PoolFrom stays null).
IF COL_LENGTH('dbo.Stores', 'PoolFrom') IS NULL ALTER TABLE dbo.Stores ADD PoolFrom DATETIME2 NULL;
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'two-months-one-balance')
BEGIN
  EXEC sp_executesql N'UPDATE dbo.Plans SET TokenLimit = TokenLimit * 2, UsdBudget = UsdBudget * 2
    WHERE OncePerStore = 1 AND DurationDays = 60 AND IsDeleted = 0 AND TokenLimit <= 11100000;';
  INSERT INTO dbo.Migrations(Name) VALUES ('two-months-one-balance');
END
-- WhatsApp inside every plan (the user, 2026-12-01: «مش هيبقى فيه اضافه ٣٠٠ج للواتس واسعار الباقات هتبقى جواها الواتس اب»):
-- every plan takes IncludesWa, and its card gets the WhatsApp line under its first one. The prices stay (the admin changes them in
-- «الباقات»). Stores that paid the separate service keep the time they paid for (Stores.WaUntil); extra numbers stay paid (WaLines.cs).
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'wa-in-every-plan')
BEGIN
  UPDATE dbo.Plans SET Features = CASE WHEN CHARINDEX(NCHAR(10), Features) > 0
      THEN LEFT(Features, CHARINDEX(NCHAR(10), Features)) + N'الواتساب جوه الباقة من غير اشتراك زيادة' + NCHAR(10) + SUBSTRING(Features, CHARINDEX(NCHAR(10), Features) + 1, LEN(Features))
      ELSE ISNULL(NULLIF(Features, N'') + NCHAR(10), N'') + N'الواتساب جوه الباقة من غير اشتراك زيادة' END
    WHERE IsDeleted = 0 AND IncludesWa = 0 AND (Features IS NULL OR Features NOT LIKE N'%الواتساب جوه الباقة%');
  UPDATE dbo.Plans SET IncludesWa = 1 WHERE IsDeleted = 0 AND IncludesWa = 0;
  INSERT INTO dbo.Migrations(Name) VALUES ('wa-in-every-plan');
END
-- SellyChat («💬 محادثاتي», Inbox.cs): a row per customer chat on any channel (kept up to date as messages are saved), the team's
-- private notes, the employees (their own sign-in), saved replies, and the pictures the team sends (kept 30 days).
-- The first try (Chatwoot on its own server, 2026-11-26) left four empty tables: dropped once.
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'inbox-drop-chatwoot')
BEGIN
  IF OBJECT_ID('dbo.ScConvs') IS NOT NULL DROP TABLE dbo.ScConvs;
  IF OBJECT_ID('dbo.ScInboxes') IS NOT NULL DROP TABLE dbo.ScInboxes;
  IF OBJECT_ID('dbo.ScAgents') IS NOT NULL DROP TABLE dbo.ScAgents;
  IF OBJECT_ID('dbo.ScLinks') IS NOT NULL DROP TABLE dbo.ScLinks;
  INSERT INTO dbo.Migrations(Name) VALUES ('inbox-drop-chatwoot');
END
IF OBJECT_ID('dbo.InboxChats') IS NULL
BEGIN
  CREATE TABLE dbo.InboxChats(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Chan NVARCHAR(10) NOT NULL, ChatId NVARCHAR(100) NOT NULL,
    Name NVARCHAR(100) NULL, LastAt DATETIME2 NOT NULL, LastText NVARCHAR(200) NULL, LastFrom TINYINT NOT NULL, LastCustomerAt DATETIME2 NULL,
    Unread INT NOT NULL DEFAULT 0, Status NVARCHAR(8) NOT NULL DEFAULT 'open', AssignedTo INT NULL, BotOff BIT NOT NULL DEFAULT 0, NeedsHuman BIT NOT NULL DEFAULT 0,
    PRIMARY KEY (StoreId, Chan, ChatId));
  CREATE INDEX IX_InboxChats_Last ON dbo.InboxChats(StoreId, Status, LastAt DESC);
END
-- the name the customer's own WhatsApp shows (push_name from the bridge): «محادثاتي» and «❓ أسئلة المساعد ماعرفش يرد عليها» (2026-12-07)
IF COL_LENGTH('dbo.InboxChats', 'ProfileName') IS NULL ALTER TABLE dbo.InboxChats ADD ProfileName NVARCHAR(100) NULL;
-- «خلّي المساعد يرد دلوقتي» (2026-12-10): the owner's messages before this moment no longer keep the assistant quiet in that chat
IF COL_LENGTH('dbo.InboxChats', 'ResumedAt') IS NULL ALTER TABLE dbo.InboxChats ADD ResumedAt DATETIME2 NULL;
IF OBJECT_ID('dbo.InboxStaff') IS NULL
BEGIN
  CREATE TABLE dbo.InboxStaff(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Name NVARCHAR(60) NOT NULL, Email NVARCHAR(150) NOT NULL, PasswordHash NVARCHAR(200) NOT NULL, Ver INT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), LastAt DATETIME2 NULL);
  CREATE UNIQUE INDEX UX_InboxStaff_Email ON dbo.InboxStaff(Email);
END
IF OBJECT_ID('dbo.InboxNotes') IS NULL
BEGIN
  CREATE TABLE dbo.InboxNotes(Id BIGINT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Chan NVARCHAR(10) NOT NULL, ChatId NVARCHAR(100) NOT NULL, StaffId INT NOT NULL, Text NVARCHAR(1000) NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_InboxNotes_Chat ON dbo.InboxNotes(StoreId, Chan, ChatId, Id);
END
IF OBJECT_ID('dbo.InboxSnippets') IS NULL
  CREATE TABLE dbo.InboxSnippets(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Title NVARCHAR(40) NOT NULL, Body NVARCHAR(1000) NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF OBJECT_ID('dbo.InboxFiles') IS NULL
  CREATE TABLE dbo.InboxFiles(K NVARCHAR(40) NOT NULL PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Mime NVARCHAR(40) NOT NULL, Data VARBINARY(MAX) NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
-- once: the chats of the last 14 days that have a customer message, so the list isn't empty on the first day
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'inbox')
BEGIN
  BEGIN TRY
  INSERT INTO dbo.InboxChats(StoreId, Chan, ChatId, LastAt, LastText, LastFrom, LastCustomerAt, Unread)
    SELECT x.StoreId, 'wa' + CAST(x.Line AS NVARCHAR(6)), x.ChatId, x.CreatedAt, LEFT(x.Body, 140), CASE WHEN x.FromCustomer = 1 THEN 1 WHEN x.MsgId LIKE 'owner:%' THEN 3 ELSE 2 END, x.LastCust, 0
    FROM (SELECT m.StoreId, m.Line, m.ChatId, m.CreatedAt, m.Body, m.FromCustomer, m.MsgId, ROW_NUMBER() OVER (PARTITION BY m.StoreId, m.Line, m.ChatId ORDER BY m.Id DESC) AS N,
            MAX(CASE WHEN m.FromCustomer = 1 THEN m.CreatedAt END) OVER (PARTITION BY m.StoreId, m.Line, m.ChatId) AS LastCust
          FROM dbo.WaMessages m WHERE m.CreatedAt > DATEADD(DAY,-14,SYSUTCDATETIME())) x
    WHERE x.N = 1 AND x.LastCust IS NOT NULL;
  INSERT INTO dbo.InboxChats(StoreId, Chan, ChatId, LastAt, LastText, LastFrom, LastCustomerAt, Unread)
    SELECT x.StoreId, x.Channel, x.ChatId, x.CreatedAt, LEFT(x.Body, 140), CASE WHEN x.FromCustomer = 1 THEN 1 WHEN x.MsgId LIKE 'owner:%' THEN 3 ELSE 2 END, x.LastCust, 0
    FROM (SELECT m.StoreId, m.Channel, m.ChatId, m.CreatedAt, m.Body, m.FromCustomer, m.MsgId, ROW_NUMBER() OVER (PARTITION BY m.StoreId, m.Channel, m.ChatId ORDER BY m.Id DESC) AS N,
            MAX(CASE WHEN m.FromCustomer = 1 THEN m.CreatedAt END) OVER (PARTITION BY m.StoreId, m.Channel, m.ChatId) AS LastCust
          FROM dbo.MetaMessages m WHERE m.CreatedAt > DATEADD(DAY,-14,SYSUTCDATETIME()) AND m.Channel IN ('fb','ig','tg')) x
    WHERE x.N = 1 AND x.LastCust IS NOT NULL;
  END TRY BEGIN CATCH END CATCH
  INSERT INTO dbo.Migrations(Name) VALUES ('inbox');
END
-- once (2026-11-30, «محادثاتي» was missing chats): every stored chat that isn't listed yet, with a customer message or the owner
-- writing by hand, whatever its age; the ones quiet for 3 days come in as «خلصت»
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'inbox-all')
BEGIN
  BEGIN TRY
  INSERT INTO dbo.InboxChats(StoreId, Chan, ChatId, LastAt, LastText, LastFrom, LastCustomerAt, Unread, Status)
    SELECT x.StoreId, 'wa' + CAST(x.Line AS NVARCHAR(6)), x.ChatId, x.CreatedAt, LEFT(x.Body, 140), CASE WHEN x.FromCustomer = 1 THEN 1 WHEN x.MsgId LIKE 'owner:%' THEN 3 ELSE 2 END, x.LastCust, 0,
      CASE WHEN x.CreatedAt > DATEADD(DAY,-3,SYSUTCDATETIME()) THEN 'open' ELSE 'done' END
    FROM (SELECT m.StoreId, m.Line, m.ChatId, m.CreatedAt, m.Body, m.FromCustomer, m.MsgId, ROW_NUMBER() OVER (PARTITION BY m.StoreId, m.Line, m.ChatId ORDER BY m.Id DESC) AS N,
            MAX(CASE WHEN m.FromCustomer = 1 THEN m.CreatedAt END) OVER (PARTITION BY m.StoreId, m.Line, m.ChatId) AS LastCust,
            MAX(CASE WHEN m.FromCustomer = 1 OR m.MsgId LIKE 'owner:%' THEN 1 ELSE 0 END) OVER (PARTITION BY m.StoreId, m.Line, m.ChatId) AS Talk
          FROM dbo.WaMessages m) x
    WHERE x.N = 1 AND x.Talk = 1 AND LEN(x.ChatId) <= 100
      AND NOT EXISTS (SELECT 1 FROM dbo.InboxChats i WHERE i.StoreId = x.StoreId AND i.Chan = 'wa' + CAST(x.Line AS NVARCHAR(6)) AND i.ChatId = x.ChatId);
  INSERT INTO dbo.InboxChats(StoreId, Chan, ChatId, LastAt, LastText, LastFrom, LastCustomerAt, Unread, Status)
    SELECT x.StoreId, x.Channel, x.ChatId, x.CreatedAt, LEFT(x.Body, 140), CASE WHEN x.FromCustomer = 1 THEN 1 WHEN x.MsgId LIKE 'owner:%' THEN 3 ELSE 2 END, x.LastCust, 0,
      CASE WHEN x.CreatedAt > DATEADD(DAY,-3,SYSUTCDATETIME()) THEN 'open' ELSE 'done' END
    FROM (SELECT m.StoreId, m.Channel, m.ChatId, m.CreatedAt, m.Body, m.FromCustomer, m.MsgId, ROW_NUMBER() OVER (PARTITION BY m.StoreId, m.Channel, m.ChatId ORDER BY m.Id DESC) AS N,
            MAX(CASE WHEN m.FromCustomer = 1 THEN m.CreatedAt END) OVER (PARTITION BY m.StoreId, m.Channel, m.ChatId) AS LastCust,
            MAX(CASE WHEN m.FromCustomer = 1 OR m.MsgId LIKE 'owner:%' THEN 1 ELSE 0 END) OVER (PARTITION BY m.StoreId, m.Channel, m.ChatId) AS Talk
          FROM dbo.MetaMessages m WHERE m.Channel IN ('fb','ig','tg')) x
    WHERE x.N = 1 AND x.Talk = 1
      AND NOT EXISTS (SELECT 1 FROM dbo.InboxChats i WHERE i.StoreId = x.StoreId AND i.Chan = x.Channel AND i.ChatId = x.ChatId);
  END TRY BEGIN CATCH END CATCH
  INSERT INTO dbo.Migrations(Name) VALUES ('inbox-all');
END
-- ---------- the free trial is 7 days (2026-12-01, the user): from now on. Whoever signed up before this keeps the days they were promised
-- (Billing.TrialDays): TrialOldDays = the trial until now (FreeDays or 30), TrialOldBefore = this moment.
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'trial-7-days')
BEGIN
  DECLARE @oldTrial NVARCHAR(400) = (SELECT [Value] FROM dbo.AppSettings WHERE [Key] = N'FreeDays');
  IF ISNULL(TRY_CAST(@oldTrial AS INT), 0) <= 0 SET @oldTrial = N'30';
  MERGE dbo.AppSettings AS t USING (VALUES (N'TrialOldDays', @oldTrial), (N'TrialOldBefore', CONVERT(NVARCHAR(40), SYSUTCDATETIME(), 126)), (N'FreeDays', N'7')) AS x([Key], [Value]) ON t.[Key] = x.[Key]
    WHEN MATCHED THEN UPDATE SET [Value] = x.[Value]
    WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (x.[Key], x.[Value]);
  INSERT INTO dbo.Migrations(Name) VALUES ('trial-7-days');
END
-- ---------- the free trial, «متجري»'s free days and the WhatsApp free days are 3 each (2026-12-24, the user: «من بداية انهارده»). Whoever
-- signed up before the start of 24 Dec 2026 in Cairo (22:00 UTC the day before) keeps the trial they were promised (Billing.TrialDays):
-- TrialMidDays = the trial until now, TrialMidBefore = that moment. The store's and WhatsApp's days are code defaults (Shops.FreeDays,
-- WaAccount.FreeDays); a WaFreeDays row, if one was ever set, goes so the default holds.
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'trial-3-days')
BEGIN
  DECLARE @midTrial NVARCHAR(400) = (SELECT [Value] FROM dbo.AppSettings WHERE [Key] = N'FreeDays');
  IF ISNULL(TRY_CAST(@midTrial AS INT), 0) <= 0 SET @midTrial = N'7';
  MERGE dbo.AppSettings AS t USING (VALUES (N'TrialMidDays', @midTrial), (N'TrialMidBefore', N'2026-12-23T22:00:00'), (N'FreeDays', N'3')) AS x([Key], [Value]) ON t.[Key] = x.[Key]
    WHEN MATCHED THEN UPDATE SET [Value] = x.[Value]
    WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (x.[Key], x.[Value]);
  DELETE FROM dbo.AppSettings WHERE [Key] = N'WaFreeDays';
  INSERT INTO dbo.Migrations(Name) VALUES ('trial-3-days');
END
-- ---------- AppSettings.Value was NVARCHAR(400) (2026-12-02): the welcome card's texts (up to 1000) and its 7 default links didn't fit, so
-- its «حفظ» answered «حصلت مشكلة» (SQL truncation). Wide enough for every setting now.
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('dbo.AppSettings') AND name = 'Value' AND max_length <> -1)
  ALTER TABLE dbo.AppSettings ALTER COLUMN [Value] NVARCHAR(MAX) NULL;
-- ---------- WooCommerce (WooCommerce.cs, 2026-12-03, the user): the third store system, like EasyOrders ----------
IF COL_LENGTH('dbo.Stores', 'WooKey') IS NULL ALTER TABLE dbo.Stores ADD WooUrl NVARCHAR(300) NULL, WooKey NVARCHAR(1000) NULL, WooSecret NVARCHAR(1000) NULL,
  WooMode NVARCHAR(10) NULL, WooRest NVARCHAR(10) NULL, WooStatus NVARCHAR(400) NULL, WooSyncedAt DATETIME2 NULL,
  WooOrders BIT NOT NULL CONSTRAINT DF_Stores_WooOrders DEFAULT 0, WooOcOn BIT NOT NULL CONSTRAINT DF_Stores_WooOcOn DEFAULT 0,
  WooOcScope NVARCHAR(10) NOT NULL CONSTRAINT DF_Stores_WooOcScope DEFAULT 'all', WooDnOn BIT NOT NULL CONSTRAINT DF_Stores_WooDnOn DEFAULT 0,
  WooDnStatus NVARCHAR(60) NULL, WooHookKey NVARCHAR(64) NULL, WooHookAt DATETIME2 NULL, WooHookIds NVARCHAR(200) NULL, WooCurrency NVARCHAR(10) NULL;
-- ---------- Zid (Zid.cs, 2026-12-19, the user) ----------
IF COL_LENGTH('dbo.Stores', 'ZidShop') IS NULL ALTER TABLE dbo.Stores ADD ZidShop BIGINT NULL, ZidUrl NVARCHAR(300) NULL, ZidStatus NVARCHAR(400) NULL,
  ZidSyncedAt DATETIME2 NULL, ZidCurrency NVARCHAR(10) NULL;
IF COL_LENGTH('dbo.Stores', 'SiteBubbleOff') IS NULL ALTER TABLE dbo.Stores ADD SiteBubbleOff BIT NOT NULL CONSTRAINT DF_Stores_SiteBubbleOff DEFAULT 0;
-- the tokens, encrypted (NULL = Zid refused to renew them: link again); HookKey = the password our webhooks come back with
IF OBJECT_ID('dbo.ZidLinks') IS NULL CREATE TABLE dbo.ZidLinks(
  StoreId INT NOT NULL CONSTRAINT PK_ZidLinks PRIMARY KEY CONSTRAINT FK_ZidLinks_Stores REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
  Shop BIGINT NOT NULL CONSTRAINT UQ_ZidLinks_Shop UNIQUE, Auth NVARCHAR(MAX) NULL, Token NVARCHAR(MAX) NULL, Refresh NVARCHAR(MAX) NULL,
  TokenAt DATETIME2 NOT NULL CONSTRAINT DF_ZidLinks_At DEFAULT SYSUTCDATETIME(), HookKey NVARCHAR(64) NOT NULL);
-- our webhooks there: what the last check found (HookInfo) and the last notice that came (HookNote)
IF COL_LENGTH('dbo.ZidLinks', 'HookAt') IS NULL ALTER TABLE dbo.ZidLinks ADD HookAt DATETIME2 NULL, HookNote NVARCHAR(400) NULL, HookCheckAt DATETIME2 NULL, HookInfo NVARCHAR(400) NULL;
-- its orders in «زبايني» (ZidOrders.cs): when they were last read (NULL = the old ones haven't come yet)
IF COL_LENGTH('dbo.ZidLinks', 'CrmAt') IS NULL ALTER TABLE dbo.ZidLinks ADD CrmAt DATETIME2 NULL;
-- the plan (or the trial) a shop pays for in Zid (ZidPlan.cs, 2026-12-31): the same columns as dbo.SallaSubs. SubId = the period's start (Zid sends no id)
IF OBJECT_ID('dbo.ZidSubs') IS NULL CREATE TABLE dbo.ZidSubs(
  Shop BIGINT NOT NULL CONSTRAINT PK_ZidSubs PRIMARY KEY, SubId BIGINT NOT NULL, StoreId INT NULL CONSTRAINT FK_ZidSubs_Stores REFERENCES dbo.Stores(Id) ON DELETE SET NULL,
  PlanId INT NOT NULL, Price DECIMAL(10,2) NOT NULL, State NVARCHAR(12) NOT NULL, Live BIT NOT NULL, StartsAt DATETIME2 NOT NULL, EndsAt DATETIME2 NOT NULL,
  Bonus FLOAT NOT NULL, SetEnd DATETIME2 NULL, PaidTo DATETIME2 NULL, PaidPlan INT NOT NULL, At DATETIME2 NOT NULL CONSTRAINT DF_ZidSubs_At DEFAULT SYSUTCDATETIME(),
  INDEX IX_ZidSubs_Store (StoreId));
-- an approval from Zid waiting for its owner to sign in and say yes (Zid.Hold): 30 minutes, the tokens encrypted
IF OBJECT_ID('dbo.ZidHolds') IS NULL CREATE TABLE dbo.ZidHolds(
  Nonce NVARCHAR(64) NOT NULL CONSTRAINT PK_ZidHolds PRIMARY KEY, Shop BIGINT NOT NULL, Data NVARCHAR(MAX) NOT NULL,
  At DATETIME2 NOT NULL CONSTRAINT DF_ZidHolds_At DEFAULT SYSUTCDATETIME(), INDEX IX_ZidHolds_Shop (Shop));
-- ---------- Salla (Salla.cs, 2026-12-19, the user) ----------
IF COL_LENGTH('dbo.Stores', 'SallaShop') IS NULL ALTER TABLE dbo.Stores ADD SallaShop BIGINT NULL, SallaUrl NVARCHAR(300) NULL, SallaStatus NVARCHAR(400) NULL,
  SallaSyncedAt DATETIME2 NULL, SallaCurrency NVARCHAR(10) NULL;
-- a shop that installed the app; StoreId = the account its owner's code named (NULL = not yet). Tokens encrypted; Auth NULL with AuthUntil = dead, without = not here yet
IF OBJECT_ID('dbo.SallaLinks') IS NULL CREATE TABLE dbo.SallaLinks(
  Shop BIGINT NOT NULL CONSTRAINT PK_SallaLinks PRIMARY KEY, StoreId INT NULL CONSTRAINT FK_SallaLinks_Stores REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
  Auth NVARCHAR(MAX) NULL, Refresh NVARCHAR(MAX) NULL, AuthUntil DATETIME2 NULL, At DATETIME2 NOT NULL CONSTRAINT DF_SallaLinks_At DEFAULT SYSUTCDATETIME(),
  INDEX IX_SallaLinks_Store (StoreId));
-- the last message of Salla's for this shop, and the last one about an order with what we did with it (Salla.Heard, 2026-12-20)
IF COL_LENGTH('dbo.SallaLinks', 'HeardAt') IS NULL ALTER TABLE dbo.SallaLinks ADD HeardAt DATETIME2 NULL, OrderAt DATETIME2 NULL, OrderNote NVARCHAR(300) NULL;
-- when Salla's orders last came into «زبايني» (Salla.PullOrders); NULL = not yet
IF COL_LENGTH('dbo.SallaLinks', 'CrmAt') IS NULL ALTER TABLE dbo.SallaLinks ADD CrmAt DATETIME2 NULL;
-- the plan (or the trial) a shop pays for in Salla (SallaPlan.cs, 2026-12-20). SetEnd = the plan's end we wrote; PaidTo / PaidPlan = the last period given; Bonus = days he had from elsewhere
IF OBJECT_ID('dbo.SallaSubs') IS NULL CREATE TABLE dbo.SallaSubs(
  Shop BIGINT NOT NULL CONSTRAINT PK_SallaSubs PRIMARY KEY, SubId BIGINT NOT NULL, StoreId INT NULL CONSTRAINT FK_SallaSubs_Stores REFERENCES dbo.Stores(Id) ON DELETE SET NULL,
  PlanId INT NOT NULL, Price DECIMAL(10,2) NOT NULL, State NVARCHAR(12) NOT NULL, Live BIT NOT NULL, StartsAt DATETIME2 NOT NULL, EndsAt DATETIME2 NOT NULL,
  Bonus FLOAT NOT NULL, SetEnd DATETIME2 NULL, PaidTo DATETIME2 NULL, PaidPlan INT NOT NULL, At DATETIME2 NOT NULL CONSTRAINT DF_SallaSubs_At DEFAULT SYSUTCDATETIME(),
  INDEX IX_SallaSubs_Store (StoreId));
IF OBJECT_ID('dbo.SallaCodes') IS NULL CREATE TABLE dbo.SallaCodes(
  StoreId INT NOT NULL CONSTRAINT PK_SallaCodes PRIMARY KEY CONSTRAINT FK_SallaCodes_Stores REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
  Code NVARCHAR(20) NOT NULL CONSTRAINT UQ_SallaCodes_Code UNIQUE, Until DATETIME2 NOT NULL);
-- the order confirmation on WhatsApp of the app platforms (AppConfirm.cs, 2026-12-19, the user): Src = salla | zid
IF COL_LENGTH('dbo.Stores', 'AppOcOn') IS NULL ALTER TABLE dbo.Stores ADD AppOcOn BIT NOT NULL CONSTRAINT DF_Stores_AppOcOn DEFAULT 0,
  AppOcScope NVARCHAR(10) NOT NULL CONSTRAINT DF_Stores_AppOcScope DEFAULT 'cod', AppOcAt DATETIME2 NULL;
IF OBJECT_ID('dbo.AppConfirms') IS NULL CREATE TABLE dbo.AppConfirms(
  Id BIGINT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Src NVARCHAR(10) NOT NULL, OrderId NVARCHAR(64) NOT NULL,
  OrderName NVARCHAR(40) NULL, Customer NVARCHAR(100) NULL, Phone NVARCHAR(20) NULL, Total NVARCHAR(40) NULL, Status NVARCHAR(20) NOT NULL, Note NVARCHAR(300) NULL,
  CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), AnsweredAt DATETIME2 NULL, RemindedAt DATETIME2 NULL, AlertedAt DATETIME2 NULL, AlertTo NVARCHAR(80) NULL,
  INDEX UX_AppConfirms_Order UNIQUE (StoreId, Src, OrderId), INDEX IX_AppConfirms_Pending (StoreId, Status, Id));
-- Shopify / EasyOrders / WooCommerce orders (2026-12-07, the user): the invoice's link after «1» (ExtInvoices.cs) and «📦 اتشحن» with the tracking number
IF COL_LENGTH('dbo.Stores', 'ExtInvOn') IS NULL ALTER TABLE dbo.Stores ADD ExtInvOn BIT NOT NULL CONSTRAINT DF_Stores_ExtInvOn DEFAULT 1, ExtShipOn BIT NOT NULL CONSTRAINT DF_Stores_ExtShipOn DEFAULT 1;
-- Sellybot's own Shopify app for one merchant (ShopifyApp.cs, 2026-12-12, the user): ShopifyApp* = the app the admin made in Sellybot's
-- Dev Dashboard for this store (custom distribution), waiting for the owner's Install; ShopifyOAuth = the live link (ShopifyShop/ClientId/
-- Secret) is through it, with an expiring offline token (ShopifyAccess, 1 hour) and its refresh token (90 days, rotates), both encrypted
IF COL_LENGTH('dbo.Stores', 'ShopifyOAuth') IS NULL ALTER TABLE dbo.Stores ADD ShopifyOAuth BIT NOT NULL CONSTRAINT DF_Stores_ShopifyOAuth DEFAULT 0,
  ShopifyAccess NVARCHAR(2000) NULL, ShopifyAccessExp DATETIME2 NULL, ShopifyRefresh NVARCHAR(2000) NULL, ShopifyRefreshExp DATETIME2 NULL,
  ShopifyAppShop NVARCHAR(200) NULL, ShopifyAppClientId NVARCHAR(100) NULL, ShopifyAppSecret NVARCHAR(1000) NULL, ShopifyInstallLink NVARCHAR(500) NULL,
  ShopifyAppState NVARCHAR(20) NULL, ShopifyAppAt DATETIME2 NULL;
-- the app (Client ID) the admin was told about on WhatsApp with its Dev Dashboard page and the 3 steps left (ShopifyApp.ReadyToAdmin): once per app
IF COL_LENGTH('dbo.Stores', 'ShopifyAppTold') IS NULL ALTER TABLE dbo.Stores ADD ShopifyAppTold NVARCHAR(100) NULL;
-- the app's chat bubble block (its theme app extension's app embed handle, e.g. chat), set by the tool that made the app: the owner's
-- «شغّل الفقاعة على شوبي فاي» deep link once the store is linked through it (ShopifyApp.EmbedUrl)
IF COL_LENGTH('dbo.Stores', 'ShopifyAppEmbed') IS NULL ALTER TABLE dbo.Stores ADD ShopifyAppEmbed NVARCHAR(60) NULL;
IF OBJECT_ID('dbo.WooConfirms') IS NULL
BEGIN
  CREATE TABLE dbo.WooConfirms(
    Id BIGINT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    OrderId NVARCHAR(64) NOT NULL,
    OrderName NVARCHAR(40) NULL, Customer NVARCHAR(100) NULL, Phone NVARCHAR(20) NULL, Total NVARCHAR(40) NULL,
    Status NVARCHAR(20) NOT NULL, Note NVARCHAR(300) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), AnsweredAt DATETIME2 NULL,
    RemindedAt DATETIME2 NULL, AlertedAt DATETIME2 NULL, AlertTo NVARCHAR(80) NULL);
  CREATE UNIQUE INDEX UX_WooConfirms_Order ON dbo.WooConfirms(StoreId, OrderId);   -- WooCommerce retries a webhook it thinks failed
  CREATE INDEX IX_WooConfirms_Pending ON dbo.WooConfirms(StoreId, Status, Id);
END
-- its minimum plan: the same as EasyOrders' (PlanGate.Seed ran long ago); the plan cards say «Shopify أو EasyOrders أو WooCommerce»
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'woocommerce')
BEGIN
  DECLARE @eoMin NVARCHAR(MAX) = (SELECT [Value] FROM dbo.AppSettings WHERE [Key] = N'MinPlan_easyorders');
  IF @eoMin IS NULL SET @eoMin = (SELECT [Value] FROM dbo.AppSettings WHERE [Key] = N'MinPlan_shopify');
  IF @eoMin IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.AppSettings WHERE [Key] = N'MinPlan_woocommerce')
    INSERT INTO dbo.AppSettings([Key], [Value]) VALUES (N'MinPlan_woocommerce', @eoMin);
  UPDATE dbo.Plans SET Features = REPLACE(Features, N'Shopify أو EasyOrders', N'Shopify أو EasyOrders أو WooCommerce')
    WHERE Features LIKE N'%Shopify أو EasyOrders%' AND Features NOT LIKE N'%WooCommerce%';
  INSERT INTO dbo.Migrations(Name) VALUES ('woocommerce');
END
-- «الاقتصادية» reads PDF, Word and Excel too (the user, 2026-12-04: «عايز الباقه الاقتصاديه تشمل ال pdf علشان التاجر يقدر يحط الداتا
-- للمساعد»): the files feature starts at it (it was from «الأساسية»), and its card says so under the WhatsApp line. A minimum the admin
-- never set (empty / 0) is already every plan and stays so; on a new database PlanGate.Seed starts it at «الاقتصادية» too.
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'files-economy')
BEGIN
  DECLARE @ecoFiles INT = (SELECT TOP 1 Id FROM dbo.Plans WHERE Name = N'الاقتصادية' AND IsDeleted = 0 ORDER BY Id);
  IF @ecoFiles IS NOT NULL
  BEGIN
    UPDATE dbo.AppSettings SET [Value] = CAST(@ecoFiles AS NVARCHAR(20))
      WHERE [Key] = N'MinPlan_files' AND ISNULL(TRY_CAST([Value] AS INT), 0) > 0;
    UPDATE dbo.Plans SET Features = REPLACE(Features, N'الواتساب جوه الباقة من غير اشتراك زيادة',
        N'الواتساب جوه الباقة من غير اشتراك زيادة' + NCHAR(10) + N'رفع ملفات PDF و Word و Excel')
      WHERE Id = @ecoFiles AND Features LIKE N'%الواتساب جوه الباقة من غير اشتراك زيادة%' AND Features NOT LIKE N'%PDF%';
    UPDATE dbo.Plans SET Features = ISNULL(NULLIF(Features, N'') + NCHAR(10), N'') + N'رفع ملفات PDF و Word و Excel'
      WHERE Id = @ecoFiles AND (Features IS NULL OR Features NOT LIKE N'%PDF%');
  END
  INSERT INTO dbo.Migrations(Name) VALUES ('files-economy');
END
-- ---------- «📜 سجل الفك» (WaUnlinks.cs, 2026-12-04, the user): every number the admin took off a store in «سيرفر الواتساب», what
-- the store had then (Kind: free / paid / running and its dates), and the WhatsApp message that told its owner
IF OBJECT_ID('dbo.WaUnlinks') IS NULL
BEGIN
  CREATE TABLE dbo.WaUnlinks(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    StoreName NVARCHAR(200) NOT NULL, Slug NVARCHAR(100) NULL,
    Instance NVARCHAR(150) NOT NULL, Number NVARCHAR(30) NULL, Extra BIT NOT NULL DEFAULT 0,
    Kind NVARCHAR(10) NOT NULL, WaUntil DATETIME2 NULL, FreeUntil DATETIME2 NULL, ServiceUntil DATETIME2 NULL,
    Deleted BIT NOT NULL DEFAULT 0, AdminId INT NULL,
    MsgTo NVARCHAR(30) NULL, MsgState NVARCHAR(10) NULL, MsgNote NVARCHAR(300) NULL, MsgText NVARCHAR(MAX) NULL, MsgAt DATETIME2 NULL,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_WaUnlinks_Store ON dbo.WaUnlinks(StoreId);
END
-- ---------- «ابعت عرض», the calmer pace (Offers.cs, 2026-12-16, the user) ----------
-- BcNumbers: since when a number has been linked to its store (a new one starts at 30 offers' messages a day and grows to 100 over two
-- weeks). Broadcasts.GuardAt = the owner's last «كمّل»: what «وقف» and failed numbers are counted from (Offers.Guard)
IF COL_LENGTH('dbo.Broadcasts', 'GuardAt') IS NULL ALTER TABLE dbo.Broadcasts ADD GuardAt DATETIME2 NULL;
IF OBJECT_ID('dbo.BcNumbers') IS NULL
  CREATE TABLE dbo.BcNumbers(
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Phone NVARCHAR(60) NOT NULL, Since DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    PRIMARY KEY (StoreId, Phone));
-- once: the numbers linked before this, since the store's first WhatsApp message we still have; and the admin's old pace (batches) goes
IF NOT EXISTS (SELECT 1 FROM dbo.Migrations WHERE Name = 'offer-pace')
BEGIN
  INSERT INTO dbo.BcNumbers(StoreId, Phone, Since)
    SELECT s.Id, s.WaNumber, ISNULL((SELECT MIN(m.CreatedAt) FROM dbo.WaMessages m WHERE m.StoreId = s.Id), SYSUTCDATETIME())
    FROM dbo.Stores s WHERE s.WaNumber <> '' AND NOT EXISTS (SELECT 1 FROM dbo.BcNumbers n WHERE n.StoreId = s.Id AND n.Phone = s.WaNumber);
  DELETE FROM dbo.AppSettings WHERE [Key] IN ('BcDailyCap', 'BcBatch', 'BcGapMin', 'BcGapMax', 'BcRestMin', 'BcRestMax');
  INSERT INTO dbo.Migrations(Name) VALUES ('offer-pace');
END";
    }
}
