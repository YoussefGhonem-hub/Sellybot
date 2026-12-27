/* كتّان: a shop for calm clothes in natural fabrics (linen, cotton, wool), modest cuts. Undyed flax for the ground, indigo for the ink
   and the deep bands, one madder red for what is on sale. A running stitch (a dashed line) is the template's mark: under the header, around
   the arched pictures, along the care cards. The home opens on the owner's picture cut as an arch with a stitched outline beside a two-line
   title (the second line thinner, in indigo); four numbers in thin type (the owner's, or worked out from the shop: pieces, fabrics, returns,
   delivery); huge words that pass slowly (the owner's, or the fabrics and sections the shop has); the sections as tall arches; the new
   pieces with their fabric on the picture; three numbered steps (the owner's story, or how ordering works here); «كوّن طقمك» on an indigo
   band: a top and a bottom that make one of the owner's «بكدج» offers, at the price the server charges; the owner's story beside two
   overlapping pictures; four care cards with arched tops; the shop's own pages as hang tags. Nothing here states a fact the owner didn't
   write or the shop's data doesn't show. */
(() => {
const t = T.kettan = {
  id: "kettan",
  f: "family=Lateef:wght@200;300;400;500;600&family=Spectral:ital,wght@0,200;0,300;0,400;1,200;1,300&family=IBM+Plex+Sans+Arabic:wght@300;400;500;600",
  fd: ["Spectral,Lateef,Georgia,serif", "Spectral,Lateef,Georgia,serif"],
  ft: ["IBM Plex Sans Arabic,Tahoma,sans-serif", "IBM Plex Sans Arabic,Arial,sans-serif"],
  tk: {
    light: { bg: "#ebe6db", bg2: "#e2dccf", fg: "#1f2333", mut: "#5a5853", line: "#d3ccbd", line2: "#b9b1a0", card: "#ddd6c7", ac: "#2f3e7a", ok: "#356345", md: "#9b3a30", mdf: "#fbf3ec", dk: "#1b2347", dkf: "#ece6da", dkm: "#b9bfd6", wash: "#dde1ea", washf: "#1f2333", st: "#8b8576", hd: "#ebe6db", hdf: "#1f2333", r: "4px", rl: "12px", rb: "999px" },
    dark: { bg: "#121521", bg2: "#191d2b", fg: "#ebe5d8", mut: "#aaa597", line: "#272c3c", line2: "#3a4055", card: "#1e2232", ac: "#aebcf0", ok: "#8fc79d", md: "#f0937f", mdf: "#2a1210", dk: "#0c0f1c", dkf: "#e6e0d2", dkm: "#9aa2c0", wash: "#1a2036", washf: "#ebe5d8", st: "#5f6478", hd: "#121521", hdf: "#ebe5d8", r: "4px", rl: "12px", rb: "999px" }
  },
  acMin: { light: 3.2, dark: 3.2 },
  sw: ["#2f3e7a", "#ebe6db", "#1b2347", "#9b3a30"],
  usesSlides: true
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), Q = (s, r) => (r || document).querySelector(s), QA = (s, r) => [...(r || document).querySelectorAll(s)];
const has2 = v => !!(v && (Array.isArray(v) ? (v[0] || v[1]) : v));
const O = (k, d) => { const v = (LK().opts || {})["kettan." + k]; return v == null || v === "" || (Array.isArray(v) && !v.length) || (Array.isArray(v) && typeof v[0] !== "object" && !has2(v)) ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const X = p => p.x || {};
const arr = v => Array.isArray(v) ? v : v == null || v === "" ? [] : [v];
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const ll = (id, cls, h) => `<a class="${cls || ""}" href="${url("list", id)}" data-a="go:list:${id}">${h}</a>`;
const sv = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const nP = n => S.lang === "en" ? `${num(n)} ${n === 1 ? "piece" : "pieces"}` : n === 1 ? "قطعة واحدة" : n === 2 ? "قطعتين" : n <= 10 ? `${num(n)} قطع` : `${num(n)} قطعة`;
const digits = s => String(s || "").replace(/[٠-٩]/g, d => "٠١٢٣٤٥٦٧٨٩".indexOf(d)).replace(/٫/g, ".");
const rowsOf = (k, cols) => (Array.isArray(O(k, [])) ? O(k, []) : []).filter(r => r && typeof r === "object" && cols.some(c => String(r[c] || "").trim()));
const rowT = (r, a, e) => esc(S.lang === "en" && String(r[e] || "").trim() ? r[e] : r[a] || r[e] || "");
/* icons the engine doesn't have (line drawings like the rest) */
const IC = {
  thread: '<path d="M6 3h12M6 21h12"/><path d="M8 3c0 3 1.6 4.5 1.6 9S8 18 8 21M16 3c0 3-1.6 4.5-1.6 9S16 18 16 21"/><path d="M9.8 8h4.4M9.6 12h4.8M9.8 16h4.4"/>',
  wash: '<path d="M4 7h16l-1.6 11.2a2 2 0 0 1-2 1.8H7.6a2 2 0 0 1-2-1.8z"/><path d="M4 7c1.4-1.6 2.6-1.6 4 0s2.6 1.6 4 0 2.6-1.6 4 0 2.6 1.6 4 0"/><path d="M9 13c1 .9 2 .9 3 0s2-.9 3 0"/>',
  shade: '<path d="M3 11a9 9 0 0 1 18 0z"/><path d="M12 11v9"/><path d="M12 20a2 2 0 0 1-4 0"/>',
  iron: '<path d="M3 17h17v-3a5 5 0 0 0-5-5H9"/><path d="M3 17c0-3.5 2.2-6.4 5.5-7.6"/><path d="M8 13h.01M11.5 13h.01M15 13h.01"/>',
  needle: '<path d="M19.5 4.5 5 19"/><circle cx="18" cy="6" r="1.4"/><path d="M14 4c-5 2-6.5 6-4 9s7.5 1.5 9-4"/>',
  tag0: '<path d="M3.5 12.5 11 5h8v8l-7.5 7.5a1.5 1.5 0 0 1-2.1 0l-5.9-5.9a1.5 1.5 0 0 1 0-2.1z"/><circle cx="15.5" cy="8.5" r="1.4"/>',
  fold: '<path d="M4 8h16v10H4z"/><path d="M4 8l4-3h8l4 3"/><path d="M9 12h6"/>',
  hanger: '<path d="M12 7a2 2 0 1 1 2-2c0 1-1 1.6-2 2.3V9"/><path d="M12 9 3 16.5a1 1 0 0 0 .6 1.8h16.8a1 1 0 0 0 .6-1.8z"/>',
  ruler: '<rect x="2.5" y="8" width="19" height="8" rx="1.5"/><path d="M6 8v3M9.5 8v4.5M13 8v3M16.5 8v4.5"/>',
  leaf: '<path d="M5 19c0-8 5-13 14-14-1 9-6 14-14 14z"/><path d="M5 19 13 11"/>',
  star4: '<path d="M12 3v18M3 12h18M6 6l12 12M18 6 6 18"/>',
  grid2: '<rect x="4" y="4" width="7" height="16" rx="2"/><rect x="13" y="4" width="7" height="16" rx="2"/>',
  grid3: '<rect x="3" y="5" width="5" height="14" rx="1.5"/><rect x="9.5" y="5" width="5" height="14" rx="1.5"/><rect x="16" y="5" width="5" height="14" rx="1.5"/>',
  grid4: '<rect x="3" y="3" width="8" height="8" rx="2"/><rect x="13" y="3" width="8" height="8" rx="2"/><rect x="3" y="13" width="8" height="8" rx="2"/><rect x="13" y="13" width="8" height="8" rx="2"/>',
  filt: '<path d="M4 5h16l-6 7.5V19l-4 1.5v-8Z"/>',
  sort: '<path d="M7 4v16M3.5 16.5 7 20l3.5-3.5M17 20V4M13.5 7.5 17 4l3.5 3.5"/>',
  home: '<path d="M4 11 12 4l8 7v9H4z"/><path d="M10 20v-5h4v5"/>',
  cats: '<rect x="4" y="4" width="7" height="7" rx="2"/><rect x="13" y="4" width="7" height="7" rx="2"/><rect x="4" y="13" width="7" height="7" rx="2"/><rect x="13" y="13" width="7" height="7" rx="2"/>',
  mail: '<rect x="3.5" y="5.5" width="17" height="13" rx="2"/><path d="m4 6.5 8 6 8-6"/>',
  set: '<path d="M8 3h8l3 4-3 2v4H8V9L5 7z"/><path d="M8 13h8l1 8h-4l-1-5-1 5H7z"/>',
  page: '<path d="M6 3h9l4 4v14H6z"/><path d="M15 3v4h4M9 12h7M9 16h7"/>'
};
const ic = (k, c) => IC[k] ? sv(IC[k], c) : ico(k, c);
const on = k => { const l = LK().sections || []; return !l.length || l.some(s => s.t === k && s.on !== false); };

/* ---- what the template knows: the fabrics, the cut, which part of an outfit a piece is ---- */
const MAT = [["lin", "كتان", "Linen"], ["cot", "قطن", "Cotton"], ["wool", "صوف", "Wool"], ["silk", "حرير", "Silk"], ["visc", "فيسكوز", "Viscose"], ["mix", "خامات مخلوطة", "Blend"]];
const CUT = [["long", "كم طويل", "Long sleeves"], ["maxi", "طويل", "Full length"], ["loose", "واسع", "Loose fit"], ["lined", "مبطّن", "Lined"], ["opaque", "مش شفاف", "Not see-through"], ["hijab", "مناسب للمحجبات", "Hijab-friendly"]];
const matOf = p => arr(X(p).mat).filter(k => MAT.some(x => x[0] === k));
const matN = k => { const x = MAT.find(y => y[0] === k); return x ? _(x[1], x[2]) : ""; };
const cutOf = p => arr(X(p).cut).filter(k => CUT.some(x => x[0] === k));
const cutN = k => { const x = CUT.find(y => y[0] === k); return x ? _(x[1], x[2]) : ""; };
const compOf = p => tx2(X(p).comp).trim();
const BOT = /بنطلون|بناطيل|بنطلونات|جيب|جيبة|جوب|شورت|سروال|ترينج|trouser|pant|skirt|short|jogger|chino/i;
const isBot = p => { const k = X(p).part; if (k) return k === "bottom"; const c = CATS[p.c] || CATS[p.top] || { n: ["", ""] }; return BOT.test(norm(_(c.n) + " " + (c.n || []).join(" "))) || BOT.test(norm(pnt(p))); };
const partOf = p => X(p).part || (isBot(p) ? "bottom" : "");
const sizeI = p => { const i = p.o.findIndex(o => !window.isColor(o) && /مقاس|size/i.test(o.n.join(" "))); return i >= 0 ? i : p.o.length === 1 && !window.isColor(p.o[0]) ? 0 : -1; };
const colI = p => p.o.findIndex(o => window.isColor(o));
const sizesOf = (p, can) => { const i = sizeI(p); return i < 0 ? [] : p.o[i].v.filter(v => !can || p.vs.some(x => x.can && x.vals[i] === v[0])); };
const colsOf = p => { const i = colI(p); return i < 0 ? [] : p.o[i].v; };
const off = (p, v) => { const o = v ? v.old : p.old, x = v ? v.pr : p.pr; return o > x && o > 0 ? Math.round((o - x) / o * 100) : 0; };
const mnOf = p => Math.max(1, p.mn || 1);
const cap = (p, v) => { let c = Math.min(999, p.mx || (SH.order && SH.order.maxQty) || 20); if (v && v.st != null && p.om !== "order") c = Math.min(c, Math.max(0, v.st)); return c; };
const vLabel = (p, v) => v.vals.map((x, i) => window.valN(p, i, x)).join(" · ");

/* ---- sets: the owner's «بكدج» offers whose pieces can all be bought and need no answers; the server charges the set's price ---- */
const packs = () => O("sets", true) === false ? [] : (window.OFFERS || []).filter(o => o.t === "pack" && o.r && +o.r.price > 0).map(o => { const ids = ((o.r.scope || {}).prods || []).map(String), l = ids.map(P).filter(Boolean); return { o, l, ok: ids.length >= 2 && l.length === ids.length && l.every(p => p.av && !p.ask.length) }; }).filter(x => x.ok);
const sumOf = l => l.reduce((s, p) => s + p.lo, 0);
const packsWith = p => packs().filter(x => x.l.includes(p));
/* the two-piece sets as a top and a bottom: the builder shows only pairs the owner made into an offer */
const pairs = () => packs().filter(x => x.l.length === 2).map(x => { let [a, b] = x.l; if (isBot(a) && !isBot(b)) [a, b] = [b, a]; return { o: x.o, a, b, l: x.l }; });
const setT = () => esc(_(O("setT", ["كوّن طقمك", "Build your set"])));

/* ---- cards ---- */
const favN = () => Object.keys(S.fav || {}).filter(P).length;
const noPic = (p, big) => `<span class="ktno${big ? " big" : ""}" aria-hidden="true">${ic("hanger")}<small>${esc(_(SH.name))}</small></span>`;
const heart = (p, c) => `<button class="${c || "ic ktfv"}" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Wish list")}: ${esc(pnt(p))}">${ico("heart")}</button>`;
const ownL = p => { const o = p.of && (window.OFFERS || []).find(x => x.i === p.of); return !!(o && o.lk && _(o.lk.badge || ["", ""])); };
const flag = (p, v) => { const b = badge(p), k = off(p, v); return p.av && k && !ownL(p) ? `<em class="bdg ktpc">-${num(k)}%</em>` : b; };
const matL = (p, n) => { const l = matOf(p).slice(0, n || 2); return l.length ? `<span class="ktmt">${l.map(k => `<i>${ic("thread")}${matN(k)}</i>`).join("")}</span>` : ""; };
const rateL = p => window.gh(p, q => `<span class="ktrw">${stars(q.rt)}<small>(${num(q.rv)})</small></span>`);
const cardIm = p => { const s = sel(p), ci = colI(p), x = ci >= 0 && s[ci] ? window.imOf(p, s) : p.im[0], two = p.im[1] && (!x || p.im[1].p !== x.p) ? p.im[1] : null; return x ? `${im(x, "", "", "(min-width:1200px) 300px, (min-width:700px) 30vw, 46vw")}${two && !(ci >= 0 && s[ci]) ? im(two, "", "kt2", "(min-width:1200px) 300px, 30vw") : ""}` : noPic(p); };
const dots = p => { const ci = colI(p); if (ci < 0) return ""; const g = p.o[ci], s = sel(p), L = g.v.filter(v => v[2]); if (L.length < 2) return ""; return `<div class="ktdt" role="group" aria-label="${E(g.n)}">${L.slice(0, 6).map(v => { const vi = g.v.indexOf(v); return `<button data-a="ktcol:${p.id}:${ci}:${vi}" aria-pressed="${s[ci] === v[0]}" aria-label="${E(v)}" style="--c:${esc(v[2])}"${window.canVal(p, ci, v[0]) ? "" : ' class="no"'}></button>`; }).join("")}${L.length > 6 ? `<small>+${num(L.length - 6)}</small>` : ""}</div>`; };
const sizL = p => { const L = sizesOf(p); if (!L.length || L.length > 8) return ""; const i = sizeI(p); return `<p class="ktsz" aria-label="${_("المقاسات", "Sizes")}">${L.map(v => `<span${p.vs.some(x => x.can && x.vals[i] === v[0]) ? "" : ' class="no"'}>${E(v)}</span>`).join("")}</p>`; };
const needsPick = p => (p.o.length && !sel(p).every(Boolean)) || p.ask.length;
const addB = p => p.av && !CATL ? `<button class="ic ktadd" data-a="ktadd:${p.id}" aria-label="${needsPick(p) ? _("اختار المقاس وضيف", "Choose & add") : _("أضف إلى السلة", "Add to bag")}: ${esc(pnt(p))}">${ico("bag")}<b aria-hidden="true">+</b></button>` : "";
const card = p => `<article class="ktc${p.av ? "" : " out"}" data-p="${p.id}"><div class="ktp"><a class="ktim" ${lnk(p)} tabindex="-1" aria-hidden="true">${cardIm(p)}</a>${matL(p)}${heart(p)}${flag(p, null)}${addB(p)}</div><div class="kti"><div class="ktnr"><h3><a ${lnk(p)}>${pn(p)}</a></h3><p class="ktpz">${pr(p)}</p></div>${dots(p)}${sizL(p)}${rateL(p)}</div></article>`;
const grid = (l, g) => `<div class="ktg" data-g="${g || ""}">${l.map(p => card(p)).join("")}</div>`;
const rail = (k, l, f) => l.length ? `<div class="ktrl"><button class="ic ktaw p" data-a="ktrl:-1" aria-label="${_("اللي قبله", "Previous")}">${ico("back", "fl")}</button><div class="ktrt" data-k="${k}">${l.map(f || (p => card(p))).join("")}</div><button class="ic ktaw n" data-a="ktrl:1" aria-label="${_("اللي بعده", "Next")}">${ico("next", "fl")}</button></div>` : "";
const head = (ti, more, sub0, id) => `<div class="ktsh"><div class="ktst"><h2${id ? ` id="${id}"` : ""}>${ti}</h2>${sub0 ? `<p>${sub0}</p>` : ""}</div>${more ? `<a class="ktmr" ${more}>${_("شوف الكل", "See all")}</a>` : ""}</div>`;
const crumb = l => `<nav class="crk ktcr" aria-label="${_("مسار الصفحة", "Breadcrumb")}"><a href="${url("home")}" data-a="go:home">${_("الرئيسية", "Home")}</a>${l.map(x => ` <i>/</i> ${x}`).join("")}</nav>`;
const band = (ti, crumbs, sub0) => `<div class="ktband"><div class="ktw">${crumbs}<h1>${ti}</h1>${sub0 ? `<p>${sub0}</p>` : ""}</div></div>`;
/* the running stitch around an arch: a dashed outline a little outside the picture */
const stitch = cls => `<span class="ktsti ${cls || ""}" aria-hidden="true"></span>`;

/* ---- the header: the shop's name at the start, the menu beside it, the icons at the end, a running stitch under it ---- */
const navL = () => { const l = menuItems(); return `<nav class="ktnav" aria-label="${_("القايمة", "Menu")}" data-k="nav">${l.some(x => x.t === "home") ? "" : `<a href="${url("home")}" data-a="go:home"${S.view === "home" ? ' aria-current="page"' : ""}>${_("الرئيسية", "Home")}</a>`}${l.map(x => mLink(x, x.cat && S.view === "list" && (S.arg === x.cat.id || (CATS[S.arg] && CATS[S.arg].p === x.cat.id)) ? 'aria-current="page"' : "")).join("")}${sale().length && !l.some(x => x.t === "offers") ? `<a href="${url("list", "sale")}" data-a="go:list:sale"${S.view === "list" && S.arg === "sale" ? ' aria-current="page"' : ""}>${_("العروض", "Offers")}</a>` : ""}${pairs().length ? `<a href="#ktset" data-a="ktjump:ktset">${setT()}</a>` : ""}</nav>`; };

/* ---- the home ---- */
/* a title in two lines: the owner writes it with a comma (or a full stop) where the second, thinner line starts */
const split2 = s => { s = String(s || "").trim(); const nl = s.split(/\n+/); if (nl.length > 1) return [nl[0], nl.slice(1).join(" ")]; const m0 = /^(.{3,}?[،,.!؟?:—–])\s+(.{2,})$/.exec(s); return m0 ? [m0[1], m0[2]] : [s, ""]; };
const slideH = (x, i, n) => { const pos = `object-position:${+x.x || 50}% ${+x.y || 50}%`, lk = x.link ? link(x.link) : `href="${url("list", "all")}" data-a="go:list:all"`, [a, b] = split2(_(x.title)); return `<div class="hs-s${i ? "" : " on"}" role="group" aria-roledescription="slide"${n > 1 ? ` aria-label="${i + 1} / ${n}"` : ""}><div class="ktht">${has2(x.text) ? `<p class="kteb">${E(x.text)}</p>` : ""}${a ? `<b class="ktt1">${esc(a)}${b ? `<span class="ktt2">${esc(b)}</span>` : ""}</b>` : ""}<div class="kthb"><a class="cta ktcta" ${lk}>${E(has2(x.btn) ? x.btn : ["اتسوّق التشكيلة", "Shop the edit"])}</a>${t.cats.length > 1 ? `<a class="ktgho" href="${url("cats")}" data-a="go:cats">${_("الأقسام", "Sections")}</a>` : ""}</div></div><div class="ktarch">${stitch(i ? "" : "draw")}<a class="ktai" ${lk} tabindex="-1" aria-hidden="true">${x.img ? `<picture>${x.imgM ? `<source media="(max-width:699px)" srcset="${SH.img}${esc(x.imgM)}">` : ""}<img src="${SH.img}${esc(x.img)}" alt="" style="${pos}"${i ? ' loading="lazy"' : ' fetchpriority="high"'} decoding="async"></picture>` : noPic({ id: 0 }, 1)}</a></div></div>`; };
const hero = () => {
  const L = (typeof window.slides === "function" ? window.slides() : []).filter(x => x.img || has2(x.title));
  if (!L.length) return `<section class="kthero none"><div class="ktw"><div class="hs-s on"><div class="ktht"><b class="ktt1">${esc(_(SH.name))}</b><div class="kthb"><a class="cta ktcta" href="${url("list", "all")}" data-a="go:list:all">${_("اتسوّق دلوقتي", "Shop now")}</a></div></div></div></div></section>`;
  return `<section class="kthero hs${L.length > 1 ? "" : " one"}" aria-roledescription="carousel" aria-label="${_("التشكيلة", "Highlights")}"><h1 class="sr">${esc(_(SH.name))}</h1><div class="ktw kthw">${L.map((x, i) => slideH(x, i, L.length)).join("")}${L.length > 1 ? `<div class="ktdots">${L.map((x, i) => `<button data-hs-to="${i}" aria-label="${i + 1}"><i></i></button>`).join("")}</div>` : ""}</div></section>`;
};
/* four numbers: the owner's rows, else what the shop's own data says */
const statL = () => {
  const own = rowsOf("statR", ["n"]).slice(0, 4).map(r => [esc(String(r.n || "").trim()), rowT(r, "t", "te")]); if (own.length >= 2) return own;
  const L = [], s = SH.ship || {}, mats = [...new Set(t.P.flatMap(matOf))].filter(k => k !== "mix");
  if (t.P.length >= 4) L.push([num(t.P.length), _("قطعة في المتجر دلوقتي", "pieces in the shop now")]);
  if (mats.length >= 2) L.push([num(mats.length), _(`خامات: ${mats.map(matN).join(" و")}`, `fabrics: ${mats.map(matN).join(", ")}`)]);
  if (SH.returns > 0) L.push([num(SH.returns), _("يوم للاستبدال والاسترجاع", "days to exchange or return")]);
  if (s.days && s.mode !== "ask") L.push([esc(digits(s.days)), _("أيام والطلب يوصلك", "days to your door")]);
  else if (s.over > 0) L.push([mt(s.over), _("والشحن عليك مجاني", "and delivery is free")]);
  const cs = t.cats.filter(k => window.inCat(k.id).length); if (L.length < 4 && cs.length >= 2) L.push([num(cs.length), _("أقسام تتفرج عليها", "sections to browse")]);
  return L.slice(0, 4);
};
const statsSec = () => { if (O("stats", true) === false) return ""; const l = statL(); return l.length >= 2 ? `<section class="ktstats n${l.length}" aria-label="${_("بالأرقام", "In numbers")}"><div class="ktw"><ul>${l.map(x => `<li><b>${x[0]}</b><span>${x[1]}</span></li>`).join("")}</ul></div></section>` : ""; };
/* huge words passing slowly: the owner's «شريط متحرك» section or words, else the fabrics and the sections the shop has */
const mqWords = () => { const ms = (LK().sections || []).find(s => s.t === "marquee" && s.on !== false), own = (ms && _(ms.text || ["", ""])) || tx2(O("mq", "")); const sp = v => String(v).split(/\s*[،,|•✦*·\-]\s*|\s{2,}/).map(x => x.trim()).filter(Boolean); if (own && sp(own).length >= 2) return sp(own).slice(0, 10); const L = [...new Set(t.P.flatMap(matOf))].filter(k => k !== "mix").map(matN); t.cats.filter(k => window.inCat(k.id).length).slice(0, 5).forEach(k => L.push(_(k.n))); return L.length >= 3 ? L : []; };
const mqSec = () => { if (O("marq", true) === false) return ""; const w = mqWords(); if (!w.length) return ""; const run = w.map((x, i) => `<span class="${i % 2 ? "b" : "a"}">${esc(x)}</span>${ic("star4", "ktx")}`).join(""); return `<section class="ktmq" aria-label="${esc(w.join("، "))}"><div class="ktmqr" aria-hidden="true"><div>${run}${run}${run}${run}</div></div></section>`; };
const cats0 = () => t.cats.filter(k => window.inCat(k.id).length);
/* the sections as tall arches with the name under them */
const catsSec = () => { const l = cats0().slice(0, 8); if (l.length < 2) return ""; return `<section class="ktw ktsec ktcats" aria-labelledby="ktch">${head(_("الأقسام", "Sections"), "", "", "ktch")}<div class="ktca n${Math.min(l.length, 5)}" data-k="cats">${l.map(k => { const pic = k.im || (window.inCat(k.id).find(p => p.im[0]) || { im: [] }).im[0]; return `<a class="ktcc" href="${url("list", k.id)}" data-a="go:list:${k.id}"><span class="ktci">${pic ? im(pic, "", "", "(min-width:1000px) 240px, 40vw") : `<span class="ktno">${ic("hanger")}</span>`}</span><b>${E(k.n)}</b><small>${nP(window.inCat(k.id).length)}</small></a>`; }).join("")}</div></section>`; };
/* the new pieces (the owner's featured ones first) */
const newL = () => { const f = t.P.filter(p => p.av && p.ft), n = window.newest ? window.newest(12) : t.P; return [...new Set([...f, ...n.filter(p => p.av)])].slice(0, 12); };
const newSec = () => { const l = newL(); return l.length > 1 ? `<section class="ktw ktsec">${head(esc(_(O("rowT", ["وصل جديد", "New in"]))), `href="${url("list", "all")}" data-a="ktnewall"`)}${rail("rnew", l)}</section>` : ""; };
/* three steps: the owner's story (with their pictures), else how ordering works in this shop */
const stepL = () => { const own = rowsOf("stepR", ["t", "te"]).slice(0, 3).map((r, i) => ({ t: rowT(r, "t", "te"), d: rowT(r, "d", "de"), img: O("stepI" + (i + 1), "") })); if (own.length >= 2) return own; if (CATL) return []; const s = SH.ship || {};
  return [{ t: _("اختار قطعتك", "Pick your piece"), d: t.P.some(p => p.sg) ? _("القماش واللون والمقاس من صفحة القطعة، ودليل المقاسات جنبهم.", "Fabric, colour and size on the piece's page, with its size guide.") : _("القماش واللون والمقاس من صفحة القطعة.", "Fabric, colour and size on the piece's page.") },
    { t: _("اطلب", "Order"), d: !SH.pay || SH.pay.cod ? _("واكتب عنوانك، وادفع لما الطلب يوصلك.", "Write your address and pay when it arrives.") : _("واكتب عنوانك، وطرق الدفع بتظهر قبل ما تأكد.", "Write your address; the ways to pay show before you confirm.") },
    { t: _("استلمها", "Receive it"), d: [s.days && s.mode !== "ask" ? _(`بتوصلك في ${esc(s.days)} يوم.`, `It arrives in ${esc(s.days)} days.`) : _("وبنكلمك قبل ما نوصّل.", "We call before delivering."), SH.returns > 0 ? _(`ولو مش مظبوطة بدّلها خلال ${num(SH.returns)} يوم.`, `If it's not right, exchange it within ${num(SH.returns)} days.`) : ""].filter(Boolean).join(" ") }]; };
const stepsSec = () => { if (O("steps", true) === false) return ""; const l = stepL(); if (l.length < 2) return ""; const pics = l.some(x => x.img); return `<section class="ktw ktsec ktsteps${pics ? " pics" : ""}" aria-labelledby="ktsth"><div class="ktsth"><h2 id="ktsth">${esc(_(O("stepT", ["من عندنا لدولابك", "From our rail to your wardrobe"])))}</h2></div><ol>${l.map((x, i) => `<li><span class="ktn" aria-hidden="true">${num(i + 1)}</span>${x.img ? `<span class="ktspi">${im(x.img, "", "", "(min-width:900px) 22vw, 80vw")}</span>` : ""}<b>${x.t}</b>${x.d ? `<p>${x.d}</p>` : ""}</li>`).join("")}</ol></section>`; };
/* «كوّن طقمك»: a top, then a bottom that makes a set with it; the price is the offer's, charged by the server when both are in the bag */
const setPick = () => { const L = pairs(), st = S.ui.ktSet || (S.ui.ktSet = {}); const A0 = [...new Set(L.map(x => x.a))]; if (!A0.some(p => p.id === st.a)) st.a = (A0[0] || {}).id; const B0 = L.filter(x => x.a.id === st.a).map(x => x.b); if (!B0.some(p => p.id === st.b)) st.b = (B0[0] || {}).id; return { L, A0, B0, st, x: L.find(y => y.a.id === st.a && y.b.id === st.b) }; };
const setLab = (l, i) => { const k = l.map(partOf); return k.every(z => z === "bottom") ? _("البنطلون أو الجيبة", "the trousers or skirt") : k.every(z => z && z !== "bottom" && z !== "acc") && i === 0 ? _("التوب", "the top") : i === 0 ? _("القطعة الأولى", "the first piece") : _("القطعة التانية", "the second piece"); };
const setTile = (p, k, cur0, dis) => `<button class="ktst0" data-a="ktsp:${k}:${p.id}" aria-pressed="${cur0}"${dis ? " disabled" : ""}><span class="ktsti0">${p.im[0] ? im(p.im[0], "", "", "160px") : noPic(p)}</span><span class="ktstn">${pn(p)}</span><span class="ktstp">${m(p.lo)}</span></button>`;
const setSec = () => { if (O("sets", true) === false) return ""; const { L, A0, st, x } = setPick(); if (!L.length || !x) return ""; const allB = [...new Set(L.map(y => y.b))], okB = new Set(L.filter(y => y.a.id === st.a).map(y => y.b.id)), sum = x.a.lo + x.b.lo, pr0 = +x.o.r.price, save = sum - pr0;
  return `<section class="ktset" id="ktset" aria-labelledby="ktseth"><div class="ktw ktsetw"><div class="ktsets"><h2 id="ktseth">${setT()}</h2><p class="ktsetsub">${esc(_(O("setS", ["اختار توب، وبعده البنطلون أو الجيبة اللي معاه، وخد الاتنين بسعر الطقم.", "Pick a top, then the trousers or skirt that go with it, and take both at the set price."])))}</p><dl class="ktsum"><div><dt>${_("الأولى", "First")}</dt><dd>${pn(x.a)} <span>${m(x.a.lo)}</span></dd></div><div><dt>${_("التانية", "Second")}</dt><dd>${pn(x.b)} <span>${m(x.b.lo)}</span></dd></div><div class="tot"><dt>${_("الطقم بـ", "The set")}</dt><dd><b>${m(pr0)}</b>${save > 0 ? ` <s>${m(sum)}</s>` : ""}</dd></div></dl>${save > 0 ? `<p class="ktsave">${_(`بتوفّر ${m(save)}، والسلة بتحسبه لوحدها لما القطعتين يبقوا فيها.`, `You save ${m(save)}; the bag applies it once both pieces are in.`)}</p>` : ""}${cd(x.o.u)}<button class="cta ktcta w" data-a="ktsetadd:${x.o.i}">${ico("bag")} ${_("ضيف الطقم للسلة", "Add the set")}</button></div><div class="ktsetp"><p class="ktstep"><span>${num(1)}</span>${_("اختار ", "Choose ")}${setLab(A0, 0)}</p><div class="ktsrow" data-k="seta">${A0.map(p => setTile(p, "a", p.id === st.a)).join("")}</div><p class="ktstep"><span>${num(2)}</span>${_("اختار ", "Choose ")}${setLab(allB, 1)}</p><div class="ktsrow" data-k="setb">${allB.map(p => setTile(p, "b", p.id === st.b, !okB.has(p.id))).join("")}</div>${allB.some(p => !okB.has(p.id)) ? `<p class="ktsnote">${_("القطع الباهتة مش في طقم مع اللي اخترته.", "The faded pieces don't make a set with your first pick.")}</p>` : ""}</div></div></section>`; };
/* the owner's story beside two overlapping pictures: their own words (or the «عن المتجر» line of the footer) */
const storySec = () => { if (O("story", true) === false) return ""; const f = LK().footer || {}, ti = O("storyT", null), s0 = O("storyS", null), about = _(f.about || ["", ""]); if (!has2(ti) && !has2(s0) && !about) return "";
  const own = [O("storyI1", ""), O("storyI2", "")].filter(Boolean), pool = [...cats0().map(k => k.im).filter(Boolean), ...t.P.map(p => p.im[0]).filter(Boolean)], pics = [...own, ...pool].slice(0, 2); if (!pics.length) return "";
  const pg = (SH.pages || []).find(x => x.k === "about"); return `<section class="ktw ktsec ktstory${pics.length > 1 ? "" : " one"}"><div class="ktsph">${pics.map((x, i) => `<span class="ktsp${i + 1}">${im(x, "", "", "(min-width:900px) 30vw, 70vw")}</span>`).join("")}</div><div class="ktstt"><h2>${has2(ti) ? esc(tx2(ti)) : _(`عن ${esc(_(SH.name))}`, `About ${esc(_(SH.name))}`)}</h2><p>${has2(s0) ? esc(tx2(s0)) : esc(about)}</p>${pg ? `<a class="ktgho" href="${url("page", pg.s)}" data-a="go:page:${pg.s}">${E(pg.t)}</a>` : `<a class="ktgho" href="${url("list", "all")}" data-a="go:list:all">${_("اتفرّج على القطع", "See the pieces")}</a>`}</div></section>`; };
/* four care cards: the owner's, else plain care habits for natural fabrics that hold for any shop */
const CAREIC = [[/غسيل|اغسل|غسل|wash/i, "wash"], [/ضل|شمس|انشر|نشر|ينشف|dry|shade|sun/i, "shade"], [/مكوى|كوي|بخار|iron|steam/i, "iron"], [/صلّح|تصليح|زرار|خيط|mend|repair|button/i, "needle"], [/تيكيت|التيكت|label|tag/i, "tag0"], [/اطوي|طي|دولاب|علّق|fold|hang|store/i, "fold"]];
const careL = () => { const own = rowsOf("careR", ["t", "te"]).slice(0, 4).map(r => { const ti = rowT(r, "t", "te"), d = rowT(r, "d", "de"); return [(CAREIC.find(w => w[0].test(ti + " " + d)) || [0, "leaf"])[1], ti, d]; }); if (own.length >= 2) return own;
  return [["tag0", _("اقرا التيكيت", "Read the label"), _("قبل أول غسلة، كل قماش ليه طريقته.", "Before the first wash: each fabric has its way.")], ["wash", _("غسيل هادي", "Wash gently"), _("مية فاترة وبرنامج هادي، والألوان الغامقة لوحدها.", "Lukewarm water, a gentle cycle, darks on their own.")], ["shade", _("انشر في الضل", "Dry in the shade"), _("الشمس الجامدة بتبهّت الألوان.", "Strong sun fades the colours.")], ["iron", _("مكوى على الهادي", "Iron low"), _("والكتان أسهل وهو لسه فيه شوية رطوبة.", "Linen is easier while still a little damp.")]]; };
const careSec = () => { if (O("care", true) === false) return ""; const l = careL(); return `<section class="ktcare" aria-labelledby="ktcah"><div class="ktw"><div class="ktcah"><h2 id="ktcah">${esc(_(O("careT", ["اعتني بيها", "Caring for it"])))}</h2><p>${esc(_(O("careS", ["عادات صغيرة بتخلّي القطعة تعيش أكتر.", "Small habits that make a piece last longer."])))}</p></div><ul class="n${l.length}">${l.map(x => `<li><span class="ktcai">${ic(x[0])}</span><b>${x[1]}</b>${x[2] ? `<small>${x[2]}</small>` : ""}</li>`).join("")}</ul></div></section>`; };
/* the shop's own pages as hang tags */
const PGIC = { about: "hanger", shipping: "truck", returns: "back", contact: "chat", faq: "info", privacy: "shield", terms: "page" };
const pagesSec = () => { if (O("pages", true) === false) return ""; const l = (SH.pages || []).filter(x => x.f || x.m).slice(0, 5); return l.length >= 2 ? `<section class="ktw ktsec ktpgs" aria-labelledby="ktpgh">${head(_("تعرف أكتر", "Good to know"), "", "", "ktpgh")}<div class="kttags" data-k="tags">${l.map(x => `<a class="kttag" href="${url("page", x.s)}" data-a="go:page:${x.s}"><i class="ktho" aria-hidden="true"></i>${ic(PGIC[x.k] || "page")}<b>${E(x.t)}</b></a>`).join("")}</div></section>` : ""; };
const bestSec = () => { if (!on("best")) return ""; const l = window.best(12).filter(p => p.av && p.sd > 0).slice(0, 10); return l.length > 2 ? `<section class="ktw ktsec">${head(_("الأكتر طلبًا", "Most ordered"), `href="${url("list", "all")}" data-a="ktbestall"`)}${rail("rbest", l)}</section>` : ""; };
const saleSec = () => { if (!on("sale")) return ""; const l = sale().filter(p => p.av).slice(0, 12); return l.length > 1 ? `<section class="ktw ktsec">${head(_("عليها خصم", "On sale"), `href="${url("list", "sale")}" data-a="go:list:sale"`)}${rail("rsale", l)}</section>` : ""; };
const seenSec = () => { const l = window.seenP().filter(p => p.av).slice(0, 10); return l.length > 2 ? `<section class="ktw ktsec">${head(_("شفتهم قبل كده", "Recently viewed"))}${rail("rseen", l)}</section>` : ""; };
const allBand = () => t.P.length ? `<section class="ktw ktsec">${head(_("كل القطع", "Everything"), t.P.length > 8 ? `href="${url("list", "all")}" data-a="ktclr"` : "")}${grid(t.P.slice(0, 8))}</section>` : `<section class="ktw ktsec"><p class="mutp">${_("القطع لسه بتتجهّز.", "The pieces are on their way.")}</p></section>`;
const soc = () => { const so = SH.social || {}, l = [["fb", "sfb", "Facebook"], ["ig", "sig", "Instagram"], ["tt", "stt", "TikTok"], ["yt", "syt", "YouTube"], ["th", "sth", "Threads"]].filter(x => so[x[0]]); return l.length ? `<div class="ktso0">${l.map(x => `<a class="ic" href="${esc(so[x[0]])}" target="_blank" rel="noopener" aria-label="${x[2]}">${ico(x[1])}</a>`).join("")}</div>` : ""; };
const newsForm = () => `<form class="ktnf" data-s="news"><input type="tel" inputmode="tel" dir="ltr" autocomplete="tel" maxlength="20" placeholder="${_("رقم موبايلك", "Your mobile number")}" aria-label="${_("رقم الموبايل", "Mobile number")}"><button class="cta ktcta">${ico("wa")} ${_("اشترك", "Subscribe")}</button><p class="err" role="alert"></p></form>`;

/* ---- the list: filters kept while the customer moves around; 2/3/4 a row ---- */
const F = { at: "", cs: [], mt: "", ct: "", z: "", k: "", out: 0, lo: 0, hi: 0, so: "", pg: 1 };
const clrF = () => { F.cs = []; F.mt = F.ct = F.z = F.k = ""; F.out = 0; F.lo = F.hi = 0; F.pg = 1; };
const lbase = a => window.inCat(a || "all");
const fit = (l, skip) => { const subs = F.cs.length && skip !== "c" ? F.cs.map(c => new Set(window.inCat(c))) : null; return window.filt(l, { k: skip === "k" ? "" : F.k, z: skip === "z" ? "" : F.z, lo: skip === "p" ? 0 : F.lo, hi: skip === "p" ? 0 : F.hi }).filter(p => (!subs || subs.some(z => z.has(p))) && (skip === "mt" || !F.mt || matOf(p).includes(F.mt)) && (skip === "ct" || !F.ct || cutOf(p).includes(F.ct)) && (!F.out || p.av)); };
const nF = () => [F.cs.length, F.mt, F.ct, F.z, F.k, F.out, F.lo, F.hi].filter(Boolean).length;
const rng = l => { let lo = Infinity, hi = 0; l.forEach(p => { lo = Math.min(lo, p.lo); hi = Math.max(hi, p.hi); }); return lo === Infinity ? [0, 0] : [Math.floor(lo / 10) * 10, Math.ceil(hi / 10) * 10]; };
const fold = (k, ti, body, open) => body ? `<details class="ktfg" data-f="${k}"${(S.ui.ktfo || {})[k] === false ? "" : open === false && !(S.ui.ktfo || {})[k] ? "" : " open"}><summary data-a="ktfold:${k}">${ti}${ico("down", "ktdn")}</summary><div class="ktfb0">${body}</div></details>` : "";
const chk = (a, pressed, label, n, dis) => `<button class="ktck" data-a="${a}" aria-pressed="${!!pressed}"${dis ? " disabled" : ""}><i aria-hidden="true">${ico("check")}</i><span>${label}</span>${n != null ? `<small>${num(n)}</small>` : ""}</button>`;
const SZORD = ["XXS", "XS", "S", "M", "L", "XL", "XXL", "2XL", "3XL", "4XL"];
const szKey = v => { const s = String(v).toUpperCase().trim(), i = SZORD.indexOf(s); return i >= 0 ? i : 100 + (parseFloat(digits(s)) || 999); };
const ZA = [], KA = [];
const zi = v => { let i = ZA.indexOf(v); if (i < 0) { ZA.push(v); i = ZA.length - 1; } return i; }, ki = v => { let i = KA.indexOf(v); if (i < 0) { KA.push(v); i = KA.length - 1; } return i; };
const filtH = a => {
  const B0 = lbase(a), k = CATS[a], subs = k ? k.sub.filter(s => window.inCat(s.id).length) : a === "all" || a === "sale" ? t.cats.filter(c => B0.some(p => p.cs.includes(c.id) || (CATS[p.c] && CATS[p.c].p === c.id))) : [];
  const Lc = fit(B0, "c"), [lo, hi] = rng(B0);
  let h = "";
  if (subs.length > 1) { const more = subs.length > 5 && !S.ui.ktcm && !subs.slice(5).some(s => F.cs.includes(s.id)); h += fold("c", _("الأقسام", "Sections"), (more ? subs.slice(0, 5) : subs).map(s => { const z = new Set(window.inCat(s.id)), n = Lc.filter(p => z.has(p)).length; return chk("ktfc:" + s.id, F.cs.includes(s.id), E(s.n), n, !n && !F.cs.includes(s.id)); }).join("") + (more ? `<button class="lk ktsm" data-a="ktcm">${_(`اعرض أكتر (${num(subs.length - 5)})`, `Show ${num(subs.length - 5)} more`)}</button>` : "")); }
  const mts = MAT.map(x => ({ x, n: fit(B0, "mt").filter(p => matOf(p).includes(x[0])).length })).filter(o => o.n || F.mt === o.x[0]); if (mts.length) h += fold("mt", _("الخامة", "Fabric"), mts.map(o => chk("ktfmt:" + o.x[0], F.mt === o.x[0], _(o.x[1], o.x[2]), o.n)).join(""));
  const zl = new Map(); fit(B0, "z").forEach(p => sizesOf(p, 1).forEach(v => { const e = zl.get(v[0]) || zl.set(v[0], { v, n: 0 }).get(v[0]); e.n++; })); if (F.z && !zl.has(F.z)) zl.set(F.z, { v: [F.z, F.z], n: 0 });
  if (zl.size > 1 || F.z) h += fold("z", _("المقاس", "Size"), `<div class="ktfz">${[...zl.values()].sort((x, y) => szKey(x.v[0]) - szKey(y.v[0])).map(o => `<button data-a="ktfz:${zi(o.v[0])}" aria-pressed="${F.z === o.v[0]}">${E(o.v)}</button>`).join("")}</div>`);
  const kl = new Map(); fit(B0, "k").forEach(p => colsOf(p).forEach(v => { const e = kl.get(v[0]) || kl.set(v[0], { v, n: 0 }).get(v[0]); e.n++; }));
  if (kl.size > 1 || F.k) h += fold("k", _("اللون", "Colour"), `<div class="ktfk">${[...kl.values()].map(o => `<button data-a="ktfk:${ki(o.v[0])}" aria-pressed="${F.k === o.v[0]}" title="${E(o.v)}"><i style="--c:${esc(o.v[2] || "transparent")}"></i><span>${E(o.v)}</span></button>`).join("")}</div>`);
  const cts = CUT.map(x => ({ x, n: fit(B0, "ct").filter(p => cutOf(p).includes(x[0])).length })).filter(o => o.n || F.ct === o.x[0]); if (cts.length) h += fold("ct", _("القصّة", "Cut"), cts.map(o => chk("ktfct:" + o.x[0], F.ct === o.x[0], _(o.x[1], o.x[2]), o.n)).join(""), false);
  h += fold("av", _("التوفر", "Availability"), chk("ktfout", F.out, _("المتوفر بس", "In stock only"), fit(B0, "").filter(p => p.av).length));
  if (hi > lo) h += fold("p", _("السعر", "Price"), `<div class="ktrg" style="--a:${((F.lo || lo) - lo) / (hi - lo) * 100}%;--b:${((F.hi || hi) - lo) / (hi - lo) * 100}%"><i></i><input type="range" min="${lo}" max="${hi}" step="10" value="${F.lo || lo}" data-i="ktpr:lo" data-c="ktpc:lo" aria-label="${_("أقل سعر", "Lowest price")}"><input type="range" min="${lo}" max="${hi}" step="10" value="${F.hi || hi}" data-i="ktpr:hi" data-c="ktpc:hi" aria-label="${_("أعلى سعر", "Highest price")}"></div><p class="ktpv0"><span>${_("من", "From")} <b id="ktplo">${mt(F.lo || lo)}</b></span><span>${_("لـ", "To")} <b id="ktphi">${mt(F.hi || hi)}</b></span></p>`);
  return h;
};
const PER = 12;
const pages = (n, pg, per) => { const c = Math.ceil(n / per); if (c < 2) return ""; const L = []; for (let i = 1; i <= c; i++) if (i === 1 || i === c || Math.abs(i - pg) <= 1) L.push(i); else if (L[L.length - 1] !== "…") L.push("…"); return `<nav class="ktpg" aria-label="${_("الصفحات", "Pages")}"><button class="ic" data-a="ktpg:${pg - 1}"${pg > 1 ? "" : " disabled"} aria-label="${_("الصفحة اللي قبلها", "Previous page")}">${ico("back", "fl")}</button>${L.map(i => i === "…" ? `<span>…</span>` : `<button data-a="ktpg:${i}" aria-current="${i === pg}">${num(i)}</button>`).join("")}<button class="ic" data-a="ktpg:${pg + 1}"${pg < c ? "" : " disabled"} aria-label="${_("الصفحة اللي بعدها", "Next page")}">${ico("next", "fl")}</button></nav>`; };
const chipsOn = () => { const L = []; F.cs.forEach(c => { if (CATS[c]) L.push([E(CATS[c].n), "ktfc:" + c]); }); if (F.mt) L.push([matN(F.mt), "ktfmt:" + F.mt]); if (F.z) L.push([_("مقاس ", "Size ") + esc(F.z), "ktfz:" + zi(F.z)]); if (F.k) L.push([esc(F.k), "ktfk:" + ki(F.k)]); if (F.ct) L.push([cutN(F.ct), "ktfct:" + F.ct]); if (F.out) L.push([_("المتوفر بس", "In stock only"), "ktfout"]); if (F.lo || F.hi) L.push([`${mt(F.lo || rng(lbase(S.arg))[0])} – ${mt(F.hi || rng(lbase(S.arg))[1])}`, "ktfp"]); return L.length ? `<div class="ktch">${L.map(x => `<button data-a="${x[1]}">${x[0]} ${ico("x")}</button>`).join("")}<button class="lk" data-a="ktclr0">${_("امسح الكل", "Clear all")}</button></div>` : ""; };
const dens = () => { const g = S.ui.ktg || ""; return `<div class="ktdv" role="group" aria-label="${_("طريقة العرض", "View")}">${[["2", "grid2"], ["3", "grid3"], ["4", "grid4"]].map(x => `<button class="ic ktdg" data-a="ktg:${x[0]}" aria-pressed="${g === x[0] || (!g && x[0] === "3")}" aria-label="${_(`${x[0]} في الصف`, `${x[0]} a row`)}">${ic(x[1])}</button>`).join("")}</div>`; };
const listIn = a => {
  const all = sortBy(fit(lbase(a)), F.so), n = all.length, c = Math.max(1, Math.ceil(n / PER)); if (F.pg > c) F.pg = c; const pg = F.pg, from = (pg - 1) * PER, l = all.slice(from, from + PER);
  return `<div class="kttl"><button class="ktfo" data-a="ktfil">${ic("filt")} ${_("فلترة", "Filter")}${nF() ? ` <b>${num(nF())}</b>` : ""}</button><p class="ktct" aria-live="polite">${n ? nP(n) : _("مافيش نتايج", "No results")}</p>${dens()}<label class="ktso">${ic("sort")}<span class="sr">${_("الترتيب", "Sort")}</span><select data-c="ktso" aria-label="${_("الترتيب", "Sort")}">${SORTS.map(y => `<option value="${y[0]}"${F.so === y[0] ? " selected" : ""}>${_(y[1], y[2])}</option>`).join("")}</select>${ico("down", "ktdn")}</label></div>${chipsOn()}${n ? grid(l, S.ui.ktg || "") + pages(n, pg, PER) : `<div class="ktemp">${ic("hanger", "ktei")}<p>${_("مافيش قطع بالاختيارات دي.", "Nothing matches these choices.")}</p>${nF() ? `<button class="gho" data-a="ktclr0">${_("امسح الاختيارات", "Clear the choices")}</button>` : ""}</div>`}`;
};
const filtSheet = () => `<div class="in ktfsh">${filtH(S.arg) || `<p class="mutp">${_("مافيش فلاتر هنا.", "No filters here.")}</p>`}</div><div class="ktffo"><button class="gho" data-a="ktclr1"${nF() ? "" : " disabled"}>${_("امسح", "Clear")}</button><button class="cta ktcta" data-a="close">${_(`اعرض النتايج (${num(fit(lbase(S.arg)).length)})`, `Show results (${num(fit(lbase(S.arg)).length)})`)}</button></div>`;

/* ---- a piece's page ---- */
const ui = p => S.ui.ktP === p.id ? S.ui.kt0 : (S.ui.ktP = p.id, S.ui.kt0 = { i: null, q: mnOf(p) });
const galL = p => p.im.filter(Boolean).slice(0, 12);
const galAt = p => { const u = ui(p), L = galL(p); if (u.i != null && L[u.i]) return u.i; const x = window.imOf(p, sel(p)), k = x ? L.findIndex(y => y.p === x.p) : -1; return k < 0 ? 0 : k; };
const vImg = p => { const ci = colI(p), s = sel(p); if (ci < 0 || !s[ci]) return null; const v = p.vs.find(x => x.vals[ci] === s[ci] && x.im); return v && !galL(p).some(y => y.p === v.im) ? { p: v.im, w: 1, h: 1, a: pnt(p) } : null; };
const gal = p => { const L = galL(p), vi = vImg(p), k = galAt(p), x = vi || L[k]; return `<div class="ktga${L.length > 1 ? "" : " one"}">${x ? `<figure class="ktgm"><button data-a="zoom:${p.id}:${Math.max(0, p.im.findIndex(y => y && y.p === x.p))}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(x, pnt(p), "", "(min-width:1000px) 46vw, 100vw")}</button>${flag(p, varOf(p, sel(p)))}${L.length > 1 ? `<button class="ic ktgn p" data-a="ktgn:-1" aria-label="${_("الصورة اللي قبلها", "Previous picture")}">${ico("back", "fl")}</button><button class="ic ktgn n" data-a="ktgn:1" aria-label="${_("الصورة اللي بعدها", "Next picture")}">${ico("next", "fl")}</button>` : ""}</figure>` : `<figure class="ktgm">${noPic(p, 1)}${flag(p, null)}</figure>`}${L.length > 1 ? `<div class="ktthm" data-k="ktthm">${L.map((y, j) => `<button data-a="ktgi:${j}" aria-pressed="${!vi && j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(y, "", "", "100px")}</button>`).join("")}</div>` : ""}</div>`; };
const fabric = p => { const l = matOf(p), c = compOf(p), cu = cutOf(p); return l.length || c || cu.length ? `<div class="ktfab">${l.length || c ? `<p class="ktfabm">${ic("thread")}<span>${c ? `<b>${esc(c)}</b>` : `<b>${l.map(matN).join(_("، ", ", "))}</b>`}</span></p>` : ""}${cu.length ? `<ul class="ktcut">${cu.map(k => `<li>${cutN(k)}</li>`).join("")}</ul>` : ""}</div>` : ""; };
const fitL = p => { const x = X(p), L = []; if (has2(x.fit)) L.push([_("القصّة", "Fit"), esc(tx2(x.fit))]); if (has2(x.model)) L.push([_("المقاس على الموديل", "On the model"), esc(tx2(x.model))]); return L.length ? `<dl class="ktfit">${L.map(y => `<div><dt>${y[0]}</dt><dd>${y[1]}</dd></div>`).join("")}</dl>` : ""; };
const facts = p => { const x = X(p), L = [], k = CATS[p.c]; if (k) L.push([_("القسم", "Section"), E(k.n)]); if (matOf(p).length) L.push([_("الخامة", "Fabric"), matOf(p).map(matN).join(_("، ", ", "))]); if (compOf(p)) L.push([_("التركيب", "Composition"), esc(compOf(p))]); if (cutOf(p).length) L.push([_("القصّة", "Cut"), cutOf(p).map(cutN).join(_("، ", ", "))]); if (has2(x.fit)) L.push([_("المقاس", "Fit"), esc(tx2(x.fit))]); return L; };
const relL = p => { const own = p.rel.map(P).filter(x => x && x.av && x !== p); if (own.length) return own.slice(0, 12); const z = new Set(window.inCat(p.top || p.c)); return t.P.filter(x => x !== p && x.av && z.has(x)).sort((a, b) => b.sd - a.sd).slice(0, 12); };
const totH = p => { const u = ui(p), v = varOf(p, sel(p)), base = v ? v.pr : p.pr, had = C().filter(l => l.id === p.id).reduce((s, l) => s + l.q, 0); return `<p class="ktpt0"><span>${num(u.q)} × ${m(base)}</span><b>${m(base * u.q)}</b></p>${had ? `<p class="kthad">${_(`في سلتك ${num(had)} منها`, `${num(had)} already in your bag`)}</p>` : ""}`; };
const qtyBox = p => { const u = ui(p); return `<div class="ktqx"><label for="ktpq">${_("الكمية", "Quantity")}</label><div class="ktqxr"><span class="ktqs"><button class="ic" data-a="ktq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><input id="ktpq" type="text" inputmode="numeric" dir="ltr" maxlength="3" autocomplete="off" value="${u.q}" data-i="ktpq" data-c="ktpqc" aria-label="${_("الكمية", "Quantity")}"><button class="ic" data-a="ktq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><div id="ktpt" aria-live="polite">${totH(p)}</div></div></div>`; };
/* a set this piece is in: the other pieces, the set's price against the pieces' sum, one button */
const setCard = (x, me) => { const sum = sumOf(x.l), pr0 = +x.o.r.price, save = sum - pr0, others = x.l.filter(p => p !== me); return `<article class="ktsc"><div class="ktscp n${Math.min(x.l.length, 3)}">${x.l.slice(0, 3).map(p => `<a ${lnk(p)} aria-label="${esc(pnt(p))}">${p.im[0] ? im(p.im[0], "", "", "160px") : noPic(p)}</a>`).join("")}</div><div class="ktsci"><h3>${esc(_(x.o.n))}</h3><p class="ktscn">${(me ? others : x.l).map(p => `<a ${lnk(p)}>${pn(p)}</a>`).join('<i aria-hidden="true">+</i>')}</p><p class="ktscz"><b>${m(pr0)}</b>${save > 0 ? ` <s>${m(sum)}</s> <em class="ktsv">${_(`وفّر ${m(save)}`, `Save ${m(save)}`)}</em>` : ""}</p>${cd(x.o.u)}<button class="gho ktscb" data-a="ktsetadd:${x.o.i}">${ico("bag")} ${_("ضيف الطقم", "Add the set")}</button></div></article>`; };
const setsP = p => { const pk = packsWith(p); return pk.length ? `<section class="ktw ktsec ktsetsp">${head(_("كمّلها بطقم", "Complete the set"), "", _("القطعة دي جزء من طقم بسعر واحد", "This piece comes in a set at one price"))}<div class="ktscs">${pk.map(x => setCard(x, p)).join("")}</div></section>` : ""; };
const CAREP = [["care", "العناية بيها", "Care"]];
const tabs = p => { const k = S.ui.kttab || "d", f = facts(p), d = descr(p), sp = specs(p), x = X(p), care = has2(x.care); const T0 = [["d", _("الوصف", "Description")], ...(f.length || sp || care ? [["s", _("الخامة والعناية", "Fabric & care")]] : []), ["r", _("التقييمات", "Reviews") + (p.rv ? ` (${num(p.rv)})` : "")]], cur0 = T0.some(y => y[0] === k) ? k : "d";
  const panel = (id, body) => `<div class="kttp" role="tabpanel" id="kttp-${id}" aria-labelledby="kttb-${id}"${cur0 === id ? "" : " hidden"}>${body}</div>`;
  return `<section class="ktw kttabs"><div class="kttbh" role="tablist">${T0.map(y => `<button role="tab" id="kttb-${y[0]}" data-a="kttab:${y[0]}" aria-selected="${y[0] === cur0}" aria-controls="kttp-${y[0]}">${y[1]}</button>`).join("")}</div>${panel("d", d || (p.full ? `<p class="mutp">${_("مافيش وصف لسه.", "No description yet.")}</p>` : `<div class="ktsk0" aria-hidden="true"><i></i><i></i><i></i></div>`))}${f.length || sp || care ? panel("s", `${f.length ? `<table class="tbl ktfx0"><tbody>${f.map(y => `<tr><th>${y[0]}</th><td>${y[1]}</td></tr>`).join("")}</tbody></table>` : ""}${care ? `<p class="ktcr0">${ic("wash")}<span><b>${_(CAREP[0][1], CAREP[0][2])}</b>${esc(tx2(x.care))}</span></p>` : ""}${sp}`) : ""}${panel("r", revBox(p) || `<p class="mutp">${_("لسه مفيش تقييمات للقطعة دي.", "No reviews for this piece yet.")}</p>`)}</section>`; };
const bbT = p => { const v = varOf(p, sel(p)); return `${m((v ? v.pr : p.pr) * ui(p).q)}<small>${num(ui(p).q)} × ${pn(p)}</small>`; };
const buyBar = p => p.av && !CATL ? `<div class="ktbb" id="ktbb"><p id="ktbbt">${bbT(p)}</p><button class="cta ktcta" data-a="ktbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : "";
const pdp = p => {
  const s = sel(p), v = varOf(p, s), k = CATS[p.c], up = k && k.p && CATS[k.p], st = stockLine(p, v), d0 = _(p.d) ? String(_(p.d)).split("\n")[0] : "", pc = off(p, v);
  const status = !p.av ? `<p class="ktav0 no">${_("خلصت الكمية دلوقتي", "Sold out now")}</p>` : st || "";
  return `<div class="ktw">${crumb([...(up ? [ll(up.id, "", E(up.n))] : []), ...(k ? [ll(k.id, "", E(k.n))] : []), `<b>${pn(p)}</b>`])}</div><div class="ktw ktpd"><div class="ktpv">${gal(p)}</div><div class="ktpb">${k ? ll(k.id, "ktkl", E(k.n)) : ""}<h1 class="ktpn">${pn(p)}</h1>${p.rv ? `<button class="ktrw lk" data-a="kttab:r:1">${stars(p.rt)}<small>${_(`${num(p.rv)} تقييم`, `${num(p.rv)} reviews`)}</small></button>` : ""}<div class="ktprl">${pr(p, s)}${pc ? `<b class="ktof">-${num(pc)}%</b>` : ""}</div>${cd(p.u)}${fabric(p)}${status}${d0 ? `<p class="ktsd0">${esc(d0.slice(0, 240))}</p>` : ""}${optsUI(p)}${fitL(p)}${p.av && !CATL ? `${qtyBox(p)}<div class="ktbuy"><button class="cta ktcta" data-a="ktbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button>${heart(p, "ic ktsq")}</div><button class="gho w ktnow" data-a="ktnow:${p.id}">${_("اطلب دلوقتي", "Order now")}</button>` : ""}${waBuy(p)}${promise()}<div class="ktshr"><span>${_("شارك", "Share")}:</span>${share(p)}<button class="lk" data-a="ask:${p.id}">${ico("chat")} ${_("اسأل عن القطعة", "Ask about it")}</button></div></div></div>${setsP(p)}${tabs(p)}${(() => { const r = relL(p); return r.length ? `<section class="ktw ktsec">${head(_("ممكن يعجبك كمان", "You may also like"))}${rail("rrel", r)}</section>` : ""; })()}${buyBar(p)}`;
};
const pdpFix = p => { const e = $("ktpt"); if (e) e.innerHTML = totH(p); const b = $("ktbbt"); if (b) b.innerHTML = bbT(p); };
const setQ = (p, n, typed) => { const u = ui(p), v = varOf(p, sel(p)), c = cap(p, v); n = Math.floor(+digits(n) || 0); if (n > c) { n = c; toast(_(`أقصى كمية ${num(c)}`, `Most you can order: ${num(c)}`)); } u.q = Math.max(mnOf(p), n); if (!typed) { const i = $("ktpq"); if (i) i.value = u.q; } if (sheetOpen()) RS(); else pdpFix(p); };

/* ---- the bag: what completes a set, the totals from the server ---- */
const govSel = () => { const G = window.GEO_ ? window.GEO_() : null; return `<label class="fl ktgv">${_("الشحن لـ", "Deliver to")}<select data-c="ktgov" aria-label="${_("المحافظة", "Governorate")}"><option value="">${_("اختار المحافظة", "Choose the governorate")}</option>${(G || []).map(x => { const z = (SH.ship.zones || []).find(y => y.g === x.id); return `<option value="${x.id}"${+S.co.gov === x.id ? " selected" : ""}${z && z.off ? " disabled" : ""}>${E(x.n)}${z && z.off ? _(" (مابنوصّلش)", " (no delivery)") : ""}</option>`; }).join("")}</select></label>`; };
const cpnBox = () => { const b = bill(); return `<div class="ktcp"><label for="cp">${_("معاك كود خصم؟", "Have a coupon?")}</label><div class="ktcpf"><input id="cp" value="${esc(S.cpn || "")}" placeholder="${_("الكود", "The code")}" autocomplete="off"${b.cpn ? " readonly" : ""}><button class="gho" data-a="cpn">${b.cpn ? _("شيل الكود", "Remove") : _("طبّق", "Apply")}</button></div>${S.qErr && S.cpn && !b.cpn ? `<p class="err">${esc(said(S.qErr))}</p>` : ""}</div>`; };
const packHint = L => { const ids = new Set(L.map(l => String(l.id))); return packs().map(x => { const inn = x.l.filter(p => ids.has(p.id)), miss = x.l.filter(p => !ids.has(p.id)); if (!inn.length) return ""; if (!miss.length) return `<p class="ktph ok">${ic("set")}<span>${_(`«${esc(_(x.o.n))}» كامل في سلتك: بيتحسب بسعر الطقم.`, `“${esc(_(x.o.n))}” is complete: it's charged at the set's price.`)}</span></p>`; return `<div class="ktph">${ic("set")}<span>${_(`ضيف ${miss.map(p => "«" + pnt(p) + "»").join(" و")} وخد «${esc(_(x.o.n))}» كله بـ ${m(x.o.r.price)}.`, `Add ${miss.map(p => "“" + pnt(p) + "”").join(" and ")} and get “${esc(_(x.o.n))}” for ${m(x.o.r.price)}.`)}</span><span class="ktphb">${miss.map(p => `<button class="gho sm" data-a="ktadd:${p.id}">${ico("plus")} ${pn(p)}</button>`).join("")}</span></div>`; }).join(""); };
const cartP = () => {
  const L = C(); if (!L.length) return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]))}<div class="ktw ktemp big">${ic("hanger", "ktei")}<p>${_("السلة فاضية لسه.", "Your bag is empty.")}</p><a class="cta ktcta" href="${url("list", "all")}" data-a="go:list:all">${_("اتسوّق دلوقتي", "Shop now")}</a>${pairs().length ? `<button class="gho" data-a="ktjump:ktset">${setT()}</button>` : ""}</div>${seenSec()}`;
  return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]), nP(cn()))}<div class="ktw ktcart"><div class="ktcl0">${packHint(L)}<ul class="ktln">${L.map(l => { const p = P(l.id); return `<li class="ktlr${l.err ? " bad" : ""}"><a class="ktli" ${lnk(p)}>${im(l.im || p.im[0], "", "", "110px")}</a><div class="ktlt"><a class="ktlnm" ${lnk(p)}>${pn(p)}</a>${(l.o || []).length ? `<small>${(l.o || []).map(x => esc(_(x))).join(_("، ", ", "))}</small>` : ""}<span class="ktlp">${l.old > l.pr ? `<s>${m(l.old)}</s> ` : ""}${m(l.pr)}</span>${l.err ? `<small class="err">${errT(l.err)}</small>` : ""}</div><div class="ktlq"><span class="stp ktlqs"><button data-a="q:${l.i}:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${num(l.q)}</b><button data-a="q:${l.i}:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><b>${m(l.pr * l.q)}</b></div><button class="ic ktlx" data-a="ktrm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("trash")}</button></li>`; }).join("")}</ul><div class="ktcb"><a class="gho ktcon" href="${url("list", "all")}" data-a="go:list:all">${ico("back", "fl")} ${_("كمّل تسوّق", "Continue shopping")}</a></div>${upBox(3)}</div><aside class="kttot"><h2>${_("ملخّص الطلب", "Order summary")}</h2>${freeBar()}${govSel()}${cpnBox()}${totals()}<button class="cta ktcta w" data-a="bagco">${_("كمّل الطلب", "Checkout")}</button>${waCart()}</aside></div>`;
};

