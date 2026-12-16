// «المساعد يسكت قد إيه لما ترد بنفسك» (the user, 2026-12-16): after the owner or the team answers a customer by hand, the assistant stays out
// of that chat for this long. Each store picks its own (Stores.QuietMin, minutes; NULL = the usual quarter of an hour) in «المساعد», on the
// web and in the app (POST api/store.ashx {quietMin}). One value for WhatsApp, Messenger, Instagram, Telegram and Page comments.
// Read live by Inbox.PauseFrom / PausedUntil, so a change counts at once, for the chats quiet right now too.
using System;
using System.Data;
using System.Data.SqlClient;

namespace RiwaqChat
{
    public static class QuietTime
    {
        public const int Usual = 15, Min = 1, Max = 1440;   // Max: the replies read a chat's last 24 hours

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand("IF COL_LENGTH('dbo.Stores', 'QuietMin') IS NULL ALTER TABLE dbo.Stores ADD QuietMin INT NULL;", c)) cmd.ExecuteNonQuery();
        }

        public static int Clean(object v) { return v is int && (int)v >= Min && (int)v <= Max ? (int)v : Usual; }

        // a query without the column (or the very first start, before Ensure): the usual time
        public static int Read(IDataRecord r) { try { return Clean(r["QuietMin"]); } catch (IndexOutOfRangeException) { return Usual; } }

        public static int Of(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT QuietMin FROM dbo.Stores WHERE Id=@s", "@s", storeId)) return Clean(cmd.ExecuteScalar());
        }

        // false = not a whole number of minutes between Min and Max
        public static bool Save(SqlConnection c, int storeId, int? min)
        {
            if (!min.HasValue || min.Value < Min || min.Value > Max) return false;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET QuietMin=@q WHERE Id=@s", "@q", min.Value, "@s", storeId)) cmd.ExecuteNonQuery();
            return true;
        }

        // 15 -> «ربع ساعة», 90 -> «ساعة ونص», 200 -> «3 ساعات و20 دقيقة» (dashboard.html quietWords and quiet_time.dart say the same)
        public static string Words(int min)
        {
            int h = min / 60, m = min % 60;
            if (h == 0) return m == 15 ? "ربع ساعة" : m == 30 ? "نص ساعة" : Count(m, "دقيقة", "دقيقتين", "دقايق");
            var t = Count(h, "ساعة", "ساعتين", "ساعات");
            return m == 0 ? t : t + (m == 15 ? " وربع" : m == 30 ? " ونص" : " و" + Count(m, "دقيقة", "دقيقتين", "دقايق"));
        }
        static string Count(int n, string one, string two, string few) { return n == 1 ? one : n == 2 ? two : n + " " + (n <= 10 ? few : one); }
    }
}
