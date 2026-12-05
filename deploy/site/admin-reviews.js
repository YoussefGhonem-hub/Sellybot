// admin.html «⭐ آراء التجار» (SellyReviews.cs, the user 2026-12-02): the merchants' reviews of Sellybot. Each new or edited one waits
// here; «✅ انشر» puts it on reviews.html for everyone, «❌ ارفض» keeps it off, «🙈 اخفيها» takes a published one off again. The admin
// always sees who wrote it (store, link, number), even when the merchant chose «من غير اسم» (the public page shows «تاجر على Sellybot»).
// «✉️ ابعت للتجار رسالة التقييم» opens «أرقام التجار» with the ready message whose {لينك التقييم} is each merchant's own link.
//   SbReviews.open(root, H)   H = admin.html's helpers: api, toast, esc, fmt, date, ago, go, openStore, badge(n)
(function () {
  "use strict";
  var H, root, show = "new", data = null;
  var SHOW = [["new", "⏳ مستنية موافقتك"], ["approved", "✅ منشورة"], ["rejected", "❌ مرفوضة"], ["all", "الكل"]];
  var VIA = { link: "من لينكه على الواتساب", login: "من حسابه على الموقع", app: "من التطبيق", wa: "من واتساب Sellybot (رد على سيلّي)" };
  var CSS = '' +
    '.rv-top{display:grid;grid-template-columns:1fr auto;gap:16px;align-items:center;margin-bottom:14px}@media (max-width:760px){.rv-top{grid-template-columns:1fr}}' +
    '.rv-sum{display:flex;gap:18px;align-items:center;flex-wrap:wrap}' +
    '.rv-avg{display:flex;align-items:baseline;gap:8px}.rv-avg b{font-size:40px;line-height:1;font-weight:700}' +
    '.rv-st{color:#f5a524;letter-spacing:1px;font-size:18px;direction:rtl;display:inline-block}.rv-st .o{color:var(--line)}' +
    '.rv-acts{display:flex;gap:8px;flex-wrap:wrap;justify-content:flex-end}' +
    '.rv-list{display:grid;grid-template-columns:repeat(auto-fill,minmax(330px,1fr));gap:14px;margin-top:14px}@media (max-width:420px){.rv-list{grid-template-columns:1fr}}' +
    '.rv-it{display:flex;flex-direction:column;gap:10px;border:1px solid var(--line);border-radius:16px;padding:14px;background:var(--card)}' +
    '.rv-it.new{border-color:color-mix(in srgb,var(--warn) 55%,var(--line));box-shadow:0 0 0 3px color-mix(in srgb,var(--warn) 12%,transparent)}' +
    '.rv-h{display:flex;gap:8px;align-items:center;flex-wrap:wrap}' +
    '.rv-tx{white-space:pre-wrap;overflow-wrap:anywhere;font-size:14.5px;line-height:1.75;margin:0}.rv-tx.none{color:var(--muted);font-size:13px}' +
    '.rv-who{font-size:13px;color:var(--muted);line-height:1.7;border-top:1px dashed var(--line);padding-top:8px}' +
    '.rv-who b{color:var(--ink)}.rv-who a{cursor:pointer}' +
    '.rv-b{display:flex;gap:6px;flex-wrap:wrap;margin-top:auto}' +
    '.rv-empty{text-align:center;color:var(--muted);padding:30px 10px}.rv-empty b{display:block;font-size:34px}';

  function e(s) { return H.esc(s); }
  function stars(n) { var h = ""; for (var i = 1; i <= 5; i++) h += i <= n ? "★" : '<span class="o">★</span>'; return '<span class="rv-st" aria-label="' + H.fmt(n) + ' من 5">' + h + "</span>"; }
  function css() { if (document.getElementById("rvCss")) return; var s = document.createElement("style"); s.id = "rvCss"; s.textContent = CSS; document.head.appendChild(s); }

  function draw() {
    var d = data, c = d.counts || {};
    H.badge(c["new"] || 0);
    root.innerHTML =
      '<div class="card anim rv-top"><div class="rv-sum"><div class="rv-avg"><b>' + (c.approved ? H.fmt(d.avg, 1) : "–") + "</b>" + stars(Math.round(d.avg || 0)) + "</div>" +
        '<div class="hint" style="margin:0">' + (c.approved ? "متوسط " + H.fmt(c.approved) + " تقييم منشور" : "لسه مفيش تقييمات منشورة") + " · مستني موافقتك " + H.fmt(c["new"] || 0) + "</div></div>" +
        '<div class="rv-acts"><a class="btn ghost sm" href="reviews.html" target="_blank" rel="noopener">🔗 صفحة التقييمات ↗</a><button class="btn sm" type="button" id="rvAsk">✉️ ابعت للتجار رسالة التقييم</button></div></div>' +
      '<div class="row"><div class="seg" id="rvSeg">' + SHOW.map(function (s) { return '<button type="button" data-s="' + s[0] + '"' + (s[0] === show ? ' class="on"' : "") + ">" + s[1] + " (" + H.fmt(c[s[0]] || 0) + ")</button>"; }).join("") + "</div></div>" +
      '<div class="rv-list" id="rvList">' + (d.reviews.length ? d.reviews.map(item).join("") : '<div class="card rv-empty" style="grid-column:1/-1"><b>⭐</b>' + (show === "new" ? "مفيش تقييمات مستنية موافقتك دلوقتي." : "مفيش تقييمات هنا.") + "</div>") + "</div>" +
      '<p class="hint" style="margin-top:12px">التاجر بيقيّم من «⭐ قيّم Sellybot» في لوحته أو التطبيق، أو من لينكه في رسالة التقييم من غير ما يدخل حسابه، أو على واتساب Sellybot من رقمه (سيلّي يسأله النجوم ورأيه والاسم ويحفظه). أي تعديل منه بيرجّع التقييم يستنى موافقتك. اللي اختار «من غير اسم» بيظهر للناس «تاجر على Sellybot»، وانت بس اللي شايف هو مين.</p>';
    root.querySelector("#rvSeg").onclick = function (ev) { var b = ev.target.closest("[data-s]"); if (!b) return; show = b.dataset.s; load(); };
    root.querySelector("#rvAsk").onclick = function () { H.ask(); };
    root.querySelectorAll("[data-act]").forEach(function (b) { b.onclick = function () { act(b, +b.dataset.id, b.dataset.act); }; });
    root.querySelectorAll("[data-store]").forEach(function (a) { a.onclick = function (ev) { ev.preventDefault(); H.openStore(+a.dataset.store); }; });
  }

  function item(r) {
    var st = r.status === "approved" ? '<span class="pill ok">✅ منشور</span>' : r.status === "rejected" ? '<span class="pill err">❌ مرفوض</span>' : '<span class="pill warn">⏳ مستني موافقتك</span>';
    var btns = r.status === "new" ? btn(r, "approved", "✅ انشر", "") + btn(r, "rejected", "❌ ارفض", "ghost")
             : r.status === "approved" ? btn(r, "rejected", "🙈 اخفيها", "ghost") + btn(r, "new", "↩️ رجّعها للمراجعة", "ghost")
             : btn(r, "approved", "✅ انشرها", "ghost") + btn(r, "new", "↩️ رجّعها للمراجعة", "ghost");
    return '<article class="rv-it ' + e(r.status) + '"><div class="rv-h">' + stars(r.stars) + st + (r.anon ? '<span class="pill">🙈 مخفي الاسم</span>' : "") + (r.edited ? '<span class="pill info">✏️ اتعدّل</span>' : "") + "</div>" +
      (r.text ? '<p class="rv-tx">' + e(r.text) + "</p>" : '<p class="rv-tx none">قيّم من غير كلام.</p>') +
      '<div class="rv-who">بيظهر باسم: <b>' + e(r.shown) + "</b>" + (r.anon && r.name ? " (كتب «" + e(r.name) + "» ومخفيه)" : "") +
        '<br>المتجر: <a data-store="' + r.storeId + '" href="#">' + e(r.store.name) + "</a> · <span dir=\"ltr\">" + e(r.store.slug) + "</span>" + (r.store.phone ? ' · <span dir="ltr">' + e(r.store.phone) + "</span>" : "") +
        "<br>" + e(VIA[r.via] || "") + " · " + e(H.ago(r.updated)) + (r.decided ? " · اتقرر " + e(H.date(r.decided)) : "") + "</div>" +
      '<div class="rv-b">' + btns + btn(r, "delete", "🗑️ امسح", "danger") + "</div></article>";
  }
  function btn(r, act, t, cls) { return '<button type="button" class="btn sm ' + cls + '" data-act="' + act + '" data-id="' + r.id + '">' + t + "</button>"; }

  async function act(b, id, what) {
    if (what === "delete" && !(await window.sbConfirm("التقييم هيتمسح خالص، ولو منشور هيختفي من الصفحة. التاجر يقدر يكتب واحد جديد بعدين.", { title: "تمسح التقييم ده؟", ok: "امسحه", no: "سيبه", danger: true }))) return;
    b.disabled = true;
    try {
      data = what === "delete" ? await H.api("review-delete", { id: id, show: show }) : await H.api("review-set", { id: id, status: what, show: show });
      draw(); H.toast(what === "approved" ? "اتنشر في صفحة التقييمات ✅" : what === "rejected" ? "مش هيظهر في الصفحة" : what === "new" ? "رجع للمراجعة" : "اتمسح");
    } catch (x) { b.disabled = false; H.toast(x.message, true); }
  }

  function load() {
    if (!data) root.innerHTML = '<div class="card"><div class="skel"></div></div>';
    return H.api("reviews", null, "&status=" + show).then(function (d) { data = d; draw(); }).catch(function (x) { root.innerHTML = '<div class="card"><p class="hint">' + e(x.message) + "</p></div>"; });
  }

  window.SbReviews = {
    open: function (el, h) { root = el; H = h; css(); data = null; load(); }
  };
})();
