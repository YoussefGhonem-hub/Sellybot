// admin.html «📞 تجارب محتاجة مكالمة» (TrialCalls.cs, the user 2026-12-07: people start «المجانية» and leave because nobody helps
// them set it up). Who to call: everyone who answered «ظبطهولي» on Sellybot's WhatsApp and wasn't called yet (first, with «🙋 طلب مساعدة»),
// then the trials of the last 72 hours with no channel linked. Each row: the store, the owner's number, how long the trial has run,
// what they did (data, channel, where they signed up), and «📞 اتصل» / «💬 واتساب» (from the admin's own phone, a ready text) /
// «📱 ابعتله من رقم Sellybot» (store-wa) / «✓ اتكلمت معاه» (moves it to «اتكلّموا» with the admin's name and time, a note optional).
// One WhatsApp message to many (the user, 2026-12-07): a tick on each card with a number, «علّم على الكل» (everyone in this tab and
// search, on every page: trial-calls&ids=1) and a bar under the list → «أرقام التجار» with them ticked and a ready message made for
// them («🤝 نظبطهولك سوا», or «🙌 بعد المكالمة» from «اتكلّموا»), sent from Sellybot's number at the safe pace like every message there.
// GET trial-calls&f=wait|asked|done&q=&page= (10 a page from the server), POST trial-call {id, do: done|undo|note, note, f, q, page}.
//   SbCalls.open(root, H)   H = admin.html's helpers: api, toast, esc, fmt, date, ago, pgHtml, openStore, badge(waiting, asked), msg(ids, idea)
// «✓ اتكلمت معاهم» (the user, 2026-12-14: «طريقه احدد بيها كله واقول اتكلمت معاهم»): the same ticks (now on every card, a number or
// not; the WhatsApp message goes only to the ones with a number) → POST trial-call {ids, do: done}; «↩️ رجّعهم للقايمة» in «اتكلّموا».
// «عايز: 🛍️ متجري» / «عايز: 🤖 المساعد (البوت)» (2026-12-12): his answer to «ظبطهولي»'s «عايزنا نظبطلك إيه؟» (row.want), so the call
// starts from the file he was asked to send.
// The phone app's twin: mobile-app/app/lib/features/merchants/calls_screen.dart
(function () {
  "use strict";
  var H, root, f = "wait", q = "", page = 1, data = null, qT = null;
  var pick = {}, allIds = null, has = {};   // the ticked stores (kept across pages and searches, not across tabs); this tab + search's ids from the server; the ones with a number
  var KINDS = [["wait", "⏳ مستنيين مكالمة"], ["asked", "🙋 طلبوا «ظبطهولي»"], ["done", "✓ اتكلّموا"]];
  var SRC = { fb: "📣 إعلان فيسبوك/إنستجرام", web: "🌐 الموقع", wa: "💬 واتساب Sellybot", app: "📱 الأبلكيشن", old: "قبل ما نعرف المصدر" };
  var CSS = '' +
    '.cl-top{display:flex;gap:12px;align-items:center;flex-wrap:wrap;margin-bottom:12px}.cl-top .search{max-width:340px}' +
    '.cl-list{display:grid;grid-template-columns:repeat(auto-fill,minmax(340px,1fr));gap:14px;margin-top:14px}@media (max-width:420px){.cl-list{grid-template-columns:1fr}}' +
    '.cl-it{display:flex;flex-direction:column;gap:9px;border:1px solid var(--line);border-radius:16px;padding:14px;background:var(--card)}' +
    '.cl-it.asked{border-color:color-mix(in srgb,var(--warn) 60%,var(--line));box-shadow:0 0 0 3px color-mix(in srgb,var(--warn) 14%,transparent)}' +
    '.cl-h{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.cl-h b{font-size:15.5px}.cl-h a{color:inherit;text-decoration:none;cursor:pointer}.cl-h a:hover{text-decoration:underline}' +
    '.cl-m{font-size:13px;color:var(--muted);line-height:1.7}.cl-m .ltr{direction:ltr;unicode-bidi:isolate;color:var(--ink);font-weight:600}' +
    '.cl-chips{display:flex;gap:6px;flex-wrap:wrap}.cl-c{font-size:12px;padding:2px 9px;border-radius:999px;background:var(--soft);color:var(--muted)}' +
    '.cl-c.ok{background:#e6f6ec;color:#1f7a45}.cl-c.no{background:#fdecea;color:#a3271b}.cl-c.want{background:color-mix(in srgb,var(--brand) 14%,var(--card));color:var(--ink);font-weight:700}' +
    '[data-theme=dark] .cl-c.ok{background:#173726;color:#8be0ad}[data-theme=dark] .cl-c.no{background:#3d1714;color:#f19a90}' +
    '.cl-note{font-size:13.5px;line-height:1.7;background:var(--soft);border-radius:10px;padding:7px 10px;white-space:pre-wrap;overflow-wrap:anywhere}' +
    '.cl-b{display:flex;gap:6px;flex-wrap:wrap;margin-top:auto}.cl-b a.btn{text-decoration:none}' +
    '.cl-empty{text-align:center;color:var(--muted);padding:30px 10px}.cl-empty b{display:block;font-size:34px}' +
    '.cl-all{display:flex;gap:9px;align-items:center;font-size:14px;cursor:pointer;width:max-content;max-width:100%}.cl-all small{color:var(--muted)}.cl-it.on{border-color:var(--brand);box-shadow:0 0 0 2px color-mix(in srgb,var(--brand) 22%,transparent)}';

  function e(s) { return H.esc(s); }
  function css() { if (document.getElementById("clCss")) return; var s = document.createElement("style"); s.id = "clCss"; s.textContent = CSS; document.head.appendChild(s); }
  // 201077700001 → 01077700001 (an Egyptian number the way people write it); others with their +
  function local(p) { return /^20\d{10}$/.test(p) ? "0" + p.slice(2) : p ? "+" + p : ""; }

  function draw() {
    var d = data, c = d.counts || {};
    H.badge(d.waiting, d.asked);
    root.innerHTML =
      '<div class="card anim"><p class="hint" style="margin:0">اللي بدأوا «المجانية» في آخر ' + H.fmt(d.hours || 72) + ' ساعة ولسه مربطوش أي قناة (واتساب، مسنجر، إنستجرام، تيليجرام)، ' +
        'واللي ردّوا «ظبطهولي» على واتساب Sellybot (فوق القايمة، بعلامة «🙋 طلب مساعدة»). كلّمهم وظبطلهم المساعد سوا، وبعدها دوس «✓ اتكلمت معاه» عشان يتشالوا من القايمة.</p></div>' +
      '<div class="cl-top" style="margin-top:14px"><div class="seg" id="clSeg">' + KINDS.map(function (k) {
        return '<button type="button" data-f="' + k[0] + '"' + (k[0] === f ? ' class="on"' : "") + ">" + k[1] + " (" + H.fmt(c[k[0]] || 0) + ")</button>";
      }).join("") + '</div>' +
        '<div class="search"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="11" cy="11" r="7"/><path d="M20 20l-3.5-3.5"/></svg>' +
        '<input type="search" id="clQ" placeholder="اسم المتجر، المعرّف، الإيميل، أو الموبايل" aria-label="دوّر في القايمة" value="' + e(q) + '"></div></div>' +
      (d.total ? '<label class="cl-all"><input type="checkbox" class="st-ck" id="clAll"> <span>علّم على الكل <small>(كل اللي في «' + e(KINDS.filter(function (k) { return k[0] === f; })[0][1]) + '»' + (q ? " المطابقين للبحث" : "") + ((d.pages || 1) > 1 ? "، في كل الصفحات" : "") + ')</small></span></label>' : "") +
      '<div class="cl-list" id="clList">' + (d.rows.length ? d.rows.map(item).join("") : '<div class="card cl-empty" style="grid-column:1/-1"><b>' + (q ? "🔍" : f === "done" ? "📞" : "🎉") + "</b>" +
        (q ? "مفيش حد مطابق للبحث." : f === "done" ? "لسه محدش اتعلّم عليه «اتكلمت معاه»." : f === "asked" ? "محدش طالب «ظبطهولي» ومستني دلوقتي." : "مفيش تجارب جديدة مستنية مكالمة دلوقتي 👌") + "</div>") + "</div>" +
      '<div class="st-pg" id="clPg">' + H.pgHtml(d.page || 1, d.pages || 1, d.total || 0, function (k) { return H.fmt(k) + " تاجر"; }) + "</div>" +
      '<div class="st-sel" id="clSel"><b id="clSelN"></b><span class="space"></span><button class="btn ghost sm" type="button" id="clClear" hidden>شيل العلامات</button><button class="btn ghost" type="button" id="clDone" disabled></button><button class="btn" type="button" id="clSend" disabled>✉️ ابعتلهم رسالة واتساب</button></div>';
    root.querySelector("#clSeg").onclick = function (ev) { var b = ev.target.closest("[data-f]"); if (!b || b.dataset.f === f) return; f = b.dataset.f; page = 1; pick = {}; allIds = null; load(); };
    var qi = root.querySelector("#clQ");
    qi.oninput = function () { clearTimeout(qT); qT = setTimeout(function () { q = qi.value.trim(); page = 1; allIds = null; load(true); }, 350); };
    root.querySelectorAll("[data-pick]").forEach(function (c) { c.onchange = function () { if (c.checked) pick[c.dataset.pick] = true; else delete pick[c.dataset.pick]; selBar(); }; });
    var all = root.querySelector("#clAll");
    if (all) all.onchange = async function () {
      var on = all.checked; all.disabled = true;
      try {
        if (!allIds) { var a = await H.api("trial-calls", null, "&ids=1&f=" + f + (q ? "&q=" + encodeURIComponent(q) : "")); allIds = a.all || a.ids || []; (a.ids || []).forEach(function (id) { has[id] = true; }); }
        allIds.forEach(function (id) { if (on) pick[id] = true; else delete pick[id]; });
      } catch (x) { H.toast(x.message, true); }
      all.disabled = false; ticks(); selBar();
    };
    root.querySelector("#clClear").onclick = function () { pick = {}; ticks(); selBar(); };
    root.querySelector("#clSend").onclick = function () { var ids = phoned(); if (ids.length) H.msg(ids, f === "done" ? "calls-done" : "calls"); };
    root.querySelector("#clDone").onclick = function () { many(this); };
    selBar();
    root.querySelector("#clPg").onclick = function (ev) { var b = ev.target.closest("[data-pg]"); if (!b || b.disabled) return; page = +b.dataset.pg; load(); root.scrollIntoView({ behavior: "smooth", block: "start" }); };
    root.querySelectorAll("[data-act]").forEach(function (b) { b.onclick = function () { act(b, b.dataset.act, find(+b.dataset.id)); }; });
    root.querySelectorAll("[data-store]").forEach(function (a) { a.onclick = function (ev) { ev.preventDefault(); H.openStore(+a.dataset.store); }; });
  }
  function find(id) { return data.rows.filter(function (r) { return r.id === id; })[0]; }
  function phoned() { return Object.keys(pick).filter(function (id) { return has[id]; }).map(Number); }
  function many_n(k) { return k === 1 ? "تاجر واحد" : k === 2 ? "تاجرين" : H.fmt(k) + (k > 10 ? " تاجر" : " تجار"); }
  // «✓ اتكلمت معاهم» / «↩️ رجّعهم للقايمة»: every ticked store at once (each keeps its own note)
  async function many(b) {
    var ids = Object.keys(pick).map(Number), back = f === "done";
    if (!ids.length) return;
    var ok = await window.sbConfirm(back ? "هيرجعوا لقايمة «مستنيين مكالمة» (لو لسه في الـ" + H.fmt(data.hours || 72) + " ساعة ومربطوش قناة، أو طالبين «ظبطهولي»)."
                                         : "هيتشالوا من القايمة ويتحطوا في «اتكلّموا» باسمك. ملاحظة كل واحد بتفضل زي ما هي.",
      { title: (back ? "ترجّع " : "اتكلمت مع ") + many_n(ids.length) + "؟", ok: back ? "↩️ رجّعهم" : "✓ اتكلمت معاهم", no: "إلغاء" });
    if (!ok) return;
    b.disabled = true;
    try {
      data = await H.api("trial-call", { ids: ids, "do": back ? "undo" : "done", f: f, q: q, page: page }); page = data.page || 1;
      pick = {}; allIds = null; draw();
      H.toast(back ? "رجعوا للقايمة (" + many_n(ids.length) + ")" : "اتعلّم «اتكلمت معاه» على " + many_n(ids.length) + " ✓");
    } catch (x) { b.disabled = false; H.toast(x.message, true); }
  }
  function ticks() { root.querySelectorAll("[data-pick]").forEach(function (c) { c.checked = !!pick[c.dataset.pick]; }); }
  // the bar under the list: how many are ticked (from every page), «شيل العلامات», «✉️ ابعتلهم رسالة واتساب»
  function selBar() {
    var k = Object.keys(pick).length;
    var m = phoned().length;
    root.querySelector("#clSelN").innerHTML = k ? "معلّم على " + many_n(k) + (m < k ? ' <small style="font-weight:400;color:var(--muted)">(' + (k - m === 1 ? "واحد" : H.fmt(k - m)) + " مالوش رقم)</small>" : "")
      : '<span style="font-weight:400;color:var(--muted)">علّم على اللي كلّمتهم عشان تشيلهم مرة واحدة، أو اللي عايز تبعتلهم رسالة واتساب واحدة</span>';
    root.querySelector("#clClear").hidden = !k;
    var dn = root.querySelector("#clDone"); dn.disabled = !k; dn.textContent = (f === "done" ? "↩️ رجّعهم للقايمة" : "✓ اتكلمت معاهم") + (k ? " (" + H.fmt(k) + ")" : "");
    var s = root.querySelector("#clSend"); s.disabled = !m; s.textContent = m ? "✉️ ابعتلهم رسالة واتساب (" + H.fmt(m) + ")" : "✉️ ابعتلهم رسالة واتساب";
    root.querySelectorAll(".cl-it[data-row]").forEach(function (a) { a.classList.toggle("on", !!pick[a.dataset.row]); });
    var all = root.querySelector("#clAll"); if (all) all.checked = !!(allIds && allIds.length && allIds.every(function (id) { return pick[id]; }));
  }

  function item(r) {
    var ch = [r.wa && "واتساب", r.fb && "مسنجر", r.ig && "إنستجرام", r.tg && "تيليجرام"].filter(Boolean);
    var done = !!r.doneAt && !r.asked;
    if (r.phone) has[r.id] = true;
    var head = '<div class="cl-h"><input type="checkbox" class="st-ck" data-pick="' + r.id + '"' + (pick[r.id] ? " checked" : "") + (r.phone ? ' aria-label="علّم على «' + e(r.name) + '»"' : ' title="مالوش رقم موبايل: مش هتروحله رسالة" aria-label="علّم على «' + e(r.name) + '» (مالوش رقم موبايل)"') + '><a data-store="' + r.id + '" href="#"><b>' + e(r.name) + "</b></a>" +
      (r.asked ? '<span class="pill warn" title="' + e(H.date(r.askedAt)) + '">🙋 طلب مساعدة · ' + e(H.ago(r.askedAt)) + (r.asks > 1 ? " · " + H.fmt(r.asks) + " مرات" : "") + "</span>" : "") +
      (done ? '<span class="pill ok">✓ اتكلمنا · ' + e(r.doneBy) + " · " + e(H.ago(r.doneAt)) + "</span>" : "") + "</div>";
    var meta = '<div class="cl-m">' + (r.phone ? '📱 <span class="ltr">' + e(local(r.phone)) + "</span> · " : "") +
      (r.trialAt ? "بدأ التجربة " + e(H.ago(r.trialAt)) : r.plan ? "باقة «" + e(r.plan) + "»" : "لسه مااختارش «المجانية»") +
      ' · <span dir="ltr">' + e(r.slug) + "</span></div>";
    var want = r.want === "shop" ? "عايز: 🛍️ متجري" : r.want === "bot" ? "عايز: 🤖 المساعد (البوت)" : "";
    var chips = '<div class="cl-chips">' + (want ? '<span class="cl-c want" data-want="' + e(r.want) + '">' + e(want) + '</span>' : '') + (r.data ? '<span class="cl-c ok">📚 ضاف داتا</span>' : '<span class="cl-c no">📚 مفيش داتا</span>') +
      (ch.length ? '<span class="cl-c ok">🔗 ربط ' + e(ch.join(" و")) + "</span>" : '<span class="cl-c no">🔗 مربطش قناة</span>') +
      '<span class="cl-c">' + e(SRC[r.src] || r.src) + "</span></div>";
    var note = r.note ? '<div class="cl-note">📝 ' + e(r.note) + "</div>" : "";
    var wa = r.phone ? "https://wa.me/" + encodeURIComponent(r.phone) + "?text=" + encodeURIComponent(r.waText || "") : "";
    var btns = '<div class="cl-b">' +
      (r.phone ? '<a class="btn sm" href="tel:+' + e(r.phone) + '">📞 اتصل</a><a class="btn ghost sm" href="' + e(wa) + '" target="_blank" rel="noopener">💬 واتساب</a>' +
                 '<button type="button" class="btn ghost sm" data-act="sb" data-id="' + r.id + '">📱 ابعتله من رقم Sellybot</button>' : "") +
      (done ? '<button type="button" class="btn ghost sm" data-act="undo" data-id="' + r.id + '">↩️ رجّعه للقايمة</button>'
            : '<button type="button" class="btn sm" data-act="done" data-id="' + r.id + '">✓ اتكلمت معاه</button>') +
      '<button type="button" class="btn ghost sm" data-act="note" data-id="' + r.id + '">📝 ' + (r.note ? "عدّل الملاحظة" : "ملاحظة") + "</button></div>";
    return '<article class="cl-it' + (r.asked ? " asked" : "") + '" data-row="' + r.id + '">' + head + meta + chips + note + btns + "</article>";
  }

  async function act(b, what, r) {
    if (!r) return;
    if (what === "sb") {
      var t = await window.sbPrompt("هتروح دلوقتي من رقم واتساب Sellybot لـ " + local(r.phone) + "، ورده هيوصل على رقم Sellybot (محادثاتي).", r.waText || "",
        { title: "رسالة واتساب لـ «" + r.name + "»", multiline: true, required: true, max: 900, ok: "ابعت", no: "إلغاء" });
      if (!t) return;
      b.disabled = true;
      try { await H.api("store-wa", { id: r.id, text: t }); H.toast("الرسالة اتبعتت على الواتساب ✅"); }
      catch (x) { window.sbAlert(x.message, { title: "الرسالة ماتبعتتش", danger: true }); }
      b.disabled = false;
      return;
    }
    var body = { id: r.id, "do": what, f: f, q: q, page: page };
    if (what === "done" || what === "note") {
      var n = await window.sbPrompt(what === "done" ? "هيتشال من القايمة ويتحط في «اتكلّموا» باسمك. لو حابب اكتب ملاحظة (مثلًا: «هيبعت منتجاته بكرة»)." : "ملاحظة على «" + r.name + "» (تفضل معاه في القايمة).",
        r.note || "", { title: what === "done" ? "اتكلمت مع «" + r.name + "»؟" : "ملاحظة", multiline: true, max: 500, placeholder: "اختياري", ok: what === "done" ? "✓ اتكلمت معاه" : "احفظ", no: "إلغاء" });
      if (n === null || n === undefined) return;
      body.note = n;
    }
    b.disabled = true;
    try {
      data = await H.api("trial-call", body); page = data.page || 1;
      draw(); H.toast(what === "done" ? "اتعلّم «اتكلمت معاه» ✓" : what === "undo" ? "رجع للقايمة" : "الملاحظة اتحفظت");
    } catch (x) { b.disabled = false; H.toast(x.message, true); }
  }

  function load(keepFocus) {
    if (!data) root.innerHTML = '<div class="card"><div class="skel"></div></div>';
    return H.api("trial-calls", null, "&f=" + f + "&page=" + page + (q ? "&q=" + encodeURIComponent(q) : "")).then(function (d) {
      data = d; f = d.f || f; page = d.page || 1; draw();
      if (keepFocus) { var qi = root.querySelector("#clQ"); if (qi) { qi.focus(); qi.setSelectionRange(qi.value.length, qi.value.length); } }
    }).catch(function (x) { root.innerHTML = '<div class="card"><p class="hint">' + e(x.message) + "</p></div>"; });
  }

  window.SbCalls = {
    open: function (el, h) { root = el; H = h; css(); data = null; load(); }
  };
})();
