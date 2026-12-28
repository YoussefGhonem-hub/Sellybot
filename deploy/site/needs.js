/* «زباين محتاجينك» (Needs.cs, api/needs.ashx): every customer the assistant handed to the store, newest first, 10 a page.
   One row per customer (the latest time, with how many times), «مستنيين» / «اتحلّت» / «الكل», search, «افتح المحادثة», «✓ خلصت».
   dashboard.html loads this file when the page opens: SbNeeds.open(root, ctx, focus)
   ctx: { api, fmt, esc, toast, pg (pgDraw), ago, go, hasF, openLock, locks(), badge(n), crOpen } · focus: a handoff id (the 🔔, the WhatsApp alert) */
(function () {
  "use strict";
  var API = "api/needs.ashx", C, R, st = { page: 1, f: "waiting", q: "", focus: 0 }, busy = false, css = false, qT = 0, last = null;
  var CH = {   // name, colour, a line icon
    wa: ["واتساب", "#1fa855", '<path d="M5 4h4l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v4a2 2 0 0 1-2 2A16 16 0 0 1 3 6a2 2 0 0 1 2-2"/>'],
    fb: ["ماسنجر", "#0a7cff", '<path d="M20.5 14.5a2 2 0 0 1-2 2H8l-4.5 4V5.5a2 2 0 0 1 2-2h13a2 2 0 0 1 2 2z"/>'],
    ig: ["إنستجرام", "#c13584", '<rect x="3.5" y="3.5" width="17" height="17" rx="5"/><circle cx="12" cy="12" r="4"/>'],
    tg: ["تيليجرام", "#1d8fc9", '<path d="M21 4 3 11l6 2 2 6 3-4 5 4z"/>'],
    web: ["شات الموقع", "#c8582b", '<circle cx="12" cy="12" r="8.5"/><path d="M3.5 12h17M12 3.5c2.3 2.4 3.5 5.2 3.5 8.5s-1.2 6.1-3.5 8.5c-2.3-2.4-3.5-5.2-3.5-8.5s1.2-6.1 3.5-8.5z"/>'] };
  var HOW = { button: "دوست «خلصت»", reply: "اترد عليه في المحادثة", chat: "المحادثة اتقفلت في «محادثاتي»", old: "قديم" };
  function e(t) { return C.esc(t); }
  function local(p) { p = String(p || ""); return p.length === 12 && p.indexOf("20") === 0 ? "0" + p.slice(2) : p ? "+" + p : ""; }
  function qs() { return "page=" + st.page + "&f=" + st.f + "&q=" + encodeURIComponent(st.q) + (st.focus ? "&focus=" + st.focus : ""); }
  function style() {
    if (css) return; css = true;
    var s = document.createElement("style");
    s.textContent =
      ".nd-sw{display:flex;gap:12px;align-items:flex-start;border:1px solid var(--line);border-radius:14px;background:var(--card);padding:14px;margin:0 0 14px}" +
      ".nd-sw.off{border-color:rgba(232,119,74,.45);background:linear-gradient(0deg,rgba(232,119,74,.06),rgba(232,119,74,.06)),var(--card)}" +
      ".nd-sw .tx{flex:1;min-width:0;font-size:13.5px;line-height:1.7}.nd-sw .tx b{display:block;font-size:15px;margin-bottom:2px}" +
      ".nd-sw .tx .wr{color:var(--err);font-weight:600;margin-top:4px}.nd-sw .tx a{cursor:pointer}" +
      ".nd-bar{display:flex;gap:10px;flex-wrap:wrap;align-items:center;margin:0 0 14px}" +
      ".nd-q{position:relative;flex:1 1 260px;min-width:0;margin:0}.nd-q svg{position:absolute;inset-inline-start:14px;top:50%;transform:translateY(-50%);width:18px;height:18px;color:var(--muted);pointer-events:none}" +
      ".nd-q input{width:100%;height:46px;border:1px solid var(--line);border-radius:14px;padding:0 44px 0 14px;background:var(--card);color:var(--ink);font:inherit;font-size:15px;outline:none;transition:border-color .15s,box-shadow .15s}" +
      ".nd-q input::placeholder{color:var(--muted)}.nd-q input:focus{border-color:var(--brand);box-shadow:0 0 0 3px rgba(232,119,74,.15)}.nd-q:focus-within svg{color:var(--brand)}" +
      "@media (max-width:560px){.nd-q{flex:1 0 100%}.nd-q input{font-size:16px}}" +
      ".nd-bar .seg{margin:0;flex:0 1 auto}.nd-bar .seg button{padding:6px 12px;white-space:nowrap}" +
      ".nd-list{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(100%,340px),1fr));gap:12px}" +
      ".nd-c{border:1px solid var(--line);border-radius:14px;background:var(--card);padding:14px;display:flex;flex-direction:column;gap:8px;min-width:0;position:relative}" +
      ".nd-c.wait{border-inline-start:4px solid var(--brand)}.nd-c.hl{box-shadow:0 0 0 3px rgba(232,119,74,.35)}" +
      ".nd-c .hd{display:flex;gap:10px;align-items:center;min-width:0}" +
      ".nd-c .av{flex:0 0 40px;height:40px;border-radius:50%;display:grid;place-items:center;color:#fff;font-weight:700;font-size:13px}" +
      ".nd-c .who{flex:1;min-width:0}.nd-c .who b{display:block;font-size:15px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}" +
      ".nd-c .who small{display:block;color:var(--muted);font-size:12.5px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}" +
      ".nd-c .tm{color:var(--muted);font-size:12px;white-space:nowrap;align-self:flex-start}" +
      ".nd-c .tags{display:flex;gap:6px;flex-wrap:wrap}.nd-t{display:inline-block;font-size:12px;border-radius:999px;padding:1px 9px;font-weight:600;background:var(--soft);color:var(--muted)}" +
      ".nd-t.ag{background:rgba(220,38,38,.1);color:var(--err)}.nd-t.ok{background:rgba(22,163,74,.12);color:var(--ok)}.nd-t.rs{background:rgba(232,119,74,.12);color:var(--brand)}" +
      ".nd-c .want{font-size:14px;line-height:1.7;overflow-wrap:anywhere}" +
      ".nd-c .al{font-size:12.5px;color:var(--muted);line-height:1.6}.nd-c .al.bad{color:var(--err)}" +
      ".nd-c .ac{display:flex;gap:6px;flex-wrap:wrap;margin-top:auto}.nd-c .ac .btn{flex:1 1 auto;text-decoration:none;justify-content:center}" +
      ".nd-top{margin:0 0 12px}.nd-top>p{margin:0 0 6px;font-size:13px;color:var(--muted)}";
    document.head.appendChild(s);
  }

  function frame() {
    R.innerHTML =
      '<div class="page-title"><div><h2>🙋 زباين محتاجينك</h2><p>كل زبون المساعد حوّله ليك: طلب يكلّم حد، أو عنده شكوى، أو عايز حاجة مش في داتا متجرك. افتح محادثته ورد عليه، وبعدين دوس «✓ خلصت».</p></div></div>' +
      '<div data-n="sw"></div><div class="nd-top" data-n="top" hidden></div>' +
      '<div class="nd-bar"><label class="nd-q"><input type="search" data-n="q" autocomplete="off" placeholder="دوّر بالاسم أو الرقم أو الطلب" aria-label="دوّر في الزباين">' +
      '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg></label>' +
      '<div class="seg" role="tablist" data-n="seg"></div></div>' +
      '<div class="nd-list" data-n="list" aria-live="polite"></div><nav class="cr-pager sp-pager" data-n="pg" aria-label="الصفحات" hidden></nav>';
    var $ = function (k) { return R.querySelector('[data-n="' + k + '"]'); };
    $("q").oninput = function () { var v = this.value.trim(); clearTimeout(qT); qT = setTimeout(function () { st.q = v; st.page = 1; load(); }, 350); };
    $("seg").onclick = function (ev) { var b = ev.target.closest("[data-f]"); if (!b || b.dataset.f === st.f) return; st.f = b.dataset.f; st.page = 1; load(); };
    R.addEventListener("click", function (ev) {
      var b = ev.target.closest("[data-a]"); if (!b || !R.contains(b)) return;
      var a = b.dataset.a;
      if (a === "go") { ev.preventDefault(); C.go(b.dataset.to); return; }
      if (a === "sw") return;
      var it = find(b.dataset.id); if (!it) return;
      if (a === "done" || a === "open") mark(it, a, b);
      else if (a === "file") C.crOpen(it.phone);
    });
    R.addEventListener("change", function (ev) { if (ev.target.matches('[data-a="sw"]')) toggle(ev.target); });
  }
  function find(id) { var all = (last && last.items || []).concat(last && last.focus ? [last.focus] : []); return all.find(function (x) { return String(x.id) === String(id); }); }

  async function load() {
    if (busy) return; busy = true;
    try { draw(await C.api(API + "?" + qs())); }
    catch (er) { C.toast(er.message || "حصلت مشكلة، جرّب تاني."); }
    finally { busy = false; }
  }

  function swDraw(d) {
    var w = d.switch || {}, el = R.querySelector('[data-n="sw"]'), warn = "";
    if (w.on && w.stop === "whatsapp") warn = 'واتساب المتجر مش مربوط، فالمساعد مش هيحوّلك حد. <a data-a="go" data-to="wa">اربطه ←</a>';
    else if (w.on && w.stop === "service") warn = 'خدمة الواتساب مش شغالة على حسابك، فالمساعد مش هيحوّلك حد. <a data-a="go" data-to="plan">«باقتي» ←</a>';
    else if (w.on && w.stop === "plan") warn = 'باقتك مافيهاش التحويل ليك. <a data-a="go" data-to="plan">«باقتي» ←</a>';
    else if (w.on && !w.ownerPhone && !w.team) warn = 'اكتب رقمك انت على الواتساب في «تقارير وتنبيهات»، عشان التنبيه يوصلك. لحد كده الزباين بيظهروا هنا بس. <a data-a="go" data-to="wa/alerts">اكتبه ←</a>';
    el.innerHTML = '<div class="nd-sw' + (w.on ? "" : " off") + '"><label class="toggle"><input type="checkbox" data-a="sw"' + (w.on ? " checked" : "") + ' aria-label="«الزبون محتاجك»"><span class="tg" aria-hidden="true"></span></label>' +
      '<div class="tx">' + (w.on
        ? "<b>«الزبون محتاجك» شغالة</b>لما زبون يطلب يكلّم حد أو يشتكي، المساعد يبلّغك على الواتساب ومعاه السبب، ويظهر هنا."
        : "<b>«الزبون محتاجك» مقفولة</b>شغّلها والمساعد يحوّلك الزبون اللي طلب يكلّم حد، أو عنده شكوى، أو عايز حاجة مهمة مش في داتا متجرك (جملة، مشكلة في أوردر، استرجاع). بيبلّغك على رقمك بالسبب وطلبه، فتكلّمه بنفسك. التنبيهات عن تأخير الأوردرات بتظهر هنا كمان حتى وهي مقفولة.") +
      (warn ? '<div class="wr">⚠️ ' + warn + "</div>" : "") + "</div></div>";
  }

  async function toggle(t) {
    var want = t.checked, locks = C.locks() || {};
    if (want && (!C.hasF("handoff") || locks.handoff)) { t.checked = false; C.openLock("handoff"); return; }
    t.disabled = true;
    try {
      await C.api("api/growth.ashx?action=handoff", { method: "POST", json: { enabled: want } });
      C.toast(want ? "«الزبون محتاجك» اتفعّلت ✅" : "«الزبون محتاجك» اتقفلت");
      load();
    } catch (er) { t.checked = !want; t.disabled = false; C.toast(er.message || "حصلت مشكلة، جرّب تاني."); }
  }

  function card(it, d, hl) {
    var ch = CH[it.chan] || CH.wa, name = it.name || (it.phone ? local(it.phone) : it.chan === "wa" ? "رقمه مخفي" : "زبون على " + ch[0]);
    var sub = [ch[0]];
    if (it.name && it.phone) sub.push('<bdi dir="ltr">' + e(local(it.phone)) + "</bdi>");
    if (it.line) sub.push("📲 كتب على " + e(it.line));
    var tags = [];
    if (!it.done && it.again) tags.push('<span class="nd-t ag">⏰ لسه مستني</span>');
    if (it.times > 1) tags.push('<span class="nd-t">' + C.fmt(it.times) + " مرات</span>");
    if (it.reason) tags.push('<span class="nd-t rs">' + e(it.reason) + "</span>");
    if (it.done) tags.push('<span class="nd-t ok">✓ خلصت</span>');
    var al;
    if (it.done) al = '<div class="al">✓ ' + e(HOW[it.doneHow] || "خلصت") + (it.doneBy && it.doneHow !== "old" ? " · " + e(it.doneBy) : "") + (it.doneAt ? " · " + e(C.ago(it.doneAt)) : "") + "</div>";
    else if (it.status === "sent") al = '<div class="al">✅ ' + (it.to ? "اتبلّغ " + e(it.to) + " على الواتساب" : "وصلك تنبيه على الواتساب") + "</div>";
    else if (it.status === "pending") al = '<div class="al">⏳ التنبيه بيتبعت</div>';
    else al = '<div class="al bad">⚠️ ' + (it.to ? "التنبيه ماوصلش لـ " + e(it.to) + ". " : "") + e(it.note || "التنبيه ماوصلش على الواتساب") + "</div>";
    var ac = [], inbox = d.inbox && C.hasF("inbox");
    if (it.chat && inbox) ac.push('<a class="btn sm" href="inbox.html#' + e(it.inbox) + "/" + encodeURIComponent(it.chat) + '" target="_blank" rel="noopener">💬 افتح المحادثة</a>');
    if (it.phone && (it.chan === "web" || !inbox || it.chan !== "wa")) ac.push('<a class="btn ' + (ac.length ? "ghost " : "") + 'sm" href="https://wa.me/' + e(it.phone) + '" target="_blank" rel="noopener">كلّمه على واتساب</a>');
    if (!ac.length && !it.chat && !it.phone) ac.push('<span class="al">مفيش رقم ولا محادثة نفتحها</span>');
    ac.push(it.done ? '<button class="btn ghost sm" type="button" data-a="open" data-id="' + it.id + '">↩️ رجّعها مستنية</button>'
      : '<button class="btn ghost sm" type="button" data-a="done" data-id="' + it.id + '">✓ خلصت</button>');
    if (it.phone && C.hasF("crm")) ac.push('<button class="btn ghost sm" type="button" data-a="file" data-id="' + it.id + '">👤 ملفه</button>');
    return '<div class="nd-c' + (it.done ? "" : " wait") + (hl ? " hl" : "") + '" data-row="' + it.id + '"><div class="hd"><span class="av" style="background:' + ch[1] + '" aria-hidden="true"><svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="#fff" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">' + ch[2] + "</svg></span>" +
      '<div class="who"><b>' + (it.phone && !it.name ? '<bdi dir="ltr">' + e(name) + "</bdi>" : e(name)) + "</b><small>" + sub.join(" · ") + '</small></div><span class="tm">' + e(C.ago(it.at)) + "</span></div>" +
      (tags.length ? '<div class="tags">' + tags.join("") + "</div>" : "") + '<div class="want">' + e(it.want || it.reason || "") + "</div>" + al + '<div class="ac">' + ac.join("") + "</div></div>";
  }

  function draw(d) {
    var $ = function (k) { return R.querySelector('[data-n="' + k + '"]'); };
    last = d; st.page = d.page; st.f = d.f;
    if (C.badge) C.badge(d.waiting);
    swDraw(d);
    var n = d.counts || {};
    $("seg").innerHTML = [["waiting", "مستنيين", n.waiting], ["done", "اتحلّت", n.done], ["all", "الكل", n.all]].map(function (x) {
      return '<button type="button" role="tab" data-f="' + x[0] + '" aria-selected="' + (st.f === x[0]) + '"' + (st.f === x[0] ? ' class="on"' : "") + ">" + x[1] + " (" + C.fmt(x[2] || 0) + ")</button>";
    }).join("");
    var fid = d.focus && d.focus.id, inList = fid && d.items.some(function (x) { return x.id === fid; }), top = $("top");
    top.hidden = !fid || inList;
    top.innerHTML = fid && !inList ? "<p>الزبون اللي فتحته من التنبيه:</p>" + card(d.focus, d, true) : "";
    var L = $("list");
    if (!d.items.length) L.innerHTML = '<div class="empty" style="grid-column:1/-1">' + (st.q ? "مفيش زباين بالبحث ده." : st.f === "waiting" ? (d.every ? "مفيش حد مستنيك دلوقتي 👌" : "لسه محدش طلب يكلّمك. أول زبون المساعد يحوّله ليك هيظهر هنا.") : st.f === "done" ? "لسه مفيش حاجة خلصت." : "لسه محدش طلب يكلّمك.") + "</div>";
    else L.innerHTML = d.items.map(function (it) { return card(it, d, it.id === fid); }).join("");
    C.pg($("pg"), d, d.items.length, d.page, function () { return busy; }, function (p) { st.page = p; load(); }, "زبون");
    if (fid) { var el = R.querySelector('[data-row="' + fid + '"]'); if (el && el.scrollIntoView) setTimeout(function () { el.scrollIntoView({ block: "center", behavior: "smooth" }); }, 50); st.focus = 0; }
  }

  async function mark(it, a, b) {
    b.disabled = true;
    try {
      var d = await C.api(API + "?action=" + a + "&" + qs(), { method: "POST", json: { id: it.id } });
      if (last && last.focus && last.focus.id === it.id) st.focus = it.id;   // the one opened from the alert stays on top, changed
      draw(d); C.toast(a === "done" ? "تمام، خلصت ✅" : "رجعت للمستنيين");
      if (st.focus) load();
    } catch (er) { b.disabled = false; C.toast(er.message || "حصلت مشكلة، جرّب تاني."); }
  }

  window.SbNeeds = {
    open: function (root, ctx, focus) {
      C = ctx; style();
      if (R !== root) { R = root; frame(); }
      if (focus) { st.focus = focus; st.f = "all"; st.q = ""; st.page = 1; var q = R.querySelector('[data-n="q"]'); if (q) q.value = ""; }
      load();
    }
  };
})();
