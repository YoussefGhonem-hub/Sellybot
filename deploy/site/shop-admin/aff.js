/* «متجري» «المسوّقين» (ShopAff.cs): people who market the store for a commission. Each one has a link (?aff=code on any page of the
   store) and a private page of their own orders and commission. The commission counts when the order is delivered and goes when it's
   cancelled or returned; the owner pays them himself and writes it down here. Also a card on each order: who brought it (SB.affCard). */
(() => {
"use strict";
const SB = window.SbShop, V = SB.v, A = SB.acts, { esc, fmt, mny, num, ico, fld, run, say, post, get, pane, sure, plural } = SB, D = document;
const css = D.createElement("style"); css.textContent = ".af-lk{display:flex;gap:8px;align-items:center}.af-lk input{flex:1;min-width:0;width:auto;direction:ltr;text-align:left}.af-rw small{display:block;color:var(--muted);font-size:12.5px}.af-ex{background:var(--soft);border:1px dashed var(--line);border-radius:12px;padding:10px 12px;font-size:13.5px;margin:4px 0 0}.af-pk{display:flex;gap:8px;flex-wrap:wrap;align-items:center}.af-pk select{flex:1;min-width:160px}"; D.head.appendChild(css);
const ST = { pending: ["مستني يتسلّم", "y"], earned: ["العمولة اتحسبت", "ok"], void: ["اتلغى أو رجع", "g"] };
const pill = s => { const x = ST[s] || [s, "g"]; return `<span class="sm-pill ${x[1]}">${x[0]}</span>`; };
const rule = (k, v) => k === "amt" ? mny(v) + " على كل أوردر" : fmt(v) + "% من المنتجات";
let T = null, lp = 0, dirty = false;
const ten = (l, p) => l.slice(p * 10, p * 10 + 10), pages = l => Math.ceil(l.length / 10);
const pg = (cur, l, act, unit) => l.length > 10 ? `<div class="sm-pg">${SB.pgNav(cur, pages(l), act, SB.pgFrom(cur, 10, l.length) + " " + unit)}</div>` : "";
const lkRow = (id, v, t) => `<div class="sm-f"><label for="${id}">${t}</label><div class="af-lk"><input id="${id}" type="text" readonly value="${esc(v)}"><button type="button" class="btn ghost sm" data-do="copy:${encodeURIComponent(v)}">${ico("copy")} انسخ</button></div></div>`;

/* the tab, after «الهدايا والنقط» (the row above the page, on a phone) */
const open0 = SB.open; SB.open = (el, ctx) => { const p = open0(el, ctx); const nav = el.querySelector(".sm-nav"); if (nav && !nav.querySelector('[data-v="aff"]')) { const after = nav.querySelector('[data-v="rew"]') || nav.querySelector('[data-v="offers"]'), b = D.createElement("button"); b.type = "button"; b.dataset.v = "aff"; b.dataset.do = "tab:aff"; b.innerHTML = '<span aria-hidden="true">🤝</span> المسوّقين'; if (after) after.after(b); else nav.appendChild(b); } return p; };

function draw() {
  const body = SB.body(); if (!body || SB.view() !== "aff") return;
  const s = T.set, m = T.sum, l = T.list, n = pages(l); lp = Math.min(Math.max(0, n - 1), lp);
  body.innerHTML = `<form class="sm-form" data-form onsubmit="return false">
    <section class="card"><h3>🤝 المسوّقين</h3><p class="sub">ناس بتسوّق منتجاتك بعمولة. كل مسوّق ليه لينك خاص (ينفع على أي صفحة في متجرك)، وأي حد يطلب منه بيتحسب عليه. العمولة على المنتجات بعد الخصم (من غير الشحن)، وبتتحسب لما الأوردر يتسلّم بس، ولو اتلغى أو رجع بتتشال. الفلوس بينك وبينه: انت بتدفعله وتسجّل اللي دفعته هنا، وهو بيشوف أوردراته وعمولته في صفحة خاصة بيه من غير أسماء ولا أرقام الزباين.</p>
      ${SB.tog("on", s.on, "المسوّقين في متجري", s.on ? "شغال: اللينكات بتتحسب" : "مقفول: اللينكات مش بتتحسب وصفحات المسوّقين واقفة")}
      <div class="sm-3"><div class="sm-f"><label>عمولة المتجر</label>${SB.sel("kind", [["pct", "نسبة من المنتجات %"], ["amt", "مبلغ ثابت على كل أوردر"]], s.kind)}</div>${fld("value", s.kind === "amt" ? "المبلغ" : "النسبة", s.value, { mode: "decimal", suf: s.kind === "amt" ? "ج" : "%", x: "data-n" })}${fld("days", "اللينك بيتحسب لمدة", s.days, { mode: "numeric", suf: "يوم", x: "data-n", hint: "من أول ما الزبون يفتح اللينك" })}</div>
      <p class="af-ex" id="afEx"></p>
      <div class="row"><button type="button" class="btn" data-do="afSet">احفظ</button><span class="sm-hint" id="afDirty" ${dirty ? "" : "hidden"}>فيه تعديلات ماتحفظتش</span></div></section>
    <section class="card"><h3>الحساب</h3><div class="sm-nums"><div><small>مسوّقين</small><b>${fmt(m.affs)}</b><i>${fmt(m.clicks)} زيارة من لينكاتهم</i></div><div><small>أوردرات جت منهم</small><b>${fmt(m.orders)}</b><i>${fmt(m.done)} اتسلّم · ${fmt(m.wait)} لسه</i></div><div><small>مبيعات المنتجات</small><b>${mny(m.sales)}</b></div>
      <div><small>عمولة اتحسبت</small><b>${mny(m.earned)}</b><i>وجاية ${mny(m.pending)} لما الباقي يتسلّم</i></div><div><small>دفعتلهم</small><b>${mny(m.paid)}</b></div><div><small>الباقي عليك</small><b>${mny(m.due)}</b></div></div></section>
    <section class="card"><div class="row"><h3>المسوّقين</h3><span class="space"></span><button type="button" class="btn sm" data-do="afNew" ${l.length >= T.max ? "disabled" : ""}>${ico("plus")} ضيف مسوّق</button></div>
      ${s.on ? "" : '<p class="sm-hint">ينفع تضيفهم دلوقتي، بس اللينكات مش هتتحسب غير لما تشغّل «المسوّقين في متجري».</p>'}
      <div class="af-list">${list()}</div></section></form>`;
  const f = body.querySelector("[data-form]"), mark = () => { dirty = true; const e = D.getElementById("afDirty"); if (e) e.hidden = false; ex(); };
  f.addEventListener("input", mark); f.addEventListener("change", e => { if (e.target.dataset.k === "kind") { keep(); draw(); return; } mark(); }); ex();
}
function list() {
  const l = T.list; if (!l.length) return '<div class="sm-empty"><span aria-hidden="true">🤝</span><p>لسه مفيش مسوّقين. ضيف أول واحد، وابعتله لينكه على واتساب.</p></div>';
  return `<div class="sm-list">${ten(l, lp).map(a => `<button type="button" class="sm-row af-rw ${a.st === "active" ? "" : "dim"}" data-do="afOne:${a.id}"><span class="sm-av" aria-hidden="true">${esc(a.name.trim().charAt(0))}</span><span class="grow"><b>${esc(a.name)} ${a.st === "active" ? "" : '<span class="sm-pill g">موقوف</span>'}</b><small><bdi dir="ltr">${esc(a.code)}</bdi> · ${esc(a.rule)}${a.phone ? ` · <bdi dir="ltr">${esc(a.phone)}</bdi>` : ""}</small><small>${fmt(a.clicks)} زيارة · ${plural(a.orders, "أوردر واحد", "أوردرين", "أوردرات", "أوردر")}</small></span><span class="sm-pr"><b>${mny(a.due)}</b><small>الباقي ليه</small></span></button>`).join("")}</div>${pg(lp, l, "afLp", "مسوّق")}`;
}
const keep = () => { const b = SB.body(); if (!b) return; const d = SB.read(b.querySelector("[data-form]")); Object.assign(T.set, { on: !!d.on, kind: d.kind, value: d.value, days: d.days }); };
function ex() {
  const e = D.getElementById("afEx"); if (!e) return; const d = SB.read(SB.body().querySelector("[data-form]")), v = num(d.value) || 0, days = num(d.days) || 30;
  const c = d.kind === "amt" ? Math.min(v, 900) : Math.round(900 * v) / 100;
  e.textContent = `مثال: زبون فتح لينك مسوّق، وطلب خلال ${fmt(days)} يوم منتجات بـ ${mny(1000)} عليها خصم ${mny(100)} وشحن ${mny(50)}. العمولة على ${mny(900)} = ${mny(c)}، وبتتحسب لما الأوردر يتسلّم.`;
}

/* ---------- one marketer ---------- */
async function one(id) {
  let a; try { a = await get("aff-one", { id }); } catch (e) { return say(e.message, true); }
  let sp = 0, pp = 0;
  const sales = () => a.sales.length ? `<div class="sm-list">${ten(a.sales, sp).map(x => `<button type="button" class="sm-row" data-do="afOrd:${x.order}"><span class="grow"><b>أوردر <bdi dir="ltr">#${x.no}</bdi>${x.how === "hand" ? " · حطّيته بإيدك" : ""}</b><small>${SB.day(x.at)}${x.st === "void" ? "" : " · منتجات " + mny(x.base)}</small></span><span class="sm-pr"><b>${x.st === "void" ? "—" : mny(x.amt)}</b>${pill(x.st)}</span></button>`).join("")}</div>${pg(sp, a.sales, "afSp", "أوردر")}` : '<p class="sm-hint">لسه مفيش أوردرات من لينكه.</p>';
  const pays = () => a.pays.length ? `<div class="sm-list">${ten(a.pays, pp).map(x => `<div class="sm-row"><span class="grow"><b>${mny(x.amt)}</b><small>${SB.day(x.at)}${x.note ? " · " + esc(x.note) : ""}</small></span><button type="button" class="sm-ic" data-do="afPayDel:${x.id}" aria-label="امسح الدفعة">${ico("bin")}</button></div>`).join("")}</div>${pg(pp, a.pays, "afPp", "دفعة")}` : '<p class="sm-hint">لسه ماسجّلتش دفعات.</p>';
  const wa = () => a.phone ? "https://wa.me/2" + a.phone.replace(/\D/g, "") + "?text=" + encodeURIComponent(a.wa) : "https://wa.me/?text=" + encodeURIComponent(a.wa);
  const p = pane({
    title: () => `${esc(a.name)} ${a.st === "active" ? "" : '<span class="sm-pill g">موقوف</span>'}`, cls: "full",
    html: () => `<div class="sm-od"><div class="sm-od-a">
      <section class="card"><div class="sm-nums"><div><small>زيارات من لينكه</small><b>${fmt(a.clicks)}</b></div><div><small>أوردرات</small><b>${fmt(a.orders)}</b><i>${fmt(a.done)} اتسلّم · ${fmt(a.wait)} لسه</i></div><div><small>مبيعات المنتجات</small><b>${mny(a.sales.reduce((s, x) => s + (x.st === "void" ? 0 : x.base), 0))}</b></div><div><small>عمولة اتحسبت</small><b>${mny(a.earned)}</b><i>وجاية ${mny(a.pending)}</i></div><div><small>دفعتله</small><b>${mny(a.paid)}</b></div><div><small>الباقي ليه</small><b>${mny(a.due)}</b></div></div></section>
      <section class="card"><h3>أوردراته</h3><div class="af-sales">${sales()}</div></section>
      <section class="card"><div class="row"><h3>اللي دفعتهوله</h3><span class="space"></span><button type="button" class="btn sm" data-do="afPay" ${a.due > 0 ? "" : "disabled"}>${ico("plus")} سجّل دفعة</button></div><div class="af-pays">${pays()}</div></section>
    </div><aside class="sm-od-b">
      <section class="card"><h3>عمولته</h3><p><b>${esc(a.rule)}</b>${a.kind ? "" : '<br><small class="sm-hint">زي عمولة المتجر</small>'}</p>${a.phone ? `<p dir="ltr" class="sm-ph">${esc(a.phone)}</p>` : ""}${a.note ? `<p class="sm-hint">${esc(a.note)}</p>` : ""}
        <div class="row"><a class="btn sm" href="${esc(wa())}" target="_blank" rel="noopener">ابعتله على واتساب</a><button type="button" class="btn ghost sm" data-do="afEdit">${ico("pen")} عدّل</button></div></section>
      <section class="card">${lkRow("afL1", a.link, "لينكه للزباين")}<p class="sm-hint">ينفع يحط <bdi dir="ltr">?aff=${esc(a.code)}</bdi> في آخر لينك أي منتج.</p>${lkRow("afL2", a.page, "صفحته (أوردراته وعمولته)")}<p class="sm-hint">الصفحة دي ليه بس. لو اتبعتت لحد تاني، اعمله لينك جديد والقديم يقف.</p><button type="button" class="btn ghost sm" data-do="afTok">لينك صفحة جديد</button></section>
      <section class="card"><div class="row">${a.st === "active" ? '<button type="button" class="btn ghost sm" data-do="afStop:1">وقّفه</button>' : '<button type="button" class="btn ghost sm" data-do="afStop:0">رجّعه</button>'}${a.orders || a.pays.length ? "" : '<button type="button" class="btn ghost sm danger" data-do="afDel">امسحه</button>'}</div><p class="sm-hint">الموقوف لينكه مش بيتحسب، بس أوردراته اللي فاتت وعمولتها بتفضل.</p></section>
    </aside></div>`,
    closed: () => { if (SB.view() === "aff") V.aff.open(SB.body()); },
    acts: {
      afSp: d => { sp = Math.max(0, sp + +d); const e = p.el.querySelector(".af-sales"); if (e) e.innerHTML = sales(); },
      afPp: d => { pp = Math.max(0, pp + +d); const e = p.el.querySelector(".af-pays"); if (e) e.innerHTML = pays(); },
      afOrd: id => SB.openOrder(+id),
      afEdit: () => edit(a, r => { a = r; p.draw(); }),
      afPay: () => payPane(a, r => { a = r; p.draw(); }),
      afPayDel: async (id, b) => { if (await sure("تمسح الدفعة دي؟ المبلغ هيرجع في «الباقي ليه».", "امسحها")) run(b, async () => { a = (await post("aff-pay-del", { id: a.id, pay: +id })).one; p.draw(); say("اتمسحت"); }); },
      afStop: async (v, b) => { if (v === "1" && !await sure(`توقّف ${esc(a.name)}؟ لينكه مش هيتحسب لحد ما ترجّعه، وأوردراته اللي فاتت بتفضل.`, "وقّفه")) return; run(b, async () => { a = (await post("aff-stop", { id: a.id, stop: v === "1" })).one; p.draw(); say(v === "1" ? "اتوقف" : "رجع ✅"); }); },
      afTok: async b => { if (await sure("تعمل لينك صفحة جديد؟ القديم هيقف، ولازم تبعتله الجديد.", "اعمل لينك جديد", { danger: false })) run(b, async () => { a = (await post("aff-token", { id: a.id })).one; p.draw(); say("اتعمل لينك جديد ✅ ابعتهوله."); }); },
      afDel: async b => { if (await sure(`تمسح ${esc(a.name)}؟`, "امسحه")) run(b, async () => { T = (await post("aff-del", { id: a.id })).tab; p.close(true); draw(); say("اتمسح"); }); }
    }
  });
}
function edit(a, done) {
  a = a || { id: 0, name: "", phone: "", code: "", kind: "", value: null, note: "" }; let kind = a.kind || "";
  const p = pane({ title: a.id ? "عدّل " + esc(a.name) : "مسوّق جديد", cls: "small", html: () => `<div class="sm-form">${fld("name", "الاسم", a.name, { max: 80, must: true, x: "autofocus" })}${fld("phone", "موبايل المسوّق", a.phone, { mode: "tel", dir: "ltr", ph: "01001234567", hint: "عشان تبعتله على واتساب، وعشان أوردر بنفس رقمه مايتحسبش عمولة." })}
      ${fld("code", "الكود في اللينك", a.code, { dir: "ltr", max: 16, hint: "حروف وأرقام إنجليزي، زي AHMED أو SARA10. فاضي = كود لوحده." + (a.id ? " لو غيّرته اللينك القديم يقف." : "") })}
      <div class="sm-f"><label>عمولته</label>${SB.sel("kind", [["", "زي عمولة المتجر (" + rule(T.set.kind, T.set.value) + ")"], ["pct", "نسبة خاصة بيه %"], ["amt", "مبلغ ثابت خاص بيه"]], kind, 'data-ch="afK"')}</div>
      ${kind ? fld("value", kind === "amt" ? "المبلغ على كل أوردر" : "النسبة من المنتجات", a.value == null ? "" : a.value, { mode: "decimal", suf: kind === "amt" ? "ج" : "%", x: "data-n", must: true }) : ""}
      ${fld("note", "ملاحظة ليك", a.note, { max: 200, hint: "محدش بيشوفها غيرك، زي: بيسوّق على تيك توك." })}</div>`,
    foot: () => `<button type="button" class="btn" data-do="go">${a.id ? "احفظ" : "ضيفه"}</button><button type="button" class="btn ghost" data-do="paneClose">إلغاء</button>`,
    ch: { afK: v => { Object.assign(a, SB.read(p.el)); kind = v; p.draw(); } },
    acts: { go: b => run(b, async () => { const d = SB.read(p.el); const r = await post("aff-save", { id: a.id, name: d.name, phone: d.phone, code: d.code, kind, value: kind ? d.value : null, note: d.note }); T = r.tab; p.close(true); if (done) done(await get("aff-one", { id: r.id })); else { draw(); one(r.id); } say(a.id ? "اتحفظ ✅" : "اتضاف ✅ ابعتله لينكه على واتساب."); }) }
  });
}
function payPane(a, done) {
  const p = pane({ title: "دفعة لـ " + esc(a.name), cls: "small", html: () => `<div class="sm-form">${fld("amount", "المبلغ اللي دفعته", a.due, { mode: "decimal", suf: "ج", x: "data-n autofocus", must: true, hint: "الباقي ليه دلوقتي " + mny(a.due) })}${fld("note", "ملاحظة", "", { max: 200, ph: "فودافون كاش، إنستاباي، كاش..." })}</div>`,
    foot: () => '<button type="button" class="btn" data-do="go">سجّلها</button><button type="button" class="btn ghost" data-do="paneClose">إلغاء</button>',
    acts: { go: b => run(b, async () => { const d = SB.read(p.el); const r = await post("aff-pay", { id: a.id, amount: d.amount, note: d.note }); p.close(true); done(r.one); say("اتسجّلت ✅"); }) } });
}

V.aff = {
  async open(body) { T = await get("aff"); if (SB.view() !== "aff") return; dirty = false; draw(body); },
  leave: async () => !dirty || (await sure("فيه تعديلات ماتحفظتش في عمولة المتجر. تسيبها؟", "سيبها") ? (dirty = false, true) : false),
  acts: {
    afSet: b => run(b, async () => { keep(); const s = T.set; if (!(num(s.value) > 0)) throw new Error("اكتب عمولة المتجر."); await post("settings", { settings: { aff: { on: s.on, kind: s.kind, value: num(s.value), days: num(s.days) || 30 } } }); dirty = false; say("اتحفظ ✅"); T = await get("aff"); draw(); }),
    afNew: () => edit(), afOne: id => one(+id),
    afLp: d => { lp = Math.max(0, lp + +d); const e = SB.body().querySelector(".af-list"); if (!e) return; e.innerHTML = list(); if (e.getBoundingClientRect().top < 0) e.scrollIntoView({ behavior: "smooth", block: "start" }); }
  }
};

/* ---------- on an order: who brought it ---------- */
let cur = null;
SB.affCard = (o, again) => {
  const f = o.aff; if (!f) return ""; cur = { o, again }; const c = f.cur;
  return `<section class="card af-card"><div class="row"><h3>🤝 المسوّق</h3><span class="space"></span>${c ? `<b>${esc(c.name)}</b>` : '<span class="sm-hint">مفيش</span>'}</div>
    ${c ? `<p class="sm-hint">${c.how === "hand" ? "إنت حطّيته" : "جه من لينكه"} · ${esc(c.rule)} · العمولة ${c.st === "void" ? "اتشالت" : mny(c.amt) + (c.st === "earned" ? " (اتحسبت)" : " لما يتسلّم")}</p>` : ""}
    ${f.on && f.list.length ? `<div class="af-pk"><select data-k="affPick" aria-label="المسوّق">${[["0", "مفيش مسوّق"], ...f.list.map(x => [String(x.id), x.name + " (" + x.code + ")"])].map(x => `<option value="${esc(x[0])}"${String(c ? c.id : 0) === x[0] ? " selected" : ""}>${esc(x[1])}</option>`).join("")}</select><button type="button" class="btn ghost sm" data-do="affSet">احفظ</button></div>
    <p class="sm-hint">لو الأوردر جه عن طريق مسوّق بس من غير لينكه (واتساب أو تليفون)، اختاره هنا.</p>` : ""}</section>`;
};
A.affSet = b => run(b, async () => { const c = cur, s = b.closest(".af-card").querySelector('[data-k="affPick"]'); await post("aff-order", { order: c.o.id, id: +s.value }); await c.again(); say("اتحفظ ✅"); });
})();
