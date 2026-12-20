/* ع الماشي: fast food from a hand-painted street cart. The menu is the cart: every section is a painted band (yolk, enamel, turquoise)
   and the tab that leads to it wears the same paint. The order is the kitchen's ticket («البون»): what you add is written on it the way
   the kitchen reads it (2× the dish, its size, the extras, the note), with the server's total under it. On a wide screen it hangs on
   its rail beside the menu; on a phone it's a torn strip at the bottom that pulls up. It is the store's own cart underneath.
   One tap adds: a dish with one choice of 2 to 4 shows its sizes as buttons on the card. «كمّلها وجبة» offers what the owner linked to
   the dish («منتجات بتكمّله»). Open or closed by the owner's hours (Cairo time) and the dish fields (sh, deal, inc, hot, veg, ppl, kcal,
   kind, temp, sug) are the ones of «سُفرة» and «قعدة», so a restaurant moving between them keeps what it typed. */
(() => {
const t = T.mashy = {
  id: "mashy",
  f: "family=Rakkas&family=Rubik:wght@400;500;600;700;800",
  fd: ["'Rakkas',serif", "'Rakkas',serif"], ft: ["'Rubik',Tahoma,sans-serif", "'Rubik',Arial,sans-serif"],
  tk: {
    light: { bg: "#eef5f4", fg: "#14263a", mut: "#51616f", line: "#d3e0df", line2: "#a9bfc0", card: "#ffffff", ac: "#c93a28", hi: "#ffc933", tile: "#dde9e8", ok: "#1c7048", r: "12px", rl: "18px", rb: "12px" },
    dark: { bg: "#0e1b29", fg: "#eef4f3", mut: "#a3b4be", line: "#24384b", line2: "#3d556b", card: "#17293b", ac: "#e8604c", hi: "#ffc933", tile: "#20354a", ok: "#62cf95", r: "12px", rl: "18px", rb: "12px" }
  },
  sw: ["#c93a28", "#0f7f86", "#14263a", "#8a5200"]
};

const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), all = q => document.querySelectorAll("#st " + q);
const O = (k, d) => { const v = (LK().opts || {})["mashy." + k]; return v === undefined || v === null || v === "" ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const re = () => { if (sheetOpen()) RS(); else R(true); };

/* ---- drawn icons: a fork and knife, hot and iced, a sugar cube, the kitchen's ticket ---- */
const svg = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const FOOD = c => svg('<path d="M7 3v8M5 3v5a2 2 0 0 0 4 0V3M7 11v10"/><path d="M17 21V3c-2 1.4-3 3.8-3 7 0 1.7.9 2.7 3 2.7"/>', c);
const STEAM = c => svg('<path d="M7 20c-1.6-1.7 1.6-3.1 0-4.8s1.6-3.1 0-4.8M12 18c-1.6-1.7 1.6-3.1 0-4.8s1.6-3.1 0-4.8 1.6-3 0-4.6M17 20c-1.6-1.7 1.6-3.1 0-4.8s1.6-3.1 0-4.8"/>', c);
const SNOW = c => svg('<path d="M12 2.5v19M3.8 7.2l16.4 9.6M3.8 16.8l16.4-9.6"/><path d="M9.3 4 12 6.6 14.7 4M9.3 20 12 17.4l2.7 2.6M4.3 11.1l3.6 1-1 3.6M19.7 12.9l-3.6-1 1-3.6"/>', c);
const CUBE = c => svg('<path d="M12 3.5 19.5 7.6v8.8L12 20.5l-7.5-4.1V7.6L12 3.5Z"/><path d="M4.5 7.6 12 11.8l7.5-4.2M12 11.8v8.7"/>', c);
const TKT = c => svg('<path d="M5 3h14v17.5l-2.3-1.6-2.4 1.6-2.3-1.6-2.3 1.6-2.4-1.6L5 20.5V3Z"/><path d="M8.5 8h7M8.5 12h4.5"/>', c);
const UP = c => svg('<path d="m6 14.5 6-6 6 6"/>', c);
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

/* the menu as one page to read or print (ShopMenu.cs), for whoever wants the prices only */
const menuUrl = () => url("home").replace(/\/$/, "") + "/menu";
const chips = () => {
  const s = SH.ship, eta = +O("eta", 0), mn = +(SH.order || {}).min || 0, fee = s.over === 0 ? _("التوصيل مجاني", "Free delivery") : s.mode === "ask" ? _("التوصيل بيتحدد مع التأكيد", "Delivery fee on confirmation") : s.mode === "zones" && s.zones.length ? _("التوصيل من ", "Delivery from ") + mt(Math.min(s.fee, ...s.zones.filter(z => !z.off).map(z => z.f))) : _("التوصيل ", "Delivery ") + mt(s.fee), pl = pill();
  return `<ul class="mfi">${pl ? `<li>${pl}</li>` : ""}${eta ? `<li>${ico("clock")} ${_(`حوالي ${eta} دقيقة`, `About ${eta} min`)}</li>` : ""}<li>${ico("truck")} ${fee}</li>${mn > 0 ? `<li>${ico("cash")} ${_("أقل طلب ", "Minimum ")}${mt(mn)}</li>` : ""}</ul>`;
};
const shutNote = () => shut() ? `<p class="mfn">${ico("clock")} <span>${shutT()}. ${_("اتفرّج على المنيو، والطلب بيفتح أول ما نفتح.", "Look through the menu; ordering opens when we do.")}</span></p>` : late() ? `<p class="mfn lt">${ico("clock")} <span>${_("مقفولين دلوقتي، وطلبك هيتجهز أول ما نفتح ", "We're closed now; your order will be made when we open ")}${whenT(state())}.</span></p>` : "";

const DRX = /مشروب|مشاريب|عصير|عصاير|قهو|كافيه|كوفي|شاي|سموذ|ميلك ?شيك|موهيتو|ليمونا|كوكتيل|فراب|لاتيه|نسكافيه|كابتشين|اسبريسو|إسبريسو|drink|juice|coffee|\btea\b|beverage|smoothie|milkshake|latte|espresso|mocktail|lemonade|frapp/i;
const catN = id => { const k = CATS[id]; return k ? (k.n || []).join(" ") + (k.p && CATS[k.p] ? " " + (CATS[k.p].n || []).join(" ") : "") : ""; };
const isD = p => { const k = p.x.kind; return k === "d" ? true : k === "f" ? false : !!p.x.temp || p.cs.some(c => DRX.test(catN(c))); };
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

/* ---- what's on the ticket: how many of each dish, and of each size ---- */
let Q = {}, QV = {}; const count = () => { Q = {}; QV = {}; C().forEach(l => { Q[l.id] = (Q[l.id] || 0) + l.q; QV[l.v] = (QV[l.v] || 0) + l.q; }); };
const inQ = p => Q[p.id] || 0;
const simple = p => !p.o.length && !p.ask.length && !choose(p);   /* nothing to choose: + puts it straight in */
const ctl = p => { const n = inQ(p); return simple(p) && n ? `<span class="qc"><button data-a="sm:${p.id}" aria-label="${_("قلّل", "Less")} ${esc(pnt(p))}">${ico(n <= p.mn ? "trash" : "minus")}</button><b>${n}</b><button data-a="sp:${p.id}" aria-label="${_("زوّد", "More")} ${esc(pnt(p))}">${ico("plus")}</button></span>` : `<button class="ad" data-a="sp:${p.id}" aria-label="${_("ضيف", "Add")} ${esc(pnt(p))}">${n ? `<b>${n}</b>` : ico("plus")}</button>`; };
/* one choice of 2 to 4 values (a size): its values are the card's buttons, each with its price, one tap each */
const szOf = p => p.o.length === 1 && p.o[0].v.length >= 2 && p.o[0].v.length <= 4;
const szV = (p, v) => p.vs.find(y => y.vals[0] === v[0]);
const szKey = p => p.vs.map(v => QV[v.id] || 0).join(",");
const szB = p => { const g = p.o[0], nm = esc(pnt(p)); return g.v.map((v, vi) => { const can = canVal(p, 0, v[0]), x = szV(p, v), q = x ? QV[x.id] || 0 : 0; return `<button data-a="sz:${p.id}:${vi}"${can ? "" : " disabled"}${q ? ' class="on"' : ""} aria-label="${_("ضيف", "Add")} ${nm}، ${E(v)}${x ? " " + esc(mt(x.pr)) : ""}${can ? "" : " " + _("خلص", "sold out")}${q ? " · " + _(`في البون ${q}`, `${q} on the ticket`) : ""}"><span>${E(v)}</span><b>${can ? (x ? m(x.pr) : "") : _("خلص", "Sold out")}</b>${q ? `<i>${q}</i>` : ""}</button>`; }).join(""); };
const paint = () => {
  count();
  all("[data-ctl]").forEach(e => { const p = P(e.dataset.ctl), n = p && String(inQ(p)); if (p && e.dataset.k !== n) { e.dataset.k = n; e.innerHTML = ctl(p); } });
  all("[data-szs]").forEach(e => { const p = P(e.dataset.szs), k = p && szKey(p); if (p && e.dataset.k !== k) { e.dataset.k = k; e.innerHTML = szB(p); } });
  drawT();
};

/* ---- the menu's sections; an offer the owner put up («حطه في العروض») is shown first with what's in it, not again in its section ---- */
const deal = p => p.x.deal === true || p.x.deal === "true";
const inC = id => inCat(id).filter(p => !deal(p));
const groups = () => {
  const out = [];
  t.cats.forEach(k => { const subs = k.sub.filter(s => inC(s.id).length); if (subs.length) { const set = new Set(), at = out.length; subs.forEach(s => { const l = inC(s.id); l.forEach(p => set.add(p)); out.push({ id: s.id, n: s.n, d: s.d, l }); }); const rest = inC(k.id).filter(p => !set.has(p)); if (rest.length) out.splice(at, 0, { id: k.id, n: k.n, d: k.d, l: rest }); } else { const l = inC(k.id); if (l.length) out.push({ id: k.id, n: k.n, d: k.d, l }); } });
  const seen = new Set(out.flatMap(g => g.l)), rest = t.P.filter(p => !seen.has(p) && !deal(p)); if (rest.length) out.push({ id: "0", n: out.length ? ["أصناف تانية", "More"] : ["المنيو", "Menu"], l: rest });
  return out;
};
const deals = () => t.P.filter(deal).sort((a, b) => (b.av - a.av) || (b.ft - a.ft) || (b.sd - a.sd));
const saleL = () => [...deals(), ...window.sale().filter(p => !deal(p))];
const bestL = () => O("best", true) === false ? [] : window.best(40).filter(p => p.av && (p.sd > 0 || p.ft) && !deal(p)).slice(0, 8);
/* every band in order, each with its paint: yolk, enamel, turquoise, and again */
const PAINT = ["y", "e", "t"];
const bands = () => { const s = saleL(), b = bestL(); return [...(s.length ? [{ id: "sale", n: ["العروض", "Offers"], l: s }] : []), ...(b.length > 1 ? [{ id: "top", n: ["الأكتر طلبًا", "Most ordered"], l: b }] : []), ...groups()].map((g, i) => ({ ...g, c: PAINT[i % 3] })); };
const bar = (B, at) => B.length < 2 ? "" : `<nav class="mbar" aria-label="${_("أقسام المنيو", "Menu sections")}"><div class="tw" data-k="tw">${B.map((g, i) => `<a class="b-${g.c}" href="${CATS[g.id] || g.id === "sale" ? url("list", g.id) : url("home")}" data-a="mt:${g.id}" data-r="${g.id}" aria-current="${at ? g.id === at : i === 0}">${E(g.n)}</a>`).join("")}</div></nav>`;

/* ---- the cards ---- */
const gone = () => `<span class="so">${_("خلص النهارده", "Sold out today")}</span>`;
const sv = p => p.av && p.old > p.pr && !(p.hi > p.lo) ? `<span class="sv">${_("وفّر ", "Save ")}${mt(p.old - p.pr)}</span>` : "";
const incL = p => (Array.isArray(p.x.inc) ? p.x.inc : []).map(r => r && typeof r === "object" ? String((S.lang === "en" && r.ie) || r.i || "").trim() : String(r || "").trim()).filter(Boolean);
const incUl = p => { const l = incL(p); return l.length ? `<ul class="inc" aria-label="${_("العرض فيه", "The offer has")}">${l.map(x => `<li>${esc(x)}</li>`).join("")}</ul>` : ""; };
/* «كمّلها وجبة»: what the owner linked to this dish («منتجات بتكمّله»), each at its own price */
const mealL = p => (p.gw || []).map(P).filter(x => x && x.av && x !== p && !x.ask.length && x.vs.some(v => v.can)).slice(0, 4);
const mealV = x => x.vs.filter(v => v.can).sort((a, b) => a.pr - b.pr)[0];
const buyRow = p => !p.av ? `<div class="mcb">${gone()}</div>` : szOf(p) ? `<div class="szs" data-szs="${p.id}" data-k="${szKey(p)}">${szB(p)}</div>` : `<div class="mcb"><p class="dp">${pr(p)}${sv(p)}</p><div class="dq" data-ctl="${p.id}" data-k="${inQ(p)}">${ctl(p)}</div></div>`;
const card = p => { const ex = tx2(p.x.sh), pic = p.im[0], dl = deal(p), ml = p.av && !dl && mealL(p).length; return `<article class="mc${dl ? " dl" : ""}${pic ? "" : " np"}${p.av ? "" : " out"}" data-p="${p.id}">${pic ? `<a class="mci" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(pic, "", "", dl ? "(min-width:820px) 260px, 40vw" : "(min-width:820px) 150px, 30vw")}</a>` : ""}<div class="mct"><h3><a ${lnk(p)}>${pn(p)}</a></h3>${window.rate ? window.rate(p) || "" : ""}${dl ? incUl(p) || (ex ? `<p class="ds">${esc(ex)}</p>` : "") : ex ? `<p class="ds">${esc(ex)}</p>` : ""}${tags(p)}${ml ? `<button class="ml" data-a="open:${p.id}">${_("كمّلها وجبة", "Make it a meal")}</button>` : ""}</div>${buyRow(p)}</article>`; };
const band = g => { const c = window.cap(g.l, "m" + g.id); return `<section class="bd b-${g.c}${g.id === "top" ? " bst" : ""}" id="ms-${g.id}"><header><h2>${E(g.n)}</h2>${g.d && _(g.d) ? `<p>${E(g.d)}</p>` : ""}</header><div class="mg">${c.l.map(card).join("")}</div>${c.b}</section>`; };   // W.cap: a section of thousands in steps
const cuBan = () => CU() && t.P.some(cuOk) ? `<div class="cub"><p><b>${_("عايز حاجة على مزاجك؟", "Want it your way?")}</b> ${_("اختار من المنيو كله واكتب الزيادات.", "Pick from the whole menu and write the extras.")}</p><button class="gho" data-a="cuo">${_("اعمل طلب مخصوص", "Make a custom order")}</button></div>` : "";
const menu = B => `<div class="mnu${shut() ? " shut" : ""}" id="menu">${B.map(band).join("") || `<p class="mutp emn">${_("المنيو لسه بيتجهّز.", "The menu is being prepared.")}</p>`}${cuBan()}</div>`;
/* the cart's signboard: the place's name in the sign painter's hand, the facts, and «الصورة الكبيرة» (or the slider's first picture) */
const hero = () => { const L = LK().hero || {}, h = L.img ? L : ((typeof window.slides === "function" ? window.slides() : []).find(x => x.img) || L), ti = _(h.title || ["", ""]) || _(SH.name), tx = _(h.text || ["", ""]); return `<section class="sg ${h.img ? "" : "np"}"><div class="sgt"><h1>${esc(ti)}</h1>${tx ? `<p class="sgx">${esc(tx)}</p>` : ""}${chips()}<a class="sgm" href="${menuUrl()}">${TKT()} ${_("المنيو كله بالأسعار", "The whole menu with prices")}</a></div>${h.img ? `<div class="sgi">${pict(h)}</div>` : ""}</section>`; };
const TOP = ["slider", "marquee", "banner", "hot"], OWN = ["cats", "new", "best", "sale", "pick", "budget"], REST = ["look", "text", "ba", "faq", "video", "ugc", "revs", "posts", "trust"];
const off = () => { const hd = document.querySelector("#st .hd"), b = document.querySelector("#st .mbar"); return (hd ? hd.offsetHeight : 0) + (b ? b.offsetHeight : 0); };
const jump = (id, smooth) => { const e = $("ms-" + id), sc = $("sc"); if (!e || !sc) return; sc.scrollTo({ top: sc.scrollTop + e.getBoundingClientRect().top - sc.getBoundingClientRect().top - off() + 1, behavior: smooth && !still() ? "smooth" : "auto" }); };

/* ---- one dish: its sheet and its page share the same panel ---- */

const NOTE = () => _("ملاحظة: ", "Note: ");
const askT = p => { const v = S.ask[p.id] || {}; return p.ask.map((a, i) => v[i] ? _(a.n) + ": " + (a.k === "pic" ? SH.img + v[i] : String(v[i]).trim()) : "").filter(Boolean).join(" · "); };
const askGap = p => p.ask.findIndex((a, i) => a.req && !String((S.ask[p.id] || {})[i] || "").trim());
const optT = p => { if (!isD(p)) return ""; const L = []; if (p.x.temp === "hc") L.push(_(TEMP[S.ui.tp === "c" ? "c" : "h"])); if (sugOn(p)) L.push(_("السكر: ", "Sugar: ") + _(SUG[S.ui.sg == null ? 2 : S.ui.sg])); return L.join(" · "); };
const reset = p => { if (S.ui.sid === p.id) return; S.ui.sid = p.id; S.ui.sq = p.mn || 1; S.ui.sn = ""; S.ui.tp = "h"; S.ui.sg = 2; S.ui.ml = {}; const s = sel(p); p.o.forEach((o, i) => { if (!s[i]) { const v = o.v.find(x => canVal(p, i, x[0])); if (v) s[i] = v[0]; } }); };

const sizes = p => p.o.map((o, gi) => { const s = sel(p), one = p.o.length === 1; return `<div class="og sz" id="og${gi}"><b class="sgh">${E(o.n)}</b><div class="szl${o.v.length <= 4 ? " fw" : ""}">${o.v.map((v, vi) => { const can = canVal(p, gi, v[0]), x = one && p.vs.find(y => y.vals[0] === v[0]); return `<button data-a="os:${p.id}:${gi}:${vi}" aria-pressed="${s[gi] === v[0]}" class="${can ? "" : "no"}"${can ? "" : ` aria-label="${E(v)} ${_("خلص", "sold out")}"`}><span>${E(v)}</span>${!can ? `<small>${_("خلص", "Sold out")}</small>` : x && p.hi > p.lo ? `<small>${m(x.pr)}</small>` : ""}</button>`; }).join("")}</div><p class="err" id="oe${gi}" role="alert"></p></div>`; }).join("");

/* hot or iced, and the sugar, for a drink that asks for them */
const picks = p => {
  if (!isD(p)) return ""; let h = "";
  if (p.x.temp === "hc") h += `<div class="og"><b class="sgh">${_("سخن ولا ساقع؟", "Hot or iced?")}</b><div class="tps">${["h", "c"].map(k => `<button data-a="tp:${k}" aria-pressed="${(S.ui.tp || "h") === k}" class="${k}">${k === "c" ? SNOW() : STEAM()}<span>${_(TEMP[k])}</span></button>`).join("")}</div></div>`;
  if (sugOn(p)) { const g = S.ui.sg == null ? 2 : S.ui.sg; h += `<div class="og"><b class="sgh">${_("السكر", "Sugar")}</b><div class="sgs">${SUG.map((x, i) => `<button data-a="sg:${i}" aria-pressed="${g === i}"><span class="cbs" aria-hidden="true">${i ? CUBE().repeat(i) : `<i class="no0">${CUBE()}</i>`}</span><span>${E(x)}</span></button>`).join("")}</div></div>`; }
  return h;
};

const mealS = p => mealL(p).reduce((a, x) => a + (S.ui.ml[x.id] ? mealV(x).pr : 0), 0);
const meal = p => { const l = mealL(p); return l.length ? `<div class="og"><b class="sgh">${_("كمّلها وجبة", "Make it a meal")}</b><div class="mls">${l.map(x => { const v = mealV(x), on = !!S.ui.ml[x.id]; return `<button data-a="ml:${x.id}" aria-pressed="${on}">${x.im[0] ? `<span class="mli">${im(x.im[0], "", "", "56px")}</span>` : `<span class="mli np">${FOOD()}</span>`}<span class="mln"><b>${pn(x)}</b>${v.vals.length ? `<small>${esc(vName(x, v))}</small>` : ""}</span><em>${m(v.pr)}</em><i>${ico(on ? "check" : "plus")}</i></button>`; }).join("")}</div></div>` : ""; };
const panel = (p, h) => {
  const s = sel(p), v = varOf(p, s), q = S.ui.sq || p.mn || 1, ex = tx2(p.x.sh), sh = shut();
  return `${h ? `<${h} class="pnm">${pn(p)}</${h}>` : ""}${ex ? `<p class="ds">${esc(ex)}</p>` : ""}${tags(p, 1)}${deal(p) && incL(p).length ? `<div class="og"><b class="sgh">${_("العرض فيه", "The offer has")}</b>${incUl(p)}</div>` : ""}<div class="ppr"><p class="pp">${p.av ? pr(p, s) : gone()}</p><button class="fvb" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Favourite")}">${ico("heart")}</button></div>${stockLine(p, v)}${p.av ? `${sizes(p)}${picks(p)}${window.askUI(p)}${meal(p)}${O("note", true) !== false ? `<label class="fl nt">${_("ملاحظة للمطبخ (اختياري)", "A note for the kitchen (optional)")}<input data-i="sn" id="snI" maxlength="120" placeholder="${_("زي: من غير بصل، الصوص على جنب", "e.g. no onions, sauce on the side")}" value="${esc(S.ui.sn || "")}"></label>` : ""}${sh ? `<p class="mfn">${ico("clock")} <span>${shutT()}</span></p>` : ""}<div class="sab"><span class="stp"><button data-a="sq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${q}</b><button data-a="sq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><button class="cta sadd" data-a="sadd:${p.id}"${sh ? " disabled" : ""}>${_("ضيف للبون", "Add to the ticket")} <b>${m(((v ? v.pr : p.lo) + mealS(p)) * q)}</b></button></div>` : ""}`;
};
/* what goes with it, on its page: the owner's linked dishes, then drinks (or food with a drink), then its own section */
const withL = (p, n) => { const own = (p.gw || []).map(P).filter(x => x && x.av && x !== p), dr = O("pair", true) === false ? [] : [...window.best(60), ...t.P].filter(x => x.av && x !== p && isD(x) !== isD(p)), same = inCat(p.c).filter(x => x.av && x !== p); return [...new Set([...own, ...dr.slice(0, 3), ...same])].slice(0, n); };
const open = id => { const p = P(id); if (!p) return; need(p); reset(p); sheet(() => `<div class="dsh">${p.im[0] ? `<div class="dshi">${im(imOf(p, sel(p)), pnt(p), "", "(min-width:700px) 640px, 100vw")}</div>` : ""}<div class="in">${panel(p, null)}${descr(p)}<a class="lk" href="${url("p", p.id)}" data-a="dpage:${p.id}">${_("صفحة الصنف", "The dish's page")}</a></div></div>`, "bottom", () => pn(p), "mov"); };
const wide = () => { const e = document.querySelector("#st .tkc"); return !!e && e.getClientRects().length > 0; };
const addTo = (el, p) => { const c = el && el.closest("[data-p]"); fly(c && c.querySelector("img"), wide() ? ".tkc .tkh b" : document.querySelector("#st .obar:not([hidden])") ? ".obar .obn" : ".hd .bagb", src(p.im[0]), 1); };

/* ---- «طلب مخصوص»: the whole menu as one list (how many of each, and which size), the customer's extras in their own words,
   and the sum of what was picked. The extras cost more, so it says so: the place tells the final amount. Each line goes in with
   «طلب مخصوص», the first one with «الزيادات: …» too, so the owner reads them together in the order (a line's note: 600 letters). ---- */
const CU = () => O("custom", true) !== false;
const CUL = () => _("طلب مخصوص", "Custom order"), XL = () => _("الزيادات: ", "Extras: ");
const hasX = l => /(^| · )(الزيادات|Extras): /.test(l.x || "");
const cuOk = p => p.av && p.vs.some(v => v.can);
const cuGroups = () => { const ds = deals(); return [...(ds.length ? [{ id: "deals", n: ["العروض", "Offers"], l: ds }] : []), ...groups()].map(g => ({ id: g.id, n: g.n, l: g.l.filter(cuOk) })).filter(g => g.l.length); };
const cuV = p => { const c = S.ui.cu[p.id], ok = p.vs.filter(v => v.can); return (c && c.v != null && ok.find(v => String(v.id) === String(c.v))) || ok[0]; };
const vName = (p, v) => v.vals.map((x, gi) => typeof window.valN === "function" ? window.valN(p, gi, x) : x).join(" · ");
const cuRow = p => { const c = S.ui.cu[p.id] || { q: 0 }, v = cuV(p), ok = p.vs.filter(x => x.can); return `<div class="crt"><b>${pn(p)}</b>${ok.length > 1 ? `<select data-c="cv:${p.id}" aria-label="${_("اختار", "Choose")}: ${esc(pnt(p))}">${ok.map(x => `<option value="${x.id}"${v && x.id === v.id ? " selected" : ""}>${esc(vName(p, x))} · ${esc(mt(x.pr))}</option>`).join("")}</select>` : `<small>${m(v ? v.pr : p.pr)}${deal(p) && incL(p).length ? " · " + esc(incL(p).join(_("، ", ", "))) : ""}</small>`}</div><span class="stp"><button data-a="cu:${p.id}:-1" aria-label="${_("قلّل", "Less")}: ${esc(pnt(p))}"${c.q ? "" : " disabled"}>${ico("minus")}</button><b aria-live="polite">${c.q}</b><button data-a="cu:${p.id}:1" aria-label="${_("زوّد", "More")}: ${esc(pnt(p))}">${ico("plus")}</button></span>`; };
const cuSum = () => { let s = 0, n = 0; Object.keys(S.ui.cu).forEach(id => { const p = P(id), c = S.ui.cu[id], v = p && c.q > 0 && cuV(p); if (v) { s += v.pr * c.q; n += c.q; } }); return { s, n }; };
const cuTot = () => { const { s, n } = cuSum(), x = (S.ui.cx || "").trim(), sh = shut(); return `<div class="tot"><span>${_("المجموع", "Total")}${n ? ` <small>(${_(`${num(n)} صنف`, `${num(n)} items`)})</small>` : ""}</span><b>${m(s)}${x ? ` <small class="cxp">+ ${_("الزيادات", "the extras")}</small>` : ""}</b></div>${x ? `<p class="cuw">${ico("pen")}<span>${_("هيبقى فيه زيادة في السعر على الزيادات اللي كتبتها. المطعم هيقولك المبلغ النهائي قبل ما يجهّز طلبك.", "The extras you wrote will add to the price. The place tells you the final amount before making your order.")}</span></p>` : ""}<button class="cta w" data-a="cuadd"${n && !sh ? "" : " disabled"}>${sh ? shutT() : n ? `${_("ضيف الطلب المخصوص", "Add the custom order")} · ${m(s)}${x ? " +" : ""}` : _("اختار صنف واحد على الأقل", "Choose at least one item")}</button>`; };
const cuSheet = () => `<div class="in cu">${shutNote()}<p class="mutp">${_("اختار اللي نفسك فيه من المنيو كله بالعدد، واكتب تحت أي زيادات أو طريقة تجهيز. المجموع بيتحسب لوحده.", "Pick anything from the whole menu with how many, and write any extras or how you want it below. The total adds up by itself.")}</p>${cuGroups().map(g => `<section class="cug"><h3>${E(g.n)}</h3>${g.l.map(p => `<div class="cr${(S.ui.cu[p.id] || {}).q ? " on" : ""}" id="cr${p.id}">${cuRow(p)}</div>`).join("")}</section>`).join("")}<label class="fl cux">${_("الزيادات والطلبات الخاصة (اختياري)", "Extras and special requests (optional)")}<textarea data-i="cx" id="cuX" maxlength="300" rows="3" placeholder="${_("زي: رز زيادة، طحينة على جنب، الفراخ متقطعة", "e.g. extra rice, tahini on the side, the chicken cut up")}">${esc(S.ui.cx || "")}</textarea></label><div class="cut" id="cuT">${cuTot()}</div></div>`;
const cuOpen = () => { if (!CU()) return; sheet(cuSheet, "bottom", () => CUL(), "mov mcu"); };
/* one row and the sum change in place: the list stays where it was scrolled, and the pressed button keeps the focus */
const upCu = id => { const e = $("cr" + id), p = P(id), a = document.activeElement && document.activeElement.closest && document.activeElement.closest("#cr" + id) ? document.activeElement.dataset.a : null; if (e && p) { e.innerHTML = cuRow(p); e.classList.toggle("on", !!(S.ui.cu[id] || {}).q); if (a) { const b = e.querySelector(`[data-a="${a}"]`); if (b && !b.disabled) b.focus(); } } const tt = $("cuT"); if (tt) tt.innerHTML = cuTot(); };

/* ---- the ticket: the cart as the kitchen reads it ---- */
const noteOf = l => (l.x || "").split(" · ").find(x => x.startsWith(NOTE())) || "";
const noteUI = l => { if (O("note", true) === false) return "<i></i>"; const n = noteOf(l).slice(NOTE().length); return S.ui.fe === l.k ? `<form class="ne" data-s="ne:${l.i}"><input id="neI" maxlength="120" value="${esc(n)}" placeholder="${_("زي: من غير بصل", "e.g. no onions")}" aria-label="${_("ملاحظة للمطبخ", "A note for the kitchen")}"><button class="gho sm">${_("حفظ", "Save")}</button></form>` : `<button class="ne0${n ? " has" : ""}" data-a="ne:${l.i}">${ico("pen")}<span>${n ? esc(n) : _("ملاحظة للمطبخ", "Note for the kitchen")}</span></button>`; };
const setNote = (i, txt) => { txt = String(txt || "").trim().slice(0, 120); const L = C().map(l => { if (l.i !== +i) return l; const rest = (l.x || "").split(" · ").filter(x => x && !x.startsWith(NOTE())); return { ...l, x: [...rest, ...(txt ? [NOTE() + txt] : [])].join(" · ") }; }), out = []; L.forEach(l => { const k = l.v + "|" + l.x + "|" + (l.g || ""), e = out.find(z => z.k === k); if (e) e.q += l.q; else out.push({ k, v: l.v, q: l.q, x: l.x || "", g: l.g || "" }); }); S.ui.fe = null; setCart(out.map(l => ({ v: l.v, q: l.q, x: l.x, g: l.g }))); };
/* a line just written comes out like print: the keys already on the ticket are remembered */
let seenK = null;
const tline = l => { const p = P(l.id), o = (l.o || []).map(x => _(x)).filter(Boolean), rest = (l.x || "").split(" · ").filter(x => x && !x.startsWith(NOTE())), nw = seenK && !seenK.has(l.k), last = l.q <= p.mn; return `<li class="${l.err ? "bad" : ""}${nw ? " nw" : ""}"><b class="tq">${l.q}×</b><div class="tlb"><div class="tlr"><b>${pn(p)}</b><span>${l.old > l.pr ? `<s>${m(l.old * l.q)}</s> ` : ""}${m(l.pr * l.q)}</span></div>${[...o, ...rest].map(x => `<p class="tx">${esc(x)}</p>`).join("")}${l.err ? `<p class="err">${errT(l.err)}</p>` : ""}<div class="tlq">${noteUI(l)}<span class="tqs"><button data-a="q:${l.i}:-${last ? l.q : 1}" aria-label="${last ? _("شيل", "Remove") : _("قلّل", "Less")} ${esc(pnt(p))}">${ico(last ? "trash" : "minus")}</button><button data-a="q:${l.i}:1" aria-label="${_("زوّد", "More")} ${esc(pnt(p))}">${ico("plus")}</button></span></div></div></li>`; };
/* what would complete it: the engine's suggestions («منتجات بتكمّله» of what's on the ticket, the owner's upsell offers), else a drink */
const addons = () => { const l = (window.upsell(3) || []).map(x => ({ p: x.p, a: x.v ? "upadd:" + x.v : "open:" + x.p.id, pr: x.pr, old: x.old })); if (!l.length && O("pair", true) !== false) { const L = C().map(l => P(l.id)).filter(Boolean); if (L.length && !L.some(p => isD(p) || deal(p))) [...new Set([...window.best(60), ...t.P])].filter(p => p.av && isD(p)).slice(0, 2).forEach(p => l.push({ p, a: "pq:" + p.id, pr: p.lo || p.pr, old: 0 })); } return l.length ? `<div class="tka"><b>${_("كمّلها وجبة", "Make it a meal")}</b>${l.slice(0, 3).map(x => `<button data-a="${x.a}" aria-label="${_("ضيف", "Add")} ${esc(pnt(x.p))}"><span>${pn(x.p)}</span><em>${x.old > x.pr ? `<s>${m(x.old)}</s> ` : ""}${m(x.pr)}</em>${ico("plus")}</button>`).join("")}</div>` : ""; };
const itemsT = n => _(`${num(n)} ${n > 2 && n < 11 ? "أصناف" : "صنف"}`, `${num(n)} item${n > 1 ? "s" : ""}`);
const tkHead = () => { const n = cn(); return `<div class="tkh"><b>${_("البون", "The ticket")}</b><span>${n ? itemsT(n) : E(SH.name)}</span></div>`; };
const order = () => {
  const L = C(), b = bill(), mn = b.stop === "min" ? b.min : 0, sh = shut();
  if (!L.length) { seenK = new Set(); return `<div class="tke"><p><b>${_("البون لسه فاضي", "Nothing on the ticket yet")}</b></p><p>${_("دوس + على أي صنف يتكتب هنا.", "Press + on anything and it's written here.")}</p><i></i><i></i><i></i></div>`; }
  const h = `<div class="tkm">${shutNote()}<ul class="tl">${L.map(tline).join("")}</ul>${C().some(hasX) ? `<p class="mfn lt">${ico("pen")} <span>${_("طلبك المخصوص فيه زيادات: سعرها بيتضاف لما المطعم يأكد معاك.", "Your custom order has extras: their price is added once the place confirms it with you.")}</span></p>` : ""}${addons()}</div><div class="tkf${b.fresh ? "" : " wait"}">${window.freeBar()}${b.offs.length || b.sh > 0 ? `<div class="tot"><span>${_("الأصناف", "Items")}</span><b>${m(b.s)}</b></div>` : ""}${b.offs.map(o => `<div class="tot dsc"><span>${E(o.n)}</span><b>−${m(o.a)}</b></div>`).join("")}${b.sh > 0 ? `<div class="tot"><span>${_("التوصيل", "Delivery")}</span><b>${m(b.sh)}</b></div>` : ""}<div class="tot big"><span>${_("المجموع", "Total")}</span><b>${m(b.tot)}</b></div>${mn ? `<p class="err">${_(`أقل طلب ${mt(mn)}، ضيف ${mt(Math.max(0, mn - b.s))} كمان`, `The minimum order is ${mt(mn)}: add ${mt(Math.max(0, mn - b.s))} more`)}</p>` : ""}<button class="cta w" data-a="bagco"${mn || sh ? " disabled" : ""}>${sh ? shutT() : _("كمّل الطلب", "Checkout")}</button>${b.sh > 0 || b.fr ? "" : `<p class="tkn">${_("التوصيل بيتحسب في الخطوة الجاية.", "Delivery is worked out in the next step.")}</p>`}${window.waCart()}</div>`;
  seenK = new Set(L.map(l => l.k)); return h;
};
/* the ticket beside the menu is written again in place: it keeps its scroll, and the pressed button keeps the focus */
const drawT = force => {
  const e = document.querySelector("#st .tkt"); if (!e || !wide() || e.closest("#ovl")) return; const a = document.activeElement, inn = a && e.contains(a); if (inn && a.tagName === "INPUT" && !force) return;
  const ol = e.querySelector(".tkm"), y = ol ? ol.scrollTop : 0, da = inn ? a.dataset.a : null; e.innerHTML = tkHead() + order();
  const nl = e.querySelector(".tkm"), nw = nl && nl.querySelector(".nw"); if (nl) nl.scrollTop = nw ? nw.offsetTop - 40 : y; if (da) { const b = e.querySelector(`[data-a="${da}"]`); if (b) b.focus({ preventScroll: true }); }
};
const side = () => `<aside class="tkc${SH.chat && SH.chat.on ? " ch" : ""}" aria-label="${_("البون", "The ticket")}"><div class="tks"><div class="tkr" aria-hidden="true"></div><div class="tkt">${tkHead()}${order()}</div></div></aside>`;
const wrap = (top, B, at) => `<div class="mw"><div class="mm">${top}${bar(B, at)}${menu(B)}</div>${side()}</div>`;
/* the strip on a phone: the ticket's torn top, what was written last, and the sum; it pulls up */
let lastN = null;
const bbar = () => { const n = cn(), L = C(), l = L[L.length - 1], up = lastN != null && n > lastN; lastN = n; return `<div class="obar ${SH.chat && SH.chat.on ? "ch" : ""}${up ? " up" : ""}" data-bagbar ${n ? "" : "hidden"}><button data-a="cart" aria-label="${_("افتح البون", "Open the ticket")}"><span class="obn">${n}</span><span class="obt"><b>${_("البون", "The ticket")}</b>${l ? `<small>${l.q}× ${pn(P(l.id))}</small>` : ""}</span><em>${m(sub())}</em>${UP()}</button></div>`; };
let dy = null;
if (!window.MASHYT) { window.MASHYT = 1; document.addEventListener("touchstart", e => { dy = e.target.closest && e.target.closest(".t-mashy .obar") ? e.touches[0].clientY : null; }, { passive: true }); document.addEventListener("touchmove", e => { if (dy != null && dy - e.touches[0].clientY > 22) { dy = null; t.act.cart(); } }, { passive: true }); }

let tm = 0, lastK = "";
Object.assign(t, {
  init() { Object.assign(S.ui, { sq: 1, sn: "", sid: null, fe: null, lj: null, pin: null, tp: "h", sg: 2, ml: {}, cu: {}, cx: "" }); },
  hd: () => `<header class="hd"><div class="hdr">${S.view === "home" ? hb.menu() : hb.back()}${brand("wm")}<span class="sp"></span>${hb.search()}${hb.lang()}${hb.theme()}${hb.bag("bag")}</div></header>`,
  home: () => { count(); const B = bands(); return wrap(`${hero()}${shutNote()}${secs([...OWN, ...REST])}`, B) + secs([...OWN, ...TOP]).slice(campaign().length) + revSec(); },
  /* a category or the offers: the whole menu, opened at that section */
  list: a => { count(); const B = bands(), at = B.some(g => g.id === a) ? a : null; return wrap(`<div class="lh0"><h1>${a && CATS[a] ? E(CATS[a].n) : a === "sale" ? _("العروض", "Offers") : _("المنيو", "Menu")}</h1>${chips()}</div>${shutNote()}`, B, at); },
  pdp: p => { count(); reset(p); const s = sel(p), f = imOf(p, s), ims = [f, ...p.im.filter(x => !f || x.p !== f.p)].filter(Boolean), more = withL(p, 6); return `${crumbs(p)}<div class="pd${ims.length ? "" : " np"}">${ims.length ? `<div class="pdi"><button class="pz" data-a="zoom:${p.id}:0" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(ims[0], pnt(p), "", "(min-width:820px) 50vw, 100vw")}</button>${ims.length > 1 ? `<div class="pth">${ims.slice(1, 5).map((x, i) => `<button data-a="zoom:${p.id}:${i + 1}" aria-label="${_("صورة", "Picture")} ${i + 2}">${im(x, "")}</button>`).join("")}</div>` : ""}</div>` : ""}<div class="pdb">${panel(p, "h1")}${waBuy(p)}${descr(p)}${specs(p)}<div class="shr">${share(p)}</div></div></div>${revBox(p)}${more.length ? `<section class="bd b-y"><header><h2>${_("بيتطلب معاه", "Goes well with")}</h2></header><div class="mg">${more.map(card).join("")}</div></section>` : ""}`; },
  co: () => shut() ? `<div class="okp mfc"><p class="oe">${ico("clock")}</p><h1>${shutT()}</h1><p class="mutp">${_("البون محفوظ زي ما هو. كمّله أول ما نفتح.", "Your ticket is kept as it is. Finish it once we open.")}</p><button class="cta" data-a="go:home">${_("رجوع للمنيو", "Back to the menu")}</button></div>` : (late() ? `<div class="wrapk">${shutNote()}</div>` : "") + window.checkout(),
  ft0: v => (v === "co" || v === "ok" || v === "cart" ? "" : bbar()) + `<p class="mnl"><a href="${menuUrl()}">${TKT()} ${_("المنيو كله بالأسعار", "The whole menu with prices")}</a></p>` + foot(),
  cartS: () => `<div class="tkt">${order()}</div>`, cartSide: "bottom", cartTitle: ["البون", "The ticket"],
  bagbar: () => { setTimeout(paint); return bbar(); },
  after: v => {
    const st = $("st"), hd = document.querySelector("#st .hd"), pv = document.querySelector("#st .pvb"), ph = pv ? pv.offsetHeight : 0; if (st && hd) { st.style.setProperty("--pv", ph + "px"); st.style.setProperty("--hh", hd.offsetHeight + ph + "px"); }
    if (v === "list" && S.arg && S.ui.lj !== S.arg) { S.ui.lj = S.arg; const a = $("ms-" + S.arg) ? S.arg : null; if (a) { S.ui.pin = a; S.ui.pinT = Date.now(); setTimeout(() => { jump(a); t.onS(); }, 0); } }
    if (v !== "list") S.ui.lj = null; t.onS();
    if (!tm) { lastK = stKey(); tm = setInterval(() => { const k = stKey(); if (k !== lastK) { lastK = k; if (!sheetOpen()) R(true); } }, 60000); }
  },
  got: p => { if (S.ui.sid === p.id && sheetOpen() && document.querySelector("#ovl .dsh")) RS(); },
  /* the tab of the section on screen */
  onS: () => {
    const L = all(".mbar [data-r]"); if (!L.length) return; const sc = $("sc"), line = sc.getBoundingClientRect().top + off() + 24;
    let c = L[0].dataset.r; L.forEach(b => { const e = $("ms-" + b.dataset.r); if (e && e.getBoundingClientRect().top <= line) c = b.dataset.r; });
    const pin = S.ui.pin && $("ms-" + S.ui.pin); if (pin) { const r = pin.getBoundingClientRect(); if (Date.now() - S.ui.pinT < 1500 || (r.top < sc.getBoundingClientRect().bottom - 60 && r.bottom > line)) c = S.ui.pin; else S.ui.pin = null; }
    L.forEach(b => { const on = b.dataset.r === c; if ((b.getAttribute("aria-current") === "true") !== on) { b.setAttribute("aria-current", on); if (on) { const w = b.parentNode, r = b.getBoundingClientRect(), q = w.getBoundingClientRect(); w.scrollBy({ left: r.left - q.left - (q.width - r.width) / 2, behavior: still() ? "auto" : "smooth" }); } } });
  },
  sub: { ne: (f, i) => { const v = (f.querySelector("input") || {}).value; if (document.activeElement) document.activeElement.blur(); setNote(i, v); } },
  inp: { sn: v => { S.ui.sn = v; }, cx: v => { S.ui.cx = String(v || "").slice(0, 300); const e = $("cuT"); if (e) e.innerHTML = cuTot(); } },
  chg: { cv: (v, id) => { const p = P(id); if (!p) return; (S.ui.cu[id] || (S.ui.cu[id] = { q: 0 })).v = v; upCu(id); } },
  act: {
    /* + on a dish: straight in when there's nothing to choose, else its sheet */
    sp: (id, el) => { const p = P(id); if (!p || !p.av) return; if (shut()) return toast(shutT()); if (!simple(p)) return open(id); const v = varOf(p, sel(p)) || p.vs[0]; if (!v) return open(id); const l = C().find(x => x.v === v.id && !x.x); if (l) A.q(l.i, 1); else { if (!addV(v.id, p.mn)) return; addTo(el, p); } },
    sm: id => { const p = P(id), l = [...C()].reverse().find(x => x.id === String(id)); if (l) A.q(l.i, l.q <= p.mn ? -l.q : -1); },
    /* a size on the card: that size straight in, or its sheet with the size picked when there's more to choose */
    sz: (id, vi, el) => {
      const p = P(id); if (!p || !p.av || !szOf(p)) return; if (shut()) return toast(shutT()); const v = p.o[0].v[+vi]; if (!v) return;
      const x = szV(p, v); if (!x || !canVal(p, 0, v[0])) return toast(_("الحجم ده خلص. اختار غيره.", "That size is sold out. Pick another."));
      if (p.ask.length || choose(p)) { S.ui.sid = null; reset(p); sel(p)[0] = v[0]; return open(id); }
      const l = C().find(y => y.v === x.id && !y.x); if (l) A.q(l.i, 1); else { if (!addV(x.id, p.mn)) return; addTo(el, p); }
    },
    /* a suggestion on the ticket: a simple one straight in (the ticket stays), else its own sheet */
    pq: id => { const p = P(id); if (!p || !p.av) return; if (shut()) return toast(shutT()); if (!simple(p)) { closeS(true); return open(id); } const v = varOf(p, sel(p)) || p.vs[0]; if (v) addV(v.id, p.mn); },
    ml: id => { S.ui.ml[id] = !S.ui.ml[id]; re(); },
    /* the ticket is already beside the menu on a wide screen: it answers there; on a phone it pulls up */
    cart: () => { if (wide() && !sheetOpen()) { requote(); const e = document.querySelector("#st .tkt"); e.classList.remove("hey"); void e.offsetWidth; e.classList.add("hey"); const b = e.querySelector(".cta"); if (b) b.focus({ preventScroll: true }); return; } A.cart(); },
    open: id => { closeS(true); open(id); },
    cuo: () => { if (shut()) toast(shutT()); closeS(true); cuOpen(); },
    cu: (id, d) => { const p = P(id); if (!p || !cuOk(p)) return; const c = S.ui.cu[id] || (S.ui.cu[id] = { q: 0 }); let n = c.q + (+d || 0); if (+d > 0 && n < (p.mn || 1)) n = p.mn || 1; if (+d < 0 && n < (p.mn || 1)) n = 0; if (p.mx && n > p.mx) n = p.mx; c.q = Math.max(0, Math.min(50, n)); upCu(id); },
    cuadd: () => {
      if (shut()) return toast(shutT()); const L = Object.keys(S.ui.cu).map(id => ({ p: P(id), c: S.ui.cu[id] })).filter(o => o.p && o.c.q > 0 && cuOk(o.p) && cuV(o.p)); if (!L.length) return;
      const x = (S.ui.cx || "").trim().slice(0, 300); let ok = 0; L.forEach(o => { if (addV(cuV(o.p).id, o.c.q, [CUL(), !ok && x ? XL() + x : ""].filter(Boolean).join(" · "))) ok++; }); if (!ok) return;
      S.ui.cu = {}; S.ui.cx = ""; closeS(); if (!wide()) toast(_("طلبك المخصوص اتكتب في البون", "Your custom order is on the ticket"), _("افتح البون", "Open it"), "cart");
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
      if (!wide()) toast(_("اتكتب في البون", "It's on the ticket"), _("افتح البون", "Open it"), "cart");
    },
    mt: id => { if (S.view !== "home" && S.view !== "list") return A.go("home"); S.ui.pin = id; S.ui.pinT = Date.now(); jump(id, 1); t.onS(); },
    ne: i => { const l = C().find(x => x.i === +i); S.ui.fe = l ? l.k : null; if (sheetOpen()) RS(); else drawT(1); const e = $("neI"); if (e) e.focus(); },
    fav: id => { A.fav(id); if (sheetOpen()) RS(); },
    dpage: id => { closeS(true); A.go("p", id); },
    quick: id => open(id), add: (id, el) => t.act.sp(id, el),
    go: (v, a) => { if (typeof a === "object") a = null; if (v === "p" && a && (S.view === "home" || S.view === "list")) return open(a); A.go(v, a); }
  }
});
})();
