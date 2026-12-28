// «شوفه بمنتجات تجريبية»: Sellybot's own sample store at demo.<domain>, the same products in every template, so a merchant can
// see each look filled before typing anything of theirs. It's built from App_Data/shopdemo (demo.json + img/) by the same code the
// dashboard saves with, and built again whenever those files change (the hash in AppSettings ShopDemoHash).
// It's always shown as a preview (ShopFront.cs): no visit counted, nothing measured, never indexed, and no order or anything else a
// visitor sends is kept (ShopActions.Run lets only the cart's sum and the search through). ?t=<template> shows it in any template
// open to merchants (ShopTemplates.IsOpen), so a held one stays hidden here too.
// Its account (Stores slug "sellystore-demo") can't sign in, has no chat (status suspended) and counts as the platform's own (IsAdmin).
// A template made for one kind of shop can have a sample store of its own (meta "demo": "<kit>"): «سُفرة» shows a restaurant,
// demo-food.<domain> from App_Data/shopdemo-food (the user 2026-12-03, seeing cameras in the restaurant template: «هو دا قالب جديد
// للمطاعم؟!!»). ?t= of a template that lives in the other sample store goes there (Elsewhere, a 302), so every link that only knows
// demo.<domain>/?t=<id> (the dashboard, the app, sellystore.online, the bar on top) lands on the right one.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class ShopDemo
    {
        public const string Slug = "demo";                     // a name merchants can't take (Shops.Names)
        const int Version = 3;                                 // raise it when Build changes: the stores are built again on the next start

        // one sample store: its link, its account, its files and where its build is noted. Key = the meta "demo" of the templates it's for
        sealed class Kit { public string Key, Slug, StoreSlug, Email, Dir, HashKey; public int Known = -1; }   // Known: -1 = not looked up, 0 = none
        static readonly Kit[] Kits =
        {
            new Kit { Key = "", Slug = Slug, StoreSlug = "sellystore-demo", Email = "shopdemo@sellybot.online", Dir = "shopdemo", HashKey = "ShopDemoHash" },
            new Kit { Key = "food", Slug = "demo-food", StoreSlug = "sellystore-demo-food", Email = "shopdemo-food@sellybot.online", Dir = "shopdemo-food", HashKey = "ShopDemoHashFood" },
            // «غيط الخير»: farm supplies for «محصول» (pictures drawn by D:/sellystore-work/agri-demo/make-img.mjs)
            new Kit { Key = "agri", Slug = "demo-agri", StoreSlug = "sellystore-demo-agri", Email = "shopdemo-agri@sellybot.online", Dir = "shopdemo-agri", HashKey = "ShopDemoHashAgri" },
            // «لمّة»: a café-restaurant, food and drinks, for «قعدة» (CC0 / public-domain photos, D:/sellystore-work/qaada-demo)
            new Kit { Key = "cafe", Slug = "demo-cafe", StoreSlug = "sellystore-demo-cafe", Email = "shopdemo-cafe@sellybot.online", Dir = "shopdemo-cafe", HashKey = "ShopDemoHashCafe" },
            // «دلّوع»: a pet shop (cats, dogs, birds, fish) for «ونيس» (CC0 / public-domain photos, D:/sellystore-work/pets-demo)
            new Kit { Key = "pets", Slug = "demo-pets", StoreSlug = "sellystore-demo-pets", Email = "shopdemo-pets@sellybot.online", Dir = "shopdemo-pets", HashKey = "ShopDemoHashPets" },
            // «خزانة نور»: clothes, shoes, bags and accessories for «دولاب» (CC0 photos from Wikimedia Commons, D:/sellystore-work/dolab-demo)
            new Kit { Key = "fashion", Slug = "demo-fashion", StoreSlug = "sellystore-demo-fashion", Email = "shopdemo-fashion@sellybot.online", Dir = "shopdemo-fashion", HashKey = "ShopDemoHashFashion" },
            // «أكاديمية لسان»: language courses (and Excel, design) for «حصّة» (CC0 photos from Wikimedia Commons, D:/sellystore-work/hessa-demo)
            new Kit { Key = "courses", Slug = "demo-courses", StoreSlug = "sellystore-demo-courses", Email = "shopdemo-courses@sellybot.online", Dir = "shopdemo-courses", HashKey = "ShopDemoHashCourses" },
            // «إيد وخيط»: crochet, candles, resin, embroidery and sewing for «غُرزة» (CC0 photos from Wikimedia Commons, D:/sellystore-work/ghorza-demo)
            new Kit { Key = "handmade", Slug = "demo-handmade", StoreSlug = "sellystore-demo-handmade", Email = "shopdemo-handmade@sellybot.online", Dir = "shopdemo-handmade", HashKey = "ShopDemoHashHandmade" },
            // «ركن الأناقة»: sunglasses, watches, belts, bags and wallets for «لمسة» (CC0 photos from Wikimedia Commons, D:/sellystore-work/lamsa-demo)
            new Kit { Key = "accessories", Slug = "demo-accessories", StoreSlug = "sellystore-demo-accessories", Email = "shopdemo-accessories@sellybot.online", Dir = "shopdemo-accessories", HashKey = "ShopDemoHashAccessories" },
            // «مخازن الوادي»: wholesale packaging, disposables, dry goods, nuts and cleaning for «مخزن» (CC0 photos from Wikimedia Commons, D:/sellystore-work/makhzan-demo)
            new Kit { Key = "wholesale", Slug = "demo-wholesale", StoreSlug = "sellystore-demo-wholesale", Email = "shopdemo-wholesale@sellybot.online", Dir = "shopdemo-wholesale", HashKey = "ShopDemoHashWholesale" },
            // «نقطة حبر»: print on demand (tees, mugs, cards and invitations, photo gifts, totes) for «طبعة» (CC0 photos from Wikimedia Commons, D:/sellystore-work/tabaa-demo)
            new Kit { Key = "print", Slug = "demo-print", StoreSlug = "sellystore-demo-print", Email = "shopdemo-print@sellybot.online", Dir = "shopdemo-print", HashKey = "ShopDemoHashPrint" },
            // «فورمة»: supplements (powders, bars, vitamins) and gym gear (dumbbells, kettlebells, bands, mats) for «لياقة» (CC0 photos from Wikimedia Commons, D:/sellystore-work/leyaqa-demo)
            new Kit { Key = "fitness", Slug = "demo-fitness", StoreSlug = "sellystore-demo-fitness", Email = "shopdemo-fitness@sellybot.online", Dir = "shopdemo-fitness", HashKey = "ShopDemoHashFitness" },
            // «دهب ستّي»: gold and silver by the gram (rings, chains, bangles, earrings) and a few accessories for «عيار»; "gold" = the gram prices that price it (CC0/PD photos from Wikimedia Commons, C:/sellystore-work/eyar-demo)
            new Kit { Key = "gold", Slug = "demo-gold", StoreSlug = "sellystore-demo-gold", Email = "shopdemo-gold@sellybot.online", Dir = "shopdemo-gold", HashKey = "ShopDemoHashGold" },
            // «عيادات رعاية»: a clinic with four specialties and five doctors (by time, by turn, by request) for «العيادة»; drawn pictures (D:/sellystore-work/clinic-demo/make.mjs)
            new Kit { Key = "booking", Slug = "demo-booking", StoreSlug = "sellystore-demo-booking", Email = "shopdemo-booking@sellybot.online", Dir = "shopdemo-booking", HashKey = "ShopDemoHashBooking" },
            // «عيادة د. هالة منصور»: one cardiologist's own practice (by time) and a heart-tests service card (by turn) for «حكيم»; drawn pictures (C:/sellystore-work/hakeem-demo/make.mjs)
            new Kit { Key = "doctor", Slug = "demo-doctor", StoreSlug = "sellystore-demo-doctor", Email = "shopdemo-doctor@sellybot.online", Dir = "shopdemo-doctor", HashKey = "ShopDemoHashDoctor" },
            // «طرقعة»: a fast-food cart (burger, sandwiches, fried chicken, crepe, koshary, pizza) for «ع الماشي»; dishes linked to what completes
            // them ("go") and offers with what's in them (CC0 photos from Wikimedia Commons, C:/sellystore-work/mashy-demo)
            new Kit { Key = "fast", Slug = "demo-fast", StoreSlug = "sellystore-demo-fast", Email = "shopdemo-fast@sellybot.online", Dir = "shopdemo-fast", HashKey = "ShopDemoHashFast" },
            // «على السكة»: a trips agency (Red Sea, the Nile, the desert, an Umrah package, a concert, Istanbul) for «رحلة»: each departure date
            // × room is a variant with its own price and seats left; the dates move with time ({d+N}, Roll) (CC0/PD photos, C:/sellystore-work/rehla-demo)
            new Kit { Key = "trips", Slug = "demo-trips", StoreSlug = "sellystore-demo-trips", Email = "shopdemo-trips@sellybot.online", Dir = "shopdemo-trips", HashKey = "ShopDemoHashTrips" },
            // «صيدلية الجيران»: a neighbourhood pharmacy for «شفاء»: OTC only (vitamins, skin, baby, first aid, devices, masks and gloves), no
            // prescription medicine; one item sold out with a same-ingredient alternative (CC0 photos + our own drawings, C:/sellystore-work/shefa-demo)
            new Kit { Key = "pharmacy", Slug = "demo-pharmacy", StoreSlug = "sellystore-demo-pharmacy", Email = "shopdemo-pharmacy@sellybot.online", Dir = "shopdemo-pharmacy", HashKey = "ShopDemoHashPharmacy" },
            // «ورد وريحان»: a cosmetics, care and eco-home shop for «نقاء»: skin care, make-up in shades (a picture per shade), hair and body, natural
            // cleaners with refills, plastic-free kitchen tools; one item sold out (our own drawings of plain unlabelled things, C:/sellystore-work/naqaa-demo)
            new Kit { Key = "eco-beauty", Slug = "demo-beauty", StoreSlug = "sellystore-demo-beauty", Email = "shopdemo-beauty@sellybot.online", Dir = "shopdemo-eco-beauty", HashKey = "ShopDemoHashEcoBeauty" },
            // «سَنَد للرعاية المنزلية»: home nursing and care (injections and drips, wounds, elderly care, physiotherapy at home, a nurse's shift) for
            // «سَنَد»: service cards with their services and prices, nurse profiles, time/turn/request bookings; drawn pictures (C:/sellystore-work/sanad-demo)
            new Kit { Key = "nursing", Slug = "demo-nursing", StoreSlug = "sellystore-demo-nursing", Email = "shopdemo-nursing@sellybot.online", Dir = "shopdemo-nursing", HashKey = "ShopDemoHashNursing" },
            // «الترابيزة الكبيرة»: grills by the kilo, trays and feast sets for «عزومة» (CC0 / public-domain photos, C:/sellystore-work/ezooma-demo)
            new Kit { Key = "feast", Slug = "demo-feast", StoreSlug = "sellystore-demo-feast", Email = "shopdemo-feast@sellybot.online", Dir = "shopdemo-feast", HashKey = "ShopDemoHashFeast" },
            // a brunch, coffee and dessert place for «لقطة», one dish per screen: the photos are the template (CC0 / public-domain
            // photos from Wikimedia Commons, C:/sellystore-work/laqta-demo)
            new Kit { Key = "shots", Slug = "demo-shots", StoreSlug = "sellystore-demo-shots", Email = "shopdemo-shots@sellybot.online", Dir = "shopdemo-shots", HashKey = "ShopDemoHashShots" },
            // «مونة البلد»: honey, ghee and butter, farm cheese, oils and a few pantry jars for «خالص»: weights as choices with their own
            // prices, the owner's badges and origins, saving boxes («بكدج») and a quantity offer (CC0 photos from Wikimedia Commons, C:/sellystore-work/khalis-demo)
            new Kit { Key = "pantry", Slug = "demo-pantry", StoreSlug = "sellystore-demo-pantry", Email = "shopdemo-pantry@sellybot.online", Dir = "shopdemo-pantry", HashKey = "ShopDemoHashPantry" },
            // a linen, cotton and wool clothes shop for «كتّان»: sizes and colours with a picture per colour, the fabric and the cut on each
            // piece, top + trousers/skirt sets as «بكدج» offers, pictures for the steps and the story (CC0 photos from Wikimedia Commons and The Met, C:/sellystore-work/kettan-demo)
            new Kit { Key = "linen", Slug = "demo-linen", StoreSlug = "sellystore-demo-linen", Email = "shopdemo-linen@sellybot.online", Dir = "shopdemo-linen", HashKey = "ShopDemoHashLinen" },
            // «زان وجريد»: solid-wood furniture, rattan and palm-rib pieces, lamps and pottery for «خشب»: the size in cm, the woods, made to
            // order in X days and assembly on each piece, a cover picture for each room (CC0 photos from Wikimedia Commons, C:/sellystore-work/khashab-demo)
            new Kit { Key = "wood", Slug = "demo-wood", StoreSlug = "sellystore-demo-wood", Email = "shopdemo-wood@sellybot.online", Dir = "shopdemo-wood", HashKey = "ShopDemoHashWood" },
            // «السندرة»: vintage and second-hand clothes for «أرشيف»: one of each piece with its number, year, condition, flaws as written
            // and measurements in cm, a jumper in three sizes, a two-piece «بكدج» (CC0 / public-domain photos from Wikimedia Commons, C:/sellystore-work/arsheef-demo)
            new Kit { Key = "vintage", Slug = "demo-vintage", StoreSlug = "sellystore-demo-vintage", Email = "shopdemo-vintage@sellybot.online", Dir = "shopdemo-vintage", HashKey = "ShopDemoHashVintage" },
            // «مخمل ونحاس»: classic furniture, mirrors, chandeliers and decor for «فخامة»: size in cm, material, finish, made to order and
            // assembly on each piece, an armchair in three velvets, an entrance «بكدج» (CC0 photos from The Met and Wikimedia Commons, C:/sellystore-work/fakhama-demo)
            new Kit { Key = "luxe", Slug = "demo-luxe", StoreSlug = "sellystore-demo-luxe", Email = "shopdemo-luxe@sellybot.online", Dir = "shopdemo-luxe", HashKey = "ShopDemoHashLuxe" },
            // «ليلة هادية»: homewear, pyjamas, galabiyas, robes, hoodies and socks for «غيمة»: fabric, feel, part of a set, fit and care on each
            // piece, a hoodie in three colours and a galabiya in two, two top-and-bottom «بكدج», socks by three (CC0 photos from Wikimedia Commons, The Met and PxHere, C:/sellystore-work/ghayma-demo)
            new Kit { Key = "lounge", Slug = "demo-lounge", StoreSlug = "sellystore-demo-lounge", Email = "shopdemo-lounge@sellybot.online", Dir = "shopdemo-lounge", HashKey = "ShopDemoHashLounge" },
            // «خط البداية»: modest sportswear for «حركة»: track jackets and joggers, hoodies, windbreakers, shoes, gym bags, bottles, mats and
            // dumbbells, with activity, what the fabric does and coverage on each piece, the look's dots on its own photo, two top-and-bottom
            // «بكدج» and two gear sets (CC0 photos from Wikimedia Commons and PxHere, C:/sellystore-work/haraka-demo)
            new Kit { Key = "active", Slug = "demo-active", StoreSlug = "sellystore-demo-active", Email = "shopdemo-active@sellybot.online", Dir = "shopdemo-active", HashKey = "ShopDemoHashActive" },
            // «وكالة الخير»: a scrap and used-goods buyer for «وكالة»: copper, brass, aluminium, iron, stainless, cardboard, plastic, cables,
            // batteries, old ACs, fridges, phones and furniture, by the kilo, the ton or the piece, with a top price or «السعر بعد المعاينة»
            // (CC0 / public-domain photos from Wikimedia Commons, C:/sellystore-work/wekala-demo)
            new Kit { Key = "scrap", Slug = "demo-scrap", StoreSlug = "sellystore-demo-scrap", Email = "shopdemo-scrap@sellybot.online", Dir = "shopdemo-scrap", HashKey = "ShopDemoHashScrap" },
        };
        public static readonly string[] Slugs = Kits.Select(k => k.Slug).ToArray();   // Shops.BadSlug keeps them from merchants

        // started with the site, away from the first request (the pictures may go to R2). A deploy starts a second copy of the site
        // and then stops the first: whichever copy is left keeps trying every 30 seconds until the stores are built (Sync says so).
        public static void Start()
        {
            try
            {
                HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    var left = Kits.ToList();
                    for (int i = 0; i < 40 && left.Count > 0 && !ct.IsCancellationRequested; i++)
                    {
                        foreach (var k in left.ToArray())
                            try { using (var c = Db.Open()) if (Sync(c, k, HostingEnvironment.MapPath("~/App_Data/" + k.Dir))) left.Remove(k); } catch (Exception ex) { Log.Error(ex); }
                        if (left.Count == 0) return;
                        try { await Task.Delay(TimeSpan.FromSeconds(30), ct); } catch (TaskCanceledException) { return; }
                    }
                });
            }
            catch (Exception ex) { Log.Error(ex); }   // never stop the site over this
        }

        static int IdOf(SqlConnection c, Kit k)
        {
            if (k.Known >= 0) return k.Known;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 s.Id FROM dbo.Stores s JOIN dbo.Shops sh ON sh.StoreId=s.Id WHERE s.Slug=@s AND s.OwnerEmail=@e AND sh.Slug=@d", "@s", k.StoreSlug, "@e", k.Email, "@d", k.Slug))
            { var v = cmd.ExecuteScalar(); k.Known = v == null ? 0 : (int)v; }
            return k.Known;
        }
        /// the Sellybot account of a sample store, by its slug (the admin's lists keep them apart from the merchants, the user 2026-12-17)
        public static bool IsAccount(string storeSlug) { return Kits.Any(k => string.Equals(k.StoreSlug, storeSlug, StringComparison.OrdinalIgnoreCase)); }
        public static int Id(SqlConnection c) { return IdOf(c, Kits[0]); }
        public static bool Is(SqlConnection c, Shop sh) { return sh != null && Kits.Any(k => sh.Slug == k.Slug && sh.StoreId == IdOf(c, k)); }

        // where the dashboard shows it; null until it's built
        public static string Url(SqlConnection c) { return Id(c) > 0 ? Shops.Address(Slug) : null; }

        // the sample store a template is shown in: its own kit (meta "demo") once that one is built, else the general one
        static Kit KitFor(SqlConnection c, string template)
        {
            var card = ShopTemplates.Cards().FirstOrDefault(x => x.Id == template);
            var k = card == null || string.IsNullOrEmpty(card.Demo) ? null : Kits.FirstOrDefault(x => x.Key == card.Demo);
            return k != null && IdOf(c, k) > 0 ? k : Kits[0];
        }
        static string Asked(SqlConnection c, string query)
        {
            var m = Regex.Match(query ?? "", "[?&]t=([a-z]{3,16})(&|$)");
            return m.Success && ShopTemplates.IsOpen(c, m.Groups[1].Value) ? m.Groups[1].Value : null;
        }

        // a page of a sample store that belongs in the other one: where to send it (a 302), or null. ?t= of a template of the other kit
        // goes to that kit's front page; a kit of its own whose templates are all held sends its visitors to the general one.
        public static string Elsewhere(SqlConnection c, Shop sh, string query)
        {
            var here = Kits.FirstOrDefault(k => k.Slug == sh.Slug); if (here == null) return null;
            var t = Asked(c, query);
            if (t == null) return here == Kits[0] || ShopTemplates.Cards().Any(x => x.Demo == here.Key && ShopTemplates.IsOpen(c, x.Id)) ? null : Shops.Address(Kits[0].Slug) + "/";
            var want = KitFor(c, t);
            return want == here ? null : Shops.Address(want.Slug) + "/?t=" + t;
        }

        // the look a visit gets: its own, in the template the address asks for (?t=), when merchants may pick that one
        public static Dictionary<string, object> Look(SqlConnection c, Dictionary<string, object> look, string query)
        {
            var t = Asked(c, query);
            if (t != null) look["template"] = t;
            return look;
        }
        // the templates the bar on top offers: [id, name] in the order merchants see them
        public static object[] Templates(SqlConnection c)
        {
            var open = new HashSet<string>(ShopTemplates.List(c));
            return ShopTemplates.Cards().Where(x => open.Contains(x.Id)).Select(x => (object)new[] { x.Id, x.Name[0], x.Name[1] }).ToArray();
        }

        // A build that stopped halfway (a deploy ends the old copy of the site) left a store with only some of the products and its
        // page never published; its files' hash was already noted from an earlier build, so it was never made again (live «دكّانة»
        // until 2026-12-03: 12 of 25 products, the plain new-store look). Build sets the page to draft first and publishes it last, so
        // a published page = the last build finished.
        static bool Finished(SqlConnection c, Kit k)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Shops WHERE StoreId=@s AND Status='live' AND Live IS NOT NULL", "@s", IdOf(c, k)))
                return (int)cmd.ExecuteScalar() > 0;
        }

        // the published page is in the kit's own template. A build that ran before the site knew the template (a deploy's first start
        // can come a moment before the new template's files: live «صالون ياسمينة» 2026-12-10 came out in «سيللي 1» with «ميعاد»'s
        // choices) is made again on a start that knows it. A template the site still doesn't know: nothing to do yet.
        static bool InTemplate(SqlConnection c, Kit k, string raw)
        {
            var want = ShopJson.Str(ShopJson.At(ShopJson.Obj(raw), "template"), 16);
            if (want.Length == 0 || !ShopLook.Templates.Contains(want)) return true;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Live FROM dbo.Shops WHERE StoreId=@s", "@s", IdOf(c, k)))
            {
                var live = cmd.ExecuteScalar() as string;
                return !string.IsNullOrEmpty(live) && ShopJson.Str(ShopJson.At(ShopJson.Obj(live), "template"), 16) == want;
            }
        }

        // dates that move with time («رحلة»'s departures): {d+N} = N days after the start of this fortnight in Arabic («15 يناير 2027»),
        // {e+N} the same in English («15 Jan 2027»). The fortnight is counted from 2026-01-01, so the dates (and the file's hash) stay the
        // same for 14 days and then move on: the next start of the site builds the kit again with dates still ahead. A file without them
        // is returned as it was (its hash doesn't change).
        static readonly string[] MonAr = { "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر" };
        public static string Roll(string raw, DateTime now)
        {
            if (raw.IndexOf("{d+", StringComparison.Ordinal) < 0 && raw.IndexOf("{e+", StringComparison.Ordinal) < 0) return raw;
            var y0 = new DateTime(2026, 1, 1); var at = y0.AddDays(Math.Floor((now.Date - y0).TotalDays / 14) * 14);
            return Regex.Replace(raw, @"\{([de])\+(\d{1,3})\}", m => { var d = at.AddDays(int.Parse(m.Groups[2].Value)); return m.Groups[1].Value == "d" ? d.Day + " " + MonAr[d.Month - 1] + " " + d.Year : d.ToString("d MMM yyyy", CultureInfo.InvariantCulture); });
        }

        // true = the store is as the files say (or can't be made: logged); false = another copy is building it now, try again later
        static bool Sync(SqlConnection c, Kit k, string dir)
        {
            if (!Shops.Ready || string.IsNullOrEmpty(dir) || !File.Exists(Path.Combine(dir, "demo.json"))) return true;
            string raw = Roll(File.ReadAllText(Path.Combine(dir, "demo.json"), Encoding.UTF8).TrimStart('﻿'), DateTime.UtcNow);
            // a kit whose template's files aren't on the site yet (a deploy can start the new program before the new pages are copied):
            // wait and try again on the next round, never build it in another template
            var tw = ShopJson.Str(ShopJson.At(ShopJson.Obj(raw), "template"), 16);
            if (!string.IsNullOrEmpty(tw) && !ShopLook.Templates.Contains(tw)) return false;
            var pics = Directory.Exists(Path.Combine(dir, "img")) ? Directory.GetFiles(Path.Combine(dir, "img"), "*.jpg").OrderBy(x => x, StringComparer.Ordinal).ToList() : new List<string>();
            string hash;
            using (var sha = SHA256.Create())
            {
                var all = new StringBuilder("v" + Version + "|" + raw);
                foreach (var f in pics) all.Append('\0').Append(Path.GetFileName(f)).Append('\0').Append(new FileInfo(f).Length);
                hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(all.ToString()))).Replace("-", "").ToLowerInvariant();
            }
            if (Billing.Get(c, k.HashKey) == hash && IdOf(c, k) > 0 && Finished(c, k) && InTemplate(c, k, raw)) return true;   // nothing changed

            // one copy at a time (the two copies of the site overlap for a moment after a deploy); the other one just leaves it
            string lk = "shopdemo" + k.Key;
            using (var cmd = Db.Cmd(c, "DECLARE @r INT; EXEC @r = sp_getapplock @Resource=@lk, @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=0; SELECT @r", "@lk", lk)) if ((int)cmd.ExecuteScalar() < 0) return false;
            try
            {
                k.Known = -1;
                if (Billing.Get(c, k.HashKey) == hash && IdOf(c, k) > 0 && Finished(c, k) && InTemplate(c, k, raw)) return true;
                Build(c, k, ShopJson.Obj(raw), Path.Combine(dir, "img"));
                Billing.Set(c, k.HashKey, hash);
                return true;
            }
            finally
            {
                k.Known = -1;
                using (var cmd = Db.Cmd(c, "EXEC sp_releaseapplock @Resource=@lk, @LockOwner='Session'", "@lk", lk)) cmd.ExecuteNonQuery();
            }
        }

        static void Build(SqlConnection c, Kit kit, Dictionary<string, object> j, string imgDir)
        {
            var name = ShopJson.List(ShopJson.At(j, "name")); string ar = ShopJson.Str(name.Count > 0 ? name[0] : "", 80), en = ShopJson.Str(name.Count > 1 ? name[1] : "", 80);

            // the account: made once, never one a person owns
            int id = 0; string owner = null;
            using (var cmd = Db.Cmd(c, "SELECT Id, OwnerEmail FROM dbo.Stores WHERE Slug=@s", "@s", kit.StoreSlug)) using (var r = cmd.ExecuteReader()) if (r.Read()) { id = (int)r["Id"]; owner = r["OwnerEmail"] as string; }
            if (id != 0 && !string.Equals(owner, kit.Email, StringComparison.OrdinalIgnoreCase)) { Log.Error(new InvalidOperationException("shopdemo: the name " + kit.StoreSlug + " belongs to an account")); return; }
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.Shops WHERE Slug=@d AND StoreId<>@i", "@d", kit.Slug, "@i", id)) if ((int)cmd.ExecuteScalar() > 0) { Log.Error(new InvalidOperationException("shopdemo: a store already has the link " + kit.Slug)); return; }
            if (id == 0)
            {
                byte[] rnd = new byte[32]; using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(rnd);
                using (var cmd = Db.Cmd(c, "INSERT INTO dbo.Stores (Slug, Name, OwnerEmail, PasswordHash, IsAdmin, MonthlyTokenLimit, Welcome, BotName) OUTPUT INSERTED.Id VALUES (@s, @n, @e, @h, 1, 0, NULL, '')",
                    "@s", kit.StoreSlug, "@n", ar, "@e", kit.Email, "@h", Web.HashPassword(Convert.ToBase64String(rnd)))) id = (int)cmd.ExecuteScalar();
            }
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET Name=@n, Status='suspended', IsAdmin=1 WHERE Id=@i", "@n", ar, "@i", id)) cmd.ExecuteNonQuery();
            var s = Db.StoreById(c, id);
            var sh = Shops.Create(c, s); if (sh == null) return;
            var biz = ShopJson.Str(ShopJson.At(j, "biz"), 20); if (!ShopLook.Bizzes.Contains(biz)) biz = "general";
            // draft until it's all in (Finished): a build cut short is made again on the next start
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Shops SET Slug=@d, Name=@n, NameEn=@ne, Biz=@b, Status='draft' WHERE StoreId=@i", "@d", kit.Slug, "@n", ar, "@ne", en.Length > 0 ? (object)en : DBNull.Value, "@b", biz, "@i", id)) cmd.ExecuteNonQuery();

            // what an older copy put in goes first: products, sections and their pictures
            var old = new List<string>(); using (var cmd = Db.Cmd(c, "SELECT Path FROM dbo.ShopImages WHERE StoreId=@s", "@s", id)) using (var r = cmd.ExecuteReader()) while (r.Read()) old.Add((string)r[0]);
            ShopImages.Delete(c, id, old);
            using (var cmd = Db.Cmd(c, @"DELETE FROM dbo.ShopProductCategories WHERE StoreId=@s; DELETE FROM dbo.ShopStock WHERE StoreId=@s; DELETE FROM dbo.ShopVariants WHERE StoreId=@s;
                DELETE FROM dbo.ShopProducts WHERE StoreId=@s; DELETE FROM dbo.ShopCategories WHERE StoreId=@s; DELETE FROM dbo.ShopRedirects WHERE StoreId=@s", "@s", id)) cmd.ExecuteNonQuery();
            Shops.Bump(c, id);

            // the pictures, each its own upload as a merchant's is (big + small): a picture belongs to one product, section or slide
            Func<string, string> pic = k =>
            {
                if (string.IsNullOrEmpty(k)) return "";
                string big = Path.Combine(imgDir, k + ".jpg"), small = Path.Combine(imgDir, k + ".s.jpg"); if (!File.Exists(big)) return "";
                int w = 800, h = 800; Size(big, ref w, ref h);
                var x = ShopImages.Save(c, id, null, Convert.ToBase64String(File.ReadAllBytes(big)), File.Exists(small) ? Convert.ToBase64String(File.ReadAllBytes(small)) : null, w, h, "");
                return (string)x["path"];
            };

            var cats = new Dictionary<string, int>();
            foreach (var k in ShopJson.List(ShopJson.At(j, "cats")).OfType<Dictionary<string, object>>())
            {
                var n = ShopJson.List(ShopJson.At(k, "n")); var d = ShopJson.List(ShopJson.At(k, "d"));
                sh = Shops.ByStore(c, id);
                cats[ShopJson.Str(ShopJson.At(k, "k"), 20)] = ShopOwner.SaveCatFrom(c, sh, new Dictionary<string, object> { { "name", Pick(n, 0) }, { "nameEn", Pick(n, 1) }, { "descr", Pick(d, 0) }, { "descrEn", Pick(d, 1) }, { "slug", ShopJson.Str(ShopJson.At(k, "k"), 20) }, { "image", pic(ShopJson.Str(ShopJson.At(k, "im"), 40)) }, { "cover", pic(ShopJson.Str(ShopJson.At(k, "cv"), 40)) }, { "inMenu", true }, { "inHome", true } });
            }

            // a buying template («وكالة»): a price of 0 («السعر بعد المعاينة») is let in only while the draft is that template, so it says so first
            var buyTpl = ShopJson.Str(ShopJson.At(j, "template"), 16);
            if (ShopTemplates.IsBuy(buyTpl)) { var d0 = Shops.ByStore(c, id).Look(true); d0["template"] = buyTpl; using (var cmd = Db.Cmd(c, "UPDATE dbo.Shops SET Draft=@l WHERE StoreId=@s", "@l", ShopJson.Write(d0), "@s", id)) cmd.ExecuteNonQuery(); Shops.Bump(c, id); }
            sh = Shops.ByStore(c, id); var now = DateTime.UtcNow;
            var bySlug = new Dictionary<string, int>();   // the products by their "s", for the kit's bundles («packs»)
            var hours = new List<KeyValuePair<int, Dictionary<string, object>>>();   // a sample clinic: each doctor's "sched"
            foreach (var p in ShopJson.List(ShopJson.At(j, "products")).OfType<Dictionary<string, object>>())
            {
                var n = ShopJson.List(ShopJson.At(p, "n")); var d = ShopJson.List(ShopJson.At(p, "d")); int cat; cats.TryGetValue(ShopJson.Str(ShopJson.At(p, "c"), 20), out cat);
                decimal price = ShopJson.Dec(ShopJson.At(p, "pr")); object stockV = ShopJson.At(p, "stock"); bool track = stockV != null; int stock = ShopJson.Int(stockV);
                // "vx": rows [value index of each option…, price, stock] for a variant of its own (a departure date × a room with its price
                // and its seats left); a kit without "vx" is built as before
                var vx = ShopJson.List(ShopJson.At(p, "vx")).Select(r => ShopJson.List(r)).ToList();
                var opts = ShopJson.List(ShopJson.At(p, "o")).OfType<Dictionary<string, object>>().ToList(); var vp = ShopJson.List(ShopJson.At(p, "vp"));
                var images = ShopJson.List(ShopJson.At(p, "im")).Select(k => pic(ShopJson.Str(k, 40))).Where(x => x.Length > 0).ToList();
                // a colour's own picture (ci: for each value of the colour option, in order, the index of its picture in im), as «صور الألوان» sets it
                var ci = ShopJson.List(ShopJson.At(p, "ci")); int colorAt = opts.FindIndex(o => Regex.IsMatch(string.Join(" ", ShopJson.List(ShopJson.At(o, "n")).Select(x => ShopJson.Str(x, 30))), "لون|ألوان|colou?r", RegexOptions.IgnoreCase));
                // "cio": another option whose values each have their own picture (a flavour), "vpo": the option whose values set the price (a pack size) when there are several; none = as before
                if (ShopJson.At(p, "cio") != null) { int k = ShopJson.Int(ShopJson.At(p, "cio")); colorAt = k >= 0 && k < opts.Count ? k : -1; }
                int vpo = ShopJson.At(p, "vpo") != null ? ShopJson.Int(ShopJson.At(p, "vpo")) : opts.Count == 1 ? 0 : -1; if (vpo >= opts.Count) vpo = -1;
                var outs = ShopJson.List(ShopJson.At(p, "out")).Select(x => ShopJson.Str(x, 40)).Where(x => x.Length > 0).ToList();
                var colors = colorAt < 0 ? new List<string>() : ShopJson.List(ShopJson.At(opts[colorAt], "v")).Select(v => ShopJson.Str(ShopJson.List(v).FirstOrDefault(), 40)).ToList();
                // every mix of the options, each first value at the price (a second weight or size may cost more: vp)
                var combos = new List<List<string>> { new List<string>() };
                foreach (var o in opts) combos = combos.SelectMany(cmb => ShopJson.List(ShopJson.At(o, "v")).Select(v => cmb.Concat(new[] { ShopJson.Str(ShopJson.List(v).FirstOrDefault(), 40) }).ToList())).ToList();
                var vars = opts.Count == 0 ? new List<object>() : combos.Select(cmb =>
                {
                    int at = vpo >= 0 ? ShopJson.List(ShopJson.At(opts[vpo], "v")).Select(v => ShopJson.Str(ShopJson.List(v).FirstOrDefault(), 40)).ToList().IndexOf(cmb[vpo]) : -1;
                    var v2 = new Dictionary<string, object> { { "o", cmb.ToArray() }, { "stock", track ? stock : 0 }, { "active", true } };
                    if (at >= 0 && at < vp.Count) v2["price"] = ShopJson.Dec(vp[at]);
                    int c0 = colorAt < 0 ? -1 : colors.IndexOf(cmb[colorAt]), pi = c0 >= 0 && c0 < ci.Count ? ShopJson.Int(ci[c0]) : -1;
                    if (pi >= 0 && pi < images.Count) v2["image"] = images[pi];
                    if (outs.Count > 0 && cmb.Any(outs.Contains)) v2["stock"] = 0;   // "out": values sold out in every mix («كتّان»'s shirt in XL)
                    if (vx.Count > 0)
                    {
                        var idx = cmb.Select((x, oi) => ShopJson.List(ShopJson.At(opts[oi], "v")).Select(v => ShopJson.Str(ShopJson.List(v).FirstOrDefault(), 40)).ToList().IndexOf(x)).ToList();
                        var row = vx.FirstOrDefault(r => r.Count == idx.Count + 2 && idx.Select((x, oi) => ShopJson.Int(r[oi]) == x).All(b0 => b0));
                        if (row != null) { v2["price"] = ShopJson.Dec(row[idx.Count]); v2["stock"] = ShopJson.Int(row[idx.Count + 1]); }
                        else v2["active"] = false;   // a date × room the kit doesn't list isn't offered
                    }
                    return (object)v2;
                }).ToList();
                var b = new Dictionary<string, object>
                {
                    { "name", Pick(n, 0) }, { "nameEn", Pick(n, 1) }, { "descr", Pick(d, 0) }, { "descrEn", Pick(d, 1) }, { "slug", ShopJson.Str(ShopJson.At(p, "s"), 80) },
                    { "price", price }, { "old", ShopJson.Dec(ShopJson.At(p, "old")) }, { "unit", ShopJson.Str(ShopJson.At(p, "unit"), 20) }, { "feat", ShopJson.Bool(ShopJson.At(p, "feat")) },
                    { "track", track }, { "stock", stock }, { "out", "show" }, { "cats", cat > 0 ? new object[] { cat } : new object[0] }, { "main", cat },
                    { "options", opts.Select(o => (object)new Dictionary<string, object> { { "n", ShopJson.At(o, "n") }, { "v", ShopJson.At(o, "v") } }).ToArray() }, { "vars", vars.ToArray() },
                    { "specs", ShopJson.At(p, "sp") ?? new object[0] }, { "extra", ShopJson.Sub(p, "x") },   // the template's own fields (meta extras: «سُفرة»'s short line, spicy, for how many)
                    { "brand", ShopJson.Str(ShopJson.At(p, "br"), 60) }, { "tags", ShopJson.Str(ShopJson.At(p, "tg"), 300) },
                    { "images", images.Cast<object>().ToArray() }
                };
                if (ShopJson.Sub(p, "sg").Count > 0) b["guide"] = ShopJson.Sub(p, "sg");   // a size guide («دليل المقاسات»)
                if (ShopJson.List(ShopJson.At(p, "ask")).Count > 0) b["ask"] = ShopJson.At(p, "ask");   // questions to the customer (a letter or name on the piece); none = as before
                if (ShopJson.At(p, "mn") != null) b["min"] = ShopJson.Int(ShopJson.At(p, "mn"));   // the least a customer orders of it (wholesale); none = 1 as before
                if (ShopJson.At(p, "mx") != null) b["max"] = ShopJson.Int(ShopJson.At(p, "mx"));
                int pid = ShopOwner.SaveProductFrom(c, sh, b, null);
                bySlug[ShopJson.Str(ShopJson.At(p, "s"), 80)] = pid;
                if (ShopJson.Sub(p, "sched").Count > 0) hours.Add(new KeyValuePair<int, Dictionary<string, object>>(pid, ShopJson.Sub(p, "sched")));
                // how it looks after a while of selling: when it came in (the «جديد» ones are the recent) and how many went
                using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopProducts SET Sold=@n, CreatedAt=@t, UpdatedAt=@t WHERE StoreId=@s AND Id=@i", "@n", Math.Max(0, ShopJson.Int(ShopJson.At(p, "sd"))), "@t", now.AddDays(-Math.Max(0, ShopJson.Int(ShopJson.At(p, "age")))).AddMinutes(-pid % 600), "@s", id, "@i", pid)) cmd.ExecuteNonQuery();
            }

            // "go": what completes a product («منتجات بتكمّله»), by the others' "s"; a kit without it is built as before
            foreach (var p in ShopJson.List(ShopJson.At(j, "products")).OfType<Dictionary<string, object>>())
            {
                int me, to; if (ShopJson.List(ShopJson.At(p, "go")).Count == 0 || !bySlug.TryGetValue(ShopJson.Str(ShopJson.At(p, "s"), 80), out me)) continue;
                var go = ShopJson.List(ShopJson.At(p, "go")).Select(x => bySlug.TryGetValue(ShopJson.Str(x, 80), out to) ? to : 0).Where(x => x > 0 && x != me).Distinct().Take(8).ToArray();
                if (go.Length > 0) using (var cmd = Db.Cmd(c, "UPDATE dbo.ShopProducts SET Goes=@g WHERE StoreId=@s AND Id=@i", "@g", string.Join(",", go), "@s", id, "@i", me)) cmd.ExecuteNonQuery();
            }

            ShopBooking.SeedDemo(c, id, ShopJson.Sub(j, "book"), hours);
            // its bundles: a kit with "packs" (each { n: [ar, en], p: [product "s"…], price }) gets them as «بكدج» offers, saved the way the
            // owner saves one (ShopPromo.Save checks the price is under the pieces' sum); a kit without "packs" is left as it was
            if (ShopJson.At(j, "packs") != null || ShopJson.At(j, "tiers") != null)
            {
                using (var cmd = Db.Cmd(c, "DELETE FROM dbo.ShopOffers WHERE StoreId=@s", "@s", id)) cmd.ExecuteNonQuery();
                Shops.Bump(c, id);
                // quantity prices: "tiers" (each { n: [ar, en], cats: [section k…] or p: [product s…] or all: true, t: [[pieces, % off]…] }) become
                // «كل ما تزوّد الكمية» (qty) offers, the way the owner saves one; the server charges a tier when the cart has that many of one product
                foreach (var tq in ShopJson.List(ShopJson.At(j, "tiers")).OfType<Dictionary<string, object>>())
                {
                    var n = ShopJson.List(ShopJson.At(tq, "n")); int pi, ki;
                    var pids = ShopJson.List(ShopJson.At(tq, "p")).Select(x => bySlug.TryGetValue(ShopJson.Str(x, 80), out pi) ? pi : 0).Where(x => x > 0).Distinct().Cast<object>().ToArray();
                    var kids = ShopJson.List(ShopJson.At(tq, "cats")).Select(x => cats.TryGetValue(ShopJson.Str(x, 20), out ki) ? ki : 0).Where(x => x > 0).Distinct().Cast<object>().ToArray();
                    var steps = ShopJson.List(ShopJson.At(tq, "t")).Select(x => ShopJson.List(x)).Where(x => x.Count == 2).Select(x => (object)new Dictionary<string, object> { { "q", ShopJson.Int(x[0]) }, { "pct", ShopJson.Dec(x[1]) } }).ToArray();
                    try
                    {
                        ShopPromo.Save(c, Shops.ByStore(c, id), new Dictionary<string, object> { { "type", "qty" }, { "name", Pick(n, 0) }, { "nameEn", Pick(n, 1) }, { "active", true },
                            { "rule", new Dictionary<string, object> { { "tiers", steps }, { "scope", new Dictionary<string, object> { { "all", ShopJson.Bool(ShopJson.At(tq, "all")) }, { "cats", kids }, { "prods", pids } } } } } });
                    }
                    catch (ShopException ex) { Log.Error(new InvalidOperationException("shopdemo " + kit.Key + ": a quantity offer was refused: " + ex.Message)); }
                }
                foreach (var pk in ShopJson.List(ShopJson.At(j, "packs")).OfType<Dictionary<string, object>>())
                {
                    var n = ShopJson.List(ShopJson.At(pk, "n")); int pi;
                    var ids = ShopJson.List(ShopJson.At(pk, "p")).Select(x => bySlug.TryGetValue(ShopJson.Str(x, 80), out pi) ? pi : 0).Where(x => x > 0).Distinct().Cast<object>().ToArray();
                    try
                    {
                        ShopPromo.Save(c, Shops.ByStore(c, id), new Dictionary<string, object> { { "type", "pack" }, { "name", Pick(n, 0) }, { "nameEn", Pick(n, 1) }, { "active", true },
                            { "rule", new Dictionary<string, object> { { "price", ShopJson.Dec(ShopJson.At(pk, "price")) }, { "scope", new Dictionary<string, object> { { "prods", ids } } } } } });
                    }
                    catch (ShopException ex) { Log.Error(new InvalidOperationException("shopdemo " + kit.Key + ": a pack was refused: " + ex.Message)); }
                }
            }
            // its settings: delivery with a free line, a place and opening hours, no phone or WhatsApp (they'd be someone's)
            // (demo.json "settings" may give its own hours and address, "ship" and "order": a restaurant's is minutes away, not days)
            sh = Shops.ByStore(c, id);
            var js = ShopJson.Sub(j, "settings"); var jc = ShopJson.Sub(js, "contact"); var jship = ShopJson.Sub(js, "ship");
            var input = new Dictionary<string, object>
            {
                { "contact", new Dictionary<string, object> { { "phone", "" }, { "wa", "" }, { "email", "" }, { "address", ShopJson.Str(ShopJson.At(jc, "address"), 200).Length > 0 ? ShopJson.At(jc, "address") : "القاهرة، مصر" },
                    { "hours", ShopJson.Str(ShopJson.At(jc, "hours"), 100).Length > 0 ? ShopJson.At(jc, "hours") : "كل يوم من 10 الصبح لـ 10 بالليل" }, { "waBtn", false } } },
                { "ship", jship.Count > 0 ? jship : new Dictionary<string, object> { { "mode", "flat" }, { "fee", 50 }, { "freeOver", 1500 }, { "days", "1-3" } } },
                { "returnsDays", 14 }
            };
            if (ShopJson.Sub(js, "order").Count > 0) input["order"] = ShopJson.Sub(js, "order");
            var set = ShopLook.CleanSettings(input, sh.Settings);
            set["shipSeen"] = true; set["returnsSeen"] = true;
            Shops.SaveSettings(c, sh, set);
            // «عيار»'s sample store: "gold" = today's gram price per karat; its gold pieces are priced from it the way the owner's
            // «حدّث سعر الجرام» does (the shop is read again: its settings were just written)
            if (ShopJson.Sub(j, "gold").Count > 0) ShopGold.Save(c, Shops.ByStore(c, id), new Dictionary<string, object> { { "p", ShopJson.Sub(j, "gold") } });

            // its look: the slides on top (the first is the hero, the engine puts the hero first: W.slides), then the products
            var slides = ShopJson.List(ShopJson.At(j, "slides")).OfType<Dictionary<string, object>>().Select(x => (object)new Dictionary<string, object>
            {
                { "img", pic(ShopJson.Str(ShopJson.At(x, "im"), 40)) }, { "imgM", pic("hm" + ShopJson.Str(ShopJson.At(x, "im"), 40).Substring(1)) },
                { "title", ShopJson.At(x, "t") }, { "text", ShopJson.At(x, "x") }, { "btn", ShopJson.At(x, "b") },
                { "link", cats.ContainsKey(ShopJson.Str(ShopJson.At(x, "l"), 20)) ? "/c/" + ShopJson.Str(ShopJson.At(x, "l"), 20) : ShopJson.Str(ShopJson.At(x, "l"), 20) == "offers" ? "/offers" : "/c/all" }, { "x", 50 }, { "y", 50 }
            }).ToArray();
            var look = ShopLook.Start(s);
            look["langs"] = "both"; look["first"] = "ar";
            look["ann"] = new Dictionary<string, object> { { "on", true }, { "text", ShopJson.At(j, "ann") }, { "link", "" } };
            if (slides.Length > 0) look["hero"] = slides[0];
            // a kit of its own opens in its template («سُفرة»), with that template's choices (look.opts "<id>.<k>") and a light or dark start
            var tpl = ShopJson.Str(ShopJson.At(j, "template"), 16); if (ShopLook.Templates.Contains(tpl)) look["template"] = tpl;
            var mode = ShopJson.Str(ShopJson.At(j, "mode"), 8); if (mode.Length > 0) look["mode"] = mode;
            if (ShopJson.Sub(j, "opts").Count > 0) look["opts"] = ShopJson.Sub(j, "opts");
            // the template's picture choices («كتّان»'s steps and story): "optImgs" {"<id>.<k>": "<picture>"}, each uploaded like the others
            var optImgs = ShopJson.Sub(j, "optImgs");
            if (optImgs.Count > 0) { var o2 = ShopJson.Sub(look, "opts"); foreach (var kv in optImgs) { var u = pic(ShopJson.Str(kv.Value, 40)); if (u.Length > 0) o2[kv.Key] = u; } look["opts"] = o2; }
            look["sections"] = new object[]
            {
                new Dictionary<string, object> { { "t", "slider" }, { "on", slides.Length > 1 }, { "items", slides.Skip(1).ToArray() } },
                new Dictionary<string, object> { { "t", "cats" }, { "on", true } }, new Dictionary<string, object> { { "t", "best" }, { "on", true } },
                new Dictionary<string, object> { { "t", "new" }, { "on", true } }, new Dictionary<string, object> { { "t", "sale" }, { "on", true } }, new Dictionary<string, object> { { "t", "trust" }, { "on", true } }
            };
            var footer = ShopJson.Sub(look, "footer"); footer["about"] = ShopJson.At(j, "about_text"); look["footer"] = footer;
            var json = ShopJson.Write(ShopLook.Clean(look, id));
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.Shops SET Draft=@l, Live=@l, DraftAt=NULL, Status='live', RentUntil='2099-01-01', ReviewChange=0, ReviewNote=NULL,
                    ApprovedAt=ISNULL(ApprovedAt, SYSUTCDATETIME()), PublishedAt=SYSUTCDATETIME(), FreeUntil=ISNULL(FreeUntil, SYSUTCDATETIME()) WHERE StoreId=@s", "@l", json, "@s", id)) cmd.ExecuteNonQuery();
            Shops.Bump(c, id);
        }

        static string Pick(List<object> l, int i) { return ShopJson.Str(l.Count > i ? l[i] : "", 8000); }

        // a JPEG's width and height from its SOF marker (no image library needed)
        static void Size(string file, ref int w, ref int h)
        {
            try
            {
                var b = File.ReadAllBytes(file); int i = 2;
                while (i + 9 < b.Length && b[i] == 0xFF)
                {
                    int m = b[i + 1], len = (b[i + 2] << 8) | b[i + 3];
                    if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC) { h = (b[i + 5] << 8) | b[i + 6]; w = (b[i + 7] << 8) | b[i + 8]; return; }
                    i += 2 + len;
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }
    }
}
