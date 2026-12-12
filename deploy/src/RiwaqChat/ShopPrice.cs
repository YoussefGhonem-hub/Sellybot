// Prices: offers, coupons, shipping, and the cart's sum. Worked out here only, from the rows in the database; never by the browser or
// the assistant. Offer types (ShopOffers.Type, Rule):
//   auto  {kind: pct|amt, value, scope}                  the product's own price goes down while the offer runs
//   bxgy  {buy, get, pct (100 = free), max, scope}       buy 2 and the third at half price: the cheapest pieces get it
//   qty   {tiers: [{q, pct}], scope}                     the more of one product, the cheaper the piece
//   ship  {over, govs}                                   free shipping above an amount and/or to these governorates
//   pack  {price, scope: {prods}}                        these products together (one of each) for one price, as many times as the cart has them
//   gift  {over, gift: product}                          the product is added free when the cart reaches the amount
//   up    {kind, value, over, scope}                     «ضيف ده بـ ...»: one piece of these at a lower price when the rest of the cart reaches the amount
// scope: {all} or {cats: [..]} (a category covers its sub-categories) or {prods: [..]}, and {not: [..]} products left out.
// Offers never add up unless the owner allows it (Settings.stack): a product whose price is already down takes no second offer, each
// line takes the one offer that saves most, and a coupon either covers the products without an offer or replaces the offers,
// whichever is better for the customer. Free shipping is not counted as a discount here.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;

namespace RiwaqChat
{
    public class ShopLine
    {
        public int VariantId, Qty; public string Extra;
        public ShopProd P; public ShopVar V;
        public decimal Full, Unit, Disc;            // list price, price after the product's own offer, discount on the whole line from cart offers and the coupon
        public decimal? Old; public ShopOffer Auto; public string Err; public int Max, Gift;   // Gift = the offer that gives it
        public decimal Sum { get { return Unit * Qty; } }
        public decimal Net { get { return Sum - Disc; } }
    }

    // how the customer pays and receives: part of the sum
    public class ShopHow { public string Pay = "cod"; public bool Gift; public string Branch, Carrier; public ShopRewIn Rw; }   // Carrier: «الزبون يختار شركة الشحن» (ShopShipPick)
    public class ShopFee { public string Kind, Name, NameEn; public decimal Amount; }
    public class ShopApplied { public int Id; public string Name, NameEn; public decimal Amount; }

    public class ShopQuote
    {
        public List<ShopLine> Lines = new List<ShopLine>(); public decimal Items, Sub, Discount, CouponOff, Ship, ShipFull, Total, FreeLeft, FreeOver, Min; public bool FreeShip, Deliver = true, CouponUsed, Ask;   // Ask: «بيتحدد مع التأكيد», the shipping is not in the total (ShopPrice.Ask)
        public List<ShopFee> Fees = new List<ShopFee>(); public decimal Deposit; public string Pay = "cod", Branch;
        public decimal FeesSum { get { return Fees.Sum(f => f.Amount); } }
        public string Coupon, CouponErr, Days, Stop; public int CouponId; public List<ShopApplied> Offers = new List<ShopApplied>(); public bool Bad { get { return Lines.Any(l => l.Err != null) || Stop != null; } }
        public ShopRewQ Rw;   // gift card, points, a friend's gift (ShopRew.cs)
        public Dictionary<string, object> Cat;   // pre-orders in the cart, branches that don't hold it (ShopGoods.cs)
        public List<ShopShipPick.Way> Ways; public string Car; public bool CarOk;   // «الزبون يختار شركة الشحن»: the ways, the one counted, whether the customer chose it
    }

    public class ShopCoupon { public int Id; public string Code, Type, ScopeJson, Who; public decimal Value; public decimal? MaxOff, MinSub; public DateTime? StartsAt, EndsAt; public int? MaxUses, PerPhone; public bool FirstOnly, PopupPhone, Active, Popup; public int Uses; }

    public static class ShopPrice
    {
        static decimal Round(decimal v) { return Math.Max(0, Math.Round(v, 0, MidpointRounding.AwayFromZero)); }
        static string Money(decimal v) { return v.ToString(v == Math.Floor(v) ? "#,0" : "#,0.##", CultureInfo.InvariantCulture) + " ج.م"; }

