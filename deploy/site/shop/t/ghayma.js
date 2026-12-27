/* غيمة: a shop for soft clothes to wear at home: pyjamas, hoodies and sweatshirts, joggers and wide trousers, robes, socks and slippers, for
   the whole family. By day the page is a pale sky with white clouds for cards and a night-blue ink; by night it is the night sky and the
   buttons turn the colour of the moon. One rounded heavy face (Alan Sans) for everything. Each section of the shop keeps one soft colour
   (butter, blush, mint, lilac, peach) wherever it shows: its card in the coloured section cards, its pill, the frames of its pieces. The one
   bold thing is the pile in the hero: the owner's picture and two of his pieces as tilted cards on a cloud, dropping softly onto the pile
   once a visit. Then: the sections as coloured cards (one big with its picture, four small); up to three offer cards from the shop's real
   offers with «انسخ الكود»; «نسّق طقمك»: a row of tops and a row of bottoms, the two picked beside a summary with «+ ضيف» for each, at the
   set's price only when the owner made the pair a «بكدج» offer (else their sum); «لاقي إحساسك»: the pieces with the sections as pills;
   «ناعم قد إيه؟»: four tiles (the owner's lines, else how many pieces are warm, light, brushed inside… from the pieces themselves);
   by price in three ranges cut from the shop's prices; questions and answers. Nothing here states a fact the owner didn't write or the
   shop's data doesn't show. */
