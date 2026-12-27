/* أرشيف: a shop for vintage and second-hand clothes, where each piece is one of a kind and carries a number. The page is an archive
   table: a grey archival board for the ground, prints with white borders for the pictures, a label-maker tape for the big title, a
   stamp-pad violet for what you press and for the stamps, manila for the tags. Three voices: titles printed (Handjet, a dot-matrix
   face), numbers typed (Courier Prime), notes written by hand (Ruwudu, a Ruqaa hand). The home opens on the owner's pictures pinned
   at an angle with the title on a tape across them (they drop onto the board once a visit); a dark band of the owner's words (or the
   shop's own: how many pieces, the oldest year, the decades); the sections as folder tabs; the newest pieces as prints with
   «رقم 0142» under the name; «عبر السنين» (the owner's years, or the decades the pieces come from); the owner's words between two
   pictures; a wall of polaroids with a stamp (the year or the condition); a catalogue block (the pieces available now, the oldest
   year); the pieces by price, in three ranges cut from the shop's own prices. Nothing here states a fact the owner didn't write or
   the shop's data doesn't show: «آخر قطعة» only when the stock is one. */
(() => {
const t = T.arsheef = {
  id: "arsheef",
  f: "family=Handjet:wght@300..700&family=Courier+Prime:ital,wght@0,400;0,700;1,400&family=Ruwudu:wght@400;600&family=Noto+Naskh+Arabic:wght@400;500;600",
  fd: ["Handjet,'Noto Naskh Arabic',monospace", "Handjet,'Courier Prime',monospace"],
  ft: ["'Noto Naskh Arabic',Tahoma,serif", "'Noto Naskh Arabic',Georgia,serif"],
  tk: {
    light: { bg: "#dddbd4", bg2: "#d1cec5", fg: "#1e1c24", mut: "#55525c", line: "#c4c1b7", line2: "#a19d93", card: "#f7f6f2", ac: "#4b3796", ok: "#2f6a48", mn: "#e3c97a", mnf: "#1e1c24", dk: "#24202e", dkf: "#ece8df", dkm: "#bbb5c8", tp: "#2a2238", tpf: "#f6f4ee", ix: "#efe4c3", ixf: "#1e1c24", hd: "#dddbd4", hdf: "#1e1c24", r: "3px", rl: "8px", rb: "999px" },
    dark: { bg: "#16141b", bg2: "#1e1b24", fg: "#ebe7de", mut: "#a8a3b0", line: "#2c2834", line2: "#463f50", card: "#24212b", ac: "#b4a3ff", ok: "#8fd0a8", mn: "#cdb468", mnf: "#1a1720", dk: "#0e0c12", dkf: "#e8e4db", dkm: "#a49eb2", tp: "#e8e4db", tpf: "#1e1a26", ix: "#2a2631", ixf: "#ebe7de", hd: "#16141b", hdf: "#ebe7de", r: "3px", rl: "8px", rb: "999px" }
  },
  acMin: { light: 3.2, dark: 3.2 },
  sw: ["#4b3796", "#dddbd4", "#24202e", "#e3c97a"],
  usesSlides: true
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), Q = (s, r) => (r || document).querySelector(s), QA = (s, r) => [...(r || document).querySelectorAll(s)];
const has2 = v => !!(v && (Array.isArray(v) ? (v[0] || v[1]) : v));
const O = (k, d) => { const v = (LK().opts || {})["arsheef." + k]; return v == null || v === "" || (Array.isArray(v) && !v.length) || (Array.isArray(v) && typeof v[0] !== "object" && !has2(v)) ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const X = p => p.x || {};
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const ll = (id, cls, h) => `<a class="${cls || ""}" href="${url("list", id)}" data-a="go:list:${id}">${h}</a>`;
const sv = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const nP = n => S.lang === "en" ? `${num(n)} ${n === 1 ? "piece" : "pieces"}` : n === 1 ? "قطعة واحدة" : n === 2 ? "قطعتين" : n <= 10 ? `${num(n)} قطع` : `${num(n)} قطعة`;
const digits = s => String(s || "").replace(/[٠-٩]/g, d => "٠١٢٣٤٥٦٧٨٩".indexOf(d)).replace(/٫/g, ".");
const rowsOf = (k, cols) => (Array.isArray(O(k, [])) ? O(k, []) : []).filter(r => r && typeof r === "object" && cols.some(c => String(r[c] || "").trim()));
const rowT = (r, a, e) => esc(S.lang === "en" && String(r[e] || "").trim() ? r[e] : r[a] || r[e] || "");
/* icons the engine doesn't have (line drawings like the rest) */
const IC = {
  hanger: '<path d="M12 7a2 2 0 1 1 2-2c0 1-1 1.6-2 2.3V9"/><path d="M12 9 3 16.5a1 1 0 0 0 .6 1.8h16.8a1 1 0 0 0 .6-1.8z"/>',
  reg: '<circle cx="12" cy="12" r="5.5"/><path d="M12 2.5v19M2.5 12h19"/>',
  tag0: '<path d="M3.5 12.5 11 5h8v8l-7.5 7.5a1.5 1.5 0 0 1-2.1 0l-5.9-5.9a1.5 1.5 0 0 1 0-2.1z"/><circle cx="15.5" cy="8.5" r="1.4"/>',
  ruler: '<rect x="2.5" y="8" width="19" height="8" rx="1.5"/><path d="M6 8v3M9.5 8v4.5M13 8v3M16.5 8v4.5"/>',
  card: '<rect x="3" y="5" width="18" height="14" rx="1.5"/><path d="M7 9.5h6M7 13h10M7 16h8"/><circle cx="17" cy="9.5" r="1.3"/>',
  grid2: '<rect x="4" y="4" width="7" height="16" rx="1"/><rect x="13" y="4" width="7" height="16" rx="1"/>',
  grid3: '<rect x="3" y="5" width="5" height="14" rx="1"/><rect x="9.5" y="5" width="5" height="14" rx="1"/><rect x="16" y="5" width="5" height="14" rx="1"/>',
  grid4: '<rect x="3" y="3" width="8" height="8" rx="1"/><rect x="13" y="3" width="8" height="8" rx="1"/><rect x="3" y="13" width="8" height="8" rx="1"/><rect x="13" y="13" width="8" height="8" rx="1"/>',
  filt: '<path d="M4 5h16l-6 7.5V19l-4 1.5v-8Z"/>',
  sort: '<path d="M7 4v16M3.5 16.5 7 20l3.5-3.5M17 20V4M13.5 7.5 17 4l3.5 3.5"/>',
  home: '<path d="M4 11 12 4l8 7v9H4z"/><path d="M10 20v-5h4v5"/>',
  cats: '<path d="M3 8h7l2 2h9v9H3z"/><path d="M3 8V5h6l2 2"/>',
  mail: '<rect x="3.5" y="5.5" width="17" height="13" rx="2"/><path d="m4 6.5 8 6 8-6"/>',
  set: '<path d="M8 3h8l3 4-3 2v4H8V9L5 7z"/><path d="M8 13h8l1 8h-4l-1-5-1 5H7z"/>',
  wash: '<path d="M4 7h16l-1.6 11.2a2 2 0 0 1-2 1.8H7.6a2 2 0 0 1-2-1.8z"/><path d="M4 7c1.4-1.6 2.6-1.6 4 0s2.6 1.6 4 0 2.6-1.6 4 0 2.6 1.6 4 0"/>',
  eye: '<path d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12z"/><circle cx="12" cy="12" r="3"/>'
};
const ic = (k, c) => IC[k] ? sv(IC[k], c) : ico(k, c);
const on = k => { const l = LK().sections || []; return !l.length || l.some(s => s.t === k && s.on !== false); };

/* ---- what the template knows: a piece's number, its year (and decade), its condition, its measurements ---- */
const COND = [["tag", "جديدة بالتيكيت", "New with tags", "جديدة", "New"], ["like", "زي الجديدة", "Like new", "زي الجديدة", "Like new"], ["vgood", "مستعملة بحالة ممتازة", "Worn, excellent", "ممتازة", "Excellent"], ["good", "مستعملة بحالة كويسة", "Worn, good", "كويسة", "Good"], ["fix", "محتاجة تصليح بسيط", "Needs a small fix", "تصليح بسيط", "Small fix"]];
const condOf = p => { const k = X(p).cond; return COND.some(x => x[0] === k) ? k : ""; };
const condN = (k, short) => { const x = COND.find(y => y[0] === k); return x ? (short ? _(x[3], x[4]) : _(x[1], x[2])) : ""; };
const yrOf = p => { const y = Math.round(+digits(X(p).yr)); return y >= 1900 && y <= 2030 ? y : 0; };
const decOf = p => { const y = yrOf(p); return y ? Math.floor(y / 10) * 10 : 0; };
const DEC = { 1900: ["أول القرن", "the 1900s"], 1920: ["العشرينات", "the 1920s"], 1930: ["التلاتينات", "the 1930s"], 1940: ["الأربعينات", "the 1940s"], 1950: ["الخمسينات", "the 1950s"], 1960: ["الستينات", "the 1960s"], 1970: ["السبعينات", "the 1970s"], 1980: ["التمانينات", "the 1980s"], 1990: ["التسعينات", "the 1990s"], 2000: ["الألفينات", "the 2000s"] };
const decN = d => DEC[d] ? _(DEC[d][0], DEC[d][1]) : _(`سنين الـ${d}`, `the ${d}s`);   /* the 1910s have no everyday name */
/* the piece's number: the owner's, else its number in the shop */
const noOf = p => { const v = String(tx2(X(p).no) || "").trim().replace(/^(?:no\.?|№|#|رقم)\s*/i, ""); return v ? v.slice(0, 14) : String(p.id).padStart(4, "0"); };
const noL = p => `<span class="xrno"><i>${_("رقم", "No.")}</i> <bdi dir="ltr">${esc(noOf(p))}</bdi></span>`;
const numsOn = () => O("nums", true) !== false;
const MEAS = [["ch", "عرض الصدر", "Chest"], ["ln", "الطول", "Length"], ["sl", "الكم", "Sleeve"], ["ws", "الوسط", "Waist"]];
const measOf = p => MEAS.map(k => [k, Math.round(+digits(X(p)[k[0]]))]).filter(x => x[1] > 0);
const sizeI = p => { const i = p.o.findIndex(o => !window.isColor(o) && /مقاس|size/i.test(o.n.join(" "))); return i >= 0 ? i : p.o.length === 1 && !window.isColor(p.o[0]) ? 0 : -1; };
const colI = p => p.o.findIndex(o => window.isColor(o));
const sizesOf = (p, can) => { const i = sizeI(p); return i < 0 ? [] : p.o[i].v.filter(v => !can || p.vs.some(x => x.can && x.vals[i] === v[0])); };
const colsOf = p => { const i = colI(p); return i < 0 ? [] : p.o[i].v; };
const off = (p, v) => { const o = v ? v.old : p.old, x = v ? v.pr : p.pr; return o > x && o > 0 ? Math.round((o - x) / o * 100) : 0; };
const mnOf = p => Math.max(1, p.mn || 1);
const cap = (p, v) => { let c = Math.min(999, p.mx || (SH.order && SH.order.maxQty) || 20); if (v && v.st != null && p.om !== "order") c = Math.min(c, Math.max(0, v.st)); else if (!p.o.length && p.st != null && p.om !== "order") c = Math.min(c, Math.max(0, p.st)); return c; };
/* one left: told only from the stock the owner keeps (a piece without options, or the chosen mix) */
/* the only one left: the variant chosen has 1, or (on a card) the sizes still available hold 1 between them, or a piece with no sizes has 1 */
const lastOne = (p, v) => p.av && p.om !== "order" && (v ? v.st === 1 : p.o.length ? (l => l.length > 0 && l.reduce((a, x) => a + (x.st == null ? 99 : x.st), 0) === 1)(p.vs.filter(x => x.can && x.st !== 0)) : p.st === 1);
const vLabel = (p, v) => v.vals.map((x, i) => window.valN(p, i, x)).join("، ");

/* ---- the owner's «بكدج» offers (the server charges the set's price) ---- */
const packs = () => (window.OFFERS || []).filter(o => o.t === "pack" && o.r && +o.r.price > 0).map(o => { const ids = ((o.r.scope || {}).prods || []).map(String), l = ids.map(P).filter(Boolean); return { o, l, ok: ids.length >= 2 && l.length === ids.length && l.every(p => p.av && !p.ask.length) }; }).filter(x => x.ok);
const sumOf = l => l.reduce((s, p) => s + p.lo, 0);
const packsWith = p => packs().filter(x => x.l.includes(p));

/* ---- cards: a print with a white border; the number (and the year) typed under the name ---- */
const favN = () => Object.keys(S.fav || {}).filter(P).length;
const noPic = (p, big) => `<span class="xrnop${big ? " big" : ""}" aria-hidden="true">${ic("hanger")}<small>${esc(_(SH.name))}</small></span>`;
const heart = (p, c) => `<button class="${c || "ic xrfv"}" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Wish list")}: ${esc(pnt(p))}">${ico("heart")}</button>`;
const ownL = p => { const o = p.of && (window.OFFERS || []).find(x => x.i === p.of); return !!(o && o.lk && _(o.lk.badge || ["", ""])); };
const NEWB = p => `<em class="bdg new">${window.BADGE.new(p)}</em>`;   /* the engine says «جديد»: on a used piece that reads as its condition, so here it says it just came in */
const flag = (p, v) => { const b0 = badge(p), b = p.b[0] === "low" && lastOne(p, v) ? "" : p.b[0] === "new" && b0 === NEWB(p) ? `<em class="bdg new">${_("لسه واصلة", "Just in")}</em>` : b0, k = off(p, v);   /* «آخر قطعة» says it better than «آخر قطع» */ return p.av && k && !ownL(p) ? `<em class="bdg xrpc">-${num(k)}%</em>` : b; };
/* the card's stamp: only while one-offs are the exception; in a shop where most pieces are the only one (the shop says so in its own words)
   a stamp on every card says nothing, and the piece's page still says «آخر قطعة» */
let lmK = "", lmV = false;
const lastMany = () => { const k = t.P.length + ":" + (t.P[0] || {}).id; if (k !== lmK) { const a = t.P.filter(p => p.av); lmK = k; lmV = a.length >= 4 && a.filter(p => lastOne(p)).length >= a.length * .6; } return lmV; };
const lastB = p => lastOne(p) && !lastMany() ? `<em class="xrlast">${_("آخر قطعة", "Last one")}</em>` : "";
const condT = p => condOf(p) ? `<span class="xrcd">${condN(condOf(p), 1)}</span>` : "";
const rateL = p => window.gh(p, q => `<span class="xrrw">${stars(q.rt)}<small>(${num(q.rv)})</small></span>`);
const cardIm = p => { const s = sel(p), ci = colI(p), x = ci >= 0 && s[ci] ? window.imOf(p, s) : p.im[0], two = p.im[1] && (!x || p.im[1].p !== x.p) ? p.im[1] : null; return x ? `${im(x, "", "", "(min-width:1200px) 300px, (min-width:700px) 30vw, 46vw")}${two && !(ci >= 0 && s[ci]) ? im(two, "", "xr2", "(min-width:1200px) 300px, 30vw") : ""}` : noPic(p); };
const dots = p => { const ci = colI(p); if (ci < 0) return ""; const g = p.o[ci], s = sel(p), L = g.v.filter(v => v[2]); if (L.length < 2) return ""; return `<div class="xrdt" role="group" aria-label="${E(g.n)}">${L.slice(0, 6).map(v => { const vi = g.v.indexOf(v); return `<button data-a="xrcol:${p.id}:${ci}:${vi}" aria-pressed="${s[ci] === v[0]}" aria-label="${E(v)}" style="--c:${esc(v[2])}"${window.canVal(p, ci, v[0]) ? "" : ' class="no"'}></button>`; }).join("")}${L.length > 6 ? `<small>+${num(L.length - 6)}</small>` : ""}</div>`; };
const sizL = p => { const L = sizesOf(p); if (!L.length || L.length > 8) return ""; const i = sizeI(p); if (L.length === 1) return `<p class="xrsz">${_("مقاس", "Size")} <span>${E(L[0])}</span></p>`; return `<p class="xrsz" aria-label="${_("المقاسات", "Sizes")}">${L.map(v => `<span${p.vs.some(x => x.can && x.vals[i] === v[0]) ? "" : ' class="no"'}>${E(v)}</span>`).join("")}</p>`; };
let ayK = "", ayV = false;
const anyYr = () => { const k = t.P.length + ":" + (t.P[0] || {}).id; if (k !== ayK) { ayK = k; ayV = t.P.some(yrOf); } return ayV; };   /* a card with no year keeps the line, so the prices in a row line up */
const metaL = p => { const y = yrOf(p); return numsOn() || anyYr() ? `<p class="xrmeta">${numsOn() ? noL(p) : ""}${y ? `<span class="xryr"><bdi dir="ltr">${y}</bdi></span>` : ""}</p>` : ""; };
const needsPick = p => (p.o.length && !sel(p).every(Boolean)) || p.ask.length;
const addB = p => p.av && !CATL ? `<button class="xradd" data-a="xradd:${p.id}" aria-label="${needsPick(p) ? _("اختار وضيف", "Choose & add") : _("أضف إلى السلة", "Add to bag")}: ${esc(pnt(p))}">${ico("bag")}<span>${_("ضيفها", "Add")}</span></button>` : "";
const card = p => `<article class="xrc${p.av ? "" : " out"}" data-p="${p.id}"><div class="xrfr"><div class="xrp"><a class="xrim" ${lnk(p)} tabindex="-1" aria-hidden="true">${cardIm(p)}</a>${condT(p)}${heart(p)}<span class="xrbl">${flag(p, null)}${lastB(p)}</span>${addB(p)}</div><div class="xri"><h3><a ${lnk(p)}>${pn(p)}</a></h3>${metaL(p)}<p class="xrpz">${pr(p)}</p>${dots(p)}${sizL(p)}${rateL(p)}</div></div></article>`;
const grid = (l, g) => `<div class="xrg" data-g="${g || ""}">${l.map(p => card(p)).join("")}</div>`;
const rail = (k, l, f) => l.length ? `<div class="xrrl"><button class="ic xraw p" data-a="xrrl:-1" aria-label="${_("اللي قبله", "Previous")}">${ico("back", "fl")}</button><div class="xrrt" data-k="${k}">${l.map(f || (p => card(p))).join("")}</div><button class="ic xraw n" data-a="xrrl:1" aria-label="${_("اللي بعده", "Next")}">${ico("next", "fl")}</button></div>` : "";
const head = (ti, more, sub0, id) => `<div class="xrsh"><div class="xrst"><h2${id ? ` id="${id}"` : ""}>${ti}</h2>${sub0 ? `<p>${sub0}</p>` : ""}</div>${more ? `<a class="xrmr" ${more}>${_("شوف الكل", "See all")}</a>` : ""}</div>`;
const crumb = l => `<nav class="crk xrcr" aria-label="${_("مسار الصفحة", "Breadcrumb")}"><a href="${url("home")}" data-a="go:home">${_("الرئيسية", "Home")}</a>${l.map(x => ` <i>/</i> ${x}`).join("")}</nav>`;
const band = (ti, crumbs, sub0) => `<div class="xrband"><div class="xrw">${crumbs}<h1>${ti}</h1>${sub0 ? `<p>${sub0}</p>` : ""}</div></div>`;

/* ---- the header: the shop's name in an oval at the start, the menu beside it, the icons at the end ---- */
const navL = () => { const l = menuItems(); return `<nav class="xrnav" aria-label="${_("القايمة", "Menu")}" data-k="nav">${l.some(x => x.t === "home") ? "" : `<a href="${url("home")}" data-a="go:home"${S.view === "home" ? ' aria-current="page"' : ""}>${_("الرئيسية", "Home")}</a>`}${l.map(x => mLink(x, x.cat && S.view === "list" && (S.arg === x.cat.id || (CATS[S.arg] && CATS[S.arg].p === x.cat.id)) ? 'aria-current="page"' : "")).join("")}${sale().length && !l.some(x => x.t === "offers") ? `<a href="${url("list", "sale")}" data-a="go:list:sale"${S.view === "list" && S.arg === "sale" ? ' aria-current="page"' : ""}>${_("العروض", "Offers")}</a>` : ""}</nav>`; };

/* ---- the home ---- */
const cats0 = () => t.cats.filter(k => window.inCat(k.id).length);
const avail = () => t.P.filter(p => p.av);
/* the pictures pinned on the board: the owner's slides, then (switch «pics») the sections' and the pieces' own pictures */
const TILT = [-4, 3, -2, 4.5], allLk = () => `href="${url("list", "all")}" data-a="go:list:all"`;
const pinL = L => {
  const out = L.filter(x => x.img).map((x, i) => ({ h: `<picture>${x.imgM ? `<source media="(max-width:699px)" srcset="${SH.img}${esc(x.imgM)}">` : ""}<img src="${SH.img}${esc(x.img)}" alt="" style="object-position:${+x.x || 50}% ${+x.y || 50}%"${i ? ' loading="lazy"' : ' fetchpriority="high"'} decoding="async"></picture>`, lk: x.link ? link(x.link) : allLk(), cap: i && has2(x.title) ? esc(_(x.title)).split("\n")[0] : "" }));
  if (O("pics", true) !== false && out.length < 4) {
    const seen0 = new Set();
    cats0().filter(k => k.im).slice(0, 2).forEach(k => { if (out.length < 4) out.push({ h: im(k.im, "", "", "(min-width:900px) 24vw, 46vw"), lk: `href="${url("list", k.id)}" data-a="go:list:${k.id}"`, cap: E(k.n) }); });
    [...avail().filter(p => p.ft), ...(window.newest ? window.newest(20) : t.P).filter(p => p.av)].forEach(p => { if (out.length < 4 && p.im[0] && !seen0.has(p.id)) { seen0.add(p.id); out.push({ h: im(p.im[0], "", "", "(min-width:900px) 24vw, 46vw"), lk: lnk(p), cap: numsOn() ? `${_("رقم", "No.")} <bdi dir="ltr">${esc(noOf(p))}</bdi>` : pn(p) }); } });
  }
  return out.slice(0, 4);
};
const hero = () => {
  const L = (typeof window.slides === "function" ? window.slides() : []).filter(x => x.img || has2(x.title)), s0 = L.find(x => has2(x.title)) || L[0] || {}, pins = pinL(L);
  const ti = has2(s0.title) ? _(s0.title) : _(SH.name), lines = String(ti).split(/\n+/).map(x => x.trim()).filter(Boolean).slice(0, 3), lk = s0.link ? link(s0.link) : allLk();
  return `<section class="xrhero n${pins.length}${pins.length ? "" : " none"}" aria-label="${esc(_(SH.name))}"><h1 class="sr">${esc(_(SH.name))}</h1><div class="xrw xrhw">${pins.length ? `<div class="xrboard">${pins.map((x, i) => `<a class="xrpin p${i}" style="--r:${TILT[i]}deg;--i:${i}" ${x.lk}${i ? ' tabindex="-1" aria-hidden="true"' : ` aria-label="${esc(lines.join(" "))}"`}><span class="xrpi">${x.h}</span>${x.cap ? `<span class="xrcap">${x.cap}</span>` : ""}</a>`).join("")}</div>` : ""}<div class="xrht"><p class="xrtape" aria-hidden="true">${lines.map(x => `<span>${esc(x)}</span>`).join("<br>")}</p>${has2(s0.text) ? `<p class="xrlead">${E(s0.text)}</p>` : ""}<div class="xrhb"><a class="cta xrcta" ${lk}>${E(has2(s0.btn) ? s0.btn : ["اتفرّج على الأرشيف", "Browse the archive"])}</a>${t.cats.length > 1 ? `<a class="xrgho" href="${url("cats")}" data-a="go:cats">${_("الأقسام", "Sections")}</a>` : ""}</div></div></div></section>`;
};
/* the dark band: the owner's «شريط متحرك» section or words, else what the shop's data says */
/* the four decades with the most pieces, oldest first (the band and «عبر السنين» say the same) */
const topDec = () => { const g = new Map(); t.P.forEach(p => { const d = decOf(p); if (d) g.set(d, (g.get(d) || 0) + 1); }); return [...g.entries()].sort((a, b) => b[1] - a[1] || a[0] - b[0]).slice(0, 4).map(x => x[0]).sort((a, b) => a - b); };
const mqWords = () => {
  const ms = (LK().sections || []).find(s => s.t === "marquee" && s.on !== false), own = (ms && _(ms.text || ["", ""])) || tx2(O("mq", "")); const sp = v => String(v).split(/\s*[،,|•✦*·]\s*|\s{2,}/).map(x => x.trim()).filter(Boolean); if (own && sp(own).length >= 2) return sp(own).slice(0, 10).map(esc);
  const L = [], n = avail().length, ys = t.P.map(yrOf).filter(Boolean), ds = [...new Set(t.P.map(decOf).filter(Boolean))].sort();
  if (n >= 4) L.push(_(`${num(n)} قطعة في الأرشيف`, `${num(n)} pieces in the archive`));
  if (ys.length) L.push(_(`أقدم قطعة من ${Math.min(...ys)}`, `oldest piece from ${Math.min(...ys)}`));
  if (numsOn() && n >= 2) L.push(_("كل قطعة ليها رقم", "every piece has a number"));
  if (ds.length >= 2) topDec().forEach(d => L.push(decN(d)));
  cats0().slice(0, 4).forEach(k => L.push(E(k.n)));
  return L.length >= 3 ? L : [];
};
const mqSec = () => { if (O("marq", true) === false) return ""; const w = mqWords(); if (!w.length) return ""; const run = w.map(x => `<span>${x}</span>${ic("reg", "xrx")}`).join(""); return `<section class="xrmq" aria-label="${w.map(x => x.replace(/<[^>]+>/g, "")).join("، ")}"><div class="xrmqr" aria-hidden="true"><div>${run}${run}${run}${run}</div></div></section>`; };
/* the sections as folder tabs: the name on the tab, how many pieces inside */
const foldSec = () => { const l = cats0().slice(0, 10); if (l.length < 2) return ""; return `<section class="xrw xrsec xrfds" aria-labelledby="xrfh">${head(_("الأقسام", "Sections"), "", "", "xrfh")}<div class="xrfdr" data-k="folds">${l.map((k, i) => `<a class="xrfd" href="${url("list", k.id)}" data-a="go:list:${k.id}" style="--i:${i}"><span class="xrfdt">${E(k.n)}</span><span class="xrfdb">${k.im ? `<span class="xrfdi">${im(k.im, "", "", "120px")}</span>` : ""}<small>${nP(window.inCat(k.id).filter(p => p.av).length || window.inCat(k.id).length)}</small></span></a>`).join("")}</div></section>`; };
/* the newest pieces (the owner's featured ones first) */
/* the home page shows a piece once where it can: each section below prefers the pieces the sections above it did not show */
const SEEN = new Set(), unseen = l => [...l.filter(p => !SEEN.has(p.id)), ...l.filter(p => SEEN.has(p.id))], mark = l => (l.forEach(p => p && SEEN.add(p.id)), l);
const newL = () => { const f = t.P.filter(p => p.av && p.ft), n = window.newest ? window.newest(16) : t.P; return [...new Set([...f, ...n.filter(p => p.av)])].slice(0, 8); };
const newSec = () => { const l = mark(newL()); return l.length > 1 ? `<section class="xrw xrsec">${head(esc(_(O("rowT", ["اتضاف للأرشيف", "Just catalogued"]))), `href="${url("list", "all")}" data-a="xrnewall"`)}${grid(l)}</section>` : ""; };
/* «عبر السنين»: the owner's years, else the decades the pieces come from (from their «سنة القطعة»), each with one of its pieces */
const timeL = () => {
  const own = rowsOf("timeR", ["y", "t", "te"]).slice(0, 4).map((r, i) => ({ y: esc(String(r.y || "").trim()), t: rowT(r, "t", "te"), d: rowT(r, "d", "de"), img: O("timeI" + (i + 1), ""), dec: 0 })); if (own.length >= 2) return own;
  const g = new Map(); t.P.forEach(p => { const d = decOf(p); if (d) (g.get(d) || g.set(d, []).get(d)).push(p); }); if (g.size < 2) return [];
  return [...g.entries()].sort((a, b) => b[1].length - a[1].length || a[0] - b[0]).slice(0, 4).sort((a, b) => a[0] - b[0]).map(([d, l]) => ({ y: String(d), t: decN(d), d: nP(l.length), img: (mark([unseen(l).find(p => p.av && p.im[0]) || l.find(p => p.im[0]) || { im: [] }])[0]).im[0], dec: d }));
};
const timeSec = () => { if (O("time", true) === false) return ""; const l = timeL(); if (l.length < 2) return ""; const pics = l.some(x => x.img);
  return `<section class="xrw xrsec xrtime${pics ? " pics" : ""}" aria-labelledby="xrth">${head(esc(_(O("timeT", ["عبر السنين", "Through the years"]))), "", "", "xrth")}<ol class="n${l.length}">${l.map(x => { const inner = `<span class="xrdot" aria-hidden="true"></span><b class="xryear"><bdi dir="ltr">${x.y}</bdi></b><span class="xrtt0">${x.t}</span>${x.d ? `<small>${x.d}</small>` : ""}${x.img ? `<span class="xrtp">${im(x.img, "", "", "(min-width:900px) 22vw, 44vw")}</span>` : ""}`; return `<li>${x.dec ? `<a href="${url("list", "all")}" data-a="xrdec:${x.dec}">${inner}</a>` : `<div>${inner}</div>`}</li>`; }).join("")}</ol></section>`; };
/* the owner's words between two pictures (only when they wrote them) */
const picsFrom = (own, n) => { const L = own.filter(Boolean); unseen([...new Set([...avail().filter(p => p.ft), ...avail()])]).forEach(p => { if (L.length < n && p.im[0] && !L.includes(p.im[0])) { L.push(p.im[0]); SEEN.add(p.id); } }); return L.slice(0, n); };
const quoteSec = () => { if (O("quote", true) === false) return ""; const q = String(tx2(O("quoteT", "")) || "").trim(); if (!q) return ""; const by = String(tx2(O("quoteBy", "")) || "").trim(), pics = picsFrom([O("quoteI1", ""), O("quoteI2", "")], 2);
  return `<section class="xrw xrsec xrq n${pics.length}">${pics[0] ? `<span class="xrqp a">${im(pics[0], "", "", "(min-width:900px) 26vw, 44vw")}</span>` : ""}<figure class="xrqt"><blockquote><p>${_("«", "“")}${esc(q)}${_("»", "”")}</p></blockquote>${by ? `<figcaption>${esc(by)}</figcaption>` : ""}</figure>${pics[1] ? `<span class="xrqp b">${im(pics[1], "", "", "(min-width:900px) 26vw, 44vw")}</span>` : ""}</section>`; };
/* a wall of polaroids: the featured pieces, then those with a year, then the newest; a stamp with the year, else the condition */
const ROT = [-3, 2.2, -1.4, 3, -2.4, 1.6];
const wallL = () => { const l = avail().filter(p => p.im[0]), n = window.newest ? window.newest(40).filter(p => p.av && p.im[0]) : l; return mark(unseen([...new Set([...l.filter(p => p.ft), ...l.filter(yrOf), ...n])]).slice(0, 6)); };
const stamp = p => { const y = yrOf(p), c = condOf(p); return y ? `<i class="xrstp" aria-hidden="true"><small>${_("سنة", "year")}</small><b dir="ltr">${y}</b></i>` : c ? `<i class="xrstp w" aria-hidden="true"><b>${condN(c, 1)}</b></i>` : ""; };
const wallSec = () => { if (O("wall", true) === false) return ""; const l = wallL(); if (l.length < 3) return ""; return `<section class="xrsec xrwall" aria-labelledby="xrwh"><div class="xrw">${head(esc(_(O("wallT", ["صور من الأرشيف", "From the archive"]))), "", "", "xrwh")}</div><div class="xrwr" data-k="wall">${l.map((p, i) => `<a class="xrpo" ${lnk(p)} style="--r:${ROT[i % ROT.length]}deg"><span class="xrpoi">${im(p.im[0], "", "", "(min-width:900px) 20vw, 60vw")}</span><span class="xrpoc">${pn(p)}</span>${stamp(p)}</a>`).join("")}</div></section>`; };
/* the catalogue: how many pieces can be bought now, the oldest year (or the sections), beside two of the pieces with their tags */
const mosSec = () => { if (O("mos", true) === false) return ""; const av = avail(); if (av.length < 3) return ""; const ps = [...new Set([...av.filter(p => p.ft), ...window.best(30).filter(p => p.av), ...av])].filter(p => p.im[0]); if (ps.length < 2) return ""; mark(unseen(ps).slice(0, 2)).forEach((p, i) => { ps[i] = p; });
  const [a, b] = ps, ys = t.P.filter(yrOf).sort((x, y) => yrOf(x) - yrOf(y)), old = ys[0], cs = cats0();
  const tag = p => `<span class="xrtag"><b>${pn(p)}</b>${pr(p)}</span>`;
  const dark = old ? `<a class="xrmb d" ${lnk(old)}><span>${_("أقدم قطعة عندنا", "Our oldest piece")}</span><b dir="ltr">${yrOf(old)}</b><small>${pn(old)}</small></a>` : cs.length >= 2 ? `<a class="xrmb d" href="${url("cats")}" data-a="go:cats"><span>${_("الأقسام", "Sections")}</span><b dir="ltr">${num(cs.length)}</b><small>${cs.slice(0, 3).map(k => E(k.n)).join(_("، ", ", "))}</small></a>` : "";
  return `<section class="xrw xrsec xrmos${dark ? "" : " one"}" aria-label="${esc(_(O("mosT", ["الكتالوج كله", "The whole catalogue"])))}"><a class="xrmp big" ${lnk(a)}>${im(a.im[0], "", "", "(min-width:900px) 46vw, 100vw")}${tag(a)}</a><a class="xrmb v" href="${url("list", "all")}" data-a="xrclr"><span>${esc(_(O("mosT", ["الكتالوج كله", "The whole catalogue"])))}</span><b dir="ltr">${num(av.length)}</b><small>${_("قطعة متاحة دلوقتي", av.length === 1 ? "piece available now" : "pieces available now")}</small></a>${dark}<a class="xrmp side" ${lnk(b)}>${im(b.im[0], "", "", "(min-width:900px) 24vw, 50vw")}${tag(b)}</a></section>`; };
/* by price: three ranges cut from the shop's own prices (a third of the pieces each, rounded) */
const nice = v => { const s = v >= 5000 ? 500 : v >= 1000 ? 100 : v >= 200 ? 50 : 10; return Math.max(s, Math.round(v / s) * s); };
const inBand = x => avail().filter(p => p.lo >= x.lo && (!x.hi || p.lo <= x.hi));
const bands = () => { const l = avail().map(p => p.lo).filter(x => x > 0).sort((a, b) => a - b); if (l.length < 6) return []; const a = nice(l[Math.floor(l.length / 3)]); let b = nice(l[Math.floor(l.length * 2 / 3)]); if (b <= a) b = nice(a * 1.5); if (b <= a) return [];
  const B = [{ lo: 0, hi: a - 1, t: _(`أقل من ${num(a)}`, `Under ${num(a)}`) }, { lo: a, hi: b - 1, t: `${num(a)} – ${num(b)}` }, { lo: b, hi: 0, t: _(`${num(b)} وأكتر`, `${num(b)} and up`) }].filter(x => inBand(x).length); return B.length >= 2 ? B : []; };
const priceIn = () => { const B = bands(), k = Math.min(B.length - 1, Math.max(0, S.ui.xrpb || 0)), x = B[k]; if (!x) return ""; const l = inBand(x).slice(0, 8); return `<div class="xrpcs" role="group" aria-label="${_("السعر", "Price")}">${B.map((y, i) => `<button data-a="xrpb:${i}" aria-pressed="${i === k}">${y.t}</button>`).join("")}</div>${grid(l)}${inBand(x).length > 8 ? `<p class="xrpm"><a class="xrgho" href="${url("list", "all")}" data-a="xrpball:${k}">${_(`كل اللي في الرينج ده (${num(inBand(x).length)})`, `Everything in this range (${num(inBand(x).length)})`)}</a></p>` : ""}`; };
const priceSec = () => { if (O("price", true) === false || CATL || !bands().length) return ""; return `<section class="xrw xrsec xrprice" id="xrprice" aria-labelledby="xrph"><div class="xrsh"><div class="xrst"><h2 id="xrph">${esc(_(O("priceT", ["اتسوق الأرشيف بالسعر", "Shop the archive by price"])))}</h2></div></div><div id="xrpin">${priceIn()}</div></section>`; };
const bestSec = () => { if (!on("best")) return ""; const l = window.best(12).filter(p => p.av && p.sd > 0).slice(0, 10); return l.length > 2 ? `<section class="xrw xrsec">${head(_("الأكتر طلبًا", "Most ordered"), `href="${url("list", "all")}" data-a="xrbestall"`)}${rail("rbest", l)}</section>` : ""; };
const saleSec = () => { if (!on("sale")) return ""; const l = sale().filter(p => p.av).slice(0, 12); return l.length > 1 ? `<section class="xrw xrsec">${head(_("عليها خصم", "On sale"), `href="${url("list", "sale")}" data-a="go:list:sale"`)}${rail("rsale", l)}</section>` : ""; };
const seenSec = () => { const l = window.seenP().filter(p => p.av).slice(0, 10); return l.length > 2 ? `<section class="xrw xrsec">${head(_("شفتهم قبل كده", "Recently viewed"))}${rail("rseen", l)}</section>` : ""; };
const allBand = () => t.P.length ? `<section class="xrw xrsec">${head(_("كل القطع", "Everything"), t.P.length > 8 ? `href="${url("list", "all")}" data-a="xrclr"` : "")}${grid(t.P.slice(0, 8))}</section>` : `<section class="xrw xrsec"><p class="mutp">${_("القطع لسه بتتجهّز.", "The pieces are on their way.")}</p></section>`;
const soc = () => { const so = SH.social || {}, l = [["fb", "sfb", "Facebook"], ["ig", "sig", "Instagram"], ["tt", "stt", "TikTok"], ["yt", "syt", "YouTube"], ["th", "sth", "Threads"]].filter(x => so[x[0]]); return l.length ? `<div class="xrso0">${l.map(x => `<a class="ic" href="${esc(so[x[0]])}" target="_blank" rel="noopener" aria-label="${x[2]}">${ico(x[1])}</a>`).join("")}</div>` : ""; };
const newsForm = () => `<form class="xrnf" data-s="news"><input type="tel" inputmode="tel" dir="ltr" autocomplete="tel" maxlength="20" placeholder="${_("رقم موبايلك", "Your mobile number")}" aria-label="${_("رقم الموبايل", "Mobile number")}"><button class="cta xrcta">${ico("wa")} ${_("اشترك", "Subscribe")}</button><p class="err" role="alert"></p></form>`;

/* ---- the list: filters kept while the customer moves around; 2/3/4 a row ---- */
const F = { at: "", cs: [], dc: 0, cd: "", z: "", k: "", out: 0, lo: 0, hi: 0, so: "", pg: 1 };
const clrF = () => { F.cs = []; F.dc = 0; F.cd = F.z = F.k = ""; F.out = 0; F.lo = F.hi = 0; F.pg = 1; };
const lbase = a => window.inCat(a || "all");
const fit = (l, skip) => { const subs = F.cs.length && skip !== "c" ? F.cs.map(c => new Set(window.inCat(c))) : null; return window.filt(l, { k: skip === "k" ? "" : F.k, z: skip === "z" ? "" : F.z, lo: skip === "p" ? 0 : F.lo, hi: skip === "p" ? 0 : F.hi }).filter(p => (!subs || subs.some(z => z.has(p))) && (skip === "dc" || !F.dc || decOf(p) === F.dc) && (skip === "cd" || !F.cd || condOf(p) === F.cd) && (!F.out || p.av)); };
const nF = () => [F.cs.length, F.dc, F.cd, F.z, F.k, F.out, F.lo, F.hi].filter(Boolean).length;
const rng = l => { let lo = Infinity, hi = 0; l.forEach(p => { lo = Math.min(lo, p.lo); hi = Math.max(hi, p.hi); }); return lo === Infinity ? [0, 0] : [Math.floor(lo / 10) * 10, Math.ceil(hi / 10) * 10]; };
const fold = (k, ti, body, open) => body ? `<details class="xrfg" data-f="${k}"${(S.ui.xrfo || {})[k] === false ? "" : open === false && !(S.ui.xrfo || {})[k] ? "" : " open"}><summary data-a="xrfold:${k}">${ti}${ico("down", "xrdn")}</summary><div class="xrfb0">${body}</div></details>` : "";
const chk = (a, pressed, label, n, dis) => `<button class="xrck" data-a="${a}" aria-pressed="${!!pressed}"${dis ? " disabled" : ""}><i aria-hidden="true">${ico("check")}</i><span>${label}</span>${n != null ? `<small>${num(n)}</small>` : ""}</button>`;
const SZORD = ["XXS", "XS", "S", "M", "L", "XL", "XXL", "2XL", "3XL", "4XL"];
const szKey = v => { const s = String(v).toUpperCase().trim(), i = SZORD.indexOf(s); return i >= 0 ? i : 100 + (parseFloat(digits(s)) || 999); };
const ZA = [], KA = [];
const zi = v => { let i = ZA.indexOf(v); if (i < 0) { ZA.push(v); i = ZA.length - 1; } return i; }, ki = v => { let i = KA.indexOf(v); if (i < 0) { KA.push(v); i = KA.length - 1; } return i; };
const filtH = a => {
  const B0 = lbase(a), k = CATS[a], subs = k ? k.sub.filter(s => window.inCat(s.id).length) : a === "all" || a === "sale" ? t.cats.filter(c => B0.some(p => p.cs.includes(c.id) || (CATS[p.c] && CATS[p.c].p === c.id))) : [];
  const Lc = fit(B0, "c"), [lo, hi] = rng(B0);
  let h = "";
  if (subs.length > 1) { const more = subs.length > 5 && !S.ui.xrcm && !subs.slice(5).some(s => F.cs.includes(s.id)); h += fold("c", _("الأقسام", "Sections"), (more ? subs.slice(0, 5) : subs).map(s => { const z = new Set(window.inCat(s.id)), n = Lc.filter(p => z.has(p)).length; return chk("xrfc:" + s.id, F.cs.includes(s.id), E(s.n), n, !n && !F.cs.includes(s.id)); }).join("") + (more ? `<button class="lk xrsm" data-a="xrcm">${_(`اعرض أكتر (${num(subs.length - 5)})`, `Show ${num(subs.length - 5)} more`)}</button>` : "")); }
  const dl = new Map(); fit(B0, "dc").forEach(p => { const d = decOf(p); if (d) dl.set(d, (dl.get(d) || 0) + 1); }); if (F.dc && !dl.has(F.dc)) dl.set(F.dc, 0);
  if (dl.size > 1 || F.dc) h += fold("dc", _("العقد", "Decade"), [...dl.entries()].sort((x, y) => x[0] - y[0]).map(([d, n]) => chk("xrfdc:" + d, F.dc === d, decN(d), n)).join(""));
  const cds = COND.map(x => ({ x, n: fit(B0, "cd").filter(p => condOf(p) === x[0]).length })).filter(o => o.n || F.cd === o.x[0]); if (cds.length > 1 || F.cd) h += fold("cd", _("الحالة", "Condition"), cds.map(o => chk("xrfcd:" + o.x[0], F.cd === o.x[0], _(o.x[1], o.x[2]), o.n)).join(""));
  const zl = new Map(); fit(B0, "z").forEach(p => sizesOf(p, 1).forEach(v => { const e = zl.get(v[0]) || zl.set(v[0], { v, n: 0 }).get(v[0]); e.n++; })); if (F.z && !zl.has(F.z)) zl.set(F.z, { v: [F.z, F.z], n: 0 });
  if (zl.size > 1 || F.z) h += fold("z", _("المقاس", "Size"), `<div class="xrfz">${[...zl.values()].sort((x, y) => szKey(x.v[0]) - szKey(y.v[0])).map(o => `<button data-a="xrfz:${zi(o.v[0])}" aria-pressed="${F.z === o.v[0]}">${E(o.v)}</button>`).join("")}</div>`);
  const kl = new Map(); fit(B0, "k").forEach(p => colsOf(p).forEach(v => { const e = kl.get(v[0]) || kl.set(v[0], { v, n: 0 }).get(v[0]); e.n++; }));
  if (kl.size > 1 || F.k) h += fold("k", _("اللون", "Colour"), `<div class="xrfk">${[...kl.values()].map(o => `<button data-a="xrfk:${ki(o.v[0])}" aria-pressed="${F.k === o.v[0]}" title="${E(o.v)}"><i style="--c:${esc(o.v[2] || "transparent")}"></i><span>${E(o.v)}</span></button>`).join("")}</div>`, false);
  h += fold("av", _("التوفر", "Availability"), chk("xrfout", F.out, _("المتاح بس", "Available only"), fit(B0, "").filter(p => p.av).length));
  if (hi > lo) h += fold("p", _("السعر", "Price"), `<div class="xrrg" style="--a:${((F.lo || lo) - lo) / (hi - lo) * 100}%;--b:${((F.hi || hi) - lo) / (hi - lo) * 100}%"><i></i><input type="range" min="${lo}" max="${hi}" step="10" value="${F.lo || lo}" data-i="xrpr:lo" data-c="xrpc:lo" aria-label="${_("أقل سعر", "Lowest price")}"><input type="range" min="${lo}" max="${hi}" step="10" value="${F.hi || hi}" data-i="xrpr:hi" data-c="xrpc:hi" aria-label="${_("أعلى سعر", "Highest price")}"></div><p class="xrpv0"><span>${_("من", "From")} <b id="xrplo">${mt(F.lo || lo)}</b></span><span>${_("لـ", "To")} <b id="xrphi">${mt(F.hi || hi)}</b></span></p>`);
  return h;
};
const PER = 12;
const pages = (n, pg, per) => { const c = Math.ceil(n / per); if (c < 2) return ""; const L = []; for (let i = 1; i <= c; i++) if (i === 1 || i === c || Math.abs(i - pg) <= 1) L.push(i); else if (L[L.length - 1] !== "…") L.push("…"); return `<nav class="xrpg" aria-label="${_("الصفحات", "Pages")}"><button class="ic" data-a="xrpg:${pg - 1}"${pg > 1 ? "" : " disabled"} aria-label="${_("الصفحة اللي قبلها", "Previous page")}">${ico("back", "fl")}</button>${L.map(i => i === "…" ? `<span>…</span>` : `<button data-a="xrpg:${i}" aria-current="${i === pg}">${num(i)}</button>`).join("")}<button class="ic" data-a="xrpg:${pg + 1}"${pg < c ? "" : " disabled"} aria-label="${_("الصفحة اللي بعدها", "Next page")}">${ico("next", "fl")}</button></nav>`; };
const chipsOn = () => { const L = []; F.cs.forEach(c => { if (CATS[c]) L.push([E(CATS[c].n), "xrfc:" + c]); }); if (F.dc) L.push([decN(F.dc), "xrfdc:" + F.dc]); if (F.cd) L.push([condN(F.cd), "xrfcd:" + F.cd]); if (F.z) L.push([_("مقاس ", "Size ") + esc(F.z), "xrfz:" + zi(F.z)]); if (F.k) L.push([esc(F.k), "xrfk:" + ki(F.k)]); if (F.out) L.push([_("المتاح بس", "Available only"), "xrfout"]); if (F.lo || F.hi) L.push([`${mt(F.lo || rng(lbase(S.arg))[0])} – ${mt(F.hi || rng(lbase(S.arg))[1])}`, "xrfp"]); return L.length ? `<div class="xrch">${L.map(x => `<button data-a="${x[1]}">${x[0]} ${ico("x")}</button>`).join("")}<button class="lk" data-a="xrclr0">${_("امسح الكل", "Clear all")}</button></div>` : ""; };
const dens = () => { const g = S.ui.xrg || ""; return `<div class="xrdv" role="group" aria-label="${_("طريقة العرض", "View")}">${[["2", "grid2"], ["3", "grid3"], ["4", "grid4"]].map(x => `<button class="ic xrdg" data-a="xrg:${x[0]}" aria-pressed="${g === x[0] || (!g && x[0] === "3")}" aria-label="${_(`${x[0]} في الصف`, `${x[0]} a row`)}">${ic(x[1])}</button>`).join("")}</div>`; };
const listIn = a => {
  const all = sortBy(fit(lbase(a)), F.so), n = all.length, c = Math.max(1, Math.ceil(n / PER)); if (F.pg > c) F.pg = c; const pg = F.pg, from = (pg - 1) * PER, l = all.slice(from, from + PER);
  return `<div class="xrtl"><button class="xrfo" data-a="xrfil">${ic("filt")} ${_("فلترة", "Filter")}${nF() ? ` <b>${num(nF())}</b>` : ""}</button><p class="xrct" aria-live="polite">${n ? nP(n) : _("مافيش نتايج", "No results")}</p>${dens()}<label class="xrso">${ic("sort")}<span class="sr">${_("الترتيب", "Sort")}</span><select data-c="xrso" aria-label="${_("الترتيب", "Sort")}">${SORTS.map(y => `<option value="${y[0]}"${F.so === y[0] ? " selected" : ""}>${_(y[1], y[2])}</option>`).join("")}</select>${ico("down", "xrdn")}</label></div>${chipsOn()}${n ? grid(l, S.ui.xrg || "") + pages(n, pg, PER) : `<div class="xremp">${ic("hanger", "xrei")}<p>${_("مافيش قطع بالاختيارات دي.", "Nothing matches these choices.")}</p>${nF() ? `<button class="gho" data-a="xrclr0">${_("امسح الاختيارات", "Clear the choices")}</button>` : ""}</div>`}`;
};
const filtSheet = () => `<div class="in xrfsh">${filtH(S.arg) || `<p class="mutp">${_("مافيش فلاتر هنا.", "No filters here.")}</p>`}</div><div class="xrffo"><button class="gho" data-a="xrclr1"${nF() ? "" : " disabled"}>${_("امسح", "Clear")}</button><button class="cta xrcta" data-a="close">${_(`اعرض النتايج (${num(fit(lbase(S.arg)).length)})`, `Show results (${num(fit(lbase(S.arg)).length)})`)}</button></div>`;

/* ---- a piece's page ---- */
const ui = p => S.ui.xrP === p.id ? S.ui.xr0 : (S.ui.xrP = p.id, S.ui.xr0 = { i: null, q: mnOf(p) });
const galL = p => p.im.filter(Boolean).slice(0, 12);
const galAt = p => { const u = ui(p), L = galL(p); if (u.i != null && L[u.i]) return u.i; const x = window.imOf(p, sel(p)), k = x ? L.findIndex(y => y.p === x.p) : -1; return k < 0 ? 0 : k; };
const vImg = p => { const ci = colI(p), s = sel(p); if (ci < 0 || !s[ci]) return null; const v = p.vs.find(x => x.vals[ci] === s[ci] && x.im); return v && !galL(p).some(y => y.p === v.im) ? { p: v.im, w: 1, h: 1, a: pnt(p) } : null; };
const gal = p => { const L = galL(p), vi = vImg(p), k = galAt(p), x = vi || L[k]; return `<div class="xrga${L.length > 1 ? "" : " one"}">${x ? `<figure class="xrgm"><button data-a="zoom:${p.id}:${Math.max(0, p.im.findIndex(y => y && y.p === x.p))}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(x, pnt(p), "", "(min-width:1000px) 46vw, 100vw")}</button>${flag(p, varOf(p, sel(p)))}${L.length > 1 ? `<button class="ic xrgn p" data-a="xrgn:-1" aria-label="${_("الصورة اللي قبلها", "Previous picture")}">${ico("back", "fl")}</button><button class="ic xrgn n" data-a="xrgn:1" aria-label="${_("الصورة اللي بعدها", "Next picture")}">${ico("next", "fl")}</button>` : ""}</figure>` : `<figure class="xrgm">${noPic(p, 1)}${flag(p, null)}</figure>`}${L.length > 1 ? `<div class="xrthm" data-k="xrthm">${L.map((y, j) => `<button data-a="xrgi:${j}" aria-pressed="${!vi && j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(y, "", "", "100px")}</button>`).join("")}</div>` : ""}</div>`; };
/* «كارت الأرشيف»: what the owner wrote about the piece, typed on a manila index card, with the condition stamped on it */
const cardRows = p => { const x = X(p), L = [], y = yrOf(p), ms = measOf(p); if (numsOn()) L.push([_("الرقم", "Number"), `<bdi dir="ltr">${esc(noOf(p))}</bdi>`]); if (y) L.push([_("السنة", "Year"), `<bdi dir="ltr">${y}</bdi> <small>(${decN(decOf(p))})</small>`]); if (condOf(p)) L.push([_("الحالة", "Condition"), condN(condOf(p))]); if (has2(x.flaw)) L.push([_("عيوب أو ملاحظات", "Flaws or notes"), esc(tx2(x.flaw))]); if (has2(x.mat)) L.push([_("الخامة", "Fabric"), esc(tx2(x.mat))]); if (ms.length) L.push([_("المقاسات", "Measurements"), `<span class="xrms">${ms.map(m0 => `<span>${_(m0[0][1], m0[0][2])} <b dir="ltr">${num(m0[1])}</b> ${_("سم", "cm")}</span>`).join("")}</span>`]); if (has2(x.orig)) L.push([_("جاية منين", "Where from"), esc(tx2(x.orig))]); return L; };
const idCard = p => { const L = cardRows(p); if (L.length < 2) return ""; const c = condOf(p); return `<section class="xridc" aria-label="${_("كارت الأرشيف", "Archive card")}"><p class="xridh">${ic("card")}<b>${_("كارت الأرشيف", "Archive card")}</b></p><dl>${L.map(r => `<div><dt>${r[0]}</dt><dd>${r[1]}</dd></div>`).join("")}</dl>${c ? `<i class="xrbig" aria-hidden="true">${condN(c, 1)}</i>` : ""}</section>`; };
const facts = p => { const L = cardRows(p).filter(r => r[0] !== _("المقاسات", "Measurements")), k = CATS[p.c]; if (k) L.unshift([_("القسم", "Section"), E(k.n)]); return L; };
const measT = p => { const ms = measOf(p); return ms.length ? `<table class="tbl xrmt0"><caption>${_("المقاسات بالسنتي، والقطعة مفرودة", "Measurements in cm, laid flat")}</caption><tbody>${ms.map(m0 => `<tr><th>${_(m0[0][1], m0[0][2])}</th><td dir="ltr">${num(m0[1])}</td></tr>`).join("")}</tbody></table>` : ""; };
const relL = p => { const own = p.rel.map(P).filter(x => x && x.av && x !== p); if (own.length) return own.slice(0, 12); const z = new Set(window.inCat(p.top || p.c)); return t.P.filter(x => x !== p && x.av && z.has(x)).sort((a, b) => b.sd - a.sd).slice(0, 12); };
const totH = p => { const u = ui(p), v = varOf(p, sel(p)), base = v ? v.pr : p.pr, had = C().filter(l => l.id === p.id).reduce((s, l) => s + l.q, 0); return `<p class="xrpt0"><span>${num(u.q)} × ${m(base)}</span><b>${m(base * u.q)}</b></p>${had ? `<p class="xrhad">${_(`في سلتك ${num(had)} منها`, `${num(had)} already in your bag`)}</p>` : ""}`; };
const qtyBox = p => { const u = ui(p); return `<div class="xrqx"><label for="xrpq">${_("الكمية", "Quantity")}</label><div class="xrqxr"><span class="xrqs"><button class="ic" data-a="xrq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><input id="xrpq" type="text" inputmode="numeric" dir="ltr" maxlength="3" autocomplete="off" value="${u.q}" data-i="xrpq" data-c="xrpqc" aria-label="${_("الكمية", "Quantity")}"><button class="ic" data-a="xrq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><div id="xrpt" aria-live="polite">${totH(p)}</div></div></div>`; };
const setCard = (x, me) => { const sum = sumOf(x.l), pr0 = +x.o.r.price, save = sum - pr0, others = x.l.filter(p => p !== me); return `<article class="xrsc"><div class="xrscp n${Math.min(x.l.length, 3)}">${x.l.slice(0, 3).map(p => `<a ${lnk(p)} aria-label="${esc(pnt(p))}">${p.im[0] ? im(p.im[0], "", "", "160px") : noPic(p)}</a>`).join("")}</div><div class="xrsci"><h3>${esc(_(x.o.n))}</h3><p class="xrscn">${(me ? others : x.l).map(p => `<a ${lnk(p)}>${pn(p)}</a>`).join('<i aria-hidden="true">+</i>')}</p><p class="xrscz"><b>${m(pr0)}</b>${save > 0 ? ` <s>${m(sum)}</s> <em class="xrsv">${_(`وفّر ${m(save)}`, `Save ${m(save)}`)}</em>` : ""}</p>${cd(x.o.u)}<button class="gho xrscb" data-a="xrsetadd:${x.o.i}">${ico("bag")} ${_("ضيف الطقم", "Add the set")}</button></div></article>`; };
const setsP = p => { const pk = packsWith(p); return pk.length ? `<section class="xrw xrsec xrsetsp">${head(_("كمّلها بطقم", "Complete the set"), "", _("القطعة دي جزء من طقم بسعر واحد", "This piece comes in a set at one price"))}<div class="xrscs">${pk.map(x => setCard(x, p)).join("")}</div></section>` : ""; };
const tabs = p => { const k = S.ui.xrtab || "d", f = facts(p), d = descr(p), sp = specs(p), x = X(p), care = has2(x.care), mt0 = measT(p), hasS = f.length || sp || care || mt0; const T0 = [["d", _("الوصف", "Description")], ...(hasS ? [["s", _("المقاسات والحالة", "Size & condition")]] : []), ["r", _("التقييمات", "Reviews") + (p.rv ? ` (${num(p.rv)})` : "")]], cur0 = T0.some(y => y[0] === k) ? k : "d";
  const panel = (id, body) => `<div class="xrtpn" role="tabpanel" id="xrtp-${id}" aria-labelledby="xrtb-${id}"${cur0 === id ? "" : " hidden"}>${body}</div>`;
  return `<section class="xrw xrtabs"><div class="xrtbh" role="tablist">${T0.map(y => `<button role="tab" id="xrtb-${y[0]}" data-a="xrtab:${y[0]}" aria-selected="${y[0] === cur0}" aria-controls="xrtp-${y[0]}">${y[1]}</button>`).join("")}</div>${panel("d", d || (p.full ? `<p class="mutp">${_("مافيش وصف لسه.", "No description yet.")}</p>` : `<div class="xrsk0" aria-hidden="true"><i></i><i></i><i></i></div>`))}${hasS ? panel("s", `${mt0}${f.length ? `<table class="tbl xrfx0"><tbody>${f.map(y => `<tr><th>${y[0]}</th><td>${y[1]}</td></tr>`).join("")}</tbody></table>` : ""}${care ? `<p class="xrcr0">${ic("wash")}<span><b>${_("العناية بيها", "Care")}</b>${esc(tx2(x.care))}</span></p>` : ""}${sp}`) : ""}${panel("r", revBox(p) || `<p class="mutp">${_("لسه مفيش تقييمات للقطعة دي.", "No reviews for this piece yet.")}</p>`)}</section>`; };
const bbT = p => { const v = varOf(p, sel(p)); return `${m((v ? v.pr : p.pr) * ui(p).q)}<small>${num(ui(p).q)} × ${pn(p)}</small>`; };
const buyBar = p => p.av && !CATL ? `<div class="xrbb" id="xrbb"><p id="xrbbt">${bbT(p)}</p><button class="cta xrcta" data-a="xrbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : "";
/* the stock line: «آخر قطعة» when exactly one is left (the owner's stock), else the engine's own line */
const stockP = (p, v) => !p.av ? `<p class="xrav0 no">${_("اتباعت", "Sold")}</p>` : lastOne(p, v) ? `<p class="xrav0 last">${ic("tag0")}<span><b>${_("آخر قطعة", "The last one")}</b>${_("لو حد طلبها قبلك بتخلص.", "Once someone orders it, it's gone.")}</span></p>` : stockLine(p, v) || "";
const pdp = p => {
  const s = sel(p), v = varOf(p, s), k = CATS[p.c], up = k && k.p && CATS[k.p], d0 = _(p.d) ? String(_(p.d)).split("\n")[0] : "", pc = off(p, v), y = yrOf(p), many = cap(p, v) > 1 || mnOf(p) > 1;
  return `<div class="xrw">${crumb([...(up ? [ll(up.id, "", E(up.n))] : []), ...(k ? [ll(k.id, "", E(k.n))] : []), `<b>${pn(p)}</b>`])}</div><div class="xrw xrpd"><div class="xrpv">${gal(p)}</div><div class="xrpb">${k ? ll(k.id, "xrkl", E(k.n)) : ""}<h1 class="xrpn">${pn(p)}</h1>${numsOn() || y || condOf(p) ? `<p class="xrpm0">${numsOn() ? noL(p) : ""}${y ? `<span class="xryr"><bdi dir="ltr">${y}</bdi></span>` : ""}${condOf(p) ? `<span class="xrcd0">${condN(condOf(p))}</span>` : ""}</p>` : ""}${p.rv ? `<button class="xrrw lk" data-a="xrtab:r:1">${stars(p.rt)}<small>${_(`${num(p.rv)} تقييم`, `${num(p.rv)} reviews`)}</small></button>` : ""}<div class="xrprl">${pr(p, s)}${pc ? `<b class="xrof">-${num(pc)}%</b>` : ""}</div>${cd(p.u)}${stockP(p, v)}${d0 ? `<p class="xrsd0">${esc(d0.slice(0, 240))}</p>` : ""}${optsUI(p)}${idCard(p)}${p.av && !CATL ? `${many ? qtyBox(p) : ""}<div class="xrbuy"><button class="cta xrcta" data-a="xrbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button>${heart(p, "ic xrsq")}</div><button class="gho w xrnow" data-a="xrnow:${p.id}">${_("اطلب دلوقتي", "Order now")}</button>` : ""}${waBuy(p)}${promise()}<div class="xrshr"><span>${_("شارك", "Share")}:</span>${share(p)}<button class="lk" data-a="ask:${p.id}">${ico("chat")} ${_("اسأل عن القطعة", "Ask about it")}</button></div></div></div>${setsP(p)}${tabs(p)}${(() => { const r = relL(p); return r.length ? `<section class="xrw xrsec">${head(_("من نفس الدرج", "From the same drawer"))}${rail("rrel", r)}</section>` : ""; })()}${buyBar(p)}`;
};
const pdpFix = p => { const e = $("xrpt"); if (e) e.innerHTML = totH(p); const b = $("xrbbt"); if (b) b.innerHTML = bbT(p); };
const setQ = (p, n, typed) => { const u = ui(p), v = varOf(p, sel(p)), c = cap(p, v); n = Math.floor(+digits(n) || 0); if (n > c) { n = c; toast(_(`أقصى كمية ${num(c)}`, `Most you can order: ${num(c)}`)); } u.q = Math.max(mnOf(p), n); if (!typed) { const i = $("xrpq"); if (i) i.value = u.q; } if (sheetOpen()) RS(); else pdpFix(p); };

/* ---- the bag: what completes a set, the totals from the server ---- */
const govSel = () => { const G = window.GEO_ ? window.GEO_() : null; return `<label class="fl xrgv">${_("الشحن لـ", "Deliver to")}<select data-c="xrgov" aria-label="${_("المحافظة", "Governorate")}"><option value="">${_("اختار المحافظة", "Choose the governorate")}</option>${(G || []).map(x => { const z = (SH.ship.zones || []).find(y => y.g === x.id); return `<option value="${x.id}"${+S.co.gov === x.id ? " selected" : ""}${z && z.off ? " disabled" : ""}>${E(x.n)}${z && z.off ? _(" (مابنوصّلش)", " (no delivery)") : ""}</option>`; }).join("")}</select></label>`; };
const cpnBox = () => { const b = bill(); return `<div class="xrcp"><label for="cp">${_("معاك كود خصم؟", "Have a coupon?")}</label><div class="xrcpf"><input id="cp" value="${esc(S.cpn || "")}" placeholder="${_("الكود", "The code")}" autocomplete="off"${b.cpn ? " readonly" : ""}><button class="gho" data-a="cpn">${b.cpn ? _("شيل الكود", "Remove") : _("طبّق", "Apply")}</button></div>${S.qErr && S.cpn && !b.cpn ? `<p class="err">${esc(said(S.qErr))}</p>` : ""}</div>`; };
const packHint = L => { const ids = new Set(L.map(l => String(l.id))); return packs().map(x => { const inn = x.l.filter(p => ids.has(p.id)), miss = x.l.filter(p => !ids.has(p.id)); if (!inn.length) return ""; if (!miss.length) return `<p class="xrph ok">${ic("set")}<span>${_(`«${esc(_(x.o.n))}» كامل في سلتك: بيتحسب بسعر الطقم.`, `“${esc(_(x.o.n))}” is complete: it's charged at the set's price.`)}</span></p>`; return `<div class="xrph">${ic("set")}<span>${_(`ضيف ${miss.map(p => "«" + pnt(p) + "»").join(" و")} وخد «${esc(_(x.o.n))}» كله بـ ${m(x.o.r.price)}.`, `Add ${miss.map(p => "“" + pnt(p) + "”").join(" and ")} and get “${esc(_(x.o.n))}” for ${m(x.o.r.price)}.`)}</span><span class="xrphb">${miss.map(p => `<button class="gho sm" data-a="xradd:${p.id}">${ico("plus")} ${pn(p)}</button>`).join("")}</span></div>`; }).join(""); };
const cartP = () => {
  const L = C(); if (!L.length) return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]))}<div class="xrw xremp big">${ic("hanger", "xrei")}<p>${_("السلة فاضية لسه.", "Your bag is empty.")}</p><a class="cta xrcta" href="${url("list", "all")}" data-a="go:list:all">${_("اتفرّج على الأرشيف", "Browse the archive")}</a></div>${seenSec()}`;
  return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]), nP(cn()))}<div class="xrw xrcart"><div class="xrcl0">${packHint(L)}<ul class="xrln">${L.map(l => { const p = P(l.id); return `<li class="xrlr${l.err ? " bad" : ""}"><a class="xrli" ${lnk(p)}>${im(l.im || p.im[0], "", "", "110px")}</a><div class="xrlt"><a class="xrlnm" ${lnk(p)}>${pn(p)}</a>${numsOn() ? `<small class="xrlno">${noL(p)}</small>` : ""}${(l.o || []).length ? `<small>${(l.o || []).map(x => esc(_(x))).join(_("، ", ", "))}</small>` : ""}<span class="xrlp">${l.old > l.pr ? `<s>${m(l.old)}</s> ` : ""}${m(l.pr)}</span>${l.err ? `<small class="err">${errT(l.err)}</small>` : ""}</div><div class="xrlq">${l.q === 1 && cap(p, p.vs.find(x => x.id === l.v)) <= 1 ? `<span class="xrl1">${_("قطعة واحدة", "One of a kind")}</span>` : `<span class="stp xrlqs"><button data-a="q:${l.i}:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${num(l.q)}</b><button data-a="q:${l.i}:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span>`}<b>${m(l.pr * l.q)}</b></div><button class="ic xrlx" data-a="xrrm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("trash")}</button></li>`; }).join("")}</ul><div class="xrcb"><a class="gho xrcon" href="${url("list", "all")}" data-a="go:list:all">${ico("back", "fl")} ${_("كمّل تسوّق", "Continue shopping")}</a></div>${upBox(3)}</div><aside class="xrtot"><h2>${_("ملخّص الطلب", "Order summary")}</h2>${freeBar()}${govSel()}${cpnBox()}${totals()}<button class="cta xrcta w" data-a="bagco">${_("كمّل الطلب", "Checkout")}</button>${waCart()}</aside></div>`;
};

/* ---- the footer, and on a phone a bar of the main ways ---- */
const dock = () => { const v = S.view, I0 = (a, ic0, h, x) => `<a ${a}${x ? ` ${x}` : ""}>${ic(ic0)}<span>${h}</span></a>`; return `<nav class="xrdk" aria-label="${_("التنقل", "Navigation")}">${I0(`href="${url("home")}" data-a="go:home"`, "home", _("الرئيسية", "Home"), v === "home" ? 'aria-current="page"' : "")}${I0(t.cats.length > 1 ? `href="${url("cats")}" data-a="go:cats"` : `href="${url("list", "all")}" data-a="go:list:all"`, "cats", _("الأقسام", "Shop"), v === "cats" || v === "list" ? 'aria-current="page"' : "")}<button data-a="search">${ico("search")}<span>${_("بحث", "Search")}</span></button><a href="${url("fav")}" data-a="go:fav"${v === "fav" ? ' aria-current="page"' : ""}>${ico("heart")}<span>${_("المفضلة", "Wish list")}</span><i class="xrfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${CATL ? "" : `<button class="bagb" data-a="cart"${v === "cart" ? ' aria-current="page"' : ""}>${ico("bag")}<span>${_("السلة", "Bag")}</span><i class="n" data-n hidden>0</i></button>`}</nav>`; };
const ft0 = v => {
  const f = LK().footer || {}, pp = f.parts || {}, c = SH.contact || {}, lg = SH.legal || {}, pages0 = (SH.pages || []).filter(x => x.f), links = (f.links || []).filter(x => x.on !== false);
  const news = SH.news ? `<div class="xrnw"><div class="xrw"><div><b>${_("القطع الجديدة أول ما تتصور", "New pieces as soon as they're shot")}</b><small>${_("على الواتساب، قبل ما تخلص", "On WhatsApp, before they're gone")}</small></div>${newsForm()}</div></div>` : "";
  const col = (ti, body) => body ? `<div class="xrfc0"><h4>${ti}</h4><ul>${body}</ul></div>` : "";
  const li = h => `<li>${h}</li>`;
  const shop = (links.length ? links.map(x => li(mLink(x.t === "cat" && CATS[x.id] ? { cat: CATS[x.id] } : x))) : t.cats.slice(0, 6).map(k => li(ll(k.id, "", E(k.n))))).join("") + (sale().length ? li(ll("sale", "", _("العروض", "Offers"))) : "");
  const mine = [li(`<a href="${url("fav")}" data-a="go:fav">${_("المفضلة", "Wish list")}</a>`), CATL ? "" : li(`<a href="${url("cart")}" data-a="cart">${_("السلة", "Bag")}</a>`), (S.cmp || []).length ? li(`<a href="${url("compare")}" data-a="go:compare">${_("المقارنة", "Compare")}</a>`) : "", CATL ? "" : li(`<a href="${url("track")}" data-a="go:track">${_("طلبي فين؟", "Track my order")}</a>`), SH.acct ? li(`<a href="${url("account")}" data-a="go:account">${_("حسابي", "My account")}</a>`) : "", window.RW ? window.RW.foot() : ""].join("");
  const info = pages0.map(x => li(`<a href="${url("page", x.s)}" data-a="go:page:${x.s}">${E(x.t)}</a>`)).join("");
  const ct = [c.address ? li(`<span class="xrbi">${ico("pin")}</span><span>${esc(c.address)}</span>`) : "", c.phone ? li(`<span class="xrbi">${ico("phone")}</span><a href="tel:${esc(c.phone)}" dir="ltr">${esc(c.phone)}</a>`) : "", c.wa ? li(`<span class="xrbi">${ico("wa")}</span><a href="${wa()}" target="_blank" rel="noopener">${_("واتساب", "WhatsApp")}</a>`) : "", c.email ? li(`<span class="xrbi">${ic("mail")}</span><a href="mailto:${esc(c.email)}" dir="ltr">${esc(c.email).replace("@", "<wbr>@")}</a>`) : "", c.hours ? li(`<span class="xrbi">${ico("clock")}</span><span>${esc(c.hours)}</span>`) : ""].join("");
  const so = soc();
  const about = pp.about !== false && _(f.about || ["", ""]) ? `<div class="xrfc0 xrfa">${brand("xrwm")}<p>${E(f.about)}</p>${pp.social !== false ? so : ""}</div>` : pp.social !== false && so ? `<div class="xrfc0 xrfa">${brand("xrwm")}${so}</div>` : "";
  return `<footer class="xrft">${news}<div class="xrw xrfg0">${about}${pp.links !== false ? col(_("الأقسام", "Sections"), shop) : ""}${col(_("طلباتك", "Your orders"), mine)}${col(_("معلومات", "Information"), info)}${pp.contact !== false && ct ? `<div class="xrfc0 xrfct"><h4>${_("كلّمنا", "Contact us")}</h4><ul>${ct}</ul></div>` : ""}</div><div class="xrfb"><div class="xrw"><p class="leg">${lg.seller ? `${_("البايع", "Seller")}: ${esc(lg.seller)}${lg.address ? "، " + esc(lg.address) : ""}${lg.phone ? "، " + esc(lg.phone) : ""}${lg.reg ? `، ${_("سجل تجاري", "Commercial register")} ${esc(lg.reg)}` : ""}${lg.tax ? `، ${_("بطاقة ضريبية", "Tax card")} ${esc(lg.tax)}` : ""}<br>` : ""}<span>© ${esc(_(SH.name))}، ${_("متجر على", "a store on")} <a href="https://sellystore.online" target="_blank" rel="noopener">SellyStore</a></span></p>${pp.pay !== false && !CATL && (!SH.pay || SH.pay.cod) ? `<p class="payk">${ico("cash")} ${_("الدفع كاش عند الاستلام", "Cash on delivery")}</p>` : ""}</div></div>${v === "p" || v === "co" ? "" : dock()}</footer>`;
};

/* ---- windows: the quick chooser, and a set's pieces ---- */
const qv = p => { const s = sel(p), v = varOf(p, s); return `<div class="in xrqw"><a class="xrqvi" ${lnk(p)}>${(vImg(p) || p.im[0]) ? im(vImg(p) || window.imOf(p, s) || p.im[0], pnt(p), "", "320px") : noPic(p)}</a><div class="xrqvb">${numsOn() || yrOf(p) ? `<p class="xrpm0">${numsOn() ? noL(p) : ""}${yrOf(p) ? `<span class="xryr"><bdi dir="ltr">${yrOf(p)}</bdi></span>` : ""}</p>` : ""}<div class="xrprl">${pr(p, s)}</div>${stockP(p, v)}${optsUI(p)}${p.av ? `${cap(p, v) > 1 ? qtyBox(p) : ""}<div class="xrbuy"><button class="cta xrcta" data-a="xrbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : ""}<a class="lk" ${lnk(p)}>${_("كل التفاصيل", "Full details")} ${ico("next", "fl")}</a></div></div>`; };
const setSheet = () => { const st = S.ui.xrsk || {}, x = packs().find(y => String(y.o.i) === String(st.id)); if (!x) return `<p class="mutp">${_("الطقم ده مش متاح دلوقتي.", "This set isn't available now.")}</p>`; const ch = st.v || (st.v = {}); let sum = 0; const rows = x.l.map(p => { const vs = p.vs.filter(v => v.can); if (!ch[p.id] || !vs.some(v => v.id === ch[p.id])) ch[p.id] = (vs[0] || {}).id; const v = vs.find(y => y.id === ch[p.id]); sum += v ? v.pr : p.lo; return `<li class="xrls"><span class="xrlsi">${p.im[0] ? im(p.im[0], "", "", "72px") : noPic(p)}</span><span class="xrlst"><b>${pn(p)}</b>${p.o.length && vs.length > 1 ? `<select data-c="xrslv:${p.id}" aria-label="${esc(pnt(p))}">${vs.map(y => `<option value="${y.id}"${y.id === ch[p.id] ? " selected" : ""}>${esc(vLabel(p, y))}</option>`).join("")}</select>` : p.o.length ? `<small>${esc(v ? vLabel(p, v) : "")}</small>` : ""}</span><span class="xrlsp">${m(v ? v.pr : p.lo)}</span></li>`; }).join(""); const pr0 = +x.o.r.price; return `<div class="in xrsks"><ul>${rows}</ul><p class="xrlsz"><span>${_("الطقم كله", "The whole set")}</span><b>${m(Math.min(pr0, sum))}</b>${sum > pr0 ? `<s>${m(sum)}</s>` : ""}</p><p class="mutp">${_("سعر الطقم بيتحسب في السلة لما القطع كلها تبقى فيها.", "The set's price applies in the bag once every piece is in it.")}</p><button class="cta xrcta w" data-a="xrsetgo">${ico("bag")} ${_("ضيف الطقم للسلة", "Add the set")}</button></div>`; };
const bump = () => QA("#st .bagb .n").forEach(e => { e.classList.remove("xrbump"); void e.offsetWidth; e.classList.add("xrbump"); });
const added = (p, n) => { bump(); toast(_(`اتضافت «${esc(pnt(p))}» للسلة${n > 1 ? ` (${num(n)})` : ""}`, `“${esc(pnt(p))}” is in your bag${n > 1 ? ` (${num(n)})` : ""}`), _("شوف السلة", "View bag"), "cart"); };
const addOne = (p, el) => {
  if (!p) return; if (!p.av) return A.go("p", p.id); if (needsPick(p)) return t.act.xrqv(p.id);
  const c = el && el.closest && el.closest("[data-p]"), n = mnOf(p); if (buy(p, { q: n, from: c && c.querySelector("img"), quiet: 1 })) { added(p, n); if (S.view === "cart") R(true); }
};
const welcome = () => { const code = String(O("wcode", "") || "").trim().toUpperCase(); if (!code || BOOT.demo || ls.get("xr-wel", 0) || $("xrwel") || S.view === "co") return; clearTimeout(welcome.t); welcome.t = setTimeout(() => { if ($("xrwel") || ls.get("xr-wel", 0) || S.view === "co" || !$("st")) return; const e = document.createElement("aside"); e.id = "xrwel"; e.className = "xrwel" + (botLeft() ? " r" : ""); e.setAttribute("role", "status"); e.setAttribute("aria-label", _("رسالة ترحيب", "Welcome")); e.innerHTML = `<button class="ic xrwx" data-a="xrwx" aria-label="${_("إغلاق", "Close")}">${ico("x")}</button><b>${_(`أهلاً بيك في ${esc(_(SH.name))}`, `Welcome to ${esc(_(SH.name))}`)}</b><p>${esc(_(O("wtext", ["خصم على أول قطعة من الأرشيف. اكتب الكود ده في السلة.", "A discount on your first piece from the archive. Type this code in your bag."])))}</p><div class="xrwc"><code dir="ltr">${esc(code)}</code><button class="cta xrcta" data-a="xrwuse">${_("حطّه في سلتي", "Use it")}</button></div>`; $("st").appendChild(e); if (innerWidth < 700) { e.classList.add("top"); const sc = $("sc"), pos = () => { if (!e.isConnected) { if (sc) sc.removeEventListener("scroll", pos); return; } const h = Q("#st .xrhd"); e.style.top = Math.max(8, (h ? h.getBoundingClientRect().bottom : 0) + 8) + "px"; }; pos(); if (sc) sc.addEventListener("scroll", pos, { passive: true }); } }, 2600); };
const botLeft = () => { try { const c = window.SellybotChat, b = c && c.host && c.host.shadowRoot.querySelector(".launcher").getBoundingClientRect(); return !!(b && b.width && b.left < innerWidth / 2); } catch (e) { return false; } };
const SX = {}; let SV = "";
addEventListener("scroll", e => { const k = e.target && e.target.dataset && e.target.dataset.k; if (k) SX[k] = e.target.scrollLeft; }, true);
const rowsX = () => { const v = S.view + S.arg; if (v !== SV) { SV = v; for (const k in SX) delete SX[k]; } QA("#st [data-k]").forEach(e => { const k = e.dataset.k, c = Q("[aria-current=true],[aria-current=page],[aria-pressed=true]", e); if (SX[k] != null) e.scrollLeft = SX[k]; else if (c && e.scrollWidth > e.clientWidth + 2) { const r = c.getBoundingClientRect(), q = e.getBoundingClientRect(); e.scrollLeft += r.left + r.width / 2 - q.left - q.width / 2; } }); };
const favMark = () => { const n = favN(); QA("#st [data-fn]").forEach(e => { e.textContent = num(n); e.hidden = !n; }); };
const reL = () => { if (S.view !== "list") return; const y = $("sc").scrollTop; R(true); $("sc").scrollTop = y; if (sheetOpen()) RS(); };
const toTop = () => { const e = Q("#st .xrlist"), s = $("sc"); if (e && s && e.getBoundingClientRect().top < 0) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 80, behavior: still() ? "instant" : "smooth" }); };
const railFit = () => QA("#st .xrrt").forEach(r => { const f = () => { const w = r.scrollWidth - r.clientWidth, x = Math.abs(r.scrollLeft), p = r.parentNode.classList; p.toggle("fit", w <= 2); p.toggle("at0", x <= 2); p.toggle("at1", x >= w - 2); }; f(); if (!r._xr) { r._xr = 1; r.addEventListener("scroll", f, { passive: true }); } });
/* a menu that doesn't fit beside the name and the icons isn't cut: the menu button takes its place */
const navFit = () => { const h = Q("#st .xrhd"), n = Q("#st .xrnav"); if (!h || !n) return; h.classList.remove("tight"); if (getComputedStyle(n).display !== "none" && n.scrollWidth > n.clientWidth + 2) h.classList.add("tight"); };
/* the one moment of motion nobody asked for: the prints drop onto the board once a visit (never with motion off);
   a home drawn again while they fall carries on where it was */
let DROP = 0;
const drop = () => { const b = Q("#st .xrhero .xrboard"); if (!b) return; if (still()) { b.classList.add("done"); return; } const s = DROP ? (Date.now() - DROP) / 1000 : 0; if (!DROP) DROP = Date.now(); if (s > 1.6) { b.classList.add("done"); return; } if (s > 0) b.style.setProperty("--d0", (-s).toFixed(2) + "s"); requestAnimationFrame(() => b.classList.add("go")); };
const ann = () => {
  const a = Q("#st .annb:not(.vac):not(.seab):not(.xran)"); if (!a) return; const L = (a.textContent || "").split(/\s*[|•]\s*/).map(s => s.trim()).filter(Boolean); a.classList.add("xran"); if (L.length < 2) return;
  a.innerHTML = `<span class="xrat" aria-hidden="true">${L.map((s, i) => `<span${i ? "" : ' class="on"'}>${esc(s)}</span>`).join("")}</span><span class="sr">${esc(L.join("، "))}</span>`;
  if (!ann.t) ann.t = setInterval(() => { if (still() || document.visibilityState !== "visible") return; const l = QA("#st .xran .xrat > span"); if (l.length < 2) return; const i = l.findIndex(e => e.classList.contains("on")); l.forEach(e => e.classList.remove("on")); l[(i + 1) % l.length].classList.add("on"); }, 4200);
};
const goList = f => { closeS(true); clrF(); f(); F.at = "lall"; if (S.view === "list" && S.arg === "all") { F.pg = 1; R(true); toTop(); } else A.go("list", "all"); };
const swapCard = (c, p) => { const n = document.createElement("div"); n.innerHTML = card(p); c.replaceWith(n.firstElementChild); };

Object.assign(t, {
  init() {
    window.grid = grid; window.card = card; S.ui.xrg = ls.get("arsheef-g", "") || "";
    if (!window.__arsheefK) { window.__arsheefK = 1; addEventListener("resize", () => { if (S.view === "home") rowsX(); railFit(); }); }
  },
  hd: () => `<header class="xrhd"><div class="xrw xrh0">${hb.menu()}${brand("xrwm")}${navL()}<div class="xrut">${hb.search()}<a class="ic xrfh" href="${url("fav")}" data-a="go:fav" aria-label="${_("المفضلة", "Wish list")}">${ico("heart")}<i class="xrfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${hb.lang()}${hb.theme()}${hb.bag()}</div></div></header>`,
  home: () => (SEEN.clear(), `${hero()}${mqSec()}${foldSec()}${newSec()}${timeSec()}${quoteSec()}${wallSec()}${mosSec()}${priceSec()}${bestSec()}${saleSec()}${revSec()}<div class="xrw xrsx">${secs(["cats", "best", "new", "sale", "slider", "marquee"])}</div>${t.P.length && !newL().length ? allBand() : ""}${seenSec()}`),
  list: a => {
    const k = CATS[a]; if (F.at !== "l" + a) { F.at = "l" + a; clrF(); F.so = a === "sale" ? "" : F.so; }
    const ti = k ? E(k.n) : a === "sale" ? _("العروض", "Offers") : _("كل القطع", "Everything"), up = k && k.p && CATS[k.p];
    const fh = filtH(a);
    return `${band(ti, crumb([...(up ? [ll(up.id, "", E(up.n))] : []), `<b>${ti}</b>`]), k && _(k.d || ["", ""]) ? E(k.d) : "")}${a === "sale" ? `<div class="xrw">${campaign()}</div>` : ""}<div class="xrw xrlist${fh ? "" : " nof"}">${fh ? `<aside class="xrfs" aria-label="${_("الفلاتر", "Filters")}"><div class="xrfsh0"><b>${ic("filt")} ${_("فلترة", "Filter")}</b>${nF() ? `<button class="lk" data-a="xrclr0">${_("امسح", "Clear")}</button>` : ""}</div>${fh}</aside>` : ""}<div class="xrli0" id="xrli">${listIn(a)}</div></div>`;
  },
  pdp,
  cart: cartP,
  ft0,
  got: () => { if (window.sheetOpen && sheetOpen()) RS(); },
  after(v) {
    rowsX(); railFit(); favMark(); ann(); welcome(); navFit();
    if (!navFit.on) { navFit.on = 1; let tm; window.addEventListener("resize", () => { clearTimeout(tm); tm = setTimeout(navFit, 120); }); }
    if (v === "home") drop();
    if (v === "cart" && C().length && !(window.GEO_ && window.GEO_())) geo().then(() => { if (S.view === "cart") R(true); }).catch(() => { });
  },
  act: {
    xradd: (id, el) => addOne(P(id), el),
    add: (id, el) => addOne(P(id), el),
    xrqv: id => { const p = P(id); if (!p) return; viewed(p); ui(p); sheet(() => qv(P(id)), "mid", () => pn(P(id)), "xrqvo"); },
    quick: id => t.act.xrqv(id),
    qbuy: id => { const p = P(id); if (!p) return; if (buy(p, {})) { closeS(true); added(p, mnOf(p)); } },
    xrbuy: (id, el) => { const p = P(id), u = ui(p), n = u.q, inQ = el && el.closest && el.closest(".xrqvo"), img = inQ ? Q("#ovl .xrqvi img") : Q("#st .xrgm img"); if (buy(p, { q: n, from: img, quiet: 1 })) { u.q = mnOf(p); if (inQ) closeS(true); R(true); added(p, n); } },
    xrnow: id => { const p = P(id); buy(p, { now: 1, q: ui(p).q }); },
    xrq: d => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.xrP); if (!p) return; setQ(p, ui(p).q + +d); },
    /* a colour picked: the gallery follows it (the colour's own picture), on a card the card is drawn again with it */
    os: (id, gi, vi, el) => { const p = P(id); if (p && S.ui.xrP === p.id && S.ui.xr0) S.ui.xr0.i = null; A.os(id, gi, vi, el); },
    xrcol: (id, gi, vi, el) => { const p = P(id); if (!p) return; const v = p.o[+gi] && p.o[+gi].v[+vi]; if (!v) return; const s = sel(p); s[+gi] = s[+gi] === v[0] ? null : v[0]; const c = el.closest(".xrc"); if (c) { swapCard(c, p); const b = Q(`#st .xrc[data-p="${p.id}"] [data-a="xrcol:${id}:${gi}:${vi}"]`); if (b) b.focus(); } },
    xrgi: j => { const p = P(S.arg); if (!p) return; ui(p).i = +j; const ci = colI(p); if (ci >= 0) { const x = galL(p)[+j], v = x && p.vs.find(y => y.im === x.p); if (v) sel(p)[ci] = v.vals[ci]; } R(true); },
    xrgn: d => { const p = P(S.arg); if (!p) return; const n = galL(p).length; ui(p).i = (galAt(p) + +d + n) % n; R(true); },
    xrtab: (k, jmp) => { S.ui.xrtab = k; QA("#st .xrtbh button").forEach(b => b.setAttribute("aria-selected", String(b.dataset.a === "xrtab:" + k))); QA("#st .xrtpn").forEach(e => { e.hidden = e.id !== "xrtp-" + k; }); if (jmp) { const e = Q("#st .xrtabs"), s = $("sc"); if (e) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 90, behavior: still() ? "instant" : "smooth" }); } },
    xrrl: (d, el) => { const r = el.parentNode.querySelector(".xrrt"); if (!r) return; r.scrollBy({ left: +d * (document.getElementById("st").dir === "rtl" ? -1 : 1) * r.clientWidth * .85, behavior: still() ? "instant" : "smooth" }); },
    /* a price range picked: only that part of the page is drawn again, the focus stays on the button */
    xrpb: i => { S.ui.xrpb = +i || 0; const e = $("xrpin"); if (!e) return R(true); e.innerHTML = priceIn(); const b = Q(`#xrpin [data-a="xrpb:${S.ui.xrpb}"]`); if (b) b.focus(); },
    xrpball: i => { const x = bands()[+i]; if (!x) return; goList(() => { F.lo = x.lo; F.hi = x.hi; F.so = "cheap"; }); },
    xrdec: d => goList(() => { F.dc = +d || 0; }),
    xrsetadd: id => { S.ui.xrsk = { id: String(id), v: {} }; const x = packs().find(y => String(y.o.i) === String(id)); if (!x) return; if (x.l.every(p => !p.o.length || p.vs.filter(v => v.can).length === 1)) return t.act.xrsetgo(); sheet(setSheet, "mid", x.o.n, "xrsko"); },
    xrsetgo: () => { const st = S.ui.xrsk || {}, x = packs().find(y => String(y.o.i) === String(st.id)); if (!x) return; let n = 0; x.l.forEach(p => { const vid = (st.v || {})[p.id] || ((p.vs.find(v => v.can) || {}).id); if (vid ? addV(vid, 1) : buy(p, { q: 1, quiet: 1 })) n++; }); closeS(true); if (n) { bump(); toast(_(`اتضاف «${esc(_(x.o.n))}» للسلة (${nP(n)})`, `“${esc(_(x.o.n))}” is in your bag (${nP(n)})`), _("شوف السلة", "View bag"), "cart"); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); } if (S.view === "cart") R(true); },
    xrbestall: () => goList(() => { F.so = "best"; }),
    xrnewall: () => goList(() => { F.so = "new"; }),
    xrclr: () => goList(() => { }),
    xrfold: (k, el) => { const d = el && el.closest("details"); if (!d) return; d.open = !d.open; S.ui.xrfo = S.ui.xrfo || {}; S.ui.xrfo[k] = d.open; },
    xrfc: id => { const i = F.cs.indexOf(id); if (i < 0) F.cs.push(id); else F.cs.splice(i, 1); F.pg = 1; reL(); },
    xrfout: () => { F.out = F.out ? 0 : 1; F.pg = 1; reL(); },
    xrfdc: v => { F.dc = F.dc === +v ? 0 : +v; F.pg = 1; reL(); },
    xrfcd: v => { F.cd = F.cd === v ? "" : v; F.pg = 1; reL(); },
    xrfz: i => { const v = ZA[+i] || ""; F.z = F.z === v ? "" : v; F.pg = 1; reL(); },
    xrfk: i => { const v = KA[+i] || ""; F.k = F.k === v ? "" : v; F.pg = 1; reL(); },
    xrfp: () => { F.lo = F.hi = 0; F.pg = 1; reL(); },
    xrcm: () => { S.ui.xrcm = 1; reL(); },
    xrclr0: () => { clrF(); reL(); }, xrpg: n => { F.pg = Math.max(1, +n || 1); R(true); toTop(); },
    xrg: v => { S.ui.xrg = v === "3" ? "" : v; ls.set("arsheef-g", S.ui.xrg); F.pg = 1; R(true); },
    xrfil: () => sheet(filtSheet, "bottom", ["الفلاتر", "Filters"], "xrfsho"),
    xrclr1: () => { clrF(); R(true); RS(); },
    xrwx: () => { ls.set("xr-wel", 1); const e = $("xrwel"); if (e) e.remove(); },
    xrwuse: () => { const code = String(O("wcode", "") || "").trim().toUpperCase(); ls.set("xr-wel", 1); const e = $("xrwel"); if (e) e.remove(); S.cpn = code; ls.set("ss-cpn", code); S.qErr = null; requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); toast(_(`الكود ${esc(code)} هيتطبّق في السلة`, `Code ${esc(code)} will apply in your bag`), _("شوف السلة", "View bag"), "cart"); },
    fav: (id, el) => { if (S.fav[id]) delete S.fav[id]; else { S.fav[id] = 1; toast(_("اتحفظت في المفضلة", "Saved to your wish list"), _("شوف المفضلة", "View"), "go:fav"); } ls.set("ss-fav", S.fav); if (S.view === "fav") return R(true); QA(`#st [data-a="fav:${id}"]`).forEach(b => { b.setAttribute("aria-pressed", String(!!S.fav[id])); if (S.fav[id] && !still()) { b.classList.remove("xrpop"); void b.offsetWidth; b.classList.add("xrpop"); } }); favMark(); },
    xrrm: (i, el) => { const e = el && el.closest("li"); if (!e || still()) return A.rm(i); e.classList.add("gone"); setTimeout(() => A.rm(i), 220); }
  },
  chg: {
    xrso: v => { F.so = v; F.pg = 1; reL(); },
    xrpc: (v, k) => { const [lo, hi] = rng(lbase(S.arg)); let x = +v; if (k === "lo") F.lo = x <= lo ? 0 : Math.min(x, (F.hi || hi) - 10); else F.hi = x >= hi ? 0 : Math.max(x, (F.lo || lo) + 10); F.pg = 1; reL(); },
    xrgov: v => { S.co.gov = v; S.co.city = ""; ls.set("ss-co", S.co); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); R(true); },
    xrpqc: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.xrP); if (p) setQ(p, v); },
    xrslv: (v, pid) => { const st = S.ui.xrsk || {}; st.v = st.v || {}; const p = P(pid), y = p && p.vs.find(x => String(x.id) === String(v)); if (y) st.v[pid] = y.id; RS(); }
  },
  inp: {
    xrpr: (v, k, el) => { const w = el.closest(".xrrg"), [lo, hi] = rng(lbase(S.arg)), a = QA("input", w); let x = +a[0].value, y = +a[1].value; if (x > y - 10) { if (k === "lo") a[0].value = x = y - 10; else a[1].value = y = x + 10; } w.style.setProperty("--a", (x - lo) / (hi - lo) * 100 + "%"); w.style.setProperty("--b", (y - lo) / (hi - lo) * 100 + "%"); const p = w.parentNode; const L0 = Q("#xrplo", p) || $("xrplo"), H0 = Q("#xrphi", p) || $("xrphi"); if (L0) L0.textContent = mt(x); if (H0) H0.textContent = mt(y); },
    xrpq: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.xrP); if (!p) return; const n = Math.floor(+digits(v) || 0); if (n >= mnOf(p)) setQ(p, n, true); }
  }
});
})();
