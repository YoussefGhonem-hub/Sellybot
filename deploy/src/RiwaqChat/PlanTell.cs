// The merchant hears of every plan decision (the user, 2026-12-01: «لما اي تاجر يتشترك في باقه جديده يتبعتله رساله ترحيب على الواتس
// ونوتفكيشن موبيل، وبردو لو اترفض ويتبعت معاه سبب الرفض»):
//   approved  a WhatsApp message from Sellybot's own number: a welcome on a new plan (its dates, what's in it, the WhatsApp line, the
//             «متجري» gift, where to start), a thank-you on a renewal, and so on for every kind of request; and the phone app + the bell
//   rejected  the same two ways, with the admin's reason and how to send the request again
//   the admin recording a plan by hand («تسجيل اشتراك» on the store) sends the same welcome
// WhatsApp goes the welcome's way (MerchantReach.ToMerchant: Sellybot's number to Stores.OwnerPhone, skipped after «وقف»), and when
// Sellybot's number can't send, from the store's own number (like ShopSuper.Tell). It runs in the background and never holds the
// decision. Send returns why no WhatsApp message can go (the admin's toast), or null.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text;

namespace RiwaqChat
{
    public static class PlanTell
    {
        const string Site = "https://sellybot.online/";

        // the request's type (PlanRequests.What) as the merchant says it
        static readonly Dictionary<string, string> What = new Dictionary<string, string> {
            { "new", "الاشتراك" }, { "renew", "تجديد الباقة" }, { "upgrade", "الترقية لباقة أعلى" }, { "downgrade", "النزول لباقة أقل" },
            { "wa-new", "خدمة الواتساب" }, { "wa-renew", "تجديد خدمة الواتساب" }, { "wa-add", "أرقام الواتساب الزيادة" },
            { "shop-new", "إيجار «متجري»" }, { "shop-renew", "تجديد إيجار «متجري»" }, { "topup", "الرسايل الإضافية" } };

        public class Msg { public string Wa, Title, Body, Route, Key; }

        // ---------- the two ways in ----------