        // one piece's price now; old = the price it's struck from (null = none); of = the offer that made it
        public static decimal Unit(ShopData d, ShopProd p, ShopVar v, DateTime now, out decimal? old, out ShopOffer of)
        {
            decimal list = p.PriceOf(v); of = null; old = p.OldOf(v);
            decimal best = list;
            foreach (var o in d.Offers)
            {
                if (o.Type != "auto" || !o.Running(now) || !o.Covers(p, d)) continue;
                var val = ShopJson.Dec(ShopJson.At(o.Rule, "value"));
                if (val <= 0) continue;
                decimal x = ShopJson.Str(ShopJson.At(o.Rule, "kind")) == "amt" ? list - val : list * (1 - Math.Min(95, val) / 100m);
                x = x < list ? Round(x) : list;
                if (x < best && x > 0) { best = x; of = o; }
            }
            if (of != null && (!old.HasValue || old.Value < list)) old = list;
            if (old.HasValue && old.Value <= best) old = null;
            return best;
        }

        // ---------- shipping ----------
        // «بيتحدد مع التأكيد» (ship.mode "ask", 2026-12-12): the store shows no fee; the owner tells the customer when confirming and may write it into the order
        public static bool Ask(Shop sh) { return sh != null && ShopJson.Str(ShopJson.At(ShopJson.Sub(sh.Settings, "ship"), "mode")) == "ask"; }
        public static decimal? ShipFee(ShopData d, int gov, out string days, out bool off, out decimal min)
        {
            var sh = ShopJson.Sub(d.Row.Settings, "ship"); days = ShopJson.Str(ShopJson.At(sh, "days"), 30); off = false; min = ShopJson.Dec(ShopJson.At(ShopJson.Sub(d.Row.Settings, "order"), "min"));
            var fee = Ask(d.Row) ? 0 : ShopJson.Dec(ShopJson.At(sh, "fee"));
            ShopZone z;
            if (gov > 0 && d.Zones.TryGetValue(gov, out z))
            {
                off = z.Off;
                if (!string.IsNullOrEmpty(z.Days)) days = z.Days;
                if (z.MinSub.HasValue && z.MinSub.Value > min) min = z.MinSub.Value;
                if (ShopJson.Str(ShopJson.At(sh, "mode")) == "zones" && z.Fee.HasValue) fee = z.Fee.Value;
            }
            return fee;
        }