(() => {
const t = T.ghayma = {
  id: "ghayma",
  f: "family=Alan+Sans:wght@400;500;600;700;800;900",
  fd: ["'Alan Sans',Tahoma,sans-serif", "'Alan Sans',Arial,sans-serif"],
  ft: ["'Alan Sans',Tahoma,sans-serif", "'Alan Sans',Arial,sans-serif"],
  tk: {
    light: { bg: "#dfe8f4", bg2: "#d3deef", fg: "#1f2552", mut: "#4c5478", line: "#c9d5e6", line2: "#a9b8cf", card: "#ffffff", ac: "#1f2552", on: "#ffffff", ok: "#2e6b4f", sl: "#b02a55", slf: "#ffffff", hl: "#f5dc85", hlf: "#1f2552", p1: "#f7e5a6", p2: "#f6d4d2", p3: "#cfe8dc", p4: "#dfd9f4", p5: "#fcdcc5", pf: "#1f2552", cl: "#ffffff", dk: "#1f2552", dkf: "#eef1fb", dkm: "#b9c1de", hd: "#ffffff", hdf: "#1f2552", shc: "31,37,82", r: "18px", rl: "28px", rb: "999px" },
    dark: { bg: "#121833", bg2: "#19214a", fg: "#edf0fa", mut: "#a7b0d2", line: "#2a3463", line2: "#3d4980", card: "#1c2550", ac: "#f2d98b", on: "#1b2048", ok: "#8fd3b0", sl: "#ff8fb0", slf: "#2a0f1c", hl: "#f2d98b", hlf: "#1b2048", p1: "#3a3421", p2: "#3d2638", p3: "#1c3734", p4: "#2b2853", p5: "#3d2c22", pf: "#edf0fa", cl: "#202a58", dk: "#0b1028", dkf: "#e9ecf8", dkm: "#9aa3c8", hd: "#1a2147", hdf: "#edf0fa", shc: "0,0,0", r: "18px", rl: "28px", rb: "999px" }
  },
  acMin: { light: 3, dark: 3 },
  sw: ["#1f2552", "#dfe8f4", "#f5dc85", "#f6d4d2"],
  usesSlides: true
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), Q = (s, r) => (r || document).querySelector(s), QA = (s, r) => [...(r || document).querySelectorAll(s)];
const has2 = v => !!(v && (Array.isArray(v) ? (v[0] || v[1]) : v));
const O = (k, d) => { const v = (LK().opts || {})["ghayma." + k]; return v == null || v === "" || (Array.isArray(v) && !v.length) || (Array.isArray(v) && typeof v[0] !== "object" && !has2(v)) ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const X = p => p.x || {};
const arr = v => Array.isArray(v) ? v : v == null || v === "" ? [] : [v];
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const ll = (id, cls, h) => `<a class="${cls || ""}" href="${url("list", id)}" data-a="go:list:${id}">${h}</a>`;
const sv = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const nP = n => S.lang === "en" ? `${num(n)} ${n === 1 ? "piece" : "pieces"}` : n === 1 ? "قطعة واحدة" : n === 2 ? "قطعتين" : n <= 10 ? `${num(n)} قطع` : `${num(n)} قطعة`;
const nD = n => S.lang === "en" ? `${num(n)} ${n === 1 ? "day" : "days"}` : n === 1 ? "يوم واحد" : n === 2 ? "يومين" : n <= 10 ? `${num(n)} أيام` : `${num(n)} يوم`;
const digits = s => String(s == null ? "" : s).replace(/[٠-٩]/g, d => "٠١٢٣٤٥٦٧٨٩".indexOf(d)).replace(/٫/g, ".");
const rowsOf = (k, cols) => (Array.isArray(O(k, [])) ? O(k, []) : []).filter(r => r && typeof r === "object" && cols.some(c => String(r[c] || "").trim()));
const rowT = (r, a, e) => esc(S.lang === "en" && String(r[e] || "").trim() ? r[e] : r[a] || r[e] || "");
/* icons the engine doesn't have (line drawings like the rest) */
const IC = {
  cloud: '<path d="M7 18.5h10.5a4 4 0 0 0 .6-7.95A6 6 0 0 0 6.6 9.6 4.5 4.5 0 0 0 7 18.5Z"/>',
  thermo: '<path d="M10 14.5V5a2 2 0 0 1 4 0v9.5a4 4 0 1 1-4 0Z"/><path d="M12 9v7"/>',
  feather: '<path d="M19.5 4.5C12 4.5 7.5 9 7.5 15v5"/><path d="M7.5 15c4.5 0 8.5-2.2 10.5-6.5"/><path d="M7.5 11c3 0 6.2-1 8.5-3.2"/>',
  waves: '<path d="M3.5 7.5c2-2.4 4-2.4 6 0s4 2.4 6 0 3.4-2.4 5 0"/><path d="M3.5 12c2-2.4 4-2.4 6 0s4 2.4 6 0 3.4-2.4 5 0"/><path d="M3.5 16.5c2-2.4 4-2.4 6 0s4 2.4 6 0 3.4-2.4 5 0"/>',
  stretch: '<path d="M3 12h18"/><path d="m6.5 8.5-3.5 3.5 3.5 3.5M17.5 8.5l3.5 3.5-3.5 3.5"/><path d="M9 7.5v9M15 7.5v9"/>',
  wind: '<path d="M3 9h11a3 3 0 1 0-3-3"/><path d="M3 15h15a3 3 0 1 1-3 3"/><path d="M3 12h7"/>',
  noiron: '<path d="M3 17h17v-3a5 5 0 0 0-5-5H9"/><path d="M3 17c0-3.5 2.2-6.4 5.5-7.6"/><path d="M4 4.5 20 20"/>',
  keep: '<rect x="7" y="7" width="10" height="10" rx="2.5"/><path d="M4 4l2.5 2.5M20 4l-2.5 2.5M4 20l2.5-2.5M20 20l-2.5-2.5"/>',
  top: '<path d="M8.5 4c0 2 1.6 3.4 3.5 3.4S15.5 6 15.5 4"/><path d="M8.5 4 4 6.8l1.6 4.4 1.9-.9V20h9v-9.7l1.9.9L20 6.8 15.5 4"/>',
  bottom: '<path d="M7 3.5h10l1 17h-4.2L12 10l-1.8 10.5H6z"/><path d="M7.2 7h9.6"/>',
  sock: '<path d="M9 3.5h6V12l2.8 2.8a3 3 0 0 1-3.9 4.6l-5-3.8A3 3 0 0 1 7.8 13V3.5"/><path d="M8.6 7.5h6.4"/>',
  set: '<path d="M8 3h8l3 4-3 2v4H8V9L5 7z"/><path d="M8 13h8l1 8h-4l-1-5-1 5H7z"/>',
  hanger: '<path d="M12 7a2 2 0 1 1 2-2c0 1-1 1.6-2 2.3V9"/><path d="M12 9 3 16.5a1 1 0 0 0 .6 1.8h16.8a1 1 0 0 0 .6-1.8z"/>',
  filt: '<path d="M4 5h16l-6 7.5V19l-4 1.5v-8Z"/>',
  sort: '<path d="M7 4v16M3.5 16.5 7 20l3.5-3.5M17 20V4M13.5 7.5 17 4l3.5 3.5"/>',
  grid2: '<rect x="4" y="4" width="7" height="16" rx="2.5"/><rect x="13" y="4" width="7" height="16" rx="2.5"/>',
  grid3: '<rect x="3" y="5" width="5" height="14" rx="2"/><rect x="9.5" y="5" width="5" height="14" rx="2"/><rect x="16" y="5" width="5" height="14" rx="2"/>',
  grid4: '<rect x="3" y="3" width="8" height="8" rx="2.5"/><rect x="13" y="3" width="8" height="8" rx="2.5"/><rect x="3" y="13" width="8" height="8" rx="2.5"/><rect x="13" y="13" width="8" height="8" rx="2.5"/>',
  home: '<path d="M4 11 12 4l8 7v9H4z"/><path d="M10 20v-5h4v5"/>',
  cats: '<rect x="4" y="4" width="7" height="7" rx="2.5"/><rect x="13" y="4" width="7" height="7" rx="2.5"/><rect x="4" y="13" width="7" height="7" rx="2.5"/><rect x="13" y="13" width="7" height="7" rx="2.5"/>',
  mail: '<rect x="3.5" y="5.5" width="17" height="13" rx="2.5"/><path d="m4 6.5 8 6 8-6"/>',
  swap: '<path d="M4 8h13l-3-3M20 16H7l3 3"/>'
};
const ic = (k, c) => IC[k] ? sv(IC[k], c) : ico(k, c);
const on = k => { const l = LK().sections || []; return !l.length || l.some(s => s.t === k && s.on !== false); };

/* ---- what the template knows: the fabric, how a piece feels, which part of a set it is ---- */
const MAT = [["cot", "قطن", "Cotton"], ["fleece", "فليس", "Fleece"], ["jersey", "جيرسيه", "Jersey"], ["kastor", "كستور", "Flannel"], ["modal", "مودال", "Modal"], ["satin", "ساتان", "Satin"], ["velour", "قطيفة", "Velour"], ["terry", "قطن فوطة", "Terry cotton"], ["knit", "تريكو", "Knit"], ["wool", "صوف", "Wool"], ["mix", "خامات مخلوطة", "Blend"]];
const FEEL = [["warm", "دافي", "Warm", "thermo"], ["light", "خفيف", "Light", "feather"], ["brushed", "مبطّن ناعم من جوه", "Brushed inside", "waves"], ["stretch", "مطاط ومريح", "Stretchy", "stretch"], ["breath", "بيهوّي", "Breathable", "wind"], ["easy", "مش محتاج كوي", "No ironing", "noiron"], ["preshr", "مابيكِشّش", "Won't shrink", "keep"]];
const matOf = p => arr(X(p).mat).filter(k => MAT.some(x => x[0] === k));
const matN = k => { const x = MAT.find(y => y[0] === k); return x ? _(x[1], x[2]) : ""; };
const feelOf = p => arr(X(p).feel).filter(k => FEEL.some(x => x[0] === k));
const feelX = k => FEEL.find(y => y[0] === k) || ["", "", "", "cloud"];
const feelN = k => { const x = feelX(k); return x[0] ? _(x[1], x[2]) : ""; };
const compOf = p => tx2(X(p).comp).trim();
const BOT = /بنطلون|بناطيل|بنطلونات|جوجر|جوجرز|شورت|سروال|ترينج تحت|trouser|pant|jogger|short|bottom/i;
const TOP = /هودي|هوديز|سويت|سويتشيرت|سويت شيرت|تيشيرت|تي شيرت|بلوزة|بلوزات|توب|كارديجان|جاكيت|بلوفر|hoodie|sweat|tee|t-shirt|shirt|top|cardigan|jacket|pullover/i;
const ONE = /بيجامة|بيجامات|طقم|أطقم|روب|روبات|جلابية|عباية|pajama|pyjama|set|robe|gown/i;
const ACC = /شراب|شرابات|شبشب|شباشب|طاقية|كوفية|ماسك|جوانتي|sock|slipper|hat|beanie|mask|scarf/i;
const catTxt = p => { const c = CATS[p.c] || CATS[p.top] || { n: ["", ""] }; return norm(_(c.n) + " " + (c.n || []).join(" ")); };
/* a piece's part: the owner's choice, else its name, else its section's name */
const partOf = p => { const k = X(p).part; if (k) return k; const n = norm(pnt(p) + " " + (p.n || []).join(" ")); for (const s of [n, catTxt(p)]) { if (BOT.test(s)) return "bottom"; if (TOP.test(s)) return "top"; if (ACC.test(s)) return "acc"; if (ONE.test(s)) return "one"; } return ""; };
const isTop = p => { const k = partOf(p); return k === "top" || k === "outer"; };
const isBot = p => partOf(p) === "bottom";
const sizeI = p => { const i = p.o.findIndex(o => !window.isColor(o) && /مقاس|size/i.test(o.n.join(" "))); return i >= 0 ? i : p.o.length === 1 && !window.isColor(p.o[0]) ? 0 : -1; };
const colI = p => p.o.findIndex(o => window.isColor(o));
const sizesOf = (p, can) => { const i = sizeI(p); return i < 0 ? [] : p.o[i].v.filter(v => !can || p.vs.some(x => x.can && x.vals[i] === v[0])); };
const colsOf = p => { const i = colI(p); return i < 0 ? [] : p.o[i].v; };
const off = (p, v) => { const o = v ? v.old : p.old, x = v ? v.pr : p.pr; return o > x && o > 0 ? Math.round((o - x) / o * 100) : 0; };
const mnOf = p => Math.max(1, p.mn || 1);
const cap = (p, v) => { let c = Math.min(999, p.mx || (SH.order && SH.order.maxQty) || 20); if (v && v.st != null && p.om !== "order") c = Math.min(c, Math.max(0, v.st)); return c; };
const vLabel = (p, v) => v.vals.map((x, i) => window.valN(p, i, x)).join(_("، ", ", "));
/* each section keeps one soft colour everywhere: its card, its pill, its pieces' frames */
const cats0 = () => t.cats.filter(k => window.inCat(k.id).length);
const toneK = k => { const i = t.cats.findIndex(c => c.id === (k && (k.p || k.id))); return i < 0 ? 1 : i % 5 + 1; };
const toneP = p => { const c = CATS[p.top] || CATS[p.c]; return c ? toneK(c) : 1; };
const catPic = k => k.im || (window.inCat(k.id).find(p => p.im[0]) || { im: [] }).im[0];
const featL = () => t.P.filter(p => p.av && p.ft);

/* ---- sets: the owner's «بكدج» offers whose pieces can all be bought and need no answers; the server charges the set's price ---- */
const packs = () => (window.OFFERS || []).filter(o => o.t === "pack" && o.r && +o.r.price > 0).map(o => { const ids = ((o.r.scope || {}).prods || []).map(String), l = ids.map(P).filter(Boolean); return { o, l, ok: ids.length >= 2 && l.length === ids.length && l.every(p => p.av && !p.ask.length) }; }).filter(x => x.ok);
const sumOf = l => l.reduce((s, p) => s + p.lo, 0);
const packsWith = p => packs().filter(x => x.l.includes(p));
const pairOf = (a, b) => a && b ? packs().find(x => x.l.length === 2 && x.l.includes(a) && x.l.includes(b)) || null : null;
const mixT = () => esc(_(O("mixT", ["نسّق طقمك", "Match your set"])));

/* ---- cards ---- */
const favN = () => Object.keys(S.fav || {}).filter(P).length;
const noPic = (p, big) => `<span class="gmno${big ? " big" : ""}" aria-hidden="true">${ic("cloud")}<small>${esc(_(SH.name))}</small></span>`;
const heart = (p, c) => `<button class="${c || "ic gmfv"}" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Wish list")}: ${esc(pnt(p))}">${ico("heart")}</button>`;
const ownL = p => { const o = p.of && (window.OFFERS || []).find(x => x.i === p.of); return !!(o && o.lk && _(o.lk.badge || ["", ""])); };
const flag = (p, v) => { const b = badge(p), k = off(p, v); return p.av && k && !ownL(p) ? `<em class="bdg gmpc">-${num(k)}%</em>` : b; };
const feelL = p => { const k = feelOf(p)[0]; return k ? `<span class="gmfl">${ic(feelX(k)[3])}<i>${feelN(k)}</i></span>` : ""; };
const rateL = p => window.gh(p, q => `<span class="gmrw">${stars(q.rt)}<small>(${num(q.rv)})</small></span>`);
const cardIm = p => { const s = sel(p), ci = colI(p), x = ci >= 0 && s[ci] ? window.imOf(p, s) : p.im[0], two = p.im[1] && (!x || p.im[1].p !== x.p) ? p.im[1] : null; return x ? `${im(x, "", "", "(min-width:1200px) 300px, (min-width:700px) 30vw, 46vw")}${two && !(ci >= 0 && s[ci]) ? im(two, "", "gm2", "(min-width:1200px) 300px, 30vw") : ""}` : noPic(p); };
const dots = p => { const ci = colI(p); if (ci < 0) return ""; const g = p.o[ci], s = sel(p), L = g.v.filter(v => v[2]); if (L.length < 2) return ""; return `<div class="gmdt" role="group" aria-label="${E(g.n)}">${L.slice(0, 6).map(v => { const vi = g.v.indexOf(v); return `<button data-a="gmcol:${p.id}:${ci}:${vi}" aria-pressed="${s[ci] === v[0]}" aria-label="${E(v)}" style="--c:${esc(v[2])}"${window.canVal(p, ci, v[0]) ? "" : ' class="no"'}></button>`; }).join("")}${L.length > 6 ? `<small>+${num(L.length - 6)}</small>` : ""}</div>`; };
const sizL = p => { const L = sizesOf(p); if (!L.length || L.length > 8) return ""; const i = sizeI(p); return `<p class="gmsz" aria-label="${_("المقاسات", "Sizes")}">${L.map(v => `<span${p.vs.some(x => x.can && x.vals[i] === v[0]) ? "" : ' class="no"'}>${E(v)}</span>`).join("")}</p>`; };
const needsPick = p => (p.o.length && !sel(p).every(Boolean)) || p.ask.length;
const addB = p => p.av && !CATL ? `<button class="ic gmadd" data-a="gmadd:${p.id}" aria-label="${needsPick(p) ? _("اختار المقاس وضيف", "Choose & add") : _("أضف إلى السلة", "Add to bag")}: ${esc(pnt(p))}">${ico("plus")}</button>` : "";
const card = p => `<article class="gmc${p.av ? "" : " out"}" data-p="${p.id}" style="--fl:var(--p${toneP(p)})"><div class="gmp"><a class="gmim" ${lnk(p)} tabindex="-1" aria-hidden="true">${cardIm(p)}</a>${feelL(p)}${heart(p)}${flag(p, null)}${addB(p)}</div><div class="gmi"><div class="gmnr"><h3><a ${lnk(p)}>${pn(p)}</a></h3><p class="gmpz">${pr(p)}</p></div>${dots(p)}${sizL(p)}${rateL(p)}</div></article>`;
const grid = (l, g) => `<div class="gmg" data-g="${g || ""}">${l.map(p => card(p)).join("")}</div>`;
const rail = (k, l, f) => l.length ? `<div class="gmrl"><button class="ic gmaw p" data-a="gmrl:-1" aria-label="${_("اللي قبله", "Previous")}">${ico("back", "fl")}</button><div class="gmrt" data-k="${k}">${l.map(f || (p => card(p))).join("")}</div><button class="ic gmaw n" data-a="gmrl:1" aria-label="${_("اللي بعده", "Next")}">${ico("next", "fl")}</button></div>` : "";
const head = (ti, more, sub0, id, side) => `<div class="gmsh"><div class="gmst"><h2${id ? ` id="${id}"` : ""}>${ti}</h2>${sub0 ? `<p>${sub0}</p>` : ""}</div>${side || ""}${more ? `<a class="gmmr" ${more}>${_("شوف الكل", "See all")}</a>` : ""}</div>`;
const crumb = l => `<nav class="crk gmcr" aria-label="${_("مسار الصفحة", "Breadcrumb")}"><a href="${url("home")}" data-a="go:home">${_("الرئيسية", "Home")}</a>${l.map(x => ` <i>/</i> ${x}`).join("")}</nav>`;
const band = (ti, crumbs, sub0, tone) => `<div class="gmband"${tone ? ` style="--fl:var(--p${tone})"` : ""}><div class="gmw">${crumbs}<h1>${ti}</h1>${sub0 ? `<p>${sub0}</p>` : ""}</div></div>`;
/* the cloud behind the pile and on the empty screens: a few round puffs on one flat base */
const cloud = cls => `<svg class="gmcl ${cls || ""}" viewBox="0 0 240 150" aria-hidden="true"><g><circle cx="78" cy="88" r="44"/><circle cx="128" cy="62" r="56"/><circle cx="182" cy="92" r="40"/><rect x="34" y="88" width="190" height="52" rx="26"/></g></svg>`;

/* ---- the header: a white cloud bar with the name at the start, the menu beside it, the icons at the end ---- */
const navL = () => { const l = menuItems(); return `<nav class="gmnav" aria-label="${_("القايمة", "Menu")}" data-k="nav">${l.some(x => x.t === "home") ? "" : `<a href="${url("home")}" data-a="go:home"${S.view === "home" ? ' aria-current="page"' : ""}>${_("الرئيسية", "Home")}</a>`}${l.map(x => mLink(x, x.cat && S.view === "list" && (S.arg === x.cat.id || (CATS[S.arg] && CATS[S.arg].p === x.cat.id)) ? 'aria-current="page"' : "")).join("")}${sale().length && !l.some(x => x.t === "offers") ? `<a href="${url("list", "sale")}" data-a="go:list:sale"${S.view === "list" && S.arg === "sale" ? ' aria-current="page"' : ""}>${_("العروض", "Offers")}</a>` : ""}${mixOn() ? `<a href="#gmmix" data-a="gmjump:gmmix">${mixT()}</a>` : ""}</nav>`; };

/* ---- the home ---- */
/* the hero: the owner's title in heavy round letters, his line, one button and up to two true things about the shop; beside it the pile */
const welCode = () => String(O("wcode", "") || "").trim().toUpperCase();
const chipsL = () => { if (O("chips", true) === false || CATL) return []; const L = [], s = SH.ship || {}, wc = welCode();
  if (wc) L.push(`${_("أول طلب", "First order")} <b dir="ltr">${esc(wc)}</b>`);
  if (s.over > 0 && s.mode !== "ask") L.push(_(`توصيل مجاني فوق <b>${mt(s.over)}</b>`, `Free delivery over <b>${mt(s.over)}</b>`));
  if (!SH.pay || SH.pay.cod) L.push(_("<b>الدفع عند الاستلام</b>", "<b>Cash on delivery</b>"));
  if (SH.returns > 0) L.push(_(`استبدال في <b>${nD(SH.returns)}</b>`, `Exchange within <b>${nD(SH.returns)}</b>`));
  return L.slice(0, 2); };
const pileP = () => { const n = window.newest ? window.newest(16) : t.P; return [...new Set([...featL(), ...n, ...t.P].filter(p => p.av && p.im[0]))].slice(0, 3); };
let DROP = 0;   // when the pile started dropping (once a visit; a redraw meanwhile carries on from where it was)
const pileCard = (p, k) => `<a class="gmpk f${k}" ${lnk(p)} style="--fl:var(--p${toneP(p)})"><span class="gmpki">${im(p.im[0], "", "", "(min-width:900px) 220px, 34vw")}</span><span class="gmpkt"><b>${pn(p)}</b><span>${pr(p)}</span></span></a>`;
const slideH = (x, i, n, pile) => { const lk = x.link ? link(x.link) : `href="${url("list", "all")}" data-a="go:list:all"`, ti = _(x.title) || _(SH.name), [a, b] = ti.split(/\n+/), cl = chipsL();
  const pic = x.img ? `<picture>${x.imgM ? `<source media="(max-width:699px)" srcset="${SH.img}${esc(x.imgM)}">` : ""}<img src="${SH.img}${esc(x.img)}" alt="" style="object-position:${+x.x || 50}% ${+x.y || 50}%"${i ? ' loading="lazy"' : ' fetchpriority="high"'} decoding="async"></picture>` : x.pic ? im(x.pic, "", "", "(min-width:900px) 320px, 52vw") : "";
  return `<div class="hs-s${i ? "" : " on"}" role="group" aria-roledescription="slide"${n > 1 ? ` aria-label="${i + 1} / ${n}"` : ""}><div class="gmhx"><b class="gmt1">${esc(a)}${b ? `<span>${esc(b)}</span>` : ""}</b>${has2(x.text) ? `<p>${E(x.text)}</p>` : ""}<div class="gmhb"><a class="cta gmcta" ${lk}>${E(has2(x.btn) ? x.btn : ["اتسوّق دلوقتي", "Shop now"])}</a></div>${cl.length ? `<ul class="gmchips">${cl.map(c => `<li>${c}</li>`).join("")}</ul>` : ""}</div>${pile && pic ? `<div class="gmbk"><a class="gmpk bk" ${lk} tabindex="-1" aria-hidden="true"><span class="gmpki">${pic}</span></a></div>` : ""}</div>`; };
const hero = () => {
  let L = (typeof window.slides === "function" ? window.slides() : []).filter(x => x.img || has2(x.title)); const pile = O("pile", true) !== false, fr = pile ? pileP() : [];
  if (!L.length) L = [{ img: "", title: [_(SH.name), _(SH.name)], text: ["", ""], btn: ["", ""], link: "", x: 50, y: 50 }];
  /* no picture of his own: the back card is a section's cover or a third piece */
  L = L.map(x => { if (x.img || !pile) return x; const k = cats0().find(c => c.cv || catPic(c)); const p3 = fr[2]; return { ...x, pic: (k && (k.cv || catPic(k))) || (p3 && p3.im[0]) || null }; });
  const front = fr.filter(p => !L.some(x => x.pic && x.pic === p.im[0])).slice(0, 2), withPile = pile && (L.some(x => x.img || x.pic) || front.length);
  const n = L.length, el = DROP ? Date.now() - DROP : 0, dr = withPile && (!DROP || el < 1500) && !still();
  return `<section class="gmhero hs${withPile ? "" : " flat"}${dr ? " drop" : ""}"${dr && el ? ` style="--dd:-${el}ms"` : ""} aria-roledescription="carousel" aria-label="${_("أول الصفحة", "Highlights")}"><h1 class="sr">${esc(_(SH.name))}</h1><div class="gmw gmhg">${withPile ? `<div class="gmpile" aria-hidden="true">${cloud("pl")}</div>` : ""}${L.map((x, i) => slideH(x, i, n, withPile)).join("")}${withPile && front.length ? `<div class="gmfront">${front.map((p, k) => pileCard(p, k + 1)).join("")}</div>` : ""}${n > 1 ? `<div class="gmdots">${L.map((x, i) => `<button data-hs-to="${i}" aria-label="${i + 1}"><i></i></button>`).join("")}</div>` : ""}</div></section>`;
};
/* the sections as coloured cards: the first big with its picture (or cover), up to four small ones, each in its own soft colour */
const bentoSec = () => { if (O("bento", true) === false) return ""; const L = cats0().slice(0, 5); if (L.length < 2) return "";
  return `<section class="gmw gmsec gmbento n${L.length}" aria-label="${_("الأقسام", "Sections")}">${L.map((k, i) => { const pic = i ? catPic(k) : (k.cv || catPic(k)); return `<a class="gmbx${i ? "" : " big"}" style="--fl:var(--p${toneK(k)})" href="${url("list", k.id)}" data-a="go:list:${k.id}"><span class="gmbt"><b>${E(k.n)}</b><small>${nP(window.inCat(k.id).length)}</small></span><span class="gmbi${pic ? "" : " none"}">${pic ? im(pic, "", "", i ? "(min-width:900px) 16vw, 36vw" : "(min-width:900px) 46vw, 100vw") : ic("cloud")}</span></a>`; }).join("")}</section>`; };
/* the offer cards: the shop's running offers («بكدج», quantity, timed), free delivery, and the codes it really has (the welcome code the
   owner wrote here, the code of his «شباك العرض»): up to three, each saying only what the offer is */
const offL = () => { if (O("offers", true) === false || CATL) return []; const L = [], now = Date.now() / 1000;
  packs().forEach(x => { const sum = x.l.reduce((a, p) => a + p.pr, 0), price = +x.o.r.price; if (sum <= price) return; L.push({ big: m(price), ti: esc(_(x.o.n)), tx: _(`${nP(x.l.length)} مع بعض بدل ${mt(sum)}، والسعر بيتحسب في السلة.`, `${nP(x.l.length)} together instead of ${mt(sum)}; the bag charges it.`), pic: (x.l.find(p => p.im[0]) || { im: [] }).im[0], act: `<button class="gmofa" data-a="gmpack:${x.o.i}">${ico("plus")} ${_("ضيف الطقم كله", "Add the whole set")}</button>` }); });
  (window.OFFERS || []).forEach(o => { const sc = (o.r && o.r.scope) || {}, ids = (sc.prods || []).map(String), cs = (sc.cats || []).map(String), inS = p => sc.all || ids.includes(p.id) || cs.some(c => window.inCat(c).includes(p)), l = t.P.filter(p => p.av && inS(p)); if (!l.length) return;
    const to = cs.length === 1 && CATS[cs[0]] ? `href="${url("list", cs[0])}" data-a="go:list:${cs[0]}"` : l.length === 1 ? lnk(l[0]) : `href="${url("list", sc.all ? "all" : "sale")}" data-a="go:list:${sc.all ? "all" : "sale"}"`, pic = (l.find(p => p.im[0]) || { im: [] }).im[0];
    if (o.t === "qty") { const T0 = (o.r.tiers || []).filter(x => +x.q > 1 && +x.pct > 0).sort((a, b) => a.q - b.q); if (!T0.length) return; const b = T0[T0.length - 1]; L.push({ big: `-${num(+b.pct)}%`, ti: esc(_(o.n)), tx: T0.map(x => _(`${num(+x.pct)}% لما تاخد ${num(+x.q)} من نفس القطعة`, `${num(+x.pct)}% off ${num(+x.q)} of the same piece`)).join(_("، و", "; ")) + ".", pic, act: `<a class="gmofa" ${to}>${_("شوف القطع", "See the pieces")}</a>`, u: o.cd && o.u > now ? o.u : 0 }); }
    else if (o.t === "auto" && +o.r.value > 0) L.push({ big: o.r.kind === "amt" ? `-${mt(+o.r.value)}` : `-${num(+o.r.value)}%`, ti: esc(_(o.n)), tx: _(`على ${nP(l.length)}${o.u > now ? "، لحد ما العرض يخلص" : ""}.`, `On ${nP(l.length)}${o.u > now ? ", until the offer ends" : ""}.`), pic, act: `<a class="gmofa" ${to}>${_("شوف القطع", "See the pieces")}</a>`, u: o.cd && o.u > now ? o.u : 0 });
    else if (o.t === "bxgy" && +o.r.buy > 0 && +o.r.get > 0) L.push({ big: `${num(+o.r.buy)} + ${num(+o.r.get)}`, ti: esc(_(o.n)), tx: +o.r.pct >= 100 ? _(`اشتري ${num(+o.r.buy)} وخد ${num(+o.r.get)} هدية.`, `Buy ${num(+o.r.buy)}, get ${num(+o.r.get)} free.`) : _(`اشتري ${num(+o.r.buy)} وخد ${num(+o.r.get)} بخصم ${num(+o.r.pct)}%.`, `Buy ${num(+o.r.buy)}, get ${num(+o.r.get)} at ${num(+o.r.pct)}% off.`), pic, act: `<a class="gmofa" ${to}>${_("شوف القطع", "See the pieces")}</a>`, u: o.cd && o.u > now ? o.u : 0 }); });
  const pk = SH.popup; if (pk && pk.code && !pk.ask && +pk.value >= 0) { const v = pk.type === "ship" ? _("شحن مجاني", "Free delivery") : pk.type === "amt" ? `-${mt(+pk.value)}` : `-${num(+pk.value)}%`; L.push({ big: v, ti: pk.first ? _("على أول طلب", "On your first order") : _("بكود خصم", "With a code"), tx: [pk.min > 0 ? _(`للطلبات من ${mt(pk.min)}`, `On orders from ${mt(pk.min)}`) : "", _("اكتب الكود في السلة.", "Type the code in your bag.")].filter(Boolean).join(_("، ", ". ")), code: String(pk.code).toUpperCase(), u: pk.until > now ? pk.until : 0 }); }
  const wc = welCode(); if (wc && !L.some(x => x.code === wc)) L.push({ big: wc, ti: _("كود الترحيب", "Welcome code"), tx: esc(_(O("wtext", ["خصم على أول طلب ليك. اكتب الكود ده في السلة.", "A discount on your first order. Type this code in your bag."]))), code: wc, word: 1 });
  const s = SH.ship || {}; if (s.over > 0 && s.mode !== "ask") L.push({ big: mt(s.over), ti: _("التوصيل مجاني", "Free delivery"), tx: _(`لما طلبك يعدّي ${mt(s.over)}.`, `When your order passes ${mt(s.over)}.`), act: `<a class="gmofa" href="${url("list", "all")}" data-a="go:list:all">${_("اتسوق", "Shop")}</a>` });
  return L.sort((a, b) => !!b.u - !!a.u).slice(0, 3); };   /* an offer with a real end date (its clock) goes first */
const offCd = u => u ? `<p class="gmofc" data-u="${u}" role="timer" aria-label="${_("فاضل على نهاية العرض", "Time left in the offer")}">${_("بيخلص بعد", "Ends in")} <b></b></p>` : "";
const offSec = () => { const L = offL(); if (!L.length) return ""; return `<section class="gmw gmsec gmoffs" aria-labelledby="gmofh">${head(esc(_(O("offT", ["عروض شغالة دلوقتي", "Running now"]))), "", "", "gmofh")}<div class="gmofl n${L.length}">${L.map((x, i) => `<article class="gmof t${i}${x.pic ? " pic" : ""}"><div class="gmoft"><b class="gmofb${x.word ? " w" : ""}" dir="${x.word ? "ltr" : "auto"}">${x.big}</b><h3>${x.ti}</h3><p>${x.tx}</p>${offCd(x.u)}${x.code ? `<div class="gmcode"><code dir="ltr">${esc(x.code)}</code><button class="gmofa" data-a="gmcopy:${esc(x.code)}">${ico("copy")} ${_("انسخ الكود", "Copy code")}</button></div>` : x.act || ""}</div>${x.pic ? `<span class="gmofp" aria-hidden="true">${im(x.pic, "", "", "180px")}</span>` : ""}</article>`).join("")}</div></section>`; };
/* «نسّق طقمك»: a row of tops and a row of bottoms; the two picked sit beside a summary with «+ ضيف» for each. The total is the set's price
   only when the owner made those two a «بكدج» offer (the server charges it); otherwise it is just their sum */
const mixRank = l => { const inP = new Set(packs().filter(x => x.l.length === 2).flatMap(x => x.l)); return l.filter(p => p.av && p.im[0]).sort((a, b) => (inP.has(b) - inP.has(a)) || (b.ft - a.ft) || (b.sd - a.sd)).slice(0, 10); };
const mixL = () => { const T0 = t.P.filter(p => partOf(p) === "top" && p.av && p.im[0]), A0 = mixRank(T0.length >= 3 ? T0 : t.P.filter(isTop)), B0 = mixRank(t.P.filter(isBot)); return { A0, B0, ok: A0.length >= 1 && B0.length >= 1 && A0.length + B0.length >= 3 }; };
const mixOn = () => O("mix", true) !== false && !CATL && mixL().ok;
const mixPick = () => { const { A0, B0 } = mixL(), st = S.ui.gmMix || (S.ui.gmMix = {}); if (!A0.some(p => p.id === st.a)) { const pr0 = packs().find(x => x.l.length === 2 && x.l.some(p => A0.includes(p)) && x.l.some(p => B0.includes(p))); st.a = (pr0 ? pr0.l.find(p => A0.includes(p)) : A0[0]).id; if (pr0) st.b = pr0.l.find(p => B0.includes(p)).id; }
  if (!B0.some(p => p.id === st.b)) { const pr1 = B0.find(b => pairOf(P(st.a), b)); st.b = (pr1 || B0[0]).id; } return { A0, B0, a: P(st.a), b: P(st.b) }; };
const mixTile = (p, k, cur0, tag) => `<button class="gmmt" data-a="gmmx:${k}:${p.id}" aria-pressed="${cur0}" style="--fl:var(--p${toneP(p)})"><span class="gmmti">${im(p.im[0], "", "", "150px")}</span><span class="gmmtn">${pn(p)}</span><span class="gmmtp">${m(p.lo)}</span>${tag ? `<em class="gmset">${_("بسعر طقم", "Set price")}</em>` : ""}</button>`;
const fromM = p => p.lo !== p.hi ? _(`من ${m(p.lo)}`, `From ${m(p.lo)}`) : m(p.lo);
const mixRow = (p, lab) => `<li><a class="gmmsi" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(p.im[0], "", "", "64px")}</a><span class="gmmsn"><small>${lab}</small><a ${lnk(p)}>${pn(p)}</a><b>${fromM(p)}</b></span><button class="gmplus" data-a="gmadd:${p.id}" aria-label="${_("ضيف", "Add")}: ${esc(pnt(p))}">${ico("plus")} ${_("ضيف", "Add")}</button></li>`;
const mixSum = () => { const { a, b } = mixPick(); if (!a || !b) return ""; const x = pairOf(a, b), sum = a.lo + b.lo, pr0 = x ? +x.o.r.price : 0, many = a.lo !== a.hi || b.lo !== b.hi;
  return `<ul class="gmms">${mixRow(a, _("التوب", "Top"))}${mixRow(b, _("التحت", "Bottom"))}</ul><div class="gmmtot">${x && pr0 < sum ? `<p><span>${_("الطقم بـ", "The set")}</span><b>${m(pr0)}</b><s>${m(sum)}</s></p><small>${_(`«${esc(_(x.o.n))}»: السلة بتحسب سعر الطقم لما الاتنين يبقوا فيها.`, `“${esc(_(x.o.n))}”: the bag charges the set's price once both are in.`)}</small>${cd(x.o.u)}` : `<p><span>${_("الاتنين بـ", "Both for")}</span><b>${many ? _(`من ${m(sum)}`, `From ${m(sum)}`) : m(sum)}</b></p>`}</div><button class="cta gmcta w" data-a="gmmixadd">${ico("bag")} ${_("ضيف الاتنين للسلة", "Add both to bag")}</button>`; };
const mixSec = () => { if (!mixOn()) return ""; const { A0, B0, a, b } = mixPick(), withA = new Set(B0.filter(y => pairOf(a, y)).map(y => y.id));
  return `<section class="gmw gmsec gmmix" id="gmmix" aria-labelledby="gmmxh"><div class="gmmxs"><h2 id="gmmxh">${mixT()}</h2><p class="gmmxsub">${esc(_(O("mixS", ["اختار توب وبنطلون بأي لون، وضيفهم بضغطتين.", "Pick a top and a bottom in any colour, and add both in two taps."])))}</p><div id="gmmxsum">${mixSum()}</div></div><div class="gmmxp"><p class="gmstep"><span>${num(1)}</span>${_("اختار التوب", "Pick a top")}</p><div class="gmmrow" data-k="mixa" role="group" aria-label="${_("التوب", "Tops")}">${A0.map(p => mixTile(p, "a", p === a)).join("")}</div><p class="gmstep"><span>${num(2)}</span>${_("اختار التحت", "Pick a bottom")}</p><div class="gmmrow" data-k="mixb" role="group" aria-label="${_("التحت", "Bottoms")}">${B0.map(p => mixTile(p, "b", p === b, withA.has(p.id))).join("")}</div>${withA.size ? `<p class="gmmnote">${_("اللي عليها «بسعر طقم» بتتحسب بسعر طقم مع التوب اللي اخترته.", "The ones marked “Set price” come at a set price with the top you picked.")}</p>` : ""}</div></section>`; };
/* «لاقي إحساسك»: the pieces with the sections as pills; a pill changes only the row */
const feelCats = () => cats0().filter(k => window.inCat(k.id).some(p => p.av)).slice(0, 6);
const feelRowL = id => { const L = (id ? window.inCat(id) : t.P).filter(p => p.av); return [...new Set([...L.filter(p => p.ft), ...L.slice().sort((a, b) => b.sd - a.sd || b.t - a.t)])].slice(0, 10); };
const feelSec = () => { if (O("feel", true) === false) return ""; const cs = feelCats(), L0 = feelRowL(""); if (L0.length < 2) return ""; if (S.ui.gmFeel && !cs.some(k => k.id === S.ui.gmFeel)) S.ui.gmFeel = ""; const cur0 = S.ui.gmFeel || "";
  const pills = cs.length > 1 ? `<div class="gmpills" role="group" aria-label="${_("الأقسام", "Sections")}" data-k="feel"><button data-a="gmfp:" aria-pressed="${!cur0}">${_("الكل", "All")}</button>${cs.map(k => `<button data-a="gmfp:${k.id}" aria-pressed="${cur0 === k.id}" style="--fl:var(--p${toneK(k)})"><i aria-hidden="true"></i>${E(k.n)}</button>`).join("")}</div>` : "";
  return `<section class="gmw gmsec gmfeel" aria-labelledby="gmfeh">${head(esc(_(O("feelT", ["لاقي إحساسك", "Find your feel"]))), "", "", "gmfeh", pills)}<div id="gmfrow">${rail("rfeel", feelRowL(cur0))}</div></section>`; };
/* «ناعم قد إيه؟»: the owner's lines; else how many of the pieces feel warm, light, brushed inside… (each opens them); else what the shop does */
const SOFTIC = [[/دافي|دفا|warm/i, "thermo"], [/خفيف|light/i, "feather"], [/مبطّن|مبطن|ناعم|brushed|soft/i, "waves"], [/مطاط|stretch/i, "stretch"], [/يهوّي|يهوي|breath|air/i, "wind"], [/كوي|مكوى|iron/i, "noiron"], [/يكش|shrink/i, "keep"], [/غسيل|غسالة|wash/i, "drop"]];
const softL = () => { const own = rowsOf("softR", ["t", "te"]).slice(0, 4).map(r => { const ti = rowT(r, "t", "te"), d = rowT(r, "d", "de"); return { i: (SOFTIC.find(w => w[0].test(ti + " " + d)) || [0, "cloud"])[1], t: ti, d }; }); if (own.length >= 2) return own;
  const av = t.P.filter(p => p.av), fl = FEEL.map(x => ({ x, n: av.filter(p => feelOf(p).includes(x[0])).length })).filter(o => o.n).sort((a, b) => b.n - a.n).slice(0, 4);
  if (fl.length >= 2) return fl.map(o => ({ i: o.x[3], t: _(o.x[1], o.x[2]), d: nP(o.n), k: o.x[0] }));
  const L = [], s = SH.ship || {};
  if (s.days && s.mode !== "ask") L.push({ i: "truck", t: _(`التوصيل في ${esc(digits(s.days))} يوم`, `Delivered in ${esc(digits(s.days))} days`), d: _("بعد ما الطلب يجهز.", "Once the order is ready.") });
  if (!CATL && (!SH.pay || SH.pay.cod)) L.push({ i: "cash", t: _("الدفع عند الاستلام", "Cash on delivery"), d: _("بتدفع لما الطلب يوصلك.", "You pay when it arrives.") });
  if (SH.returns > 0) L.push({ i: "swap", t: _(`استبدال في ${nD(SH.returns)}`, `Exchange within ${nD(SH.returns)}`), d: _("لو المقاس مش مظبوط.", "If the size isn't right.") });
  if (s.over > 0) L.push({ i: "gift", t: _("التوصيل مجاني", "Free delivery"), d: _(`للطلبات من ${mt(s.over)}.`, `On orders from ${mt(s.over)}.`) });
  return L.length >= 2 ? L.slice(0, 4) : []; };
const softSec = () => { if (O("soft", true) === false) return ""; const L = softL(); if (L.length < 2) return "";
  return `<section class="gmw gmsec gmsoft" aria-labelledby="gmsoh"><div class="gmsoh"><h2 id="gmsoh">${esc(_(O("softT", ["ناعم قد إيه؟", "How soft is soft?"])))}</h2></div><ul class="n${L.length}">${L.map(x => { const body = `<span class="gmsoi">${ic(x.i)}</span><b>${x.t}</b>${x.d ? `<small>${x.d}</small>` : ""}`; return `<li>${x.k ? `<button data-a="gmsoft:${x.k}">${body}</button>` : `<div>${body}</div>`}</li>`; }).join("")}</ul></section>`; };
/* by price: three ranges cut from the shop's own prices (a third of the pieces each, rounded) */
const nice = v => { const s = v >= 5000 ? 500 : v >= 1000 ? 100 : v >= 200 ? 50 : 10; return Math.max(s, Math.round(v / s) * s); };
const avail = () => t.P.filter(p => p.av);
const inBand = x => avail().filter(p => p.lo >= x.lo && (!x.hi || p.lo <= x.hi));
const bands = () => { const l = avail().map(p => p.lo).filter(x => x > 0).sort((a, b) => a - b); if (l.length < 6) return []; const a = nice(l[Math.floor(l.length / 3)]); let b = nice(l[Math.floor(l.length * 2 / 3)]); if (b <= a) b = nice(a * 1.5); if (b <= a) return [];
  const B = [{ lo: 0, hi: a - 1, t: _(`أقل من ${num(a)}`, `Under ${num(a)}`) }, { lo: a, hi: b - 1, t: `${num(a)} – ${num(b)}` }, { lo: b, hi: 0, t: _(`${num(b)} وأكتر`, `${num(b)} and up`) }].filter(x => inBand(x).length); return B.length >= 2 ? B : []; };
const priceIn = () => { const B = bands(), k = Math.min(B.length - 1, Math.max(0, S.ui.gmpb || 0)), x = B[k]; if (!x) return ""; const all = inBand(x), l = all.slice(0, 4); return `${grid(l)}${all.length > 4 ? `<p class="gmpm"><a class="gmgho" href="${url("list", "all")}" data-a="gmpball:${k}">${_(`كل اللي في السعر ده (${num(all.length)})`, `Everything in this range (${num(all.length)})`)}</a></p>` : ""}`; };
const pricePills = () => { const B = bands(), k = Math.min(B.length - 1, Math.max(0, S.ui.gmpb || 0)); return `<div class="gmpills" role="group" aria-label="${_("السعر", "Price")}" data-k="price">${B.map((y, i) => `<button data-a="gmpb:${i}" aria-pressed="${i === k}">${y.t}</button>`).join("")}</div>`; };
const priceSec = () => { if (O("price", true) === false || CATL || !bands().length) return ""; return `<section class="gmw gmsec gmprice" aria-labelledby="gmprh">${head(esc(_(O("priceT", ["على قد ميزانيتك", "Cosy at every price"]))), "", "", "gmprh", pricePills())}<div id="gmpin">${priceIn()}</div></section>`; };
/* questions and answers: the owner's own (his «أسئلة متكررة» section), else answers that come from his settings and his pieces */
const faqOwn = () => { const s = (LK().sections || []).find(x => x.t === "faq" && x.on !== false); return s ? (s.items || []).filter(x => _(x.title)) : []; };
const faqL = () => { const own = faqOwn(); if (own.length) return own.map(x => [E(x.title), E(x.text)]);
  const L = [], s = SH.ship || {};
  if (t.P.some(p => p.sg)) L.push([_("المقاسات بتيجي مظبوطة؟", "How do sizes run?"), _("فيه دليل مقاسات في صفحة القطع اللي ليها دليل، جنب اختيار المقاس.", "The pieces that have a size guide show it beside the size choice.")]);
  if (s.days && s.mode !== "ask") L.push([_("التوصيل بياخد قد إيه؟", "How long does delivery take?"), _(`في خلال ${esc(digits(s.days))} يوم بعد ما الطلب يجهز.`, `${esc(digits(s.days))} days once the order is ready.`)]);
  if (!CATL && (!SH.pay || SH.pay.cod)) L.push([_("ينفع أدفع عند الاستلام؟", "Can I pay on delivery?"), _("أيوه، بتدفع كاش لما الطلب يوصلك.", "Yes, you pay in cash when the order arrives.")]);
  if (SH.returns > 0) L.push([_("ينفع أبدّل المقاس؟", "Can I exchange a size?"), _(`أيوه، في خلال ${nD(SH.returns)} من يوم ما تستلم.`, `Yes, within ${nD(SH.returns)} of receiving it.`)]);
  if (t.P.some(p => has2(X(p).care))) L.push([_("أغسلها إزاي؟", "How do I wash it?"), _("طريقة الغسيل مكتوبة في صفحة كل قطعة، في «الخامة والغسيل».", "Each piece's page says how, under “Fabric & washing”.")]);
  if (s.over > 0) L.push([_("التوصيل مجاني؟", "Is delivery free?"), _(`للطلبات من ${mt(s.over)}.`, `On orders from ${mt(s.over)}.`)]);
  return L.slice(0, 5); };
const faqSec = () => { if (O("faq", true) === false) return ""; const L = faqL(); if (L.length < 2) return ""; const c = SH.contact || {};
  return `<section class="gmw gmsec gmfaq" aria-labelledby="gmfah"><div class="gmfah"><h2 id="gmfah">${esc(_(O("faqT", ["أسئلة بتتسأل كتير", "Soft questions"])))}</h2><p>${_("لسه عندك سؤال؟", "Still unsure?")} ${c.wa ? `<a href="${wa()}" target="_blank" rel="noopener">${_("كلّمنا على واتساب", "Message us on WhatsApp")}</a>` : `<button class="lk" data-a="ask:">${_("اسألنا", "Ask us")}</button>`}</p></div><div class="gmfal">${L.map(x => `<details><summary>${x[0]}<span class="gmpl" aria-hidden="true">${ico("plus")}</span></summary><p>${x[1]}</p></details>`).join("")}</div></section>`; };
const bestSec = () => { if (!on("best")) return ""; const l = window.best(12).filter(p => p.av && p.sd > 0).slice(0, 10); return l.length > 2 ? `<section class="gmw gmsec">${head(_("الأكتر طلبًا", "Most ordered"), `href="${url("list", "all")}" data-a="gmbestall"`)}${rail("rbest", l)}</section>` : ""; };
const saleSec = () => { if (!on("sale")) return ""; const l = sale().filter(p => p.av).slice(0, 12); return l.length > 1 ? `<section class="gmw gmsec">${head(_("عليها خصم", "On sale"), `href="${url("list", "sale")}" data-a="go:list:sale"`)}${rail("rsale", l)}</section>` : ""; };
const seenSec = () => { const l = window.seenP().filter(p => p.av).slice(0, 10); return l.length > 2 ? `<section class="gmw gmsec">${head(_("شفتهم قبل كده", "Recently viewed"))}${rail("rseen", l)}</section>` : ""; };
const allBand = () => t.P.length ? `<section class="gmw gmsec">${head(_("كل القطع", "Everything"), t.P.length > 8 ? `href="${url("list", "all")}" data-a="gmclr"` : "")}${grid(t.P.slice(0, 8))}</section>` : `<section class="gmw gmsec"><p class="mutp">${_("القطع لسه بتتجهّز.", "The pieces are on their way.")}</p></section>`;
const soc = () => { const so = SH.social || {}, l = [["fb", "sfb", "Facebook"], ["ig", "sig", "Instagram"], ["tt", "stt", "TikTok"], ["yt", "syt", "YouTube"], ["th", "sth", "Threads"]].filter(x => so[x[0]]); return l.length ? `<div class="gmso0">${l.map(x => `<a class="ic" href="${esc(so[x[0]])}" target="_blank" rel="noopener" aria-label="${x[2]}">${ico(x[1])}</a>`).join("")}</div>` : ""; };
const newsForm = () => `<form class="gmnf" data-s="news"><input type="tel" inputmode="tel" dir="ltr" autocomplete="tel" maxlength="20" placeholder="${_("رقم موبايلك", "Your mobile number")}" aria-label="${_("رقم الموبايل", "Mobile number")}"><button class="cta gmcta">${ico("wa")} ${_("اشترك", "Subscribe")}</button><p class="err" role="alert"></p></form>`;

/* ---- the list: filters kept while the customer moves around; 2/3/4 a row ---- */
const F = { at: "", cs: [], mt: "", fe: "", z: "", k: "", out: 0, lo: 0, hi: 0, so: "", pg: 1 };
const clrF = () => { F.cs = []; F.mt = F.fe = F.z = F.k = ""; F.out = 0; F.lo = F.hi = 0; F.pg = 1; };
const lbase = a => window.inCat(a || "all");
const fit = (l, skip) => { const subs = F.cs.length && skip !== "c" ? F.cs.map(c => new Set(window.inCat(c))) : null; return window.filt(l, { k: skip === "k" ? "" : F.k, z: skip === "z" ? "" : F.z, lo: skip === "p" ? 0 : F.lo, hi: skip === "p" ? 0 : F.hi }).filter(p => (!subs || subs.some(z => z.has(p))) && (skip === "mt" || !F.mt || matOf(p).includes(F.mt)) && (skip === "fe" || !F.fe || feelOf(p).includes(F.fe)) && (!F.out || p.av)); };
const nF = () => [F.cs.length, F.mt, F.fe, F.z, F.k, F.out, F.lo, F.hi].filter(Boolean).length;
const rng = l => { let lo = Infinity, hi = 0; l.forEach(p => { lo = Math.min(lo, p.lo); hi = Math.max(hi, p.hi); }); return lo === Infinity ? [0, 0] : [Math.floor(lo / 10) * 10, Math.ceil(hi / 10) * 10]; };
const fold = (k, ti, body, open) => body ? `<details class="gmfg" data-f="${k}"${(S.ui.gmfo || {})[k] === false ? "" : open === false && !(S.ui.gmfo || {})[k] ? "" : " open"}><summary data-a="gmfold:${k}">${ti}${ico("down", "gmdn")}</summary><div class="gmfb0">${body}</div></details>` : "";
const chk = (a, pressed, label, n, dis) => `<button class="gmck" data-a="${a}" aria-pressed="${!!pressed}"${dis ? " disabled" : ""}><i aria-hidden="true">${ico("check")}</i><span>${label}</span>${n != null ? `<small>${num(n)}</small>` : ""}</button>`;
const SZORD = ["NB", "0-3M", "3-6M", "6-12M", "XXS", "XS", "S", "M", "L", "XL", "XXL", "2XL", "3XL", "4XL"];
const szKey = v => { const s = String(v).toUpperCase().trim(), i = SZORD.indexOf(s); return i >= 0 ? i : 100 + (parseFloat(digits(s)) || 999); };
const ZA = [], KA = [];
const zi = v => { let i = ZA.indexOf(v); if (i < 0) { ZA.push(v); i = ZA.length - 1; } return i; }, ki = v => { let i = KA.indexOf(v); if (i < 0) { KA.push(v); i = KA.length - 1; } return i; };
const filtH = a => {
  const B0 = lbase(a), k = CATS[a], subs = k ? k.sub.filter(s => window.inCat(s.id).length) : a === "all" || a === "sale" ? t.cats.filter(c => B0.some(p => p.cs.includes(c.id) || (CATS[p.c] && CATS[p.c].p === c.id))) : [];
  const Lc = fit(B0, "c"), [lo, hi] = rng(B0);
  let h = "";
  if (subs.length > 1) { const more = subs.length > 5 && !S.ui.gmcm && !subs.slice(5).some(s => F.cs.includes(s.id)); h += fold("c", _("الأقسام", "Sections"), (more ? subs.slice(0, 5) : subs).map(s => { const z = new Set(window.inCat(s.id)), n = Lc.filter(p => z.has(p)).length; return chk("gmfc:" + s.id, F.cs.includes(s.id), E(s.n), n, !n && !F.cs.includes(s.id)); }).join("") + (more ? `<button class="lk gmsm" data-a="gmcm">${_(`اعرض أكتر (${num(subs.length - 5)})`, `Show ${num(subs.length - 5)} more`)}</button>` : "")); }
  const fes = FEEL.map(x => ({ x, n: fit(B0, "fe").filter(p => feelOf(p).includes(x[0])).length })).filter(o => o.n || F.fe === o.x[0]); if (fes.length) h += fold("fe", _("الإحساس", "Feel"), fes.map(o => chk("gmffe:" + o.x[0], F.fe === o.x[0], _(o.x[1], o.x[2]), o.n)).join(""));
  const mts = MAT.map(x => ({ x, n: fit(B0, "mt").filter(p => matOf(p).includes(x[0])).length })).filter(o => o.n || F.mt === o.x[0]); if (mts.length) h += fold("mt", _("الخامة", "Fabric"), mts.map(o => chk("gmfmt:" + o.x[0], F.mt === o.x[0], _(o.x[1], o.x[2]), o.n)).join(""));
  const zl = new Map(); fit(B0, "z").forEach(p => sizesOf(p, 1).forEach(v => { const e = zl.get(v[0]) || zl.set(v[0], { v, n: 0 }).get(v[0]); e.n++; })); if (F.z && !zl.has(F.z)) zl.set(F.z, { v: [F.z, F.z], n: 0 });
  if (zl.size > 1 || F.z) h += fold("z", _("المقاس", "Size"), `<div class="gmfz">${[...zl.values()].sort((x, y) => szKey(x.v[0]) - szKey(y.v[0])).map(o => `<button data-a="gmfz:${zi(o.v[0])}" aria-pressed="${F.z === o.v[0]}">${E(o.v)}</button>`).join("")}</div>`);
  const kl = new Map(); fit(B0, "k").forEach(p => colsOf(p).forEach(v => { const e = kl.get(v[0]) || kl.set(v[0], { v, n: 0 }).get(v[0]); e.n++; }));
  if (kl.size > 1 || F.k) h += fold("k", _("اللون", "Colour"), `<div class="gmfk">${[...kl.values()].map(o => `<button data-a="gmfk:${ki(o.v[0])}" aria-pressed="${F.k === o.v[0]}" title="${E(o.v)}"><i style="--c:${esc(o.v[2] || "transparent")}"></i><span>${E(o.v)}</span></button>`).join("")}</div>`);
  h += fold("av", _("التوفر", "Availability"), chk("gmfout", F.out, _("المتوفر بس", "In stock only"), fit(B0, "").filter(p => p.av).length));
  if (hi > lo) h += fold("p", _("السعر", "Price"), `<div class="gmrg" style="--a:${((F.lo || lo) - lo) / (hi - lo) * 100}%;--b:${((F.hi || hi) - lo) / (hi - lo) * 100}%"><i></i><input type="range" min="${lo}" max="${hi}" step="10" value="${F.lo || lo}" data-i="gmpr:lo" data-c="gmpc:lo" aria-label="${_("أقل سعر", "Lowest price")}"><input type="range" min="${lo}" max="${hi}" step="10" value="${F.hi || hi}" data-i="gmpr:hi" data-c="gmpc:hi" aria-label="${_("أعلى سعر", "Highest price")}"></div><p class="gmpv0"><span>${_("من", "From")} <b id="gmplo">${mt(F.lo || lo)}</b></span><span>${_("لـ", "To")} <b id="gmphi">${mt(F.hi || hi)}</b></span></p>`);
  return h;
};
const PER = 12;
const pages = (n, pg, per) => { const c = Math.ceil(n / per); if (c < 2) return ""; const L = []; for (let i = 1; i <= c; i++) if (i === 1 || i === c || Math.abs(i - pg) <= 1) L.push(i); else if (L[L.length - 1] !== "…") L.push("…"); return `<nav class="gmpg" aria-label="${_("الصفحات", "Pages")}"><button class="ic" data-a="gmpg:${pg - 1}"${pg > 1 ? "" : " disabled"} aria-label="${_("الصفحة اللي قبلها", "Previous page")}">${ico("back", "fl")}</button>${L.map(i => i === "…" ? `<span>…</span>` : `<button data-a="gmpg:${i}" aria-current="${i === pg}">${num(i)}</button>`).join("")}<button class="ic" data-a="gmpg:${pg + 1}"${pg < c ? "" : " disabled"} aria-label="${_("الصفحة اللي بعدها", "Next page")}">${ico("next", "fl")}</button></nav>`; };
const chipsOn = () => { const L = []; F.cs.forEach(c => { if (CATS[c]) L.push([E(CATS[c].n), "gmfc:" + c]); }); if (F.fe) L.push([feelN(F.fe), "gmffe:" + F.fe]); if (F.mt) L.push([matN(F.mt), "gmfmt:" + F.mt]); if (F.z) L.push([_("مقاس ", "Size ") + esc(F.z), "gmfz:" + zi(F.z)]); if (F.k) L.push([esc(F.k), "gmfk:" + ki(F.k)]); if (F.out) L.push([_("المتوفر بس", "In stock only"), "gmfout"]); if (F.lo || F.hi) L.push([`${mt(F.lo || rng(lbase(S.arg))[0])} – ${mt(F.hi || rng(lbase(S.arg))[1])}`, "gmfp"]); return L.length ? `<div class="gmch">${L.map(x => `<button data-a="${x[1]}">${x[0]} ${ico("x")}</button>`).join("")}<button class="lk" data-a="gmclr0">${_("امسح الكل", "Clear all")}</button></div>` : ""; };
const dens = () => { const g = S.ui.gmg || ""; return `<div class="gmdv" role="group" aria-label="${_("طريقة العرض", "View")}">${[["2", "grid2"], ["3", "grid3"], ["4", "grid4"]].map(x => `<button class="ic gmdg" data-a="gmg:${x[0]}" aria-pressed="${g === x[0] || (!g && x[0] === "3")}" aria-label="${_(`${x[0]} في الصف`, `${x[0]} a row`)}">${ic(x[1])}</button>`).join("")}</div>`; };
const listIn = a => {
  const all = sortBy(fit(lbase(a)), F.so), n = all.length, c = Math.max(1, Math.ceil(n / PER)); if (F.pg > c) F.pg = c; const pg = F.pg, from = (pg - 1) * PER, l = all.slice(from, from + PER);
  return `<div class="gmtl"><button class="gmfo" data-a="gmfil">${ic("filt")} ${_("فلترة", "Filter")}${nF() ? ` <b>${num(nF())}</b>` : ""}</button><p class="gmct" aria-live="polite">${n ? nP(n) : _("مافيش نتايج", "No results")}</p>${dens()}<label class="gmso">${ic("sort")}<span class="sr">${_("الترتيب", "Sort")}</span><select data-c="gmso" aria-label="${_("الترتيب", "Sort")}">${SORTS.map(y => `<option value="${y[0]}"${F.so === y[0] ? " selected" : ""}>${_(y[1], y[2])}</option>`).join("")}</select>${ico("down", "gmdn")}</label></div>${chipsOn()}${n ? grid(l, S.ui.gmg || "") + pages(n, pg, PER) : `<div class="gmemp">${cloud("em")}<p>${_("مافيش قطع بالاختيارات دي.", "Nothing matches these choices.")}</p>${nF() ? `<button class="gho" data-a="gmclr0">${_("امسح الاختيارات", "Clear the choices")}</button>` : ""}</div>`}`;
};
const filtSheet = () => `<div class="in gmfsh">${filtH(S.arg) || `<p class="mutp">${_("مافيش فلاتر هنا.", "No filters here.")}</p>`}</div><div class="gmffo"><button class="gho" data-a="gmclr1"${nF() ? "" : " disabled"}>${_("امسح", "Clear")}</button><button class="cta gmcta" data-a="close">${_(`اعرض النتايج (${num(fit(lbase(S.arg)).length)})`, `Show results (${num(fit(lbase(S.arg)).length)})`)}</button></div>`;

/* ---- a piece's page ---- */
const ui = p => S.ui.gmP === p.id ? S.ui.gm0 : (S.ui.gmP = p.id, S.ui.gm0 = { i: null, q: mnOf(p) });
const galL = p => p.im.filter(Boolean).slice(0, 12);
const galAt = p => { const u = ui(p), L = galL(p); if (u.i != null && L[u.i]) return u.i; const x = window.imOf(p, sel(p)), k = x ? L.findIndex(y => y.p === x.p) : -1; return k < 0 ? 0 : k; };
const vImg = p => { const ci = colI(p), s = sel(p); if (ci < 0 || !s[ci]) return null; const v = p.vs.find(x => x.vals[ci] === s[ci] && x.im); return v && !galL(p).some(y => y.p === v.im) ? { p: v.im, w: 1, h: 1, a: pnt(p) } : null; };
const gal = p => { const L = galL(p), vi = vImg(p), k = galAt(p), x = vi || L[k]; return `<div class="gmga${L.length > 1 ? "" : " one"}" style="--fl:var(--p${toneP(p)})">${x ? `<figure class="gmgm"><button data-a="zoom:${p.id}:${Math.max(0, p.im.findIndex(y => y && y.p === x.p))}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(x, pnt(p), "", "(min-width:1000px) 46vw, 100vw")}</button>${flag(p, varOf(p, sel(p)))}${L.length > 1 ? `<button class="ic gmgn p" data-a="gmgn:-1" aria-label="${_("الصورة اللي قبلها", "Previous picture")}">${ico("back", "fl")}</button><button class="ic gmgn n" data-a="gmgn:1" aria-label="${_("الصورة اللي بعدها", "Next picture")}">${ico("next", "fl")}</button>` : ""}</figure>` : `<figure class="gmgm">${noPic(p, 1)}${flag(p, null)}</figure>`}${L.length > 1 ? `<div class="gmthm" data-k="gmthm">${L.map((y, j) => `<button data-a="gmgi:${j}" aria-pressed="${!vi && j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(y, "", "", "100px")}</button>`).join("")}</div>` : ""}</div>`; };
/* «إحساس القطعة»: the fabric (or its composition), how it feels, its fit; only what the owner filled */
const feelBox = p => { const l = matOf(p), c = compOf(p), fe = feelOf(p), x = X(p); if (!l.length && !c && !fe.length && !has2(x.fit)) return "";
  return `<div class="gmfb"><b class="gmfbh">${_("إحساس القطعة", "How it feels")}</b>${l.length || c ? `<p class="gmfbm">${ic("cloud")}<span>${c ? esc(c) : l.map(matN).join(_("، ", ", "))}</span></p>` : ""}${fe.length ? `<ul class="gmfbl">${fe.map(k => `<li>${ic(feelX(k)[3])}${feelN(k)}</li>`).join("")}</ul>` : ""}${has2(x.fit) ? `<p class="gmfbf"><span>${_("القصّة والمقاس", "Fit")}</span>${esc(tx2(x.fit))}</p>` : ""}</div>`; };
const facts = p => { const x = X(p), L = [], k = CATS[p.c]; if (k) L.push([_("القسم", "Section"), E(k.n)]); if (matOf(p).length) L.push([_("الخامة", "Fabric"), matOf(p).map(matN).join(_("، ", ", "))]); if (compOf(p)) L.push([_("التركيب", "Composition"), esc(compOf(p))]); if (feelOf(p).length) L.push([_("الإحساس", "Feel"), feelOf(p).map(feelN).join(_("، ", ", "))]); if (has2(x.fit)) L.push([_("القصّة", "Fit"), esc(tx2(x.fit))]); return L; };
const relL = p => { const own = p.rel.map(P).filter(x => x && x.av && x !== p); if (own.length) return own.slice(0, 12); const z = new Set(window.inCat(p.top || p.c)); return t.P.filter(x => x !== p && x.av && z.has(x)).sort((a, b) => b.sd - a.sd).slice(0, 12); };
const totH = p => { const u = ui(p), v = varOf(p, sel(p)), base = v ? v.pr : p.pr, had = C().filter(l => l.id === p.id).reduce((s, l) => s + l.q, 0); return `<p class="gmpt0"><span>${num(u.q)} × ${m(base)}</span><b>${m(base * u.q)}</b></p>${had ? `<p class="gmhad">${_(`في سلتك ${num(had)} منها`, `${num(had)} already in your bag`)}</p>` : ""}`; };
const qtyBox = p => { const u = ui(p); return `<div class="gmqx"><label for="gmpq">${_("الكمية", "Quantity")}</label><div class="gmqxr"><span class="gmqs"><button class="ic" data-a="gmq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><input id="gmpq" type="text" inputmode="numeric" dir="ltr" maxlength="3" autocomplete="off" value="${u.q}" data-i="gmpq" data-c="gmpqc" aria-label="${_("الكمية", "Quantity")}"><button class="ic" data-a="gmq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><div id="gmpt" aria-live="polite">${totH(p)}</div></div></div>`; };
/* «نسّقها مع»: a top shows the bottoms (those in a «بكدج» with it first, marked with the set's price), a bottom shows the tops */
const matchL = p => { if (!isTop(p) && !isBot(p)) return []; const other = t.P.filter(x => x !== p && x.av && x.im[0] && (isTop(p) ? isBot(x) : isTop(x))); return other.map(x => ({ x, k: pairOf(p, x) })).sort((a, b) => (!!b.k - !!a.k) || (b.x.sd - a.x.sd)).slice(0, 10); };
const matchSec = p => { if (O("mix", true) === false || CATL) return ""; const L = matchL(p); if (!L.length) return ""; return `<section class="gmw gmsec gmmatch">${head(_("نسّقها مع", "Match it with"), "", isTop(p) ? _("بنطلونات وجوجرز تمشي معاها", "Bottoms that go with it") : _("توبات وهوديز تمشي معاها", "Tops that go with it"))}${rail("rmatch", L.map(o => o.x), q => { const o = L.find(y => y.x === q); return o && o.k && +o.k.o.r.price < p.lo + q.lo ? card(q).replace('<div class="gmi">', `<div class="gmi"><em class="gmset in">${_(`مع «${esc(pnt(p))}» بـ ${m(+o.k.o.r.price)}`, `With “${esc(pnt(p))}” for ${m(+o.k.o.r.price)}`)}</em>`) : card(q); })}</section>`; };
/* a set this piece is in: the other pieces, the set's price against the pieces' sum, one button */
const setCard = (x, me) => { const sum = sumOf(x.l), pr0 = +x.o.r.price, save = sum - pr0, others = x.l.filter(p => p !== me); return `<article class="gmsc"><div class="gmscp n${Math.min(x.l.length, 3)}">${x.l.slice(0, 3).map(p => `<a ${lnk(p)} aria-label="${esc(pnt(p))}" style="--fl:var(--p${toneP(p)})">${p.im[0] ? im(p.im[0], "", "", "160px") : noPic(p)}</a>`).join("")}</div><div class="gmsci"><h3>${esc(_(x.o.n))}</h3><p class="gmscn">${(me ? others : x.l).map(p => `<a ${lnk(p)}>${pn(p)}</a>`).join('<i aria-hidden="true">+</i>')}</p><p class="gmscz"><b>${m(pr0)}</b>${save > 0 ? ` <s>${m(sum)}</s> <em class="gmsv">${_(`وفّر ${m(save)}`, `Save ${m(save)}`)}</em>` : ""}</p>${cd(x.o.u)}<button class="gho gmscb" data-a="gmsetadd:${x.o.i}">${ico("bag")} ${_("ضيف الطقم", "Add the set")}</button></div></article>`; };
const setsP = p => { const pk = packsWith(p); return pk.length ? `<section class="gmw gmsec gmsetsp">${head(_("كمّلها بطقم", "Complete the set"), "", _("القطعة دي جزء من طقم بسعر واحد", "This piece comes in a set at one price"))}<div class="gmscs">${pk.map(x => setCard(x, p)).join("")}</div></section>` : ""; };
const tabs = p => { const k = S.ui.gmtab || "d", f = facts(p), d = descr(p), sp = specs(p), x = X(p), care = has2(x.care); const T0 = [["d", _("الوصف", "Description")], ...(f.length || sp || care ? [["s", _("الخامة والغسيل", "Fabric & washing")]] : []), ["r", _("التقييمات", "Reviews") + (p.rv ? ` (${num(p.rv)})` : "")]], cur0 = T0.some(y => y[0] === k) ? k : "d";
  const panel = (id, body) => `<div class="gmtp" role="tabpanel" id="gmtp-${id}" aria-labelledby="gmtb-${id}"${cur0 === id ? "" : " hidden"}>${body}</div>`;
  return `<section class="gmw gmtabs"><div class="gmtbh" role="tablist">${T0.map(y => `<button role="tab" id="gmtb-${y[0]}" data-a="gmtab:${y[0]}" aria-selected="${y[0] === cur0}" aria-controls="gmtp-${y[0]}">${y[1]}</button>`).join("")}</div>${panel("d", d || (p.full ? `<p class="mutp">${_("مافيش وصف لسه.", "No description yet.")}</p>` : `<div class="gmsk0" aria-hidden="true"><i></i><i></i><i></i></div>`))}${f.length || sp || care ? panel("s", `${f.length ? `<table class="tbl gmfx0"><tbody>${f.map(y => `<tr><th>${y[0]}</th><td>${y[1]}</td></tr>`).join("")}</tbody></table>` : ""}${care ? `<p class="gmcr0">${ic("drop")}<span><b>${_("طريقة الغسيل", "How to wash it")}</b>${esc(tx2(x.care))}</span></p>` : ""}${sp}`) : ""}${panel("r", revBox(p) || `<p class="mutp">${_("لسه مفيش تقييمات للقطعة دي.", "No reviews for this piece yet.")}</p>`)}</section>`; };
const bbT = p => { const v = varOf(p, sel(p)); return `${m((v ? v.pr : p.pr) * ui(p).q)}<small>${num(ui(p).q)} × ${pn(p)}</small>`; };
const buyBar = p => p.av && !CATL ? `<div class="gmbb" id="gmbb"><p id="gmbbt">${bbT(p)}</p><button class="cta gmcta" data-a="gmbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : "";
const pdp = p => {
  const s = sel(p), v = varOf(p, s), k = CATS[p.c], up = k && k.p && CATS[k.p], st = stockLine(p, v), d0 = _(p.d) ? String(_(p.d)).split("\n")[0] : "", pc = off(p, v);
  const status = !p.av ? `<p class="gmav0 no">${_("خلصت الكمية دلوقتي", "Sold out now")}</p>` : st || "";
  return `<div class="gmw">${crumb([...(up ? [ll(up.id, "", E(up.n))] : []), ...(k ? [ll(k.id, "", E(k.n))] : []), `<b>${pn(p)}</b>`])}</div><div class="gmw gmpd"><div class="gmpv">${gal(p)}</div><div class="gmpb">${k ? ll(k.id, "gmkl", E(k.n)) : ""}<h1 class="gmpn">${pn(p)}</h1>${p.rv ? `<button class="gmrw lk" data-a="gmtab:r:1">${stars(p.rt)}<small>${_(`${num(p.rv)} تقييم`, `${num(p.rv)} reviews`)}</small></button>` : ""}<div class="gmprl">${pr(p, s)}${pc ? `<b class="gmof0">-${num(pc)}%</b>` : ""}</div>${cd(p.u)}${feelBox(p)}${status}${d0 ? `<p class="gmsd0">${esc(d0.slice(0, 240))}</p>` : ""}${optsUI(p)}${p.av && !CATL ? `${qtyBox(p)}<div class="gmbuy"><button class="cta gmcta" data-a="gmbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button>${heart(p, "ic gmsq")}</div><button class="gho w gmnow" data-a="gmnow:${p.id}">${_("اطلب دلوقتي", "Order now")}</button>` : ""}${waBuy(p)}${promise()}<div class="gmshr"><span>${_("شارك", "Share")}:</span>${share(p)}<button class="lk" data-a="ask:${p.id}">${ico("chat")} ${_("اسأل عن القطعة", "Ask about it")}</button></div></div></div>${matchSec(p)}${setsP(p)}${tabs(p)}${(() => { const r = relL(p); return r.length ? `<section class="gmw gmsec">${head(_("ممكن يعجبك كمان", "You may also like"))}${rail("rrel", r)}</section>` : ""; })()}${buyBar(p)}`;
};
const pdpFix = p => { const e = $("gmpt"); if (e) e.innerHTML = totH(p); const b = $("gmbbt"); if (b) b.innerHTML = bbT(p); };
const setQ = (p, n, typed) => { const u = ui(p), v = varOf(p, sel(p)), c = cap(p, v); n = Math.floor(+digits(n) || 0); if (n > c) { n = c; toast(_(`أقصى كمية ${num(c)}`, `Most you can order: ${num(c)}`)); } u.q = Math.max(mnOf(p), n); if (!typed) { const i = $("gmpq"); if (i) i.value = u.q; } if (sheetOpen()) RS(); else pdpFix(p); };

/* ---- the bag: what completes a set, the totals from the server ---- */
const govSel = () => { const G = window.GEO_ ? window.GEO_() : null; return `<label class="fl gmgv">${_("الشحن لـ", "Deliver to")}<select data-c="gmgov" aria-label="${_("المحافظة", "Governorate")}"><option value="">${_("اختار المحافظة", "Choose the governorate")}</option>${(G || []).map(x => { const z = (SH.ship.zones || []).find(y => y.g === x.id); return `<option value="${x.id}"${+S.co.gov === x.id ? " selected" : ""}${z && z.off ? " disabled" : ""}>${E(x.n)}${z && z.off ? _(" (مابنوصّلش)", " (no delivery)") : ""}</option>`; }).join("")}</select></label>`; };
const cpnBox = () => { const b = bill(); return `<div class="gmcp"><label for="cp">${_("معاك كود خصم؟", "Have a coupon?")}</label><div class="gmcpf"><input id="cp" value="${esc(S.cpn || "")}" placeholder="${_("الكود", "The code")}" autocomplete="off"${b.cpn ? " readonly" : ""}><button class="gho" data-a="cpn">${b.cpn ? _("شيل الكود", "Remove") : _("طبّق", "Apply")}</button></div>${S.qErr && S.cpn && !b.cpn ? `<p class="err">${esc(said(S.qErr))}</p>` : ""}</div>`; };
const packHint = L => { const ids = new Set(L.map(l => String(l.id))); return packs().map(x => { const inn = x.l.filter(p => ids.has(p.id)), miss = x.l.filter(p => !ids.has(p.id)); if (!inn.length) return ""; if (!miss.length) return `<p class="gmph ok">${ic("set")}<span>${_(`«${esc(_(x.o.n))}» كامل في سلتك: بيتحسب بسعر الطقم.`, `“${esc(_(x.o.n))}” is complete: it's charged at the set's price.`)}</span></p>`; return `<div class="gmph">${ic("set")}<span>${_(`ضيف ${miss.map(p => "«" + pnt(p) + "»").join(" و")} وخد «${esc(_(x.o.n))}» كله بـ ${m(x.o.r.price)}.`, `Add ${miss.map(p => "“" + pnt(p) + "”").join(" and ")} and get “${esc(_(x.o.n))}” for ${m(x.o.r.price)}.`)}</span><span class="gmphb">${miss.map(p => `<button class="gho sm" data-a="gmadd:${p.id}">${ico("plus")} ${pn(p)}</button>`).join("")}</span></div>`; }).join(""); };
const cartP = () => {
  const L = C(); if (!L.length) return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]))}<div class="gmw gmemp big">${cloud("em")}<p>${_("السلة فاضية لسه.", "Your bag is empty.")}</p><a class="cta gmcta" href="${url("list", "all")}" data-a="go:list:all">${_("اتسوّق دلوقتي", "Shop now")}</a>${mixOn() ? `<button class="gho" data-a="gmjump:gmmix">${mixT()}</button>` : ""}</div>${seenSec()}`;
  return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]), nP(cn()))}<div class="gmw gmcart"><div class="gmcl0">${packHint(L)}<ul class="gmln">${L.map(l => { const p = P(l.id); return `<li class="gmlr${l.err ? " bad" : ""}" style="--fl:var(--p${toneP(p)})"><a class="gmli" ${lnk(p)}>${im(l.im || p.im[0], "", "", "110px")}</a><div class="gmlt"><a class="gmlnm" ${lnk(p)}>${pn(p)}</a>${(l.o || []).length ? `<small>${(l.o || []).map(x => esc(_(x))).join(_("، ", ", "))}</small>` : ""}<span class="gmlp">${l.old > l.pr ? `<s>${m(l.old)}</s> ` : ""}${m(l.pr)}</span>${l.err ? `<small class="err">${errT(l.err)}</small>` : ""}</div><div class="gmlq"><span class="stp gmlqs"><button data-a="q:${l.i}:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${num(l.q)}</b><button data-a="q:${l.i}:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><b>${m(l.pr * l.q)}</b></div><button class="ic gmlx" data-a="gmrm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("trash")}</button></li>`; }).join("")}</ul><div class="gmcb"><a class="gho gmcon" href="${url("list", "all")}" data-a="go:list:all">${ico("back", "fl")} ${_("كمّل تسوّق", "Continue shopping")}</a></div>${upBox(3)}</div><aside class="gmtot"><h2>${_("ملخّص الطلب", "Order summary")}</h2>${freeBar()}${govSel()}${cpnBox()}${totals()}<button class="cta gmcta w" data-a="bagco">${_("كمّل الطلب", "Checkout")}</button>${waCart()}</aside></div>`;
};

