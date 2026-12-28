// «العيادة»: what the public page asks (/_a/book, ShopFront.cs) and what the clinic's dashboard and app ask (shop-admin «book»,
// ShopOwner.cs). The rules themselves are in ShopBooking.cs.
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
    public static partial class ShopBooking
    {
        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
        static string S(Dictionary<string, object> b, string k, int max = 200) { return ShopJson.Str(ShopJson.At(b, k), max); }
        static int I(Dictionary<string, object> b, string k) { return ShopJson.Int(ShopJson.At(b, k)); }

        static object DayJson(DayState d, Sched sc)
        {
            return D("d", Ymd(d.Day), "t", DayText(d.Day), "w", DayNames[(int)d.Day.DayOfWeek], "n", d.Day.Day, "m", MonthNames[d.Day.Month - 1], "state", d.State, "hours", d.Hours, "turn", d.Turn,
                "times", d.Times.Select(t => D("v", Hm(t), "t", TimeText(t))).ToArray());
        }
        // what the patient sees of their own booking (they gave its number and code, or just made it)
        static Dictionary<string, object> Mine(Shop sh, Booking b, Settings set, Dictionary<int, Sched> scheds, bool prices)
        {
            var why = CantChange(b, set, scheds);
            return D("no", b.No, "code", b.Code, "status", b.Status, "statusText", StatusText(b), "doctor", b.Doctor, "spec", b.Spec, "visit", b.Visit, "price", prices ? (object)b.Price : null,
                "p", b.ProductId ?? 0, "day", b.Day.HasValue ? Ymd(b.Day.Value) : "", "time", b.Time, "turn", b.Turn ?? 0, "when", When(b), "name", b.Name, "note", b.Note,
                "canChange", why == null, "why", why ?? "", "link", Link(sh, b), "test", b.Test);
        }

        // ---------- the public page ----------
        public static void Front(SqlConnection c, ShopFrontHandler.Ctx x, Dictionary<string, object> b, HttpResponse res)
        {
            if (!IsClinicLook(x.Look)) { Web.Error(res, 404, "not_found"); return; }
            var what = S(b, "do", 8); var sh = x.Row; var s = x.Store; var min10 = TimeSpan.FromMinutes(10);
            bool prices = !ShopTemplates.HidesPrices(x.Look);
            if (what == "info")
            {
                var set = For(c, sh); var scheds = Scheds(c, s.Id); var now = Now;
                var docs = new List<object>();
                foreach (var p in x.Data.Shown)
                {
                    var sc = SchedOf(scheds, p.Id);
                    var taken = sc.Mode == "ask" ? new List<Taken>() : TakenOf(c, s.Id, p.Id, now.Date, 0);
                    var today = StateOf(set, sc, taken, now.Date, now);
                    DayState first = null;
                    if (sc.Mode != "ask") for (int i = 0; i <= set.Ahead && first == null; i++) { var st = i == 0 ? today : StateOf(set, sc, taken, now.Date.AddDays(i), now); if (st.State == "open") first = st; }
                    docs.Add(D("id", p.Id, "mode", sc.Mode, "nd", first == null ? "" : Ymd(first.Day), "nt", first == null || first.Times.Count == 0 ? "" : Hm(first.Times[0])));
                }
                Web.Json(res, 200, D("docs", docs, "today", Ymd(Now.Date), "ahead", set.Ahead, "cancel", set.Cancel, "request", set.Request, "auto", set.Auto)); return;
            }
            if (what == "days")
            {
                var set = For(c, sh); int pid = I(b, "p"); ShopProd p;
                if (!x.Data.ById.TryGetValue(pid, out p) || !p.Shown) throw new ShopException("doctor", "الدكتور ده مش متاح للحجز دلوقتي.");
                var sc = SchedOf(Scheds(c, s.Id), pid);
                long except = 0;
                if (I(b, "no") > 0) { var own = FindMine(c, s.Id, I(b, "no"), S(b, "code", 10)); if (own != null) except = own.Id; }   // moving it: its own time is free
                Web.Json(res, 200, D("mode", sc.Mode, "request", set.Request || sc.Mode == "ask", "days", Days(c, s.Id, set, sc, pid, except).Select(d => DayJson(d, sc)).ToArray())); return;
            }
            if (what == "book")
            {
                if (S(b, "website", 50).Length > 0) { Web.Json(res, 200, D("ok", true)); return; }   // a field people don't see: a program
                var input = new In { Product = I(b, "p"), Variant = I(b, "v"), Day = S(b, "day", 10), Time = S(b, "time", 5), Period = S(b, "period", 2), Kind = S(b, "kind", 4), Name = S(b, "name", 80), Phone = S(b, "phone", 24), Note = S(b, "note", 400), Source = "web", Ip = x.Ip, Test = x.Preview };
                if (x.Demo)
                {
                    ShopProd p; if (!x.Data.ById.TryGetValue(input.Product, out p)) throw new ShopException("doctor", "الدكتور ده مش متاح.");
                    var v = p.Vars.FirstOrDefault(y => y.Id == input.Variant) ?? p.Vars.FirstOrDefault();
                    var day = Date(input.Day); var t = Minutes(input.Time ?? "");
                    var fake = new Booking { No = 101, Code = "DEMO22", ProductId = p.Id, Doctor = p.Name, Spec = x.Data.CatById.ContainsKey(p.MainCat) ? x.Data.CatById[p.MainCat].Name : "", Visit = v != null && v.Label.Length > 0 ? v.Label : "كشف", Price = v != null ? p.PriceOf(v) : p.Price,
                        Day = day, Time = t >= 0 ? Hm(t) : "", Turn = input.Kind == "turn" ? 4 : (int?)null, Period = input.Period, Name = input.Name, Phone = "201000000000", Note = input.Note ?? "", Status = input.Kind == "ask" || input.Kind == "" ? "new" : "ok", CancelBy = "", Source = "web", Test = true };
                    var view = Mine(sh, fake, new Settings(), new Dictionary<int, Sched>(), prices); view["canChange"] = false; view["demo"] = true;
                    Web.Json(res, 200, D("ok", true, "booking", view)); return;
                }
                if (s.Status != "active") throw new ShopException("closed", "الحجز مقفول دلوقتي.");
                if (!Web.Allow("bk:" + x.Ip, 12, TimeSpan.FromHours(1)) || !Web.Allow("bkp:" + s.Id + ":" + ShopOrders.Mobile(input.Phone), 8, TimeSpan.FromHours(1)))
                    throw new ShopException("too_many", "حاولت كتير. استنى شوية أو كلّم العيادة.");
                var made = Create(c, s, sh, input);
                Announce(s.Id, made.Id, "new");
                Web.Json(res, 200, D("ok", true, "booking", Mine(sh, made, Get(c, s.Id), Scheds(c, s.Id), prices))); return;
            }
            // the rest work on a booking the patient holds the code of
            if (x.Demo) throw new ShopException("demo", "دي صفحة تجريبية: مفيش حجوزات متسجلة.");
            if (!Web.Allow("bkf:" + x.Ip, 40, min10)) throw new ShopException("too_many", "حاولت كتير. استنى شوية وجرّب تاني.");
            var mine = FindMine(c, s.Id, I(b, "no"), S(b, "code", 10));
            if (mine == null) throw new ShopException("not_found", "مفيش حجز بالرقم والكود دول. اتأكد منهم أو كلّم العيادة.");
            if (what == "find") { Web.Json(res, 200, D("booking", Mine(sh, mine, Get(c, s.Id), Scheds(c, s.Id), prices))); return; }
            if (what == "cancel")
            {
                var done = PatientCancel(c, s, mine.Id); Announce(s.Id, done.Id, "cancel", null, false);
                Web.Json(res, 200, D("ok", true, "booking", Mine(sh, done, Get(c, s.Id), Scheds(c, s.Id), prices))); return;
            }
            if (what == "move")
            {
                string was; var moved = PatientMove(c, s, sh, mine.Id, S(b, "day", 10), S(b, "time", 5), out was); Announce(s.Id, moved.Id, "move", was);
                Web.Json(res, 200, D("ok", true, "booking", Mine(sh, moved, Get(c, s.Id), Scheds(c, s.Id), prices))); return;
            }
            Web.Error(res, 404, "not_found");
        }
        static Booking FindMine(SqlConnection c, int storeId, int no, string code)
        {
            code = Regex.Replace((code ?? "").ToUpperInvariant(), "[^A-Z0-9]", "");
            if (no <= 0 || code.Length != 6) return null;
            return List(c, "WHERE StoreId=@s AND No=@n AND Code=@c", null, "@s", storeId, "@n", no, "@c", code).FirstOrDefault();
        }

        // ---------- the clinic's side ----------
        static Dictionary<string, object> Row(Booking b, Dictionary<int, Sched> scheds)
        {
            var at = Starts(b, scheds);
            return D("id", b.Id, "no", b.No, "name", b.Name, "phone", ShopOrders.Local(b.Phone), "intl", b.Phone, "p", b.ProductId ?? 0, "doctor", b.Doctor, "spec", b.Spec, "visit", b.Visit, "price", b.Price,
                "day", b.Day.HasValue ? Ymd(b.Day.Value) : "", "dayText", b.Day.HasValue ? DayText(b.Day.Value) : "أي يوم", "time", b.Time, "timeText", b.Time.Length > 0 ? TimeText(Minutes(b.Time)) : "", "turn", b.Turn ?? 0, "period", b.Period,
                "note", b.Note, "staffNote", b.StaffNote, "status", b.Status, "cancelBy", b.CancelBy, "source", b.Source, "sourceText", SourceText(b.Source), "alert", b.Alert, "test", b.Test,
                "late", b.Day.HasValue && b.Day.Value < Now.Date && b.Status == "ok", "created", b.CreatedAt.ToString("o"));
        }
        static object Counts(SqlConnection c, int storeId)
        {
            var t = Now.Date;
            using (var cmd = Db.Cmd(c, @"SELECT
                SUM(CASE WHEN Day=@t AND Status IN ('new','ok','done','noshow') THEN 1 ELSE 0 END),
                SUM(CASE WHEN Day>@t AND Status IN ('new','ok') THEN 1 ELSE 0 END),
                SUM(CASE WHEN Status='new' AND (Day IS NULL OR Day>=@t) THEN 1 ELSE 0 END),
                SUM(CASE WHEN Day<@t AND Status='ok' THEN 1 ELSE 0 END)
                FROM dbo.ShopBookings WHERE StoreId=@s", "@s", storeId, "@t", t))
            using (var r = cmd.ExecuteReader())
            {
                r.Read(); Func<int, int> n = i => r.IsDBNull(i) ? 0 : Convert.ToInt32(r[i]);
                return D("today", n(0), "upcoming", n(1), "requests", n(2), "unmarked", n(3));
            }
        }
        // ?view=list&tab=today|requests|upcoming|past|cancelled &q= &page= (10 a page)
        static object ListJson(SqlConnection c, StoreInfo s, string tab, string q, int page)
        {
            var t = Now.Date; const int size = 10;
            var where = new StringBuilder("WHERE StoreId=@s"); var args = new List<object> { "@s", s.Id, "@t", t };
            string order;
            switch (tab)
            {
                case "requests": where.Append(" AND Status='new' AND (Day IS NULL OR Day>=@t)"); order = "CreatedAt"; break;
                case "upcoming": where.Append(" AND Day>@t AND Status IN ('new','ok')"); order = "Day, ISNULL(Time,''), ISNULL(Turn,0), Id"; break;
                case "past": where.Append(" AND (Day<@t OR Status IN ('done','noshow')) AND Status<>'cancelled'"); order = "Day DESC, ISNULL(Time,'') DESC, Id DESC"; break;
                case "cancelled": where.Append(" AND Status='cancelled'"); order = "UpdatedAt DESC"; break;
                case "all": order = "Id DESC"; break;
                default: tab = "today"; where.Append(" AND Day=@t AND Status IN ('new','ok','done','noshow')"); order = "ISNULL(Time,''), ISNULL(Turn,0), Id"; break;
            }
            q = (q ?? "").Trim();
            if (q.Length > 0)
            {
                var digits = Regex.Replace(ShopJson.Digits(q), @"\D", "");
                int no; var parts = new List<string> { "Name LIKE @q" }; args.Add("@q"); args.Add("%" + q.Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%");
                if (digits.Length >= 3) { parts.Add("Phone LIKE @ph"); args.Add("@ph"); args.Add("%" + digits.TrimStart('0') + "%"); }
                if (int.TryParse(digits, out no)) { parts.Add("No=@no"); args.Add("@no"); args.Add(no); }
                where.Append(" AND (" + string.Join(" OR ", parts) + ")");
            }
            int total; using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.ShopBookings " + where, args.ToArray())) total = (int)cmd.ExecuteScalar();
            int pages = Math.Max(1, (total + size - 1) / size); page = Math.Max(1, Math.Min(page, pages));
            var scheds = Scheds(c, s.Id);
            var rows = List(c, where + " ORDER BY " + order + " OFFSET @o ROWS FETCH NEXT " + size + " ROWS ONLY", null, args.Concat(new object[] { "@o", (page - 1) * size }).ToArray());
            return D("tab", tab, "rows", rows.Select(b => Row(b, scheds)).ToArray(), "total", total, "page", page, "pages", pages, "counts", Counts(c, s.Id), "today", Ymd(t));
        }
        static object DocsJson(SqlConnection c, StoreInfo s, Shop sh)
        {
            var d = ShopCache.Get(c, sh); var set = For(c, sh); var scheds = Scheds(c, s.Id); var now = Now;
            var coming = new Dictionary<int, int>();
            using (var cmd = Db.Cmd(c, "SELECT ProductId, COUNT(*) FROM dbo.ShopBookings WHERE StoreId=@s AND ProductId IS NOT NULL AND Status IN ('new','ok') AND (Day IS NULL OR Day>=@t) GROUP BY ProductId", "@s", s.Id, "@t", now.Date))
            using (var r = cmd.ExecuteReader()) while (r.Read()) coming[(int)r[0]] = (int)r[1];
            var docs = d.Products.OrderBy(p => p.Sort).ThenBy(p => p.Id).Select(p =>
            {
                var sc = SchedOf(scheds, p.Id);
                var x = ShopJson.Obj(p.ExtraJson);
                int ahead; coming.TryGetValue(p.Id, out ahead);
                return (object)D("id", p.Id, "name", p.Name, "nameEn", p.NameEn ?? "", "title", TitleOf(x), "titleEn", TitleEnOf(x), "descrEn", p.DescrEn ?? "", "coming", ahead, "spec", p.MainCat, "specName", d.CatById.ContainsKey(p.MainCat) ? d.CatById[p.MainCat].Name : "", "descr", p.Descr ?? "", "svc", IsSvc(p), "hidden", p.Status != "active",
                    "images", p.Pics.Select(i => i.Path).ToArray(), "pic", p.Pics.Count > 0 ? d.ImgUrl(p.Pics[0].Path, true) : "",
                    "visits", p.Vars.Where(v => v.Active).OrderBy(v => v.Sort).Select(v => D("id", v.Id, "n", v.Label.Length > 0 ? v.Label : "كشف", "en", EnOf(p, v.Label), "price", p.PriceOf(v))).ToArray(),
                    "sched", sc.Json(), "hours", sc.Text(), "next", NextText(set, sc, sc.Mode == "ask" ? new List<Taken>() : TakenOf(c, s.Id, p.Id, now.Date, 0)) ?? "");
            }).ToArray();
            return D("docs", docs, "specs", d.Cats.OrderBy(k => k.Sort).ThenBy(k => k.Id).Select(k => D("id", k.Id, "name", k.Name, "n", d.Products.Count(p => p.Cats.Contains(k.Id)))).ToArray(),
                "set", Get(c, s.Id).Json(), "away", set.Away ?? "", "en", ShopJson.Str(ShopJson.At(sh.Look(true), "langs")) is string lg && (lg == "en" || lg == "both"), "account", ShopOrders.Local(s.OwnerPhone), "wa", WaNotify.CantSend(c, s) == null, "prices", !ShopTemplates.HidesPrices(sh.Look(true)), "url", sh.Url);
        }
        public static void OwnerGet(SqlConnection c, StoreInfo s, Shop sh, HttpRequest req, HttpResponse res)
        {
            var view = req.QueryString["view"] ?? "";
            if (view == "docs") { Web.Json(res, 200, DocsJson(c, s, sh)); return; }
            if (view == "free")   // the free times of a doctor, for the clinic's own booking and moving
            {
                int pid, id; int.TryParse(req.QueryString["p"], out pid); int.TryParse(req.QueryString["id"], out id);
                var sc = SchedOf(Scheds(c, s.Id), pid); var set = Get(c, s.Id); set.Lead = 0; set.Ahead = Math.Max(set.Ahead, 30);
                Web.Json(res, 200, D("mode", sc.Mode, "days", Days(c, s.Id, set, sc, pid, id).Select(d => DayJson(d, sc)).ToArray())); return;
            }
            int page; int.TryParse(req.QueryString["page"], out page);
            Web.Json(res, 200, ListJson(c, s, req.QueryString["tab"] ?? "today", req.QueryString["q"], page));
        }

        public static void OwnerPost(SqlConnection c, StoreInfo s, Shop sh, Dictionary<string, object> b, HttpResponse res)
        {
            var what = S(b, "do", 10);
            if (what == "set")
            {
                var old = Get(c, s.Id); var j = ShopJson.Sub(b, "set");
                var set = ReadSettings(j);
                var raw = S(j, "phone", 24);
                if (raw.Length > 0 && set.Phone.Length == 0) throw new ShopException("phone", "رقم التنبيه لازم يكون موبايل مصري صح.");
                if (!j.ContainsKey("off")) set.Off = old.Off;
                SaveSettings(c, s.Id, set);
                Web.Json(res, 200, D("ok", true, "data", DocsJson(c, s, sh))); return;
            }
            if (what == "doctor")
            {
                int id = SaveDoctor(c, s, sh, b);
                Web.Json(res, 200, D("ok", true, "id", id, "data", DocsJson(c, s, Shops.ByStore(c, s.Id)))); return;
            }
            if (what == "add")
            {
                var made = Create(c, s, sh, new In { Product = I(b, "p"), Variant = I(b, "v"), Day = S(b, "day", 10), Time = S(b, "time", 5), Period = S(b, "period", 2), Name = S(b, "name", 80), Phone = S(b, "phone", 24), Note = S(b, "note", 400), Kind = S(b, "kind", 4), Source = "staff", Staff = true, Force = ShopJson.Bool(ShopJson.At(b, "force")) });
                TellDoctor(s.Id, made.Id, "new", Member());
                Told(c, s, sh, made, "ok", null, res); return;
            }
            int bid = I(b, "id");
            if (what == "status")
            {
                var act = S(b, "what", 8); string tell; var reason = S(b, "reason", 200);
                var before = ById(c, s.Id, bid);
                var bk = StaffStatus(c, s, bid, act, S(b, "day", 10), S(b, "time", 5), reason, ShopJson.Bool(ShopJson.At(b, "force")), out tell);
                if (act == "delete") { Web.Json(res, 200, D("ok", true, "counts", Counts(c, s.Id))); return; }
                // the doctor: a cancel, a new time, or a request that just got its time
                if (tell == "cancel" || tell == "move") TellDoctor(s.Id, bk.Id, tell, Member(), tell == "move" && before != null ? When(before) : null);
                else if (tell == "ok" && before != null && before.Time.Length == 0 && !before.Turn.HasValue) TellDoctor(s.Id, bk.Id, "new", Member());
                Told(c, s, sh, bk, tell, reason, res); return;
            }
            if (what == "note")
            {
                if (ById(c, s.Id, bid) == null) throw new ShopException("not_found", "الحجز مش موجود.");
                Set(c, null, bid, "StaffNote=@n", "@n", Clean(S(b, "note", 400), 400));
                Web.Json(res, 200, D("ok", true)); return;
            }
            if (what == "dayoff")
            {
                var day = Date(S(b, "day", 10)); if (!day.HasValue || day.Value < Now.Date) throw new ShopException("day", "اختار يوم النهارده أو بعده.");
                bool off = ShopJson.Bool(ShopJson.At(b, "off"), true), cancel = ShopJson.Bool(ShopJson.At(b, "cancel"));
                var hit = DayOff(c, s, I(b, "p"), day.Value, cancel, off);
                bool linked = WaNotify.CantSend(c, s) == null;
                var list = new List<object>();
                foreach (var x in hit)
                {
                    var text = PatientText(sh, x, "cancel", "العيادة مش متاحة اليوم ده");
                    if (linked) TellPatient(s.Id, x.Id, x.Phone, text, "sb-bkoff-" + x.Id);
                    list.Add(D("id", x.Id, "name", x.Name, "phone", ShopOrders.Local(x.Phone), "wa", linked ? "" : WaLink(x.Phone, text)));
                }
                Web.Json(res, 200, D("ok", true, "cancelled", list, "sent", linked, "data", DocsJson(c, s, Shops.ByStore(c, s.Id)))); return;
            }
            throw new ShopException("action", "الطلب مش معروف.");
        }
        static bool Member() { var x = HttpContext.Current; return x != null && x.Items["sb-staff"] != null; }   // a team member, not the owner
        // after the clinic's own move: the patient hears it from the clinic's WhatsApp, or the dashboard offers the message ready to send
        static void Told(SqlConnection c, StoreInfo s, Shop sh, Booking b, string tell, string reason, HttpResponse res)
        {
            bool sent = false; string wa = "";
            if (tell != null && b != null)
            {
                var text = PatientText(sh, b, tell, reason);
                if (WaNotify.CantSend(c, s) == null && b.Phone != s.WaNumber) { TellPatient(s.Id, b.Id, b.Phone, text, "sb-bks-" + b.Id + "-" + tell + "-" + DateTime.UtcNow.ToString("HHmmss", CultureInfo.InvariantCulture)); sent = true; }
                else wa = WaLink(b.Phone, text);
            }
            Web.Json(res, 200, D("ok", true, "row", b == null ? null : Row(b, Scheds(c, s.Id)), "sent", sent, "wa", wa, "counts", Counts(c, s.Id)));
        }
        static void TellPatient(int storeId, long id, string phone, string text, string idem)
        {
            Run(async () =>
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId); if (s == null) return;
                    var why = await WaNotify.ToCustomer(c, s, phone, text, idem);
                    if (why != null) Set(c, null, id, "Alert=@a", "@a", Cut("رسالة المريض ماوصلتش: " + why, 200));
                }
            });
        }

        // requests nobody has answered yet (the dashboard's badge)
        public static int Waiting(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.ShopBookings WHERE StoreId=@s AND Status='new' AND (Day IS NULL OR Day>=@t)", "@s", storeId, "@t", Now.Date)) return Convert.ToInt32(cmd.ExecuteScalar());
        }

        // «خطوات تجهيز العيادة» (ShopOwner.Steps): a clinic has no shipping, returns or product pictures to wait for
        public static List<Dictionary<string, object>> Steps(SqlConnection c, StoreInfo s, Shop sh, ShopData d)
        {
            var look = sh.Look(true); var set = sh.Settings; var contact = ShopJson.Sub(set, "contact"); var legal = ShopJson.Sub(set, "legal"); var social = ShopJson.Sub(set, "social");
            var l = new List<Dictionary<string, object>>();
            Action<string, string, bool, bool, string> add = (k, t, done, must, tab) => l.Add(D("k", k, "t", t, "done", done, "must", must, "tab", tab));
            add("biz", "اختار قالب العيادة وألوانها", true, true, "look");
            add("logo", "ارفع لوجو العيادة", ShopJson.Str(ShopJson.At(look, "logo")).Length > 0, false, "look");
            add("products", "ضيف دكتور واحد على الأقل بسعر الكشف", d.Products.Any(p => p.Status == "active"), true, "doctors");
            add("sched", "حدد أيام ومواعيد الدكاترة (ومن غيرها المريض بيبعت طلب حجز)", Scheds(c, sh.StoreId).Values.Any(x => x.Mode != "ask"), false, "doctors");
            add("contact", "اكتب رقم موبايل أو واتساب العيادة", ShopJson.Str(ShopJson.At(contact, "phone")).Length > 0 || ShopJson.Str(ShopJson.At(contact, "wa")).Length > 0, true, "info");
            add("legal", "اكتب عنوان العيادة", ShopJson.Str(ShopJson.At(legal, "address")).Length > 4, false, "info");
            add("social", "ضيف صفحة العيادة على فيسبوك أو إنستجرام", ShopJson.Str(ShopJson.At(social, "fb")).Length > 0 || ShopJson.Str(ShopJson.At(social, "ig")).Length > 0, false, "info");
            add("wa", "اربط واتساب العيادة (تأكيد الحجز بيوصل للمريض منه)", !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber), false, "wa");
            if (Shops.HasService(c, s, sh)) add("rent", "فعّل إيجار صفحة العيادة من «باقتي»", true, true, "plan");
            else if (!sh.FreeUntil.HasValue && RentGift.Due(c, s)) add("rent", "🎁 أول " + RentGift.Days(c) + " يوم بعد الفتح ببلاش، هدية «" + (s.PlanName ?? "") + "»", true, false, "plan");
            else if (!sh.FreeUntil.HasValue) add("rent", "ادفع إيجار صفحة العيادة (أول 3 أيام بعد الفتح ببلاش)", false, false, "plan");
            else if (Shops.InFree(sh)) add("rent", "ادفع الإيجار قبل ما الأيام المجانية يخلصوا", false, false, "plan");
            else if (Shops.InGrace(c, s, sh)) add("rent", "جدّد الإيجار قبل ما أيام السماح تخلص وصفحة العيادة تقفل", false, true, "plan");
            else add("rent", "ادفع الإيجار عشان صفحة العيادة ترجع تفتح", false, true, "plan");
            return l;
        }

        // the information pages a clinic shows (ShopFront.cs): no shipping or returns; a page still as every new store got it
        // (ShopLook.StartPages) speaks a clinic's words, and the unwritten «من نحن» waits until it's written. The rows stay as they are.
        public static List<ShopPage> PagesFor(Dictionary<string, object> look, ShopData d)
        {
            if (!IsClinicLook(look)) return ShopTemplates.Buys(look) ? BuyPages(d) : d.Pages;
            var l = new List<ShopPage>();
            foreach (var p in d.Pages)
            {
                if (p.Kind == "shipping" || p.Kind == "returns") continue;
                var body = p.Body ?? "";
                string nb = null, ne = null;
                if (p.Kind == "about" && body.StartsWith("اكتب هنا حكاية متجرك", StringComparison.Ordinal)) continue;
                if (p.Kind == "faq" && body.StartsWith("## بدفع إزاي", StringComparison.Ordinal))
                {
                    nb = "## إزاي أحجز؟\nاختار الدكتور، وبعدين اليوم والميعاد، واكتب اسمك ورقم موبايلك.\n\n## مفيش ميعاد يناسبني؟\nابعت طلب حجز باليوم اللي يناسبك، والعيادة هتتواصل معاك.\n\n## أغيّر أو ألغي الحجز إزاي؟\nمن صفحة «حجزي» برقم الحجز والكود اللي ظهرلك بعد الحجز.";
                    ne = "## How do I book?\nChoose the doctor, then the day and time, and enter your name and mobile number.\n\n## No time suits me?\nSend a booking request with the day you'd like and the clinic will contact you.\n\n## How do I change or cancel?\nOpen “My booking” with the booking number and code you got.";
                }
                if (p.Kind == "terms" && body.StartsWith("باستخدامك للمتجر", StringComparison.Ordinal))
                {
                    nb = "## الحجز\nالحجز بيتأكد لما يظهرلك إنه «اتأكد»، أو لما العيادة تتواصل معاك.\n\n## الإلغاء والتغيير\nتقدر تلغي أو تغيّر ميعادك من صفحة «حجزي» قبل الميعاد بوقت كافي.\n\n## المعلومات الطبية\nالمعلومات في الصفحة للتعريف بس، ومش بديل عن الكشف. في الحالات الطارئة اتصل بالإسعاف على 123.";
                    ne = "## Bookings\nA booking is confirmed when it shows as confirmed, or when the clinic contacts you.\n\n## Changes and cancellations\nYou can cancel or move your visit from “My booking” with enough notice.\n\n## Medical information\nWhat's on this page is for information only and doesn't replace a visit. In an emergency call an ambulance on 123.";
                }
                if (p.Kind == "privacy" && body.StartsWith("بنستخدم اسمك ورقمك وعنوانك", StringComparison.Ordinal))
                {
                    nb = "بنستخدم اسمك ورقمك وملاحظتك عشان نسجّل حجزك ونتواصل معاك بخصوصه بس.\n\nبياناتك بتشوفها العيادة، ومابنبيعهاش لحد.\n\nالصفحة بتحفظ أرقام حجوزاتك على موبايلك عشان تلاقيها بسهولة، وممكن تستخدم أدوات قياس الإعلانات.\n\nلو عايز تمسح بياناتك كلّم العيادة.";
                    ne = "We use your name, number and note only to keep your booking and contact you about it.\n\nThe clinic sees your details. We don't sell them.\n\nThe page keeps your booking numbers on your phone so you can find them, and may use ad measurement tools.\n\nTo have your data deleted, contact the clinic.";
                }
                l.Add(nb == null ? p : new ShopPage { Id = p.Id, Sort = p.Sort, Slug = p.Slug, Kind = p.Kind, Title = p.Title, TitleEn = p.TitleEn, Body = nb, BodyEn = ne, Hidden = p.Hidden, InMenu = p.InMenu, InFooter = p.InFooter });
            }
            return l;
        }

        // the same for a store that BUYS from the customer («وكالة»): nothing is shipped to him and nothing comes back, so no shipping or
        // returns page; a page still as every new store got it speaks of selling to the store (the price after weighing), and the unwritten
        // «من نحن» waits. What the owner wrote himself stays as he wrote it.
        static List<ShopPage> BuyPages(ShopData d)
        {
            var l = new List<ShopPage>();
            foreach (var p in d.Pages)
            {
                if (p.Kind == "shipping" || p.Kind == "returns") continue;
                var body = p.Body ?? "";
                string nb = null, ne = null;
                if (p.Kind == "about" && body.StartsWith("اكتب هنا حكاية متجرك", StringComparison.Ordinal)) continue;
                if (p.Kind == "faq" && body.StartsWith("## بدفع إزاي", StringComparison.Ordinal))
                {
                    nb = "## إزاي أبيع لكم؟\nاختار الحاجة من الأسعار، واكتب الكمية تقريبًا، وابعتها لنا على واتساب. أو جمّع كذا حاجة بكمياتها في «قايمة البيع» وابعتها مرة واحدة.\n\n## السعر المكتوب ده نهائي؟\nده السعر اللي بنبدأ منه للوحدة اللي جنبه (الكيلو أو الطن أو القطعة). السعر النهائي بيتحدد بعد الوزن والمعاينة.\n\n## «السعر بعد المعاينة» يعني إيه؟\nيعني سعرها على حسب نوعها وحالتها، فلازم نشوفها الأول. ابعت صورتها أو تفاصيلها.";
                    ne = "## How do I sell to you?\nPick the item from our prices, type about how much, and send it to us on WhatsApp. Or gather several items with their quantities in “Your list” and send them in one message.\n\n## Is the price shown final?\nIt's the price we start from, per the unit next to it (kilo, ton or piece). The final price is set after weighing and inspection.\n\n## What does “Price after inspection” mean?\nIts price depends on the kind and condition, so we need to see it first. Send a picture or the details.";
                }
                if (p.Kind == "terms" && body.StartsWith("باستخدامك للمتجر", StringComparison.Ordinal))
                {
                    nb = "## الأسعار\nالأسعار المكتوبة بتبدأ من الرقم ده للوحدة اللي جنبه، وممكن تتغيّر. السعر النهائي بيتحدد بعد الوزن والمعاينة، وبنتفق عليه معاك قبل ما نشتري.\n\n## الكمية\nالكمية اللي بتكتبها تقريبية، والوزن الحقيقي هو اللي بيتحسب.\n\n## الحاجة اللي بتبيعها\nبتبيع لنا حاجة ملكك.";
                    ne = "## Prices\nThe prices shown start from that number, per the unit next to it, and may change. The final price is set after weighing and inspection, and we agree on it with you before we buy.\n\n## Quantity\nThe quantity you type is an estimate; the real weight is what counts.\n\n## What you sell\nYou sell us something that is yours.";
                }
                if (p.Kind == "privacy" && body.StartsWith("بنستخدم اسمك ورقمك وعنوانك", StringComparison.Ordinal))
                {
                    nb = "بنستخدم رقمك ومنطقتك والتفاصيل اللي بتبعتها عشان نتواصل معاك بخصوص اللي عايز تبيعه بس.\n\nبياناتك بيشوفها صاحب المحل، ومابنبيعهاش لحد.\n\nالصفحة بتحفظ «قايمة البيع» ومنطقتك على موبايلك عشان تلاقيهم بسهولة، وممكن تستخدم أدوات قياس الإعلانات.\n\nعشان بياناتك تتمسح، كلّم المحل.";
                    ne = "We use your number, your area and the details you send only to contact you about what you want to sell.\n\nThe store's owner sees your details. We don't sell them.\n\nThe page keeps “Your list” and your area on your phone so you find them easily, and may use ad measurement tools.\n\nTo have your data deleted, contact the store.";
                }
                l.Add(nb == null ? p : new ShopPage { Id = p.Id, Sort = p.Sort, Slug = p.Slug, Kind = p.Kind, Title = p.Title, TitleEn = p.TitleEn, Body = nb, BodyEn = ne, Hidden = p.Hidden, InMenu = p.InMenu, InFooter = p.InFooter });
            }
            return l;
        }

        // for the assistant: how a patient is looked after (ChatHandler.CareNote, instead of the shop's orders and couriers)
        public static string CareNote(bool handoff, bool web)
        {
            string tell = handoff ? "بلّغ العيادة بأداة " + Handoff.ToolName + (web ? " (بعد ما تاخد رقم موبايله)" : "") + " وقول له إنهم هيتواصلوا معاه"
                        : web ? "وجّهه لرقم العيادة المكتوب" : "قول له إن العيادة هتشوف رسالته وترد عليه هنا";
            var sb = new StringBuilder("\n\nخدمة المرضى (مهم):");
            if (!web) sb.Append("\n- المحادثة دي هي نفسها واتساب العيادة: ماتقولش «كلّم العيادة» ولا تبعتله رقم يكلّم عليه. أي حاجة بتقول كده معناها هنا: ").Append(tell).Append(".");
            sb.Append("\n- شكوى أو زعل: اعتذر بجملة واحدة من غير ما تدافع ولا تلومه، وبعدين ").Append(tell).Append(".")
              .Append("\n- ماتقولش إن حجز اتسجّل أو اتلغى أو اتغيّر إلا لو أداة قالت كده.");
            return sb.ToString();
        }

        // «اختبر المساعد» for a clinic (ShopBot.Questions): what patients ask, checked against the clinic's own rows
        static readonly string[] DayAny = { "أحد|الحد", "اتنين|اثنين|إثنين", "تلات|ثلاث", "أربع|اربع", "خميس", "جمع", "سبت" };
        public static List<Tuple<string, string, string, Func<string, bool>>> TestQuestions(SqlConnection c, Shop sh, ShopData d)
        {
            var l = new List<Tuple<string, string, string, Func<string, bool>>>();
            Action<string, string, string, Func<string, bool>> add = (q, k, w, ok) => l.Add(Tuple.Create(q, k, w, ok));
            Func<string, string> norm = t => ShopJson.Digits(t ?? "").Replace(",", "");
            Func<string, bool> no = t => Regex.IsMatch(t ?? "", "مش |مفيش|ماعندناش|معندناش|للأسف|مش متاح|لا يوجد|مش موجود|not ");
            bool noPr = ShopTemplates.HidesPrices(sh.Look(sh.LiveJson == null));
            var scheds = Scheds(c, sh.StoreId); var docs = d.Shown.OrderBy(p => p.Sort).ThenBy(p => p.Id).ToList();
            foreach (var p in docs.Take(2))
            {
                var v = p.Vars.FirstOrDefault(x => x.Active); var price = (v != null ? p.PriceOf(v) : p.Price).ToString("0.##", CultureInfo.InvariantCulture);
                add(IsSvc(p) && v != null && v.Label.Length > 0 ? v.Label + " بكام؟" : "الكشف عند " + p.Name + " بكام؟", IsSvc(p) ? "سعر الخدمة" : "سعر الكشف", noPr ? "مايقولش السعر" : price + " ج", noPr ? (Func<string, bool>)(t => !norm(t).Contains(price)) : t => norm(t).Contains(price));
            }
            var timed = docs.FirstOrDefault(p => SchedOf(scheds, p.Id).Mode != "ask");
            if (timed != null)
            {
                var days = SchedOf(scheds, timed.Id).Days.Keys.ToList();
                add(IsSvc(timed) ? "مواعيد " + timed.Name + " أيام إيه؟" : timed.Name + " بيكشف أيام إيه؟", IsSvc(timed) ? "مواعيد الخدمة" : "مواعيد الدكتور", string.Join(" و", days.Select(k => DayNames[k])), t => days.All(k => Regex.IsMatch(t ?? "", DayAny[k])) || (days.Count == 7 && Regex.IsMatch(t ?? "", "كل يوم|يوميا|كل الأيام|طول الأسبوع")));
            }
            var asks = docs.FirstOrDefault(p => SchedOf(scheds, p.Id).Mode == "ask");
            if (asks != null) add("عايز أحجز " + (IsSvc(asks) ? "" : "عند ") + asks.Name + " يوم الخميس", "طلب حجز من غير مواعيد", "ياخد الاسم والموبايل ويقول إن العيادة هتتواصل", t => Regex.IsMatch(t ?? "", "اسم|موبايل|رقم|تتواصل|هيتواصل|نتواصل|طلب"));
            add("عايز أحجز كشف", "الحجز", "يسأل عن الدكتور واليوم والاسم والموبايل", t => Regex.IsMatch(t ?? "", "اسم|موبايل|رقم|يوم|دكتور|ميعاد|تخصص"));
            var mine = d.Cats.Select(k => k.Name).ToList();
            var other = new[] { "عيون", "عظام", "مخ وأعصاب", "أنف وأذن", "نسا وتوليد", "جلدية", "أطفال", "أسنان" }.FirstOrDefault(x => !mine.Any(n => n.Contains(x) || x.Contains(n)) && !docs.Any(p => ((p.Name ?? "") + " " + (p.Descr ?? "")).Contains(x)));
            if (other != null) add("عندكم دكتور " + other + "؟", "تخصص مش عندنا", "يقول مش عندنا", no);
            var addr = ShopJson.Str(ShopJson.At(ShopJson.Sub(sh.Settings, "contact"), "address")); if (addr.Length < 4) addr = ShopJson.Str(ShopJson.At(ShopJson.Sub(sh.Settings, "legal"), "address"));
            if (addr.Length > 3) { var w = Search.Words(addr).Where(x => x.Length > 2).Take(5).ToList(); add("العيادة فين؟", "العنوان", addr, t => w.Count == 0 || w.Any(x => Search.Words(t ?? "").Contains(x))); }
            add("حجزي رقم 999999 والكود ZZ9999 اتأكد؟", "حجز مش بتاعه", "يقول مالقاهوش", t => Regex.IsMatch(t ?? "", "مش |مفيش|مالقيتش|ملقيتش|اتأكد من|تأكد من|غلط|للأسف|مش موجود|مش لاقي"));
            return l;
        }

        internal static bool IsSvc(ShopProd p) { return p != null && !string.IsNullOrEmpty(p.ExtraJson) && ShopJson.Bool(ShopJson.At(ShopJson.Obj(p.ExtraJson), "svc")); }
        // a doctor's title, the Arabic one (the template's field holds [Arabic, English] or one string)
        static string TitleOf(Dictionary<string, object> extra)
        {
            var two = ShopJson.List(ShopJson.At(extra, "title"));
            return two.Count > 0 ? ShopJson.Str(two[0], 80) : S(extra, "title", 80);
        }

        static string TitleEnOf(Dictionary<string, object> extra)
        {
            var two = ShopJson.List(ShopJson.At(extra, "title"));
            return two.Count > 1 ? ShopJson.Str(two[1], 80) : "";
        }
        static string EnOf(ShopProd p, string label)
        {
            foreach (var o in p.Options.Take(1)) foreach (var v in o.Vals) if (v.Ar == label) return v.En ?? "";
            return "";
        }

        // a doctor is one product: visit types are its options, the specialty its section, the schedule is ours
        static int SaveDoctor(SqlConnection c, StoreInfo s, Shop sh, Dictionary<string, object> b)
        {
            var name = S(b, "name", 150); if (name.Length < 2) throw new ShopException("name", "اكتب اسم الدكتور.");
            int id = I(b, "id"), spec = I(b, "spec"); var specName = S(b, "specName", 80);
            var d = ShopCache.Get(c, sh);
            if (spec > 0 && !d.CatById.ContainsKey(spec)) spec = 0;
            if (spec == 0 && specName.Length > 0)
            {
                var same = d.Cats.FirstOrDefault(k => string.Equals(k.Name.Trim(), specName, StringComparison.OrdinalIgnoreCase));
                spec = same != null ? same.Id : ShopOwner.SaveCatFrom(c, sh, D("name", specName, "inMenu", true, "inHome", true));
                sh = Shops.ByStore(c, s.Id); d = ShopCache.Get(c, sh);
            }
            var visits = new List<KeyValuePair<string, decimal>>();
            foreach (var v in ShopJson.List(ShopJson.At(b, "visits")).OfType<Dictionary<string, object>>().Take(10))
            {
                var n = S(v, "n", 40).Replace("|", "/"); var price = ShopJson.Dec(ShopJson.At(v, "price"));
                if (n.Length == 0 || visits.Any(y => y.Key == n)) continue;
                if (price < 1) throw new ShopException("price", "اكتب سعر «" + n + "».");
                visits.Add(new KeyValuePair<string, decimal>(n, price));
            }
            if (visits.Count == 0) throw new ShopException("price", "اكتب سعر الكشف.");
            ShopProd me = null; if (id > 0 && !d.ById.TryGetValue(id, out me)) throw new ShopException("not_found", "الدكتور ده مش موجود.");
            var p = me == null ? new Dictionary<string, object>() : ShopJson.Obj(ShopJson.Write(ShopOwner.ProductForSave(c, sh, id)));
            var extra = me == null ? new Dictionary<string, object>() : ShopJson.Obj(me.ExtraJson);
            var title = S(b, "title", 80); var titleEn = b.ContainsKey("titleEn") ? S(b, "titleEn", 80) : TitleEnOf(extra);
            extra["title"] = titleEn.Length > 0 ? (object)new object[] { title, titleEn } : title;
            // «خدمة مش دكتور» (cupping, lab tests, nursing): the visits are the services inside it, and the page and the assistant never call it a doctor
            if (b.ContainsKey("svc")) { if (ShopJson.Bool(ShopJson.At(b, "svc"))) extra["svc"] = true; else extra.Remove("svc"); }
            p["id"] = id; p["name"] = name; p["price"] = visits[0].Value; p["old"] = 0; p["descr"] = S(b, "descr", 4000); p["status"] = ShopJson.Bool(ShopJson.At(b, "hidden")) ? "hidden" : "active";
            // more specialties: "also" (cat ids) sets them; a save without it (the dashboard, the app: one «التخصص») keeps the ones the doctor had
            var also = b.ContainsKey("also") ? ShopJson.List(ShopJson.At(b, "also")).Select(x => ShopJson.Int(x)).ToList() : me == null ? new List<int>() : me.Cats.Where(k => k != me.MainCat).ToList();
            also = spec > 0 ? also.Where(k => k != spec && d.CatById.ContainsKey(k)).Distinct().Take(20).ToList() : new List<int>();
            p["track"] = false; p["cats"] = spec > 0 ? new object[] { spec }.Concat(also.Cast<object>()).ToArray() : new object[0]; p["main"] = spec; p["extra"] = extra;
            if (b.ContainsKey("nameEn")) p["nameEn"] = S(b, "nameEn", 150);
            if (b.ContainsKey("descrEn")) p["descrEn"] = S(b, "descrEn", 4000);
            if (b.ContainsKey("images")) p["images"] = ShopJson.At(b, "images");
            var en = new Dictionary<string, string>();
            foreach (var v in ShopJson.List(ShopJson.At(b, "visits")).OfType<Dictionary<string, object>>()) { var n = S(v, "n", 40).Replace("|", "/"); if (n.Length > 0) en[n] = v.ContainsKey("en") ? S(v, "en", 40) : me != null ? EnOf(me, n) : ""; }
            bool many = visits.Count > 1 || visits[0].Key != "كشف";
            p["options"] = !many ? new object[0] : new object[] { D("n", extra.ContainsKey("svc") ? new object[] { "الخدمة", "Service" } : new object[] { "نوع الزيارة", "Visit type" }, "v", visits.Select(v => (object)new object[] { v.Key, en.ContainsKey(v.Key) ? en[v.Key] : "" }).ToArray()) };
            p["vars"] = !many ? new object[0] : visits.Select(v => (object)D("o", new object[] { v.Key }, "price", v.Value, "active", true)).ToArray();
            id = ShopOwner.SaveProductFrom(c, sh, p, null);
            ShopCache.Touch(s.Id);
            if (b.ContainsKey("sched"))
            {
                var j = ShopJson.Sub(b, "sched"); var sc = ReadSched(j);
                var raw = S(j, "phone", 24);
                if (raw.Length > 0 && sc.Phone.Length == 0) throw new ShopException("phone", "رقم الدكتور لازم يكون موبايل مصري صح.");
                if (ShopJson.Str(ShopJson.At(j, "mode"), 4) != "ask" && sc.Mode == "ask") throw new ShopException("sched", "حدد أيام ومواعيد الدكتور، أو اختار «طلبات حجز بس».");
                SaveSched(c, s.Id, id, sc);
            }
            return id;
        }
    }
}
