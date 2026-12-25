// «📣 جاي من إعلان» on Messenger and Instagram (2026-12-25, «لافين فاشون»: a customer who came from the suit ad wrote «بكام سعر لو سمحت
// مقاس كبير اوي» and was asked «تقصدي أنهي قطعة؟»; on WhatsApp the bridge already writes the ad under the message).
// A click on a Click-to-Messenger ad comes with the customer's first message (message.referral), or, in a thread that already exists,
// as its own event (messaging_referrals) before they write. The ad's title goes under the customer's next message the way the WhatsApp
// bridge writes it, so the assistant's own rule for ads (Claude.cs) works the same, and the post's words follow it once Meta gives them.
// Meta sends these only when the app's Page webhook and each Page have "messaging_referrals": Ensure() adds it once for the links made
// before this, MetaApp.Subscribe asks for it on every new one.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RiwaqChat
{
    public static class MetaAds
    {
        public class Ad { public string Title, Post; public DateTime At; }

        // a click with no message yet: waits here for the customer's first words (an hour)
        static readonly ConcurrentDictionary<string, Ad> Waiting = new ConcurrentDictionary<string, Ad>();
        static readonly TimeSpan Keep = TimeSpan.FromHours(1);
        static string Key(int storeId, string ch, string chat) { return storeId + ":" + ch + ":" + chat; }

        // the ad of one entry of entry[].messaging[] (with the message, or on its own); null = not from an ad
        public static Ad Read(JsonElement ev, JsonElement? msg)
        {
            JsonElement? r = msg.HasValue ? WaJson.O(msg.Value, "referral") : null;
            if (!r.HasValue) r = WaJson.O(ev, "referral");
            if (!r.HasValue || !string.Equals(WaJson.S(r.Value, "source") ?? "", "ADS", StringComparison.OrdinalIgnoreCase)) return null;
            var d = WaJson.O(r.Value, "ads_context_data");
            var ad = new Ad { Title = d.HasValue ? (WaJson.S(d.Value, "ad_title") ?? "").Trim() : "", Post = d.HasValue ? WaJson.S(d.Value, "post_id") : null, At = DateTime.UtcNow };
            if (ad.Title.Length > 200) ad.Title = ad.Title.Substring(0, 200) + "…";
            return ad;
        }

        public static void Remember(int storeId, string ch, string chat, Ad ad)
        {
            if (ad == null) return;
            if (Waiting.Count > 5000) foreach (var k in Waiting.Where(x => DateTime.UtcNow - x.Value.At > Keep).Select(x => x.Key).ToList()) { Ad gone; Waiting.TryRemove(k, out gone); }
            Waiting[Key(storeId, ch, chat)] = ad;
        }

        // the click this customer made in the last hour, once
        public static Ad Take(int storeId, string ch, string chat)
        {
            Ad ad;
            if (!Waiting.TryRemove(Key(storeId, ch, chat), out ad) || DateTime.UtcNow - ad.At > Keep) return null;
            return ad;
        }

        // the line under the customer's message, as the WhatsApp bridge writes it
        public static string Note(Ad ad)
        {
            return "📣 جاي من إعلان" + (string.IsNullOrEmpty(ad.Title) ? "" : ": «" + ad.Title + "»");
        }

        // the post's own words under that line (in the background, before the answer): «Lavin fashion» alone says little, the post says
        // «سوت قطيفه وريب شتوي…»
        public static async Task Fill(int storeId, MetaLink link, long rowId, Ad ad)
        {
            if (ad == null || string.IsNullOrEmpty(ad.Post) || link == null || link.Token == null) return;
            try
            {
                MetaCreds k; using (var c = Db.Open()) k = MetaApp.ForLink(c, link);
                if (k == null) return;
                var words = (await MetaComments.PostText(ad.Post, link, k.Secret) ?? "").Trim();
                if (words.Length == 0 || words == ad.Title) return;
                if (words.Length > 600) words = words.Substring(0, 600) + "…";
                using (var c = Db.Open())
                using (var cmd = Db.Cmd(c, "UPDATE dbo.MetaMessages SET Body = LEFT(Body + @w, 4000) WHERE Id=@id AND StoreId=@s", "@w", "\n" + words, "@id", rowId, "@s", storeId))
                    cmd.ExecuteNonQuery();
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // ---- once: "messaging_referrals" on the apps' Page webhooks and on every Page linked before this (Jobs lane "metaref") ----
        public const string Field = "messaging_referrals";
        const string DoneKey = "MetaReferrals";
        static volatile bool done;
        public static async Task Ensure(CancellationToken ct)
        {
            if (done || !Web.Allow("meta-referrals", 1, TimeSpan.FromHours(6))) return;
            var links = new List<MetaLink>();
            using (var c = Db.Open())
            {
                if (Billing.Get(c, DoneKey) == "1") { done = true; return; }
                var ids = new List<Tuple<int, string>>();
                using (var cmd = Db.Cmd(c, "SELECT StoreId, Channel FROM dbo.MetaLinks WHERE Token IS NOT NULL AND (Channel = 'fb' OR (Channel = 'ig' AND BusinessId LIKE 'page:%'))"))
                using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add(Tuple.Create((int)r[0], (string)r[1]));
                foreach (var x in ids) { var l = MetaApp.Link(c, x.Item1, x.Item2); if (l != null && l.Token != null) links.Add(l); }
            }
            bool sharedOk = false; var apps = new HashSet<string>(); int pages = 0, failed = 0;
            foreach (var l in links)
            {
                if (ct.IsCancellationRequested) return;
                MetaCreds k; string verify;
                using (var c = Db.Open())
                {
                    k = MetaApp.ForLink(c, l);
                    if (k == null || string.IsNullOrEmpty(k.AppId) || k.Secret == null) continue;
                    verify = k.StoreId.HasValue ? MetaApp.OwnVerifyToken(c, k.StoreId.Value, false) : MetaApp.VerifyToken(c, false);
                }
                if (apps.Add(k.AppId))
                {
                    var why = await AppField(k, verify);
                    if (why != null) Log.Note("meta-referrals.log", "meta referrals: app " + k.AppId + ": " + why);
                    else if (!k.StoreId.HasValue) sharedOk = true;
                }
                var err = await MetaApp.Subscribe(l.Channel, l.AccountId, l.Token, k.Secret, l.Comments > 0, MetaApp.PageOf(l), l.StoreId);
                if (err == null) pages++; else { failed++; Log.Note("meta-referrals.log", "meta referrals: store " + l.StoreId + " " + l.Channel + ": " + err); }
                await Task.Delay(300, ct);
            }
            Log.Note("meta-referrals.log", "meta referrals: " + pages + " pages subscribed, " + failed + " failed, apps " + apps.Count);
            if (sharedOk || links.Count == 0) { using (var c = Db.Open()) Billing.Set(c, DoneKey, "1"); done = true; }
        }

        // adds the field to an app's Page webhook, keeping every field and the callback it has. null = there (or added)
        static async Task<string> AppField(MetaCreds k, string verify)
        {
            try
            {
                string had = null;
                var fields = await MetaComments.AppFields(k, u => had = u);
                if (fields == null) return "the app has no Page webhook";
                if (fields.Contains(Field)) return null;
                if (string.IsNullOrEmpty(had) || string.IsNullOrEmpty(verify)) return "no callback or verify token";
                fields.Add(Field);
                await MetaApp.Call(HttpMethod.Post, Uri.EscapeDataString(k.AppId) + "/subscriptions?object=page&callback_url=" + Uri.EscapeDataString(had)
                    + "&fields=" + Uri.EscapeDataString(string.Join(",", fields)) + "&include_values=true&verify_token=" + Uri.EscapeDataString(verify),
                    k.AppId + "|" + k.Secret, null);
                return null;
            }
            catch (MetaException ex) { return ex.Message; }
        }
    }
}