/* ---- the footer (the night after the day's sky), and on a phone a bar of the main ways ---- */
const dock = () => { const v = S.view, I0 = (a, ic0, h, x) => `<a ${a}${x ? ` ${x}` : ""}>${ic(ic0)}<span>${h}</span></a>`; return `<nav class="gmdk" aria-label="${_("التنقل", "Navigation")}">${I0(`href="${url("home")}" data-a="go:home"`, "home", _("الرئيسية", "Home"), v === "home" ? 'aria-current="page"' : "")}${I0(t.cats.length > 1 ? `href="${url("cats")}" data-a="go:cats"` : `href="${url("list", "all")}" data-a="go:list:all"`, "cats", _("الأقسام", "Shop"), v === "cats" || v === "list" ? 'aria-current="page"' : "")}<button data-a="search">${ico("search")}<span>${_("بحث", "Search")}</span></button><a href="${url("fav")}" data-a="go:fav"${v === "fav" ? ' aria-current="page"' : ""}>${ico("heart")}<span>${_("المفضلة", "Wish list")}</span><i class="gmfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${CATL ? "" : `<button class="bagb" data-a="cart"${v === "cart" ? ' aria-current="page"' : ""}>${ico("bag")}<span>${_("السلة", "Bag")}</span><i class="n" data-n hidden>0</i></button>`}</nav>`; };
const ft0 = v => {
  const f = LK().footer || {}, pp = f.parts || {}, c = SH.contact || {}, lg = SH.legal || {}, pages0 = (SH.pages || []).filter(x => x.f), links = (f.links || []).filter(x => x.on !== false);
  const news = SH.news ? `<div class="gmnw"><div class="gmw"><div><b>${_("القطع الجديدة والعروض", "New pieces and offers")}</b><small>${_("على الواتساب أول بأول", "On WhatsApp as they come")}</small></div>${newsForm()}</div></div>` : "";
  const col = (ti, body) => body ? `<div class="gmfc0"><h4>${ti}</h4><ul>${body}</ul></div>` : "";
  const li = h => `<li>${h}</li>`;
  const shop = (links.length ? links.map(x => li(mLink(x.t === "cat" && CATS[x.id] ? { cat: CATS[x.id] } : x))) : t.cats.slice(0, 6).map(k => li(ll(k.id, "", E(k.n))))).join("") + (sale().length ? li(ll("sale", "", _("العروض", "Offers"))) : "");
  const mine = [mixOn() ? li(`<a href="#gmmix" data-a="gmjump:gmmix">${mixT()}</a>`) : "", li(`<a href="${url("fav")}" data-a="go:fav">${_("المفضلة", "Wish list")}</a>`), CATL ? "" : li(`<a href="${url("cart")}" data-a="cart">${_("السلة", "Bag")}</a>`), (S.cmp || []).length ? li(`<a href="${url("compare")}" data-a="go:compare">${_("المقارنة", "Compare")}</a>`) : "", CATL ? "" : li(`<a href="${url("track")}" data-a="go:track">${_("طلبي فين؟", "Track my order")}</a>`), SH.acct ? li(`<a href="${url("account")}" data-a="go:account">${_("حسابي", "My account")}</a>`) : "", window.RW ? window.RW.foot() : ""].join("");
  const info = pages0.map(x => li(`<a href="${url("page", x.s)}" data-a="go:page:${x.s}">${E(x.t)}</a>`)).join("");
  const ct = [c.address ? li(`<span class="gmfi">${ico("pin")}</span><span>${esc(c.address)}</span>`) : "", c.phone ? li(`<span class="gmfi">${ico("phone")}</span><a href="tel:${esc(c.phone)}" dir="ltr">${esc(c.phone)}</a>`) : "", c.wa ? li(`<span class="gmfi">${ico("wa")}</span><a href="${wa()}" target="_blank" rel="noopener">${_("واتساب", "WhatsApp")}</a>`) : "", c.email ? li(`<span class="gmfi">${ic("mail")}</span><a href="mailto:${esc(c.email)}" dir="ltr">${esc(c.email).replace("@", "<wbr>@")}</a>`) : "", c.hours ? li(`<span class="gmfi">${ico("clock")}</span><span>${esc(c.hours)}</span>`) : ""].join("");
  const so = soc();
  const about = pp.about !== false && _(f.about || ["", ""]) ? `<div class="gmfc0 gmfa">${brand("gmwm")}<p>${E(f.about)}</p>${pp.social !== false ? so : ""}</div>` : pp.social !== false && so ? `<div class="gmfc0 gmfa">${brand("gmwm")}${so}</div>` : "";
  return `<footer class="gmft">${news}<div class="gmw gmfg0">${about}${pp.links !== false ? col(_("الأقسام", "Sections"), shop) : ""}${col(_("طلباتك", "Your orders"), mine)}${col(_("معلومات", "Information"), info)}${pp.contact !== false && ct ? `<div class="gmfc0 gmfct"><h4>${_("كلّمنا", "Contact us")}</h4><ul>${ct}</ul></div>` : ""}</div><div class="gmfb1"><div class="gmw"><p class="leg">${lg.seller ? `${_("البايع", "Seller")}: ${esc(lg.seller)}${lg.address ? "، " + esc(lg.address) : ""}${lg.phone ? " · " + esc(lg.phone) : ""}${lg.reg ? ` · ${_("سجل تجاري", "Commercial register")} ${esc(lg.reg)}` : ""}${lg.tax ? ` · ${_("بطاقة ضريبية", "Tax card")} ${esc(lg.tax)}` : ""}<br>` : ""}<span>© ${esc(_(SH.name))} · ${_("متجر على", "A store on")} <a href="https://sellystore.online" target="_blank" rel="noopener">SellyStore</a></span></p>${pp.pay !== false && !CATL && (!SH.pay || SH.pay.cod) ? `<p class="payk">${ico("cash")} ${_("الدفع كاش عند الاستلام", "Cash on delivery")}</p>` : ""}</div></div>${v === "p" || v === "co" ? "" : dock()}</footer>`;
};

