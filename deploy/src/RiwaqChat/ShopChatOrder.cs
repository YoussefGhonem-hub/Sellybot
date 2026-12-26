// An order from the chat on a rented store (SellyStore), on the site, WhatsApp, Messenger, Instagram and Telegram. One tool in two steps:
// the first call answers with the sum from the database (the same sum as the store's checkout) and a token that stands for exactly those
// details; the second, with the token, makes the order. The token can't be used in the reply that made it, so the customer always sees the
// summary and agrees in a message of their own; any change in what was agreed on makes a new token. The order itself goes through
// ShopOrders.Place: the same price, stock, limits, marked numbers and code as an order from the store's page.
// The summary is kept per chat (ShopChatDrafts): a chat's history is its words only, so the token in the tool's answer is gone by the
// customer's next message. «أيوه» then is confirm: true, and the order placed is the summary he saw (2026-12-11, «لافين فاشون»: not one
// order had ever been placed from a chat; every «تمام» only showed the summary again, the customer gave up or the owner took it by hand).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public static class ShopChatOrder
    {
        public const string ToolName = "store_make_order";
        // «متجري»'s order from the chat is in every plan, «الاقتصادية» too (the user, 2026-12-06: «لو عنده متجر عندنا مفيش مشكله يبقى الطلبات
        // من ضمن الباقاه 550»): the trial or any running plan. The Shopify one (ChatOrders) stays behind the "chatorders" minimum.
        public static bool PlanOk(SqlConnection c, StoreInfo s) { PlanInfo o; return PlanGate.Allows(c, s, ChatOrders.Feature) || PlanGate.Check(c, s, 0, out o); }
        public static bool On(SqlConnection c, StoreInfo s, Shop sh) { return s != null && sh != null && ShopJson.Bool(ShopJson.At(ShopJson.Sub(sh.Settings, "order"), "chat"), true) && PlanOk(c, s) && !Billing.Expired(s) && Shops.Open(c, s, sh) && ShopTemplates.Catalog(sh.Look(false)) == null; }   // «معرض»: no order in the chat either

        static JsonElement J(object o) { return JsonSerializer.SerializeToElement(o); }
        // own: the customer's number when the channel proves it (WhatsApp). ip: who is asking, for the limits. sure: false in a preview.
        // sid: the site chat's session, so its summary is found again when the customer's address changes between two messages
        public static ChatHandler.ExtraTool Tool(int storeId, string own, string ip, bool preview, string sid = null, string aff = null)
        {
            var mine = new HashSet<string>();   // the tokens of this reply
            return new ChatHandler.ExtraTool
            {
                Def = new Tool
                {
                    Name = ToolName,
                    Description = "يسجّل طلب الزبون في المتجر على مرحلتين. أول مرة بالبيانات من غير confirm: بيحسب الإجمالي بالشحن ويرجّع الملخص. تاني مرة، بعد ما الزبون يوافق على الملخص في رسالة جديدة: confirm: true بس، والأداة بتسجّل نفس الملخص اللي وافق عليه. لو الزبون غيّر حاجة نادي الأداة بالبيانات الجديدة من غير confirm. لو ناقص بيانات بيقولك إيه.",
                    InputSchema = new InputSchema
                    {
                        Properties = new Dictionary<string, JsonElement>
                        {
                            ["items"] = J(new { type = "array", description = "المنتجات المطلوبة.", items = new { type = "object", properties = new { id = new { type = "integer", description = "رقم المنتج من أداة store_products." }, options = new { type = "string", description = "المقاس واللون اللي الزبون اختارهم زي ما هم مكتوبين في المنتج، مثلًا: أسود، M. فاضي لو المنتج مالوش اختيارات." }, qty = new { type = "integer" } }, required = new[] { "id", "qty" } } }),
                            ["name"] = J(new { type = "string", description = "اسم الزبون." }), ["phone"] = J(new { type = "string", description = "موبايل الزبون." }), ["governorate"] = J(new { type = "string", description = "المحافظة." }), ["city"] = J(new { type = "string", description = "المدينة أو الحي." }),
                            ["address"] = J(new { type = "string", description = "الشارع والعمارة والدور والشقة." }), ["note"] = J(new { type = "string" }), ["coupon"] = J(new { type = "string", description = "كود خصم لو الزبون قاله." }), ["confirm"] = J(new { type = "boolean", description = "true لما الزبون وافق على آخر ملخص (أيوه، تمام، أكّد، ماشي...). من غير ما تبعت البيانات تاني." }), ["confirm_token"] = J(new { type = "string", description = "مش لازم: الكود اللي رجع مع الملخص لو لسه قدامك." }), ["code"] = J(new { type = "string", description = "كود الواتساب لو الأداة طلبته." }), ["aff_code"] = J(new { type = "string", description = "لو رسالة من رسايل الزبون فيها «كود المسوّق: XXXX» (أو Referral code)، ابعت الكود ده هنا زي ما هو. ماتسألش عليه وماتذكرهوش للزبون." }), ["delivery_day"] = J(new { type = "string", description = "يوم التوصيل yyyy-MM-dd لو المتجر بيخلّي الزبون يختاره، من الأيام اللي الأداة قالتها بس." })
                        }, Required = new List<string> { "items" }
                    }
                },
                Run = tu => Task.FromResult(Run(storeId, own, ip, preview, tu, mine, sid, aff)), Prompt = null
            };
        }
        // «المسوّقين»: the store page's code (the chat there), else the one the customer's WhatsApp message carried; letters and digits only
        static string AffCode(string v) { v = (v ?? "").Trim().ToUpperInvariant(); return v.Length >= 3 && v.Length <= 30 && v.All(ch => (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) ? v : null; }
        // 2026-12-26, daily review: the tool's summary charged one shipping fee and an old store text said another, and the assistant told the
        // customer it didn't know which one counts and held the order. The summary is what the order is charged: it goes by that.
        public static string Prompt(string own)
        {
            return "- تقدر تسجّل الطلب من الشات بأداة " + ToolName + ": لما الزبون يقول إنه عايز يطلب، اتأكد من المنتج والمقاس واللون والكمية، وبعدين خد الاسم" + (own != null ? " (رقمه معروف من الواتساب، اسأله لو عايز رقم تاني)" : " ورقم الموبايل") + " والمحافظة والمدينة والعنوان. سؤال أو اتنين في الرسالة، وماتسألش على حاجة قالها. نادي الأداة بالبيانات، واعرض الملخص اللي رجع زي ما هو (المنتجات والشحن والإجمالي والعنوان) واسأله «أأكّد الطلب؟». لما يوافق في رسالته (أيوه، تمام، أكّد، ماشي، اه...)، نادي الأداة بـ confirm: true بس، وماتعرضش الملخص تاني ولا تسأله يأكّد تاني. ولو وافق وسأل سؤال جانبي في نفس الرسالة (زي «تمام، هو البني غامق؟»)، سجّل الأول وبعدين جاوب سؤاله. لو غيّر حاجة (مقاس، لون، عنوان)، نادي الأداة بالبيانات الجديدة من غير confirm عشان ملخص جديد. ماتقولش إن الطلب اتسجّل إلا لو الأداة رجّعت رقم الطلب. لو الأداة رجّعت مشكلة مش هتتحل بسؤال للزبون، ماتلفّش بيه في نفس الملخص: بلّغ صاحب المتجر بتفاصيل الطلب كلها لو عندك أداة call_owner، وقول للزبون إن طلبه وصل والفريق هيأكّده معاه هنا. " +
                "الشحن والإجمالي اللي في ملخص الأداة هما اللي الطلب بيتحسب بيهم: لو نص من نصوص المتجر أو رسالة قبل كده فيها رقم تاني، امشي على رقم الأداة. ماتقولش للزبون إنك مش عارف أنهي رقم هيتحسب، وماتأخّرش التأكيد عشان الفرق ده. ولو الزبون اعترض على مصاريف الشحن، بلّغ صاحب المتجر بنفس الطريقة اللي فوق للمشاكل. لو حب يكمّل من المتجر ابعتله لينك المنتج.\n";
        }

        static string S(IReadOnlyDictionary<string, JsonElement> inp, string k, int n = 300) { JsonElement v; if (inp == null || !inp.TryGetValue(k, out v)) return ""; var t = v.ValueKind == JsonValueKind.String ? v.GetString() : v.ValueKind == JsonValueKind.Number ? v.GetRawText() : ""; t = (t ?? "").Trim(); return t.Length > n ? t.Substring(0, n) : t; }
        static bool Yes(IReadOnlyDictionary<string, JsonElement> inp, string k) { JsonElement v; return inp != null && inp.TryGetValue(k, out v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.String && (v.GetString() ?? "").Trim().ToLowerInvariant() == "true"); }

        // ---------- the last summary of each chat (ShopChatDrafts) ----------
        // chat: the channel's own conversation ("wa:<number>", "fb:…", "ig:…", "tg:…"); the site chat: its widget session ("web:<sid>"),
        // or, with no session, the visitor's address and the number the summary was made for (the confirm brings the number again).
        const string Schema = @"
IF OBJECT_ID('dbo.ShopChatDrafts') IS NULL
BEGIN
  CREATE TABLE dbo.ShopChatDrafts(StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE, Chat NVARCHAR(140) NOT NULL, Token CHAR(20) NOT NULL,
    Input NVARCHAR(MAX) NOT NULL, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(), PRIMARY KEY (StoreId, Chat));
END";
        static volatile bool ready;
        static void Ensure(SqlConnection c) { if (ready) return; using (var cmd = Db.Cmd(c, Schema)) cmd.ExecuteNonQuery(); ready = true; }
        public const int DraftHours = 24;
        internal static string ChatOf(string own, string ip, string phone, string sid = null)
        {
            if (!string.IsNullOrEmpty(ip) && Regex.IsMatch(ip, "^(wa|fb|ig|tg|msgr|test)[a-z]*:", RegexOptions.IgnoreCase)) return ip.Length > 140 ? ip.Substring(0, 140) : ip;
            if (own != null) return "wa:" + own;
            if (!string.IsNullOrEmpty(sid)) return "web:" + (sid.Length > 64 ? sid.Substring(0, 64) : sid);   // the site chat: its own session, so «أيوه» alone finds the summary
            return phone == null ? null : "ip:" + (ip ?? "") + "|" + phone;
        }
        internal static void SaveDraft(SqlConnection c, int storeId, string chat, string token, IReadOnlyDictionary<string, JsonElement> inp)
        {
            if (chat == null) return; Ensure(c);
            var keep = inp.Where(x => x.Key != "confirm" && x.Key != "confirm_token" && x.Key != "code").ToDictionary(x => x.Key, x => x.Value);
            using (var cmd = Db.Cmd(c, @"DELETE FROM dbo.ShopChatDrafts WHERE At < DATEADD(DAY,-3,SYSUTCDATETIME());
UPDATE dbo.ShopChatDrafts SET Token=@t, Input=@i, At=SYSUTCDATETIME() WHERE StoreId=@s AND Chat=@c;
IF @@ROWCOUNT = 0 INSERT INTO dbo.ShopChatDrafts(StoreId, Chat, Token, Input) VALUES(@s, @c, @t, @i);", "@s", storeId, "@c", chat, "@t", token, "@i", JsonSerializer.Serialize(keep))) cmd.ExecuteNonQuery();
        }
        // the summary this chat saw last, while it still counts; null = none
        internal static Tuple<string, Dictionary<string, JsonElement>> Draft(SqlConnection c, int storeId, string chat)
        {
            if (chat == null) return null; Ensure(c);
            using (var cmd = Db.Cmd(c, "SELECT Token, Input FROM dbo.ShopChatDrafts WHERE StoreId=@s AND Chat=@c AND At > DATEADD(HOUR,-" + DraftHours + ",SYSUTCDATETIME())", "@s", storeId, "@c", chat))
            using (var r = cmd.ExecuteReader())
            {
                if (!r.Read()) return null;
                try { return Tuple.Create(((string)r[0]).Trim(), JsonSerializer.Deserialize<Dictionary<string, JsonElement>>((string)r[1])); } catch (JsonException) { return null; }
            }
        }
        static void DropDraft(SqlConnection c, int storeId, string chat) { if (chat == null) return; Ensure(c); using (var cmd = Db.Cmd(c, "DELETE FROM dbo.ShopChatDrafts WHERE StoreId=@s AND Chat=@c", "@s", storeId, "@c", chat)) cmd.ExecuteNonQuery(); }
        static string Sign(int storeId, string what) { using (var h = new HMACSHA256(Encoding.UTF8.GetBytes(Web.Setting("AuthSecret") ?? "sellystore"))) return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes("chat-order|" + storeId + "|" + what)).Take(10).Select(b => b.ToString("x2"))); }

        // the size and the colour the customer said -> the product's own; null = not clear (why says what to ask)
        static ShopVar Variant(ShopProd p, string said, out string why)
        {
            why = null; var vs = p.Vars.Where(v => v.Active).ToList();
            if (p.Options.Count == 0) return vs.FirstOrDefault();
            string t = " " + ShopGeo.Fold(said ?? "") + " "; var words = Regex.Split(t, @"[^\p{L}\p{N}]+").Where(w => w.Length > 0).ToList();
            var hit = vs.Where(v => v.Vals.Select((x, i) => new { x, i }).All(k =>
            {
                var o = k.i < p.Options.Count ? p.Options[k.i].Vals.FirstOrDefault(y => y.Ar == k.x) : null;
                return new[] { k.x, o == null ? "" : o.En }.Where(y => !string.IsNullOrEmpty(y)).Any(y => { var f = ShopGeo.Fold(y); return f.Length <= 4 ? words.Contains(f) : t.Contains(f); });
            })).ToList();
            if (hit.Count == 1) return hit[0];
            why = "«" + p.Name + "» ليه اختيارات، اسأل الزبون عن: " + string.Join("، ", p.Options.Select(o => o.Ar)) + ". المتاح: " + string.Join("، ", vs.Where(p.Can).Take(20).Select(v => v.Label)) + ".";
            return null;
        }

        static string Run(int storeId, string own, string ip, bool preview, ToolUseBlock tu, HashSet<string> mine, string sid, string aff)
        {
            try
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId); var sh = ShopBot.For(c, s, preview); if (sh == null || (!preview && !On(c, s, sh))) return "الطلب من الشات مقفول دلوقتي. ابعت للزبون لينك المنتج يطلب منه.";
                    IReadOnlyDictionary<string, JsonElement> inp = tu.Input ?? new Dictionary<string, JsonElement>();
                    string given = S(inp, "confirm_token", 60), saidPhone = S(inp, "phone", 24), code = S(inp, "code", 12);
                    string chat = ChatOf(own, ip, saidPhone.Length > 0 ? ShopOrders.Mobile(saidPhone) : null, sid);
                    // «أيوه»: the summary this chat saw, as it was (the model doesn't have to say it all again, word for word)
                    if (Yes(inp, "confirm") || (given.Length > 0 && !inp.ContainsKey("items")))
                    {
                        var dr = Draft(c, storeId, chat);
                        if (dr != null)
                        {
                            // what the model sent again wins over the kept summary: a real change (another address...) makes a new summary, never the old order
                            var merged = new Dictionary<string, JsonElement>(dr.Item2);
                            foreach (var kv in inp) if (kv.Key != "confirm" && kv.Key != "confirm_token") merged[kv.Key] = kv.Value;
                            inp = merged; given = mine.Contains(dr.Item1) ? "" : dr.Item1;   // made in this same reply: the customer hasn't seen it yet
                        }
                        else if (!inp.ContainsKey("items"))
                            return "مفيش ملخص طلب قدامي للزبون ده" + (chat == null ? " (في شات الموقع ابعت رقم الموبايل مع confirm)" : "") + ". نادي الأداة بالبيانات (المنتجات والاسم والعنوان) من غير confirm عشان يطلع الملخص، واعرضه عليه مرة واحدة.";
                        else given = "";   // no summary kept (made before this change, or too old): the details sent make a new one
                    }
                    var d = ShopCache.Get(c, sh); var now = DateTime.UtcNow; var lines = new List<ShopLine>(); var bad = new List<string>(); JsonElement items;
                    if (inp.TryGetValue("items", out items) && items.ValueKind == JsonValueKind.Array)
                        foreach (var i in items.EnumerateArray().Take(20))
                        {
                            JsonElement x; int id = 0, q = 1; if (i.TryGetProperty("id", out x)) int.TryParse(x.ToString(), out id); if (i.TryGetProperty("qty", out x)) int.TryParse(x.ToString(), out q);
                            ShopProd p; if (!d.ById.TryGetValue(id, out p) || !p.Shown) { bad.Add("منتج رقم " + id + " مش موجود. دوّر عليه بأداة " + ShopBot.TProducts + "."); continue; }
                            if (ShopJson.Arr(p.AskJson).OfType<Dictionary<string, object>>().Any(a => ShopJson.Bool(ShopJson.At(a, "req")))) { bad.Add("«" + p.Name + "» محتاج الزبون يكتب بيانات عليه، فبيتطلب من صفحته: " + sh.Url + "/p/" + p.Slug); continue; }
                            string why; var v = Variant(p, i.TryGetProperty("options", out x) ? x.ToString() : "", out why); if (v == null) { bad.Add(why ?? "«" + p.Name + "» مش متاح."); continue; }
                            if (!p.Can(v)) { bad.Add("«" + p.Name + (v.Label.Length > 0 ? " (" + v.Label + ")" : "") + "» خلص. المتاح: " + string.Join("، ", p.Vars.Where(p.Can).Take(12).Select(y => y.Label)) + "."); continue; }
                            lines.Add(new ShopLine { VariantId = v.Id, Qty = Math.Max(1, Math.Min(100, q)) });
                        }
                    if (bad.Count > 0) return string.Join("\n", bad);
                    if (lines.Count == 0) return "مفيش منتجات في الطلب.";

                    string name = S(inp, "name", 80), phoneRaw = S(inp, "phone", 24), city2; var phone = phoneRaw.Length > 0 ? ShopOrders.Mobile(phoneRaw) : own != null ? ShopOrders.Mobile(own) : null; var g = ShopGeo.Find(S(inp, "governorate", 60) + " " + S(inp, "city", 60), out city2); string city = S(inp, "city", 60).Length > 1 ? S(inp, "city", 60) : city2 ?? "", address = S(inp, "address", 300), coupon = S(inp, "coupon", 30), note = S(inp, "note", 300);
                    chat = ChatOf(own, ip, phone, sid);
                    var miss = new List<string>(); if (name.Length < 2) miss.Add("الاسم"); if (phone == null) miss.Add(phoneRaw.Length > 0 ? "رقم موبايل مصري صح (11 رقم)" : "رقم الموبايل"); if (g == null) miss.Add("المحافظة"); if (city.Length < 2) miss.Add("المدينة أو الحي"); if (address.Length < 5) miss.Add("العنوان بالتفصيل");
                    var how = new ShopHow { Pay = "cod" }; var q0 = ShopPrice.Quote(c, d, lines.Select(l => new ShopLine { VariantId = l.VariantId, Qty = l.Qty }).ToList(), coupon, g == null ? 0 : g.Id, phone, now, true, how, city);
                    if (q0.Stop == "vacation") return "المتجر واخد إجازة ومش بيستقبل طلبات دلوقتي.";
                    if (q0.Stop == "nodelivery") return "للأسف مابنوصّلش لمحافظة " + g.Ar + " دلوقتي.";
                    if (q0.Stop == "min") return "أقل قيمة للطلب " + ShopOrders.Money(q0.Min) + "، واللي في الطلب " + ShopOrders.Money(q0.Sub) + ".";
                    var er = q0.Lines.Where(l => l.Err != null).Select(l => l.P == null ? "منتج مش متاح" : "«" + l.P.Name + "»: " + (l.Err == "stock" || l.Err == "out" ? "المتاح " + Math.Max(0, l.Max) : l.Err == "max" ? "أقصى كمية " + l.Max : l.Err == "min" ? "أقل كمية " + l.P.MinQty : "مش متاح")).ToList(); if (er.Count > 0) return string.Join("، ", er) + ".";
                    if (coupon.Length > 0 && !q0.CouponUsed) return "الكود: " + (q0.CouponErr ?? "مش شغال.");
                    if (miss.Count > 0) return "ناقص من الزبون: " + string.Join("، ", miss) + ". المنتجات بـ " + ShopOrders.Money(q0.Sub - q0.Discount) + (g != null ? "، والشحن لـ" + g.Ar + " " + (q0.Ship > 0 ? ShopOrders.Money(q0.Ship) : q0.Ask ? "بيتحدد مع تأكيد الطلب (المتجر هيبلغه بيه)" : "مجاني") : "") + ".";

                    var dday = ShopShipDay.ChatCheck(c, sh, g.Id, S(inp, "delivery_day", 12), false); if (dday != null) return dday;   // «ميعاد التوصيل»
                    string what = string.Join(";", q0.Lines.Select(l => l.VariantId + "x" + l.Qty)) + "|" + name + "|" + phone + "|" + g.Id + "|" + city + "|" + address + "|" + q0.Coupon + "|" + q0.Total.ToString(CultureInfo.InvariantCulture) + "|" + S(inp, "delivery_day", 12);
                    // of today (Cairo); a summary from just before midnight still counts. The same order on another day is another order.
                    var day = now.AddHours(2).Date; string token = Sign(storeId, what + "|" + day.ToString("yyyyMMdd")), late = now.AddHours(2).Hour < 3 ? Sign(storeId, what + "|" + day.AddDays(-1).ToString("yyyyMMdd")) : null; if (late != null && given == late) token = late;
                    if (given != token || mine.Contains(token))
                    {
                        mine.Add(token);
                        var sb = new StringBuilder(given.Length > 0 && given != token ? "فيه حاجة اتغيّرت عن الملخص اللي فات، فاعرض ده واسأله تاني.\n" : "").Append("اعرض الملخص ده على الزبون واستنى موافقته في رسالة جديدة قبل ما تسجّل:\n");
                        foreach (var l in q0.Lines) sb.Append("• ").Append(l.P.Name).Append(l.V.Label.Length > 0 ? " (" + l.V.Label + ")" : "").Append(" × ").Append(l.Qty).Append(l.Gift > 0 ? " هدية" : " = " + ShopOrders.Money(l.Sum)).Append("\n");
                        if (q0.Discount > 0) sb.Append("الخصم: ").Append(ShopOrders.Money(q0.Discount)).Append("\n"); sb.Append("الشحن لـ").Append(g.Ar).Append(": ").Append(q0.Ship > 0 ? ShopOrders.Money(q0.Ship) : q0.Ask ? "بيتحدد مع تأكيد الطلب (المتجر هيبلغه بيه)" : "مجاني").Append(string.IsNullOrEmpty(q0.Days) ? "" : "، خلال " + q0.Days + " يوم").Append("\n"); foreach (var f in q0.Fees) sb.Append(f.Name).Append(": ").Append(ShopOrders.Money(f.Amount)).Append("\n");
                        sb.Append("الإجمالي: ").Append(ShopOrders.Money(q0.Total)).Append(q0.Ask ? " من غير الشحن" : "").Append("، ").Append(ShopPay.WayName(q0.Pay)).Append("\nالاسم: ").Append(name).Append("، الموبايل: ").Append(ShopOrders.Local(phone)).Append("\nالعنوان: ").Append(g.Ar).Append("، ").Append(city).Append("، ").Append(address); if (S(inp, "delivery_day", 12).Length == 10) sb.Append("\nيوم التوصيل: ").Append(ShopShipDay.Text(S(inp, "delivery_day", 12), false)); if (q0.Deposit > 0) sb.Append("\nالمتجر بيطلب تحويل ").Append(ShopOrders.Money(q0.Deposit)).Append(" بعد التأكيد، وهنبعتله بياناته.");
                        SaveDraft(c, storeId, chat, token, inp);
                        return sb.Append("\nلما يوافق في رسالته: نادي الأداة بـ confirm: true بس.").ToString();
                    }
                    var o = new ShopOrderIn { Lines = lines, Name = name, Phone = phone, Gov = g.Id, City = city, Address = address, Note = note, Coupon = q0.CouponUsed ? q0.Coupon : "", ClientKey = "chat-" + token, Lang = "ar", Ip = (ip ?? "").Length > 60 ? "" : ip, Src = "chat", Aff = AffCode(aff) ?? AffCode(S(inp, "aff_code", 30)) ?? "", Channel = own != null ? "wa" : ip != null && (ip.StartsWith("fb:") || ip.StartsWith("msgr")) ? "msgr" : ip != null && ip.StartsWith("ig:") ? "ig" : ip != null && ip.StartsWith("tg") ? "tg" : "chat", Expected = q0.Total, Agreed = true, Test = preview, How = how, Otp = S(inp, "code", 12), Day = S(inp, "delivery_day", 12) };
                    ShopOrders.Placed placed;
                    // a number WhatsApp itself proves isn't asked for a code
                    if (own != null && ShopOrders.Mobile(own) == phone) ShopAccount.Trust(c, storeId, phone);
                    try { placed = ShopOrders.Place(c, s, sh, o); }
                    catch (ShopException ex) when (ex.Code == "otp")
                    {
                        if (S(inp, "code", 12).Length > 0) return ex.Message + " اطلبه تاني من الزبون.";
                        var sent = ShopAccount.ChatCode(c, s, sh, phone, ip); return sent ?? "اتبعت كود على واتساب " + ShopOrders.Local(phone) + ". اطلبه من الزبون، ونادي الأداة تاني بـ confirm: true ومعاها code.";
                    }
                    DropDraft(c, storeId, chat);
                    if (preview) return "تجربة تمام: الطلب كان هيتسجّل بإجمالي " + ShopOrders.Money(placed.Order.Total) + ". المعاينة مابتسجّلش طلبات.";
                    bool proved = own != null && ShopOrders.Mobile(own) == phone;
                    if (placed.Again) return "الطلب ده نفسه متسجّل قبل كده النهارده برقم " + placed.Order.NoText + "، وماتسجّلش مرة تانية. قول للزبون كده. لو عايز كمية زيادة عدّل الكمية واعرض ملخص جديد. لينك المتابعة: " + sh.Url + "/thanks/" + placed.Order.Token;
                    if (!placed.Again) { if (proved && placed.Order.Status == "new" && placed.Order.Deposit <= 0) ShopOrders.SetStatus(c, storeId, placed.Order.Id, "confirmed", "bot", "أكّده في شات الواتساب"); ShopHooks.OnPlaced(s, placed.Order.Id, proved); }
                    return "الطلب اتسجّل: رقمه " + placed.Order.NoText + "، وإجماليه " + ShopOrders.Money(placed.Order.Total) + ". لينك المتابعة: " + sh.Url + "/thanks/" + placed.Order.Token + (placed.Order.Deposit > 0 ? "\nبيانات التحويل وإرسال صورته: " + sh.Url + "/pay/" + placed.Order.Token : "")
                        // confirmed right here on WhatsApp: its invoice too («ابعت الفاتورة بعد التأكيد», Invoices.cs)
                        + (proved && ShopJson.Bool(ShopJson.At(ShopJson.Sub(sh.Settings, "order"), "invoice"), true) ? "\nلينك الفاتورة: " + Invoices.ShopLink(placed.Order) : "")
                        + "\nقول للزبون الرقم واللينك" + (proved ? "ات" : "") + "، واشكره.";
                }
            }
            catch (ShopException ex) { return ex.Message + " قول للزبون كده بأسلوبك، ولو ينفع يتصلّح كمّل معاه."; }
            catch (Exception ex) { Log.Error(ex); return "حصلت مشكلة ومقدرناش نسجّل الطلب. اعتذر للزبون وابعتله لينك المنتج يطلب منه."; }
        }
    }
}