        // SuperAdmin.RequestDecide, after the request is approved or rejected
        public static string Decided(SqlConnection c, int requestId)
        {
            try
            {
                var m = ForRequest(c, requestId);
                return m == null ? null : Send(c, m.Item1, m.Item2);
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // SuperAdmin.Subscribe: the admin recorded a plan by hand (kind = ChangeFor's: new / renew / upgrade / downgrade)
        public static string Recorded(SqlConnection c, int storeId, int subscriptionId, string kind)
        {
            try
            {
                var s = Db.StoreById(c, storeId); if (s == null) return null;
                int planId = 0; DateTime? start = null, end = null;
                using (var cmd = Db.Cmd(c, "SELECT PlanId, StartsAt, EndsAt FROM dbo.Subscriptions WHERE Id=@id AND StoreId=@s", "@id", subscriptionId, "@s", storeId))
                using (var r = cmd.ExecuteReader())
                    if (r.Read()) { planId = r[0] == DBNull.Value ? 0 : (int)r[0]; start = r[1] as DateTime?; end = r[2] as DateTime?; }
                var p = planId > 0 ? Billing.Plan(c, planId) : null;
                if (p == null) return null;
                var m = Approved(c, s, kind ?? "new", p, p.Name, start, end, null, false, 1, 0);
                m.Key = "sb-plan-sub-" + subscriptionId;
                return Send(c, s, m);
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // «المجانية» started (the user, 2026-12-02: «رساله الترحيب هي اللي بتوصل للتاجر بس مفيش رساله بتوصله بعد ما يشترك في الباقه
        // المجانيه او اي باقه تانيه»): FreeTrial.Start («ابدأ المجانية» in «باقتي») and FreeTrial.StartQuiet (the phone app's first sign-in).
        // Not the sign-ups that start it themselves (the app, Sellybot's WhatsApp): their own welcome already says it began. The website's
        // sign-up never does (since 2026-12-03 not even «ابدأ مجانًا» on the landing page): its welcome says «اختار باقتك»; this one follows the pick.
        public static string TrialStarted(SqlConnection c, int storeId)
        {
            try
            {
                var s = Db.StoreById(c, storeId); if (s == null || !s.TrialAt.HasValue || s.PlanId.HasValue) return null;
                var ends = Billing.TrialEnds(c, s);
                int days = Billing.TrialDays(c, DateTime.SpecifyKind(s.CreatedAt, DateTimeKind.Utc)), msgs = Billing.FreeMessages(c), waDays = WaAccount.FreeDays(c);
                string store = (s.Name ?? "").Trim(), dayWord = days == 1 ? "يوم" : days == 2 ? "يومين" : days <= 10 ? days + " أيام" : days + " يوم";
                var t = new StringBuilder(); var links = new List<string[]>();
                t.Append("🎁 *تجربتك المجانية بدأت يا " + store + "!*\n")
                 .Append("اشتركت في «المجانية»: " + dayWord + " بكل مميزات Sellybot، لحد " + Day(ends) + (msgs > 0 ? "، وفيها " + msgs.ToString("#,0", CultureInfo.InvariantCulture) + " رسالة" : "") + ".");
                t.Append("\n\n*ابدأ من هنا:*\n1️⃣ ضيف بيانات متجرك (المنتجات والأسعار والشحن) عشان المساعد يرد على زباينك صح.");
                links.Add(new[] { "ضيف بيانات متجرك", Site + "dashboard.html#data" });
                if (!Linked(s))
                {
                    t.Append("\n2️⃣ اربط رقم واتساب متجرك" + (waDays > 0 ? " (" + (waDays == 1 ? "يوم" : waDays == 2 ? "يومين" : waDays + " أيام") + " ببلاش من أول ما تربطه)" : "") + ".");
                    links.Add(new[] { "اربط رقم الواتساب", Site + "dashboard.html#wa" });
                }
                t.Append("\n" + (Linked(s) ? "2️⃣" : "3️⃣") + " اربط الماسنجر والإنستجرام.");
                links.Add(new[] { "اربط الماسنجر والإنستجرام", Site + "dashboard.html#social" });
                links.Add(new[] { "فيديوهات قصيرة بتشرح كل حاجة", Site + "reels.html" });
                t.Append("\n\nولما التجربة تخلص، اشترك في باقة من «باقتي» والمساعد يفضل شغال من غير ما يقف.");
                links.Add(new[] { "«باقتي»: أيامك ورصيد رسايلك", Site + "dashboard.html#plan" });
                links.Add(new[] { "محتاج مساعدة؟ كلّمنا على الواتساب", Support(c) });
                var m = new Msg { Wa = t + Links(links), Title = "🎁 تجربتك المجانية بدأت", Route = "/m/home", Key = "sb-trial-start-" + s.Id,
                    Body = "بكل المميزات لحد " + Day(ends) + (msgs > 0 ? "، و" + StoreEvents.Ar(msgs) + " رسالة" : "") + ". ابدأ بإضافة بيانات متجرك." };
                return Send(c, s, m);
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // a request sent from «باقتي» (SuperAdmin's plan-request): «وصلنا طلبك» at once, so the merchant isn't left waiting in silence until
        // the admin decides (Decided then sends the welcome to the plan, or the reason it was refused)
        public static string Received(SqlConnection c, int requestId)
        {
            try
            {
                int storeId; string what, plan, kind; decimal amount;
                using (var cmd = Db.Cmd(c, "SELECT StoreId, What, PlanName, Kind, AmountEgp FROM dbo.PlanRequests WHERE Id=@id AND Status='pending'", "@id", requestId))
                using (var r = cmd.ExecuteReader())
                {
                    if (!r.Read()) return null;
                    storeId = (int)r[0]; what = r[1] as string ?? "new"; plan = r[2] as string; kind = r[3] as string ?? "plan"; amount = r[4] == DBNull.Value ? 0 : Convert.ToDecimal(r[4]);
                }
                var s = Db.StoreById(c, storeId); if (s == null) return null;
                string w; if (!What.TryGetValue(what, out w)) w = "الاشتراك";
                string about = w + (string.IsNullOrWhiteSpace(plan) || kind == "wa" || kind == "shop" || kind == "topup" ? "" : " في باقة «" + plan.Trim() + "»");
                var t = "📩 *وصلنا طلب " + about + " يا " + (s.Name ?? "").Trim() + "*\n" +
                        (amount > 0 ? "المبلغ: " + amount.ToString("#,0", CultureInfo.InvariantCulture) + " ج.م.\nهنراجع التحويل ونفعّل طلبك في أسرع وقت، " : "هنراجعه ونفعّله في أسرع وقت، ") +
                        "وأول ما يتفعّل هيوصلك رسالة هنا." +
                        Links(new[] { new[] { "تابع طلبك من «باقتي»", Site + "dashboard.html#plan" }, new[] { "عندك سؤال؟ كلّمنا على الواتساب", Support(c) } });
                return Send(c, s, new Msg { Wa = t, Title = "📩 وصلنا طلب " + w, Body = "هنراجعه ونفعّله في أسرع وقت، ويوصلك إشعار أول ما يتفعّل.", Route = "/m/plan", Key = "req-" + requestId + "-received" });
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // ---------- sending ----------

        // the phone app at once (one insert), WhatsApp in the background; why WhatsApp can't go, or null
        static string Send(SqlConnection c, StoreInfo s, Msg m)
        {
            StoreEvents.Fire(c, s.Id, "plan", m.Title, m.Body, m.Route, m.Key);
            if (s.IsAdmin || s.Slug == SiteBot.Slug) return "ده متجر الإدارة";
            string why = MerchantReach.CantReach(c, s);
            if (why != null && WaNotify.CantSend(c, s) == null && !string.IsNullOrEmpty(s.OwnerPhone)) why = null;   // the store's own number will
            int sid = s.Id; string text = m.Wa, idem = m.Key;
            try
            {
                System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try
                    {
                        using (var c2 = Db.Open())
                        {
                            var x = Db.StoreById(c2, sid); if (x == null) return;
                            if (await MerchantReach.ToMerchant(c2, x, text, idem) != null) await WaNotify.ToOwner(c2, x, text, idem);
                        }
                    }
                    catch (Exception ex) { Log.Error(ex); }
                });
            }
            catch (Exception ex) { Log.Error(ex); }   // outside a hosted request: nothing is sent
            return why;
        }

        // ---------- the messages ----------

        static Tuple<StoreInfo, Msg> ForRequest(SqlConnection c, int id)
        {
            int storeId = 0, planId = 0, months = 0, waCount = 1, msgs = 0, subId = 0; string status = null, kind = null, what = null, plan = null, note = null; bool waAddon = false;
            using (var cmd = Db.Cmd(c, "SELECT StoreId, PlanId, Months, WaCount, Msgs, SubscriptionId, Status, Kind, What, PlanName, AdminNote, WaAddon FROM dbo.PlanRequests WHERE Id=@id", "@id", id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                storeId = (int)r[0]; planId = (int)r[1]; months = (int)r[2]; waCount = r[3] is int ? Math.Max(1, (int)r[3]) : 1; msgs = r[4] is int ? (int)r[4] : 0;
                subId = r[5] is int ? (int)r[5] : 0; status = r[6] as string; kind = r[7] as string ?? "plan"; what = r[8] as string; plan = r[9] as string; note = r[10] as string;
                waAddon = r[11] is bool && (bool)r[11];
            }
            if (status != "approved" && status != "rejected") return null;
            var s = Db.StoreById(c, storeId); if (s == null) return null;
            what = what ?? (kind == "topup" ? "topup" : kind == "shop" ? "shop-new" : kind == "wa" ? "wa-new" : kind == "upgrade" ? "upgrade" : "new");
            Msg m;
            if (status == "rejected") m = Rejected(c, s, what, kind == "wa" || kind == "shop" ? null : plan, note);
            else
            {
                DateTime? start = null, end = null;
                if (subId > 0)
                    using (var cmd = Db.Cmd(c, "SELECT StartsAt, EndsAt FROM dbo.Subscriptions WHERE Id=@id", "@id", subId))
                    using (var r = cmd.ExecuteReader()) if (r.Read()) { start = r[0] as DateTime?; end = r[1] as DateTime?; }
                m = Approved(c, s, what, Billing.Plan(c, planId), plan, start, end, note, waAddon, waCount, msgs);
            }
            m.Key = "req-" + id + "-" + status;   // the phone app's key since 2026-11-29 (the same decision is never told twice)
            return Tuple.Create(s, m);
        }

        static Msg Approved(SqlConnection c, StoreInfo s, string what, PlanInfo p, string planName, DateTime? start, DateTime? end, string note, bool waAddon, int waCount, int msgs)
        {
            s = Db.StoreById(c, s.Id) ?? s;   // fresh: the plan, the WhatsApp service and the gift just changed
            string name = (planName ?? (p == null ? "" : p.Name) ?? "").Trim(), store = (s.Name ?? "").Trim();
            bool later = start.HasValue && start.Value > DateTime.UtcNow.AddMinutes(2);
            var t = new StringBuilder(); var links = new List<string[]>();
            var m = new Msg { Route = "/m/plan" };
            switch (what)
            {
                case "renew":
                    t.Append("🔁 *جدّدنا باقتك «" + name + "»* ✅\n").Append(later
                        ? "التجديد بيبدأ " + Day(start) + " أول ما اشتراكك الحالي يخلص، وشغال لحد " + Day(end) + "، فمش هتخسر ولا يوم."
                        : "باقتك شغالة لحد " + Day(end) + ".");
                    t.Append("\nشكرًا إنك مكمّل معانا يا " + store + " 🙏");
                    m.Title = "🔁 جدّدنا باقتك «" + name + "»"; m.Body = later ? "بتبدأ " + Day(start) + " ولحد " + Day(end) + "." : "شغالة لحد " + Day(end) + ".";
                    WaLine(c, s, p, waAddon, t, links);
                    break;
                case "upgrade":
                    t.Append("🚀 *مبروك يا " + store + "! باقتك بقت «" + name + "»*\nكل مميزاتها شغالة من دلوقتي، ولحد " + Day(end) + ".");
                    Features(p, t);
                    m.Title = "🚀 باقتك بقت «" + name + "»"; m.Body = "مميزاتها شغالة من دلوقتي لحد " + Day(end) + ".";
                    WaLine(c, s, p, waAddon, t, links);
                    break;
                case "downgrade":
                    t.Append("✅ *طلبك اتقبل: باقة «" + name + "» هتبدأ " + Day(start) + "*\nلحد اليوم ده بتفضل على باقتك الحالية" + (string.IsNullOrWhiteSpace(s.PlanName) ? "" : " «" + s.PlanName.Trim() + "»") +
                             " بكل مميزاتها، وبعده «" + name + "» شغالة لحد " + Day(end) + ".");
                    m.Title = "✅ باقة «" + name + "» هتبدأ " + Day(start); m.Body = "ولحد " + Day(end) + ". لحد ما تبدأ، باقتك الحالية شغالة زي ما هي.";
                    break;
                case "wa-new": case "wa-renew":
                    t.Append(what == "wa-renew" ? "📱 *جدّدنا خدمة الواتساب* ✅\n" : "📱 *خدمة الواتساب اتفعّلت يا " + store + "* ✅\n")
                     .Append("شغالة لحد " + Day(end) + (waCount > 1 ? "، لـ " + waCount + " أرقام واتساب" : "") + ".");
                    if (!Linked(s)) { t.Append("\nاربط رقم متجرك: افتح اللينك وامسح الكود من واتساب موبايل المتجر، والمساعد يبدأ يرد على زباينك على طول."); links.Add(new[] { "اربط رقم الواتساب", Site + "dashboard.html#wa" }); }
                    m.Title = what == "wa-renew" ? "📱 جدّدنا خدمة الواتساب" : "📱 خدمة الواتساب اتفعّلت"; m.Body = "شغالة لحد " + Day(end) + "." + (Linked(s) ? "" : " اربط رقم متجرك من «واتساب».");
                    m.Route = "/m/wa";
                    break;
                case "wa-add":
                    t.Append("📱 *اتضافلك " + Count(waCount, "رقم واتساب", "رقمين واتساب", "أرقام واتساب") + "* ✅\nشغالين لحد ميعاد تجديد خدمة الواتساب (" + Day(end) + ").\nاربطهم من «واتساب» في لوحتك: كل رقم بيمسح الكود من موبايله.");
                    links.Add(new[] { "اربط الأرقام", Site + "dashboard.html#wa" });
                    m.Title = "📱 اتضافلك " + Count(waCount, "رقم واتساب", "رقمين واتساب", "أرقام واتساب"); m.Body = "اربطهم من «واتساب»، كل رقم بيمسح الكود من موبايله."; m.Route = "/m/wa-lines";
                    break;
                case "shop-new": case "shop-renew":
                {
                    var sh = Shops.ByStore(c, s.Id);
                    t.Append("🛍️ *" + (what == "shop-renew" ? "جدّدنا إيجار" : "اتدفع إيجار") + " «متجري»* ✅\n").Append((sh != null && sh.Status == "live" ? "متجرك مفتوح لزباينك" : "إيجار متجرك شغال") + " لحد " + Day(end) + ".");
                    if (sh != null && sh.Status == "live") t.Append("\n").Append(sh.Url);
                    links.Add(new[] { "«متجري»: أوردراتك ومنتجاتك", Site + "dashboard.html#shop/home" });
                    m.Title = what == "shop-renew" ? "🛍️ جدّدنا إيجار «متجري»" : "🛍️ إيجار «متجري» اتدفع"; m.Body = "شغال لحد " + Day(end) + "."; m.Route = "/m/shop-home";
                    break;
                }
                case "topup":
                    t.Append("➕ *اتضافلك " + (msgs > 0 ? msgs.ToString("#,0", CultureInfo.InvariantCulture) + " رسالة" : "رصيد رسايل إضافي") + "* ✅\nعلى رصيد الشهر ده، والمساعد مكمّل يرد على زباينك.");
                    m.Title = "➕ اتضافلك " + (msgs > 0 ? StoreEvents.Ar(msgs) + " رسالة" : "رصيد رسايل إضافي"); m.Body = "على رصيد الشهر ده.";
                    break;
                default:   // new: the welcome
                    t.Append("🎉 *أهلًا بيك في باقة «" + name + "» يا " + store + "!*\n")
                     .Append(later ? "اشتراكك اتسجّل، وبيبدأ " + Day(start) + " ولحد " + Day(end) + "." : "اشتراكك اتفعّل، والمساعد شغال بكل مميزات الباقة من دلوقتي لحد " + Day(end) + ".");
                    Features(p, t);
                    m.Title = "🎉 أهلًا بيك في باقة «" + name + "»"; m.Body = later ? "بتبدأ " + Day(start) + " ولحد " + Day(end) + "." : "اشتراكك اتفعّل لحد " + Day(end) + ".";
                    WaLine(c, s, p, waAddon, t, links);
                    Gift(c, s, t, links);
                    links.Add(new[] { "ضيف بيانات متجرك عشان المساعد يرد صح", Site + "dashboard.html#data" });
                    links.Add(new[] { "فيديوهات قصيرة بتشرح كل حاجة", Site + "reels.html" });
                    break;
            }
            if (!string.IsNullOrWhiteSpace(note)) { t.Append("\n\n💬 *ملاحظة من فريق Sellybot:*\n").Append(note.Trim()); m.Body += "\n" + note.Trim(); }
            if (what != "wa-add" && what != "shop-new" && what != "shop-renew") links.Add(new[] { "«باقتي»: مواعيدك ورصيد رسايلك", Site + "dashboard.html#plan" });
            links.Add(new[] { "محتاج مساعدة؟ كلّمنا على الواتساب", Support(c) });
            m.Wa = t + Links(links);
            return m;
        }

        static Msg Rejected(SqlConnection c, StoreInfo s, string what, string plan, string reason)
        {
            string w; if (!What.TryGetValue(what ?? "", out w)) w = "الاشتراك";
            string about = w + (string.IsNullOrWhiteSpace(plan) || what == "topup" ? "" : " في باقة «" + plan.Trim() + "»");
            reason = (reason ?? "").Trim();
            var t = "❌ *طلب " + about + " اترفض يا " + (s.Name ?? "").Trim() + "*\n\n*السبب:*\n" + reason +
                    "\n\nلو محتاج تعدّل حاجة في الطلب، افتح «باقتي» ودوس «✏️ عدّل وابعت الطلب تاني»، وهنراجعه تاني في أسرع وقت." +
                    Links(new[] { new[] { "«باقتي»", Site + "dashboard.html#plan" }, new[] { "محتاج توضيح؟ كلّمنا على الواتساب", Support(c) } });
            return new Msg { Wa = t, Title = "❌ الإدارة رفضت طلب " + w, Body = "السبب: " + reason + "\nعدّل الطلب وابعته تاني من «باقتي».", Route = "/m/plan" };
        }

        // ---------- pieces ----------

        // the plan's own lines from its card (the gift's line is said apart, with its dates)
        static void Features(PlanInfo p, StringBuilder t)
        {
            if (p == null || string.IsNullOrWhiteSpace(p.Features)) return;
            var lines = p.Features.Replace("\r", "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.Contains("«متجري» ببلاش")).Take(12).ToList();
            if (lines.Count == 0) return;
            t.Append("\n\n*اللي في باقتك:*");
            foreach (var l in lines) t.Append("\n").Append(char.IsLetterOrDigit(l[0]) || l[0] == '«' ? "✅ " + l : l);
        }

        static bool Linked(StoreInfo s) { return !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber); }

        // WhatsApp inside the plan, or the service bought with it: is the number linked, and where to link it
        static void WaLine(SqlConnection c, StoreInfo s, PlanInfo p, bool waAddon, StringBuilder t, List<string[]> links)
        {
            bool inPlan = p != null && p.IncludesWa;
            if (!inPlan && !waAddon) return;
            t.Append("\n\n📱 *" + (inPlan ? "الواتساب جوه باقتك" : "وخدمة الواتساب اشتغلت معاها" + (s.WaUntil.HasValue ? " لحد " + Day(s.WaUntil) : "")) + "*");
            if (Linked(s)) t.Append("\nرقم متجرك مربوط، والمساعد بيرد عليه.");
            else { t.Append("\nاربط رقم متجرك: افتح اللينك وامسح الكود من واتساب موبايل المتجر."); links.Add(new[] { "اربط رقم الواتساب", Site + "dashboard.html#wa" }); }
        }

        // «متجري» ببلاش أول شهر (RentGift.cs): given just now with this plan, or waiting for the store to open
        static void Gift(SqlConnection c, StoreInfo s, StringBuilder t, List<string[]> links)
        {
            try
            {
                var g = RentGift.Json(c, s); if (g == null) return;
                var state = g.ContainsKey("state") ? g["state"] as string : null; DateTime at, until;
                if (state == "given" && DateTime.TryParse(g["at"] as string ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out at) && at > DateTime.UtcNow.AddMinutes(-10)
                    && DateTime.TryParse(g["until"] as string ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out until))
                    t.Append("\n\n🎁 *ومعاها «متجري» (متجرك الأونلاين) ببلاش لحد " + Day(until) + "*");
                else if (state == "waiting")
                {
                    t.Append("\n\n🎁 *ومعاها أول شهر من «متجري» (متجرك الأونلاين) ببلاش*\nبيبدأ أول ما متجرك يتنشر. اعمله من «متجري» وابعته للمراجعة.");
                    links.Add(new[] { "اعمل متجرك على «متجري»", Site + "dashboard.html#shop" });
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        static string Support(SqlConnection c) { var n = Billing.WaNumber(Billing.WhatsApp(c)); return string.IsNullOrEmpty(n) ? Site : "https://wa.me/" + n; }
        static string Links(IEnumerable<string[]> list) { return "\n" + string.Concat(list.Select(l => "\n• " + l[0] + ":\n" + l[1])); }
        static string Count(int n, string one, string two, string many) { return n <= 1 ? one : n == 2 ? two : n + " " + many; }

        static readonly string[] Days = { "الحد", "الاتنين", "التلات", "الأربع", "الخميس", "الجمعة", "السبت" };
        // «الخميس 31/12/2026» in Cairo's time
        internal static string Day(DateTime? utc)
        {
            if (!utc.HasValue) return "";
            var t = DateTime.ParseExact(ShopPromo.Local(utc.Value), "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            return Days[(int)t.DayOfWeek] + " " + t.Day + "/" + t.Month + "/" + t.Year;
        }
    }
}
