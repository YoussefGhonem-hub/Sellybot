/* عزومة: grills, trays and home feasts, ordered for a table of people. The visitor says how many they are («إنتو كام؟») and what they add
   lands as round plates on a table drawn from above («سفرتك») with that many chairs round it; a chair fills in for everyone the food is
   enough for. That sum comes from each main dish's «يكفي كام فرد» (x.ppl; a dish sold by weight is worked out from its size's name), it says it
   is approximate, leaves out what has no number, and never stops an order. The table is the cart: the same lines, the server's prices.
   On a wide screen it stays beside the menu; on a phone it opens from the bar at the bottom.
   The menu is served as a meal: the feast sets (x.deal + x.inc), starters, grills, trays, sides, sweets, drinks, from the owner's own sections.
   Hours, notes, «طلب مخصوص» and the dish fields (sh, kind, temp, sug, deal, inc, hot, veg, ppl, kcal) are «قعدة»'s, so a restaurant moving
   between the two keeps them. */
(() => {
const t = T.ezooma = {
  id: "ezooma",
  f: "family=Katibeh&family=Fustat:wght@400;500;600;700",
  fd: ["'Katibeh',serif", "'Katibeh',serif"], ft: ["'Fustat',Tahoma,sans-serif", "'Fustat',Arial,sans-serif"],
  tk: {
    light: { bg: "#f3f6f0", fg: "#2d1226", mut: "#655162", line: "#dbe2d2", line2: "#b3bfa2", card: "#ffffff", ac: "#a3173f", hi: "#b5673a", tile: "#e4ebd8", ok: "#2c6a43", r: "14px", rl: "26px", rb: "999px", pis: "#cfdcae", pif: "#2d1226", aub: "#3a1830", auf: "#eaf0dc", aum: "#c3afbd", rim: "#ffffff" },
    dark: { bg: "#190c15", fg: "#e9eedd", mut: "#b5a3af", line: "#382230", line2: "#5d4153", card: "#251420", ac: "#e8668a", hi: "#d88d60", tile: "#301c2a", ok: "#8ecb97", r: "14px", rl: "26px", rb: "999px", pis: "#2c1826", pif: "#e9eedd", aub: "#4b2440", auf: "#eef3e2", aum: "#ccb7c5", rim: "#f3f6ec" }
  },
  sw: ["#a3173f", "#1f6b57", "#8a4a1c", "#3d3a8c"]
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), all = q => document.querySelectorAll("#st " + q);
const O = (k, d) => { const v = (LK().opts || {})["ezooma." + k]; return v === undefined || v === null || v === "" ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "", yes = v => v === true || v === "true";
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const re = () => { if (sheetOpen()) RS(); else R(true); };
/* new inside for an element, with the pressed button keeping the focus */
const put = (e, h) => { const a = document.activeElement, k = a && e.contains(a) && a.dataset ? a.dataset.a : ""; e.innerHTML = h; if (k) { const b = e.querySelector(`[data-a="${k}"]`); if (b) b.focus({ preventScroll: true }); } };

/* ---- drawn icons ---- */
const svg = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const DISH = c => svg('<circle cx="12" cy="12" r="8.5"/><circle cx="12" cy="12" r="4.8"/>', c);
const PPL = c => svg('<circle cx="9" cy="8" r="3"/><path d="M3.5 19c0-3.4 2.3-5.5 5.500-5.500s5.500 2.100 5.500 5.500M15.500 5.400a3 3 0 0 1 0 5.200M17.300 13.900c2 .700 3.200 2.500 3.200 5.100"/>', c);
const CHI = '<path d="M15.2 6.4c2.6.5 4.4 2.8 3.8 5.7-.9 4.5-6.2 8.4-12.3 8.4-1.2 0-1.5-.9-.6-1.5 3.7-2.3 5.3-5 6.3-8.6.5-1.9 1.2-3.3 2.8-4Z"/><path d="M15.2 6.4c0-1.7.9-2.9 2.6-3.4"/>';

/* ---- open or closed: the owner's hours, Cairo time (as «سُفرة» and «قعدة») ---- */
const HR = h => { h = +h; return _(h === 0 ? "12 بالليل" : h < 3 ? h + " بالليل" : h < 5 ? h + " الفجر" : h < 12 ? h + " الصبح" : h === 12 ? "12 الضهر" : h < 15 ? (h - 12) + " الضهر" : h < 18 ? (h - 12) + " العصر" : (h - 12) + " بالليل", (h % 12 || 12) + (h < 12 ? " am" : " pm")); };
const DAY = [["الحد", "Sunday"], ["الاتنين", "Monday"], ["التلات", "Tuesday"], ["الأربع", "Wednesday"], ["الخميس", "Thursday"], ["الجمعة", "Friday"], ["السبت", "Saturday"]];
const cairo = () => { try { const p = new Intl.DateTimeFormat("en-US", { timeZone: "Africa/Cairo", hour: "numeric", hourCycle: "h23", weekday: "short" }).formatToParts(new Date()), g = k => (p.find(x => x.type === k) || {}).value; return { h: (+g("hour") || 0) % 24, d: ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"].indexOf(g("weekday")) }; } catch (e) { const d = new Date(); return { h: d.getHours(), d: d.getDay() }; } };
const hours = () => { const off = O("off", null) == null ? -1 : +O("off"); if (O("h24", false) === true) return { o: 0, c: 0, off }; const o = O("open", null), c = O("close", null); return o == null || c == null ? null : { o: +o, c: +c, off }; };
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
const pill = () => { const s = state(); if (!s) return ""; return s.on ? `<li class="e-on on"><i></i>${_("مفتوح دلوقتي", "Open now")}${s.till == null ? _("، 24 ساعة", ", 24 hours") : _("، لحد ", ", until ") + HR(s.till)}</li>` : `<li class="e-on"><i></i>${_("مقفول دلوقتي", "Closed now")}${s.h >= 0 ? _("، بنفتح ", ", opens ") + whenT(s) : ""}</li>`; };
const facts = () => {
  const s = SH.ship, eta = +O("eta", 0), mn = +(SH.order || {}).min || 0, fee = s.over === 0 ? _("التوصيل مجاني", "Free delivery") : s.mode === "ask" ? _("التوصيل بيتحدد مع التأكيد", "Delivery fee on confirmation") : s.mode === "zones" && s.zones.length ? _("التوصيل من ", "Delivery from ") + mt(Math.min(s.fee, ...s.zones.filter(z => !z.off).map(z => z.f))) : _("التوصيل ", "Delivery ") + mt(s.fee);
  return `<ul class="e-fx">${pill()}${eta ? `<li>${ico("clock")}${_(`حوالي ${eta} دقيقة`, `About ${eta} min`)}</li>` : ""}<li>${ico("truck")}${fee}</li>${mn > 0 ? `<li>${ico("cash")}${_("أقل طلب ", "Minimum ")}${mt(mn)}</li>` : ""}</ul>`;
};
const shutNote = () => shut() ? `<p class="e-no">${ico("clock")}<span>${shutT()}. ${_("المنيو قدامك، والطلب بيفتح أول ما نفتح.", "The menu is here; ordering opens when we do.")}</span></p>` : late() ? `<p class="e-no lt">${ico("clock")}<span>${_("مقفولين دلوقتي، وطلبك هيتجهز أول ما نفتح ", "We're closed now; your order will be made when we open ")}${whenT(state())}.</span></p>` : "";

/* ---- where a dish comes in the meal: the owner's «مكانه في الأكلة», else its section's name ---- */
const DRX = /مشروب|مشاريب|عصير|عصاير|قهو|شاي|سموذ|ميلك ?شيك|موهيتو|ليمونا|كوكتيل|drink|juice|coffee|\btea\b|beverage|smoothie|lemonade/i;
const CRX = [["sweet", /حلو|كناف|بسبوس|بقلاو|مهلبي|dessert|sweet/i], ["start", /مقبلات|شورب|سلط|مزات|مازه|مازة|فواتح|starter|soup|salad|mezz|appeti/i], ["main", /محش|طواجن|طاجن|صواني|صينيه|صينية|فته|فتة|tray|casserole|tagine/i], ["side", /جانبي|جنب|اضاف|إضاف|ارز|أرز|رز|عيش|صوص|مخلل|side|extra|bread|rice|sauce|pickle/i]];
const GRX = /مشوي|مشاوي|كباب|شواي|grill|bbq|kebab/i;
const catN = id => { const k = CATS[id]; return k ? (k.n || []).join(" ") : ""; };
const upN = id => { const k = CATS[id]; return k && k.p && CATS[k.p] ? (CATS[k.p].n || []).join(" ") : ""; };
const isD = p => p.x.kind === "d" ? true : p.x.kind === "f" ? false : !!p.x.temp || p.cs.some(c => DRX.test(catN(c) + " " + upN(c)));
const nameC = s => { const h = CRX.find(x => x[1].test(s)); return h ? h[0] : DRX.test(s) ? "drink" : ""; };
const deal = p => yes(p.x.deal);
const course = p => { if (p._c) return p._c; let c = deal(p) ? "main" : ["start", "main", "side", "sweet"].includes(p.x.course) ? p.x.course : isD(p) ? "drink" : ""; if (!c) for (const id of p.cs) { c = nameC(catN(id)) || nameC(upN(id)); if (c) break; } return p._c = c || "main"; };
const RANK = { start: 1, main: 3, side: 4, sweet: 5, drink: 6 };
const rankS = g => { const s = (g.n || []).join(" "), c = nameC(s); return c === "main" ? 3 : c ? RANK[c] : GRX.test(s) ? 2 : 3; };

/* ---- how many it's enough for ---- */
/* the weight in a size's name: «ربع كيلو», «كيلو ونص», «500 جرام», «نص فرخة» (0 = it doesn't say) */
const amt = s0 => {
  const s = norm(s0); let m = /(\d+(?:[.,]\d+)?)\s*(?:جرام|جم(?:\s|$)|grams?|gm|g(?:\s|$))/.exec(s); if (m) return +m[1].replace(",", ".") / 1000;
  const plus = /ونص|and a half/.test(s) ? .5 : /وربع|and a quarter/.test(s) ? .25 : 0;
  m = /(\d+(?:[.,]\d+)?)\s*(?:كيلو|كجم|kilos?|kg)/.exec(s); if (m) return +m[1].replace(",", ".") + plus;
  if (plus) return 1 + plus; if (/تلات ?ت?رباع|تلات تربع|ثلاثه ارباع|three quarter/.test(s)) return .75;
  if (/(^|\s)(تمن|ثمن|an eighth)/.test(s)) return .125; if (/(^|\s)(نص|نصف|half)/.test(s)) return .5; if (/(^|\s)(ربع|a quarter|quarter)/.test(s)) return .25;
  return /كيلو|kilo|\bkg\b|كامل|whole/.test(s) ? 1 : 0;
};
/* «4 أفراد», «لـ 6», «لفردين» written as the size itself */
const said = s0 => { const s = norm(s0); if (/فردين|شخصين|for two/.test(s)) return 2; const m = /(\d+)\s*(?:افراد|فرد|اشخاص|شخص|نفر|people|persons?|pax)/.exec(s) || /(?:^|\s)ل\s?(\d+)(?:\s|$)/.exec(s) || /for (\d+)/.exec(s); return m ? +m[1] : /(^|\s)(لفرد|فرد واحد)/.test(s) ? 1 : 0; };
const nameOf = (p, v) => p.o.map((o, i) => { const x = o.v.find(y => y[0] === v.vals[i]); return x ? x[0] : v.vals[i] || ""; });
/* people one of this size feeds: its own words, else the dish's «يكفي» (which is for its first size) by weight */
const serves = (p, v) => {
  const base = +p.x.ppl || 0; if (!v || !p.o.length) return base;
  for (const n of nameOf(p, v)) { const s = said(n); if (s) return s; }
  if (!base) return 0; const f = p.vs[0]; if (!f) return base;
  for (let i = 0; i < p.o.length; i++) { const a = amt(nameOf(p, v)[i]), b = amt(nameOf(p, f)[i]); if (a && b) return base * a / b; }
  return base;
};
const fl = n => Math.floor(n + 1e-6);
const svT = p => { const l = (p.vs.length ? p.vs : [null]).map(v => fl(serves(p, v))).filter(n => n > 0); if (!l.length) return ""; const a = Math.min(...l), b = Math.max(...l); return a === b ? _(`يكفي ${a}`, `Serves ${a}`) : _(`يكفي من ${a} لـ ${b}`, `Serves ${a} to ${b}`); };
const N = () => Math.max(1, Math.min(50, +S.ui.n || 4));
const forN = n => n === 1 ? _("لفرد", "for one") : n === 2 ? _("لفردين", "for two") : _(`لـ ${n}`, `for ${n}`);
const cover = () => { const c = { main: 0, start: 0, side: 0, sweet: 0, drink: 0, no: 0, mains: 0, any: 0 }; C().forEach(l => { const p = P(l.id); if (!p) return; const k = course(p), s = serves(p, V(l.v)); c.any++; if (k === "main") { c.mains++; if (!s) c.no++; } c[k] += s * l.q; }); return c; };
/* the line under the table */
const covT = () => {
  const c = cover(), n = N(), k = fl(c.main), no = c.no ? " " + _(c.no === 1 ? "فيه صنف مش مكتوب بيكفي كام، فمش محسوب." : c.no === 2 ? "فيه صنفين مش مكتوب بيكفوا كام، فمش محسوبين." : `فيه ${c.no} أصناف مش مكتوب بتكفي كام، فمش محسوبة.`, c.no === 1 ? "One dish doesn't say how many it serves, so it isn't counted." : `${c.no} dishes don't say how many they serve, so they aren't counted.`) : "";
  if (!c.any) return { b: _("السفرة لسه فاضية", "The table is empty"), s: _("قول إنتو كام، وكل طبق تختاره هيتحط هنا.", "Say how many you are, and each dish you pick lands here."), k: "e" };
  if (!c.mains) return { b: _("لسه مفيش طبق رئيسي", "No main dish yet"), s: _(`إنتو ${n}. اختاروا من المشويات أو الصواني.`, `There are ${n} of you. Pick from the grills or the trays.`), k: "e" };
  if (!k) return { b: _("مش مكتوب الأطباق دي بتكفي كام", "These dishes don't say how many they serve"), s: _("شوف الكمية بنفسك أو اسأل المطعم.", "Judge the amount yourself, or ask the place."), k: "e" };
  const sw = fl(c.sweet), x = sw ? " " + _(`والحلو يكفي ${sw}.`, `The sweets serve ${sw}.`) : "";
  if (k >= n) return { b: n === 1 ? _("الأكل يكفيك", "Enough for you") : n === 2 ? _("الأكل يكفيكم إنتو الاتنين", "Enough for both of you") : _(`الأكل يكفيكم إنتو الـ ${n}`, `Enough for all ${n} of you`), s: _(k > n ? `الأطباق الرئيسية تكفي حوالي ${k}.` : "حساب تقريبي على الأطباق الرئيسية.", k > n ? `The main dishes serve about ${k}.` : "An estimate from the main dishes.") + x + no, k: "y" };
  return { b: _(`الأكل يكفي حوالي ${k} من ${n}`, `Enough for about ${k} of ${n}`), s: _(`ناقص أكل ${forN(n - k)} تقريبًا.`, `Short by about ${n - k}.`) + x + no, k: "l" };
};
const covH = () => { const c = covT(); return `<div class="e-cv ${c.k}" data-cov aria-live="polite"><b>${esc(c.b)}</b><span>${esc(c.s)}</span></div>`; };
const stepN = () => `<div class="e-pn" role="group" aria-label="${_("إنتو كام؟", "How many are you?")}"><b>${_("إنتو كام؟", "How many of you?")}</b><span class="e-ps"><button data-a="pn:-1" aria-label="${_("فرد أقل", "One less")}">${ico("minus")}</button><output data-pn>${N()}</output><button data-a="pn:1" aria-label="${_("فرد زيادة", "One more")}">${ico("plus")}</button></span></div>`;

/* ---- the table from above ----
   A rounded table (280 × 212, corners 96) in a 400 × 320 drawing. Chairs stand along its edge, the first ones opposite each other, up to
   20 drawn; the plates take the middle, smaller as they get more (nine places, the last says how many more there are). */
const TB = { x: 60, y: 54, w: 280, h: 212, r: 96 };
const edge = f => {
  const { x, y, w, h, r } = TB, a = w - 2 * r, b = h - 2 * r, q = Math.PI * r / 2, L = 2 * a + 2 * b + 4 * q; let s = ((f % 1) + 1) % 1 * L;
  const arc = (cx, cy, from) => { const g = from + s / r; return [cx + r * Math.cos(g), cy + r * Math.sin(g), g]; }, H = Math.PI / 2;
  if (s <= a / 2) return [x + w / 2 + s, y + h, H]; s -= a / 2;
  if (s <= q) { s = q - s; return arc(x + w - r, y + h - r, 0); } s -= q;
  if (s <= b) return [x + w, y + h - r - s, 0]; s -= b;
  if (s <= q) { s = q - s; return arc(x + w - r, y + r, -H); } s -= q;
  if (s <= a) return [x + w - r - s, y, -H]; s -= a;
  if (s <= q) { s = q - s; return arc(x + r, y + r, -2 * H); } s -= q;
  if (s <= b) return [x, y + r + s, -2 * H]; s -= b;
  if (s <= q) { s = q - s; return arc(x + r, y + h - r, -3 * H); } s -= q;
  return [x + r + s, y + h, H - 4 * H];
};
const seatsN = () => Math.min(20, N());
const seatCss = (i, n) => { const [x, y, g] = edge((i + (n % 2 ? 0 : .5)) / n); return `transform:translate(${x.toFixed(1)}px,${y.toFixed(1)}px) rotate(${(g * 180 / Math.PI - 90).toFixed(1)}deg)`; };
const fedN = () => { const n = N(), k = Math.min(n, fl(cover().main)); return n > 20 ? Math.round(k / n * 20) : k; };
const seatIn = '<path class="e-ch" d="M-13 11h26a4 4 0 0 1 4 4.500c-1 8-7 12.500-17 12.500s-16-4.500-17-12.500a4 4 0 0 1 4-4.500Z"/><circle class="e-sp" cy="-17" r="9.500"/>';
const seats = () => { const n = seatsN(), k = fedN(); return Array.from({ length: n }, (x, i) => `<g class="e-s${i < k ? " on" : ""}" style="${seatCss(i, n)}">${seatIn}</g>`).join(""); };
const SPOT = [[], [[0, 0, 116]], [[-53, 0, 94], [53, 0, 94]], [[-74, 0, 72], [0, 0, 72], [74, 0, 72]], [[-41, -37, 70], [41, -37, 70], [-41, 37, 70], [41, 37, 70]], [[-36, -36, 66], [36, -36, 66], [-70, 33, 62], [0, 36, 66], [70, 33, 62]], [[-66, -34, 60], [0, -34, 60], [66, -34, 60], [-66, 34, 60], [0, 34, 60], [66, 34, 60]], [[-29, -50, 52], [29, -50, 52], [-64, 0, 56], [0, 0, 56], [64, 0, 56], [-29, 50, 52], [29, 50, 52]], [[-54, -50, 48], [0, -52, 50], [54, -50, 48], [-34, 0, 52], [34, 0, 52], [-54, 50, 48], [0, 52, 50], [54, 50, 48]], [[-56, -50, 46], [0, -52, 48], [56, -50, 46], [-68, 0, 50], [0, 0, 50], [68, 0, 50], [-56, 50, 46], [0, 52, 48], [56, 50, 46]]];
const onT = () => { const M = new Map(); C().forEach(l => { const e = M.get(l.id) || { id: l.id, q: 0, im: l.im }; e.q += l.q; M.set(l.id, e); }); const L = [...M.values()]; return L.length > 9 ? [...L.slice(0, 8), { id: "more", q: L.length - 8 }] : L; };
const spotCss = (i, n) => { const [x, y, d] = SPOT[n][i]; return `left:${((200 + x) / 4).toFixed(2)}%;top:${((160 + y) / 3.2).toFixed(2)}%;width:${(d / 4).toFixed(2)}%`; };
const plateIn = o => o.id === "more" ? `<span class="e-mr">+${o.q}</span>` : `<span class="e-pi">${o.im && o.im.p ? im(o.im, "", "", "120px") : DISH()}</span>${o.q > 1 ? `<i class="e-pq">${o.q}</i>` : ""}`;
const plateL = o => o.id === "more" ? _(`و${o.q} أصناف كمان`, `and ${o.q} more`) : `${pnt(P(o.id))}${o.q > 1 ? " × " + o.q : ""}`;
const plates = () => { const L = onT(); return L.map((o, i) => `<button class="e-p" data-id="${o.id}" data-k="${o.q}" data-a="pl:${o.id}" aria-label="${esc(plateL(o))}" style="${spotCss(i, L.length)}">${plateIn(o)}</button>`).join(""); };
const coverIm = () => { const L = LK().hero || {}; return L.img ? L : ((typeof window.slides === "function" ? window.slides() : []).find(x => x.img) || null); };
/* the phone picture first: it is nearly square, like the plate */
const cvImg = h => `<img src="${SH.img}${h.imgM || h.img}" alt="${esc(_(h.title) || "")}" decoding="async" fetchpriority="high">`;
/* k: "h" in the cover (an empty table there holds the place's own picture as the big dish), "s" beside the menu, "c" in the order */
const table = k => { const h = k === "h" && coverIm(); return `<div class="e-tb" data-tb="${k}"><svg viewBox="0 0 400 320" aria-hidden="true"><g class="e-st">${seats()}</g><rect class="e-tt" x="60" y="54" width="280" height="212" rx="96"/><rect class="e-tr" x="69" y="63" width="262" height="194" rx="87"/><g class="e-sb"></g></svg>${h ? `<span class="e-big">${cvImg(h)}</span>` : `<p class="e-emp">${_("حط أول طبق", "Set the first dish")}</p>`}<div class="e-pl">${plates()}</div></div>`; };
/* the table changes in place: chairs move up for a new one, the plates make room, a new dish lands */
const lay = el => {
  const g = el.querySelector(".e-st"), n = seatsN(), k = fedN(), had = g.children.length;
  for (let i = had; i > n; i--) g.lastElementChild.remove();
  for (let i = g.children.length; i < n; i++) { const s = document.createElementNS("http://www.w3.org/2000/svg", "g"); s.innerHTML = seatIn; s.setAttribute("class", "e-s nw"); g.appendChild(s); }
  [...g.children].forEach((s, i) => { s.setAttribute("style", seatCss(i, n)); s.classList.toggle("on", i < k); });
  const b = el.querySelector(".e-pl"), L = onT(), old = new Map([...b.children].map(x => [x.dataset.id, x]));
  L.forEach((o, i) => { const id = String(o.id); let x = old.get(id); old.delete(id); if (!x) { x = document.createElement("button"); x.className = "e-p nw"; x.dataset.id = id; x.dataset.a = "pl:" + id; b.appendChild(x); } x.setAttribute("style", spotCss(i, L.length)); if (x.dataset.k !== String(o.q)) { x.dataset.k = o.q; x.innerHTML = plateIn(o); x.setAttribute("aria-label", plateL(o)); } });
  old.forEach(x => x.remove());
};

/* ---- a dish's small facts ---- */
const HOT = [null, ["حار شوية", "A little spicy"], ["حار", "Spicy"], ["حار نار", "Very spicy"]], TEMP = { h: ["سخن", "Hot"], c: ["ساقع", "Iced"] };
const SUG = [["سادة", "No sugar"], ["ع الريحة", "A little sugar"], ["مظبوط", "Medium sugar"], ["زيادة", "Extra sugar"]];
const sugOn = p => isD(p) && yes(p.x.sug), choose = p => isD(p) && (p.x.temp === "hc" || sugOn(p));
const tags = (p, long) => {
  const L = [], hot = Math.min(3, +p.x.hot || 0), kc = +p.x.kcal || 0, sv = svT(p), tp = isD(p) && p.x.temp;
  if (sv) L.push(`<li class="sv">${PPL()}${sv}</li>`);
  if (tp && long) L.push(`<li>${tp === "hc" ? _("سخن أو ساقع", "Hot or iced") : _(TEMP[tp])}</li>`);
  if (yes(p.x.veg)) L.push(`<li class="v">${ico("leaf")}${_("نباتي", "Vegetarian")}</li>`);
  if (hot) L.push(`<li class="h">${svg(CHI, "chi")}${E(HOT[hot])}</li>`);
  if (long && kc) L.push(`<li>${_(`${num(kc)} سعر حراري`, `${num(kc)} kcal`)}</li>`);
  return L.length ? `<ul class="e-tg">${L.join("")}</ul>` : "";
};
const bdg = p => { const h = badge(p); return /class="bdg (new|best|low)"/.test(h) ? "" : h; };   /* not «جديد» on every dish of a menu typed in one day */

/* ---- what's in the order ---- */
let Q = {}, QV = {}; const count = () => { Q = {}; QV = {}; C().forEach(l => { Q[l.id] = (Q[l.id] || 0) + l.q; QV[l.v] = (QV[l.v] || 0) + l.q; }); };
const inQ = p => Q[p.id] || 0;
const simple = p => !p.o.length && !p.ask.length && !choose(p);
const ctl = p => { const n = inQ(p); return simple(p) && n ? `<span class="e-qc"><button data-a="sm:${p.id}" aria-label="${_("قلّل", "Less")} ${esc(pnt(p))}">${ico(n <= p.mn ? "trash" : "minus")}</button><b>${n}</b><button data-a="sp:${p.id}" aria-label="${_("زوّد", "More")} ${esc(pnt(p))}">${ico("plus")}</button></span>` : `<button class="e-ad" data-a="sp:${p.id}" aria-label="${_("حط على السفرة:", "Put on the table:")} ${esc(pnt(p))}">${n ? `<b>${n}</b>` : ico("plus")}</button>`; };
/* a dish sold by size (a quarter, a half, a kilo): its sizes on the card as a short price list, a press on one puts it on the table */
const bySize = p => p.o.length === 1 && p.o[0].v.length >= 2 && p.o[0].v.length <= 4;
const sizeV = (p, v) => p.vs.find(y => y.vals[0] === v[0]);
const szKey = p => p.vs.map(v => QV[v.id] || 0).join(",");
const szs = p => p.o[0].v.map((v, vi) => { const can = canVal(p, 0, v[0]), x = sizeV(p, v), q = x ? QV[x.id] || 0 : 0; return `<button data-a="sz:${p.id}:${vi}"${can ? "" : " disabled"} class="${q ? "on" : ""}" aria-label="${_("حط على السفرة:", "Put on the table:")} ${esc(pnt(p))}، ${E(v)}${q ? _(`، عندك ${q}`, `, you have ${q}`) : ""}"><span>${E(v)}</span><b>${can && x ? m(x.pr) : `<small>${_("خلص", "Sold out")}</small>`}</b>${can ? (q ? `<i>${q}</i>` : `<i class="p">${ico("plus")}</i>`) : ""}</button>`; }).join("");
/* everything on the page that follows the order, changed in place */
let seen0 = "";
const paint = () => {
  count();
  all("[data-ctl]").forEach(e => { const p = P(e.dataset.ctl), n = p && String(inQ(p)); if (p && e.dataset.k !== n) { e.dataset.k = n; put(e, ctl(p)); } });
  all("[data-szs]").forEach(e => { const p = P(e.dataset.szs), k = p && szKey(p); if (p && e.dataset.k !== k) { e.dataset.k = k; put(e, szs(p)); } });
  all("[data-tb]").forEach(lay); all("[data-pn]").forEach(e => { e.textContent = N(); });
  all("[data-cov]").forEach(e => { const c = covT(), h = `<b>${esc(c.b)}</b><span>${esc(c.s)}</span>`; if (e.innerHTML !== h) { e.innerHTML = h; e.className = "e-cv " + c.k; } });
  const s = $("ezL"); if (s) { const y = s.scrollTop; put(s, list("s")); s.scrollTop = y; }
  const f = $("ms-sale"), k = String(N()); if (f && f.dataset.for !== k) { f.dataset.for = k; f.querySelectorAll(".e-fs").forEach(e => { const p = P(e.dataset.p); e.classList.toggle("fit", p === fitD()); }); }
};

/* ---- the menu's sections, in the order of a meal ---- */
const inC = id => inCat(id).filter(p => !deal(p));
const groups = () => {
  const out = [];
  t.cats.forEach(k => { const subs = k.sub.filter(s => inC(s.id).length); if (subs.length) { const set = new Set(), sl = []; subs.forEach(s => { const l = inC(s.id); l.forEach(p => set.add(p)); sl.push({ id: s.id, n: s.n, d: s.d, l }); }); const rest = inC(k.id).filter(p => !set.has(p)); if (rest.length) out.push({ id: k.id, n: k.n, d: k.d, l: rest }); out.push(...sl); } else { const l = inC(k.id); if (l.length) out.push({ id: k.id, n: k.n, d: k.d, l }); } });
  const seen = new Set(out.flatMap(g => g.l)), rest = t.P.filter(p => !seen.has(p) && !deal(p)); if (rest.length) out.push({ id: "0", n: out.length ? ["أصناف تانية", "More"] : ["المنيو", "Menu"], l: rest });
  return O("meal", true) === false ? out : out.map((g, i) => [g, i]).sort((a, b) => (rankS(a[0]) - rankS(b[0])) || (a[1] - b[1])).map(x => x[0]);
};
const bestL = () => O("best", true) === false ? [] : window.best(40).filter(p => p.av && p.sd > 0 && !deal(p) && course(p) === "main").slice(0, 6);
const deals = () => t.P.filter(deal).sort((a, b) => (b.av - a.av) || ((+a.x.ppl || 99) - (+b.x.ppl || 99)) || (b.sd - a.sd));
/* the set that suits the number: the smallest that's enough, when it isn't far too much */
const fitD = () => { const n = N(), l = deals().filter(p => p.av && +p.x.ppl >= n).sort((a, b) => +a.x.ppl - +b.x.ppl)[0]; return l && +l.x.ppl <= n + 3 ? l : null; };
const saleL = () => window.sale().filter(p => !deal(p));
const tabsOf = () => { const b = bestL(), s = saleL(); return [...(deals().length ? [{ id: "sale", n: ["العزايم", "Feasts"] }] : []), ...(b.length > 2 ? [{ id: "top", n: ["الأكتر طلبًا", "Most ordered"] }] : []), ...groups(), ...(s.length && !deals().length ? [{ id: "sale", n: ["العروض", "Offers"] }] : [])]; };
const bar = cur0 => { const l = tabsOf(); return l.length < 2 ? "" : `<nav class="e-nav" aria-label="${_("أقسام المنيو", "Menu sections")}"><div data-k="tw">${l.map((g, i) => `<a href="${g.id !== "sale" && !CATS[g.id] ? url("home") : url("list", g.id)}" data-a="mt:${g.id}" data-r="${g.id}" aria-current="${cur0 ? g.id === cur0 : i === 0}">${E(g.n)}</a>`).join("")}</div></nav>`; };

/* ---- the cards: a round plate, its name and its price ---- */
const round = (p, sz) => `<span class="e-pi">${p.im[0] ? im(p.im[0], "", "", sz) : DISH()}</span>`;
const card = p => {
  const ex = tx2(p.x.sh), z = p.av && bySize(p);
  return `<article class="e-c${p.av ? "" : " out"}" data-p="${p.id}"><div class="e-cp"><a ${lnk(p)} tabindex="-1" aria-hidden="true">${round(p, "(min-width:1000px) 220px, (min-width:600px) 30vw, 44vw")}</a>${bdg(p)}${p.av && !z ? `<div class="e-cq" data-ctl="${p.id}" data-k="${inQ(p)}">${ctl(p)}</div>` : ""}</div><h3><a ${lnk(p)}>${pn(p)}</a></h3>${rate(p)}${ex ? `<p class="e-ds">${esc(ex)}</p>` : ""}${tags(p)}${!p.av ? `<p class="e-so">${_("خلص النهارده", "Sold out today")}</p>` : z ? `<div class="e-sz" data-szs="${p.id}" data-k="${szKey(p)}">${szs(p)}</div>` : `<p class="e-pr">${pr(p)}</p>`}</article>`;
};
const incL = p => (Array.isArray(p.x.inc) ? p.x.inc : []).map(r => r && typeof r === "object" ? String((S.lang === "en" && r.ie) || r.i || "").trim() : String(r || "").trim()).filter(Boolean);
const incUl = p => { const l = incL(p); return l.length ? `<ul class="e-in" aria-label="${_("العزومة فيها", "The feast has")}">${l.map(x => `<li>${esc(x)}</li>`).join("")}</ul>` : ""; };
/* a feast set: for how many, what's in it, its price and what it saves */
const feast = p => { const sv = p.av && p.old > p.pr ? p.old - p.pr : 0, ex = tx2(p.x.sh); return `<article class="e-fs${p === fitD() ? " fit" : ""}${p.im[0] ? "" : " np"}${p.av ? "" : " out"}" data-p="${p.id}">${p.im[0] ? `<a class="e-fi" ${lnk(p)} tabindex="-1" aria-hidden="true">${round(p, "(min-width:1000px) 260px, 46vw")}</a>` : ""}<div class="e-ft"><h3><a ${lnk(p)}>${pn(p)}</a></h3><p class="e-fit">${_("على قدّكم", "Right for your number")}</p>${incUl(p) || (ex ? `<p class="e-ds">${esc(ex)}</p>` : "")}${+p.x.ppl ? `<p class="e-fp">${PPL()}${_(`تكفي ${+p.x.ppl}`, `Serves ${+p.x.ppl}`)}</p>` : ""}<div class="e-fb"><p class="e-pr">${p.av ? pr(p) : `<span class="e-so">${_("خلصت النهارده", "Sold out today")}</span>`}${sv ? `<small>${_("هتوفّروا ", "You save ")}${mt(sv)}</small>` : ""}</p>${p.av ? `<div data-ctl="${p.id}" data-k="${inQ(p)}">${ctl(p)}</div>` : ""}</div></div></article>`; };
const any = p => deal(p) ? feast(p) : card(p);
const sec = g => { const c = window.cap(g.l, "e" + g.id); return `<section class="e-ms" id="ms-${g.id}"><header><h2>${E(g.n)}</h2>${g.d && _(g.d) ? `<p>${E(g.d)}</p>` : ""}</header><div class="e-g">${c.l.map(card).join("")}</div>${c.b}</section>`; };
const menu = () => {
  const b = bestL(), d = deals(), s = saleL();
  return `<div class="e-m${shut() ? " shut" : ""}" id="menu">${shutNote()}${d.length ? `<section class="e-ms" id="ms-sale" data-for="${N()}"><header><h2>${_("العزايم", "Feasts")}</h2><p>${_("أكلة كاملة بسعر واحد.", "A whole meal at one price.")}</p></header><div class="e-fl">${d.map(feast).join("")}</div></section>` : ""}${b.length > 2 ? `<section class="e-ms" id="ms-top"><header><h2>${_("الأكتر طلبًا", "Most ordered")}</h2></header><div class="e-row" data-k="best">${b.map(p => `<a class="e-b" ${lnk(p)}>${round(p, "120px")}<b>${pn(p)}</b><small>${pr(p)}</small></a>`).join("")}</div></section>` : ""}${groups().map(sec).join("") || `<p class="mutp">${_("المنيو لسه بيتجهّز.", "The menu is being prepared.")}</p>`}${s.length && !d.length ? sec({ id: "sale", n: ["العروض", "Offers"], l: s }) : ""}</div>`;
};
/* the whole menu with its prices on one page (ShopMenu.cs): the same one the QR on the table opens */
const menuA = c => `<a class="${c}" href="${url("menu")}">${ico("rows")}<span>${_("المنيو بالأسعار في صفحة واحدة", "The whole menu with prices, on one page")}</span></a>`;
const hero = () => {
  const L = LK().hero || {}, h = coverIm(), w = h || L, ti = _(w.title || ["", ""]) || _(SH.name), tx = _(w.text || ["", ""]);
  return `<section class="e-h"><div class="e-ht"><h1>${esc(ti)}</h1>${tx ? `<p>${esc(tx)}</p>` : ""}${facts()}<div class="e-ha">${menuA("e-mu")}${CU() ? `<button class="e-mu" data-a="cuo">${ico("pen")}<span>${_("اكتب طلب مخصوص", "Write a custom order")}</span></button>` : ""}</div></div>${h ? `<div class="e-hp" aria-hidden="true">${cvImg(h)}</div>` : ""}<div class="e-hb">${stepN()}${table("h")}${covH()}</div></section>`;
};
const TOP = ["slider", "marquee", "banner", "hot"], OWN = ["cats", "new", "best", "sale", "pick", "budget"], REST = ["look", "text", "ba", "faq", "video", "ugc", "revs", "posts", "trust"];
/* the page: what you pick from, and the table beside it on a wide screen */
const wrap = h => `<div class="e-w"><div class="e-l">${h}</div><aside class="e-side" aria-label="${_("سفرتك", "Your table")}"><div class="e-sh"><h2>${_("سفرتك", "Your table")}</h2>${stepN()}</div>${table("s")}${covH()}<div class="e-sl" id="ezL">${list("s")}</div></aside></div>`;
const off = () => { const hd = document.querySelector("#st .hd"), b = document.querySelector("#st .e-nav"); return (hd ? hd.offsetHeight : 0) + (b ? b.offsetHeight : 0); };
const jump = (id, smooth) => { const e = $("ms-" + id), sc = $("sc"); if (!e || !sc) return; sc.scrollTo({ top: sc.scrollTop + e.getBoundingClientRect().top - sc.getBoundingClientRect().top - off() - 6, behavior: smooth && !still() ? "smooth" : "auto" }); };

/* ---- one dish: its sheet and its page share the same panel ---- */
const NOTE = () => _("ملاحظة: ", "Note: ");
const askT = p => { const v = S.ask[p.id] || {}; return p.ask.map((a, i) => v[i] ? _(a.n) + ": " + (a.k === "pic" ? SH.img + v[i] : String(v[i]).trim()) : "").filter(Boolean).join(" · "); };
const askGap = p => p.ask.findIndex((a, i) => a.req && !String((S.ask[p.id] || {})[i] || "").trim());
const optT = p => { if (!isD(p)) return ""; const L = []; if (p.x.temp === "hc") L.push(_(TEMP[S.ui.tp === "c" ? "c" : "h"])); if (sugOn(p)) L.push(_("السكر: ", "Sugar: ") + _(SUG[S.ui.sg == null ? 2 : S.ui.sg])); return L.join(" · "); };
const reset = p => { if (S.ui.sid === p.id) return; S.ui.sid = p.id; S.ui.sq = p.mn || 1; S.ui.sn = ""; S.ui.tp = "h"; S.ui.sg = 2; const s = sel(p); p.o.forEach((o, i) => { if (!s[i]) { const v = o.v.find(x => canVal(p, i, x[0])); if (v) s[i] = v[0]; } }); };
const sizes = p => p.o.map((o, gi) => { const s = sel(p), one = p.o.length === 1; return `<div class="og" id="og${gi}"><b class="e-gh">${E(o.n)}</b><div class="e-ol">${o.v.map((v, vi) => { const can = canVal(p, gi, v[0]), x = one && sizeV(p, v), k = x ? fl(serves(p, x)) : 0; return `<button data-a="os:${p.id}:${gi}:${vi}" aria-pressed="${s[gi] === v[0]}" class="${can ? "" : "no"}"${can ? "" : ` aria-label="${E(v)} ${_("خلص", "sold out")}"`}><i></i><span>${E(v)}${k && !said(v[0]) ? `<small>${_(`يكفي ${k}`, `Serves ${k}`)}</small>` : ""}</span>${!can ? `<b>${_("خلص", "Sold out")}</b>` : x && p.hi > p.lo ? `<b>${m(x.pr)}</b>` : ""}</button>`; }).join("")}</div><p class="err" id="oe${gi}" role="alert"></p></div>`; }).join("");
const picks = p => {
  if (!isD(p)) return ""; let h = ""; const seg = (ti, l) => `<div class="og"><b class="e-gh">${ti}</b><div class="e-sg">${l}</div></div>`;
  if (p.x.temp === "hc") h += seg(_("سخن ولا ساقع؟", "Hot or iced?"), ["h", "c"].map(k => `<button data-a="tp:${k}" aria-pressed="${(S.ui.tp || "h") === k}">${_(TEMP[k])}</button>`).join(""));
  if (sugOn(p)) { const g = S.ui.sg == null ? 2 : S.ui.sg; h += seg(_("السكر", "Sugar"), SUG.map((x, i) => `<button data-a="sg:${i}" aria-pressed="${g === i}">${E(x)}</button>`).join("")); }
  return h;
};
/* what it means for this table: «إنتو 6: لو هو طبقكم الوحيد خدوا 2» */
const advice = (p, v) => { const k = serves(p, v), n = N(); if (!k || course(p) !== "main" || n < 2) return ""; const need = Math.ceil(n / k - 1e-6); return `<p class="e-av">${PPL()}<span>${need <= 1 ? _(`إنتو ${n}: واحد من ده يكفيكم تقريبًا.`, `There are ${n} of you: one of this is about enough.`) : _(`إنتو ${n}: لو هو طبقكم الوحيد، خدوا حوالي ${need}.`, `There are ${n} of you: as your only dish, take about ${need}.`)}</span></p>`; };
const panel = (p, h) => {
  const s = sel(p), v = varOf(p, s), q = S.ui.sq || p.mn || 1, ex = tx2(p.x.sh), sh = shut();
  return `${h ? `<${h} class="e-nm">${pn(p)}</${h}>` : ""}${h ? rate(p) : ""}${ex ? `<p class="e-ds">${esc(ex)}</p>` : ""}${tags(p, 1)}${deal(p) && incL(p).length ? `<div class="og"><b class="e-gh">${_("العزومة فيها", "The feast has")}</b>${incUl(p)}</div>` : ""}<p class="e-pp">${pr(p, s)}</p>${stockLine(p, v)}${p.av ? `${sizes(p)}${picks(p)}${window.askUI(p)}${advice(p, v)}${O("note", true) !== false ? `<label class="fl e-nt">${_("ملاحظة للمطبخ (اختياري)", "A note for the kitchen (optional)")}<input data-i="sn" id="snI" maxlength="120" placeholder="${_("زي: متقطعة، من غير شطة", "e.g. cut up, no chilli")}" value="${esc(S.ui.sn || "")}"></label>` : ""}<div class="e-hm"><b>${_("العدد", "How many")}</b><span class="stp"><button data-a="sq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${q}</b><button data-a="sq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span></div>${sh ? `<p class="e-no">${ico("clock")}<span>${shutT()}</span></p>` : ""}<div class="e-bu"><button class="cta w" data-a="sadd:${p.id}"${sh ? " disabled" : ""}>${_("حط على السفرة", "Put on the table")} <span>${m((v ? v.pr : p.lo) * q)}</span></button><button class="ic e-hk" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Favourite")}">${ico("heart")}</button></div>` : `<p class="e-so">${_("خلص النهارده", "Sold out today")}</p>`}`;
};
const open = id => { const p = P(id); if (!p) return; need(p); reset(p); sheet(() => `<div class="e-d" data-p="${p.id}">${p.im[0] ? `<div class="e-dp"><span class="e-pi">${im(imOf(p, sel(p)), pnt(p), "", "260px")}</span></div>` : ""}<div class="in">${panel(p, null)}${descr(p)}<a class="lk" href="${url("p", p.id)}" data-a="dpage:${p.id}">${_("صفحة الطبق", "The dish's page")}</a></div></div>`, "bottom", () => pn(p), "e-ov"); };
const addTo = (el, p, sr) => { const c = el && el.closest("[data-p]"), sd = document.querySelector("#st .e-side"); fly(c && c.querySelector("img"), sd && sd.getClientRects().length ? ".e-side .e-tt" : ".e-bar .e-bp", sr || src(p.im[0]), 1); };
/* what the table still needs: dishes that feed about who's missing, then something sweet (the owner's «منتجات مرتبطة» first) */
const fill = () => {
  if (O("pair", true) === false) return null; const c = cover(); if (!c.any) return null; const inn = new Set(C().map(l => l.id)), ok = p => p.av && !inn.has(p.id) && !deal(p), own = [...new Set(C().flatMap(l => (P(l.id) || { rel: [] }).rel))].map(P).filter(p => p && ok(p)), lack = N() - fl(c.main);
  const by = k => [...new Set([...own.filter(p => course(p) === k), ...[...window.best(60), ...t.P].filter(p => ok(p) && course(p) === k)])];
  if (lack > 0 && (c.main || !c.mains)) { const l = by("main").filter(p => serves(p, p.vs[0]) > 0).slice(0, 12).sort((a, b) => Math.abs(serves(a, a.vs[0]) - lack) - Math.abs(serves(b, b.vs[0]) - lack)).slice(0, 4); if (l.length) return { t: c.mains ? _(`ناقص أكل ${forN(lack)}. زوّدوا:`, `Short by about ${lack}. Add:`) : _("اختاروا طبق رئيسي:", "Pick a main dish:"), l }; }
  for (const [k, x] of [["start", ["تبدأوا بإيه؟", "Something to start with?"]], ["sweet", ["وتحلّوا بإيه؟", "And something sweet?"]]]) if (!C().some(l => P(l.id) && course(P(l.id)) === k)) { const l = by(k).slice(0, 4); if (l.length) return { t: _(x), l }; }
  return null;
};
const fillH = () => { const f = fill(); return f ? `<div class="e-fu"><b class="e-gh">${esc(f.t)}</b><div data-k="fill">${f.l.map(p => `<div class="e-q" data-p="${p.id}">${round(p, "56px")}<span><b>${pn(p)}</b><small>${pr(p)}</small></span><button class="e-ad sm" data-a="pq:${p.id}" aria-label="${_("حط على السفرة:", "Put on the table:")} ${esc(pnt(p))}">${ico("plus")}</button></div>`).join("")}</div></div>` : ""; };

/* ---- «طلب مخصوص» (as «قعدة»): the whole menu as one list with how many of each, the customer's own words, and the sum ---- */
const CU = () => O("custom", true) !== false && t.P.some(cuOk);
const CUL = () => _("طلب مخصوص", "Custom order"), XL = () => _("الزيادات: ", "Extras: ");
const hasX = l => /(^| · )(الزيادات|Extras): /.test(l.x || "");
const cuOk = p => p.av && p.vs.some(v => v.can);
const cuGroups = () => { const ds = deals(); return [...(ds.length ? [{ id: "deals", n: ["العزايم", "Feasts"], l: ds }] : []), ...groups()].map(g => ({ id: g.id, n: g.n, l: g.l.filter(cuOk) })).filter(g => g.l.length); };
const cuV = p => { const c = S.ui.cu[p.id], ok = p.vs.filter(v => v.can); return (c && c.v != null && ok.find(v => String(v.id) === String(c.v))) || ok[0]; };
const vName = (p, v) => v.vals.map((x, gi) => window.valN(p, gi, x)).join(" · ");
const cuRow = p => { const c = S.ui.cu[p.id] || { q: 0 }, v = cuV(p), ok = p.vs.filter(x => x.can); return `<div class="e-ct"><b>${pn(p)}</b>${ok.length > 1 ? `<select data-c="cv:${p.id}" aria-label="${_("اختار", "Choose")}: ${esc(pnt(p))}">${ok.map(x => `<option value="${x.id}"${v && x.id === v.id ? " selected" : ""}>${esc(vName(p, x))} · ${esc(mt(x.pr))}</option>`).join("")}</select>` : `<small>${m(v ? v.pr : p.pr)}</small>`}</div><span class="stp"><button data-a="cu:${p.id}:-1" aria-label="${_("قلّل", "Less")}: ${esc(pnt(p))}"${c.q ? "" : " disabled"}>${ico("minus")}</button><b aria-live="polite">${c.q}</b><button data-a="cu:${p.id}:1" aria-label="${_("زوّد", "More")}: ${esc(pnt(p))}">${ico("plus")}</button></span>`; };
const cuSum = () => { let s = 0, n = 0; Object.keys(S.ui.cu).forEach(id => { const p = P(id), c = S.ui.cu[id], v = p && c.q > 0 && cuV(p); if (v) { s += v.pr * c.q; n += c.q; } }); return { s, n }; };
const cuTot = () => { const { s, n } = cuSum(), x = (S.ui.cx || "").trim(), sh = shut(); return `<div class="tot"><span>${_("المجموع", "Total")}</span><b>${m(s)}${x ? ` <small>+ ${_("الزيادات", "the extras")}</small>` : ""}</b></div>${x ? `<p class="e-no lt">${ico("pen")}<span>${_("هيبقى فيه زيادة في السعر على الزيادات اللي كتبتها. المطعم هيقولك المبلغ النهائي قبل ما يجهّز طلبك.", "The extras you wrote will add to the price. The place tells you the final amount before making your order.")}</span></p>` : ""}<button class="cta w" data-a="cuadd"${n && !sh ? "" : " disabled"}>${sh ? shutT() : n ? `${_("حط على السفرة", "Put on the table")} <span>${m(s)}${x ? " +" : ""}</span>` : _("اختار صنف واحد على الأقل", "Choose at least one item")}</button>`; };
const cuSheet = () => `<div class="in e-cu">${shutNote()}<p class="mutp">${_("اختار بالعدد من المنيو كله، واكتب تحت أي زيادات أو طريقة تجهيز.", "Pick how many of anything on the menu, and write any extras or how you want it below.")}</p>${cuGroups().map(g => `<section><h3>${E(g.n)}</h3>${g.l.map(p => `<div class="e-cr${(S.ui.cu[p.id] || {}).q ? " on" : ""}" id="cr${p.id}">${cuRow(p)}</div>`).join("")}</section>`).join("")}<label class="fl">${_("الزيادات والطلبات الخاصة (اختياري)", "Extras and special requests (optional)")}<textarea data-i="cx" id="cuX" maxlength="300" rows="3" placeholder="${_("زي: طحينة زيادة، الضلوع مستوية قوي، الأكل الساعة 8", "e.g. extra tahini, the ribs well done, dinner at 8")}">${esc(S.ui.cx || "")}</textarea></label><div class="e-cs" id="cuT">${cuTot()}</div></div>`;
const upCu = id => { const e = $("cr" + id), p = P(id); if (e && p) { put(e, cuRow(p)); e.classList.toggle("on", !!(S.ui.cu[id] || {}).q); } const tt = $("cuT"); if (tt) tt.innerHTML = cuTot(); };

/* ---- the order: the table, then what's on it ---- */
const noteOf = l => (l.x || "").split(" · ").find(x => x.startsWith(NOTE())) || "";
const noteUI = (l, w) => { if (O("note", true) === false) return ""; const n = noteOf(l).slice(NOTE().length), id = "neI" + w; return S.ui.fe === w + l.k ? `<form class="e-ne" data-s="ne:${l.i}:${w}"><input id="${id}" maxlength="120" value="${esc(n)}" placeholder="${_("زي: متقطعة", "e.g. cut up")}" aria-label="${_("ملاحظة للمطبخ", "A note for the kitchen")}"><button class="gho sm">${_("حفظ", "Save")}</button></form>` : `<button class="e-n0" data-a="ne:${l.i}:${w}" aria-label="${_("ملاحظة للمطبخ", "A note for the kitchen")}${n ? ": " + esc(n) : ""}">${ico("pen")}${n ? `<span>${esc(n)}</span>` : _("ملاحظة", "Note")}</button>`; };
const setNote = (i, txt) => { txt = String(txt || "").trim().slice(0, 120); const L = C().map(l => { if (l.i !== +i) return l; const rest = (l.x || "").split(" · ").filter(x => x && !x.startsWith(NOTE())); return { ...l, x: [...rest, ...(txt ? [NOTE() + txt] : [])].join(" · ") }; }), out = []; L.forEach(l => { const k = l.v + "|" + l.x + "|" + (l.g || ""), e = out.find(z => z.k === k); if (e) e.q += l.q; else out.push({ k, v: l.v, q: l.q, x: l.x || "", g: l.g || "" }); }); S.ui.fe = null; setCart(out.map(l => ({ v: l.v, q: l.q, x: l.x, g: l.g }))); };
const line = (l, w) => { const p = P(l.id), o = (l.o || []).map(x => _(x)).filter(Boolean), rest = (l.x || "").split(" · ").filter(x => x && !x.startsWith(NOTE())), k = fl(serves(p, V(l.v)) * l.q); return `<li class="e-li l${l.id}${l.err ? " bad" : ""}"><span class="e-pi">${l.im && l.im.p ? im(l.im, "", "", "60px") : DISH()}</span><div><div class="e-lr"><b>${pn(p)}</b><span>${l.old > l.pr ? `<s>${m(l.old * l.q)}</s> ` : ""}${m(l.pr * l.q)}</span></div>${o.length || rest.length || k ? `<small>${esc([...o, ...rest, k ? _(`يكفي ${k}`, `serves ${k}`) : ""].filter(Boolean).join(_("، ", ", ")))}</small>` : ""}${l.err ? `<p class="err">${errT(l.err)}</p>` : ""}<div class="e-lq">${step(l.i, l)}${noteUI(l, w)}<button class="ic" data-a="rm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("trash")}</button></div></div></li>`; };
/* w: "s" beside the menu, "c" in its own sheet */
const list = w => {
  const L = C(), b = bill(), mn = b.stop === "min" ? b.min : 0, sh = shut(), d = fitD();
  if (!L.length) return d ? `<button class="e-sg0" data-a="${w === "c" ? "pq" : "sp"}:${d.id}"${sh ? " disabled" : ""}>${round(d, "64px")}<span><b>${pn(d)}</b><small>${pr(d)}</small></span>${ico("plus")}</button>${w === "c" ? `<button class="gho w" data-a="close">${_("شوف المنيو", "See the menu")}</button>` : ""}` : w === "c" ? `<button class="cta w" data-a="close">${_("شوف المنيو", "See the menu")}</button>` : "";
  return `${sh || late() ? shutNote() : ""}<ul class="e-ol2">${L.map(l => line(l, w)).join("")}</ul>${L.some(hasX) ? `<p class="e-no lt">${ico("pen")}<span>${_("طلبك المخصوص فيه زيادات: سعرها بيتضاف لما المطعم يأكد معاك.", "Your custom order has extras: their price is added once the place confirms it with you.")}</span></p>` : ""}${fillH()}${w === "c" ? upBox(2) : ""}<div class="e-tl">${window.freeBar()}${b.offs.map(o => `<div class="tot dsc"><span>${E(o.n)}</span><b>−${m(o.a)}</b></div>`).join("")}${mn ? `<p class="err">${_(`أقل طلب ${mt(mn)}، ضيف ${mt(Math.max(0, mn - b.s))} كمان`, `The minimum order is ${mt(mn)}: add ${mt(Math.max(0, mn - b.s))} more`)}</p>` : ""}<button class="cta w" data-a="bagco"${mn || sh ? " disabled" : ""}>${sh ? shutT() : `${_("كمّل الطلب", "Checkout")} <span>${m(b.tot)}</span>`}</button><p class="e-dl">${_("التوصيل بيتحسب في الخطوة الجاية.", "Delivery is worked out in the next step.")}</p>${window.waCart()}</div>`;
};
const order = () => `<div class="in e-o"><div class="e-ot">${stepN()}${table("c")}${covH()}</div>${list("c")}</div>`;
const bbar = () => { const n = cn(), L = onT().filter(o => o.id !== "more").slice(-3), c = covT(); return `<div class="e-bar${SH.chat && SH.chat.on ? " ch" : ""}" data-bagbar ${n ? "" : "hidden"}><button data-a="cart" aria-label="${_("افتح سفرتك", "Open your table")}، ${n}"><span class="e-bp">${L.map(o => `<span class="e-pi">${o.im && o.im.p ? im(o.im, "", "", "40px") : DISH()}</span>`).join("")}</span><span class="e-bt"><b>${_("سفرتك", "Your table")}</b><small>${esc(c.k === "e" ? _(`${n} على السفرة`, `${n} on the table`) : c.b)}</small></span><b>${m(sub())}</b></button></div>`; };
/* the table beside the menu ends at the window, also while a bar above the header pushes it down */
const fitSide = () => { const e = document.querySelector("#st .e-side"), sc = $("sc"); if (!e || !sc || !e.getClientRects().length) return; const b = sc.getBoundingClientRect(), hd = document.querySelector("#st .hd"), h = Math.round(b.bottom - Math.max(e.getBoundingClientRect().top, b.top + (hd ? hd.offsetHeight : 0))); if (h > 200 && e.offsetHeight !== h) e.style.height = h + "px"; };
addEventListener("resize", fitSide);
const menuF = () => `<div class="e-mf">${menuA("e-mu")}</div>`;
let tm = 0, lastK = "";
Object.assign(t, {
  init() { let n = +ls.get("ss-ez-n", 0) || 0; if (!n) n = +O("guests", 4) || 4; Object.assign(S.ui, { n: Math.max(1, Math.min(50, n)), sq: 1, sn: "", sid: null, fe: null, lj: null, pin: null, tp: "h", sg: 2, cu: {}, cx: "" }); },
  hd: () => `<header class="hd"><div class="e-hd">${S.view === "home" ? hb.menu() : hb.back()}${brand("wm")}<span class="e-sp"></span><a class="e-hl" href="${url("menu")}">${_("المنيو", "Menu")}</a>${hb.search()}${hb.lang()}${hb.theme()}${hb.bag("bag")}</div></header>`,
  home: () => { count(); return wrap(`${hero()}${secs([...OWN, ...REST])}${bar()}${menu()}${secs([...OWN, ...TOP]).slice(campaign().length)}${revSec()}`); },
  /* a category or the offers: the whole menu, opened at that section */
  list: a => { count(); const at = a === "sale" || (CATS[a] && groups().some(g => g.id === a)) ? a : null; return wrap(`<div class="e-lh"><h1>${a && CATS[a] ? E(CATS[a].n) : a === "sale" ? _("العزايم والعروض", "Feasts and offers") : _("المنيو", "Menu")}</h1>${facts()}</div>${bar(at)}${menu()}`); },
  pdp: p => {
    count(); reset(p); const s = sel(p), f = imOf(p, s), ims = [f, ...p.im.filter(x => !f || x.p !== f.p)].filter(Boolean), own = p.rel.map(P).filter(x => x && x.av), k = course(p) === "main" ? ["start", "side"] : ["main"], more = (own.length ? own : [...window.best(60), ...t.P].filter(x => x.av && x !== p && !deal(x) && k.includes(course(x)))), l = [...new Set(more)].slice(0, 6);
    return wrap(`${crumbs(p)}<div class="e-pd"><div class="e-pv">${ims.length ? `<button class="e-pi" data-a="zoom:${p.id}:0" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(ims[0], pnt(p), "", "(min-width:820px) 40vw, 90vw")}</button>${ims.length > 1 ? `<div class="e-th">${ims.slice(1, 5).map((x, i) => `<button class="e-pi" data-a="zoom:${p.id}:${i + 1}" aria-label="${_("صورة", "Picture")} ${i + 2}">${im(x, "", "", "80px")}</button>`).join("")}</div>` : ""}` : `<span class="e-pi">${DISH()}</span>`}</div><div class="e-pb">${panel(p, "h1")}${waBuy(p)}${descr(p)}${specs(p)}<div class="shr">${share(p)}</div></div></div>${revBox(p)}${l.length && O("pair", true) !== false ? `<section class="e-ms e-m"><header><h2>${_("كمّل السفرة", "Complete the table")}</h2></header><div class="e-g">${l.map(card).join("")}</div></section>` : ""}`);
  },
  co: () => shut() ? `<div class="okp"><p class="e-oe">${ico("clock")}</p><h1>${shutT()}</h1><p class="mutp">${_("سفرتك محفوظة. كمّل الطلب أول ما نفتح.", "Your table is kept. Finish the order once we open.")}</p><button class="cta" data-a="go:home">${_("رجوع للمنيو", "Back to the menu")}</button></div>` : (late() ? `<div class="wrapk">${shutNote()}</div>` : "") + window.checkout(),
  ft0: v => (v === "co" || v === "ok" || v === "cart" ? "" : menuF() + bbar()) + foot(),
  cartS: () => { setTimeout(() => document.querySelectorAll("#ovl [data-tb]").forEach(lay)); return order(); }, cartSide: "end", cartTitle: ["سفرتك", "Your table"],
  bagbar: () => { setTimeout(paint); return bbar(); },
  after: v => {
    const hd = document.querySelector("#st .hd"); if (hd) $("st").style.setProperty("--hh", hd.offsetHeight + "px");
    if (v === "list" && S.arg && S.ui.lj !== S.arg) { S.ui.lj = S.arg; const a = CATS[S.arg] || S.arg === "sale" ? S.arg : null; if (a) { S.ui.pin = a; S.ui.pinT = Date.now(); setTimeout(() => { jump(a); t.onS(); }, 0); } }
    if (v !== "list") S.ui.lj = null; t.onS();
    if (!tm) { lastK = stKey(); tm = setInterval(() => { const k = stKey(); if (k !== lastK) { lastK = k; if (!sheetOpen()) R(true); } }, 60000); }
  },
  got: p => { if (S.ui.sid === p.id && sheetOpen() && document.querySelector("#ovl .e-d")) RS(); },
  /* the tab of the section on screen */
  onS: () => {
    fitSide();
    const L = all(".e-nav [data-r]"); if (!L.length) return; const sc = $("sc"), ln = sc.getBoundingClientRect().top + off() + 24;
    let c = L[0].dataset.r; L.forEach(b => { const e = $("ms-" + b.dataset.r); if (e && e.getBoundingClientRect().top <= ln) c = b.dataset.r; });
    const pin = S.ui.pin && $("ms-" + S.ui.pin); if (pin) { const r = pin.getBoundingClientRect(); if (Date.now() - S.ui.pinT < 1500 || (r.top < sc.getBoundingClientRect().bottom - 60 && r.bottom > ln)) c = S.ui.pin; else S.ui.pin = null; }
    L.forEach(b => { const on = b.dataset.r === c; if ((b.getAttribute("aria-current") === "true") !== on) { b.setAttribute("aria-current", on); if (on) { const w = b.parentNode, r = b.getBoundingClientRect(), q = w.getBoundingClientRect(); w.scrollBy({ left: r.left - q.left - (q.width - r.width) / 2, behavior: still() ? "auto" : "smooth" }); } } });
  },
  sub: { ne: (f, i, w) => setNote(i, ($("neI" + (w || "c")) || {}).value) },
  inp: { sn: v => { S.ui.sn = v; }, cx: v => { S.ui.cx = String(v || "").slice(0, 300); const e = $("cuT"); if (e) e.innerHTML = cuTot(); } },
  chg: { cv: (v, id) => { const p = P(id); if (!p) return; (S.ui.cu[id] || (S.ui.cu[id] = { q: 0 })).v = v; upCu(id); } },
  act: {
    /* how many people: the chairs, the line and the set that suits them */
    pn: d => { const n = Math.max(1, Math.min(50, N() + (+d || 0))); if (n === N()) return; S.ui.n = n; ls.set("ss-ez-n", n); if (sheetOpen() && document.querySelector("#ovl .e-d")) RS(); if (sheetOpen() && document.querySelector("#ovl .e-o")) { const o = document.querySelector("#ovl .e-o"), tb = o.querySelector(".e-ot"); while (tb.nextSibling) tb.nextSibling.remove(); tb.insertAdjacentHTML("afterend", list("c")); } const b = document.querySelector("#st [data-bagbar]"); if (b) b.outerHTML = bbar(); paint(); },
    /* a plate: its line in the order */
    pl: id => { const s = document.querySelector("#st .e-side"), w = s && s.getClientRects().length; if (!sheetOpen() && !w) A.cart(); if (id !== "more") HL((w && !sheetOpen() ? ".e-side " : "") + ".l" + id); },
    sp: (id, el) => { const p = P(id); if (!p || !p.av) return; if (shut()) return toast(shutT()); if (!simple(p)) return open(id); const v = varOf(p, sel(p)) || p.vs[0]; if (!v) return open(id); const l = C().find(x => x.v === v.id && !x.x); if (l) A.q(l.i, 1); else { if (!addV(v.id, p.mn)) return; addTo(el, p); } },
    sm: id => { const p = P(id), l = [...C()].reverse().find(x => x.id === String(id)); if (l) A.q(l.i, l.q <= p.mn ? -l.q : -1); },
    sz: (id, vi, el) => {
      const p = P(id); if (!p || !p.av || !bySize(p)) return; if (shut()) return toast(shutT()); const v = p.o[0].v[+vi]; if (!v) return;
      const x = sizeV(p, v); if (!x || !canVal(p, 0, v[0])) return toast(_("ده خلص. اختار غيره.", "That one is sold out. Pick another."));
      if (p.ask.length || choose(p)) { S.ui.sid = null; reset(p); sel(p)[0] = v[0]; return open(id); }
      const l = C().find(y => y.v === x.id && !y.x); if (l) A.q(l.i, 1); else { if (!addV(x.id, p.mn)) return; addTo(el, p); }
    },
    /* a suggestion in the order: straight in when there's nothing to choose, else its own sheet */
    pq: (id, el) => { const p = P(id); if (!p || !p.av) return; if (shut()) return toast(shutT()); if (!simple(p)) { if (sheetOpen()) closeS(true); return open(id); } const v = varOf(p, sel(p)) || p.vs[0]; if (!v || !addV(v.id, p.mn)) return; if (!sheetOpen()) addTo(el, p); },
    cuo: () => { if (!CU()) return; if (shut()) toast(shutT()); closeS(true); sheet(cuSheet, "bottom", () => CUL(), "e-ov"); },
    cu: (id, d) => { const p = P(id); if (!p || !cuOk(p)) return; const c = S.ui.cu[id] || (S.ui.cu[id] = { q: 0 }); let n = c.q + (+d || 0); if (+d > 0 && n < (p.mn || 1)) n = p.mn || 1; if (+d < 0 && n < (p.mn || 1)) n = 0; if (p.mx && n > p.mx) n = p.mx; c.q = Math.max(0, Math.min(50, n)); upCu(id); },
    cuadd: () => {
      if (shut()) return toast(shutT()); const L = Object.keys(S.ui.cu).map(id => ({ p: P(id), c: S.ui.cu[id] })).filter(o => o.p && o.c.q > 0 && cuOk(o.p) && cuV(o.p)); if (!L.length) return;
      const x = (S.ui.cx || "").trim().slice(0, 300); let ok = 0; L.forEach(o => { if (addV(cuV(o.p).id, o.c.q, [CUL(), !ok && x ? XL() + x : ""].filter(Boolean).join(" · "))) ok++; }); if (!ok) return;
      S.ui.cu = {}; S.ui.cx = ""; closeS(); toast(_("طلبك المخصوص اتحط على السفرة", "Your custom order is on the table"), _("شوف السفرة", "See the table"), "cart");
    },
    tp: k => { S.ui.tp = k === "c" ? "c" : "h"; re(); },
    sg: i => { S.ui.sg = Math.max(0, Math.min(3, +i || 0)); re(); },
    sq: d => { const p = P(S.ui.sid); if (!p) return; const v = varOf(p, sel(p)); let n = Math.max(p.mn || 1, (S.ui.sq || 1) + +d); if (v && v.st != null && p.om !== "order" && n > v.st) { n = Math.max(1, v.st); toast(_(`المتاح ${v.st} بس`, `Only ${v.st} left`)); } if (p.mx && n > p.mx) n = p.mx; if (n > 50) n = 50; S.ui.sq = n; re(); },
    sadd: (id, el) => {
      const p = P(id); if (shut()) return toast(shutT()); const g = askGap(p);
      document.querySelectorAll("[id^=ake]").forEach(e => { e.textContent = ""; });
      if (g >= 0) { const e = document.querySelector(`#ovl #ake${p.id}_${g}`) || $(`ake${p.id}_${g}`); if (e) e.textContent = p.ask[g].k === "pic" ? _("ابعت الصورة الأول", "Add the picture first") : _("اكتب دي الأول", "Fill this in first"); HL(`#ak${p.id}_${g}`); return; }
      const note = (S.ui.sn || "").trim().slice(0, 120), x = [optT(p), askT(p), note ? NOTE() + note : ""].filter(Boolean).join(" · "), w = el.closest(".e-d");
      const k = buy(p, { q: S.ui.sq || p.mn || 1, x, quiet: 1, from: w ? null : document.querySelector("#st .e-pv img") }); if (!k) return;
      S.ask[p.id] = {}; S.ui.sid = null; if (w) closeS(); else { reset(p); R(true); }
      const sd = document.querySelector("#st .e-side"); if (!(sd && sd.getClientRects().length)) toast(_("اتحط على السفرة", "It's on the table"), _("شوف السفرة", "See the table"), "cart");
    },
    mt: id => { if (S.view !== "home" && S.view !== "list") return A.go("home"); S.ui.pin = id; S.ui.pinT = Date.now(); jump(id, 1); t.onS(); },
    ne: (i, w) => { const l = C().find(x => x.i === +i); S.ui.fe = l ? w + l.k : null; if (w === "c") RS(); else { const s = $("ezL"); if (s) { const y = s.scrollTop; s.innerHTML = list("s"); s.scrollTop = y; } } const e = $("neI" + w); if (e) e.focus(); },
    dpage: id => { closeS(true); A.go("p", id); },
    quick: id => open(id), add: (id, el) => t.act.sp(id, el),
    go: (v, a) => { if (typeof a === "object") a = null; if (v === "p" && a && (S.view === "home" || S.view === "list")) return open(a); A.go(v, a); }
  }
});
})();
