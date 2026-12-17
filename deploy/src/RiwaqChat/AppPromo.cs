// The phone app's links (and, while the owner never signed in from it, the «🎁 هدية الأبلكيشن» discount) at the end of every
// WhatsApp message to a merchant (the user, 2026-12-08: «اي رساله تتبعت على الواتس بتاع التاجر يبقى فيها لينكات الابلكيشن ... واذكر خصم ال 100ج»).
// Where it's added:
//   WaNotify.ToOwner: the store's own number → the owner (alerts, reports, follow-ups, plan messages when Sellybot's number can't).
//   WaNotify.ToCustomer from Sellybot's own number (the welcome, «رسايل الترحيب بعد الربط», plan messages, «📱 ابعتله واتساب», …).
//   MerchantReach.Send: the admin's message to many merchants (one text for all, so the discount line says «لو لسه»).
// Not added: sign-in codes (StoreApp/ShopStaff/ShopAccount send by themselves), answers in a chat, and a message that already
// has the app's links (the gift message itself, the admin's ready messages).
// The discount line follows AppGift: its amount, off when the admin turns the gift off, and gone once the owner has a code.
// It is never put on a message to the store's own number (a chat with itself could show in «محادثاتي» in the phone app,
// where a discount for paying outside the app is forbidden: sales.dart). Setting "AppPromoOn" = "0" turns the whole thing off.
using System;
using System.Data.SqlClient;
using System.Text;

namespace RiwaqChat
{
    public static class AppPromo
    {
        public const string Android = "https://sellybot.online/android", Iphone = "https://sellybot.online/iphone";

        static bool Has(string t)
        {
            return t.IndexOf("sellybot.online/android", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("sellybot.online/iphone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   t.IndexOf("sellybot.online/app", StringComparison.OrdinalIgnoreCase) >= 0 || t.Contains("هدية الأبلكيشن");
        }

        // owner = the merchant it goes to (null = not known: the general «لو لسه» line); gift = false leaves the discount out
        public static string Add(SqlConnection c, StoreInfo owner, string text, bool gift)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(text) || Has(text)) return text;
                if (owner != null && (owner.IsAdmin || owner.Slug == SiteBot.Slug)) return text;   // our own alerts
                if ((Billing.Get(c, "AppPromoOn") ?? "1").Trim() == "0") return text;
                var t = new StringBuilder(text.TrimEnd());
                t.Append("\n\n📱 *أبلكيشن Sellybot على موبايلك:*\nأندرويد: ").Append(Android).Append("\nآيفون: ").Append(Iphone);
                if (gift)
                {
                    if (owner != null)
                    {
                        decimal a = AppGift.Offer(c, owner);
                        if (a > 0) t.Append("\n🎁 أول ما تدخل حسابك من الأبلكيشن، يوصلك كود خصم *").Append(Money.Foreign(c, owner) ? Money.Text(Crm.Money(a, "ج.م"), Money.Rate(c)) : Crm.Money(a, "ج.م")).Append("* على باقتك.");
                    }
                    else if (AppGift.On(c))
                        t.Append("\n🎁 ولو لسه مادخلتش حسابك منه، أول مرة تدخل يوصلك كود خصم *").Append(Crm.Money(AppGift.Amount(c), "ج.م")).Append("* على باقتك.");
                }
                return t.ToString();
            }
            catch (Exception ex) { Log.Error(ex); return text; }
        }

        // the merchant whose own WhatsApp this is (their main store), or null
        public static StoreInfo OwnerOf(SqlConnection c, StoreInfo site, string phone)
        {
            try
            {
                var p = Offers.Norm(phone);
                if (p == null || p.Length < 10) return null;
                using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.Stores WHERE IsAdmin=0 AND ParentId IS NULL AND Id<>@site AND OwnerPhone LIKE @p ORDER BY Id DESC",
                    "@site", site.Id, "@p", "%" + p.Substring(p.Length - 10)))
                { var v = cmd.ExecuteScalar(); return v is int ? Db.StoreById(c, (int)v) : null; }
            }
            catch (Exception ex) { Log.Error(ex); return null; }
        }
    }
}
