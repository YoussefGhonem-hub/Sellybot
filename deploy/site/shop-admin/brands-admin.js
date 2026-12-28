/* The admin's card for «متجر جديد من نفس الحساب» (api/brands.ashx?admin=1, ShopBrands.cs), under «المتاجر»: the switch and every group,
   10 groups a page from the server (2026-12-13): every call carries &page=&q=; a page or a search draws the list part only. */
(() => {
"use strict";
const D = document, esc = s => String(s == null ? "" : s).replace(/[&<>"']/g, c => "&#" + c.charCodeAt(0) + ";"), fmt = n => Number(n || 0).toLocaleString("ar-EG"), API = "api/brands.ashx?admin=1";
let box = null, toast = null, d = null, page = 1, q = "", qT = null, seq = 0;
async function call(body) { const r = await fetch(API + "&page=" + page + "&q=" + encodeURIComponent(q), { method: body ? "POST" : "GET", credentials: "same-origin", headers: { "X-Requested-With": "fetch", "Content-Type": "application/json" }, body: body ? JSON.stringify(body) : undefined }); let j = null; try { j = await r.json(); } catch (e) { } if (!r.ok) throw new Error(j && j.message || "حصلت مشكلة، جرّب تاني."); return j; }
function draw() {
  box.innerHTML = `<div class="card anim" style="margin:14px 0"><h3>🏪 أكتر من متجر للتاجر</h3><p class="sub">التاجر اللي عنده براند تاني يفتح متجر جديد من حسابه («متجر جديد» في قايمة حسابه)، ويتنقل بينهم من غير ما يسجّل دخول تاني. المتجر التاني بيشتغل على تجربة وباقة المتجر الأساسي ورصيده، وإيجار «متجري» لكل متجر لوحده. لحد ${fmt(d.max)} متاجر للتاجر.</p>
    <label class="switch"><input type="checkbox" id="sbbOn" ${d.on ? "checked" : ""}><span class="tg"></span><span>${d.on ? "مفتوح للتجار" : "مقفول: محدش يقدر يفتح متجر تاني (اللي اتعمل بيفضل يتنقل عادي)"}</span></label>
    ${d.all || d.groups.length ? `<input type="search" id="sbbQ" value="${esc(q)}" placeholder="🔍 اسم المتجر أو اللينك أو الإيميل" aria-label="دوّر في التجار" style="margin-top:12px"><div id="sbbList"></div>` : '<p class="hint" style="margin-top:10px">لسه مفيش تاجر عنده أكتر من متجر.</p>'}</div>`;
  list();
}
// the groups of this page and the pager (SbShops.pgHtml, super.js)
function list() {
  const el = box.querySelector("#sbbList"); if (!el) return; const pg = window.SbShops && SbShops.pgHtml;
  el.innerHTML = (d.groups.length ? `<div class="tbl-wrap" style="margin-top:12px"><table><thead><tr><th>المتجر الأساسي</th><th>المتاجر التانية</th></tr></thead><tbody>${d.groups.map(g => { const m = g.stores.find(x => x.main) || { name: "(اتمسح)", slug: "", email: "" }, o = g.stores.filter(x => !x.main); return `<tr><td><b>${esc(m.name)}</b><div class="hint ltr" style="text-align:right">${esc(m.slug)}${m.email ? " · " + esc(m.email) : ""}</div></td><td>${o.map(x => `<div><b>${esc(x.name)}</b> <span class="hint ltr">${esc(x.slug)}</span> ${x.plan ? `<span class="pill ok">${esc(x.plan)}</span>` : '<span class="pill">من غير باقة</span>'}</div>`).join("")}</td></tr>`; }).join("")}</tbody></table></div>` : '<p class="hint" style="margin-top:10px">مفيش تاجر بالاسم ده.</p>') +
    (pg ? `<div class="st-pg">${pg(d.page || 1, d.pages || 1, d.total || 0, k => fmt(k) + " تاجر")}</div>` : "");
}
// another page or search: the list part only
async function more() { const my = ++seq; try { const r = await call(); if (my !== seq) return; d = r; page = d.page || 1; list(); } catch (x) { toast(x.message, true); } }
window.SbBrands = {
  async open(root, t) {
    toast = t; if (!box) { box = D.createElement("div");
      box.addEventListener("input", e => { if (e.target.id !== "sbbQ") return; const v = e.target.value.trim(); clearTimeout(qT); qT = setTimeout(() => { q = v; page = 1; more(); }, 350); });
      box.addEventListener("click", e => { const p = e.target.closest("#sbbList [data-pg]"); if (!p || p.disabled) return; page = +p.dataset.pg; more(); const t = box.querySelector("#sbbQ"); if (t && t.getBoundingClientRect().top < 0) t.scrollIntoView({ behavior: "smooth", block: "start" }); });
      box.addEventListener("change", async e => { if (e.target.id !== "sbbOn") return; const on = e.target.checked; e.target.disabled = true; try { seq++; d = await call({ on }); draw(); toast(on ? "اتفتح للتجار ✅" : "اتقفل"); } catch (x) { e.target.checked = !on; e.target.disabled = false; toast(x.message, true); } }); }
    if (box.parentNode !== root.parentNode) root.parentNode.insertBefore(box, root.nextSibling);
    try { const my = ++seq, r = await call(); if (my === seq) { d = r; draw(); } } catch (x) { box.innerHTML = `<div class="card hint">${esc(x.message)}</div>`; }
  }
};
})();
