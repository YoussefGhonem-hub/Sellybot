/* سُفرة: a restaurant's menu. Sections with a bar of tabs that follows the page, every dish with its picture, a short line and its
   price, and a + that puts it in; a dish with sizes or questions opens its own sheet (the size, a note for the kitchen, how many).
   The order waits in a bar at the bottom. The place says by itself whether it's open now, from the owner's hours in Cairo time, and
   while it's closed it can still be looked at but not ordered from (the owner's «shut»), or ordered for when it opens. */
(() => {
const t = T.sofra = {
  id: "sofra",
  f: "family=Lalezar&family=Readex+Pro:wght@300;400;500;600;700",
  fd: ["'Lalezar',serif", "'Lalezar',serif"], ft: ["'Readex Pro',Tahoma,sans-serif", "'Readex Pro',Arial,sans-serif"],
  tk: { light: { bg: "#fbf6ee", fg: "#24170f", mut: "#6e5d50", line: "#ecdfcc", line2: "#cfbca2", card: "#ffffff", ac: "#c8361b", hi: "#e9a23b", tile: "#f4e9d8", ok: "#22744a", r: "14px", rl: "22px", rb: "999px" }, dark: { bg: "#16110d", fg: "#f6ece0", mut: "#b6a493", line: "#2e251d", line2: "#4c3e31", card: "#201813", ac: "#ff6b4a", hi: "#f0b450", tile: "#2a2019", ok: "#5cc985", r: "14px", rl: "22px", rb: "999px" } },
  sw: ["#c8361b", "#1f6f50", "#a2560e", "#7a2e8a"]
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), all = q => document.querySelectorAll("#st " + q);
const O = (k, d) => { const v = (LK().opts || {})["sofra." + k]; return v === undefined || v === null || v === "" ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;

/* ---- open or closed: the owner's hours, Cairo time ---- */
const HR = h => { h = +h; return _(h === 0 ? "12 بالليل" : h < 3 ? h + " بالليل" : h < 5 ? h + " الفجر" : h < 12 ? h + " الصبح" : h === 12 ? "12 الضهر" : h < 15 ? (h - 12) + " الضهر" : h < 18 ? (h - 12) + " العصر" : (h - 12) + " بالليل", (h % 12 || 12) + (h < 12 ? " am" : " pm")); };
const DAY = [["الحد", "Sunday"], ["الاتنين", "Monday"], ["التلات", "Tuesday"], ["الأربع", "Wednesday"], ["الخميس", "Thursday"], ["الجمعة", "Friday"], ["السبت", "Saturday"]];
const cairo = () => { try { const p = new Intl.DateTimeFormat("en-US", { timeZone: "Africa/Cairo", hour: "numeric", hourCycle: "h23", weekday: "short" }).formatToParts(new Date()), g = k => (p.find(x => x.type === k) || {}).value; return { h: (+g("hour") || 0) % 24, d: ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"].indexOf(g("weekday")) }; } catch (e) { const d = new Date(); return { h: d.getHours(), d: d.getDay() }; } };
const hours = () => { if (O("h24", false) === true) return { o: 0, c: 0, off: O("off", null) == null ? -1 : +O("off") }; const o = O("open", null), c = O("close", null); return o == null || c == null ? null : { o: +o, c: +c, off: O("off", null) == null ? -1 : +O("off") }; };
const openAt = (H, h, d) => { const day = !(H.o === H.c) && H.c < H.o && h < H.c ? (d + 6) % 7 : d, inH = H.o === H.c || (H.c < H.o ? h >= H.o || h < H.c : h >= H.o && h < H.c); return inH && day !== H.off; };
/* {on, till} or {on: false, h, in: days from today}; null = no hours given */
const state = () => {
  const H = hours(); if (!H) return null; const { h, d } = cairo();
  if (openAt(H, h, d)) return { on: true, till: H.o === H.c ? null : H.c };
  for (let i = 1; i <= 24 * 8; i++) { const hh = (h + i) % 24, dd = (d + Math.floor((h + i) / 24)) % 7; if (openAt(H, hh, dd)) return { on: false, h: hh, in: Math.floor((h + i) / 24), d: dd }; }
  return { on: false, h: -1 };
};
const whenT = s => s.h < 0 ? "" : (s.in === 0 ? _("النهارده", "today") : s.in === 1 ? _("بكرة", "tomorrow") : _("يوم ", "on ") + _(DAY[s.d])) + _(" الساعة ", " at ") + HR(s.h);
const shut = () => { const s = state(); return !!s && !s.on && O("shut", true) !== false; };
const late = () => { const s = state(); return !!s && !s.on && O("shut", true) === false; };
const shutT = () => { const s = state(); return _("مقفولين دلوقتي", "We're closed now") + (s && s.h >= 0 ? _("، بنفتح ", ", opening ") + whenT(s) : ""); };
const stKey = () => { const s = state(); return s ? (s.on ? "1" : "0") + (s.h || "") : ""; };
const pill = () => { const s = state(); if (!s) return ""; return s.on ? `<span class="pl0 on"><i></i>${_("مفتوح دلوقتي", "Open now")}${s.till == null ? _(" · 24 ساعة", " · 24 hours") : _(" · لحد ", " · until ") + HR(s.till)}</span>` : `<span class="pl0"><i></i>${_("مقفول دلوقتي", "Closed now")}${s.h >= 0 ? " · " + _("بنفتح ", "opens ") + whenT(s) : ""}</span>`; };
const chips = () => {
  const s = SH.ship, eta = +O("eta", 0), mn = +(SH.order || {}).min || 0, fee = s.over === 0 ? _("التوصيل مجاني", "Free delivery") : s.mode === "ask" ? _("التوصيل بيتحدد مع التأكيد", "Delivery fee on confirmation") : s.mode === "zones" && s.zones.length ? _("التوصيل من ", "Delivery from ") + mt(Math.min(s.fee, ...s.zones.filter(z => !z.off).map(z => z.f))) : _("التوصيل ", "Delivery ") + mt(s.fee);
  return `<div class="sfi">${pill()}${eta ? `<span>${ico("clock")} ${_(`حوالي ${eta} دقيقة`, `About ${eta} min`)}</span>` : ""}<span>${ico("truck")} ${fee}</span>${mn > 0 ? `<span>${ico("cash")} ${_("أقل طلب ", "Minimum ")}${mt(mn)}</span>` : ""}</div>`;
};
const shutNote = () => shut() ? `<p class="sfn">${ico("clock")} ${shutT()}. ${_("المنيو قدامك، والطلب بيفتح أول ما نفتح.", "The menu is here; ordering opens when we do.")}</p>` : late() ? `<p class="sfn lt">${ico("clock")} ${_("مقفولين دلوقتي، وطلبك هيتجهز أول ما نفتح ", "We're closed now; your order will be made when we open ")}${whenT(state())}.</p>` : "";

/* ---- a dish's small facts: vegetarian, spicy, for how many, calories ---- */
const CHI = '<path d="M15.2 6.4c2.6.5 4.4 2.8 3.8 5.7-.9 4.5-6.2 8.4-12.3 8.4-1.2 0-1.5-.9-.6-1.5 3.7-2.3 5.3-5 6.3-8.6.5-1.9 1.2-3.3 2.8-4Z"/><path d="M15.2 6.4c0-1.7.9-2.9 2.6-3.4"/>';
const chili = () => `<svg class="i chi" viewBox="0 0 24 24" aria-hidden="true">${CHI}</svg>`;
const HOT = [null, ["حار شوية", "A little spicy"], ["حار", "Spicy"], ["حار نار", "Very spicy"]];
const veg = p => p.x.veg === true || p.x.veg === "true";
const tags = (p, long) => {
  const L = [], hot = Math.min(3, +p.x.hot || 0), ppl = +p.x.ppl || 0, kc = +p.x.kcal || 0;
  if (veg(p)) L.push(`<span class="tg v" title="${_("نباتي", "Vegetarian")}">${ico("leaf")}${long ? _("نباتي", "Vegetarian") : `<i class="sr">${_("نباتي", "Vegetarian")}</i>`}</span>`);
  if (hot) L.push(`<span class="tg h" title="${E(HOT[hot])}">${chili().repeat(hot)}${long ? E(HOT[hot]) : `<i class="sr">${E(HOT[hot])}</i>`}</span>`);
  if (ppl) L.push(`<span class="tg">${_(`يكفي ${ppl}`, `Serves ${ppl}`)}</span>`);
  if (long && kc) L.push(`<span class="tg">${_(`${num(kc)} سعر حراري`, `${num(kc)} kcal`)}</span>`);
  return L.length ? `<p class="tgs">${L.join("")}</p>` : "";
};

/* a dish's badge on the menu: an offer or sold out, not «جديد» on every dish of a menu typed in one day */
const bdg = p => { const h = badge(p); return /class="bdg (new|best|low)"/.test(h) ? "" : h; };
/* ---- what's in the order: how many of each dish ---- */
let Q = {}; const count = () => { Q = {}; C().forEach(l => { Q[l.id] = (Q[l.id] || 0) + l.q; }); };
const inQ = p => Q[p.id] || 0;
const simple = p => !p.o.length && !p.ask.length;   /* nothing to choose: + puts it straight in */
const ctl = p => { const n = inQ(p); return simple(p) && n ? `<span class="qc"><button data-a="sm:${p.id}" aria-label="${_("قلّل", "Less")} ${esc(pnt(p))}">${ico(n <= p.mn ? "trash" : "minus")}</button><b>${n}</b><button data-a="sp:${p.id}" aria-label="${_("زوّد", "More")} ${esc(pnt(p))}">${ico("plus")}</button></span>` : `<button class="ad" data-a="sp:${p.id}" aria-label="${_("ضيف", "Add")} ${esc(pnt(p))}">${n ? `<b>${n}</b>` : ico("plus")}</button>`; };
const paint = () => { count(); all("[data-ctl]").forEach(e => { const p = P(e.dataset.ctl), n = p && String(inQ(p)); if (p && e.dataset.k !== n) { e.dataset.k = n; e.innerHTML = ctl(p); } }); };

/* ---- the menu ---- */
const row = p => { const ex = tx2(p.x.sh), pic = p.im[0]; return `<article class="dr${pic ? "" : " np"}${p.av ? "" : " out"}" data-p="${p.id}"><div class="dt"><h3><a ${lnk(p)}>${pn(p)}</a></h3>${ex ? `<p class="ds">${esc(ex)}</p>` : ""}${tags(p)}<p class="dp">${p.av ? pr(p) : `<span class="so">${_("خلص النهارده", "Sold out today")}</span>`}</p></div>${pic ? `<a class="dim" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(pic, "", "", "(min-width:820px) 180px, 124px")}${bdg(p)}</a>` : ""}${p.av ? `<div class="dq" data-ctl="${p.id}" data-k="${inQ(p)}">${ctl(p)}</div>` : ""}</article>`; };
const bestL = () => O("best", true) === false ? [] : window.best(10).filter(p => p.av && (p.sd > 0 || p.ft));
const card = p => `<article class="bc" data-p="${p.id}"><a class="bci" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(p.im[0], "", "", "(min-width:820px) 260px, 62vw")}</a><div class="bct"><h3><a ${lnk(p)}>${pn(p)}</a></h3><p class="dp">${pr(p)}</p></div><div class="dq" data-ctl="${p.id}" data-k="${inQ(p)}">${ctl(p)}</div></article>`;
/* the sections: each category (its sub-categories as their own), then what has none */
const groups = () => {
  const out = [];
  t.cats.forEach(k => { const subs = k.sub.filter(s => inCat(s.id).length); if (subs.length) { const set = new Set(); subs.forEach(s => { const l = inCat(s.id); l.forEach(p => set.add(p)); out.push({ id: s.id, n: s.n, d: s.d, l }); }); const rest = inCat(k.id).filter(p => !set.has(p)); if (rest.length) out.unshift({ id: k.id, n: k.n, d: k.d, l: rest }); } else { const l = inCat(k.id); if (l.length) out.push({ id: k.id, n: k.n, d: k.d, l }); } });
  const seen = new Set(out.flatMap(g => g.l)), rest = t.P.filter(p => !seen.has(p)); if (rest.length) out.push({ id: "0", n: out.length ? ["أصناف تانية", "More"] : ["المنيو", "Menu"], l: rest });
  return out;
};
const tabsOf = () => { const b = bestL(), s = window.sale(); return [...(b.length > 1 ? [{ id: "top", n: ["الأكتر طلبًا", "Most ordered"] }] : []), ...(s.length ? [{ id: "sale", n: ["العروض", "Offers"] }] : []), ...groups()]; };
const tabs = cur0 => { const l = tabsOf(); return l.length > 1 ? `<nav class="tabs" aria-label="${_("أقسام المنيو", "Menu sections")}"><div class="tw" data-k="tw">${l.map((g, i) => `<a href="${g.id === "top" || g.id === "0" ? url("home") : url("list", g.id)}" data-a="mt:${g.id}" data-r="${g.id}" aria-current="${cur0 ? g.id === cur0 : i === 0}">${E(g.n)}</a>`).join("")}</div></nav>` : ""; };
const sec = (g, cls) => { const c = window.cap(g.l, "s" + g.id); return `<section class="ms ${cls || ""}" id="ms-${g.id}"><header><h2>${E(g.n)}</h2>${g.d && _(g.d) ? `<p>${E(g.d)}</p>` : ""}</header><div class="dl">${c.l.map(row).join("")}</div>${c.b}</section>`; };   // W.cap: a section of thousands in steps
const menu = () => { const b = bestL(), s = window.sale(); return `<div class="mnu ${shut() ? "shut" : ""}" id="menu">${shutNote()}${b.length > 1 ? `<section class="ms bst" id="ms-top"><header><h2>${_("الأكتر طلبًا", "Most ordered")}</h2></header><div class="bs">${b.map(card).join("")}</div></section>` : ""}${s.length ? sec({ id: "sale", n: ["العروض", "Offers"], l: s }, "sl") : ""}${groups().map(g => sec(g)).join("") || `<p class="mutp">${_("المنيو لسه بيتجهّز.", "The menu is being prepared.")}</p>`}</div>`; };
// the cover: «الصورة الكبيرة», or the slider's first picture when there's none (a store that only filled the slider still opens on a dish)
const hero = () => { const L = LK().hero || {}, h = L.img ? L : ((typeof window.slides === "function" ? window.slides() : []).find(x => x.img) || L), ti = _(h.title || ["", ""]) || _(SH.name), tx = _(h.text || ["", ""]); return `<section class="hr0 ${h.img ? "" : "np"}">${h.img ? `<div class="hri">${pict(h)}</div>` : ""}<div class="hrt"><h1>${esc(ti)}</h1>${tx ? `<p>${esc(tx)}</p>` : ""}${chips()}</div></section>`; };
const TOP = ["slider", "marquee", "banner", "hot"], OWN = ["cats", "new", "best", "sale", "pick", "budget"], REST = ["look", "text", "ba", "faq", "video", "ugc", "revs", "posts", "trust"];
const jump = (id, smooth) => { const e = $("ms-" + id), sc = $("sc"), hd = document.querySelector("#st .hd"), tb = document.querySelector("#st .tabs"); if (!e || !sc) return; const off = (hd ? hd.offsetHeight : 0) + (tb ? tb.offsetHeight : 0) + 6; sc.scrollTo({ top: sc.scrollTop + e.getBoundingClientRect().top - sc.getBoundingClientRect().top - off, behavior: smooth && !still() ? "smooth" : "auto" }); };

/* ---- one dish: its sheet and its page share the same panel ---- */
const NOTE = () => _("ملاحظة: ", "Note: ");
const askT = p => { const v = S.ask[p.id] || {}; return p.ask.map((a, i) => v[i] ? _(a.n) + ": " + (a.k === "pic" ? SH.img + v[i] : String(v[i]).trim()) : "").filter(Boolean).join(" · "); };
const askGap = p => p.ask.findIndex((a, i) => a.req && !String((S.ask[p.id] || {})[i] || "").trim());
const reset = p => { if (S.ui.sid === p.id) return; S.ui.sid = p.id; S.ui.sq = p.mn || 1; S.ui.sn = ""; const s = sel(p); p.o.forEach((o, i) => { if (!s[i]) { const v = o.v.find(x => canVal(p, i, x[0])); if (v) s[i] = v[0]; } }); };
const sizes = p => p.o.map((o, gi) => { const s = sel(p), one = p.o.length === 1; return `<div class="og sz" id="og${gi}"><b class="sgh">${E(o.n)}</b><div class="szl">${o.v.map((v, vi) => { const can = canVal(p, gi, v[0]), x = one && p.vs.find(y => y.vals[0] === v[0]); return `<button data-a="os:${p.id}:${gi}:${vi}" aria-pressed="${s[gi] === v[0]}" class="${can ? "" : "no"}"${can ? "" : ` aria-label="${E(v)} ${_("خلص", "sold out")}"`}><i class="rd"></i><span>${E(v)}</span>${x && p.hi > p.lo ? `<small>${m(x.pr)}</small>` : !can ? `<small>${_("خلص", "Sold out")}</small>` : ""}</button>`; }).join("")}</div><p class="err" id="oe${gi}" role="alert"></p></div>`; }).join("");
const panel = (p, h) => {
  const s = sel(p), v = varOf(p, s), q = S.ui.sq || p.mn || 1, ex = tx2(p.x.sh), sh = shut();
  return `${h ? `<${h} class="pnm">${pn(p)}</${h}>` : ""}${ex ? `<p class="ds">${esc(ex)}</p>` : ""}${tags(p, 1)}<p class="pp">${pr(p, s)}</p>${stockLine(p, v)}${p.av ? `${sizes(p)}${window.askUI(p)}${O("note", true) !== false ? `<label class="fl nt">${_("ملاحظة للمطبخ (اختياري)", "A note for the kitchen (optional)")}<input data-i="sn" id="snI" maxlength="120" placeholder="${_("زي: من غير بصل، الصوص على جنب", "e.g. no onions, sauce on the side")}" value="${esc(S.ui.sn || "")}"></label>` : ""}<div class="pq"><b>${_("العدد", "How many")}</b><span class="stp"><button data-a="sq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${q}</b><button data-a="sq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span></div>${sh ? `<p class="sfn">${ico("clock")} ${shutT()}</p>` : ""}<button class="cta w sadd" data-a="sadd:${p.id}"${sh ? " disabled" : ""}>${_("ضيف للطلب", "Add to order")} · ${m((v ? v.pr : p.lo) * q)}</button>` : ""}`;
};
const open = id => { const p = P(id); if (!p) return; need(p); reset(p); sheet(() => `<div class="dsh">${p.im[0] ? `<div class="dshi">${im(imOf(p, sel(p)), pnt(p), "", "(min-width:700px) 640px, 100vw")}</div>` : ""}<div class="in">${panel(p, null)}${descr(p)}<a class="lk" href="${url("p", p.id)}" data-a="dpage:${p.id}">${_("صفحة الطبق", "The dish's page")}</a></div></div>`, "bottom", () => pn(p), "dov"); };

/* ---- the order ---- */
const noteOf = l => (l.x || "").split(" · ").find(x => x.startsWith(NOTE())) || "";
const noteUI = l => { if (O("note", true) === false) return ""; const n = noteOf(l).slice(NOTE().length); return S.ui.fe === l.k ? `<form class="ne" data-s="ne:${l.i}"><input id="neI" maxlength="120" value="${esc(n)}" placeholder="${_("زي: من غير بصل", "e.g. no onions")}" aria-label="${_("ملاحظة للمطبخ", "A note for the kitchen")}" autofocus><button class="gho sm">${_("حفظ", "Save")}</button></form>` : `<button class="lk ne0" data-a="ne:${l.i}">${ico("pen")} ${n ? `<span>${esc(n)}</span>` : _("ملاحظة للمطبخ", "A note for the kitchen")}</button>`; };
const setNote = (i, txt) => { txt = String(txt || "").trim().slice(0, 120); const L = C().map(l => { if (l.i !== +i) return l; const rest = (l.x || "").split(" · ").filter(x => x && !x.startsWith(NOTE())); return { ...l, x: [...rest, ...(txt ? [NOTE() + txt] : [])].join(" · ") }; }), out = []; L.forEach(l => { const k = l.v + "|" + l.x + "|" + (l.g || ""), e = out.find(z => z.k === k); if (e) e.q += l.q; else out.push({ k, v: l.v, q: l.q, x: l.x || "", g: l.g || "" }); }); S.ui.fe = null; setCart(out.map(l => ({ v: l.v, q: l.q, x: l.x, g: l.g }))); };
const order = () => { const L = C(), b = bill(), mn = b.stop === "min" ? b.min : 0, sh = shut(); if (!L.length) return `<div class="in oc emp"><p class="oe">${ico("bag")}</p><p>${_("طلبك لسه فاضي. اختار من المنيو وهيتجمّع هنا.", "Your order is empty. Pick from the menu and it gathers here.")}</p><button class="cta" data-a="close">${_("شوف المنيو", "See the menu")}</button></div>`; return `<div class="in oc">${shutNote()}<ul class="ol">${L.map(l => { const p = P(l.id), o = (l.o || []).map(x => _(x)).filter(Boolean), rest = (l.x || "").split(" · ").filter(x => x && !x.startsWith(NOTE())); return `<li class="${l.err ? "bad" : ""}">${l.im && l.im.p ? `<span class="oli">${im(l.im, "")}</span>` : ""}<div class="olb"><div class="olr"><b>${pn(p)}</b><span>${l.old > l.pr ? `<s>${m(l.old * l.q)}</s> ` : ""}${m(l.pr * l.q)}</span></div>${o.length || rest.length ? `<small>${esc([...o, ...rest].join(_("، ", ", ")))}</small>` : ""}${l.err ? `<p class="err">${errT(l.err)}</p>` : ""}${noteUI(l)}<div class="olq">${step(l.i, l)}<button class="ic" data-a="rm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("trash")}</button></div></div></li>`; }).join("")}</ul>${upBox(2)}<div class="otl">${window.freeBar()}<div class="tot"><span>${_("الأصناف", "Items")}</span><b>${m(b.s)}</b></div>${b.offs.map(o => `<div class="tot dsc"><span>${E(o.n)}</span><b>−${m(o.a)}</b></div>`).join("")}${mn ? `<p class="err">${_(`أقل طلب ${mt(mn)}، ضيف ${mt(Math.max(0, mn - b.s))} كمان`, `The minimum order is ${mt(mn)}: add ${mt(Math.max(0, mn - b.s))} more`)}</p>` : ""}<button class="cta w" data-a="bagco"${mn || sh ? " disabled" : ""}>${sh ? shutT() : `${_("كمّل الطلب", "Checkout")} · ${m(b.tot)}`}</button><p class="mutp sm">${_("التوصيل بيتحسب في الخطوة الجاية.", "Delivery is worked out in the next step.")}</p>${window.waCart()}</div></div>`; };
const bbar = () => { const n = cn(); return `<div class="obar ${SH.chat && SH.chat.on ? "ch" : ""}" data-bagbar ${n ? "" : "hidden"}><button data-a="cart"><span class="obn">${n}</span><span class="obt">${_("شوف طلبك", "View your order")}</span><b>${m(sub())}</b></button></div>`; };
let tm = 0, lastK = "";
Object.assign(t, {
  init() { Object.assign(S.ui, { sq: 1, sn: "", sid: null, fe: null, lj: null, pin: null }); },
  hd: () => `<header class="hd"><div class="hdr">${S.view === "home" ? hb.menu() : hb.back()}${brand("wm")}<span class="sp"></span>${hb.search()}${hb.lang()}${hb.theme()}${hb.bag("bag")}</div></header>`,
  home: () => { count(); return `${hero()}${secs([...OWN, ...REST])}${tabs()}${menu()}${secs([...OWN, ...TOP]).slice(campaign().length)}${revSec()}`; },
  /* a category or the offers: the whole menu, opened at that section */
  list: a => { count(); return `<div class="lh0"><h1>${a && CATS[a] ? E(CATS[a].n) : a === "sale" ? _("العروض", "Offers") : _("المنيو", "Menu")}</h1>${chips()}</div>${tabs(CATS[a] ? a : a === "sale" ? "sale" : null)}${menu()}`; },
  pdp: p => { count(); reset(p); const s = sel(p), f = imOf(p, s), ims = [f, ...p.im.filter(x => !f || x.p !== f.p)].filter(Boolean), more = (p.rel.length ? p.rel.map(P).filter(Boolean) : inCat(p.c).filter(x => x !== p)).filter(x => x.av).slice(0, 6); return `${crumbs(p)}<div class="pd"><div class="pdi">${ims.length ? `<button class="pz" data-a="zoom:${p.id}:0" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(ims[0], pnt(p), "", "(min-width:820px) 50vw, 100vw")}</button>${ims.length > 1 ? `<div class="pth">${ims.slice(1, 5).map((x, i) => `<button data-a="zoom:${p.id}:${i + 1}" aria-label="${_("صورة", "Picture")} ${i + 2}">${im(x, "")}</button>`).join("")}</div>` : ""}` : ""}</div><div class="pdb">${panel(p, "h1")}${waBuy(p)}${descr(p)}${specs(p)}<div class="shr">${share(p)}</div></div></div>${revBox(p)}${more.length ? `<section class="ms"><header><h2>${_("بيتطلب معاه", "Goes well with")}</h2></header><div class="dl">${more.map(row).join("")}</div></section>` : ""}`; },
  co: () => shut() ? `<div class="okp sfc"><p class="oe">${ico("clock")}</p><h1>${shutT()}</h1><p class="mutp">${_("طلبك محفوظ في السلة. كمّله أول ما نفتح.", "Your order is kept in the bag. Finish it once we open.")}</p><button class="cta" data-a="go:home">${_("رجوع للمنيو", "Back to the menu")}</button></div>` : (late() ? `<div class="wrapk">${shutNote()}</div>` : "") + window.checkout(),
  ft0: v => (v === "co" || v === "ok" || v === "cart" ? "" : bbar()) + foot(),
  cartS: () => order(), cartSide: "end", cartTitle: ["طلبك", "Your order"],
  bagbar: () => { setTimeout(paint); return bbar(); },
  after: v => {
    if (v === "list" && S.arg && S.ui.lj !== S.arg) { S.ui.lj = S.arg; const a = CATS[S.arg] ? S.arg : S.arg === "sale" ? "sale" : null; if (a) { S.ui.pin = a; S.ui.pinT = Date.now(); setTimeout(() => { jump(a); t.onS(); }, 0); } }
    if (v !== "list") S.ui.lj = null; t.onS();
    if (!tm) { lastK = stKey(); tm = setInterval(() => { const k = stKey(); if (k !== lastK) { lastK = k; if (!sheetOpen()) R(true); } }, 60000); }
  },
  got: p => { if (S.ui.sid === p.id && sheetOpen() && document.querySelector("#ovl .dsh")) RS(); },
  /* the tab of the section on screen */
  onS: () => {
    const L = all(".tabs [data-r]"); if (!L.length) return; const sc = $("sc"), hd = document.querySelector("#st .hd"), tb = document.querySelector("#st .tabs"), line = sc.getBoundingClientRect().top + (hd ? hd.offsetHeight : 0) + (tb ? tb.offsetHeight : 0) + 24;
    let c = L[0].dataset.r; L.forEach(b => { const e = $("ms-" + b.dataset.r); if (e && e.getBoundingClientRect().top <= line) c = b.dataset.r; });
    /* the tab pressed stays the current one while its section is on screen (a short one at the end can't reach the top) */
    const pin = S.ui.pin && $("ms-" + S.ui.pin); if (pin) { const r = pin.getBoundingClientRect(); if (Date.now() - S.ui.pinT < 1500 || (r.top < sc.getBoundingClientRect().bottom - 60 && r.bottom > line)) c = S.ui.pin; else S.ui.pin = null; }
    L.forEach(b => { const on = b.dataset.r === c; if ((b.getAttribute("aria-current") === "true") !== on) { b.setAttribute("aria-current", on); if (on) { const w = b.parentNode, r = b.getBoundingClientRect(), q = w.getBoundingClientRect(); w.scrollBy({ left: r.left - q.left - (q.width - r.width) / 2, behavior: still() ? "auto" : "smooth" }); } } });
  },
  sub: { ne: (f, i) => setNote(i, ($("neI") || {}).value) },
  inp: { sn: v => { S.ui.sn = v; } },
  act: {
    /* + on a dish: straight in when there's nothing to choose, else its sheet */
    sp: (id, el) => { const p = P(id); if (!p || !p.av) return; if (shut()) return toast(shutT()); if (!simple(p)) return open(id); const v = varOf(p, sel(p)) || p.vs[0]; if (!v) return open(id); const l = C().find(x => x.v === v.id && !x.x); if (l) A.q(l.i, 1); else { const c = el && el.closest("[data-p]"); if (!addV(v.id, p.mn)) return; const bb = document.querySelector("#st .obar button"); fly(c && c.querySelector("img"), bb && bb.offsetParent ? ".obar .obn" : ".hd .bagb", src(p.im[0]), 1); } },
    sm: id => { const p = P(id), l = [...C()].reverse().find(x => x.id === String(id)); if (l) A.q(l.i, l.q <= p.mn ? -l.q : -1); },
    sq: d => { const p = P(S.ui.sid); if (!p) return; const v = varOf(p, sel(p)); let n = Math.max(p.mn || 1, (S.ui.sq || 1) + +d); if (v && v.st != null && p.om !== "order" && n > v.st) { n = Math.max(1, v.st); toast(_(`المتاح ${v.st} بس`, `Only ${v.st} left`)); } if (p.mx && n > p.mx) n = p.mx; if (n > 50) n = 50; S.ui.sq = n; if (sheetOpen()) RS(); else R(true); },
    sadd: (id, el) => {
      const p = P(id); if (shut()) return toast(shutT()); const g = askGap(p);
      document.querySelectorAll("[id^=ake]").forEach(e => { e.textContent = ""; });
      if (g >= 0) { const e = document.querySelector(`#ovl #ake${p.id}_${g}`) || $(`ake${p.id}_${g}`); if (e) e.textContent = p.ask[g].k === "pic" ? _("ابعت الصورة الأول", "Add the picture first") : _("اكتب دي الأول", "Fill this in first"); HL(`#ak${p.id}_${g}`); return; }
      const note = (S.ui.sn || "").trim().slice(0, 120), x = [askT(p), note ? NOTE() + note : ""].filter(Boolean).join(" · "), w = el.closest(".dsh");
      const k = buy(p, { q: S.ui.sq || p.mn || 1, x, quiet: 1, from: w ? null : document.querySelector("#st .pdi img") }); if (!k) return;
      S.ask[p.id] = {}; S.ui.sid = null; if (w) closeS(); else { reset(p); R(true); }
      toast(_("اتضاف لطلبك", "Added to your order"), _("شوف الطلب", "View order"), "cart");
    },
    mt: id => { if (S.view !== "home" && S.view !== "list") return A.go("home"); S.ui.pin = id; S.ui.pinT = Date.now(); jump(id, 1); t.onS(); },
    ne: i => { const l = C().find(x => x.i === +i); S.ui.fe = l ? l.k : null; RS(); const e = $("neI"); if (e) e.focus(); },
    dpage: id => { closeS(true); A.go("p", id); },
    quick: id => open(id), add: (id, el) => t.act.sp(id, el),
    go: (v, a) => { if (typeof a === "object") a = null; if (v === "p" && a && (S.view === "home" || S.view === "list")) return open(a); A.go(v, a); }
  }
});
})();
