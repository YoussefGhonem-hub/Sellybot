// «⏸️ إيقاف مؤقت»: the account stops for a while and starts again with everything it had. The admin does it from the store's box
// (admin «المتاجر»), the owner from his dashboard / app («⏸️ وقّف حسابي مؤقتًا») or by asking سيلّي (my_account_pause).
// It is Stores.Status='suspended' (what every reply, job and the «متجري» site already stop for), on the main store and its other
// stores together, plus who did it (PausedBy 'admin' / 'owner'), when and why. The owner starts again only what he stopped himself;
// a pause by the admin is lifted by the admin only. Nothing is deleted: plan days, WhatsApp link, products and chats stay as they are.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;

namespace RiwaqChat
{
    public static class Pause
    {
        const string Schema = @"
IF COL_LENGTH('dbo.Stores', 'PausedAt') IS NULL ALTER TABLE dbo.Stores ADD PausedAt DATETIME2 NULL;
IF COL_LENGTH('dbo.Stores', 'PausedBy') IS NULL ALTER TABLE dbo.Stores ADD PausedBy NVARCHAR(8) NULL;
IF COL_LENGTH('dbo.Stores', 'PauseWhy') IS NULL ALTER TABLE dbo.Stores ADD PauseWhy NVARCHAR(300) NULL;";

        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        const string Group = "(SELECT Id FROM dbo.Stores WHERE Id=@m OR ParentId=@m)";
        public const string Ticket = "إيقاف الحساب مؤقتًا";

        public static bool On(StoreInfo s) { return s != null && !string.Equals(s.Status, "active", StringComparison.OrdinalIgnoreCase); }

        // the box the admin, the dashboard and the app show: null while it runs
        public static Dictionary<string, object> Json(StoreInfo s)
        {
            if (!On(s)) return null;
            return new Dictionary<string, object> { { "by", s.PausedBy ?? "admin" }, { "at", s.PausedAt.HasValue ? s.PausedAt.Value.ToString("o") : "" }, { "why", s.PauseWhy ?? "" },
                { "canResume", s.PausedBy == "owner" } };
        }

        public static Dictionary<string, object> Json(IDataRecord r)
        {
            string st = Col(r, "Status") as string;
            if (st == null || st == "active") return null;
            var by = Col(r, "PausedBy") as string; var at = StoreApp.When(r, "PausedAt");
            return new Dictionary<string, object> { { "by", by ?? "admin" }, { "at", at.HasValue ? at.Value.ToString("o") : "" }, { "why", Col(r, "PauseWhy") as string ?? "" } };
        }

        static object Col(IDataRecord r, string name) { try { var v = r[name]; return v == DBNull.Value ? null : v; } catch (IndexOutOfRangeException) { return null; } }

        public class Refused : Exception { public string Code; public Refused(string code, string msg) : base(msg) { Code = code; } }

        // on = stop / start again; by = "admin" or "owner". Returns the main store as it is now.
        public static StoreInfo Set(SqlConnection c, StoreInfo s, bool on, string by, string why)
        {
            if (s == null) throw new Refused("not_found", "المتجر مش موجود.");
            var main = ShopBrands.Main(c, s) ?? s;
            if (main.IsAdmin || main.Slug == SiteBot.Slug) throw new Refused("protected", "الحساب ده تبع Sellybot نفسها ومايتوقفش.");
            why = (why ?? "").Trim(); if (why.Length > 300) why = why.Substring(0, 300);
            if (on)
            {
                if (On(main)) return main;   // stopped already: the first stop (and who did it) stays
                Exec(c, "UPDATE dbo.Stores SET Status='suspended', PausedAt=SYSUTCDATETIME(), PausedBy=@by, PauseWhy=@w WHERE Id IN " + Group,
                    "@m", main.Id, "@by", by, "@w", why.Length > 0 ? (object)why : DBNull.Value);
                if (by == "owner") Tell(c, main, "صاحب المتجر وقّف حسابه مؤقتًا (البوت والمتجر وكل الرسايل اللي بتتبعت لوحدها).\n"
                    + "المتجر: " + main.Name + " (" + main.Slug + ") · " + main.OwnerEmail + (string.IsNullOrEmpty(main.OwnerPhone) ? "" : " · " + main.OwnerPhone) + "\n"
                    + "السبب: " + (why.Length > 0 ? why : "ماقالش سبب") + "\nهو يقدر يرجّعه بنفسه في أي وقت.");
            }
            else
            {
                if (!On(main)) return main;
                if (by == "owner" && main.PausedBy != "owner") throw new Refused("admin_paused", "الإيقاف ده من إدارة Sellybot، فالرجوع بيبقى منهم. كلّمهم على الدعم أو واتساب 01041775955.");
                Exec(c, "UPDATE dbo.Stores SET Status='active', PausedAt=NULL, PausedBy=NULL, PauseWhy=NULL WHERE Id IN " + Group, "@m", main.Id);
                if (by == "owner") Tell(c, main, "صاحب المتجر رجّع حسابه يشتغل تاني.\nالمتجر: " + main.Name + " (" + main.Slug + ")");
            }
            try
            {
                var slugs = new List<string>();
                using (var cmd = Db.Cmd(c, "SELECT Slug FROM dbo.Stores WHERE Id=@m OR ParentId=@m", "@m", main.Id))
                using (var r = cmd.ExecuteReader()) while (r.Read()) slugs.Add((string)r[0]);
                foreach (var sl in slugs) ChatLook.Forget(sl);   // the chat bubble on the store's own site shows it at once
            }
            catch (Exception ex) { Log.Error(ex); }
            return Db.StoreById(c, main.Id);
        }

