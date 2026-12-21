// «🎯 من الإعلان للاشتراك» (Funnel.cs, the user 2026-12-03: «صفحه بتوضح الاحصائيات دي بشكل مفصل وحاجه اوتوماتيك تظهرلي لو فيه مشكلة في الـ CRO
// تظهرلي الاسباب»): the alerts first (what's wrong, why, what to do, message the stores it's about), then the numbers: the steps from a visit
// to a paid plan, where sign-ups came from, day by day, trials ending in 3 days, the sign-up form's errors. GET superadmin.ashx?action=funnel&days=N
// The phone app's twin: mobile-app/app/lib/features/merchants/funnel_screen.dart
// (2026-12-13, the user: every list 10 a page) the alerts, the trials ending, day by day and the form's errors are paged here, 10 a page
// (they come whole: a fixed number of days, or one row a kind); a new period goes back to page 1 of each.
(function () {
  var H, days = 14, data = null, pg = { al: 1, end: 1, day: 1, err: 1 };
  function e(s) { return H.esc(s == null ? "" : String(s)); }
  // the server writes its numbers in Latin digits; the admin reads Arabic ones everywhere else
  function ar(s) { return String(s == null ? "" : s).replace(/[0-9]/g, function (d) { return "٠١٢٣٤٥٦٧٨٩"[d]; }).replace(/%/g, "٪"); }
  function n(v) { return H.fmt(v || 0); }
  function pct(a, b) { return b > 0 ? Math.round(1000 * a / b) / 10 : null; }
  function pctTxt(a, b) { var p = pct(a, b); return p == null ? "—" : n(p) + "٪"; }
  var SRC = { fb: ["📣", "من إعلانات فيسبوك وإنستجرام", "سجّلوا من الموقع وجايين من فيسبوك أو إنستجرام (إعلان أو بوست)"],
              web: ["🌐", "من الموقع (مش من فيسبوك)", "جوجل، أو كتبوا العنوان، أو لينك من مكان تاني"],
              other: ["📱", "من الأبلكيشن أو الواتساب", "أو اتسجلوا قبل ما نبدأ نعرف المصدر (30 نوفمبر بالليل)"] };
  var LV = { red: ["🔴", "cr-red"], amber: ["🟠", "cr-amber"], green: ["✅", "cr-green"], info: ["ℹ️", "cr-info"] };
  var GO = { reqs: "📥 افتح طلبات الاشتراك", meta: "📨 افتح مسنجر وإنستجرام" };

  function css() {
    if (document.getElementById("crCss")) return;
    var s = document.createElement("style"); s.id = "crCss";
    s.textContent =
      ".cr-bar{display:flex;align-items:center;gap:10px;flex-wrap:wrap;margin-bottom:14px}.cr-bar .hint{margin:0}" +
      ".cr-alerts{display:grid;gap:12px;margin-bottom:18px}" +
      ".cr-al{background:var(--card);border:1px solid var(--line);border-inline-start:5px solid var(--muted);border-radius:16px;padding:14px 16px;box-shadow:var(--shadow)}" +
      ".cr-al.cr-red{border-inline-start-color:var(--err)}.cr-al.cr-amber{border-inline-start-color:var(--warn)}.cr-al.cr-green{border-inline-start-color:var(--ok)}.cr-al.cr-info{border-inline-start-color:var(--info)}" +
      ".cr-al h4{margin:0 0 4px;font-size:15.5px;line-height:1.5}.cr-al .cr-v{color:var(--muted);font-size:13px;margin-bottom:6px}" +
      ".cr-al .cr-cols{display:grid;grid-template-columns:1fr 1fr;gap:6px 18px}.cr-al ul{margin:4px 0 0;padding-inline-start:18px;font-size:13.5px;line-height:1.75}" +
      ".cr-al .cr-lbl{font-size:12.5px;font-weight:700;color:var(--muted);margin-top:4px}.cr-al .cr-act{display:flex;gap:8px;flex-wrap:wrap;margin-top:10px}" +
      "@media(max-width:760px){.cr-al .cr-cols{grid-template-columns:1fr}}" +
      ".cr-steps{display:grid;gap:8px}.cr-step{display:grid;grid-template-columns:minmax(150px,240px) 1fr auto;gap:10px;align-items:center;font-size:13.5px}" +
      ".cr-track{height:22px;background:var(--soft);border-radius:8px;overflow:hidden}.cr-fill{height:100%;background:var(--brand);border-radius:8px;min-width:2px;transition:width .6s}" +
      ".cr-step .cr-n{font-weight:700;white-space:nowrap}.cr-step .cr-p{color:var(--muted);font-weight:400;font-size:12px}" +
      "@media(max-width:620px){.cr-step{grid-template-columns:1fr auto}.cr-step .cr-track{grid-column:1/-1;order:3}}" +
      ".cr-grid2{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:16px;margin-bottom:16px}.cr-grid2>*{min-width:0}@media(max-width:980px){.cr-grid2{grid-template-columns:minmax(0,1fr)}}#croRoot{min-width:0}#croRoot .card{min-width:0}" +
      ".cr-mini{display:inline-block;height:8px;background:var(--brand);border-radius:4px;vertical-align:middle;margin-inline-start:6px}" +
      ".cr-chip{display:inline-block;padding:1px 8px;border-radius:999px;font-size:12px;margin:1px 2px;background:var(--soft);color:var(--muted)}.cr-chip.ok{background:#e6f6ec;color:#1f7a45}.cr-chip.no{background:#fdecea;color:#a3271b}" +
      "[data-theme=dark] .cr-chip.ok{background:#173726;color:#8be0ad}[data-theme=dark] .cr-chip.no{background:#3d1714;color:#f19a90}";
    document.head.appendChild(s);
  }

  function page(root, h) {
    H = h; css();
    root.innerHTML = '<div class="card"><div class="skel"></div></div>';
    load(root);
  }
  function load(root) {
    H.api("funnel", null, "&days=" + days).then(function (d) { data = d; draw(root); if (window.sbCroBadge) window.sbCroBadge(d); })
      .catch(function (x) { root.innerHTML = '<div class="card"><p class="sub">' + e(x.message) + '</p></div>'; });
  }

  function draw(root) {
    var d = data, t = d.totals, p = d.prev, v = d.visits;
    root.innerHTML =
      '<div class="cr-bar"><div class="seg" id="crDays">' + [7, 14, 30].map(function (k) { return '<button type="button" data-d="' + k + '"' + (k === days ? ' class="on"' : '') + '>آخر ' + n(k) + ' يوم</button>'; }).join("") + '</div>' +
        '<span class="hint">من ' + H.date(d.from + "T12:00:00Z") + ' لحد النهارده · مقارنة بالـ ' + n(d.days) + ' يوم اللي قبلهم</span><span class="space"></span>' +
        '<button class="btn ghost sm" type="button" id="crRe">🔄 حدّث</button></div>' +
      '<h3 style="margin:4px 0 10px">🚨 التنبيهات</h3><p class="sub" style="margin:-6px 0 12px">بتتحسب لوحدها من الأرقام كل ما تفتح الصفحة. اللي بالأحمر محتاج تتصرف فيه النهارده.</p>' +
      '<div class="cr-alerts" data-cpt="al" data-cpb="al"></div><div class="st-pg" data-cp="al" style="margin:-6px 0 18px"></div>' +
      '<div class="kpis" id="crK"></div>' +
      '<div class="card" style="margin-bottom:16px"><h3>🪜 الخطوات من أول زيارة لحد الدفع</h3><p class="sub">كل خطوة جنبها نسبتها من الخطوة اللي قبلها. أقصر عمود هو المكان اللي الناس بتقع فيه.</p><div class="cr-steps">' + steps(d.steps) + '</div>' +
        (d.since && d.since.visits ? '<p class="hint" style="margin-top:10px">👀 الزيارات وفتح الفورم بيتسجلوا من ' + H.date(d.since.visits) + '. قبلها الأرقام دي صفر. من 21 ديسمبر كل زائر بيتحسب مرة واحدة في اليوم، والروبوتات (زي روبوت فيسبوك) مش بتتحسب، فالأرقام من اليوم ده أقل من اللي قبلها.</p>' : '') + '</div>' +
      '<div class="cr-grid2"><div class="card"><h3>📍 جايين منين</h3><div class="tbl-wrap"><table><thead><tr><th>المصدر</th><th>سجّلوا</th><th>المجانية</th><th>داتا</th><th>قناة</th><th>طلبوا باقة</th><th>دفعوا</th></tr></thead><tbody>' + sources(d.sources) + '</tbody></table></div></div>' +
        '<div class="card" data-cpt="end"><h3>⏳ تجارب بتخلص خلال ٣ أيام</h3><div data-cpb="end"></div><div class="st-pg" data-cp="end"></div></div></div>' +
      '<div class="card" style="margin-bottom:16px" data-cpt="day"><h3>📅 يوم بيوم</h3><div class="tbl-wrap"><table style="min-width:760px"><thead><tr><th>اليوم</th><th>زيارات</th><th>فتحوا الفورم</th><th>سجّلوا</th><th>📣 فيسبوك</th><th>🌐 موقع</th><th>📱 تاني</th><th>المجانية</th><th>داتا</th><th>قناة</th><th>طلبوا</th><th>دفعوا</th></tr></thead><tbody data-cpb="day"></tbody></table></div><div class="st-pg" data-cp="day"></div></div>' +
      '<div class="cr-grid2"><div class="card" data-cpt="err"><h3>📝 أخطاء فورم التسجيل</h3><div data-cpb="err"></div><div class="st-pg" data-cp="err"></div></div>' +
        '<div class="card"><h3>⏱️ بسرعة ولا ببطء؟</h3>' + timing(d) + '</div></div>';
    H.kpiCards(root.querySelector("#crK"), [
      // «صفحة الإعلان» = go.html (/go), the ads' own landing page
      { label: "زيارات", ic: "👀", val: v.total, sub: "منهم " + n(v.ad) + " من الإعلانات · " + n(v.go || 0) + " على صفحة الإعلان" + trend(v.total, v.prev), f: function (x) { return n(Math.round(x)); } },
      { label: "سجّلوا", ic: "🙋", val: t.signups, sub: n(t.fb) + " من فيسبوك/إنستجرام" + trend(t.signups, p.signups), f: function (x) { return n(Math.round(x)); }, hl: true },
      { label: "بدأوا المجانية", ic: "🎁", val: t.trial, sub: pctTxt(t.trial, t.signups) + " من اللي سجّلوا", f: function (x) { return n(Math.round(x)); } },
      { label: "ضافوا داتا", ic: "📚", val: t.data, sub: pctTxt(t.data, t.trial) + " من اللي بدأوا", f: function (x) { return n(Math.round(x)); } },
      { label: "ربطوا قناة", ic: "🔗", val: t.linked, sub: "واتساب " + n(t.wa) + " · ماسنجر " + n(t.fbLinked) + " · إنستجرام " + n(t.ig) + " · تيليجرام " + n(t.tg), f: function (x) { return n(Math.round(x)); } },
      { label: "دفعوا", ic: "💎", val: t.paid, sub: n(t.asked) + " طلبوا باقة · " + n(t.paidEgp) + " ج.م", f: function (x) { return n(Math.round(x)); } },
    ]);
    root.querySelector("#crDays").onclick = function (ev) { var b = ev.target.closest("button"); if (!b) return; days = +b.dataset.d; pg = { al: 1, end: 1, day: 1, err: 1 }; root.innerHTML = '<div class="card"><div class="skel"></div></div>'; load(root); };
    root.querySelector("#crRe").onclick = function () { load(root); };
    ["al", "end", "day", "err"].forEach(function (k) { part(root, k); });
    // one listener for the buttons inside the paged parts (they are drawn again on each page)
    root.onclick = function (ev) {
      var t = ev.target, b;
      if ((b = t.closest("[data-cr-msg]"))) { var a = data.alerts[+b.dataset.crMsg]; H.msg(a.ids, a.idea); }
      else if ((b = t.closest("[data-cr-go]"))) H.go(b.dataset.crGo);
      else if (t.closest("#crEndMsg")) H.msg(data.ending.map(function (x) { return x.id; }));
      else if ((b = t.closest("[data-cp] [data-pg]")) && !b.disabled) {
        var k = b.closest("[data-cp]").dataset.cp, top = root.querySelector('[data-cpt="' + k + '"]');
        pg[k] = +b.dataset.pg; part(root, k);
        if (top && top.getBoundingClientRect().top < 0) top.scrollIntoView({ behavior: "smooth", block: "start" });
      }
    };
  }

  // the paged parts: 10 a page of the list d already has
  var PARTS = {
    al: { list: function (d) { return d.alerts; }, say: function (k) { return n(k) + " تنبيه"; }, draw: function (d, l, from) { return l.map(function (a, i) { return alertCard(a, from + i); }).join(""); } },
    end: { list: function (d) { return d.ending; }, say: function (k) { return n(k) + " تجربة"; }, draw: function (d, l) { return ending(d.ending, l); } },
    day: { list: function (d) { return d.daily.slice().reverse(); }, say: function (k) { return n(k) + " يوم"; }, draw: function (d, l) { return daily(d.daily, l); } },
    err: { list: function (d) { return d.errors; }, say: function (k) { return n(k) + " سبب"; }, draw: function (d, l) { return errors(d.errors, l); } },
  };
  function part(root, k) {
    var P = PARTS[k], all = P.list(data) || [], pages = Math.max(1, Math.ceil(all.length / 10));
    pg[k] = Math.max(1, Math.min(pg[k], pages));
    var from = (pg[k] - 1) * 10, box = root.querySelector('[data-cpb="' + k + '"]'), nav = root.querySelector('[data-cp="' + k + '"]');
    if (box) box.innerHTML = P.draw(data, all.slice(from, from + 10), from);
    if (nav) nav.innerHTML = all.length > 10 ? H.pgHtml(pg[k], pages, all.length, P.say) : "";
  }

  function trend(now, before) {
    if (!before) return "";
    var ch = Math.round(100 * (now - before) / before);
    return " · " + (ch >= 0 ? "▲ " : "▼ ") + n(Math.abs(ch)) + "٪ عن اللي قبلها";
  }

  function alertCard(a, i) {
    var lv = LV[a.level] || LV.info;
    var act = "";
    if (a.go === "message" && a.ids && a.ids.length) act += '<button class="btn sm" type="button" data-cr-msg="' + i + '">✉️ ابعتلهم رسالة واتساب (' + n(a.ids.length) + ')</button>';
    if (GO[a.go]) act += '<button class="btn sm" type="button" data-cr-go="' + e(a.go) + '">' + GO[a.go] + '</button>';
    var why = a.why && a.why.length ? '<div><div class="cr-lbl">ليه؟</div><ul>' + a.why.map(function (w) { return '<li>' + e(ar(w)) + '</li>'; }).join("") + '</ul></div>' : "";
    var fix = a.fix && a.fix.length ? '<div><div class="cr-lbl">تعمل إيه؟</div><ul>' + a.fix.map(function (w) { return '<li>' + e(ar(w)) + '</li>'; }).join("") + '</ul></div>' : "";
    return '<div class="cr-al ' + lv[1] + '"><h4>' + (String(a.title).indexOf(lv[0]) === 0 ? '' : lv[0] + ' ') + e(ar(a.title)) + '</h4>' +
      (a.value || a.target ? '<div class="cr-v">' + e(ar(a.value)) + (a.value && a.target ? ' · ' : '') + e(ar(a.target)) + '</div>' : '') +
      (why || fix ? '<div class="cr-cols">' + why + fix + '</div>' : '') + (act ? '<div class="cr-act">' + act + '</div>' : '') + '</div>';
  }

  function steps(S) {
    var max = Math.max.apply(null, S.map(function (s) { return s.n || 0; }).concat([1]));
    return S.map(function (s) {
      return '<div class="cr-step"><span>' + e(s.label) + '</span><div class="cr-track"><div class="cr-fill" style="width:' + (100 * (s.n || 0) / max) + '%"></div></div>' +
        '<span class="cr-n">' + n(s.n) + (s.pct != null ? ' <span class="cr-p">(' + n(s.pct) + '٪ من اللي قبلها)</span>' : '') + '</span></div>';
    }).join("");
  }

  function cell(a, b) { return n(a) + (b > 0 && a !== b ? ' <span class="hint" style="font-size:11px">' + pctTxt(a, b) + '</span>' : ''); }
  function sources(L) {
    return L.map(function (s) {
      var m = SRC[s.key] || ["", s.key, ""];
      return '<tr><td>' + m[0] + ' <b>' + e(m[1]) + '</b><div class="hint" style="font-size:11.5px">' + e(m[2]) + '</div></td><td>' + n(s.signups) + '</td><td>' + cell(s.trial, s.signups) + '</td><td>' + cell(s.data, s.signups) +
        '</td><td>' + cell(s.linked, s.signups) + '</td><td>' + cell(s.asked, s.signups) + '</td><td>' + cell(s.paid, s.signups) + '</td></tr>';
    }).join("");
  }

  // D = every day (for the longest bar), rows = the days on this page, newest first
  function daily(D, rows) {
    var max = Math.max.apply(null, D.map(function (x) { return x.signups; }).concat([1]));
    return rows.map(function (x) {
      return '<tr><td>' + H.date(x.day + "T12:00:00Z") + '</td><td>' + n(x.visits) + '</td><td>' + n(x.form) + '</td><td><b>' + n(x.signups) + '</b><span class="cr-mini" style="width:' + Math.round(40 * x.signups / max) + 'px"></span></td><td>' + n(x.fb) +
        '</td><td>' + n(x.web) + '</td><td>' + n(x.other) + '</td><td>' + n(x.trial) + '</td><td>' + n(x.data) + '</td><td>' + n(x.linked) + '</td><td>' + n(x.asked) + '</td><td>' + n(x.paid) + '</td></tr>';
    }).join("");
  }

  // L = every one (the message goes to all of them), rows = the ones on this page
  function ending(L, rows) {
    if (!L.length) return '<p class="sub">مفيش تجارب بتخلص خلال ٣ أيام.</p>';
    return '<p class="sub">قبل ما الحساب يتقفل: اللي مش رابط قناة أو مفيش عنده داتا ماشافش المساعد بيشتغل.</p><div class="tbl-wrap"><table><thead><tr><th>المتجر</th><th>بتخلص</th><th>الحالة</th></tr></thead><tbody>' +
      rows.map(function (x) {
        return '<tr><td><b>' + e(x.name) + '</b><div class="hint" style="font-size:11.5px"><bdi dir="ltr">' + e(x.slug) + '</bdi></div></td><td>' + H.date(x.ends) + '</td><td>' +
          '<span class="cr-chip ' + (x.data ? 'ok' : 'no') + '">📚 ' + (x.data ? 'فيه داتا' : 'مفيش داتا') + '</span><span class="cr-chip ' + (x.linked ? 'ok' : 'no') + '">🔗 ' + (x.linked ? 'رابط قناة' : 'مش رابط') + '</span>' +
          (x.answered ? '<span class="cr-chip ok">💬 المساعد رد</span>' : '') + '</td></tr>';
      }).join("") + '</tbody></table></div><div class="cr-act" style="margin-top:10px"><button class="btn sm" type="button" id="crEndMsg">✉️ ابعتلهم كلهم رسالة واتساب (' + n(L.length) + ')</button></div>';
  }

  // L = every reason (the shares and the longest bar), rows = the ones on this page
  function errors(L, rows) {
    if (!L.length) return '<p class="sub">مفيش أخطاء اتسجلت في الفترة دي (بتتسجل من يوم ما الصفحة دي اتعملت).</p>';
    var tot = L.reduce(function (s, x) { return s + x.n; }, 0);
    return '<p class="sub">كل مرة الفورم رفض التسجيل، وسببها. كتير «الإيميل عنده حساب» = ناس نسيوا إنهم سجّلوا قبل كده.</p><div class="cr-steps">' + rows.map(function (x) {
      return '<div class="cr-step"><span>' + e(x.text) + '</span><div class="cr-track"><div class="cr-fill" style="width:' + (100 * x.n / L[0].n) + '%;background:var(--warn)"></div></div><span class="cr-n">' + n(x.n) + ' <span class="cr-p">(' + pctTxt(x.n, tot) + ')</span></span></div>';
    }).join("") + '</div>';
  }

  function timing(d) {
    var tm = d.timing || {}, en = d.ended || {}, w = d.waits || {};
    function line(ic, t) { return '<li>' + ic + ' ' + t + '</li>'; }
    return '<ul style="margin:0;padding-inline-start:18px;line-height:2;font-size:13.5px">' +
      line("🎁", "اختاروا «المجانية» في أول ٥ دقايق: <b>" + n(tm.trial5m) + "</b> · بعدها: <b>" + n(tm.trialLater) + "</b>") +
      line("📚", "ضافوا داتا في أول ٢٤ ساعة: <b>" + n(tm.data24) + "</b> · بعدها: <b>" + n(tm.dataLater) + "</b>") +
      line("🔒", "تجارب خلصت في الفترة دي: <b>" + n(en.n) + "</b> · طلبوا باقة أو دفعوا: <b>" + n(en.asked) + "</b> · من غير داتا خالص: <b>" + n(en.noData) + "</b>") +
      line("📥", "طلبات اشتراك مستنية من أكتر من ١٢ ساعة: <b>" + n(w.plan) + "</b>" + (w.plan ? " (أقدمها من " + n(w.planHours) + " ساعة)" : "")) +
      line("📨", "طلبات ربط ماسنجر مستنية من أكتر من ١٢ ساعة: <b>" + n(w.meta) + "</b>") + '</ul>';
  }

  window.SbFunnel = { page: page };
})();
