// A second WhatsApp number for the same account, proved by a code (2026-12-11). The user: a merchant may talk to Sellybot from two
// numbers (his own and another), and the one that isn't on the account was refused («الرقم ده مش متسجل») until a support ticket
// was opened. Now: the number that isn't registered says whose account it is, the code goes to the number that IS registered, and he
// sends the code back from the new number; it then counts as the same account's (dbo.OwnerPhones), so files, texts and everything
// that finds the merchant by his number (OwnerFiles.StoresOf: files, سيلّي's account note, tickets, ratings) work from both.
//
// Steps (dbo.WaVerifies.Step), all code-driven, none of it by Claude (it only starts it, tool link_other_number):
//   1  «ابعتلي الرقم اللي حسابك مسجّل بيه (أو الإيميل)»  -> the account is found; its number is shown masked, never whole
//   2  «أبعت كود تأكيد على الرقم ده؟»                    -> ايوه: the 6-digit code goes to the registered number, from Sellybot's number
//   3  the code, back from the new number               -> right: the number is added; the registered number is told
// Limits: 6 lookups an hour per chat, 3 codes a day to one registered number, a code lives 15 minutes, 5 wrong tries close it.
// The registered number can remove an added one: «شيل رقم 0101…».
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Hosting;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class WaVerify
    {
        public const string ToolName = "link_other_number";
        const int OpenMinutes = 30, CodeMinutes = 15, MaxTries = 5;

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"
IF OBJECT_ID('dbo.OwnerPhones') IS NULL
  CREATE TABLE dbo.OwnerPhones(Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL, Phone NVARCHAR(20) NOT NULL,
    AddedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), Via NVARCHAR(20) NULL);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='UX_OwnerPhones')
  CREATE UNIQUE INDEX UX_OwnerPhones ON dbo.OwnerPhones(StoreId, Phone);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_OwnerPhones_Phone')
  CREATE INDEX IX_OwnerPhones_Phone ON dbo.OwnerPhones(Phone);
