// Live notifications for the merchant's phone app (StoreEvents.cs says what they are). On the same /signalr as the admin's (AdminLive.cs):
//   hub "store"   only with a signed-in owner's rc_auth cookie (the same as dashboard.html; Me.FromCookie checks it, an ended sign-in included). The app calls
//                 hello(cursor) when it connects and gets what it missed; then the server calls events(result) and badges(map), each
//                 store's own only: every connection is kept with its store and sent to by its id (no groups: with long polling a
//                 group needs the client to send a groups token back on every poll).
//   the watcher   every 4 s while an app is connected (every 20 s otherwise, only for iPhone pushes), and right after an event is
//                 fired (Poke): the new rows of dbo.StoreEvents go to the connected apps of their store and, for each of the store's
//                 iPhones that wants that kind, through Apple's push service (Apns.cs, the same Apple key as the admin's: one app).
//                 Apple's part runs in one app copy at a time (an applock) from a cursor kept in AppSettings (StorePushCursor), so a
//                 restart neither repeats nor loses a push. The badge on the push is the store's total.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Microsoft.AspNet.SignalR;
using Microsoft.AspNet.SignalR.Hubs;

namespace RiwaqChat
{
    // a signed-in store owner's cookie (rc_auth), still valid
    public class StoreOnlyAttribute : AuthorizeAttribute
    {
        static bool Ok(IRequest r) { return r != null && StoreLive.StoreOf(r) != null; }
        public override bool AuthorizeHubConnection(HubDescriptor hubDescriptor, IRequest request) { return Ok(request); }
        public override bool AuthorizeHubMethodInvocation(IHubIncomingInvokerContext hubIncomingInvokerContext, bool appliesToMethod) { return Ok(hubIncomingInvokerContext.Hub.Context.Request); }
    }

    [HubName("store"), StoreOnly]
    public class StoreHub : Hub
    {
        public override Task OnConnected() { StoreLive.Join(Context.ConnectionId, Context.Request); return base.OnConnected(); }
        public override Task OnReconnected() { StoreLive.Join(Context.ConnectionId, Context.Request); return base.OnReconnected(); }
        public override Task OnDisconnected(bool stopCalled) { StoreLive.Leave(Context.ConnectionId); return base.OnDisconnected(stopCalled); }

        // what the app missed since its cursor, the badges, and a new cursor (StoreEvents.Since)
        public object Hello(string cursor)
        {
            var id = StoreLive.StoreOf(Context.Request);
            if (id == null) return null;
            StoreLive.Join(Context.ConnectionId, Context.Request);   // the store this connection is for now (after «تبديل المتجر» the app connects again anyway)
            using (var c = Db.Open())
            {
                var s = Db.StoreById(c, id.Value);
                return s == null ? null : StoreEvents.Since(c, s, cursor).Json();
            }
        }
    }

    public static class StoreLive
    {
        const string CookieName = "rc_auth";   // Web.SignIn's cookie (the dashboard's)
        // connection -> its store and the cookie it came with (looked at again before each push: a signed-out cookie stops getting them)
        class Conn { public int StoreId; public string Cookie; }
        static readonly ConcurrentDictionary<string, Conn> Live = new ConcurrentDictionary<string, Conn>();
        static Timer timer;
        static int busy;
        static long seen;                                          // the last event id sent to the connected apps
        static readonly ConcurrentDictionary<int, string> Badges = new ConcurrentDictionary<int, string>();   // what each store's apps were told
        static DateTime lastQuiet = DateTime.MinValue, devicesAt = DateTime.MinValue, badgesAt = DateTime.MinValue, cleanAt = DateTime.MinValue, pokedAt = DateTime.MinValue;
        static int iphones;

        public static int Connected { get { return Live.Count; } }

        public static void Join(string id, IRequest r)
        {
            var cookie = CookieOf(r); var storeId = StoreOf(cookie);
            if (storeId == null) return;
            if (Interlocked.Read(ref seen) == 0) try { using (var c = Db.Open()) Interlocked.CompareExchange(ref seen, Max(c), 0); } catch (Exception ex) { Log.Error(ex); }
            Live[id] = new Conn { StoreId = storeId.Value, Cookie = cookie };
            Start();
        }
        public static void Leave(string id) { Conn s; Live.TryRemove(id, out s); }

