// «زباين محتاجينك» (the user, 2026-12-22): one page with every customer the assistant handed to the store (dbo.Handoffs: call_owner in
// Handoff.cs, a late order in OrderDelay.cs, a broken piece in Serials.cs, no words in EmptyReply.cs), newest first, 10 a page.
// - One customer handed over several times = one row (the latest), with how many times. A customer = the same chat (channel + number
//   of the store + chat), or on the site chat the same phone number.
// - «مستنيين» = nobody dealt with it yet. It's done (Handoffs.DoneAt / DoneBy / DoneHow) when:
//     · the owner presses «✓ خلصت» here or in the app (DoneHow "button"),
//     · someone from the store answers that customer by hand in that chat after the handoff: from «محادثاتي» or from the phone / the Page
//       (Inbox.Touch sees a message whose MsgId starts with "owner:", the same signal that clears InboxChats.NeedsHuman) ("reply"),
//     · the chat is closed («✓ خلصت») in «محادثاتي» ("chat"),
//     · the handoff was older than 3 days when this page came (Db.cs, "old").
//   The site chat keeps no thread, so a site-chat handoff is done only by the button (or an answer on WhatsApp to the same number).
// - The owner only (Me.Require): the employees of «محادثاتي» see the chats themselves (NeedsHuman) in inbox.html.
// - The badge = the customers still waiting (me.needs, app.ashx badges "needs").
// api/needs.ashx: GET ?page=&f=waiting|done|all&q=&focus=<handoff id> · POST ?action=done|open {id}
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;

namespace RiwaqChat
{
    public static class Needs
    {
        public const string Hash = "needs", Link = "https://sellybot.online/dashboard.html#" + Hash;
        const int Per = 10;

        // which customer a handoff belongs to (the same SQL everywhere below)
        const string Key = "CASE WHEN h.Channel='web' AND h.Phone IS NOT NULL THEN 'p:'+h.Phone ELSE h.Channel+':'+CAST(ISNULL(h.Line,0) AS VARCHAR(10))+':'+ISNULL(h.ChatKey,'') END";
        const string ChanSql = "CASE WHEN h.Channel='wa' THEN 'wa'+CAST(ISNULL(h.Line,0) AS VARCHAR(10)) ELSE h.Channel END";

        // how many customers are still waiting (the badge)
        public static int Waiting(SqlConnection c, int storeId)
        {
            try
            {
                using (var cmd = Db.Cmd(c, "SELECT COUNT(DISTINCT " + Key + ") FROM dbo.Handoffs h WHERE h.StoreId=@s AND h.DoneAt IS NULL", "@s", storeId))
                    return Convert.ToInt32(cmd.ExecuteScalar());
            }
            catch (Exception ex) { Log.Error(ex); return 0; }
        }

        // ---------- done by itself ----------
        // Someone from the store wrote to this chat by hand (Inbox.Touch, a message "owner:…"): its handoffs before now are done.
        // On WhatsApp the same number counts too (a hidden-number chat answered under the real number, a site-chat customer answered on WhatsApp).
        public static void Answered(SqlConnection c, int storeId, string chan, string chat, string msgId)
        {
            try
            {
                string by = "انت";
                var m = Regex.Match(msgId ?? "", @"^owner:in-(\d+)-");
                if (m.Success && m.Groups[1].Value != "0")
                {
                    int sid = int.Parse(m.Groups[1].Value);
                    string n; if (Inbox.Names(c, storeId).TryGetValue(sid, out n) && !string.IsNullOrWhiteSpace(n)) by = n;
                }
                Done(c, storeId, chan, chat, by, "reply");
            }
            catch (Exception ex) { Log.Error(ex); }   // never in the way of the message itself
        }

        // the chat was closed in «محادثاتي»
        public static void ChatClosed(SqlConnection c, int storeId, string chan, string chat, string by)
        {
            try { Done(c, storeId, chan, chat, by, "chat"); }
            catch (Exception ex) { Log.Error(ex); }
        }

