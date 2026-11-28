// The merchant's phone app (mobile-app/app, lib/merchant): api/app.ashx, on the owner's rc_auth cookie (the same as dashboard.html).
//   - a long sign-in per device, like the admin app (AdminApp.cs): the app keeps a device token and trades it for a fresh rc_auth cookie
//     (device-login), up to 30 days after it was last used; the devices list, «اخرج من الأجهزة التانية»
//   - the owner's own password: change it, forgot it (a code on WhatsApp), and asking for the account to be deleted (Apple's rule)
//   - the badge counts in one light request (me is heavy), and what's new (StoreEvents.cs) since the app's cursor
//   - «الجديد في Sellybot» (whats-new.js) as JSON
// SKELETON (main session, 2026-11-28): the actions and the method names are fixed; the bodies are being written.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Web;

namespace RiwaqChat
{
    public static class StoreApp
    {
        // dbo.StoreDevices: one row per phone the owner signed in on. StoreEvents/StoreLive read PushToken / PushEnv / Prefs to push.
        const string Schema = @"
IF OBJECT_ID('dbo.StoreDevices') IS NULL
BEGIN
  CREATE TABLE dbo.StoreDevices(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Name NVARCHAR(80) NOT NULL, Platform NVARCHAR(12) NOT NULL DEFAULT 'android', AppVersion NVARCHAR(20) NULL,
    TokenHash CHAR(64) NOT NULL,
    PushToken NVARCHAR(200) NULL, PushEnv NVARCHAR(12) NULL,   -- Apple's device token for an iPhone, and sandbox / production
    Prefs NVARCHAR(200) NULL,                                   -- the event kinds it wants as notifications (null = all), StoreEvents.Kinds
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), LastAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), RevokedAt DATETIME2 NULL);
  CREATE UNIQUE INDEX UX_StoreDevices_Token ON dbo.StoreDevices(TokenHash);
  CREATE INDEX IX_StoreDevices_Store ON dbo.StoreDevices(StoreId);
END";

        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public const int DeviceDays = 30;

        // the lowest merchant app version the server still works with ("" = any)
        public static string MinVersion(SqlConnection c) { return Billing.Get(c, "AppMin") ?? ""; }

        static void NotReady(HttpResponse res) { Web.Error(res, 501, "not_ready", "الجزء ده لسه بيتعمل."); }

        // ---------- signed out ----------
        public static void DeviceLogin(HttpContext ctx, SqlConnection c, Dictionary<string, object> b, HttpResponse res) { NotReady(res); }
        public static void Forgot(HttpContext ctx, SqlConnection c, Dictionary<string, object> b, HttpResponse res) { NotReady(res); }
        public static void Reset(HttpContext ctx, SqlConnection c, Dictionary<string, object> b, HttpResponse res) { NotReady(res); }
        public static void AppError(HttpRequest req, Dictionary<string, object> b, HttpResponse res) { Web.Json(res, 200, new { ok = true }); }
        public static void WhatsNew(HttpContext ctx, HttpResponse res) { NotReady(res); }

        // ---------- signed in ----------
        public static void Logout(HttpContext ctx, SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res) { Web.SignOut(ctx); Web.Json(res, 200, new { ok = true }); }
        public static Dictionary<string, object> Badges(SqlConnection c, StoreInfo s) { return new Dictionary<string, object> { { "total", 0 } }; }
        public static void Devices(SqlConnection c, StoreInfo s, string mine, HttpResponse res) { NotReady(res); }
        public static void Revoke(SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res) { NotReady(res); }
        public static void OthersOut(HttpContext ctx, SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res) { NotReady(res); }
        public static void SetPush(SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res) { NotReady(res); }
        public static void Password(HttpContext ctx, SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res) { NotReady(res); }
        public static void DeleteAccount(HttpContext ctx, SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res) { NotReady(res); }
    }

    // api/app.ashx?action=...
    public class StoreAppHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }

        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
            bool post = req.HttpMethod == "POST";
            try
            {
                if (post && !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                using (var c = Db.Open())
                {
                    var b = post ? Web.Body(req, 20000) : new Dictionary<string, object>();
                    switch (action)
                    {
                        // signed out
                        case "device-login": if (!post) break; StoreApp.DeviceLogin(ctx, c, b, res); return;
                        case "forgot": if (!post) break; StoreApp.Forgot(ctx, c, b, res); return;
                        case "reset": if (!post) break; StoreApp.Reset(ctx, c, b, res); return;
                        case "app-error": if (!post) break; StoreApp.AppError(req, b, res); return;
                        case "whats-new": StoreApp.WhatsNew(ctx, res); return;
                    }
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    switch (action)
                    {
                        case "logout": if (!post) break; StoreApp.Logout(ctx, c, s, b, res); return;
                        case "badges": Web.Json(res, 200, StoreApp.Badges(c, s)); return;
                        case "events": Web.Json(res, 200, StoreEvents.Since(c, s, req.QueryString["since"]).Json()); return;
                        case "devices": StoreApp.Devices(c, s, req.QueryString["device"], res); return;
                        case "device-revoke": if (!post) break; StoreApp.Revoke(c, s, b, res); return;
                        case "devices-out": if (!post) break; StoreApp.OthersOut(ctx, c, s, b, res); return;
                        case "device-push": if (!post) break; StoreApp.SetPush(c, s, b, res); return;
                        case "password": if (!post) break; StoreApp.Password(ctx, c, s, b, res); return;
                        case "delete-account": if (!post) break; StoreApp.DeleteAccount(ctx, c, s, b, res); return;
                    }
                    Web.Error(res, 404, "unknown_action");
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }
    }
}
