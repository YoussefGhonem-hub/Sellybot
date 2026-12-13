// The admin lists paged on the server, 10 a page (the user's rule for admin lists that grow with the stores, 2026-12-04, and
// «كل ليست فيها 10 items» 2026-12-13): the page asked for (?page=, or the list's own name when one handler has two lists), moved
// back to the last page when it's past the end, the search as typed (?q=), and the LIKE pattern for it.
// Lists that already page on their own (TicketsPage, TrialCalls.Page, WhatsApp.Page, MetaEasy.ForAdmin) keep their code.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace RiwaqChat
{
    public static class AdminPage
    {
        public const int Per = 10;

        /// the page asked for (1 when missing or not a number)
        public static int Num(HttpRequest req, string name = "page") { int v; return int.TryParse(req.QueryString[name], out v) && v > 0 ? v : 1; }

        /// the search as typed, trimmed, at most 80 letters
        public static string Q(HttpRequest req, string name = "q") { return Cut(req.QueryString[name]); }
        public static string Cut(string q) { q = (q ?? "").Trim(); return q.Length > 80 ? q.Substring(0, 80) : q; }

        /// "%q%" with LIKE's own marks taken literally
        public static string Like(string q) { return "%" + (q ?? "").Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%"; }

        /// how many pages this many rows make, and the page moved inside them (past the end: the last page)
        public static int Fit(int page, int total, out int pages) { pages = Math.Max(1, (total + Per - 1) / Per); return Math.Max(1, Math.Min(page, pages)); }

        /// one page of a list already in memory
        public static List<T> Slice<T>(IEnumerable<T> all, int page) { return all.Skip((page - 1) * Per).Take(Per).ToList(); }

        /// the pager's numbers into an answer: page, pages, total, perPage (with a prefix when the answer has two lists: "links" → linksPage …)
        public static void Put(Dictionary<string, object> d, string prefix, int page, int pages, int total)
        {
            string k(string n) { return string.IsNullOrEmpty(prefix) ? n : prefix + char.ToUpperInvariant(n[0]) + n.Substring(1); }
            d[k("page")] = page; d[k("pages")] = pages; d[k("total")] = total; d[k("perPage")] = Per;
        }
    }
}