        // ---------- the cart's sum ----------
        // gov 0 = not chosen yet (no shipping in the sum, only «فاضلك كام على الشحن المجاني»)
        public static ShopQuote Quote(SqlConnection c, ShopData d, List<ShopLine> lines, string coupon, int gov, string phone, DateTime now, bool checkStock = true, ShopHow how = null, string city = null)
        {
            var q = new ShopQuote();
            var set = d.Row.Settings;
            bool stack = ShopJson.Bool(ShopJson.At(set, "stack"));
            int maxQty = Math.Max(1, ShopJson.Int(ShopJson.At(ShopJson.Sub(set, "order"), "maxQty"), 20));
            foreach (var g in lines.Where(l => l.Qty > 0).GroupBy(l => l.VariantId + "|" + (l.Extra ?? "")).Take(Shops.MaxLines))
            {
                var l = g.First(); l.Qty = Math.Min(999, g.Sum(x => x.Qty)); l.Disc = 0; l.Err = null;
                ShopVar v; if (!d.Vars.TryGetValue(l.VariantId, out v)) { l.Err = "gone"; q.Lines.Add(l); continue; }
                l.V = v; l.P = d.ById[v.ProductId];
                l.Full = l.P.PriceOf(v); l.Unit = Unit(d, l.P, v, now, out l.Old, out l.Auto);
                q.Lines.Add(l);
            }
            // what can be bought: hidden, sold out, more than there is, under the least quantity
            foreach (var l in q.Lines.Where(x => x.P != null))
            {
                if (l.P.Status != "active" || !l.V.Active) { l.Err = "gone"; continue; }
                int same = q.Lines.Where(x => x.VariantId == l.VariantId).Sum(x => x.Qty), ofProduct = q.Lines.Where(x => x.P == l.P).Sum(x => x.Qty);
                int cap = l.P.MaxQty ?? maxQty;
                l.Max = l.P.Track && l.P.OutMode != "order" ? Math.Min(cap, Math.Max(0, l.V.Stock)) : cap;
                if (!checkStock) continue;
                if (l.Max == 0) l.Err = "out";
                else if (l.P.Track && l.P.OutMode != "order" && same > l.V.Stock) l.Err = "stock";
                else if (ofProduct > cap) l.Err = "max";
                else if (ofProduct < l.P.MinQty) l.Err = "min";
            }
            ShopGoods.Quote(c, d, q, how, checkStock);
            var ok = q.Lines.Where(l => l.P != null && l.Err != "gone" && l.Err != "out").ToList();
            q.Items = ok.Sum(l => l.Qty);

            // the offers (A), and the list prices with the coupon alone (B): the better one for the customer
            ShopCoupon cp = null;
            if (!string.IsNullOrWhiteSpace(coupon))
            {
                cp = FindCoupon(c, d.Row.StoreId, coupon);
                q.CouponErr = cp == null ? "الكود ده مش موجود." : CouponProblem(c, d, cp, phone, now);
                if (q.CouponErr != null) cp = null;
            }
            var applied = CartOffers(d, ok, stack, now);
            decimal offerOff = applied.Sum(a => a.Amount);
            decimal sub = ok.Sum(l => l.Sum);
            if (cp != null)
            {
                if (cp.Type == "ship") { if (cp.MinSub.HasValue && sub - offerOff < cp.MinSub.Value) q.CouponErr = "الكود ده للطلبات من " + Money(cp.MinSub.Value) + "."; else { q.Coupon = cp.Code; q.CouponId = cp.Id; q.CouponUsed = true; } }
                else
                {
                    decimal onFree = CouponOff(d, cp, ok, stack ? (Func<ShopLine, bool>)(l => true) : (l => l.Auto == null && l.Disc == 0), l => l.Net, sub - offerOff);
                    decimal full = ok.Sum(l => l.Full * l.Qty);
                    decimal alone = stack ? 0 : CouponOff(d, cp, ok, l => true, l => l.Full * l.Qty, full);
                    if (onFree <= 0 && alone <= 0)
                        q.CouponErr = cp.MinSub.HasValue && sub - offerOff < cp.MinSub.Value ? "الكود ده للطلبات من " + Money(cp.MinSub.Value) + "." : "الكود ده مش على المنتجات اللي في السلة، أو عليها عرض أحسن منه.";
                    else if (!stack && full - alone < sub - offerOff - onFree)
                    {
                        // the coupon replaces the offers
                        foreach (var l in ok) { l.Unit = l.Full; l.Auto = null; l.Disc = 0; l.Old = l.P.OldOf(l.V); if (l.Old.HasValue && l.Old.Value <= l.Unit) l.Old = null; }
                        applied.Clear(); offerOff = 0; sub = full;
                        Spread(ok.Where(l => InScope(d, cp, l.P)).ToList(), alone, l => l.Full * l.Qty);
                        q.CouponOff = alone; q.Coupon = cp.Code; q.CouponId = cp.Id; q.CouponUsed = true;
                    }
                    else if (onFree > 0)
                    {
                        Spread(ok.Where(l => InScope(d, cp, l.P) && (stack || (l.Auto == null && l.Disc == 0))).ToList(), onFree, l => l.Net);
                        q.CouponOff = onFree; q.Coupon = cp.Code; q.CouponId = cp.Id; q.CouponUsed = true;
                    }
                    else q.CouponErr = "عندك عرض أحسن من الكود، فحسبناه ليك.";
                }
            }
            // the products' own offers, for the order and the result of each offer
            foreach (var g in ok.Where(l => l.Auto != null).GroupBy(l => l.Auto))
                applied.Insert(0, new ShopApplied { Id = g.Key.Id, Name = g.Key.Name, NameEn = g.Key.NameEn, Amount = 0 });
            q.Offers = applied; q.Sub = sub; q.Discount = offerOff + q.CouponOff;
            decimal after = q.Sub - q.Discount;
            // a gift with the order: a line that costs nothing, as long as there is one of it
            foreach (var g in d.Offers.Where(o => o.Type == "gift" && o.Running(now)).OrderByDescending(o => ShopJson.Dec(ShopJson.At(o.Rule, "over"))).Take(1 + (stack ? 5 : 0)).Where(o => ok.Count > 0 && after >= ShopJson.Dec(ShopJson.At(o.Rule, "over"))).ToList())
            {
                ShopProd gp; if (!d.ById.TryGetValue(ShopJson.Int(ShopJson.At(g.Rule, "gift")), out gp)) continue; var gv = gp.Vars.FirstOrDefault(gp.Can); if (gv == null) continue;
                if (gp.Track && gp.OutMode != "order" && gv.Stock <= q.Lines.Where(l => l.VariantId == gv.Id).Sum(l => l.Qty)) continue;
                q.Lines.Add(new ShopLine { VariantId = gv.Id, Qty = 1, P = gp, V = gv, Gift = g.Id, Extra = "هدية العرض", Max = 1 }); applied.Add(new ShopApplied { Id = g.Id, Name = g.Name, NameEn = g.NameEn, Amount = 0 });
            }

            // shipping
            string days; bool off; decimal min;
            var fee = ShipFee(d, gov, out days, out off, out min) ?? 0;
            fee = ShopShipRate.Fee(c, d, gov, city, q.Lines, fee);   // a city of its own, the kilos above what the fee includes (off: as it was)
            q.Days = days; q.Min = min; q.Deliver = !off; q.ShipFull = fee;
            decimal over = FreeOver(d, gov, now);
            q.FreeOver = over;
            q.FreeShip = (over >= 0 && after >= over && ok.Count > 0) || (cp != null && cp.Type == "ship" && q.CouponUsed);
            q.FreeLeft = over > 0 && !q.FreeShip ? over - after : 0;
            q.Ship = gov > 0 && !q.FreeShip ? fee : 0;
            bool ask = Ask(d.Row) && !q.FreeShip; q.Ask = ask; if (ask) { q.Ship = 0; q.ShipFull = 0; }
            if (!ask) ShopShipPick.Quote(c, d, q, how, gov, city, fee, days, over, after, ok.Count > 0, cp != null && cp.Type == "ship" && q.CouponUsed);   // the customer picks the company: its fee and days (off: as it was)
            // taken from the shop: no delivery, wherever the customer lives
            if (how != null && !string.IsNullOrEmpty(how.Branch) && Branch(d.Row, how.Branch) != null) { q.Branch = how.Branch; q.Ship = 0; q.ShipFull = 0; q.FreeLeft = 0; off = false; q.Deliver = true; q.Days = ""; q.Ask = false; }
            if (how != null && ok.Count > 0)
            {
                var order = ShopJson.Sub(d.Row.Settings, "order"); q.Pay = PayWay(d.Row, how.Pay);
                var gift = ShopJson.Sub(order, "gift"); if (how.Gift && ShopJson.Bool(ShopJson.At(gift, "on"))) q.Fees.Add(new ShopFee { Kind = "gift", Name = "تغليف هدية", NameEn = "Gift wrap", Amount = ShopJson.Dec(ShopJson.At(gift, "price")) });
                var cod = ShopJson.Dec(ShopJson.At(order, "codFee")); if (q.Pay == "cod" && cod > 0 && q.Branch == null) q.Fees.Add(new ShopFee { Kind = "cod", Name = "رسوم الدفع عند الاستلام", NameEn = "Cash on delivery fee", Amount = cod });
            }
            ShopDigital.Quote(d, q, ok);   // digital lines only: no delivery
            after -= ShopRew.Off(c, d, q, how, phone, now, after);   // a friend's gift, a reward code, points
            q.Total = after + q.Ship + q.FeesSum;
            if (how != null) q.Deposit = DepositOf(c, d.Row, q, phone);
            ShopGoods.Paid(c, d, q, how);
            ShopRew.Pay(c, d, q, how, now);                          // a gift card pays part of what is left

            if (ok.Count == 0) q.Stop = "empty";
            else if (after < min) q.Stop = "min";
            else if (gov > 0 && off) q.Stop = "nodelivery";
            if (Vacation(d, now)) q.Stop = "vacation";
            return q;
        }

