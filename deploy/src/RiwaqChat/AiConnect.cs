// «ربط Claude»: the door the merchant's own AI comes in by (the user, 2026-12-06). One handler (web.config: mcp, oauth, api/ai and the two
// .well-known addresses) serves:
//   - OAuth 2.1 for MCP clients: protected-resource and authorization-server metadata, clients by Client ID Metadata Document (an https
//     client_id) or by registration (/oauth/register), /oauth/authorize = our own sign-in page (email or store id + password, then «اسمح»),
//     PKCE S256 only, /oauth/token with codes and rotating refresh tokens. Tokens are random and kept only as SHA-256.
//   - /mcp: an MCP server over Streamable HTTP, plain JSON answers, no sessions (initialize, ping, tools/list, tools/call).
//   - /api/ai: the same tools as plain JSON (GET = the list with their schemas, POST /api/ai/<tool> = run one), the same Bearer tokens.
//   - /oauth/photos?t=: the page a merchant drops photos on (photo_upload_link), no sign-in, 24 hours.
//   - /oauth/keys?t=: the page a merchant types a secret key on (secure_key_page, AiLinks.cs), no sign-in, 24 hours, one link.
// The tools themselves are AiTools.cs. A password change or «اخرج من الأجهزة التانية» ends every AI sign-in (StoreApp.EndSessions).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    public static class AiConnect
    {
        public static volatile bool Ready;
        public static readonly string[] Versions = { "2025-11-25", "2025-06-18", "2025-03-26" };
        public const int AccessMinutes = 60, RefreshDays = 60, CodeMinutes = 10;

        const string Schema = @"
IF OBJECT_ID('dbo.AiClients') IS NULL
  CREATE TABLE dbo.AiClients(Id NVARCHAR(300) NOT NULL PRIMARY KEY, Name NVARCHAR(120) NULL, Redirects NVARCHAR(MAX) NOT NULL, Kind NVARCHAR(8) NOT NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), FetchedAt DATETIME2 NULL);
IF OBJECT_ID('dbo.AiCodes') IS NULL
  CREATE TABLE dbo.AiCodes(Hash CHAR(64) NOT NULL PRIMARY KEY, ClientId NVARCHAR(300) NOT NULL, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Redirect NVARCHAR(1000) NOT NULL, Challenge NVARCHAR(128) NOT NULL, Resource NVARCHAR(300) NULL, ExpiresAt DATETIME2 NOT NULL, UsedAt DATETIME2 NULL);
IF OBJECT_ID('dbo.AiTokens') IS NULL
BEGIN
  CREATE TABLE dbo.AiTokens(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, ClientId NVARCHAR(300) NOT NULL,
    ClientName NVARCHAR(120) NULL, AccessHash CHAR(64) NOT NULL, AccessUntil DATETIME2 NOT NULL, RefreshHash CHAR(64) NULL, RefreshUntil DATETIME2 NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), LastAt DATETIME2 NULL, Calls INT NOT NULL DEFAULT 0, RevokedAt DATETIME2 NULL);
  CREATE UNIQUE INDEX UX_AiTokens_Access ON dbo.AiTokens(AccessHash);
  CREATE INDEX IX_AiTokens_Refresh ON dbo.AiTokens(RefreshHash);
  CREATE INDEX IX_AiTokens_Store ON dbo.AiTokens(StoreId);
