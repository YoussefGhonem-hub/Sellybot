/* The admin's card for the merchants' own domains (api/shop-domains-admin.ashx), under «المتاجر»: Cloudflare for SaaS on the
   sellystore.online zone. The token and the zone id are kept encrypted and never shown again (the last 4 only). Until the token, the
   zone and the CNAME target are set, owners don't see the feature.
   (2026-12-13, the user: every list 10 a page) the merchants' domains come 10 a page from the server: every call carries ?page=&q=;
   a page or a search draws the list part only, so what is typed in the token boxes stays. */
(() => {
"use strict";
const D = document, esc = s => String(s == null ? "" : s).replace(/[&<>"']/g, c => "&#" + c.charCodeAt(0) + ";"), API = "api/shop-domains-admin.ashx";
const ST = { adding: ["بيتضاف", "warn"], pending: ["مستني السجلات", "warn"], live: ["شغال", "ok"] };
let box = null, toast = null, d = null, test = null, page = 1, q = "", qT = null, seq = 0;
async function call(body) { const r = await fetch(API + "?page=" + page + "&q=" + encodeURIComponent(q), body ? { method: "POST", credentials: "same-origin", headers: { "X-Requested-With": "fetch", "Content-Type": "application/json" }, body: JSON.stringify(body) } : { credentials: "same-origin", headers: { "X-Requested-With": "fetch" } }); let j = null; try { j = await r.json(); } catch (e) { } if (!r.ok) throw new Error(j && j.message || "حصلت مشكلة، جرّب تاني."); return j; }
function draw() {
  box.innerHTML = `<div class="card anim" style="margin:14px 0"><h3>🌐 دومين التاجر (Cloudflare for SaaS)</h3><p class="sub">${d.set ? "مفتوح للتجار: كل تاجر يقدر يربط دومينه من «بيانات المتجر» في «متجري»." : "مقفول: التجار مش شايفينه لحد ما تكتب الثلاثة تحت."}</p>
    <div class="sp-key"><input type="password" class="ltr" dir="ltr" id="cfT" placeholder="API token${d.token ? " ••••" + esc(d.token) : ""}" autocomplete="new-password"><input type="text" class="ltr" dir="ltr" id="cfZ" placeholder="Zone ID${d.zone ? " ••••" + esc(d.zone) : ""}" autocomplete="off"></div>
    <div class="sp-key"><input type="text" class="ltr" dir="ltr" id="cfC" value="${esc(d.target || d.suggest)}" placeholder="${esc(d.suggest)}"><button class="btn ghost sm" data-cf="save">احفظ</button><button class="btn ghost sm" data-cf="test">جرّب</button>${d.token ? '<button class="btn ghost sm" data-cf="clear">امسح الـ token</button>' : ""}</div>
    ${test ? `<p class="hint">${test.ok ? `✅ الـ token شغال.${test.fallback ? ` الـ fallback origin: <span dir="ltr">${esc(test.fallback)}</span> (${esc(test.fallbackStatus)})` : " لسه مفيش fallback origin على الـ zone."}` : "❌ " + esc(test.why)}</p>` : ""}
    <details style="margin-top:8px"><summary>اللي يتعمل مرة واحدة على Cloudflare</summary><ol class="hint" style="line-height:1.9"><li>في zone الـ sellystore.online: Custom Hostnames (SSL/TLS) وفعّل Cloudflare for SaaS.</li><li>سجل fallback origin من غير سيرفر: <span dir="ltr">AAAA fallback 100::</span> (Proxied)، واختاره «Fallback Origin».</li><li>سجل الـ CNAME اللي التجار بيشاوروا عليه: <span dir="ltr">CNAME ${esc(d.target || d.suggest)} → fallback.sellystore.online</span> (Proxied).</li><li>Workers Routes: ضيف <span dir="ltr">*/*</span> على الـ Worker بتاع المتاجر (جنب <span dir="ltr">*.sellystore.online/*</span>).</li><li>API token بصلاحية <span dir="ltr">Zone · SSL and Certificates · Edit</span> على الـ zone دي بس، والـ Zone ID من صفحة Overview.</li></ol></details>
    ${d.all || d.list.length ? `<input type="search" id="cfQ" value="${esc(q)}" placeholder="🔍 الدومين أو اسم المتجر أو اللينك" aria-label="دوّر في الدومينات" style="margin-top:12px"><div id="cfList"></div>` : ""}</div>`;
  list();
}
// the domains of this page and the pager (SbShops.pgHtml, super.js)
function list() {
  const el = box.querySelector("#cfList"); if (!el) return; const pg = window.SbShops && SbShops.pgHtml;
  el.innerHTML = (d.list.length ? `<div class="tbl-wrap" style="margin-top:10px"><table><thead><tr><th>المتجر</th><th>الدومين</th><th>الحالة</th><th>آخر مرة</th></tr></thead><tbody>${d.list.map(x => `<tr><td><b>${esc(x.name)}</b><br><small dir="ltr">${esc(x.slug)}</small></td><td dir="ltr">${esc(x.main || x.host)}${x.apex ? "" : " (subdomain)"}</td><td><span class="pill ${(ST[x.status] || ST.pending)[1]}">${(ST[x.status] || ST.pending)[0]}</span>${x.err ? `<br><small dir="ltr" class="hint">${esc(x.err)}</small>` : ""}</td><td>${x.checked ? new Date(x.checked).toLocaleString("ar-EG", { day: "numeric", month: "short", hour: "numeric", minute: "2-digit" }) : "—"}</td></tr>`).join("")}</tbody></table></div>` : '<p class="hint" style="margin-top:10px">مفيش دومين بالاسم ده.</p>') +
    (pg ? `<div class="st-pg">${pg(d.page || 1, d.pages || 1, d.total || 0, k => Number(k).toLocaleString("ar-EG") + " دومين")}</div>` : "");
}
// another page or search: the list part only
async function more() { const my = ++seq; try { const r = await call(); if (my !== seq) return; d = r; page = d.page || 1; list(); } catch (x) { toast(x.message, true); } }
window.SbDomains = {
  async open(root, t) {
    toast = t;
    if (!box) {
      box = D.createElement("div");
      box.addEventListener("input", e => { if (e.target.id !== "cfQ") return; const v = e.target.value.trim(); clearTimeout(qT); qT = setTimeout(() => { q = v; page = 1; more(); }, 350); });
      box.addEventListener("click", e => { const p = e.target.closest("#cfList [data-pg]"); if (!p || p.disabled) return; page = +p.dataset.pg; more(); const t = box.querySelector("#cfQ"); if (t && t.getBoundingClientRect().top < 0) t.scrollIntoView({ behavior: "smooth", block: "start" }); });
      box.addEventListener("click", async e => { const b = e.target.closest("[data-cf]"); if (!b) return; const a = b.dataset.cf; if (a === "clear" && !(await sbConfirm("الدومينات المربوطة هتفضل شغالة، بس مش هنقدر نضيف أو نشيّك.", { title: "تمسح مفتاح Cloudflare؟", ok: "امسحه", no: "سيبه", danger: true }))) return; b.disabled = true; const v = i => D.getElementById(i).value.trim(); try { seq++; d = await call(a === "save" ? { a, token: v("cfT"), zone: v("cfZ"), target: v("cfC") } : { a }); test = a === "test" ? d.result : null; draw(); toast(a === "test" ? (test.ok ? "Cloudflare ردّت ✅" : "Cloudflare مارّدتش") : "اتحفظ ✅", a === "test" && !test.ok); } catch (x) { b.disabled = false; toast(x.message, true); } });
    }
    if (box.parentNode !== root.parentNode) root.parentNode.insertBefore(box, root.nextSibling);
    try { const my = ++seq, r = await call(); if (my === seq) { d = r; draw(); } } catch (x) { box.innerHTML = `<div class="card hint">${esc(x.message)}</div>`; }
  }
};
})();