        // ---------- how it's paid ----------
        // «عربون أو تحويل»: the owner's own InstaPay / wallet / bank account; the money never passes through Sellybot
        public static readonly string[] Ways = { "insta", "vf", "bank" };
        public static List<Dictionary<string, object>> PayWays(Shop sh)
        {
            return ShopJson.List(ShopJson.At(ShopJson.Sub(sh.Settings, "pay"), "ways")).OfType<Dictionary<string, object>>().Where(w => ShopJson.Bool(ShopJson.At(w, "on")) && Ways.Contains(ShopJson.Str(ShopJson.At(w, "k"))) && ShopJson.Str(ShopJson.At(w, "to")).Length > 2).ToList();
        }
        public static bool Cod(Shop sh) { return ShopJson.Bool(ShopJson.At(ShopJson.Sub(sh.Settings, "pay"), "cod"), true) || (PayWays(sh).Count == 0 && !ShopCard.Has(sh, null)); }
        // the way asked for when the store has it, else the store's first
        public static string PayWay(Shop sh, string pay)
        {
            if (pay != "cod" && PayWays(sh).Any(w => ShopJson.Str(ShopJson.At(w, "k")) == pay)) return pay;
            if (ShopCard.Has(sh, pay)) return pay;   // card, wallet, installments (Paymob)
            return Cod(sh) ? "cod" : ShopJson.Str(ShopJson.At(PayWays(sh)[0], "k"));
        }
        // what has to be sent before the order is prepared: all of it for a transfer, a part of it for cash when the owner asks for one
        static decimal DepositOf(SqlConnection c, Shop sh, ShopQuote q, string phone)
        {
            if (q.Total <= 0 || q.Items == 0) return 0;
            if (q.Pay != "cod") return q.Total;
            var dp = ShopJson.Sub(ShopJson.Sub(sh.Settings, "pay"), "deposit"); if (!ShopJson.Bool(ShopJson.At(dp, "on")) || PayWays(sh).Count == 0) return 0;
            if (q.Total < ShopJson.Dec(ShopJson.At(dp, "over"))) return 0;
            if (ShopJson.Str(ShopJson.At(dp, "who")) == "new" && !string.IsNullOrEmpty(phone))
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.ShopOrders WHERE StoreId=@s AND Phone=@p AND Status='delivered'", "@s", sh.StoreId, "@p", phone)) if ((int)cmd.ExecuteScalar() > 0) return 0;
            decimal v = ShopJson.Dec(ShopJson.At(dp, "value")); v = ShopJson.Str(ShopJson.At(dp, "kind")) == "pct" ? Round(q.Total * Math.Min(100, v) / 100m) : v;
            return Math.Max(0, Math.Min(q.Total, v));
        }
        // ---------- the shop's own branches («استلام من المحل») ----------
        public static List<Dictionary<string, object>> Branches(Shop sh) { return ShopJson.List(ShopJson.At(sh.Settings, "branches")).OfType<Dictionary<string, object>>().ToList(); }
        public static Dictionary<string, object> Branch(Shop sh, string id) { return Branches(sh).FirstOrDefault(b => ShopJson.Str(ShopJson.At(b, "id")) == id && ShopJson.Bool(ShopJson.At(b, "pickup"))); }

