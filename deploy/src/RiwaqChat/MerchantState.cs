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
//   - his store system (Links): Shopify / EasyOrders / WooCommerce linked or not, how, the store's link and the chat's domains.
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
        const int LostDays = 14;   // how far back a «📵 واتساب متجرك اتفصل» event still explains a store with no number

        // when the store's main number last left the phone (StoreEvents.WaLost, key wa-lost-…, route /m/wa), within LostDays
        static DateTime? LostAt(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, @"SELECT MAX(At) FROM dbo.StoreEvents WHERE StoreId=@s AND Kind='wa' AND [Key] LIKE 'wa-lost-%' AND Route='/m/wa'
                AND At > DATEADD(DAY, -@d, SYSUTCDATETIME())", "@s", storeId, "@d", LostDays))
            { var o = cmd.ExecuteScalar(); return o is DateTime ? (DateTime?)o : null; }
        }
        const int MaxStores = 3;
        const string PlanLink = "https://sellybot.online/dashboard.html#plan";
        const string Dash = "https://sellybot.online/dashboard.html#";   // + the page (30-page-links.md has them all: سيلّي sends the full link, never the bare dashboard)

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
                return sb.Append("- مفيش حساب عندنا صاحبه مسجّل برقم الواتساب ده (يمكن مسجّل برقم تاني). ماتقولوش أبدًا «ابعت ملفاتك هنا» ولا تطلب منه ملفات أو داتا قبل ما رقمه يتربط بحساب: الملفات بتتحفظ في حساب، والرقم ده مالوش حساب. أسهل طريقة يربطه بيها: من لوحته «🎓 علّم مساعدك» ← «📲 ابعت ملفاتك على الواتساب» ويبعت الرسالة اللي هتطلع زي ما هي (فيها كود حسابه). لو قال إن حسابه على رقم تاني، أو إن ده رقمه التاني، أو عايز يبعت ملفات أو داتا لحسابه من الرقم ده: استخدم أداة link_other_number (كود تأكيد على رقمه المسجّل ويتضاف الرقم ده لحسابه) بدل التذكرة. لو بيشتكي من حاجة تانية في حسابه، اسأله عن اسم متجره أو الإيميل وافتحله تذكرة.\n").ToString();
            foreach (var s in stores.Take(MaxStores)) sb.Append(Store(c, s));
            if (stores.Count > MaxStores) sb.Append("• وعنده ").Append(stores.Count - MaxStores).Append(" متاجر تانية.\n");
            sb.Append("لو بيشتكي إن ربط الواتساب مش شغال أو فشل، أو إن المساعد مش بيرد (حتى لو بعتلك رسالة زبون محوّلة أو صورتها وسأل «ليه مفيش رد؟»)، أو حاجة في حسابه واقفة: ابدأ بالسبب اللي فوق (🔒 أو ⛔ أو ⚠️) ")
              .Append("وقوله بوضوح إيه اللي خلص ويوم إيه، وإزاي يحلّه باللينك، قبل أي خطوات ربط. ولو فيه سطر 🤫 قوله السبب ده بالظبط. وماتقولش أبدًا «شغّلت المساعد» أو «رجّعته يرد» إلا لو أداة غيّرت حاجة فعلًا ورجعت إنها اتعملت. ماتطلبش منه يجرّب الخطوات تاني والسبب إن اشتراكه خلص. ")
              .Append("ولو باقته قرّبت تخلص (⏳) بلّغه. ولو كل حاجة شغالة (✅) كمّل بخطوات الحل العادية. ماتقولش أي حاجة عن حسابه مش مكتوبة هنا.\n")
              // 2026-12-27, store 273: the number was off from 24 to 27 Dec; «فيه حد بعتلي ومارّدش» got «غالبًا المساعد متوقف»
              .Append("لو قال إن زبون بعتله ومحدش رد عليه وكل حاجة شغالة دلوقتي: الرسايل اللي وصلت والرقم مفصول أو الحساب مقفول أو الرصيد خالص مابتوصلش للمساعد خالص، ومش هيرد عليها بعدين، فيرد عليها هو بنفسه. ")
              .Append("قوله ده لو حسابه كان مقفول أو الرقم كان مفصول قريب، وماتخمّنش إن المساعد متوقف من غير ما يكون مكتوب فوق 🔕.\n")
              .Append("لو سأل عن ربط متجره (Shopify أو EasyOrders أو WooCommerce) أو الفقاعة على متجره أو المنتجات أو الأوردرات: ابدأ من سطر 🛍️ اللي فوق. ")
              .Append("لو متربط، ماتديهوش خطوات الربط من الأول: قوله إنه متربط وإيه اللي اتسحب، ووجّهه للي فاضل بس (الكود في متجره، تاب «المنتجات»، تتبع الأوردرات وتأكيدها على واتساب) بلينك التاب ده بالظبط من اللي فوق، مش https://sellybot.online/dashboard.html لوحده. ")
              .Append("وماتطلبش منه لينك متجره لو مكتوب فوق، أو لو هيتعرف لوحده.\n");
            return sb.ToString();
        }

        // 2027-01-01, daily review (store 325): the bot was quiet because the owner kept typing from the store's own phone in his test chat
        // (owner_paused); سيلّي said «شغّلت المساعد» three times and opened two tickets. Why the store's WhatsApp assistant kept quiet in the
        // last 3 hours (WaTrace), so سيلّي says the real reason instead of guessing or claiming it switched something on
        static void Silent(SqlConnection c, StoreInfo s, StringBuilder sb)
        {
            var n = new Dictionary<string, int>();
            try
            {
                using (var cmd = Db.Cmd(c, @"SELECT Outcome, COUNT(*) FROM (SELECT TOP 2000 Outcome, At FROM dbo.WaTrace WHERE StoreId=@s ORDER BY Id DESC) t WHERE At > DATEADD(HOUR,-3,SYSUTCDATETIME())
                    AND Outcome IN ('owner_paused','bot_quiet','bot_loop','rate_limited','sent') GROUP BY Outcome", "@s", s.Id))
                using (var r = cmd.ExecuteReader()) while (r.Read()) n[(string)r[0]] = Convert.ToInt32(r[1]);
            }
            catch (Exception ex) { Log.Error(ex); return; }
            int v;
            if (n.TryGetValue("owner_paused", out v))
                sb.Append("  - 🤫 آخر 3 ساعات: المساعد ماردّش ").Append(v).Append(" مرة لأن حد كتب بإيده من رقم المتجر نفسه في نفس المحادثة، فالمساعد بيسيبله المحادثة ")
                  .Append(QuietTime.Words(QuietTime.Picked(c, s.Id))).Append(" (بيتغيّر من «إعدادات المساعد» ← وقت السكوت). ده مش عطل ومحدش محتاج يشغّله: لو بيجرّب المساعد، يجرّب من رقم تاني ومايكتبش من تليفون المتجر في نفس المحادثة.\n");
            if (n.TryGetValue("bot_quiet", out v)) sb.Append("  - 🤫 آخر 3 ساعات: ").Append(v).Append(" رسالة ماتردّش عليها لأن «🤖 المساعد ساكت هنا» متشغّلة على المحادثة دي في «محادثاتي»: يقفلها من هناك.\n");
            if (n.TryGetValue("bot_loop", out v)) sb.Append("  - 🤫 آخر 3 ساعات: ").Append(v).Append(" رسالة ماتردّش عليها لأنها شكلها من بوت أو رد آلي (رسايل بسرعة ورا بعض أو نفس الكلام). بيرد عادي بعد نص ساعة.\n");
            if (n.TryGetValue("rate_limited", out v)) sb.Append("  - 🤫 آخر 3 ساعات: ").Append(v).Append(" رسالة ماتردّش عليها لأن نفس الرقم بعت أكتر من 30 رسالة في ساعة.\n");
            if (n.TryGetValue("sent", out v)) sb.Append("  - ✅ آخر 3 ساعات: المساعد رد ").Append(v).Append(" مرة على الواتساب.\n");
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
            Silent(c, s, sb);
            if (BotStop.On(s)) sb.Append("  - 🔕 التاجر موقّف ردود المساعد على زباينه ").Append(BotStop.Until(s.BotStopTill)).Append(" (عشان كده البوت مابيردش). لو طلب يرجّعه استخدم my_bot_stop بـ on=false.\n");
            // a second store rides the main store's plan (ShopBrands.Ride): asking for a plan or more messages is done from there
            if (s.Payer != null) sb.Append("  - 🏪 ده متجر تاني من حساب متجر «").Append(s.Payer.Name).Append("»: ماشي على تجربته أو باقته، والرصيد واحد للمتجرين. الاشتراك والتجديد وزيادة الرصيد من «").Append(s.Payer.Name).Append("» بس (يغيّر له من قايمة حسابه فوق). أرقام الواتساب وإيجار «متجري» لكل متجر لوحده.\n");
            string sub = "يشترك في باقة من «💎 باقتي» (الواتساب جوه كل الباقات)";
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
                Rules(s, sb);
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
                sb.Append("  - ⚠️ الرقم اتفصل من الموبايل (اتشال من «الأجهزة المرتبطة»): يفتح صفحة «واتساب» ").Append(Dash).Append("wa ويمسح الكود تاني.\n");
            else if (!string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber)) sb.Append("  - رقم واتساب متجره مربوط.\n");
            else
            {
                // a number that left the phone and was then taken off (an older sweep, or the server let it go): still «اتفصل», not «لسه»
                var lost = LostAt(c, s.Id);
                if (lost.HasValue)
                    sb.Append("  - ⚠️ رقم واتساب متجره اتفصل من الموبايل ").Append(ShopRent.When(lost.Value))
                      .Append(" (اتشال من «الأجهزة المرتبطة»)، فالمساعد مش بيرد على الواتساب من ساعتها. ده سبب إن الزباين مش بيوصلهم رد: يفتح صفحة «واتساب» ")
                      .Append(Dash).Append("wa ويربطه تاني بالـ QR من نفس الموبايل.\n");
                else sb.Append("  - لسه مفيش رقم واتساب مربوط (يربطه بالـ QR من صفحة «واتساب»: ").Append(Dash).Append("wa).\n");
            }

            // the plan
            if (Billing.OnTrial(s))
            {
                var ends = Billing.TrialEnds(c, s);
                if (Billing.TrialWaits(c, s))   // its days start at the first channel link (FreeTrial.Clock)
                    sb.Append("  - في الفترة التجريبية، وأيامها (").Append(Billing.TrialDays(c, DateTime.SpecifyKind(s.CreatedAt, DateTimeKind.Utc))).Append(") لسه مابدأتش تتعد: بتبدأ ").Append(FreeTrial.ClockWords)
                      .Append(" (أو لوحدها يوم ").Append(ShopRent.When(Billing.TrialClock(c, s))).Append(" لو ماربطش حاجة). شجّعه يربط أول قناة عشان يشوف المساعد بيرد على زباينه.\n");
                else
                sb.Append("  - ").Append(ends <= now.AddDays(PlanWarnDays) ? "⏳ " : "").Append("في الفترة التجريبية لحد ").Append(ShopRent.When(ends))
                  .Append(ends <= now.AddDays(PlanWarnDays) ? ": فكّره يختار باقة قبلها من «💎 باقتي» عشان المساعد مايقفش: " + PlanLink : "").Append(".\n");
            }
            else if (s.PlanEndsAt.HasValue)
            {
                string via = Salla.RenewsIt(c, s) ? "سلة" : Zid.RenewsIt(c, s) ? "Zid" : null; bool there = via != null, soon = s.PlanEndsAt.Value <= now.AddDays(PlanWarnDays) && !s.NextPlanId.HasValue && !there;
                if (there) sb.Append("  - اشتراك الباقة بيتدفع وبيتجدد من " + via + ": أي تجديد أو تغيير أو إلغاء من صفحة تطبيق Sellybot في لوحة متجره على " + via + "، مش من «باقتي».\n");
                sb.Append("  - ").Append(soon ? "⏳ " : "").Append("باقة «").Append(s.PlanName ?? "").Append("» ").Append(soon ? "هتخلص" : "شغالة لحد").Append(soon ? " يوم " : " ")
                  .Append(ShopRent.When(s.PlanEndsAt.Value)).Append(soon ? ": بلّغه يجددها من «💎 باقتي» قبلها عشان المساعد مايقفش: " + PlanLink : "").Append(".\n");
            }
            if (!Billing.OnTrial(s) && Billing.Running(s))
            {
                // the plan's month in numbers, so سيلّي never guesses where a number comes from
                DateTime? since; var pu = Db.PlanUsage(c, s.Id, out since); long dch = Billing.DataChars(c, s.Id); int used, lim; Billing.Shown(c, s, dch, pu.Messages, out used, out lim);
                sb.Append(s.PoolFrom.HasValue ? "  - 📊 استهلاك الباقة من أولها (رصيد واحد للمدة كلها، مابيتجددش أول الشهر): " : "  - 📊 استهلاك الباقة الشهر ده: ").Append(used).Append(lim > 0 ? " من " + lim + " رسالة (فاضله " + Math.Max(0, lim - used) + ")" : " رسالة")
                  // bigger data: one reply counts more than one «رسالة» (Billing.Weight); the plan's own number stays as he bought it
                  .Append(dch > Billing.SmallChars ? "؛ المساعد رد " + pu.Messages + " رد، وكل رد بيتحسب " + Billing.WeightWords(Billing.Weight(c, dch)) + " لأن داتا مساعده " + (dch <= 150000 ? "متوسطة" : "كبيرة")
                      + " (" + dch.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " حرف). رقم الباقة نفسه مابيتغيرش، ولو صغّر داتا مساعده لحد 40 ألف حرف من «علّم مساعدك» كل رد يتحسب رسالة واحدة" : "")
                  .Append(since.HasValue ? "، محسوبة من تفعيل الباقة " + ShopRent.When(since.Value) + "؛ رسايل التجربة المجانية قبلها مش محسوبة عليها" : "").Append(".\n");
            }
            if (Billing.LimitReached(c, s))
                sb.Append("  - ⚠️ رصيد ").Append(Billing.OnTrial(s) ? "الفترة التجريبية" : s.PoolFrom.HasValue ? "الباقة" : "الشهر").Append(" خلص: المساعد مش بيرد على حد لحد ما ")
                  .Append(Billing.OnTrial(s) ? "يشترك في باقة" : s.PoolFrom.HasValue ? "يشترك في باقة جديدة (بتبدأ فورًا برصيدها كامل) أو يزوّد رسايل" : "يزوّد الرصيد أو يبدأ الشهر الجاي").Append(" من «💎 باقتي»: ").Append(PlanLink).Append("\n");
            Links(c, s, sb);
            Pending(c, s, sb);
            Rules(s, sb);
            sb.Append(TrialCalls.NoteFor(c, s));   // «ظبطهولي» asked, nobody called yet
            return sb.ToString();
        }

        // His store system (Shopify / EasyOrders / WooCommerce), as the dashboard shows it: linked or not and how, what was pulled, his
        // store's link and whether the chat may open there (AllowedOrigins), whether orders reach us. The user, 2026-12-13: سيلّي gave a
        // merchant the EasyOrders steps from the start and asked for her store's link, when the one-click link learns it by itself.
        static void Links(SqlConnection c, StoreInfo s, StringBuilder sb)
        {
            var origins = new HashSet<string>((s.AllowedOrigins ?? "").Split(',').Select(x => x.Trim().TrimEnd('/').ToLowerInvariant()).Where(x => x.Length > 0));
            Func<string, string> host = url => { Uri u; return !string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Host.ToLowerInvariant() : null; };
            // not there yet: the next pull adds it (every 6 hours, or «🔄 حدّث دلوقتي»), and an EasyOrders page also when the bubble first opens there
            Func<string, string> chat = url => { var h = host(url); return h == null ? "" : origins.Contains("https://" + h) ? " (في دومينات الشات ✅، الفقاعة تقدر تشتغل عليه)"
                : " (لسه مش في دومينات الشات: بيتضاف لوحده مع التحديث الجاي، أو على طول لو داس «🔄 حدّث دلوقتي» في تاب «الربط»" + (h.EndsWith(".myeasyorders.com") ? "، أو أول ما الفقاعة تفتح عليه" : "") + ")"; };
            Func<string, string> st = x => string.IsNullOrWhiteSpace(x) ? "" : "، الحالة: «" + EasyOrders.Cut(x.Trim(), 160) + "»";
            int n = 0;

            if (!string.IsNullOrEmpty(s.ShopifyDomain) || !string.IsNullOrEmpty(s.ShopifyShop))
            {
                n++;
                string dom = s.ShopifyDomain ?? s.ShopifyShop;
                sb.Append("  - 🛍️ Shopify متربط: ").Append(dom).Append(st(s.ShopifyStatus))
                  .Append(s.ShopifyOrders ? "، تتبع الأوردرات في الشات شغال" : "، تتبع الأوردرات في الشات مقفول")
                  .Append(". ").Append(Tabs("shopify", true)).Append("\n");
            }
            if (EasyOrders.Connected(s))
            {
                n++;
                sb.Append("  - 🛍️ EasyOrders متربط ").Append(s.EoMode == "app" ? "بضغطة واحدة" : "بـ API Key").Append(st(s.EoStatus));
                if (!string.IsNullOrEmpty(s.EoUrl)) sb.Append("، لينك متجره ").Append(host(s.EoUrl) ?? s.EoUrl).Append(chat(s.EoUrl));
                else sb.Append("، لينك متجره لسه مش معروف عندنا (مش محتاج يبعته: بيتعرف لوحده أول ما الفقاعة تفتح على لينك متجره اللي آخره .myeasyorders.com بعد ما يحط الكود في «اضافة كود للهيد»؛ ولو متجره على دومين خاص يكتبه في «لينك متجرك» في تاب «الربط»)");
                sb.Append(s.EoHookAt.HasValue ? "، آخر أوردر وصلنا من EasyOrders يوم " + ShopRent.When(s.EoHookAt.Value)
                          : s.EoMode == "app" ? "، لسه مفيش أوردر وصلنا من EasyOrders (أول طلب جديد هيوصل لوحده)" : "، لسه مفيش أوردر وصلنا (مع الـ API Key لازم يعمل الـ Webhook في EasyOrders)")
                  .Append(s.EoOrders ? "، تتبع الأوردرات شغال" : "، تتبع الأوردرات مقفول").Append(s.EoOcOn ? "، وتأكيد الطلبات على واتساب شغال" : "")
                  .Append(". ").Append(Tabs("easyorders", true)).Append("\n");
            }
            if (WooCommerce.Connected(s))
            {
                n++;
                sb.Append("  - 🛍️ WooCommerce متربط ").Append(s.WooMode == "app" ? "بضغطة واحدة" : "بمفتاح REST").Append(st(s.WooStatus))
                  .Append("، لينك متجره ").Append(host(s.WooUrl) ?? s.WooUrl).Append(chat(s.WooUrl))
                  .Append(string.IsNullOrEmpty(s.WooHookIds) ? "، ⚠️ الـ Webhooks مش معمولة (يدوس «🔄 حدّث دلوقتي» في تاب «الربط»)" : "")
                  .Append(s.WooHookAt.HasValue ? "، آخر حاجة وصلتنا من WooCommerce يوم " + ShopRent.When(s.WooHookAt.Value) : "")
                  .Append(s.WooOrders ? "، تتبع الأوردرات شغال" : "، تتبع الأوردرات مقفول").Append(s.WooOcOn ? "، وتأكيد الطلبات على واتساب شغال" : "")
                  .Append(". ").Append(Tabs("woocommerce", false)).Append("\n");
            }
            else if (!string.IsNullOrEmpty(s.WooUrl))
                sb.Append("  - WooCommerce مش متربط: بدأ الربط بلينك ").Append(host(s.WooUrl) ?? s.WooUrl)
                  .Append(" بس الموافقة ماوصلتناش (ماداسش «موافقة» (Approve) في صفحة WooCommerce، أو الموقع رفض). يدوس «اربط بـ WooCommerce» تاني ويوافق، أو يربط بمفتاح، من «الربط»: ").Append(Dash).Append("woocommerce\n");
            if (Zid.Connected(s))
            {
                n++;
                sb.Append("  - 🛍️ Zid متربط").Append(st(s.ZidStatus)).Append("، لينك متجره ").Append(host(s.ZidUrl) ?? s.ZidUrl)
                  .Append(s.SiteBubbleOff ? "، وفقاعة الشات مخفية من متجره (يشغّلها من صفحة Zid)" : "، وفقاعة الشات ظاهرة على متجره لوحدها").Append(". صفحته: ").Append(Dash).Append("zid\n");
            }
            if (n == 0)
                sb.Append("  - مش رابط متجر Shopify ولا EasyOrders ولا WooCommerce")
                  .Append(PlanGate.Allows(c, s, "easyorders") || PlanGate.Allows(c, s, WooCommerce.Feature) ? " (باقته فيها ربط متجر)" : " (باقته مافيهاش ربط متجر: ده من «الأساسية» وطالع)")
                  .Append(". يربط من: Shopify ").Append(Dash).Append("shopify، EasyOrders ").Append(Dash).Append("easyorders، WooCommerce ").Append(Dash)
                  .Append("woocommerce، أي موقع تاني ").Append(Dash).Append("install.\n");
            if (origins.Count > 0)
                sb.Append("  - دومينات الشات عنده: ").Append(string.Join("، ", origins.Take(6).Select(x => x.Replace("https://", "")))).Append(origins.Count > 6 ? "، و" + (origins.Count - 6) + " كمان" : "").Append(".\n");
        }

        // a linked store's page and its tabs, each with its full link (the dashboard opens #easyorders/chat on that tab, after sign-in too)
        static string Tabs(string page, bool products)
        {
            return "لينكات صفحته: «الربط» " + Dash + page + (products ? "، «المنتجات» " + Dash + page + "/products" : "") + "، «الشات في متجرك» (كود الفقاعة) " + Dash + page + "/chat"
                 + "، «الطلبات والواتساب» " + Dash + page + "/orders، «معلومات» " + Dash + page + "/info";
        }

        // a request the admin hasn't decided yet: the transfer is being checked. With its own amount (2026-12-27, store 273: «انا حولت
        // 450» got «سعر الباقة 550 والتحويل 450، الإدارة هتتأكد من الفرق», when 450 was «الاقتصادية» less the app's gift code 100)
        static void Pending(SqlConnection c, StoreInfo s, StringBuilder sb)
        {
            string kind, plan; DateTime at; decimal amount, coupon, invite; bool appGift;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 PlanName, Kind, CreatedAt, AmountEgp, CouponEgp, CouponApp, RefEgp FROM dbo.PlanRequests WHERE StoreId=@s AND Status='pending' ORDER BY Id DESC", "@s", s.Id))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return;
                kind = r["Kind"] as string; plan = r["PlanName"] as string ?? ""; at = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc);
                amount = r["AmountEgp"] == DBNull.Value ? 0 : Convert.ToDecimal(r["AmountEgp"]);
                coupon = r["CouponEgp"] == DBNull.Value ? 0 : Convert.ToDecimal(r["CouponEgp"]); appGift = r["CouponApp"] != DBNull.Value;
                invite = r["RefEgp"] == DBNull.Value ? 0 : Convert.ToDecimal(r["RefEgp"]);
            }
            sb.Append("  - 🕐 عنده طلب ").Append(kind == "topup" ? "رصيد زيادة" : "باقة «" + plan + "»").Append(" مستني موافقة الإدارة من ").Append(ShopRent.When(at)).Append(".");
            if (amount > 0)
            {
                bool usd = Money.Foreign(c, s); decimal rate = usd ? Money.Rate(c) : 1;
                Func<decimal, string> money = v => usd ? Money.Usd(v, rate).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " دولار"
                                                       : v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " ج.م";
                var off = new List<string>();
                if (coupon > 0) off.Add((appGift ? "كود هدية الأبلكيشن " : "الكوبون ") + money(coupon));
                if (invite > 0) off.Add("خصم «دعوة تاجر» " + money(invite));
                sb.Append(" مبلغ الطلب ده ").Append(money(amount)).Append(off.Count > 0 ? " بعد " + string.Join(" و", off) : "")
                  .Append(": ده المبلغ الصح اللي يحوّله. لو قال إنه حوّله، ماتقارنوش بسعر الباقة في الأسعار وماتقولش إن فيه فرق.");
            }
            sb.Append(" الإدارة بتراجع التحويل وتوافق، وبعدها بيشتغل لوحده. لو عدّى يوم شغل من غير موافقة افتحله تذكرة.\n");
        }

        // The end of his assistant's instructions as saved now (2026-12-27, store 273: سيلّي said «اتضافت القاعدة», then hours later
        // «ماحفظتهاش فعلًا» although add_rule had saved it: the chat's history keeps the words, not the tool's answer, so it doubted
        // itself). add_rule puts a new rule at the end, so the last lines show what was really kept.
        internal const int RulesChars = 900;
        internal static void Rules(StoreInfo s, StringBuilder sb)
        {
            var ins = (s.Instructions ?? "").Trim();
            if (ins.Length == 0) { sb.Append("  - 📝 تعليمات مساعده فاضية: مفيش أي قاعدة محفوظة لمساعد متجره.\n"); return; }
            var lines = ins.Replace("\r\n", "\n").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            var tail = new List<string>(); int len = 0;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                var l = lines[i].Length > RulesChars ? "…" + lines[i].Substring(lines[i].Length - RulesChars) : lines[i];
                if (tail.Count > 0 && len + l.Length > RulesChars) break;
                tail.Insert(0, l); len += l.Length + 1;
            }
            sb.Append("  - 📝 آخر سطور في تعليمات مساعد متجره، زي ما هي محفوظة دلوقتي").Append(tail.Count < lines.Count ? " (قبلها " + (lines.Count - tail.Count) + " سطر تاني)" : "")
              .Append(":\n«").Append(string.Join("\n", tail)).Append("»\n")
              .Append("    القاعدة اللي اتضافت بـ add_rule بتبقى في الآخر هنا. لو قلت قبل كده إن قاعدة اتضافت وهي موجودة هنا، يبقى اتحفظت فعلًا: ماتقولش أبدًا إنك ماحفظتهاش. ")
              .Append("ولو قاعدة قلت إنها اتضافت مش موجودة هنا، احفظها تاني بـ add_rule من غير ما تسأله (إلا لو هو طلب يشيلها).\n");
        }
    }
}