        // the admin hears of an owner's stop in «الدعم الفني», on one ticket per store
        static void Tell(SqlConnection c, StoreInfo main, string body)
        {
            try
            {
                object open; int t;
                using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.Tickets WHERE StoreId=@s AND Subject=@sub AND Status IN ('open','answered') ORDER BY Id DESC", "@s", main.Id, "@sub", Ticket)) open = cmd.ExecuteScalar();
                if (open is int) { t = (int)open; Exec(c, "UPDATE dbo.Tickets SET Status='open', UpdatedAt=SYSUTCDATETIME() WHERE Id=@t", "@t", t); }
                else using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Tickets(StoreId, Subject, Category) OUTPUT INSERTED.Id VALUES (@s, @sub, 'other')", "@s", main.Id, "@sub", Ticket)) t = (int)cmd.ExecuteScalar();
                Exec(c, "INSERT INTO dbo.TicketMessages(TicketId, FromAdmin, Body) VALUES (@t, 0, @b)", "@t", t, "@b", body);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        static void Exec(SqlConnection c, string sql, params object[] ps) { using (var cmd = Db.Cmd(c, sql, ps)) cmd.ExecuteNonQuery(); }

        // api/app.ashx?action=pause {on, why}: the owner's own button (dashboard + app)
        public static void Owner(SqlConnection c, StoreInfo s, Dictionary<string, object> b, HttpResponse res)
        {
            if (!Web.Allow("pause:" + s.Id, 10, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "محاولات كتير. استنى شوية وجرّب تاني."); return; }
            bool on = b.ContainsKey("on") && b["on"] is bool && (bool)b["on"];
            try
            {
                var m = Set(c, s, on, "owner", Web.Str(b, "why", 300));
                Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "paused", Json(m) },
                    { "message", on ? "حسابك وقف مؤقتًا ⏸️ البوت مش هيرد ومتجرك مقفول لحد ما ترجّعه." : "حسابك رجع يشتغل ✅" } });
            }
            catch (Refused ex) { Web.Error(res, 400, ex.Code, ex.Message); }
        }

        // the store's box in admin «المتاجر»: action=store-pause {id, on, why}
        public static void Admin(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var id = Web.Int(b, "id"); var s = id.HasValue ? Db.StoreById(c, id.Value) : null;
            bool on = b.ContainsKey("on") && b["on"] is bool && (bool)b["on"];
            try { var m = Set(c, s, on, "admin", Web.Str(b, "why", 300)); Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "paused", Json(m) } }); }
            catch (Refused ex) { Web.Error(res, ex.Code == "not_found" ? 404 : 400, ex.Code, ex.Message); }
        }

        // the ticked stores together (admin «المتاجر»): action=stores-pause {ids, on, why}. One that can't be stopped is named, the rest go on.
        public static void AdminMany(SqlConnection c, Dictionary<string, object> b, HttpResponse res)
        {
            var ids = StoreWipe.Ids(b).Distinct().Take(500).ToList();
            if (ids.Count == 0) { Web.Error(res, 400, "bad_request", "علّم على متجر واحد على الأقل."); return; }
            bool on = b.ContainsKey("on") && b["on"] is bool && (bool)b["on"]; var why = Web.Str(b, "why", 300);
            int done = 0; var failed = new List<Dictionary<string, object>>();
            foreach (var id in ids)
            {
                var s = Db.StoreById(c, id); if (s == null) continue;
                try { Set(c, s, on, "admin", why); done++; }
                catch (Refused ex) { failed.Add(new Dictionary<string, object> { { "name", s.Name }, { "why", ex.Message } }); }
                catch (Exception ex) { Log.Error(ex); failed.Add(new Dictionary<string, object> { { "name", s.Name }, { "why", "حصلت مشكلة، جرّب تاني." } }); }
            }
            Web.Json(res, 200, new Dictionary<string, object> { { "ok", true }, { "done", done }, { "failed", failed } });
        }

        // what سيلّي reads in my_store_now and says before my_account_pause
        public const string Effects = "البوت مش هيرد على زباينه في الواتساب والماسنجر والإنستجرام والتليجرام وشات الموقع، ومتجره على «متجري» يتقفل للزباين، "
            + "وكل الرسايل اللي بتتبعت لوحدها تقف (العروض وتأكيد الأوردرات والسلة المتروكة والمتابعة والشحن والتقارير). مفيش حاجة بتتمسح، "
            + "وأيام باقته بتفضل ماشية زي ما هي (الإيقاف مش بيمدّها).";
    }
}
