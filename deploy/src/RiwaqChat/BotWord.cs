// «المساعد (البوت)» (the user, 2026-12-12: «لما يقول كلمة مساعد ضيف بين قوسين (البوت)»): a merchant reading «المساعد» in what
// Sellybot sends doesn't always know it means the bot that answers his customers. Mark adds « (البوت)» after the FIRST standalone
// «المساعد» / «مساعد» / «مساعدك» / «مساعدكم» of a message (with و / ف / ب / ل / ك before it too: «والمساعد», «للمساعد», «لمساعدك»),
// once per message. Never:
//   - another word: «مساعدة» / «المساعدة» / «مساعدين» / «مساعدات» / «مساعدتك» / «يساعد»;
//   - inside «…» (the feature names «🎓 علّم مساعدك», «مساعد متجري», «مساعد المتجر» stay as they are), a link, or `code`;
//   - the bare feature names too: «علّم مساعدك» / «مساعد المتجر» / «مساعد متجري» written without «»;
//   - an occurrence already followed by «(البوت)» / «البوت» / «بوت», or a message that has «(البوت)» anywhere already.
// «المساعد الذكي» gets it after the adjective: «المساعد الذكي (البوت)».
// Only Sellybot's own channels (store SiteBot.Slug) use it; a merchant's store bot talking to his customers never does:
//   WhatsApp: سيلّي's replies (WhatsAppBot.Reply), the code's texts (WaSignup.Say: sign-up, «ظبطهولي», ratings, tickets, a second
//     number), OwnerFiles' replies, WaNotify.ToCustomer / ToOwner from Sellybot's store (welcome, plan decisions,
//     «متجري» approve / return, link hellos, unlinks, the admin's one message), the admin's message to many merchants (Offers.Step);
//   Messenger / Instagram (MetaBot.Reply), Page comments (MetaComments.Reply), Telegram (TgBot.Reply), the site's chat (ChatHandler).
// The team's own words written in «محادثاتي» (Inbox.cs) are theirs: never changed.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Text.RegularExpressions;

namespace RiwaqChat
{
    public static class BotWord
    {
        public const string Tag = "(البوت)";
        // a word starts / ends where no letter, mark, digit or _ touches it
        static readonly Regex Word = new Regex(@"(?<![\p{L}\p{M}\p{N}_])[وف]?(?:بال|لل|كال|ال|ب|ل|ك)?مساعد(?:كم|ك)?(?![\p{L}\p{M}\p{N}_])");
        static readonly Regex Skip = new Regex(@"«[^»\n]*»?|https?://\S+|www\.\S+|`[^`\n]*`", RegexOptions.IgnoreCase);
        static readonly Regex Already = new Regex(@"^\s*\(?\s*(?:ال)?بوت(?![\p{L}\p{M}])");
        static readonly Regex Smart = new Regex(@"^\s+(?:ال)?ذكي(?![\p{L}\p{M}])");
        static readonly Regex TeachBefore = new Regex(@"(?:^|[^\p{L}\p{M}])[وف]?ع\p{M}*ل\p{M}*م\p{M}*\s+$");
        static readonly Regex StoreAfter = new Regex(@"^\s+(?:ال)?متجر");

        public static string Mark(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Contains(Tag)) return text;
            var off = new List<KeyValuePair<int, int>>();
            foreach (Match m in Skip.Matches(text)) off.Add(new KeyValuePair<int, int>(m.Index, m.Index + m.Length));
            foreach (Match m in Word.Matches(text))
            {
                int at = m.Index, end = m.Index + m.Length;
                bool inside = false;
                foreach (var r in off) if (at < r.Value && end > r.Key) { inside = true; break; }
                if (inside) continue;
                string before = text.Substring(Math.Max(0, at - 12), at - Math.Max(0, at - 12)), after = text.Substring(end);
                if (m.Value.EndsWith("ك") && TeachBefore.IsMatch(before)) continue;      // «علّم مساعدك»
                if (m.Value.EndsWith("مساعد") && StoreAfter.IsMatch(after)) continue;   // «مساعد المتجر» / «مساعد متجري»
                if (Already.IsMatch(after)) return text;                                // «المساعد (البوت)» / «المساعد البوت» already
                var smart = Smart.Match(after);
                if (smart.Success) end += smart.Length;
                return text.Substring(0, end) + " " + Tag + text.Substring(end);
            }
            return text;
        }

        // the text as it goes out from this store: marked only when it is Sellybot's own
        public static string ForStore(StoreInfo s, string text) { return s != null && s.Slug == SiteBot.Slug ? Mark(text) : text; }
        public static string ForStore(SqlConnection c, int storeId, string text) { return storeId > 0 && storeId == SiteId(c) ? Mark(text) : text; }

        static int siteId; static DateTime siteAt;
        static int SiteId(SqlConnection c)
        {
            if (siteId > 0 && DateTime.UtcNow - siteAt < TimeSpan.FromMinutes(10)) return siteId;
            try
            {
                using (var cmd = Db.Cmd(c, "SELECT Id FROM dbo.Stores WHERE Slug=@s", "@s", SiteBot.Slug))
                {
                    var v = cmd.ExecuteScalar();
                    if (v is int) { siteId = (int)v; siteAt = DateTime.UtcNow; }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
            return siteId;
        }
    }
}
