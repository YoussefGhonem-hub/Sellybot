/* «🔢 السيريالات والضمان» (Serials.cs, api/serials.ashx): optional. The owner keeps each piece's serial with its product, supplier,
   the day it was bought and sold, to whom, and its warranty; typed one by one or from an Excel. The assistant reads a serial a customer
   sends (or its picture) and tells the store about a broken piece with its supplier.
   dashboard.html loads this file when the page opens: SbSerials.open(root, ctx)   ctx: { api, fmt, esc, toast, pg (pgDraw) } */
(function () {
  "use strict";
  var API = "api/serials.ashx", C, R, st = { page: 1, f: "all", q: "" }, busy = false, css = false, qT = 0;
  function e(t) { return C.esc(t); }
  function ar(t) { return String(t == null ? "" : t).replace(/[0-9]/g, function (d) { return "٠١٢٣٤٥٦٧٨٩"[d]; }); }
  function day(iso) { if (!iso) return ""; var p = iso.split("-"); return ar(+p[2] + "/" + +p[1] + "/" + p[0]); }
  function local(p) { p = String(p || ""); return p.length === 12 && p.indexOf("20") === 0 ? "0" + p.slice(2) : p ? "+" + p : ""; }
  function qs() { return "page=" + st.page + "&f=" + st.f + "&q=" + encodeURIComponent(st.q); }
  function style() {
    if (css) return; css = true;
    var s = document.createElement("style");
    s.textContent = ".srl-how{display:grid;grid-template-columns:repeat(auto-fit,minmax(220px,1fr));gap:10px;margin:0 0 14px}" +
      ".srl-how>div{background:var(--soft);border:1px solid var(--line);border-radius:12px;padding:12px;font-size:13px;line-height:1.7}" +
      ".srl-how b{display:block;font-size:14px;margin-bottom:2px}" +
      ".srl-bar{display:flex;gap:10px;flex-wrap:wrap;align-items:center;margin:0 0 14px}" +
      ".srl-q{position:relative;flex:1 1 260px;min-width:0;margin:0}.srl-q svg{position:absolute;inset-inline-start:14px;top:50%;transform:translateY(-50%);width:18px;height:18px;color:var(--muted);pointer-events:none}" +
      ".srl-q input{width:100%;height:46px;border:1px solid var(--line);border-radius:14px;padding:0 44px 0 14px;background:var(--card);color:var(--ink);font:inherit;font-size:15px;outline:none;transition:border-color .15s,box-shadow .15s}" +
      ".srl-q input::placeholder{color:var(--muted)}.srl-q input:focus{border-color:var(--brand);box-shadow:0 0 0 3px rgba(232,119,74,.15)}.srl-q:focus-within svg{color:var(--brand)}" +
      "@media (max-width:560px){.srl-q{flex:1 0 100%}.srl-q input{font-size:16px}}" +
      ".srl-bar .seg{margin:0;flex:0 1 auto}.srl-bar .seg button{padding:6px 12px;white-space:nowrap}" +
      ".srl-c{border:1px solid var(--line);border-radius:12px;background:var(--card);padding:12px;display:flex;flex-direction:column;gap:6px;min-width:0}" +
      ".srl-c .sn{font-family:ui-monospace,Consolas,monospace;font-weight:700;direction:ltr;text-align:right;word-break:break-all}" +
      ".srl-c .pr{font-weight:600}.srl-c .ln{font-size:12.5px;color:var(--muted);line-height:1.6}" +
      ".srl-c .ac{display:flex;gap:6px;margin-top:auto}.srl-c .ac .btn{flex:1}" +
      ".srl-w{display:inline-block;font-size:12px;border-radius:999px;padding:1px 9px;font-weight:600}" +
      ".srl-w.on{background:rgba(22,163,74,.12);color:var(--ok)}.srl-w.off{background:rgba(220,38,38,.1);color:var(--err)}.srl-w.st{background:var(--soft);color:var(--muted)}" +
      ".srl-ov{position:fixed;inset:0;background:rgba(0,0,0,.45);z-index:2147482000;display:grid;place-items:center;padding:14px}" +
      ".srl-dl{background:var(--card);color:var(--ink);border-radius:16px;max-width:620px;width:100%;max-height:92vh;overflow:auto;padding:18px;box-shadow:0 20px 60px rgba(0,0,0,.3)}" +
      ".srl-dl h3{margin:0 0 4px}.srl-g{display:grid;grid-template-columns:1fr 1fr;gap:10px;margin:12px 0}.srl-g label{display:flex;flex-direction:column;gap:4px;font-size:13px;color:var(--muted)}" +
      ".srl-g label.w{grid-column:1/-1}.srl-g input,.srl-g textarea{font:inherit;color:var(--ink);background:var(--bg,var(--card));border:1px solid var(--line);border-radius:10px;padding:9px 10px}" +
      ".srl-dl .row2{display:flex;gap:8px;justify-content:flex-end}.srl-dl .sub{font-size:12.5px;color:var(--muted)}" +
      "@media (max-width:560px){.srl-g{grid-template-columns:1fr}}";
    document.head.appendChild(s);
  }

  function frame() {
    R.innerHTML =
      '<div class="page-title"><div><h2>🔢 السيريالات والضمان</h2><p>اختياري: لو بتبيع قطع ليها سيريال (موبايلات، أجهزة، إلكترونيات)، سجّل كل قطعة بالمورد بتاعها. لما زبون يبعت السيريال أو صورته، المساعد يعرف القطعة وضمانها، ولو فيها مشكلة يبلّغك فورًا ومعاها اسم المورد.</p></div>' +
      '<div class="cr-tools"><button class="btn sm" type="button" data-s="add">➕ ضيف سيريال</button><button class="btn ghost sm" type="button" data-s="up">⬆️ ارفع Excel</button>' +
      '<a class="btn ghost sm" href="' + API + '?template=1">📄 نموذج Excel</a><a class="btn ghost sm" data-s="xls" href="' + API + '?export=1">📥 نزّل الكل</a></div></div>' +
      '<input type="file" accept=".xlsx,.csv" hidden data-s="file">' +
      '<div class="srl-how" data-s="how"><div><b>١. سجّل القطع</b>السيريال والمنتج لازمين، والباقي (المورد، الشرا، البيع، الزبون، الضمان) لو عندك. وتقدر ترفعهم كلهم من Excel.</div>' +
      '<div><b>٢. الزبون يبعت السيريال</b>مكتوب أو صورة على الواتساب أو المسنجر أو الشات، والمساعد يقوله المنتج والضمان شغال لحد امتى.</div>' +
      '<div><b>٣. لو القطعة فيها مشكلة</b>يجيلك تنبيه على الواتساب فيه القطعة والمورد واتباعت امتى ولمين، عشان ترجع للمورد على طول. الزبون مابيعرفش اسم المورد.</div></div>' +
      '<div class="srl-bar"><label class="srl-q"><input type="search" data-s="q" autocomplete="off" placeholder="دوّر بالسيريال أو المنتج أو المورد أو الزبون" aria-label="دوّر في السيريالات">' +
      '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg></label>' +
      '<div class="seg" role="tablist" data-s="seg"></div></div>' +
      '<div class="cards-grid" data-s="list" aria-live="polite"></div><nav class="cr-pager sp-pager" data-s="pg" aria-label="الصفحات" hidden></nav>';
    var $ = function (k) { return R.querySelector('[data-s="' + k + '"]'); };
    $("add").onclick = function () { form(null); };
    $("up").onclick = function () { $("file").click(); };
    $("file").onchange = function () { var f = this.files[0]; this.value = ""; if (f) upload(f); };
    $("q").oninput = function () { var v = this.value.trim(); clearTimeout(qT); qT = setTimeout(function () { st.q = v; st.page = 1; load(); }, 350); };
    $("seg").onclick = function (ev) { var b = ev.target.closest("[data-f]"); if (!b || b.dataset.f === st.f) return; st.f = b.dataset.f; st.page = 1; load(); };
    $("list").onclick = function (ev) {
      var b = ev.target.closest("[data-a]"); if (!b) return;
      var it = (R._items || []).find(function (x) { return String(x.id) === b.dataset.id; }); if (!it) return;
      if (b.dataset.a === "edit") form(it); else del(it, b);
    };
  }

  async function load() {
    if (busy) return; busy = true;
    try { draw(await C.api(API + "?" + qs())); }
    catch (er) { C.toast(er.message || "حصلت مشكلة، جرّب تاني."); }
    finally { busy = false; }
  }

  function draw(d) {
    var $ = function (k) { return R.querySelector('[data-s="' + k + '"]'); };
    st.page = d.page; st.f = d.f; R._items = d.items;
    var n = d.counts || {};
    $("seg").innerHTML = [["all", "الكل", n.all], ["stock", "في المخزن", n.stock], ["sold", "اتباعت", n.sold]].map(function (x) {
      return '<button type="button" role="tab" data-f="' + x[0] + '" aria-selected="' + (st.f === x[0]) + '"' + (st.f === x[0] ? ' class="on"' : "") + ">" + x[1] + " (" + C.fmt(x[2] || 0) + ")</button>";
    }).join("");
    $("how").hidden = d.every > 0 && !!localStorage.getItem("sb-srl-how");
    if (d.every > 0) try { localStorage.setItem("sb-srl-how", "1"); } catch (x) { }
    $("xls").hidden = !d.every;
    var L = $("list");
    if (!d.items.length) L.innerHTML = '<div class="empty" style="grid-column:1/-1">' + (d.every ? "مفيش سيريالات بالبحث ده." : "لسه مفيش سيريالات. دوس «➕ ضيف سيريال» أو ارفع ملف Excel.") + "</div>";
    else L.innerHTML = d.items.map(function (it) {
      var w = it.warranty === "on" ? '<span class="srl-w on">الضمان لحد ' + day(it.until) + "</span>" : it.warranty === "off" ? '<span class="srl-w off">الضمان خلص ' + day(it.until) + "</span>" : !it.sold ? '<span class="srl-w st">في المخزن</span>' : "";
      var lines = [];
      if (it.supplier) lines.push("🏭 المورد: " + e(it.supplier) + (it.bought ? " · اتشرت " + day(it.bought) : ""));
      else if (it.bought) lines.push("اتشرت " + day(it.bought));
      if (it.sold) lines.push("🧾 اتباعت " + day(it.sold) + (it.customer ? " لـ " + e(it.customer) : "") + (it.phone ? ' <bdi dir="ltr">' + e(local(it.phone)) + "</bdi>" : "") + (it.order ? " · أوردر " + e(it.order) : ""));
      if (it.note) lines.push("📝 " + e(it.note));
      return '<div class="srl-c"><div class="sn">' + e(it.serial) + '</div><div class="pr">' + e(it.product) + "</div>" + (w ? "<div>" + w + "</div>" : "") +
        lines.map(function (l) { return '<div class="ln">' + l + "</div>"; }).join("") +
        '<div class="ac"><button class="btn ghost sm" type="button" data-a="edit" data-id="' + it.id + '">✏️ عدّل</button><button class="btn ghost sm" type="button" data-a="del" data-id="' + it.id + '" style="color:var(--err)">🗑️ امسح</button></div></div>';
    }).join("");
    C.pg($("pg"), d, d.items.length, d.page, function () { return busy; }, function (p) { st.page = p; load(); }, "سيريال");
  }

  function form(it) {
    it = it || {};
    var ov = document.createElement("div"); ov.className = "srl-ov";
    var f = function (k, label, o) {
      o = o || {};
      return '<label class="' + (o.w ? "w" : "") + '">' + label + (o.ta ? '<textarea rows="2" maxlength="300" name="' + k + '">' + e(it[k] || "") + "</textarea>" :
        '<input name="' + k + '" type="' + (o.type || "text") + '"' + (o.dir ? ' dir="' + o.dir + '"' : "") + (o.max ? ' maxlength="' + o.max + '"' : "") + (o.mode ? ' inputmode="' + o.mode + '"' : "") +
        (o.ph ? ' placeholder="' + e(o.ph) + '"' : "") + ' value="' + e(k === "phone" ? local(it.phone) : it[k] == null ? "" : it[k]) + '">') + "</label>";
    };
    ov.innerHTML = '<div class="srl-dl" role="dialog" aria-modal="true" aria-labelledby="srlT"><h3 id="srlT">' + (it.id ? "تعديل القطعة" : "سيريال جديد") + "</h3>" +
      '<p class="sub">السيريال والمنتج بس اللي لازمين. لو كتبت رقم أوردر من «متجري»، اسم الزبون وموبايله وتاريخ البيع بيتملوا لوحدهم.</p><form novalidate><div class="srl-g">' +
      f("serial", "السيريال *", { dir: "ltr", max: 80, ph: "مثلًا 356789104512345" }) + f("product", "المنتج *", { max: 200, ph: "مثلًا iPhone 15 Pro 256GB" }) +
      f("supplier", "المورد", { max: 120, ph: "اسم المورد اللي جبتها منه" }) + f("bought", "تاريخ الشرا", { type: "date" }) +
      f("sold", "تاريخ البيع", { type: "date" }) + f("months", "الضمان بالشهور", { type: "number", mode: "numeric", ph: "مثلًا 12" }) +
      f("order", "رقم الأوردر", { max: 40 }) + f("customer", "اسم الزبون", { max: 120 }) +
      f("phone", "موبايل الزبون", { dir: "ltr", type: "tel", max: 20 }) + f("note", "ملاحظة", { w: true, ta: true }) +
      '</div><p class="msg err" role="alert"></p><div class="row2"><button type="button" class="btn ghost" data-x>رجوع</button><button class="btn" type="submit">حفظ</button></div></form></div>';
    document.body.appendChild(ov);
    var back = document.activeElement, fm = ov.querySelector("form"), msg = ov.querySelector(".msg");
    var close = function () { ov.remove(); document.removeEventListener("keydown", key); if (back && back.focus) back.focus(); };
    var key = function (ev) { if (ev.key === "Escape") close(); };
    document.addEventListener("keydown", key);
    ov.addEventListener("click", function (ev) { if (ev.target === ov || ev.target.closest("[data-x]")) close(); });
    fm.elements.serial.focus();
    fm.onsubmit = async function (ev) {
      ev.preventDefault(); msg.textContent = "";
      var body = { id: it.id || 0 }; ["serial", "product", "supplier", "bought", "sold", "months", "order", "customer", "phone", "note"].forEach(function (k) { body[k] = fm.elements[k].value.trim(); });
      if (!body.serial || !body.product) { msg.textContent = "اكتب السيريال والمنتج."; return; }
      var b = fm.querySelector('[type="submit"]'); b.disabled = true;
      try { draw(await C.api(API + "?action=save&" + qs(), { method: "POST", json: body })); close(); C.toast(it.id ? "اتعدّل ✅" : "اتسجّل ✅"); }
      catch (er) { msg.textContent = er.message || "حصلت مشكلة، جرّب تاني."; b.disabled = false; }
    };
  }

  async function del(it, b) {
    if (!(await sbConfirm("السيريال «" + it.serial + "» هيتمسح، والمساعد مش هيعرفه تاني.", { title: "تمسح القطعة دي؟", ok: "امسح", no: "سيبها", danger: true }))) return;
    b.disabled = true;
    try { draw(await C.api(API + "?action=delete&" + qs(), { method: "POST", json: { ids: [it.id] } })); C.toast("اتمسح ✅"); }
    catch (er) { b.disabled = false; C.toast(er.message || "حصلت مشكلة، جرّب تاني."); }
  }

  async function upload(file) {
    var fd = new FormData(); fd.append("file", file);
    C.toast("بنقرا الملف…");
    try {
      st.f = "all"; st.q = ""; var q = R.querySelector('[data-s="q"]'); if (q) q.value = "";
      var d = await C.api(API + "?action=import", { method: "POST", form: fd }); draw(d);
      var r = d.import || {};
      await sbAlert("اتضاف " + C.fmt(r.added || 0) + " واتحدّث " + C.fmt(r.updated || 0) + (r.skipped ? "، واتساب " + C.fmt(r.skipped) + " صف ناقص." + (r.bad && r.bad.length ? "\n" + r.bad.join("\n") : "") : "."), { title: "خلص رفع الملف ✅" });
    } catch (er) { sbAlert(er.message || "حصلت مشكلة، جرّب تاني.", { title: "الملف مااترفعش" }); }
  }

  window.SbSerials = {
    open: function (root, ctx) {
      C = ctx; style();
      if (R !== root) { R = root; frame(); }
      load();
    }
  };
})();
