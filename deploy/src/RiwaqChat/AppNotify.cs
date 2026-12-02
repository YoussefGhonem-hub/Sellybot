// «🔔 إشعار للأبلكيشن» (the user, 2026-12-02: «فيه مكان عند الادمن يقدر يبعت اشعارات للناس اللي حملوا الابلكيشن؟»): the admin writes a
// title and a line, picks who gets it (every store with the phone app, every merchant, or the stores ticked in «نشاط التجار»), and the
// screen it opens. Each store gets it as one of its own notifications (StoreEvents, kind "store"): the bell of the dashboard and of the app,
// the app's list, and Apple's push on a closed iPhone app (StoreLive.Push; a phone that turned "store" off in its settings is skipped).
// Android has no push while the app is closed (no FCM yet): it shows there the next time the app opens.
// Each send is kept (dbo.AdminNotes) for the page's list. Nothing is sent to a merchant's WhatsApp: that's «رسالة للتجار».
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Web;

namespace RiwaqChat
{
    public static class AppNotify
    {
        const string Schema = @"
IF OBJECT_ID('dbo.AdminNotes') IS NULL
  CREATE TABLE dbo.AdminNotes(Id INT IDENTITY(1,1) PRIMARY KEY, Title NVARCHAR(150) NOT NULL, Body NVARCHAR(400) NOT NULL, Route NVARCHAR(100) NOT NULL,
    Audience NVARCHAR(20) NOT NULL, Stores INT NOT NULL, Phones INT NOT NULL, AdminId INT NULL, CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_AdminNotes_At DEFAULT SYSUTCDATETIME());";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public const int MaxTitle = 60, MaxBody = 240;
        // the screens a notification may open (the app's routes; the dashboard maps them to its pages)
        static readonly Dictionary<string, string> Routes = new Dictionary<string, string> {
            { "/m/home", "الرئيسية" }, { "/m/plan", "💎 باقتي" }, { "/m/shop", "🏪 متجري" }, { "/m/data", "📚 داتا المتجر" }, { "/m/wa", "📱 الواتساب" },
            { "/m/offers", "📣 ابعت عرض" }, { "/m/stats", "📊 تحليلات متجري" }, { "/m/crm", "👥 زبايني" }, { "/m/support", "🎧 الدعم" } };

        // the merchants' stores (not Sellybot's own, not a second store, not closed)
        const string Merchants = "s.IsAdmin=0 AND s.ParentId IS NULL AND s.Status='active' AND s.Slug<>@site";
        // a phone app signed in on it lately (StoreApp.DeviceDays)
        const string HasApp = "EXISTS (SELECT 1 FROM dbo.StoreDevices d WHERE d.StoreId=s.Id AND d.RevokedAt IS NULL AND d.LastAt > DATEADD(DAY, -@d, SYSUTCDATETIME()))";

        public static Dictionary<string, object> State(SqlConnection c)
        {
            int all, app, iphones, androids;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Stores s WHERE " + Merchants, "@site", SiteBot.Slug)) all = (int)cmd.ExecuteScalar();
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Stores s WHERE " + Merchants + " AND " + HasApp, "@site", SiteBot.Slug, "@d", StoreApp.DeviceDays)) app = (int)cmd.ExecuteScalar();
            using (var cmd = Db.Cmd(c, @"SELECT ISNULL(SUM(CASE WHEN d.Platform='ios' AND d.PushToken IS NOT NULL THEN 1 ELSE 0 END),0), ISNULL(SUM(CASE WHEN d.Platform='android' THEN 1 ELSE 0 END),0)
                FROM dbo.StoreDevices d JOIN dbo.Stores s ON s.Id=d.StoreId WHERE d.RevokedAt IS NULL AND d.LastAt > DATEADD(DAY, -@d, SYSUTCDATETIME()) AND " + Merchants, "@site", SiteBot.Slug, "@d", StoreApp.DeviceDays))
            using (var r = cmd.ExecuteReader()) { r.Read(); iphones = Convert.ToInt32(r[0]); androids = Convert.ToInt32(r[1]); }
            var history = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 15 Id, Title, Body, Route, Audience, Stores, Phones, CreatedAt FROM dbo.AdminNotes ORDER BY Id DESC"))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    history.Add(new Dictionary<string, object> { { "id", r.GetInt32(0) }, { "title", r.GetString(1) }, { "body", r.GetString(2) }, { "route", r.GetString(3) },
                        { "audience", r.GetString(4) }, { "stores", r.GetInt32(5) }, { "phones", r.GetInt32(6) }, { "at", DateTime.SpecifyKind(r.GetDateTime(7), DateTimeKind.Utc).ToString("o") } });
            return new Dictionary<string, object> {
                { "merchants", all }, { "withApp", app }, { "iphones", iphones }, { "androids", androids }, { "apns", Apns.Load(c) != null },
                { "routes", Routes.Select(kv => new Dictionary<string, object> { { "route", kv.Key }, { "name", kv.Value } }).ToList() },
                { "maxTitle", MaxTitle }, { "maxBody", MaxBody }, { "history", history } };
        }