        static void Done(SqlConnection c, int storeId, string chan, string chat, string by, string how)
        {
            int line; bool wa = Inbox.IsWa(chan, out line);
            string digits = wa ? WaChat.Digits(chat) : null;
            if (wa && digits == null) digits = WhatsAppBot.KnownPhone(storeId, line, chat);
            string ch = wa ? "wa" : chan;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.Handoffs SET DoneAt=SYSUTCDATETIME(), DoneBy=@by, DoneHow=@how
WHERE StoreId=@s AND DoneAt IS NULL AND CreatedAt <= SYSUTCDATETIME() AND (
  (Channel=@ch AND ChatKey=@c AND (@wa=0 OR ISNULL(Line,0)=@l))
  OR (@d IS NOT NULL AND Phone=@d AND Channel IN ('wa','web')))",
                "@s", storeId, "@ch", ch, "@c", chat.Length > 100 ? chat.Substring(0, 100) : chat, "@wa", wa ? 1 : 0, "@l", line, "@d", (object)digits ?? DBNull.Value,
                "@by", Cut(by, 60), "@how", how))
                cmd.ExecuteNonQuery();
        }

        // ---------- the page ----------
        public class Row
        {
            public long Id; public string Channel, ChatKey, Phone, Reason, Status, Note, ToName, DoneBy, DoneHow, IName, IProfile; public int? Line;
            public DateTime At, First; public DateTime? DoneAt; public int Times;
        }

        static Row Read(SqlDataReader r)
        {
            return new Row
            {
                Id = Convert.ToInt64(r["Id"]), Channel = r["Channel"] as string ?? "web", ChatKey = r["ChatKey"] as string ?? "", Phone = r["Phone"] as string,
                Reason = r["Reason"] as string ?? "", Status = r["Status"] as string ?? "pending", Note = r["Note"] as string, ToName = r["ToName"] as string,
                Line = r["Line"] as int?, At = (DateTime)r["CreatedAt"], First = (DateTime)r["FirstAt"], DoneAt = r["DoneAt"] as DateTime?, DoneBy = r["DoneBy"] as string,
                DoneHow = r["DoneHow"] as string, Times = Convert.ToInt32(r["Times"]), IName = r["IName"] as string, IProfile = r["IProfile"] as string
            };
        }

        // the latest handoff of each customer, with how many times and when the first was
        const string Groups = @"WITH x AS (
  SELECT h.*, " + Key + @" AS Gk, " + ChanSql + @" AS Chan FROM dbo.Handoffs h WHERE h.StoreId=@s
), g AS (
  SELECT x.*, ROW_NUMBER() OVER (PARTITION BY Gk ORDER BY Id DESC) AS Rn, COUNT(*) OVER (PARTITION BY Gk) AS Times, MIN(CreatedAt) OVER (PARTITION BY Gk) AS FirstAt FROM x
), y AS (
  SELECT g.*, ic.Name AS IName, ic.ProfileName AS IProfile FROM g LEFT JOIN dbo.InboxChats ic ON ic.StoreId=@s AND ic.Chan=g.Chan AND ic.ChatId=g.ChatKey WHERE g.Rn=1
)";

        static string Search(string q, out string digits)
        {
            digits = Regex.Replace(ShopifyAdmin.ToLatinDigits(q ?? ""), @"\D", "");
            if (digits.StartsWith("0")) digits = digits.Substring(1);
            if (string.IsNullOrWhiteSpace(q)) return "";
            var w = "(y.IName LIKE @q OR y.IProfile LIKE @q OR y.Reason LIKE @q OR EXISTS (SELECT 1 FROM dbo.CrmOrders o WHERE o.StoreId=@s AND o.Phone=y.Phone AND o.Customer LIKE @q)";
            if (digits.Length >= 3) w += " OR y.Phone LIKE @dq OR y.ChatKey LIKE @dq";
            return " AND " + w + ")";
        }

        public static Dictionary<string, object> Page(SqlConnection c, StoreInfo s, int page, string f, string q, long focus)
        {
            q = (q ?? "").Trim(); if (q.Length > 80) q = q.Substring(0, 80);
            if (f != "done" && f != "all") f = "waiting";
            string digits, sw = Search(q, out digits);
            object[] ps = { "@s", s.Id, "@q", AdminPage.Like(q), "@dq", "%" + digits + "%" };
            int waiting = 0, done = 0;
            using (var cmd = Db.Cmd(c, Groups + " SELECT ISNULL(SUM(CASE WHEN y.DoneAt IS NULL THEN 1 ELSE 0 END),0), ISNULL(SUM(CASE WHEN y.DoneAt IS NULL THEN 0 ELSE 1 END),0) FROM y WHERE 1=1" + sw, ps))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { waiting = r.GetInt32(0); done = r.GetInt32(1); }
            int total = f == "waiting" ? waiting : f == "done" ? done : waiting + done, pages = Math.Max(1, (total + Per - 1) / Per);
            page = Math.Min(Math.Max(1, page), pages);
            string fw = f == "waiting" ? " AND y.DoneAt IS NULL" : f == "done" ? " AND y.DoneAt IS NOT NULL" : "";
            var rows = new List<Row>();
            using (var cmd = Db.Cmd(c, Groups + " SELECT * FROM y WHERE 1=1" + fw + sw + " ORDER BY y.Id DESC OFFSET @o ROWS FETCH NEXT @n ROWS ONLY",
                ps.Concat(new object[] { "@o", (page - 1) * Per, "@n", Per }).ToArray()))
            using (var r = cmd.ExecuteReader()) while (r.Read()) rows.Add(Read(r));
            // the one a notification / a WhatsApp alert opened: its customer's row, wherever it is
            Row foc = null;
            if (focus > 0)
                using (var cmd = Db.Cmd(c, Groups + " SELECT TOP 1 y.* FROM y WHERE y.Gk = (SELECT " + Key + " FROM dbo.Handoffs h WHERE h.StoreId=@s AND h.Id=@f)", "@s", s.Id, "@f", focus))
                using (var r = cmd.ExecuteReader()) if (r.Read()) foc = Read(r);
            int every; using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Handoffs WHERE StoreId=@s", "@s", s.Id)) every = (int)cmd.ExecuteScalar();
            var lines = WaLines.All(c, s);
            var d = new Dictionary<string, object> {
                { "items", rows.Select(x => Json(c, s, x, lines)).ToList() }, { "focus", foc == null ? null : Json(c, s, foc, lines) },
                { "page", page }, { "pages", pages }, { "total", total }, { "per", Per }, { "f", f }, { "q", q }, { "every", every },
                { "counts", new Dictionary<string, object> { { "waiting", waiting }, { "done", done }, { "all", waiting + done } } },
                { "waiting", Waiting(c, s.Id) } };
            // the switch («الزبون محتاجك», Stores.HandoffOn) and what's missing for it to work
            string stop = GrowthHandler.Missing(c, s, Handoff.Feature);
            d["switch"] = new Dictionary<string, object> {
                { "on", s.HandoffOn }, { "works", Handoff.On(c, s) }, { "stop", stop == null ? null : stop.StartsWith("plan:") ? "plan" : stop },
                { "ownerPhone", !string.IsNullOrEmpty(s.OwnerPhone) }, { "team", Team.Members(c, s, lines).Count > 0 } };
            d["inbox"] = Inbox.On(c, s);
            d["wa"] = !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber);
            return d;
        }

        static Dictionary<string, object> Json(SqlConnection c, StoreInfo s, Row x, List<WaLine> lines)
        {
            bool wa = x.Channel == "wa";
            string reason = x.Reason, want = "";
            bool again = reason.StartsWith("⏰", StringComparison.Ordinal);
            if (again) { int k = reason.IndexOf(" — ", StringComparison.Ordinal); reason = k >= 0 ? reason.Substring(k + 3) : reason; }
            int cut = reason.IndexOf(" — ", StringComparison.Ordinal);
            if (cut >= 0) { want = reason.Substring(cut + 3); reason = reason.Substring(0, cut); }
            else { want = reason; reason = ""; }
            string phone = x.Phone ?? (wa ? WaChat.Digits(x.ChatKey) : null);
            string name = !string.IsNullOrWhiteSpace(x.IName) ? x.IName : !string.IsNullOrWhiteSpace(x.IProfile) ? x.IProfile : null;
            if (name == null && phone != null)
                using (var cmd = Db.Cmd(c, "SELECT TOP 1 Customer FROM dbo.CrmOrders WHERE StoreId=@s AND Phone=@p AND Customer IS NOT NULL AND Customer<>'' ORDER BY OrderedAt DESC", "@s", s.Id, "@p", phone))
                    name = cmd.ExecuteScalar() as string;
            string lineLabel = null;
            if (wa && lines.Count > 1) { int at = lines.FindIndex(l => l.Id == (x.Line ?? 0)); if (at >= 0) lineLabel = lines[at].Label(at); }
            return new Dictionary<string, object> {
                { "id", x.Id }, { "chan", x.Channel }, { "inbox", x.Channel == "web" ? null : wa ? Inbox.WaChan(x.Line ?? 0) : x.Channel }, { "chat", x.Channel == "web" ? null : x.ChatKey },
                { "line", lineLabel }, { "name", string.IsNullOrWhiteSpace(name) ? null : name.Trim() }, { "phone", phone }, { "hidden", phone == null },
                { "reason", reason }, { "want", want }, { "again", again }, { "times", x.Times },
                { "at", Iso(x.At) }, { "first", Iso(x.First) },
                { "status", x.Status }, { "note", Plain(x.Status, x.Note) }, { "to", x.ToName ?? "" },
                { "done", x.DoneAt.HasValue }, { "doneAt", x.DoneAt.HasValue ? Iso(x.DoneAt.Value) : null }, { "doneBy", x.DoneBy ?? "" }, { "doneHow", x.DoneHow ?? "" } };
        }

        // why the WhatsApp alert didn't reach, in plain words
        static string Plain(string status, string note)
        {
            if (status == "sent" || status == "pending") return "";
            note = (note ?? "").Trim();
            if (note.Length > 0 && Regex.IsMatch(note, @"\p{IsArabic}")) return note;
            return status == "noalert" ? "مفيش رقم ليك في الإعدادات، فالتنبيه ماوصلكش على الواتساب" : "التنبيه ماوصلش على الواتساب. اتأكد إن واتساب المتجر مربوط وشغال.";
        }

        static string Iso(DateTime t) { return DateTime.SpecifyKind(t, DateTimeKind.Utc).ToString("o"); }
        static string Cut(string s, int n) { return s == null ? null : (s.Length > n ? s.Substring(0, n) : s); }

        // «✓ خلصت» / «رجّعها مستنية» on one customer's row: every handoff of that customer
        static string Mark(SqlConnection c, StoreInfo s, long id, bool done)
        {
            string chan = null, chat = null;
            using (var cmd = Db.Cmd(c, "SELECT " + ChanSql + ", h.ChatKey, h.Channel FROM dbo.Handoffs h WHERE h.StoreId=@s AND h.Id=@id", "@s", s.Id, "@id", id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return "الزبون ده مش موجود.";
                if ((r[2] as string) != "web") { chan = r[0] as string; chat = r[1] as string; }
            }
            if (done)
            {
                using (var cmd = Db.Cmd(c, "UPDATE h SET DoneAt=SYSUTCDATETIME(), DoneBy=N'انت', DoneHow='button' FROM dbo.Handoffs h WHERE h.StoreId=@s AND h.DoneAt IS NULL AND " + Key + " = (SELECT " + Key + " FROM dbo.Handoffs h WHERE h.StoreId=@s AND h.Id=@id)", "@s", s.Id, "@id", id))
                    cmd.ExecuteNonQuery();
                // «محادثاتي»: the chat isn't waiting for someone any more
                if (chan != null)
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.InboxChats SET NeedsHuman=0 WHERE StoreId=@s AND Chan=@ch AND ChatId=@c", "@s", s.Id, "@ch", chan, "@c", chat)) cmd.ExecuteNonQuery();
            }
            else
                using (var cmd = Db.Cmd(c, @"UPDATE h SET DoneAt=NULL, DoneBy=NULL, DoneHow=NULL FROM dbo.Handoffs h WHERE h.StoreId=@s AND h.Id = (SELECT MAX(h.Id) FROM dbo.Handoffs h WHERE h.StoreId=@s AND " + Key + " = (SELECT " + Key + " FROM dbo.Handoffs h WHERE h.StoreId=@s AND h.Id=@id))", "@s", s.Id, "@id", id))
                    cmd.ExecuteNonQuery();
            return null;
        }

        public class Handler : IHttpHandler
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
                        int page; int.TryParse(req.QueryString["page"], out page);
                        long focus; long.TryParse(req.QueryString["focus"], out focus);
                        string f = req.QueryString["f"] ?? "waiting", q = req.QueryString["q"] ?? "";
                        if (req.HttpMethod == "GET")
                        {
                            if (req.QueryString["count"] == "1") { Web.Json(res, 200, new Dictionary<string, object> { { "waiting", Waiting(c, s.Id) } }); return; }
                            Web.Json(res, 200, Page(c, s, page, f, q, focus)); return;
                        }
                        if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                        if (!Web.Allow("needs:" + s.Id, 600, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "تعديلات كتير، استنى شوية."); return; }
                        string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
                        var b = Web.Body(req, 2000);
                        long id = 0; object iv; if (b.TryGetValue("id", out iv) && iv != null) long.TryParse(Convert.ToString(iv, System.Globalization.CultureInfo.InvariantCulture), out id);
                        if ((action == "done" || action == "open") && id > 0)
                        {
                            var err = Mark(c, s, id, action == "done");
                            if (err != null) { Web.Error(res, 404, "not_found", err); return; }
                            Web.Json(res, 200, Page(c, s, page, f, q, 0)); return;
                        }
                        Web.Error(res, 400, "bad_request");
                    }
                }
                catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "error", "حصلت مشكلة، جرّب تاني."); }
            }
        }
    }
}
