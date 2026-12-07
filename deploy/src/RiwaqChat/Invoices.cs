// «🧾 فاتورتك»: the invoice the customer gets after confirming an order on WhatsApp (the user, 2026-12-07), its own page on
// sellybot.online that works on any number (a link, not a file). «متجري»'s orders: the same invoice the owner prints (ShopInvoice.cs),
// found by the order's secret token (the one /thanks and «تابع طلبك» use). The page has «اطبع», «نزّلها صورة» and «نزّلها PDF»
// (shop-admin/invoice.js). Shopify / EasyOrders / WooCommerce orders: ExtInvoices (below).
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Text.RegularExpressions;
using System.Web;

namespace RiwaqChat
{
    public static class Invoices
    {
        public const string Base = "https://sellybot.online/api/invoice.ashx";

        // a «متجري» order's invoice
        public static string ShopLink(ShopOrder o) { return Base + "?s=" + o.StoreId + "&t=" + o.Token; }

        const string Css = "*{box-sizing:border-box}body{margin:0;font:14px/1.6 'Segoe UI',Tahoma,sans-serif;color:#000;background:#eee}.num{direction:ltr;unicode-bidi:isolate}"
            + "table{width:100%;border-collapse:collapse}th,td{border-bottom:1px solid #ccc;padding:2mm;text-align:start;vertical-align:top}th{background:#f3f3f3}.row{display:flex;justify-content:space-between;gap:6mm;flex-wrap:wrap}"
            + ".tot td{border:0;padding:1mm 2mm}.tot .b td{font-weight:700;font-size:16px;border-top:2px solid #000}"
            + ".bar{position:sticky;top:0;background:#111;color:#fff;padding:8px 14px;display:flex;gap:10px;align-items:center;flex-wrap:wrap;z-index:2}.bar button{font:inherit;padding:6px 18px;border:0;border-radius:8px;background:#fff;cursor:pointer}"
            + "small{color:#444}@media print{body{background:#fff}.bar{display:none}@page{margin:0;size:A4}}";

        // a whole page around one invoice (the styles and buttons of the owner's printed page)
        public static string Page(string title, string head, string body)
        {
            return "<!doctype html><html lang=\"ar\" dir=\"rtl\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><meta name=\"robots\" content=\"noindex\"><title>"
                + HttpUtility.HtmlEncode(title) + "</title><style>" + Css + "</style>" + head + "</head><body><div class=\"bar\"><button onclick=\"print()\">اطبع</button><span>أو اختار «حفظ PDF» من شاشة الطباعة</span></div>"
                + body + "</body></html>";
        }

        public static void Missing(HttpResponse res)
        {
            res.StatusCode = 404; res.TrySkipIisCustomErrors = true; res.ContentType = "text/html; charset=utf-8";   // IIS would put its own 404 page instead
            res.Write(Page("الفاتورة", "", "<p style=\"text-align:center;margin:40px 16px\">الفاتورة دي مش موجودة. اتأكد من اللينك، أو كلّم المتجر.</p>"));
        }
    }

    // api/invoice.ashx?s=<store>&t=<token> («متجري») or ?x=<token> (Shopify / EasyOrders / WooCommerce, ExtInvoices)
    public class InvoiceHandler : IHttpHandler
    {
        public bool IsReusable { get { return true; } }
        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (!Web.Allow("invoice:" + Web.Ip(req), 60, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited"); return; }
            res.Cache.SetCacheability(HttpCacheability.Private); res.Cache.SetNoStore();
            res.AddHeader("X-Robots-Tag", "noindex"); res.AddHeader("X-Frame-Options", "DENY"); res.AddHeader("Referrer-Policy", "no-referrer");
            try
            {
                using (var c = Db.Open())
                {
                    string x = Regex.Replace(req.QueryString["x"] ?? "", "[^a-f0-9]", "");
                    if (x.Length > 0) { if (!ExtInvoices.Write(c, x, res)) Invoices.Missing(res); return; }
                    int sid; int.TryParse(req.QueryString["s"], out sid); string t = Regex.Replace(req.QueryString["t"] ?? "", "[^a-f0-9]", "");
                    var sh = sid > 0 && t.Length >= 16 ? Shops.ByStore(c, sid) : null; var o = sh == null ? null : ShopOrders.ByToken(c, sid, t);
                    if (o == null) { Invoices.Missing(res); return; }
                    res.ContentType = "text/html; charset=utf-8";
                    res.Write(Invoices.Page("فاتورة أوردر " + o.NoText + " · " + sh.Name, ShopInvoice.Head(c, sh), ShopInvoice.Html(c, sh, o)));
                }
            }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "error"); }
        }
    }
}
