// dotnet run --project deploy/tests/botfacts   (exit code 0 = all passed)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RiwaqChat;

static class Program
{
    static int failed, passed;
    static void Check(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL  " + what); } }
    static ArrayList A(params object[] xs) { return new ArrayList(xs); }
    static Dictionary<string, object> D(params object[] kv) { var d = new Dictionary<string, object>(); for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1]; return d; }

    static string Dir()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null) { var t = Path.Combine(d.FullName, "site", "shop", "t"); if (Directory.Exists(t)) return t; d = d.Parent; }
        throw new Exception("deploy/site/shop/t not found above " + AppContext.BaseDirectory);
    }

    static int Main()
    {
        var dir = Dir();
        BotFacts.MetaFile = id => Path.Combine(dir, id + ".meta.json");

        // 1) every real template: its fields read, each filled field said once under its own name, the hidden ones and English never
        int templates = 0, fields = 0;
        foreach (var f in Directory.GetFiles(dir, "*.meta.json").OrderBy(x => x))
        {
            var id = Path.GetFileName(f).Replace(".meta.json", "");
            var meta = ShopJson.Obj(File.ReadAllText(f));
            var k = BotFacts.For(id);
            int n = ShopJson.List(ShopJson.At(meta, "extras")).Count;
            Check(k.Fields.Count == n, id + ": " + k.Fields.Count + " of " + n + " fields read");
            templates++; fields += n;
            var x = new Dictionary<string, object>();
            foreach (var fl in k.Fields)
                switch (fl.T)
                {
                    case "bool": x[fl.K] = true; break;
                    case "choice": x[fl.K] = fl.Opts.Select(o => o[0]).FirstOrDefault(o => o != "") ?? "x"; break;   // "" is «not set»
                    case "many": x[fl.K] = new ArrayList(fl.Opts.Take(2).Select(o => (object)o[0]).ToList()); break;
                    case "num": x[fl.K] = 3.5m; break;
                    case "range": x[fl.K] = 70; break;
                    case "text2": x[fl.K] = A("قيمة " + fl.K, "English " + fl.K); break;
                    case "rows": x[fl.K] = A(fl.Cols.ToDictionary(c => c[0], c => (object)(c[1].Contains("بالإنجليزي") ? "English cell" : "خانة " + c[0]))); break;
                    default: x[fl.K] = "نص " + fl.K; break;
                }
            var lines = BotFacts.Lines(k, x); var all = string.Join("\n", lines);
            foreach (var fl in k.Fields)
            {
                bool there = lines.Any(l => l.StartsWith(fl.N + ":", StringComparison.Ordinal));
                Check(fl.Hidden ? !there : there, id + "." + fl.K + (fl.Hidden ? " is hidden" : " is said"));
            }
            Check(!all.Contains("English"), id + ": no English copy");
            Check(all.Length <= 2600, id + ": " + all.Length + " chars");
            Check(!BotFacts.Words(k, x).Any(w => w.Contains("English")), id + ": no English in search words");
            var a = ShopJson.List(ShopJson.At(meta, "assist"));
            Check(a.Count == k.Assist.Count && (a.Count == 0) == (BotFacts.Rules(k).Length == 0), id + ": assist rules");
        }
        Check(templates >= 30 && fields >= 240, "templates " + templates + ", fields " + fields);

        // 2) the cases the merchants hit
        var shefa = BotFacts.For("shefa");
        var px = D("kind", "vit", "act", A("فيتامين سي 1000 مجم", "Vitamin C"), "form", "eff", "pk", 20, "warn", A("ممنوع للأطفال\nأقل من 6 سنين", ""));
        var pl = BotFacts.Lines(shefa, px);
        Check(pl.Contains("المادة الفعالة أو المكوّن الأساسي: فيتامين سي 1000 مجم"), "shefa: active ingredient said");
        Check(pl.Any(l => l == "تنبيه: ممنوع للأطفال أقل من 6 سنين"), "shefa: a line break inside a value becomes a space");
        Check(BotFacts.Words(shefa, px).Contains("فيتامين سي 1000 مجم"), "shefa: found by its active ingredient");
        Check(BotFacts.Rules(shefa).Contains("روشتة") && BotFacts.Rules(shefa).Contains("جرعة"), "shefa: prescription and dose rules");

        var agri = BotFacts.For("mahsool");
        var ax = D("kind", "fert", "crops", A("wheat", "corn"), "phi", 14, "use", A(D("c", "قمح", "d", "50", "w", "مع الري الأول", "ce", "Wheat")));
        Check(BotFacts.Words(agri, ax).Contains("قمح، ذرة"), "mahsool: «قمح» is a search word");
        Check(BotFacts.Lines(agri, ax).Any(l => l.Contains("المحصول: قمح") && l.Contains("الميعاد: مع الري الأول") && !l.Contains("Wheat")), "mahsool: rows line by line, Arabic columns only");

        var gold = BotFacts.For("eyar");
        Check(BotFacts.Short(gold, D("kr", "21", "gw", 4.25m, "wk", 120)) == "العيار: عيار 21، الوزن بالجرام: 4.25", "eyar: the list line says karat and weight");

        var trip = BotFacts.For("rehla");
        var tl = BotFacts.Lines(trip, D("prog", A(D("d", "اليوم الأول", "t", "الوصول", "x", "تسكين", "te", "Arrival")), "inc", A("الأتوبيس والفطار", "")));
        Check(tl.Any(l => l.StartsWith("البرنامج يوم بيوم:\n  - اليوم: اليوم الأول، العنوان: الوصول، التفاصيل: تسكين")), "rehla: the day by day plan");
        Check(tl.Contains("السعر يشمل: الأتوبيس والفطار"), "rehla: what the price includes");

        var print = BotFacts.For("tabaa");
        Check(!BotFacts.Lines(print, D("pz", "50,42,38", "days", 3)).Any(l => l.Contains("50,42,38")) && BotFacts.Lines(print, D("pz", "50,42,38", "days", 3)).Count == 1, "tabaa: the place on the picture stays out");

        var fit = BotFacts.For("atelier");
        Check(BotFacts.Lines(fit, D("fit", 80)).SequenceEqual(new[] { "المقاس عامل إزاي؟: 80 من 100 (من «ضيّق» لـ «واسع»)" }), "atelier: a range with its two ends");
        Check(BotFacts.Short(fit, D("fit", 80)) == "", "atelier: a range is not a list fact");

        // 3) nothing from nothing
        var food = BotFacts.For("qaada");
        Check(BotFacts.Lines(food, D("veg", false, "sh", A("", ""), "ppl", "")).Count == 0, "false, empty text and empty number say nothing");
        Check(BotFacts.Lines(food, D("sh", A("", "Grilled chicken"))).SequenceEqual(new[] { "وصف قصير تحت الاسم: Grilled chicken" }), "only English written: the English is said");
        Check(BotFacts.Lines(food, D("deal", true)).Count == 0, "qaada: «حطه في العروض» is the page's");
        Check(BotFacts.Lines(BotFacts.For("ezooma"), D("deal", true, "course", "main")).Count == 0 && BotFacts.Lines(BotFacts.For("ezooma"), D("ppl", 4)).Any(l => l.Contains("4")), "ezooma: how many it serves is said, where it stands on the page isn't");
        Check(BotFacts.Lines(BotFacts.For("laqta"), D("deal", true)).Count == 0 && BotFacts.Lines(BotFacts.For("laqta"), D("sh", A("بان كيك بالعسل", ""))).Any(l => l.Contains("بان كيك")), "laqta: the short line is said, «حطه في العروض» isn't");
        Check(BotFacts.Lines(food, D("hot", "zz")).SequenceEqual(new[] { "حار؟: zz" }), "an unknown choice key is said as written");
        Check(BotFacts.Lines(food, null).Count == 0 && BotFacts.Short(null, D("x", 1)) == "" && !BotFacts.Words(food, new Dictionary<string, object>()).Any(), "null and empty");
        Check(BotFacts.For("../shefa") == BotFacts.Kit.None && BotFacts.For("") == BotFacts.Kit.None && BotFacts.For("nosuch") == BotFacts.Kit.None, "a bad or missing template");
        Check(BotFacts.Rules(BotFacts.For("selly")) == "", "a general template has no rules");
        Check(BotFacts.Lines(BotFacts.For("farfoush"), D("small", "")).Count == 0, "farfoush: «مش مكتوب» says nothing");
        Check(BotFacts.Lines(BotFacts.For("farfoush"), D("small", "no")).SequenceEqual(new[] { "فيها قطع صغيرة؟: مفيش قطع صغيرة" }), "farfoush: no small parts is said");

        // 4) the store's template, read again only when its look changes
        var sh = new Shop { StoreId = 7, LiveJson = "{\"template\":\"shefa\",\"hero\":{}}" };
        Check(BotFacts.TemplateOf(sh) == "shefa" && BotFacts.For(sh).Id == "shefa", "the store's template");
        sh.LiveJson = "{\"template\":\"eyar\"}";
        Check(BotFacts.TemplateOf(sh) == "eyar", "a changed look is read again");
        Check(BotFacts.TemplateOf(null) == "" && BotFacts.TemplateOf(new Shop { StoreId = 8 }) == "", "no store, no look");

        // 5) a long value is cut, and many rows stop at 15
        var many = new ArrayList(); for (int i = 0; i < 40; i++) many.Add(D("t", "نقطة " + i));
        var hl = BotFacts.Lines(BotFacts.For("hessa"), D("learn", many, "bio", A(new string('ب', 1000), "")));
        Check(hl[0].Split('\n').Length == 16, "rows stop at 15");
        Check(hl.Any(l => l.StartsWith("نبذة عن المدرّس: ") && l.Length < 330), "a long text is cut");

        Console.WriteLine((failed == 0 ? "OK  " : "FAILED  ") + passed + " passed, " + failed + " failed (" + templates + " templates, " + fields + " fields)");
        return failed == 0 ? 0 : 1;
    }
}