        public static bool Vacation(ShopData d, DateTime now)
        {
            var va = ShopJson.Sub(d.Row.Settings, "vacation");
            if (!ShopJson.Bool(ShopJson.At(va, "on"))) return false;
            DateTime until; var t = ShopJson.Str(ShopJson.At(va, "until"), 10);
            return t.Length == 0 || !DateTime.TryParseExact(t, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out until) || now.AddHours(2).Date <= until;
        }

        // free shipping above this much (0 = always, -1 = never): the store's own rule, or the best running offer for the governorate
        public static decimal FreeOver(ShopData d, int gov, DateTime now)
        {
            var own = ShopJson.Dec(ShopJson.At(ShopJson.Sub(d.Row.Settings, "ship"), "freeOver")); decimal best = own > 0 ? own : -1;
            foreach (var o in d.Offers.Where(x => x.Type == "ship" && x.Running(now)))
            {
                var govs = ShopJson.List(ShopJson.At(o.Rule, "govs")).Select(x => ShopJson.Int(x)).ToList();
                if (govs.Count > 0 && !govs.Contains(gov)) continue;
                var over = Math.Max(0, ShopJson.Dec(ShopJson.At(o.Rule, "over")));
                if (best < 0 || over < best) best = over;
            }
            return best;
        }

        // ---------- cart offers (bxgy, qty): each line takes the offer that saves most ----------
        class Try { public ShopOffer O; public decimal Amount; public Dictionary<ShopLine, decimal> By = new Dictionary<ShopLine, decimal>(); }

        static List<ShopApplied> CartOffers(ShopData d, List<ShopLine> lines, bool stack, DateTime now)
        {
            var res = new List<ShopApplied>();
            var offers = d.Offers.Where(o => (o.Type == "bxgy" || o.Type == "qty" || o.Type == "pack" || o.Type == "up") && o.Running(now)).ToList();
            var free = new HashSet<ShopLine>(lines.Where(l => stack || l.Auto == null));
            while (offers.Count > 0 && free.Count > 0)
            {
                Try best = null;
                foreach (var o in offers)
                {
                    var t = Work(d, o, lines.Where(l => free.Contains(l) && o.Covers(l.P, d)).ToList(), lines);
                    if (t != null && t.Amount > 0 && (best == null || t.Amount > best.Amount)) best = t;
                }
                if (best == null) break;
                foreach (var kv in best.By) { kv.Key.Disc += kv.Value; free.Remove(kv.Key); }
                res.Add(new ShopApplied { Id = best.O.Id, Name = best.O.Name, NameEn = best.O.NameEn, Amount = best.Amount });
                offers.Remove(best.O);
            }
            return res;
        }

