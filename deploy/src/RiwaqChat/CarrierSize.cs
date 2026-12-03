// «📏 حجم الشحنات» (the user, 2026-12-03): a shipping company sometimes writes a parcel down bigger or heavier than the merchant sent it, and charges
// more for it. Each time a parcel is read at the company (Carrier.Ask, its notifications, the round below) what it says of the size, weight and
// fee is kept (dbo.ShipSizes, one row per shipment). What the merchant declared is what «متجري» sent (SizeDeclare), or for a Shopify / EasyOrders
// parcel (CarrierOuter.cs) what the company held while the parcel was still with the merchant. When the company's is bigger, the owner hears it:
//   «⚠️ أوردر #1043 (أحمد محمد): إنت شحنته «Small»، وبوسطة سجّلته «Large». ده ممكن يزوّد عليك مصاريف الشحن حوالي 25 ج.م. لو الحجم ده غلط، ...»
// The amount: the company's own fee before and after when it says it, else the owner's prices for each size / kilo (szFees in the link), else none.
// A company whose API doesn't say it: the owner uploads its statement (Excel / CSV, «كشف الحساب») and its rows are read the same way (SizeSheet).
// The companies' field names for size, weight and fee aren't in their public docs: the usual places are read (the readers below), so it works as soon
// as a company says it. Not tried on a real account yet.
// api/ship-size.ashx (CarrierSizeHandler): the section in «متجري»'s «الشحن» and in the Shopify / EasyOrders «🚚 شركات الشحن» (site/ship-size.js),
// and the app's /m/ship-size.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace RiwaqChat
{
    // a parcel's size as a company (or the merchant) says it: Code = the step (S M L XL LB HB, smallest first; "" = not said), Kg, Fee (EGP)
    public class CarrierSize
    {
        public string Code = "", Label = ""; public decimal? Kg, Fee;
        public bool Any { get { return Code.Length > 0 || Kg.HasValue || Fee.HasValue; } }
    }

    public static partial class Carriers
    {
        public const string SizeSchema = @"
IF OBJECT_ID('dbo.ShipSizes') IS NULL
BEGIN
  CREATE TABLE dbo.ShipSizes(ShipmentId BIGINT NOT NULL PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    DeclCode NVARCHAR(4) NULL, DeclLabel NVARCHAR(40) NULL, DeclKg DECIMAL(9,2) NULL, DeclFee DECIMAL(12,2) NULL, DeclFrom NVARCHAR(6) NULL,
    NowCode NVARCHAR(4) NULL, NowLabel NVARCHAR(40) NULL, NowKg DECIMAL(9,2) NULL, NowFee DECIMAL(12,2) NULL, NowFrom NVARCHAR(6) NULL,
    Diff BIT NOT NULL DEFAULT 0, Kind NVARCHAR(4) NULL, Extra DECIMAL(12,2) NULL, Sure BIT NOT NULL DEFAULT 0, Told NVARCHAR(60) NULL, ToldAt DATETIME2 NULL, Hidden BIT NOT NULL DEFAULT 0,
    SeenAt DATETIME2 NULL, AskedAt DATETIME2 NULL, Final BIT NOT NULL DEFAULT 0, At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
  CREATE INDEX IX_ShipSizes_Store ON dbo.ShipSizes(StoreId, Diff, ToldAt);
END";

        // ---------- the steps ----------
        static readonly string[] Steps = { "S", "M", "L", "XL", "LB", "HB" };
        static int Step(string code) { return Array.IndexOf(Steps, code ?? "") + 1; }   // 0 = not known
        // the company's own words for it, as the merchant sees them in its dashboard
        public static string SizeLabel(string company, string code)
        {
            switch (code ?? "")
            {
                case "S": return "Small"; case "M": return "Medium"; case "L": return "Large"; case "XL": return company == "shipblu" ? "Extra Large" : "X-Large";
                case "LB": return "Light Bulky"; case "HB": return "Heavy Bulky"; default: return "";
            }
        }
        // what a company (or a statement) writes, as a step: «SMALL», «Small Flyer», «S», ShipBlu's 1..4, «Light Bulky», «كبير»...
        public static string SizeCode(string company, string raw)
        {
            var t = Regex.Replace(ShopifyAdmin.ToLatinDigits(raw ?? "").Trim().ToLowerInvariant(), @"[\s_\-]+", " ");
            if (t.Length == 0) return "";
            if (company == "shipblu" && Regex.IsMatch(t, "^[1-4]$")) return Steps[int.Parse(t, CultureInfo.InvariantCulture) - 1];
            if (Regex.IsMatch(t, @"heavy ?bulky|بلكي تقيل|ضخم تقيل")) return "HB";
            if (Regex.IsMatch(t, @"bulky|بلكي|ضخم")) return "LB";
            if (Regex.IsMatch(t, @"^xl\b|x ?large|extra ?large|كبير ج")) return "XL";
            if (Regex.IsMatch(t, @"^l$|^l\b|\blarge\b|كبير")) return "L";
            if (Regex.IsMatch(t, @"^m$|^m\b|\bmed(ium)?\b|وسط|متوسط")) return "M";
            if (Regex.IsMatch(t, @"^s$|^s\b|\bsmall\b|صغير")) return "S";
            return "";
        }
        static string KgText(decimal kg) { return kg.ToString("0.##", CultureInfo.InvariantCulture) + " كجم"; }
        static string Lbl(CarrierSize z) { return z.Label.Length > 0 ? z.Label : z.Code; }
        static CarrierSize SizeOf(string company, string code, decimal? kg, decimal? fee)
        {
            var z = new CarrierSize { Code = code ?? "", Kg = kg, Fee = fee }; z.Label = SizeLabel(company, z.Code);
            return z.Any ? z : null;
        }

        // ---------- what each company says (read loosely: their docs don't name these fields) ----------
        // a number > 0 at the first of the paths that has one ("a.b"); a weight may be { Value, Unit } (Aramex), pounds turned to kilos
        static decimal? NumAt(object root, params string[] paths)
        {
            var d = root as Dictionary<string, object>; if (d == null) return null;
            foreach (var p in paths)
            {
                var v = ShopJson.At(d, p.Split('.')); decimal mul = 1;
                var o = v as Dictionary<string, object>;
                if (o != null) { if (ShopJson.Str(ShopJson.At(o, "Unit") ?? ShopJson.At(o, "unit"), 10).ToUpperInvariant().StartsWith("LB", StringComparison.Ordinal)) mul = 0.4536m; v = ShopJson.At(o, "Value") ?? ShopJson.At(o, "value"); }
                var n = ShopJson.DecN(v); if (n.HasValue && n.Value > 0 && n.Value < 100000) return Math.Round(n.Value * mul, 2);
            }
            return null;
        }
        static string StrAt(object root, params string[] paths)
        {
            var d = root as Dictionary<string, object>; if (d == null) return "";
            foreach (var p in paths) { var s = ShopJson.Str(ShopJson.At(d, p.Split('.')), 60); if (s.Length > 0) return s; }
            return "";
        }
        // Bosta's delivery (GET /deliveries/business/{tracking} «data», or its notification): specs.size / specs.packageType, a weight, the fees
        public static CarrierSize BostaSize(object data)
        {
            string type = StrAt(data, "specs.packageType", "packageType"), size = StrAt(data, "specs.size", "specs.packageSize", "size");
            return SizeOf("bosta", SizeCode("bosta", Regex.IsMatch(type, "bulky", RegexOptions.IgnoreCase) ? type : size),
                NumAt(data, "specs.weight", "specs.packageDetails.weight", "weight", "packageWeight"),
                NumAt(data, "shipmentFees", "pricing.priceAfterVat", "pricing.shippingFee", "pricing.total", "fees.total", "shippingFees", "deliveryFees"));
        }
        // ShipBlu's delivery order: packages [{ package_size: 1..4 or { id, name, short_code } }] (or inside «package»), a weight, the fees
        public static CarrierSize ShipBluSize(object row)
        {
            var d = row as Dictionary<string, object>; if (d == null) return null; string code = ""; decimal? kg = null;
            foreach (var p in ShopJson.List(ShopJson.At(d, "packages")).OfType<Dictionary<string, object>>())
            {
                var inner = ShopJson.Sub(p, "package"); var src = inner.Count > 0 ? inner : p; var sz = ShopJson.At(src, "package_size") ?? ShopJson.At(src, "size"); var o = sz as Dictionary<string, object>;
                string cd = o == null ? SizeCode("shipblu", ShopJson.Str(sz, 40)) : SizeCode("shipblu", (ShopJson.Str(ShopJson.At(o, "short_code"), 20) + " " + ShopJson.Str(ShopJson.At(o, "name"), 60)).Trim());
                if (cd.Length == 0 && o != null) cd = SizeCode("shipblu", ShopJson.Str(ShopJson.At(o, "id"), 4));
                if (Step(cd) > Step(code)) code = cd;
                var w = NumAt(src, "weight", "package_weight", "volumetric_weight") ?? (inner.Count > 0 ? NumAt(p, "weight") : null); if (w.HasValue) kg = (kg ?? 0) + w.Value;
            }
            return SizeOf("shipblu", code, kg ?? NumAt(d, "weight", "total_weight", "volumetric_weight"), NumAt(d, "shipping_fees", "delivery_fees", "total_fees", "shipping_price", "fees.total", "pricing.total"));
        }
        // J&T: a waybill's trace (or one scan's notification), the weight J&T weighed and its freight; the scans come newest first
        public static CarrierSize JtSize(Dictionary<string, object> w, List<Dictionary<string, object>> scans)
        {
            string[] kgs = { "chargeWeight", "packageChargeWeight", "settlementWeight", "realWeight", "weight" };
            var kg = NumAt(w, kgs); if (!kg.HasValue) foreach (var s in scans) { kg = NumAt(s, kgs); if (kg.HasValue) break; }
            return SizeOf("jt", "", kg, NumAt(w, "totalFreight", "freight", "sumFreight"));
        }
        // Aramex's TrackingResult: ChargeableWeight (what it bills), else GrossWeight, in WeightUnit
        public static CarrierSize AramexSize(Dictionary<string, object> t)
        {
            var raw = ShopJson.At(t, "ChargeableWeight") ?? ShopJson.At(t, "GrossWeight"); var kg = NumAt(t, "ChargeableWeight", "GrossWeight");
            if (kg.HasValue && !(raw is Dictionary<string, object>) && ShopJson.Str(ShopJson.At(t, "WeightUnit"), 10).ToUpperInvariant().StartsWith("LB", StringComparison.Ordinal)) kg = Math.Round(kg.Value * 0.4536m, 2);
            return SizeOf("aramex", "", kg, null);
        }
        // what «متجري» sent (the same as each company's Create)
        static CarrierSize SizeSent(string company, CarrierLink k, CarrierParcel p)
        {
            switch (company)
            {
                case "bosta": return SizeOf(company, SizeCode(company, k.S("size", "SMALL")), null, null);
                case "shipblu": return SizeOf(company, SizeCode(company, k.S("size", "1")), null, null);
                case "jt": return SizeOf(company, "", p.Kg > 0 ? Math.Max(0.01m, Math.Min(30, p.Kg)) : ShopJson.Dec(ShopJson.At(k.Set, "weight"), 1), null);
                case "aramex": return SizeOf(company, "", p.Kg > 0 ? Math.Max(0.1m, p.Kg) : Math.Max(0.1m, ShopJson.Dec(ShopJson.At(k.Set, "weight"), 1)), null);
            }
            return null;
        }

        // ---------- the row ----------
        class SizeRow
        {
            public long Id; public int StoreId; public CarrierSize Decl = new CarrierSize(), Now = new CarrierSize(); public string DeclFrom, NowFrom, Told, Kind;
            public bool Diff, Sure, Hidden, Fresh = true; public decimal? Extra; public DateTime? ToldAt;
        }
        static CarrierSize ReadSize(System.Data.IDataRecord r, string p)
        {
            return new CarrierSize { Code = r[p + "Code"] as string ?? "", Label = r[p + "Label"] as string ?? "", Kg = r[p + "Kg"] == DBNull.Value ? (decimal?)null : (decimal)r[p + "Kg"], Fee = r[p + "Fee"] == DBNull.Value ? (decimal?)null : (decimal)r[p + "Fee"] };
        }
        static SizeRow SizeRead(System.Data.IDataRecord r)
        {
            return new SizeRow { Id = Convert.ToInt64(r["ShipmentId"]), StoreId = (int)r["StoreId"], Decl = ReadSize(r, "Decl"), Now = ReadSize(r, "Now"), DeclFrom = r["DeclFrom"] as string, NowFrom = r["NowFrom"] as string,
                Told = r["Told"] as string, Kind = r["Kind"] as string, Diff = (bool)r["Diff"], Sure = (bool)r["Sure"], Hidden = (bool)r["Hidden"], Extra = r["Extra"] == DBNull.Value ? (decimal?)null : (decimal)r["Extra"], ToldAt = Dt(r["ToldAt"]), Fresh = false };
        }
        static SizeRow SizeGet(SqlConnection c, long id)
        {
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.ShipSizes WHERE ShipmentId=@i", "@i", id)) using (var r = cmd.ExecuteReader()) return r.Read() ? SizeRead(r) : null;
        }
        static object Db0(decimal? v) { return v.HasValue ? (object)v.Value : DBNull.Value; }
        static void SizePut(SqlConnection c, SizeRow z, bool seen)
        {
            var a = new object[] { "@i", z.Id, "@s", z.StoreId, "@dc", Nz(z.Decl.Code), "@dl", Nz(Cut(z.Decl.Label, 40)), "@dk", Db0(z.Decl.Kg), "@df", Db0(z.Decl.Fee), "@dfr", Nz(z.DeclFrom),
                "@nc", Nz(z.Now.Code), "@nl", Nz(Cut(z.Now.Label, 40)), "@nk", Db0(z.Now.Kg), "@nf", Db0(z.Now.Fee), "@nfr", Nz(z.NowFrom), "@d", z.Diff ? 1 : 0, "@kd", Nz(z.Kind), "@x", Db0(z.Extra), "@su", z.Sure ? 1 : 0,
                "@t", Nz(Cut(z.Told, 60)), "@ta", z.ToldAt.HasValue ? (object)z.ToldAt.Value : DBNull.Value, "@h", z.Hidden ? 1 : 0, "@seen", seen ? 1 : 0 };
            const string set = "DeclCode=@dc, DeclLabel=@dl, DeclKg=@dk, DeclFee=@df, DeclFrom=@dfr, NowCode=@nc, NowLabel=@nl, NowKg=@nk, NowFee=@nf, NowFrom=@nfr, Diff=@d, Kind=@kd, Extra=@x, Sure=@su, Told=@t, ToldAt=@ta, Hidden=@h, SeenAt=CASE WHEN @seen=1 THEN SYSUTCDATETIME() ELSE SeenAt END";
            using (var cmd = Db.Cmd(c, "UPDATE dbo.ShipSizes SET " + set + " WHERE ShipmentId=@i", a)) if (cmd.ExecuteNonQuery() > 0) return;
            try
            {
                Exec(c, "INSERT INTO dbo.ShipSizes(ShipmentId, StoreId, DeclCode, DeclLabel, DeclKg, DeclFee, DeclFrom, NowCode, NowLabel, NowKg, NowFee, NowFrom, Diff, Kind, Extra, Sure, Told, ToldAt, Hidden, SeenAt) VALUES(@i, @s, @dc, @dl, @dk, @df, @dfr, @nc, @nl, @nk, @nf, @nfr, @d, @kd, @x, @su, @t, @ta, @h, CASE WHEN @seen=1 THEN SYSUTCDATETIME() ELSE NULL END)", a);
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { using (var cmd = Db.Cmd(c, "UPDATE dbo.ShipSizes SET " + set + " WHERE ShipmentId=@i", a)) cmd.ExecuteNonQuery(); }
        }

        // «متجري» sent it (Carriers.SendOne): the declared size is ours
        internal static void SizeDeclare(SqlConnection c, CarrierShip x, Carrier co, CarrierLink k, CarrierParcel p)
        {
            try
            {
                var d = SizeSent(co.Id, k, p); if (d == null) return;
                var z = SizeGet(c, x.Id) ?? new SizeRow { Id = x.Id, StoreId = x.StoreId }; z.Decl = d; z.DeclFrom = "ours";
                Compare(z, k); SizePut(c, z, false);
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---------- comparing ----------
        class SizeCmp { public bool Up, SizeUp, KgUp, FeeUp; public string Sig; }
        // bigger than declared: a later size step, a weight that crosses a whole kilo (by half a kilo at least), or a higher fee
        static SizeCmp Compare(SizeRow z, CarrierLink k)
        {
            CarrierSize d = z.Decl, n = z.Now; var o = new SizeCmp();
            o.SizeUp = Step(d.Code) > 0 && Step(n.Code) > Step(d.Code);
            o.KgUp = d.Kg.HasValue && n.Kg.HasValue && n.Kg.Value - d.Kg.Value >= 0.5m && Math.Ceiling(n.Kg.Value) > Math.Ceiling(d.Kg.Value);
            o.FeeUp = d.Fee.HasValue && n.Fee.HasValue && n.Fee.Value - d.Fee.Value >= 1;
            o.Up = o.SizeUp || o.KgUp || o.FeeUp; z.Diff = o.Up; z.Extra = null; z.Sure = false; z.Kind = o.SizeUp ? "size" : o.KgUp ? "kg" : o.FeeUp ? "fee" : null;
            if (!o.Up) return o;
            if (o.FeeUp) { z.Extra = n.Fee.Value - d.Fee.Value; z.Sure = true; }
            else
            {
                var f = k == null ? new Dictionary<string, object>() : ShopJson.Sub(k.Set, "szFees");
                if (o.SizeUp) { decimal? a = ShopJson.DecN(ShopJson.At(f, d.Code)), b = ShopJson.DecN(ShopJson.At(f, n.Code)); if (a.HasValue && b.HasValue && b.Value > a.Value) z.Extra = b.Value - a.Value; }
                else { var per = ShopJson.DecN(ShopJson.At(f, "kg")); if (per.HasValue && per.Value > 0) z.Extra = per.Value * (Math.Ceiling(n.Kg.Value) - Math.Ceiling(d.Kg.Value)); }
            }
            o.Sig = (o.SizeUp ? n.Code : "") + "|" + (o.KgUp ? Math.Ceiling(n.Kg.Value).ToString(CultureInfo.InvariantCulture) : "") + "|" + (o.FeeUp ? n.Fee.Value.ToString("0.##", CultureInfo.InvariantCulture) : "");
            return o;
        }

        // the company said something of the parcel (src: hook / ask / sheet). Under the shipment's lock (Apply). null = nothing to compare;
        // quiet: a statement's rows, told together afterwards (SizeSheet)
        class SizeSaid { public bool Diff, Fresh, Known; public SizeRow Row; public CarrierShip Ship; }
        static SizeSaid SizeSeen(SqlConnection c, int storeId, long shipId, CarrierSize n, string src, bool quiet = false)
        {
            if (n == null || !n.Any) return null;
            var x = ById(c, storeId, shipId); if (x == null || !(x.Source == "shop" || Outer(x.Source))) return null;
            var z = SizeGet(c, shipId) ?? new SizeRow { Id = shipId, StoreId = storeId };
            // still with the merchant: what the company holds is what they wrote (fills only what the declaration hasn't)
            if (x.State == "live" && !x.Picked && src != "sheet")
            {
                if (z.Decl.Code.Length == 0 && n.Code.Length > 0) { z.Decl.Code = n.Code; z.Decl.Label = n.Label; }
                if (!z.Decl.Kg.HasValue && n.Kg.HasValue) z.Decl.Kg = n.Kg; if (!z.Decl.Fee.HasValue && n.Fee.HasValue) z.Decl.Fee = n.Fee;
                if (z.DeclFrom == null) z.DeclFrom = "first";
            }
            if (n.Code.Length > 0) { z.Now.Code = n.Code; z.Now.Label = n.Label; } if (n.Kg.HasValue) z.Now.Kg = n.Kg; if (n.Fee.HasValue) z.Now.Fee = n.Fee; z.NowFrom = src;
            var k = Link(c, storeId, x.Company); var m = Compare(z, k);
            bool fresh = m.Up && m.Sig != z.Told; if (fresh) { z.Told = m.Sig; z.ToldAt = DateTime.UtcNow; z.Hidden = false; }
            SizePut(c, z, true);
            if (fresh && !quiet && (k == null || k.B("szOn", true))) SizeTell(c, x, z);
            return new SizeSaid { Diff = m.Up, Fresh = fresh, Known = z.DeclFrom != null, Row = z, Ship = x };
        }

        // ---------- telling the owner ----------
        static void SizeWho(SqlConnection c, CarrierShip x, out string order, out string customer)
        {
            order = x.OrderName; customer = "";
            if (x.Source == "shop") { long oid; var o = long.TryParse(x.OrderId, NumberStyles.Integer, CultureInfo.InvariantCulture, out oid) ? ShopOrders.ById(c, x.StoreId, oid) : null; if (o != null) { order = o.NoText; customer = (o.Name ?? "").Trim(); } }
            else { var o = OrderOf(c, x); order = o.Name; customer = o.Customer ?? ""; }
            if (Regex.IsMatch(order ?? "", @"^\d+$")) order = "#" + order;
        }
        // the user's own words (2026-12-03): «⚠️ أوردر #1043 (أحمد محمد): إنت شحنته «Small»، وبوسطة سجّلته «Large». ده ممكن يزوّد عليك ...»
        static string SizeLine(SqlConnection c, CarrierShip x, SizeRow z)
        {
            string order, customer; SizeWho(c, x, out order, out customer); var co = Of(x.Company) == null ? x.Company : Of(x.Company).Name;
            string head = "⚠️ أوردر " + order + (customer.Length > 0 ? " (" + customer + ")" : "") + ": ", what, noun = null;
            if (z.Kind == "size") { what = "إنت شحنته «" + Lbl(z.Decl) + "»، و" + co + " سجّلته «" + Lbl(z.Now) + "»."; noun = "الحجم"; }
            else if (z.Kind == "kg") { what = "إنت شحنته بوزن «" + KgText(z.Decl.Kg.Value) + "»، و" + co + " سجّلته «" + KgText(z.Now.Kg.Value) + "»."; noun = "الوزن"; }
            else what = "مصاريف شحنه عند " + co + " كانت " + ShopOrders.Money(z.Decl.Fee ?? 0) + " وبقت " + ShopOrders.Money(z.Now.Fee ?? 0) + ".";
            string cost = z.Kind == "fee" ? "" : z.Sure && z.Extra.HasValue ? " ده زوّد عليك مصاريف الشحن " + ShopOrders.Money(z.Extra.Value) + "." : z.Extra.HasValue ? " ده ممكن يزوّد عليك مصاريف الشحن حوالي " + ShopOrders.Money(z.Extra.Value) + "." : " ده ممكن يزوّد عليك مصاريف الشحن.";
            return head + what + cost + (noun == null ? " لو ده غلط، كلّم " : " لو " + noun + " ده غلط، كلّم ") + co + " واطلب مراجعته.";
        }
        static void SizeTell(SqlConnection c, CarrierShip x, SizeRow z)
        {
            var text = SizeLine(c, x, z) + (string.IsNullOrEmpty(x.Tracking) ? "" : "\nرقم التتبع: " + x.Tracking); var idem = "sb-ship-size-" + x.Id + "-" + Regex.Replace(z.Told ?? "", @"[^\w]", "_");
            if (x.Source == "shop") ShopHooks.Tell(x.StoreId, "ship", text, idem, StoreEvents.OrderRoute(x.OrderId)); else OuterTell(x.StoreId, x, text, idem);
        }

        // ---------- the round (Carriers.Run): a parcel the company has had for a day, and a finished one once more ----------
        // Only parcels whose declared size is known: the regular asking doesn't reach a finished one, nor J&T's after its first notification.
        static async Task SizeRun(CancellationToken ct, DateTime until)
        {
            var due = new List<Tuple<long, bool>>();
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, @"SELECT TOP 30 s.Id, CASE WHEN s.State='done' THEN 1 ELSE 0 END FROM dbo.ShipSizes z JOIN dbo.Shipments s ON s.Id=z.ShipmentId JOIN dbo.Carriers k ON k.StoreId=s.StoreId AND k.Company=s.Company
                WHERE s.Tracking IS NOT NULL AND s.Source IN ('shop','shopify','eo','wc') AND (z.DeclCode IS NOT NULL OR z.DeclKg IS NOT NULL OR z.DeclFee IS NOT NULL) AND z.Final=0
                  AND (k.LastErrorAt IS NULL OR k.LastErrorAt<DATEADD(HOUR,-1,SYSUTCDATETIME())) AND ISNULL(z.AskedAt,'2000-01-01')<DATEADD(HOUR,-20,SYSUTCDATETIME())
                  AND ((s.State='done' AND s.DoneAt>DATEADD(DAY,-10,SYSUTCDATETIME())) OR (s.State='live' AND ISNULL(s.Ours,'made')<>'made' AND ISNULL(z.SeenAt,'2000-01-01')<DATEADD(HOUR,-20,SYSUTCDATETIME())))
                ORDER BY ISNULL(z.AskedAt,'2000-01-01')"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) due.Add(Tuple.Create(Convert.ToInt64(r[0]), Convert.ToInt32(r[1]) == 1));
            if (due.Count == 0) return;
            var l = new List<CarrierShip>();
            using (var c = Db.Open())
                foreach (var d in due)   // claimed: two runs never ask twice; a finished one is asked once
                    if (Num(c, "UPDATE dbo.ShipSizes SET AskedAt=SYSUTCDATETIME(), Final=CASE WHEN @f=1 THEN 1 ELSE Final END WHERE ShipmentId=@i AND ISNULL(AskedAt,'2000-01-01')<DATEADD(HOUR,-20,SYSUTCDATETIME()); SELECT @@ROWCOUNT", "@f", d.Item2 ? 1 : 0, "@i", d.Item1) > 0)
                        l.AddRange(Ships(c, 1, "Id=@i", "@i", d.Item1));
            foreach (var g in l.GroupBy(x => x.StoreId + "|" + x.Company))
            {
                var co = Of(g.First().Company); CarrierLink k; using (var c = Db.Open()) k = Link(c, g.First().StoreId, co.Id); if (k == null || string.IsNullOrEmpty(k.Key)) continue;
                foreach (var part in g.Select((x, i) => new { x, i }).GroupBy(y => y.i / co.PollBatch).Select(y => y.Select(q => q.x).ToList()))
                {
                    if (ct.IsCancellationRequested || DateTime.UtcNow > until) return;
                    try { await Ask(k, part); } catch (CarrierException ex) { if (ex.BadKey) { using (var c = Db.Open()) Fault(c, k, ex.Message); break; } if (ex.Down || ex.Code == "busy") break; } catch (Exception ex) { Log.Error(ex); }
                }
            }
        }

        // ---------- what the owner's lists show ----------
        static List<Dictionary<string, object>> SizeRows(SqlConnection c, int storeId, List<Dictionary<string, object>> rows) { SizeFill(c, storeId, rows); return rows; }
        // the shipments lists' rows (ShipJson dictionaries, by «id»): a company that wrote one down bigger gets «size»
        internal static void SizeFill(SqlConnection c, int storeId, IList<Dictionary<string, object>> rows)
        {
            try
            {
                var ids = rows.Select(d => Convert.ToInt64(d["id"])).ToList(); if (ids.Count == 0 || !Shops.Ready) return; var by = new Dictionary<long, SizeRow>();
                using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.ShipSizes WHERE StoreId=@s AND Diff=1 AND Hidden=0 AND ShipmentId IN (" + string.Join(",", ids) + ")", "@s", storeId)) using (var r = cmd.ExecuteReader()) while (r.Read()) { var z = SizeRead(r); by[z.Id] = z; }
                foreach (var d in rows) { SizeRow z; if (by.TryGetValue(Convert.ToInt64(d["id"]), out z)) d["size"] = SizeBrief(z); }
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        static Dictionary<string, object> SizeBrief(SizeRow z)
        {
            Func<CarrierSize, string> t = s => z.Kind == "size" ? Lbl(s) : z.Kind == "kg" ? (s.Kg.HasValue ? KgText(s.Kg.Value) : "") : s.Fee.HasValue ? ShopOrders.Money(s.Fee.Value) : "";
            return D("kind", z.Kind ?? "", "decl", t(z.Decl), "now", t(z.Now), "extra", z.Extra, "sure", z.Sure);
        }
        static Dictionary<string, object> SizeJson(SqlConnection c, CarrierShip x, SizeRow z)
        {
            string order, customer; SizeWho(c, x, out order, out customer); var d = SizeBrief(z);
            d["id"] = x.Id; d["order"] = x.OrderId; d["name"] = order; d["customer"] = customer; d["c"] = x.Company; d["cName"] = Of(x.Company) == null ? x.Company : Of(x.Company).Name; d["tracking"] = x.Tracking ?? "";
            d["src"] = x.Source; d["from"] = z.NowFrom ?? ""; d["at"] = Iso(z.ToldAt); d["text"] = SizeLine(c, x, z);
            return d;
        }
        // the page: each linked company's switch and prices, the parcels written down bigger (newest first), and how many were checked
        internal static Dictionary<string, object> SizePage(SqlConnection c, StoreInfo s, string src)
        {
            src = src == "shop" || src == "shopify" || src == "eo" || src == "wc" ? src : "";
            var links = Links(c, s.Id).Where(k => Of(k.Company).Closed(c) == null).Select(k => D("id", k.Company, "name", Of(k.Company).Name, "kind", k.Company == "bosta" || k.Company == "shipblu" ? "size" : "kg",
                "on", k.B("szOn", true), "fees", ShopJson.Sub(k.Set, "szFees"), "steps", k.Company == "bosta" ? new[] { "S", "M", "L", "LB", "HB" } : k.Company == "shipblu" ? new[] { "S", "M", "L", "XL" } : new string[0])).ToArray();
            var rows = new List<Tuple<SizeRow, CarrierShip>>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP 60 z.*, s.* FROM dbo.ShipSizes z JOIN dbo.Shipments s ON s.Id=z.ShipmentId WHERE z.StoreId=@s AND z.Diff=1 AND z.Hidden=0 AND (@src='' OR s.Source=@src) ORDER BY z.ToldAt DESC", "@s", s.Id, "@src", src))
            using (var r = cmd.ExecuteReader()) while (r.Read()) rows.Add(Tuple.Create(SizeRead(r), ReadShip(r)));
            int seen = Num(c, "SELECT COUNT(*) FROM dbo.ShipSizes z JOIN dbo.Shipments s ON s.Id=z.ShipmentId WHERE z.StoreId=@s AND z.SeenAt IS NOT NULL AND z.DeclFrom IS NOT NULL AND (@src='' OR s.Source=@src)", "@s", s.Id, "@src", src);
            return D("ok", true, "links", links, "list", rows.Select(t => SizeJson(c, t.Item2, t.Item1)).ToArray(), "checked", seen, "names", Steps.ToDictionary(x => x, x => SizeLabel("bosta", x)));
        }
        internal static void SizeSet(SqlConnection c, StoreInfo s, Dictionary<string, object> b)
        {
            var co = Of(Str(b, "c", 10)); var k = co == null ? null : Link(c, s.Id, co.Id); if (k == null) throw new ShopException("link", "اربط الشركة الأول.");
            object v; if (b.TryGetValue("on", out v) && v is bool) k.Set["szOn"] = (bool)v;
            var f = ShopJson.At(b, "fees") as Dictionary<string, object>;
            if (f != null)
            {
                var o = new Dictionary<string, object>();
                foreach (var key in Steps.Concat(new[] { "kg" })) { var n = ShopJson.DecN(ShopJson.At(f, key)); if (n.HasValue && n.Value > 0 && n.Value <= 100000) o[key] = Math.Round(n.Value, 2); }
                k.Set["szFees"] = o;
            }
            Exec(c, "UPDATE dbo.Carriers SET Defaults=@d WHERE StoreId=@s AND Company=@c", "@d", ShopJson.Write(k.Set), "@s", s.Id, "@c", co.Id);
        }

        // ---------- «ارفع كشف الحساب»: the company's statement, Excel or CSV ----------
        static readonly Regex HTrack = new Regex(@"tracking|awb|waybill|bill ?code|airway|رقم الشحن|رقم التتبع|بوليص", RegexOptions.IgnoreCase);
        static readonly Regex HRef = new Regex(@"reference|business ?ref|merchant ?order|رقم الأوردر|رقم الاوردر|رقم الطلب|المرجع", RegexOptions.IgnoreCase);
        static readonly Regex HSize = new Regex(@"\bsize\b|package ?type|الحجم|حجم|المقاس|نوع الشحن|نوع الطرد", RegexOptions.IgnoreCase);
        static readonly Regex HKg = new Regex(@"weight|وزن|\bkg\b|كجم|كيلو", RegexOptions.IgnoreCase);
        static readonly Regex HKgBest = new Regex(@"charge|billed|actual|final|فعلي|المحسوب|النهائي", RegexOptions.IgnoreCase);
        static readonly Regex HFee = new Regex(@"fee|cost|charge|price|مصاريف|رسوم|تكلف|سعر|shipping|delivery|الشحن", RegexOptions.IgnoreCase);
        static readonly Regex HFeeNot = new Regex(@"\bcod\b|collect|cash|تحصيل|كاش|value|قيمة|المبلغ|amount|weight|وزن|date|تاريخ|status|حالة|phone|موبايل|address|عنوان|name|اسم|tracking|بوليص|رقم|type|نوع|size|حجم|city|مدينة|zone|منطقة", RegexOptions.IgnoreCase);
        static readonly Regex HFeeBest = new Regex(@"(shipping|delivery|shipment) ?(fees?|cost|price|charges?)|total ?fees?|(مصاريف|رسوم|تكلفة|سعر) الشحن|(إجمالي|اجمالي) (المصاريف|الرسوم)", RegexOptions.IgnoreCase);
        static string Key(string v) { return Regex.Replace(ShopifyAdmin.ToLatinDigits(v ?? ""), "[^0-9A-Za-z]", "").ToUpperInvariant(); }
        static decimal? Money(string raw)
        {
            var t = Regex.Replace(ShopifyAdmin.ToLatinDigits(raw ?? "").Replace("٬", "").Replace("٫", "."), @"[^\d.,]", "").Trim('.', ',');
            if (t.IndexOf(',') >= 0 && t.IndexOf('.') < 0 && Regex.IsMatch(t, @",\d{1,2}$")) t = t.Replace(',', '.'); t = t.Replace(",", "");
            decimal d; return decimal.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out d) && d > 0 && d < 1000000 ? d : (decimal?)null;
        }
        internal static Dictionary<string, object> SizeSheet(SqlConnection c, StoreInfo s, byte[] data, string ext, string src)
        {
            List<string[]> rows;
            try { rows = ext == ".xlsx" ? Crm.Sheet(data) : Crm.Csv(Extract.PlainText(data)); } catch (Exception) { throw new ShopException("bad", "الملف مش بيتقري. احفظه Excel (xlsx) أو CSV وجرّب تاني."); }
            // the store's parcels of the last four months, by their number and by our reference
            var known = new Dictionary<string, CarrierShip>();
            foreach (var x in Ships(c, 0, "StoreId=@s AND Source IN ('shop','shopify','eo','wc') AND Tracking IS NOT NULL AND CreatedAt>DATEADD(DAY,-120,SYSUTCDATETIME()) AND (@src='' OR Source=@src) ORDER BY Id", "@s", s.Id, "@src", src == "shop" || src == "shopify" || src == "eo" ? src : ""))
            { known[Key(x.Tracking)] = x; if (x.Source == "shop") known[Key(x.Ref)] = x; }
            if (known.Count == 0) throw new ShopException("none", "لسه مفيش شحنات بنتابعها عندك، فمش هنعرف نقارن الكشف بحاجة.");
            // the head: the row (of the first 15) that names the most of what's looked for
            int head = -1, best = 0;
            for (int i = 0; i < Math.Min(15, rows.Count); i++)
            {
                int n = rows[i].Count(v => !string.IsNullOrWhiteSpace(v) && (HSize.IsMatch(v) || HKg.IsMatch(v) || HTrack.IsMatch(v) || (HFee.IsMatch(v) && !HFeeNot.IsMatch(v))));
                if (n > best) { best = n; head = i; }
            }
            if (head < 0) throw new ShopException("head", "مالقيناش في الملف أسامي الأعمدة. لازم يبقى فيه عمود لرقم الشحنة، وعمود للحجم أو الوزن أو المصاريف.");
            var h = rows[head].Select(v => (v ?? "").Trim()).ToArray();
            Func<Regex, Regex, Regex, int> col = (want, not, better) =>
            {
                int at = -1; for (int j = 0; j < h.Length; j++) if (want.IsMatch(h[j]) && (not == null || !not.IsMatch(h[j]))) { if (at < 0) at = j; if (better != null && better.IsMatch(h[j])) return j; }
                return at;
            };
            int cSize = col(HSize, HKg, null), cKg = col(HKg, null, HKgBest), cFee = col(HFee, HFeeNot, HFeeBest);
            if (cSize < 0 && cKg < 0 && cFee < 0) throw new ShopException("cols", "مالقيناش في الملف عمود للحجم أو الوزن أو مصاريف الشحن.");
            // the parcel's number: the column whose cells are the store's parcels most often
            var data2 = rows.Skip(head + 1).Where(r => r.Any(v => !string.IsNullOrWhiteSpace(v))).Take(Crm.MaxImport).ToList(); int cTrack = -1, hits = 0;
            int width = data2.Count == 0 ? 0 : data2.Max(r => r.Length);
            for (int j = 0; j < Math.Max(width, h.Length); j++) { int n = data2.Count(r => j < r.Length && known.ContainsKey(Key(r[j]))); if (n > hits || (n == hits && n > 0 && j < h.Length && HTrack.IsMatch(h[j]))) { hits = n; cTrack = j; } }
            if (cTrack < 0 || hits == 0) throw new ShopException("match", "مالقيناش في الكشف أي رقم شحنة من الشحنات اللي بنتابعها عندك. اتأكد إنه كشف الشركة اللي ربطتها هنا.");
            Func<string[], int, string> cell = (r, j) => j >= 0 && j < r.Length ? (r[j] ?? "").Trim() : "";
            int matched = 0, compared = 0, other = 0; var diffs = new List<SizeSaid>(); var seen = new HashSet<long>();
            foreach (var r in data2)
            {
                CarrierShip x; if (!known.TryGetValue(Key(cell(r, cTrack)), out x)) { if (cell(r, cTrack).Length > 0) other++; continue; }
                if (!seen.Add(x.Id)) continue; matched++;
                var z = SizeOf(x.Company, SizeCode(x.Company, cell(r, cSize)), cKg < 0 ? null : ShopJson.DecN(ShopifyAdmin.ToLatinDigits(cell(r, cKg)).Replace(",", ".")), cFee < 0 ? null : Money(cell(r, cFee)));
                if (z != null && z.Kg.HasValue && (z.Kg.Value <= 0 || z.Kg.Value > 500)) z.Kg = null;
                if (z == null || !z.Any) continue;
                SizeSaid said; if (!Lock(c, x.Id)) continue;
                try { said = SizeSeen(c, s.Id, x.Id, z, "sheet", true); } finally { Unlock(c, x.Id); }
                if (said == null) continue; if (said.Known) compared++; if (said.Diff) diffs.Add(said);
            }
            // the new ones in one WhatsApp message (each its own line, as when the company says it), on the switches of their companies
            var fresh = diffs.Where(d => d.Fresh).Where(d => { var k = Link(c, s.Id, d.Ship.Company); return k == null || k.B("szOn", true); }).ToList();
            if (fresh.Count > 0)
            {
                var text = "📏 *راجعنا كشف حساب شركة الشحن*\nلقينا " + (fresh.Count == 1 ? "شحنة واحدة" : fresh.Count == 2 ? "شحنتين" : fresh.Count + (fresh.Count <= 10 ? " شحنات" : " شحنة")) + " اتسجّلت أكبر من اللي بعته:\n\n" +
                    string.Join("\n\n", fresh.Take(8).Select(d => SizeLine(c, d.Ship, d.Row) + (string.IsNullOrEmpty(d.Ship.Tracking) ? "" : "\nرقم التتبع: " + d.Ship.Tracking))) + (fresh.Count > 8 ? "\n\nوالباقي في «📏 حجم الشحنات»." : "");
                var idem = "sb-ship-sheet-" + s.Id + "-" + DateTime.UtcNow.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture); var x0 = fresh[0].Ship;
                if (fresh.Any(d => d.Ship.Source == "shop")) ShopHooks.Tell(s.Id, "ship", text, idem); else OuterTellStore(s.Id, x0.Company, text, idem, x0.Source == "shopify" ? "/m/shopify?tab=ship" : x0.Source == "wc" ? "/m/woocommerce?tab=ship" : "/m/easyorders?tab=ship");
            }
            return D("ok", true, "rows", data2.Count, "matched", matched, "compared", compared, "other", other, "told", fresh.Count,
                "cols", D("size", cSize >= 0, "kg", cKg >= 0, "fee", cFee >= 0), "list", diffs.Select(d => SizeJson(c, d.Ship, d.Row)).ToArray());
        }
    }

    // api/ship-size.ashx: «📏 حجم الشحنات» for the owner (web and app), «متجري» and Shopify / EasyOrders alike
    public class CarrierSizeHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response; res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }
                    if (!Shops.Ready || !Carriers.On(c, s) || (Shops.ByStore(c, s.Id) == null && !Carriers.OuterOn(c, s))) { Web.Error(res, 403, "not_open", "حجم الشحنات بيشتغل مع شركات الشحن: اربط شركة الأول."); return; }
                    string src = req.QueryString["src"] ?? "";
                    if (req.HttpMethod == "GET")
                    {
                        if (!Web.Allow("ship-size-get:" + s.Id, 1500, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "طلبات كتير، استنى شوية."); return; }
                        Web.Json(res, 200, Carriers.SizePage(c, s, src)); return;
                    }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    if (!Web.Allow("ship-size-post:" + s.Id, 300, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "تعديلات كتير، استنى شوية وجرّب تاني."); return; }
                    if (req.Files.Count > 0)
                    {
                        var f = req.Files[0]; string ext = Path.GetExtension(f.FileName ?? "").ToLowerInvariant();
                        if (ext == ".xls") throw new ShopException("old_excel", "الملف ده Excel قديم (.xls). افتحه واحفظه .xlsx أو CSV، وارفعه تاني.");
                        if (ext != ".xlsx" && ext != ".csv" && ext != ".txt") throw new ShopException("type", "ارفع كشف الحساب Excel (.xlsx) أو CSV.");
                        if (f.ContentLength == 0 || f.ContentLength > 5 * 1024 * 1024) throw new ShopException("big", "الملف فاضي أو أكبر من 5 ميجا.");
                        if (!Web.Allow("ship-size-sheet:" + s.Id, 20, TimeSpan.FromHours(1))) throw new ShopException("too_many", "رفعت ملفات كتير في ساعة. استنى شوية.");
                        byte[] data; using (var ms = new MemoryStream()) { f.InputStream.CopyTo(ms); data = ms.ToArray(); }
                        Web.Json(res, 200, Carriers.SizeSheet(c, s, data, ext, req.Form["src"] ?? src)); return;
                    }
                    var b = Web.Body(req, 20000); var a = ShopJson.Str(ShopJson.At(b, "a"), 20);
                    if (a == "set") { Carriers.SizeSet(c, s, b); Web.Json(res, 200, Carriers.SizePage(c, s, ShopJson.Str(ShopJson.At(b, "src"), 10))); return; }
                    if (a == "hide")
                    {
                        long id; long.TryParse(ShopJson.Str(ShopJson.At(b, "id"), 20), out id);
                        Carriers.Exec(c, "UPDATE dbo.ShipSizes SET Hidden=1 WHERE StoreId=@s AND ShipmentId=@i", "@s", s.Id, "@i", id);
                        Web.Json(res, 200, Carriers.SizePage(c, s, ShopJson.Str(ShopJson.At(b, "src"), 10))); return;
                    }
                    Web.Error(res, 400, "bad_request");
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (ShopException ex) { Web.Json(res, 400, new Dictionary<string, object> { { "error", ex.Code }, { "message", ex.Message } }); }
            catch (Exception ex) { Log.Error(ex); if (!res.HeadersWritten) Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }
    }
}
