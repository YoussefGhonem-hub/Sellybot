/* «📊 تحليلات متجري» (Stats.cs, api/stats.ashx): the store's numbers from every place it sells («متجري», Shopify, EasyOrders, Excel,
   by hand). dashboard.html loads this file when the tab opens: SbStats.open(root, ctx).
   ctx: { api, fmt, esc, toast, hasF, me, file(phone), offer(aud, text), report() }
   Parts marked plus come from the "statsplus" plan gate (the server leaves them out otherwise). Charts are plain SVG, so they follow the
   theme's colours (var(--…)). Numbers from the server come in 0-9 and are shown in the page's digits. */
(function () {
  "use strict";
  var C, root, st = { p: "month", from: "", to: "", src: "", d: null, busy: false, costs: null, showCosts: false, prodTab: "qty", custTab: "spend", slowTab: "stopped" };
  var PRESETS = [["month", "الشهر ده"], ["last", "الشهر اللي فات"], ["3m", "آخر ٣ شهور"], ["6m", "آخر ٦ شهور"], ["12m", "آخر سنة"]];
  var SRC = { shop: "«متجري»", shopify: "Shopify", eo: "EasyOrders", excel: "من ملف", hand: "بإيدك" };
  var STATUS = { open: ["⏳", "لسه", "#d99a1c"], shipped: ["🚚", "اتشحن", "#5b6bd6"], delivered: ["✅", "اتسلّم", "var(--ok)"], returned: ["↩️", "رجع", "var(--err)"], cancelled: ["❌", "اتلغى", "#9a8f85"] };
  var MONTHS = ["يناير", "فبراير", "مارس", "إبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"];
  var css = false;

  function ar(t) { return String(t == null ? "" : t).replace(/[0-9]/g, function (d) { return "٠١٢٣٤٥٦٧٨٩"[d]; }); }
  function e(t) { return C.esc(t); }
  function n(v) { return C.fmt(Math.round(v || 0)); }
  function cur() { return st.d && st.d.cur || "ج.م"; }
  function mny(v) { return n(v) + " " + e(cur()); }
  function pct(a, b) { return b > 0 ? C.fmt(Math.round(a / b * 1000) / 10) + "%" : "—"; }
  function day(iso) { var p = String(iso || "").split("-"); return p.length < 3 ? "" : ar(+p[2]) + " " + MONTHS[+p[1] - 1]; }
  function mon(ym, short) { var p = String(ym || "").split("-"); var m = MONTHS[+p[1] - 1] || ""; return short ? m : m + " " + ar(p[0]); }
  function localPhone(p) { p = String(p || ""); return p.length === 12 && p.indexOf("20") === 0 ? "0" + p.slice(2) : "+" + p; }
  function plural(v, one, two, few, many) { v = Math.round(v); return v === 1 ? one : v === 2 ? two : C.fmt(v) + " " + (v <= 10 ? few : (many || few)); }
  function ordN(v) { return v === 0 ? "مفيش أوردرات" : plural(v, "أوردر واحد", "أوردرين", "أوردرات", "أوردر"); }

  // ▲ 12% / ▼ 8%: good is green; for what's better lower (returns), pass bad=true
  function chg(v, bad) {
    if (v == null) return '<span class="st-chg">—</span>';
    if (Math.abs(v) < 0.5) return '<span class="st-chg">زي ما هو</span>';
    var up = v > 0, good = bad ? !up : up;
    return '<span class="st-chg ' + (good ? "up" : "down") + '" title="مقارنة بالفترة اللي قبلها">' + (up ? "▲" : "▼") + " " + C.fmt(Math.abs(Math.round(v))) + "%</span>";
  }

  function style() {
    if (css) return; css = true;
    var s = document.createElement("style");
    s.textContent = [
      ".st-head{display:flex;align-items:flex-end;justify-content:space-between;gap:12px;flex-wrap:wrap;margin:4px 0 14px}",
      ".st-head h2{margin:0}.st-head p{margin:4px 0 0;color:var(--muted)}",
      ".st-bar{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin-bottom:14px}",
      ".st-chips{display:flex;gap:6px;flex-wrap:wrap}",
      ".st-chip{border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:999px;padding:7px 13px;cursor:pointer;font:inherit;font-size:.9rem}",
      ".st-chip.on{background:var(--brand);border-color:var(--brand);color:#fff;font-weight:600}",
      ".st-chip:focus-visible{outline:2px solid var(--brand);outline-offset:2px}",
      ".st-range{display:flex;gap:6px;align-items:center;flex-wrap:wrap}.st-range input{padding:6px 8px;border:1px solid var(--line);border-radius:9px;background:var(--card);color:var(--ink);font:inherit}",
      ".st-cmp{color:var(--muted);font-size:.86rem;margin:-6px 0 14px}",
      ".st-kpis{display:grid;grid-template-columns:repeat(auto-fill,minmax(170px,1fr));gap:10px;margin-bottom:14px}",
      ".st-k{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:13px 14px;box-shadow:var(--shadow);min-width:0}",
      ".st-k small{color:var(--muted);display:block;font-size:.82rem}.st-k b{display:block;font-size:1.35rem;margin:3px 0 2px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}",
      ".st-k i{font-style:normal;color:var(--muted);font-size:.8rem;display:flex;gap:6px;align-items:center;flex-wrap:wrap}",
      ".st-k.hi{border-color:color-mix(in srgb,var(--brand) 45%,var(--line));background:linear-gradient(160deg,color-mix(in srgb,var(--brand) 9%,var(--card)),var(--card))}",
      ".st-chg{font-size:.78rem;font-weight:700;border-radius:999px;padding:1px 7px;background:var(--soft);color:var(--muted);white-space:nowrap}",
      ".st-chg.up{color:var(--ok);background:color-mix(in srgb,var(--ok) 13%,transparent)}.st-chg.down{color:var(--err);background:color-mix(in srgb,var(--err) 12%,transparent)}",
      ".st-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:14px;margin-bottom:14px}",
      ".st-grid>.card,.st-one{min-width:0}.st-one{margin-bottom:14px}",
      "@media(max-width:900px){.st-grid{grid-template-columns:1fr}}",
      ".st-card h3{margin:0 0 4px;font-size:1.05rem;display:flex;align-items:center;gap:8px;flex-wrap:wrap}.st-card h3 .sp{flex:1}",
      ".st-card .sub{color:var(--muted);font-size:.86rem;margin:0 0 10px}",
      ".st-svg{width:100%;height:auto;display:block;overflow:visible;direction:ltr}",
      ".st-svg text{fill:var(--muted);font-size:11px;font-family:inherit}",
      ".st-svg .grid{stroke:var(--line);stroke-width:1}",
      ".st-svg rect.b{fill:var(--brand);opacity:.85;transition:opacity .15s}.st-svg rect.b:hover{opacity:1}",
      ".st-svg rect.g{fill:var(--ok);opacity:.8}.st-svg rect.neg{fill:var(--err);opacity:.8}",
      ".st-svg path.l{fill:none;stroke:var(--ok);stroke-width:2.4;stroke-linejoin:round;stroke-linecap:round}",
      ".st-svg circle.dot{fill:var(--card);stroke:var(--ok);stroke-width:2}",
      ".st-leg{display:flex;gap:14px;flex-wrap:wrap;font-size:.82rem;color:var(--muted);margin-top:6px}.st-leg span{display:inline-flex;align-items:center;gap:6px}",
      ".st-leg i{width:11px;height:11px;border-radius:3px;display:inline-block}",
      ".st-rows{display:flex;flex-direction:column;gap:8px}",
      ".st-row{display:grid;grid-template-columns:minmax(0,1.3fr) minmax(0,2fr) auto;gap:10px;align-items:center;font-size:.9rem}",
      ".st-row .nm{white-space:nowrap;overflow:hidden;text-overflow:ellipsis}",
      "@media (max-width:560px){.st-row{grid-template-columns:minmax(0,1fr) auto;row-gap:4px}.st-row .nm{grid-column:1/-1;white-space:normal}}",
      ".st-track{height:10px;background:var(--soft);border-radius:99px;overflow:hidden;display:flex}.st-track span{display:block;height:100%;background:var(--brand)}",
      ".st-row .v{color:var(--muted);font-size:.84rem;white-space:nowrap;text-align:left}",
      ".st-donut{display:flex;gap:18px;align-items:center;flex-wrap:wrap}.st-donut svg{width:150px;height:150px;flex:none}",
      ".st-donut ul{list-style:none;margin:0;padding:0;display:flex;flex-direction:column;gap:6px;font-size:.9rem;flex:1;min-width:180px}",
      ".st-donut li{display:flex;gap:8px;align-items:center}.st-donut li i{width:10px;height:10px;border-radius:50%;flex:none}.st-donut li b{margin-inline-start:auto}",
      ".st-tbl{width:100%;border-collapse:collapse;font-size:.9rem}.st-tbl th{color:var(--muted);font-weight:600;text-align:start;font-size:.8rem;padding:6px 6px;border-bottom:1px solid var(--line)}",
      ".st-tbl td{padding:8px 6px;border-bottom:1px solid var(--line);vertical-align:middle}.st-tbl tr:last-child td{border-bottom:0}",
      ".st-tbl .num{white-space:nowrap}.st-tbl .nm{max-width:240px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}",
      ".st-wrap{overflow-x:auto;-webkit-overflow-scrolling:touch}",
      ".st-acts{display:flex;gap:6px;justify-content:flex-end}.st-acts a,.st-acts button{border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:9px;padding:4px 9px;cursor:pointer;text-decoration:none;font:inherit;font-size:.82rem;white-space:nowrap}",
      ".st-acts a:hover,.st-acts button:hover{border-color:var(--brand)}",
      ".st-seg{display:inline-flex;background:var(--soft);border:1px solid var(--line);border-radius:10px;padding:3px;gap:2px}",
      ".st-seg button{border:0;background:none;padding:5px 10px;border-radius:8px;cursor:pointer;color:var(--muted);font:inherit;font-size:.84rem}.st-seg button.on{background:var(--card);color:var(--ink);font-weight:600;box-shadow:var(--shadow)}",
      ".st-tips{display:grid;grid-template-columns:repeat(auto-fill,minmax(260px,1fr));gap:10px;margin-bottom:14px}",
      ".st-tip{display:flex;gap:10px;align-items:flex-start;border-radius:14px;padding:12px 13px;border:1px solid var(--line);background:var(--card);font-size:.92rem;line-height:1.6}",
      ".st-tip .ic{font-size:1.25rem;line-height:1.2}.st-tip.bad{border-color:color-mix(in srgb,var(--err) 35%,var(--line));background:color-mix(in srgb,var(--err) 6%,var(--card))}",
      ".st-tip.good{border-color:color-mix(in srgb,var(--ok) 35%,var(--line));background:color-mix(in srgb,var(--ok) 6%,var(--card))}",
      ".st-pl{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1.1fr);gap:16px;align-items:start}@media(max-width:760px){.st-pl{grid-template-columns:1fr}}",
      ".st-verdict{border-radius:14px;padding:16px;text-align:center}.st-verdict b{display:block;font-size:1.8rem;margin:4px 0}.st-verdict small{color:var(--muted)}",
      ".st-verdict.win{background:color-mix(in srgb,var(--ok) 11%,var(--card));border:1px solid color-mix(in srgb,var(--ok) 35%,var(--line))}.st-verdict.win b{color:var(--ok)}",
      ".st-verdict.loss{background:color-mix(in srgb,var(--err) 10%,var(--card));border:1px solid color-mix(in srgb,var(--err) 35%,var(--line))}.st-verdict.loss b{color:var(--err)}",
      ".st-verdict.even,.st-verdict.none{background:var(--soft);border:1px solid var(--line)}",
      ".st-est{display:inline-block;font-size:.78rem;border-radius:99px;padding:2px 9px;background:color-mix(in srgb,#d99a1c 16%,transparent);color:#a8740c;font-weight:600}",
      ":root[data-theme=dark] .st-est{color:#f0c060}",
      ".st-calc{list-style:none;margin:0;padding:0;font-size:.92rem}.st-calc li{display:flex;justify-content:space-between;gap:10px;padding:7px 0;border-bottom:1px dashed var(--line)}",
      ".st-calc li.tot{border-bottom:0;font-weight:700;font-size:1rem}.st-calc li .m{white-space:nowrap}.st-calc li.minus .m{color:var(--err)}",
      ".st-miss{margin-top:10px;font-size:.86rem;color:var(--muted)}",
      ".st-form{display:grid;grid-template-columns:repeat(auto-fill,minmax(190px,1fr));gap:10px;margin:10px 0}",
      ".st-form label{display:flex;flex-direction:column;gap:4px;font-size:.84rem;color:var(--muted)}",
      ".st-form input,.st-cost input{padding:8px 10px;border:1px solid var(--line);border-radius:10px;background:var(--card);color:var(--ink);font:inherit;width:100%;box-sizing:border-box}",
      ".st-cost input{max-width:110px}",
      ".st-heat{display:grid;grid-template-columns:repeat(24,1fr);gap:3px;align-items:end;height:110px}",
      ".st-heat span{display:block;background:var(--brand);border-radius:4px 4px 2px 2px;min-height:3px;opacity:.85}",
      ".st-heat-x{display:grid;grid-template-columns:repeat(24,1fr);gap:3px;font-size:10px;color:var(--muted);text-align:center;margin-top:4px}",
      ".st-empty{text-align:center;padding:34px 16px;color:var(--muted)}.st-empty b{display:block;color:var(--ink);font-size:1.1rem;margin-bottom:6px}",
      ".st-note{font-size:.82rem;color:var(--muted);margin-top:8px}",
      ".st-link{background:none;border:0;color:var(--brand);cursor:pointer;font:inherit;padding:0;text-decoration:underline}",
      ".st-sk{height:120px;border-radius:14px;background:linear-gradient(90deg,var(--soft),var(--line),var(--soft));background-size:200% 100%;animation:stsk 1.2s infinite}",
      "@keyframes stsk{to{background-position:-200% 0}}@media(prefers-reduced-motion:reduce){.st-sk{animation:none}}"
    ].join("\n");
    document.head.appendChild(s);
  }

  // ---------------- charts ----------------
  // the charts are drawn at the card's own width, so their words stay readable on a phone
  function cw() { var w = root && root.clientWidth ? root.clientWidth - 44 : 660; return Math.max(300, Math.min(1000, w)); }
  function nice(max) { if (max <= 0) return 1; var p = Math.pow(10, Math.floor(Math.log10(max))), f = max / p; return (f <= 1 ? 1 : f <= 2 ? 2 : f <= 5 ? 5 : 10) * p; }
  function short(v) { v = Math.round(v); return Math.abs(v) >= 1e6 ? ar((v / 1e6).toFixed(1).replace(/\.0$/, "")) + " م" : Math.abs(v) >= 1e4 ? ar(Math.round(v / 1e3)) + " ألف" : C.fmt(v); }

  // bars = sales, the line = what was delivered. rows: [[label, bar, line, title]]
  function barLine(rows, opts) {
    opts = opts || {};
    var W = cw(), H = W < 500 ? 200 : 230, L = 48, R = 8, T = 10, B = 26, w = W - L - R, h = H - T - B;
    var max = nice(Math.max.apply(null, rows.map(function (r) { return Math.max(r[1], r[2] || 0); }).concat([1])));
    var bw = w / Math.max(rows.length, 1), g = '<svg class="st-svg" viewBox="0 0 ' + W + " " + H + '" role="img" aria-label="' + e(opts.label || "") + '">';
    for (var i = 0; i <= 4; i++) { var y = T + h - h * i / 4; g += '<line class="grid" x1="' + L + '" x2="' + (W - R) + '" y1="' + y + '" y2="' + y + '"/><text x="' + (L - 6) + '" y="' + (y + 4) + '" text-anchor="end">' + short(max * i / 4) + "</text>"; }
    var every = Math.ceil(rows.length / Math.max(3, Math.floor(W / 85))), pts = [];
    rows.forEach(function (r, i) {
      // RTL reading: the newest on the left like the page's text runs? Charts read in time order left→right, as Arabic charts usually do.
      var x = L + i * bw, bh = h * r[1] / max, pad = Math.min(bw * 0.18, 6);
      g += '<rect class="b" x="' + (x + pad) + '" y="' + (T + h - bh) + '" width="' + Math.max(1, bw - pad * 2) + '" height="' + Math.max(0, bh) + '" rx="3"><title>' + e(r[3] || "") + "</title></rect>";
      if (opts.line) pts.push([x + bw / 2, T + h - h * (r[2] || 0) / max]);
      if (i % every === 0) g += '<text x="' + (x + bw / 2) + '" y="' + (H - 8) + '" text-anchor="middle">' + e(r[0]) + "</text>";
    });
    if (opts.line && pts.length) {
      g += '<path class="l" d="M' + pts.map(function (p) { return p[0].toFixed(1) + " " + p[1].toFixed(1); }).join(" L") + '"/>';
      if (pts.length <= 31) pts.forEach(function (p) { g += '<circle class="dot" cx="' + p[0].toFixed(1) + '" cy="' + p[1].toFixed(1) + '" r="2.6"/>'; });
    }
    return g + "</svg>";
  }

  // the months: sales (bars) and profit (green / red bars beside them) when known
  function monthsChart(ms, withProfit) {
    var W = cw(), H = W < 500 ? 210 : 240, L = 48, R = 8, T = 10, B = 26, w = W - L - R, h = H - T - B, narrow = W < 560;
    var vals = []; ms.forEach(function (m) { vals.push(m.sales); if (withProfit && m.profit != null) vals.push(m.profit); });
    var max = nice(Math.max.apply(null, vals.concat([1]))), min = Math.min.apply(null, vals.concat([0])), lo = min < 0 ? -nice(-min) : 0, span = max - lo;
    var Y = function (v) { return T + h - h * (v - lo) / span; };
    var g = '<svg class="st-svg" viewBox="0 0 ' + W + " " + H + '" role="img" aria-label="المبيعات كل شهر">';
    for (var i = 0; i <= 4; i++) { var v = lo + span * i / 4, y = Y(v); g += '<line class="grid" x1="' + L + '" x2="' + (W - R) + '" y1="' + y + '" y2="' + y + '"/><text x="' + (L - 6) + '" y="' + (y + 4) + '" text-anchor="end">' + short(v) + "</text>"; }
    var bw = w / ms.length;
    ms.forEach(function (m, i) {
      var x = L + i * bw, pad = bw * 0.14, one = withProfit ? (bw - pad * 2) / 2 : bw - pad * 2, y0 = Y(0);
      g += '<rect class="b" x="' + (x + pad) + '" y="' + Y(m.sales) + '" width="' + one + '" height="' + Math.max(0, y0 - Y(m.sales)) + '" rx="3"><title>' + e(mon(m.m) + ": مبيعات " + n(m.sales) + " " + cur() + "، " + ordN(m.orders)) + "</title></rect>";
      if (withProfit && m.profit != null) {
        var py = Y(Math.max(m.profit, 0)), ph = Math.abs(Y(m.profit) - y0);
        g += '<rect class="' + (m.profit < 0 ? "neg" : "g") + '" x="' + (x + pad + one) + '" y="' + py + '" width="' + one + '" height="' + Math.max(0, ph) + '" rx="3"><title>' + e(mon(m.m) + ": " + (m.profit < 0 ? "خسارة " : "مكسب ") + n(Math.abs(m.profit)) + " " + cur() + (m.sure ? "" : " (تقريبي)")) + "</title></rect>";
      }
      g += '<text x="' + (x + bw / 2) + '" y="' + (H - 8) + '" text-anchor="middle">' + e(narrow ? ar(+m.m.slice(5)) : mon(m.m, true)) + "</text>";
    });
    return g + "</svg>";
  }

  function donut(parts) {
    var tot = parts.reduce(function (a, p) { return a + p.v; }, 0), r = 52, c = 2 * Math.PI * r, off = 0;
    var g = '<svg viewBox="0 0 140 140" role="img" aria-label="حالة الأوردرات"><circle cx="70" cy="70" r="' + r + '" fill="none" stroke="var(--soft)" stroke-width="20"/>';
    parts.forEach(function (p) {
      if (!p.v || !tot) return; var len = c * p.v / tot;
      g += '<circle cx="70" cy="70" r="' + r + '" fill="none" stroke="' + p.c + '" stroke-width="20" stroke-dasharray="' + len.toFixed(2) + " " + (c - len).toFixed(2) + '" stroke-dashoffset="' + (-off).toFixed(2) + '" transform="rotate(-90 70 70)"><title>' + e(p.n + ": " + C.fmt(p.v)) + "</title></circle>";
      off += len;
    });
    return g + '<text x="70" y="66" text-anchor="middle" style="fill:var(--ink);font-size:22px;font-weight:700">' + C.fmt(tot) + '</text><text x="70" y="86" text-anchor="middle" style="fill:var(--muted);font-size:11px">أوردر</text></svg>';
  }

  function hbars(list, val, label, right, color) {
    var max = Math.max.apply(null, list.map(val).concat([1]));
    return '<div class="st-rows">' + list.map(function (x) {
      return '<div class="st-row"><span class="nm" title="' + e(label(x)) + '">' + e(label(x)) + '</span><span class="st-track"><span style="width:' + Math.max(2, val(x) / max * 100).toFixed(1) + "%" + (color ? ";background:" + color(x) : "") + '"></span></span><span class="v">' + right(x) + "</span></div>";
    }).join("") + "</div>";
  }

  function card(title, sub, body, extra, cls) {
    return '<section class="card st-card' + (cls ? " " + cls : "") + '"><h3>' + title + (extra ? '<span class="sp"></span>' + extra : "") + "</h3>" + (sub ? '<p class="sub">' + sub + "</p>" : "") + body + "</section>";
  }
  function seg(name, list, on) { return '<div class="st-seg" role="tablist">' + list.map(function (x) { return '<button type="button" role="tab" aria-selected="' + (x[0] === on) + '" class="' + (x[0] === on ? "on" : "") + '" data-seg="' + name + ":" + x[0] + '">' + x[1] + "</button>"; }).join("") + "</div>"; }

  // ---------------- loading ----------------
  function query() {
    var q = "p=" + encodeURIComponent(st.p) + (st.src ? "&src=" + st.src : "");
    if (st.p === "x") q += "&from=" + st.from + "&to=" + st.to;
    return q;
  }
  async function load() {
    st.busy = true; draw();
    try { st.d = await C.api("api/stats.ashx?" + query()); st.err = ""; }
    catch (x) { st.err = x.message; }
    st.busy = false; draw();
  }

  // ---------------- the page ----------------
  function draw() {
    var plus = C.hasF("statsplus"), d = st.d;
    var head = '<div class="st-head"><div><h2>📊 تحليلات متجري</h2><p>' + (plus ? "متجرك كسبان ولا خسران، بيبيع إيه، ومين أحسن زباينك، وأحسن وقت تبيع فيه" : "متجرك بيبيع كام وإيه، والأوردرات جاية منين، ومين أحسن زباينك") + ".</p></div>" +
      '<div class="pt-acts"><a class="btn ghost sm vid-btn" href="reels.html#stats" target="_blank" rel="noopener" title="تحليلات متجري خطوة بخطوة" style="text-decoration:none"><span aria-hidden="true">🎬</span> فيديو الشرح</a>' +
      (plus && d ? '<a class="btn ghost sm" href="api/stats.ashx?export=1&' + query() + '" style="text-decoration:none">📥 نزّل Excel</a>' : "") + "</div></div>";
    var presets = PRESETS.map(function (p) { return '<button type="button" class="st-chip' + (st.p === p[0] ? " on" : "") + '" data-p="' + p[0] + '">' + p[1] + "</button>"; }).join("") +
      (plus ? '<button type="button" class="st-chip' + (st.p === "x" ? " on" : "") + '" data-p="x">📅 فترة تختارها</button>' : "");
    var range = st.p === "x" ? '<div class="st-range"><label>من <input type="date" id="stFrom" value="' + e(st.from) + '"></label><label>لحد <input type="date" id="stTo" value="' + e(st.to) + '"></label><button class="btn sm" type="button" id="stGo">اعرض</button></div>' : "";
    var srcs = d && d.sources && d.sources.length > 1 ? '<div class="st-chips" aria-label="مصدر الأوردرات"><button type="button" class="st-chip' + (!st.src ? " on" : "") + '" data-src="">كل المصادر</button>' + d.sources.map(function (k) { return '<button type="button" class="st-chip' + (st.src === k ? " on" : "") + '" data-src="' + k + '">' + SRC[k] + "</button>"; }).join("") + "</div>" : "";
    var h = head + '<div class="st-bar"><div class="st-chips" role="group" aria-label="الفترة">' + presets + "</div>" + range + "</div>" + (srcs ? '<div class="st-bar">' + srcs + "</div>" : "");
    if (st.err) h += '<div class="card st-empty"><b>مقدرناش نجيب الأرقام</b>' + e(st.err) + '<div style="margin-top:12px"><button class="btn sm" type="button" data-a="again">جرّب تاني</button></div></div>';
    else if (!d) h += '<div class="st-kpis">' + "<div class=st-sk></div>".repeat(4) + '</div><div class="st-sk" style="height:260px"></div>';
    else h += body(d, plus);
    root.innerHTML = h;
    if (st.busy && d) root.style.opacity = ".6"; else root.style.opacity = "";
  }

  function body(d, plus) {
    var k = d.kpi, ch = d.change, h = "";
    h += '<p class="st-cmp">من ' + day(d.from) + " لـ " + day(d.to) + (d.fair ? " · مقارنة بـ " + day(d.prevFrom) + " لـ " + day(d.prevTo) : " · مفيش أوردرات كفاية قبلها عشان نقارن") + (d.otherCur ? " · " + plural(d.otherCur, "أوردر واحد", "أوردرين", "أوردرات", "أوردر") + " بعملة تانية مش محسوبين" : "") + "</p>";
    if (!d.everOrders) return h + '<div class="card st-empty"><b>لسه مفيش أوردرات نحسب منها</b>أول ما أوردرات متجرك تيجي من «متجري» أو Shopify أو EasyOrders هتظهر هنا لوحدها.<br>عندك أوردرات قديمة؟ ارفعها من «👥 زبايني» ← «ارفع أوردرات قديمة».</div>';
    // the tips first: they're what the owner acts on
    if (plus && d.tips && d.tips.length) h += '<div class="st-tips">' + d.tips.map(function (t) { return '<div class="st-tip ' + e(t.kind) + '"><span class="ic" aria-hidden="true">' + e(t.icon) + "</span><span>" + e(ar(t.text)) + "</span></div>"; }).join("") + "</div>";
    var fin = k.delivered + k.returned;
    h += '<div class="st-kpis">' +
      kpi("💰 المبيعات", mny(k.sales), chg(ch.sales) + "<span>من غير الملغي والمرتجع</span>", true) +
      kpi("✅ اللي اتسلّم فعلًا", mny(k.got), chg(ch.got) + "<span>" + ordN(k.delivered) + "</span>") +
      kpi("🧾 الأوردرات", C.fmt(k.orders), chg(ch.orders) + "<span>" + C.fmt(k.open) + " لسه شغالة</span>") +
      kpi("🧺 متوسط الأوردر", mny(k.aov), chg(ch.aov)) +
      kpi("🚚 نسبة التسليم", fin ? pct(k.delivered, fin) : "—", "<span>من اللي خرج للشحن</span>") +
      kpi("↩️ المرتجع", C.fmt(k.returned), "<span>" + (fin ? pct(k.returned, fin) + " من اللي خرج" : "—") + "</span>") +
      kpi("❌ الملغي", C.fmt(k.cancelled), "<span>" + pct(k.cancelled, k.orders) + " من الأوردرات</span>") +
      kpi("👥 الزباين", C.fmt(k.customers), chg(ch.customers) + "<span>" + C.fmt(k.new) + " جداد · " + C.fmt(k.back) + " رجعوا</span>") +
      kpi("🔁 اشتروا تاني", k.customers ? pct(k.back, k.customers) : "—", "<span>من زباين الفترة اشتروا قبل كده</span>") +
      "</div>";
    if (plus && d.money) h += profit(d);
    // sales over time
    var unitName = d.unit === "day" ? "كل يوم" : d.unit === "week" ? "كل أسبوع" : "كل شهر";
    var rows = d.series.map(function (r) { return [d.unit === "month" ? mon(r[0].slice(0, 7), true) : day(r[0]), r[2], r[3], (d.unit === "week" ? "أسبوع " : "") + (d.unit === "month" ? mon(r[0].slice(0, 7)) : day(r[0])) + ": " + ordN(r[1]) + "، مبيعات " + n(r[2]) + " " + cur() + "، اتسلّم " + n(r[3])]; });
    h += '<div class="st-one">' + card("📈 المبيعات " + unitName, "", barLine(rows, { line: true, label: "المبيعات " + unitName }) + '<div class="st-leg"><span><i style="background:var(--brand)"></i>المبيعات</span><span><i style="background:var(--ok)"></i>اللي اتسلّم</span></div>') + "</div>";
    // the months
    var withProfit = plus && d.months.some(function (m) { return m.profit != null; });
    h += '<div class="st-one">' + card("🗓️ آخر 12 شهر", withProfit ? "المبيعات والمكسب كل شهر" + (d.months.some(function (m) { return m.profit != null && !m.sure; }) ? ' <span class="st-est">تقريبي</span>' : "") : "المبيعات كل شهر، عشان تشوف شهرك ده جنب اللي قبله",
      monthsChart(d.months, withProfit) + '<div class="st-leg"><span><i style="background:var(--brand)"></i>المبيعات</span>' + (withProfit ? '<span><i style="background:var(--ok)"></i>المكسب</span><span><i style="background:var(--err)"></i>الخسارة</span>' : "") + "</div>" + monthsTable(d.months, withProfit)) + "</div>";
    // statuses + sources
    var parts = d.statuses.map(function (x) { return { n: STATUS[x.k][1], v: x.n, c: STATUS[x.k][2], egp: x.egp, ic: STATUS[x.k][0] }; });
    h += '<div class="st-grid">' +
      card("📦 حالة الأوردرات", "", '<div class="st-donut">' + donut(parts) + "<ul>" + parts.map(function (p) { return '<li><i style="background:' + p.c + '"></i>' + p.ic + " " + p.n + "<b>" + C.fmt(p.v) + "</b><small>" + mny(p.egp) + "</small></li>"; }).join("") + "</ul></div>") +
      card("🧭 الأوردرات جاية منين", "", d.bySource.length ? hbars(d.bySource, function (x) { return x.orders; }, function (x) { return x.name; }, function (x) { return ordN(x.orders) + " · " + mny(x.sales); }) : '<p class="sub">مفيش أوردرات في الفترة دي.</p>', d.hasShop && C.me && C.me.shop ? '<button type="button" class="st-link" data-a="report">زيارات «متجري» والبحث ←</button>' : "") +
      "</div>";
    // products
    h += '<div class="st-one">' + products(d, plus) + "</div>";
    // customers
    h += '<div class="st-one">' + customers(d) + "</div>";
    if (plus) {
      h += '<div class="st-grid">' + cities(d) + when(d) + "</div>";
      h += '<div class="st-one">' + slow(d) + "</div>";
    }
    if (d.guessed) h += '<p class="st-note">ℹ️ ' + plural(d.guessed, "أوردر واحد", "أوردرين", "أوردرات", "أوردر") + " من غير تفاصيل منتجات (من ملف أو قديمة)، فقسّمنا مبلغهم على المنتجات المكتوبة فيهم بالتقريب.</p>";
    return h;
  }

  function kpi(t, v, sub, hi) { return '<div class="st-k' + (hi ? " hi" : "") + '"><small>' + t + "</small><b>" + v + "</b><i>" + (sub || "") + "</i></div>"; }

  function monthsTable(ms, withProfit) {
    var list = ms.slice().reverse().filter(function (m) { return m.orders > 0; });
    if (!list.length) return "";
    return '<details style="margin-top:10px"><summary class="st-link" style="text-decoration:none">📋 الأرقام شهر شهر</summary><div class="st-wrap"><table class="st-tbl"><thead><tr><th>الشهر</th><th>أوردرات</th><th>المبيعات</th><th>اتسلّم</th><th>رجع</th>' + (withProfit ? "<th>المكسب</th>" : "") + "</tr></thead><tbody>" +
      list.map(function (m) { return "<tr><td>" + mon(m.m) + '</td><td class="num">' + C.fmt(m.orders) + '</td><td class="num">' + mny(m.sales) + '</td><td class="num">' + mny(m.got) + '</td><td class="num">' + C.fmt(m.returned) + "</td>" + (withProfit ? '<td class="num" style="color:' + (m.profit < 0 ? "var(--err)" : "var(--ok)") + '">' + (m.profit < 0 ? "−" : "") + mny(Math.abs(m.profit)) + (m.sure ? "" : " *") + "</td>" : "") + "</tr>"; }).join("") +
      "</tbody></table></div>" + (withProfit ? '<p class="st-note">* تقريبي: ناقص سعر شرا أو تكلفة شحن.</p>' : "") + "</details>";
  }

  function profit(d) {
    var m = d.money, cf = m.conf || {};
    var vt = { win: ["🎉 متجرك كسبان", "صافي مكسبك"], loss: ["⚠️ متجرك خسران", "الخسارة"], even: ["متجرك على الحركرك", "لا مكسب ولا خسارة"], none: ["لسه مفيش أوردرات اتسلّمت", "أول ما أوردر يتسلّم هنحسب مكسبك"] }[m.verdict];
    var prevLine = m.prevProfit != null && m.verdict !== "none" ? '<div style="margin-top:6px">' + chg(m.prevProfit !== 0 ? (m.profit - m.prevProfit) / Math.abs(m.prevProfit) * 100 : null) + ' <small>الفترة اللي قبلها: ' + (m.prevProfit < 0 ? "خسارة " : "") + mny(Math.abs(m.prevProfit)) + "</small></div>" : "";
    var left = '<div class="st-verdict ' + m.verdict + '"><small>' + vt[0] + (m.sure ? "" : ' · <span class="st-est">تقريبي</span>') + '</small><b>' + (m.verdict === "none" ? "—" : (m.profit < 0 ? "−" : "") + mny(Math.abs(m.profit))) + "</b><small>" + vt[1] + (m.revenue > 0 && m.verdict !== "none" ? " · " + C.fmt(m.pct) + "% من اللي اتسلّم" : "") + "</small>" + prevLine + "</div>" +
      (m.openOrders ? '<p class="st-note">⏳ لسه ' + ordN(m.openOrders) + " شغالة بقيمة " + mny(m.expected) + "، هتتحسب أول ما تتسلّم.</p>" : "");
    var li = function (t, v, minus, note) { return '<li class="' + (minus ? "minus" : "") + '"><span>' + t + (note ? ' <small style="color:var(--muted)">' + note + "</small>" : "") + '</span><span class="m">' + (minus && v ? "− " : "") + mny(v) + "</span></li>"; };
    var calc = '<ul class="st-calc">' + li("✅ اللي اتسلّم للزباين", m.revenue) +
      li("📦 سعر شرا المنتجات", m.cogs, true, m.unknown > 0 ? "(ناقص " + mny(m.unknown) + " مبيعات مالهاش سعر شرا)" : m.marginUsed ? "(من نسبة مكسبك)" : "") +
      li("🚚 الشحن", m.ship, true, cf.ship == null ? "(مش مكتوب)" : "") +
      li("↩️ المرتجع", m.returns, true, m.returnGuess ? "(حسبناه زي الشحن)" : "") +
      (m.sellybot ? li("🤖 اشتراكك في Sellybot", m.sellybot, true) : "") +
      (m.fixed ? li("🏠 مصاريف ثابتة", m.fixed, true, "(إعلانات وإيجار ومرتبات)") : "") +
      '<li class="tot"><span>' + (m.profit < 0 ? "الخسارة" : "صافي المكسب") + '</span><span class="m" style="color:' + (m.profit < 0 ? "var(--err)" : "var(--ok)") + '">' + (m.profit < 0 ? "−" : "") + mny(Math.abs(m.profit)) + "</span></li></ul>" +
      (m.missing && m.missing.length ? '<div class="st-miss">✍️ ناقصنا: ' + e(ar(m.missing.join("، "))) + '. <button type="button" class="st-link" data-a="costs">اكتبها هنا</button> والرقم يبقى أدق.</div>' : "");
    var form = st.showCosts ? costsForm(cf) : "";
    return '<div class="st-one">' + card("💵 كسبان ولا خسران؟", "المكسب من الأوردرات اللي اتسلّمت بس، بعد تمن المنتجات والشحن والمرتجع ومصاريفك.", '<div class="st-pl"><div>' + left + "</div><div>" + calc + "</div></div>" + form,
      '<button type="button" class="btn ghost sm" data-a="costs" aria-expanded="' + st.showCosts + '">⚙️ حساب المكسب</button>') + "</div>";
  }

  function val(v) { return v == null ? "" : String(v); }
  function costsForm(cf) {
    var h = '<div style="border-top:1px solid var(--line);margin-top:14px;padding-top:12px"><b>⚙️ اكتب تكاليفك، والمكسب يتحسب صح</b><p class="sub" style="margin-top:4px">سيب الخانة فاضية لو مش عارفها. الأرقام دي بتفضل عندك ومحدش بيشوفها.</p>' +
      '<div class="st-form">' +
      '<label>🚚 الشحن بيكلّفك كام على الأوردر؟ (' + e(cur()) + ')<input id="stShip" inputmode="decimal" value="' + e(val(cf.ship)) + '" placeholder="مثلًا 60"></label>' +
      '<label>↩️ الأوردر اللي بيرجع بيكلّفك كام؟<input id="stRet" inputmode="decimal" value="' + e(val(cf.ret)) + '" placeholder="لو فاضي: زي الشحن"></label>' +
      '<label>📦 نسبة مكسبك في المنتج (%)<input id="stMargin" inputmode="decimal" value="' + e(val(cf.margin)) + '" placeholder="مثلًا 30"></label>' +
      '<label>🏠 مصاريف ثابتة في الشهر<input id="stMonthly" inputmode="decimal" value="' + e(val(cf.monthly)) + '" placeholder="إعلانات، إيجار، مرتبات"></label>' +
      '</div><p class="st-note">نسبة المكسب بتتحسب بس للمنتجات اللي مالهاش سعر شرا. منتجات «متجري» بتاخد سعر الشرا اللي كاتبه في المنتج.</p>' +
      '<div style="display:flex;gap:8px;flex-wrap:wrap;margin:10px 0"><button class="btn sm" type="button" data-a="saveconf">💾 احفظ</button><button class="btn ghost sm" type="button" data-a="loadcosts">📦 سعر شرا كل منتج</button></div>';
    if (st.costs) {
      var list = st.costs.products || [];
      h += list.length ? '<div class="st-wrap"><table class="st-tbl"><thead><tr><th>المنتج</th><th>اتباع (6 شهور)</th><th>متوسط سعر البيع</th><th>سعر الشرا للقطعة</th></tr></thead><tbody>' + list.map(function (p, i) {
        return '<tr><td class="nm" title="' + e(p.name) + '">' + e(p.name) + '</td><td class="num">' + C.fmt(p.qty) + '</td><td class="num">' + mny(p.avg) + '</td><td class="st-cost">' +
          (p.shop && p.cost == null ? '<small style="color:var(--muted)">من «متجري»</small>' : '<input inputmode="decimal" data-cost="' + i + '" value="' + e(val(p.cost)) + '" placeholder="—" aria-label="سعر شرا ' + e(p.name) + '">') + "</td></tr>";
      }).join("") + "</tbody></table></div><p class=\"st-note\">بيتحفظ لوحده أول ما تخرج من الخانة.</p>" : '<p class="sub">لسه مفيش منتجات اتباعت آخر 6 شهور.</p>';
    }
    return h + "</div>";
  }

  function products(d, plus) {
    var tabs = [["qty", "الأكتر بيعًا"], ["sales", "الأكتر فلوس"]];
    var list = st.prodTab === "sales" ? d.topSales : d.topQty;
    var body = list.length ? '<div class="st-wrap"><table class="st-tbl"><thead><tr><th>#</th><th>المنتج</th><th>اتباع</th><th>المبيعات</th><th>رجع</th></tr></thead><tbody>' + list.map(function (p, i) {
      return "<tr><td>" + ar(i + 1) + '</td><td class="nm" title="' + e(p.name) + '">' + e(p.name) + (p.guess ? ' <small style="color:var(--muted)" title="محسوب بالتقريب من نص الأوردر">≈</small>' : "") + '</td><td class="num">' + C.fmt(p.qty) + ' قطعة</td><td class="num">' + mny(p.sales) + '</td><td class="num">' + (p.back ? '<span style="color:var(--err)">' + C.fmt(p.back) + "</span>" : "—") + "</td></tr>";
    }).join("") + "</tbody></table></div>" : '<p class="sub">مفيش منتجات اتباعت في الفترة دي.</p>';
    return card("🏆 المنتجات", plural(d.prodCount, "منتج واحد", "منتجين", "منتجات", "منتج") + " اتباعوا في الفترة دي.", body, seg("prod", tabs, st.prodTab));
  }

  function customers(d) {
    var tabs = [["spend", "الأعلى شراءً"], ["orders", "الأكتر أوردرات"]];
    var list = st.custTab === "orders" ? d.topOrders : d.topSpend;
    var canOffer = C.hasF("broadcast") && C.hasF("crmgroups");
    var body = list.length ? '<div class="st-wrap"><table class="st-tbl"><thead><tr><th>الزبون</th><th>أوردرات</th><th>اشترى بـ</th><th>آخر أوردر</th><th></th></tr></thead><tbody>' + list.map(function (p) {
      var nm = p.name || localPhone(p.phone);
      return '<tr><td class="nm"><b>' + e(nm) + "</b>" + (p.isNew ? ' <small style="color:var(--ok)">جديد</small>' : "") + '<div class="st-note ltr" dir="ltr" style="margin:0">' + e(localPhone(p.phone)) + '</div></td><td class="num">' + C.fmt(p.orders) + (p.returned ? ' <small style="color:var(--err)">↩️' + C.fmt(p.returned) + "</small>" : "") + '</td><td class="num">' + mny(p.sales) + '</td><td class="num">' + day(p.last) + '</td><td><div class="st-acts">' +
        (C.hasF("crm") ? '<button type="button" data-file="' + e(p.phone) + '" aria-label="افتح ملف ' + e(nm) + '">👤 ملفه</button>' : "") +
        '<a href="https://wa.me/' + e(p.phone) + '" target="_blank" rel="noopener" aria-label="كلّم ' + e(nm) + ' على الواتساب">💬</a></div></td></tr>';
    }).join("") + "</tbody></table></div>" : '<p class="sub">مفيش زباين في الفترة دي.</p>';
    var sub = d.top10Share && list.length >= 3 ? "أحسن 10 زباين جابوا " + C.fmt(d.top10Share) + "% من مبيعاتك." : "";
    return card("⭐ أحسن زباينك", sub, body + (canOffer && list.length ? '<div style="margin-top:12px"><button class="btn sm" type="button" data-a="offer">📣 ابعت عرض لأحسن زباينك</button></div>' : ""), seg("cust", tabs, st.custTab));
  }

  function cities(d) {
    var list = d.cities || [];
    var body = list.length ? hbars(list.slice(0, 10), function (x) { return x.orders; }, function (x) { return x.name; }, function (x) { var f = x.delivered + x.returned; return ordN(x.orders) + (f >= 3 ? " · رجع " + pct(x.returned, f) : ""); },
      function (x) { var f = x.delivered + x.returned; return f >= 3 && x.returned / f >= 0.25 ? "var(--err)" : "var(--brand)"; }) : '<p class="sub">الأوردرات مفيهاش مدينة.</p>';
    return card("📍 الأوردرات من أنهي مدينة", "الأحمر = مدينة المرتجع فيها كتير.", body + (d.noCity ? '<p class="st-note">' + plural(d.noCity, "أوردر واحد", "أوردرين", "أوردرات", "أوردر") + " من غير مدينة.</p>" : ""));
  }

  function when(d) {
    var hrs = d.hours || [], mx = Math.max.apply(null, hrs.concat([1]));
    var heat = d.timed ? '<div class="st-heat" role="img" aria-label="الأوردرات حسب الساعة">' + hrs.map(function (v, i) { return '<span style="height:' + Math.max(3, v / mx * 100).toFixed(0) + '%" title="الساعة ' + ar(i) + ": " + ordN(v) + '"></span>'; }).join("") + '</div><div class="st-heat-x">' + hrs.map(function (v, i) { return "<span>" + (i % 3 === 0 ? ar(i) : "") + "</span>"; }).join("") + "</div>" : '<p class="sub">الأوردرات مفيهاش ساعة.</p>';
    var wd = d.weekdays || [];
    return card("⏰ أحسن وقت للبيع", "الساعة (بتوقيت مصر) واليوم اللي بييجي فيهم أوردرات أكتر، عشان تعرف تنزّل البوست أو تبعت العرض إمتى.", heat +
      '<div style="margin-top:16px">' + hbars(wd, function (x) { return x.orders; }, function (x) { return x.name; }, function (x) { return ordN(x.orders); }) + "</div>");
  }

  function slow(d) {
    var tabs = [["stopped", "كانت بتتباع ووقفت"], ["slowest", "الأقل بيعًا"], ["returned", "الأكتر مرتجع"]];
    if (d.idle) tabs.splice(1, 0, ["idle", "في المخزن ومحدش اشتراها"]);
    var t = st.slowTab, list, cols, row;
    if (t === "idle" && d.idle) { list = d.idle; cols = ["المنتج", "في المخزن", "اتشاف", "اتحط في السلة"]; row = function (p) { return [e(p.name), p.track ? C.fmt(p.stock) : "مفتوح", C.fmt(p.views) + " مرة", C.fmt(p.carts)]; }; }
    else if (t === "returned") { list = d.returnedProds || []; cols = ["المنتج", "خرج", "رجع", "النسبة"]; row = function (p) { return [e(p.name), C.fmt(p.out), C.fmt(p.back), '<b style="color:' + (p.backPct >= 25 ? "var(--err)" : "inherit") + '">' + C.fmt(p.backPct) + "%</b>"]; }; }
    else if (t === "slowest") { list = d.slowest || []; cols = ["المنتج", "اتباع", "المبيعات"]; row = function (p) { return [e(p.name), C.fmt(p.qty) + " قطعة", mny(p.sales)]; }; }
    else { t = "stopped"; list = d.stopped || []; cols = ["المنتج", "اتباع في الـ 90 يوم اللي قبل"]; row = function (p) { return [e(p.name), C.fmt(p.qty) + " قطعة"]; }; }
    var empty = { stopped: "مفيش منتج كان بيتباع ووقف. 👌", slowest: "مفيش منتجات اتباعت.", returned: "مفيش منتج بيترجع كتير. 👌", idle: "كل منتجاتك اللي في المخزن اتباع منها." }[t];
    var body = list.length ? '<div class="st-wrap"><table class="st-tbl"><thead><tr>' + cols.map(function (c) { return "<th>" + c + "</th>"; }).join("") + "</tr></thead><tbody>" + list.map(function (p) { return "<tr>" + row(p).map(function (c, i) { return '<td class="' + (i ? "num" : "nm") + '">' + c + "</td>"; }).join("") + "</tr>"; }).join("") + "</tbody></table></div>" : '<p class="sub">' + empty + "</p>";
    return card("🐢 المنتجات اللي محتاجة نظرة", "", '<div style="margin-bottom:10px">' + seg("slow", tabs, t) + "</div>" + body);
  }

  // ---------------- actions ----------------
  async function saveConf() {
    var b = { ship: $v("stShip"), ret: $v("stRet"), margin: $v("stMargin"), monthly: $v("stMonthly") };
    try { await C.api("api/stats.ashx?action=conf", { method: "POST", json: b }); C.toast("اتحفظ ✓"); await load(); }
    catch (x) { C.toast(x.message); }
  }
  function $v(id) { var x = document.getElementById(id); return x ? x.value.trim() : ""; }
  async function loadCosts() {
    try { st.costs = await C.api("api/stats.ashx?a=costs"); draw(); } catch (x) { C.toast(x.message); }
  }
  async function saveCost(input) {
    var p = st.costs && st.costs.products[+input.dataset.cost]; if (!p) return;
    var v = input.value.trim(); if (val(p.cost) === v) return;
    try { await C.api("api/stats.ashx?action=cost", { method: "POST", json: { name: p.name, cost: v } }); p.cost = v === "" ? null : v; C.toast("اتحفظ سعر شرا «" + p.name + "» ✓"); st.dirty = true; }
    catch (x) { C.toast(x.message); input.focus(); }
  }

  function wire() {
    root.addEventListener("click", function (ev) {
      var t = ev.target.closest("button,a"); if (!t || !root.contains(t)) return;
      if (t.dataset.p) { st.p = t.dataset.p; if (st.p === "x") { if (!st.from && st.d) { st.from = st.d.from; st.to = st.d.to; } draw(); return; } load(); return; }
      if (t.dataset.src !== undefined && t.classList.contains("st-chip") && !t.dataset.p) { st.src = t.dataset.src; load(); return; }
      if (t.dataset.seg) { var x = t.dataset.seg.split(":"); st[x[0] === "prod" ? "prodTab" : x[0] === "cust" ? "custTab" : "slowTab"] = x[1]; draw(); return; }
      if (t.dataset.file) { C.file(t.dataset.file); return; }
      var a = t.dataset.a;
      if (a === "again") load();
      else if (a === "costs") { st.showCosts = !st.showCosts; if (st.dirty) { st.dirty = false; load(); } else draw(); }
      else if (a === "saveconf") saveConf();
      else if (a === "loadcosts") loadCosts();
      else if (a === "report") C.report();
      else if (a === "offer") C.offer("c-vip", "أهلًا {الاسم} ⭐\nإنت من أحسن زباينّا، فحبينا العرض ده يوصلك قبل أي حد:\n[اكتب العرض هنا]");
      else if (t.id === "stGo") {
        var f = $v("stFrom"), to = $v("stTo");
        if (!f || !to) { C.toast("اختار من وإلى."); return; }
        st.from = f; st.to = to; load();
      }
    });
    var rz = 0, lastW = 0;
    addEventListener("resize", function () { clearTimeout(rz); rz = setTimeout(function () { if (root.offsetParent && st.d && Math.abs(root.clientWidth - lastW) > 40) { lastW = root.clientWidth; draw(); } }, 200); });
    root.addEventListener("change", function (ev) { var i = ev.target; if (i.dataset && i.dataset.cost !== undefined) saveCost(i); });
  }

  window.SbStats = {
    open: function (el, ctx) {
      C = ctx; style();
      if (root !== el) { root = el; wire(); }
      if (!st.d || Date.now() - (st.at || 0) > 120000) { st.at = Date.now(); load(); } else draw();
    }
  };
})();
