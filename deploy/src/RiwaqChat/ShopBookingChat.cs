// «العيادة»: the assistant on the clinic's page, its WhatsApp and the other channels. It reads the doctors and the free times,
// books, cancels and moves through the same rules as the page (ShopBooking.cs). No products, cart or orders here.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static partial class ShopBooking
    {
        const string TDocs = "clinic_doctors", TTimes = "clinic_times", TBook = "clinic_book", TMine = "clinic_bookings", TChange = "clinic_change";

        // a booking takes the doctors, the times, the booking, then the answer; a taken time or a question back needs one or two more (ChatHandler.ToolLoop)
        public const int ChatRounds = 7;
        public static bool Books(List<ChatHandler.ExtraTool> extra) { return extra != null && extra.Any(x => x.Def.Name == TBook); }

        // phone: the patient's own number when the channel proves it (WhatsApp)
        public static string BotPrompt(SqlConnection c, StoreInfo s, Shop sh, ShopData d, string phone)
        {
            var sb = new StringBuilder();
            var contact = ShopJson.Sub(sh.Settings, "contact"); var now = Now;
            sb.Append("\n\nده موقع عيادة (مش متجر): «").Append(sh.Name).Append("»، ولينك الحجز ").Append(sh.Url).Append("\n");
            sb.Append("النهارده ").Append(DayText(now.Date)).Append(" (").Append(Ymd(now.Date)).Append(")، والساعة ").Append(TimeText(now.Hour * 60 + now.Minute)).Append(" بتوقيت القاهرة.\n");
            var specs = d.Cats.Where(d.CatShown).Select(k => k.Name).Take(30).ToList();
            if (specs.Count > 0) sb.Append("التخصصات: ").Append(string.Join("، ", specs)).Append("\n");
            int svcs = d.Shown.Count(IsSvc), people = d.Shown.Count() - svcs;
            if (svcs == 0 || people > 0) sb.Append("عدد الدكاترة: ").Append(people).Append("\n");
            if (svcs > 0) sb.Append("وفيه خدمات بتتحجز من غير دكتور بالاسم: ").Append(string.Join("، ", d.Shown.Where(IsSvc).Select(p => p.Name).Take(30))).Append("\n");
            foreach (var kv in new[] { new[] { "address", "العنوان" }, new[] { "phone", "التليفون" }, new[] { "wa", "الواتساب" }, new[] { "hours", "مواعيد العيادة" } })
            {
                var v = ShopJson.Str(ShopJson.At(contact, kv[0]), 200);
                if (v.Length > 0) sb.Append(kv[1]).Append(": ").Append(v).Append("\n");
            }
            sb.Append("قواعد العيادة:\n").Append(svcs == 0 ? "" : "- اللي اسمه «خدمة رقم» في " + TDocs + " خدمة مش دكتور: رقمها هو doctor في باقي الأدوات، والخدمة اللي جواها هي visit. ماتقولش عليها «دكتور» ولا «كشف»، قول اسم الخدمة.\n")
              .Append("- قول «العيادة» و«حضرتك»، وماتقولش أبدًا «متجر» ولا «محل» ولا «طلب شراء» ولا «أوردر» ولا «سلة» ولا «منتج».\n")
              .Append("- الدكاترة والتخصصات والأسعار من أداة ").Append(TDocs).Append(" بس، والمواعيد الفاضية من ").Append(TTimes).Append(" بس. ماتألّفش دكتور ولا ميعاد ولا سعر.\n")
              .Append("- للحجز اعرف: التخصص أو الدكتور، واليوم، والميعاد (لو الدكتور بالميعاد)، واسم المريض")
              .Append(phone != null ? " (رقمه معروف من الواتساب)" : "، ورقم موبايله (واتساب)").Append(". سؤال أو اتنين في الرسالة. لما تعرفهم نادي ").Append(TBook).Append(" على طول.\n")
              .Append("- لو الدكتور من غير مواعيد، أو اليوم مليان أو إجازة، أو مفيش ميعاد يناسبه: سجّل طلب حجز (نادي ").Append(TBook).Append(" من غير time) وقول إن العيادة هتكلمه تأكد الميعاد.\n")
              .Append("- ماتقولش «اتأكد» إلا لو الأداة قالت إنه اتأكد. ادّي المريض رقم الحجز والكود ولينك حجزه زي ما الأداة رجّعتهم.\n")
              .Append("- لو عايز يلغي أو يغيّر ميعاده: ").Append(TMine).Append(" وبعدين ").Append(TChange).Append(".\n")
              .Append("- ماتشخّصش ولا توصف دوا ولا علاج. في أعراض خطيرة (ألم في الصدر، صعوبة تنفس، نزيف شديد، إغماء، علامات جلطة) قوله يتصل بالإسعاف 123 أو يروح أقرب طوارئ فورًا.\n")
              .Append("- بيانات أي مريض وحجزه ماتتقالش لحد غيره.");
            return sb.ToString();
        }

        static JsonElement J(object o) { return JsonSerializer.SerializeToElement(o); }
        static ChatHandler.ExtraTool Make(string name, string about, Dictionary<string, JsonElement> props, List<string> required, Func<ToolUseBlock, string> run)
        {
            return new ChatHandler.ExtraTool
            {
                Def = new Tool { Name = name, Description = about, InputSchema = new InputSchema { Properties = props, Required = required } },
                Run = tu =>
                {
                    try { return Task.FromResult(run(tu)); }
                    catch (ShopException ex) { return Task.FromResult(ex.Message); }
                    catch (Exception ex) { Log.Error(ex); return Task.FromResult("حصلت مشكلة في الحجز. اعتذر للمريض وقوله يكلّم العيادة."); }
                },
            };
        }
        static string A(ToolUseBlock tu, string n) { return ChatHandler.Arg(tu, n) ?? ""; }
        static int N(ToolUseBlock tu, string n) { return ShopJson.Int(A(tu, n)); }

        public static List<ChatHandler.ExtraTool> BotTools(int storeId, string phone, string ip, bool preview, string channel)
        {
            Func<Func<SqlConnection, StoreInfo, Shop, ShopData, string>, string> with = f =>
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId); var sh = ShopBot.For(c, s, preview);
                    if (sh == null) return "صفحة الحجز مقفولة دلوقتي. قول للمريض يكلّم العيادة.";
                    var d = ShopCache.Get(c, sh);
                    return d == null ? "صفحة الحجز مقفولة دلوقتي." : f(c, s, sh, d);
                }
            };
            var source = channel == "wa" || channel == "fb" || channel == "ig" || channel == "tg" ? channel : "chat";
            var list = new List<ChatHandler.ExtraTool>();

            list.Add(Make(TDocs, "دكاترة العيادة: التخصص والسعر والمواعيد وأقرب ميعاد.",
                new Dictionary<string, JsonElement> { ["query"] = J(new { type = "string", description = "اسم دكتور أو تخصص. سيبها فاضية عشان الكل." }) }, new List<string>(),
                tu => with((c, s, sh, d) =>
                {
                    var q = A(tu, "query").Trim();
                    var docs = d.Shown.OrderBy(p => p.Sort).ThenBy(p => p.Id).ToList();
                    if (q.Length > 0)
                    {
                        var found = docs.Where(p => p.Name.Contains(q) || p.Vars.Any(v => v.Active && v.Label.Contains(q)) || p.Cats.Any(k => d.CatById.ContainsKey(k) && d.CatById[k].Name.Contains(q))).ToList();
                        if (found.Count == 0) found = d.Find(q, 8);
                        if (found.Count > 0) docs = found;
                    }
                    if (docs.Count == 0) return "مفيش دكاترة متسجلين لسه.";
                    var set = For(c, sh); var scheds = Scheds(c, s.Id); var prices = !ShopTemplates.HidesPrices(sh.Look(sh.LiveJson == null)); var sb = new StringBuilder();
                    foreach (var p in docs.Take(25))
                    {
                        var sc = SchedOf(scheds, p.Id); var x = ShopJson.Obj(p.ExtraJson); var title = ShopJson.Str(ShopJson.At(x, "title"), 80);
                        sb.Append(IsSvc(p) ? "خدمة رقم " : "دكتور رقم ").Append(p.Id).Append(": ").Append(p.Name);
                        if (title.Length > 0) sb.Append("، ").Append(title);
                        if (d.CatById.ContainsKey(p.MainCat)) sb.Append(IsSvc(p) ? "، قسم " : "، تخصص ").Append(d.CatById[p.MainCat].Name);
                        sb.Append(IsSvc(p) ? ". الخدمات: " : ". الزيارات: ").Append(string.Join("، ", p.Vars.Where(v => v.Active).Select(v => (v.Label.Length > 0 ? v.Label : "كشف") + (prices ? " " + ShopOrders.Money(p.PriceOf(v)) : ""))));
                        if (sc.Mode == "ask") sb.Append(". مفيش مواعيد على الموقع: الحجز بطلب والعيادة بتأكد.");
                        else
                        {
                            sb.Append(". ").Append(sc.Mode == "turn" ? "بالدور" : "بالميعاد").Append("، ").Append(sc.Text());
                            var next = NextText(set, sc, TakenOf(c, s.Id, p.Id, Now.Date, 0));
                            sb.Append(". أقرب ميعاد: ").Append(next ?? "مفيش ميعاد فاضي الأيام الجاية (ينفع طلب حجز)");
                        }
                        if (!string.IsNullOrEmpty(p.Descr)) sb.Append(". ").Append(Cut(p.Descr.Replace("\n", " "), 160));
                        sb.Append('\n');
                    }
                    return sb.ToString();
                })));

            list.Add(Make(TTimes, "المواعيد الفاضية لدكتور: يوم معيّن، أو الأيام الجاية.",
                new Dictionary<string, JsonElement> { ["doctor"] = J(new { type = "integer", description = "رقم الدكتور من " + TDocs }), ["date"] = J(new { type = "string", description = "اليوم yyyy-MM-dd لو المريض حدده." }) }, new List<string> { "doctor" },
                tu => with((c, s, sh, d) =>
                {
                    ShopProd p; if (!d.ById.TryGetValue(N(tu, "doctor"), out p) || !p.Shown) return "الدكتور ده مش موجود. شوف " + TDocs + ".";
                    var set = For(c, sh); var sc = SchedOf(Scheds(c, s.Id), p.Id);
                    if (sc.Mode == "ask") return p.Name + " من غير مواعيد على الموقع: سجّل طلب حجز باليوم اللي يناسبه، والعيادة هتأكد معاه.";
                    var all = Days(c, s.Id, set, sc, p.Id); var one = Date(A(tu, "date"));
                    var show = one.HasValue ? all.Where(x => x.Day == one.Value).ToList() : all.Where(x => x.State == "open").Take(6).ToList();
                    if (show.Count == 0) return one.HasValue ? "اليوم ده برّه مواعيد الحجز (لحد " + set.Ahead + " يوم قدام)." : "مفيش ميعاد فاضي الأيام الجاية. ينفع طلب حجز.";
                    var sb = new StringBuilder(p.Name + ":\n");
                    foreach (var x in show)
                    {
                        sb.Append(DayText(x.Day)).Append(" (").Append(Ymd(x.Day)).Append("): ");
                        if (x.State == "open") sb.Append(sc.Mode == "turn" ? "متاح، الدور الجاي " + x.Turn + " (" + x.Hours + ")" : string.Join("، ", x.Times.Take(40).Select(t => TimeText(t) + " [" + Hm(t) + "]")));
                        else sb.Append(x.State == "full" ? "مليان" : x.State == "closed" ? "العيادة إجازة" : x.State == "off" ? IsSvc(p) ? "مفيش مواعيد" : "مش من أيام الدكتور" : "المواعيد خلصت").Append(x.State == "closed" ? "" : " (ينفع طلب حجز)");
                        sb.Append('\n');
                    }
                    return sb.ToString();
                })));

            var bookProps = new Dictionary<string, JsonElement>
            {
                ["doctor"] = J(new { type = "integer", description = "رقم الدكتور من " + TDocs }),
                ["visit"] = J(new { type = "string", description = "نوع الزيارة زي ما في القايمة (كشف، استشارة...)." }),
                ["date"] = J(new { type = "string", description = "اليوم yyyy-MM-dd." }),
                ["time"] = J(new { type = "string", description = "الميعاد HH:mm من " + TTimes + ". سيبه فاضي للدور أو لطلب حجز." }),
                ["period"] = J(new { type = "string", @enum = new[] { "am", "pm" }, description = "في طلب الحجز: الصبح ولا بالليل، لو قال." }),
                ["name"] = J(new { type = "string", description = "اسم المريض." }),
                ["note"] = J(new { type = "string", description = "أي ملاحظة قالها." }),
            };
            var bookReq = new List<string> { "doctor", "name" };
            if (phone == null) { bookProps["phone"] = J(new { type = "string", description = "رقم موبايل المريض (واتساب) زي ما كتبه." }); bookReq.Add("phone"); }
            list.Add(Make(TBook, "يسجّل حجز (بميعاد أو دور) أو طلب حجز، ويبلّغ العيادة.", bookProps, bookReq,
                tu => with((c, s, sh, d) =>
                {
                    ShopProd p; if (!d.ById.TryGetValue(N(tu, "doctor"), out p) || !p.Shown) return "الدكتور ده مش موجود. شوف " + TDocs + ".";
                    var ph = phone ?? A(tu, "phone");
                    if (!Web.Allow("bk-chat:" + s.Id + ":" + (phone ?? ip), 8, TimeSpan.FromHours(1))) return "حجوزات كتير من نفس المحادثة. قوله يكلّم العيادة.";
                    var want = A(tu, "visit").Trim();
                    var v = p.Vars.FirstOrDefault(y => y.Active && want.Length > 0 && (y.Label == want || (y.Label.Length == 0 && want == "كشف")));
                    // inside a service card the visits differ in what they are and cost: a name that doesn't match is never booked as the first one
                    if (v == null && IsSvc(p) && p.Vars.Count(y => y.Active) > 1)
                    {
                        var near = want.Length > 1 ? p.Vars.Where(y => y.Active && (y.Label.Contains(want) || want.Contains(y.Label))).ToList() : new List<ShopVar>();
                        if (near.Count != 1) return "حدد الخدمة (visit) بالاسم زي ما هو: " + string.Join("، ", p.Vars.Where(y => y.Active).Select(y => y.Label)) + ".";
                        v = near[0];
                    }
                    v = v ?? p.Vars.FirstOrDefault(y => y.Active);
                    var sc = SchedOf(Scheds(c, s.Id), p.Id); var time = A(tu, "time").Trim(); var date = A(tu, "date").Trim();
                    var kind = sc.Mode == "time" && time.Length > 0 ? "time" : sc.Mode == "turn" && date.Length > 0 ? "turn" : "ask";
                    if (kind == "turn")
                    {
                        var day = Date(date);
                        if (day.HasValue) { var st = StateOf(For(c, sh), sc, TakenOf(c, s.Id, p.Id, Now.Date, 0), day.Value, Now); if (st.State != "open") kind = "ask"; }
                    }
                    if (kind == "ask" && sc.Mode == "time" && date.Length > 0)
                    {
                        var day = Date(date);
                        if (day.HasValue) { var st = StateOf(For(c, sh), sc, TakenOf(c, s.Id, p.Id, Now.Date, 0), day.Value, Now); if (st.State == "open" && time.Length == 0 && string.IsNullOrEmpty(A(tu, "note"))) return "فيه مواعيد فاضية اليوم ده: " + string.Join("، ", st.Times.Take(30).Select(t => TimeText(t) + " [" + Hm(t) + "]")) + ". خلّيه يختار ميعاد. ولو مفيش واحد يناسبه اكتب ده في note ونادي الأداة تاني."; }
                    }
                    var made = Create(c, s, sh, new In { Product = p.Id, Variant = v == null ? 0 : v.Id, Day = date.Length == 0 ? null : date, Time = time, Period = A(tu, "period"), Kind = kind, Name = A(tu, "name"), Phone = ph, Note = A(tu, "note"), Source = source, Ip = ip, Test = preview });
                    Announce(s.Id, made.Id, "new", null, !(source == "wa"));   // on WhatsApp the reply itself is the confirmation
                    return (made.Status == "ok" ? "✅ اتأكد الحجز." : "📩 اتسجّل طلب الحجز، والعيادة هتتواصل معاه تأكد الميعاد.")
                        + " رقم الحجز " + made.No + "، الكود " + made.Code + ". " + made.Doctor + "، " + made.Visit + "، " + When(made) + ".\nلينك الحجز (يلغي أو يغيّر منه): " + Link(sh, made);
                })));

            var findProps = new Dictionary<string, JsonElement>();
            var findReq = new List<string>();
            if (phone == null)
            {
                findProps["number"] = J(new { type = "integer", description = "رقم الحجز." }); findProps["code"] = J(new { type = "string", description = "كود الحجز (6 حروف وأرقام)." });
                findReq.Add("number"); findReq.Add("code");
            }
            list.Add(Make(TMine, phone != null ? "حجوزات المريض ده (رقمه معروف)." : "تفاصيل حجز برقمه وكوده. اطلبهم من المريض.", findProps, findReq,
                tu => with((c, s, sh, d) =>
                {
                    List<Booking> l;
                    if (phone != null) l = List(c, "WHERE StoreId=@s AND Phone=@p AND (Day IS NULL OR Day>=@t) AND Status IN ('new','ok') ORDER BY Day, Time", null, "@s", s.Id, "@p", ShopOrders.Mobile(phone) ?? phone, "@t", Now.Date);
                    else
                    {
                        if (!Web.Allow("bk-find:" + s.Id + ":" + ip, 20, TimeSpan.FromMinutes(30))) return "محاولات كتير. قوله يكلّم العيادة.";
                        var one = FindMine(c, s.Id, N(tu, "number"), A(tu, "code")); l = one == null ? new List<Booking>() : new List<Booking> { one };
                    }
                    if (l.Count == 0) return phone != null ? "مفيش حجز مفتوح على رقمه. لو حجز برقم تاني، يفتح لينك الحجز اللي وصله." : "مفيش حجز بالرقم والكود دول.";
                    return string.Join("\n", l.Take(8).Select(b => "حجز " + b.No + ": " + b.Doctor + "، " + b.Visit + "، " + When(b) + "، " + StatusText(b)));
                })));

            var chProps = new Dictionary<string, JsonElement>
            {
                ["action"] = J(new { type = "string", @enum = new[] { "cancel", "move" } }),
                ["number"] = J(new { type = "integer", description = "رقم الحجز." }),
                ["date"] = J(new { type = "string", description = "لليوم الجديد yyyy-MM-dd." }),
                ["time"] = J(new { type = "string", description = "للميعاد الجديد HH:mm." }),
            };
            var chReq = new List<string> { "action", "number" };
            if (phone == null) { chProps["code"] = J(new { type = "string", description = "كود الحجز." }); chReq.Add("code"); }
            list.Add(Make(TChange, "يلغي حجز المريض أو يغيّر ميعاده، بعد ما يأكد إنه عايز كده.", chProps, chReq,
                tu => with((c, s, sh, d) =>
                {
                    Booking b;
                    if (phone != null) b = List(c, "WHERE StoreId=@s AND No=@n AND Phone=@p", null, "@s", s.Id, "@n", N(tu, "number"), "@p", ShopOrders.Mobile(phone) ?? phone).FirstOrDefault();
                    else
                    {
                        if (!Web.Allow("bk-find:" + s.Id + ":" + ip, 20, TimeSpan.FromMinutes(30))) return "محاولات كتير. قوله يكلّم العيادة.";
                        b = FindMine(c, s.Id, N(tu, "number"), A(tu, "code"));
                    }
                    if (b == null) return "مفيش حجز بالبيانات دي.";
                    if (A(tu, "action") == "cancel")
                    {
                        var done = PatientCancel(c, s, b.Id); Announce(s.Id, done.Id, "cancel", null, false);
                        return "✅ اتلغى الحجز " + done.No + " والعيادة اتبلّغت.";
                    }
                    string was; var moved = PatientMove(c, s, sh, b.Id, A(tu, "date"), A(tu, "time"), out was);
                    Announce(s.Id, moved.Id, "move", was, !(source == "wa"));
                    return (moved.Status == "ok" ? "✅ اتغيّر الميعاد: " : "📩 اتسجّل طلب تغيير الميعاد، والعيادة هتأكده: ") + When(moved) + ".";
                })));
            return list;
        }
    }
}