        static Try Work(ShopData d, ShopOffer o, List<ShopLine> lines, List<ShopLine> all)
        {
            var t = new Try { O = o };
            if (lines.Count == 0) return null;
            if (o.Type == "pack")
            {
                // one of each product, the cheapest pieces first; the saving is shared over the lines it came from
                var prods = ShopJson.List(ShopJson.At(ShopJson.Sub(o.Rule, "scope"), "prods")).Select(x => ShopJson.Int(x)).Distinct().ToList(); decimal price = ShopJson.Dec(ShopJson.At(o.Rule, "price"));
                if (prods.Count < 2 || price <= 0) return null;
                int sets = prods.Min(id => lines.Where(l => l.P.Id == id).Sum(l => l.Qty)); if (sets == 0) return null;
                var used = new Dictionary<ShopLine, int>(); decimal sum = 0;
                foreach (var id in prods) { int need = sets; foreach (var l in lines.Where(x => x.P.Id == id).OrderBy(x => x.Unit)) { int k = Math.Min(need, l.Qty); if (k <= 0) break; used[l] = k; sum += l.Unit * k; need -= k; } }
                decimal off = sum - price * sets; if (off <= 0) return null;
                decimal left = off; var keys = used.Keys.ToList();
                for (int i = 0; i < keys.Count; i++) { var x = i == keys.Count - 1 ? left : Math.Round(off * keys[i].Unit * used[keys[i]] / sum, 2); x = Math.Min(x, keys[i].Sum); t.By[keys[i]] = x; left -= x; t.Amount += x; }
                return t;
            }
            if (o.Type == "up")
            {
                decimal rest = all.Where(l => !o.Covers(l.P, d)).Sum(l => l.Net), over = ShopJson.Dec(ShopJson.At(o.Rule, "over")), val = ShopJson.Dec(ShopJson.At(o.Rule, "value"));
                if (rest <= 0 || rest < over || val <= 0) return null;
                var one = lines.OrderBy(l => l.Unit).First(); decimal off = ShopJson.Str(ShopJson.At(o.Rule, "kind")) == "amt" ? val : one.Unit - Round(one.Unit * (1 - Math.Min(95, val) / 100m));
                t.By[one] = Math.Min(off, one.Unit - 1); t.Amount = t.By[one]; return t.Amount > 0 ? t : null;
            }
            if (o.Type == "bxgy")
            {
                int buy = Math.Max(1, ShopJson.Int(ShopJson.At(o.Rule, "buy"), 2)), get = Math.Max(1, ShopJson.Int(ShopJson.At(o.Rule, "get"), 1)), max = ShopJson.Int(ShopJson.At(o.Rule, "max"));
                var pct = Math.Max(1, Math.Min(100, ShopJson.Dec(ShopJson.At(o.Rule, "pct"), 100)));
                var units = new List<ShopLine>();
                foreach (var l in lines) for (int i = 0; i < l.Qty && units.Count < 2000; i++) units.Add(l);
                int sets = units.Count / (buy + get);
                if (max > 0) sets = Math.Min(sets, max);
                if (sets == 0) return null;
                foreach (var l in units.OrderBy(x => x.Unit).Take(sets * get))
                {
                    decimal off = pct >= 100 ? l.Unit : Round(l.Unit * pct / 100m), had;
                    t.By[l] = (t.By.TryGetValue(l, out had) ? had : 0) + off; t.Amount += off;
                }
                // every line that was part of the set is taken, not only the cheapest ones
                foreach (var l in lines) if (!t.By.ContainsKey(l)) t.By[l] = 0;
            }
            else
            {
                var tiers = ShopJson.List(ShopJson.At(o.Rule, "tiers")).OfType<Dictionary<string, object>>().Select(x => new { q = ShopJson.Int(ShopJson.At(x, "q")), pct = ShopJson.Dec(ShopJson.At(x, "pct")) }).Where(x => x.q > 1 && x.pct > 0 && x.pct < 100).OrderByDescending(x => x.q).ToList();
                foreach (var g in lines.GroupBy(l => l.P))
                {
                    int n = g.Sum(l => l.Qty); var tier = tiers.FirstOrDefault(x => n >= x.q);
                    if (tier == null) continue;
                    foreach (var l in g) { var off = Round(l.Unit * tier.pct / 100m) * l.Qty; t.By[l] = off; t.Amount += off; }
                }
            }
            return t;
        }

