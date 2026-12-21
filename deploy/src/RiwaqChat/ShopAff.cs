// SellyStore «المسوّقين» (affiliates): people who market the store's products for a commission. The owner adds each marketer (name,
// mobile, a code), and the marketer shares the store with ?aff=<code> on any page. The page keeps the code for the store's days (core.js
// "ss-aff") and sends it with the order. The order gets a row in ShopAffSales: "pending" until it's delivered, "earned" then (worked out
// again from the order as it stands then: products after discounts, without shipping or fees, less what was refunded), "void" when it's
// cancelled or returned. The money stays between the owner and the marketer: the owner writes down what he paid (ShopAffPays), and the
// marketer sees it all on a private page, <store>/aff/<token>, with no customer's name or number. Off by default (settings.aff.on).
// Hooks: ShopOrders.Place (Take, inside its transaction), ShopOrders.SetStatus (OnStatus, inside its transaction), ShopOwner.SaveSettings
// (Clean), ShopFront (the page's BOOT, /_a/aff, /aff/<token>), ShopDesk (the owner's api/shop.ashx a=aff...), ShopBot (BotPrompt).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;

namespace RiwaqChat
{
    public static class ShopAff
    {
        public const int MaxAffs = 500;
        static Dictionary<string, object> Set(Shop sh) { return ShopJson.Sub(sh.Settings, "aff"); }
        public static bool On(Shop sh) { return sh != null && ShopJson.Bool(ShopJson.At(Set(sh), "on")); }
        static decimal Clamp(decimal v, decimal a, decimal b) { return Math.Max(a, Math.Min(b, v)); }
        static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }

        // kind: pct (of the products) / amt (a fixed amount an order); days: how long a visit from a link counts
        public static Dictionary<string, object> Clean(Dictionary<string, object> v)
        {
            string kind = ShopJson.Str(ShopJson.At(v, "kind")) == "amt" ? "amt" : "pct";
            return D("on", ShopJson.Bool(ShopJson.At(v, "on")), "kind", kind, "value", Clamp(Math.Round(ShopJson.Dec(ShopJson.At(v, "value"), kind == "pct" ? 10 : 50), 2), 0.5m, kind == "pct" ? 90 : 100000),
                "days", Math.Max(1, Math.Min(365, ShopJson.Int(ShopJson.At(v, "days"), 30))));
        }
        // the owner's settings arrive with the rest ("settings"): kept, or cleaned when sent (ShopOwner.SaveSettings)
        public static void CleanInto(Dictionary<string, object> x, Dictionary<string, object> old, Dictionary<string, object> set)
        {
            var now = ShopJson.At(x, "aff") as Dictionary<string, object>;
            if (now == null && !old.ContainsKey("aff")) return;
            var all = new Dictionary<string, object>(ShopJson.Sub(old, "aff")); if (now != null) foreach (var kv in now) all[kv.Key] = kv.Value;
            set["aff"] = Clean(all);
        }
        // what the store's page may know (BOOT.shop.aff): nothing when it's off
        public static object Public(Shop sh) { return On(sh) ? D("days", Clean(Set(sh))["days"]) : null; }

        public static string Code(string s) { return ShopRew.Code(s); }
        static string Rule(string kind, decimal value) { return kind == "amt" ? ShopOrders.Money(value) + " على كل أوردر" : value.ToString("0.##", CultureInfo.InvariantCulture) + "% من المنتجات"; }
        // the commission of an order: on the products after discounts (never the shipping or the fees), never more than them
        public static decimal Calc(string kind, decimal value, decimal bas)
        {
            if (bas <= 0) return 0;
            return kind == "amt" ? Math.Min(value, bas) : Math.Round(bas * value / 100m, 2, MidpointRounding.AwayFromZero);
        }
        static decimal BaseOf(ShopOrder o) { return Math.Max(0, o.Subtotal - o.Discount - o.Refund); }
        static string Link(Shop sh, string code) { return sh.Url + "/?aff=" + code; }
        static string PageLink(Shop sh, string token) { return sh.Url + "/aff/" + token; }
        static string NewToken() { var b = new byte[16]; using (var r = System.Security.Cryptography.RandomNumberGenerator.Create()) r.GetBytes(b); return string.Concat(b.Select(x => x.ToString("x2"))); }

