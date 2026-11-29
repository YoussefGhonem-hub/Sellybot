/* «🧮 احسبها الأول» (2026-11-29, the user): what one product really earns a store that sells cash on delivery, before it sells.
   Out of every 100 orders that come in: how many are confirmed, delivered, returned, and where each pound of the price goes.
   Used by calculator.html (open to anyone, the numbers kept in the address so they can be shared) and by dashboard.html's «calc» tab
   (prefill: the store's own confirm / delivery rates, average order and shipping costs from api/stats.ashx).
   SbCalc.mount(root, { mode: "public" | "dash", prefill: function () { return Promise<{v: {...}, note}> } })
   Everything is worked out in the browser; nothing is sent anywhere. The page's colours (var(--brand) ...) are used when it has them. */
(function () {
  "use strict";
  var N = 100;
  var DEF = { p: 450, c: 180, s: 50, sx: 0, k: 10, r: 30, a: 60, cf: 70, dl: 75, f: 0, m: 300, fx: 0 };
  // the fields: key, label, what it means, unit, group
  var F = [
    ["p", "سعر البيع", "اللي الزبون بيدفعه في المنتج", "ج.م", "prod"],
    ["c", "تكلفة المنتج", "اشتريته أو صنعته بكام", "ج.م", "prod"],
    ["s", "الشحن عليك", "بتدفعه لشركة الشحن في كل أوردر بيخرج", "ج.م", "ship"],
    ["sx", "الزبون بيدفع شحن", "لو بتاخد من الزبون مصاريف شحن", "ج.م", "ship"],
    ["k", "التغليف", "الكرتونة والكيس والكارت", "ج.م", "ship"],
    ["r", "المرتجع", "اللي بتدفعه زيادة لما الأوردر يرجع", "ج.م", "ship"],
    ["a", "الإعلان لكل أوردر", "صرفت على الإعلان ÷ الأوردرات اللي جت منه", "ج.م", "ads"],
    ["f", "عمولة الدفع أو المنصة", "من اللي بيتحصّل، لو فيه", "%", "ads"],
    ["cf", "نسبة التأكيد", "من كل ١٠٠ أوردر، كام الزبون أكّده ومالغاهوش", "%", "rate"],
    ["dl", "نسبة التسليم", "من اللي اتشحن، كام اتسلّم ومارجعش", "%", "rate"],
    ["m", "أوردرات في الشهر", "كام أوردر بيجيلك في الشهر تقريبًا", "أوردر", "month"],
    ["fx", "مصاريف ثابتة في الشهر", "إيجار ومرتبات واشتراكات", "ج.م", "month"]
  ];
  var GROUPS = [["prod", "المنتج"], ["ship", "الشحن والمرتجع"], ["ads", "الإعلان والعمولة"], ["rate", "أوردراتك بتمشي إزاي"], ["month", "الشهر كله"]];
  // the parts of the price, in the order they're drawn
  var PARTS = [["prod", "المنتج", "var(--sc-prod)"], ["ship", "الشحن والتغليف", "var(--sc-ship)"], ["ret", "المرتجعات", "var(--sc-ret)"], ["ads", "الإعلان", "var(--sc-ads)"], ["fee", "العمولة", "var(--sc-fee)"]];

  function ar(t) { return String(t).replace(/[0-9]/g, function (d) { return "٠١٢٣٤٥٦٧٨٩"[d]; }).replace(/\./g, "٫"); }
  function num(v, dec) { var m = Math.pow(10, dec || 0); var x = Math.round((v || 0) * m) / m; return (x < 0 ? "−" : "") + Math.abs(x).toLocaleString("ar-EG", { maximumFractionDigits: dec || 0 }); }
  function money(v) { return num(v) + " ج.م"; }
  function parse(t) {
    t = String(t == null ? "" : t).replace(/[٠-٩]/g, function (d) { return "٠١٢٣٤٥٦٧٨٩".indexOf(d); }).replace(/[۰-۹]/g, function (d) { return "۰۱۲۳۴۵۶۷۸۹".indexOf(d); })
      .replace(/[٫,]/g, function (c) { return c === "٫" ? "." : ""; }).replace(/[^0-9.\-]/g, "");
    var v = parseFloat(t); return isFinite(v) ? v : 0;
  }
  function clamp(v, a, b) { return Math.max(a, Math.min(b, v)); }

  // the whole sum, for 100 orders that come in
  function work(v) {
    var cf = clamp(v.cf, 0, 100) / 100, dl = clamp(v.dl, 0, 100) / 100, fr = clamp(v.f, 0, 99) / 100;
    var conf = N * cf, del = conf * dl, ret = conf - del, pin = v.p + v.sx;
    var rev = del * pin, fee = rev * fr, prod = del * v.c, ship = conf * (v.s + v.k), retc = ret * v.r, ads = N * v.a;
    var profit = rev - fee - prod - ship - retc - ads;
    var o = { conf: conf, del: del, ret: ret, lost: N - conf, pin: pin, rev: rev, fee: fee, prod: prod, ship: ship, retc: retc, ads: ads, profit: profit };
    o.perDel = del > 0 ? profit / del : null;
    o.margin = rev > 0 ? profit / rev : null;
    o.roas = ads > 0 ? rev / ads : null;
    o.beP = del > 0 && fr < 1 ? (prod + ship + retc + ads) / (del * (1 - fr)) - v.sx : null;   // the price where it's 0
    o.maxA = (rev - fee - prod - ship - retc) / N;                                             // the ad cost where it's 0
    var k = cf * (pin * (1 - fr) - v.c + v.r);
    o.beD = k > 0 ? (cf * (v.s + v.k + v.r) + v.a) / k : null;                                  // the delivery rate where it's 0
    o.month = v.m > 0 ? profit / N * v.m - v.fx : null;
    return o;
  }

  var CSS = '\
.sc{--sc-ok:var(--ok,#1f8a5b);--sc-bad:var(--err,#c8443a);--sc-prod:#8a6d55;--sc-ship:#c9a27e;--sc-ret:#d99a1c;--sc-ads:#5b6bd6;--sc-fee:#9b7fc4;--sc-idle:color-mix(in srgb,var(--muted,#7f7266) 30%,transparent);\
  color:var(--ink,#221a14);font-variant-numeric:tabular-nums}\
:root[data-theme=dark] .sc{--sc-prod:#b8977c;--sc-ship:#e3c29f;--sc-ads:#8f9bff;--sc-fee:#c2a8ec}\
.sc *{box-sizing:border-box}\
.sc-grid{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1.15fr);gap:28px;align-items:start}\
.sc-in{display:flex;flex-direction:column;gap:22px}\
.sc-grp{border-top:1px solid var(--line,#ece4db);padding-top:14px}\
.sc-grp:first-child{border-top:0;padding-top:0}\
.sc-grp h3{margin:0 0 10px;font-size:14px;font-weight:600;color:var(--muted,#7f7266)}\
.sc-fs{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:10px 14px}\
.sc-f{display:flex;flex-direction:column;gap:3px;min-width:0}\
.sc-f label{font-size:14.5px;font-weight:600}\
.sc-f small{font-size:12px;color:var(--muted,#7f7266);line-height:1.5;min-height:18px}\
.sc-box{display:flex;align-items:center;background:var(--card,#fff);border:1.5px solid var(--line,#ece4db);border-radius:12px;transition:border-color .15s}\
.sc-box:focus-within{border-color:var(--brand,#e8774a)}\
.sc-box input{flex:1;min-width:0;width:100%;border:0;background:transparent;font:600 18px/1 inherit;font-family:inherit;color:inherit;padding:11px 12px;outline:0;text-align:right;direction:ltr;unicode-bidi:plaintext}\
.sc-box span{padding:0 12px 0 10px;font-size:13px;color:var(--muted,#7f7266);white-space:nowrap}\
.sc-rate{grid-column:1/-1}\
.sc-rate .sc-row{display:flex;align-items:center;gap:12px}\
.sc-rate input[type=range]{flex:1;accent-color:var(--brand,#e8774a);height:28px}\
.sc-rate .sc-box{width:108px;flex:none}\
.sc-out{position:sticky;top:84px;background:var(--card,#fff);border:1px solid var(--line,#ece4db);border-radius:22px;padding:22px 22px 18px;box-shadow:var(--shadow,0 8px 24px rgba(40,25,10,.06))}\
.sc-verdict{display:flex;align-items:flex-end;justify-content:space-between;gap:14px;flex-wrap:wrap}\
.sc-verdict p{margin:0;font-size:15px;color:var(--muted,#7f7266)}\
.sc-big{font-size:clamp(38px,6vw,56px);font-weight:700;line-height:1.05;letter-spacing:-.5px}\
.sc-big small{font-size:.38em;font-weight:600;margin-inline-start:6px;letter-spacing:0}\
.sc-ok{color:var(--sc-ok)}.sc-bad{color:var(--sc-bad)}\
.sc-sub{display:flex;gap:8px;flex-wrap:wrap;margin-top:12px}\
.sc-chip{font-size:13px;padding:4px 11px;border-radius:99px;background:var(--soft,#fbf7f3);border:1px solid var(--line,#ece4db)}\
.sc-chip b{font-weight:700}\
.sc-sec{margin-top:22px}\
.sc-sec h4{margin:0 0 10px;font-size:15px;font-weight:700}\
.sc-sec h4 small{font-weight:500;color:var(--muted,#7f7266);font-size:13px;margin-inline-start:6px}\
.sc-dots{display:grid;grid-template-columns:repeat(20,minmax(0,1fr));gap:5px;direction:rtl}\
.sc-dot{aspect-ratio:1;border-radius:4px;background:var(--sc-idle);transition:background-color .35s ease,transform .35s ease}\
.sc-dot.d{background:var(--sc-ok)}.sc-dot.r{background:var(--sc-ret)}\
.sc-leg{display:flex;gap:14px;flex-wrap:wrap;margin-top:10px;font-size:13px;color:var(--muted,#7f7266)}\
.sc-leg i{display:inline-block;width:10px;height:10px;border-radius:3px;margin-inline-end:6px;vertical-align:-1px}\
.sc-leg b{color:var(--ink,#221a14)}\
.sc-rib{position:relative;height:46px;border-radius:12px;overflow:hidden;display:flex;background:var(--soft,#fbf7f3)}\
.sc-rib div{height:100%;transition:width .35s ease;min-width:0}\
.sc-rib .pf{background:var(--sc-ok)}\
.sc-over{position:absolute;top:4px;height:46px;inset-inline-end:0;border-radius:12px 0 0 12px;background:repeating-linear-gradient(-45deg,color-mix(in srgb,var(--sc-bad) 55%,transparent) 0 6px,transparent 6px 12px);box-shadow:inset 0 0 0 2px var(--sc-bad);transition:inset-inline-start .35s ease}\
.sc-mark{position:absolute;top:-6px;bottom:-6px;width:0;border-inline-start:2px dashed var(--ink,#221a14);transition:inset-inline-start .35s ease}\
.sc-wrap{position:relative;padding-top:4px}\
.sc-parts{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:4px 18px;margin-top:12px;font-size:13.5px}\
.sc-parts div{display:flex;justify-content:space-between;gap:8px;border-bottom:1px dotted var(--line,#ece4db);padding:3px 0}\
.sc-parts i{display:inline-block;width:9px;height:9px;border-radius:2px;margin-inline-end:7px}\
.sc-parts .tot{font-weight:700;border-bottom:0}\
.sc-ans{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px}\
.sc-a{border:1px solid var(--line,#ece4db);border-radius:14px;padding:11px 12px;background:var(--soft,#fbf7f3)}\
.sc-a span{display:block;font-size:12.5px;color:var(--muted,#7f7266);line-height:1.45}\
.sc-a b{display:block;font-size:20px;margin-top:4px}\
.sc-a em{display:block;font-style:normal;font-size:12px;color:var(--muted,#7f7266);margin-top:2px}\
.sc-month{display:flex;justify-content:space-between;align-items:center;gap:10px;margin-top:16px;padding:12px 14px;border-radius:14px;border:1.5px dashed var(--line,#ece4db)}\
.sc-month b{font-size:20px}\
.sc-tools{display:flex;gap:8px;flex-wrap:wrap;margin-top:14px}\
.sc-btn{font:inherit;font-size:14px;font-weight:600;cursor:pointer;border-radius:10px;padding:8px 14px;border:1.5px solid var(--line,#ece4db);background:var(--card,#fff);color:inherit}\
.sc-btn:hover{border-color:var(--brand,#e8774a)}\
.sc-btn.pri{background:var(--brand,#e8774a);border-color:var(--brand,#e8774a);color:#fff}\
.sc-btn:focus-visible,.sc-box input:focus-visible,.sc input[type=range]:focus-visible{outline:2px solid var(--brand,#e8774a);outline-offset:2px}\
.sc-note{font-size:13px;color:var(--muted,#7f7266);margin-top:8px;line-height:1.6}\
.sc-what{margin-top:34px}\
.sc-what h3{font-size:19px;margin:0 0 4px}\
.sc-what>p{margin:0 0 14px;color:var(--muted,#7f7266);font-size:14.5px}\
.sc-tbl{width:100%;border-collapse:separate;border-spacing:4px;font-size:14px;text-align:center}\
.sc-tbl th{font-weight:600;color:var(--muted,#7f7266);font-size:12.5px;padding:4px}\
.sc-tbl td{padding:10px 4px;border-radius:9px;font-weight:600}\
.sc-tbl td.now{outline:2px solid var(--ink,#221a14);outline-offset:-2px}\
.sc-scroll{overflow-x:auto}\
.sc-bar{display:none}\
@media (max-width:860px){.sc-grid{grid-template-columns:minmax(0,1fr)}.sc-out{position:static}.sc-ans{grid-template-columns:minmax(0,1fr)}\
  .sc-bar{display:flex;position:fixed;inset-inline:0;bottom:0;z-index:30;justify-content:space-between;align-items:center;gap:10px;padding:10px 16px calc(10px + env(safe-area-inset-bottom));background:var(--card,#fff);border-top:1px solid var(--line,#ece4db);box-shadow:0 -6px 20px rgba(0,0,0,.08);transform:translateY(110%);transition:transform .25s}\
  .sc-bar.on{transform:none}.sc-bar b{font-size:20px}.sc-bar span{font-size:13px;color:var(--muted,#7f7266)}}\
@media (max-width:460px){.sc-fs{grid-template-columns:minmax(0,1fr)}.sc-dots{gap:3px}.sc-parts{grid-template-columns:minmax(0,1fr)}.sc-out{padding:18px 16px}}\
@media (prefers-reduced-motion:reduce){.sc-dot,.sc-rib div,.sc-mark,.sc-bar{transition:none}}';

  function mount(root, opt) {
    opt = opt || {};
    if (!document.getElementById("sc-css")) { var st = document.createElement("style"); st.id = "sc-css"; st.textContent = CSS; document.head.appendChild(st); }
    var v = {}; for (var k in DEF) v[k] = DEF[k];
    if (opt.mode === "public") readHash(v);
    else { try { var saved = JSON.parse(localStorage.getItem("sb-calc") || "null"); if (saved) for (k in DEF) if (typeof saved[k] === "number") v[k] = saved[k]; } catch (e) { } }

    var h = '<div class="sc"><div class="sc-grid"><div class="sc-in">';
    GROUPS.forEach(function (g) {
      h += '<div class="sc-grp"><h3>' + g[1] + '</h3><div class="sc-fs">';
      F.filter(function (f) { return f[4] === g[0]; }).forEach(function (f) {
        var id = "sc-" + f[0];
        if (f[4] === "rate")
          h += '<div class="sc-f sc-rate"><label for="' + id + '">' + f[1] + '</label><small>' + f[2] + '</small><div class="sc-row">' +
            '<input type="range" min="10" max="100" step="1" data-k="' + f[0] + '" aria-label="' + f[1] + '">' +
            '<div class="sc-box"><input id="' + id + '" inputmode="decimal" autocomplete="off" data-k="' + f[0] + '"><span>%</span></div></div></div>';
        else
          h += '<div class="sc-f"><label for="' + id + '">' + f[1] + '</label><small>' + f[2] + '</small>' +
            '<div class="sc-box"><input id="' + id + '" inputmode="decimal" autocomplete="off" data-k="' + f[0] + '"><span>' + f[3] + '</span></div></div>';
      });
      h += '</div></div>';
    });
    h += '</div><div class="sc-out" aria-live="polite">' +
      '<div class="sc-verdict"><div><p id="scVerdict"></p><div class="sc-big" id="scBig"></div></div></div>' +
      '<div class="sc-sub" id="scChips"></div>' +
      '<div class="sc-sec"><h4>كل ١٠٠ أوردر بيجولك<small id="scDotsNote"></small></h4><div class="sc-dots" id="scDots" role="img"></div><div class="sc-leg" id="scLeg"></div></div>' +
      '<div class="sc-sec"><h4>سعر الأوردر المتسلّم بيروح فين<small id="scRibNote"></small></h4><div class="sc-wrap"><div class="sc-rib" id="scRib"></div><span class="sc-over" id="scOver" aria-hidden="true"></span><span class="sc-mark" id="scMark" aria-hidden="true"></span></div><div class="sc-parts" id="scParts"></div></div>' +
      '<div class="sc-sec"><h4>عشان متخسرش</h4><div class="sc-ans" id="scAns"></div></div>' +
      '<div class="sc-month" id="scMonth"></div>' +
      '<div class="sc-tools" id="scTools"></div><div class="sc-note" id="scNote"></div>' +
      '</div></div>' +
      '<div class="sc-what"><h3>لو الأرقام اتغيّرت</h3><p>صافي مكسبك في الأوردر المتسلّم، لو نسبة التسليم أو تكلفة الإعلان بقت غير كده. المربع المحدد هو أرقامك دلوقتي.</p><div class="sc-scroll"><table class="sc-tbl" id="scTbl"></table></div></div>' +
      '<div class="sc-bar" id="scBar"><span>صافي الأوردر المتسلّم</span><b id="scBarV"></b></div></div>';
    root.innerHTML = h;
    var q = function (s) { return root.querySelector(s); };
    var dots = q("#scDots"); for (var i = 0; i < N; i++) { var d = document.createElement("span"); d.className = "sc-dot"; dots.appendChild(d); }

    function fill() {
      root.querySelectorAll("input[data-k]").forEach(function (el) {
        var x = v[el.getAttribute("data-k")];
        if (el.type === "range") el.value = clamp(x, 10, 100); else if (document.activeElement !== el) el.value = ar(Math.round(x * 100) / 100);
      });
    }
    root.addEventListener("input", function (e) {
      var el = e.target, key = el.getAttribute && el.getAttribute("data-k"); if (!key) return;
      v[key] = Math.max(0, parse(el.value));
      if (el.type === "range") { var box = q("#sc-" + key); if (box) box.value = ar(v[key]); }
      else { var rg = root.querySelector('input[type=range][data-k="' + key + '"]'); if (rg) rg.value = clamp(v[key], 10, 100); }
      draw(); keep();
    });
    root.addEventListener("focusout", function (e) { if (e.target.getAttribute && e.target.getAttribute("data-k")) fill(); });

    var keepT = null;
    function keep() {
      clearTimeout(keepT);
      keepT = setTimeout(function () {
        if (opt.mode === "public") { var p = []; for (var k in DEF) if (v[k] !== DEF[k]) p.push(k + "=" + Math.round(v[k] * 100) / 100); try { history.replaceState(null, "", p.length ? "#" + p.join("&") : location.pathname + location.search); } catch (e) { } }
        else try { localStorage.setItem("sb-calc", JSON.stringify(v)); } catch (e) { }
      }, 300);
    }

    function draw() {
      var o = work(v), good = o.profit >= 0;
      q("#scVerdict").textContent = o.del < 0.5 ? "مفيش أوردرات بتتسلّم بالأرقام دي" : good ? "هتكسب في كل أوردر يتسلّم" : "هتخسر في كل أوردر يتسلّم";
      q("#scBig").className = "sc-big " + (good ? "sc-ok" : "sc-bad");
      q("#scBig").innerHTML = o.perDel == null ? "—" : num(o.perDel) + "<small>ج.م</small>";
      q("#scChips").innerHTML =
        '<span class="sc-chip">هامش الربح <b>' + (o.margin == null ? "—" : num(o.margin * 100, 1) + "%") + '</b></span>' +
        '<span class="sc-chip">من كل ١٠٠ أوردر <b>' + money(o.profit) + '</b></span>' +
        (o.roas == null ? "" : '<span class="sc-chip">كل جنيه إعلان جاب <b>' + num(o.roas, 1) + ' ج.م</b></span>');
      // the 100 orders
      var nd = Math.round(o.del), nc = Math.round(o.conf), nr = Math.max(0, nc - nd);
      var ds = dots.children;
      for (var i = 0; i < N; i++) ds[i].className = "sc-dot" + (i < nd ? " d" : i < nd + nr ? " r" : "");
      dots.setAttribute("aria-label", "من ١٠٠ أوردر: " + ar(nd) + " اتسلّموا، " + ar(nr) + " رجعوا، " + ar(N - nc) + " اتلغوا أو ماتأكدوش");
      q("#scLeg").innerHTML = '<span><i style="background:var(--sc-ok)"></i>اتسلّم <b>' + ar(nd) + '</b></span><span><i style="background:var(--sc-ret)"></i>رجع <b>' + ar(nr) + '</b></span><span><i style="background:var(--sc-idle)"></i>اتلغى أو ماتأكدش <b>' + ar(N - nc) + '</b></span>';
      q("#scDotsNote").textContent = "· الإعلان بتدفعه على الـ ١٠٠ كلهم";
      // where the price of one delivered order goes
      var per = o.del > 0 ? { prod: o.prod / o.del, ship: o.ship / o.del, ret: o.retc / o.del, ads: o.ads / o.del, fee: o.fee / o.del } : null;
      var rib = q("#scRib"), parts = q("#scParts"), mark = q("#scMark");
      if (!per) { rib.innerHTML = ""; parts.innerHTML = ""; mark.style.display = q("#scOver").style.display = "none"; }
      else {
        var cost = per.prod + per.ship + per.ret + per.ads + per.fee, scale = Math.max(o.pin, cost, 1), rh = "", ph = "";
        PARTS.forEach(function (p) { rh += '<div style="width:' + (per[p[0]] / scale * 100) + '%;background:' + p[2] + '" title="' + p[1] + '"></div>'; ph += '<div><span><i style="background:' + p[2] + '"></i>' + p[1] + '</span><b>' + money(per[p[0]]) + '</b></div>'; });
        if (good) rh += '<div class="pf" style="width:' + ((o.pin - cost) / scale * 100) + '%" title="مكسبك"></div>';
        rib.innerHTML = rh;
        ph += '<div class="tot"><span><i style="background:' + (good ? "var(--sc-ok)" : "var(--sc-bad)") + '"></i>' + (good ? "مكسبك" : "خسارتك") + '</span><b class="' + (good ? "sc-ok" : "sc-bad") + '">' + money(o.pin - cost) + '</b></div>';
        parts.innerHTML = ph;
        var over = q("#scOver");
        mark.style.display = over.style.display = good ? "none" : "";
        mark.style.insetInlineStart = over.style.insetInlineStart = (o.pin / scale * 100) + "%";
        q("#scRibNote").textContent = good ? "· " + money(o.pin) : "· المصاريف عدّت السعر، والمخطط هو خسارتك";
      }
      // the three answers
      var beD = o.beD == null ? null : o.beD * 100;
      q("#scAns").innerHTML =
        ans("أقل سعر تبيع بيه", o.beP == null || o.beP <= 0 ? "—" : money(Math.ceil(o.beP)), o.beP == null ? "" : v.p >= o.beP ? "انت فوقه بـ " + money(v.p - o.beP) : "زوّد " + money(o.beP - v.p)) +
        ans("أقصى إعلان لكل أوردر", o.maxA <= 0 ? "مفيش مكان لإعلان" : money(Math.floor(o.maxA)), o.maxA <= 0 ? "حتى من غير إعلان خسران" : v.a <= o.maxA ? "لسه قدامك " + money(o.maxA - v.a) : "انت فوقه بـ " + money(v.a - o.maxA)) +
        ans("أقل نسبة تسليم", beD == null || beD > 100 ? "مستحيل" : num(Math.ceil(beD)) + "%", beD == null || beD > 100 ? "حتى لو كله اتسلّم" : v.dl >= beD ? "انت فوقها بـ " + num(v.dl - beD) + " نقطة" : "محتاج " + num(beD - v.dl) + " نقطة كمان");
      // the month
      var mo = q("#scMonth");
      if (o.month == null) mo.hidden = true;
      else { mo.hidden = false; mo.innerHTML = '<span>في الشهر، بعد المصاريف الثابتة، من ' + num(v.m) + ' أوردر</span><b class="' + (o.month >= 0 ? "sc-ok" : "sc-bad") + '">' + money(o.month) + '</b>'; }
      q("#scBarV").textContent = o.perDel == null ? "—" : money(o.perDel);
      q("#scBarV").className = good ? "sc-ok" : "sc-bad";
      table();
    }
    function ans(t, b, em) { return '<div class="sc-a"><span>' + t + '</span><b>' + b + '</b>' + (em ? "<em>" + em + "</em>" : "") + '</div>'; }

    // what if: delivery rate (rows) × ad cost per order (columns)
    function table() {
      var rows = [], cols = [], x;
      [-20, -10, 0, 10, 20].forEach(function (d) { x = Math.round(clamp(v.dl + d, 10, 100)); if (rows.indexOf(x) < 0) rows.push(x); });
      [0, 0.5, 1, 1.5, 2].forEach(function (m) { x = Math.round(v.a * m); if (cols.indexOf(x) < 0) cols.push(x); });
      if (cols.length < 3) cols = [0, 25, 50, 75, 100];
      var cells = [], max = 1;
      rows.forEach(function (r) { var line = []; cols.forEach(function (a) { var w = {}; for (var k in v) w[k] = v[k]; w.dl = r; w.a = a; var o = work(w); line.push(o.perDel); if (o.perDel != null) max = Math.max(max, Math.abs(o.perDel)); }); cells.push(line); });
      var h = '<thead><tr><th>التسليم / الإعلان</th>' + cols.map(function (a) { return "<th>" + money(a) + "</th>"; }).join("") + "</tr></thead><tbody>";
      rows.forEach(function (r, i) {
        h += "<tr><th>" + num(r) + "%</th>";
        cells[i].forEach(function (p, j) {
          var now = r === Math.round(v.dl) && cols[j] === Math.round(v.a);
          var t = p == null ? 0 : Math.min(1, Math.abs(p) / max), c = p == null ? "transparent" : "color-mix(in srgb," + (p >= 0 ? "var(--sc-ok)" : "var(--sc-bad)") + " " + Math.round(12 + t * 58) + "%,transparent)";
          h += '<td class="' + (now ? "now" : "") + '" style="background:' + c + '">' + (p == null ? "—" : num(p)) + "</td>";
        });
        h += "</tr>";
      });
      q("#scTbl").innerHTML = h + "</tbody>";
    }

    // tools: share (public), the store's own numbers (dashboard), back to the example
    var tools = q("#scTools"), note = q("#scNote");
    if (opt.prefill) tools.insertAdjacentHTML("beforeend", '<button class="sc-btn pri" type="button" id="scMine">📥 املاها من أرقام متجري</button>');
    if (opt.mode === "public") tools.insertAdjacentHTML("beforeend", '<button class="sc-btn" type="button" id="scShare">🔗 انسخ لينك بأرقامك</button>');
    tools.insertAdjacentHTML("beforeend", '<button class="sc-btn" type="button" id="scReset">↺ رجّع المثال</button>');
    q("#scReset").onclick = function () { for (var k in DEF) v[k] = DEF[k]; note.textContent = ""; fill(); draw(); keep(); };
    if (q("#scShare")) q("#scShare").onclick = function () {
      keep(); var b = this;
      setTimeout(function () {
        var done = function () { b.textContent = "✅ اتنسخ"; setTimeout(function () { b.textContent = "🔗 انسخ لينك بأرقامك"; }, 1800); };
        // the clipboard refused: Sellybot's own box with the link and «انسخ» (sb-dialog.js), never the browser's grey box
        var box = function () { if (window.sbCopy) window.sbCopy(location.href, { title: "انسخ اللينك وابعته" }); else note.textContent = "انسخ اللينك من شريط العنوان: " + location.href; };
        if (navigator.clipboard) navigator.clipboard.writeText(location.href).then(done, box);
        else box();
      }, 350);
    };
    if (q("#scMine")) q("#scMine").onclick = function () {
      var b = this; b.disabled = true; b.textContent = "⏳ بنجيب أرقامك…";
      opt.prefill().then(function (r) {
        if (r && r.v) { for (var k in r.v) if (typeof r.v[k] === "number" && isFinite(r.v[k])) v[k] = Math.max(0, r.v[k]); fill(); draw(); keep(); }
        note.textContent = r && r.note || "";
      }, function (err) { note.textContent = err && err.message || "مقدرناش نجيب أرقامك دلوقتي. اكتبها بإيدك."; })
        .then(function () { b.disabled = false; b.textContent = "📥 املاها من أرقام متجري"; });
    };
    if (opt.mode === "public" && location.hash.length > 1) note.textContent = "دي أرقام حد بعتهالك. غيّرها براحتك.";

    // the bottom bar on phones, while the result card is out of sight
    // the chat bubble (widget.js reads --sb-lift) steps up above the bar instead of covering it; nothing to lift where the bar isn't drawn
    var bar = q("#scBar"), out = q(".sc-out"), html = document.documentElement;
    function lift(on) { var h = on ? bar.offsetHeight : 0; if (h) html.style.setProperty("--sb-lift", (h + 4) + "px"); else html.style.removeProperty("--sb-lift"); }
    if ("IntersectionObserver" in window) new IntersectionObserver(function (es) { var on = !es[0].isIntersecting; bar.classList.toggle("on", on); lift(on); }, { threshold: 0.05 }).observe(out);

    fill(); draw();
    return { values: v, work: work };
  }

  function readHash(v) {
    var hs = (location.hash || "").replace(/^#/, ""); if (!hs) return;
    hs.split("&").forEach(function (p) { var kv = p.split("="); if (kv[0] in DEF) { var x = parseFloat(decodeURIComponent(kv[1] || "")); if (isFinite(x) && x >= 0) v[kv[0]] = x; } });
  }

  window.SbCalc = { mount: mount, work: work, defaults: DEF };
})();
