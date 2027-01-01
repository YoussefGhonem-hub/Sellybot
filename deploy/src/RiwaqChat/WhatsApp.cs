// WhatsApp: the store's own WhatsApp number answers customers with the same assistant as the site chat (same data, rules,
// Shopify tools and monthly quota).
//
// Since 2026-11-28 the linked-device part is Sellybot's own server (deploy/wa-bridge, Baileys; WaBridge.cs), AppSettings
// WaProvider = "bridge" (default). Sellybot creates every number on it by itself, and the owner only scans the QR. The class
// Wapilot below stays the one door every sender uses: with the bridge's token (WaBridge.Is) each call goes to WaBridge, otherwise
// to the Wapilot API as before (WaProvider = "wapilot", or a store still on its own Wapilot token). What follows describes Wapilot.
//
// Two ways to connect (see WaAccount):
// - Sellybot's account (default): the super admin saves ONE Wapilot token (admin.html → الواتساب) and creates numbers
//   (instances) in the Wapilot app; the API can't create them. A store owner presses "اربط واتساب المتجر", gets a free
//   number, and scans its QR (polled from Wapilot) with the store's phone. All numbers post to one webhook URL
//   (api/wa-webhook.ashx?key=<platform secret>) and messages are routed to the store by instance_id.
// - The owner's own Wapilot account: they paste their own API token, then paste our per-store webhook URL into Wapilot
//   (events "message", and "message.any" if they want the bot to step aside when they answer a customer themselves).
//
// Flow: Wapilot -> api/wa-webhook.ashx?[store=<slug>&]key=<secret>  (Wapilot signs nothing, so the URL carries a secret)
//       -> message saved (duplicates dropped) -> 200 right away
//       -> background: wait a few seconds (customers often send 2-3 short messages), answer the latest one with the
//          whole recent conversation, send it with Wapilot's send-message.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.SqlClient;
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
using Anthropic.Models.Messages;

namespace RiwaqChat
{
    public class WaException : Exception
    {
        public int Status; public string Code;
        public WaException(string message, int status = 0, string code = null) : base(message) { Status = status; Code = code; }
    }

    // ---------- Wapilot API client ----------
    public static class Wapilot
    {
        static string Base { get { return Web.Setting("WapilotBase", "https://api.wapilot.net/api/v2/").TrimEnd('/') + "/"; } }   // setting only for local tests
        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
        static Wapilot() { Http.DefaultRequestHeaders.UserAgent.ParseAdd("Sellybot/1.0"); }

        public class Instance { public string Id, Name, Status, Number; public bool IsApi; }

        static Task<JsonElement> Call(HttpMethod method, string path, string token, object body = null, string idem = null)
        {
            return Call(method, path, token, body == null ? null : (Func<HttpContent>)(() => new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")), idem);
        }

        // content: made fresh for each attempt (a request's content can't be sent twice), null for none
        static async Task<JsonElement> Call(HttpMethod method, string path, string token, Func<HttpContent> content, string idem)
        {
            var req = new HttpRequestMessage(method, Base + path);
            // Wapilot reads either header (Authorization wins). Both go out, so a host that strips the non-standard "token" header still authenticates.
            req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
            req.Headers.TryAddWithoutValidation("token", token);
            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            if (idem != null) req.Headers.TryAddWithoutValidation("Idempotency-Key", idem);
            if (content != null) req.Content = content();
            HttpResponseMessage resp;
            try { resp = await Http.SendAsync(req); }
            catch (Exception ex) { Log.Error(ex); throw new WaException("مقدرناش نوصل لخدمة الواتساب دلوقتي. جرّب تاني كمان شوية."); }
            using (resp)
            {
                string text = await resp.Content.ReadAsStringAsync();
                JsonElement root = default(JsonElement);
                bool parsed = false;
                try { using (var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text)) { root = doc.RootElement.Clone(); parsed = true; } } catch { }
                int status = (int)resp.StatusCode;
                if (status >= 200 && status < 300 && parsed) return root;
                string code = parsed ? WaJson.S(root, "code") : null, msg = parsed ? WaJson.S(root, "message") : null;
                if (!parsed) msg = System.Text.RegularExpressions.Regex.Replace(text ?? "", @"<[^>]*>|\s+", " ").Trim();   // not Wapilot's JSON (a proxy page?)
                if (status >= 400) Log.Error(new Exception("Wapilot " + method + " " + path.Split('/')[0] + " -> " + status + " " + code + " " + (msg ?? "")));
                throw Friendly(status, code, msg);
            }
        }

        // e.g. INSTANCE_NOT_API_SUBSCRIPTION (seen 2026-11-23: a number on the account with no "API" plan paid for)
        public static bool NoSubscription(string code) { return (code ?? "").IndexOf("SUBSCRIPTION", StringComparison.OrdinalIgnoreCase) >= 0; }

        static WaException Friendly(int status, string code, string msg)
        {
            code = code ?? "";
            string text;
            if (status == 401 || code == "TOKEN_INVALID")
            {
                var why = (msg ?? "").Trim(); if (why.Length > 120) why = why.Substring(0, 120);
                // Store owners can see these: never name the provider (Sellybot keeps it private)
                text = "مفتاح خدمة الواتساب مش صح أو انتهى."
                     + " [" + status + (code.Length > 0 ? " " + code : "") + (why.Length > 0 ? ": " + why : "") + "]";
            }
            else if (code == "INSTANCE_FORBIDDEN") text = "رقم الربط ده مش تبع الحساب ده.";
            else if (code == "INSTANCE_NOT_READY") text = "رقم الواتساب مش متصل دلوقتي. اربطه تاني بالـ QR.";
            // the number has no (or an ended) subscription on Sellybot's provider account: ours to fix, nothing for the owner to do
            else if (NoSubscription(code)) text = "رقم ربط الواتساب محتاج تجديد من عندنا، ومش محتاج تعمل أي حاجة. بلّغنا فريق الدعم وهنظبطه في أقرب وقت.";
            else if (status == 404) text = "رقم الربط مش موجود. كلّم الدعم.";
            else if (status == 429) text = "الطلبات كتير دلوقتي، هنحاول تاني بعد شوية.";
            else text = "خدمة الواتساب مش متاحة دلوقتي (" + status + (code.Length > 0 ? " " + code : "") + "). جرّب تاني كمان شوية.";
            return new WaException(text, status, code);
        }

        public static async Task<List<Instance>> Instances(string token)
        {
            if (WaBridge.Is(token)) return await WaBridge.Instances(token);
            var root = await Call(HttpMethod.Get, "instances", token);
            var list = new List<Instance>();
            JsonElement arr;
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("instances", out arr) && arr.ValueKind == JsonValueKind.Array)
                foreach (var e in arr.EnumerateArray())
                {
                    var id = WaJson.S(e, "instance_uniquename");
                    if (string.IsNullOrEmpty(id)) continue;
                    list.Add(new Instance
                    {
                        Id = id, Name = WaJson.S(e, "instance_name") ?? id, Status = WaJson.S(e, "status", "session_status") ?? "",
                        Number = WaChat.Digits(WaJson.S(e, "me_id")), IsApi = WaJson.B(e, "is_api") ?? true,
                    });
                }
            return list;
        }

        // Live connection state: QR instances have /status; Official ones only the instance details.
        public static async Task<Instance> Status(string token, string instance)
        {
            if (WaBridge.Is(token)) return await WaBridge.Status(token, instance);
            string id = Uri.EscapeDataString(instance);
            try
            {
                var r = await Call(HttpMethod.Get, "instances/" + id + "/status", token);
                return new Instance { Id = instance, Status = WaJson.S(r, "status") ?? "", Number = WaChat.Digits(WaJson.S(r, "me_id")) };
            }
            catch (WaException ex) when (ex.Status != 401 && ex.Code != "TOKEN_INVALID")
            {
                var r = await Call(HttpMethod.Get, "instances/" + id, token);
                JsonElement inst; if (!r.TryGetProperty("instance", out inst)) inst = r;
                return new Instance { Id = instance, Name = WaJson.S(inst, "instance_name"), Status = WaJson.S(inst, "status", "session_status") ?? "", Number = WaChat.Digits(WaJson.S(inst, "me_id")) };
            }
        }

        // QR to link a phone to the instance: a "data:image/png;base64,..." string, or null when none is available
        // (already linked, or the session is stopped). Needs a QR instance (not Official).
        public static async Task<string> Qr(string token, string instance)
        {
            if (WaBridge.Is(token)) return await WaBridge.Qr(token, instance);
            try
            {
                var r = await Call(HttpMethod.Get, "instances/" + Uri.EscapeDataString(instance) + "/qr-code", token);
                var qr = WaJson.S(r, "qr", "qr_code", "qrcode");
                return string.IsNullOrEmpty(qr) ? null : (qr.StartsWith("data:image/") ? qr : "data:image/png;base64," + qr);
            }
            catch (WaException ex) when (ex.Status == 404) { return null; }
            catch (WaException ex) when (ex.Status == 409 || (ex.Code ?? "").StartsWith("PASSKEY"))
            {
                throw new WaException("واتساب طالب تأكيد إضافي قبل الربط. كلّم الدعم وهنكمّله معاك.", ex.Status, ex.Code);
            }
        }

        // The QR, and whether a linking code is still out (our own server only; Wapilot has no codes)
        public static async Task<Tuple<string, bool>> QrInfo(string token, string instance)
        {
            if (WaBridge.Is(token)) return await WaBridge.QrInfo(token, instance);
            return Tuple.Create(await Qr(token, instance), false);
        }

        // Linking with a code instead of the QR (WaBridge.Pair): our own server only
        public static Task<WaBridge.PairResult> Pair(string token, string instance, string phone)
        {
            if (!WaBridge.Is(token)) throw new WaException("الربط بالكود مش متاح دلوقتي، اربط بالـ QR.", 400, "NO_PAIR");
            return WaBridge.Pair(token, instance, phone);
        }

        // Session controls for QR instances: start (so a QR is produced), logout (unlinks the phone).
        public static Task Start(string token, string instance) { if (WaBridge.Is(token)) return WaBridge.Start(token, instance); return Call(HttpMethod.Post, "instances/" + Uri.EscapeDataString(instance) + "/start", token, new Dictionary<string, object>()); }
        public static Task Logout(string token, string instance) { if (WaBridge.Is(token)) return WaBridge.Logout(token, instance); return Call(HttpMethod.Post, "instances/" + Uri.EscapeDataString(instance) + "/logout", token, new Dictionary<string, object>()); }

        // A number the store no longer needs: the bridge deletes it (it made it for this store); on Wapilot the phone is logged out
        // and the number goes back to the pool.
        public static Task Release(string token, string instance) { return WaBridge.Is(token) ? WaBridge.Delete(token, instance) : Logout(token, instance); }

        // A new number for a store: only the bridge can make one (Wapilot's numbers are made in its app)
        public static Task<Instance> Create(string token, string name) { if (!WaBridge.Is(token)) throw new WaException("مفيش رقم ربط فاضي دلوقتي.", 409, "NO_CREATE"); return WaBridge.Create(token, name); }

        // "typing…" while the assistant writes: the bridge only (Wapilot has nothing like it)
        public static Task Typing(string token, string instance, string chatId) { return WaBridge.Is(token) ? WaBridge.Typing(token, instance, chatId) : Task.CompletedTask; }

        // Which send route works for an instance (QR "/{id}/send-message" or Official "/official/{id}/send-message"), learned on first use.
        static readonly ConcurrentDictionary<string, bool> Official = new ConcurrentDictionary<string, bool>();

        // Returns Wapilot's message_id (null when it gives none). The message is only queued at Wapilot: MessageStatus tells if it went out.
        public static Task<string> Send(string token, string instance, string chatId, string text, string idem)
        {
            if (WaBridge.Is(token)) return WaBridge.Send(token, instance, chatId, text, idem);
            var body = new Dictionary<string, object> { { "chat_id", chatId }, { "text", text } };
            return Queue(token, instance, "send-message", () => new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"), idem);
        }

        // A picture (jpg / png / webp; Wapilot takes up to 10 MB) with an optional caption (Official numbers: up to 1024 characters)
        // a file (OwnerFiles: «متجري»'s ready Excel): our own server only; null = this number can't (Wapilot), send a link instead
        public static Task<string> SendDocument(string token, string instance, string chatId, byte[] file, string contentType, string fileName, string caption, string idem)
        {
            if (WaBridge.Is(token)) return WaBridge.SendDocument(token, instance, chatId, file, contentType, fileName, caption, idem);
            return Task.FromResult<string>(null);
        }

        public static Task<string> SendImage(string token, string instance, string chatId, byte[] image, string contentType, string caption, string idem)
        {
            if (WaBridge.Is(token)) return WaBridge.SendImage(token, instance, chatId, image, contentType, caption, idem);
            string ext = contentType == "image/png" ? "png" : contentType == "image/webp" ? "webp" : "jpg";
            return Queue(token, instance, "send-image", () =>
            {
                var form = new MultipartFormDataContent();
                form.Add(new StringContent(chatId, Encoding.UTF8), "chat_id");
                var pic = new ByteArrayContent(image);
                pic.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
                form.Add(pic, "media", "offer." + ext);
                if (!string.IsNullOrEmpty(caption)) form.Add(new StringContent(caption, Encoding.UTF8), "caption");
                return form;
            }, idem);
        }

        // QR numbers: /{id}/<what>; Official ones: /official/{id}/<what>. The QR route is tried first and the one that worked is remembered.
        static async Task<string> Queue(string token, string instance, string what, Func<HttpContent> content, string idem)
        {
            string id = Uri.EscapeDataString(instance);
            bool official;
            if (Official.TryGetValue(instance, out official) && official) return WaJson.S(await Call(HttpMethod.Post, "official/" + id + "/" + what, token, content, idem), "message_id");
            try
            {
                var r = await Call(HttpMethod.Post, id + "/" + what, token, content, idem);
                Official[instance] = false;
                return WaJson.S(r, "message_id");
            }
            catch (WaException ex) when (ex.Status == 404 || ex.Code == "MESSAGE_TYPE_UNSUPPORTED" || (ex.Code ?? "").Contains("OFFICIAL"))
            {
                var r = await Call(HttpMethod.Post, "official/" + id + "/" + what, token, content, idem);
                Official[instance] = true;
                return WaJson.S(r, "message_id");
            }
        }

        // What happened to a queued message: "pending" (still in Wapilot's queue), "delivered" (it went out) or "failed" (Error = why),
        // or null when Wapilot doesn't know it. Wapilot's finished messages are "delivered", or carry an error_code / error_type.
        public class Sent { public string Status, Error; }
        public static async Task<Sent> MessageStatus(string token, string instance, string messageId)
        {
            if (WaBridge.Is(token)) return await WaBridge.MessageStatus(token, instance, messageId);
            bool official;
            string path = (Official.TryGetValue(instance, out official) && official ? "official/" : "") + Uri.EscapeDataString(instance) + "/messages/" + Uri.EscapeDataString(messageId);
            JsonElement r;
            try { r = await Call(HttpMethod.Get, path, token); }
            catch (WaException ex) when (ex.Status == 404) { return null; }
            var d = WaJson.O(r, "data") ?? r;
            string status = (WaJson.S(d, "status") ?? "").ToLowerInvariant(), err = WaJson.S(d, "error_code", "error_type");
            if (!string.IsNullOrEmpty(err) || status.Contains("fail") || status.Contains("error") || status.Contains("reject") || status == "cancelled")
                return new Sent { Status = "failed", Error = err ?? status };
            if (status == "" || status == "pending" || status == "queued" || status == "processing" || status == "sending" || status == "scheduled") return new Sent { Status = "pending" };
            return new Sent { Status = "delivered" };
        }

        // Reply buttons exist only on Official (Meta) numbers. True when sent, false when the number is a QR one (send text instead).
        public static async Task<bool> TrySendButtons(string token, string instance, string chatId, string body, string[][] buttons, string idem)
        {
            if (WaBridge.Is(token)) return false;   // a linked device has no reply buttons: the text with 1 / 2 goes instead
            bool official;
            if (!Official.TryGetValue(instance, out official) || !official) return false;
            var btns = buttons.Select(b => new Dictionary<string, object> { { "id", b[0] }, { "title", b[1] } }).ToList();
            var payload = new Dictionary<string, object> { { "chat_id", chatId }, { "interactive", new Dictionary<string, object> { { "body", body }, { "buttons", btns } } } };
            try { await Call(HttpMethod.Post, "official/" + Uri.EscapeDataString(instance) + "/send-buttons", token, payload, idem); return true; }
            catch (WaException ex) when (ex.Code == "MESSAGE_TYPE_UNSUPPORTED") { return false; }
        }

        // WhatsApp may hide a customer's number behind a "...@lid" id; Wapilot can map it back to the phone number.
        static readonly ConcurrentDictionary<string, string> Lids = new ConcurrentDictionary<string, string>();
        public static async Task<string> LidPhone(string token, string instance, string lid)
        {
            if (WaBridge.Is(token)) return await WaBridge.LidPhone(token, instance, lid);
            string hit;
            if (Lids.TryGetValue(lid, out hit)) return hit;
            try
            {
                var r = await Call(HttpMethod.Get, Uri.EscapeDataString(instance) + "/lids/" + Uri.EscapeDataString(lid), token);
                string found = null;
                Action<JsonElement> walk = null;
                walk = e =>
                {
                    if (found != null) return;
                    if (e.ValueKind == JsonValueKind.Object) foreach (var p in e.EnumerateObject()) walk(p.Value);
                    else if (e.ValueKind == JsonValueKind.Array) foreach (var x in e.EnumerateArray()) walk(x);
                    else if (e.ValueKind == JsonValueKind.String) { var d = WaChat.Digits(e.GetString()); if (d != null && !e.GetString().Contains("@lid")) found = d; }
                };
                walk(r);
                if (found != null) Lids[lid] = found;
                return found;
            }
            catch (WaException) { return null; }
        }

        // The assistant writes light Markdown for the site; WhatsApp has its own: *bold*, _italic_, ~strike~.
        public static string Format(string md)
        {
            var s = (md ?? "").Replace("\r\n", "\n");
            s = Regex.Replace(s, @"\[([^\]\n]+)\]\((https?://[^)\s]+)\)", m => m.Groups[1].Value.Trim() == m.Groups[2].Value ? m.Groups[2].Value : m.Groups[1].Value + ": " + m.Groups[2].Value);
            s = Regex.Replace(s, @"^\s{0,3}#{1,6}\s*(.+?)\s*#*\s*$", "*$1*", RegexOptions.Multiline);
            s = Regex.Replace(s, @"\*\*(.+?)\*\*", "*$1*");
            s = Regex.Replace(s, @"__(.+?)__", "_$1_");
            s = Regex.Replace(s, @"~~(.+?)~~", "~$1~");
            s = Regex.Replace(s, @"^(\s*)[-*+]\s+", "$1• ", RegexOptions.Multiline);
            s = Regex.Replace(s, @"^\s*([-*_]\s*){3,}$", "", RegexOptions.Multiline);   // horizontal rules
            s = Regex.Replace(s, @"\*\*+", "*");
            s = Regex.Replace(s, @"\n{3,}", "\n\n");
            return s.Trim();
        }

        // WhatsApp allows ~4096 characters per message; long answers go out in parts, split between paragraphs.
        public static List<string> Split(string text, int max = 3500)
        {
            var parts = new List<string>();
            var rest = text ?? "";
            while (rest.Length > max)
            {
                int cut = rest.LastIndexOf("\n\n", max, StringComparison.Ordinal);
                if (cut < max / 2) cut = rest.LastIndexOf('\n', max);
                if (cut < max / 2) cut = rest.LastIndexOf(' ', max);
                if (cut < max / 2) cut = max;
                parts.Add(rest.Substring(0, cut).Trim());
                rest = rest.Substring(cut).Trim();
            }
            if (rest.Length > 0) parts.Add(rest);
            return parts;
        }
    }

    // ---------- whose Wapilot account a store uses ----------
    // "own": the store owner pasted their own Wapilot token (Stores.WaToken).
    // "platform": Sellybot's single Wapilot account (token in AppSettings); the super admin assigned one of its numbers
    //             (Stores.WaInstance, WaToken NULL) and the owner links the store's phone by scanning that number's QR.
    public static class WaAccount
    {
        public static bool IsPlatform(StoreInfo s) { return s != null && string.IsNullOrEmpty(s.WaToken) && !string.IsNullOrEmpty(s.WaInstance); }

        // Sellybot's own account: the bridge (WaBridge.Token, the default) or the Wapilot token. null = not set up yet.
        public static string PlatformToken(SqlConnection c)
        {
            if (WaBridge.On(c)) return WaBridge.Token(c);
            var box = Billing.Get(c, "WaPlatformToken"); return string.IsNullOrEmpty(box) ? null : Secrets.Unprotect(box);
        }

