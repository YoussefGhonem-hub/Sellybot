/* «متجري»: returns, reviews, customers, reports, the blog, payment and branches, the store's features, an order taken by phone */
(() => {
"use strict";
const SB = window.SbShop, V = SB.v, { esc, fmt, mny, num, ico, fld, run, say, post, get, pane, sure, plural } = SB, D = document;
const st = () => SB.state(), url = p => SB.src(p), big = p => SB.src(p, true), when = t => t ? SB.when(t * 1000) : "", day = t => t ? SB.day(t * 1000) : "";
const API = "api/shop.ashx?a=";
const stars = r => `<span class="sm-stars" role="img" aria-label="${r} من 5">${"★".repeat(r)}<i>${"★".repeat(5 - r)}</i></span>`;
const empty = (e, t) => `<div class="sm-empty"><span aria-hidden="true">${e}</span><p>${t}</p></div>`;
const chips = (name, list, v) => `<div class="sm-chips">${list.map(x => `<button type="button" class="${v === x[0] ? "on" : ""}" data-do="${name}:${x[0]}">${x[1]}${x[2] ? ` <b>${fmt(x[2])}</b>` : ""}</button>`).join("")}</div>`;
/* the lists here, 10 a page (the user, 2026-12-13): a page turned brings the list's top into view when it's above the screen (under the
   dashboard's bar); lists the page already has are sliced here (pgOf), the reviews and the customers come 10 a page from the server */
const toTop = el => { if (!el) return; const b = el.closest(".sm-p-b"), t = b ? b.getBoundingClientRect().top : parseFloat(getComputedStyle(el).getPropertyValue("--sm-top")) || 0, y = el.getBoundingClientRect().top - t - 8; if (y < 0) (b || window).scrollBy({ top: y, behavior: "smooth" }); };
const pgOf = (l, cur) => { const pages = Math.max(1, Math.ceil(l.length / 10)), c = Math.min(Math.max(0, cur), pages - 1); return { c, pages, list: l.slice(c * 10, c * 10 + 10) }; };
const pics = l => l.length ? `<div class="sm-pics">${l.map(p => `<a href="${esc(big(p))}" target="_blank" rel="noopener"><img src="${esc(url(p))}" alt="صورة من الزبون" loading="lazy"></a>`).join("")}</div>` : "";

/* ================= returns ================= */
const RS = { "new": ["جديد", "y"], approved: ["اتوافق عليه", "b"], rejected: ["اترفض", "g"], received: ["وصل", "b"], done: ["خلص", "ok"], cancelled: ["الزبون لغاه", "g"] };
let RF = "new", RL = null, RG = 0;   /* RG: the page of the list on screen */
V.returns = {
  async open(body, a) { if (typeof a === "string" && a && a !== RF) { RF = a; RG = 0; } RL = await get("returns", { st: RF === "back" ? "" : RF }); if (SB.view() === "returns") V.returns.draw(body); },
  draw(body) {
    const r = RL.reasons;
    const bk = RL.back || { list: [], n: 0, got30: 0, back30: 0 }, isB = RF === "back", rate = bk.got30 + bk.back30 ? Math.round(bk.back30 / (bk.got30 + bk.back30) * 100) : 0;
    const all = isB ? bk.list : RL.list, g = pgOf(all, RG); RG = g.c;
    const pg = g.pages > 1 ? `<div class="sm-pg">${SB.pgNav(g.c, g.pages, "rtPg", SB.pgFrom(g.c, 10, all.length) + (isB ? " أوردر" : " طلب"))}</div>` : "";
    body.innerHTML = `<section class="card"><h3>المرتجعات والاستبدال</h3><p class="sub">${isB ? "أوردرات الزبون مااستلمهاش: رجعت من شركة الشحن، أو إنت علّمت عليها «رجع». آخر 90 يوم." : `الزبون بيطلبها من حسابه أو من لينك طلبه، خلال ${fmt(st().settings.returnsDays || 14)} يوم من الاستلام. لما القطعة توصلك دوس «وصلتني» فالكمية ترجع.`}</p>${chips("rf", [["new", "جديدة", RL.waiting], ["approved", "اتوافق عليها"], ["received", "وصلت"], ["done", "خلصت"], ["", "الكل"], ["back", "📦 رجعت من الشحن", bk.n]], RF)}${isB ? (bk.back30 ? `<p class="sm-hint">آخر 30 يوم: رجع ${plural(bk.back30, "أوردر واحد", "أوردرين", "أوردرات", "أوردر")} من ${fmt(bk.got30 + bk.back30)} وصلوا للزباين (${fmt(rate)}٪).${rate >= 20 ? " النسبة عالية: جرّب تأكيد الطلب على الواتساب قبل الشحن، أو عربون، من «الإعدادات»." : ""}</p>` : "") + (bk.list.length ? `<div class="sm-rtl">${g.list.map(backRow).join("")}</div>` + pg : empty("📦", "مفيش أوردرات رجعت من الشحن في آخر 90 يوم 👌")) : RL.list.length ? `<div class="sm-rtl">${g.list.map(card).join("")}</div>` + pg : empty("↩️", RF === "new" ? "مفيش طلبات مستنية ردك." : "مفيش حاجة هنا.")}</section>${r.by.length ? `<section class="card"><h3>أسباب المرتجع</h3><p class="sub">آخر 90 يوم</p><div class="sm-2"><div>${bars(r.by)}</div><div><h4>أكتر منتجات بترجع</h4>${bars(r.prod)}</div></div></section>` : ""}`;
  },
  acts: {
    rf: v => { RF = typeof v === "string" ? v : ""; RG = 0; SB.show("returns"); }, order: id => SB.openOrder(+id),
    rtPg: d => { RG += +d; V.returns.draw(SB.body()); toTop(SB.body().querySelector(".sm-rtl")); },
    rdo: async (id, to, b) => {
      const r = RL.list.find(x => x.id === +id), sum = r.items.reduce((a, i) => a + num(i.t), 0);
      const p = pane({ title: to === "approved" ? "موافقة" : to === "rejected" ? "رفض الطلب" : to === "received" ? "القطعة وصلت" : "خلّص الطلب", cls: "small", html: () => `<div class="sm-form">${to === "received" ? SB.tog("restock", true, "رجّع الكمية للمخزون", "شيلها لو المنتج رجع تالف") + (r.kind === "return" ? fld("refund", "المبلغ اللي هترجعه للزبون", sum, { mode: "decimal", suf: "ج", x: "data-n" }) : "") : ""}${to === "received" ? "" : fld("note", to === "rejected" ? "سبب الرفض (الزبون هيشوفه)" : "رسالة للزبون", "", { area: 2, max: 300, ph: to === "approved" ? "مثلًا: المندوب هيعدّي عليك بكرة" : to === "done" ? "مثلًا: رجّعنالك الفلوس على إنستاباي" : "" })}${to === "received" ? "" : SB.tog("tell", true, "ابعتله على الواتساب")}</div>`, foot: () => `<button type="button" class="btn ${to === "rejected" ? "danger" : ""}" data-do="go">${to === "approved" ? "وافق" : to === "rejected" ? "ارفض" : to === "received" ? "وصلتني" : "خلص"}</button>`,
        acts: { go: x => run(x, async () => { const d = SB.read(p.el); RL = await post("return-do", { id: +id, st: to, f: RF, ...d }); p.close(true); V.returns.draw(SB.body()); say("اتحفظ ✅"); SB.reload().catch(() => { }); }) } });
    }
  }
};
/* «رجعت من الشحن» (ShopVisits.Back): coming = on its way back · back = came back, «وصلتني» not pressed · got = in the owner's hands */
const BW = { coming: ["راجع في الطريق", "b"], back: ["رجع، دوس «وصلتني» لما يوصلك", "y"], got: ["وصلك", "g"] };
const backRow = x => `<article class="sm-ret"><div class="row"><b>📦 أوردر <button type="button" class="sm-lnk" data-do="order:${x.id}">#${x.no}</button></b><span class="space"></span><span class="sm-pill ${BW[x.way][1]}">${BW[x.way][0]}</span></div><p class="sm-hint">${esc(x.name)} · <bdi dir="ltr">${esc(x.phone)}</bdi> · ${mny(x.total)}${x.carrier ? " · " + esc(x.carrier) : ""} · ${when(x.at)}</p>${x.why ? `<p><b>السبب:</b> ${esc(x.why)}</p>` : ""}<div class="row"><button type="button" class="btn sm${x.way === "back" ? "" : " ghost"}" data-do="order:${x.id}">افتح الأوردر</button>${SB.talk(x.phone)}</div></article>`;
const card = r => `<article class="sm-ret"><div class="row"><b>${r.kind === "exchange" ? "🔁 استبدال" : "↩️ استرجاع"} · أوردر <button type="button" class="sm-lnk" data-do="order:${r.order}">#${r.no}</button></b><span class="space"></span><span class="sm-pill ${RS[r.st][1]}">${RS[r.st][0]}</span></div><p class="sm-hint">${esc(r.name)} · <bdi dir="ltr">${esc(r.phone)}</bdi> · ${when(r.at)}</p>${r.items.map(i => `<div class="sm-ol"><span class="sm-th">${i.im ? `<img src="${esc(url(i.im))}" alt="">` : ico("img")}</span><div class="grow"><b>${esc(i.n)}</b><small>${[esc(i.o), "× " + fmt(i.q), i.toText ? "بدله: " + esc(i.toText) : ""].filter(Boolean).join(" · ")}</small></div><b>${mny(i.t)}</b></div>`).join("")}<p><b>السبب:</b> ${esc(r.why)}${r.note ? "<br>" + esc(r.note) : ""}</p>${pics(r.pics)}${r.reply ? `<p class="sm-hint">ردك: ${esc(r.reply)}</p>` : ""}${r.refund != null && r.kind === "return" ? `<p class="sm-hint">هيرجعله ${mny(r.refund)}${r.restocked ? "، والكمية رجعت" : ""}</p>` : ""}${SB.retCard ? SB.retCard(r) : ""}<div class="row">${r.st === "new" ? `<button type="button" class="btn sm" data-do="rdo:${r.id}:approved">وافق</button><button type="button" class="btn ghost sm" data-do="rdo:${r.id}:rejected">ارفض</button>` : ""}${r.st === "approved" ? `<button type="button" class="btn sm" data-do="rdo:${r.id}:received">وصلتني</button>` : ""}${r.st === "received" ? `<button type="button" class="btn sm" data-do="rdo:${r.id}:done">${r.kind === "exchange" ? "بعتّله البديل" : "رجّعت الفلوس"}</button>` : ""}${SB.retShip ? SB.retShip(r) : ""}${SB.talk(r.phone)}<a class="btn ghost sm" href="https://wa.me/2${esc(r.phone.replace(/\D/g, ""))}" target="_blank" rel="noopener">واتساب</a></div></article>`;
const bars = l => { const mx = Math.max(1, ...l.map(x => x[1])); return `<ul class="sm-bars">${l.map(x => `<li><span>${esc(x[0])}</span><i><b style="width:${Math.max(3, Math.round(x[1] / mx * 100))}%"></b></i><em>${fmt(x[1])}</em></li>`).join("")}</ul>`; };

/* ================= reviews ================= */
// every review waits for the owner (the user, 2026-11-30); from the order, WhatsApp, the product page, the review link, EasyOrders, Shopify or a file
const RSRC = { site: "من الطلب", wa: "واتساب", page: "صفحة المنتج", link: "لينك التقييم", eo: "إيزي أوردرز", shopify: "شوبيفاي", file: "ملف" };
let VF = { st: "", k: "", src: "", r: "", q: "", pg: 1 }, VL = null, VSel = new Set(), vT = 0;
/* an answer of the list: the server moves a page past the end back to the last one, and VF.pg follows it */
const vGot = r => { VL = r; if (r.page && r.page !== VF.pg) VF = { ...VF, pg: r.page }; };
const vLoad = async () => { const f = { ...VF }; const r = await get("reviews", f); if (JSON.stringify(f) !== JSON.stringify(VF)) return; vGot(r); VSel = new Set([...VSel].filter(id => r.list.some(x => x.id === id))); };
const vRow = r => `<article class="sm-ret sm-rv${r.st === "new" ? " y" : ""}"><div class="row"><label class="sm-ck"><input type="checkbox" data-ch="vsel:${r.id}"${VSel.has(r.id) ? " checked" : ""} aria-label="اختار التقييم"></label>${r.product ? `${r.im ? `<img class="sm-rvim" src="${esc(url(r.im))}" alt="" loading="lazy">` : ""}<b class="grow">${esc(r.pn)}</b>` : `<b class="grow">⭐ المتجر نفسه</b>`}${r.st === "new" ? '<span class="sm-pill y">مستني موافقتك</span>' : r.st === "hidden" ? '<span class="sm-pill g">مخفي</span>' : '<span class="sm-pill ok">ظاهر</span>'}</div>
  <div class="row">${stars(r.r)}<b>${r.anon ? "من غير اسم" : esc(r.name)}</b>${r.anon && r.name && r.name !== "زبون" ? `<small>(${esc(r.name)})</small>` : ""}${r.buyer ? '<span class="sm-pill ok">اشترى فعلًا</span>' : ""}<span class="space"></span><small>${esc(RSRC[r.src] || r.src)} · ${day(r.at)}${r.no ? ` · <button type="button" class="lnk" data-do="order:${r.order}">أوردر #${r.no}</button>` : ""}${r.phone ? ` · <bdi dir="ltr">${esc(r.phone)}</bdi>` : ""}</small></div>
  ${r.ti ? `<b>${esc(r.ti)}</b>` : ""}${r.opts ? `<small>${esc(r.opts)}</small>` : ""}${r.t ? `<p>${esc(r.t)}</p>` : '<p class="sm-hint">من غير كلام</p>'}${pics(r.pics)}${r.reply ? `<p class="sm-quote"><b>ردك:</b> ${esc(r.reply)}</p>` : ""}
  <div class="row">${r.st !== "shown" ? `<button type="button" class="btn sm" data-do="vdo:${r.id}:shown">انشره</button>` : ""}${r.st !== "hidden" ? `<button type="button" class="btn ghost sm" data-do="vdo:${r.id}:hidden">اخفيه</button>` : ""}<button type="button" class="btn ghost sm" data-do="vre:${r.id}">${r.reply ? "عدّل ردك" : "رد"}</button>${r.phone ? SB.talk(r.phone) : ""}${!r.buyer ? `<button type="button" class="btn ghost sm danger" data-do="vdel:${r.id}">امسحه</button>` : ""}</div></article>`;
const vTiles = () => { const t = [["كل التقييمات", fmt(VL.all), ""], ["ظاهرة", fmt(VL.n), "ok"], ["مستنية موافقتك", fmt(VL.waiting), VL.waiting ? "y" : ""], ["مخفية", fmt(VL.hidden), ""], ["المتوسط", VL.n ? fmt(VL.avg) + " ★" : "–", ""]]; return `<div class="sm-tiles">${t.map(x => `<div class="sm-tile ${x[2]}"><small>${x[0]}</small><b>${x[1]}</b></div>`).join("")}</div>`; };
const vSel = (name, list, v, label) => `<label class="sm-f sm-fi"><span>${label}</span><select data-ch="vf:${name}">${list.map(o => `<option value="${o[0]}"${String(v) === String(o[0]) ? " selected" : ""}>${o[1]}</option>`).join("")}</select></label>`;
const vDraw = body => {
  const w = body.querySelector(".sm-rvl");
  const list = VL.list.length ? VL.list.map(vRow).join("") : empty("⭐", VF.st || VF.k || VF.src || VF.r || VF.q ? "مفيش تقييمات بالفلاتر دي" : "لسه مفيش تقييمات. ابعت لينك التقييم لزباينك، أو انقل تقييماتك القديمة.");
  const bulk = VSel.size ? `<div class="sm-bulk"><b>${plural(VSel.size, "تقييم واحد", "تقييمين", "تقييمات", "تقييم")} متحدد</b><button type="button" class="btn sm" data-do="vbulk:shown">انشرهم</button><button type="button" class="btn ghost sm" data-do="vbulk:hidden">اخفيهم</button><button type="button" class="btn ghost sm" data-do="vnone">إلغاء التحديد</button></div>` : VL.list.some(x => x.st === "new") ? `<div class="sm-bulk"><button type="button" class="btn ghost sm" data-do="vall">حدد كل اللي مستني في الصفحة دي</button></div>` : "";
  const pages = VL.pages > 1 ? `<div class="sm-pg">${SB.pgNav(VL.page - 1, VL.pages, "vpg", SB.pgFrom(VL.page - 1, VL.size || 10, VL.found) + " تقييم")}</div>` : "";
  if (w) { w.innerHTML = bulk + list + pages; const t = body.querySelector(".sm-tiles"); if (t) t.outerHTML = vTiles(); return; }
  body.innerHTML = `<section class="card"><div class="row"><div class="grow"><h3>التقييمات</h3><p class="sub">كل تقييم جديد بيستنى موافقتك قبل ما يظهر في المتجر: من الطلب، من الواتساب بعد الاستلام، من صفحة المنتج، أو من لينك التقييم. الزبون اللي اشترى فعلًا بيظهر جنبه «اشترى فعلًا».</p></div><button type="button" class="btn ghost sm" data-do="vlink">🔗 لينك التقييم</button><button type="button" class="btn sm" data-do="vimp">📥 انقل التقييمات</button></div>
    ${vTiles()}
    <div class="sm-tools"><div class="sm-q">${ico("search")}<input type="search" placeholder="اسم، كلمة، رقم، أو اسم منتج" value="${esc(VF.q)}" data-in="vq" aria-label="دوّر في التقييمات"></div>
    ${vSel("st", [["", "كل الحالات"], ["new", "مستنية موافقتك"], ["shown", "ظاهرة"], ["hidden", "مخفية"]], VF.st, "الحالة")}${vSel("k", [["", "الكل"], ["p", "المنتجات"], ["s", "المتجر نفسه"]], VF.k, "النوع")}${vSel("r", [["", "كل النجوم"], ["5", "★★★★★"], ["4", "★★★★"], ["3", "★★★"], ["2", "★★"], ["1", "★"]], VF.r, "النجوم")}${vSel("src", [["", "كل المصادر"], ...Object.entries(RSRC)], VF.src, "جه منين")}</div>
    <div class="sm-rvl"></div></section>`;
  vDraw(body);
};
V.reviews = {
  async open(body, a) { if (typeof a === "string" && a) VF = { ...VF, st: a, pg: 1 }; await vLoad(); if (SB.view() === "reviews") { body.innerHTML = ""; vDraw(body); } },
  draw(body) { vDraw(body); },
  inp: { vq: v => { clearTimeout(vT); vT = setTimeout(async () => { VF = { ...VF, q: v.trim(), pg: 1 }; try { await vLoad(); vDraw(SB.body()); } catch (e) { say(e.message, true); } }, 300); } },
  ch: {
    vf: async (v, k) => { VF = { ...VF, [k]: v, pg: 1 }; try { await vLoad(); vDraw(SB.body()); } catch (e) { say(e.message, true); } },
    vsel: (on, id) => { if (on) VSel.add(+id); else VSel.delete(+id); vDraw(SB.body()); }
  },
  acts: {
    order: id => SB.openOrder(+id),
    vpg: async d => { VF = { ...VF, pg: Math.max(1, VF.pg + +d) }; await vLoad(); vDraw(SB.body()); toTop(SB.body().querySelector(".sm-rvl")); },
    vnone: () => { VSel.clear(); vDraw(SB.body()); },
    vall: () => { VL.list.filter(x => x.st === "new").forEach(x => VSel.add(x.id)); vDraw(SB.body()); },
    vdo: (id, to, b) => run(b, async () => { vGot(await post("review-do", { id: +id, st: to, f: VF })); vDraw(SB.body()); SB.reload().catch(() => { }); say(to === "shown" ? "ظهر في المتجر ✅" : "اتخفى"); }),
    vbulk: (to, b) => run(b, async () => { const n = VSel.size; vGot(await post("review-do", { ids: [...VSel], st: to, f: VF })); VSel.clear(); vDraw(SB.body()); SB.reload().catch(() => { }); say((to === "shown" ? "اتنشر " : "اتخفى ") + plural(n, "تقييم واحد", "تقييمين", "تقييمات", "تقييم") + " ✅"); }),
    vdel: async (id, b) => { if (await sure("تمسح التقييم ده نهائي؟ ماينفعش ترجّعه.", "امسح")) run(b, async () => { VSel.delete(+id); vGot(await post("review-do", { id: +id, st: "del", f: VF })); vDraw(SB.body()); SB.reload().catch(() => { }); say("اتمسح"); }); },
    vre: id => { const r = VL.list.find(x => x.id === +id), p = pane({ title: "ردك على التقييم", cls: "small", html: () => `<div class="sm-form"><p class="sm-quote">${esc(r.t || "من غير كلام")}</p>${fld("reply", "الرد (بيظهر تحت التقييم في المتجر)", r.reply, { area: 3, max: 500 })}</div>`, foot: () => '<button type="button" class="btn" data-do="go">احفظ</button>', acts: { go: b => run(b, async () => { vGot(await post("review-do", { id: +id, reply: SB.read(p.el).reply, f: VF })); p.close(true); vDraw(SB.body()); }) } }); },
    vlink: () => { const l = VL.link, p = pane({ title: "🔗 لينك التقييم", cls: "small", html: () => `<div class="sm-form"><p>ابعته لزباينك على الواتساب، أو حطه في الإنستجرام، أو اطبعه على كارت جوه الشحنة. أي حد يفتحه يقدر يقيّم المتجر أو أي منتج، والتقييم بيستنى موافقتك.</p><p class="sm-quote"><bdi dir="ltr">${esc(l)}</bdi></p></div>`, foot: () => '<button type="button" class="btn" data-do="cp">انسخ اللينك</button><a class="btn ghost" target="_blank" rel="noopener" href="' + esc(l) + '">افتحه</a>', acts: { cp: () => SB.copy(l, "اتنسخ اللينك ✅") } }); },
    vimp: () => {
      let res = null;
      const p = pane({ title: "📥 انقل التقييمات", cls: "small", html: () => `<div class="sm-form"><p>التقييمات اللي بتتنقل بتستنى موافقتك زي أي تقييم جديد، وبتتربط بمنتجات «متجري» اللي ليها نفس الاسم. نفس التقييم مش بيتنقل مرتين.</p>
        ${VL.eo ? '<button type="button" class="btn" data-do="eo">من إيزي أوردرز</button>' : ""}${VL.shopify ? '<button type="button" class="btn" data-do="sh">من شوبيفاي</button><p class="sm-hint">شوبيفاي بيدّينا التقييمات لو تطبيق التقييمات عندك (زي Judge.me) بيبعتها لشوبيفاي، وتطبيقك محتاج صلاحية read_metaobjects.</p>' : ""}
        <label class="btn ghost">من ملف CSV أو Excel<input type="file" accept=".csv,.xlsx" data-ch="file" hidden></label><p class="sm-hint">نزّل الملف من تطبيق التقييمات (Judge.me أو Loox أو Product Reviews) أو اكتبه بنفسك: عمود للنجوم (rating أو «التقييم»)، والكلام، واسم الزبون، واسم المنتج. صف من غير منتج = تقييم للمتجر نفسه.</p>
        ${res ? `<div class="sm-rc ${res.added ? "" : "y"}"><span>${res.added ? "✅" : "ℹ️"}</span><div><b>اتنقل ${plural(res.added, "تقييم واحد", "تقييمين", "تقييمات", "تقييم")} ومستنيين موافقتك</b><p>${res.had ? `${plural(res.had, "واحد كان", "اتنين كانوا", "كانوا", "كانوا")} موجود قبل كده. ` : ""}${res.noProduct ? `${plural(res.noProduct, "تقييم واحد", "تقييمين", "تقييمات", "تقييم")} مالقيناش ليهم منتج بنفس الاسم في متجرك${res.missing && res.missing.length ? ": " + res.missing.map(esc).join("، ") : ""}.` : ""}</p></div></div>` : ""}</div>`,
        acts: {
          eo: b => run(b, async () => { res = await post("review-import", { from: "eo" }); await vLoad(); vDraw(SB.body()); p.close(true); V.reviews.acts.vimpDone(res); }),
          sh: b => run(b, async () => { res = await post("review-import", { from: "shopify" }); await vLoad(); vDraw(SB.body()); p.close(true); V.reviews.acts.vimpDone(res); })
        },
        ch: { file: async (v, b) => { const f = b.files && b.files[0]; if (!f) return; try { res = await SB.file(f, { kind: "reviews" }); await vLoad(); vDraw(SB.body()); p.close(true); V.reviews.acts.vimpDone(res); } catch (e) { say(e.message, true); } } }
      });
    },
    vimpDone: r => { const msg = `اتنقل ${plural(r.added, "تقييم واحد", "تقييمين", "تقييمات", "تقييم")} ومستنيين موافقتك.` + (r.had ? ` ${fmt(r.had)} كانوا موجودين قبل كده.` : "") + (r.noProduct ? ` ${fmt(r.noProduct)} مالقيناش ليهم منتج بنفس الاسم${r.missing && r.missing.length ? " (" + r.missing.join("، ") + ")" : ""}.` : ""); if (window.sbAlert) window.sbAlert(msg, { title: "📥 نقل التقييمات" }); else say(msg); }
  }
};

/* ================= customers ================= */
let CQ = "", CP = 1, CL = null, cT = 0;
const loadC = async () => { const q = CQ, r = await get("customers", { q, page: CP }); if (q !== CQ || SB.view() !== "custs") return; CL = r; CP = r.page || CP; drawC(); };
const drawC = () => { const b = SB.body().querySelector(".sm-cl2"); if (!b) return; b.innerHTML = (CL.list.length ? CL.list.map(x => `<div class="sm-row"><span class="sm-em" aria-hidden="true">${x.wipe ? "🗑️" : x.back > 1 ? "⚠️" : "👤"}</span><button type="button" class="grow" data-do="cOrders:${esc(x.phone)}"><b>${esc(x.name)}</b><small><bdi dir="ltr">${esc(x.phone)}</bdi> · ${plural(x.n, "أوردر واحد", "أوردرين", "أوردرات", "أوردر")} · استلم ${fmt(x.got)}${x.back ? ` · رجّع ${fmt(x.back)}` : ""}${x.acct ? " · له حساب" : ""}</small></button><span class="sm-pr"><b>${mny(x.total)}</b><small>${day(x.last)}</small></span><button type="button" class="sm-ic" data-do="cMore:${esc(x.phone)}" aria-label="اختيارات ${esc(x.name)}">${ico("dots") || "⋯"}</button></div>`).join("") : empty("👥", CQ ? "مفيش زبون بالاسم أو الرقم ده." : "لسه مفيش زباين. هيظهروا مع أول أوردر.")) + (CL.pages > 1 ? `<div class="sm-pg">${SB.pgNav(CP - 1, CL.pages, "cPg", SB.pgFrom(CP - 1, 10, CL.found) + " زبون")}</div>` : ""); };
V.custs = {
  async open(body) { body.innerHTML = `<section class="card"><div class="row"><div><h3>زباين المتجر</h3><p class="sub">كل اللي طلبوا. التفاصيل الكاملة والمجموعات في «زبايني».</p></div><span class="space"></span><a class="btn ghost sm" href="${API}customers-xls">نزّلهم Excel</a></div>${st().waiting.wipes ? `<div class="sm-rc y"><span>🗑️</span><div><b>${plural(st().waiting.wipes, "زبون واحد طلب", "زبونين طلبوا", "زباين طلبوا", "زبون طلبوا")} مسح بياناتهم</b><p>امسحها من النقط اللي جنب الاسم. أرقام الأوردرات بتفضل من غير الاسم والرقم.</p></div></div>` : ""}<div class="sm-tools"><div class="sm-q">${ico("search")}<input type="search" placeholder="اسم أو رقم" value="${esc(CQ)}" data-in="cq" aria-label="دوّر على زبون"></div></div><div class="sm-cl2"><div class="sm-load"><i></i></div></div></section>`; await loadC(); },
  inp: { cq: v => { clearTimeout(cT); cT = setTimeout(() => { CQ = v.trim(); CP = 1; loadC().catch(e => say(e.message, true)); }, 280); } },
  acts: {
    cPg: d => { CP = Math.max(1, CP + +d); loadC(); toTop(SB.body().querySelector(".sm-cl2")); }, cOrders: ph => SB.ordersFor(ph),
    cMore: ph => { const x = CL.list.find(y => y.phone === ph), p = pane({ title: esc(x.name), cls: "small", html: () => `<div class="sm-form">${SB.talk(ph)}<a class="btn ghost" href="https://wa.me/2${esc(ph)}" target="_blank" rel="noopener">واتساب</a><a class="btn ghost" href="tel:${esc(ph)}">اتصل</a><button type="button" class="btn ghost" data-do="see">أوردراته</button><button type="button" class="btn ghost" data-do="ext">افتحه في «زبايني»</button><hr><button type="button" class="btn danger" data-do="wipe">امسح بياناته</button><p class="sm-hint">الاسم والرقم والعنوان بيتمسحوا من المتجر ومن «زبايني». أرقام الأوردرات وفلوسها بتفضل.</p></div>`,
      acts: { see: () => { p.close(true); SB.ordersFor(ph); }, ext: () => { p.close(true); SB.acts.ext("customers"); }, wipe: async b => { if (await sure("تمسح بيانات " + esc(x.name) + " نهائي؟ ماينفعش ترجع.", "امسح")) run(b, async () => { await post("wipe", { phone: ph }); p.close(true); await SB.reload(); SB.show("custs"); say("اتمسحت"); }); } } }); }
  }
};

/* ================= reports ================= */
// «التقارير» (2026-12-03, the user: «التابس تبقى راسي زي صفحات الربط… فيها charts وتفاصيل أكتر»): a top card with the period and what it's
// compared with, then the parts as a side menu on the right (like the Shopify / EasyOrders pages; two columns over the page on a phone), each
// part its charts, then its table and its Excel. The analytics' own colours and rules (stats.js): sales violet, orders orange, the two on one
// time line in two panels (never two scales on one chart), a value on the tallest and the last column only, a tip on every mark (hover / focus).
// GET report → sum, prev (the period before, as far into it as this one has gone), days [day, orders, sales, delivered], statuses, pays,
// hours [24], weekdays, custs {all, fresh, back, again, freshEgp, backEgp, top}, prods, cats, govs, srcs, funnel, find, miss, carts
let RP = null, RR = { k: "30", from: "", to: "" }, RT = "sum", RTIP = [], rpRz = 0;
const iso = d => { const z = new Date(d.getTime() - d.getTimezoneOffset() * 6e4); return z.toISOString().slice(0, 10); };
const range = () => { if (RR.k === "x") return { from: RR.from, to: RR.to }; const t = new Date(), f = new Date(); f.setDate(f.getDate() - (+RR.k - 1)); return { from: iso(f), to: iso(t) }; };
const spanOf = r => Math.round((new Date(r.to) - new Date(r.from)) / 864e5) + 1;
/* every day of the period, also the ones with nothing (up to three months); a longer period goes by month */
const allDays = r => { const n = spanOf(r); if (r.filled || n > 92 || n < 2) return r.days; r.filled = true; const m = new Map(r.days.map(d => [d[0], d])), out = []; for (let i = 0; i < n; i++) { const k = new Date(+new Date(r.from + "T12:00:00Z") + i * 864e5).toISOString().slice(0, 10); out.push(m.get(k) || [k, 0, 0, 0]); } return out; };
const MON = ["يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو", "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر"];
const byMonth = () => spanOf(RP) > 92;
const series = () => { if (!byMonth()) return RP.days; const m = new Map(); RP.days.forEach(d => { const k = d[0].slice(0, 7), x = m.get(k) || [k, 0, 0, 0]; x[1] += d[1]; x[2] += d[2]; x[3] += d[3] || 0; m.set(k, x); }); return [...m.values()]; };
const xName = k => k.length === 7 ? MON[+k.slice(5) - 1] + " " + fmt(+k.slice(2, 4)) : SB.day(k);
const xLong = k => k.length === 7 ? MON[+k.slice(5) - 1] + " " + fmt(+k.slice(0, 4)) : new Date(k + "T12:00:00Z").toLocaleDateString("ar-EG", { weekday: "long", day: "numeric", month: "long" });
const pct = (a, b) => b ? fmt(Math.round(a / b * 1000) / 10) + "%" : "—";
const short = v => { v = Math.round(v); const a = Math.abs(v); return a >= 1e6 ? fmt(Math.round(v / 1e5) / 10) + " مليون" : a >= 1e4 ? fmt(Math.round(v / 100) / 10) + " ألف" : fmt(v); };
const ordN = n => plural(n, "أوردر واحد", "أوردرين", "أوردرات", "أوردر");
/* an axis from 0 in round steps (1 · 2 · 2.5 · 5 × 10ⁿ; whole steps for counts) */
const axis = (max, count, whole) => { max = Math.max(max, 1); const raw = max / count, p = Math.pow(10, Math.floor(Math.log10(raw))), f = raw / p; let step = (f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10) * p; if (whole) step = Math.max(1, Math.ceil(step)); const hi = Math.ceil(max / step) * step, t = []; for (let v = 0; v <= hi + step / 2; v += step) t.push(Math.round(v * 100) / 100); return { hi, t }; };
const gl = (L, R, W, y, v) => `<line class="${v ? "grid" : "base"}" x1="${L}" x2="${W - R}" y1="${y.toFixed(1)}" y2="${y.toFixed(1)}"/><text x="${L - 6}" y="${(y + 4).toFixed(1)}" text-anchor="end">${short(v)}</text>`;
/* a column: 4px round at its top, square on the baseline */
const colp = (x, y, w, base, cls) => { const h = base - y; if (h <= .5) return ""; const r = Math.min(4, h, w / 2), f = v => v.toFixed(1); return `<path class="${cls}" d="M${f(x)} ${f(base)}V${f(y + r)}Q${f(x)} ${f(y)} ${f(x + r)} ${f(y)}H${f(x + w - r)}Q${f(x + w)} ${f(y)} ${f(x + w)} ${f(y + r)}V${f(base)}Z"/>`; };
const tipOf = (t, r) => RTIP.push({ t, r }) - 1;
const hourName = h => `الساعة ${fmt(h % 12 || 12)} ${h < 3 ? "بالليل" : h < 6 ? "الفجر" : h < 12 ? "الصبح" : h < 15 ? "الضهر" : h < 18 ? "العصر" : h < 20 ? "المغرب" : "بالليل"}`;
const RST = { open: ["⏳", "لسه شغالة", "#d99a1c"], shipped: ["🚚", "اتشحنت", "#5b6bd6"], delivered: ["✅", "اتسلّمت", "var(--ok)"], returned: ["↩️", "رجعت", "var(--err)"], cancelled: ["❌", "اتلغت", "#9a8f85"] };
const RTABS = [["sum", "📋", "الملخص"], ["prods", "📦", "المنتجات"], ["cats", "🗂️", "الأقسام"], ["custs", "👥", "العملاء"], ["govs", "📍", "المحافظات"], ["srcs", "🧭", "جايين منين"], ["time", "⏰", "أوقات البيع"], ["fun", "🛤️", "رحلة الشراء"], ["find", "🔎", "دوّروا على إيه"]];
/* the period before: only when it had orders */
const cmp = () => !!(RP.prev && RP.prev.orders > 0);
const cmpWord = () => { const n = spanOf(RP); return RR.k === "1" ? "امبارح لحد نفس الساعة" : n === 2 ? "اليومين اللي قبلهم" : `الـ${plural(n, "يوم واحد", "يومين", "أيام", "يوم")} اللي قبلهم`; };
/* ▲ 12% green / ▼ 8% red against the period before ([bad]: lower is better); nothing when there's nothing to compare */
const chg = (now, was, bad, wasT) => { if (!cmp() || !(was > 0)) return ""; const v = (now - was) / was * 100, a = Math.abs(v); if (a < .5) return `<span class="rp-chg" title="قبلها ${esc(wasT || "")}">زي ما هو</span>`; const up = v > 0; return `<span class="rp-chg ${(bad ? !up : up) ? "ok" : "bad"}" title="قبلها ${esc(wasT || "")}">${up ? "▲" : "▼"} ${fmt(a >= 10 ? Math.round(a) : Math.round(a * 10) / 10)}%</span>`; };
const tile = (ic, t, v, c, sub) => `<div class="rp-k"><small><span aria-hidden="true">${ic}</span> ${t}</small><b>${v}</b>${c || sub ? `<div class="rp-ks">${c || ""}${sub ? `<i>${sub}</i>` : ""}</div>` : ""}</div>`;
const leg = l => `<div class="rp-leg">${l.map(x => `<span><i class="${x[2] ? "l" : ""}" style="background:${x[0]}"></i>${x[1]}</span>`).join("")}</div>`;
/* a list as bars: [name (escaped), value, what it says, colour] */
const hb = (rows, colr) => { const mx = Math.max(1, ...rows.map(r => r[1])); return `<ul class="rp-hb">${rows.map(r => `<li><div class="row"><span class="grow">${r[0]}</span><small>${r[2]}</small></div><i><b style="width:${Math.max(1.5, r[1] / mx * 100).toFixed(1)}%${r[3] || colr ? ";background:" + (r[3] || colr) : ""}"></b></i></li>`).join("")}</ul>`; };
const xls = k => `<a class="btn ghost sm" href="${API}report-xls&k=${k}&${new URLSearchParams(range())}">Excel</a>`;
/* a part's full table, 10 rows a page (RTP: each table's page, back to the first with a new period); its Excel has every row */
let RTP = {};
const TU = { prods: " منتج", cats: " قسم", govs: " محافظة", srcs: " مصدر", top: " زبون" };
const tbl = (title, head, rows, k, note) => { const key = k || "top", g = pgOf(rows, RTP[key] || 0); RTP[key] = g.c;
  return `<section class="card" data-tb="${key}"><div class="row"><h3>${title}</h3><span class="space"></span>${k ? xls(k) : ""}</div>${note ? `<p class="sub">${note}</p>` : ""}${rows.length ? `<div class="sm-tw"><table class="sm-t rp-t"><thead><tr>${head.map((h, i) => `<th${i ? ' class="n"' : ""}>${h}</th>`).join("")}</tr></thead><tbody>${g.list.map(r => `<tr>${r.map((c, i) => `<td${i ? ' class="n"' : ""}>${c}</td>`).join("")}</tr>`).join("")}</tbody></table></div>${g.pages > 1 ? `<div class="sm-pg">${SB.pgNav(g.c, g.pages, "tPg:" + key, SB.pgFrom(g.c, 10, rows.length) + (TU[key] || ""))}</div>` : ""}` : empty("📊", "مفيش أرقام في الفترة دي.")}</section>`; };
const rcard = (title, html, sub, right) => `<section class="card"><div class="row"><h3>${title}</h3>${right ? `<span class="space"></span>${right}` : ""}</div>${sub ? `<p class="sub">${sub}</p>` : ""}${html}</section>`;
const stateBar = () => { const parts = (RP.statuses || []).filter(x => x.n > 0), tot = parts.reduce((a, x) => a + x.n, 0); if (!tot) return '<p class="sub">مفيش أوردرات في الفترة دي.</p>';
  return `<div class="rp-seg" role="img" aria-label="${esc(parts.map(x => RST[x.k][1] + " " + fmt(x.n)).join("، "))}">${parts.map(x => { const s = RST[x.k], t = tipOf(s[0] + " " + s[1], [[s[2], ordN(x.n), pct(x.n, tot)], [null, mny(x.egp), "قيمتهم"]]); return `<span data-tip="${t}" tabindex="0" style="flex:${x.n} 1 0;background:${s[2]}">${x.n / tot >= .09 ? pct(x.n, tot) : ""}</span>`; }).join("")}</div><ul class="rp-sl">${parts.map(x => { const s = RST[x.k]; return `<li><i style="background:${s[2]}"></i><span>${s[0]} ${s[1]}<small>${mny(x.egp)}</small></span><b>${fmt(x.n)}</b></li>`; }).join("")}</ul>`; };

/* the SVG charts, drawn at their card's own width */
const CH = {
  /* the sales (columns) and the orders (a line) on one time line: two panels, each its own axis */
  trend(W) {
    const rows = series(), N = rows.length, narrow = W < 520, L = 50, R = 10, T = 24, H1 = narrow ? 150 : 185, GAP = 40, H2 = narrow ? 66 : 80, B = 24, H = T + H1 + GAP + H2 + B, y2 = T + H1 + GAP, b1 = T + H1, b2 = y2 + H2;
    const aS = axis(Math.max(...rows.map(r => r[2])), 4), aO = axis(Math.max(...rows.map(r => r[1])), 2, true), bw = (W - L - R) / Math.max(N, 1), cw = Math.max(2, Math.min(24, bw * .62));
    let g = `<svg class="rp-svg" viewBox="0 0 ${W} ${H}" role="img" aria-label="المبيعات والأوردرات"><text class="cap" x="${W - R}" y="${T - 10}" text-anchor="end">المبيعات (ج)</text><text class="cap" x="${W - R}" y="${y2 - 10}" text-anchor="end">الأوردرات</text>`;
    aS.t.forEach(v => { g += gl(L, R, W, b1 - H1 * v / aS.hi, v); }); aO.t.forEach(v => { g += gl(L, R, W, b2 - H2 * v / aO.hi, v); });
    const every = Math.ceil(N / Math.max(3, Math.floor((W - L) / (byMonth() ? 64 : 74)))); let mi = 0, mo = 0; rows.forEach((r, i) => { if (r[2] > rows[mi][2]) mi = i; if (r[1] > rows[mo][1]) mo = i; });
    const pts = [], cx = i => L + bw * i + bw / 2;
    rows.forEach((r, i) => { g += colp(cx(i) - cw / 2, b1 - H1 * r[2] / aS.hi, cw, b1, "sv"); pts.push([cx(i), b2 - H2 * r[1] / aO.hi]); if (i % every === 0) g += `<text x="${cx(i).toFixed(1)}" y="${H - 6}" text-anchor="middle">${esc(xName(r[0]))}</text>`; });
    [mi, N - 1].filter((v, k, a) => a.indexOf(v) === k && rows[v][2] > 0).forEach(i => { g += `<text class="v" x="${cx(i).toFixed(1)}" y="${(b1 - H1 * rows[i][2] / aS.hi - 6).toFixed(1)}" text-anchor="middle">${short(rows[i][2])}</text>`; });
    g += `<path class="ln" d="M${pts.map(p => p[0].toFixed(1) + " " + p[1].toFixed(1)).join(" L")}"/>`;
    if (N <= 31) pts.forEach(p => { g += `<circle class="dt" cx="${p[0].toFixed(1)}" cy="${p[1].toFixed(1)}" r="3.5"/>`; });
    [mo, N - 1].filter((v, k, a) => a.indexOf(v) === k && rows[v][1] > 0).forEach(i => { g += `<text class="v" x="${pts[i][0].toFixed(1)}" y="${(pts[i][1] - 8).toFixed(1)}" text-anchor="middle">${fmt(rows[i][1])}</text>`; });
    g += `<line class="xh" x1="0" x2="0" y1="${T - 4}" y2="${b2}"/>`;
    rows.forEach((r, i) => { const t = tipOf(xLong(r[0]), [["var(--rp-v)", mny(r[2]), "المبيعات"], ["var(--ok)", mny(r[3] || 0), "اتسلّم منها"], ["var(--rp-o)", fmt(r[1]), "أوردر"]]);
      g += `<rect class="hit" data-tip="${t}" data-cx="${cx(i).toFixed(1)}" x="${(L + bw * i).toFixed(1)}" y="${T - 4}" width="${bw.toFixed(1)}" height="${b2 - T + 4}"${N <= 31 ? ` tabindex="0" role="img" aria-label="${esc(xLong(r[0]) + ": المبيعات " + mny(r[2]) + "، " + ordN(r[1]))}"` : ""}/>`; });
    return g + "</svg>";
  },
  /* the orders by hour (Cairo), 0 to 23 */
  hours(W) {
    const h = RP.hours || [], L = 36, R = 8, T = 18, B = 24, H = W < 520 ? 170 : 200, base = H - B, hh = base - T, ax = axis(Math.max(...h), 3, true), bw = (W - L - R) / 24, cw = Math.max(3, Math.min(22, bw * .62)), cx = i => L + bw * i + bw / 2;
    let g = `<svg class="rp-svg" viewBox="0 0 ${W} ${H}" role="img" aria-label="الأوردرات بالساعة">`; ax.t.forEach(v => { g += gl(L, R, W, base - hh * v / ax.hi, v); });
    const mi = h.indexOf(Math.max(...h)), lab = i => fmt(i % 12 || 12) + (i < 12 ? "ص" : "م");
    h.forEach((v, i) => { g += colp(cx(i) - cw / 2, base - hh * v / ax.hi, cw, base, "sv"); if (i % 3 === 0) g += `<text x="${cx(i).toFixed(1)}" y="${H - 6}" text-anchor="middle">${lab(i)}</text>`; });
    if (h[mi] > 0) g += `<text class="v" x="${cx(mi).toFixed(1)}" y="${(base - hh * h[mi] / ax.hi - 6).toFixed(1)}" text-anchor="middle">${fmt(h[mi])}</text>`;
    h.forEach((v, i) => { const t = tipOf(hourName(i), [["var(--rp-v)", ordN(v), ""]]); g += `<rect class="hit" data-tip="${t}" x="${(L + bw * i).toFixed(1)}" y="${T}" width="${bw.toFixed(1)}" height="${hh}" tabindex="0" role="img" aria-label="${esc(hourName(i) + ": " + ordN(v))}"/>`; });
    return g + "</svg>";
  }
};
const drawCharts = root => root.querySelectorAll(".rp-ch").forEach(el => { const f = CH[el.dataset.ch]; if (f) el.innerHTML = f(Math.max(280, Math.floor(el.clientWidth))); });
/* the tip: hover a mark, or focus it from the keyboard */
const wireTips = w => { if (!w) return; const box = w.querySelector(".rp-tip");
  const hide = () => { box.classList.remove("on"); w.querySelectorAll(".xh.on").forEach(x => x.classList.remove("on")); };
  const show = (el, x, y) => { const t = RTIP[+el.getAttribute("data-tip")]; if (!t) return hide();
    box.innerHTML = `<div class="t">${esc(t.t)}</div>` + t.r.map(r => `<div class="r"><i style="${r[0] ? "background:" + r[0] : "visibility:hidden"}"></i><b>${esc(r[1])}</b>${r[2] ? `<span>${esc(r[2])}</span>` : ""}</div>`).join("");
    const rb = w.getBoundingClientRect(), bw = box.offsetWidth, bh = box.offsetHeight; let l = x - rb.left + 14, tp = y - rb.top - bh - 12; if (l + bw > rb.width) l = x - rb.left - bw - 14; if (l < 0) l = 4; if (tp < 0) tp = y - rb.top + 18;
    box.style.left = l + "px"; box.style.top = tp + "px"; box.classList.add("on");
    const cx = el.getAttribute("data-cx"), xh = el.ownerSVGElement && el.ownerSVGElement.querySelector(".xh"); if (xh && cx) { xh.setAttribute("x1", cx); xh.setAttribute("x2", cx); xh.classList.add("on"); } };
  const at = ev => ev.target.closest && ev.target.closest("[data-tip]");
  w.addEventListener("pointermove", ev => { const el = at(ev); if (el && w.contains(el)) show(el, ev.clientX, ev.clientY); else hide(); });
  w.addEventListener("pointerleave", hide);
  w.addEventListener("focusin", ev => { const el = at(ev); if (el) { const r = el.getBoundingClientRect(); show(el, r.left + r.width / 2, r.top + 10); } });
  w.addEventListener("focusout", hide); };
addEventListener("resize", () => { clearTimeout(rpRz); rpRz = setTimeout(() => { const b = SB.body && SB.body(); if (RP && SB.view() === "report" && b) drawCharts(b); }, 200); });

/* the parts */
const RPT = {
  sum() {
    const s = RP.sum, p = RP.prev || {}, c = RP.custs || {}, k = RP.carts || {}, avg = s.good ? s.sales / s.good : 0, pavg = p.good ? p.sales / p.good : 0, rows = series();
    let say = "مفيش أوردرات في الفترة دي لسه.";
    if (s.orders) { say = `بعت بـ <b>${mny(s.sales)}</b> من ${ordN(s.good)}`; if (cmp() && p.sales > 0) { const v = Math.round((s.sales - p.sales) / p.sales * 100); say += Math.abs(v) < 1 ? `، زي ${cmpWord()} تقريبًا` : `، ${v > 0 ? "أكتر" : "أقل"} بـ <b>${fmt(Math.abs(v))}%</b> من ${cmpWord()}`; } say += "."; }
    return `<section class="card"><p class="rp-say">${say}</p><div class="rp-kpis">${[
      tile("💰", "المبيعات", mny(s.sales), chg(s.sales, p.sales, 0, mny(p.sales || 0)), "من غير الملغي والمرتجع"),
      tile("🧾", "الأوردرات", fmt(s.orders), chg(s.orders, p.orders, 0, fmt(p.orders || 0)), `${fmt(s.open)} لسه شغالة`),
      tile("🧺", "متوسط الأوردر", mny(Math.round(avg)), chg(avg, pavg, 0, mny(Math.round(pavg)))),
      tile("✅", "اتسلّم فعلًا", mny(s.gotEgp), chg(s.gotEgp, p.gotEgp, 0, mny(p.gotEgp || 0)), ordN(s.got)),
      tile("💚", "مكسبك من اللي اتسلّم", mny(s.profit), chg(s.profit, p.profit, 0, mny(p.profit || 0)), s.noCost ? `من غير ${mny(s.noCost)} منتجاتها مالهاش سعر شرا` : `بعد سعر الشرا ${mny(s.cost)}`),
      tile("👥", "الزباين", fmt(s.custs || 0), chg(s.custs, p.custs, 0, fmt(p.custs || 0)), c.all ? `${fmt(c.fresh)} جداد · ${fmt(c.back)} رجعوا` : ""),
      tile("❌", "ملغي", fmt(s.cancelled), "", `${pct(s.cancelled, s.orders)} من الأوردرات`),
      tile("↩️", "رجع", fmt(s.returned), "", s.refund ? "رجع للزباين " + mny(s.refund) : `${pct(s.returned, s.orders)} من الأوردرات`)].join("")}</div>
      <div class="rp-facts"><span>🏷️ خصومات <b>${mny(s.disc)}</b></span><span>🚚 شحن اتحصّل <b>${mny(s.ship)}</b></span>${cmp() ? `<span>🔁 المقارنة بـ${cmpWord()}</span>` : ""}</div><p class="sm-hint">المكسب = تمن اللي اتسلّم − سعر الشرا. مش محسوب فيه الإعلانات ومصاريف الشحن اللي بتدفعها للشركة.</p></section><div class="rp-rew"></div>` +
      (rows.length >= 2 ? rcard(`📈 المبيعات والأوردرات ${byMonth() ? "كل شهر" : "كل يوم"}`, leg([["var(--rp-v)", "المبيعات"], ["var(--rp-o)", "الأوردرات", 1]]) + '<div class="rp-ch" data-ch="trend"></div>', "", xls("days"))
        : rcard("⏰ الأوردرات بالساعة", '<div class="rp-ch" data-ch="hours"></div>', "بتوقيت مصر.")) +
      `<div class="rp-2">${rcard("📋 حالة الأوردرات", stateBar())}${rcard("💳 دفعوا إزاي", (RP.pays || []).length ? hb(RP.pays.map(x => [esc(x.name), x.n, `${ordN(x.n)} · ${mny(x.egp)}`])) : '<p class="sub">مفيش أوردرات في الفترة دي.</p>', "من غير الملغي والمرتجع.")}</div>` +
      rcard("🛒 السلة المتروكة", `<div class="rp-mini"><div><b>${fmt(k.sent || 0)}</b><small>تذكير اتبعت</small></div><div><b>${fmt(k.recovered || 0)}</b><small>رجعوا اشتروا${k.sent ? " · " + pct(k.recovered, k.sent) : ""}</small></div><div><b>${fmt(k.waiting || 0)}</b><small>مستني ميعاده</small></div></div>`, "آخر 30 يوم، أيًا كانت الفترة اللي فوق.");
  },
  prods() {
    // «seen a lot, sold little»: 10 views or more, and bought by less than half the store's own rate (pieces ÷ views)
    const l = RP.prods || [], top = l.filter(p => p.egp > 0).slice(0, 8), vw = l.reduce((a, p) => a + p.views, 0), rate = vw ? l.reduce((a, p) => a + p.q, 0) / vw : 0;
    const seen = l.filter(p => p.views >= 10 && p.q / p.views < rate / 2).sort((a, b) => a.q / a.views - b.q / b.views || b.views - a.views).slice(0, 6);
    return `<div class="rp-2 top">${rcard("💰 أكتر منتجات جابت فلوس", top.length ? hb(top.map(p => [esc(p.n), p.egp, `${plural(p.q, "قطعة واحدة", "قطعتين", "قطع", "قطعة")} · ${mny(p.egp)}`])) : empty("📦", "مفيش مبيعات في الفترة دي."))}${rcard("👀 اتفرجوا عليها كتير وبتتباع قليل", seen.length ? hb(seen.map(p => [esc(p.n), p.views, `${fmt(p.views)} مشاهدة · ${p.q ? plural(p.q, "قطعة واحدة", "قطعتين", "قطع", "قطعة") : "ماتباعش"} · في السلة ${fmt(p.carts)}`]), "var(--rp-o)") : empty("✅", "كل منتج بيتباع زي باقي منتجاتك."), seen.length ? `في متجرك بيتباع حوالي ${fmt(Math.max(.1, Math.round(rate * 1000) / 10))} قطعة من كل 100 مشاهدة، والمنتجات دي أقل من نصهم: ممكن السعر أو الصور أو الوصف محتاجين يتظبطوا.` : "")}</div>` +
      tbl("📋 كل المنتجات", ["المنتج", "مشاهدات", "في السلة", "قطع", "مبيعات", "مكسب", "رجع"], l.map(p => [`<span class="rp-th">${p.im ? `<img src="${esc(url(p.im))}" alt="" loading="lazy">` : ""}</span><b>${esc(p.n)}</b>`, fmt(p.views), fmt(p.carts), fmt(p.q), mny(p.egp), p.profit == null ? "—" : mny(p.profit), fmt(p.back)]), "prods", "المكسب من اللي اتسلّم بس، ومحتاج سعر الشرا في المنتج.");
  },
  cats() {
    const l = RP.cats || [], tot = l.reduce((a, c) => a + c[3], 0), on = l.filter(c => c[3] > 0).slice(0, 10);
    return rcard("🗂️ مبيعات كل قسم", on.length ? hb(on.map(c => [esc(c[0]), c[3], `${mny(c[3])} · ${pct(c[3], tot)}`])) : empty("🗂️", "مفيش مبيعات في الفترة دي.")) +
      tbl("📋 كل الأقسام", ["القسم", "مشاهدات", "قطع", "مبيعات", "رجع"], l.map(c => [`<b>${esc(c[0])}</b>`, fmt(c[1]), fmt(c[2]), mny(c[3]), fmt(c[4])]), "cats");
  },
  custs() {
    const c = RP.custs || {}, p = RP.prev || {}, top = c.top || []; if (!c.all) return rcard("👥 الزباين", empty("👥", "مفيش زباين طلبوا في الفترة دي."));
    const parts = [["var(--rp-p1)", "زباين جداد", c.fresh, c.freshEgp], ["var(--rp-p2)", "رجعوا اشتروا تاني", c.back, c.backEgp]].filter(x => x[2] > 0), tot = parts.reduce((a, x) => a + x[3], 0);
    return `<section class="card"><div class="rp-kpis">${tile("👥", "زباين طلبوا", fmt(c.all), chg(c.all, p.custs, 0, fmt(p.custs || 0)))}${tile("🆕", "زباين جداد", fmt(c.fresh), "", `${pct(c.fresh, c.all)} · أول مرة يطلبوا`)}${tile("🔁", "رجعوا اشتروا تاني", fmt(c.back), "", `${pct(c.back, c.all)} · طلبوا قبل كده`)}${tile("✨", "طلبوا أكتر من مرة", fmt(c.again), "", "في نفس الفترة")}</div></section>` +
      rcard("💰 فلوس الجداد واللي رجعوا", tot ? `<div class="rp-seg" role="img" aria-label="${esc(parts.map(x => x[1] + " " + mny(x[3])).join("، "))}">${parts.map(x => `<span data-tip="${tipOf(x[1], [[x[0], mny(x[3]), pct(x[3], tot)], [null, fmt(x[2]), "زبون"]])}" tabindex="0" style="flex:${x[3]} 1 0;background:${x[0]}">${x[3] / tot >= .09 ? pct(x[3], tot) : ""}</span>`).join("")}</div><ul class="rp-sl">${parts.map(x => `<li><i style="background:${x[0]}"></i><span>${x[1]}<small>${plural(x[2], "زبون واحد", "زبونين", "زباين", "زبون")}</small></span><b>${mny(x[3])}</b></li>`).join("")}</ul>` : '<p class="sub">مفيش فلوس من أوردرات اتمّت في الفترة دي.</p>', "الزبون اللي رجع واشترى تاني أرخص من إنك تجيب زبون جديد.") +
      tbl("🏆 أحسن زباينك في الفترة", ["الزبون", "أوردرات", "اشترى بـ"], top.map((x, i) => [`<span class="rp-rk">${fmt(i + 1)}</span><b>${esc(x.name || "—")}</b>`, fmt(x.n), mny(x.egp)]), "", "من غير الملغي والمرتجع. تفاصيل كل زبون في «العملاء».");
  },
  govs() {
    const l = RP.govs || [];
    return rcard("📍 الأوردرات من أنهي محافظة", l.length ? hb(l.slice(0, 12).map(g => { const bad = g[1] >= 3 && g[3] / g[1] >= .25; return [esc(g[0]) + (bad ? " ⚠️" : ""), g[1], `${ordN(g[1])} · ${mny(g[2])}${g[3] ? ` · رجع ${pct(g[3], g[1])}` : ""}`, bad ? "var(--err)" : ""]; })) : empty("📍", "مفيش أوردرات في الفترة دي."), l.some(g => g[1] >= 3 && g[3] / g[1] >= .25) ? "الأحمر = محافظة المرتجع فيها ربع الأوردرات أو أكتر." : "") +
      tbl("📋 كل المحافظات", ["المحافظة", "أوردرات", "مبيعات", "رجع", "نسبة الرجوع"], l.map(g => [`<b>${esc(g[0])}</b>`, fmt(g[1]), mny(g[2]), fmt(g[3]), pct(g[3], g[1])]), "govs");
  },
  srcs() {
    const l = RP.srcs || [], tot = l.reduce((a, g) => a + g[1], 0);
    return rcard("🧭 الأوردرات جاية منين", l.length ? hb(l.map(g => [esc(g[0]), g[1], `${ordN(g[1])} · ${pct(g[1], tot)} · اتسلّم ${fmt(g[3])}`])) : empty("🧭", "مفيش أوردرات في الفترة دي."), "حسب الصفحة أو الإعلان اللي الزبون دخل منه.", '<button type="button" class="btn ghost sm" data-do="tab:ads">📣 أدوات التتبع</button>') +
      tbl("📋 كل المصادر", ["جه منين", "أوردرات", "مبيعات", "اتسلّم", "نسبة التسليم"], l.map(g => [`<b>${esc(g[0])}</b>`, fmt(g[1]), mny(g[2]), fmt(g[3]), pct(g[3], g[1])]), "srcs");
  },
  time() {
    const h = RP.hours || [], w = RP.weekdays || [], tot = h.reduce((a, b) => a + b, 0); if (!tot) return rcard("⏰ أوقات البيع", empty("⏰", "مفيش أوردرات في الفترة دي."));
    const bh = h.indexOf(Math.max(...h)), bw = w.reduce((a, x, i) => x.orders > w[a].orders ? i : a, 0);
    return `<section class="card"><p class="rp-say">أكتر وقت بييجي فيه أوردرات: <b>${hourName(bh)}</b>، وأكتر يوم: <b>${esc(w[bw].name)}</b>. نزّل البوست أو ابعت العرض قبلهم بشوية.</p></section>` +
      rcard("⏰ الأوردرات بالساعة", '<div class="rp-ch" data-ch="hours"></div>', "بتوقيت مصر.") + rcard("📅 الأوردرات بأيام الأسبوع", hb(w.map((x, i) => [esc(x.name), x.orders, ordN(x.orders), i === bw ? "var(--rp-o)" : ""])));
  },
  fun() {
    // people from step to step: «دخلوا» → «حطوا في السلة» → «فتحوا تأكيد الطلب» → «طلبوا»; the product views are counted each time, so
    // they're told per visitor and left out of «أكتر مكان بيقفوا فيه»; every bar against the people who came in
    const f = RP.funnel || [], v = f[0] || 0, st = [["👣", "دخلوا المتجر", v], ["👀", "شافوا منتجات", f[2] || 0], ["🛒", "حطوا في السلة", f[3] || 0], ["📝", "فتحوا تأكيد الطلب", f[4] || 0], ["✅", "طلبوا", f[5] || 0]];
    const from = [0, 0, 0, 2, 3];   // each step against: the people who came in, or the step before it (people only)
    let worst = 0, wr = 2; for (const i of [2, 3, 4]) { const b = st[from[i]][2]; if (b > 0) { const r = st[i][2] / b; if (r < wr) { wr = r; worst = i; } } }
    const sub = i => i === 0 ? plural(f[1] || 0, "زيارة واحدة", "زيارتين", "زيارات", "زيارة") : i === 1 ? (v ? `حوالي ${fmt(Math.round(st[1][2] / v * 10) / 10)} مشاهدة لكل واحد دخل` : "") : `${i > 2 ? pct(st[i][2], st[from[i]][2]) + " من اللي " + (i === 3 ? "حطوا في السلة" : "فتحوا التأكيد") + " · " : ""}${pct(st[i][2], v)} من اللي دخلوا`;
    const say = v ? `من كل <b>${fmt(100)}</b> دخلوا المتجر، <b>${fmt(Math.round(st[4][2] / v * 1000) / 10)}</b> طلبوا.${worst ? ` أكتر مكان بيقفوا فيه: بين «${st[from[worst]][1]}» و«${st[worst][1]}».` : ""}` : "لسه محدش دخل المتجر في الفترة دي.";
    return `<section class="card"><p class="rp-say">${say}</p></section>` + rcard("🛤️ الزباين بتقف فين قبل ما تطلب", `<div class="rp-fun">${st.map((x, i) => `<div class="rp-fs${i === worst ? " w" : ""}"><span class="rp-fi" aria-hidden="true">${x[0]}</span><div class="grow"><div class="row"><b>${x[1]}</b><span class="space"></span><b class="rp-fn">${fmt(x[2])}</b></div><i><b style="width:${Math.min(100, Math.max(1.5, v ? x[2] / v * 100 : 0)).toFixed(1)}%"></b></i><small>${sub(i)}</small></div></div>`).join("")}</div><p class="sm-hint">«شافوا منتجات» بتتعد كل مرة حد بيفتح منتج، فممكن تبقى أكتر من عدد اللي دخلوا.</p>`);
  },
  find() {
    return `<div class="rp-2">${rcard("🔎 أكتر كلمات دوّروا عليها", RP.find.length ? hb(RP.find.map(x => [esc(x[0]), x[1], fmt(x[1])])) : empty("🔎", "لسه محدش دوّر."))}${rcard("🚫 دوّروا ومالقوش", RP.miss.length ? hb(RP.miss.map(x => [esc(x[0]), x[1], fmt(x[1])]), "var(--rp-o)") : empty("✅", "كله لقى حاجة."))}</div><p class="sm-hint">اللي مالقوهوش يا إما منتج تجيبه، يا إما كلمة تضيفها في «كلمات البحث» بتاعة المنتج.</p>`;
  }
};
V.report = {
  async open(body, a) { if (a) RT = a; RP = await get("report", range()); RTP = {}; if (SB.view() === "report") V.report.draw(body); },
  draw(body) {
    RTIP = []; RP.days = allDays(RP); if (!RPT[RT]) RT = "sum";
    const head = `<section class="card rp-head"><div class="rp-hrow"><div class="rp-ttl"><h3>📊 لوحة الإحصائيات</h3><p class="sub">أرقام «متجري» من ${SB.day(RP.from)} لحد ${SB.day(RP.to)}${cmp() ? `، ومقارنة بـ${cmpWord()}` : ""}.</p></div>${chips("rk", [["1", "النهارده"], ["7", "7 أيام"], ["30", "30 يوم"], ["90", "90 يوم"], ["x", "فترة"]], RR.k)}</div>${RR.k === "x" ? `<div class="sm-2 rp-dates">${fld("from", "من", RR.from, { type: "date", x: 'data-ch="rd:from"' })}${fld("to", "لحد", RR.to, { type: "date", x: 'data-ch="rd:to"' })}</div>` : ""}</section>`;
    const side = `<nav class="rp-tabs" role="tablist" aria-label="أقسام التقارير">${RTABS.map(t => `<button type="button" role="tab" aria-selected="${RT === t[0]}" class="${RT === t[0] ? "on" : ""}" data-do="rt:${t[0]}"><span class="rp-ic" aria-hidden="true">${t[1]}</span>${t[2]}</button>`).join("")}</nav>`;
    body.innerHTML = head + `<div class="rp-wrap">${side}<div class="rp-main" role="tabpanel" aria-label="${esc(RTABS.find(t => t[0] === RT)[2])}">${RPT[RT]()}</div><div class="rp-tip" role="tooltip"></div></div>`;
    drawCharts(body); wireTips(body.querySelector(".rp-wrap"));
  },
  ch: { rd: (v, k) => { RR[k] = v; if (RR.from && RR.to) SB.show("report"); } },
  acts: {
    rk: v => { RR.k = v; if (v === "x" && !RR.from) { const o = RR.k; RR.k = "30"; const x = range(); RR = { k: o, ...x }; } SB.show("report"); },
    rt: v => { RT = v; V.report.draw(SB.body()); const w = SB.body().querySelector(".rp-wrap"); if (w && w.getBoundingClientRect().top < 0) w.scrollIntoView({ block: "start" }); },
    tPg: (k, d) => { RTP[k] = (RTP[k] || 0) + +d; V.report.draw(SB.body()); toTop(SB.body().querySelector(`[data-tb="${k}"]`)); }
  }
};

/* ================= the blog ================= */
let BL = null, BG = 0;   /* BG: the page, 10 articles a page */
V.blog = {
  async open(body) { BL = (await get("posts")).list; if (SB.view() === "blog") V.blog.draw(body); },
  draw(body) { const g = pgOf(BL, BG); BG = g.c; body.innerHTML = `<section class="card"><div class="row"><div><h3>المدونات</h3><p class="sub">مقالات بسيطة تجيب زباين من جوجل: إزاي تختاري المقاس، أفكار هدايا، طريقة الاستخدام. أول مقال ينشر «المدونة» في متجرك.</p></div><span class="space"></span><button type="button" class="btn sm" data-do="bEdit:0">${ico("plus")} مقال جديد</button></div>${BL.length ? `<div class="sm-list sm-bll">${g.list.map(x => `<div class="sm-row ${x.hidden ? "dim" : ""}"><span class="sm-th">${x.im ? `<img src="${esc(url(x.im))}" alt="">` : ico("img")}</span><button type="button" class="grow" data-do="bEdit:${x.id}"><b>${esc(x.title)}</b><small>${day(x.at)}</small></button>${x.hidden ? '<span class="sm-pill g">مخفي</span>' : ""}<a class="sm-ic" href="${esc(st().url)}/blog/${esc(x.slug)}" target="_blank" rel="noopener" aria-label="افتحه">${ico("out")}</a></div>`).join("")}</div>${g.pages > 1 ? `<div class="sm-pg">${SB.pgNav(g.c, g.pages, "bPg", SB.pgFrom(g.c, 10, BL.length) + " مقال")}</div>` : ""}` : empty("✍️", "لسه مفيش مقالات.")}</section>`; },
  acts: {
    bPg: d => { BG += +d; V.blog.draw(SB.body()); toTop(SB.body().querySelector(".sm-bll")); },
    bEdit: async id => {
      const x = +id ? await run(null, () => get("post", { id })) : { id: 0, title: "", titleEn: "", body: "", bodyEn: "", im: "", ps: [], hidden: false }; if (!x) return; const en = st().draft.langs !== "ar"; let dirty = false;
      const o = pane({ title: x.id ? "تعديل المقال" : "مقال جديد", cls: "wide", dirty: () => dirty, html: () => `<div class="sm-form">${SB.imgBox("im", x.im, "صورة المقال")}${fld("title", "العنوان", x.title, { max: 140, must: true })}${en ? fld("titleEn", "العنوان بالإنجليزي", x.titleEn, { max: 140, dir: "ltr" }) : ""}${fld("body", "المقال", x.body, { area: 14, max: 30000, hint: "سطر يبدأ بـ ## بيبقى عنوان، وسطر يبدأ بـ - بيبقى نقطة." })}${en ? fld("bodyEn", "المقال بالإنجليزي", x.bodyEn, { area: 10, max: 30000, dir: "ltr" }) : ""}<div class="row"><b>منتجات تظهر تحت المقال: ${fmt(x.ps.length)}</b><span class="space"></span><button type="button" class="btn ghost sm" data-do="bp">اختار منتجات</button></div>${SB.tog("hidden", x.hidden, "مخفي عن الزباين")}</div>`,
        foot: () => `<button type="button" class="btn" data-do="go">احفظ</button>${x.id ? '<span class="space"></span><button type="button" class="btn danger sm" data-do="del">امسحه</button>' : ""}`, after: e => e.querySelector(".sm-p-b").addEventListener("input", () => { dirty = true; }),
        acts: { ibUp: async (k, b) => { const [f] = await SB.pick(); if (f) run(b, async () => { const i = await SB.upload(f, 0, SB.read(o.el).title || x.title, { max: 1600 }); Object.assign(x, SB.read(o.el)); x.im = i.path; dirty = true; o.draw(); }); }, ibDel: () => { Object.assign(x, SB.read(o.el)); x.im = ""; dirty = true; o.draw(); },
          bp: async () => { const had = await SB.prodNames(x.ps.map(Number)), l = await SB.prods({ title: "منتجات المقال", picked: had }); if (l) { Object.assign(x, SB.read(o.el)); x.ps = l.map(y => y.id); dirty = true; o.draw(); } }, go: b => run(b, async () => { const d = SB.read(o.el); const r = await post("post-save", { ...x, ...d, ps: x.ps }); BL = r.list; if (!x.id) BG = 0; dirty = false; o.close(true); V.blog.draw(SB.body()); say("اتحفظ ✅"); }), del: async b => { if (await sure("تمسح المقال ده؟", "امسحه")) run(b, async () => { BL = (await post("post-del", { id: x.id })).list; dirty = false; o.close(true); V.blog.draw(SB.body()); }); } } });
    }
  }
};

/* ================= payment, pickup, branches ================= */
let PW = null, geo = [];
const WAY = { insta: ["إنستاباي", "الاسم على إنستاباي أو الرقم", "name@instapay"], vf: ["محفظة موبايل (فودافون كاش وغيرها)", "رقم المحفظة", "01xxxxxxxxx"], bank: ["تحويل بنكي", "رقم الحساب أو الـ IBAN", "EG..."] };
let dirty = false; const mark = () => { dirty = true; const s = SB.body().querySelector(".sm-save"); if (s) s.classList.add("on"); };
const leave = async () => !dirty || (await sure("فيه تعديلات ماتحفظتش. تسيبها؟", "سيبها") ? (dirty = false, true) : false);
const bar = k => `<div class="sm-save"><span>فيه تعديلات ماتحفظتش</span><button type="button" class="btn" data-do="${k}">احفظ</button></div>`;
V.pay = {
  async open(body) { geo = await SB.geo(); if (SB.view() !== "pay") return; const s = st().settings; PW = { ways: Object.keys(WAY).map(k => ((s.pay || {}).ways || []).find(w => w.k === k) || { k, on: false, to: "", name: "" }), br: (s.branches || []).map(b => ({ ...b })) }; dirty = false; V.pay.draw(body); },
  draw(body) {
    const s = st().settings, p = s.pay || {}, o = s.order || {}, dp = p.deposit || {}, g = o.gift || {};
    body.innerHTML = `<form class="sm-form" data-sub="pSave" data-form>
      <section class="card"><h3>طرق الدفع</h3><p class="sub">الفلوس بتوصلك إنت على طول. إحنا بنظهر للزبون تحوّل فين، وهو بيبعت صورة التحويل، وانت تراجعها من الأوردر.</p>${SB.tog("cod", p.cod !== false, "كاش عند الاستلام")}${fld("codFee", "رسوم الدفع عند الاستلام", o.codFee || "", { mode: "decimal", suf: "ج", hint: "فاضي = من غير رسوم", x: "data-n" })}${PW.ways.map((w, i) => `<div class="sm-box">${SB.tog("w" + i + ".on", w.on, WAY[w.k][0])}<div class="sm-2">${fld("w" + i + ".to", WAY[w.k][1], w.to, { dir: "ltr", max: 80, ph: WAY[w.k][2] })}${fld("w" + i + ".name", "الاسم اللي هيظهر", w.name, { max: 60 })}</div></div>`).join("")}</section>
      <section class="card"><h3>عربون قبل التجهيز</h3><p class="sub">للطلبات كاش عند الاستلام: الزبون يحوّل جزء الأول، والباقي للمندوب. بيقلل الطلبات اللي بترجع.</p>${SB.tog("dep.on", dp.on, "اطلب عربون")}<div class="sm-3"><div class="sm-f"><label>نوعه</label>${SB.sel("dep.kind", [["pct", "نسبة %"], ["amt", "مبلغ"]], dp.kind || "pct")}</div>${fld("dep.value", "كام", dp.value || "", { mode: "decimal", x: "data-n" })}${fld("dep.over", "للطلبات من", dp.over || "", { mode: "decimal", suf: "ج", hint: "فاضي = كل الطلبات", x: "data-n" })}</div><div class="sm-f"><label>من مين</label>${SB.sel("dep.who", [["all", "كل الزباين"], ["new", "اللي لسه ماستلمش منك قبل كده"]], dp.who || "all")}</div></section>
      <section class="card"><h3>الهدايا والمستلم</h3>${SB.tog("gift.on", g.on, "تغليف هدية ورسالة", "الزبون يختارها في صفحة الطلب")}${fld("gift.price", "سعر التغليف", g.price || "", { mode: "decimal", suf: "ج", hint: "فاضي = مجاني", x: "data-n" })}${SB.tog("recv", o.recv, "حد تاني يستلم", "الزبون يكتب اسم ورقم المستلم، مفيدة للهدايا")}</section>
      <section class="card"><div class="row"><div><h3>الفروع والاستلام من المحل</h3><p class="sub">بتظهر في صفحة «تواصل معنا»، ولو فعّلت الاستلام الزبون يختارها من غير شحن.</p></div><span class="space"></span><button type="button" class="btn ghost sm" data-do="brAdd">${ico("plus")} فرع</button></div>${PW.br.map((b, i) => `<div class="sm-box"><div class="sm-2">${fld("b" + i + ".n", "اسم الفرع", b.n, { max: 60, must: true })}<div class="sm-f"><label>المحافظة</label>${SB.sel("b" + i + ".gov", geo.map(x => [x.id, x.ar]), b.gov || 1)}</div></div>${fld("b" + i + ".ad", "العنوان", b.ad, { max: 200 })}<div class="sm-2">${fld("b" + i + ".ph", "التليفون", b.ph, { mode: "tel", dir: "ltr" })}${fld("b" + i + ".hours", "المواعيد", b.hours, { max: 100, ph: "من 10 الصبح لـ 10 بالليل" })}</div>${fld("b" + i + ".map", "لينك الخريطة", b.map, { dir: "ltr", max: 300, ph: "https://maps.app.goo.gl/...", hint: "من خرائط جوجل: مشاركة ثم نسخ الرابط" })}<div class="row">${SB.tog("b" + i + ".pickup", b.pickup !== false, "ينفع الزبون يستلم منه")}<span class="space"></span><button type="button" class="btn danger sm" data-do="brDel:${i}">امسح الفرع</button></div></div>`).join("") || '<p class="sm-hint">مفيش فروع. لو بتبيع أونلاين بس، سيبها فاضية.</p>'}</section>
      ${bar("pSave")}</form>`;
    body.querySelector("[data-form]").addEventListener("input", mark); if (dirty) mark(); if (SB.cardTab) SB.cardTab(body);
  },
  leave, acts: {
    brAdd: () => { keepP(); PW.br.push({ id: "", n: "", gov: 1, ad: "", ph: "", hours: "", map: "", pickup: true }); dirty = true; V.pay.draw(SB.body()); }, brDel: i => { keepP(); PW.br.splice(+i, 1); dirty = true; V.pay.draw(SB.body()); },
    pSave: b => run(b.tagName === "FORM" ? b.querySelector(".sm-save .btn") : b, async () => { const d = keepP(); await post("settings", { settings: { pay: { cod: d.cod, ways: PW.ways, deposit: d.dep }, order: { codFee: d.codFee, gift: d.gift, recv: d.recv }, branches: PW.br } }); dirty = false; say("اتحفظ ✅"); SB.show("pay"); })
  }
};
const keepP = () => { const d = SB.read(SB.body().querySelector("[data-form]")); PW.ways.forEach((w, i) => Object.assign(w, d["w" + i])); PW.br.forEach((b, i) => { Object.assign(b, d["b" + i]); b.gov = +b.gov; }); return d; };

/* ================= «أدوات التتبع»: a page of the dashboard's own menu, outside «متجري» (2026-12-13; before that «قياس الإعلانات») =================
   the pixels, «القياس من السيرفر» (api.js, after the pixels), the catalogue, and what the ads brought: the report's sources, last 30 days */
const AD_SRC = /فيسبوك|إنستجرام|تيك توك|جوجل|سناب|يوتيوب/;
V.ads = {
  async open(body) {
    dirty = false; const px = st().settings.pixel || {};
    body.innerHTML = `<form class="sm-form" data-sub="adsSave" data-form>
      <section class="card"><h3>إعدادات البيكسل</h3><p class="sub">حط رقم الـ Pixel بتاع إعلاناتك، فالمنصة تعرف مين شاف منتج، ومين حط في السلة، ومين اشترى، وتوصّل إعلانك للي هيشتري. كل واحد اختياري، وبيظهروا في صفحة الخصوصية في متجرك.</p><div class="sm-2">${fld("pixel.meta", "Meta Pixel", px.meta, { dir: "ltr", mode: "numeric", max: 20 })}${fld("pixel.tiktok", "TikTok Pixel", px.tiktok, { dir: "ltr", max: 30 })}</div><div class="sm-2">${fld("pixel.snap", "Snapchat Pixel", px.snap, { dir: "ltr", max: 40 })}${fld("pixel.ga", "Google Analytics", px.ga, { dir: "ltr", max: 20, ph: "G-XXXXXXX" })}</div></section>
      <section class="card"><h3>Product Feed و Google Merchant</h3><p class="sub">لينك بيتحدّث لوحده، تحطه في مدير التجارة عند فيسبوك أو في Google Merchant.</p><div class="sm-list"><div class="sm-row"><span class="grow"><b>فيسبوك وإنستجرام</b><small dir="ltr">${esc(st().url)}/feed/facebook.csv</small></span><button type="button" class="btn ghost sm" data-do="copy:${encodeURIComponent(st().url + "/feed/facebook.csv")}">انسخ</button></div><div class="sm-row"><span class="grow"><b>Google Shopping</b><small dir="ltr">${esc(st().url)}/feed/google.xml</small></span><button type="button" class="btn ghost sm" data-do="copy:${encodeURIComponent(st().url + "/feed/google.xml")}">انسخ</button></div></div></section>
      <section class="card ad-got"><div class="row"><h3>تتبع نتائج الحملات الإعلانية</h3><span class="space"></span><button type="button" class="btn ghost sm" data-do="tab:report:srcs">التقرير كله</button></div><p class="sub">الأوردرات في آخر 30 يوم، حسب الزبون جه منين. اللي داخل من إعلان بيتحسب على المنصة بتاعته.</p><div class="ad-got-l"><div class="sm-load" role="status"><i></i> ثانية واحدة...</div></div></section>
      ${bar("adsSave")}</form>`;
    body.querySelector("[data-form]").addEventListener("input", mark);
    if (SB.capiCard) SB.capiCard(body);   // «القياس من السيرفر» (api.js), right after the pixels
    const box = body.querySelector(".ad-got-l"), t = new Date(), f = new Date(); f.setDate(f.getDate() - 29);
    try {
      const r = await get("report", { from: iso(f), to: iso(t) }); if (!box.isConnected) return;
      const l = r.srcs || [], tot = l.reduce((a, g) => a + g[1], 0), ads = l.filter(g => AD_SRC.test(g[0]));
      box.innerHTML = l.length ? `<div class="sm-nums"><div><small>أوردرات من السوشيال والإعلانات</small><b>${fmt(ads.reduce((a, g) => a + g[1], 0))}</b></div><div><small>مبيعاتهم</small><b>${mny(ads.reduce((a, g) => a + g[2], 0))}</b></div><div><small>كل الأوردرات</small><b>${fmt(tot)}</b></div></div>
        <div class="sm-list">${l.slice(0, 8).map(g => `<div class="sm-row"><span class="grow"><b>${esc(g[0])}</b><small>${fmt(g[1])} أوردر · ${mny(g[2])} · اتسلّم ${fmt(g[3])}</small></span></div>`).join("")}</div>`
        : empty("🧭", "مفيش أوردرات في آخر 30 يوم لسه.");
    } catch (e) { if (box.isConnected) box.innerHTML = `<p class="sm-hint">${esc(e.message)}</p>`; }
  },
  leave, acts: {
    adsSave: b => run(b.tagName === "FORM" ? b.querySelector(".sm-save .btn") : b, async () => { const d = SB.read(SB.body().querySelector("[data-form]")); await post("settings", { settings: { pixel: d.pixel } }); dirty = false; say("اتحفظ ✅"); SB.show("ads"); })
  }
};

/* ================= the store's features ================= */
V.feat = {
  async open(body) {
    dirty = false; const s = st().settings, o = s.order || {}, al = s.alerts || {}, rv = s.reviews || {}, ab = s.abandon || {}, wa = st().wa.linked, on = x => (x || {}).on !== false, w = wa ? "" : " (محتاجة رقم واتساب مربوط)";
    body.innerHTML = `<form class="sm-form" data-sub="fSave" data-form>
      <section class="card"><h3>حساب الزبون</h3><p class="sub">الزبون يدخل برقمه وكود على الواتساب، من غير باسورد.</p>${SB.tog("acct.on", on(s.acct), "حسابات الزباين" + w, "طلباته وعناوينه والمرتجعات في مكان واحد")}${SB.tog("order.selfCancel", o.selfCancel !== false, "يلغي طلبه أو يغيّر العنوان بنفسه", "قبل ما يخرج للشحن بس، وبيوصلك تنبيه")}${SB.tog("returns.on", on(s.returns), "يطلب استرجاع أو استبدال من المتجر", "خلال مدة الاسترجاع، وانت اللي بتوافق")}</section>
      <section class="card"><h3>الطلبات الوهمية</h3>${SB.tog("order.otp", o.otp, "كود تأكيد على الواتساب قبل الطلب" + w, "الرقم اللي اتأكد مرة مابيتسألش تاني 60 يوم")}${SB.tog("order.chat", o.chat !== false, "البوت ياخد الطلب من الشات", "بيحسب الإجمالي، والزبون يوافق، فالأوردر يتسجّل عندك")}${SB.tog("order.block", o.block !== false, "الأرقام اللي معلّم عليها «ماتشحنلوش» ماتطلبش", "بتعلّمها من «زبايني»")}</section>
      <section class="card"><h3>التقييمات</h3>${SB.tog("reviews.on", rv.on !== false, "التقييمات في المتجر", "كل تقييم بيستنى موافقتك قبل ما يظهر")}${SB.tog("reviews.anyone", rv.anyone !== false, "أي حد يقدر يقيّم من صفحة المنتج", "بالاسم أو «من غير اسم». اللي اشترى فعلًا بيظهر جنبه «اشترى فعلًا»")}${SB.tog("reviews.store", rv.store !== false, "تقييم المتجر نفسه", "التعامل والتوصيل، في الصفحة الرئيسية وفي آخر أسئلة الواتساب")}${SB.tog("reviews.ask", rv.ask !== false, "اسأل الزبون عن رأيه على الواتساب بعد الاستلام بيومين" + w, "بيبعتله المنتج ويطلب تقييم من 1 لـ 5 ورأيه، ورده بيتسجّل تقييم")}</section>
      <section class="card"><h3>رجّع الزباين</h3>${SB.tog("abandon.on", ab.on !== false, "السلة المتروكة" + w, st().plans.carts ? "رسالة واحدة بلينك السلة للي كتب رقمه وماكمّلش" : "باقتك الحالية مش شاملاها")}<div class="sm-2"><div class="sm-f"><label>تتبعت بعد</label>${SB.sel("abandon.delay", [[30, "نص ساعة"], [60, "ساعة"], [180, "3 ساعات"]], ab.delay || 60)}</div>${fld("abandon.coupon", "كود خصم معاها", ab.coupon, { dir: "ltr", max: 30, hint: "اختياري، ومن أكوادك" })}</div>${SB.tog("restock.on", on(s.restock), "«بلّغني لما يرجع»" + w, st().plans.restock ? "على المنتج الخلصان" : "باقتك الحالية مش شاملاها")}${SB.tog("news.on", on(s.news), "«أخبار المتجر» على الواتساب", "الزبون يكتب رقمه فيدخل قايمة «ابعت عرض»")}</section>
      <section class="card"><h3>تنبيهاتك على الواتساب</h3>${[["cancel", "زبون لغى طلبه"], ["edit", "زبون غيّر عنوانه"], ["return", "طلب استرجاع أو استبدال"], ["pay", "صورة تحويل وصلت"], ["review", "تقييم نجمة أو اتنين"], ["low", "منتج قرب يخلص"]].map(x => SB.tog("alerts." + x[0], al[x[0]] !== false, x[1])).join("")}${fld("alerts.lowAt", "نبّهني لما الكمية توصل", al.lowAt == null ? 3 : al.lowAt, { mode: "numeric", suf: "قطعة", x: "data-n" })}${SB.tog("alerts.shipMsg", al.shipMsg !== false, "ابعت للزبون «اتشحن» برقم التتبع" + w)}</section>
      <section class="card"><h3>التذكير والملخص اليومي</h3><p class="sub">بيوصلوك في 🔔 لوحة التحكم وتطبيق Sellybot، وعلى الواتساب من رقم متجرك لو سايبه شغال.</p>${SB.tog("alerts.daily", al.daily !== false, "ملخص آخر اليوم، الساعة 10 بالليل", "كام زائر وكام أوردر، الأكتر مشاهدة، الزوار جم منين، واللي مستنيك")}${SB.tog("alerts.dailyWa", al.dailyWa !== false, "ابعتهولي على الواتساب كمان" + w)}${SB.tog("alerts.remind", al.remind !== false, "فكّرني بالأوردرات اللي مستنية، الساعة 11 الصبح", "مستنية تأكيدك، أو متأكدة ولسه متشحنتش، أو الزبون اختار يستلمها النهارده. مابيجيش لو مفيش حاجة مستنية.")}${SB.tog("alerts.remindWa", al.remindWa !== false, "ابعتهولي على الواتساب كمان" + w)}${SB.tog("alerts.delivered", al.delivered !== false, "لما شركة الشحن تسلّم أوردر للزبون", "إشعار بس، من غير واتساب")}<button type="button" class="btn ghost sm" data-do="dgSee">👀 شوف شكل الملخص والتذكير دلوقتي</button></section>
      <section class="card"><h3>الأوردرات على Google Sheets</h3><p class="sub">كل أوردر يتكتب في شيت عندك، ويتحدّث لما حالته تتغيّر.</p><details class="sm-kn"><summary>الخطوات (مرة واحدة)</summary><ol class="sm-ol2"><li>افتح شيت جديد، ومن فوق: الإضافات (Extensions) ثم Apps Script.</li><li>امسح اللي مكتوب والصق الكود ده، واحفظ.</li><li>اضغط Deploy ثم New deployment، اختار Web app، وفي «Who has access» اختار Anyone.</li><li>انسخ لينك الـ Web app والصقه تحت.</li></ol><button type="button" class="btn ghost sm" data-do="gsCopy">انسخ الكود</button></details>${fld("sheet.url", "لينك الـ Web app", (s.sheet || {}).url, { dir: "ltr", max: 200, ph: "https://script.google.com/macros/s/.../exec" })}<button type="button" class="btn ghost sm" data-do="gsTry">جرّب</button></section>
      <section class="card"><h3>الفاتورة</h3>${SB.tog("tax.on", (s.tax || {}).on, "متسجّل في الضريبة", "الأسعار شاملة الضريبة، وبتتكتب في الفاتورة")}${fld("tax.pct", "نسبة الضريبة", (s.tax || {}).pct || 14, { mode: "decimal", suf: "%", x: "data-n" })}</section>
      <section class="card"><h3>نسخة من متجرك</h3><p class="sub">منتجاتك وأوردراتك وزباينك وإعداداتك في ملف واحد، تنزّله في أي وقت.</p><a class="btn ghost" href="${API}backup">نزّل النسخة</a></section>
      ${bar("fSave")}</form>`;
    body.querySelector("[data-form]").addEventListener("input", mark);
    if (SB.catFeat) SB.catFeat(body);   // cat.js: moving products, WhatsApp, pre-orders, warehouses
  },
  leave, acts: {
    /* the day's summary and the reminder as they'd go now (api digest: nothing is sent) */
    dgSee: b => run(b, async () => { const r = (await get("digest")), one = (h, x) => x ? `<h4>${h}</h4><div class="sm-quote"><b>${esc(x.title)}</b>${x.lines.map(l => "<br>" + esc(l)).join("")}</div>` : `<h4>${h}</h4><p class="sm-hint">مفيش أوردرات مستنياك دلوقتي، فمش هيوصلك تذكير.</p>`; pane({ title: "شكل الإشعارات", cls: "small", html: () => `<div class="sm-form">${one("🌙 ملخص آخر اليوم (10 بالليل)", r.day)}${one("📦 تذكير الصبح (11 الصبح)", r.remind)}<p class="sm-hint">الأرقام دي بتاعة النهارده لحد دلوقتي.</p></div>` }); }),
    fSave: b => run(b.tagName === "FORM" ? b.querySelector(".sm-save .btn") : b, async () => { const d = SB.read(SB.body().querySelector("[data-form]")); if (d.sheet.url && !/^https:\/\/script\.google\.com\/macros\/s\/.+\/exec$/.test(d.sheet.url.trim())) throw new Error("لينك الشيت مش مظبوط. لازم يخلص بـ /exec."); d.abandon.delay = +d.abandon.delay; await post("settings", { settings: d }); dirty = false; say("اتحفظ ✅"); SB.show("feat"); }),
    gsCopy: () => SB.copy(GS, "الكود اتنسخ"), gsTry: b => run(b, async () => { const r = await post("sheet-try", { url: SB.body().querySelector('[data-k="sheet.url"]').value.trim() }); say(r.ok ? "اتكتب سطر تجربة في الشيت ✅" : "الشيت مارّدش: " + r.why, !r.ok); })
  }
};
const GS = `function doPost(e) {
  var b = JSON.parse(e.postData.contents), s = SpreadsheetApp.getActiveSpreadsheet().getSheets()[0];
  var H = ["order","date","status","name","phone","phone2","governorate","city","address","items","products","discount","delivery","fees","total","paid","payment","coupon","tracking","note","source"];
  var T = ["رقم الطلب","التاريخ","الحالة","الاسم","الموبايل","موبايل تاني","المحافظة","المدينة","العنوان","المنتجات","سعر المنتجات","الخصم","الشحن","رسوم","الإجمالي","المدفوع","الدفع","الكود","رقم التتبع","ملاحظة","المصدر"];
  var lock = LockService.getScriptLock(); lock.waitLock(20000);
  if (s.getLastRow() === 0) { s.appendRow(T); s.setFrozenRows(1); }
  var ids = s.getLastRow() > 1 ? s.getRange(2, 1, s.getLastRow() - 1, 1).getValues().map(function (r) { return String(r[0]); }) : [];
  b.orders.forEach(function (o) {
    var row = H.map(function (k) { var v = o[k] === undefined || o[k] === null ? "" : o[k]; return typeof v === "string" && /^[=+\\-@0]/.test(v) ? "'" + v : v; }), i = ids.indexOf(String(o.order));
    if (i >= 0) s.getRange(i + 2, 1, 1, row.length).setValues([row]); else { s.appendRow(row); ids.push(String(o.order)); }
  });
  lock.releaseLock();
  return ContentService.createTextOutput("ok");
}`;

/* ================= an order taken by phone ================= */
SB.newOrder = async done => {
  const g = await SB.geo(), o = { items: [], name: "", phone: "", phone2: "", gov: 1, city: "", address: "", note: "", ship: "", off: "", pay: "cod", branch: "" }, ck = "own-" + Date.now().toString(36) + Math.random().toString(36).slice(2, 8), br = (st().settings.branches || []).filter(b => b.pickup !== false), ways = ((st().settings.pay || {}).ways || []).filter(w => w.on); let dirtyO = false;
  const keep = () => { const d = SB.read(p.el); Object.assign(o, d, { gov: +d.gov || o.gov }); }, sum = () => o.items.reduce((a, i) => a + i.price * i.q, 0);
  const p = pane({
    title: "أوردر جديد", cls: "wide", dirty: () => dirtyO, html: () => `<div class="sm-form"><section class="card in"><div class="row"><h4>المنتجات</h4><span class="space"></span><button type="button" class="btn ghost sm" data-do="add">${ico("plus")} منتج</button></div>${o.items.map((i, k) => `<div class="sm-ol"><span class="sm-th">${i.img ? `<img src="${esc(i.img)}" alt="">` : ico("img")}</span><div class="grow"><b>${esc(i.name)}</b><small>${esc(i.opts || "")}</small></div><span class="sm-stk"><button type="button" data-do="q:${k}:-1" aria-label="قلّل">−</button><b>${fmt(i.q)}</b><button type="button" data-do="q:${k}:1" aria-label="زوّد">+</button></span><b>${mny(i.price * i.q)}</b></div>`).join("") || '<p class="sm-hint">ضيف أول منتج.</p>'}${o.items.length ? `<p class="sm-tot2">المنتجات: <b>${mny(sum())}</b></p>` : ""}</section>
      <div class="sm-2">${fld("name", "اسم الزبون", o.name, { max: 80, must: true })}${fld("phone", "الموبايل", o.phone, { mode: "tel", dir: "ltr", must: true, ph: "01xxxxxxxxx" })}</div>${br.length ? `<div class="sm-f"><label>الاستلام</label>${SB.sel("branch", [["", "توصيل"], ...br.map(b => [b.id, "من " + b.n])], o.branch)}</div>` : ""}<div class="sm-2"><div class="sm-f"><label>المحافظة</label>${SB.sel("gov", g.map(x => [x.id, x.ar]), o.gov)}</div>${fld("city", "المدينة أو الحي", o.city, { max: 60 })}</div>${fld("address", "العنوان بالتفصيل", o.address, { area: 2, max: 300, must: true })}${fld("note", "ملاحظة", o.note, { max: 400 })}
      <div class="sm-3">${fld("ship", "سعر الشحن", o.ship, { mode: "decimal", suf: "ج", hint: "فاضي = سعر المحافظة" })}${fld("off", "خصم", o.off, { mode: "decimal", suf: "ج" })}<div class="sm-f"><label>الدفع</label>${SB.sel("pay", [["cod", "كاش عند الاستلام"], ...ways.map(w => [w.k, WAY[w.k][0]])], o.pay)}</div></div>${SB.tog("paid", o.paid, "مدفوع خلاص")}${SB.tog("confirmed", o.confirmed !== false, "متأكد", "لو شلتها بيبقى «جديد»")}${SB.tog("tell", o.tell, "ابعتله رسالة التأكيد على الواتساب", "للأوردر اللي لسه مش متأكد")}</div>`,
    foot: () => '<button type="button" class="btn" data-do="go">سجّل الأوردر</button>', after: e => e.querySelector(".sm-p-b").addEventListener("input", () => { dirtyO = true; }),
    acts: {
      add: async () => { keep(); const x = await SB.prods({ one: true, title: "ضيف منتج" }); if (!x) return; const f = await get("product", { id: x.id }), vs = f.vars.filter(v => v.active); const add = v => { const e = o.items.find(i => i.v === v.id); if (e) e.q++; else o.items.push({ v: v.id, q: 1, name: f.name, opts: v.o.join(" / "), price: num(v.price == null ? f.price : v.price), img: f.images[0] ? SB.src(f.images[0].path) : "" }); dirtyO = true; p.draw(); }; if (vs.length <= 1) return add(vs[0] || f.vars[0]); const q = pane({ title: f.name, cls: "small", html: () => `<div class="sm-form">${vs.map(v => `<button type="button" class="btn ghost" data-do="v:${v.id}">${esc(v.o.join(" / "))} · ${mny(v.price == null ? f.price : v.price)} · ${f.track ? "باقي " + fmt(v.stock) : "متاح"}</button>`).join("")}</div>`, acts: { v: id => { q.close(true); add(vs.find(v => v.id === +id)); } } }); },
      q: (k, d) => { keep(); const i = o.items[+k]; i.q += +d; if (i.q < 1) o.items.splice(+k, 1); p.draw(); },
      go: b => run(b, async () => { keep(); const r = await post("order-new", { items: o.items.map(i => ({ v: i.v, q: i.q })), name: o.name, phone: o.phone, gov: o.gov, city: o.city, address: o.address, note: o.note, pay: o.pay, branch: o.branch || "", paid: o.paid, confirmed: o.confirmed, tell: o.tell, ck, ...(String(o.ship).trim() !== "" ? { ship: num(o.ship) } : {}), ...(num(o.off) > 0 ? { off: num(o.off) } : {}) }); dirtyO = false; p.close(true); say("اتسجّل أوردر #" + r.no + " ✅"); await SB.reload(); if (done) done(r.id); })
    }
  });
};
/* «تسليم جزئي» */
SB.partial = (o, done) => {
  const l = o.lines.map(x => ({ ...x, t: x.q }));
  const p = pane({ title: "تسليم جزئي", cls: "small", html: () => `<div class="sm-form"><p class="sm-hint">الزبون خد كام من كل منتج؟ الباقي بيرجع للمخزون والإجمالي بيتحسب من تاني.</p>${l.map((x, i) => `<div class="sm-ol"><div class="grow"><b>${esc(x.name)}</b><small>${esc(x.opts)} · من ${fmt(x.q)}</small></div><span class="sm-stk"><button type="button" data-do="t:${i}:-1" aria-label="قلّل">−</button><b>${fmt(x.t)}</b><button type="button" data-do="t:${i}:1" aria-label="زوّد">+</button></span></div>`).join("")}</div>`, foot: () => '<button type="button" class="btn" data-do="go">اتسلّم كده</button>', acts: { t: (i, d) => { const x = l[+i]; x.t = Math.max(0, Math.min(x.q, x.t + +d)); p.draw(); }, go: b => run(b, async () => { await post("order-part", { id: o.id, items: l.map(x => ({ i: x.i, q: x.t })) }); p.close(true); say("اتسجّل ✅"); await SB.reload(); done(); }) } });
};
/* the transfer's picture on an order */
SB.payReview = (o, ok, done) => { const p = pane({ title: ok ? "التحويل وصل" : "التحويل مش مظبوط", cls: "small", html: () => `<div class="sm-form">${ok ? fld("amount", "المبلغ اللي وصلك", o.dep || o.total, { mode: "decimal", suf: "ج", x: "data-n" }) + (o.status === "new" ? SB.tog("confirm", true, "أكّد الأوردر") : "") : fld("note", "إيه المشكلة؟ (الزبون هيشوفها)", "", { area: 2, max: 200, ph: "مثلًا: المبلغ ناقص 50 جنيه" })}${SB.tog("tell", true, "ابعتله على الواتساب")}</div>`, foot: () => `<button type="button" class="btn ${ok ? "" : "danger"}" data-do="go">${ok ? "وصل" : "ابعتله"}</button>`, acts: { go: b => run(b, async () => { await post("pay-review", { id: o.id, ok, ...SB.read(p.el) }); p.close(true); await SB.reload(); done(); }) } }); };
SB.printUrl = (kind, ids) => window.open(API + "print&kind=" + kind + "&ids=" + ids.join(","), "_blank", "noopener");
})();