        public static void Start()
        {
            if (timer != null) return;
            lock (Live) if (timer == null) timer = new Timer(Tick, null, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(4));
        }

        // an event was just fired: look now instead of at the next tick (at most once a second)
        public static void Poke()
        {
            var t = timer; var now = DateTime.UtcNow;
            if (t == null || now - pokedAt < TimeSpan.FromSeconds(1)) return;
            pokedAt = now; lastQuiet = DateTime.MinValue;
            try { t.Change(TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(4)); } catch (ObjectDisposedException) { }
        }

        // ---------- who is it ----------
        // The store a cookie signs in: Me.FromCookie, the same check as every owner request (the signature, the expiry, and an
        // ended sign-in: Stores.SignedOutAt), so a cookie ended there is ended here too. Kept 10 s per cookie: a long-polling app
        // asks for every poll, and the watcher asks before each push.
        static readonly ConcurrentDictionary<string, Tuple<int?, DateTime>> Known = new ConcurrentDictionary<string, Tuple<int?, DateTime>>();
        static string CookieOf(IRequest r) { Cookie ck; return r != null && r.Cookies.TryGetValue(CookieName, out ck) ? ck.Value : null; }
        public static int? StoreOf(IRequest r) { return StoreOf(CookieOf(r)); }
        public static int? StoreOf(string cookie)
        {
            if (string.IsNullOrEmpty(cookie) || cookie.Length > 400) return null;
            Tuple<int?, DateTime> hit;
            if (Known.TryGetValue(cookie, out hit) && DateTime.UtcNow - hit.Item2 < TimeSpan.FromSeconds(10)) return hit.Item1;
            int? id = null;
            try { using (var c = Db.Open()) { var s = Me.FromCookie(c, cookie); id = s == null ? (int?)null : s.Id; } }
            catch (Exception ex) { Log.Error(ex); return null; }
            if (Known.Count > 5000) Known.Clear();
            Known[cookie] = Tuple.Create(id, DateTime.UtcNow);
            return id;
        }

        static long Max(SqlConnection c) { using (var cmd = Db.Cmd(c, "SELECT ISNULL(MAX(Id), 0) FROM dbo.StoreEvents")) return Convert.ToInt64(cmd.ExecuteScalar()); }

        class Row { public long Id; public int StoreId; public string Kind, Title, Body, Route; public object At; }
        static List<Row> Rows(SqlConnection c, long after, int top, int minutes = 0)
        {
            var list = new List<Row>();
            using (var cmd = Db.Cmd(c, "SELECT TOP (@n) Id, StoreId, Kind, Title, Body, Route, At FROM dbo.StoreEvents WHERE Id > @a" +
                (minutes > 0 ? " AND At > DATEADD(MINUTE, -@m, SYSUTCDATETIME())" : "") + " ORDER BY Id DESC", "@n", top, "@a", after, "@m", minutes))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add(new Row { Id = r.GetInt64(0), StoreId = r.GetInt32(1), Kind = r.GetString(2), Title = r.GetString(3), Body = r.GetString(4), Route = r.GetString(5), At = r[6] });
            list.Reverse();
            return list;
        }

