// «اللي القالب بيعرضه، المساعد يعرفه» (the user, 2026-12-18: «لما تاجر يستخدم البوت بتاعنا عايز اعمل طريقه عامه تغذي البوت وتخليه يتكلم
// علشان بيجي شكوة كتيره من البوت ... انا عندي انواع مختلفه من القوالب»).
// Every template's own product fields (meta "extras": العيار والوزن، المادة الفعالة، البرنامج يوم بيوم، المحاصيل والمعدل، المنهج...) are
// drawn on the store's page, but the assistant never saw them: ShopBot.Detail / ShopBot.Line and the search index (ShopData.Index) read
// the name, description, specs and options only. A customer who read «فيتامين سي 1000 مجم» on a card got «دي مش متأكد منها» in the chat,
// and «عندكم حاجة للقمح؟» found nothing, because «قمح» lives in the fertiliser's «المحاصيل اللي يناسبها».
// Now ONE reader for every template, from the template's own meta.json, with no code per template:
//   • Lines(): each filled field as «اسمه: قيمته» (a choice by its label, many as a list, rows line by line, Arabic columns only),
//     under «تفاصيل المنتج» in ShopBot.Detail;
//   • Short(): the first two short facts, after the price in ShopBot.Line, so a list already says «عيار 21، 4.25 جرام»;
//   • Words(): the same values for ShopData.Index, so the search finds a product by them;
//   • Rules(): the template's own few rules for the assistant (meta "assist": ["...", ...]), in ShopBot.Prompt.
// A field with "bot": false in the meta belongs to the page only (a place on the picture, the label over a box): left out.
// A new template gets all of this by writing its meta.json, as TEMPLATES.md says («A new template is only these files»).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RiwaqChat
{
    public static class BotFacts
    {
        public class Field
        {
            public string K, T, N;
            public bool Hidden;
            public List<string[]> Opts = new List<string[]>();   // [key, ar, en]
            public List<string[]> Cols = new List<string[]>();   // [key, label]: rows
            public string[] Ends;                                  // range: [low word, high word]
            public decimal Min, Max = 100;
        }
        public class Kit
        {
            public string Id = "";
            public List<Field> Fields = new List<Field>();
            public List<string> Assist = new List<string>();
            public static readonly Kit None = new Kit();
        }

        const int MaxValue = 300, MaxRows = 15, MaxLines = 2500, MaxRule = 400;

        // ---------- the template's meta (pure: tested in deploy/tests/botfacts) ----------
        public static Kit Parse(string id, Dictionary<string, object> meta)
        {
            var k = new Kit { Id = id ?? "" };
            if (meta == null) return k;
            foreach (var o in ShopJson.List(ShopJson.At(meta, "extras")))
            {
                var e = o as Dictionary<string, object>; if (e == null) continue;
                var f = new Field { K = ShopJson.Str(ShopJson.At(e, "k"), 30), T = ShopJson.Str(ShopJson.At(e, "t"), 12), N = Clean(ShopJson.Str(ShopJson.At(e, "n"), 120)) };
                if (f.K.Length == 0 || f.N.Length == 0) continue;
                var bot = ShopJson.At(e, "bot"); f.Hidden = bot != null && !ShopJson.Bool(bot, true);
                foreach (var x in ShopJson.List(ShopJson.At(e, "opts"))) { var l = ShopJson.List(x); if (l.Count >= 2) f.Opts.Add(new[] { ShopJson.Str(l[0], 40), ShopJson.Str(l[1], 120), l.Count > 2 ? ShopJson.Str(l[2], 120) : "" }); }
                foreach (var x in ShopJson.List(ShopJson.At(e, "cols"))) { var l = ShopJson.List(x); if (l.Count >= 2) f.Cols.Add(new[] { ShopJson.Str(l[0], 20), ShopJson.Str(l[1], 120) }); }
                var ends = ShopJson.List(ShopJson.At(e, "ends")); if (ends.Count == 2) f.Ends = new[] { ShopJson.Str(ends[0], 30), ShopJson.Str(ends[1], 30) };
                f.Min = ShopJson.Dec(ShopJson.At(e, "min"), 0); f.Max = ShopJson.Dec(ShopJson.At(e, "max"), 100);
                k.Fields.Add(f);
            }
            foreach (var a in ShopJson.List(ShopJson.At(meta, "assist"))) { var s = Clean(ShopJson.Str(a, MaxRule)); if (s.Length > 0) k.Assist.Add(s); }
            return k;
        }

        // ---------- what the assistant reads (pure) ----------
        // x = the product's own fields (ShopProd.ExtraJson as an object)
        public static List<string> Lines(Kit k, Dictionary<string, object> x)
        {
            var l = new List<string>(); if (k == null || x == null || x.Count == 0) return l; int size = 0;
            foreach (var f in k.Fields)
            {
                if (f.Hidden) continue;
                object v; if (!x.TryGetValue(f.K, out v) || v == null) continue;
                string line;
                if (f.T == "rows")
                {
                    var rows = Rows(f, v); if (rows.Count == 0) continue;
                    line = f.N + ":\n" + string.Join("\n", rows.Select(r => "  - " + r));
                }
                else { var s = Value(f, v); if (s.Length == 0) continue; line = f.N + ": " + s; }
                if (size + line.Length > MaxLines) break;
                l.Add(line); size += line.Length;
            }
            return l;
        }

        // the first two short facts, for a line in a list («عيار 21، الوزن بالجرام: 4.25»)
        public static string Short(Kit k, Dictionary<string, object> x)
        {
            if (k == null || x == null || x.Count == 0) return "";
            var l = new List<string>();
            foreach (var f in k.Fields)
            {
                if (f.Hidden || f.T == "rows" || f.T == "range" || f.T == "bool") continue;
                object v; if (!x.TryGetValue(f.K, out v) || v == null) continue;
                var s = Value(f, v); if (s.Length == 0 || s.Length > 50) continue;
                l.Add(f.N + ": " + s); if (l.Count == 2) break;
            }
            return string.Join("، ", l);
        }

        // the words a customer may search with (labels of the choices, the texts, the Arabic columns of rows; not the numbers)
        public static IEnumerable<string> Words(Kit k, Dictionary<string, object> x)
        {
            if (k == null || x == null || x.Count == 0) yield break;
            foreach (var f in k.Fields)
            {
                if (f.Hidden || f.T == "num" || f.T == "range" || f.T == "bool") continue;
                object v; if (!x.TryGetValue(f.K, out v) || v == null) continue;
                if (f.T == "rows") { foreach (var r in ShopJson.List(v).Take(MaxRows)) { var d = r as Dictionary<string, object>; if (d == null) continue; foreach (var c in f.Cols) if (Arabic(c)) { var s = Clean(ShopJson.Str(ShopJson.At(d, c[0]), MaxValue)); if (s.Length > 0 && !Number(s)) yield return s; } } }
                else { var s = Value(f, v); if (s.Length > 0) yield return s; }
            }
        }

        // the template's rules for the assistant, after the store's facts in ShopBot.Prompt
        public static string Rules(Kit k)
        {
            if (k == null || k.Assist.Count == 0) return "";
            return "قواعد نوع النشاط ده (من قالب المتجر):\n- " + string.Join("\n- ", k.Assist) + "\n";
        }

        // ---------- one value ----------
        static string Value(Field f, object v)
        {
            switch (f.T)
            {
                case "bool": return ShopJson.Bool(v) ? "أيوه" : "";   // false = not set: says nothing
                case "choice": return Opt(f, ShopJson.Str(v, 40));
                case "many": return string.Join("، ", ShopJson.List(v).Select(o => Opt(f, ShopJson.Str(o, 40))).Where(s => s.Length > 0).Distinct().Take(20));
                case "num": { var s = Clean(ShopJson.Str(v, 30)); return Number(s) ? s : ""; }
                case "range":
                    {
                        var s = Clean(ShopJson.Str(v, 30)); if (!Number(s)) return "";
                        var n = ShopJson.Dec(s); var top = f.Max > f.Min ? f.Max : 100;
                        return n.ToString("0.##", CultureInfo.InvariantCulture) + " من " + top.ToString("0.##", CultureInfo.InvariantCulture) + (f.Ends != null ? " (من «" + f.Ends[0] + "» لـ «" + f.Ends[1] + "»)" : "");
                    }
                case "text2":
                    {
                        var l = ShopJson.List(v);
                        if (l.Count > 0) { var ar = Clean(ShopJson.Str(l[0], MaxValue)); return ar.Length > 0 ? ar : l.Count > 1 ? Clean(ShopJson.Str(l[1], MaxValue)) : ""; }
                        return Clean(ShopJson.Str(v, MaxValue));
                    }
                default: return v is string || v is decimal || v is int || v is long || v is double ? Clean(ShopJson.Str(v, MaxValue)) : "";
            }
        }
        static string Opt(Field f, string key)
        {
            if (key.Length == 0) return "";
            var o = f.Opts.FirstOrDefault(x => x[0] == key);
            return o == null ? Clean(key) : o[1].Length > 0 ? o[1] : o[2];
        }
        static List<string> Rows(Field f, object v)
        {
            var l = new List<string>();
            var cols = f.Cols.Where(Arabic).ToList(); if (cols.Count == 0) return l;
            foreach (var r in ShopJson.List(v))
            {
                var d = r as Dictionary<string, object>; if (d == null) continue;
                var parts = new List<string>();
                foreach (var c in cols) { var s = Clean(ShopJson.Str(ShopJson.At(d, c[0]), MaxValue)); if (s.Length > 0) parts.Add(cols.Count == 1 ? s : Label(c[1]) + ": " + s); }
                if (parts.Count > 0) l.Add(string.Join("، ", parts));
                if (l.Count == MaxRows) break;
            }
            return l;
        }
        // a column the assistant reads: not the English copy, not a picture's number or place
        static bool Arabic(string[] c)
        {
            var n = c[1];
            return !(n.Contains("بالإنجليزي") || n.Contains("English") || n.Contains("رقم الصورة") || n.Contains("من الشمال") || n.Contains("من فوق"));
        }
        static readonly Regex Paren = new Regex(@"\s*\([^)]*\)\s*$");
        static string Label(string n) { return Paren.Replace(n, "").Trim(); }   // «اليوم (زي اليوم الأول)» -> «اليوم»
        static bool Number(string s) { decimal n; return s.Length > 0 && decimal.TryParse(ShopJson.Digits(s), NumberStyles.Number, CultureInfo.InvariantCulture, out n); }
        static readonly Regex Space = new Regex(@"\s+");
        static string Clean(string s) { return string.IsNullOrEmpty(s) ? "" : Space.Replace(s, " ").Trim(); }

        // ---------- reading the files (the site) ----------
        // Where a template's meta is; the tests point it at deploy/site/shop/t.
        public static Func<string, string> MetaFile = id => System.Web.Hosting.HostingEnvironment.MapPath("~/shop/t/" + id + ".meta.json");
        static readonly ConcurrentDictionary<string, Tuple<DateTime, Kit>> Kits = new ConcurrentDictionary<string, Tuple<DateTime, Kit>>();
        static readonly Regex Id = new Regex("^[a-z]{3,16}$");

        public static Kit For(string tpl)
        {
            if (string.IsNullOrEmpty(tpl) || !Id.IsMatch(tpl)) return Kit.None;
            Tuple<DateTime, Kit> hit; var now = DateTime.UtcNow;
            if (Kits.TryGetValue(tpl, out hit) && hit.Item1 > now) return hit.Item2;
            var k = Kit.None;
            try
            {
                var f = MetaFile(tpl);
                if (f != null && System.IO.File.Exists(f)) k = Parse(tpl, ShopJson.Obj(System.IO.File.ReadAllText(f, Encoding.UTF8)));
            }
            catch (Exception ex) { Log.Error(ex); if (hit != null) return hit.Item2; }
            Kits[tpl] = Tuple.Create(now.AddSeconds(60), k);   // like ShopTemplates.Cards: a changed meta is read again within a minute
            return k;
        }

        // the store's live template (the look's "template"); the look is read again only when it changed
        static readonly ConcurrentDictionary<int, Tuple<string, string>> Tpl = new ConcurrentDictionary<int, Tuple<string, string>>();
        public static string TemplateOf(Shop sh)
        {
            if (sh == null) return "";
            var j = sh.LiveJson ?? ""; Tuple<string, string> t;
            if (Tpl.TryGetValue(sh.StoreId, out t) && string.Equals(t.Item1, j, StringComparison.Ordinal)) return t.Item2;
            var id = ShopJson.Str(ShopJson.At(sh.Look(false), "template"), 20);
            Tpl[sh.StoreId] = Tuple.Create(j, id);
            return id;
        }
        public static Kit For(Shop sh) { return For(TemplateOf(sh)); }
    }
}