        // POST {title, body, route, audience: "app" | "all" | "ids", ids: [store ids]}
        public static void Send(SqlConnection c, int? adminId, Dictionary<string, object> b, HttpResponse res)
        {
            string title = (Web.Str(b, "title", MaxTitle + 20) ?? "").Trim(), body = (Web.Str(b, "body", MaxBody + 40) ?? "").Trim();
            string route = (Web.Str(b, "route", 100) ?? "").Trim(), audience = (Web.Str(b, "audience", 10) ?? "").Trim();
            if (title.Length < 2) { Web.Error(res, 400, "no_title", "اكتب عنوان الإشعار."); return; }
            if (title.Length > MaxTitle) { Web.Error(res, 400, "long_title", "العنوان طويل، خليه " + MaxTitle + " حرف بالكتير."); return; }
            if (body.Length > MaxBody) { Web.Error(res, 400, "long_body", "الكلام طويل، خليه " + MaxBody + " حرف بالكتير."); return; }
            if (!Routes.ContainsKey(route)) route = "/m/home";
            if (audience != "app" && audience != "all" && audience != "ids") { Web.Error(res, 400, "bad_audience", "اختار هتبعت لمين."); return; }

            var ids = new List<int>();
            var sql = "SELECT s.Id FROM dbo.Stores s WHERE " + Merchants + (audience == "app" ? " AND " + HasApp : "");
            var chosen = new HashSet<int>();
            if (audience == "ids")
            {
                object v;
                if (b.TryGetValue("ids", out v) && v is System.Collections.IEnumerable && !(v is string))
                    foreach (var x in (System.Collections.IEnumerable)v) { int id; if (int.TryParse(Convert.ToString(x, CultureInfo.InvariantCulture), out id)) chosen.Add(id); }
                if (chosen.Count == 0) { Web.Error(res, 400, "nobody", "علّم على تاجر واحد على الأقل من «نشاط التجار»."); return; }
            }
            using (var cmd = Db.Cmd(c, sql, "@site", SiteBot.Slug, "@d", StoreApp.DeviceDays))
            using (var r = cmd.ExecuteReader()) while (r.Read()) { int id = r.GetInt32(0); if (audience != "ids" || chosen.Contains(id)) ids.Add(id); }
            if (ids.Count == 0) { Web.Error(res, 400, "nobody", audience == "app" ? "مفيش تاجر عنده الأبلكيشن دلوقتي." : "مفيش تجار في اللي اخترته."); return; }

            int phones;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.StoreDevices d WHERE d.RevokedAt IS NULL AND d.LastAt > DATEADD(DAY, -@d, SYSUTCDATETIME()) AND d.StoreId IN (" + string.Join(",", ids) + ")", "@d", StoreApp.DeviceDays))
                phones = (int)cmd.ExecuteScalar();
            int noteId;
            using (var cmd = Db.Cmd(c, "INSERT INTO dbo.AdminNotes(Title, Body, Route, Audience, Stores, Phones, AdminId) OUTPUT INSERTED.Id VALUES(@t, @b, @r, @a, @n, @p, @ad)",
                "@t", title, "@b", body, "@r", route, "@a", audience, "@n", ids.Count, "@p", phones, "@ad", (object)adminId ?? DBNull.Value)) noteId = (int)cmd.ExecuteScalar();
            int added = 0;
            foreach (var id in ids) if (StoreEvents.Add(c, id, "store", title, body, route, "admin-note-" + noteId + "-" + id)) added++;
            var d = State(c); d["sent"] = added; d["phones"] = phones;
            Web.Json(res, 200, d);
        }
    }
}
