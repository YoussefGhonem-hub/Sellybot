// «غيّر لينك الشات» (the CRO review, 2026-12-05): a store's id in its chat link (sellybot.online/?store=<id>) is made from its name
// at sign-up (AuthHandler.FreeSlug: an Arabic name gives store-1234). The owner changes it later from «إعدادات المساعد» (web, and the
// app's «المساعد»), through api/store.ashx {slug} (StoreHandler).
// The old id keeps working: dbo.StoreSlugs keeps every id a store had, and Db.StoreBySlug finds the store by any of them when no store
// has it now. So the links already sent, a QR code, the code on the owner's website, the logo (StoreLogo), and the webhooks registered
// with the old id (WhatsApp, Shopify, EasyOrders, WooCommerce) all go on. An old id stays the store's own: the sign-up and the check here
// see it as taken (they ask Db.StoreBySlug), and the store can take it back.
// Not for the platform's own stores (admin stores, سيلّي, the sample stores): other code finds them by their fixed id.
// A store deleted from the admin (StoreWipe) loses its old ids with it (ON DELETE CASCADE).
using System;
using System.Data.SqlClient;

namespace RiwaqChat
{
    public static class SlugChange
    {
        public static volatile bool Ready;   // the table is there (Ensure ran): before that Db.StoreBySlug doesn't look in it
        const int MaxOld = 10;               // old ids one store may hold, so nobody reserves a pile of names by changing again and again

        public static void Ensure(SqlConnection c)
        {
            using (var cmd = new SqlCommand(@"
IF OBJECT_ID('dbo.StoreSlugs') IS NULL
  CREATE TABLE dbo.StoreSlugs(OldSlug NVARCHAR(40) NOT NULL PRIMARY KEY, StoreId INT NOT NULL REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
    At DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME());
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name='IX_StoreSlugs_Store') CREATE INDEX IX_StoreSlugs_Store ON dbo.StoreSlugs(StoreId);", c)) cmd.ExecuteNonQuery();
            Ready = true;
        }

        // the stores other code finds by a fixed id: they keep it
        public static bool Fixed(StoreInfo s)
        {
            if (s == null || s.IsAdmin) return true;
            var slug = s.Slug ?? "";
            return slug == SiteBot.Slug || slug == "test" || slug.StartsWith("sellystore-demo", StringComparison.Ordinal);
        }

        public class Refused : Exception { public readonly int Status; public readonly string Code; public Refused(int status, string code, string msg) : base(msg) { Status = status; Code = code; } }

        // Gives the store the id `want`; the old one stays as a way in. Throws Refused with words for the owner.
        public static void Change(SqlConnection c, StoreInfo s, string want)
        {
            want = (want ?? "").Trim().ToLowerInvariant();
            if (want == s.Slug) return;
            if (Fixed(s)) throw new Refused(400, "slug_fixed", "لينك الشات بتاع المتجر ده ثابت ومينفعش يتغيّر.");
            if (!Web.SlugRx.IsMatch(want)) throw new Refused(400, "bad_slug", "اللينك لازم يكون من 3 لـ 30 حرف: حروف إنجليزي صغيرة وأرقام وشرطة (-)، ويبدأ ويخلص بحرف أو رقم.");
            if (Web.Reserved(want)) throw new Refused(400, "reserved_slug", "الكلمة دي محجوزة، اختار غيرها.");
            if (!Ready) throw new Refused(503, "not_ready", "مش هينفع نغيّر اللينك دلوقتي، جرّب كمان شوية.");
            var other = Db.StoreBySlug(c, want);
            if (other != null && other.Id != s.Id) throw new Refused(409, "slug_taken", "اللينك ده مستخدم لمتجر تاني. جرّب غيره، زي " + Suggest(want) + ".");
            bool back = other != null;   // one of the store's own old ids: it takes it back
            if (!back)
            {
                int held;
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.StoreSlugs WHERE StoreId=@s", "@s", s.Id)) held = (int)cmd.ExecuteScalar();
                if (held >= MaxOld) throw new Refused(429, "too_many", "غيّرت لينك الشات كتير قبل كده. ارجع لواحد من اللينكات القديمة، أو كلّمنا على الواتساب ونغيّرهولك.");
            }
            if (!Web.Allow("slug-change:" + s.Id, 5, TimeSpan.FromDays(1))) throw new Refused(429, "rate_limited", "غيّرت اللينك كتير النهارده. جرّب بكرة.");

            string old = s.Slug;
            using (var tx = c.BeginTransaction())
            {
                try
                {
                    int n;
                    using (var cmd = new SqlCommand(@"
DELETE FROM dbo.StoreSlugs WHERE OldSlug=@new AND StoreId=@s;
IF NOT EXISTS (SELECT 1 FROM dbo.StoreSlugs WHERE OldSlug=@old) INSERT INTO dbo.StoreSlugs(OldSlug, StoreId) VALUES(@old, @s);
UPDATE dbo.Stores SET Slug=@new WHERE Id=@s AND Slug=@old;
SELECT @@ROWCOUNT;", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@new", want); cmd.Parameters.AddWithValue("@old", old); cmd.Parameters.AddWithValue("@s", s.Id);
                        n = Convert.ToInt32(cmd.ExecuteScalar());   // the UPDATE alone: 0 = the id changed meanwhile
                    }
                    if (n <= 0) { tx.Rollback(); throw new Refused(409, "changed", "اللينك اتغيّر من مكان تاني في نفس الوقت. افتح الصفحة تاني وجرّب."); }
                    tx.Commit();
                }
                catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
                {
                    try { tx.Rollback(); } catch { }
                    throw new Refused(409, "slug_taken", "اللينك ده لسه متاخد من متجر تاني. جرّب غيره، زي " + Suggest(want) + ".");
                }
            }
            s.Slug = want;
            ChatLook.Forget(old); ChatLook.Forget(want);   // the chat's look is kept a minute per id
        }

        static string Suggest(string want)
        {
            var b = want.Length > 25 ? want.Substring(0, 25).TrimEnd('-') : want;
            return b + "-eg أو " + b + "-shop";
        }
    }
}
