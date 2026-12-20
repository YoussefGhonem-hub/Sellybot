// Order confirmation on WhatsApp for the stores linked through an app of ours: Salla and Zid (the user, 2026-12-19).
// The same talk as Shopify / EasyOrders / WooCommerce (OrderConfirm.cs, WooConfirm): a new order -> a message from the store's own
// number with its details; «1» writes a note on the order, «2» cancels it there; nobody answered -> Followup.cs.
// One table (dbo.AppConfirms, Src = the platform) and one switch (Stores.AppOcOn / AppOcScope; AppOcAt = when it was turned on: an
// order older than that is never asked about, because the platforms send «order updated» for old orders too). Off until someone turns it on.
// A new platform = one more AppSide, and AppConfirm.Order / Status called from its webhook.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    // an order as the platform's webhook gave it. Open = it can still be confirmed or cancelled
    public class AppOrder
    {
        public string Id, No, First, Phone, Total, Address, StatusText, Link; public bool Cod, Open; public DateTime? At;
        public List<string> Items = new List<string>();
    }

    // what a platform has to know how to do. Each may throw; Say turns that into words for the owner
    public abstract class AppSide
    {
        public abstract string Src { get; }
        public abstract string Name { get; }
        public abstract string Feature { get; }
        public abstract bool Connected(StoreInfo s);
        public abstract Task<AppOrder> Read(int storeId, string orderId);
        public abstract Task Note(int storeId, string orderId, string text);
        public abstract Task Cancel(int storeId, string orderId, string note);
        public abstract string Say(Exception ex);
    }

    public static class AppConfirm
    {
        const int AnswerDays = 7, OldHours = 48;
        static readonly AppSide[] Sides = { new SallaSide(), new ZidSide() };
        static AppSide Side(string src) { return Sides.FirstOrDefault(x => x.Src == src); }

        // a new order, or one that only now became an order (paid, out of draft): the caller has already dropped the rest
        public static void Order(int storeId, string src, AppOrder o) { HostingEnvironment.QueueBackgroundWorkItem(ct => OnOrder(storeId, Side(src), o)); }

        // an old order someone touched now
        internal static bool TooOld(StoreInfo s, AppOrder o)
        {
            var from = DateTime.UtcNow.AddHours(-OldHours); if (s.AppOcAt.HasValue && s.AppOcAt.Value > from) from = s.AppOcAt.Value;
            return o.At == null || o.At.Value < from.AddMinutes(-2);
        }
        static async Task OnOrder(int storeId, AppSide side, AppOrder o)
        {
            try
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId);
                    if (s == null || !s.AppOcOn || s.Status != "active" || !side.Connected(s) || string.IsNullOrEmpty(o.Id)) return;
                    if (TooOld(s, o)) return;
                    using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.AppConfirms WHERE StoreId=@s AND Src=@x AND OrderId=@o", "@s", storeId, "@x", side.Src, "@o", o.Id))
                        if ((int)cmd.ExecuteScalar() > 0) return;

                    string name = "#" + o.No, status = "pending", note = null;
                    if (!o.Open) { status = "skipped"; note = "حالته في " + side.Name + ": " + o.StatusText; }
                    else if (s.AppOcScope != "all" && !o.Cod) { status = "skipped"; note = "مش دفع عند الاستلام (التأكيد شغال على الدفع عند الاستلام بس)"; }
                    else if (o.Phone == null) { status = "skipped"; note = "الأوردر مفيهوش رقم موبايل"; }
                    else if (Billing.Expired(s)) { status = "skipped"; note = "الباقة خلصت"; }
                    else if (!PlanGate.Allows(c, s, side.Feature) || !WaAccount.PlanAllows(c, s, out _)) { status = "skipped"; note = "باقتك الحالية مش شاملة ربط " + side.Name + " والواتساب"; }
                    else if (!Web.Allow("app-oc:" + s.Id, 300, TimeSpan.FromHours(1))) { status = "skipped"; note = "أوردرات كتير في ساعة واحدة"; }

                    long rowId;
                    try
                    {
                        using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.AppConfirms(StoreId, Src, OrderId, OrderName, Customer, Phone, Total, Status, Note)
                            OUTPUT INSERTED.Id VALUES(@s, @x, @o, @n, @cu, @p, @t, @st, @no)", "@s", s.Id, "@x", side.Src, "@o", o.Id, "@n", EasyOrders.Cut(name, 40),
                            "@cu", EasyOrders.Cut(o.First, 100), "@p", o.Phone, "@t", EasyOrders.Cut(o.Total, 40), "@st", status, "@no", EasyOrders.Cut(note, 300)))
                            rowId = Convert.ToInt64(cmd.ExecuteScalar());
                    }
                    catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return; }   // the platform sent it twice at once
                    if (status != "pending") return;
                    var why = await WaNotify.ToCustomer(c, s, o.Phone, Message(s, o, name), "sb-app-" + rowId);
                    if (why != null) Mark(c, rowId, "failed", "الرسالة ماتبعتتش: " + why);
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        static string Message(StoreInfo s, AppOrder o, string name)
        {
            var sb = new StringBuilder();
            sb.Append("أهلًا").Append(string.IsNullOrWhiteSpace(o.First) ? "" : " " + o.First).Append(" 👋\n");
            sb.Append("شكرًا إنك طلبت من *").Append(s.Name).Append("*!\n\n");
            sb.Append("🧾 *طلب رقم ").Append(name).Append("*\n");
            foreach (var line in o.Items) sb.Append("• ").Append(line).Append("\n");
            if (!string.IsNullOrEmpty(o.Total)) sb.Append("💰 الإجمالي: *").Append(o.Total).Append("*\n");
            if (o.Cod) sb.Append("💵 الدفع: كاش عند الاستلام\n");
            if (!string.IsNullOrWhiteSpace(o.Address)) sb.Append("📍 التوصيل: ").Append(EasyOrders.Cut(o.Address, 200)).Append("\n");
            sb.Append("\nمن فضلك أكّد طلبك عشان نبدأ نجهّزه:\n");
            sb.Append("اكتب *1* لتأكيد الطلب ✅\n");
            sb.Append("اكتب *2* لإلغاء الطلب ❌");
            return sb.ToString();
        }

        // the order moved on in the platform (the owner, or the carrier) before the customer answered: stop waiting
        public static void Status(SqlConnection c, int storeId, string src, AppOrder o)
        {
            if (string.IsNullOrEmpty(o.Id) || o.Open) return;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.AppConfirms SET Status='skipped', Note=@n WHERE StoreId=@s AND Src=@x AND OrderId=@o AND Status='pending'",
                "@n", EasyOrders.Cut("اتغيّرت حالته في " + Side(src).Name + " لـ «" + o.StatusText + "» قبل ما الزبون يرد", 300), "@s", storeId, "@x", src, "@o", o.Id)) cmd.ExecuteNonQuery();
        }

        internal static bool Claim(SqlConnection c, long id, bool yes)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.AppConfirms SET Status=@st, AnsweredAt=SYSUTCDATETIME() WHERE Id=@id AND Status='pending'", "@st", yes ? "confirmed" : "cancelled", "@id", id))
                return cmd.ExecuteNonQuery() == 1;
        }

        internal static async Task Act(int storeId, long id, bool yes, string chat, string chatKey)   // ConfirmAnswers
        {
            try
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId); if (s == null) return;
                    string orderId, name; AppSide side;
                    using (var cmd = Db.Cmd(c, "SELECT Src, OrderId, OrderName FROM dbo.AppConfirms WHERE Id=@id", "@id", id))
                    using (var r = cmd.ExecuteReader()) { if (!r.Read()) return; side = Side((string)r["Src"]); orderId = (string)r["OrderId"]; name = r["OrderName"] as string ?? ""; }
                    string err = side.Connected(s) ? null : side.Name + " مش مربوطة.", reply; AppOrder now = null;
                    if (err == null) try { now = await side.Read(storeId, orderId); } catch (Exception ex) { err = side.Say(ex); }

                    if (yes)
                    {
                        if (err == null) try { await side.Note(storeId, orderId, "✅ الزبون أكد الطلب على واتساب (Sellybot)"); } catch (Exception ex) { err = side.Say(ex); }
                        // the customer did confirm: the row stays «confirmed», with what the owner has to know
                        if (err != null) Mark(c, id, "confirmed", "الزبون أكد الطلب، بس مقدرناش نكتب ده على الأوردر في " + side.Name + ": " + err);
                        reply = "تمام ✅ طلبك " + name + " اتأكد، وهنبدأ نجهّزه على طول. شكرًا لثقتك في *" + s.Name + "* 🙏";
                        if (s.ExtInvOn && now != null && now.Link != null) reply += "\n🧾 تفاصيل طلبك: " + now.Link;   // the platform's own page for the customer
                    }
                    else
                    {
                        if (err == null && !now.Open) err = "الطلب حالته «" + now.StatusText + "»، فمالغيناهوش لوحدنا.";
                        if (err == null) try { await side.Cancel(storeId, orderId, "❌ الزبون لغى الطلب من رسالة التأكيد على واتساب (Sellybot)"); } catch (Exception ex) { err = side.Say(ex); }
                        if (err == null) reply = "تم إلغاء طلبك " + name + " ❌\nلو غيّرت رأيك أو محتاج أي حاجة، ابعتلنا هنا في أي وقت.";
                        else
                        {
                            Mark(c, id, "failed", "الزبون رفض الطلب، بس الإلغاء في " + side.Name + " مانجحش: " + err + " الغيه بإيدك.");
                            reply = "وصلنا إنك عايز تلغي طلبك " + name + "، وهنتواصل معاك نأكد الإلغاء 🙏";
                        }
                    }
                    StoreEvents.Answered(c, storeId, side.Name, name, yes, err == null ? null : (yes ? "مقدرناش نكتب التأكيد على الأوردر في " + side.Name + ": " + err : "الإلغاء في " + side.Name + " مانجحش: " + err + " الغيه بإيدك."), "/m/home", "ans-app-" + id);

                    var token = WaAccount.Token(c, s);
                    if (token == null || string.IsNullOrEmpty(s.WaInstance)) return;
                    long? mine = WhatsAppBot.Save(c, s.Id, chatKey, false, reply, null);
                    try { await Wapilot.Send(token, s.WaInstance, chat, reply, "sb-app-ans-" + id); }
                    catch (WaException ex)
                    {
                        Log.Error(ex);
                        if (mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // for the assistant's prompt: this customer's order waits for their answer
        public static string PendingNote(SqlConnection c, int storeId, string chatKey)
        {
            var phone = WaChat.Digits(chatKey); if (phone == null) return "";
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 OrderName FROM dbo.AppConfirms WHERE StoreId=@s AND Status='pending' AND Phone IS NOT NULL AND RIGHT(Phone, 9)=@t AND CreatedAt > DATEADD(DAY,-@d,SYSUTCDATETIME()) ORDER BY Id DESC",
                "@s", storeId, "@t", phone.Length > 9 ? phone.Substring(phone.Length - 9) : phone, "@d", AnswerDays))
            {
                var name = cmd.ExecuteScalar() as string;
                return name == null ? "" : "\n- الزبون ده عنده طلب " + name + " مستني تأكيده (اتبعتله رسالة بتفاصيله). لو كلامه معناه إنه موافق أو عايز يلغي، قوله يكتب 1 للتأكيد أو 2 للإلغاء. ماتقولش إن الطلب اتأكد أو اتلغى بنفسك.";
            }
        }

        public static void Turn(SqlConnection c, int storeId, bool on, string scope)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET AppOcAt=CASE WHEN @o=1 AND AppOcOn=0 THEN SYSUTCDATETIME() ELSE AppOcAt END, AppOcOn=@o, AppOcScope=@sc WHERE Id=@s",
                "@o", on, "@sc", scope == "all" ? "all" : "cod", "@s", storeId)) cmd.ExecuteNonQuery();
        }

        public static List<Dictionary<string, object>> Recent(SqlConnection c, StoreInfo s, string src, int n = 15)
        {
            var list = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP (@n) Src, OrderName, Customer, Phone, Total, Status, Note, CreatedAt, AnsweredAt, RemindedAt, AlertedAt, AlertTo FROM dbo.AppConfirms WHERE StoreId=@s AND Src=@x ORDER BY Id DESC", "@n", n, "@s", s.Id, "@x", src))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var row = new Dictionary<string, object> {
                        { "src", r["Src"] as string }, { "order", r["OrderName"] as string ?? "" }, { "customer", r["Customer"] as string ?? "" }, { "phone", r["Phone"] as string ?? "" }, { "total", r["Total"] as string ?? "" },
                        { "status", r["Status"] as string }, { "note", r["Note"] as string ?? "" }, { "at", DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc).ToString("o") },
                        { "answeredAt", r["AnsweredAt"] == DBNull.Value ? "" : DateTime.SpecifyKind((DateTime)r["AnsweredAt"], DateTimeKind.Utc).ToString("o") } };
                    Followup.Decorate(row, r);
                    list.Add(row);
                }
            Crm.Decorate(c, s, list);   // «زبايني»: who returns orders
            return list;
        }

        static void Mark(SqlConnection c, long id, string status, string note)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.AppConfirms SET Status=@st, Note=@n WHERE Id=@id", "@st", status, "@n", EasyOrders.Cut(note, 300), "@id", id)) cmd.ExecuteNonQuery();
        }
    }
}
