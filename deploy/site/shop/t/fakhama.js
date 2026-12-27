/* فخامة: a shop for classic and new-classic furniture: velvet sofas and armchairs, carved and gilded wood, marble tables, mirrors, chandeliers,
   sculptures. By day ivory with an aubergine ink and brass; by night aubergine-black with champagne and brass. Titles in Scheherazade New
   (Gilda Display in English), text in Alexandria. The mark is the mirror: the owner's picture sits in a tall mirror with a shouldered arch,
   two brass hairlines round it, and one band of light crosses the glass once a visit; the sections are small round mirrors with a brass
   ring on the one picked. A thin moving strip on top (the owner's lines, else delivery, cash on delivery, exchange from the settings); a big
   thin title beside the mirror with two buttons; «اتسوق حسب الأوضة»: the round mirrors, then a dark panel with the room's picture and three
   of its pieces to add with a round «+»; four bordered tiles of what the shop really does; the pieces four a row with their material,
   finish and velvet swatches; «كويس تعرف» in two columns (the owner's questions, else answers from the settings); a second section's row;
   «اللوك»: a big picture with one of its pieces set inside; up to three offer cards from the shop's running offers and codes with «انسخ
   الكود». Nothing here states a fact the owner didn't write or the shop's data doesn't show. */
(() => {
const t = T.fakhama = {
  id: "fakhama",
  f: "family=Scheherazade+New:wght@400;500;600&family=Gilda+Display&family=Alexandria:wght@300;400;500;600",
  fd: ["'Scheherazade New',Alexandria,serif", "'Gilda Display',Georgia,serif"],
  ft: ["Alexandria,Tahoma,sans-serif", "Alexandria,Arial,sans-serif"],
  tk: {
    light: { bg: "#f3eee6", bg2: "#e9e2d7", fg: "#241a24", mut: "#685a64", line: "#ddd3c7", line2: "#bcad9f", card: "#faf7f1", ac: "#b48d4f", on: "#241a24", ok: "#3f6b45", br: "#b48d4f", vl: "#5c2c55", vlf: "#f4e6ef", dk: "#241a24", dkf: "#efe5d3", dkm: "#bfae9f", dkl: "#3d2f3b", dkc: "#2e222d", hd: "#f3eee6", hdf: "#241a24", mq: "#241a24", mqf: "#e6d3ad", r: "3px", rl: "6px", rb: "999px" },
    dark: { bg: "#150f15", bg2: "#1e161e", fg: "#efe4d1", mut: "#b4a59b", line: "#33282f", line2: "#4f414b", card: "#211820", ac: "#cdac72", on: "#1a121a", ok: "#8fc79a", br: "#c4a46c", vl: "#4c2346", vlf: "#f4e6ef", dk: "#211820", dkf: "#efe4d1", dkm: "#b4a59b", dkl: "#3a2d38", dkc: "#2a1f29", hd: "#150f15", hdf: "#efe4d1", mq: "#cdac72", mqf: "#1a121a", r: "3px", rl: "6px", rb: "999px" }
  },
  acMin: { light: 2.4, dark: 3 },
  sw: ["#b48d4f", "#f3eee6", "#241a24", "#5c2c55"],
  usesSlides: true
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), Q = (s, r) => (r || document).querySelector(s), QA = (s, r) => [...(r || document).querySelectorAll(s)];
const has2 = v => !!(v && (Array.isArray(v) ? (v[0] || v[1]) : v));
const O = (k, d) => { const v = (LK().opts || {})["fakhama." + k]; return v == null || v === "" || (Array.isArray(v) && !v.length) || (Array.isArray(v) && typeof v[0] !== "object" && !has2(v)) ? d : v; };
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
  mirror: '<path d="M5 21V9.5a7 7 0 0 1 14 0V21z"/><path d="M8 18V10a4 4 0 0 1 4-4"/><path d="M3.5 21h17"/>',
  lamp: '<path d="M12 3v3M7 9.5h10l-2-3.5H9z"/><path d="M8.5 9.5c0 4 1.5 6 3.5 6s3.5-2 3.5-6M12 15.5V20M8.5 21h7"/>',
  cash: '<rect x="2.5" y="6" width="19" height="12" rx="2"/><circle cx="12" cy="12" r="2.6"/><path d="M6 9.5v5M18 9.5v5"/>',
  wrench: '<path d="M14.5 6.5a4 4 0 0 0 5 5L12 19a2.1 2.1 0 0 1-3-3z"/><path d="M14.5 6.5 17 4l3 3-2.5 2.5"/>',
  saw: '<path d="M3 18 15 6l3 3L6 21H3z"/><path d="M15 6l2-2 3 3-2 2"/><path d="m6 15 1 1M8.5 12.5l1 1M11 10l1 1"/>',
  swap: '<path d="M4 8.5h14.5M15 5l3.5 3.5L15 12"/><path d="M20 15.5H5.5M9 12l-3.5 3.5L9 19"/>',
  box: '<path d="M3.5 7.5 12 3l8.5 4.5v9L12 21l-8.5-4.5z"/><path d="m3.5 7.5 8.5 4.5 8.5-4.5M12 12v9"/>',
  sofa: '<path d="M4 11V8a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v3"/><path d="M2.5 13a2 2 0 0 1 4 0v2h11v-2a2 2 0 0 1 4 0v5h-19z"/><path d="M5 18v2M19 18v2"/>',
  copy: '<rect x="8.5" y="8.5" width="12" height="12" rx="2"/><path d="M15.5 8.5V5.5a2 2 0 0 0-2-2h-8a2 2 0 0 0-2 2v8a2 2 0 0 0 2 2h3"/>',
  tag: '<path d="M3.5 12.2V4.5a1 1 0 0 1 1-1h7.7l8.3 8.3a1.4 1.4 0 0 1 0 2l-6.7 6.7a1.4 1.4 0 0 1-2 0z"/><circle cx="8" cy="8" r="1.6"/>',
  rule: '<path d="M3 16.5 16.5 3l4.5 4.5L7.5 21z"/><path d="m7 12.5 1.8 1.8M10 9.5l2.6 2.6M13 6.5l1.8 1.8"/>',
  grid2: '<rect x="4" y="4" width="7" height="16" rx="1"/><rect x="13" y="4" width="7" height="16" rx="1"/>',
  grid3: '<rect x="3" y="5" width="5" height="14" rx="1"/><rect x="9.5" y="5" width="5" height="14" rx="1"/><rect x="16" y="5" width="5" height="14" rx="1"/>',
  grid4: '<rect x="3" y="3" width="8" height="8" rx="1"/><rect x="13" y="3" width="8" height="8" rx="1"/><rect x="3" y="13" width="8" height="8" rx="1"/><rect x="13" y="13" width="8" height="8" rx="1"/>',
  filt: '<path d="M4 5h16l-6 7.5V19l-4 1.5v-8Z"/>',
  sort: '<path d="M7 4v16M3.5 16.5 7 20l3.5-3.5M17 20V4M13.5 7.5 17 4l3.5 3.5"/>',
  home: '<path d="M4 11 12 4l8 7v9H4z"/><path d="M10 20v-5h4v5"/>',
  cats: '<rect x="4" y="4" width="7" height="7" rx="1"/><rect x="13" y="4" width="7" height="7" rx="1"/><rect x="4" y="13" width="7" height="7" rx="1"/><rect x="13" y="13" width="7" height="7" rx="1"/>',
  mail: '<rect x="3.5" y="5.5" width="17" height="13" rx="2"/><path d="m4 6.5 8 6 8-6"/>',
  star4: '<path d="M12 3c.6 4.6 2.4 6.4 7 7-4.6.6-6.4 2.4-7 7-.6-4.6-2.4-6.4-7-7 4.6-.6 6.4-2.4 7-7z"/>'
};
const ic = (k, c) => IC[k] ? sv(IC[k], c) : ico(k, c);
const on = k => { const l = LK().sections || []; return !l.length || l.some(s => s.t === k && s.on !== false); };

/* ---- what the template knows: the size in cm, the material, the finish, made to order, delivery and assembly ---- */
const MAT = [["velvet", "مخمل", "Velvet"], ["linen", "كتان", "Linen"], ["leather", "جلد", "Leather"], ["beech", "خشب زان", "Beech"], ["walnut", "خشب جوز", "Walnut"], ["mahog", "خشب ماهوجني", "Mahogany"], ["marble", "رخام", "Marble"], ["onyx", "أونيكس", "Onyx"], ["brass", "نحاس", "Brass"], ["bronze", "برونز", "Bronze"], ["iron", "حديد مشغول", "Wrought iron"], ["crystal", "كريستال", "Crystal"], ["glass", "زجاج", "Glass"], ["mirror", "مراية", "Mirror glass"], ["porcelain", "بورسلين", "Porcelain"], ["resin", "ريزن", "Resin"], ["canvas", "كانفاس", "Canvas"]];
const FIN = [["gold", "ورق دهب", "Gold leaf"], ["silver", "ورق فضة", "Silver leaf"], ["antique", "دهبي أنتيك", "Antique gold"], ["bronze", "برونزي", "Bronze finish"], ["black", "أسود لامع", "Black lacquer"], ["ivory", "أوف وايت", "Ivory lacquer"], ["natural", "خشب طبيعي", "Natural wood"]];
const ASM = [["inc", "التوصيل والتركيب علينا", "Delivered and assembled by us"], ["ready", "بيوصل متركّب", "Arrives assembled"], ["self", "بيتركب بسهولة، والعِدّة معاه", "Easy to assemble, tools included"]];
const pickL = (L, v) => arr(v).filter(k => L.some(x => x[0] === k));
const nameL = (L, k) => { const x = L.find(y => y[0] === k); return x ? _(x[1], x[2]) : ""; };
const matOf = p => pickL(MAT, X(p).mat), finOf = p => pickL(FIN, X(p).fin);
const asmOf = p => ASM.find(y => y[0] === X(p).asm) || null;
const cm = (p, k) => { const n = parseFloat(digits(norm(String(X(p)[k] == null ? "" : X(p)[k]))).replace(/[^\d.]/g, "")); return n > 0 && n < 2000 ? Math.round(n * 10) / 10 : 0; };
const daysOf = p => { const n = Math.round(+digits(X(p).days) || 0); return n > 0 && n < 366 ? n : 0; };
const DIML = [["w", "العرض", "Width"], ["d", "العمق", "Depth"], ["h", "الارتفاع", "Height"]];
/* the size the owner wrote: «220 × 95 × 90 سم» (width × depth × height) when all three are there, else what there is with its name */
const dimsT = p => { const v = DIML.map(x => [x, cm(p, x[0])]).filter(x => x[1]); if (!v.length) return ""; const u = _("سم", "cm"); if (v.length === 3) return `<span class="fkdm" title="${_("العرض × العمق × الارتفاع", "Width × depth × height")}" dir="ltr">${v.map(x => num(x[1])).join(" × ")} ${u}</span>`; return `<span class="fkdm">${v.map(x => `${_(x[0][1], x[0][2])} ${num(x[1])}`).join(_("، ", ", "))} ${u}</span>`; };
const colI = p => p.o.findIndex(o => window.isColor(o));
const colsOf = p => { const i = colI(p); return i < 0 ? [] : p.o[i].v; };
const off = (p, v) => { const o = v ? v.old : p.old, x = v ? v.pr : p.pr; return o > x && o > 0 ? Math.round((o - x) / o * 100) : 0; };
const mnOf = p => Math.max(1, p.mn || 1);
const cap = (p, v) => { let c = Math.min(999, p.mx || (SH.order && SH.order.maxQty) || 20); if (v && v.st != null && p.om !== "order") c = Math.min(c, Math.max(0, v.st)); return c; };

/* ---- «بكدج» offers the bag completes (the server charges them; nothing here prices a set itself) ---- */
const packs = () => (window.OFFERS || []).filter(o => o.t === "pack" && o.r && +o.r.price > 0).map(o => { const ids = ((o.r.scope || {}).prods || []).map(String), l = ids.map(P).filter(Boolean); return { o, l, ok: ids.length >= 2 && l.length === ids.length && l.every(p => p.av && !p.ask.length) }; }).filter(x => x.ok);

/* ---- cards ---- */
const favN = () => Object.keys(S.fav || {}).filter(P).length;
const noPic = (p, big) => `<span class="fkno${big ? " big" : ""}" aria-hidden="true">${ic("mirror")}<small>${esc(_(SH.name))}</small></span>`;
const heart = (p, c) => `<button class="${c || "ic fkfv"}" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Wish list")}: ${esc(pnt(p))}">${ico("heart")}</button>`;
const ownL = p => { const o = p.of && (window.OFFERS || []).find(x => x.i === p.of); return !!(o && o.lk && _(o.lk.badge || ["", ""])); };
const flag = (p, v) => { const b = badge(p), k = off(p, v); return p.av && k && !ownL(p) ? `<em class="bdg fkpc">-${num(k)}%</em>` : b; };
const rateL = p => window.gh(p, q => `<span class="fkrw">${stars(q.rt)}<small>(${num(q.rv)})</small></span>`);
const cardIm = p => { const s = sel(p), ci = colI(p), x = ci >= 0 && s[ci] ? window.imOf(p, s) : p.im[0], two = p.im[1] && (!x || p.im[1].p !== x.p) ? p.im[1] : null; return x ? `${im(x, "", "", "(min-width:1200px) 300px, (min-width:700px) 30vw, 46vw")}${two && !(ci >= 0 && s[ci]) ? im(two, "", "fk2", "(min-width:1200px) 300px, 30vw") : ""}` : noPic(p); };
/* the colour choices as fabric swatches with their sheen (a press on one shows that colour's picture on the card) */
const dots = p => { const ci = colI(p); if (ci < 0) return ""; const g = p.o[ci], s = sel(p), L = g.v.filter(v => v[2]); if (L.length < 2) return ""; return `<div class="fkdt" role="group" aria-label="${E(g.n)}">${L.slice(0, 6).map(v => { const vi = g.v.indexOf(v); return `<button data-a="fkcol:${p.id}:${ci}:${vi}" aria-pressed="${s[ci] === v[0]}" aria-label="${E(v)}" style="--c:${esc(v[2])}"${window.canVal(p, ci, v[0]) ? "" : ' class="no"'}></button>`; }).join("")}${L.length > 6 ? `<small>+${num(L.length - 6)}</small>` : ""}</div>`; };
const needsPick = p => (p.o.length && !sel(p).every(Boolean)) || p.ask.length;
const addB = p => p.av && !CATL ? `<button class="fkadd" data-a="fkadd:${p.id}" aria-label="${needsPick(p) ? _("اختار وضيف", "Choose & add") : _("أضف إلى السلة", "Add to bag")}: ${esc(pnt(p))}">${ico("plus")}<span>${needsPick(p) ? _("اختار وضيف", "Choose & add") : _("أضف للسلة", "Add to bag")}</span></button>` : "";
/* under the name: the material and the finish the owner picked (the true ones), else the size */
const subL = p => { const l = [...matOf(p).slice(0, 2).map(k => nameL(MAT, k)), ...finOf(p).slice(0, 1).map(k => nameL(FIN, k))]; if (l.length) return `<p class="fksub">${esc(l.join(_("، ", ", ")))}</p>`; const d = dimsT(p); return d ? `<p class="fksub">${d}</p>` : ""; };
const card = p => `<article class="fkc${p.av ? "" : " out"}" data-p="${p.id}"><div class="fkp"><a class="fkim" ${lnk(p)} tabindex="-1" aria-hidden="true">${cardIm(p)}</a>${heart(p)}${flag(p, null)}${addB(p)}</div><div class="fki"><div class="fknr"><h3><a ${lnk(p)}>${pn(p)}</a></h3><p class="fkpz">${pr(p)}</p></div>${subL(p)}${dots(p)}${rateL(p)}</div></article>`;
const grid = (l, g) => `<div class="fkg" data-g="${g || ""}">${l.map(p => card(p)).join("")}</div>`;
const rail = (k, l, f) => l.length ? `<div class="fkrl"><button class="ic fkaw p" data-a="fkrl:-1" aria-label="${_("اللي قبله", "Previous")}">${ico("back", "fl")}</button><div class="fkrt" data-k="${k}">${l.map(f || (p => card(p))).join("")}</div><button class="ic fkaw n" data-a="fkrl:1" aria-label="${_("اللي بعده", "Next")}">${ico("next", "fl")}</button></div>` : "";
const head = (ti, more, sub0, id) => `<div class="fksh"><div class="fkst"><h2${id ? ` id="${id}"` : ""}>${ti}</h2>${sub0 ? `<p>${sub0}</p>` : ""}</div>${more ? `<a class="fkmr" ${more}>${_("شوف الكل", "See all")}</a>` : ""}</div>`;
const crumb = l => `<nav class="crk fkcr" aria-label="${_("مسار الصفحة", "Breadcrumb")}"><a href="${url("home")}" data-a="go:home">${_("الرئيسية", "Home")}</a>${l.map(x => ` <i>/</i> ${x}`).join("")}</nav>`;
const band = (ti, crumbs, sub0) => `<div class="fkband"><div class="fkw">${crumbs}<h1>${ti}</h1>${sub0 ? `<p>${sub0}</p>` : ""}</div></div>`;
/* a small round mirror: the picture in a brass ring, a soft highlight like a convex glass */
const cvx = (pic, cls) => `<span class="fkcv ${cls || ""}" aria-hidden="true"><span class="fkcvi">${pic ? im(pic, "", "", "120px") : ic("mirror")}</span></span>`;
/* the tall mirror: a shouldered arch (0..100 both ways, stretched to the box), its edge and a bevel line inside it */
const ARCH = "M0,100V22H6C6,9 26,0 50,0C74,0 94,9 94,22H100V100Z";
const frame = () => `<svg class="fkfr" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true"><path d="${ARCH}"/></svg><svg class="fkfr in" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true"><path d="${ARCH}"/></svg>`;

/* ---- the strip on top: the owner's announcement lines moving along, else what the settings say ---- */
const annOwn = () => { const a = LK().ann || {}; return !!(a.on && _(a.text || ["", ""])); };
const factsL = () => { const L = [], s = SH.ship || {}; if (s.days && s.mode !== "ask") L.push(_(`التوصيل في ${esc(digits(s.days))} يوم`, `Delivered in ${esc(digits(s.days))} days`)); if (!CATL && (!SH.pay || SH.pay.cod)) L.push(_("الدفع عند الاستلام", "Cash on delivery")); if (SH.returns > 0) L.push(_(`استبدال في ${nD(SH.returns)}`, `Exchange within ${nD(SH.returns)}`)); if (s.over === 0) L.push(_("التوصيل مجاني", "Free delivery")); else if (s.over > 0) L.push(_(`التوصيل مجاني فوق ${mt(s.over)}`, `Free delivery over ${mt(s.over)}`)); if (t.P.some(p => X(p).asm === "inc")) L.push(_("التركيب علينا في القطع المكتوب عليها", "Assembly by us on the pieces that say so")); return L; };
const mqH = (L, cls) => { const row = L.map(x => `<span>${x}</span><i aria-hidden="true">${ic("star4")}</i>`).join(""); return `<div class="fkmq ${cls || ""}" role="region" aria-label="${_("عن المتجر", "About the store")}"><div class="fkmqt" aria-hidden="true"><div>${row}</div><div>${row}</div></div><p class="sr">${L.join(_("، ", ", "))}</p></div>`; };
const topBar = () => { if (O("top", true) === false || annOwn() || S.view === "co") return ""; const L = factsL(); return L.length >= 2 ? mqH(L, "own") : ""; };

/* ---- the header: the name at the start, the menu beside it, the icons at the end ---- */
const navL = () => { const l = menuItems(); return `<nav class="fknav" aria-label="${_("القايمة", "Menu")}" data-k="nav">${l.some(x => x.t === "home") ? "" : `<a href="${url("home")}" data-a="go:home"${S.view === "home" ? ' aria-current="page"' : ""}>${_("الرئيسية", "Home")}</a>`}${l.map(x => mLink(x, x.cat && S.view === "list" && (S.arg === x.cat.id || (CATS[S.arg] && CATS[S.arg].p === x.cat.id)) ? 'aria-current="page"' : "")).join("")}${sale().length && !l.some(x => x.t === "offers") ? `<a class="fknsl" href="${url("list", "sale")}" data-a="go:list:sale"${S.view === "list" && S.arg === "sale" ? ' aria-current="page"' : ""}>${_("العروض", "Offers")}</a>` : ""}</nav>`; };

/* ---- the home ---- */
const cats0 = () => t.cats.filter(k => window.inCat(k.id).length);
const catPic = k => k.im || (window.inCat(k.id).find(p => p.im[0]) || { im: [] }).im[0];
const featL = () => t.P.filter(p => p.av && p.ft);
let SHT = 0;   // when the light started crossing the mirror (once a visit; a redraw meanwhile carries it on from where it was)
/* the hero: the big thin title, the owner's line and two buttons; beside them his picture in the mirror (the slides take turns in it) */
const slideH = (x, i, n) => { const lk = x.link ? link(x.link) : `href="${url("list", "all")}" data-a="go:list:all"`, ti = _(x.title), [a, b] = ti.split(/\n+/); const btn = E(has2(x.btn) ? x.btn : ["اتسوّق دلوقتي", "Shop now"]);
  const b2 = O("b2", true) !== false && featL().length ? `<button class="fkgh" data-a="fkfeat">${_("القطع المميزة", "Signature pieces")}</button>` : "";
  return `<div class="hs-s${i ? "" : " on"}" role="group" aria-roledescription="slide"${n > 1 ? ` aria-label="${i + 1} / ${n}"` : ""}><div class="fkhx"><b class="fkt1">${ti ? `${esc(a)}${b ? `<span>${esc(b)}</span>` : ""}` : esc(_(SH.name))}</b>${has2(x.text) ? `<p>${E(x.text)}</p>` : ""}<div class="fkbt"><a class="cta fkcta" ${lk}>${btn}</a>${b2}</div></div><a class="fkmir" ${lk} tabindex="-1" aria-hidden="true"><span class="fkgl">${x.img ? `<picture>${x.imgM ? `<source media="(max-width:699px)" srcset="${SH.img}${esc(x.imgM)}">` : ""}<img src="${SH.img}${esc(x.img)}" alt="" style="object-position:${+x.x || 50}% ${+x.y || 50}%"${i ? ' loading="lazy"' : ' fetchpriority="high"'} decoding="async"></picture>` : x.pic ? im(x.pic, "", "", "(min-width:1000px) 44vw, 100vw") : noPic({ id: 0 }, 1)}</span>${frame()}</a></div>`; };
const hero = () => {
  const L = (typeof window.slides === "function" ? window.slides() : []).filter(x => x.img || has2(x.title));
  if (!L.length) { const k = cats0().find(catPic); L.push({ img: "", title: [_(SH.name), _(SH.name)], text: ["", ""], btn: ["", ""], link: "", x: 50, y: 50 }); if (k) L[0].pic = k.cv || catPic(k); }
  const n = L.length, el = SHT ? Date.now() - SHT : 0, sh = O("sheen", true) !== false && (!SHT || el < 2300) && !still();
  return `<section class="fkhero hs${sh ? " sh" : ""}"${sh && el ? ` style="--sd:-${el}ms"` : ""} aria-roledescription="carousel" aria-label="${_("أول الصفحة", "Highlights")}"><h1 class="sr">${esc(_(SH.name))}</h1><div class="fkw fkhg">${L.map((x, i) => slideH(x, i, n)).join("")}${n > 1 ? `<div class="fkdots">${L.map((x, i) => `<button data-hs-to="${i}" aria-label="${i + 1}"><i></i></button>`).join("")}</div>` : ""}</div></section>`;
};
/* «اتسوق حسب الأوضة»: the sections as round mirrors; the picked one's picture beside three of its pieces with a round «+», on a dark panel */
const roomL = () => cats0().filter(k => window.inCat(k.id).some(p => p.av)).slice(0, 6);
const roomPicks = k => { const L = window.inCat(k.id).filter(p => p.av); return [...new Set([...L.filter(p => p.ft), ...L.slice().sort((a, b) => b.sd - a.sd || b.t - a.t)])].slice(0, 3); };
const plusB = p => p.av && !CATL ? `<button class="fkplus" data-a="fkadd:${p.id}" aria-label="${needsPick(p) ? _("اختار وضيف", "Choose & add") : _("أضف إلى السلة", "Add to bag")}: ${esc(pnt(p))}">${ico("plus")}</button>` : "";
const roomPanel = k => { const L = roomPicks(k), pic = k.cv || catPic(k), d = _(k.d || ["", ""]); return `<div class="fkrp" id="fkrp" role="tabpanel" aria-labelledby="fkrt-${k.id}"><a class="fkrpi" href="${url("list", k.id)}" data-a="go:list:${k.id}" tabindex="-1" aria-hidden="true">${pic ? im(pic, "", "", "(min-width:900px) 56vw, 100vw") : noPic({}, 1)}</a><div class="fkrpc"><h3>${E(k.n)}</h3><p>${d ? esc(d) : nP(window.inCat(k.id).length)}</p><ul>${L.map(p => `<li><a class="fkrpt" ${lnk(p)} tabindex="-1" aria-hidden="true">${p.im[0] ? im(p.im[0], "", "", "72px") : noPic(p)}</a><span class="fkrpn"><a ${lnk(p)}>${pn(p)}</a><span>${pr(p)}</span></span>${plusB(p)}</li>`).join("")}</ul><a class="fkmr" href="${url("list", k.id)}" data-a="go:list:${k.id}">${_(`كل ${esc(_(k.n))}`, `All of ${esc(_(k.n))}`)}</a></div></div>`; };
const roomsSec = () => { if (O("rooms", true) === false) return ""; const L = roomL(); if (L.length < 2) return ""; if (!L.some(k => k.id === S.ui.fkRoom)) S.ui.fkRoom = L[0].id; const k = L.find(x => x.id === S.ui.fkRoom);
  return `<section class="fkw fksec fkrooms" aria-labelledby="fkroh"><h2 id="fkroh" class="fkh2c">${esc(_(O("roomT", ["اتسوق حسب الأوضة", "Shop by room"])))}</h2><div class="fkrtl" role="tablist" data-k="rooms">${L.map(x => `<button role="tab" id="fkrt-${x.id}" data-a="fkroom:${x.id}" aria-selected="${x.id === k.id}" aria-controls="fkrp">${cvx(catPic(x), x.id === k.id ? "on" : "")}<b>${E(x.n)}</b></button>`).join("")}</div>${roomPanel(k)}</section>`; };
/* what the shop really does, as bordered tiles: cash on delivery, delivery days, exchange, assembly, made to order; two at least or nothing */
const TRI = { cash: "cash", back: "swap", truck: "truck", shield: "shield", gift: "gift", star: "star", phone: "phone", check: "check" };
const sureL = () => { const own = (LK().sections || []).some(x => x.t === "trust" && x.on !== false) ? (LK().trust || []).filter(x => _(x.t)) : [];
  if (own.length >= 2) return own.slice(0, 4).map(x => [TRI[x.i] || "check", E(x.t), ""]);
  const L = [], s = SH.ship || {}, dd = t.P.map(daysOf).filter(Boolean);
  if (s.days && s.mode !== "ask") L.push(["truck", _(`التوصيل في ${esc(digits(s.days))} يوم`, `Delivered in ${esc(digits(s.days))} days`), _("بعد ما الطلب يجهز.", "Once the order is ready.")]);
  if (!CATL && (!SH.pay || SH.pay.cod)) L.push(["cash", _("الدفع عند الاستلام", "Cash on delivery"), _("بتدفع لما القطعة توصل وتشوفها.", "You pay when the piece arrives.")]);
  if (SH.returns > 0) L.push(["swap", _(`استبدال في ${nD(SH.returns)}`, `Exchange within ${nD(SH.returns)}`), _("من يوم ما تستلم.", "From the day you receive it.")]);
  if (t.P.some(p => X(p).asm === "inc")) L.push(["wrench", _("التركيب علينا", "We assemble it"), _("في القطع المكتوب عليها كده.", "On the pieces that say so.")]);
  if (L.length < 4 && dd.length) { const lo = Math.min(...dd), hi = Math.max(...dd); L.push(["saw", _("بيتصنع بالطلب", "Made to order"), lo === hi ? _(`في ${nD(lo)}.`, `In ${nD(lo)}.`) : _(`من ${num(lo)} لـ ${nD(hi)} حسب القطعة.`, `${num(lo)} to ${nD(hi)}, by piece.`)]); }
  return L.slice(0, 4); };
const sureSec = () => { if (O("sure", true) === false) return ""; const L = sureL(); if (L.length < 2) return ""; return `<section class="fkw fksure" aria-label="${_("وانت بتشتري", "When you buy")}"><ul class="n${L.length}">${L.map(x => `<li>${ic(x[0])}<span><b>${x[1]}</b>${x[2] ? `<small>${x[2]}</small>` : ""}</span></li>`).join("")}</ul></section>`; };
/* the pieces four a row: the owner's featured ones first, then the newest */
const newL = () => { const f = featL(), n = window.newest ? window.newest(16) : t.P; return [...new Set([...f, ...n.filter(p => p.av)])].slice(0, 8); };
const newSec = () => { const l = newL(); return l.length > 1 ? `<section class="fkw fksec fknew">${head(esc(_(O("rowT", ["اخترنالك", "Our picks"]))), `href="${url("list", "all")}" data-a="fknewall"`)}${grid(l)}</section>` : ""; };
const bestSec = () => { if (!on("best")) return ""; const l = window.best(12).filter(p => p.av && p.sd > 0).slice(0, 10); return l.length > 2 ? `<section class="fkw fksec">${head(_("الأكتر طلبًا", "Most ordered"), `href="${url("list", "all")}" data-a="fkbestall"`)}${rail("rbest", l)}</section>` : ""; };
const saleRow = () => { if (!on("sale")) return ""; const l = sale().filter(p => p.av).slice(0, 12); return l.length > 1 ? `<section class="fkw fksec">${head(_("عليها خصم", "On sale"), `href="${url("list", "sale")}" data-a="go:list:sale"`)}${rail("rsale", l)}</section>` : ""; };
const seenSec = () => { const l = window.seenP().filter(p => p.av).slice(0, 10); return l.length > 2 ? `<section class="fkw fksec">${head(_("شفتهم قبل كده", "Recently viewed"))}${rail("rseen", l)}</section>` : ""; };
/* a second row: the biggest section whose pieces the first row mostly didn't show */
const row2K = () => { const seen = new Set(newL().map(p => p.id)); return cats0().map(k => { const l = window.inCat(k.id).filter(p => p.av); return { k, l, fresh: l.filter(p => !seen.has(p.id)) }; }).filter(o => o.fresh.length >= 2).sort((a, b) => b.fresh.length - a.fresh.length)[0]; };
const row2Sec = () => { if (O("row2", true) === false) return ""; const o = row2K(); if (!o) return ""; const l = [...o.fresh, ...o.l.filter(p => !o.fresh.includes(p))].slice(0, 4); return `<section class="fkw fksec fkrow2">${head(E(o.k.n), `href="${url("list", o.k.id)}" data-a="go:list:${o.k.id}"`, _(o.k.d || ["", ""]) ? E(o.k.d) : "")}${grid(l)}</section>`; };
/* «كويس تعرف»: the owner's own questions (his «أسئلة متكررة» section), else answers that come from his settings and his pieces */
const faqOwn = () => { const s = (LK().sections || []).find(x => x.t === "faq" && x.on !== false); return s ? (s.items || []).filter(x => _(x.title)) : []; };
const faqL = () => { const own = faqOwn(); if (own.length) return own.map(x => [E(x.title), E(x.text)]);
  const L = [], s = SH.ship || {}, dd = t.P.map(daysOf).filter(Boolean);
  if (s.days && s.mode !== "ask") L.push([_("التوصيل بياخد قد إيه؟", "How long does delivery take?"), _(`من ${esc(digits(s.days))} يوم بعد ما الطلب يجهز${dd.length ? "، والقطع اللي بتتصنع بالطلب مدتها مكتوبة في صفحة كل قطعة" : ""}.`, `${esc(digits(s.days))} days once the order is ready${dd.length ? "; pieces made to order show their time on their page" : ""}.`)]);
  if (!CATL && (!SH.pay || SH.pay.cod)) L.push([_("ينفع أدفع عند الاستلام؟", "Can I pay on delivery?"), _("أيوه، بتدفع كاش لما الطلب يوصلك.", "Yes, you pay in cash when the order arrives.")]);
  if (SH.returns > 0) L.push([_("ينفع أستبدل القطعة؟", "Can I exchange a piece?"), _(`أيوه، في خلال ${nD(SH.returns)} من يوم ما تستلم.`, `Yes, within ${nD(SH.returns)} of receiving it.`)]);
  if (t.P.some(p => cm(p, "w") && cm(p, "h"))) L.push([_("المقاسات مكتوبة فين؟", "Where are the sizes?"), _("العرض والعمق والارتفاع بالسنتيمتر في كارت كل قطعة في صفحتها.", "Width, depth and height in centimetres, on each piece's page.")]);
  if (t.P.some(p => X(p).asm === "inc")) L.push([_("التركيب عليكم؟", "Do you assemble it?"), _("في القطع المكتوب عليها «التوصيل والتركيب علينا»، من غير فلوس زيادة.", "On the pieces that say “delivered and assembled by us”, at no extra charge.")]);
  if (s.over > 0) L.push([_("التوصيل مجاني؟", "Is delivery free?"), _(`للطلبات من ${mt(s.over)}.`, `On orders from ${mt(s.over)}.`)]);
  return L.slice(0, 5); };
const faqSec = () => { if (O("faq", true) === false) return ""; const L = faqL(); if (L.length < 2) return ""; const c = SH.contact || {};
  return `<section class="fkw fksec fkfaq" aria-labelledby="fkfah"><div class="fkfah"><h2 id="fkfah">${esc(_(O("faqT", ["كويس تعرف", "Good to know"])))}</h2><p>${_("لسه عندك سؤال؟", "Still unsure?")} ${c.wa ? `<a href="${wa()}" target="_blank" rel="noopener">${_("كلّمنا على واتساب", "Message us on WhatsApp")}</a>` : `<button class="lk" data-a="ask:">${_("اسألنا", "Ask us")}</button>`}</p></div><div class="fkfal">${L.map((x, i) => `<details${i ? "" : " open"}><summary>${x[0]}${ico("plus", "fkpl")}</summary><p>${x[1]}</p></details>`).join("")}</div></section>`; };
/* «اللوك»: a big picture with one of its pieces set inside it. The owner's picture and piece; else a section's cover with one of its pieces */
const findP = v => { v = String(v || "").trim(); if (!v) return null; const m0 = /\/p\/([^/?#]+)/.exec(v); if (m0) { const s0 = decodeURIComponent(m0[1]); return t.P.find(p => p.s === s0 || p.id === s0) || null; } const k = norm(v).toLowerCase(); return t.P.find(p => p.id === v) || t.P.find(p => [p.n[0], p.n[1]].some(n => n && norm(n).toLowerCase() === k)) || null; };
const lookD = () => { if (O("look", true) === false) return null; const pic = O("lookI", ""), p0 = findP(O("lookP", ""));
  if (pic) return { pic, p: p0 && p0.av ? p0 : null, k: p0 ? CATS[p0.c] : null, own: 1 };
  const room = S.ui.fkRoom, L = cats0().filter(k => (k.cv || k.im) && window.inCat(k.id).some(p => p.av && p.im[0])), k = L.find(x => x.id !== room && x.cv) || L.find(x => x.id !== room) || null; if (!k) return null;
  const p = p0 && p0.av ? p0 : roomPicks(k).find(x => x.im[0]); return p ? { pic: k.cv || k.im, p, k } : null; };
const lookSec = () => { const d = lookD(); if (!d) return ""; const p = d.p, k = d.k;
  return `<section class="fkw fksec fklook" aria-labelledby="fklkh"><div class="fklkf"><span class="fklki">${im(d.pic, "", "", "(min-width:900px) 58vw, 100vw")}</span>${k && !d.own ? `<em class="fklkc">${_(`من ${esc(_(k.n))}`, `From ${esc(_(k.n))}`)}</em>` : ""}${p ? `<div class="fklkp"><a class="fklkt" ${lnk(p)} tabindex="-1" aria-hidden="true">${p.im[0] ? im(p.im[0], "", "", "120px") : noPic(p)}</a><span class="fklkn"><a ${lnk(p)}>${pn(p)}</a><b>${pr(p)}</b></span>${plusB(p)}</div>` : ""}</div><div class="fklkx"><h2 id="fklkh">${esc(_(O("lookT", ["اللوك ده من عندنا", "This look is ours"])))}</h2>${p && d.own ? `<p>${_(`في الصورة «${esc(pnt(p))}» وتقدر تضيفها من هنا.`, `“${esc(pnt(p))}” is in the picture; add it from here.`)}</p>` : k ? `<p>${_(`قطع ${esc(_(k.n))} مع بعض، زي ما هتبقى عندك.`, `Pieces from ${esc(_(k.n))} together, as they'd stand in your home.`)}</p>` : ""}${k ? `<a class="gho fkgh0" href="${url("list", k.id)}" data-a="go:list:${k.id}">${_(`شوف ${esc(_(k.n))}`, `See ${esc(_(k.n))}`)}</a>` : p ? `<a class="gho fkgh0" ${lnk(p)}>${_("شوف القطعة", "See the piece")}</a>` : ""}</div></section>`; };
/* the offer cards: the shop's running offers («بكدج», quantity, timed), free delivery, and the codes it really has (the welcome code the
   owner wrote here, the code of his «شباك العرض»): up to three, each saying only what the offer is */
const welCode = () => String(O("wcode", "") || "").trim().toUpperCase();
const offL = () => { if (O("offers", true) === false || CATL) return []; const L = [], now = Date.now() / 1000;
  packs().forEach(x => { const sum = x.l.reduce((a, p) => a + p.pr, 0), price = +x.o.r.price; if (sum <= price) return; L.push({ k: "pack", big: m(price), ti: esc(_(x.o.n)), tx: _(`${nP(x.l.length)} مع بعض بدل ${mt(sum)}، والسعر بيتحسب في السلة.`, `${nP(x.l.length)} together instead of ${mt(sum)}; the bag charges it.`), pic: (x.l.find(p => p.im[0]) || { im: [] }).im[0], act: `<button class="fkofa" data-a="fkpack:${x.o.i}">${ico("plus")} ${_("ضيف الطقم كله", "Add the whole set")}</button>` }); });
  (window.OFFERS || []).forEach(o => { const sc = (o.r && o.r.scope) || {}, ids = (sc.prods || []).map(String), cs = (sc.cats || []).map(String), inS = p => sc.all || ids.includes(p.id) || cs.some(c => window.inCat(c).includes(p)), l = t.P.filter(p => p.av && inS(p)); if (!l.length) return;
    const to = cs.length === 1 && CATS[cs[0]] ? `href="${url("list", cs[0])}" data-a="go:list:${cs[0]}"` : l.length === 1 ? lnk(l[0]) : `href="${url("list", sc.all ? "all" : "sale")}" data-a="go:list:${sc.all ? "all" : "sale"}"`, pic = (l.find(p => p.im[0]) || { im: [] }).im[0];
    if (o.t === "qty") { const T0 = (o.r.tiers || []).filter(x => +x.q > 1 && +x.pct > 0).sort((a, b) => a.q - b.q); if (!T0.length) return; const b = T0[T0.length - 1]; L.push({ k: "qty", big: `-${num(+b.pct)}%`, ti: esc(_(o.n)), tx: T0.map(x => _(`${num(+x.pct)}% لما تاخد ${num(+x.q)} من نفس القطعة`, `${num(+x.pct)}% off ${num(+x.q)} of the same piece`)).join(_("، و", "; ")) + ".", pic, act: `<a class="fkofa" ${to}>${_("شوف القطع", "See the pieces")}</a>`, u: o.cd && o.u > now ? o.u : 0 }); }
    else if (o.t === "auto" && +o.r.value > 0) L.push({ k: "auto", big: o.r.kind === "amt" ? `-${mt(+o.r.value)}` : `-${num(+o.r.value)}%`, ti: esc(_(o.n)), tx: _(`على ${nP(l.length)}${o.u > now ? "، لحد ما العرض يخلص" : ""}.`, `On ${nP(l.length)}${o.u > now ? ", until the offer ends" : ""}.`), pic, act: `<a class="fkofa" ${to}>${_("شوف القطع", "See the pieces")}</a>`, u: o.cd && o.u > now ? o.u : 0 });
    else if (o.t === "bxgy" && +o.r.buy > 0 && +o.r.get > 0) L.push({ k: "bxgy", big: `${num(+o.r.buy)} + ${num(+o.r.get)}`, ti: esc(_(o.n)), tx: +o.r.pct >= 100 ? _(`اشتري ${num(+o.r.buy)} وخد ${num(+o.r.get)} هدية.`, `Buy ${num(+o.r.buy)}, get ${num(+o.r.get)} free.`) : _(`اشتري ${num(+o.r.buy)} وخد ${num(+o.r.get)} بخصم ${num(+o.r.pct)}%.`, `Buy ${num(+o.r.buy)}, get ${num(+o.r.get)} at ${num(+o.r.pct)}% off.`), pic, act: `<a class="fkofa" ${to}>${_("شوف القطع", "See the pieces")}</a>`, u: o.cd && o.u > now ? o.u : 0 }); });
  const pk = SH.popup; if (pk && pk.code && !pk.ask && +pk.value >= 0) { const v = pk.type === "ship" ? _("شحن مجاني", "Free delivery") : pk.type === "amt" ? `-${mt(+pk.value)}` : `-${num(+pk.value)}%`; L.push({ k: "code", big: v, ti: pk.first ? _("على أول طلب", "On your first order") : _("بكود خصم", "With a code"), tx: [pk.min > 0 ? _(`للطلبات من ${mt(pk.min)}`, `On orders from ${mt(pk.min)}`) : "", _("اكتب الكود في السلة.", "Type the code in your bag.")].filter(Boolean).join(_("، ", ". ")), code: String(pk.code).toUpperCase(), u: pk.until > now ? pk.until : 0 }); }
  const wc = welCode(); if (wc && !L.some(x => x.code === wc)) L.push({ k: "code", big: wc, ti: _("كود الترحيب", "Welcome code"), tx: esc(_(O("wtext", ["خصم على أول طلب ليك. اكتب الكود ده في السلة.", "A discount on your first order. Type this code in your bag."]))), code: wc, word: 1 });
  const s = SH.ship || {}; if (s.over > 0 && s.mode !== "ask") L.push({ k: "ship", big: mt(s.over), ti: _("التوصيل مجاني", "Free delivery"), tx: _(`لما طلبك يعدّي ${mt(s.over)}.`, `When your order passes ${mt(s.over)}.`), act: `<a class="fkofa" href="${url("list", "all")}" data-a="go:list:all">${_("اتسوق", "Shop")}</a>` });
  return L.slice(0, 3); };
const offCd = u => u ? `<p class="fkofc" data-u="${u}" role="timer" aria-label="${_("فاضل على نهاية العرض", "Time left in the offer")}">${_("بيخلص بعد", "Ends in")} <b></b></p>` : "";
const offSec = () => { const L = offL(); if (!L.length) return ""; return `<section class="fkw fksec fkoffs" aria-labelledby="fkofh">${head(esc(_(O("offT", ["عروض شغالة دلوقتي", "Running now"]))), "", "", "fkofh")}<div class="fkofl n${L.length}">${L.map((x, i) => `<article class="fkof t${i}${x.pic ? " pic" : ""}"><div class="fkoft"><b class="fkofb${x.word ? " w" : ""}" dir="${x.word ? "ltr" : "auto"}">${x.big}</b><h3>${x.ti}</h3><p>${x.tx}</p>${offCd(x.u)}${x.code ? `<div class="fkcode"><code dir="ltr">${esc(x.code)}</code><button class="fkofa" data-a="fkcopy:${esc(x.code)}">${ic("copy")} ${_("انسخ الكود", "Copy code")}</button></div>` : x.act || ""}</div>${x.pic ? `<span class="fkofp" aria-hidden="true">${im(x.pic, "", "", "200px")}</span>` : ""}</article>`).join("")}</div></section>`; };
const allBand = () => t.P.length ? `<section class="fkw fksec">${head(_("كل القطع", "Everything"), t.P.length > 8 ? `href="${url("list", "all")}" data-a="fkclr"` : "")}${grid(t.P.slice(0, 8))}</section>` : `<section class="fkw fksec"><p class="mutp">${_("القطع لسه بتتجهّز.", "The pieces are on their way.")}</p></section>`;
const soc = () => { const so = SH.social || {}, l = [["fb", "sfb", "Facebook"], ["ig", "sig", "Instagram"], ["tt", "stt", "TikTok"], ["yt", "syt", "YouTube"], ["th", "sth", "Threads"]].filter(x => so[x[0]]); return l.length ? `<div class="fkso0">${l.map(x => `<a class="ic" href="${esc(so[x[0]])}" target="_blank" rel="noopener" aria-label="${x[2]}">${ico(x[1])}</a>`).join("")}</div>` : ""; };
const newsForm = () => `<form class="fknf" data-s="news"><input type="tel" inputmode="tel" dir="ltr" autocomplete="tel" maxlength="20" placeholder="${_("رقم موبايلك", "Your mobile number")}" aria-label="${_("رقم الموبايل", "Mobile number")}"><button class="cta fkcta">${ico("wa")} ${_("اشترك", "Subscribe")}</button><p class="err" role="alert"></p></form>`;

/* ---- the list: filters kept while the customer moves around; 2/3/4 a row ---- */
const F = { at: "", cs: [], mt: "", fn: "", k: "", mk: 0, out: 0, lo: 0, hi: 0, so: "", pg: 1 };
const clrF = () => { F.cs = []; F.mt = F.fn = F.k = ""; F.mk = F.out = 0; F.lo = F.hi = 0; F.pg = 1; };
const lbase = a => window.inCat(a || "all");
const fit = (l, skip) => { const subs = F.cs.length && skip !== "c" ? F.cs.map(c => new Set(window.inCat(c))) : null; return window.filt(l, { k: skip === "k" ? "" : F.k, lo: skip === "p" ? 0 : F.lo, hi: skip === "p" ? 0 : F.hi }).filter(p => (!subs || subs.some(z => z.has(p))) && (skip === "mt" || !F.mt || matOf(p).includes(F.mt)) && (skip === "fn" || !F.fn || finOf(p).includes(F.fn)) && (skip === "mk" || !F.mk || !daysOf(p)) && (!F.out || p.av)); };
const nF = () => [F.cs.length, F.mt, F.fn, F.k, F.mk, F.out, F.lo, F.hi].filter(Boolean).length;
const rng = l => { let lo = Infinity, hi = 0; l.forEach(p => { lo = Math.min(lo, p.lo); hi = Math.max(hi, p.hi); }); return lo === Infinity ? [0, 0] : [Math.floor(lo / 10) * 10, Math.ceil(hi / 10) * 10]; };
const fold = (k, ti, body, open) => body ? `<details class="fkfg" data-f="${k}"${(S.ui.fkfo || {})[k] === false ? "" : open === false && !(S.ui.fkfo || {})[k] ? "" : " open"}><summary data-a="fkfold:${k}">${ti}${ico("down", "fkdn")}</summary><div class="fkfb0">${body}</div></details>` : "";
const chk = (a, pressed, label, n, dis) => `<button class="fkck" data-a="${a}" aria-pressed="${!!pressed}"${dis ? " disabled" : ""}><i aria-hidden="true">${ico("check")}</i><span>${label}</span>${n != null ? `<small>${num(n)}</small>` : ""}</button>`;
const KA = []; const ki = v => { let i = KA.indexOf(v); if (i < 0) { KA.push(v); i = KA.length - 1; } return i; };
const filtH = a => {
  const B0 = lbase(a), k = CATS[a], subs = k ? k.sub.filter(s => window.inCat(s.id).length) : a === "all" || a === "sale" ? t.cats.filter(c => B0.some(p => p.cs.includes(c.id) || (CATS[p.c] && CATS[p.c].p === c.id))) : [];
  const Lc = fit(B0, "c"), [lo, hi] = rng(B0);
  let h = "";
  if (subs.length > 1) { const more = subs.length > 5 && !S.ui.fkcm && !subs.slice(5).some(s => F.cs.includes(s.id)); h += fold("c", _("الأقسام", "Sections"), (more ? subs.slice(0, 5) : subs).map(s => { const z = new Set(window.inCat(s.id)), n = Lc.filter(p => z.has(p)).length; return chk("fkfc:" + s.id, F.cs.includes(s.id), E(s.n), n, !n && !F.cs.includes(s.id)); }).join("") + (more ? `<button class="lk fksm" data-a="fkcm">${_(`اعرض أكتر (${num(subs.length - 5)})`, `Show ${num(subs.length - 5)} more`)}</button>` : "")); }
  const mts = MAT.map(x => ({ x, n: fit(B0, "mt").filter(p => matOf(p).includes(x[0])).length })).filter(o => o.n || F.mt === o.x[0]); if (mts.length) h += fold("mt", _("الخامة", "Material"), mts.map(o => chk("fkfmt:" + o.x[0], F.mt === o.x[0], _(o.x[1], o.x[2]), o.n)).join(""));
  const fns = FIN.map(x => ({ x, n: fit(B0, "fn").filter(p => finOf(p).includes(x[0])).length })).filter(o => o.n || F.fn === o.x[0]); if (fns.length) h += fold("fn", _("التشطيب", "Finish"), fns.map(o => chk("fkffn:" + o.x[0], F.fn === o.x[0], _(o.x[1], o.x[2]), o.n)).join(""));
  const kl = new Map(); fit(B0, "k").forEach(p => colsOf(p).forEach(v => { const e = kl.get(v[0]) || kl.set(v[0], { v, n: 0 }).get(v[0]); e.n++; }));
  if (kl.size > 1 || F.k) h += fold("k", _("اللون", "Colour"), `<div class="fkfk">${[...kl.values()].map(o => `<button data-a="fkfk:${ki(o.v[0])}" aria-pressed="${F.k === o.v[0]}" title="${E(o.v)}"><i style="--c:${esc(o.v[2] || "transparent")}"></i><span>${E(o.v)}</span></button>`).join("")}</div>`);
  const mk = B0.filter(p => daysOf(p)).length; if ((mk && mk < B0.length) || F.mk) h += fold("mk", _("التصنيع", "Making"), chk("fkfmk", F.mk, _("جاهزة من غير انتظار", "Ready, no waiting"), fit(B0, "mk").filter(p => !daysOf(p)).length));
  h += fold("av", _("التوفر", "Availability"), chk("fkfout", F.out, _("المتوفر بس", "In stock only"), fit(B0, "").filter(p => p.av).length));
  if (hi > lo) h += fold("p", _("السعر", "Price"), `<div class="fkrg" style="--a:${((F.lo || lo) - lo) / (hi - lo) * 100}%;--b:${((F.hi || hi) - lo) / (hi - lo) * 100}%"><i></i><input type="range" min="${lo}" max="${hi}" step="10" value="${F.lo || lo}" data-i="fkpr:lo" data-c="fkpc:lo" aria-label="${_("أقل سعر", "Lowest price")}"><input type="range" min="${lo}" max="${hi}" step="10" value="${F.hi || hi}" data-i="fkpr:hi" data-c="fkpc:hi" aria-label="${_("أعلى سعر", "Highest price")}"></div><p class="fkpv0"><span>${_("من", "From")} <b id="fkplo">${mt(F.lo || lo)}</b></span><span>${_("لـ", "To")} <b id="fkphi">${mt(F.hi || hi)}</b></span></p>`);
  return h;
};
const PER = 12;
const pages = (n, pg, per) => { const c = Math.ceil(n / per); if (c < 2) return ""; const L = []; for (let i = 1; i <= c; i++) if (i === 1 || i === c || Math.abs(i - pg) <= 1) L.push(i); else if (L[L.length - 1] !== "…") L.push("…"); return `<nav class="fkpg" aria-label="${_("الصفحات", "Pages")}"><button class="ic" data-a="fkpg:${pg - 1}"${pg > 1 ? "" : " disabled"} aria-label="${_("الصفحة اللي قبلها", "Previous page")}">${ico("back", "fl")}</button>${L.map(i => i === "…" ? `<span>…</span>` : `<button data-a="fkpg:${i}" aria-current="${i === pg}">${num(i)}</button>`).join("")}<button class="ic" data-a="fkpg:${pg + 1}"${pg < c ? "" : " disabled"} aria-label="${_("الصفحة اللي بعدها", "Next page")}">${ico("next", "fl")}</button></nav>`; };
const chipsOn = () => { const L = []; F.cs.forEach(c => { if (CATS[c]) L.push([E(CATS[c].n), "fkfc:" + c]); }); if (F.mt) L.push([nameL(MAT, F.mt), "fkfmt:" + F.mt]); if (F.fn) L.push([nameL(FIN, F.fn), "fkffn:" + F.fn]); if (F.k) L.push([esc(F.k), "fkfk:" + ki(F.k)]); if (F.mk) L.push([_("جاهزة من غير انتظار", "Ready, no waiting"), "fkfmk"]); if (F.out) L.push([_("المتوفر بس", "In stock only"), "fkfout"]); if (F.lo || F.hi) L.push([`${mt(F.lo || rng(lbase(S.arg))[0])} – ${mt(F.hi || rng(lbase(S.arg))[1])}`, "fkfp"]); return L.length ? `<div class="fkch">${L.map(x => `<button data-a="${x[1]}">${x[0]} ${ico("x")}</button>`).join("")}<button class="lk" data-a="fkclr0">${_("امسح الكل", "Clear all")}</button></div>` : ""; };
const dens = () => { const g = S.ui.fkg || ""; return `<div class="fkdv" role="group" aria-label="${_("طريقة العرض", "View")}">${[["2", "grid2"], ["3", "grid3"], ["4", "grid4"]].map(x => `<button class="ic fkdg" data-a="fkg:${x[0]}" aria-pressed="${g === x[0] || (!g && x[0] === "3")}" aria-label="${_(`${x[0]} في الصف`, `${x[0]} a row`)}">${ic(x[1])}</button>`).join("")}</div>`; };
const listIn = a => {
  let all = sortBy(fit(lbase(a)), F.so); if (S.ui.fkFeat && !F.so) all = [...all.filter(p => p.ft), ...all.filter(p => !p.ft)]; const n = all.length, c = Math.max(1, Math.ceil(n / PER)); if (F.pg > c) F.pg = c; const pg = F.pg, from = (pg - 1) * PER, l = all.slice(from, from + PER);
  return `<div class="fktl"><button class="fkfo" data-a="fkfil">${ic("filt")} ${_("فلترة", "Filter")}${nF() ? ` <b>${num(nF())}</b>` : ""}</button><p class="fkct" aria-live="polite">${n ? nP(n) : _("مافيش نتايج", "No results")}</p>${dens()}<label class="fkso">${ic("sort")}<span class="sr">${_("الترتيب", "Sort")}</span><select data-c="fkso" aria-label="${_("الترتيب", "Sort")}">${SORTS.map(y => `<option value="${y[0]}"${F.so === y[0] ? " selected" : ""}>${_(y[1], y[2])}</option>`).join("")}</select>${ico("down", "fkdn")}</label></div>${chipsOn()}${n ? grid(l, S.ui.fkg || "") + pages(n, pg, PER) : `<div class="fkemp">${ic("mirror", "fkei")}<p>${_("مافيش قطع بالاختيارات دي.", "Nothing matches these choices.")}</p>${nF() ? `<button class="gho" data-a="fkclr0">${_("امسح الاختيارات", "Clear the choices")}</button>` : ""}</div>`}`;
};
const filtSheet = () => `<div class="in fkfsh">${filtH(S.arg) || `<p class="mutp">${_("مافيش فلاتر هنا.", "No filters here.")}</p>`}</div><div class="fkffo"><button class="gho" data-a="fkclr1"${nF() ? "" : " disabled"}>${_("امسح", "Clear")}</button><button class="cta fkcta" data-a="close">${_(`اعرض النتايج (${num(fit(lbase(S.arg)).length)})`, `Show results (${num(fit(lbase(S.arg)).length)})`)}</button></div>`;

/* ---- a piece's page ---- */
const ui = p => S.ui.fkP === p.id ? S.ui.fk0 : (S.ui.fkP = p.id, S.ui.fk0 = { i: null, q: mnOf(p) });
const galL = p => p.im.filter(Boolean).slice(0, 12);
const galAt = p => { const u = ui(p), L = galL(p); if (u.i != null && L[u.i]) return u.i; const x = window.imOf(p, sel(p)), k = x ? L.findIndex(y => y.p === x.p) : -1; return k < 0 ? 0 : k; };
const vImg = p => { const ci = colI(p), s = sel(p); if (ci < 0 || !s[ci]) return null; const v = p.vs.find(x => x.vals[ci] === s[ci] && x.im); return v && !galL(p).some(y => y.p === v.im) ? { p: v.im, w: 1, h: 1, a: pnt(p) } : null; };
const gal = p => { const L = galL(p), vi = vImg(p), k = galAt(p), x = vi || L[k]; return `<div class="fkga${L.length > 1 ? "" : " one"}">${x ? `<figure class="fkgm"><button data-a="zoom:${p.id}:${Math.max(0, p.im.findIndex(y => y && y.p === x.p))}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(x, pnt(p), "", "(min-width:1000px) 50vw, 100vw")}</button>${flag(p, varOf(p, sel(p)))}${L.length > 1 ? `<button class="ic fkgn p" data-a="fkgn:-1" aria-label="${_("الصورة اللي قبلها", "Previous picture")}">${ico("back", "fl")}</button><button class="ic fkgn n" data-a="fkgn:1" aria-label="${_("الصورة اللي بعدها", "Next picture")}">${ico("next", "fl")}</button>` : ""}</figure>` : `<figure class="fkgm">${noPic(p, 1)}${flag(p, null)}</figure>`}${L.length > 1 ? `<div class="fkthm" data-k="fkthm">${L.map((y, j) => `<button data-a="fkgi:${j}" aria-pressed="${!vi && j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(y, "", "", "100px")}</button>`).join("")}</div>` : ""}</div>`; };
/* the piece's card, like a label beside it in a gallery: size, material, finish, making, assembly, warranty, as the owner wrote them */
const label = p => { const x = X(p), L = [], d = dimsT(p), n = daysOf(p), a = asmOf(p);
  if (d) L.push([_("الأبعاد", "Size"), d + `<small>${_("العرض × العمق × الارتفاع", "width × depth × height")}</small>`]);
  if (matOf(p).length) L.push([_("الخامة", "Material"), esc(matOf(p).map(k => nameL(MAT, k)).join(_("، ", ", ")))]);
  if (finOf(p).length) L.push([_("التشطيب", "Finish"), `<span class="fkfins">${finOf(p).map(k => `<i class="fkfin ${k}" aria-hidden="true"></i>${esc(nameL(FIN, k))}`).join(" ")}</span>`]);
  if (n) L.push([_("التصنيع", "Making"), _(`بيتصنع بالطلب في ${nD(n)}`, `Made to order in ${nD(n)}`)]);
  if (a) L.push([_("التركيب", "Assembly"), _(a[1], a[2])]);
  if (has2(x.warr)) L.push([_("الضمان", "Warranty"), esc(tx2(x.warr))]);
  return L.length ? `<section class="fklab" aria-label="${_("كارت القطعة", "The piece's card")}"><h2>${_("كارت القطعة", "The piece's card")}</h2><dl>${L.map(y => `<div><dt>${y[0]}</dt><dd>${y[1]}</dd></div>`).join("")}</dl></section>` : ""; };
const facts = p => { const L = [], k = CATS[p.c]; if (k) L.push([_("القسم", "Section"), E(k.n)]); DIML.forEach(y => { const v = cm(p, y[0]); if (v) L.push([_(y[1], y[2]), `${num(v)} ${_("سم", "cm")}`]); }); if (matOf(p).length) L.push([_("الخامة", "Material"), matOf(p).map(k0 => nameL(MAT, k0)).join(_("، ", ", "))]); if (finOf(p).length) L.push([_("التشطيب", "Finish"), finOf(p).map(k0 => nameL(FIN, k0)).join(_("، ", ", "))]); if (daysOf(p)) L.push([_("التصنيع", "Making"), _(`بالطلب في ${nD(daysOf(p))}`, `To order, ${nD(daysOf(p))}`)]); if (asmOf(p)) L.push([_("التركيب", "Assembly"), _(asmOf(p)[1], asmOf(p)[2])]); if (has2(X(p).warr)) L.push([_("الضمان", "Warranty"), esc(tx2(X(p).warr))]); return L; };
const relL = p => { const own = p.rel.map(P).filter(x => x && x.av && x !== p); if (own.length) return own.slice(0, 12); const z = new Set(window.inCat(p.top || p.c)); return t.P.filter(x => x !== p && x.av && z.has(x)).sort((a, b) => b.sd - a.sd).slice(0, 12); };
const totH = p => { const u = ui(p), v = varOf(p, sel(p)), base = v ? v.pr : p.pr, had = C().filter(l => l.id === p.id).reduce((s, l) => s + l.q, 0); return `<p class="fkpt0"><span>${num(u.q)} × ${m(base)}</span><b>${m(base * u.q)}</b></p>${had ? `<p class="fkhad">${_(`في سلتك ${num(had)} منها`, `${num(had)} already in your bag`)}</p>` : ""}`; };
const qtyBox = p => { const u = ui(p); return `<div class="fkqx"><label for="fkpq">${_("الكمية", "Quantity")}</label><div class="fkqxr"><span class="fkqs"><button class="ic" data-a="fkq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><input id="fkpq" type="text" inputmode="numeric" dir="ltr" maxlength="3" autocomplete="off" value="${u.q}" data-i="fkpq" data-c="fkpqc" aria-label="${_("الكمية", "Quantity")}"><button class="ic" data-a="fkq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><div id="fkpt" aria-live="polite">${totH(p)}</div></div></div>`; };
const tabs = p => { const k = S.ui.fktab || "d", f = facts(p), d = descr(p), sp = specs(p), x = X(p), care = has2(x.care); const T0 = [["d", _("الوصف", "Description")], ...(f.length || sp || care ? [["s", _("التفاصيل والعناية", "Details & care")]] : []), ["r", _("التقييمات", "Reviews") + (p.rv ? ` (${num(p.rv)})` : "")]], cur0 = T0.some(y => y[0] === k) ? k : "d";
  const panel = (id, body) => `<div class="fktp" role="tabpanel" id="fktp-${id}" aria-labelledby="fktb-${id}"${cur0 === id ? "" : " hidden"}>${body}</div>`;
  return `<section class="fkw fktabs"><div class="fktbh" role="tablist">${T0.map(y => `<button role="tab" id="fktb-${y[0]}" data-a="fktab:${y[0]}" aria-selected="${y[0] === cur0}" aria-controls="fktp-${y[0]}">${y[1]}</button>`).join("")}</div>${panel("d", d || (p.full ? `<p class="mutp">${_("مافيش وصف لسه.", "No description yet.")}</p>` : `<div class="fksk0" aria-hidden="true"><i></i><i></i><i></i></div>`))}${f.length || sp || care ? panel("s", `${f.length ? `<table class="tbl fkfx0"><tbody>${f.map(y => `<tr><th>${y[0]}</th><td>${y[1]}</td></tr>`).join("")}</tbody></table>` : ""}${care ? `<p class="fkcr0">${ic("star4")}<span><b>${_("العناية بيها", "Care")}</b>${esc(tx2(x.care))}</span></p>` : ""}${sp}`) : ""}${panel("r", revBox(p) || `<p class="mutp">${_("لسه مفيش تقييمات للقطعة دي.", "No reviews for this piece yet.")}</p>`)}</section>`; };
const bbT = p => { const v = varOf(p, sel(p)); return `${m((v ? v.pr : p.pr) * ui(p).q)}<small>${num(ui(p).q)} × ${pn(p)}</small>`; };
const buyBar = p => p.av && !CATL ? `<div class="fkbb" id="fkbb"><p id="fkbbt">${bbT(p)}</p><button class="cta fkcta" data-a="fkbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : "";
const pdp = p => {
  const s = sel(p), v = varOf(p, s), k = CATS[p.c], up = k && k.p && CATS[k.p], st = stockLine(p, v), d0 = _(p.d) ? String(_(p.d)).split("\n")[0] : "", pc = off(p, v);
  const status = !p.av ? `<p class="fkav0 no">${_("خلصت الكمية دلوقتي", "Sold out now")}</p>` : st || "";
  return `<div class="fkw">${crumb([...(up ? [ll(up.id, "", E(up.n))] : []), ...(k ? [ll(k.id, "", E(k.n))] : []), `<b>${pn(p)}</b>`])}</div><div class="fkw fkpd"><div class="fkpv">${gal(p)}</div><div class="fkpb">${k ? ll(k.id, "fkkl", E(k.n)) : ""}<h1 class="fkpn">${pn(p)}</h1>${p.rv ? `<button class="fkrw lk" data-a="fktab:r:1">${stars(p.rt)}<small>${_(`${num(p.rv)} تقييم`, `${num(p.rv)} reviews`)}</small></button>` : ""}<div class="fkprl">${pr(p, s)}${pc ? `<b class="fkof0">-${num(pc)}%</b>` : ""}</div>${cd(p.u)}${status}${d0 ? `<p class="fksd0">${esc(d0.slice(0, 240))}</p>` : ""}${optsUI(p)}${p.av && !CATL ? `${qtyBox(p)}<div class="fkbuy"><button class="cta fkcta" data-a="fkbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button>${heart(p, "ic fksq")}</div><button class="gho w fknow" data-a="fknow:${p.id}">${_("اطلب دلوقتي", "Order now")}</button>` : ""}${waBuy(p)}${label(p)}${promise()}<div class="fkshr"><span>${_("شارك", "Share")}:</span>${share(p)}<button class="lk" data-a="ask:${p.id}">${ico("chat")} ${_("اسأل عن القطعة", "Ask about it")}</button></div></div></div>${tabs(p)}${(() => { const r = relL(p); return r.length ? `<section class="fkw fksec">${head(_("يليق معاها", "Goes well with it"))}${rail("rrel", r)}</section>` : ""; })()}${buyBar(p)}`;
};
const pdpFix = p => { const e = $("fkpt"); if (e) e.innerHTML = totH(p); const b = $("fkbbt"); if (b) b.innerHTML = bbT(p); };
const setQ = (p, n, typed) => { const u = ui(p), v = varOf(p, sel(p)), c = cap(p, v); n = Math.floor(+digits(n) || 0); if (n > c) { n = c; toast(_(`أقصى كمية ${num(c)}`, `Most you can order: ${num(c)}`)); } u.q = Math.max(mnOf(p), n); if (!typed) { const i = $("fkpq"); if (i) i.value = u.q; } if (sheetOpen()) RS(); else pdpFix(p); };

/* ---- the bag: how long the pieces made to order take, what completes a «بكدج», the totals from the server ---- */
const govSel = () => { const G = window.GEO_ ? window.GEO_() : null; return `<label class="fl fkgv">${_("الشحن لـ", "Deliver to")}<select data-c="fkgov" aria-label="${_("المحافظة", "Governorate")}"><option value="">${_("اختار المحافظة", "Choose the governorate")}</option>${(G || []).map(x => { const z = (SH.ship.zones || []).find(y => y.g === x.id); return `<option value="${x.id}"${+S.co.gov === x.id ? " selected" : ""}${z && z.off ? " disabled" : ""}>${E(x.n)}${z && z.off ? _(" (مابنوصّلش)", " (no delivery)") : ""}</option>`; }).join("")}</select></label>`; };
const cpnBox = () => { const b = bill(); return `<div class="fkcp"><label for="cp">${_("معاك كود خصم؟", "Have a coupon?")}</label><div class="fkcpf"><input id="cp" value="${esc(S.cpn || "")}" placeholder="${_("الكود", "The code")}" autocomplete="off"${b.cpn ? " readonly" : ""}><button class="gho" data-a="cpn">${b.cpn ? _("شيل الكود", "Remove") : _("طبّق", "Apply")}</button></div>${S.qErr && S.cpn && !b.cpn ? `<p class="err">${esc(said(S.qErr))}</p>` : ""}</div>`; };
const makeHint = L => { const dd = L.map(l => P(l.id)).filter(Boolean).map(daysOf).filter(Boolean); return dd.length ? `<p class="fkmk">${ic("saw")}<span>${_(`في سلتك قطع بتتصنع بالطلب: الطلب بيجهز في حوالي ${nD(Math.max(...dd))}، وبعدها التوصيل.`, `Your bag has pieces made to order: the order is ready in about ${nD(Math.max(...dd))}, then delivery.`)}</span></p>` : ""; };
const packHint = L => { const ids = new Set(L.map(l => String(l.id))); return packs().map(x => { const inn = x.l.filter(p => ids.has(p.id)), miss = x.l.filter(p => !ids.has(p.id)); if (!inn.length) return ""; if (!miss.length) return `<p class="fkph ok">${ic("box")}<span>${_(`«${esc(_(x.o.n))}» كامل في سلتك: بيتحسب بسعره.`, `“${esc(_(x.o.n))}” is complete: it's charged at its price.`)}</span></p>`; return `<div class="fkph">${ic("box")}<span>${_(`ضيف ${miss.map(p => "«" + pnt(p) + "»").join(" و")} وخد «${esc(_(x.o.n))}» كله بـ ${m(x.o.r.price)}.`, `Add ${miss.map(p => "“" + pnt(p) + "”").join(" and ")} and get “${esc(_(x.o.n))}” for ${m(x.o.r.price)}.`)}</span><span class="fkphb">${miss.map(p => `<button class="gho sm" data-a="fkadd:${p.id}">${ico("plus")} ${pn(p)}</button>`).join("")}</span></div>`; }).join(""); };
const cartP = () => {
  const L = C(); if (!L.length) return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]))}<div class="fkw fkemp big">${ic("sofa", "fkei")}<p>${_("السلة فاضية لسه.", "Your bag is empty.")}</p><a class="cta fkcta" href="${url("list", "all")}" data-a="go:list:all">${_("اتسوّق دلوقتي", "Shop now")}</a></div>${seenSec()}`;
  return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]), nP(cn()))}<div class="fkw fkcart"><div class="fkcl0">${makeHint(L)}${packHint(L)}<ul class="fkln">${L.map(l => { const p = P(l.id); return `<li class="fklr${l.err ? " bad" : ""}"><a class="fkli" ${lnk(p)}>${im(l.im || p.im[0], "", "", "110px")}</a><div class="fklt"><a class="fklnm" ${lnk(p)}>${pn(p)}</a>${(l.o || []).length ? `<small>${(l.o || []).map(x => esc(_(x))).join(_("، ", ", "))}</small>` : ""}${dimsT(p) ? `<small class="fkld">${dimsT(p)}</small>` : ""}<span class="fklp">${l.old > l.pr ? `<s>${m(l.old)}</s> ` : ""}${m(l.pr)}</span>${l.err ? `<small class="err">${errT(l.err)}</small>` : ""}</div><div class="fklq"><span class="stp fklqs"><button data-a="q:${l.i}:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${num(l.q)}</b><button data-a="q:${l.i}:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><b>${m(l.pr * l.q)}</b></div><button class="ic fklx" data-a="fkrm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("trash")}</button></li>`; }).join("")}</ul><div class="fkcb"><a class="gho fkcon" href="${url("list", "all")}" data-a="go:list:all">${ico("back", "fl")} ${_("كمّل تسوّق", "Continue shopping")}</a></div>${upBox(3)}</div><aside class="fktot"><h2>${_("ملخّص الطلب", "Order summary")}</h2>${freeBar()}${govSel()}${cpnBox()}${totals()}<button class="cta fkcta w" data-a="bagco">${_("كمّل الطلب", "Checkout")}</button>${waCart()}</aside></div>`;
};

/* ---- the footer, and on a phone a bar of the main ways ---- */
const dock = () => { const v = S.view, I0 = (a, ic0, h, x) => `<a ${a}${x ? ` ${x}` : ""}>${ic(ic0)}<span>${h}</span></a>`; return `<nav class="fkdk" aria-label="${_("التنقل", "Navigation")}">${I0(`href="${url("home")}" data-a="go:home"`, "home", _("الرئيسية", "Home"), v === "home" ? 'aria-current="page"' : "")}${I0(t.cats.length > 1 ? `href="${url("cats")}" data-a="go:cats"` : `href="${url("list", "all")}" data-a="go:list:all"`, "cats", _("الأقسام", "Shop"), v === "cats" || v === "list" ? 'aria-current="page"' : "")}<button data-a="search">${ico("search")}<span>${_("بحث", "Search")}</span></button><a href="${url("fav")}" data-a="go:fav"${v === "fav" ? ' aria-current="page"' : ""}>${ico("heart")}<span>${_("المفضلة", "Wish list")}</span><i class="fkfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${CATL ? "" : `<button class="bagb" data-a="cart"${v === "cart" ? ' aria-current="page"' : ""}>${ico("bag")}<span>${_("السلة", "Bag")}</span><i class="n" data-n hidden>0</i></button>`}</nav>`; };
const ft0 = v => {
  const f = LK().footer || {}, pp = f.parts || {}, c = SH.contact || {}, lg = SH.legal || {}, pages0 = (SH.pages || []).filter(x => x.f), links = (f.links || []).filter(x => x.on !== false);
  const news = SH.news ? `<div class="fknw"><div class="fkw"><div><b>${_("القطع الجديدة والعروض", "New pieces and offers")}</b><small>${_("على الواتساب أول بأول", "On WhatsApp as they come")}</small></div>${newsForm()}</div></div>` : "";
  const col = (ti, body) => body ? `<div class="fkfc0"><h4>${ti}</h4><ul>${body}</ul></div>` : "";
  const li = h => `<li>${h}</li>`;
  const shop = (links.length ? links.map(x => li(mLink(x.t === "cat" && CATS[x.id] ? { cat: CATS[x.id] } : x))) : t.cats.slice(0, 6).map(k => li(ll(k.id, "", E(k.n))))).join("") + (sale().length ? li(ll("sale", "", _("العروض", "Offers"))) : "");
  const mine = [li(`<a href="${url("fav")}" data-a="go:fav">${_("المفضلة", "Wish list")}</a>`), CATL ? "" : li(`<a href="${url("cart")}" data-a="cart">${_("السلة", "Bag")}</a>`), (S.cmp || []).length ? li(`<a href="${url("compare")}" data-a="go:compare">${_("المقارنة", "Compare")}</a>`) : "", CATL ? "" : li(`<a href="${url("track")}" data-a="go:track">${_("طلبي فين؟", "Track my order")}</a>`), SH.acct ? li(`<a href="${url("account")}" data-a="go:account">${_("حسابي", "My account")}</a>`) : "", window.RW ? window.RW.foot() : ""].join("");
  const info = pages0.map(x => li(`<a href="${url("page", x.s)}" data-a="go:page:${x.s}">${E(x.t)}</a>`)).join("");
  const ct = [c.address ? li(`<span class="fkbi">${ico("pin")}</span><span>${esc(c.address)}</span>`) : "", c.phone ? li(`<span class="fkbi">${ico("phone")}</span><a href="tel:${esc(c.phone)}" dir="ltr">${esc(c.phone)}</a>`) : "", c.wa ? li(`<span class="fkbi">${ico("wa")}</span><a href="${wa()}" target="_blank" rel="noopener">${_("واتساب", "WhatsApp")}</a>`) : "", c.email ? li(`<span class="fkbi">${ic("mail")}</span><a href="mailto:${esc(c.email)}" dir="ltr">${esc(c.email).replace("@", "<wbr>@")}</a>`) : "", c.hours ? li(`<span class="fkbi">${ico("clock")}</span><span>${esc(c.hours)}</span>`) : ""].join("");
  const so = soc();
  const about = pp.about !== false && _(f.about || ["", ""]) ? `<div class="fkfc0 fkfa">${brand("fkwm")}<p>${E(f.about)}</p>${pp.social !== false ? so : ""}</div>` : pp.social !== false && so ? `<div class="fkfc0 fkfa">${brand("fkwm")}${so}</div>` : "";
  return `<footer class="fkft">${news}<div class="fkw fkfg0">${about}${pp.links !== false ? col(_("الأقسام", "Sections"), shop) : ""}${col(_("طلباتك", "Your orders"), mine)}${col(_("معلومات", "Information"), info)}${pp.contact !== false && ct ? `<div class="fkfc0 fkfct"><h4>${_("كلّمنا", "Contact us")}</h4><ul>${ct}</ul></div>` : ""}</div><div class="fkfb"><div class="fkw"><p class="leg">${lg.seller ? `${_("البايع", "Seller")}: ${esc(lg.seller)}${lg.address ? "، " + esc(lg.address) : ""}${lg.phone ? " · " + esc(lg.phone) : ""}${lg.reg ? ` · ${_("سجل تجاري", "Commercial register")} ${esc(lg.reg)}` : ""}${lg.tax ? ` · ${_("بطاقة ضريبية", "Tax card")} ${esc(lg.tax)}` : ""}<br>` : ""}<span>© ${esc(_(SH.name))} · ${_("متجر على", "A store on")} <a href="https://sellystore.online" target="_blank" rel="noopener">SellyStore</a></span></p>${pp.pay !== false && !CATL && (!SH.pay || SH.pay.cod) ? `<p class="payk">${ico("cash")} ${_("الدفع كاش عند الاستلام", "Cash on delivery")}</p>` : ""}</div></div>${v === "p" || v === "co" ? "" : dock()}</footer>`;
};

