// How much of a chat the assistant reads, kept still so Claude's prompt cache can be read again (the user, 2026-12-10: a reply cost
// ~9,400 units where the plans assumed 3,700; half of it was text read at full price every time).
// The old window was "the last 12 turns": once a chat passed 12, every new message moved its start, so the whole history was new text
// to Claude each time and nothing of it was read from the cache. Now the start stays put while the window grows from Min to Max turns,
// then jumps forward once: the history before the newest turn is the same bytes as last time, and costs a tenth.
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace RiwaqChat
{
    public static class HistoryWindow
    {
        public const int Min = 12, Max = 18;
        // the first message id of the turn each chat's window starts at (in memory: a restart only costs one uncached reply)
        static readonly ConcurrentDictionary<string, long> Anchors = new ConcurrentDictionary<string, long>();

        // firstIds: each turn's first message id, oldest first; customer: whether that turn is the customer's. Returns the index to start at.
        public static int Start(string key, IList<long> firstIds, IList<bool> customer)
        {
            int k = firstIds.Count;
            if (k <= Min) return 0;
            long a;
            if (key != null && Anchors.TryGetValue(key, out a))
            {
                int i = IndexOf(firstIds, a);
                if (i >= 0 && k - i <= Max) return i;
            }
            int s = k - Min;
            while (s < k - 1 && !customer[s]) s++;   // the window starts with the customer's turn
            if (key != null)
            {
                if (Anchors.Count > 20000) Anchors.Clear();
                Anchors[key] = firstIds[s];
            }
            return s;
        }

        // the site chat sends its whole conversation: the start moves in steps of 6, so the window is 12 to 17 messages
        public static int Start(int count) { return count <= Min ? 0 : (count - Min) / 6 * 6; }

        static int IndexOf(IList<long> ids, long v) { for (int i = 0; i < ids.Count; i++) if (ids[i] == v) return i; return -1; }
    }
}
