// admin.html «📕 ملفات PDF» (PdfKept.cs, the user 2026-12-05): a PDF that went into a store's data in full is never kept; one that
// didn't is kept on the server 30 days, with why. Here: the last 7 days of PDFs (read by code, or sent to the assistant and why), each
// kept file with its store, where it was sent and why it didn't go in, and «🔁 اقراه تاني»: by code first, then by the assistant on
// Sellybot's own balance (never the store's). In full → into the store's data, the owner is told, the file goes.
// (2026-12-13, the user: every list 10 a page) the three lists are tabs, 10 a page from the server (PdfKept.Admin):
// GET pdf-kept&f=wait|ended|recent&page=&q= (q: the store's name or link, the file's name); the counts follow the search.
//   SbPdf.open(root, H)   H = admin.html's helpers: api, toast, esc, fmt, date, ago, openStore, badge(n), fileUrl(id), pgHtml
(function () {
  "use strict";
  var H, root, data = null, timer = 0, f = "wait", page = 1, q = "", qT = null, seq = 0;
  var TABS = [["wait", "📌 مستنية"], ["ended", "🗂 اتقفلت آخر 30 يوم"], ["recent", "🧾 كل اللي اترفع آخر 7 أيام"]];
  var SRC = { site: "من الموقع", app: "من الأبلكيشن", whatsapp: "من واتساب Sellybot", admin: "إعادة قراءة من هنا" };
  // why it didn't go in (the owner was told this)
  var CODE = { limit: "رصيد باقة التاجر خلص، فالمساعد ماقراهوش", rate_limited: "التاجر خلّص الـ 10 ملفات PDF بالمساعد بتوع النهارده",
    unreadable: "المساعد كمان ماعرفش يقراه", empty: "مافيهوش نص يتقري", partial: "اتقرا جزء منه بس", too_much: "داتا التاجر وصلت للحد",
    storage_full: "مساحة قاعدة البيانات مليانة" };
  // why the code didn't read it (PdfText.Check)
  var WHY = { scan: "صور من غير نص (سكان أو صور شاشة)", nomap: "الخط مالوش خريطة حروف، فالحروف بتطلع رموز", gibberish: "الحروف طالعة رموز غريبة",
    shapes: "خط Calibri بأشكال حروف الكود لسه مايعرفهاش", reversed: "العربي طالع مقلوب", pieces: "الكلام طالع حروف متقطعة", glued: "الكلمات طالعة لازقة في بعض",
    empty: "الملف مافيهوش صفحات", error: "الكود وقع وهو بيقراه", open: "الملف مابيفتحش (تالف أو محمي بباسورد)", pages: "صفحاته أكتر من الحد اللي الكود بيقراه" };
  var SOLVED = { code: "✅ اتقرا كله بالكود من هنا", ai: "✅ اتقرا كله بالمساعد على حسابنا", owner: "✅ التاجر بعته تاني واتقرا كله", deleted: "🗑 اتمسح من هنا", old: "⌛ اتمسح لوحده (عدّى 30 يوم أو المساحة)" };
  var CSS = '' +
    '.pd-sum{display:flex;gap:22px;flex-wrap:wrap;align-items:flex-end}.pd-n b{display:block;font-size:30px;line-height:1.1;font-weight:700}.pd-n span{font-size:13px;color:var(--muted)}' +
    '.pd-why{display:flex;gap:6px;flex-wrap:wrap;margin-top:10px}' +
    '.pd-list{display:grid;grid-template-columns:repeat(auto-fill,minmax(340px,1fr));gap:14px;margin-top:14px}@media (max-width:420px){.pd-list{grid-template-columns:1fr}}' +
    '.pd-it{display:flex;flex-direction:column;gap:10px;border:1px solid var(--line);border-radius:16px;padding:14px;background:var(--card)}' +
    '.pd-it.reading{border-color:color-mix(in srgb,var(--info,#3b82f6) 55%,var(--line))}' +
    '.pd-h{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.pd-h b{font-size:15.5px;overflow-wrap:anywhere}' +
    '.pd-meta{font-size:13px;color:var(--muted);line-height:1.8}.pd-meta a{cursor:pointer}' +
    '.pd-dl{display:grid;grid-template-columns:auto 1fr;gap:4px 10px;margin:0;font-size:13.5px;line-height:1.7}.pd-dl dt{color:var(--muted)}.pd-dl dd{margin:0;overflow-wrap:anywhere}' +
    '.pd-raw{font-size:12px;color:var(--muted);direction:ltr;unicode-bidi:isolate}' +
    '.pd-b{display:flex;gap:6px;flex-wrap:wrap;margin-top:auto}' +
    '.pd-empty{text-align:center;color:var(--muted);padding:26px 10px}.pd-empty b{display:block;font-size:32px}' +
    '.pd-tbl{width:100%;border-collapse:collapse;font-size:13px}.pd-tbl th,.pd-tbl td{padding:7px 8px;border-bottom:1px solid var(--line);text-align:start;vertical-align:top}' +
    '.pd-tbl th{color:var(--muted);font-weight:600}.pd-scroll{overflow-x:auto}' +
    '.pd-sec{margin:22px 0 4px;font-size:15px}' +
    '.pd-bar{display:flex;gap:10px;flex-wrap:wrap;align-items:center;margin-top:16px}.pd-bar .seg{flex:none;max-width:100%;overflow-x:auto}.pd-bar input{flex:1 1 220px;min-width:0;max-width:420px}';

  function e(s) { return H.esc(s); }
  function css() { if (document.getElementById("pdCss")) return; var s = document.createElement("style"); s.id = "pdCss"; s.textContent = CSS; document.head.appendChild(s); }
  function mb(n) { return n >= 1048576 ? H.fmt(n / 1048576, 1) + " ميجا" : H.fmt(Math.max(1, Math.round(n / 1024))) + " كيلو"; }
  function why(w) { if (!w) return "الكود قراه كله"; var k = w.split(":")[0]; return WHY[k] || w; }
  function result(r) { return r === "code" ? '<span class="pill ok">بالكود</span>' : '<span class="pill warn">للمساعد: ' + e(why(r.replace(/^ai:/, ""))) + "</span>"; }

  // the frame once (the search box keeps its focus while typing), then each answer fills it
  function shell() {
    root.innerHTML = '<div id="pdTop"></div><div class="pd-bar"><div class="seg" id="pdSeg"></div><input type="search" id="pdQ" placeholder="🔍 اسم المتجر أو لينكه، أو اسم الملف" aria-label="دوّر في ملفات PDF"></div>' +
      '<div id="pdList"></div><div class="st-pg" id="pdPg"></div>';
    root.querySelector("#pdQ").value = q;
    root.querySelector("#pdSeg").onclick = function (ev) { var b = ev.target.closest("[data-f]"); if (!b) return; f = b.dataset.f; page = 1; load(); };
    root.querySelector("#pdQ").oninput = function () { var v = this.value; clearTimeout(qT); qT = setTimeout(function () { q = v.trim(); page = 1; load(); }, 350); };
    root.querySelector("#pdPg").onclick = function (ev) {
      var b = ev.target.closest("[data-pg]"); if (!b || b.disabled) return;
      page = +b.dataset.pg; load();
      var top = root.querySelector(".pd-bar"); if (top.getBoundingClientRect().top < 0) top.scrollIntoView({ behavior: "smooth", block: "start" });
    };
  }
  function draw() {
    var d = data, lg = d.log || {}, items = d.items || [], cn = d.counts || {};
    if (!root.querySelector("#pdList")) shell();
    f = d.f || f; page = d.page || 1;
    H.badge(d.waiting || 0);
    var whyChips = Object.keys(lg.why || {}).map(function (k) { return '<span class="pill">' + e(WHY[k] || k) + " · " + H.fmt(lg.why[k]) + "</span>"; }).join("");
    root.querySelector("#pdTop").innerHTML =
      '<div class="card anim"><div class="pd-sum">' +
        '<div class="pd-n"><b>' + H.fmt(lg.total || 0) + '</b><span>ملف PDF آخر 7 أيام</span></div>' +
        '<div class="pd-n"><b>' + H.fmt(lg.code || 0) + '</b><span>اتقروا بالكود (من غير رصيد)</span></div>' +
        '<div class="pd-n"><b>' + H.fmt(lg.ai || 0) + '</b><span>راحوا للمساعد</span></div>' +
        '<div class="pd-n"><b>' + H.fmt(d.waiting || 0) + '</b><span>محفوظين هنا (' + mb(d.bytes || 0) + " من " + mb(d.maxBytes) + ")</span></div>" +
      "</div>" + (whyChips ? '<div class="pd-why"><span class="hint" style="margin:0">ليه راحوا للمساعد:</span>' + whyChips + "</div>" : "") +
      '<p class="hint" style="margin:10px 0 0">الملف اللي بيتقري كله مش بيتحفظ. اللي ماتضافش كله بيتحفظ هنا ' + H.fmt(d.keepDays) + " يوم بالكتير، وبيتمسح لوحده لو المساحة عدّت " + mb(d.maxBytes) + ".</p></div>";
    root.querySelector("#pdSeg").innerHTML = TABS.map(function (t) { return '<button type="button" data-f="' + t[0] + '"' + (t[0] === f ? ' class="on"' : "") + ">" + t[1] + " (" + H.fmt(cn[t[0]] || 0) + ")</button>"; }).join("");
    var list = root.querySelector("#pdList"), none = function (ic, t) { return '<div class="card pd-empty" style="margin-top:14px"><b>' + (q ? "🔍" : ic) + "</b>" + (q ? "مفيش ملفات مطابقة للبحث." : t) + "</div>"; };
    if (f === "wait") list.innerHTML = items.length ? '<div class="pd-list">' + items.map(item).join("") + "</div>" : none("📕", "مفيش ملفات PDF مستنية. كل اللي اترفع اتقرا كله.");
    else if (f === "ended") list.innerHTML = items.length ? '<div class="card pd-scroll" style="margin-top:14px"><table class="pd-tbl"><thead><tr><th>الملف</th><th>المتجر</th><th>كان ليه</th><th>اتقفل إزاي</th><th>إمتى</th></tr></thead><tbody>' +
        items.map(function (i) { return "<tr><td>" + e(i.title) + "</td><td>" + store(i) + "</td><td>" + e(CODE[i.code] || i.code) + "</td><td>" + e(SOLVED[i.solvedBy] || i.solvedBy) + (i.tryNote && i.solvedBy !== "owner" ? '<div class="pd-raw" style="direction:rtl">' + e(i.tryNote) + "</div>" : "") + "</td><td>" + e(H.ago(i.doneAt)) + "</td></tr>"; }).join("") +
        "</tbody></table></div>" : none("🗂", "مفيش ملفات اتقفلت آخر 30 يوم.");
    else list.innerHTML = (lg.recent || []).length ? '<p class="hint" style="margin:12px 0 0">كل ملفات PDF اللي اترفعت، مش بس اللي فيها مشكلة.</p><div class="card pd-scroll" style="margin-top:8px"><table class="pd-tbl"><thead><tr><th>إمتى</th><th>المتجر</th><th>منين</th><th>صفحات</th><th>وقت القراية</th><th>اتقرا إزاي</th></tr></thead><tbody>' +
        lg.recent.map(function (r) { return "<tr><td>" + e(H.ago(r.at)) + '</td><td><a data-store="' + r.storeId + '" href="#">' + e(r.store || ("#" + r.storeId)) + "</a></td><td>" + e(SRC[r.source] || "—") + "</td><td>" + e(r.pages) + "</td><td>" + H.fmt((+r.ms || 0) / 1000, 1) + " ث</td><td>" + result(r.result) + "</td></tr>"; }).join("") +
        "</tbody></table></div>" : none("🧾", "مفيش ملفات PDF اترفعت آخر 7 أيام.");
    root.querySelector("#pdPg").innerHTML = H.pgHtml(page, d.pages || 1, d.total || 0, function (k) { return H.fmt(k) + " ملف"; });
    list.querySelectorAll("[data-act]").forEach(function (b) { b.onclick = function () { act(b, +b.dataset.id, b.dataset.act); }; });
    list.querySelectorAll("[data-store]").forEach(function (a) { a.onclick = function (ev) { ev.preventDefault(); H.openStore(+a.dataset.store); }; });
    clearTimeout(timer);
    if (f === "wait" && items.some(function (i) { return i.status === "reading"; })) timer = setTimeout(function () { if (document.body.contains(root) && !root.closest("[hidden]")) load(); }, 8000);
  }
  function store(i) { return '<a data-store="' + i.storeId + '" href="#">' + e(i.store) + "</a>"; }

  function item(i) {
    var reading = i.status === "reading";
    var st = reading ? '<span class="pill info">⏳ المساعد بيقراه على حسابنا</span>' : i.code === "partial" ? '<span class="pill warn">⚠️ ناقص</span>' : '<span class="pill err">⚠️ ماتضافش</span>';
    return '<article class="pd-it ' + e(i.status) + '"><div class="pd-h"><b>📕 ' + e(i.title) + "</b>" + st + "</div>" +
      '<div class="pd-meta">المتجر: ' + store(i) + ' · <span dir="ltr">' + e(i.slug) + "</span><br>اتبعت لـ«🎓 علّم مساعدك» " + e(SRC[i.source] || "") +
        "<br>" + (i.pages ? H.fmt(i.pages) + " صفحة · " : "") + mb(i.bytes) + " · " + e(H.ago(i.at)) + ' · <span dir="ltr">' + e(i.fileName) + "</span></div>" +
      '<dl class="pd-dl"><dt>الكود</dt><dd>' + e(why(i.codeWhy)) + (i.codeWhy ? ' <span class="pd-raw">' + e(i.codeWhy) + "</span>" : "") + "</dd>" +
        "<dt>ليه ماتضافش</dt><dd>" + e(CODE[i.code] || i.code) + (i.partId ? " (الجزء اللي اتقرا موجود في داتا التاجر)" : "") + "</dd>" +
        (i.note ? "<dt>التاجر اتقاله</dt><dd>" + e(i.note) + "</dd>" : "") +
        (i.tries ? "<dt>من هنا</dt><dd>" + e(i.tryNote || "") + " · " + H.fmt(i.tries) + " مرة، آخرها " + e(H.ago(i.triedAt)) + "</dd>" : "") + "</dl>" +
      '<div class="pd-b">' + (reading ? "" : '<button type="button" class="btn sm" data-act="reread" data-id="' + i.id + '">🔁 اقراه تاني</button>') +
        (i.file ? '<a class="btn sm ghost" href="' + e(H.fileUrl(i.id)) + '" download>⬇️ نزّل الملف</a>' : '<span class="pill">الملف مش موجود</span>') +
        (reading ? "" : '<button type="button" class="btn sm danger" data-act="delete" data-id="' + i.id + '">🗑 امسح</button>') + "</div>" +
      (reading ? "" : '<p class="hint" style="margin:0">«اقراه تاني» بيقراه بالكود الأول. لو الكود ماقدرش، المساعد بيقراه على حساب Sellybot مش على رصيد التاجر. ولو اتقرا كله بيتضاف لداتا التاجر، والتاجر بيوصله إشعار، والملف بيتمسح.</p>') +
      "</article>";
  }

  async function act(b, id, what) {
    if (what === "delete" && !(await window.sbConfirm("الملف هيتمسح من السيرفر ومش هتقدر تقراه تاني. داتا التاجر مش هتتغير.", { title: "تمسح الملف ده؟", ok: "امسح", danger: true }))) return;
    b.disabled = true; b.classList.add("loading");
    try {
      var r = await H.api(what === "delete" ? "pdf-delete" : "pdf-reread", { id: id });
      if (what === "delete") H.toast("الملف اتمسح");
      else if (r.pending) H.toast("الكود ماقراهوش، فالمساعد بيقراه دلوقتي على حسابنا ⏳");
      else if (r.ok) H.toast("✅ اتقرا كله بالكود (" + H.fmt(r.chars) + " حرف) واتضاف لداتا التاجر");
      else H.toast("الكود قراه، بس ماتضافش: " + r.note, true);
      await load();
    } catch (x) { b.disabled = false; b.classList.remove("loading"); H.toast(x.message, true); }
  }

  function load() {
    if (!data) root.innerHTML = '<div class="card"><div class="skel"></div></div>';
    var my = ++seq;
    return H.api("pdf-kept", null, "&f=" + f + "&page=" + page + "&q=" + encodeURIComponent(q)).then(function (d) { if (my !== seq) return; data = d; draw(); })
      .catch(function (x) { if (data && root.querySelector("#pdList")) H.toast(x.message, true); else root.innerHTML = '<div class="card"><p class="hint">' + e(x.message) + "</p></div>"; });
  }

  window.SbPdf = {
    open: function (el, h) { root = el; H = h; css(); data = null; f = "wait"; page = 1; q = ""; clearTimeout(timer); load(); }
  };
})();