        class Aff { public int Id; public string Code, Name, Phone, Kind, Token, Status, Note; public decimal? Value; public int Clicks; public DateTime At; }
        static Aff Read(SqlDataReader r) { return new Aff { Id = (int)r["Id"], Code = (string)r["Code"], Name = (string)r["Name"], Phone = (string)r["Phone"], Kind = r["Kind"] as string, Value = r["Value"] as decimal?, Token = (string)r["Token"], Status = (string)r["Status"], Note = r["Note"] as string, Clicks = (int)r["Clicks"], At = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc) }; }
        static Aff One(SqlConnection c, SqlTransaction tx, string where, params object[] a)
        {
            using (var cmd = ShopRew.Cmd(c, tx, "SELECT TOP 1 * FROM dbo.ShopAffs WHERE " + where, a)) using (var r = cmd.ExecuteReader()) return r.Read() ? Read(r) : null;
        }

        // ---------- placing the order: inside its transaction ----------
        public static void Take(SqlConnection c, SqlTransaction tx, Shop row, long orderId, int no, ShopOrderIn o, ShopQuote q, string phone)
        {
            if (o == null || string.IsNullOrEmpty(o.Aff) || o.Test || !On(row)) return;
            var code = Code(o.Aff); if (code.Length < 3) return;
            var a = One(c, tx, "StoreId=@s AND Code=@c", "@s", row.StoreId, "@c", code); if (a == null || a.Status != "active") return;
            string who = o.ByOwner ? "owner" : "customer";
            if (a.Phone.Length > 0 && a.Phone == phone) { ShopOrders.Log_(c, tx, row.StoreId, orderId, who, "جه من لينك المسوّق «" + a.Name + "» بس بنفس رقمه، فمالوش عمولة عليه"); return; }
            var s = Clean(Set(row)); string kind = a.Kind ?? (string)s["kind"]; decimal value = a.Value ?? (decimal)s["value"];
            decimal bas = Math.Max(0, q.Sub - q.Discount), amt = Calc(kind, value, bas);
            ShopRew.Exec(c, tx, "INSERT INTO dbo.ShopAffSales(StoreId, AffId, OrderId, OrderNo, Kind, Value, Base, Amount, How) VALUES(@s, @a, @o, @no, @k, @v, @b, @m, @h)",
                "@s", row.StoreId, "@a", a.Id, "@o", orderId, "@no", no, "@k", kind, "@v", value, "@b", bas, "@m", amt, "@h", o.ByOwner ? "hand" : "link");
            ShopOrders.Log_(c, tx, row.StoreId, orderId, who, "جه عن طريق المسوّق «" + a.Name + "» (" + a.Code + ")، وعمولته " + ShopOrders.Money(amt) + " بتتحسب لما الأوردر يتسلّم");
        }

        // ---------- an order's status changed: inside SetStatus's transaction ----------
        public static void OnStatus(SqlConnection c, SqlTransaction tx, ShopOrder o, string to)
        {
            if (!Shops.Ready || o == null) return;
            var row = new List<object[]>(); using (var cmd = ShopRew.Cmd(c, tx, "SELECT Id, Status, Kind, Value FROM dbo.ShopAffSales WITH (UPDLOCK, ROWLOCK) WHERE OrderId=@o AND StoreId=@s", "@o", o.Id, "@s", o.StoreId)) using (var r = cmd.ExecuteReader()) while (r.Read()) { var x = new object[4]; r.GetValues(x); row.Add(x); }
            if (row.Count == 0) return;
            int id = (int)row[0][0];
            if (to == "cancelled" || to == "returned" || (o.Items.Count == 0 && o.Total == 0)) { ShopRew.Exec(c, tx, "UPDATE dbo.ShopAffSales SET Status='void', EarnedAt=NULL WHERE Id=@i", "@i", id); return; }
            if (to == "delivered")
            {
                decimal bas = BaseOf(o), amt = Calc((string)row[0][2], (decimal)row[0][3], bas);
                ShopRew.Exec(c, tx, "UPDATE dbo.ShopAffSales SET Status='earned', EarnedAt=SYSUTCDATETIME(), Base=@b, Amount=@m WHERE Id=@i", "@b", bas, "@m", amt, "@i", id);
                ShopOrders.Log_(c, tx, o.StoreId, o.Id, "system", "عمولة المسوّق اتحسبت: " + ShopOrders.Money(amt));
                return;
            }
            if ((string)row[0][1] != "pending") ShopRew.Exec(c, tx, "UPDATE dbo.ShopAffSales SET Status='pending', EarnedAt=NULL WHERE Id=@i", "@i", id);
        }

        // money went back on a delivered order (a part returned, a card refund): its earned commission follows the new total
        public static void OnRefund(SqlConnection c, SqlTransaction tx, int storeId, long orderId)
        {
            if (!Shops.Ready) return;
            object[] a = null;
            using (var cmd = ShopRew.Cmd(c, tx, @"SELECT a.Id, a.Kind, a.Value, a.Amount, o.Subtotal, o.Discount, o.Refund FROM dbo.ShopAffSales a WITH (UPDLOCK, ROWLOCK) JOIN dbo.ShopOrders o ON o.Id=a.OrderId
                WHERE a.OrderId=@o AND a.StoreId=@s AND a.Status='earned'", "@o", orderId, "@s", storeId))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { a = new object[7]; r.GetValues(a); }
            if (a == null) return;
            decimal bas = Math.Max(0, (decimal)a[4] - (decimal)a[5] - (decimal)a[6]), amt = Calc((string)a[1], (decimal)a[2], bas), old = (decimal)a[3];
            if (amt == old) return;
            ShopRew.Exec(c, tx, "UPDATE dbo.ShopAffSales SET Base=@b, Amount=@m WHERE Id=@i", "@b", bas, "@m", amt, "@i", (int)a[0]);
            ShopOrders.Log_(c, tx, storeId, orderId, "system", "عمولة المسوّق اتعدّلت بعد الفلوس اللي رجعت: " + ShopOrders.Money(amt) + " بدل " + ShopOrders.Money(old));
        }

        // the orders' Excel file: each order's marketer and commission (orderId → name, amount, state)
        public static Dictionary<long, object[]> ForExcel(SqlConnection c, int storeId)
        {
            var d = new Dictionary<long, object[]>(); if (!Shops.Ready) return d;
            using (var cmd = Db.Cmd(c, @"SELECT a.OrderId, f.Name, f.Code, a.Status, a.Kind, a.Value, a.Amount, o.Subtotal, o.Discount, o.Refund FROM dbo.ShopAffSales a JOIN dbo.ShopAffs f ON f.Id=a.AffId
                LEFT JOIN dbo.ShopOrders o ON o.Id=a.OrderId WHERE a.StoreId=@s", "@s", storeId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    string st = (string)r[3]; decimal amt = (decimal)r[6];
                    if (st == "pending" && !(r[7] is DBNull)) amt = Calc((string)r[4], (decimal)r[5], Math.Max(0, (decimal)r[7] - (decimal)r[8] - (decimal)r[9]));
                    d[Convert.ToInt64(r[0])] = new object[] { (string)r[1] + " (" + (string)r[2] + ")", st == "void" ? 0m : amt, st == "earned" ? "اتحسبت" : st == "void" ? "اتشالت" : "مستنية التسليم" };
                }
            return d;
        }

        // ---------- what the owner and the marketer see ----------
        class Sum { public int Orders, Done, Wait, Void; public decimal Sales, Earned, Pending, Paid; public decimal Due { get { return Earned - Paid; } } }
        // pending rows: from the order as it stands now (an edited order), with the commission it was made with
        static Dictionary<int, Sum> Sums(SqlConnection c, int storeId, int affId = 0)
        {
            var d = new Dictionary<int, Sum>(); Func<int, Sum> of = k => { Sum x; if (!d.TryGetValue(k, out x)) d[k] = x = new Sum(); return x; };
            using (var cmd = Db.Cmd(c, @"SELECT a.AffId, a.Status, a.Kind, a.Value, a.Amount, o.Subtotal, o.Discount, o.Refund FROM dbo.ShopAffSales a LEFT JOIN dbo.ShopOrders o ON o.Id=a.OrderId
                WHERE a.StoreId=@s AND (@a=0 OR a.AffId=@a)", "@s", storeId, "@a", affId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var x = of((int)r[0]); string st = (string)r[1]; x.Orders++;
                    decimal bas = r[5] is decimal ? Math.Max(0, (decimal)r[5] - (decimal)r[6] - (decimal)r[7]) : 0;
                    if (st == "void") { x.Void++; continue; }
                    x.Sales += bas;
                    if (st == "earned") { x.Done++; x.Earned += (decimal)r[4]; }
                    else { x.Wait++; x.Pending += Calc((string)r[2], (decimal)r[3], bas); }
                }
            using (var cmd = Db.Cmd(c, "SELECT AffId, SUM(Amount) FROM dbo.ShopAffPays WHERE StoreId=@s AND (@a=0 OR AffId=@a) GROUP BY AffId", "@s", storeId, "@a", affId))
            using (var r = cmd.ExecuteReader()) while (r.Read()) of((int)r[0]).Paid += (decimal)r[1];
            return d;
        }
        static Dictionary<string, object> SumJson(Sum x) { x = x ?? new Sum(); return D("orders", x.Orders - x.Void, "done", x.Done, "wait", x.Wait, "void", x.Void, "sales", x.Sales, "earned", x.Earned, "pending", x.Pending, "paid", x.Paid, "due", x.Due); }
        static Dictionary<string, object> AffJson(Shop sh, Aff a, Sum x, Dictionary<string, object> set)
        {
            string kind = a.Kind ?? (string)set["kind"]; decimal value = a.Value ?? (decimal)set["value"];
            var d = D("id", a.Id, "code", a.Code, "name", a.Name, "phone", ShopOrders.Local(a.Phone) ?? "", "kind", a.Kind ?? "", "value", a.Value.HasValue ? (object)a.Value.Value : null, "rule", Rule(kind, value),
                "st", a.Status, "note", a.Note ?? "", "clicks", a.Clicks, "at", a.At.ToString("o"), "link", Link(sh, a.Code), "page", PageLink(sh, a.Token));
            foreach (var kv in SumJson(x)) d[kv.Key] = kv.Value;
            return d;
        }

        public static Dictionary<string, object> Owner(SqlConnection c, Shop sh)
        {
            var set = Clean(Set(sh)); var sums = Sums(c, sh.StoreId); var list = new List<object>(); var all = new Sum(); int clicks = 0;
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.ShopAffs WHERE StoreId=@s ORDER BY CASE WHEN Status='active' THEN 0 ELSE 1 END, Id DESC", "@s", sh.StoreId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var a = Read(r); Sum x; sums.TryGetValue(a.Id, out x); list.Add(AffJson(sh, a, x, set)); clicks += a.Clicks;
                    if (x != null) { all.Orders += x.Orders; all.Void += x.Void; all.Done += x.Done; all.Wait += x.Wait; all.Sales += x.Sales; all.Earned += x.Earned; all.Pending += x.Pending; all.Paid += x.Paid; }
                }
            var t = SumJson(all); t["affs"] = list.Count; t["clicks"] = clicks;
            return D("set", set, "url", sh.Url, "sum", t, "list", list, "max", MaxAffs);
        }
        static readonly Dictionary<string, string> St = new Dictionary<string, string> { { "pending", "مستني يتسلّم" }, { "earned", "اتسلّم، العمولة اتحسبت" }, { "void", "اتلغى أو رجع" } };
        static List<object> Sales(SqlConnection c, Shop sh, int affId, bool owner)
        {
            var list = new List<object>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP 500 a.OrderId, a.OrderNo, a.Status, a.Kind, a.Value, a.Amount, a.How, a.CreatedAt, a.EarnedAt, o.Subtotal, o.Discount, o.Refund, o.Status FROM dbo.ShopAffSales a
                LEFT JOIN dbo.ShopOrders o ON o.Id=a.OrderId WHERE a.StoreId=@s AND a.AffId=@a ORDER BY a.Id DESC", "@s", sh.StoreId, "@a", affId))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    string st = (string)r[2]; decimal bas = r[9] is decimal ? Math.Max(0, (decimal)r[9] - (decimal)r[10] - (decimal)r[11]) : 0;
                    decimal amt = st == "earned" ? (decimal)r[5] : st == "void" ? 0 : Calc((string)r[3], (decimal)r[4], bas);
                    var d = D("no", (int)r[1], "st", st, "stName", St.ContainsKey(st) ? St[st] : st, "amt", amt, "base", st == "void" ? 0 : bas, "at", DateTime.SpecifyKind((DateTime)r[7], DateTimeKind.Utc).ToString("o"),
                        "done", r[8] is DateTime ? DateTime.SpecifyKind((DateTime)r[8], DateTimeKind.Utc).ToString("o") : "");
                    if (owner) { d["order"] = Convert.ToInt64(r[0]); d["how"] = (string)r[6]; d["ost"] = r[12] as string ?? ""; }
                    list.Add(d);
                }
            return list;
        }
        static List<object> Pays(SqlConnection c, int storeId, int affId)
        {
            var list = new List<object>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 500 Id, Amount, Note, At FROM dbo.ShopAffPays WHERE StoreId=@s AND AffId=@a ORDER BY Id DESC", "@s", storeId, "@a", affId))
            using (var r = cmd.ExecuteReader()) while (r.Read()) list.Add(D("id", (int)r[0], "amt", (decimal)r[1], "note", r[2] as string ?? "", "at", DateTime.SpecifyKind((DateTime)r[3], DateTimeKind.Utc).ToString("o")));
            return list;
        }
        public static Dictionary<string, object> OwnerOne(SqlConnection c, Shop sh, int id)
        {
            var a = One(c, null, "StoreId=@s AND Id=@i", "@s", sh.StoreId, "@i", id); if (a == null) throw new ShopException("not_found", "المسوّق ده مش موجود.");
            Sum x; Sums(c, sh.StoreId, id).TryGetValue(id, out x);
            var d = AffJson(sh, a, x, Clean(Set(sh))); d["sales"] = Sales(c, sh, id, true); d["pays"] = Pays(c, sh.StoreId, id);
            d["wa"] = WaText(sh, a, Clean(Set(sh)));
            return d;
        }
        // what the owner sends the marketer from his own WhatsApp
        static string WaText(Shop sh, Aff a, Dictionary<string, object> set)
        {
            string kind = a.Kind ?? (string)set["kind"]; decimal value = a.Value ?? (decimal)set["value"];
            return "أهلًا " + a.Name.Split(' ')[0] + " 👋\nده لينكك كمسوّق لـ " + sh.Name + ":\n" + Link(sh, a.Code) + "\nأي حد يطلب من اللينك ده (لحد " + set["days"] + " يوم من ما يفتحه) ليك عمولة " + Rule(kind, value) + " لما الأوردر يتسلّم.\nوتقدر تشوف أوردراتك وعمولتك هنا:\n" + PageLink(sh, a.Token);
        }

        // the order's own card (ShopOwner.Order): who brought it, and the store's marketers to pick from
        public static object OfOrder(SqlConnection c, Shop sh, ShopOrder o)
        {
            if (!Shops.Ready) return null;
            bool on = On(sh); Dictionary<string, object> cur = null;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 s.AffId, s.Status, s.Kind, s.Value, s.Amount, s.How, f.Name, f.Code FROM dbo.ShopAffSales s JOIN dbo.ShopAffs f ON f.Id=s.AffId WHERE s.OrderId=@o AND s.StoreId=@s", "@o", o.Id, "@s", sh.StoreId))
            using (var r = cmd.ExecuteReader())
                if (r.Read()) { string st = (string)r[1]; cur = D("id", (int)r[0], "st", st, "stName", St.ContainsKey(st) ? St[st] : st, "amt", st == "earned" ? (decimal)r[4] : st == "void" ? 0 : Calc((string)r[2], (decimal)r[3], BaseOf(o)), "how", (string)r[5], "name", (string)r[6], "code", (string)r[7], "rule", Rule((string)r[2], (decimal)r[3])); }
            if (!on && cur == null) return null;
            var list = new List<object>();
            if (on) using (var cmd = Db.Cmd(c, "SELECT Id, Name, Code FROM dbo.ShopAffs WHERE StoreId=@s AND Status='active' ORDER BY Name", "@s", sh.StoreId)) using (var r = cmd.ExecuteReader()) while (r.Read()) list.Add(D("id", (int)r[0], "name", (string)r[1], "code", (string)r[2]));
            return D("on", on, "cur", cur, "list", list);
        }

        // the orders page's «المسوّق» filter: every marketer the store has (stopped ones too, for their old orders); null = none
        public static object Pick(SqlConnection c, Shop sh)
        {
            if (!Shops.Ready) return null; var list = new List<object>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 500 Id, Name, Code FROM dbo.ShopAffs WHERE StoreId=@s ORDER BY Name", "@s", sh.StoreId)) using (var r = cmd.ExecuteReader()) while (r.Read()) list.Add(D("id", (int)r[0], "name", (string)r[1], "code", (string)r[2]));
            return list.Count == 0 ? null : list;
        }

        // ---------- the owner: api/shop.ashx a=aff... ----------
        public static bool Get(SqlConnection c, StoreInfo s, Shop sh, string a, HttpRequest req, HttpResponse res)
        {
            if (a != "aff" && !a.StartsWith("aff-", StringComparison.Ordinal)) return false;
            switch (a)
            {
                case "aff": Web.Json(res, 200, Owner(c, sh)); return true;
                case "aff-one": Web.Json(res, 200, OwnerOne(c, sh, ShopJson.Int(req.QueryString["id"]))); return true;
            }
            return false;
        }
        public static bool Post(SqlConnection c, StoreInfo s, Shop sh, string a, Dictionary<string, object> b, HttpResponse res)
        {
            if (!a.StartsWith("aff-", StringComparison.Ordinal)) return false;
            int id = ShopJson.Int(ShopJson.At(b, "id"));
            switch (a)
            {
                case "aff-save": { int nid = Save(c, sh, b); ShopRew.Ok(res, "id", nid, "tab", Owner(c, sh)); return true; }
                case "aff-stop":
                    ShopRew.Exec(c, null, "UPDATE dbo.ShopAffs SET Status=@t WHERE Id=@i AND StoreId=@s", "@t", ShopJson.Bool(ShopJson.At(b, "stop")) ? "stopped" : "active", "@i", id, "@s", sh.StoreId);
                    ShopRew.Ok(res, "one", OwnerOne(c, sh, id)); return true;
                case "aff-del":
                    if (ShopRew.Num(c, null, "SELECT (SELECT COUNT(*) FROM dbo.ShopAffSales WHERE StoreId=@s AND AffId=@i) + (SELECT COUNT(*) FROM dbo.ShopAffPays WHERE StoreId=@s AND AffId=@i)", "@s", sh.StoreId, "@i", id) > 0)
                        throw new ShopException("has", "المسوّق ده ليه أوردرات أو دفعات، فماينفعش يتمسح. وقّفه بدل كده، وحسابه يفضل زي ما هو.");
                    ShopRew.Exec(c, null, "DELETE FROM dbo.ShopAffs WHERE Id=@i AND StoreId=@s", "@i", id, "@s", sh.StoreId);
                    ShopRew.Ok(res, "tab", Owner(c, sh)); return true;
                case "aff-token":
                    ShopRew.Exec(c, null, "UPDATE dbo.ShopAffs SET Token=@t WHERE Id=@i AND StoreId=@s", "@t", NewToken(), "@i", id, "@s", sh.StoreId);
                    ShopRew.Ok(res, "one", OwnerOne(c, sh, id)); return true;
                case "aff-pay": Pay(c, sh, id, b); ShopRew.Ok(res, "one", OwnerOne(c, sh, id)); return true;
                case "aff-pay-del":
                    ShopRew.Exec(c, null, "DELETE FROM dbo.ShopAffPays WHERE Id=@p AND AffId=@i AND StoreId=@s", "@p", ShopJson.Int(ShopJson.At(b, "pay")), "@i", id, "@s", sh.StoreId);
                    ShopRew.Ok(res, "one", OwnerOne(c, sh, id)); return true;
                case "aff-order": Assign(c, sh, (long)ShopJson.Int(ShopJson.At(b, "order")), id); var o = ShopOrders.ById(c, sh.StoreId, (long)ShopJson.Int(ShopJson.At(b, "order"))); ShopRew.Ok(res, "aff", o == null ? null : OfOrder(c, sh, o)); return true;
            }
            return false;
        }

        static int Save(SqlConnection c, Shop sh, Dictionary<string, object> b)
        {
            int id = ShopJson.Int(ShopJson.At(b, "id"));
            string name = ShopRew.Clip(ShopJson.Str(ShopJson.At(b, "name"), 80), 80), note = ShopRew.Clip(ShopJson.Str(ShopJson.At(b, "note"), 200), 200), code = Code(ShopJson.Str(ShopJson.At(b, "code"), 30));
            string raw = ShopJson.Str(ShopJson.At(b, "phone"), 24).Trim(), phone = raw.Length == 0 ? "" : ShopOrders.Mobile(raw);
            if (name.Length < 2) throw new ShopException("name", "اكتب اسم المسوّق.");
            if (phone == null) throw new ShopException("phone", "رقم موبايل المسوّق مش مظبوط.");
            string kind = ShopJson.Str(ShopJson.At(b, "kind"), 4); if (kind != "pct" && kind != "amt") kind = null;
            decimal? value = null;
            if (kind != null) { var v = ShopJson.Dec(ShopJson.At(b, "value")); if (v <= 0) throw new ShopException("value", "اكتب عمولة المسوّق ده، أو خلّيه على عمولة المتجر."); value = Clamp(Math.Round(v, 2), 0.5m, kind == "pct" ? 90 : 100000); }
            if (code.Length > 0 && code.Length < 3) throw new ShopException("code", "الكود 3 حروف أو أرقام إنجليزي على الأقل.");
            if (code.Length > 0 && ShopRew.Num(c, null, "SELECT COUNT(*) FROM dbo.ShopAffs WHERE StoreId=@s AND Code=@c AND Id<>@i", "@s", sh.StoreId, "@c", code, "@i", id) > 0) throw new ShopException("code", "الكود ده مع مسوّق تاني. اختار غيره.");
            if (phone.Length > 0 && ShopRew.Num(c, null, "SELECT COUNT(*) FROM dbo.ShopAffs WHERE StoreId=@s AND Phone=@p AND Id<>@i", "@s", sh.StoreId, "@p", phone, "@i", id) > 0) throw new ShopException("phone", "الرقم ده متسجّل لمسوّق تاني.");
            if (id > 0)
            {
                var had = One(c, null, "StoreId=@s AND Id=@i", "@s", sh.StoreId, "@i", id); if (had == null) throw new ShopException("not_found", "المسوّق ده مش موجود.");
                ShopRew.Exec(c, null, "UPDATE dbo.ShopAffs SET Name=@n, Phone=@p, Code=@c, Kind=@k, Value=@v, Note=@no WHERE Id=@i AND StoreId=@s", "@n", name, "@p", phone, "@c", code.Length > 0 ? code : had.Code, "@k", (object)kind ?? DBNull.Value, "@v", value.HasValue ? (object)value.Value : DBNull.Value, "@no", note.Length == 0 ? (object)DBNull.Value : note, "@i", id, "@s", sh.StoreId);
                return id;
            }
            if (ShopRew.Num(c, null, "SELECT COUNT(*) FROM dbo.ShopAffs WHERE StoreId=@s", "@s", sh.StoreId) >= MaxAffs) throw new ShopException("max", "وصلت لأقصى عدد مسوّقين (" + MaxAffs + "). امسح اللي مش شغالين.");
            for (int i = 0; i < 6; i++)
            {
                string k = code.Length > 0 ? code : ShopGift.NewCode(6);
                try
                {
                    using (var cmd = Db.Cmd(c, "INSERT INTO dbo.ShopAffs(StoreId, Code, Name, Phone, Kind, Value, Token, Note) OUTPUT INSERTED.Id VALUES(@s, @c, @n, @p, @k, @v, @t, @no)", "@s", sh.StoreId, "@c", k, "@n", name, "@p", phone, "@k", (object)kind ?? DBNull.Value, "@v", value.HasValue ? (object)value.Value : DBNull.Value, "@t", NewToken(), "@no", note.Length == 0 ? (object)DBNull.Value : note))
                        return (int)cmd.ExecuteScalar();
                }
                catch (SqlException e) when ((e.Number == 2601 || e.Number == 2627) && code.Length == 0) { }
                catch (SqlException e) when (e.Number == 2601 || e.Number == 2627) { throw new ShopException("code", "الكود ده مع مسوّق تاني. اختار غيره."); }
            }
            throw new Exception("affiliate: no free code");
        }

        static void Pay(SqlConnection c, Shop sh, int id, Dictionary<string, object> b)
        {
            var a = One(c, null, "StoreId=@s AND Id=@i", "@s", sh.StoreId, "@i", id); if (a == null) throw new ShopException("not_found", "المسوّق ده مش موجود.");
            decimal amt = Math.Round(ShopJson.Dec(ShopJson.At(b, "amount")), 2); string note = ShopRew.Clip(ShopJson.Str(ShopJson.At(b, "note"), 200), 200);
            if (amt <= 0) throw new ShopException("amount", "اكتب المبلغ اللي دفعته.");
            Sum x; Sums(c, sh.StoreId, id).TryGetValue(id, out x); decimal due = x == null ? 0 : x.Due;
            if (amt > due + 0.009m) throw new ShopException("amount", due > 0 ? "المبلغ أكبر من اللي ليه دلوقتي (" + ShopOrders.Money(due) + "). العمولة بتتحسب على الأوردرات اللي اتسلّمت بس." : "مفيش عمولة ليه دلوقتي: العمولة بتتحسب لما أوردر من لينكه يتسلّم.");
            ShopRew.Exec(c, null, "INSERT INTO dbo.ShopAffPays(StoreId, AffId, Amount, Note) VALUES(@s, @a, @m, @n)", "@s", sh.StoreId, "@a", id, "@m", amt, "@n", note.Length == 0 ? (object)DBNull.Value : note);
        }

        // the owner says who brought an order (an order on WhatsApp, by phone, or the link was lost); 0 = nobody
        static void Assign(SqlConnection c, Shop sh, long orderId, int affId)
        {
            var o = ShopOrders.ById(c, sh.StoreId, orderId); if (o == null) throw new ShopException("not_found", "الأوردر ده مش موجود.");
            Aff a = null;
            if (affId > 0) { a = One(c, null, "StoreId=@s AND Id=@i", "@s", sh.StoreId, "@i", affId); if (a == null || a.Status != "active") throw new ShopException("not_found", "المسوّق ده مش موجود أو موقوف."); }
            if (a != null && a.Phone.Length > 0 && a.Phone == o.Phone) throw new ShopException("self", "الأوردر ده بنفس رقم المسوّق، فمالوش عمولة عليه.");
            using (var tx = c.BeginTransaction())
            {
                try
                {
                    ShopRew.Exec(c, tx, "SELECT Status FROM dbo.ShopOrders WITH (UPDLOCK, ROWLOCK) WHERE Id=@o AND StoreId=@s", "@o", orderId, "@s", sh.StoreId);
                    var was = ShopRew.One(c, tx, "SELECT f.Name FROM dbo.ShopAffSales s JOIN dbo.ShopAffs f ON f.Id=s.AffId WHERE s.OrderId=@o AND s.StoreId=@s", "@o", orderId, "@s", sh.StoreId) as string;
                    ShopRew.Exec(c, tx, "DELETE FROM dbo.ShopAffSales WHERE OrderId=@o AND StoreId=@s", "@o", orderId, "@s", sh.StoreId);
                    if (a != null)
                    {
                        var s = Clean(Set(sh)); string kind = a.Kind ?? (string)s["kind"]; decimal value = a.Value ?? (decimal)s["value"], bas = BaseOf(o), amt = Calc(kind, value, bas);
                        string st = o.Status == "delivered" ? "earned" : o.Status == "cancelled" || o.Status == "returned" ? "void" : "pending";
                        ShopRew.Exec(c, tx, "INSERT INTO dbo.ShopAffSales(StoreId, AffId, OrderId, OrderNo, Kind, Value, Base, Amount, How, Status, EarnedAt) VALUES(@s, @a, @o, @no, @k, @v, @b, @m, 'hand', @st, CASE WHEN @st='earned' THEN SYSUTCDATETIME() END)",
                            "@s", sh.StoreId, "@a", a.Id, "@o", orderId, "@no", o.No, "@k", kind, "@v", value, "@b", bas, "@m", st == "earned" ? amt : 0, "@st", st);
                        ShopOrders.Log_(c, tx, sh.StoreId, orderId, "owner", "حطّيت الأوردر على المسوّق «" + a.Name + "»" + (was != null && was != a.Name ? " بدل «" + was + "»" : ""));
                    }
                    else if (was != null) ShopOrders.Log_(c, tx, sh.StoreId, orderId, "owner", "شلت الأوردر من على المسوّق «" + was + "»");
                    tx.Commit();
                }
                catch { try { tx.Rollback(); } catch { } throw; }
            }
        }

        // ---------- the page: /_a/aff {do: "hit", code} counts a visit from a link (once a day from one place) ----------
        public static void Front(SqlConnection c, ShopFrontHandler.Ctx x, Dictionary<string, object> b, HttpResponse res)
        {
            if (!On(x.Row)) { ShopRew.Ok(res, "on", false); return; }
            var code = Code(ShopJson.Str(ShopJson.At(b, "code"), 30)); bool ok = false;
            if (code.Length >= 3 && !x.Preview && Web.Allow("shop-affhit:" + x.Ip, 30, TimeSpan.FromHours(1)) && Web.Allow("shop-affhit:" + x.Ip + ":" + x.Row.StoreId + ":" + code, 1, TimeSpan.FromHours(12)))
                ok = ShopRew.Exec(c, null, "UPDATE dbo.ShopAffs SET Clicks=Clicks+1 WHERE StoreId=@s AND Code=@c AND Status='active'", "@s", x.Row.StoreId, "@c", code) > 0;
            ShopRew.Ok(res, "on", true, "counted", ok);
        }

        // ---------- the marketer's own page: <store>/aff/<token> (no customer's name or number on it) ----------
        public static void Page(SqlConnection c, ShopFrontHandler.Ctx x, string token, HttpRequest req, HttpResponse res)
        {
            res.Cache.SetCacheability(HttpCacheability.NoCache); res.Cache.SetNoStore(); res.AddHeader("X-Robots-Tag", "noindex, nofollow"); res.AddHeader("Referrer-Policy", "no-referrer");
            token = Regex.Replace(token ?? "", "[^a-f0-9]", "");
            var a = token.Length == 32 && Web.Allow("shop-affpage:" + x.Ip, 60, TimeSpan.FromMinutes(10)) ? One(c, null, "StoreId=@s AND Token=@t", "@s", x.Row.StoreId, "@t", token) : null;
            var sh = x.Row; string store = HttpUtility.HtmlEncode(sh.Name); var h = new StringBuilder();
            string logo = ShopJson.Str(ShopJson.At(x.Look, "logo"));
            h.Append("<!doctype html><html lang=\"ar\" dir=\"rtl\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><meta name=\"robots\" content=\"noindex,nofollow\"><title>صفحة المسوّق · ").Append(store).Append("</title><style>")
             .Append(":root{--bg:#f6f7f9;--card:#fff;--fg:#14171c;--mut:#5d6573;--line:#e4e7ec;--ac:#0f766e;--ok:#15803d;--y:#a16207}@media(prefers-color-scheme:dark){:root{--bg:#0f1216;--card:#171b21;--fg:#e9edf2;--mut:#9aa4b2;--line:#29303a;--ac:#2dd4bf;--ok:#4ade80;--y:#facc15}}")
             .Append("*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--fg);font:15px/1.7 system-ui,-apple-system,'Segoe UI',Tahoma,sans-serif}main{max-width:720px;margin:0 auto;padding:18px 16px 40px}header{display:flex;align-items:center;gap:12px;margin-bottom:14px}header img{height:42px;width:auto;max-width:140px;object-fit:contain}h1{font-size:20px;margin:0}h2{font-size:16px;margin:0 0 8px}")
             .Append(".c{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:14px 16px;margin:12px 0}.lk{display:block;direction:ltr;text-align:left;font:600 14px/1.5 ui-monospace,Consolas,monospace;background:var(--bg);border:1px dashed var(--line);border-radius:10px;padding:10px;word-break:break-all;user-select:all}")
             .Append(".row{display:flex;gap:8px;flex-wrap:wrap;margin-top:10px}.b{appearance:none;border:0;border-radius:10px;padding:9px 14px;font:inherit;font-weight:600;background:var(--ac);color:#fff;text-decoration:none;cursor:pointer}.b.g{background:transparent;color:var(--fg);border:1px solid var(--line)}")
             .Append(".k{display:grid;grid-template-columns:repeat(auto-fit,minmax(140px,1fr));gap:8px}.k div{background:var(--bg);border-radius:10px;padding:10px}.k small{display:block;color:var(--mut);font-size:12.5px}.k b{font-size:18px}.mut{color:var(--mut);font-size:13.5px}")
             .Append(".l>div{display:flex;justify-content:space-between;gap:10px;padding:9px 0;border-bottom:1px solid var(--line)}.l>div:last-child{border-bottom:0}.l small{display:block;color:var(--mut);font-size:12.5px}.p{font-size:12.5px;border-radius:99px;padding:1px 9px;border:1px solid var(--line)}.p.ok{color:var(--ok)}.p.y{color:var(--y)}.p.g{color:var(--mut)}.pg{display:flex;justify-content:space-between;align-items:center;margin-top:8px}")
             .Append("</style></head><body><main><header>");
            if (logo.Length > 0) h.Append("<img src=\"").Append(HttpUtility.HtmlAttributeEncode(ShopImages.Url(logo, true))).Append("\" alt=\"").Append(store).Append("\">");
            h.Append("<div><h1>").Append(store).Append("</h1><div class=\"mut\">صفحة المسوّق</div></div></header>");
            if (a == null || !On(sh))
            {
                h.Append("<div class=\"c\"><h2>اللينك ده مش شغال</h2><p class=\"mut\">").Append(a == null ? "ممكن يكون اتغيّر. اطلب لينك صفحتك الجديد من صاحب المتجر." : "برنامج المسوّقين في المتجر ده متوقف دلوقتي. كلّم صاحب المتجر.").Append("</p></div></main></body></html>");
                res.StatusCode = a == null ? 404 : 200; res.ContentType = "text/html; charset=utf-8"; res.Write(h.ToString()); return;
            }
            var set = Clean(Set(sh)); Sum m; Sums(c, sh.StoreId, a.Id).TryGetValue(a.Id, out m); m = m ?? new Sum();
            string kind = a.Kind ?? (string)set["kind"]; decimal value = a.Value ?? (decimal)set["value"]; string link = Link(sh, a.Code);
            Func<decimal, string> money = v => HttpUtility.HtmlEncode(ShopOrders.Money(v));
            h.Append("<div class=\"c\"><h2>أهلًا ").Append(HttpUtility.HtmlEncode(a.Name)).Append(a.Status != "active" ? " (حسابك متوقف دلوقتي)" : "").Append("</h2>")
             .Append("<p>عمولتك: <b>").Append(HttpUtility.HtmlEncode(Rule(kind, value))).Append("</b> في كل أوردر يتسلّم من لينكك. الأوردر بيتحسب لك لو اتعمل خلال ").Append(set["days"]).Append(" يوم من ما الزبون فتح اللينك.</p>")
             .Append("<span class=\"lk\" id=\"lk\">").Append(HttpUtility.HtmlEncode(link)).Append("</span><div class=\"row\"><button type=\"button\" class=\"b\" id=\"cp\">انسخ لينكك</button><a class=\"b g\" href=\"https://wa.me/?text=").Append(HttpUtility.UrlEncode(link)).Append("\" target=\"_blank\" rel=\"noopener\">ابعته على واتساب</a></div>")
             .Append("<p class=\"mut\">ينفع تضيف <bdi dir=\"ltr\">?aff=").Append(HttpUtility.HtmlEncode(a.Code)).Append("</bdi> لآخر لينك أي منتج في المتجر.</p></div>");
            h.Append("<div class=\"c\"><h2>حسابك</h2><div class=\"k\">")
             .Append("<div><small>زيارات من لينكك</small><b>").Append(a.Clicks.ToString("#,0", CultureInfo.InvariantCulture)).Append("</b></div>")
             .Append("<div><small>أوردرات</small><b>").Append((m.Orders - m.Void).ToString("#,0", CultureInfo.InvariantCulture)).Append("</b><small>").Append(m.Done).Append(" اتسلّم · ").Append(m.Wait).Append(" لسه</small></div>")
             .Append("<div><small>عمولة اتحسبت</small><b>").Append(money(m.Earned)).Append("</b></div>")
             .Append("<div><small>جاية لما الأوردرات تتسلّم</small><b>").Append(money(m.Pending)).Append("</b></div>")
             .Append("<div><small>اتدفعلك</small><b>").Append(money(m.Paid)).Append("</b></div>")
             .Append("<div><small>الباقي ليك</small><b>").Append(money(m.Due)).Append("</b></div></div><p class=\"mut\">الفلوس بتتفق عليها مع صاحب المتجر، وهو اللي بيسجّل اللي دفعهولك هنا.</p></div>");
            // the orders, 10 a page (?p=)
            int pg = 0; var q = HttpUtility.ParseQueryString((req.Headers["X-Shop-Query"] ?? "").TrimStart('?')); int.TryParse(q["p"], out pg); pg = Math.Max(0, pg);
            var sales = Sales(c, sh, a.Id, false); int pages = Math.Max(1, (sales.Count + 9) / 10); pg = Math.Min(pg, pages - 1);
            h.Append("<div class=\"c\"><h2>أوردراتك</h2>");
            if (sales.Count == 0) h.Append("<p class=\"mut\">لسه مفيش أوردرات من لينكك.</p>");
            else
            {
                h.Append("<div class=\"l\">");
                foreach (Dictionary<string, object> s in sales.Skip(pg * 10).Take(10))
                {
                    string st = (string)s["st"], cls = st == "earned" ? "ok" : st == "void" ? "g" : "y";
                    h.Append("<div><span><b>أوردر #").Append(s["no"]).Append("</b><small>").Append(HttpUtility.HtmlEncode(ShopRew.Day(DateTime.Parse((string)s["at"], null, DateTimeStyles.RoundtripKind)))).Append(st == "void" ? "" : " · منتجات " + money((decimal)s["base"])).Append("</small></span><span style=\"text-align:left\"><b>")
                     .Append(st == "void" ? "—" : money((decimal)s["amt"])).Append("</b><br><span class=\"p ").Append(cls).Append("\">").Append(HttpUtility.HtmlEncode((string)s["stName"])).Append("</span></span></div>");
                }
                h.Append("</div>");
                if (pages > 1) h.Append("<div class=\"pg\">").Append(pg > 0 ? "<a class=\"b g\" href=\"?p=" + (pg - 1) + "\">السابق</a>" : "<span></span>").Append("<span class=\"mut\">").Append(pg * 10 + 1).Append("–").Append(Math.Min(sales.Count, pg * 10 + 10)).Append(" من ").Append(sales.Count).Append("</span>").Append(pg < pages - 1 ? "<a class=\"b g\" href=\"?p=" + (pg + 1) + "\">التالي</a>" : "<span></span>").Append("</div>");
            }
            h.Append("</div>");
            var pays = Pays(c, sh.StoreId, a.Id);
            if (pays.Count > 0)
            {
                h.Append("<div class=\"c\"><h2>اللي اتدفعلك</h2><div class=\"l\">");
                foreach (Dictionary<string, object> p in pays.Take(10)) h.Append("<div><span>").Append(HttpUtility.HtmlEncode(ShopRew.Day(DateTime.Parse((string)p["at"], null, DateTimeStyles.RoundtripKind)))).Append(((string)p["note"]).Length > 0 ? "<small>" + HttpUtility.HtmlEncode((string)p["note"]) + "</small>" : "").Append("</span><b>").Append(money((decimal)p["amt"])).Append("</b></div>");
                h.Append("</div>").Append(pays.Count > 10 ? "<p class=\"mut\">آخر 10 دفعات من " + pays.Count + ".</p>" : "").Append("</div>");
            }
            h.Append("<p class=\"mut\">الصفحة دي ليك إنت بس، ماتبعتهاش لحد.</p></main><script>document.getElementById('cp').onclick=function(){var t=document.getElementById('lk').textContent,b=this;function done(){b.textContent='اتنسخ ✓';setTimeout(function(){b.textContent='انسخ لينكك'},1800)}if(navigator.clipboard)navigator.clipboard.writeText(t).then(done,function(){var r=document.createRange();r.selectNodeContents(document.getElementById('lk'));var s=getSelection();s.removeAllRanges();s.addRange(r)});else{var r=document.createRange();r.selectNodeContents(document.getElementById('lk'));var s=getSelection();s.removeAllRanges();s.addRange(r)}}</script></body></html>");
            res.ContentType = "text/html; charset=utf-8"; res.Write(h.ToString());
        }

        // ---------- the assistant ----------
        public static string BotPrompt(Shop sh)
        {
            if (!On(sh)) return "";
            return "«المسوّقين»: المتجر عنده مسوّقين بيسوّقوا منتجاته بعمولة. لو حد سأل إزاي يبقى مسوّق أو يكسب عمولة من المتجر، قوله يكلّم المتجر على رقم التواصل وهم يعملوله لينك خاص بيه وصفحة يشوف فيها أوردراته وعمولته. ماتقولش نسبة العمولة ولا أسماء المسوّقين ولا أرقامهم، ده بيتفق عليه مع صاحب المتجر.\n";
        }

        public const string Schema = @"
-- «المسوّقين»: the store's marketers (Kind/Value NULL = the store's commission), each order one came with (pending / earned / void), what the owner paid them
IF OBJECT_ID('dbo.ShopAffs') IS NULL
BEGIN
  CREATE TABLE dbo.ShopAffs(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Code NVARCHAR(16) NOT NULL, Name NVARCHAR(80) NOT NULL, Phone NVARCHAR(20) NOT NULL DEFAULT '',
    Kind NVARCHAR(4) NULL, Value DECIMAL(12,2) NULL, Token NVARCHAR(40) NOT NULL, Status NVARCHAR(8) NOT NULL DEFAULT 'active', Clicks INT NOT NULL DEFAULT 0, Note NVARCHAR(200) NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE UNIQUE INDEX UX_ShopAffs_Code ON dbo.ShopAffs(StoreId, Code);
  CREATE UNIQUE INDEX UX_ShopAffs_Token ON dbo.ShopAffs(Token);
END
IF OBJECT_ID('dbo.ShopAffSales') IS NULL
BEGIN
  CREATE TABLE dbo.ShopAffSales(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, AffId INT NOT NULL, OrderId BIGINT NOT NULL, OrderNo INT NOT NULL,
    Kind NVARCHAR(4) NOT NULL, Value DECIMAL(12,2) NOT NULL, Base DECIMAL(12,2) NOT NULL, Amount DECIMAL(12,2) NOT NULL, Status NVARCHAR(8) NOT NULL DEFAULT 'pending', How NVARCHAR(6) NOT NULL DEFAULT 'link',
    CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), EarnedAt DATETIME2 NULL);
  CREATE UNIQUE INDEX UX_ShopAffSales_Order ON dbo.ShopAffSales(OrderId);
  CREATE INDEX IX_ShopAffSales_Aff ON dbo.ShopAffSales(StoreId, AffId, Id);
END
IF OBJECT_ID('dbo.ShopAffPays') IS NULL
BEGIN
  CREATE TABLE dbo.ShopAffPays(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, AffId INT NOT NULL, Amount DECIMAL(12,2) NOT NULL, Note NVARCHAR(200) NULL, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_ShopAffPays_Aff ON dbo.ShopAffPays(StoreId, AffId, Id);
END
";
    }
}
