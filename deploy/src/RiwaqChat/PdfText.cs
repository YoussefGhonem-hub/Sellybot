// A PDF's text read in code, no AI (PdfPig): every glyph comes with its place on the page, and the text is built back from
// those places. Arabic needs the most care: a PDF keeps it as drawn, right to left, so each line is put back in reading
// order here, with the numbers and English inside it the way the Unicode bidi rules showed them (UAX #9: "2-3" after Arabic
// is drawn "3-2", "99.9%" is drawn "%99.9", "Johnson's 150" stays as is). A table with drawn borders is read cell by cell, so
// a cell that wraps to a second line stays one cell; under a header row each row comes out "header: value | …", the way an
// Excel file is read (Extract.Excel). A heading comes out "## …"; a line every page repeats (a table's header, a page
// number) once or not at all.
// Read() also says whether the text can be trusted (Ok). When it can't, the file goes to Claude as before (PdfReads), so a
// wrong name or price never reaches the assistant: a scan with no text; a font with no letter map (gibberish); Arabic drawn
// as dotless shapes plus loose dots that the Calibri map doesn't know (Calibri itself, from Excel and Word, is read through
// the map: see "Calibri's Arabic"); Arabic that still came out reversed, in pieces or glued.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;

namespace RiwaqChat
{
    public static partial class PdfText
    {
        public class Result
        {
            public string Text = "";
            public bool Ok;
            public string Why = "";                     // when not Ok: what was wrong (for the log)
            public int Pages, TextPages, Chars, Loose;   // Loose: dots and shapes left unread (Calibri)
            public long Ms;
        }

        // one glyph (with the zero-width pieces drawn on it, if any)
        sealed class G
        {
            public string V; public double L, R, Y, Size, Ink, InkY, IL, IR, IB, IT; public bool Space, Calibri, Dot; public int I;
            public List<G> Parts;
            public double X => (L + R) / 2;
        }

        // Xs: each cell's left and right on the page, to put a row with an empty cell under the right headers
        sealed class Line { public double Y, Size; public List<string> Cells; public List<double[]> Xs; public bool Table, Ruled; public double Gap = 1e9, Head; }   // Gap: room left at the line's end; Head: its first word's width

        sealed class Stats { public int Bad, All, Arabic, Loose, Other, Letters; }

