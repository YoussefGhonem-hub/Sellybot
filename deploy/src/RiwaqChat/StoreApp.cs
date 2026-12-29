// The merchant's phone app (mobile-app/app, lib/merchant): api/app.ashx, on the owner's rc_auth cookie (the same as dashboard.html).
//   - a long sign-in per device, like the admin app (AdminApp.cs): auth.ashx login / signup with "device" also give a device token, and
//     the app trades it for a fresh rc_auth cookie (device-login) up to 30 days after it was last used. The devices list, ending one,
//     «اخرج من الأجهزة التانية».
//   - ending cookies from the server: Stores.SignedOutAt. Every rc_auth given before it is refused by Me.Require, on the store row it
//     reads anyway (no extra query per request). Set by «اخرج من الأجهزة التانية», a new password (here or by the admin) and a reset.
//     The time is taken from this server's clock, the same clock the cookie's own time comes from, so the cookie given right after
//     it is never "older" than it. Cookies from before the column existed keep working (it starts empty).
//   - one merchant, one login: a linked store (ShopBrands.cs) has no password of its own, so the password, the devices and the
//     sign-outs are the whole group's (the main store and the stores linked to it).
//   - the owner's own password: change it, forgot it (a 6-digit code on the owner's WhatsApp from Sellybot's number, or from the
//     store's own when Sellybot's can't send), and asking for the account to be deleted (Apple's rule: a ticket the admin acts on)
//   - the badge counts in one light request (me is heavy); what's new since the app's cursor is StoreEvents.cs
//   - «الجديد في Sellybot» (whats-new.js) as JSON, filtered by the store's plan the way dashboard.html filters it
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RiwaqChat
{
    public static class StoreApp
    {
        // dbo.StoreDevices: one row per phone the owner signed in on. StoreEvents/StoreLive read PushToken / PushEnv / Prefs to push.
        // dbo.StoreCodes: «نسيت الباسورد» codes, hashed (HMAC with AuthSecret), 15 minutes, 5 tries.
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
END
IF COL_LENGTH('dbo.Stores', 'SignedOutAt') IS NULL ALTER TABLE dbo.Stores ADD SignedOutAt DATETIME2 NULL;
IF COL_LENGTH('dbo.Stores', 'DeleteAskedAt') IS NULL ALTER TABLE dbo.Stores ADD DeleteAskedAt DATETIME2 NULL;
IF COL_LENGTH('dbo.Stores', 'NewsSeen') IS NULL ALTER TABLE dbo.Stores ADD NewsSeen NVARCHAR(80) NULL;
IF OBJECT_ID('dbo.StoreCodes') IS NULL
BEGIN
  CREATE TABLE dbo.StoreCodes(
    Id INT IDENTITY(1,1) PRIMARY KEY,
    StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    Hash CHAR(64) NOT NULL, Tries INT NOT NULL DEFAULT 0,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), ExpiresAt DATETIME2 NOT NULL, UsedAt DATETIME2 NULL,
    Ip NVARCHAR(64) NULL, Fail NVARCHAR(200) NULL);
  CREATE INDEX IX_StoreCodes_Store ON dbo.StoreCodes(StoreId, Id);
END";

        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        public const int DeviceDays = 30, CodeMinutes = 15, CodeTries = 5, MaxDevices = 20;
        const string Ended = "الدخول على الجهاز ده خلص، ادخل تاني بالإيميل والباسورد.";
        const string BadCode = "الكود غلط أو وقته خلص. راجعه أو اطلب كود جديد.";
        static readonly TimeSpan Hour = TimeSpan.FromHours(1);

        // the lowest merchant app version the server still works with ("" = any)
        public static string MinVersion(SqlConnection c) { return Billing.Get(c, "AppMin") ?? ""; }

        // Db.ReadStore: a time column the schema adds at the first connection (a database without it yet reads as empty)
        public static string Str(IDataRecord r, string column)
        {
            try { return r[column] as string; } catch (IndexOutOfRangeException) { return null; }
        }

        public static DateTime? When(IDataRecord r, string column)
        {
            try { var v = r[column]; return v is DateTime ? DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc) : (DateTime?)null; }
            catch (IndexOutOfRangeException) { return null; }
        }

        public static string DeleteAsked(StoreInfo s) { return s != null && s.DeleteAskedAt.HasValue ? s.DeleteAskedAt.Value.ToString("o") : ""; }

        static string Hash(string token)
        {
            using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(token ?? ""))).Replace("-", "").ToLowerInvariant();
        }
        static string Platform(string p) { p = (p ?? "").ToLowerInvariant(); return p == "ios" || p == "android" || p == "windows" || p == "macos" || p == "web" ? p : "android"; }
        static DateTime ToSecond(DateTime t) { return new DateTime(t.Ticks - t.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc); }

        // the merchant's stores: the main one and the ones linked to it (ShopBrands.cs). @m = the main store's id.
        const string Group = "(SELECT Id FROM dbo.Stores WHERE Id=@m OR ParentId=@m)";
        static int MainId(SqlConnection c, StoreInfo s) { var m = ShopBrands.Main(c, s); return m == null ? s.Id : m.Id; }

        static int Exec(SqlConnection c, string sql, params object[] args) { using (var cmd = Db.Cmd(c, sql, args)) return cmd.ExecuteNonQuery(); }

        // ---------- devices ----------
        public static string NewDevice(SqlConnection c, int storeId, string name, string platform, string version)
        {
            var bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            var token = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            name = (name ?? "").Trim(); if (name.Length > 80) name = name.Substring(0, 80);
            // old rows go, and at most MaxDevices stay signed in (the least used one ends first)
            Exec(c, @"DELETE FROM dbo.StoreDevices WHERE StoreId=@s AND (RevokedAt < DATEADD(DAY, -30, SYSUTCDATETIME()) OR LastAt < DATEADD(DAY, -60, SYSUTCDATETIME()));
                      INSERT INTO dbo.StoreDevices(StoreId, Name, Platform, AppVersion, TokenHash) VALUES(@s, @n, @p, @v, @h);
                      WITH x AS (SELECT RevokedAt, PushToken, ROW_NUMBER() OVER (ORDER BY LastAt DESC, Id DESC) AS n FROM dbo.StoreDevices WHERE StoreId=@s AND RevokedAt IS NULL)
                      UPDATE x SET RevokedAt=SYSUTCDATETIME(), PushToken=NULL WHERE n > @max;",
                "@s", storeId, "@n", name.Length == 0 ? "موبايل" : name, "@p", Platform(platform), "@v", (object)version ?? DBNull.Value, "@h", Hash(token), "@max", MaxDevices);
            return token;
        }

        // auth.ashx login / signup / app.ashx reset: the phone app sends "device" (its name), "platform" and "version"; the web sends none
        public static Dictionary<string, object> WithDevice(SqlConnection c, int storeId, Dictionary<string, object> b, Dictionary<string, object> answer)
        {
            var dev = Web.Str(b, "device", 80);
            if (!string.IsNullOrWhiteSpace(dev))
            {
                answer["deviceToken"] = NewDevice(c, storeId, dev, Web.Str(b, "platform", 12), Web.Str(b, "version", 20));
                answer["appMin"] = MinVersion(c);
            }
            return answer;
        }

        // the device's row while its token still works: not ended, used in the last DeviceDays days
        static int DeviceRow(SqlConnection c, string token, out int storeId)
        {
            storeId = 0;
            if (string.IsNullOrEmpty(token) || token.Length < 20) return 0;
            using (var cmd = Db.Cmd(c, "SELECT Id, StoreId FROM dbo.StoreDevices WHERE TokenHash=@h AND RevokedAt IS NULL AND LastAt > DATEADD(DAY, -@d, SYSUTCDATETIME())", "@h", Hash(token), "@d", DeviceDays))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { storeId = (int)r[1]; return (int)r[0]; }
            return 0;
        }

        // my device among the group's (0 = not one of them, or ended)
        static int MyDevice(SqlConnection c, StoreInfo s, string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length < 20) return 0;
            using (var cmd = Db.Cmd(c, "SELECT Id FROM dbo.StoreDevices WHERE TokenHash=@h AND RevokedAt IS NULL AND LastAt > DATEADD(DAY, -@d, SYSUTCDATETIME()) AND StoreId IN " + Group,
                "@h", Hash(token), "@d", DeviceDays, "@m", MainId(c, s)))
                return cmd.ExecuteScalar() is int id ? id : 0;
        }

        public static void DeviceLogin(HttpContext ctx, SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            if (!Web.Allow("st-device:" + Web.Ip(ctx.Request), 30, TimeSpan.FromMinutes(15))) { Web.Error(res, 429, "rate_limited", "محاولات كتير، استنى ربع ساعة وجرّب تاني."); return; }
            int storeId; var id = DeviceRow(c, Web.Str(b, "token", 100), out storeId);
            var s = id > 0 ? Db.StoreById(c, storeId) : null;
            if (s == null) { Web.Error(res, 401, "device_ended", Ended); return; }
            Exec(c, "UPDATE dbo.StoreDevices SET LastAt=SYSUTCDATETIME(), AppVersion=ISNULL(@v, AppVersion) WHERE Id=@id", "@v", (object)Web.Str(b, "version", 20) ?? DBNull.Value, "@id", id);
            Web.SignIn(ctx, s.Id);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "appMin", MinVersion(c) }, { "id", s.Id }, { "slug", s.Slug }, { "name", s.Name } });
        }

        public static void DeviceLogout(SqlConnection c, string token)
        {
            if (string.IsNullOrEmpty(token)) return;
            Exec(c, "UPDATE dbo.StoreDevices SET RevokedAt=SYSUTCDATETIME(), PushToken=NULL WHERE TokenHash=@h AND RevokedAt IS NULL", "@h", Hash(token));
        }

        // brands.ashx «switch» / «new»: the app's device goes with the owner to the other store of the group, so device-login opens it
        public static bool MoveDevice(SqlConnection c, string token, StoreInfo me, int toId)
        {
            if (string.IsNullOrEmpty(token) || token.Length < 20 || me == null) return false;
            return Exec(c, "UPDATE dbo.StoreDevices SET StoreId=@to, LastAt=SYSUTCDATETIME() WHERE TokenHash=@h AND RevokedAt IS NULL AND StoreId IN " + Group + " AND @to IN " + Group,
                "@to", toId, "@h", Hash(token), "@m", MainId(c, me)) > 0;
        }

        // Ends every owner cookie given before now and every device but keep (a token, or null = all) in the store's group.
        // Returns the cut; a cookie given after it (Web.SignIn right after) works.
        public static void EndSessions(SqlConnection c, int storeId, string keep) { var s = Db.StoreById(c, storeId); if (s != null) EndSessions(c, s, keep); }
        public static void EndSessions(SqlConnection c, StoreInfo s, string keep)
        {
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.StoreDevices SET RevokedAt=SYSUTCDATETIME(), PushToken=NULL WHERE StoreId IN " + Group + @" AND RevokedAt IS NULL AND TokenHash<>@h;
                                         UPDATE dbo.Stores SET SignedOutAt=@t WHERE Id IN " + Group, "@m", MainId(c, s), "@h", string.IsNullOrEmpty(keep) ? "" : Hash(keep)))
            {
                cmd.Parameters.Add("@t", SqlDbType.DateTime2).Value = ToSecond(DateTime.UtcNow);   // to the second, like the cookie's own time
                cmd.ExecuteNonQuery();
            }
            try { AiConnect.End(c, s.Id); } catch (Exception ex) { Log.Error(ex); }   // «ربط Claude»: every AI sign-in ends too
        }

        // ---------- signed out ----------
        // «نسيت الباسورد؟»: {email} = the account's email OR the owner's WhatsApp number -> a 6-digit code on that WhatsApp.
        // It says plainly what happened (2026-12-11: a new merchant asked twice, got no code, and the same «لو الإيميل ده عليه حساب...»
        // in every case left him and us guessing): no account with it, an account that can't take a code, the code went to the number
        // ending in 372, or it couldn't go. Whether an email has an account is no secret here: the sign-up already says «الإيميل ده عنده حساب».
        // The number: the email may have been mistyped at sign-up, the number is where the code goes anyway (the newest account on it).
        public static void Forgot(HttpContext ctx, SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            string ip = Web.Ip(ctx.Request), who = Who(b), support = Billing.WhatsApp(c) ?? "", wa = Billing.WaNumber(support);
            string help = support.Length > 0 ? " كلّمنا على واتساب " + support + " ونغيّرهولك." : "";
            if (who == null) { Web.Error(res, 400, "bad_who", "اكتب إيميل حسابك، أو رقم الواتساب اللي سجّلت بيه (مثلًا 01001234567)."); return; }
            if (!Web.Allow("st-forgot-i:" + ip, 6, Hour) || !Web.Allow("st-forgot-e:" + who, 3, Hour)) { Web.Error(res, 429, "rate_limited", "طلبت أكواد كتير. استنى ساعة وجرّب تاني."); return; }
            var found = Account(c, who);
            if (found == null)
            {
                Web.Error(res, 404, "no_account", who.IndexOf('@') < 0
                    ? "مفيش حساب على Sellybot بالرقم ده. اكتب إيميل حسابك بدله."
                    : "مفيش حساب على Sellybot بالإيميل ده. راجعه حرف حرف، أو اكتب رقم الواتساب اللي سجّلت بيه بدله.");
                return;
            }
            var s = Resettable(found);
            if (s == null) { Web.Error(res, 409, "no_code", (string.IsNullOrEmpty(found.OwnerPhone) ? "الحساب ده مفيهوش رقم واتساب نبعتله عليه الكود." : "الحساب ده مابيتغيّرش باسورده بكود.") + help); return; }
            bool ours; string end = Ending(s.OwnerPhone), why = SendCode(c, s, ip, out ours);
            if (why != null) { Web.Error(res, 503, "not_sent", "ماقدرناش نبعت الكود على الواتساب اللي آخره " + end + " دلوقتي." + (help.Length > 0 ? help : " جرّب كمان شوية.")); return; }
            string msg = "بعتنالك كود من 6 أرقام على الواتساب اللي آخره " + end + "، من " + (ours ? "رقم Sellybot" : "رقم واتساب متجرك") + "، وصالح " + CodeMinutes + " دقيقة."
                + (support.Length > 0 ? " لو ده مش آخر رقمك، أو الكود ماوصلش خلال دقيقة، كلّمنا على واتساب " + support + " ونغيّرهولك." : "");
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "message", msg }, { "minutes", CodeMinutes }, { "support", wa }, { "ending", end } });
        }

        // {email} (or {phone}): a valid email in lower case, or a WhatsApp number as 20…, or null
        static string Who(Dictionary<string, object> b)
        {
            var raw = (Web.Str(b, "email", 200) ?? Web.Str(b, "phone", 40) ?? "").Trim();
            if (raw.IndexOf('@') >= 0) { raw = raw.ToLowerInvariant(); return Web.ValidEmail(raw) ? raw : null; }
            return raw.Length == 0 ? null : Offers.Norm(raw);
        }

        // Signing in (the web, the app, «ربط Claude»): the email, the store id, or the owner's WhatsApp number (2026-12-29: «نسيت الباسورد»
        // takes the number and the sign-in didn't, so a merchant who typed her number made a new password every time, and each one signed
        // her other devices out). null = wrong, or busy (too many wrong tries on the account). One answer for an unknown number and a wrong
        // password. A number may have more than one account: the one whose password it is; the store id is looked at too, it may be digits.
        public static StoreInfo SignIn(SqlConnection c, string typed, string password, out bool busy)
        {
            busy = false; typed = (typed ?? "").Trim().ToLowerInvariant(); password = password ?? "";
            string acct = Web.AccountKey(typed);
            if (Web.Over(acct, Web.AccountTries, Web.AccountWindow)) { busy = true; return null; }
            var all = new List<StoreInfo>();
            if (typed.IndexOf('@') >= 0) all.Add(Db.StoreByEmail(c, typed));
            else
            {
                all.Add(Db.StoreBySlug(c, typed));
                // only what looks like a number: «riwaq-01001234567» is a store id
                var phone = Regex.IsMatch(ShopJson.Digits(typed) ?? "", @"^\+?[\d\s\-()]{10,20}$") ? Offers.Norm(typed) : null;
                if (phone != null)
                {
                    var ids = new List<int>();
                    using (var cmd = Db.Cmd(c, @"SELECT TOP 5 Id FROM dbo.Stores WHERE OwnerPhone IN (@a, @b) AND IsAdmin=0 AND ParentId IS NULL AND Slug<>@site AND PasswordHash LIKE 'pbkdf2$%' ORDER BY CreatedAt DESC",
                        "@a", phone, "@b", phone.StartsWith("20", StringComparison.Ordinal) ? "0" + phone.Substring(2) : phone, "@site", SiteBot.Slug))
                    using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
                    all.AddRange(ids.Select(i => Db.StoreById(c, i)));
                }
            }
            all = all.Where(x => x != null).GroupBy(x => x.Id).Select(g => g.First()).ToList();
            // the store's own bucket too: its email, its store id and its number are one account
            var open = all.Where(x => !Web.Over("acct-fail:store:" + x.Id, Web.AccountTries, Web.AccountWindow)).ToList();
            if (all.Count > 0 && open.Count == 0) { busy = true; return null; }
            var s = open.FirstOrDefault(x => Web.CheckPassword(password, x.PasswordHash));
            if (s != null) return s;
            Web.Miss(acct, Web.AccountWindow); foreach (var x in open) Web.Miss("acct-fail:store:" + x.Id, Web.AccountWindow);
            return null;
        }

        // the account of an email, or the newest main account whose owner's WhatsApp is the number (one with a real password first)
        static StoreInfo Account(SqlConnection c, string who)
        {
            if (who.IndexOf('@') >= 0) return Db.StoreByEmail(c, who);
            string local = who.StartsWith("20", StringComparison.Ordinal) ? "0" + who.Substring(2) : who;   // a number kept as 010…
            using (var cmd = Db.Cmd(c, @"SELECT TOP 1 Id FROM dbo.Stores WHERE OwnerPhone IN (@a, @b) AND IsAdmin=0 AND ParentId IS NULL AND Slug<>@site
                                         ORDER BY CASE WHEN PasswordHash LIKE 'pbkdf2$%' THEN 0 ELSE 1 END, CreatedAt DESC", "@a", who, "@b", local, "@site", SiteBot.Slug))
                return cmd.ExecuteScalar() is int id ? Db.StoreById(c, id) : null;
        }

        // the number's last 3 digits: enough for the owner to know it, nothing for anyone else
        static string Ending(string phone)
        {
            var d = new string((phone ?? "").Where(char.IsDigit).ToArray());
            return d.Length > 3 ? d.Substring(d.Length - 3) : d;
        }

        // who can reset by code: a main store with a real password and the owner's WhatsApp; not Sellybot's own stores
        static StoreInfo Resettable(StoreInfo s)
        {
            return s == null || s.ParentId.HasValue || s.IsAdmin || s.Slug == SiteBot.Slug || string.IsNullOrEmpty(s.OwnerPhone)
                || !(s.PasswordHash ?? "").StartsWith("pbkdf2$", StringComparison.Ordinal) ? null : s;
        }

        // the number the codes come from: Sellybot's own (setting OwnerCodeFrom, else StaffCodeFrom, else "sellybot": the store whose
        // WhatsApp sends them; "" = none), else the store's own WhatsApp, else none
        static StoreInfo SellybotSender(SqlConnection c)
        {
            var slug = Web.Setting("OwnerCodeFrom", Web.Setting("StaffCodeFrom", SiteBot.Slug));
            var x = string.IsNullOrEmpty(slug) ? null : Db.StoreBySlug(c, slug);
            return x != null && WaNotify.CantSend(c, x) == null ? x : null;
        }
        static StoreInfo CodeSender(SqlConnection c, StoreInfo s) { return SellybotSender(c) ?? (s != null && WaNotify.CantSend(c, s) == null ? s : null); }

        static string CodeHash(int storeId, string code)
        {
            var key = Web.Setting("AuthSecret") ?? "";
            using (var h = new HMACSHA256(Encoding.UTF8.GetBytes("owner-code|" + key)))
                return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(storeId + "|" + code))).Replace("-", "").ToLowerInvariant();
        }

        // The code, and its WhatsApp at once (asked for by the owner: also at night). Waits for Wapilot's answer, up to 15 s, so the page
        // can say whether it went: null = sent (or still going after 15 s), otherwise why not (kept in StoreCodes.Fail too).
        // ours: from Sellybot's number (otherwise the store's own).
        static string SendCode(SqlConnection c, StoreInfo s, string ip, out bool ours)
        {
            var rnd = new byte[4]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(rnd);
            string code = (BitConverter.ToUInt32(rnd, 0) % 1000000).ToString("000000", CultureInfo.InvariantCulture); int id;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.StoreCodes SET UsedAt=SYSUTCDATETIME() WHERE StoreId=@s AND UsedAt IS NULL;
                                         DELETE FROM dbo.StoreCodes WHERE StoreId=@s AND At < DATEADD(DAY, -7, SYSUTCDATETIME());
                                         INSERT INTO dbo.StoreCodes(StoreId, Hash, ExpiresAt, Ip) OUTPUT INSERTED.Id VALUES(@s, @h, DATEADD(MINUTE, @m, SYSUTCDATETIME()), @ip)",
                "@s", s.Id, "@h", CodeHash(s.Id, code), "@m", CodeMinutes, "@ip", ip.Length > 64 ? ip.Substring(0, 64) : ip)) id = (int)cmd.ExecuteScalar();
            string to = s.OwnerPhone + "@c.us";
            string text = "كود تغيير باسورد حسابك على Sellybot (" + s.Name + "): *" + code + "*\nصالح " + CodeMinutes + " دقيقة. ماتديهوش لحد، وفريق Sellybot عمره ما هيطلبه منك.\nلو مش انت اللي طلبته، تجاهل الرسالة وباسوردك زي ما هو.";
            var sellybot = SellybotSender(c); var from = sellybot ?? CodeSender(c, s); ours = sellybot != null;
            if (from == null) { Exec(c, "UPDATE dbo.StoreCodes SET Fail=@f WHERE Id=@i", "@f", WaNotify.NotLinked, "@i", id); return WaNotify.NotLinked; }
            string token = WaAccount.Token(c, from), instance = from.WaInstance;
            var send = Task.Run(async () =>
            {
                string why;
                try { await Wapilot.Send(token, instance, to, text, "sb-owner-code-" + id); why = null; }
                catch (WaException ex) { why = ex.Message; }
                catch (Exception ex) { Log.Error(ex); why = ex.GetBaseException().Message; }
                if (why != null)
                    try { using (var c2 = Db.Open()) Exec(c2, "UPDATE dbo.StoreCodes SET Fail=@f WHERE Id=@i", "@f", why.Length > 200 ? why.Substring(0, 200) : why, "@i", id); }
                    catch (Exception ex) { Log.Error(ex); }
                return why;
            });
            try { return send.Wait(TimeSpan.FromSeconds(15)) ? send.Result : null; }
            catch (Exception ex) { Log.Error(ex); return "error"; }
        }

        static bool CheckCode(SqlConnection c, int storeId, string code)
        {
            code = Regex.Replace(ShopJson.Digits(code ?? "") ?? "", @"\D", ""); if (code.Length != 6) return false;
            int id; string hash;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id, Hash FROM dbo.StoreCodes WHERE StoreId=@s AND UsedAt IS NULL AND ExpiresAt>SYSUTCDATETIME() AND Tries<@m ORDER BY Id DESC", "@s", storeId, "@m", CodeTries))
            using (var r = cmd.ExecuteReader()) { if (!r.Read()) return false; id = (int)r[0]; hash = (string)r[1]; }
            // the try is taken before the code is compared, in one statement: many requests at once don't get more tries
            if (Exec(c, "UPDATE dbo.StoreCodes SET Tries=Tries+1 WHERE Id=@i AND Tries<@m AND UsedAt IS NULL", "@i", id, "@m", CodeTries) == 0) return false;
            if (!Shops.SameKey(hash, CodeHash(storeId, code))) return false;
            return Exec(c, "UPDATE dbo.StoreCodes SET UsedAt=SYSUTCDATETIME() WHERE Id=@i AND UsedAt IS NULL", "@i", id) == 1;
        }

        // {email (or the WhatsApp number, as in forgot), code, password[, device, platform, version]}: the new password, every old sign-in
        // ends, and this one is signed in (the same answer as login, with ok and message)
        public static void Reset(HttpContext ctx, SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            string ip = Web.Ip(ctx.Request), who = Who(b), password = Web.Str(b, "password", 200) ?? "";
            if (!Web.Allow("st-reset-i:" + ip, 15, TimeSpan.FromMinutes(15)) || !Web.Allow("st-reset-e:" + (who ?? ""), 10, Hour)) { Web.Error(res, 429, "rate_limited", "محاولات كتير. استنى شوية وجرّب تاني."); return; }
            if (password.Length < 8) { Web.Error(res, 400, "weak_password", "الباسورد لازم يكون 8 حروف على الأقل."); return; }
            var s = who != null ? Resettable(Account(c, who)) : null;
            if (s == null || !CheckCode(c, s.Id, Web.Str(b, "code", 20))) { Web.Error(res, 400, "bad_code", BadCode); return; }
            Exec(c, "UPDATE dbo.Stores SET PasswordHash=@h WHERE Id=@id", "@h", Web.HashPassword(password), "@id", s.Id);
            EndSessions(c, s, null);
            Web.SignIn(ctx, s.Id);
            var me = WithDevice(c, s.Id, b, Me.Describe(c, Db.StoreById(c, s.Id)));
            me["ok"] = true; me["message"] = "اتغيّر الباسورد ✅ ودخلت على حسابك. أي جهاز تاني كان داخل خرج.";
            Web.Json(res, 200, me);
        }

        // an error the app hit (it has no other crash reports): into the site's error log, a few an hour per address
        public static void AppError(HttpRequest req, Dictionary<string, object> b, HttpResponse res)
        {
            if (Web.Allow("st-apperr:" + Web.Ip(req), 20, Hour))
                Log.Error(new AdminApp.AppReportedException("merchant app " + (Web.Str(b, "version", 20) ?? "?") + " · " + (Web.Str(b, "where", 60) ?? "") + " · " + (Web.Str(b, "message", 500) ?? "")));
            Web.Json(res, 200, new { ok = true });
        }

        // ---------- «الجديد في Sellybot» ----------
        // whats-new.js is a JavaScript file (window.SB_NEWS = [ {id: "...", ...}, ... ];), written by hand in object-literal syntax:
        // unquoted keys, comments, trailing commas. Json.NET reads exactly that (it allows all three) from the first "[" after SB_NEWS,
        // and stops at the array's end. Read again only when the file changes; a file it can't read keeps the last good list (logged).
        static readonly object NewsLock = new object();
        static DateTime newsStamp; static List<Dictionary<string, object>> news;

        public static List<Dictionary<string, object>> News()
        {
            string path; DateTime t;
            try { path = HostingEnvironment.MapPath("~/whats-new.js"); t = File.GetLastWriteTimeUtc(path); }
            catch (Exception) { return news ?? new List<Dictionary<string, object>>(); }
            lock (NewsLock)
            {
                if (news != null && t == newsStamp) return news;
                try { news = ParseNews(File.ReadAllText(path, Encoding.UTF8)); }
                catch (Exception ex) { Log.Error(new Exception("whats-new.js could not be read as a list: " + ex.Message)); if (news == null) news = new List<Dictionary<string, object>>(); }
                newsStamp = t;
                return news;
            }
        }

        public static List<Dictionary<string, object>> ParseNews(string js)
        {
            int at = (js ?? "").IndexOf("SB_NEWS", StringComparison.Ordinal);
            at = at < 0 ? -1 : js.IndexOf('[', at);
            if (at < 0) throw new FormatException("no window.SB_NEWS = [ ... ]");
            using (var r = new JsonTextReader(new StringReader(js.Substring(at))) { DateParseHandling = DateParseHandling.None, FloatParseHandling = FloatParseHandling.Double })
            {
                var arr = JArray.Load(r, new JsonLoadSettings { CommentHandling = CommentHandling.Ignore, LineInfoHandling = LineInfoHandling.Ignore });
                return arr.OfType<JObject>().Select(o => (Dictionary<string, object>)Plain(o)).Where(d => d.ContainsKey("id") && d["id"] is string).ToList();
            }
        }

        static object Plain(JToken t)
        {
            switch (t.Type)
            {
                case JTokenType.Object: { var d = new Dictionary<string, object>(); foreach (var p in ((JObject)t).Properties()) d[p.Name] = Plain(p.Value); return d; }
                case JTokenType.Array: return ((JArray)t).Select(Plain).ToArray();
                case JTokenType.Integer: return (long)t;
                case JTokenType.Float: return (double)t;
                case JTokenType.Boolean: return (bool)t;
                case JTokenType.Null: case JTokenType.Undefined: return null;
                default: return (string)t;
            }
        }

        // the features this store's plan doesn't include, the same list as me.hide
        public static List<string> Hidden(SqlConnection c, StoreInfo s) { return Inbox.Hide(c, s, Council.Hide(c, s, PlanGate.Hidden(c, s))); }

        // dashboard.html newsVisible(): shop = only where «متجري» is open (me.shop); feature = shown while the plan has any of them
        static bool NewsFor(Dictionary<string, object> n, List<string> hide, bool shop)
        {
            object v;
            if (n.TryGetValue("shop", out v) && v is bool && (bool)v && !shop) return false;
            if (!n.TryGetValue("feature", out v) || v == null) return true;
            var list = (v is object[] ? ((object[])v).Select(x => Convert.ToString(x)) : new[] { Convert.ToString(v) })
                .SelectMany(x => Regex.Split(x ?? "", @"[\s,]+")).Where(x => x.Length > 0).ToList();
            return list.Count == 0 || list.Any(f => !hide.Contains(f));
        }

        // {items: [...newest first], top: the newest id of all (what the web keeps as "seen"), filtered: true when signed in,
        //  seen: the newest of these items this account has already seen, on the website or any phone ("" = none)}
        public static void WhatsNew(HttpContext ctx, HttpResponse res)
        {
            var all = News();
            StoreInfo s = null; List<string> hide = null; bool shop = false; string seen = "";
            if (ctx.Request.Cookies[Web.StoreCookieName] != null)
                using (var c = Db.Open())
                {
                    s = Me.Require(ctx, c);
                    if (s != null) { hide = Hidden(c, s); shop = Shops.Visible(c, s); seen = NewsSeen(c, s); }
                }
            var items = s == null ? all : all.Where(n => NewsFor(n, hide, shop)).ToList();
            // the account keeps the place it reached in the whole list (the web marks the top of all of it): here the first of this
            // store's own items at or after that place, so the app compares its own items only
            int at = NewsAt(all, seen); var mark = at < 0 ? null : all.Skip(at).FirstOrDefault(n => items.Contains(n));
            Web.Json(res, 200, new Dictionary<string, object> { { "items", items }, { "top", all.Count > 0 ? all[0]["id"] : "" }, { "filtered", s != null },
                { "seen", mark == null ? "" : Convert.ToString(mark["id"]) } });
        }

        // «الجديد في Sellybot» seen per account, not per browser (the CRO review, 2026-12-04: it came back on every new device).
        // Stores.NewsSeen = an id of whats-new.js; only ever moves to a newer one (an old cached page or app can't move it back).
        static int NewsAt(List<Dictionary<string, object>> all, string id)
        {
            return string.IsNullOrEmpty(id) ? -1 : all.FindIndex(n => Convert.ToString(n["id"]) == id);
        }
        public static string NewsSeen(SqlConnection c, StoreInfo s)
        {
            try { using (var cmd = Db.Cmd(c, "SELECT NewsSeen FROM dbo.Stores WHERE Id=@s", "@s", s.Id)) return cmd.ExecuteScalar() as string ?? ""; }
            catch (SqlException ex) { Log.Error(ex); return ""; }   // never the reason «me» fails
        }
        public static void SeenNews(SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res)
        {
            var all = News(); int to = NewsAt(all, Web.Str(b, "id", 80)), now = NewsAt(all, NewsSeen(c, s));
            if (to >= 0 && (now < 0 || to < now))
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET NewsSeen=@id WHERE Id=@s", "@id", Convert.ToString(all[to]["id"]), "@s", s.Id)) cmd.ExecuteNonQuery();
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true } });
        }

        // ---------- signed in ----------
        // {device}: that device's long sign-in ends, and the cookie goes. Works signed out too (s = null): the token is enough.
        public static void Logout(HttpContext ctx, SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res)
        {
            DeviceLogout(c, Web.Str(b, "device", 100));
            Web.SignOut(ctx);
            Web.Json(res, 200, new { ok = true });
        }

        // the counts on the app's tabs, in one round trip: «متجري» only where it's open, «محادثاتي» only where the plan shows it.
        // No cursor here (StoreEvents.Since adds its own).
        public static Dictionary<string, object> Badges(SqlConnection c, StoreInfo s)
        {
            bool shop = Shops.Visible(c, s), inbox = !Hidden(c, s).Contains(Inbox.Feature);
            var q = new StringBuilder("SELECT (SELECT COUNT(*) FROM dbo.Tickets WHERE StoreId=@s AND Status='answered')");
            q.Append(shop ? @",
  (SELECT COUNT(*) FROM dbo.ShopOrders WHERE StoreId=@s AND Status IN ('new','noreply')),
  (SELECT COUNT(*) FROM dbo.ShopOrders WHERE StoreId=@s AND PayState='sent' AND Status NOT IN ('cancelled','returned')),
  (SELECT COUNT(*) FROM dbo.ShopReturns WHERE StoreId=@s AND Status='new'),
  (SELECT COUNT(*) FROM dbo.ShopReviews WHERE StoreId=@s AND Status='new')" : ", 0, 0, 0, 0");
            q.Append(inbox ? @",
  (SELECT COUNT(*) FROM dbo.InboxChats WHERE StoreId=@s AND Status='open' AND (LastFrom=1 OR NeedsHuman=1)),
  (SELECT COUNT(*) FROM dbo.InboxChats WHERE StoreId=@s AND Status='open' AND Unread > 0)" : ", 0, 0");
            q.Append(@";
SELECT TOP 1 Id, Kind, Status, DecidedAt FROM dbo.PlanRequests WHERE StoreId=@s AND Status IN ('approved','rejected') AND DecidedAt > DATEADD(day, -14, SYSUTCDATETIME()) ORDER BY DecidedAt DESC, Id DESC");
            var d = new Dictionary<string, object>();
            using (var cmd = Db.Cmd(c, q.ToString(), "@s", s.Id))
            using (var r = cmd.ExecuteReader())
            {
                r.Read();
                d["support"] = r.GetInt32(0); d["orders"] = r.GetInt32(1); d["pay"] = r.GetInt32(2); d["returns"] = r.GetInt32(3); d["reviews"] = r.GetInt32(4);
                d["chats"] = r.GetInt32(5); d["unread"] = r.GetInt32(6);
                d["reply"] = r.NextResult() && r.Read()
                    ? new Dictionary<string, object> { { "id", r["Id"] }, { "kind", r["Kind"] as string ?? "plan" }, { "status", r["Status"] }, { "at", Billing.Iso(r["DecidedAt"]) } } : null;
            }
            // what waits for the owner (unread chats are among the waiting ones, so they don't count twice)
            d["total"] = new[] { "orders", "pay", "returns", "reviews", "chats", "support" }.Sum(k => (int)d[k]);
            d["needs"] = Needs.Waiting(c, s.Id);   // «زباين محتاجينك»: customers still waiting (not in total: the chats among them already count)
            d["shop"] = shop; d["inbox"] = inbox;
            return d;
        }

        public static void Devices(SqlConnection c, StoreInfo s, string mine, HttpResponse res)
        {
            var list = new List<object>(); var me = string.IsNullOrEmpty(mine) ? "" : Hash(mine);
            using (var cmd = Db.Cmd(c, @"SELECT d.Id, d.Name, d.Platform, d.AppVersion, d.TokenHash, d.PushToken, d.CreatedAt, d.LastAt, d.StoreId, st.Name AS StoreName
                                         FROM dbo.StoreDevices d JOIN dbo.Stores st ON st.Id=d.StoreId
                                         WHERE d.StoreId IN " + Group + " AND d.RevokedAt IS NULL AND d.LastAt > DATEADD(DAY, -@d, SYSUTCDATETIME()) ORDER BY d.LastAt DESC",
                "@m", MainId(c, s), "@d", DeviceDays))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                    list.Add(new Dictionary<string, object> { { "id", r["Id"] }, { "name", r["Name"] }, { "platform", r["Platform"] }, { "version", r["AppVersion"] as string ?? "" },
                        { "push", r["PushToken"] is string }, { "me", (string)r["TokenHash"] == me }, { "created", Billing.Iso(r["CreatedAt"]) }, { "last", Billing.Iso(r["LastAt"]) },
                        { "store", new Dictionary<string, object> { { "id", r["StoreId"] }, { "name", r["StoreName"] } } } });
            Web.Json(res, 200, new Dictionary<string, object> { { "devices", list }, { "days", DeviceDays } });
        }

        public static void Revoke(SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id");
            if (id == null) { Web.Error(res, 400, "bad_request"); return; }
            int n = Exec(c, "UPDATE dbo.StoreDevices SET RevokedAt=SYSUTCDATETIME(), PushToken=NULL WHERE Id=@id AND RevokedAt IS NULL AND StoreId IN " + Group, "@id", id.Value, "@m", MainId(c, s));
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "ended", n > 0 } });
        }

        // «اخرج من الأجهزة التانية» {device}: every other device and every owner cookie given before now (the web too), in the whole
        // group; this device stays in, with a fresh cookie
        public static void OthersOut(HttpContext ctx, SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res)
        {
            EndSessions(c, s, Web.Str(b, "device", 100));
            Web.SignIn(ctx, s.Id);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "message", "خرّجنا كل الأجهزة التانية، والجهاز ده بس اللي فاضل داخل." } });
        }

        // {device, token, env, prefs:[kinds]}: the device's notification choices, and on an iPhone Apple's token for it
        public static void SetPush(SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res)
        {
            var id = MyDevice(c, s, Web.Str(b, "device", 100));
            if (id == 0) { Web.Error(res, 400, "no_device", "الجهاز ده مش متسجّل. اخرج وادخل تاني."); return; }
            var token = (Web.Str(b, "token", 200) ?? "").Trim();
            if (token.Length > 0 && !Regex.IsMatch(token, "^[0-9a-fA-F]{32,200}$")) { Web.Error(res, 400, "bad_token"); return; }
            var env = Web.Str(b, "env", 12) == "sandbox" ? "sandbox" : "production";
            object pv; string prefs = null; IEnumerable<object> given = null;
            if (b.TryGetValue("prefs", out pv)) given = pv is object[] ? (object[])pv : pv is System.Collections.ArrayList ? ((System.Collections.ArrayList)pv).Cast<object>() : null;
            if (given != null) prefs = string.Join(",", given.Select(x => Convert.ToString(x)).Where(x => StoreEvents.Kinds.Contains(x)).Distinct());
            Exec(c, @"UPDATE dbo.StoreDevices SET PushToken=CASE WHEN @t='' THEN NULL ELSE LOWER(@t) END, PushEnv=@e, Prefs=ISNULL(@p, Prefs), LastAt=SYSUTCDATETIME() WHERE Id=@id",
                "@t", token, "@e", env, "@p", (object)prefs ?? DBNull.Value, "@id", id);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "prefs", prefs == null ? null : prefs.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries) } });
        }

        // {old, new, device}: the merchant's own password (the main store's: a linked store has none). Every other device and every
        // older cookie ends; this one stays in.
        public static void Password(HttpContext ctx, SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res)
        {
            if (!Web.Allow("st-pass:" + s.Id, 10, Hour) || !Web.Allow("st-passi:" + Web.Ip(ctx.Request), 20, Hour)) { Web.Error(res, 429, "rate_limited", "محاولات كتير. استنى شوية وجرّب تاني."); return; }
            var main = ShopBrands.Main(c, s) ?? s;
            string old = Web.Str(b, "old", 200) ?? "", nw = Web.Str(b, "new", 200) ?? "";
            if (!Web.CheckPassword(old, main.PasswordHash)) { Web.Error(res, 400, "bad_current", "الباسورد الحالي غلط."); return; }
            if (nw.Length < 8) { Web.Error(res, 400, "weak_password", "الباسورد الجديد لازم يكون 8 حروف على الأقل."); return; }
            Exec(c, "UPDATE dbo.Stores SET PasswordHash=@h WHERE Id=@id", "@h", Web.HashPassword(nw), "@id", main.Id);
            EndSessions(c, s, Web.Str(b, "device", 100));
            Web.SignIn(ctx, s.Id);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "message", "اتغيّر الباسورد ✅ وأي جهاز تاني كان داخل على حسابك خرج." } });
        }

        // {password, reason}: Apple asks for deleting the account from inside the app. Nothing is deleted here: the request is kept
        // (Stores.DeleteAskedAt) and a ticket «طلب حذف الحساب» tells the admin, who deletes the store and its data with «🗑️ حذف المتجر»
        // (StoreWipe.cs: a main store takes its linked stores with it) within 7 days.
        public static void DeleteAccount(HttpContext ctx, SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res)
        {
            if (!Web.Allow("st-del:" + s.Id, 5, Hour)) { Web.Error(res, 429, "rate_limited", "محاولات كتير. استنى شوية وجرّب تاني."); return; }
            var main = ShopBrands.Main(c, s) ?? s;
            var no = StoreWipe.Refuse(main);
            if (no != null || main.IsAdmin) { Web.Error(res, 400, "protected", "الحساب ده تبع Sellybot نفسها ومايتحذفش من هنا."); return; }
            if (!Web.CheckPassword(Web.Str(b, "password", 200) ?? "", main.PasswordHash)) { Web.Error(res, 400, "bad_password", "الباسورد غلط."); return; }
            const string Subject = "طلب حذف الحساب";
            string reason = (Web.Str(b, "reason", 1000) ?? "").Trim();
            object open;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.Tickets WHERE StoreId=@s AND Subject=@sub AND Status IN ('open','answered') ORDER BY Id DESC", "@s", main.Id, "@sub", Subject)) open = cmd.ExecuteScalar();
            int ticket;
            if (open is int)
            {
                ticket = (int)open;   // asked already: the same ticket, with the reason added if there's a new one
                if (reason.Length > 0) Exec(c, "INSERT INTO dbo.TicketMessages(TicketId, FromAdmin, Body) VALUES (@t, 0, @b); UPDATE dbo.Tickets SET Status='open', UpdatedAt=SYSUTCDATETIME() WHERE Id=@t", "@t", ticket, "@b", "السبب: " + reason);
            }
            else
            {
                var names = new List<string>();
                using (var cmd = Db.Cmd(c, "SELECT Name, Slug FROM dbo.Stores WHERE ParentId=@m AND Id<>@m ORDER BY Id", "@m", main.Id))
                using (var r = cmd.ExecuteReader()) while (r.Read()) names.Add((string)r[0] + " (" + (string)r[1] + ")");
                var due = DateTime.UtcNow.AddHours(2).AddDays(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);   // Cairo's day, near enough
                string body = "صاحب المتجر طلب يحذف حسابه وكل الداتا بتاعته.\n"
                    + "المتجر: " + main.Name + " (" + main.Slug + ") · " + main.OwnerEmail + (string.IsNullOrEmpty(main.OwnerPhone) ? "" : " · " + main.OwnerPhone) + "\n"
                    + (names.Count > 0 ? "ومعاه متاجره التانية: " + string.Join("، ", names) + "\n" : "")
                    + "السبب: " + (reason.Length > 0 ? reason : "ماكتبش سبب") + "\n"
                    + "المطلوب: احذفه من «🗑️ حذف المتجر» لحد " + due + " (7 أيام)، وبلّغه هنا لما يخلص.";
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Tickets(StoreId, Subject, Category) OUTPUT INSERTED.Id VALUES (@s, @sub, 'other')", "@s", main.Id, "@sub", Subject)) ticket = (int)cmd.ExecuteScalar();
                Exec(c, "INSERT INTO dbo.TicketMessages(TicketId, FromAdmin, Body) VALUES (@t, 0, @b)", "@t", ticket, "@b", body);
            }
            Exec(c, "UPDATE dbo.Stores SET DeleteAskedAt=ISNULL(DeleteAskedAt, SYSUTCDATETIME()) WHERE Id IN " + Group, "@m", main.Id);
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "ticket", ticket },
                { "message", "وصلنا طلبك ✅ الإدارة هتحذف حسابك وكل الداتا بتاعته (المتجر والمحادثات والأوردرات والملفات) خلال 7 أيام. لو غيّرت رأيك قبلها، رد على تذكرة «طلب حذف الحساب» في «الدعم الفني»." } });
        }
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
                        // «فيه نسخة جديدة» (AppVersion.cs): the latest version per platform; GitHub tells it each TestFlight build
                        case "version": res.Cache.SetCacheability(HttpCacheability.NoCache); Web.Json(res, 200, AppVersion.Json(c)); return;
                        case "version-built": if (!post) break; AppVersion.Built(ctx, c, b, res); return;
                        // the device's token is enough to end it, so this works after the cookie ran out too
                        case "logout": if (!post) break; StoreApp.Logout(ctx, c, Me.Require(ctx, c), b, res); return;
                    }
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    switch (action)
                    {
                        case "badges": Web.Json(res, 200, StoreApp.Badges(c, s)); return;
                        case "events": Web.Json(res, 200, StoreEvents.Since(c, s, req.QueryString["since"]).Json()); return;
                        case "feed": Web.Json(res, 200, StoreEvents.Feed(c, s, req.QueryString["since"])); return;   // the dashboard's bell
                        case "news-seen": if (!post) break; StoreApp.SeenNews(c, s, b, res); return;   // «الجديد في Sellybot» seen, per account
                        case "devices": StoreApp.Devices(c, s, req.QueryString["device"], res); return;
                        case "device-revoke": if (!post) break; StoreApp.Revoke(c, s, b, res); return;
                        case "devices-out": if (!post) break; StoreApp.OthersOut(ctx, c, s, b, res); return;
                        case "device-push": if (!post) break; StoreApp.SetPush(c, s, b, res); return;
                        case "password": if (!post) break; StoreApp.Password(ctx, c, s, b, res); return;
                        case "pause": if (!post) break; Pause.Owner(c, s, b, res); return;   // «⏸️ وقّف حسابي مؤقتًا» / «▶️ رجّعه»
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