/* ---- the footer, and on a phone a bar of the main ways ---- */
const dock = () => { const v = S.view, I0 = (a, ic0, h, x) => `<a ${a}${x ? ` ${x}` : ""}>${ic(ic0)}<span>${h}</span></a>`; return `<nav class="ktdk" aria-label="${_("التنقل", "Navigation")}">${I0(`href="${url("home")}" data-a="go:home"`, "home", _("الرئيسية", "Home"), v === "home" ? 'aria-current="page"' : "")}${I0(t.cats.length > 1 ? `href="${url("cats")}" data-a="go:cats"` : `href="${url("list", "all")}" data-a="go:list:all"`, "cats", _("الأقسام", "Shop"), v === "cats" || v === "list" ? 'aria-current="page"' : "")}<button data-a="search">${ico("search")}<span>${_("بحث", "Search")}</span></button><a href="${url("fav")}" data-a="go:fav"${v === "fav" ? ' aria-current="page"' : ""}>${ico("heart")}<span>${_("المفضلة", "Wish list")}</span><i class="ktfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${CATL ? "" : `<button class="bagb" data-a="cart"${v === "cart" ? ' aria-current="page"' : ""}>${ico("bag")}<span>${_("السلة", "Bag")}</span><i class="n" data-n hidden>0</i></button>`}</nav>`; };
const ft0 = v => {
  const f = LK().footer || {}, pp = f.parts || {}, c = SH.contact || {}, lg = SH.legal || {}, pages0 = (SH.pages || []).filter(x => x.f), links = (f.links || []).filter(x => x.on !== false);
  const news = SH.news ? `<div class="ktnw"><div class="ktw"><div><b>${_("القطع الجديدة والعروض", "New pieces and offers")}</b><small>${_("على الواتساب أول بأول", "On WhatsApp as they come")}</small></div>${newsForm()}</div></div>` : "";
  const col = (ti, body) => body ? `<div class="ktfc0"><h4>${ti}</h4><ul>${body}</ul></div>` : "";
  const li = h => `<li>${h}</li>`;
  const shop = (links.length ? links.map(x => li(mLink(x.t === "cat" && CATS[x.id] ? { cat: CATS[x.id] } : x))) : t.cats.slice(0, 6).map(k => li(ll(k.id, "", E(k.n))))).join("") + (sale().length ? li(ll("sale", "", _("العروض", "Offers"))) : "");
  const mine = [pairs().length ? li(`<a href="#ktset" data-a="ktjump:ktset">${setT()}</a>`) : "", li(`<a href="${url("fav")}" data-a="go:fav">${_("المفضلة", "Wish list")}</a>`), CATL ? "" : li(`<a href="${url("cart")}" data-a="cart">${_("السلة", "Bag")}</a>`), (S.cmp || []).length ? li(`<a href="${url("compare")}" data-a="go:compare">${_("المقارنة", "Compare")}</a>`) : "", CATL ? "" : li(`<a href="${url("track")}" data-a="go:track">${_("طلبي فين؟", "Track my order")}</a>`), SH.acct ? li(`<a href="${url("account")}" data-a="go:account">${_("حسابي", "My account")}</a>`) : "", window.RW ? window.RW.foot() : ""].join("");
  const info = pages0.map(x => li(`<a href="${url("page", x.s)}" data-a="go:page:${x.s}">${E(x.t)}</a>`)).join("");
  const ct = [c.address ? li(`<span class="ktbi">${ico("pin")}</span><span>${esc(c.address)}</span>`) : "", c.phone ? li(`<span class="ktbi">${ico("phone")}</span><a href="tel:${esc(c.phone)}" dir="ltr">${esc(c.phone)}</a>`) : "", c.wa ? li(`<span class="ktbi">${ico("wa")}</span><a href="${wa()}" target="_blank" rel="noopener">${_("واتساب", "WhatsApp")}</a>`) : "", c.email ? li(`<span class="ktbi">${ic("mail")}</span><a href="mailto:${esc(c.email)}" dir="ltr">${esc(c.email).replace("@", "<wbr>@")}</a>`) : "", c.hours ? li(`<span class="ktbi">${ico("clock")}</span><span>${esc(c.hours)}</span>`) : ""].join("");
  const so = soc();
  const about = pp.about !== false && _(f.about || ["", ""]) ? `<div class="ktfc0 ktfa">${brand("ktwm")}<p>${E(f.about)}</p>${pp.social !== false ? so : ""}</div>` : pp.social !== false && so ? `<div class="ktfc0 ktfa">${brand("ktwm")}${so}</div>` : "";
  return `<footer class="ktft">${news}<div class="ktw ktfg0">${about}${pp.links !== false ? col(_("الأقسام", "Sections"), shop) : ""}${col(_("طلباتك", "Your orders"), mine)}${col(_("معلومات", "Information"), info)}${pp.contact !== false && ct ? `<div class="ktfc0 ktfct"><h4>${_("كلّمنا", "Contact us")}</h4><ul>${ct}</ul></div>` : ""}</div><div class="ktfb"><div class="ktw"><p class="leg">${lg.seller ? `${_("البايع", "Seller")}: ${esc(lg.seller)}${lg.address ? "، " + esc(lg.address) : ""}${lg.phone ? " · " + esc(lg.phone) : ""}${lg.reg ? ` · ${_("سجل تجاري", "Commercial register")} ${esc(lg.reg)}` : ""}${lg.tax ? ` · ${_("بطاقة ضريبية", "Tax card")} ${esc(lg.tax)}` : ""}<br>` : ""}<span>© ${esc(_(SH.name))} · ${_("متجر على", "A store on")} <a href="https://sellystore.online" target="_blank" rel="noopener">SellyStore</a></span></p>${pp.pay !== false && !CATL && (!SH.pay || SH.pay.cod) ? `<p class="payk">${ico("cash")} ${_("الدفع كاش عند الاستلام", "Cash on delivery")}</p>` : ""}</div></div>${v === "p" || v === "co" ? "" : dock()}</footer>`;
};