        // ---------- coupons ----------
        public static string CodeNorm(string code) { return (ShopJson.Digits(code ?? "")).Trim().ToUpperInvariant().Replace(" ", ""); }
        public static ShopCoupon FindCoupon(SqlConnection c, int storeId, string code)
        {
            code = CodeNorm(code); if (code.Length == 0 || code.Length > 30) return null;
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.ShopCoupons WHERE StoreId=@s AND Code=@c", "@s", storeId, "@c", code))
            using (var r = cmd.ExecuteReader()) return r.Read() ? ReadCoupon(r) : null;
        }
        public static ShopCoupon ReadCoupon(System.Data.IDataRecord r)
        {
            return new ShopCoupon { Id = (int)r["Id"], Code = (string)r["Code"], Type = (string)r["Type"], Value = (decimal)r["Value"], MaxOff = r["MaxOff"] as decimal?, MinSub = r["MinSub"] as decimal?, ScopeJson = r["Scope"] as string,
                StartsAt = r["StartsAt"] is DateTime ? DateTime.SpecifyKind((DateTime)r["StartsAt"], DateTimeKind.Utc) : (DateTime?)null, EndsAt = r["EndsAt"] is DateTime ? DateTime.SpecifyKind((DateTime)r["EndsAt"], DateTimeKind.Utc) : (DateTime?)null,
                MaxUses = r["MaxUses"] as int?, PerPhone = r["PerPhone"] as int?, FirstOnly = (bool)r["FirstOnly"], Active = (bool)r["Active"], Popup = (bool)r["Popup"], PopupPhone = (bool)r["PopupPhone"], Who = r["Who"] as string, Uses = (int)r["Uses"] };
        }
        static string CouponProblem(SqlConnection c, ShopData d, ShopCoupon cp, string phone, DateTime now)
        {
            if (!cp.Active || (cp.StartsAt.HasValue && cp.StartsAt.Value > now)) return "الكود ده مش شغال دلوقتي.";
            if (cp.EndsAt.HasValue && cp.EndsAt.Value <= now) return "الكود ده خلص.";
            if (cp.MaxUses.HasValue && cp.Uses >= cp.MaxUses.Value) return "الكود ده خلص، اتستخدم العدد المسموح.";
            // a code for some of «زبايني»: a mark the owner put, or one of the ready groups
            if (!string.IsNullOrEmpty(cp.Who))
            {
                if (string.IsNullOrEmpty(phone)) return "الكود ده لزباين معيّنين. اكتب رقم موبايلك الأول.";
                bool yes = cp.Who.StartsWith("m:") ? Crm.Of(c, d.Row.StoreId, phone).Mark == cp.Who.Substring(2) : cp.Who.StartsWith("g:") && Crm.Who(c, d.Row.StoreId, cp.Who.Substring(2)).Any(w => w.Phone == phone);
                if (!yes) return "الكود ده مش على رقمك.";
            }
            if (!string.IsNullOrEmpty(phone) && (cp.PerPhone.HasValue || cp.FirstOnly))
            {
                int used, before;
                using (var cmd = Db.Cmd(c, "SELECT ISNULL(SUM(CASE WHEN Coupon=@k THEN 1 ELSE 0 END),0), COUNT(*) FROM dbo.ShopOrders WHERE StoreId=@s AND Phone=@p AND Status<>'cancelled' AND Test=0", "@k", cp.Code, "@s", d.Row.StoreId, "@p", phone))
                using (var r = cmd.ExecuteReader()) { r.Read(); used = (int)r[0]; before = (int)r[1]; }
                if (cp.FirstOnly && before > 0) return "الكود ده لأول طلب بس.";
                if (cp.PerPhone.HasValue && used >= cp.PerPhone.Value) return "استخدمت الكود ده قبل كده.";
            }
            return null;
        }
        static bool InScope(ShopData d, ShopCoupon cp, ShopProd p)
        {
            if (string.IsNullOrEmpty(cp.ScopeJson)) return true;
            return new ShopOffer { RuleJson = "{\"scope\":" + cp.ScopeJson + "}" }.Covers(p, d);
        }
        static decimal CouponOff(ShopData d, ShopCoupon cp, List<ShopLine> lines, Func<ShopLine, bool> may, Func<ShopLine, decimal> worth, decimal sub)
        {
            if (cp.MinSub.HasValue && sub < cp.MinSub.Value) return 0;
            decimal b = lines.Where(l => may(l) && InScope(d, cp, l.P)).Sum(worth);
            if (b <= 0) return 0;
            decimal off = cp.Type == "amt" ? cp.Value : Round(b * Math.Min(95, cp.Value) / 100m);
            if (cp.MaxOff.HasValue && cp.MaxOff.Value > 0) off = Math.Min(off, cp.MaxOff.Value);
            return Math.Min(off, b);
        }
        // a discount on the whole cart, shared over its lines (so each product's real price is kept with the order)
        static void Spread(List<ShopLine> lines, decimal off, Func<ShopLine, decimal> worth)
        {
            decimal b = lines.Sum(worth), left = off; if (b <= 0) return;
            for (int i = 0; i < lines.Count; i++)
            {
                var x = i == lines.Count - 1 ? left : Math.Round(off * worth(lines[i]) / b, 2);
                x = Math.Min(x, left); lines[i].Disc += x; left -= x;
            }
        }

