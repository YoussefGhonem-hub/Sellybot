/* ونيس: a pet shop that knows each customer's pet. The customer makes «بطاقة أليفك» once (a cat or a dog, its name, age, weight and
   what it's allergic to, kept on their phone only) and the store picks what suits it and warns about what doesn't: a dog's flea drops
   that harm cats, a food with the chicken it can't eat. A food with the owner's feeding table says how long a bag lasts this pet
   («تكفي مشمش 38 يوم»), and the customer who comes back when it's nearly gone finds «اطلبه تاني». «شنطة البداية» fills a new pet's
   first bag (food, litter, a bowl, a toy, a bed…) from the owner's own products in one press. The store is shopped by animal, by what
   it is, by age, size, taste and «من غير حبوب». Everything comes from what the owner typed: a product without it simply doesn't show
   that part. */
(() => {
const t = T.wanees = {
  id: "wanees",
  f: "family=Baloo+Bhaijaan+2:wght@500;600;700;800&family=Readex+Pro:wght@300;400;500;600;700",
  fd: ["'Baloo Bhaijaan 2','Readex Pro',sans-serif", "'Baloo Bhaijaan 2','Readex Pro',sans-serif"],
  ft: ["'Readex Pro',Tahoma,sans-serif", "'Readex Pro',Arial,sans-serif"],
  tk: {
    light: { bg: "#fff6ea", fg: "#2a211b", mut: "#6b5d52", line: "#f0e0ca", line2: "#dec7a7", card: "#ffffff", ac: "#e0662b", tl: "#17695e", sun: "#f5b53a", cream: "#ffeedb", warn: "#b42318", warnb: "#fdeceb", okc: "#16704a", okb: "#e4f5ea", r: "16px", rl: "28px", rb: "999px" },
    dark: { bg: "#16120f", fg: "#f8efe5", mut: "#bdae9f", line: "#2d251e", line2: "#4a3c30", card: "#211a15", ac: "#ff9356", tl: "#62c7b5", sun: "#f6c35a", cream: "#2a2019", warn: "#ffa196", warnb: "#3b1714", okc: "#78d6a0", okb: "#14281d", r: "16px", rl: "28px", rb: "999px" }
  },
  sw: ["#e0662b", "#17695e", "#7a4ea3", "#c2185b"]
};
const LK = () => BOOT.look, SH = BOOT.shop, $ = i => document.getElementById(i);
const has2 = v => !!(v && (Array.isArray(v) ? (v[0] || v[1]) : v));
const O = (k, d) => { const v = (LK().opts || {})["wanees." + k]; return v == null || v === "" || (Array.isArray(v) && !has2(v)) ? d : v; };
const tx2 = v => Array.isArray(v) ? _(v) : v ? String(v) : "";
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
const nm = v => { const n = parseFloat(norm(v == null ? "" : String(v)).replace(/[٫,]/g, ".")); return isFinite(n) && n > 0 ? n : 0; };
const yes = v => v === true || v === "true";
const sv = (d, c) => `<svg class="i ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const re = () => { if (sheetOpen()) RS(); else R(true); };
/* Arabic counts: 1 «يوم»، 2 «يومين»، 3-10 «٣ أيام»، more «١٥ يوم» */
// days, and from 60 days on in months («4 شهور»)
const nD = n => { if (n >= 60) { const mo = Math.round(n / 30); return S.lang === "en" ? `${num(mo)} months` : mo === 2 ? "شهرين" : mo <= 10 ? `${num(mo)} شهور` : `${num(mo)} شهر`; } return S.lang === "en" ? `${num(n)} ${n === 1 ? "day" : "days"}` : n === 1 ? "يوم" : n === 2 ? "يومين" : n <= 10 ? `${num(n)} أيام` : `${num(n)} يوم`; };
const nP = n => S.lang === "en" ? `${num(n)} ${n === 1 ? "product" : "products"}` : n === 1 ? "منتج واحد" : n === 2 ? "منتجين" : n <= 10 ? `${num(n)} منتجات` : `${num(n)} منتج`;

/* ---- the animals: each with its drawing and its colour ---- */
const PAWD = '<ellipse cx="6.2" cy="10.6" rx="2" ry="2.6" transform="rotate(-20 6.2 10.6)"/><ellipse cx="9.8" cy="6.4" rx="2" ry="2.7" transform="rotate(-6 9.8 6.4)"/><ellipse cx="14.2" cy="6.4" rx="2" ry="2.7" transform="rotate(6 14.2 6.4)"/><ellipse cx="17.8" cy="10.6" rx="2" ry="2.6" transform="rotate(20 17.8 10.6)"/><path d="M12 11.4c2.9 0 5.4 3 5.4 5.6 0 1.8-1.3 2.8-2.9 2.8-1 0-1.7-.5-2.5-.5s-1.5.5-2.5.5c-1.6 0-2.9-1-2.9-2.8 0-2.6 2.5-5.6 5.4-5.6Z"/>';
const paw = c => `<svg class="pw ${c || ""}" viewBox="0 0 24 24" aria-hidden="true">${PAWD}</svg>`;
const PET = {
  cat: { n: ["قطة", "Cat"], pl: ["قطط", "Cats"], pa: "القطط", my: ["قطتك", "your cat"], y: ["كيتن", "Kitten"], w: 1, c: "#f08a4b", d: '<path d="M4.9 10.2 4.3 4l4.6 3.2a8.9 8.9 0 0 1 6.2 0L19.7 4l-.6 6.2c.8 1.2 1.3 2.6 1.3 4.1 0 4-3.8 6.6-8.4 6.6s-8.4-2.6-8.4-6.6c0-1.5.5-2.9 1.3-4.1Z"/><path d="M9.2 12.6v.6M14.8 12.6v.6M11 15.4h2l-1 1.1-1-1.1Z"/><path d="M2.2 14.6l3.9.3M2.6 17.6l3.6-1.1M21.8 14.6l-3.9.3M21.4 17.6l-3.6-1.1"/>' },
  dog: { n: ["كلب", "Dog"], pl: ["كلاب", "Dogs"], pa: "الكلاب", my: ["كلبك", "your dog"], y: ["جرو", "Puppy"], w: 1, c: "#c48a4f", d: '<path d="M12 4.6c3.5 0 5.9 2.6 5.9 6.4v3.3c0 3.4-2.6 6.1-5.9 6.1s-5.9-2.7-5.9-6.1V11c0-3.8 2.4-6.4 5.9-6.4Z"/><path d="M7 7C5 5.9 2.8 6.6 2.4 9.3c-.3 2.4.9 4.7 3.7 5.3M17 7c2-1.1 4.2-.4 4.6 2.3.3 2.4-.9 4.7-3.7 5.3"/><path d="M9.7 10.9v.6M14.3 10.9v.6M10.7 14.1h2.6L12 15.5l-1.3-1.4ZM12 15.5v1.1M10.3 17.4c1 .7 2.4.7 3.4 0"/>' },
  bird: { n: ["طير", "Bird"], pl: ["طيور", "Birds"], pa: "الطيور", my: ["طيرك", "your bird"], y: ["صغير", "Young"], w: 0, c: "#e3a60f", d: '<path d="M6.7 13.4C6.7 9.1 9.4 5.7 13.4 5.7c2.2 0 3.8 1.4 4.3 3.3l2.6 1-2.6 1.2c-.4 4.8-3.8 8-8.3 8H4.2c1.6-1.3 2.5-3.2 2.5-5.8Z"/><path d="M15 9.2v.5M9.2 13.1c1.8 1.6 4.1 1.8 6.2.6M9.6 19.2v2.3M12.8 19v2.5"/>' },
  fish: { n: ["سمكة", "Fish"], pl: ["أسماك", "Fish"], pa: "الأسماك", my: ["سمكتك", "your fish"], y: ["صغير", "Young"], w: 0, c: "#3b95d6", d: '<path d="M2.6 12c2.2-3.4 5.2-5.1 8.6-5.1 3.1 0 5.6 1.5 7.4 4.3L21.6 9v6l-3-2.2c-1.8 2.8-4.3 4.3-7.4 4.3-3.4 0-6.4-1.7-8.6-5.1Z"/><path d="M7 11v.5M10.3 8.6c-.9 2.2-.9 4.6 0 6.8"/>' },
  small: { n: ["أرنب أو هامستر", "Rabbit or hamster"], pl: ["أرانب وهامستر", "Rabbits & hamsters"], pa: "الأرانب والهامستر", my: ["أليفك", "your pet"], y: ["صغير", "Young"], w: 1, c: "#e0739b", d: '<path d="M9.3 9.2C7.8 6.4 7.5 3.4 8.6 2.7s2.9 1.8 3.4 5.4M14.7 9.2c1.5-2.8 1.8-5.8.7-6.5s-2.9 1.8-3.4 5.4"/><path d="M12 8.6c3.6 0 6.2 2.6 6.2 6.1 0 3.6-2.7 6.3-6.2 6.3s-6.2-2.7-6.2-6.3c0-3.5 2.6-6.1 6.2-6.1Z"/><path d="M9.8 13.4v.5M14.2 13.4v.5M11.2 16h1.6l-.8.9-.8-.9Z"/>' },
  rep: { n: ["سلحفاة", "Turtle"], pl: ["سلاحف وزواحف", "Turtles & reptiles"], pa: "السلاحف والزواحف", my: ["سلحفتك", "your turtle"], y: ["صغير", "Young"], w: 0, c: "#3f9f60", d: '<path d="M3.8 15.6c0-4.5 3.6-7.7 8-7.7s8 3.2 8 7.7Z"/><path d="M7.7 15.6 9 12h5.6l1.3 3.6M11.8 8v4M19.6 13.6c.8-1.2 2.4-1.2 2.9-.1.4 1.1-.4 2.2-1.8 2.3M6.5 15.6v2.6M17 15.6v2.6M3.8 15.6l-1.9.9"/>' }
};
const petI = (k, c) => sv(PET[k] ? PET[k].d : PET.cat.d, "pt " + (c || ""));
const petN = k => PET[k] ? _(PET[k].n) : "";
const petPl = k => PET[k] ? _(PET[k].pl) : "";
/* «القطط» and «للقطط» / «cats» */
const petPa = k => PET[k] ? _(PET[k].pa, PET[k].pl[1].toLowerCase()) : "";
const petLa = k => PET[k] ? _("ل" + PET[k].pa.replace(/^ال/, "ل"), "for " + PET[k].pl[1].toLowerCase()) : "";
const ARR = v => (Array.isArray(v) ? v : typeof v === "string" && v ? v.split(",") : []).map(x => String(x).trim()).filter(Boolean);
const petsOf = p => ARR(p.x.pets).filter(k => PET[k]);
const noOf = p => ARR(p.x.no).filter(k => PET[k]);
/* a product with no animal ticked is for every animal, unless it says it's not for one */
const forT = (p, k) => !noOf(p).includes(k) && (!petsOf(p).length || petsOf(p).includes(k));
const TI = new WeakMap(), typesIn = l => { let v = TI.get(l); if (!v) TI.set(l, v = Object.keys(PET).filter(k => l.some(p => petsOf(p).includes(k)))); return v; };

/* ---- what a product is (meta "kind") ---- */
const KIND = {
  food: ["أكل", "Food", '<path d="M3.5 11h17l-1.5 6.2a2.4 2.4 0 0 1-2.3 1.8H7.3A2.4 2.4 0 0 1 5 17.2Z"/><circle cx="8.6" cy="8.4" r="1.2"/><circle cx="12" cy="7" r="1.2"/><circle cx="15.4" cy="8.4" r="1.2"/><circle cx="10.4" cy="9.6" r=".2"/>'],
  treat: ["مكافآت وسناكس", "Treats", '<path d="M8.7 6.4 17.6 15.3a2.3 2.3 0 1 1 1.5 3.8 2.3 2.3 0 1 1-3.8 1.5L6.4 11.7a2.3 2.3 0 1 1-1.5-3.8 2.3 2.3 0 1 1 3.8-1.5Z"/>'],
  litter: ["رمل وفرشة", "Litter & bedding", '<path d="M3 11h18l-1.4 7.8A1.6 1.6 0 0 1 18 20.2H6a1.6 1.6 0 0 1-1.6-1.4Z"/><path d="M7.5 15h.01M10.5 16.8h.01M13.5 15h.01M16.5 16.8h.01M12 13.4h.01M15.6 3.6 12.3 9.8M10.6 3.2l4.2 1.9"/>'],
  bowl: ["أطباق ومساقي", "Bowls & feeders", '<path d="M3 13.5h18M4.8 13.5l1.3 4.4a2 2 0 0 0 1.9 1.4h8a2 2 0 0 0 1.9-1.4l1.3-4.4"/><path d="M12 3.8s2.7 3 2.7 4.8a2.7 2.7 0 0 1-5.4 0c0-1.8 2.7-4.8 2.7-4.8Z"/>'],
  toy: ["لعب", "Toys", '<circle cx="11" cy="11" r="7.5"/><path d="M5 7.6c3.9.6 7.6 3.3 9.7 8.4M4 11.8c3.3.1 6.6 2.1 8.3 6.4M8.4 3.9c2.4 1.6 4.7 4.5 5.6 8.2M13.6 3.7c1.5 1.8 2.5 4 2.8 6.5"/><path d="M16.4 16.6c1.6 1 2.5 2.6 2.2 4.4"/>'],
  groom: ["عناية ونظافة", "Grooming", '<path d="M8.7 8.5h5.6v10.6a2 2 0 0 1-2 2h-1.6a2 2 0 0 1-2-2Z"/><path d="M10 8.5V5.6h3v2.9M13 5.6h2.4"/><circle cx="18.2" cy="10.4" r="1.4"/><circle cx="19.6" cy="14.2" r=".9"/><circle cx="17" cy="16.4" r=".7"/>'],
  health: ["صحة وفيتامينات", "Health & vitamins", '<path d="M12 20s-7.6-4.4-7.6-10.1A4.3 4.3 0 0 1 12 7.4a4.3 4.3 0 0 1 7.6 2.5C19.6 15.6 12 20 12 20Z"/><path d="M12 10.6v5M9.5 13.1h5"/>'],
  gear: ["أطواق ومقاود ولبس", "Collars, leads & wear", '<path d="M3.8 9.4c0-2 3.7-3.6 8.2-3.6s8.2 1.6 8.2 3.6-3.7 3.6-8.2 3.6-8.2-1.6-8.2-3.6Z"/><path d="M12 13v1.6"/><circle cx="12" cy="17.1" r="2.4"/><path d="M19.4 7.7c1.3-1.2 1.9-2.8 1.8-4.6"/>'],
  home: ["بيوت وسراير وأقفاص", "Beds, houses & cages", '<path d="M3.8 11.2 12 4.4l8.2 6.8V20H3.8Z"/><path d="M9.3 20v-4.4a2.7 2.7 0 0 1 5.4 0V20"/>'],
  travel: ["شنط نقل وسفر", "Carriers & travel", '<rect x="3.5" y="8.5" width="17" height="11" rx="2.5"/><path d="M9 8.5V6.3a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2.2M13.5 11.5v5M16.5 11.5v5M13.5 14h3M7 12.5h2.5"/>'],
  aqua: ["أحواض ومستلزماتها", "Aquariums", '<path d="M3.5 5.5h17v14h-17Z"/><path d="M3.5 15.6c2.5-1 5.6-1 8.5 0s6 1 8.5 0"/><path d="M7.6 10.4c1-1 2.2-1.5 3.3-1.5s2 .5 2.8 1.3l1.2-.9v2.3l-1.2-.9c-.8.8-1.7 1.3-2.8 1.3s-2.3-.5-3.3-1.6Z"/><circle cx="17" cy="9" r=".8"/><circle cx="18" cy="11.6" r=".6"/>']
};
const kindOf = p => KIND[p.x.kind] ? p.x.kind : "";
const kindI = (k, c) => sv(KIND[k] ? KIND[k][2] : KIND.food[2], "kd " + (c || ""));
const kindN = k => KIND[k] ? _(KIND[k][0], KIND[k][1]) : "";
// the short word on a card's small line
const KS = { treat: ["سناكس", "Treats"], litter: ["رمل", "Litter"], bowl: ["أطباق", "Bowls"], groom: ["عناية", "Grooming"], health: ["صحة", "Health"], gear: ["أطواق ومقاود", "Collars & leads"], home: ["بيوت وسراير", "Beds & homes"], travel: ["شنط نقل", "Carriers"], aqua: ["أحواض", "Aquariums"] };
const kindS = k => KS[k] ? _(KS[k][0], KS[k][1]) : kindN(k);
const kindT = p => { const k = kindOf(p); return k ? `<span class="kt">${kindI(k)}${kindS(k)}</span>` : ""; };
const eats = p => kindOf(p) === "food" || kindOf(p) === "treat";

/* ---- age, size, taste ---- */
const STG = ["young", "adult", "senior"];
const stN = (k, pk) => k === "young" ? (PET[pk] ? _(PET[pk].y) : _("صغير", "Young")) : k === "adult" ? _("بالغ", "Adult") : _("كبير في السن", "Senior");
const stL = k => k === "young" ? _("صغير", "Young") : k === "adult" ? _("بالغ", "Adult") : _("كبير في السن", "Senior");
const stOf = p => ARR(p.x.stage).filter(k => STG.includes(k));
const SZN = { s: ["صغير", "Small"], m: ["متوسط", "Medium"], l: ["كبير", "Large"] };
const szOf = p => ARR(p.x.size).filter(k => SZN[k]);
const dogSz = w => !w ? "" : w < 10 ? "s" : w <= 25 ? "m" : "l";
const FLAV = { chicken: ["فراخ", "Chicken"], beef: ["لحمة", "Beef"], lamb: ["ضاني", "Lamb"], fish: ["سمك", "Fish"], salmon: ["سلمون", "Salmon"], tuna: ["تونة", "Tuna"], turkey: ["رومي", "Turkey"], duck: ["بط", "Duck"], dairy: ["ألبان", "Dairy"], veg: ["خضار", "Vegetables"] };
const flOf = p => ARR(p.x.flav).filter(k => FLAV[k]);
// allergic to fish = to salmon and tuna too
const FISH = ["fish", "salmon", "tuna"];
const gf = p => yes(p.x.gf);
const alN = k => k === "grain" ? _("الحبوب", "Grains") : FLAV[k] ? _(FLAV[k]) : "";

/* ---- «بطاقة أليفك»: the customer's pets, kept on this phone {id, k, n, st, w, al[]}; up to 4, one of them chosen ---- */
const PROF = () => O("profile", true) !== false;
const PETS = () => (ls.get("wanees-pets", []) || []).filter(x => x && PET[x.k]).slice(0, 4);
const pet = () => { if (!PROF()) return null; const L = PETS(), id = ls.get("wanees-pet", ""); return L.find(x => x.id === id) || L[0] || null; };
const nameOf = x => x && String(x.n || "").trim() ? String(x.n).trim().slice(0, 24) : x ? _(PET[x.k].my) : _("أليفك", "your pet");
const qn = x => x && String(x.n || "").trim() && S.lang !== "en" ? `«${esc(nameOf(x))}»` : esc(nameOf(x));
const petLine = x => [petN(x.k), x.st ? stN(x.st, x.k) : "", PET[x.k].w && nm(x.w) ? _(`${num(nm(x.w))} كيلو`, `${num(nm(x.w))} kg`) : ""].filter(Boolean).join(" · ");
/* does a product suit this pet? {ok, bad (harms it), al (what it has that the pet can't eat), why[], exact (its animal is ticked)} */
const suits = (p, x) => {
  if (!x) return { ok: true, why: [] }; const why = [];
  if (noOf(p).includes(x.k)) return { ok: false, bad: true, why: [_("خطر على ", "Harmful to ") + petPa(x.k)] };
  if (petsOf(p).length && !petsOf(p).includes(x.k)) why.push(_("مش ", "Not ") + petLa(x.k));
  const st = stOf(p); if (x.st && st.length && !st.includes(x.st)) why.push(_("لسن تاني", "For another age") + ` (${st.map(k => stN(k, x.k)).join(_("، ", ", "))})`);
  const sz = szOf(p), dz = x.k === "dog" && dogSz(nm(x.w)); if (dz && sz.length && !sz.includes(dz)) why.push(_("لكلاب حجمها تاني", "For dogs of another size"));
  const a0 = ARR(x.al).flatMap(k => !FLAV[k] ? [] : flOf(p).includes(k) ? [k] : k === "fish" ? flOf(p).filter(f => FISH.includes(f)).slice(0, 1) : []), al = a0.length ? _("فيه ", "Has ") + a0.map(alN).join(_(" و", " and ")) : ARR(x.al).includes("grain") && eats(p) && !gf(p) ? _("مش مكتوب إنه من غير حبوب", "Not marked grain free") : "";
  if (al) why.push(al);
  return { ok: !why.length, why, al, exact: petsOf(p).includes(x.k) };
};
const fitChip = p => { const x = pet(); if (!x) return ""; const s = suits(p, x); return s.bad ? `<p class="fit bad">${ico("shield")}<span>${esc(s.why[0])}</span></p>` : s.al && forT(p, x.k) ? `<p class="fit no">${ico("shield")}<span>${esc(s.al)}</span></p>` : s.ok && s.exact ? `<p class="fit ok">${paw()}<span>${_("يناسب ", "Suits ")}${qn(x)}</span></p>` : ""; };
const forPetL = x => t.P.filter(p => p.av && forT(p, x.k)).map(p => ({ p, s: suits(p, x) })).filter(o => o.s.ok).sort((a, b) => (b.s.exact - a.s.exact) || (eats(b.p) - eats(a.p)) || (b.p.ft - a.p.ft) || (b.p.sd - a.p.sd)).map(o => o.p);

/* ---- the feeding table: grams a day by the pet's weight, and how long a bag lasts ---- */
const feed = p => (Array.isArray(p.x.feed) ? p.x.feed : []).map(r => r && typeof r === "object" ? { w: nm(r.w), g: nm(r.g) } : null).filter(r => r && r.w && r.g).sort((a, b) => a.w - b.w);
const gDay = (p, w) => {
  const L = feed(p); w = nm(w); if (!L.length || !w) return 0;
  if (L.length === 1 || w <= L[0].w) return L[0].g * Math.pow(w / L[0].w, .75);
  for (let i = 1; i < L.length; i++) if (w <= L[i].w) { const a = L[i - 1], b = L[i]; return a.g + (b.g - a.g) * (w - a.w) / (b.w - a.w); }
  const z = L[L.length - 1]; return z.g * Math.pow(w / z.w, .75);
};
const UW = [[1000, /(كيلو|كجم|كغ|(?<![a-z])(?:kgs?|kilos?)(?![a-z]))/i], [1, /(جرام|غرام|جم(?![\u0600-\u06ff])|(?<![a-z])(?:g|gr|gm|grams?)(?![a-z]))/i]];
/* grams in one bag: the chosen size when its name says it («شكارة 2 كيلو»، «400 جرام»), else the owner's «كام كيلو» */
const packG = (p, v) => {
  const s = v && v.vals && p.o.length ? norm(v.vals.map((x, i) => valN(p, i, x)).join(" ")) : "";
  if (s) for (const [k, re0] of UW) { const m0 = re0.exec(s), n0 = m0 && /(\d+(?:[.,٫]\d+)?)\s*$/.exec(s.slice(0, m0.index).trim()); if (n0) return nm(n0[1]) * k; }
  return nm(p.x.pack) * 1000;
};
/* the pet a product would be for: the chosen one when it suits, else the first of the right animal */
const petFor = p => { const x = pet(); if (x && forT(p, x.k)) return x; return PETS().find(y => forT(p, y.k) && (!petsOf(p).length || petsOf(p).includes(y.k))) || null; };
/* how long one bag lasts: {d days, g a day (with a table), x the pet} or null */
const lasts = (p, v, x) => {
  x = x === undefined ? petFor(p) : x;
  if (feed(p).length) { const w = x && nm(x.w), g = w ? gDay(p, w) : 0, pk = packG(p, v); return g && pk ? { d: Math.floor(pk / g), g, x, pk } : null; }
  const d = nm(p.x.days); return d ? { d: Math.round(d), x, per: 1 } : null;
};
const defV = p => p.vs.length === 1 ? p.vs[0] : varOf(p, sel(p));
const lastChip = p => { const x = pet(); if (!x || !forT(p, x.k)) return ""; const L = lasts(p, defV(p), x); return L && L.d >= 1 ? `<p class="lst">${ico("clock")}<span>${_(`تكفي ${esc(nameOf(x))} حوالي ${nD(L.d)}`, `Lasts ${esc(nameOf(x))} about ${nD(L.d)}`)}</span></p>` : ""; };
const dayT = ts => new Date(ts).toLocaleDateString(S.lang === "en" ? "en-GB" : "ar-EG-u-nu-latn", { day: "numeric", month: "long" });

/* ---- «اطلبه تاني»: what an order had that runs out, and when ---- */
const RF = () => (ls.get("wanees-refill", []) || []).filter(r => r && P(r.p));
const due = () => { const now = Date.now(); return RF().map((r, i) => ({ r, i })).filter(({ r }) => !r.x && now >= r.at + (r.d - 5) * 864e5 && now <= r.at + (r.d + 45) * 864e5 && P(r.p).av); };
const leftT = r => { const d = Math.round((r.at + r.d * 864e5 - Date.now()) / 864e5); return d > 1 ? _(`فاضل حوالي ${nD(d)}`, `About ${nD(d)} left`) : d >= 0 ? _("بيخلص النهارده أو بكرة", "Runs out today or tomorrow") : _(`المفروض خلص من ${nD(-d)}`, `Should have run out ${nD(-d)} ago`); };
const refill = () => {
  if (O("refill", true) === false) return ""; const L = due().slice(0, 3); if (!L.length) return "";
  const x = PETS().find(y => y.id === L[0].r.pet) || null;
  return `<section class="rfb" aria-labelledby="rfh"><div class="rfh"><span class="rfi" aria-hidden="true">${kindI("food")}</span><div><h2 id="rfh">${x ? _("أكل ", "Running low for ") + qn(x) + _(" قرّب يخلص", "") : _("حاجات قرّبت تخلص", "Running low")}</h2><p>${_("من آخر طلب ليك، على قد ما بياكل.", "From your last order, by how much it eats.")}</p></div></div><ul>${L.map(({ r, i }) => { const p = P(r.p); return `<li><a class="ri" ${lnk(p)} tabindex="-1" aria-hidden="true">${pim(p, "64px")}</a><div class="rt"><b><a ${lnk(p)}>${pn(p)}</a></b><small>${leftT(r)}${r.q > 1 ? ` · × ${num(r.q)}` : ""}</small></div><div class="rbt"><button class="cta sm" data-a="wre:${i}">${_("اطلبه تاني", "Order again")}</button><button class="lk sm" data-a="wrx:${i}">${_("مش محتاجه", "Not needed")}</button></div></li>`; }).join("")}</ul></section>`;
};
/* the checkout's lines, kept so that the order just placed can be remembered (the engine empties the bag before «placed») */
let SNAP = [];
const snap = () => { SNAP = C().map(l => ({ id: l.id, v: l.v, q: l.q })); };
const remember = () => {
  if (O("refill", true) === false || !SNAP.length) return; const old = RF(), now = Date.now(), add = [];
  SNAP.forEach(l => { const p = P(l.id); if (!p) return; const x = petFor(p), L = lasts(p, V(l.v), x); if (!L || L.d < 3) return; const n = L.per && x ? Math.max(1, PETS().filter(y => y.k === x.k).length) : 1; add.push({ p: p.id, v: l.v, q: l.q, at: now, d: Math.max(3, Math.floor(L.d * l.q / n)), pet: x ? x.id : "" }); });
  if (!add.length) return; ls.set("wanees-refill", [...add, ...old.filter(r => !add.some(a => a.p === r.p))].slice(0, 12)); SNAP = [];
};

/* ---- filters (kept while the customer moves around) ---- */
const F = { pet: "", kind: "", st: "", gf: 0, fit: 0, flav: "", so: "", n: 24, at: "" };
const fitF = p => (!F.pet || forT(p, F.pet)) && (!F.kind || kindOf(p) === F.kind) && (!F.st || !stOf(p).length || stOf(p).includes(F.st)) && (!F.gf || gf(p)) && (!F.flav || flOf(p).includes(F.flav)) && (!F.fit || !pet() || (suits(p, pet()).ok && forT(p, pet().k)));
const clrF = () => { F.pet = F.kind = F.st = F.flav = ""; F.gf = F.fit = 0; };

/* ---- the cards ---- */
const tint = p => { const k = petsOf(p)[0]; return k ? `style="--pc:${PET[k].c}"` : ""; };
const heart = p => `<button class="ic fv" data-a="fav:${p.id}" aria-pressed="${!!S.fav[p.id]}" aria-label="${_("المفضلة", "Favourite")}: ${esc(pnt(p))}">${ico("heart")}</button>`;
const petsMini = (p, n) => { const l = petsOf(p); return l.length ? `<span class="pm" aria-label="${_("بيناسب", "For")}: ${esc(l.map(petPl).join(_("، ", ", ")))}">${l.slice(0, n).map(k => `<i style="--pc:${PET[k].c}" title="${esc(petPl(k))}">${petI(k)}</i>`).join("")}</span>` : ""; };
const addB = p => p.av ? `<button class="ad" data-a="wadd:${p.id}" aria-label="${_("ضيف", "Add")} ${esc(pnt(p))}">${ico("plus")}</button>` : "";
const pim = (p, sz) => p.im[0] ? im(p.im[0], "", "", sz) : `<span class="noim" aria-hidden="true">${kindOf(p) ? kindI(kindOf(p)) : paw()}</span>`;
const card = (p, o) => { o = o || {}; const ln = tx2(p.x.line); return `<article class="wc${p.av ? "" : " out"}" data-p="${p.id}" ${tint(p)}><a class="ph" ${lnk(p)} tabindex="-1" aria-hidden="true">${pim(p, "(min-width:1100px) 280px, (min-width:640px) 30vw, 46vw")}${o.no ? `<b class="rk">${o.no}</b>` : ""}</a>${badge(p)}${heart(p)}<div class="in"><div class="kr">${kindT(p)}${petsMini(p, 3)}</div><h3><a ${lnk(p)}>${pn(p)}</a></h3>${ln ? `<p class="ln">${esc(ln)}</p>` : ""}${fitChip(p) || lastChip(p)}${window.rate(p)}<div class="r"><p class="pz">${pr(p)}</p>${addB(p)}</div>${cd(p.u)}</div></article>`; };
const more = n => n > F.n ? `<div class="mrw"><button class="gho mr" data-a="wmore">${_(`وريني كمان (${num(n - F.n)})`, `Show more (${num(n - F.n)})`)}</button></div>` : "";
const gridH = (l, at) => { if (F.at !== at) { F.at = at; F.n = 24; } return `<div class="gr">${l.slice(0, F.n).map(x => card(x)).join("")}</div>${more(l.length)}`; };
const row = (ti, l, k, sub, ranked) => l.length ? `<section class="sec"><div class="sh"><h2>${paw("hp")}${ti}</h2>${sub || ""}</div><div class="row" data-k="${k}">${l.slice(0, 14).map((x, i) => card(x, ranked ? { no: i + 1 } : null)).join("")}</div></section>` : "";

/* ---- the hero: the words, the owner's picture (or the drawing), and «بطاقة أليفك» ---- */
const ART = () => `<svg class="wart" viewBox="0 0 400 340" aria-hidden="true"><circle class="a0" cx="205" cy="180" r="148"/><path class="trl" d="M30 318c52-6 92-30 118-62"/><g class="t1">${[[44, 300, 30], [74, 286, 40], [98, 266, 48], [122, 246, 56]].map(([x, y, r]) => `<g transform="translate(${x} ${y}) rotate(${r}) scale(.62) translate(-12 -12)">${PAWD}</g>`).join("")}</g><g class="big c1" transform="translate(70 66) scale(8.2)">${PET.cat.d}</g><g class="big c2" transform="translate(196 120) scale(7.2)">${PET.dog.d}</g>${[["bird", 296, 22], ["fish", 316, 236], ["small", 24, 150]].map(([k, x, y]) => `<g class="bub" transform="translate(${x} ${y})" style="--pc:${PET[k].c}"><circle cx="34" cy="34" r="33"/><g transform="translate(13 13) scale(1.75)">${PET[k].d}</g></g>`).join("")}</svg>`;
const heroIm = () => { const L = LK().hero || {}; if (L.img) return L; return (typeof window.slides === "function" ? window.slides() : []).find(x => x.img) || null; };
const types = () => { const l = typesIn(t.P); return l.length ? l : Object.keys(PET).slice(0, 2); };
const passport = () => {
  if (!PROF()) return ""; const x = pet(), L = PETS();
  if (!x) return `<div class="pp new" aria-labelledby="pph"><div class="pph"><span class="stamp" aria-hidden="true">${paw()}</span><div><h2 id="pph">${_("بطاقة أليفك", "Your pet's card")}</h2><p>${_("مين أليفك؟ اختاره ونرشّحلك اللي يناسبه.", "Who's your pet? Pick it and we'll pick what suits it.")}</p></div></div><div class="ppk">${types().map(k => `<button data-a="wpnew:${k}" style="--pc:${PET[k].c}">${petI(k)}<span>${esc(petN(k))}</span></button>`).join("")}</div></div>`;
  return `<div class="pp" style="--pc:${PET[x.k].c}" aria-labelledby="pph"><div class="ppt"><span class="ppa" aria-hidden="true">${petI(x.k)}</span><div class="ppn"><small>${_("بطاقة أليفك", "Your pet's card")}</small><h2 id="pph">${esc(nameOf(x))}</h2><p>${esc(petLine(x))}</p></div><button class="ic ppe" data-a="wpedit:${x.id}" aria-label="${_("عدّل بطاقة", "Edit the card of")} ${esc(nameOf(x))}">${ico("pen")}</button></div>${ARR(x.al).length ? `<p class="ppl">${ico("shield")} ${_("عنده حساسية من: ", "Allergic to: ")}<b>${esc(ARR(x.al).map(alN).filter(Boolean).join(_("، ", ", ")))}</b></p>` : ""}<div class="pps">${L.length > 1 ? L.map(y => `<button data-a="wpick:${y.id}" aria-pressed="${y.id === x.id}" style="--pc:${PET[y.k].c}">${petI(y.k)}<span>${esc(nameOf(y))}</span></button>`).join("") : ""}${L.length < 4 ? `<button class="add" data-a="wpnew:">${ico("plus")}<span>${_("أليف تاني", "Another pet")}</span></button>` : ""}</div><span class="stamp" aria-hidden="true">${paw()}</span></div>`;
};
const hero = () => {
  const h = LK().hero || {}, pic = heroIm(), ti = has2(h.title) ? E(h.title) : pic && has2(pic.title) ? E(pic.title) : E(SH.name), tl = typesIn(t.P), kt = tl.length ? tl.slice(0, 4).map(petPl).join(_("، ", ", ")) : "";
  const tx = has2(h.text) ? E(h.text) : pic && has2(pic.text) ? E(pic.text) : esc(kt ? _(`كل اللي ${kt} محتاجينه: أكل ولعب وعناية، واللي يناسب أليفك بالظبط.`, `Everything ${kt.toLowerCase()} need: food, toys and care, and exactly what suits your pet.`) : _("كل اللي أليفك محتاجه: أكل ولعب وعناية.", "Everything your pet needs: food, toys and care."));
  const bt = h.link ? link(h.link) : `href="${url("list", "all")}" data-a="go:list:all"`;
  return `<section class="hero${pic ? " pic" : ""}"><div class="hx"><h1>${ti}</h1><p>${tx}</p><div class="hb"><a class="cta" ${bt}>${E(has2(h.btn) ? h.btn : ["تسوّق دلوقتي", "Shop now"])}</a>${starterOn() ? `<button class="gho" data-a="wkit">${kindI("home")} ${_("شنطة البداية", "Starter kit")}</button>` : ""}</div>${promo()}</div><div class="hv"><div class="hvi">${pic ? `<img src="${SH.img}${esc(pic.img)}" alt="" style="object-position:${+pic.x || 50}% ${+pic.y || 50}%" fetchpriority="high" decoding="async">` : ART()}</div>${passport()}</div></section>`;
};
const promo = () => { const s = SH.ship || {}, L = []; if (s.over > 0) L.push(`${ico("truck")} ${_("الشحن مجاني من ", "Free delivery over ")}${mt(s.over)}`); else if (s.over === 0) L.push(`${ico("truck")} ${_("الشحن مجاني", "Free delivery")}`); if ((!SH.pay || SH.pay.cod) && !(LK().trust || []).length) L.push(`${ico("cash")} ${_("الدفع عند الاستلام", "Cash on delivery")}`); return L.length ? `<ul class="hpr">${L.map(x => `<li>${x}</li>`).join("")}</ul>` : ""; };

/* ---- home rows ---- */
const forPet = () => { const x = pet(); if (!x) return ""; const l = forPetL(x); return l.length ? `<section class="sec fp" style="--pc:${PET[x.k].c}"><div class="sh"><div><h2>${petI(x.k, "hp")}${_("مختار لـ", "Picked for ")}${qn(x)}</h2><p class="mutp">${esc(petLine(x))}${ARR(x.al).length ? _(" · من غير ", " · without ") + esc(ARR(x.al).map(alN).join(_(" و", " and "))) : ""}</p></div>${l.length > 6 ? `<a class="lk" href="${url("list", "all")}" data-a="wfit">${_("كل اللي يناسبه", "All that suits it")} (${num(l.length)})</a>` : ""}</div><div class="row" data-k="rfp">${l.slice(0, 12).map(x => card(x)).join("")}</div></section>` : ""; };
const petTiles = () => { const l = typesIn(t.P); if (l.length < 2) return ""; return `<section class="sec pts"><div class="sh"><h2>${paw("hp")}${_("تسوّق لأليفك", "Shop for your pet")}</h2></div><div class="ptg" data-k="ptg">${l.map(k => { const n = t.P.filter(p => petsOf(p).includes(k)).length; return `<a href="${url("list", "all")}" data-a="wpet:${k}" style="--pc:${PET[k].c}"><span class="pti">${petI(k)}</span><b>${esc(petPl(k))}</b><small>${nP(n)}</small></a>`; }).join("")}</div></section>`; };
const kindTiles = () => { const l = Object.keys(KIND).filter(k => t.P.some(p => kindOf(p) === k)); if (l.length < 3) return ""; return `<section class="sec kds"><div class="sh"><h2>${paw("hp")}${_("بتدوّر على إيه؟", "What are you after?")}</h2></div><div class="kdg" data-k="kdg">${l.map(k => `<a href="${url("list", "all")}" data-a="wkind:${k}"><span class="kdi">${kindI(k)}</span><b>${kindN(k)}</b></a>`).join("")}</div></section>`; };
const bestRow = () => O("best", true) === false ? "" : row(_("الأكتر طلبًا", "Best sellers"), window.best(14).filter(p => p.av && (p.sd > 0 || p.ft)), "rbs", "", true);
const hasNew = () => (LK().sections || []).some(s => s.on !== false && s.t === "new");
const allSec = btn => { const l = t.P; if (btn) return `<div class="mrw"><a class="gho mr" href="${url("list", "all")}" data-a="wall">${_(`كل المنتجات (${num(l.length)})`, `All products (${num(l.length)})`)}</a></div>`; return l.length ? `<section class="sec"><div class="sh"><h2>${paw("hp")}${_("كل المنتجات", "All products")}</h2>${l.length > 12 ? `<a class="lk" href="${url("list", "all")}" data-a="wall">${_("شوف الكل", "See all")} (${num(l.length)})</a>` : ""}</div><div class="gr">${l.slice(0, 12).map(x => card(x)).join("")}</div>${l.length > 12 ? `<div class="mrw"><a class="gho mr" href="${url("list", "all")}" data-a="wall">${_(`كل المنتجات (${num(l.length)})`, `All products (${num(l.length)})`)}</a></div>` : ""}</section>` : `<section class="sec"><p class="mutp">${_("المنتجات لسه بتتجهّز.", "The products are on their way.")}</p></section>`; };
const seenRow = () => { const l = window.seenP().filter(p => p.av).slice(0, 10); return l.length > 1 ? row(_("شفتهم قبل كده", "You looked at"), l, "rsn") : ""; };
const askBand = () => { const w = askWays(null); if (!w) return ""; const vet = O("vet", false) === true; return `<section class="ask0"><div class="akt"><span class="aki" aria-hidden="true">${kindI("health")}</span><div><h2>${vet ? _("اسأل الدكتور البيطري", "Ask our vet") : _("محتار تختار إيه؟", "Not sure what to pick?")}</h2><p>${vet ? _("قوله نوع أليفك وسنه ووزنه، ويقولك يناسبه إيه.", "Tell them your pet's kind, age and weight: they'll say what suits it.") : _("قولنا نوع أليفك وسنه ونرشّحلك اللي يناسبه.", "Tell us your pet's kind and age and we'll suggest what suits it.")}</p></div></div><div class="akw">${w}</div></section>`; };

/* ---- «شنطة البداية»: a new pet's first bag, slot by slot, from the owner's products ---- */
const SLOTS = { cat: ["food", "litter", "litter", "bowl", "toy", "home", "travel", "groom", "treat"], dog: ["food", "bowl", "gear", "toy", "home", "treat", "groom", "travel"], bird: ["home", "food", "bowl", "toy", "health"], fish: ["aqua", "food", "health"], small: ["home", "food", "litter", "bowl", "toy"], rep: ["home", "food", "aqua", "health"] };
const starterOn = () => O("starter", true) !== false && kitTypes().length > 0;
const stFit = (p, st) => !stOf(p).length || stOf(p).includes(st);
const cands = (k, slot, st) => t.P.filter(p => p.av && kindOf(p) === slot && forT(p, k) && p.vs.some(v => v.can)).sort((a, b) => (stFit(b, st) - stFit(a, st)) || (petsOf(b).includes(k) - petsOf(a).includes(k)) || (b.ft - a.ft) || (b.sd - a.sd) || (a.lo - b.lo));
// a kind listed twice (cats: the litter and its box) is two lines; the 2nd takes the 2nd product by default, and only shows when there is one
const kitSlots = (k, st) => { const c = {}; return (SLOTS[k] || []).map(s => { const n = c[s] = (c[s] || 0) + 1; return { s, n, key: n > 1 ? s + n : s, l: cands(k, s, st).slice(0, 8) }; }).filter(x => x.l.length >= x.n); };
const KT = new WeakMap(), kitTypes = () => { let v = KT.get(t.P); if (!v) KT.set(t.P, v = Object.keys(PET).filter(k => kitSlots(k, "young").length >= 2)); return v; };
const kitV = p => { const c = S.ui.kv[p.id], ok = p.vs.filter(v => v.can); return (c != null && ok.find(v => String(v.id) === String(c))) || ok[0]; };
const vName = (p, v) => v.vals.map((x, gi) => valN(p, gi, x)).join(" · ");
const kitSel = () => { const K = S.ui.kit, sl = kitSlots(K.k, K.st); return sl.map(x => { const c = K.pick[x.key], id = c != null && x.l.find(p => String(p.id) === String(c)) ? c : x.l[x.n - 1].id; return { s: x.s, key: x.key, l: x.l, p: P(id), on: K.off[x.key] !== true }; }); };
const kitSum = L => L.filter(x => x.on).reduce((a, x) => a + (kitV(x.p) ? kitV(x.p).pr * (x.p.mn || 1) : 0), 0);
const kitSheet = () => {
  const K = S.ui.kit, tl = kitTypes(); if (!tl.includes(K.k)) K.k = tl[0]; const L = kitSel(), n = L.filter(x => x.on).length, s = kitSum(L);
  return `<div class="in kit"><p class="mutp">${_("كل اللي أليف جديد محتاجه أول ما ييجي البيت، من منتجاتنا. شيل اللي عندك وغيّر اللي تحبه.", "Everything a new pet needs on its first day home, from our shelves. Untick what you have and change what you like.")}</p>${tl.length > 1 ? `<div class="kpt" role="group" aria-label="${_("الأليف", "The pet")}">${tl.map(k => `<button data-a="wkk:${k}" aria-pressed="${K.k === k}" style="--pc:${PET[k].c}">${petI(k)}<span>${esc(petN(k))}</span></button>`).join("")}</div>` : ""}<div class="kst" role="group" aria-label="${_("السن", "Age")}">${STG.map(st => `<button data-a="wks:${st}" aria-pressed="${K.st === st}">${stN(st, K.k)}</button>`).join("")}</div><ul class="kl">${L.map(x => { const v = kitV(x.p); return `<li class="${x.on ? "on" : ""}"><label class="kck"><input type="checkbox" data-c="wkon:${x.key}"${x.on ? " checked" : ""}><span class="sr">${kindN(x.s)}</span></label><span class="kli">${x.p.im[0] ? im(x.p.im[0], "", "", "56px") : kindI(x.s)}</span><div class="klt"><small>${kindI(x.s)} ${kindN(x.s)}</small>${x.l.length > 1 || x.p.vs.filter(y => y.can).length > 1 ? `<select data-c="wkp:${x.key}" aria-label="${kindN(x.s)}">${x.l.map(p => p.vs.filter(y => y.can).map(y => `<option value="${p.id}|${y.id}"${p === x.p && v && y.id === v.id ? " selected" : ""}>${esc(pnt(p))}${p.vs.length > 1 ? " · " + esc(vName(p, y)) : ""} · ${esc(mt(y.pr))}</option>`).join("")).join("")}</select>` : `<b>${pn(x.p)}</b>`}</div><b class="klp">${v ? m(v.pr * (x.p.mn || 1)) : ""}</b></li>`; }).join("")}</ul><div class="ktt"><div class="tot"><span>${_("الشنطة", "The kit")} <small>(${_(`${num(n)} حاجة`, `${num(n)} items`)})</small></span><b>${m(s)}</b></div><button class="cta w" data-a="wkadd"${n ? "" : " disabled"}>${n ? `${_("ضيف الشنطة للسلة", "Add the kit to the bag")} · ${m(s)}` : _("اختار حاجة واحدة على الأقل", "Choose at least one thing")}</button></div></div>`;
};
const kitOpen = k => { const x = pet(), tl = kitTypes(); if (!tl.length) return; S.ui.kit = { k: k && tl.includes(k) ? k : x && tl.includes(x.k) ? x.k : tl[0], st: x && x.st ? x.st : "young", pick: {}, off: {} }; sheet(kitSheet, "bottom", ["شنطة البداية", "Starter kit"], "wov wkit"); };
const kitBan = () => starterOn() ? `<section class="kb"><div class="kbx"><span class="kbi" aria-hidden="true">${kitTypes().slice(0, 2).map(k => `<i style="--pc:${PET[k].c}">${petI(k)}</i>`).join("")}</span><div><h2>${_("جايبلك أليف جديد؟", "A new pet at home?")}</h2><p>${_("جهّزناله «شنطة البداية»: أكل ورمل وطبق ولعبة وسرير… كله في ضغطة، وتشيل اللي عندك.", "We packed its «starter kit»: food, litter, a bowl, a toy, a bed… all in one press, and you leave out what you have.")}</p></div></div><button class="cta" data-a="wkit">${_("جهّز الشنطة", "Pack the kit")}</button></section>` : "";

/* ---- the pet's card: made or changed in a sheet ---- */
const pform = () => {
  const f = S.ui.pf, k = f.k, al = new Set(ARR(f.al)), fl = Object.keys(FLAV).filter(x => t.P.some(p => flOf(p).includes(x))), grains = t.P.some(p => eats(p) && gf(p));
  return `<form class="in pfm" data-s="wpsave" autocomplete="off"><fieldset><legend>${_("أليفك إيه؟", "What is your pet?")}</legend><div class="pfk">${Object.keys(PET).map(x => `<button type="button" data-a="wpk:${x}" aria-pressed="${k === x}" style="--pc:${PET[x].c}">${petI(x)}<span>${esc(petN(x))}</span></button>`).join("")}</div></fieldset><label class="fl">${_("اسمه (اختياري)", "Its name (optional)")}<input id="wpN" data-i="wpn" maxlength="24" value="${esc(f.n || "")}" placeholder="${_("زي مشمش أو لوسي", "e.g. Mishmish or Lucy")}"></label><fieldset><legend>${_("سنه", "Its age")}</legend><div class="seg">${STG.map(x => `<button type="button" data-a="wps:${x}" aria-pressed="${f.st === x}">${x === "young" ? stN(x, k) + _(" (أقل من سنة)", " (under 1)") : x === "senior" ? _("كبير (أكتر من 7 سنين)", "Senior (7+ years)") : stN(x, k)}</button>`).join("")}</div></fieldset>${PET[k].w ? `<label class="fl">${_("وزنه بالكيلو (اختياري)", "Its weight in kg (optional)")}<input id="wpW" data-i="wpw" inputmode="decimal" maxlength="5" value="${esc(f.w ? num(nm(f.w)) : "")}" placeholder="${k === "dog" ? "12" : k === "cat" ? "4" : "1.5"}"><small class="mutp">${_("بيه بنحسبلك الأكل يكفيه كام يوم.", "We use it to work out how long food lasts it.")}</small></label>` : ""}${fl.length || grains ? `<fieldset><legend>${_("عنده حساسية من حاجة؟", "Is it allergic to anything?")}</legend><div class="chips pfa">${[...fl, ...(grains ? ["grain"] : [])].map(x => `<button type="button" data-a="wpa:${x}" aria-pressed="${al.has(x)}">${esc(alN(x))}</button>`).join("")}</div><small class="mutp">${_("الأكل اللي فيه حاجة منهم مش هيترشّحله، وهيتكتب عليه.", "Food with any of them isn't suggested, and it's marked.")}</small></fieldset>` : ""}<p class="mutp sm">${ico("shield")} ${_("البطاقة محفوظة على موبايلك بس.", "The card stays on your phone only.")}</p><div class="pfb"><button class="cta w">${_("احفظ البطاقة", "Save the card")}</button>${f.id ? `<button type="button" class="lk dng" data-a="wpdel:${f.id}">${ico("trash")} ${_("امسح البطاقة", "Delete the card")}</button>` : ""}</div></form>`;
};
const pOpen = (k, id) => { const L = PETS(), x = id ? L.find(y => y.id === id) : null; S.ui.pf = x ? { ...x, al: ARR(x.al) } : { id: "", k: PET[k] ? k : types()[0], n: "", st: "adult", w: "", al: [] }; sheet(pform, "bottom", ["بطاقة أليفك", "Your pet's card"], "wov wpf"); };
const pSave = () => {
  const f = S.ui.pf; if (!f || !PET[f.k]) return; const L = PETS(), id = f.id || Math.random().toString(36).slice(2, 9), w = nm(f.w);
  const x = { id, k: f.k, n: String(f.n || "").trim().slice(0, 24), st: STG.includes(f.st) ? f.st : "", w: PET[f.k].w && w ? Math.min(w, 120) : 0, al: ARR(f.al).filter(a => FLAV[a] || a === "grain").slice(0, 10) };
  const i = L.findIndex(y => y.id === id); if (i >= 0) L[i] = x; else L.push(x); ls.set("wanees-pets", L.slice(0, 4)); ls.set("wanees-pet", id); closeS(true); R(true);
  toast(_(`اتحفظت بطاقة ${esc(nameOf(x))}`, `${esc(nameOf(x))}'s card is saved`)); setTimeout(() => HL(".fp"), 80);
};

/* ---- the paws that walk to the bag ---- */
const paws = el => {
  if (O("paws", true) === false || still() || !el || !el.getBoundingClientRect) return; const st = $("st"), bag = [...document.querySelectorAll('#st .hd [data-a="cart"]')].find(b => b.offsetParent); if (!bag || !st) return;
  const s0 = st.getBoundingClientRect(), a = el.getBoundingClientRect(), b = bag.getBoundingClientRect(), x0 = a.left + a.width / 2 - s0.left, y0 = a.top + a.height / 2 - s0.top, x1 = b.left + b.width / 2 - s0.left, y1 = b.top + b.height / 2 - s0.top;
  const dist = Math.hypot(x1 - x0, y1 - y0), n = Math.max(3, Math.min(8, Math.round(dist / 70))), ang = Math.atan2(y1 - y0, x1 - x0), deg = ang * 180 / Math.PI + 90;
  for (let i = 1; i <= n; i++) { const f = i / (n + 1), off = (i % 2 ? 1 : -1) * 8, e = document.createElement("i"); e.className = "wpaw"; e.innerHTML = paw(); e.style.cssText = `left:${(x0 + (x1 - x0) * f + off * Math.cos(ang + Math.PI / 2)).toFixed(1)}px;top:${(y0 + (y1 - y0) * f + off * Math.sin(ang + Math.PI / 2)).toFixed(1)}px;--r:${deg.toFixed(0)}deg;animation-delay:${i * 65}ms`; st.appendChild(e); setTimeout(() => e.remove(), 1300 + i * 65); }
  setTimeout(() => { bag.classList.remove("bump"); void bag.offsetWidth; bag.classList.add("bump"); }, n * 65 + 260);
};
const added = (p, n) => toast(_(`اتضاف ${n > 1 ? num(n) + " × " : ""}${esc(pnt(p))}`, `Added ${n > 1 ? num(n) + " × " : ""}${esc(pnt(p))}`), _("شوف السلة", "View bag"), "cart");

/* ---- a product's page ---- */
const ui = p => S.ui.pP === p.id ? S.ui.p0 : (S.ui.pP = p.id, S.ui.p0 = { i: null, q: p.mn || 1, w: null });
const verdict = p => { const x = pet(); if (!x) return ""; const s = suits(p, x); return s.bad ? `<div class="vd bad">${ico("shield")}<p><b>${esc(s.why[0])}</b> ${_("— ماتستخدموش لـ", "— don't use it for ")}${qn(x)}.</p></div>` : s.ok && forT(p, x.k) ? `<div class="vd ok">${paw()}<p><b>${_("يناسب ", "Suits ")}${qn(x)}</b> <small>${esc(petLine(x))}</small></p></div>` : !s.ok ? `<div class="vd no">${ico("shield")}<p><b>${_("ممكن مايناسبش ", "May not suit ")}${qn(x)}:</b> ${esc(s.why.join(_("، ", ", ")))}</p></div>` : ""; };
const facts = p => {
  const L = [], pl = petsOf(p), no = noOf(p), st = stOf(p), sz = szOf(p), fl = flOf(p);
  L.push([_("بيناسب", "For"), pl.length ? `<span class="fpl">${pl.map(k => `<span style="--pc:${PET[k].c}">${petI(k)}${esc(petPl(k))}</span>`).join("")}</span>` : _("كل الحيوانات", "Every pet")]);
  if (st.length) L.push([_("السن", "Age"), st.map(stL).join(_("، ", ", "))]);
  if (sz.length) L.push([_("حجم الكلب", "Dog size"), sz.map(k => _(SZN[k])).join(_("، ", ", "))]);
  if (fl.length) L.push([eats(p) ? _("الطعم", "Flavour") : _("فيه", "Has"), fl.map(k => _(FLAV[k])).join(_("، ", ", "))]);
  if (gf(p)) L.push([_("الحبوب", "Grains"), _("من غير حبوب", "Grain free")]);
  if (nm(p.x.pack) && !p.o.length) L.push([_("العبوة", "Pack"), _(`${num(nm(p.x.pack))} كيلو`, `${num(nm(p.x.pack))} kg`)]);
  return `<section class="fx" aria-labelledby="fxh"><h2 id="fxh">${paw("hp")}${_("بطاقة المنتج", "At a glance")}</h2>${no.length ? `<p class="wrn">${ico("shield")}<span><b>${_("ماينفعش ", "Not for ")}${esc(no.map(k => S.lang === "en" ? petPa(k) : petLa(k)).join(_(" ولا ", " or ")))}</b> ${_("وممكن يأذيهم. خليه بعيد عنهم.", "and may harm them. Keep it away from them.")}</span></p>` : ""}<dl>${L.map(x => `<div><dt>${x[0]}</dt><dd>${x[1]}</dd></div>`).join("")}</dl></section>`;
};
/* «حاسبة الأكل»: the pet's weight (from its card, or typed here) → grams a day, how long the chosen bag lasts and what a month takes */
const calcRes = p => {
  const u = ui(p), v = defV(p), x = petFor(p), w = nm(u.w != null ? u.w : x && x.w), g = gDay(p, w), pk = packG(p, v), who = x && nm(x.w) === w && w ? qn(x) : _("أليفك", "your pet");
  if (!w) return `<p class="cq0">${_("اكتب وزن أليفك ونقولك ياكل كام في اليوم والشكارة تكفيه قد إيه.", "Type your pet's weight: we'll say how much it eats a day and how long the bag lasts.")}</p>`;
  const d = pk ? Math.floor(pk / g) : 0, mo = pk ? Math.max(1, Math.ceil(g * 30 / pk)) : 0, end = d ? dayT(Date.now() + d * 864e5) : "";
  return `<div class="cq"><p>${who} ${_(`(${num(w)} كيلو) بياكل حوالي`, `(${num(w)} kg) eats about`)} <b>${_(`${num(Math.round(g))} جرام`, `${num(Math.round(g))} g`)}</b> ${_("في اليوم", "a day")}</p>${pk ? `<p class="cqd"><b>${_(`الشكارة (${pk >= 1000 ? num(pk / 1000) + " كيلو" : num(pk) + " جرام"}) تكفيه حوالي ${nD(d)}`, `The bag (${pk >= 1000 ? num(pk / 1000) + " kg" : num(pk) + " g"}) lasts it about ${nD(d)}`)}</b><small>${_(`لحد حوالي ${end}`, `until about ${end}`)}</small></p>${d < 30 && p.av ? `<button class="gho w sm" data-a="wqty:${p.id}:${mo}">${_(`عشان يكفيه شهر: ضيف ${num(mo)}`, `For a month: add ${num(mo)}`)} · ${m((v ? v.pr : p.lo) * mo)}</button>` : ""}` : p.o.length ? sizesLast(p, g) : ""}</div>`;
};
/* no size chosen yet: every size and how long it lasts */
const sizesLast = (p, g) => {
  const L = p.vs.filter(y => y.can).map(y => ({ y, pk: packG(p, y) })).filter(o => o.pk);
  return L.length ? `<ul class="cqs" aria-label="${_("كل حجم يكفيه قد إيه", "How long each size lasts")}">${L.map(o => `<li><span>${esc(vName(p, o.y))}</span><b>${nD(Math.max(1, Math.floor(o.pk / g)))}</b></li>`).join("")}</ul>` : `<p class="mutp sm">${_("اختار الحجم فوق ونقولك تكفيه قد إيه.", "Choose the size above and we'll say how long it lasts.")}</p>`;
};
const calcBox = p => {
  const L = feed(p), d = nm(p.x.days); if (!L.length && !d) return "";
  if (!L.length) { const x = petFor(p), n = x ? PETS().filter(y => y.k === x.k).length : 1; return `<section class="calc"><h2>${ico("clock")} ${_("بتكفي قد إيه؟", "How long it lasts")}</h2><p class="cq"><b>${_(`أليف واحد حوالي ${nD(d)}`, `One pet about ${nD(d)}`)}</b>${n > 1 ? `<small>${_(`وعندك ${num(n)} ${PET[x.k].pl[0]}: حوالي ${nD(Math.max(1, Math.floor(d / n)))}`, `With your ${num(n)} ${PET[x.k].pl[1].toLowerCase()}: about ${nD(Math.max(1, Math.floor(d / n)))}`)}</small>` : ""}</p></section>`; }
  const u = ui(p), x = petFor(p); if (u.w == null) u.w = x && nm(x.w) ? num(nm(x.w)) : "";
  return `<section class="calc" id="wcal" aria-labelledby="wcah"><h2 id="wcah">${kindI("food")} ${_("حاسبة الأكل", "Food calculator")}</h2><div class="cin"><label class="fl">${_("وزن أليفك بالكيلو", "Your pet's weight in kg")}<input id="wcW" inputmode="decimal" autocomplete="off" maxlength="5" data-i="wcw:${p.id}" value="${esc(u.w)}" placeholder="${petsOf(p).includes("dog") && !petsOf(p).includes("cat") ? "12" : "4"}"></label>${PETS().filter(y => forT(p, y.k) && nm(y.w)).length ? `<div class="cps">${PETS().filter(y => forT(p, y.k) && nm(y.w)).map(y => `<button type="button" data-a="wcp:${p.id}:${y.id}" aria-pressed="${num(nm(y.w)) === String(u.w)}" style="--pc:${PET[y.k].c}">${petI(y.k)}${esc(nameOf(y))}</button>`).join("")}</div>` : ""}</div><div id="wcR" aria-live="polite">${calcRes(p)}</div><details class="ftb"><summary>${_("جدول الأكل", "Feeding table")}</summary><table><thead><tr><th>${_("وزن الأليف", "Pet weight")}</th><th>${_("في اليوم", "A day")}</th></tr></thead><tbody>${L.map(r => `<tr><td>${_(`${num(r.w)} كيلو`, `${num(r.w)} kg`)}</td><td>${_(`${num(r.g)} جرام`, `${num(r.g)} g`)}</td></tr>`).join("")}</tbody></table></details></section>`;
};
const boughtLine = p => { const r = RF().find(x => x.p === p.id); return r && !r.x ? `<p class="bgt">${ico("check")} ${_(`طلبته يوم ${dayT(r.at)}، وهيخلص حوالي يوم ${dayT(r.at + r.d * 864e5)}`, `You ordered it on ${dayT(r.at)}; it runs out about ${dayT(r.at + r.d * 864e5)}`)}</p>` : ""; };
const qty = p => { const u = ui(p); return `<div class="pq"><b>${_("العدد", "How many")}</b><span class="stp"><button data-a="wq:-1" aria-label="${_("قلّل", "Less")}">${ico("minus")}</button><b>${num(u.q)}</b><button data-a="wq:1" aria-label="${_("زوّد", "More")}">${ico("plus")}</button></span></div>`; };
const tabs = a => { const k = CATS[a], top = k && k.p ? k.p : a || "all", it = [["all", _("الكل", "All")], ...t.cats.map(c => [c.id, E(c.n)]), ...(sale().length ? [["sale", _("العروض", "Offers")]] : [])]; return it.length > 2 ? `<div class="chips tabs" data-k="tb">${it.map(x => `<a href="${url("list", x[0])}" data-a="go:list:${x[0]}" ${x[0] === top ? 'aria-current="true"' : ""}>${x[1]}</a>`).join("")}</div>` : ""; };
/* what goes with it: the owner's «منتجات مرتبطة», else the same animal's other things */
const withL = p => { const own = p.rel.map(P).filter(x => x && x.av && x !== p); if (own.length) return own.slice(0, 10); const pl = petsOf(p); return t.P.filter(x => x !== p && x.av && kindOf(x) !== kindOf(p) && (!pl.length || petsOf(x).some(k => pl.includes(k)))).sort((a, b) => b.sd - a.sd).slice(0, 10); };

/* rows that scroll sideways stay where they were when the page is drawn again */
const SX = {}; let SV = "";
addEventListener("scroll", e => { const k = e.target.dataset && e.target.dataset.k; if (k) SX[k] = e.target.scrollLeft; }, true);
const rowsX = () => { const v = S.view + S.arg; if (v !== SV) { SV = v; for (const k in SX) delete SX[k]; } document.querySelectorAll("#st [data-k]").forEach(e => { const k = e.dataset.k, c = e.querySelector("[aria-current=true],[aria-pressed=true]"); if (SX[k] != null) e.scrollLeft = SX[k]; else if (c && e.scrollWidth > e.clientWidth) { const r = c.getBoundingClientRect(), q = e.getBoundingClientRect(); e.scrollLeft += r.left + r.width / 2 - q.left - q.width / 2; } }); };
/* + on a card: straight in when there's nothing to choose, else the quick sheet */
const addOne = (p, el) => {
  if (!p) return; if (!p.av) return A.go("p", p.id); if ((p.o.length && !sel(p).every(Boolean)) || (p.ask || []).some(a => a.req)) return A.quick(p.id);
  const c = el && el.closest && el.closest("[data-p]"), pw = O("paws", true) !== false && !still(), k = buy(p, { q: p.mn || 1, from: pw ? null : c && c.querySelector("img"), quiet: 1 });
  if (k) { if (pw) paws(el); added(p, p.mn || 1); }
};

Object.assign(t, {
  init() {
    window.grid = l => `<div class="gr">${l.map(x => card(x)).join("")}</div>`;
    Object.assign(S.ui, { kv: {}, kit: null, pf: null });
    if (typeof window.lines === "function") { const l0 = window.lines; window.lines = (...a) => { snap(); return l0(...a); }; }
  },
  hd: () => { const x = pet(); return `<header class="hd">${S.view === "home" ? hb.menu() : hb.back()}${brand("wm")}<nav aria-label="${_("الأقسام", "Categories")}">${menuItems().filter(y => y.t !== "home").map(y => mLink(y, "")).join("")}</nav><div class="r">${hb.search()}${PROF() ? `<button class="ic wpb${x ? " on" : ""}" data-a="${x ? "wpedit:" + x.id : "wpnew:"}" aria-label="${_("بطاقة أليفك", "Your pet's card")}${x ? ": " + esc(nameOf(x)) : ""}"${x ? ` style="--pc:${PET[x.k].c}"` : ""}>${x ? petI(x.k) : paw()}</button>` : ""}${hb.lang()}${hb.theme()}${hb.bag()}</div></header>`; },
  // «الأكتر طلبًا» is the template's own row (its switch rules it); a small shop (12 or fewer) shows them all once, so the owner's «وصل حديثًا» is left out; a big one keeps it and ends with the «all» button
  home: () => { const sm = t.P.length <= 12, sk = ["best", ...(sm ? ["new"] : [])]; return `${hero()}${refill()}${forPet()}${petTiles()}${bestRow()}${kindTiles()}${kitBan()}${secs(sk)}${allSec(!sm && hasNew())}${seenRow()}${askBand()}${revSec()}`; },
  list: a => {
    const k = CATS[a], base = window.inCat(a || "all"), tl = typesIn(base), ks = Object.keys(KIND).filter(x => base.some(p => kindOf(p) === x)), fl = Object.keys(FLAV).filter(x => base.some(p => flOf(p).includes(x))), sts = STG.filter(x => base.some(p => stOf(p).includes(x))), g = base.some(gf), x = pet();
    if (F.pet && !tl.includes(F.pet)) F.pet = ""; if (F.kind && !ks.includes(F.kind)) F.kind = ""; if (F.flav && !fl.includes(F.flav)) F.flav = ""; if (F.st && !sts.includes(F.st)) F.st = "";
    const l = sortBy(base.filter(fitF), F.so), sb = k ? (k.p && CATS[k.p] ? CATS[k.p].sub : k.sub) : [], on = F.pet || F.kind || F.st || F.gf || F.fit || F.flav;
    const ti = k ? E(k.n) : a === "sale" ? _("العروض", "Offers") : F.pet && F.kind ? `${kindN(F.kind)} ${esc(petLa(F.pet))}` : F.pet ? _("مستلزمات ", "For ") + esc(petPa(F.pet)) : F.kind ? kindN(F.kind) : _("كل المنتجات", "All products");
    return `<section class="sec ls"><h1>${F.pet && !k ? petI(F.pet, "hp") : ""}${ti}</h1>${k && _(k.d || ["", ""]) ? `<p class="mutp">${E(k.d)}</p>` : ""}${tabs(a)}${sb.length ? `<div class="chips tabs s" data-k="ts">${sb.map(s => `<a href="${url("list", s.id)}" data-a="go:list:${s.id}" ${s.id === a ? 'aria-current="true"' : ""}>${E(s.n)}</a>`).join("")}</div>` : ""}${tl.length > 1 ? `<div class="chips pfl" data-k="pf" role="group" aria-label="${_("الحيوان", "Animal")}">${tl.map(y => `<button data-a="wpf:${y}" aria-pressed="${F.pet === y}" style="--pc:${PET[y].c}">${petI(y)}<span>${esc(petPl(y))}</span></button>`).join("")}</div>` : ""}${ks.length > 1 ? `<div class="chips kfl" data-k="kf" role="group" aria-label="${_("النوع", "Type")}">${ks.map(y => `<button data-a="wkf:${y}" aria-pressed="${F.kind === y}">${kindI(y)}${kindN(y)}</button>`).join("")}</div>` : ""}<div class="flt">${x ? `<button class="fit0" data-a="wfit0" aria-pressed="${!!F.fit}" style="--pc:${PET[x.k].c}">${petI(x.k)}${_("يناسب ", "Suits ")}${qn(x)} ${_("بس", "only")}</button>` : ""}${g && base.some(p => eats(p) && !gf(p)) ? `<button data-a="wgf" aria-pressed="${!!F.gf}">${_("من غير حبوب", "Grain free")}</button>` : ""}${sts.length > 1 ? `<select data-c="wst" aria-label="${_("السن", "Age")}"><option value="">${_("كل الأعمار", "Any age")}</option>${sts.map(y => `<option value="${y}"${F.st === y ? " selected" : ""}>${stL(y)}</option>`).join("")}</select>` : ""}${fl.length > 1 ? `<select data-c="wfl" aria-label="${_("الطعم", "Flavour")}"><option value="">${_("كل الطعوم", "Any flavour")}</option>${fl.map(y => `<option value="${y}"${F.flav === y ? " selected" : ""}>${E(FLAV[y])}</option>`).join("")}</select>` : ""}${base.length > 8 ? `<select class="so" data-c="wso" aria-label="${_("الترتيب", "Sort")}">${SORTS.map(y => `<option value="${y[0]}"${F.so === y[0] ? " selected" : ""}>${_(y[1], y[2])}</option>`).join("")}</select>` : ""}</div>${a === "sale" ? campaign() : ""}<p class="cnt mutp" aria-live="polite">${nP(l.length)}${on ? ` · <button class="lk" data-a="wclr">${_("امسح الاختيارات", "Clear the choices")}</button>` : ""}</p>${l.length ? gridH(l, "l" + a + F.pet + F.kind + F.st + F.gf + F.fit + F.flav + F.so) : base.length ? `<div class="emp">${paw("ep")}<p>${_("مافيش منتجات بالاختيارات دي.", "Nothing matches these choices.")}</p>${on ? `<button class="gho" data-a="wclr">${_("امسح الاختيارات", "Clear the choices")}</button>` : ""}</div>` : `<p class="mutp">${_("مافيش منتجات هنا دلوقتي.", "Nothing here at the moment.")}</p>`}</section>`;
  },
  pdp: p => {
    const u = ui(p), s = sel(p), v = varOf(p, s), x0 = u.i == null ? imOf(p, s) : p.im[u.i], k = Math.max(0, p.im.findIndex(x => x0 && x.p === x0.p)), mr = withL(p), vet = O("vet", false) === true;
    return `${crumbs(p)}<div class="pd"><div class="pv"><figure class="pf${p.im.length ? "" : " nop"}" ${tint(p)}>${p.im.length ? `<button data-a="zoom:${p.id}:${k}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(x0, pnt(p), "", "(min-width:820px) 45vw, 100vw")}</button>` : `<span class="npi">${kindOf(p) ? kindI(kindOf(p)) : paw()}</span>`}${petsMini(p, 6)}</figure>${p.im.length > 1 ? `<div class="tn" data-k="tn">${p.im.map((x, j) => `<button data-a="wim:${j}" aria-pressed="${j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(x, "")}</button>`).join("")}</div>` : ""}</div><div class="pb">${kindT(p)}<h1>${pn(p)}</h1>${tx2(p.x.line) ? `<p class="ln">${esc(tx2(p.x.line))}</p>` : ""}${window.rate(p)}<p class="pz">${pr(p, s)}</p>${cd(p.u)}${stockLine(p, v)}${verdict(p)}${boughtLine(p)}${window.optsUI(p)}${window.askUI ? window.askUI(p) : ""}${p.av ? `${qty(p)}<div class="by"><button class="cta w" data-a="wbuy:${p.id}">${ico("bag")} ${_("ضيف للسلة", "Add to bag")} · ${m((v ? v.pr : p.lo) * u.q)}</button></div><button class="gho w" data-a="wnow:${p.id}">${_("اطلب دلوقتي", "Buy now")}</button>` : ""}${waBuy(p)}${calcBox(p)}${facts(p)}<div class="de">${descr(p)}</div>${specs(p)}${promise()}<div class="shr">${share(p)}${heart(p)}<button class="lk ask" data-a="ask:${p.id}">${ico("chat")} ${vet ? _("اسأل الدكتور البيطري", "Ask our vet") : _("اسأل عن المنتج", "Ask about it")}</button></div></div></div>${revBox(p)}${mr.length ? `<section class="sec"><div class="sh"><h2>${paw("hp")}${p.rel.length ? _("بيتشترى معاه", "Goes with it") : _("وكمان لأليفك", "Also for your pet")}</h2></div><div class="row" data-k="rel">${mr.map(x => card(x)).join("")}</div></section>` : ""}`;
  },
  cartTitle: () => _("سلتك", "Your bag") + ` (${num(cn())})`, cartSide: "end",
  cartS: () => {
    const L = C(); if (!L.length) return `<div class="in emp">${ART()}<p>${_("السلة فاضية. أليفك مستني!", "The bag is empty. Your pet is waiting!")}</p><button class="gho" data-a="go:list:all">${_("شوف المنتجات", "See the products")}</button>${starterOn() ? `<button class="lk" data-a="wkit">${_("أو جهّز «شنطة البداية»", "Or pack the «starter kit»")}</button>` : ""}</div>`;
    return `<div class="in bagc">${freeBar()}${L.map(l => { const p = P(l.id), x = petFor(p), r = x && lasts(p, V(l.v), x); return `<article class="${l.err ? "bad" : ""}"><a ${lnk(p)}>${im(l.im, "")}</a><div><h3>${pn(p)}</h3>${opts(l) ? `<p>${opts(l)}</p>` : ""}${l.err ? `<p class="err">${errT(l.err)}</p>` : ""}${r && r.d >= 1 ? `<p class="cr">${ico("clock")} ${_(`تكفي ${esc(nameOf(x))} حوالي ${nD(r.d * l.q)}`, `Lasts ${esc(nameOf(x))} about ${nD(r.d * l.q)}`)}</p>` : ""}</div><div class="e"><button class="ic" data-a="rm:${l.i}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("x")}</button><b>${l.old > l.pr ? `<span class="old">${m(l.old * l.q)}</span> ` : ""}${m(l.pr * l.q)}</b>${step(l.i, l)}</div></article>`; }).join("")}${upBox(2)}<div class="bt">${totals()}<button class="cta w" data-a="bagco">${_("كمّل الطلب", "Checkout")}</button>${waCart()}</div></div>`;
  },
  placed: () => remember(),
  after: () => { rowsX(); },
  sub: { wpsave: () => pSave() },
  inp: {
    wpn: v => { if (S.ui.pf) S.ui.pf.n = v; }, wpw: v => { if (S.ui.pf) S.ui.pf.w = v; },
    wcw: (v, id) => { const p = P(id); if (!p) return; ui(p).w = v; U("wcR", calcRes(p)); document.querySelectorAll("#st .cps button").forEach(b => b.setAttribute("aria-pressed", "false")); }
  },
  chg: {
    wso: v => { F.so = v; R(true); }, wst: v => { F.st = v; R(true); }, wfl: v => { F.flav = v; R(true); },
    wkon: (v, s) => { S.ui.kit.off[s] = !v; RS(); },
    wkp: (v, s) => { const [pid, vid] = String(v).split("|"); S.ui.kit.pick[s] = pid; if (vid) S.ui.kv[pid] = vid; RS(); }
  },
  act: {
    wadd: (id, el) => addOne(P(id), el),
    add: (id, el) => addOne(P(id), el),
    wq: d => { const p = P(S.arg); if (!p) return; const u = ui(p), v = varOf(p, sel(p)); let n = Math.max(p.mn || 1, u.q + +d); if (v && v.st != null && p.om !== "order" && n > v.st) { n = Math.max(1, v.st); toast(_(`المتاح ${num(v.st)} بس`, `Only ${num(v.st)} left`)); } if (p.mx && n > p.mx) n = p.mx; u.q = Math.min(n, 99); R(true); },
    wqty: (id, n) => { const p = P(id); if (!p) return; ui(p).q = Math.max(p.mn || 1, Math.min(+n || 1, p.mx || 99)); R(true); setTimeout(() => HL(".by"), 60); },
    wbuy: (id, el) => { const p = P(id), u = ui(p), pw = O("paws", true) !== false && !still(); if (buy(p, { q: u.q, from: pw ? null : document.querySelector("#st .pf img"), quiet: 1 })) { if (pw) paws(el); added(p, u.q); u.q = p.mn || 1; R(true); } },
    wnow: id => { const p = P(id); buy(p, { now: 1, q: ui(p).q }); },
    wim: j => { ui(P(S.arg)).i = +j; R(true); },
    wcp: (id, pid) => { const p = P(id), y = PETS().find(z => z.id === pid); if (!p || !y) return; ui(p).w = num(nm(y.w)); ls.set("wanees-pet", y.id); R(true); },
    wpnew: k => { closeS(true); pOpen(k || ""); }, wpedit: id => { closeS(true); pOpen("", id); },
    wpick: id => { ls.set("wanees-pet", id); R(true); },
    wpk: k => { const f = S.ui.pf; if (!f || !PET[k]) return; f.k = k; RS(); },
    wps: s => { const f = S.ui.pf; if (!f) return; f.st = f.st === s ? "" : s; RS(); },
    wpa: a => { const f = S.ui.pf; if (!f) return; const l = new Set(ARR(f.al)); if (l.has(a)) l.delete(a); else l.add(a); f.al = [...l]; RS(); },
    wpdel: id => { const L = PETS().filter(y => y.id !== id); ls.set("wanees-pets", L); if (ls.get("wanees-pet", "") === id) ls.set("wanees-pet", L[0] ? L[0].id : ""); closeS(true); R(true); toast(_("اتمسحت البطاقة", "The card is deleted")); },
    wpet: k => { clrF(); F.pet = k; A.go("list", "all"); }, wkind: k => { clrF(); F.kind = k; A.go("list", "all"); },
    wfit: () => { clrF(); F.fit = 1; A.go("list", "all"); }, wall: () => { clrF(); A.go("list", "all"); },
    wpf: k => { F.pet = F.pet === k ? "" : k; R(true); }, wkf: k => { F.kind = F.kind === k ? "" : k; R(true); },
    wfit0: () => { F.fit = F.fit ? 0 : 1; R(true); }, wgf: () => { F.gf = F.gf ? 0 : 1; R(true); },
    wclr: () => { clrF(); R(true); }, wmore: () => { F.n += 24; R(true); },
    wkit: () => { closeS(true); kitOpen(); },
    wkk: k => { S.ui.kit.k = k; S.ui.kit.pick = {}; S.ui.kit.off = {}; RS(); }, wks: s => { S.ui.kit.st = s; S.ui.kit.pick = {}; RS(); },
    wkadd: () => { const L = kitSel().filter(x => x.on); let n = 0; L.forEach(x => { const v = kitV(x.p); if (v && addV(v.id, x.p.mn || 1)) n++; }); if (!n) return toast(_("الحاجات دي خلصت. اختار غيرها.", "Those are sold out. Choose others.")); closeS(); toast(_(`اتضافت ${num(n)} حاجة من «شنطة البداية»`, `${num(n)} things from the starter kit are in`), _("شوف السلة", "View bag"), "cart"); },
    wre: i => { const r = RF()[+i]; if (!r) return; const p = P(r.p), v = V(r.v) && V(r.v).can ? V(r.v) : p && p.vs.find(y => y.can); if (!p || !v) return toast(_("خلص دلوقتي.", "Sold out now.")); if (!addV(v.id, r.q)) return; const L = RF(); L[+i].x = 1; ls.set("wanees-refill", L); R(true); added(p, r.q); },
    wrx: i => { const L = RF(); if (!L[+i]) return; L[+i].x = 1; ls.set("wanees-refill", L); R(true); },
    os: (id, gi, vi) => { if (S.ui.pP === id) S.ui.p0.i = null; A.os(id, gi, vi); }
  }
});
})();