        public static string PlatformHookKey(SqlConnection c, bool create)
        {
            var k = Billing.Get(c, "WaPlatformHookKey");
            if (string.IsNullOrEmpty(k) && create) { k = WhatsAppBot.NewKey(); Billing.Set(c, "WaPlatformHookKey", k); }
            return k;
        }

        public static string Token(SqlConnection c, StoreInfo s) { return IsPlatform(s) ? PlatformToken(c) : Secrets.Unprotect(s.WaToken); }

        public static string Origin(HttpRequest req)
        {
            string host = Web.Setting("CanonicalHost");
            string origin = string.IsNullOrWhiteSpace(host) ? req.Url.Scheme + "://" + req.Url.Authority : "https://" + host.Trim();
            return origin + req.ApplicationPath.TrimEnd('/');
        }

        // the one webhook URL for every number on the platform account (messages are routed by instance_id)
        public static string PlatformHookUrl(HttpRequest req, SqlConnection c) { return Origin(req) + "/api/wa-webhook.ashx?key=" + PlatformHookKey(c, true); }

        // Wapilot session states (WAHA-style): WORKING = a phone is linked; STOPPED/FAILED = needs a start to show a QR
        public static bool Linked(string upper) { return upper == "WORKING" || upper == "CONNECTED" || upper == "AUTHENTICATED" || upper == "OPEN" || upper == "READY"; }
        public static bool Stopped(string upper) { return upper == "STOPPED" || upper == "FAILED" || upper == "DISCONNECTED" || upper == "CLOSED" || upper == "LOGGED_OUT" || upper == ""; }

        // ---------- WhatsApp: inside every plan ----------
        // Until 2026-12-01 it was a monthly subscription of its own (300 EGP); the user ended that for good (2026-12-17: «مفيش حاجه اسمها جدد
        // بـ 300 ج، الباقات شامله الواتس ... نلغي دي خالص»): nothing sells it alone, no page shows a price for it, and no plan is saved without
        // it. It runs with the store's plan (Billing.WaInPlan), through the free days below, and always for the admin's own store.
        // Stores.WaUntil stays for the extra numbers (WaLines.cs: the employees' numbers on top of a running plan, by the month).
        public const int ServiceDays = 30;
        // what a message says to a store whose WhatsApp isn't on
        public const string Subscribe = "الواتساب جوه كل الباقات: اشترك في باقة من «باقتي».";
        public static bool HasService(StoreInfo s) { return s != null && (s.IsAdmin || (s.WaUntil.HasValue && s.WaUntil.Value > DateTime.UtcNow) || Billing.WaInPlan(s) || InFree(s) || FreeAvail(s)); }
        // Until when it runs: the service's own end, or the end of the plan that includes it, or the free days', whichever is latest (null = never had it)
        public static DateTime? Until(StoreInfo s)
        {
            if (s == null) return null;
            var u = s.WaUntil;
            if (Billing.WaInPlan(s)) { var pe = Billing.WaPlanEnds(s); if (!u.HasValue || pe > u.Value) u = pe; }
            if (s.WaFreeUntil.HasValue && (!u.HasValue || s.WaFreeUntil.Value > u.Value)) u = s.WaFreeUntil;
            return u;
        }

        // ---------- the free WhatsApp days (the user, 2026-11-29: people sign up and never use it) ----------
        // Every store that never had WhatsApp may link a number for free; FreeDays (AppSettings "WaFreeDays", 3 since 2026-12-24) start the moment the
        // first number is linked (StartFree), not at sign-up, so the owner has time to add the store's data first. Once per store, and
        // once per number: a number that had them on another store links with no free days. A day before the end the owner hears of it
        // on WhatsApp (FreeRun); at the end the number is taken off (FreeEnd, since 2026-12-07) and he hears it from Sellybot's number,
        // so linking again needs the service. With a request waiting for the admin it stays linked and the assistant just stops.
        // The admin can add days or end them («🎁 أيام الواتساب ببلاش» in the store's card, SuperAdmin "wa-free").
        // While they run, a store on the free trial whose trial days are over still gets replies on WhatsApp, up to the trial's messages.
        public static int FreeDays(SqlConnection c) { int d; return int.TryParse(Billing.Get(c, "WaFreeDays"), out d) && d >= 0 && d <= 30 ? d : 3; }   // 2 until 2026-12-18, 4 until 2026-12-24
        public static bool InFree(StoreInfo s) { return s != null && s.WaFreeUntil.HasValue && s.WaFreeUntil.Value > DateTime.UtcNow; }
        // may still take them: never had WhatsApp in any way, and no number linked yet
        public static bool FreeAvail(StoreInfo s) { return s != null && !s.IsAdmin && Never(s) && string.IsNullOrEmpty(s.WaNumber); }
        static bool Never(StoreInfo s) { return !s.WaFreeUntil.HasValue && !s.WaUntil.HasValue && !Billing.WaInPlan(s); }

        // A number was just linked as the store's main number: the free days start now (once). Returns the new end, or null.
        public static DateTime? StartFree(SqlConnection c, StoreInfo s, string number)
        {
            if (s == null || s.IsAdmin || !Never(s)) return null;
            string n = WaChat.Digits(number);
            if (string.IsNullOrEmpty(n)) return null;
            int days = FreeDays(c);
            DateTime? end;
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET WaFreeNumber=@n, WaFreeSent=0,
                    WaFreeUntil=CASE WHEN @d > 0 AND NOT EXISTS (SELECT 1 FROM dbo.Stores o WHERE o.WaFreeNumber=@n AND o.Id<>@s) THEN DATEADD(DAY, @d, SYSUTCDATETIME()) ELSE SYSUTCDATETIME() END
                OUTPUT INSERTED.WaFreeUntil WHERE Id=@s AND WaFreeUntil IS NULL AND WaUntil IS NULL", "@n", n, "@d", days, "@s", s.Id))
            {
                var o = cmd.ExecuteScalar();
                if (o == null || o == DBNull.Value) return null;
                end = DateTime.SpecifyKind((DateTime)o, DateTimeKind.Utc);
            }
            s.WaFreeUntil = end; s.WaFreeNumber = n;
            if (end.Value <= DateTime.UtcNow.AddMinutes(1))
            {
                WhatsAppBot.SetStatus(c, s.Id, "⚠️ الرقم ده خد الأيام المجانية للواتساب قبل كده على متجر تاني، فالمساعد مش بيرد عليه. " + Subscribe);
                return null;
            }
            int sid = s.Id; var until = end.Value;
            try { HostingEnvironment.QueueBackgroundWorkItem(ct => FreeHello(sid, until)); } catch (InvalidOperationException) { }
            return end;
        }

        // the owner's WhatsApp, from Sellybot's number: the free days started, and the store's data comes first
        static async Task FreeHello(int storeId, DateTime until)
        {
            try
            {
                using (var c = Db.Open())
                {
                    var s = Db.StoreById(c, storeId); if (s == null) return;
                    string text = "🎁 *واتساب متجرك «" + s.Name + "» اتربط، والمساعد شغال ببلاش لحد " + ShopRent.When(until) + "*\n" +
                        "عشان يرد على زباينك صح، اتأكد إن بيانات متجرك كاملة: المنتجات والأسعار والشحن والاستبدال.\nhttps://sellybot.online/dashboard.html#data\n\n" +
                        "وكمان تقدر تربط صفحة الفيسبوك والإنستجرام، والمساعد يرد عليهم بنفس الطريقة:\nhttps://sellybot.online/dashboard.html#social";
                    StoreEvents.FromWa(c, s.Id, "wa", text, "/m/wa", "sb-wafree-start-" + s.Id);
                    await WaNotify.ToOwner(c, s, text, "sb-wafree-start-" + s.Id);
                }
            }
            catch (Exception ex) { Log.Error(ex); }
        }

        // every few minutes (Jobs.cs, lane "due"): a day before the free days end, and when they end, unless paid for by then
        public static async Task FreeRun(SqlConnection c, CancellationToken ct)
        {
            if (WaNotify.QuietUntil() != null) return;
            var due = new List<Tuple<int, int>>();
            using (var cmd = Db.Cmd(c, @"SELECT TOP 50 Id, CASE WHEN WaFreeUntil > SYSUTCDATETIME() THEN 1 ELSE 2 END FROM dbo.Stores
                WHERE Status='active' AND IsAdmin=0 AND WaFreeUntil IS NOT NULL AND WaNumber IS NOT NULL AND (WaUntil IS NULL OR WaUntil < SYSUTCDATETIME())
                  AND ((WaFreeSent < 1 AND WaFreeUntil > SYSUTCDATETIME() AND WaFreeUntil <= DATEADD(DAY, 1, SYSUTCDATETIME()) AND DATEDIFF(HOUR, SYSUTCDATETIME(), WaFreeUntil) >= 2)
                    OR (WaFreeSent < 2 AND WaFreeUntil <= SYSUTCDATETIME() AND WaFreeUntil > DATEADD(DAY, -2, SYSUTCDATETIME())))"))
            using (var r = cmd.ExecuteReader()) while (r.Read()) due.Add(Tuple.Create((int)r[0], (int)r[1]));
            foreach (var x in due)
            {
                if (ct.IsCancellationRequested) return;
                try
                {
                    using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaFreeSent=@k WHERE Id=@s AND WaFreeSent < @k", "@k", x.Item2, "@s", x.Item1)) if (cmd.ExecuteNonQuery() == 0) continue;
                    var s = Db.StoreById(c, x.Item1); if (s == null || HasPaid(s)) continue;
                    // the end (the user, 2026-12-07: «لما باقة اليومين الواتس تخلص لازم نبعت للتاجر رسالة على الواتس انها خلصت وفك الربط»):
                    // the number leaves the store and our server like the admin's «فك» (WaUnlinks: «📜 سجل الفك», the message from Sellybot's
                    // own number since the store's is going, the app's bell). Not while a request waits for the admin: he paid, and the
                    // assistant comes back on approval with no code to scan again; he hears below that it stopped until then.
                    if (x.Item2 == 2 && !Waiting(c, s.Id) && await FreeEnd(c, s)) continue;
                    string text = x.Item2 == 1
                        ? "⏰ *الواتساب ببلاش لمتجرك «" + s.Name + "» لحد " + ShopRent.When(s.WaFreeUntil.Value) + "*\nبعدها هنفك رقم الواتساب من Sellybot، والمساعد هيوقف يرد على زباينك هناك. الواتساب جوه كل باقات Sellybot: اشترك في باقة من «💎 باقتي» عشان يفضل شغال من غير ما يقف.\nhttps://sellybot.online/dashboard.html#plan"
                        : "🔒 *الأيام المجانية للواتساب في متجرك «" + s.Name + "» خلصت*\nالمساعد وقف يرد على الواتساب، والرقم لسه مربوط وكل حاجة محفوظة. الواتساب جوه كل باقات Sellybot: اشترك في باقة من «💎 باقتي»، ويرجع يرد أول ما نتأكد من الدفع.\nhttps://sellybot.online/dashboard.html#plan";
                    string key = "sb-wafree-" + x.Item2 + "-" + s.Id + "-" + s.WaFreeUntil.Value.ToString("yyyyMMddHH");
                    StoreEvents.FromWa(c, s.Id, "plan", text, "/m/plan", key);
                    await WaNotify.ToOwner(c, s, text, key);
                }
                catch (Exception ex) { Log.Error(ex); }
            }
        }
        static bool HasPaid(StoreInfo s) { return (s.WaUntil.HasValue && s.WaUntil.Value > DateTime.UtcNow) || Billing.WaInPlan(s); }
        // a plan (or WhatsApp) request the admin hasn't decided yet: the transfer is being checked (a top-up doesn't bring WhatsApp)
        static bool Waiting(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.PlanRequests WHERE StoreId=@s AND Status='pending' AND Kind<>'topup'", "@s", storeId)) return (int)cmd.ExecuteScalar() > 0;
        }
        // The free days ended: the main number off the store and off our server, written in «📜 سجل الفك» (no admin = «تلقائي») with the
        // owner's message from Sellybot's number. false = nothing taken off (no number, or the store's own Wapilot account: not ours).
        static async Task<bool> FreeEnd(SqlConnection c, StoreInfo s)
        {
            string inst = s.WaInstance;
            if (string.IsNullOrEmpty(inst)) return false;
            var holders = WaUnlinks.Holders(c, inst).Where(h => h.Store.Id == s.Id && !h.Extra).ToList();   // read before the number leaves
            if (holders.Count == 0) return false;
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaInstance=NULL, WaNumber=NULL, WaStatus=NULL, WaEnabled=0, WaLastAt=NULL WHERE Id=@s AND WaInstance=@i AND WaToken IS NULL",
                "@s", s.Id, "@i", inst)) if (cmd.ExecuteNonQuery() == 0) return false;
            bool deleted = false; var token = PlatformToken(c);
            if (token != null) try { await Wapilot.Release(token, inst); deleted = true; } catch (WaException ex) { deleted = ex.Status == 404; if (!deleted) Log.Error(ex); }
            WaUnlinks.Record(c, holders, inst, deleted, null, true);
            return true;
        }

        // The admin: days more (from the end, or from now when they ended or never started), or 0 = end them now. Returns the new end.
        public static DateTime FreeGrant(SqlConnection c, StoreInfo s, int days)
        {
            days = Math.Max(0, Math.Min(60, days));
            using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET WaFreeSent=0,
                    WaFreeUntil=CASE WHEN @d = 0 THEN SYSUTCDATETIME() ELSE DATEADD(DAY, @d, CASE WHEN WaFreeUntil > SYSUTCDATETIME() THEN WaFreeUntil ELSE SYSUTCDATETIME() END) END,
                    WaStatus=CASE WHEN @d > 0 AND (WaStatus LIKE @lapsed OR WaStatus LIKE @taken) THEN NULL ELSE WaStatus END
                OUTPUT INSERTED.WaFreeUntil WHERE Id=@s", "@d", days, "@lapsed", "%" + ServiceName + " خلصت%", "@taken", "%الأيام المجانية للواتساب قبل كده%", "@s", s.Id))
                s.WaFreeUntil = DateTime.SpecifyKind((DateTime)cmd.ExecuteScalar(), DateTimeKind.Utc);
            return s.WaFreeUntil.Value;
        }

