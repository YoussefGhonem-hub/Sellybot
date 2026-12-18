// Stand-ins for the site's own classes, only what BotFacts.cs uses. ShopJson here reads JSON the way the site's does
// (JavaScriptSerializer): objects as Dictionary<string, object>, arrays as a list, whole numbers as int, others as decimal.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace System.Web.Hosting
{
    public static class HostingEnvironment { public static string MapPath(string p) { return null; } }
}

namespace RiwaqChat
{
    public static class Log { public static void Error(Exception ex) { Console.Error.WriteLine(ex); } }

    public class Shop
    {
        public int StoreId; public string LiveJson;
        public Dictionary<string, object> Look(bool draft) { return ShopJson.Obj(LiveJson); }
    }

    public static class ShopJson
    {
        static object Conv(JsonElement e)
        {
            switch (e.ValueKind)
            {
                case JsonValueKind.Object: { var d = new Dictionary<string, object>(); foreach (var p in e.EnumerateObject()) d[p.Name] = Conv(p.Value); return d; }
                case JsonValueKind.Array: return new System.Collections.ArrayList(e.EnumerateArray().Select(Conv).ToList());
                case JsonValueKind.String: return e.GetString();
                case JsonValueKind.Number: { int i; if (e.TryGetInt32(out i)) return i; return e.GetDecimal(); }
                case JsonValueKind.True: return true;
                case JsonValueKind.False: return false;
                default: return null;
            }
        }
        public static Dictionary<string, object> Obj(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, object>();
            try { using (var doc = JsonDocument.Parse(json)) return Conv(doc.RootElement) as Dictionary<string, object> ?? new Dictionary<string, object>(); }
            catch { return new Dictionary<string, object>(); }
        }
        public static object At(Dictionary<string, object> d, params string[] path)
        {
            object v = d;
            foreach (var p in path) { var o = v as Dictionary<string, object>; if (o == null || !o.TryGetValue(p, out v)) return null; }
            return v;
        }
        public static List<object> List(object v)
        {
            if (v is System.Collections.ArrayList) return ((System.Collections.ArrayList)v).Cast<object>().ToList();
            if (v is object[]) return ((object[])v).ToList();
            return v as List<object> ?? new List<object>();
        }
        public static string Str(object v, int max = 400) { var s = v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture).Trim(); return s.Length > max ? s.Substring(0, max) : s; }
        public static bool Bool(object v, bool dflt = false) { return v is bool ? (bool)v : v == null ? dflt : Str(v) == "true" || Str(v) == "1"; }
        public static decimal Dec(object v, decimal dflt = 0) { decimal n; return decimal.TryParse(Digits(Str(v)), NumberStyles.Number, CultureInfo.InvariantCulture, out n) && Math.Abs(n) < 100000000 ? Math.Round(n, 2) : dflt; }
        public static string Digits(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s)
                if (ch >= '٠' && ch <= '٩') sb.Append((char)('0' + (ch - '٠')));
                else if (ch == '٫') sb.Append('.');
                else if (ch == '٬' || ch == '،') sb.Append(',');
                else sb.Append(ch);
            return sb.ToString();
        }
    }
}