/* ---- windows: the quick chooser, and a set's pieces ---- */
const qv = p => { const s = sel(p); return `<div class="in ktqw"><a class="ktqvi" ${lnk(p)}>${(vImg(p) || p.im[0]) ? im(vImg(p) || window.imOf(p, s) || p.im[0], pnt(p), "", "320px") : noPic(p)}</a><div class="ktqvb">${matL(p, 3)}<div class="ktprl">${pr(p, s)}</div>${optsUI(p)}${p.av ? `${qtyBox(p)}<div class="ktbuy"><button class="cta ktcta" data-a="ktbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : ""}<a class="lk" ${lnk(p)}>${_("كل التفاصيل", "Full details")} ${ico("next", "fl")}</a></div></div>`; };
const setSheet = () => { const st = S.ui.ktsk || {}, x = packs().find(y => String(y.o.i) === String(st.id)); if (!x) return `<p class="mutp">${_("الطقم ده مش متاح دلوقتي.", "This set isn't available now.")}</p>`; const ch = st.v || (st.v = {}); let sum = 0; const rows = x.l.map(p => { const vs = p.vs.filter(v => v.can); if (!ch[p.id] || !vs.some(v => v.id === ch[p.id])) ch[p.id] = (vs[0] || {}).id; const v = vs.find(y => y.id === ch[p.id]); sum += v ? v.pr : p.lo; return `<li class="ktls"><span class="ktlsi">${p.im[0] ? im(p.im[0], "", "", "72px") : noPic(p)}</span><span class="ktlst"><b>${pn(p)}</b>${p.o.length && vs.length > 1 ? `<select data-c="ktslv:${p.id}" aria-label="${esc(pnt(p))}">${vs.map(y => `<option value="${y.id}"${y.id === ch[p.id] ? " selected" : ""}>${esc(vLabel(p, y))}</option>`).join("")}</select>` : p.o.length ? `<small>${esc(v ? vLabel(p, v) : "")}</small>` : ""}</span><span class="ktlsp">${m(v ? v.pr : p.lo)}</span></li>`; }).join(""); const pr0 = +x.o.r.price; return `<div class="in ktsks"><ul>${rows}</ul><p class="ktlsz"><span>${_("الطقم كله", "The whole set")}</span><b>${m(Math.min(pr0, sum))}</b>${sum > pr0 ? `<s>${m(sum)}</s>` : ""}</p><p class="mutp">${_("سعر الطقم بيتحسب في السلة لما القطع كلها تبقى فيها.", "The set's price applies in the bag once every piece is in it.")}</p><button class="cta ktcta w" data-a="ktsetgo">${ico("bag")} ${_("ضيف الطقم للسلة", "Add the set")}</button></div>`; };
const bump = () => QA("#st .bagb .n").forEach(e => { e.classList.remove("ktbump"); void e.offsetWidth; e.classList.add("ktbump"); });
const added = (p, n) => { bump(); toast(_(`اتضاف ${num(n)} من ${esc(pnt(p))} للسلة`, `${num(n)} × ${esc(pnt(p))} is in your bag`), _("شوف السلة", "View bag"), "cart"); };
const addOne = (p, el) => {
  if (!p) return; if (!p.av) return A.go("p", p.id); if (needsPick(p)) return t.act.ktqv(p.id);
  const c = el && el.closest && el.closest("[data-p]"), n = mnOf(p); if (buy(p, { q: n, from: c && c.querySelector("img"), quiet: 1 })) { added(p, n); if (S.view === "cart") R(true); }
};
const welcome = () => { const code = String(O("wcode", "") || "").trim().toUpperCase(); if (!code || BOOT.demo || ls.get("kt-wel", 0) || $("ktwel") || S.view === "co") return; clearTimeout(welcome.t); welcome.t = setTimeout(() => { if ($("ktwel") || ls.get("kt-wel", 0) || S.view === "co" || !$("st")) return; const e = document.createElement("aside"); e.id = "ktwel"; e.className = "ktwel" + (botLeft() ? " r" : ""); e.setAttribute("role", "status"); e.setAttribute("aria-label", _("رسالة ترحيب", "Welcome")); e.innerHTML = `<button class="ic ktwx" data-a="ktwx" aria-label="${_("إغلاق", "Close")}">${ico("x")}</button><b>${_(`أهلاً بيك في ${esc(_(SH.name))}`, `Welcome to ${esc(_(SH.name))}`)}</b><p>${esc(_(O("wtext", ["خصم على أول طلب ليك. اكتب الكود ده في السلة.", "A discount on your first order. Type this code in your bag."])))}</p><div class="ktwc"><code dir="ltr">${esc(code)}</code><button class="cta ktcta" data-a="ktwuse">${_("حطّه في سلتي", "Use it")}</button></div>`; $("st").appendChild(e); if (innerWidth < 700) { e.classList.add("top"); const sc = $("sc"), pos = () => { if (!e.isConnected) { if (sc) sc.removeEventListener("scroll", pos); return; } const h = Q("#st .kthd"); e.style.top = Math.max(8, (h ? h.getBoundingClientRect().bottom : 0) + 8) + "px"; }; pos(); if (sc) sc.addEventListener("scroll", pos, { passive: true }); } }, 2600); };
const botLeft = () => { try { const c = window.SellybotChat, b = c && c.host && c.host.shadowRoot.querySelector(".launcher").getBoundingClientRect(); return !!(b && b.width && b.left < innerWidth / 2); } catch (e) { return false; } };
const SX = {}; let SV = "";
addEventListener("scroll", e => { const k = e.target && e.target.dataset && e.target.dataset.k; if (k) SX[k] = e.target.scrollLeft; }, true);
const rowsX = () => { const v = S.view + S.arg; if (v !== SV) { SV = v; for (const k in SX) delete SX[k]; } QA("#st [data-k]").forEach(e => { const k = e.dataset.k, c = Q("[aria-current=true],[aria-current=page],[aria-pressed=true]", e); if (SX[k] != null) e.scrollLeft = SX[k]; else if (c && e.scrollWidth > e.clientWidth + 2) { const r = c.getBoundingClientRect(), q = e.getBoundingClientRect(); e.scrollLeft += r.left + r.width / 2 - q.left - q.width / 2; } }); };
const favMark = () => { const n = favN(); QA("#st [data-fn]").forEach(e => { e.textContent = num(n); e.hidden = !n; }); };
const reL = () => { if (S.view !== "list") return; const y = $("sc").scrollTop; R(true); $("sc").scrollTop = y; if (sheetOpen()) RS(); };
const toTop = () => { const e = Q("#st .ktlist"), s = $("sc"); if (e && s && e.getBoundingClientRect().top < 0) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 80, behavior: still() ? "instant" : "smooth" }); };
const railFit = () => QA("#st .ktrt").forEach(r => { const f = () => { const w = r.scrollWidth - r.clientWidth, x = Math.abs(r.scrollLeft), p = r.parentNode.classList; p.toggle("fit", w <= 2); p.toggle("at0", x <= 2); p.toggle("at1", x >= w - 2); }; f(); if (!r._kt) { r._kt = 1; r.addEventListener("scroll", f, { passive: true }); } });
/* a menu that doesn't fit beside the name and the icons isn't cut: the menu button takes its place */
const navFit = () => { const h = Q("#st .kthd"), n = Q("#st .ktnav"); if (!h || !n) return; h.classList.remove("tight"); if (getComputedStyle(n).display !== "none" && n.scrollWidth > n.clientWidth + 2) h.classList.add("tight"); };
/* the one moment of motion nobody asked for: the stitch is sewn around the first arch once a visit (never with motion off);
   a home drawn again while it's being sewn carries on from where it was */