IF OBJECT_ID('dbo.WaVerifies') IS NULL
  CREATE TABLE dbo.WaVerifies(Id INT IDENTITY(1,1) PRIMARY KEY, SiteId INT NOT NULL, ChatId NVARCHAR(100) NOT NULL, Line INT NOT NULL DEFAULT 0,
    Phone NVARCHAR(20) NOT NULL, Step TINYINT NOT NULL DEFAULT 1, TargetStoreId INT NULL, TargetPhone NVARCHAR(20) NULL,
    Code NVARCHAR(10) NULL, CodeAt DATETIME2 NULL, Tries INT NOT NULL DEFAULT 0,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), DoneAt DATETIME2 NULL, Result NVARCHAR(20) NULL);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_WaVerifies_Chat')
  CREATE INDEX IX_WaVerifies_Chat ON dbo.WaVerifies(SiteId, ChatId, DoneAt);", c)) cmd.ExecuteNonQuery();
        }

        // the stores that carry this number as an added one (OwnerFiles.StoresOf adds them to the registered number's)
        internal static List<int> StoreIdsOf(SqlConnection c, string norm)
        {
            var ids = new List<int>();
            try
            {
                using (var cmd = Db.Cmd(c, "SELECT StoreId FROM dbo.OwnerPhones WHERE Phone=@p ORDER BY AddedAt DESC", "@p", norm))
                using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(r.GetInt32(0));
            }
            catch (Exception ex) { Log.Error(ex); }
            return ids;
        }

        class Open { public int Id, Step, Line, TargetStoreId, Tries; public string Phone, TargetPhone, Code; public DateTime? CodeAt; }

        static Open Find(SqlConnection c, int siteId, string chatKey)
        {
            using (var cmd = Db.Cmd(c, @"SELECT TOP 1 Id, Step, Line, ISNULL(TargetStoreId,0), Tries, Phone, TargetPhone, Code, CodeAt FROM dbo.WaVerifies
                WHERE SiteId=@s AND ChatId=@c AND DoneAt IS NULL AND At > DATEADD(MINUTE,-@m,SYSUTCDATETIME()) ORDER BY Id DESC", "@s", siteId, "@c", chatKey, "@m", OpenMinutes))
            using (var r = cmd.ExecuteReader())
                return r.Read() ? new Open { Id = (int)r[0], Step = Convert.ToInt32(r[1]), Line = (int)r[2], TargetStoreId = (int)r[3], Tries = (int)r[4], Phone = r[5] as string,
                    TargetPhone = r[6] as string, Code = r[7] as string, CodeAt = r[8] as DateTime? } : null;
        }
        static void Done(SqlConnection c, int id, string result)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.WaVerifies SET DoneAt=SYSUTCDATETIME(), Result=@r WHERE Id=@i", "@r", (object)result ?? DBNull.Value, "@i", id)) cmd.ExecuteNonQuery();
        }

        // «0101•••••18»: enough to know which number, never the whole of it
        public static string Mask(string norm)
        {
            if (string.IsNullOrEmpty(norm) || norm.Length < 8) return "••••";
            string local = norm.StartsWith("20") && norm.Length == 12 ? "0" + norm.Substring(2) : norm;
            return local.Substring(0, 3) + new string('•', Math.Max(3, local.Length - 5)) + local.Substring(local.Length - 2);
        }
        static string Ltr(string s) { return WaTicket.Ltr(s); }
        static string Local(string norm) { return norm != null && norm.StartsWith("20") && norm.Length == 12 ? "0" + norm.Substring(2) : (norm ?? ""); }

        // ---------- the assistant starts it (or OwnerFiles, when a file comes from a number with no account) ----------
        // 1 = it is open now; the question is asked by whoever started it (the assistant's own reply, or OwnerFiles' answer)
        public static void Start(SqlConnection c, int siteId, string chatKey, int line, string phone)
        {
            var cur = Find(c, siteId, chatKey); if (cur != null && cur.Step == 1) return;   // already waiting for the registered number (a second file in the same batch)
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.WaVerifies SET DoneAt=SYSUTCDATETIME(), Result='again' WHERE SiteId=@s AND ChatId=@c AND DoneAt IS NULL;
                INSERT INTO dbo.WaVerifies(SiteId, ChatId, Line, Phone) VALUES(@s, @c, @l, @p);", "@s", siteId, "@c", chatKey, "@l", line, "@p", phone)) cmd.ExecuteNonQuery();
        }

        public const string AskText = "تمام 👌 هتأكد إنك صاحب الحساب وبعدها أضيف رقمك ده عليه.\nابعتلي *الرقم اللي حسابك مسجّل بيه* (أو *إيميل الحساب*)، وهبعت كود تأكيد على الرقم المسجّل.\n_لو حبيت توقف ابعت «إلغاء»._";

        public static ChatHandler.ExtraTool Tool(StoreInfo s, string chatKey, int line)
        {
            return new ChatHandler.ExtraTool
            {
                Def = new Tool
                {
                    Name = ToolName,
                    Description = "يبدأ ربط رقم الواتساب اللي التاجر بيكلّمنا منه (وماعليهوش حساب) بحسابه الموجود على رقم تاني: السيستم بيسأله عن الرقم المسجّل أو الإيميل، وبيبعت كود تأكيد على الرقم المسجّل، والتاجر يبعته هنا من الرقم الجديد، ولما يطابق الرقم بيتضاف لنفس الحساب ويقدر يبعت ملفات وكلام من الرقمين. استخدمها بدل ما تفتح تذكرة.",
                    InputSchema = new InputSchema { Properties = new Dictionary<string, JsonElement>(), Required = new List<string>() },
                },
                Run = tu => StartTool(s.Id, chatKey, line),
                Prompt = "\n- لو التاجر بيكلمك من رقم مفيش عليه حساب (ظاهر في حالة الحساب فوق) وقال إن حسابه على رقم تاني، أو إن ده رقمه التاني، أو عايز يبعت ملفات أو داتا لحسابه من الرقم ده: استخدم أداة " + ToolName + " على طول، وهي بتتأكد إنه صاحب الحساب بكود يتبعت على رقمه المسجّل. بدل ما تفتحله تذكرة. " +
                         "انت ماتطلبش كود ولا رقم غير اللي الأداة قالتلك تطلبه، وماتقولش إن الرقم اتضاف: السيستم هو اللي بيقول بعد ما الكود يطابق.",
            };
        }

        static async Task<string> StartTool(int siteId, string chatKey, int line)
        {
            try
            {
                string phone = await WaTicket.PhoneOf(siteId, chatKey, line);
                phone = Offers.Norm(phone);
                if (phone == null) return "رقمه مخفي (واتساب مدخّله باسم مستخدم) فمينفعش أربطه بكود. افتحله تذكرة بأداة support_ticket وقوله إن الفريق هيكمّل معاه.";
                using (var c = Db.Open())
                {
                    var has = OwnerFiles.StoresOf(c, siteId, phone);
                    if (has.Count > 0) return "الرقم ده متسجّل أصلًا على حساب «" + has[0].Name + "»، فمفيش داعي لأي ربط. قوله كده، وإنه يقدر يبعت ملفاته هنا على طول.";
                    Start(c, siteId, chatKey, line, phone);
                }
                return "اتفتح الربط. ردك دلوقتي قصير: اطلب منه يبعتلك *الرقم اللي حسابه مسجّل بيه* (أو إيميل الحساب)، وقوله إنك هتبعت كود تأكيد على الرقم المسجّل وهو يبعته هنا. ماتطلبش منه حاجة تانية، والسيستم بيكمّل معاه خطوة خطوة.";
            }
            catch (Exception ex) { Log.Error(ex); return "حصلت مشكلة. افتحله تذكرة بأداة support_ticket."; }
        }

        // for the assistant's prompt while it is open: what the system waits for, so a question in the middle is answered and asked again
        public static string Note(SqlConnection c, int siteId, string chatKey)
        {
            try
            {
                var o = Find(c, siteId, chatKey); if (o == null) return "";
                string wait = o.Step == 1 ? "رقم حسابه المسجّل (أو إيميل الحساب)" : o.Step == 2 ? "إنه يقول «ايوه» عشان يتبعت كود التأكيد على " + Mask(o.TargetPhone) + " (أو «إلغاء»)" : "الكود (6 أرقام) اللي وصله على " + Mask(o.TargetPhone) + " (أو «ابعت تاني» لو ماوصلوش)";
                return "\n- التاجر ده في وسط ربط رقمه برقم حسابه الموجود على رقم تاني، والسيستم مستني منه: " + wait + ". لو كلامه الأخير مش ده، رد عليه باختصار واطلب منه نفس الحاجة. ماتفتحش تذكرة، ومتقولش إن الرقم اتربط: السيستم هو اللي بيقول.";
            }
            catch (Exception ex) { Log.Error(ex); return ""; }
        }

        // ---------- each answer ----------
        static readonly Regex CancelRx = new Regex(@"^\s*(إلغاء|الغاء|الغي|إلغي|كانسل|cancel|stop|وقف|خلاص مش عايز|مش عايز)\s*[.!]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex YesRx = new Regex(@"^\s*(1|١|اه|آه|أه|ايوه|أيوه|ايوة|أيوة|تمام|ماشي|اوك|أوك|ok|okay|yes|موافق|ابعت|ابعته|ابعتو|ابعتوه|ابعتلي|حلو)\s*[.!]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex NoRx = new Regex(@"^\s*(2|٢|لا|لأ|لاء|no|مش عايز|مش هو)\s*[.!]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex AgainRx = new Regex(@"^\s*(ابعت|ابعتو|ابعتوه|ابعتلي|ابعته)?\s*(تاني|تانى|كمان مرة|كمان مره|الكود تاني|كود جديد|resend)\s*[.!]*\s*$", RegexOptions.IgnoreCase);
        static readonly Regex EmailRx = new Regex(@"^[^\s@]+@[^\s@]+\.[^\s@]{2,}$");
        static readonly Regex PhoneTextRx = new Regex(@"^[\d٠-٩+\s\-()]{9,22}$");
        static readonly Regex RemoveRx = new Regex(@"^\s*(شيل|امسح|احذف|الغي|ألغي|فك)\s+(ربط\s+)?(الرقم|رقم)\s+([\d٠-٩+\s\-()]{9,22})\s*$", RegexOptions.IgnoreCase);

        // true = the message was an answer here (the assistant doesn't answer it)
        public static bool Intercept(SqlConnection c, StoreInfo s, string chatKey, string chat, string text, int line)
        {
            if (s == null || s.Slug != SiteBot.Slug || string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            var o = Find(c, s.Id, chatKey);
            if (o == null) return Remove(c, s, chatKey, chat, text, line);
            if (WhatsAppBot.OwnerPaused(c, s.Id, chatKey, line)) return false;   // the team is answering this chat by hand
            int sid = s.Id; string say;

            if (CancelRx.IsMatch(text))
            {
                Done(c, o.Id, "cancel");
                say = "تمام، وقفت الربط 👍 ولو حبيت تكمّله بعدين قولّي «رقمي التاني».";
            }
            else if (o.Step == 1)
            {
                string tail = Regex.Replace(text, @"\s+", "");
                bool email = EmailRx.IsMatch(tail), phoneLike = !email && PhoneTextRx.IsMatch(text);
                if (!email && !phoneLike) return false;   // a question: the assistant answers it and asks again (Note)
                if (!Web.Allow("wa-vf-look:" + s.Id + ":" + chatKey, 6, TimeSpan.FromHours(1)))
                    say = "جرّبت كتير في ساعة 🙏 استنى شوية وجرّب تاني، أو قولّي لو عايز أفتحلك تذكرة للفريق.";
                else
                {
                    StoreInfo st = null; string norm = null;
                    if (email)
                    {
                        using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.Stores WHERE IsAdmin=0 AND ParentId IS NULL AND Id<>@site AND OwnerEmail=@e ORDER BY CreatedAt DESC", "@site", s.Id, "@e", tail.ToLowerInvariant()))
                        { var v = cmd.ExecuteScalar(); if (v is int) st = Db.StoreById(c, (int)v); }
                    }
                    else
                    {
                        norm = Offers.Norm(text);
                        if (norm != null) { var l = OwnerFiles.StoresOf(c, s.Id, norm); if (l.Count > 0) st = l[0]; }
                    }
                    string target = st == null ? null : Offers.Norm(st.OwnerPhone);
                    if (st == null)
                        say = "ملقتش حساب " + (email ? "بالإيميل ده" : "مسجّل بالرقم ده") + " 🤔 اتأكد منه وابعته تاني" + (email ? "" : "، أو ابعت *إيميل الحساب*") + ".\nولو لسه ماعندكش حساب ابعت «اعملي حساب».";
                    else if (target == null || target.Length < 10)
                        say = "لقيت الحساب «" + st.Name + "» بس مفيش عليه رقم واتساب نقدر نبعتله كود. ابعتلي «افتحلي تذكرة» والفريق هيتأكد منك ويضيف رقمك.";
                    else if (target == o.Phone || OwnerFiles.StoresOf(c, s.Id, o.Phone).Any(x => x.Id == st.Id))
                        { Done(c, o.Id, "same"); say = "الرقم ده متسجّل على حسابك «" + st.Name + "» أصلًا 👌 ابعت ملفاتك هنا على طول."; }
                    else
                    {
                        using (var cmd = Db.Cmd(c, "UPDATE dbo.WaVerifies SET Step=2, TargetStoreId=@t, TargetPhone=@p WHERE Id=@i", "@t", st.Id, "@p", target, "@i", o.Id)) cmd.ExecuteNonQuery();
                        say = "لقيت حساب «" + st.Name + "» مسجّل برقم *" + Ltr(Mask(target)) + "*.\nأبعت كود تأكيد على الرقم ده على واتساب؟ ابعت *ايوه* أو *إلغاء*.\n_الكود هيوصل للرقم المسجّل، وانت تبعته لي هنا من الرقم ده._";
                    }
                }
            }
            else if (o.Step == 2 && YesRx.IsMatch(text))
            {
                SendCode(c, s, o, chatKey, chat, line);
                return true;
            }
            else if (o.Step == 2 && NoRx.IsMatch(text))
            {
                using (var cmd = Db.Cmd(c, "UPDATE dbo.WaVerifies SET Step=1, TargetStoreId=NULL, TargetPhone=NULL WHERE Id=@i", "@i", o.Id)) cmd.ExecuteNonQuery();
                say = "تمام 👍 ابعتلي *الرقم المسجّل* (أو *إيميل الحساب*) الصح.";
            }
            else if (o.Step == 3 && AgainRx.IsMatch(text))
            {
                SendCode(c, s, o, chatKey, chat, line);
                return true;
            }
            else if (o.Step == 3)
            {
                var digits = Regex.Replace(Offers_ToLatin(text), @"\D", "");
                if (digits.Length != 6 || text.Length > 40) return false;   // not a code: a question, the assistant answers it
                if (!o.CodeAt.HasValue || DateTime.UtcNow - DateTime.SpecifyKind(o.CodeAt.Value, DateTimeKind.Utc) > TimeSpan.FromMinutes(CodeMinutes))
                    say = "الكود انتهى (بيعيش " + CodeMinutes + " دقيقة) 🙏 ابعت *ابعت تاني* وأبعتلك كود جديد.";
                else if (CryptographicEquals(digits, o.Code))
                {
                    var st = Db.StoreById(c, o.TargetStoreId);
                    if (st == null) { Done(c, o.Id, "gone"); say = "الحساب مبقاش موجود 🙏 ابعت «رقمي التاني» نبدأ من الأول."; }
                    else
                    {
                        using (var cmd = Db.Cmd(c, "IF NOT EXISTS (SELECT 1 FROM dbo.OwnerPhones WHERE StoreId=@s AND Phone=@p) INSERT INTO dbo.OwnerPhones(StoreId, Phone, Via) VALUES(@s, @p, 'code')", "@s", st.Id, "@p", o.Phone)) cmd.ExecuteNonQuery();
                        Done(c, o.Id, "ok");
                        WaTrace.Add(c, s.Id, line, chatKey, null, "🔐 ربط رقم تاني", "sb_verify", "رقم " + Mask(o.Phone) + " اتضاف لحساب «" + st.Name + "» بكود على " + Mask(o.TargetPhone));
                        say = "✅ تمام، رقمك ده بقى مربوط بحساب *«" + st.Name + "»* 🎉\nتقدر تبعتلي منه ملفات ونصوص للمساعد أو لمتجرك زي الرقم الأصلي بالظبط. ابعت ملفاتك دلوقتي 👌";
                        Notify(s, o, st);
                    }
                }
                else
                {
                    int left = MaxTries - o.Tries - 1;
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.WaVerifies SET Tries=Tries+1 WHERE Id=@i", "@i", o.Id)) cmd.ExecuteNonQuery();
                    if (left <= 0) { Done(c, o.Id, "tries"); say = "الكود غلط 5 مرات فقفلت الربط عشان أمانك 🔒 ابعت «رقمي التاني» لو عايز تبدأ من الأول."; }
                    else say = "الكود ده مش مظبوط 🙏 راجعه على الرسالة اللي وصلت على الرقم المسجّل وابعته تاني (فاضل " + left + " " + (left == 1 ? "محاولة" : "محاولات") + ").";
                }
            }
            else return false;   // anything else: the assistant answers it and asks for what is waited for (Note)

            WaSignup.Send(sid, chatKey, chat, line, say, "sb-vf-" + o.Id + "-" + o.Step + "-" + DateTime.UtcNow.Ticks);
            return true;
        }

        static string Offers_ToLatin(string t) { return ShopifyAdmin.ToLatinDigits(t ?? ""); }
        static bool CryptographicEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i];
            return d == 0;
        }

        // the code, to the registered number (from Sellybot's number); the chat that asked hears where it went
        static bool SendCode(SqlConnection c, StoreInfo site, Open o, string chatKey, string chat, int line)
        {
            int sid = site.Id;
            if (!Web.Allow("wa-vf-code:" + o.TargetPhone, 3, TimeSpan.FromDays(1)))
            {
                WaSignup.Send(sid, chatKey, chat, line, "اتبعت 3 أكواد للرقم المسجّل النهارده فوقفت عشان أمانه 🔒 جرّب بكرة، أو قولّي «افتحلي تذكرة» والفريق يساعدك.", "sb-vf-cap-" + o.Id);
                return true;
            }
            if (!Web.Allow("wa-vf-code-chat:" + sid + ":" + chatKey, 1, TimeSpan.FromSeconds(45)))
            {
                WaSignup.Send(sid, chatKey, chat, line, "لسه باعتلك كود حالًا 👌 استنى دقيقة لو ماوصلش وابعت «ابعت تاني».", "sb-vf-wait-" + o.Id + "-" + DateTime.UtcNow.Ticks);
                return true;
            }
            string code = RandomNumberGenerator_Six();
            using (var cmd = Db.Cmd(c, "UPDATE dbo.WaVerifies SET Step=3, Code=@k, CodeAt=SYSUTCDATETIME(), Tries=0 WHERE Id=@i", "@k", code, "@i", o.Id)) cmd.ExecuteNonQuery();
            var st = Db.StoreById(c, o.TargetStoreId);
            string text = "🔐 *كود تأكيد Sellybot: " + code + "*\n\nالرقم *" + Ltr("+" + o.Phone) + "* بيطلب يتضاف لحسابك " + (st != null ? "«" + st.Name + "» " : "") + "عشان يبعت ملفات وكلام لـ Sellybot باسمك.\n" +
                          "لو ده رقمك: ابعت الكود ده لـ Sellybot من الرقم ده (هو مستنيه، وبيعيش " + CodeMinutes + " دقيقة).\nلو مش انت: تجاهل الرسالة ومتبعتش الكود لحد.";
            string target = o.TargetPhone; int oid = o.Id, tl = line;
            string masked = Mask(target);
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                string say;
                try
                {
                    string token, from;
                    using (var c2 = Db.Open()) { var s2 = Db.StoreById(c2, sid); token = s2 == null ? null : WaAccount.Token(c2, s2); from = s2 == null ? null : WaLines.InstanceOf(c2, s2, tl); }
                    if (token == null || string.IsNullOrEmpty(from)) throw new WaException("رقم واتساب Sellybot مش جاهز");
                    await Wapilot.Send(token, from, target + "@c.us", text, "sb-vf-code-" + oid + "-" + DateTime.UtcNow.Ticks);
                    say = "بعتلك الكود على *" + Ltr(masked) + "* على واتساب 📲\nابعتهولي هنا (6 أرقام) خلال " + CodeMinutes + " دقيقة.\n_لو ماوصلش اكتب «ابعت تاني»._";
                    using (var c2 = Db.Open()) WaTrace.Add(c2, sid, tl, chatKey, null, "🔐 كود ربط رقم", "sb_verify", "كود اتبعت على الرقم المسجّل " + masked);
                }
                catch (Exception ex)
                {
                    if (!(ex is WaException)) Log.Error(ex);
                    using (var c2 = Db.Open()) using (var cmd = Db.Cmd(c2, "UPDATE dbo.WaVerifies SET Step=2, Code=NULL WHERE Id=@i", "@i", oid)) cmd.ExecuteNonQuery();
                    say = "مقدرتش أبعت الكود على *" + Ltr(masked) + "* على واتساب 🙏 (ممكن الرقم مش عليه واتساب).\nلو عايز، قولّي «افتحلي تذكرة» والفريق يتأكد منك ويضيف رقمك.";
                }
                WaSignup.Send(sid, chatKey, chat, tl, say, "sb-vf-sent-" + oid + "-" + DateTime.UtcNow.Ticks);
            });
            return true;
        }

        static string RandomNumberGenerator_Six()
        {
            var b = new byte[4]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(b);
            return (BitConverter.ToUInt32(b, 0) % 900000 + 100000).ToString();
        }

        // the registered number hears that a number was added, and how to take it off
        static void Notify(StoreInfo site, Open o, StoreInfo st)
        {
            int sid = site.Id, line = o.Line; string target = o.TargetPhone, added = o.Phone; string name = st.Name; int oid = o.Id;
            HostingEnvironment.QueueBackgroundWorkItem(async ct =>
            {
                try
                {
                    string token, from;
                    using (var c = Db.Open()) { var s2 = Db.StoreById(c, sid); token = s2 == null ? null : WaAccount.Token(c, s2); from = s2 == null ? null : WaLines.InstanceOf(c, s2, line); }
                    if (token == null || string.IsNullOrEmpty(from)) return;
                    await Wapilot.Send(token, from, target + "@c.us", "✅ الرقم *" + Ltr("+" + added) + "* اتضاف لحسابك «" + name + "» على Sellybot، وبقى يقدر يبعت ملفات ونصوص باسمك.\nلو مش انت اللي طلبت ده، ابعتلي هنا: *شيل رقم " + Local(added) + "* وهشيله فورًا.", "sb-vf-note-" + oid);
                }
                catch (Exception ex) { if (!(ex is WaException)) Log.Error(ex); }
            });
        }

        // «شيل رقم 0101…» from the registered number (or from another already added): the added number stops counting as his
        static bool Remove(SqlConnection c, StoreInfo s, string chatKey, string chat, string text, int line)
        {
            var m = RemoveRx.Match(text); if (!m.Success) return false;
            string from = Offers.Norm(WaChat.Digits(chatKey)), gone = Offers.Norm(m.Groups[4].Value);
            if (from == null || gone == null) return false;
            var mine = OwnerFiles.StoresOf(c, s.Id, from);
            if (mine.Count == 0) return false;
            int removed = 0;
            foreach (var st in mine)
                using (var cmd = Db.Cmd(c, "DELETE FROM dbo.OwnerPhones WHERE StoreId=@s AND Phone=@p", "@s", st.Id, "@p", gone)) removed += cmd.ExecuteNonQuery();
            string say = removed > 0 ? "تمام ✅ شيلت الرقم *" + Ltr(Local(gone)) + "* من حسابك، ومبقاش يقدر يبعت باسمك." : "الرقم ده مش من الأرقام اللي اتضافت على حسابك 🤔";
            if (removed > 0) WaTrace.Add(c, s.Id, line, chatKey, null, "🔐 شيل رقم", "sb_verify", "رقم " + Mask(gone) + " اتشال من حساب «" + mine[0].Name + "» بطلب صاحبه");
            WaSignup.Send(s.Id, chatKey, chat, line, say, "sb-vf-rm-" + DateTime.UtcNow.Ticks);
            return true;
        }
    }
}
