// «📜 سجل الفك» (the user, 2026-12-04: «عايز لما اعمل فك للواتس لاي رقم يتبعتله رساله اوتوماتيك انه خلص الفتره المجانيه، وعايز
// يبقى فيه history اقدر اعرف مين اللي كان مشترك في الواتس و اتعمله فك»).
// Every number the admin takes off a store in «سيرفر الواتساب» («فك», WhatsAppAdminHandler "unassign") is written down in
// dbo.WaUnlinks with what the store had then:
//   running  a paid month, or a plan with WhatsApp, still on
//   paid     a paid month, or a plan with WhatsApp, that ended
//   free     the free days, ended or not, or nothing at all (the number was only given to try)
// The owner hears of it on WhatsApp from Sellybot's own number, the way MerchantReach does it: to Stores.OwnerPhone, skipped after
// «وقف»; with no owner phone, to the number that was taken off. The store's own number never sends it: that's the number going.
// The app's bell gets the same text. The admin sees the message before pressing, and can take the number off without it.
//   Preview   what will go and to whom (the dialog before «فك»)
//   Record    the rows, then the messages in the background (MsgState: sending → sent | failed; off = the admin chose no message)
//   History   the «📜 سجل الفك» tab: 10 a page, newest first, by kind, search by store / link / number; has it WhatsApp again now
//   Resend    a message that failed, once more
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class WaUnlinks
    {
        public const int PerPage = 10;
        const string Dash = "https://sellybot.online/dashboard.html";

        public class Holder { public StoreInfo Store; public string Number; public bool Extra; }

        // who holds this number now: the store whose main number it is (on our server, not its own Wapilot account), or whose extra one (WaLines)
        public static List<Holder> Holders(SqlConnection c, string instance)
        {
            var ids = new List<Tuple<int, string, bool>>();
            using (var cmd = Db.Cmd(c, @"SELECT Id, WaNumber, CAST(0 AS BIT) FROM dbo.Stores WHERE WaInstance=@i AND WaToken IS NULL
                UNION ALL SELECT StoreId, Number, CAST(1 AS BIT) FROM dbo.WaLines WHERE Instance=@i", "@i", instance ?? ""))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(Tuple.Create((int)r[0], r[1] as string, (bool)r[2]));
            var list = new List<Holder>();
            foreach (var x in ids)
            {
                var s = Db.StoreById(c, x.Item1);
                if (s != null) list.Add(new Holder { Store = s, Number = WaChat.Digits(x.Item2), Extra = x.Item3 });
            }
            return list;
        }

        public static string KindOf(StoreInfo s)
        {
            if ((s.WaUntil.HasValue && s.WaUntil.Value > DateTime.UtcNow) || Billing.WaInPlan(s)) return "running";
            if (s.WaUntil.HasValue || (Billing.PlanHasWa(s.PlanId) && s.PlanEndsAt.HasValue)) return "paid";
            return "free";
        }

        // an Egyptian number the way people write it (01xxxxxxxxx), others with their +
        static string Local(string digits)
        {
            if (string.IsNullOrEmpty(digits)) return "";
            return digits.Length == 12 && digits.StartsWith("201") ? "0" + digits.Substring(2) : "+" + digits;
        }

        // the assistant's history shows these system messages as what they are, so it doesn't take them for its own words
        public static string Mark(string body)
        {
            if (body != null && body.Contains("فكّينا رقم الواتساب") && body.Contains(Dash)) return "[إشعار آلي من النظام عن رقم واتساب متجر التاجر]\n" + body;
            return body;
        }

        public static string Text(SqlConnection c, StoreInfo s, string number, string kind)
        {
            string num = string.IsNullOrEmpty(number) ? "" : " " + Local(number);
            string back = WaAccount.SoldAlone(c)
                ? "عشان المساعد يرجع يرد هناك: فعّل " + WaAccount.ServiceName + " (" + WaAccount.ServicePrice(c).ToString("0.##") + " ج في الشهر) من «💎 باقتي»، وبعد ما نتأكد من الدفع اربط الرقم تاني من «🔗 ربط بحساباتك» ← «واتساب»."
                : "الواتساب جوه كل باقات Sellybot: اشترك في باقة من «💎 باقتي»، وبعد ما نتأكد من الدفع اربط الرقم تاني من «🔗 ربط بحساباتك» ← «واتساب».";
            if (kind == "running")
                return "📵 *فكّينا رقم الواتساب" + num + " من متجرك «" + s.Name + "»*\n" +
                       "المساعد مش هيرد على زباينك على الرقم ده لحد ما يتربط تاني. لو ده مش مقصود، رد علينا هنا.\n" + Dash + "#wa";
            return (kind == "paid" ? "🔒 *اشتراك الواتساب في متجرك «" + s.Name + "» خلص*\n" : "🔒 *الفترة المجانية للواتساب في متجرك «" + s.Name + "» خلصت*\n") +
                   "فكّينا رقم الواتساب" + num + " من Sellybot، فالمساعد وقف يرد على زباينك على الواتساب. كل داتا متجرك ومحادثاتك محفوظة زي ما هي.\n" +
                   back + "\n" + Dash + "#plan";
        }

        // where the message goes (the owner's own number, or the number taken off when there's none), or null and why it can't go
        public static string Target(SqlConnection c, StoreInfo s, string number, out string why)
        {
            why = null;
            if (s.IsAdmin || s.Slug == SiteBot.Slug) { why = "ده متجر الإدارة"; return null; }
            var site = Db.StoreBySlug(c, SiteBot.Slug);
            if (site == null) { why = "متجر Sellybot نفسه مش موجود"; return null; }
            var cant = WaNotify.CantSend(c, site);
            if (cant != null) { why = "رقم واتساب Sellybot: " + cant; return null; }
            var phone = Offers.Norm(s.OwnerPhone) ?? Offers.Norm(number);
            if (phone == null) { why = "مفيش رقم واتساب لصاحب المتجر"; return null; }
            if (WaOptOut.Has(c, site.Id, phone)) { why = "صاحب المتجر بعت «وقف» لرقم Sellybot"; return null; }
            return phone;
        }

        // the dialog before «فك»: whose number, what will be said, and to whom (or why nothing can go)
        public static Dictionary<string, object> Preview(SqlConnection c, string instance)
        {
            var h = Holders(c, instance);
            if (h.Count == 0) return new Dictionary<string, object> { { "store", "" } };
            var x = h[0]; var kind = KindOf(x.Store); string why; var to = Target(c, x.Store, x.Number, out why);
            return new Dictionary<string, object> { { "store", x.Store.Name }, { "kind", kind }, { "number", x.Number ?? "" }, { "extra", x.Extra },
                { "to", to ?? "" }, { "why", why }, { "text", Text(c, x.Store, x.Number, kind) } };
        }

        // After the number left the store (and maybe the server): a row for each store that had it, and its owner's message unless tell
        // is false. Returns what happens to each message, for the admin's toast.
        public static List<Dictionary<string, object>> Record(SqlConnection c, List<Holder> holders, string instance, bool deleted, int? adminId, bool tell)
        {
            var told = new List<Dictionary<string, object>>();
            foreach (var h in holders)
            {
                var s = h.Store; var kind = KindOf(s); string why = null;
                string to = tell ? Target(c, s, h.Number, out why) : null;
                string state = !tell ? "off" : to == null ? "failed" : "sending", text = Text(c, s, h.Number, kind);
                int id;
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.WaUnlinks(StoreId, StoreName, Slug, Instance, Number, Extra, Kind, WaUntil, FreeUntil, ServiceUntil, Deleted, AdminId, MsgTo, MsgState, MsgNote, MsgText)
                        OUTPUT INSERTED.Id VALUES (@s, @n, @slug, @i, @num, @x, @k, @wu, @fu, @su, @d, @a, @to, @st, @note, @text)",
                    "@s", s.Id, "@n", Cut(s.Name, 200) ?? "", "@slug", (object)s.Slug ?? DBNull.Value, "@i", Cut(instance, 150) ?? "", "@num", (object)h.Number ?? DBNull.Value,
                    "@x", h.Extra, "@k", kind, "@wu", (object)s.WaUntil ?? DBNull.Value, "@fu", (object)s.WaFreeUntil ?? DBNull.Value,
                    "@su", (object)WaAccount.Until(s) ?? DBNull.Value, "@d", deleted, "@a", (object)adminId ?? DBNull.Value,
                    "@to", (object)to ?? DBNull.Value, "@st", state, "@note", (object)Cut(why, 300) ?? DBNull.Value, "@text", text))
                    id = (int)cmd.ExecuteScalar();
                if (tell)
                {
                    // the app's bell (and the phone) the same moment, whatever WhatsApp does
                    try { StoreEvents.FromWa(c, s.Id, "plan", text, kind == "running" ? "/m/wa" : "/m/plan", "sb-unlink-" + id); } catch (Exception ex) { Log.Error(ex); }
                    if (state == "sending") Queue(id, (adminId == null ? "sb-unlink-auto-" : "sb-unlink-") + id);   // by itself: in the number's line (SellyPace.cs)
                }
                told.Add(new Dictionary<string, object> { { "store", s.Name }, { "state", state }, { "why", why }, { "to", to } });
            }
            return told;
        }

        static void Queue(int id, string idem)
        {
            try { HostingEnvironment.QueueBackgroundWorkItem(ct => Send(id, idem)); }
            catch (InvalidOperationException) { }   // outside a hosted request: it stays «sending», and «ابعتها تاني» can send it
        }

        static async Task Send(int id, string idem)
        {
            string why;
            try
            {
                using (var c = Db.Open())
                {
                    string to = null, text = null;
                    using (var cmd = Db.Cmd(c, "SELECT MsgTo, MsgText FROM dbo.WaUnlinks WHERE Id=@id", "@id", id))
                    using (var r = cmd.ExecuteReader()) if (r.Read()) { to = r[0] as string; text = r[1] as string; }
                    if (string.IsNullOrEmpty(to) || string.IsNullOrEmpty(text)) return;
                    var site = Db.StoreBySlug(c, SiteBot.Slug);
                    why = site == null ? "متجر Sellybot نفسه مش موجود" : await WaNotify.ToCustomer(c, site, to, text, idem);
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.WaUnlinks SET MsgState=@st, MsgNote=@n, MsgAt=SYSUTCDATETIME() WHERE Id=@id",
                        "@st", why == null ? "sent" : "failed", "@n", (object)Cut(why, 300) ?? DBNull.Value, "@id", id)) cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex);
                try { using (var c = Db.Open()) using (var cmd = Db.Cmd(c, "UPDATE dbo.WaUnlinks SET MsgState='failed', MsgNote=N'حصلت مشكلة وإحنا بنبعتها', MsgAt=SYSUTCDATETIME() WHERE Id=@id", "@id", id)) cmd.ExecuteNonQuery(); }
                catch (Exception ex2) { Log.Error(ex2); }
            }
        }

        // «ابعتها تاني»: the same text, to the owner's number as it is now. null = on its way, otherwise why not
        public static string Resend(SqlConnection c, int id)
        {
            int storeId = 0; string number = null, state = null;
            using (var cmd = Db.Cmd(c, "SELECT StoreId, Number, MsgState FROM dbo.WaUnlinks WHERE Id=@id", "@id", id))
            using (var r = cmd.ExecuteReader()) { if (!r.Read()) return "الصف ده مش موجود"; storeId = (int)r[0]; number = r[1] as string; state = r[2] as string; }
            if (state == "sent" || state == "sending") return "الرسالة دي اتبعتت خلاص";
            var s = Db.StoreById(c, storeId); if (s == null) return "المتجر ده اتمسح";
            string why; var to = Target(c, s, number, out why);
            if (to == null)
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.WaUnlinks SET MsgState='failed', MsgNote=@n WHERE Id=@id", "@n", Cut(why, 300), "@id", id)) cmd.ExecuteNonQuery();
                return why;
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.WaUnlinks SET MsgTo=@to, MsgState='sending', MsgNote=NULL WHERE Id=@id", "@to", to, "@id", id)) cmd.ExecuteNonQuery();
            Queue(id, "sb-unlink-" + id + "-" + DateTime.UtcNow.Ticks);
            return null;
        }

        // «📜 سجل الفك»: k = all | paid (it had a paid month or plan: «كان مشترك») | free; q = a store's name or link, or a number
        public static Dictionary<string, object> History(SqlConnection c, int page, string kind, string q)
        {
            q = (q ?? "").Trim(); if (q.Length > 80) q = q.Substring(0, 80);
            kind = kind == "paid" || kind == "free" ? kind : "all";
            string like = "%" + q.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
            string digits = Offers.Norm(q), dlike = digits == null ? null : "%" + digits + "%";
            const string where = @" WHERE (@k = 'all' OR (@k = 'paid' AND u.Kind IN ('paid','running')) OR (@k = 'free' AND u.Kind = 'free'))
                AND (@q = '' OR u.StoreName LIKE @l OR u.Slug LIKE @l OR u.Number LIKE @l OR u.Instance LIKE @l OR (@dl IS NOT NULL AND (u.Number LIKE @dl OR u.MsgTo LIKE @dl)))";
            Func<string, object[]> args = sql => new object[] { "@k", kind, "@q", q, "@l", like, "@dl", (object)dlike ?? DBNull.Value };
            int total = 0, back = 0, paidAfter = 0, all = 0, paid = 0, free = 0;
            using (var cmd = Db.Cmd(c, @"SELECT COUNT(*), SUM(CASE WHEN s.WaInstance IS NOT NULL THEN 1 ELSE 0 END), SUM(CASE WHEN s.WaUntil > u.At AND (u.WaUntil IS NULL OR s.WaUntil > DATEADD(MINUTE, 1, u.WaUntil)) THEN 1 ELSE 0 END)
                FROM dbo.WaUnlinks u LEFT JOIN dbo.Stores s ON s.Id = u.StoreId" + where, args(null)))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { total = (int)r[0]; back = r[1] is int ? (int)r[1] : 0; paidAfter = r[2] is int ? (int)r[2] : 0; }
            // the kinds' counts for the filter's buttons (the search applies, the kind doesn't)
            using (var cmd = Db.Cmd(c, @"SELECT COUNT(*), SUM(CASE WHEN u.Kind IN ('paid','running') THEN 1 ELSE 0 END), SUM(CASE WHEN u.Kind = 'free' THEN 1 ELSE 0 END)
                FROM dbo.WaUnlinks u" + where.Replace("(@k = 'all' OR (@k = 'paid' AND u.Kind IN ('paid','running')) OR (@k = 'free' AND u.Kind = 'free'))", "1=1"), args(null)))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { all = (int)r[0]; paid = r[1] is int ? (int)r[1] : 0; free = r[2] is int ? (int)r[2] : 0; }
            int pages = Math.Max(1, (total + PerPage - 1) / PerPage);
            page = Math.Max(1, Math.Min(page, pages));
            var rows = new List<Dictionary<string, object>>();
            var a = new List<object>(args(null)) { "@o", (page - 1) * PerPage, "@n", PerPage };
            using (var cmd = Db.Cmd(c, @"SELECT u.Id, u.StoreId, u.StoreName, u.Slug, u.Instance, u.Number, u.Extra, u.Kind, u.WaUntil, u.FreeUntil, u.ServiceUntil, u.Deleted, u.AdminId,
                    ad.Username, u.MsgTo, u.MsgState, u.MsgNote, u.MsgText, u.At, u.MsgAt, s.WaInstance, s.WaNumber, s.WaUntil AS NowUntil, s.Name AS NowName
                FROM dbo.WaUnlinks u LEFT JOIN dbo.Admins ad ON ad.Id = u.AdminId LEFT JOIN dbo.Stores s ON s.Id = u.StoreId" + where +
                " ORDER BY u.Id DESC OFFSET @o ROWS FETCH NEXT @n ROWS ONLY", a.ToArray()))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var nowUntil = Utc(r["NowUntil"]); var at = Utc(r["At"]).Value; var wasUntil = Utc(r["WaUntil"]);
                    rows.Add(new Dictionary<string, object> {
                        { "id", (int)r["Id"] }, { "storeId", (int)r["StoreId"] }, { "store", (string)r["StoreName"] }, { "slug", r["Slug"] as string ?? "" },
                        { "nowName", r["NowName"] as string ?? "" }, { "instance", (string)r["Instance"] }, { "number", r["Number"] as string ?? "" }, { "extra", (bool)r["Extra"] },
                        { "kind", (string)r["Kind"] }, { "waUntil", Iso(r["WaUntil"]) }, { "freeUntil", Iso(r["FreeUntil"]) }, { "until", Iso(r["ServiceUntil"]) },
                        { "deleted", (bool)r["Deleted"] }, { "by", r["Username"] as string ?? (r["AdminId"] is DBNull ? "تلقائي" : "") },   // no admin: the free days ended (WaAccount.FreeEnd)
                        { "msg", new Dictionary<string, object> { { "to", r["MsgTo"] as string ?? "" }, { "state", r["MsgState"] as string ?? "" }, { "note", r["MsgNote"] as string ?? "" },
                            { "text", r["MsgText"] as string ?? "" }, { "at", Iso(r["MsgAt"]) } } },
                        { "at", at.ToString("o") },
                        // now: linked again (the store has a number on it), and paid for WhatsApp after it was taken off (its WhatsApp now runs
                        // past what it had then: a store still paid for when it was taken off hasn't «اشترك بعدها» until it renews;
                        // a minute's margin: the saved date loses its fractions of a second, a renewal adds days)
                        { "back", r["WaInstance"] != DBNull.Value }, { "backNumber", r["WaNumber"] as string ?? "" },
                        { "paidAfter", nowUntil.HasValue && nowUntil.Value > at && (!wasUntil.HasValue || nowUntil.Value > wasUntil.Value.AddMinutes(1)) }, { "nowUntil", nowUntil.HasValue ? nowUntil.Value.ToString("o") : "" } });
                }
            return new Dictionary<string, object> { { "rows", rows }, { "total", total }, { "page", page }, { "pages", pages }, { "perPage", PerPage },
                { "back", back }, { "paidAfter", paidAfter }, { "counts", new Dictionary<string, object> { { "all", all }, { "paid", paid }, { "free", free } } } };
        }

        static DateTime? Utc(object o) { return o == null || o == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)o, DateTimeKind.Utc); }
        static string Iso(object o) { var d = Utc(o); return d.HasValue ? d.Value.ToString("o") : ""; }
        static string Cut(string s, int n) { s = (s ?? "").Trim(); return s.Length == 0 ? null : (s.Length > n ? s.Substring(0, n) : s); }
    }
}
