// «🔔 إشعار للأبلكيشن» (AppNotify.cs): a notification from the admin to the merchants' phones (Apple's push on an iPhone, the bell in the
// app and in the dashboard). Loaded by admin.html when the page opens; window.SbNotify.preset = store ids ticked in «نشاط التجار».
(function () {
  var H, st = null, aud = "app", picked = null;
  var CSS = "" +
    ".nt-form{display:grid;grid-template-columns:minmax(0,1.3fr) minmax(260px,.8fr);gap:18px;align-items:start}" +
    "@media (max-width:900px){.nt-form{grid-template-columns:1fr}}" +
    ".nt-form label{display:block;font-weight:600;font-size:13.5px;margin:12px 0 6px}" +
    ".nt-form input[type=text],.nt-form textarea,.nt-form select{width:100%;box-sizing:border-box;font:inherit;padding:10px 12px;border-radius:11px;border:1px solid var(--line);background:var(--card);color:var(--ink)}" +
    ".nt-form textarea{min-height:90px;resize:vertical}" +
    ".nt-cnt{float:left;font-weight:500;color:var(--muted);font-size:12px}" +
    ".nt-aud{display:grid;gap:8px}" +
    ".nt-aud label{display:flex;gap:10px;align-items:flex-start;margin:0;padding:10px 12px;border:1px solid var(--line);border-radius:12px;cursor:pointer;font-weight:500}" +
    ".nt-aud label.on{border-color:var(--brand);background:color-mix(in srgb,var(--brand) 8%,var(--card))}" +
    ".nt-aud small{display:block;color:var(--muted);font-size:12px}" +
    ".nt-aud input{margin-top:3px}" +
    ".nt-phone{border-radius:28px;padding:18px 14px 26px;background:linear-gradient(160deg,#3b2a20,#1c1410);min-height:250px}" +
    ".nt-time{color:#fff;text-align:center;font-size:40px;font-weight:300;margin:6px 0 16px}" +
    ".nt-pop{display:flex;gap:10px;align-items:flex-start;background:rgba(255,255,255,.86);backdrop-filter:blur(8px);color:#111;border-radius:16px;padding:10px 12px;direction:rtl}" +
    ".nt-pop .nt-ic{width:34px;height:34px;border-radius:8px;flex:none;background:#fff;display:grid;place-items:center}.nt-pop .nt-ic svg{width:22px;height:26px}" +
    ".nt-pop .g{flex:1;min-width:0}.nt-pop .h{display:flex;font-size:11.5px;color:#555}.nt-pop .h span{margin-inline-start:auto}" +
    ".nt-pop b{display:block;font-size:14px;margin-top:1px;word-wrap:break-word}.nt-pop p{margin:2px 0 0;font-size:13px;white-space:pre-wrap;word-wrap:break-word}" +
    ".nt-send{display:flex;gap:10px;align-items:center;margin-top:16px;flex-wrap:wrap}" +
    ".nt-hist{display:grid;gap:10px}" +
    ".nt-row{display:flex;gap:12px;align-items:flex-start;padding:12px;border:1px solid var(--line);border-radius:12px}" +
    ".nt-row .g{flex:1;min-width:0}.nt-row p{margin:3px 0 0;color:var(--muted);font-size:13px;white-space:pre-wrap}" +
    ".nt-row small{color:var(--muted);font-size:12px;white-space:nowrap}";
  function css() { if (document.getElementById("ntCss")) return; var s = document.createElement("style"); s.id = "ntCss"; s.textContent = CSS; document.head.appendChild(s); }
  function e(s) { return H.esc(s); }
  function n(v) { return H.fmt(v); }
  var AUD = { app: "اللي عندهم الأبلكيشن", all: "كل التجار", ids: "المعلّم عليهم" };

  function draw(root) {
    var s = st, ids = picked || [];
    if (!ids.length && aud === "ids") aud = "app";
    var who = aud === "app" ? s.withApp : aud === "all" ? s.merchants : ids.length;
    root.innerHTML =
      '<div class="kpis" id="ntK"></div>' +
      (s.apns ? '' : '<div class="card" style="margin-bottom:14px;border-color:#e8a33d"><b>⚠️ مفتاح إشعارات آبل مش متحط</b><p class="hint" style="margin:6px 0 0">الإشعار هيظهر في الجرس جوه الأبلكيشن ولوحة التحكم، بس مش هيطلع على شاشة الآيفون وهو مقفول. حط المفتاح من «الإعدادات» ← «🍎 إشعارات iPhone».</p></div>') +
      '<div class="card" style="margin-bottom:16px"><h3 style="margin-top:0">🔔 اكتب الإشعار</h3>' +
      '<div class="nt-form"><div>' +
        '<label for="ntTitle">العنوان <span class="nt-cnt" id="ntTc"></span></label><input type="text" id="ntTitle" maxlength="' + s.maxTitle + '" placeholder="مثلًا: 🎁 عرض جديد على الباقات">' +
        '<label for="ntBody">الكلام (اختياري) <span class="nt-cnt" id="ntBc"></span></label><textarea id="ntBody" maxlength="' + s.maxBody + '" placeholder="سطر أو اتنين، بيظهروا تحت العنوان"></textarea>' +
        '<label for="ntRoute">لما يدوس عليه يفتح</label><select id="ntRoute">' + s.routes.map(function (r) { return '<option value="' + e(r.route) + '">' + e(r.name) + '</option>'; }).join("") + '</select>' +
        '<label>يروح لمين</label><div class="nt-aud" role="radiogroup">' +
          opt("app", "📱 كل اللي عندهم الأبلكيشن", n(s.withApp) + " تاجر · " + n(s.iphones) + " آيفون و" + n(s.androids) + " أندرويد") +
          opt("all", "👥 كل التجار", n(s.merchants) + " تاجر: اللي من غير أبلكيشن بيشوفه في جرس لوحة التحكم") +
          (ids.length ? opt("ids", "✅ المعلّم عليهم في «نشاط التجار»", n(ids.length) + " تاجر") : '') +
        '</div>' +
        '<div class="nt-send"><button class="btn" type="button" id="ntSend">🔔 ابعت لـ ' + n(who) + ' تاجر</button>' +
          '<span class="hint">الأندرويد مالوش إشعار وهو مقفول لسه: بيظهرله أول ما يفتح الأبلكيشن.</span></div>' +
      '</div><div><div class="hint" style="margin:12px 0 6px">شكله على الآيفون</div><div class="nt-phone"><div class="nt-time">9:41</div>' +
        '<div class="nt-pop"><span class="nt-ic" aria-hidden="true"><svg viewBox="12 2 60 72"><path d="M58 22c0-7-7-12-16-12S24 15 24 24s8 12 18 15" fill="none" stroke="#E8774A" stroke-width="9" stroke-linecap="round"/><path d="M26 54c0 7 7 12 16 12s18-5 18-14-8-12-18-15" fill="none" stroke="#3a2a20" stroke-width="9" stroke-linecap="round"/></svg></span><div class="g"><div class="h">Sellybot<span>دلوقتي</span></div><b id="ntPt">العنوان</b><p id="ntPb"></p></div></div>' +
      '</div></div></div></div>' +
      '<div class="card"><h3 style="margin-top:0">اللي اتبعت قبل كده</h3><div class="nt-hist" id="ntH"></div></div>';
    H.kpiCards(root.querySelector("#ntK"), [
      { label: "عندهم الأبلكيشن", ic: "📱", val: s.withApp, sub: "من " + n(s.merchants) + " تاجر", f: function (v) { return n(Math.round(v)); }, hl: true },
      { label: "آيفون", ic: "🍏", val: s.iphones, sub: "بيوصله وهو مقفول", f: function (v) { return n(Math.round(v)); } },
      { label: "أندرويد", ic: "🤖", val: s.androids, sub: "بيوصله لما يفتح", f: function (v) { return n(Math.round(v)); } },
      { label: "إشعارات اتبعتت", ic: "🔔", val: s.history.length, sub: "آخر " + n(15), f: function (v) { return n(Math.round(v)); } },
    ]);
    var t = root.querySelector("#ntTitle"), b = root.querySelector("#ntBody");
    try { var keep = JSON.parse(sessionStorage.getItem("nt-draft") || "{}"); t.value = keep.t || ""; b.value = keep.b || ""; if (keep.r) root.querySelector("#ntRoute").value = keep.r; } catch (x) { }
    function paint() {
      root.querySelector("#ntTc").textContent = n(t.value.length) + " / " + n(s.maxTitle);
      root.querySelector("#ntBc").textContent = n(b.value.length) + " / " + n(s.maxBody);
      root.querySelector("#ntPt").textContent = t.value.trim() || "العنوان";
      root.querySelector("#ntPb").textContent = b.value.trim();
      try { sessionStorage.setItem("nt-draft", JSON.stringify({ t: t.value, b: b.value, r: root.querySelector("#ntRoute").value })); } catch (x) { }
    }
    t.oninput = b.oninput = root.querySelector("#ntRoute").onchange = paint; paint();
    root.querySelectorAll(".nt-aud input").forEach(function (r) { r.onchange = function () { aud = r.value; draw(root); }; });
    root.querySelector("#ntSend").onclick = function () { send(root, this, who); };
    hist(root);
  }
  function opt(v, title, sub) {
    return '<label class="' + (aud === v ? "on" : "") + '"><input type="radio" name="ntAud" value="' + v + '"' + (aud === v ? " checked" : "") + '><span><b>' + title + '</b><small>' + sub + '</small></span></label>';
  }
  function hist(root) {
    var h = st.history, el = root.querySelector("#ntH");
    var names = {}; st.routes.forEach(function (r) { names[r.route] = r.name; });
    el.innerHTML = h.length ? h.map(function (x) {
      return '<div class="nt-row"><span style="font-size:20px">🔔</span><div class="g"><b>' + e(x.title) + '</b>' + (x.body ? '<p>' + e(x.body) + '</p>' : '') +
        '<div class="hint" style="margin-top:6px">' + e(AUD[x.audience] || x.audience) + ' · ' + n(x.stores) + ' تاجر · ' + n(x.phones) + ' موبايل · بيفتح ' + e(names[x.route] || x.route) + '</div></div>' +
        '<small>' + H.ago(x.at) + '</small></div>';
    }).join("") : '<div class="hint">لسه مابعتّش إشعارات.</div>';
  }
  async function send(root, btn, who) {
    var t = root.querySelector("#ntTitle").value.trim(), b = root.querySelector("#ntBody").value.trim();
    if (t.length < 2) { H.toast("اكتب عنوان الإشعار.", true); root.querySelector("#ntTitle").focus(); return; }
    var yes = await window.sbConfirm("هيوصل لـ " + n(who) + " تاجر دلوقتي، ومش هينفع ترجّعه.", { title: "تبعت الإشعار؟", ok: "🔔 ابعت" });
    if (!yes) return;
    btn.disabled = true;
    try {
      var r = await H.api("app-notify", { title: t, body: b, route: root.querySelector("#ntRoute").value, audience: aud, ids: aud === "ids" ? picked : [] });
      H.toast("🔔 اتبعت لـ " + n(r.sent) + " تاجر (" + n(r.phones) + " موبايل) ✅");
      try { sessionStorage.removeItem("nt-draft"); } catch (x) { }
      st = r; if (aud === "ids") { picked = null; aud = "app"; }
      draw(root);
    } catch (x) { H.toast(x.message, true); btn.disabled = false; }
  }

  window.SbNotify = {
    preset: null,
    page: function (root, h) {
      H = h; css();
      if (window.SbNotify.preset) { picked = window.SbNotify.preset; aud = "ids"; window.SbNotify.preset = null; }
      root.innerHTML = '<div class="card"><div class="hint">بنحمّل…</div></div>';
      H.api("app-notify").then(function (s) { st = s; draw(root); }).catch(function (x) { root.innerHTML = '<div class="card"><p class="hint">' + e(x.message) + '</p></div>'; });
    }
  };
})();