let SEWN = 0;
const sew = () => { const s = Q("#st .kthero .ktsti.draw"); if (!s) return; if (still()) { s.classList.add("done"); return; } const t = SEWN ? (Date.now() - SEWN) / 1000 : 0; if (!SEWN) SEWN = Date.now(); if (t > 2.2) { s.classList.add("done"); return; } if (t > 0) s.style.animationDelay = (0.25 - t).toFixed(2) + "s"; requestAnimationFrame(() => s.classList.add("go")); };
const ann = () => {
  const a = Q("#st .annb:not(.vac):not(.seab):not(.ktan)"); if (!a) return; const L = (a.textContent || "").split(/\s*[|•]\s*/).map(s => s.trim()).filter(Boolean); a.classList.add("ktan"); if (L.length < 2) return;
  a.innerHTML = `<span class="ktat" aria-hidden="true">${L.map((s, i) => `<span${i ? "" : ' class="on"'}>${esc(s)}</span>`).join("")}</span><span class="sr">${esc(L.join(" · "))}</span>`;
  if (!ann.t) ann.t = setInterval(() => { if (still() || document.visibilityState !== "visible") return; const l = QA("#st .ktan .ktat > span"); if (l.length < 2) return; const i = l.findIndex(e => e.classList.contains("on")); l.forEach(e => e.classList.remove("on")); l[(i + 1) % l.length].classList.add("on"); }, 4200);
};
const goList = f => { closeS(true); clrF(); f(); F.at = "lall"; if (S.view === "list" && S.arg === "all") { F.pg = 1; R(true); toTop(); } else A.go("list", "all"); };
const swapCard = (c, p) => { const n = document.createElement("div"); n.innerHTML = card(p); c.replaceWith(n.firstElementChild); };
const jump = id => { closeS(true); const go = () => { const e = $(id), s = $("sc"); if (e && s) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 90, behavior: still() ? "instant" : "smooth" }); }; if (S.view === "home") go(); else { A.go("home"); setTimeout(go, 350); } };
const reSet = () => { const e = $("ktset"); if (!e) return; const n = document.createElement("div"); n.innerHTML = setSec(); const x = n.firstElementChild; if (x) { e.replaceWith(x); rowsX(); } };

