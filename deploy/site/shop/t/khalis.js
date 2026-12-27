/* خالص: a shop for honey, ghee, cheese, oils and country food. Olive-tinted paper, carob ink, deep olive bands and one honey colour.
   The home opens on a full picture with the owner's chip, title and one button; a framed promise in the owner's own words (hidden
   when empty); the sections as round jar lids (olive, honey, carob) with their names and counts; the shop's real reviews;
   «بوكسات التوفير» from the owner's «بكدج» offers (the server charges the box); a row of products for each section. On a card: the
   badges the owner picked («طبيعي 100%»، «بلدي»...), where it comes from, the weights to pick right there (the price follows), the
   price of a kilo or a litre worked out from the weight, and a full-width «أضف إلى السلة». Then «ليه تشتري مننا؟» from the shop's own
   delivery, payment and returns, questions people ask, and a box to follow the offers on WhatsApp. Prices by quantity only from
   «كل ما تزود توفر» offers, exactly as the server charges them. Nothing here says a food heals or does anything to a body: only what
   is in it, where it comes from and how to keep it. */
(() => {
const t = T.khalis = {
  id: "khalis",
  f: "family=Playpen+Sans+Arabic:wght@500;700;800&family=Almarai:wght@400;700;800",
  fd: ["Playpen Sans Arabic,Almarai,Tahoma,sans-serif", "Playpen Sans Arabic,Almarai,sans-serif"],
  ft: ["Almarai,Tahoma,sans-serif", "Almarai,Arial,sans-serif"],
  tk: {
    light: { bg: "#f7f7ee", bg2: "#eeefe2", fg: "#2a2216", mut: "#5f5a4b", line: "#dfe0cf", line2: "#c8c9b3", card: "#e9eadb", ac: "#3f4c1c", ok: "#3f6d1f", hn: "#f2b33d", hnf: "#2a2216", hni: "#8a5800", dk: "#2b3313", dkf: "#f6f1dc", wash: "#fbefcd", l1: "#3f4c1c", l2: "#e9a92f", l3: "#5a3a22", lf1: "#f6f1dc", lf2: "#2a2216", lf3: "#f6e7c6", hd: "#f7f7ee", hdf: "#2a2216", r: "14px", rl: "22px", rb: "10px" },
    dark: { bg: "#13160d", bg2: "#1a1e12", fg: "#f3efdf", mut: "#b3ae98", line: "#2a2f1e", line2: "#3c422b", card: "#222717", ac: "#c3cf7a", ok: "#9fd07a", hn: "#f2b33d", hnf: "#2a2216", hni: "#f5c45e", dk: "#1e240f", dkf: "#efe9d2", wash: "#2a2512", l1: "#55652a", l2: "#e9a92f", l3: "#6b4a2e", lf1: "#f6f1dc", lf2: "#2a2216", lf3: "#f6e7c6", hd: "#13160d", hdf: "#f3efdf", r: "14px", rl: "22px", rb: "10px" }
  },
  acMin: { light: 3.2, dark: 3.2 },
  sw: ["#3f4c1c", "#f2b33d", "#5a3a22", "#eeefe2"],
  usesSlides: true
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i), Q = (s, r) => (r || document).querySelector(s), QA = (s, r) => [...(r || document).querySelectorAll(s)];
const has2 = v => !!(v && (Array.isArray(v) ? (v[0] || v[1]) : v));
const O = (k, d) => { const v = (LK().opts || {})["khalis." + k]; return v == null || v === "" || (Array.isArray(v) && !v.length) || (Array.isArray(v) && typeof v[0] !== "object" && !has2(v)) ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const X = p => p.x || {};
const arr = v => Array.isArray(v) ? v : v == null || v === "" ? [] : [v];
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const ll = (id, cls, h) => `<a class="${cls || ""}" href="${url("list", id)}" data-a="go:list:${id}">${h}</a>`;
const sv = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const nP = n => S.lang === "en" ? `${num(n)} ${n === 1 ? "item" : "items"}` : n === 1 ? "منتج واحد" : n === 2 ? "منتجين" : n <= 10 ? `${num(n)} منتجات` : `${num(n)} منتج`;
const digits = s => String(s || "").replace(/[٠-٩]/g, d => "٠١٢٣٤٥٦٧٨٩".indexOf(d)).replace(/٫/g, ".");
/* icons the engine doesn't have (line drawings like the rest) */
const IC = {
  honey: '<path d="M12 2.5v8"/><rect x="8" y="10.5" width="8" height="10" rx="4"/><path d="M8.3 14h7.4M8.3 17h7.4"/>',
  jar: '<path d="M7.5 7.5h9v1.8a2.2 2.2 0 0 1 1 1.8V19a2 2 0 0 1-2 2h-7a2 2 0 0 1-2-2v-7.9a2.2 2.2 0 0 1 1-1.8z"/><path d="M6.5 4h11v3.5h-11zM6.5 13.5h11"/>',
  cheese: '<path d="M3 16 14.5 6.5 21 11v6.5a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1z"/><path d="M3 16h18"/><circle cx="15.5" cy="12.6" r="1"/><circle cx="8.5" cy="17.3" r=".9"/>',
  oil: '<path d="M10 3h4v3l2 3v10a2 2 0 0 1-2 2h-4a2 2 0 0 1-2-2V9l2-3z"/><path d="M8 13h8"/>',
  egg: '<path d="M12 3c3.5 0 6.5 5.5 6.5 10a6.5 6.5 0 0 1-13 0C5.5 8.5 8.5 3 12 3z"/>',
  date: '<ellipse cx="12" cy="13.5" rx="5" ry="7.5"/><path d="M12 6V3"/>',
  grain: '<path d="M12 21V10"/><path d="M12 14c-3 0-5-2-5-5 3 0 5 2 5 5zM12 14c3 0 5-2 5-5-3 0-5 2-5 5zM12 9.5c-1.8 0-3-1.8-3-4.3 1.8 0 3 1.8 3 4.3zM12 9.5c1.8 0 3-1.8 3-4.3-1.8 0-3 1.8-3 4.3z"/>',
  scale: '<path d="M12 4v15M7 20h10M5 8h14"/><path d="m5 8-2.5 6h5zM19 8l-2.5 6h5z"/>',
  grid2: '<rect x="4" y="4" width="7" height="16" rx="2"/><rect x="13" y="4" width="7" height="16" rx="2"/>',
  grid3: '<rect x="3" y="5" width="5" height="14" rx="1.5"/><rect x="9.5" y="5" width="5" height="14" rx="1.5"/><rect x="16" y="5" width="5" height="14" rx="1.5"/>',
  grid4: '<rect x="3" y="3" width="8" height="8" rx="2"/><rect x="13" y="3" width="8" height="8" rx="2"/><rect x="3" y="13" width="8" height="8" rx="2"/><rect x="13" y="13" width="8" height="8" rx="2"/>',
  filt: '<path d="M4 5h16l-6 7.5V19l-4 1.5v-8Z"/>',
  sort: '<path d="M7 4v16M3.5 16.5 7 20l3.5-3.5M17 20V4M13.5 7.5 17 4l3.5 3.5"/>',
  home: '<path d="M4 11 12 4l8 7v9H4z"/><path d="M10 20v-5h4v5"/>',
  cats: '<rect x="4" y="4" width="7" height="7" rx="2"/><rect x="13" y="4" width="7" height="7" rx="2"/><rect x="4" y="13" width="7" height="7" rx="2"/><rect x="13" y="13" width="7" height="7" rx="2"/>',
  mail: '<rect x="3.5" y="5.5" width="17" height="13" rx="2"/><path d="m4 6.5 8 6 8-6"/>',
  info: '<circle cx="12" cy="12" r="8.5"/><path d="M12 11v5M12 8h.01"/>',
  steps: '<path d="M3 19h5v-5h5V9h5V4h3"/><path d="M3 19h18"/>'
};
const ic = (k, c) => IC[k] ? sv(IC[k], c) : ico(k, c);
const on = k => { const l = LK().sections || []; return !l.length || l.some(s => s.t === k && s.on !== false); };

/* ---- what the template knows: the owner's badges, where a product comes from, its weight ---- */
const NAT = [["nat", "طبيعي 100%", "100% natural"], ["baladi", "بلدي", "Country-made"], ["home", "صنع بيتي", "Homemade"], ["raw", "خام من غير تسخين", "Raw, unheated"], ["nopres", "من غير مواد حافظة", "No preservatives"], ["nosug", "من غير سكر مضاف", "No added sugar"]];
const natOf = p => arr(X(p).nat).filter(k => NAT.some(x => x[0] === k));
const natN = k => { const x = NAT.find(y => y[0] === k); return x ? _(x[1], x[2]) : ""; };
const fromOf = p => tx2(X(p).from).trim();
let FAk = null, FAv = false;
const fromAny = () => { const k = t.P && t.P.length + ":" + (t.P[0] || {}).id; if (k !== FAk) { FAk = k; FAv = (t.P || []).some(p => fromOf(p)); } return FAv; };
const catIc = k => { const s = norm(((k.n || [])[0] || "") + " " + ((k.n || [])[1] || "")); return /عسل|شمع|عكبر|honey|comb/.test(s) ? "honey" : /سمن|زبد|ghee|butter/.test(s) ? "jar" : /جبن|لبن|قشط|البان|الالبان|cheese|dairy|milk|cream/.test(s) ? "cheese" : /زيت|زيتون|oil|olive/.test(s) ? "oil" : /بيض|egg/.test(s) ? "egg" : /تمر|بلح|عجوه|date/.test(s) ? "date" : /حبوب|بذور|سمسم|طحين|دقيق|grain|seed|sesame|flour/.test(s) ? "grain" : /مربي|حلاوه|طحينه|jam|halva|tahini/.test(s) ? "jar" : "leaf"; };
const pIc = p => catIc(CATS[p.top] || CATS[p.c] || { n: ["", ""] });
/* the weight (or volume) a choice's words say: «نص كيلو»، «250 جم»، «كيلو ونص»، «1 لتر»، «500 مل» */
const qty = s => {
  const x = digits(s).toLowerCase().replace(/[إأآ]/g, "ا").replace(/ة/g, "ه"); if (!x.trim()) return null;
  const f = (re, k) => { const r = re.exec(x); return r ? +r[1] * k : 0; };
  let v = f(/(\d+(?:\.\d+)?)\s*(مل|ml)/, 1); if (v) return { n: v, u: "ml" };
  v = f(/(\d+(?:\.\d+)?)\s*(لتر|ltr|liter|litre|l\b)/, 1000); if (v) return { n: v, u: "ml" };
  v = f(/(\d+(?:\.\d+)?)\s*(كيلو|كجم|كغ|kg|kilo)/, 1000); if (v) return { n: v, u: "g" };
  v = f(/(\d+(?:\.\d+)?)\s*(جم|جرام|غرام|gm|gr|g\b)/, 1); if (v) return { n: v, u: "g" };
  const w = /كيلو|كجم|kg|kilo/.test(x) ? "g" : /لتر|liter|litre/.test(x) ? "ml" : ""; if (!w) return null;
  const fr = /(تلات|ثلاث|ثلاثه) ?(ترباع|ارباع)/.test(x) ? .75 : /و ?(نص|نصف)/.test(x) ? 1.5 : /و ?ربع/.test(x) ? 1.25 : /ربع|quarter/.test(x) ? .25 : /نص|نصف|half/.test(x) ? .5 : /تلت|ثلث/.test(x) ? 1 / 3 : 1;
  return { n: Math.round(fr * 1000), u: w };
};
const qtyV = (p, v) => { if (v) for (let i = 0; i < v.vals.length; i++) { const q = qty(v.vals[i]) || qty(window.valN(p, i, v.vals[i])); if (q) return q; } const n = X(p).net; return qty(tx2(n)) || (Array.isArray(n) ? qty(n[0]) : null); };
const kgOn = () => O("perkg", true) !== false;
/* the price of a kilo (or a litre) for a choice; none when the choice is exactly one kilo or one litre */
const perKg = (p, v) => { if (!kgOn()) return null; const q = qtyV(p, v), pr0 = v ? v.pr : p.pr; if (!q || q.n < 20 || q.n === 1000 || !(pr0 > 0)) return null; return { x: Math.round(pr0 * 1000 / q.n), u: q.u }; };
const kgT = k => k.u === "ml" ? _(`اللتر بـ ${m(k.x)}`, `${m(k.x)} a litre`) : _(`الكيلو بـ ${m(k.x)}`, `${m(k.x)} a kilo`);
const kgL = (p, v, cls) => { const k = perKg(p, v); return k ? `<p class="khkg${cls ? " " + cls : ""}">${ic("scale")}<span>${kgT(k)}</span></p>` : ""; };
/* for sorting: the lowest kilo price over the choices that can be bought */
const kgMin = p => { if (!kgOn()) return 0; const L = p.vs.length ? p.vs.filter(v => v.can) : [null]; let b = 0; L.forEach(v => { const q = qtyV(p, v), pr0 = v ? v.pr : p.pr; if (q && q.n >= 20 && pr0 > 0) { const x = pr0 * 1000 / q.n; if (!b || x < b) b = x; } }); return b; };
const off = (p, v) => { const o = v ? v.old : p.old, x = v ? v.pr : p.pr; return o > x && o > 0 ? Math.round((o - x) / o * 100) : 0; };
const mnOf = p => Math.max(1, p.mn || 1);
const cap = (p, v) => { let c = Math.min(999, p.mx || (SH.order && SH.order.maxQty) || 20); if (v && v.st != null && p.om !== "order") c = Math.min(c, Math.max(0, v.st)); return c; };
const vLabel = (p, v) => v.vals.map((x, i) => window.valN(p, i, x)).join(" · ");

/* ---- the weights on a card: a product with one choice of 2 to 4 short values picks right on the card ---- */
const wGrp = p => { if (O("weights", true) === false || p.o.length !== 1 || p.ask.length) return -1; const g = p.o[0]; return !window.isColor(g) && g.v.length >= 2 && g.v.length <= 4 && g.v.every(v => String(_(v[0], v[1] || v[0])).length <= 14) ? 0 : -1; };
const pre = p => { const gi = wGrp(p); if (gi < 0 || !p.av) return; const s = sel(p); if (s[gi] && window.canVal(p, gi, s[gi])) return; const v = p.o[gi].v.find(y => window.canVal(p, gi, y[0])); if (v) s[gi] = v[0]; };
const chips = p => { const gi = wGrp(p); if (gi < 0) return ""; const g = p.o[gi], s = sel(p); return `<div class="khwt" role="group" aria-label="${E(g.n)}">${g.v.map((v, vi) => { const ok = window.canVal(p, gi, v[0]); return `<button data-a="khw:${p.id}:${gi}:${vi}" aria-pressed="${s[gi] === v[0]}"${ok ? "" : ' disabled aria-disabled="true"'}>${E(v)}</button>`; }).join("")}</div>`; };

/* ---- boxes: the owner's «بكدج» offers whose pieces can all be bought and need no answers ---- */
const packs = () => O("boxes", true) === false ? [] : (window.OFFERS || []).filter(o => o.t === "pack" && o.r && +o.r.price > 0).map(o => { const ids = ((o.r.scope || {}).prods || []).map(String), l = ids.map(P).filter(Boolean); return { o, l, ok: ids.length >= 2 && l.length === ids.length && l.every(p => p.av && !p.ask.length) }; }).filter(x => x.ok);
const sumOf = l => l.reduce((s, p) => s + p.lo, 0);
const packsWith = p => packs().filter(x => x.l.includes(p));
const boxT = () => esc(_(O("boxT", ["بوكسات التوفير", "Saving boxes"])));

/* ---- prices by quantity: the owner's «qty» offers, exactly as the server charges them ---- */
const covers = (o, p) => { const s = (o.r && o.r.scope) || {}, h = l => (l || []).map(String); return !h(s.not).includes(String(p.id)) && (!!s.all || h(s.prods).includes(String(p.id)) || p.cs.some(c => h(s.cats).includes(String(c)) || (CATS[c] && h(s.cats).includes(String(CATS[c].p))))); };
const tierOf = p => { if (!p || O("tiers", true) === false || p.of) return null; const L = (window.OFFERS || []).filter(o => ["qty", "bxgy", "pack", "up"].includes(o.t) && covers(o, p)); if (L.length !== 1 || L[0].t !== "qty") return null; const l = ((L[0].r || {}).tiers || []).map(x => ({ q: Math.floor(+x.q), pct: +x.pct })).filter(x => x.q > 1 && x.pct > 0 && x.pct < 100).sort((a, b) => a.q - b.q); return l.length ? { o: L[0], t: l } : null; };
const pctAt = (T0, n) => { let r = 0; if (T0) T0.t.forEach(x => { if (n >= x.q) r = x.pct; }); return r; };
const at = (u, pct) => pct ? u - Math.round(u * pct / 100) : u;
const inBag = p => C().filter(l => l.id === p.id).reduce((s, l) => s + l.q, 0);
const baseU = (p, v) => v ? v.pr : p.pr;
const ladder = (p, v, n, cls) => { const T0 = tierOf(p); if (!T0) return ""; const u = baseU(p, v), cur0 = pctAt(T0, n || 0), rows = [{ q: mnOf(p), pct: pctAt(T0, mnOf(p)) }, ...T0.t.filter(x => x.q > mnOf(p))]; return `<table class="khld0${cls ? " " + cls : ""}"><thead><tr><th>${_("الكمية", "Quantity")}</th><th>${_("سعر القطعة", "Price each")}</th><th>${_("التوفير", "You save")}</th></tr></thead><tbody>${rows.map((x, i) => { const nx = rows[i + 1]; return `<tr${(n != null) && x.pct === cur0 && (i === rows.length - 1 || n < nx.q) && n >= x.q ? ' class="on"' : ""}><td>${nx ? _(nx.q - 1 > x.q ? `${num(x.q)} لـ ${num(nx.q - 1)}` : num(x.q), nx.q - 1 > x.q ? `${num(x.q)}–${num(nx.q - 1)}` : num(x.q)) : _(`${num(x.q)} وأكتر`, `${num(x.q)}+`)}</td><td><b>${m(at(u, x.pct))}</b></td><td>${x.pct ? `<em>-${num(x.pct)}%</em>` : "—"}</td></tr>`; }).join("")}</tbody></table>`; };
const tierHint = p => { const T0 = tierOf(p); if (!T0) return ""; const x = T0.t[T0.t.length - 1]; return `<p class="khth">${ic("steps")}<span>${_(`من ${num(x.q)}: ${m(at(p.pr, x.pct))} للواحدة`, `${num(x.q)}+: ${m(at(p.pr, x.pct))} each`)}</span></p>`; };

/* ---- cards ---- */
const favN = () => Object.keys(S.fav || {}).filter(P).length;
const noPic = (p, big) => `<span class="khno${big ? " big" : ""}" aria-hidden="true">${ic(pIc(p))}<small>${esc(_(SH.name))}</small></span>`;
const pim = (p, sz) => p.im[0] ? im(p.im[0], "", "", sz) : noPic(p);
const heart = (p, c) => `<button class="${c || "ic khfv"}" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Wish list")}: ${esc(pnt(p))}">${ico("heart")}</button>`;
/* the owner's own offer label first; otherwise a discount shows as its percentage in honey */
const ownL = p => { const o = p.of && (window.OFFERS || []).find(x => x.i === p.of); return !!(o && o.lk && _(o.lk.badge || ["", ""])); };
const flag = (p, v) => { const b = badge(p), k = off(p, v); return p.av && k && !ownL(p) ? `<em class="bdg khpc">-${num(k)}%</em>` : b; };
const natL = (p, n) => { const l = natOf(p).slice(0, n || 2); return l.length ? `<span class="khnt">${l.map(k => `<i>${ico("leaf")}${natN(k)}</i>`).join("")}</span>` : ""; };
const fromL = p => { const f = fromOf(p); return f ? `<p class="khfr">${ico("pin")}<span>${esc(f)}</span></p>` : fromAny() ? `<p class="khfr e" aria-hidden="true"></p>` : ""; };
const rateL = p => window.gh(p, q => `<span class="khrw">${stars(q.rt)}<small>(${num(q.rv)})</small></span>`);
const addB = p => `<div class="khab">${addB0(p)}</div>`;
const addB0 = p => p.av ? `<button class="khadd" data-a="khadd:${p.id}" aria-label="${(p.o.length && !sel(p).every(Boolean)) || p.ask.length ? _("اختار وضيف", "Choose & add") : _("أضف إلى السلة", "Add to bag")}: ${esc(pnt(p))}">${ico("bag")}<span>${(p.o.length && !sel(p).every(Boolean)) || p.ask.length ? _("اختار وضيف", "Choose & add") : _("أضف إلى السلة", "Add to bag")}</span></button>` : `<span class="khadd no">${_("خلصت الكمية", "Sold out")}</span>`;
const card = p => { pre(p); const gi = wGrp(p), s = sel(p), v = gi >= 0 && s.every(Boolean) ? varOf(p, s) : null; return `<article class="khc${p.av ? "" : " out"}" data-p="${p.id}"><div class="khp"><a class="khim" ${lnk(p)} tabindex="-1" aria-hidden="true">${pim(p, "(min-width:1200px) 280px, (min-width:700px) 30vw, 46vw")}</a>${flag(p, v)}${heart(p)}${natL(p)}</div><div class="khi"><h3><a ${lnk(p)}>${pn(p)}</a></h3>${fromL(p)}<p class="khpz">${pr(p, v ? s : null)}</p>${chips(p)}${kgL(p, v || (p.vs.length === 1 ? p.vs[0] : null))}${rateL(p)}${tierHint(p)}${cd(p.u)}${addB(p)}</div></article>`; };
const grid = (l, g) => `<div class="khg" data-g="${g || ""}">${l.map(p => card(p)).join("")}</div>`;
const rail = (k, l, f) => l.length ? `<div class="khrl"><button class="ic khaw p" data-a="khrl:-1" aria-label="${_("اللي قبله", "Previous")}">${ico("back", "fl")}</button><div class="khrt" data-k="${k}">${l.map(f || (p => card(p))).join("")}</div><button class="ic khaw n" data-a="khrl:1" aria-label="${_("اللي بعده", "Next")}">${ico("next", "fl")}</button></div>` : "";
const head = (ti, more, sub0, id) => `<div class="khsh"><span></span><div class="khst"><h2${id ? ` id="${id}"` : ""}>${ti}</h2>${sub0 ? `<p>${sub0}</p>` : ""}</div>${more ? `<a class="khmr" ${more}>${_("شوف الكل", "See all")} ${ico("next", "fl")}</a>` : "<span></span>"}</div>`;
const crumb = l => `<nav class="crk khcr" aria-label="${_("مسار الصفحة", "Breadcrumb")}"><a href="${url("home")}" data-a="go:home">${_("الرئيسية", "Home")}</a>${l.map(x => ` <i>/</i> ${x}`).join("")}</nav>`;
const band = (ti, crumbs, sub0) => `<div class="khband"><div class="khw">${crumbs}<h1>${ti}</h1>${sub0 ? `<p>${sub0}</p>` : ""}</div></div>`;

/* ---- the header: the shop's line on paper, the menu on a deep olive strip ---- */
const navL = () => { const l = menuItems(); return `<nav class="khnav" aria-label="${_("القايمة", "Menu")}" data-k="nav"><div class="khw">${l.some(x => x.t === "home") ? "" : `<a href="${url("home")}" data-a="go:home"${S.view === "home" ? ' aria-current="page"' : ""}>${_("الرئيسية", "Home")}</a>`}${l.map(x => mLink(x, x.cat && S.view === "list" && (S.arg === x.cat.id || (CATS[S.arg] && CATS[S.arg].p === x.cat.id)) ? 'aria-current="page"' : "")).join("")}${sale().length && !l.some(x => x.t === "offers") ? `<a href="${url("list", "sale")}" data-a="go:list:sale"${S.view === "list" && S.arg === "sale" ? ' aria-current="page"' : ""}>${_("العروض", "Offers")}</a>` : ""}${packs().length ? `<a href="#khbox" data-a="khbox">${ico("box")} ${boxT()}</a>` : ""}</div></nav>`; };
const sbox = () => `<form class="khsr" data-s="search" role="search"><span class="khsi">${ico("search")}</span><input type="search" enterkeyhint="search" name="q" value="${S.view === "search" ? esc(S.arg || "") : ""}" placeholder="${esc(_(O("search", ["دوّر على: عسل، سمنة بلدي، جبنة...", "Search: honey, ghee, cheese..."])))}" aria-label="${_("بحث", "Search")}"><button class="khsb">${_("دوّر", "Search")}</button></form>`;

/* ---- the home ---- */
const slideH = (x, i) => { const pos = `object-position:${+x.x || 50}% ${+x.y || 50}%`, lk = x.link ? link(x.link) : `href="${url("list", "all")}" data-a="go:list:all"`; return `<div class="hs-s${i ? "" : " on"}" role="group" aria-roledescription="slide">${x.img ? `<picture>${x.imgM ? `<source media="(max-width:699px)" srcset="${SH.img}${esc(x.imgM)}">` : ""}<img src="${SH.img}${esc(x.img)}" alt="" style="${pos}"${i ? ' loading="lazy"' : ' fetchpriority="high"'} decoding="async"></picture>` : ""}<div class="khht khw">${has2(x.text) ? `<span class="khchip">${ico("leaf")}<span>${E(x.text)}</span></span>` : ""}${has2(x.title) ? `<b>${E(x.title)}</b>` : ""}${has2(x.btn) || x.link ? `<a class="khhb" ${lk}>${E(has2(x.btn) ? x.btn : ["اتسوّق دلوقتي", "Shop now"])}</a>` : ""}</div></div>`; };
const hero = () => {
  const L = (typeof window.slides === "function" ? window.slides() : []).filter(x => x.img || has2(x.title));
  if (!L.length) return `<section class="khhero none"><div class="khht khw"><b>${esc(_(SH.name))}</b><a class="khhb" href="${url("list", "all")}" data-a="go:list:all">${_("اتسوّق دلوقتي", "Shop now")}</a></div></section>`;
  return `<section class="khhero hs${L.length > 1 ? "" : " one"}" aria-roledescription="carousel" aria-label="${_("العروض", "Highlights")}"><h1 class="sr">${esc(_(SH.name))}</h1>${L.map(slideH).join("")}${L.length > 1 ? `<div class="khdots">${L.map((x, i) => `<button data-hs-to="${i}" aria-label="${i + 1}"><i></i></button>`).join("")}</div>` : ""}</section>`;
};
/* the promise: the owner's own words in a frame; nothing when they wrote nothing */
const promBox = () => { const ti = O("promT", null), s0 = O("promS", null); if (!has2(ti)) return ""; return `<section class="khw khpm"><div class="khpmb"><span class="khseal" aria-hidden="true">${ico("check")}</span><div><b>${esc(tx2(ti))}</b>${has2(s0) ? `<p>${esc(tx2(s0))}</p>` : ""}</div></div></section>`; };
const cats0 = () => t.cats.filter(k => window.inCat(k.id).length);
/* the sections as jar lids: a crimped edge drawn once, each lid a colour in turn */
const LIDP = (() => { const N = 30, R0 = 92, a = 4, L = []; for (let i = 0; i < 360; i += 1.5) { const th = i * Math.PI / 180, r = R0 + a * Math.cos(N * th); L.push(`${(100 + r * Math.cos(th)).toFixed(1)} ${(100 + r * Math.sin(th)).toFixed(1)}`); } return "M" + L.join("L") + "Z"; })();
const lidsSec = () => { if (O("lids", true) === false) return ""; const l = cats0().slice(0, 8); if (l.length < 2) return ""; return `<section class="khw khsec khlids" aria-labelledby="khlh"><svg class="khdef" width="0" height="0" aria-hidden="true" focusable="false"><defs><path id="khlp" d="${LIDP}"/></defs></svg>${head(_("الأقسام", "Sections"), "", "", "khlh")}<div class="khld n${l.length}" data-k="lids">${l.map((k, i) => `<a class="khlid c${i % 3 + 1}" style="--i:${i}" href="${url("list", k.id)}" data-a="go:list:${k.id}"><span class="khlc"><svg viewBox="0 0 200 200" aria-hidden="true"><use href="#khlp"/></svg><span class="khlb">${ic(catIc(k))}<b>${E(k.n)}</b><small>${nP(window.inCat(k.id).length)}</small></span></span></a>`).join("")}</div></section>`; };
/* a box: its pieces, its price against the pieces' sum, one button for all */
const boxCard = (x, cls) => { const sum = sumOf(x.l), pr0 = +x.o.r.price, save = sum - pr0; return `<article class="khbx${cls ? " " + cls : ""}"><div class="khbxp n${Math.min(x.l.length, 4)}">${x.l.slice(0, 4).map(p => `<a ${lnk(p)} aria-label="${esc(pnt(p))}">${pim(p, "160px")}</a>`).join("")}</div><div class="khbxi"><h3>${esc(_(x.o.n))}</h3><p class="khbxn">${x.l.map(p => `<a ${lnk(p)}>${pn(p)}</a>`).join('<i aria-hidden="true">+</i>')}</p><p class="khbxz"><b>${m(pr0)}</b>${save > 0 ? ` <span class="old">${m(sum)}</span> <em class="khsave">${_(`وفّر ${m(save)}`, `Save ${m(save)}`)}</em>` : ""}</p>${cd(x.o.u)}<button class="cta khcta" data-a="khbxa:${x.o.i}">${ico("box")} ${_("ضيف البوكس للسلة", "Add the box")}</button></div></article>`; };
const boxSec = () => { const l = packs(); return l.length ? `<section class="khw khsec" id="khbox">${head(boxT(), "", _("حاجات بتتاخد مع بعض، والبوكس بسعر أقل من القطع لوحدها", "Things that go together, for less as a box"))}<div class="khbxs${l.length > 2 ? " rt" : ""}"${l.length > 2 ? ' data-k="bxs"' : ""}>${l.map(x => boxCard(x)).join("")}</div></section>` : ""; };
const bestSec = () => { if (!on("best")) return ""; const l = window.best(12).filter(p => p.av && p.sd > 0).slice(0, 10); return l.length > 2 ? `<section class="khw khsec">${head(_("الأكثر طلبًا", "Most ordered"), `href="${url("list", "all")}" data-a="khbestall"`)}${rail("rbest", l)}</section>` : ""; };
/* a row for each section, its products in the owner's order */
const rowsSec = () => { if (O("rows", true) === false) return ""; return cats0().slice(0, 6).map(k => { const l = window.inCat(k.id).filter(p => p.av).slice(0, 10); return l.length > 1 ? `<section class="khw khsec khrow">${head(E(k.n), `href="${url("list", k.id)}" data-a="go:list:${k.id}"`, _(k.d || ["", ""]) ? E(k.d) : "")}${rail("r" + k.id, l)}</section>` : ""; }).join(""); };
const saleSec = () => { if (!on("sale")) return ""; const l = sale().filter(p => p.av).slice(0, 12); return l.length > 1 ? `<section class="khw khsec">${head(_("عليها خصم", "On sale"), `href="${url("list", "sale")}" data-a="go:list:sale"`)}${rail("rsale", l)}</section>` : ""; };
const seenSec = () => { const l = window.seenP().filter(p => p.av).slice(0, 10); return l.length > 2 ? `<section class="khw khsec">${head(_("شفتهم قبل كده", "Recently viewed"))}${rail("rseen", l)}</section>` : ""; };
const allBand = () => t.P.length ? `<section class="khw khsec">${head(_("كل المنتجات", "Everything"), t.P.length > 8 ? `href="${url("list", "all")}" data-a="khclr"` : "")}${grid(t.P.slice(0, 8))}</section>` : `<section class="khw khsec"><p class="mutp">${_("المنتجات لسه بتتجهّز.", "The items are on their way.")}</p></section>`;
/* «ليه تشتري مننا؟»: the owner's lines, else their «ثقة» lines, else the shop's own delivery, payment and returns */
const WHYIC = [[/شحن|توصيل|deliver|ship/i, "truck"], [/دفع|كاش|استلام|cash|pay/i, "cash"], [/استرجاع|استبدال|ترجيع|return|exchange/i, "shield"], [/طبيعي|بلدي|natural|organic|farm/i, "leaf"], [/عسل|زيت|سمن|honey|oil|ghee/i, "drop"], [/واتساب|whats/i, "wa"], [/هدي|gift/i, "gift"], [/بوكس|علب|box/i, "box"], [/جود|ضمان|quality|guarant/i, "star"], [/منين|مصدر|منحل|مزرع|origin/i, "pin"]];
// the look every store starts with: left as it is, the band says more from the shop's own settings
const TRD = ["الدفع عند الاستلام", "استبدال واسترجاع خلال 14 يوم", "توصيل لباب البيت"], trDef = l => l.length === TRD.length && l.every(x => TRD.includes(String(Array.isArray(x.t) ? x.t[0] : x.t).trim()));
const TRI = { cash: "cash", back: "shield", truck: "truck", shield: "shield", gift: "gift", star: "star", phone: "phone", check: "check" };
const whyL = () => {
  const own = (Array.isArray(O("whyR", [])) ? O("whyR", []) : []).filter(r => r && (r.t || r.te)).slice(0, 4).map(r => { const ti = S.lang === "en" && r.te ? r.te : r.t || r.te, d = S.lang === "en" && r.de ? r.de : r.d || r.de || ""; return [(WHYIC.find(w => w[0].test(ti + " " + d)) || [0, "check"])[1], esc(ti), esc(d)]; });
  if (own.length >= 2) return own;
  const tr = (LK().trust || []).filter(x => x && has2(x.t)); if (tr.length >= 2 && !trDef(tr)) return tr.slice(0, 4).map(x => [TRI[x.i] || "check", E(x.t), ""]);
  const s = SH.ship || {}, L = [], pk = packs(), c = SH.contact || {};
  L.push(["truck", s.over === 0 ? _("الشحن مجاني", "Free delivery") : s.over > 0 ? _(`شحن مجاني من ${mt(s.over)}`, `Free delivery over ${mt(s.over)}`) : _("توصيل لحد البيت", "Delivered to your door"), s.days ? _(`بيوصلك في ${esc(s.days)} يوم`, `Arrives in ${esc(s.days)} days`) : _("وبتعرف الشحن بكام قبل ما تأكد", "You see the fee before you confirm")]);
  if (!CATL && (!SH.pay || SH.pay.cod)) L.push(["cash", _("الدفع عند الاستلام", "Cash on delivery"), _("بتدفع لما الطلب يوصلك", "Pay when the order arrives")]);
  if (SH.returns > 0) L.push(["shield", _(`استرجاع خلال ${num(SH.returns)} يوم`, `Returns within ${num(SH.returns)} days`), _("لو فيه حاجة مش مظبوطة", "If something isn't right")]);
  if (pk.length) { const mx = Math.max(...pk.map(x => sumOf(x.l) - x.o.r.price)); L.push(["box", boxT(), mx > 0 ? _(`توفير لحد ${mt(mx)}`, `Save up to ${mt(mx)}`) : _("حاجات بتتاخد مع بعض", "Things that go together")]); }
  if (t.P.filter(p => fromOf(p)).length >= 3) L.push(["pin", _("مكتوب جاي منين", "Where it comes from"), _("تحت اسم المنتج", "Under the product's name")]);
  if (c.wa) L.push(["wa", _("اسألنا قبل ما تطلب", "Ask before you order"), _("على الواتساب", "On WhatsApp")]);
  return L.slice(0, 4);
};
const whyOn = () => O("why", true) !== false && whyL().length > 1;
const whySec = () => { if (O("why", true) === false) return ""; const l = whyL(); return l.length > 1 ? `<section class="khwhy" aria-labelledby="khwh"><div class="khw"><h2 class="khh2" id="khwh">${_("ليه تشتري مننا؟", "Why shop with us?")}</h2><ul class="khwl n${l.length}">${l.map(x => `<li><span class="khwi">${ic(x[0])}</span><b>${x[1]}</b>${x[2] ? `<small>${x[2]}</small>` : ""}</li>`).join("")}</ul></div></section>` : ""; };
/* questions people ask: the owner's «أسئلة متكررة» section, else answers from the shop's own settings */
const faqL = () => {
  const own = ((LK().sections || []).find(s => s.t === "faq" && s.on !== false) || {}).items || [], L = own.filter(x => has2(x.title)).map(x => [E(x.title), E(x.text)]);
  if (L.length >= 3) return L.slice(0, 8);
  const s = SH.ship || {}, c = SH.contact || {}, zs = (s.zones || []).filter(z => !z.off);
  const fee = s.mode === "ask" ? _("الشحن بيتحدد معاك لما نأكد الطلب.", "Delivery is agreed with you when we confirm the order.") : s.over === 0 ? _("الشحن مجاني.", "Delivery is free.") : s.fee > 0 ? _(`الشحن ${mt(s.fee)}`, `Delivery is ${mt(s.fee)}`) + (zs.some(z => z.f !== s.fee) ? _(" وبيختلف حسب المحافظة، وبيظهر مظبوط في السلة.", ", depending on the governorate; the bag shows the exact fee.") : ".") : _("الشحن بيظهر في السلة لما تختار محافظتك.", "The fee shows in the bag once you choose your governorate.");
  L.push([_("الشحن بكام وبياخد قد إيه؟", "What does delivery cost and how long does it take?"), [fee, s.over > 0 && s.mode !== "ask" ? _(`ومجاني للطلبات من ${mt(s.over)}.`, `It's free on orders over ${mt(s.over)}.`) : "", s.days ? _(`والطلب بيوصل في ${esc(s.days)} يوم.`, `Orders arrive in ${esc(s.days)} days.`) : ""].filter(Boolean).join(" ")]);
  if (!CATL) L.push([_("ينفع أدفع لما الطلب يوصل؟", "Can I pay when the order arrives?"), !SH.pay || SH.pay.cod ? _("أيوه، بتدفع كاش للمندوب لما الطلب يوصلك.", "Yes, you pay the courier in cash when it arrives.") : _("الدفع قبل الشحن، وطرق الدفع بتظهر لما تكمّل الطلب.", "Payment comes before shipping; the ways to pay show at checkout.")]);
  if (!CATL) L.push([_("بطلب إزاي؟", "How do I order?"), _("اختار الوزن ودوس «أضف إلى السلة»، وبعدين افتح السلة ودوس «كمّل الطلب» واكتب اسمك وعنوانك.", "Pick the weight and press «Add to bag», then open the bag, press «Checkout» and write your name and address.")]);
  if (SH.returns > 0) L.push([_("لو المنتج وصل فيه مشكلة؟", "What if something arrives wrong?"), _(`تقدر ترجّعه أو تبدّله خلال ${num(SH.returns)} يوم من الاستلام.`, `You can return or exchange it within ${num(SH.returns)} days of delivery.`)]);
  if (c.wa) L.push([_("ممكن أسأل قبل ما أطلب؟", "Can I ask before ordering?"), _("أكيد، ابعتلنا على الواتساب.", "Of course: message us on WhatsApp.")]);
  if (c.hours) L.push([_("مواعيدكم إيه؟", "When are you open?"), esc(c.hours)]);
  return L.slice(0, 6);
};
const faqSec = () => { if (O("faq", true) === false) return ""; const l = faqL(); return l.length ? `<section class="khw khsec khfaq">${head(_("أسئلة بتتسأل كتير", "Questions people ask"))}<div class="khacc">${l.map(x => `<details><summary><span>${x[0]}</span><i aria-hidden="true">${ico("plus")}</i></summary><p>${x[1]}</p></details>`).join("")}</div></section>` : ""; };
const soc = () => { const so = SH.social || {}, l = [["fb", "sfb", "Facebook"], ["ig", "sig", "Instagram"], ["tt", "stt", "TikTok"], ["yt", "syt", "YouTube"], ["th", "sth", "Threads"]].filter(x => so[x[0]]); return l.length ? `<div class="khso0">${l.map(x => `<a class="ic" href="${esc(so[x[0]])}" target="_blank" rel="noopener" aria-label="${x[2]}">${ico(x[1])}</a>`).join("")}</div>` : ""; };
const newsForm = () => `<form class="khnf" data-s="news"><input type="tel" inputmode="tel" dir="ltr" autocomplete="tel" maxlength="20" placeholder="${_("رقم موبايلك", "Your mobile number")}" aria-label="${_("رقم الموبايل", "Mobile number")}"><button class="cta khcta">${ico("wa")} ${_("اشترك", "Subscribe")}</button><p class="err" role="alert"></p></form>`;
const followOn = () => O("follow", true) !== false && !!(SH.news || soc());
const followSec = () => followOn() ? `<section class="khfol" aria-labelledby="khfh"><div class="khw khfolw"><div class="khfolt"><h2 class="khh2" id="khfh">${_("تابع عروضنا", "Follow our offers")}</h2><p>${SH.news ? _("سيب رقمك ونبعتلك العروض والبوكسات الجديدة على الواتساب.", "Leave your number and we'll send new offers and boxes on WhatsApp.") : _("تابعنا على صفحاتنا.", "Follow our pages.")}</p></div>${SH.news ? newsForm() : ""}${soc()}</div></section>` : "";

/* ---- the list: filters kept while the customer moves around; 2/3/4 a row ---- */
const F = { at: "", cs: [], nt: "", fr: "", out: 0, lo: 0, hi: 0, so: "", pg: 1 };
const clrF = () => { F.cs = []; F.nt = F.fr = ""; F.out = 0; F.lo = F.hi = 0; F.pg = 1; };
const lbase = a => window.inCat(a || "all");
const fit = (l, skip) => { const subs = F.cs.length && skip !== "c" ? F.cs.map(c => new Set(window.inCat(c))) : null; return window.filt(l, { k: "", lo: skip === "p" ? 0 : F.lo, hi: skip === "p" ? 0 : F.hi }).filter(p => (!subs || subs.some(z => z.has(p))) && (skip === "nt" || !F.nt || natOf(p).includes(F.nt)) && (skip === "fr" || !F.fr || fromOf(p) === F.fr) && (!F.out || p.av)); };
const nF = () => [F.cs.length, F.nt, F.fr, F.out, F.lo, F.hi].filter(Boolean).length;
const rng = l => { let lo = Infinity, hi = 0; l.forEach(p => { lo = Math.min(lo, p.lo); hi = Math.max(hi, p.hi); }); return lo === Infinity ? [0, 0] : [Math.floor(lo / 10) * 10, Math.ceil(hi / 10) * 10]; };
const fold = (k, ti, body, open) => body ? `<details class="khfg" data-f="${k}"${(S.ui.khfo || {})[k] === false ? "" : open === false && !(S.ui.khfo || {})[k] ? "" : " open"}><summary data-a="khfold:${k}">${ti}${ico("down", "khdn")}</summary><div class="khfb0">${body}</div></details>` : "";
const chk = (a, pressed, label, n, dis) => `<button class="khck" data-a="${a}" aria-pressed="${!!pressed}"${dis ? " disabled" : ""}><i aria-hidden="true">${ico("check")}</i><span>${label}</span>${n != null ? `<small>${num(n)}</small>` : ""}</button>`;
let FRk = null, FRv = [];
const frAll = () => { const k = t.P && t.P.length + ":" + (t.P[0] || {}).id; if (k !== FRk) { FRk = k; FRv = [...new Set((t.P || []).map(fromOf).filter(Boolean))]; } return FRv; };
const frIn = L => { const mp = new Map(); L.forEach(p => { const f = fromOf(p); if (f) mp.set(f, (mp.get(f) || 0) + 1); }); return [...mp.entries()].sort((a, b) => b[1] - a[1]); };
const filtH = a => {
  const B0 = lbase(a), k = CATS[a], subs = k ? k.sub.filter(s => window.inCat(s.id).length) : a === "all" || a === "sale" ? t.cats.filter(c => B0.some(p => p.cs.includes(c.id) || (CATS[p.c] && CATS[p.c].p === c.id))) : [];
  const Lc = fit(B0, "c"), [lo, hi] = rng(B0);
  let h = "";
  if (subs.length > 1) { const more = subs.length > 5 && !S.ui.khcm && !subs.slice(5).some(s => F.cs.includes(s.id)); h += fold("c", _("الأقسام", "Sections"), (more ? subs.slice(0, 5) : subs).map(s => { const z = new Set(window.inCat(s.id)), n = Lc.filter(p => z.has(p)).length; return chk("khfc:" + s.id, F.cs.includes(s.id), E(s.n), n, !n && !F.cs.includes(s.id)); }).join("") + (more ? `<button class="lk khsm" data-a="khcm">${_(`اعرض أكتر (${num(subs.length - 5)})`, `Show ${num(subs.length - 5)} more`)}</button>` : "")); }
  const nt = NAT.map(x => ({ x, n: fit(B0, "nt").filter(p => natOf(p).includes(x[0])).length })).filter(o => o.n || F.nt === o.x[0]); if (nt.length) h += fold("nt", _("الشارات", "Badges"), nt.map(o => chk("khfnt:" + o.x[0], F.nt === o.x[0], _(o.x[1], o.x[2]), o.n)).join(""));
  h += fold("av", _("التوفر", "Availability"), chk("khfout", F.out, _("المتوفر بس", "In stock only"), fit(B0, "").filter(p => p.av).length));
  if (hi > lo) h += fold("p", _("السعر", "Price"), `<div class="khrg" style="--a:${((F.lo || lo) - lo) / (hi - lo) * 100}%;--b:${((F.hi || hi) - lo) / (hi - lo) * 100}%"><i></i><input type="range" min="${lo}" max="${hi}" step="10" value="${F.lo || lo}" data-i="khpr:lo" data-c="khpc:lo" aria-label="${_("أقل سعر", "Lowest price")}"><input type="range" min="${lo}" max="${hi}" step="10" value="${F.hi || hi}" data-i="khpr:hi" data-c="khpc:hi" aria-label="${_("أعلى سعر", "Highest price")}"></div><p class="khpv0"><span>${_("من", "From")} <b id="khplo">${mt(F.lo || lo)}</b></span><span>${_("لـ", "To")} <b id="khphi">${mt(F.hi || hi)}</b></span></p>`);
  const fr = frIn(fit(B0, "fr")); if (fr.length > 1 || F.fr) h += fold("fr", _("جاي منين", "Where from"), fr.slice(0, 8).map(o => chk("khffr:" + frAll().indexOf(o[0]), F.fr === o[0], esc(o[0]), o[1])).join(""), false);
  return h;
};
const PER = 12;
const kgSort = () => kgOn() && t.P.filter(p => kgMin(p)).length >= 3;
const SRT = () => [...SORTS, ...(kgSort() ? [["kg", "أرخص كيلو", "Cheapest per kilo"]] : [])];
const sortL = (l, so) => so === "kg" ? [...l].sort((a, b) => (kgMin(a) || 1e12) - (kgMin(b) || 1e12)) : sortBy(l, so);
const pages = (n, pg, per) => { const c = Math.ceil(n / per); if (c < 2) return ""; const L = []; for (let i = 1; i <= c; i++) if (i === 1 || i === c || Math.abs(i - pg) <= 1) L.push(i); else if (L[L.length - 1] !== "…") L.push("…"); return `<nav class="khpg" aria-label="${_("الصفحات", "Pages")}"><button class="ic" data-a="khpg:${pg - 1}"${pg > 1 ? "" : " disabled"} aria-label="${_("الصفحة اللي قبلها", "Previous page")}">${ico("back", "fl")}</button>${L.map(i => i === "…" ? `<span>…</span>` : `<button data-a="khpg:${i}" aria-current="${i === pg}">${num(i)}</button>`).join("")}<button class="ic" data-a="khpg:${pg + 1}"${pg < c ? "" : " disabled"} aria-label="${_("الصفحة اللي بعدها", "Next page")}">${ico("next", "fl")}</button></nav>`; };
const chipsOn = () => { const L = []; F.cs.forEach(c => { if (CATS[c]) L.push([E(CATS[c].n), "khfc:" + c]); }); if (F.nt) L.push([natN(F.nt), "khfnt:" + F.nt]); if (F.fr) L.push([esc(F.fr), "khffr:" + frAll().indexOf(F.fr)]); if (F.out) L.push([_("المتوفر بس", "In stock only"), "khfout"]); if (F.lo || F.hi) L.push([`${mt(F.lo || rng(lbase(S.arg))[0])} – ${mt(F.hi || rng(lbase(S.arg))[1])}`, "khfp"]); return L.length ? `<div class="khch">${L.map(x => `<button data-a="${x[1]}">${x[0]} ${ico("x")}</button>`).join("")}<button class="lk" data-a="khclr0">${_("امسح الكل", "Clear all")}</button></div>` : ""; };
const dens = () => { const g = S.ui.khg || ""; return `<div class="khdv" role="group" aria-label="${_("طريقة العرض", "View")}">${[["2", "grid2"], ["3", "grid3"], ["4", "grid4"]].map(x => `<button class="ic khdg" data-a="khg:${x[0]}" aria-pressed="${g === x[0] || (!g && x[0] === "3")}" aria-label="${_(`${x[0]} في الصف`, `${x[0]} a row`)}">${ic(x[1])}</button>`).join("")}</div>`; };
const listIn = a => {
  if (F.so === "kg" && !kgSort()) F.so = "";
  const all = sortL(fit(lbase(a)), F.so), n = all.length, c = Math.max(1, Math.ceil(n / PER)); if (F.pg > c) F.pg = c; const pg = F.pg, from = (pg - 1) * PER, l = all.slice(from, from + PER);
  return `<div class="khtl"><button class="khfo" data-a="khfil">${ic("filt")} ${_("فلترة", "Filter")}${nF() ? ` <b>${num(nF())}</b>` : ""}</button><p class="khct" aria-live="polite">${n ? nP(n) : _("مافيش نتايج", "No results")}</p>${dens()}<label class="khso">${ic("sort")}<span class="sr">${_("الترتيب", "Sort")}</span><select data-c="khso" aria-label="${_("الترتيب", "Sort")}">${SRT().map(y => `<option value="${y[0]}"${F.so === y[0] ? " selected" : ""}>${_(y[1], y[2])}</option>`).join("")}</select>${ico("down", "khdn")}</label></div>${chipsOn()}${n ? grid(l, S.ui.khg || "") + pages(n, pg, PER) : `<div class="khemp">${ic("jar", "khei")}<p>${_("مافيش منتجات بالاختيارات دي.", "Nothing matches these choices.")}</p>${nF() ? `<button class="gho" data-a="khclr0">${_("امسح الاختيارات", "Clear the choices")}</button>` : ""}</div>`}`;
};
const filtSheet = () => `<div class="in khfsh">${filtH(S.arg) || `<p class="mutp">${_("مافيش فلاتر هنا.", "No filters here.")}</p>`}</div><div class="khffo"><button class="gho" data-a="khclr1"${nF() ? "" : " disabled"}>${_("امسح", "Clear")}</button><button class="cta khcta" data-a="close">${_(`اعرض النتايج (${num(fit(lbase(S.arg)).length)})`, `Show results (${num(fit(lbase(S.arg)).length)})`)}</button></div>`;

/* ---- a product's page ---- */
const ui = p => S.ui.khP === p.id ? S.ui.kh0 : (S.ui.khP = p.id, S.ui.kh0 = { i: null, q: mnOf(p) });
/* the first time a product opens, the first choice that can be bought is picked in each option, so the price and the kilo price show */
const pick0 = p => { const s = sel(p), seen = S.ui.khpk || (S.ui.khpk = {}); if (seen[p.id]) return; seen[p.id] = 1; p.o.forEach((g, gi) => { if (s[gi]) return; const v = g.v.find(y => window.canVal(p, gi, y[0])); if (v) s[gi] = v[0]; }); };
const galL = p => p.im.filter(Boolean).slice(0, 12);
const galAt = p => { const u = ui(p), L = galL(p); return u.i != null && L[u.i] ? u.i : 0; };
const gal = p => { const L = galL(p), k = galAt(p), x = L[k]; return `<div class="khga">${x ? `<figure class="khgm"><button data-a="zoom:${p.id}:${Math.max(0, p.im.findIndex(y => y && y.p === x.p))}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(x, pnt(p), "", "(min-width:1000px) 46vw, 100vw")}</button>${flag(p, varOf(p, sel(p)))}${L.length > 1 ? `<button class="ic khgn p" data-a="khgn:-1" aria-label="${_("الصورة اللي قبلها", "Previous picture")}">${ico("back", "fl")}</button><button class="ic khgn n" data-a="khgn:1" aria-label="${_("الصورة اللي بعدها", "Next picture")}">${ico("next", "fl")}</button>` : ""}</figure>` : `<figure class="khgm">${noPic(p, 1)}${flag(p, null)}</figure>`}${L.length > 1 ? `<div class="khthm" data-k="khthm">${L.map((y, j) => `<button data-a="khgi:${j}" aria-pressed="${j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(y, "", "", "100px")}</button>`).join("")}</div>` : ""}</div>`; };
const natStrip = p => { const l = natOf(p); return l.length ? `<ul class="khns">${l.map(k => `<li>${ico("leaf")}${natN(k)}</li>`).join("")}</ul>` : ""; };
const CARE = [["ing", "المكونات", "Ingredients"], ["use", "يتاكل إزاي؟", "How to enjoy it"], ["keep", "طريقة الحفظ", "How to keep it"], ["life", "الصلاحية", "Shelf life"]];
const facts = p => { const x = X(p), L = [], k = CATS[p.c]; if (k) L.push([_("القسم", "Section"), E(k.n)]); if (fromOf(p)) L.push([_("جاي منين", "Where from"), esc(fromOf(p))]); if (has2(x.net)) L.push([_("وزن العبوة", "Net weight"), esc(tx2(x.net))]); if (natOf(p).length) L.push([_("الشارات", "Badges"), natOf(p).map(natN).join(_("، ", ", "))]); return L; };
const relL = p => { const own = p.rel.map(P).filter(x => x && x.av && x !== p); if (own.length) return own.slice(0, 12); const z = new Set(window.inCat(p.top || p.c)); return t.P.filter(x => x !== p && x.av && z.has(x)).sort((a, b) => b.sd - a.sd).slice(0, 12); };
const totH = p => { const u = ui(p), v = varOf(p, sel(p)), base = baseU(p, v), T0 = tierOf(p), had = inBag(p), pct = pctAt(T0, u.q + had), each = at(base, pct), nx = T0 && T0.t.find(x => x.q > u.q + had); return `<p class="khpt0"><span>${num(u.q)} × ${m(each)}</span><b>${m(each * u.q)}</b></p>${pct ? `<p class="khsv0">${ic("steps")} ${_(`سعر الكمية: وفّرت ${m((base - each) * u.q)}`, `Quantity price: you save ${m((base - each) * u.q)}`)}</p>` : ""}${nx ? `<p class="khnx">${_(`زوّد ${num(nx.q - u.q - had)} وسعر الواحدة يبقى ${m(at(base, nx.pct))}`, `Add ${num(nx.q - u.q - had)} more and each costs ${m(at(base, nx.pct))}`)} <button class="lk" data-a="khqto:${nx.q - had}">${_("زوّد", "Add")}</button></p>` : ""}${had ? `<p class="khhad">${_(`في سلتك ${num(had)} منه`, `${num(had)} already in your bag`)}</p>` : ""}`; };
const qtyBox = p => { const u = ui(p); return `<div class="khqx"><label for="khpq">${_("الكمية", "Quantity")}</label><div class="khqxr"><span class="khqs"><button class="ic" data-a="khq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><input id="khpq" type="text" inputmode="numeric" dir="ltr" maxlength="3" autocomplete="off" value="${u.q}" data-i="khpq" data-c="khpqc" aria-label="${_("الكمية", "Quantity")}"><button class="ic" data-a="khq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span></div><div id="khpt" aria-live="polite">${totH(p)}</div></div>`; };
const boxesP = p => { const pk = packsWith(p); return pk.length ? `<section class="khw khsec">${head(_("وفّر في بوكس", "Save in a box"), "", _("المنتج ده في بوكس بسعر أقل", "This product comes in a box for less"))}<div class="khbxs">${pk.map(x => boxCard(x, "one")).join("")}</div></section>` : ""; };
const tabs = p => { const k = S.ui.khtab || "d", f = facts(p), d = descr(p), sp = specs(p), x = X(p), care = CARE.filter(c => has2(x[c[0]])); const T0 = [["d", _("الوصف", "Description")], ...(care.length ? [["k", _("المكونات والحفظ", "Ingredients & keeping")]] : []), ...(f.length || sp ? [["s", _("التفاصيل", "Details")]] : []), ["r", _("التقييمات", "Reviews") + (p.rv ? ` (${num(p.rv)})` : "")]], cur0 = T0.some(y => y[0] === k) ? k : "d";
  const panel = (id, body) => `<div class="khtp" role="tabpanel" id="khtp-${id}" aria-labelledby="khtb-${id}"${cur0 === id ? "" : " hidden"}>${body}</div>`;
  return `<section class="khw khtabs"><div class="khtbh" role="tablist">${T0.map(y => `<button role="tab" id="khtb-${y[0]}" data-a="khtab:${y[0]}" aria-selected="${y[0] === cur0}" aria-controls="khtp-${y[0]}">${y[1]}</button>`).join("")}</div>${panel("d", d || (p.full ? `<p class="mutp">${_("مافيش وصف لسه.", "No description yet.")}</p>` : `<div class="khsk0" aria-hidden="true"><i></i><i></i><i></i></div>`))}${care.length ? panel("k", `<dl class="khcare">${care.map(c => `<div><dt>${_(c[1], c[2])}</dt><dd>${esc(tx2(x[c[0]]))}</dd></div>`).join("")}</dl>`) : ""}${f.length || sp ? panel("s", `${f.length ? `<table class="tbl khfx0"><tbody>${f.map(y => `<tr><th>${y[0]}</th><td>${y[1]}</td></tr>`).join("")}</tbody></table>` : ""}${sp}`) : ""}${panel("r", revBox(p) || `<p class="mutp">${_("لسه مفيش تقييمات للمنتج ده.", "No reviews for this item yet.")}</p>`)}</section>`; };
const bbT = p => `${m(at(baseU(p, varOf(p, sel(p))), pctAt(tierOf(p), ui(p).q + inBag(p))) * ui(p).q)}<small>${num(ui(p).q)} × ${pn(p)}</small>`;
const buyBar = p => p.av ? `<div class="khbb" id="khbb"><p id="khbbt">${bbT(p)}</p><button class="cta khcta" data-a="khbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : "";
const pdp = p => {
  pick0(p);
  const s = sel(p), v = varOf(p, s), k = CATS[p.c], up = k && k.p && CATS[k.p], st = stockLine(p, v), d0 = _(p.d) ? String(_(p.d)).split("\n")[0] : "", T0 = tierOf(p), u = ui(p), pc = off(p, v);
  const status = !p.av ? `<p class="khav0 no">${_("خلصت الكمية دلوقتي", "Sold out now")}</p>` : (st || `<p class="khav0 ok">${ico("check")}<span><b>${_("متوفر", "In stock")}</b></span></p>`);
  return `<div class="khw">${crumb([...(up ? [ll(up.id, "", E(up.n))] : []), ...(k ? [ll(k.id, "", E(k.n))] : []), `<b>${pn(p)}</b>`])}</div><div class="khw khpd"><div class="khpv">${gal(p)}</div><div class="khpb">${k ? ll(k.id, "khkl", `${ic(pIc(p))} ${E(k.n)}`) : ""}<h1 class="khpn">${pn(p)}</h1>${fromOf(p) ? `<p class="khfr big">${ico("pin")}<span>${_("جاي من", "From")}: ${esc(fromOf(p))}</span></p>` : ""}${natStrip(p)}${p.rv ? `<button class="khrw lk" data-a="khtab:r:1">${stars(p.rt)}<small>${_(`${num(p.rv)} تقييم`, `${num(p.rv)} reviews`)}</small></button>` : ""}<div class="khprl">${pr(p, s)}${pc ? `<b class="khof">-${num(pc)}%</b>` : ""}</div>${kgL(p, v || (p.vs.length === 1 ? p.vs[0] : null), "big")}${cd(p.u)}${status}${d0 ? `<p class="khsd0">${esc(d0.slice(0, 240))}</p>` : ""}${optsUI(p)}${T0 ? `<div class="khldw"><p class="khldt">${ic("steps")} ${_("السعر بالكمية", "Price by quantity")}</p><div id="khldp">${ladder(p, v, u.q + inBag(p))}</div><small>${_("السلة بتحسبه لوحدها لما الكمية توصل.", "The bag applies it by itself once the quantity is reached.")}</small></div>` : ""}${p.av ? `${qtyBox(p)}<div class="khbuy"><button class="cta khcta" data-a="khbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button>${heart(p, "ic khsq")}</div><button class="gho w khnow" data-a="khnow:${p.id}">${_("اطلب دلوقتي", "Order now")}</button>` : ""}${waBuy(p)}${promise()}<div class="khshr"><span>${_("شارك", "Share")}:</span>${share(p)}<button class="lk" data-a="ask:${p.id}">${ico("chat")} ${_("اسأل عن المنتج", "Ask about it")}</button></div></div></div>${tabs(p)}${boxesP(p)}${(() => { const r = relL(p); return r.length ? `<section class="khw khsec">${head(_("ممكن يعجبك كمان", "You may also like"))}${rail("rrel", r)}</section>` : ""; })()}${buyBar(p)}`;
};
const pdpFix = p => { const e = $("khpt"); if (e) e.innerHTML = totH(p); const d = $("khldp"); if (d) d.innerHTML = ladder(p, varOf(p, sel(p)), ui(p).q + inBag(p)); const b = $("khbbt"); if (b) b.innerHTML = bbT(p); };
const setQ = (p, n, typed) => { const u = ui(p), v = varOf(p, sel(p)), c = cap(p, v); n = Math.floor(+digits(n) || 0); if (n > c) { n = c; toast(_(`أقصى كمية ${num(c)}`, `Most you can order: ${num(c)}`)); } u.q = Math.max(mnOf(p), n); if (!typed) { const i = $("khpq"); if (i) i.value = u.q; } if (sheetOpen()) RS(); else pdpFix(p); };

/* ---- the bag: lines with the quantity price they got from the server, and what completes a box ---- */
const govSel = () => { const G = window.GEO_ ? window.GEO_() : null; return `<label class="fl khgv">${_("الشحن لـ", "Deliver to")}<select data-c="khgov" aria-label="${_("المحافظة", "Governorate")}"><option value="">${_("اختار المحافظة", "Choose the governorate")}</option>${(G || []).map(x => { const z = (SH.ship.zones || []).find(y => y.g === x.id); return `<option value="${x.id}"${+S.co.gov === x.id ? " selected" : ""}${z && z.off ? " disabled" : ""}>${E(x.n)}${z && z.off ? _(" (مابنوصّلش)", " (no delivery)") : ""}</option>`; }).join("")}</select></label>`; };
const cpnBox = () => { const b = bill(); return `<div class="khcp"><label for="cp">${_("معاك كود خصم؟", "Have a coupon?")}</label><div class="khcpf"><input id="cp" value="${esc(S.cpn || "")}" placeholder="${_("الكود", "The code")}" autocomplete="off"${b.cpn ? " readonly" : ""}><button class="gho" data-a="cpn">${b.cpn ? _("شيل الكود", "Remove") : _("طبّق", "Apply")}</button></div>${S.qErr && S.cpn && !b.cpn ? `<p class="err">${esc(said(S.qErr))}</p>` : ""}</div>`; };
const lineNote = l => { const p = P(l.id), T0 = tierOf(p); if (!T0) return ""; const n = inBag(p), nx = T0.t.find(x => x.q > n), got = l.off > 0 ? (l.pr * l.q - l.off) / l.q : 0; return `${got ? `<small class="khln0 ok">${ic("steps")}${_(`سعر الكمية: ${m(Math.round(got * 100) / 100)} للواحدة`, `Quantity price: ${m(Math.round(got * 100) / 100)} each`)}</small>` : ""}${nx ? `<small class="khln0">${_(`زوّد ${num(nx.q - n)} وسعر الواحدة يبقى ${m(at(l.pr, nx.pct))}`, `Add ${num(nx.q - n)} more: ${m(at(l.pr, nx.pct))} each`)}</small>` : ""}`; };
const packHint = L => { const ids = new Set(L.map(l => String(l.id))); return packs().map(x => { const inn = x.l.filter(p => ids.has(p.id)), miss = x.l.filter(p => !ids.has(p.id)); if (!inn.length) return ""; if (!miss.length) return `<p class="khph ok">${ico("box")}<span>${_(`«${esc(_(x.o.n))}» كامل في سلتك: بيتحسب بسعر البوكس.`, `“${esc(_(x.o.n))}” is complete: it's charged at the box's price.`)}</span></p>`; return `<div class="khph">${ico("box")}<span>${_(`ضيف ${miss.map(p => "«" + pnt(p) + "»").join(" و")} وخد «${esc(_(x.o.n))}» كله بـ ${m(x.o.r.price)}.`, `Add ${miss.map(p => "“" + pnt(p) + "”").join(" and ")} and get “${esc(_(x.o.n))}” for ${m(x.o.r.price)}.`)}</span><span class="khphb">${miss.map(p => `<button class="gho sm" data-a="khadd:${p.id}">${ico("plus")} ${pn(p)}</button>`).join("")}</span></div>`; }).join(""); };
const cartP = () => {
  const L = C(); if (!L.length) return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]))}<div class="khw khemp big">${ic("jar", "khei")}<p>${_("السلة فاضية لسه.", "Your bag is empty.")}</p><a class="cta khcta" href="${url("list", "all")}" data-a="go:list:all">${_("اتسوّق دلوقتي", "Shop now")}</a>${packs().length ? `<button class="gho" data-a="khbox">${ico("box")} ${boxT()}</button>` : ""}</div>${seenSec()}`;
  return `${band(_("سلتك", "Your bag"), crumb([`<b>${_("السلة", "Bag")}</b>`]), nP(L.length) + " · " + _(`${num(cn())} قطعة`, `${num(cn())} pieces`))}<div class="khw khcart"><div class="khcl0">${packHint(L)}<ul class="khln">${L.map(l => { const p = P(l.id); return `<li class="khlr${l.err ? " bad" : ""}"><a class="khli" ${lnk(p)}>${im(l.im || p.im[0], "", "", "110px")}</a><div class="khlt"><a class="khlnm" ${lnk(p)}>${pn(p)}</a>${(l.o || []).length ? `<small>${(l.o || []).map(x => esc(_(x))).join(_("، ", ", "))}</small>` : ""}<span class="khlp">${l.old > l.pr ? `<span class="old">${m(l.old)}</span> ` : ""}${m(l.pr)}</span>${lineNote(l)}${l.err ? `<small class="err">${errT(l.err)}</small>` : ""}</div><div class="khlq"><span class="stp khlqs"><button data-a="q:${l.i}:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${num(l.q)}</b><button data-a="q:${l.i}:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span><b>${m(l.pr * l.q - (l.off > 0 && tierOf(p) ? l.off : 0))}</b></div><button class="ic khlx" data-a="khrm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("trash")}</button></li>`; }).join("")}</ul><div class="khcb"><a class="gho khcon" href="${url("list", "all")}" data-a="go:list:all">${ico("back", "fl")} ${_("كمّل تسوّق", "Continue shopping")}</a></div>${upBox(3)}</div><aside class="khtot"><h2>${_("ملخّص الطلب", "Order summary")}</h2>${freeBar()}${govSel()}${cpnBox()}${totals()}<button class="cta khcta w" data-a="bagco">${_("كمّل الطلب", "Checkout")}</button>${waCart()}</aside></div>`;
};

/* ---- the footer, and on a phone a bar of the main ways ---- */
const dock = () => { const v = S.view, I0 = (a, ic0, h, x) => `<a ${a}${x ? ` ${x}` : ""}>${ic(ic0)}<span>${h}</span></a>`; return `<nav class="khdk" aria-label="${_("التنقل", "Navigation")}">${I0(`href="${url("home")}" data-a="go:home"`, "home", _("الرئيسية", "Home"), v === "home" ? 'aria-current="page"' : "")}${I0(t.cats.length > 1 ? `href="${url("cats")}" data-a="go:cats"` : `href="${url("list", "all")}" data-a="go:list:all"`, "cats", _("الأقسام", "Shop"), v === "cats" || v === "list" ? 'aria-current="page"' : "")}<button data-a="search">${ico("search")}<span>${_("بحث", "Search")}</span></button><a href="${url("fav")}" data-a="go:fav"${v === "fav" ? ' aria-current="page"' : ""}>${ico("heart")}<span>${_("المفضلة", "Wish list")}</span><i class="khfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${CATL ? "" : `<button class="bagb" data-a="cart"${v === "cart" ? ' aria-current="page"' : ""}>${ico("bag")}<span>${_("السلة", "Bag")}</span><i class="n" data-n hidden>0</i></button>`}</nav>`; };
const ft0 = v => {
  const f = LK().footer || {}, pp = f.parts || {}, c = SH.contact || {}, lg = SH.legal || {}, pages0 = (SH.pages || []).filter(x => x.f), links = (f.links || []).filter(x => x.on !== false);
  const news = SH.news && (v !== "home" || !followOn()) ? `<div class="khnw"><div class="khw"><div><b>${_("العروض والبوكسات الجديدة", "New offers and boxes")}</b><small>${_("على الواتساب أول بأول", "On WhatsApp as they come")}</small></div>${newsForm()}</div></div>` : "";
  const col = (ti, body) => body ? `<div class="khfc0"><h4>${ti}</h4><ul>${body}</ul></div>` : "";
  const li = h => `<li>${h}</li>`;
  const shop = (links.length ? links.map(x => li(mLink(x.t === "cat" && CATS[x.id] ? { cat: CATS[x.id] } : x))) : t.cats.slice(0, 6).map(k => li(ll(k.id, "", E(k.n))))).join("") + (sale().length ? li(ll("sale", "", _("العروض", "Offers"))) : "");
  const mine = [packs().length ? li(`<a href="#khbox" data-a="khbox">${boxT()}</a>`) : "", li(`<a href="${url("fav")}" data-a="go:fav">${_("المفضلة", "Wish list")}</a>`), CATL ? "" : li(`<a href="${url("cart")}" data-a="cart">${_("السلة", "Bag")}</a>`), (S.cmp || []).length ? li(`<a href="${url("compare")}" data-a="go:compare">${_("المقارنة", "Compare")}</a>`) : "", CATL ? "" : li(`<a href="${url("track")}" data-a="go:track">${_("طلبي فين؟", "Track my order")}</a>`), SH.acct ? li(`<a href="${url("account")}" data-a="go:account">${_("حسابي", "My account")}</a>`) : "", window.RW ? window.RW.foot() : ""].join("");
  const info = pages0.map(x => li(`<a href="${url("page", x.s)}" data-a="go:page:${x.s}">${E(x.t)}</a>`)).join("");
  const ct = [c.address ? li(`<span class="khbi">${ico("pin")}</span><span>${esc(c.address)}</span>`) : "", c.phone ? li(`<span class="khbi">${ico("phone")}</span><a href="tel:${esc(c.phone)}" dir="ltr">${esc(c.phone)}</a>`) : "", c.wa ? li(`<span class="khbi">${ico("wa")}</span><a href="${wa()}" target="_blank" rel="noopener">${_("واتساب", "WhatsApp")}</a>`) : "", c.email ? li(`<span class="khbi">${ic("mail")}</span><a href="mailto:${esc(c.email)}" dir="ltr">${esc(c.email).replace("@", "<wbr>@")}</a>`) : "", c.hours ? li(`<span class="khbi">${ico("clock")}</span><span>${esc(c.hours)}</span>`) : ""].join("");
  const so = v === "home" && followOn() ? "" : soc();
  const about = pp.about !== false && _(f.about || ["", ""]) ? `<div class="khfc0 khfa">${brand("khwm")}<p>${E(f.about)}</p>${pp.social !== false ? so : ""}</div>` : pp.social !== false && so ? `<div class="khfc0 khfa">${brand("khwm")}${so}</div>` : "";
  return `<footer class="khft">${news}<div class="khw khfg0">${about}${pp.links !== false ? col(_("الأقسام", "Sections"), shop) : ""}${col(_("طلباتك", "Your orders"), mine)}${col(_("معلومات", "Information"), info)}${pp.contact !== false && ct ? `<div class="khfc0 khfct"><h4>${_("كلّمنا", "Contact us")}</h4><ul>${ct}</ul></div>` : ""}</div><div class="khfb"><div class="khw"><p class="leg">${lg.seller ? `${_("البايع", "Seller")}: ${esc(lg.seller)}${lg.address ? "، " + esc(lg.address) : ""}${lg.phone ? " · " + esc(lg.phone) : ""}${lg.reg ? ` · ${_("سجل تجاري", "Commercial register")} ${esc(lg.reg)}` : ""}${lg.tax ? ` · ${_("بطاقة ضريبية", "Tax card")} ${esc(lg.tax)}` : ""}<br>` : ""}<span>© ${esc(_(SH.name))} · ${_("متجر على", "A store on")} <a href="https://sellystore.online" target="_blank" rel="noopener">SellyStore</a></span></p>${pp.pay !== false && !CATL && (!SH.pay || SH.pay.cod) ? `<p class="payk">${ico("cash")} ${_("الدفع كاش عند الاستلام", "Cash on delivery")}</p>` : ""}</div></div>${v === "p" || v === "co" ? "" : dock()}</footer>`;
};

