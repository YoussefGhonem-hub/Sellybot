// A customer often writes one question in pieces («في شرا ثابت» … «ولا لازم ايجار»). Each piece starts its own reply run (WhatsApp,
// Messenger / Instagram, Telegram), which waits a few seconds (Debounce) and then answers. When the next piece came while the
// assistant was still writing, the first answer went out anyway, made from half the question (2026-12-01: «شرا» read as a product's
// purchase price, then a second answer to both). Now each run marks its message here when it starts, and checks right before it
// saves and sends: a newer message's run is on its way, so this answer is dropped and that run answers all the pieces together.
// In memory only: a restart loses the waiting runs as well.
//
// The same reply again (2026-12-26, daily review: one waiting line went out again and again in a chat while the customer waited for
// the owner). Right before it is sent, the assistant's own reply is held up against what the store already sent in this chat in the
// last RepeatHours (Repeat): the very same words, with case, Arabic letter forms, emoji, punctuation and spaces aside, are not sent
// again, and the channel keeps why (WaTrace "repeat"). The owner's own messages are not counted, a reply that carries product pictures
// still goes, and the fixed messages (the welcome, «تفاصيل», the empty-reply line, order confirmations…) never come here.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RiwaqChat
{
    public static class Turns
    {
        static readonly ConcurrentDictionary<string, long> newest = new ConcurrentDictionary<string, long>();

        // at the start of a reply run (before its wait)
        public static void Mark(string chat, long rowId) { newest.AddOrUpdate(chat, rowId, (k, old) => Math.Max(old, rowId)); }

        // right before saving / sending: a newer message of this chat started its own run
        public static bool Stale(string chat, long rowId) { long v; return newest.TryGetValue(chat, out v) && v > rowId; }

        // at the end of the run: forget it, unless a newer one took its place
        public static void Done(string chat, long rowId) { ((ICollection<KeyValuePair<string, long>>)newest).Remove(new KeyValuePair<string, long>(chat, rowId)); }

        public const int RepeatHours = 6;
        public const string RepeatWhy = "المساعد كتب نفس الرد اللي اتبعت في المحادثة دي في آخر 6 ساعات، فماتبعتش تاني";
        // earlier = the store's messages in this chat in the last RepeatHours (not the owner's)
        public static bool Repeat(string answer, IEnumerable<string> earlier)
        {
            var a = Plain(answer);
            return a.Length > 0 && earlier != null && earlier.Any(e => Plain(e) == a);
        }
        public static string Plain(string t)
        {
            t = Crm.Fold(t ?? "");
            t = Regex.Replace(Regex.Replace(t, @"[\p{Mn}\uFE0F\u200D\u20E3]", ""), @"[\p{Cs}\p{So}\p{Sk}]", " ");   // emoji
            t = Regex.Replace(t, @"\p{P}", " ");
            return Regex.Replace(t, @"\s+", " ").Trim();
        }
    }
}
