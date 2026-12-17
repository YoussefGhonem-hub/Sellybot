/* «العيادة» (the id stays meaad): a clinic's page, one doctor or a centre with specialties. Doctors (the clinic's products: photo,
   specialty, visit types with their prices), and a visit booked by a time or a turn, or asked for when there is nothing to pick
   (ShopBooking.cs, /_a/book). No cart and no order anywhere (the engine's SH.cat.clinic), and nothing here says «متجر»: it is a clinic.
   A clinic with one doctor books from its home page; with more, each doctor has a page. «حجزي» (/track) opens a booking by its number
   and code to move or cancel it. */
(() => {
const SH = BOOT.shop;
const NF = () => `<div class="cw csec nf"><h1>${_("الصفحة دي مش موجودة", "This page isn't here")}</h1><p class="mutp">${_("يمكن اللينك اتغيّر.", "The link may have changed.")}</p><button type="button" class="cta" data-a="go:home">${_("الصفحة الرئيسية", "Home")}</button></div>`;
const t = T.meaad = {
  id: "meaad",
  f: "family=Alexandria:wght@500;600;700&family=IBM+Plex+Sans+Arabic:wght@400;500;600;700&family=Manrope:wght@500;600;700;800",
  fd: ["'Alexandria',sans-serif", "'Manrope',sans-serif"], ft: ["'IBM Plex Sans Arabic',Tahoma,sans-serif", "'Manrope',Arial,sans-serif"],
  tk: { light: { bg: "#f5f9fa", fg: "#10292f", mut: "#546d74", line: "#dde9ec", line2: "#b6ccd2", card: "#ffffff", ac: "#0e7c86", hi: "#e2673c", r: "12px", rl: "22px", rb: "14px" }, dark: { bg: "#0d1619", fg: "#e7f1f3", mut: "#94abb1", line: "#1e3137", line2: "#36525a", card: "#131f24", ac: "#4cc4cd", hi: "#ff9b72", r: "12px", rl: "22px", rb: "14px" } },
  sw: ["#0e7c86", "#2461a8", "#5a4ab5", "#1f7a50"]
};
const LK = () => BOOT.look, has2 = v => !!(v && (Array.isArray(v) ? v[0] || v[1] : v));
const opt = (k, d) => { const v = (LK().opts || {})["meaad." + k]; return v == null || v === "" || (Array.isArray(v) && !has2(v)) ? d : v; };
const svg = d => `<svg class="i" viewBox="0 0 24 24" aria-hidden="true">${d}</svg>`;
const cal = () => svg(`<rect x="3.5" y="5" width="17" height="15.5" rx="3"/><path d="M3.5 10h17M8 3v4M16 3v4"/>`);
const ste = () => svg(`<path d="M5.5 3.5v5a4.5 4.5 0 0 0 9 0v-5M10 13v2.5a4.5 4.5 0 0 0 9 0V13"/><circle cx="19" cy="10.8" r="2.2"/>`);

/* ---- the words about a doctor ---- */
const xT = (p, k) => { const v = p.x && p.x[k]; return Array.isArray(v) ? (has2(v) ? _(v) : "") : v ? String(v) : ""; };
const specOf = p => CATS[p.c] ? _(CATS[p.c].n) : "";
const specs = () => t.cats.filter(k => inCat(k.id).length);
/* a card can be a service of the centre (cupping, lab tests, nursing: x.svc), not a person: its visits are then the services inside it */
const svc = p => !!(p && p.x && p.x.svc);
const anySvc = () => t.P.some(svc), allSvc = () => t.P.length > 0 && t.P.every(svc);
const teamN = () => allSvc() ? _("الخدمات", "Services") : anySvc() ? _("كل الخدمات", "All services") : _("الدكاترة", "Doctors");
const svcN = n => n === 1 ? _("خدمة واحدة", "1 service") : n === 2 ? _("خدمتين", "2 services") : n > 10 ? _(`${n} خدمة`, `${n} services`) : _(`${n} خدمات`, `${n} services`);
const docN = n => n === 1 ? _("دكتور واحد", "1 doctor") : n === 2 ? _("دكتورين", "2 doctors") : _(`${n} دكاترة`, `${n} doctors`);
const inN = l => { const s = l.filter(svc), d = l.length - s.length; return [s.length ? svcN(s.reduce((a, p) => a + visits(p).length, 0)) : "", d ? docN(d) : ""].filter(Boolean).join(_(" و", " and ")); };
const visits = p => p.o.length ? p.vs.filter(v => v.can).map(v => ({ id: v.id, n: valN(p, 0, v.vals[0]), pr: v.pr })) : [{ id: p.vs[0] ? p.vs[0].id : 0, n: _("كشف", "Visit"), pr: p.pr }];
const initials = p => pnt(p).replace(/^\s*(أ\s*\.\s*د\s*[./]?|د\s*[./]|دكتورة?\s|Prof\.?|Dr\.?)\s*/i, "").split(/\s+/).slice(0, 2).map(w => w.slice(0, 1)).join(" ");
const ava = (p, cls) => p.im[0] ? `<span class="cav ${cls || ""}">${im(p.im[0], pnt(p), "", cls === "big" ? "240px" : "140px")}</span>` : `<span class="cav no ${cls || ""}" aria-hidden="true">${esc(initials(p))}</span>`;
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;

/* ---- the server ---- */
const post = async body => {
  try { const r = await fetch(au("/_a/book"), { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) }); const j = await r.json(); if (!r.ok && !j.error) j.error = "net"; return j; }
  catch (e) { return { error: "net" }; }
};
const EN = { doctor: "This doctor can't be booked right now.", name: "Enter your name.", phone: "Enter a valid Egyptian mobile number.", day: "Choose a day.", closed_day: "The clinic is closed that day.", time: "Choose a time.", changed: "The doctor's hours have changed. Choose again.", taken: "That time has just been taken. Choose another.", full: "No turns left that day.", no_request: "No free times that day. Please call the clinic.", duplicate: "You already have a booking with this name and number. Open “My booking” to change it.", too_many: "Too many tries. Wait a while or call the clinic.", busy: "The clinic is busy. Try again in a few seconds.", closed: "Booking is closed right now.", demo: "This is a sample clinic: no bookings are kept.", not_found: "No booking with that number and code.", net: "The connection dropped. Try again." };
const why = j => (S.lang === "en" ? EN[j.error] : "") || j.message || (S.lang === "en" ? EN.net : "النت قطع. جرّب تاني.");
let INFO = null, infoP = null;
const loadInfo = () => infoP || (infoP = post({ do: "info" }).then(j => { if (!j.docs) { infoP = null; return; } INFO = j; INFO.by = {}; j.docs.forEach(d => INFO.by[d.id] = d); if (["home", "list"].includes(S.view) && !S.ui.ck) R(true); }));
const DAYS = {};
const loadDays = (p, again) => {
  const had = DAYS[p.id]; if (had && !again) return;
  DAYS[p.id] = had && had.days ? had : { wait: 1 };
  post({ do: "days", p: +p.id }).then(j => { DAYS[p.id] = j.days ? j : { err: why(j) }; pick(p); paint(p); });
};

/* ---- dates and times ---- */
const dayF = (d, o) => new Date(d + "T12:00:00").toLocaleDateString(S.lang === "en" ? "en-GB" : "ar-EG-u-nu-latn", o);
const dayL = d => dayF(d, { weekday: "long", day: "numeric", month: "long" });
const tl = hm => { const [h, mm] = hm.split(":").map(Number); return (h % 12 || 12) + (mm ? ":" + String(mm).padStart(2, "0") : "") + " " + (h % 24 < 12 ? _("ص", "AM") : _("م", "PM")); };
const whenT = b => (b.day ? dayL(b.day) : _("أي يوم", "Any day")) + (b.time ? _("، الساعة ", ", at ") + tl(b.time) : "") + (b.turn ? _("، الدور رقم ", ", turn ") + b.turn : "") + (!b.time && !b.turn && b.period ? (b.period === "am" ? _(" (الصبح)", " (morning)") : _(" (بعد الضهر)", " (afternoon)")) : "");

/* ---- the booking box ---- */
const form = p => {
  if (!S.ui.ck || S.ui.ck.pid !== p.id) { const me = ls.get("ck-me", {}), v = visits(p)[0]; S.ui.ck = { pid: p.id, v: v ? v.id : 0, day: null, time: "", ask: false, period: "", name: me.name || "", phone: me.phone || "", note: "", err: "", busy: false, done: null }; }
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
/* the days, side by side: act = the action a day calls, can = may it be pressed */
const strip = (D, sel, act, can, any) => `<div class="days" data-k="days">${any ? `<button type="button" class="day any" data-a="${act}:any" aria-pressed="${sel === ""}"><b>${_("أي يوم", "Any day")}</b><small>${_("تحدده العيادة", "clinic picks")}</small></button>` : ""}${D.days.map((d, i) => `<button type="button" class="day s-${d.state}" data-a="${act}:${d.d}" aria-pressed="${sel === d.d}" ${can(d) ? "" : "disabled"}><small>${i === 0 ? _("النهارده", "Today") : i === 1 ? _("بكرة", "Tomorrow") : esc(dayF(d.d, { weekday: "short" }))}</small><b>${+d.d.slice(8)}</b><em>${STATE[d.state] ? _(STATE[d.state]) : esc(dayF(d.d, { month: "short" }))}</em></button>`).join("")}</div>`;
const slots = (d, sel, act) => [[_("الصبح", "Morning"), 0, 12], [_("بعد الضهر", "Afternoon"), 12, 17], [_("المسا", "Evening"), 17, 48]].map(([n, a, z]) => { const l = d.times.filter(x => { const h = +x.v.slice(0, 2); return h >= a && h < z; }); return l.length ? `<div class="sg"><h4>${n}</h4><div class="tms">${l.map(x => `<button type="button" data-a="${act}:${x.v.replace(":", "")}" aria-pressed="${sel === x.v}">${tl(x.v)}</button>`).join("")}</div></div>` : ""; }).join("");
const periods = F => `<div class="seg" role="group" aria-label="${_("الوقت المناسب", "Preferred time")}">${[["", "أي وقت", "Any time"], ["am", "الصبح", "Morning"], ["pm", "بعد الضهر", "Afternoon"]].map(x => `<button type="button" data-a="ckp:${x[0]}" aria-pressed="${F.period === x[0]}">${_(x[1], x[2])}</button>`).join("")}</div>`;
const askNote = () => `<p class="askn">${ico("send")}<span>${_("هنبعت طلبك للعيادة، وهتتواصل معاك على رقمك تحدد الميعاد.", "Your request goes to the clinic, and they'll contact you to set the time.")}</span></p>`;
/* when the box can't help: the clinic's own numbers */
const reach = () => SH.contact.wa || SH.contact.phone ? `<div class="reach">${SH.contact.wa ? `<a class="gho" href="${esc(wa(_("عايز أحجز ميعاد", "I'd like to book a visit")))}" target="_blank" rel="noopener">${ico("wa")} ${_("واتساب العيادة", "WhatsApp the clinic")}</a>` : ""}${SH.contact.phone ? `<a class="gho" href="tel:${esc(SH.contact.phone)}">${ico("phone")} <bdi dir="ltr">${esc(SH.contact.phone)}</bdi></a>` : ""}</div>` : "";
function bookH(p) {
  const F = form(p), D = DAYS[p.id];
  if (F.done) return doneH(F.done);
  const head = `<h2>${cal()} ${_("احجز ميعادك", "Book your visit")}</h2>`;
  if (!D || D.wait) return head + `<div class="wait"><i></i><i></i><i></i></div>`;
  if (D.err) return head + `<p class="mutp">${esc(D.err)}</p><button type="button" class="gho" data-a="ckredo">${_("جرّب تاني", "Try again")}</button>${reach()}`;
  const vs = visits(p), v = vs.find(x => x.id === F.v) || vs[0], d = F.day ? dayBy(D, F.day) : null, ask = asking(F, D), kind = kindOf(F, D);
  let n = 0; const step = (label, body) => `<div class="cstp"><h3><i>${++n}</i>${label}</h3>${body}</div>`;
  let html = head;
  if (vs.length > 1) html += step(svc(p) ? _("اختار الخدمة", "Choose the service") : _("نوع الزيارة", "Kind of visit"), `<div class="vts">${vs.map(x => `<button type="button" data-a="ckv:${x.id}" aria-pressed="${x.id === v.id}"><span>${esc(x.n)}</span>${NOPR ? "" : `<b>${m(x.pr)}</b>`}</button>`).join("")}</div>`);
  const anyOpen = D.days.some(x => x.state === "open"), can = x => x.state !== "closed" && (ask || x.state === "open" || D.request), forced = ask && D.mode !== "ask";
  html += step(_("اختار اليوم", "Choose the day"), (forced ? `<p class="hint">${anyOpen ? _("طلب باليوم اللي يناسبك، من غير ميعاد محدد.", "A request for the day you like, without a set time.") : _("مفيش مواعيد فاضية دلوقتي. ابعت طلب وهنتواصل معاك.", "No free times right now. Send a request and we'll contact you.")}</p>` : "") + strip(D, F.day, "ckd", can, ask) + (forced && anyOpen ? `<button type="button" class="lk" data-a="ckask:0">${_("ارجع للمواعيد المتاحة", "Back to the free times")}</button>` : ""));
  if (!ask) {
    if (!d) html += `<p class="none">${_("مفيش مواعيد متاحة دلوقتي. كلّم العيادة.", "No free times right now. Please call the clinic.")}</p>${reach()}`;
    else if (d.state === "open" && D.mode === "time") html += step(_("اختار الميعاد", "Choose the time"), slots(d, F.time, "ckt") + (D.request ? `<button type="button" class="lk" data-a="ckask:1">${_("مفيش ميعاد يناسبك؟ ابعت طلب حجز", "No time suits you? Send a request")}</button>` : ""));
    else if (d.state === "open") html += step(_("دورك", "Your turn"), `<div class="turn"><b>${d.turn}</b><div><p>${_("رقمك في الدور يوم ", "Your number on ")}${esc(dayL(d.d))}</p><small>${svc(p) ? _("المواعيد: ", "Hours: ") : _("مواعيد الدكتور: ", "Doctor's hours: ")}${esc(d.hours)}</small></div></div>` + (D.request ? `<button type="button" class="lk" data-a="ckask:1">${_("اليوم ده مش مناسب؟ ابعت طلب حجز", "Day doesn't suit you? Send a request")}</button>` : ""));
    else html += `<p class="none">${d.state === "full" ? _("اليوم ده اتملى.", "That day is full.") : d.state === "past" ? _("مواعيد النهارده خلصت.", "Today's times are over.") : svc(p) ? _("مفيش مواعيد اليوم ده.", "No times that day.") : _("الدكتور مش موجود اليوم ده.", "The doctor isn't in that day.")} ${D.request ? _("تقدر تبعت طلب وهنتواصل معاك.", "You can send a request and we'll contact you.") : _("اختار يوم تاني.", "Choose another day.")}</p>`;
  }
  if (kind === "ask") html += step(_("الوقت المناسب ليك", "When suits you"), periods(F) + askNote());
  const ready = kind === "turn" || kind === "ask" && F.day !== null || kind === "time" && !!F.time;
  if (!ready) return html + (kind === "time" ? `<p class="hint">${_("اختار الميعاد وكمّل بياناتك.", "Pick a time, then add your details.")}</p>` : "");
  const sum = [pnt(p), v && v.n, F.day ? dayL(F.day) : _("أي يوم", "any day"), kind === "time" ? tl(F.time) : kind === "turn" ? _("الدور ", "turn ") + d.turn : "", NOPR || !v ? "" : mt(v.pr)].filter(Boolean);
  return html + step(_("بياناتك", "Your details"), `<form class="rep ckf" data-s="ckbook"><label class="fl">${_("اسم المريض", "Patient's name")}<input id="ckn" data-i="ckn" autocomplete="name" maxlength="80" value="${esc(F.name)}"></label><label class="fl">${_("رقم الموبايل (واتساب)", "Mobile number (WhatsApp)")}<input id="ckph" data-i="ckph" type="tel" inputmode="tel" autocomplete="tel" dir="ltr" maxlength="20" placeholder="01012345678" value="${esc(F.phone)}"></label><label class="fl">${svc(p) ? _("ملاحظات: خدمات تانية عايزها معاها، أو العنوان لو الزيارة في البيت (اختياري)", "Notes: other services you want with it, or the address for a home visit (optional)") : _("سبب الزيارة (اختياري)", "What's the visit for? (optional)")}<textarea id="ckno" data-i="ckno" maxlength="400">${esc(F.note)}</textarea></label><input class="hpk" name="website" tabindex="-1" autocomplete="off" aria-hidden="true"><p class="sum">${sum.map(esc).join(" · ")}</p>${F.err ? `<p class="err" role="alert">${esc(F.err)}</p>` : ""}<button class="cta w" ${F.busy ? "disabled" : ""}>${F.busy ? _("لحظة...", "One moment...") : kind === "ask" ? _("ابعت طلب الحجز", "Send the request") : _("أكّد الحجز", "Confirm the booking")}</button></form>`);
}
/* Google's calendar: works on a phone without downloading a file */
const gcal = b => { if (!b.day) return ""; const d = b.day.replace(/-/g, ""), z = n => String(n).padStart(2, "0"); let dates = d + "/" + d; if (b.time) { const [h, mm] = b.time.split(":").map(Number), end = h * 60 + mm + 30; dates = `${d}T${z(h)}${z(mm)}00/${d}T${z(Math.floor(end / 60) % 24)}${z(end % 60)}00`; } return "https://calendar.google.com/calendar/render?action=TEMPLATE&ctz=Africa%2FCairo&text=" + encodeURIComponent(_("ميعاد عند ", "Visit: ") + b.doctor + " · " + _(SH.name)) + "&dates=" + dates + "&details=" + encodeURIComponent(_("رقم الحجز ", "Booking ") + b.no + (b.link ? "\n" + b.link : "")) + (SH.legal.address ? "&location=" + encodeURIComponent(SH.legal.address) : ""); };
const facts = b => `<dl class="facts"><div><dt>${svc(P(b.p)) ? _("القسم", "Section") : _("الدكتور", "Doctor")}</dt><dd>${esc(b.doctor)}${b.spec ? ` <small>${esc(b.spec)}</small>` : ""}</dd></div><div><dt>${svc(P(b.p)) ? _("الخدمة", "Service") : _("الزيارة", "Visit")}</dt><dd>${esc(b.visit)}${b.price != null ? ` · ${m(b.price)}` : ""}</dd></div><div><dt>${_("الميعاد", "When")}</dt><dd>${esc(whenT(b))}</dd></div><div><dt>${_("الاسم", "Name")}</dt><dd>${esc(b.name)}</dd></div></dl>`;
const doneH = b => {
  const ok = b.status === "ok", mine = _("رقم الحجز ", "Booking number ") + b.no + _("، الكود ", ", code ") + b.code + "\n" + b.doctor + " · " + whenT(b) + (b.link ? "\n" + b.link : "");
  return `<div class="done ${ok ? "ok" : "wt"}"><span class="tick">${ico(ok ? "check" : "send")}</span><h2>${ok ? _("اتأكد حجزك", "Your visit is booked") : _("وصلنا طلب حجزك", "We got your request")}</h2><p>${ok ? _("نشوفك في الميعاد.", "See you then.") : _("العيادة هتتواصل معاك على رقمك تأكد الميعاد.", "The clinic will contact you to confirm the time.")}</p>${facts(b)}<div class="key"><div><small>${_("رقم الحجز", "Number")}</small><b>${b.no}</b></div><div><small>${_("الكود", "Code")}</small><b dir="ltr">${esc(b.code)}</b></div></div><p class="mutp">${b.demo ? _("دي عيادة تجريبية: الحجز ده ماتسجّلش.", "This is a sample clinic: this booking wasn't saved.") : b.test ? _("حجز تجريبي من المعاينة.", "A test booking from the preview.") : _("احتفظ بالرقم والكود عشان تلغي أو تغيّر ميعادك من «حجزي».", "Keep the number and code to change or cancel it in “My booking”.")}</p><div class="dbtns">${ok && b.day ? `<a class="gho" href="${esc(gcal(b))}" target="_blank" rel="noopener">${cal()} ${_("أضف للتقويم", "Add to calendar")}</a>` : ""}<a class="gho" href="https://wa.me/?text=${encodeURIComponent(mine)}" target="_blank" rel="noopener">${ico("wa")} ${_("احفظه على واتساب", "Save it on WhatsApp")}</a>${b.demo ? "" : `<button type="button" class="gho" data-a="ckopen:${b.no}:${b.code}">${_("تفاصيل حجزي", "My booking")}</button>`}<button type="button" class="lk" data-a="ckagain">${_("احجز لحد تاني", "Book for someone else")}</button></div></div>`;
};
const keep = b => { if (b.demo) return; const l = ls.get("ck-bk", []).filter(x => x.no !== b.no); l.unshift({ no: b.no, code: b.code, doctor: b.doctor, day: b.day, time: b.time, turn: b.turn }); ls.set("ck-bk", l.slice(0, 8)); };
const send = async f => {
  const p = P(S.ui.ck.pid), F = form(p), D = DAYS[p.id]; if (F.busy || !D || !D.days) return;
  const kind = kindOf(F, D); if (!kind) return;
  const bad = F.name.trim().length < 2 ? _("اكتب اسم المريض.", "Enter the patient's name.") : !/^(20|0020)?0?1[0125]\d{8}$/.test(norm(F.phone).replace(/\D/g, "")) ? _("اكتب رقم موبايل مصري صح.", "Enter a valid Egyptian mobile number.") : "";
  if (bad) { F.err = bad; return paint(p); }
  F.busy = true; F.err = ""; paint(p);
  const j = await post({ do: "book", p: +p.id, v: F.v, day: F.day || "", time: kind === "time" ? F.time : "", period: kind === "ask" ? F.period : "", kind, name: F.name.trim(), phone: F.phone, note: F.note, website: f.website.value });
  F.busy = false;
  if (j.ok && j.booking) { F.done = j.booking; keep(j.booking); ls.set("ck-me", { name: F.name, phone: F.phone }); delete DAYS[p.id]; infoP = null; paint(p); HL("#ckb"); return; }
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
  return `<div class="mv"><h3>${_("اختار الميعاد الجديد", "Choose the new time")}</h3>${strip(D, mv.day, "ckmd", can, false)}${needTime ? slots(d, mv.time, "ckmt") : ""}${d && d.state !== "open" && !ask ? `<p class="hint">${_("هنبعت للعيادة إنك عايز اليوم ده، وهتتواصل معاك.", "We'll tell the clinic you want that day, and they'll contact you.")}</p>` : ""}${d && D.mode === "turn" && d.state === "open" ? `<p class="hint">${_("هتاخد الدور رقم ", "You'll get turn ")}${d.turn}</p>` : ""}${mv.err ? `<p class="err" role="alert">${esc(mv.err)}</p>` : ""}<div class="dbtns"><button type="button" class="cta" data-a="ckmgo" ${!d || needTime && !mv.time || mv.busy ? "disabled" : ""}>${_("أكّد التغيير", "Confirm the change")}</button><button type="button" class="lk" data-a="ckmx">${_("رجوع", "Back")}</button></div></div>`;
};
const bookingH = () => {
  const B = bk(), b = B.b; if (!b) return "";
  const cls = b.status === "ok" || b.status === "done" ? "ok" : b.status === "new" ? "wt" : "no";
  return `<article class="bkc"><header><div><small>${_("حجز رقم", "Booking")} ${b.no}</small><h2>${esc(b.doctor)}</h2></div><em class="st-${cls}">${esc(b.status === "ok" ? _("متأكد", "Confirmed") : b.status === "new" ? _("مستني تأكيد العيادة", "Waiting for the clinic") : b.status === "done" ? _("تم الكشف", "Done") : b.status === "noshow" ? _("ماحضرتش", "Missed") : _("اتلغى", "Cancelled"))}</em></header>${facts(b)}${B.err ? `<p class="err" role="alert">${esc(B.err)}</p>` : ""}${B.mv ? moveH(b, B.mv) : b.canChange ? `<div class="dbtns"><button type="button" class="cta" data-a="ckmv">${cal()} ${_("غيّر الميعاد", "Change the time")}</button><button type="button" class="gho ckred" data-a="ckx">${_("الغي الحجز", "Cancel it")}</button>${b.status === "ok" && b.day ? `<a class="lk" href="${esc(gcal(b))}" target="_blank" rel="noopener">${_("أضف للتقويم", "Add to calendar")}</a>` : ""}</div>` : b.why ? `<p class="hint">${esc(b.why)}</p>` : ""}${reach()}</article>`;
};
const trackV = () => {
  const B = bk(), w = S.ui.want; if (w) { delete S.ui.want; B.busy = true; setTimeout(() => find(w.no, w.code), 0); }
  const saved = ls.get("ck-bk", []).filter(x => !B.b || x.no !== B.b.no);
  return `<div class="cw myb"><h1>${_("حجزي", "My booking")}</h1>${B.busy ? `<div class="wait"><i></i><i></i><i></i></div>` : bookingH()}${saved.length ? `<section><h3>${_("حجوزات من الموبايل ده", "Bookings made on this phone")}</h3><div class="saved">${saved.map(x => `<button type="button" data-a="ckopen:${x.no}:${x.code}"><span><b>${esc(x.doctor)}</b><small>${esc(whenT(x))}</small></span><i>${x.no}</i></button>`).join("")}</div></section>` : ""}<section class="fnd"><h3>${B.b ? _("دوّر على حجز تاني", "Find another booking") : _("اكتب رقم الحجز والكود", "Enter the booking number and code")}</h3><form class="rep" data-s="ckfind"><div class="two"><label class="fl">${_("رقم الحجز", "Number")}<input id="ckfn" inputmode="numeric" dir="ltr" maxlength="8"></label><label class="fl">${_("الكود", "Code")}<input id="ckfc" dir="ltr" maxlength="6" autocapitalize="characters" autocomplete="off"></label></div>${!B.b && B.err ? `<p class="err" role="alert">${esc(B.err)}</p>` : ""}<button class="cta w">${_("اعرض الحجز", "Show it")}</button></form></section></div>`;
};

/* ---- the pieces of the pages ---- */
const nextT = p => {
  if (!INFO) return `<span class="nx sk"></span>`; const i = INFO.by[p.id];
  if (!i || i.mode === "ask") return `<span class="nx rq">${ico("send")} ${_("بطلب حجز", "By request")}</span>`;
  if (!i.nd) return `<span class="nx rq">${_("مفيش ميعاد فاضي قريب", "No free time soon")}</span>`;
  const days = Math.round((new Date(i.nd + "T12:00:00") - new Date(INFO.today + "T12:00:00")) / 864e5), d = days === 0 ? _("النهارده", "today") : days === 1 ? _("بكرة", "tomorrow") : dayF(i.nd, { weekday: "short", day: "numeric", month: "short" });
  return `<span class="nx">${ico("clock")} ${_("أقرب ميعاد: ", "Next: ")}<b>${esc(d)} ${i.nt ? tl(i.nt) : ""}</b></span>`;
};
/* the doctors in the order the clinic added them (the engine lists the newest first) */
const docs = k => (k ? inCat(k) : t.P).slice().sort((a, b) => (+a.id || 0) - (+b.id || 0));
const card = p => `<article class="dc" data-p="${p.id}"><a class="dh" ${lnk(p)}>${ava(p)}<span class="dt"><b>${pn(p)}</b>${xT(p, "title") ? `<small>${esc(xT(p, "title"))}</small>` : ""}${specOf(p) ? `<em>${esc(specOf(p))}</em>` : ""}</span></a><div class="df">${NOPR ? "" : svc(p) && visits(p).length > 1 ? `<span class="pz"><small>${esc(svcN(visits(p).length))} · ${_("من", "from")}</small> ${m(Math.min(...visits(p).map(v => v.pr)))}</span>` : `<span class="pz"><small>${esc(visits(p)[0].n)}</small> ${m(visits(p)[0].pr)}</span>`}${nextT(p)}</div><a class="cta w" ${lnk(p)} tabindex="-1">${cal()} ${_("احجز", "Book")}</a></article>`;
const grid = l => `<div class="dcs ${l.length < 3 ? "few" : ""}">${l.map(card).join("")}</div>`;
const facts0 = () => { const c = SH.contact, hrs = opt("hours", null) || (c.hours ? [c.hours, c.hours] : null), ad = SH.legal.address || c.address; return `<ul class="cfx">${hrs ? `<li>${ico("clock")}<span>${E(hrs)}</span></li>` : ""}${ad ? `<li>${ico("pin")}<span>${esc(ad)}</span></li>` : ""}${c.phone ? `<li>${ico("phone")}<a href="tel:${esc(c.phone)}" dir="ltr">${esc(c.phone)}</a></li>` : ""}</ul>`; };
/* no cover picture: a drawn appointment card (never a stock face) */
const art = () => `<div class="cvis" aria-hidden="true"><div class="ac">${ste()}<i></i><i class="s"></i><div class="cg">${[0, 1, 2, 3, 4, 5, 6, 7, 8, 9].map(k => `<u class="${k === 6 ? "on" : ""}"></u>`).join("")}</div><span>${ico("check")}</span></div></div>`;
const hero = () => {
  const h = LK().hero || {}, ti = has2(h.title) ? E(h.title) : E(SH.name), tx = has2(h.text) ? E(h.text) : E(anySvc() ? ["احجز في دقيقة: اختار الخدمة واليوم اللي يناسبك.", "Book in a minute: pick the service and the day that suits you."] : ["احجز كشفك في دقيقة: اختار الدكتور واليوم اللي يناسبك.", "Book your visit in a minute: pick the doctor and the day that suits you."]);
  return `<section class="chero"><div class="cw ch"><div class="ct">${specs().length ? `<p class="ey">${specs().slice(0, 4).map(k => E(k.n)).join(" · ")}</p>` : ""}<h1>${ti}</h1><p class="lead">${tx}</p><div class="cbtns"><button type="button" class="cta" data-a="ckgo">${cal()} ${E(has2(h.btn) && h.btn[0] !== "اتفرّج على المنتجات" ? h.btn : anySvc() ? ["احجز دلوقتي", "Book now"] : ["احجز كشف", "Book a visit"])}</button>${SH.contact.wa ? `<a class="gho" href="${esc(wa(""))}" target="_blank" rel="noopener">${ico("wa")} ${_("واتساب", "WhatsApp")}</a>` : ""}</div>${facts0()}</div>${h.img ? `<div class="cim">${pict(h)}</div>` : art()}</div></section>`;
};
const specSec = () => { const l = specs(); return l.length > 1 ? `<section class="cw csec"><header class="sh"><h2>${anySvc() ? _("الأقسام", "Departments") : _("التخصصات", "Specialties")}</h2></header><div class="sps">${l.map(k => { return `<a href="${url("list", k.id)}" data-a="go:list:${k.id}"><span class="si">${k.im ? im(k.im, "") : ste()}</span><span><b>${E(k.n)}</b><small>${inN(inCat(k.id))}</small></span>${ico("next", "fl")}</a>`; }).join("")}</div></section>` : ""; };
const profile = p => `<header class="prof">${ava(p, "big")}<div><h1>${pn(p)}</h1>${xT(p, "title") ? `<p class="ti">${esc(xT(p, "title"))}</p>` : ""}${specOf(p) ? `<a class="chip" href="${url("list", p.c)}" data-a="go:list:${p.c}">${ste()} ${esc(specOf(p))}</a>` : ""}${NOPR ? "" : `<ul class="vpl">${visits(p).map(v => `<li><span>${esc(v.n)}</span>${m(v.pr)}</li>`).join("")}</ul>`}</div></header>`;
const stepsSec = () => !opt("steps", true) ? "" : `<section class="cw csec"><header class="sh"><h2>${_("تحجز إزاي؟", "How to book")}</h2></header><ol class="how">${[anySvc() ? ["اختار الخدمة", "Choose the service", "من الأقسام، أو اسأل المساعد.", "From the departments, or ask the assistant."] : ["اختار الدكتور", "Choose the doctor", "حسب التخصص أو بالاسم.", "By specialty or by name."], ["حدد اليوم والميعاد", "Pick the day and time", "ولو مفيش ميعاد يناسبك ابعت طلب حجز.", "If no time suits you, send a request."], ["خد رقم الحجز", "Get your booking number", "بيه تلغي أو تغيّر ميعادك من «حجزي».", "With it you can change or cancel in “My booking”."]].map((x, i) => `<li><i>${i + 1}</i><b>${_(x[0], x[1])}</b><p>${_(x[2], x[3])}</p></li>`).join("")}</ol></section>`;
const emerg = () => `<p class="emg">${ico("shield")}<span>${E(opt("emerg", ["في الحالات الطارئة اتصل بالإسعاف 123 أو روح أقرب طوارئ.", "In an emergency call an ambulance on 123 or go to the nearest ER."]))}</span></p>`;
const visitSec = () => {
  const br = SH.branches || [];
  return `<section class="cw csec"><div class="vis"><div><header class="sh"><h2>${_("العنوان والمواعيد", "Where and when")}</h2></header>${facts0()}${br.map(b => `<div class="br"><b>${esc(b.n)}</b>${b.ad ? `<p>${ico("pin")} ${esc(b.ad)}</p>` : ""}${b.hours ? `<p>${ico("clock")} ${esc(b.hours)}</p>` : ""}${b.map ? `<a class="lk" href="${esc(b.map)}" target="_blank" rel="noopener nofollow">${_("افتح الخريطة", "Open the map")}</a>` : ""}</div>`).join("")}</div><div class="vw">${reach()}${emerg()}</div></div></section>`;
};
const boxFor = p => { form(p); loadDays(p); pick(p); return `<section id="ckb" class="bk">${bookH(p)}</section>`; };
const teamSec = () => {
  const l = docs(); if (!l.length) return `<section class="cw csec" id="cdocs"><p class="mutp">${_("الدكاترة هيظهروا هنا قريب.", "Our doctors will appear here soon.")}</p>${reach()}</section>`;
  if (l.length === 1) { need(l[0]); return `<section class="cw csec solo" id="cdocs"><div>${profile(l[0])}<div class="about">${descr(l[0])}</div></div>${boxFor(l[0])}</section>`; }
  if (anySvc()) {
    const s = l.filter(svc), d = l.filter(p => !svc(p)), all = n => `<a class="lk" href="${url("list", "all")}" data-a="go:list:all">${_(`شوف الكل (${n})`, `See all (${n})`)}</a>`;
    return `<section class="cw csec" id="cdocs"><header class="sh"><h2>${_("خدماتنا", "Our services")}</h2>${s.length > 9 ? all(s.length) : ""}</header>${grid(s.slice(0, 9))}</section>${d.length ? `<section class="cw csec"><header class="sh"><h2>${_("دكاترتنا", "Our doctors")}</h2>${d.length > 6 ? all(d.length) : ""}</header>${grid(d.slice(0, 6))}</section>` : ""}`;
  }
  return `<section class="cw csec" id="cdocs"><header class="sh"><h2>${_("دكاترتنا", "Our doctors")}</h2>${l.length > 6 ? `<a class="lk" href="${url("list", "all")}" data-a="go:list:all">${_(`كل الدكاترة (${l.length})`, `All doctors (${l.length})`)}</a>` : ""}</header>${grid(l.slice(0, 6))}</section>`;
};
/* on a phone: the booking is one press away */
const bar = () => S.view === "track" || !t.P.length ? "" : `<div class="cbar"><button type="button" class="cta" data-a="ckgo">${cal()} ${anySvc() ? _("احجز دلوقتي", "Book now") : _("احجز كشف", "Book a visit")}</button>${SH.contact.phone ? `<a class="ic" href="tel:${esc(SH.contact.phone)}" aria-label="${_("اتصل", "Call")}">${ico("phone")}</a>` : ""}${SH.contact.wa ? `<a class="ic" href="${esc(wa(""))}" target="_blank" rel="noopener" aria-label="${_("واتساب", "WhatsApp")}">${ico("wa")}</a>` : ""}</div>`;
const F0 = () => S.ui.ck && P(S.ui.ck.pid);

Object.assign(t, {
  init() { const q = /^(\d{1,8})-([A-Za-z0-9]{6})$/.exec(new URLSearchParams(location.search).get("b") || ""); if (q) { S.ui.want = { no: q[1], code: q[2] }; history.replaceState(history.state, "", BOOT.pre + "/track"); } loadInfo(); },
  hd: () => `<header class="chd"><div class="cw h0">${S.view !== "home" ? hb.back() : ""}${brand("cwm")}<nav class="cnv">${t.P.length > 1 ? `<a href="${url("list", "all")}" data-a="go:list:all" class="${S.view === "list" && !CATS[S.arg] ? "on" : ""}">${teamN()}</a>` : ""}${specs().length > 1 ? specs().slice(0, 4).map(k => `<a href="${url("list", k.id)}" data-a="go:list:${k.id}" class="${S.view === "list" && S.arg === k.id ? "on" : ""}">${E(k.n)}</a>`).join("") : ""}</nav><div class="hr">${hb.lang()}${hb.theme()}<a class="mybk" href="${url("track")}" data-a="go:track">${cal()}<span>${_("حجزي", "My booking")}</span></a></div></div></header>`,
  home: () => `${hero()}${specSec()}${teamSec()}${stepsSec()}${visitSec()}`,
  list: a => { const k = CATS[a], l = docs(k && k.id); return `<section class="cw csec lst">${k ? crumbs(null, k) : ""}<header class="sh"><h1>${k ? E(k.n) : teamN()}</h1></header>${k && k.d && has2(k.d) ? `<p class="mutp">${E(k.d)}</p>` : ""}${!k && specs().length > 1 ? `<div class="chips">${specs().map(s => `<a class="chip" href="${url("list", s.id)}" data-a="go:list:${s.id}">${E(s.n)}</a>`).join("")}</div>` : ""}${l.length ? grid(l) : `<p class="mutp">${_("مفيش دكاترة هنا دلوقتي.", "No doctors here right now.")}</p>`}</section>${visitSec()}`; },
  pdp: p => `<div class="cw dpg">${profile(p)}${boxFor(p)}<div class="about">${descr(p)}${emerg()}</div></div>`,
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
  inp: { ckn: v => { const p = F0(); if (p) form(p).name = v; }, ckph: v => { const p = F0(); if (p) form(p).phone = v; }, ckno: v => { const p = F0(); if (p) form(p).note = v; } },
  sub: {
    ckbook: f => send(f),
    ckfind: () => { const no = norm(document.getElementById("ckfn").value).replace(/\D/g, ""), code = document.getElementById("ckfc").value.toUpperCase().replace(/[^A-Z0-9]/g, ""); if (!no || code.length !== 6) { bk().b = null; bk().err = _("اكتب رقم الحجز والكود (6 حروف وأرقام).", "Enter the number and the 6-character code."); redraw(); return; } find(no, code); }
  },
  act: {
    ckgo: () => { if (S.view === "p" || S.view === "home" && t.P.length === 1) return HL("#ckb"); if (S.view !== "home") A.go("home"); HL("#cdocs"); },
    ckv: v => { const p = F0(); form(p).v = +v; paint(p); },
    ckd: d => { const p = F0(), F = form(p); F.day = d === "any" ? "" : d; F.time = ""; F.err = ""; paint(p); },
    ckt: v => { const p = F0(), F = form(p); F.time = v.slice(0, 2) + ":" + v.slice(2); F.err = ""; paint(p); },
    ckp: v => { const p = F0(); form(p).period = v || ""; paint(p); },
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