/* ---- windows: the quick chooser, and a box's pieces ---- */
const qv = p => { const u = ui(p), s = sel(p), v = varOf(p, s); return `<div class="in khqw"><a class="khqvi" ${lnk(p)}>${p.im[0] ? im(p.im[0], pnt(p), "", "320px") : noPic(p)}</a><div class="khqvb">${natL(p, 3)}<div class="khprl">${pr(p, s)}</div>${kgL(p, v || (p.vs.length === 1 ? p.vs[0] : null))}${optsUI(p)}${tierOf(p) ? ladder(p, v, u.q + inBag(p), "sm") : ""}${p.av ? `${qtyBox(p)}<div class="khbuy"><button class="cta khcta" data-a="khbuy:${p.id}">${ico("bag")} ${_("أضف إلى السلة", "Add to bag")}</button></div>` : ""}<a class="lk" ${lnk(p)}>${_("كل التفاصيل", "Full details")} ${ico("next", "fl")}</a></div></div>`; };
const boxSheet = () => { const st = S.ui.khbk || {}, x = packs().find(y => String(y.o.i) === String(st.id)); if (!x) return `<p class="mutp">${_("البوكس ده مش متاح دلوقتي.", "This box isn't available now.")}</p>`; const ch = st.v || (st.v = {}); let sum = 0; const rows = x.l.map(p => { const vs = p.vs.filter(v => v.can); if (!ch[p.id] || !vs.some(v => v.id === ch[p.id])) ch[p.id] = (vs[0] || {}).id; const v = vs.find(y => y.id === ch[p.id]); sum += v ? v.pr : p.lo; return `<li class="khls"><span class="khlsi">${pim(p, "72px")}</span><span class="khlst"><b>${pn(p)}</b>${p.o.length && vs.length > 1 ? `<select data-c="khslv:${p.id}" aria-label="${esc(pnt(p))}">${vs.map(y => `<option value="${y.id}"${y.id === ch[p.id] ? " selected" : ""}>${esc(vLabel(p, y))}</option>`).join("")}</select>` : p.o.length ? `<small>${esc(v ? vLabel(p, v) : "")}</small>` : ""}</span><span class="khlsp">${m(v ? v.pr : p.lo)}</span></li>`; }).join(""); const pr0 = +x.o.r.price; return `<div class="in khbks"><ul>${rows}</ul><p class="khlsz"><span>${_("البوكس كله", "The whole box")}</span><b>${m(Math.min(pr0, sum))}</b>${sum > pr0 ? `<span class="old">${m(sum)}</span>` : ""}</p><p class="mutp">${_("سعر البوكس بيتحسب في السلة لما القطع كلها تبقى فيها.", "The box's price applies in the bag once every piece is in it.")}</p><button class="cta khcta w" data-a="khbxadd">${ico("bag")} ${_("ضيف البوكس للسلة", "Add the box")}</button></div>`; };
const bump = () => QA("#st .bagb .n").forEach(e => { e.classList.remove("khbump"); void e.offsetWidth; e.classList.add("khbump"); });
const added = (p, n) => { bump(); toast(_(`اتضاف ${num(n)} من ${esc(pnt(p))} للسلة`, `${num(n)} × ${esc(pnt(p))} is in your bag`), _("شوف السلة", "View bag"), "cart"); };
const addOne = (p, el) => {
  if (!p) return; if (!p.av) return A.go("p", p.id); if ((p.o.length && !sel(p).every(Boolean)) || p.ask.length) return t.act.khqv(p.id);
  const c = el && el.closest && el.closest("[data-p]"), n = mnOf(p); if (buy(p, { q: n, from: c && c.querySelector("img"), quiet: 1 })) { added(p, n); if (S.view === "cart") R(true); }
};
const welcome = () => { const code = String(O("wcode", "") || "").trim().toUpperCase(); if (!code || BOOT.demo || ls.get("kh-wel", 0) || $("khwel") || S.view === "co") return; clearTimeout(welcome.t); welcome.t = setTimeout(() => { if ($("khwel") || ls.get("kh-wel", 0) || S.view === "co" || !$("st")) return; const e = document.createElement("aside"); e.id = "khwel"; e.className = "khwel" + (botLeft() ? " r" : ""); e.setAttribute("role", "status"); e.setAttribute("aria-label", _("رسالة ترحيب", "Welcome")); e.innerHTML = `<button class="ic khwx" data-a="khwx" aria-label="${_("إغلاق", "Close")}">${ico("x")}</button><b>${_(`أهلاً بيك في ${esc(_(SH.name))}`, `Welcome to ${esc(_(SH.name))}`)}</b><p>${esc(_(O("wtext", ["خصم على أول طلب ليك. اكتب الكود ده في السلة.", "A discount on your first order. Type this code in your bag."])))}</p><div class="khwc"><code dir="ltr">${esc(code)}</code><button class="cta khcta" data-a="khwuse">${_("حطّه في سلتي", "Use it")}</button></div>`; $("st").appendChild(e); if (innerWidth < 700) { e.classList.add("top"); const sc = $("sc"), pos = () => { if (!e.isConnected) { if (sc) sc.removeEventListener("scroll", pos); return; } const h = Q("#st .khhd"); e.style.top = Math.max(8, (h ? h.getBoundingClientRect().bottom : 0) + 8) + "px"; }; pos(); if (sc) sc.addEventListener("scroll", pos, { passive: true }); } }, 2600); };
const botLeft = () => { try { const c = window.SellybotChat, b = c && c.host && c.host.shadowRoot.querySelector(".launcher").getBoundingClientRect(); return !!(b && b.width && b.left < innerWidth / 2); } catch (e) { return false; } };
const SX = {}; let SV = "";
addEventListener("scroll", e => { const k = e.target && e.target.dataset && e.target.dataset.k; if (k) SX[k] = e.target.scrollLeft; }, true);
const rowsX = () => { const v = S.view + S.arg; if (v !== SV) { SV = v; for (const k in SX) delete SX[k]; } QA("#st [data-k]").forEach(e => { const k = e.dataset.k, c = Q("[aria-current=true],[aria-current=page],[aria-pressed=true]", e); if (SX[k] != null) e.scrollLeft = SX[k]; else if (c && e.scrollWidth > e.clientWidth + 2) { const r = c.getBoundingClientRect(), q = e.getBoundingClientRect(); e.scrollLeft += r.left + r.width / 2 - q.left - q.width / 2; } }); };
const favMark = () => { const n = favN(); QA("#st [data-fn]").forEach(e => { e.textContent = num(n); e.hidden = !n; }); };
const reL = () => { if (S.view !== "list") return; const y = $("sc").scrollTop; R(true); $("sc").scrollTop = y; if (sheetOpen()) RS(); };
const toTop = () => { const e = Q("#st .khlist"), s = $("sc"); if (e && s && e.getBoundingClientRect().top < 0) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 80, behavior: still() ? "instant" : "smooth" }); };
/* the one moment of motion: the lids turn shut as the row comes into view, once a visit (never with motion off) */
let IO = null, LIDS = false;
// a row's arrows only where it can still move that way
const railFit = () => QA("#st .khrt").forEach(r => { const f = () => { const w = r.scrollWidth - r.clientWidth, x = Math.abs(r.scrollLeft), p = r.parentNode.classList; p.toggle("fit", w <= 2); p.toggle("at0", x <= 2); p.toggle("at1", x >= w - 2); }; f(); if (!r._kh) { r._kh = 1; r.addEventListener("scroll", f, { passive: true }); } });
const lidsIn = () => { const w = Q("#st .khld"); if (!w) return; if (LIDS || still() || !window.IntersectionObserver) { w.classList.add("on", "now"); return; } if (IO) IO.disconnect(); IO = new IntersectionObserver(es => es.forEach(x => { if (x.isIntersecting) { LIDS = true; x.target.classList.add("on"); IO.disconnect(); } }), { root: $("sc"), rootMargin: "0px 0px -12% 0px" }); IO.observe(w); };
const ann = () => {
  const a = Q("#st .annb:not(.vac):not(.seab):not(.khan)"); if (!a) return; const L = (a.textContent || "").split(/\s*[|•]\s*/).map(s => s.trim()).filter(Boolean); a.classList.add("khan"); if (L.length < 2) return;
  a.innerHTML = `<span class="khat" aria-hidden="true">${L.map((s, i) => `<span${i ? "" : ' class="on"'}>${esc(s)}</span>`).join("")}</span><span class="sr">${esc(L.join(" · "))}</span>`;
  if (!ann.t) ann.t = setInterval(() => { if (still() || document.visibilityState !== "visible") return; const l = QA("#st .khan .khat > span"); if (l.length < 2) return; const i = l.findIndex(e => e.classList.contains("on")); l.forEach(e => e.classList.remove("on")); l[(i + 1) % l.length].classList.add("on"); }, 4200);
};
const goList = f => { closeS(true); clrF(); f(); F.at = "lall"; if (S.view === "list" && S.arg === "all") { F.pg = 1; R(true); toTop(); } else A.go("list", "all"); };
const swapCard = (c, p) => { const n = document.createElement("div"); n.innerHTML = card(p); c.replaceWith(n.firstElementChild); };
const jump = id => { closeS(true); const go = () => { const e = $(id), s = $("sc"); if (e && s) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 90, behavior: still() ? "instant" : "smooth" }); }; if (S.view === "home") go(); else { A.go("home"); setTimeout(go, 350); } };