        // A paid period of the service: its own payment row (Subscriptions.Kind 'wa') and the store's new WaUntil. Returns the new end.
        public static DateTime AddService(SqlConnection c, StoreInfo s, int planId, int months, decimal price, decimal paid, string method, string notes, out int subscriptionId)
        {
            var now = DateTime.UtcNow;
            var start = s.WaUntil.HasValue && s.WaUntil.Value > now ? s.WaUntil.Value : now;
            if (s.WaFreeUntil.HasValue && s.WaFreeUntil.Value > start) start = s.WaFreeUntil.Value;   // paid during the free days: the month starts after them
            var end = start.AddDays(ServiceDays * Math.Max(1, months));
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = Db.Cmd(c, @"INSERT INTO dbo.Subscriptions(StoreId, PlanId, PlanName, Months, PriceEgp, DiscountEgp, PaidEgp, PaymentMethod, Notes, StartsAt, EndsAt, Kind)
                                             OUTPUT INSERTED.Id VALUES (@s, @p, @n, @m, @price, @disc, @paid, @method, @notes, @start, @end, 'wa')",
                    "@s", s.Id, "@p", planId > 0 ? (object)planId : DBNull.Value, "@n", ServiceName, "@m", Math.Max(1, months), "@price", price, "@disc", Math.Max(0, price - paid), "@paid", paid,
                    "@method", (object)method ?? DBNull.Value, "@notes", (object)notes ?? DBNull.Value, "@start", start, "@end", end))
                { cmd.Transaction = tx; subscriptionId = (int)cmd.ExecuteScalar(); }
                // the "service ended" warning the bot left goes with it
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaUntil=@end, WaStatus=CASE WHEN WaStatus LIKE @lapsed THEN NULL ELSE WaStatus END WHERE Id=@s",
                    "@end", end, "@lapsed", "%" + ServiceName + " خلصت%", "@s", s.Id)) { cmd.Transaction = tx; cmd.ExecuteNonQuery(); }
                tx.Commit();
            }
            s.WaUntil = end;
            return end;
        }
        public const string ServiceName = "خدمة الواتساب";

        // Days before the end when the dashboard starts warning on every page (with the date and a renew button)
        public const int WarnDays = 2;

        // For the dashboard: is it on, until when, what a month costs, a renewal already asked for, and this month's WhatsApp numbers
        public static Dictionary<string, object> ServiceJson(SqlConnection c, StoreInfo s)
        {
            var now = DateTime.UtcNow;
            int replies = 0, chats = 0; bool pending;
            using (var cmd = Db.Cmd(c, @"SELECT ISNULL(SUM(CASE WHEN FromCustomer=0 AND MsgId IS NULL THEN 1 ELSE 0 END),0), COUNT(DISTINCT CASE WHEN FromCustomer=1 THEN ChatId END)
                FROM dbo.WaMessages WHERE StoreId=@s AND CreatedAt >= @m", "@s", s.Id, "@m", new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc)))
            using (var r = cmd.ExecuteReader()) if (r.Read()) { replies = Convert.ToInt32(r[0]); chats = Convert.ToInt32(r[1]); }
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.PlanRequests WHERE StoreId=@s AND Status='pending' AND WaAddon=1", "@s", s.Id)) pending = (int)cmd.ExecuteScalar() > 0;
            var until = Until(s);
            // more than one number (WaLines.cs): how many it's paid for, each one's price, and what a month of them comes to
            bool inPlan = !s.IsAdmin && Billing.WaInPlan(s), paidOn = s.WaUntil.HasValue && s.WaUntil.Value > now;
            int count = Math.Max(1, s.WaCount), lines = string.IsNullOrEmpty(s.WaInstance) ? 0 : 1 + WaLines.Extra(c, s.Id);
            decimal unit = WaLines.UnitPrice(c, count + (inPlan ? 1 : 0));
            // on only through the free days (running, or still to start with the first number); "freeEnded": they were the last thing it had
            bool free = !s.IsAdmin && !paidOn && !inPlan && (InFree(s) || FreeAvail(s));
            int freeDays = FreeDays(c);
            return new Dictionary<string, object> {
                { "free", free }, { "freeAvail", !s.IsAdmin && FreeAvail(s) }, { "inFree", free && InFree(s) }, { "freeDays", freeDays },
                { "freeUntil", s.WaFreeUntil.HasValue ? s.WaFreeUntil.Value.ToString("o") : "" },
                { "freeEnded", !s.IsAdmin && !paidOn && !inPlan && s.WaFreeUntil.HasValue && !InFree(s) && !(s.WaUntil.HasValue && s.WaUntil.Value > s.WaFreeUntil.Value) },
                { "hoursLeft", free && InFree(s) ? (int)Math.Ceiling((s.WaFreeUntil.Value - now).TotalHours) : 0 },
                { "count", count }, { "unit", unit }, { "monthly", count * unit }, { "multi", WaLines.MultiPrice(c) }, { "lines", lines },
                { "allowed", WaLines.Allowed(s) }, { "paidOn", paidOn }, { "paidUntil", s.WaUntil.HasValue ? s.WaUntil.Value.ToString("o") : "" },
                { "on", HasService(s) }, { "until", until.HasValue ? until.Value.ToString("o") : "" }, { "always", s.IsAdmin },
                { "daysLeft", until.HasValue ? Math.Max(0, (int)Math.Ceiling((until.Value - now).TotalDays)) : 0 }, { "warnDays", WarnDays },
                // on through a plan that includes it: it renews with the plan (no separate renewal, no reminder of its own)
                { "inPlan", !s.IsAdmin && Billing.WaInPlan(s) }, { "planName", (Billing.WaFromNext(s) ? s.NextPlanName : s.PlanName) ?? "" },
                { "price", WaLines.MultiPrice(c) }, { "days", free ? Math.Max(1, freeDays) : ServiceDays }, { "planRunning", s.PlanId.HasValue && !Billing.Expired(s) },
                { "alone", false },   // for pages and apps from before: WhatsApp comes with any plan, nothing to buy on its own
                { "connected", !string.IsNullOrEmpty(s.WaInstance) }, { "pending", pending }, { "number", s.WaNumber ?? "" },   // the linked phone, filled in on a renewal
                // a number whose phone removed the linked device: a banner on every dashboard page until it's scanned again (WaBridge)
                { "relink", WaBridge.NeedsQr(s.WaStatus) || RelinkLines(c, s.Id) > 0 },
                // this calendar month on WhatsApp: the assistant's replies, and the customers who wrote
                { "replies", replies }, { "chats", chats } };
        }

        static int RelinkLines(SqlConnection c, int storeId)
        {
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.WaLines WHERE StoreId=@s AND Status=@t", "@s", storeId, "@t", WaBridge.LostText)) return (int)cmd.ExecuteScalar();
        }

        // "paid" (default): a store with the WhatsApp service takes a free number by itself; "off": the admin assigns every number.
        // ("all" from before the service existed counts as "paid": no store gets WhatsApp without the service now.)
        public static string AutoAssign(SqlConnection c) { var v = (Billing.Get(c, "WaAutoAssign") ?? "paid").Trim().ToLowerInvariant(); return v == "off" ? v : "paid"; }

        // numbers the admin keeps out of the pool (e.g. Sellybot's own support number), comma separated
        public static HashSet<string> Reserved(SqlConnection c)
        {
            return new HashSet<string>((Billing.Get(c, "WaReserved") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()), StringComparer.OrdinalIgnoreCase);
        }

        // null = the owner may take a number now; otherwise why not (shown in the dashboard)
        public static string CanAutoAssign(SqlConnection c, StoreInfo s)
        {
            if (PlatformToken(c) == null) return "ربط الواتساب بالـ QR مش متاح لسه.";
            if (!HasService(s)) return Subscribe;
            return null;
        }

        // "May this store use WhatsApp now?" = the WhatsApp service is on. The name and the (always null) offer are from when
        // some plans included WhatsApp; order confirmations, delivery messages and chat-order codes still call it this way.
        public static bool PlanAllows(SqlConnection c, StoreInfo s, out PlanInfo offer) { offer = null; return HasService(s); }

        // Takes the first free number of the platform account for the store. null = none free.
        public static async Task<string> AssignFree(SqlConnection c, int storeId)
        {
            var token = PlatformToken(c);
            if (token == null) return null;
            // our own server: a new number made for this store, nothing to pick from (and nobody to wait for)
            if (WaBridge.Is(token))
            {
                var made = await Wapilot.Create(token, "store " + storeId + " main");
                int got;
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET WaInstance=@i, WaToken=NULL, WaHookKey=NULL, WaNumber=NULL, WaStatus=NULL, WaEnabled=1, WaLastAt=NULL, WaPickedAt=SYSUTCDATETIME()
                    WHERE Id=@s AND WaInstance IS NULL", "@i", made.Id, "@s", storeId)) got = cmd.ExecuteNonQuery();
                if (got == 0) { try { await WaBridge.Delete(token, made.Id); } catch (WaException) { } return null; }   // a second press a moment ago took one
                return made.Id;
            }
            if (AutoAssign(c) == "off") return null;
            var all = await Wapilot.Instances(token);
            var taken = WaLines.Taken(c);   // stores' main numbers and their extra ones (WaLines.cs)
            var reserved = Reserved(c);
            foreach (var i in all.Where(x => !taken.Contains(x.Id) && !reserved.Contains(x.Id) && !Linked((x.Status ?? "").ToUpperInvariant())))
            {
                int n;
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET WaInstance=@i, WaToken=NULL, WaHookKey=NULL, WaNumber=NULL, WaStatus=NULL, WaEnabled=1, WaLastAt=NULL
                    WHERE Id=@s AND WaInstance IS NULL AND NOT EXISTS (SELECT 1 FROM dbo.Stores WITH (UPDLOCK, HOLDLOCK) WHERE WaInstance=@i)
                    AND NOT EXISTS (SELECT 1 FROM dbo.WaLines WITH (UPDLOCK, HOLDLOCK) WHERE Instance=@i)", "@i", i.Id, "@s", storeId))
                    n = cmd.ExecuteNonQuery();
                if (n == 0) continue;   // someone else took it a moment ago
                if (Stopped((i.Status ?? "").ToUpperInvariant())) try { await Wapilot.Start(token, i.Id); } catch (WaException ex) { Log.Error(ex); }
                return i.Id;
            }
            return null;
        }

        // no free number: one support ticket per store so the admin creates a number in Wapilot and assigns it
        public const string AskSubject = "طلب ربط واتساب المتجر";
        public static void AskAdmin(SqlConnection c, StoreInfo s)
        {
            using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.Tickets WHERE StoreId=@s AND Subject=@sub AND Status<>'closed')
BEGIN
  DECLARE @t INT;
  INSERT INTO dbo.Tickets(StoreId, Subject, Category) VALUES (@s, @sub, 'technical'); SET @t = SCOPE_IDENTITY();
  INSERT INTO dbo.TicketMessages(TicketId, FromAdmin, Body) VALUES (@t, 0, @b);
END", "@s", s.Id, "@sub", AskSubject, "@b", "(رسالة تلقائية) عايز أربط واتساب المتجر، ومفيش رقم ربط فاضي دلوقتي."))
                cmd.ExecuteNonQuery();
        }

        // the store's number needs a subscription on Sellybot's provider account (the QR can't be fetched): one support ticket per store
        // while it's open, so the admin pays for that number. The QR polls every few seconds, hence "if not exists".
        public const string SubSubject = "رقم ربط الواتساب محتاج اشتراك";
        public static void TellAdmin(SqlConnection c, StoreInfo s, string subject, string body)
        {
            try
            {
                using (var cmd = Db.Cmd(c, @"IF NOT EXISTS (SELECT 1 FROM dbo.Tickets WHERE StoreId=@s AND Subject=@sub AND Status<>'closed')
BEGIN
  DECLARE @t INT;
  INSERT INTO dbo.Tickets(StoreId, Subject, Category) VALUES (@s, @sub, 'technical'); SET @t = SCOPE_IDENTITY();
  INSERT INTO dbo.TicketMessages(TicketId, FromAdmin, Body) VALUES (@t, 0, @b);
END", "@s", s.Id, "@sub", subject, "@b", body))
                    cmd.ExecuteNonQuery();
            }
            catch (Exception ex) { Log.Error(ex); }   // never break the QR over this
        }

        public static StoreInfo StoreForInstance(SqlConnection c, string instance)
        {
            if (string.IsNullOrEmpty(instance)) return null;
            int id = 0;
            using (var cmd = Db.Cmd(c, "SELECT TOP 1 Id FROM dbo.Stores WHERE WaInstance=@i AND WaToken IS NULL", "@i", instance))
            { var v = cmd.ExecuteScalar(); if (v != null && v != DBNull.Value) id = (int)v; }
            return id == 0 ? null : Db.StoreById(c, id);
        }
    }

    // ---------- tolerant JSON reading (Wapilot's webhook body is only loosely documented) ----------
    static class WaJson
    {
        public static string S(JsonElement e, params string[] names)
        {
            if (e.ValueKind != JsonValueKind.Object) return null;
            foreach (var n in names)
            {
                JsonElement v;
                if (!e.TryGetProperty(n, out v)) continue;
                if (v.ValueKind == JsonValueKind.String) { var s = v.GetString(); if (!string.IsNullOrEmpty(s)) return s; }
                else if (v.ValueKind == JsonValueKind.Number) return v.GetRawText();
                else if (v.ValueKind == JsonValueKind.Object) { var s = S(v, "_serialized", "id", "body", "text"); if (!string.IsNullOrEmpty(s)) return s; }
            }
            return null;
        }
        public static bool? B(JsonElement e, params string[] names)
        {
            if (e.ValueKind != JsonValueKind.Object) return null;
            foreach (var n in names)
            {
                JsonElement v;
                if (!e.TryGetProperty(n, out v)) continue;
                if (v.ValueKind == JsonValueKind.True) return true;
                if (v.ValueKind == JsonValueKind.False) return false;
                if (v.ValueKind == JsonValueKind.Number) return v.GetRawText() != "0";
                if (v.ValueKind == JsonValueKind.String) { var s = v.GetString().ToLowerInvariant(); if (s == "true" || s == "1") return true; if (s == "false" || s == "0") return false; }
            }
            return null;
        }
        public static JsonElement? O(JsonElement e, params string[] names)
        {
            if (e.ValueKind != JsonValueKind.Object) return null;
            foreach (var n in names) { JsonElement v; if (e.TryGetProperty(n, out v) && v.ValueKind == JsonValueKind.Object) return v; }
            return null;
        }
        // "message{chat_id,text,id}" with values masked: logged when a webhook can't be understood
        public static string Shape(JsonElement e, int depth = 0)
        {
            if (e.ValueKind != JsonValueKind.Object || depth > 2) return e.ValueKind.ToString().ToLowerInvariant();
            return "{" + string.Join(",", e.EnumerateObject().Take(25).Select(p => p.Name + (p.Value.ValueKind == JsonValueKind.Object ? Shape(p.Value, depth + 1) : ""))) + "}";
        }
    }

    // ---------- chat ids ----------
    public static class WaChat
    {
        // "+20 100 123 4567", "201001234567@c.us" -> "201001234567"
        public static string Digits(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var m = Regex.Match(id.Trim(), @"^\+?(\d{6,20})(@c\.us|@s\.whatsapp\.net)?$");
            return m.Success ? m.Groups[1].Value : null;
        }
        // one key per customer: plain digits for phone numbers, the raw id otherwise (e.g. "...@lid")
        public static string Key(string id) { return Digits(id) ?? (id ?? "").Trim().ToLowerInvariant(); }
        public static bool Ignored(string id)
        {
            id = (id ?? "").ToLowerInvariant();
            return id.Length == 0 || id.EndsWith("@g.us") || id.Contains("broadcast") || id.EndsWith("@newsletter");
        }
        // the number typed by the owner (01001234567 / 1001234567 / +201001234567 / 201001234567) -> international digits
        public static string Phone(string input)
        {
            var d = Regex.Replace(ShopifyAdmin.ToLatinDigits(input ?? ""), @"\D", "");
            if (d.StartsWith("00")) d = d.Substring(2);
            if (d.Length == 11 && d.StartsWith("01")) d = "2" + d;   // Egyptian mobile without the country code
            else if (d.Length == 10 && Regex.IsMatch(d, "^1[0125]")) d = "20" + d;   // ... and without its 0 too (Excel drops it); no country's number starts like that
            return d.Length >= 8 && d.Length <= 15 ? d : null;
        }
    }

    // ---------- the bot ----------
    public static class WhatsAppBot
    {
        static readonly TimeSpan Debounce = TimeSpan.FromSeconds(4);

        public class Incoming { public string Event, Instance, Chat, Text, Id, Type, MediaUrl, Mime, FileName, Name; public bool FromMe, HasMedia; }

        public static Incoming Parse(JsonElement root)
        {
            var x = new Incoming { Event = (WaJson.S(root, "event", "type") ?? "").ToLowerInvariant(), Instance = WaJson.S(root, "instance_id", "instance", "session") };
            var msg = WaJson.O(root, "message", "payload", "data") ?? root;
            var inner = WaJson.O(msg, "message");   // some senders nest it once more
            if (inner.HasValue && WaJson.S(msg, "chat_id", "from", "chatId") == null) msg = inner.Value;
            x.FromMe = WaJson.B(msg, "from_me", "fromMe", "is_from_me") ?? WaJson.B(root, "from_me", "fromMe") ?? false;
            x.Chat = x.FromMe ? WaJson.S(msg, "chat_id", "chatId", "to", "remoteJid") : WaJson.S(msg, "chat_id", "chatId", "from", "remoteJid", "sender");
            x.Name = x.FromMe ? null : WaJson.S(msg, "push_name", "pushName", "notify_name", "notifyName", "sender_name");   // the name their own WhatsApp shows
            x.Text = WaJson.S(msg, "text", "body", "caption", "content");
            x.Id = WaJson.S(msg, "id", "message_id", "messageId");
            string type = (WaJson.S(msg, "type", "message_type") ?? "").ToLowerInvariant();
            x.Type = type;
            // a picture / voice note / file: payload.media { url, mimetype } (Wapilot's v2 contract), or flat fields from other senders
            var media = WaJson.O(msg, "media");
            if (media.HasValue) { x.MediaUrl = WaJson.S(media.Value, "url", "link"); x.Mime = WaJson.S(media.Value, "mimetype", "mime_type", "mimeType"); x.FileName = WaJson.S(media.Value, "file_name", "filename", "fileName"); }
            x.FileName = x.FileName ?? WaJson.S(msg, "file_name", "filename", "fileName");
            x.MediaUrl = x.MediaUrl ?? WaJson.S(msg, "media_url", "mediaUrl");
            x.Mime = x.Mime ?? WaJson.S(msg, "mimetype", "mime_type");
            x.HasMedia = (WaJson.B(msg, "hasMedia", "has_media") ?? false) || !string.IsNullOrEmpty(x.MediaUrl) || new[] { "image", "video", "audio", "ptt", "voice", "document", "sticker" }.Contains(type);
            return x;
        }

        // Returns false when the body isn't a message we understand (logged by the caller).
        // line: which of the store's WhatsApp numbers it came to (0 = the main one; WaLines.cs). The reply goes out from the same one.
        public static bool Handle(SqlConnection c, StoreInfo s, Incoming m, int line = 0)
        {
            if (m.Event.Length > 0 && !m.Event.StartsWith("message")) return true;   // other events (acks, status…): nothing to do
            if (string.IsNullOrEmpty(m.Chat)) { WaTrace.Add(c, s.Id, line, null, m.Type, m.Text, "no_chat", "رسالة من غير رقم مرسل"); return false; }
            if (WaChat.Ignored(m.Chat)) return true;                                    // groups, status updates, channels
            if (line == 0 && !string.IsNullOrEmpty(m.Instance) && !string.Equals(m.Instance, s.WaInstance, StringComparison.OrdinalIgnoreCase))
            { if (!m.FromMe) WaTrace.Add(c, s.Id, line, m.Chat, m.Type, m.Text, "other_number", "وصلت على رقم مش مربوط بالمتجر ده دلوقتي: " + m.Instance); return true; }
            string key = WaChat.Key(m.Chat);
            if (WaLines.IsOwn(c, s, key))     // our own numbers: a team alert from one of them to another, never a customer
            {
                // …except «1» / «2» on an order made with one of them (the owner trying it): from the phone's own chat, or from the other number
                if (line == 0 && (m.FromMe ? key == s.WaNumber : key != s.WaNumber) && s.Status == "active" && ConfirmAnswers.Self(c, s, key, m.Text))
                    WaTrace.Add(c, s.Id, line, key, m.Type, m.Text, "confirm", "رد على رسالة تأكيد أوردر من رقم المتجر نفسه");
                return true;
            }
            if (m.FromMe && line == 0 && s.Status == "active" && WaChat.Digits(key) == null) ConfirmAnswers.SelfHidden(s, m.Chat, m.Text);   // the own chat may come as "…@lid"
            if (s.Slug != SiteBot.Slug && SiteBot.IsOurs(c, key))     // Sellybot itself writing to the store (plan, alerts): never a customer
            { if (!m.FromMe) WaTrace.Add(c, s.Id, line, key, m.Type, m.Text, "sellybot", "رسالة من رقم Sellybot نفسه: المساعد مابيردش عليها"); return true; }
            string text = (m.Text ?? "").Trim();
            // a merchant pasting his data on Sellybot's own number can be long (store 273, 2026-12-22: 2000 cut his rules off); a store's customer: 2000
            int most = s.Slug == SiteBot.Slug ? MaxPaste : 2000;
            if (text.Length > most) text = text.Substring(0, most);
            // «⏸️ إيقاف مؤقت» (Pause.cs): a stopped account answers nothing (no voice «معلش»، no «اكتبلي سؤالك»، no order-confirm answer, no opt-out reply);
            // the customer's words are kept for «محادثاتي» and nothing is queued
            if (!m.FromMe && s.Status != "active")
            {
                if (text.Length > 0 && !(!string.IsNullOrEmpty(s.OwnerPhone) && key == s.OwnerPhone)) Save(c, s.Id, key, true, text, m.Id, null, line, who: m.Name);
                WaTrace.Add(c, s.Id, line, key, m.Type, text, "store_off", "الحساب واقف مؤقتًا، فالمساعد مابيردش");
                return true;
            }
            if (ShopWaAdd.Intercept(c, s, key, m, text)) { WaTrace.Add(c, s.Id, line, key, m.Type, text, "shop_add"); return true; }   // SellyStore: the owner adding a product, never a customer

            if (m.FromMe)
            {
                // the owner's report / an alert to their own number, echoed back: not a reply to a customer
                if (!string.IsNullOrEmpty(s.OwnerPhone) && key == s.OwnerPhone) return true;
                // our own reply echoed back (message.any) -> ignore; anything else is the owner answering by hand -> the bot steps aside for a while
                if (text.Length > 0 && IsOurs(c, s.Id, key, text, line)) return true;
                if (text.Length == 0 && m.HasMedia && Inbox.SentPicture(c, s.Id, Inbox.WaChan(line), key)) return true;   // a picture sent from SellyChat
                // the WhatsApp Business app's own greeting / away message on the owner's phone: kept for «محادثاتي», but it's no one answering
                // by hand, so the assistant still answers (AutoReply)
                if (text.Length > 0 && AutoReply(c, s.Id, key, line, text))
                {
                    Save(c, s.Id, key, false, text, AutoPrefix + (m.Id ?? Guid.NewGuid().ToString("N")), null, line);
                    WaTrace.Add(c, s.Id, line, key, m.Type, text, "owner_auto", "رسالة تلقائية من تطبيق واتساب على موبايل صاحب الرقم (رسالة الترحيب أو الغياب)، فالمساعد بيرد عادي");
                    return true;
                }
                Save(c, s.Id, key, false, text.Length > 0 ? text : "[ملف/صورة من المتجر]", "owner:" + (m.Id ?? Guid.NewGuid().ToString("N")), null, line);
                WaTrace.Add(c, s.Id, line, key, m.Type, text, "owner", "صاحب الرقم رد بنفسه، فالمساعد بيسيب المحادثة دي " + QuietTime.Words(s.QuietMin));
                return true;
            }

            // Sellybot's own number: a merchant's file goes into their account at once (OwnerFiles.cs), never «اكتبلي سؤالك»
            if (OwnerFiles.Intercept(c, s, key, m, text, line)) { WaTrace.Add(c, s.Id, line, key, m.Type, "[ملف] " + (m.FileName ?? ""), "owner_file", "ملف من تاجر: بيتضاف لحسابه"); return true; }

            // a picture the assistant can look at (WaImages): kept with the message, fetched when it answers
            bool image = m.HasMedia && !string.IsNullOrEmpty(m.MediaUrl) && WaImages.IsImage(m.Type, m.Mime) && WaImages.SafeUrl(m.MediaUrl)
                         && s.WaEnabled && WaAccount.HasService(s) && PlanGate.Allows(c, s, WaImages.Feature);

            // a voice note (Voice.cs): kept at once («محادثاتي» plays it), heard in the background, then answered like any message
            if (text.Length == 0 && m.HasMedia && Voice.IsAudio(m.Type, m.Mime) && !string.IsNullOrEmpty(m.MediaUrl) && WaImages.SafeUrl(m.MediaUrl))
            {
                long? vrow = Save(c, s.Id, key, true, Voice.Placeholder, m.Id, Voice.Prefix + m.MediaUrl, line, who: m.Name);
                if (vrow == null) return true;                                               // duplicate delivery
                Offers.Seen(c, s.Id, key);
                if (!s.WaEnabled || !WaAccount.HasService(s)) { WaTrace.Add(c, s.Id, line, key, m.Type, "[فويس]", "bot_off", !s.WaEnabled ? "المساعد مقفول على الواتساب في المتجر ده" : "خدمة الواتساب مش شغالة"); return true; }   // the bot is off: kept for the owner only
                WaTrace.Add(c, s.Id, line, key, m.Type, "[فويس]", "voice", Voice.Ready() ? "بيتسمع وبعدين المساعد يرد" : "سماع الفويس مش شغال على السيرفر دلوقتي");
                if (Voice.Ready() && Web.Allow("wa-voice:" + s.Id + ":" + key, 20, TimeSpan.FromHours(1)))
                {
                    long vid = vrow.Value; int vs = s.Id; string vchat = m.Chat, vurl = m.MediaUrl, vtoken = WaAccount.Token(c, s), vfrom = WaLines.InstanceOf(c, s, line);
                    bool works = WaLines.Works(c, s, line);
                    HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                    {
                        try
                        {
                            var heard = await Voice.HearRow(vs, Inbox.WaChan(line), key, vid, vurl, vtoken);
                            if (heard == Voice.Outcome.Words) { await Reply(vs, key, vchat, vid, line, ct); return; }
                            if (BotStop.On(vs)) return;
                            if (vtoken != null && vfrom != null && works && Web.Allow("wa-media:" + vs + ":" + key, 1, TimeSpan.FromHours(1)))
                                await Wapilot.Send(vtoken, vfrom, vchat, Voice.Sorry(heard), "sb-voice-" + vid);
                        }
                        catch (Exception ex) { Log.Error(ex); }
                    });
                    return true;
                }
                // no Whisper on our server right now: the old «اكتبلي سؤالك» below
            }

            if (text.Length == 0 && !image)
            {
                if (!m.HasMedia) return true;   // reactions, receipts…
                // a sticker, a video, a file, a picture we can't read: kept too (2026-11-30: they never reached «محادثاتي» before), then «اكتبلي سؤالك»
                string label = WaImages.Label(m.Type, m.Mime);
                if (Save(c, s.Id, key, true, label, m.Id, null, line, who: m.Name) == null) return true;   // duplicate delivery
                string why = WaImages.IsImage(m.Type, m.Mime)
                    ? (string.IsNullOrEmpty(m.MediaUrl) ? "وصلت من غير لينك الصورة، فالمساعد ماقدرش يشوفها" : !WaImages.SafeUrl(m.MediaUrl) ? "لينك الصورة مش آمن، فماتفتحش"
                       : !PlanGate.Allows(c, s, WaImages.Feature) ? "الباقة مافيهاش فهم الصور" : "المساعد مقفول أو الخدمة مش شغالة")
                    : m.Type == "sticker" ? "ملصق وصل من غير صورته، فالمساعد ماقدرش يشوفه"
                    : "مش صورة ولا فويس (" + (m.Type ?? "") + (string.IsNullOrEmpty(m.Mime) ? "" : ", " + m.Mime) + ")";
                if (!s.WaEnabled || !WaAccount.HasService(s)) { WaTrace.Add(c, s.Id, line, key, m.Type, label, "bot_off", why + "، والمساعد مقفول أو خدمة الواتساب مش شغالة"); return true; }
                if (BotStop.On(s)) { WaTrace.Add(c, s.Id, line, key, m.Type, label, "bot_stop", why + "، وصاحب المتجر موقّف ردود المساعد"); return true; }
                if (OwnerPaused(c, s.Id, key, line)) { WaTrace.Add(c, s.Id, line, key, m.Type, label, "owner_paused", PausedWhy(s.QuietMin)); return true; }
                if (!Web.Allow("wa-media:" + s.Id + ":" + key, 1, TimeSpan.FromHours(1))) { WaTrace.Add(c, s.Id, line, key, m.Type, label, "media_quiet", why + "، ورسالة «اكتبلي سؤالك» اتبعتت للزبون ده من أقل من ساعة"); return true; }
                var token = WaAccount.Token(c, s);
                string say = WaImages.MediaReply(m.Type, m.Mime), from = WaLines.InstanceOf(c, s, line);
                if (token == null || from == null || !WaLines.Works(c, s, line)) { WaTrace.Add(c, s.Id, line, key, m.Type, label, "no_line", why + "، والرقم مش جاهز يبعت"); return true; }
                WaTrace.Add(c, s.Id, line, key, m.Type, label, "media", why + "، فاتبعتله «" + say + "»");
                int msid = s.Id; string mchat = m.Chat, mkey = key;
                HostingEnvironment.QueueBackgroundWorkItem(async ct =>
                {
                    try { await Wapilot.Send(token, from, mchat, say, "sb-media-" + (m.Id ?? Guid.NewGuid().ToString("N"))); }
                    catch (Exception ex) { Log.Error(ex); WaTrace.Add(msid, line, mkey, "send_failed", ex.Message); }
                });
                return true;
            }

            // the answer to the WhatsApp sign-up's «اكتب باسورد» (WaSignup.cs) is kept as «🔒 …» only: chat, SellyChat, the bell, the assistant
            bool secret = text.Length > 0 && WaSignup.WantsPassword(c, s, key);
            // a file waits for «1» / «2» here (OwnerFiles.cs): «1» again for the next file within the minute is an answer, not the same delivery twice;
            // so is the store's name sent again at the sign-up (WaSignup.WantsName)
            long? row = Save(c, s.Id, key, true, secret ? WaSignup.Hidden : text.Length > 0 ? text : WaImages.Placeholder, m.Id, image ? m.MediaUrl : null, line, !secret && !OwnerFiles.Waits(c, s, key) && !WaSignup.WantsName(c, s, key), m.Name);
            if (row == null) return true;                                                // duplicate delivery
            Carriers.Answered(c, s, key, m.Chat, text);                                  // the answer to «إنقاذ الأوردر»: the owner hears of it
            Offers.Seen(c, s.Id, key);                                                   // «ابعت عرض»: everyone who wrote to the store's number
            if (!secret && s.Slug == SiteBot.Slug) AdVisits.Seen(c, key, text);          // «… كود SB-48213» from the ads' page for services
            string shown = secret ? WaSignup.Hidden : text.Length > 0 ? text : WaImages.Placeholder;
            if (ConfirmAnswers.Intercept(c, s, key, m.Chat, text, row.Value)) { WaTrace.Add(c, s.Id, line, key, m.Type, shown, "confirm", "رد على رسالة تأكيد أوردر"); return true; } // "1"/"2" answering an order confirmation: Shopify, EasyOrders or the store's own page (works with the bot off too)
            if (Shops.Ready && ShopRevs.Intercept(c, s, key, m.Chat, text)) { WaTrace.Add(c, s.Id, line, key, m.Type, shown, "review", "رد على أسئلة التقييم بعد الاستلام"); return true; }   // «5 حلو جدًا» after «التقييم من 1 لـ 5» (ShopRevs.cs)
            if (WaSignup.Intercept(c, s, key, m.Chat, text, line)) { WaTrace.Add(c, s.Id, line, key, m.Type, shown, "signup", "رد على أسئلة إنشاء الحساب"); return true; }   // Sellybot's own number: a new account here (WaSignup.cs)
            if (WaFilesLink.Intercept(c, s, key, m.Chat, text, line)) return true;   // «📲 ابعت ملفاتك على الواتساب»: the account's code from the dashboard, or who he is first (WaFilesLink.cs)
            if (WaVerify.Intercept(c, s, key, m.Chat, text, line)) { WaTrace.Add(c, s.Id, line, key, m.Type, shown, "sb_verify", "رد على ربط رقم تاني بكود"); return true; }   // Sellybot's own number: a second number for an account, proved by a code (WaVerify.cs)
            if (WaRate.Intercept(c, s, key, m.Chat, text, line)) { WaTrace.Add(c, s.Id, line, key, m.Type, shown, "sb_rate", "رد على أسئلة تقييم Sellybot"); return true; }
            if (OwnerFiles.Choice(c, s, key, m.Chat, text, line, m.Id)) { WaTrace.Add(c, s.Id, line, key, m.Type, shown, "owner_file", "رد على سؤال الملف: «متجري» ولا «علّم مساعدك» بس"); return true; }   // Sellybot's own number: «1» / «2» for the file he sent (OwnerFiles.cs)   // Sellybot's own number: a merchant rating Sellybot (WaRate.cs)
            if (TrialCalls.Intercept(c, s, key, m.Chat, text, line, row.Value)) return true;   // Sellybot's own number: a merchant's «ظبطهولي» → «حد من فريقنا هيكلمك» + the admin's list (TrialCalls.cs)
            if (TrialCalls.Choice(c, s, key, m.Chat, text, line)) return true;   // Sellybot's own number: «1» / «2» to «عايزنا نظبطلك إيه؟» → what to put in the file + a ready prompt (TrialCalls.cs)
            if (WaOptOut.Intercept(c, s, key, m.Chat, text)) { WaTrace.Add(c, s.Id, line, key, m.Type, shown, "optout", "الزبون طلب يوقف الرسايل"); return true; }                  // «وقف» after an abandoned-cart / back-in-stock message
            if (ShopifyApp.AdminLinks(c, s, key, m.Chat, text, line, row.Value)) return true;   // Sellybot's own number: the admin sent Shopify install links → each to its store's owner, one answer, سيلّي quiet (ShopifyApp.cs)
            if (!s.WaEnabled) { WaTrace.Add(c, s.Id, line, key, m.Type, shown, "bot_off", "المساعد مقفول على الواتساب في المتجر ده"); return true; }   // the bot is switched off (the message is still kept as context)
            WaTrace.Add(c, s.Id, line, key, m.Type, shown, "in", image ? "صورة، المساعد هيشوفها" : null);
            long rowId = row.Value; int storeId = s.Id; string chat = m.Chat;
            HostingEnvironment.QueueBackgroundWorkItem(ct => Reply(storeId, key, chat, rowId, line, ct));
            return true;
        }

        // null = already have it (same message id, or the same text from the same customer in the last minute)
        // media = a picture's URL (WaImages): two pictures in a row aren't duplicates even though their text is the same
        // line = the store's number it came to / went out from (0 = the main one, WaLines.cs)
        // same = false: never «the same text again» (every hidden password is saved as the same «🔒 …», WaSignup.cs)
        // who = the name the customer's own WhatsApp shows (Incoming.Name): kept on the chat («محادثاتي», «❓ أسئلة المساعد ماعرفش يرد عليها»)
        public const int MaxPaste = 20000;   // WaMessages.Body is NVARCHAR(MAX) since 2026-12-22 (it was 4000)
        public static long? Save(SqlConnection c, int storeId, string chatKey, bool fromCustomer, string body, string msgId, string media = null, int line = 0, bool same = true, string who = null)
        {
            string sql = @"
IF @fc = 1 AND @md IS NULL AND " + (same ? "1=1" : "1=0") + @" AND EXISTS (SELECT 1 FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@c AND FromCustomer=1 AND Body=@b AND Line=@l AND CreatedAt > DATEADD(SECOND,-60,SYSUTCDATETIME()))
  SELECT CAST(NULL AS BIGINT);
ELSE
  INSERT INTO dbo.WaMessages(StoreId, ChatId, FromCustomer, Body, MsgId, Media, Line) OUTPUT INSERTED.Id VALUES(@s, @c, @fc, @b, @m, @md, @l);";
            try
            {
                using (var cmd = Db.Cmd(c, sql, "@s", storeId, "@c", chatKey.Length > 100 ? chatKey.Substring(0, 100) : chatKey, "@fc", fromCustomer,
                    "@b", body.Length > MaxPaste ? body.Substring(0, MaxPaste) : body, "@m", msgId == null ? null : (msgId.Length > 150 ? msgId.Substring(0, 150) : msgId),
                    "@md", media == null ? (object)DBNull.Value : (media.Length > 800 ? media.Substring(0, 800) : media), "@l", line))
                {
                    var v = cmd.ExecuteScalar();
                    if (v == null || v == DBNull.Value) return null;
                    Inbox.Touch(c, storeId, Inbox.WaChan(line), chatKey, fromCustomer, body, msgId, who);   // SellyChat's list of chats
                    return Convert.ToInt64(v);
                }
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627) { return null; }
        }

        // «رسالة الترحيب» / «رسالة الغياب» of the WhatsApp Business app on the owner's phone (2026-12-22, store 273: its «انا مستر أحمد … سيب رقمك»
        // went out a second after every new customer, counted as the owner answering by hand, and the assistant never answered any of them).
        // No one types that fast: a phone message within AutoSecs of the customer's, when it's the chat's first answer in 14 days (the greeting)
        // or the same words were already found automatic in another chat (the away message); or such words found automatic in 2 other chats,
        // within AutoSecs of any customer's message (a hidden-number chat: the customer comes as …@lid, the phone's message under the real number).
        // The owner pasting the same price to many customers quickly stays his own answer: only words first seen as a greeting count.
        // Saved as "auto:…": no quiet time, no «اتردّ عليه» in «محادثاتي» / «زباين محتاجينك», not an answer to learn from, and not in what Claude reads.
        public const string AutoPrefix = "auto:";
        const int AutoSecs = 8;
        internal static bool AutoReply(SqlConnection c, int storeId, string chatKey, int line, string text)
        {
            using (var cmd = Db.Cmd(c, @"
DECLARE @now DATETIME2 = SYSUTCDATETIME();
DECLARE @here BIT = CASE WHEN EXISTS(SELECT 1 FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@c AND Line=@l AND FromCustomer=1 AND CreatedAt > DATEADD(SECOND,-@n,@now)) THEN 1 ELSE 0 END;
DECLARE @any BIT = CASE WHEN EXISTS(SELECT 1 FROM dbo.WaMessages WHERE StoreId=@s AND Line=@l AND FromCustomer=1 AND CreatedAt > DATEADD(SECOND,-@n,@now)) THEN 1 ELSE 0 END;
IF @any = 0 BEGIN SELECT 0; RETURN; END
DECLARE @first BIT = CASE WHEN EXISTS(SELECT 1 FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@c AND Line=@l AND FromCustomer=0 AND CreatedAt > DATEADD(DAY,-14,@now)) THEN 0 ELSE 1 END;
DECLARE @same INT = (SELECT COUNT(DISTINCT ChatId) FROM dbo.WaMessages WHERE StoreId=@s AND Line=@l AND ChatId<>@c AND FromCustomer=0
    AND MsgId LIKE 'auto:%' AND CreatedAt > DATEADD(DAY,-30,@now) AND Body=@t);
SELECT CASE WHEN (@here = 1 AND (@first = 1 OR @same >= 1)) OR @same >= 2 THEN 1 ELSE 0 END;",
                "@s", storeId, "@c", chatKey, "@l", line, "@t", text.Length > 4000 ? text.Substring(0, 4000) : text, "@n", AutoSecs))
            {
                var v = cmd.ExecuteScalar();
                return v != null && v != DBNull.Value && Convert.ToInt32(v) == 1;
            }
        }

        // what we sent ourselves: the assistant's replies, and the answers written in SellyChat (MsgId owner:in-<staff>-<random>).
        // A part of a long reply (Wapilot.Split) comes back as a piece of it; a short text only as the whole message or its last part
        // (2026-12-03: the owner's «تمام» on the phone was found inside our «تمام ✅ …», taken for our echo, and the bot didn't step aside).
        static bool IsOurs(SqlConnection c, int storeId, string chatKey, string text, int line)
        {
            using (var cmd = Db.Cmd(c, @"SELECT COUNT(*) FROM dbo.WaMessages WHERE StoreId=@s AND ChatId=@c AND FromCustomer=0 AND (MsgId IS NULL OR MsgId LIKE 'owner:in-%') AND Line=@l
                AND CreatedAt > DATEADD(MINUTE,-30,SYSUTCDATETIME())
                AND (Body = @t OR RIGHT(Body, LEN(@t)) = @t OR (LEN(@t) >= 20 AND CHARINDEX(@t, Body) > 0))", "@s", storeId, "@c", chatKey, "@t", text, "@l", line))
                return (int)cmd.ExecuteScalar() > 0;
        }

        // the owner (on the phone) or the team (SellyChat) wrote to this customer in the store's quiet time (QuietTime.cs): every automatic answer
        // steps aside (the assistant, the WhatsApp sign-up's questions, «اكتبلي سؤالك» for a sticker)
        internal static bool OwnerPaused(SqlConnection c, int storeId, string chatKey, int line)
        {
            // a hidden-number chat ("…@lid"): the owner's own messages from the phone may come under the real number (2026-12-09,
            // the user: «لما برد على التاجر الاقي البوت يبعت تاني»: the customer came as 2586…@lid, the owner's replies as 2015…)
            string alt = KnownPhone(storeId, line, chatKey) ?? chatKey;
            using (var cmd = Db.Cmd(c, @"SELECT COUNT(*) FROM dbo.WaMessages WHERE StoreId=@s AND ChatId IN (@c, @p) AND Line=@l AND FromCustomer=0 AND MsgId LIKE 'owner:%'
                AND CreatedAt > @f", "@s", storeId, "@c", chatKey, "@p", alt, "@l", line, "@f", Inbox.PauseFrom(c, storeId, Inbox.WaChan(line), chatKey)))
                return (int)cmd.ExecuteScalar() > 0;
        }

        // the real number behind a hidden "…@lid" chat, asked of WhatsApp once (Reply asks before it reads the chat; a number found is
        // kept 12 hours, none found 10 minutes) and read from here by OwnerPaused
        static readonly ConcurrentDictionary<string, KeyValuePair<string, DateTime>> lidPhones = new ConcurrentDictionary<string, KeyValuePair<string, DateTime>>();
        static bool IsLid(string chatKey) { return chatKey != null && chatKey.EndsWith("@lid", StringComparison.OrdinalIgnoreCase); }
        internal static string KnownPhone(int storeId, int line, string chatKey)
        {
            KeyValuePair<string, DateTime> v;
            return IsLid(chatKey) && lidPhones.TryGetValue(storeId + "|" + line + "|" + chatKey, out v) ? v.Key : null;
        }
        internal static async Task LearnPhone(int storeId, int line, string chatKey)
        {
            if (!IsLid(chatKey)) return;
            string k = storeId + "|" + line + "|" + chatKey; KeyValuePair<string, DateTime> v;
            if (lidPhones.TryGetValue(k, out v) && v.Value > DateTime.UtcNow) return;
            string phone = null;
            try
            {
                string token, inst;
                using (var c = Db.Open()) { var s = Db.StoreById(c, storeId); if (s == null) return; token = WaAccount.Token(c, s); inst = WaLines.InstanceOf(c, s, line); }
                if (token != null && !string.IsNullOrEmpty(inst)) phone = await Wapilot.LidPhone(token, inst, chatKey.Substring(0, chatKey.Length - 4));
            }
            catch (Exception ex) { Log.Error(ex); }
            if (lidPhones.Count > 20000) lidPhones.Clear();
            lidPhones[k] = new KeyValuePair<string, DateTime>(phone, DateTime.UtcNow.Add(phone != null ? TimeSpan.FromHours(12) : TimeSpan.FromMinutes(10)));
        }
        static string PausedWhy(int min) { return "صاحب الرقم رد بنفسه في آخر " + QuietTime.Words(min) + "، فالمساعد سايبله المحادثة"; }

        class Row { public long Id; public bool Customer, Owner; public string Body, Media; public DateTime At; }

        internal static Task Reply(int storeId, string chatKey, string chat, long rowId, CancellationToken ct) { return Reply(storeId, chatKey, chat, rowId, 0, ct); }

        // line: the store's number the customer wrote to (WaLines.cs): its own conversation, answered from the same number
        internal static async Task Reply(int storeId, string chatKey, string chat, long rowId, int line, CancellationToken ct)
        {
            string turn = "wa:" + storeId + ":" + line + ":" + chatKey;
            Turns.Mark(turn, rowId); ChatPhotos.Start(rowId);
            try
            {
                await Task.Delay(Debounce, ct);
                // The database is used in short steps, never while waiting on the network: read -> pictures -> the reply's data ->
                // (Claude writes) -> save -> (Wapilot sends) -> status. A reply takes seconds, and holding one connection for all of
                // it let many chats at once empty the connection pool and stop the whole site.
                List<Row> rows; StoreInfo s; string token, pending, from; List<ChatHandler.ExtraTool> extra; bool ownStore; string nd = null; ChatHandler.LoopResult ready = null;
                await LearnPhone(storeId, line, chatKey);   // a hidden-number chat: the owner may be answering it under the real number
                using (var c = Db.Open())
                {
                    rows = new List<Row>();
                    using (var cmd = Db.Cmd(c, @"SELECT TOP 40 Id, FromCustomer, Body, MsgId, Media, CreatedAt FROM dbo.WaMessages
                        WHERE StoreId=@s AND ChatId=@c AND Line=@l AND CreatedAt > DATEADD(HOUR,-24,SYSUTCDATETIME()) AND (MsgId IS NULL OR MsgId NOT LIKE 'auto:%') ORDER BY Id DESC", "@s", storeId, "@c", chatKey, "@l", line))
                    using (var r = cmd.ExecuteReader())
                        while (r.Read()) rows.Add(new Row { Id = (long)r["Id"], Customer = (bool)r["FromCustomer"], Body = (string)r["Body"], Media = r["Media"] as string,
                            Owner = (r["MsgId"] as string ?? "").StartsWith("owner:"), At = DateTime.SpecifyKind((DateTime)r["CreatedAt"], DateTimeKind.Utc) });
                    // a newer message came in (its own run answers everything), or something was already said after this one
                    if (rows.Count == 0 || rows[0].Id != rowId) return;
                    // the owner (or whoever holds this number) is talking to this customer themselves
                    // «🩺 مشاكل الواتساب» (WaTrace.cs): why there's no answer
                    Action<string, string> why = (o, d) => WaTrace.Add(c, storeId, line, chatKey, null, null, o, d);
                    // («خلّي المساعد يرد دلوقتي» ends the pause early)
                    if (OwnerPaused(c, storeId, chatKey, line)) { why("owner_paused", PausedWhy(QuietTime.Picked(c, storeId))); QuietTime.Wait(c, storeId, Inbox.WaChan(line), chatKey, rowId); return; }
                    QuietTime.Over(c, storeId, Inbox.WaChan(line), chatKey);
                    if (BotStop.On(c, storeId)) { why("bot_stop", "صاحب المتجر موقّف ردود المساعد («وقّف ردود المساعد»)"); return; }
                    if (Inbox.Quiet(c, storeId, Inbox.WaChan(line), chatKey)) { why("bot_quiet", "«🤖 المساعد ساكت هنا» متشغّلة في «محادثاتي» للمحادثة دي"); return; }   // «وقّف المساعد هنا» in SellyChat
                    // another bot on the other side (BotLoop.cs): stop here before two bots spend the month's balance on each other
                    // (on Sellybot's own number one long message right after ours is enough: before «جاري رفع الداتا», the answer and a ticket)
                    s = Db.StoreById(c, storeId);
                    var loop = BotLoop.Seen(rows.Select(x => new BotLoop.Msg { Customer = x.Customer, Owner = x.Owner, Body = x.Body, At = x.At }).ToList(), DateTime.UtcNow, s != null && s.Slug == SiteBot.Slug);
                    if (loop == "auto") { Inbox.Flag(c, storeId, Inbox.WaChan(line), chatKey); why("bot_loop", "رسالة طويلة وصلت بعد رسالتنا بأقل من 20 ثانية، ومحدش بيكتب كده بالسرعة دي (غالبًا رد آلي من رقم التاجر)، فسيلّي ماردّش عليها ومابعتش «جاري رفع الداتا». أي رسالة عادية بعدها بيرد عليها"); return; }
                    if (loop != null) { Inbox.Flag(c, storeId, Inbox.WaChan(line), chatKey); why("bot_loop", "اللي بيكلّمنا شكله بوت (" + loop + ")، فالمساعد ماردّش على الرسالة دي، وهيرد عادي لو كتب تاني بعد نص ساعة"); return; }

                    if (s == null || s.Status != "active" || !s.WaEnabled || string.IsNullOrEmpty(s.WaInstance)) { why("store_off", s == null ? "المتجر مش موجود" : s.Status != "active" ? "المتجر متوقف" : !s.WaEnabled ? "المساعد مقفول على الواتساب" : "مفيش رقم واتساب مربوط"); return; }
                    from = WaLines.InstanceOf(c, s, line);
                    if (string.IsNullOrEmpty(from)) { why("no_line", "الرقم اللي الرسالة وصلت عليه مش مربوط دلوقتي"); return; }
                    PlanGate.Apply(c, s);   // e.g. no order tracking when the plan doesn't include Shopify
                    token = WaAccount.Token(c, s);
                    if (token == null) { why("no_line", "مفيش مفتاح لسيرفر الواتساب"); return; }
                    // a number linked before the free days existed: they start with its first customer
                    if (!WaAccount.HasService(s) && line == 0) WaAccount.StartFree(c, s, s.WaNumber);
                    if (!WaAccount.HasService(s)) { SetStatus(c, s.Id, "⚠️ خدمة الواتساب خلصت، فالمساعد مش بيرد على الواتساب. " + WaAccount.Subscribe); why("service_off", "خدمة الواتساب خلصت"); return; }
                    // an extra number past what the subscription covers: kept linked, but the assistant doesn't answer on it
                    if (line > 0 && !WaLines.Works(c, s, line)) { WaLines.SetStatus(c, s.Id, line, "⚠️ الرقم ده مش ضمن اشتراك الواتساب دلوقتي، فالمساعد مش بيرد عليه. ضيفه للاشتراك من «باقتي»."); why("line_unpaid", "رقم إضافي مش ضمن الاشتراك"); return; }
                    if (Billing.Expired(s)) { SetStatus(c, s.Id, "⚠️ الباقة خلصت، فالمساعد مش بيرد على الواتساب لحد ما تجدّدها."); why("plan_ended", "الباقة خلصت"); return; }
                    // the free WhatsApp days outlast a free trial whose days are over: still up to the trial's messages
                    bool freeWa = WaAccount.InFree(s) && Billing.OnTrial(s) && Billing.TrialUsed(c, s) < Billing.FreeMessages(c);
                    if (!freeWa && Billing.LimitReached(c, s)) { SetStatus(c, s.Id, Billing.OverStatus(s, "الواتساب")); why("limit", Billing.OnTrial(s) ? "التجربة المجانية خلصت (أيامها أو رسايلها)" : "رصيد الشهر خلص"); return; }
                    if (!Web.Allow("wa-chat:" + s.Id + ":" + chatKey, 30, TimeSpan.FromHours(1))) { why("rate_limited", "الزبون ده بعت أكتر من 30 رسالة في ساعة"); return; }   // one customer can't burn the quota
                    // a merchant pasted his data on Sellybot's number: «جاري رفع الداتا» at once, then سيلّي adds it and its answer confirms (OwnerFiles.AckData);
                    // only when it looks like data (OwnerFiles.LooksLikeData, 2026-12-26)
                    if (s.Slug == SiteBot.Slug && rows[0].Customer && !rows[0].Owner && (rows[0].Body ?? "").Length >= OwnerFiles.DataLen && OwnerFiles.LooksLikeData(rows[0].Body)
                        && OwnerFiles.StoresOf(c, s.Id, WaChat.Digits(chatKey) ?? KnownPhone(storeId, line, chatKey)).Count > 0) OwnerFiles.AckData(storeId, chatKey, chat, line, rowId);
                    try { Shopify.RefreshIfOld(s); } catch (Exception ex) { Log.Error(ex); }
                    try { EasyOrders.RefreshIfOld(s); WooCommerce.RefreshIfOld(s); Zid.RefreshIfOld(s); Salla.RefreshIfOld(s); } catch (Exception ex) { Log.Error(ex); }
                    // nothing to answer from yet (NoData.cs): one polite line instead of the assistant, once a day per chat, and the owner told
                    if (NoData.Empty(c, s))
                    {
                        nd = NoData.Text(s);
                        if (rows.Any(x => !x.Customer && x.Body == nd && x.At > DateTime.UtcNow.AddHours(-20))) { why("no_data", "المساعد لسه مايعرفش حاجة عن المتجر، وقال للزبون النهارده إن المتجر هيرد عليه بنفسه"); return; }
                        if (NoData.Ours(c, s, chatKey)) why("no_data_ours", "المساعد لسه مايعرفش حاجة عن المتجر، والرقم ده رقمنا أو رقم صاحب المتجر، فماتبعتش لصاحب المتجر «زبون كتب لمتجرك»");
                        else NoData.Tell(c, s, Inbox.WaChan(line), chatKey, "الواتساب", rows[0].Body);
                    }

                    // tools the growth features add to this chat («بلّغني لما يرجع», handoff to the owner)
                    extra = new List<ChatHandler.ExtraTool>();
                    var custPhone = WaChat.Digits(chatKey) ?? KnownPhone(storeId, line, chatKey);
                    // he is waiting for the owner and only wrote «تمام» / 👍: nothing to answer (2026-12-19, store 242: every «تمام» got «هيردوا عليك هنا» again)
                    if (rows.Any(x => !x.Customer) && Handoff.Waiting(c, storeId, chatKey).HasValue
                        && rows.TakeWhile(x => x.Customer).All(x => x.Media == null && QuietTime.Closing(new[] { x.Body }, rows.First(y => !y.Customer).Body)))
                    { why("closing", "الزبون مستني ردك ومابعتش غير «تمام» أو «شكرًا»، فالمساعد ماردّش عليها"); return; }
                    // «بلّغني لما يرجع» reads Shopify / EasyOrders stock: not while the store's own page is open (it is the stock then)
                    ownStore = ShopBot.For(c, s) != null;
                    if (custPhone != null && !ownStore && Restock.On(c, s)) extra.Add(Restock.Tool(s, custPhone));
                    if (Handoff.On(c, s)) extra.Add(Handoff.Tool(s, "wa", chatKey, line));
                    if (custPhone != null && !ownStore && s.Slug != SiteBot.Slug) extra.Add(WaOptOut.Tool(s, custPhone));   // «بطّلوا تبعتولي» in his own words (Carts.cs)
                    if (s.Slug != SiteBot.Slug && !ShopBooking.IsClinicStore(s.Id) && !ShopTemplates.IsBuyStore(s.Id)) extra.Add(OrderDelay.Tool(s, "wa", chatKey, line));   // «الأوردر اتأخر ليه؟»: the store is told at once
                    if (WaChat.Digits(chatKey) != null && Serials.On(c, s)) extra.Add(Serials.Tool(s, "wa", chatKey, line));   // «🔢 السيريالات والضمان»: only for a store that keeps serials
                    if (s.Slug == SiteBot.Slug) extra.Add(WaSignup.Tool(s, chatKey, line));   // «اعملي حساب»: the questions come from WaSignup, not the assistant
                    if (s.Slug == SiteBot.Slug) extra.Add(OwnerFiles.Tool(s, chatKey, chat, line));   // «متجري»'s ready Excel, sent as a file
                    if (s.Slug == SiteBot.Slug) extra.Add(WaVerify.Tool(s, chatKey, line));   // «ده رقمي التاني»: a code to the registered number, the questions come from WaVerify
                    if (s.Slug == SiteBot.Slug) extra.Add(WaRate.Tool(s, chatKey, line));   // «عايز أقيّم Sellybot»: the questions come from WaRate, saved for the admin to approve
                    if (s.Slug == SiteBot.Slug) extra.Add(WaTicket.Tool(s, chatKey, chat, line));   // a problem for the team: a support ticket with his number, the reply comes back here
                    pending = OrderConfirm.PendingNote(c, s.Id, chatKey) + EoConfirm.PendingNote(c, s.Id, chatKey) + WooConfirm.PendingNote(c, s.Id, chatKey) + AppConfirm.PendingNote(c, s.Id, chatKey) + ShopHooks.PendingNote(c, s.Id, chatKey) + Delivery.Note(c, s.Id, chatKey) + Carriers.Note(c, s.Id, chatKey)
                        + Carts.Note(c, s.Id, chatKey) + Browse.Note(c, s.Id, chatKey) + Handoff.Note(c, s.Id, chatKey)
                        + (s.Slug == SiteBot.Slug ? WaSignup.Note(c, s.Id, chatKey) + WaRate.Note(c, s.Id, chatKey) + WaTicket.Note(c, s.Id, chatKey) + OwnerFiles.Note(c, s.Id, chatKey) + WaVerify.Note(c, s.Id, chatKey) : "");   // a sign-up / a rating open here: answer what he said, then ask its question again; his open ticket
                }
                if (nd != null)
                {
                    long? said; using (var c = Db.Open()) said = Save(c, s.Id, chatKey, false, nd, null, null, line);
                    string bad = null;
                    try { await Wapilot.Send(token, from, chat, nd, "sb-nd-" + rowId); }
                    catch (WaException ex) { bad = "⚠️ " + ex.Message; }
                    using (var c = Db.Open())
                    {
                        if (bad != null && said.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", said.Value)) cmd.ExecuteNonQuery();
                        WaTrace.Add(c, s.Id, line, chatKey, null, nd, bad == null ? "no_data" : "send_failed", bad ?? "المساعد لسه مايعرفش حاجة عن المتجر، فقال للزبون إن المتجر هيرد عليه بنفسه، وصاحب المتجر اتبلّغ");
                    }
                    return;
                }

                // Sellybot's own number: the merchant's account as it is now (MerchantState.cs), so «الربط مش شغال» gets its real reason first
                // and «متجري» set up from the chat when he asks (ShopByChat.cs): his shipping price, links, pages, logo...
                if (s.Slug == SiteBot.Slug)
                {
                    var his = await MerchantState.Stores(s.Id, chatKey, line);
                    // somebody new, no account: the welcome and its 3 questions, word for word (SellyWelcome.cs); his answers may tell the team to call him
                    if ((his == null || his.Count == 0) && string.IsNullOrWhiteSpace(pending))
                        using (var wc = Db.Open()) if (SellyWelcome.New(wc, s.Id, chatKey)) { ready = new ChatHandler.LoopResult { Text = SellyWelcome.Text(wc, chatKey, Money.ForeignPhone(await WaTicket.PhoneOf(s.Id, chatKey, line))) }; SellyWelcome.Sent(wc, s.Id, chatKey, line); }
                    if (ready == null && (his == null || his.Count == 0)) { using (var wc = Db.Open()) pending += SellyWelcome.Note(wc, chatKey); SellyWelcome.Check(s.Id, chatKey, line, await WaTicket.PhoneOf(s.Id, chatKey, line)); }
                    // somebody new whose first word is «تفاصيل»: what we do and the links, word for word (Details.cs); never to a merchant of ours
                    if (ready == null && (his == null || his.Count == 0) && string.IsNullOrWhiteSpace(pending) && Details.First(rows.Select(x => new KeyValuePair<bool, string>(x.Customer, x.Body)))) ready = Details.Overview();
                    pending += MerchantState.Note(his);
                    // dollars for a merchant or a number outside Egypt (Money.cs)
                    using (var mc = Db.Open()) if (his != null && his.Count > 0 ? his.All(x => Money.Foreign(mc, x)) : Money.ForeignPhone(await WaTicket.PhoneOf(s.Id, chatKey, line))) pending += Money.BotNote(mc);
                    // a number that already has an account: no sign-up here (2026-12-12: an owner on her trial wrote «علشان اجرب المجاني الاول»
                    // and got «1/3 اكتب إيميلك»); a sign-up already open in this chat goes on by itself
                    // (the user's own number may have more than one account, AuthHandler.RepeatOk: it keeps the sign-up)
                    if (his != null && his.Count > 0 && !WaSignup.IsOpen(s.Id, chatKey))
                    {
                        if (his.Any(x => AuthHandler.RepeatOk(x.OwnerPhone)) && AuthHandler.RepeatOk(await WaTicket.PhoneOf(s.Id, chatKey, line))) pending += WaSignup.RepeatNote;
                        else
                        {
                            extra.RemoveAll(x => x.Def.Name == WaSignup.ToolName);
                            pending += WaSignup.KnownNote;
                        }
                    }
                    extra.AddRange(ShopByChat.ForWhatsApp(his, s.Id, chatKey, line, rowId));
                }

                // "typing…" on the customer's phone while the assistant writes (our own server only)
                if (WaBridge.Is(token)) { var tk = token; var fr = from; var ch = chat; var _ = Task.Run(async () => { try { await Wapilot.Typing(tk, fr, ch); } catch (WaException) { } }); }

                // the pictures in the customer's newest turn (WaImages.Turn: up to 10)
                var shot = rows.TakeWhile(x => x.Customer).Where(x => x.Media != null && !Voice.Is(x.Media)).ToList();
                var imgs = await WaImages.Turn(shot.Select(x => new KeyValuePair<long, string>(x.Id, x.Media)), u => WaImages.Load(u, token));
                if (s.Slug == SiteBot.Slug && imgs.Count > 0) pending += ShopByChat.PhotoOrder(shot.Select(x => x.Id).ToList(), imgs.Keys);

                ChatHandler.LoopResult res;
                try
                {
                    try { res = ready ?? await Answer(s, rows, imgs, chatKey, ownStore, pending, extra); }
                    catch (Exception ex) when (imgs.Count > 0 && !(ex is OperationCanceledException))
                    {
                        // a picture Claude won't take (an animated sticker, a broken file): answer the words without it (2026-11-30, a
                        // customer's sticker got no answer at all), the picture stays «[الزبون بعت صورة]»
                        Log.Error(ex);
                        WaTrace.Add(storeId, line, chatKey, "image_refused", "الصورة اترفضت (" + ex.GetBaseException().Message + ")، فالمساعد رد من غيرها");
                        imgs.Clear();
                        res = await Answer(s, rows, imgs, chatKey, ownStore, pending, extra);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(ex);
                    using (var c = Db.Open()) { SetStatus(c, s.Id, "⚠️ حصلت مشكلة وإحنا بنجهّز رد على آخر رسالة. لو اتكررت كلّم الدعم."); WaTrace.Add(c, s.Id, line, chatKey, null, null, "ai_error", AiWatch.Detail(ex)); }
                    return;
                }

                bool empty = string.IsNullOrWhiteSpace(res.Text);   // no words, twice: the owner is told and the customer hears it (EmptyReply.cs)
                string answer = empty ? "" : Wapilot.Format(res.Text);
                answer = BotWord.ForStore(s, answer);   // Sellybot's own number: «المساعد (البوت)» once (BotWord.cs), before it is kept and split
                // the customer wrote again while this was being written: that message's run answers all of it (Turns.cs)
                if (Turns.Stale(turn, rowId))
                {
                    ChatPhotos.Drop("wa:" + chatKey);
                    using (var c = Db.Open()) { Db.AddUsage(c, s.Id, 0, res.In, res.CacheRead, res.CacheWrite, res.Out); WaTrace.Add(c, s.Id, line, chatKey, null, answer, "merged", "الزبون بعت رسالة تانية والمساعد بيكتب، فالرد ده اتلغى والمساعد بيرد على رسايله كلها مع بعض"); }
                    return;
                }
                Turns.Said(turn, rowId);
                // the very same reply was already sent in this chat lately (Turns.Repeat, 2026-12-26): not again. The assistant's own words only
                // (ready = a fixed text), and not when this reply carries product pictures
                if (!empty && ready == null && !ChatPhotos.Has("wa:" + chatKey)
                    && Turns.Repeat(answer, rows.Where(x => !x.Customer && !x.Owner && x.At > DateTime.UtcNow.AddHours(-Turns.RepeatHours)).Select(x => x.Body)))
                {
                    using (var c = Db.Open()) { Db.AddUsage(c, s.Id, 0, res.In, res.CacheRead, res.CacheWrite, res.Out); WaTrace.Add(c, s.Id, line, chatKey, null, answer, "repeat", Turns.RepeatWhy); }
                    return;
                }
                if (empty) answer = await EmptyReply.Text(s, "wa", chatKey, line, rows[0].Body, res.Why);
                long? mine;
                using (var c = Db.Open())
                {
                    Db.AddUsage(c, s.Id, 1, res.In, res.CacheRead, res.CacheWrite, res.Out);
                    // saved before sending: Wapilot may echo it back (message.any) before Send returns
                    mine = Save(c, s.Id, chatKey, false, answer, null, null, line);
                }
                string failed = null;
                try
                {
                    int i = 0;
                    foreach (var part in Wapilot.Split(answer)) await Wapilot.Send(token, from, chat, part, "sb-" + rowId + "-" + (i++));
                }
                catch (WaException ex) { failed = "⚠️ " + ex.Message; }
                // the product pictures this reply picked (ChatPhotos.cs), after its words; one that fails is skipped, the reply stands
                var pics = ChatPhotos.Take("wa:" + chatKey);
                if (failed == null && pics != null)
                {
                    int n = 0, k = 0; string why = null;   // n = the ones the WhatsApp server took; why = the first reason one didn't go
                    foreach (var u in pics)
                        try { var img = await ChatPhotos.Load(u); if (img == null) { why = why ?? "الصورة ماتحمّلتش من «متجري»"; continue; } await Wapilot.SendImage(token, from, chat, img.Item1, img.Item2, null, "sb-" + rowId + "-pic" + (k++)); n++; ChatPhotos.Shown("wa:" + chatKey, u); ChatPhotos.KeepWa(s.Id, chatKey, line, u); }
                        catch (Exception ex) { Log.Error(ex); why = why ?? ex.Message; }
                    using (var c = Db.Open()) WaTrace.Add(c, s.Id, line, chatKey, null, n + " من " + pics.Count + " صورة", n > 0 ? "photos" : "photos_failed", (n > 0 ? "صور المنتج اتبعتت بعد الرد" : "صور المنتج ماتبعتتش") + (why == null ? "" : ": " + why));
                }
                if (failed == null) SellyAds.Answered(s.Id, "wa");   // FirstBotReply
                if (failed == null && s.Slug == SiteBot.Slug) { await WaSignup.AfterReply(token, from, chat, s.Id, chatKey, line); await WaRate.AfterReply(token, from, chat, s.Id, chatKey, line); }
                using (var c = Db.Open())
                {
                    if (failed != null && mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                    WaLines.SetStatus(c, s.Id, line, failed);
                    WaTrace.Add(c, s.Id, line, chatKey, null, answer, failed == null ? "sent" : "send_failed", failed == null ? (empty ? "المساعد مارجّعش كلام، فاتبعت الرد الاحتياطي. " + res.Why : null) : failed.TrimStart('⚠', '️', ' '));
                    if (new Random().Next(200) == 0) Cleanup(c);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Log.Error(ex); }
            finally { Turns.Done(turn, rowId); }
        }

        // the assistant's answer to the chat as it stands (the pictures in imgs go in as real images)
        static async Task<ChatHandler.LoopResult> Answer(StoreInfo s, List<Row> rows, Dictionary<long, ImageBlockParam> imgs, string chatKey, bool ownStore, string pending, List<ChatHandler.ExtraTool> extra)
        {
            ChatHandler.Prepared prep;
            using (var c = Db.Open())
                prep = ChatHandler.Prepare(c, s, History(rows, imgs, s.Id + ":wa:" + chatKey, s.Slug == SiteBot.Slug ? MaxPaste : 4000), "wa:" + chatKey, ChannelNote(c, s, chatKey, ownStore) + ChatHandler.CareNote(s, extra) + WaImages.NoteFor(imgs.Count, rows.TakeWhile(x => x.Customer).Count(x => x.Media != null && !Voice.Is(x.Media)), extra.Any(x => x.Def.Name == "my_store_chat_photo")) + (rows.Any(x => x.Customer && Voice.Heard(x.Body)) ? Voice.Note : "") + pending, extra);
            return await ChatHandler.Run(prep);
        }

        // oldest first; messages in a row from the same side become one turn; starts and ends with the customer
        class Turn { public bool Customer; public string Text; public long FirstId; public List<ImageBlockParam> Images = new List<ImageBlockParam>(); }

        // imgs: pictures (by message id) that go in as real images; every other picture stays as its placeholder text
        static List<MessageParam> History(List<Row> newestFirst, Dictionary<long, ImageBlockParam> imgs = null, string key = null, int most = 4000)
        {
            var turns = new List<Turn>();
            foreach (var r in Enumerable.Reverse(newestFirst))
            {
                Turn t;
                var rb = r.Customer ? r.Body : r.Owner ? ChatHandler.OwnerSaid(r.Body) : WaUnlinks.Mark(r.Body);   // the owner by hand: marked (ChatHandler.OwnerMark)   // a system notice is labelled even inside a run of the store's messages
                if (turns.Count > 0 && turns[turns.Count - 1].Customer == r.Customer) { t = turns[turns.Count - 1]; t.Text += "\n" + rb; }
                else turns.Add(t = new Turn { Customer = r.Customer, FirstId = r.Id, Text = rb });
                ImageBlockParam img;
                if (r.Customer && imgs != null && imgs.TryGetValue(r.Id, out img)) t.Images.Add(img);
            }
            // a window that stays still for a few turns, so the history is read from the prompt cache (HistoryWindow.cs)
            int from = HistoryWindow.Start(key, turns.Select(x => x.FirstId).ToList(), turns.Select(x => x.Customer).ToList());
            if (from > 0) turns = turns.Skip(from).ToList();
            while (turns.Count > 0 && !turns[0].Customer) turns.RemoveAt(0);
            var list = new List<MessageParam>();
            foreach (var t in turns)
            {
                var body = t.Text.Length > most ? t.Text.Substring(t.Text.Length - most) : t.Text;   // most: a merchant's paste on Sellybot's number goes whole
                if (!t.Customer) list.Add(new AssistantMessageParam { Content = body });
                else if (t.Images.Count == 0) list.Add(new UserMessageParam { Content = body });
                else
                {
                    var blocks = new List<ContentBlockParam>();
                    WaImages.Add(blocks, t.Images);
                    blocks.Add(new TextBlockParam { Text = body });
                    list.Add(new UserMessageParam { Content = blocks });
                }
            }
            return list;
        }

        static string ChannelNote(SqlConnection c, StoreInfo s, string chatKey, bool ownStore)
        {
            var sb = new StringBuilder("المحادثة دي على واتساب (رقم المتجر)، مش على الموقع:\n")
                .Append("- خلي ردودك قصيرة زي رسايل الواتساب العادية.\n")
                .Append("- ماتستخدمش جداول ولا عناوين. للخط العريض استخدم نجمة واحدة *كده*، وللقوائم • أو أرقام.\n")
                .Append("- اكتب اللينكات كاملة (https://...) مش [نص](لينك).\n")
                .Append(ChatHandler.OwnerNote);
            var phone = WaChat.Digits(chatKey);
            if (phone != null && !ownStore && OrderTracking.On(s))   // the Shopify / EasyOrders order tool (the store's own tells ShopBot.Prompt)
                sb.Append("\n- رقم واتساب الزبون: +").Append(phone).Append(". لو سأل عن أوردر وقال إنه طلب بنفس الرقم ده، استخدمه كرقم الموبايل في أداة الأوردرات من غير ما تطلبه منه تاني.");
            // Sellybot's own number (linked from admin.html): its instructions talk about forms inside the site chat (sign up, plans,
            // tickets) and the visitor's own account, and neither exists here. Links instead, and a support ticket for what needs the
            // team (WaTicket.cs): the support link was this very chat, and a merchant got it twice (2026-12-05).
            if (s != null && s.Slug == SiteBot.Slug)
            {
                sb.Append("\n- لو في المحادثة رسالة عليها «[إشعار آلي من النظام …]»: دي مش من كلامك ولا من الدعم. النظام بعتها لوحده عن رقم الواتساب بتاع **متجر التاجر** (مش رقمنا ده): الفترة المجانية أو الاشتراك خلص فالمساعد وقف يرد هناك. رقم Sellybot ده شغال ومابيقفش. لو التاجر علّق عليها (استغرب إنها خلصت، سأل ليه، قال «اتقفل»)، اشرحله ده بالبساطة دي وقوله يجدد من «باقتي»، وماتربطهاش بتذكرة ولا بشغل كنت بتعمله معاه.");
                sb.Append("\n- انت هنا على رقم واتساب Sellybot نفسه، وده هو رقم الدعم. الحساب الجديد بيتعمل هنا بأداة " + WaSignup.ToolName + "، وتقييم التاجر لـ Sellybot بأداة " + WaRate.ToolName + " (هما اللي بيسألوا الأسئلة، مش انت)، " +
                          "وأي مشكلة محتاجة فريق Sellybot بأداة " + WaTicket.ToolName + ". غير كده مافيش هنا فورمز، ومش بتشوف حساب حد غير اللي مكتوب في «حالة حساب التاجر» لو موجودة، فابعت اللينك:\n")
                  .Append("  • الأسعار والباقات: https://sellybot.online/pricing.html (والاشتراك من «باقتي» في لوحة التحكم بعد تسجيل الدخول)\n")
                  .Append("  • مشكلة في حسابه أو دفع أو أي حاجة محتاجة حد من الفريق: افتحله تذكرة دعم بأداة " + WaTicket.ToolName + " (المشكلة بكلامه، واسم متجره أو الإيميل لو قالهم)، والفريق هيرد عليه هنا في نفس المحادثة. " +
                          "أي حاجة في المعلومات بتقول «كلّم الدعم على واتساب» أو «افتح تذكرة دعم» معناها هنا الأداة دي. ماتبعتلوش لينك أو رقم واتساب الدعم أبدًا: هو الرقم اللي بيكلّمنا عليه.");
            }
            return sb.ToString();
        }

        public static void SetStatus(SqlConnection c, int storeId, string status)
        {
            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaStatus=@st" + (status == null ? ", WaLastAt=SYSUTCDATETIME()" : "") + " WHERE Id=@s", "@st", status, "@s", storeId)) cmd.ExecuteNonQuery();
        }

        static void Cleanup(SqlConnection c)
        {
            using (var cmd = Db.Cmd(c, "DELETE TOP (5000) FROM dbo.WaMessages WHERE CreatedAt < DATEADD(DAY,-60,SYSUTCDATETIME())")) cmd.ExecuteNonQuery();
        }

        public static string NewKey()
        {
            var b = new byte[24];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return string.Concat(b.Select(x => x.ToString("x2")));
        }
    }

    // api/wa-webhook.ashx?src=bridge — our own WhatsApp server posts every message and connection change here, signed (WaBridge.Webhook).
// api/wa-webhook.ashx?store=<slug>&key=<secret> / ?key=<platform secret> — the same from Wapilot (WaProvider = "wapilot").
    public class WhatsAppWebhookHandler : IHttpHandler
    {
        static DateTime lastShapeLog = DateTime.MinValue;
        public bool IsReusable { get { return true; } }

        public void ProcessRequest(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            string slug = (req.QueryString["store"] ?? "").ToLowerInvariant(), key = req.QueryString["key"] ?? "";
            if (!Web.Allow("wa-hook:" + Web.Ip(req), 600, TimeSpan.FromMinutes(1))) { res.StatusCode = 429; return; }
            try
            {
                using (var c = Db.Open())
                {
                    // our own server (WaBridge.cs): a signed body, routed by instance_id
                    if (req.QueryString["src"] == "bridge" || req.Headers["X-Bridge-Signature"] != null) { WaBridge.Webhook(ctx, c); return; }
                    // two kinds of URL: ?store=<slug>&key=<store secret> (owner's own Wapilot account),
                    // or ?key=<platform secret> (Sellybot's account: every number posts here, routed by instance_id)
                    bool platform = slug.Length == 0;
                    StoreInfo s = null;
                    if (platform)
                    {
                        if (WaBridge.On(c)) { res.StatusCode = 404; return; }   // Sellybot's numbers are on our own server now: the old shared door stays shut
                        var pk = WaAccount.PlatformHookKey(c, false);
                        if (string.IsNullOrEmpty(pk) || !Secrets.Same(Encoding.UTF8.GetBytes(pk), Encoding.UTF8.GetBytes(key))) { res.StatusCode = 401; return; }
                    }
                    else
                    {
                        s = Web.SlugRx.IsMatch(slug) ? Db.StoreBySlug(c, slug) : null;
                        if (s == null || string.IsNullOrEmpty(s.WaHookKey) || !Secrets.Same(Encoding.UTF8.GetBytes(s.WaHookKey), Encoding.UTF8.GetBytes(key)))
                        { res.StatusCode = 401; return; }
                    }
                    if (req.HttpMethod == "GET" || req.HttpMethod == "HEAD") { Web.Json(res, 200, new { ok = true }); return; }   // "test URL" buttons
                    if (req.HttpMethod != "POST") { res.StatusCode = 405; return; }

                    string body;
                    using (var sr = new StreamReader(req.InputStream, Encoding.UTF8)) body = sr.ReadToEnd();
                    if (body.Length > 512 * 1024) { res.StatusCode = 413; return; }
                    JsonElement root;
                    try { using (var doc = JsonDocument.Parse(body)) root = doc.RootElement.Clone(); }
                    catch { Web.Json(res, 400, new { ok = false }); return; }

                    // one body may carry one message or a list of them
                    var items = root.ValueKind == JsonValueKind.Array ? root.EnumerateArray().Take(20).ToList() : new List<JsonElement> { root };
                    foreach (var item in items)
                    {
                        var m = WhatsAppBot.Parse(item);
                        var store = s; int line = 0;
                        if (platform)
                        {
                            store = WaLines.Route(c, m.Instance, out line);   // a store's main number, or one of its extra numbers
                            if (store == null)   // a number not assigned to any store (yet)
                            {
                                if (!m.FromMe && (m.Event.Length == 0 || m.Event.StartsWith("message")) && !string.IsNullOrEmpty(m.Chat) && !WaChat.Ignored(m.Chat))
                                    WaTrace.Add(c, null, 0, m.Chat, m.Type, m.Text, "no_store", "وصلت على رقم مش متربط بأي متجر: " + m.Instance);
                                continue;
                            }
                        }
                        if (!WhatsAppBot.Handle(c, store, m, line) && DateTime.UtcNow - lastShapeLog > TimeSpan.FromMinutes(10))
                        {
                            lastShapeLog = DateTime.UtcNow;
                            Log.Error(new Exception("WhatsApp webhook not understood (store " + store.Slug + "): " + WaJson.Shape(item)));
                        }
                    }
                    Web.Json(res, 200, new { ok = true });
                }
            }
            catch (Exception ex) { Log.Error(ex); res.StatusCode = 500; }
        }
    }

    // api/whatsapp.ashx — the store owner connects the store's WhatsApp (Wapilot), switches the bot on/off, tests it.
    public class WhatsAppHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        static string HookUrl(HttpRequest req, StoreInfo s)
        {
            string host = Web.Setting("CanonicalHost");
            string origin = string.IsNullOrWhiteSpace(host) ? req.Url.Scheme + "://" + req.Url.Authority : "https://" + host.Trim();
            return origin + req.ApplicationPath.TrimEnd('/') + "/api/wa-webhook.ashx?store=" + s.Slug + "&key=" + s.WaHookKey;
        }

        // a linking code for one of the store's numbers (the main one here, an extra one from wa-lines.ashx): {code, display, expiresIn,
        // phone}, or {linked: true, number} when the number is linked already. Errors: pair_<the bridge's code in small letters>.
        internal static async Task PairReply(SqlConnection c, StoreInfo s, string token, string instance, string phone, string limitKey, HttpResponse res)
        {
            if (!Web.Allow(limitKey, 10, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "طلبت أكواد كتير، استنى شوية وجرّب تاني، أو اربط بالـ QR."); return; }
            try
            {
                var st = await Wapilot.Status(token, instance);
                if (WaAccount.Linked((st.Status ?? "").ToUpperInvariant())) { Web.Json(res, 200, new Dictionary<string, object> { { "linked", true }, { "number", st.Number ?? "" } }); return; }
                var p = await Wapilot.Pair(token, instance, phone);
                if (p.Linked) { Web.Json(res, 200, new Dictionary<string, object> { { "linked", true }, { "number", "" } }); return; }
                Web.Json(res, 200, new Dictionary<string, object> { { "code", p.Code }, { "display", p.Code.Substring(0, 4) + "-" + p.Code.Substring(4) }, { "expiresIn", p.ExpiresIn }, { "phone", phone } });
            }
            catch (WaException ex) { Web.Error(res, ex.Status == 429 ? 429 : 400, string.IsNullOrEmpty(ex.Code) ? "wapilot" : "pair_" + ex.Code.ToLowerInvariant(), ex.Message); }
        }

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    var s = Me.Require(ctx, c);
                    if (s == null) { Web.Error(res, 401, "not_logged_in"); return; }

                    if (req.HttpMethod == "GET") { Web.Json(res, 200, await State(c, req, s)); return; }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
                    await Act(c, req, res, s, action, Web.Body(req, 4000));
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        // The owner's actions on the store's main number. admin.html runs the same ones on Sellybot's own store, which nobody
        // signs in to (wa-admin.ashx ?action=site): its number answers anyone who writes with سيلّي, and sends the owners' codes.
        internal static async Task Act(SqlConnection c, HttpRequest req, HttpResponse res, StoreInfo s, string action, Dictionary<string, object> body)
        {
            // the QR is asked for every 4 s while it's on screen (dashboard.html pollQr, the app's linking screen): its own, larger
            // allowance, like wa-lines.ashx. Under the shared 40 an hour it ran out in under 3 minutes and blocked every other action.
            if (!(action == "qr" ? Web.Allow("wa-own-qr:" + s.Id, 600, TimeSpan.FromHours(1)) : Web.Allow("wa-own:" + s.Id, 40, TimeSpan.FromHours(1))))
            { Web.Error(res, 429, "rate_limited", "جرّبت كتير، استنى شوية وجرّب تاني."); return; }

            if (action == "connect")
            {
                // the owner's own Wapilot account: only while Sellybot itself is on Wapilot (WaProvider = "wapilot")
                if (WaBridge.On(c)) { Web.Error(res, 400, "bad_action"); return; }
                string token = (Web.Str(body, "token", 600) ?? "").Trim(), pick = (Web.Str(body, "instance", 150) ?? "").Trim();
                if (token.Length == 0 && !string.IsNullOrEmpty(s.WaToken)) token = Secrets.Unprotect(s.WaToken) ?? "";   // choosing another number later
                if (token.Length < 10 || token.Length > 600 || token.Contains(" ")) { Web.Error(res, 400, "bad_token", "الـ API token مش مظبوط. انسخه زي ما هو من Wapilot."); return; }
                List<Wapilot.Instance> list;
                try { list = await Wapilot.Instances(token); }
                catch (WaException ex) { Web.Error(res, 400, "wapilot", ex.Message); return; }
                var usable = list.Where(i => i.IsApi).ToList();
                if (usable.Count == 0) usable = list;
                if (usable.Count == 0) { Web.Error(res, 400, "no_instances", "مفيش أي رقم على حساب Wapilot ده. اربط رقم واتساب المتجر على Wapilot الأول (بالـ QR)، وبعدين جرّب تاني."); return; }
                Wapilot.Instance chosen = pick.Length > 0 ? usable.FirstOrDefault(i => string.Equals(i.Id, pick, StringComparison.OrdinalIgnoreCase)) : (usable.Count == 1 ? usable[0] : null);
                if (chosen == null)
                {
                    Web.Json(res, 200, new Dictionary<string, object> { { "choose", usable.Select(i => new Dictionary<string, object> {
                        { "id", i.Id }, { "name", i.Name }, { "number", i.Number ?? "" }, { "status", i.Status } }).ToList() } });
                    return;
                }
                if (WaLines.Extra(c, s.Id) > 0) { Web.Error(res, 400, "has_lines", "عندك أرقام واتساب إضافية مربوطة على حساب Sellybot، فمينفعش تنقل الرقم الأساسي لحساب تاني."); return; }
                if (WaAccount.IsPlatform(s))   // moving from Sellybot's number to the owner's own account: free ours
                    try { await Wapilot.Logout(WaAccount.PlatformToken(c), s.WaInstance); } catch (WaException) { }
                string hookKey = string.IsNullOrEmpty(s.WaHookKey) ? WhatsAppBot.NewKey() : s.WaHookKey;   // same URL on reconnect
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaInstance=@i, WaToken=@t, WaHookKey=@k, WaNumber=@n, WaEnabled=1, WaStatus=NULL WHERE Id=@s",
                    "@i", chosen.Id, "@t", Secrets.Protect(token), "@k", hookKey, "@n", chosen.Number, "@s", s.Id)) cmd.ExecuteNonQuery();
                WaAccount.StartFree(c, s, chosen.Number);   // the first number: the free days start now
                Web.Json(res, 200, await State(c, req, Db.StoreById(c, s.Id)));
                return;
            }
            if (action == "link")
            {
                // Sellybot's account: take a free number (not assigned, no phone linked) and start it so it shows a QR
                if (!string.IsNullOrEmpty(s.WaInstance)) { Web.Json(res, 200, await State(c, req, s)); return; }
                var why = WaAccount.CanAutoAssign(c, s);
                if (why != null) { Web.Error(res, 400, "not_available", why); return; }
                string picked;
                try { picked = await WaAccount.AssignFree(c, s.Id); }
                catch (WaException ex)
                {
                    // our server is full: the admin gets a ticket (like an empty pool on Wapilot), the owner the plain reason
                    if (ex.Code == "BRIDGE_FULL") { WaAccount.AskAdmin(c, s); Web.Error(res, 409, "no_free_number", ex.Message); return; }
                    Log.Error(ex); Web.Error(res, 400, "wapilot", ex.Status == 0 ? ex.Message : "مقدرناش نجهّز رقم دلوقتي، جرّب كمان شوية."); return;
                }
                if (picked == null)
                {
                    WaAccount.AskAdmin(c, s);
                    Web.Error(res, 409, "no_free_number", "كل الأرقام المتاحة مستخدمة دلوقتي. بعتنا للدعم وهنجهّزلك رقم في أقرب وقت، وهيظهرلك هنا الـ QR أول ما يجهز.");
                    return;
                }
                Web.Json(res, 200, await State(c, req, Db.StoreById(c, s.Id)));
                return;
            }
            if (string.IsNullOrEmpty(s.WaInstance)) { Web.Error(res, 400, "not_connected", "اربط الواتساب الأول."); return; }
            bool platformMode = WaAccount.IsPlatform(s);
            // linking a phone and test messages need the service; switching the bot off, unlinking and disconnecting never do
            if ((action == "qr" || action == "pair" || action == "test") && !WaAccount.HasService(s))
            { Web.Error(res, 400, "no_service", WaAccount.Subscribe); return; }

            if (action == "qr")
            {
                if (!platformMode) { Web.Error(res, 400, "bad_action"); return; }
                var token = WaAccount.PlatformToken(c);
                if (token == null) { Web.Error(res, 400, "not_available", "الواتساب مش متاح دلوقتي، كلّم الدعم."); return; }
                var d = new Dictionary<string, object>();
                try
                {
                    var st = await Wapilot.Status(token, s.WaInstance);
                    string status = (st.Status ?? "").ToUpperInvariant();
                    d["live"] = st.Status ?? "";
                    if (WaAccount.Linked(status))
                    {
                        // the phone already linked as one of the store's extra numbers would answer every customer twice
                        if (!string.IsNullOrEmpty(st.Number) && st.Number != s.WaNumber && WaLines.IsOwn(c, s, st.Number))
                        {
                            try { await Wapilot.Logout(token, s.WaInstance); } catch (WaException) { }
                            d["linked"] = false; d["error"] = "الموبايل ده مربوط خلاص كرقم إضافي على متجرك. امسح الكود من موبايل الرقم الأساسي.";
                            Web.Json(res, 200, d); return;
                        }
                        d["linked"] = true;
                        if (!string.IsNullOrEmpty(st.Number) && st.Number != s.WaNumber)
                            using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaNumber=@n, WaStatus=NULL WHERE Id=@s", "@n", st.Number, "@s", s.Id)) cmd.ExecuteNonQuery();
                        WaAccount.StartFree(c, s, st.Number ?? s.WaNumber);   // the first number: the free days start now
                        MerchantHello.Fire(s.Id, "wa");                      // «مبروك الربط» from Sellybot's number, once (MerchantHello.cs)
                        d["number"] = st.Number ?? s.WaNumber ?? "";
                    }
                    else
                    {
                        d["linked"] = false;
                        if (WaAccount.Stopped(status) && Web.Allow("wa-start:" + s.Id, 6, TimeSpan.FromMinutes(10))) await Wapilot.Start(token, s.WaInstance);
                        var qi = await Wapilot.QrInfo(token, s.WaInstance);
                        d["qr"] = qi.Item1 ?? "";
                        d["pairing"] = qi.Item2;   // a linking code (action "pair") can still be typed in WhatsApp
                    }
                }
                catch (WaException ex)
                {
                    d["error"] = ex.Message;
                    if (Wapilot.NoSubscription(ex.Code)) WaAccount.TellAdmin(c, s, WaAccount.SubSubject, "(رسالة تلقائية) رقم ربط الواتساب اللي اتخصص لمتجري محتاج اشتراك من عندكم، فكود الربط مش بيظهر.");
                }
                Web.Json(res, 200, d);
                return;
            }
            if (action == "pair")
            {
                // linking with a code instead of the QR (the owner's phone can't scan a QR shown on its own screen):
                // {phone} -> {code, display, expiresIn, phone}, or {linked: true}. "qr" then says linked, as after a scan.
                if (!platformMode) { Web.Error(res, 400, "bad_action"); return; }
                var token = WaAccount.PlatformToken(c);
                if (token == null) { Web.Error(res, 400, "not_available", "الواتساب مش متاح دلوقتي، كلّم الدعم."); return; }
                var phone = WaChat.Phone(Web.Str(body, "phone", 40));
                if (phone == null) { Web.Error(res, 400, "bad_phone", "اكتب رقم الواتساب اللي هتربطه صح، مثلًا 01001234567."); return; }
                if (phone != s.WaNumber && WaLines.IsOwn(c, s, phone)) { Web.Error(res, 400, "same_number", "الرقم ده مربوط خلاص كرقم إضافي على متجرك. اكتب رقم الموبايل الأساسي."); return; }
                await PairReply(c, s, token, s.WaInstance, phone, "wa-pair:" + s.Id, res);
                return;
            }
            if (action == "unlink")
            {
                // logs the phone out of the number (to link a different phone); the number stays with the store
                if (!platformMode) { Web.Error(res, 400, "bad_action"); return; }
                try { await Wapilot.Logout(WaAccount.PlatformToken(c), s.WaInstance); }
                catch (WaException ex) { Web.Error(res, 400, "wapilot", ex.Message); return; }
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaNumber=NULL, WaStatus=NULL WHERE Id=@s", "@s", s.Id)) cmd.ExecuteNonQuery();
                Web.Json(res, 200, await State(c, req, Db.StoreById(c, s.Id)));
                return;
            }

            if (action == "enable")
            {
                object en; bool on = body.TryGetValue("enabled", out en) && en is bool && (bool)en;
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaEnabled=@e WHERE Id=@s", "@e", on, "@s", s.Id)) cmd.ExecuteNonQuery();
                Web.Json(res, 200, new { ok = true, enabled = on });
                return;
            }
            if (action == "test")
            {
                if (!Web.Allow("wa-test:" + s.Id, 6, TimeSpan.FromHours(1))) { Web.Error(res, 429, "rate_limited", "بعت رسايل تجربة كتير، استنى شوية."); return; }
                string phone = WaChat.Phone(Web.Str(body, "phone", 40));
                if (phone == null) { Web.Error(res, 400, "bad_phone", "ده مش رقم موبايل. اكتب رقم الموبايل اللي هتوصله الرسالة، كده: 01001234567 (أو بكود الدولة 201001234567)."); return; }
                string text = "✅ رسالة تجربة من " + s.Name + ": الواتساب مربوط بـ Sellybot. ابعت أي سؤال من رقم تاني والمساعد هيرد عليه.";
                var mine = WhatsAppBot.Save(c, s.Id, phone, false, text, null);   // so the echo (message.any) isn't taken for the owner typing
                try { await Wapilot.Send(WaAccount.Token(c, s), s.WaInstance, phone, text, null); }
                catch (WaException ex)
                {
                    if (mine.HasValue) using (var cmd = Db.Cmd(c, "DELETE FROM dbo.WaMessages WHERE Id=@id", "@id", mine.Value)) cmd.ExecuteNonQuery();
                    Web.Error(res, 400, "wapilot", ex.Message); return;
                }
                Web.Json(res, 200, new { ok = true });
                return;
            }
            if (action == "new-key")
            {
                if (platformMode) { Web.Error(res, 400, "bad_action"); return; }
                using (var cmd = Db.Cmd(c, "UPDATE dbo.Stores SET WaHookKey=@k WHERE Id=@s", "@k", WhatsAppBot.NewKey(), "@s", s.Id)) cmd.ExecuteNonQuery();
                Web.Json(res, 200, await State(c, req, Db.StoreById(c, s.Id)));
                return;
            }
            if (action == "disconnect")
            {
                // the extra numbers (WaLines.cs) lean on the main one: they go first
                if (WaLines.Extra(c, s.Id) > 0) { Web.Error(res, 400, "has_lines", "عندك أرقام واتساب إضافية مربوطة. شيلها الأول من «أرقام الواتساب والفريق»، وبعدين الغي ربط الرقم الأساسي."); return; }
                // on Sellybot's account the number is let go: our server deletes it, on Wapilot the phone is logged out first
                if (platformMode)
                    try { await Wapilot.Release(WaAccount.PlatformToken(c), s.WaInstance); }
                    catch (WaException ex) { if (ex.Status != 404) Log.Error(ex); }
                using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET WaInstance=NULL, WaToken=NULL, WaHookKey=NULL, WaNumber=NULL, WaStatus=NULL, WaEnabled=0, WaLastAt=NULL WHERE Id=@s;
                    DELETE FROM dbo.WaMessages WHERE StoreId=@s;", "@s", s.Id)) cmd.ExecuteNonQuery();
                Web.Json(res, 200, new { ok = true });
                return;
            }
            Web.Error(res, 400, "bad_action");
        }

        static string Want(SqlConnection c, StoreInfo s)
        {
            try { var sh = Shops.ByStore(c, s.Id); return sh == null ? "" : ShopJson.Str(ShopJson.At(ShopJson.Sub(sh.Settings, "contact"), "wa")) ?? ""; }
            catch (Exception ex) { Log.Error(ex); return ""; }
        }
        internal static async Task<Dictionary<string, object>> State(SqlConnection c, HttpRequest req, StoreInfo s)
        {
            bool on = !string.IsNullOrEmpty(s.WaInstance), platform = WaAccount.IsPlatform(s);
            var d = new Dictionary<string, object> { { "connected", on }, { "mode", on ? (platform ? "platform" : "own") : "" } };
            // the number to link before one is: the store's own WhatsApp from «متجري» (a merchant's second store has its own there, while
            // the owner's phone is the main store's), and the merchant's stores with the number each one answers on (ShopBrands.Channels)
            d["want"] = Want(c, s); d["stores"] = ShopBrands.Channels(c, s);
            // WhatsApp is off (no running plan, the free days over): the dashboard shows the plans' card instead of the link button
            var svc = WaAccount.ServiceJson(c, s);
            d["service"] = svc;
            if (!(bool)svc["on"])
            {
                // a plan with WhatsApp inside («الاقتصادية») that ended: renewing the plan brings WhatsApp back; else any plan does ("addon": the card with no plan of its own)
                var mine = s.PlanId.HasValue && Billing.Expired(s) && Billing.PlanHasWa(s.PlanId) ? Billing.Plan(c, s.PlanId.Value) : null;
                d["upsell"] = mine != null && mine.IsActive ? PlanGate.OfferJson(c, s, mine) : new Dictionary<string, object>(svc) { { "addon", true } };
            }
            if (!on)
            {
                // can the owner just scan a QR (Sellybot's account)?
                d["platformAvailable"] = WaAccount.PlatformToken(c) != null;
                d["platformBlocked"] = WaAccount.CanAutoAssign(c, s) ?? "";
                return d;
            }
            d["instance"] = s.WaInstance; d["number"] = s.WaNumber ?? ""; d["enabled"] = s.WaEnabled;
            d["relink"] = WaBridge.NeedsQr(s.WaStatus);   // the phone removed the linked device: one button shows a new QR
            d["status"] = s.WaStatus ?? ""; d["lastAt"] = s.WaLastAt.HasValue ? s.WaLastAt.Value.ToString("o") : "";
            if (!platform) d["webhookUrl"] = HookUrl(req, s);
            d["pauseMin"] = s.QuietMin;
            using (var cmd = Db.Cmd(c, @"SELECT COUNT(DISTINCT ChatId), ISNULL(SUM(CASE WHEN FromCustomer=0 AND MsgId IS NULL THEN 1 ELSE 0 END),0),
                    (SELECT MAX(CreatedAt) FROM dbo.WaMessages WHERE StoreId=@s AND FromCustomer=1)
                FROM dbo.WaMessages WHERE StoreId=@s AND CreatedAt > DATEADD(DAY,-30,SYSUTCDATETIME())", "@s", s.Id))
            using (var r = cmd.ExecuteReader())
            {
                r.Read();
                d["chats30"] = Convert.ToInt32(r[0]); d["replies30"] = Convert.ToInt32(r[1]);
                d["lastIncoming"] = r[2] == DBNull.Value ? "" : DateTime.SpecifyKind((DateTime)r[2], DateTimeKind.Utc).ToString("o");
            }
            // live state from Wapilot (is the phone still linked?), also while the service is off
            try
            {
                var token = WaAccount.Token(c, s);
                var st = token == null ? null : await Wapilot.Status(token, s.WaInstance);
                d["live"] = st == null ? "" : st.Status; if (st != null && !string.IsNullOrEmpty(st.Number)) d["number"] = st.Number;
                d["linked"] = st != null && WaAccount.Linked((st.Status ?? "").ToUpperInvariant());
            }
            catch (WaException ex) { d["live"] = ""; d["liveError"] = ex.Message; }
            return d;
        }
    }

    // api/wa-admin.ashx — super admin «سيرفر الواتساب»: our own server's address and secret (?action=bridge, «جرّب الاتصال» = bridge-test),
    // its health, and which number belongs to which store. With WaProvider = "wapilot" the old Wapilot token / webhook actions work as before.
    // Sellybot's own number (2026-11-29): GET ?action=site = its state; POST ?action=site {do: link|qr|pair|unlink|enable|test|disconnect, ...}
    // runs the owner's own action (WhatsAppHandler.Act) on the store SiteBot.cs runs, which nobody signs in to.
    public class WhatsAppAdminHandler : HttpTaskAsyncHandler
    {
        public override bool IsReusable { get { return true; } }

        public override async Task ProcessRequestAsync(HttpContext ctx)
        {
            var req = ctx.Request; var res = ctx.Response;
            res.Cache.SetCacheability(HttpCacheability.NoCache);
            if (!Db.Configured) { Web.Error(res, 503, "not_configured"); return; }
            try
            {
                using (var c = Db.Open())
                {
                    var adminId = AdminAuth.Valid(ctx, c);
                    bool ok = false;
                    ok = adminId.HasValue;
                    if (!ok) { Web.Error(res, 401, "not_logged_in"); return; }

                    string action = (req.QueryString["action"] ?? "").ToLowerInvariant();
                    if (req.HttpMethod == "GET")
                    {
                        // «📜 سجل الفك» (WaUnlinks.cs): 10 a page; and the dialog before «فك»: what the owner will be told, and to which number
                        if (action == "history") { Web.Json(res, 200, WaUnlinks.History(c, QInt(req, "page", 1), req.QueryString["k"], req.QueryString["q"])); return; }
                        if (action == "unlink-preview") { Web.Json(res, 200, WaUnlinks.Preview(c, (req.QueryString["instance"] ?? "").Trim())); return; }
                        Web.Json(res, 200, action == "site" ? await SiteState(c, req) : await State(c, req));
                        return;
                    }
                    if (req.HttpMethod != "POST" || !Web.CsrfOk(req)) { Web.Error(res, 400, "bad_request"); return; }
                    var b = Web.Body(req, 4000);

                    if (action == "site")
                    {
                        var site = Db.StoreBySlug(c, SiteBot.Slug);
                        if (site == null) { Web.Error(res, 400, "no_site", "متجر Sellybot لسه مااتعملش (بيتعمل لوحده أول ما الموقع يفتح)."); return; }
                        string what = (Web.Str(b, "do", 20) ?? "").ToLowerInvariant();
                        // Sellybot's number is always one of our server's: its own Wapilot account ("connect", "new-key") isn't offered here
                        if (Array.IndexOf(SiteActions, what) < 0) { Web.Error(res, 400, "bad_action"); return; }
                        await WhatsAppHandler.Act(c, req, res, site, what, b);
                        return;
                    }

                    // ---------- our own WhatsApp server (WaBridge.cs) ----------
                    if (action == "bridge")
                    {
                        string url = WaBridge.CleanUrl(Web.Str(b, "url", 300)), secret = (Web.Str(b, "secret", 300) ?? "").Trim();
                        if (url == null) { Web.Error(res, 400, "bad_url", "العنوان مش مظبوط. اكتبه كده: https://wa.sellybot.online"); return; }
                        if (secret.Length == 0) secret = WaBridge.Secret(c) ?? "";   // changing only the address keeps the saved secret
                        if (!WaBridge.GoodSecret(secret)) { Web.Error(res, 400, "bad_secret", "المفتاح مش مظبوط: لازم يكون من 32 حرف أو أكتر (حروف إنجليزي وأرقام و - و _)، من غير مسافات."); return; }
                        Billing.Set(c, "WaBridgeUrl", url);
                        Billing.Set(c, "WaBridgeSecret", Secrets.Protect(secret));
                        var d = await State(c, req);
                        d["test"] = await WaBridge.Test(url, secret);
                        Web.Json(res, 200, d);
                        return;
                    }
                    if (action == "bridge-test")
                    {
                        var secret = WaBridge.Secret(c);
                        if (secret == null) { Web.Error(res, 400, "no_secret", "احفظ مفتاح السيرفر الأول."); return; }
                        var d = await State(c, req);
                        d["test"] = await WaBridge.Test(WaBridge.Url(c), secret);
                        Web.Json(res, 200, d);
                        return;
                    }
                    // the second server (WaBridge.cs, 2026-12-13): its address, and a secret only when it isn't the first one's. An empty
                    // address takes it out, unless stores still hold numbers on it
                    if (action == "bridge2")
                    {
                        string raw = (Web.Str(b, "url", 300) ?? "").Trim(), secret = (Web.Str(b, "secret", 300) ?? "").Trim();
                        if (raw.Length == 0)
                        {
                            int on;
                            using (var cmd = Db.Cmd(c, "SELECT (SELECT COUNT(*) FROM dbo.Stores WHERE WaInstance LIKE @p) + (SELECT COUNT(*) FROM dbo.WaLines WHERE Instance LIKE @p)", "@p", WaBridge.SecondPrefix + "%")) on = (int)cmd.ExecuteScalar();
                            if (on > 0) { Web.Error(res, 400, "in_use", "فيه " + on + " رقم مع متاجر على السيرفر التاني. فكّهم الأول، وبعدين تقدر تشيله."); return; }
                            Billing.Set(c, "WaBridgeUrl2", ""); Billing.Set(c, "WaBridgeSecret2", "");
                            Web.Json(res, 200, await State(c, req));
                            return;
                        }
                        var url = WaBridge.CleanUrl(raw);
                        if (url == null) { Web.Error(res, 400, "bad_url", "العنوان مش مظبوط. اكتبه كده: https://wa2.sellybot.online"); return; }
                        if (string.Equals(url, WaBridge.Url(c), StringComparison.OrdinalIgnoreCase)) { Web.Error(res, 400, "same_url", "ده نفس عنوان السيرفر الأول. اكتب عنوان السيرفر التاني."); return; }
                        var first = WaBridge.Secret(c);
                        if (first == null) { Web.Error(res, 400, "no_secret", "احفظ عنوان السيرفر الأول ومفتاحه الأول."); return; }
                        if (secret.Length > 0 && !WaBridge.GoodSecret(secret)) { Web.Error(res, 400, "bad_secret", "المفتاح مش مظبوط: لازم يكون من 32 حرف أو أكتر (حروف إنجليزي وأرقام و - و _)، من غير مسافات."); return; }
                        Billing.Set(c, "WaBridgeUrl2", url);
                        if (secret.Length > 0) Billing.Set(c, "WaBridgeSecret2", secret == first ? "" : Secrets.Protect(secret));   // the first one's again = none of its own
                        var d = await State(c, req);
                        d["test2"] = await WaBridge.Test(url, WaBridge.Secret2(c));
                        Web.Json(res, 200, d);
                        return;
                    }
                    if (action == "bridge2-test")
                    {
                        string u2 = WaBridge.Url2(c), s2 = WaBridge.Secret2(c);
                        if (u2 == null || s2 == null) { Web.Error(res, 400, "no_second", "احفظ عنوان السيرفر التاني الأول."); return; }
                        var d = await State(c, req);
                        d["test2"] = await WaBridge.Test(u2, s2);
                        Web.Json(res, 200, d);
                        return;
                    }
                    if (action == "token")
                    {
                        string token = (Web.Str(b, "token", 600) ?? "").Trim();
                        if (token.Length < 10 || token.Contains(" ")) { Web.Error(res, 400, "bad_token", "الـ API token مش مظبوط. انسخه زي ما هو من Wapilot (API tokens)."); return; }
                        try { await Wapilot.Instances(token); }
                        catch (WaException ex) { Web.Error(res, 400, "wapilot", ex.Message); return; }
                        Billing.Set(c, "WaPlatformToken", Secrets.Protect(token));
                        WaAccount.PlatformHookKey(c, true);
                        Web.Json(res, 200, await State(c, req));
                        return;
                    }
                    if (action == "settings")
                    {
                        var mode = (Web.Str(b, "autoAssign", 10) ?? "").ToLowerInvariant();
                        var multi = Web.Str(b, "multiPrice", 12);   // each number's month when a store has more than one (WaLines.cs)
                        if (mode.Length == 0 && multi == null) { Web.Error(res, 400, "bad_request"); return; }
                        if (multi != null)
                        {
                            decimal mp = Billing.Dec(ShopifyAdmin.ToLatinDigits(multi).Trim(), -1);
                            if (mp < 1 || mp > 100000) { Web.Error(res, 400, "bad_price", "اكتب سعر الرقم في الشهر لما يبقى عند المتجر أكتر من رقم، رقم أكبر من صفر."); return; }
                            Billing.Set(c, "WaMultiPrice", Math.Round(mp, 0).ToString(System.Globalization.CultureInfo.InvariantCulture));
                        }
                        if (mode.Length > 0)
                        {
                            if (mode != "paid" && mode != "off") { Web.Error(res, 400, "bad_request"); return; }
                            Billing.Set(c, "WaAutoAssign", mode);
                        }
                        if (multi != null) SiteBot.Ensure(c);   // what سيلّي says about an extra number follows the price
                        Web.Json(res, 200, await State(c, req));
                        return;
                    }
                    if (action == "reserve")
                    {
                        var inst = (Web.Str(b, "instance", 150) ?? "").Trim();
                        object on; bool reserve = b.TryGetValue("reserved", out on) && on is bool && (bool)on;
                        if (inst.Length == 0) { Web.Error(res, 400, "bad_request"); return; }
                        var set = WaAccount.Reserved(c);
                        if (reserve) set.Add(inst); else set.Remove(inst);
                        Billing.Set(c, "WaReserved", string.Join(",", set));
                        Web.Json(res, 200, await State(c, req));
                        return;
                    }
                    if (action == "new-key")
                    {
                        Billing.Set(c, "WaPlatformHookKey", WhatsAppBot.NewKey());
                        Web.Json(res, 200, await State(c, req));
                        return;
                    }

                    var token2 = WaAccount.PlatformToken(c);
                    if (token2 == null) { Web.Error(res, 400, "no_token", WaBridge.On(c) ? "احفظ عنوان سيرفر الواتساب ومفتاحه الأول." : "حط الـ API token بتاع حساب Wapilot الأول."); return; }

                    if (action == "delete")
                    {
                        // a number on our server that no store holds (left over after a store let it go): deleted from the server
                        var inst = (Web.Str(b, "instance", 150) ?? "").Trim();
                        if (inst.Length == 0 || !WaBridge.Is(token2)) { Web.Error(res, 400, "bad_request"); return; }
                        if (WaLines.Taken(c).Contains(inst)) { Web.Error(res, 400, "taken", "الرقم ده مع متجر. فكّه من المتجر الأول."); return; }
                        try { await WaBridge.Delete(token2, inst); } catch (WaException ex) { Web.Error(res, 400, "bridge", ex.Message); return; }
                        Web.Json(res, 200, await State(c, req));
                        return;
                    }

                    if (action == "assign")
                    {
                        var inst = (Web.Str(b, "instance", 150) ?? "").Trim();
                        var storeId = Web.Int(b, "storeId");
                        var s = storeId.HasValue ? Db.StoreById(c, storeId.Value) : null;
                        if (inst.Length == 0 || s == null) { Web.Error(res, 400, "bad_request"); return; }
                        List<Wapilot.Instance> all;
                        try { all = await Wapilot.Instances(token2); }
                        catch (WaException ex) { Web.Error(res, 400, "wapilot", ex.Message); return; }
                        var i = all.FirstOrDefault(x => string.Equals(x.Id, inst, StringComparison.OrdinalIgnoreCase));
                        if (i == null) { Web.Error(res, 400, "not_found", WaBridge.Is(token2) ? "الرقم ده مش موجود على سيرفر الواتساب." : "الرقم ده مش موجود على حساب Wapilot."); return; }
                        bool linked = WaAccount.Linked((i.Status ?? "").ToUpperInvariant());
                        // extra: to the store's oldest extra number still waiting for one (WaLines.cs), not its main number
                        object ex0; bool extra = b.TryGetValue("extra", out ex0) && ex0 is bool && (bool)ex0;
                        if (extra)
                        {
                            int n;
                            using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET WaInstance=NULL, WaToken=NULL, WaHookKey=NULL, WaNumber=NULL, WaStatus=NULL, WaEnabled=0, WaLastAt=NULL WHERE WaInstance=@i;
                                UPDATE dbo.WaLines SET Instance=NULL, Number=NULL, Status=NULL WHERE Instance=@i;
                                UPDATE dbo.WaLines SET Instance=@i, Number=@n, Status=NULL WHERE Id = (SELECT TOP 1 Id FROM dbo.WaLines WHERE StoreId=@s AND Instance IS NULL ORDER BY Id);",
                                "@i", i.Id, "@n", linked ? i.Number : null, "@s", s.Id)) n = cmd.ExecuteNonQuery();
                            if (WaAccount.Stopped((i.Status ?? "").ToUpperInvariant())) try { await Wapilot.Start(token2, i.Id); } catch (WaException e2) { Log.Error(e2); }
                            Web.Json(res, 200, await State(c, req));
                            return;
                        }
                        // the number leaves whichever store had it (as its main number or an extra one); the store leaves whatever it had (incl. its own Wapilot account)
                        using (var cmd = Db.Cmd(c, @"UPDATE dbo.WaLines SET Instance=NULL, Number=NULL, Status=NULL WHERE Instance=@i;
                            UPDATE dbo.Stores SET WaInstance=NULL, WaToken=NULL, WaHookKey=NULL, WaNumber=NULL, WaStatus=NULL, WaEnabled=0, WaLastAt=NULL WHERE WaInstance=@i AND Id<>@s;
                            UPDATE dbo.Stores SET WaInstance=@i, WaToken=NULL, WaHookKey=NULL, WaNumber=@n, WaStatus=NULL, WaEnabled=1 WHERE Id=@s;",
                            "@i", i.Id, "@n", linked ? i.Number : null, "@s", s.Id)) cmd.ExecuteNonQuery();
                        if (WaAccount.Stopped((i.Status ?? "").ToUpperInvariant())) try { await Wapilot.Start(token2, i.Id); } catch (WaException ex) { Log.Error(ex); }
                        Web.Json(res, 200, await State(c, req));
                        return;
                    }
                    if (action == "unassign")
                    {
                        var inst = (Web.Str(b, "instance", 150) ?? "").Trim();
                        object lo; bool logout = b.TryGetValue("logout", out lo) && lo is bool && (bool)lo;
                        if (inst.Length == 0) { Web.Error(res, 400, "bad_request"); return; }
                        // tell (the user, 2026-12-04): the owner hears of it on WhatsApp from Sellybot's number; an app that doesn't say means yes
                        object tl; bool tell = !(b.TryGetValue("tell", out tl) && tl is bool && !(bool)tl);
                        var holders = WaUnlinks.Holders(c, inst);   // read before the number leaves them: «📜 سجل الفك» keeps who had it
                        using (var cmd = Db.Cmd(c, @"UPDATE dbo.Stores SET WaInstance=NULL, WaNumber=NULL, WaStatus=NULL, WaEnabled=0, WaLastAt=NULL WHERE WaInstance=@i AND WaToken IS NULL;
                            UPDATE dbo.WaLines SET Instance=NULL, Number=NULL, Status=NULL WHERE Instance=@i;", "@i", inst)) cmd.ExecuteNonQuery();
                        // logout: on our server the number is deleted (nobody else would use it), on Wapilot the phone is logged out
                        string releaseWhy = null;
                        if (logout) try { await Wapilot.Release(token2, inst); } catch (WaException ex) { if (ex.Status != 404) releaseWhy = ex.Message; }
                        var told = WaUnlinks.Record(c, holders, inst, logout && releaseWhy == null, adminId, tell);
                        if (releaseWhy != null) { Web.Error(res, 400, "wapilot", "الرقم اتشال من المتجر، بس ماتحذفش من السيرفر: " + releaseWhy); return; }
                        var d = await State(c, req);
                        d["told"] = told;
                        Web.Json(res, 200, d);
                        return;
                    }
                    if (action == "unlink-resend")
                    {
                        var id = Web.Int(b, "id");
                        if (!id.HasValue) { Web.Error(res, 400, "bad_request"); return; }
                        var why = WaUnlinks.Resend(c, id.Value);
                        if (why != null) { Web.Error(res, 400, "cant_send", why); return; }
                        Web.Json(res, 200, new Dictionary<string, object> { { "ok", true } });
                        return;
                    }
                    Web.Error(res, 400, "bad_action");
                }
            }
            catch (BadRequestException ex) { Web.Error(res, 400, "bad_request", ex.Message); }
            catch (Exception ex) { Log.Error(ex); Web.Error(res, 500, "server_error", "حصلت مشكلة، جرّب تاني."); }
        }

        static readonly string[] SiteActions = { "link", "qr", "pair", "unlink", "enable", "test", "disconnect" };

        // Sellybot's own number: the owner's state of it (WhatsAppHandler.State), and whether the owners' codes go out from it
        // (StoreApp / ShopStaff send password and staff codes from the store named by OwnerCodeFrom / StaffCodeFrom, "sellybot" by default)
        static async Task<Dictionary<string, object>> SiteState(SqlConnection c, HttpRequest req)
        {
            var site = Db.StoreBySlug(c, SiteBot.Slug);
            if (site == null) return new Dictionary<string, object> { { "site", false } };
            var d = await WhatsAppHandler.State(c, req, site);
            d["site"] = true;
            d["bridgeReady"] = WaAccount.PlatformToken(c) != null;
            string codesFrom = Web.Setting("OwnerCodeFrom", Web.Setting("StaffCodeFrom", SiteBot.Slug)) ?? "";
            d["codes"] = string.Equals(codesFrom, SiteBot.Slug, StringComparison.OrdinalIgnoreCase);
            d["canSend"] = WaNotify.CantSend(c, site) == null;
            return d;
        }

        static async Task<Dictionary<string, object>> State(SqlConnection c, HttpRequest req)
        {
            var token = WaAccount.PlatformToken(c);
            bool bridge = WaBridge.On(c);
            var d = new Dictionary<string, object> { { "tokenSet", token != null }, { "autoAssign", WaAccount.AutoAssign(c) }, { "provider", bridge ? "bridge" : "wapilot" },
                { "multiPrice", WaLines.MultiPrice(c) }, { "days", WaAccount.ServiceDays }, { "freeDays", WaAccount.FreeDays(c) } };
            // every store, for the "assign to" list, with what it uses now and until when its WhatsApp service runs
            var stores = new List<Dictionary<string, object>>();
            var byInstance = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
            using (var cmd = Db.Cmd(c, "SELECT Id, Slug, Name, WaInstance, WaNumber, CASE WHEN WaToken IS NULL THEN 0 ELSE 1 END AS Own, PlanId, PlanEndsAt, NextPlanId, ISNULL(NextDays,0) AS NextDays, WaUntil, WaFreeUntil, IsAdmin FROM dbo.Stores ORDER BY Name"))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    var until = r["WaUntil"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["WaUntil"], DateTimeKind.Utc);
                    // a running plan that includes WhatsApp («الاقتصادية») has the service through the plan, until the plan ends; one paid
                    // and waiting after a higher plan too, until the waiting one ends (Billing.WaInPlan)
                    var planEnds = r["PlanEndsAt"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["PlanEndsAt"], DateTimeKind.Utc);
                    if (planEnds.HasValue && planEnds.Value > DateTime.UtcNow && !Billing.PlanHasWa(r["PlanId"] as int?) && Billing.PlanHasWa(r["NextPlanId"] as int?))
                        planEnds = planEnds.Value.AddDays(Convert.ToInt32(r["NextDays"]));
                    else if (!Billing.PlanHasWa(r["PlanId"] as int?)) planEnds = null;
                    if (planEnds.HasValue && planEnds.Value > DateTime.UtcNow && (!until.HasValue || planEnds.Value > until.Value)) until = planEnds;
                    // the free WhatsApp days count too (WaAccount.InFree): «خدمته خلصت» only once they're over as well (2026-12-04)
                    var freeEnds = r["WaFreeUntil"] == DBNull.Value ? (DateTime?)null : DateTime.SpecifyKind((DateTime)r["WaFreeUntil"], DateTimeKind.Utc);
                    bool inFree = freeEnds.HasValue && freeEnds.Value > DateTime.UtcNow && (!until.HasValue || freeEnds.Value > until.Value);
                    bool inPlan = planEnds.HasValue && planEnds.Value > DateTime.UtcNow;
                    // never had it in any way and no number linked yet: its free days are still to take, from the first number it links
                    // (WaAccount.FreeAvail, the same as WaAccount.HasService). Not «خدمته خلصت» (the user, 2026-12-07: a store made that day showed it)
                    bool freeAvail = !(bool)r["IsAdmin"] && !freeEnds.HasValue && r["WaUntil"] == DBNull.Value && !inPlan && string.IsNullOrEmpty(r["WaNumber"] as string);
                    // the latest end, the free days' too once they're over (WaAccount.Until): «خلصت يوم ...» says when
                    if (freeEnds.HasValue && (!until.HasValue || freeEnds.Value > until.Value)) until = freeEnds;
                    var st = new Dictionary<string, object> {
                        { "id", (int)r["Id"] }, { "slug", (string)r["Slug"] }, { "name", (string)r["Name"] },
                        { "instance", r["WaInstance"] as string ?? "" }, { "own", Convert.ToInt32(r["Own"]) == 1 && r["WaInstance"] != DBNull.Value },
                        { "paid", r["PlanId"] != DBNull.Value && r["PlanEndsAt"] != DBNull.Value && (DateTime)r["PlanEndsAt"] >= DateTime.UtcNow },
                        { "service", (bool)r["IsAdmin"] || (until.HasValue && until.Value > DateTime.UtcNow) || freeAvail }, { "always", (bool)r["IsAdmin"] },
                        { "waUntil", until.HasValue ? until.Value.ToString("o") : "" }, { "free", inFree }, { "freeAvail", freeAvail } };
                    stores.Add(st);
                    if (r["WaInstance"] != DBNull.Value && Convert.ToInt32(r["Own"]) == 0) byInstance[(string)r["WaInstance"]] = st;
                }
            d["stores"] = stores;
            // a store's extra numbers (WaLines.cs): which instance is whose, and how many each store pays for
            var lineCount = new Dictionary<int, int>();
            using (var cmd = Db.Cmd(c, "SELECT l.Id, l.StoreId, l.Instance, s.Name FROM dbo.WaLines l JOIN dbo.Stores s ON s.Id = l.StoreId ORDER BY l.StoreId, l.Id"))
            using (var r = cmd.ExecuteReader())
                while (r.Read())
                {
                    int sid = (int)r["StoreId"]; int k; lineCount.TryGetValue(sid, out k); lineCount[sid] = ++k;
                    var st = stores.FirstOrDefault(x => (int)x["id"] == sid);
                    if (st == null || r["Instance"] == DBNull.Value) continue;
                    // a copy of the store's row with this number's own name (set by index: the copy has "name" already)
                    var ln = new Dictionary<string, object>(st); ln["name"] = (string)r["Name"] + " (رقم إضافي " + (k + 1) + ")"; ln["line"] = (int)r["Id"];
                    byInstance[(string)r["Instance"]] = ln;
                }
            foreach (var st in stores) { int k; lineCount.TryGetValue((int)st["id"], out k); st["extra"] = k; }
            if (bridge) d["bridge"] = new Dictionary<string, object> { { "url", WaBridge.Url(c) }, { "secretSet", token != null }, { "watch", WaBridge.WatchJson(c) },
                { "url2", WaBridge.Url2(c) ?? "" }, { "ownSecret2", WaBridge.OwnSecret2(c) } };   // the second server (its state: watch.second)
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*) FROM dbo.WaUnlinks")) d["unlinks"] = (int)cmd.ExecuteScalar();   // «📜 سجل الفك»'s tab
            if (token == null) return d;
            if (!bridge) d["webhookUrl"] = WaAccount.PlatformHookUrl(req, c);
            // tickets from owners who found no free number (for their main number, or an extra one): 10 a page from the server (the
            // user's rule for admin lists, 2026-12-13), its own page (?wpage=: page/f/q are the numbers')
            string wFrom = @" FROM dbo.Tickets t JOIN dbo.Stores s ON s.Id=t.StoreId
                WHERE t.Status<>'closed' AND ((t.Subject=@sub AND s.WaInstance IS NULL)
                  OR (t.Subject=@sub2 AND EXISTS (SELECT 1 FROM dbo.WaLines l WHERE l.StoreId = s.Id AND l.Instance IS NULL)))";
            int wTotal, wPages, wPage;
            using (var cmd = Db.Cmd(c, "SELECT COUNT(*)" + wFrom, "@sub", WaAccount.AskSubject, "@sub2", WaLines.AskSubject)) wTotal = (int)cmd.ExecuteScalar();
            wPage = AdminPage.Fit(QInt(req, "wpage", 1), wTotal, out wPages);
            AdminPage.Put(d, "waiting", wPage, wPages, wTotal);
            using (var cmd = Db.Cmd(c, "SELECT t.Id, t.StoreId, s.Name, t.CreatedAt, t.Subject" + wFrom + " ORDER BY t.Id OFFSET @o ROWS FETCH NEXT @n ROWS ONLY",
                "@sub", WaAccount.AskSubject, "@sub2", WaLines.AskSubject, "@o", (wPage - 1) * AdminPage.Per, "@n", AdminPage.Per))
            using (var r = cmd.ExecuteReader())
            {
                var waiting = new List<Dictionary<string, object>>();
                while (r.Read()) waiting.Add(new Dictionary<string, object> { { "ticketId", (int)r[0] }, { "storeId", (int)r[1] }, { "store", (string)r[2] },
                    { "at", DateTime.SpecifyKind((DateTime)r[3], DateTimeKind.Utc).ToString("o") }, { "extra", (string)r[4] == WaLines.AskSubject } });
                d["waiting"] = waiting;
            }
            try
            {
                var reserved = WaAccount.Reserved(c);
                // two servers: one that doesn't answer is named in "warn", the other's numbers still show
                List<Wapilot.Instance> got;
                if (WaBridge.Is(token)) { var soft = await WaBridge.InstancesSoft(token); got = soft.Numbers; if (soft.Error != null) d["warn"] = soft.Error; }
                else got = await Wapilot.Instances(token);
                var all = got.Select(i =>
                {
                    Dictionary<string, object> st; byInstance.TryGetValue(i.Id, out st);
                    return new Dictionary<string, object> {
                        { "id", i.Id }, { "name", i.Name }, { "status", i.Status ?? "" }, { "number", i.Number ?? "" }, { "server", WaBridge.OnSecond(i.Id) ? 2 : 1 },
                        { "linked", WaAccount.Linked((i.Status ?? "").ToUpperInvariant()) }, { "reserved", reserved.Contains(i.Id) },
                        { "storeId", st == null ? (object)null : st["id"] }, { "store", st == null ? "" : st["name"] },
                        { "line", st != null && st.ContainsKey("line") ? st["line"] : null },   // one of the store's extra numbers (WaLines.cs)
                        // the store's WhatsApp service: a number whose store stopped paying can go back to the pool (or not be renewed on Wapilot)
                        { "service", st == null ? (object)null : st["service"] }, { "always", st != null && (bool)st["always"] }, { "waUntil", st == null ? "" : st["waUntil"] },
                        { "free", st != null && (bool)st["free"] }, { "freeAvail", st != null && (bool)st["freeAvail"] } };
                }).ToList();
                Page(d, all, req);
            }
            catch (WaException ex) { d["instances"] = new List<object>(); d["error"] = ex.Message; Page(d, new List<Dictionary<string, object>>(), req); }
            return d;
        }

        // «الأرقام على السيرفر» (the user, 2026-12-04: «لازم يبقى فيه paggination 10 items server side»): which kind (f), a store's
        // name / number / id (q), and the page; the counts of each kind for the filter's buttons (with the search, without the kind)
        public const int PerPage = 10;
        static readonly string[] Kinds = { "all", "linked", "waiting", "lost", "ended", "nostore" };
        static string KindOf(Dictionary<string, object> i)
        {
            var st = ((string)i["status"] ?? "").ToUpperInvariant();
            if (i["storeId"] != null && Equals(i["service"], false)) return "ended";
            if (i["storeId"] == null) return "nostore";
            if (WaAccount.Linked(st)) return "linked";
            if (st == "LOGGED_OUT" || st == "FAILED") return "lost";
            return "waiting";
        }
        static void Page(Dictionary<string, object> d, List<Dictionary<string, object>> all, HttpRequest req)
        {
            string f = (req.QueryString["f"] ?? "all").ToLowerInvariant(), q = (req.QueryString["q"] ?? "").Trim().ToLowerInvariant();
            if (Array.IndexOf(Kinds, f) < 0) f = "all";
            string qd = WaChat.Digits(q) ?? "";
            var found = all.Where(i => q.Length == 0 || ((string)i["store"] ?? "").ToLowerInvariant().Contains(q) || ((string)i["id"] ?? "").ToLowerInvariant().Contains(q)
                || (qd.Length >= 4 && ((string)i["number"] ?? "").Contains(qd.StartsWith("0") ? qd.Substring(1) : qd))).ToList();
            var counts = Kinds.ToDictionary(k => k, k => (object)(k == "all" ? found.Count : found.Count(i => KindOf(i) == k)));
            var list = f == "all" ? found : found.Where(i => KindOf(i) == f).ToList();
            int pages = Math.Max(1, (list.Count + PerPage - 1) / PerPage), page = Math.Max(1, Math.Min(QInt(req, "page", 1), pages));
            d["instances"] = list.Skip((page - 1) * PerPage).Take(PerPage).ToList();
            d["total"] = list.Count; d["all"] = all.Count; d["page"] = page; d["pages"] = pages; d["perPage"] = PerPage; d["f"] = f; d["counts"] = counts;
        }
        static int QInt(HttpRequest req, string name, int dflt) { int v; return int.TryParse(req.QueryString[name], out v) ? v : dflt; }
    }
}
