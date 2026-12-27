// Two bots talking (2026-11-29, the user): a merchant's number that has its own auto-reply bot answered Sellybot's message, and the
// two bots went on answering each other, every turn paid for. WhatsAppBot.Reply asks Seen before writing: when the other side is a
// bot, that message gets no answer and the chat shows as needing someone. The assistant is NOT switched off there (2026-12-09, the
// user: «لما يكتشف انه بوت مايردش عليه بس مايقفلش الرد»: the merchant may come back later with a question): with no answer the other
// bot goes quiet, and once its messages are older than the 30 minutes below the next message is read afresh and answered.
//
// A bot gives itself away in two ways, read from the last 30 minutes of the chat:
//   - too fast to type: a long message (40+ letters) right after our reply, faster than 8 letters a second, within 20 seconds; twice;
//     (2026-12-22, the user: a merchant pasted his course data 52 seconds after our reply on Sellybot's number, it read as a bot, and his
//     next three messages went unanswered for 13 minutes. Another bot answers in seconds; a person reads, copies and pastes first)
//   - the same thing again: a long message (30+ letters) that mostly repeats one they sent before (most of its words), once it
//     came fast or a second time;
// and many replies: more than 14 of ours in 30 minutes when the other side answered within 3 seconds at least 6 times (a person
// reads first), or more than 30 whatever it looks like. (2026-11-30: «more than 14» alone silenced a real merchant signing up.)
// A message that repeats an earlier one with other numbers is a person correcting it, not a bot (2026-12-13, the user: a merchant sent
// «سعر الشحن للدلتا … 7», then pasted it again with 70 five seconds after our reply, and every message after it went unanswered).
// On Sellybot's own number one message is enough (own, 2026-12-26, daily review: a merchant's number with a WhatsApp Business AI on it
// answered our welcome messages with long replies in the same minute, and سيلّي answered it four times, said «جاري رفع الداتا» and opened
// a support ticket): a long message (AutoLen letters or more) less than FastSecs after one of ours can't be typed by a person ("auto").
// Only that message is skipped, as above: the next one is read afresh.
// Neither rule counts the merchant's own burst (2026-12-27, store 296 «Sandogi»: he sent «كود حسابي …» and, 3 seconds later, his
// assistant's instructions to add. The code's «ابعت ملفاتك» went out between the two in the same second, the instructions read as an
// auto-reply, and no one answered him): he wrote, our code answered at once (no reply of Claude's comes within InstantSecs: the
// WhatsApp debounce alone is 4 seconds), and the long message came less than FastSecs after his own. He sent both together, before ours.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RiwaqChat
{
    public static class BotLoop
    {
        public class Msg { public bool Customer, Owner; public string Body; public DateTime At; }

        const double TypeSpeed = 8;          // letters a second no one types on a phone
        const int FastLen = 40, SameLen = 30, MaxReplies = 14, MaxRepliesAny = 30, InstantAnswers = 6;
        const double InstantSecs = 3;
        const double FastSecs = 20;         // a paste after this long is a person
        const double SameShare = 0.6;
        public const int AutoLen = 200;

        // newestFirst: the chat's messages, newest first; own = Sellybot's own number. Returns why it looks like a bot, or null.
        public static string Seen(List<Msg> newestFirst, DateTime nowUtc, bool own = false)
        {
            var list = newestFirst.Where(m => m.At > nowUtc.AddMinutes(-30)).Reverse().ToList();   // oldest first
            int ours = list.Count(m => !m.Customer && !m.Owner);
            if (ours == 0) return null;
            if (own && list.Count >= 2 && list[list.Count - 1].Customer && (list[list.Count - 1].Body ?? "").Trim().Length >= AutoLen)
            {
                var last = list[list.Count - 1]; int k = list.FindLastIndex(list.Count - 2, m => !m.Customer && !m.Owner);
                if (k >= 0 && (last.At - list[k].At).TotalSeconds < FastSecs && !Burst(list, list.Count - 1, k)) return "auto";
            }
            if (ours > MaxRepliesAny) return "replies";
            int fast = 0, same = 0, fastSame = 0, instant = 0;
            var before = new List<KeyValuePair<HashSet<string>, string>>();   // an earlier message's words, and its numbers
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (!m.Customer) continue;
                string body = (m.Body ?? "").Trim();
                // the first message after one of ours: how fast it came
                bool quick = false;
                if (i > 0 && !list[i - 1].Customer && !list[i - 1].Owner && (m.At - list[i - 1].At).TotalSeconds < InstantSecs) instant++;
                if (i > 0 && !list[i - 1].Customer && !list[i - 1].Owner && body.Length >= FastLen && !Burst(list, i, i - 1))
                {
                    double secs = Math.Max(0.5, (m.At - list[i - 1].At).TotalSeconds);
                    if (secs < FastSecs && body.Length / secs > TypeSpeed) { fast++; quick = true; }
                }
                var words = Words(body); string nums = Nums(body);
                if (body.Length >= SameLen && words.Count >= 4 && before.Any(b => Share(words, b.Key) >= SameShare && b.Value == nums)) { same++; if (quick) fastSame++; }
                if (words.Count >= 4) before.Add(new KeyValuePair<HashSet<string>, string>(words, nums));
            }
            if (ours > MaxReplies && instant >= InstantAnswers) return "replies";
            if (fast >= 2) return "fast";
            if (fastSame >= 1 || same >= 2) return "same";
            return null;
        }

        // list[i] is the merchant's own burst around our message list[ours]: his message just before ours, ours an instant answer to it
        // (code, not Claude), and list[i] less than FastSecs after his own
        static bool Burst(List<Msg> list, int i, int ours)
        {
            if (ours < 1 || i <= ours) return false;
            var his = list[ours - 1];
            return his.Customer && !his.Owner && (list[ours].At - his.At).TotalSeconds <= InstantSecs && (list[i].At - his.At).TotalSeconds < FastSecs;
        }

        static HashSet<string> Words(string t)
        {
            t = Crm.Fold(t ?? "");
            return new HashSet<string>(Regex.Split(t, @"[^\p{L}\p{N}]+").Where(w => w.Length > 1));
        }

        // the numbers in a message, in order (Arabic digits read as Western): «… 7» and «… 70» differ
        static string Nums(string t)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var ch in t ?? "") sb.Append(ch >= '\u0660' && ch <= '\u0669' ? (char)('0' + ch - '\u0660') : ch >= '\u06F0' && ch <= '\u06F9' ? (char)('0' + ch - '\u06F0') : ch);
            return string.Join(",", Regex.Matches(sb.ToString(), @"\d+").Cast<Match>().Select(m => m.Value.TrimStart('0')));
        }

        // how much of the smaller message's words are in the other
        static double Share(HashSet<string> a, HashSet<string> b)
        {
            int small = Math.Min(a.Count, b.Count);
            return small == 0 ? 0 : (double)a.Count(b.Contains) / small;
        }
    }
}