/* ---- the quick chooser (a colour or a size to pick before adding) ---- */
const qv = p => { const s = sel(p); return `<div class="in fkqw"><a class="fkqvi" ${lnk(p)}>${(vImg(p) || p.im[0]) ? im(vImg(p) || window.imOf(p, s) || p.im[0], pnt(p), "", "320px") : noPic(p)}</a><div class="fkqvb"><div class="fkprl">${pr(p, s)}</div>${subL(p)}${optsUI(p)}${p.av ? `${qtyBox(p)}<div class="fkbuy"><button class="cta fkcta" data-a="fkbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : ""}<a class="lk" ${lnk(p)}>${_("كل التفاصيل", "Full details")} ${ico("next", "fl")}</a></div></div>`; };
const bump = () => QA("#st .bagb .n").forEach(e => { e.classList.remove("fkbump"); void e.offsetWidth; e.classList.add("fkbump"); });
const added = (p, n) => { bump(); toast(_(`اتضاف ${num(n)} من ${esc(pnt(p))} للسلة`, `${num(n)} × ${esc(pnt(p))} is in your bag`), _("شوف السلة", "View bag"), "cart"); };
const addOne = (p, el) => {
  if (!p) return; if (!p.av) return A.go("p", p.id); if (needsPick(p)) return t.act.fkqv(p.id);
  const c = el && el.closest && el.closest("[data-p],li,.fklkp"), n = mnOf(p); if (buy(p, { q: n, from: c && c.querySelector("img"), quiet: 1 })) { added(p, n); if (S.view === "cart") R(true); }
};
const welcome = () => { const code = welCode(); if (!code || BOOT.demo || ls.get("fk-wel", 0) || $("fkwel") || S.view === "co") return; clearTimeout(welcome.t); welcome.t = setTimeout(() => { if ($("fkwel") || ls.get("fk-wel", 0) || S.view === "co" || !$("st")) return; const e = document.createElement("aside"); e.id = "fkwel"; e.className = "fkwel" + (botLeft() ? " r" : ""); e.setAttribute("role", "status"); e.setAttribute("aria-label", _("رسالة ترحيب", "Welcome")); e.innerHTML = `<button class="ic fkwx" data-a="fkwx" aria-label="${_("إغلاق", "Close")}">${ico("x")}</button><b>${_(`أهلاً بيك في ${esc(_(SH.name))}`, `Welcome to ${esc(_(SH.name))}`)}</b><p>${esc(_(O("wtext", ["خصم على أول طلب ليك. اكتب الكود ده في السلة.", "A discount on your first order. Type this code in your bag."])))}</p><div class="fkwlc"><code dir="ltr">${esc(code)}</code><button class="cta fkcta" data-a="fkuse:${esc(code)}">${_("حطّه في سلتي", "Use it")}</button></div><button class="lk fkwno" data-a="fkwx">${_("مش دلوقتي", "Not now")}</button>`; $("st").appendChild(e); if (innerWidth < 700) { e.classList.add("top"); const sc = $("sc"), pos = () => { if (!e.isConnected) { if (sc) sc.removeEventListener("scroll", pos); return; } const h = Q("#st .fkhd"); e.style.top = Math.max(8, (h ? h.getBoundingClientRect().bottom : 0) + 8) + "px"; }; pos(); if (sc) sc.addEventListener("scroll", pos, { passive: true }); } }, 2600); };
const botLeft = () => { try { const c = window.SellybotChat, b = c && c.host && c.host.shadowRoot.querySelector(".launcher").getBoundingClientRect(); return !!(b && b.width && b.left < innerWidth / 2); } catch (e) { return false; } };
const useCode = code => { S.cpn = code; ls.set("ss-cpn", code); S.qErr = null; requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); };
const SX = {}; let SV = "";
addEventListener("scroll", e => { const k = e.target && e.target.dataset && e.target.dataset.k; if (k) SX[k] = e.target.scrollLeft; }, true);
const rowsX = () => { const v = S.view + S.arg; if (v !== SV) { SV = v; for (const k in SX) delete SX[k]; } QA("#st [data-k]").forEach(e => { const k = e.dataset.k, c = Q("[aria-current=true],[aria-current=page],[aria-pressed=true],[aria-selected=true]", e); if (SX[k] != null) e.scrollLeft = SX[k]; else if (c && e.scrollWidth > e.clientWidth + 2) { const r = c.getBoundingClientRect(), q = e.getBoundingClientRect(); e.scrollLeft += r.left + r.width / 2 - q.left - q.width / 2; } }); };
const favMark = () => { const n = favN(); QA("#st [data-fn]").forEach(e => { e.textContent = num(n); e.hidden = !n; }); };
const reL = () => { if (S.view !== "list") return; const y = $("sc").scrollTop; R(true); $("sc").scrollTop = y; if (sheetOpen()) RS(); };
const toTop = () => { const e = Q("#st .fklist"), s = $("sc"); if (e && s && e.getBoundingClientRect().top < 0) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 80, behavior: still() ? "instant" : "smooth" }); };
const railFit = () => QA("#st .fkrt").forEach(r => { const f = () => { const w = r.scrollWidth - r.clientWidth, x = Math.abs(r.scrollLeft), p = r.parentNode.classList; p.toggle("fit", w <= 2); p.toggle("at0", x <= 2); p.toggle("at1", x >= w - 2); }; f(); if (!r._fk) { r._fk = 1; r.addEventListener("scroll", f, { passive: true }); } });
/* a menu that doesn't fit beside the name and the icons isn't cut: the menu button takes its place */
const navFit = () => { const h = Q("#st .fkhd"), n = Q("#st .fknav"); if (!h || !n) return; h.classList.remove("tight"); if (getComputedStyle(n).display !== "none" && n.scrollWidth > n.clientWidth + 2) h.classList.add("tight"); };
/* the one moment of motion nobody asked for: a band of light crosses the mirror's glass once a visit (never with motion off) */
const shine = () => { const r = Q("#st .fkhero.sh"); if (!r) return; if (still()) { r.classList.remove("sh"); return; } if (!SHT) SHT = Date.now(); clearTimeout(shine.t); shine.t = setTimeout(() => { const h = Q("#st .fkhero"); if (h) h.classList.remove("sh"); }, Math.max(0, 2400 - (Date.now() - SHT))); };
/* the owner's announcement lines move along the strip (the engine's bar, made a marquee) */
const ann = () => {
  const a = Q("#st .annb:not(.vac):not(.seab):not(.fkan)"); if (!a) return; const L = (a.textContent || "").split(/\s*[|•]\s*/).map(s => s.trim()).filter(Boolean); a.classList.add("fkan"); if (O("top", true) === false || L.length < 2) return;
  const n = document.createElement("div"); n.innerHTML = mqH(L.map(esc)); const x = n.firstElementChild; if (a.tagName === "A") { a.textContent = ""; a.appendChild(x); a.classList.add("fkmqa"); } else a.replaceWith(x);
};
/* the countdowns on the offer cards: from the end the owner set on a timed offer or a code, each second */
const tick = () => { const L = QA("#st .fkofc[data-u] b"); if (!L.length) return; const now = Date.now() / 1000; L.forEach(b => { const s = Math.max(0, Math.floor(+b.parentNode.dataset.u - now)), d = Math.floor(s / 86400), h = Math.floor(s % 86400 / 3600), mi = Math.floor(s % 3600 / 60), sc = s % 60, p2 = x => String(x).padStart(2, "0"); const v = (d ? _(`${num(d)} يوم و `, `${num(d)}d `) : "") + `${p2(h)}:${p2(mi)}:${p2(sc)}`; if (b.textContent !== v) b.textContent = v; if (s <= 0 && !b.dataset.end) { b.dataset.end = 1; setTimeout(() => { if (S.view === "home") R(true); }, 1500); } }); };
const goList = f => { closeS(true); clrF(); S.ui.fkFeat = 0; f(); F.at = "lall"; if (S.view === "list" && S.arg === "all") { F.pg = 1; R(true); toTop(); } else A.go("list", "all"); };
const swapCard = (c, p) => { const n = document.createElement("div"); n.innerHTML = card(p); c.replaceWith(n.firstElementChild); };

