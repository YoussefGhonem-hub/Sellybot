/* «عرض الشهرين» on every Sellybot page (the user, 2026-12-10: a popup, the home page, an eye-catching look, and the offer first).
   The offer is the plan the admin marks «مرة واحدة لكل تاجر» (api/plans.ashx: p.once). Nothing here is hard-coded: its name, price, old
   price and lines come from that plan, and when the admin hides or deletes it everything below disappears by itself.
   - SBOffer.pick(plans, usedIds)  → the offer plan, or null (also null when this merchant already took it: usedIds = me.onceUsed)
   - SBOffer.first(plans)          → the same list with the offer plan first (and any other order untouched)
   - SBOffer.rib(p)                → the ribbon on top of the offer's card (give the card the class sbo-hot)
   - SBOffer.strip(el, p, href)    → fills the announcement strip at the top of a page (el = an empty <a>)
   - SBOffer.giftBox(p)            → the plan's 🎁 line («متجري» free for the first month) as a box of its own: the ads promise it (the ads person, 2026-12-16)
   - SBOffer.note(el, p)           → the offer over a sign-up form: words only, no link, nothing that takes the visitor away from the form
   - SBOffer.popup(p, o)           → the popup: o.href (a link) or o.onGo (a function), o.key (storage key), o.delay (ms), o.every (hours), o.when() → false = not now
   Drawn with the page's own fonts; its colours are its own (a dark card), so it reads the same in light and dark. No browser dialogs.
   The popup opens at most once per o.every hours on this browser, never over another dialog, never twice on one page. */
