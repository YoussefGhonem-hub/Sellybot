// A customer often writes one question in pieces («في شرا ثابت» … «ولا لازم ايجار»). Each piece starts its own reply run (WhatsApp,
// Messenger / Instagram, Telegram), which waits a few seconds (Debounce) and then answers. When the next piece came while the
// assistant was still writing, the first answer went out anyway, made from half the question (2026-12-01: «شرا» read as a product's
// purchase price, then a second answer to both). Now each run marks its message here when it starts, and checks right before it
// saves and sends: a newer message's run is on its way, so this answer is dropped and that run answers all the pieces together.
// In memory only: a restart loses the waiting runs as well.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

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
    }
}
