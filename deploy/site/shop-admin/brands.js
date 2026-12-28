/* The merchant's stores in the dashboard's account menu (api/brands.ashx, ShopBrands.cs): switching between them and «متجر جديد».
   And where the owner sees them (the user, 2026-12-28: «بعد ما يعمل لوجين تظهرله بوب اب يختار هيخش بأنهي متجر، وفي الناف بار "ادخل
   بالمتجر التاني"، وفي صفحة متجري switch يبدل بالمتجر، ولو يوزر جديد زرار اعمل متجر تاني»): the top bar's button (#sbSwitch), the
   picker after signing in (sessionStorage "sbPick", set by the sign-in form), and «متجري»'s bar (#sbShopBar). Switching keeps the page
   that's open, so the WhatsApp or Messenger page shows the other store's own link.
   Loaded by dashboard.html at start; it waits until the account button shows (signed in), then asks the server. Draws nothing for a
   merchant with one store while the admin hasn't turned «متجر جديد» on. */
(() => {
"use strict";
const D = document, box = D.getElementById("sbBrands"), acct = D.getElementById("acct"); if (!box || !acct) return;
const esc = s => String(s == null ? "" : s).replace(/[&<>"']/g, c => "&#" + c.charCodeAt(0) + ";");
const ask = async (b) => { const r = await fetch("api/brands.ashx", { method: b ? "POST" : "GET", credentials: "same-origin", headers: { "X-Requested-With": "fetch", "Content-Type": "application/json" }, body: b ? JSON.stringify(b) : undefined }); let d = null; try { d = await r.json(); } catch (e) { } if (!r.ok) throw new Error(d && d.message || "حصلت مشكلة، جرّب تاني."); return d; };
const css = D.createElement("style"); css.textContent = `#sbBrands:empty{display:none}#sbBrands .bh{display:block;padding:6px 12px 2px;font-size:12px;color:var(--muted)}#sbBrands button.cur{font-weight:600}#sbBrands button i{font-style:normal;color:var(--ok);margin-inline-start:6px}
.sbb-ov{position:fixed;inset:0;z-index:90;background:rgba(20,12,6,.45);display:grid;place-items:center;padding:16px}.sbb-c{background:var(--card);color:var(--ink);border:1px solid var(--line);border-radius:18px;box-shadow:var(--lift);width:min(460px,100%);max-height:calc(100vh - 32px);overflow:auto;padding:20px}
.sbb-c h2{margin:0 0 6px;font-size:18px}.sbb-c p{margin:0 0 10px;font-size:14px;color:var(--muted)}.sbb-c .warn{color:var(--ink);background:var(--soft);border:1px solid var(--line);border-radius:12px;padding:10px 12px}.sbb-c .row{margin-top:14px}
.sbb-note{display:flex;gap:10px;align-items:center;flex-wrap:wrap;margin:0 0 16px;padding:12px 14px;border-radius:14px;border:1px solid var(--line);background:var(--card);box-shadow:var(--shadow);font-size:14px}.sbb-note b{flex:1;min-width:200px;font-weight:500}`;
D.head.appendChild(css);
const css2 = D.createElement("style"); css2.textContent = `.sw-btn{display:inline-flex;align-items:center;gap:6px;max-width:230px;padding:7px 12px;border:1px solid var(--line);border-radius:999px;background:var(--card);color:var(--ink);font:inherit;font-size:13.5px;font-weight:600;cursor:pointer;white-space:nowrap}.sw-btn .t{overflow:hidden;text-overflow:ellipsis}.sw-btn svg{width:17px;height:17px;flex:none}.sw-btn:hover{border-color:var(--brand)}.sw-btn:focus-visible{outline:2px solid var(--brand);outline-offset:2px}@media (max-width:700px){.sw-btn{padding:8px}.sw-btn .t{display:none}}@media (max-width:480px){body:has(#sbSwitch:not([hidden])) .nav-in > .logo b{display:none}}
.sbb-pk{display:grid;gap:8px;margin:4px 0 12px}.sbb-pk button{display:flex;align-items:center;gap:12px;width:100%;padding:12px 14px;border:1px solid var(--line);border-radius:14px;background:var(--card);color:var(--ink);font:inherit;text-align:start;cursor:pointer}.sbb-pk button:hover,.sbb-pk button:focus-visible{border-color:var(--brand)}.sbb-pk button.cur{border-color:var(--brand);background:var(--soft)}.sbb-pk .av{display:grid;place-items:center;width:38px;height:38px;border-radius:50%;background:var(--brand);color:#fff;font-weight:700;flex:none}.sbb-pk .nm{display:flex;flex-direction:column;gap:2px}.sbb-pk small{color:var(--muted);font-size:12.5px}
#sbShopBar{display:flex;flex-wrap:wrap;align-items:center;gap:8px 12px;margin:0 0 16px;padding:10px 14px;border:1px solid var(--line);border-radius:14px;background:var(--card);box-shadow:var(--shadow);font-size:14px}#sbShopBar[hidden]{display:none}#sbShopBar .bt{flex:1;min-width:180px}.sbb-seg{display:inline-flex;flex-wrap:wrap;gap:4px;padding:3px;border:1px solid var(--line);border-radius:999px;background:var(--soft)}.sbb-seg button{padding:6px 14px;border:0;border-radius:999px;background:none;color:var(--ink);font:inherit;font-size:13.5px;cursor:pointer}.sbb-seg button[aria-pressed="true"]{background:var(--brand);color:#fff;font-weight:600;cursor:default}.sbb-seg button:focus-visible{outline:2px solid var(--brand);outline-offset:1px}#sbShopBar .lk{border:0;background:none;color:var(--brand);font:inherit;font-weight:600;cursor:pointer}#sbShopBar .x{border:0;background:none;color:var(--muted);font-size:18px;line-height:1;cursor:pointer;padding:2px 4px}`;
D.head.appendChild(css2);
const sw = D.getElementById("sbSwitch"), bar = D.getElementById("sbShopBar");
const SWI = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 4 3 8l4 4"/><path d="M3 8h13a4 4 0 0 1 4 4"/><path d="m17 20 4-4-4-4"/><path d="M21 16H8a4 4 0 0 1-4-4"/></svg>';
// to another store of the group, on the page that's open now (its hash), so every page shows that store's own things
const go = async (id, el) => { if (el) el.disabled = true; try { await ask({ a: "switch", id }); location.reload(); } catch (err) { if (el) el.disabled = false; say(err.message); } };
let S = null;
const say = t => { let e = D.getElementById("sbbToast"); if (!e) { e = D.createElement("div"); e.id = "sbbToast"; e.className = "toast"; e.setAttribute("role", "status"); D.body.appendChild(e); } e.textContent = t; e.classList.add("show"); clearTimeout(say.t); say.t = setTimeout(() => e.classList.remove("show"), 4000); };

function draw() {
  if (!S) { box.innerHTML = ""; return; } const l = S.list, many = l.length > 1;
  box.innerHTML = (many || S.on ? '<div class="sep"></div>' : "") + (many ? '<span class="bh">متاجرك</span>' + l.map(x => `<button type="button" data-sw="${x.id}" class="${x.current ? "cur" : ""}">🏪 ${esc(x.name)}${x.current ? '<i aria-label="المتجر المفتوح">✓</i>' : ""}</button>`).join("") : "")
    + (S.canAdd ? '<button type="button" data-new>➕ متجر جديد من نفس حسابك</button>' : S.on && l.length >= S.max ? `<span class="bh">عندك ${S.max} متاجر، ده الحد.</span>` : "");
  const cur = l.find(x => x.current), note = D.getElementById("sbbNote"), view = D.getElementById("appView");
  // one plan for the account (ShopBrands.Ride): a second store says so only when that plan or trial is over, and sends the owner to the main store
  const main = l.find(x => x.main);
  if (S.linked && cur && main && S.mainLocked) {
    if (!note && view) { const n = D.createElement("div"); n.id = "sbbNote"; n.className = "sbb-note"; n.innerHTML = `<span aria-hidden="true">🏪</span><b>«${esc(cur.name)}» ماشي على باقة متجرك «${esc(main.name)}»، و${main.plan ? "الباقة خلصت" : "التجربة خلصت"}، فالمساعد واقف في المتجرين. الاشتراك والتجديد من «${esc(main.name)}».</b><button type="button" class="btn sm">روح لـ «${esc(main.name)}»</button>`; n.querySelector("button").onclick = async ev => { ev.target.disabled = true; try { await ask({ a: "switch", id: main.id }); location.href = "dashboard.html#plan"; } catch (err) { ev.target.disabled = false; say(err.message); } }; view.prepend(n); }
  } else if (note) note.remove();
  // the top bar: «ادخل بـ «الوكالة»» with two stores, «غيّر المتجر» with more (the picker)
  if (sw) {
    const others = l.filter(x => !x.current), one = others.length === 1 ? others[0] : null;
    sw.hidden = !many;
    if (many) { sw.title = one ? `ادخل بمتجر «${one.name}»` : "غيّر المتجر"; sw.setAttribute("aria-label", sw.title); sw.innerHTML = `${SWI}<span class="t">${one ? `ادخل بـ «${esc(one.name)}»` : "غيّر المتجر"}</span>`; sw.onclick = () => one ? go(one.id, sw) : pick(); }
  }
  // «متجري»: which store this is and a switch between them; one store: «اعمل متجر تاني» (closeable)
  if (bar) {
    let shut = false; try { shut = localStorage.getItem("sbb-new-x") === "1"; } catch (e) { }
    if (many) bar.innerHTML = `<span aria-hidden="true">🏪</span><b class="bt">انت في «${esc(cur ? cur.name : "")}»</b><div class="sbb-seg" role="group" aria-label="متاجرك">${l.map(x => `<button type="button" data-bsw="${x.id}" aria-pressed="${!!x.current}">${esc(x.name)}</button>`).join("")}</div>${S.canAdd ? '<button type="button" class="lk" data-bnew>➕ متجر تاني</button>' : ""}`;
    else if (S.canAdd && !shut) bar.innerHTML = `<span aria-hidden="true">🏪</span><span class="bt">عندك نشاط تاني؟ اعمله متجر لوحده من نفس حسابك، بمنتجاته ومساعده وأرقامه، وتتنقل بينهم من فوق.</span><button type="button" class="btn sm" data-bnew>➕ اعمل متجر تاني</button><button type="button" class="x" data-bx aria-label="إخفاء">×</button>`;
    bar.hidden = !(many || (S.canAdd && !shut)); if (bar.hidden) bar.innerHTML = "";
  }
}

// «هتدخل بأنهي متجر؟»: after signing in to an account with more than one store, and from the top bar with three or more
function pick(first) {
  if (!S) return;
  const o = D.createElement("div"); o.className = "sbb-ov";
  o.innerHTML = `<div class="sbb-c" role="dialog" aria-modal="true" aria-labelledby="sbbPT"><h2 id="sbbPT">هتدخل بأنهي متجر؟</h2><p>${first ? "حسابك فيه أكتر من متجر، وكل متجر ليه منتجاته وأوردراته ومساعده وربط الواتساب والفيسبوك بتاعه." : "كل الصفحات بتتغيّر للمتجر اللي تختاره."}</p>
    <div class="sbb-pk">${S.list.map(x => `<button type="button" data-pk="${x.id}" class="${x.current ? "cur" : ""}"><span class="av" aria-hidden="true">${esc((x.name || "?").trim().charAt(0))}</span><span class="nm"><b>${esc(x.name)}</b><small>${x.current ? "انت فيه دلوقتي" : x.main ? "المتجر الأساسي" : "متجر تاني من نفس الحساب"}</small></span></button>`).join("")}</div>
    ${S.canAdd ? '<button type="button" class="btn ghost" data-pknew>➕ متجر جديد من نفس حسابك</button>' : ""}</div>`;
  const close = () => { o.remove(); D.removeEventListener("keydown", key, true); }, key = ev => { if (ev.key === "Escape") close(); };
  o.addEventListener("click", ev => {
    const b = ev.target.closest("[data-pk]");
    if (b) { const x = S.list.find(y => y.id === +b.dataset.pk); if (!x || x.current) close(); else go(x.id, b); return; }
    if (ev.target.closest("[data-pknew]")) { close(); open(); return; }
    if (ev.target === o) close();
  });
  D.addEventListener("keydown", key, true); D.body.appendChild(o); (o.querySelector(".sbb-pk .cur") || o.querySelector(".sbb-pk button")).focus();
}
if (bar) bar.addEventListener("click", e => {
  const b = e.target.closest("[data-bsw]");
  if (b) { const x = S && S.list.find(y => y.id === +b.dataset.bsw); if (x && !x.current) go(x.id, b); return; }
  if (e.target.closest("[data-bnew]")) { open(); return; }
  if (e.target.closest("[data-bx]")) { try { localStorage.setItem("sbb-new-x", "1"); } catch (err) { } draw(); }
});

box.addEventListener("click", async e => {
  const sw = e.target.closest("[data-sw]"), nw = e.target.closest("[data-new]"); if (!sw && !nw) return; e.stopPropagation();
  if (sw) { const x = S.list.find(y => y.id === +sw.dataset.sw); if (!x || x.current) return; await go(x.id, sw); return; }
  D.getElementById("acctMenu").hidden = true; open();
});

function open() {
  const o = D.createElement("div"); o.className = "sbb-ov";
  o.innerHTML = `<form class="sbb-c" role="dialog" aria-modal="true" aria-labelledby="sbbT"><h2 id="sbbT">متجر جديد من نفس حسابك</h2><p>لو عندك براند تاني: متجر كامل لوحده، ليه المساعد والداتا والباقة بتوعه، ومتجر الإيجار لو حبيت. بتدخل بنفس إيميلك وباسوردك، وتنقل بين متاجرك من القايمة اللي فوق.</p>
    <label for="sbbN">اسم المتجر</label><input type="text" id="sbbN" maxlength="100" required autocomplete="off"><label for="sbbS">معرّف المتجر (إنجليزي)</label><input type="text" id="sbbS" maxlength="30" required dir="ltr" placeholder="my-brand" autocomplete="off" spellcheck="false" autocapitalize="off"><div class="hint">حروف إنجليزي صغيرة وأرقام وشرطة، من 3 لـ 30. ده اللي بيبان في لينك الشات.</div>
    <p class="warn" style="margin-top:12px">المتجر الجديد بيشتغل على باقة حسابك ورصيدها من غير اشتراك تاني، وردود المتجرين بتتحسب من نفس الرصيد. ليه بياناته ومساعده وقنواته لوحده.</p><div class="msg err" id="sbbM" role="alert"></div>
    <div class="row"><button class="btn" type="submit">افتح المتجر</button><button class="btn ghost" type="button" data-x>إلغاء</button></div></form>`;
  const close = () => { o.remove(); D.removeEventListener("keydown", key, true); }, key = ev => { if (ev.key === "Escape") close(); };
  o.addEventListener("click", ev => { if (ev.target === o || ev.target.closest("[data-x]")) close(); }); D.addEventListener("keydown", key, true);
  const sl = o.querySelector("#sbbS"); sl.oninput = () => { sl.value = sl.value.toLowerCase().replace(/[^a-z0-9-]/g, ""); };
  o.querySelector("form").onsubmit = async ev => { ev.preventDefault(); const b = o.querySelector("[type=submit]"); b.disabled = true; o.querySelector("#sbbM").textContent = "";
    try { await ask({ a: "new", name: o.querySelector("#sbbN").value, slug: sl.value }); location.hash = "shop"; location.reload(); }   /* the new store's «متجري», to fill it */ catch (err) { o.querySelector("#sbbM").textContent = err.message; b.disabled = false; } };
  D.body.appendChild(o); o.querySelector("#sbbN").focus();
}

async function load() {
  try { S = await ask(); } catch (e) { S = null; } draw();
  // just signed in (the sign-in form sets it): an account with more than one store picks one first
  let f = null; try { f = sessionStorage.getItem("sbPick"); sessionStorage.removeItem("sbPick"); } catch (e) { }
  if (f && S && S.list.length > 1) pick(true);
}
// signed in = the account button shows; signing in or out happens without a new page, so watch it
let shown = !acct.hidden; if (shown) load();
new MutationObserver(() => { if (!acct.hidden === shown) return; shown = !acct.hidden; if (shown) load(); else { S = null; draw(); } }).observe(acct, { attributes: true, attributeFilter: ["hidden"] });
})();
