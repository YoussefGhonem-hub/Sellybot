/* «📏 حجم الشحنات» (CarrierSize.cs, api/ship-size.ashx): a shipping company sometimes writes a parcel down bigger or heavier than the merchant
   sent it, and charges more. Sellybot compares what was sent with what the company says, tells the owner on WhatsApp, and lists them here.
   Each linked company: the WhatsApp switch and the owner's prices for each size (or kilo), so the difference is said in pounds. And «ارفع كشف
   الحساب»: the company's statement, Excel or CSV, for the companies whose API doesn't say the size.
   dashboard.html loads this file the first time (window.sbShipSize): «متجري»'s «الشحن» (shop-admin/ship.js) and the Shopify / EasyOrders
   «🚚 شركات الشحن». SbShipSize.open(root, ctx, src)   src: "shop" | "shopify" | "eo" | "wc"   ctx: { toast, pg (dashboard.html pgDraw: 10 a page) } */
(function () {
  "use strict";
  var API = "api/ship-size.ashx", css = false;
  var EM = { bosta: "🔴", shipblu: "🔵", jt: "🟥", aramex: "🟧" };
  var STEP = { S: "Small", M: "Medium", L: "Large", XL: "X-Large", LB: "Light Bulky", HB: "Heavy Bulky" };

  function esc(t) { return String(t == null ? "" : t).replace(/[&<>"']/g, function (ch) { return { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[ch]; }); }
  function num(v) { return Number(v || 0).toLocaleString("ar-EG", { maximumFractionDigits: 2 }); }
  function money(v) { return num(v) + " ج.م"; }
  function plural(v, one, two, few, many) { return v === 1 ? one : v === 2 ? two : num(v) + " " + (v <= 10 ? few : (many || few)); }
  function parcels(v) { return plural(v, "شحنة واحدة", "شحنتين", "شحنات", "شحنة"); }
  async function call(url, opts) {
    opts = opts || {};
    var init = { method: opts.method || "GET", credentials: "same-origin", headers: { "X-Requested-With": "fetch" } };
    if (opts.json !== undefined) { init.headers["Content-Type"] = "application/json"; init.body = JSON.stringify(opts.json); }
    if (opts.form) init.body = opts.form;
    var r, d = null; try { r = await fetch(url, init); } catch (e) { throw new Error("النت فصل. جرّب تاني."); }
    try { d = await r.json(); } catch (e) { }
    if (!r.ok) { var x = new Error((d && d.message) || "حصلت مشكلة، جرّب تاني."); x.status = r.status; throw x; }
    return d;
  }

  function style() {
    if (css) return; css = true;
    var s = document.createElement("style");
    s.textContent = ".szc{margin-top:14px}.szc-head{display:flex;gap:12px;align-items:flex-start}.szc-ic{flex:none;width:42px;height:42px;border-radius:12px;display:grid;place-items:center;font-size:21px;background:var(--soft,rgba(127,127,127,.1))}" +
      ".szc-head h3{margin:0 0 4px}.szc-head p{margin:0;color:var(--muted);font-size:13.5px;line-height:1.7}.szc-how{margin:10px 0 0;padding:0;list-style:none;display:grid;gap:6px;font-size:13.5px;line-height:1.7}.szc-how li{display:flex;gap:8px}" +
      ".szc-grid{display:grid;gap:10px;grid-template-columns:repeat(auto-fill,minmax(250px,1fr));margin-top:14px}.szc-c{border:1px solid var(--line);border-radius:14px;padding:12px 14px;display:grid;gap:8px;align-content:start;background:var(--card)}" +
      ".szc-c b{font-size:15px}.szc-tg{display:flex;gap:8px;align-items:flex-start;font-size:13.5px;line-height:1.6;cursor:pointer}.szc-tg input{margin-top:4px;width:auto}.szc-c details summary{cursor:pointer;font-size:13px;color:var(--brand)}" +
      ".szc-fees{display:grid;gap:8px;grid-template-columns:1fr 1fr;margin-top:8px}.szc-fees label{display:grid;gap:3px;font-size:12.5px;color:var(--muted)}.szc-fees input{width:100%;box-sizing:border-box;direction:ltr}.szc-fees .szc-w{grid-column:1/-1}" +
      ".szc-hint{margin:0;font-size:12.5px;color:var(--muted);line-height:1.7}.szc-up{margin-top:14px;border:1px dashed var(--line);border-radius:14px;padding:12px 14px;display:grid;gap:8px}.szc-up b{font-size:14.5px}" +
      ".szc-up .szc-pick{display:flex;gap:8px;flex-wrap:wrap;align-items:center}.szc-res{border-radius:12px;padding:10px 12px;font-size:13.5px;line-height:1.7;background:var(--soft,rgba(127,127,127,.08))}" +
      ".szc-h{display:flex;align-items:baseline;gap:8px;margin:18px 0 8px;font-size:15px}.szc-h small{color:var(--muted);font-weight:500;font-size:13px}.szc-list{display:grid;gap:8px}" +
      ".szc-r{border:1px solid color-mix(in srgb,#e8a33d 45%,var(--line));border-radius:12px;padding:10px 12px;display:grid;gap:4px;background:var(--card)}.szc-r1{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.szc-r1 .sp{flex:1}" +
      ".szc-pill{display:inline-block;padding:2px 9px;border-radius:999px;font-size:12px;font-weight:700;background:var(--soft,rgba(127,127,127,.12));color:var(--muted);white-space:nowrap}.szc-pill.y{background:color-mix(in srgb,#e8a33d 18%,var(--card));color:#b7791f}" +
      ".szc-what{font-size:14px;line-height:1.7}.szc-what bdi{font-weight:700}.szc-r2{font-size:12.5px;color:var(--muted);line-height:1.7}.szc-btns{display:flex;gap:6px;flex-wrap:wrap;margin-top:4px}.szc-empty{color:var(--muted);font-size:13.5px;padding:8px 2px}" +
      "@media (max-width:640px){.szc-fees{grid-template-columns:1fr}}";
    document.head.appendChild(s);
  }

  function Section(root, src, ctx) {
    var P = null, last = null, busyUp = false, PG = 1, PN = -1;   // the parcels' list: 10 a page (PN: how many the last time)
    function toast(t) { if (ctx && ctx.toast) ctx.toast(t); }
    function feeBox(k) {
      var f = k.fees || {};
      var inp = function (key, label, ph) { return '<label' + (key === "kg" ? ' class="szc-w"' : "") + "><span>" + label + '</span><input type="text" inputmode="decimal" data-szc-fee="' + key + '" value="' + (f[key] != null ? esc(f[key]) : "") + '" placeholder="' + (ph || "ج.م") + '" maxlength="8"></label>'; };
      var fields = k.kind === "size" ? k.steps.map(function (st) { return inp(st, k.id === "shipblu" && st === "XL" ? "Extra Large" : STEP[st]); }).join("") : inp("kg", "كل كيلو زيادة عندهم بكام؟");
      return "<details><summary>💰 أسعار " + esc(k.name) + " عندك (اختياري)</summary>" +
        '<div class="szc-fees" data-szc-fees="' + k.id + '">' + fields + '</div><p class="szc-hint">عشان نقولك الفرق بالجنيه. لو ' + esc(k.name) + " نفسها قالت المصاريف، بنحسب برقمها هي.</p>" +
        '<div class="szc-btns"><button type="button" class="btn ghost sm" data-ss="fees:' + k.id + '">احفظ الأسعار</button></div></details>';
    }
    function card(k) {
      return '<div class="szc-c"><b>' + (EM[k.id] || "🚚") + " " + esc(k.name) + "</b>" +
        '<p class="szc-hint">' + (k.kind === "size" ? "بنقارن حجم الشحنة (Small / Medium / Large ...) والمصاريف." : "بنقارن وزن الشحنة بالكيلو.") + "</p>" +
        '<label class="szc-tg"><input type="checkbox" data-szc-on="' + k.id + '"' + (k.on ? " checked" : "") + "><span>ابعتلي على الواتساب لما " + esc(k.name) + " تسجّل شحنة أكبر من اللي بعته</span></label>" + feeBox(k) + "</div>";
    }
    function what(x) {
      if (x.kind === "fee") return "مصاريف الشحن كانت <bdi>" + esc(x.decl) + "</bdi> وبقت <bdi>" + esc(x.now) + "</bdi>";
      return (x.kind === "kg" ? "إنت بعته بوزن " : "إنت بعته ") + '«<bdi dir="ltr">' + esc(x.decl) + '</bdi>»، و' + esc(x.cName) + ' سجّلته «<bdi dir="ltr">' + esc(x.now) + "</bdi>»";
    }
    function extra(x) { return x.extra == null ? (x.kind === "fee" ? "" : "ممكن يزوّد عليك المصاريف") : x.sure ? "زوّد عليك " + money(x.extra) : "حوالي " + money(x.extra) + " زيادة"; }
    function row(x) {
      return '<div class="szc-r"><div class="szc-r1"><b>أوردر <bdi dir="ltr">' + esc(x.name) + "</bdi></b>" + (x.customer ? "<span>· " + esc(x.customer) + "</span>" : "") + '<span class="sp"></span><span class="szc-pill y">' + esc(extra(x) || "اتسجّلت أكبر") + "</span></div>" +
        '<div class="szc-what">' + what(x) + "</div>" +
        '<div class="szc-r2">' + (EM[x.c] || "🚚") + " " + esc(x.cName) + (x.tracking ? ' · <bdi dir="ltr">' + esc(x.tracking) + "</bdi>" : "") + (x.from === "sheet" ? " · من كشف الحساب" : "") + (src === "" && x.src ? " · " + (x.src === "zid" ? "Zid" : x.src === "salla" ? "سلة" : x.src === "shop" ? "متجري" : x.src === "shopify" ? "Shopify" : x.src === "wc" ? "WooCommerce" : "EasyOrders") : "") + "</div>" +
        '<div class="szc-btns"><button type="button" class="btn ghost sm" data-ss="copy:' + x.id + '">📋 انسخ الرسالة</button><button type="button" class="btn ghost sm" data-ss="hide:' + x.id + '">خلاص، شيلها</button></div></div>';
    }
    function result(r) {
      if (!r) return "";
      var t = "راجعنا الكشف: " + parcels(r.matched) + " من شحناتك" + (r.list.length ? "، منهم " + parcels(r.list.length) + " اتسجّلت أكبر من اللي بعته." : "، ومفيش ولا واحدة اتسجّلت أكبر 👌");
      if (r.compared < r.matched) t += "<br>" + parcels(r.matched - r.compared) + " ماكانش عندنا حجمها وقت ما بعتها، فمقدرناش نقارنها.";
      if (r.other) t += "<br>" + parcels(r.other) + " في الكشف مش من الشحنات اللي بنتابعها هنا.";
      if (r.told) t += "<br>بعتنالك اللي لقيناه على الواتساب.";
      return '<div class="szc-res" role="status">' + t + "</div>";
    }
    function draw() {
      var ls = P.links || [], list = P.list || [], PER = ctx && ctx.pg ? 10 : Math.max(1, list.length), pages = Math.max(1, Math.ceil(list.length / PER));   // no pager: all
      if (PN >= 0 && list.length > PN) PG = 1;   // something new on top
      PN = list.length; PG = Math.max(1, Math.min(PG, pages));
      root.innerHTML = '<section class="card szc"><div class="szc-head"><span class="szc-ic" aria-hidden="true">📏</span><div><h3>حجم الشحنات</h3>' +
        "<p>ساعات شركة الشحن بتسجّل الشحنة أكبر أو أتقل من اللي بعته، وبتحاسبك عليها أكتر. إحنا بنقارن اللي بعته باللي الشركة سجّلته، ولو فيه فرق بنبعتلك على الواتساب برقم الأوردر عشان تكلّمهم.</p></div></div>" +
        '<ul class="szc-how"><li><span>🔎</span><span>بنشوف الحجم والوزن والمصاريف كل ما نسأل الشركة عن الشحنة، ومرة أخيرة بعد ما تتسلّم.</span></li>' +
        "<li><span>📄</span><span>لو الشركة مش بتقولنا الحجم، ارفع «كشف الحساب» بتاعها تحت وإحنا نراجعه.</span></li></ul>" +
        (ls.length ? '<div class="szc-grid">' + ls.map(card).join("") + "</div>" : '<p class="szc-empty">اربط شركة شحن الأول، وبعدها هنبدأ نقارن.</p>') +
        (ls.length ? '<div class="szc-up"><b>📄 ارفع كشف الحساب</b><p class="szc-hint">ملف Excel (xlsx) أو CSV من حسابك عند شركة الشحن. لازم يبقى فيه رقم الشحنة، والحجم أو الوزن أو مصاريف الشحن.</p>' +
          '<div class="szc-pick"><input type="file" accept=".xlsx,.csv" data-szc-file aria-label="كشف الحساب"><button type="button" class="btn sm" data-ss="up"' + (busyUp ? " disabled aria-busy=\"true\"" : "") + ">" + (busyUp ? "بنراجعه..." : "راجعه") + "</button></div>" + result(last) + "</div>" : "") +
        '<h4 class="szc-h">شحنات اتسجّلت أكبر <small>' + (list.length ? parcels(list.length) : "") + "</small></h4>" +
        '<div class="szc-list">' + (list.length ? list.slice((PG - 1) * PER, PG * PER).map(row).join("") : '<div class="szc-empty">مفيش ولا شحنة اتسجّلت أكبر من اللي بعته 👌' + (P.checked ? " (قارنّا " + parcels(P.checked) + ")" : "") + "</div>") + "</div>" +
        '<nav class="cr-pager sp-pager szc-pgn" aria-label="صفحات الشحنات" hidden></nav></section>';
      root.hidden = false;
      var nav = root.querySelector(".szc-pgn");
      if (nav && ctx && ctx.pg && list.length > PER) ctx.pg(nav, { page: PG, pages: pages, total: list.length, per: PER }, Math.min(PER, list.length - (PG - 1) * PER), PG, function () { return false; }, function (k) {
        PG = k; draw();
        var l = root.querySelector(".szc-h"); if (l && l.getBoundingClientRect().top < 60) l.scrollIntoView({ behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth", block: "start" });
      }, "شحنة");
    }
    async function refresh() { P = await call(API + "?src=" + src); draw(); }
    function busy(b, on) { if (b) { b.disabled = on; b.setAttribute("aria-busy", on ? "true" : "false"); } }
    root.onclick = async function (ev) {
      var b = ev.target.closest("[data-ss]"); if (!b) return;
      var p = b.dataset.ss.split(":"), act = p[0], v = p.slice(1).join(":");
      try {
        if (act === "copy") {
          var x = (P.list || []).concat(last ? last.list : []).filter(function (y) { return String(y.id) === v; })[0]; if (!x) return;
          if (window.sbCopy) return window.sbCopy(x.text + (x.tracking ? "\nرقم التتبع: " + x.tracking : ""));
          await navigator.clipboard.writeText(x.text); toast("اتنسخت ✓"); return;
        }
        if (act === "hide") { busy(b, true); P = await call(API, { method: "POST", json: { a: "hide", id: +v, src: src } }); if (last) last.list = last.list.filter(function (y) { return String(y.id) !== v; }); draw(); toast("اتشالت."); return; }
        if (act === "fees") {
          var box = root.querySelector('[data-szc-fees="' + v + '"]'), fees = {};
          box.querySelectorAll("[data-szc-fee]").forEach(function (i) { var n = parseFloat(String(i.value).replace(/[٠-٩]/g, function (d) { return "٠١٢٣٤٥٦٧٨٩".indexOf(d); }).replace(",", ".")); if (n > 0) fees[i.dataset.szcFee] = n; });
          busy(b, true); P = await call(API, { method: "POST", json: { a: "set", c: v, fees: fees, src: src } }); draw(); toast("اتحفظت ✓"); return;
        }
        if (act === "up") {
          var f = root.querySelector("[data-szc-file]"); if (!f || !f.files.length) { toast("اختار ملف كشف الحساب الأول."); return; }
          var fd = new FormData(); fd.append("file", f.files[0]); fd.append("src", src);
          busyUp = true; draw();
          try { last = await call(API + "?src=" + src, { method: "POST", form: fd }); P = await call(API + "?src=" + src); }
          finally { busyUp = false; }
          draw(); return;
        }
      } catch (x) { busy(b, false); if (act === "up") draw(); toast(x.message); }
    };
    root.onchange = async function (ev) {
      var t = ev.target.closest("[data-szc-on]"); if (!t) return;
      t.disabled = true;
      try { P = await call(API, { method: "POST", json: { a: "set", c: t.dataset.szcOn, on: t.checked, src: src } }); toast(t.checked ? "هنبعتلك ✓" : "مش هنبعتلك، وهتلاقيها هنا بس."); draw(); }
      catch (x) { t.checked = !t.checked; t.disabled = false; toast(x.message); }
    };
    this.refresh = refresh;
  }

  var parts = new WeakMap();
  window.SbShipSize = {
    open: function (root, ctx, src) {
      style();
      var s = parts.get(root); if (!s) { s = new Section(root, src, ctx); parts.set(root, s); }
      return s.refresh().catch(function (x) { root.hidden = true; root.innerHTML = ""; if (x && x.status !== 403 && x.status !== 401) console.warn(x.message); });
    }
  };
})();
