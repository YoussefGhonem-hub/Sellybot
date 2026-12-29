// A customer often writes one question in pieces («في شرا ثابت» … «ولا لازم ايجار»). Each piece starts its own reply run (WhatsApp,
// Messenger / Instagram, Telegram), which waits a few seconds (Debounce) and then answers. When the next piece came while the
// assistant was still writing, the first answer went out anyway, made from half the question (2026-12-01: «شرا» read as a product's
// purchase price, then a second answer to both). Now each run marks its message here when it starts, and checks right before it
// saves and sends: a newer message's run is on its way, so this answer is dropped and that run answers all the pieces together.
// In memory only: a restart loses the waiting runs as well.
// The newer run can also FINISH first (2026-12-29, a merchant sent 8 pictures and then a line of words: the answer to all of it went
// out, and 4 seconds later the older run, still looking at the pictures, sent its own, which said the opposite). So a message that got
// its answer (Said) stays marked until every run of the chat has ended, and the older run is dropped then too.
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
        class Chat { public int Runs; public readonly HashSet<long> Live = new HashSet<long>(); public long Answered; }
        static readonly Dictionary<string, Chat> chats = new Dictionary<string, Chat>();

        // at the start of a reply run (before its wait); each Mark has its Done
        public static void Mark(string chat, long rowId)
        {
            lock (chats) { Chat x; if (!chats.TryGetValue(chat, out x)) chats[chat] = x = new Chat(); x.Runs++; x.Live.Add(rowId); }
        }

        // right before saving / sending: a newer message of this chat has its own run going, or already got its answer
        public static bool Stale(string chat, long rowId)
        {
            lock (chats) { Chat x; return chats.TryGetValue(chat, out x) && (x.Answered > rowId || x.Live.Any(v => v > rowId)); }
        }

        // this run's answer is on its way (right after Stale said no): older runs still writing are dropped
        public static void Said(string chat, long rowId) { lock (chats) { Chat x; if (chats.TryGetValue(chat, out x) && x.Answered < rowId) x.Answered = rowId; } }

        // at the end of the run; the chat is forgotten with its last run
        public static void Done(string chat, long rowId)
        {
            lock (chats) { Chat x; if (!chats.TryGetValue(chat, out x)) return; x.Live.Remove(rowId); if (--x.Runs <= 0) chats.Remove(chat); }
        }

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
