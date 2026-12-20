// «وقّف ردود المساعد» (the user, 2026-12-20: «عايز طريقه اي تاجر عايز اوقف البوت ومايردش على الرسايل»): the assistant answers nobody in this
// store, on any channel (WhatsApp, Messenger, Instagram, Page comments, Telegram, the site's chat), until the owner starts it again or the
// time he picked is over. Only the answers stop. What customers write is still kept in «محادثاتي» and still reaches the owner's phone, and the
// «متجري» site, order confirmations, shipping messages and offers go on: stopping all of that is «إيقاف مؤقت» (Pause.cs).
// Stores.BotStopAt = stopped since (NULL = answering), BotStopTill = starts again by itself (NULL = when the owner says). One switch per store.
// From: the dashboard's home and «المساعد» (POST api/store.ashx {botStop}), the app, سيلّي (my_bot_stop), and the admin's store box (store-bot).
// Messages that came while it was stopped are not answered when it starts again: the owner had them in front of him.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Web;

namespace RiwaqChat
{
    public static class BotStop
    {
        public const int Morning = -1, MaxMin = 60 * 24 * 30;   // Morning: till 9 in the morning, Cairo

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"IF COL_LENGTH('dbo.Stores', 'BotStopAt') IS NULL ALTER TABLE dbo.Stores ADD BotStopAt DATETIME2 NULL;
IF COL_LENGTH('dbo.Stores', 'BotStopTill') IS NULL ALTER TABLE dbo.Stores ADD BotStopTill DATETIME2 NULL;", c)) cmd.ExecuteNonQuery();
        }

        static bool On(DateTime? at, DateTime? till) { return at.HasValue && (!till.HasValue || till.Value > DateTime.UtcNow); }
        public static bool On(StoreInfo s) { return s != null && On(s.BotStopAt, s.BotStopTill); }

        // read live by every Reply, so a press counts for the message being answered now too
        public static bool On(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT 1 FROM dbo.Stores WHERE Id=@s AND BotStopAt IS NOT NULL AND (BotStopTill IS NULL OR BotStopTill > SYSUTCDATETIME())", "@s", storeId)) return cmd.ExecuteScalar() != null;
        }

        public static bool On(int storeId) { using (var c = Db.Open()) return On(c, storeId); }

        // null while it answers
        public static Dictionary<string, object> Json(StoreInfo s) { return s == null ? null : Json(s.BotStopAt, s.BotStopTill); }
        public static Dictionary<string, object> Json(IDataRecord r) { return Json(StoreApp.When(r, "BotStopAt"), StoreApp.When(r, "BotStopTill")); }
        static Dictionary<string, object> Json(DateTime? at, DateTime? till)
        {
            if (!On(at, till)) return null;
            return new Dictionary<string, object> { { "at", at.Value.ToString("o") }, { "till", till.HasValue ? till.Value.ToString("o") : "" } };
        }

        // «لحد بكرة الساعة 9 الصبح» / «لحد ما ترجّعه»
        public static string Until(DateTime? till) { return till.HasValue ? "لحد " + ShopRent.When(till.Value) + " الساعة " + Clock(till.Value) : "لحد ما ترجّعه"; }
        static string Clock(DateTime utc)
        {
            var t = Cairo(utc); int h = t.Hour % 12 == 0 ? 12 : t.Hour % 12;
            return h + (t.Minute > 0 ? ":" + t.Minute.ToString("00") : "") + (t.Hour < 12 ? " الصبح" : t.Hour < 15 ? " الضهر" : t.Hour < 18 ? " العصر" : " بالليل");
        }
        static readonly TimeZoneInfo Egypt = TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time");
        static DateTime Cairo(DateTime utc) { return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Egypt); }
        static DateTime NextMorning()
        {
            var now = Cairo(DateTime.UtcNow); var at = now.Date.AddHours(9); if (at <= now.AddMinutes(30)) at = at.AddDays(1);
            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(at, DateTimeKind.Unspecified), Egypt);
        }

        // on = stop. min: 0 = till the owner starts it, Morning, or minutes. null back = a wrong length or a protected account. The store as it is now.
        public static StoreInfo Set(SqlConnection c, StoreInfo s, bool on, int min)
        {
            if (s == null || s.Slug == SiteBot.Slug || (on && (min < Morning || min > MaxMin))) return null;
            var till = !on || min == 0 ? (object)DBNull.Value : min == Morning ? NextMorning() : DateTime.UtcNow.AddMinutes(min);
            // what waited behind «لما ترد بنفسك» (QuietWaits) isn't answered days later either
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET BotStopAt=" + (on ? "SYSUTCDATETIME()" : "NULL") + ", BotStopTill=@t WHERE Id=@s; DELETE FROM dbo.QuietWaits WHERE StoreId=@s AND @on=1;", "@s", s.Id, "@on", on ? 1 : 0))
            { cmd.Parameters.Add("@t", SqlDbType.DateTime2).Value = till; cmd.ExecuteNonQuery(); }
            ChatLook.Forget(s.Slug);   // the chat bubble on the store's own site shows it at once
            return Db.StoreById(c, s.Id);
        }

        // api/store.ashx {botStop: {on, min}}: false = the answer is written already
        public static bool Save(SqlConnection c, StoreInfo s, object v, HttpResponse res)
        {
            var b = v as Dictionary<string, object>; object on = null;
            if (b == null || !b.TryGetValue("on", out on) || !(on is bool)) { Web.Error(res, 400, "bad_request"); return false; }
            if (!Web.Allow("botstop:" + s.Id, 30, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "محاولات كتير. استنى شوية وجرّب تاني."); return false; }
            if (Set(c, s, (bool)on, Web.Int(b, "min") ?? 0) == null) { Web.Error(res, 400, "bad_time", "المدة دي مش مظبوطة."); return false; }
            return true;
        }

        // the store's box in admin «المتاجر»: action=store-bot {id, on, min}
        public static void Admin(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id"); var s = id.HasValue ? Db.StoreById(c, id.Value) : null; object on;
            if (s == null) { Web.Error(res, 404, "not_found", "المتجر مش موجود."); return; }
            var now = Set(c, s, b.TryGetValue("on", out on) && on is bool && (bool)on, Web.Int(b, "min") ?? 0);
            if (now == null) { Web.Error(res, 400, "protected", "ماينفعش توقف المساعد هنا."); return; }
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "botStop", Json(now) } });
        }

        // سيلّي (ShopByChat.cs): the tool's words, and when to pick it over my_account_pause
        public const string Effects = "المساعد مابيردش على أي زبون في أي قناة (واتساب وماسنجر وإنستجرام والكومنتات وتيليجرام وشات الموقع). رسايل الزباين بتفضل توصل للتاجر في «محادثاتي» وعلى موبايله، "
            + "ومتجره على «متجري» وتأكيد الأوردرات ورسايل الشحن والعروض شغالين عادي.";
        public const string Note = "\n  • إيقاف ردود المساعد بس: لو التاجر قال «وقّف البوت» أو «مش عايزه يرد على الرسايل» أو «أنا هرد بنفسي»، ده my_bot_stop مش my_account_pause: الردود بس بتقف، والمتجر وتأكيد الأوردرات شغالين. "
            + "اسأله مرة واحدة: لحد إمتى (ساعة، لحد بكرة الصبح، ولا لحد ما يرجّعه)؟ لو قال المدة من الأول نفّذ على طول. ولو قال «شغّل البوت» استخدمها بـ on=false. ولو عايز يوقفه في محادثة زبون واحد بس، ده من «محادثاتي» ← المحادثة ← «🤖 وقّف المساعد هنا».";
    }
}
