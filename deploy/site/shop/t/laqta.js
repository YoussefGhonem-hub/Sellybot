/* لقطة (laqta): a café or restaurant whose food sells by its photo (brunch, coffee and dessert bars, burgers, sushi, grills), browsed
   on a phone the way people browse stories: one dish per screen. The menu is a vertical stack of full-screen "shots" (scroll-snap, no
   carousel library): the photo, the name in a big display face, a short line, the price and one tap to add; a dish with sizes or
   choices opens a small sheet. A strip of section chips jumps between sections, and «الشبكة» shows everything small for whoever wants
   to scan. On a wide screen the shot stands in a tall frame beside a calm list of its section. Pictures load only for the shots next
   to the one on screen, so a long menu stays light. A dish with no photo gets a shot of its own made of type, not a grey box.
   The bag is a small floating counter over the shots that opens the real bag and checkout: totals are only what the server charges.
   The dish fields (sh, deal, inc, hot, veg, ppl, kcal, kind, temp, sug) and the hours are the ones of «قعدة», «ع الماشي» and
   «سُفرة», so a place that moves between them keeps what it typed. */
(() => {
const t = T.laqta = {
  id: "laqta",
  f: "family=Jomhuria&family=Almarai:wght@300;400;700;800",
  fd: ["'Jomhuria',serif", "'Jomhuria',serif"], ft: ["'Almarai',Tahoma,sans-serif", "'Almarai',Arial,sans-serif"],
  tk: {
    light: { bg: "#f2f3f7", fg: "#191c2b", mut: "#575c6e", line: "#dcdfe8", line2: "#b9bdcc", card: "#ffffff", ac: "#2b44e0", tile: "#e6e8f0", ok: "#17714a", r: "14px", rl: "22px", rb: "999px" },
    dark: { bg: "#0f1220", fg: "#eef0f6", mut: "#a6abbd", line: "#262a3d", line2: "#3c4159", card: "#181b2c", ac: "#8e9cff", tile: "#202438", ok: "#5fcf96", r: "14px", rl: "22px", rb: "999px" }
  },
  sw: ["#2b44e0", "#191c2b", "#0f7a5c", "#b5401f"]
};

const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), all = q => document.querySelectorAll("#st " + q);
const O = (k, d) => { const v = (LK().opts || {})["laqta." + k]; return v === undefined || v === null || v === "" ? d : v; };
const small = p => p.replace(/(\.\w+)$/, "-s$1");
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const re = () => { if (sheetOpen()) RS(); else R(true); };

/* ---- drawn icons ---- */
const svg = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const STEAM = c => svg('<path d="M7 20c-1.6-1.7 1.6-3.1 0-4.8s1.6-3.1 0-4.8M12 18c-1.6-1.7 1.6-3.1 0-4.8s1.6-3.1 0-4.8 1.6-3 0-4.6M17 20c-1.6-1.7 1.6-3.1 0-4.8s1.6-3.1 0-4.8"/>', c);
const SNOW = c => svg('<path d="M12 2.5v19M3.8 7.2l16.4 9.6M3.8 16.8l16.4-9.6"/><path d="M9.3 4 12 6.6 14.7 4M9.3 20 12 17.4l2.7 2.6M4.3 11.1l3.6 1-1 3.6M19.7 12.9l-3.6-1 1-3.6"/>', c);
const CUBE = c => svg('<path d="M12 3.5 19.5 7.6v8.8L12 20.5l-7.5-4.1V7.6L12 3.5Z"/><path d="M4.5 7.6 12 11.8l7.5-4.2M12 11.8v8.7"/>', c);
const GRID = c => svg('<rect x="4" y="4" width="6.5" height="6.5" rx="1.5"/><rect x="13.5" y="4" width="6.5" height="6.5" rx="1.5"/><rect x="4" y="13.5" width="6.5" height="6.5" rx="1.5"/><rect x="13.5" y="13.5" width="6.5" height="6.5" rx="1.5"/>', c);
const SHOTS = c => svg('<rect x="6" y="2.8" width="12" height="18.4" rx="2.6"/><path d="M9.5 17.6h5"/>', c);
const MENU = c => svg('<path d="M6 3.5h12v17H6z"/><path d="M9 8h6M9 11.5h6M9 15h3.5"/>', c);
const UP = c => svg('<path d="m6 14.5 6-6 6 6"/>', c);
const INFO = c => svg('<circle cx="12" cy="12" r="8.5"/><path d="M12 11v5.2M12 7.6v.2"/>', c);
const CHI = '<path d="M15.2 6.4c2.6.5 4.4 2.8 3.8 5.7-.9 4.5-6.2 8.4-12.3 8.4-1.2 0-1.5-.9-.6-1.5 3.7-2.3 5.3-5 6.3-8.6.5-1.9 1.2-3.3 2.8-4Z"/><path d="M15.2 6.4c0-1.7.9-2.9 2.6-3.4"/>';
const chili = () => svg(CHI, "chi");

/* ---- open or closed: the owner's hours, Cairo time (as «سُفرة» and «قعدة») ---- */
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
const pill = () => { const s = state(); if (!s) return ""; return s.on ? `<span class="lpo on"><i></i>${_("مفتوح دلوقتي", "Open now")}${s.till == null ? _(" طول اليوم", ", all day") : _(" لحد ", " until ") + HR(s.till)}</span>` : `<span class="lpo"><i></i>${_("مقفول دلوقتي", "Closed now")}${s.h >= 0 ? _("، بنفتح ", ", opens ") + whenT(s) : ""}</span>`; };

/* the menu as one page to read or print (ShopMenu.cs) */
const menuUrl = () => url("home").replace(/\/$/, "") + "/menu";
const facts = () => {
  const s = SH.ship, eta = +O("eta", 0), mn = +(SH.order || {}).min || 0, fee = s.over === 0 ? _("التوصيل مجاني", "Free delivery") : s.mode === "ask" ? _("التوصيل بيتحدد مع التأكيد", "Delivery fee on confirmation") : s.mode === "zones" && s.zones.length ? _("التوصيل من ", "Delivery from ") + mt(Math.min(s.fee, ...s.zones.filter(z => !z.off).map(z => z.f))) : _("التوصيل ", "Delivery ") + mt(s.fee), pl = pill();
  return `<ul class="lfa">${pl ? `<li>${pl}</li>` : ""}${eta ? `<li>${ico("clock")} ${_(`بيوصل في حوالي ${eta} دقيقة`, `Delivered in about ${eta} min`)}</li>` : ""}<li>${ico("truck")} ${fee}</li>${mn > 0 ? `<li>${ico("cash")} ${_("أقل طلب ", "Minimum order ")}${mt(mn)}</li>` : ""}</ul>`;
};
const shutNote = () => shut() ? `<p class="lfn">${ico("clock")} <span>${shutT()}. ${_("اتفرّج على المنيو، والطلب بيفتح أول ما نفتح.", "Look through the menu; ordering opens when we do.")}</span></p>` : late() ? `<p class="lfn lt">${ico("clock")} <span>${_("مقفولين دلوقتي، وطلبك هيتجهز أول ما نفتح ", "We're closed now; your order will be made when we open ")}${whenT(state())}.</span></p>` : "";

const DRX = /مشروب|مشاريب|عصير|عصاير|قهو|كافيه|كوفي|شاي|سموذ|ميلك ?شيك|موهيتو|ليمونا|كوكتيل|فراب|لاتيه|نسكافيه|كابتشين|اسبريسو|إسبريسو|ماتشا|drink|juice|coffee|\btea\b|beverage|smoothie|milkshake|latte|espresso|mocktail|lemonade|frapp|matcha/i;
const catN = id => { const k = CATS[id]; return k ? (k.n || []).join(" ") + (k.p && CATS[k.p] ? " " + (CATS[k.p].n || []).join(" ") : "") : ""; };
const isD = p => { const k = p.x.kind; return k === "d" ? true : k === "f" ? false : !!p.x.temp || p.cs.some(c => DRX.test(catN(c))); };
const sugOn = p => isD(p) && (p.x.sug === true || p.x.sug === "true");
const choose = p => isD(p) && (p.x.temp === "hc" || sugOn(p));
const TEMP = { h: ["سخن", "Hot"], c: ["ساقع", "Iced"] };
const SUG = [["سادة", "No sugar"], ["ع الريحة", "A little sugar"], ["مظبوط", "Medium sugar"], ["زيادة", "Extra sugar"]];

/* ---- a dish's small facts ---- */
const HOT = [null, ["حار شوية", "A little spicy"], ["حار", "Spicy"], ["حار نار", "Very spicy"]];
const veg = p => p.x.veg === true || p.x.veg === "true";
const tags = (p, long) => {
  const L = [], hot = Math.min(3, +p.x.hot || 0), ppl = +p.x.ppl || 0, kc = +p.x.kcal || 0, tp = isD(p) && p.x.temp;
  if (tp === "hc") L.push(`<span class="tg">${STEAM()}${SNOW()}${_("سخن أو ساقع", "Hot or iced")}</span>`);
  else if (tp) L.push(`<span class="tg">${tp === "c" ? SNOW() : STEAM()}${_(TEMP[tp])}</span>`);
  if (veg(p)) L.push(`<span class="tg v">${ico("leaf")}${_("نباتي", "Vegetarian")}</span>`);
  if (hot) L.push(`<span class="tg h">${chili().repeat(hot)}${E(HOT[hot])}</span>`);
  if (ppl) L.push(`<span class="tg">${_(`يكفي ${ppl}`, `Serves ${ppl}`)}</span>`);
  if (long && kc) L.push(`<span class="tg">${_(`${num(kc)} سعر حراري`, `${num(kc)} kcal`)}</span>`);
  return L.length ? `<p class="tgs">${L.join("")}</p>` : "";
};

/* ---- how many of each dish are in the bag ---- */
let Q = {}; const count = () => { Q = {}; C().forEach(l => { Q[l.id] = (Q[l.id] || 0) + l.q; }); };
const inQ = p => Q[p.id] || 0;
const simple = p => !p.o.length && !p.ask.length && !choose(p);   /* nothing to choose: one tap puts it in */
/* the shot's button: «ضيف» with its price; then − n + for a dish with nothing to choose, or «ضيف تاني» with how many */
const ctl = (p, sm) => { const n = inQ(p), nm = esc(pnt(p)); if (simple(p) && n) return `<span class="qc"><button data-a="sm:${p.id}" aria-label="${_("قلّل", "Less")} ${nm}">${ico(n <= p.mn ? "trash" : "minus")}</button><b aria-live="polite">${n}</b><button data-a="sp:${p.id}" aria-label="${_("زوّد", "More")} ${nm}">${ico("plus")}</button></span>`;
  return sm ? `<button class="ad" data-a="sp:${p.id}" aria-label="${_("ضيف", "Add")} ${nm}">${n ? `<b>${n}</b>` : ico("plus")}</button>` : `<button class="add" data-a="sp:${p.id}" aria-label="${_("ضيف", "Add")} ${nm}">${ico("plus")}<span>${n ? _("ضيف تاني", "Add another") : simple(p) ? _("ضيف", "Add") : _("اختار وضيف", "Choose and add")}</span>${n ? `<b>${n}</b>` : ""}</button>`; };
const paint = () => { count(); all("[data-ctl]").forEach(e => { const p = P(e.dataset.ctl), n = p && String(inQ(p)); if (p && e.dataset.k !== n) { e.dataset.k = n; e.innerHTML = ctl(p, e.dataset.sm); } }); };

/* ---- the menu's sections: the offers first («حطه في العروض», with what's in them), then each section; a dish is shown once ---- */
const deal = p => p.x.deal === true || p.x.deal === "true";
const inC = id => inCat(id).filter(p => !deal(p));
const groups = () => {
  const out = [], ds = t.P.filter(deal).sort((a, b) => (b.av - a.av) || (b.ft - a.ft) || (b.sd - a.sd));
  if (ds.length) out.push({ id: "sale", n: ["العروض", "Offers"], l: ds });
  t.cats.forEach(k => { const subs = k.sub.filter(s => inC(s.id).length); if (subs.length) { const set = new Set(), at = out.length; subs.forEach(s => { const l = inC(s.id); l.forEach(p => set.add(p)); out.push({ id: s.id, n: s.n, d: s.d, l }); }); const rest = inC(k.id).filter(p => !set.has(p)); if (rest.length) out.splice(at, 0, { id: k.id, n: k.n, d: k.d, l: rest }); } else { const l = inC(k.id); if (l.length) out.push({ id: k.id, n: k.n, d: k.d, l }); } });
  const seen = new Set(); out.forEach(g => { g.l = g.l.filter(p => !seen.has(p) && seen.add(p)); });
  const rest = t.P.filter(p => !seen.has(p)); if (rest.length) out.push({ id: "0", n: out.length ? ["أصناف تانية", "More"] : ["المنيو", "Menu"], l: rest });
  return out.filter(g => g.l.length);
};
const topSet = () => O("best", true) === false ? new Set() : new Set(window.best(40).filter(p => p.av && p.sd > 0 && !deal(p)).slice(0, 6));
const grid = () => S.ui.view === "grid";
const chips = (G, at) => `<nav class="lqc" aria-label="${_("أقسام المنيو", "Menu sections")}"><div class="lqs" data-k="lqs">${G.length > 1 ? G.map((g, i) => `<a href="${CATS[g.id] || g.id === "sale" ? url("list", g.id) : url("home")}" data-a="lqg:${g.id}" data-r="${g.id}" aria-current="${at ? g.id === at : i === 0}">${E(g.n)}</a>`).join("") : ""}</div><button class="lqv" data-a="lqv" aria-pressed="${grid()}" aria-label="${grid() ? _("شوف صنف صنف", "One dish at a time") : _("شوف الكل صغير", "See everything small")}">${grid() ? SHOTS() : GRID()}<span>${grid() ? _("صنف صنف", "One by one") : _("الشبكة", "Grid")}</span></button></nav>`;

/* ---- the shots ---- */
const gone = () => `<span class="so">${_("خلص النهارده", "Sold out today")}</span>`;
const sv = p => p.av && p.old > p.pr && !(p.hi > p.lo) ? `<span class="sv">${_("وفّر ", "Save ")}${mt(p.old - p.pr)}</span>` : "";
const incL = p => (Array.isArray(p.x.inc) ? p.x.inc : []).map(r => r && typeof r === "object" ? String((S.lang === "en" && r.ie) || r.i || "").trim() : String(r || "").trim()).filter(Boolean);
const incUl = p => { const l = incL(p); return l.length ? `<ul class="inc" aria-label="${_("العرض فيه", "The offer has")}">${l.map(x => `<li>${esc(x)}</li>`).join("")}</ul>` : ""; };
/* a shot's picture waits in data-* until the shot before it is on screen (lazy(), below) */
const shotIm = (p, alt) => { const x = p.im[0]; return `<img data-ls="${SH.img}${small(x.p)}" data-lss="${SH.img}${small(x.p)} 480w, ${SH.img}${x.p} 1300w" sizes="(min-width:760px) 460px, 100vw" alt="${esc(alt)}" decoding="async"${x.f ? ` style="object-position:${x.f}"` : ""}>`; };
/* no photo: a shot made of type, the name set big on the ink, its first letter drawn as an outline behind it */
const first = p => { const s = String(pnt(p) || "").replace(/^(ال)/, "").trim(); return s ? [...s][0] : "·"; };
const shot = (p, g, i, n, top) => {
  const pic = p.im[0], dl = deal(p), ex = tx2(p.x.sh);
  return `<article class="sh${pic ? "" : " np"}${p.av ? "" : " out"}" id="sh-${p.id}" data-p="${p.id}" data-g="${g.id}" data-i="${i}" aria-label="${esc(pnt(p))}" aria-posinset="${i + 1}" aria-setsize="${n}">
<div class="shp">${pic ? shotIm(p, pnt(p)) : `<span class="shn" aria-hidden="true">${esc(first(p))}</span>`}</div>
<div class="shs"><p class="shg">${E(g.n)}${top.has(p) ? `<span class="shb">${_("من الأكتر طلبًا", "A favourite")}</span>` : ""}${dl ? `<span class="shb">${_("عرض", "Offer")}</span>` : ""}</p>
<h2 class="shm"><a ${lnk(p)}>${pn(p)}</a></h2>${window.rate ? window.rate(p) || "" : ""}${dl && incL(p).length ? incUl(p) : ex ? `<p class="shd">${esc(ex)}</p>` : ""}${tags(p)}
<div class="shf">${p.av ? `<p class="shpr">${pr(p)}${sv(p)}</p><div class="sha" data-ctl="${p.id}" data-k="${inQ(p)}">${ctl(p)}</div>` : gone()}</div></div>
<div class="shr"><button class="ic fvb" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Favourite")}: ${esc(pnt(p))}">${ico("heart")}</button><a class="ic" ${lnk(p)} aria-label="${_("تفاصيل", "Details")}: ${esc(pnt(p))}">${INFO()}</a></div></article>`;
};
/* the first shot: the place itself, its picture (the owner's «الصورة الكبيرة», or the slider's first), the facts, and where to swipe */
const cover = () => {
  const L = LK().hero || {}, h = L.img ? L : ((typeof window.slides === "function" ? window.slides() : []).find(x => x.img) || L), ti = _(h.title || ["", ""]) || _(SH.name), tx = _(h.text || ["", ""]);
  const fp = !h.img && t.P.find(p => p.im[0]);
  return `<section class="sh cv${h.img || fp ? "" : " np"}" id="sh-cv" data-g="" data-i="-1" aria-label="${esc(_(SH.name))}"><div class="shp">${h.img ? pict(h) : fp ? shotIm(fp, "") : `<span class="shn" aria-hidden="true">${esc([...String(_(SH.name) || "·")][0])}</span>`}</div>
<div class="shs"><h1 class="cvh">${esc(ti)}</h1>${tx ? `<p class="shd">${esc(tx)}</p>` : ""}${facts()}<a class="cvm" href="${menuUrl()}">${MENU()} ${_("المنيو كله بالأسعار", "The whole menu with prices")}</a>
<button class="cvn" data-a="lqn:1">${UP()}<span>${_("اسحب لفوق وشوف الأصناف", "Swipe up for the dishes")}</span></button></div></section>`;
};
const feed = (G, withCover) => { const top = topSet(), L = G.flatMap(g => g.l.map(p => [p, g])), n = L.length; return `<div class="lqf" id="lqf" tabindex="0" role="feed" aria-label="${_("المنيو، صنف في كل شاشة. الأسهم لفوق وتحت بتقلّب", "The menu, one dish a screen. The up and down arrows move through it")}" aria-busy="false">${withCover ? cover() : ""}${L.map(([p, g], i) => shot(p, g, i, n, top)).join("")}${n ? "" : `<p class="lqe">${_("المنيو لسه بيتجهّز.", "The menu is being prepared.")}</p>`}</div><div class="lqp" aria-hidden="true"><i></i></div>`; };
/* beside the frame on a wide screen: the section on screen, calm, every dish a line; the one in the frame is marked */
const side = (G, gid, pid) => { const g = G.find(x => x.id === gid) || G[0]; if (!g) return ""; return `<h2>${E(g.n)}</h2>${g.d && _(g.d) ? `<p class="lqd">${E(g.d)}</p>` : ""}<ol>${g.l.map(p => `<li><button data-a="lqto:${p.id}" aria-current="${String(p.id) === String(pid)}"><span><b>${pn(p)}</b>${tx2(p.x.sh) ? `<small>${esc(tx2(p.x.sh))}</small>` : ""}</span><em>${p.av ? pr(p) : _("خلص", "Sold out")}</em></button></li>`).join("")}</ol>`; };
/* «الشبكة»: everything small, section by section; a dish opens its shot */
const tile = p => { const pic = p.im[0]; return `<article class="gt${pic ? "" : " np"}${p.av ? "" : " out"}" data-p="${p.id}"><button class="gti" data-a="lqat:${p.id}" aria-label="${_("شوف", "See")} ${esc(pnt(p))}">${pic ? im(pic, "", "", "(min-width:1000px) 220px, 46vw") : `<span class="shn" aria-hidden="true">${esc(first(p))}</span>`}${p.av ? "" : `<i>${_("خلص", "Sold out")}</i>`}</button><h3><a ${lnk(p)}>${pn(p)}</a></h3>${window.rate ? window.rate(p) || "" : ""}<div class="gtf">${p.av ? `<p>${pr(p)}</p><div data-ctl="${p.id}" data-sm="1" data-k="${inQ(p)}">${ctl(p, 1)}</div>` : ""}</div></article>`; };
const gridV = G => `<div class="lqg">${G.map(g => { const c = window.cap(g.l, "lq" + g.id); return `<section id="lg-${g.id}"><h2>${E(g.n)}</h2>${g.d && _(g.d) ? `<p class="lqd">${E(g.d)}</p>` : ""}<div class="gts">${c.l.map(tile).join("")}</div>${c.b}</section>`; }).join("")}</div>`;
const cuBan = () => CU() && t.P.some(cuOk) ? `<div class="cub"><p><b>${_("عايز حاجة على مزاجك؟", "Want it your way?")}</b> ${_("اختار من المنيو كله واكتب الزيادات.", "Pick from the whole menu and write the extras.")}</p><button class="gho" data-a="cuo">${_("اعمل طلب مخصوص", "Make a custom order")}</button></div>` : "";
const menu = (G, withCover, at) => `<div class="lq${shut() ? " shut" : ""}" data-v="${grid() ? "grid" : "shots"}">${chips(G, at)}${grid() ? gridV(G) : `<div class="lqw"><div class="lqfr">${feed(G, withCover)}</div><aside class="lql" id="lql" aria-label="${_("القسم ده", "This section")}">${side(G, at || (G[0] || {}).id)}</aside></div>`}</div>`;
const SKIP = ["slider", "cats", "new", "best", "sale", "pick", "budget"];

/* ---- moving through the shots ---- */
const F = () => $("lqf");
const shots = () => { const f = F(); return f ? [...f.querySelectorAll(".sh")] : []; };
const curI = () => { const f = F(); if (!f) return 0; const h = f.clientHeight || 1; return Math.round(f.scrollTop / h); };
const goI = (i, smooth) => { const f = F(), L = shots(); if (!f || !L.length) return; i = Math.max(0, Math.min(L.length - 1, i)); fit(); f.scrollTo({ top: L[i].offsetTop, behavior: smooth && !still() ? "smooth" : "auto" }); };
const goP = (id, smooth) => { const L = shots(), i = L.findIndex(e => e.dataset.p === String(id)); if (i >= 0) goI(i, smooth); };
const goG = (gid, smooth) => { const L = shots(), i = L.findIndex(e => e.dataset.g === String(gid)); if (i >= 0) goI(i, smooth); };
/* the frame fills what is under the sticky header and chips; a jump first brings the whole frame into view */
const fit = () => { const f = F(), sc = $("sc"), c = document.querySelector("#st .lqc"); if (!f || !sc || !c) return; const d = f.getBoundingClientRect().top - c.getBoundingClientRect().bottom; if (Math.abs(d) > 2 && !wide()) sc.scrollTo({ top: sc.scrollTop + d, behavior: "auto" }); };
const wide = () => { const e = $("lql"); return !!e && e.getClientRects().length > 0 && getComputedStyle(e).display !== "none"; };
/* the shot on screen: the chips, the line beside the frame, the thin rail, and the pictures of the next shots */
let IO = null, LZ = null, onAt = null;
const mark = el => {
  if (!el) return; const L = shots(), i = L.indexOf(el), p = el.dataset.p || null, g = el.dataset.g || ""; S.ui.at = p; onAt = el;
  const r = document.querySelector("#st .lqp i"); if (r) r.style.setProperty("--k", L.length > 1 ? (i / (L.length - 1)).toFixed(4) : "1");
  if (g) all(".lqs [data-r]").forEach(b => { const on = b.dataset.r === g; if ((b.getAttribute("aria-current") === "true") !== on) { b.setAttribute("aria-current", on); if (on) { const w = b.parentNode, a = b.getBoundingClientRect(), q = w.getBoundingClientRect(); w.scrollBy({ left: a.left - q.left - (q.width - a.width) / 2, behavior: still() ? "auto" : "smooth" }); } } });
  const sd = $("lql"); if (sd && wide()) { if (g && sd.dataset.g !== g) { sd.dataset.g = g; sd.innerHTML = side(groups(), g, p); } else sd.querySelectorAll("[aria-current]").forEach(b => b.setAttribute("aria-current", b.dataset.a === "lqto:" + p)); const on = sd.querySelector('[aria-current="true"]'); if (on) { const a = on.getBoundingClientRect(), q = sd.getBoundingClientRect(); if (a.top < q.top || a.bottom > q.bottom) sd.scrollBy({ top: a.top - q.top - q.height / 3, behavior: still() ? "auto" : "smooth" }); } }
  for (let k = Math.max(0, i - 1); k <= i + 2 && k < L.length; k++) load(L[k]);
};
const load = el => { const m = el && el.querySelector("img[data-ls]"); if (!m) return; m.srcset = m.dataset.lss; m.src = m.dataset.ls; m.removeAttribute("data-ls"); m.removeAttribute("data-lss"); };
const watch = () => {
  if (IO) IO.disconnect(); if (LZ) LZ.disconnect(); const f = F(); if (!f) return;
  if (!("IntersectionObserver" in window)) { shots().forEach(load); return; }
  IO = new IntersectionObserver(es => { es.forEach(e => { if (e.isIntersecting && e.intersectionRatio >= .55) mark(e.target); }); }, { root: f, threshold: [.55] });
  LZ = new IntersectionObserver(es => { es.forEach(e => { if (e.isIntersecting) { load(e.target); LZ.unobserve(e.target); } }); }, { root: f, rootMargin: "0px 0px 100% 0px" });
  shots().forEach(e => { IO.observe(e); LZ.observe(e); });
};
/* the frame's height: the screen under the header and the chips (on a wide screen a tall frame, not a stretched phone) */
const size = () => {
  const st = $("st"), sc = $("sc"), hd = document.querySelector("#st .hd"), c = document.querySelector("#st .lqc"), pv = document.querySelector("#st .pvb"); if (!st || !sc) return;
  const ph = pv ? pv.offsetHeight : 0, hh = (hd ? hd.offsetHeight : 0) + ph; st.style.setProperty("--pv", ph + "px"); st.style.setProperty("--hh", hh + "px"); if (!c) return;
  /* at the top of the page the frame starts under the announcement too: it fits the first screen; once that bar scrolls away a strip of the page shows under it */
  const f = F(), top = f ? f.getBoundingClientRect().top - sc.getBoundingClientRect().top + sc.scrollTop : hh + c.offsetHeight;
  st.style.setProperty("--lqh", Math.max(420, sc.clientHeight - Math.max(top, hh + c.offsetHeight)) + "px");
};
if (!window.LAQTAK) {
  window.LAQTAK = 1;
  /* the arrows, Page Up/Down and Home/End move one shot while the focus is in the frame */
  document.addEventListener("keydown", e => {
    const f = F(); if (!f || !e.target || !e.target.closest || !e.target.closest("#lqf") || e.altKey || e.ctrlKey || e.metaKey || /INPUT|TEXTAREA|SELECT/.test(e.target.tagName)) return;
    const k = e.key, i = curI(), n = { ArrowDown: 1, PageDown: 1, ArrowUp: -1, PageUp: -1 }[k]; if (n) { e.preventDefault(); goI(i + n, 1); } else if (k === "Home" || k === "End") { e.preventDefault(); goI(k === "Home" ? 0 : 1e4, 1); }
  });
  window.addEventListener("resize", () => { if (T.laqta && $("lqf")) { size(); if (onAt) { const f = F(); f.scrollTo({ top: onAt.offsetTop }); } } });
}

/* ---- one dish: its sheet and its page share the same panel ---- */
const NOTE = () => _("ملاحظة: ", "Note: ");
const askT = p => { const v = S.ask[p.id] || {}; return p.ask.map((a, i) => v[i] ? _(a.n) + ": " + (a.k === "pic" ? SH.img + v[i] : String(v[i]).trim()) : "").filter(Boolean).join(" · "); };
const askGap = p => p.ask.findIndex((a, i) => a.req && !String((S.ask[p.id] || {})[i] || "").trim());
const optT = p => { if (!isD(p)) return ""; const L = []; if (p.x.temp === "hc") L.push(_(TEMP[S.ui.tp === "c" ? "c" : "h"])); if (sugOn(p)) L.push(_("السكر: ", "Sugar: ") + _(SUG[S.ui.sg == null ? 2 : S.ui.sg])); return L.join(" · "); };
const reset = p => { if (S.ui.sid === p.id) return; S.ui.sid = p.id; S.ui.sq = p.mn || 1; S.ui.sn = ""; S.ui.tp = "h"; S.ui.sg = 2; S.ui.ml = {}; const s = sel(p); p.o.forEach((o, i) => { if (!s[i]) { const v = o.v.find(x => canVal(p, i, x[0])); if (v) s[i] = v[0]; } }); };
const sizes = p => p.o.map((o, gi) => { const s = sel(p), one = p.o.length === 1; return `<div class="og sz" id="og${gi}"><b class="sgh">${E(o.n)}</b><div class="szl${o.v.length <= 4 ? " fw" : ""}">${o.v.map((v, vi) => { const can = canVal(p, gi, v[0]), x = one && p.vs.find(y => y.vals[0] === v[0]); return `<button data-a="os:${p.id}:${gi}:${vi}" aria-pressed="${s[gi] === v[0]}" class="${can ? "" : "no"}"${can ? "" : ` aria-label="${E(v)} ${_("خلص", "sold out")}"`}><span>${E(v)}</span>${!can ? `<small>${_("خلص", "Sold out")}</small>` : x && p.hi > p.lo ? `<small>${m(x.pr)}</small>` : ""}</button>`; }).join("")}</div><p class="err" id="oe${gi}" role="alert"></p></div>`; }).join("");
const picks = p => {
  if (!isD(p)) return ""; let h = "";
  if (p.x.temp === "hc") h += `<div class="og"><b class="sgh">${_("سخن ولا ساقع؟", "Hot or iced?")}</b><div class="tps">${["h", "c"].map(k => `<button data-a="tp:${k}" aria-pressed="${(S.ui.tp || "h") === k}">${k === "c" ? SNOW() : STEAM()}<span>${_(TEMP[k])}</span></button>`).join("")}</div></div>`;
  if (sugOn(p)) { const g = S.ui.sg == null ? 2 : S.ui.sg; h += `<div class="og"><b class="sgh">${_("السكر", "Sugar")}</b><div class="sgs">${SUG.map((x, i) => `<button data-a="sg:${i}" aria-pressed="${g === i}"><span class="cbs" aria-hidden="true">${i ? CUBE().repeat(i) : `<i class="no0">${CUBE()}</i>`}</span><span>${E(x)}</span></button>`).join("")}</div></div>`; }
  return h;
};
/* «حاجة معاه؟»: what the owner linked to this dish («منتجات بتكمّله»), each at its own price */
const mealL = p => (p.gw || []).map(P).filter(x => x && x.av && x !== p && !x.ask.length && x.vs.some(v => v.can)).slice(0, 4);
const mealV = x => x.vs.filter(v => v.can).sort((a, b) => a.pr - b.pr)[0];
const vName = (p, v) => v.vals.map((x, gi) => typeof window.valN === "function" ? window.valN(p, gi, x) : x).join(" · ");
const mealS = p => mealL(p).reduce((a, x) => a + (S.ui.ml[x.id] ? mealV(x).pr : 0), 0);
const meal = p => { const l = mealL(p); return l.length ? `<div class="og"><b class="sgh">${_("حاجة معاه؟", "Something with it?")}</b><div class="mls">${l.map(x => { const v = mealV(x), on = !!S.ui.ml[x.id]; return `<button data-a="ml:${x.id}" aria-pressed="${on}"><span class="mli${x.im[0] ? "" : " np"}">${x.im[0] ? im(x.im[0], "", "", "56px") : esc(first(x))}</span><span class="mln"><b>${pn(x)}</b>${v.vals.length ? `<small>${esc(vName(x, v))}</small>` : ""}</span><em>${m(v.pr)}</em><i>${ico(on ? "check" : "plus")}</i></button>`; }).join("")}</div></div>` : ""; };
const panel = (p, h) => {
  const s = sel(p), v = varOf(p, s), q = S.ui.sq || p.mn || 1, ex = tx2(p.x.sh), sh = shut();
  return `${h ? `<${h} class="pnm">${pn(p)}</${h}>` : ""}${ex ? `<p class="ds">${esc(ex)}</p>` : ""}${tags(p, 1)}${deal(p) && incL(p).length ? `<div class="og"><b class="sgh">${_("العرض فيه", "The offer has")}</b>${incUl(p)}</div>` : ""}<div class="ppr"><p class="pp">${p.av ? pr(p, s) : gone()}</p><button class="fvb" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Favourite")}">${ico("heart")}</button></div>${stockLine(p, v)}${p.av ? `${sizes(p)}${picks(p)}${window.askUI(p)}${meal(p)}${O("note", true) !== false ? `<label class="fl nt">${_("ملاحظة للمطبخ (اختياري)", "A note for the kitchen (optional)")}<input data-i="sn" id="snI" maxlength="120" placeholder="${_("زي: من غير سكر، الصوص على جنب", "e.g. no sugar, sauce on the side")}" value="${esc(S.ui.sn || "")}"></label>` : ""}${sh ? `<p class="lfn">${ico("clock")} <span>${shutT()}</span></p>` : ""}<div class="sab"><span class="stp"><button data-a="sq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${q}</b><button data-a="sq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><button class="cta sadd" data-a="sadd:${p.id}"${sh ? " disabled" : ""}>${_("ضيف للطلب", "Add to the order")} <b>${m(((v ? v.pr : p.lo) + mealS(p)) * q)}</b></button></div>` : ""}`;
};
const withL = (p, n) => { const own = (p.gw || []).map(P).filter(x => x && x.av && x !== p), dr = O("pair", true) === false ? [] : [...window.best(60), ...t.P].filter(x => x.av && x !== p && isD(x) !== isD(p)), same = inCat(p.c).filter(x => x.av && x !== p); return [...new Set([...own, ...dr.slice(0, 3), ...same])].slice(0, n); };
const open = id => { const p = P(id); if (!p) return; need(p); reset(p); sheet(() => `<div class="dsh">${p.im[0] ? `<div class="dshi">${im(imOf(p, sel(p)), pnt(p), "", "(min-width:700px) 560px, 100vw")}</div>` : ""}<div class="in">${panel(p, null)}<a class="lk" href="${url("p", p.id)}" data-a="dpage:${p.id}">${_("صفحة الصنف", "The dish's page")}</a></div></div>`, "bottom", () => pn(p), "lqo"); };
const addTo = (el, p) => { const c = el && el.closest("[data-p]"); fly(c && c.querySelector("img"), document.querySelector("#st .lqb:not([hidden])") ? ".lqb .lqbn" : ".hd .bagb", src(p.im[0]), 1); };

/* ---- «طلب مخصوص» (as «قعدة» and «ع الماشي»): the whole menu with how many of each, the extras in the customer's own words, the
   sum of what was picked; the extras cost more, so it says the place tells the final amount ---- */
const CU = () => O("custom", true) !== false;
const CUL = () => _("طلب مخصوص", "Custom order"), XL = () => _("الزيادات: ", "Extras: ");
const hasX = l => /(^| · )(الزيادات|Extras): /.test(l.x || "");
const cuOk = p => p.av && p.vs.some(v => v.can);
const cuGroups = () => groups().map(g => ({ id: g.id, n: g.n, l: g.l.filter(cuOk) })).filter(g => g.l.length);
const cuV = p => { const c = S.ui.cu[p.id], ok = p.vs.filter(v => v.can); return (c && c.v != null && ok.find(v => String(v.id) === String(c.v))) || ok[0]; };
const cuRow = p => { const c = S.ui.cu[p.id] || { q: 0 }, v = cuV(p), ok = p.vs.filter(x => x.can); return `<div class="crt"><b>${pn(p)}</b>${ok.length > 1 ? `<select data-c="cv:${p.id}" aria-label="${_("اختار", "Choose")}: ${esc(pnt(p))}">${ok.map(x => `<option value="${x.id}"${v && x.id === v.id ? " selected" : ""}>${esc(vName(p, x))} · ${esc(mt(x.pr))}</option>`).join("")}</select>` : `<small>${m(v ? v.pr : p.pr)}${deal(p) && incL(p).length ? " · " + esc(incL(p).join(_("، ", ", "))) : ""}</small>`}</div><span class="stp"><button data-a="cu:${p.id}:-1" aria-label="${_("قلّل", "Less")}: ${esc(pnt(p))}"${c.q ? "" : " disabled"}>${ico("minus")}</button><b aria-live="polite">${c.q}</b><button data-a="cu:${p.id}:1" aria-label="${_("زوّد", "More")}: ${esc(pnt(p))}">${ico("plus")}</button></span>`; };
const cuSum = () => { let s = 0, n = 0; Object.keys(S.ui.cu).forEach(id => { const p = P(id), c = S.ui.cu[id], v = p && c.q > 0 && cuV(p); if (v) { s += v.pr * c.q; n += c.q; } }); return { s, n }; };
const cuTot = () => { const { s, n } = cuSum(), x = (S.ui.cx || "").trim(), sh = shut(); return `<div class="tot"><span>${_("المجموع", "Total")}${n ? ` <small>(${_(`${num(n)} صنف`, `${num(n)} items`)})</small>` : ""}</span><b>${m(s)}${x ? ` <small class="cxp">+ ${_("الزيادات", "the extras")}</small>` : ""}</b></div>${x ? `<p class="cuw">${ico("pen")}<span>${_("هيبقى فيه زيادة في السعر على الزيادات اللي كتبتها. المكان هيقولك المبلغ النهائي قبل ما يجهّز طلبك.", "The extras you wrote will add to the price. The place tells you the final amount before making your order.")}</span></p>` : ""}<button class="cta w" data-a="cuadd"${n && !sh ? "" : " disabled"}>${sh ? shutT() : n ? `${_("ضيف الطلب المخصوص", "Add the custom order")} · ${m(s)}${x ? " +" : ""}` : _("اختار صنف واحد على الأقل", "Choose at least one item")}</button>`; };
const cuSheet = () => `<div class="in cu">${shutNote()}<p class="mutp">${_("اختار اللي نفسك فيه من المنيو كله بالعدد، واكتب تحت أي زيادات أو طريقة تجهيز. المجموع بيتحسب لوحده.", "Pick anything from the whole menu with how many, and write any extras or how you want it below. The total adds up by itself.")}</p>${cuGroups().map(g => `<section class="cug"><h3>${E(g.n)}</h3>${g.l.map(p => `<div class="cr${(S.ui.cu[p.id] || {}).q ? " on" : ""}" id="cr${p.id}">${cuRow(p)}</div>`).join("")}</section>`).join("")}<label class="fl cux">${_("الزيادات والطلبات الخاصة (اختياري)", "Extras and special requests (optional)")}<textarea data-i="cx" id="cuX" maxlength="300" rows="3" placeholder="${_("زي: صوص شوكولاتة زيادة، القهوة من غير سكر", "e.g. extra chocolate sauce, the coffee with no sugar")}">${esc(S.ui.cx || "")}</textarea></label><div class="cut" id="cuT">${cuTot()}</div></div>`;
const cuOpen = () => { if (!CU()) return; sheet(cuSheet, "bottom", () => CUL(), "lqo lcu"); };
const upCu = id => { const e = $("cr" + id), p = P(id), a = document.activeElement && document.activeElement.closest && document.activeElement.closest("#cr" + id) ? document.activeElement.dataset.a : null; if (e && p) { e.innerHTML = cuRow(p); e.classList.toggle("on", !!(S.ui.cu[id] || {}).q); if (a) { const b = e.querySelector(`[data-a="${a}"]`); if (b && !b.disabled) b.focus(); } } const tt = $("cuT"); if (tt) tt.innerHTML = cuTot(); };

/* ---- the bag: each dish with its own picture, the note for the kitchen, what goes with it, and the server's totals ---- */
const noteOf = l => (l.x || "").split(" · ").find(x => x.startsWith(NOTE())) || "";
const noteUI = l => { if (O("note", true) === false) return "<i></i>"; const n = noteOf(l).slice(NOTE().length); return S.ui.fe === l.k ? `<form class="ne" data-s="ne:${l.i}"><input id="neI" maxlength="120" value="${esc(n)}" placeholder="${_("زي: من غير سكر", "e.g. no sugar")}" aria-label="${_("ملاحظة للمطبخ", "A note for the kitchen")}"><button class="gho sm">${_("حفظ", "Save")}</button></form>` : `<button class="ne0${n ? " has" : ""}" data-a="ne:${l.i}">${ico("pen")}<span>${n ? esc(n) : _("ملاحظة للمطبخ", "Note for the kitchen")}</span></button>`; };
const setNote = (i, txt) => { txt = String(txt || "").trim().slice(0, 120); const L = C().map(l => { if (l.i !== +i) return l; const rest = (l.x || "").split(" · ").filter(x => x && !x.startsWith(NOTE())); return { ...l, x: [...rest, ...(txt ? [NOTE() + txt] : [])].join(" · ") }; }), out = []; L.forEach(l => { const k = l.v + "|" + l.x + "|" + (l.g || ""), e = out.find(z => z.k === k); if (e) e.q += l.q; else out.push({ k, v: l.v, q: l.q, x: l.x || "", g: l.g || "" }); }); S.ui.fe = null; setCart(out.map(l => ({ v: l.v, q: l.q, x: l.x, g: l.g }))); };
const bline = l => { const p = P(l.id), o = (l.o || []).map(x => _(x)).filter(Boolean), rest = (l.x || "").split(" · ").filter(x => x && !x.startsWith(NOTE())), last = l.q <= p.mn; return `<li class="${l.err ? "bad" : ""}"><span class="bli${p.im[0] ? "" : " np"}">${p.im[0] ? im(p.im[0], "", "", "64px") : esc(first(p))}</span><div class="blb"><div class="blr"><b>${pn(p)}</b><span>${l.old > l.pr ? `<s>${m(l.old * l.q)}</s> ` : ""}${m(l.pr * l.q)}</span></div>${[...o, ...rest].map(x => `<p class="tx">${esc(x)}</p>`).join("")}${l.err ? `<p class="err">${errT(l.err)}</p>` : ""}<div class="blq">${noteUI(l)}<span class="stp"><button data-a="q:${l.i}:-${last ? l.q : 1}" aria-label="${last ? _("شيل", "Remove") : _("قلّل", "Less")} ${esc(pnt(p))}">${ico(last ? "trash" : "minus")}</button><b>${l.q}</b><button data-a="q:${l.i}:1" aria-label="${_("زوّد", "More")} ${esc(pnt(p))}">${ico("plus")}</button></span></div></div></li>`; };
/* what would go with it: the engine's suggestions («منتجات بتكمّله», the owner's upsell offers), else a drink with food only */
const addons = () => { const l = (window.upsell(3) || []).map(x => ({ p: x.p, a: x.v ? "upadd:" + x.v : "open:" + x.p.id, pr: x.pr, old: x.old })); if (!l.length && O("pair", true) !== false) { const L = C().map(l => P(l.id)).filter(Boolean); if (L.length && !L.some(p => isD(p) || deal(p))) [...new Set([...window.best(60), ...t.P])].filter(p => p.av && isD(p)).slice(0, 2).forEach(p => l.push({ p, a: "pq:" + p.id, pr: p.lo || p.pr, old: 0 })); } return l.length ? `<div class="bla"><b>${_("حاجة معاه؟", "Something with it?")}</b>${l.slice(0, 3).map(x => `<button data-a="${x.a}" aria-label="${_("ضيف", "Add")} ${esc(pnt(x.p))}"><span class="bli${x.p.im[0] ? "" : " np"}">${x.p.im[0] ? im(x.p.im[0], "", "", "48px") : esc(first(x.p))}</span><span>${pn(x.p)}</span><em>${x.old > x.pr ? `<s>${m(x.old)}</s> ` : ""}${m(x.pr)}</em>${ico("plus")}</button>`).join("")}</div>` : ""; };
const bag = () => {
  const L = C(), b = bill(), mn = b.stop === "min" ? b.min : 0, sh = shut();
  if (!L.length) return `<div class="in lqt ble"><p><b>${_("لسه ماختارتش حاجة", "Nothing picked yet")}</b></p><p class="mutp">${_("قلّب في الأصناف ودوس «ضيف» على اللي عاجبك.", "Swipe through the dishes and press «Add» on what you like.")}</p><button class="cta" data-a="close">${_("رجوع للمنيو", "Back to the menu")}</button></div>`;
  return `<div class="in lqt">${shutNote()}<ul class="bl">${L.map(bline).join("")}</ul>${C().some(hasX) ? `<p class="lfn lt">${ico("pen")} <span>${_("طلبك المخصوص فيه زيادات: سعرها بيتضاف لما المكان يأكد معاك.", "Your custom order has extras: their price is added once the place confirms it with you.")}</span></p>` : ""}${addons()}<div class="blf">${window.freeBar()}${totals()}${mn ? `<p class="err">${_(`أقل طلب ${mt(mn)}، ضيف ${mt(Math.max(0, mn - b.s))} كمان`, `The minimum order is ${mt(mn)}: add ${mt(Math.max(0, mn - b.s))} more`)}</p>` : ""}<button class="cta w" data-a="bagco"${mn || sh ? " disabled" : ""}>${sh ? shutT() : _("كمّل الطلب", "Checkout")}</button>${window.waCart()}</div></div>`;
};
/* the floating counter over the shots: how many, and the sum */
let lastN = null;
const pillB = () => { const n = cn(), up = lastN != null && n > lastN; lastN = n; return `<div class="lqb${SH.chat && SH.chat.on ? " ch" : ""}${up ? " up" : ""}" data-bagbar ${n ? "" : "hidden"}><button data-a="cart" aria-label="${_("طلبك", "Your order")}: ${n}"><span class="lqbn">${n}</span><span>${_("طلبك", "Your order")}</span><em>${m(sub())}</em></button></div>`; };

let tm = 0, lastK = "", lastV = "";
/* after a render: the shot asked for, or the one that was on screen when the same page is drawn again (a heart, the language) */
const view = () => {
  const L = shots(), want = S.ui.go, key = S.view + ":" + (S.arg || ""), same = key === lastV; S.ui.go = null; lastV = key; watch();
  if (want && want.p) goP(want.p); else if (want && want.g) goG(want.g); else if (same && S.ui.at) goP(S.ui.at); else { const f = F(); if (f) f.scrollTop = 0; }
  if (L.length) mark(L[curI()] || L[0]);
};
Object.assign(t, {
  init() { Object.assign(S.ui, { sq: 1, sn: "", sid: null, fe: null, lj: null, at: null, go: null, tp: "h", sg: 2, ml: {}, cu: {}, cx: "", view: (() => { try { const v = localStorage.getItem("laqta-v"); if (v === "grid" || v === "shots") return v; } catch (e) { } return O("grid", false) === true ? "grid" : "shots"; })() }); },
  hd: () => `<header class="hd"><div class="hdr">${S.view === "home" ? hb.menu() : hb.back()}${brand("wm")}<span class="sp"></span>${hb.search()}${hb.lang()}${hb.theme()}${hb.bag("bag")}</div></header>`,
  home: () => { count(); const G = groups(); return `${shutNote()}${menu(G, true)}${cuBan()}${secs(SKIP)}` + revSec(); },
  /* a section or the offers: the same shots, opened at that section */
  list: a => { count(); const G = groups(), at = G.some(g => g.id === a) ? a : null; return `${shutNote()}${menu(G, !at, at)}${cuBan()}`; },
  pdp: p => { count(); reset(p); const s = sel(p), f = imOf(p, s), ims = [f, ...p.im.filter(x => !f || x.p !== f.p)].filter(Boolean), more = withL(p, 8); return `${crumbs(p)}<div class="pd${ims.length ? "" : " np"}"><div class="pdi">${ims.length ? `<button class="pz" data-a="zoom:${p.id}:0" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(ims[0], pnt(p), "", "(min-width:820px) 46vw, 100vw")}</button>${ims.length > 1 ? `<div class="pth">${ims.slice(1, 5).map((x, i) => `<button data-a="zoom:${p.id}:${i + 1}" aria-label="${_("صورة", "Picture")} ${i + 2}">${im(x, "")}</button>`).join("")}</div>` : ""}` : `<div class="pz np"><span class="shn" aria-hidden="true">${esc(first(p))}</span></div>`}<button class="gho w pzs" data-a="lqat:${p.id}">${SHOTS()} ${_("شوفه في المنيو", "See it on the menu")}</button></div><div class="pdb">${panel(p, "h1")}${waBuy(p)}${descr(p)}${specs(p)}<div class="shr2">${share(p)}</div></div></div>${revBox(p)}${more.length ? `<section class="lqm"><h2>${_("بيتطلب معاه", "Goes well with")}</h2><div class="gts">${more.map(tile).join("")}</div></section>` : ""}`; },
  co: () => shut() ? `<div class="okp lfc"><p class="oe">${ico("clock")}</p><h1>${shutT()}</h1><p class="mutp">${_("طلبك محفوظ زي ما هو. كمّله أول ما نفتح.", "Your order is kept as it is. Finish it once we open.")}</p><button class="cta" data-a="go:home">${_("رجوع للمنيو", "Back to the menu")}</button></div>` : (late() ? `<div class="wrapk">${shutNote()}</div>` : "") + window.checkout(),
  ft0: v => (v === "co" || v === "ok" || v === "cart" ? "" : pillB()) + `<p class="mnl"><a href="${menuUrl()}">${MENU()} ${_("المنيو كله بالأسعار", "The whole menu with prices")}</a></p>` + foot(),
  cartS: () => bag(), cartTitle: ["طلبك", "Your order"],
  bagbar: () => { setTimeout(paint); return pillB(); },
  after: v => {
    size();
    if (v === "home" || v === "list") {
      if (v === "list" && S.arg && S.ui.lj !== S.arg && !S.ui.go) { S.ui.lj = S.arg; S.ui.go = { g: S.arg }; }
      if (grid()) { const g = S.ui.go && S.ui.go.g; S.ui.go = null; if (g) { const e = $("lg-" + g); if (e) { const sc = $("sc"), c = document.querySelector("#st .lqc"); sc.scrollTo({ top: sc.scrollTop + e.getBoundingClientRect().top - (c ? c.getBoundingClientRect().bottom : 0) - 8 }); } } }
      else view();
    } else { if (IO) IO.disconnect(); if (LZ) LZ.disconnect(); onAt = null; lastV = ""; }
    if (v !== "list") S.ui.lj = null;
    if (!tm) { lastK = stKey(); tm = setInterval(() => { const k = stKey(); if (k !== lastK) { lastK = k; if (!sheetOpen()) R(true); } }, 60000); }
  },
  got: p => { if (S.ui.sid === p.id && sheetOpen() && document.querySelector("#ovl .dsh")) RS(); },
  sub: { ne: (f, i) => { const v = (f.querySelector("input") || {}).value; if (document.activeElement) document.activeElement.blur(); setNote(i, v); } },
  inp: { sn: v => { S.ui.sn = v; }, cx: v => { S.ui.cx = String(v || "").slice(0, 300); const e = $("cuT"); if (e) e.innerHTML = cuTot(); } },
  chg: { cv: (v, id) => { const p = P(id); if (!p) return; (S.ui.cu[id] || (S.ui.cu[id] = { q: 0 })).v = v; upCu(id); } },
  act: {
    /* «ضيف» on a shot: straight in when there's nothing to choose, else the small sheet with its sizes and choices */
    sp: (id, el) => { const p = P(id); if (!p || !p.av) return; if (shut()) return toast(shutT()); if (!simple(p)) return open(id); const v = varOf(p, sel(p)) || p.vs[0]; if (!v) return open(id); const l = C().find(x => x.v === v.id && !x.x); if (l) A.q(l.i, 1); else { if (!addV(v.id, p.mn)) return; addTo(el, p); } },
    sm: id => { const p = P(id), l = [...C()].reverse().find(x => x.id === String(id)); if (l) A.q(l.i, l.q <= p.mn ? -l.q : -1); },
    pq: id => { const p = P(id); if (!p || !p.av) return; if (shut()) return toast(shutT()); if (!simple(p)) { closeS(true); return open(id); } const v = varOf(p, sel(p)) || p.vs[0]; if (v) addV(v.id, p.mn); },
    ml: id => { S.ui.ml[id] = !S.ui.ml[id]; re(); },
    open: id => { closeS(true); open(id); },
    /* the chips, the toggle, the list beside the frame, a tile of the grid */
    lqg: id => { if (S.view !== "home" && S.view !== "list") return A.go("list", id); if (grid()) { const e = $("lg-" + id), sc = $("sc"), c = document.querySelector("#st .lqc"); if (e) sc.scrollTo({ top: sc.scrollTop + e.getBoundingClientRect().top - (c ? c.getBoundingClientRect().bottom : 0) - 8, behavior: still() ? "auto" : "smooth" }); return; } goG(id, 1); },
    lqv: () => { S.ui.view = grid() ? "shots" : "grid"; try { localStorage.setItem("laqta-v", S.ui.view); } catch (e) { } if (S.ui.view === "shots" && S.ui.at) S.ui.go = { p: S.ui.at }; R(true); const b = document.querySelector("#st .lqv"); if (b) b.focus({ preventScroll: true }); },
    lqto: id => { goP(id, 1); },
    lqn: d => { goI(curI() + (+d || 1), 1); },
    lqat: id => { S.ui.view = "shots"; try { localStorage.setItem("laqta-v", "shots"); } catch (e) { } S.ui.go = { p: String(id) }; if (S.view === "home" || S.view === "list") R(true); else A.go("home"); setTimeout(() => { const f = F(); if (f) f.focus({ preventScroll: true }); }, 0); },
    cuo: () => { if (shut()) toast(shutT()); closeS(true); cuOpen(); },
    cu: (id, d) => { const p = P(id); if (!p || !cuOk(p)) return; const c = S.ui.cu[id] || (S.ui.cu[id] = { q: 0 }); let n = c.q + (+d || 0); if (+d > 0 && n < (p.mn || 1)) n = p.mn || 1; if (+d < 0 && n < (p.mn || 1)) n = 0; if (p.mx && n > p.mx) n = p.mx; c.q = Math.max(0, Math.min(50, n)); upCu(id); },
    cuadd: () => {
      if (shut()) return toast(shutT()); const L = Object.keys(S.ui.cu).map(id => ({ p: P(id), c: S.ui.cu[id] })).filter(o => o.p && o.c.q > 0 && cuOk(o.p) && cuV(o.p)); if (!L.length) return;
      const x = (S.ui.cx || "").trim().slice(0, 300); let ok = 0; L.forEach(o => { if (addV(cuV(o.p).id, o.c.q, [CUL(), !ok && x ? XL() + x : ""].filter(Boolean).join(" · "))) ok++; }); if (!ok) return;
      S.ui.cu = {}; S.ui.cx = ""; closeS(); toast(_("طلبك المخصوص اتضاف", "Your custom order is in"), _("شوف طلبك", "See your order"), "cart");
    },
    tp: k => { S.ui.tp = k === "c" ? "c" : "h"; re(); },
    sg: i => { S.ui.sg = Math.max(0, Math.min(3, +i || 0)); re(); },
    sq: d => { const p = P(S.ui.sid); if (!p) return; const v = varOf(p, sel(p)); let n = Math.max(p.mn || 1, (S.ui.sq || 1) + +d); if (v && v.st != null && p.om !== "order" && n > v.st) { n = Math.max(1, v.st); toast(_(`المتاح ${v.st} بس`, `Only ${v.st} left`)); } if (p.mx && n > p.mx) n = p.mx; if (n > 50) n = 50; S.ui.sq = n; re(); },
    sadd: (id, el) => {
      const p = P(id); if (shut()) return toast(shutT()); const g = askGap(p);
      document.querySelectorAll("[id^=ake]").forEach(e => { e.textContent = ""; });
      if (g >= 0) { const e = document.querySelector(`#ovl #ake${p.id}_${g}`) || $(`ake${p.id}_${g}`); if (e) e.textContent = p.ask[g].k === "pic" ? _("ابعت الصورة الأول", "Add the picture first") : _("اكتب دي الأول", "Fill this in first"); HL(`#ak${p.id}_${g}`); return; }
      const note = (S.ui.sn || "").trim().slice(0, 120), x = [optT(p), askT(p), note ? NOTE() + note : ""].filter(Boolean).join(" · "), w = el.closest(".dsh"), q = S.ui.sq || p.mn || 1, L = mealL(p).filter(y => S.ui.ml[y.id]);
      const k = buy(p, { q, x, quiet: 1, from: w ? null : document.querySelector("#st .pdi img") }); if (!k) return;
      L.forEach(y => addV(mealV(y).id, Math.max(q, y.mn || 1)));
      S.ask[p.id] = {}; S.ui.sid = null; if (w) closeS(); else { reset(p); R(true); }
      toast(_("اتضاف لطلبك", "Added to your order"), _("شوف طلبك", "See your order"), "cart");
    },
    ne: i => { const l = C().find(x => x.i === +i); S.ui.fe = l ? l.k : null; RS(); const e = $("neI"); if (e) e.focus(); },
    fav: id => { A.fav(id); if (sheetOpen()) RS(); else all(`.fvb[data-a="fav:${id}"]`).forEach(b => b.setAttribute("aria-pressed", !!S.fav[id])); },
    dpage: id => { closeS(true); A.go("p", id); },
    quick: id => open(id), add: (id, el) => t.act.sp(id, el),
    go: (v, a) => { if (typeof a === "object") a = null; A.go(v, a); }
  }
});
/* a bottom sheet on a phone, beside the page on a wide screen */
Object.defineProperty(t, "cartSide", { get: () => { const st = $("st"); return st && st.clientWidth >= 760 ? "end" : "bottom"; } });
})();
