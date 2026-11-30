// «📣 النشر على فيسبوك وإنستجرام» (the user, 2026-11-30): the super admin writes a post in admin.html (text, a picture or a video,
// or one of the site's own how-to reels) and it goes to Sellybot's own Facebook Page and / or Instagram account, now or at a time.
// Merchants later: the table is per store (StoreId), only Sellybot's own store («sellybot») uses it for now.
//
// Facebook (the Page's token, MetaLinks channel fb): text → POST /<page>/feed {message}; picture → /<page>/photos {url, caption};
//   video → /<page>/videos {file_url, description} (graph-video.facebook.com). Needs pages_manage_posts + pages_read_engagement.
// Instagram (the IG link's token, channel ig): a picture (JPEG; the page turns any picture into one) or a video (a Reel) only, no
//   text-only posts. POST /<ig>/media {image_url | media_type REELS + video_url, caption} → a container; Meta fetches the file and
//   works on it (a video takes a minute or more: status_code IN_PROGRESS → FINISHED) → POST /<ig>/media_publish {creation_id}.
//   Needs instagram_content_publish (+ instagram_basic).
// Meta fetches the file itself, so it must be on a public address: a reel is already (/reels/…), an upload is kept under
// App_Data/site-posts and served by GET api/posts.ashx?f=<random name> (no sign-in; the name is the key), and deleted as soon as
// the post is out everywhere it went (a Facebook video once Facebook says it has fetched it all); kept 3 days when something
// failed, for «جرّب تاني». The row stays, with its links. Nothing is ever kept on the admin's phone: the page sends the file it picked.
// When: «انشر دلوقتي» starts at once in the background; a time later is picked up by the background jobs (lane "posts", every few
// minutes), and an Instagram video still being worked on by Meta is checked again there too.
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Hosting;

namespace RiwaqChat
{
    public static class MetaPosts
    {
        const string Schema = @"
IF OBJECT_ID('dbo.SitePosts') IS NULL
CREATE TABLE dbo.SitePosts(
  Id INT IDENTITY(1,1) PRIMARY KEY, StoreId INT NOT NULL, Body NVARCHAR(2200) NULL,
  Media VARCHAR(10) NOT NULL DEFAULT '', MediaFile NVARCHAR(200) NULL, MediaUrl NVARCHAR(600) NULL, MediaName NVARCHAR(200) NULL, MediaBytes BIGINT NULL,
  ToFb BIT NOT NULL DEFAULT 0, ToIg BIT NOT NULL DEFAULT 0, At DATETIME2 NOT NULL, CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
  FbState VARCHAR(10) NOT NULL DEFAULT '', FbId NVARCHAR(100) NULL, FbUrl NVARCHAR(300) NULL, FbError NVARCHAR(500) NULL,
  IgState VARCHAR(10) NOT NULL DEFAULT '', IgContainer NVARCHAR(100) NULL, IgId NVARCHAR(100) NULL, IgUrl NVARCHAR(300) NULL, IgError NVARCHAR(500) NULL,
  ClaimedAt DATETIME2 NULL, DoneAt DATETIME2 NULL, FileGone BIT NOT NULL DEFAULT 0);";
        public static void Ensure(SqlConnection c) { using (var cmd = new SqlCommand(Schema, c)) cmd.ExecuteNonQuery(); }

        // a target's state: '' not asked, wait (its time hasn't come / to do), proc (Instagram: Meta is working on the file), done, fail
        public const string Wait = "wait", Proc = "proc", Done = "done", Fail = "fail";
        public const long MaxVideo = 250L * 1024 * 1024, MaxImage = 8L * 1024 * 1024;
        public const int Chunk = 4 * 1024 * 1024, MaxText = 2200, MaxFbText = 5000;
        static readonly Regex NameRx = new Regex("^[a-z0-9]{32}\\.(mp4|mov|jpg)$"), PartRx = new Regex("^[a-z0-9]{32}$"), ReelRx = new Regex("^[A-Za-z0-9._-]{1,80}\\.mp4$");

        internal static string Dir
        {
            get
            {
                var d = Web.Setting("SitePostsDir") ?? HostingEnvironment.MapPath("~/App_Data/site-posts");
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                return d;
            }
        }
        static string ReelsDir { get { return HostingEnvironment.MapPath("~/reels"); } }

        public static string NewKey()
        {
            var b = new byte[16]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(b);
            return string.Concat(b.Select(x => x.ToString("x2")));
        }

        // ---------- the post's row ----------
        public class Post
        {
            public int Id, StoreId; public string Body, Media, MediaFile, MediaUrl, MediaName; public long? MediaBytes; public bool ToFb, ToIg, FileGone;
            public DateTime At, CreatedAt; public DateTime? DoneAt;
            public string FbState, FbId, FbUrl, FbError, IgState, IgContainer, IgId, IgUrl, IgError;
        }
        static DateTime Utc(object v) { return DateTime.SpecifyKind((DateTime)v, DateTimeKind.Utc); }
        static Post Read(SqlDataReader r)
        {
            return new Post
            {
                Id = (int)r["Id"], StoreId = (int)r["StoreId"], Body = r["Body"] as string ?? "", Media = (string)r["Media"], MediaFile = r["MediaFile"] as string,
                MediaUrl = r["MediaUrl"] as string, MediaName = r["MediaName"] as string, MediaBytes = r["MediaBytes"] as long?, ToFb = (bool)r["ToFb"], ToIg = (bool)r["ToIg"],
                FileGone = (bool)r["FileGone"], At = Utc(r["At"]), CreatedAt = Utc(r["CreatedAt"]), DoneAt = r["DoneAt"] is DateTime ? Utc(r["DoneAt"]) : (DateTime?)null,
                FbState = (string)r["FbState"], FbId = r["FbId"] as string, FbUrl = r["FbUrl"] as string, FbError = r["FbError"] as string,
                IgState = (string)r["IgState"], IgContainer = r["IgContainer"] as string, IgId = r["IgId"] as string, IgUrl = r["IgUrl"] as string, IgError = r["IgError"] as string,
            };
        }
        public static Post Get(SqlConnection c, int id)
        {
            using (var cmd = Db.Cmd(c, "SELECT * FROM dbo.SitePosts WHERE Id=@i", "@i", id))
            using (var r = cmd.ExecuteReader()) return r.Read() ? Read(r) : null;
        }
        static void Set(SqlConnection c, int id, string sets, params object[] p)
        {
            var all = new List<object> { "@id", id }; all.AddRange(p);
            using (var cmd = Db.Cmd(c, "UPDATE dbo.SitePosts SET " + sets + " WHERE Id=@id", all.ToArray())) cmd.ExecuteNonQuery();
        }
        static string Cut(string s, int n) { return s == null ? null : s.Length > n ? s.Substring(0, n) : s; }

