/* خشب: a shop for solid-wood furniture and simple home decor. Limewashed plaster for the ground, walnut for the ink and the deep bands,
   one mahogany for the buttons and what is on sale; titles in Mirza (Young Serif in English), text in Noto Sans Arabic. The mark is the
   tree's rings: the sections are round slices of a log, a ring for every year. The home opens on a huge title beside the owner's line and
   button, then a row of tall rounded pictures: the owner's picture wide (its slides take turns in it), the first sections beside it with
   their names on the picture; it opens like a drawer once a visit. A sale band (only from a real offer: the countdown only when the owner
   gave the offer an end and turned its countdown on); «اتسوق الأوضة»: the sections as ring slices, each with its picture and two or three
   of its pieces to add with a round «+»; the pieces in four columns with their true size; the gift cards when the shop sells them; what the
   shop really does (cash on delivery, made to order in X days, delivery days, returns) beside two pictures; the woods and materials the
   pieces are made of, as slices again. Nothing here states a fact the owner didn't write or the shop's data doesn't show. */
(() => {
const t = T.khashab = {
  id: "khashab",
  f: "family=Mirza:wght@400;500;600;700&family=Young+Serif&family=Noto+Sans+Arabic:wght@300;400;500;600&family=Figtree:wght@400;500;600",
  fd: ["Mirza,'Noto Sans Arabic',serif", "'Young Serif',Georgia,serif"],
  ft: ["'Noto Sans Arabic',Tahoma,sans-serif", "Figtree,'Noto Sans Arabic',Arial,sans-serif"],
  tk: {
    light: { bg: "#ebe7e0", bg2: "#e1dcd3", fg: "#2b2019", mut: "#61574e", line: "#d6cfc4", line2: "#b9ae9f", card: "#f4f1ec", ac: "#8e3b20", ok: "#3f6b45", sl: "#8e3b20", slf: "#f6efe6", dk: "#2b2019", dkf: "#efe7db", dkm: "#c7b9a7", rg: "#b58a63", hd: "#ebe7e0", hdf: "#2b2019", r: "14px", rl: "18px", rb: "999px" },
    dark: { bg: "#17120f", bg2: "#211a15", fg: "#eee6da", mut: "#b3a797", line: "#30271f", line2: "#4a3e33", card: "#251d17", ac: "#e3976e", ok: "#8fc79a", sl: "#6e2c17", slf: "#f8ece2", dk: "#0e0a08", dkf: "#ece3d6", dkm: "#b4a593", rg: "#8b6a4c", hd: "#17120f", hdf: "#eee6da", r: "14px", rl: "18px", rb: "999px" }
  },
  acMin: { light: 3.2, dark: 3.2 },
  sw: ["#8e3b20", "#ebe7e0", "#2b2019", "#b58a63"],
  usesSlides: true
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), Q = (s, r) => (r || document).querySelector(s), QA = (s, r) => [...(r || document).querySelectorAll(s)];
const has2 = v => !!(v && (Array.isArray(v) ? (v[0] || v[1]) : v));
const O = (k, d) => { const v = (LK().opts || {})["khashab." + k]; return v == null || v === "" || (Array.isArray(v) && !v.length) || (Array.isArray(v) && typeof v[0] !== "object" && !has2(v)) ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const X = p => p.x || {};
const arr = v => Array.isArray(v) ? v : v == null || v === "" ? [] : [v];
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const ll = (id, cls, h) => `<a class="${cls || ""}" href="${url("list", id)}" data-a="go:list:${id}">${h}</a>`;
const sv = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const nP = n => S.lang === "en" ? `${num(n)} ${n === 1 ? "piece" : "pieces"}` : n === 1 ? "قطعة واحدة" : n === 2 ? "قطعتين" : n <= 10 ? `${num(n)} قطع` : `${num(n)} قطعة`;
const nD = n => S.lang === "en" ? `${num(n)} ${n === 1 ? "day" : "days"}` : n === 1 ? "يوم واحد" : n === 2 ? "يومين" : n <= 10 ? `${num(n)} أيام` : `${num(n)} يوم`;
const digits = s => String(s == null ? "" : s).replace(/[٠-٩]/g, d => "٠١٢٣٤٥٦٧٨٩".indexOf(d)).replace(/٫/g, ".");
/* icons the engine doesn't have (line drawings like the rest) */
const IC = {
  rings: '<circle cx="12" cy="12" r="9"/><path d="M12 6.5a5.5 5.5 0 1 1-5.2 3.7"/><path d="M12 9.5a2.5 2.5 0 1 1-2.4 1.8"/>',
  ruler: '<path d="M3 16.5 16.5 3l4.5 4.5L7.5 21z"/><path d="m7 12.5 1.8 1.8M10 9.5l2.6 2.6M13 6.5l1.8 1.8"/>',
  saw: '<path d="M3 18 15 6l3 3L6 21H3z"/><path d="M15 6l2-2 3 3-2 2"/><path d="m6 15 1 1M8.5 12.5l1 1M11 10l1 1"/>',
  hammer: '<path d="M14 4h5l2 3-3 1-1.5-1.5L8 15"/><path d="m9.5 13.5-6 6 1.5 1.5 6-6"/>',
  box: '<path d="M3.5 7.5 12 3l8.5 4.5v9L12 21l-8.5-4.5z"/><path d="m3.5 7.5 8.5 4.5 8.5-4.5M12 12v9"/>',
  cash: '<rect x="2.5" y="6" width="19" height="12" rx="2"/><circle cx="12" cy="12" r="2.6"/><path d="M6 9.5v5M18 9.5v5"/>',
  wrench: '<path d="M14.5 6.5a4 4 0 0 0 5 5L12 19a2.1 2.1 0 0 1-3-3z"/><path d="M14.5 6.5 17 4l3 3-2.5 2.5"/>',
  sofa: '<path d="M4 11V8a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v3"/><path d="M2.5 13a2 2 0 0 1 4 0v2h11v-2a2 2 0 0 1 4 0v5h-19z"/><path d="M5 18v2M19 18v2"/>',
  card: '<rect x="2.5" y="5.5" width="19" height="13" rx="2.5"/><path d="M2.5 10h19M6 14.5h4"/>',
  grid2: '<rect x="4" y="4" width="7" height="16" rx="2"/><rect x="13" y="4" width="7" height="16" rx="2"/>',
  grid3: '<rect x="3" y="5" width="5" height="14" rx="1.5"/><rect x="9.5" y="5" width="5" height="14" rx="1.5"/><rect x="16" y="5" width="5" height="14" rx="1.5"/>',
  grid4: '<rect x="3" y="3" width="8" height="8" rx="2"/><rect x="13" y="3" width="8" height="8" rx="2"/><rect x="3" y="13" width="8" height="8" rx="2"/><rect x="13" y="13" width="8" height="8" rx="2"/>',
  filt: '<path d="M4 5h16l-6 7.5V19l-4 1.5v-8Z"/>',
  sort: '<path d="M7 4v16M3.5 16.5 7 20l3.5-3.5M17 20V4M13.5 7.5 17 4l3.5 3.5"/>',
  home: '<path d="M4 11 12 4l8 7v9H4z"/><path d="M10 20v-5h4v5"/>',
  cats: '<rect x="4" y="4" width="7" height="7" rx="2"/><rect x="13" y="4" width="7" height="7" rx="2"/><rect x="4" y="13" width="7" height="7" rx="2"/><rect x="13" y="13" width="7" height="7" rx="2"/>',
  mail: '<rect x="3.5" y="5.5" width="17" height="13" rx="2"/><path d="m4 6.5 8 6 8-6"/>',
  page: '<path d="M6 3h9l4 4v14H6z"/><path d="M15 3v4h4M9 12h7M9 16h7"/>',
  arrow: '<path d="M19 12H5M11 6l-6 6 6 6"/>'
};
const ic = (k, c) => IC[k] ? sv(IC[k], c) : ico(k, c);
const on = k => { const l = LK().sections || []; return !l.length || l.some(s => s.t === k && s.on !== false); };

/* ---- what the template knows: the size in cm, the woods and materials, made to order, assembly ---- */
const WOOD = [["beech", "زان", "Beech"], ["oak", "أرو", "Oak"], ["walnut", "جوز", "Walnut"], ["mahog", "ماهوجني", "Mahogany"], ["pine", "سويد", "Pine"], ["teak", "تيك", "Teak"], ["ply", "خشب كونتر", "Plywood"], ["mdf", "MDF", "MDF"], ["palm", "جريد", "Palm rib"], ["rattan", "خيزران وراتان", "Rattan & cane"], ["metal", "معدن", "Metal"], ["marble", "رخام", "Marble"], ["glass", "زجاج", "Glass"], ["fabric", "قماش", "Fabric"], ["leather", "جلد", "Leather"], ["clay", "فخار وسيراميك", "Clay & ceramic"]];
const ASM = [["inc", "التركيب علينا من غير فلوس زيادة", "Assembly included at no extra charge"], ["ready", "بيوصل متركّب", "Arrives assembled"], ["self", "بيتركب بسهولة، والعِدّة معاه", "Easy to assemble, tools included"]];
const woodOf = p => arr(X(p).wood).filter(k => WOOD.some(x => x[0] === k));
const woodN = k => { const x = WOOD.find(y => y[0] === k); return x ? _(x[1], x[2]) : ""; };
const asmOf = p => { const x = ASM.find(y => y[0] === X(p).asm); return x ? x : null; };
const cm = (p, k) => { const n = parseFloat(digits(norm(String(X(p)[k] == null ? "" : X(p)[k]))).replace(/[^\d.]/g, "")); return n > 0 && n < 2000 ? Math.round(n * 10) / 10 : 0; };
const daysOf = p => { const n = Math.round(+digits(X(p).days) || 0); return n > 0 && n < 366 ? n : 0; };
const seatsOf = p => { const n = Math.round(+digits(X(p).seats) || 0); return n > 0 && n < 40 ? n : 0; };
const kgOf = p => cm(p, "kg");
const DIML = [["w", "العرض", "Width"], ["d", "العمق", "Depth"], ["h", "الارتفاع", "Height"]];
/* the size the owner wrote: «180 × 90 × 75 سم» (width × depth × height) when all three are there, else what there is with its name */
const dimsT = p => { const v = DIML.map(x => [x, cm(p, x[0])]).filter(x => x[1]); if (!v.length) return ""; const u = _("سم", "cm"); if (v.length === 3) return `<span class="khdm" title="${_("العرض × العمق × الارتفاع", "Width × depth × height")}">${v.map(x => num(x[1])).join(" × ")} <small>${u}</small></span>`; return `<span class="khdm">${v.map(x => `${_(x[0][1], x[0][2])} ${num(x[1])}`).join(_("، ", ", "))} <small>${u}</small></span>`; };
const colI = p => p.o.findIndex(o => window.isColor(o));
const colsOf = p => { const i = colI(p); return i < 0 ? [] : p.o[i].v; };
const off = (p, v) => { const o = v ? v.old : p.old, x = v ? v.pr : p.pr; return o > x && o > 0 ? Math.round((o - x) / o * 100) : 0; };
const mnOf = p => Math.max(1, p.mn || 1);
const cap = (p, v) => { let c = Math.min(999, p.mx || (SH.order && SH.order.maxQty) || 20); if (v && v.st != null && p.om !== "order") c = Math.min(c, Math.max(0, v.st)); return c; };

/* ---- «بكدج» offers the bag completes (the server charges them; nothing here prices a set itself) ---- */
const packs = () => (window.OFFERS || []).filter(o => o.t === "pack" && o.r && +o.r.price > 0).map(o => { const ids = ((o.r.scope || {}).prods || []).map(String), l = ids.map(P).filter(Boolean); return { o, l, ok: ids.length >= 2 && l.length === ids.length && l.every(p => p.av && !p.ask.length) }; }).filter(x => x.ok);

/* ---- cards ---- */
const favN = () => Object.keys(S.fav || {}).filter(P).length;
const noPic = (p, big) => `<span class="khno${big ? " big" : ""}" aria-hidden="true">${ic("rings")}<small>${esc(_(SH.name))}</small></span>`;
const heart = (p, c) => `<button class="${c || "ic khfv"}" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Wish list")}: ${esc(pnt(p))}">${ico("heart")}</button>`;
const ownL = p => { const o = p.of && (window.OFFERS || []).find(x => x.i === p.of); return !!(o && o.lk && _(o.lk.badge || ["", ""])); };
const flag = (p, v) => { const b = badge(p), k = off(p, v); return p.av && k && !ownL(p) ? `<em class="bdg khpc">-${num(k)}%</em>` : b; };
const rateL = p => window.gh(p, q => `<span class="khrw">${stars(q.rt)}<small>(${num(q.rv)})</small></span>`);
const cardIm = p => { const s = sel(p), ci = colI(p), x = ci >= 0 && s[ci] ? window.imOf(p, s) : p.im[0], two = p.im[1] && (!x || p.im[1].p !== x.p) ? p.im[1] : null; return x ? `${im(x, "", "", "(min-width:1200px) 300px, (min-width:700px) 30vw, 46vw")}${two && !(ci >= 0 && s[ci]) ? im(two, "", "kh2", "(min-width:1200px) 300px, 30vw") : ""}` : noPic(p); };
const dots = p => { const ci = colI(p); if (ci < 0) return ""; const g = p.o[ci], s = sel(p), L = g.v.filter(v => v[2]); if (L.length < 2) return ""; return `<div class="khdt" role="group" aria-label="${E(g.n)}">${L.slice(0, 6).map(v => { const vi = g.v.indexOf(v); return `<button data-a="khcol:${p.id}:${ci}:${vi}" aria-pressed="${s[ci] === v[0]}" aria-label="${E(v)}" style="--c:${esc(v[2])}"${window.canVal(p, ci, v[0]) ? "" : ' class="no"'}></button>`; }).join("")}${L.length > 6 ? `<small>+${num(L.length - 6)}</small>` : ""}</div>`; };
const needsPick = p => (p.o.length && !sel(p).every(Boolean)) || p.ask.length;
const addB = p => p.av && !CATL ? `<button class="khadd" data-a="khadd:${p.id}" aria-label="${needsPick(p) ? _("اختار وضيف", "Choose & add") : _("أضف إلى السلة", "Add to bag")}: ${esc(pnt(p))}">${ico("plus")}<span>${needsPick(p) ? _("اختار وضيف", "Choose & add") : _("أضف", "Add")}</span></button>` : "";
const subL = p => { const d = dimsT(p); if (d) return `<p class="khsub">${ic("ruler")}${d}</p>`; const w = woodOf(p); return w.length ? `<p class="khsub">${ic("rings")}<span>${w.slice(0, 2).map(woodN).join(_("، ", ", "))}</span></p>` : ""; };
const card = p => `<article class="khc${p.av ? "" : " out"}" data-p="${p.id}"><div class="khp"><a class="khim" ${lnk(p)} tabindex="-1" aria-hidden="true">${cardIm(p)}</a>${heart(p)}${flag(p, null)}${addB(p)}</div><div class="khi"><div class="khnr"><h3><a ${lnk(p)}>${pn(p)}</a></h3><p class="khpz">${pr(p)}</p></div>${subL(p)}${dots(p)}${rateL(p)}</div></article>`;
const grid = (l, g) => `<div class="khg" data-g="${g || ""}">${l.map(p => card(p)).join("")}</div>`;
const rail = (k, l, f) => l.length ? `<div class="khrl"><button class="ic khaw p" data-a="khrl:-1" aria-label="${_("اللي قبله", "Previous")}">${ico("back", "fl")}</button><div class="khrt" data-k="${k}">${l.map(f || (p => card(p))).join("")}</div><button class="ic khaw n" data-a="khrl:1" aria-label="${_("اللي بعده", "Next")}">${ico("next", "fl")}</button></div>` : "";
const head = (ti, more, sub0, id) => `<div class="khsh"><div class="khst"><h2${id ? ` id="${id}"` : ""}>${ti}</h2>${sub0 ? `<p>${sub0}</p>` : ""}</div>${more ? `<a class="khmr" ${more}>${_("شوف الكل", "See all")}</a>` : ""}</div>`;
const crumb = l => `<nav class="crk khcr" aria-label="${_("مسار الصفحة", "Breadcrumb")}"><a href="${url("home")}" data-a="go:home">${_("الرئيسية", "Home")}</a>${l.map(x => ` <i>/</i> ${x}`).join("")}</nav>`;
const band = (ti, crumbs, sub0) => `<div class="khband"><div class="khw">${crumbs}<h1>${ti}</h1>${sub0 ? `<p>${sub0}</p>` : ""}</div></div>`;
/* a slice of a log: the picture in the middle, its rings around it (the active one's rings darker) */
const slice = (pic, cls) => `<span class="khsl ${cls || ""}" aria-hidden="true"><span class="khslr"></span><span class="khsli">${pic ? im(pic, "", "", "120px") : ic("rings")}</span></span>`;

/* ---- the header: the name at the start, the menu beside it, the icons at the end ---- */
const navL = () => { const l = menuItems(); return `<nav class="khnav" aria-label="${_("القايمة", "Menu")}" data-k="nav">${l.some(x => x.t === "home") ? "" : `<a href="${url("home")}" data-a="go:home"${S.view === "home" ? ' aria-current="page"' : ""}>${_("الرئيسية", "Home")}</a>`}${l.map(x => mLink(x, x.cat && S.view === "list" && (S.arg === x.cat.id || (CATS[S.arg] && CATS[S.arg].p === x.cat.id)) ? 'aria-current="page"' : "")).join("")}${sale().length && !l.some(x => x.t === "offers") ? `<a class="khnsl" href="${url("list", "sale")}" data-a="go:list:sale"${S.view === "list" && S.arg === "sale" ? ' aria-current="page"' : ""}>${_("العروض", "Offers")}</a>` : ""}</nav>`; };

/* ---- the home ---- */
const cats0 = () => t.cats.filter(k => window.inCat(k.id).length);
const catPic = k => k.im || (window.inCat(k.id).find(p => p.im[0]) || { im: [] }).im[0];
const slideCat = x => { const m0 = /^\/c\/([^/?#]+)/.exec(x.link || ""); return m0 ? t.cats.find(k => k.s === decodeURIComponent(m0[1])) : null; };
/* the hero: the title big at the start, the owner's line and button at the end; under them the owner's picture wide (the slides take
   turns in it) and the first sections as tall pictures with their names on them */
/* the section cards show the room (its cover) when the owner gave one, else the section picture */
const heroCards = L => { const skip = new Set(L.map(slideCat).filter(Boolean).map(k => k.id)); return O("cards", true) === false ? [] : cats0().filter(k => !skip.has(k.id) && catPic(k)).slice(0, 3); };
const slideH = (x, i, n) => { const lk = x.link ? link(x.link) : `href="${url("list", "all")}" data-a="go:list:all"`, k = slideCat(x), ti = _(x.title), [a, b] = ti.split(/\n+/); const btn = E(has2(x.btn) ? x.btn : ["اتسوّق دلوقتي", "Shop now"]);
  return `<div class="hs-s${i ? "" : " on"}" role="group" aria-roledescription="slide"${n > 1 ? ` aria-label="${i + 1} / ${n}"` : ""}><div class="khht">${ti ? `<b class="kht1">${esc(a)}${b ? `<span>${esc(b)}</span>` : ""}</b>` : `<b class="kht1">${esc(_(SH.name))}</b>`}</div><div class="khhx">${has2(x.text) ? `<p>${E(x.text)}</p>` : ""}<a class="cta khcta" ${lk}>${btn}</a></div><a class="khhp" ${lk} tabindex="-1" aria-hidden="true">${x.img ? `<picture>${x.imgM ? `<source media="(max-width:699px)" srcset="${SH.img}${esc(x.imgM)}">` : ""}<img src="${SH.img}${esc(x.img)}" alt="" style="object-position:${+x.x || 50}% ${+x.y || 50}%"${i ? ' loading="lazy"' : ' fetchpriority="high"'} decoding="async"></picture>` : x.pic ? im(x.pic, "", "", "(min-width:1000px) 50vw, 100vw") : noPic({ id: 0 }, 1)}${k ? `<b class="khrn">${E(k.n)}</b>` : ""}<span class="khpill">${btn}${ic("arrow")}</span></a></div>`; };
const rcard = k => `<a class="khrc" href="${url("list", k.id)}" data-a="go:list:${k.id}"><span class="khri">${im(k.cv || catPic(k), "", "", "(min-width:1000px) 260px, 44vw")}</span><b class="khrn">${E(k.n)}</b><span class="khpill">${_("تسوق", "Shop")}${ic("arrow")}</span></a>`;
let OPENED = 0;
const hero = () => {
  const L = (typeof window.slides === "function" ? window.slides() : []).filter(x => x.img || has2(x.title));
  if (!L.length) { const k = cats0().find(catPic); L.push({ img: "", title: [_(SH.name), _(SH.name)], text: ["", ""], btn: ["", ""], link: "", x: 50, y: 50 }); if (k) L[0].pic = catPic(k); }
  const C0 = heroCards(L), n = L.length;
  return `<section class="khhero hs n${C0.length}${OPENED || still() ? "" : " shut"}" aria-roledescription="carousel" aria-label="${_("أول الصفحة", "Highlights")}"><h1 class="sr">${esc(_(SH.name))}</h1><div class="khw khhg">${L.map((x, i) => slideH(x, i, n)).join("")}${C0.length ? `<div class="khhc" data-k="hcards">${C0.map(rcard).join("")}</div>` : ""}${n > 1 ? `<div class="khdots">${L.map((x, i) => `<button data-hs-to="${i}" aria-label="${i + 1}"><i></i></button>`).join("")}</div>` : ""}</div></section>`;
};
/* the sale band: a running offer (its own words if it has them), its products' real discount, the countdown only from the end the owner set
   with its countdown on; or the pieces that carry an old price, with no clock. Hidden when nothing is on sale. */
const saleData = () => {
  if (O("sale", true) === false) return null; const now = Date.now() / 1000, L = (window.OFFERS || []).filter(o => ["auto", "bxgy", "qty", "pack"].includes(o.t));
  const best = L.map(o => ({ o, l: t.P.filter(p => p.av && p.of === o.i), timed: !!(o.cd && o.u > now) })).filter(x => x.timed || x.l.length).sort((a, b) => (b.timed - a.timed) || (b.l.length - a.l.length))[0];
  const sl = sale().filter(p => p.av); if (!best && !sl.length) return null;
  const l = best && best.l.length ? best.l : sl, pc = Math.max(0, ...l.map(p => off(p, null)));
  return { o: best ? best.o : null, timed: best && best.timed, l, pc };
};
const cdBox = u => { const W0 = [["d", "يوم", "days"], ["h", "ساعة", "hours"], ["m", "دقيقة", "min"], ["s", "ثانية", "sec"]]; return `<div class="khcd" data-u="${u}" role="timer" aria-label="${_("فاضل على نهاية العرض", "Time left in the offer")}">${W0.map(x => `<span><b data-k="${x[0]}">00</b><small>${_(x[1], x[2])}</small></span>`).join("")}</div>`; };
const saleSec0 = () => { const d = saleData(); if (!d) return ""; const o = d.o, lk = o && o.lk || {}, own = tx2(O("saleT", "")), ti = own || (o && _(lk.title || ["", ""])) || (o ? _(o.n) : _("عليها خصم دلوقتي", "On sale now"));
  const txt = o && _(lk.text || ["", ""]) ? E(lk.text) : d.pc && d.l.length ? _(`خصم لحد ${num(d.pc)}% على ${nP(d.l.length)}.`, `Up to ${num(d.pc)}% off ${nP(d.l.length)}.`) : o ? E(o.n) : "";
  const pic = O("saleI", "") || (o && lk.img) || (d.l.find(p => p.im[1]) || {}).im && d.l.find(p => p.im[1]).im[1] || (d.l.find(p => p.im[0]) || { im: [] }).im[0];
  return `<section class="khsale" aria-labelledby="khsah"><div class="khsab"><h2 id="khsah">${esc(ti)}</h2>${d.timed ? `<p class="khsae">${_("العرض بيخلص بعد", "The offer ends in")}</p>${cdBox(o.u)}` : ""}${txt ? `<p class="khsat">${txt}</p>` : ""}<a class="khsab0" href="${url("list", "sale")}" data-a="go:list:sale">${_("شوف العروض", "See the offers")}</a></div>${pic ? `<div class="khsap">${im(pic, "", "", "(min-width:900px) 50vw, 100vw")}</div>` : ""}</section>`; };
/* «اتسوق الأوضة»: the sections as slices of a log; the picked one's picture beside two or three of its pieces with a round «+» */
const roomL = () => cats0().filter(k => window.inCat(k.id).some(p => p.av)).slice(0, 6);
const roomPicks = k => { const L = window.inCat(k.id).filter(p => p.av); return [...new Set([...L.filter(p => p.ft), ...L.slice().sort((a, b) => b.sd - a.sd || b.t - a.t)])].slice(0, 3); };
const roomPanel = k => { const L = roomPicks(k), pic = k.cv || catPic(k), d = _(k.d || ["", ""]); return `<div class="khrp" id="khrp" role="tabpanel" aria-labelledby="khrt-${k.id}"><a class="khrpi" href="${url("list", k.id)}" data-a="go:list:${k.id}" tabindex="-1" aria-hidden="true">${pic ? im(pic, "", "", "(min-width:900px) 58vw, 100vw") : noPic({}, 1)}</a><div class="khrpc"><h3>${E(k.n)}</h3>${d ? `<p>${esc(d)}</p>` : `<p>${nP(window.inCat(k.id).length)}</p>`}<ul>${L.map(p => `<li><a class="khrpt" ${lnk(p)} tabindex="-1" aria-hidden="true">${p.im[0] ? im(p.im[0], "", "", "72px") : noPic(p)}</a><span class="khrpn"><a ${lnk(p)}>${pn(p)}</a><span>${pr(p)}</span></span>${p.av && !CATL ? `<button class="khplus" data-a="khadd:${p.id}" aria-label="${needsPick(p) ? _("اختار وضيف", "Choose & add") : _("أضف إلى السلة", "Add to bag")}: ${esc(pnt(p))}">${ico("plus")}</button>` : ""}</li>`).join("")}</ul><a class="khmr" href="${url("list", k.id)}" data-a="go:list:${k.id}">${_(`كل ${esc(_(k.n))}`, `All of ${esc(_(k.n))}`)}</a></div></div>`; };
const roomsSec = () => { if (O("rooms", true) === false) return ""; const L = roomL(); if (L.length < 2) return ""; if (!L.some(k => k.id === S.ui.khRoom)) S.ui.khRoom = L[0].id; const k = L.find(x => x.id === S.ui.khRoom);
  return `<section class="khw khsec khrooms" aria-labelledby="khroh"><div class="khroh"><h2 id="khroh">${esc(_(O("roomT", ["اتسوق الأوضة", "Shop the room"])))}</h2></div><div class="khrtl" role="tablist" data-k="rooms">${L.map(x => `<button role="tab" id="khrt-${x.id}" data-a="khroom:${x.id}" aria-selected="${x.id === k.id}" aria-controls="khrp">${slice(catPic(x), x.id === k.id ? "on" : "")}<b>${E(x.n)}</b></button>`).join("")}</div>${roomPanel(k)}</section>`; };
/* the pieces in four columns: the owner's featured ones first, then the newest */
const newL = () => { const f = t.P.filter(p => p.av && p.ft), n = window.newest ? window.newest(16) : t.P; return [...new Set([...f, ...n.filter(p => p.av)])].slice(0, 8); };
const newSec = () => { const l = newL(); return l.length > 1 ? `<section class="khw khsec khnew">${head(esc(_(O("rowT", ["وصل جديد", "New in"]))), `href="${url("list", "all")}" data-a="khnewall"`)}${grid(l)}</section>` : ""; };
const bestSec = () => { if (!on("best")) return ""; const l = window.best(12).filter(p => p.av && p.sd > 0).slice(0, 10); return l.length > 2 ? `<section class="khw khsec">${head(_("الأكتر طلبًا", "Most ordered"), `href="${url("list", "all")}" data-a="khbestall"`)}${rail("rbest", l)}</section>` : ""; };
const saleRow = () => { if (!on("sale")) return ""; const l = sale().filter(p => p.av).slice(0, 12); return l.length > 1 ? `<section class="khw khsec">${head(_("عليها خصم", "On sale"), `href="${url("list", "sale")}" data-a="go:list:sale"`)}${rail("rsale", l)}</section>` : ""; };
const seenSec = () => { const l = window.seenP().filter(p => p.av).slice(0, 10); return l.length > 2 ? `<section class="khw khsec">${head(_("شفتهم قبل كده", "Recently viewed"))}${rail("rseen", l)}</section>` : ""; };
/* the gift cards, only when the shop sells them (the engine's «كروت هدايا» page) */
const giftSec = () => { const g = SH.rw && SH.rw.gc; if (!g || O("gift", true) === false || CATL) return ""; const a = (g.amounts || []).map(Number).filter(x => x > 0); if (!a.length) return ""; const hi = a[a.length - 1], lo = a.length > 1 ? a[Math.max(0, a.length - 2)] : 0;
  const cardH = (v, c) => `<span class="khgc ${c}"><small>${_("كارت هدية", "Gift card")}</small><b>${mt(v)}</b><i>${esc(_(SH.name))}</i></span>`;
  return `<section class="khgift" aria-labelledby="khgih"><div class="khw khgiw"><div class="khgis">${lo ? cardH(lo, "b") : ""}${cardH(hi, "a")}</div><div class="khgit"><h2 id="khgih">${_("كارت هدية للبيت الجديد", "A gift card for a new home")}</h2><p>${_(`يختار بيه اللي عايزه من ${esc(_(SH.name))}. الكروت من ${mt(a[0])}${a.length > 1 ? ` لـ ${mt(hi)}` : ""}.`, `They choose what they like from ${esc(_(SH.name))}. Cards from ${mt(a[0])}${a.length > 1 ? ` to ${mt(hi)}` : ""}.`)}</p><a class="cta khcta" href="${url("gift")}" data-a="go:gift">${ic("card")} ${_("اشتري كارت هدية", "Buy a gift card")}</a></div></div></section>`; };
/* what the shop really does, beside two pictures: cash on delivery, made to order (the days the owner wrote on his pieces), delivery days,
   returns, assembly; at least two of them or nothing */
const sureL = () => { const L = [], s = SH.ship || {}, dd = t.P.map(daysOf).filter(Boolean);
  if (!CATL && (!SH.pay || SH.pay.cod)) L.push(["cash", _("الدفع عند الاستلام", "Cash on delivery"), _("بتدفع لما القطعة توصل وتشوفها.", "You pay when the piece arrives and you see it."), "cod"]);
  if (dd.length) { const lo = Math.min(...dd), hi = Math.max(...dd); L.push(["saw", _("بيتصنع بالطلب", "Made to order"), lo === hi ? _(`القطع اللي بالطلب بتخلص في ${nD(lo)}.`, `Pieces made to order take ${nD(lo)}.`) : _(`من ${num(lo)} لـ ${nD(hi)} حسب القطعة، ومكتوبة في صفحتها.`, `${num(lo)} to ${nD(hi)} depending on the piece; each page says.`)]); }
  if (s.days && s.mode !== "ask") L.push(["truck", _("التوصيل لحد البيت", "Delivered to your door"), _(`في ${esc(digits(s.days))} يوم بعد ما الطلب يجهز.`, `In ${esc(digits(s.days))} days once the order is ready.`)]);
  else if (s.over > 0) L.push(["truck", _("التوصيل مجاني", "Free delivery"), _(`للطلبات من ${mt(s.over)}.`, `On orders from ${mt(s.over)}.`)]);
  if (t.P.some(p => X(p).asm === "inc")) L.push(["wrench", _("التركيب علينا", "We assemble it"), _("في القطع المكتوب عليها كده، من غير فلوس زيادة.", "On the pieces that say so, at no extra charge.")]);
  if (SH.returns > 0) L.push(["back", _(`استبدال في ${nD(SH.returns)}`, `Exchange within ${nD(SH.returns)}`), _("من يوم ما تستلم.", "From the day you receive it.")]);
  return L.slice(0, 4); };
const sureSec = () => { if (O("sure", true) === false) return ""; const L = sureL(); if (L.length < 2) return ""; const own = [O("sureI1", ""), O("sureI2", "")].filter(Boolean), pool = [...cats0().map(k => k.cv || k.im).filter(Boolean), ...t.P.map(p => p.im[0]).filter(Boolean)], pics = [...own, ...pool.slice(own.length ? 0 : 1)].slice(0, 2);
  const cod = L.find(x => x[3]), rest = L.filter(x => x !== cod);
  return `<section class="khw khsec khsure${pics.length ? "" : " nop"}" aria-labelledby="khsuh"><h2 id="khsuh" class="sr">${_("وانت بتشتري", "When you buy")}</h2>${pics[0] ? `<span class="khsu1">${im(pics[0], "", "", "(min-width:900px) 40vw, 100vw")}</span>` : ""}${pics[1] ? `<span class="khsu2">${im(pics[1], "", "", "(min-width:900px) 22vw, 50vw")}</span>` : ""}${cod ? `<div class="khcod">${ic(cod[0])}<b>${cod[1]}</b><small>${cod[2]}</small></div>` : ""}<ul class="khsuf n${rest.length}">${rest.map(x => `<li>${ic(x[0])}<b>${x[1]}</b><small>${x[2]}</small></li>`).join("")}</ul></section>`; };
/* the woods and materials the pieces are made of, as slices; a press shows those pieces */
const woodL = () => WOOD.map(x => ({ x, l: t.P.filter(p => woodOf(p).includes(x[0])) })).filter(o => o.l.length);
const woodSec = () => { if (O("woods", true) === false) return ""; const L = woodL(); if (L.length < 2) return ""; return `<section class="khw khsec khwoods" aria-labelledby="khwoh">${head(_("اتسوق بالخشب والخامة", "Shop by wood and material"), "", "", "khwoh")}<div class="khwl" data-k="woods">${L.map(o => { const pic = (o.l.find(p => p.im[0]) || { im: [] }).im[0]; return `<button class="khwd" data-a="khwood:${o.x[0]}">${slice(pic)}<b>${_(o.x[1], o.x[2])}</b><small>${nP(o.l.length)}</small></button>`; }).join("")}</div></section>`; };
const allBand = () => t.P.length ? `<section class="khw khsec">${head(_("كل القطع", "Everything"), t.P.length > 8 ? `href="${url("list", "all")}" data-a="khclr"` : "")}${grid(t.P.slice(0, 8))}</section>` : `<section class="khw khsec"><p class="mutp">${_("القطع لسه بتتجهّز.", "The pieces are on their way.")}</p></section>`;
const soc = () => { const so = SH.social || {}, l = [["fb", "sfb", "Facebook"], ["ig", "sig", "Instagram"], ["tt", "stt", "TikTok"], ["yt", "syt", "YouTube"], ["th", "sth", "Threads"]].filter(x => so[x[0]]); return l.length ? `<div class="khso0">${l.map(x => `<a class="ic" href="${esc(so[x[0]])}" target="_blank" rel="noopener" aria-label="${x[2]}">${ico(x[1])}</a>`).join("")}</div>` : ""; };
const newsForm = () => `<form class="khnf" data-s="news"><input type="tel" inputmode="tel" dir="ltr" autocomplete="tel" maxlength="20" placeholder="${_("رقم موبايلك", "Your mobile number")}" aria-label="${_("رقم الموبايل", "Mobile number")}"><button class="cta khcta">${ico("wa")} ${_("اشترك", "Subscribe")}</button><p class="err" role="alert"></p></form>`;

/* ---- the list: filters kept while the customer moves around; 2/3/4 a row ---- */
const F = { at: "", cs: [], wd: "", k: "", mk: 0, out: 0, lo: 0, hi: 0, so: "", pg: 1 };
const clrF = () => { F.cs = []; F.wd = F.k = ""; F.mk = F.out = 0; F.lo = F.hi = 0; F.pg = 1; };
const lbase = a => window.inCat(a || "all");
const fit = (l, skip) => { const subs = F.cs.length && skip !== "c" ? F.cs.map(c => new Set(window.inCat(c))) : null; return window.filt(l, { k: skip === "k" ? "" : F.k, lo: skip === "p" ? 0 : F.lo, hi: skip === "p" ? 0 : F.hi }).filter(p => (!subs || subs.some(z => z.has(p))) && (skip === "wd" || !F.wd || woodOf(p).includes(F.wd)) && (skip === "mk" || !F.mk || !daysOf(p)) && (!F.out || p.av)); };
const nF = () => [F.cs.length, F.wd, F.k, F.mk, F.out, F.lo, F.hi].filter(Boolean).length;
const rng = l => { let lo = Infinity, hi = 0; l.forEach(p => { lo = Math.min(lo, p.lo); hi = Math.max(hi, p.hi); }); return lo === Infinity ? [0, 0] : [Math.floor(lo / 10) * 10, Math.ceil(hi / 10) * 10]; };
const fold = (k, ti, body, open) => body ? `<details class="khfg" data-f="${k}"${(S.ui.khfo || {})[k] === false ? "" : open === false && !(S.ui.khfo || {})[k] ? "" : " open"}><summary data-a="khfold:${k}">${ti}${ico("down", "khdn")}</summary><div class="khfb0">${body}</div></details>` : "";
const chk = (a, pressed, label, n, dis) => `<button class="khck" data-a="${a}" aria-pressed="${!!pressed}"${dis ? " disabled" : ""}><i aria-hidden="true">${ico("check")}</i><span>${label}</span>${n != null ? `<small>${num(n)}</small>` : ""}</button>`;
const KA = []; const ki = v => { let i = KA.indexOf(v); if (i < 0) { KA.push(v); i = KA.length - 1; } return i; };
const filtH = a => {
  const B0 = lbase(a), k = CATS[a], subs = k ? k.sub.filter(s => window.inCat(s.id).length) : a === "all" || a === "sale" ? t.cats.filter(c => B0.some(p => p.cs.includes(c.id) || (CATS[p.c] && CATS[p.c].p === c.id))) : [];
  const Lc = fit(B0, "c"), [lo, hi] = rng(B0);
  let h = "";
  if (subs.length > 1) { const more = subs.length > 5 && !S.ui.khcm && !subs.slice(5).some(s => F.cs.includes(s.id)); h += fold("c", _("الأقسام", "Sections"), (more ? subs.slice(0, 5) : subs).map(s => { const z = new Set(window.inCat(s.id)), n = Lc.filter(p => z.has(p)).length; return chk("khfc:" + s.id, F.cs.includes(s.id), E(s.n), n, !n && !F.cs.includes(s.id)); }).join("") + (more ? `<button class="lk khsm" data-a="khcm">${_(`اعرض أكتر (${num(subs.length - 5)})`, `Show ${num(subs.length - 5)} more`)}</button>` : "")); }
  const wds = WOOD.map(x => ({ x, n: fit(B0, "wd").filter(p => woodOf(p).includes(x[0])).length })).filter(o => o.n || F.wd === o.x[0]); if (wds.length) h += fold("wd", _("الخشب والخامة", "Wood & material"), wds.map(o => chk("khfwd:" + o.x[0], F.wd === o.x[0], _(o.x[1], o.x[2]), o.n)).join(""));
  const kl = new Map(); fit(B0, "k").forEach(p => colsOf(p).forEach(v => { const e = kl.get(v[0]) || kl.set(v[0], { v, n: 0 }).get(v[0]); e.n++; }));
  if (kl.size > 1 || F.k) h += fold("k", _("اللون", "Colour"), `<div class="khfk">${[...kl.values()].map(o => `<button data-a="khfk:${ki(o.v[0])}" aria-pressed="${F.k === o.v[0]}" title="${E(o.v)}"><i style="--c:${esc(o.v[2] || "transparent")}"></i><span>${E(o.v)}</span></button>`).join("")}</div>`);
  const mk = B0.filter(p => daysOf(p)).length; if ((mk && mk < B0.length) || F.mk) h += fold("mk", _("التصنيع", "Making"), chk("khfmk", F.mk, _("من غير انتظار تصنيع", "No waiting to be made"), fit(B0, "mk").filter(p => !daysOf(p)).length));
  h += fold("av", _("التوفر", "Availability"), chk("khfout", F.out, _("المتوفر بس", "In stock only"), fit(B0, "").filter(p => p.av).length));
  if (hi > lo) h += fold("p", _("السعر", "Price"), `<div class="khrg" style="--a:${((F.lo || lo) - lo) / (hi - lo) * 100}%;--b:${((F.hi || hi) - lo) / (hi - lo) * 100}%"><i></i><input type="range" min="${lo}" max="${hi}" step="10" value="${F.lo || lo}" data-i="khpr:lo" data-c="khpc:lo" aria-label="${_("أقل سعر", "Lowest price")}"><input type="range" min="${lo}" max="${hi}" step="10" value="${F.hi || hi}" data-i="khpr:hi" data-c="khpc:hi" aria-label="${_("أعلى سعر", "Highest price")}"></div><p class="khpv0"><span>${_("من", "From")} <b id="khplo">${mt(F.lo || lo)}</b></span><span>${_("لـ", "To")} <b id="khphi">${mt(F.hi || hi)}</b></span></p>`);
  return h;
};
const PER = 12;
const pages = (n, pg, per) => { const c = Math.ceil(n / per); if (c < 2) return ""; const L = []; for (let i = 1; i <= c; i++) if (i === 1 || i === c || Math.abs(i - pg) <= 1) L.push(i); else if (L[L.length - 1] !== "…") L.push("…"); return `<nav class="khpg" aria-label="${_("الصفحات", "Pages")}"><button class="ic" data-a="khpg:${pg - 1}"${pg > 1 ? "" : " disabled"} aria-label="${_("الصفحة اللي قبلها", "Previous page")}">${ico("back", "fl")}</button>${L.map(i => i === "…" ? `<span>…</span>` : `<button data-a="khpg:${i}" aria-current="${i === pg}">${num(i)}</button>`).join("")}<button class="ic" data-a="khpg:${pg + 1}"${pg < c ? "" : " disabled"} aria-label="${_("الصفحة اللي بعدها", "Next page")}">${ico("next", "fl")}</button></nav>`; };
const chipsOn = () => { const L = []; F.cs.forEach(c => { if (CATS[c]) L.push([E(CATS[c].n), "khfc:" + c]); }); if (F.wd) L.push([woodN(F.wd), "khfwd:" + F.wd]); if (F.k) L.push([esc(F.k), "khfk:" + ki(F.k)]); if (F.mk) L.push([_("من غير انتظار تصنيع", "No waiting to be made"), "khfmk"]); if (F.out) L.push([_("المتوفر بس", "In stock only"), "khfout"]); if (F.lo || F.hi) L.push([`${mt(F.lo || rng(lbase(S.arg))[0])} – ${mt(F.hi || rng(lbase(S.arg))[1])}`, "khfp"]); return L.length ? `<div class="khch">${L.map(x => `<button data-a="${x[1]}">${x[0]} ${ico("x")}</button>`).join("")}<button class="lk" data-a="khclr0">${_("امسح الكل", "Clear all")}</button></div>` : ""; };
const dens = () => { const g = S.ui.khg || ""; return `<div class="khdv" role="group" aria-label="${_("طريقة العرض", "View")}">${[["2", "grid2"], ["3", "grid3"], ["4", "grid4"]].map(x => `<button class="ic khdg" data-a="khg:${x[0]}" aria-pressed="${g === x[0] || (!g && x[0] === "3")}" aria-label="${_(`${x[0]} في الصف`, `${x[0]} a row`)}">${ic(x[1])}</button>`).join("")}</div>`; };
const listIn = a => {
  const all = sortBy(fit(lbase(a)), F.so), n = all.length, c = Math.max(1, Math.ceil(n / PER)); if (F.pg > c) F.pg = c; const pg = F.pg, from = (pg - 1) * PER, l = all.slice(from, from + PER);
  return `<div class="khtl"><button class="khfo" data-a="khfil">${ic("filt")} ${_("فلترة", "Filter")}${nF() ? ` <b>${num(nF())}</b>` : ""}</button><p class="khct" aria-live="polite">${n ? nP(n) : _("مافيش نتايج", "No results")}</p>${dens()}<label class="khso">${ic("sort")}<span class="sr">${_("الترتيب", "Sort")}</span><select data-c="khso" aria-label="${_("الترتيب", "Sort")}">${SORTS.map(y => `<option value="${y[0]}"${F.so === y[0] ? " selected" : ""}>${_(y[1], y[2])}</option>`).join("")}</select>${ico("down", "khdn")}</label></div>${chipsOn()}${n ? grid(l, S.ui.khg || "") + pages(n, pg, PER) : `<div class="khemp">${ic("sofa", "khei")}<p>${_("مافيش قطع بالاختيارات دي.", "Nothing matches these choices.")}</p>${nF() ? `<button class="gho" data-a="khclr0">${_("امسح الاختيارات", "Clear the choices")}</button>` : ""}</div>`}`;
};
const filtSheet = () => `<div class="in khfsh">${filtH(S.arg) || `<p class="mutp">${_("مافيش فلاتر هنا.", "No filters here.")}</p>`}</div><div class="khffo"><button class="gho" data-a="khclr1"${nF() ? "" : " disabled"}>${_("امسح", "Clear")}</button><button class="cta khcta" data-a="close">${_(`اعرض النتايج (${num(fit(lbase(S.arg)).length)})`, `Show results (${num(fit(lbase(S.arg)).length)})`)}</button></div>`;

/* ---- a piece's page ---- */
const ui = p => S.ui.khP === p.id ? S.ui.kh0 : (S.ui.khP = p.id, S.ui.kh0 = { i: null, q: mnOf(p) });
const galL = p => p.im.filter(Boolean).slice(0, 12);
const galAt = p => { const u = ui(p), L = galL(p); if (u.i != null && L[u.i]) return u.i; const x = window.imOf(p, sel(p)), k = x ? L.findIndex(y => y.p === x.p) : -1; return k < 0 ? 0 : k; };
const vImg = p => { const ci = colI(p), s = sel(p); if (ci < 0 || !s[ci]) return null; const v = p.vs.find(x => x.vals[ci] === s[ci] && x.im); return v && !galL(p).some(y => y.p === v.im) ? { p: v.im, w: 1, h: 1, a: pnt(p) } : null; };
const gal = p => { const L = galL(p), vi = vImg(p), k = galAt(p), x = vi || L[k]; return `<div class="khga${L.length > 1 ? "" : " one"}">${x ? `<figure class="khgm"><button data-a="zoom:${p.id}:${Math.max(0, p.im.findIndex(y => y && y.p === x.p))}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(x, pnt(p), "", "(min-width:1000px) 50vw, 100vw")}</button>${flag(p, varOf(p, sel(p)))}${L.length > 1 ? `<button class="ic khgn p" data-a="khgn:-1" aria-label="${_("الصورة اللي قبلها", "Previous picture")}">${ico("back", "fl")}</button><button class="ic khgn n" data-a="khgn:1" aria-label="${_("الصورة اللي بعدها", "Next picture")}">${ico("next", "fl")}</button>` : ""}</figure>` : `<figure class="khgm">${noPic(p, 1)}${flag(p, null)}</figure>`}${L.length > 1 ? `<div class="khthm" data-k="khthm">${L.map((y, j) => `<button data-a="khgi:${j}" aria-pressed="${!vi && j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(y, "", "", "100px")}</button>`).join("")}</div>` : ""}</div>`; };
/* the size as a drawing: the front (width × height) and the side (depth × height) to the same scale, with the owner's numbers */
const drawing = p => { const w = cm(p, "w"), d = cm(p, "d"), h = cm(p, "h"); if (!w || !h) return ""; const u = _("سم", "cm"), dd = d || 0, k = 150 / Math.max(w + dd, h * 1.15), W0 = w * k, D0 = dd * k, H0 = h * k, gap = dd ? 26 : 0, VW = W0 + D0 + gap + 60, VH = H0 + 54, x0 = 30, y0 = 14;
  const fr = S.lang === "en" ? x0 : VW - x0 - W0, sd = S.lang === "en" ? x0 + W0 + gap : x0;   /* the front at the start of the line, the side after it */
  return `<figure class="khdraw"><svg viewBox="0 0 ${VW.toFixed(1)} ${VH.toFixed(1)}" role="img" aria-label="${_(`العرض ${num(w)}، ${dd ? `العمق ${num(dd)}، ` : ""}الارتفاع ${num(h)} ${u}`, `Width ${num(w)}, ${dd ? `depth ${num(dd)}, ` : ""}height ${num(h)} ${u}`)}"><rect class="b" x="${fr.toFixed(1)}" y="${y0}" width="${W0.toFixed(1)}" height="${H0.toFixed(1)}" rx="3"/>${dd ? `<rect class="b s" x="${sd.toFixed(1)}" y="${y0}" width="${D0.toFixed(1)}" height="${H0.toFixed(1)}" rx="3"/>` : ""}<path class="m" d="M${fr.toFixed(1)} ${(y0 + H0 + 14).toFixed(1)}h${W0.toFixed(1)}M${fr.toFixed(1)} ${(y0 + H0 + 9).toFixed(1)}v10M${(fr + W0).toFixed(1)} ${(y0 + H0 + 9).toFixed(1)}v10"/><text x="${(fr + W0 / 2).toFixed(1)}" y="${(y0 + H0 + 32).toFixed(1)}">${num(w)}</text>${dd ? `<path class="m" d="M${sd.toFixed(1)} ${(y0 + H0 + 14).toFixed(1)}h${D0.toFixed(1)}M${sd.toFixed(1)} ${(y0 + H0 + 9).toFixed(1)}v10M${(sd + D0).toFixed(1)} ${(y0 + H0 + 9).toFixed(1)}v10"/><text x="${(sd + D0 / 2).toFixed(1)}" y="${(y0 + H0 + 32).toFixed(1)}">${num(dd)}</text>` : ""}<path class="m" d="M${(S.lang === "en" ? fr - 14 : fr + W0 + 14).toFixed(1)} ${y0}v${H0.toFixed(1)}M${(S.lang === "en" ? fr - 19 : fr + W0 + 9).toFixed(1)} ${y0}h10M${(S.lang === "en" ? fr - 19 : fr + W0 + 9).toFixed(1)} ${(y0 + H0).toFixed(1)}h10"/><text class="v" x="${(S.lang === "en" ? fr - 20 : fr + W0 + 22).toFixed(1)}" y="${(y0 + H0 / 2 + 4).toFixed(1)}">${num(h)}</text></svg><figcaption><span><i class="f"></i>${_("من قدّام", "Front")}: ${_("العرض", "width")} × ${_("الارتفاع", "height")}</span>${dd ? `<span><i class="s"></i>${_("من الجنب", "Side")}: ${_("العمق", "depth")}</span>` : ""}<span>${_("كل الأرقام بالسنتيمتر", "All in centimetres")}</span></figcaption></figure>`; };
const madeL = p => { const n = daysOf(p), a = asmOf(p), L = []; if (n) L.push(`<li>${ic("saw")}<span>${_(`بيتصنع بالطلب في ${nD(n)}`, `Made to order in ${nD(n)}`)}</span></li>`); if (a) L.push(`<li>${ic(a[0] === "inc" ? "wrench" : "box")}<span>${_(a[1], a[2])}</span></li>`); const s = seatsOf(p); if (s) L.push(`<li>${ic("sofa")}<span>${_(`بيقعد عليه ${num(s)}`, `Seats ${num(s)}`)}</span></li>`); return L.length ? `<ul class="khmade">${L.join("")}</ul>` : ""; };
const facts = p => { const x = X(p), L = [], k = CATS[p.c]; if (k) L.push([_("القسم", "Section"), E(k.n)]); DIML.forEach(y => { const v = cm(p, y[0]); if (v) L.push([_(y[1], y[2]), `${num(v)} ${_("سم", "cm")}`]); }); if (kgOf(p)) L.push([_("الوزن", "Weight"), `${num(kgOf(p))} ${_("كجم", "kg")}`]); if (woodOf(p).length) L.push([_("الخشب والخامة", "Wood & material"), woodOf(p).map(woodN).join(_("، ", ", "))]); if (has2(x.fin)) L.push([_("اللون والتشطيب", "Colour & finish"), esc(tx2(x.fin))]); if (seatsOf(p)) L.push([_("بيقعد عليه", "Seats"), num(seatsOf(p))]); if (daysOf(p)) L.push([_("التصنيع", "Making"), _(`بالطلب في ${nD(daysOf(p))}`, `To order, ${nD(daysOf(p))}`)]); if (asmOf(p)) L.push([_("التركيب", "Assembly"), _(asmOf(p)[1], asmOf(p)[2])]); if (has2(x.warr)) L.push([_("الضمان", "Warranty"), esc(tx2(x.warr))]); return L; };
const relL = p => { const own = p.rel.map(P).filter(x => x && x.av && x !== p); if (own.length) return own.slice(0, 12); const z = new Set(window.inCat(p.top || p.c)); return t.P.filter(x => x !== p && x.av && z.has(x)).sort((a, b) => b.sd - a.sd).slice(0, 12); };
const totH = p => { const u = ui(p), v = varOf(p, sel(p)), base = v ? v.pr : p.pr, had = C().filter(l => l.id === p.id).reduce((s, l) => s + l.q, 0); return `<p class="khpt0"><span>${num(u.q)} × ${m(base)}</span><b>${m(base * u.q)}</b></p>${had ? `<p class="khhad">${_(`في سلتك ${num(had)} منها`, `${num(had)} already in your bag`)}</p>` : ""}`; };
const qtyBox = p => { const u = ui(p); return `<div class="khqx"><label for="khpq">${_("الكمية", "Quantity")}</label><div class="khqxr"><span class="khqs"><button class="ic" data-a="khq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><input id="khpq" type="text" inputmode="numeric" dir="ltr" maxlength="3" autocomplete="off" value="${u.q}" data-i="khpq" data-c="khpqc" aria-label="${_("الكمية", "Quantity")}"><button class="ic" data-a="khq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><div id="khpt" aria-live="polite">${totH(p)}</div></div></div>`; };
const tabs = p => { const k = S.ui.khtab || "d", f = facts(p), d = descr(p), sp = specs(p), x = X(p), care = has2(x.care); const T0 = [["d", _("الوصف", "Description")], ...(f.length || sp || care ? [["s", _("المقاسات والخامة", "Size & materials")]] : []), ["r", _("التقييمات", "Reviews") + (p.rv ? ` (${num(p.rv)})` : "")]], cur0 = T0.some(y => y[0] === k) ? k : "d";
  const panel = (id, body) => `<div class="khtp" role="tabpanel" id="khtp-${id}" aria-labelledby="khtb-${id}"${cur0 === id ? "" : " hidden"}>${body}</div>`;
  return `<section class="khw khtabs"><div class="khtbh" role="tablist">${T0.map(y => `<button role="tab" id="khtb-${y[0]}" data-a="khtab:${y[0]}" aria-selected="${y[0] === cur0}" aria-controls="khtp-${y[0]}">${y[1]}</button>`).join("")}</div>${panel("d", d || (p.full ? `<p class="mutp">${_("مافيش وصف لسه.", "No description yet.")}</p>` : `<div class="khsk0" aria-hidden="true"><i></i><i></i><i></i></div>`))}${f.length || sp || care ? panel("s", `${f.length ? `<table class="tbl khfx0"><tbody>${f.map(y => `<tr><th>${y[0]}</th><td>${y[1]}</td></tr>`).join("")}</tbody></table>` : ""}${care ? `<p class="khcr0">${ic("rings")}<span><b>${_("العناية بيها", "Care")}</b>${esc(tx2(x.care))}</span></p>` : ""}${sp}`) : ""}${panel("r", revBox(p) || `<p class="mutp">${_("لسه مفيش تقييمات للقطعة دي.", "No reviews for this piece yet.")}</p>`)}</section>`; };
const bbT = p => { const v = varOf(p, sel(p)); return `${m((v ? v.pr : p.pr) * ui(p).q)}<small>${num(ui(p).q)} × ${pn(p)}</small>`; };
const buyBar = p => p.av && !CATL ? `<div class="khbb" id="khbb"><p id="khbbt">${bbT(p)}</p><button class="cta khcta" data-a="khbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : "";
const pdp = p => {
  const s = sel(p), v = varOf(p, s), k = CATS[p.c], up = k && k.p && CATS[k.p], st = stockLine(p, v), d0 = _(p.d) ? String(_(p.d)).split("\n")[0] : "", pc = off(p, v), w = woodOf(p);
  const status = !p.av ? `<p class="khav0 no">${_("خلصت الكمية دلوقتي", "Sold out now")}</p>` : st || "";
  return `<div class="khw">${crumb([...(up ? [ll(up.id, "", E(up.n))] : []), ...(k ? [ll(k.id, "", E(k.n))] : []), `<b>${pn(p)}</b>`])}</div><div class="khw khpd"><div class="khpv">${gal(p)}</div><div class="khpb">${k ? ll(k.id, "khkl", E(k.n)) : ""}<h1 class="khpn">${pn(p)}</h1>${p.rv ? `<button class="khrw lk" data-a="khtab:r:1">${stars(p.rt)}<small>${_(`${num(p.rv)} تقييم`, `${num(p.rv)} reviews`)}</small></button>` : ""}<div class="khprl">${pr(p, s)}${pc ? `<b class="khof">-${num(pc)}%</b>` : ""}</div>${cd(p.u)}${w.length ? `<ul class="khwc">${w.map(x => `<li>${ic("rings")}${woodN(x)}</li>`).join("")}</ul>` : ""}${drawing(p)}${madeL(p)}${status}${d0 ? `<p class="khsd0">${esc(d0.slice(0, 240))}</p>` : ""}${optsUI(p)}${p.av && !CATL ? `${qtyBox(p)}<div class="khbuy"><button class="cta khcta" data-a="khbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button>${heart(p, "ic khsq")}</div><button class="gho w khnow" data-a="khnow:${p.id}">${_("اطلب دلوقتي", "Order now")}</button>` : ""}${waBuy(p)}${promise()}<div class="khshr"><span>${_("شارك", "Share")}:</span>${share(p)}<button class="lk" data-a="ask:${p.id}">${ico("chat")} ${_("اسأل عن القطعة", "Ask about it")}</button></div></div></div>${tabs(p)}${(() => { const r = relL(p); return r.length ? `<section class="khw khsec">${head(_("يليق معاها", "Goes well with it"))}${rail("rrel", r)}</section>` : ""; })()}${buyBar(p)}`;
};
const pdpFix = p => { const e = $("khpt"); if (e) e.innerHTML = totH(p); const b = $("khbbt"); if (b) b.innerHTML = bbT(p); };
const setQ = (p, n, typed) => { const u = ui(p), v = varOf(p, sel(p)), c = cap(p, v); n = Math.floor(+digits(n) || 0); if (n > c) { n = c; toast(_(`أقصى كمية ${num(c)}`, `Most you can order: ${num(c)}`)); } u.q = Math.max(mnOf(p), n); if (!typed) { const i = $("khpq"); if (i) i.value = u.q; } if (sheetOpen()) RS(); else pdpFix(p); };

/* ---- the bag: how long the pieces made to order take, what completes a «بكدج», the totals from the server ---- */
const govSel = () => { const G = window.GEO_ ? window.GEO_() : null; return `<label class="fl khgv">${_("الشحن لـ", "Deliver to")}<select data-c="khgov" aria-label="${_("المحافظة", "Governorate")}"><option value="">${_("اختار المحافظة", "Choose the governorate")}</option>${(G || []).map(x => { const z = (SH.ship.zones || []).find(y => y.g === x.id); return `<option value="${x.id}"${+S.co.gov === x.id ? " selected" : ""}${z && z.off ? " disabled" : ""}>${E(x.n)}${z && z.off ? _(" (مابنوصّلش)", " (no delivery)") : ""}</option>`; }).join("")}</select></label>`; };
const cpnBox = () => { const b = bill(); return `<div class="khcp"><label for="cp">${_("معاك كود خصم؟", "Have a coupon?")}</label><div class="khcpf"><input id="cp" value="${esc(S.cpn || "")}" placeholder="${_("الكود", "The code")}" autocomplete="off"${b.cpn ? " readonly" : ""}><button class="gho" data-a="cpn">${b.cpn ? _("شيل الكود", "Remove") : _("طبّق", "Apply")}</button></div>${S.qErr && S.cpn && !b.cpn ? `<p class="err">${esc(said(S.qErr))}</p>` : ""}</div>`; };
const makeHint = L => { const dd = L.map(l => P(l.id)).filter(Boolean).map(daysOf).filter(Boolean); return dd.length ? `<p class="khmk">${ic("saw")}<span>${_(`في سلتك قطع بتتصنع بالطلب: الطلب بيجهز في حوالي ${nD(Math.max(...dd))}، وبعدها التوصيل.`, `Your bag has pieces made to order: the order is ready in about ${nD(Math.max(...dd))}, then delivery.`)}</span></p>` : ""; };
const packHint = L => { const ids = new Set(L.map(l => String(l.id))); return packs().map(x => { const inn = x.l.filter(p => ids.has(p.id)), miss = x.l.filter(p => !ids.has(p.id)); if (!inn.length) return ""; if (!miss.length) return `<p class="khph ok">${ic("box")}<span>${_(`«${esc(_(x.o.n))}» كامل في سلتك: بيتحسب بسعره.`, `“${esc(_(x.o.n))}” is complete: it's charged at its price.`)}</span></p>`; return `<div class="khph">${ic("box")}<span>${_(`ضيف ${miss.map(p => "«" + pnt(p) + "»").join(" و")} وخد «${esc(_(x.o.n))}» كله بـ ${m(x.o.r.price)}.`, `Add ${miss.map(p => "“" + pnt(p) + "”").join(" and ")} and get “${esc(_(x.o.n))}” for ${m(x.o.r.price)}.`)}</span><span class="khphb">${miss.map(p => `<button class="gho sm" data-a="khadd:${p.id}">${ico("plus")} ${pn(p)}</button>`).join("")}</span></div>`; }).join(""); };
const cartP = () => {
  const L = C(); if (!L.length) return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]))}<div class="khw khemp big">${ic("sofa", "khei")}<p>${_("السلة فاضية لسه.", "Your bag is empty.")}</p><a class="cta khcta" href="${url("list", "all")}" data-a="go:list:all">${_("اتسوّق دلوقتي", "Shop now")}</a></div>${seenSec()}`;
  return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]), nP(cn()))}<div class="khw khcart"><div class="khcl0">${makeHint(L)}${packHint(L)}<ul class="khln">${L.map(l => { const p = P(l.id); return `<li class="khlr${l.err ? " bad" : ""}"><a class="khli" ${lnk(p)}>${im(l.im || p.im[0], "", "", "110px")}</a><div class="khlt"><a class="khlnm" ${lnk(p)}>${pn(p)}</a>${(l.o || []).length ? `<small>${(l.o || []).map(x => esc(_(x))).join(_("، ", ", "))}</small>` : ""}${dimsT(p) ? `<small class="khld">${dimsT(p)}</small>` : ""}<span class="khlp">${l.old > l.pr ? `<s>${m(l.old)}</s> ` : ""}${m(l.pr)}</span>${l.err ? `<small class="err">${errT(l.err)}</small>` : ""}</div><div class="khlq"><span class="stp khlqs"><button data-a="q:${l.i}:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${num(l.q)}</b><button data-a="q:${l.i}:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><b>${m(l.pr * l.q)}</b></div><button class="ic khlx" data-a="khrm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("trash")}</button></li>`; }).join("")}</ul><div class="khcb"><a class="gho khcon" href="${url("list", "all")}" data-a="go:list:all">${ico("back", "fl")} ${_("كمّل تسوّق", "Continue shopping")}</a></div>${upBox(3)}</div><aside class="khtot"><h2>${_("ملخّص الطلب", "Order summary")}</h2>${freeBar()}${govSel()}${cpnBox()}${totals()}<button class="cta khcta w" data-a="bagco">${_("كمّل الطلب", "Checkout")}</button>${waCart()}</aside></div>`;
};

/* ---- the footer, and on a phone a bar of the main ways ---- */
const dock = () => { const v = S.view, I0 = (a, ic0, h, x) => `<a ${a}${x ? ` ${x}` : ""}>${ic(ic0)}<span>${h}</span></a>`; return `<nav class="khdk" aria-label="${_("التنقل", "Navigation")}">${I0(`href="${url("home")}" data-a="go:home"`, "home", _("الرئيسية", "Home"), v === "home" ? 'aria-current="page"' : "")}${I0(t.cats.length > 1 ? `href="${url("cats")}" data-a="go:cats"` : `href="${url("list", "all")}" data-a="go:list:all"`, "cats", _("الأقسام", "Shop"), v === "cats" || v === "list" ? 'aria-current="page"' : "")}<button data-a="search">${ico("search")}<span>${_("بحث", "Search")}</span></button><a href="${url("fav")}" data-a="go:fav"${v === "fav" ? ' aria-current="page"' : ""}>${ico("heart")}<span>${_("المفضلة", "Wish list")}</span><i class="khfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${CATL ? "" : `<button class="bagb" data-a="cart"${v === "cart" ? ' aria-current="page"' : ""}>${ico("bag")}<span>${_("السلة", "Bag")}</span><i class="n" data-n hidden>0</i></button>`}</nav>`; };
const ft0 = v => {
  const f = LK().footer || {}, pp = f.parts || {}, c = SH.contact || {}, lg = SH.legal || {}, pages0 = (SH.pages || []).filter(x => x.f), links = (f.links || []).filter(x => x.on !== false);
  const news = SH.news ? `<div class="khnw"><div class="khw"><div><b>${_("القطع الجديدة والعروض", "New pieces and offers")}</b><small>${_("على الواتساب أول بأول", "On WhatsApp as they come")}</small></div>${newsForm()}</div></div>` : "";
  const col = (ti, body) => body ? `<div class="khfc0"><h4>${ti}</h4><ul>${body}</ul></div>` : "";
  const li = h => `<li>${h}</li>`;
  const shop = (links.length ? links.map(x => li(mLink(x.t === "cat" && CATS[x.id] ? { cat: CATS[x.id] } : x))) : t.cats.slice(0, 6).map(k => li(ll(k.id, "", E(k.n))))).join("") + (sale().length ? li(ll("sale", "", _("العروض", "Offers"))) : "");
  const mine = [li(`<a href="${url("fav")}" data-a="go:fav">${_("المفضلة", "Wish list")}</a>`), CATL ? "" : li(`<a href="${url("cart")}" data-a="cart">${_("السلة", "Bag")}</a>`), (S.cmp || []).length ? li(`<a href="${url("compare")}" data-a="go:compare">${_("المقارنة", "Compare")}</a>`) : "", CATL ? "" : li(`<a href="${url("track")}" data-a="go:track">${_("طلبي فين؟", "Track my order")}</a>`), SH.acct ? li(`<a href="${url("account")}" data-a="go:account">${_("حسابي", "My account")}</a>`) : "", window.RW ? window.RW.foot() : ""].join("");
  const info = pages0.map(x => li(`<a href="${url("page", x.s)}" data-a="go:page:${x.s}">${E(x.t)}</a>`)).join("");
  const ct = [c.address ? li(`<span class="khbi">${ico("pin")}</span><span>${esc(c.address)}</span>`) : "", c.phone ? li(`<span class="khbi">${ico("phone")}</span><a href="tel:${esc(c.phone)}" dir="ltr">${esc(c.phone)}</a>`) : "", c.wa ? li(`<span class="khbi">${ico("wa")}</span><a href="${wa()}" target="_blank" rel="noopener">${_("واتساب", "WhatsApp")}</a>`) : "", c.email ? li(`<span class="khbi">${ic("mail")}</span><a href="mailto:${esc(c.email)}" dir="ltr">${esc(c.email).replace("@", "<wbr>@")}</a>`) : "", c.hours ? li(`<span class="khbi">${ico("clock")}</span><span>${esc(c.hours)}</span>`) : ""].join("");
  const so = soc();
  const about = pp.about !== false && _(f.about || ["", ""]) ? `<div class="khfc0 khfa">${brand("khwm")}<p>${E(f.about)}</p>${pp.social !== false ? so : ""}</div>` : pp.social !== false && so ? `<div class="khfc0 khfa">${brand("khwm")}${so}</div>` : "";
  return `<footer class="khft">${news}<div class="khw khfg0">${about}${pp.links !== false ? col(_("الأقسام", "Sections"), shop) : ""}${col(_("طلباتك", "Your orders"), mine)}${col(_("معلومات", "Information"), info)}${pp.contact !== false && ct ? `<div class="khfc0 khfct"><h4>${_("كلّمنا", "Contact us")}</h4><ul>${ct}</ul></div>` : ""}</div><div class="khfb"><div class="khw"><p class="leg">${lg.seller ? `${_("البايع", "Seller")}: ${esc(lg.seller)}${lg.address ? "، " + esc(lg.address) : ""}${lg.phone ? " · " + esc(lg.phone) : ""}${lg.reg ? ` · ${_("سجل تجاري", "Commercial register")} ${esc(lg.reg)}` : ""}${lg.tax ? ` · ${_("بطاقة ضريبية", "Tax card")} ${esc(lg.tax)}` : ""}<br>` : ""}<span>© ${esc(_(SH.name))} · ${_("متجر على", "A store on")} <a href="https://sellystore.online" target="_blank" rel="noopener">SellyStore</a></span></p>${pp.pay !== false && !CATL && (!SH.pay || SH.pay.cod) ? `<p class="payk">${ico("cash")} ${_("الدفع كاش عند الاستلام", "Cash on delivery")}</p>` : ""}</div></div>${v === "p" || v === "co" ? "" : dock()}</footer>`;
};

/* ---- the quick chooser (a colour or a wood to pick before adding) ---- */
const qv = p => { const s = sel(p); return `<div class="in khqw"><a class="khqvi" ${lnk(p)}>${(vImg(p) || p.im[0]) ? im(vImg(p) || window.imOf(p, s) || p.im[0], pnt(p), "", "320px") : noPic(p)}</a><div class="khqvb"><div class="khprl">${pr(p, s)}</div>${dimsT(p) ? `<p class="khsub">${ic("ruler")}${dimsT(p)}</p>` : ""}${optsUI(p)}${p.av ? `${qtyBox(p)}<div class="khbuy"><button class="cta khcta" data-a="khbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : ""}<a class="lk" ${lnk(p)}>${_("كل التفاصيل", "Full details")} ${ico("next", "fl")}</a></div></div>`; };
const bump = () => QA("#st .bagb .n").forEach(e => { e.classList.remove("khbump"); void e.offsetWidth; e.classList.add("khbump"); });
const added = (p, n) => { bump(); toast(_(`اتضاف ${num(n)} من ${esc(pnt(p))} للسلة`, `${num(n)} × ${esc(pnt(p))} is in your bag`), _("شوف السلة", "View bag"), "cart"); };
const addOne = (p, el) => {
  if (!p) return; if (!p.av) return A.go("p", p.id); if (needsPick(p)) return t.act.khqv(p.id);
  const c = el && el.closest && el.closest("[data-p],li"), n = mnOf(p); if (buy(p, { q: n, from: c && c.querySelector("img"), quiet: 1 })) { added(p, n); if (S.view === "cart") R(true); }
};
const welcome = () => { const code = String(O("wcode", "") || "").trim().toUpperCase(); if (!code || BOOT.demo || ls.get("kh-wel", 0) || $("khwel") || S.view === "co") return; clearTimeout(welcome.t); welcome.t = setTimeout(() => { if ($("khwel") || ls.get("kh-wel", 0) || S.view === "co" || !$("st")) return; const e = document.createElement("aside"); e.id = "khwel"; e.className = "khwel" + (botLeft() ? " r" : ""); e.setAttribute("role", "status"); e.setAttribute("aria-label", _("رسالة ترحيب", "Welcome")); e.innerHTML = `<button class="ic khwx" data-a="khwx" aria-label="${_("إغلاق", "Close")}">${ico("x")}</button><b>${_(`أهلاً بيك في ${esc(_(SH.name))}`, `Welcome to ${esc(_(SH.name))}`)}</b><p>${esc(_(O("wtext", ["خصم على أول طلب ليك. اكتب الكود ده في السلة.", "A discount on your first order. Type this code in your bag."])))}</p><div class="khwlc"><code dir="ltr">${esc(code)}</code><button class="cta khcta" data-a="khwuse">${_("حطّه في سلتي", "Use it")}</button></div><button class="lk khwno" data-a="khwx">${_("مش دلوقتي", "Not now")}</button>`; $("st").appendChild(e); if (innerWidth < 700) { e.classList.add("top"); const sc = $("sc"), pos = () => { if (!e.isConnected) { if (sc) sc.removeEventListener("scroll", pos); return; } const h = Q("#st .khhd"); e.style.top = Math.max(8, (h ? h.getBoundingClientRect().bottom : 0) + 8) + "px"; }; pos(); if (sc) sc.addEventListener("scroll", pos, { passive: true }); } }, 2600); };
const botLeft = () => { try { const c = window.SellybotChat, b = c && c.host && c.host.shadowRoot.querySelector(".launcher").getBoundingClientRect(); return !!(b && b.width && b.left < innerWidth / 2); } catch (e) { return false; } };
const SX = {}; let SV = "";
addEventListener("scroll", e => { const k = e.target && e.target.dataset && e.target.dataset.k; if (k) SX[k] = e.target.scrollLeft; }, true);
const rowsX = () => { const v = S.view + S.arg; if (v !== SV) { SV = v; for (const k in SX) delete SX[k]; } QA("#st [data-k]").forEach(e => { const k = e.dataset.k, c = Q("[aria-current=true],[aria-current=page],[aria-pressed=true],[aria-selected=true]", e); if (SX[k] != null) e.scrollLeft = SX[k]; else if (c && e.scrollWidth > e.clientWidth + 2) { const r = c.getBoundingClientRect(), q = e.getBoundingClientRect(); e.scrollLeft += r.left + r.width / 2 - q.left - q.width / 2; } }); };
const favMark = () => { const n = favN(); QA("#st [data-fn]").forEach(e => { e.textContent = num(n); e.hidden = !n; }); };
const reL = () => { if (S.view !== "list") return; const y = $("sc").scrollTop; R(true); $("sc").scrollTop = y; if (sheetOpen()) RS(); };
const toTop = () => { const e = Q("#st .khlist"), s = $("sc"); if (e && s && e.getBoundingClientRect().top < 0) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 80, behavior: still() ? "instant" : "smooth" }); };
const railFit = () => QA("#st .khrt").forEach(r => { const f = () => { const w = r.scrollWidth - r.clientWidth, x = Math.abs(r.scrollLeft), p = r.parentNode.classList; p.toggle("fit", w <= 2); p.toggle("at0", x <= 2); p.toggle("at1", x >= w - 2); }; f(); if (!r._kh) { r._kh = 1; r.addEventListener("scroll", f, { passive: true }); } });
/* a menu that doesn't fit beside the name and the icons isn't cut: the menu button takes its place */
const navFit = () => { const h = Q("#st .khhd"), n = Q("#st .khnav"); if (!h || !n) return; h.classList.remove("tight"); if (getComputedStyle(n).display !== "none" && n.scrollWidth > n.clientWidth + 2) h.classList.add("tight"); };
/* the one moment of motion nobody asked for: the row of pictures opens like a drawer once a visit (never with motion off) */
const openRow = () => { const r = Q("#st .khhero.shut"); if (!r) return; if (still()) { r.classList.remove("shut"); OPENED = 1; return; } OPENED = 1; requestAnimationFrame(() => requestAnimationFrame(() => r.classList.remove("shut"))); };
/* the countdown: from the end the owner set on the offer, each second; at the end it stops at zero and the band goes on the next drawing */
const tick = () => { const L = QA("#st .khcd[data-u]"); if (!L.length) return; const now = Date.now() / 1000; L.forEach(e => { let s = Math.max(0, Math.floor(+e.dataset.u - now)); const v = { d: Math.floor(s / 86400), h: Math.floor(s % 86400 / 3600), m: Math.floor(s % 3600 / 60), s: s % 60 }; QA("b[data-k]", e).forEach(b => { const x = String(v[b.dataset.k]).padStart(2, "0"); if (b.textContent !== x) b.textContent = x; }); if (s <= 0 && !e.dataset.end) { e.dataset.end = 1; setTimeout(() => { if (S.view === "home") R(true); }, 1500); } }); };
const ann = () => {
  const a = Q("#st .annb:not(.vac):not(.seab):not(.khan)"); if (!a) return; const L = (a.textContent || "").split(/\s*[|•]\s*/).map(s => s.trim()).filter(Boolean); a.classList.add("khan"); if (L.length < 2) return;
  a.innerHTML = `<span class="khat" aria-hidden="true">${L.map((s, i) => `<span${i ? "" : ' class="on"'}>${esc(s)}</span>`).join("")}</span><span class="sr">${esc(L.join(" · "))}</span>`;
  if (!ann.t) ann.t = setInterval(() => { if (still() || document.visibilityState !== "visible") return; const l = QA("#st .khan .khat > span"); if (l.length < 2) return; const i = l.findIndex(e => e.classList.contains("on")); l.forEach(e => e.classList.remove("on")); l[(i + 1) % l.length].classList.add("on"); }, 4200);
};
const goList = f => { closeS(true); clrF(); f(); F.at = "lall"; if (S.view === "list" && S.arg === "all") { F.pg = 1; R(true); toTop(); } else A.go("list", "all"); };
const swapCard = (c, p) => { const n = document.createElement("div"); n.innerHTML = card(p); c.replaceWith(n.firstElementChild); };

Object.assign(t, {
  init() {
    window.grid = grid; window.card = card; S.ui.khg = ls.get("khashab-g", "") || "";
    if (!window.__khashabK) { window.__khashabK = 1; addEventListener("resize", () => { if (S.view === "home") rowsX(); railFit(); }); setInterval(tick, 1000); }
  },
  hd: () => `<header class="khhd"><div class="khw khh0">${hb.menu()}${brand("khwm")}${navL()}<div class="khut">${hb.search()}<a class="ic khfh" href="${url("fav")}" data-a="go:fav" aria-label="${_("المفضلة", "Wish list")}">${ico("heart")}<i class="khfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${hb.lang()}${hb.theme()}${hb.bag()}</div></div></header>`,
  home: () => `${hero()}${saleSec0()}${roomsSec()}${newSec()}${bestSec()}${giftSec()}${saleRow()}${sureSec()}${woodSec()}${revSec()}<div class="khw khsx">${secs(["cats", "best", "new", "sale", "slider", "marquee", ...(sureL().length >= 2 && O("sure", true) !== false ? ["trust"] : [])])}</div>${t.P.length && !newL().length ? allBand() : ""}${seenSec()}`,
  list: a => {
    const k = CATS[a]; if (F.at !== "l" + a) { F.at = "l" + a; const keep = F.wd0; clrF(); F.so = a === "sale" ? "" : F.so; if (keep) { F.wd = keep; F.wd0 = ""; } }
    const ti = k ? E(k.n) : a === "sale" ? _("العروض", "Offers") : _("كل القطع", "Everything"), up = k && k.p && CATS[k.p];
    const fh = filtH(a);
    return `${band(ti, crumb([...(up ? [ll(up.id, "", E(up.n))] : []), `<b>${ti}</b>`]), k && _(k.d || ["", ""]) ? E(k.d) : "")}${a === "sale" ? `<div class="khw">${campaign()}</div>` : ""}<div class="khw khlist${fh ? "" : " nof"}">${fh ? `<aside class="khfs" aria-label="${_("الفلاتر", "Filters")}"><div class="khfsh0"><b>${ic("filt")} ${_("فلترة", "Filter")}</b>${nF() ? `<button class="lk" data-a="khclr0">${_("امسح", "Clear")}</button>` : ""}</div>${fh}</aside>` : ""}<div class="khli0" id="khli">${listIn(a)}</div></div>`;
  },
  pdp,
  cart: cartP,
  ft0,
  got: () => { if (window.sheetOpen && sheetOpen()) RS(); },
  after(v) {
    rowsX(); railFit(); favMark(); ann(); welcome(); navFit(); tick();
    if (!navFit.on) { navFit.on = 1; let tm; window.addEventListener("resize", () => { clearTimeout(tm); tm = setTimeout(navFit, 120); }); }
    if (v === "home") { const r = Q("#st .khhero.hs"); if (r) slider(r); openRow(); }
    if (v === "cart" && C().length && !(window.GEO_ && window.GEO_())) geo().then(() => { if (S.view === "cart") R(true); }).catch(() => { });
  },
  act: {
    khadd: (id, el) => addOne(P(id), el),
    add: (id, el) => addOne(P(id), el),
    khqv: id => { const p = P(id); if (!p) return; viewed(p); ui(p); sheet(() => qv(P(id)), "mid", () => pn(P(id)), "khqvo"); },
    quick: id => t.act.khqv(id),
    qbuy: id => { const p = P(id); if (!p) return; if (buy(p, {})) { closeS(true); added(p, mnOf(p)); } },
    khbuy: (id, el) => { const p = P(id), u = ui(p), n = u.q, inQ = el && el.closest && el.closest(".khqvo"), img = inQ ? Q("#ovl .khqvi img") : Q("#st .khgm img"); if (buy(p, { q: n, from: img, quiet: 1 })) { u.q = mnOf(p); if (inQ) closeS(true); R(true); added(p, n); } },
    khnow: id => { const p = P(id); buy(p, { now: 1, q: ui(p).q }); },
    khq: d => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.khP); if (!p) return; setQ(p, ui(p).q + +d); },
    /* a colour picked: the gallery follows it (the colour's own picture), on a card the card is drawn again with it */
    os: (id, gi, vi, el) => { const p = P(id); if (p && S.ui.khP === p.id && S.ui.kh0) S.ui.kh0.i = null; A.os(id, gi, vi, el); },
    khcol: (id, gi, vi, el) => { const p = P(id); if (!p) return; const v = p.o[+gi] && p.o[+gi].v[+vi]; if (!v) return; const s = sel(p); s[+gi] = s[+gi] === v[0] ? null : v[0]; const c = el.closest(".khc"); if (c) { swapCard(c, p); const b = Q(`#st .khc[data-p="${p.id}"] [data-a="khcol:${id}:${gi}:${vi}"]`); if (b) b.focus(); } },
    khgi: j => { const p = P(S.arg); if (!p) return; ui(p).i = +j; const ci = colI(p); if (ci >= 0) { const x = galL(p)[+j], v = x && p.vs.find(y => y.im === x.p); if (v) sel(p)[ci] = v.vals[ci]; } R(true); },
    khgn: d => { const p = P(S.arg); if (!p) return; const n = galL(p).length; ui(p).i = (galAt(p) + +d + n) % n; R(true); },
    khtab: (k, jmp) => { S.ui.khtab = k; QA("#st .khtbh button").forEach(b => b.setAttribute("aria-selected", String(b.dataset.a === "khtab:" + k))); QA("#st .khtp").forEach(e => { e.hidden = e.id !== "khtp-" + k; }); if (jmp) { const e = Q("#st .khtabs"), s = $("sc"); if (e) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 90, behavior: still() ? "instant" : "smooth" }); } },
    khrl: (d, el) => { const r = el.parentNode.querySelector(".khrt"); if (!r) return; r.scrollBy({ left: +d * (document.getElementById("st").dir === "rtl" ? -1 : 1) * r.clientWidth * .85, behavior: still() ? "instant" : "smooth" }); },
    /* a room picked: its slice gets its rings, the panel beside changes (nothing else is drawn again) */
    khroom: id => { const k = CATS[id]; if (!k) return; S.ui.khRoom = String(id); QA("#st .khrtl [role=tab]").forEach(b => { const me = b.dataset.a === "khroom:" + id; b.setAttribute("aria-selected", String(me)); const s = b.querySelector(".khsl"); if (s) s.classList.toggle("on", me); }); const e = $("khrp"); if (e) { const n = document.createElement("div"); n.innerHTML = roomPanel(k); const x = n.firstElementChild; if (!still()) x.classList.add("in"); e.replaceWith(x); } const b = Q(`#st [data-a="khroom:${id}"]`); if (b) b.focus(); },
    khwood: k => { closeS(true); clrF(); F.wd0 = k; F.at = ""; if (S.view === "list" && S.arg === "all") { F.wd = k; F.wd0 = ""; F.at = "lall"; R(true); toTop(); } else A.go("list", "all"); },
    khbestall: () => goList(() => { F.so = "best"; }),
    khnewall: () => goList(() => { F.so = "new"; }),
    khclr: () => goList(() => { }),
    khfold: (k, el) => { const d = el && el.closest("details"); if (!d) return; d.open = !d.open; S.ui.khfo = S.ui.khfo || {}; S.ui.khfo[k] = d.open; },
    khfc: id => { const i = F.cs.indexOf(id); if (i < 0) F.cs.push(id); else F.cs.splice(i, 1); F.pg = 1; reL(); },
    khfout: () => { F.out = F.out ? 0 : 1; F.pg = 1; reL(); },
    khfmk: () => { F.mk = F.mk ? 0 : 1; F.pg = 1; reL(); },
    khfwd: v => { F.wd = F.wd === v ? "" : v; F.pg = 1; reL(); },
    khfk: i => { const v = KA[+i] || ""; F.k = F.k === v ? "" : v; F.pg = 1; reL(); },
    khfp: () => { F.lo = F.hi = 0; F.pg = 1; reL(); },
    khcm: () => { S.ui.khcm = 1; reL(); },
    khclr0: () => { clrF(); reL(); }, khpg: n => { F.pg = Math.max(1, +n || 1); R(true); toTop(); },
    khg: v => { S.ui.khg = v === "3" ? "" : v; ls.set("khashab-g", S.ui.khg); F.pg = 1; R(true); },
    khfil: () => sheet(filtSheet, "bottom", ["الفلاتر", "Filters"], "khfsho"),
    khclr1: () => { clrF(); R(true); RS(); },
    khwx: () => { ls.set("kh-wel", 1); const e = $("khwel"); if (e) e.remove(); },
    khwuse: () => { const code = String(O("wcode", "") || "").trim().toUpperCase(); ls.set("kh-wel", 1); const e = $("khwel"); if (e) e.remove(); S.cpn = code; ls.set("ss-cpn", code); S.qErr = null; requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); toast(_(`الكود ${esc(code)} هيتطبّق في السلة`, `Code ${esc(code)} will apply in your bag`), _("شوف السلة", "View bag"), "cart"); },
    fav: (id, el) => { if (S.fav[id]) delete S.fav[id]; else { S.fav[id] = 1; toast(_("اتحفظت في المفضلة", "Saved to your wish list"), _("شوف المفضلة", "View"), "go:fav"); } ls.set("ss-fav", S.fav); if (S.view === "fav") return R(true); QA(`#st [data-a="fav:${id}"]`).forEach(b => { b.setAttribute("aria-pressed", String(!!S.fav[id])); if (S.fav[id] && !still()) { b.classList.remove("khpop"); void b.offsetWidth; b.classList.add("khpop"); } }); favMark(); },
    khrm: (i, el) => { const e = el && el.closest("li"); if (!e || still()) return A.rm(i); e.classList.add("gone"); setTimeout(() => A.rm(i), 220); }
  },
  chg: {
    khso: v => { F.so = v; F.pg = 1; reL(); },
    khpc: (v, k) => { const [lo, hi] = rng(lbase(S.arg)); let x = +v; if (k === "lo") F.lo = x <= lo ? 0 : Math.min(x, (F.hi || hi) - 10); else F.hi = x >= hi ? 0 : Math.max(x, (F.lo || lo) + 10); F.pg = 1; reL(); },
    khgov: v => { S.co.gov = v; S.co.city = ""; ls.set("ss-co", S.co); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); R(true); },
    khpqc: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.khP); if (p) setQ(p, v); }
  },
  inp: {
    khpr: (v, k, el) => { const w = el.closest(".khrg"), [lo, hi] = rng(lbase(S.arg)), a = QA("input", w); let x = +a[0].value, y = +a[1].value; if (x > y - 10) { if (k === "lo") a[0].value = x = y - 10; else a[1].value = y = x + 10; } w.style.setProperty("--a", (x - lo) / (hi - lo) * 100 + "%"); w.style.setProperty("--b", (y - lo) / (hi - lo) * 100 + "%"); const p = w.parentNode; const L0 = Q("#khplo", p) || $("khplo"), H0 = Q("#khphi", p) || $("khphi"); if (L0) L0.textContent = mt(x); if (H0) H0.textContent = mt(y); },
    khpq: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.khP); if (!p) return; const n = Math.floor(+digits(v) || 0); if (n >= mnOf(p)) setQ(p, n, true); }
  }
});
})();