Object.assign(t, {
  init() {
    window.grid = grid; window.card = card; S.ui.ktg = ls.get("kettan-g", "") || "";
    if (!window.__kettanK) { window.__kettanK = 1; addEventListener("resize", () => { if (S.view === "home") rowsX(); railFit(); }); }
  },
  hd: () => `<header class="kthd"><div class="ktw kth0">${hb.menu()}${brand("ktwm")}${navL()}<div class="ktut">${hb.search()}<a class="ic ktfh" href="${url("fav")}" data-a="go:fav" aria-label="${_("المفضلة", "Wish list")}">${ico("heart")}<i class="ktfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${hb.lang()}${hb.theme()}${hb.bag()}</div></div></header>`,
  home: () => `${hero()}${statsSec()}${mqSec()}${catsSec()}${newSec()}${stepsSec()}${setSec()}${bestSec()}${storySec()}${saleSec()}${careSec()}${revSec()}<div class="ktw ktsx">${secs(["cats", "best", "new", "sale", "slider", "marquee", ...(O("stats", true) !== false && statL().length >= 2 ? ["trust"] : [])])}</div>${t.P.length && !newL().length ? allBand() : ""}${pagesSec()}${seenSec()}`,
  list: a => {
    const k = CATS[a]; if (F.at !== "l" + a) { F.at = "l" + a; clrF(); F.so = a === "sale" ? "" : F.so; }
    const ti = k ? E(k.n) : a === "sale" ? _("العروض", "Offers") : _("كل القطع", "Everything"), up = k && k.p && CATS[k.p];
    const fh = filtH(a);
    return `${band(ti, crumb([...(up ? [ll(up.id, "", E(up.n))] : []), `<b>${ti}</b>`]), k && _(k.d || ["", ""]) ? E(k.d) : "")}${a === "sale" ? `<div class="ktw">${campaign()}</div>` : ""}<div class="ktw ktlist${fh ? "" : " nof"}">${fh ? `<aside class="ktfs" aria-label="${_("الفلاتر", "Filters")}"><div class="ktfsh0"><b>${ic("filt")} ${_("فلترة", "Filter")}</b>${nF() ? `<button class="lk" data-a="ktclr0">${_("امسح", "Clear")}</button>` : ""}</div>${fh}</aside>` : ""}<div class="ktli0" id="ktli">${listIn(a)}</div></div>`;
  },
  pdp,
  cart: cartP,
  ft0,
  got: () => { if (window.sheetOpen && sheetOpen()) RS(); },
  after(v) {
    rowsX(); railFit(); favMark(); ann(); welcome(); navFit();
    if (!navFit.on) { navFit.on = 1; let tm; window.addEventListener("resize", () => { clearTimeout(tm); tm = setTimeout(navFit, 120); }); }
    if (v === "home") { const r = Q("#st .kthero.hs"); if (r) slider(r); sew(); }
    if (v === "cart" && C().length && !(window.GEO_ && window.GEO_())) geo().then(() => { if (S.view === "cart") R(true); }).catch(() => { });
  },
  act: {
    ktadd: (id, el) => addOne(P(id), el),
    add: (id, el) => addOne(P(id), el),
    ktqv: id => { const p = P(id); if (!p) return; viewed(p); ui(p); sheet(() => qv(P(id)), "mid", () => pn(P(id)), "ktqvo"); },
    quick: id => t.act.ktqv(id),
    qbuy: id => { const p = P(id); if (!p) return; if (buy(p, {})) { closeS(true); added(p, mnOf(p)); } },
    ktbuy: (id, el) => { const p = P(id), u = ui(p), n = u.q, inQ = el && el.closest && el.closest(".ktqvo"), img = inQ ? Q("#ovl .ktqvi img") : Q("#st .ktgm img"); if (buy(p, { q: n, from: img, quiet: 1 })) { u.q = mnOf(p); if (inQ) closeS(true); R(true); added(p, n); } },
    ktnow: id => { const p = P(id); buy(p, { now: 1, q: ui(p).q }); },
    ktq: d => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.ktP); if (!p) return; setQ(p, ui(p).q + +d); },
    /* a colour picked: the gallery follows it (the colour's own picture), on a card the card is drawn again with it */
    os: (id, gi, vi, el) => { const p = P(id); if (p && S.ui.ktP === p.id && S.ui.kt0) S.ui.kt0.i = null; A.os(id, gi, vi, el); },
    ktcol: (id, gi, vi, el) => { const p = P(id); if (!p) return; const v = p.o[+gi] && p.o[+gi].v[+vi]; if (!v) return; const s = sel(p); s[+gi] = s[+gi] === v[0] ? null : v[0]; const c = el.closest(".ktc"); if (c) { swapCard(c, p); const b = Q(`#st .ktc[data-p="${p.id}"] [data-a="ktcol:${id}:${gi}:${vi}"]`); if (b) b.focus(); } },
    ktgi: j => { const p = P(S.arg); if (!p) return; ui(p).i = +j; const ci = colI(p); if (ci >= 0) { const x = galL(p)[+j], v = x && p.vs.find(y => y.im === x.p); if (v) sel(p)[ci] = v.vals[ci]; } R(true); },
    ktgn: d => { const p = P(S.arg); if (!p) return; const n = galL(p).length; ui(p).i = (galAt(p) + +d + n) % n; R(true); },
    kttab: (k, jmp) => { S.ui.kttab = k; QA("#st .kttbh button").forEach(b => b.setAttribute("aria-selected", String(b.dataset.a === "kttab:" + k))); QA("#st .kttp").forEach(e => { e.hidden = e.id !== "kttp-" + k; }); if (jmp) { const e = Q("#st .kttabs"), s = $("sc"); if (e) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 90, behavior: still() ? "instant" : "smooth" }); } },
    ktrl: (d, el) => { const r = el.parentNode.querySelector(".ktrt"); if (!r) return; r.scrollBy({ left: +d * (document.getElementById("st").dir === "rtl" ? -1 : 1) * r.clientWidth * .85, behavior: still() ? "instant" : "smooth" }); },
    ktjump: id => jump(id),
    /* the set builder: a first piece, then a second that makes a set with it */
    ktsp: (k, id) => { const st = S.ui.ktSet || (S.ui.ktSet = {}); st[k] = String(id); if (k === "a") st.b = null; reSet(); const b = Q(`#ktset [data-a="ktsp:${k}:${id}"]`); if (b) b.focus(); },
    ktsetadd: id => { S.ui.ktsk = { id: String(id), v: {} }; const x = packs().find(y => String(y.o.i) === String(id)); if (!x) return; if (x.l.every(p => !p.o.length || p.vs.filter(v => v.can).length === 1)) return t.act.ktsetgo(); sheet(setSheet, "mid", x.o.n, "ktsko"); },
    ktsetgo: () => { const st = S.ui.ktsk || {}, x = packs().find(y => String(y.o.i) === String(st.id)); if (!x) return; let n = 0; x.l.forEach(p => { const vid = (st.v || {})[p.id] || ((p.vs.find(v => v.can) || {}).id); if (vid ? addV(vid, 1) : buy(p, { q: 1, quiet: 1 })) n++; }); closeS(true); if (n) { bump(); toast(_(`اتضاف «${esc(_(x.o.n))}» للسلة (${nP(n)})`, `“${esc(_(x.o.n))}” is in your bag (${nP(n)})`), _("شوف السلة", "View bag"), "cart"); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); } if (S.view === "cart") R(true); },
    ktbestall: () => goList(() => { F.so = "best"; }),
    ktnewall: () => goList(() => { F.so = "new"; }),
    ktclr: () => goList(() => { }),
    ktfold: (k, el) => { const d = el && el.closest("details"); if (!d) return; d.open = !d.open; S.ui.ktfo = S.ui.ktfo || {}; S.ui.ktfo[k] = d.open; },
    ktfc: id => { const i = F.cs.indexOf(id); if (i < 0) F.cs.push(id); else F.cs.splice(i, 1); F.pg = 1; reL(); },
    ktfout: () => { F.out = F.out ? 0 : 1; F.pg = 1; reL(); },
    ktfmt: v => { F.mt = F.mt === v ? "" : v; F.pg = 1; reL(); },
    ktfct: v => { F.ct = F.ct === v ? "" : v; F.pg = 1; reL(); },
    ktfz: i => { const v = ZA[+i] || ""; F.z = F.z === v ? "" : v; F.pg = 1; reL(); },
    ktfk: i => { const v = KA[+i] || ""; F.k = F.k === v ? "" : v; F.pg = 1; reL(); },
    ktfp: () => { F.lo = F.hi = 0; F.pg = 1; reL(); },
    ktcm: () => { S.ui.ktcm = 1; reL(); },
    ktclr0: () => { clrF(); reL(); }, ktpg: n => { F.pg = Math.max(1, +n || 1); R(true); toTop(); },
    ktg: v => { S.ui.ktg = v === "3" ? "" : v; ls.set("kettan-g", S.ui.ktg); F.pg = 1; R(true); },
    ktfil: () => sheet(filtSheet, "bottom", ["الفلاتر", "Filters"], "ktfsho"),
    ktclr1: () => { clrF(); R(true); RS(); },
    ktwx: () => { ls.set("kt-wel", 1); const e = $("ktwel"); if (e) e.remove(); },
    ktwuse: () => { const code = String(O("wcode", "") || "").trim().toUpperCase(); ls.set("kt-wel", 1); const e = $("ktwel"); if (e) e.remove(); S.cpn = code; ls.set("ss-cpn", code); S.qErr = null; requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); toast(_(`الكود ${esc(code)} هيتطبّق في السلة`, `Code ${esc(code)} will apply in your bag`), _("شوف السلة", "View bag"), "cart"); },
    fav: (id, el) => { if (S.fav[id]) delete S.fav[id]; else { S.fav[id] = 1; toast(_("اتحفظت في المفضلة", "Saved to your wish list"), _("شوف المفضلة", "View"), "go:fav"); } ls.set("ss-fav", S.fav); if (S.view === "fav") return R(true); QA(`#st [data-a="fav:${id}"]`).forEach(b => { b.setAttribute("aria-pressed", String(!!S.fav[id])); if (S.fav[id] && !still()) { b.classList.remove("ktpop"); void b.offsetWidth; b.classList.add("ktpop"); } }); favMark(); },
    ktrm: (i, el) => { const e = el && el.closest("li"); if (!e || still()) return A.rm(i); e.classList.add("gone"); setTimeout(() => A.rm(i), 220); }
  },
  chg: {
    ktso: v => { F.so = v; F.pg = 1; reL(); },
    ktpc: (v, k) => { const [lo, hi] = rng(lbase(S.arg)); let x = +v; if (k === "lo") F.lo = x <= lo ? 0 : Math.min(x, (F.hi || hi) - 10); else F.hi = x >= hi ? 0 : Math.max(x, (F.lo || lo) + 10); F.pg = 1; reL(); },
    ktgov: v => { S.co.gov = v; S.co.city = ""; ls.set("ss-co", S.co); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); R(true); },
    ktpqc: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.ktP); if (p) setQ(p, v); },
    ktslv: (v, pid) => { const st = S.ui.ktsk || {}; st.v = st.v || {}; const p = P(pid), y = p && p.vs.find(x => String(x.id) === String(v)); if (y) st.v[pid] = y.id; RS(); }
  },
  inp: {
    ktpr: (v, k, el) => { const w = el.closest(".ktrg"), [lo, hi] = rng(lbase(S.arg)), a = QA("input", w); let x = +a[0].value, y = +a[1].value; if (x > y - 10) { if (k === "lo") a[0].value = x = y - 10; else a[1].value = y = x + 10; } w.style.setProperty("--a", (x - lo) / (hi - lo) * 100 + "%"); w.style.setProperty("--b", (y - lo) / (hi - lo) * 100 + "%"); const p = w.parentNode; const L0 = Q("#ktplo", p) || $("ktplo"), H0 = Q("#ktphi", p) || $("ktphi"); if (L0) L0.textContent = mt(x); if (H0) H0.textContent = mt(y); },
    ktpq: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.ktP); if (!p) return; const n = Math.floor(+digits(v) || 0); if (n >= mnOf(p)) setQ(p, n, true); }
  }
});
})();