        // ---------- the watcher ----------
        static void Tick(object _)
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            try
            {
                bool live = Connected > 0;
                if (!live && DateTime.UtcNow - lastQuiet < TimeSpan.FromSeconds(20)) return;
                lastQuiet = DateTime.UtcNow;
                using (var c = Db.Open())
                {
                    if (live) Send(c);
                    else { Interlocked.Exchange(ref seen, 0); Badges.Clear(); }
                    try { Push(c); } catch (Exception ex) { Log.Error(ex); }
                    if (DateTime.UtcNow - cleanAt > TimeSpan.FromHours(6))
                    {
                        cleanAt = DateTime.UtcNow;
                        using (var cmd = Db.Cmd(c, "DELETE TOP (5000) FROM dbo.StoreEvents WHERE At < DATEADD(DAY, -@d, SYSUTCDATETIME())", "@d", StoreEvents.KeepDays)) cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (Exception ex) { Log.Error(ex); }
            finally { Interlocked.Exchange(ref busy, 0); }
        }

        // the connected apps: each store's new events (with its badges), and the badges alone when they changed (every 20 s)
        static void Send(SqlConnection c)
        {
            var hub = GlobalHost.ConnectionManager.GetHubContext<StoreHub>();
            var byStore = Live.GroupBy(x => x.Value.StoreId).ToDictionary(g => g.Key, g => (IList<string>)g.Select(x => x.Key).ToList());
            // right before sending: a connection whose cookie was ended since (signed out, «اخرج من الأجهزة التانية», a new password)
            // gets nothing more (only the stores that have something to send are looked at)
            Func<int, IList<string>, IList<string>> alive = (storeId, ids) =>
            {
                var keep = new List<string>();
                foreach (var id in ids) { Conn x; if (Live.TryGetValue(id, out x) && StoreOf(x.Cookie) == storeId) keep.Add(id); else Live.TryRemove(id, out x); }
                return keep;
            };
            long was = Interlocked.Read(ref seen), max = Max(c);
            if (was == 0) { Interlocked.Exchange(ref seen, max); was = max; }
            var told = new HashSet<int>();
            if (max > was)
            {
                var rows = Rows(c, was, 500);
                Interlocked.Exchange(ref seen, max);
                foreach (var g in rows.GroupBy(x => x.StoreId))
                {
                    IList<string> ids;
                    if (!byStore.TryGetValue(g.Key, out ids) || (ids = alive(g.Key, ids)).Count == 0) continue;
                    var s = Db.StoreById(c, g.Key); if (s == null) continue;
                    var res = new StoreEvents.Result { Badges = StoreApp.Badges(c, s), Cursor = StoreEvents.CursorOf(g.Key, g.Max(x => x.Id)) };
                    foreach (var x in g.Skip(Math.Max(0, g.Count() - 30))) res.Events.Add(StoreEvents.Ev(x.Id, x.Kind, x.Title, x.Body, x.Route, x.At));
                    hub.Clients.Clients(ids).events(res.Json());
                    Badges[g.Key] = Web.Js.Serialize(res.Badges); told.Add(g.Key);
                }
            }
            if (DateTime.UtcNow - badgesAt < TimeSpan.FromSeconds(20)) return;
            badgesAt = DateTime.UtcNow;
            foreach (var kv in byStore.Take(300))
            {
                if (told.Contains(kv.Key)) continue;
                var s = Db.StoreById(c, kv.Key); if (s == null) continue;
                var b = StoreApp.Badges(c, s); var j = Web.Js.Serialize(b); string had;
                if (Badges.TryGetValue(kv.Key, out had) && had == j) continue;
                bool first = had == null;
                Badges[kv.Key] = j;
                if (first) continue;   // the first look only sets what the app got from hello
                var to = alive(kv.Key, kv.Value);
                if (to.Count > 0) hub.Clients.Clients(to).badges(b);
            }
            foreach (var k in Badges.Keys.Where(k => !byStore.ContainsKey(k)).ToList()) { string x; Badges.TryRemove(k, out x); }
        }

        // Apple's push service for closed iPhone apps: one app copy at a time, from the cursor in AppSettings. Only events from the last
        // 10 minutes: a phone that registers later never gets old news. A burst sends each store's last 5.
        static void Push(SqlConnection c)
        {
            if (DateTime.UtcNow - devicesAt > TimeSpan.FromMinutes(1))
            {
                using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.StoreDevices WHERE PushToken IS NOT NULL AND RevokedAt IS NULL AND Platform='ios' AND LastAt > DATEADD(DAY, -@d, SYSUTCDATETIME())", "@d", StoreApp.DeviceDays))
                    iphones = (int)cmd.ExecuteScalar();
                devicesAt = DateTime.UtcNow;
            }
            if (iphones == 0) return;
            var k = Apns.Load(c);
            if (k == null) return;
            using (var lk = Db.Cmd(c, "DECLARE @r INT; EXEC @r = sp_getapplock @Resource='storepush', @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=0; SELECT @r;"))
                if (Convert.ToInt32(lk.ExecuteScalar()) < 0) return;
            try
            {
                string wasText;
                // straight from the table: Billing.Get keeps settings 30 s, and an old cursor would send a push twice
                using (var cmd = Db.Cmd(c, "SELECT [Value] FROM dbo.AppSettings WHERE [Key]='StorePushCursor'")) wasText = cmd.ExecuteScalar() as string;
                long was, max = Max(c);
                if (!long.TryParse(wasText ?? "", out was) || was > max) { Billing.Set(c, "StorePushCursor", max.ToString()); return; }   // first run: from now
                if (max == was) return;
                // oldest first, 300 a round: a bigger burst (the admin's «🔔 إشعار للأبلكيشن» to every store, AppNotify.cs) goes on in the next rounds
                var rows = new List<Row>();
                using (var cmd = Db.Cmd(c, "SELECT TOP 300 Id, StoreId, Kind, Title, Body, Route, At FROM dbo.StoreEvents WHERE Id > @a AND Id <= @m AND At > DATEADD(MINUTE, -10, SYSUTCDATETIME()) ORDER BY Id", "@a", was, "@m", max))
                using (var r = cmd.ExecuteReader())
                    while (r.Read()) rows.Add(new Row { Id = r.GetInt64(0), StoreId = r.GetInt32(1), Kind = r.GetString(2), Title = r.GetString(3), Body = r.GetString(4), Route = r.GetString(5), At = r[6] });
                Billing.Set(c, "StorePushCursor", (rows.Count == 300 ? rows[rows.Count - 1].Id : max).ToString());
                if (rows.Count == 0) return;
                var stores = rows.Select(x => x.StoreId).Distinct().ToList();
                var devs = new Dictionary<int, List<Apns.Device>>();
                using (var cmd = Db.Cmd(c, @"SELECT Id, StoreId, Name, PushToken, PushEnv, Prefs FROM dbo.StoreDevices
                    WHERE PushToken IS NOT NULL AND RevokedAt IS NULL AND Platform='ios' AND LastAt > DATEADD(DAY, -@d, SYSUTCDATETIME()) AND StoreId IN (" + string.Join(",", stores) + ")", "@d", StoreApp.DeviceDays))
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                    {
                        int sid = r.GetInt32(1); List<Apns.Device> l;
                        if (!devs.TryGetValue(sid, out l)) devs[sid] = l = new List<Apns.Device>();
                        l.Add(new Apns.Device { Id = r.GetInt32(0), Name = r.GetString(2), Token = r.GetString(3), Env = r[4] as string ?? "production", Prefs = r[5] as string, Table = "StoreDevices" });
                    }
                var sends = new List<Task<string>>();
                foreach (var g in rows.GroupBy(x => x.StoreId))
                {
                    List<Apns.Device> mine;
                    if (!devs.TryGetValue(g.Key, out mine)) continue;
                    var s = Db.StoreById(c, g.Key); if (s == null) continue;
                    int badge = 0; try { badge = Convert.ToInt32(StoreApp.Badges(c, s)["total"]); } catch (Exception ex) { Log.Error(ex); }
                    foreach (var e in g.Skip(Math.Max(0, g.Count() - 5)))
                        foreach (var d in mine)
                        {
                            if (!Wants(d.Prefs, e.Kind)) continue;
                            try { sends.Add(Apns.Send(k, d, e.Title, e.Body, e.Route, badge, e.Kind)); }
                            catch (Exception ex) { Log.Error(ex); }
                        }
                }
                if (sends.Count == 0) return;
                System.Web.Hosting.HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    string worst = null;
                    foreach (var t in sends) { try { var why = await t.ConfigureAwait(false); if (why != null) worst = why; } catch (Exception ex) { worst = ex.GetBaseException().Message; Log.Error(ex); } }
                    try { using (var c2 = Db.Open()) Billing.Set(c2, "StoreApnsLast", (worst == null ? "ok" : "error: " + worst) + "|" + DateTime.UtcNow.ToString("o")); } catch (Exception ex) { Log.Error(ex); }
                });
            }
            finally
            {
                using (var un = Db.Cmd(c, "EXEC sp_releaseapplock @Resource='storepush', @LockOwner='Session';")) un.ExecuteNonQuery();
            }
        }

        // a phone's choices (StoreDevices.Prefs): null = every kind, otherwise the kinds it named ("" = none)
        public static bool Wants(string prefs, string kind) { return prefs == null || prefs.Split(',').Select(x => x.Trim()).Contains(kind); }
    }
}
