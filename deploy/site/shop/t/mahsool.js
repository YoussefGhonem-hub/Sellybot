/* محصول: farm supplies (fertilisers, pesticides, seeds, irrigation, tools). The farmer says once how big his land is and every product
   with the owner's rate tells him how many packs it takes; a product's page has the calculator (per feddan, qirat, tree or 100 L of
   water, by crop when the rate differs), its label (N-P-K, the rate, how and when, the days before harvest, organic, the ministry's
   number), and the store is searched by crop and shows the season Egypt is in. Everything comes from what the owner typed: a product
   without it simply doesn't show that part. */
(() => {
const t = T.mahsool = {
  id: "mahsool",
  f: "family=Kufam:wght@500;600;700;800&family=Noto+Sans+Arabic:wght@400;500;600;700&family=Noto+Sans:wght@400;500;600;700",
  fd: ["'Kufam','Noto Sans Arabic',sans-serif", "'Kufam','Noto Sans',Arial,sans-serif"],
  ft: ["'Noto Sans Arabic','Segoe UI',Tahoma,sans-serif", "'Noto Sans','Segoe UI',Arial,sans-serif"],
  tk: {
    light: { bg: "#f4efe2", fg: "#1c2614", mut: "#55604a", line: "#e3dac3", line2: "#c6b994", card: "#fffdf6", ac: "#2f6a1f", soil: "#4a3119", soilfg: "#f7ecd8", wheat: "#b07a0c", kraft: "#eadbb8", kfg: "#3b2a12", nN: "#2e7d32", nP: "#a8540a", nK: "#7a4ea3", r: "10px", rl: "18px", rb: "8px" },
    dark: { bg: "#10140b", fg: "#eef0e2", mut: "#a7b096", line: "#242c1b", line2: "#3b4830", card: "#171e11", ac: "#9ad26e", soil: "#24190c", soilfg: "#f2e3c8", wheat: "#e3b448", kraft: "#3a2f1d", kfg: "#f1e2c2", nN: "#7fcf74", nP: "#f2a65a", nK: "#c7a6ee", r: "10px", rl: "18px", rb: "8px" }
  },
  sw: ["#2f6a1f", "#8a5a1c", "#1f5f6a", "#6a2f2f"]
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i);
const has2 = v => !!(v && (Array.isArray(v) ? (v[0] || v[1]) : v));
const O = (k, d) => { const v = (LK().opts || {})["mahsool." + k]; return v == null || v === "" || (Array.isArray(v) && !has2(v)) ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const nm = v => { const n = parseFloat(norm(v == null ? "" : String(v)).replace(/[٫,]/g, ".")); return isFinite(n) && n > 0 ? n : 0; };
const sv = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;

/* ---- crops: the owner ticks them on a product (meta "crops"); each has its drawing and, for the season strip, w = winter / s = summer ---- */
const CROP = {
  wheat: ["قمح", "Wheat", "w", '<path d="M12 21V7"/><path d="M12 7.5c-2-.5-2.9-2.2-2.9-3.9 1.9.3 2.9 1.8 2.9 3.9Zm0 0c2-.5 2.9-2.2 2.9-3.9-1.9.3-2.9 1.8-2.9 3.9Z"/><path d="M12 12.2c-2.3-.5-3.3-2.2-3.3-4 2.1.3 3.3 1.8 3.3 4Zm0 0c2.3-.5 3.3-2.2 3.3-4-2.1.3-3.3 1.8-3.3 4Z"/><path d="M12 16.9c-2.3-.5-3.3-2.2-3.3-4 2.1.3 3.3 1.8 3.3 4Zm0 0c2.3-.5 3.3-2.2 3.3-4-2.1.3-3.3 1.8-3.3 4Z"/>'],
  corn: ["ذرة", "Maize", "s", '<path d="M12 3c2.1 0 3.4 3.2 3.4 7.4S14.1 18.5 12 18.5s-3.4-4-3.4-8.1S9.9 3 12 3Z"/><path d="M9 7.5h6M8.7 10.5h6.6M9 13.5h6M12 3v15.5"/><path d="M8.7 11.5C6.2 12.6 5.3 15.8 5.7 21c2-1 4.3-2.3 6.3-2.5M15.3 11.5c2.5 1.1 3.4 4.3 3 9.5-2-1-4.3-2.3-6.3-2.5"/>'],
  rice: ["أرز", "Rice", "s", '<path d="M6 21c1-6.3 4.2-11.4 9.5-14.4"/><path d="M15.5 6.6c2 .6 3.4 2.6 3.9 5.2"/><path d="M11.3 12.3c-1.8-1.2-2.4-3-2-4.7M13.4 9.8c.3-1.9 1.6-3.3 3.2-3.8"/><circle cx="18.4" cy="9.7" r=".8"/><circle cx="19.2" cy="12.4" r=".8"/><circle cx="16.9" cy="7.6" r=".8"/>'],
  cotton: ["قطن", "Cotton", "s", '<path d="M8.6 11.2a3 3 0 1 1 3.4-4 3 3 0 1 1 3.4 4 2.8 2.8 0 1 1-2.1 4.8h-2.6a2.8 2.8 0 1 1-2.1-4.8Z"/><path d="M12 16v5M9.2 18.8 12 21l2.8-2.2"/>'],
  clover: ["برسيم", "Clover", "w", '<circle cx="12" cy="7.6" r="2.7"/><circle cx="8.2" cy="11.8" r="2.7"/><circle cx="15.8" cy="11.8" r="2.7"/><path d="M12 11.5V21M12 17c1.6-1 3.2-1.2 4.6-.8"/>'],
  beans: ["فول وبقوليات", "Beans and pulses", "w", '<path d="M4.8 17.2c4.2 1 9.2-1 12.1-6 1.5-2.6 2-4.9 2-6.9-2.4 2.9-5 4.4-8 6.5s-5.3 3.5-6.1 6.4Z"/><circle cx="9.3" cy="13.6" r="1.1"/><circle cx="12.9" cy="11.2" r="1.1"/><circle cx="15.9" cy="8.2" r="1.1"/>'],
  cane: ["قصب", "Sugar cane", "", '<path d="M9.5 21V3M14 21V8"/><path d="M8 8h3M8 14h3M12.5 12.5h3M12.5 17.5h3"/><path d="M14 8c1.9-3 4.3-4.2 7-4.2-.9 3.1-3.3 4.6-7 4.2Z"/>'],
  beet: ["بنجر", "Sugar beet", "w", '<path d="M12 21c-3.5-2.6-5-5.3-5-7.9a5 5 0 0 1 10 0c0 2.6-1.5 5.3-5 7.9Z"/><path d="M12 8.2V3M12 8.2C10.1 4.9 8.1 3.9 6 3.9c.3 2.6 2.4 4.1 6 4.3Zm0 0c1.9-3.3 3.9-4.3 6-4.3-.3 2.6-2.4 4.1-6 4.3Z"/>'],
  potato: ["بطاطس", "Potatoes", "", '<path d="M5.4 14.6C3.9 11.1 6.4 6.5 11 6c3.6-.4 7.1 1.6 7.6 5.1s-1.6 7.7-6.6 7.9c-3 .1-5.5-1.2-6.6-4.4Z"/><path d="M10 10.2h.01M14.6 12.6h.01M10.6 15.2h.01"/>'],
  tomato: ["طماطم", "Tomatoes", "", '<circle cx="12" cy="13.6" r="6.9"/><path d="M12 6.7V3.6M8.4 7.6c1.1 1.5 2.3 2.2 3.6 2.2s2.5-.7 3.6-2.2"/>'],
  cucurb: ["خيار وقرعيات", "Cucumbers and squash", "s", '<path d="M5.1 16.6c-1.4-1.4-.8-3.9 1.3-6l4.2-4.2c2.1-2.1 4.6-2.7 6-1.3 1.4 1.4.8 3.9-1.3 6l-4.2 4.2c-2.1 2.1-4.6 2.7-6 1.3Z"/><path d="M17.1 4.9 19 3M9.2 10.2h.01M12.2 8.2h.01M7.7 13.3h.01M11.6 12h.01"/>'],
  onion: ["بصل وثوم", "Onions and garlic", "w", '<path d="M12 4.2c1 3.1 6 5.1 6 10a6 6 0 0 1-12 0c0-4.9 5-6.9 6-10Z"/><path d="M12 4.2V2.8M10 20c-1.5-2-1.9-4.2-1.4-6.6M14 20c1.5-2 1.9-4.2 1.4-6.6"/>'],
  veg: ["خضار تانية", "Other vegetables", "", '<path d="M15.6 8.4c-2.5-2.5-5.6-1.1-6.6 1.9L4.8 20.2l9.9-4.2c3-1 4.4-4.2 1-7.6Z"/><path d="M15.6 8.4 19 5M15.6 8.4l.6-4.3M15.6 8.4l4.3-.6M9.5 14.5l1.6 1.4M12 11l1.4 1.3"/>'],
  citrus: ["موالح", "Citrus", "", '<circle cx="12" cy="12" r="8"/><circle cx="12" cy="12" r="5.4"/><path d="M12 6.6v10.8M6.6 12h10.8M8.2 8.2l7.6 7.6M15.8 8.2l-7.6 7.6"/>'],
  grape: ["عنب", "Grapes", "", '<circle cx="8.2" cy="9.6" r="2"/><circle cx="12" cy="9.6" r="2"/><circle cx="15.8" cy="9.6" r="2"/><circle cx="10.1" cy="13.2" r="2"/><circle cx="13.9" cy="13.2" r="2"/><circle cx="12" cy="16.8" r="2"/><path d="M12 7.6V3.2M12 4.6c1.4-1.1 3-1.3 4.4-.5"/>'],
  mango: ["مانجو", "Mango", "", '<path d="M6.8 18.2C3.9 15.1 4.4 9.6 8.4 6.6S17 4 19 7.5s0 9.6-5 11.6c-3 1.2-5.4 1.2-7.2-.9Z"/><path d="M15 5.3c.5-1.1 1.6-2.1 3-2.3"/>'],
  straw: ["فراولة", "Strawberries", "w", '<path d="M12 21c-4-2-7-6-7-10 0-2 1.5-3 3.5-3 1.4 0 2.4.5 3.5.5S14.1 8 15.5 8C17.5 8 19 9 19 11c0 4-3 8-7 10Z"/><path d="m9 5.8 3 2.2 3-2.2M12 8V3.5M10 12h.01M14 12h.01M12 15h.01M9.6 15.8h.01M14.4 15.8h.01"/>'],
  palm: ["نخيل", "Date palms", "", '<path d="M12 21V10.5"/><path d="M12 10.5C9 6.6 6 6.3 3 7.8M12 10.5c3-3.9 6-4.2 9-2.7M12 10.5C11.2 6.6 8.7 4.4 6 3.8M12 10.5c.8-3.9 3.3-6.1 6-6.7"/><path d="M10.5 14.5h3M10.5 18h3"/>'],
  olive: ["زيتون", "Olives", "", '<path d="M4 20 18.5 5.5"/><path d="M8.4 15.6c-2-.4-3.1-1.9-3.2-3.5 1.9.2 2.9 1.6 3.2 3.5ZM12.6 11.4c-.4-2 .2-3.6 1.6-4.4.6 1.7 0 3.4-1.6 4.4Z"/><ellipse cx="15.2" cy="13.4" rx="1.9" ry="2.6" transform="rotate(-40 15.2 13.4)"/><ellipse cx="10.4" cy="7.4" rx="1.7" ry="2.3" transform="rotate(-40 10.4 7.4)"/>'],
  fruit: ["فاكهة تانية", "Other fruit", "", '<path d="M12 7.2c-2-1.5-6.2-1-6.2 4.1 0 4.1 2.6 9.2 6.2 8.2 3.6 1 6.2-4.1 6.2-8.2 0-5.1-4.2-5.6-6.2-4.1Z"/><path d="M12 7.2c0-2 1-3.5 3-4.2"/>'],
  orn: ["نباتات زينة", "Ornamental plants", "", '<circle cx="12" cy="8.6" r="1.7"/><path d="M12 6.9c-1-3.2 1.4-4.2 1.9-1.6M13.7 9.1c3.1.9 3.3-1.6 1-2.5M12.6 10.2c1.4 3-1.2 3.8-1.6 1.2M10.3 8.9c-3.1-.5-3-3.1-.3-2.5"/><path d="M12 10.4V21M12 16.5c2-1.6 3.8-1.6 5-1"/>']
};
const cropI = k => sv(CROP[k] ? CROP[k][3] : CROP.orn[3], "cr");
const cropN = k => CROP[k] ? _(CROP[k][0], CROP[k][1]) : "";
const cropsOf = p => (Array.isArray(p.x.crops) ? p.x.crops : []).filter(k => CROP[k]);

/* ---- what a product is (meta "kind") ---- */
const KIND = {
  fert: ["سماد", "Fertiliser", "أسمدة", "Fertilisers", '<path d="M6.2 7.2c0-1.6.5-3.1 1.5-4.2h8.6c1 1.1 1.5 2.6 1.5 4.2 0 4 1.6 6.9 1.6 10.4 0 2-1.4 3.4-3.4 3.4H8c-2 0-3.4-1.4-3.4-3.4 0-3.5 1.6-6.4 1.6-10.4Z"/><path d="M7.7 3c1 1 2.4 1.5 4.3 1.5S15.3 4 16.3 3M9 12h6M9 15.2h4"/>'],
  pest: ["مبيد", "Pesticide", "مبيدات", "Pesticides", '<path d="M9 8.5h6l1 3v8.5a1 1 0 0 1-1 1H9a1 1 0 0 1-1-1v-8.5Z"/><path d="M10 8.5V5.2h4v3.3M14 5.2h3.2l2 1.6M10 15.5h4"/><path d="M20.5 4h.01M21.5 7.2h.01M19.6 9.3h.01"/>'],
  seed: ["بذور وتقاوي", "Seeds", "بذور وتقاوي", "Seeds", '<path d="M6 3h12v18H6Z"/><path d="M6 7h12"/><path d="M12 18.5c-2-1-3-3-3-5.2 2 0 3 1.6 3 5.2Zm0 0c2-1 3-3 3-5.2-2 0-3 1.6-3 5.2Z"/>'],
  grow: ["منشط ومنظم نمو", "Growth booster", "منشطات ومنظمات نمو", "Growth boosters", '<path d="M12 21v-8.5"/><path d="M12 12.5c-4 0-6-2-6-6.1 4 0 6 2.1 6 6.1Zm0 0c0-4 2-6.1 6-6.1 0 4.1-2 6.1-6 6.1Z"/><path d="m17.5 2.5 2.3 2.3-2.3 2.3M19.8 4.8h-3.4"/>'],
  irr: ["ري", "Irrigation", "مستلزمات الري", "Irrigation", '<path d="M3 7.5h18"/><path d="M7.5 7.5v3M16.5 7.5v3"/><path d="M7.5 13.6c0 1-.7 1.8-1.5 1.8s-1.5-.8-1.5-1.8S6 11 6 11s1.5 1.6 1.5 2.6ZM16.5 18.6c0 1-.7 1.8-1.5 1.8s-1.5-.8-1.5-1.8S15 16 15 16s1.5 1.6 1.5 2.6Z"/>'],
  tool: ["أدوات ومعدات", "Tools and equipment", "أدوات ومعدات", "Tools and equipment", '<path d="m18.8 3 2.2 2.2-3 3L15.8 6Z"/><path d="m16.9 7.1-6.6 6.6"/><path d="M10.3 13.7c-2-2-5-1.1-6 1.4L3 21l5.9-1.3c2.5-1 3.4-4 1.4-6Z"/>'],
  feed: ["أعلاف", "Animal feed", "أعلاف", "Animal feed", '<path d="M3 11h18l-2 7.5H5Z"/><path d="M7 11c0-2 2-3.2 5-3.2s5 1.2 5 3.2"/><path d="M9.2 6c0-1.2.6-2.2 1.7-2.4M13.4 5c0-1 .6-1.6 1.6-1.6"/>']
};
const kindOf = p => KIND[p.x.kind] ? p.x.kind : "";
const kindI = k => sv(KIND[k] ? KIND[k][4] : KIND.fert[4], "kd");
const kindP = k => _(KIND[k][2], KIND[k][3]);
const kindT = p => { const k = kindOf(p); return k ? `<span class="kt">${kindI(k)}${_(KIND[k][0], KIND[k][1])}</span>` : ""; };
const HOW = { spray: ["رش على الورق", "Foliar spray", "pest"], drip: ["مع ميّه الري", "With the irrigation water", "irr"], soil: ["نثر في الأرض", "Spread on the soil", "fert"], seedt: ["معاملة بذور", "Seed treatment", "seed"], bait: ["طُعم", "Bait", "pest"] };

/* ---- N-P-K, from the three numbers the owner typed ---- */
const npk = p => { const a = [nm(p.x.n), nm(p.x.p), nm(p.x.k)].map(v => Math.min(100, v)); return a.some(Boolean) ? a : null; };
const npkS = a => a.map(v => num(v)).join("-");
const NPKN = [["نيتروجين", "Nitrogen", "N", "nN"], ["فوسفور", "Phosphorus", "P", "nP"], ["بوتاسيوم", "Potassium", "K", "nK"]];
const npkMini = p => { const a = npk(p); if (!a) return ""; const mx = Math.max(...a, 1); return `<p class="npm" title="N-P-K ${npkS(a)}"><b dir="ltr">${npkS(a)}</b><span class="bars" aria-hidden="true">${a.map((v, i) => `<i class="${v ? "" : "z"}" style="--h:${Math.max(10, v / mx * 100)}%;--c:var(--${NPKN[i][3]})"></i>`).join("")}</span><span class="sr">N-P-K</span></p>`; };
const npkBig = p => { const a = npk(p); if (!a) return ""; return `<div class="npk"><div class="npt"><small>N-P-K</small><b dir="ltr">${npkS(a)}</b></div><div class="npl">${a.map((v, i) => `<div style="--c:var(--${NPKN[i][3]})"><span class="nl" dir="ltr">${NPKN[i][2]}</span><span class="nmn">${_(NPKN[i][0], NPKN[i][1])}</span><span class="ntr"><i style="width:${v}%"></i></span><b>${num(v)}%</b></div>`).join("")}</div></div>`; };

/* ---- the rate and the calculator ---- */
const DU = { kg: ["كيلو", "kg", "m", 1000], g: ["جرام", "g", "m", 1], l: ["لتر", "L", "v", 1000], ml: ["مللي", "ml", "v", 1], u: ["قطعة", "pcs", "u", 1] };
const PER = { fd: ["للفدان", "per feddan"], qr: ["للقيراط", "per qirat"], tr: ["للشجرة", "per tree"], w100: ["لكل 100 لتر ميّه", "per 100 L of water"] };
const UW = [["kg", /(كيلو|كجم|كغ|\bkgs?\b|kilo)/i], ["g", /(جرام|غرام|\bجم\b|\bgr?a?m?s?\b)/i], ["ml", /(مللي|ملي|\bمل\b|سم3|سم³|\bcc\b|\bml\b)/i], ["l", /(لتر|\bltr?\b|liter|litre)/i]];
const duOf = p => DU[p.x.du] ? p.x.du : "kg", perOf = p => PER[p.x.per] ? p.x.per : "fd";
/* the rows «جدول المعدلات»: {c crop, d rate (a number in the product's unit), w when} */
const rows = p => (Array.isArray(p.x.use) ? p.x.use : []).filter(r => r && (r.c || r.ce || r.d || r.w || r.we));
const rRows = p => rows(p).filter(r => nm(r.d) > 0);
const rate0 = p => nm(p.x.dose);
const canCalc = p => rate0(p) > 0 || rRows(p).length > 0;
/* how much one pack holds, in the rate's unit: the chosen size when its name says it («شكارة 25 كيلو»), else the owner's number */
const packOf = (p, v) => {
  const du = duOf(p), d = DU[du];
  const fromV = v && v.vals && v.vals.map((x, i) => valN(p, i, x)).join(" ");
  if (fromV && d[2] !== "u") { for (const [u, re] of UW) { if (DU[u][2] !== d[2]) continue; const m0 = re.exec(fromV), n0 = m0 && /(\d+(?:[.,]\d+)?)/.exec(norm(fromV.slice(0, m0.index + 1).slice(-14))); if (n0) return nm(n0[1]) * DU[u][3] / d[3]; } }
  return nm(p.x.pack);
};
const amt = (n, du) => { const d = DU[du]; if (d[2] === "m" && du === "g" && n >= 1000) return amt(n / 1000, "kg"); if (d[2] === "v" && du === "ml" && n >= 1000) return amt(n / 1000, "l"); const r = n >= 100 ? Math.round(n) : Math.round(n * 10) / 10; return `${num(r)} ${_(d[0], d[1])}`; };
const rateT = (p, r) => `${amt(r == null ? rate0(p) : r, duOf(p))} ${_(PER[perOf(p)][0], PER[perOf(p)][1])}`;
const UNIT = p => p.un ? esc(p.un) : "";
const packs = (n, p) => p.un ? `${num(n)} × ${UNIT(p)}` : S.lang === "en" ? `${num(n)} ${n === 1 ? "pack" : "packs"}` : n === 1 ? "عبوة واحدة" : n === 2 ? "عبوتين" : n <= 10 ? `${num(n)} عبوات` : `${num(n)} عبوة`;
/* the farmer's land, kept on his phone: {a: number, u: "fd"|"qr"} */
const LAND = () => { const v = ls.get("mahsool-land", null); return v && nm(v.a) > 0 && (v.u === "fd" || v.u === "qr") ? v : null; };
const landT = L => L.u === "fd" ? _(`${num(L.a)} فدان`, `${num(L.a)} feddan`) : _(`${num(L.a)} قيراط`, `${num(L.a)} qirat`);
const feddans = L => L.u === "fd" ? L.a : L.a / 24;
const capQ = (p, v, n) => { const st = v && v.st != null && p.om !== "order" ? Math.max(0, v.st) : 999, mx = Math.min(+((SH.order || {}).maxQty) || 999, p.mx || 999, st); return { n: Math.max(p.mn || 1, Math.min(n, mx)), cut: n > mx, st: n > mx && mx === st }; };
const cutT = c => c.st ? _(`المتاح ${num(c.n)} بس دلوقتي`, `Only ${num(c.n)} available now`) : _(`أقصى عدد في الطلب الواحد ${num(c.n)}`, `At most ${num(c.n)} in one order`);
/* {need, pack, n (packs or 0), cut} for an input; null when it can't be worked out */
const calc = (p, inp) => {
  const per = perOf(p), r = inp.r != null && rRows(p)[inp.r] ? nm(rRows(p)[inp.r].d) : rate0(p); if (!r) return null;
  const a = nm(inp.a); if (!a) return null;
  const fd = inp.u === "qr" ? a / 24 : a, need = per === "fd" ? fd * r : per === "qr" ? fd * 24 * r : per === "tr" ? a * r : a / 100 * r;
  const v = varOf(p, sel(p)), pk = packOf(p, v), n = pk > 0 ? Math.ceil(need / pk - 1e-9) : 0, c = n ? capQ(p, v, n) : { n: 0, cut: false };
  return { need, pk, n: c.n, cut: c.cut, raw: n, v };
};
/* what the farmer's land takes of a product: only for a rate per feddan or qirat with a pack size */
const forLand = p => { const L = LAND(); if (!L || !p.av || !rate0(p) || !(perOf(p) === "fd" || perOf(p) === "qr")) return null; const c = calc(p, { a: L.a, u: L.u }); return c && c.n ? c : null; };

/* ---- the season (Cairo's month): winter crops October to March, summer crops April to September ---- */
const SEA = {
  w: { n: ["الموسم الشتوي", "The winter season"], t: ["وقت زراعة وتسميد المحاصيل الشتوي", "Time to sow and feed the winter crops"] },
  s: { n: ["الموسم الصيفي", "The summer season"], t: ["وقت زراعة وتسميد المحاصيل الصيفي", "Time to sow and feed the summer crops"] }
};
const month = () => { try { return +new Intl.DateTimeFormat("en-US", { timeZone: "Africa/Cairo", month: "numeric" }).format(new Date()); } catch (e) { return new Date().getMonth() + 1; } };
const seaK = () => { const m0 = month(); return m0 >= 10 || m0 <= 3 ? "w" : "s"; };
const cropCount = l => { const c = {}; l.forEach(p => cropsOf(p).forEach(k => { c[k] = (c[k] || 0) + 1; })); return c; };

/* ---- filters (the list keeps them while the farmer moves around) ---- */
const F = { crop: "", kind: "", org: 0, so: "", n: 24, at: "" };
const fit = p => (!F.crop || cropsOf(p).includes(F.crop)) && (!F.kind || kindOf(p) === F.kind) && (!F.org || p.x.org === true);

/* ---- pieces ---- */
const heart = p => `<button class="ic fv" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Favourite")}">${ico("heart")}</button>`;
const crops0 = (p, n) => { const l = cropsOf(p); return l.length ? `<p class="crs" aria-label="${_("بيناسب", "Suits")}: ${esc(l.map(cropN).join(_("، ", ", ")))}">${l.slice(0, n).map(k => `<span title="${esc(cropN(k))}">${cropI(k)}</span>`).join("")}${l.length > n ? `<span class="mo">+${l.length - n}</span>` : ""}</p>` : ""; };
const landL = p => { const c = forLand(p); return c ? `<p class="ld">${ico("pin")} ${_("لأرضك", "For your land")}: <b>${packs(c.n, p)}</b></p>` : ""; };
const card = p => `<article class="mc" data-p="${p.id}"><a class="ph" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(p.im[0], "", "", "(min-width:820px) 22vw, 46vw")}</a>${badge(p)}<div class="in">${kindT(p)}<h3><a ${lnk(p)}>${pn(p)}</a></h3>${npkMini(p)}${window.rate(p)}${crops0(p, 4)}${landL(p)}<div class="r"><b>${pr(p)}${p.un ? `<small> / ${UNIT(p)}</small>` : ""}</b>${p.av ? `<button class="ad" data-a="add:${p.id}" aria-label="${_("ضيف", "Add")} ${esc(pnt(p))}">${ico("plus")}</button>` : ""}</div>${cd(p.u)}</div></article>`;
const more = n => n > F.n ? `<button class="gho mr" data-a="mmore">${_(`وريني كمان (${n - F.n})`, `Show more (${n - F.n})`)}</button>` : "";
const gridH = (l, at) => { if (F.at !== at) { F.at = at; F.n = 24; } return `<div class="gr">${l.slice(0, F.n).map(card).join("")}</div>${more(l.length)}`; };
const row = (ti, l, c, sub) => l.length ? `<section class="sec ${c || ""}"><div class="sh"><h2>${ti}</h2>${sub || ""}</div><div class="row" data-k="r${c || ""}">${l.slice(0, 14).map(card).join("")}</div></section>` : "";

/* the field drawn when there's no picture (furrows running to the horizon, the sun, sprouts) */
const FIELD = () => { const rw = []; for (let i = 0; i < 9; i++) { const x0 = -40 + i * 60, x1 = x0 + 30; rw.push(`<path class="fu" d="M200 118 L${x0} 300 L${x1} 300 Z"/>`); } const sp = []; [[0.35, 8], [0.55, 6], [0.78, 5]].forEach(([d, n], j) => { for (let i = 0; i < n; i++) { const xx = 200 + (i - (n - 1) / 2) * (d * 120), yy = 118 + d * 182, s = 0.5 + d; sp.push(`<g class="sp" style="--d:${(j * 3 + i) * 0.08}s" transform="translate(${xx.toFixed(1)} ${yy.toFixed(1)}) scale(${s.toFixed(2)})"><path d="M0 0v-9"/><path d="M0-6c-4 0-6-2-6-6 4 0 6 2 6 6Zm0-2c0-4 2-6 6-6 0 4-2 6-6 6Z"/></g>`); } }); return `<svg class="fld" viewBox="0 0 400 300" preserveAspectRatio="xMidYMid slice" aria-hidden="true"><circle class="sun" cx="318" cy="84" r="26"/><path class="hz" d="M0 118 C80 108 140 112 200 118 S320 126 400 112 V300 H0 Z"/>${rw.join("")}${sp.join("")}</svg>`; };

/* the land box: the farmer types his area once; every product with a rate shows what it takes */
const landBox = () => { const L = LAND(), u = L ? L.u : O("area", "fd") === "qr" ? "qr" : "fd", n = t.P.filter(p => rate0(p) && (perOf(p) === "fd" || perOf(p) === "qr")).length; if (!n) return ""; return `<form class="lb" data-s="mland" aria-labelledby="lbt"><p class="lbt" id="lbt">${ico("pin")} ${_("أرضك مساحتها كام؟", "How big is your land?")}</p><div class="lbr"><input id="mlA" type="text" inputmode="decimal" autocomplete="off" maxlength="7" value="${L ? esc(num(L.a)) : ""}" placeholder="${_("مثلًا 3", "e.g. 3")}" aria-label="${_("المساحة", "The area")}"><div class="seg" role="group" aria-label="${_("الوحدة", "Unit")}"><button type="button" data-a="mlu:fd" aria-pressed="${u === "fd"}">${_("فدان", "Feddan")}</button><button type="button" data-a="mlu:qr" aria-pressed="${u === "qr"}">${_("قيراط", "Qirat")}</button></div><button class="cta">${L ? _("احسب تاني", "Work it out again") : _("احسبلي", "Work it out")}</button></div><p class="lbn">${L ? `${_("هنحسبلك الكميات على", "Quantities worked out for")} <b>${landT(L)}</b> · <button type="button" class="lk" data-a="mlx">${_("امسح", "Clear")}</button>` : _("هنقولك كل سماد محتاج منه كام عبوة لأرضك.", "We'll tell you how many packs of each one your land takes.")}</p></form>`; };

const hero = () => {
  const h = LK().hero || {}, ti = has2(h.title) ? E(h.title) : E(SH.name), ks = Object.keys(KIND).filter(k => t.P.some(p => p.av && kindOf(p) === k)), kl = ks.map(kindP), cl = t.P.some(p => p.av && rate0(p)), k3 = kl.slice(0, 3), kt = !kl.length ? "" : kl.length > 3 ? k3.join(_("، ", ", ")) + _(" وغيرهم", " and more") : k3.length === 1 ? k3[0] : k3.slice(0, -1).join(_("، ", ", ")) + _(" و", " and ") + k3[k3.length - 1], tx = has2(h.text) ? E(h.text) : kt ? esc(kt + (cl ? _("، والكمية محسوبة على مساحة أرضك.", ", with the quantity worked out for your land.") : ".")) : cl ? _("الكمية محسوبة على مساحة أرضك.", "The quantity worked out for your land.") : "", bt = h.link ? link(h.link) : `href="${url("list", "all")}" data-a="go:list:all"`;
  return `<section class="hero ${h.img ? "pic" : ""}"><div class="hx"><h1>${ti}</h1>${tx ? `<p>${tx}</p>` : ""}<div class="hb"><a class="cta" ${bt}>${E(has2(h.btn) ? h.btn : ["شوف المنتجات", "See the products"])}</a></div>${landBox()}</div><div class="hv">${h.img ? `<div class="hpi">${pict(h)}</div>` : ""}${FIELD()}</div></section>`;
};
const needRow = () => { const L = LAND(); if (!L) return ""; const ko = Object.keys(KIND), l = t.P.filter(p => p.av && forLand(p)).sort((a, b) => (ko.indexOf(kindOf(a)) + 1 || 99) - (ko.indexOf(kindOf(b)) + 1 || 99) || b.sd - a.sd).slice(0, 14); return l.length ? `<section class="sec nd"><div class="sh"><h2>${_("محتاجه لأرضك", "What your land takes")}</h2><p class="mutp">${_(`على ${landT(L)}، من معدل كل منتج`, `For ${landT(L)}, from each product's rate`)}</p></div><div class="row" data-k="rnd">${l.map(p => { const c = forLand(p); return `<article class="nc" data-p="${p.id}"><a class="ph" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(p.im[0], "", "", "120px")}</a><div class="in">${kindT(p)}<h3><a ${lnk(p)}>${pn(p)}</a></h3><p class="mutp sm">${rateT(p)}</p><p class="nq"><b>${packs(c.n, p)}</b> · ${m((c.v ? c.v.pr : p.lo) * c.n)}</p><button class="cta w sm" data-a="mput:${p.id}:${c.n}">${_("ضيفهم للسلة", "Add them to the bag")}</button></div></article>`; }).join("")}</div></section>` : ""; };
const seasonBar = () => { if (O("season", true) === false) return ""; const k = seaK(), c = cropCount(t.P.filter(p => p.av)), l = Object.keys(CROP).filter(x => CROP[x][2] === k && c[x]); if (!l.length) return ""; return `<section class="sea0"><div class="seh"><span class="sei" aria-hidden="true">${sv(k === "w" ? CROP.wheat[3] : CROP.corn[3])}</span><div><h2>${_("إحنا في ", "We're in ")}${E(SEA[k].n)}</h2><p>${E(SEA[k].t)}</p></div></div><div class="chips" data-k="sea">${l.map(x => `<a href="${url("list", "all")}" data-a="mcrop:${x}">${cropI(x)}<span>${esc(cropN(x))}</span><small>${c[x]}</small></a>`).join("")}</div></section>`; };
const cropTiles = () => { const c = cropCount(t.P), l = Object.keys(CROP).filter(x => c[x]); if (l.length < 2) return ""; return `<section class="sec cp"><div class="sh"><h2>${_("دوّر بمحصولك", "Shop by crop")}</h2></div><div class="ct" data-k="ct">${l.map(x => `<a href="${url("list", "all")}" data-a="mcrop:${x}"><span class="cti">${cropI(x)}</span><b>${esc(cropN(x))}</b><small>${_(`${c[x]} منتج`, `${c[x]} ${c[x] === 1 ? "product" : "products"}`)}</small></a>`).join("")}</div></section>`; };
const askBand = p => { const w = askWays(p || null); if (!w) return ""; const eng = O("eng", false) === true, bulk = O("bulk", null); return `<section class="ask0"><div class="akt"><span class="aki" aria-hidden="true">${sv(KIND.grow[4])}</span><div><h2>${eng ? _("اسأل المهندس الزراعي", "Ask our agronomist") : _("مش متأكد تستخدم إيه؟", "Not sure what to use?")}</h2><p>${eng ? _("قوله محصولك ومساحتك وإيه اللي ظاهر على الزرع، ويقولك تستخدم إيه وإمتى.", "Tell him your crop, your area and what you see on the plants: he'll say what to use and when.") : _("قولنا محصولك ومساحتك ونقولك المناسب ليها.", "Tell us your crop and your area and we'll tell you what suits them.")}</p>${bulk ? `<p class="bk">${ico("truck")} ${E(bulk)}</p>` : ""}</div></div><div class="akw">${w}</div></section>`; };

/* ---- a product's page ---- */
const ui = p => S.ui.pP === p.id ? S.ui.p0 : (S.ui.pP = p.id, S.ui.p0 = { i: null, q: p.mn || 1, r: 0, a: null, u: null });
const tags = p => { const l = []; if (p.x.org === true) l.push(`<span class="tg org">${ico("leaf")}${_("مسموح في الزراعة العضوية", "Allowed in organic farming")}</span>`); const k = kindOf(p); if (k === "pest" && nm(p.x.phi)) l.push(`<span class="tg phi">${ico("clock")}${_(`الحصاد بعد ${num(nm(p.x.phi))} يوم من آخر رشة`, `Harvest ${num(nm(p.x.phi))} days after the last spray`)}</span>`); return l.length ? `<p class="tgs">${l.join("")}</p>` : ""; };
const label = p => {
  const a = npkBig(p), how = HOW[p.x.how], when = tx2(p.x.when), reg = String(p.x.reg || "").trim(), phi = nm(p.x.phi), pk = packOf(p, varOf(p, sel(p))), cr = cropsOf(p), R0 = rows(p), du = duOf(p), L = [];
  if (rate0(p)) L.push([_("المعدل", "Rate"), rateT(p)]);
  if (pk && !p.o.length) L.push([_("العبوة فيها", "One pack holds"), amt(pk, du)]);
  if (how) L.push([_("طريقة الاستخدام", "How it's used"), `${sv(KIND[how[2]][4])} ${_(how[0], how[1])}`]);
  if (when) L.push([_("ميعاد الاستخدام", "When"), esc(when)]);
  if (phi) L.push([_("فترة الأمان قبل الحصاد", "Days before harvest"), _(`${num(phi)} يوم`, `${num(phi)} days`)]);
  if (p.x.org === true) L.push([_("الزراعة العضوية", "Organic farming"), _("مسموح", "Allowed")]);
  if (reg) L.push([_("رقم التسجيل", "Registration no."), `<bdi>${esc(reg)}</bdi>`]);
  if (!a && !L.length && !cr.length && !R0.length) return "";
  return `<section class="lbl" aria-labelledby="lblh"><header><h2 id="lblh">${_("البطاقة الفنية", "The label")}</h2>${kindT(p)}</header>${a}${L.length ? `<dl>${L.map(x => `<div><dt>${x[0]}</dt><dd>${x[1]}</dd></div>`).join("")}</dl>` : ""}${cr.length ? `<div class="lcr"><h3>${_("بيناسب", "Suits")}</h3><ul>${cr.map(k => `<li><a href="${url("list", "all")}" data-a="mcrop:${k}">${cropI(k)}<span>${esc(cropN(k))}</span></a></li>`).join("")}</ul></div>` : ""}${R0.length ? `<div class="ltb"><h3>${_("المعدل لكل محصول", "The rate for each crop")}</h3><table><thead><tr><th>${_("المحصول", "Crop")}</th><th>${_("المعدل", "Rate")}</th><th>${_("الميعاد", "When")}</th></tr></thead><tbody>${R0.map(r => `<tr><td>${esc(_([r.c || r.ce || "", r.ce || r.c || ""]))}</td><td>${nm(r.d) ? rateT(p, nm(r.d)) : esc(r.d || "")}</td><td>${esc(_([r.w || r.we || "", r.we || r.w || ""]))}</td></tr>`).join("")}</tbody></table></div>` : ""}${kindOf(p) === "pest" ? `<p class="wrn">${ico("shield")} ${_("اقرا التعليمات اللي على العبوة قبل الاستخدام، والبس جوانتي وكمامة وانت بترش، وخليه بعيد عن الأطفال والأكل والحيوانات.", "Read the instructions on the pack before use, wear gloves and a mask while spraying, and keep it away from children, food and animals.")}</p>` : ""}</section>`;
};
const calcRes = p => {
  const u = ui(p), per = perOf(p), c = calc(p, { a: u.a, u: u.u, r: rRows(p).length ? u.r : null });
  return !c ? `<p class="cq0">${per === "w100" ? _("اكتب كمية الميّه اللي هترش بيها.", "Type how much water you'll spray with.") : per === "tr" ? _("اكتب عدد الشجر.", "Type how many trees.") : _("اكتب مساحة أرضك.", "Type your area.")}</p>` : `<div class="cq"><p>${_("هتحتاج حوالي", "You'll need about")} <b>${amt(c.need, duOf(p))}</b></p>${c.n ? `<p class="cqn">= <b>${packs(c.n, p)}</b>${c.pk ? ` <small>(${_("العبوة", "a pack")} ${amt(c.pk, duOf(p))})</small>` : ""}</p>${c.cut ? `<p class="err">${cutT(c)}</p>` : ""}<button class="cta w" data-a="mput:${p.id}:${c.n}">${_("ضيف", "Add")} ${packs(c.n, p)} · ${m((c.v ? c.v.pr : p.lo) * c.n)}</button>` : p.o.length ? `<p class="mutp sm">${_("اختار الحجم فوق ونقولك محتاج منه كام.", "Choose the size above and we'll say how many you need.")}</p>` : ""}</div>`;
};
const calcBox = p => {
  if (!canCalc(p) || !p.av) return ""; const u = ui(p), L = LAND(), per = perOf(p), R1 = rRows(p), area = per === "fd" || per === "qr";
  if (u.a == null) { u.a = area && L ? L.a : ""; u.u = area && L ? L.u : O("area", "fd") === "qr" ? "qr" : "fd"; }
  const inL = per === "tr" ? _("عدد الشجر", "How many trees") : per === "w100" ? _("كمية الميّه باللتر", "Water in litres") : _("المساحة", "The area");
  return `<section class="calc" id="mcal" aria-labelledby="mcah"><h2 id="mcah">${sv('<rect x="5" y="3" width="14" height="18" rx="2"/><path d="M8 7h8M8 11h2M12 11h2M16 11h.01M8 14.5h2M12 14.5h2M16 14.5v3M8 18h2M12 18h2"/>')} ${_("احسب احتياجك", "Work out what you need")}</h2><p class="mutp sm">${_("المعدل", "Rate")}: ${R1.length ? _("حسب المحصول", "by crop") : rateT(p)}</p>${R1.length ? `<label class="fl">${_("المحصول", "The crop")}<select data-c="mcr:${p.id}">${R1.map((r, i) => `<option value="${i}"${+u.r === i ? " selected" : ""}>${esc(_([r.c || r.ce || "", r.ce || r.c || ""]))} · ${rateT(p, nm(r.d))}</option>`).join("")}</select></label>` : ""}<div class="cin"><label class="fl">${inL}<input id="mcA" type="text" inputmode="decimal" autocomplete="off" maxlength="7" data-i="mca:${p.id}" value="${esc(u.a === "" ? "" : num(nm(u.a)))}" placeholder="${per === "w100" ? "20" : "1"}"></label>${area ? `<div class="seg" role="group" aria-label="${_("الوحدة", "Unit")}"><button type="button" data-a="mcu:${p.id}:fd" aria-pressed="${u.u === "fd"}">${_("فدان", "Feddan")}</button><button type="button" data-a="mcu:${p.id}:qr" aria-pressed="${u.u === "qr"}">${_("قيراط", "Qirat")}</button></div>` : per === "w100" ? `<div class="seg"><button type="button" data-a="mcw:${p.id}:20">${_("رشاشة 20 لتر", "A 20 L sprayer")}</button><button type="button" data-a="mcw:${p.id}:200">${_("برميل 200 لتر", "A 200 L drum")}</button></div>` : ""}</div><div id="mcR" aria-live="polite">${calcRes(p)}</div></section>`;
};
const qty = p => { const u = ui(p); return `<div class="pq"><b>${_("العدد", "How many")}${p.un ? ` <small>(${UNIT(p)})</small>` : ""}</b>${`<span class="stp"><button data-a="mq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${num(u.q)}</b><button data-a="mq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span>`}</div>`; };
const tabs = a => { const k = CATS[a], top = k && k.p ? k.p : a || "all", it = [["all", _("الكل", "All")], ...t.cats.map(c => [c.id, E(c.n)]), ...(sale().length ? [["sale", _("العروض", "Offers")]] : [])]; return it.length > 2 ? `<div class="chips tabs" data-k="tb">${it.map(x => `<a href="${url("list", x[0])}" data-a="go:list:${x[0]}" ${x[0] === top ? 'aria-current="true"' : ""}>${x[1]}</a>`).join("")}</div>` : ""; };
/* the bag's weight: when every sack says how much it holds */
const weight = () => { let kg = 0, lt = 0; for (const l of C()) { const p = P(l.id); if (!p) continue; const du = duOf(p), pk = packOf(p, V(l.v)); if (!pk || !DU[du]) continue; if (DU[du][2] === "m") kg += pk * DU[du][3] / 1000 * l.q; else if (DU[du][2] === "v") lt += pk * DU[du][3] / 1000 * l.q; } return kg >= 1 || lt >= 1 ? `<p class="wt">${ico("truck")} ${_("طلبك كله حوالي", "Your order is about")} ${[kg >= 1 ? amt(kg, "kg") : "", lt >= 1 ? amt(lt, "l") : ""].filter(Boolean).join(_(" و", " and "))}</p>` : ""; };
/* rows that scroll sideways stay where they were when the page is drawn again */
const SX = {}; let SV = "";
addEventListener("scroll", e => { const k = e.target.dataset && e.target.dataset.k; if (k) SX[k] = e.target.scrollLeft; }, true);
const rowsX = () => { const v = S.view + S.arg; if (v !== SV) { SV = v; for (const k in SX) delete SX[k]; } document.querySelectorAll("#st [data-k]").forEach(e => { const k = e.dataset.k, c = e.querySelector("[aria-current=true],[aria-pressed=true]"); if (SX[k] != null) e.scrollLeft = SX[k]; else if (c && e.scrollWidth > e.clientWidth) { const r = c.getBoundingClientRect(), q = e.getBoundingClientRect(); e.scrollLeft += r.left + r.width / 2 - q.left - q.width / 2; } }); };
const saveLand = (a, u) => { const n = nm(a); if (!n) { ls.set("mahsool-land", null); return false; } ls.set("mahsool-land", { a: Math.min(n, 99999), u: u === "qr" ? "qr" : "fd" }); return true; };
const putN = (p, n, el) => { if (!p || !p.av) return; n = Math.max(1, +n || 1); const v = varOf(p, sel(p)); if (p.o.length && !sel(p).every(Boolean)) { if (S.view === "p" && String(S.arg) === String(p.id)) return buy(p, { q: n }); A.go("p", p.id); return; } const c = capQ(p, v, n); const k = buy(p, { q: c.n, from: el && el.closest("[data-p]") ? el.closest("[data-p]").querySelector("img") : document.querySelector("#st .pv img"), quiet: 1 }); if (k) toast(_(`اتضاف ${packs(c.n, p)}`, `Added ${packs(c.n, p)}`), _("شوف السلة", "View bag"), "cart"); };

Object.assign(t, {
  init() { window.grid = l => `<div class="gr">${l.map(card).join("")}</div>`; },
  hd: () => `<header class="hd">${S.view === "home" ? hb.menu() : hb.back()}${brand("wm")}<nav aria-label="${_("الأقسام", "Categories")}">${menuItems().filter(x => x.t !== "home").map(x => mLink(x, "")).join("")}</nav><div class="r">${hb.search()}${hb.lang()}${hb.theme()}${hb.bag()}</div></header>`,
  home: () => {
    const all = t.P;
    return `${hero()}${needRow()}${seasonBar()}${cropTiles()}${secs(["look", ...(all.length < 13 ? ["new", "best"] : [])])}${all.length ? `<section class="sec"><div class="sh"><h2>${_("كل المنتجات", "All products")}</h2></div>${gridH(all, "home")}</section>` : `<section class="sec"><p class="mutp">${_("المنتجات لسه بتتجهّز.", "The products are on their way.")}</p></section>`}${askBand()}${revSec()}`;
  },
  list: a => {
    const k = CATS[a], base = inCat(a || "all"), ks = Object.keys(KIND).filter(x => base.some(p => kindOf(p) === x)), cc = cropCount(base), cs = Object.keys(CROP).filter(x => cc[x]), og = base.some(p => p.x.org === true) && base.some(p => p.x.org !== true);
    if (F.crop && !cc[F.crop]) F.crop = ""; if (F.kind && !ks.includes(F.kind)) F.kind = "";
    const l = sortBy(base.filter(fit), F.so), sb = k ? (k.p && CATS[k.p] ? CATS[k.p].sub : k.sub) : [], on = F.crop || F.kind || F.org;
    return `<section class="sec ls"><h1>${k ? E(k.n) : a === "sale" ? _("العروض", "Offers") : F.crop ? _(`منتجات ${cropN(F.crop)}`, `For ${cropN(F.crop)}`) : _("كل المنتجات", "All products")}</h1>${k && _(k.d || ["", ""]) ? `<p class="mutp">${E(k.d)}</p>` : ""}${tabs(a)}${sb.length ? `<div class="chips tabs s" data-k="ts">${sb.map(s => `<a href="${url("list", s.id)}" data-a="go:list:${s.id}" ${s.id === a ? 'aria-current="true"' : ""}>${E(s.n)}</a>`).join("")}</div>` : ""}${cs.length > 1 ? `<div class="chips crf" data-k="cf" role="group" aria-label="${_("المحصول", "Crop")}">${cs.map(x => `<button data-a="mcf:${x}" aria-pressed="${F.crop === x}">${cropI(x)}<span>${esc(cropN(x))}</span></button>`).join("")}</div>` : ""}<div class="chips flt">${ks.length > 1 ? ks.map(x => `<button data-a="mkf:${x}" aria-pressed="${F.kind === x}">${kindI(x)}${_(KIND[x][0], KIND[x][1])}</button>`).join("") : ""}${og ? `<button data-a="morg" aria-pressed="${!!F.org}">${ico("leaf")}${_("عضوي", "Organic")}</button>` : ""}${base.length > 8 ? `<select class="so" data-c="mso" aria-label="${_("الترتيب", "Sort")}">${SORTS.map(x => `<option value="${x[0]}"${F.so === x[0] ? " selected" : ""}>${_(x[1], x[2])}</option>`).join("")}</select>` : ""}</div>${a === "sale" ? campaign() : ""}${l.length ? gridH(l, "l" + a + F.crop + F.kind + F.org) : base.length ? `<div class="emp"><p>${_("مافيش منتجات بالاختيارات دي.", "Nothing matches these choices.")}</p>${on ? `<button class="gho" data-a="mclr">${_("امسح الاختيارات", "Clear the choices")}</button>` : ""}</div>` : `<p class="mutp">${_("مافيش منتجات هنا دلوقتي.", "Nothing here at the moment.")}</p>`}</section>`;
  },
  pdp: p => {
    const u = ui(p), s = sel(p), v = varOf(p, s), x0 = u.i == null ? imOf(p, s) : p.im[u.i], k = Math.max(0, p.im.findIndex(x => x0 && x.p === x0.p)), cr = cropsOf(p);
    const mr = (p.rel.length ? p.rel.map(P).filter(Boolean) : cr.length ? t.P.filter(x => x !== p && cropsOf(x).some(c => cr.includes(c)) && kindOf(x) !== kindOf(p)) : inCat(p.c).filter(x => x !== p)).filter(x => x.av).slice(0, 10);
    return `${crumbs(p)}<div class="pd"><div class="pv"><figure class="pf ${p.im.length ? "" : "nop"}">${p.im.length ? `<button data-a="zoom:${p.id}:${k}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(x0, pnt(p), "", "(min-width:820px) 45vw, 100vw")}</button>` : im(null)}${npk(p) ? `<span class="pft" dir="ltr">${npkS(npk(p))}</span>` : ""}</figure>${p.im.length > 1 ? `<div class="tn" data-k="tn">${p.im.map((x, j) => `<button data-a="mim:${j}" aria-pressed="${j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(x, "")}</button>`).join("")}</div>` : ""}</div><div class="pb">${kindT(p)}<h1>${pn(p)}</h1>${window.rate(p)}<p class="pz">${pr(p, s)}${p.un ? ` <small>/ ${UNIT(p)}</small>` : ""}</p>${cd(p.u)}${stockLine(p, v)}${tags(p)}${window.optsUI(p)}${p.av ? `${qty(p)}<div class="by ${SH.chat && SH.chat.on ? "wc" : ""}"><button class="cta w" data-a="mbuy:${p.id}">${ico("bag")} ${_("ضيف للسلة", "Add to bag")} · ${m((v ? v.pr : p.lo) * u.q)}</button></div><button class="gho w" data-a="mnow:${p.id}">${_("اطلب دلوقتي", "Buy now")}</button>` : ""}${waBuy(p)}${calcBox(p)}<div class="de">${descr(p)}</div>${specs(p)}${promise()}<div class="shr">${share(p)}${heart(p)}<button class="lk ask" data-a="ask:${p.id}">${ico("chat")} ${O("eng", false) === true ? _("اسأل المهندس الزراعي", "Ask our agronomist") : _("اسأل عن الجرعة", "Ask about the dose")}</button></div></div></div>${label(p)}${revBox(p)}${mr.length ? `<section class="sec"><div class="sh"><h2>${cr.length && !p.rel.length ? _("بيتستخدم مع نفس المحاصيل", "For the same crops") : _("شوف كمان", "See also")}</h2></div><div class="row" data-k="rel">${mr.map(card).join("")}</div></section>` : ""}`;
  },
  cartTitle: () => _("السلة", "Your bag") + ` (${cn()})`, cartSide: "end",
  cartS: () => {
    const L = C(); if (!L.length) return `<div class="in emp"><p class="oe">${sv(KIND.fert[4])}</p><p>${_("السلة فاضية.", "The bag is empty.")}</p><button class="gho" data-a="go:list:all">${_("شوف المنتجات", "See the products")}</button></div>`;
    return `<div class="in bagc">${freeBar()}${L.map(l => { const p = P(l.id); return `<article class="${l.err ? "bad" : ""}"><a ${lnk(p)}>${im(l.im, "")}</a><div><h3>${pn(p)}</h3>${opts(l) ? `<p>${opts(l)}</p>` : ""}${l.err ? `<p class="err">${errT(l.err)}</p>` : ""}${forLand(p) ? `<p class="cr">${ico("pin")} ${_("أرضك محتاجة", "Your land takes")} ${packs(forLand(p).n, p)}</p>` : ""}</div><div class="e"><button class="ic" data-a="rm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("x")}</button><b>${l.old > l.pr ? `<span class="old">${m(l.old * l.q)}</span> ` : ""}${m(l.pr * l.q)}</b>${step(l.i, l)}</div></article>`; }).join("")}${weight()}${upBox(2)}<div class="bt">${totals()}<button class="cta w" data-a="bagco">${_("كمّل الطلب", "Checkout")}</button>${waCart()}</div></div>`;
  },
  after: () => { rowsX(); },
  chg: { mso: v => { F.so = v; R(true); }, mcr: (v, id) => { ui(P(id)).r = +v || 0; U("mcR", calcRes(P(id))); } },
  inp: { mca: (v, id) => { ui(P(id)).a = v; U("mcR", calcRes(P(id))); } },
  sub: { mland: () => { const e = $("mlA"), b = document.querySelector('#st .lb .seg [aria-pressed="true"]'), u = b ? b.dataset.a.split(":")[1] : "fd"; if (!saveLand(e ? e.value : "", u)) { if (e) { e.focus(); toast(_("اكتب المساحة بالأرقام", "Type the area in numbers")); } return; } R(true); setTimeout(() => HL("#st .nd"), 60); } },
  act: {
    mlu: u => { const L = LAND(), e = $("mlA"); if (L) { saveLand(L.a, u); R(true); return; } document.querySelectorAll("#st .lb .seg button").forEach(b => b.setAttribute("aria-pressed", b.dataset.a === "mlu:" + u)); if (e) e.focus(); },
    mlx: () => { ls.set("mahsool-land", null); R(true); },
    mput: (id, n, el) => putN(P(id), n, el),
    mcu: (id, u) => { const p = P(id), x = ui(p); x.u = u; R(true); },
    mcw: (id, l) => { const p = P(id); ui(p).a = l; R(true); },
    mq: d => { const p = P(S.arg); if (!p) return; const u = ui(p), v = varOf(p, sel(p)), c = capQ(p, v, Math.max(p.mn || 1, u.q + +d)); if (c.cut) toast(cutT(c)); u.q = c.n; R(true); },
    mbuy: id => { const p = P(id), u = ui(p); if (buy(p, { q: u.q, from: document.querySelector("#st .pf img"), quiet: 1 })) { u.q = p.mn || 1; setTimeout(() => A.cart(), still() ? 0 : 520); } },
    mnow: id => { const p = P(id); buy(p, { now: 1, q: ui(p).q }); },
    mim: j => { ui(P(S.arg)).i = +j; R(true); },
    mcrop: k => { F.crop = k; F.kind = ""; F.org = 0; A.go("list", "all"); },
    mkind: k => { F.kind = k; F.crop = ""; F.org = 0; A.go("list", "all"); },
    mall: () => { F.kind = F.crop = ""; F.org = 0; A.go("list", "all"); },
    mcf: k => { F.crop = F.crop === k ? "" : k; R(true); }, mkf: k => { F.kind = F.kind === k ? "" : k; R(true); }, morg: () => { F.org = F.org ? 0 : 1; R(true); },
    mclr: () => { F.crop = F.kind = ""; F.org = 0; R(true); }, mmore: () => { F.n += 24; R(true); },
    os: (id, gi, vi) => { if (S.ui.pP === id) S.ui.p0.i = null; A.os(id, gi, vi); }
  }
});
})();
