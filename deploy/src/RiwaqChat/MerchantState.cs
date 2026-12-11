// What سيلّي knows of the merchant writing to Sellybot's own WhatsApp number. The user, 2026-12-07: a merchant wrote «ربط الواتساب
// لايعمل» and «فشل الربط» and got the linking steps twice, when the reason was the account; «لازم يشوف الاول لو المشترك دا خلص يومين
// استخدام الواتس المجانيه يبعتله يقوله خلص اليومين ولازم تشترك، او لو الباقه بتاعته عايزة تتجدد يبلغه».
// The merchant = the store(s) whose owner's number is writing (OwnerFiles.StoresOf; a hidden @lid number is asked of WhatsApp,
// WaTicket.PhoneOf). For each, what stops WhatsApp or the assistant now, in the order it matters:
//   - the account locked (Billing.Locked): a web sign-up that never picked «المجانية», the trial over with no plan, or the plan ended.
//     Linking is refused then too (PlanLock.cs).
//   - WhatsApp (WaAccount): the free days ended, or the number had them on another store, or the paid service ended: the QR is
//     refused («no_service») and the assistant is quiet on WhatsApp until he subscribes. Or it runs, until when.
//   - the month's balance used up (the assistant is quiet everywhere), a plan ending within PlanWarnDays with nothing after it,
//     a request waiting for the admin, a number whose phone removed the link.
// سيلّي is told to start with that reason when he complains about linking, WhatsApp or the assistant, before any steps.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RiwaqChat
{
    public static class MerchantState
    {
        const int PlanWarnDays = 5;   // the dashboard's banner: «تجديد باقتك قرّب»
        const int MaxStores = 3;
        const string PlanLink = "https://sellybot.online/dashboard.html#plan";

        // The stores of the merchant writing (none: an empty list), or null when the number isn't known. No connection is held while
        // WhatsApp is asked for a hidden number.
        public static async Task<List<StoreInfo>> Stores(int siteId, string chatKey, int line)
        {
            try
            {
                string phone = await WaTicket.PhoneOf(siteId, chatKey, line);
                if (phone == null) return null;
                using (var c = Db.Open()) return OwnerFiles.StoresOf(c, siteId, phone);
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }

        // The note for سيلّي's prompt ("" when the number isn't known)
        public static string Note(List<StoreInfo> stores)
        {
            if (stores == null) return "";
            try { using (var c = Db.Open()) return Note(c, stores); }
            catch (Exception ex) { Log.Error(ex); return ""; }
        }

        internal static string Note(SqlConnection c, List<StoreInfo> stores)
        {
            var sb = new StringBuilder("\n\nحالة حساب التاجر اللي بيكلمك دلوقتي، من السيستم بالرقم اللي بيكتب منه (دي حالته الحقيقية، حتى لو المعلومات العامة بتقول غير كده):\n");
            if (stores.Count == 0)
                return sb.Append("- مفيش حساب عندنا صاحبه مسجّل برقم الواتساب ده (يمكن مسجّل برقم تاني). لو قال إن حسابه على رقم تاني، أو إن ده رقمه التاني، أو عايز يبعت ملفات أو داتا لحسابه من الرقم ده: استخدم أداة link_other_number (كود تأكيد على رقمه المسجّل ويتضاف الرقم ده لحسابه) بدل التذكرة. لو بيشتكي من حاجة تانية في حسابه، اسأله عن اسم متجره أو الإيميل وافتحله تذكرة.\n").ToString();
            foreach (var s in stores.Take(MaxStores)) sb.Append(Store(c, s));
            if (stores.Count > MaxStores) sb.Append("• وعنده ").Append(stores.Count - MaxStores).Append(" متاجر تانية.\n");
            sb.Append("لو بيشتكي إن ربط الواتساب مش شغال أو فشل، أو إن المساعد مش بيرد، أو حاجة في حسابه واقفة: ابدأ بالسبب اللي فوق (🔒 أو ⛔ أو ⚠️) ")
              .Append("وقوله بوضوح إيه اللي خلص ويوم إيه، وإزاي يحلّه باللينك، قبل أي خطوات ربط. ماتطلبش منه يجرّب الخطوات تاني والسبب إن اشتراكه خلص. ")
              .Append("ولو باقته قرّبت تخلص (⏳) بلّغه. ولو كل حاجة شغالة (✅) كمّل بخطوات الحل العادية. ماتقولش أي حاجة عن حسابه مش مكتوبة هنا.\n");
            return sb.ToString();
        }

        static string Store(SqlConnection c, StoreInfo s)
        {
            var sb = new StringBuilder("• متجر «").Append(s.Name).Append("»:\n");
            if (s.IsAdmin) return sb.Append("  - حساب الإدارة.\n").ToString();
            var now = DateTime.UtcNow;
            if (Pause.On(s))   // «⏸️ إيقاف مؤقت» (Pause.cs): his own, or the admin's
                return sb.Append(s.PausedBy == "owner" ? "  - ⏸️ الحساب واقف مؤقتًا بطلب منه" : "  - ⏸️ الحساب واقف مؤقتًا من إدارة Sellybot")
                    .Append(s.PausedAt.HasValue ? " من يوم " + ShopRent.When(s.PausedAt.Value) : "")
                    .Append(": المساعد مابيردش والمتجر مقفول وكل الرسايل التلقائية واقفة. ")
                    .Append(s.PausedBy == "owner" ? "لو طلب يرجّعه استخدم my_account_pause بـ on=false." : "هو مايقدرش يرجّعه بنفسه: قوله إن الإدارة هي اللي بترجّعه، وإنه يكلّمهم على الدعم أو واتساب 01041775955.").Append("\n").ToString();
            string sub = WaAccount.SoldAlone(c) ? "يفعّل «" + WaAccount.ServiceName + "» (" + WaAccount.ServicePrice(c).ToString("0.##") + " ج في الشهر) من «💎 باقتي»"
                                                : "يشترك في باقة من «💎 باقتي» (الواتساب جوه كل الباقات)";
            if (Billing.Locked(c, s))
            {
                if (Billing.OnTrial(s) && !s.TrialAt.HasValue && !s.ParentId.HasValue)
                    sb.Append("  - 🔒 الحساب مقفول: لسه ماختارش «المجانية» ولا باقة. ربط الواتساب ورد المساعد واقفين لحد ما يختار من «💎 باقتي»: ").Append(PlanLink).Append("\n");
                else if (Billing.OnTrial(s))
                    sb.Append("  - 🔒 الحساب مقفول: الفترة التجريبية خلصت يوم ").Append(ShopRent.When(Billing.TrialEnds(c, s)))
                      .Append(" ومفيش باقة. ربط الواتساب ورد المساعد واقفين لحد ما يشترك في باقة من «💎 باقتي» (الواتساب جوه كل الباقات): ").Append(PlanLink).Append("\n");
                else
                    sb.Append("  - 🔒 الحساب مقفول: باقة «").Append(s.PlanName ?? "").Append("» خلصت يوم ").Append(ShopRent.When(s.PlanEndsAt.Value))
                      .Append(". ربط الواتساب ورد المساعد واقفين لحد ما يجددها من «💎 باقتي» والإدارة توافق على التحويل: ").Append(PlanLink).Append("\n");
                Pending(c, s, sb);
                sb.Append(TrialCalls.NoteFor(c, s));
                return sb.ToString();
            }

            // WhatsApp
            bool paidOn = s.WaUntil.HasValue && s.WaUntil.Value > now, inPlan = Billing.WaInPlan(s);
            if (paidOn || inPlan)
            {
                var until = WaAccount.Until(s).Value;
                sb.Append("  - ✅ الواتساب شغال").Append(inPlan ? " مع باقة «" + ((Billing.WaFromNext(s) ? s.NextPlanName : s.PlanName) ?? "") + "»" : "").Append(" لحد ").Append(ShopRent.When(until));
                if (!inPlan && until <= now.AddDays(WaAccount.WarnDays)) sb.Append(" ⏳ وقرّب يخلص: فكّره يجدده من «💎 باقتي»: ").Append(PlanLink);
                sb.Append(".\n");
            }
            else if (WaAccount.InFree(s))
                sb.Append("  - ✅ في أيام الواتساب المجانية لحد ").Append(ShopRent.When(s.WaFreeUntil.Value))
                  .Append(". بعدها المساعد هيوقف على الواتساب لحد ما ").Append(sub).Append(".\n");
            else if (WaAccount.FreeAvail(s))
                sb.Append("  - ✅ لسه مجرّبش الواتساب: أول رقم يربطه بياخد ").Append(WaAccount.FreeDays(c)).Append(" يوم ببلاش (بيبدأوا من لحظة الربط).\n");
            else if ((s.WaStatus ?? "").Contains("الأيام المجانية للواتساب قبل كده"))
                sb.Append("  - ⛔ الرقم اللي ربطه خد أيام الواتساب المجانية قبل كده على متجر تاني، فمفيش أيام ببلاش: المساعد مش بيرد على الواتساب، ")
                  .Append("وربط رقم تاني مش هيشتغل، لحد ما ").Append(sub).Append(": ").Append(PlanLink).Append("\n");
            else if (s.WaFreeUntil.HasValue && (!s.WaUntil.HasValue || s.WaUntil.Value <= s.WaFreeUntil.Value))
                sb.Append("  - ⛔ أيام الواتساب المجانية (").Append(WaAccount.FreeDays(c)).Append(" يوم) خلصت يوم ").Append(ShopRent.When(s.WaFreeUntil.Value))
                  .Append(": المساعد مش بيرد على الواتساب، وربط رقم (الكود) مش هيشتغل، لحد ما ").Append(sub).Append(": ").Append(PlanLink).Append("\n");
            else if (s.WaUntil.HasValue)
                sb.Append("  - ⛔ اشتراك الواتساب خلص يوم ").Append(ShopRent.When(s.WaUntil.Value))
                  .Append(": المساعد مش بيرد على الواتساب، وربط رقم (الكود) مش هيشتغل، لحد ما ").Append(sub).Append(": ").Append(PlanLink).Append("\n");
            else
                sb.Append("  - ⛔ الواتساب مش مفعّل على الحساب: ربط رقم (الكود) مش هيشتغل لحد ما ").Append(sub).Append(": ").Append(PlanLink).Append("\n");

            // the linked number
            if (!string.IsNullOrEmpty(s.WaInstance) && WaBridge.NeedsQr(s.WaStatus))
                sb.Append("  - ⚠️ الرقم اتفصل من الموبايل (اتشال من «الأجهزة المرتبطة»): يفتح «🔗 ربط بحساباتك» ← «واتساب» ويمسح الكود تاني.\n");
            else if (!string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber)) sb.Append("  - رقم واتساب متجره مربوط.\n");
            else sb.Append("  - لسه مفيش رقم واتساب مربوط.\n");

            // the plan
            if (Billing.OnTrial(s))
            {
                var ends = Billing.TrialEnds(c, s);
                sb.Append("  - ").Append(ends <= now.AddDays(PlanWarnDays) ? "⏳ " : "").Append("في الفترة التجريبية لحد ").Append(ShopRent.When(ends))
                  .Append(ends <= now.AddDays(PlanWarnDays) ? ": فكّره يختار باقة قبلها من «💎 باقتي» عشان المساعد مايقفش: " + PlanLink : "").Append(".\n");
            }
            else if (s.PlanEndsAt.HasValue)
            {
                bool soon = s.PlanEndsAt.Value <= now.AddDays(PlanWarnDays) && !s.NextPlanId.HasValue;
                sb.Append("  - ").Append(soon ? "⏳ " : "").Append("باقة «").Append(s.PlanName ?? "").Append("» ").Append(soon ? "هتخلص" : "شغالة لحد").Append(soon ? " يوم " : " ")
                  .Append(ShopRent.When(s.PlanEndsAt.Value)).Append(soon ? ": بلّغه يجددها من «💎 باقتي» قبلها عشان المساعد مايقفش: " + PlanLink : "").Append(".\n");
            }
            if (!Billing.OnTrial(s) && Billing.Running(s))
            {
                // the plan's month in numbers, so سيلّي never guesses where a number comes from
                DateTime? since; var pu = Db.PlanUsage(c, s.Id, out since); int lim = Billing.PlanMsgLimit(c, s);
                sb.Append("  - 📊 ردود المساعد على الباقة الشهر ده: ").Append(pu.Messages).Append(lim > 0 ? " من " + lim + " رسالة (فاضله " + Math.Max(0, lim - pu.Messages) + ")" : " رسالة")
                  .Append(since.HasValue ? "، محسوبة من تفعيل الباقة " + ShopRent.When(since.Value) + "؛ رسايل التجربة المجانية قبلها مش محسوبة عليها" : "").Append(".\n");
            }
            if (Billing.LimitReached(c, s))
                sb.Append("  - ⚠️ رصيد ").Append(Billing.OnTrial(s) ? "الفترة التجريبية" : "الشهر").Append(" خلص: المساعد مش بيرد على حد لحد ما ")
                  .Append(Billing.OnTrial(s) ? "يشترك في باقة" : "يزوّد الرصيد أو يبدأ الشهر الجاي").Append(" من «💎 باقتي»: ").Append(PlanLink).Append("\n");
            Pending(c, s, sb);
            sb.Append(TrialCalls.NoteFor(c, s));   // «ظبطهولي» asked, nobody called yet
            return sb.ToString();
        }

        // a request the admin hasn't decided yet: the transfer is being checked
        static void Pending(SqlConnection c, StoreInfo s, StringBuilder sb)
        {
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 PlanName, Kind, CreatedAt FROM dbo.PlanRequests WHERE StoreId=@s AND Status='pending' ORDER BY Id DESC", "@s", s.Id))
            using (var r = cmd.ExecuteReader())
                if (r.Read())
                    sb.Append("  - 🕐 عنده طلب ").Append((r["Kind"] as string) == "topup" ? "رصيد زيادة" : "باقة «" + (r["PlanName"] as string ?? "") + "»")
                      .Append(" مستني موافقة الإدارة من ").Append(ShopRent.When(DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc)))
                      .Append(": الإدارة بتراجع التحويل وتوافق، وبعدها بيشتغل لوحده. لو عدّى يوم شغل من غير موافقة افتحله تذكرة.\n");
        }
    }
}