Object.assign(t, {
  init() {
    window.grid = grid; window.card = card; S.ui.khg = ls.get("khalis-g", "") || "";
    if (!window.__khalisK) { window.__khalisK = 1; addEventListener("resize", () => { if (S.view === "home") rowsX(); railFit(); }); }
  },
  hd: () => `<header class="khhd"><div class="khw khh0">${hb.menu()}${brand("khwm")}${sbox()}<div class="khut">${hb.search()}<a class="ic khfh" href="${url("fav")}" data-a="go:fav" aria-label="${_("المفضلة", "Wish list")}">${ico("heart")}<i class="khfn" data-fn${favN() ? "" : " hidden"}>${num(favN())}</i></a>${hb.lang()}${hb.theme()}${hb.bag()}</div></div>${navL()}</header>`,
  home: () => { const rs = rowsSec(); return `${hero()}${promBox()}${lidsSec()}${revSec()}${boxSec()}${bestSec()}${rs}${saleSec()}<div class="khw khsx">${secs(["cats", "best", "new", "sale", "slider", "faq", ...(whyOn() ? ["trust"] : [])])}</div>${rs ? "" : allBand()}${whySec()}${faqSec()}${followSec()}${seenSec()}`; },
  list: a => {
    const k = CATS[a]; if (F.at !== "l" + a) { F.at = "l" + a; clrF(); F.so = a === "sale" ? "" : F.so; }
    const ti = k ? E(k.n) : a === "sale" ? _("العروض", "Offers") : _("كل المنتجات", "Everything"), up = k && k.p && CATS[k.p];
    const fh = filtH(a);
    return `${band(ti, crumb([...(up ? [ll(up.id, "", E(up.n))] : []), `<b>${ti}</b>`]), k && _(k.d || ["", ""]) ? E(k.d) : "")}${a === "sale" ? `<div class="khw">${campaign()}</div>` : ""}<div class="khw khlist${fh ? "" : " nof"}">${fh ? `<aside class="khfs" aria-label="${_("الفلاتر", "Filters")}"><div class="khfsh0"><b>${ic("filt")} ${_("فلترة", "Filter")}</b>${nF() ? `<button class="lk" data-a="khclr0">${_("امسح", "Clear")}</button>` : ""}</div>${fh}</aside>` : ""}<div class="khli0" id="khli">${listIn(a)}</div></div>`;
  },
  pdp,
  cart: cartP,
  ft0,
  got: () => { if (window.sheetOpen && sheetOpen()) RS(); },
  after(v) {
    rowsX(); railFit(); favMark(); ann(); welcome();
    if (v === "home") { const r = Q("#st .khhero.hs"); if (r) slider(r); lidsIn(); }
    if (v === "cart" && C().length && !(window.GEO_ && window.GEO_())) geo().then(() => { if (S.view === "cart") R(true); }).catch(() => { });
  },
  act: {
    khadd: (id, el) => addOne(P(id), el),
    add: (id, el) => addOne(P(id), el),
    khqv: id => { const p = P(id); if (!p) return; viewed(p); ui(p); pick0(p); sheet(() => qv(P(id)), "mid", () => pn(P(id)), "khqvo"); },
    quick: id => t.act.khqv(id),
    qbuy: id => { const p = P(id); if (!p) return; if (buy(p, {})) { closeS(true); added(p, mnOf(p)); } },
    khbuy: (id, el) => { const p = P(id), u = ui(p), n = u.q, inQ = el && el.closest && el.closest(".khqvo"), img = inQ ? Q("#ovl .khqvi img") : Q("#st .khgm img"); if (buy(p, { q: n, from: img, quiet: 1 })) { u.q = mnOf(p); if (inQ) closeS(true); R(true); added(p, n); } },
    khnow: id => { const p = P(id); buy(p, { now: 1, q: ui(p).q }); },
    khq: d => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.khP); if (!p) return; setQ(p, ui(p).q + +d); },
    khqto: n => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.khP); if (!p) return; setQ(p, +n); },
    /* a weight on a card: the card is drawn again with that weight's price */
    khw: (id, gi, vi, el) => { const p = P(id); if (!p) return; const g = p.o[+gi], v = g && g.v[+vi]; if (!v || !window.canVal(p, +gi, v[0])) return; sel(p)[+gi] = v[0]; const c = el.closest(".khc"); if (c) { swapCard(c, p); const b = Q(`#st .khc[data-p="${p.id}"] [data-a="khw:${id}:${gi}:${vi}"]`); if (b) b.focus(); } },
    khgi: j => { const p = P(S.arg); if (!p) return; ui(p).i = +j; R(true); },
    khgn: d => { const p = P(S.arg); if (!p) return; const n = galL(p).length; ui(p).i = (galAt(p) + +d + n) % n; R(true); },
    khtab: (k, jmp) => { S.ui.khtab = k; QA("#st .khtbh button").forEach(b => b.setAttribute("aria-selected", String(b.dataset.a === "khtab:" + k))); QA("#st .khtp").forEach(e => { e.hidden = e.id !== "khtp-" + k; }); if (jmp) { const e = Q("#st .khtabs"), s = $("sc"); if (e) s.scrollTo({ top: s.scrollTop + e.getBoundingClientRect().top - 90, behavior: still() ? "instant" : "smooth" }); } },
    khrl: (d, el) => { const r = el.parentNode.querySelector(".khrt"); if (!r) return; r.scrollBy({ left: +d * (document.getElementById("st").dir === "rtl" ? -1 : 1) * r.clientWidth * .85, behavior: still() ? "instant" : "smooth" }); },
    khbox: () => jump("khbox"),
    khbxa: id => { S.ui.khbk = { id: String(id), v: {} }; const x = packs().find(y => String(y.o.i) === String(id)); sheet(boxSheet, "mid", x ? x.o.n : ["البوكس", "Box"], "khbko"); },
    khbxadd: () => { const st = S.ui.khbk || {}, x = packs().find(y => String(y.o.i) === String(st.id)); if (!x) return; let n = 0; x.l.forEach(p => { const vid = (st.v || {})[p.id] || ((p.vs.find(v => v.can) || {}).id); if (vid && addV(vid, 1)) n++; }); closeS(true); if (n) { bump(); toast(_(`اتضاف «${esc(_(x.o.n))}» للسلة (${nP(n)})`, `“${esc(_(x.o.n))}” is in your bag (${nP(n)})`), _("شوف السلة", "View bag"), "cart"); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); } if (S.view === "cart") R(true); },
    khbestall: () => goList(() => { F.so = "best"; }),
    khclr: () => goList(() => { }),
    khfold: (k, el) => { const d = el && el.closest("details"); if (!d) return; d.open = !d.open; S.ui.khfo = S.ui.khfo || {}; S.ui.khfo[k] = d.open; },
    khfc: id => { const i = F.cs.indexOf(id); if (i < 0) F.cs.push(id); else F.cs.splice(i, 1); F.pg = 1; reL(); },
    khfout: () => { F.out = F.out ? 0 : 1; F.pg = 1; reL(); },
    khfnt: v => { F.nt = F.nt === v ? "" : v; F.pg = 1; reL(); },
    khffr: i => { const v = frAll()[+i] || ""; F.fr = F.fr === v ? "" : v; F.pg = 1; reL(); },
    khfp: () => { F.lo = F.hi = 0; F.pg = 1; reL(); },
    khcm: () => { S.ui.khcm = 1; reL(); },
    khclr0: () => { clrF(); reL(); }, khpg: n => { F.pg = Math.max(1, +n || 1); R(true); toTop(); },
    khg: v => { S.ui.khg = v === "3" ? "" : v; ls.set("khalis-g", S.ui.khg); F.pg = 1; R(true); },
    khfil: () => sheet(filtSheet, "bottom", ["الفلاتر", "Filters"], "khfsho"),
    khclr1: () => { clrF(); R(true); RS(); },
    khwx: () => { ls.set("kh-wel", 1); const e = $("khwel"); if (e) e.remove(); },
    khwuse: () => { const code = String(O("wcode", "") || "").trim().toUpperCase(); ls.set("kh-wel", 1); const e = $("khwel"); if (e) e.remove(); S.cpn = code; ls.set("ss-cpn", code); S.qErr = null; requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); toast(_(`الكود ${esc(code)} هيتطبّق في السلة`, `Code ${esc(code)} will apply in your bag`), _("شوف السلة", "View bag"), "cart"); },
    fav: (id, el) => { if (S.fav[id]) delete S.fav[id]; else { S.fav[id] = 1; toast(_("اتحفظ في المفضلة", "Saved to your wish list"), _("شوف المفضلة", "View"), "go:fav"); } ls.set("ss-fav", S.fav); if (S.view === "fav") return R(true); QA(`#st [data-a="fav:${id}"]`).forEach(b => { b.setAttribute("aria-pressed", String(!!S.fav[id])); if (S.fav[id] && !still()) { b.classList.remove("khpop"); void b.offsetWidth; b.classList.add("khpop"); } }); favMark(); },
    khrm: (i, el) => { const e = el && el.closest("li"); if (!e || still()) return A.rm(i); e.classList.add("gone"); setTimeout(() => A.rm(i), 220); }
  },
  chg: {
    khso: v => { F.so = v; F.pg = 1; reL(); },
    khpc: (v, k) => { const [lo, hi] = rng(lbase(S.arg)); let x = +v; if (k === "lo") F.lo = x <= lo ? 0 : Math.min(x, (F.hi || hi) - 10); else F.hi = x >= hi ? 0 : Math.max(x, (F.lo || lo) + 10); F.pg = 1; reL(); },
    khgov: v => { S.co.gov = v; S.co.city = ""; ls.set("ss-co", S.co); requote(true).then(() => { if (S.view === "cart") R(true); }).catch(() => { }); R(true); },
    khpqc: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.khP); if (p) setQ(p, v); },
    khslv: (v, pid) => { const st = S.ui.khbk || {}; st.v = st.v || {}; const p = P(pid), y = p && p.vs.find(x => String(x.id) === String(v)); if (y) st.v[pid] = y.id; RS(); }
  },
  inp: {
    khpr: (v, k, el) => { const w = el.closest(".khrg"), [lo, hi] = rng(lbase(S.arg)), a = QA("input", w); let x = +a[0].value, y = +a[1].value; if (x > y - 10) { if (k === "lo") a[0].value = x = y - 10; else a[1].value = y = x + 10; } w.style.setProperty("--a", (x - lo) / (hi - lo) * 100 + "%"); w.style.setProperty("--b", (y - lo) / (hi - lo) * 100 + "%"); const p = w.parentNode; const L0 = Q("#khplo", p) || $("khplo"), H0 = Q("#khphi", p) || $("khphi"); if (L0) L0.textContent = mt(x); if (H0) H0.textContent = mt(y); },
    khpq: v => { const p = P(S.view === "p" && !sheetOpen() ? S.arg : S.ui.khP); if (!p) return; const n = Math.floor(+digits(v) || 0); if (n >= mnOf(p)) setQ(p, n, true); }
  }
});
})();
