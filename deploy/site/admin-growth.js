// admin.html «👥 التجار» (MerchantReach.cs, the user 2026-11-29), loaded the first time one of its pages opens:
//   SbGrowth.phones(root, H)  «📱 أرقام التجار»: every owner's WhatsApp number, filter, tick, write one message, it goes out from
//                             Sellybot's own number at the safe pace (the offers' gap, daily cap, no nights, «وقف»); progress,
//                             each number's result, pause / go on / stop
//   SbGrowth.activity(root, H) «📈 نشاط التجار»: last seen, days in the last 7 / 30, web or app, what they did, days left; quick contact
//   SbGrowth.welcome(root, H)  the welcome card in «الإعدادات»: on/off, the text, the links, a preview
//   SbGrowth.hellos(root, H)   «رسايل الترحيب بعد الربط» in «الإعدادات»: one card per kind (MerchantHello.cs), on/off, the text, a preview
// H = admin.html's helpers: api, toast, esc, fmt, date, ago, daysLeft, go, kpiCards
(function () {
  "use strict";
  var H, data = null, pick = {}, withC = false, mpF = "all", mpPage = 1, MP_PER = 10, maF = "all", maCh = "all", maSort = "last", maPage = 1, maPick = {}, maList = [], poll = null, openResults = null;

  var CSS = '' +
    '.gr-top{display:grid;grid-template-columns:1.25fr 1fr;gap:16px;margin-bottom:16px}@media (max-width:1000px){.gr-top{grid-template-columns:1fr}}' +
    '.gr-ideas{display:flex;flex-wrap:wrap;gap:6px;align-items:center;margin:10px 0 12px}.gr-ideas b{font-size:13px;color:var(--muted);margin-inline-end:4px}' +
    '.gr-idea{border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:999px;padding:5px 11px;font:inherit;font-size:13px;cursor:pointer}.gr-idea:hover{border-color:var(--brand)}.gr-idea.on{background:var(--brand);border-color:var(--brand);color:#fff}' +
    '.gr-ta{width:100%;min-height:120px;resize:vertical;font:inherit;padding:12px;border-radius:12px;border:1px solid var(--line);background:var(--soft);color:var(--ink);box-sizing:border-box}' +
    '.gr-prev{white-space:pre-wrap;background:var(--soft);border:1px dashed var(--line);border-radius:12px;padding:12px;font-size:13.5px;line-height:1.7;margin-top:10px;overflow-wrap:anywhere}' +
    '.gr-bar{height:10px;border-radius:999px;background:var(--soft);border:1px solid var(--line);overflow:hidden;display:flex;margin:10px 0 6px}' +
    '.gr-bar i{display:block;height:100%}.gr-bar .s{background:var(--ok)}.gr-bar .f{background:var(--err)}.gr-bar .k{background:var(--muted)}' +
    '.gr-nums{display:flex;flex-wrap:wrap;gap:6px 14px;font-size:13px;color:var(--muted)}.gr-nums b{color:var(--ink)}' +
    '.gr-tool{display:flex;flex-wrap:wrap;gap:10px;align-items:center;margin-bottom:12px}.gr-tool .search{flex:1 1 220px}' +
    '.gr-ck{width:18px;height:18px;accent-color:var(--brand);cursor:pointer}' +
    '.gr-did{display:flex;flex-wrap:wrap;gap:4px}.gr-did .pill{font-size:11.5px;padding:2px 8px}' +
    '.gr-did .pill.no{opacity:.45}' +
    'tr.gr-off td{opacity:.55}' +
    '.gr-lnk{display:grid;grid-template-columns:1fr 1.4fr auto;gap:8px;margin-top:8px;align-items:center}@media (max-width:640px){.gr-lnk{grid-template-columns:1fr auto}.gr-lnk .u{grid-column:1/-1;grid-row:2}}' +
    '.gr-lnk input{min-width:0}' +
    '.gr-res{max-height:340px;overflow:auto;border:1px solid var(--line);border-radius:12px;margin-top:10px}' +
    '.gr-res table{min-width:520px}' +
    '.gr-sum{display:grid;grid-template-columns:repeat(auto-fit,minmax(118px,1fr));gap:8px;margin:12px 0 4px}' +
    '.gr-sum button{border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:14px;padding:10px 12px;text-align:start;cursor:pointer;font:inherit}' +
    '.gr-sum button b{display:block;font-size:22px;line-height:1.2}.gr-sum button span{font-size:12.5px;color:var(--muted)}' +
    '.gr-sum button.on{border-color:var(--brand);box-shadow:0 0 0 2px color-mix(in srgb,var(--brand) 25%,transparent)}' +
    '.gr-sum .t-ok b{color:var(--ok)}.gr-sum .t-bad b{color:var(--err)}.gr-sum .t-out b{color:#c98a12}' +
    '.gr-bar .o{background:color-mix(in srgb,var(--ok) 45%,transparent)}' +
    '.gr-acts{display:flex;flex-wrap:wrap;gap:8px;margin-top:12px}' +
    '.gr-hl{display:flex;flex-wrap:wrap;gap:6px;margin-top:4px}.gr-hl .pill{font-size:12px}' +
    '.gr-sel{position:sticky;bottom:10px;z-index:5;display:flex;align-items:center;gap:10px;flex-wrap:wrap;background:var(--card);border:1px solid var(--line);box-shadow:var(--lift);border-radius:16px;padding:10px 14px;margin-top:12px}' +
    '.gr-tool label{display:inline;margin:0}.gr-sort{flex:none;width:auto;padding:7px 10px;border-radius:10px;border:1px solid var(--line);background:var(--soft);color:var(--ink);font:inherit;font-size:13px}' +
    // «📱 أرقام التجار»: the services each one uses (svc), 10 a page (gr-pg)
    '.gr-sv{display:flex;flex-wrap:wrap;gap:5px;margin-top:7px;align-items:center}.gr-sv i{width:22px;height:22px;flex:none;display:inline-grid;place-items:center;border-radius:50%;font-style:normal;font-size:11px;font-weight:700;color:#fff;line-height:1;cursor:help}' +
    '.gr-shopl{margin-top:6px;font-size:12.5px;color:var(--ink,inherit)}.gr-shopl .pill{font-size:11px}' +
    '.gr-shopbar{display:flex;flex-wrap:wrap;gap:10px;align-items:center;justify-content:space-between;padding:12px 14px;margin:0 0 12px;border:1px solid var(--line);border-radius:12px;background:var(--soft)}.gr-shopbar[hidden]{display:none}' +
    '.gr-sv i svg{width:22px;height:22px;display:block}.gr-sv i.e{background:var(--soft);border:1px solid var(--line);font-size:13px}.gr-sv i.dim{opacity:.4;filter:grayscale(1)}.gr-sv .none{font-size:12px;color:var(--muted)}' +
    '.gr-pg{display:flex;flex-wrap:wrap;align-items:center;gap:6px;margin-top:12px}.gr-pg .hint{margin:0 0 0 auto}.gr-pg button{min-width:36px;height:34px;padding:0 10px;border-radius:10px;border:1px solid var(--line);background:var(--card);color:var(--ink);font:inherit;font-size:13.5px;cursor:pointer}' +
    '.gr-pg button.on{background:var(--brand);border-color:var(--brand);color:#fff;font-weight:700}.gr-pg button:disabled{opacity:.4;cursor:default}.gr-pg span.gap{color:var(--muted);padding:0 2px}';
  function css() { if (document.getElementById("grCss")) return; var s = document.createElement("style"); s.id = "grCss"; s.textContent = CSS; document.head.appendChild(s); }

  function e(s) { return H.esc(s); }
  // ١ تاجر واحد، ٢ تاجرين، ٣-١٠ تجار، ١١+ تاجر
  function tj(k) { return k === 1 ? "تاجر واحد" : k === 2 ? "تاجرين" : n(k) + (k >= 3 && k <= 10 ? " تجار" : " تاجر"); }
  function n(v) { return H.fmt(v); }
  function DAY() { return 86400000; }
  function ms(iso) { return iso ? new Date(iso).getTime() : 0; }
  // the pace (Offers.Pace): batches of L.batch, gapMin-gapMax seconds apart, then restMin-restMax seconds' rest
  function paceTxt(L) { return L.batch === 1 ? "رسالة كل " + n(Math.round(L.gapMin / 60)) + " لـ " + mins(L.gapMax) + "، " + n(L.daily) + " رسالة في اليوم بالكتير (التلقائية والجماعية مع بعض)، ومفيش إرسال بالليل" : "على دفعات: كل " + n(L.batch || 5) + " رسايل ورا بعض (بين الواحدة والتانية " + n(L.gapMin) + "-" + n(L.gapMax) + " ثانية) وبعدين راحة " + mins(L.restMin) + " لـ " + mins(L.restMax) + "، " + n(L.daily) + " رسالة في اليوم بالكتير، ومفيش إرسال بالليل"; }
  function mins(sec) { var m = Math.round((+sec || 0) / 60); return sec < 60 ? n(sec) + " ثانية" : m === 1 ? "دقيقة" : m === 2 ? "دقيقتين" : n(m) + (m <= 10 ? " دقايق" : " دقيقة"); }
  function etaMin(k, L) {
    var b = Math.max(1, L.batch || 5), gap = ((L.gapMin || 10) + (L.gapMax || 20)) / 2, rest = ((L.restMin || 180) + (L.restMax || 300)) / 2;
    return Math.ceil((k * gap + Math.max(0, Math.ceil(k / b) - 1) * (rest - gap)) / 60);
  }
  function phoneTxt(p) { return p ? "+" + p : "—"; }
  function waLink(p, text) { return "https://wa.me/" + encodeURIComponent(p) + (text ? "?text=" + encodeURIComponent(text) : ""); }
  var VIA = { web: "🌐 الموقع", app: "📱 التطبيق", desk: "🖥️ برنامج الكمبيوتر" };
  var PLAT = { android: "أندرويد", ios: "آيفون", windows: "ويندوز", mac: "ماك", linux: "لينكس", other: "" };
  function where(m) { if (!m.via) return ""; var p = PLAT[m.platform] || ""; return (VIA[m.via] || m.via) + (p ? " · " + p : "") + (m.appVer ? ' <span class="hint ltr">' + e(m.appVer) + "</span>" : ""); }

  // the plan or the trial, and the days left in it
  function left(m) {
    if (m.plan) { var d = H.daysLeft(m.planEndsAt); return m.planExpired ? { t: e(m.plan) + " · خلص", c: "err", d: -1 } : { t: e(m.plan) + " · " + n(d) + " يوم", c: d <= 7 ? "warn" : "ok", d: d }; }
    if (m.trialStarted === false) return { t: "لسه مابدأش «المجانية»", c: "warn", d: 0 };   // a web sign-up that hasn't picked it (FreeTrial.cs)
    var t = H.daysLeft(m.trialEnds);
    return t > 0 ? { t: "تجربة · " + n(t) + " يوم", c: t <= 3 ? "warn" : "info", d: t } : { t: "التجربة خلصت", c: "err", d: -1 };
  }
  function planPill(m) { var l = left(m); return '<span class="pill ' + l.c + '">' + l.t + "</span>"; }

  // the services one merchant uses, as icons with a tooltip (the user, 2026-12-01): only what they use; faded = started, not running
  var LOGO = {
    wa: '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="12" fill="#25d366"/><path fill="#fff" transform="translate(2.6 2.6) scale(.78)" d="M12 2a10 10 0 0 0-8.6 15.1L2 22l5-1.3A10 10 0 1 0 12 2zm0 18.2a8.2 8.2 0 0 1-4.2-1.2l-.3-.2-3 .8.8-2.9-.2-.3A8.2 8.2 0 1 1 12 20.2zm4.5-6.1c-.2-.1-1.5-.7-1.7-.8-.2-.1-.4-.1-.6.1l-.8 1c-.1.2-.3.2-.5.1a6.7 6.7 0 0 1-3.3-2.9c-.2-.4.2-.4.7-1.3.1-.2 0-.3 0-.4l-.8-1.8c-.2-.5-.4-.4-.6-.4h-.5a1 1 0 0 0-.7.3 3 3 0 0 0-.9 2.2 5.2 5.2 0 0 0 1.1 2.8 11.9 11.9 0 0 0 4.6 4c1.7.7 2.4.8 3.2.7.5-.1 1.5-.6 1.7-1.2.2-.6.2-1.1.2-1.2-.1-.1-.3-.2-.5-.3z"/></svg>',
    fb: '<svg viewBox="0 0 24 24"><path fill="#0a7cff" d="M12 2C6.4 2 2 6.1 2 11.7c0 2.9 1.2 5.4 3.1 7.2.2.1.3.3.3.6l.1 1.8c0 .6.6.9 1.1.7l2-.9c.2-.1.4-.1.5 0 .9.3 1.9.4 2.9.4 5.6 0 10-4.1 10-9.7S17.6 2 12 2z"/><path fill="#fff" d="M6 14.5l2.9-4.7c.5-.7 1.5-.9 2.2-.4l2.3 1.8c.2.2.5.2.7 0l3.2-2.4c.4-.3 1 .2.7.6l-2.9 4.7c-.5.7-1.5.9-2.2.4l-2.3-1.8c-.2-.2-.5-.2-.7 0l-3.2 2.4c-.4.3-1-.2-.7-.6z"/></svg>',
    ig: '<svg viewBox="0 0 24 24"><rect width="24" height="24" rx="7" fill="#e1306c"/><rect x="5" y="5" width="14" height="14" rx="4.2" fill="none" stroke="#fff" stroke-width="1.9"/><circle cx="12" cy="12" r="3.3" fill="none" stroke="#fff" stroke-width="1.9"/><circle cx="16.3" cy="7.7" r="1.1" fill="#fff"/></svg>',
    tg: '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="12" fill="#2aabee"/><path fill="#fff" d="M5.4 11.8l10.9-4.2c.5-.2 1 .1.8 1l-1.9 8.8c-.1.6-.5.8-1 .5l-2.8-2.1-1.4 1.3c-.1.2-.3.3-.6.3l.2-2.9 5.3-4.8c.2-.2 0-.3-.3-.1l-6.5 4.1-2.8-.9c-.6-.2-.6-.6.1-1z"/></svg>'
  };
  var SHOP_ST = { live: "شغال", draft: "بيجهّزه", review: "مستني مراجعتك", closed: "مقفول" };
  function svc(m) {
    var a = [], ic = function (html, title, cls, bg) { a.push('<i class="' + (cls || "") + '" title="' + e(title) + '" aria-label="' + e(title) + '"' + (bg ? ' style="background:' + bg + '"' : '') + '>' + html + '</i>'); };
    var svcTxt = m.waSvc === "paid" ? " · مشترك في الخدمة" : m.waSvc === "free" ? " · في الأيام المجانية" : " · الخدمة مش شغالة";
    if (m.waNumber) ic(LOGO.wa, "واتساب مربوط: +" + m.waNumber + (m.waLines ? " و" + n(m.waLines) + " رقم كمان" : "") + svcTxt, m.waSvc ? "" : "dim");
    else if (m.waSvc) ic(LOGO.wa, "واتساب" + svcTxt + "، بس لسه مربطش رقم", "dim");
    if (m.fb) ic(LOGO.fb, "ماسنجر: " + m.fb);
    if (m.ig) ic(LOGO.ig, "إنستجرام: " + m.ig);
    if (m.tg) ic(LOGO.tg, "تيليجرام: " + (/^[A-Za-z0-9_]+$/.test(m.tg) ? "@" + m.tg : m.tg));
    if (m.shop) ic("🏪", "«متجري»: " + (SHOP_ST[m.shop] || m.shop) + (m.shop === "draft" && m.shopLeft >= 0 ? " · " + leftTxt(m.shopLeft) : ""), "e" + (m.shop === "live" ? "" : " dim"));
    if (m.shopify) ic("S", "متجره على Shopify مربوط", "", "#5e8e3e");
    if (m.eo) ic("EO", "متجره على EasyOrders مربوط", "", "#f05a28");
    if (m.wc) ic("Woo", "متجره على WooCommerce مربوط", "", "#7f54b3");
    return '<div class="gr-sv">' + (a.length ? a.join("") : '<span class="none">لسه مش رابط حاجة</span>') + '</div>';
  }

  // «متجري» still a draft: how many of the must steps are left (MerchantReach.Drafts), and which
  function leftTxt(k) { return k <= 0 ? "خلّص الخطوات، لسه مابعتوش للمراجعة" : k === 1 ? "فاضل خطوة واحدة" : k === 2 ? "فاضل خطوتين" : "فاضل " + n(k) + " خطوات"; }
  function shopLine(m) {
    if (m.shop !== "draft" || m.shopLeft < 0) return "";
    var miss = (m.shopMiss || []).join("\n• ");
    return '<div class="gr-shopl" title="' + e(miss ? "الناقص:\n• " + miss : "كل الخطوات المطلوبة خلصانة") + '">🏗️ «متجري»: ' + e(leftTxt(m.shopLeft)) +
      (m.shopBack ? ' <span class="pill warn">رجّعناه للتعديل</span>' : '') + (m.shopAt ? ' · <span class="hint">بدأه ' + e(H.ago(m.shopAt)) + '</span>' : '') + '</div>';
  }

  // signed up more than a day ago and never seen after their first day
  function neverBack(m) { var c = ms(m.created); return Date.now() - c > DAY() && (!m.lastAt || ms(m.lastAt) - c < DAY()); }
  function idleDays(m) { return m.lastAt ? Math.floor((Date.now() - ms(m.lastAt)) / DAY()) : 9999; }

  async function load() { data = await H.api("merchants"); return data; }

  // ======================= 1. «📱 أرقام التجار» =======================
  var MP_F = [["all", "الكل"], ["trial", "في التجربة"], ["paid", "مشترك"], ["expired", "خلص اشتراكه أو تجربته"], ["new7", "اتسجل آخر ٧ أيام"], ["idle3", "مش داخل من ٣ أيام+"], ["never", "اتسجل ومارجعش"], ["shop", "🏗️ بدأ متجر ومكمّلش"], ["shoponly", "🏪 متجري من غير باقة"], ["optout", "بعت «وقف»"]];
  function mpMatch(m, q) {
    if (q && (m.name + " " + m.slug + " " + m.phone + " " + m.email).toLowerCase().indexOf(q) < 0) return false;
    var l = left(m);
    switch (mpF) {
      case "trial": return !m.plan && l.d > 0;
      case "paid": return !!m.plan && !m.planExpired;
      case "expired": return l.d < 0;
      case "new7": return Date.now() - ms(m.created) <= 7 * DAY();
      case "idle3": return idleDays(m) >= 3;
      case "never": return neverBack(m);
      case "shop": return m.shop === "draft";
      case "shoponly": return !!m.shopRent && !(m.plan && !m.planExpired);   // rents «متجري», no plan running (the stores list's filter of the same name)
      case "optout": return !!m.optOut;
    }
    return true;
  }
  function canSend(m) { return !!m.phone && !m.optOut; }

  var ideaWant = "";   // a ready message to put in the box once the page is drawn («⭐ آراء التجار» → «ابعت للتجار رسالة التقييم»)
  var sug = "";   // «calls» / «calls-done»: the merchants came from «📞 تجارب محتاجة مكالمة», its ready messages go first («مقترحة»)
  var CALL_IDEAS = ["🤝", "☎️", "🙌"];
  function phones(root, h, preset, idea) {
    H = h; css(); ideaWant = idea || ""; sug = /^calls/.test(ideaWant) ? ideaWant : "";
    if (preset) { pick = {}; preset.forEach(function (id) { pick[id] = true; }); mpF = "all"; }
    root.innerHTML = '<div class="card"><div class="skel"></div></div>';
    load().then(function () { drawPhones(root); }).catch(function (x) { H.toast(x.message, true); });
  }

  // ready messages for «رسالة للتجار» (the user, 2026-11-29): a tap puts one in the box, to send as it is or to change. Same list in the
  // app (lib/features/merchants/msg_ideas.dart). Each one stays within 900 characters (Offers.MaxText) with MP_APP added.
  var MP_IDEAS = [
    ["🎁", "يومين واتساب ببلاش", "أهلًا يا {المتجر} 👋\nعندك هدية من Sellybot: يومين واتساب ببلاش 🎁\nالمساعد هيرد على زباينك على رقم واتساب متجرك طول اليومين، واليومين بيبدأوا من أول ما تربط الرقم.\n\n1️⃣ الأول ضيف بيانات متجرك (المنتجات والأسعار والشحن والاستبدال)، عشان المساعد يعرف يرد صح:\nhttps://sellybot.online/dashboard.html#data\n\n2️⃣ وبعدين اربط الواتساب (دقيقة، بالكود من موبايل المتجر):\nhttps://sellybot.online/dashboard.html#wa\n\n3️⃣ وكمان اربط صفحة الفيسبوك (ماسنجر) والإنستجرام، والمساعد يرد عليهم بنفس البيانات:\nhttps://sellybot.online/dashboard.html#social\n\nلو وقفت في أي خطوة ابعتلنا هنا وهنساعدك 🙏"],
    ["🚀", "ابدأ من الصفر (كل الخطوات)", "أهلًا يا {المتجر} 👋\nعشان المساعد يبدأ يبيع معاك، دي الخطوات بالترتيب، وكل خطوة ليها لينك 👇\n\n1️⃣ ضيف بيانات متجرك (المنتجات والأسعار والشحن والاستبدال):\nhttps://sellybot.online/dashboard.html#data\n\n2️⃣ جرّب مساعدك واسأله زي ما زبونك هيسأل: من «🤖 الشات» ← «💬 جرّب مساعدك»\n\n3️⃣ اربط رقم واتساب متجرك (أول يومين ببلاش):\nhttps://sellybot.online/dashboard.html#wa\n\n4️⃣ اربط صفحة الفيسبوك والإنستجرام:\nhttps://sellybot.online/dashboard.html#social\n\n5️⃣ حط فقاعة الشات على موقعك، أو خد لينك الشات للبايو:\nhttps://sellybot.online/dashboard.html#install\n\nلو وقفت في أي خطوة ابعتلنا هنا وهنكمّلها معاك 🙏"],
    ["📚", "ضيف بيانات متجرك (خطوات)", "أهلًا يا {المتجر} 👋\nالمساعد بيرد على زباينك من البيانات اللي بتديهاله، وكل ما تكون كاملة ردوده بتبقى أحسن 📚\n\nالخطوات:\n1️⃣ لو متجرك على Shopify أو EasyOrders: اربطه من «🔗 ربط بحساباتك» ← «Shopify» أو «EasyOrders»، والمنتجات والأسعار بتتنقل لوحدها\n2️⃣ افتح «🎓 علّم مساعدك» من لوحتك\n3️⃣ ارفع ملف (Excel أو PDF أو Word)، أو دوس «✍️ اكتب نص جديد» واكتب منتجاتك وأسعارها\n4️⃣ ماتنساش: الشحن (بكام ولفين وبياخد قد إيه)، والاستبدال والاسترجاع، ومواعيد الشغل\n5️⃣ جرّب مساعدك من «🤖 الشات» ← «💬 جرّب مساعدك» واسأله زي ما زبونك هيسأل\n\nابدأ من هنا:\nhttps://sellybot.online/dashboard.html#data\n\nلو محتاج مساعدة في ترتيب البيانات ابعتلنا هنا 🙏"],
    ["📎", "ابعتلنا ملفاتك (بتتضاف لوحدها)", "أهلًا يا {المتجر} 👋\nعشان المساعد يرد على زباينك صح، لازم يعرف منتجاتك وأسعارك 📚\n\nأسهل طريقة: ابعت الملفات اللي عندك هنا على الشات ده، من نفس رقمك 📎\n• قايمة الأسعار أو الكتالوج (Excel أو PDF أو Word)\n• الشحن والاستبدال والأسئلة اللي بتتكرر\n\nكل ملف بيتضاف لمساعدك في ساعتها وهيوصلك رد بالنتيجة، وتقدر تبعت ملفات تانية في أي وقت. ابعت الملف نفسه مش صورة له.\n\n🏪 لو عندك «متجري»: اكتبلي «ابعتلي ملف المنتجات» وهبعتلك ملف Excel تملاه وتبعتهولي، ومنتجاتك تترفع على متجرك على طول.\n\nأو ضيفها من لوحتك:\nhttps://sellybot.online/dashboard.html#data"],
    ["🏪", "ابدأ متجرك (خطوات)", "أهلًا يا {المتجر} 👋\nتقدر تعمل متجر أونلاين باسمك على Sellybot، والمساعد يرد فيه على زباينك 🏪\n\nالخطوات:\n1️⃣ افتح «🏪 متجري» من لوحتك واختار نشاط متجرك وقالبه\n2️⃣ ارفع اللوجو، واعمل قسم، وضيف 3 منتجات بصورها وأسعارها\n3️⃣ راجع سعر الشحن، واكتب رقم موبايل للتواصل\n4️⃣ ابعته للمراجعة، وأول ما نوافق المتجر بيفتح لزباينك، وأول يومين بعد الفتح ببلاش 🎁\n\nابدأ من هنا:\nhttps://sellybot.online/dashboard.html#shop\n\nلو وقفت في أي خطوة ابعتلنا هنا وهنكمّلها معاك 🙏"],
    ["🔥", "يلا ننشر متجرك (تحفيز)", "أهلًا يا {المتجر} 👋\nشفنا إنك بدأت تعمل متجرك على Sellybot 👏 وفاضلك خطوات بسيطة ويبقى متجرك أونلاين باسمك 🔥\n\nتخيّل متجرك شغال 24 ساعة:\n🛍️ زبونك يشوف منتجاتك ويطلب في أي وقت، حتى وانت نايم\n🤖 المساعد يرد على أسئلة زباينك جوه المتجر\n🔗 لينك باسم متجرك تحطه في البايو وتبعته على الواتساب\n🔔 وكل أوردر جديد يوصلك إشعار على طول\n\n⚡ عايز تخلّص أسرع؟ دوس «✨ جهّزلي متجري من حسابي» ونملالك اللي نعرفه من حسابك.\n\nلما تخلص دوس «ابعته للمراجعة»، وأول ما نوافق متجرك يفتح، وأول يومين ببلاش 🎁\n\nكمّل من هنا:\nhttps://sellybot.online/dashboard.html#shop/home\n\nلو فيه حاجة وقّفتك ابعتلنا هنا، وإحنا نكمّلها معاك خطوة بخطوة 💪"],
    ["🏗️", "كمّل متجرك عشان يتنشر", "أهلًا يا {المتجر} 👋\nمبروك على متجرك الجديد على Sellybot 🎉\n\nعشان نفتحه للزباين، كمّل من «🏪 متجري» ← «خطوات تجهيز المتجر» المطلوب:\n1️⃣ 3 منتجات بصورهم وأسعارهم\n2️⃣ سعر الشحن: افتح «الشحن» ودوس «احفظ»\n3️⃣ رقم موبايل أو واتساب للتواصل\n4️⃣ بيانات البايع: الاسم والعنوان والتليفون\n5️⃣ صفحتك على فيسبوك أو إنستجرام\n6️⃣ صفحة الاستبدال والاسترجاع: افتحها من «الصفحات» واحفظها\n\n💡 أسرع طريقة: دوس «✨ جهّزلي متجري من حسابي» ونملالك اللي نعرفه من حسابك.\n\nلما تخلص دوس «ابعته للمراجعة»، وأول ما نوافق هنبعتلك هنا. وأول يومين بعد الفتح ببلاش 🎁\n\nكمّل من هنا:\nhttps://sellybot.online/dashboard.html#shop/home\n\nفيديوهات الشرح خطوة بخطوة:\nhttps://sellybot.online/reels.html?list=matjari\n\nلو وقفت في أي خطوة ابعتلنا هنا 🙏"],
    ["✅", "متجرك اتقبل", "أهلًا يا {المتجر} 👋\n🎉 مبروك! تم قبول متجرك، وبقى شغال وتقدر تستخدمه من دلوقتي.\n\nلينك متجرك تلاقيه فوق في «🏪 متجري»، انسخه وشاركه مع زباينك على الواتساب والفيسبوك والإنستجرام.\n\n🎁 قدامك يومين استخدام ببلاش. بعدهم المتجر بيتقفل قدام الزباين لحد ما تدفع الإيجار الشهري، ومنتجاتك وأوردراتك بتفضل محفوظة. الشهر بيبدأ بعد اليومين، فلو دفعت بدري مش هتخسر ولا يوم.\n\nكل أوردر جديد هيوصلك في «متجري».\n\nادفع الإيجار:\nhttps://sellybot.online/dashboard.html#shop/rent\n\nافتح «متجري»:\nhttps://sellybot.online/dashboard.html#shop/home\n\nفيديوهات الشرح:\nhttps://sellybot.online/reels.html?list=matjari\n\nبالتوفيق 🙏"],
    ["🤖", "مساعد متجرك (الشات والداتا)", "أهلًا يا {المتجر} 👋\nدي أهم حاجات في مساعد متجرك 🤖\n\n🎨 شكل الشات: اختار شكل الفقاعة واللون واسم الشات:\nhttps://sellybot.online/dashboard.html#look\n\n🔗 لينك الشات: انسخه وحطه في البايو والإعلانات:\nhttps://sellybot.online/dashboard.html#install/link\n\n🎓 علّم مساعدك: اللي المساعد بيرد منه:\nhttps://sellybot.online/dashboard.html#data\n\n🏪 على «متجري»: منتجاتك وأسعارها بتوصل للمساعد لوحدها، والشات بيظهر في متجرك أوتوماتيك.\n\n🛍️ على Shopify أو EasyOrders: اربط متجرك عشان المساعد يعرف منتجاتك وأوردراتك، وفقاعة الشات من تاب «💬 الشات في متجرك»:\nhttps://sellybot.online/dashboard.html#shopify\n\n💎 المساعد مع أي باقة، وربط Shopify و EasyOrders من «الأساسية»، ومع أي باقة شهر «متجري» ببلاش 🎁\nhttps://sellybot.online/dashboard.html#plan\n\nمحتاج مساعدة؟ ابعتلنا هنا 🙏"],
    ["🛍️", "الشات على موقعك (خطوات)", "أهلًا يا {المتجر} 👋\nعندك موقع على Shopify أو EasyOrders أو أي موقع تاني؟ خلّي المساعد يرد على زوار موقعك في فقاعة شات 💬\n\nالخطوات:\n1️⃣ من لوحتك افتح «🔗 ربط بحساباتك» واختار موقعك: «Shopify» أو «EasyOrders» أو «🌐 موقع تاني»\n2️⃣ في Shopify و EasyOrders افتح تاب «💬 الشات في متجرك»\n3️⃣ انسخ الكود والصقه في موقعك زي الخطوات اللي قدامك (في Shopify: Online Store ← Themes ← Edit code ← theme.liquid)\n4️⃣ افتح موقعك، هتلاقي فقاعة الشات تحت، وجرّب تكلّمها\n\nمالكش موقع؟ في «🌐 موقع تاني» فيه «🔗 لينك الشات» تحطه في البايو أو تبعته لزباينك.\n\nShopify:\nhttps://sellybot.online/dashboard.html#shopify/chat\nEasyOrders:\nhttps://sellybot.online/dashboard.html#easyorders/chat\nأي موقع تاني:\nhttps://sellybot.online/dashboard.html#install\n\nلو عايز حد يحطهولك ابعتلنا هنا 🙏"],
    ["💬", "الماسنجر والإنستجرام (خطوات)", "أهلًا يا {المتجر} 👋\nخلّي المساعد يرد على رسايل صفحتك على فيسبوك والدايركت على الإنستجرام، بنفس بيانات متجرك 💬\n\nالخطوات:\n1️⃣ من لوحتك افتح «🔗 ربط بحساباتك» ← «مسنجر وإنستجرام»\n2️⃣ من فيسبوك: إعدادات الصفحة ← «الوصول إلى الصفحة» ← «إضافة جديد»، وضيف حساب Sellybot اللي ظاهر في نفس الصفحة، وفعّل «الرسائل والمكالمات» و«نشاط المجتمع»\n3️⃣ للإنستجرام: لازم يكون حساب احترافي ومربوط بالصفحة، ومن إعدادات الرسايل فعّل «السماح بالوصول إلى الرسائل»\n4️⃣ ابعتلنا لينك صفحتك من نفس الصفحة، وإحنا نكمّل الربط\n\nابدأ من هنا:\nhttps://sellybot.online/dashboard.html#social\n\nلو الخطوات مش واضحة ابعتلنا هنا ونكلّمك 🙏"],
    ["✈️", "بوت تيليجرام (خطوات)", "أهلًا يا {المتجر} 👋\nاعمل بوت تيليجرام باسم متجرك، والمساعد يرد فيه على زباينك بنفس بيانات متجرك ✈️\n\nالخطوات:\n1️⃣ من لوحتك افتح «🔗 ربط بحساباتك» ← «تيليجرام»\n2️⃣ اعمل بوت متجرك من نفس الصفحة\n3️⃣ انسخ لينك البوت وحطه في البايو أو ابعته لزباينك\n\nابدأ من هنا:\nhttps://sellybot.online/dashboard.html#telegram\n\nلو احتجت مساعدة ابعتلنا هنا 🙏"],
    ["🎨", "شكل الشات والمساعد (خطوات)", "أهلًا يا {المتجر} 👋\nخلّي الشات شبه متجرك، والمساعد يتكلم بطريقتك 🎨\n\nالخطوات:\n1️⃣ «🤖 الشات» ← «🎨 شكل الشات»: اختار ألوان متجرك وارفع اللوجو\n2️⃣ «🤖 الشات» ← «⚙️ المساعد»: سمّيه واختار أسلوبه في الرد\n3️⃣ «💬 جرّب مساعدك» واسأله زي ما زبونك هيسأل، وعدّل لحد ما يعجبك\n\nابدأ من هنا:\nhttps://sellybot.online/dashboard.html#look\n\nلو عايز رأينا في الشكل ابعتلنا هنا 🙏"],
    ["💬", "رأيك يهمنا", "أهلًا يا {المتجر} 👋\nمعاك فريق Sellybot.\n\nحبينا نطمّن عليك: إيه رأيك في Sellybot لحد دلوقتي؟ 🙏\nفيه حاجة مش عاجباك، أو حاجة نفسك نضيفها؟\n\nردّك هنا بيوصلنا إحنا مباشرة، وبنقرا كل رسالة 🧡"],
    ["🙋", "محتاج مساعدة؟", "أهلًا يا {المتجر} 👋\nلو واقف في أي خطوة: ربط الواتساب، رفع منتجاتك، أو ربط Shopify و EasyOrders، ابعتلنا هنا كلمة «ساعدني» وهنكلّمك ونخلّصها معاك خطوة بخطوة، ببلاش 💪"],
    // «📞 تجارب محتاجة مكالمة» (admin-calls.js, 2026-12-07): shown first («مقترحة») when the ticked merchants come from there; «ظبطهولي» = TrialCalls.Intercept
    ["🤝", "نظبطهولك سوا (مكالمة)", "أهلًا يا {المتجر} 👋\nمعاك فريق Sellybot. شفنا إنك بدأت تجربتك المجانية، والمساعد لسه مش مربوط بأي قناة عشان يرد على زباينك 🙏\n\nتحب نكلّمك 5 دقايق ونظبطه سوا وانت معانا؟\n✅ نضيف منتجاتك وأسعارك\n✅ نربط رقم واتساب متجرك أو صفحتك\n✅ ونجرّب المساعد قدامك لحد ما يرد صح\n\nرد هنا بكلمة «ظبطهولي» وقولنا الوقت اللي يناسبك، وهنكلّمك 📞"],
    ["☎️", "حاولنا نكلّمك", "أهلًا يا {المتجر} 👋\nمعاك فريق Sellybot، حاولنا نكلّمك عشان نظبطلك المساعد سوا، بس ماعرفناش نوصلك 📞\n\nقولنا هنا الوقت اللي يناسبك ونكلّمك فيه.\n\nولو تحب تبدأ لوحدك، دي أهم خطوتين:\n1️⃣ ابعتلنا ملف منتجاتك وأسعارك هنا على الشات ده (Excel أو PDF أو Word)، وبيتضاف لمساعدك 📎\n2️⃣ اربط رقم واتساب متجرك (دقيقة بالكود):\nhttps://sellybot.online/dashboard.html#wa\n\nمستنيين ردك 🙏"],
    ["🙌", "بعد المكالمة (اللينكات)", "أهلًا يا {المتجر} 👋\nشكرًا على وقتك في المكالمة 🙏 ودي اللينكات اللي اتكلمنا عليها:\n\n📚 بيانات متجرك (المنتجات والأسعار والشحن):\nhttps://sellybot.online/dashboard.html#data\n\n📲 ربط واتساب متجرك:\nhttps://sellybot.online/dashboard.html#wa\n\n💬 ربط الماسنجر والإنستجرام:\nhttps://sellybot.online/dashboard.html#social\n\n🤖 وبعدها جرّب مساعدك من «🤖 الشات» ← «💬 جرّب مساعدك» واسأله زي ما زبونك هيسأل.\n\nلو وقفت في أي حاجة ابعتلنا هنا وهنكمّلها معاك 💪"],
    // «⭐ آراء التجار» (SellyReviews.cs): {لينك التقييم} = each merchant's own link to rate Sellybot on reviews.html, no sign-in
    ["⭐", "قيّم Sellybot (رأيهم)", "أهلًا {المتجر} 👋\nإحنا فريق Sellybot، ورأيك يهمنا جدًا ⭐\nقيّم تجربتك معانا في دقيقة: اختار من 1 لـ 5 نجوم واكتب كلمتين عن تجربتك، ولو حابب ماتظهرش اسمك عادي جدًا 🙈\n👈 قيّمنا من هنا:\n{لينك التقييم}\nأو رد على الرسالة دي هنا برقم من 1 لـ 5 ورأيك، وأنا أسجّله على طول ✍️\nرأيك بيساعدنا نحسّن Sellybot، وبيساعد تجار تانيين يعرفوا هو بيعمل إيه بجد. شكرًا ليك 🙏"],
    ["📊", "الجديد: التحليلات", "أهلًا يا {المتجر} 👋\nفي لوحتك دلوقتي تاب «📊 التحليلات» في صفحة متجرك على Shopify أو EasyOrders أو WooCommerce 🎉\n\n• متجرك كسبان ولا خسران\n• أكتر منتجاتك بيعًا، وأحسن زباينك\n• هدف الشهر، ومبيعاتك آخر 12 شهر جنب بعض\n\nكل متجر بأرقامه لوحده. ادخل لوحتك وجرّبها، وقولنا رأيك 👇\nhttps://sellybot.online/dashboard.html#stats"],
    ["🎤", "المساعد بيسمع الفويس", "أهلًا يا {المتجر} 👋\nخبر حلو: مساعد متجرك بقى بيسمع الفويس نوت اللي زباينك بيبعتوها على الواتساب والمسنجر والإنستجرام وتيليجرام، ويرد عليها زي الرسالة المكتوبة 🎤\nفي كل الباقات، ومن غير ما تعمل أي حاجة."],
    ["📲", "اربط الواتساب", "أهلًا يا {المتجر} 👋\nلاحظنا إن الواتساب لسه مش مربوط عندك 📲\nلما تربطه، المساعد يرد على زباينك على رقم متجرك 24 ساعة، ويأكّد الأوردرات، ويفكّرهم بالسلة اللي سابوها.\nالربط دقيقة: من لوحتك ← «🔗 ربط بحساباتك» ← «واتساب» وامسح الكود من موبايل المتجر.\nلو احتجت مساعدة ابعتلنا هنا."],
    ["👋", "وحشتنا", "أهلًا يا {المتجر} 👋\nبقالك فترة مادخلتش لوحتك، وحشتنا 🧡\nلو فيه حاجة وقّفتك أو مش واضحة، قولنا هنا ونساعدك في دقايق.\nلوحتك مستنياك: https://sellybot.online/dashboard.html"],
    ["⏳", "التجربة قربت تخلص", "أهلًا يا {المتجر} 👋\nالتجربة المجانية بتاعتك قربت تخلص ⏳\nلو Sellybot عجبك، تقدر تشترك من لوحتك ← «💎 باقتي»، والمساعد يفضل شغال من غير ما يقف.\nواللي يدفع قبل 10 ديسمبر يفضل على السعر القديم أول 6 شهور 🎁\nعندك سؤال عن الباقات؟ ابعتلنا هنا."],
    ["🎁", "ادعي تاجر واكسب خصم", "أهلًا يا {المتجر} 👋\nتعرف إن كل تاجر يسجّل من لينكك ويشترك، ليك شهر بخصم؟ 🎁\nلينكك موجود في لوحتك ← «💎 باقتي» ← «🎁 دعوة تاجر». ابعته لأي صاحب متجر تعرفه."],
    ["📣", "ابعت عرض لزباينك", "أهلًا يا {المتجر} 👋\nفكرة سريعة تزوّد مبيعاتك: من «📣 ابعت عرض» في لوحتك، تكتب عرض أو خبر جديد (ومعاه صورة لو تحب) ويوصل لزباينك على الواتساب من رقم متجرك 📣\nجرّبها على أول عرض عندك، ولو محتاج مساعدة في كتابته ابعتلنا هنا."],
    ["👥", "اعرف زباينك", "أهلًا يا {المتجر} 👋\nفي «👥 زبايني» هتلاقي ملف لكل زبون: اشترى إيه، وبكام، ورجّع كام، وآخر كلامه معاك.\nوكمان تعرف مين اشترى واختفى، ومين ساب السلة، وتبعتلهم عرض بضغطة 🎯"],
    ["🙏", "شكرًا إنك معانا", "أهلًا يا {المتجر} 👋\nحبينا نقولك شكرًا إنك مشترك معانا في Sellybot 🙏🧡\nلو فيه أي حاجة تخلّي المساعد يبيع أحسن لمتجرك، أو ميزة نفسك فيها، قولنا هنا، وإحنا بنسمع."],
    ["📞", "رقم التواصل الجديد", "أهلًا يا {المتجر} 👋\nلأي سؤال أو مشكلة أو طلب مستعجل، كلّمنا واتساب على 01041775955 📞\nوالتحويلات لسه على 01229391155 زي ما هي."],
    ["🛠️", "تحديث مهم (اكتبه)", "أهلًا يا {المتجر} 👋\nتحديث مهم من Sellybot:\n[اكتب التحديث هنا]\n\nلو عندك أي سؤال ابعتلنا هنا 🙏"]
  ];
  // every ready message ends with the phone app's links (the user, 2026-12-06): /android and /iphone send to Google Play and the
  // App Store (CanonicalHost.cs). Same text in the app (msg_ideas.dart appLinks).
  var MP_APP = "\n\n📱 حمّل أبلكيشن Sellybot على موبايلك:\nأندرويد: https://sellybot.online/android\nآيفون: https://sellybot.online/iphone";
  MP_IDEAS.forEach(function (x) { x[2] += MP_APP; });
  // «💳 الباقات والعروض» (the user, 2026-12-11): built by the server from the live plans, offers and coupons (PlanIdeas.cs), app links added on pick
  function planIdeas() { return (data && data.planIdeas) || []; }

  var curRoot = null;
  function drawPhones(root) {
    curRoot = root;
    var s = data.send || {}, L = s.limits || {};
    root.innerHTML =
      '<div class="gr-top">' +
        '<div class="card anim"><h3>✉️ رسالة للتجار على الواتساب</h3>' +
          '<p class="sub">بتطلع من رقم واتساب Sellybot نفسه' + (s.number ? ' (<span class="ltr" dir="ltr">+' + e(s.number) + '</span>)' : '') + '. اكتب الرسالة، علّم على التجار تحت، ودوس «ابعت».</p>' +
          (s.cant ? '<div class="warn-bar" style="margin:10px 0">📵 رقم Sellybot مش جاهز: ' + e(s.cant) + ' <button class="btn sm" type="button" id="mpWa">افتح سيرفر الواتساب</button></div>' : '') +
          (sug ? '<div class="gr-ideas gr-sug" role="group" aria-label="مقترحة للي محتاجين مكالمة"><b>📞 مقترحة للي محتاجين مكالمة:</b>' + CALL_IDEAS.map(function (k) { var i = MP_IDEAS.findIndex(function (x) { return x[0] === k; }); return '<button type="button" class="gr-idea" data-idea="' + i + '">' + MP_IDEAS[i][0] + ' ' + e(MP_IDEAS[i][1]) + '</button>'; }).join("") + '</div>' : '') +
          (planIdeas().length ? '<div class="gr-ideas gr-plans" role="group" aria-label="الباقات والعروض"><b title="بتتعمل لوحدها من «الباقات» وأكواد الخصم: أي باقة أو عرض جديد بيظهر هنا، واللي خلص بيختفي">💳 الباقات والعروض:</b>' + planIdeas().map(function (x, i) { return '<button type="button" class="gr-idea" data-pidea="' + i + '">' + e(x.icon) + ' ' + e(x.name) + '</button>'; }).join("") + '</div>' : '') +
          '<div class="gr-ideas" role="group" aria-label="رسايل جاهزة"><b>' + (sug ? "💡 رسايل تانية:" : "💡 رسايل جاهزة:") + '</b>' + MP_IDEAS.map(function (x, i) { return '<button type="button" class="gr-idea" data-idea="' + i + '">' + x[0] + ' ' + e(x[1]) + '</button>'; }).join("") + '</div>' +
          '<label for="mpText">الرسالة</label><textarea id="mpText" class="gr-ta" maxlength="' + (L.maxText || 900) + '" placeholder="أهلًا {المتجر} 👋 …"></textarea>' +
          '<div class="hint">اكتب <b>{المتجر}</b> ويتحط مكانها اسم متجر كل تاجر، و<b>{لينك التقييم}</b> ويتحط مكانها لينك كل تاجر يقيّم Sellybot من غير ما يدخل حسابه. <span id="mpLen"></span></div>' +
          '<div class="gr-prev" id="mpPrev" hidden></div>' +
        '</div>' +
        '<div class="card anim" id="mpNow"></div>' +
      '</div>' +
      '<div class="gr-tool"><div class="search"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="11" cy="11" r="7"/><path d="M20 20l-3.5-3.5"/></svg><input type="search" id="mpQ" placeholder="دوّر بالاسم أو الرقم أو الإيميل"></div>' +
        '<div class="seg" id="mpF">' + MP_F.map(function (f) { return '<button type="button" data-f="' + f[0] + '"' + (f[0] === mpF ? ' class="on"' : '') + '>' + f[1] + '</button>'; }).join("") + '</div></div>' +
      '<div class="gr-shopbar" id="mpShopBar" hidden></div>' +
      '<label class="card anim" style="display:flex;gap:10px;align-items:flex-start;padding:12px 14px;margin-bottom:12px;cursor:pointer"><input type="checkbox" class="gr-ck" id="mpC"' + (withC ? ' checked' : '') + (s.contacts ? '' : ' disabled') + '>' +
        '<span><b>📞 وكمان كل اللي كلّمونا على واتساب Sellybot</b> <span class="pill">' + (s.contacts ? n(s.contacts) + " رقم" : "لسه مفيش") + '</span>' +
        '<span class="hint" style="display:block">الناس اللي بعتوا لرقم Sellybot ومش تجار عندنا. بيوصلهم نفس الرسالة، و<b>{الاسم}</b> بيتحط مكانها اسمهم و{المتجر} بتتشال، وفي آخرها سطر «ابعت وقف». الرقم اللي مع تاجر مابيتبعتلوش مرتين.</span></span></label>' +
      '<div class="tbl-wrap"><table><thead><tr><th style="width:34px"><input type="checkbox" class="gr-ck" id="mpAll" aria-label="علّم على الكل" title="بيعلّم على كل اللي في الفلتر ده، مش الصفحة دي بس"></th><th>المتجر</th><th>رقم الواتساب</th><th>اتسجل</th><th>الباقة والخدمات</th><th>آخر ظهور</th></tr></thead><tbody id="mpRows"></tbody></table></div>' +
      '<nav class="gr-pg" id="mpPg" aria-label="صفحات التجار"></nav>' +
      '<div class="gr-sel" id="mpSel"><b id="mpSelN"></b><span class="hint" id="mpSelH"></span><span class="space"></span><button class="btn ghost sm" type="button" id="mpClear">شيل العلامات</button><button class="btn" type="button" id="mpSend">ابعت</button></div>' +
      '<div class="card anim" style="margin-top:16px"><h3>🧾 الرسايل اللي فاتت</h3><div class="list" id="mpHist"></div></div>';
    var ta = root.querySelector("#mpText");
    try { ta.value = sessionStorage.getItem("gr-text") || ""; } catch (x) { }
    ta.oninput = function () { try { sessionStorage.setItem("gr-text", ta.value); } catch (x) { } preview(root); };
    var lastIdea = "";
    var pickIdea = async function (ev) {
      var b = ev.target.closest("[data-idea],[data-pidea]"); if (!b) return;
      var pi = b.dataset.pidea != null ? planIdeas()[+b.dataset.pidea] : null;
      var x = pi ? [pi.icon, pi.name, pi.text + MP_APP] : MP_IDEAS[+b.dataset.idea], t = x[2];
      if (ta.value.trim() && ta.value !== lastIdea && !(await window.sbConfirm("الرسالة اللي كاتبها هتتشال وتتحط مكانها «" + x[1] + "».", { title: "تحط الرسالة الجاهزة؟", ok: "حطها", no: "لأ" }))) return;
      ta.value = lastIdea = t; ta.oninput(); ta.focus();
      var at = t.indexOf("["), to = t.indexOf("]"); if (at >= 0 && to > at) ta.setSelectionRange(at, to + 1); else ta.setSelectionRange(0, 0);
      root.querySelectorAll(".gr-idea").forEach(function (y) { y.classList.toggle("on", y === b || (b.dataset.idea != null && y.dataset.idea === b.dataset.idea)); });
    };
    root.querySelectorAll(".gr-ideas").forEach(function (g) { g.onclick = pickIdea; });
    preview(root);
    if (root.querySelector("#mpWa")) root.querySelector("#mpWa").onclick = function () { H.go("wa"); };
    root.querySelector("#mpQ").oninput = function () { mpPage = 1; rows(root); };
    root.querySelector("#mpF").onclick = function (ev) { var b = ev.target.closest("button"); if (!b) return; mpF = b.dataset.f; mpPage = 1; this.querySelectorAll("button").forEach(function (x) { x.classList.toggle("on", x === b); }); rows(root); };
    root.querySelector("#mpPg").onclick = function (ev) {
      var b = ev.target.closest("[data-pg]"); if (!b || b.disabled) return;
      mpPage = +b.dataset.pg; rows(root);
      var t = root.querySelector(".tbl-wrap"); if (t && t.getBoundingClientRect().top < 0) t.scrollIntoView({ behavior: "smooth", block: "start" });
    };
    root.querySelector("#mpAll").onchange = function () { var on = this.checked; visible(root).forEach(function (m) { if (canSend(m)) { if (on) pick[m.id] = true; else delete pick[m.id]; } }); rows(root); };
    root.querySelector("#mpClear").onclick = function () { pick = {}; withC = false; root.querySelector("#mpC").checked = false; rows(root); };
    root.querySelector("#mpC").onchange = function () { withC = this.checked; selBar(root); };
    root.querySelector("#mpSend").onclick = function () { send(root, this); };
    root.querySelector("#mpShopBar").onclick = function (ev) {
      if (!ev.target.closest("#mpShopGo")) return;
      visible(root).forEach(function (m) { if (canSend(m)) pick[m.id] = true; });
      rows(root);
      var i = MP_IDEAS.findIndex(function (x) { return x[0] === "🔥"; }), b = root.querySelector('[data-idea="' + i + '"]');
      if (b) b.click();
    };
    rows(root); now(root); hist(root);
    if (ideaWant === "rate") { ideaWant = ""; var ri = MP_IDEAS.findIndex(function (x) { return x[2].indexOf("{لينك التقييم}") >= 0; }), rb = root.querySelector('[data-idea="' + ri + '"]'); if (rb) rb.click(); }
    if (/^calls/.test(ideaWant)) { var ck = ideaWant === "calls-done" ? "🙌" : "🤝"; ideaWant = ""; var cb = root.querySelector('[data-idea="' + MP_IDEAS.findIndex(function (x) { return x[0] === ck; }) + '"]'); if (cb) cb.click(); }   // «📞 تجارب محتاجة مكالمة»
    if (ideaWant === "files") { ideaWant = ""; var fi = MP_IDEAS.findIndex(function (x) { return x[0] === "📎"; }), fb = root.querySelector('[data-idea="' + fi + '"]'); if (fb) fb.click(); }   // the funnel's «📚 بس ضافوا داتا»
  }

  function preview(root) {
    var ta = root.querySelector("#mpText"), p = root.querySelector("#mpPrev"), t = ta.value.trim();
    var max = ((data.send || {}).limits || {}).maxText || 900;
    root.querySelector("#mpLen").textContent = "(" + n(ta.value.length) + " من " + n(max) + " حرف)";
    var first = data.merchants.filter(function (m) { return pick[m.id]; })[0] || data.merchants[0];
    p.hidden = !t;
    if (t) p.textContent = "شكلها عند «" + (first ? first.name : "متجر") + "»:\n\n" + t.split("{المتجر}").join(first ? first.name : "متجرك").split("{لينك التقييم}").join("https://sellybot.online/reviews.html?k=…#rate");
  }

  function visible(root) { var q = root.querySelector("#mpQ").value.trim().toLowerCase(); return data.merchants.filter(function (m) { return mpMatch(m, q); }); }

  // the page numbers: 1 … around the current one … the last
  function pager(root, total) { pagerIn(root.querySelector("#mpPg"), total, mpPage); }
  // the same numbers on «📈 نشاط التجار» (#maPg, maPage) and in «مين وصله ومين لأ» (#grResPg, resPage; say: «١٢ رقم»)
  function pagerIn(el, total, mpPage, say) {
    var pages = Math.max(1, Math.ceil(total / MP_PER)); say = say || tj;
    if (total <= MP_PER) { el.innerHTML = total ? '<span class="hint">' + say(total) + '</span>' : ""; return; }
    var nums = [], btn = function (p, t, dis) { return '<button type="button" data-pg="' + p + '"' + (p === mpPage && !t ? ' class="on" aria-current="page"' : '') + (dis ? ' disabled' : '') + '>' + (t || n(p)) + '</button>'; };
    for (var p = 1; p <= pages; p++) if (p === 1 || p === pages || Math.abs(p - mpPage) <= 1) nums.push(p); else if (nums[nums.length - 1] !== 0) nums.push(0);
    var from = (mpPage - 1) * MP_PER + 1, to = Math.min(total, mpPage * MP_PER);
    el.innerHTML = btn(mpPage - 1, "› السابق", mpPage === 1) + nums.map(function (p) { return p ? btn(p) : '<span class="gap">…</span>'; }).join("") + btn(mpPage + 1, "التالي ‹", mpPage === pages) +
      '<span class="hint">' + n(from) + '–' + n(to) + ' من ' + say(total) + '</span>';
  }

  function rows(root) {
    var all = visible(root), pages = Math.max(1, Math.ceil(all.length / MP_PER));
    if (mpPage > pages) mpPage = pages; if (mpPage < 1) mpPage = 1;
    var list = all.slice((mpPage - 1) * MP_PER, mpPage * MP_PER);
    pager(root, all.length);
    var bar = root.querySelector("#mpShopBar");
    if (bar) {
      var them = data.merchants.filter(function (m) { return m.shop === "draft"; }), can = all.filter(canSend);
      bar.hidden = mpF !== "shop";
      if (!bar.hidden) bar.innerHTML = '<span>🏗️ <b>' + tj(them.length) + '</b> بدأوا «متجري» ولسه مابعتوهوش للمراجعة. ابعتلهم رسالة تشجّعهم يكمّلوا وينشروه.</span>' +
        (can.length ? '<button class="btn sm" type="button" id="mpShopGo">🔥 علّم عليهم وحط رسالة التحفيز (' + n(can.length) + ')</button>' : '');
    }
    root.querySelector("#mpRows").innerHTML = list.length ? list.map(function (m) {
      var ok = canSend(m);
      return '<tr' + (ok ? '' : ' class="gr-off"') + '><td><input type="checkbox" class="gr-ck" data-id="' + m.id + '"' + (pick[m.id] ? ' checked' : '') + (ok ? '' : ' disabled') + ' aria-label="' + e(m.name) + '"></td>' +
        '<td><b>' + e(m.name) + '</b><div class="hint ltr" style="text-align:right">' + e(m.slug) + '</div></td>' +
        '<td>' + (m.phone ? '<a class="ltr" dir="ltr" href="' + waLink(m.phone) + '" target="_blank" rel="noopener">' + e(phoneTxt(m.phone)) + '</a>' : '<span class="hint">مفيش رقم</span>') +
          (m.optOut ? ' <span class="pill err" title="بعت «وقف» لرقم Sellybot">🚫 بعت «وقف»</span>' : m.phone && !m.wrote ? ' <span class="pill" title="عمره ما كتب لرقم Sellybot، فالرسالة الجماعية بتوصله إشعار مش واتساب">🔔 إشعار بس</span>' : '') + '</td>' +
        '<td class="hint">' + H.date(m.created) + '</td><td>' + planPill(m) + svc(m) + shopLine(m) + '</td>' +
        '<td class="hint">' + (m.lastAt ? H.ago(m.lastAt) : '—') + '</td></tr>';
    }).join("") : '<tr><td colspan="6"><div class="empty"><span class="e-ic">🔍</span>مفيش تجار مطابقين</div></td></tr>';
    root.querySelectorAll("#mpRows input[data-id]").forEach(function (c) { c.onchange = function () { if (c.checked) pick[+c.dataset.id] = true; else delete pick[+c.dataset.id]; rows(root); preview(root); }; });
    // «علّم على الكل» ticks everyone in this filter, not only this page
    var sendable = all.filter(canSend);
    var all = root.querySelector("#mpAll"); all.checked = sendable.length > 0 && sendable.every(function (m) { return pick[m.id]; }); all.indeterminate = !all.checked && sendable.some(function (m) { return pick[m.id]; });
    selBar(root);
  }

  function chosen() { return data.merchants.filter(function (m) { return pick[m.id] && canSend(m); }); }

  function selBar(root) {
    var ch = chosen(), m = ch.length, s = data.send || {}, L = s.limits || {}, c = withC ? (s.contacts || 0) : 0, k = m + c;
    var b0 = ch.filter(function (x) { return !x.wrote; }).length, wa = k - b0;   // b0: never wrote to our number, so the app's notification (SellyPace.cs)
    root.querySelector("#mpSelN").textContent = k ? "معلّم على " + (m ? tj(m) : "") + (m && c ? " + " : "") + (c ? n(c) + " رقم كلّمونا" : "") : "علّم على التجار اللي عايز تبعتلهم";
    var t = wa ? etaMin(wa, L) : 0, days = Math.ceil(wa / (L.daily || 20));
    root.querySelector("#mpSelH").textContent = !k ? "" : (wa ? "📱 " + n(wa) + " واتساب (كتبولنا قبل كده)، " + (days > 1 ? "على حوالي " + (days === 2 ? "يومين" : n(days) + (days <= 10 ? " أيام" : " يوم")) + " لأن الحد " + n(L.daily) + " في اليوم" : "حوالي " + (t < 60 ? n(t) + " دقيقة" : n(Math.round(t / 6) / 10) + " ساعة")) : "") + (wa && b0 ? " · " : "") + (b0 ? "🔔 " + n(b0) + " إشعار على الأبلكيشن ولوحة التحكم" : "");
    var b = root.querySelector("#mpSend"); b.disabled = !k || (wa > 0 && (!!s.cant || !!s.current)); b.textContent = k ? "ابعت لـ " + n(k) : "ابعت";
  }

  async function send(root, btn) {
    var text = root.querySelector("#mpText").value.trim(), list = chosen();
    if (text.length < 2) { H.toast("اكتب الرسالة الأول.", true); root.querySelector("#mpText").focus(); return; }
    var c = withC ? ((data.send || {}).contacts || 0) : 0;
    if (!list.length && !c) return;
    var L = (data.send || {}).limits || {};
    var b0 = list.filter(function (x) { return !x.wrote; }).length, wa = list.length - b0 + c;
    var yes = await window.sbConfirm((wa ? n(wa) + " كتبولنا قبل كده: هتوصلهم على الواتساب من رقم Sellybot، " + paceTxt(L) + ". تقدر توقفها في أي وقت. " : "") + (b0 ? n(b0) + " عمرهم ما كتبولنا: هيوصلهم إشعار على الأبلكيشن وجرس لوحة التحكم بدل الواتساب، عشان رقمنا مايتقيّدش." : ""), { title: "تبعت الرسالة لـ " + (list.length ? tj(list.length) : "") + (list.length && c ? " و" : "") + (c ? n(c) + " رقم كلّمونا" : "") + "؟", ok: "ابعت", no: "لسه" });
    if (!yes) return;
    btn.disabled = true;
    try {
      var r = await H.api("merchants-send", { ids: list.map(function (m) { return m.id; }), contacts: !!c, text: text });
      H.toast((r.queued ? "بدأ الإرسال لـ " + n(r.queued) + " رقم" : "") + (r.queued && r.notified ? "، و" : "") + (r.notified ? "إشعار وصل لـ " + tj(r.notified) : "") + (r.skipped ? " (" + n(r.skipped) + " بعتوا «وقف» ومش هيوصلهم)" : "") + " ✅");
      data.send = r; pick = {}; withC = false; root.querySelector("#mpC").checked = false; try { sessionStorage.removeItem("gr-text"); } catch (x) { }
      root.querySelector("#mpText").value = ""; preview(root); rows(root); now(root); hist(root);
    } catch (x) { H.toast(x.message, true); btn.disabled = false; }
  }

  // what became of each number (2026-11-30, the user: «عايز اشوف ايه الرسايل اللي وصلت وايه اللي فشلت»). Our own WhatsApp server tells the ticks:
  // sent = ✓ left Sellybot's number (WhatsApp took it), delivered = ✓✓ reached the merchant's phone, readAt = 👁 read (only when they keep read receipts on)
  var ST = { waiting: ["⏳ في الدور", ""], sending: ["⏳ بيتبعت", "info"], sent: ["✓ اتبعت، لسه ماوصلش موبايله", "warn"], delivered: ["✓✓ وصل", "ok"], failed: ["✗ فشل", "err"], skipped: ["اتشال", ""] };
  function counts(o) { var c = o.counts || {}; return { done: (c.sent || 0) + (c.delivered || 0), ok: c.delivered || 0, out: c.sent || 0, read: c.read || 0, bad: c.failed || 0, skip: c.skipped || 0, wait: (c.waiting || 0) + (c.sending || 0), stop: c.stopped || 0 }; }
  // a failure's reason in plain words
  function why(note) {
    var t = String(note || "");
    if (/NOT_ON_WHATSAPP|NOT_REGISTERED|not on whatsapp|مش على واتساب/i.test(t)) return "الرقم ده مش على واتساب";
    if (/BAD_CHAT|INVALID/i.test(t)) return "الرقم مكتوب غلط";
    if (/INSTANCE_NOT_READY|not connected/i.test(t)) return "رقم Sellybot ماكانش متوصل ساعتها";
    return t;
  }
  function bar(o) {
    var k = counts(o), t = Math.max(1, o.total || 1);
    return '<div class="gr-bar"><i class="s" style="width:' + (k.ok * 100 / t) + '%"></i><i class="o" style="width:' + (k.out * 100 / t) + '%"></i><i class="f" style="width:' + (k.bad * 100 / t) + '%"></i><i class="k" style="width:' + (k.skip * 100 / t) + '%"></i></div>' +
      '<div class="gr-nums"><span>✓✓ وصل <b>' + n(k.ok) + '</b> من ' + n(o.total) + '</span>' + (k.read ? '<span>👁 قرأها <b>' + n(k.read) + '</b></span>' : '') + (k.out ? '<span>✓ اتبعت ولسه ماوصلش <b>' + n(k.out) + '</b></span>' : '') + (k.wait ? '<span>فاضل <b>' + n(k.wait) + '</b></span>' : '') + (k.bad ? '<span>✗ فشل <b>' + n(k.bad) + '</b></span>' : '') +
      (k.skip ? '<span>اتشال <b>' + n(k.skip) + '</b></span>' : '') + (k.stop ? '<span>ردّوا «وقف» <b>' + n(k.stop) + '</b></span>' : '') + '</div>';
  }

  function now(root) {
    var s = data.send || {}, o = s.current, el = root.querySelector("#mpNow"), L = s.limits || {};
    clearTimeout(poll);
    var rules = '<p class="hint" style="margin-top:10px">🛡️ عشان الرقم مايتقفلش: ' + paceTxt(L) + ' (اتبعت ' + n(s.sentDay || 0) + ' في آخر ٢٤ ساعة).' + (s.calmUntil ? ' الحد الصغير ده لحد ' + H.date(s.calmUntil) + ' عشان الرقم كان مفصول، وبعدها بيزيد.' : '') + (s.autoWaiting ? ' 🕒 فيه ' + n(s.autoWaiting) + ' رسالة تلقائية مستنية دورها.' : '') + ' أي حد يرد بـ «وقف» مابيوصلوش حاجة تاني (' + n(s.optouts || 0) + ' لحد دلوقتي). <button class="btn ghost sm" type="button" data-pace>⚙️ سرعة «ابعت عرض» عند التجار</button></p>';
    if (!o) { el.innerHTML = '<h3>📤 الإرسال دلوقتي</h3><div class="empty" style="padding:18px 0"><span class="e-ic">💤</span>مفيش رسالة بتتبعت دلوقتي.</div>' + rules; paceWire(root, el); return; }
    if (!o.mine) { el.innerHTML = '<h3>📤 الإرسال دلوقتي</h3><p class="sub">فيه عرض بيتبعت من لوحة متجر Sellybot نفسه. استنى لما يخلص.</p>' + bar(o) + rules; paceWire(root, el); poll = setTimeout(function () { refresh(root); }, 8000); return; }
    var paused = o.status === "paused";
    el.innerHTML = '<div class="row"><h3>📤 بتتبعت دلوقتي</h3><span class="space"></span>' + (paused ? '<span class="pill warn">واقفة مؤقتًا</span>' : '<span class="pill info">شغالة</span>') + '</div>' +
      '<p class="sub" style="white-space:pre-wrap">' + e((o.text || "").slice(0, 160)) + ((o.text || "").length > 160 ? "…" : "") + '</p>' + bar(o) +
      (o.note ? '<div class="hint" style="margin-top:6px">' + e(o.note) + '</div>' : '') +
      '<div class="row" style="margin-top:12px;gap:8px">' + (paused ? '<button class="btn sm" type="button" data-do="resume">▶️ كمّل</button>' : '<button class="btn ghost sm" type="button" data-do="pause">⏸️ وقّف مؤقتًا</button>') +
      '<button class="btn ghost sm" type="button" data-do="stop" style="color:var(--err)">⏹️ وقّف الباقي</button><button class="btn ghost sm" type="button" data-res="' + o.id + '">📋 نتيجة كل رقم</button></div>' + rules;
    el.querySelectorAll("[data-do]").forEach(function (b) { b.onclick = function () { control(root, o.id, b.dataset.do, b); }; });
    el.querySelector("[data-res]").onclick = function () { results(o.id); };
    paceWire(root, el);
    poll = setTimeout(function () { refresh(root); }, 6000);
  }

  // «⚙️ سرعة الإرسال»: the pace of every WhatsApp offer (each store's «ابعت عرض» and this page), superadmin.ashx bc-pace
  var PACE = [["batch", "كام رسالة في الدفعة", "رسالة"], ["gapMin", "أقل فرق بين رسايل الدفعة", "ثانية"], ["gapMax", "أكبر فرق بين رسايل الدفعة", "ثانية"],
    ["restMin", "أقل راحة بين الدفعات", "ثانية"], ["restMax", "أطول راحة بين الدفعات", "ثانية"], ["daily", "أقصى عدد في اليوم لكل رقم", "رسالة"]];
  function paceWire(root, el) {
    var b = el.querySelector("[data-pace]"); if (!b) return;
    b.onclick = function () {
      var L = (data.send || {}).pace || {};
      var box = H.modal('<div class="d-head"><h2>⚙️ سرعة «ابعت عرض» عند التجار</h2><button class="x" data-close aria-label="إغلاق">×</button></div>' +
        '<p class="sub">بتمشي على «ابعت عرض» عند كل التجار. رقم Sellybot نفسه ليه سرعة وحد لوحده أهدى من دي. كل فرق وكل راحة بتتختار عشوائي بين الأقل والأكبر، عشان الإرسال مايبانش آلي.</p>' +
        PACE.map(function (f) { return '<label for="pc-' + f[0] + '">' + f[1] + ' (' + f[2] + ')</label><input id="pc-' + f[0] + '" type="number" inputmode="numeric" min="1" value="' + (L[f[0]] || "") + '">'; }).join("") +
        '<p class="hint" id="pcEta" style="margin-top:8px"></p><div class="row" style="margin-top:12px;gap:8px"><button class="btn" type="button" id="pcSave">احفظ</button><button class="btn ghost" type="button" data-close>إلغاء</button></div>', true);
      function vals() { var v = {}; PACE.forEach(function (f) { v[f[0]] = parseInt(box.querySelector("#pc-" + f[0]).value, 10); }); return v; }
      function eta() { var v = vals(); box.querySelector("#pcEta").textContent = "مثال: ١٠٠ رقم بياخدوا حوالي " + n(etaMin(100, v)) + " دقيقة."; }
      box.querySelectorAll("input").forEach(function (x) { x.oninput = eta; }); eta();
      box.querySelector("#pcSave").onclick = async function () {
        this.disabled = true;
        try { var p = await H.api("bc-pace", vals()); data.send.pace = p; box.querySelector("[data-close]").click(); now(root); selBar(root); H.toast("اتحفظت ✅"); }
        catch (x) { H.toast(x.message, true); this.disabled = false; }
      };
    };
  }

  async function refresh(root) {
    if (!root.isConnected || root.closest("[data-page]").hidden) return;   // the page was left: stop asking
    try { var d = await H.api("merchants"); var was = data.send && data.send.current; data = d; now(root); if (was && !d.send.current) { hist(root); selBar(root); } if (openResults) results(openResults, true); } catch (x) { poll = setTimeout(function () { refresh(root); }, 15000); }
  }

  async function control(root, id, what, btn) {
    if (what === "stop" && !(await window.sbConfirm("اللي لسه ماتبعتلهمش مش هيوصلهم حاجة. اللي اتبعت خلاص اتبعت.", { title: "توقف باقي الرسالة؟", ok: "وقّف الباقي", no: "سيبها", danger: true }))) return;
    btn.disabled = true;
    try { data.send = await H.api("merchants-control", { id: id, do: what }); now(root); hist(root); selBar(root); H.toast(what === "stop" ? "اتوقفت ✅" : what === "pause" ? "وقفت مؤقتًا" : "كمّلت ✅"); }
    catch (x) { H.toast(x.message, true); btn.disabled = false; }
  }

  function hist(root) {
    var h = (data.send || {}).history || [], el = root.querySelector("#mpHist");
    el.innerHTML = h.length ? h.map(function (o) {
      var k = counts(o);
      return '<div class="li"><div class="grow"><b style="white-space:pre-wrap">' + e((o.text || "").slice(0, 90)) + ((o.text || "").length > 90 ? "…" : "") + '</b>' +
        '<div class="hint">' + H.date(o.createdAt) + ' · لـ ' + tj(o.total) + (o.status === "stopped" ? ' · اتوقفت' : '') + '</div>' +
        '<div class="gr-hl"><span class="pill ok">✓✓ وصل ' + n(k.ok) + '</span>' + (k.read ? '<span class="pill ok">👁 قرأها ' + n(k.read) + '</span>' : '') + (k.out ? '<span class="pill warn">✓ لسه ماوصلش ' + n(k.out) + '</span>' : '') +
          (k.bad ? '<span class="pill err">✗ فشل ' + n(k.bad) + '</span>' : '') + (k.wait ? '<span class="pill">⏳ في الدور ' + n(k.wait) + '</span>' : '') + '</div></div>' +
        '<button class="btn ghost sm" type="button" data-res="' + o.id + '">📋 مين وصله ومين لأ</button></div>';
    }).join("") : '<div class="empty"><span class="e-ic">📭</span>لسه مابعتش رسايل للتجار.</div>';
    el.querySelectorAll("[data-res]").forEach(function (b) { b.onclick = function () { results(+b.dataset.res); }; });
  }

  // every number of one message and what became of it, in a box (it refreshes itself while the message is going out); 10 a page
  // (2026-12-13): the rows of one message are all here (the counts, «انسخ أرقام اللي فشلوا» and «ابعت تاني» need them), so the box pages them
  var resBox = null, resF = "all", resData = null, resPage = 1;
  var RES_F = [["all", "الكل", ""], ["ok", "✓✓ وصل", "t-ok"], ["read", "👁 قرأها", "t-ok"], ["out", "✓ لسه ماوصلش", "t-out"], ["bad", "✗ فشل", "t-bad"], ["wait", "⏳ في الدور", ""], ["skip", "اتشال", ""]];
  function resIn(r, f) {
    return f === "all" || (f === "ok" && r.status === "delivered") || (f === "read" && !!r.readAt) || (f === "out" && r.status === "sent") ||
      (f === "bad" && r.status === "failed") || (f === "wait" && (r.status === "waiting" || r.status === "sending")) || (f === "skip" && r.status === "skipped");
  }
  function resBody(d) {
    var k = counts(d), num = { all: d.rows.length, ok: k.ok, read: k.read, out: k.out, bad: k.bad, wait: k.wait, skip: k.skip };
    var all = d.rows.filter(function (r) { return resIn(r, resF); }), pages = Math.max(1, Math.ceil(all.length / MP_PER));
    resPage = Math.max(1, Math.min(resPage, pages));
    var list = all.slice((resPage - 1) * MP_PER, resPage * MP_PER);
    return '<p class="sub" style="white-space:pre-wrap;max-height:110px;overflow:auto">' + e(d.text) + '</p>' + bar(d) +
      '<div class="gr-sum" role="group" aria-label="فرز النتيجة">' + RES_F.filter(function (f) { return f[0] === "all" || num[f[0]]; }).map(function (f) {
        return '<button type="button" class="' + f[2] + (f[0] === resF ? ' on' : '') + '" data-rf="' + f[0] + '"><b>' + n(num[f[0]] || 0) + '</b><span>' + f[1] + '</span></button>';
      }).join("") + '</div>' +
      '<p class="hint">✓ = خرجت من رقم Sellybot · ✓✓ = وصلت موبايل التاجر · 👁 = قراها (لو مش قافل علامة القراية عنده). الحالة بتتحدّث لوحدها كل شوية.</p>' +
      '<div class="gr-res"><table><thead><tr><th>المتجر / 📞 كلّمنا</th><th>الرقم</th><th>الحالة</th><th>إمتى / السبب</th></tr></thead><tbody>' + (list.length ? list.map(function (r) {
        var st = ST[r.status] || [r.status, ""], when = r.status === "failed" ? e(why(r.note)) :
          r.readAt ? "قراها " + H.ago(r.readAt) : r.deliveredAt ? "وصلت " + H.ago(r.deliveredAt) : r.sentAt ? "اتبعتت " + H.ago(r.sentAt) : e(r.note);
        return '<tr><td>' + (r.contact ? '📞 ' + (e(r.name) || '<span class="hint">كلّمنا</span>') : e(r.name)) + '</td><td class="ltr" dir="ltr">' + e(phoneTxt(r.phone)) + '</td><td><span class="pill ' + st[1] + '">' + st[0] + '</span>' +
          (r.readAt ? ' <span class="pill ok">👁 قراها</span>' : '') + (r.stopped ? ' <span class="pill err">ردّ «وقف»</span>' : '') + '</td><td class="hint">' + when + '</td></tr>';
      }).join("") : '<tr><td colspan="4" class="hint" style="text-align:center;padding:18px">مفيش أرقام هنا.</td></tr>') + '</tbody></table></div>' +
      '<nav class="gr-pg" id="grResPg" aria-label="صفحات الأرقام" data-n="' + all.length + '"></nav>' +
      '<div class="gr-acts">' + (k.bad ? '<button class="btn sm" type="button" data-ra="again">🔁 ابعت تاني للي فشلوا (' + n(k.bad) + ')</button><button class="btn ghost sm" type="button" data-ra="copy">📋 انسخ أرقام اللي فشلوا</button>' : '') +
        (k.out ? '<span class="hint" style="align-self:center">«لسه ماوصلش» غالبًا موبايل التاجر مقفول أو مافيهوش نت، وبتوصله أول ما يفتح.</span>' : '') + '</div>';
  }
  function resWire(box) {
    box.querySelectorAll("[data-rf]").forEach(function (b) { b.onclick = function () { resF = b.dataset.rf; resPage = 1; box.querySelector(".gr-body").innerHTML = resBody(resData); resWire(box); }; });
    var pg = box.querySelector("#grResPg");
    if (pg) {
      pagerIn(pg, +pg.dataset.n, resPage, function (k) { return n(k) + " رقم"; });
      pg.onclick = function (ev) {
        var b = ev.target.closest("[data-pg]"); if (!b || b.disabled) return;
        resPage = +b.dataset.pg; box.querySelector(".gr-body").innerHTML = resBody(resData); resWire(box);
        var t = box.querySelector(".gr-res"); if (t) t.scrollIntoView({ behavior: "smooth", block: "nearest" });
      };
    }
    box.querySelectorAll("[data-ra]").forEach(function (b) { b.onclick = function () { (b.dataset.ra === "again" ? resendFailed : copyFailed)(resData); }; });
  }
  function failedRows(d) { return d.rows.filter(function (r) { return r.status === "failed"; }); }
  function copyFailed(d) {
    var t = failedRows(d).map(function (r) { return "+" + r.phone + (r.name ? " " + r.name : ""); }).join("\n");
    (navigator.clipboard ? navigator.clipboard.writeText(t) : Promise.reject()).then(function () { H.toast("اتنسخت " + n(failedRows(d).length) + " أرقام ✓"); },
      function () { if (window.sbCopy) window.sbCopy(t, { title: "أرقام اللي فشلوا", text: " " }); });
  }
  // the failed numbers ticked again in the sender, with the same message in the box: check it and press «ابعت»
  function resendFailed(d) {
    var want = {}; failedRows(d).forEach(function (r) { want[String(r.phone)] = true; });
    var ids = (data.merchants || []).filter(function (m) { return want[String(m.phone)] && canSend(m); }).map(function (m) { return m.id; });
    if (!ids.length) { H.toast("الأرقام دي مش موجودة في قايمة التجار دلوقتي (أو بعتوا «وقف»).", true); return; }
    if (resBox && resBox.isConnected) { var x = resBox.querySelector("[data-close]"); if (x) x.click(); }
    openResults = null;
    var root = curRoot; if (!root || !root.isConnected) return;
    pick = {}; ids.forEach(function (id) { pick[id] = true; });
    var ta = root.querySelector("#mpText"); ta.value = d.text || ""; try { sessionStorage.setItem("gr-text", ta.value); } catch (x) { }
    mpF = "all"; root.querySelectorAll("#mpF button").forEach(function (y) { y.classList.toggle("on", y.dataset.f === "all"); });
    root.querySelector("#mpQ").value = ""; preview(root); rows(root);
    ta.scrollIntoView({ behavior: "smooth", block: "center" });
    H.toast("علّمت على " + tj(ids.length) + " وحطيت نفس الرسالة. راجعها ودوس «ابعت» (الرقم اللي مش على واتساب هيفشل تاني).");
  }
  async function results(id, again) {
    var d;
    try { d = await H.api("merchants-results", null, "&id=" + id); } catch (x) { if (!again) H.toast(x.message, true); return; }
    resData = d;
    if (again) { if (resBox && resBox.isConnected) { resBox.querySelector(".gr-body").innerHTML = resBody(d); resWire(resBox); } else openResults = null; return; }
    openResults = id; resF = "all"; resPage = 1;
    resBox = H.modal('<div class="d-head"><h2>📋 مين وصلته الرسالة ومين لأ</h2><button class="x" data-close aria-label="إغلاق">×</button></div><div class="gr-body">' + resBody(d) + '</div>', true);
    resWire(resBox);
  }

  // ======================= 3. «📈 نشاط التجار» =======================
  var MA_F = [["all", "الكل"], ["today", "دخلوا النهارده"], ["daily", "بيفتحوا كل يوم"], ["never", "اتسجلوا ومارجعوش"], ["idle3", "مش داخلين من ٣ أيام+"], ["app", "بيستخدموا التطبيق"], ["ending", "التجربة أو الباقة قرّبت تخلص"]];
  var MA_S = [["last", "آخر ظهور"], ["days", "أيام النشاط"], ["new", "الأحدث تسجيل"], ["left", "الأيام الفاضلة"]];
  // «📡 مين مستخدم إيه»: what each store linked (MerchantReach.Channels)
  var MA_CH = [["all", "🏪", "عملوا متاجر"], ["wasvc", "💎", "مشتركين في خدمة الواتساب"], ["wafree", "🎁", "في يومين الواتساب ببلاش"], ["wa", "💬", "رابطين واتساب"],
    ["fb", "📘", "رابطين ماسنجر"], ["ig", "📸", "رابطين إنستجرام"], ["wafb", "🔗", "واتساب + ماسنجر"], ["tg", "✈️", "رابطين تيليجرام"], ["none", "🚫", "مش رابطين أي حاجة"]];
  function chOf(m, k) {
    switch (k) {
      case "wasvc": return m.waSvc === "paid";
      case "wafree": return m.waSvc === "free";
      case "wa": return !!m.waNumber;
      case "fb": return !!m.fb;
      case "ig": return !!m.ig;
      case "wafb": return !!m.waNumber && !!m.fb;
      case "tg": return !!m.tg;
      case "none": return !m.waNumber && !m.fb && !m.ig && !m.tg;
      case "appever": return !!m.appEver;
      case "appand": return !!m.appAndroid;
      case "appios": return !!m.appIos;
      case "app7": return m.app7 > 0;
      case "app30": return m.app30 > 0;
      default: return true;
    }
  }
  // «📱 الأبلكيشن» (the user, 2026-12-07: «كام واحد نزل الابلكيشن»): who signed in from the phone app (MerchantReach.List AppEver),
  // on which phone, who opened it lately; a tile filters the table like «📡 مين مستخدم إيه»'s
  var MA_APP = [["appever", "📱", "دخلوا من الأبلكيشن"], ["appand", "🤖", "أندرويد"], ["appios", "🍎", "آيفون"], ["app7", "📅", "فتحوه آخر ٧ أيام"], ["app30", "🗓️", "فتحوه آخر ٣٠ يوم"]];
  function isApp(k) { return MA_APP.some(function (x) { return x[0] === k; }); }
  function chTiles(root) {
    var M = data.merchants;
    function tiles(list) {
      return list.map(function (c) {
        return '<button type="button" data-ch="' + c[0] + '"' + (c[0] === maCh ? ' class="on"' : '') + ' aria-pressed="' + (c[0] === maCh) + '"><b>' + n(M.filter(function (m) { return chOf(m, c[0]); }).length) + '</b><span>' + c[1] + ' ' + c[2] + '</span></button>';
      }).join("");
    }
    root.querySelector("#maCh").innerHTML = tiles(MA_CH);
    root.querySelector("#maApp").innerHTML = tiles(MA_APP);
  }
  function chBar(root) {
    // the line goes under the card whose tile is on; the other card's line is emptied
    var app = isApp(maCh); root.querySelector(app ? "#maChBar" : "#maAppBar").innerHTML = "";
    var el = root.querySelector(app ? "#maAppBar" : "#maChBar"), c = MA_CH.concat(MA_APP).filter(function (x) { return x[0] === maCh; })[0];
    var list = data.merchants.filter(function (m) { return chOf(m, maCh); }), ph = list.filter(function (m) { return m.phone; });
    el.innerHTML = '<span class="hint">' + c[1] + ' <b>' + e(c[2]) + '</b>: ' + tj(list.length) + (ph.length < list.length ? '، منهم ' + n(ph.length) + ' بأرقامهم' : '') + '. الجدول تحت بقى فيهم بس.</span>' +
      (list.filter(canSend).length ? '<button class="btn sm" type="button" id="maChMsg">✉️ ابعتلهم رسالة (' + n(list.filter(canSend).length) + ')</button>' : '') +
      (ph.length ? '<button class="btn ghost sm" type="button" id="maChCopy">📋 انسخ أرقامهم</button>' : '');
    var b = el.querySelector("#maChMsg"); if (b) b.onclick = function () { window.SbGrowth.preset = list.filter(canSend).map(function (m) { return m.id; }); H.go("mphones"); };
    b = el.querySelector("#maChCopy"); if (b) b.onclick = function () {
      var t = ph.map(function (m) { return "+" + m.phone + " - " + m.name; }).join("\n");
      (navigator.clipboard ? navigator.clipboard.writeText(t) : Promise.reject()).then(function () { H.toast("اتنسخ " + n(ph.length) + " رقم ✓"); }, function () { sbCopy(t, { title: "أرقام «" + c[2] + "»", text: " " }); });
    };
  }

  function today(m) { return m.lastAt && new Date(m.lastAt).toDateString() === new Date().toDateString(); }
  function maMatch(m, q) {
    if (q && (m.name + " " + m.slug + " " + m.phone + " " + m.email + " " + (m.waNumber || "") + " " + (m.fb || "") + " " + (m.ig || "")).toLowerCase().indexOf(q) < 0) return false;
    if (!chOf(m, maCh)) return false;
    switch (maF) {
      case "today": return today(m);
      case "daily": return m.d7 >= 5;
      case "never": return neverBack(m);
      case "idle3": return idleDays(m) >= 3;
      case "app": return m.app30 > 0 || m.via === "app";
      case "ending": var l = left(m); return l.d >= 0 && l.d <= 3;
    }
    return true;
  }

  function activity(root, h) {
    H = h; css();
    root.innerHTML = '<div class="card"><div class="skel"></div></div>';
    load().then(function () { drawAct(root); }).catch(function (x) { H.toast(x.message, true); });
  }

  function drawAct(root) {
    var M = data.merchants, g = data.appGift;
    root.innerHTML = '<div class="kpis" id="maK"></div>' +
      '<div class="card" style="margin-bottom:16px"><h3>📱 الأبلكيشن</h3><p class="sub">كل تاجر دخل بحسابه من أبلكيشن الموبايل ولو مرة. اللي نزّله ومادخلش بحسابه مش بيبان هنا، وعدد التحميلات كله في Google Play Console و App Store Connect.</p>' +
        '<div class="gr-sum" id="maApp" role="group" aria-label="فلتر الأبلكيشن"></div>' +
        (g ? '<p class="hint" id="maGift" style="margin:10px 0 0">🎁 أكواد هدية الأبلكيشن: اتعمل ' + n(g.made) + ' كود، ' + (g.used ? 'واتستخدم منهم ' + n(g.used) + ' في باقة' : 'ولسه مااتستخدمش ولا واحد في باقة') + (g.waiting ? '، و' + n(g.waiting) + ' في طلب مستني' : '') + '.</p>' : '') +
        '<div class="gr-acts" id="maAppBar" style="align-items:center"></div></div>' +
      '<div class="card" style="margin-bottom:16px"><h3>📡 مين مستخدم إيه</h3><p class="sub">دوس على أي رقم يفلتر الجدول تحت على التجار دول، وتشوف أرقامهم وتبعتلهم رسالة.</p>' +
        '<div class="gr-sum" id="maCh" role="group" aria-label="فلتر القنوات"></div><div class="gr-acts" id="maChBar" style="align-items:center"></div></div>' +
      (data.since ? '<p class="hint" style="margin:-4px 0 14px">📅 الأيام بتتحسب من ' + H.date(data.since + "T12:00:00Z") + '، أول يوم اتسجل فيه النشاط. قبلها بنعرف بس آخر مرة التطبيق اتفتح.</p>' : '') +
      '<div class="gr-tool"><div class="search"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><circle cx="11" cy="11" r="7"/><path d="M20 20l-3.5-3.5"/></svg><input type="search" id="maQ" placeholder="دوّر بالاسم أو الرقم أو الإيميل"></div>' +
        '<label class="hint" for="maSort">رتّب بـ</label><select id="maSort" class="gr-sort">' + MA_S.map(function (s) { return '<option value="' + s[0] + '"' + (s[0] === maSort ? ' selected' : '') + '>' + s[1] + '</option>'; }).join("") + '</select></div>' +
      '<div class="seg" id="maF" style="margin-bottom:12px">' + MA_F.map(function (f) { return '<button type="button" data-f="' + f[0] + '"' + (f[0] === maF ? ' class="on"' : '') + '>' + f[1] + ' <b></b></button>'; }).join("") + '</div>' +
      '<div class="tbl-wrap"><table style="min-width:1074px"><thead><tr><th style="width:34px"><input type="checkbox" class="gr-ck" id="maAll" aria-label="علّم على الكل" title="بيعلّم على كل اللي في الفلتر ده"></th><th>المتجر</th><th>آخر ظهور</th><th>أيام النشاط</th><th>آخر تسجيل دخول</th><th>عمل إيه</th><th>الباقة / التجربة</th><th>تواصل</th></tr></thead><tbody id="maRows"></tbody></table></div>' +
      // 10 a page (the user, 2026-12-08: «عايز يبقى فيه paggination 10 items»); the counts, tiles and «علّم على الكل» still cover the whole filter
      '<nav class="gr-pg" id="maPg" aria-label="صفحات التجار"></nav>' +
      // tick some or all (the 2026-12-01 ask: «تحديد الكل وابعت رساله واتس») → «رسالة للتجار» with them ticked, to write the message and send it
      '<div class="gr-sel" id="maSel"><b id="maSelN"></b><span class="space"></span><button class="btn ghost sm" type="button" id="maClear" hidden>شيل العلامات</button><button class="btn ghost" type="button" id="maNote" disabled>🔔 ابعتلهم إشعار</button><button class="btn" type="button" id="maSend" disabled>✉️ ابعتلهم رسالة واتساب</button></div>';
    H.kpiCards(root.querySelector("#maK"), [
      { label: "دخلوا النهارده", ic: "🟢", val: M.filter(today).length, sub: "من " + tj(M.length), f: function (v) { return n(Math.round(v)); }, hl: true },
      { label: "دخلوا آخر ٧ أيام", ic: "📅", val: M.filter(function (m) { return m.d7 > 0; }).length, sub: "يوم واحد على الأقل", f: function (v) { return n(Math.round(v)); } },
      { label: "اتسجلوا ومارجعوش", ic: "👻", val: M.filter(neverBack).length, sub: "بعد أول يوم", f: function (v) { return n(Math.round(v)); } },
      { label: "مش داخلين من ٣ أيام+", ic: "😴", val: M.filter(function (m) { return idleDays(m) >= 3; }).length, sub: "محتاجين رسالة", f: function (v) { return n(Math.round(v)); } },
    ]);
    chTiles(root); chBar(root);
    root.querySelector("#maCh").onclick = root.querySelector("#maApp").onclick = function (ev) { var b = ev.target.closest("button"); if (!b) return; maCh = b.dataset.ch; maPage = 1; chTiles(root); chBar(root); actRows(root); };
    root.querySelector("#maQ").oninput = function () { maPage = 1; actRows(root); };
    root.querySelector("#maSort").onchange = function () { maSort = this.value; maPage = 1; actRows(root); };
    root.querySelector("#maF").onclick = function (ev) { var b = ev.target.closest("button"); if (!b) return; maF = b.dataset.f; maPage = 1; this.querySelectorAll("button").forEach(function (x) { x.classList.toggle("on", x === b); }); actRows(root); };
    root.querySelector("#maPg").onclick = function (ev) {
      var b = ev.target.closest("[data-pg]"); if (!b || b.disabled) return;
      maPage = +b.dataset.pg; actRows(root);
      var t = root.querySelector(".tbl-wrap"); if (t && t.getBoundingClientRect().top < 0) t.scrollIntoView({ behavior: "smooth", block: "start" });
    };
    maWire(root);
    actRows(root);
  }

  function did(m) {
    function chip(on, t) { return '<span class="pill' + (on ? ' ok' : ' no') + '">' + t + '</span>'; }
    return '<div class="gr-did">' + chip(m.items > 0, "📚 داتا" + (m.items ? " " + n(m.items) : "")) + chip(!!m.waNumber, "💬 واتساب" + (m.waNumber ? ' <bdi dir="ltr">+' + e(m.waNumber) + '</bdi>' : "") + (m.waLines ? " +" + n(m.waLines) + " رقم" : "")) +
      (m.waSvc ? '<span class="pill ' + (m.waSvc === "paid" ? 'ok' : 'warn') + '">' + (m.waSvc === "paid" ? "💎 مشترك واتساب" : "🎁 واتساب ببلاش") + '</span>' : '') +
      chip(!!m.fb, "📘 ماسنجر" + (m.fb ? " · " + e(m.fb) : "")) + chip(!!m.ig, "📸 إنستجرام" + (m.ig ? " · " + e(m.ig) : "")) + (m.tg ? chip(true, "✈️ تيليجرام") : "") + chip(m.shop === "live", "🛍️ متجره شغال") +
      chip(m.orders > 0, "🧾 " + n(m.orders) + " أوردر") + chip(m.messages > 0, "✉️ " + n(m.messages) + " رسالة الشهر ده") +
      chip(m.requests > 0, "📥 " + n(m.requests) + " طلب باقة" + (m.lastRequest === "pending" ? " (مستني)" : "")) + '</div>';
  }

  function actRows(root) {
    var q = root.querySelector("#maQ").value.trim().toLowerCase();
    var cnt = {}; MA_F.forEach(function (f) { var keep = maF; maF = f[0]; cnt[f[0]] = data.merchants.filter(function (m) { return maMatch(m, ""); }).length; maF = keep; });
    root.querySelectorAll("#maF button").forEach(function (b) { b.querySelector("b").textContent = cnt[b.dataset.f] ? n(cnt[b.dataset.f]) : ""; });
    var list = data.merchants.filter(function (m) { return maMatch(m, q); });
    list.sort(function (a, b) {
      if (maSort === "days") return (b.d30 - a.d30) || (b.d7 - a.d7) || (ms(b.lastAt) - ms(a.lastAt));
      if (maSort === "new") return ms(b.created) - ms(a.created);
      if (maSort === "left") return left(a).d - left(b).d;
      return ms(b.lastAt) - ms(a.lastAt);
    });
    var pages = Math.max(1, Math.ceil(list.length / MP_PER)); if (maPage > pages) maPage = pages; if (maPage < 1) maPage = 1;
    pagerIn(root.querySelector("#maPg"), list.length, maPage);
    root.querySelector("#maRows").innerHTML = list.length ? list.slice((maPage - 1) * MP_PER, maPage * MP_PER).map(function (m) {
      var idle = idleDays(m);
      var ok = canSend(m);
      return '<tr><td><input type="checkbox" class="gr-ck" data-pk="' + m.id + '"' + (maPick[m.id] && ok ? ' checked' : '') + (ok ? '' : ' disabled title="' + (m.optOut ? 'بعت «وقف»' : 'مفيش رقم') + '"') + ' aria-label="' + e(m.name) + '"></td>' +
        '<td><b>' + e(m.name) + '</b><div class="hint ltr" style="text-align:right">' + e(m.slug) + '</div>' + (m.phone ? '<div class="hint ltr" style="text-align:right">📞 <bdi dir="ltr">+' + e(m.phone) + '</bdi></div>' : '') + '<div class="hint">اتسجل ' + H.date(m.created) + '</div></td>' +
        '<td>' + (m.lastAt ? '<b>' + H.ago(m.lastAt) + '</b>' + (idle >= 3 ? ' <span class="pill warn">' + n(idle) + ' يوم</span>' : '') : '<span class="pill err">مادخلش</span>') +
          (neverBack(m) ? ' <span class="pill err">👻 مارجعش</span>' : '') + '<div class="hint">' + where(m) + '</div></td>' +
        '<td><b>' + n(m.d7) + '</b> من ٧<div class="hint">' + n(m.d30) + ' من ٣٠ يوم' + (m.app30 || m.web30 || m.desk30 ? ' · 🌐 ' + n(m.web30) + ' · 📱 ' + n(m.app30) + (m.desk30 ? ' · 🖥️ ' + n(m.desk30) : '') : '') + '</div></td>' +
        '<td class="hint">' + (m.loginAt ? H.ago(m.loginAt) + (m.loginVia ? '<div>' + (VIA[m.loginVia] || "") + '</div>' : '') : '—') + '</td>' +
        '<td>' + did(m) + '</td><td>' + planPill(m) + '</td>' +
        '<td><div class="row" style="gap:6px;flex-wrap:nowrap">' + (m.phone ? '<a class="btn ghost sm" href="' + waLink(m.phone, "أهلًا، معاك فريق Sellybot 👋") + '" target="_blank" rel="noopener" title="افتح الواتساب بتاعك على رقمه">💬 واتساب</a>' : '') +
          (canSend(m) ? '<button class="btn ghost sm" type="button" data-msg="' + m.id + '" title="رسالة من رقم Sellybot">✉️ رسالة</button>' : (m.optOut ? '<span class="pill err">بعت «وقف»</span>' : '')) + '</div></td></tr>';
    }).join("") : '<tr><td colspan="8"><div class="empty"><span class="e-ic">🔍</span>مفيش تجار مطابقين</div></td></tr>';
    root.querySelectorAll("[data-msg]").forEach(function (b) { b.onclick = function () { window.SbGrowth.preset = [+b.dataset.msg]; H.go("mphones"); }; });
    maList = list;
    root.querySelectorAll("#maRows input[data-pk]").forEach(function (c) { c.onchange = function () { if (c.checked) maPick[+c.dataset.pk] = true; else delete maPick[+c.dataset.pk]; maSel(root); }; });
    maSel(root);
  }
  // «علّم على الكل» = everyone in this filter and search who can get a message (a number, and never sent «وقف»)
  function maChosen() { return data.merchants.filter(function (m) { return maPick[m.id] && canSend(m); }); }
  function maSel(root) {
    var sendable = maList.filter(canSend), all = root.querySelector("#maAll"), k = maChosen().length;
    all.checked = sendable.length > 0 && sendable.every(function (m) { return maPick[m.id]; });
    all.indeterminate = !all.checked && sendable.some(function (m) { return maPick[m.id]; });
    all.disabled = !sendable.length;
    root.querySelector("#maSelN").textContent = k ? "معلّم على " + tj(k) : "علّم على التجار اللي عايز تبعتلهم رسالة، أو «علّم على الكل» من فوق";
    root.querySelector("#maClear").hidden = !k;
    var b = root.querySelector("#maSend"); b.disabled = !k; b.textContent = k ? "✉️ ابعتلهم رسالة واتساب (" + n(k) + ")" : "✉️ ابعتلهم رسالة واتساب";
    var nb = root.querySelector("#maNote"); nb.disabled = !maNoteIds().length; nb.textContent = maNoteIds().length ? "🔔 ابعتلهم إشعار (" + n(maNoteIds().length) + ")" : "🔔 ابعتلهم إشعار";
  }
  // the notification needs no WhatsApp number: every ticked merchant («🔔 إشعار للأبلكيشن», admin-notify.js)
  function maNoteIds() { return data.merchants.filter(function (m) { return maPick[m.id]; }).map(function (m) { return m.id; }); }
  function maWire(root) {
    root.querySelector("#maNote").onclick = function () { var ids = maNoteIds(); if (ids.length && window.sbNotifyTo) window.sbNotifyTo(ids); };
    root.querySelector("#maAll").onchange = function () { var on = this.checked; maList.forEach(function (m) { if (canSend(m)) { if (on) maPick[m.id] = true; else delete maPick[m.id]; } }); actRows(root); };
    root.querySelector("#maClear").onclick = function () { maPick = {}; actRows(root); };
    root.querySelector("#maSend").onclick = function () { var ids = maChosen().map(function (m) { return m.id; }); if (!ids.length) return; window.SbGrowth.preset = ids; H.go("mphones"); };
  }

  // ======================= 2. the welcome message («الإعدادات») =======================
  function welcome(root, h) {
    H = h; css();
    H.api("welcome").then(function (w) { drawWelcome(root, w); }).catch(function (x) { root.innerHTML = '<div class="card"><h3>👋 رسالة الترحيب</h3><p class="hint">' + e(x.message) + '</p></div>'; });
  }

  function linkRow(l) { return '<div class="gr-lnk"><input type="text" class="t" maxlength="80" placeholder="اسم اللينك" value="' + e(l.title) + '"><input type="text" class="u ltr" dir="ltr" maxlength="400" placeholder="https://…" value="' + e(l.url) + '"><button class="btn ghost sm" type="button" aria-label="شيل اللينك">✕</button></div>'; }

  function drawWelcome(root, w) {
    root.innerHTML = '<div class="card anim" id="wcCard"><div class="row"><h3>👋 رسالة الترحيب على الواتساب</h3><span class="space"></span><span class="pill">اتبعتت ' + n(w.sent) + (w.failed ? ' · ماوصلتش ' + n(w.failed) : '') + '</span></div>' +
      '<p class="sub">أول ما حد يعمل حساب جديد برقمه، بتوصله رسالة واحدة من رقم واتساب Sellybot فيها لينكات تساعده يبدأ. اللي بيسجّل من الموقع أو من شات Sellybot تجربته مابتبدأش غير لما يختار «المجانية» في «باقتي»، فبتوصله الرسالة الأولى. واللي بيسجّل من التطبيق تجربته بتبدأ على طول، فبتوصله التانية. بتتبعت مرة واحدة بس لكل حساب، ولو الإرسال فشل الحساب بيتعمل عادي.</p>' +
      (w.cant ? '<div class="warn-bar" style="margin:10px 0">📵 رقم Sellybot مش جاهز، فمش هتتبعت لحد ما تربطه: ' + e(w.cant) + '</div>' : '') +
      '<label class="switch"><input type="checkbox" id="wcOn"' + (w.on ? ' checked' : '') + '><span class="tg"></span>ابعت رسالة الترحيب للحسابات الجديدة</label>' +
      '<label for="wcWait" style="margin-top:14px">🎁 أول الرسالة: لسه مااختارش «المجانية» (اللي بيسجّل من الموقع أو شات Sellybot)</label><textarea id="wcWait" class="gr-ta" maxlength="1000" style="min-height:120px">' + e(w.waitText) + '</textarea>' +
      '<label for="wcText" style="margin-top:14px">✅ أول الرسالة: تجربته شغالة (اللي بيسجّل من التطبيق)</label><textarea id="wcText" class="gr-ta" maxlength="1000" style="min-height:90px">' + e(w.text) + '</textarea>' +
      '<div class="hint"><b>{المتجر}</b> = اسم متجره · <b>{أيام التجربة}</b> = مدة التجربة المجانية دلوقتي (' + e(w.trialDays || "") + ').</div>' +
      '<label style="margin-top:14px">اللينكات (بتتحط تحت الكلام، كل واحد في سطر)</label><div id="wcLinks">' + w.links.map(linkRow).join("") + '</div>' +
      '<div class="hint" style="margin-top:6px">اكتب <b class="ltr">{الدعم}</b> مكان اللينك ويتحط لينك واتساب الدعم (الرقم اللي في «رقم واتساب للتواصل» فوق).</div>' +
      '<button class="btn ghost sm" type="button" id="wcAdd" style="margin-top:8px">＋ لينك</button>' +
      '<label style="margin-top:14px">شكلها عند اللي لسه مااختارش «المجانية»</label><div class="gr-prev" id="wcPrevW">' + e(w.waitPreview) + '</div>' +
      '<label style="margin-top:14px">شكلها عند اللي تجربته شغالة</label><div class="gr-prev" id="wcPrev">' + e(w.preview) + '</div>' +
      '<div class="msg" id="wcMsg"></div>' +
      '<div class="row" style="margin-top:12px;gap:8px"><button class="btn" type="button" id="wcSave">حفظ</button><button class="btn ghost" type="button" id="wcReset">رجّع الكلام الأصلي</button></div></div>';
    var box = root.querySelector("#wcLinks");
    function wire() { box.querySelectorAll(".gr-lnk button").forEach(function (b) { b.onclick = function () { b.parentNode.remove(); }; }); }
    wire();
    root.querySelector("#wcAdd").onclick = function () { if (box.children.length >= 12) { H.toast("١٢ لينك بالكتير.", true); return; } box.insertAdjacentHTML("beforeend", linkRow({ title: "", url: "https://" })); wire(); box.lastElementChild.querySelector(".t").focus(); };
    root.querySelector("#wcOn").onchange = async function () {
      var on = this.checked;
      try { var r = await H.api("welcome", { on: on }); H.toast(on ? "رسالة الترحيب شغالة ✅" : "رسالة الترحيب واقفة"); this.checked = r.on; } catch (x) { H.toast(x.message, true); this.checked = !on; }
    };
    root.querySelector("#wcSave").onclick = async function () {
      var btn = this, msg = root.querySelector("#wcMsg"); msg.textContent = ""; btn.disabled = true;
      var links = Array.prototype.map.call(box.querySelectorAll(".gr-lnk"), function (r) { return { title: r.querySelector(".t").value.trim(), url: r.querySelector(".u").value.trim() }; })
        .filter(function (l) { return l.title || (l.url && l.url !== "https://"); });
      try { var r = await H.api("welcome", { waitText: root.querySelector("#wcWait").value, text: root.querySelector("#wcText").value, links: links }); drawWelcome(root, r); H.toast("اتحفظت ✅"); }
      catch (x) { msg.textContent = x.message; msg.className = "msg err"; btn.disabled = false; }
    };
    root.querySelector("#wcReset").onclick = async function () {
      if (!(await window.sbConfirm("الرسالتين واللينكات هيرجعوا زي ما كانوا أول مرة.", { title: "ترجّع رسالة الترحيب الأصلية؟", ok: "رجّعها", no: "سيبها" }))) return;
      try { drawWelcome(root, await H.api("welcome", { reset: true })); H.toast("رجعت ✅"); } catch (x) { H.toast(x.message, true); }
    };
  }

  // ======================= 3. «رسايل الترحيب بعد الربط» («الإعدادات», MerchantHello.cs) =======================
  function hellos(root, h) {
    H = h; css();
    H.api("hellos").then(function (w) { drawHellos(root, w); }).catch(function (x) { root.innerHTML = '<div class="card"><h3>🔗 رسايل الترحيب بعد الربط</h3><p class="hint">' + e(x.message) + '</p></div>'; });
  }

  function drawHellos(root, w, open) {
    root.innerHTML = '<div class="card anim"><h3>🔗 رسايل الترحيب بعد الربط</h3>' +
      '<p class="sub">أول ما التاجر يربط حساب أو يعمل متجر على «متجري»، بتوصله رسالة واحدة من رقم واتساب Sellybot: مبروك، وإيه اللي اشتغل، والخطوة الجاية. كل رسالة بتتبعت مرة واحدة بس لكل متجر، ولو الإرسال فشل الربط بيكمل عادي.</p>' +
      (w.cant ? '<div class="warn-bar" style="margin:10px 0">📵 رقم Sellybot مش جاهز، فمش هتتبعت لحد ما تربطه: ' + e(w.cant) + '</div>' : '') +
      w.kinds.map(function (k) {
        return '<details class="gr-hl" data-k="' + e(k.k) + '"' + (open === k.k ? ' open' : '') + ' style="border:1px solid var(--line);border-radius:12px;padding:10px 12px;margin-top:10px">' +
          '<summary style="cursor:pointer;display:flex;gap:8px;align-items:center;flex-wrap:wrap"><b>' + k.icon + ' ' + e(k.title) + '</b>' +
          '<span class="pill">' + (k.on ? 'شغالة' : 'واقفة') + '</span><span class="pill">اتبعتت ' + n(k.sent) + (k.failed ? ' · ماوصلتش ' + n(k.failed) : '') + '</span>' + (k.mine ? '<span class="pill">متعدّلة</span>' : '') + '</summary>' +
          '<p class="hint" style="margin-top:8px">بتتبعت: ' + e(k.when) + '.</p>' +
          '<label class="switch"><input type="checkbox" class="hl-on"' + (k.on ? ' checked' : '') + '><span class="tg"></span>ابعت الرسالة دي</label>' +
          '<label style="margin-top:12px">الرسالة</label><textarea class="gr-ta hl-text" maxlength="1500" style="min-height:150px">' + e(k.text) + '</textarea>' +
          '<div class="hint"><b>{المتجر}</b> = اسم متجره، <b class="ltr">{الدعم}</b> = لينك واتساب الدعم.</div>' +
          '<label style="margin-top:12px">شكلها عند التاجر</label><div class="gr-prev">' + e(k.preview) + '</div>' +
          '<div class="msg hl-msg"></div>' +
          '<div class="row" style="margin-top:10px;gap:8px"><button class="btn sm hl-save" type="button">حفظ</button>' + (k.mine ? '<button class="btn ghost sm hl-reset" type="button">رجّع الكلام الأصلي</button>' : '') + '</div></details>';
      }).join("") + '</div>';
    root.querySelectorAll(".gr-hl").forEach(function (box) {
      var k = box.dataset.k;
      box.querySelector(".hl-on").onchange = async function () {
        var on = this.checked;
        try { drawHellos(root, await H.api("hellos", { k: k, on: on }), k); H.toast(on ? "الرسالة شغالة ✅" : "الرسالة واقفة"); } catch (x) { H.toast(x.message, true); this.checked = !on; }
      };
      box.querySelector(".hl-save").onclick = async function () {
        var btn = this, msg = box.querySelector(".hl-msg"); msg.textContent = ""; btn.disabled = true;
        try { drawHellos(root, await H.api("hellos", { k: k, text: box.querySelector(".hl-text").value }), k); H.toast("اتحفظت ✅"); }
        catch (x) { msg.textContent = x.message; msg.className = "msg err hl-msg"; btn.disabled = false; }
      };
      var rs = box.querySelector(".hl-reset");
      if (rs) rs.onclick = async function () {
        if (!(await window.sbConfirm("الكلام هيرجع زي ما كان أول مرة.", { title: "ترجّع الرسالة الأصلية؟", ok: "رجّعها", no: "سيبها" }))) return;
        try { drawHellos(root, await H.api("hellos", { k: k, reset: true }), k); H.toast("رجعت ✅"); } catch (x) { H.toast(x.message, true); }
      };
    });
  }

  window.SbGrowth = {
    phones: function (root, h) { var p = window.SbGrowth.preset, i = window.SbGrowth.idea; window.SbGrowth.preset = window.SbGrowth.idea = null; phones(root, h, p, i); },
    activity: activity, welcome: welcome, hellos: hellos, preset: null,
  };
})();
