// Salla's orders in «زبايني» (dbo.CrmOrders, Source "salla"; the user, 2026-12-20): what «المنتجات», «التحليلات» and «شركات الشحن» of its page count.
//  * Every order by webhook (OrderEvent); the old ones (newest 1,200) after linking, then what changed with each sync.
//  * Salla's list has only the products' names and how many. Their prices and codes come with the webhook; for the old orders they are read
//    one order at a time (GET /orders/items), 40 with each sync, the last 90 days only.
//  * An order that isn't paid yet (payment_pending / payment_failed) or is a draft isn't a sale: it comes with its next message.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RiwaqChat
{
    public static partial class Salla
    {
        const int PullPages = 40, PriceEach = 40;
        static string CrmStatus(string slug)
        {
            switch (slug)
            {
                case "shipped": case "delivering": return "shipped";
                case "delivered": return "delivered";
                case "canceled": case "cancelled": case "payment_failed": return "cancelled";
                case "restoring": case "restored": return "returned";
                default: return "open";   // under_review, in_progress, completed («تم التنفيذ»: ready, not delivered), and the store's own ones
            }
        }
        static bool Unpaid(string slug) { return slug == "payment_pending" || slug == "payment_failed"; }
        static Stats.Line CrmLine(JsonElement it)
        {
            string name = Plain(it, "name"); if (name == null) return null;
            var am = Prop(it, "amounts"); int qty = (int)Math.Max(1, Math.Min(100000, Num(it, "quantity") ?? 1));
            // "total" is the line's in their docs, but one sample has a piece's: it is the line's when it's near the piece's price times the number
            decimal? total = Money(am, "total"), one = Money(am, "price_without_tax"), price = total;
            if (total.HasValue && qty > 1 && (one == null || total.Value >= one.Value * qty / 2)) price = total.Value / qty;
            return new Stats.Line { Name = name, Sku = Plain(it, "sku"), Qty = qty, Price = price };
        }
        static void ToCrm(SqlConnection c, StoreInfo s, JsonElement j, string status = null, bool fresh = false, bool lines = true)
        {
            try
            {
                var o = ToOrder(j); string slug = Str(Prop(j, "status"), "slug"); if (s == null || s.Status != "active" || o.Id == null || Bool(j, "draft")) return;
                string st = status ?? CrmStatus(slug);
                if (Unpaid(slug)) { if (slug == "payment_failed") Crm.SetStatus(c, s.Id, Src, o.Id, "cancelled"); return; }   // one we already have
                var cu = Prop(j, "customer"); var am = Prop(j, "amounts"); var total = Money(am, "total") ?? Money(j, "total"); var items = Arr(j, "items");
                Crm.FromShop(c, s, new Crm.OrderIn { Source = Src, Id = o.Id, Name = "#" + o.No, Phone = o.Phone, Customer = Plain(cu, "full_name") ?? ((Plain(cu, "first_name") ?? "") + " " + (Plain(cu, "last_name") ?? "")).Trim(),
                    City = Plain(Prop(Prop(j, "shipping"), "address"), "city") ?? Plain(cu, "city"), Total = total, Currency = total == null ? null : Money(am, "total") != null ? Cur(am, "total") : Cur(j, "total"),
                    Items = o.Items.Count == 0 ? null : string.Join("، ", o.Items.Take(5)), Lines = !lines || items.Count == 0 ? null : items.Take(30).Select(CrmLine).Where(x => x != null).ToList(),
                    Status = st, At = fresh ? DateTime.UtcNow : When(j) ?? DateTime.UtcNow });
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        static readonly ConcurrentDictionary<int, bool> Pulling = new ConcurrentDictionary<int, bool>();
        static async Task PullOrders(int storeId, CancellationToken ct)
        {
            if (!Pulling.TryAdd(storeId, true)) return;
            try
            {
                DateTime? last; DateTime start = DateTime.UtcNow; StoreInfo s;
                using (var c = Db.Open())
                {
                    s = Db.StoreById(c, storeId); if (!Connected(s)) return;
                    using (var cmd = Db.Cmd(c, "SELECT CrmAt FROM dbo.SallaLinks WHERE StoreId=@s", "@s", storeId)) { var v = cmd.ExecuteScalar(); last = v is DateTime ? (DateTime)v : (DateTime?)null; }
                }
                if (last == null || last.Value < start.AddHours(-3))
                {
                    var seen = new HashSet<string>();
                    for (int page = 1; page <= PullPages; page++)
                    {
                        // newest changed first: it stops at what hasn't changed since the last time
                        var list = Arr(await Get(storeId, "/orders?per_page=30&sort_by=updated_at-desc&page=" + page), "data"); int fresh = 0, old = 0;
                        using (var c = Db.Open())
                        {
                            var now = Db.StoreById(c, storeId); if (!Connected(now) || now.SallaShop != s.SallaShop) return;   // unlinked, or another shop, meanwhile
                            foreach (var o in list)
                            {
                                string id = Str(o, "id") ?? ""; if (!seen.Add(id)) continue;
                                fresh++; int had; string was = null;
                                using (var cmd = Db.Cmd(c, "SELECT o.Status, (SELECT COUNT(*) FROM dbo.CrmLines l WHERE l.CrmId=o.Id) FROM dbo.CrmOrders o WHERE o.StoreId=@s AND o.Source=@x AND o.OrderId=@o", "@s", storeId, "@x", Src, "@o", id))
                                using (var r = cmd.ExecuteReader()) { bool any = r.Read(); had = any ? (int)r[1] : 0; if (any) was = r[0] as string; }
                                string slug = Str(Prop(o, "status"), "slug"); if (was == null ? Unpaid(slug) || Bool(o, "draft") : was == CrmStatus(slug)) old++;
                                ToCrm(c, now, o, null, false, had == 0);   // the lines a webhook brought have prices: the list's don't replace them
                            }
                        }
                        // the list has no date of the last change: a whole page with nothing new ends it
                        if (list.Count < 30 || fresh == 0 || last != null && old == list.Count) break;
                        await Task.Delay(Test.Length > 0 ? 50 : 1500, ct);   // the customers' questions share the same calls
                    }
                    using (var c = Db.Open()) using (var cmd = Db.Cmd(c, "UPDATE dbo.SallaLinks SET CrmAt=@t WHERE StoreId=@s", "@t", start, "@s", storeId)) cmd.ExecuteNonQuery();
                    ShopifyProducts.ForgetSales(storeId);
                }
                await Prices(storeId, s.SallaShop, ct);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!(ex is SallaException)) Log.Error(ex); }   // the next sync tries again
            finally { bool x; Pulling.TryRemove(storeId, out x); }
        }
        // the old orders' prices and codes, a few at a time
        static async Task Prices(int storeId, long? shop, CancellationToken ct)
        {
            var ids = new List<string>();
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, @"SELECT TOP (@n) o.OrderId FROM dbo.CrmOrders o WHERE o.StoreId=@s AND o.Source=@x AND o.OrderedAt>DATEADD(DAY,-90,SYSUTCDATETIME())
                AND EXISTS (SELECT 1 FROM dbo.CrmLines l WHERE l.CrmId=o.Id AND l.Price IS NULL) ORDER BY o.OrderedAt DESC", "@n", PriceEach, "@s", storeId, "@x", Src))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((string)r[0]);
            foreach (var id in ids)
            {
                var items = new List<JsonElement>();
                try { items = Arr(await Get(storeId, "/orders/items?order_id=" + Uri.EscapeDataString(id)), "data"); }
                catch (SallaException ex) when (ex.Status == 404 || ex.Status == 422) { }   // gone there: no price, and not asked again
                var lines = items.Take(30).Select(CrmLine).Where(x => x != null).ToList(); foreach (var l in lines) l.Price = l.Price ?? 0;
                using (var c = Db.Open())
                {
                    var now = Db.StoreById(c, storeId); if (!Connected(now) || now.SallaShop != shop) return;
                    if (lines.Count > 0) Stats.SaveLines(c, storeId, Src, id, lines);
                    else using (var cmd = Db.Cmd(c, "UPDATE l SET Price=0 FROM dbo.CrmLines l JOIN dbo.CrmOrders o ON o.Id=l.CrmId WHERE o.StoreId=@s AND o.Source=@x AND o.OrderId=@o AND l.Price IS NULL", "@s", storeId, "@x", Src, "@o", id)) cmd.ExecuteNonQuery();
                }
                await Task.Delay(Test.Length > 0 ? 20 : 1500, ct);
            }
            if (ids.Count > 0) { Stats.Forget(storeId); ShopifyProducts.ForgetSales(storeId); }
        }
    }
}
