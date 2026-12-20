/* «📊 تحليلات متجري» (Stats.cs, api/stats.ashx) as a dashboard: the store's numbers, drawn in more than one place.
   dashboard.html loads this file the first time one of them opens: SbStats.open(el, ctx, opts)
     - the menu's «📊 تحليلات متجري» page: every source («متجري», Shopify, EasyOrders, Excel, by hand), with the source chips
     - the Shopify / EasyOrders pages' «📊 التحليلات» tab: opts.src = "shopify" | "eo" | "wc", that source only (opts.fixed)
   ctx:  { api, fmt, esc, toast, hasF, me, file(phone), offer(aud, text), report() }
   opts: { src, fixed, head (the page's own title + video), linked(), goLink() }
   Each element keeps its own state (period, grouping, data), so the three can be open side by side.
   Layout: one row of filters on top; «صحة متجرك» (the sales and orders over time, the period's sales as the hero number with two
   comparisons, the month's goal, the numbers' tiles); «بالتفصيل» (the products' share and their sales over time, the orders' state,
   products, customers) and the plan's full parts (statsplus: profit, tips, cities, hours, slow products, a chosen period, Excel).
   Charts are plain SVG in the theme's colours; one axis each (sales and orders are two panels on one time line, never two scales on
   one chart); every chart has a hover / focus tooltip and its numbers in a table. Product names come from the store: they go into
   the tooltip with textContent and into the page through esc(). Numbers from the server come in 0-9 and are shown in the page's digits. */