/* ---- windows: the quick chooser, and several pieces at once (a set, or the two of «نسّق طقمك») ---- */
const qv = p => { const s = sel(p); return `<div class="in gmqw"><a class="gmqvi" ${lnk(p)} style="--fl:var(--p${toneP(p)})">${(vImg(p) || p.im[0]) ? im(vImg(p) || window.imOf(p, s) || p.im[0], pnt(p), "", "320px") : noPic(p)}</a><div class="gmqvb">${feelBox(p)}<div class="gmprl">${pr(p, s)}</div>${optsUI(p)}${p.av ? `${qtyBox(p)}<div class="gmbuy"><button class="cta gmcta" data-a="gmbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : ""}<a class="lk" ${lnk(p)}>${_("كل التفاصيل", "Full details")} ${ico("next", "fl")}</a></div></div>`; };
const manyL = () => { const st = S.ui.gmmk || {}; if (st.id) { const x = packs().find(y => String(y.o.i) === String(st.id)); return x ? { l: x.l, x } : null; } const l = (st.ids || []).map(P).filter(p => p && p.av); return l.length ? { l, x: null } : null; };
const manySheet = () => { const st = S.ui.gmmk || {}, g = manyL(); if (!g) return `<p class="mutp">${_("القطع دي مش متاحة دلوقتي.", "These pieces aren't available now.")}</p>`; const ch = st.v || (st.v = {}); let sum = 0; const rows = g.l.map(p => { const vs = p.vs.filter(v => v.can); if (!ch[p.id] || !vs.some(v => v.id === ch[p.id])) ch[p.id] = (vs[0] || {}).id; const v = vs.find(y => y.id === ch[p.id]); sum += v ? v.pr : p.lo; return `<li class="gmls"><span class="gmlsi" style="--fl:var(--p${toneP(p)})">${p.im[0] ? im(p.im[0], "", "", "72px") : noPic(p)}</span><span class="gmlst"><b>${pn(p)}</b>${p.o.length && vs.length > 1 ? `<select data-c="gmslv:${p.id}" aria-label="${esc(pnt(p))}">${vs.map(y => `<option value="${y.id}"${y.id === ch[p.id] ? " selected" : ""}>${esc(vLabel(p, y))}</option>`).join("")}</select>` : p.o.length ? `<small>${esc(v ? vLabel(p, v) : "")}</small>` : ""}</span><span class="gmlsp">${m(v ? v.pr : p.lo)}</span></li>`; }).join(""); const pr0 = g.x ? +g.x.o.r.price : 0;
  return `<div class="in gmsks"><ul>${rows}</ul><p class="gmlsz"><span>${g.x ? _("الطقم كله", "The whole set") : _("المجموع", "Together")}</span><b>${m(g.x ? Math.min(pr0, sum) : sum)}</b>${g.x && sum > pr0 ? `<s>${m(sum)}</s>` : ""}</p>${g.x ? `<p class="mutp">${_("سعر الطقم بيتحسب في السلة لما القطع كلها تبقى فيها.", "The set's price applies in the bag once every piece is in it.")}</p>` : ""}<button class="cta gmcta w" data-a="gmmanygo">${ico("bag")} ${g.x ? _("ضيف الطقم للسلة", "Add the set") : _("ضيف الاتنين للسلة", "Add both to bag")}</button></div>`; };
const bump = () => QA("#st .bagb .n").forEach(e => { e.classList.remove("gmbump"); void e.offsetWidth; e.classList.add("gmbump"); });
const added = (p, n) => { bump(); toast(_(`اتضاف ${num(n)} من ${esc(pnt(p))} للسلة`, `${num(n)} × ${esc(pnt(p))} is in your bag`), _("شوف السلة", "View bag"), "cart"); };
const addOne = (p, el) => {
  if (!p) return; if (!p.av) return A.go("p", p.id); if (needsPick(p)) return t.act.gmqv(p.id);
  const c = el && el.closest && el.closest("[data-p],li"), n = mnOf(p); if (buy(p, { q: n, from: c && c.querySelector("img"), quiet: 1 })) { added(p, n); if (S.view === "cart") R(true); }
};
/* several pieces into the bag: straight in when none needs a choice, else one window with a choice for each */
const addMany = (st, title) => { S.ui.gmmk = { ...st, v: {} }; const g = manyL(); if (!g) return; if (g.l.every(p => !p.o.length || p.vs.filter(v => v.can).length === 1)) return t.act.gmmanygo(); sheet(manySheet, "mid", title, "gmmko"); };
const welcome = () => { const code = welCode(); if (!code || BOOT.demo || ls.get("gm-wel", 0) || $("gmwel") || S.view === "co") return; clearTimeout(welcome.t); welcome.t = setTimeout(() => { if ($("gmwel") || ls.get("gm-wel", 0) || S.view === "co" || !$("st")) return; const e = document.createElement("aside"); e.id = "gmwel"; e.className = "gmwel" + (botLeft() ? " r" : ""); e.setAttribute("role", "status"); e.setAttribute("aria-label", _("رسالة ترحيب", "Welcome")); e.innerHTML = `<button class="ic gmwx" data-a="gmwx" aria-label="${_("إغلاق", "Close")}">${ico("x")}</button><b>${_(`أهلاً بيك في ${esc(_(SH.name))}`, `Welcome to ${esc(_(SH.name))}`)}</b><p>${esc(_(O("wtext", ["خصم على أول طلب ليك. اكتب الكود ده في السلة.", "A discount on your first order. Type this code in your bag."])))}</p><div class="gmwlc"><code dir="ltr">${esc(code)}</code><button class="cta gmcta" data-a="gmuse:${esc(code)}">${_("حطّه في سلتي", "Use it")}</button></div><button class="lk gmwno" data-a="gmwx">${_("مش دلوقتي", "Not now")}</button>`; $("st").appendChild(e); if (innerWidth < 700) { e.classList.add("top"); const sc = $("sc"), pos = () => { if (!e.isConnected) { if (sc) sc.removeEventListener("scroll", pos); return; } const h = Q("#st .gmhd"); e.style.top = Math.max(8, (h ? h.getBoundingClientRect().bottom : 0) + 8) + "px"; }; pos(); if (sc) sc.addEventListener("scroll", pos, { passive: true }); } }, 2600); };
const botLeft = () => { try { const c = window.SellybotChat, b = c && c.host && c.host.shadowRoot.querySelector(".launcher").getBoundingClientRect(); return !!(b && b.width && b.left < innerWidth / 2); } catch (e) { return false; } };
const useCode = code => { S.cpn = code; ls.set("ss-cpn", code); S.qErr = null; requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); };
const SX = {}; let SV = "";
addEventListener("scroll", e => { const k = e.target && e.target.dataset && e.target.dataset.k; if (k) SX[k] = e.target.scrollLeft; }, true);
const rowsX = () => { const v = S.view + S.arg; if (v !== SV) { SV = v; for (const k in SX) delete SX[k]; } QA("#st [data-k]").forEach(e => { const k = e.dataset.k, c = Q("[aria-current=true],[aria-current=page],[aria-pressed=true],[aria-selected=true]", e); if (SX[k] != null) e.scrollLeft = SX[k]; else if (c && e.scrollWidth > e.clientWidth + 2) { const r = c.getBoundingClientRect(), q = e.getBoundingClientRect(); e.scrollLeft += r.left + r.width / 2 - q.left - q.width / 2; } }); };
const favMark = () => { const n = favN(); QA("#st [data-fn]").forEach(e => { e.textContent = num(n); e.hidden = !n; }); };
const reL = () => { if (S.view !== "list") return; const y = $("sc").scrollTop; R(true); $("sc").scrollTop = y; if (sheetOpen()) RS(); };
const toTop = () => { const e = Q("#st .gmlist"), s = $("sc"); if (e && s && e.getBoundingClientRect().top < 0) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 90, behavior: still() ? "instant" : "smooth" }); };
const railFit = () => QA("#st .gmrt").forEach(r => { const f = () => { const w = r.scrollWidth - r.clientWidth, x = Math.abs(r.scrollLeft), p = r.parentNode.classList; p.toggle("fit", w <= 2); p.toggle("at0", x <= 2); p.toggle("at1", x >= w - 2); }; f(); if (!r._gm) { r._gm = 1; r.addEventListener("scroll", f, { passive: true }); } });
/* a menu that doesn't fit beside the name and the icons isn't cut: the menu button takes its place */
const navFit = () => { const h = Q("#st .gmhd"), n = Q("#st .gmnav"); if (!h || !n) return; h.classList.remove("tight"); if (getComputedStyle(n).display !== "none" && n.scrollWidth > n.clientWidth + 2) h.classList.add("tight"); };
/* the one moment of motion nobody asked for: the pile drops softly onto the cloud once a visit (never with motion off) */
const drop = () => { const r = Q("#st .gmhero.drop"); if (!r) return; if (still()) { r.classList.remove("drop"); return; } if (!DROP) DROP = Date.now(); clearTimeout(drop.t); drop.t = setTimeout(() => { const h = Q("#st .gmhero"); if (h) h.classList.remove("drop"); }, Math.max(0, 1600 - (Date.now() - DROP))); };
/* the owner's announcement lines take turns on the bar */
const ann = () => {
  const a = Q("#st .annb:not(.vac):not(.seab):not(.gman)"); if (!a) return; const L = (a.textContent || "").split(/\s*[|•]\s*/).map(s => s.trim()).filter(Boolean); a.classList.add("gman"); if (L.length < 2) return;
  a.innerHTML = `<span class="gmat" aria-hidden="true">${L.map((s, i) => `<span${i ? "" : ' class="on"'}>${esc(s)}</span>`).join("")}</span><span class="sr">${esc(L.join(" · "))}</span>`;
  if (!ann.t) ann.t = setInterval(() => { if (still() || document.visibilityState !== "visible") return; const l = QA("#st .gman .gmat > span"); if (l.length < 2) return; const i = l.findIndex(e => e.classList.contains("on")); l.forEach(e => e.classList.remove("on")); l[(i + 1) % l.length].classList.add("on"); }, 4200);
};
/* the countdowns on the offer cards: from the end the owner set on a timed offer or a code, each second */
const tick = () => { const L = QA("#st .gmofc[data-u] b"); if (!L.length) return; const now = Date.now() / 1000; L.forEach(b => { const s = Math.max(0, Math.floor(+b.parentNode.dataset.u - now)), d = Math.floor(s / 86400), h = Math.floor(s % 86400 / 3600), mi = Math.floor(s % 3600 / 60), sc = s % 60, p2 = x => String(x).padStart(2, "0"); const v = (d ? _(d === 1 ? "يوم و " : d === 2 ? "يومين و " : `${num(d)} ${d <= 10 ? "أيام" : "يوم"} و `, `${num(d)}d `) : "") + `${p2(h)}:${p2(mi)}:${p2(sc)}`; if (b.textContent !== v) b.textContent = v; if (s <= 0 && !b.dataset.end) { b.dataset.end = 1; setTimeout(() => { if (S.view === "home") R(true); }, 1500); } }); };
const goList = f => { closeS(true); clrF(); f(); F.at = "lall"; if (S.view === "list" && S.arg === "all") { F.pg = 1; R(true); toTop(); } else A.go("list", "all"); };
const swapCard = (c, p) => { const n = document.createElement("div"); n.innerHTML = card(p); c.replaceWith(n.firstElementChild); };
const jump = id => { closeS(true); const go = () => { const e = $(id), s = $("sc"); if (e && s) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 90, behavior: still() ? "instant" : "smooth" }); }; if (S.view === "home") go(); else { A.go("home"); setTimeout(go, 350); } };
const reMix = () => { const e = $("gmmix"); if (!e) return; const n = document.createElement("div"); n.innerHTML = mixSec(); const x = n.firstElementChild; if (x) { e.replaceWith(x); rowsX(); } };