        // ---------- the sum for the browser ----------
        public static Dictionary<string, object> Json(ShopQuote q)
        {
            var j = new Dictionary<string, object>
            {
                { "l", q.Lines.Select(l => new Dictionary<string, object> { { "v", l.VariantId }, { "g", l.Gift }, { "x", l.Extra ?? "" }, { "q", l.Qty }, { "u", l.Unit }, { "old", l.Old ?? 0 }, { "d", l.Disc }, { "t", l.Net }, { "e", l.Err ?? "" }, { "mx", l.Max },
                    { "p", l.P == null ? 0 : l.P.Id }, { "o", l.V == null ? "" : l.V.Label }, { "st", l.V == null ? 0 : Math.Max(0, l.V.Stock) } }).ToArray() },
                { "n", q.Items }, { "sub", q.Sub }, { "off", q.Discount }, { "coff", q.CouponOff }, { "ship", q.Ship }, { "shipFull", q.ShipFull }, { "free", q.FreeShip }, { "left", q.FreeLeft }, { "over", q.FreeOver }, { "ask", q.Ask }, { "total", q.Total }, { "days", q.Days ?? "" },
                { "fees", q.Fees.Select(f => new object[] { f.Kind, ShopView.Pair(f.Name, f.NameEn), f.Amount }).ToArray() }, { "dep", q.Deposit }, { "pay", q.Pay }, { "branch", q.Branch ?? "" },
                { "min", q.Min }, { "stop", q.Stop ?? "" }, { "deliver", q.Deliver }, { "cpn", q.Coupon ?? "" }, { "cpnErr", q.CouponErr ?? "" }, { "cat", q.Cat },
                { "rw", ShopRew.Json(q) },
                { "of", q.Offers.Select(o => new Dictionary<string, object> { { "i", o.Id }, { "n", ShopView.Pair(o.Name, o.NameEn) }, { "a", o.Amount } }).ToArray() }
            };
            ShopShipPick.Json(q, j);   // the ways the customer picks from, only when there is a choice
            return j;
        }

        // «حماية من الخسارة»: products whose price with this offer is under what they cost the owner
        public static List<string> Losses(ShopData d, ShopOffer offer, DateTime now, int max = 8)
        {
            var res = new List<string>();
            foreach (var p in d.Products.Where(x => x.Status == "active" && offer.Covers(x, d)))
                foreach (var v in p.Vars.Where(x => x.Active))
                {
                    var cost = p.CostOf(v); if (!cost.HasValue || cost.Value <= 0) continue;
                    decimal list = p.PriceOf(v), low = list, val = ShopJson.Dec(ShopJson.At(offer.Rule, "value"));
                    if (offer.Type == "auto") low = ShopJson.Str(ShopJson.At(offer.Rule, "kind")) == "amt" ? list - val : list * (1 - val / 100m);
                    else if (offer.Type == "bxgy") { int b = Math.Max(1, ShopJson.Int(ShopJson.At(offer.Rule, "buy"), 2)), g = Math.Max(1, ShopJson.Int(ShopJson.At(offer.Rule, "get"), 1)); low = list * (b + g * (1 - ShopJson.Dec(ShopJson.At(offer.Rule, "pct"), 100) / 100m)) / (b + g); }
                    else if (offer.Type == "qty") low = list * (1 - ShopJson.List(ShopJson.At(offer.Rule, "tiers")).OfType<Dictionary<string, object>>().Select(x => ShopJson.Dec(ShopJson.At(x, "pct"))).DefaultIfEmpty(0).Max() / 100m);
                    if (low >= cost.Value) continue;
                    res.Add(p.Name + (v.Label.Length > 0 ? " (" + v.Label + ")" : "") + ": " + Money(Round(low)) + " وسعر الشرا " + Money(cost.Value));
                    if (res.Count >= max) return res;
                    break;
                }
            return res;
        }
    }
}
