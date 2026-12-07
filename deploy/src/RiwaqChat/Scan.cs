// Files from merchants, checked before they are kept or passed on (the user, 2026-12-07: «عايزين نتاكد ان الملفات اللي بيبعتها التاجر
// للبوت عندنا مافيهاش فايرس او ضاره بالموقع").
// What already kept the site itself safe: no file is ever run here; a picture is taken by its own first bytes (PNG / JPEG / WebP, never
// SVG) and served as a picture only; Word / Excel are read as text through Extract.Safe; every file is kept under App_Data with a name
// of ours. What this adds:
//   - a virus check through Windows' own antivirus interface (AMSI: Microsoft Defender, or whatever antivirus the server runs). It
//     answers for itself: the AMSI test sample must come back "malware" (State), or the check counts as off;
//   - rules that need no antivirus: an archive (ZIP / EPUB) that holds a program, a script or an Office file with macros, a locked
//     (password) one, one inside another we can't open, a zip bomb; a PDF that starts a program, or carries one inside.
// Used by «منتج رقمي» (ShopDigital: files the store's customers download from *.sellystore.online), «علّم مساعدك» (KnowledgeHandler.
// AddFile) and the files sent to Sellybot's WhatsApp (OwnerFiles). Sheets read into rows and thrown away (products, customers, offers)
// and pictures don't come here.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace RiwaqChat
{
    public static class Scan
    {
        // ---------- AMSI ----------
        [DllImport("amsi.dll", CharSet = CharSet.Unicode)] static extern int AmsiInitialize(string appName, out IntPtr context);
        [DllImport("amsi.dll", CharSet = CharSet.Unicode)] static extern int AmsiScanBuffer(IntPtr context, byte[] buffer, uint length, string contentName, IntPtr session, out int result);
        [DllImport("amsi.dll", CharSet = CharSet.Unicode)] static extern int AmsiScanString(IntPtr context, string text, string contentName, IntPtr session, out int result);

        static readonly object Gate = new object();
        static IntPtr ctx = IntPtr.Zero;
        static volatile bool on, probed; static string why = "not checked yet";
        // AMSI_RESULT_DETECTED (32768) and up = malware; 0x4000-0x4FFF = blocked by the machine's admin
        static bool Bad(int r) { return r >= 32768 || (r >= 0x4000 && r <= 0x4FFF); }

        // is the antivirus answering on this server? Asked once per process, at the first file (the test samples show up as a detection
        // in the server's antivirus log, so not more often than that)
        public static bool On { get { Ensure(); return on; } }
        public static string State { get { Ensure(); return on ? "on" : "off: " + why; } }
        static void Ensure()
        {
            if (probed) return;
            lock (Gate)
            {
                if (probed) return;
                try
                {
                    IntPtr c; int hr0 = AmsiInitialize("Sellybot", out c);
                    if (hr0 != 0 || c == IntPtr.Zero) throw new InvalidOperationException("AmsiInitialize 0x" + hr0.ToString("x8"));
                    ctx = c;
                    // AMSI's own test sample and the EICAR test file, made here from pieces so this DLL isn't itself taken for one
                    int r1, r2;
                    int hr = AmsiScanString(ctx, string.Concat("AMSI Test ", "Sample: 7e72c3ce-", "861b-4339-8740-", "0ac1484c1386"), "sellybot-probe", IntPtr.Zero, out r1);
                    var eicar = Encoding.ASCII.GetBytes(string.Concat("X5O!P%@AP[4\\PZX5", "4(P^)7CC)7}$EI", "CAR-STANDARD-ANTIV", "IRUS-TEST-FILE!$H+H*"));
                    int hr2 = AmsiScanBuffer(ctx, eicar, (uint)eicar.Length, "sellybot-probe.txt", IntPtr.Zero, out r2);
                    on = (hr == 0 && Bad(r1)) || (hr2 == 0 && Bad(r2));
                    why = on ? "" : hr != 0 ? "AmsiScanString 0x" + hr.ToString("x8") : "the test samples came back clean (no antivirus behind AMSI)";
                }
                catch (Exception ex) { on = false; why = ex is InvalidOperationException ? ex.Message : ex.GetType().Name; }   // no amsi.dll (an old Windows), or not allowed here
                if (!on) Log.Error(new Exception("Scan: the antivirus check is off: " + why));
                probed = true;   // last: a file that comes while the check runs waits for it (the lock), it doesn't pass unchecked
            }
        }
        // 1 = malware, 0 = clean, -1 = not checked
        static int Amsi(byte[] d, string name)
        {
            if (d == null || d.Length == 0 || !On) return -1;
            try { int r; int hr = AmsiScanBuffer(ctx, d, (uint)d.Length, name ?? "file", IntPtr.Zero, out r); return hr != 0 ? -1 : Bad(r) ? 1 : 0; }
            catch (Exception ex) { Log.Error(ex); return -1; }
        }

        // a file the server's own antivirus took while it was being written or read (ERROR_VIRUS_INFECTED / ERROR_VIRUS_DELETED, or gone)
        public static bool ByAntivirus(Exception ex) { int code = ex.HResult & 0xFFFF; return code == 225 || code == 226 || ex is FileNotFoundException; }

        // ---------- the rules ----------
        // what an archive may not hold: programs, scripts, shortcuts, disk images, Office files with macros
        static readonly HashSet<string> Risky = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".exe", ".dll", ".scr", ".com", ".pif", ".cpl", ".msi", ".msp", ".msc", ".bat", ".cmd", ".ps1", ".psm1", ".psd1", ".vbs", ".vbe",
            ".js", ".jse", ".wsf", ".wsh", ".hta", ".lnk", ".url", ".scf", ".reg", ".inf", ".chm", ".jar", ".apk", ".xapk", ".appx", ".msix",
            ".appxbundle", ".application", ".gadget", ".sys", ".drv", ".ocx", ".sh", ".iso", ".img", ".vhd", ".vhdx",
            ".docm", ".dotm", ".xlsm", ".xltm", ".xlam", ".pptm", ".potm", ".ppam", ".sldm" };
        static readonly HashSet<string> Macro = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".docm", ".dotm", ".xlsm", ".xltm", ".xlam", ".pptm", ".potm", ".ppam", ".sldm" };
        // archives inside the archive that can't be opened here to look in
        static readonly HashSet<string> Closed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".rar", ".7z", ".cab", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".zst", ".arj", ".lzh", ".ace" };
        const long MaxRead = 400L * 1024 * 1024, MaxEntry = 120L * 1024 * 1024; const int MaxEntries = 5000, MaxGrow = 1000;

        static bool IsZip(byte[] d) { return d.Length > 4 && d[0] == 'P' && d[1] == 'K' && d[2] == 3 && d[3] == 4; }
        static bool IsPdf(byte[] d) { return d.Length > 5 && d[0] == '%' && d[1] == 'P' && d[2] == 'D' && d[3] == 'F' && d[4] == '-'; }

        // null = fine; otherwise why not, in the merchant's words
        public static string Refuse(byte[] data, string name)
        {
            if (data == null || data.Length == 0) return null;
            string shown = string.IsNullOrEmpty(name) ? "الملف" : "«" + Path.GetFileName(name) + "»";
            try
            {
                string bad = null;
                if (IsZip(data) && !IsOffice(name)) bad = Archive(data, name, 0);
                else if (IsPdf(data)) bad = Pdf(data);
                if (bad == null && Amsi(data, name) == 1) bad = "برنامج الحماية لقى فيه فايروس";
                if (bad == null) return null;
                Log.Error(new Exception("Scan refused " + (name ?? "a file") + " (" + data.Length + " bytes): " + bad));
                return shown + " ماتقبلش: " + bad + ". لو متأكد إنه سليم، كلّمنا على الدعم ونبص عليه.";
            }
            catch (Exception ex) { Log.Error(ex); return shown + " مقدرناش نفحصه، فماتقبلش. ابعته تاني، ولو المشكلة فضلت كلّمنا."; }
        }
        // Word / Excel / PowerPoint (macro-free) are zips too: their insides are read by Extract.Safe, not unpacked here
        static bool IsOffice(string name)
        {
            var e = Path.GetExtension(name ?? "").ToLowerInvariant();
            return e == ".docx" || e == ".xlsx" || e == ".pptx" || e == ".dotx" || e == ".xltx" || e == ".potx";
        }

        static string Archive(byte[] data, string name, int depth)
        {
            if (Locked(data)) return "ملف مضغوط عليه باسورد، ومينفعش نفحص اللي جواه";
            bool epub = string.Equals(Path.GetExtension(name ?? ""), ".epub", StringComparison.OrdinalIgnoreCase) || Ascii(data, 30, 28) == "mimetypeapplication/epub+zip";
            long read = 0; int n = 0;
            using (var ms = new MemoryStream(data, false))
            using (var z = new ZipArchive(ms, ZipArchiveMode.Read))
                foreach (var e in z.Entries)
                {
                    if (++n > MaxEntries) return "جواه ملفات كتير جدًا";
                    string inner = e.FullName.Replace('\\', '/'), file = inner.Substring(inner.LastIndexOf('/') + 1), ext = Path.GetExtension(file);
                    if (file.Length == 0) continue;   // a folder
                    if (Risky.Contains(ext) && !(epub && ext.Equals(".js", StringComparison.OrdinalIgnoreCase)))
                        return "جواه " + (Macro.Contains(ext) ? "ملف Office فيه ماكرو" : "برنامج أو سكريبت") + " (" + file + ")";
                    if (Closed.Contains(ext)) return "جواه ملف مضغوط تاني (" + file + ") مقدرناش نفتحه نفحصه";
                    if (e.Length > MaxEntry || (e.Length > 1024 * 1024 && e.Length > (long)MaxGrow * Math.Max(1, e.CompressedLength))) return "جواه ملف كبير بشكل مش طبيعي (" + file + ")";
                    read += e.Length; if (read > MaxRead) return "الملفات اللي جواه أكبر من اللي نقدر نفحصه";
                    if (e.Length == 0) continue;
                    byte[] b;
                    try { b = ReadUpTo(e, MaxEntry); }
                    catch (InvalidDataException) { return "فيه ملف جواه مقفول أو بايظ (" + file + ")"; }
                    if (b == null) return "جواه ملف كبير بشكل مش طبيعي (" + file + ")";
                    if (Ext(b) == ".exe") return "جواه برنامج (" + file + ")";   // a program renamed to look like something else
                    if (IsZip(b) && !IsOffice(file)) { if (depth >= 2) return "ملفات مضغوطة جوه بعض كتير"; var w = Archive(b, file, depth + 1); if (w != null) return w; continue; }
                    if (IsPdf(b)) { var w = Pdf(b); if (w != null) return w + " (" + file + ")"; }
                    if (Amsi(b, file) == 1) return "برنامج الحماية لقى فايروس في " + file;
                }
            return null;
        }
        // an entry's bytes, never more than max whatever the zip says its size is; null = bigger
        static byte[] ReadUpTo(ZipArchiveEntry e, long max)
        {
            using (var s = e.Open()) using (var o = new MemoryStream())
            {
                var buf = new byte[81920]; int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) { o.Write(buf, 0, n); if (o.Length > max) return null; }
                return o.ToArray();
            }
        }
        // a program's own first bytes: "MZ" (Windows) or ELF (Linux)
        static string Ext(byte[] b) { return b.Length > 1 && b[0] == 'M' && b[1] == 'Z' ? ".exe" : b.Length > 3 && b[0] == 0x7F && b[1] == 'E' && b[2] == 'L' && b[3] == 'F' ? ".exe" : null; }
        static string Ascii(byte[] d, int at, int len) { return d.Length >= at + len ? Encoding.ASCII.GetString(d, at, len) : ""; }

        // any entry of the zip's central directory with the "encrypted" flag (bit 0)
        static bool Locked(byte[] d)
        {
            int eocd = -1;
            for (int i = d.Length - 22; i >= Math.Max(0, d.Length - 22 - 65535); i--) if (d[i] == 0x50 && d[i + 1] == 0x4B && d[i + 2] == 5 && d[i + 3] == 6) { eocd = i; break; }
            if (eocd < 0) return false;
            int count = BitConverter.ToUInt16(d, eocd + 10); long at = BitConverter.ToUInt32(d, eocd + 16);
            for (int k = 0; k < count && at >= 0 && at + 46 <= d.Length; k++)
            {
                if (!(d[at] == 0x50 && d[at + 1] == 0x4B && d[at + 2] == 1 && d[at + 3] == 2)) break;
                if ((BitConverter.ToUInt16(d, (int)at + 8) & 1) != 0) return true;
                at += 46 + BitConverter.ToUInt16(d, (int)at + 28) + BitConverter.ToUInt16(d, (int)at + 30) + BitConverter.ToUInt16(d, (int)at + 32);
            }
            return false;
        }

        // a PDF that starts a program (/Launch) or carries a program as an attached file
        static readonly Regex PdfLaunch = new Regex(@"/Launch\b", RegexOptions.Compiled);
        static readonly Regex PdfAttached = new Regex(@"\((?:[^()\\]|\\.){1,200}\.(exe|scr|bat|cmd|com|pif|msi|js|jse|vbs|vbe|wsf|hta|ps1|jar|lnk|docm|xlsm)\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static string Pdf(byte[] d)
        {
            var t = Encoding.GetEncoding(28591).GetString(d);   // Latin-1: one char per byte, the PDF's own words stay as they are
            if (PdfLaunch.IsMatch(t)) return "ملف PDF بيحاول يشغّل برنامج";
            if (t.IndexOf("/EmbeddedFile", StringComparison.Ordinal) >= 0 && PdfAttached.IsMatch(t)) return "ملف PDF جواه برنامج متخبّي";
            return null;
        }
    }
}
