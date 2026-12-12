/* دولاب: a clothes, shoes and bags shop in the classic fashion-store way. A charcoal bar with the menu and a search box; under it a
   mosaic: the owner's slides tall in the middle, inside a frame, with the first sections' pictures around it, their names between two
   thin lines. Three promises in line drawings (delivery, exchange, the people who answer). The home has a side column («الأقسام» with
   counts, a section's picture as a banner, «منتجات مميزة») beside «الأكثر مبيعًا» and «جديدنا» with a chip per section, then the offers.
   Cards are square-cornered with a round black badge; a mouse over one fades the photo and shows «نظرة سريعة», the stars, the price
   between two rules and a dark «أضف للسلة» bar with compare and wish list. The list page filters in a side column (price, sections,
   sizes, colours, tags, the compare list) with a grid or rows and pages of 12; the product page has thumbnails down its side and a
   colour that has its own picture moves the gallery to it; the bag is a page of its own: a table, a coupon box and the totals with the
   governorate's delivery. Everything comes from the owner's own data: a part with nothing to show is simply left out. */
(() => {
const t = T.dolab = {
  id: "dolab",
  f: "family=Rubik:wght@400;500;600;700;800&family=IBM+Plex+Sans+Arabic:wght@300;400;500;600;700",
  fd: ["Rubik,'IBM Plex Sans Arabic',sans-serif", "Rubik,'IBM Plex Sans Arabic',sans-serif"],
  ft: ["'IBM Plex Sans Arabic',Tahoma,sans-serif", "Rubik,'IBM Plex Sans Arabic',Arial,sans-serif"],
  tk: {
    light: { bg: "#ffffff", bg2: "#f4f4f5", fg: "#2b2b31", mut: "#66666e", line: "#e5e5e8", line2: "#cfcfd5", card: "#f4f4f5", ac: "#f5b041", hi: "#cf4338", hio: "#ffffff", hd: "#3a3a42", hd2: "#2f2f36", hdf: "#f3f3f5", dk: "#2b2b31", r: "0px", rl: "0px", rb: "0px" },
    dark: { bg: "#151518", bg2: "#1d1d22", fg: "#f1f1f3", mut: "#a9a9b2", line: "#2c2c33", line2: "#43434c", card: "#1f1f25", ac: "#f5b041", hi: "#f07a70", hio: "#18181b", hd: "#0e0e11", hd2: "#09090b", hdf: "#f1f1f3", dk: "#0e0e11", r: "0px", rl: "0px", rb: "0px" }
  },
  acMin: { light: 1.6, dark: 1.6 },
  sw: ["#f5b041", "#cf4338", "#2b2b31", "#3f7d6e"],
  usesSlides: true
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), Q = (s, r) => (r || document).querySelector(s), QA = (s, r) => [...(r || document).querySelectorAll(s)];
const has2 = v => !!(v && (Array.isArray(v) ? (v[0] || v[1]) : v));
const O = (k, d) => { const v = (LK().opts || {})["dolab." + k]; return v == null || v === "" || (Array.isArray(v) && !has2(v)) ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const ll = (id, cls, h) => `<a class="${cls || ""}" href="${url("list", id)}" data-a="go:list:${id}">${h}</a>`;
const sv = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const nP = n => S.lang === "en" ? `${num(n)} ${n === 1 ? "product" : "products"}` : n === 1 ? "منتج واحد" : n === 2 ? "منتجين" : n <= 10 ? `${num(n)} منتجات` : `${num(n)} منتج`;
const W0 = () => window.innerWidth;
/* icons the engine doesn't have: compare, eye, grid/rows, the social marks (line drawings, like the rest) */
const IC = {
  cmp: '<path d="M7 4 3.5 7.5 7 11M3.5 7.5H17M17 13l3.5 3.5L17 20M20.5 16.5H7"/>',
  eye: '<path d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12Z"/><circle cx="12" cy="12" r="3"/>',
  grid: '<rect x="4" y="4" width="6.5" height="6.5"/><rect x="13.5" y="4" width="6.5" height="6.5"/><rect x="4" y="13.5" width="6.5" height="6.5"/><rect x="13.5" y="13.5" width="6.5" height="6.5"/>',
  rows: '<rect x="4" y="4.5" width="5" height="5"/><rect x="4" y="14.5" width="5" height="5"/><path d="M12 6h8M12 8.5h5M12 16h8M12 18.5h5"/>',
  filt: '<path d="M4 6h16M7 12h10M10 18h4"/>',
  home: '<path d="M4 11 12 4l8 7v9H4z"/><path d="M10 20v-5h4v5"/>',
  cats: '<rect x="4" y="4" width="7" height="7"/><rect x="13" y="4" width="7" height="7"/><rect x="4" y="13" width="7" height="7"/><path d="M13 16.5h7M16.5 13v7"/>',
  mail: '<rect x="3.5" y="5.5" width="17" height="13"/><path d="m4 6.5 8 6 8-6"/>',
  sfb: '<path d="M14 8.5h2.5V5H14a3.5 3.5 0 0 0-3.5 3.5V11H8v3.5h2.5V20H14v-5.5h2.5L17 11h-3V9a.5.5 0 0 1 .5-.5Z"/>',
  sig: '<rect x="4" y="4" width="16" height="16" rx="4.5"/><circle cx="12" cy="12" r="3.8"/><circle cx="16.9" cy="7.1" r=".6"/>',
  stt: '<path d="M13.5 4v10.5a3 3 0 1 1-3-3"/><path d="M13.5 4c.4 2.6 2.2 4.3 4.8 4.6"/>',
  syt: '<rect x="3" y="6" width="18" height="12" rx="3.5"/><path d="m10.5 9.5 4 2.5-4 2.5z"/>'
};
const ic = (k, c) => IC[k] ? sv(IC[k], c) : ico(k, c);
/* the owner's home sections: a part this template draws itself shows only when the owner has it on (or has no list at all) */
const on = k => { const l = LK().sections || []; return !l.length || l.some(s => s.t === k && s.on !== false); };

/* ---- the line drawings of the three promises ---- */
const ART = {
  ship: '<svg class="dart" viewBox="0 0 96 64" aria-hidden="true"><path d="M6 14h50v32H6zM56 24h17l13 12v10H56"/><circle cx="22" cy="48" r="6"/><circle cx="70" cy="48" r="6"/><path d="M62 30h12l5 5H62zM14 24h16M14 31h24M14 38h10"/></svg>',
  ret: '<svg class="dart" viewBox="0 0 96 64" aria-hidden="true"><path d="M30 20 48 12l18 8v24l-18 8-18-8z"/><path d="M30 20l18 8 18-8M48 28v24"/><path d="M14 30a22 22 0 0 1 12-16M10 22l4 8 8-3M82 34a22 22 0 0 1-12 16M86 42l-4-8-8 3"/></svg>',
  care: '<svg class="dart" viewBox="0 0 96 64" aria-hidden="true"><path d="M30 34v-6a18 18 0 0 1 36 0v6"/><rect x="24" y="32" width="9" height="15" rx="3"/><rect x="63" y="32" width="9" height="15" rx="3"/><path d="M67 47v3a8 8 0 0 1-8 8h-6"/><rect x="45" y="54" width="9" height="6" rx="3"/><path d="M40 30c2 3 5 4 8 4s6-1 8-4"/></svg>',
  bag: '<svg class="dart big" viewBox="0 0 96 80" aria-hidden="true"><path d="M20 26h56l-4 46H24z"/><path d="M36 26v-6a12 12 0 0 1 24 0v6"/><path d="M36 38a12 12 0 0 0 24 0"/></svg>'
};

/* ---- cards ---- */
const favN = () => Object.keys(S.fav || {}).filter(P).length;
const isNew = p => (p.b || []).includes("new");
const pim = (p, sz, k) => { const x = k != null ? p.im[k] : p.im[0]; return x ? im(x, "", "", sz) : `<span class="dno" aria-hidden="true">${ic("bag")}<small>${esc(_(SH.name))}</small></span>`; };
const rateL = p => window.gh(p, p => `<span class="drv">${stars(p.rt)}<small>(${num(p.rv)})</small></span>`);
const heart = (p, c) => `<button class="${c || "ic dfv"}" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Wish list")}: ${esc(pnt(p))}">${ico("heart")}</button>`;
const cmpB = (p, c) => `<button class="${c || "ic"}" data-a="cmp:${p.id}" aria-pressed="${(S.cmp || []).includes(p.id)}" aria-label="${_("قارن", "Compare")}: ${esc(pnt(p))}">${ic("cmp")}</button>`;
const hov = () => O("hover", true) !== false;
const card = p => `<article class="dc${p.av ? "" : " out"}" data-p="${p.id}"><div class="dph"><a class="dim" ${lnk(p)} tabindex="-1" aria-hidden="true">${pim(p, "(min-width:1200px) 270px, (min-width:700px) 30vw, 46vw")}${p.im[1] ? `<span class="d2">${im(p.im[1], "", "", "(min-width:1200px) 270px, 30vw")}</span>` : ""}</a>${badge(p)}${heart(p)}${hov() ? `<div class="dov"><button class="dqv" data-a="dqv:${p.id}">${ic("eye")} ${_("نظرة سريعة", "Quick view")}</button>${p.rv ? stars(p.rt) : ""}<p class="dpl">${pr(p)}</p></div>` : ""}<div class="dbar">${p.av ? `<button class="dadd" data-a="dadd:${p.id}">${ico("bag")}<span>${p.o.length ? _("اختار وضيف", "Choose & add") : _("أضف للسلة", "Add to bag")}</span></button>` : `<a class="dadd" ${lnk(p)}>${_("خلص", "Sold out")}</a>`}${cmpB(p, "dcx")}</div></div><div class="dnm"><h3><a ${lnk(p)}>${pn(p)}</a></h3><p class="dpz">${pr(p)}</p>${cd(p.u)}</div></article>`;
/* the rows view of a list: the picture, the words, the price and the buttons side by side */
const rowC = p => { const d = _(p.d) || tx2(p.x.mat); return `<article class="dr${p.av ? "" : " out"}" data-p="${p.id}"><a class="dim" ${lnk(p)} tabindex="-1" aria-hidden="true">${pim(p, "220px")}</a>${badge(p)}<div class="dri"><h3><a ${lnk(p)}>${pn(p)}</a></h3>${rateL(p)}<p class="dpl">${pr(p)}</p>${d ? `<p class="mutp">${esc(String(d).split("\n")[0].slice(0, 180))}</p>` : ""}<div class="drb">${p.av ? `<button class="cta dhi" data-a="dadd:${p.id}">${ico("bag")} ${p.o.length ? _("اختار وضيف", "Choose & add") : _("أضف للسلة", "Add to bag")}</button>` : ""}${heart(p, "ic dsq")}${cmpB(p, "ic dsq")}</div></div></article>`; };
const grid = l => `<div class="dgr">${l.map(card).join("")}</div>`;
/* a row that slides sideways, with arrows on a wide screen */
const rail = (k, l) => l.length ? `<div class="drl"><button class="ic darw p" data-a="drl:-1" aria-label="${_("اللي قبله", "Previous")}">${ico("back", "fl")}</button><div class="drt" data-k="${k}">${l.map(card).join("")}</div><button class="ic darw n" data-a="drl:1" aria-label="${_("اللي بعده", "Next")}">${ico("next", "fl")}</button></div>` : "";
const head = (ti, more, x) => `<div class="dsh"><h2>${ti}</h2>${x || ""}${more ? `<a class="dmr" ${more}>${_("شوف الكل", "See all")} ${ico("next", "fl")}</a>` : ""}</div>`;
const band = (ti, crumbs) => `<div class="dband"><div class="dw"><h1>${ti}</h1></div></div><div class="dw dcr">${crumbs}</div>`;
const crumb = l => `<nav class="crk" aria-label="${_("مسار الصفحة", "Breadcrumb")}"><a href="${url("home")}" data-a="go:home">${_("الرئيسية", "Home")}</a>${l.map(x => ` <i>/</i> ${x}`).join("")}</nav>`;

/* ---- the header: one charcoal bar; the search is a box on a wide screen and a button on a phone ---- */
const navL = () => { const l = menuItems(); return `<nav class="dnav" aria-label="${_("القايمة", "Menu")}" data-k="nav">${l.some(x => x.t === "home") ? "" : `<a href="${url("home")}" data-a="go:home"${S.view === "home" ? ' aria-current="page"' : ""}>${_("الرئيسية", "Home")}</a>`}${l.map(x => mLink(x, x.cat && S.view === "list" && (S.arg === x.cat.id || (CATS[S.arg] && CATS[S.arg].p === x.cat.id)) ? 'aria-current="page"' : "")).join("")}${sale().length && !l.some(x => x.t === "offers") ? `<a href="${url("list", "sale")}" data-a="go:list:sale"${S.view === "list" && S.arg === "sale" ? ' aria-current="page"' : ""}>${_("العروض", "Offers")}</a>` : ""}</nav>`; };
const sbox = () => `<form class="dsr" data-s="search" role="search"><input type="search" enterkeyhint="search" name="q" value="${S.view === "search" ? esc(S.arg || "") : ""}" placeholder="${esc(_(O("search", ["دوّر على منتج...", "Search products..."])))}" aria-label="${_("بحث", "Search")}"><button aria-label="${_("دوّر", "Search")}">${ico("search")}</button></form>`;

/* ---- the home: the mosaic ---- */
const tiles = () => { const l = t.cats.filter(k => k.im && window.inCat(k.id).length); return l; };
const tile = (k, c) => `<a class="dmx ${c}" href="${url("list", k.id)}" data-a="go:list:${k.id}">${im(k.im, "", "", "(min-width:900px) 25vw, 33vw")}<span class="dtn"><i></i><b>${E(k.n)}</b><i></i></span></a>`;
const slideH = (x, i) => { const pos = `object-position:${+x.x || 50}% ${+x.y || 50}%`, lk = x.link ? link(x.link) : `href="${url("list", "all")}" data-a="go:list:all"`; return `<div class="hs-s${i ? "" : " on"}" role="group" aria-roledescription="slide">${x.img ? `<picture>${x.imgM ? `<source media="(max-width:599px)" srcset="${SH.img}${esc(x.imgM)}">` : ""}<img src="${SH.img}${esc(x.img)}" alt="" style="${pos}"${i ? ' loading="lazy"' : ' fetchpriority="high"'} decoding="async"></picture>` : ""}<div class="dfr">${has2(x.text) ? `<small>${E(x.text)}</small>` : ""}${has2(x.title) ? `<b>${E(x.title)}</b>` : ""}</div>${has2(x.btn) || x.link ? `<a class="cta dhi dsb" ${lk}>${E(has2(x.btn) ? x.btn : ["تسوّق دلوقتي", "Shop now"])}</a>` : ""}</div>`; };
const mosaic = () => {
  const L = typeof window.slides === "function" ? window.slides() : [], T3 = tiles().slice(0, 3), n = T3.length;
  const mid = L.length ? `<div class="dsl hs" aria-roledescription="carousel" aria-label="${_("العروض", "Highlights")}">${L.map(slideH).join("")}${L.length > 1 ? `<button class="ic dsa p" data-hs-go="-1" aria-label="${_("اللي قبلها", "Previous")}">${ico("back", "fl")}</button><button class="ic dsa n" data-hs-go="1" aria-label="${_("اللي بعدها", "Next")}">${ico("next", "fl")}</button><div class="dsd">${L.map((x, i) => `<button data-hs-to="${i}" aria-label="${i + 1}"></button>`).join("")}</div>` : ""}</div>`
    : `<div class="dsl none"><div class="dfr"><small>${esc(_(SH.name))}</small><b>${_("تشكيلة جديدة", "New collection")}</b></div><a class="cta dhi dsb" href="${url("list", "all")}" data-a="go:list:all">${_("تسوّق دلوقتي", "Shop now")}</a></div>`;
  return `<section class="dhero"><h1 class="sr">${esc(_(SH.name))}</h1><div class="dw dmo n${n}">${n >= 1 ? tile(T3[0], "a") : ""}${n >= 2 ? tile(T3[1], "b") : ""}${mid}${n >= 3 ? tile(T3[2], "c") : ""}</div></section>`;
};
/* the three promises, from the shop's own delivery, exchange and contact */
const svc = () => {
  if (O("svc", true) === false) return ""; const s = SH.ship || {}, c = SH.contact || {}, L = [];
  L.push(["ship", s.over === 0 ? _("الشحن مجاني", "Free delivery") : s.over > 0 ? _(`شحن مجاني من ${mt(s.over)}`, `Free delivery over ${mt(s.over)}`) : _("توصيل لكل المحافظات", "Delivery all over Egypt"), s.days ? _(`بيوصلك خلال ${esc(s.days)} يوم`, `Arrives in ${esc(s.days)} days`) : _("لحد باب البيت", "To your door"), `href="${url("list", "all")}" data-a="go:list:all"`]);
  if (SH.returns > 0) L.push(["ret", _(`استبدال خلال ${num(SH.returns)} يوم`, `Exchange within ${num(SH.returns)} days`), _("لو المقاس مش مظبوط", "If the size isn't right"), (() => { const pg = (SH.pages || []).find(x => x.k === "returns"); return pg ? `href="${url("page", pg.s)}" data-a="go:page:${pg.s}"` : ""; })()]);
  else if (!SH.pay || SH.pay.cod) L.push(["ret", _("الدفع عند الاستلام", "Cash on delivery"), _("افتح وشوف قبل ما تدفع", "Check it before you pay"), ""]);
  if (c.wa || c.phone || (SH.chat && SH.chat.on)) L.push(["care", _("خدمة العملاء", "Customer care"), c.hours ? esc(c.hours) : _("اسألنا عن أي حاجة", "Ask us anything"), `href="#" data-a="ask:"`]);
  return `<section class="dw dsv n${L.length}">${L.map(x => `<${x[3] ? "a" : "div"} class="dsvc" ${x[3] || ""}><span class="dsi">${ART[x[0]]}</span><span class="dst"><b>${x[1]}</b><small>${x[2]}</small></span></${x[3] ? "a" : "div"}>`).join("")}</section>`;
};
/* the side column: the sections with counts, a section's picture as a banner, and «منتجات مميزة» */
const side = () => {
  const cs = t.cats.filter(k => window.inCat(k.id).length), used = new Set(tiles().slice(0, 3).map(k => k.id)), pro = tiles().find(k => !used.has(k.id)), ft = t.P.filter(p => p.ft && p.av).slice(0, 4);
  return `<aside class="dside">${cs.length ? `<div class="dbx"><h2 class="dbh ac">${_("الأقسام", "Categories")}</h2><ul class="dcl">${cs.map(k => `<li>${ll(k.id, "", `<span>${E(k.n)}</span><small>${num(window.inCat(k.id).length)}</small>`)}</li>`).join("")}${sale().length ? `<li>${ll("sale", "", `<span>${_("العروض", "Offers")}</span><small>${num(sale().length)}</small>`)}</li>` : ""}</ul></div>` : ""}${pro ? `<a class="dpro" href="${url("list", pro.id)}" data-a="go:list:${pro.id}">${im(pro.im, "", "", "280px")}<span class="dpt"><i></i><b>${E(pro.n)}</b><i></i>${_(pro.d || ["", ""]) ? `<small>${E(pro.d)}</small>` : ""}<em>${_("تسوّق دلوقتي", "Shop now")}</em></span></a>` : ""}${ft.length ? `<div class="dbx"><h2 class="dbh dk">${_("منتجات مميزة", "Featured")}</h2><ul class="dmin">${ft.map(p => `<li><a ${lnk(p)}>${pim(p, "80px")}<span><b>${pn(p)}</b><small>${pr(p)}</small></span></a></li>`).join("")}</ul></div>` : ""}</aside>`;
};
const bestL = () => window.best(12).filter(p => p.av && (p.sd > 0 || p.ft));
const newTabs = () => { const l = newest(40), ks = t.cats.filter(k => { const z = new Set(window.inCat(k.id)); return l.some(p => z.has(p)); }); return ks.length > 1 ? ks.slice(0, 6) : []; };
const newL = () => { const l = newest(40), k = S.ui.dnt && CATS[S.ui.dnt] ? new Set(window.inCat(S.ui.dnt)) : null; return (k ? l.filter(p => k.has(p)) : l).slice(0, 12); };
const newSec = () => { if (!on("new")) return ""; const tb = newTabs(); if (S.ui.dnt && !tb.some(k => k.id === S.ui.dnt)) S.ui.dnt = ""; return `<section class="dsec" id="dnew">${head(_("جديدنا", "New in"), `href="${url("list", "all")}" data-a="dnewall"`)}${tb.length ? `<div class="dtb" role="group" aria-label="${_("الأقسام", "Categories")}" data-k="dtb"><button data-a="dnt:" aria-pressed="${!S.ui.dnt}">${_("الكل", "All")}</button>${tb.map(k => `<button data-a="dnt:${k.id}" aria-pressed="${S.ui.dnt === k.id}">${E(k.n)}</button>`).join("")}</div>` : ""}<div id="dnl">${rail("rnew", newL())}</div></section>`; };
const bestSec = () => { if (!on("best")) return ""; const l = bestL(); return l.length > 2 ? `<section class="dsec">${head(_("الأكثر مبيعًا", "Best sellers"), `href="${url("list", "all")}" data-a="dbestall"`)}${rail("rbest", l)}</section>` : ""; };
const saleSec = () => { if (!on("sale")) return ""; const l = sale().filter(p => p.av).slice(0, 12); return l.length ? `<section class="dw dsec">${head(_("العروض", "Offers"), `href="${url("list", "sale")}" data-a="go:list:sale"`)}${rail("rsale", l)}</section>` : ""; };
/* the shop's lines (each product's brand) as a strip of wordmarks, when there are three or more */
const brands = () => { if (O("brands", true) === false) return ""; const m = new Map(); t.P.forEach(p => { if (p.br) m.set(p.br, (m.get(p.br) || 0) + 1); }); const l = [...m.keys()]; return l.length >= 3 ? `<section class="dw dbr" aria-label="${_("الماركات", "Brands")}"><div class="dbrt" data-k="dbr">${l.slice(0, 12).map(b => `<button data-a="dbrand:${esc(b)}"><span>${esc(b)}</span></button>`).join("")}</div></section>` : ""; };
const seenSec = () => { const l = window.seenP().filter(p => p.av).slice(0, 10); return l.length > 2 ? `<section class="dw dsec">${head(_("شفتهم قبل كده", "Recently viewed"))}${rail("rseen", l)}</section>` : ""; };
const allBand = () => t.P.length ? `<section class="dw dsec dall">${head(_("كل المنتجات", "All products"), t.P.length > 8 ? `href="${url("list", "all")}" data-a="dclr"` : "")}${grid(t.P.slice(0, 8))}${t.P.length > 8 ? `<p class="dmcx"><a class="gho" href="${url("list", "all")}" data-a="dclr">${_(`كل المنتجات (${num(t.P.length)})`, `All products (${num(t.P.length)})`)}</a></p>` : ""}</section>` : `<section class="dw dsec"><p class="mutp">${_("المنتجات لسه بتتجهّز.", "The products are on their way.")}</p></section>`;

/* ---- the list: filters kept while the customer moves around ---- */
const F = { at: "", c: "", z: "", k: "", tg: "", lo: 0, hi: 0, br: "", so: "", pg: 1 };
const clrF = () => { F.c = F.z = F.k = F.tg = F.br = ""; F.lo = F.hi = 0; F.pg = 1; };
const tagsOf = p => String(p.tg || "").split(/[,،]/).map(x => x.trim()).filter(Boolean);
const sizesOf = (p, can) => { const i = sizeOpt(p); return i < 0 ? [] : p.o[i].v.filter(v => !can || p.vs.some(x => x.can && x.vals[i] === v[0])); };
const colsOf = p => { const i = colorOpt(p); return i < 0 ? [] : p.o[i].v; };
const lbase = a => window.inCat(a || "all");
const fit = (l, skip) => { const sub = F.c && skip !== "c" ? new Set(window.inCat(F.c)) : null; return window.filt(l, { z: skip === "z" ? "" : F.z, k: skip === "k" ? "" : F.k, lo: skip === "p" ? 0 : F.lo, hi: skip === "p" ? 0 : F.hi, br: skip === "br" ? "" : F.br }).filter(p => (!sub || sub.has(p)) && (skip === "tg" || !F.tg || tagsOf(p).includes(F.tg))); };
const nF = () => [F.c, F.z, F.k, F.tg, F.br, F.lo, F.hi].filter(Boolean).length;
const rng = l => { let lo = Infinity, hi = 0; l.forEach(p => { lo = Math.min(lo, p.lo); hi = Math.max(hi, p.hi); }); return lo === Infinity ? [0, 0] : [Math.floor(lo / 10) * 10, Math.ceil(hi / 10) * 10]; };
const filtH = a => {
  const B0 = lbase(a), k = CATS[a], subs = k ? k.sub.filter(s => window.inCat(s.id).length) : a === "all" || a === "sale" ? t.cats.filter(c => B0.some(p => p.cs.includes(c.id) || (CATS[p.c] && CATS[p.c].p === c.id))) : [];
  const zl = new Map(), cl = new Map(), tl = new Map(), bl = new Map(), Lz = fit(B0, "z"), Lk = fit(B0, "k"), Lt = fit(B0, "tg"), Lb = fit(B0, "br"), Lc = fit(B0, "c");
  Lz.forEach(p => sizesOf(p, 1).forEach(v => { const e = zl.get(v[0]) || zl.set(v[0], { v, n: 0 }).get(v[0]); e.n++; }));
  Lk.forEach(p => colsOf(p).forEach(v => { const e = cl.get(v[0]) || cl.set(v[0], { v, n: 0 }).get(v[0]); e.n++; }));
  Lt.forEach(p => tagsOf(p).forEach(g => tl.set(g, (tl.get(g) || 0) + 1))); Lb.forEach(p => { if (p.br) bl.set(p.br, (bl.get(p.br) || 0) + 1); });
  const [lo, hi] = rng(B0), cm = (S.cmp || []).map(P).filter(Boolean);
  let h = "";
  if (hi > lo) h += `<div class="dfg"><h3>${_("السعر", "Price")}</h3><div class="drg" style="--a:${((F.lo || lo) - lo) / (hi - lo) * 100}%;--b:${((F.hi || hi) - lo) / (hi - lo) * 100}%"><i></i><input type="range" min="${lo}" max="${hi}" step="10" value="${F.lo || lo}" data-i="dpr:lo" data-c="dpc:lo" aria-label="${_("أقل سعر", "Lowest price")}"><input type="range" min="${lo}" max="${hi}" step="10" value="${F.hi || hi}" data-i="dpr:hi" data-c="dpc:hi" aria-label="${_("أعلى سعر", "Highest price")}"></div><p class="dpv"><span id="dplo">${mt(F.lo || lo)}</span><span>—</span><span id="dphi">${mt(F.hi || hi)}</span></p></div>`;
  if (subs.length > 1) h += `<div class="dfg"><h3>${_("الأقسام", "Categories")}</h3><ul class="dfl">${subs.map(s => { const z = new Set(window.inCat(s.id)), n = Lc.filter(p => z.has(p)).length; return `<li><button data-a="dfc:${s.id}" aria-pressed="${F.c === s.id}"${n ? "" : " disabled"}><span>${E(s.n)}</span><small>(${num(n)})</small></button></li>`; }).join("")}</ul></div>`;
  if (zl.size > 1) { const Z = zsort([...zl.values()]), more = Z.length > 8 && !S.ui.dzm && !Z.slice(8).some(e => e.v[0] === F.z); h += `<div class="dfg"><h3>${_("المقاس", "Size")}</h3><ul class="dfl">${(more ? Z.slice(0, 8) : Z).map(e => `<li><button data-a="dfz:${esc(e.v[0])}" aria-pressed="${F.z === e.v[0]}"><span>${esc(_([e.v[0], e.v[1] || e.v[0]]))}</span><small>(${num(e.n)})</small></button></li>`).join("")}</ul>${more ? `<button class="lk dzm" data-a="dzm">${_(`كل المقاسات (${num(Z.length)})`, `All sizes (${num(Z.length)})`)}</button>` : ""}</div>`; }
  if (cl.size > 1) h += `<div class="dfg"><h3>${_("اللون", "Colour")}</h3><div class="dfk">${[...cl.values()].map(e => `<button data-a="dfk:${esc(e.v[0])}" aria-pressed="${F.k === e.v[0]}" title="${esc(_([e.v[0], e.v[1] || e.v[0]]))} (${num(e.n)})" aria-label="${esc(_([e.v[0], e.v[1] || e.v[0]]))} (${num(e.n)})"${e.v[2] ? ` style="--c:${esc(e.v[2])}"` : ""}>${e.v[2] ? "" : esc(_([e.v[0], e.v[1] || e.v[0]]))}</button>`).join("")}</div></div>`;
  if (bl.size > 1) h += `<div class="dfg"><h3>${_("الماركة", "Brand")}</h3><ul class="dfl">${[...bl.entries()].map(([b, n]) => `<li><button data-a="dfb:${esc(b)}" aria-pressed="${F.br === b}"><span>${esc(b)}</span><small>(${num(n)})</small></button></li>`).join("")}</ul></div>`;
  if (cm.length) h += `<div class="dfg"><h3>${_("المقارنة", "Compare")}</h3><ul class="dcm">${cm.map(p => `<li><a ${lnk(p)}>${pn(p)}</a><button class="ic" data-a="cmp:${p.id}" aria-label="${_("شيل", "Remove")}: ${esc(pnt(p))}">${ico("x")}</button></li>`).join("")}</ul><div class="dcmb"><button class="lk" data-a="cmpx">${_("امسح الكل", "Clear all")}</button><a class="gho sm" href="${url("compare")}" data-a="go:compare"${cm.length > 1 ? "" : ' aria-disabled="true"'}>${_("قارن", "Compare")}</a></div></div>`;
  if (tl.size > 1) h += `<div class="dfg"><h3>${_("كلمات", "Tags")}</h3><div class="dtg">${[...tl.keys()].slice(0, 18).map(g => `<button data-a="dft:${esc(g)}" aria-pressed="${F.tg === g}">${esc(g)}</button>`).join("")}</div></div>`;
  return h;
};
/* sizes in the order a shop says them: letters (XS … XXXL), then numbers, then the rest */
const ZR = ["XXS", "XS", "S", "M", "L", "XL", "XXL", "2XL", "XXXL", "3XL"], zk = v => { const s = String(v).toUpperCase().trim(), i = ZR.indexOf(s), n = parseFloat(norm(s)); return i >= 0 ? [0, i] : isFinite(n) ? [1, n] : [2, 0]; };
const zsort = l => l.sort((a, b) => { const x = zk(a.v[0]), y = zk(b.v[0]); return x[0] - y[0] || x[1] - y[1]; });
const PER = 12;
const pages = (n, pg) => { const c = Math.ceil(n / PER); if (c < 2) return ""; const L = []; for (let i = 1; i <= c; i++) if (i === 1 || i === c || Math.abs(i - pg) <= 1) L.push(i); else if (L[L.length - 1] !== "…") L.push("…"); return `<nav class="dpg" aria-label="${_("الصفحات", "Pages")}"><button class="ic" data-a="dpg:${pg - 1}"${pg > 1 ? "" : " disabled"} aria-label="${_("الصفحة اللي قبلها", "Previous page")}">${ico("back", "fl")}</button>${L.map(i => i === "…" ? `<span>…</span>` : `<button data-a="dpg:${i}" aria-current="${i === pg}">${num(i)}</button>`).join("")}<button class="ic" data-a="dpg:${pg + 1}"${pg < c ? "" : " disabled"} aria-label="${_("الصفحة اللي بعدها", "Next page")}">${ico("next", "fl")}</button></nav>`; };
const chipsOn = () => { const L = []; if (F.c && CATS[F.c]) L.push([E(CATS[F.c].n), "dfc:" + F.c]); if (F.z) L.push([esc(F.z), "dfz:" + esc(F.z)]); if (F.k) L.push([esc(F.k), "dfk:" + esc(F.k)]); if (F.br) L.push([esc(F.br), "dfb:" + esc(F.br)]); if (F.tg) L.push([esc(F.tg), "dft:" + esc(F.tg)]); if (F.lo || F.hi) L.push([`${mt(F.lo || rng(lbase(S.arg))[0])} – ${mt(F.hi || rng(lbase(S.arg))[1])}`, "dfp"]); return L.length ? `<div class="dch">${L.map(x => `<button data-a="${x[1]}">${x[0]} ${ico("x")}</button>`).join("")}<button class="lk" data-a="dclr0">${_("امسح الكل", "Clear all")}</button></div>` : ""; };
const listIn = a => {
  const all = sortBy(fit(lbase(a)), F.so), n = all.length, c = Math.max(1, Math.ceil(n / PER)); if (F.pg > c) F.pg = c; const pg = F.pg, from = (pg - 1) * PER, l = all.slice(from, from + PER), rows = S.ui.dv === "l";
  return `<div class="dtl"><div class="dvw" role="group" aria-label="${_("طريقة العرض", "View")}"><button class="ic" data-a="dvw:g" aria-pressed="${!rows}" aria-label="${_("شبكة", "Grid")}">${ic("grid")}</button><button class="ic" data-a="dvw:l" aria-pressed="${rows}" aria-label="${_("صفوف", "Rows")}">${ic("rows")}</button></div><button class="gho sm dfo" data-a="dfil">${ic("filt")} ${_("فلترة", "Filter")}${nF() ? ` <b>${num(nF())}</b>` : ""}</button><p class="dct0" aria-live="polite">${n ? _(`عرض ${num(from + 1)}–${num(from + l.length)} من ${num(n)}`, `Showing ${num(from + 1)}–${num(from + l.length)} of ${num(n)}`) : _("مافيش نتايج", "No results")}</p><label class="dso"><span class="sr">${_("الترتيب", "Sort")}</span><select data-c="dso" aria-label="${_("الترتيب", "Sort")}">${SORTS.map(y => `<option value="${y[0]}"${F.so === y[0] ? " selected" : ""}>${_(y[1], y[2])}</option>`).join("")}</select></label></div>${chipsOn()}${n ? (rows ? `<div class="drs">${l.map(rowC).join("")}</div>` : grid(l)) + pages(n, pg) : `<div class="demp">${ART.bag}<p>${_("مافيش منتجات بالاختيارات دي.", "Nothing matches these choices.")}</p>${nF() ? `<button class="gho" data-a="dclr0">${_("امسح الاختيارات", "Clear the choices")}</button>` : ""}</div>`}`;
};

/* ---- a product's page ---- */
const ui = p => S.ui.dP === p.id ? S.ui.d0 : (S.ui.dP = p.id, S.ui.d0 = { i: null, q: p.mn || 1 });
const galL = p => p.im.filter(Boolean).slice(0, 12);
const galAt = p => { const u = ui(p), L = galL(p); if (u.i != null && L[u.i]) return u.i; const x = imOf(p, sel(p)), k = x ? L.findIndex(y => y.p === x.p) : -1; return k < 0 ? 0 : k; };
const gal = p => { const L = galL(p), k = galAt(p), x = L[k]; return `<div class="dga${L.length > 1 ? "" : " one"}">${L.length > 1 ? `<div class="dth" data-k="dth">${L.map((y, j) => `<button data-a="dgi:${j}" aria-pressed="${j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(y, "", "", "100px")}</button>`).join("")}</div>` : ""}<figure class="dgm">${x ? `<button data-a="zoom:${p.id}:${Math.max(0, p.im.findIndex(y => y && y.p === x.p))}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(x, pnt(p), "", "(min-width:1000px) 42vw, 100vw")}</button>` : `<span class="dno big" aria-hidden="true">${ic("bag")}<small>${esc(_(SH.name))}</small></span>`}${badge(p)}${L.length > 1 ? `<button class="ic dgn p" data-a="dgn:-1" aria-label="${_("الصورة اللي قبلها", "Previous picture")}">${ico("back", "fl")}</button><button class="ic dgn n" data-a="dgn:1" aria-label="${_("الصورة اللي بعدها", "Next picture")}">${ico("next", "fl")}</button>` : ""}</figure></div>`; };
const FIT = { slim: ["ضيّق (سليم)", "Slim"], reg: ["مظبوط على الجسم", "Regular"], loose: ["واسع", "Loose"] };
const facts = p => { const x = p.x || {}, L = []; if (has2(x.mat)) L.push([_("الخامة", "Material"), esc(tx2(x.mat))]); if (FIT[x.fit]) L.push([_("القصّة", "Fit"), _(FIT[x.fit])]); if (has2(x.model)) L.push([_("الموديل", "Model"), esc(tx2(x.model))]); if (has2(x.care)) L.push([_("العناية", "Care"), esc(tx2(x.care))]); if (p.br) L.push([_("الماركة", "Brand"), `<button class="lk" data-a="dbrand:${esc(p.br)}">${esc(p.br)}</button>`]); return L; };
const qty = p => { const u = ui(p); return `<span class="stp dq"><button data-a="dq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${num(u.q)}</b><button data-a="dq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span>`; };
const relL = p => { const own = p.rel.map(P).filter(x => x && x.av && x !== p); if (own.length) return own.slice(0, 12); const z = new Set(window.inCat(p.top || p.c)); return t.P.filter(x => x !== p && x.av && z.has(x)).sort((a, b) => b.sd - a.sd).slice(0, 12); };
const tabs = p => { const k = S.ui.dtab || "d", f = facts(p), d = descr(p), sp = specs(p); const T0 = [["d", _("الوصف", "Description")], ...(f.length || sp ? [["s", _("التفاصيل", "Details")]] : []), ["r", _("التقييمات", "Reviews") + (p.rv ? ` (${num(p.rv)})` : "")]], cur0 = T0.some(x => x[0] === k) ? k : "d";
  return `<section class="dw dtabs"><div class="dtbh" role="tablist">${T0.map(x => `<button role="tab" id="dtb-${x[0]}" data-a="dtab:${x[0]}" aria-selected="${x[0] === cur0}" aria-controls="dtp-${x[0]}">${x[1]}</button>`).join("")}</div><div class="dtp" role="tabpanel" id="dtp-d" aria-labelledby="dtb-d"${cur0 === "d" ? "" : " hidden"}>${d || `<p class="mutp">${_("مافيش وصف لسه.", "No description yet.")}</p>`}</div>${f.length || sp ? `<div class="dtp" role="tabpanel" id="dtp-s" aria-labelledby="dtb-s"${cur0 === "s" ? "" : " hidden"}>${f.length ? `<table class="tbl dfx"><tbody>${f.map(x => `<tr><th>${x[0]}</th><td>${x[1]}</td></tr>`).join("")}</tbody></table>` : ""}${sp}</div>` : ""}<div class="dtp" role="tabpanel" id="dtp-r" aria-labelledby="dtb-r"${cur0 === "r" ? "" : " hidden"}>${revBox(p) || `<p class="mutp">${_("لسه مفيش تقييمات للمنتج ده.", "No reviews for this product yet.")}</p>`}</div></section>`; };
const buyBar = p => { if (!p.av) return ""; const v = varOf(p, sel(p)); return `<div class="dbb" id="dbb"><p>${v ? m(v.pr * ui(p).q) : pr(p)}</p><button class="cta dhi" data-a="dbuy:${p.id}">${ico("bag")} ${_("أضف للسلة", "Add to bag")}</button></div>`; };
const pdp = p => {
  const u = ui(p), s = sel(p), v = varOf(p, s), k = CATS[p.c], up = k && k.p && CATS[k.p], st = stockLine(p, v), tg = tagsOf(p), cs = p.cs.map(c => CATS[c]).filter(Boolean), d0 = _(p.d) ? String(_(p.d)).split("\n")[0] : "";
  return `${band(pn(p), crumb([...(up ? [ll(up.id, "", E(up.n))] : []), ...(k ? [ll(k.id, "", E(k.n))] : []), `<b>${pn(p)}</b>`]))}<div class="dw dpd"><div class="dpv">${gal(p)}</div><div class="dpb">${p.rv ? `<button class="drv lk" data-a="dtab:r:1">${stars(p.rt)}<small>${_(`${num(p.rv)} تقييم`, `${num(p.rv)} reviews`)}</small></button>` : ""}<h2 class="dpn">${pn(p)}</h2>${p.br ? `<p class="dbrn">${esc(p.br)}</p>` : ""}${st || (p.av ? `<p class="dav">${ico("check")} ${_("متوفر", "In stock")}</p>` : `<p class="dav no">${_("خلص دلوقتي", "Sold out now")}</p>`)}${d0 ? `<p class="dsd0">${esc(d0.slice(0, 240))}</p>` : ""}<div class="dprl">${pr(p, s)}</div>${cd(p.u)}${optsUI(p)}${window.askUI ? window.askUI(p) : ""}${p.av ? `<div class="dbuy">${qty(p)}<button class="cta dhi" data-a="dbuy:${p.id}">${ico("bag")} ${_("أضف للسلة", "Add to bag")}${v ? ` · ${m(v.pr * u.q)}` : ""}</button>${heart(p, "ic dsq")}${cmpB(p, "ic dsq")}</div><button class="gho w dnow" data-a="dnow:${p.id}">${_("اشتري دلوقتي", "Buy now")}</button>` : ""}${waBuy(p)}${promise()}<dl class="dmeta">${cs.length ? `<div><dt>${_("الأقسام", "Categories")}:</dt><dd>${cs.map(c => ll(c.id, "", E(c.n))).join(_("، ", ", "))}</dd></div>` : ""}${tg.length ? `<div><dt>${_("كلمات", "Tags")}:</dt><dd>${tg.map(g => `<button class="lk" data-a="dtag:${esc(g)}">${esc(g)}</button>`).join(_("، ", ", "))}</dd></div>` : ""}</dl><div class="dshr"><span>${_("شارك", "Share")}:</span>${share(p)}<button class="lk" data-a="ask:${p.id}">${ico("chat")} ${_("اسأل عن المنتج", "Ask about it")}</button></div></div></div>${tabs(p)}${(() => { const r = relL(p); return r.length ? `<section class="dw dsec">${head(_("ممكن يعجبك", "You may also like"))}${rail("rrel", r)}</section>` : ""; })()}${buyBar(p)}`;
};

/* ---- the bag: a page of its own ---- */
const govSel = () => { const G = window.GEO_ ? window.GEO_() : null; return `<label class="fl dgv">${_("الشحن لـ", "Deliver to")}<select data-c="dgov" aria-label="${_("المحافظة", "Governorate")}"><option value="">${_("اختار المحافظة", "Choose the governorate")}</option>${(G || []).map(x => { const z = (SH.ship.zones || []).find(y => y.g === x.id); return `<option value="${x.id}"${+S.co.gov === x.id ? " selected" : ""}${z && z.off ? " disabled" : ""}>${E(x.n)}${z && z.off ? _(" (مابنوصّلش)", " (no delivery)") : ""}</option>`; }).join("")}</select></label>`; };
const cpnBox = () => { const b = bill(); return `<div class="dcp"><h3>${_("كود خصم", "Coupon")}</h3><p class="mutp">${_("لو معاك كود اكتبه هنا.", "Have a code? Type it here.")}</p><div class="dcpf"><input id="cp" value="${esc(S.cpn || "")}" placeholder="${_("الكود", "The code")}" autocomplete="off" aria-label="${_("كود الخصم", "Coupon code")}"${b.cpn ? " readonly" : ""}><button class="gho" data-a="cpn">${b.cpn ? _("شيل الكود", "Remove") : _("طبّق", "Apply")}</button></div>${S.qErr && S.cpn && !b.cpn ? `<p class="err">${esc(said(S.qErr))}</p>` : ""}</div>`; };
const cartP = () => {
  const L = C(); if (!L.length) return `${band(_("سلة المشتريات", "Shopping bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]))}<div class="dw demp big">${ART.bag}<p>${_("السلة فاضية لسه.", "Your bag is empty.")}</p><a class="cta dhi" href="${url("list", "all")}" data-a="go:list:all">${_("ابدأ تسوّق", "Start shopping")}</a></div>${seenSec()}`;
  return `${band(_("سلة المشتريات", "Shopping bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]))}<div class="dw dcart"><table class="dct"><thead><tr><th>${_("الصورة", "Image")}</th><th>${_("المنتج", "Product")}</th><th>${_("السعر", "Price")}</th><th>${_("الكمية", "Quantity")}</th><th>${_("الإجمالي", "Total")}</th><th><span class="sr">${_("شيل", "Remove")}</span></th></tr></thead><tbody>${L.map(l => { const p = P(l.id); return `<tr class="${l.err ? "bad" : ""}"><td class="ci"><a ${lnk(p)}>${im(l.im, "", "", "110px")}</a></td><td class="cn"><a ${lnk(p)}>${pn(p)}</a>${opts(l) ? `<small>${opts(l)}</small>` : ""}${l.err ? `<small class="err">${errT(l.err)}</small>` : ""}</td><td class="cp0" data-l="${_("السعر", "Price")}">${l.old > l.pr ? `<span class="old">${m(l.old)}</span> ` : ""}${m(l.pr)}</td><td class="cq" data-l="${_("الكمية", "Quantity")}">${step(l.i, l)}</td><td class="ct" data-l="${_("الإجمالي", "Total")}"><b>${m(l.pr * l.q)}</b></td><td class="cx"><button class="ic" data-a="rm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("x")}</button></td></tr>`; }).join("")}</tbody></table><div class="dcb"><div class="dcl0"><div class="dcbt"><a class="gho" href="${url("list", "all")}" data-a="go:list:all">${_("كمّل تسوّق", "Continue shopping")}</a></div>${cpnBox()}${upBox(3)}</div><aside class="dtot"><h2>${_("إجمالي السلة", "Bag totals")}</h2>${freeBar()}${govSel()}${totals()}<button class="cta dhi w" data-a="bagco">${_("كمّل الطلب", "Proceed to checkout")}</button>${waCart()}</aside></div></div>`;
};

/* ---- the footer: a newsletter line, the columns, and on a phone a bar of the main ways ---- */
const soc = () => { const so = SH.social || {}, l = [["fb", "sfb", "Facebook"], ["ig", "sig", "Instagram"], ["tt", "stt", "TikTok"], ["yt", "syt", "YouTube"], ["th", "sth", "Threads"]].filter(x => so[x[0]]); return l.length ? `<div class="dso0">${l.map(x => `<a class="ic" href="${esc(so[x[0]])}" target="_blank" rel="noopener" aria-label="${x[2]}">${ic(x[1])}</a>`).join("")}</div>` : ""; };
const dock = () => { const v = S.view, I0 = (a, ic0, h, x) => `<a ${a}${x ? ` ${x}` : ""}>${ic(ic0)}<span>${h}</span></a>`; return `<nav class="ddk" aria-label="${_("التنقل", "Navigation")}">${I0(`href="${url("home")}" data-a="go:home"`, "home", _("الرئيسية", "Home"), v === "home" ? 'aria-current="page"' : "")}${I0(t.cats.length > 1 ? `href="${url("cats")}" data-a="go:cats"` : `href="${url("list", "all")}" data-a="go:list:all"`, "cats", _("الأقسام", "Shop"), v === "cats" || v === "list" ? 'aria-current="page"' : "")}<button data-a="search">${ico("search")}<span>${_("بحث", "Search")}</span></button><a href="${url("fav")}" data-a="go:fav"${v === "fav" ? ' aria-current="page"' : ""}>${ico("heart")}<span>${_("المفضلة", "Wish list")}</span><i class="dfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${CATL ? "" : `<button class="bagb" data-a="cart"${v === "cart" ? ' aria-current="page"' : ""}>${ico("bag")}<span>${_("السلة", "Bag")}</span><i class="n" data-n hidden>0</i></button>`}</nav>`; };
const ft0 = v => {
  const f = LK().footer || {}, pp = f.parts || {}, c = SH.contact || {}, lg = SH.legal || {}, pages = (SH.pages || []).filter(x => x.f), links = (f.links || []).filter(x => x.on !== false);
  const news = SH.news ? `<div class="dnw"><div class="dw"><b>${_("اشترك في الجديد", "Newsletter")}</b><form data-s="news"><input type="tel" inputmode="tel" dir="ltr" autocomplete="tel" maxlength="20" placeholder="${_("رقم موبايلك", "Your mobile number")}" aria-label="${_("رقم الموبايل", "Mobile number")}"><button class="gho">${_("اشترك", "Subscribe")}</button><p class="err" role="alert"></p></form>${pp.social !== false ? soc() : ""}</div></div>` : pp.social !== false && soc() ? `<div class="dnw"><div class="dw"><b>${_("تابعنا", "Follow us")}</b>${soc()}</div></div>` : "";
  const col = (ti, body) => body ? `<div class="dfc"><h4>${ti}</h4><ul>${body}</ul></div>` : "";
  const li = h => `<li>${h}</li>`;
  const shop = (links.length ? links.map(x => li(mLink(x.t === "cat" && CATS[x.id] ? { cat: CATS[x.id] } : x))) : t.cats.slice(0, 6).map(k => li(ll(k.id, "", E(k.n))))).join("") + (sale().length ? li(ll("sale", "", _("العروض", "Offers"))) : "");
  const mine = [li(`<a href="${url("fav")}" data-a="go:fav">${_("المفضلة", "Wish list")}</a>`), CATL ? "" : li(`<a href="${url("cart")}" data-a="cart">${_("السلة", "Bag")}</a>`), (S.cmp || []).length ? li(`<a href="${url("compare")}" data-a="go:compare">${_("المقارنة", "Compare")}</a>`) : "", CATL ? "" : li(`<a href="${url("track")}" data-a="go:track">${_("طلبي فين؟", "Track my order")}</a>`), SH.acct ? li(`<a href="${url("account")}" data-a="go:account">${_("حسابي", "My account")}</a>`) : "", window.RW ? window.RW.foot() : ""].join("");
  const info = pages.map(x => li(`<a href="${url("page", x.s)}" data-a="go:page:${x.s}">${E(x.t)}</a>`)).join("");
  const ct = [c.address ? li(`<span class="dbi">${ico("pin")}</span><span>${esc(c.address)}</span>`) : "", c.phone ? li(`<span class="dbi">${ico("phone")}</span><a href="tel:${esc(c.phone)}" dir="ltr">${esc(c.phone)}</a>`) : "", c.wa ? li(`<span class="dbi">${ico("wa")}</span><a href="${wa()}" target="_blank" rel="noopener">${_("واتساب", "WhatsApp")}</a>`) : "", c.email ? li(`<span class="dbi">${ic("mail")}</span><a href="mailto:${esc(c.email)}" dir="ltr">${esc(c.email).replace("@", "<wbr>@")}</a>`) : "", c.hours ? li(`<span class="dbi">${ico("clock")}</span><span>${esc(c.hours)}</span>`) : ""].join("");
  const about = pp.about !== false && _(f.about || ["", ""]) ? `<div class="dfc dfa"><h4>${E(SH.name)}</h4><p>${E(f.about)}</p></div>` : "";
  return `<footer class="dft">${news}<div class="dw dfg0">${about}${pp.links !== false ? col(_("الأقسام", "Shop"), shop) : ""}${col(_("حسابك", "Your account"), mine)}${col(_("معلومات", "Information"), info)}${pp.contact !== false ? `<div class="dfc dfct"><h4>${_("كلّمنا", "Contact us")}</h4><ul>${ct}</ul></div>` : ""}</div><div class="dfb"><div class="dw"><p class="leg">${lg.seller ? `${_("البايع", "Seller")}: ${esc(lg.seller)}${lg.address ? "، " + esc(lg.address) : ""}${lg.phone ? " · " + esc(lg.phone) : ""}${lg.reg ? ` · ${_("سجل تجاري", "Commercial register")} ${esc(lg.reg)}` : ""}${lg.tax ? ` · ${_("بطاقة ضريبية", "Tax card")} ${esc(lg.tax)}` : ""}<br>` : ""}<span>© ${esc(_(SH.name))} · ${_("متجر على", "A store on")} <a href="https://sellystore.online" target="_blank" rel="noopener">SellyStore</a></span></p>${pp.pay !== false && !CATL && (!SH.pay || SH.pay.cod) ? `<p class="payk">${ico("cash")} ${_("الدفع كاش عند الاستلام", "Cash on delivery")}</p>` : ""}</div></div>${v === "p" || v === "co" ? "" : dock()}</footer>`;
};

/* ---- the quick look: the picture of the chosen colour, the choices and the button, in a window ---- */
const qv = p => { const u = ui(p), s = sel(p), v = varOf(p, s); return `<div class="in dqw"><a class="dqi" ${lnk(p)}>${im(imOf(p, s), pnt(p), "", "320px")}</a><div class="dqb">${rateL(p)}<div class="dprl">${pr(p, s)}</div>${optsUI(p)}${p.av ? `<div class="dbuy">${qty(p)}<button class="cta dhi" data-a="dbuy:${p.id}">${ico("bag")} ${_("أضف للسلة", "Add to bag")}${v ? ` · ${m(v.pr * u.q)}` : ""}</button></div>` : `<p class="dav no">${_("خلص دلوقتي", "Sold out now")}</p>`}<a class="lk" ${lnk(p)}>${_("كل التفاصيل", "Full details")} ${ico("next", "fl")}</a></div></div>`; };
const added = (p, n) => toast(_(`اتضاف ${n > 1 ? num(n) + " × " : ""}${esc(pnt(p))} للسلة`, `${n > 1 ? num(n) + " × " : ""}${esc(pnt(p))} is in your bag`), _("شوف السلة", "View bag"), "cart");
const addOne = (p, el) => {
  if (!p) return; if (!p.av) return A.go("p", p.id); if ((p.o.length && !sel(p).every(Boolean)) || (p.ask || []).some(a => a.req)) return t.act.dqv(p.id);
  const c = el && el.closest && el.closest("[data-p]"); if (buy(p, { q: p.mn || 1, from: c && c.querySelector("img"), quiet: 1 })) added(p, p.mn || 1);
};
/* rows that slide stay where they were when the page is drawn again; the current chip comes into view */
const SX = {}; let SV = "";
addEventListener("scroll", e => { const k = e.target && e.target.dataset && e.target.dataset.k; if (k) SX[k] = e.target.scrollLeft; }, true);
const rowsX = () => { const v = S.view + S.arg; if (v !== SV) { SV = v; for (const k in SX) delete SX[k]; } QA("#st [data-k]").forEach(e => { const k = e.dataset.k, c = Q("[aria-current=true],[aria-current=page],[aria-pressed=true]", e); if (SX[k] != null) e.scrollLeft = SX[k]; else if (c && e.scrollWidth > e.clientWidth + 2) { const r = c.getBoundingClientRect(), q = e.getBoundingClientRect(); e.scrollLeft += r.left + r.width / 2 - q.left - q.width / 2; } }); };
const favMark = () => { const n = favN(); QA("#st [data-fn]").forEach(e => { e.textContent = num(n); e.hidden = !n; }); };
const reL = () => { if (S.view !== "list") return; const y = $("sc").scrollTop; R(true); $("sc").scrollTop = y; };
const toTop = () => { const e = Q("#st .dlist"), s = $("sc"); if (e && s && e.getBoundingClientRect().top < 0) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 70, behavior: still() ? "instant" : "smooth" }); };

Object.assign(t, {
  init() {
    window.grid = grid; window.card = card; S.ui.dv = ls.get("dolab-v", "") || "g";
    /* the box on the bar searches like the engine's own search form; a press on a card's picture on a phone (no hover) just opens it */
    if (!window.__dolabK) { window.__dolabK = 1; addEventListener("resize", () => { if (S.view === "home") rowsX(); }); }
  },
  hd: () => `<header class="dh"><div class="dw dhi0">${hb.menu()}${brand("dwm")}${navL()}${sbox()}<div class="dut">${hb.search()}<a class="ic dfh" href="${url("fav")}" data-a="go:fav" aria-label="${_("المفضلة", "Wish list")}">${ico("heart")}<i class="dfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${hb.lang()}${hb.theme()}${hb.bag()}</div></div></header>`,
  home: () => `${mosaic()}${svc()}<div class="dw dhm${O("side", true) === false ? " noside" : ""}">${O("side", true) === false ? "" : side()}<div class="dmain">${bestSec()}${newSec()}</div></div>${saleSec()}<div class="dw dsx">${secs(["cats", "best", "new", "sale", "slider"])}</div>${!on("best") && !on("new") ? allBand() : ""}${revSec()}${brands()}${seenSec()}`,
  list: a => {
    const k = CATS[a]; if (F.at !== "l" + a) { F.at = "l" + a; clrF(); F.so = a === "sale" ? "" : F.so; }
    const ti = k ? E(k.n) : a === "sale" ? _("العروض", "Offers") : F.br ? esc(F.br) : _("كل المنتجات", "All products"), up = k && k.p && CATS[k.p];
    const fh = filtH(a);
    return `${band(ti, crumb([...(up ? [ll(up.id, "", E(up.n))] : []), `<b>${ti}</b>`]))}${a === "sale" ? `<div class="dw">${campaign()}</div>` : ""}<div class="dw dlist${fh ? "" : " nof"}">${fh ? `<aside class="dfs" aria-label="${_("الفلاتر", "Filters")}">${fh}</aside>` : ""}<div class="dli" id="dli">${k && _(k.d || ["", ""]) ? `<p class="mutp dcd">${E(k.d)}</p>` : ""}${listIn(a)}</div></div>`;
  },
  pdp,
  cart: cartP,
  ft0,
  cmpBar: () => { const l = (S.cmp || []).map(P).filter(Boolean); return l.length && !["compare", "co", "cart", "p"].includes(S.view) ? `<div class="dcbr"><span>${l.map(p => `<a ${lnk(p)} title="${esc(pnt(p))}">${pim(p, "60px")}</a>`).join("")}</span><a class="cta dhi" href="${url("compare")}" data-a="go:compare">${ic("cmp")} ${_("قارن", "Compare")} (${num(l.length)})</a><button class="ic" data-a="cmpx" aria-label="${_("امسح المقارنة", "Clear compare")}">${ico("x")}</button></div>` : ""; },
  got: () => { if (window.sheetOpen && sheetOpen()) RS(); },
  after(v) {
    rowsX(); favMark();
    if (v === "home") { const r = Q("#st .dsl.hs"); if (r) slider(r); }
    if (v === "cart" && C().length && !(window.GEO_ && window.GEO_())) geo().then(() => { if (S.view === "cart") R(true); }).catch(() => { });
  },
  act: {
    dadd: (id, el) => addOne(P(id), el),
    add: (id, el) => addOne(P(id), el),
    dqv: id => { const p = P(id); if (!p) return; viewed(p); ui(p); sheet(() => qv(P(id)), "mid", () => pn(P(id)), "dqvo"); },
    quick: id => t.act.dqv(id),
    dbuy: (id, el) => { const p = P(id), u = ui(p), inQ = el && el.closest && el.closest(".dqvo"), img = inQ ? Q("#ovl .dqi img") : Q("#st .dgm img"); if (buy(p, { q: u.q, from: img, quiet: 1 })) { added(p, u.q); u.q = p.mn || 1; if (inQ) closeS(true); R(true); } },
    dnow: id => { const p = P(id); buy(p, { now: 1, q: ui(p).q }); },
    dq: d => { const p = P(S.view === "p" ? S.arg : S.ui.dP); if (!p) return; const u = ui(p), v = varOf(p, sel(p)); let n = Math.max(p.mn || 1, u.q + +d); if (v && v.st != null && p.om !== "order" && n > v.st) { n = Math.max(1, v.st); toast(_(`المتاح ${num(v.st)} بس`, `Only ${num(v.st)} left`)); } if (p.mx && n > p.mx) n = p.mx; u.q = Math.min(n, 99); if (sheetOpen()) RS(); else R(true); },
    os: (id, gi, vi) => { const p = P(id); if (p && S.ui.dP === id && isColor(p.o[+gi])) S.ui.d0.i = null; A.os(id, gi, vi); },
    dgi: j => { const p = P(S.arg); if (!p) return; ui(p).i = +j; R(true); },
    dgn: d => { const p = P(S.arg); if (!p) return; const n = galL(p).length; ui(p).i = (galAt(p) + +d + n) % n; R(true); },
    dtab: (k, jump) => { S.ui.dtab = k; QA("#st .dtbh button").forEach(b => b.setAttribute("aria-selected", String(b.dataset.a === "dtab:" + k))); QA("#st .dtp").forEach(e => { e.hidden = e.id !== "dtp-" + k; }); if (jump) { const e = Q("#st .dtabs"), s = $("sc"); if (e) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 80, behavior: still() ? "instant" : "smooth" }); } },
    drl: (d, el) => { const r = el.parentNode.querySelector(".drt"); if (!r) return; r.scrollBy({ left: +d * (document.getElementById("st").dir === "rtl" ? -1 : 1) * r.clientWidth * .85, behavior: still() ? "instant" : "smooth" }); },
    dnt: k => { S.ui.dnt = k || ""; QA("#st .dtb button").forEach(b => b.setAttribute("aria-pressed", String(b.dataset.a === "dnt:" + (k || "")))); const e = $("dnl"); if (e) e.innerHTML = rail("rnew", newL()); delete SX.rnew; },
    dnewall: () => { clrF(); F.so = "new"; F.at = "lall"; A.go("list", "all"); },
    dbestall: () => { clrF(); F.so = "best"; F.at = "lall"; A.go("list", "all"); },
    dclr: () => { clrF(); F.at = "lall"; A.go("list", "all"); },
    dbrand: b => { clrF(); F.br = b; F.at = "lall"; A.go("list", "all"); },
    dtag: g => { clrF(); F.tg = g; F.at = "lall"; A.go("list", "all"); },
    dfc: id => { F.c = F.c === id ? "" : id; F.pg = 1; reL(); }, dfz: v => { F.z = F.z === v ? "" : v; F.pg = 1; reL(); }, dfk: v => { F.k = F.k === v ? "" : v; F.pg = 1; reL(); },
    dft: v => { F.tg = F.tg === v ? "" : v; F.pg = 1; reL(); }, dfb: v => { F.br = F.br === v ? "" : v; F.pg = 1; reL(); }, dfp: () => { F.lo = F.hi = 0; F.pg = 1; reL(); },
    dclr0: () => { clrF(); reL(); }, dpg: n => { F.pg = Math.max(1, +n || 1); R(true); toTop(); },
    dvw: v => { S.ui.dv = v === "l" ? "l" : "g"; ls.set("dolab-v", S.ui.dv); R(true); },
    dfil: () => sheet(() => `<div class="in dfsh">${filtH(S.arg) || `<p class="mutp">${_("مافيش فلاتر هنا.", "No filters here.")}</p>`}</div><div class="dffo"><button class="gho" data-a="dclr1"${nF() ? "" : " disabled"}>${_("امسح", "Clear")}</button><button class="cta dhi" data-a="close">${_("اعرض", "Show")} ${nP(fit(lbase(S.arg)).length)}</button></div>`, "bottom", ["الفلاتر", "Filters"], "dfsho"),
    dzm: () => { S.ui.dzm = 1; if (sheetOpen()) RS(); else reL(); },
    dclr1: () => { clrF(); R(true); RS(); },
    fav: (id, el) => { if (S.fav[id]) delete S.fav[id]; else { S.fav[id] = 1; toast(_("اتحفظ في المفضلة", "Saved to your wish list"), _("شوف المفضلة", "View"), "go:fav"); } ls.set("ss-fav", S.fav); if (S.view === "fav") return R(true); QA(`#st [data-a="fav:${id}"]`).forEach(b => b.setAttribute("aria-pressed", String(!!S.fav[id]))); favMark(); },
    cmp: id => { const l = S.cmp, i = l.indexOf(id); if (i < 0 && l.length >= 4) return toast(_("المقارنة لحد 4 منتجات.", "Compare up to 4 products."), _("شوفها", "View"), "go:compare"); if (i < 0) l.push(id); else l.splice(i, 1); ls.set("ss-cmp", l); if (i < 0) toast(_("اتضاف للمقارنة", "Added to compare"), _("قارن", "Compare"), "go:compare"); R(true); if (sheetOpen()) RS(); },
    cmpx: () => { S.cmp.length = 0; ls.set("ss-cmp", S.cmp); R(true); },
    rm: (i, el) => { const e = el && el.closest("tr"); if (!e || still()) return A.rm(i); e.classList.add("out"); setTimeout(() => A.rm(i), 220); }
  },
  chg: {
    dso: v => { F.so = v; F.pg = 1; reL(); },
    dpc: (v, k) => { const [lo, hi] = rng(lbase(S.arg)); let x = +v; if (k === "lo") F.lo = x <= lo ? 0 : Math.min(x, (F.hi || hi) - 10); else F.hi = x >= hi ? 0 : Math.max(x, (F.lo || lo) + 10); F.pg = 1; if (sheetOpen()) { R(true); RS(); } else reL(); },
    dgov: v => { S.co.gov = v; S.co.city = ""; ls.set("ss-co", S.co); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); R(true); }
  },
  inp: {
    dpr: (v, k, el) => { const w = el.closest(".drg"), [lo, hi] = rng(lbase(S.arg)), a = QA("input", w); let x = +a[0].value, y = +a[1].value; if (x > y - 10) { if (k === "lo") a[0].value = x = y - 10; else a[1].value = y = x + 10; } w.style.setProperty("--a", (x - lo) / (hi - lo) * 100 + "%"); w.style.setProperty("--b", (y - lo) / (hi - lo) * 100 + "%"); const p = w.parentNode; const L0 = Q("#dplo", p) || $("dplo"), H0 = Q("#dphi", p) || $("dphi"); if (L0) L0.textContent = mt(x); if (H0) H0.textContent = mt(y); }
  }
});
})();
