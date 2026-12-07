// «📞 تجارب محتاجة مكالمة» (the user, 2026-12-07). The ads person found that people sign up and start «المجانية», nobody helps them
// set it up, and they leave. The user chose «Message + list»:
//   - the trial's first message gets one more line (Line): PlanTell.TrialStarted («ابدأ المجانية» from «باقتي»), the phone app's
//     welcome whose trial already runs (MerchantReach.WelcomeBody, added by code after the admin's own text unless it already says
//     «ظبطهولي»), and the «✅ حسابك اتعمل» of a sign-up on Sellybot's WhatsApp (WaSignup.cs).
//   - «ظبطهولي» (and its close spellings, Asks) from a merchant's number to Sellybot's own WhatsApp: answered here at once, before
//     سيلّي, with the one step he can do meanwhile (Step); the store is marked (dbo.TrialCalls.AskedAt) and the admin hears of it:
//     the admin app's event "setup" (AdminApp.Since: the notification, Apple's push, the 🔔) and the menu's count. Once per store a
//     day: another «ظبطهولي» within 24 hours gets a short «طلبك وصلنا» (at most every 30 minutes) and no new alert. A number with no
//     account on Sellybot: nothing here, سيلّي answers as it always did.
//   - the admin's list (superadmin.ashx trial-calls / trial-call; admin-calls.js; the app's merchants/calls_screen.dart): everyone
//     who asked and wasn't called yet, first, then the trials of the last 72 hours with no channel linked (the funnel's channel,
//     Funnel.ChannelSql). «✓ اتكلمت معاه» moves a row to «اتكلّموا» with the admin's name and time, with an optional note.
//     10 a page from the server, ?page=&f=&q=. Test and demo accounts are left out as in the funnel (Funnel.NotTestSql).
// dbo.TrialCalls cascades from dbo.Stores: a deleted store takes its row with it (StoreWipe needs nothing).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class TrialCalls
    {
        // the line at the end of the trial's first message (WhatsApp only: the phone app's notification can't be answered)
        public const string Line = "🤝 *تحب نظبطهولك سوا في 5 دقايق؟* رد هنا بكلمة «ظبطهولي» وحد من فريقنا هيكلمك.";
        public const int Hours = 72;          // a trial this new with no channel is on the list
        const int AskHours = 24;              // one alert per store a day
        const int PerPage = 10;
        const int CallFrom = 10, CallTo = 24; // Cairo hours the team calls in (the user, 2026-12-07: 10 الصبح لـ 12 بالليل): outside them «خلال ساعة» isn't promised
        const string Site = "https://sellybot.online/";

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"
IF OBJECT_ID('dbo.TrialCalls') IS NULL
  CREATE TABLE dbo.TrialCalls(StoreId INT NOT NULL PRIMARY KEY REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    AskedAt DATETIME2 NULL, Asks INT NOT NULL DEFAULT 0, AskPhone NVARCHAR(20) NULL,
    DoneAt DATETIME2 NULL, DoneBy NVARCHAR(50) NULL, Note NVARCHAR(500) NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_TrialCalls_Asked')
  CREATE INDEX IX_TrialCalls_Asked ON dbo.TrialCalls(AskedAt);", c)) cmd.ExecuteNonQuery();
        }

        // the trial's message carries the line already (an admin who wrote «ظبطهولي» into the welcome himself)
        public static bool Mentions(string text) { return Asks(text) || Norm(text).Contains("ظبطهولي"); }

        // ---------- «ظبطهولي» ----------
        // the words that may come around it: «عايز حد يظبطهولي»، «ظبطهولي لو سمحت 🙏»، «اه ظبطها لي». Anything else (a «مش», a question
        // with other words) is not this, and سيلّي answers it.
        static readonly HashSet<string> Around = new HashSet<string>(("عايز عاوز عايزه عاوزه عايزين عاوزين محتاج محتاجه محتاجين ممكن ياريت يا ريت لو سمحت سمحتو سمحتم " +
            "من فضلك فضلكم بليز please pls plz اه ايوه ايوا اكيد تمام ماشي نعم يس yes ok okay اوك حد فريقكم فريقك الفريق باشا فندم جماعه سوا سوي " +
            "معايا في 5 خمس دقايق دقائق شكرا ينفع والنبي بالله عليك انا بقي دلوقتي بسرعه الحساب حسابي المتجر متجري المساعد البوت الواتساب الربط كله كلها " +
            "و ده دا هو هي ليا تاني كمان مره").Split(' '));
        static readonly Regex Word = new Regex("^[اينت]?ظبط(و?(ه|ها)?و?)(لي+|ليا|لنا)$");

        static string Norm(string s)
        {
            s = Regex.Replace((s ?? "").ToLowerInvariant(), "[ً-ٰٟـ]", "");   // the marks and the stretching «ـ»
            s = s.Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ٱ', 'ا').Replace('ى', 'ي').Replace('ة', 'ه').Replace('ض', 'ظ');
            return Regex.Replace(s, @"[^\p{L}\p{N}]+", " ").Trim();
        }

        // «ظبطهولي», «ظبطهولى», «ظبطها لي», «عايز حد يظبطهولي», «ضبطهولي 🙏», «ظ ب ط ه و ل ي»
        public static bool Asks(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 120) return false;
            var left = Norm(text).Split(' ').Where(w => w.Length > 0 && !Around.Contains(w)).ToList();
            return left.Count > 0 && left.Count <= 8 && Word.IsMatch(string.Concat(left));
        }

        // WhatsAppBot.Handle, on Sellybot's own number, before سيلّي: true = answered here
        public static bool Intercept(SqlConnection c, StoreInfo s, string chatKey, string chat, string text, int line, long rowId)
        {
            if (s == null || s.Slug != SiteBot.Slug || !Asks(text)) return false;
            var phone = WaChat.Digits(chatKey);
            if (phone != null)
            {
                var stores = OwnerFiles.StoresOf(c, s.Id, phone);
                if (stores.Count == 0) return false;   // not a merchant: سيلّي answers
                Handle(c, s, chatKey, chat, line, phone, stores, text);
                return true;
            }
            if (!chatKey.EndsWith("@lid", StringComparison.OrdinalIgnoreCase)) return false;
            // WhatsApp hides the number: asked of it in the background; no account on it → سيلّي answers as it would have
            int siteId = s.Id; bool botOn = s.WaEnabled;
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try
                {
                    var p = await WaTicket.PhoneOf(siteId, chatKey, line);
                    using (var c2 = Db.Open())
                    {
                        var site = Db.StoreById(c2, siteId);
                        var stores = p == null || site == null ? new List<StoreInfo>() : OwnerFiles.StoresOf(c2, siteId, p);
                        if (stores.Count > 0) { Handle(c2, site, chatKey, chat, line, p, stores, text); return; }
                        if (!botOn) { WaTrace.Add(c2, siteId, line, chatKey, "text", text, "bot_off", "المساعد مقفول على الواتساب في المتجر ده"); return; }
                        WaTrace.Add(c2, siteId, line, chatKey, "text", text, "in", "«ظبطهولي» من رقم مخفي مالوش حساب: سيلّي يرد");
                    }
                    await WhatsAppBot.Reply(siteId, chatKey, chat, rowId, line, ct);
                }
                catch (Exception ex) { Log.Error(ex); }
            });
            return true;
        }

        static void Handle(SqlConnection c, StoreInfo site, string chatKey, string chat, int line, string phone, List<StoreInfo> stores, string text)
        {
            var st = stores[0];   // the newest account on the number (StoresOf: newest first)
            var now = DateTime.UtcNow;
            // a new ask: the first, a day after the last one, or after the team marked the last one handled
            int fresh;
            using (var cmd = Db.Cmd(c, @"
MERGE dbo.TrialCalls WITH (HOLDLOCK) AS t USING (SELECT @s AS StoreId) AS x ON t.StoreId = x.StoreId
WHEN MATCHED AND (t.AskedAt IS NULL OR t.AskedAt <= DATEADD(HOUR, -@h, @now) OR (t.DoneAt IS NOT NULL AND t.DoneAt >= t.AskedAt)) THEN
  UPDATE SET AskedAt = @now, Asks = t.Asks + 1, AskPhone = @p, DoneAt = NULL, DoneBy = NULL, UpdatedAt = @now
WHEN NOT MATCHED THEN INSERT (StoreId, AskedAt, Asks, AskPhone, UpdatedAt) VALUES (@s, @now, 1, @p, @now);
SELECT @@ROWCOUNT;", "@s", st.Id, "@now", now, "@h", AskHours, "@p", (object)phone ?? DBNull.Value)) fresh = Convert.ToInt32(cmd.ExecuteScalar());
            WaTrace.Add(c, site.Id, line, chatKey, "text", text, "sb_setup", fresh > 0 ? "طلب «ظبطهولي» لحساب " + st.Slug + ": الإدارة اتبلّغت" : "«ظبطهولي» تاني في نفس اليوم لحساب " + st.Slug + ": من غير تنبيه جديد");
            // the team is answering this chat by hand (SellyChat): the request is marked and the admin told, the reply is theirs
            if (WhatsAppBot.OwnerPaused(c, site.Id, chatKey, line)) return;
            string say;
            if (fresh > 0)
                say = "تمام 🙌 حد من فريقنا هيكلمك على الرقم ده " + When() + (stores.Count > 1 ? " (لحساب «" + (st.Name ?? "").Trim() + "»)" : "") +
                      "، ولو حابب تبدأ لوحدك: " + Step(c, st);
            else if (Web.Allow("wa-setup-again:" + st.Id, 1, TimeSpan.FromMinutes(30)))
                say = "طلبك وصلنا ✅ حد من فريقنا هيكلمك على الرقم ده " + When() + "، مش محتاج تبعته تاني 🙏";
            else return;
            WaSignup.Send(site.Id, chatKey, chat, line, say, "sb-setup-" + st.Id + "-" + now.Ticks);
        }

        // «خلال ساعة» in the hours the team calls; at night, when they start
        static string When()
        {
            int h = Carriers.Cairo(DateTime.UtcNow).Hour;
            return h >= CallFrom && h < CallTo ? "خلال ساعة" : h < CallFrom ? "النهارده من الساعة " + CallFrom + " الصبح" : "بكرة الصبح من الساعة " + CallFrom;
        }

        // the one thing he can do now, by where his account stands
        static string Step(SqlConnection c, StoreInfo s)
        {
            bool data, linked;
            using (var cmd = Db.Cmd(c, "SELECT CASE WHEN " + Funnel.DataSql + " THEN 1 ELSE 0 END, CASE WHEN " + Funnel.ChannelSql + " THEN 1 ELSE 0 END FROM dbo.Stores s WHERE s.Id = @s",
                "@s", s.Id, "@fb", MetaApp.Fb, "@ig", MetaApp.Ig))
            using (var r = cmd.ExecuteReader()) { r.Read(); data = Convert.ToInt32(r[0]) == 1; linked = Convert.ToInt32(r[1]) == 1; }
            if (Billing.Locked(c, s))
                return !s.TrialAt.HasValue && !s.PlanId.HasValue
                    ? "ادخل «💎 باقتي» واختار «المجانية» عشان تجربتك تبدأ:\n" + Site + "dashboard.html#plan"
                    : "اختار باقة من «💎 باقتي» عشان المساعد يرجع يرد:\n" + Site + "dashboard.html#plan";
            if (!data) return "ابعتلي هنا ملف أسعارك أو منتجاتك (Excel أو PDF أو Word) وهيتضاف لمساعدك على طول.";
            if (!linked) return "اربط رقم واتساب متجرك أو صفحتك من «🔗 ربط بحساباتك»:\n" + Site + "dashboard.html#wa";
            return "جرّب مساعدك بنفسك واسأله زي ما زبونك هيسأل:\n" + Site + "?store=" + Uri.EscapeDataString(s.Slug ?? "");
        }

        // for سيلّي (MerchantState): he asked and nobody called yet
        public static string NoteFor(SqlConnection c, StoreInfo s)
        {
            try
            {
                using (var cmd = Db.Cmd(c, "SELECT AskedAt FROM dbo.TrialCalls WHERE StoreId=@s AND AskedAt IS NOT NULL AND (DoneAt IS NULL OR DoneAt < AskedAt)", "@s", s.Id))
                {
                    var v = cmd.ExecuteScalar();
                    if (!(v is DateTime)) return "";
                    return "  - 📞 طلب «ظبطهولي» (حد من الفريق يكلّمه ويظبطله الحساب) " + ShopRent.When(DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc)) +
                           " ولسه محدش كلّمه. لو سأل امتى: الفريق هيكلّمه على رقمه في أقرب وقت في مواعيد الشغل. وساعده في اللي يقدر يعمله لوحده لحد ما يكلّموه.\n";
                }
            }
            catch (Exception ex) { Log.Error(ex); return ""; }
        }

        // ---------- the admin's list ----------
        // s = dbo.Stores, t = dbo.TrialCalls (LEFT JOIN); @since = 72 hours ago, @fb / @ig = Funnel.ChannelSql's
        const string AskedSql = "(t.AskedAt IS NOT NULL AND (t.DoneAt IS NULL OR t.DoneAt < t.AskedAt))";
        const string DoneSql = "(t.DoneAt IS NOT NULL AND (t.AskedAt IS NULL OR t.AskedAt <= t.DoneAt))";
        static readonly string FreshSql = "(s.TrialAt > @since AND s.PlanId IS NULL AND s.Status = 'active' AND t.DoneAt IS NULL AND NOT " + Funnel.ChannelSql + ")";
        static readonly string WaitSql = "(" + AskedSql + " OR " + FreshSql + ")";
        static readonly string BaseSql = "s.IsAdmin = 0 AND s.ParentId IS NULL AND " + Funnel.NotTestSql;
        static readonly string[] Kinds = { "wait", "asked", "done" };
        static object[] Args(DateTime now) { return new object[] { "@since", now.AddHours(-Hours), "@fb", MetaApp.Fb, "@ig", MetaApp.Ig }; }

        // the menu's and the app's counts (AdminApp.Now, every few seconds while an app is open): waiting, asked and waiting, the last ask
        public static void Counts(SqlConnection c, out int waiting, out int asked, out long lastAsk)
        {
            using (var cmd = Db.Cmd(c, "SELECT (SELECT COUNT(*) FROM dbo.Stores s LEFT JOIN dbo.TrialCalls t ON t.StoreId = s.Id WHERE " + BaseSql + " AND " + WaitSql + @"),
  (SELECT COUNT(*) FROM dbo.TrialCalls t JOIN dbo.Stores s ON s.Id = t.StoreId WHERE " + BaseSql + " AND " + AskedSql + @"),
  (SELECT MAX(t.AskedAt) FROM dbo.TrialCalls t JOIN dbo.Stores s ON s.Id = t.StoreId WHERE " + BaseSql + ")", Args(DateTime.UtcNow)))
            using (var r = cmd.ExecuteReader())
            {
                r.Read(); waiting = r.GetInt32(0); asked = r.GetInt32(1); lastAsk = r.IsDBNull(2) ? 0 : r.GetDateTime(2).Ticks;
            }
        }

        // the asks after `ticks` (AdminApp.Since's events), oldest first: store id, name, phone, asked at
        public static List<object[]> AsksAfter(SqlConnection c, long ticks, int top, DateTime? from = null)
        {
            var l = new List<object[]>();
            var cmd = Db.Cmd(c, "SELECT TOP (@n) s.Id, s.Name, s.OwnerPhone, t.AskedAt, t.Asks, CASE WHEN " + DoneSql + " THEN 1 ELSE 0 END AS Done FROM dbo.TrialCalls t JOIN dbo.Stores s ON s.Id = t.StoreId WHERE " +
                BaseSql + " AND t.AskedAt > @k ORDER BY t.AskedAt" + (from.HasValue ? " DESC" : ""), "@n", top);
            cmd.Parameters.Add("@k", System.Data.SqlDbType.DateTime2).Value = from ?? (ticks > 0 ? new DateTime(ticks) : new DateTime(2000, 1, 1));
            using (cmd)
            using (var r = cmd.ExecuteReader())
                while (r.Read()) l.Add(new object[] { r.GetInt32(0), r["Name"] as string ?? "", r["OwnerPhone"] as string ?? "", DateTime.SpecifyKind(r.GetDateTime(3), DateTimeKind.Utc), r.GetInt32(4), r.GetInt32(5) == 1 });
            return l;
        }

        // GET trial-calls&f=wait|asked|done&q=&page=  (brief=1: the counts only; ids=1: every store in this filter and search that has the
        // owner's number, on every page, for «علّم على الكل» → «أرقام التجار» with a ready message)
        public static Dictionary<string, object> Page(SqlConnection c, string f, string q, int page, bool brief = false, bool allIds = false)
        {
            int waiting, asked; long last; Counts(c, out waiting, out asked, out last);
            if (brief) return new Dictionary<string, object> { { "waiting", waiting }, { "asked", asked } };
            if (!Kinds.Contains(f)) f = "wait";
            var now = DateTime.UtcNow;
            q = (q ?? "").Trim(); if (q.Length > 80) q = q.Substring(0, 80);
            string like = "%" + q.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
            string digits = new string((ShopJson.Digits(q) ?? "").Where(ch => ch >= '0' && ch <= '9').ToArray());
            if (digits.StartsWith("0")) digits = digits.Substring(1);   // 0100… finds 20100…
            string search = q.Length == 0 ? "1=1" : "(s.Name LIKE @q OR s.Slug LIKE @q OR s.OwnerEmail LIKE @q" + (digits.Length >= 4 ? " OR s.OwnerPhone LIKE @d" : "") + ")";
            var args = Args(now).Concat(new object[] { "@q", like, "@d", "%" + digits + "%" }).ToArray();
            string from = " FROM dbo.Stores s LEFT JOIN dbo.TrialCalls t ON t.StoreId = s.Id WHERE " + BaseSql + " AND " + search;
            string which = f == "asked" ? AskedSql : f == "done" ? DoneSql : WaitSql;
            if (allIds)
            {
                var ids = new List<int>();
                using (var cmd = Db.Cmd(c, "SELECT TOP 3000 s.Id" + from + " AND " + which + " AND ISNULL(s.OwnerPhone, '') <> '' ORDER BY s.Id DESC", args))
                using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(r.GetInt32(0));
                return new Dictionary<string, object> { { "ids", ids }, { "f", f }, { "q", q } };
            }

            var counts = new Dictionary<string, object>();
            // (SUM can't take WaitSql's EXISTS directly: the flags first, then their sums)
            using (var cmd = Db.Cmd(c, "SELECT SUM(x.w), SUM(x.a), SUM(x.d) FROM (SELECT CASE WHEN " + WaitSql + " THEN 1 ELSE 0 END AS w, CASE WHEN " + AskedSql + " THEN 1 ELSE 0 END AS a, CASE WHEN " + DoneSql + " THEN 1 ELSE 0 END AS d" + from + ") x", args))
            using (var r = cmd.ExecuteReader()) { r.Read(); counts["wait"] = r.IsDBNull(0) ? 0 : r.GetInt32(0); counts["asked"] = r.IsDBNull(1) ? 0 : r.GetInt32(1); counts["done"] = r.IsDBNull(2) ? 0 : r.GetInt32(2); }
            int total = (int)counts[f], pages = Math.Max(1, (total + PerPage - 1) / PerPage);
            page = Math.Max(1, Math.Min(page, pages));   // past the end: the last page

            string order = f == "done" ? "t.DoneAt DESC" : "CASE WHEN " + AskedSql + " THEN 0 ELSE 1 END, CASE WHEN " + AskedSql + " THEN t.AskedAt END DESC, s.TrialAt DESC";
            var rows = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, @"SELECT s.Id, s.Name, s.Slug, s.OwnerEmail, s.OwnerPhone, s.CreatedAt, s.TrialAt, s.PlanName, s.AdIp, CASE WHEN s.AdFbc IS NULL THEN 0 ELSE 1 END AS Fbc,
  CASE WHEN " + Funnel.DataSql + @" THEN 1 ELSE 0 END AS HasData,
  CASE WHEN ISNULL(s.WaNumber, '') <> '' THEN 1 ELSE 0 END AS Wa,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Enabled = 1 AND m.Channel = @fb) THEN 1 ELSE 0 END AS Fb,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.MetaLinks m WHERE m.StoreId = s.Id AND m.Enabled = 1 AND m.Channel = @ig) THEN 1 ELSE 0 END AS Ig,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.TgLinks g WHERE g.StoreId = s.Id AND g.Enabled = 1) THEN 1 ELSE 0 END AS Tg,
  CASE WHEN EXISTS (SELECT 1 FROM dbo.WaSignups w WHERE w.NewStoreId = s.Id) THEN 1 ELSE 0 END AS ViaWa,
  CASE WHEN " + AskedSql + @" THEN 1 ELSE 0 END AS Asked, t.AskedAt, ISNULL(t.Asks, 0) AS Asks, t.DoneAt, t.DoneBy, t.Note" + from + " AND " + which +
                " ORDER BY " + order + ", s.Id DESC OFFSET @o ROWS FETCH NEXT @n ROWS ONLY", args.Concat(new object[] { "@o", (page - 1) * PerPage, "@n", PerPage }).ToArray()))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    string name = r["Name"] as string ?? "", phone = Offers.Norm(r["OwnerPhone"] as string) ?? (r["OwnerPhone"] as string ?? "");
                    bool isAsked = Convert.ToInt32(r["Asked"]) == 1, data = Convert.ToInt32(r["HasData"]) == 1;
                    var created = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc);
                    rows.Add(new Dictionary<string, object> {
                        { "id", r["Id"] }, { "name", name }, { "slug", r["Slug"] as string ?? "" }, { "email", r["OwnerEmail"] as string ?? "" }, { "phone", phone },
                        { "created", Billing.Iso(r["CreatedAt"]) }, { "trialAt", Billing.Iso(r["TrialAt"]) }, { "plan", r["PlanName"] as string ?? "" },
                        { "src", Source(r["AdIp"], Convert.ToInt32(r["Fbc"]) == 1, Convert.ToInt32(r["ViaWa"]) == 1, created) },
                        { "data", data }, { "wa", Convert.ToInt32(r["Wa"]) == 1 }, { "fb", Convert.ToInt32(r["Fb"]) == 1 }, { "ig", Convert.ToInt32(r["Ig"]) == 1 }, { "tg", Convert.ToInt32(r["Tg"]) == 1 },
                        { "asked", isAsked }, { "askedAt", Billing.Iso(r["AskedAt"]) }, { "asks", r["Asks"] },
                        { "doneAt", Billing.Iso(r["DoneAt"]) }, { "doneBy", r["DoneBy"] as string ?? "" }, { "note", r["Note"] as string ?? "" },
                        { "waText", Ready(name, isAsked, data) } });
                }
            return new Dictionary<string, object> {
                { "rows", rows }, { "f", f }, { "q", q }, { "page", page }, { "pages", pages }, { "total", total }, { "perPage", PerPage },
                { "counts", counts }, { "waiting", waiting }, { "asked", asked }, { "hours", Hours } };
        }

        // where the account was made: the funnel's rule (AdIp + AdFbc = a Facebook / Instagram visitor, AdIp alone = the website),
        // then Sellybot's WhatsApp (WaSignups), then the phone app (no AdIp since 30 Nov 2026), or older than the source
        static readonly DateTime SrcSince = new DateTime(2026, 11, 30, 21, 0, 0, DateTimeKind.Utc);
        static string Source(object adIp, bool fbc, bool viaWa, DateTime created)
        {
            if (!(adIp is DBNull) && adIp != null) return fbc ? "fb" : "web";
            if (viaWa) return "wa";
            return created >= SrcSince ? "app" : "old";
        }

        // the ready WhatsApp text the admin starts from («💬 واتساب» from his phone, or «📱 ابعتله من رقم Sellybot»)
        static string Ready(string name, bool asked, bool data)
        {
            name = (name ?? "").Trim();
            return asked
                ? "أهلًا يا " + name + " 👋 معاك فريق Sellybot، وصلنا طلبك «ظبطهولي». ينفع نكلّمك دلوقتي 5 دقايق نظبط المساعد سوا؟ ولو مش مناسب قولّي الوقت اللي يناسبك."
                : "أهلًا يا " + name + " 👋 معاك فريق Sellybot. شفنا إنك بدأت تجربتك المجانية، تحب نظبطلك المساعد سوا في 5 دقايق؟ " +
                  (data ? "نربط رقم واتساب متجرك أو صفحتك" : "نضيف منتجاتك وأسعارك ونربط رقم واتساب متجرك") + " وانت معانا على التليفون.";
        }

        // POST trial-call {id, do: done|undo|note, note, f, q, page}: the page again, as it is now
        public static void Act(SqlConnection c, string admin, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id") ?? 0; var what = Web.Str(b, "do", 10) ?? "";
            var note = (Web.Str(b, "note", 600) ?? "").Trim();
            if (note.Length > 500) { Web.Error(res, 400, "long_note", "الملاحظة طويلة، خليها 500 حرف بالكتير."); return; }
            if (id <= 0 || Db.StoreById(c, id) == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            bool hasNote = b.ContainsKey("note");
            string sql = what == "done" ? "DoneAt = @now, DoneBy = @by" + (hasNote ? ", Note = NULLIF(@note, '')" : "")
                       : what == "undo" ? "DoneAt = NULL, DoneBy = NULL"
                       : what == "note" ? "Note = NULLIF(@note, '')" : null;
            if (sql == null) { Web.Error(res, 400, "bad_request"); return; }
            using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.TrialCalls WHERE StoreId = @s) INSERT INTO dbo.TrialCalls (StoreId) VALUES (@s);
UPDATE dbo.TrialCalls SET " + sql + ", UpdatedAt = @now WHERE StoreId = @s;", "@s", id, "@now", DateTime.UtcNow, "@by", (admin ?? "").Length > 50 ? admin.Substring(0, 50) : admin ?? "", "@note", note))
                cmd.ExecuteNonQuery();
            Web.Json(res, 200, Page(c, Web.Str(b, "f", 10), Web.Str(b, "q", 80), Web.Int(b, "page") ?? 1));
        }
    }
}