(function () {
  "use strict";
  if (window.SBOffer) return;
  var D = document, uid = 0, shown = false;

  function fmt(n) { try { return Number(n).toLocaleString("en-US"); } catch (e) { return String(n); } }   // Latin digits: the pages' own prices are Latin on the landing page and the dashboard
  function esc(s) { return String(s == null ? "" : s).replace(/[&<>"']/g, function (c) { return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]; }); }
  function lsGet(k) { try { return localStorage.getItem(k); } catch (e) { return null; } }
  function lsSet(k, v) { try { localStorage.setItem(k, v); } catch (e) { } }

  var I = {
    bolt: '<path d="M13 2 4 14h7l-1 8 9-12h-7z"/>',
    check: '<path d="m5 12.5 4.5 4.5L19 7.5"/>',
    x: '<path d="M6 6l12 12M18 6 6 18"/>',
    arrow: '<path d="M19 12H5m6-6-6 6 6 6"/>',
    tag: '<path d="M3 12V4h8l10 10-8 8z"/><circle cx="7.5" cy="8.5" r="1.3"/>',
    gift: '<path d="M4 11h16v9H4zM3 7h18v4H3zM12 7v13"/><path d="M12 7S10.5 3 8 3a2 2 0 0 0 0 4h4zm0 0s1.5-4 4-4a2 2 0 0 1 0 4h-4z"/>',
    repeat: '<path d="M17 2l4 4-4 4"/><path d="M3 11V9a3 3 0 0 1 3-3h15"/><path d="M7 22l-4-4 4-4"/><path d="M21 13v2a3 3 0 0 1-3 3H3"/>'
  };
  function ic(n, c) { return '<svg class="sbo-i' + (c ? " " + c : "") + '" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' + I[n] + "</svg>"; }

  // money.js: pounds or dollars (a page without it: pounds)
  function amt(n) { return window.SBMoney ? SBMoney.amt(n) : n; }
  function cu() { return window.SBMoney ? SBMoney.cu() : "ج.م"; }
  function words(s) { return window.SBMoney ? SBMoney.text(s) : s; }
  function price(p) { return amt(p.finalPrice != null ? p.finalPrice : p.priceEgp); }
  function was(p) { return amt(p.priceEgp); }
  function save(p) { return Math.max(0, was(p) - price(p)); }
  function dur(p) { var d = p.durationDays || 60; return d === 30 ? "شهر" : d === 60 ? "شهرين" : fmt(d) + " يوم"; }
  // the lines worth showing: the plan's own, without the «الأبلكيشن هدية» line
  function lines(p, n) {
    var out = [];
    (p.features || []).forEach(function (f) { var t = String(f || "").trim(); if (t && !/^🎁/.test(t) && out.length < n) out.push(t); });
    return out;
  }

  function gift(p) {
    for (var i = 0, f = (p && p.features) || []; i < f.length; i++) { var t = String(f[i] || "").trim(); if (/^🎁/.test(t)) return t.replace(/^🎁\s*/, ""); }
    return "";
  }
  function giftBox(p, giftText) {   // giftText: as in note() below
    var t = giftText == null ? gift(p) : giftText; if (!t) return "";
    return '<div class="sbo-gift">' + ic("gift") + "<span><b>هدية مع العرض: " + esc(t) + "</b>" + (t.indexOf("«متجري»") >= 0 ? "<small>متجر أونلاين باسمك، تبيع منه وتستقبل الأوردرات</small>" : "") + "</span></div>";
  }
  // giftText: instead of the plan's own 🎁 line ("" = none): a clinic or a service business isn't offered a «متجر» (dashboard.html?type=…)
  function note(el, p, giftText) {
    if (!el) return; el.hidden = !p; if (!p) return;
    var t = giftText == null ? gift(p) : giftText; el.className = "sbo-note";
    el.innerHTML = ic("bolt") + "<span><b>" + esc(p.name) + ": " + esc(dur(p)) + " بـ " + fmt(price(p)) + " " + cu() + (was(p) > price(p) ? " بدل <s>" + fmt(was(p)) + "</s>" : "") + "</b>" +
      "<small>" + (t ? "ومعاه " + esc(t) + ". " : "") + "اعمل حسابك وبعدها اختار العرض.</small></span>";
  }

  function pick(plans, used) {
    for (var i = 0; plans && i < plans.length; i++) {
      var p = plans[i];
      if (p && p.once && p.isActive !== false && (!used || used.indexOf(p.id) < 0)) return p;
    }
    return null;
  }
  function first(plans) {
    var a = [], b = [];
    (plans || []).forEach(function (p) { (p.once ? a : b).push(p); });
    return a.concat(b);
  }

  var css =
    ".sbo-hot{position:relative}" +
    ".sbo-hot::before{content:'';position:absolute;inset:-2px;border-radius:inherit;padding:2.5px;pointer-events:none;z-index:1;" +
    "background:linear-gradient(120deg,#ff7a3d,#ffc15e,#ec4a6a,#ff7a3d,#ffc15e);background-size:300% 300%;animation:sbo-ring 5s linear 3;" +
    "-webkit-mask:linear-gradient(#000 0 0) content-box,linear-gradient(#000 0 0);-webkit-mask-composite:xor;mask:linear-gradient(#000 0 0) content-box,linear-gradient(#000 0 0);mask-composite:exclude}" +
    ".sbo-hot{box-shadow:0 22px 60px -14px rgba(255,110,50,.55),0 0 0 1px rgba(255,140,60,.25)!important;overflow:visible!important}" +
    ".sbo-hot::after{display:none!important}" +
    ".sbo-rib{position:absolute;top:-15px;inset-inline:0;margin-inline:auto;width:max-content;max-width:calc(100% - 24px);z-index:3;display:flex;align-items:center;gap:6px;" +
    "padding:6px 14px;border-radius:999px;font-weight:800;font-size:13px;line-height:1.2;font-family:inherit;color:#fff;white-space:nowrap;direction:rtl;" +
    "background:linear-gradient(100deg,#f2561d,#ff8a3d 55%,#ec4a6a);box-shadow:0 8px 22px -6px rgba(240,86,30,.7);overflow:hidden}" +
    ".sbo-rib::after{content:'';position:absolute;top:0;bottom:0;width:40%;left:-60%;background:linear-gradient(100deg,transparent,rgba(255,255,255,.55),transparent);transform:skewX(-20deg);--sbo-t:475%;animation:sbo-shine 3.2s ease-in-out 4}" +
    ".sbo-i{width:1.1em;height:1.1em;flex:none;display:block}" +
    ".sbo-hot .pr b,.sbo-hot .price b,.sbo-hot .pl-price b{background:linear-gradient(100deg,#f2561d,#ec4a6a);-webkit-background-clip:text;background-clip:text;-webkit-text-fill-color:transparent;color:#e8501f}" +
    ".sbo-save{display:inline-flex;align-items:center;gap:6px;margin:8px 0 0;padding:6px 12px;border-radius:12px;font-weight:800;font-size:13.5px;color:#a8330c;background:#fff0e4;border:1px dashed #ff9a5c}" +
    "@media (prefers-color-scheme:dark){:root:not([data-theme=light]) .sbo-save{color:#ffc79e;background:rgba(255,122,61,.14);border-color:rgba(255,154,92,.5)}}" +
    ":root[data-theme=dark] .sbo-save{color:#ffc79e;background:rgba(255,122,61,.14);border-color:rgba(255,154,92,.5)}" +
    ".sbo-gift,.sbo-note{display:flex;align-items:flex-start;gap:10px;text-align:right;direction:rtl;line-height:1.5}" +
    ".sbo-gift b,.sbo-note b{display:block;font-weight:800}.sbo-gift small,.sbo-note small{display:block;font-size:12.5px;font-weight:500;opacity:.9}" +
    ".sbo-gift{margin:0 0 16px;padding:10px 12px;border-radius:14px;font-size:14.5px;color:#14642f;background:#e9f8ee;border:1px solid #a9dfba}" +
    ".sbo-gift .sbo-i,.sbo-note .sbo-i{width:22px;height:22px;margin-top:1px}" +
    ".sbo-note{margin:0 0 16px;padding:11px 14px;border-radius:14px;font-size:15px;color:#a8330c;background:#fff0e4;border:1px solid #ffbf94}" +
    ".sbo-note[hidden]{display:none}.sbo-note.wait{min-height:66px;box-sizing:border-box}.sbo-note s{opacity:.7;font-weight:600}" +
    "@media (prefers-color-scheme:dark){:root:not([data-theme=light]) .sbo-gift{color:#9fe3b5;background:rgba(46,157,91,.16);border-color:rgba(76,194,126,.4)}:root:not([data-theme=light]) .sbo-note{color:#ffc79e;background:rgba(255,122,61,.14);border-color:rgba(255,154,92,.5)}}" +
    ":root[data-theme=dark] .sbo-gift,.sbo-card .sbo-gift{color:#9fe3b5;background:rgba(46,157,91,.16);border-color:rgba(76,194,126,.4)}:root[data-theme=dark] .sbo-note{color:#ffc79e;background:rgba(255,122,61,.14);border-color:rgba(255,154,92,.5)}" +
    ".sbo-card .sbo-gift{color:#fff!important;background:rgba(255,255,255,.12)!important;border-color:rgba(255,210,150,.6)!important}" +
    ".sbo-wide{grid-column:1/-1;display:grid!important;grid-template-columns:1fr;gap:16px 34px;margin-top:14px;padding-top:34px}" +
    ".sbo-wide{align-content:start}" +
    ".sbo-wide .price{margin:10px 0 0}.sbo-wide ul{margin:0 0 16px}.sbo-wide .btn{margin-top:0}" +
    "@media (min-width:900px){.sbo-wide{grid-template-columns:minmax(260px,1fr) 1.5fr;align-items:center;padding:36px 30px 28px}.sbo-wide ul{columns:2;column-gap:28px}.sbo-wide ul>li{break-inside:avoid}}" +
    /* the strip over a page */
    ".sbo-strip{position:relative;z-index:60;display:flex;align-items:center;justify-content:center;gap:10px;flex-wrap:wrap;padding:9px 16px;text-align:center;direction:rtl;text-decoration:none;color:#fff;" +
    "font-weight:700;font-size:14.5px;line-height:1.5;font-family:inherit;background:linear-gradient(100deg,#c93a0c,#f2561d 35%,#ff8a3d 65%,#ec4a6a);background-size:200% 100%;animation:sbo-bg 8s ease-in-out 2 alternate;overflow:hidden}" +
    ".sbo-strip[hidden]{display:none}" +
    ".sbo-strip b{font-weight:900}.sbo-strip s{opacity:.75;font-weight:600}" +
    ".sbo-strip .go{display:inline-flex;align-items:center;gap:6px;padding:3px 12px;border-radius:999px;background:#fff;color:#c93a0c;font-weight:900;font-size:13.5px}" +
    ".sbo-strip .go .sbo-i{width:14px;height:14px}" +
    ".sbo-strip::after{content:'';position:absolute;top:0;bottom:0;width:22%;left:-40%;background:linear-gradient(100deg,transparent,rgba(255,255,255,.35),transparent);transform:skewX(-20deg);--sbo-t:773%;animation:sbo-shine 4.5s ease-in-out 3}" +
    ".sbo-strip>*{position:relative;z-index:1}" +
    /* the popup */
    ".sbo-bg{position:fixed;inset:0;z-index:2147483400;display:grid;place-items:center;padding:18px;direction:rtl;background:rgba(20,10,4,.62);-webkit-backdrop-filter:blur(6px);backdrop-filter:blur(6px);opacity:0;transition:opacity .25s ease}" +
    ".sbo-bg.on{opacity:1}" +
    ".sbo-card{position:relative;width:100%;max-width:410px;max-height:calc(100vh - 36px);overflow:auto;border-radius:28px;padding:30px 24px 22px;text-align:center;color:#fff;font-family:inherit;" +
    "background:radial-gradient(120% 80% at 80% -10%,#ff7a3d 0,rgba(255,122,61,0) 55%),radial-gradient(90% 70% at 0% 110%,#ec4a6a 0,rgba(236,74,106,0) 55%),linear-gradient(160deg,#2b1409,#4a1d0b 60%,#331108);" +
    "box-shadow:0 40px 90px -20px rgba(0,0,0,.7),0 0 0 1px rgba(255,170,110,.35);transform:translateY(24px) scale(.94);transition:transform .35s cubic-bezier(.2,1.2,.3,1)}" +
    ".sbo-bg.on .sbo-card{transform:none}" +
    ".sbo-card *{box-sizing:border-box}" +
    ".sbo-x{position:absolute;top:12px;inset-inline-start:12px;width:36px;height:36px;border-radius:50%;border:0;display:grid;place-items:center;cursor:pointer;color:#fff;background:rgba(255,255,255,.14)}" +
    ".sbo-x:hover{background:rgba(255,255,255,.26)}.sbo-x .sbo-i{width:18px;height:18px}" +
    ".sbo-badge{display:inline-flex;align-items:center;gap:6px;padding:6px 14px;border-radius:999px;font-weight:800;font-size:13px;color:#2b1409;background:linear-gradient(100deg,#ffd27a,#ffab5c)}" +
    ".sbo-badge .sbo-i{width:14px;height:14px}" +
    ".sbo-h{margin:14px 0 2px;font-size:26px;line-height:1.25;font-weight:900;letter-spacing:-.2px}" +
    ".sbo-sub{margin:0;color:#ffd9bd;font-size:15px}" +
    ".sbo-pr{display:flex;align-items:baseline;justify-content:center;gap:10px;margin:16px 0 4px;direction:rtl}" +
    ".sbo-pr b{font-size:64px;line-height:1;font-weight:900;background:linear-gradient(180deg,#fff,#ffd49e);-webkit-background-clip:text;background-clip:text;-webkit-text-fill-color:transparent;filter:drop-shadow(0 6px 18px rgba(255,120,50,.55))}" +
    ".sbo-pr small{font-size:17px;font-weight:800;color:#ffd9bd}" +
    ".sbo-pr s{font-size:22px;font-weight:700;color:#ffb48a;text-decoration-thickness:2px}" +
    ".sbo-sv{display:inline-block;margin:2px 0 14px;padding:5px 14px;border-radius:12px;font-weight:900;font-size:14px;color:#fff;background:rgba(255,255,255,.14);border:1px dashed rgba(255,200,150,.7)}" +
    ".sbo-ul{list-style:none;margin:0 0 18px;padding:0;display:grid;gap:8px;text-align:right}" +
    ".sbo-ul li{display:flex;align-items:flex-start;gap:10px;font-size:14.5px;line-height:1.5;color:#fff0e3}" +
    ".sbo-ul .sbo-i{width:20px;height:20px;padding:3px;border-radius:50%;margin-top:1px;color:#2b1409;background:#ffc27a;stroke-width:3}" +
    ".sbo-go{display:flex;align-items:center;justify-content:center;gap:8px;width:100%;min-height:52px;border:0;border-radius:16px;cursor:pointer;font-weight:900;font-size:17px;line-height:1;font-family:inherit;color:#fff;text-decoration:none;" +
    "background:linear-gradient(100deg,#f2561d,#ff8a3d);box-shadow:0 14px 30px -8px rgba(255,100,40,.8);position:relative;overflow:hidden;transition:transform .15s}" +
    ".sbo-go:hover{transform:translateY(-2px)}.sbo-go:active{transform:none}" +
    ".sbo-go::after{content:'';position:absolute;top:0;bottom:0;width:30%;left:-50%;background:linear-gradient(100deg,transparent,rgba(255,255,255,.5),transparent);transform:skewX(-20deg);--sbo-t:600%;animation:sbo-shine 2.6s ease-in-out 6}" +
    ".sbo-go .sbo-i{width:20px;height:20px}" +
    ".sbo-no{display:block;margin:10px auto 0;padding:8px 14px;border:0;background:none;cursor:pointer;color:#ffcfae;font-weight:600;font-size:14px;font-family:inherit;text-decoration:underline;text-underline-offset:3px}" +
    ".sbo-fine{margin:6px 0 0;font-size:12.5px;color:#ffb995}" +
    ".sbo-spark{position:absolute;pointer-events:none;border-radius:50%;background:#ffd27a;opacity:0;animation:sbo-tw 3s ease-in-out infinite}" +
    "@media (max-width:560px){.sbo-bg{align-items:end;padding:0}.sbo-card{max-width:none;border-radius:28px 28px 0 0;padding-bottom:calc(22px + env(safe-area-inset-bottom,0px));transform:translateY(100%)}.sbo-pr b{font-size:56px}}" +
    "@keyframes sbo-ring{0%{background-position:0 50%}100%{background-position:300% 50%}}" +
    "@keyframes sbo-shine{0%,55%{transform:translateX(0) skewX(-20deg)}100%{transform:translateX(var(--sbo-t,500%)) skewX(-20deg)}}" +
    "@keyframes sbo-bg{0%{background-position:0 0}100%{background-position:100% 0}}" +
    "@keyframes sbo-tw{0%,100%{opacity:0;transform:scale(.4)}50%{opacity:.9;transform:scale(1)}}" +
    "@media (prefers-reduced-motion:reduce){.sbo-hot::before,.sbo-rib::after,.sbo-strip,.sbo-strip::after,.sbo-go::after,.sbo-spark{animation:none!important}.sbo-card,.sbo-bg{transition:none}}";
  var st = D.createElement("style"); st.id = "sbo-css"; st.textContent = css; (D.head || D.documentElement).appendChild(st);

  function rib(p) {
    var s = save(p);
    return '<span class="sbo-rib">' + ic("bolt") + "عرض " + esc(dur(p)) + (s > 0 ? " · وفّر " + fmt(s) + " " + cu() : "") + "</span>";
  }

  function strip(el, p, href) {
    if (!el || !p) { if (el) el.hidden = true; return; }
    el.className = "sbo-strip"; if (href) el.setAttribute("href", href);
    el.innerHTML = ic("bolt") + "<span><b>" + esc(p.name) + "</b>: " + esc(dur(p)) + " بـ <b>" + fmt(price(p)) + " " + cu() + "</b>" +
      (was(p) > price(p) ? " بدل <s>" + fmt(was(p)) + "</s>" : "") + "</span>" +
      '<span class="go">خد العرض ' + ic("arrow") + "</span>";
    el.hidden = false;
  }

  function popup(p, o) {
    o = o || {};
    if (!p || shown) return false;
    if (o.when && !o.when()) return false;
    if (D.querySelector(".sbd.on, .sbo-bg")) return false;   // another dialog is open: not now
    var key = o.key || "sb-offer-pop", every = (o.every == null ? 12 : o.every) * 36e5, last = +lsGet(key) || 0;
    if (Date.now() - last < every) return false;
    shown = true; lsSet(key, String(Date.now()));
    var id = "sbo" + (++uid), s = save(p), L = lines(p, 3), prev = D.activeElement;
    var bg = D.createElement("div"); bg.className = "sbo-bg"; bg.setAttribute("role", "dialog"); bg.setAttribute("aria-modal", "true"); bg.setAttribute("aria-labelledby", id + "t");
    var go = o.href ? '<a class="sbo-go" href="' + esc(o.href) + '" data-go>' : '<button type="button" class="sbo-go" data-go>';
    bg.innerHTML = '<div class="sbo-card">' +
      '<button type="button" class="sbo-x" aria-label="إغلاق" data-x>' + ic("x") + "</button>" +
      '<span class="sbo-badge">' + ic("tag") + "عرض لمرة واحدة لكل تاجر</span>" +
      '<h2 class="sbo-h" id="' + id + 't">' + esc(p.name) + "</h2>" +
      '<p class="sbo-sub">' + esc(words(p.description) || ("باقة كاملة لـ" + dur(p))) + "</p>" +
      '<div class="sbo-pr"><b>' + fmt(price(p)) + "</b><small>" + cu() + " لـ" + esc(dur(p)) + "</small>" + (was(p) > price(p) ? "<s>" + fmt(was(p)) + "</s>" : "") + "</div>" +
      (s > 0 ? '<div class="sbo-sv">وفّرت ' + fmt(s) + " " + cu() + "</div>" : "") +
      (L.length ? '<ul class="sbo-ul">' + L.map(function (t) { return "<li>" + ic("check") + "<span>" + esc(t) + "</span></li>"; }).join("") + "</ul>" : "") +
      giftBox(p, o.gift) + go + (o.label ? esc(o.label) : "خد العرض دلوقتي") + " " + ic("arrow") + (o.href ? "</a>" : "</button>") +
      '<button type="button" class="sbo-no" data-x>مش دلوقتي</button>' +
      (p.noAppGift ? '<p class="sbo-fine">كود هدية الأبلكيشن مش بيتطبق على العرض ده.</p>' : "") +
      "</div>";
    // a few twinkles behind the price
    var card = bg.firstChild;
    for (var i = 0; i < 7; i++) {
      var sp = D.createElement("i"); sp.className = "sbo-spark"; var z = 4 + Math.round(Math.random() * 5);
      sp.style.cssText = "width:" + z + "px;height:" + z + "px;top:" + (8 + Math.round(Math.random() * 40)) + "%;" + (i % 2 ? "left:" : "right:") + (4 + Math.round(Math.random() * 22)) + "%;animation-delay:" + (Math.random() * 3).toFixed(2) + "s";
      card.appendChild(sp);
    }
    D.body.appendChild(bg);
    var chat = D.getElementById("store-chat-sellybot"), chatWas = chat ? chat.style.display : null; if (chat) chat.style.display = "none";   // Sellybot's own bubble sat over the button on a phone
    requestAnimationFrame(function () { requestAnimationFrame(function () { bg.classList.add("on"); }); });
    var gob = bg.querySelector("[data-go]"); try { gob.focus({ preventScroll: true }); } catch (e) { }
    function close() {
      D.removeEventListener("keydown", key2, true); bg.classList.remove("on");
      if (chat) chat.style.display = chatWas || "";
      setTimeout(function () { if (bg.parentNode) bg.parentNode.removeChild(bg); }, 260);
      try { if (prev && prev.focus) prev.focus({ preventScroll: true }); } catch (e) { }
    }
    function key2(e) {
      if (e.key === "Escape") { e.preventDefault(); close(); }
      else if (e.key === "Tab") {   // the focus stays inside
        var f = bg.querySelectorAll("a[href],button"); if (!f.length) return;
        var a = f[0], z2 = f[f.length - 1];
        if (e.shiftKey && D.activeElement === a) { e.preventDefault(); z2.focus(); } else if (!e.shiftKey && D.activeElement === z2) { e.preventDefault(); a.focus(); }
      }
    }
    D.addEventListener("keydown", key2, true);
    bg.addEventListener("click", function (e) {
      if (e.target === bg || e.target.closest("[data-x]")) { close(); return; }
      if (e.target.closest("[data-go]")) { if (!o.href) { close(); if (o.onGo) o.onGo(p); } else { close(); } }
    });
    if (o.onShow) o.onShow(p);
    return true;
  }

  window.SBOffer = { pick: pick, first: first, rib: rib, gift: gift, giftBox: giftBox, note: note, strip: strip, popup: popup, price: price, save: save, dur: dur };
})();