Object.assign(t, {
  init() {
    window.grid = grid; window.card = card; S.ui.gmg = ls.get("ghayma-g", "") || "";
    if (!window.__ghaymaK) { window.__ghaymaK = 1; addEventListener("resize", () => { if (S.view === "home") rowsX(); railFit(); }); setInterval(tick, 1000); if (document.fonts && document.fonts.addEventListener) document.fonts.addEventListener("loadingdone", () => navFit()); }
  },
  hd: () => `<header class="gmhd"><div class="gmw"><div class="gmh0">${hb.menu()}${brand("gmwm")}${navL()}<div class="gmut">${hb.search()}<a class="ic gmfh" href="${url("fav")}" data-a="go:fav" aria-label="${_("المفضلة", "Wish list")}">${ico("heart")}<i class="gmfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${hb.lang()}${hb.theme()}${hb.bag()}</div></div></div></header>`,
  home: () => `${hero()}${bentoSec()}${offSec()}${mixSec()}${feelSec()}${softSec()}${bestSec()}${priceSec()}${saleSec()}${revSec()}${faqSec()}<div class="gmw gmsx">${secs(["cats", "best", "new", "sale", "slider", ...(O("faq", true) !== false && faqL().length >= 2 ? ["faq"] : []), ...(O("soft", true) !== false && softL().length >= 2 && !rowsOf("softR", ["t", "te"]).length && !(softL()[0] || {}).k ? ["trust"] : [])])}</div>${t.P.length && feelRowL("").length < 2 ? allBand() : ""}${seenSec()}`,
  list: a => {
    const k = CATS[a]; if (F.at !== "l" + a) { F.at = "l" + a; const keep = F.keep; clrF(); F.so = a === "sale" ? "" : F.so; if (keep) { Object.assign(F, keep); F.keep = null; } }
    const ti = k ? E(k.n) : a === "sale" ? _("العروض", "Offers") : _("كل القطع", "Everything"), up = k && k.p && CATS[k.p];
    const fh = filtH(a);
    return `${band(ti, crumb([...(up ? [ll(up.id, "", E(up.n))] : []), `<b>${ti}</b>`]), k && _(k.d || ["", ""]) ? E(k.d) : "", k ? toneK(k) : 0)}${a === "sale" ? `<div class="gmw">${campaign()}</div>` : ""}<div class="gmw gmlist${fh ? "" : " nof"}">${fh ? `<aside class="gmfs" aria-label="${_("الفلاتر", "Filters")}"><div class="gmfsh0"><b>${ic("filt")} ${_("فلترة", "Filter")}</b>${nF() ? `<button class="lk" data-a="gmclr0">${_("امسح", "Clear")}</button>` : ""}</div>${fh}</aside>` : ""}<div class="gmli0" id="gmli">${listIn(a)}</div></div>`;
  },
  pdp,
  cart: cartP,
  ft0,
  got: () => { if (window.sheetOpen && sheetOpen()) RS(); },
  after(v) {
    rowsX(); railFit(); favMark(); ann(); welcome(); navFit();
    if (!navFit.on) { navFit.on = 1; let tm; window.addEventListener("resize", () => { clearTimeout(tm); tm = setTimeout(navFit, 120); }); }
    if (v === "home") { const r = Q("#st .gmhero.hs"); if (r) slider(r); drop(); tick(); }
    if (v === "cart" && C().length && !(window.GEO_ && window.GEO_())) geo().then(() => { if (S.view === "cart") R(true); }).catch(() => { });
  },
  act: {
    gmadd: (id, el) => addOne(P(id), el),
    add: (id, el) => addOne(P(id), el),
    gmqv: id => { const p = P(id); if (!p) return; viewed(p); ui(p); sheet(() => qv(P(id)), "mid", () => pn(P(id)), "gmqvo"); },
    quick: id => t.act.gmqv(id),
    qbuy: id => { const p = P(id); if (!p) return; if (buy(p, {})) { closeS(true); added(p, mnOf(p)); } },
    gmbuy: (id, el) => { const p = P(id), u = ui(p), n = u.q, inQ = el && el.closest && el.closest(".gmqvo"), img = inQ ? Q("#ovl .gmqvi img") : Q("#st .gmgm img"); if (buy(p, { q: n, from: img, quiet: 1 })) { u.q = mnOf(p); if (inQ) closeS(true); R(true); added(p, n); } },
    gmnow: id => { const p = P(id); buy(p, { now: 1, q: ui(p).q }); },
    gmq: d => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.gmP); if (!p) return; setQ(p, ui(p).q + +d); },
    /* a colour picked: the gallery follows it (the colour's own picture), on a card the card is drawn again with it */
    os: (id, gi, vi, el) => { const p = P(id); if (p && S.ui.gmP === p.id && S.ui.gm0) S.ui.gm0.i = null; A.os(id, gi, vi, el); },
    gmcol: (id, gi, vi, el) => { const p = P(id); if (!p) return; const v = p.o[+gi] && p.o[+gi].v[+vi]; if (!v) return; const s = sel(p); s[+gi] = s[+gi] === v[0] ? null : v[0]; const c = el.closest(".gmc"); if (c) { swapCard(c, p); const b = Q(`#st .gmc[data-p="${p.id}"] [data-a="gmcol:${id}:${gi}:${vi}"]`); if (b) b.focus(); } },
    gmgi: j => { const p = P(S.arg); if (!p) return; ui(p).i = +j; const ci = colI(p); if (ci >= 0) { const x = galL(p)[+j], v = x && p.vs.find(y => y.im === x.p); if (v) sel(p)[ci] = v.vals[ci]; } R(true); },
    gmgn: d => { const p = P(S.arg); if (!p) return; const n = galL(p).length; ui(p).i = (galAt(p) + +d + n) % n; R(true); },
    gmtab: (k, jmp) => { S.ui.gmtab = k; QA("#st .gmtbh button").forEach(b => b.setAttribute("aria-selected", String(b.dataset.a === "gmtab:" + k))); QA("#st .gmtp").forEach(e => { e.hidden = e.id !== "gmtp-" + k; }); if (jmp) { const e = Q("#st .gmtabs"), s = $("sc"); if (e) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 90, behavior: still() ? "instant" : "smooth" }); } },
    gmrl: (d, el) => { const r = el.parentNode.querySelector(".gmrt"); if (!r) return; r.scrollBy({ left: +d * (document.getElementById("st").dir === "rtl" ? -1 : 1) * r.clientWidth * .85, behavior: still() ? "instant" : "smooth" }); },
    gmjump: id => jump(id),
    /* «نسّق طقمك»: a top or a bottom picked; only the section is drawn again */
    gmmx: (k, id) => { const st = S.ui.gmMix || (S.ui.gmMix = {}); st[k] = String(id); reMix(); const b = Q(`#gmmix [data-a="gmmx:${k}:${id}"]`); if (b) b.focus(); },
    gmmixadd: () => { const { a, b } = mixPick(); if (!a || !b) return; const x = pairOf(a, b); addMany(x ? { id: String(x.o.i) } : { ids: [a.id, b.id] }, x ? x.o.n : ["نسّق طقمك", "Match your set"]); },
    gmsetadd: id => { const x = packs().find(y => String(y.o.i) === String(id)); if (!x) return; addMany({ id: String(id) }, x.o.n); },
    gmpack: id => t.act.gmsetadd(id),
    gmmanygo: () => { const st = S.ui.gmmk || {}, g = manyL(); if (!g) return; let n = 0; g.l.forEach(p => { const vid = (st.v || {})[p.id] || ((p.vs.find(v => v.can) || {}).id); if (vid ? addV(vid, 1) : buy(p, { q: 1, quiet: 1 })) n++; }); closeS(true); if (n) { bump(); toast(g.x ? _(`اتضاف «${esc(_(g.x.o.n))}» للسلة (${nP(n)})`, `“${esc(_(g.x.o.n))}” is in your bag (${nP(n)})`) : _(`اتضافت ${nP(n)} للسلة`, `${nP(n)} added to your bag`), _("شوف السلة", "View bag"), "cart"); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); } if (S.view === "cart") R(true); },
    /* «لاقي إحساسك»: a section pill changes the row under it */
    gmfp: id => { S.ui.gmFeel = id || ""; QA("#st .gmfeel .gmpills button").forEach(b => b.setAttribute("aria-pressed", String(b.dataset.a === "gmfp:" + (id || "")))); const e = $("gmfrow"); if (e) { e.innerHTML = rail("rfeel", feelRowL(S.ui.gmFeel)); delete SX.rfeel; const r = Q(".gmrt", e); if (r) r.scrollLeft = 0; railFit(); if (!still()) { e.classList.remove("gmin"); void e.offsetWidth; e.classList.add("gmin"); } } },
    gmsoft: k => goList(() => { F.fe = k; }),
    gmpb: i => { S.ui.gmpb = +i || 0; QA("#st .gmprice .gmpills button").forEach(b => b.setAttribute("aria-pressed", String(b.dataset.a === "gmpb:" + S.ui.gmpb))); const e = $("gmpin"); if (e) e.innerHTML = priceIn(); },
    gmpball: i => { const x = bands()[+i]; if (!x) return; goList(() => { F.lo = x.lo; F.hi = x.hi || 0; }); },
    gmcopy: code => { const ok0 = () => toast(_(`اتنسخ الكود ${esc(code)}`, `Code ${esc(code)} copied`), _("حطّه في سلتي", "Use it"), "gmuse:" + code); try { navigator.clipboard.writeText(code).then(ok0, () => { useCode(code); toast(_(`الكود ${esc(code)} هيتطبّق في السلة`, `Code ${esc(code)} will apply in your bag`), _("شوف السلة", "View bag"), "cart"); }); } catch (e) { useCode(code); toast(_(`الكود ${esc(code)} هيتطبّق في السلة`, `Code ${esc(code)} will apply in your bag`), _("شوف السلة", "View bag"), "cart"); } },
    gmuse: code => { code = String(code || "").trim().toUpperCase(); if (!code) return; ls.set("gm-wel", 1); const e = $("gmwel"); if (e) e.remove(); useCode(code); toast(_(`الكود ${esc(code)} هيتطبّق في السلة`, `Code ${esc(code)} will apply in your bag`), _("شوف السلة", "View bag"), "cart"); },
    gmwx: () => { ls.set("gm-wel", 1); const e = $("gmwel"); if (e) e.remove(); },
    gmbestall: () => goList(() => { F.so = "best"; }),
    gmclr: () => goList(() => { }),
    gmfold: (k, el) => { const d = el && el.closest("details"); if (!d) return; d.open = !d.open; S.ui.gmfo = S.ui.gmfo || {}; S.ui.gmfo[k] = d.open; },
    gmfc: id => { const i = F.cs.indexOf(id); if (i < 0) F.cs.push(id); else F.cs.splice(i, 1); F.pg = 1; reL(); },
    gmfout: () => { F.out = F.out ? 0 : 1; F.pg = 1; reL(); },
    gmfmt: v => { F.mt = F.mt === v ? "" : v; F.pg = 1; reL(); },
    gmffe: v => { F.fe = F.fe === v ? "" : v; F.pg = 1; reL(); },
    gmfz: i => { const v = ZA[+i] || ""; F.z = F.z === v ? "" : v; F.pg = 1; reL(); },
    gmfk: i => { const v = KA[+i] || ""; F.k = F.k === v ? "" : v; F.pg = 1; reL(); },
    gmfp0: () => { F.lo = F.hi = 0; F.pg = 1; reL(); },
    gmcm: () => { S.ui.gmcm = 1; reL(); },
    gmclr0: () => { clrF(); reL(); }, gmpg: n => { F.pg = Math.max(1, +n || 1); R(true); toTop(); },
    gmg: v => { S.ui.gmg = v === "3" ? "" : v; ls.set("ghayma-g", S.ui.gmg); F.pg = 1; R(true); },
    gmfil: () => sheet(filtSheet, "bottom", ["الفلاتر", "Filters"], "gmfsho"),
    gmclr1: () => { clrF(); R(true); RS(); },
    fav: (id, el) => { if (S.fav[id]) delete S.fav[id]; else { S.fav[id] = 1; toast(_("اتحفظت في المفضلة", "Saved to your wish list"), _("شوف المفضلة", "View"), "go:fav"); } ls.set("ss-fav", S.fav); if (S.view === "fav") return R(true); QA(`#st [data-a="fav:${id}"]`).forEach(b => { b.setAttribute("aria-pressed", String(!!S.fav[id])); if (S.fav[id] && !still()) { b.classList.remove("gmpop"); void b.offsetWidth; b.classList.add("gmpop"); } }); favMark(); },
    gmrm: (i, el) => { const e = el && el.closest("li"); if (!e || still()) return A.rm(i); e.classList.add("gone"); setTimeout(() => A.rm(i), 220); }
  },
  chg: {
    gmso: v => { F.so = v; F.pg = 1; reL(); },
    gmpc: (v, k) => { const [lo, hi] = rng(lbase(S.arg)); let x = +v; if (k === "lo") F.lo = x <= lo ? 0 : Math.min(x, (F.hi || hi) - 10); else F.hi = x >= hi ? 0 : Math.max(x, (F.lo || lo) + 10); F.pg = 1; reL(); },
    gmgov: v => { S.co.gov = v; S.co.city = ""; ls.set("ss-co", S.co); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); R(true); },
    gmpqc: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.gmP); if (p) setQ(p, v); },
    gmslv: (v, pid) => { const st = S.ui.gmmk || {}; st.v = st.v || {}; const p = P(pid), y = p && p.vs.find(x => String(x.id) === String(v)); if (y) st.v[pid] = y.id; RS(); }
  },
  inp: {
    gmpr: (v, k, el) => { const w = el.closest(".gmrg"), [lo, hi] = rng(lbase(S.arg)), a = QA("input", w); let x = +a[0].value, y = +a[1].value; if (x > y - 10) { if (k === "lo") a[0].value = x = y - 10; else a[1].value = y = x + 10; } w.style.setProperty("--a", (x - lo) / (hi - lo) * 100 + "%"); w.style.setProperty("--b", (y - lo) / (hi - lo) * 100 + "%"); const p = w.parentNode; const L0 = Q("#gmplo", p) || $("gmplo"), H0 = Q("#gmphi", p) || $("gmphi"); if (L0) L0.textContent = mt(x); if (H0) H0.textContent = mt(y); },
    gmpq: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.gmP); if (!p) return; const n = Math.floor(+digits(v) || 0); if (n >= mnOf(p)) setQ(p, n, true); }
  }
});
})();
