/* «سَنَد» (id sanad): home nursing and care, and small medical centres that sell services more than doctors. A clinic template
   ("clinic": true in its meta) on the same booking engine as «العيادة» (ShopBooking.cs, /_a/book): a card is a service (x.svc, its
   services inside with their prices) or a nurse/doctor (photo, title), a specialty is a section, and a visit is booked by a time or a
   turn, or asked for when there is nothing to pick. A home visit carries the patient's area and address in the booking's note, so the
   clinic's dashboard and its WhatsApp alert show them. No cart and no order anywhere, and nothing here says «متجر».
   The look: warm and human. Soft rounded shapes, a drawn icon for every service, «رعاية في بيتك» with «اختار الخدمة» from the first
   screen, «بنوصل لحد عندك», a trust strip. «حجزي» (/track) opens a booking by its number and code to move or cancel it. */
(() => {
const SH = BOOT.shop;
const NF = () => `<div class="cw csec nf">${art("home", "big")}<h1>${_("الصفحة دي مش موجودة", "This page isn't here")}</h1><p class="mutp">${_("يمكن اللينك اتغيّر.", "The link may have changed.")}</p><button type="button" class="cta" data-a="go:home">${_("الصفحة الرئيسية", "Home")}</button></div>`;
const t = T.sanad = {
  id: "sanad",
  f: "family=Baloo+Bhaijaan+2:wght@500;600;700;800&family=Rubik:wght@400;500;600;700",
  fd: ["'Baloo Bhaijaan 2',sans-serif", "'Baloo Bhaijaan 2',sans-serif"], ft: ["'Rubik',Tahoma,sans-serif", "'Rubik',Arial,sans-serif"],
  tk: { light: { bg: "#fcf8f3", fg: "#1f3430", mut: "#5a6b66", line: "#ece4d9", line2: "#d6cbbb", card: "#ffffff", ac: "#2f6f5e", hi: "#e9765c", sage: "#e4eee7", pa: "#f8dccf", r: "16px", rl: "28px", rb: "999px" }, dark: { bg: "#111d1a", fg: "#eaf2ee", mut: "#a3b6ae", line: "#22362f", line2: "#3b544b", card: "#172823", ac: "#86cdb2", hi: "#ff9d84", sage: "#1d332c", pa: "#4a2e27", r: "16px", rl: "28px", rb: "999px" } },
  sw: ["#2f6f5e", "#3c6e91", "#7a5c99", "#a5582f"]
};
const LK = () => BOOT.look, has2 = v => !!(v && (Array.isArray(v) ? v[0] || v[1] : v));
const opt = (k, d) => { const v = (LK().opts || {})["sanad." + k]; return v == null || v === "" || (Array.isArray(v) && !has2(v)) ? d : v; };
const svg = d => `<svg class="i" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const cal = () => svg(`<rect x="3.5" y="5" width="17" height="15.5" rx="3"/><path d="M3.5 10h17M8 3v4M16 3v4"/>`);
const homeI = () => svg(`<path d="M4 11.5 12 5l8 6.5V19a1.5 1.5 0 0 1-1.5 1.5h-13A1.5 1.5 0 0 1 4 19Z"/><path d="M12 17.5s-3-1.8-3-3.8a1.6 1.6 0 0 1 3-.9 1.6 1.6 0 0 1 3 .9c0 2-3 3.8-3 3.8Z"/>`);
const sparkI = () => svg(`<path d="M12 3.5c.6 3.9 2.6 5.9 6.5 6.5-3.9.6-5.9 2.6-6.5 6.5-.6-3.9-2.6-5.9-6.5-6.5 3.9-.6 5.9-2.6 6.5-6.5Z"/><path d="M18.5 15.5c.3 1.6 1.1 2.4 2.5 2.7-1.4.3-2.2 1.1-2.5 2.6-.3-1.5-1.1-2.3-2.5-2.6 1.4-.3 2.2-1.1 2.5-2.7Z"/>`);

/* ---- the drawn icons: one friendly picture for each kind of service, picked from its name (a card's own photo wins) ---- */
const ART = {
  inj: `<g transform="rotate(45 24 24)"><rect class="f" x="19" y="9" width="10" height="21" rx="3"/><path class="k" d="M17 9h14M24 4.5V9M19 15h4.5M19 20h4.5M19 25h4.5M20.5 30h7M24 30v11"/><rect class="k" x="19" y="9" width="10" height="21" rx="3"/></g>`,
  drip: `<path class="f" d="M15 7h18a3 3 0 0 1 3 3v13a8 8 0 0 1-8 8h-8a8 8 0 0 1-8-8V10a3 3 0 0 1 3-3Z"/><path class="h" d="M12 18h24v5a8 8 0 0 1-8 8h-8a8 8 0 0 1-8-8Z"/><path class="k" d="M15 7h18a3 3 0 0 1 3 3v13a8 8 0 0 1-8 8h-8a8 8 0 0 1-8-8V10a3 3 0 0 1 3-3ZM24 31v4M24 35c0 4 7 3 7 8"/><path class="k" d="M20 3.5h8"/>`,
  wound: `<g transform="rotate(-35 24 24)"><rect class="f" x="5" y="17" width="38" height="14" rx="7"/><rect class="h" x="17" y="17" width="14" height="14" rx="2"/><rect class="k" x="5" y="17" width="38" height="14" rx="7"/><path class="k" d="M17 17v14M31 17v14"/><circle class="d" cx="21.5" cy="21.5" r="1"/><circle class="d" cx="26.5" cy="21.5" r="1"/><circle class="d" cx="21.5" cy="26.5" r="1"/><circle class="d" cx="26.5" cy="26.5" r="1"/></g>`,
  elder: `<path class="h" d="M30 26s-8-4.8-8-10a4.3 4.3 0 0 1 8-2.4 4.3 4.3 0 0 1 8 2.4c0 5.2-8 10-8 10Z"/><path class="k" d="M30 26s-8-4.8-8-10a4.3 4.3 0 0 1 8-2.4 4.3 4.3 0 0 1 8 2.4c0 5.2-8 10-8 10Z"/><path class="f" d="M9 43V18a6 6 0 0 1 12 0v1h-4v-1a2 2 0 0 0-4 0v25Z"/><path class="k" d="M11 43V18a4 4 0 0 1 8 0v1M8 43h6"/>`,
  physio: `<circle class="f" cx="24" cy="24" r="17"/><circle class="h" cx="25" cy="10.5" r="3.6"/><path class="k" d="M25 15v11l-8 9M25 26l8 9M14 18.5l11 2.5 9-6"/><circle class="k" cx="25" cy="10.5" r="3.6"/>`,
  lab: `<path class="f" d="M18 5h12v4h-1v24a5 5 0 0 1-10 0V9h-1Z"/><path class="h" d="M19 24h10v9a5 5 0 0 1-10 0Z"/><path class="k" d="M17 5h14M19 5v28a5 5 0 0 0 10 0V5M19 17h4M19 21h3"/><circle class="k" cx="37" cy="36" r="4"/><path class="k" d="M37 32v-4"/>`,
  cup: `<path class="f" d="M11 34V22a13 13 0 0 1 26 0v12Z"/><path class="h" d="M24 13c1.6 3.2 5 4 5 7.6a5 5 0 0 1-10 0c0-2.5 2-3 2.3-5 .9.6 1.9 1.4 2.7-2.6Z"/><path class="k" d="M11 34V22a13 13 0 0 1 26 0v12M8 34h32a2 2 0 0 1 0 4H8a2 2 0 0 1 0-4Z"/>`,
  baby: `<rect class="f" x="15" y="15" width="18" height="27" rx="7"/><path class="h" d="M15 27h18v8a7 7 0 0 1-7 7h-4a7 7 0 0 1-7-7Z"/><path class="k" d="M18 15v-3h12v3M20 12c0-4 1.5-6.5 4-6.5S28 8 28 12M15 22h18"/><rect class="k" x="15" y="15" width="18" height="27" rx="7"/>`,
  bp: `<path class="f" d="M24 41S7 31 7 18.5A8.8 8.8 0 0 1 24 13a8.8 8.8 0 0 1 17 5.5C41 31 24 41 24 41Z"/><path class="k" d="M24 41S7 31 7 18.5A8.8 8.8 0 0 1 24 13a8.8 8.8 0 0 1 17 5.5C41 31 24 41 24 41Z"/><path class="m" d="M8 24h8l3-6 5 12 4-8 2 2h10"/>`,
  oxy: `<path class="f" d="M21 15c-6-1-12 6-12 15 0 6 3 9 6 9 4 0 6-3 6-7Zm6 0c6-1 12 6 12 15 0 6-3 9-6 9-4 0-6-3-6-7Z"/><path class="k" d="M24 5v15M24 20l-3 3M24 20l3 3M21 15c-6-1-12 6-12 15 0 6 3 9 6 9 4 0 6-3 6-7V18M27 15c6-1 12 6 12 15 0 6-3 9-6 9-4 0-6-3-6-7V18"/>`,
  night: `<path class="f" d="M30 7a15 15 0 1 0 11 24A13 13 0 0 1 30 7Z"/><path class="k" d="M30 7a15 15 0 1 0 11 24A13 13 0 0 1 30 7Z"/><circle class="h" cx="33" cy="17" r="7"/><path class="k" d="M33 13.5V17l2.5 1.5"/><circle class="k" cx="33" cy="17" r="7"/>`,
  home: `<path class="f" d="M8 22 24 9l16 13v17a3 3 0 0 1-3 3H11a3 3 0 0 1-3-3Z"/><path class="h" d="M24 35s-6-3.6-6-7.6a3.2 3.2 0 0 1 6-1.6 3.2 3.2 0 0 1 6 1.6c0 4-6 7.6-6 7.6Z"/><path class="k" d="M5 24 24 8l19 16M8 22v17a3 3 0 0 0 3 3h26a3 3 0 0 0 3-3V22"/>`,
  nurse: `<path class="f" d="M9 25c0-9 7-15 15-15s15 6 15 15Z"/><path class="k" d="M9 25c0-9 7-15 15-15s15 6 15 15ZM7 25h34v5H7Z"/><path class="h" d="M21 13.5h6v3h3v6h-3v3h-6v-3h-3v-6h3Z" transform="translate(0 -1)"/><path class="k" d="M14 34c2 4 5.5 6 10 6s8-2 10-6"/>`
};
const KIND = [
  ["cup", /حجام|cupping/i], ["inj", /حقن|حقنة|ابر|إبر|inject|vaccin|تطعيم/i], ["drip", /محلول|محاليل|كانيولا|قسطر|درنقة|drip|\biv\b|cannula|cathet|infusion/i],
  ["wound", /جرح|جروح|غيار|حروق|غرز|ضماد|قرح|wound|dress|burn|stitch|ulcer/i], ["bp", /ضغط|سكر|قياس|رسم قلب|pressure|sugar|diabet|ecg/i], ["lab", /تحليل|تحاليل|سحب|عين[ةه]|معمل|\blab\b|blood test|sample/i],
  ["physio", /علاج طبيعي|طبيعي|تأهيل|تاهيل|مساج|مفاصل|physio|rehab|massage/i], ["baby", /طفل|أطفال|اطفال|مولود|رضيع|ولادة|baby|newborn|child|mother/i],
  ["oxy", /أكسجين|اكسجين|تنفس|بخار|نيبولايزر|جلسة صدر|oxygen|nebul|breath|chest/i],
  ["night", /مبيت|وردي[ةه]|شيفت|ليلي|24|shift|night|overnight/i], ["elder", /مسن|كبار السن|مرافق|رعاية|جليس|elder|senior|compan|carer|care/i],
  ["home", /بيت|منزل|home/i]
];
/* the name first, then the line under it, then its section: «المحاليل» in «حقن ومحاليل» is a drip, not an injection */
const kindIn = s => { const k = s ? KIND.find(x => x[1].test(s)) : null; return k ? k[0] : ""; };
const kindOfP = p => kindIn(p.n[0]) || kindIn(p.n[1]) || kindIn(xT(p, "title")) || (CATS[p.c] ? kindIn(CATS[p.c].n[0]) || kindIn(CATS[p.c].n[1]) : "") || "nurse";
const art = (k, cls) => `<svg class="ar ${cls || ""}" viewBox="0 0 48 48" aria-hidden="true">${ART[k] || ART.nurse}</svg>`;
const kindOfCat = k => kindIn((k.n || [])[0]) || kindIn((k.n || [])[1]) || "nurse";

/* ---- the words about a card ---- */
const xT = (p, k) => { const v = p.x && p.x[k]; return Array.isArray(v) ? (has2(v) ? _(v) : "") : v ? String(v) : ""; };
const specOf = p => CATS[p.c] ? _(CATS[p.c].n) : "";
const specs = () => t.cats.filter(k => inCat(k.id).length);
/* a card can be a service (injections, drips, wounds: x.svc), not a person: its visits are then the services inside it */
const svc = p => !!(p && p.x && p.x.svc);
const anySvc = () => t.P.some(svc), allSvc = () => t.P.length > 0 && t.P.every(svc);
const teamN = () => allSvc() ? _("الخدمات", "Services") : anySvc() ? _("كل الخدمات", "All services") : _("فريقنا", "Our team");
const svcN = n => n === 1 ? _("خدمة واحدة", "1 service") : n === 2 ? _("خدمتين", "2 services") : n > 10 ? _(`${n} خدمة`, `${n} services`) : _(`${n} خدمات`, `${n} services`);
const pplN = n => n === 1 ? _("واحد من الفريق", "1 carer") : n === 2 ? _("اتنين من الفريق", "2 carers") : _(`${n} من الفريق`, `${n} carers`);
const inN = l => { const s = l.filter(svc), d = l.length - s.length; return [s.length ? svcN(s.reduce((a, p) => a + visits(p).length, 0)) : "", d ? pplN(d) : ""].filter(Boolean).join(_(" و", " and ")); };
const visits = p => p.o.length ? p.vs.filter(v => v.can).map(v => ({ id: v.id, n: valN(p, 0, v.vals[0]), pr: v.pr })) : [{ id: p.vs[0] ? p.vs[0].id : 0, n: svc(p) ? pnt(p) : _("زيارة", "Visit"), pr: p.pr }];
const initials = p => pnt(p).replace(/^\s*(أ\s*\.\s*د\s*[./]?|د\s*[./]|دكتورة?\s|م\s*[./]|Prof\.?|Dr\.?|Nurse)\s*/i, "").split(/\s+/).slice(0, 2).map(w => w.slice(0, 1)).join(" ");
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
/* the picture of a card: its photo, else its drawn icon (a service) or its initials (a person) */
const face = (p, cls) => p.im[0] ? `<span class="ph ${cls || ""}">${im(p.im[0], pnt(p), "", cls === "big" ? "260px" : "160px")}</span>` : svc(p) ? `<span class="tok ${cls || ""}">${art(kindOfP(p))}</span>` : `<span class="ph no ${cls || ""}" aria-hidden="true">${esc(initials(p))}</span>`;

/* ---- the server ---- */
const post = async body => {
  try { const r = await fetch(au("/_a/book"), { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) }); const j = await r.json(); if (!r.ok && !j.error) j.error = "net"; return j; }
  catch (e) { return { error: "net" }; }
};
const EN = { doctor: "This can't be booked right now.", name: "Enter your name.", phone: "Enter a valid Egyptian mobile number.", day: "Choose a day.", closed_day: "We're closed that day.", time: "Choose a time.", changed: "The hours have changed. Choose again.", taken: "That time has just been taken. Choose another.", full: "No turns left that day.", no_request: "No free times that day. Please call us.", duplicate: "You already have a booking with this name and number. Open “My booking” to change it.", too_many: "Too many tries. Wait a while or call us.", busy: "We're busy. Try again in a few seconds.", closed: "Booking is closed right now.", demo: "This is a sample page: no bookings are kept.", not_found: "No booking with that number and code.", net: "The connection dropped. Try again." };
const why = j => (S.lang === "en" ? EN[j.error] : "") || j.message || (S.lang === "en" ? EN.net : "النت قطع. جرّب تاني.");
let INFO = null, infoP = null;
const loadInfo = () => infoP || (infoP = post({ do: "info" }).then(j => { if (!j.docs) { infoP = null; return; } INFO = j; INFO.by = {}; j.docs.forEach(d => INFO.by[d.id] = d); if (["home", "list"].includes(S.view) && !S.ui.ck) R(true); }));
const DAYS = {};
const loadDays = (p, again) => {
  const had = DAYS[p.id]; if (had && !again) return;
  DAYS[p.id] = had && had.days ? had : { wait: 1 };
  post({ do: "days", p: +p.id }).then(j => { DAYS[p.id] = j.days ? j : { err: why(j) }; pick(p); paint(p); });
};

/* ---- the home visit: the areas the owner covers, and where the visit is ---- */
const HOME = () => opt("home", true) !== false;
const areas = () => { const a = opt("areas", null); return a ? _(a).split(/[،,\n]+/).map(x => x.trim()).filter(Boolean).slice(0, 30) : []; };
const centre = () => SH.legal.address || SH.contact.address || "";
const h24 = () => opt("h24", false) === true;

/* ---- dates and times ---- */
const dayF = (d, o) => new Date(d + "T12:00:00").toLocaleDateString(S.lang === "en" ? "en-GB" : "ar-EG-u-nu-latn", o);
const dayL = d => dayF(d, { weekday: "long", day: "numeric", month: "long" });
const tl = hm => { const [h, mm] = hm.split(":").map(Number); return (h % 12 || 12) + (mm ? ":" + String(mm).padStart(2, "0") : "") + " " + (h % 24 < 12 ? _("ص", "AM") : _("م", "PM")); };
const whenT = b => (b.day ? dayL(b.day) : _("أي يوم", "Any day")) + (b.time ? _("، الساعة ", ", at ") + tl(b.time) : "") + (b.turn ? _("، الدور رقم ", ", turn ") + b.turn : "") + (!b.time && !b.turn && b.period ? (b.period === "am" ? _(" (الصبح)", " (morning)") : _(" (بعد الضهر)", " (afternoon)")) : "");

/* ---- the booking box ---- */
const form = p => {
  if (!S.ui.ck || S.ui.ck.pid !== p.id) { const me = ls.get("ck-me", {}), v = visits(p)[0]; S.ui.ck = { pid: p.id, v: v ? v.id : 0, day: null, time: "", ask: false, period: "", name: me.name || "", phone: me.phone || "", note: "", where: "home", area: me.area || "", other: !!(me.area && !areas().includes(me.area)), addr: me.addr || "", err: "", busy: false, done: null }; }
  return S.ui.ck;
};
const dayBy = (D, d) => D.days.find(x => x.d === d);
const asking = (F, D) => F.ask || D.mode === "ask";
/* what pressing the button would do: "time" / "turn" / "ask", or "" when this day takes nothing */
const kindOf = (F, D) => { if (asking(F, D)) return "ask"; const d = dayBy(D, F.day); return d && d.state === "open" ? D.mode : D.request && d && d.state !== "closed" ? "ask" : ""; };
const pick = p => {
  const D = DAYS[p.id]; if (!D || !D.days) return; const F = form(p);
  let d = F.day ? dayBy(D, F.day) : null;
  if (asking(F, D)) { if (F.day === null || F.day && (!d || d.state === "closed")) F.day = ""; return; }
  if (!d) { const open = D.days.find(x => x.state === "open"); F.day = open ? open.d : null; if (!open && D.request) { F.ask = true; F.day = ""; } d = open; }
  if (F.time && !(d && d.times.some(x => x.v === F.time))) F.time = "";
};
/* the box alone is drawn again, so the page doesn't jump and what is being typed stays */
const paint = p => { if (S.ui.ck && S.ui.ck.pid === p.id && document.getElementById("ckb")) { const a = document.activeElement, id = a && a.id; U("ckb", bookH(p)); if (id) { const e = document.getElementById(id); if (e) e.focus({ preventScroll: true }); } } };
const STATE = { full: ["مكتمل", "Full"], off: ["مفيش", "Off"], closed: ["إجازة", "Closed"], past: ["خلص", "Over"] };
const strip = (D, sel, act, can, any) => `<div class="days" data-k="days">${any ? `<button type="button" class="day any" data-a="${act}:any" aria-pressed="${sel === ""}"><b>${_("أي يوم", "Any day")}</b><small>${_("بنحدده معاك", "we'll agree")}</small></button>` : ""}${D.days.map((d, i) => `<button type="button" class="day s-${d.state}" data-a="${act}:${d.d}" aria-pressed="${sel === d.d}" ${can(d) ? "" : "disabled"}><small>${i === 0 ? _("النهارده", "Today") : i === 1 ? _("بكرة", "Tomorrow") : esc(dayF(d.d, { weekday: "short" }))}</small><b>${+d.d.slice(8)}</b><em>${STATE[d.state] ? _(STATE[d.state]) : esc(dayF(d.d, { month: "short" }))}</em></button>`).join("")}</div>`;
const slots = (d, sel, act) => [[_("الصبح", "Morning"), 0, 12], [_("بعد الضهر", "Afternoon"), 12, 17], [_("بالليل", "Evening"), 17, 48]].map(([n, a, z]) => { const l = d.times.filter(x => { const h = +x.v.slice(0, 2); return h >= a && h < z; }); return l.length ? `<div class="sg"><h4>${n}</h4><div class="tms">${l.map(x => `<button type="button" data-a="${act}:${x.v.replace(":", "")}" aria-pressed="${sel === x.v}">${tl(x.v)}</button>`).join("")}</div></div>` : ""; }).join("");
const periods = F => `<div class="seg" role="group" aria-label="${_("الوقت المناسب", "Preferred time")}">${[["", "أي وقت", "Any time"], ["am", "الصبح", "Morning"], ["pm", "بعد الضهر", "Afternoon"]].map(x => `<button type="button" data-a="ckp:${x[0]}" aria-pressed="${F.period === x[0]}">${_(x[1], x[2])}</button>`).join("")}</div>`;
const askNote = () => `<p class="askn">${ico("send")}<span>${_("هنبعت طلبك، وهنكلّمك على رقمك نحدد الميعاد.", "We'll send your request and call you to set the time.")}</span></p>`;
/* when the box can't help: the numbers */
const reach = () => SH.contact.wa || SH.contact.phone ? `<div class="reach">${SH.contact.wa ? `<a class="gho" href="${esc(wa(_("عايز أحجز زيارة", "I'd like to book a visit")))}" target="_blank" rel="noopener">${ico("wa")} ${_("واتساب", "WhatsApp")}</a>` : ""}${SH.contact.phone ? `<a class="gho" href="tel:${esc(SH.contact.phone)}">${ico("phone")} <bdi dir="ltr">${esc(SH.contact.phone)}</bdi></a>` : ""}</div>` : "";
/* where the visit is: at home (the area and the address) or at the centre, when there is one */
const whereH = F => {
  if (!HOME()) return "";
  const A = areas(), c = centre(), atHome = !c || F.where !== "in";
  let h = c ? `<div class="seg two" role="group" aria-label="${_("مكان الزيارة", "Where")}">${[["home", "في البيت", "At home"], ["in", "في المركز", "At our centre"]].map(x => `<button type="button" data-a="ckw:${x[0]}" aria-pressed="${(F.where === "in" ? "in" : "home") === x[0]}">${x[0] === "home" ? homeI() : ico("pin")} ${_(x[1], x[2])}</button>`).join("")}</div>` : "";
  if (!atHome) return h + `<p class="hint">${ico("pin")} ${esc(c)}</p>`;
  h += `<div class="fl"><span id="ckal">${_("منطقتك", "Your area")}</span>${A.length ? `<div class="arp" role="group" aria-labelledby="ckal">${A.map((a, i) => `<button type="button" data-a="cka:${i}" aria-pressed="${!F.other && F.area === a}">${esc(a)}</button>`).join("")}<button type="button" data-a="cka:x" aria-pressed="${F.other}">${_("منطقة تانية", "Somewhere else")}</button></div>` : ""}${!A.length || F.other ? `<input id="ckar" data-i="ckar" maxlength="60" autocomplete="address-level2" aria-labelledby="ckal" placeholder="${_("زي مدينة نصر", "e.g. Nasr City")}" value="${esc(F.other || !A.length ? F.area : "")}">` : ""}</div>`;
  return h + `<label class="fl">${_("العنوان بالتفصيل", "Full address")} <small>${_("الشارع ورقم العمارة والدور، عشان الزيارة توصل على طول", "Street, building and floor, so we find you")}</small><textarea id="ckad" data-i="ckad" maxlength="200" autocomplete="street-address" rows="2">${esc(F.addr)}</textarea></label>`;
};
const atHome = F => HOME() && (!centre() || F.where !== "in");
function bookH(p) {
  const F = form(p), D = DAYS[p.id];
  if (F.done) return doneH(F.done, F);
  const head = `<header class="bkh"><span class="tok sm">${svc(p) ? art(kindOfP(p)) : art("home")}</span><h2>${HOME() ? _("احجز زيارتك", "Book your visit") : _("احجز ميعادك", "Book your time")}</h2></header>`;
  if (!D || D.wait) return head + `<div class="wait"><i></i><i></i><i></i></div>`;
  if (D.err) return head + `<p class="mutp">${esc(D.err)}</p><button type="button" class="gho" data-a="ckredo">${_("جرّب تاني", "Try again")}</button>${reach()}`;
  const vs = visits(p), v = vs.find(x => x.id === F.v) || vs[0], d = F.day ? dayBy(D, F.day) : null, ask = asking(F, D), kind = kindOf(F, D);
  let n = 0; const step = (label, body) => `<div class="cstp"><h3><i>${++n}</i>${label}</h3>${body}</div>`;
  let html = head;
  if (vs.length > 1) html += step(svc(p) ? _("اختار الخدمة", "Choose the service") : _("نوع الزيارة", "Kind of visit"), `<div class="vts">${vs.map(x => `<button type="button" data-a="ckv:${x.id}" aria-pressed="${x.id === v.id}"><span>${esc(x.n)}</span>${NOPR ? "" : `<b>${m(x.pr)}</b>`}</button>`).join("")}</div>`);
  const anyOpen = D.days.some(x => x.state === "open"), can = x => x.state !== "closed" && (ask || x.state === "open" || D.request), forced = ask && D.mode !== "ask";
  html += step(_("اختار اليوم", "Choose the day"), (forced ? `<p class="hint">${anyOpen ? _("طلب باليوم اللي يناسبك، من غير ميعاد محدد.", "A request for the day you like, without a set time.") : _("مفيش مواعيد فاضية دلوقتي. ابعت طلب وهنكلّمك.", "No free times right now. Send a request and we'll call you.")}</p>` : "") + strip(D, F.day, "ckd", can, ask) + (forced && anyOpen ? `<button type="button" class="lk" data-a="ckask:0">${_("ارجع للمواعيد المتاحة", "Back to the free times")}</button>` : ""));
  if (!ask) {
    if (!d) html += `<p class="none">${_("مفيش مواعيد متاحة دلوقتي. كلّمنا.", "No free times right now. Please call us.")}</p>${reach()}`;
    else if (d.state === "open" && D.mode === "time") html += step(_("اختار الميعاد", "Choose the time"), slots(d, F.time, "ckt") + (D.request ? `<button type="button" class="lk" data-a="ckask:1">${_("مفيش ميعاد يناسبك؟ ابعت طلب حجز", "No time suits you? Send a request")}</button>` : ""));
    else if (d.state === "open") html += step(_("دورك", "Your turn"), `<div class="turn"><b>${d.turn}</b><div><p>${_("رقمك في الدور يوم ", "Your number on ")}${esc(dayL(d.d))}</p><small>${_("المواعيد: ", "Hours: ")}${esc(d.hours)}</small></div></div>` + (D.request ? `<button type="button" class="lk" data-a="ckask:1">${_("اليوم ده مش مناسب؟ ابعت طلب حجز", "Day doesn't suit you? Send a request")}</button>` : ""));
    else html += `<p class="none">${d.state === "full" ? _("اليوم ده اتملى.", "That day is full.") : d.state === "past" ? _("مواعيد النهارده خلصت.", "Today's times are over.") : _("مفيش مواعيد اليوم ده.", "No times that day.")} ${D.request ? _("تقدر تبعت طلب وهنكلّمك.", "You can send a request and we'll call you.") : _("اختار يوم تاني.", "Choose another day.")}</p>`;
  }
  if (kind === "ask") html += step(_("الوقت المناسب ليك", "When suits you"), periods(F) + askNote());
  const ready = kind === "turn" || kind === "ask" && F.day !== null || kind === "time" && !!F.time;
  if (!ready) return html + (kind === "time" ? `<p class="hint">${_("اختار الميعاد وكمّل بياناتك.", "Pick a time, then add your details.")}</p>` : "");
  const home = atHome(F), sum = [svc(p) && v ? v.n : pnt(p), svc(p) ? "" : v && vs.length > 1 ? v.n : "", F.day ? dayL(F.day) : _("أي يوم", "any day"), kind === "time" ? tl(F.time) : kind === "turn" ? _("الدور ", "turn ") + d.turn : "", HOME() ? home ? _("في البيت", "at home") + (F.area ? ": " + F.area : "") : _("في المركز", "at the centre") : "", NOPR || !v ? "" : mt(v.pr)].filter(Boolean);
  return html + step(home ? _("بياناتك وعنوانك", "Your details and address") : _("بياناتك", "Your details"), `<form class="rep ckf" data-s="ckbook"><div class="two"><label class="fl">${_("اسم المريض", "Patient's name")}<input id="ckn" data-i="ckn" autocomplete="name" maxlength="80" value="${esc(F.name)}"></label><label class="fl">${_("موبايل (واتساب)", "Mobile (WhatsApp)")}<input id="ckph" data-i="ckph" type="tel" inputmode="tel" autocomplete="tel" dir="ltr" maxlength="20" placeholder="01012345678" value="${esc(F.phone)}"></label></div>${whereH(F)}<label class="fl">${_("ملاحظات", "Notes")} <small>${_("اختياري: حالة المريض، أو أي حاجة نعرفها قبل الزيارة", "Optional: the patient's condition, or anything we should know first")}</small><textarea id="ckno" data-i="ckno" maxlength="160" rows="2">${esc(F.note)}</textarea></label><input class="hpk" name="website" tabindex="-1" autocomplete="off" aria-hidden="true"><p class="sum">${sum.map(esc).join(" · ")}</p>${F.err ? `<p class="err" role="alert">${esc(F.err)}</p>` : ""}<button class="cta w" ${F.busy ? "disabled" : ""}>${F.busy ? _("لحظة...", "One moment...") : kind === "ask" ? _("ابعت طلب الحجز", "Send the request") : _("أكّد الحجز", "Confirm the booking")}</button></form>`);
}
/* Google's calendar: works on a phone without downloading a file */
const gcal = b => { if (!b.day) return ""; const d = b.day.replace(/-/g, ""), z = n => String(n).padStart(2, "0"); let dates = d + "/" + d; if (b.time) { const [h, mm] = b.time.split(":").map(Number), end = h * 60 + mm + 30; dates = `${d}T${z(h)}${z(mm)}00/${d}T${z(Math.floor(end / 60) % 24)}${z(end % 60)}00`; } return "https://calendar.google.com/calendar/render?action=TEMPLATE&ctz=Africa%2FCairo&text=" + encodeURIComponent(b.visit + " · " + _(SH.name)) + "&dates=" + dates + "&details=" + encodeURIComponent(_("رقم الحجز ", "Booking ") + b.no + (b.link ? "\n" + b.link : "")); };
const facts = (b, where) => `<dl class="facts"><div><dt>${svc(P(b.p)) ? _("القسم", "Section") : _("مع", "With")}</dt><dd>${esc(b.doctor)}${b.spec ? ` <small>${esc(b.spec)}</small>` : ""}</dd></div><div><dt>${_("الخدمة", "Service")}</dt><dd>${esc(b.visit)}${b.price != null ? ` · ${m(b.price)}` : ""}</dd></div><div><dt>${_("الميعاد", "When")}</dt><dd>${esc(whenT(b))}</dd></div>${where ? `<div><dt>${_("فين", "Where")}</dt><dd>${esc(where)}</dd></div>` : ""}<div><dt>${_("الاسم", "Name")}</dt><dd>${esc(b.name)}</dd></div></dl>`;
const doneH = (b, F) => {
  const where = F && HOME() ? (atHome(F) ? _("في البيت", "At home") + (F.area.trim() ? ": " + F.area.trim() : "") : _("في المركز", "At our centre")) : "";
  const ok = b.status === "ok", mine = _("رقم الحجز ", "Booking number ") + b.no + _("، الكود ", ", code ") + b.code + "\n" + b.visit + " · " + whenT(b) + (b.link ? "\n" + b.link : "");
  return `<div class="done ${ok ? "ok" : "wt"}"><span class="tick">${ico(ok ? "check" : "send")}</span><h2>${ok ? _("اتأكد حجزك", "Your visit is booked") : _("وصلنا طلب حجزك", "We got your request")}</h2><p>${ok ? (HOME() ? _("هنكلّمك قبل ما نوصل.", "We'll call you before we arrive.") : _("نشوفك في الميعاد.", "See you then.")) : _("هنكلّمك على رقمك نأكد الميعاد.", "We'll call you to confirm the time.")}</p>${facts(b, where)}<div class="key"><div><small>${_("رقم الحجز", "Number")}</small><b>${b.no}</b></div><div><small>${_("الكود", "Code")}</small><b dir="ltr">${esc(b.code)}</b></div></div><p class="mutp">${b.demo ? _("دي صفحة تجريبية: الحجز ده ماتسجّلش.", "This is a sample page: this booking wasn't saved.") : b.test ? _("حجز تجريبي من المعاينة.", "A test booking from the preview.") : _("احتفظ بالرقم والكود عشان تلغي أو تغيّر ميعادك من «حجزي».", "Keep the number and code to change or cancel it in “My booking”.")}</p><div class="dbtns">${ok && b.day ? `<a class="gho" href="${esc(gcal(b))}" target="_blank" rel="noopener">${cal()} ${_("أضف للتقويم", "Add to calendar")}</a>` : ""}<a class="gho" href="https://wa.me/?text=${encodeURIComponent(mine)}" target="_blank" rel="noopener">${ico("wa")} ${_("احفظه على واتساب", "Save it on WhatsApp")}</a>${b.demo ? "" : `<button type="button" class="gho" data-a="ckopen:${b.no}:${b.code}">${_("تفاصيل حجزي", "My booking")}</button>`}<button type="button" class="lk" data-a="ckagain">${_("احجز لحد تاني", "Book for someone else")}</button></div></div>`;
};
const keep = b => { if (b.demo) return; const l = ls.get("ck-bk", []).filter(x => x.no !== b.no); l.unshift({ no: b.no, code: b.code, doctor: b.doctor, day: b.day, time: b.time, turn: b.turn }); ls.set("ck-bk", l.slice(0, 8)); };
/* the note the clinic reads (its dashboard and its WhatsApp alert): where the visit is, then the patient's own words. In Arabic, for the clinic */
const noteOf = F => { const home = atHome(F), parts = []; if (HOME()) parts.push(home ? "زيارة في البيت، المنطقة: " + F.area.trim() + (F.addr.trim() ? "، العنوان: " + F.addr.trim().replace(/\s+/g, " ") : "") : "في المركز"); if (F.note.trim()) parts.push(F.note.trim()); return parts.join(" | ").slice(0, 400); };
const send = async f => {
  const p = P(S.ui.ck.pid), F = form(p), D = DAYS[p.id]; if (F.busy || !D || !D.days) return;
  const kind = kindOf(F, D); if (!kind) return;
  const bad = F.name.trim().length < 2 ? _("اكتب اسم المريض.", "Enter the patient's name.") : !/^(20|0020)?0?1[0125]\d{8}$/.test(norm(F.phone).replace(/\D/g, "")) ? _("اكتب رقم موبايل مصري صح.", "Enter a valid Egyptian mobile number.") : atHome(F) && F.area.trim().length < 2 ? _("اختار منطقتك أو اكتبها، عشان نعرف نوصلك.", "Choose or type your area, so we can reach you.") : "";
  if (bad) { F.err = bad; return paint(p); }
  F.busy = true; F.err = ""; paint(p);
  const j = await post({ do: "book", p: +p.id, v: F.v, day: F.day || "", time: kind === "time" ? F.time : "", period: kind === "ask" ? F.period : "", kind, name: F.name.trim(), phone: F.phone, note: noteOf(F), website: f.website.value });
  F.busy = false;
  if (j.ok && j.booking) { F.done = j.booking; keep(j.booking); ls.set("ck-me", { name: F.name, phone: F.phone, area: atHome(F) ? F.area.trim() : (ls.get("ck-me", {}).area || ""), addr: atHome(F) ? F.addr.trim() : (ls.get("ck-me", {}).addr || "") }); delete DAYS[p.id]; infoP = null; paint(p); HL("#ckb"); return; }
  F.err = why(j); if (["taken", "full", "changed", "closed_day"].includes(j.error)) { F.time = ""; loadDays(p, true); } paint(p);
};

/* ---- «حجزي»: the patient's own booking, found by its number and code ---- */
const bk = () => S.ui.bk || (S.ui.bk = { b: null, err: "", busy: false, mv: null });
const redraw = () => { if (S.view === "track") R(true); };
const find = async (no, code) => { const B = bk(); B.busy = true; B.err = ""; B.mv = null; redraw(); const j = await post({ do: "find", no: +no, code }); B.busy = false; if (j.booking) { B.b = j.booking; keep(j.booking); } else { B.b = null; B.err = why(j); } redraw(); };
const moveH = (b, mv) => {
  const D = mv.days; if (!D) return `<div class="wait"><i></i><i></i><i></i></div>`; if (D.err) return `<p class="err">${esc(D.err)}</p>`;
  const d = mv.day ? dayBy(D, mv.day) : null, ask = D.mode === "ask", needTime = !!d && D.mode === "time" && d.state === "open";
  const can = x => x.state !== "closed" && (ask || x.state === "open" || D.request);
  return `<div class="mv"><h3>${_("اختار الميعاد الجديد", "Choose the new time")}</h3>${strip(D, mv.day, "ckmd", can, false)}${needTime ? slots(d, mv.time, "ckmt") : ""}${d && d.state !== "open" && !ask ? `<p class="hint">${_("هنعرف إنك عايز اليوم ده، وهنكلّمك.", "We'll note you want that day, and call you.")}</p>` : ""}${d && D.mode === "turn" && d.state === "open" ? `<p class="hint">${_("هتاخد الدور رقم ", "You'll get turn ")}${d.turn}</p>` : ""}${mv.err ? `<p class="err" role="alert">${esc(mv.err)}</p>` : ""}<div class="dbtns"><button type="button" class="cta" data-a="ckmgo" ${!d || needTime && !mv.time || mv.busy ? "disabled" : ""}>${_("أكّد التغيير", "Confirm the change")}</button><button type="button" class="lk" data-a="ckmx">${_("رجوع", "Back")}</button></div></div>`;
};
const bookingH = () => {
  const B = bk(), b = B.b; if (!b) return "";
  const cls = b.status === "ok" || b.status === "done" ? "ok" : b.status === "new" ? "wt" : "no";
  return `<article class="bkc"><header><div><small>${_("حجز رقم", "Booking")} ${b.no}</small><h2>${esc(b.visit)}</h2></div><em class="st-${cls}">${esc(b.status === "ok" ? _("متأكد", "Confirmed") : b.status === "new" ? _("مستني التأكيد", "Waiting to be confirmed") : b.status === "done" ? _("تمت الزيارة", "Done") : b.status === "noshow" ? _("ماتمتش", "Missed") : _("اتلغى", "Cancelled"))}</em></header>${facts(b)}${B.err ? `<p class="err" role="alert">${esc(B.err)}</p>` : ""}${B.mv ? moveH(b, B.mv) : b.canChange ? `<div class="dbtns"><button type="button" class="cta" data-a="ckmv">${cal()} ${_("غيّر الميعاد", "Change the time")}</button><button type="button" class="gho ckred" data-a="ckx">${_("الغي الحجز", "Cancel it")}</button>${b.status === "ok" && b.day ? `<a class="lk" href="${esc(gcal(b))}" target="_blank" rel="noopener">${_("أضف للتقويم", "Add to calendar")}</a>` : ""}</div>` : b.why ? `<p class="hint">${esc(b.why)}</p>` : ""}${reach()}</article>`;
};
const trackV = () => {
  const B = bk(), w = S.ui.want; if (w) { delete S.ui.want; B.busy = true; setTimeout(() => find(w.no, w.code), 0); }
  const saved = ls.get("ck-bk", []).filter(x => !B.b || x.no !== B.b.no);
  return `<div class="cw myb"><header class="myh">${art("home", "big")}<h1>${_("حجزي", "My booking")}</h1></header>${B.busy ? `<div class="wait"><i></i><i></i><i></i></div>` : bookingH()}${saved.length ? `<section><h3>${_("حجوزات من الموبايل ده", "Bookings made on this phone")}</h3><div class="saved">${saved.map(x => `<button type="button" data-a="ckopen:${x.no}:${x.code}"><span><b>${esc(x.doctor)}</b><small>${esc(whenT(x))}</small></span><i>${x.no}</i></button>`).join("")}</div></section>` : ""}<section class="fnd"><h3>${B.b ? _("دوّر على حجز تاني", "Find another booking") : _("اكتب رقم الحجز والكود", "Enter the booking number and code")}</h3><form class="rep" data-s="ckfind"><div class="two"><label class="fl">${_("رقم الحجز", "Number")}<input id="ckfn" inputmode="numeric" dir="ltr" maxlength="8"></label><label class="fl">${_("الكود", "Code")}<input id="ckfc" class="up" dir="ltr" maxlength="6" autocapitalize="characters" autocomplete="off"></label></div>${!B.b && B.err ? `<p class="err" role="alert">${esc(B.err)}</p>` : ""}<button class="cta w">${_("اعرض الحجز", "Show it")}</button></form></section></div>`;
};

/* ---- the pieces of the pages ---- */
const nextT = p => {
  if (!INFO) return `<span class="nx sk"></span>`; const i = INFO.by[p.id];
  if (!i || i.mode === "ask") return `<span class="nx rq">${ico("send")} ${_("بطلب حجز", "By request")}</span>`;
  if (!i.nd) return `<span class="nx rq">${_("مفيش ميعاد فاضي قريب", "No free time soon")}</span>`;
  const days = Math.round((new Date(i.nd + "T12:00:00") - new Date(INFO.today + "T12:00:00")) / 864e5), d = days === 0 ? _("النهارده", "today") : days === 1 ? _("بكرة", "tomorrow") : dayF(i.nd, { weekday: "short", day: "numeric", month: "short" });
  return `<span class="nx">${ico("clock")} ${_("أقرب ميعاد: ", "Next: ")}<b>${esc(d)} ${i.nt ? tl(i.nt) : ""}</b></span>`;
};
/* the cards in the order the clinic added them (the engine lists the newest first) */
const docs = k => (k ? inCat(k) : t.P).slice().sort((a, b) => (+a.id || 0) - (+b.id || 0));
const from = p => { const l = visits(p); return NOPR ? "" : l.length > 1 ? `<span class="pz"><small>${_("من", "from")}</small> ${m(Math.min(...l.map(v => v.pr)))}</span>` : `<span class="pz">${m(l[0].pr)}</span>`; };
/* a service: its icon, its name and a short menu of what's inside; a person: the face, the title, the specialty */
const scard = p => { const l = visits(p), show = l.slice(0, 3); return `<article class="scd" data-p="${p.id}" data-k="${kindOfP(p)}"><a class="scdh" ${lnk(p)}>${face(p)}<span class="scdt"><b>${pn(p)}</b>${xT(p, "title") ? `<small>${esc(xT(p, "title"))}</small>` : specOf(p) ? `<small>${esc(specOf(p))}</small>` : ""}</span></a>${l.length > 1 || !NOPR ? `<ul class="menu">${show.map(v => `<li><span>${esc(v.n)}</span><i></i>${NOPR ? "" : m(v.pr)}</li>`).join("")}${l.length > 3 ? `<li class="more"><a ${lnk(p)} tabindex="-1">${_(`+ ${l.length - 3} كمان`, `+ ${l.length - 3} more`)}</a></li>` : ""}</ul>` : ""}<div class="scdf">${nextT(p)}<a class="cta" ${lnk(p)} tabindex="-1">${cal()} ${_("احجز", "Book")}</a></div></article>`; };
const pcard = p => `<article class="pc" data-p="${p.id}"><a class="pch" ${lnk(p)}>${face(p)}<b>${pn(p)}</b>${xT(p, "title") ? `<small>${esc(xT(p, "title"))}</small>` : ""}${specOf(p) ? `<em>${esc(specOf(p))}</em>` : ""}</a><div class="pcf">${from(p)}${nextT(p)}</div><a class="gho w" ${lnk(p)} tabindex="-1">${cal()} ${_("احجز زيارة", "Book a visit")}</a></article>`;
const grid = l => `<div class="scds ${l.length < 3 ? "few" : ""}">${l.map(p => svc(p) ? scard(p) : pcard(p)).join("")}</div>`;
const facts0 = () => { const c = SH.contact, hrs = opt("hours", null) || (c.hours ? [c.hours, c.hours] : null), ad = SH.legal.address || c.address; return `<ul class="cfx">${hrs ? `<li>${ico("clock")}<span>${E(hrs)}</span></li>` : ""}${ad ? `<li>${ico("pin")}<span>${esc(ad)}</span></li>` : ""}${c.phone ? `<li>${ico("phone")}<a href="tel:${esc(c.phone)}" dir="ltr">${esc(c.phone)}</a></li>` : ""}</ul>`; };
/* no cover picture: a drawn home with a heart in its window, a path to the door and a nurse's bag (never a stock face) */
const house = () => `<div class="hvis" aria-hidden="true"><svg viewBox="0 0 420 360"><path class="hb" d="M58 92C96 30 196 16 262 34s132 64 128 152-62 142-150 150S48 318 30 236 20 154 58 92Z"/><circle class="hs" cx="334" cy="74" r="30"/><path class="hp" d="M120 336c30-30 70-36 92-62"/><g class="hh"><path class="hw" d="M118 186 214 114l96 72v104H118Z"/><path class="hr" d="M100 196 214 108l114 88" /><rect class="hd" x="190" y="226" width="48" height="64" rx="24"/><circle class="hk" cx="226" cy="260" r="3.5"/><rect class="hwn" x="138" y="208" width="40" height="38" rx="12"/><path class="hrt" d="M268 246s-17-10-17-21.5a8.6 8.6 0 0 1 17-3.6 8.6 8.6 0 0 1 17 3.6C285 236 268 246 268 246Z"/><rect class="hc" x="262" y="122" width="22" height="34" rx="4"/></g><g class="hbag"><rect x="296" y="262" width="78" height="58" rx="14"/><path d="M318 262v-9a7 7 0 0 1 7-7h20a7 7 0 0 1 7 7v9"/><path class="x" d="M335 278v26M322 291h26"/></g><g class="hl"><path d="M70 318c-4-30 8-52 26-64-2 26-10 46-26 64Z"/><path d="M78 318c10-24 30-34 52-34-12 18-30 30-52 34Z"/></g><g class="ht1"><circle cx="70" cy="140" r="30"/>${ART.inj.replace(/rotate\(45 24 24\)/, "translate(46 116) rotate(45 24 24)")}</g><g class="ht2"><circle cx="356" cy="184" r="26"/><path class="k" d="M356 170v14l9 6"/></g></svg></div>`;
const TRUST = ["تمريض مرخّص ومدرّب | أدوات معقّمة بتتفتح قدامك | بنوصل في ميعادنا", "Licensed, trained nurses | Sterile tools opened in front of you | We arrive on time"];
const trust = () => { const v = (LK().opts || {})["sanad.trust"], l = (v == null ? _(TRUST) : Array.isArray(v) ? _(v) : String(v || "")).split("|").map(x => x.trim()).filter(Boolean).slice(0, 5); if (h24()) l.unshift(_("شغالين 24 ساعة، كل يوم", "Open 24 hours, every day")); const I = [ico("shield"), sparkI(), ico("clock"), homeI(), ico("check")]; return l.length ? `<section class="cw trs" aria-label="${_("ليه تختارنا", "Why us")}"><ul>${l.map((x, i) => `<li>${h24() && i === 0 ? ico("clock") : I[(h24() ? i - 1 : i) % I.length]}<span>${esc(x)}</span></li>`).join("")}</ul></section>` : ""; };
/* «اختار الخدمة»: the first screen's quick picker, one drawn token for each service (or each person, when there are no services) */
const picker = () => { const all = docs(), l = (anySvc() ? all.filter(svc) : all).slice(0, 6); if (!l.length) return ""; const one = t.P.length === 1; return `<div class="pick"><p id="pkl">${_("اختار الخدمة", "Choose the service")}</p><div class="pkl" role="list" aria-labelledby="pkl">${l.map((p, i) => `<a role="listitem" style="--d:${i}" ${one ? `href="#ckb" data-a="ckgo"` : lnk(p)}>${svc(p) || !p.im[0] ? `<span class="tok">${art(svc(p) ? kindOfP(p) : "nurse")}</span>` : face(p)}<b>${pn(p)}</b></a>`).join("")}${all.length > l.length || anySvc() && all.some(p => !svc(p)) ? `<a role="listitem" style="--d:${l.length}" class="all" href="${url("list", "all")}" data-a="go:list:all"><span class="tok">${ico("grid")}</span><b>${_("الكل", "All")}</b></a>` : ""}</div></div>`; };
const hero = () => {
  const h = LK().hero || {}, ti = has2(h.title) ? E(h.title) : HOME() ? E(["رعاية في بيتك، بإيد بتطمّنك", "Care at home, from hands you can trust"]) : E(SH.name), tx = has2(h.text) ? E(h.text) : E(HOME() ? ["اختار الخدمة واليوم، وإحنا نوصلك لحد البيت.", "Pick the service and the day, and we come to your door."] : ["احجز في دقيقة: اختار الخدمة واليوم اللي يناسبك.", "Book in a minute: pick the service and the day that suits you."]);
  const A = areas();
  return `<section class="shero"><div class="cw sh0"><div class="peb"><div class="st0"><h1>${ti}</h1><p class="lead">${tx}</p>${picker()}<div class="cbtns"><button type="button" class="cta" data-a="ckgo">${cal()} ${E(has2(h.btn) && h.btn[0] !== "اتفرّج على المنتجات" ? h.btn : ["احجز زيارة", "Book a visit"])}</button>${SH.contact.wa ? `<a class="gho" href="${esc(wa(""))}" target="_blank" rel="noopener">${ico("wa")} ${_("كلّمنا واتساب", "WhatsApp us")}</a>` : ""}</div>${HOME() && A.length ? `<p class="reachl">${ico("pin")}<span>${_("بنوصل لـ ", "We come to ")}${esc(A.slice(0, 4).join(_("، ", ", ")))}${A.length > 4 ? `<a href="#ars" data-a="ckars">${_(` و${A.length - 4} كمان`, ` and ${A.length - 4} more`)}</a>` : ""}</span></p>` : ""}</div>${h.img ? `<div class="cim">${pict(h)}</div>` : house()}</div></div></section>`;
};
const specSec = () => { const l = specs(); return l.length > 1 ? `<section class="cw csec"><header class="sh"><h2>${_("الأقسام", "Departments")}</h2></header><div class="sps">${l.map(k => `<a href="${url("list", k.id)}" data-a="go:list:${k.id}"><span class="tok sm">${k.im ? im(k.im, "") : art(kindOfCat(k))}</span><span><b>${E(k.n)}</b><small>${inN(inCat(k.id))}</small></span>${ico("next", "fl")}</a>`).join("")}</div></section>` : ""; };
const profile = p => `<header class="prof ${svc(p) ? "isv" : "ppl"}">${face(p, "big")}<div><h1>${pn(p)}</h1>${xT(p, "title") ? `<p class="ti">${esc(xT(p, "title"))}</p>` : ""}${specOf(p) ? `<a class="chip" href="${url("list", p.c)}" data-a="go:list:${p.c}">${esc(specOf(p))}</a>` : ""}</div></header>${NOPR && visits(p).length < 2 ? "" : `<section class="pmenu"><h2>${svc(p) ? _("الخدمات وأسعارها", "Services and prices") : NOPR ? _("أنواع الزيارة", "Kinds of visit") : _("أنواع الزيارة وأسعارها", "Visits and prices")}</h2><ul class="menu big">${visits(p).map(v => `<li><span>${esc(v.n)}</span><i></i>${NOPR ? "" : m(v.pr)}</li>`).join("")}</ul></section>`}`;
const stepsSec = () => !opt("steps", true) ? "" : `<section class="cw csec"><header class="sh"><h2>${_("إزاي تحجز؟", "How to book")}</h2></header><ol class="how">${[["اختار الخدمة", "Choose the service", "من أول الصفحة أو من الأقسام، أو اسأل المساعد.", "From the top of the page or the departments, or ask the assistant."], ["حدد اليوم والميعاد", "Pick the day and time", "ولو مفيش ميعاد يناسبك ابعت طلب حجز.", "If no time suits you, send a request."], HOME() ? ["نوصلك لحد البيت", "We come to you", "اكتب منطقتك وعنوانك، وخد رقم الحجز تغيّر أو تلغي بيه من «حجزي».", "Add your area and address, and keep the booking number to change or cancel in “My booking”."] : ["خد رقم الحجز", "Get your booking number", "بيه تلغي أو تغيّر ميعادك من «حجزي».", "With it you can change or cancel in “My booking”."]].map((x, i) => `<li><i>${i + 1}</i><b>${_(x[0], x[1])}</b><p>${_(x[2], x[3])}</p></li>`).join("")}</ol></section>`;
const emerg = () => `<p class="emg">${ico("shield")}<span>${E(opt("emerg", ["في الحالات الطارئة اتصل بالإسعاف 123 أو روح أقرب طوارئ.", "In an emergency call an ambulance on 123 or go to the nearest ER."]))}</span></p>`;
/* «بنوصل لحد عندك»: the areas the owner covers, as stops on a drawn road */
const areasSec = () => { const A = areas(); if (!HOME() || !A.length) return ""; return `<section class="cw csec" id="ars"><div class="ars"><div class="art0" aria-hidden="true"><svg viewBox="0 0 220 160"><path class="rd" d="M10 140C60 140 50 70 110 70s50-56 100-56"/><circle class="st1" cx="10" cy="140" r="8"/><circle class="st1" cx="110" cy="70" r="8"/><path class="pin" d="M210 2c-10 0-17 7-17 16 0 12 17 28 17 28s17-16 17-28c0-9-7-16-17-16Z"/><circle class="pd" cx="210" cy="18" r="5"/></svg></div><div><h2>${_("بنوصل لحد عندك", "We come to you")}</h2><p class="mutp">${_("الزيارة بتوصلك البيت في المناطق دي:", "Home visits reach these areas:")}</p><ul class="arl">${A.map(a => `<li>${ico("pin")}${esc(a)}</li>`).join("")}</ul>${SH.contact.wa ? `<p class="mutp">${_("منطقتك مش هنا؟", "Not on the list?")} <a class="lk" href="${esc(wa(_("منطقتي مش في القايمة، بتوصلوا لـ ...؟", "My area isn't listed: do you come to ...?")))}" target="_blank" rel="noopener">${_("اسألنا على واتساب", "Ask us on WhatsApp")}</a></p>` : ""}</div></div></section>`; };
const visitSec = () => {
  const br = SH.branches || [];
  return `<section class="cw csec"><div class="vis"><div><header class="sh"><h2>${_("المواعيد والتواصل", "Hours and contact")}</h2></header>${facts0()}${br.map(b => `<div class="br"><b>${esc(b.n)}</b>${b.ad ? `<p>${ico("pin")} ${esc(b.ad)}</p>` : ""}${b.hours ? `<p>${ico("clock")} ${esc(b.hours)}</p>` : ""}${b.map ? `<a class="lk" href="${esc(b.map)}" target="_blank" rel="noopener nofollow">${_("افتح الخريطة", "Open the map")}</a>` : ""}</div>`).join("")}</div><div class="vw">${reach()}${emerg()}</div></div></section>`;
};
const boxFor = p => { form(p); loadDays(p); pick(p); return `<section id="ckb" class="bk">${bookH(p)}</section>`; };
const teamSec = () => {
  const l = docs(); if (!l.length) return `<section class="cw csec" id="cdocs"><p class="mutp">${_("الخدمات هتظهر هنا قريب.", "Our services will appear here soon.")}</p>${reach()}</section>`;
  if (l.length === 1) { need(l[0]); return `<section class="cw csec solo" id="cdocs"><div>${profile(l[0])}<div class="about">${descr(l[0])}</div></div>${boxFor(l[0])}</section>`; }
  const s = l.filter(svc), d = l.filter(p => !svc(p)), all = n => `<a class="lk" href="${url("list", "all")}" data-a="go:list:all">${_(`شوف الكل (${n})`, `See all (${n})`)}</a>`;
  return `${s.length ? `<section class="cw csec" id="cdocs"><header class="sh"><h2>${_("خدماتنا", "Our services")}</h2>${s.length > 9 ? all(s.length) : ""}</header>${grid(s.slice(0, 9))}</section>` : ""}${d.length ? `<section class="cw csec ${s.length ? "team" : ""}" ${s.length ? "" : 'id="cdocs"'}><header class="sh"><h2>${anySvc() ? _("فريق التمريض", "Our nurses") : _("فريقنا", "Our team")}</h2>${d.length > 8 ? all(d.length) : ""}</header>${grid(d.slice(0, 8))}</section>` : ""}`;
};
/* on a phone: the booking is one press away */
const bar = () => S.view === "track" || !t.P.length ? "" : `<div class="cbar"><button type="button" class="cta" data-a="ckgo">${cal()} ${_("احجز زيارة", "Book a visit")}</button>${SH.contact.phone ? `<a class="ic" href="tel:${esc(SH.contact.phone)}" aria-label="${_("اتصل", "Call")}">${ico("phone")}</a>` : ""}${SH.contact.wa ? `<a class="ic" href="${esc(wa(""))}" target="_blank" rel="noopener" aria-label="${_("واتساب", "WhatsApp")}">${ico("wa")}</a>` : ""}</div>`;
const F0 = () => S.ui.ck && P(S.ui.ck.pid);

Object.assign(t, {
  init() { const q = /^(\d{1,8})-([A-Za-z0-9]{6})$/.exec(new URLSearchParams(location.search).get("b") || ""); if (q) { S.ui.want = { no: q[1], code: q[2] }; history.replaceState(history.state, "", BOOT.pre + "/track"); } loadInfo(); },
  hd: () => `<header class="chd"><div class="cw h0">${S.view !== "home" ? hb.back() : ""}${brand("cwm")}<nav class="cnv">${t.P.length > 1 ? `<a href="${url("list", "all")}" data-a="go:list:all" class="${S.view === "list" && !CATS[S.arg] ? "on" : ""}">${teamN()}</a>` : ""}${specs().length > 1 ? specs().slice(0, 4).map(k => `<a href="${url("list", k.id)}" data-a="go:list:${k.id}" class="${S.view === "list" && S.arg === k.id ? "on" : ""}">${E(k.n)}</a>`).join("") : ""}</nav><div class="hr">${hb.lang()}${hb.theme()}<a class="mybk" href="${url("track")}" data-a="go:track">${cal()}<span>${_("حجزي", "My booking")}</span></a></div></div></header>`,
  home: () => `${hero()}${trust()}${specSec()}${teamSec()}${areasSec()}${stepsSec()}${visitSec()}`,
  list: a => { const k = CATS[a], l = docs(k && k.id); return `<section class="cw csec lst">${k ? crumbs(null, k) : ""}<header class="sh lh">${k ? `<span class="tok sm">${k.im ? im(k.im, "") : art(kindOfCat(k))}</span>` : ""}<h1>${k ? E(k.n) : teamN()}</h1></header>${k && k.d && has2(k.d) ? `<p class="mutp">${E(k.d)}</p>` : ""}${!k && specs().length > 1 ? `<div class="chips">${specs().map(s => `<a class="chip" href="${url("list", s.id)}" data-a="go:list:${s.id}">${E(s.n)}</a>`).join("")}</div>` : ""}${l.length ? grid(l) : `<p class="mutp">${_("مفيش حاجة هنا دلوقتي.", "Nothing here right now.")}</p>`}</section>${areasSec()}${visitSec()}`; },
  pdp: p => `<div class="cw dpg"><div class="pside">${profile(p)}</div>${boxFor(p)}<div class="about">${descr(p)}${emerg()}</div></div>`,
  views: {
    cart: () => t.home(),
    track: trackV,
    fav: () => t.home(),
    "404": () => NF(),
  },
  ft0: () => {
    const c = SH.contact, so = SH.social, lg = SH.legal, pages = SH.pages.filter(x => x.f), about = LK().footer && LK().footer.about;
    const soc = [["fb", "Facebook"], ["ig", "Instagram"], ["tt", "TikTok"], ["yt", "YouTube"], ["th", "Threads"]].filter(x => so[x[0]]);
    return `<footer class="cft"><div class="cw fg"><div><h4>${E(SH.name)}</h4>${about && has2(about) ? `<p>${E(about)}</p>` : ""}${soc.length ? `<p class="soc">${soc.map(x => `<a href="${esc(so[x[0]])}" target="_blank" rel="noopener">${ico("s" + x[0])}${x[1]}</a>`).join("")}</p>` : ""}</div><div><h4>${_("روابط", "Links")}</h4><ul><li><a href="${url("home")}" data-a="go:home">${_("الرئيسية", "Home")}</a></li>${t.P.length > 1 ? `<li><a href="${url("list", "all")}" data-a="go:list:all">${teamN()}</a></li>` : ""}<li><a href="${url("track")}" data-a="go:track">${_("حجزي", "My booking")}</a></li>${pages.map(x => `<li><a href="${url("page", x.s)}" data-a="go:page:${x.s}">${E(x.t)}</a></li>`).join("")}</ul></div><div><h4>${_("كلّمنا", "Contact")}</h4><ul>${c.phone ? `<li><a href="tel:${esc(c.phone)}" dir="ltr">${esc(c.phone)}</a></li>` : ""}${c.wa ? `<li><a href="${esc(wa(""))}" target="_blank" rel="noopener">${_("واتساب", "WhatsApp")}</a></li>` : ""}${c.email ? `<li><a href="mailto:${esc(c.email)}" dir="ltr">${esc(c.email)}</a></li>` : ""}${c.address ? `<li>${esc(c.address)}</li>` : ""}${c.hours ? `<li>${esc(c.hours)}</li>` : ""}</ul></div></div><p class="cw leg">${lg.seller ? `${esc(lg.seller)}${lg.address ? "، " + esc(lg.address) : ""}${lg.phone ? " · " + esc(lg.phone) : ""}<br>` : ""}<span>${_("صفحة على", "A page on")} <a href="https://sellystore.online" target="_blank" rel="noopener">SellyStore</a></span></p></footer>${bar()}`;
  },
  nf: () => NF(),
  after: v => { if (v === "home" || v === "list") loadInfo(); if (v === "p" && P(S.arg)) need(P(S.arg)); },
  inp: { ckn: v => { const p = F0(); if (p) form(p).name = v; }, ckph: v => { const p = F0(); if (p) form(p).phone = v; }, ckno: v => { const p = F0(); if (p) form(p).note = v; }, ckar: v => { const p = F0(); if (p) form(p).area = v; }, ckad: v => { const p = F0(); if (p) form(p).addr = v; } },
  sub: {
    ckbook: f => send(f),
    ckfind: () => { const no = norm(document.getElementById("ckfn").value).replace(/\D/g, ""), code = document.getElementById("ckfc").value.toUpperCase().replace(/[^A-Z0-9]/g, ""); if (!no || code.length !== 6) { bk().b = null; bk().err = _("اكتب رقم الحجز والكود (6 حروف وأرقام).", "Enter the number and the 6-character code."); redraw(); return; } find(no, code); }
  },
  act: {
    ckgo: () => { if (S.view === "p" || S.view === "home" && t.P.length === 1) return HL("#ckb"); if (S.view !== "home") A.go("home"); HL("#cdocs"); },
    ckars: () => HL("#ars"),
    ckv: v => { const p = F0(); form(p).v = +v; paint(p); },
    ckd: d => { const p = F0(), F = form(p); F.day = d === "any" ? "" : d; F.time = ""; F.err = ""; paint(p); },
    ckt: v => { const p = F0(), F = form(p); F.time = v.slice(0, 2) + ":" + v.slice(2); F.err = ""; paint(p); },
    ckp: v => { const p = F0(); form(p).period = v || ""; paint(p); },
    ckw: v => { const p = F0(), F = form(p); F.where = v === "in" ? "in" : "home"; F.err = ""; paint(p); },
    cka: v => { const p = F0(), F = form(p), A = areas(); if (v === "x") { F.other = true; if (A.includes(F.area)) F.area = ""; } else { F.other = false; F.area = A[+v] || ""; } F.err = ""; paint(p); if (v === "x") setTimeout(() => { const e = document.getElementById("ckar"); if (e) e.focus(); }, 0); },
    ckask: on => { const p = F0(), F = form(p); F.ask = on === "1"; F.time = ""; F.err = ""; F.day = F.ask ? F.day || "" : null; pick(p); paint(p); },
    ckredo: () => { const p = F0(); delete DAYS[p.id]; loadDays(p); paint(p); },
    ckagain: () => { const p = F0(); S.ui.ck = null; form(p).name = ""; loadDays(p); pick(p); paint(p); },
    ckopen: (no, code) => { S.ui.want = { no, code }; if (S.view === "track") R(true); else A.go("track"); },
    ckmv: () => { const B = bk(); B.err = ""; const mv = B.mv = { day: "", time: "", err: "", days: null }; R(true); post({ do: "days", p: B.b.p, no: B.b.no, code: B.b.code }).then(j => { if (B.mv !== mv) return; mv.days = j.days ? j : { err: why(j) }; redraw(); }); },
    ckmx: () => { bk().mv = null; R(true); },
    ckmd: d => { const mv = bk().mv; mv.day = d; mv.time = ""; mv.err = ""; R(true); },
    ckmt: v => { const mv = bk().mv; mv.time = v.slice(0, 2) + ":" + v.slice(2); mv.err = ""; R(true); },
    ckmgo: async () => { const B = bk(), mv = B.mv; if (!mv || mv.busy) return; mv.busy = true; R(true); const j = await post({ do: "move", no: B.b.no, code: B.b.code, day: mv.day, time: mv.time }); mv.busy = false; if (j.booking) { B.b = j.booking; B.mv = null; keep(j.booking); infoP = null; delete DAYS[j.booking.p]; toast(_("اتغيّر الميعاد", "The time was changed")); } else mv.err = why(j); redraw(); },
    ckx: () => sheet(() => `<div class="in ckx"><p>${_("متأكد إنك عايز تلغي الحجز؟", "Cancel this booking?")}</p><button type="button" class="cta w ckred" data-a="ckxx">${_("أيوه، الغي الحجز", "Yes, cancel it")}</button><button type="button" class="gho w" data-a="close">${_("لأ، سيبه", "No, keep it")}</button></div>`, "mid", ["إلغاء الحجز", "Cancel booking"]),
    ckxx: async () => { closeS(); const B = bk(), j = await post({ do: "cancel", no: B.b.no, code: B.b.code }); if (j.booking) { B.b = j.booking; B.err = ""; infoP = null; delete DAYS[j.booking.p]; toast(_("اتلغى الحجز", "Booking cancelled")); } else B.err = why(j); redraw(); }
  }
});
})();
