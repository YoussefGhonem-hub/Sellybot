// Sellybot's own chat on sellybot.online (store "sellybot"): a built-in store whose persona and data live in the repo,
// under site/App_Data/sitebot/ — settings.json (name, bot name, welcome, chat title, suggested questions, instructions)
// and one .md file per data part (its first line "# ..." is the part's title).
// At app start the store is created if it is missing, and whenever those files changed since the last sync the persona
// and the parts are rewritten. Parts added by hand (the super admin can sign in as the store) are left alone, and
// settings changed by hand last until the files change again.
// The prices the admin sets (AppSettings, Plans) are filled in at sync time, never typed in the files: {{shop_price}},
// {{wa_multi}}, {{trial_days}}, {{trial_messages}} (also {{wa_multi*2}} or {{wa_multi*12/30}} for a worked example), each active
// plan by its id ({{plan1}} = what it costs now, {{plan1_list}} = before a running offer; {{plan_up}} = plan2 − plan1), and
// a part of its own, «الأسعار دلوقتي», with every price as it is now. The hash covers them, so a changed price syncs again:
// right away from the admin's save, and from the background jobs for the rest (a plan's offer that ends by its date).
// (2026-12-02: the files said «متجري» 200 a month while the admin had set 230.)
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class SiteBot
    {
        public const string Slug = "sellybot";
        public const string Style = "sellybot";        // the logo bubble in widget.js, only for this store
        const string Email = "sitebot@sellybot.online";  // nobody signs in with it (random password)
        const string Marker = "sitebot/";                // FileName prefix of the parts this sync owns
        const string HashKey = "SiteBotHash";
        const int MonthlyLimit = 100000000;              // weighted tokens a month; the super admin can change it

        // سيلّي reads ALL of its knowledge on every reply. Past Claude.FullModeMaxChars (150K, the merchants' stores) it would only
        // search it, and a search misses details and the newest changes (it passed 150K on 2026-12-03). Merchants keep their limit.
        // 2026-12-13: the knowledge reached 280K and was being searched again (240K then); 320K is about 120K tokens, well inside the model.
        public static long FullModeMaxChars
        {
            get { long v; return long.TryParse(Web.Setting("SiteBotFullModeMaxChars", "320000"), out v) ? v : 320000; }
        }

        // Earlier replies in the same chat can carry old prices: a visitor told on 30 Nov «الاقتصادية 850، والواتساب في باقي الباقات
        // بـ 300 لوحده» came back on 13 Dec, and سيلّي said it again although the prices had changed on 1 Dec. From the second turn on,
        // today's plans are put next to the conversation (ChatHandler.Prepare), after the cached part.
        public static string EarlierNote(SqlConnection c)
        {
            var plans = Billing.Plans(c, false);
            if (plans.Count == 0) return "";
            var t = new StringBuilder("الأسعار والعروض بتتغيّر مع الوقت. لو في ردودك اللي فاتت في المحادثة دي سعر باقة أو عرض أو حاجة جوه الباقة (زي الواتساب) مختلفة عن اللي تحت، فالرد ده اتقال قبل ما الأسعار تتغيّر: ماتكررش القديم، وقول اللي تحت. ماتقولش إنك غلطت، وماتراجعش ردودك القديمة واحد واحد: رد على سؤال الزبون بالأسعار دي، ولو السعر مختلف عن اللي اتقاله قبل كده زوّد جملة قصيرة إن الأسعار اتغيّرت من ساعتها.\nالباقات دلوقتي:\n");
            foreach (var p in plans) t.Append("- ").Append(PlanLine(c, p)).Append('\n');
            return t.ToString().TrimEnd();
        }

        // one plan as «الأسعار دلوقتي» says it: «الاقتصادية: 550 ج.م في الشهر بدل 850 (عرض لفترة محدودة)، والواتساب جوه الباقة»
        static string PlanLine(SqlConnection c, PlanInfo p)
        {
            var t = new StringBuilder();
            decimal fin = Billing.FinalPrice(p);
            t.Append(p.Name).Append(": ").Append(N(fin)).Append(" ج.م ").Append(p.DurationDays == 30 ? "في الشهر" : "لـ " + Days(p.DurationDays));
            if (fin < p.PriceEgp)
            {
                t.Append(" بدل ").Append(N(p.PriceEgp));
                if (!string.IsNullOrWhiteSpace(p.DiscountLabel)) t.Append(" (").Append(p.DiscountLabel.Trim()).Append(')');
            }
            if (p.IncludesWa) t.Append("، والواتساب جوه الباقة");
            if (p.OncePerStore) t.Append("، عرض بيتاخد مرة واحدة بس لكل تاجر (مدة واحدة ومابيتجددش؛ بعدها يكمّل على أي باقة تانية)");
            // its messages are one balance for the whole period (2026-12-16), so the count is the plan's, not a month's
            if (p.OncePerStore) t.Append("، ورسايلها رصيد واحد لـ ").Append(Days(p.DurationDays)).Append(" من يوم الاشتراك (مش كل شهر): ")
                .Append(N(Billing.Round(Billing.MsgLimit(c, p.TokenLimit, 0), 0))).Append(" رسالة للداتا الصغيرة، بيستخدمها براحته ومابتتجددش أول الشهر");
            if (p.NoAppGift) t.Append("، وكود هدية الأبلكيشن مش بيتطبق عليها");
            return t.ToString();
        }

        // Sellybot's own WhatsApp number while سيلّي answers on it (digits, 20…), or "": «متجري»'s steps say «قولها لسيلّي على الواتساب»
        // in the phone app (ShopByChat.cs). Read at most every 5 minutes.
        static string waLine; static DateTime waLineAt;
        public static string WaLine(SqlConnection c)
        {
            if (waLine != null && DateTime.UtcNow - waLineAt < TimeSpan.FromMinutes(5)) return waLine;
            string v = "";
            try
            {
                var s = Db.StoreBySlug(c, Slug);
                if (s != null && s.WaEnabled && !string.IsNullOrEmpty(s.WaInstance) && !string.IsNullOrEmpty(s.WaNumber) && !WaBridge.NeedsQr(s.WaStatus) && WaAccount.HasService(s))
                    v = new string(s.WaNumber.Where(char.IsDigit).ToArray());
            }
            catch (Exception ex) { Log.Error(ex); }
            waLine = v; waLineAt = DateTime.UtcNow; return v;
        }

        // Sellybot's own numbers (the one سيلّي answers on, and the support number in the admin settings): a merchant's assistant
        // never answers them. A plan message from Sellybot to a store's number got four rounds of answers and a «زبون محتاجك» alert (Lavin, 2026-12-10).
        public static bool IsOurs(SqlConnection c, string key)
        {
            if (string.IsNullOrEmpty(key) || !key.All(char.IsDigit)) return false;
            var line = WaLine(c);
            if (line.Length > 0 && line == key) return true;
            var sup = Billing.WaNumber(Billing.WhatsApp(c));
            return sup.Length > 0 && sup == key;
        }

        public static void Ensure(SqlConnection c)
        {
            try { Sync(c, HostingEnvironment.MapPath("~/App_Data/sitebot")); }
            catch (Exception ex) { Log.Error(ex); }   // never stop the site over this
        }

        class Part { public string FileName, Title, Content; }

        public static void Sync(SqlConnection c, string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            string settingsPath = Path.Combine(dir, "settings.json");
            if (!File.Exists(settingsPath)) return;
            string settingsRaw = File.ReadAllText(settingsPath, Encoding.UTF8);

            var parts = new List<Part>();
            foreach (var f in Directory.GetFiles(dir, "*.md").OrderBy(x => x, StringComparer.Ordinal))
            {
                if (Path.GetFileName(f) == "20-council.md" && !Council.On(c)) continue;   // «فكّر معانا»: known once the admin opens it
                string text = File.ReadAllText(f, Encoding.UTF8).Replace("\r\n", "\n").Trim();
                if (text.Length == 0) continue;
                string first = text.Split('\n')[0].Trim().TrimStart('#').Trim();
                string title = first.Length > 0 ? first : Path.GetFileNameWithoutExtension(f);
                parts.Add(new Part { FileName = Marker + Path.GetFileName(f), Title = title.Length > 200 ? title.Substring(0, 200) : title, Content = text });
            }

            var live = LiveValues(c);
            settingsRaw = Fill(settingsRaw, live);
            foreach (var p in parts) p.Content = Fill(p.Content, live);
            parts.Insert(0, LivePart(c, live));

            string hash;
            using (var sha = SHA256.Create())
            {
                var all = new StringBuilder(settingsRaw);
                foreach (var p in parts) all.Append('\0').Append(p.FileName).Append('\0').Append(p.Content);
                hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(all.ToString()))).Replace("-", "").ToLowerInvariant();
            }

            using (var tx = c.BeginTransaction())
            {
                // one sync at a time, also across the two app copies that briefly overlap after a deploy
                using (var cmd = new SqlCommand("EXEC sp_getapplock @Resource='sitebot', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=15000", c, tx)) cmd.ExecuteNonQuery();

                int id = 0; string owner = null;
                using (var cmd = new SqlCommand("SELECT Id, OwnerEmail FROM dbo.Stores WHERE Slug=@s", c, tx))
                {
                    cmd.Parameters.AddWithValue("@s", Slug);
                    using (var r = cmd.ExecuteReader()) if (r.Read()) { id = (int)r["Id"]; owner = r["OwnerEmail"] as string; }
                }
                if (id != 0 && !string.Equals(owner, Email, StringComparison.OrdinalIgnoreCase)) { tx.Commit(); return; }   // a real account owns the name: never touch it

                string last = null;
                using (var cmd = new SqlCommand("SELECT [Value] FROM dbo.AppSettings WHERE [Key]=@k", c, tx))
                {
                    cmd.Parameters.AddWithValue("@k", HashKey);
                    last = cmd.ExecuteScalar() as string;
                }
                if (id != 0 && last == hash) { tx.Commit(); return; }   // nothing changed since the last sync

                var st = JsonDocument.Parse(settingsRaw).RootElement;
                string name = Cut(Str(st, "name") ?? "Sellybot", 100), botName = Cut(Str(st, "botName") ?? "", 50);
                string welcome = Cut(Str(st, "welcome"), 600), title2 = Cut(Str(st, "chatTitle"), 80), instructions = Str(st, "instructions");
                var raw = new List<string>();
                JsonElement arr;
                if (st.TryGetProperty("suggestions", out arr) && arr.ValueKind == JsonValueKind.Array)
                    foreach (var q in arr.EnumerateArray()) if (q.ValueKind == JsonValueKind.String) raw.Add(q.GetString());
                string suggestions = Cut(string.Join("\n", Claude.CleanSuggestions(string.Join("\n", raw))), 400);

                if (id == 0)
                {
                    byte[] rnd = new byte[32];
                    using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(rnd);
                    using (var cmd = new SqlCommand(@"INSERT INTO dbo.Stores (Slug, Name, OwnerEmail, PasswordHash, IsAdmin, MonthlyTokenLimit, Welcome, BotName)
                                                      OUTPUT INSERTED.Id VALUES (@slug, @name, @email, @hash, 1, @limit, @welcome, @bot)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@slug", Slug); cmd.Parameters.AddWithValue("@name", name); cmd.Parameters.AddWithValue("@email", Email);
                        cmd.Parameters.AddWithValue("@hash", Web.HashPassword(Convert.ToBase64String(rnd))); cmd.Parameters.AddWithValue("@limit", MonthlyLimit);
                        cmd.Parameters.AddWithValue("@welcome", (object)welcome ?? DBNull.Value); cmd.Parameters.AddWithValue("@bot", botName);
                        id = (int)cmd.ExecuteScalar();
                    }
                }

                using (var cmd = new SqlCommand(@"UPDATE dbo.Stores SET Name=@name, BotName=@bot, Welcome=@welcome, Instructions=@ins, ChatTitle=@title, Suggestions=@sg,
                                                    BubbleStyle=@style, BrandColor='#e8774a', Status='active', IsAdmin=1 WHERE Id=@id", c, tx))
                {
                    cmd.Parameters.AddWithValue("@name", name); cmd.Parameters.AddWithValue("@bot", botName);
                    cmd.Parameters.AddWithValue("@welcome", (object)welcome ?? DBNull.Value); cmd.Parameters.AddWithValue("@ins", (object)instructions ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@title", (object)title2 ?? DBNull.Value); cmd.Parameters.AddWithValue("@sg", suggestions.Length > 0 ? (object)suggestions : DBNull.Value);
                    cmd.Parameters.AddWithValue("@style", Style); cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }

                // the parts this sync owns: update the changed ones, add the new ones, remove the ones whose file is gone
                var have = new Dictionary<string, Tuple<int, string, string>>(StringComparer.OrdinalIgnoreCase);
                using (var cmd = new SqlCommand("SELECT Id, FileName, Title, Content FROM dbo.KnowledgeItems WHERE StoreId=@s AND FileName LIKE 'sitebot/%'", c, tx))
                {
                    cmd.Parameters.AddWithValue("@s", id);
                    using (var r = cmd.ExecuteReader()) while (r.Read()) have[(string)r["FileName"]] = Tuple.Create((int)r["Id"], (string)r["Title"], (string)r["Content"]);
                }
                foreach (var p in parts)
                {
                    Tuple<int, string, string> old;
                    if (have.TryGetValue(p.FileName, out old))
                    {
                        have.Remove(p.FileName);
                        if (old.Item2 == p.Title && old.Item3 == p.Content) continue;
                        using (var cmd = new SqlCommand("UPDATE dbo.KnowledgeItems SET Title=@t, Content=@c, UpdatedAt=SYSUTCDATETIME() WHERE Id=@id", c, tx))
                        { cmd.Parameters.AddWithValue("@t", p.Title); cmd.Parameters.AddWithValue("@c", p.Content); cmd.Parameters.AddWithValue("@id", old.Item1); cmd.ExecuteNonQuery(); }
                    }
                    else
                        using (var cmd = new SqlCommand("INSERT INTO dbo.KnowledgeItems (StoreId, Title, SourceType, FileName, Content) VALUES (@s,@t,'md',@f,@c)", c, tx))
                        { cmd.Parameters.AddWithValue("@s", id); cmd.Parameters.AddWithValue("@t", p.Title); cmd.Parameters.AddWithValue("@f", p.FileName); cmd.Parameters.AddWithValue("@c", p.Content); cmd.ExecuteNonQuery(); }
                }
                foreach (var gone in have.Values)
                    using (var cmd = new SqlCommand("DELETE FROM dbo.KnowledgeItems WHERE Id=@id", c, tx)) { cmd.Parameters.AddWithValue("@id", gone.Item1); cmd.ExecuteNonQuery(); }

                using (var cmd = new SqlCommand("UPDATE dbo.Stores SET DataVersion = DataVersion + 1 WHERE Id=@s", c, tx)) { cmd.Parameters.AddWithValue("@s", id); cmd.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand(@"MERGE dbo.AppSettings AS t USING (SELECT @k AS [Key]) AS x ON t.[Key] = x.[Key]
                                                  WHEN MATCHED THEN UPDATE SET [Value] = @v WHEN NOT MATCHED THEN INSERT ([Key], [Value]) VALUES (@k, @v);", c, tx))
                { cmd.Parameters.AddWithValue("@k", HashKey); cmd.Parameters.AddWithValue("@v", hash); cmd.ExecuteNonQuery(); }
                tx.Commit();
            }
        }

        static string Str(JsonElement o, string k)
        {
            JsonElement v;
            if (!o.TryGetProperty(k, out v) || v.ValueKind != JsonValueKind.String) return null;
            var s = v.GetString().Replace("\r\n", "\n").Trim();
            return s.Length == 0 ? null : s;
        }
        static string Cut(string s, int max) { return s == null ? null : (s.Length > max ? s.Substring(0, max) : s); }

        // ---------- the prices as the admin set them ----------
        static Dictionary<string, decimal> LiveValues(SqlConnection c)
        {
            var d = new Dictionary<string, decimal>(StringComparer.Ordinal)
            {
                { "shop_price", ShopRent.Price(c) },          // «متجري» a month (AppSettings ShopPrice)
                { "wa_multi", WaLines.UnitPrice(c, 2) },      // each WhatsApp number past the first (WaMultiPrice)
                { "trial_days", Billing.FreeDays(c) },
                { "trial_messages", Billing.FreeMessages(c) },
                { "app_gift", AppGift.On(c) ? AppGift.Amount(c) : 0 },   // «🎁 هدية الأبلكيشن» (AppGift.cs); 0 = off
            };
            // the plans by id, for worked examples (2026-12-13: the files still said 1000 / 1300 / 1600 after the 10-Dec offer ended)
            foreach (var p in Billing.Plans(c, false)) { d["plan" + p.Id] = Billing.FinalPrice(p); d["plan" + p.Id + "_list"] = p.PriceEgp; }
            decimal a, b;
            if (d.TryGetValue("plan1", out a) && d.TryGetValue("plan2", out b)) d["plan_up"] = b - a;   // الأساسية → المتقدمة, a month
            return d;
        }

        static readonly System.Text.RegularExpressions.Regex Slot = new System.Text.RegularExpressions.Regex(@"\{\{\s*([a-z][a-z0-9_]*)\s*(?:\*\s*(\d+)\s*)?(?:/\s*(\d+)\s*)?\}\}");

        // {{name}}, {{name*N}}, {{name*N/M}} -> the number, rounded; an unknown name stays as it is (the tests look for "{{")
        public static string Fill(string text, Dictionary<string, decimal> live)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("{{", StringComparison.Ordinal) < 0) return text;
            return Slot.Replace(text, m =>
            {
                decimal v;
                if (!live.TryGetValue(m.Groups[1].Value, out v)) return m.Value;
                if (m.Groups[2].Success) v *= decimal.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                if (m.Groups[3].Success) { var d = decimal.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture); if (d == 0) return m.Value; v /= d; }
                return N(v);
            });
        }

        static string N(decimal v) { return Math.Round(v, 0, MidpointRounding.AwayFromZero).ToString("0", System.Globalization.CultureInfo.InvariantCulture); }
        static string Days(int n) { return n == 1 ? "يوم واحد" : n == 2 ? "يومين" : n >= 3 && n <= 10 ? n + " أيام" : n + " يوم"; }

        // «الأسعار دلوقتي»: every price from the settings, first among the parts
        static Part LivePart(SqlConnection c, Dictionary<string, decimal> live)
        {
            const string title = "الأسعار دلوقتي (من إعدادات Sellybot)";
            var t = new StringBuilder("# " + title + "\n");
            t.Append("الأرقام دي متاخدة من إعدادات Sellybot نفسها، وبتتغيّر لوحدها أول ما الإدارة تغيّر سعر. هي الأصح: لو رقم في أي جزء تاني أو في رد قديم في المحادثة مختلف عنها، قول اللي هنا.\n\n");
            var plans = Billing.Plans(c, false);
            if (plans.Count > 0)
            {
                t.Append("الباقات:\n");
                foreach (var p in plans) t.Append("- ").Append(PlanLine(c, p)).Append('\n');
                t.Append('\n');
            }
            t.Append("- كل رقم واتساب زيادة على الرقم الأول: ").Append(N(live["wa_multi"])).Append(" ج.م في الشهر.\n");
            if (live["shop_price"] > 0)
                t.Append("- إيجار «متجري» (المتجر الأونلاين الجاهز باسمك على sellystore.online): ").Append(N(live["shop_price"])).Append(" ج.م في الشهر، اشتراك لوحده منفصل عن الباقة.\n");
            // «الدومين» (2026-12-02: «طب والدوبامين؟» got «مش لاقي تفاصيل»): the store's address, and whether its own domain is open (ShopDomains.On)
            bool ownDomain = false; try { ownDomain = ShopDomains.On(c); } catch (Exception ex) { Log.Error(ex); }
            t.Append("- الدومين (لينك «متجري»): كل متجر بياخد لينك باسمه https://اسم-متجرك.sellystore.online جوه الإيجار من غير فلوس زيادة. ")
             .Append(ownDomain ? "ولو عندك دومين خاص بيك (زي nour.com) تقدر تربطه بمتجرك من «متجري»، والخطوات بتظهرلك هناك.\n"
                               : "ربط دومين خاص بيك (زي nour.com) مش متاح دلوقتي.\n");
            // «متجري» open to every store or still with a few testers (Shops.On = AppSettings ShopOn): the files can't know, so it's said here
            bool shopOpen = false; try { shopOpen = Shops.On(c); } catch (Exception ex) { Log.Error(ex); }
            t.Append(shopOpen
                ? "- «متجري» مفتوح لكل التجار دلوقتي: زرار «🏪 متجري» في القايمة اللي فوق في لوحة التحكم. عشان يبني متجره لازم يكون في «المجانية» أو باقة شغالة.\n"
                : "- «متجري» لسه بيتجرّب مع تجار قليلين ومش مفتوح للكل: لو زرار «🏪 متجري» مش ظاهر في لوحة التحكم، يبقى لسه مش متاح لحسابه، وماتوعدش بميعاد.\n");
            // «معرض» (a showroom template): known once the admin opens it to merchants (ShopTemplates.IsOpen), like every template's own choice
            try
            {
                foreach (var k in ShopTemplates.Cards().Where(x => x.Catalog && !x.Buy && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): للعرض والاستفسار بس، من غير سلة ولا طلب أونلاين، والأسعار مخفية إلا لو صاحب المتجر فعّل «اعرض الأسعار». تحت كل قطعة مقاساتها وخامتها، والزبون يسأل عليها على واتساب المحل أو يجمّع القطع في «قايمة الاستفسار» ويبعتها كلها في رسالة واحدة. بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «سُفرة» (the restaurant menu template): known once the admin opens it, like «معرض»
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "sofra" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): منيو بأقسام وشريط بيتنقّل بينها، وكل طبق بصورته ووصفه وسعره وزرار + يضيفه للسلة على طول. الزبون يختار الحجم ويكتب ملاحظة للمطبخ (زي «من غير بصل»)، والسلة والطلب زي أي متجر. المطعم بيكتب مواعيده ويوم إجازته، والمنيو بيقول لوحده «مفتوح» ولا «مقفول»، ولو مقفول يا الزبون يتفرّج بس يا يطلب وطلبه يتجهز أول ما يفتح. وفيه «الطلب بيوصل في حوالي كام دقيقة» و«الأكتر طلبًا» أول المنيو، وعلامة حار ونباتي ويكفي كام فرد على كل طبق. فيه مطعم تجريبي «فحم وفرن» بأكلات وصور حقيقية يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «قعدة» (restaurant-café, food and drinks): known once the admin opens it
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "qaada" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): منيو بعالمين، الأكل والمشروبات، وزرار بيقلب بينهم. «العروض» أول المنيو: صاحب المتجر يعلّم على «حطه في «العروض»» ويكتب «العرض فيه إيه؟» (زي نص فرخة ورز بسمتي)، والعرض بيظهر في كارت كبير وتحته اللي فيه و«وفّر» كام. «طلب مخصوص»: الزبون يختار من المنيو كله العدد والحجم ويكتب الزيادات، والمجموع بيتحسب لوحده، والزيادات بتوصل التاجر مكتوبة وهو اللي بيقول سعرها. أحجام المشروب كبايات تتضاف بضغطة، والزبون يختار سخن ولا ساقع والسكر، وفيه «تشرب معاها إيه؟» ومواعيد «مفتوح» و«مقفول» زي «سُفرة». فيه كافيه تجريبي «لمّة» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «عزومة» (grills, trays, feasts, by the number of people): known while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "ezooma" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): الزبون يقول «إنتو كام؟»، وكل طبق يختاره بينزل على سفرة مرسومة من فوق حواليها كراسي بعددهم، وتحتها الأكل يكفي حوالي كام واحد (تقريبي، من «يكفي كام فرد؟» اللي صاحب المطعم بيكتبها، وبيتحسب لوحده للأصناف بالربع والنص والكيلو). «العزايم» الكاملة زي «عزومة لـ 6» أول المنيو وتحتها اللي فيها وهيوفّروا كام، والباقي مترتب زي الأكلة: سلطات ومشويات وصواني وحلويات ومشروبات. السلة هي السفرة نفسها، و«طلب مخصوص» والمواعيد والملاحظة للمطبخ زي «قعدة»، ومعاه المنيو الإلكتروني وكود الـ QR. فيه مطعم تجريبي اسمه «الترابيزة الكبيرة» بيتفتح من 👁️ على القالب. بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «ع الماشي» (fast food, the order written on a kitchen ticket): the same
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "mashy" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): طلب الزبون بيتكتب قدامه على «البون» زي بون المطبخ، كل صنف بعدده وحجمه وملاحظته وسعره والمجموع تحت. على الكمبيوتر البون جنب المنيو، وعلى الموبايل شريط تحت بيتشد لفوق. الأحجام زراير على كارت الصنف بسعرها، و«كمّلها وجبة» بيعرض اللي صاحب المتجر اختاره في «منتجات بتكمّله» (كل واحد بسعره). وفيه «العروض» و«العرض فيه إيه؟» و«طلب مخصوص» والملاحظات ومواعيد «مفتوح» و«مقفول» زي «قعدة»، وصفحة منيو وكارت QR بألوانه. فيه مطعم تجريبي «طرقعة» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «لقطة» (a café or restaurant that sells by the photo: one dish per screen): the same
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "laqta" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): المنيو صنف في كل شاشة زي الستوري: صورة الصنف مالية الموبايل واسمه كبير عليها وسعره وزرار «ضيف»، والزبون يقلّب لفوق للي بعده. شريط الأقسام فوق، وزرار «الشبكة» بيوري كل الأصناف صغيرة. الأحجام والسخن والساقع والسكر في شاشة صغيرة بتطلع من تحت، والطلب في عدّاد صغير عايم فوق الصور. على الكمبيوتر الصورة في برواز طويل وجنبها قايمة القسم. الصنف اللي مالوش صورة بيتعمل له شكل بالكتابة، بس الأحسن يصوّر أصنافه بالطول. «العروض» و«طلب مخصوص» والمواعيد والملاحظة زي «قعدة»، ومعاه المنيو الإلكتروني وكارت QR عليه صورة المكان. فيه كافيه تجريبي «صحن وفنجان» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «خالص» (honey, ghee, cheese, oils, country food): said while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "khalis" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): صورة كبيرة عليها شارة صغيرة وعنوان وزرار واحد، وتحتها «صندوق الوعد» بكلام صاحب المتجر نفسه (لو مكتبش حاجة مابيظهرش). الأقسام دواير شبه غطيان البرطمانات بألوان زيتوني وعسلي وبني، وتحتها آراء الزباين الحقيقية لو فيه، و«بوكسات التوفير» من عروض «بكدج» (الزبون يضيف البوكس كله بضغطة والسلة بتحسبه)، وصف منتجات لكل قسم. على الكارت الزبون يختار الوزن (زي ربع كيلو ونص كيلو وكيلو، لو المنتج ليه اختيار واحد فيه من 2 لـ 4 أوزان) والسعر بيتغير، ومعاه «الكيلو بـ كام» أو «اللتر بـ كام» محسوب من الوزن، وزرار «أضف إلى السلة» بعرض الكارت. شارات «طبيعي 100%» و«بلدي» و«صنع بيتي» وغيرها بتظهر بس على المنتج اللي صاحب المتجر اختارهاله، ومعاها «جاي منين؟» والمكونات وطريقة الحفظ والصلاحية في صفحة المنتج. وفي الآخر «ليه تشتري مننا؟» من الشحن والدفع والاسترجاع بتوعه (أو سطوره هو)، وأسئلة بتتسأل كتير (من قسم «أسئلة متكررة» لو ضافه)، وخانة متابعة العروض على الواتساب. فيه متجر تجريبي «مونة البلد» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «كتّان» (calm clothes in natural fabrics: linen, cotton, wool): said while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "kettan" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): لهدوم بخامات طبيعية زي الكتان والقطن والصوف، بشكل هادي ومحتشم. فوق صورة كبيرة في قوس عليها غرزة مرسومة وعنوان على سطرين، وتحتها أربع أرقام كبيرة محسوبة من المتجر نفسه (عدد القطع والخامات وأيام الاسترجاع والتوصيل) أو اللي صاحب المتجر يكتبها، وكلمات كبيرة بتعدّي ببطء، والأقسام أقواس. على كارت القطعة اسم الخامة على الصورة ودواير الألوان (الصورة بتتغير مع اللون) والمقاسات، والمقاس الخلصان عليه شطب. «كوّن طقمك»: الزبون يختار توب وبعده البنطلون أو الجيبة اللي معاه، والاتنين بسعر الطقم، والطقم ده عرض «بكدج» صاحب المتجر بيعمله والسلة بتحسبه. وفيه «من عندنا لدولابك» تلات خطوات بصورها وحكاية المتجر بصورتين و«اعتني بيها» أربع نصايح غسيل وكوي، وكل ده صاحب المتجر بيكتبه أو بيقفله. في صفحة القطعة الخامة ونسبتها والقصّة (كم طويل، واسع، مش شفاف، مناسب للمحجبات) وملاحظة المقاس (زي «واسع شوية، خد الأصغر») وطريقة الغسيل، وفي القايمة فلترة بالخامة والمقاس واللون والقصّة. فيه متجر تجريبي «بيت النول» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «خشب» (solid-wood furniture and home decor): said while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "khashab" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): فوق عنوان كبير جدًا وجنبه كلام صاحب المتجر وزرار، وتحته صف صور طويلة بحواف مدورة: صورته الكبيرة (السلايدز بتتبدل فيها) وجنبها أقسامه وأساميها على الصور، والصف بيتفتح زي الدرج أول ما الزبون يدخل (مرة واحدة، ومابيتحركش لو الحركة مقفولة). شريط العروض بلون الماهوجني جنب صورة (اللي يختارها أو صورة من القطع اللي عليها العرض)، بيظهر بس لو فيه عرض شغال أو منتجات عليها سعر قديم، والعداد بيظهر بس لو صاحب المتجر حط للعرض ميعاد نهاية وفتح «عداد تنازلي». «اتسوق الأوضة»: الأقسام دواير زي حلقات جذع الشجرة، والزبون يختار قسم فتظهر صورته الكبيرة (من «غلاف صفحة القسم») وجنبها 3 قطع منه يضيفها بزرار «+». المنتجات 4 في الصف وتحت اسم كل قطعة مقاسها الحقيقي (العرض × العمق × الارتفاع بالسم). وفيه كروت الهدايا لو فاتحها من «المكافآت»، وحاجات المتجر الحقيقية (الدفع عند الاستلام، التصنيع بالطلب، التوصيل، التركيب، الاستبدال) جنب صورتين ومن إعداداته بس، و«اتسوق بالخشب والخامة». في صفحة القطعة رسمة ليها من قدّام ومن الجنب بالأرقام اللي كتبها، والخشب والخامة، و«بيتصنع بالطلب في X يوم» والتركيب وعدد اللي بيقعدوا عليها والضمان وطريقة العناية، وكل ده من «تفاصيل المنتج» اللي صاحب المتجر بيملاها. والسلة بتقول الطلب هيجهز في قد إيه لو فيه قطع بالطلب، وفي القايمة فلترة بالخشب واللون و«من غير انتظار تصنيع». فيه متجر تجريبي «زان وجريد» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «أرشيف» (vintage and second-hand clothes, one of each piece): said while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "arsheef" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): فوق صور صاحب المتجر (السلايدز وبعدها صور أقسامه) متثبتة مايلة على لوح رمادي زي صور متعلقة، والعنوان مطبوع على شريط غامق، والصور بتنزل على اللوح أول ما الزبون يدخل (مرة واحدة، ومابتتحركش لو الحركة مقفولة). تحتها شريط غامق ماشي بعدد القطع وأقدم سنة و«كل قطعة ليها رقم» والعقود والأقسام، أو بكلامه هو. الأقسام شكل ملفات على لسانها الاسم وعدد القطع. على كارت القطعة رقمها (من «رقم القطعة» أو رقم المنتج) وسنتها وحالتها على تيكيت (جديدة بالتيكيت، زي الجديدة، ممتازة، كويسة، محتاجة تصليح بسيط)، و«آخر قطعة» بس لو المخزون واحدة (ومابتتكتبش على كل الكروت لو أغلب القطع منها واحدة)، والمقاس الخلصان عليه شطب. «عبر السنين» العقود اللي فيها أكتر قطع من «سنة القطعة» (أو سطور يكتبها هو)، والضغط على عقد بيفتح قطعه. وفيه كلمة من صاحب المتجر بين صورتين (بس لو كتبها)، و«صور من الأرشيف» صور بولارويد مايلة بخط إيد وختم بالسنة، و«الكتالوج كله» بعدد القطع المتاحة وأقدم قطعة، و«اتسوق الأرشيف بالسعر» تلات زراير من أسعاره الحقيقية. في صفحة القطعة «كارت الأرشيف»: الرقم والسنة وعقدها والحالة و«عيوب أو ملاحظات» زي ما كتبها والخامة والمقاسات بالسم (عرض الصدر والطول والكم والوسط) وجاية منين، وكل ده من «تفاصيل المنتج» اللي صاحب المتجر بيملاها، واللي مايملاهاش مابيظهرش. في القايمة فلترة بالقسم والعقد والحالة والمقاس والسعر واللي متاح بس، و2 أو 3 أو 4 في الصف. ولو حط كود خصم في «رسالة الترحيب» بيظهر للزبون أول مرة في كارت صغير يقفله. فيه متجر تجريبي «السندرة» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «فخامة» (classic furniture, mirrors, chandeliers and decor): said while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "fakhama" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): فوق شريط رفيع ماشي بكلام «شريط الإعلانات» (أو من إعدادات المتجر: مدة التوصيل والدفع عند الاستلام والاستبدال والتوصيل المجاني)، وعنوان كبير بخط رفيع وجنبه صورة صاحب المتجر الكبيرة جوه برواز زي المراية بقوس فوق وخطين نحاس، ونور بيعدّي على الإزاز مرة أول ما الزبون يدخل (ومابيظهرش لو الحركة مقفولة). زرارين: زرار الصورة الكبيرة و«القطع المميزة» لو فيه منتجات مميزة. «اتسوق حسب الأوضة»: الأقسام مرايات مدورة والمختارة عليها حلقة نحاس، وجنبها لوح غامق فيه صورة القسم (من «غلاف صفحة القسم») و3 قطع منه بزرار «+». أربع مربعات بحاجات المتجر الحقيقية (مدة التوصيل، الدفع عند الاستلام، الاستبدال، التركيب، التصنيع بالطلب) من إعداداته ومنتجاته بس، والمنتجات 4 في الصف وتحت الاسم الخامة والتشطيب وألوان المخمل. «كويس تعرف» أسئلة وإجابات في عمودين: أسئلته هو لو ضاف قسم «أسئلة متكررة»، ولو لأ إجابات من إعداداته. «اللوك»: صورة كبيرة وجواها كارت صغير لقطعة منها بسعرها وزرار «أضف». وتلات كروت عروض من عروضه الشغالة بس («بكدج» بزرار «ضيف الطقم كله»، وخصم الكمية، والتوصيل المجاني، والكود بزرار «انسخ الكود»)، والعداد بيظهر بس لو العرض ليه ميعاد نهاية وفاتح «عداد تنازلي». في صفحة القطعة «كارت القطعة»: العرض والعمق والارتفاع بالسم والخامة والتشطيب (ورق دهب، ورق فضة، دهبي أنتيك…) ومدة التصنيع بالطلب والتركيب والضمان والعناية، وكل ده من «تفاصيل المنتج» اللي صاحب المتجر بيملاها، واللي مايملاهاش مابيظهرش. والسلة بتقول الطلب هيجهز في قد إيه لو فيه قطع بالطلب. في القايمة فلترة بالقسم والخامة والتشطيب واللون و«جاهزة من غير انتظار» والسعر، و2 أو 3 أو 4 في الصف. ولو حط كود خصم في «رسالة الترحيب» بيظهر للزبون أول مرة في كارت صغير يقفله. القالب بيفتح فاتح (عاجي وحبر ونحاس) وفيه زرار للغامق. فيه متجر تجريبي «مخمل ونحاس» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «غيمة» (homewear, pyjamas, galabiyas, robes, hoodies, socks): said while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "ghayma" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): ألوان فاتحة هادية (سما لبني وكحلي وأصفر زي القمر) وكل حاجة مدورة. فوق شريط بيبدّل سطور «شريط الإعلانات» واحد واحد، وهيدر أبيض مدور الاسم في أوله. عنوان كبير بخط تقيل مدور وجنبه كومة كروت مايلة فوق غيمة: صورة صاحب المتجر الكبيرة ورا وقدّامها قطعتين من منتجاته (المميزة الأول) باسمها وسعرها، والكومة بتنزل على الغيمة مرة واحدة أول ما الزبون يدخل (ومابتتحركش لو الحركة مقفولة). تحت الزرار لحد حاجتين حقيقيتين بس: كود «رسالة الترحيب» والتوصيل المجاني فوق مبلغ. الأقسام كروت ملونة: قسم كبير بصورته وأربعة صغيرين وكل قسم ليه لون بيفضل معاه. تلات كروت عروض من عروضه الشغالة بس (العرض اللي ليه ميعاد نهاية الأول بالعداد لو فاتح «عداد تنازلي»، و«بكدج» بزرار «ضيف الطقم كله»، وخصم الكمية، والتوصيل المجاني، والكود بزرار «انسخ الكود»). «نسّق طقمك»: صف للتوب وصف للبنطلون، الزبون يختار واحد من كل صف ويضيفهم بزرار، والسعر بيبقى سعر الطقم بس لو صاحب المتجر عامل الاتنين «بكدج» في «العروض» (والسلة بتحسبه)، غير كده مجموعهم. «لاقي إحساسك» صف منتجات وفوقه زراير الأقسام. «ناعم قد إيه؟» أربع مربعات: سطوره هو لو كتبها، ولو لأ عدد القطع الدافية والخفيفة والمبطّنة… من «إحساس القطعة» في منتجاته (والضغط بيفتحها). «على قد ميزانيتك» تلات زراير بأسعار من أسعاره. وأسئلة وإجابات: أسئلته لو ضاف قسم «أسئلة متكررة»، ولو لأ من إعداداته. على الكارت إحساس القطعة وألوانها (بتغيّر الصورة) ومقاساتها والخلصان عليه شطب. في صفحة القطعة «إحساس القطعة» (الخامة واللي معمولة منه ودافي/خفيف/مبطّن والقصّة) و«نسّقها مع» و«كمّلها بطقم» و«الخامة والغسيل»، وكل ده من «تفاصيل المنتج» اللي صاحب المتجر بيملاها، واللي مايملاهاش مابيظهرش. في القايمة فلترة بالقسم والإحساس والخامة والمقاس واللون والسعر واللي متاح بس، و2 أو 3 أو 4 في الصف. ولو حط كود خصم في «رسالة الترحيب» بيظهر للزبون أول مرة في كارت صغير يقفله. القالب بيفتح فاتح وفيه زرار للغامق (كحلي بالليل). فيه متجر تجريبي «ليلة هادية» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «حركة» (modest sportswear, shoes, gym bags and gear): said while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "haraka" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): ألوان رياضية: أرضية فاتحة لون الطباشير، وحبر غامق، والزراير بنفسجي زي لون تراك الجري، وأصفر فسفوري صغير (الشريط اللي فوق وخط البداية ونقط اللوك). عنوان كبير بخط رياضي مربع وزرارين (زرار الصورة الكبيرة و«اتسوّق حسب النشاط»)، وجنبه صورة صاحب المتجر جوه قوس زي منحنى تراك الجري بأربع حارات وأرقامها عند خط البداية، والخطوط بترسم نفسها حوالين المنحنى مرة واحدة أول ما الزبون يدخل (ومابتتحركش لو الحركة مقفولة). «اتسوق اللوك»: صورة صاحب المتجر وعليها نقط هو بيحطها (اسم القطعة أو لينكها ومكانها في الصورة)، والزبون يدوس على نقطة يشوف كارت القطعة بسعرها الحقيقي وزرار «أضف للسلة»، وزرار يضيف القطع كلها بمجموع أسعارها (والقطع اللي عاملها عرض «بكدج» بتتحسب بسعر الطقم، زي السلة بالظبط)، ومابيظهرش من غير الصورة ونقطة على قطعة موجودة. تلات كروت عروض من عروضه الشغالة بس (بنفسجي وغامق وفاتح؛ «بكدج» بزرار «ضيف الطقم كله»، وخصم الكمية، والتوصيل المجاني، والكود بزرار «انسخ الكود»، والعداد بس لو العرض ليه ميعاد نهاية وفاتح «عداد تنازلي»). «اتسوق حسب النشاط»: أقسامه زراير فوق صف كروت طويلة. «وصل جديد» أحدث القطع على شريط بنفسجي فاتح وتحت كل كارت زرار «أضف للسلة» بعرضه. «كوّن طقمك»: توب وبنطلون بملخّص، والسعر سعر الطقم بس لو الاتنين عرض «بكدج» (والسلة بتحسبه)، غير كده مجموعهم. «معمول للحركة» أربع حارات بأرقام 01 لـ 04: سطوره هو، ولو لأ عدد القطع اللي بتسحب العرق وبتنشف بسرعة… من منتجاته (والضغط بيفتحها). «من التمرين للشارع» عروض «بكدج» بتاعته صفوف بأرقام وسعر الطقم جنب صورته، وصف صور أقسامه. على الكارت الستر (كم طويل، واسعة، مناسبة للمحجبات…) أو اللي الخامة بتعمله، والألوان (بتغيّر الصورة) والمقاسات والخلصان عليه شطب. في صفحة القطعة «تفاصيل الحركة» (النشاط، الخامة بتعمل إيه، الستر، الخامة والتركيب، القصّة) و«نسّقها مع» و«كمّلها بطقم» و«الخامة والعناية»، وكل ده من «تفاصيل المنتج» اللي صاحب المتجر بيملاها، واللي مايملاهاش مابيظهرش. في القايمة فلترة بالقسم والنشاط والستر واللي الخامة بتعمله والخامة والمقاس واللون والسعر واللي متاح بس، و2 أو 3 أو 4 في الصف. ولو حط كود خصم في «رسالة الترحيب» بيظهر للزبون أول مرة في كارت صغير يقفله. القالب بيفتح فاتح وفيه زرار للغامق (تراك بالليل والزراير أصفر فسفوري). فيه متجر تجريبي «خط البداية» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «وكالة» (a store that BUYS from the customer: scrap, used furniture, appliances, ACs, phones): said while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "wekala" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): للي بيشتري من الزبون مش بيبيع له. مفيش سلة ولا طلب ولا شحن ولا دفع: على كل حاجة سعر الشراء «من 13 ج.م / الكيلو» (أو للطن أو القطعة أو الجهاز أو المتر)، ولو صاحب المتجر حب «لحد كام» (أعلى سعر) وكلمة قصيرة جنب السعر، ولو ساب السعر صفر بيظهر «السعر بعد المعاينة». فوق عنوان كبير «عندك إيه تبيعه؟» بخط عريض زي يافطة الوكالة، وجنبه صورته (أو صور 3 من حاجاته) وتحتها شاشة زي شاشة الميزان بأرقام منوّرة بتعرض أسعاره واحد واحد (مابتتحركش لو الحركة مقفولة، وتتقفل من «إعدادات القالب»). «بنشتري إيه؟» أقسامه كروت بصورها، و«أسعار الشراء» لوحة زي يافطة الأسعار: كل حاجة سطر بصورتها واسمها وسعرها وزرار «ابعت الكمية»، وفوقها زراير الأقسام. الزبون يكتب الكمية تقريبًا على شاشة زي الميزان (أو يختار كمية جاهزة زي 10 أو 50 كيلو)، وملاحظة ومنطقته لو حب، ويشوف رسالته مطبوعة زي كارتة الوزن، ويبعتها على واتساب المحل في رسالة واحدة («أهلًا، عايز أبيع نحاس أحمر، الكمية حوالي 50 كيلو…» ولينك الحاجة)، أو يضيفها لـ«قايمة البيع» ويجمّع كذا حاجة بكمياتها ويبعتهم مرة واحدة. وفيه «اتصل بينا» و«اسأل المساعد». ومفيش أي إجمالي فلوس: السعر النهائي بعد الوزن والمعاينة. «إزاي تبيع لنا» تلات خطوات، و«بنشتري في» و«بنيجي نشيل من عندك» و«معاينة ووزن عندك» ومواعيد الشغل لو كتبها في «إعدادات القالب». في كل منتج خانات القالب: «السعر للـ» (كيلو، طن، قطعة، جهاز، متر) و«لحد كام؟» و«كلمة جنب السعر». المساعد في المتجر ده عارف إن المحل بيشتري: بيقول السعر للوحدة ومابيحسبش إجمالي، ومابيوعدش بسعر نهائي ولا بميعاد نقل، وبياخد من الزبون الحاجة والكمية والمنطقة ورقمه ويوصّله لصاحب المحل. صفحات الشحن والاسترجاع مابتظهرش في المتجر ده. القالب بيفتح فاتح وفيه زرار للغامق. فيه متجر تجريبي «وكالة الخير» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «محصول» (farm supplies: fertilisers, pesticides, seeds): known once the admin opens it
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "mahsool" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): للمزارعين. الزبون يكتب مساحة أرضه مرة واحدة (فدان أو قيراط)، وكل سماد ليه معدل بيقوله محتاج منه كام شكارة، وفيه صف «محتاجه لأرضك» وزرار يضيف العدد كله للسلة. في صفحة كل منتج حاسبة (للفدان أو القيراط أو الشجرة أو لكل 100 لتر ميّه، وبالمحصول لو المعدل بيختلف) و«البطاقة الفنية»: تركيب N-P-K والمعدل وحجم العبوة وطريقة الاستخدام والميعاد وفترة الأمان قبل الحصاد للمبيدات ومسموح في الزراعة العضوية ورقم التسجيل في وزارة الزراعة، ومع المبيدات تحذير الاستخدام. الزبون بيدوّر بمحصوله (قمح، ذرة، طماطم، موالح…)، وفيه شريط الموسم الشتوي أو الصيفي، و«اسأل المهندس الزراعي» لو صاحب المتجر عنده مهندس، وكلمة للكميات الكبيرة، والسلة بتقول وزن الطلب كله. كل ده من خانات القالب اللي صاحب المتجر بيملاها في كل منتج («نوع المنتج»، «المحاصيل اللي يناسبها»، «المعدل»، «العبوة الواحدة فيها كام؟»…)، واللي مايملاهاش مابتظهرش. فيه متجر تجريبي «غيط الخير» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «غُرزة» (handmade: crochet, candles, resin, embroidery, sewing): open from the start; said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "ghorza" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): لكل اللي بيشتغل بإيده. على كل قطعة «بإيد مين» (اسم الصانع، وكارت عنه في صفحة المنتج وزرار يفتح كل شغله)، والقطع اللي بتتعمل بالطلب مكتوب عليها «بيتعمل في 5 أيام» وصفحة المنتج بتقول «لو طلبتها النهارده تجهز يوم كذا»، والسلة بتقول الطلب كله يجهز إمتى. الزبون يكتب الاسم أو اللون اللي عايزه على القطعة وبيوصل للتاجر جنبها في الطلب، أو يطلب «تصميم مخصوص»: يكتب فكرته والألوان والميزانية والميعاد وتتبعت للتاجر على واتساب. وفي صفحة المنتج «إزاي بتتعمل؟» خطوة بخطوة والخامة والمقاس والعناية. الرئيسية فيها صورة كبيرة والقايمة فوقها وشريط أقسام بيتحرك و«من الورشة» و«صنّاعنا»، وصفحة المنتجات فيها فلاتر (جاهز للشحن ولا بالطلب، السعر، الأقسام، اللون، الصانع) وعرض 2 أو 3 أو 4 في الصف. وفيه رسالة ترحيب صغيرة بكود خصم يكتبه التاجر في «إعدادات القالب». كل ده من خانات القالب في المنتج («اتعمل بإيد مين؟»، «بيتعمل في كام يوم؟»، «الزبون يكتب الاسم أو اللون»، «إزاي بتتعمل؟»…)، واللي مايملاهاش مابتظهرش. فيه متجر تجريبي «إيد وخيط» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «لمسة» (accessories: sunglasses, watches, belts, bags, wallets): open from the start; said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "lamsa" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): لمحلات الإكسسوارات. الزبون يتسوّق حسب النوع (كروت كبيرة للأقسام بصورها) أو حسب المناسبة (شغل، سهرة، كاجوال، سفر، هدية، رياضة)، وكل لون بدايرة على الكارت بتقلب صورة المنتج للونه وبتختاره لزرار السلة. «كمّل الإطلالة»: عروض «بكدج» اللي التاجر بيعملها من «العروض والكوبونات» (زي محفظة وحزام وساعة بسعر واحد) بتظهر في الرئيسية وفي صفحة كل منتج فيها، والزبون يضيف الطقم كله بضغطة ويختار مقاس أو لون كل قطعة، والسلة بتقوله يضيف إيه عشان ياخد سعر الطقم، والسعر بيتحسب لما القطع كلها تبقى في السلة. في صفحة الحزام «اعرف مقاسك»: الزبون يكتب مقاس وسطه أو البنطلون والقالب بيزوّد 10 سم ويختارله المقاس. وفي النضارات «إيه النضارة اللي تليق على وشك؟»: الزبون يختار شكل وشّه (بيضاوي، مدوّر، مربع، قلب، طويل) ويشوف النضارات اللي بتليق عليه ونصيحة. صفحة المنتجات فيها فلاتر (المتوفر، السعر، الأقسام، اللون، شكل الوش، المناسبة، لمين، الخامة) وعرض 2 أو 3 أو 4 في الصف، وفيه رسالة ترحيب صغيرة بكود خصم. كل ده من خانات القالب في المنتج («تنفع لأنهي مناسبة؟»، «لمين؟»، «الخامة»، «النضارة دي تليق على وش شكله إيه؟»، «ده حزام»…)، واللي مايملاهاش مابتظهرش. فيه متجر تجريبي «شياكة» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «مخزن» (wholesale: cartons, dozens, sacks): open from the start; said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "makhzan" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): للي بيبيع بالجملة. كل صنف مكتوب بيتباع بإيه (كرتونة، دستة، شوال، كيلو…) وفيه كام قطعة وسعر القطعة جوّه. أسعار الكميات من عروض «كل ما تزود توفر» في «العروض والكوبونات» (زي من 10 كراتين خصم 5%، ومن 25 خصم 8%): صفحة الصنف فيها جدول الأسعار وزراير سريعة للكميات، والكارت بيكتب أحسن سعر، والسلة بتحسبها لوحدها وبتقول للزبون يزوّد كام وياخد السعر الأقل. «اطلب بالجدول»: الأصناف كلها في جدول، الزبون يكتب الكميات ويضيفهم للسلة بضغطة واحدة. «اطلب نفس طلبك اللي فات» بيرجّع آخر طلب للسلة بنفس الكميات. «أقل كمية» في الصنف و«أقل قيمة للطلب» من إعدادات «الطلبات» بيظهروا للزبون، و«كمية أكبر من كده؟» بيبعتلك طلب عرض سعر على واتساب. كل ده من خانات القالب في المنتج («بيتباع بالـ»، «الوحدة فيها كام قطعة؟»، الوزن، بلد المنشأ، الصلاحية…)، واللي مايملاهاش مابتظهرش. فيه متجر تجريبي «مخازن الوادي» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «طبعة» (print on demand: tees, mugs, cards, invitations, photo gifts): open from the start; said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "tabaa" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): للي بيطبع حسب الطلب. الزبون يكتب الاسم أو الكلام (من «حاجة يكتبها الزبون» في المنتج) أو يرفع صورته، ويشوفهم مرسومين على صورة المنتج وهو بيكتب في المكان اللي التاجر محدده («الكتابة بتتطبع فين على الصورة؟» أو المكان بالظبط بالأرقام)، ويختار شكل الكتابة (عادي، خط عربي، بوستر، ختم) ولونها ولون المنتج (كل لون بصورته). كل اختياراته بتوصل في الطلب جنب المنتج ومابتغيرش السعر. «جرّب اسمك» في الرئيسية: الزبون يكتب اسمه مرة ويشوفه على كذا منتج وعلى الكروت. أسعار الكميات من عروض «كل ما تزود توفر» في «العروض والكوبونات» (زي من 10 تيشيرتات خصم 10%): جدول في صفحة المنتج والسلة بتحسبها لوحدها. وفيه «بيتطبع في كام يوم؟» والسلة بتقول الطلب يجهز إمتى، و«لكل مناسبة»، و«اطبع في 3 خطوات»، و«عندك تصميم جاهز؟» على واتساب. كل ده من خانات القالب في المنتج، واللي مايملاهاش مابتظهرش. فيه متجر تجريبي «نقطة حبر» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «لياقة» (supplements and gym gear): open from the start; said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "leyaqa" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): للي بيبيع مكملات وأدوات جيم. «إيه هدفك؟» في الرئيسية: الزبون يختار تضخيم أو تنشيف أو لياقة أو صحة عامة ويشوف المنتجات المناسبة مترتبة، الأنسب الأول (من «أنسب هدف للمنتج ده» و«ينفع كمان لأنهي أهداف؟» في المنتج). النكهات والأحجام اختيارات المنتج: كل نكهة بصورتها وكل حجم بسعره. من «الحصة كام جرام؟» ووزن الحجم (أو «عدد الحصص في العبوة») القالب بيكتب عدد الحصص وسعر الحصة و«العبوة هتكفيك كام يوم؟»، وفيه ترتيب «أرخص حصة». جدول القيمة الغذائية للحصة ولكل 100 جرام، والمكونات وطريقة الاستخدام والتنبيه. الستاكات من عروض «بكدج» في «العروض والكوبونات» (زي بروتين + كرياتين + شيكر بسعر واحد): الزبون يضيف الستاك بضغطة والسلة بتحسبه لوحدها، وأسعار الكميات من «كل ما تزود توفر». كل ده من خانات القالب في المنتج، واللي مايملاهاش مابتظهرش. فيه متجر تجريبي «فورمة» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «عيار» (gold, silver and accessories by the gram): open from the start; said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "eyar" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): للي بيبيع دهب وفضة بالجرام. التاجر بيكتب سعر الجرام النهاردة لكل عيار (21 و18 و24 والفضة 925) من «💰 سعر الجرام» فوق قايمة المنتجات في «متجري» ← «المنتجات»، ولما يحفظ: كل قطعة ليها عيار ووزن بيتحسب سعرها لوحده (الوزن × سعر جرام العيار + المصنعية، على الجرام أو على القطعة) ويتسجل عليها هي ومقاساتها، فالمتجر والسلة والأوردر بيقولوا نفس الرقم. خانات القطعة: «العيار»، «الوزن بالجرام»، «المصنعية» و«المصنعية محسوبة» (على الجرام أو على القطعة)، «المصنعية قبل الخصم» (السعر القديم يظهر مشطوب)، و«وزن كل مقاس» لو المقاسات أوزانها مختلفة. الإكسسوارات من غير عيار بتفضل بسعرها الثابت. الزبون بيشوف «سعر الجرام النهاردة» وإمتى اتحدّث، والعيار والوزن على كل كارت، و«السعر ده جاي منين؟» في صفحة القطعة، وفلاتر بالعيار والوزن والنوع، ودليل مقاس الخاتم، و«اطلب بالمقاس» و«عايز تبيع دهبك القديم؟» على واتساب. لو السعر اتغيّر وزبون فاتح السلة، السلة بتوريه الجديد قبل ما يأكد. فيه متجر تجريبي «دهب ستّي» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «العيادة» (meaad: clinics and medical centres, ShopBooking.cs): said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "meaad" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» (").Append(k.For).Append("): صفحة لعيادة أو مركز طبي، مفيهاش كلمة «متجر» ولا سلة ولا شحن. كل دكتور بصورته ولقبه وتخصصه وسعر الكشف وأنواع الزيارة (كشف، إعادة، استشارة…). لكل دكتور طريقة حجز: بميعاد بالساعة، أو بالدور في فترة، أو «طلب حجز» من غير ميعاد. المريض بيختار الدكتور واليوم والميعاد ويكتب اسمه وموبايله، وياخد رقم حجز وكود يغيّر أو يلغي بيهم من صفحة «حجزي». لو الدكتور مالوش مواعيد، أو اليوم مليان أو إجازة، المريض يبعت طلب حجز باليوم اللي يناسبه والعيادة بتتواصل معاه. مع كل حجز بتوصل رسالة واتساب للدكتور (على رقمه لو مكتوب في صفحته، وإلا على رقم التنبيه أو رقم العيادة)، والمريض بيوصله التأكيد والتذكير قبل الميعاد من واتساب العيادة لو مربوط. صاحب العيادة بيلاقي في لوحة التحكم «عيادتي» بدل «متجري»: «الحجوزات» (النهارده، الطلبات من غير ميعاد، الجاية، اللي فاتت، الملغية) وفيها تأكيد، تحديد ميعاد أو تغييره، تم الكشف، ماحضرش، إلغاء بسبب بيوصل للمريض، وحجز جديد بإيده؛ و«الدكاترة» بمواعيدهم وإجازاتهم؛ و«إعدادات الحجز» (التأكيد لوحده ولا بإيده، طلبات من غير ميعاد، الحجز لحد كام يوم قدام، أقل وقت قبل الميعاد، آخر وقت للإلغاء، التذكير، رقم التنبيه، وقفل يوم للعيادة كلها أو لدكتور). والمساعد على واتساب العيادة وعلى صفحتها بيقول المواعيد والأسعار وبيحجز للمريض. العيادة التجريبية «عيادات رعاية» من «👁️ شوفه بمنتجات تجريبية». بيتختار من «تصميم الصفحة» ← «شكل الصفحة»، والإيجار نفسه.\n");
                // «سَنَد» (sanad: home nursing and care, the same bookings as «العيادة» with the patient's area and address): said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "sanad" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» (").Append(k.For).Append("): صفحة حجز للتمريض والرعاية في البيت ومراكز الخدمات الطبية، على نفس نظام حجز «العيادة» ومفيهاش كلمة «متجر» ولا سلة ولا شحن. الخدمة هي البطل: كل كارت خدمة (من «دي خدمة مش دكتور» في «الدكاترة») جواه خدماته بأسعارها في قايمة، وله أيقونة مرسومة حسب اسمه لو مالوش صورة، وجنبهم «فريق التمريض» بصورهم ولقبهم. أول الصفحة «رعاية في بيتك» و«اختار الخدمة». المريض بيحجز بميعاد أو بالدور أو بطلب، ولو «الزيارة في البيت» شغالة (إعدادات القالب) بيختار منطقته من «المناطق اللي بتوصلها» أو يكتبها ويكتب عنوانه، والمنطقة والعنوان بيوصلوا في رسالة الحجز على الواتساب وفي «الحجوزات»؛ ولو للمركز عنوان بيختار «في البيت» أو «في المركز». «بنوصل لحد عندك» بالمناطق، وشريط ثقة بكلام التاجر، و«شغالين 24 ساعة» لو شغّلها. «حجزي» و«عيادتي» زي «العيادة». الصفحة التجريبية «طمأنينة للتمريض المنزلي» من «👁️ شوفه بمنتجات تجريبية». بيتختار من «تصميم الصفحة» ← «شكل الصفحة»، والإيجار نفسه.\n");
                // «حكيم» (hakeem: a doctor's own practice, the booking engine of «العيادة»): open from the start; said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "hakeem" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» (").Append(k.For).Append("): صفحة للدكتور نفسه، كأنها يافطته على باب العيادة، ومفيهاش كلمة «متجر» ولا سلة ولا شحن. أول ما الصفحة تفتح: اسم الدكتور كبير ولقبه وتخصصه، والشهادات والعضويات تحته، وصورته جنبه، وأقرب ميعاد فاضي. بعدها شريط «بالأرقام» (زي سنين الخبرة وعدد المرضى، صاحب العيادة بيكتبها بنفسه)، و«نبذة» فيها كلمة من الدكتور والوصف بتاعه، و«المشوار» سنة بسنة، وأنواع الكشف في قايمة أسعار جنب صندوق الحجز في نفس الصفحة. الحجز نفسه زي قالب «العيادة» بالظبط: بميعاد بالساعة أو بالدور أو «طلب حجز» من غير ميعاد، ورقم حجز وكود للتغيير والإلغاء من «حجزي»، ورسالة واتساب للدكتور مع كل حجز، وتأكيد وتذكير للمريض من واتساب العيادة لو مربوط، و«عيادتي» في لوحة التحكم بالحجوزات والدكاترة وإعدادات الحجز. ممكن يضيف دكاترة تانيين أو كروت خدمات (رسم قلب، إيكو، تحاليل) بأسعارها. الشهادات والأرقام والكلمة والمشوار بتتكتب من «تصميم الصفحة» ← «شكل الصفحة» ← «إعدادات القالب». العيادة التجريبية «عيادة د. هالة منصور» من «👁️ شوفه بمنتجات تجريبية». بيتختار من «تصميم الصفحة» ← «شكل الصفحة»، والإيجار نفسه.\n");
                // «رحلة» (trips, Umrah, concerts and events): open from the start; said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "rehla" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): للرحلات والعمرة والحفلات. كل رحلة منتج، ومواعيد السفر اختيار فيه اسمه «ميعاد السفر» (كل قيمة تاريخ زي 15 يناير 2027)، والغرفة أو الطفل أو نوع التذكرة اختيار تاني، وكل ميعاد مع كل غرفة بسعره وعدد أماكنه الفاضية من «المخزون» (لازم «تتبع المخزون» شغال). الزبون بيختار الميعاد وعدد الأفراد في كل غرفة ويشوف الإجمالي بنفس السعر اللي بيتسجل في الطلب، و«فاضل X أماكن» من الأماكن الحقيقية بس، والميعاد اللي خلص أو فات أو الحجز ليه قفل بيتقفل لوحده. أسماء المسافرين من «أسئلة للزبون»، وصور البطاقة أو الباسبور بتتبعت على الواتساب بعد التأكيد (مش بتترفع). فيه البرنامج يوم بيوم، السعر يشمل ومايشملش، مكان وميعاد التجمع، سياسة الإلغاء، عدّاد لحد السفر، «أقرب رحلات» بالشهر، و«عايز رحلة خاصة أو جروب؟» على الواتساب. المتجر التجريبي «على السكة للرحلات».\n");
                // «شفاء» (pharmacies and medical supplies, OTC only): open from the start; said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "shefa" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): للصيدليات ومحلات المستلزمات الطبية، والبيع أونلاين للحاجات اللي مش محتاجة روشتة بس (فيتامينات، عناية، أطفال، إسعافات، أجهزة قياس، كمامات وجوانتيات). «عندك روشتة؟» في الهيدر والرئيسية والسلة بيفتح واتساب الصيدلية: الزبون يبعت صورة الروشتة والصيدلي يراجعها ويرد بالسعر والمتاح؛ مفيش رفع روشتة ولا طلب أدوية روشتة من الموقع. «اسأل الصيدلي عن المنتج ده» في صفحة كل منتج بيفتح الواتساب برسالة فيها اسم المنتج. خانة «المادة الفعالة» بتظهر على الكارت والبحث بيلاقيها، ولو منتج خلص المتجر بيعرض «بديل متاح» بنفس المادة الفعالة. من «في العبوة كام؟» (أو حجم العبوة في الاختيار زي 30 كبسولة) القالب بيكتب سعر القرص أو الكبسولة، وفيه ترتيب «أرخص للوحدة». وفيه «محتاج إيه؟» بالنوع، و«ملاحظة الصيدلي»، والاستخدام والمكونات والتحذير، وسطر «اقرا النشرة واسأل الصيدلي أو دكتورك»، و«مفتوحين 24 ساعة» و«التوصيل خلال كام» لو التاجر شغّلهم. «الشنط الجاهزة» من عروض «بكدج» (زي شنطة إسعافات أو شنطة المولود) وأسعار الكميات من «كل ما تزود توفر»، والسلة بتحسبهم لوحدها. القالب مابيقولش أي كلام علاجي ولا جرعات. فيه متجر تجريبي «صيدلية الجيران» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
                // «نقاء» (cosmetics and skin care, and eco-friendly cleaning for the home): open from the start; said only while it stays open
                foreach (var k in ShopTemplates.Cards().Where(x => x.Id == "naqaa" && ShopTemplates.IsOpen(c, x.Id)))
                    t.Append("- قالب «").Append(k.Name[0]).Append("» في «متجري» (").Append(k.For).Append("): لمحلات الكوزمتكس والمكياج والعناية بالبشرة والشعر، ومنتجات وأدوات البيت الصديقة للبيئة (منظفات طبيعية وريفيل، فرش بامبو وخشب، صابون طبيعي، فوط بتتغسل، لفائف شمع العسل). عالمين «جمالك» و«بيتك نضيف وأخضر» كتابات في الرئيسية وفي القايمة وفلتر في المنتجات (التاجر يقدر يغيّر أساميهم). «بشرتك إيه؟» الزبون يختار نوع بشرته (جافة، دهنية، مختلطة، حساسة، عادية) والمتجر يرتّب المناسب ليها الأول، ويدوّر بالمشكلة (حبوب، جفاف، بهتان، بقع، شمس، مسام، هيشان الشعر). درجات المكياج اختيار اسمه «درجة اللون» بنقطة لون لكل درجة وصورة لكل درجة، و«محتار في الدرجة؟ اسألنا» على الواتساب. علامات «خالي من» (بارابين، سلفات، عطور صناعية، كحول، سيليكون، مش متجرّب على الحيوانات) والعلامات الخضرا (ليه ريفيل، بديل للبلاستيك، عبوة بتتدوّر، بيتستعمل كتير، بيتحلل، مكونات طبيعية، نباتي) بتظهر بس من اللي التاجر بيعلّم عليه. لو الحجم في الاختيار (زي «200 مل» و«ريفيل 500 مل») المتجر بيكتب السعر لكل 100 مل وفيه ترتيب «الأوفر للحجم»، والريفيل بيبان إنه ريفيل. «بيوفّر كام عبوة بلاستيك» رقم التاجر نفسه في المنتج، والسلة بتجمعه. الروتينات الجاهزة (غسول + تونر + مرطب، أو مطبخ من غير بلاستيك) من عروض «بكدج» بخطوات بأرقام، وأسعار الكميات من «كل ما تزود توفر»، والسلة بتحسبهم لوحدها. وفيه المكونات وطريقة الاستخدام خطوات و«نصيحة مننا» وسطر «جرّب على حتة صغيرة الأول» وشريط أخضر في الرئيسية. القالب مابيقولش أي وعود علاجية. فيه متجر تجريبي «ورد وريحان» يتفرّج عليه من «👁️ شوفه بمنتجات تجريبية». بيتختار من «متجري» ← «تصميم المتجر» ← «القالب والصفحة الرئيسية»، والإيجار نفسه.\n");
            }
            catch (Exception ex) { Log.Error(ex); }
            t.Append("- التجربة المجانية («المجانية»): ").Append(Days((int)live["trial_days"])).Append(" بكل المميزات ولحد ").Append(N(live["trial_messages"])).Append(" رسالة، مرة واحدة ومن غير كارت.\n");
            if (live["app_gift"] > 0)
                t.Append("- هدية أبلكيشن الموبايل: أي تاجر يدخل من أبلكيشن Sellybot على الموبايل (آيفون أو أندرويد) بياخد كود خصم ").Append(N(live["app_gift"])).Append(" ج.م خاص بيه، مرة واحدة على طلب أي باقة، حتى «الاقتصادية» اللي سعرها ثابت (هو الخصم الوحيد اللي بيتطبق عليها). الكود بيوصله على الواتساب من رقم Sellybot وبيظهر فوق في لوحة التحكم على الموقع، ويكتبه في «باقتي» على الموقع. جوه الأبلكيشن نفسه مفيش أسعار ولا دفع.\n");
            else t.Append("- هدية أبلكيشن الموبايل (كود الخصم) متوقفة دلوقتي: ماتوعدش حد بكود خصم من الأبلكيشن.\n");
            return new Part { FileName = Marker + "00-live-prices.md", Title = title, Content = t.ToString().Trim() };
        }
    }
}