        public static Dictionary<string, object> Json(Post p)
        {
            return new Dictionary<string, object> {
                { "id", p.Id }, { "text", p.Body }, { "media", p.Media }, { "mediaUrl", p.FileGone ? "" : p.MediaUrl ?? "" }, { "mediaName", p.MediaName ?? "" },
                { "bytes", p.MediaBytes ?? 0 }, { "fileGone", p.FileGone }, { "at", p.At.ToString("o") }, { "createdAt", p.CreatedAt.ToString("o") },
                { "fb", p.ToFb ? new Dictionary<string, object> { { "state", p.FbState }, { "url", p.FbUrl ?? "" }, { "error", p.FbError ?? "" } } : null },
                { "ig", p.ToIg ? new Dictionary<string, object> { { "state", p.IgState }, { "url", p.IgUrl ?? "" }, { "error", p.IgError ?? "" } } : null } };
        }

        public static List<Dictionary<string, object>> List(SqlConnection c, int storeId)
        {
            var l = new List<Dictionary<string, object>>();
            using (var cmd = Db.Cmd(c, "SELECT TOP 60 * FROM dbo.SitePosts WHERE StoreId=@s ORDER BY CASE WHEN FbState IN ('wait','proc') OR IgState IN ('wait','proc') THEN 0 ELSE 1 END, At DESC", "@s", storeId))
            using (var r = cmd.ExecuteReader()) while (r.Read()) l.Add(Json(Read(r)));
            return l;
        }

