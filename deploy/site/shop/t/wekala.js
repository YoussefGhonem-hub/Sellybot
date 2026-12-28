/* وكالة: a store that BUYS from the customer (scrap: copper, brass, aluminium, iron, cardboard, plastic; used furniture, appliances,
   air conditioners, phones). No cart and no order anywhere (the engine's SH.cat.buy, W.BUY): a price is what the store pays, from that much
   per unit (p.x.unit: kilo, ton, piece, unit, metre), up to p.x.to, or «السعر بعد المعاينة» when the owner left it 0. The customer types
   about how much on a scale's lit readout, sees his message printed like a weighing ticket, and sends it on the store's WhatsApp; or he
   gathers several things with their quantities in «قايمة البيع» and sends them in one message. Nothing here adds up a total: the final
   price is the merchant's, after weighing or seeing it. */
(() => {
const F = { c: "all", so: "", n: 24 };
const t = T.wekala = {
  id: "wekala",
  f: "family=Badeen+Display&family=Noto+Sans+Arabic:wght@400;500;600;700;800&family=Big+Shoulders:wght@600;700;800&family=Doto:wght@800;900",
  fd: ["'Noto Sans Arabic',Tahoma,sans-serif", "'Big Shoulders','Arial Narrow',Arial,sans-serif"],
  ft: ["'Noto Sans Arabic',Tahoma,sans-serif", "'Noto Sans Arabic',ui-sans-serif,system-ui,'Segoe UI',Arial,sans-serif"],
  tk: {
    light: { bg: "#e6ebed", bg2: "#dbe2e5", card: "#f8fafb", fg: "#16222a", mut: "#4c5b63", line: "#cdd6da", line2: "#9fb0b7", ac: "#9c4a1a", on: "#ffffff", hi: "#1d6b60", hif: "#ffffff", led: "#10171b", ledf: "#ffb238", ledm: "#5c4b2c", tkt: "#faf2d6", tktf: "#2a2418", tktm: "#5f5236", hd: "#f8fafb", shc: "22,34,42", r: "10px", rl: "16px" },
    dark: { bg: "#0f1518", bg2: "#141c20", card: "#172126", fg: "#e6ecee", mut: "#a3b3ba", line: "#26333a", line2: "#3d4e57", ac: "#e08a4f", on: "#1a0f08", hi: "#6cc3b2", hif: "#0c1a17", led: "#070b0d", ledf: "#ffb238", ledm: "#4d3f24", tkt: "#efe5c2", tktf: "#2a2418", tktm: "#5f5236", hd: "#131b1f", shc: "0,0,0", r: "10px", rl: "16px" }
  },
  acMin: { light: 3, dark: 3 },
  sw: ["#9c4a1a", "#1d6b60", "#16222a", "#7a5a12"]
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i);
const has2 = v => !!(v && (Array.isArray(v) ? v[0] || v[1] : v));
const O = (k, d) => { const v = (LK().opts || {})["wekala." + k]; return v == null || v === "" || (Array.isArray(v) && !has2(v)) ? d : v; };
const tx = v => Array.isArray(v) ? (has2(v) ? _(v) : "") : v ? String(v) : "";
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const DEMO = () => !!BOOT.demo;
const AND = () => S.lang === "en" ? ", " : "، ";
/* a weighing scale, the list's mark */
const SCALE = `<svg class="i" viewBox="0 0 24 24" aria-hidden="true"><path d="M3.5 20.5h17"/><path d="M5.5 20.5 7 11h10l1.5 9.5"/><path d="M12 11V5.5"/><path d="M8 5.5h8"/><path d="M10 15.5h4"/></svg>`;
/* ---- how much: a number in the item's own unit (core.js UNITS, unitT) ---- */
const STEP = { kg: [5, [10, 50, 100, 500]], ton: [0.5, [1, 2, 5, 10]], pc: [1, [1, 2, 5, 10]], dev: [1, [1, 2, 3, 5]], m: [5, [10, 50, 100, 200]] };
const stepOf = p => STEP[unitK(p)] || (p.un ? [1, [1, 5, 10, 50]] : STEP.kg);
const qn = s => { const v = parseFloat(String(s == null ? "" : s).replace(/[٠-٩]/g, d => "٠١٢٣٤٥٦٧٨٩".indexOf(d)).replace(/[٫,]/g, ".").replace(/[^\d.]/g, "")); return v > 0 && v < 1e7 ? Math.round(v * 100) / 100 : 0; };
const qT = (p, q) => q ? `${num(q)} ${unitT(p, 1)}` : "";
const Q0 = () => S.ui.wkq || (S.ui.wkq = {});   // what was typed on this visit, by item
const noteV = () => S.ui.wkn || "";
const areaV = () => String(ls.get("wk-area", "") || "");
/* ---- prices: what the store pays ---- */
const chosen = p => { const s = sel(p); return p.o.map((o, i) => s[i] ? valN(p, i, s[i]) : "").filter(Boolean).join(AND()); };
const loOf = p => { const v = p.o.length ? varOf(p, sel(p)) : null; return v ? v.pr : p.lo; };
const priceH = (p, cls) => {
  const x = loOf(p), to = +(p.x && p.x.to) || 0, pn0 = tx(p.x && p.x.pn);
  if (!(x > 0)) return `<div class="wkpr none ${cls || ""}"><b>${_("السعر بعد المعاينة", "Price after inspection")}</b>${pn0 ? `<small class="pn">${esc(pn0)}</small>` : ""}</div>`;
  return `<div class="wkpr ${cls || ""}"><span class="fr">${_("من", "from")}</span><b class="v">${num(x)}</b><span class="cu">${_("ج.م", "EGP")} <i>/ ${esc(unitT(p))}</i></span>${to > x ? `<small class="to">${_("لحد", "up to")} ${mt(to)}</small>` : ""}${pn0 ? `<small class="pn">${esc(pn0)}</small>` : ""}</div>`;
};
/* ---- «قايمة البيع» on this phone: [[id, quantity], …] in the order they were added (L() gives them as { id: quantity }) ---- */
const LA = () => { const v = ls.get("wk-list", []); return Array.isArray(v) ? v.filter(x => Array.isArray(x) && x.length === 2).map(x => [String(x[0]), x[1]]) : []; };
const L = () => Object.fromEntries(LA());
const setL = l => { const o = LA().map(x => x[0]).filter(id => l[id] != null); for (const id of Object.keys(l)) if (!o.includes(id)) o.push(id); ls.set("wk-list", o.map(id => [id, l[id]])); };
const listIds = () => LA().map(x => x[0]).filter(id => P(id));
const inL = id => L()[id] != null;
const listBtn = () => { const n = listIds().length; return `<button class="ic wklb" data-a="wklist" aria-label="${_("قايمة البيع", "Your list")}${n ? ` (${n})` : ""}">${SCALE}<span class="n" data-wn${n ? "" : " hidden"}>${num(n)}</span></button>`; };
const bar = () => { const n = listIds().length; return `<div class="wkbar" data-bagbar${n ? "" : " hidden"}><button data-a="wklist">${SCALE}<span>${_("قايمة البيع", "Your list")} <b>${num(n)}</b></span><em>${_("ابعتها", "Send it")}</em></button></div>`; };
const saveL = () => {
  const n = listIds().length;
  document.querySelectorAll("#st [data-wn]").forEach(e => { e.textContent = num(n); e.hidden = !n; });
  document.querySelectorAll("#st .wklb").forEach(e => e.setAttribute("aria-label", _("قايمة البيع", "Your list") + (n ? ` (${n})` : "")));
  const b = document.querySelector("#st [data-bagbar]"); if (b) b.outerHTML = bar();
};
const listMsg = () => { const l = L(), a = areaV().trim(); return _("أهلًا، عايز أبيع الحاجات دي:", "Hello, I would like to sell these:") + "\n" + listIds().map((id, i) => { const p = P(id), q = qn(l[id]); return `${i + 1}. ${_(p.n)}${q ? ": " + _("حوالي", "about") + " " + qT(p, q) : ""}`; }).join("\n") + (a ? "\n" + _("منطقتي: ", "My area: ") + a : "") + "\n" + SH.url; };
/* ---- one item's message: what it is, about how much, a note, the area, its link ---- */
const msg = p => {
  const q = qn(Q0()[p.id]), n = noteV().trim().replace(/[.\s]+$/, ""), a = areaV().trim().replace(/[.\s]+$/, ""), c = chosen(p);
  const head = [c, q ? _("الكمية حوالي ", "about ") + qT(p, q) : ""].filter(Boolean).join(AND()), tail = [n, a ? _("منطقتي: ", "My area: ") + a : ""].filter(Boolean).join(". ");
  return askText(p, head + (head && tail ? ". " : "") + tail);
};
const ticket = p => {
  const q = qn(Q0()[p.id]), n = noteV().trim(), a = areaV().trim(), c = chosen(p);
  return `<div class="tk"><p class="tk0"><b>${_("رسالتك للمحل", "Your message")}</b><span>${E(SH.name)}</span></p><dl><div><dt>${_("عايز أبيع", "Selling")}</dt><dd>${pn(p)}${c ? ` <small>(${esc(c)})</small>` : ""}</dd></div><div><dt>${_("الكمية", "How much")}</dt><dd class="${q ? "" : "nil"}">${q ? _("حوالي", "about") + " " + esc(qT(p, q)) : _("اكتبها على الشاشة", "type it on the display")}</dd></div>${a ? `<div><dt>${_("المنطقة", "Area")}</dt><dd>${esc(a)}</dd></div>` : ""}${n ? `<div class="wd"><dt>${_("ملاحظة", "Note")}</dt><dd>${esc(n)}</dd></div>` : ""}</dl><p class="tk1">${_("السعر النهائي بعد الوزن والمعاينة", "The final price comes after weighing and inspection")}</p><i class="bc" aria-hidden="true"></i></div>`;
};
const sendBtn = (p, at) => SH.contact.wa ? `<a class="cta wkwa" id="wkgo-${at}" href="${esc(wa(msg(p)))}" target="_blank" rel="noopener">${ico("wa")} ${_("ابعت على واتساب", "Send on WhatsApp")}</a>` : DEMO() ? `<button class="cta wkwa" data-a="wkdemo">${ico("wa")} ${_("ابعت على واتساب", "Send on WhatsApp")}</button>` : "";
const keepBtn = p => `<button class="gho wkkp" data-a="wkkeep:${p.id}" aria-pressed="${inL(p.id)}">${inL(p.id) ? ico("check") + " " + _("حدّث القايمة", "Update the list") : SCALE + " " + _("ضيفه للقايمة", "Add to the list")}</button>`;
const others = p => { const l = [SH.contact.phone ? `<a class="lk" href="tel:${esc(SH.contact.phone)}">${ico("phone")} ${_("اتصل بينا", "Call us")}</a>` : "", SH.chat.on ? `<button class="lk" data-a="bot:${esc(_(`عايز أبيع ${p.n[0]}`, `I want to sell ${pnt(p)}`).replace(/:/g, " "))}">${ico("chat")} ${_("اسأل المساعد", "Ask the assistant")}</button>` : ""].filter(Boolean); return l.length ? `<div class="wkoth">${l.join("")}</div>` : ""; };
/* the scale: a lit readout to type how much on, ready amounts, a note, the area, and the ticket the message prints on */
const scale = (p, at, fresh) => {
  const q = Q0()[p.id] || "", pre = stepOf(p)[1];
  return `<div class="wksc" data-at="${at}"><div class="wkdsp"><span class="lb" id="wkl-${at}">${_("الكمية تقريبًا", "About how much")}</span><div class="rd" dir="ltr"><button class="wkpm" data-a="wkst:${p.id}:-1" aria-label="${_("أقل", "Less")}">${ico("minus")}</button><input id="wkq-${at}" class="dg" inputmode="decimal" autocomplete="off" maxlength="9" value="${esc(q)}" placeholder="0" data-i="wkq:${p.id}" aria-labelledby="wkl-${at}" aria-describedby="wku-${at}"><b class="u" id="wku-${at}">${esc(unitT(p, 1))}</b><button class="wkpm" data-a="wkst:${p.id}:1" aria-label="${_("أكتر", "More")}">${ico("plus")}</button></div><div class="wkpre" role="group" aria-label="${_("كميات جاهزة", "Quick amounts")}">${pre.map(v => `<button data-a="wkset:${p.id}:${v}" aria-pressed="${qn(q) === v}">${num(v)} <small>${esc(unitT(p, 1))}</small></button>`).join("")}</div></div>`
    + `<div class="wkfs"><label class="wkf"><span>${_("ملاحظة", "A note")} <small>${_("(اختياري)", "(optional)")}</small></span><textarea id="wkn-${at}" rows="2" maxlength="220" data-i="wkn" placeholder="${esc(_("مثلًا: النوع أو الحالة", "e.g. the kind or its condition"))}">${esc(noteV())}</textarea></label><label class="wkf"><span>${_("منطقتك", "Your area")} <small>${_("(اختياري)", "(optional)")}</small></span><input id="wka-${at}" maxlength="60" data-i="wka" value="${esc(areaV())}" placeholder="${esc(_("مثلًا: مدينة نصر", "e.g. Nasr City"))}" autocomplete="address-level2"></label></div>`
    + `<div class="wktk${fresh ? " pr" : ""}" id="wktk-${at}" aria-live="polite">${ticket(p)}</div><div class="wkgo">${sendBtn(p, at)}${keepBtn(p)}</div>${others(p)}</div>`;
};
/* after a keystroke: only the ticket, the link and the ready amounts change (the field keeps its focus) */
const refresh = () => { const at = S.ui.wkAt || {}; for (const k in at) { const p = P(at[k]); if (!p || !$("wktk-" + k)) continue; U("wktk-" + k, ticket(p)); const g = $("wkgo-" + k); if (g) g.href = wa(msg(p)); const q = qn(Q0()[p.id]); document.querySelectorAll(`#st .wksc[data-at="${k}"] .wkpre button`).forEach((b, i) => b.setAttribute("aria-pressed", String(stepOf(p)[1][i] === q))); } const lg = $("wklgo"); if (lg) lg.href = wa(listMsg()); };
const setQ = (id, v) => { Q0()[id] = v ? String(v) : ""; const at = S.ui.wkAt || {}; for (const k in at) if (String(at[k]) === String(id)) { const e = $("wkq-" + k); if (e && e.value !== Q0()[id]) e.value = Q0()[id]; } refresh(); };
/* ---- the parts of the page ---- */
const optsH = p => p.o.map((o, gi) => { const s = sel(p); return `<div class="wkop" id="og${gi}"><p><b>${E(o.n)}</b>${s[gi] ? `: <span>${esc(valN(p, gi, s[gi]))}</span>` : ""}</p><div class="zs">${o.v.map((v, vi) => `<button data-a="os:${p.id}:${gi}:${vi}" aria-pressed="${s[gi] === v[0]}" class="${canVal(p, gi, v[0]) ? "" : "wkx"}">${E(v)}</button>`).join("")}</div></div>`; }).join("");
const row = p => `<li class="wkr${p.av ? "" : " off"}" data-p="${p.id}"><a class="th" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(p.im[0], "", "", "80px")}</a><div class="nm"><h3><a ${lnk(p)}>${pn(p)}</a></h3>${inL(p.id) ? `<small class="inl">${SCALE}${qn(L()[p.id]) ? _("في قايمتك: ", "In your list: ") + esc(qT(p, qn(L()[p.id]))) : _("في قايمتك", "In your list")}</small>` : ""}${p.av ? "" : `<small class="na">${_("مش بنشتريه دلوقتي", "Not buying now")}</small>`}</div><i class="ld" aria-hidden="true"></i>${priceH(p)}${p.av ? `<button class="wkqb" data-a="wkask:${p.id}" aria-label="${_("ابعت الكمية", "Send how much")}: ${esc(pnt(p))}">${SCALE}<span>${_("ابعت الكمية", "Send how much")}</span></button>` : ""}</li>`;
const cnt = n => _(n === 1 ? "حاجة واحدة" : n === 2 ? "حاجتين" : n <= 10 ? `${n} حاجات` : `${n} حاجة`, n === 1 ? "1 item" : `${n} items`);
const SO = [["", "ترتيب المحل", "Store order"], ["new", "الأحدث", "Newest"], ["az", "بالاسم", "By name"]];
const sortL = l => F.so === "az" ? [...l].sort((a, b) => pnt(a).localeCompare(pnt(b), S.lang === "en" ? "en" : "ar")) : sortBy(l, F.so);
const sorter = () => `<label class="wkso"><span class="sr">${_("الترتيب", "Sort")}</span><select data-c="wkso" aria-label="${_("الترتيب", "Sort")}">${SO.map(x => `<option value="${x[0]}"${F.so === x[0] ? " selected" : ""}>${_(x[1], x[2])}</option>`).join("")}</select></label>`;
let CUR = [];
const rowsIn = () => `<ul class="wkrows">${CUR.slice(0, F.n).map(row).join("")}</ul>${CUR.length > F.n ? `<button class="gho wkmr" data-a="wkmore">${_(`وريني كمان (${CUR.length - F.n})`, `Show more (${CUR.length - F.n})`)}</button>` : ""}`;
const rowsH = l => { CUR = l; return `<div id="wkrws">${rowsIn()}</div>`; };
const honest = () => `<p class="wkhon">${ico("ruler")} ${_("الأسعار دي بتبدأ من الرقم ده للوحدة اللي جنبه، والسعر النهائي بعد الوزن والمعاينة.", "These prices start from the number shown, per the unit next to it. The final price comes after weighing and inspection.")}</p>`;
const board = () => {
  const ks = t.cats.filter(k => inCat(k.id).length); if (F.c !== "all" && !ks.some(k => k.id === F.c)) F.c = "all";
  const l = sortL(inCat(F.c));
  return `<section class="wkbd" id="wkboard"><div class="wkw"><header class="wkbh"><div><h2>${_("أسعار الشراء", "What we pay")}</h2>${honest()}</div>${t.P.length > 8 ? sorter() : ""}</header>${ks.length > 1 ? `<div class="wktb" role="group" aria-label="${_("الأقسام", "Sections")}"><button data-a="wkcat:all" aria-pressed="${F.c === "all"}">${_("الكل", "All")} <small>${num(t.P.length)}</small></button>${ks.map(k => `<button data-a="wkcat:${k.id}" aria-pressed="${F.c === k.id}">${E(k.n)} <small>${num(inCat(k.id).length)}</small></button>`).join("")}</div>` : ""}${l.length ? rowsH(l) : `<p class="mutp">${_("لسه مافيش حاجات هنا.", "Nothing here yet.")}</p>`}</div></section>`;
};
const facts = () => {
  const a = tx(O("area", null)), h = tx(O("hours", null)), l = [a && [ico("pin"), _("بنشتري في ", "We buy in ") + esc(a)], O("pickup", false) === true && [ico("truck"), _("بنيجي نشيل من عندك", "We come and pick it up")], O("inspect", false) === true && [SCALE, _("معاينة ووزن عندك", "We inspect and weigh at your place")], h && [ico("clock"), esc(h)]].filter(Boolean);
  return l.length ? `<ul class="wkfx">${l.map(x => `<li>${x[0]}<span>${x[1]}</span></li>`).join("")}</ul>` : "";
};
/* the hero: the headline on the start side, the owner's picture (or three of the items) with a scale's readout under it that shows the prices one by one */
const ledL = () => t.P.filter(p => p.av && p.lo > 0).sort((a, b) => (b.ft ? 1 : 0) - (a.ft ? 1 : 0)).slice(0, 8);
const ledH = p => `<span class="nm">${pn(p)}</span><span class="vv"><b class="dg">${num(p.lo)}</b><span class="un">${_("ج.م", "EGP")}/${esc(unitT(p, 1))}</span></span>`;
const hero = () => {
  const h = LK().hero || {}, ti = has2(h.title) ? E(h.title) : _("عندك إيه تبيعه؟", "Got something to sell?"), tx0 = has2(h.text) ? E(h.text) : _("أسعارنا مكتوبة قدامك. اختار الحاجة، اكتب الكمية، وابعتها لنا على واتساب. السعر النهائي بعد الوزن والمعاينة.", "Our prices are right here. Pick the item, type about how much, and send it to us on WhatsApp. The final price comes after weighing and inspection.");
  const go = h.link ? link(h.link) : `href="#wkboard" data-a="wkgo"`;
  const b2 = SH.contact.wa ? `<a class="gho wkh2" href="${esc(wa(askText(null)))}" target="_blank" rel="noopener">${ico("wa")} ${_("ابعت على واتساب", "Send on WhatsApp")}</a>` : SH.chat.on ? `<button class="gho wkh2" data-a="bot:">${ico("chat")} ${_("اسأل المساعد", "Ask the assistant")}</button>` : "";
  const leds = O("led", true) !== false ? ledL() : [], pics = t.P.filter(p => p.im[0]).slice(0, 3);
  const vis = h.img ? `<div class="pic">${pict(h)}</div>` : pics.length ? `<div class="pic col c${pics.length}">${pics.map(p => `<a ${lnk(p)} tabindex="-1" aria-hidden="true">${im(p.im[0], "", "", "(min-width:900px) 22vw, 33vw")}</a>`).join("")}</div>` : "";
  return `<section class="wkhero${vis ? "" : " flat"}"><div class="wkw hw"><div class="ht"><h1>${ti}</h1><p class="lead">${tx0}</p><div class="hb"><a class="cta wkh1" ${go}>${E(has2(h.btn) ? h.btn : ["شوف أسعارنا", "See our prices"])}</a>${b2}</div>${facts()}</div>${vis || leds.length ? `<div class="wkhv">${vis}${leds.length ? `<div class="wkled" aria-hidden="true"><span class="lb">${_("بنشتري", "We pay")}</span><span class="wksl" id="wkled">${ledH(leds[0])}</span>${leds.length > 1 ? `<span class="dots">${leds.map((x, i) => `<i${i ? "" : ` class="on"`}></i>`).join("")}</span>` : ""}</div>` : ""}</div>` : ""}</div></section>`;
};
const kinds = () => { const l = t.cats.filter(k => inCat(k.id).length); return l.length > 1 ? `<section class="wkkd"><div class="wkw"><h2>${_("بنشتري إيه؟", "What we buy")}</h2><div class="kd${l.length > 4 ? " many" : ""}">${l.map(k => { const ps = inCat(k.id), fp = ps.find(p => p.im[0]), pic = k.im || (fp && fp.im[0]); return `<a class="k" href="${url("list", k.id)}" data-a="go:list:${k.id}">${im(pic, "", "", "(min-width:900px) 22vw, 46vw")}<span><b>${E(k.n)}</b><small>${cnt(ps.length)}</small></span></a>`; }).join("")}</div></div></section>` : ""; };
const steps = () => {
  if (O("steps", true) === false) return "";
  const pu = O("pickup", false) === true, ins = O("inspect", false) === true;
  const l = [[_("اختار الحاجة واكتب الكمية", "Pick it and type how much"), _("تقريبًا، بالكيلو أو بالقطعة أو بالجهاز", "Roughly: by the kilo, the piece or the unit")],
    [SH.contact.wa || DEMO() ? _("ابعتها على واتساب", "Send it on WhatsApp") : _("ابعتها للمحل", "Send it to the store"), _("رسالة واحدة فيها كل حاجة، أو قايمة بكذا حاجة", "One message with everything, or a list of several things")],
    [pu && ins ? _("بنيجي نعاين ونوزن عندك", "We come, inspect and weigh") : pu ? _("بنيجي نشيل من عندك", "We come and pick it up") : ins ? _("معاينة ووزن عندك", "We inspect and weigh at your place") : _("الوزن والمعاينة", "Weighing and inspection"), _("والسعر النهائي بيتحدد ساعتها", "And the final price is set then")]];
  return `<section class="wkst"><div class="wkw"><h2>${_("إزاي تبيع لنا", "How to sell to us")}</h2><ol>${l.map((x, i) => `<li><b class="wkno">${num(i + 1)}</b><div><h3>${x[0]}</h3><p>${x[1]}</p></div></li>`).join("")}</ol></div></section>`;
};
/* the owner's trust lines, without the new store's selling ones (cash on delivery, returns, delivery to the door) */
const SELLING = ["الدفع عند الاستلام", "استبدال واسترجاع خلال 14 يوم", "توصيل لباب البيت"];
const trustH = () => { const l = (LK().trust || []).filter(x => !SELLING.includes((x.t || [])[0])); return (LK().sections || []).some(s => s.t === "trust" && s.on !== false) && l.length ? `<div class="wkw"><ul class="trustk">${l.map(x => `<li>${ico(x.i === "truck" ? "truck" : x.i === "phone" ? "phone" : x.i === "star" ? "star" : x.i === "gift" ? "gift" : x.i === "shield" ? "shield" : "check")}<span>${E(x.t)}</span></li>`).join("")}</ul></div>` : ""; };
const visit = () => {
  const hrs = tx(O("hours", null)), br = SH.branches || [], ways = askWays(null), ad = !br.length && SH.contact && SH.contact.address || "";
  if (!br.length && !ways && !hrs && !ad) return "";
  return `<section class="wkvs"><div class="wkw vw"><div class="vt"><h2>${br.length || ad ? _("فين تلاقينا", "Where to find us") : _("كلّمنا", "Talk to us")}</h2>${ad ? `<p class="hrs">${ico("pin")} ${esc(ad)}</p>` : ""}${hrs ? `<p class="hrs">${ico("clock")} ${esc(hrs)}</p>` : ""}${br.length ? `<div class="brs">${br.map(b => `<div><b>${esc(b.n)}</b>${b.ad ? `<p>${ico("pin")} ${esc(b.ad)}</p>` : ""}${b.hours ? `<p>${ico("clock")} ${esc(b.hours)}</p>` : ""}${b.map ? `<a class="lk" href="${esc(b.map)}" target="_blank" rel="noopener nofollow">${_("افتح الخريطة", "Open the map")}</a>` : ""}</div>`).join("")}</div>` : ""}</div>${ways ? `<div class="vb">${ways}</div>` : ""}</div></section>`;
};
/* ---- the sheets ---- */
const sheetH = (p, fresh) => `<div class="in wks"><div class="wksh">${im(p.im[0], "", "", "72px")}<div><h3>${pn(p)}</h3>${priceH(p, "sm")}</div></div>${optsH(p)}${scale(p, "sh", fresh)}</div>`;
const listS = () => {
  const ids = listIds();
  if (!ids.length) return `<div class="in wkls emp"><span class="e0">${SCALE}</span><p>${_("لسه مافيش حاجة في القايمة. اختار من الأسعار، اكتب الكمية، ودوس «ضيفه للقايمة».", "Nothing in your list yet. Pick from our prices, type how much, and press «Add to the list».")}</p><button class="gho" data-a="wkgo">${_("شوف أسعارنا", "See our prices")}</button></div>`;
  const l = L();
  return `<div class="in wkls"><ol class="tkl">${ids.map(id => { const p = P(id), q = qn(l[id]); return `<li><a class="th" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(p.im[0], "", "", "56px")}</a><div class="wkln"><a ${lnk(p)}><b>${pn(p)}</b></a><small>${pr(p)}</small></div><label class="lq" dir="ltr"><input inputmode="decimal" maxlength="9" value="${q ? q : ""}" placeholder="0" data-i="wklq:${p.id}" id="wklq-${p.id}" aria-label="${_("الكمية تقريبًا", "About how much")}: ${esc(pnt(p))}"><span>${esc(unitT(p, 1))}</span></label><button class="ic" data-a="wkrm:${p.id}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("x")}</button></li>`; }).join("")}</ol>`
    + `<label class="wkf"><span>${_("منطقتك", "Your area")} <small>${_("(اختياري)", "(optional)")}</small></span><input id="wka-ls" maxlength="60" data-i="wka" value="${esc(areaV())}" placeholder="${esc(_("مثلًا: مدينة نصر", "e.g. Nasr City"))}" autocomplete="address-level2"></label>`
    + `<div class="wkgo">${SH.contact.wa ? `<a class="cta wkwa" id="wklgo" href="${esc(wa(listMsg()))}" target="_blank" rel="noopener">${ico("wa")} ${_(`ابعت القايمة على واتساب (${ids.length})`, `Send the list on WhatsApp (${ids.length})`)}</a>` : DEMO() ? `<button class="cta wkwa" data-a="wkdemo">${ico("wa")} ${_(`ابعت القايمة على واتساب (${ids.length})`, `Send the list on WhatsApp (${ids.length})`)}</button>` : askWays(null) || `<p class="mutp">${_("المحل لسه ماحطّش رقم للتواصل.", "The store hasn't added a number yet.")}</p>`}</div><p class="wkhon">${_("السعر النهائي بعد الوزن والمعاينة.", "The final price comes after weighing and inspection.")}</p><button class="lk wkclr" data-a="wkclr">${_("فضّي القايمة", "Clear the list")}</button></div>`;
};
let opened = 0;
t.askP = id => {
  const p = id ? P(id) : null;
  if (!p) return sheet(() => `<div class="in wkas">${askWays(null) || (DEMO() ? `<button class="cta w wkwa" data-a="wkdemo">${ico("wa")} ${_("ابعت على واتساب", "Send on WhatsApp")}</button>` : `<p class="mutp">${_("المحل لسه ماحطّش رقم للتواصل.", "The store hasn't added a number yet.")}</p>`)}</div>`, "bottom", ["ابعت على واتساب", "Send on WhatsApp"]);
  if (!p.av) return A.go("p", p.id);
  S.ui.wkAt = { ...(S.ui.wkAt || {}), sh: p.id }; opened = Date.now();
  sheet(() => sheetH(p, !still() && Date.now() - opened < 400), "bottom", ["ابعت الكمية", "Send how much"], "wkov");
};
/* ---- a product's own page ---- */
const ui = p => S.ui.wkP === p.id ? S.ui.wk0 : (S.ui.wkP = p.id, S.ui.wk0 = { i: 0 });
let ledT = 0;
const ledGo = () => {
  clearInterval(ledT); const el = $("wkled"), l = ledL(); if (!el || l.length < 2 || still()) return; let i = 0;
  ledT = setInterval(() => { const e = $("wkled"); if (!e) return clearInterval(ledT); if (document.hidden || e.closest(".wkled").matches(":hover")) return; i = (i + 1) % l.length; e.classList.add("out"); setTimeout(() => { e.innerHTML = ledH(l[i]); e.classList.remove("out"); document.querySelectorAll("#st .wkled .dots i").forEach((d, j) => d.classList.toggle("on", j === i)); }, 220); }, 3200);
};
Object.assign(t, {
  init() { },
  hd: () => { const a = S.view === "list" ? S.arg || "all" : "", tp = CATS[a] && CATS[a].p || a; return `<header class="wkhd"><div class="wkw h0">${hb.menu()}${brand("wkwm")}<nav class="nv" aria-label="${_("الأقسام", "Sections")}"><a href="${url("list", "all")}" data-a="go:list:all" class="${a === "all" ? "on" : ""}">${_("كل الأسعار", "All prices")}</a>${menuItems().filter(x => x.t !== "home" && x.t !== "offers" && x.t !== "track").map(x => mLink(x, x.cat && x.cat.id === tp ? "on" : "")).join("")}</nav><div class="ut">${hb.search()}${hb.lang()}${hb.theme()}${listBtn()}</div></div></header>${bar()}`; },
  home: () => `${hero()}${kinds()}${board()}${steps()}${trustH()}<div class="wkw wksx">${secs(["cats", "budget", "sale", "best", "new", "slider", "trust"])}</div>${visit()}${revSec()}`,
  list: a => {
    const k = CATS[a], l = sortL(inCat(a === "sale" ? "all" : a || "all")), sb = k ? (k.p && CATS[k.p] ? CATS[k.p].sub : k.sub) : [];
    return `<section class="wkbd lst"><div class="wkw">${k ? crumbs(null, k) : ""}<header class="wkbh"><div><h1>${k ? E(k.n) : _("كل الأسعار", "All our prices")}</h1>${k && _(k.d || ["", ""]) ? `<p class="mutp">${E(k.d)}</p>` : ""}${honest()}</div><div class="lr"><span class="cn">${cnt(l.length)}</span>${l.length > 6 ? sorter() : ""}</div></header>${sb.length ? `<div class="wktb">${sb.map(s => `<a class="${s.id === a ? "on" : ""}" href="${url("list", s.id)}" data-a="go:list:${s.id}">${E(s.n)}</a>`).join("")}</div>` : ""}${l.length ? rowsH(l) : `<p class="mutp">${_("لسه مافيش حاجات هنا.", "Nothing here yet.")}</p>`}</div></section>${steps()}${visit()}`;
  },
  pdp: p => {
    S.ui.wkAt = { ...(S.ui.wkAt || {}), pg: p.id };
    const u = ui(p), ims = p.im.length ? p.im : [null], k = Math.min(u.i, ims.length - 1), top = CATS[p.top], rel = (p.rel.length ? p.rel.map(P).filter(Boolean) : inCat(p.c)).filter(x => x !== p).slice(0, 6);
    return `<div class="wkw">${crumbs(p)}</div><div class="wkw wkp"><div class="gal"><button class="g0" data-a="zoom:${p.id}:${k}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(ims[k], pnt(p), "", "(min-width:900px) 50vw, 100vw")}</button>${ims.length > 1 ? `<div class="tn">${ims.map((x, j) => `<button data-a="wkmi:${j}" aria-pressed="${j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(x, "", "", "80px")}</button>`).join("")}</div>` : ""}</div><div class="wkin">${top ? `<a class="wksec" href="${url("list", top.id)}" data-a="go:list:${top.id}">${E(top.n)}</a>` : ""}<h1>${pn(p)}</h1>${priceH(p, "big")}${p.av ? "" : `<p class="na">${_("مش بنشتري الحاجة دي دلوقتي. لو عندك حاجة شبهها، ابعت لنا نشوفها.", "We aren't buying this right now. If you have something like it, send it to us and we'll have a look.")}</p>`}${optsH(p)}${p.av ? scale(p, "pg") : `<div class="wkalt">${askWays(p)}</div>`}${facts()}<div class="de">${descr(p)}</div>${specs(p)}<div class="shr">${share(p)}</div></div></div>${p.rv ? revBox(p) : `<i class="rvk" hidden></i>`}${rel.length ? `<section class="wkbd rel"><div class="wkw"><header class="wkbh"><h2>${_("حاجات تانية بنشتريها", "More we buy")}</h2></header><ul class="wkrows">${rel.map(row).join("")}</ul></div></section>` : ""}`;
  },
  views: { cart: () => t.home() },
  bagbar: bar,
  after: v => { saveL(); if (v === "home") ledGo(); else clearInterval(ledT); },
  chg: { wkso: v => { F.so = v; F.n = 24; R(true); } },
  inp: {
    wkq: (v, id) => { Q0()[id] = v; refresh(); },
    wkn: v => { S.ui.wkn = String(v).slice(0, 220); refresh(); },
    wka: v => { ls.set("wk-area", String(v).slice(0, 60)); refresh(); },
    wklq: (v, id) => { const l = L(); if (l[id] == null) return; l[id] = qn(v); setL(l); refresh(); }
  },
  act: {
    wkask: id => t.askP(id),
    add: id => t.askP(id), quick: id => t.askP(id),   /* the engine's cards (search, «pick» sections): «ابعت الكمية», never a bag */
    ask: () => t.askP(null),
    wkst: (id, d) => { const p = P(id); if (!p) return; const [st, pre] = stepOf(p), q = qn(Q0()[id]); setQ(id, +d > 0 ? (q ? Math.round((q + st) / st) * st : pre[0]) : Math.max(0, Math.round((q - st) / st) * st) || ""); },
    wkset: (id, v) => setQ(id, +v),
    wkkeep: id => { const p = P(id); if (!p) return; const l = L(), was = l[id] != null; l[id] = qn(Q0()[id]); setL(l); saveL(); toast(was ? _("الكمية اتحدّثت في القايمة", "Updated in your list") : _("اتضاف لقايمة البيع", "Added to your list"), _("شوف القايمة", "View"), "wklist"); if (window.RS && $("ovl")) RS(); R(true); },
    wklist: () => sheet(listS, "end", ["قايمة البيع", "Your list"], "wklov"),
    wkrm: id => { const l = L(); delete l[String(id)]; setL(l); saveL(); if (window.RS && $("ovl")) RS(); R(true); },
    wkclr: () => { setL({}); saveL(); if (window.RS && $("ovl")) RS(); R(true); },
    wkgo: () => { closeS(true); if (S.view !== "home") A.go("home"); setTimeout(() => HL("#wkboard"), 80); },
    wkcat: c => { F.c = c; F.n = 24; const e = $("wkboard"); if (e) { e.outerHTML = board(); } else R(true); },
    wkmore: () => { F.n += 24; U("wkrws", rowsIn()); },
    wkmi: j => { ui(P(S.arg)).i = +j; R(true); },
    wkdemo: () => toast(_("ده متجر تجريبي: الرسالة مش بتتبعت لحد. في متجرك هتروح على واتساب محلك على طول.", "This is a sample store: nothing is sent. In your store it goes straight to your WhatsApp."))
  }
});
})();
