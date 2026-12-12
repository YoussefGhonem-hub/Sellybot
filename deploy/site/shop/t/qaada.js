/* قعدة: a restaurant-café's menu in two worlds, the food and the drinks. A switch under the cover (and a small one in the bar that
   follows the page) turns the menu between them, each with its own sections as tabs. A dish is a picture card with a + (its sizes,
   questions and a note for the kitchen in its own sheet). A drink shows its sizes on the card as cups that grow: a tap on one puts
   that size in. A drink that's hot or iced by the customer's choice, or asks for the sugar, opens its own sheet first.
   Food in the order and no drink brings «تشرب معاها إيه؟» (the owner's «pair»). Like «سُفرة», the place says by itself whether it's
   open now from the owner's hours (Cairo time), and while it's closed it can be looked at but not ordered from (the owner's «shut»).
   The dish fields sh / hot / veg / ppl / kcal are «سُفرة»'s, so a restaurant moving between the two keeps them. */
(() => {
const t = T.qaada = {
  id: "qaada",
  f: "family=Aref+Ruqaa:wght@400;700&family=Alexandria:wght@300;400;500;600;700",
  fd: ["'Aref Ruqaa',serif", "'Aref Ruqaa',serif"], ft: ["'Alexandria',Tahoma,sans-serif", "'Alexandria',Arial,sans-serif"],
  tk: {
    light: { bg: "#f5efe6", fg: "#1c1611", mut: "#665a4f", line: "#e4d9c9", line2: "#c7b6a0", card: "#fffcf7", ac: "#a3461f", hi: "#d49a3a", tile: "#ede3d4", ok: "#22744a", r: "16px", rl: "24px", rb: "999px" },
    dark: { bg: "#13100d", fg: "#f4ebdd", mut: "#b3a492", line: "#2a231d", line2: "#463a30", card: "#1c1713", ac: "#e3a14b", hi: "#e3a14b", tile: "#251e18", ok: "#5cc985", r: "16px", rl: "24px", rb: "999px" }
  },
  sw: ["#a3461f", "#2f6e5a", "#8a5a12", "#6a3d8f"]
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), all = q => document.querySelectorAll("#st " + q);
const O = (k, d) => { const v = (LK().opts || {})["qaada." + k]; return v === undefined || v === null || v === "" ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const re = () => { if (sheetOpen()) RS(); else R(true); };

/* ---- drawn icons: the two worlds, hot and iced, a sugar cube ---- */
const svg = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const FOOD = c => svg('<path d="M7 3v8M5 3v5a2 2 0 0 0 4 0V3M7 11v10"/><path d="M17 21V3c-2 1.4-3 3.8-3 7 0 1.7.9 2.7 3 2.7"/>', c);
const CUP = c => svg('<path d="M4.5 9h12v4.5A5.5 5.5 0 0 1 11 19h-1a5.5 5.5 0 0 1-5.5-5.5V9Z"/><path d="M16.5 10.5h1.2a2.6 2.6 0 0 1 0 5.2h-1.6"/><path d="M8.5 3.2c-.9 1.1.9 1.8 0 3M12.5 3.2c-.9 1.1.9 1.8 0 3"/>', c);
const GLASS = c => svg('<path d="M6.5 6h11l-1.4 13.1a2 2 0 0 1-2 1.9H9.9a2 2 0 0 1-2-1.9L6.5 6Z"/><path d="M7.2 11h9.6"/><path d="M13.5 6 15.6 2"/>', c);
const STEAM = c => svg('<path d="M7 20c-1.6-1.7 1.6-3.1 0-4.8s1.6-3.1 0-4.8M12 18c-1.6-1.7 1.6-3.1 0-4.8s1.6-3.1 0-4.8 1.6-3 0-4.6M17 20c-1.6-1.7 1.6-3.1 0-4.8s1.6-3.1 0-4.8"/>', c);
const SNOW = c => svg('<path d="M12 2.5v19M3.8 7.2l16.4 9.6M3.8 16.8l16.4-9.6"/><path d="M9.3 4 12 6.6 14.7 4M9.3 20 12 17.4l2.7 2.6M4.3 11.1l3.6 1-1 3.6M19.7 12.9l-3.6-1 1-3.6"/>', c);
const CUBE = c => svg('<path d="M12 3.5 19.5 7.6v8.8L12 20.5l-7.5-4.1V7.6L12 3.5Z"/><path d="M4.5 7.6 12 11.8l7.5-4.2M12 11.8v8.7"/>', c);
const CHI = '<path d="M15.2 6.4c2.6.5 4.4 2.8 3.8 5.7-.9 4.5-6.2 8.4-12.3 8.4-1.2 0-1.5-.9-.6-1.5 3.7-2.3 5.3-5 6.3-8.6.5-1.9 1.2-3.3 2.8-4Z"/><path d="M15.2 6.4c0-1.7.9-2.9 2.6-3.4"/>';
const chili = () => svg(CHI, "chi");

/* ---- open or closed: the owner's hours, Cairo time (as «سُفرة») ---- */
const HR = h => { h = +h; return _(h === 0 ? "12 بالليل" : h < 3 ? h + " بالليل" : h < 5 ? h + " الفجر" : h < 12 ? h + " الصبح" : h === 12 ? "12 الضهر" : h < 15 ? (h - 12) + " الضهر" : h < 18 ? (h - 12) + " العصر" : (h - 12) + " بالليل", (h % 12 || 12) + (h < 12 ? " am" : " pm")); };
const DAY = [["الحد", "Sunday"], ["الاتنين", "Monday"], ["التلات", "Tuesday"], ["الأربع", "Wednesday"], ["الخميس", "Thursday"], ["الجمعة", "Friday"], ["السبت", "Saturday"]];
const cairo = () => { try { const p = new Intl.DateTimeFormat("en-US", { timeZone: "Africa/Cairo", hour: "numeric", hourCycle: "h23", weekday: "short" }).formatToParts(new Date()), g = k => (p.find(x => x.type === k) || {}).value; return { h: (+g("hour") || 0) % 24, d: ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"].indexOf(g("weekday")) }; } catch (e) { const d = new Date(); return { h: d.getHours(), d: d.getDay() }; } };
const hours = () => { if (O("h24", false) === true) return { o: 0, c: 0, off: O("off", null) == null ? -1 : +O("off") }; const o = O("open", null), c = O("close", null); return o == null || c == null ? null : { o: +o, c: +c, off: O("off", null) == null ? -1 : +O("off") }; };
const openAt = (H, h, d) => { const day = !(H.o === H.c) && H.c < H.o && h < H.c ? (d + 6) % 7 : d, inH = H.o === H.c || (H.c < H.o ? h >= H.o || h < H.c : h >= H.o && h < H.c); return inH && day !== H.off; };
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
  return `<div class="qfi">${pill()}${eta ? `<span>${ico("clock")} ${_(`حوالي ${eta} دقيقة`, `About ${eta} min`)}</span>` : ""}<span>${ico("truck")} ${fee}</span>${mn > 0 ? `<span>${ico("cash")} ${_("أقل طلب ", "Minimum ")}${mt(mn)}</span>` : ""}</div>`;
};
const shutNote = () => shut() ? `<p class="qfn">${ico("clock")} ${shutT()}. ${_("المنيو قدامك، والطلب بيفتح أول ما نفتح.", "The menu is here; ordering opens when we do.")}</p>` : late() ? `<p class="qfn lt">${ico("clock")} ${_("مقفولين دلوقتي، وطلبك هيتجهز أول ما نفتح ", "We're closed now; your order will be made when we open ")}${whenT(state())}.</p>` : "";

/* ---- food or drink: the owner's «نوعه», else the drink's hot/iced, else its section's name ---- */
const DRX = /مشروب|مشاريب|عصير|عصاير|قهو|كافيه|كوفي|شاي|سموذ|ميلك ?شيك|موهيتو|ليمونا|كوكتيل|فراب|لاتيه|نسكافيه|كابتشين|اسبريسو|إسبريسو|drink|juice|coffee|\btea\b|beverage|smoothie|milkshake|latte|espresso|mocktail|lemonade|frapp/i;
const COLD = /ساقع|مثلج|آيس|ايس|عصير|عصاير|سموذ|ميلك ?شيك|موهيتو|ليمون|كوكتيل|فراب|iced|\bice\b|cold|juice|smoothie|shake|mojito|lemonade|frapp/i;
const catN = id => { const k = CATS[id]; return k ? (k.n || []).join(" ") + (k.p && CATS[k.p] ? " " + (CATS[k.p].n || []).join(" ") : "") : ""; };
const isD = p => { const k = p.x.kind; return k === "d" ? true : k === "f" ? false : !!p.x.temp || p.cs.some(c => DRX.test(catN(c))); };
const cold = p => p.x.temp === "c" || (!p.x.temp && COLD.test(p.n.join(" ") + " " + p.cs.map(catN).join(" ")));
const glyph = (p, c) => cold(p) ? GLASS(c) : CUP(c);
const sugOn = p => isD(p) && (p.x.sug === true || p.x.sug === "true");
const choose = p => isD(p) && (p.x.temp === "hc" || sugOn(p));   /* a drink the customer has something to pick for */
const TEMP = { h: ["سخن", "Hot"], c: ["ساقع", "Iced"] };
const SUG = [["سادة", "No sugar"], ["ع الريحة", "A little sugar"], ["مظبوط", "Medium sugar"], ["زيادة", "Extra sugar"]];

/* ---- a dish's small facts: hot or iced, vegetarian, spicy, for how many, calories ---- */
const HOT = [null, ["حار شوية", "A little spicy"], ["حار", "Spicy"], ["حار نار", "Very spicy"]];
const veg = p => p.x.veg === true || p.x.veg === "true";
const tags = (p, long) => {
  const L = [], hot = Math.min(3, +p.x.hot || 0), ppl = +p.x.ppl || 0, kc = +p.x.kcal || 0, tp = isD(p) && p.x.temp;
  if (tp === "hc") L.push(`<span class="tg hc">${STEAM()}${SNOW()}${_("سخن أو ساقع", "Hot or iced")}</span>`);
  else if (tp) L.push(`<span class="tg ${tp === "c" ? "ic" : "ht"}">${tp === "c" ? SNOW() : STEAM()}${_(TEMP[tp])}</span>`);
  if (veg(p)) L.push(`<span class="tg v" title="${_("نباتي", "Vegetarian")}">${ico("leaf")}${long ? _("نباتي", "Vegetarian") : `<i class="sr">${_("نباتي", "Vegetarian")}</i>`}</span>`);
  if (hot) L.push(`<span class="tg h" title="${E(HOT[hot])}">${chili().repeat(hot)}${long ? E(HOT[hot]) : `<i class="sr">${E(HOT[hot])}</i>`}</span>`);
  if (ppl) L.push(`<span class="tg">${_(`يكفي ${ppl}`, `Serves ${ppl}`)}</span>`);
  if (long && kc) L.push(`<span class="tg">${_(`${num(kc)} سعر حراري`, `${num(kc)} kcal`)}</span>`);
  return L.length ? `<p class="tgs">${L.join("")}</p>` : "";
};
/* a dish's badge on the menu: an offer or sold out, not «جديد» on every dish of a menu typed in one day */
const bdg = p => { const h = badge(p); return /class="bdg (new|best|low)"/.test(h) ? "" : h; };

/* ---- what's in the order: how many of each dish, and of each size ---- */
let Q = {}, QV = {}; const count = () => { Q = {}; QV = {}; C().forEach(l => { Q[l.id] = (Q[l.id] || 0) + l.q; QV[l.v] = (QV[l.v] || 0) + l.q; }); };
const inQ = p => Q[p.id] || 0;
const simple = p => !p.o.length && !p.ask.length && !choose(p);   /* nothing to choose: + puts it straight in */
const ctl = p => { const n = inQ(p); return simple(p) && n ? `<span class="qc"><button data-a="sm:${p.id}" aria-label="${_("قلّل", "Less")} ${esc(pnt(p))}">${ico(n <= p.mn ? "trash" : "minus")}</button><b>${n}</b><button data-a="sp:${p.id}" aria-label="${_("زوّد", "More")} ${esc(pnt(p))}">${ico("plus")}</button></span>` : `<button class="ad" data-a="sp:${p.id}" aria-label="${_("ضيف", "Add")} ${esc(pnt(p))}">${n ? `<b>${n}</b>` : ico("plus")}</button>`; };
/* a drink's sizes as cups on its card: one choice of 2 to 4 (a size), each with its own price */
const cupsOf = p => isD(p) && p.o.length === 1 && p.o[0].v.length >= 2 && p.o[0].v.length <= 4;
const cupV = (p, v) => p.vs.find(y => y.vals[0] === v[0]);
const cupKey = p => p.vs.map(v => QV[v.id] || 0).join(",");
const cupI = (p, vi, n) => `<span class="cpz" style="--z:${(0.62 + 0.38 * (n < 2 ? 1 : vi / (n - 1))).toFixed(2)}">${glyph(p)}</span>`;
const cups = p => { const g = p.o[0], n = g.v.length, nm = esc(pnt(p)); return g.v.map((v, vi) => { const can = canVal(p, 0, v[0]), x = cupV(p, v), q = x ? QV[x.id] || 0 : 0; return `<button class="cp${can ? "" : " no"}" data-a="cup:${p.id}:${vi}"${can ? "" : " disabled"} aria-label="${nm}، ${E(v)}${x ? " " + esc(mt(x.pr)) : ""}${can ? "" : " " + _("خلص", "sold out")}${q ? " · " + _(`في طلبك ${q}`, `${q} in your order`) : ""}">${cupI(p, vi, n)}<b>${E(v)}</b><small>${can ? (x ? m(x.pr) : "") : _("خلص", "Sold out")}</small>${q ? `<i class="cq">${q}</i>` : ""}</button>`; }).join(""); };
const paint = () => {
  count();
  all("[data-ctl]").forEach(e => { const p = P(e.dataset.ctl), n = p && String(inQ(p)); if (p && e.dataset.k !== n) { e.dataset.k = n; e.innerHTML = ctl(p); } });
  all("[data-cps]").forEach(e => { const p = P(e.dataset.cps), k = p && cupKey(p); if (p && e.dataset.k !== k) { e.dataset.k = k; e.innerHTML = cups(p); } });
};

/* ---- the menu's sections, each in the world most of its dishes belong to ---- */
/* an offer the owner put up («حطه في العروض»): shown first in «العروض» with what's in it, not again in its section */
const deal = p => p.x.deal === true || p.x.deal === "true";
const inC = id => inCat(id).filter(p => !deal(p));
const groups = () => {
  const out = [];
  t.cats.forEach(k => { const subs = k.sub.filter(s => inC(s.id).length); if (subs.length) { const set = new Set(); subs.forEach(s => { const l = inC(s.id); l.forEach(p => set.add(p)); out.push({ id: s.id, n: s.n, d: s.d, l }); }); const rest = inC(k.id).filter(p => !set.has(p)); if (rest.length) out.unshift({ id: k.id, n: k.n, d: k.d, l: rest }); } else { const l = inC(k.id); if (l.length) out.push({ id: k.id, n: k.n, d: k.d, l }); } });
  const seen = new Set(out.flatMap(g => g.l)), rest = t.P.filter(p => !seen.has(p) && !deal(p)); if (rest.length) out.push({ id: "0", n: out.length ? ["أصناف تانية", "More"] : ["المنيو", "Menu"], l: rest });
  /* a section goes to the world most of it belongs to; a dish or drink of the other world in it moves to that world's «تانية» */
  const more = { f: [], d: [] }; out.forEach(g => { g.w = g.l.filter(isD).length * 2 > g.l.length ? "d" : "f"; const o = g.w === "d" ? "f" : "d", x = g.l.filter(inW(o)); if (x.length) { more[o].push(...x); g.l = g.l.filter(inW(g.w)); } });
  if (more.f.length) out.push({ id: "f0", n: ["أكل تاني", "More food"], l: more.f, w: "f" }); if (more.d.length) out.push({ id: "d0", n: ["مشروبات تانية", "More drinks"], l: more.d, w: "d" });
  return out.filter(g => g.l.length);
};
const worlds = () => { const G = groups(), f = G.filter(g => g.w === "f"), d = G.filter(g => g.w === "d"); return { f, d, two: f.length > 0 && d.length > 0 }; };
const wOf = Wd => Wd.two ? (S.ui.w === "d" || S.ui.w === "f" ? S.ui.w : O("first", "f") === "d" ? "d" : "f") : Wd.d.length && !Wd.f.length ? "d" : "f";
const inW = w => p => isD(p) === (w === "d");
const bestL = w => O("best", true) === false ? [] : window.best(40).filter(p => p.av && (p.sd > 0 || p.ft) && !deal(p) && inW(w)(p)).slice(0, 10);
/* «العروض»: every offer the owner put up (in both worlds), then this world's dishes with a lower price */
const deals = () => t.P.filter(deal).sort((a, b) => (b.av - a.av) || (b.ft - a.ft) || (b.sd - a.sd));
const saleL = w => [...deals(), ...window.sale().filter(p => inW(w)(p) && !deal(p))];
const WN = { f: ["الأكل", "Food"], d: ["المشروبات", "Drinks"] };
const wIco = (w, c) => w === "d" ? CUP(c) : FOOD(c);
/* the big switch under the cover: each world with a picture of what's most ordered in it */
const bigSw = (Wd, w) => Wd.two ? `<div class="qbig" role="group" aria-label="${_("المنيو", "The menu")}">${["f", "d"].map(k => { const l = Wd[k].flatMap(g => g.l), top = bestL(k).find(p => p.im[0]) || l.find(p => p.im[0]), n = l.length; return `<button data-a="qw:${k}" aria-pressed="${w === k}" class="qb-${k}">${top ? `<span class="qbi">${im(top.im[0], "", "", "96px")}</span>` : `<span class="qbi np">${wIco(k)}</span>`}<span class="qbt"><b>${_(WN[k])}</b><small>${k === "f" ? _(`${num(n)} ${n > 10 ? "طبق" : n > 2 ? "أطباق" : "طبق"}`, `${num(n)} dishes`) : _(`${num(n)} ${n > 10 ? "مشروب" : n > 2 ? "مشروبات" : "مشروب"}`, `${num(n)} drinks`)}</small></span>${wIco(k, "qbx")}</button>`; }).join("")}</div>` : "";
/* the bar that follows the page: the small switch, then the world's sections */
const tabsOf = (Wd, w) => { const b = bestL(w), s = saleL(w); return [...(s.length ? [{ id: "sale", n: ["العروض", "Offers"] }] : []), ...(b.length > 1 ? [{ id: "top", n: ["الأكتر طلبًا", "Most ordered"] }] : []), ...Wd[w]]; };
const bar = (Wd, w, cur0) => { const l = tabsOf(Wd, w); if (!Wd.two && l.length < 2) return ""; return `<nav class="qbar" data-w="${w}" aria-label="${_("أقسام المنيو", "Menu sections")}"><div class="qbw">${Wd.two ? `<div class="qmini" role="group" aria-label="${_("الأكل ولا المشروبات", "Food or drinks")}">${["f", "d"].map(k => `<button data-a="qw:${k}" aria-pressed="${w === k}" aria-label="${_(WN[k])}" title="${_(WN[k])}">${wIco(k)}</button>`).join("")}</div>` : ""}${CU() ? `<button class="qcuB" data-a="cuo" aria-label="${_("طلب مخصوص", "Custom order")}" title="${_("طلب مخصوص", "Custom order")}">${ico("pen")}</button>` : ""}<div class="tw" data-k="tw">${l.map((g, i) => `<a href="${g.id !== "sale" && !CATS[g.id] ? url("home") : url("list", g.id)}" data-a="mt:${g.id}" data-r="${g.id}" aria-current="${cur0 ? g.id === cur0 : i === 0}">${E(g.n)}</a>`).join("")}</div></div></nav>`; };

/* ---- the cards ---- */
const fcard = p => { const ex = tx2(p.x.sh), pic = p.im[0]; return `<article class="fc${pic ? "" : " np"}${p.av ? "" : " out"}" data-p="${p.id}">${pic ? `<a class="fci" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(pic, "", "", "(min-width:1100px) 280px, (min-width:820px) 30vw, 48vw")}${bdg(p)}</a>` : ""}<div class="fct"><h3><a ${lnk(p)}>${pn(p)}</a></h3>${ex ? `<p class="ds">${esc(ex)}</p>` : ""}${tags(p)}<div class="fcb"><p class="dp">${p.av ? pr(p) : `<span class="so">${_("خلص النهارده", "Sold out today")}</span>`}</p>${p.av ? `<div class="dq" data-ctl="${p.id}" data-k="${inQ(p)}">${ctl(p)}</div>` : ""}</div></div></article>`; };
const dcard = p => { const ex = tx2(p.x.sh), pic = p.im[0], c = p.av && cupsOf(p), tp = p.x.temp; return `<article class="dc${p.av ? "" : " out"}${c ? " hc" : ""}" data-p="${p.id}"><a class="dci${pic ? "" : " np"}" ${lnk(p)} tabindex="-1" aria-hidden="true"><span class="dco">${pic ? im(pic, "", "", "(min-width:820px) 150px, 30vw") : glyph(p)}</span>${bdg(p)}</a>${tp ? `<span class="dtp ${tp}" title="${tp === "hc" ? _("سخن أو ساقع", "Hot or iced") : _(TEMP[tp])}">${tp === "c" ? SNOW() : tp === "h" ? STEAM() : STEAM() + SNOW()}</span>` : ""}<div class="dct"><h3><a ${lnk(p)}>${pn(p)}</a></h3>${ex ? `<p class="ds">${esc(ex)}</p>` : ""}</div>${!p.av ? `<p class="so">${_("خلص النهارده", "Sold out today")}</p>` : c ? `<div class="cps" data-cps="${p.id}" data-k="${cupKey(p)}">${cups(p)}</div>` : `<div class="fcb"><p class="dp">${pr(p)}</p><div class="dq" data-ctl="${p.id}" data-k="${inQ(p)}">${ctl(p)}</div></div>`}</article>`; };
/* an offer: its picture, «عرض», the name, what's in it, the price and what it saves */
const incL = p => (Array.isArray(p.x.inc) ? p.x.inc : []).map(r => r && typeof r === "object" ? String((S.lang === "en" && r.ie) || r.i || "").trim() : String(r || "").trim()).filter(Boolean);
const incUl = p => { const l = incL(p); return l.length ? `<ul class="inc" aria-label="${_("العرض فيه", "The offer has")}">${l.map(x => `<li>${ico("check")}<span>${esc(x)}</span></li>`).join("")}</ul>` : ""; };
const ocard = p => { const pic = p.im[0], sv = p.av && p.old > p.pr ? p.old - p.pr : 0, ex = tx2(p.x.sh); return `<article class="ofr${pic ? "" : " np"}${p.av ? "" : " out"}" data-p="${p.id}">${pic ? `<a class="ofi" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(pic, "", "", "(min-width:820px) 260px, 38vw")}</a>` : ""}<div class="oft"><span class="ofb">${_("عرض", "Offer")}</span><h3><a ${lnk(p)}>${pn(p)}</a></h3>${incUl(p) || (ex ? `<p class="ds">${esc(ex)}</p>` : "")}<div class="fcb"><p class="dp">${p.av ? pr(p) : `<span class="so">${_("خلص النهارده", "Sold out today")}</span>`}${sv ? `<span class="sv">${_("وفّر ", "Save ")}${mt(sv)}</span>` : ""}</p>${p.av ? `<div class="dq" data-ctl="${p.id}" data-k="${inQ(p)}">${ctl(p)}</div>` : ""}</div></div></article>`; };
const card = p => deal(p) ? ocard(p) : isD(p) ? dcard(p) : fcard(p);
const offSec = w => { const l = saleL(w), o = l.filter(deal), r = l.filter(p => !deal(p)); return l.length ? `<section class="ms ofs" id="ms-sale"><header><h2>${_("العروض", "Offers")}</h2></header>${o.length ? `<div class="ofl">${o.map(ocard).join("")}</div>` : ""}${r.length ? `<div class="${w === "d" ? "dg" : "fg"}">${r.map(card).join("")}</div>` : ""}</section>` : ""; };
const sec = (g, w) => { const c = window.cap(g.l, "q" + w + g.id); return `<section class="ms" id="ms-${g.id}"><header><h2>${E(g.n)}</h2>${g.d && _(g.d) ? `<p>${E(g.d)}</p>` : ""}</header><div class="${w === "d" ? "dg" : "fg"}">${c.l.map(card).join("")}</div>${c.b}</section>`; };   // W.cap: a section of thousands in steps
const menu = (Wd, w) => { const b = bestL(w); return `<div class="mnu q-${w}${shut() ? " shut" : ""}" id="menu">${shutNote()}${offSec(w)}${b.length > 1 ? `<section class="ms bst" id="ms-top"><header><h2>${_("الأكتر طلبًا", "Most ordered")}</h2></header><div class="bs">${b.map(card).join("")}</div></section>` : ""}${Wd[w].map(g => sec(g, w)).join("") || `<p class="mutp">${_("المنيو لسه بيتجهّز.", "The menu is being prepared.")}</p>`}</div>`; };
// the cover: «الصورة الكبيرة», or the slider's first picture when there's none
const hero = Wd => { const L = LK().hero || {}, h = L.img ? L : ((typeof window.slides === "function" ? window.slides() : []).find(x => x.img) || L), ti = _(h.title || ["", ""]) || _(SH.name), tx = _(h.text || ["", ""]); return `<section class="qh ${h.img ? "" : "np"}">${h.img ? `<div class="qhi">${pict(h)}</div>` : ""}<div class="qht"><h1>${esc(ti)}</h1>${tx ? `<p>${esc(tx)}</p>` : ""}${chips()}</div></section>`; };
const TOP = ["slider", "marquee", "banner", "hot"], OWN = ["cats", "new", "best", "sale", "pick", "budget"], REST = ["look", "text", "ba", "faq", "video", "ugc", "revs", "posts", "trust"];
const off = () => { const hd = document.querySelector("#st .hd"), b = document.querySelector("#st .qbar"); return (hd ? hd.offsetHeight : 0) + (b ? b.offsetHeight : 0); };
const jump = (id, smooth) => { const e = $("ms-" + id), sc = $("sc"); if (!e || !sc) return; sc.scrollTo({ top: sc.scrollTop + e.getBoundingClientRect().top - sc.getBoundingClientRect().top - off() - 6, behavior: smooth && !still() ? "smooth" : "auto" }); };
/* to the other world: the menu starts again at its top when the page was already further down */
const setW = w => {
  if (S.view !== "home" && S.view !== "list") { S.ui.w = w; return A.go("home"); }
  S.ui.w = w; S.ui.pin = null; R(true); const sc = $("sc"), mn = $("menu"), b = document.querySelector("#st .qbar"); if (!sc || !mn) return;
  const y = sc.scrollTop + (b || mn).getBoundingClientRect().top - sc.getBoundingClientRect().top - (document.querySelector("#st .hd") || { offsetHeight: 0 }).offsetHeight;
  if (sc.scrollTop > y) sc.scrollTo({ top: y, behavior: "auto" }); t.onS();
};

/* ---- one dish or drink: its sheet and its page share the same panel ---- */
const NOTE = () => _("ملاحظة: ", "Note: ");
const askT = p => { const v = S.ask[p.id] || {}; return p.ask.map((a, i) => v[i] ? _(a.n) + ": " + (a.k === "pic" ? SH.img + v[i] : String(v[i]).trim()) : "").filter(Boolean).join(" · "); };
const askGap = p => p.ask.findIndex((a, i) => a.req && !String((S.ask[p.id] || {})[i] || "").trim());
const optT = p => { if (!isD(p)) return ""; const L = []; if (p.x.temp === "hc") L.push(_(TEMP[S.ui.tp === "c" ? "c" : "h"])); if (sugOn(p)) L.push(_("السكر: ", "Sugar: ") + _(SUG[S.ui.sg == null ? 2 : S.ui.sg])); return L.join(" · "); };
const reset = p => { if (S.ui.sid === p.id) return; S.ui.sid = p.id; S.ui.sq = p.mn || 1; S.ui.sn = ""; S.ui.tp = "h"; S.ui.sg = 2; const s = sel(p); p.o.forEach((o, i) => { if (!s[i]) { const v = o.v.find(x => canVal(p, i, x[0])); if (v) s[i] = v[0]; } }); };
/* a drink's sizes as big cups; anything else as a list (with its price when the sizes cost differently) */
const sizes = p => p.o.map((o, gi) => { const s = sel(p), one = p.o.length === 1; if (one && cupsOf(p)) return `<div class="og sz" id="og${gi}"><b class="sgh">${E(o.n)}</b><div class="bcp">${o.v.map((v, vi) => { const can = canVal(p, gi, v[0]), x = cupV(p, v); return `<button data-a="os:${p.id}:${gi}:${vi}" aria-pressed="${s[gi] === v[0]}" class="${can ? "" : "no"}"${can ? "" : ` aria-label="${E(v)} ${_("خلص", "sold out")}"`}>${cupI(p, vi, o.v.length)}<span>${E(v)}</span><small>${!can ? _("خلص", "Sold out") : x && p.hi > p.lo ? m(x.pr) : ""}</small></button>`; }).join("")}</div><p class="err" id="oe${gi}" role="alert"></p></div>`; return `<div class="og sz" id="og${gi}"><b class="sgh">${E(o.n)}</b><div class="szl">${o.v.map((v, vi) => { const can = canVal(p, gi, v[0]), x = one && p.vs.find(y => y.vals[0] === v[0]); return `<button data-a="os:${p.id}:${gi}:${vi}" aria-pressed="${s[gi] === v[0]}" class="${can ? "" : "no"}"${can ? "" : ` aria-label="${E(v)} ${_("خلص", "sold out")}"`}><i class="rd"></i><span>${E(v)}</span>${x && p.hi > p.lo ? `<small>${m(x.pr)}</small>` : !can ? `<small>${_("خلص", "Sold out")}</small>` : ""}</button>`; }).join("")}</div><p class="err" id="oe${gi}" role="alert"></p></div>`; }).join("");
/* hot or iced, and the sugar, for a drink that asks for them */
const picks = p => {
  if (!isD(p)) return ""; let h = "";
  if (p.x.temp === "hc") h += `<div class="og"><b class="sgh">${_("سخن ولا ساقع؟", "Hot or iced?")}</b><div class="tps">${["h", "c"].map(k => `<button data-a="tp:${k}" aria-pressed="${(S.ui.tp || "h") === k}" class="${k}">${k === "c" ? SNOW() : STEAM()}<span>${_(TEMP[k])}</span></button>`).join("")}</div></div>`;
  if (sugOn(p)) { const g = S.ui.sg == null ? 2 : S.ui.sg; h += `<div class="og"><b class="sgh">${_("السكر", "Sugar")}</b><div class="sgs">${SUG.map((x, i) => `<button data-a="sg:${i}" aria-pressed="${g === i}"><span class="cbs" aria-hidden="true">${i ? CUBE().repeat(i) : `<i class="no0">${CUBE()}</i>`}</span><span>${E(x)}</span></button>`).join("")}</div></div>`; }
  return h;
};
const panel = (p, h) => {
  const s = sel(p), v = varOf(p, s), q = S.ui.sq || p.mn || 1, ex = tx2(p.x.sh), sh = shut(), d = isD(p);
  return `${h ? `<${h} class="pnm">${pn(p)}</${h}>` : ""}${ex ? `<p class="ds">${esc(ex)}</p>` : ""}${tags(p, 1)}${deal(p) && incL(p).length ? `<div class="og"><b class="sgh">${_("العرض فيه", "The offer has")}</b>${incUl(p)}</div>` : ""}<p class="pp">${pr(p, s)}</p>${stockLine(p, v)}${p.av ? `${sizes(p)}${picks(p)}${window.askUI(p)}${O("note", true) !== false ? `<label class="fl nt">${d ? _("ملاحظة للبار (اختياري)", "A note for the bar (optional)") : _("ملاحظة للمطبخ (اختياري)", "A note for the kitchen (optional)")}<input data-i="sn" id="snI" maxlength="120" placeholder="${d ? _("زي: تلج قليل، من غير شفاطة", "e.g. little ice, no straw") : _("زي: من غير بصل، الصوص على جنب", "e.g. no onions, sauce on the side")}" value="${esc(S.ui.sn || "")}"></label>` : ""}<div class="pq"><b>${_("العدد", "How many")}</b><span class="stp"><button data-a="sq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${q}</b><button data-a="sq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span></div>${sh ? `<p class="qfn">${ico("clock")} ${shutT()}</p>` : ""}<button class="cta w sadd" data-a="sadd:${p.id}"${sh ? " disabled" : ""}>${_("ضيف للطلب", "Add to order")} · ${m((v ? v.pr : p.lo) * q)}</button>` : ""}`;
};
/* what goes with it: drinks with a dish, food with a drink (the owner's «منتجات مرتبطة» first) */
const withL = (p, n) => { const want = !isD(p), own = p.rel.map(P).filter(x => x && x.av && x !== p && isD(x) === want), rest = [...window.best(60), ...t.P].filter(x => x.av && x !== p && isD(x) === want); return [...new Set([...own, ...rest])].slice(0, n); };
const pcard = p => `<div class="qp" data-p="${p.id}">${p.im[0] ? `<span class="qpi">${im(p.im[0], "", "", "64px")}</span>` : `<span class="qpi np">${isD(p) ? glyph(p) : FOOD()}</span>`}<span class="qpt"><b>${pn(p)}</b><small>${pr(p)}</small></span><button class="ad sm" data-a="pq:${p.id}" aria-label="${_("ضيف", "Add")} ${esc(pnt(p))}">${ico("plus")}</button></div>`;
const withBox = p => { if (O("pair", true) === false) return ""; const l = withL(p, 4); return l.length ? `<div class="qpr"><b class="sgh">${isD(p) ? _("وكُل معاه", "Something to eat with it") : _("تشرب معاه إيه؟", "Something to drink with it?")}</b><div class="qps">${l.map(pcard).join("")}</div></div>` : ""; };
const open = id => { const p = P(id); if (!p) return; need(p); reset(p); const d = isD(p); sheet(() => `<div class="dsh${d ? " dd" : ""}">${p.im[0] ? `<div class="dshi">${d ? `<span class="dco">${im(imOf(p, sel(p)), pnt(p), "", "260px")}</span>` : im(imOf(p, sel(p)), pnt(p), "", "(min-width:700px) 640px, 100vw")}</div>` : ""}<div class="in">${panel(p, null)}${withBox(p)}${descr(p)}<a class="lk" href="${url("p", p.id)}" data-a="dpage:${p.id}">${d ? _("صفحة المشروب", "The drink's page") : _("صفحة الطبق", "The dish's page")}</a></div></div>`, "bottom", () => pn(p), "qov"); };
/* after a dish goes in with no drink in the order yet: once a visit, offer the drinks */
const hasD = () => C().some(l => { const x = P(l.id); return x && isD(x); });
const pairT = p => { if (isD(p) || S.ui.pt || O("pair", true) === false || hasD() || !worlds().two) return false; S.ui.pt = 1; toast(_("اتضاف لطلبك. تشرب معاه حاجة؟", "Added. Something to drink with it?"), _("شوف المشروبات", "See the drinks"), "pw"); return true; };
const addTo = (el, p, sr) => { const c = el && el.closest("[data-p]"), bb = document.querySelector("#st .obar button"); fly(c && c.querySelector("img"), bb && bb.offsetParent ? ".obar .obn" : ".hd .bagb", sr || src(p.im[0]), 1); };

/* ---- «طلب مخصوص»: the whole menu as one list (how many of each, and which size), the customer's extras in their own words,
   and the sum of what was picked. The extras cost more, so it says so: the place tells the final amount. Each line goes in with
   «طلب مخصوص», the first one with «الزيادات: …» too, so the owner reads them together in the order (a line's note: 600 letters). ---- */
const CU = () => O("custom", true) !== false;
const CUL = () => _("طلب مخصوص", "Custom order"), XL = () => _("الزيادات: ", "Extras: ");
const hasX = l => /(^| · )(الزيادات|Extras): /.test(l.x || "");
const cuOk = p => p.av && p.vs.some(v => v.can);
const cuGroups = () => { const Wd = worlds(), ds = deals(); return [...(ds.length ? [{ id: "deals", n: ["العروض", "Offers"], l: ds }] : []), ...Wd.f, ...Wd.d].map(g => ({ id: g.id, n: g.n, l: g.l.filter(cuOk) })).filter(g => g.l.length); };
const cuV = p => { const c = S.ui.cu[p.id], ok = p.vs.filter(v => v.can); return (c && c.v != null && ok.find(v => String(v.id) === String(c.v))) || ok[0]; };
const vName = (p, v) => v.vals.map((x, gi) => typeof window.valN === "function" ? window.valN(p, gi, x) : x).join(" · ");
const cuRow = p => { const c = S.ui.cu[p.id] || { q: 0 }, v = cuV(p), ok = p.vs.filter(x => x.can); return `<div class="crt"><b>${pn(p)}</b>${ok.length > 1 ? `<select data-c="cv:${p.id}" aria-label="${_("اختار", "Choose")}: ${esc(pnt(p))}">${ok.map(x => `<option value="${x.id}"${v && x.id === v.id ? " selected" : ""}>${esc(vName(p, x))} · ${esc(mt(x.pr))}</option>`).join("")}</select>` : `<small>${m(v ? v.pr : p.pr)}${deal(p) && incL(p).length ? " · " + esc(incL(p).join(_("، ", ", "))) : ""}</small>`}</div><span class="stp"><button data-a="cu:${p.id}:-1" aria-label="${_("قلّل", "Less")}: ${esc(pnt(p))}"${c.q ? "" : " disabled"}>${ico("minus")}</button><b aria-live="polite">${c.q}</b><button data-a="cu:${p.id}:1" aria-label="${_("زوّد", "More")}: ${esc(pnt(p))}">${ico("plus")}</button></span>`; };
const cuSum = () => { let s = 0, n = 0; Object.keys(S.ui.cu).forEach(id => { const p = P(id), c = S.ui.cu[id], v = p && c.q > 0 && cuV(p); if (v) { s += v.pr * c.q; n += c.q; } }); return { s, n }; };
const cuTot = () => { const { s, n } = cuSum(), x = (S.ui.cx || "").trim(), sh = shut(); return `<div class="tot"><span>${_("المجموع", "Total")}${n ? ` <small>(${_(`${num(n)} صنف`, `${num(n)} items`)})</small>` : ""}</span><b>${m(s)}${x ? ` <small class="cxp">+ ${_("الزيادات", "the extras")}</small>` : ""}</b></div>${x ? `<p class="cuw">${ico("pen")}<span>${_("هيبقى فيه زيادة في السعر على الزيادات اللي كتبتها. المطعم هيقولك المبلغ النهائي قبل ما يجهّز طلبك.", "The extras you wrote will add to the price. The place tells you the final amount before making your order.")}</span></p>` : ""}<button class="cta w" data-a="cuadd"${n && !sh ? "" : " disabled"}>${sh ? shutT() : n ? `${_("ضيف الطلب المخصوص", "Add the custom order")} · ${m(s)}${x ? " +" : ""}` : _("اختار صنف واحد على الأقل", "Choose at least one item")}</button>`; };
const cuSheet = () => `<div class="in cu">${shutNote()}<p class="mutp">${_("اختار اللي نفسك فيه من المنيو كله بالعدد، واكتب تحت أي زيادات أو طريقة تجهيز. المجموع بيتحسب لوحده.", "Pick anything from the whole menu with how many, and write any extras or how you want it below. The total adds up by itself.")}</p>${cuGroups().map(g => `<section class="cug"><h3>${E(g.n)}</h3>${g.l.map(p => `<div class="cr${(S.ui.cu[p.id] || {}).q ? " on" : ""}" id="cr${p.id}">${cuRow(p)}</div>`).join("")}</section>`).join("")}<label class="fl cux">${_("الزيادات والطلبات الخاصة (اختياري)", "Extras and special requests (optional)")}<textarea data-i="cx" id="cuX" maxlength="300" rows="3" placeholder="${_("زي: رز زيادة، طحينة على جنب، الفراخ متقطعة", "e.g. extra rice, tahini on the side, the chicken cut up")}">${esc(S.ui.cx || "")}</textarea></label><div class="cut" id="cuT">${cuTot()}</div></div>`;
const cuOpen = () => { if (!CU()) return; sheet(cuSheet, "bottom", () => CUL(), "qov qcu"); };
/* one row and the sum change in place: the list stays where it was scrolled, and the pressed button keeps the focus */
const upCu = id => { const e = $("cr" + id), p = P(id), a = document.activeElement && document.activeElement.closest && document.activeElement.closest("#cr" + id) ? document.activeElement.dataset.a : null; if (e && p) { e.innerHTML = cuRow(p); e.classList.toggle("on", !!(S.ui.cu[id] || {}).q); if (a) { const b = e.querySelector(`[data-a="${a}"]`); if (b && !b.disabled) b.focus(); } } const tt = $("cuT"); if (tt) tt.innerHTML = cuTot(); };
const cuBan = () => CU() && t.P.some(cuOk) ? `<div class="qcu0w"><button class="qcu0" data-a="cuo"><span class="qcui">${ico("pen")}</span><span class="qcut"><b>${_("طلب مخصوص", "Custom order")}</b><small>${_("اختار من المنيو كله واكتب الزيادات اللي نفسك فيها", "Pick from the whole menu and write the extras you want")}</small></span><span class="qcug">${_("اعمل طلبك", "Make yours")}</span></button></div>` : "";

/* ---- the order ---- */
const noteOf = l => (l.x || "").split(" · ").find(x => x.startsWith(NOTE())) || "";
const noteUI = l => { if (O("note", true) === false) return ""; const n = noteOf(l).slice(NOTE().length), p = P(l.id), d = p && isD(p); return S.ui.fe === l.k ? `<form class="ne" data-s="ne:${l.i}"><input id="neI" maxlength="120" value="${esc(n)}" placeholder="${d ? _("زي: تلج قليل", "e.g. little ice") : _("زي: من غير بصل", "e.g. no onions")}" aria-label="${d ? _("ملاحظة للبار", "A note for the bar") : _("ملاحظة للمطبخ", "A note for the kitchen")}" autofocus><button class="gho sm">${_("حفظ", "Save")}</button></form>` : `<button class="lk ne0" data-a="ne:${l.i}">${ico("pen")} ${n ? `<span>${esc(n)}</span>` : d ? _("ملاحظة للبار", "A note for the bar") : _("ملاحظة للمطبخ", "A note for the kitchen")}</button>`; };
const setNote = (i, txt) => { txt = String(txt || "").trim().slice(0, 120); const L = C().map(l => { if (l.i !== +i) return l; const rest = (l.x || "").split(" · ").filter(x => x && !x.startsWith(NOTE())); return { ...l, x: [...rest, ...(txt ? [NOTE() + txt] : [])].join(" · ") }; }), out = []; L.forEach(l => { const k = l.v + "|" + l.x + "|" + (l.g || ""), e = out.find(z => z.k === k); if (e) e.q += l.q; else out.push({ k, v: l.v, q: l.q, x: l.x || "", g: l.g || "" }); }); S.ui.fe = null; setCart(out.map(l => ({ v: l.v, q: l.q, x: l.x, g: l.g }))); };
/* food in the order and no drink: «تشرب معاها إيه؟» with the drinks most ordered */
const pairs = () => { if (O("pair", true) === false || hasD()) return ""; const L = C().map(l => P(l.id)).filter(Boolean); if (!L.some(p => !isD(p))) return ""; const ds = [...new Set([...window.best(60), ...t.P])].filter(p => p.av && isD(p)).slice(0, 6); return ds.length ? `<div class="qpr oc0"><b class="sgh">${CUP()} ${_("تشرب معاها إيه؟", "Something to drink with it?")}</b><div class="qps">${ds.map(pcard).join("")}</div></div>` : ""; };
const order = () => { const L = C(), b = bill(), mn = b.stop === "min" ? b.min : 0, sh = shut(); if (!L.length) return `<div class="in oc emp"><p class="oe">${ico("bag")}</p><p>${_("طلبك لسه فاضي. اختار من المنيو وهيتجمّع هنا.", "Your order is empty. Pick from the menu and it gathers here.")}</p><button class="cta" data-a="close">${_("شوف المنيو", "See the menu")}</button>${CU() ? `<button class="gho" data-a="cuo">${ico("pen")} ${_("اعمل طلب مخصوص", "Make a custom order")}</button>` : ""}</div>`; return `<div class="in oc">${shutNote()}<ul class="ol">${L.map(l => { const p = P(l.id), o = (l.o || []).map(x => _(x)).filter(Boolean), rest = (l.x || "").split(" · ").filter(x => x && !x.startsWith(NOTE())); return `<li class="${l.err ? "bad" : ""}">${l.im && l.im.p ? `<span class="oli">${im(l.im, "")}</span>` : ""}<div class="olb"><div class="olr"><b>${pn(p)}</b><span>${l.old > l.pr ? `<s>${m(l.old * l.q)}</s> ` : ""}${m(l.pr * l.q)}</span></div>${o.length || rest.length ? `<small>${esc([...o, ...rest].join(_("، ", ", ")))}</small>` : ""}${l.err ? `<p class="err">${errT(l.err)}</p>` : ""}${noteUI(l)}<div class="olq">${step(l.i, l)}<button class="ic" data-a="rm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("trash")}</button></div></div></li>`; }).join("")}</ul>${C().some(hasX) ? `<p class="qfn lt">${ico("pen")} ${_("طلبك المخصوص فيه زيادات: سعرها بيتضاف لما المطعم يأكد معاك.", "Your custom order has extras: their price is added once the place confirms it with you.")}</p>` : ""}${pairs()}${upBox(2)}<div class="otl">${window.freeBar()}<div class="tot"><span>${_("الأصناف", "Items")}</span><b>${m(b.s)}</b></div>${b.offs.map(o => `<div class="tot dsc"><span>${E(o.n)}</span><b>−${m(o.a)}</b></div>`).join("")}${mn ? `<p class="err">${_(`أقل طلب ${mt(mn)}، ضيف ${mt(Math.max(0, mn - b.s))} كمان`, `The minimum order is ${mt(mn)}: add ${mt(Math.max(0, mn - b.s))} more`)}</p>` : ""}<button class="cta w" data-a="bagco"${mn || sh ? " disabled" : ""}>${sh ? shutT() : `${_("كمّل الطلب", "Checkout")} · ${m(b.tot)}`}</button><p class="mutp sm">${_("التوصيل بيتحسب في الخطوة الجاية.", "Delivery is worked out in the next step.")}</p>${window.waCart()}</div></div>`; };
/* the bar at the bottom: how many dishes and drinks, and the sum */
const bbar = () => { const n = cn(); let f = 0, d = 0; C().forEach(l => { const p = P(l.id); if (p && isD(p)) d += l.q; else f += l.q; }); return `<div class="obar ${SH.chat && SH.chat.on ? "ch" : ""}" data-bagbar ${n ? "" : "hidden"}><button data-a="cart"><span class="obn">${n}</span><span class="obt">${_("شوف طلبك", "View your order")}${f && d ? `<small>${FOOD()}${f}<i></i>${CUP()}${d}</small>` : ""}</span><b>${m(sub())}</b></button></div>`; };
let tm = 0, lastK = "";
Object.assign(t, {
  init() { Object.assign(S.ui, { sq: 1, sn: "", sid: null, fe: null, lj: null, pin: null, w: null, tp: "h", sg: 2, pt: 0, cu: {}, cx: "" }); },
  hd: () => `<header class="hd"><div class="hdr">${S.view === "home" ? hb.menu() : hb.back()}${brand("wm")}<span class="sp"></span>${hb.search()}${hb.lang()}${hb.theme()}${hb.bag("bag")}</div></header>`,
  home: () => { count(); const Wd = worlds(), w = wOf(Wd); return `${hero(Wd)}${bigSw(Wd, w)}${cuBan()}${secs([...OWN, ...REST])}${bar(Wd, w)}${menu(Wd, w)}${secs([...OWN, ...TOP]).slice(campaign().length)}${revSec()}`; },
  /* a category or the offers: the whole menu of its world, opened at that section */
  list: a => { count(); const Wd = worlds(), g = [...Wd.f, ...Wd.d].find(x => x.id === a); if (g && Wd.two && S.ui.lj !== a) S.ui.w = g.w; const w = wOf(Wd), at = CATS[a] && g ? a : a === "sale" ? "sale" : null; return `<div class="lh0"><h1>${a && CATS[a] ? E(CATS[a].n) : a === "sale" ? _("العروض", "Offers") : _("المنيو", "Menu")}</h1>${chips()}</div>${bar(Wd, w, at)}${menu(Wd, w)}`; },
  pdp: p => { count(); reset(p); const s = sel(p), f = imOf(p, s), ims = [f, ...p.im.filter(x => !f || x.p !== f.p)].filter(Boolean), d = isD(p), more = O("pair", true) === false ? (p.rel.length ? p.rel.map(P).filter(Boolean) : inCat(p.c).filter(x => x !== p)).filter(x => x.av).slice(0, 6) : withL(p, 6); return `${crumbs(p)}<div class="pd${d ? " pdd" : ""}"><div class="pdi">${ims.length ? `<button class="pz" data-a="zoom:${p.id}:0" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(ims[0], pnt(p), "", "(min-width:820px) 50vw, 100vw")}</button>${ims.length > 1 ? `<div class="pth">${ims.slice(1, 5).map((x, i) => `<button data-a="zoom:${p.id}:${i + 1}" aria-label="${_("صورة", "Picture")} ${i + 2}">${im(x, "")}</button>`).join("")}</div>` : ""}` : ""}</div><div class="pdb">${panel(p, "h1")}${waBuy(p)}${descr(p)}${specs(p)}<div class="shr">${share(p)}</div></div></div>${revBox(p)}${more.length ? `<section class="ms"><header><h2>${O("pair", true) === false ? _("بيتطلب معاه", "Goes well with") : d ? _("وكُل معاه", "Something to eat with it") : _("تشرب معاه إيه؟", "Something to drink with it?")}</h2></header><div class="${more.every(isD) ? "dg" : "fg"}">${more.map(card).join("")}</div></section>` : ""}`; },
  co: () => shut() ? `<div class="okp qfc"><p class="oe">${ico("clock")}</p><h1>${shutT()}</h1><p class="mutp">${_("طلبك محفوظ في السلة. كمّله أول ما نفتح.", "Your order is kept in the bag. Finish it once we open.")}</p><button class="cta" data-a="go:home">${_("رجوع للمنيو", "Back to the menu")}</button></div>` : (late() ? `<div class="wrapk">${shutNote()}</div>` : "") + window.checkout(),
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
    const L = all(".qbar [data-r]"); if (!L.length) return; const sc = $("sc"), line = sc.getBoundingClientRect().top + off() + 24;
    let c = L[0].dataset.r; L.forEach(b => { const e = $("ms-" + b.dataset.r); if (e && e.getBoundingClientRect().top <= line) c = b.dataset.r; });
    const pin = S.ui.pin && $("ms-" + S.ui.pin); if (pin) { const r = pin.getBoundingClientRect(); if (Date.now() - S.ui.pinT < 1500 || (r.top < sc.getBoundingClientRect().bottom - 60 && r.bottom > line)) c = S.ui.pin; else S.ui.pin = null; }
    L.forEach(b => { const on = b.dataset.r === c; if ((b.getAttribute("aria-current") === "true") !== on) { b.setAttribute("aria-current", on); if (on) { const w = b.parentNode, r = b.getBoundingClientRect(), q = w.getBoundingClientRect(); w.scrollBy({ left: r.left - q.left - (q.width - r.width) / 2, behavior: still() ? "auto" : "smooth" }); } } });
  },
  sub: { ne: (f, i) => setNote(i, ($("neI") || {}).value) },
  inp: { sn: v => { S.ui.sn = v; }, cx: v => { S.ui.cx = String(v || "").slice(0, 300); const e = $("cuT"); if (e) e.innerHTML = cuTot(); } },
  chg: { cv: (v, id) => { const p = P(id); if (!p) return; (S.ui.cu[id] || (S.ui.cu[id] = { q: 0 })).v = v; upCu(id); } },
  act: {
    /* + on a dish or drink: straight in when there's nothing to choose, else its sheet */
    sp: (id, el) => { const p = P(id); if (!p || !p.av) return; if (shut()) return toast(shutT()); if (!simple(p)) return open(id); const v = varOf(p, sel(p)) || p.vs[0]; if (!v) return open(id); const l = C().find(x => x.v === v.id && !x.x); if (l) A.q(l.i, 1); else { if (!addV(v.id, p.mn)) return; addTo(el, p); pairT(p); } },
    sm: id => { const p = P(id), l = [...C()].reverse().find(x => x.id === String(id)); if (l) A.q(l.i, l.q <= p.mn ? -l.q : -1); },
    /* a cup on a drink's card: that size straight in, or its sheet with the size picked when there's more to choose */
    cup: (id, vi, el) => {
      const p = P(id); if (!p || !p.av || !cupsOf(p)) return; if (shut()) return toast(shutT()); const v = p.o[0].v[+vi]; if (!v) return;
      const x = cupV(p, v); if (!x || !canVal(p, 0, v[0])) return toast(_("الحجم ده خلص. اختار غيره.", "That size is sold out. Pick another."));
      if (p.ask.length || choose(p)) { S.ui.sid = null; reset(p); sel(p)[0] = v[0]; return open(id); }
      const l = C().find(y => y.v === x.id && !y.x); if (l) A.q(l.i, 1); else { if (!addV(x.id, p.mn)) return; addTo(el, p); }
    },
    /* the pairs: a simple one straight in (the order sheet stays), else its own sheet */
    pq: (id, el) => { const p = P(id); if (!p || !p.av) return; if (shut()) return toast(shutT()); if (!simple(p)) { closeS(true); return open(id); } const v = varOf(p, sel(p)) || p.vs[0]; if (!v || !addV(v.id, p.mn)) return; toast(_("اتضاف لطلبك", "Added to your order")); if (sheetOpen()) RS(); },
    cuo: () => { if (shut()) toast(shutT()); closeS(true); cuOpen(); },
    cu: (id, d) => { const p = P(id); if (!p || !cuOk(p)) return; const c = S.ui.cu[id] || (S.ui.cu[id] = { q: 0 }); let n = c.q + (+d || 0); if (+d > 0 && n < (p.mn || 1)) n = p.mn || 1; if (+d < 0 && n < (p.mn || 1)) n = 0; if (p.mx && n > p.mx) n = p.mx; c.q = Math.max(0, Math.min(50, n)); upCu(id); },
    cuadd: () => {
      if (shut()) return toast(shutT()); const L = Object.keys(S.ui.cu).map(id => ({ p: P(id), c: S.ui.cu[id] })).filter(o => o.p && o.c.q > 0 && cuOk(o.p) && cuV(o.p)); if (!L.length) return;
      const x = (S.ui.cx || "").trim().slice(0, 300); let ok = 0; L.forEach(o => { if (addV(cuV(o.p).id, o.c.q, [CUL(), !ok && x ? XL() + x : ""].filter(Boolean).join(" · "))) ok++; }); if (!ok) return;
      S.ui.cu = {}; S.ui.cx = ""; closeS(); toast(_("طلبك المخصوص اتضاف", "Your custom order is in"), _("شوف الطلب", "View order"), "cart");
    },
    qw: w => setW(w === "d" ? "d" : "f"),
    pw: () => { closeS(true); setW("d"); },
    tp: k => { S.ui.tp = k === "c" ? "c" : "h"; re(); },
    sg: i => { S.ui.sg = Math.max(0, Math.min(3, +i || 0)); re(); },
    sq: d => { const p = P(S.ui.sid); if (!p) return; const v = varOf(p, sel(p)); let n = Math.max(p.mn || 1, (S.ui.sq || 1) + +d); if (v && v.st != null && p.om !== "order" && n > v.st) { n = Math.max(1, v.st); toast(_(`المتاح ${v.st} بس`, `Only ${v.st} left`)); } if (p.mx && n > p.mx) n = p.mx; if (n > 50) n = 50; S.ui.sq = n; re(); },
    sadd: (id, el) => {
      const p = P(id); if (shut()) return toast(shutT()); const g = askGap(p);
      document.querySelectorAll("[id^=ake]").forEach(e => { e.textContent = ""; });
      if (g >= 0) { const e = document.querySelector(`#ovl #ake${p.id}_${g}`) || $(`ake${p.id}_${g}`); if (e) e.textContent = p.ask[g].k === "pic" ? _("ابعت الصورة الأول", "Add the picture first") : _("اكتب دي الأول", "Fill this in first"); HL(`#ak${p.id}_${g}`); return; }
      const note = (S.ui.sn || "").trim().slice(0, 120), x = [optT(p), askT(p), note ? NOTE() + note : ""].filter(Boolean).join(" · "), w = el.closest(".dsh");
      const k = buy(p, { q: S.ui.sq || p.mn || 1, x, quiet: 1, from: w ? null : document.querySelector("#st .pdi img") }); if (!k) return;
      S.ask[p.id] = {}; S.ui.sid = null; if (w) closeS(); else { reset(p); R(true); }
      if (!pairT(p)) toast(_("اتضاف لطلبك", "Added to your order"), _("شوف الطلب", "View order"), "cart");
    },
    mt: id => { if (S.view !== "home" && S.view !== "list") return A.go("home"); S.ui.pin = id; S.ui.pinT = Date.now(); jump(id, 1); t.onS(); },
    ne: i => { const l = C().find(x => x.i === +i); S.ui.fe = l ? l.k : null; RS(); const e = $("neI"); if (e) e.focus(); },
    dpage: id => { closeS(true); A.go("p", id); },
    quick: id => open(id), add: (id, el) => t.act.sp(id, el),
    go: (v, a) => { if (typeof a === "object") a = null; if (v === "p" && a && (S.view === "home" || S.view === "list")) return open(a); A.go(v, a); }
  }
});
})();
