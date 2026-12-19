// «الأوردر اتأخر ليه؟»: when a customer asks why an order is late, the assistant calls order_late and the store is told at once, with
// the order's number and the customer's number: a WhatsApp alert to the owner (or the team in turn), a 🔔 in the phone app and a row
// in the dashboard's handoff list. Unlike call_owner (Handoff.cs) it does NOT make the assistant step aside and it doesn't need the
// handoff switch or its plan gate: the customer is still answered (from the order's real status when the store has it) and told
// that the store was informed. One alert per customer and order every 6 hours, 3 a day per customer.
// The 🔔 is the existing kind «handoff» (no new kind: installed phones drop unknown ones, see StoreEvents).
// When the store is a «متجري» one, the alert also says the order's status, when it was made, how many days ago and its tracking number.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using System.Threading.Tasks;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class OrderDelay
    {
        public const string ToolName = "order_late";
        const string Base = "⏰ تأخر أوردر";
        const int RepeatHours = 6, PerDay = 3;

        // channel "wa": chatKey = the customer's number; the others: the customer's number comes in the call
        public static ChatHandler.ExtraTool Tool(StoreInfo s, string channel, string chatKey, int line = 0)
        {
            bool web = channel != "wa";
            var props = new Dictionary<string, JsonElement>
            {
                ["order_number"] = JsonSerializer.SerializeToElement(new { type = "string", description = "رقم الأوردر اللي الزبون بيسأل عنه (أرقام بس، زي 1042). سيبه فاضي لو الزبون مش فاكره أو ماقالوش." }),
                ["what"] = JsonSerializer.SerializeToElement(new { type = "string", description = "الزبون قال إيه بالظبط عن التأخير، في جملة أو اتنين (مثلًا: الأوردر عدّى له 5 أيام ولسه ماوصلش)." }),
            };
            var required = new List<string> { "what" };
            if (web)
            {
                props["phone"] = JsonSerializer.SerializeToElement(new { type = "string", description = "رقم موبايل الزبون (واتساب) زي ما كتبه، عشان صاحب المتجر يكلّمه." });
                required.Add("phone");
            }
            return new ChatHandler.ExtraTool
            {
                Def = new Tool
                {
                    Name = ToolName,
                    Description = "بيبلّغ صاحب المتجر فورًا إن زبون بيسأل عن تأخر أوردر، ومعاه رقم الأوردر" + (web ? " ورقم الزبون" : "") + ". ماله علاقة بإنك بتكمّل ردك على الزبون.",
                    InputSchema = new InputSchema { Properties = props, Required = required },
                },
                Run = tu => Alert(s.Id, channel, chatKey, ChatHandler.Arg(tu, "order_number"), ChatHandler.Arg(tu, "what"), web ? ChatHandler.Arg(tu, "phone") : null, line),
                Prompt = "\n- لو الزبون بيسأل ليه الأوردر اتأخر، أو فين أوردره وهو متأخر عليه، أو بيشتكي من التأخير: رد عليه من حالة الطلب الحقيقية لو فيه أداة بتجيبها، وبعدين استخدم أداة " + ToolName + " فورًا عشان صاحب المتجر يتبلّغ برقم الأوردر ورقم الزبون. " +
                         (web ? "اطلب رقم موبايله (واتساب) لو ماقالوش. " : "") + "اسأله عن رقم الأوردر مرة واحدة لو ماقالوش، ولو مش فاكره استخدم الأداة من غيره. ماتألفش سبب للتأخير وماتوعدش بميعاد، وقوله إنك بلّغت المتجر وهيتابعوا معاه. ماتقفلش المحادثة ولا تسكت: كمّل ساعده."
            };
        }

        static async Task<string> Alert(int storeId, string channel, string chatKey, string numberArg, string what, string phoneArg, int line)
        {
            what = Cut((what ?? "").Trim(), 300);
            if (what.Length == 0) return "اكتب الزبون قال إيه عن التأخير.";
            string number = Regex.Replace(ShopJson.Digits(numberArg ?? ""), @"\D", ""); if (number.Length > 12) number = number.Substring(0, 12);
            try
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId);
                    if (s == null || s.Slug == SiteBot.Slug) return "مش متاح هنا.";
                    string phone = channel == "wa" ? WaChat.Digits(chatKey) ?? WhatsAppBot.KnownPhone(s.Id, line, chatKey) : WaChat.Phone(phoneArg);
                    if (phone == null && channel != "wa") return "محتاج رقم موبايل الزبون (واتساب) الأول. اطلبه منه، وبعدين استخدم الأداة تاني ومعاها الرقم.";

                    // what the store itself knows about the order («متجري» only): the order he named, or his latest one on this number
                    string known; string no = Known(c, s, number, phone, out known);
                    string reason = Base + (no.Length > 0 ? " #" + no : "");

                    using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Handoffs WHERE StoreId=@s AND (Phone=@p OR ChatKey=@k) AND Reason LIKE @r AND CreatedAt > DATEADD(HOUR,-@h,SYSUTCDATETIME())",
                        "@s", s.Id, "@p", phone, "@k", Cut(chatKey, 100), "@r", reason + "%", "@h", RepeatHours))
                        if ((int)cmd.ExecuteScalar() > 0) return "صاحب المتجر اتبلّغ بالتأخير ده من شوية. طمّن الزبون إن المتجر بيتابع، وماتحددش ميعاد.";
                    if (!Web.Allow("order-late:" + s.Id + ":" + (phone ?? chatKey), PerDay, TimeSpan.FromHours(24))) return "صاحب المتجر اتبلّغ أكتر من مرة النهارده. طمّن الزبون إن المتجر بيتابع، وماتحددش ميعاد.";

                    long id;
                    using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Handoffs(StoreId, Channel, ChatKey, Phone, Reason, Status, Line) OUTPUT INSERTED.Id VALUES(@s, @ch, @k, @p, @r, 'pending', @l)",
                        "@s", s.Id, "@ch", channel, "@k", Cut(chatKey, 100), "@p", phone, "@r", Cut(reason + " — " + what, 400), "@l", channel == "wa" ? (object)line : DBNull.Value))
                        id = Convert.ToInt64(cmd.ExecuteScalar());
                    if (channel != "web") Inbox.Flag(c, s.Id, channel == "wa" ? Inbox.WaChan(line) : channel, chatKey);   // SellyChat: waiting for someone
                    string shown = (no.Length > 0 ? "أوردر #" + no : "أوردر (رقمه مش معروف)") + (known.Length > 0 ? " — " + known.Replace("\n", " · ") : "");
                    StoreEvents.Handoff(c, s, id, channel, Cut(chatKey, 100), line, "تأخر أوردر", shown + " — " + what, phone, "⏰ زبون بيسأل عن تأخر أوردر");   // the owner's phone app

                    string wroteTo = null;
                    if (channel == "wa")
                    {
                        var lines = WaLines.All(c, s);
                        int at = lines.FindIndex(l => l.Id == line);
                        if (lines.Count > 1 && at >= 0) wroteTo = lines[at].Label(at);
                    }
                    var sent = await Team.Send(c, s, Message(channel, no, known, what, phone, wroteTo), "sb-late-" + id);
                    string status, note = sent.Error;
                    if (sent.Name == null && string.IsNullOrEmpty(s.OwnerPhone)) { status = "noalert"; note = "مفيش رقم ليك في الإعدادات، فالتنبيه ماوصلكش على الواتساب"; }
                    else status = sent.Error == null ? "sent" : "failed";
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.Handoffs SET Status=@st, Note=@n, ToName=@tn, ToPhone=@tp WHERE Id=@id", "@st", status, "@n", (object)Cut(note, 300) ?? DBNull.Value,
                        "@tn", (object)Cut(sent.Name, 60) ?? DBNull.Value, "@tp", (object)sent.Phone ?? DBNull.Value, "@id", id)) cmd.ExecuteNonQuery();
                    return "✅ صاحب المتجر اتبلّغ فورًا بتأخر الأوردر" + (no.Length > 0 ? " رقم " + no : "") + " وهيتابع. قول للزبون كده بجملة قصيرة ومطمّنة، وكمّل ساعده في أي حاجة تانية. ماتألفش سبب للتأخير وماتحددش ميعاد.";
                }
            }
            catch (Exception ex) { Log.Error(ex); return "حصلت مشكلة وإحنا بنبلّغ صاحب المتجر. اعتذر للزبون وقوله يكلّم المتجر مباشرة."; }
        }

        // «متجري» orders: returns the order's number ("" when it isn't known) and a short line about it (status, date, days, tracking)
        static string Known(SqlConnection c, StoreInfo s, string number, string phone, out string line)
        {
            line = "";
            if (phone == null) return number;   // WhatsApp hides his number: nothing to check the order against
            try
            {
                if (!Shops.Ready || Shops.ByStore(c, s.Id) == null) return number;   // not a «متجري» store (the orders are there even while the store is closed)
                ShopOrder o = null; int no; int.TryParse(number, out no);
                string local = Offers.Norm(phone) ?? phone;   // the way the store keeps a customer's number (20...)
                if (no > 0) o = ShopOrders.ByNo(c, s.Id, no);
                if (o != null && o.Phone != local && o.Phone2 != local) o = null;   // another customer's order number: not his
                if (o == null && no == 0)
                {
                    long oid = 0;
                    using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.ShopOrders WHERE StoreId=@s AND (Phone=@p OR Phone2=@p) AND Status NOT IN ('cancelled','delivered') ORDER BY Id DESC", "@s", s.Id, "@p", local))
                    { var v = cmd.ExecuteScalar(); if (v != null && v != DBNull.Value) oid = Convert.ToInt64(v); }
                    if (oid > 0) o = ShopOrders.ById(c, s.Id, oid);
                }
                if (o == null) return number;
                int days = Math.Max(0, (int)(DateTime.UtcNow - DateTime.SpecifyKind(o.CreatedAt, DateTimeKind.Utc)).TotalDays);
                var sb = new StringBuilder("حالته عندك «").Append(ShopOrders.StatusText(o.Status)).Append("»، من ").Append(ShopPromo.Local(o.CreatedAt).Replace("T", " ")).Append(days > 0 ? " (من " + days + " يوم)" : " (النهارده)");
                if (!string.IsNullOrEmpty(o.Tracking)) sb.Append("، رقم التتبع: ").Append(o.Tracking).Append(string.IsNullOrEmpty(o.Carrier) ? "" : " (" + o.Carrier + ")");
                line = sb.ToString();
                return Regex.Replace(o.NoText ?? "", @"\D", "");
            }
            catch (Exception ex) { Log.Error(ex); return number; }
        }

        static string Message(string channel, string no, string known, string what, string phone, string wroteTo)
        {
            var sb = new StringBuilder("⏰ *زبون بيسأل عن تأخر أوردر*").Append(channel == "wa" ? " (على الواتساب)" : channel == "fb" ? " (على المسنجر)" : channel == "ig" ? " (على الإنستجرام)" : channel == "tg" ? " (على تيليجرام)" : " (من شات موقعك)").Append("\n\n");
            if (wroteTo != null) sb.Append("📲 كتب على رقم: ").Append(wroteTo).Append('\n');
            sb.Append("🧾 الأوردر: ").Append(no.Length > 0 ? "*#" + no + "*" : "الزبون ماقالش رقمه").Append('\n');
            if (known.Length > 0) sb.Append("📊 ").Append(known).Append('\n');
            sb.Append("📝 قال: ").Append(what).Append("\n\n");
            if (phone == null) sb.Append("📱 الواتساب مخفي رقمه، فمش ظاهر لنا.\n👈 افتح محادثته من واتساب المتجر أو من «محادثاتي» ورد عليه هناك.\n\n");
            else
            {
                sb.Append("📱 رقمه: +").Append(phone).Append('\n');
                sb.Append("👈 كلّمه على الواتساب: https://wa.me/").Append(phone).Append("\n\n");
            }
            sb.Append("💡 المساعد طمّنه وقاله إنك هتتابع، ومحددش ميعاد.");
            return sb.ToString();
        }

        static string Cut(string s, int n) { return s == null ? null : (s.Length > n ? s.Substring(0, n) : s); }
    }
}