        // ---------- the site's how-to reels (site/reels): Meta can fetch them as they are ----------
        public static List<Dictionary<string, object>> Reels()
        {
            var l = new List<Dictionary<string, object>>();
            try
            {
                var dir = ReelsDir; if (dir == null || !Directory.Exists(dir)) return l;
                // the titles and texts from reels.html's REELS list (src: "reels/x.mp4" … title: "…" … text: "…")
                var info = new Dictionary<string, Tuple<string, string>>();
                var page = HostingEnvironment.MapPath("~/reels.html");
                if (page != null && File.Exists(page))
                    foreach (Match m in Regex.Matches(File.ReadAllText(page), "src:\\s*\"reels/([^\"]+\\.mp4)\"[\\s\\S]*?title:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"(?:,\\s*\\n?\\s*text:\\s*\"((?:[^\"\\\\]|\\\\.)*)\")?"))
                        if (!info.ContainsKey(m.Groups[1].Value)) info[m.Groups[1].Value] = Tuple.Create(Unesc(m.Groups[2].Value), Unesc(m.Groups[3].Value));
                foreach (var f in Directory.GetFiles(dir, "*.mp4").OrderBy(x => x, StringComparer.Ordinal))
                {
                    var name = Path.GetFileName(f); if (!ReelRx.IsMatch(name)) continue;
                    var poster = Path.ChangeExtension(name, ".jpg");
                    Tuple<string, string> t; info.TryGetValue(name, out t);
                    l.Add(new Dictionary<string, object> { { "file", name }, { "poster", File.Exists(Path.Combine(dir, poster)) ? "reels/" + poster : "" }, { "bytes", new FileInfo(f).Length },
                        { "title", t != null ? t.Item1 : "" }, { "text", t != null ? t.Item2 : "" } });
                }
            }
            catch (Exception ex) { Log.Error(ex); }
            return l;
        }
        static string Unesc(string s) { return (s ?? "").Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\\\", "\\"); }

        // ---------- uploads: a file in 4 MB pieces, then checked when the post is made ----------
        public static string PartPath(string key) { return Path.Combine(Dir, key + ".part"); }

        // a piece at its place: the part file must be exactly i pieces long (pieces go one after the other)
        public static string AddPiece(string key, int i, Stream body, long declared)
        {
            if (!PartRx.IsMatch(key ?? "")) return "الرفع ده مش معروف. ابدأ تاني.";
            var path = PartPath(key);
            long have = File.Exists(path) ? new FileInfo(path).Length : -1;
            if (i == 0) { if (have >= 0) File.Delete(path); have = 0; }
            else if (have < 0) return "الرفع ده انتهى. ابدأ تاني.";
            if (have != (long)i * Chunk) return "حتة من الملف وصلت في غير مكانها. ابدأ تاني.";
            using (var f = new FileStream(path, FileMode.Append, FileAccess.Write))
            {
                body.CopyTo(f);
                if (f.Length > Math.Max(MaxVideo, MaxImage)) { f.Close(); File.Delete(path); return "الملف أكبر من المسموح."; }
            }
            return null;
        }

        // the uploaded file, checked: a JPEG picture or an MP4 / MOV video, within its size. Moves it to its kept name. null + why
        public static string Finish(string key, out string media, out long bytes, out string why)
        {
            media = null; bytes = 0; why = null;
            var path = PartOf(key);
            if (path == null || !File.Exists(path)) { why = "الملف اللي رفعته مش موجود. ارفعه تاني."; return null; }
            var head = new byte[16]; int n;
            using (var f = File.OpenRead(path)) { n = f.Read(head, 0, head.Length); bytes = f.Length; }
            string ext;
            if (n >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF) { media = "image"; ext = ".jpg"; if (bytes > MaxImage) { why = "الصورة أكبر من 8 ميجا."; } }
            else if (n >= 12 && head[4] == 'f' && head[5] == 't' && head[6] == 'y' && head[7] == 'p')
            {
                media = "video"; ext = head[8] == 'q' && head[9] == 't' ? ".mov" : ".mp4";
                if (bytes > MaxVideo) why = "الفيديو أكبر من 250 ميجا.";
            }
            else { why = "الملف ده مش صورة JPG ولا فيديو MP4/MOV."; ext = null; }
            if (why != null) { File.Delete(path); media = null; return null; }
            var name = key + ext;
            var to = Path.Combine(Dir, name);
            if (File.Exists(to)) File.Delete(to);
            File.Move(path, to);
            return name;
        }
        static string PartOf(string key) { return PartRx.IsMatch(key ?? "") ? PartPath(key) : null; }

        // GET api/posts.ashx?f=<name>: the kept file, for Meta to fetch (and the admin's preview). Ranges too (video fetchers ask for them).
        public static void Serve(string name, HttpRequest req, HttpResponse res)
        {
            if (!NameRx.IsMatch(name ?? "")) { res.StatusCode = 404; return; }
            var path = Path.Combine(Dir, name);
            if (!File.Exists(path)) { res.StatusCode = 404; return; }
            long len = new FileInfo(path).Length, from = 0, to = len - 1;
            res.ContentType = name.EndsWith(".jpg") ? "image/jpeg" : name.EndsWith(".mov") ? "video/quicktime" : "video/mp4";
            res.AddHeader("Accept-Ranges", "bytes");
            res.Cache.SetCacheability(HttpCacheability.Public); res.Cache.SetMaxAge(TimeSpan.FromHours(1));
            var range = req.Headers["Range"];
            var m = range == null ? null : Regex.Match(range, "^bytes=(\\d*)-(\\d*)$");
            if (m != null && m.Success && (m.Groups[1].Length > 0 || m.Groups[2].Length > 0))
            {
                if (m.Groups[1].Length > 0) { from = long.Parse(m.Groups[1].Value); if (m.Groups[2].Length > 0) to = Math.Min(len - 1, long.Parse(m.Groups[2].Value)); }
                else { from = Math.Max(0, len - long.Parse(m.Groups[2].Value)); }
                if (from > to || from >= len) { res.StatusCode = 416; res.AddHeader("Content-Range", "bytes */" + len); return; }
                res.StatusCode = 206; res.AddHeader("Content-Range", "bytes " + from + "-" + to + "/" + len);
            }
            res.AddHeader("Content-Length", (to - from + 1).ToString(CultureInfo.InvariantCulture));
            if (req.HttpMethod == "HEAD") { res.SuppressContent = true; return; }
            res.TransmitFile(path, from, to - from + 1);
        }

        // ---------- publishing ----------
        static readonly SemaphoreSlim One = new SemaphoreSlim(3);

        // «انشر دلوقتي»: right away in the background, and an Instagram video is watched for up to 4 minutes before the jobs take over
        public static void Kick(int id)
        {
            try { HostingEnvironment.QueueBackgroundWorkItem(ct => Work(id, TimeSpan.FromMinutes(4), ct)); }
            catch (Exception ex) { Log.Error(ex); }   // not in a web request (tests): the jobs do it
        }

        // the background jobs' lane: every post whose time has come (and the Instagram videos Meta is still working on); old files go
        public static async Task Run(CancellationToken ct)
        {
            var ids = new List<int>();
            using (var c = Db.Open())
            {
                using (var cmd = Db.Cmd(c, @"SELECT TOP 10 Id FROM dbo.SitePosts WHERE At <= SYSUTCDATETIME() AND (FbState IN ('wait','proc') OR IgState IN ('wait','proc'))
                    AND (ClaimedAt IS NULL OR ClaimedAt < DATEADD(MINUTE,-10,SYSUTCDATETIME())) ORDER BY At"))
                using (var r = cmd.ExecuteReader()) while (r.Read()) ids.Add((int)r[0]);
            }
            foreach (var id in ids) { if (ct.IsCancellationRequested) break; await Work(id, TimeSpan.FromSeconds(50), ct); }
            try { await Tidy(ct); } catch (Exception ex) { Log.Error(ex); }
        }

        static bool Claim(SqlConnection c, int id)
        {
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.SitePosts SET ClaimedAt=SYSUTCDATETIME() WHERE Id=@i AND At <= SYSUTCDATETIME()
                AND (ClaimedAt IS NULL OR ClaimedAt < DATEADD(MINUTE,-10,SYSUTCDATETIME())) AND (FbState IN ('wait','proc') OR IgState IN ('wait','proc'))", "@i", id))
                return cmd.ExecuteNonQuery() == 1;
        }

        // one post: Facebook, then Instagram (its container, then waiting for Meta, then publishing), watching for up to `watch`
        public static async Task Work(int id, TimeSpan watch, CancellationToken ct)
        {
            await One.WaitAsync();
            try
            {
                Post p; MetaLink fb, ig; MetaCreds kf = null, ki = null;
                using (var c = Db.Open())
                {
                    if (!Claim(c, id)) return;
                    p = Get(c, id);
                    fb = MetaApp.Link(c, p.StoreId, MetaApp.Fb); ig = MetaApp.Link(c, p.StoreId, MetaApp.Ig);
                    if (fb != null) kf = MetaApp.ForLink(c, fb);
                    if (ig != null) ki = MetaApp.ForLink(c, ig);
                }
                try
                {
                    if (p.ToFb && p.FbState == Wait) await Facebook(p, fb, kf);
                    if (p.ToIg && (p.IgState == Wait || p.IgState == Proc))
                    {
                        var until = DateTime.UtcNow + watch;
                        await Instagram(p, ig, ki);
                        while (p.IgState == Proc && DateTime.UtcNow < until && !ct.IsCancellationRequested)
                        {
                            try { await Task.Delay(Poll, ct); } catch (TaskCanceledException) { break; }
                            await Instagram(p, ig, ki);
                        }
                    }
                }
                finally
                {
                    using (var c = Db.Open())
                    {
                        bool open = (p.ToFb && (p.FbState == Wait || p.FbState == Proc)) || (p.ToIg && (p.IgState == Wait || p.IgState == Proc));
                        Set(c, id, "ClaimedAt=NULL" + (open ? "" : ", DoneAt=SYSUTCDATETIME()"));
                        if (!open) p.DoneAt = DateTime.UtcNow;
                    }
                }
                // out everywhere: the uploaded file goes from our server now (a Facebook video once Facebook has fetched it all)
                var left = DateTime.UtcNow + watch;
                while (p.DoneAt.HasValue && !ct.IsCancellationRequested)
                {
                    var gone = await Release(p, fb, kf);
                    if (gone != false || DateTime.UtcNow >= left) break;
                    try { await Task.Delay(Poll, ct); } catch (TaskCanceledException) { break; }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
            finally { One.Release(); }
        }

        static TimeSpan Poll { get { int s; return TimeSpan.FromSeconds(int.TryParse(Web.Setting("SitePostsPollSec"), out s) && s > 0 ? s : 10); } }

        // The uploaded file of a post that is out everywhere it went: deleted from our server as soon as Meta has it. A picture and an
        // Instagram post are fetched before Meta answers; a Facebook video (file_url) is fetched after, so we ask Facebook first.
        // A post where something failed keeps its file 3 days for «جرّب تاني» (Tidy). true = deleted (or nothing to delete),
        // false = not yet (Facebook still fetching), null = can't tell now.
        static async Task<bool?> Release(Post p, MetaLink fb, MetaCreds k)
        {
            if (p.MediaFile == null || p.FileGone) return true;
            if ((p.ToFb && p.FbState != Done) || (p.ToIg && p.IgState != Done)) return null;
            if (p.Media == "video" && p.ToFb && !string.IsNullOrEmpty(p.FbId))
            {
                if (fb == null || k == null) return null;
                try
                {
                    var r = await MetaApp.Call(HttpMethod.Get, Uri.EscapeDataString(p.FbId) + "?fields=status", fb.Token, k.Secret);
                    var st = WaJson.O(r, "status");
                    string vs = st.HasValue ? (WaJson.S(st.Value, "video_status") ?? "") : "";
                    var up = st.HasValue ? WaJson.O(st.Value, "uploading_phase") : null;
                    string ups = up.HasValue ? (WaJson.S(up.Value, "status") ?? "") : "";
                    if (vs == "error" || ups == "error")
                    {
                        FbFail(p, "فيسبوك ماقدرش ياخد الفيديو. اتأكد إنه MP4 أو MOV وجرّب تاني.");
                        p.FbUrl = null; Save(p, "FbUrl=NULL, DoneAt=SYSUTCDATETIME()");
                        return null;
                    }
                    if (!(ups == "complete" || vs == "ready" || vs == "processing" || vs == "published")) return false;
                }
                catch (MetaException) { return null; }
            }
            Gone(p);
            return true;
        }
        static void Gone(Post p)
        {
            try { if (NameRx.IsMatch(p.MediaFile)) { var f = Path.Combine(Dir, p.MediaFile); if (File.Exists(f)) File.Delete(f); } }
            catch (Exception ex) { Log.Error(ex); return; }
            p.FileGone = true; Save(p, "FileGone=1");
        }

        static void Save(Post p, string sets, params object[] args) { using (var c = Db.Open()) Set(c, p.Id, sets, args); }

        static void FbFail(Post p, string why) { p.FbState = Fail; p.FbError = Cut(why, 500); Save(p, "FbState='fail', FbError=@e", "@e", p.FbError); }
        static void IgFail(Post p, string why) { p.IgState = Fail; p.IgError = Cut(why, 500); Save(p, "IgState='fail', IgError=@e", "@e", p.IgError); }

        static async Task Facebook(Post p, MetaLink fb, MetaCreds k)
        {
            if (fb == null || k == null || string.IsNullOrEmpty(fb.Token)) { FbFail(p, "صفحة فيسبوك مش مربوطة. اربطها من «مسنجر وإنستجرام» ← «صفحة Sellybot نفسها»."); return; }
            if (p.Media != "" && (p.FileGone || string.IsNullOrEmpty(p.MediaUrl))) { FbFail(p, "الملف اتمسح من عندنا. اعمل البوست تاني."); return; }
            string page = Uri.EscapeDataString(fb.AccountId);
            try
            {
                JsonElement r; string postId, url;
                if (p.Media == "video")
                {
                    // the upload host for videos (graph-video.facebook.com); a test's fake Graph answers both
                    string host = Web.Setting("MetaGraphBase") == null ? "https://graph-video.facebook.com/" : null;
                    r = await MetaApp.Call(HttpMethod.Post, page + "/videos", fb.Token, k.Secret, new Dictionary<string, object> { { "file_url", p.MediaUrl }, { "description", p.Body ?? "" } }, host);
                    postId = WaJson.S(r, "id"); url = "https://www.facebook.com/" + fb.AccountId + "/videos/" + postId;
                }
                else if (p.Media == "image")
                {
                    var body = new Dictionary<string, object> { { "url", p.MediaUrl } };
                    if (!string.IsNullOrEmpty(p.Body)) body["caption"] = p.Body;
                    r = await MetaApp.Call(HttpMethod.Post, page + "/photos", fb.Token, k.Secret, body);
                    postId = WaJson.S(r, "post_id", "id"); url = "https://www.facebook.com/" + postId;
                }
                else
                {
                    r = await MetaApp.Call(HttpMethod.Post, page + "/feed", fb.Token, k.Secret, new Dictionary<string, object> { { "message", p.Body ?? "" } });
                    postId = WaJson.S(r, "id"); url = "https://www.facebook.com/" + postId;
                }
                if (string.IsNullOrEmpty(postId)) { FbFail(p, "فيسبوك مارجّعش رقم البوست. افتح الصفحة واتأكد هو نزل ولا لأ."); return; }
                p.FbState = Done; p.FbId = postId; p.FbUrl = url;
                Save(p, "FbState='done', FbId=@a, FbUrl=@u, FbError=NULL", "@a", Cut(postId, 100), "@u", Cut(url, 300));
            }
            catch (MetaException ex) { FbFail(p, Why(ex, "pages_manage_posts")); }
        }

        static async Task Instagram(Post p, MetaLink ig, MetaCreds k)
        {
            if (ig == null || k == null || string.IsNullOrEmpty(ig.Token)) { IgFail(p, "حساب الإنستجرام مش مربوط. اربطه من «مسنجر وإنستجرام» ← «صفحة Sellybot نفسها»."); return; }
            if (p.Media == "") { IgFail(p, "إنستجرام مش بيقبل بوست كلام بس: لازم صورة أو فيديو."); return; }
            if (p.FileGone || string.IsNullOrEmpty(p.MediaUrl)) { IgFail(p, "الملف اتمسح من عندنا. اعمل البوست تاني."); return; }
            string user = Uri.EscapeDataString(ig.AccountId);
            try
            {
                if (p.IgState == Wait || string.IsNullOrEmpty(p.IgContainer))
                {
                    var body = new Dictionary<string, object> { { "caption", p.Body ?? "" } };
                    if (p.Media == "video") { body["media_type"] = "REELS"; body["video_url"] = p.MediaUrl; body["share_to_feed"] = true; }
                    else body["image_url"] = p.MediaUrl;
                    var r = await MetaApp.Call(HttpMethod.Post, user + "/media", ig.Token, k.Secret, body);
                    var box = WaJson.S(r, "id");
                    if (string.IsNullOrEmpty(box)) { IgFail(p, "إنستجرام مارجّعش رقم للبوست. جرّب تاني."); return; }
                    p.IgState = Proc; p.IgContainer = box;
                    Save(p, "IgState='proc', IgContainer=@c, IgError=NULL", "@c", box);
                }
                // Meta fetches the file and works on it: IN_PROGRESS → FINISHED (or ERROR / EXPIRED)
                var st = await MetaApp.Call(HttpMethod.Get, Uri.EscapeDataString(p.IgContainer) + "?fields=status_code,status", ig.Token, k.Secret);
                string code = (WaJson.S(st, "status_code") ?? "").ToUpperInvariant();
                if (code == "IN_PROGRESS" || code == "") return;
                if (code == "ERROR" || code == "EXPIRED")
                {
                    string s = WaJson.S(st, "status") ?? "";
                    IgFail(p, code == "EXPIRED" ? "إنستجرام خلّص وقت تجهيز البوست (24 ساعة). دوس «جرّب تاني»."
                        : "إنستجرام ماقبلش الملف" + (s.Length > 0 ? " (" + Cut(s, 200) + ")" : "") + ". الفيديو لازم يكون MP4 أو MOV، من 3 ثواني لـ 15 دقيقة، والأحسن طولي 9:16. الصورة JPG.");
                    return;
                }
                if (code == "PUBLISHED" && !string.IsNullOrEmpty(p.IgId)) { p.IgState = Done; Save(p, "IgState='done'"); return; }
                var pub = await MetaApp.Call(HttpMethod.Post, user + "/media_publish", ig.Token, k.Secret, new Dictionary<string, object> { { "creation_id", p.IgContainer } });
                var mediaId = WaJson.S(pub, "id");
                if (string.IsNullOrEmpty(mediaId)) { IgFail(p, "إنستجرام مارجّعش رقم البوست. افتح الحساب واتأكد هو نزل ولا لأ."); return; }
                string link = null;
                try { link = WaJson.S(await MetaApp.Call(HttpMethod.Get, Uri.EscapeDataString(mediaId) + "?fields=permalink", ig.Token, k.Secret), "permalink"); } catch (MetaException) { }
                p.IgState = Done; p.IgId = mediaId; p.IgUrl = link;
                Save(p, "IgState='done', IgId=@m, IgUrl=@u, IgError=NULL", "@m", Cut(mediaId, 100), "@u", (object)Cut(link, 300) ?? DBNull.Value);
            }
            catch (MetaException ex) { IgFail(p, Why(ex, "instagram_content_publish")); }
        }

        static string Why(MetaException ex, string perm)
        {
            if (ex.Code == 10 || ex.Code == 200 || (ex.Code > 200 && ex.Code < 300))
                return "ناقص صلاحية النشر من فيسبوك (" + perm + "). ضيفها في تطبيق Meta، وبعدين «جدّد الربط» من «مسنجر وإنستجرام»، ودوس «🔎 اكشف الصلاحيات» هنا.";
            return ex.Message;
        }

        // the files still here: out everywhere → Release (a Facebook video still being fetched waits for the next run); something failed
        // and 3 days passed (or made 10 days ago) → gone. Pieces of an upload never used go after a day.
        static async Task Tidy(CancellationToken ct)
        {
            var ready = new List<int>();
            using (var c = Db.Open())
            using (var cmd = Db.Cmd(c, @"SELECT TOP 20 Id FROM dbo.SitePosts WHERE FileGone=0 AND MediaFile IS NOT NULL AND DoneAt IS NOT NULL AND ClaimedAt IS NULL
                AND NOT (ToFb=1 AND FbState<>'done') AND NOT (ToIg=1 AND IgState<>'done')"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) ready.Add((int)r[0]);
            foreach (var id in ready)
            {
                if (ct.IsCancellationRequested) return;
                Post p; MetaLink fb; MetaCreds k = null;
                using (var c = Db.Open()) { p = Get(c, id); fb = MetaApp.Link(c, p.StoreId, MetaApp.Fb); if (fb != null) k = MetaApp.ForLink(c, fb); }
                await Release(p, fb, k);
            }
            using (var c = Db.Open()) Old(c);
        }
        static void Old(SqlConnection c)
        {
            var gone = new List<Tuple<int, string>>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP 50 Id, MediaFile FROM dbo.SitePosts WHERE FileGone=0 AND MediaFile IS NOT NULL
                AND ((DoneAt IS NOT NULL AND DoneAt < DATEADD(DAY,-3,SYSUTCDATETIME())) OR CreatedAt < DATEADD(DAY,-10,SYSUTCDATETIME()))
                AND NOT (At > SYSUTCDATETIME())"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) gone.Add(Tuple.Create((int)r[0], (string)r[1]));
            foreach (var g in gone)
            {
                if (NameRx.IsMatch(g.Item2)) { var f = Path.Combine(Dir, g.Item2); if (File.Exists(f)) File.Delete(f); }
                Set(c, g.Item1, "FileGone=1");
            }
            foreach (var f in Directory.GetFiles(Dir, "*.part"))
                if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-1)) File.Delete(f);
        }

        // ---------- the admin's checklist: what Meta needs for posting ----------
        public static async Task<List<MetaComments.Step>> Check(MetaLink fb, MetaCreds kf, MetaLink ig, MetaCreds ki)
        {
            var steps = new List<MetaComments.Step>();
            if (fb == null) steps.Add(new MetaComments.Step { Ok = false, Text = "صفحة فيسبوك مش مربوطة. اربطها من «مسنجر وإنستجرام» ← «صفحة Sellybot نفسها»." });
            else
            {
                var s = await Scopes(fb, kf);
                if (s == null) steps.Add(new MetaComments.Step { Ok = false, Text = "مقدرناش نقرا صلاحيات صفحة فيسبوك. «جدّد الربط» وجرّب تاني." });
                else
                {
                    bool posts = s.Contains("pages_manage_posts"), read = s.Contains("pages_read_engagement");
                    steps.Add(new MetaComments.Step { Ok = posts, Text = posts ? "فيسبوك: صلاحية النشر على الصفحة (pages_manage_posts) موجودة."
                        : "فيسبوك: ناقص صلاحية النشر على الصفحة (pages_manage_posts). ضيفها في تطبيق Meta (Use cases ← «Manage everything on your Page») وفي Facebook Login for Business ← Configurations، وبعدين «جدّد الربط»." });
                    steps.Add(new MetaComments.Step { Ok = read, Text = read ? "فيسبوك: صلاحية قراية الصفحة (pages_read_engagement) موجودة." : "فيسبوك: ناقص pages_read_engagement، وبتتضاف بنفس الطريقة." });
                }
            }
            if (ig == null) steps.Add(new MetaComments.Step { Ok = false, Text = "حساب الإنستجرام مش مربوط. اربطه من «مسنجر وإنستجرام» ← «صفحة Sellybot نفسها» (لو هتنشر على فيسبوك بس، سيبه)." });
            else
            {
                var s = await Scopes(ig, ki);
                if (s == null) steps.Add(new MetaComments.Step { Ok = false, Text = "مقدرناش نقرا صلاحيات حساب الإنستجرام. «جدّد الربط» وجرّب تاني." });
                else
                {
                    bool pub = s.Contains("instagram_content_publish");
                    steps.Add(new MetaComments.Step { Ok = pub, Text = pub ? "إنستجرام: صلاحية النشر (instagram_content_publish) موجودة."
                        : "إنستجرام: ناقص صلاحية النشر (instagram_content_publish). ضيفها في تطبيق Meta في الـ use case بتاع الإنستجرام وفي الـ Configuration بتاعه، وبعدين «جدّد الربط» على الإنستجرام." });
                }
            }
            return steps;
        }
        static async Task<HashSet<string>> Scopes(MetaLink l, MetaCreds k)
        {
            if (k == null || string.IsNullOrEmpty(k.Secret)) return null;
            try
            {
                var r = await MetaApp.Call(HttpMethod.Get, "debug_token?input_token=" + Uri.EscapeDataString(l.Token), k.AppId + "|" + k.Secret, null);
                var set = new HashSet<string>(); var data = WaJson.O(r, "data"); JsonElement arr;
                if (data.HasValue && data.Value.TryGetProperty("scopes", out arr) && arr.ValueKind == JsonValueKind.Array)
                    foreach (var x in arr.EnumerateArray()) if (x.ValueKind == JsonValueKind.String) set.Add(x.GetString());
                return set;
            }
            catch (MetaException) { return null; }
        }
    }

    // api/posts.ashx — the super admin only, except GET ?f=<file> (Meta fetches the uploads from there):
    //   GET                         the accounts, the posts, the reels, the limits
    //   POST ?action=piece&key=&i=  a 4 MB piece of an upload (the raw bytes); i=0 starts it (key from GET's newKey or any 32 hex)
    //   POST ?action=create         {text, media: ""|"upload"|"reel", key | reel, fb, ig, at (ISO; empty = now)}
    //   POST ?action=retry {id}     the failed targets again, now
    //   POST ?action=delete {id}    off the list (a post still waiting won't go; one already out stays on Facebook / Instagram)
    //   POST ?action=check          the permissions checklist
    public class PostsHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (req.HttpMethod == "GET" || req.HttpMethod == "HEAD")
            {
                var f = req.QueryString["f"];
                if (f != null) { MetaPosts.Serve(f, req, res); return; }
            }
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    if (!MetaAdminHandler.SignedIn(ctx, c)) { Web.Error(res, 401, "not_logged_in"); return; }
                    var site = Db.StoreBySlug(c, SiteBot.Slug);
                    if (site == null) { Web.Error(res, 400, "no_site", "متجر Sellybot لسه مااتعملش."); return; }
                    if (req.HttpMethod == "GET") { Web.Json(res, 200, State(c, site)); return; }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    string action = (req.QueryString["action"] ?? "").ToLowerInvariant();

                    if (action == "piece")
                    {
                        int i; if (!int.TryParse(req.QueryString["i"], out i) || i < 0 || i > 1000) { Web.Error(res, 400, "bad_request"); return; }
                        if (req.ContentLength > MetaPosts.Chunk) { Web.Error(res, 400, "too_big", "حتة الملف أكبر من المسموح."); return; }
                        var why = MetaPosts.AddPiece((req.QueryString["key"] ?? "").ToLowerInvariant(), i, req.InputStream, req.ContentLength);
                        if (why != null) { Web.Error(res, 400, "upload", why); return; }
                        Web.Json(res, 200, new Dictionary<string, object> { { "ok", true } });
                        return;
                    }

                    var b = Web.Body(req, 20000);
                    if (action == "create") { Create(c, site, b, req, res); return; }
                    if (action == "retry" || action == "delete")
                    {
                        var p = MetaPosts.Get(c, Web.Int(b, "id") ?? 0);
                        if (p == null || p.StoreId != site.Id) { Web.Error(res, 404, "not_found", "البوست ده مش موجود."); return; }
                        if (action == "delete")
                        {
                            if (p.MediaFile != null && !p.FileGone)   // an upload (a reel is the site's own file: MediaFile stays empty)
                                try { var path = Path.Combine(MetaPosts.Dir, p.MediaFile); if (File.Exists(path)) File.Delete(path); } catch (Exception ex) { Log.Error(ex); }
                            using (var cmd = Db.Cmd(c, "DELETE FROM dbo.SitePosts WHERE Id=@i", "@i", p.Id)) cmd.ExecuteNonQuery();
                        }
                        else
                        {
                            if (p.FbState != MetaPosts.Fail && p.IgState != MetaPosts.Fail) { Web.Error(res, 400, "nothing", "مفيش حاجة فشلت في البوست ده."); return; }
                            if (p.FileGone && p.Media != "") { Web.Error(res, 400, "gone", "الملف اتمسح من عندنا. اعمل البوست تاني."); return; }
                            using (var cmd = Db.Cmd(c, @"UPDATE dbo.SitePosts SET At=CASE WHEN At > SYSUTCDATETIME() THEN At ELSE SYSUTCDATETIME() END, DoneAt=NULL, ClaimedAt=NULL,
                                FbState=CASE WHEN FbState='fail' THEN 'wait' ELSE FbState END, FbError=CASE WHEN FbState='fail' THEN NULL ELSE FbError END,
                                IgState=CASE WHEN IgState='fail' THEN 'wait' ELSE IgState END, IgError=CASE WHEN IgState='fail' THEN NULL ELSE IgError END,
                                IgContainer=CASE WHEN IgState='fail' THEN NULL ELSE IgContainer END WHERE Id=@i", "@i", p.Id)) cmd.ExecuteNonQuery();
                            MetaPosts.Kick(p.Id);
                        }
                        Web.Json(res, 200, State(c, site));
                        return;
                    }
                    if (action == "check")
                    {
                        MetaLink fb = MetaApp.Link(c, site.Id, MetaApp.Fb), ig = MetaApp.Link(c, site.Id, MetaApp.Ig);
                        var steps = await MetaPosts.Check(fb, fb == null ? null : MetaApp.ForLink(c, fb), ig, ig == null ? null : MetaApp.ForLink(c, ig));
                        var st = State(c, site);
                        st["check"] = steps.Select(x => new Dictionary<string, object> { { "ok", x.Ok }, { "text", x.Text } }).ToList();
                        Web.Json(res, 200, st);
                        return;
                    }
                    Web.Error(res, 400, "bad_request");
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة. جرّب تاني."); }
        }

        static void Create(SqlConnection c, StoreInfo site, Dictionary<string, object> b, HttpRequest req, HttpResponse res)
        {
            string text = (Web.Str(b, "text", 6000) ?? "").Replace("\r\n", "\n").Trim();
            string media = (Web.Str(b, "media", 10) ?? "").ToLowerInvariant();
            object v; bool fb = b.TryGetValue("fb", out v) && v is bool && (bool)v, ig = b.TryGetValue("ig", out v) && v is bool && (bool)v;
            if (!fb && !ig) { Web.Error(res, 400, "no_target", "اختار هتنشر فين: فيسبوك أو إنستجرام أو الاتنين."); return; }
            if (media != "" && media != "upload" && media != "reel") { Web.Error(res, 400, "bad_request"); return; }
            if (media == "" && text.Length == 0) { Web.Error(res, 400, "empty", "اكتب كلام البوست أو حط صورة أو فيديو."); return; }
            if (ig && media == "") { Web.Error(res, 400, "ig_media", "إنستجرام مش بيقبل بوست كلام بس. حط صورة أو فيديو، أو شيل علامة إنستجرام."); return; }
            if (ig && text.Length > MetaPosts.MaxText) { Web.Error(res, 400, "long", "كلام البوست أطول من 2,200 حرف، وده أقصى حاجة إنستجرام بيقبلها."); return; }
            if (text.Length > MetaPosts.MaxFbText) { Web.Error(res, 400, "long", "كلام البوست طويل أوي (أقصاه 5,000 حرف)."); return; }
            if (ig && Regex.Matches(text, "#[\\p{L}\\p{N}_]+").Count > 30) { Web.Error(res, 400, "tags", "إنستجرام بيقبل 30 هاشتاج بس في البوست."); return; }

            // when: empty = now; otherwise a time from now to 60 days ahead
            DateTime at = DateTime.UtcNow; string atRaw = Web.Str(b, "at", 40) ?? "";
            if (atRaw.Length > 0)
            {
                DateTime t;
                if (!DateTime.TryParse(atRaw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t)) { Web.Error(res, 400, "bad_at", "الميعاد مش مفهوم."); return; }
                if (t < DateTime.UtcNow.AddMinutes(-2)) { Web.Error(res, 400, "past_at", "الميعاد ده فات. اختار ميعاد جاي، أو «انشر دلوقتي»."); return; }
                if (t > DateTime.UtcNow.AddDays(60)) { Web.Error(res, 400, "far_at", "الميعاد بعيد أوي (أقصاه شهرين من النهارده)."); return; }
                at = t < DateTime.UtcNow ? DateTime.UtcNow : t;
            }

            string kind = "", file = null, url = null, name = null; long bytes = 0;
            string origin = EasyOrders.Origin(req).TrimEnd('/');
            if (media == "reel")
            {
                file = Web.Str(b, "reel", 100) ?? "";
                var path = System.Web.Hosting.HostingEnvironment.MapPath("~/reels/" + file);
                if (!Regex.IsMatch(file, "^[A-Za-z0-9._-]{1,80}\\.mp4$") || path == null || !File.Exists(path)) { Web.Error(res, 400, "bad_reel", "الفيديو ده مش موجود في فيديوهات الشرح."); return; }
                kind = "video"; url = origin + "/reels/" + file; name = file; bytes = new FileInfo(path).Length; file = null;   // the site's own file: never deleted by us
            }
            else if (media == "upload")
            {
                string why;
                file = MetaPosts.Finish((Web.Str(b, "key", 40) ?? "").ToLowerInvariant(), out kind, out bytes, out why);
                if (file == null) { Web.Error(res, 400, "bad_file", why); return; }
                url = origin + "/api/posts.ashx?f=" + file; name = Web.Str(b, "name", 200);
            }

            int id;
            using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.SitePosts(StoreId, Body, Media, MediaFile, MediaUrl, MediaName, MediaBytes, ToFb, ToIg, At, FbState, IgState)
                OUTPUT INSERTED.Id VALUES(@s, @t, @m, @f, @u, @n, @b, @fb, @ig, @at, @fs, @is)",
                "@s", site.Id, "@t", text, "@m", kind, "@f", (object)file ?? DBNull.Value, "@u", (object)url ?? DBNull.Value, "@n", (object)name ?? DBNull.Value,
                "@b", bytes > 0 ? (object)bytes : DBNull.Value, "@fb", fb, "@ig", ig, "@at", at, "@fs", fb ? MetaPosts.Wait : "", "@is", ig ? MetaPosts.Wait : ""))
                id = (int)cmd.ExecuteScalar();
            if (at <= DateTime.UtcNow.AddSeconds(30)) MetaPosts.Kick(id);
            var st = State(c, site); st["made"] = id;
            Web.Json(res, 200, st);
        }

        static Dictionary<string, object> State(SqlConnection c, StoreInfo site)
        {
            MetaLink fb = MetaApp.Link(c, site.Id, MetaApp.Fb), ig = MetaApp.Link(c, site.Id, MetaApp.Ig);
            Func<MetaLink, object> acc = l => l == null ? null : new Dictionary<string, object> { { "name", l.Name ?? l.AccountId }, { "id", l.AccountId } };
            return new Dictionary<string, object> {
                { "fb", acc(fb) }, { "ig", acc(ig) }, { "posts", MetaPosts.List(c, site.Id) }, { "reels", MetaPosts.Reels() }, { "newKey", MetaPosts.NewKey() },
                { "chunk", MetaPosts.Chunk }, { "maxVideo", MetaPosts.MaxVideo }, { "maxImage", MetaPosts.MaxImage }, { "maxText", MetaPosts.MaxText } };
        }
    }
}