(function () {
  "use strict";
  var C, css = false;
  var PRESETS = [["30d", "آخر ٣٠ يوم"], ["month", "الشهر ده"], ["last", "الشهر اللي فات"], ["3m", "آخر ٣ شهور"], ["6m", "آخر ٦ شهور"], ["12m", "آخر سنة"]];
  var SRC = { shop: "«متجري»", shopify: "Shopify", eo: "EasyOrders", wc: "WooCommerce", zid: "Zid", salla: "سلة", excel: "من ملف", hand: "بإيدك" };
  var UNITS = [["day", "يوم"], ["week", "أسبوع"], ["month", "شهر"]];
  var STATUS = { open: ["⏳", "لسه", "#d99a1c"], shipped: ["🚚", "اتشحن", "#5b6bd6"], delivered: ["✅", "اتسلّم", "var(--ok)"], returned: ["↩️", "رجع", "var(--err)"], cancelled: ["❌", "اتلغى", "#9a8f85"] };
  var MONTHS = ["يناير", "فبراير", "مارس", "إبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"];
  var PCOL = ["var(--sx-p1)", "var(--sx-p2)", "var(--sx-p3)", "var(--sx-p4)"], REST = "var(--sx-p0)";

  function ar(t) { return String(t == null ? "" : t).replace(/[0-9]/g, function (d) { return "٠١٢٣٤٥٦٧٨٩"[d]; }); }
  function e(t) { return C.esc(t); }
  function n(v) { return C.fmt(Math.round(v || 0)); }
  function cur(I) { return I.d && I.d.cur || "ج.م"; }
  function mny(I, v) { return n(v) + " " + e(cur(I)); }
  function pct(a, b) { return b > 0 ? C.fmt(Math.round(a / b * 1000) / 10) + "%" : "—"; }
  function day(iso) { var p = String(iso || "").split("-"); return p.length < 3 ? "" : ar(+p[2]) + " " + MONTHS[+p[1] - 1]; }
  function mon(ym, short) { var p = String(ym || "").split("-"); var m = MONTHS[+p[1] - 1] || ""; return short ? m : m + " " + ar(p[0]); }
  function localPhone(p) { p = String(p || ""); return p.length === 12 && p.indexOf("20") === 0 ? "0" + p.slice(2) : "+" + p; }
  function plural(v, one, two, few, many) { v = Math.round(v); return v === 1 ? one : v === 2 ? two : C.fmt(v) + " " + (v <= 10 ? few : (many || few)); }
  function ordN(v) { return v === 0 ? "مفيش أوردرات" : plural(v, "أوردر واحد", "أوردرين", "أوردرات", "أوردر"); }
  function pcsN(v) { return v === 0 ? "ولا قطعة" : plural(v, "قطعة واحدة", "قطعتين", "قطع", "قطعة"); }
  // in full under 10,000; «ألف» / «مليون» above, with the page's own decimal mark
  function short(v) { v = Math.round(v); var a = Math.abs(v); return a >= 1e6 ? C.fmt(Math.round(v / 1e5) / 10) + " مليون" : a >= 1e4 ? C.fmt(Math.round(v / 100) / 10) + " ألف" : C.fmt(v); }
  function srcName(I) { return I.src ? SRC[I.src] : ""; }

  // ▲ 12% / ▼ 8%: good is green; for what's better lower (returns), pass bad=true
  function chg(v, bad) {
    if (v == null) return '<span class="st-chg">—</span>';
    if (Math.abs(v) < 0.5) return '<span class="st-chg">زي ما هو</span>';
    var up = v > 0, good = bad ? !up : up;
    return '<span class="st-chg ' + (good ? "up" : "down") + '">' + (up ? "▲" : "▼") + " " + C.fmt(Math.abs(Math.round(v))) + "%</span>";
  }

  function style() {
    if (css) return; css = true;
    var s = document.createElement("style");
    s.textContent = [
      // the charts' colours (validated for colour-blind reading on the card's colour, light and dark): sales violet, orders the brand's
      // orange, the products blue · aqua · yellow · pink and the rest gray
      ".sbst{position:relative;--sx-v:#6a4ce2;--sx-vs:color-mix(in srgb,#6a4ce2 16%,var(--card));--sx-o:#e8774a;--sx-p1:#257de0;--sx-p2:#00b894;--sx-p3:#f2a600;--sx-p4:#ee7fac;--sx-p0:#bdb3a9;--sx-axis:color-mix(in srgb,var(--muted) 45%,var(--line))}",
      ":root[data-theme=dark] .sbst{--sx-v:#9887ef;--sx-vs:color-mix(in srgb,#9887ef 22%,var(--card));--sx-p1:#338ced;--sx-p2:#00a888;--sx-p3:#d28e05;--sx-p4:#e24d8b;--sx-p0:#6d6157}",
      // the top card: the title and what it is, the filters beside them (under them on a phone), the period, «صحة متجرك»
      ".sbst .sx-head.card{display:flex;flex-direction:column;gap:12px;margin:0 0 18px;padding:18px 20px}",
      ".sx-hrow{display:flex;align-items:flex-start;justify-content:space-between;gap:12px 20px;flex-wrap:wrap}",
      ".sx-ttl{flex:1 1 320px;min-width:0}.sx-ttl h2{margin:0;font-size:1.2rem;line-height:1.4}.sx-ttl p{margin:4px 0 0;color:var(--muted);font-size:.9rem;line-height:1.7;max-width:72ch}",
      ".sx-ctl{display:flex;gap:8px;flex-wrap:wrap;align-items:center}.sx-srcs{display:flex;gap:6px;flex-wrap:wrap}",
      ".sx-head .sx-range{margin:0;padding-top:10px;border-top:1px dashed var(--line)}",
      ".sx-health{display:flex;gap:10px;align-items:flex-start;padding:12px 14px;border-radius:12px;background:color-mix(in srgb,var(--ok) 7%,var(--card));border:1px solid color-mix(in srgb,var(--ok) 22%,var(--line))}",
      ".sx-health .ic{font-size:1.1rem;line-height:1.6}.sx-health .t{display:block;font-size:.95rem}.sx-health p{margin:2px 0 0;color:var(--muted);font-size:.9rem;line-height:1.7}.sx-health p b{color:var(--ink)}",
      "@container sbst (max-width:620px){.sbst .sx-head.card{padding:14px}.sx-ctl{width:100%}}",
      ".sx-dd{position:relative}",
      ".sx-ddb{display:inline-flex;align-items:center;gap:7px;border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:10px;padding:8px 12px;cursor:pointer;font:inherit;font-size:.9rem;font-weight:600;box-shadow:var(--shadow)}",
      ".sx-ddb:hover{border-color:color-mix(in srgb,var(--brand) 45%,var(--line))}.sx-ddb .cv{font-size:.7rem;color:var(--muted)}",
      ".sx-ddb:focus-visible,.sx-menu button:focus-visible,.st-chip:focus-visible,.st-seg button:focus-visible{outline:2px solid var(--brand);outline-offset:2px}",
      ".sx-menu{position:absolute;top:calc(100% + 6px);inset-inline-start:0;z-index:30;min-width:220px;background:var(--card);border:1px solid var(--line);border-radius:12px;box-shadow:0 14px 34px rgba(40,25,10,.16);padding:6px}",
      ".sx-menu button{display:flex;align-items:center;gap:8px;width:100%;border:0;background:none;padding:9px 10px;border-radius:8px;font:inherit;font-size:.92rem;color:var(--ink);cursor:pointer;text-align:start}",
      ".sx-menu button:hover{background:var(--soft)}.sx-menu button .ck{width:16px;font-weight:800;color:var(--brand);flex:none;text-align:center}",
      ".sx-menu button[aria-checked=true]{font-weight:700}",
      ".sx-ft{border-top:1px solid var(--line);margin-top:6px;padding:8px 6px 4px;display:flex;flex-direction:column;gap:8px;font-size:.86rem;color:var(--muted)}",
      ".sx-ft .rw{display:flex;gap:6px;flex-wrap:wrap;align-items:center}.sx-ft input{padding:6px 8px;border:1px solid var(--line);border-radius:8px;background:var(--card);color:var(--ink);font:inherit;font-size:.86rem}",
      ".st-chips{display:flex;gap:6px;flex-wrap:wrap}",
      ".st-chip{border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:999px;padding:7px 13px;cursor:pointer;font:inherit;font-size:.88rem}",
      ".st-chip.on{background:var(--brand);border-color:var(--brand);color:#fff;font-weight:600}",
      ".st-seg{display:inline-flex;background:var(--card);border:1px solid var(--line);border-radius:10px;padding:3px;gap:2px;box-shadow:var(--shadow)}",
      ".st-seg button{border:0;background:none;padding:5px 11px;border-radius:8px;cursor:pointer;color:var(--muted);font:inherit;font-size:.86rem}",
      ".st-seg button.on{background:color-mix(in srgb,var(--brand) 12%,var(--card));color:var(--ink);font-weight:700}",
      ".sx-range{color:var(--muted);font-size:.84rem;margin:0 0 16px}",
      // sections, like a dashboard: a title, one line that says what the numbers mean, then the cards
      ".sx-sec{margin:28px 0 4px;font-size:1.15rem;display:flex;align-items:center;gap:10px}.sx-sec:first-of-type{margin-top:8px}",
      ".sx-sec::after{content:'';flex:1;height:1px;background:linear-gradient(to left,var(--line),transparent)}",
      ".sx-say{margin:0 0 14px;color:var(--muted);font-size:.92rem;line-height:1.7}.sx-say b{color:var(--ink)}",
      ".sbst .card{margin:0}",
      ".st-card h3{margin:0 0 2px;font-size:1rem;display:flex;align-items:center;gap:8px;flex-wrap:wrap}.st-card h3 .sp{flex:1}",
      ".st-card .sub{color:var(--muted);font-size:.84rem;margin:0 0 10px}",
      // the hero number: exactly one on the page
      ".sx-hero{display:flex;flex-direction:column;gap:4px}.sbst .sx-hero{background:radial-gradient(130% 100% at 0% 0%,var(--sx-vs),transparent 60%),var(--card)}",
      ".sx-hero .lbl{color:var(--muted);font-size:.88rem;font-weight:600}",
      ".sx-hero .big{font-size:clamp(40px,1.6cqi + 30px,60px);font-weight:800;line-height:1.1;letter-spacing:-.5px;margin:6px 0 2px;overflow-wrap:anywhere}",
      ".sx-hero .big small{font-size:.38em;font-weight:600;color:var(--muted);margin-inline-start:6px;letter-spacing:0}",
      ".sx-hero .sx-per{color:var(--muted);font-size:.84rem;margin-bottom:8px}",
      ".sx-cmp{margin-top:auto;display:flex;flex-direction:column;gap:7px;font-size:.86rem;color:var(--muted);border-top:1px solid var(--line);padding-top:10px}",
      ".sx-cmp div{display:flex;gap:7px;align-items:center;flex-wrap:wrap}.sx-cmp b{color:var(--ink);font-weight:600}",
      // the month's goal: a meter (violet on a lighter violet), and where you'd be by today
      ".sx-goal .meter{position:relative;height:30px;border-radius:8px;background:var(--sx-vs);margin:26px 0 8px}",
      ".sx-goal .meter i{position:absolute;inset-block:0;inset-inline-start:0;border-radius:8px;background:var(--sx-v);transition:width .6s}",
      ".sx-goal .meter .now{position:absolute;top:-22px;transform:translateX(50%);font-size:.78rem;font-weight:700;white-space:nowrap;color:var(--ink)}",
      ".sx-goal .meter .pace{position:absolute;inset-block:-5px;width:2px;background:var(--ink);opacity:.55;border-radius:2px}",
      ".sx-goal .ends{display:flex;justify-content:space-between;font-size:.8rem;color:var(--muted)}",
      ".sx-goal .say{font-size:.88rem;line-height:1.65;margin:10px 0 0}",
      ".sx-goal form{display:flex;gap:8px;flex-wrap:wrap;align-items:center;margin-top:10px}.sx-goal form input{flex:1;min-width:120px;padding:8px 10px;border:1px solid var(--line);border-radius:10px;background:var(--card);color:var(--ink);font:inherit}",
      // the tiles
      ".st-kpis{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:12px;margin-bottom:16px}",
      ".st-k{background:var(--card);border:1px solid var(--line);border-radius:16px;padding:14px 16px;box-shadow:var(--shadow);min-width:0;display:flex;flex-direction:column}",
      ".st-k small{color:var(--muted);display:flex;align-items:center;gap:8px;font-size:.82rem;font-weight:600;min-width:0}",
      ".st-k small .ic{flex:none;width:28px;height:28px;border-radius:9px;display:grid;place-items:center;font-size:.92rem;background:color-mix(in srgb,var(--brand) 9%,var(--card))}",
      ".st-k b{display:block;font-size:clamp(1.25rem,.5rem + 1.05cqi,1.8rem);font-weight:800;line-height:1.2;margin:10px 0 6px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}",
      ".st-k i{margin-top:auto;font-style:normal;color:var(--muted);font-size:.78rem;display:flex;gap:6px;align-items:center;flex-wrap:wrap}",
      ".st-chg{font-size:.78rem;font-weight:700;border-radius:999px;padding:1px 7px;background:var(--soft);color:var(--muted);white-space:nowrap}",
      ".st-chg.up{color:var(--ok);background:color-mix(in srgb,var(--ok) 13%,transparent)}.st-chg.down{color:var(--err);background:color-mix(in srgb,var(--err) 12%,transparent)}",
      // charts
      ".st-svg{width:100%;height:auto;display:block;overflow:visible;direction:ltr}",
      ".st-svg text{fill:var(--muted);font-size:11px;font-family:inherit}.st-svg text.v{fill:var(--ink);font-weight:700;font-size:11.5px}.st-svg text.cap{fill:var(--muted);font-weight:600;font-size:11.5px}",
      ".st-svg .grid{stroke:var(--line);stroke-width:1}.st-svg .base{stroke:var(--sx-axis);stroke-width:1}",
      ".st-svg .sv{fill:var(--sx-v)}.st-svg .ln{fill:none;stroke:var(--sx-o);stroke-width:2;stroke-linejoin:round;stroke-linecap:round}",
      ".st-svg .dt{fill:var(--sx-o);stroke:var(--card);stroke-width:2}",
      ".st-svg .g{fill:var(--ok)}.st-svg .neg{fill:var(--err)}",
      ".st-svg .xh{stroke:var(--muted);stroke-width:1;opacity:0;pointer-events:none}.st-svg .xh.on{opacity:.6}",
      ".st-svg .hit{fill:transparent;cursor:default;outline:none}.st-svg .hit:focus-visible{fill:color-mix(in srgb,var(--brand) 10%,transparent)}",
      ".st-svg .mk{transition:opacity .15s}.st-svg g.col:hover .mk,.st-svg g.col:focus-within .mk{opacity:.82}",
      ".st-leg{display:flex;gap:14px;flex-wrap:wrap;font-size:.82rem;color:var(--muted);margin:2px 0 8px}.st-leg span{display:inline-flex;align-items:center;gap:6px}",
      ".st-leg i{width:11px;height:11px;border-radius:3px;display:inline-block;flex:none}.st-leg i.l{height:2px;width:16px;border-radius:2px}",
      // the tooltip: values first, the names after
      ".sx-tip{position:absolute;z-index:40;pointer-events:none;min-width:150px;max-width:260px;background:var(--card);border:1px solid var(--line);border-radius:10px;box-shadow:0 12px 30px rgba(30,20,10,.18);padding:8px 10px;font-size:.82rem;opacity:0;transition:opacity .12s}",
      ".sx-tip.on{opacity:1}.sx-tip .t{color:var(--muted);font-size:.78rem;margin-bottom:5px}",
      ".sx-tip .r{display:flex;align-items:center;gap:7px;line-height:1.7}.sx-tip .r i{width:12px;height:2px;border-radius:2px;flex:none}.sx-tip .r b{font-weight:800}.sx-tip .r span{color:var(--muted);overflow:hidden;text-overflow:ellipsis;white-space:nowrap}",
      // the products' share (a ring with the total inside) and its list
      ".sx-ring{display:flex;gap:16px;align-items:center;flex-wrap:wrap}.sx-ring svg{width:168px;height:168px;flex:none;margin-inline:auto}",
      ".sx-ring ul{list-style:none;margin:0;padding:0;display:flex;flex-direction:column;gap:8px;font-size:.88rem;flex:1;min-width:180px}",
      ".sx-ring li{display:grid;grid-template-columns:12px minmax(0,1fr) auto;gap:8px;align-items:center}.sx-ring li i{width:11px;height:11px;border-radius:3px}",
      ".sx-ring li span{white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.sx-ring li b{font-weight:700;white-space:nowrap}.sx-ring li small{color:var(--muted);font-weight:500;margin-inline-start:4px}",
      // the orders' state: one bar split into its parts
      ".sx-seg{display:flex;gap:2px;height:28px;border-radius:6px;overflow:hidden;margin:6px 0 12px;direction:rtl}",
      ".sx-seg span{display:flex;align-items:center;padding:0 7px;font-size:.76rem;font-weight:700;color:#fff;min-width:0;white-space:nowrap;overflow:hidden;cursor:default}",
      ".sx-seg span:first-child{border-radius:0 6px 6px 0}.sx-seg span:last-child{border-radius:6px 0 0 6px}",
      ".sx-sl{list-style:none;margin:0;padding:0;display:grid;grid-template-columns:repeat(auto-fill,minmax(150px,1fr));gap:8px 14px;font-size:.86rem}",
      ".sx-sl li{display:flex;gap:7px;align-items:center}.sx-sl li i{width:11px;height:11px;border-radius:3px;flex:none}.sx-sl li b{margin-inline-start:auto}.sx-sl li small{color:var(--muted);display:block;font-size:.76rem}",
      // lists, tables, the rest
      ".st-rows{display:flex;flex-direction:column;gap:8px}",
      ".st-row{display:grid;grid-template-columns:minmax(0,1.3fr) minmax(0,2fr) auto;gap:10px;align-items:center;font-size:.9rem}",
      ".st-row .nm{white-space:nowrap;overflow:hidden;text-overflow:ellipsis}",
      "@media (max-width:560px){.st-row{grid-template-columns:minmax(0,1fr) auto;row-gap:4px}.st-row .nm{grid-column:1/-1;white-space:normal}}",
      ".st-track{height:10px;background:var(--sx-vs);border-radius:99px;overflow:hidden;display:flex}.st-track span{display:block;height:100%;background:var(--sx-v);border-radius:99px}",
      ".st-row .v{color:var(--muted);font-size:.84rem;white-space:nowrap;text-align:left}",
      ".st-tbl{width:100%;border-collapse:collapse;font-size:.9rem}.st-tbl th{color:var(--muted);font-weight:600;text-align:start;font-size:.8rem;padding:6px 6px;border-bottom:1px solid var(--line)}",
      ".st-tbl td{padding:8px 6px;border-bottom:1px solid var(--line);vertical-align:middle}.st-tbl tr:last-child td{border-bottom:0}",
      ".st-tbl .num{white-space:nowrap;font-variant-numeric:tabular-nums}.st-tbl .nm{max-width:240px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}",
      ".st-wrap{overflow-x:auto;-webkit-overflow-scrolling:touch}",
      ".sx-tv{margin-top:8px}.sx-tv summary{cursor:pointer;color:var(--muted);font-size:.84rem;font-weight:600;list-style:none;display:inline-flex;gap:6px;align-items:center}.sx-tv summary::-webkit-details-marker{display:none}",
      ".sx-tv summary:hover{color:var(--ink)}.sx-tv[open] summary{margin-bottom:6px}",
      ".st-acts{display:flex;gap:6px;justify-content:flex-end}.st-acts a,.st-acts button{border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:9px;padding:4px 9px;cursor:pointer;text-decoration:none;font:inherit;font-size:.82rem;white-space:nowrap}",
      ".st-acts a:hover,.st-acts button:hover{border-color:var(--brand)}",
      // the tips: full rows (body() sets --tc, how many in a row, so no row is left half empty), the kind's colour on the side
      ".st-tips{display:flex;flex-wrap:wrap;gap:12px;margin-bottom:16px}",
      ".st-tip{--tk:var(--brand);flex:1 1 calc((100% - (var(--tc,1) - 1) * 12px) / var(--tc,1) - 1px);min-width:0;box-sizing:border-box;display:flex;gap:12px;align-items:flex-start;border-radius:16px;padding:14px 16px;border:1px solid var(--line);border-inline-start:4px solid var(--tk);background:var(--card);box-shadow:var(--shadow);font-size:.92rem;line-height:1.65}",
      ".st-tip .ic{flex:none;width:34px;height:34px;border-radius:11px;display:grid;place-items:center;font-size:1.1rem;line-height:1;background:color-mix(in srgb,var(--tk) 12%,var(--card))}",
      ".st-tip.good{--tk:var(--ok)}.st-tip.bad{--tk:var(--err)}",
      ".st-pl{display:grid;grid-template-columns:minmax(0,1fr);gap:16px;align-items:start}",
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
      ".st-heat span{display:block;background:var(--sx-v);border-radius:4px 4px 0 0;min-height:3px}",
      ".st-heat-x{display:grid;grid-template-columns:repeat(24,1fr);gap:3px;font-size:10px;color:var(--muted);text-align:center;margin-top:4px}",
      ".st-empty{text-align:center;padding:34px 16px;color:var(--muted);line-height:1.8}.st-empty b{display:block;color:var(--ink);font-size:1.1rem;margin-bottom:6px}",
      ".st-note{font-size:.82rem;color:var(--muted);margin-top:8px}",
      ".st-link{background:none;border:0;color:var(--brand);cursor:pointer;font:inherit;padding:0;text-decoration:underline}",
      ".st-sk{height:120px;border-radius:14px;background:linear-gradient(90deg,var(--soft),var(--line),var(--soft));background-size:200% 100%;animation:stsk 1.2s infinite}",
      "@keyframes stsk{to{background-position:-200% 0}}@media(prefers-reduced-motion:reduce){.st-sk{animation:none}.sx-goal .meter i{transition:none}}",
      // ---- the layout (2026-12-03): it follows the analytics' own width (@container), with the steps cw() and pack() use.
      // A phone: one under the other. From 700px: two across. From 980px a 3-column dashboard, every row's cards ending on one line
      ".sbst{container:sbst/inline-size}",
      ".sx-top,.sx-mix,.sx-money,.sx-pack,.sx-skel{display:grid;gap:16px;margin-bottom:16px;grid-template-columns:minmax(0,1fr)}",
      ".sx-top>*,.sx-mix>*,.sx-money>*,.sx-pack>*,.sx-col>*{min-width:0}",
      ".sx-top>.card,.sx-side>.card,.sx-mix>.card,.sx-money>.card,.sx-pack .card{display:flex;flex-direction:column}",
      ".sbst .st-card>.sx-tv:last-child{margin-top:auto;padding-top:8px}",
      ".sx-top{grid-template-areas:'hero' 'goal' 'chart' 'kpis' 'state'}.sx-top.ng{grid-template-areas:'hero' 'chart' 'kpis' 'state'}",
      ".sx-top>.sx-hero{grid-area:hero}.sx-top>.sx-side{grid-area:goal}.sx-top>.sx-trend{grid-area:chart}.sx-top>.st-kpis{grid-area:kpis;margin:0}.sx-top>.sx-state{grid-area:state}",
      ".sx-side{display:flex;flex-direction:column}.sx-side>.card{flex:1 1 auto}.sx-state .sx-sl{grid-template-columns:repeat(auto-fill,minmax(128px,1fr));margin-bottom:auto}.sx-state .sx-seg{margin-top:auto}",
      ".sx-mix>.card:first-child .sx-ring{flex:1;align-content:center;justify-content:center;gap:24px}.sx-mix>.card:first-child .sx-ring ul{flex:0 1 320px}",
      ".sx-money.open{align-items:start}",
      ".sx-pack{grid-template-columns:repeat(var(--pc,1),minmax(0,1fr));align-items:start}.sx-pack.on{align-items:stretch}",
      ".sx-col{display:flex;flex-direction:column;gap:16px}.sx-col>.card:last-child{flex:1 1 auto}",
      "@container sbst (min-width:700px){.sx-top{grid-template-columns:repeat(2,minmax(0,1fr));grid-template-areas:'hero goal' 'chart chart' 'kpis kpis' 'state state'}.sx-top.ng{grid-template-areas:'hero state' 'chart chart' 'kpis kpis'}.st-kpis{grid-template-columns:repeat(4,minmax(0,1fr))}.sx-mix{grid-template-columns:minmax(0,1fr) minmax(0,1.4fr)}.st-pl{grid-template-columns:minmax(0,1fr) minmax(0,1.1fr)}}",
      "@container sbst (min-width:980px){.sx-top{grid-template-columns:repeat(3,minmax(0,1fr));grid-template-rows:auto auto 1fr;grid-template-areas:'hero kpis kpis' 'chart chart goal' 'chart chart state'}.sx-top.ng{grid-template-rows:auto 1fr;grid-template-areas:'hero kpis kpis' 'chart chart state'}.sx-top>.st-kpis{grid-auto-rows:1fr}.sx-mix,.sx-skel{grid-template-columns:minmax(0,1fr) minmax(0,2fr)}.sx-money{grid-template-columns:repeat(2,minmax(0,1fr))}}",
      "@container sbst (min-width:980px) and (max-width:1279px){.sx-money .st-pl{grid-template-columns:minmax(0,1fr)}}",
      "@container sbst (min-width:1800px){.sx-money{grid-template-columns:minmax(0,1fr) minmax(0,2fr)}}"
    ].join("\n");
    document.head.appendChild(s);
  }

  // ---------------- the charts ----------------
  // drawn at the card's own width, so their words stay readable on a phone
  // (part = the card's share of the analytics' width, as the @container rules lay it out; 16px between cards, 38 of padding and border)
  function rw(I) { return I.root && I.root.clientWidth ? I.root.clientWidth : 700; }
  function cw(I, part) { return Math.max(290, Math.round((rw(I) + 16) * (part || 1) - 16 - 38)); }
  function nice(max) { if (max <= 0) return 1; var p = Math.pow(10, Math.floor(Math.log10(max))), f = max / p; return (f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10) * p; }
  // an axis: round steps (1 · 2 · 2.5 · 5 × 10ⁿ, whole ones for counts) from lo (0 unless something is below it) to hi
  function axis(min, max, count, whole) {
    min = Math.min(0, min); max = Math.max(max, whole ? 1 : 0); if (max - min <= 0) max = min + 1;
    var raw = (max - min) / count, p = Math.pow(10, Math.floor(Math.log10(raw))), f = raw / p;
    var step = (f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10) * p;
    if (whole && step < 1) step = 1; if (whole && step % 1) step = Math.ceil(step);
    var lo = Math.floor(min / step) * step, hi = Math.ceil(max / step) * step, t = [];
    for (var v = lo; v <= hi + step / 2; v += step) t.push(Math.round(v * 100) / 100);
    return { lo: lo, hi: hi, ticks: t };
  }
  function grid(L, R, W, y, v) { return '<line class="' + (v ? "grid" : "base") + '" x1="' + L + '" x2="' + (W - R) + '" y1="' + y.toFixed(1) + '" y2="' + y.toFixed(1) + '"/><text x="' + (L - 6) + '" y="' + (y + 4).toFixed(1) + '" text-anchor="end">' + short(v) + "</text>"; }
  // a column: 4px round at its top, square on the baseline
  function col(x, y, w, base, cls, style) {
    var h = base - y; if (h <= 0.5) return "";
    var r = Math.min(4, h, w / 2);
    return '<path class="mk ' + cls + '"' + (style ? ' style="' + style + '"' : "") + ' d="M' + x.toFixed(1) + " " + base.toFixed(1) + "V" + (y + r).toFixed(1) + "Q" + x.toFixed(1) + " " + y.toFixed(1) + " " + (x + r).toFixed(1) + " " + y.toFixed(1) +
      "H" + (x + w - r).toFixed(1) + "Q" + (x + w).toFixed(1) + " " + y.toFixed(1) + " " + (x + w).toFixed(1) + " " + (y + r).toFixed(1) + "V" + base.toFixed(1) + 'Z"/>';
  }
  function xLabel(I, iso) { var u = I.d.unit; return u === "month" ? mon(iso.slice(0, 7), true) : day(iso); }
  function xLong(I, iso) { var u = I.d.unit; return u === "month" ? mon(iso.slice(0, 7)) : u === "week" ? "الأسبوع اللي بيبدأ " + day(iso) : day(iso); }
  function tip(I, t) { I.tips.push(t); return I.tips.length - 1; }

  // the sales (columns) and the orders (a line) on one time line: two panels, each its own axis
  function trendChart(I) {
    var d = I.d, rows = d.series, N = rows.length;
    var W = cw(I, rw(I) >= 980 ? 2 / 3 : 1), narrow = W < 520;
    var L = 52, R = 10, T = 24, H1 = narrow ? 150 : 185, GAP = 40, H2 = narrow ? 66 : 80, B = 24, H = T + H1 + GAP + H2 + B;
    var y2top = T + H1 + GAP, base1 = T + H1, base2 = y2top + H2;
    var aS = axis(0, Math.max.apply(null, rows.map(function (r) { return r[2]; }).concat([1])), 4), aO = axis(0, Math.max.apply(null, rows.map(function (r) { return r[1]; }).concat([1])), 2, true), maxS = aS.hi, maxO = aO.hi;
    var bw = (W - L - R) / Math.max(N, 1), cwid = Math.max(2, Math.min(24, bw * 0.62));
    var g = '<svg class="st-svg" viewBox="0 0 ' + W + " " + H + '" role="img" aria-label="المبيعات والأوردرات ' + e(unitWord(I)) + '">';
    // the panels' names, top right (the page reads from the right)
    g += '<text class="cap" x="' + (W - R) + '" y="' + (T - 10) + '" text-anchor="end">المبيعات (' + e(cur(I)) + ")</text>";
    g += '<text class="cap" x="' + (W - R) + '" y="' + (y2top - 10) + '" text-anchor="end">الأوردرات</text>';
    aS.ticks.forEach(function (v) { g += grid(L, R, W, base1 - H1 * v / maxS, v); });
    aO.ticks.forEach(function (v) { g += grid(L, R, W, base2 - H2 * v / maxO, v); });
    var every = Math.ceil(N / Math.max(3, Math.floor((W - L) / (I.d.unit === "month" ? 56 : 74))));
    var maxI = 0, maxOi = 0; rows.forEach(function (r, i) { if (r[2] > rows[maxI][2]) maxI = i; if (r[1] > rows[maxOi][1]) maxOi = i; });
    var pts = [];
    rows.forEach(function (r, i) {
      var cx = L + bw * i + bw / 2, ys = base1 - H1 * r[2] / maxS;
      g += col(cx - cwid / 2, ys, cwid, base1, "sv");
      pts.push([cx, base2 - H2 * r[1] / maxO]);
      if (i % every === 0) g += '<text x="' + cx.toFixed(1) + '" y="' + (H - 6) + '" text-anchor="middle">' + e(xLabel(I, r[0])) + "</text>";
    });
    // a value on the tallest column and the last one only
    [maxI, N - 1].filter(function (v, k, a) { return a.indexOf(v) === k && rows[v] && rows[v][2] > 0; }).forEach(function (i) {
      var cx = L + bw * i + bw / 2; g += '<text class="v" x="' + cx.toFixed(1) + '" y="' + (base1 - H1 * rows[i][2] / maxS - 6).toFixed(1) + '" text-anchor="middle">' + short(rows[i][2]) + "</text>";
    });
    if (pts.length) {
      g += '<path class="ln" d="M' + pts.map(function (p) { return p[0].toFixed(1) + " " + p[1].toFixed(1); }).join(" L") + '"/>';
      if (N <= 31) pts.forEach(function (p) { g += '<circle class="dt" cx="' + p[0].toFixed(1) + '" cy="' + p[1].toFixed(1) + '" r="4"/>'; });
      [maxOi, N - 1].filter(function (v, k, a) { return a.indexOf(v) === k && rows[v] && rows[v][1] > 0; }).forEach(function (i) {
        g += '<text class="v" x="' + pts[i][0].toFixed(1) + '" y="' + (pts[i][1] - 8).toFixed(1) + '" text-anchor="middle">' + C.fmt(rows[i][1]) + "</text>";
      });
    }
    // the crosshair and the hover / focus areas (a whole slot, both panels)
    g += '<line class="xh" x1="0" x2="0" y1="' + (T - 4) + '" y2="' + base2 + '"/>';
    rows.forEach(function (r, i) {
      var t = tip(I, { t: xLong(I, r[0]), r: [["var(--sx-v)", mny(I, r[2]), "المبيعات"], ["var(--ok)", mny(I, r[3]), "اتسلّم منها"], ["var(--sx-o)", C.fmt(r[1]), "أوردر"]] });
      g += '<rect class="hit" data-tip="' + t + '" data-cx="' + (L + bw * i + bw / 2).toFixed(1) + '" x="' + (L + bw * i).toFixed(1) + '" y="' + (T - 4) + '" width="' + bw.toFixed(1) + '" height="' + (base2 - T + 4) + '"' + (N <= 31 ? ' tabindex="0" role="img" aria-label="' + e(xLong(I, r[0]) + ": المبيعات " + n(r[2]) + "، " + ordN(r[1])) + '"' : "") + "/>";
    });
    return g + "</svg>";
  }

  // the products' sales over time, stacked (the 4 that brought the most money, then the rest in gray)
  function stackChart(I) {
    var d = I.d, m = d.mix, rows = m.series, N = rows.length, k = m.names.length, hasRest = m.sales[k] > 0;
    var W = cw(I, rw(I) >= 980 ? 2 / 3 : rw(I) >= 700 ? 1.4 / 2.4 : 1), narrow = W < 520, L = 52, R = 10, T = 22, B = 24, H = (narrow ? 200 : 240), base = H - B, h = base - T;
    var tot = rows.map(function (r) { var s = 0; for (var j = 1; j <= k + 1; j++) s += r[j]; return s; });
    var ax = axis(0, Math.max.apply(null, tot.concat([1])), 4), max = ax.hi, bw = (W - L - R) / Math.max(N, 1), cwid = Math.max(3, Math.min(24, bw * 0.62));
    var g = '<svg class="st-svg" viewBox="0 0 ' + W + " " + H + '" role="img" aria-label="مبيعات المنتجات ' + e(unitWord(I)) + '">';
    ax.ticks.forEach(function (v) { g += grid(L, R, W, base - h * v / max, v); });
    var every = Math.ceil(N / Math.max(3, Math.floor((W - L) / (d.unit === "month" ? 56 : 74)))), maxI = 0;
    tot.forEach(function (v, i) { if (v > tot[maxI]) maxI = i; });
    rows.forEach(function (r, i) {
      var cx = L + bw * i + bw / 2, x = cx - cwid / 2, yb = base, parts = [];
      for (var j = 0; j < k + (hasRest ? 1 : 0); j++) parts.push([r[j + 1], j < k ? PCOL[j] : REST, j < k ? m.names[j] : "الباقي"]);
      var drawn = parts.filter(function (p) { return p[0] > 0; });
      var t = tip(I, { t: xLong(I, r[0]) + " · " + mny(I, tot[i]), r: parts.slice().reverse().map(function (p) { return [p[1], mny(I, p[0]), p[2]]; }) });
      g += '<g class="col">';
      drawn.forEach(function (p, q) {
        var hh = h * p[0] / max, top = yb - hh, last = q === drawn.length - 1;
        var gapB = q > 0 ? 2 : 0;   // the 2px gap between two parts
        if (last) g += col(x, top, cwid, yb - gapB, "", "fill:" + p[1]);
        else if (yb - gapB - top > 0.5) g += '<rect class="mk" x="' + x.toFixed(1) + '" y="' + top.toFixed(1) + '" width="' + cwid.toFixed(1) + '" height="' + (yb - gapB - top).toFixed(1) + '" style="fill:' + p[1] + '"/>';
        yb = top;
      });
      g += '<rect class="hit" data-tip="' + t + '" x="' + (L + bw * i).toFixed(1) + '" y="' + T + '" width="' + bw.toFixed(1) + '" height="' + h + '"' + (N <= 31 ? ' tabindex="0" role="img" aria-label="' + e(xLong(I, r[0]) + ": " + n(tot[i]) + " " + cur(I)) + '"' : "") + "/></g>";
      if ((N <= 12 || i === maxI || i === N - 1) && tot[i] > 0) g += '<text class="v" x="' + cx.toFixed(1) + '" y="' + (base - h * tot[i] / max - 6).toFixed(1) + '" text-anchor="middle">' + short(tot[i]) + "</text>";
      if (i % every === 0) g += '<text x="' + cx.toFixed(1) + '" y="' + (H - 6) + '" text-anchor="middle">' + e(xLabel(I, r[0])) + "</text>";
    });
    return g + "</svg>";
  }

  // the products' share of the pieces sold: a ring with the total inside, 2px between its parts
  function ring(I) {
    var m = I.d.mix, k = m.names.length, parts = [];
    for (var j = 0; j <= k; j++) if (m.qty[j] > 0) parts.push({ v: m.qty[j], s: m.sales[j], c: j < k ? PCOL[j] : REST, n: j < k ? m.names[j] : "الباقي" });
    var tot = parts.reduce(function (a, p) { return a + p.v; }, 0), r = 58, sw = 22, c = 2 * Math.PI * r, off = 0, gap = parts.length > 1 ? 2 : 0;
    var g = '<svg viewBox="0 0 160 160" role="img" aria-label="القطع اللي اتباعت حسب المنتج">';
    parts.forEach(function (p) {
      var len = c * p.v / tot, t = tip(I, { t: p.n, r: [[p.c, pcsN(p.v), "من " + pcsN(tot) + " (" + pct(p.v, tot) + ")"], [null, mny(I, p.s), "مبيعات"]] });
      g += '<circle class="mk" data-tip="' + t + '" tabindex="0" role="img" aria-label="' + e(p.n + ": " + pcsN(p.v) + "، " + pct(p.v, tot)) + '" cx="80" cy="80" r="' + r + '" fill="none" style="stroke:' + p.c + ';outline:none" stroke-width="' + sw + '" stroke-dasharray="' + Math.max(0.5, len - gap).toFixed(2) + " " + (c - Math.max(0.5, len - gap)).toFixed(2) + '" stroke-dashoffset="' + (-off).toFixed(2) + '" transform="rotate(-90 80 80)"/>';
      off += len;
    });
    g += '<text x="80" y="78" text-anchor="middle" style="fill:var(--ink);font-size:26px;font-weight:800">' + C.fmt(tot) + '</text><text x="80" y="98" text-anchor="middle" style="fill:var(--muted);font-size:12px">قطعة</text></svg>';
    var list = "<ul>" + parts.map(function (p) { return '<li><i style="background:' + p.c + '"></i><span title="' + e(p.n) + '">' + e(p.n) + "</span><b>" + pct(p.v, tot) + "<small>" + C.fmt(p.v) + "</small></b></li>"; }).join("") + "</ul>";
    return '<div class="sx-ring">' + g + list + "</div>";
  }

  // the orders' state: one bar, its share on each part where it fits
  function stateBar(I) {
    var d = I.d, parts = d.statuses.filter(function (x) { return x.n > 0; }), tot = parts.reduce(function (a, x) { return a + x.n; }, 0);
    if (!tot) return '<p class="sub">مفيش أوردرات في الفترة دي.</p>';
    var bar = '<div class="sx-seg" role="img" aria-label="' + e(parts.map(function (x) { return STATUS[x.k][1] + " " + x.n; }).join("، ")) + '">' + parts.map(function (x) {
      var s = STATUS[x.k], w = x.n / tot * 100, t = tip(I, { t: s[0] + " " + s[1], r: [[s[2], ordN(x.n), pct(x.n, tot)], [null, mny(I, x.egp), "قيمتهم"]] });
      return '<span data-tip="' + t + '" tabindex="0" style="flex:' + x.n + " 1 0;background:" + s[2] + '">' + (w >= 9 ? pct(x.n, tot) : "") + "</span>";
    }).join("") + "</div>";
    return bar + '<ul class="sx-sl">' + parts.map(function (x) { var s = STATUS[x.k]; return '<li><i style="background:' + s[2] + '"></i><span>' + s[0] + " " + s[1] + "<small>" + mny(I, x.egp) + "</small></span><b>" + C.fmt(x.n) + "</b></li>"; }).join("") + "</ul>";
  }

  // the 12 months: sales (violet) and profit (green / red beside them) when known
  function monthsChart(I, ms, withProfit, part) {
    var W = cw(I, part), narrow = W < 560, H = narrow ? 210 : 240, L = 52, R = 10, T = 18, B = 24, w = W - L - R, h = H - T - B;
    var vals = []; ms.forEach(function (m) { vals.push(m.sales); if (withProfit && m.profit != null) vals.push(m.profit); });
    var ax = axis(Math.min.apply(null, vals.concat([0])), Math.max.apply(null, vals.concat([1])), 4), lo = ax.lo, span = ax.hi - ax.lo;
    var Y = function (v) { return T + h - h * (v - lo) / span; };
    var g = '<svg class="st-svg" viewBox="0 0 ' + W + " " + H + '" role="img" aria-label="المبيعات كل شهر">';
    ax.ticks.forEach(function (v) { g += grid(L, R, W, Y(v), v); });
    var bw = w / ms.length, y0 = Y(0);
    ms.forEach(function (m, i) {
      var cx = L + i * bw + bw / 2, one = Math.min(withProfit ? 14 : 24, (bw - 6) / (withProfit ? 2 : 1)), x = withProfit ? cx - one - 1 : cx - one / 2;
      var rowsT = [["var(--sx-v)", mny(I, m.sales), "المبيعات"]];
      g += '<g class="col">' + col(x, Y(m.sales), one, y0, "sv");
      if (withProfit && m.profit != null) {
        rowsT.push([m.profit < 0 ? "var(--err)" : "var(--ok)", mny(I, Math.abs(m.profit)) + (m.sure ? "" : " *"), m.profit < 0 ? "خسارة" : "مكسب"]);
        if (m.profit >= 0) g += col(x + one + 2, Y(m.profit), one, y0, "g");
        else g += '<rect class="mk neg" x="' + (x + one + 2).toFixed(1) + '" y="' + y0.toFixed(1) + '" width="' + one.toFixed(1) + '" height="' + Math.max(0, Y(m.profit) - y0).toFixed(1) + '"/>';
      }
      rowsT.push([null, ordN(m.orders), ""]);
      var t = tip(I, { t: mon(m.m), r: rowsT });
      g += '<rect class="hit" data-tip="' + t + '" tabindex="0" role="img" aria-label="' + e(mon(m.m) + ": " + n(m.sales)) + '" x="' + (L + i * bw).toFixed(1) + '" y="' + T + '" width="' + bw.toFixed(1) + '" height="' + h + '"/></g>';
      g += '<text x="' + cx.toFixed(1) + '" y="' + (H - 6) + '" text-anchor="middle">' + e(narrow ? ar(+m.m.slice(5)) : mon(m.m, true)) + "</text>";
    });
    return g + "</svg>";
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
  function tableView(head, rows) {
    return '<details class="sx-tv"><summary>📋 الأرقام في جدول</summary><div class="st-wrap"><table class="st-tbl"><thead><tr>' + head.map(function (h) { return "<th>" + h + "</th>"; }).join("") + "</tr></thead><tbody>" +
      rows.map(function (r) { return "<tr>" + r.map(function (c, i) { return '<td class="' + (i ? "num" : "nm") + '">' + c + "</td>"; }).join("") + "</tr>"; }).join("") + "</tbody></table></div></details>";
  }
  function unitWord(I) { return { day: "كل يوم", week: "كل أسبوع", month: "كل شهر" }[I.d.unit] || ""; }

  // ---------------- loading ----------------
  function query(I) {
    var q = "p=" + encodeURIComponent(I.p) + (I.src ? "&src=" + I.src : "") + (I.g ? "&g=" + I.g : "");
    if (I.p === "x") q += "&from=" + I.from + "&to=" + I.to;
    return q;
  }
  async function load(I) {
    I.busy = true; draw(I);
    try { I.d = await C.api("api/stats.ashx?" + query(I)); I.err = ""; I.at = Date.now(); if (I.d.unit) I.g = I.g && I.d.units && I.d.units.indexOf(I.g) >= 0 ? I.g : ""; }
    catch (x) { I.err = x.message; }
    I.busy = false; draw(I);
  }

  // ---------------- the page ----------------
  function draw(I) {
    var plus = C.hasF("statsplus"), d = I.d, h = "";
    h += top(I, plus);
    I.tips = [];
    if (I.err) h += '<div class="card st-empty"><b>مقدرناش نجيب الأرقام</b>' + e(I.err) + '<div style="margin-top:12px"><button class="btn sm" type="button" data-a="again">جرّب تاني</button></div></div>';
    else if (!d) h += '<div class="sx-skel"><div class="st-sk" style="height:230px"></div><div class="st-kpis" style="margin:0">' + "<div class=st-sk style='height:96px'></div>".repeat(8) + "</div></div>";
    else h += body(I, d, plus);
    I.root.innerHTML = h + '<div class="sx-tip" role="tooltip" aria-hidden="true"></div>';
    I.root.style.opacity = I.busy && d ? ".6" : "";
    if (d && !I.err) pack(I);
    if (I.showCosts && I.costs) costsPg(I);
    var sn = I.root.querySelector(".st-spg");
    if (sn) C.pg(sn, { page: I.slowPage, pages: Math.ceil(I.slowN / 10), total: I.slowN, per: 10 }, Math.min(10, I.slowN - (I.slowPage - 1) * 10), I.slowPage, function () { return false; }, function (k) {
      I.slowPage = k; draw(I);
      var w = I.root.querySelector(".st-slow"); if (w && w.getBoundingClientRect().top < 60) w.scrollIntoView({ block: "start" });
    }, "منتج");
  }

  // the top card (the user, 2026-12-03, of the Shopify / EasyOrders tab: «محتاج يبقى منظم أكتر وشكله أفضل ويبقى جوا كارد»): what the
  // numbers are, the filters beside it, the period they cover, and «صحة متجرك» in a line of its own under them. The cards come after it.
  function top(I, plus) {
    var d = I.d, live = d && !I.err && d.everOrders, f = bar(I, plus);
    var title = I.fixed ? "📊 تحليلات " + e(srcName(I)) : "📊 تحليلات متجري";
    var sub = I.fixed ? "أرقام متجرك على " + e(srcName(I)) + " بس: مبيعاتك وأوردراتك كل يوم أو أسبوع أو شهر، أكتر منتجات بتجيب فلوس، أحسن زباينك، وهدفك للشهر."
      : plus ? "متجرك كسبان ولا خسران، بيبيع إيه، ومين أحسن زباينك، وأحسن وقت تبيع فيه." : "متجرك بيبيع كام وإيه، والأوردرات جاية منين، ومين أحسن زباينك.";
    var vid = I.head ? '<a class="btn ghost sm vid-btn" href="reels.html#stats" target="_blank" rel="noopener" title="تحليلات متجري خطوة بخطوة" style="text-decoration:none"><span aria-hidden="true">🎬</span> فيديو الشرح</a>' : "";
    return '<section class="card sx-head"><div class="sx-hrow"><div class="sx-ttl"><h2>' + title + "</h2><p>" + sub + '</p></div><div class="sx-ctl">' + f.ctl + vid + "</div></div>" +
      (f.srcs ? '<div class="sx-srcs">' + f.srcs + "</div>" : "") + (f.range ? '<p class="sx-range">' + f.range + "</p>" : "") +
      (live ? '<div class="sx-health"><span class="ic" aria-hidden="true">💚</span><div><b class="t">صحة متجرك' + (I.src ? " على " + e(srcName(I)) : "") + "</b><p>" + say(I, d) + "</p></div></div>" : "") + "</section>";
  }

  // the filters: the period (a menu of presets, a chosen period at its foot), by day / week / month, the sources (the whole store's page)
  // { ctl: the period + by day / week / month + Excel, srcs: the source chips, range: what period it is }
  function bar(I, plus) {
    var d = I.d, label = I.p === "x" && I.from ? day(I.from) + " ← " + day(I.to) : (PRESETS.filter(function (p) { return p[0] === I.p; })[0] || PRESETS[0])[1];
    var menu = '<div class="sx-dd"><button type="button" class="sx-ddb" data-a="pmenu" aria-haspopup="menu" aria-expanded="' + !!I.menu + '"><span aria-hidden="true">📅</span><span>' + e(label) + '</span><span class="cv" aria-hidden="true">▼</span></button>' +
      '<div class="sx-menu" role="menu"' + (I.menu ? "" : " hidden") + ">" + PRESETS.map(function (p) { var on = I.p === p[0]; return '<button type="button" role="menuitemradio" aria-checked="' + on + '" data-p="' + p[0] + '"><span class="ck" aria-hidden="true">' + (on ? "✓" : "") + "</span>" + p[1] + "</button>"; }).join("") +
      (plus ? '<div class="sx-ft"><span>📅 فترة تختارها</span><div class="rw"><input type="date" id="' + I.id + 'From" aria-label="من" value="' + e(I.from || (d && d.from) || "") + '"><input type="date" id="' + I.id + 'To" aria-label="لحد" value="' + e(I.to || (d && d.to) || "") + '"><button class="btn sm" type="button" data-a="range">اعرض</button></div></div>' : "") + "</div></div>";
    var units = d && d.units && d.units.length > 1 ? '<div class="st-seg" role="group" aria-label="الرسم بالـ">' + UNITS.filter(function (u) { return d.units.indexOf(u[0]) >= 0; }).map(function (u) { var on = d.unit === u[0]; return '<button type="button" class="' + (on ? "on" : "") + '" aria-pressed="' + on + '" data-g="' + u[0] + '">بالـ' + u[1] + "</button>"; }).join("") + "</div>" : "";
    var srcs = !I.fixed && d && d.sources && d.sources.length > 1 ? '<div class="st-chips" role="group" aria-label="مصدر الأوردرات"><button type="button" class="st-chip' + (!I.src ? " on" : "") + '" data-src="">كل المصادر</button>' + d.sources.map(function (k) { return '<button type="button" class="st-chip' + (I.src === k ? " on" : "") + '" data-src="' + k + '">' + SRC[k] + "</button>"; }).join("") + "</div>" : "";
    var xls = plus && d && d.everOrders ? '<a class="btn ghost sm" href="api/stats.ashx?export=1&' + query(I) + '" style="text-decoration:none">📥 نزّل Excel</a>' : "";
    return { ctl: menu + units + xls, srcs: srcs,
      range: d ? "من " + day(d.from) + " لـ " + day(d.to) + (d.fair ? " · مقارنة بـ " + day(d.prevFrom) + " لـ " + day(d.prevTo) : "") + (d.otherCur ? " · " + plural(d.otherCur, "أوردر واحد", "أوردرين", "أوردرات", "أوردر") + " بعملة تانية مش محسوبين" : "") : "" };
  }

  function body(I, d, plus) {
    var k = d.kpi, ch = d.change, h = "", w = rw(I);
    if (!d.everOrders) return empty(I);
    // ---- «صحة متجرك» (its line is in the top card) ----
    var trendRows = d.series.map(function (r) { return [e(xLong(I, r[0])), C.fmt(r[1]), mny(I, r[2]), mny(I, r[3])]; });
    // one grid: the hero number with the 8 tiles beside it, the chart under them with the month's goal and the orders' state beside it.
    // A phone has them one under the other in the page's order (the hero first, the goal, the chart, the tiles, the state)
    var fin = k.delivered + k.returned, gl = goal(I, d);
    h += '<div class="sx-top' + (gl ? "" : " ng") + '">' + hero(I, d) + (gl ? '<div class="sx-side">' + gl + "</div>" : "") +
      card("📈 المبيعات والأوردرات " + unitWord(I), "", '<div class="st-leg"><span><i style="background:var(--sx-v)"></i>المبيعات</span><span><i class="l" style="background:var(--sx-o)"></i>الأوردرات</span></div>' + trendChart(I) +
      tableView([d.unit === "month" ? "الشهر" : d.unit === "week" ? "الأسبوع" : "اليوم", "أوردرات", "المبيعات", "اتسلّم"], trendRows), "", "sx-trend") +
      '<div class="st-kpis">' +
      kpi("🧾 الأوردرات", C.fmt(k.orders), chg(ch.orders) + "<span>" + C.fmt(k.open) + " لسه شغالة</span>") +
      kpi("🧺 متوسط الأوردر", mny(I, k.aov), chg(ch.aov)) +
      kpi("✅ اللي اتسلّم فعلًا", mny(I, k.got), chg(ch.got) + "<span>" + ordN(k.delivered) + "</span>") +
      kpi("🚚 نسبة التسليم", fin ? pct(k.delivered, fin) : "—", "<span>من اللي خرج للشحن</span>") +
      kpi("↩️ المرتجع", C.fmt(k.returned), "<span>" + (fin ? pct(k.returned, fin) + " من اللي خرج" : "—") + "</span>") +
      kpi("❌ الملغي", C.fmt(k.cancelled), "<span>" + pct(k.cancelled, k.orders) + " من الأوردرات</span>") +
      kpi("👥 الزباين", C.fmt(k.customers), chg(ch.customers) + "<span>" + C.fmt(k.new) + " جداد · " + C.fmt(k.back) + " رجعوا</span>") +
      kpi("🔁 اشتروا تاني", k.customers ? pct(k.back, k.customers) : "—", "<span>من زباين الفترة اشتروا قبل كده</span>") +
      "</div>" + card("📋 حالة الأوردرات", "", stateBar(I), "", "sx-state") + "</div>";
    // the tips: what to do about these numbers, in full rows (as many in a row as fit at ~360px, then evened out: 7 = 4 + 3, never 6 + 1)
    var tn = plus && d.tips ? d.tips.length : 0;
    if (tn) {
      var per = Math.max(1, Math.min(tn, Math.floor((w + 12) / 372))), tc = Math.ceil(tn / Math.ceil(tn / per));
      h += '<h3 class="sx-sec">💡 نصايح من أرقامك</h3><div class="st-tips" style="--tc:' + tc + '">' + d.tips.map(function (t) { return '<div class="st-tip ' + e(t.kind) + '"><span class="ic" aria-hidden="true">' + e(t.icon) + "</span><span>" + e(ar(t.text)) + "</span></div>"; }).join("") + "</div>";
    }
    // the last 12 months: beside «كسبان ولا خسران؟» when there is one, otherwise with the cards under «بالتفصيل»
    var money = plus && d.money, withProfit = plus && d.months.some(function (x) { return x.profit != null; });
    var mPart = money ? (w >= 1800 ? 2 / 3 : w >= 980 ? 1 / 2 : 1) : (w >= 1800 ? 1 / 3 : w >= 980 ? 1 / 2 : 1);
    var months = card("🗓️ آخر 12 شهر", withProfit ? "المبيعات والمكسب كل شهر" + (d.months.some(function (x) { return x.profit != null && !x.sure; }) ? ' <span class="st-est">تقريبي</span>' : "") : "المبيعات كل شهر، عشان تشوف شهرك ده جنب اللي قبله",
      '<div class="st-leg"><span><i style="background:var(--sx-v)"></i>المبيعات</span>' + (withProfit ? '<span><i style="background:var(--ok)"></i>المكسب</span><span><i style="background:var(--err)"></i>الخسارة</span>' : "") + "</div>" + monthsChart(I, d.months, withProfit, mPart) + monthsTable(I, d.months, withProfit), "", "sx-months");
    if (money) h += '<div class="sx-money' + (I.showCosts ? " open" : "") + '">' + profit(I, d) + months + "</div>";
    // ---- «بالتفصيل» ----
    var m = d.mix, tq = m && m.qty.reduce(function (a, v) { return a + v; }, 0);
    h += '<h3 class="sx-sec">🔍 بالتفصيل</h3><p class="sx-say">' + sayMix(I, d) + "</p>";
    if (m && tq > 0) {
      var k2 = m.names.length, mixHead = [d.unit === "month" ? "الشهر" : d.unit === "week" ? "الأسبوع" : "اليوم"].concat(m.names.map(e)).concat(m.sales[k2] > 0 ? ["الباقي"] : []);
      var mixRows = m.series.map(function (r) { return [e(xLong(I, r[0]))].concat(r.slice(1, k2 + 1 + (m.sales[k2] > 0 ? 1 : 0)).map(function (v) { return mny(I, v); })); });
      var leg = '<div class="st-leg">' + m.names.map(function (nm, j) { return '<span><i style="background:' + PCOL[j] + '"></i>' + e(nm) + "</span>"; }).join("") + (m.sales[k2] > 0 ? '<span><i style="background:' + REST + '"></i>الباقي</span>' : "") + "</div>";
      h += '<div class="sx-mix">' + card("🧩 القطع اللي اتباعت حسب المنتج", "أكتر " + (k2 === 1 ? "منتج" : plural(k2, "منتج", "منتجين", "منتجات")) + " جابوا فلوس، والباقي مع بعض.", ring(I)) +
        card("📦 مبيعات المنتجات " + unitWord(I), m.guess ? 'فيها أوردرات من غير سعر لكل منتج، فاتقسّمت بالتقريب.' : "", leg + stackChart(I) + tableView(mixHead, mixRows)) + "</div>";
    }
    // the rest, in the page's order; on a big screen pack() spreads them on 2 or 3 columns that end on one line
    var many = !I.fixed && d.bySource.length > 1, pk = [["prod", products(I, d)], ["cust", customers(I, d)]];
    if (many) pk.push(["src", card("🧭 الأوردرات جاية منين", "", hbars(d.bySource, function (x) { return x.orders; }, function (x) { return x.name; }, function (x) { return ordN(x.orders) + " · " + mny(I, x.sales); }), d.hasShop && C.me && C.me.shop ? '<button type="button" class="st-link" data-a="report">زيارات «متجري» والبحث ←</button>' : "")]);
    if (plus) pk.push(["city", cities(I, d)], ["when", when(I, d)], ["slow", slow(I, d)]);
    else if (!many) pk.push(["top", card("🏆 أكتر منتج بيتباع", "", d.topQty.length ? hbars(d.topQty.slice(0, 6), function (x) { return x.qty; }, function (x) { return x.name; }, function (x) { return pcsN(x.qty); }) : '<p class="sub">مفيش منتجات اتباعت في الفترة دي.</p>')]);
    if (!money) pk.push(["months", months]);
    h += '<div class="sx-pack">' + pk.map(function (x) { return x[1].replace("<section ", '<section data-k="' + x[0] + '" '); }).join("") + "</div>";
    if (d.guessed) h += '<p class="st-note">ℹ️ ' + plural(d.guessed, "أوردر واحد", "أوردرين", "أوردرات", "أوردر") + " من غير تفاصيل منتجات (من ملف أو قديمة)، فقسّمنا مبلغهم على المنتجات المكتوبة فيهم بالتقريب.</p>";
    return h;
  }

  // «بالتفصيل»'s cards on a big screen: 2 columns from 980px, 3 from 1800px. Each card goes to a column (the page's order kept inside each one)
  // so the columns come out as even as they can, measured at the column's width; the last card of each column then grows to the same bottom line.
  // The same data at the same width keeps the same columns, so switching a card's tab doesn't move the cards around.
  function pack(I) {
    var box = I.root.querySelector(".sx-pack"); if (!box) return;
    var cards = [].slice.call(box.children), w = rw(I), n = Math.min(cards.length, w >= 1800 ? 3 : w >= 980 ? 2 : 1);
    if (n < 2) { box.style.removeProperty("--pc"); return; }
    box.style.setProperty("--pc", n);
    var sig = I.at + "|" + n + "|" + cards.map(function (c) { return c.getAttribute("data-k"); }).join(","), to = I.pack && I.pack.sig === sig ? I.pack.to : null;
    if (!to) {
      var hs = cards.map(function (c) { return c.offsetHeight; }), G = 16, best = null, a = [];
      (function walk(i, used) {
        if (i === cards.length) {
          if (used < n) return;
          var s = []; for (var j = 0; j < n; j++) s.push(-G);
          a.forEach(function (c, q) { s[c] += hs[q] + G; });
          var hi = Math.max.apply(null, s), sp = hi - Math.min.apply(null, s);
          if (!best || hi < best.hi - 1 || (hi <= best.hi + 1 && sp < best.sp)) best = { hi: hi, sp: sp, to: a.slice() };
          return;
        }
        // the first card opens the first column (the right one), a new column opens only after the ones before it
        for (var c = 0; c <= Math.min(used, n - 1); c++) { a[i] = c; walk(i + 1, Math.max(used, c + 1)); }
      })(0, 0);
      to = best.to; I.pack = { sig: sig, to: to };
    }
    var cols = []; for (var j = 0; j < n; j++) { var col = document.createElement("div"); col.className = "sx-col"; cols.push(col); }
    cards.forEach(function (c, q) { cols[to[q]].appendChild(c); });
    cols.forEach(function (c) { box.appendChild(c); });
    box.classList.add("on");
  }

  function empty(I) {
    if (I.src === "shopify" || I.src === "eo" || I.src === "wc" || I.src === "zid" || I.src === "salla") {
      var nm = srcName(I), linked = I.linked ? I.linked() : true;
      return '<div class="card st-empty"><b>لسه مفيش أوردرات من ' + nm + "</b>" + (linked ? "أول ما أوردر يوصل من متجرك على " + nm + " هتلاقي مبيعاتك وأحسن منتجاتك وزباينك هنا لوحدها." :
        "اربط متجرك الأول من «🔗 الربط»، وأول ما الأوردرات توصل هتلاقي أرقامها هنا.") + (linked ? "" : '<div style="margin-top:12px"><button class="btn sm" type="button" data-a="golink">🔗 روح للربط ←</button></div>') + "</div>";
    }
    if (I.src) return '<div class="card st-empty"><b>مفيش أوردرات من ' + e(SRC[I.src] || "") + '</b><button class="st-link" type="button" data-src="">شوف كل المصادر ←</button></div>';
    return '<div class="card st-empty"><b>لسه مفيش أوردرات نحسب منها</b>أول ما أوردرات متجرك تيجي من «متجري» أو متجرك المربوط هتظهر هنا لوحدها.<br>عندك أوردرات قديمة؟ ارفعها من «👥 زبايني» ← «ارفع أوردرات قديمة».</div>';
  }

  // one line that says what the numbers mean
  function say(I, d) {
    var c = d.change, s = c.sales, o = c.orders, P = function (v) { return C.fmt(Math.abs(Math.round(v))) + "%"; };
    if (!d.kpi.orders) return "مفيش أوردرات في الفترة دي" + (d.fair ? "، والفترة اللي قبلها كان فيها " + ordN(d.prev.orders) + "." : ".");
    if (!d.fair || s == null || o == null) return "دي أول فترة نقدر نحسبها لمتجرك" + (I.src ? " على " + e(srcName(I)) : "") + "، فمفيش فترة قبلها نقارن بيها: " + ordN(d.kpi.orders) + " بمبيعات <b>" + mny(I, d.kpi.sales) + "</b>.";
    if (Math.abs(s) < 3 && Math.abs(o) < 3) return "المبيعات والأوردرات <b>زي الفترة اللي قبلها تقريبًا</b>.";
    if (s >= 3 && o >= 3) return "متجرك <b>ماشي كويس</b>: المبيعات زادت " + P(s) + " والأوردرات زادت " + P(o) + " عن الفترة اللي قبلها.";
    if (s >= 3) return "المبيعات زادت " + P(s) + (o <= -3 ? " مع إن الأوردرات قلّت " + P(o) : "") + ": <b>الزبون بقى بيشتري بمبلغ أكبر</b> في الأوردر.";
    if (o >= 3) return "الأوردرات زادت " + P(o) + " بس المبيعات " + (s <= -3 ? "قلّت " + P(s) : "زي ما هي") + ": <b>الأوردر بقى أصغر</b>، جرّب عرض على قطعتين أو هدية فوق مبلغ معيّن.";
    return "المبيعات <b>قلّت " + P(s) + "</b> والأوردرات قلّت " + P(o) + " عن الفترة اللي قبلها" + (d.yoy && d.yoy.fair && d.yoy.change.sales != null && d.yoy.change.sales > 0 ? "، بس لسه أعلى من نفس الفترة السنة اللي فاتت بـ " + P(d.yoy.change.sales) : "") + ".";
  }
  function sayMix(I, d) {
    var m = d.mix; if (!m || !m.names.length) return "مفيش منتجات اتباعت في الفترة دي نقدر نقسّمها.";
    var all = m.sales.reduce(function (a, v) { return a + v; }, 0), top = m.sales[0], four = m.sales.slice(0, m.names.length).reduce(function (a, v) { return a + v; }, 0);
    return "«<b>" + e(m.names[0]) + "</b>» جاب " + pct(top, all) + " من مبيعات المنتجات" + (m.names.length > 1 && m.sales[m.names.length] > 0 ? "، وأكتر " + plural(m.names.length, "منتج", "منتجين", "منتجات") + " جابوا " + pct(four, all) : "") + ".";
  }

  function hero(I, d) {
    var k = d.kpi, y = d.yoy || {}, P = function (v) { return C.fmt(Math.abs(Math.round(v * 10) / 10)) + "%"; };
    var line = function (v, label, was) {
      if (v == null) return "<div><span class=\"st-chg\">—</span><span>" + label + "</span></div>";
      var up = v > 0;
      return '<div><span class="st-chg ' + (Math.abs(v) < 0.5 ? "" : up ? "up" : "down") + '">' + (Math.abs(v) < 0.5 ? "زي ما هو" : (up ? "▲ " : "▼ ") + P(v)) + "</span><span>" + label + ": <b>" + was + "</b></span></div>";
    };
    return '<section class="card st-card sx-hero"><span class="lbl">💰 مبيعات الفترة' + (I.src ? " على " + e(srcName(I)) : "") + '</span><div class="big">' + n(k.sales) + "<small>" + e(cur(I)) + '</small></div><span class="sx-per">من غير الملغي والمرتجع · ' + ordN(k.orders) + "</span>" +
      '<div class="sx-cmp">' + (d.fair ? line(d.change.sales, "عن الفترة اللي قبلها", mny(I, d.prev.sales)) : "<div><span class=\"st-chg\">—</span><span>مفيش فترة قبلها نقارن بيها</span></div>") +
      (y.fair ? line(y.change.sales, "عن نفس الفترة السنة اللي فاتت", mny(I, y.sales)) : "<div><span class=\"st-chg\">—</span><span>مكانش فيه أوردرات من سنة نقارن بيها</span></div>") + "</div></section>";
  }

  // the month's goal: how far, and where the month ends at this pace
  function goal(I, d) {
    var g = d.goal; if (!g) return "";
    var title = "🎯 هدف " + mon(g.month, true), edit = I.goalEdit || !g.goal;
    var sugg = g.lastMonth > 0 ? Math.max(1000, Math.round(g.lastMonth * 1.1 / 500) * 500) : "";
    var form = '<form data-a="goalform"><input id="' + I.id + 'Goal" inputmode="decimal" aria-label="هدف المبيعات للشهر" placeholder="' + (sugg ? "مثلًا " + C.fmt(sugg) : "مثلًا 50000") + '" value="' + (g.goal ? e(String(Math.round(g.goal))) : "") + '"><button class="btn sm" type="submit">💾 احفظ</button>' +
      (g.goal ? '<button class="btn ghost sm" type="button" data-a="goalcancel">إلغاء</button><button class="btn ghost sm" type="button" data-a="goaloff">شيل الهدف</button>' : "") + "</form>";
    if (edit) return card(title, g.goal ? "اكتب هدفك الجديد للمبيعات " + mon(g.month, true) + "." : "حط رقم عايز توصله في مبيعات " + mon(g.month, true) + "، وتابع وصلت لفين كل يوم." + (sugg ? " الشهر اللي فات بعت بـ " + mny(I, g.lastMonth) + "." : ""), form, "", "sx-goal");
    var share = Math.min(100, g.sales / g.goal * 100), paceAt = Math.min(100, g.day / g.days * 100), ok = g.pace >= g.goal, done = g.sales >= g.goal;
    var meter = '<div class="meter" role="img" aria-label="' + e("وصلت " + n(g.sales) + " من " + n(g.goal) + " " + cur(I)) + '"><i style="width:' + share.toFixed(1) + '%"></i><span class="pace" style="inset-inline-start:' + paceAt.toFixed(1) + '%" title="المفروض توصله النهارده"></span><span class="now" style="inset-inline-start:' + Math.max(8, Math.min(92, share)).toFixed(1) + '%">' + n(g.sales) + "</span></div>" +
      '<div class="ends"><span>٠</span><span>الهدف ' + mny(I, g.goal) + "</span></div>";
    var txt = done ? "🎉 <b>وصلت لهدفك</b> وفاضل " + plural(g.days - g.day, "يوم", "يومين", "أيام", "يوم") + " في الشهر." :
      (ok ? "✅ <b>ماشي كويس:</b>" : "⚠️ <b>محتاج تسرّع شوية:</b>") + " بنفس السرعة هتقفل الشهر على " + mny(I, g.pace) + " (" + pct(g.pace, g.goal) + " من الهدف). الخط الغامق = المفروض توصله النهارده.";
    return card(title, pct(g.sales, g.goal) + " من الهدف · يوم " + ar(g.day) + " من " + ar(g.days), meter + '<p class="say">' + txt + "</p>", '<button type="button" class="st-link" data-a="goaledit">✏️ غيّر</button>', "sx-goal");
  }

  function kpi(t, v, sub) { var p = /^(\S+)\s+([\s\S]+)$/.exec(t); return '<div class="st-k"><small>' + (p ? '<span class="ic" aria-hidden="true">' + p[1] + "</span><span>" + p[2] + "</span>" : t) + "</small><b>" + v + "</b><i>" + (sub || "") + "</i></div>"; }

  function monthsTable(I, ms, withProfit) {
    var list = ms.slice().reverse().filter(function (m) { return m.orders > 0; });
    if (!list.length) return "";
    return '<details class="sx-tv"><summary>📋 الأرقام شهر شهر</summary><div class="st-wrap"><table class="st-tbl"><thead><tr><th>الشهر</th><th>أوردرات</th><th>المبيعات</th><th>اتسلّم</th><th>رجع</th>' + (withProfit ? "<th>المكسب</th>" : "") + "</tr></thead><tbody>" +
      list.map(function (m) { return "<tr><td>" + mon(m.m) + '</td><td class="num">' + C.fmt(m.orders) + '</td><td class="num">' + mny(I, m.sales) + '</td><td class="num">' + mny(I, m.got) + '</td><td class="num">' + C.fmt(m.returned) + "</td>" + (withProfit ? '<td class="num" style="color:' + (m.profit < 0 ? "var(--err)" : "var(--ok)") + '">' + (m.profit < 0 ? "−" : "") + mny(I, Math.abs(m.profit)) + (m.sure ? "" : " *") + "</td>" : "") + "</tr>"; }).join("") +
      "</tbody></table></div>" + (withProfit ? '<p class="st-note">* تقريبي: ناقص سعر شرا أو تكلفة شحن.</p>' : "") + "</details>";
  }

  function profit(I, d) {
    var m = d.money, cf = m.conf || {};
    var vt = { win: ["🎉 متجرك كسبان", "صافي مكسبك"], loss: ["⚠️ متجرك خسران", "الخسارة"], even: ["متجرك على الحركرك", "لا مكسب ولا خسارة"], none: ["لسه مفيش أوردرات اتسلّمت", "أول ما أوردر يتسلّم هنحسب مكسبك"] }[m.verdict];
    var prevLine = m.prevProfit != null && m.verdict !== "none" ? '<div style="margin-top:6px">' + chg(m.prevProfit !== 0 ? (m.profit - m.prevProfit) / Math.abs(m.prevProfit) * 100 : null) + ' <small>الفترة اللي قبلها: ' + (m.prevProfit < 0 ? "خسارة " : "") + mny(I, Math.abs(m.prevProfit)) + "</small></div>" : "";
    var left = '<div class="st-verdict ' + m.verdict + '"><small>' + vt[0] + (m.sure ? "" : ' · <span class="st-est">تقريبي</span>') + '</small><b>' + (m.verdict === "none" ? "—" : (m.profit < 0 ? "−" : "") + mny(I, Math.abs(m.profit))) + "</b><small>" + vt[1] + (m.revenue > 0 && m.verdict !== "none" ? " · " + C.fmt(m.pct) + "% من اللي اتسلّم" : "") + "</small>" + prevLine + "</div>" +
      (m.openOrders ? '<p class="st-note">⏳ لسه ' + ordN(m.openOrders) + " شغالة بقيمة " + mny(I, m.expected) + "، هتتحسب أول ما تتسلّم.</p>" : "") +
      (I.src ? '<p class="st-note">ℹ️ اشتراكك والمصاريف الثابتة محسوبين كاملين هنا، مش متقسّمين على المصادر.</p>' : "");
    var li = function (t, v, minus, note) { return '<li class="' + (minus ? "minus" : "") + '"><span>' + t + (note ? ' <small style="color:var(--muted)">' + note + "</small>" : "") + '</span><span class="m">' + (minus && v ? "− " : "") + mny(I, v) + "</span></li>"; };
    var calc = '<ul class="st-calc">' + li("✅ اللي اتسلّم للزباين", m.revenue) +
      li("📦 سعر شرا المنتجات", m.cogs, true, m.unknown > 0 ? "(ناقص " + mny(I, m.unknown) + " مبيعات مالهاش سعر شرا)" : m.marginUsed ? "(من نسبة مكسبك)" : "") +
      li("🚚 الشحن", m.ship, true, cf.ship == null ? "(مش مكتوب)" : "") +
      li("↩️ المرتجع", m.returns, true, m.returnGuess ? "(حسبناه زي الشحن)" : "") +
      (m.sellybot ? li("🤖 اشتراكك في Sellybot", m.sellybot, true) : "") +
      (m.fixed ? li("🏠 مصاريف ثابتة", m.fixed, true, "(إعلانات وإيجار ومرتبات)") : "") +
      '<li class="tot"><span>' + (m.profit < 0 ? "الخسارة" : "صافي المكسب") + '</span><span class="m" style="color:' + (m.profit < 0 ? "var(--err)" : "var(--ok)") + '">' + (m.profit < 0 ? "−" : "") + mny(I, Math.abs(m.profit)) + "</span></li></ul>" +
      (m.missing && m.missing.length ? '<div class="st-miss">✍️ ناقصنا: ' + e(ar(m.missing.join("، "))) + '. <button type="button" class="st-link" data-a="costs">اكتبها هنا</button> والرقم يبقى أدق.</div>' : "");
    var form = I.showCosts ? costsForm(I, cf) : "";
    return card("💵 كسبان ولا خسران؟", "المكسب من الأوردرات اللي اتسلّمت بس، بعد تمن المنتجات والشحن والمرتجع ومصاريفك.", '<div class="st-pl"><div>' + left + "</div><div>" + calc + "</div></div>" + form,
      '<button type="button" class="btn ghost sm" data-a="costs" aria-expanded="' + !!I.showCosts + '">⚙️ حساب المكسب</button>');
  }

  function val(v) { return v == null ? "" : String(v); }
  function costsForm(I, cf) {
    var h = '<div style="border-top:1px solid var(--line);margin-top:14px;padding-top:12px"><b>⚙️ اكتب تكاليفك، والمكسب يتحسب صح</b><p class="sub" style="margin-top:4px">سيب الخانة فاضية لو مش عارفها. الأرقام دي بتفضل عندك ومحدش بيشوفها، ونفسها في كل صفحات التحليلات.</p>' +
      '<div class="st-form">' +
      '<label>🚚 الشحن بيكلّفك كام على الأوردر؟ (' + e(cur(I)) + ')<input data-cf="ship" inputmode="decimal" value="' + e(val(cf.ship)) + '" placeholder="مثلًا 60"></label>' +
      '<label>↩️ الأوردر اللي بيرجع بيكلّفك كام؟<input data-cf="ret" inputmode="decimal" value="' + e(val(cf.ret)) + '" placeholder="لو فاضي: زي الشحن"></label>' +
      '<label>📦 نسبة مكسبك في المنتج (%)<input data-cf="margin" inputmode="decimal" value="' + e(val(cf.margin)) + '" placeholder="مثلًا 30"></label>' +
      '<label>🏠 مصاريف ثابتة في الشهر<input data-cf="monthly" inputmode="decimal" value="' + e(val(cf.monthly)) + '" placeholder="إعلانات، إيجار، مرتبات"></label>' +
      '</div><p class="st-note">نسبة المكسب بتتحسب بس للمنتجات اللي مالهاش سعر شرا. منتجات «متجري» بتاخد سعر الشرا اللي كاتبه في المنتج.</p>' +
      '<div style="display:flex;gap:8px;flex-wrap:wrap;margin:10px 0"><button class="btn sm" type="button" data-a="saveconf">💾 احفظ</button><button class="btn ghost sm" type="button" data-a="loadcosts">📦 سعر شرا كل منتج</button></div>';
    if (I.costs) {
      var list = I.costs.products || [];
      h += list.length ? '<div class="st-wrap st-costs"><table class="st-tbl"><thead><tr><th>المنتج</th><th>اتباع (6 شهور)</th><th>متوسط سعر البيع</th><th>سعر الشرا للقطعة</th></tr></thead><tbody>' + costRows(I) +
        '</tbody></table></div><nav class="cr-pager sp-pager st-cpg" aria-label="صفحات المنتجات" hidden></nav><p class="st-note">بيتحفظ لوحده أول ما تخرج من الخانة.</p>' : '<p class="sub">لسه مفيش منتجات اتباعت آخر 6 شهور.</p>';
    }
    return h + "</div>";
  }
  // «📦 سعر شرا كل منتج», 10 a page (the user, 2026-12-13): data-cost stays the product's place in the whole list
  function costRows(I) {
    var list = I.costs.products || [], per = C.pg ? 10 : Math.max(1, list.length), pages = Math.max(1, Math.ceil(list.length / per));
    I.costPage = Math.max(1, Math.min(I.costPage || 1, pages));
    var from = (I.costPage - 1) * per;
    return list.slice(from, from + per).map(function (p, k) {
      var i = from + k;
      return '<tr><td class="nm" title="' + e(p.name) + '">' + e(p.name) + '</td><td class="num">' + C.fmt(p.qty) + '</td><td class="num">' + mny(I, p.avg) + '</td><td class="st-cost">' +
        (p.shop && p.cost == null ? '<small style="color:var(--muted)">من «متجري»</small>' : '<input inputmode="decimal" data-cost="' + i + '" value="' + e(val(p.cost)) + '" placeholder="—" aria-label="سعر شرا ' + e(p.name) + '">') + "</td></tr>";
    }).join("");
  }
  function costsPg(I) {
    var nav = I.root.querySelector(".st-cpg"), n = (I.costs.products || []).length; if (!nav || !C.pg) return;
    if (n <= 10) { nav.hidden = true; return; }
    C.pg(nav, { page: I.costPage, pages: Math.ceil(n / 10), total: n, per: 10 }, Math.min(10, n - (I.costPage - 1) * 10), I.costPage, function () { return false; }, function (k) {
      I.costPage = k;
      var tb = I.root.querySelector(".st-costs tbody"); if (tb) tb.innerHTML = costRows(I);
      costsPg(I);
      var w = I.root.querySelector(".st-costs"); if (w && w.getBoundingClientRect().top < 60) w.scrollIntoView({ block: "start" });
    }, "منتج");
  }

  function products(I, d) {
    var tabs = [["qty", "الأكتر بيعًا"], ["sales", "الأكتر فلوس"]];
    var list = I.prodTab === "sales" ? d.topSales : d.topQty;
    var body = list.length ? '<div class="st-wrap"><table class="st-tbl"><thead><tr><th>#</th><th>المنتج</th><th>اتباع</th><th>المبيعات</th><th>رجع</th></tr></thead><tbody>' + list.map(function (p, i) {
      return "<tr><td>" + ar(i + 1) + '</td><td class="nm" title="' + e(p.name) + '">' + e(p.name) + (p.guess ? ' <small style="color:var(--muted)" title="محسوب بالتقريب من نص الأوردر">≈</small>' : "") + '</td><td class="num">' + C.fmt(p.qty) + ' قطعة</td><td class="num">' + mny(I, p.sales) + '</td><td class="num">' + (p.back ? '<span style="color:var(--err)">' + C.fmt(p.back) + "</span>" : "—") + "</td></tr>";
    }).join("") + "</tbody></table></div>" : '<p class="sub">مفيش منتجات اتباعت في الفترة دي.</p>';
    return card("🏆 المنتجات", plural(d.prodCount, "منتج واحد", "منتجين", "منتجات", "منتج") + " اتباعوا في الفترة دي.", body, seg("prod", tabs, I.prodTab));
  }

  function customers(I, d) {
    var tabs = [["spend", "الأعلى شراءً"], ["orders", "الأكتر أوردرات"]];
    var list = I.custTab === "orders" ? d.topOrders : d.topSpend;
    var canOffer = C.hasF("broadcast") && C.hasF("crmgroups");
    var body = list.length ? '<div class="st-wrap"><table class="st-tbl"><thead><tr><th>الزبون</th><th>أوردرات</th><th>اشترى بـ</th><th>آخر أوردر</th><th></th></tr></thead><tbody>' + list.map(function (p) {
      var nm = p.name || localPhone(p.phone);
      return '<tr><td class="nm"><b>' + e(nm) + "</b>" + (p.isNew ? ' <small style="color:var(--ok)">جديد</small>' : "") + '<div class="st-note ltr" dir="ltr" style="margin:0">' + e(localPhone(p.phone)) + '</div></td><td class="num">' + C.fmt(p.orders) + (p.returned ? ' <small style="color:var(--err)">↩️' + C.fmt(p.returned) + "</small>" : "") + '</td><td class="num">' + mny(I, p.sales) + '</td><td class="num">' + day(p.last) + '</td><td><div class="st-acts">' +
        (C.hasF("crm") ? '<button type="button" data-file="' + e(p.phone) + '" aria-label="افتح ملف ' + e(nm) + '">👤 ملفه</button>' : "") +
        '<a href="https://wa.me/' + e(p.phone) + '" target="_blank" rel="noopener" aria-label="كلّم ' + e(nm) + ' على الواتساب">💬</a></div></td></tr>';
    }).join("") + "</tbody></table></div>" : '<p class="sub">مفيش زباين في الفترة دي.</p>';
    var sub = d.top10Share && list.length >= 3 ? "أحسن 10 زباين جابوا " + C.fmt(d.top10Share) + "% من مبيعاتك." : "";
    return card("⭐ أحسن زباينك", sub, body + (canOffer && list.length ? '<div style="margin-top:12px"><button class="btn sm" type="button" data-a="offer">📣 ابعت عرض لأحسن زباينك</button></div>' : ""), seg("cust", tabs, I.custTab));
  }

  function cities(I, d) {
    var list = d.cities || [];
    var body = list.length ? hbars(list.slice(0, 10), function (x) { return x.orders; }, function (x) { return x.name; }, function (x) { var f = x.delivered + x.returned; return ordN(x.orders) + (f >= 3 ? " · رجع " + pct(x.returned, f) : ""); },
      function (x) { var f = x.delivered + x.returned; return f >= 3 && x.returned / f >= 0.25 ? "var(--err)" : "var(--sx-v)"; }) : '<p class="sub">الأوردرات مفيهاش مدينة.</p>';
    return card("📍 الأوردرات من أنهي مدينة", "الأحمر = مدينة المرتجع فيها كتير.", body + (d.noCity ? '<p class="st-note">' + plural(d.noCity, "أوردر واحد", "أوردرين", "أوردرات", "أوردر") + " من غير مدينة.</p>" : ""));
  }

  function when(I, d) {
    var hrs = d.hours || [], mx = Math.max.apply(null, hrs.concat([1]));
    var heat = d.timed ? '<div class="st-heat" role="img" aria-label="الأوردرات حسب الساعة">' + hrs.map(function (v, i) { return '<span style="height:' + Math.max(3, v / mx * 100).toFixed(0) + '%" title="الساعة ' + ar(i) + ": " + ordN(v) + '"></span>'; }).join("") + '</div><div class="st-heat-x">' + hrs.map(function (v, i) { return "<span>" + (i % 3 === 0 ? ar(i) : "") + "</span>"; }).join("") + "</div>" : '<p class="sub">الأوردرات مفيهاش ساعة.</p>';
    var wd = d.weekdays || [];
    return card("⏰ أحسن وقت للبيع", "الساعة (بتوقيت مصر) واليوم اللي بييجي فيهم أوردرات أكتر، عشان تعرف تنزّل البوست أو تبعت العرض إمتى.", heat +
      '<div style="margin-top:16px">' + hbars(wd, function (x) { return x.orders; }, function (x) { return x.name; }, function (x) { return ordN(x.orders); }) + "</div>");
  }

  function slow(I, d) {
    var tabs = [["stopped", "كانت بتتباع ووقفت"], ["slowest", "الأقل بيعًا"], ["returned", "الأكتر مرتجع"]];
    if (d.idle && !I.fixed) tabs.splice(1, 0, ["idle", "في المخزن ومحدش اشتراها"]);
    var t = I.slowTab, list, cols, row;
    if (t === "idle" && d.idle && !I.fixed) { list = d.idle; cols = ["المنتج", "في المخزن", "اتشاف", "اتحط في السلة"]; row = function (p) { return [e(p.name), p.track ? C.fmt(p.stock) : "مفتوح", C.fmt(p.views) + " مرة", C.fmt(p.carts)]; }; }
    else if (t === "returned") { list = d.returnedProds || []; cols = ["المنتج", "خرج", "رجع", "النسبة"]; row = function (p) { return [e(p.name), C.fmt(p.out), C.fmt(p.back), '<b style="color:' + (p.backPct >= 25 ? "var(--err)" : "inherit") + '">' + C.fmt(p.backPct) + "%</b>"]; }; }
    else if (t === "slowest") { list = d.slowest || []; cols = ["المنتج", "اتباع", "المبيعات"]; row = function (p) { return [e(p.name), C.fmt(p.qty) + " قطعة", mny(I, p.sales)]; }; }
    else { t = "stopped"; list = d.stopped || []; cols = ["المنتج", "اتباع في الـ 90 يوم اللي قبل"]; row = function (p) { return [e(p.name), C.fmt(p.qty) + " قطعة"]; }; }
    var empty = { stopped: "مفيش منتج كان بيتباع ووقف. 👌", slowest: "مفيش منتجات اتباعت.", returned: "مفيش منتج بيترجع كتير. 👌", idle: "كل منتجاتك اللي في المخزن اتباع منها." }[t];
    // more than 10 (the idle ones can be 15): 10 a page
    var per = C.pg ? 10 : Math.max(1, list.length); I.slowN = list.length; I.slowPage = Math.max(1, Math.min(I.slowPage || 1, Math.ceil(list.length / per) || 1));
    var shown = list.slice((I.slowPage - 1) * per, I.slowPage * per);
    var body = list.length ? '<div class="st-wrap st-slow"><table class="st-tbl"><thead><tr>' + cols.map(function (c) { return "<th>" + c + "</th>"; }).join("") + "</tr></thead><tbody>" + shown.map(function (p) { return "<tr>" + row(p).map(function (c, i) { return '<td class="' + (i ? "num" : "nm") + '">' + c + "</td>"; }).join("") + "</tr>"; }).join("") + "</tbody></table></div>" + (list.length > per ? '<nav class="cr-pager sp-pager st-spg" aria-label="صفحات المنتجات" hidden></nav>' : "") : '<p class="sub">' + empty + "</p>";
    return card("🐢 المنتجات اللي محتاجة نظرة", "", '<div style="margin-bottom:10px">' + seg("slow", tabs, t) + "</div>" + body);
  }

  // ---------------- the tooltip ----------------
  function showTip(I, el, x, y) {
    var t = I.tips && I.tips[+el.getAttribute("data-tip")], box = I.root.querySelector(".sx-tip"); if (!t || !box) return;
    box.textContent = "";
    var hd = document.createElement("div"); hd.className = "t"; hd.textContent = t.t; box.appendChild(hd);
    t.r.forEach(function (r) {
      var row = document.createElement("div"); row.className = "r";
      var k = document.createElement("i"); if (r[0]) k.style.background = r[0]; else k.style.visibility = "hidden"; row.appendChild(k);
      var b = document.createElement("b"); b.textContent = String(r[1]).replace(/&amp;/g, "&").replace(/&lt;/g, "<").replace(/&gt;/g, ">").replace(/&quot;/g, '"').replace(/&#39;/g, "'"); row.appendChild(b);
      if (r[2]) { var s = document.createElement("span"); s.textContent = r[2]; row.appendChild(s); }
      box.appendChild(row);
    });
    var rb = I.root.getBoundingClientRect(), bw = box.offsetWidth, bh = box.offsetHeight;
    var left = x - rb.left + 14, top = y - rb.top - bh - 12;
    if (left + bw > rb.width) left = x - rb.left - bw - 14;
    if (left < 0) left = 4;
    if (top < 0) top = y - rb.top + 18;
    box.style.left = left + "px"; box.style.top = top + "px"; box.classList.add("on");
    // the crosshair snaps to the slot
    var cx = el.getAttribute("data-cx"), svg = el.ownerSVGElement, xh = svg && svg.querySelector(".xh");
    if (xh && cx) { xh.setAttribute("x1", cx); xh.setAttribute("x2", cx); xh.classList.add("on"); }
  }
  function hideTip(I) {
    var box = I.root.querySelector(".sx-tip"); if (box) box.classList.remove("on");
    I.root.querySelectorAll(".xh.on").forEach(function (x) { x.classList.remove("on"); });
  }

  // ---------------- actions ----------------
  async function saveConf(I) {
    var b = {}; I.root.querySelectorAll("[data-cf]").forEach(function (x) { b[x.dataset.cf] = x.value.trim(); });
    try { await C.api("api/stats.ashx?action=conf", { method: "POST", json: b }); C.toast("اتحفظ ✓"); await load(I); }
    catch (x) { C.toast(x.message); }
  }
  async function saveGoal(I, v) {
    try { await C.api("api/stats.ashx?action=goal", { method: "POST", json: { goal: v, src: I.src || "" } }); I.goalEdit = false; C.toast(v === "" ? "اتشال الهدف" : "اتحفظ الهدف ✓"); await load(I); }
    catch (x) { C.toast(x.message); var i = document.getElementById(I.id + "Goal"); if (i) i.focus(); }
  }
  async function loadCosts(I) {
    try { I.costs = await C.api("api/stats.ashx?a=costs"); I.costPage = 1; draw(I); } catch (x) { C.toast(x.message); }
  }
  async function saveCost(I, input) {
    var p = I.costs && I.costs.products[+input.dataset.cost]; if (!p) return;
    var v = input.value.trim(); if (val(p.cost) === v) return;
    try { await C.api("api/stats.ashx?action=cost", { method: "POST", json: { name: p.name, cost: v } }); p.cost = v === "" ? null : v; C.toast("اتحفظ سعر شرا «" + p.name + "» ✓"); I.dirty = true; }
    catch (x) { C.toast(x.message); input.focus(); }
  }
  function menu(I, open) {
    I.menu = open;
    var m = I.root.querySelector(".sx-menu"), b = I.root.querySelector(".sx-ddb"); if (!m) return;
    m.hidden = !open; b.setAttribute("aria-expanded", open ? "true" : "false");
    if (open) { var f = m.querySelector('[aria-checked="true"]') || m.querySelector("button"); if (f) f.focus(); }
  }

  function wire(I) {
    var R = I.root;
    R.addEventListener("click", function (ev) {
      var t = ev.target.closest("button,a"); if (!t || !R.contains(t)) { if (I.menu && !ev.target.closest(".sx-menu")) menu(I, false); return; }
      if (t.dataset.p) { I.p = t.dataset.p; I.menu = false; load(I); return; }
      if (t.dataset.g) { I.g = t.dataset.g; load(I); return; }
      if (t.dataset.src !== undefined && !t.dataset.p) { I.src = t.dataset.src; load(I); return; }
      if (t.dataset.seg) { var x = t.dataset.seg.split(":"); I[x[0] === "prod" ? "prodTab" : x[0] === "cust" ? "custTab" : "slowTab"] = x[1]; if (x[0] === "slow") I.slowPage = 1; draw(I); return; }
      if (t.dataset.file) { C.file(t.dataset.file); return; }
      var a = t.dataset.a;
      if (a === "pmenu") { menu(I, !I.menu); return; }
      if (I.menu && !t.closest(".sx-menu")) menu(I, false);
      if (a === "again") load(I);
      else if (a === "range") {
        var f = (document.getElementById(I.id + "From") || {}).value, to = (document.getElementById(I.id + "To") || {}).value;
        if (!f || !to) { C.toast("اختار من وإلى."); return; }
        I.p = "x"; I.from = f; I.to = to; I.menu = false; load(I);
      }
      else if (a === "costs") { I.showCosts = !I.showCosts; if (I.dirty) { I.dirty = false; load(I); } else draw(I); }
      else if (a === "saveconf") saveConf(I);
      else if (a === "loadcosts") loadCosts(I);
      else if (a === "goaledit") { I.goalEdit = true; draw(I); var gi = document.getElementById(I.id + "Goal"); if (gi) gi.focus(); }
      else if (a === "goalcancel") { I.goalEdit = false; draw(I); }
      else if (a === "goaloff") saveGoal(I, "");
      else if (a === "golink") { if (I.goLink) I.goLink(); }
      else if (a === "report") C.report();
      else if (a === "offer") C.offer("c-vip", "أهلًا {الاسم} ⭐\nإنت من أحسن زباينّا، فحبينا العرض ده يوصلك قبل أي حد:\n[اكتب العرض هنا]");
    });
    R.addEventListener("submit", function (ev) {
      if (!ev.target.matches('[data-a="goalform"]')) return;
      ev.preventDefault();
      var v = (document.getElementById(I.id + "Goal") || {}).value || "";
      if (!v.trim()) { C.toast("اكتب رقم الهدف."); return; }
      saveGoal(I, v.trim());
    });
    R.addEventListener("keydown", function (ev) {
      if (ev.key === "Escape" && I.menu) { menu(I, false); var b = R.querySelector(".sx-ddb"); if (b) b.focus(); }
      if (I.menu && (ev.key === "ArrowDown" || ev.key === "ArrowUp")) {
        var items = [].slice.call(R.querySelectorAll(".sx-menu [role=menuitemradio]")), i = items.indexOf(document.activeElement);
        if (i >= 0) { ev.preventDefault(); items[(i + (ev.key === "ArrowDown" ? 1 : items.length - 1)) % items.length].focus(); }
      }
    });
    document.addEventListener("click", function (ev) { if (I.menu && !R.contains(ev.target)) menu(I, false); });
    R.addEventListener("pointermove", function (ev) { var el = ev.target.closest && ev.target.closest("[data-tip]"); if (el && R.contains(el)) showTip(I, el, ev.clientX, ev.clientY); else hideTip(I); });
    R.addEventListener("pointerleave", function () { hideTip(I); });
    R.addEventListener("focusin", function (ev) { var el = ev.target.closest && ev.target.closest("[data-tip]"); if (el) { var r = el.getBoundingClientRect(); showTip(I, el, r.left + r.width / 2, r.top + 10); } });
    R.addEventListener("focusout", function () { hideTip(I); });
    R.addEventListener("change", function (ev) { var i = ev.target; if (i.dataset && i.dataset.cost !== undefined) saveCost(I, i); });
    var rz = 0, lastW = R.clientWidth;
    addEventListener("resize", function () { clearTimeout(rz); rz = setTimeout(function () { if (R.offsetParent && I.d && Math.abs(R.clientWidth - lastW) > 40) { lastW = R.clientWidth; draw(I); } }, 200); });
  }

  var seq = 0;
  window.SbStats = {
    open: function (el, ctx, opts) {
      C = ctx; style(); opts = opts || {};
      var I = el._sbst;
      if (!I) {
        I = el._sbst = { root: el, id: "sx" + (++seq), p: "30d", g: "", from: "", to: "", src: opts.src || "", fixed: !!opts.fixed, head: !!opts.head, d: null, busy: false, tips: [],
          costs: null, showCosts: false, prodTab: "qty", custTab: "spend", slowTab: "stopped", menu: false, goalEdit: false };
        el.classList.add("sbst"); wire(I);
      }
      I.linked = opts.linked; I.goLink = opts.goLink;
      if (!I.d || Date.now() - (I.at || 0) > 120000) load(I); else draw(I);
    }
  };
})();