        public static Result Read(byte[] pdf, int maxPages = 600)
        {
            var res = new Result(); var sw = Stopwatch.StartNew();
            var pages = new List<List<Line>>(); var st = new Stats();
            try
            {
                using (var doc = PdfDocument.Open(pdf, new ParsingOptions { UseLenientParsing = true, SkipMissingFonts = true }))
                {
                    res.Pages = doc.NumberOfPages;
                    var producer = doc.Information?.Producer ?? "";
                    office = producer.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0;
                    word = office && producer.IndexOf("Word", StringComparison.OrdinalIgnoreCase) >= 0;
                    excel = office && producer.IndexOf("Excel", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (res.Pages > maxPages) { res.Why = "pages:" + res.Pages; return res; }
                    for (int p = 1; p <= res.Pages; p++)
                    {
                        var lines = PageLines(doc.GetPage(p), st);
                        if (lines.Sum(l => l.Cells.Sum(c => c.Length)) >= 20) res.TextPages++;
                        pages.Add(lines);
                    }
                }
            }
            catch (Exception ex) { res.Why = "open:" + ex.GetType().Name; res.Ms = sw.ElapsedMilliseconds; return res; }
            finally { office = word = excel = arabicPage = false; }

            res.Text = Join(pages);
            res.Chars = res.Text.Length;
            res.Why = Check(res, st); res.Loose = st.Loose;
            res.Ok = res.Why == "";
            res.Ms = sw.ElapsedMilliseconds;
            return res;
        }

        // ================================================================ a page

        // the page's glyphs, in drawing order
        static List<G> Glyphs(Page page, Stats st)
        {
            var src = page.Letters;
            var gs = new List<G>(src.Count);
            for (int i = 0; i < src.Count; i++)
            {
                var l = src[i];
                if (l.TextOrientation != TextOrientation.Horizontal || string.IsNullOrEmpty(l.Value)) continue;
                double a = l.StartBaseLine.X, b = l.EndBaseLine.X;
                var box = l.GlyphRectangle;
                bool calibri = (l.FontName ?? "").IndexOf("Calibri", StringComparison.OrdinalIgnoreCase) >= 0;
                // Calibri's dots drawn as their own piece: no width, ink, any label (a letter, a space)
                bool dot = calibri && Math.Abs(b - a) < 0.01 && box.Height > 0.01 && box.Width > 0.01 && !IsMark(l.Value);
                var v = dot ? "·" : Clean(l.Value, st);
                if (v.Length == 0) continue;
                gs.Add(new G { V = v, L = Math.Min(a, b), R = Math.Max(a, b), Y = l.StartBaseLine.Y, Size = l.PointSize > 0 ? l.PointSize : 10, Space = !dot && v.Trim().Length == 0, I = i,
                               Ink = (box.Left + box.Right) / 2, InkY = (box.Bottom + box.Top) / 2, IL = box.Left, IR = box.Right, IB = box.Bottom, IT = box.Top, Calibri = calibri, Dot = dot });
            }
            return gs;
        }

        static List<Line> PageLines(Page page, Stats st)
        {
            var gs = Glyphs(page, st);
            if (gs.Count == 0) return new List<Line>();
            Calibri(gs, st);
            foreach (var g in gs) if (!g.Space && IsArabicLetter(g.V[0]) && g.R - g.L < 0.01) st.Loose++;

            // pieces go with the glyph they're drawn on (of the glyphs next to them in drawing order, the one that covers them): a
            // zero-width piece (a ligature's second letter) and a vowel mark (ـَ ـّ), placed by its ink, since its pen position
            // can sit on the letter before («مُرطِّب»: the kasra's pen is on the ب, its ink under the ط)
            var byI = gs.ToDictionary(g => g.I);
            bool widths = gs.Count(g => !g.Space && g.R - g.L > 0.01) >= 0.5 * gs.Count(g => !g.Space);
            var pieces = new HashSet<G>();
            foreach (var z in gs)
            {
                bool mark = IsMark(z.V);
                if (z.Space || (!mark && (!widths || z.R - z.L > 0.01))) continue;
                double zx = mark ? z.Ink : z.L;
                G best = null; double off = double.MaxValue;
                foreach (var d in new[] { 1, -1, 2, -2, 3, -3, 4, -4 })
                {
                    G h; if (!byI.TryGetValue(z.I + d, out h) || h.Space || pieces.Contains(h) || IsMark(h.V) || (widths && h.R - h.L <= 0.01)) continue;
                    if (Math.Abs(h.Y - z.Y) >= h.Size) continue;
                    double o = zx < h.L ? h.L - zx : zx > h.R ? zx - h.R : 0;
                    if (o <= h.Size * 0.3 && o < off - 1e-6) { best = h; off = o; }
                }
                if (best != null) { (best.Parts ?? (best.Parts = new List<G>())).Add(z); pieces.Add(z); }
            }
            var glyphs = gs.Where(g => !pieces.Contains(g)).ToList();
            int pa = 0, pl = 0; foreach (var g in glyphs) Count(g.V, ref pa, ref pl);
            arabicPage = pa > 0 && pa >= pl;
            bool spaces = glyphs.Count(g => g.Space) >= glyphs.Count * 0.04;   // the file writes its spaces (Office does): a gap with none is a new cell

            // a table with drawn borders: glyphs inside a cell are read with that cell
            var rules = Rules(page);
            var lines = new List<Line>();
            var free = glyphs;
            if (rules.V.Count >= 2 && rules.H.Count >= 2)
            {
                var cells = new Dictionary<string, List<G>>(); var boxes = new Dictionary<string, double[]>();
                free = new List<G>();
                foreach (var g in glyphs)
                {
                    var box = CellOf(rules, g.X, g.Y + g.Size * 0.3);
                    if (box == null) { free.Add(g); continue; }
                    var key = Math.Round(box[0]) + ":" + Math.Round(box[1]) + ":" + Math.Round(box[2]) + ":" + Math.Round(box[3]);
                    List<G> c; if (!cells.TryGetValue(key, out c)) { cells[key] = c = new List<G>(); boxes[key] = box; }
                    c.Add(g);
                }
                // rows: cells with the same top, in the table's direction (the whole table's letters decide it, so a row that
                // happens to have more English than Arabic, «عطر Head & Shoulders», keeps the order of the rows around it)
                int tar = 0, tla = 0; foreach (var g in cells.Values.SelectMany(x => x)) Count(g.V, ref tar, ref tla);
                bool rtl = tar > 0 && tar >= tla;
                // a cell's side says its direction where the page has Arabic cells on both sides (Excel's "General" alignment:
                // a cell that opens with a number or English is read left to right and sits apart from the Arabic ones; which side
                // is which depends on the sheet, so the side most Arabic cells take is the right-to-left one). Where every cell
                // sits on one side (set by hand), it says nothing
                var side = cells.Keys.ToDictionary(k => k, k => Align(cells[k], boxes[k][0], boxes[k][1]));
                int pol = Polarity(cells.Keys.Select(k => (cells[k], side[k])));
                foreach (var row in cells.Keys.GroupBy(k => Math.Round(boxes[k][2] * 2) / 2))
                {
                    var cs = row.Select(k => new { box = boxes[k], text = CellText(cells[k], spaces, pol == 0 || side[k] == 0 ? 0 : side[k] == pol ? 1 : -1) }).Where(c => c.text.Length > 0).ToList();
                    if (cs.Count == 0) continue;
                    var ordered = rtl ? cs.OrderByDescending(c => c.box[0]).ToList() : cs.OrderBy(c => c.box[0]).ToList();
                    var gl = row.SelectMany(k => cells[k]).Where(g => !g.Space).ToList();
                    lines.Add(new Line { Y = gl.Max(g => g.Y), Size = Median(gl.Select(g => g.Size)), Cells = ordered.Select(c => c.text).ToList(),
                                         Xs = ordered.Select(c => new[] { c.box[0], c.box[1] }).ToList(), Table = ordered.Count > 1, Ruled = true });
                }
            }
            // a paragraph's lines: a line that ran to the left edge wrapped, so the next one goes on with it (its numbers come
            // after the Arabic that ended the line above: W2)
            var rowsFree = Baselines(free).Where(r => r.Any(g => !g.Space)).ToList();
            double edge = rowsFree.Count == 0 ? 0 : rowsFree.Min(r => r.Where(g => !g.Space).Min(g => g.L));
            double redge = rowsFree.Count == 0 ? 0 : rowsFree.Max(r => r.Where(g => !g.Space).Max(g => g.R));
            var split = rowsFree.Select(r => Split(r, spaces)).ToList();
            // a table with no borders: a cell's side is where it lines up with the cells above and below it (cells of another
            // width: the same text twice lines up on both sides)
            var tcells = split.Where(s => s.Count > 1).SelectMany(s => s).ToList();
            if (tcells.Count >= 6)
                foreach (var c in tcells)
                {
                    int r = 0, l = 0;
                    foreach (var o in tcells)
                    {
                        bool sr = Math.Abs(o.R - c.R) < 0.8, sl = Math.Abs(o.L - c.L) < 0.8;
                        if (sr && !sl) r++; else if (sl && !sr) l++;
                    }
                    c.Side = r >= 2 && l < 2 ? 1 : l >= 2 && r < 2 ? -1 : 0;
                }
            int tpol = Polarity(tcells.Select(c => (c.Gs, c.Side)));
            foreach (var c in tcells) c.Side = tpol == 0 || c.Side == 0 ? 0 : c.Side == tpol ? 1 : -1;
            Line before = null; List<G> beforeRow = null;
            for (int n = 0; n < rowsFree.Count; n++)
            {
                var row = rowsFree[n];
                bool cont = false;
                if (before != null && before.Cells.Count == 1 && arabicPage)
                {
                    double size = before.Size;
                    cont = before.Y - Median(row.Select(g => g.Y)) <= size * 1.9 && beforeRow.Where(g => !g.Space).Min(g => g.L) <= edge + size * 2
                           && EndsArabic(before.Cells[0]);
                }
                var line = Build(row, split[n], cont);
                if (line.Cells.Count == 1)
                {
                    // the room the line left at its end, and how wide its first word is: a line whose paragraph's next word
                    // would have fit in that room ended there (a new paragraph), one with less room wrapped
                    int ar = 0, la = 0; Count(line.Cells[0], ref ar, ref la);
                    bool rtl = ar > 0 && (arabicPage || ar >= la);
                    var o = row.OrderBy(g => g.X).ToList(); if (rtl) o.Reverse();
                    int a = o.FindIndex(g => !g.Space), b = a; double gap = line.Size * 0.25;
                    while (b + 1 < o.Count && !o[b + 1].Space && (rtl ? o[b].L - o[b + 1].R : o[b + 1].L - o[b].R) < gap) b++;
                    line.Head = a < 0 ? 0 : rtl ? o[a].R - o[b].L : o[b].R - o[a].L;
                    var ink = o.Where(g => !g.Space).ToList();
                    line.Gap = rtl ? ink.Min(g => g.L) - edge : redge - ink.Max(g => g.R);
                }
                if (line.Cells.Count > 0) { lines.Add(line); before = line; beforeRow = row; }
            }
            return lines.OrderByDescending(l => l.Y).ToList();
        }

        // a cell's side: 1 when its text sits on the right (a right-to-left line), -1 on the left, 0 when it fills the cell
        static int Align(List<G> gs, double left, double right)
        {
            var ink = gs.Where(g => !g.Space).ToList();
            if (ink.Count == 0) return 0;
            double size = Median(ink.Select(g => g.Size)), lg = ink.Min(g => g.L) - left, rg = right - ink.Max(g => g.R);
            return Math.Abs(lg - rg) <= size ? 0 : rg < lg ? 1 : -1;
        }

        // the side right-to-left cells take (1 right, -1 left), or 0 when the sides tell nothing: cells with Arabic in them on
        // both sides, at least two on each (one stray cell is not a pattern)
        static int Polarity(IEnumerable<(List<G> gs, int side)> cells)
        {
            int r = 0, l = 0;
            foreach (var c in cells)
            {
                if (c.side == 0 || !c.gs.Any(g => g.V.Length > 0 && IsArabicLetter(g.V[0]))) continue;
                if (c.side > 0) r++; else l++;
            }
            return r < 2 || l < 2 ? 0 : r >= l ? 1 : -1;
        }

        // the last letter is English (with or without a number after it): the line ends inside an English run
        static bool EndsLatin(string s)
        {
            for (int i = s.Length - 1; i >= 0; i--) if (char.IsLetter(s[i])) return s[i] < 0x250;
            return false;
        }

        // the line opens with English or a number
        static bool StartsLatin(string s)
        {
            var t = s.TrimStart();
            return t.Length > 0 && ((t[0] >= '0' && t[0] <= '9') || (t[0] < 0x250 && char.IsLetter(t[0])));
        }

        // the last letter is Arabic (the next line of the paragraph has Arabic before it)
        static bool EndsArabic(string s)
        {
            for (int i = s.Length - 1; i >= 0; i--)
            {
                if (IsArabicLetter(s[i])) return true;
                if (char.IsLetter(s[i])) return false;
            }
            return false;
        }

        // glyphs on one baseline
        static List<List<G>> Baselines(List<G> gs)
        {
            var rows = new List<List<G>>();
            foreach (var g in gs.OrderByDescending(g => g.Y))
            {
                List<G> row = null;
                for (int k = rows.Count - 1; k >= 0 && k >= rows.Count - 3; k--)
                    if (Math.Abs(rows[k][0].Y - g.Y) < Math.Max(1.2, Math.Min(rows[k][0].Size, g.Size) * 0.4)) { row = rows[k]; break; }
                if (row == null) rows.Add(row = new List<G>());
                row.Add(g);
            }
            return rows;
        }

        // a piece of a line between wide gaps: its tokens left to right, where it sits, and the side it keeps in its column
        sealed class Piece { public List<string> T = new List<string>(); public List<G> Gs = new List<G>(); public double L = double.MaxValue, R = double.MinValue; public int Side; }

        // a line outside any drawn table: cells where the gap is wide (or, when the file writes its spaces, where there's no space)
        static List<Piece> Split(List<G> row, bool spaces)
        {
            var o = row.OrderBy(g => g.X).ToList();
            double size = Median(o.Where(g => !g.Space).Select(g => g.Size));
            var cells = new List<Piece>(); var cur = new Piece(); G prev = null;
            foreach (var g in o)
            {
                if (prev != null && !g.Space && !prev.Space && !IsMark(g.V))
                {
                    double gap = g.L - prev.R;
                    if (gap > size * 1.6 || (spaces && gap > size * 0.3)) { cells.Add(cur); cur = new Piece(); }
                    else if (gap > size * 0.18 || Mixed(prev, g)) cur.T.Add(" ");
                }
                if (g.Space) { if (cur.T.Count > 0 && cur.T[cur.T.Count - 1] != " ") cur.T.Add(" "); }
                else { cur.T.Add(Cluster(g)); cur.Gs.Add(g); cur.L = Math.Min(cur.L, g.L); cur.R = Math.Max(cur.R, g.R); }
                if (!IsMark(g.V)) prev = g;
            }
            cells.Add(cur);
            return cells.Where(c => c.Gs.Count > 0).ToList();
        }

        static Line Build(List<G> row, List<Piece> cells, bool cont = false)
        {
            var o = row.OrderBy(g => g.X).ToList();
            double size = Median(o.Where(g => !g.Space).Select(g => g.Size));
            int ar = 0, la = 0; foreach (var c in cells) foreach (var t in c.T) Count(t, ref ar, ref la);
            bool rtl = arabicPage ? ar > 0 || cells.Count > 1 : ar > 0 && ar >= la;
            var texts = new List<string>(); var at = new List<double[]>();
            for (int i = 0; i < cells.Count; i++)
            {
                // the paragraph goes on from the line above only in the cell the line starts with (the right one, in Arabic)
                bool first = rtl ? i == cells.Count - 1 : i == 0;
                int side = cells[i].Side == 0 && office && cells.Count > 1 ? Ascending(cells[i].T) : cells[i].Side;
                var t = Logical(cells[i].T, side, cont && first ? Ctx.Arabic : Ctx.None);
                if (t.Length > 0) { texts.Add(t); at.Add(new[] { cells[i].L, cells[i].R }); }
            }
            if (rtl) { texts.Reverse(); at.Reverse(); }
            // a list's bullet or number set apart from its text: one cell
            if (texts.Count > 1 && Regex.IsMatch(texts[0], @"^([•\-–·*▪●◦]|[0-9٠-٩]+[\.\)\-])$"))
            { texts[1] = texts[0] + " " + texts[1]; texts.RemoveAt(0); at[1] = new[] { Math.Min(at[0][0], at[1][0]), Math.Max(at[0][1], at[1][1]) }; at.RemoveAt(0); }
            return new Line { Y = o.Where(g => !g.Space).Select(g => g.Y).DefaultIfEmpty(row[0].Y).Max(), Size = size, Cells = texts, Xs = at, Table = texts.Count > 1 };
        }

        // a bordered cell's text: its lines top to bottom, one after the other. dir: the side the cell's text sits on, where that
        // tells its direction (Excel starts «Garnier بلسم» and «15% خصم» left to right, and puts them on the left)
        static string CellText(List<G> gs, bool spaces, int dir)
        {
            var parts = new List<string>();
            var vis = new List<List<string>>();
            foreach (var row in Baselines(gs))
            {
                var o = row.OrderBy(g => g.X).ToList(); var t = new List<string>(); G prev = null;
                double size = Median(o.Where(g => !g.Space).Select(g => g.Size));
                foreach (var g in o)
                {
                    if (prev != null && !g.Space && !prev.Space && !IsMark(g.V) && (g.L - prev.R > size * (spaces ? 0.3 : 0.18) || Mixed(prev, g))) t.Add(" ");
                    if (g.Space) { if (t.Count > 0 && t[t.Count - 1] != " ") t.Add(" "); }
                    else t.Add(Cluster(g));
                    if (!IsMark(g.V)) prev = g;
                }
                vis.Add(t);
            }
            // a cell is one paragraph (Chrome): each line read with the line before it (Arabic or English that ran on) and, where
            // English runs on to the next line, with that one. Excel lays each line of a cell out on its own
            if (dir == 0 && office && vis.Count == 1) dir = Ascending(vis[0]);
            var first = new List<string>();
            foreach (var t in vis) first.Add(Logical(t, dir, !office && first.Count > 0 && EndsArabic(first[first.Count - 1]) ? Ctx.Arabic : Ctx.None));
            for (int n = 0; n < vis.Count; n++)
            {
                var s = first[n];
                var ctx = office ? Ctx.None : (n > 0 && EndsLatin(first[n - 1]) ? Ctx.LatinBefore : Ctx.None) | (n + 1 < vis.Count && StartsLatin(first[n + 1]) ? Ctx.LatinAfter : Ctx.None);
                if (ctx != Ctx.None) s = Logical(vis[n], dir, ctx | (n > 0 && EndsArabic(first[n - 1]) ? Ctx.Arabic : Ctx.None));
                if (s.Length == 0) continue;
                // a line broken after a hyphen («2-» / «3 أيام») goes on with no space
                if (parts.Count > 0 && Regex.IsMatch(parts[parts.Count - 1], @"[\p{L}\p{N}][\-/]$")) parts[parts.Count - 1] += s; else parts.Add(s);
            }
            return Brackets(string.Join(" ", parts));   // a pair split over two lines
        }

        // Office, a cell whose side can't be seen (it fills its column): left to right when only that reading keeps its number
        // ranges going up («1-3 أيام توصيل»; read right to left, Office's rules would make it «أيام توصيل 3-1»)
        static int Ascending(List<string> visual)
        {
            string rtl = Logical(visual, 1), ltr = Logical(visual, -1);
            return Descending(rtl) && !Descending(ltr) ? -1 : 0;
        }

        static bool Descending(string s)
        {
            foreach (Match m in Regex.Matches(s, @"(?<![0-9.])([0-9]{1,4})-([0-9]{1,4})(?![0-9.])"))
                if (int.Parse(m.Groups[1].Value) > int.Parse(m.Groups[2].Value)) return true;
            return false;
        }

        // an English letter right next to an Arabic letter, or a number drawn right of one (it comes first: «2إلى», «10:00صباحاً»):
        // words PowerPoint drew with no space between («Instagramو»). A number left of the letter comes after it, as in «س1:».
        static bool Mixed(G a, G b)
        {
            char x = a.V[a.V.Length - 1], y = b.V[0];
            bool lx = x < 0x250 && char.IsLetter(x), ly = y < 0x250 && (char.IsLetter(y) || (y >= '0' && y <= '9'));
            return (lx && IsArabicLetter(y)) || (ly && IsArabicLetter(x));
        }

        // a glyph and its pieces; marks in their standard order (ـِّ). A mark drawn twice on one letter is one mark (Excel
        // draws «ـِّ» as a kasra glyph and a shadda glyph); a glyph under the letter shows no mark that goes above it (Word and
        // Excel map their kasra glyph to "kasra + shadda" for the whole file once a «ـِّ» used it, so every «خِ» would read «خِّ»)
        static string Cluster(G g)
        {
            if (g.Parts == null) return g.V;
            var sb = new StringBuilder(g.V);
            foreach (var p in g.Parts.OrderBy(p => p.I))
                foreach (var c in p.V)
                {
                    bool mk = char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark;
                    if (mk && p.V.Length > 1 && p.InkY < g.InkY && "ٍِٕٖ".IndexOf(c) < 0) continue;
                    if (!mk || sb.ToString().IndexOf(c) < 0) sb.Append(c);
                }
            var s = sb.ToString();
            return g.Parts.Any(p => IsMark(p.V)) ? s.Normalize(NormalizationForm.FormC) : s;
        }

        static bool IsMark(string s)
        {
            if (s.Length == 0) return false;
            foreach (var c in s) if (char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) return false;
            return true;
        }

        // ================================================================ drawn table borders

        sealed class Seg { public double At, A, B; }
        sealed class RuleSet { public List<Seg> H = new List<Seg>(), V = new List<Seg>(); }

        static RuleSet Rules(Page page)
        {
            var r = new RuleSet();
            IReadOnlyList<UglyToad.PdfPig.Graphics.PdfPath> paths;
            try { paths = page.ExperimentalAccess.Paths; } catch { return r; }
            foreach (var path in paths)
            {
                if (path.IsClipping || (!path.IsStroked && !path.IsFilled)) continue;
                foreach (var sp in path)
                {
                    if (path.IsFilled && !path.IsStroked)
                    {
                        // a thin filled bar is a line; a bigger fill is a background
                        var bb = sp.GetBoundingRectangle(); if (bb == null) continue; var b = bb.Value;
                        if (b.Height <= 2.5 && b.Width >= 4) r.H.Add(new Seg { At = (b.Bottom + b.Top) / 2, A = b.Left, B = b.Right });
                        else if (b.Width <= 2.5 && b.Height >= 4) r.V.Add(new Seg { At = (b.Left + b.Right) / 2, A = b.Bottom, B = b.Top });
                        else if (sp.IsDrawnAsRectangle && b.Width >= 4 && b.Height >= 4 && path.IsStroked) Box(r, b);
                        continue;
                    }
                    PdfPoint? start = null, last = null;
                    foreach (var c in sp.Commands)
                    {
                        if (c is PdfSubpath.Move m) { start = last = m.Location; }
                        else if (c is PdfSubpath.Line ln) { Edge(r, ln.From, ln.To); last = ln.To; }
                        else if (c is PdfSubpath.Close && start != null && last != null) { Edge(r, last.Value, start.Value); last = start; }
                        else if (c is PdfSubpath.BezierCurve bz) last = bz.EndPoint;
                    }
                }
            }
            r.H = Merge(r.H); r.V = Merge(r.V);
            return r;
        }

        static void Box(RuleSet r, PdfRectangle b)
        {
            r.H.Add(new Seg { At = b.Top, A = b.Left, B = b.Right }); r.H.Add(new Seg { At = b.Bottom, A = b.Left, B = b.Right });
            r.V.Add(new Seg { At = b.Left, A = b.Bottom, B = b.Top }); r.V.Add(new Seg { At = b.Right, A = b.Bottom, B = b.Top });
        }

        static void Edge(RuleSet r, PdfPoint a, PdfPoint b)
        {
            if (Math.Abs(a.Y - b.Y) < 0.8 && Math.Abs(a.X - b.X) >= 4) r.H.Add(new Seg { At = (a.Y + b.Y) / 2, A = Math.Min(a.X, b.X), B = Math.Max(a.X, b.X) });
            else if (Math.Abs(a.X - b.X) < 0.8 && Math.Abs(a.Y - b.Y) >= 4) r.V.Add(new Seg { At = (a.X + b.X) / 2, A = Math.Min(a.Y, b.Y), B = Math.Max(a.Y, b.Y) });
        }

        // segments on one line that touch: one segment
        static List<Seg> Merge(List<Seg> s)
        {
            var outp = new List<Seg>();
            foreach (var g in s.OrderBy(x => x.At).ThenBy(x => x.A))
            {
                var m = outp.LastOrDefault(o => Math.Abs(o.At - g.At) < 1.0 && g.A <= o.B + 2.0);
                if (m != null) { m.B = Math.Max(m.B, g.B); m.A = Math.Min(m.A, g.A); }
                else outp.Add(new Seg { At = g.At, A = g.A, B = g.B });
            }
            return outp;
        }

        // the bordered cell around a point: {left, right, top, bottom}, or null
        static double[] CellOf(RuleSet r, double x, double y)
        {
            double left = double.MinValue, right = double.MaxValue, top = double.MaxValue, bottom = double.MinValue;
            foreach (var v in r.V)
            {
                if (y < v.A - 1 || y > v.B + 1) continue;
                if (v.At <= x && v.At > left) left = v.At;
                if (v.At >= x && v.At < right) right = v.At;
            }
            if (left == double.MinValue || right == double.MaxValue) return null;
            foreach (var h in r.H)
            {
                if (x < h.A - 1 || x > h.B + 1) continue;
                if (h.At >= y && h.At < top) top = h.At;
                if (h.At <= y && h.At > bottom) bottom = h.At;
            }
            if (top == double.MaxValue || bottom == double.MinValue || top - bottom > 400) return null;
            return new[] { left, right, top, bottom };
        }

        // ================================================================ drawing order to reading order

        // Word, Excel and PowerPoint draw digits that open a right-to-left line as Arabic numbers («1-3 أيام» is drawn "3-1"), Chrome as European ones
        // (Excel lays each line of a wrapped cell out on its own: a line that opens with «99.9%» has European digits)
        [ThreadStatic] static bool office, word, excel;
        // the page is mostly Arabic: a line with Arabic in it is a right-to-left one unless its place on the page says otherwise
        [ThreadStatic] static bool arabicPage;

        enum K { R, L, EN, AN, ES, ET, CS, WS, ON }

        static K Kind(string s)
        {
            var c = s[0];
            if (IsArabicLetter(c) || (c >= '֐' && c <= '׿')) return K.R;
            if (c >= '0' && c <= '9') return K.EN;
            if ((c >= '٠' && c <= '٩') || c == '٫' || c == '٬') return K.AN;
            if (c >= '۰' && c <= '۹') return K.EN;
            if (c == ' ' || c == ' ') return K.WS;
            if (c == '+' || c == '-' || c == '−') return K.ES;
            if ("%٪#$€£°‰¢".IndexOf(c) >= 0) return K.ET;
            if (",.:/،".IndexOf(c) >= 0) return K.CS;
            if (char.IsLetter(c)) return K.L;
            return K.ON;
        }

        static bool Num(K k) => k == K.EN || k == K.AN;

        // tokens as seen left to right on the page → the text as read
        // what the line goes on from / on to: a cell's or a paragraph's lines are one text the bidi rules ran over
        [Flags] enum Ctx { None = 0, Arabic = 1, LatinBefore = 2, LatinAfter = 4 }

        static string Logical(List<string> visual, int dir = 0, Ctx ctx = Ctx.None)
        {
            var t = visual.ToList();
            while (t.Count > 0 && t[0] == " ") t.RemoveAt(0);
            while (t.Count > 0 && t[t.Count - 1] == " ") t.RemoveAt(t.Count - 1);
            if (t.Count == 0) return "";
            int ar = 0, la = 0; foreach (var x in t) Count(x, ref ar, ref la);
            List<string> outp;
            bool cont = (ctx & Ctx.Arabic) != 0;
            if (ar == 0 && !cont) outp = t;              // no Arabic: as drawn
            else if (dir > 0) outp = Rtl(t, ctx);
            else if (dir < 0) outp = Ltr(t);
            else if (ar == 0 ? arabicPage : (arabicPage || ar >= la || Kind(Last(t)) == K.R)) outp = Rtl(t, ctx);
            else outp = Ltr(t);
            var s = Regex.Replace(string.Concat(outp), @"\s+", " ").Trim();
            // Word and PowerPoint draw the full stop after English that ends an Arabic line on the English side
            // («أو InstaPay.» comes out «أو .InstaPay»): back after it
            if (office && ar > 0) s = Regex.Replace(s, @"(?<=^|\s)([.,:;!?])([A-Za-z][\w@./'\-]*(?:\s[A-Za-z0-9][\w@./'\-]*)*)(?=$|\s+[ؠ-ي])", "$2$1");
            if (Trace != null) Trace(string.Concat(visual) + "  ⇒" + dir + "⇒  " + s);
            return Brackets(s);
        }

        // the lab's window on each line (null in the site)
        internal static Action<string> Trace = null;

        static string Last(List<string> t) { for (int i = t.Count - 1; i >= 0; i--) { var k = Kind(t[i]); if (k == K.R || k == K.L) return t[i]; } return t[t.Count - 1]; }

        // a right-to-left line: turned around, then each run the bidi rules drew left to right turned back
        static List<string> Rtl(List<string> visual, Ctx ctx = Ctx.None)
        {
            var r = visual.ToList(); r.Reverse();
            var outp = new List<string>(r.Count);
            int i = 0; bool arabicBefore = (ctx & Ctx.Arabic) != 0;
            int firstR = r.FindIndex(x => Kind(x) == K.R), lastR = r.FindLastIndex(x => Kind(x) == K.R);
            if (firstR < 0) firstR = r.Count;
            // English that ran on from the line above: what opens this line, up to its first Arabic word, is the rest of that
            // run («… Extra Fresh 12» / «× 100 مل»)
            if ((ctx & Ctx.LatinBefore) != 0 && firstR > 0)
            {
                int k = firstR - 1; while (k >= 0 && Kind(r[k]) == K.WS) k--;
                if (k >= 0 && !r.Take(k + 1).Any(x => Kind(x) == K.AN)) { var run = r.GetRange(0, k + 1); run.Reverse(); outp.AddRange(run); i = k + 1; }
            }
            while (i < r.Count)
            {
                var k = Kind(r[i]);
                if (k == K.R) { outp.Add(r[i]); arabicBefore = true; i++; continue; }
                // a span with no Arabic letter in it
                int j = i; while (j < r.Count && Kind(r[j]) != K.R) j++;
                var span = r.GetRange(i, j - i);
                // English that runs on to the next line: what's between it and the Arabic before it goes with it
                // («فاين Extra Fresh 12 ×» / «100 مل»)
                if (j == r.Count && i > lastR && lastR >= 0 && (ctx & Ctx.LatinAfter) != 0 && span.Any(x => Kind(x) == K.L) && !span.Any(x => Kind(x) == K.AN))
                {
                    // (only what lies between, past a space: a mark stuck to the Arabic word stays with it, «كود:»; one after the
                    // run stays after it)
                    int s0 = 0; while (s0 < span.Count && Kind(span[s0]) != K.WS && Kind(span[s0]) != K.L && Kind(span[s0]) != K.EN) outp.Add(span[s0++]);
                    while (s0 < span.Count && Kind(span[s0]) == K.WS) outp.Add(span[s0++]);
                    int e = span.FindLastIndex(x => Kind(x) == K.L || Kind(x) == K.EN);
                    var run = span.GetRange(s0, e - s0 + 1); run.Reverse(); outp.AddRange(run); outp.AddRange(span.Skip(e + 1));
                }
                else outp.AddRange(Span(span, arabicBefore || (office && !excel)));
                i = j;
            }
            return outp;
        }

        // what's between two Arabic words, turned around with the line: turned back run by run, as the bidi rules drew it.
        // English with what's between its words, and a European number right after it ("Johnson's 150": W7), is one run; an
        // Arabic number (٣) is its own run. A number is one run with its separators only as the rules join them: "152.50",
        // "10:00", but after Arabic "2-3" is two runs (W2) and "%" stays apart ("99.9%" is drawn "%99.9").
        static List<string> Span(List<string> span, bool arabicBefore)
        {
            var outp = new List<string>(span.Count); int i = 0; bool latin = span.Any(x => Kind(x) == K.L);
            while (i < span.Count)
            {
                var k = Kind(span[i]);
                if (latin && (k == K.L || k == K.EN))
                {
                    int j = i, end = i;
                    while (j < span.Count && Kind(span[j]) != K.AN) { var kj = Kind(span[j]); if (kj == K.L || kj == K.EN) end = j; j++; }
                    var lr = span.GetRange(i, end - i + 1); lr.Reverse(); outp.AddRange(lr);
                    i = end + 1; continue;
                }
                bool en = !arabicBefore && k != K.AN;   // European digits after Arabic are Arabic numbers (W2); ٪ and % join European ones only (W5)
                if (!Num(k) && !(k == K.ET && en && i + 1 < span.Count && Kind(span[i + 1]) == K.EN)) { outp.Add(span[i]); i++; continue; }
                int n = i + 1;
                while (n < span.Count)
                {
                    var kn = Kind(span[n]);
                    if (Num(kn)) { n++; continue; }
                    bool join = n + 1 < span.Count && Num(Kind(span[n + 1])) && (kn == K.CS || (kn == K.ES && en && Kind(span[n + 1]) == K.EN));
                    if (join && word && !en && span[n] == "/") join = false;   // Word draws a date after Arabic part by part
                    if (join) { n += 2; continue; }
                    if (kn == K.ET && en) { n++; continue; }
                    break;
                }
                var run = span.GetRange(i, n - i); run.Reverse(); outp.AddRange(run);
                i = n;
            }
            return outp;
        }

        // a left-to-right line with Arabic in it: each Arabic run (with the numbers inside it) read right to left
        static List<string> Ltr(List<string> t)
        {
            var outp = new List<string>(t.Count); int i = 0;
            while (i < t.Count)
            {
                if (Kind(t[i]) != K.R) { outp.Add(t[i]); i++; continue; }
                int j = i, end = i;
                while (j < t.Count && Kind(t[j]) != K.L) { if (Kind(t[j]) == K.R) end = j; j++; }
                outp.AddRange(Rtl(t.GetRange(i, end - i + 1)));
                i = end + 1;
            }
            return outp;
        }

        // brackets some files draw mirrored in right-to-left text: back the way they were typed
        static string Brackets(string s)
        {
            foreach (var p in new[] { "()", "[]", "{}", "«»" })
            {
                int o = s.IndexOf(p[0]), c = s.IndexOf(p[1]);
                if (c >= 0 && (o < 0 || c < o) && s.LastIndexOf(p[0]) > c)
                {
                    var a = s.ToCharArray();
                    for (int i = 0; i < a.Length; i++) if (a[i] == p[0]) a[i] = p[1]; else if (a[i] == p[1]) a[i] = p[0];
                    s = new string(a);
                }
            }
            return s;
        }

        static bool IsArabicLetter(char c) => (c >= 'ؠ' && c <= 'ي') || (c >= 'ٮ' && c <= 'ۓ') || c == 'ە' || (c >= 'ۺ' && c <= 'ۿ') || (c >= 'ݐ' && c <= 'ݿ');

        static void Count(string s, ref int ar, ref int la)
        {
            foreach (var c in s)
                if (IsArabicLetter(c)) ar++;
                else if (c < '֐' && char.IsLetter(c)) la++;
        }

        // ================================================================ Calibri's Arabic (Excel)
        // Excel draws some Arabic letter groups in Calibri as one dotless shape with the dots as pieces of their own («ير»: a
        // tooth and a ra, two dots under the tooth), and the file's letter map labels each shape and each dot piece with what it
        // was first used for: «سبراي» read «سيراي», «المنزل» «الميننل», «غير» «غ ي». A shape is known here by its size (its
        // width and ink, in ems), and with its dots (how big, where) it says which letters it is: CalibriMap, learned from
        // Excel's own export of every letter pair and triple in Calibri and Calibri bold (pdf-lab: gen-ref.mjs, make-ref.ps1,
        // learn/). A shape or dots the map doesn't know are counted loose: past a few, the file goes to Claude (Check).
        internal sealed class Unit { public string Label; public int[] Sig; public List<int[]> Dots = new List<int[]>(); public double L, R, Y, Size; }

        // each dot piece with the glyph its ink is on, of the glyphs near it in drawing order (Excel draws the dots first)
        static Dictionary<G, List<G>> DotsOn(List<G> gs, out int loose)
        {
            var on = new Dictionary<G, List<G>>(); loose = 0;
            for (int i = 0; i < gs.Count; i++)
            {
                var z = gs[i]; if (!z.Dot) continue;
                G best = null; double score = double.MaxValue, off = 0;
                for (int d = 1; d <= 6; d++)
                    foreach (var k in new[] { i + d, i - d })
                    {
                        if (k < 0 || k >= gs.Count) continue; var h = gs[k];
                        if (h.Dot || h.Space || !h.Calibri || Math.Abs(h.Y - z.Y) > h.Size) continue;
                        double o = z.Ink < h.IL ? h.IL - z.Ink : z.Ink > h.IR ? z.Ink - h.IR : 0;
                        double sc = o + (k < i ? 1e-3 : 0) + d * 1e-5;
                        if (sc < score) { score = sc; best = h; off = o; }
                    }
                if (best == null || off > best.Size * 0.15) { loose++; continue; }
                List<G> l; if (!on.TryGetValue(best, out l)) on[best] = l = new List<G>();
                l.Add(z);
            }
            return on;
        }

        // a shape's size: width (thousandths of an em), ink width and height (hundredths); a dot's size and where its ink sits
        // from the shape's left ink edge and its baseline (hundredths)
        static int[] Sig(G b) => new[] { (int)Math.Round((b.R - b.L) / b.Size * 1000), (int)Math.Round((b.IR - b.IL) / b.Size * 100), (int)Math.Round((b.IT - b.IB) / b.Size * 100) };
        static int[] DotSig(G z, G b) => new[] { (int)Math.Round((z.IR - z.IL) / b.Size * 100), (int)Math.Round((z.IT - z.IB) / b.Size * 100),
                                                 (int)Math.Round((z.Ink - b.IL) / b.Size * 100), (int)Math.Round((z.InkY - b.Y) / b.Size * 100) };

        static void Calibri(List<G> gs, Stats st)
        {
            if (!gs.Any(g => g.Calibri)) return;
            int loose; var on = DotsOn(gs, out loose);
            foreach (var g in gs)
            {
                if (!g.Calibri || g.Dot || g.Space) continue;
                List<G> dots; on.TryGetValue(g, out dots);
                bool known; var t = MapText(g, dots, out known);
                if (t != null) g.V = t;
                else if (known || dots != null) loose++;   // a shape the map knows, with dots it hasn't seen; dots on a shape it doesn't
            }
            gs.RemoveAll(g => g.Dot);
            st.Loose += loose;
        }

        sealed class Shape { public int IW, IH; public List<int[]> Dots; public string Text; }
        static readonly Lazy<Dictionary<int, List<Shape>>> Shapes = new Lazy<Dictionary<int, List<Shape>>>(() =>
        {
            var m = new Dictionary<int, List<Shape>>();
            foreach (var line in CalibriMap.Split('\n'))
            {
                var p = line.Split('|'); if (p.Length != 3) continue;
                var b = p[0].Split(' ').Select(int.Parse).ToArray();
                var s = new Shape { IW = b[1], IH = b[2], Text = p[2], Dots = p[1].Length == 0 ? new List<int[]>() : p[1].Split(';').Select(d => d.Split(' ').Select(int.Parse).ToArray()).ToList() };
                List<Shape> l; if (!m.TryGetValue(b[0], out l)) m[b[0]] = l = new List<Shape>();
                l.Add(s);
            }
            return m;
        });

        // the letters a shape and its dots are (null: not a shape the map has; known: it is, but not with these dots)
        static string MapText(G g, List<G> dots, out bool known)
        {
            known = false;
            var s = Sig(g); var cands = new List<Shape>();
            for (int a = s[0] - 1; a <= s[0] + 1; a++)
            {
                List<Shape> l; if (Shapes.Value.TryGetValue(a, out l)) cands.AddRange(l.Where(e => Math.Abs(e.IW - s[1]) <= 2 && Math.Abs(e.IH - s[2]) <= 2));
            }
            if (cands.Count == 0) return null;
            known = true;
            // the nearest entry whose every dot is one of these (a hamza and three dots differ by an em hundredth or two)
            var ds = dots == null ? new List<int[]>() : dots.Select(z => DotSig(z, g)).ToList();
            string best = null; int bestD = int.MaxValue;
            foreach (var e in cands)
            {
                if (e.Dots.Count != ds.Count) continue;
                var used = new bool[ds.Count]; int sum = 0; bool all = true;
                foreach (var w in e.Dots)
                {
                    int f = -1, fd = int.MaxValue;
                    for (int j = 0; j < ds.Count; j++)
                    {
                        if (used[j] || Math.Abs(w[0] - ds[j][0]) > 1 || Math.Abs(w[1] - ds[j][1]) > 1 || Math.Abs(w[2] - ds[j][2]) > 2 || Math.Abs(w[3] - ds[j][3]) > 2) continue;
                        int d = Math.Abs(w[0] - ds[j][0]) + Math.Abs(w[1] - ds[j][1]) + Math.Abs(w[2] - ds[j][2]) + Math.Abs(w[3] - ds[j][3]);
                        if (d < fd) { fd = d; f = j; }
                    }
                    if (f < 0) { all = false; break; }
                    used[f] = true; sum += fd;
                }
                sum += Math.Abs(e.IW - s[1]) + Math.Abs(e.IH - s[2]);
                if (all && sum < bestD) { bestD = sum; best = e.Text; }
            }
            return best;
        }

        // pdf-lab's learner: a page's Calibri glyphs with their dots, in drawing order
        internal static List<Unit> Units(Page page)
        {
            var gs = Glyphs(page, new Stats()); int loose; var on = DotsOn(gs, out loose);
            var units = new List<Unit>();
            foreach (var g in gs)
            {
                if (!g.Calibri || g.Dot || g.Space) continue;
                var u = new Unit { Label = g.V, Sig = Sig(g), L = g.L, R = g.R, Y = g.Y, Size = g.Size };
                List<G> ds; if (on.TryGetValue(g, out ds)) foreach (var z in ds) u.Dots.Add(DotSig(z, g));
                u.Dots.Sort((p, q) => p[2] != q[2] ? p[2].CompareTo(q[2]) : p[3].CompareTo(q[3]));
                units.Add(u);
            }
            return units;
        }

        // ================================================================ glyph values

        static string Clean(string v, Stats st)
        {
            var sb = new StringBuilder(v.Length);
            foreach (var c0 in v)
            {
                var c = c0;
                st.All++;
                if (c == '�' || c == '\0') { st.Bad++; continue; }
                if (c >= '' && c <= '')
                {
                    // Word's bullets come from the Symbol / Wingdings fonts
                    if ("".IndexOf(c) >= 0) { sb.Append('•'); continue; }
                    st.Bad++; continue;
                }
                if (c == 'ـ' || c == '‌' || c == '‍' || c == '‎' || c == '‏' || c == '­' || (c >= '‪' && c <= '‮') || (c >= '⁦' && c <= '⁩')) continue;
                if (char.IsControl(c)) { if (c == '\t') sb.Append(' '); continue; }
                if (char.IsLetter(c))
                {
                    st.Letters++;
                    if (IsArabicLetter(c) || (c >= 'ﭐ' && c <= '﻿')) st.Arabic++;
                    else if (!(c < 'ɐ' || (c >= 'Ḁ' && c <= 'ỿ'))) st.Other++;   // not Latin, not Arabic: Greek, Cyrillic, CJK… in an Arabic shop's file, a font with no letter map
                }
                sb.Append(c);
            }
            var s = sb.ToString();
            if (s.Length == 0) return s;
            if (s.Any(c => c >= 'ﭐ'))
            {
                s = s.Normalize(NormalizationForm.FormKC);   // presentation forms (ﻻ ﺍﻟ) to letters
                s = Regex.Replace(s, @" (?=\p{Mn})", "");     // a mark's own form (ﱠ) comes with a space before it
            }
            // Persian / Urdu letters some fonts map Arabic ones to (Chrome: ی ھ ک)
            if (s.Any(c => c >= 'ک' && c <= 'ی')) s = s.Replace('ی', 'ي').Replace('ھ', 'ه').Replace('ہ', 'ه').Replace('ک', 'ك');
            return s;
        }

        // ================================================================ the pages together

        static string Join(List<List<Line>> pages)
        {
            // a line on most pages (a table's header, a running title, "صفحة 3 من 100"): once, or not at all if it's just a number
            var seen = new Dictionary<string, int>();
            foreach (var p in pages)
                foreach (var k in p.Select(l => Key(l)).Distinct())
                    seen[k] = seen.TryGetValue(k, out var n) ? n + 1 : 1;
            int many = Math.Max(3, (int)Math.Ceiling(pages.Count * 0.5));
            var shown = new HashSet<string>();
            var sb = new StringBuilder();
            Line header = null;
            // a paragraph's lines are one line of text: a line whose room left at its end couldn't take the next line's first
            // word wrapped, so it goes on in the next one (on the next page too), unless that one is a heading, a list item or
            // set apart
            string pend = null; Line para = null;
            Action flush = () => { if (pend != null) sb.Append(Brackets(pend)).Append('\n'); pend = null; para = null; };
            foreach (var p in pages)
            {
                var body = Median(p.Select(l => l.Size));
                Line prev = null;
                foreach (var l in p)
                {
                    var k = Key(l);
                    if (pages.Count >= 3 && seen[k] >= many)
                    {
                        if (!Regex.IsMatch(k, @"\p{L}{2}") || !shown.Add(k)) continue;
                    }
                    bool apart = prev != null && prev.Y - l.Y > Math.Max(prev.Size, l.Size) * 1.9;
                    bool newPage = prev == null;
                    prev = l;
                    if (!l.Table)
                    {
                        header = null;
                        var t = string.Join(" | ", l.Cells);
                        bool head = l.Cells.Count == 1 && l.Size >= body * 1.25 && t.Length <= 120;
                        if (!head && !apart && para != null && para.Gap <= l.Head + l.Size * 0.6 && l.Cells.Count == 1 && Math.Abs(para.Size - l.Size) <= l.Size * 0.15
                            && !Regex.IsMatch(t, @"^([•\-–·*▪●◦]|[0-9٠-٩]+[\.\)\-]\s)"))
                        {
                            pend += Regex.IsMatch(pend, @"[\p{L}\p{N}][\-/]$") ? t : " " + t;   // «٩٨٧-» / «٦٥٤-٣٢١»: no space
                            para = l; continue;
                        }
                        flush();
                        if (newPage || apart) sb.Append('\n');
                        if (head) sb.Append("## ").Append(t).Append('\n'); else { pend = t; para = l; }
                        continue;
                    }
                    flush();
                    if (newPage || apart) sb.Append('\n');
                    // a table: its header row once, each row under it "header: value | …" (a row with an empty cell: each
                    // value under the header it sits below)
                    if (header != null && l.Cells.SequenceEqual(header.Cells)) continue;
                    if (IsHeader(l.Cells) && (l.Ruled || l.Cells.Count >= 3)) { header = l; sb.Append(string.Join(" | ", l.Cells)).Append('\n'); continue; }
                    var under = header == null ? null : Under(l, header);
                    if (under != null) sb.Append(string.Join(" | ", l.Cells.Select((c, i) => header.Cells[under[i]] + ": " + c))).Append('\n');
                    else sb.Append(string.Join(" | ", l.Cells)).Append('\n');
                }
            }
            flush();
            return Regex.Replace(sb.ToString(), @"\n{3,}", "\n\n").Trim();
        }

        // a header row: every cell words, short, no number in it
        static bool IsHeader(List<string> cells) => cells.Count >= 2 && cells.All(c => c.Length > 0 && c.Length <= 40 && !Regex.IsMatch(c, @"[0-9٠-٩]"));

        // which header each cell of a row sits under (by their places on the page); null when it can't be told one to one
        static int[] Under(Line row, Line head)
        {
            int n = row.Cells.Count;
            if (n == head.Cells.Count) return Enumerable.Range(0, n).ToArray();
            if (row.Xs == null || head.Xs == null || n > head.Cells.Count) return null;
            var at = new int[n]; var used = new HashSet<int>();
            for (int i = 0; i < n; i++)
            {
                double a = row.Xs[i][0], b = row.Xs[i][1], best = double.MinValue; int bj = -1;
                for (int j = 0; j < head.Xs.Count; j++)
                {
                    double over = Math.Min(b, head.Xs[j][1]) - Math.Max(a, head.Xs[j][0]);
                    if (over <= 0) over = -Math.Abs((a + b) / 2 - (head.Xs[j][0] + head.Xs[j][1]) / 2);   // none: the nearest
                    if (over > best) { best = over; bj = j; }
                }
                if (bj < 0 || !used.Add(bj)) return null;
                at[i] = bj;
            }
            return at;
        }

        static string Key(Line l) => Regex.Replace(string.Join("|", l.Cells), @"[0-9٠-٩]+", "#");

        // ================================================================ can the text be trusted?

        static string Check(Result r, Stats st)
        {
            if (r.Pages == 0) return "empty";
            if (r.TextPages < Math.Ceiling(r.Pages * 0.8) || r.Chars < r.Pages * 40) return "scan:" + r.TextPages + "/" + r.Pages;
            if (st.All > 0 && st.Bad > st.All * 0.01) return "nomap:" + st.Bad + "/" + st.All;
            if (st.Letters > 0 && st.Other > st.Letters * 0.02) return "gibberish:" + st.Other + "/" + st.Letters;
            if (st.Arabic > 0 && st.Loose > st.Arabic * 0.002) return "shapes:" + st.Loose + "/" + st.Arabic;
            // single letters that are meant: abbreviations («ج.م»، «ش.م.م») and a letter with a number («س1:»)
            var plain = Regex.Replace(r.Text, @"[ً-ٰٟ]", "");
            plain = Regex.Replace(plain, @"(?<![ؠ-ي])[ؠ-ي](\.[ؠ-ي])+\.?(?![ؠ-ي])|(?<![ؠ-ي])[ؠ-ي](?=[0-9٠-٩])", " ");
            var words = Regex.Matches(plain, @"[ؠ-يٮ-ۓۺ-ۿ]+").Cast<Match>().Select(m => m.Value).ToList();
            if (words.Count >= 30)
            {
                int al = words.Count(w => w.Length >= 3 && w.StartsWith("ال")), la = words.Count(w => w.Length >= 3 && w.EndsWith("لا"));
                if (la >= 10 && la > al * 0.5) return "reversed:" + al + "/" + la;
                int one = words.Count(w => w.Length == 1 && "وبلكفأإآءى".IndexOf(w[0]) < 0);
                if (one > words.Count * 0.03) return "pieces:" + one + "/" + words.Count;
                int glued = words.Count(w => w.Length > 18);
                if (glued > words.Count * 0.02) return "glued:" + glued + "/" + words.Count;
            }
            return "";
        }

        static double Median(IEnumerable<double> xs)
        {
            var a = xs.OrderBy(x => x).ToList();
            return a.Count == 0 ? 10 : a[a.Count / 2];
        }
    }
}