Object.assign(t, {
  init() {
    window.grid = grid; window.card = card; S.ui.fkg = ls.get("fakhama-g", "") || "";
    if (!window.__fakhamaK) { window.__fakhamaK = 1; addEventListener("resize", () => { if (S.view === "home") rowsX(); railFit(); }); setInterval(tick, 1000); if (document.fonts && document.fonts.addEventListener) document.fonts.addEventListener("loadingdone", () => navFit()); }
  },
  hd: () => `${topBar()}<header class="fkhd"><div class="fkw fkh0">${hb.menu()}${brand("fkwm")}${navL()}<div class="fkut">${hb.search()}<a class="ic fkfh" href="${url("fav")}" data-a="go:fav" aria-label="${_("المفضلة", "Wish list")}">${ico("heart")}<i class="fkfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${hb.lang()}${hb.theme()}${hb.bag()}</div></div></header>`,
  home: () => `${hero()}${roomsSec()}${sureSec()}${newSec()}${faqSec()}${row2Sec()}${bestSec()}${saleRow()}${lookSec()}${offSec()}${revSec()}<div class="fkw fksx">${secs(["cats", "best", "new", "sale", "slider", "marquee", ...(sureL().length >= 2 && O("sure", true) !== false ? ["trust"] : []), ...(O("faq", true) !== false && faqL().length >= 2 ? ["faq"] : [])])}</div>${t.P.length && !newL().length ? allBand() : ""}${seenSec()}`,
  list: a => {
    const k = CATS[a]; if (F.at !== "l" + a) { F.at = "l" + a; S.ui.fkFeat = 0; const keep = F.mt0; clrF(); F.so = a === "sale" ? "" : F.so; if (keep) { F.mt = keep; F.mt0 = ""; } }
    const ti = k ? E(k.n) : a === "sale" ? _("العروض", "Offers") : _("كل القطع", "Everything"), up = k && k.p && CATS[k.p];
    const fh = filtH(a);
    return `${band(ti, crumb([...(up ? [ll(up.id, "", E(up.n))] : []), `<b>${ti}</b>`]), k && _(k.d || ["", ""]) ? E(k.d) : "")}${a === "sale" ? `<div class="fkw">${campaign()}</div>` : ""}<div class="fkw fklist${fh ? "" : " nof"}">${fh ? `<aside class="fkfs" aria-label="${_("الفلاتر", "Filters")}"><div class="fkfsh0"><b>${ic("filt")} ${_("فلترة", "Filter")}</b>${nF() ? `<button class="lk" data-a="fkclr0">${_("امسح", "Clear")}</button>` : ""}</div>${fh}</aside>` : ""}<div class="fkli0" id="fkli">${listIn(a)}</div></div>`;
  },
  pdp,
  cart: cartP,
  ft0,
  got: () => { if (window.sheetOpen && sheetOpen()) RS(); },
  after(v) {
    rowsX(); railFit(); favMark(); ann(); welcome(); navFit(); requestAnimationFrame(navFit); tick();
    if (!navFit.on) { navFit.on = 1; let tm; window.addEventListener("resize", () => { clearTimeout(tm); tm = setTimeout(navFit, 120); }); }
    if (v === "home") { const r = Q("#st .fkhero.hs"); if (r) slider(r); shine(); }
    if (v === "cart" && C().length && !(window.GEO_ && window.GEO_())) geo().then(() => { if (S.view === "cart") R(true); }).catch(() => { });
  },
  act: {
    fkadd: (id, el) => addOne(P(id), el),
    add: (id, el) => addOne(P(id), el),
    fkqv: id => { const p = P(id); if (!p) return; viewed(p); ui(p); sheet(() => qv(P(id)), "mid", () => pn(P(id)), "fkqvo"); },
    quick: id => t.act.fkqv(id),
    qbuy: id => { const p = P(id); if (!p) return; if (buy(p, {})) { closeS(true); added(p, mnOf(p)); } },
    fkbuy: (id, el) => { const p = P(id), u = ui(p), n = u.q, inQ = el && el.closest && el.closest(".fkqvo"), img = inQ ? Q("#ovl .fkqvi img") : Q("#st .fkgm img"); if (buy(p, { q: n, from: img, quiet: 1 })) { u.q = mnOf(p); if (inQ) closeS(true); R(true); added(p, n); } },
    fknow: id => { const p = P(id); buy(p, { now: 1, q: ui(p).q }); },
    fkq: d => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.fkP); if (!p) return; setQ(p, ui(p).q + +d); },
    /* a colour picked: the gallery follows it (the colour's own picture), on a card the card is drawn again with it */
    os: (id, gi, vi, el) => { const p = P(id); if (p && S.ui.fkP === p.id && S.ui.fk0) S.ui.fk0.i = null; A.os(id, gi, vi, el); },
    fkcol: (id, gi, vi, el) => { const p = P(id); if (!p) return; const v = p.o[+gi] && p.o[+gi].v[+vi]; if (!v) return; const s = sel(p); s[+gi] = s[+gi] === v[0] ? null : v[0]; const c = el.closest(".fkc"); if (c) { swapCard(c, p); const b = Q(`#st .fkc[data-p="${p.id}"] [data-a="fkcol:${id}:${gi}:${vi}"]`); if (b) b.focus(); } },
    fkgi: j => { const p = P(S.arg); if (!p) return; ui(p).i = +j; const ci = colI(p); if (ci >= 0) { const x = galL(p)[+j], v = x && p.vs.find(y => y.im === x.p); if (v) sel(p)[ci] = v.vals[ci]; } R(true); },
    fkgn: d => { const p = P(S.arg); if (!p) return; const n = galL(p).length; ui(p).i = (galAt(p) + +d + n) % n; R(true); },
    fktab: (k, jmp) => { S.ui.fktab = k; QA("#st .fktbh button").forEach(b => b.setAttribute("aria-selected", String(b.dataset.a === "fktab:" + k))); QA("#st .fktp").forEach(e => { e.hidden = e.id !== "fktp-" + k; }); if (jmp) { const e = Q("#st .fktabs"), s = $("sc"); if (e) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 90, behavior: still() ? "instant" : "smooth" }); } },
    fkrl: (d, el) => { const r = el.parentNode.querySelector(".fkrt"); if (!r) return; r.scrollBy({ left: +d * (document.getElementById("st").dir === "rtl" ? -1 : 1) * r.clientWidth * .85, behavior: still() ? "instant" : "smooth" }); },
    /* a room picked: its mirror gets the brass ring, the panel below changes (nothing else is drawn again) */
    fkroom: id => { const k = CATS[id]; if (!k) return; S.ui.fkRoom = String(id); QA("#st .fkrtl [role=tab]").forEach(b => { const me = b.dataset.a === "fkroom:" + id; b.setAttribute("aria-selected", String(me)); const s = b.querySelector(".fkcv"); if (s) s.classList.toggle("on", me); }); const e = $("fkrp"); if (e) { const n = document.createElement("div"); n.innerHTML = roomPanel(k); const x = n.firstElementChild; if (!still()) x.classList.add("in"); e.replaceWith(x); } const b = Q(`#st [data-a="fkroom:${id}"]`); if (b) b.focus(); },
    /* «القطع المميزة»: the list with the featured pieces first */
    fkfeat: () => goList(() => { F.so = ""; S.ui.fkFeat = 1; }),
    /* a «بكدج» card: every piece of the set goes in the bag (the server charges the set's price); a piece that needs a choice opens first */
    fkpack: id => { const x = packs().find(y => String(y.o.i) === String(id)); if (!x) return; const need = x.l.find(needsPick); if (need) return t.act.fkqv(need.id); const have = new Set(C().map(l => String(l.id))); let n = 0; x.l.forEach(p => { if (!have.has(p.id) && buy(p, { q: 1, quiet: 1 })) n++; }); bump(); toast(n ? _(`اتضاف «${esc(_(x.o.n))}» للسلة`, `“${esc(_(x.o.n))}” is in your bag`) : _("الطقم كله في سلتك", "The whole set is in your bag"), _("شوف السلة", "View bag"), "cart"); },
    fkcopy: code => { const ok0 = () => toast(_(`اتنسخ الكود ${esc(code)}`, `Code ${esc(code)} copied`), _("حطّه في سلتي", "Use it"), "fkuse:" + code); try { navigator.clipboard.writeText(code).then(ok0, () => { useCode(code); toast(_(`الكود ${esc(code)} هيتطبّق في السلة`, `Code ${esc(code)} will apply in your bag`), _("شوف السلة", "View bag"), "cart"); }); } catch (e) { useCode(code); toast(_(`الكود ${esc(code)} هيتطبّق في السلة`, `Code ${esc(code)} will apply in your bag`), _("شوف السلة", "View bag"), "cart"); } },
    fkuse: code => { code = String(code || "").trim().toUpperCase(); if (!code) return; ls.set("fk-wel", 1); const e = $("fkwel"); if (e) e.remove(); useCode(code); toast(_(`الكود ${esc(code)} هيتطبّق في السلة`, `Code ${esc(code)} will apply in your bag`), _("شوف السلة", "View bag"), "cart"); },
    fkbestall: () => goList(() => { F.so = "best"; }),
    fknewall: () => goList(() => { F.so = "new"; }),
    fkclr: () => goList(() => { }),
    fkfold: (k, el) => { const d = el && el.closest("details"); if (!d) return; d.open = !d.open; S.ui.fkfo = S.ui.fkfo || {}; S.ui.fkfo[k] = d.open; },
    fkfc: id => { const i = F.cs.indexOf(id); if (i < 0) F.cs.push(id); else F.cs.splice(i, 1); F.pg = 1; reL(); },
    fkfout: () => { F.out = F.out ? 0 : 1; F.pg = 1; reL(); },
    fkfmk: () => { F.mk = F.mk ? 0 : 1; F.pg = 1; reL(); },
    fkfmt: v => { F.mt = F.mt === v ? "" : v; F.pg = 1; reL(); },
    fkffn: v => { F.fn = F.fn === v ? "" : v; F.pg = 1; reL(); },
    fkfk: i => { const v = KA[+i] || ""; F.k = F.k === v ? "" : v; F.pg = 1; reL(); },
    fkfp: () => { F.lo = F.hi = 0; F.pg = 1; reL(); },
    fkcm: () => { S.ui.fkcm = 1; reL(); },
    fkclr0: () => { clrF(); reL(); }, fkpg: n => { F.pg = Math.max(1, +n || 1); R(true); toTop(); },
    fkg: v => { S.ui.fkg = v === "3" ? "" : v; ls.set("fakhama-g", S.ui.fkg); F.pg = 1; R(true); },
    fkfil: () => sheet(filtSheet, "bottom", ["الفلاتر", "Filters"], "fkfsho"),
    fkclr1: () => { clrF(); R(true); RS(); },
    fkwx: () => { ls.set("fk-wel", 1); const e = $("fkwel"); if (e) e.remove(); },
    fav: (id, el) => { if (S.fav[id]) delete S.fav[id]; else { S.fav[id] = 1; toast(_("اتحفظت في المفضلة", "Saved to your wish list"), _("شوف المفضلة", "View"), "go:fav"); } ls.set("ss-fav", S.fav); if (S.view === "fav") return R(true); QA(`#st [data-a="fav:${id}"]`).forEach(b => { b.setAttribute("aria-pressed", String(!!S.fav[id])); if (S.fav[id] && !still()) { b.classList.remove("fkpop"); void b.offsetWidth; b.classList.add("fkpop"); } }); favMark(); },
    fkrm: (i, el) => { const e = el && el.closest("li"); if (!e || still()) return A.rm(i); e.classList.add("gone"); setTimeout(() => A.rm(i), 220); }
  },
  chg: {
    fkso: v => { F.so = v; S.ui.fkFeat = 0; F.pg = 1; reL(); },
    fkpc: (v, k) => { const [lo, hi] = rng(lbase(S.arg)); let x = +v; if (k === "lo") F.lo = x <= lo ? 0 : Math.min(x, (F.hi || hi) - 10); else F.hi = x >= hi ? 0 : Math.max(x, (F.lo || lo) + 10); F.pg = 1; reL(); },
    fkgov: v => { S.co.gov = v; S.co.city = ""; ls.set("ss-co", S.co); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); R(true); },
    fkpqc: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.fkP); if (p) setQ(p, v); }
  },
  inp: {
    fkpr: (v, k, el) => { const w = el.closest(".fkrg"), [lo, hi] = rng(lbase(S.arg)), a = QA("input", w); let x = +a[0].value, y = +a[1].value; if (x > y - 10) { if (k === "lo") a[0].value = x = y - 10; else a[1].value = y = x + 10; } w.style.setProperty("--a", (x - lo) / (hi - lo) * 100 + "%"); w.style.setProperty("--b", (y - lo) / (hi - lo) * 100 + "%"); const p = w.parentNode; const L0 = Q("#fkplo", p) || $("fkplo"), H0 = Q("#fkphi", p) || $("fkphi"); if (L0) L0.textContent = mt(x); if (H0) H0.textContent = mt(y); },
    fkpq: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.fkP); if (!p) return; const n = Math.floor(+digits(v) || 0); if (n >= mnOf(p)) setQ(p, n, true); }
  }
});
})();