END
IF OBJECT_ID('dbo.AiLog') IS NULL
BEGIN
  CREATE TABLE dbo.AiLog(Id BIGINT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, TokenId INT NOT NULL,
    Tool NVARCHAR(40) NOT NULL, Ok BIT NOT NULL, Note NVARCHAR(300) NULL, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_AiLog_Store ON dbo.AiLog(StoreId, Id);
END
IF OBJECT_ID('dbo.AiUploads') IS NULL
  CREATE TABLE dbo.AiUploads(Id INT IDENTITY(1,1) PRIMARY KEY, Hash CHAR(64) NOT NULL UNIQUE, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    TokenId INT NOT NULL, ExpiresAt DATETIME2 NOT NULL, Count INT NOT NULL DEFAULT 0);
IF OBJECT_ID('dbo.AiPhotos') IS NULL
BEGIN
  CREATE TABLE dbo.AiPhotos(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, UploadId INT NOT NULL,
    FileName NVARCHAR(200) NULL, Path NVARCHAR(160) NOT NULL, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_AiPhotos_Store ON dbo.AiPhotos(StoreId, Id);
END
IF OBJECT_ID('dbo.AiKeyPages') IS NULL
  CREATE TABLE dbo.AiKeyPages(Id INT IDENTITY(1,1) PRIMARY KEY, Hash CHAR(64) NOT NULL UNIQUE, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Kind NVARCHAR(20) NOT NULL, TokenId INT NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), ExpiresAt DATETIME2 NOT NULL, UsedAt DATETIME2 NULL, Tries INT NOT NULL DEFAULT 0);";
        public static void Ensure(SqlConnection c) { using (var cmd = Db.Cmd(c, Schema)) cmd.ExecuteNonQuery(); Ready = true; }

        // what the merchant pastes into Claude with their files (the dashboard, the app and claude.html show the same words)
        public const string Prompt = "عندي متجر على Sellybot ومربوط معاك. استخدم أدوات Sellybot وجهّزلي «متجري» و«علّم مساعدك» بالكامل من الملفات اللي باعتهالك:\n" +
            "- شوف حسابي الأول، واختار القالب اللي يناسب نشاطي.\n" +
            "- اعمل الأقسام والمنتجات بأسعارها ومقاساتها وصورها من ملفاتي بالظبط، ومتخترعش سعر أو معلومة مش موجودة.\n" +
            "- ظبط التواصل وبيانات البايع والتوصيل وصفحات المتجر وشكله.\n" +
            "- اكتب ترحيب المساعد وأسئلته المقترحة وتعليماته، وعلّمه كل حاجة عن متجري.\n" +
            "- الصور اللي على جهازي ادّيني لينك أرفعها عليه.\n" +
            "- لو عندي Shopify أو EasyOrders أو WooCommerce أو واتساب أو تيليجرام أو شركة شحن اربطهم، والمفاتيح السرية ادّيني صفحة أكتبها فيها.\n" +
            "- لو ناقصك حاجة اسألني، وفي الآخر ابعتلي لينك المعاينة وقولي فاضل إيه.\n" +
            "نشاطي: (اكتب هنا بتبيع إيه وفين)";

        public static string NewToken(string prefix)
        {
            var b = new byte[32]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
            return prefix + Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }
        public static string Hash(string t) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(t ?? ""))).Replace("-", "").ToLowerInvariant(); }
        static string B64Url(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }

        // the address everything is announced at: the production host, or the test site's own
        public static string Origin(HttpRequest req)
        {
            var h = (Web.Setting("CanonicalHost") ?? "").Trim();
            return h.Length > 0 ? "https://" + h : req.Url.GetLeftPart(UriPartial.Authority);
        }

        // every AI sign-in of a store ends (a new password, «اخرج من الأجهزة التانية»), or one of them («ربط Claude» → «الغي»)
        public static void End(SqlConnection c, int storeId, int tokenId = 0)
        {
            if (!Ready) return;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.AiTokens SET RevokedAt=SYSUTCDATETIME() WHERE StoreId=@s AND RevokedAt IS NULL AND (@t=0 OR Id=@t)", "@s", storeId, "@t", tokenId)) cmd.ExecuteNonQuery();
            // its key pages close with it (AiLinks.cs)
            using (var cmd = Db.Cmd(c, "UPDATE dbo.AiKeyPages SET ExpiresAt=SYSUTCDATETIME() WHERE StoreId=@s AND UsedAt IS NULL AND ExpiresAt > SYSUTCDATETIME() AND (@t=0 OR TokenId=@t)", "@s", storeId, "@t", tokenId)) cmd.ExecuteNonQuery();
        }

        // ---------- the merchant's AI sign-ins, for «ربط Claude» in the dashboard and the app ----------
        public static List<object> Apps(SqlConnection c, int storeId)
        {
            var l = new List<object>(); if (!Ready) return l;
            using (var cmd = Db.Cmd(c, @"SELECT Id, ISNULL(ClientName, ClientId), CreatedAt, LastAt, Calls FROM dbo.AiTokens
                WHERE StoreId=@s AND RevokedAt IS NULL AND (RefreshUntil > SYSUTCDATETIME() OR AccessUntil > SYSUTCDATETIME()) ORDER BY Id DESC", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) l.Add(new Dictionary<string, object> { { "id", (int)r[0] }, { "name", (string)r[1] }, { "since", Iso(r[2]) }, { "last", r[3] is DBNull ? "" : Iso(r[3]) }, { "calls", (int)r[4] } });
            return l;
        }
        public static List<object> History(SqlConnection c, int storeId, int max = 50)
        {
            var l = new List<object>(); if (!Ready) return l;
            using (var cmd = Db.Cmd(c, "SELECT TOP (@n) l.Tool, l.Ok, l.Note, l.At, ISNULL(t.ClientName, '') FROM dbo.AiLog l LEFT JOIN dbo.AiTokens t ON t.Id=l.TokenId WHERE l.StoreId=@s ORDER BY l.Id DESC", "@n", max, "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) l.Add(new Dictionary<string, object> { { "tool", (string)r[0] }, { "ok", (bool)r[1] }, { "note", r[2] as string ?? "" }, { "at", Iso(r[3]) }, { "app", (string)r[4] } });
            return l;
        }
        static string Iso(object t) { return DateTime.SpecifyKind((DateTime)t, DateTimeKind.Utc).ToString("o"); }
    }

    // api/ai-apps.ashx: «ربط Claude» in the dashboard and the phone app, on the owner's own sign-in.
    //   GET  the connector's address, the prompt to paste, the AI apps signed in now and what they did lately
    //   POST {revoke: id}  ends one of them (the page asks first)
    public class AiAppsHandler : IHttpHandler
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
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (req.HttpMethod == "POST")
                    {
                        if (!Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                        var b = Web.Body(req, 2000); int id = ShopJson.Int(ShopJson.At(b, "revoke"));
                        if (id > 0) AiConnect.End(c, s.Id, id);
                    }
                    var o = AiConnect.Origin(req);
                    Web.Json(res, 200, new Dictionary<string, object> { { "mcp", o + "/mcp" }, { "guide", o + "/claude.html" }, { "prompt", AiConnect.Prompt },
                        { "apps", AiConnect.Apps(c, s.Id) }, { "history", AiConnect.History(c, s.Id, 30) } });
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { RiwaqChat.Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }
    }

    // web.config can't hold a <location> that starts with a dot, so the two .well-known addresses reach AiHandler from here
    // (/.well-known/acme-challenge, the certificate's, stays a static folder)
    public class AiWellKnownModule : IHttpModule
    {
        public void Init(HttpApplication app)
        {
            app.PostResolveRequestCache += (s, e) =>
            {
                var ctx = ((HttpApplication)s).Context; var p = ctx.Request.Url.AbsolutePath;
                if (p.StartsWith("/.well-known/oauth-protected-resource", StringComparison.OrdinalIgnoreCase) || p.StartsWith("/.well-known/oauth-authorization-server", StringComparison.OrdinalIgnoreCase))
                    ctx.RemapHandler(new AiHandler());
            };
        }
        public void Dispose() { }
    }

    public class AiHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            res.AppendHeader("X-Content-Type-Options", "nosniff");
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            string path = (req.Url.AbsolutePath ?? "").ToLowerInvariant().TrimEnd('/');
            try
            {
                if (path.StartsWith("/.well-known/oauth-protected-resource")) { Json(res, 200, ResourceMeta(req)); return; }
                if (path.StartsWith("/.well-known/oauth-authorization-server")) { Json(res, 200, ServerMeta(req)); return; }
                if (path == "/oauth/register") { await Register(ctx); return; }
                if (path == "/oauth/authorize") { await Authorize(ctx); return; }
                if (path == "/oauth/token") { await TokenEndpoint(ctx); return; }
                if (path == "/oauth/photos") { Photos(ctx); return; }
                if (path == "/oauth/keys") { await AiKeys.Serve(ctx); return; }
                if (path == "/mcp") { await Mcp(ctx); return; }
                if (path == "/api/ai" || path.StartsWith("/api/ai/")) { await Rest(ctx, path.Length > 8 ? path.Substring(8) : ""); return; }
                Web.Error(res, 404, "not_found");
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { RiwaqChat.Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        static void Json(HttpResponse res, int status, object o) { res.StatusCode = status; res.ContentType = "application/json; charset=utf-8"; res.Write(ShopJson.Write(o)); }
        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }
        internal static string Enc(string s) { return HttpUtility.HtmlEncode(s ?? ""); }

        // ---------- metadata ----------
        static object ResourceMeta(HttpRequest req)
        {
            var o = AiConnect.Origin(req);
            return D("resource", o + "/mcp", "authorization_servers", new[] { o }, "scopes_supported", new[] { "store" }, "bearer_methods_supported", new[] { "header" },
                "resource_name", "Sellybot", "resource_documentation", o + "/claude.html");
        }
        static object ServerMeta(HttpRequest req)
        {
            var o = AiConnect.Origin(req);
            return D("issuer", o, "authorization_endpoint", o + "/oauth/authorize", "token_endpoint", o + "/oauth/token", "registration_endpoint", o + "/oauth/register",
                "response_types_supported", new[] { "code" }, "grant_types_supported", new[] { "authorization_code", "refresh_token" },
                "code_challenge_methods_supported", new[] { "S256" }, "token_endpoint_auth_methods_supported", new[] { "none" }, "scopes_supported", new[] { "store" },
                "client_id_metadata_document_supported", true, "service_documentation", o + "/claude.html");
        }

        // ---------- clients ----------
        class Client { public string Id, Name; public List<string> Redirects = new List<string>(); }
        static bool GoodRedirect(string u)
        {
            Uri x; if (string.IsNullOrEmpty(u) || u.Length > 1000 || !Uri.TryCreate(u, UriKind.Absolute, out x) || !string.IsNullOrEmpty(x.Fragment)) return false;
            if (x.Scheme == "https") return true;
            return x.Scheme == "http" && (x.Host == "localhost" || x.Host == "127.0.0.1" || x.Host == "[::1]");
        }
        // a client from its id: an https URL = its Client ID Metadata Document (kept a day), else one registered here
        static async Task<Client> ClientOf(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 300) return null;
            string name = null, redirects = null; DateTime? fetched = null; string kind = null;
            using (var c = Db.Open()) using (var cmd = Db.Cmd(c, "SELECT Name, Redirects, FetchedAt, Kind FROM dbo.AiClients WHERE Id=@i", "@i", id)) using (var r = cmd.ExecuteReader())
                if (r.Read()) { name = r[0] as string; redirects = (string)r[1]; fetched = r[2] as DateTime?; kind = (string)r[3]; }
            bool url = id.StartsWith("https://", StringComparison.Ordinal);
            if (url && (kind == null || !fetched.HasValue || fetched.Value < DateTime.UtcNow.AddDays(-1)))
            {
                Uri u; if (!Uri.TryCreate(id, UriKind.Absolute, out u) || u.AbsolutePath.Length < 2) return null;
                var got = await ShopFetch.Get(id, 64 * 1024);
                if (got.Bytes == null) return null;
                Dictionary<string, object> m; try { m = ShopJson.Obj(Encoding.UTF8.GetString(got.Bytes)); } catch (Exception) { return null; }
                if (m == null || ShopJson.Str(ShopJson.At(m, "client_id"), 300) != id) return null;
                var list = ShopJson.List(ShopJson.At(m, "redirect_uris")).Select(z => ShopJson.Str(z, 1000)).Where(GoodRedirect).Take(20).ToList();
                if (list.Count == 0) return null;
                name = ShopJson.Str(ShopJson.At(m, "client_name"), 120); redirects = ShopJson.Write(list);
                using (var c = Db.Open()) using (var cmd = Db.Cmd(c, @"MERGE dbo.AiClients AS t USING (SELECT @i AS Id) AS x ON t.Id=x.Id
                    WHEN MATCHED THEN UPDATE SET Name=@n, Redirects=@r, FetchedAt=SYSUTCDATETIME(), Kind='cimd'
                    WHEN NOT MATCHED THEN INSERT (Id, Name, Redirects, Kind, FetchedAt) VALUES (@i, @n, @r, 'cimd', SYSUTCDATETIME());", "@i", id, "@n", (object)name ?? DBNull.Value, "@r", redirects)) cmd.ExecuteNonQuery();
            }
            if (redirects == null) return null;
            return new Client { Id = id, Name = string.IsNullOrWhiteSpace(name) ? "AI app" : name, Redirects = ShopJson.List(ShopJson.Arr(redirects)).Select(z => ShopJson.Str(z, 1000)).ToList() };
        }

        static async Task Register(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (req.HttpMethod != "POST") { Web.Error(res, 405, "method_not_allowed"); return; }
            if (!Web.Allow("ai-reg:" + Web.Ip(req), 20, TimeSpan.FromHours(1))) { Json(res, 429, D("error", "slow_down")); return; }
            var b = Web.Body(req, 20000);
            var list = ShopJson.List(ShopJson.At(b, "redirect_uris")).Select(z => ShopJson.Str(z, 1000)).ToList();
            if (list.Count == 0 || list.Count > 10 || !list.All(GoodRedirect)) { Json(res, 400, D("error", "invalid_redirect_uri", "error_description", "redirect_uris must be https (or http on localhost)")); return; }
            var auth = ShopJson.Str(ShopJson.At(b, "token_endpoint_auth_method"), 40);
            if (auth.Length > 0 && auth != "none") { Json(res, 400, D("error", "invalid_client_metadata", "error_description", "only public clients (token_endpoint_auth_method none)")); return; }
            var name = ShopJson.Str(ShopJson.At(b, "client_name"), 120);
            var id = AiConnect.NewToken("sbc_");
            using (var c = Db.Open()) using (var cmd = Db.Cmd(c, "INSERT INTO dbo.AiClients(Id, Name, Redirects, Kind) VALUES(@i, @n, @r, 'dcr')", "@i", id, "@n", (object)name ?? DBNull.Value, "@r", ShopJson.Write(list))) cmd.ExecuteNonQuery();
            await Task.CompletedTask;
            Json(res, 201, D("client_id", id, "client_id_issued_at", DateTimeOffset.UtcNow.ToUnixTimeSeconds(), "client_name", name, "redirect_uris", list, "token_endpoint_auth_method", "none",
                "grant_types", new[] { "authorization_code", "refresh_token" }, "response_types", new[] { "code" }));
        }

        // ---------- the sign-in page ----------
        static async Task Authorize(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.AppendHeader("X-Frame-Options", "DENY"); res.AppendHeader("Content-Security-Policy", "frame-ancestors 'none'");
            var q = req.HttpMethod == "POST" ? req.Form : req.QueryString;
            string clientId = q["client_id"] ?? "", redirect = q["redirect_uri"] ?? "", state = q["state"] ?? "", challenge = q["code_challenge"] ?? "", method = q["code_challenge_method"] ?? "",
                resource = q["resource"] ?? "", type = q["response_type"] ?? "";
            var client = await ClientOf(clientId);
            if (client == null) { Page(res, 400, "اللينك ده مش مظبوط", "<p>التطبيق اللي فتح الصفحة دي مش معروف عندنا. ارجع للتطبيق وجرّب الربط تاني.</p>"); return; }
            if (!client.Redirects.Contains(redirect)) { Page(res, 400, "اللينك ده مش مظبوط", "<p>عنوان الرجوع مش بتاع التطبيق ده. ارجع للتطبيق وجرّب الربط تاني.</p>"); return; }
            Func<string, string, string> back = (k, v) => redirect + (redirect.Contains("?") ? "&" : "?") + k + "=" + Uri.EscapeDataString(v) + (state.Length > 0 ? "&state=" + Uri.EscapeDataString(state) : "") + "&iss=" + Uri.EscapeDataString(AiConnect.Origin(req));
            if (type != "code") { res.Redirect(back("error", "unsupported_response_type"), false); return; }
            if (method != "S256" || challenge.Length < 43 || challenge.Length > 128) { res.Redirect(back("error", "invalid_request") + "&error_description=" + Uri.EscapeDataString("PKCE S256 is required"), false); return; }
            var origin = AiConnect.Origin(req);
            if (resource.Length > 0 && resource.TrimEnd('/') != origin + "/mcp" && resource.TrimEnd('/') != origin + "/api/ai" && resource.TrimEnd('/') != origin) { res.Redirect(back("error", "invalid_target"), false); return; }

            string err = null, email = "";
            if (req.HttpMethod == "POST")
            {
                if (req.Form["deny"] != null) { res.Redirect(back("error", "access_denied"), false); return; }
                email = (req.Form["email"] ?? "").Trim(); var password = req.Form["password"] ?? "";
                using (var c = Db.Open())
                {
                    var s = CheckLogin(c, req, email, password, out err);
                    if (s != null)
                    {
                        var code = AiConnect.NewToken("sbk_");
                        using (var cmd = Db.Cmd(c, "INSERT INTO dbo.AiCodes(Hash, ClientId, StoreId, Redirect, Challenge, Resource, ExpiresAt) VALUES(@h, @c, @s, @r, @ch, @rs, DATEADD(MINUTE, @m, SYSUTCDATETIME()))",
                            "@h", AiConnect.Hash(code), "@c", client.Id, "@s", s.Id, "@r", redirect, "@ch", challenge, "@rs", resource.Length > 0 ? (object)resource : DBNull.Value, "@m", AiConnect.CodeMinutes)) cmd.ExecuteNonQuery();
                        res.Redirect(back("code", code), false);
                        return;
                    }
                }
            }
            var name = Enc(client.Name);
            var hidden = string.Join("", new[] { "client_id", "redirect_uri", "state", "code_challenge", "code_challenge_method", "resource", "response_type", "scope" }
                .Select(k => "<input type=\"hidden\" name=\"" + k + "\" value=\"" + Enc(q[k]) + "\">"));
            Page(res, 200, "اربط " + name + " بحساب Sellybot",
                "<p class=\"lead\"><b>" + name + "</b> عايز يوصل لحسابك على Sellybot عشان يجهّزلك متجرك ومساعدك بنفسه.</p>" +
                "<ul class=\"can\"><li>✓ يضيف ويعدّل المنتجات والأقسام والصور والأسعار والتوصيل وصفحات المتجر وشكله</li><li>✓ يكتب ترحيب المساعد وتعليماته ويعلّمه معلومات متجرك</li>" +
                "<li class=\"no\">✗ مش هيقدر يمسح حاجة إنت عملتها، ولا يشوف الأوردرات، ولا يغيّر الباقة أو الدفع أو الباسورد</li></ul>" +
                (err != null ? "<p class=\"err\">" + Enc(err) + "</p>" : "") +
                "<form method=\"post\" autocomplete=\"on\">" + hidden +
                "<label>الإيميل أو معرّف المتجر<input name=\"email\" type=\"text\" dir=\"ltr\" required value=\"" + Enc(email) + "\" autocomplete=\"username\"></label>" +
                "<label>الباسورد<input name=\"password\" type=\"password\" dir=\"ltr\" required autocomplete=\"current-password\"></label>" +
                "<button type=\"submit\" name=\"allow\" value=\"1\">ادخل واسمح</button><button type=\"submit\" name=\"deny\" value=\"1\" formnovalidate class=\"ghost\">لأ، مش عايز</button></form>" +
                "<p class=\"small\">نسيت الباسورد؟ <a href=\"" + origin + "/dashboard.html\" target=\"_blank\" rel=\"noopener\">غيّره من هنا</a>. تقدر تلغي الربط في أي وقت من «ربط Claude» في لوحتك.</p>");
        }

        static StoreInfo CheckLogin(SqlConnection c, HttpRequest req, string email, string password, out string why)
        {
            why = null; email = (email ?? "").Trim().ToLowerInvariant();
            if (email.Length == 0 || password.Length == 0) { why = "اكتب الإيميل والباسورد."; return null; }
            if (!Web.Allow("login:" + Web.Ip(req), 10, TimeSpan.FromMinutes(15))) { why = "محاولات كتير، استنى شوية وجرّب تاني."; return null; }
            string acct = Web.AccountKey(email);
            if (Web.Over(acct, Web.AccountTries, Web.AccountWindow)) { why = Web.AccountBusy; return null; }
            var s = email.Contains("@") ? Db.StoreByEmail(c, email) : Db.StoreBySlug(c, email);
            string mine = s == null ? null : "acct-fail:store:" + s.Id;
            if (mine != null && Web.Over(mine, Web.AccountTries, Web.AccountWindow)) { why = Web.AccountBusy; return null; }
            if (s == null || !Web.CheckPassword(password, s.PasswordHash)) { Web.Miss(acct, Web.AccountWindow); if (mine != null) Web.Miss(mine, Web.AccountWindow); why = "الإيميل أو الباسورد غلط."; return null; }
            if (s.IsAdmin) { why = "الحساب ده من حسابات Sellybot نفسها، ومش بيتربط من هنا."; return null; }
            if (!string.Equals(s.Status, "active", StringComparison.OrdinalIgnoreCase)) { why = "الحساب ده موقوف. كلّم Sellybot."; return null; }
            return s;
        }

        internal static void Page(HttpResponse res, int status, string title, string body)
        {
            res.StatusCode = status; res.ContentType = "text/html; charset=utf-8";
            res.Write("<!doctype html><html lang=\"ar\" dir=\"rtl\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><meta name=\"robots\" content=\"noindex\"><title>" + Enc(title) + " · Sellybot</title><style>" +
                "*{box-sizing:border-box}body{margin:0;min-height:100vh;display:grid;place-items:center;background:#f6f1ea;color:#1f1a17;font:16px/1.7 system-ui,-apple-system,'Segoe UI',Tahoma,sans-serif;padding:20px}" +
                ".c{width:100%;max-width:440px;background:#fff;border-radius:20px;box-shadow:0 18px 50px rgba(60,30,10,.12);padding:28px 24px}.b{font-weight:800;font-size:22px;color:#e8774a;margin-bottom:6px}" +
                "h1{font-size:21px;line-height:1.4;margin:0 0 10px}.lead{margin:0 0 10px}.can{margin:0 0 14px;padding:0;list-style:none;font-size:14.5px;color:#4a403a}.can li{margin:4px 0}.can .no{color:#8a7f78}" +
                "label{display:block;font-size:14px;font-weight:600;margin:12px 0 0}input[type=text],input[type=password]{display:block;width:100%;margin-top:6px;font:inherit;font-size:16px;padding:11px 12px;border:1.5px solid #ddd2c7;border-radius:12px;background:#fffdfa}" +
                "input:focus{outline:none;border-color:#e8774a;box-shadow:0 0 0 3px rgba(232,119,74,.2)}button{display:block;width:100%;margin-top:16px;font:inherit;font-weight:700;padding:12px;border:0;border-radius:12px;background:#e8774a;color:#fff;cursor:pointer}" +
                "button.ghost{background:none;color:#6b5f57;margin-top:8px;font-weight:600}.err{background:#fdecea;color:#a3261b;border-radius:10px;padding:9px 12px;font-size:14.5px}.small{font-size:13.5px;color:#6b5f57;margin:14px 0 0}a{color:#c75a2e}" +
                ".drop{border:2px dashed #e0b9a3;border-radius:16px;padding:26px 14px;text-align:center;background:#fff8f3;cursor:pointer}.list{margin:12px 0 0;padding:0;list-style:none;font-size:14px}.list li{display:flex;justify-content:space-between;gap:8px;padding:5px 0;border-bottom:1px solid #f0e6dd}" +
                "</style></head><body><main class=\"c\"><div class=\"b\">Sellybot</div><h1>" + Enc(title) + "</h1>" + body + "</main></body></html>");
        }

        // ---------- tokens ----------
        static async Task TokenEndpoint(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (req.HttpMethod != "POST") { Web.Error(res, 405, "method_not_allowed"); return; }
            if (!Web.Allow("ai-token:" + Web.Ip(req), 120, TimeSpan.FromMinutes(15))) { Json(res, 429, D("error", "slow_down")); return; }
            var f = req.Form; string grant = f["grant_type"] ?? "", clientId = f["client_id"] ?? "";
            using (var c = Db.Open())
            {
                if (grant == "authorization_code")
                {
                    string code = f["code"] ?? "", verifier = f["code_verifier"] ?? "", redirect = f["redirect_uri"] ?? "";
                    int storeId = 0; string cid = null, rd = null, ch = null;
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.AiCodes SET UsedAt=SYSUTCDATETIME() OUTPUT INSERTED.StoreId, INSERTED.ClientId, INSERTED.Redirect, INSERTED.Challenge WHERE Hash=@h AND UsedAt IS NULL AND ExpiresAt > SYSUTCDATETIME()", "@h", AiConnect.Hash(code)))
                    using (var r = cmd.ExecuteReader()) if (r.Read()) { storeId = (int)r[0]; cid = (string)r[1]; rd = (string)r[2]; ch = (string)r[3]; }
                    if (storeId == 0 || (clientId.Length > 0 && clientId != cid) || (redirect.Length > 0 && redirect != rd)) { Json(res, 400, D("error", "invalid_grant")); return; }
                    string calc; using (var h = SHA256.Create()) calc = B64(h.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
                    if (verifier.Length < 43 || calc != ch) { Json(res, 400, D("error", "invalid_grant", "error_description", "PKCE check failed")); return; }
                    var client = await ClientOf(cid);
                    Issue(c, res, storeId, cid, client == null ? null : client.Name, 0);
                    return;
                }
                if (grant == "refresh_token")
                {
                    var rt = f["refresh_token"] ?? ""; int id = 0, storeId = 0; string cid = null, cname = null;
                    using (var cmd = Db.Cmd(c, "SELECT Id, StoreId, ClientId, ClientName FROM dbo.AiTokens WHERE RefreshHash=@h AND RevokedAt IS NULL AND RefreshUntil > SYSUTCDATETIME()", "@h", AiConnect.Hash(rt)))
                    using (var r = cmd.ExecuteReader()) if (r.Read()) { id = (int)r[0]; storeId = (int)r[1]; cid = (string)r[2]; cname = r[3] as string; }
                    if (id == 0 || (clientId.Length > 0 && clientId != cid)) { Json(res, 400, D("error", "invalid_grant")); return; }
                    Issue(c, res, storeId, cid, cname, id);
                    return;
                }
                Json(res, 400, D("error", "unsupported_grant_type"));
            }
        }
        static string B64(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        // a new access + refresh pair; a refresh turns the old row's pair into the new one (the old refresh token stops working)
        static void Issue(SqlConnection c, HttpResponse res, int storeId, string clientId, string clientName, int rowId)
        {
            string access = AiConnect.NewToken("sba_"), refresh = AiConnect.NewToken("sbr_");
            if (rowId > 0)
                using (var cmd = Db.Cmd(c, "UPDATE dbo.AiTokens SET AccessHash=@a, AccessUntil=DATEADD(MINUTE, @am, SYSUTCDATETIME()), RefreshHash=@r, RefreshUntil=DATEADD(DAY, @rd, SYSUTCDATETIME()) WHERE Id=@i",
                    "@a", AiConnect.Hash(access), "@am", AiConnect.AccessMinutes, "@r", AiConnect.Hash(refresh), "@rd", AiConnect.RefreshDays, "@i", rowId)) cmd.ExecuteNonQuery();
            else
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.AiTokens(StoreId, ClientId, ClientName, AccessHash, AccessUntil, RefreshHash, RefreshUntil) VALUES(@s, @c, @n, @a, DATEADD(MINUTE, @am, SYSUTCDATETIME()), @r, DATEADD(DAY, @rd, SYSUTCDATETIME()))",
                    "@s", storeId, "@c", clientId, "@n", (object)clientName ?? DBNull.Value, "@a", AiConnect.Hash(access), "@am", AiConnect.AccessMinutes, "@r", AiConnect.Hash(refresh), "@rd", AiConnect.RefreshDays)) cmd.ExecuteNonQuery();
            res.AppendHeader("Pragma", "no-cache");
            Json(res, 200, D("access_token", access, "token_type", "Bearer", "expires_in", AiConnect.AccessMinutes * 60, "refresh_token", refresh, "scope", "store"));
        }

        // the signed-in store from "Authorization: Bearer ...", or a 401 that says where to sign in
        static StoreInfo Bearer(SqlConnection c, HttpRequest req, HttpResponse res, out int tokenId)
        {
            tokenId = 0;
            var h = req.Headers["Authorization"] ?? ""; var t = h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? h.Substring(7).Trim() : "";
            int storeId = 0;
            if (t.Length > 20)
                using (var cmd = Db.Cmd(c, "UPDATE dbo.AiTokens SET LastAt=SYSUTCDATETIME(), Calls=Calls+1 OUTPUT INSERTED.Id, INSERTED.StoreId WHERE AccessHash=@h AND RevokedAt IS NULL AND AccessUntil > SYSUTCDATETIME()", "@h", AiConnect.Hash(t)))
                using (var r = cmd.ExecuteReader()) if (r.Read()) { tokenId = (int)r[0]; storeId = (int)r[1]; }
            var s = storeId > 0 ? Db.StoreById(c, storeId) : null;
            if (s != null && string.Equals(s.Status, "active", StringComparison.OrdinalIgnoreCase)) return s;
            res.StatusCode = 401;
            res.AppendHeader("WWW-Authenticate", "Bearer resource_metadata=\"" + AiConnect.Origin(req) + "/.well-known/oauth-protected-resource/mcp\", scope=\"store\"" + (t.Length > 0 ? ", error=\"invalid_token\"" : ""));
            res.ContentType = "application/json; charset=utf-8"; res.Write("{\"error\":\"unauthorized\"}");
            return null;
        }

        // ---------- running a tool (MCP and REST) ----------
        static async Task<object> RunTool(SqlConnection c, HttpRequest req, StoreInfo s, int tokenId, string name, Dictionary<string, object> args)
        {
            var t = AiTools.Find(name); if (t == null) throw new AiToolError("No tool named " + name + ".");
            if (!Web.Allow("ai-call:" + s.Id, 900, TimeSpan.FromHours(1))) throw new AiToolError("طلبات كتير في ساعة. استنى شوية وكمّل.");
            var x = new AiTools.Ctx { C = c, S = s, TokenId = tokenId, Origin = AiConnect.Origin(req) };
            try
            {
                var r = await t.Run(x, args ?? new Dictionary<string, object>());
                if (t.Write) Note(c, s.Id, tokenId, name, true, Summary(args));
                return r;
            }
            catch (AiToolError ex) { if (t.Write) Note(c, s.Id, tokenId, name, false, ex.Message); throw; }
        }
        static string Summary(Dictionary<string, object> a)
        {
            if (a == null) return null;
            foreach (var k in new[] { "name", "title", "kind", "template", "url" }) { var v = ShopJson.Str(ShopJson.At(a, k), 120); if (v.Length > 0) return v; }
            return null;
        }
        static void Note(SqlConnection c, int storeId, int tokenId, string tool, bool ok, string note)
        {
            try { using (var cmd = Db.Cmd(c, "INSERT INTO dbo.AiLog(StoreId, TokenId, Tool, Ok, Note) VALUES(@s, @t, @n, @o, @x)", "@s", storeId, "@t", tokenId, "@n", tool, "@o", ok, "@x", note == null ? (object)DBNull.Value : (note.Length > 300 ? note.Substring(0, 300) : note))) cmd.ExecuteNonQuery(); }
            catch (Exception ex) { RiwaqChat.Log.Error(ex); }
        }
        static object ToolInfo(AiTools.Tool t)
        {
            return D("name", t.Name, "title", t.Title, "description", t.Desc, "inputSchema", t.Schema,
                "annotations", D("title", t.Title, "readOnlyHint", !t.Write, "destructiveHint", false, "openWorldHint", t.Name == "add_image_from_url"));
        }

        // ---------- /mcp ----------
        static async Task Mcp(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (req.HttpMethod == "GET" || req.HttpMethod == "DELETE") { res.StatusCode = 405; res.AppendHeader("Allow", "POST"); return; }
            if (req.HttpMethod != "POST") { res.StatusCode = 405; res.AppendHeader("Allow", "POST"); return; }
            using (var c = Db.Open())
            {
                int tokenId; var s = Bearer(c, req, res, out tokenId); if (s == null) return;
                Dictionary<string, object> m; try { m = Web.Body(req, 400000); } catch (BadRequestException) { Rpc(res, 400, null, null, D("code", -32700, "message", "Parse error")); return; }
                var method = ShopJson.Str(ShopJson.At(m, "method"), 80); object id = ShopJson.At(m, "id"); var p = ShopJson.Sub(m, "params");
                if (!m.ContainsKey("id")) { res.StatusCode = 202; return; }   // a notification (notifications/initialized, cancelled...)
                switch (method)
                {
                    case "initialize":
                        {
                            var want = ShopJson.Str(ShopJson.At(p, "protocolVersion"), 20);
                            var v = AiConnect.Versions.Contains(want) ? want : AiConnect.Versions[0];
                            Rpc(res, 200, id, D("protocolVersion", v, "capabilities", D("tools", D("listChanged", false)),
                                "serverInfo", D("name", "sellybot", "title", "Sellybot", "version", "1.0.0"), "instructions", AiTools.Instructions), null);
                            return;
                        }
                    case "ping": Rpc(res, 200, id, D(), null); return;
                    case "tools/list": Rpc(res, 200, id, D("tools", AiTools.All.Select(ToolInfo).ToList()), null); return;
                    case "tools/call":
                        {
                            var name = ShopJson.Str(ShopJson.At(p, "name"), 60);
                            if (AiTools.Find(name) == null) { Rpc(res, 200, id, null, D("code", -32602, "message", "Unknown tool: " + name)); return; }
                            try
                            {
                                var r = await RunTool(c, req, s, tokenId, name, ShopJson.Sub(p, "arguments"));
                                Rpc(res, 200, id, D("content", new[] { D("type", "text", "text", ShopJson.Write(r)) }, "isError", false), null);
                            }
                            catch (AiToolError ex) { Rpc(res, 200, id, D("content", new[] { D("type", "text", "text", ex.Message) }, "isError", true), null); }
                            return;
                        }
                    case "server/discover": Rpc(res, 404, id, null, D("code", -32601, "message", "Method not found (this server uses initialize, protocol " + string.Join(", ", AiConnect.Versions) + ")")); return;
                    default: Rpc(res, 200, id, null, D("code", -32601, "message", "Method not found: " + method)); return;
                }
            }
        }
        static void Rpc(HttpResponse res, int status, object id, object result, object error)
        {
            var o = D("jsonrpc", "2.0", "id", id); if (error != null) o["error"] = error; else o["result"] = result;
            Json(res, status, o);
        }

        // ---------- /api/ai ----------
        static async Task Rest(HttpContext ctx, string tool)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (tool.Length == 0 && req.HttpMethod == "GET")
            {
                Json(res, 200, D("about", "Sellybot store setup API: the tools of the MCP server at /mcp as plain JSON. POST /api/ai/<tool> with a JSON body of its arguments and 'Authorization: Bearer <token>' (OAuth 2.1, see /.well-known/oauth-authorization-server).",
                    "instructions", AiTools.Instructions, "tools", AiTools.All.Select(t => (object)D("name", t.Name, "title", t.Title, "description", t.Desc, "input_schema", t.Schema, "changes_things", t.Write)).ToList()));
                return;
            }
            if (req.HttpMethod != "POST") { res.StatusCode = 405; res.AppendHeader("Allow", "POST"); return; }
            using (var c = Db.Open())
            {
                int tokenId; var s = Bearer(c, req, res, out tokenId); if (s == null) return;
                if (AiTools.Find(tool) == null) { Json(res, 404, D("error", "unknown_tool", "message", "No tool named " + tool)); return; }
                var args = Web.Body(req, 400000);
                try { Json(res, 200, D("ok", true, "result", await RunTool(c, req, s, tokenId, tool, args))); }
                catch (AiToolError ex) { Json(res, 400, D("ok", false, "error", "refused", "message", ex.Message)); }
            }
        }

        // ---------- the photo page ----------
        static void Photos(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            var t = req.QueryString["t"] ?? "";
            using (var c = Db.Open())
            {
                int upId = 0, storeId = 0, count = 0;
                using (var cmd = Db.Cmd(c, "SELECT Id, StoreId, Count FROM dbo.AiUploads WHERE Hash=@h AND ExpiresAt > SYSUTCDATETIME()", "@h", AiConnect.Hash(t)))
                using (var r = cmd.ExecuteReader()) if (r.Read()) { upId = (int)r[0]; storeId = (int)r[1]; count = (int)r[2]; }
                if (req.HttpMethod == "POST")
                {
                    if (!Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    if (upId == 0) { Web.Error(res, 410, "expired", "اللينك ده خلص. اطلب لينك جديد من Claude."); return; }
                    if (count >= 120) { Web.Error(res, 400, "many", "اترفع 120 صورة باللينك ده. اطلب لينك جديد."); return; }
                    if (!Web.Allow("ai-photo:" + upId, 200, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "صور كتير. استنى شوية."); return; }
                    var b = Web.Body(req, 2400000);
                    var name = Web.Str(b, "name", 200) ?? "";
                    Dictionary<string, object> img;
                    try { img = ShopImages.Save(c, storeId, null, Web.Str(b, "data", 1800000), Web.Str(b, "small", 400000), ShopJson.Int(ShopJson.At(b, "w"), 1), ShopJson.Int(ShopJson.At(b, "h"), 1), System.IO.Path.GetFileNameWithoutExtension(name)); }
                    catch (ShopException ex) { Web.Error(res, 400, ex.Code, ex.Message); return; }
                    using (var cmd = Db.Cmd(c, "INSERT INTO dbo.AiPhotos(StoreId, UploadId, FileName, Path) VALUES(@s, @u, @n, @p); UPDATE dbo.AiUploads SET Count=Count+1 WHERE Id=@u", "@s", storeId, "@u", upId, "@n", name, "@p", (string)img["path"])) cmd.ExecuteNonQuery();
                    Json(res, 200, D("ok", true, "image", img["path"]));
                    return;
                }
                res.AppendHeader("X-Frame-Options", "DENY");
                if (upId == 0) { Page(res, 410, "اللينك ده خلص", "<p>لينك رفع الصور بيشتغل 24 ساعة بس. قول لـ Claude يدّيك لينك جديد.</p>"); return; }
                var store = Db.StoreById(c, storeId);
                Page(res, 200, "ارمي صور منتجاتك هنا", "<p class=\"lead\">لمتجر <b>" + Enc(store == null ? "" : store.Name) + "</b>. اختار الصور كلها مرة واحدة، وخلّي اسم كل صورة اسم المنتج لو تقدر. بعد ما تخلص ارجع لـ Claude وقوله «خلّصت».</p>" +
                    "<label class=\"drop\" id=\"dz\"><input id=\"f\" type=\"file\" accept=\"image/jpeg,image/png,image/webp\" multiple hidden>📷 دوس هنا واختار الصور، أو اسحبها هنا</label><ul class=\"list\" id=\"l\"></ul>" +
                    "<script>" + PhotoJs + "</script>");
            }
        }
        // shrinks like the dashboard does (1300 px + a 480 px copy, JPEG), then sends each picture alone
        const string PhotoJs = @"
var dz=document.getElementById('dz'),f=document.getElementById('f'),l=document.getElementById('l');
dz.addEventListener('dragover',function(e){e.preventDefault()});dz.addEventListener('drop',function(e){e.preventDefault();go(e.dataTransfer.files)});f.addEventListener('change',function(){go(f.files)});
function shrink(img,max,q){var k=Math.min(1,max/Math.max(img.naturalWidth,img.naturalHeight)),c=document.createElement('canvas');c.width=Math.round(img.naturalWidth*k);c.height=Math.round(img.naturalHeight*k);c.getContext('2d').drawImage(img,0,0,c.width,c.height);return{d:c.toDataURL('image/jpeg',q).split(',')[1],w:c.width,h:c.height}}
function load(file){return new Promise(function(ok,no){var u=URL.createObjectURL(file),i=new Image();i.onload=function(){ok(i)};i.onerror=no;i.src=u})}
async function go(files){for(var i=0;i<files.length;i++){var file=files[i],li=document.createElement('li');li.innerHTML='<span></span><b>⏳</b>';li.firstChild.textContent=file.name;l.appendChild(li);
try{var img=await load(file),big=shrink(img,1300,.86),small=shrink(img,480,.8);var r=await fetch(location.href,{method:'POST',headers:{'content-type':'application/json','X-Requested-With':'fetch'},body:JSON.stringify({name:file.name,data:big.d,small:small.d,w:big.w,h:big.h})});var j=await r.json().catch(function(){return{}});li.lastChild.textContent=r.ok?'✓':'✗ '+(j.message||'')}catch(e){li.lastChild.textContent='✗'}}}";
    }
}
