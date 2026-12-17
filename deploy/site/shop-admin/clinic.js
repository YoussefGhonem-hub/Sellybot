/* «العيادة»: the owner's side of a clinic's booking page (a template whose meta says "clinic": true; the rules are ShopBooking.cs,
   the data api/shop.ashx «book»). This file adds the clinic's home, «الحجوزات», «الدكاترة والمواعيد» and «إعدادات الحجز», gives the
   dashboard a clinic's menu, and says «موقع عيادتك» where the pages a shop shares with it say «متجرك». A shop sees none of it. */
(() => {
"use strict";
const SB = window.SbShop, V = SB.v, { esc, fmt, mny, ico, fld, run, say, post, get, pane, sure, plural } = SB, D = document;
const st = () => SB.state(), isC = () => !!(st() && st().clinic);

/* ---------- the menu ---------- */
SB.tabs.push(["book", "📅", "الحجوزات"], ["doctors", "🩺", "الدكاترة"], ["bookset", "⚙️", "إعدادات الحجز"]);
SB.CLINIC_ONLY = ["book", "doctors", "bookset"];
// a shop's page a clinic doesn't have (a saved tab, an old link) opens the clinic's page for the same thing
SB.clinicSwap = { orders: "book", returns: "book", custs: "book", products: "doctors", report: "home", offers: "home", reviews: "home", rew: "home", api: "home", ship: "info", pay: "info", feat: "bookset" };
const NAMES = { cats: "التخصصات", info: "بيانات العيادة", look: "شكل الصفحة", pages: "صفحات المعلومات", bot: "المساعد الذكي" };
SB.clinicNav = have => {
  const t = v => { const x = have.get(v); return x && [x[0], x[1], NAMES[v] || x[2]]; };
  return [["home"], ["book"], ["docs", "الدكاترة", ["doctors", "cats"]], ["front", "تصميم الصفحة", ["look", "pages", "blog"]], ["ads"], ["set", "الإعدادات", ["bookset", "info", "bot", "team"]]]
    .map(g => ({ id: g[0], label: g[1], tabs: (g[2] || [g[0]]).map(t).filter(Boolean) })).filter(g => g.tabs.length);
};

/* ---------- a clinic's words ---------- */
const SWAP = [[/«متجري»/g, "«عيادتي»"], [/متجري/g, "عيادتي"], [/متجرك/g, "موقع عيادتك"], [/(اسم|لينك|تجهيز|مساعد|فريق) المتجر/g, "$1 العيادة"], [/متجر/g, "موقع"],
  [/زباينك/g, "مرضاك"], [/للزباين/g, "للمرضى"], [/الزباين/g, "المرضى"], [/زباين/g, "مرضى"], [/للزبون/g, "للمريض"], [/الزبون/g, "المريض"], [/زبون/g, "مريض"],
  [/بيانات البايع/g, "بيانات العيادة"], [/البايع/g, "العيادة"], [/منتجاتك/g, "دكاترتك"], [/المنتجات/g, "الدكاترة"], [/منتجين/g, "دكتورين"], [/منتجات/g, "دكاترة"], [/منتج/g, "دكتور"],
  [/الأوردرات/g, "الحجوزات"], [/أوردرات/g, "حجوزات"], [/الأوردر/g, "الحجز"], [/أوردرين/g, "حجزين"], [/أوردر/g, "حجز"], [/أقسامك/g, "تخصصاتك"], [/الأقسام/g, "التخصصات"], [/أقسام/g, "تخصصات"], [/القسم/g, "التخصص"], [/قسمين/g, "تخصصين"], [/قسم/g, "تخصص"]];
const tx = s => { for (const [r, w] of SWAP) s = s.replace(r, w); return s; };
const MINE = ".sm, .sm-pane, .sm-ask, #smSay, #shopSide";
const walk = n => {
  if (n.nodeType === 3) { const p = n.parentElement; if (!p || p.closest("textarea, [data-raw]") || !p.closest(MINE)) return; const a = n.nodeValue, b = tx(a); if (a !== b) n.nodeValue = b; return; }
  if (n.nodeType !== 1 || /^(TEXTAREA|SCRIPT|STYLE|IFRAME|svg)$/.test(n.tagName) || n.hasAttribute("data-raw")) return;
  if (n.closest(MINE)) for (const k of ["title", "aria-label", "placeholder"]) { const a = n.getAttribute(k); if (a) { const b = tx(a); if (a !== b) n.setAttribute(k, b); } }
  for (let c = n.firstChild; c; c = c.nextSibling) walk(c);
};
new MutationObserver(list => { if (!isC()) return; for (const m of list) m.addedNodes.forEach(walk); }).observe(D.body, { childList: true, subtree: true });
SB.clinicWords = () => { if (isC()) D.querySelectorAll(MINE).forEach(walk); };

/* ---------- small pieces ---------- */
const css = D.createElement("style"); css.textContent = `
.ck{display:flex;gap:12px;padding:12px 0;border-bottom:1px solid var(--line);min-width:0}.ck:last-child{border-bottom:0}
.ck-t{flex:none;width:86px;text-align:center;background:var(--soft);border-radius:12px;padding:8px 4px;align-self:flex-start}.ck-t b{display:block;font-size:14px}.ck-t small{display:block;color:var(--muted);font-size:11.5px;margin-top:2px}
.ck-new .ck-t{background:color-mix(in srgb,#d8930f 16%,var(--card))}.ck-cancelled{opacity:.62}
.ck-b{flex:1;min-width:0}.ck-b p{margin:2px 0;font-size:13.5px;overflow-wrap:anywhere}.ck-h{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.ck-h>b{font-size:15px}
.ck-b p.ck-p{display:flex;gap:14px;flex-wrap:wrap}.ck-b p.ck-n{color:var(--muted)}.ck-b p.ck-s{border-inline-start:3px solid var(--brand);padding-inline-start:8px}.ck-b p.ck-a{color:var(--err)}
.ck-acts{display:flex;gap:6px;flex-wrap:wrap;margin-top:8px}
.ck-tabs{display:flex;width:100%;overflow-x:auto;flex-wrap:nowrap}.ck-tabs button{white-space:nowrap}.ck-tabs em{font-style:normal;font-weight:700;margin-inline-start:4px}
.ck-nums{display:grid;grid-template-columns:repeat(auto-fit,minmax(130px,1fr));gap:10px;margin-bottom:12px}.ck-nums button{border:1px solid var(--line);background:var(--card);border-radius:14px;padding:12px;text-align:start;cursor:pointer;color:var(--ink)}.ck-nums small{display:block;color:var(--muted);font-size:12.5px}.ck-nums b{display:block;font-size:24px;line-height:1.3}.ck-nums button.hot{border-color:#d8930f;background:color-mix(in srgb,#d8930f 10%,var(--card))}
.ck-days{display:flex;gap:6px;overflow-x:auto;padding:2px 0 8px}.ck-d{flex:none;min-width:74px;border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:12px;padding:7px 8px;text-align:center;cursor:pointer}.ck-d b,.ck-d span,.ck-d small{display:block}.ck-d b{font-size:13px}.ck-d span{font-size:12px}.ck-d small{font-size:11px;color:var(--muted);min-height:16px}.ck-d.off,.ck-d.closed,.ck-d.full,.ck-d.past{opacity:.55}.ck-d.on{border-color:var(--brand);box-shadow:0 0 0 2px var(--brand);opacity:1}
.ck-times{display:flex;flex-wrap:wrap;gap:6px;margin-bottom:10px}.ck-times button{border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:10px;padding:7px 12px;min-height:38px;cursor:pointer;text-align:center}.ck-times button.on{background:var(--brand);border-color:var(--brand);color:#fff}
.ck-doc{display:flex;gap:12px;align-items:flex-start;padding:12px 0;border-bottom:1px solid var(--line);min-width:0}.ck-doc:last-child{border-bottom:0}.ck-doc>img,.ck-av{flex:none;width:58px;height:58px;border-radius:14px;object-fit:cover;background:var(--soft);display:grid;place-items:center;font-size:22px}.ck-doc .grow{flex:1;min-width:0}.ck-doc p{margin:2px 0;font-size:13px;color:var(--muted);overflow-wrap:anywhere}
.ck-day{border:1px solid var(--line);border-radius:12px;padding:8px 10px;margin-bottom:8px;display:flex;flex-wrap:wrap;align-items:center;gap:6px 14px}.ck-day .toggle{margin:0;min-width:120px}.ck-per{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.ck-per input{width:130px;min-height:40px}
.ck-vis{display:flex;gap:8px;margin-bottom:8px;align-items:center;flex-wrap:wrap}.ck-vis input{flex:1;min-width:120px}.ck-vis input.pr{flex:0 0 110px;min-width:90px}
.ck-pic{display:flex;gap:12px;align-items:center;margin-bottom:12px}.ck-pic img,.ck-pic .ck-av{width:84px;height:84px;border-radius:18px;object-fit:cover}
.ck-off{display:flex;gap:6px;flex-wrap:wrap}.ck-off span{display:inline-flex;gap:6px;align-items:center;border:1px solid var(--line);border-radius:99px;padding:3px 6px 3px 12px;font-size:13px}
@media(max-width:520px){.ck{gap:8px}.ck-t{width:70px}}`;
D.head.appendChild(css);
const WD = ["الأحد", "الاتنين", "التلات", "الأربع", "الخميس", "الجمعة", "السبت"], ORDER = [6, 0, 1, 2, 3, 4, 5];
const today = () => new Date().toLocaleDateString("en-CA", { timeZone: "Africa/Cairo" });   // yyyy-mm-dd
const dayName = k => new Date(k + "T12:00:00Z").toLocaleDateString("ar-EG", { weekday: "long", day: "numeric", month: "long", timeZone: "UTC" });
const t12 = v => { const [h, m] = v.split(":").map(Number); return (h % 12 || 12) + (m ? ":" + String(m).padStart(2, "0") : "") + (h < 12 || h === 24 ? " ص" : " م"); };
const inp = (k, v, x) => `<input value="${esc(v == null ? "" : v)}" ${x || ""} data-k="${k}">`;
const sel = (label, k, list, v, hint) => `<div class="sm-f"><label>${label}</label>${SB.sel(k, list, v)}${hint ? `<small class="sm-hint">${hint}</small>` : ""}</div>`;

/* ---------- one booking ---------- */
const seen = new Map();   // id → the row on screen
const STAT = { new: ["مستني تأكيدك", "y"], ok: ["متأكد", "ok"], done: ["تم الكشف", "b"], noshow: ["ماحضرش", "bad"], cancelled: ["ملغي", ""] };
const whenOf = b => b.timeText || (b.turn ? "الدور " + fmt(b.turn) : b.period === "am" ? "الصبح" : b.period === "pm" ? "بعد الضهر" : "من غير ميعاد");
function card(b) {
  seen.set(b.id, b);
  const timed = !!(b.time || b.turn), future = b.day && b.day > today();
  const s = b.status === "new" && !timed ? ["طلب حجز", "y"] : STAT[b.status] || [b.status, ""];
  const btn = (a, t, cls) => `<button type="button" class="btn sm ${cls === undefined ? "ghost" : cls}" data-do="bk:${a}:${b.id}">${t}</button>`;
  const acts = [];
  if (b.status === "new") acts.push(timed ? btn("confirm", "أكّد الحجز", "") : btn("move", "حدد ميعاد", ""));
  if (b.status === "ok" && !future) acts.push(btn("done", "تم الكشف", ""), btn("noshow", "ماحضرش"));
  if ((b.status === "new" && timed) || b.status === "ok") acts.push(btn("move", "غيّر الميعاد"));
  if (b.status === "new" || b.status === "ok") acts.push(btn("cancel", "الغي"));
  else acts.push(btn("reopen", "رجّعه"));
  if (b.status === "cancelled" || b.test) acts.push(btn("delete", "امسحه"));
  acts.push(btn("note", b.staffNote ? "عدّل ملاحظتك" : "ملاحظة"));
  return `<article class="ck ck-${b.status}"><div class="ck-t"><b>${esc(whenOf(b))}</b><small>${esc(b.dayText)}</small></div>
    <div class="ck-b"><div class="ck-h"><b data-raw>${esc(b.name)}</b><span class="sm-pill ${s[1]}">${s[0]}</span>${b.test ? '<span class="sm-pill">تجربة</span>' : ""}${b.late ? '<span class="sm-pill y">حضر ولا لأ؟</span>' : ""}</div>
      <p class="ck-p"><a href="tel:${esc(b.phone)}" dir="ltr">${esc(b.phone)}</a><a href="https://wa.me/${esc(b.intl)}" target="_blank" rel="noopener">واتساب</a></p>
      <p data-raw>${esc(b.doctor)}${b.spec ? " · " + esc(b.spec) : ""} · ${esc(b.visit)}${b.price ? " · " + mny(b.price) : ""}</p>
      ${b.note ? `<p class="ck-n" data-raw>«${esc(b.note)}»</p>` : ""}${b.staffNote ? `<p class="ck-n ck-s" data-raw>${esc(b.staffNote)}</p>` : ""}${b.alert ? `<p class="ck-a">⚠️ ${esc(b.alert)}</p>` : ""}
      <small class="sm-hint">حجز رقم ${fmt(b.no)} · من ${esc(b.sourceText)} · ${SB.ago(b.created)}</small>
      <div class="ck-acts">${acts.join("")}</div></div></article>`;
}

/* ---------- what's done to one ---------- */
// «فيه حجز في الميعاد ده»: the server asks first, and goes on when the clinic says yes
const ask2 = async body => {
  try { return await post("book", body); }
  catch (e) { if (!(e.data && e.data.force)) throw e; if (!await sure(esc(e.message), "أيوه، كمّل", { danger: false })) return null; return post("book", { ...body, force: true }); }
};
const told = (r, done) => {
  if (!r) return;
  if (r.wa) pane({ title: "ابعت الرسالة للمريض", cls: "small", html: () => `<p>${done || "اتحفظ ✅"} واتساب العيادة مش مربوط، فالرسالة مابتتبعتش لوحدها. ابعتها من موبايلك:</p><a class="btn" target="_blank" rel="noopener" href="${esc(r.wa)}">ابعتها على الواتساب</a>` });
  else say(r.sent ? (done || "اتحفظ ✅") + " والمريض هيوصله رسالة على الواتساب." : done || "اتحفظ ✅");
};
const again = async () => {
  try { await SB.reload(); } catch (e) { }
  if (SB.view() === "book") { await load(); drawBook(); } else if (SB.view() === "home") await clinicHome(SB.body());
};
SB.acts.bk = async (what, id, btn) => {
  const b = seen.get(+id); if (!b) return;
  if (what === "move") return whenPane(b);
  if (what === "cancel") return cancelPane(b);
  if (what === "note") return notePane(b);
  if (what === "delete") { if (await sure("تمسح الحجز ده خالص؟", "امسحه")) run(btn, async () => { await post("book", { do: "status", id: b.id, what: "delete" }); say("اتمسح"); await again(); }); return; }
  if (what === "noshow" && !await sure("تسجّل إن المريض ماحضرش؟", "أيوه", { danger: false })) return;
  run(btn, async () => { const r = await ask2({ do: "status", id: b.id, what }); if (!r) return; told(r, what === "confirm" ? "اتأكد ✅" : "اتحفظ ✅"); await again(); });
};
function cancelPane(b) {
  const p = pane({ title: "إلغاء الحجز", cls: "small", html: () => `<p><span data-raw>${esc(b.name)} · ${esc(b.doctor)}</span> · ${esc(b.dayText)} · ${esc(whenOf(b))}</p>${fld("reason", "السبب (بيوصل للمريض، اختياري)", "", { max: 200, ph: "مثلًا: الدكتور عنده ظرف طارئ" })}`,
    foot: () => `<button type="button" class="btn danger" data-do="go">الغي الحجز</button><button type="button" class="btn ghost" data-do="paneClose">لأ، خليه</button>`,
    acts: { go: btn => run(btn, async () => { const r = await ask2({ do: "status", id: b.id, what: "cancel", reason: SB.read(p.el).reason }); await p.close(true); told(r, "اتلغى."); await again(); }) } });
}
function notePane(b) {
  const p = pane({ title: "ملاحظة على الحجز", cls: "small", html: () => fld("note", "ليك ولفريقك بس، المريض مابيشوفهاش", b.staffNote, { area: 4, max: 400 }),
    foot: () => `<button type="button" class="btn" data-do="go">احفظ</button>`,
    acts: { go: btn => run(btn, async () => { await post("book", { do: "note", id: b.id, note: SB.read(p.el).note }); await p.close(true); say("اتحفظ ✅"); await again(); }) } });
}

/* ---------- picking a day and a time (a new booking, or moving one) ---------- */
const whenHtml = f => {
  if (!f.data) return `<div class="sm-load"><i></i> بنشوف المواعيد...</div>`;
  const mode = f.data.mode, d = f.data.days.find(x => x.d === f.day), WHY = { full: "مليان", off: "مش شغال", closed: "إجازة", past: "خلص" };
  const note = x => WHY[x.state] || (mode === "turn" ? "الدور " + fmt(x.turn) : mode === "time" ? plural(x.times.length, "ميعاد واحد", "ميعادين", "مواعيد", "ميعاد") : "");
  return `<div class="sm-f"><label>اليوم</label><div class="ck-days">${f.data.days.slice(0, 30).map(x => `<button type="button" class="ck-d ${x.state}${x.d === f.day ? " on" : ""}" data-do="pkDay:${x.d}"><b>${esc(x.w)}</b><span>${fmt(x.n)} ${esc(x.m)}</span><small>${note(x)}</small></button>`).join("")}</div>
      <input type="date" value="${esc(f.day)}" min="${today()}" data-ch="pkDate" aria-label="يوم تاني"></div>
    ${mode === "time" ? `<div class="sm-f"><label>الميعاد</label><div class="ck-times">${d && d.times.length ? d.times.map(t => `<button type="button" class="${t.v === f.time ? "on" : ""}" data-do="pkTime:${t.v.replace(":", ".")}">${esc(t.t)}</button>`).join("") : '<small class="sm-hint">مفيش مواعيد فاضية في اليوم ده. تقدر تكتب ميعاد بنفسك.</small>'}</div>
        <label for="pkOwn">أو اكتب ميعاد</label><input type="time" id="pkOwn" value="${d && d.times.some(t => t.v === f.time) ? "" : esc(f.time)}" data-ch="pkOwn"></div>`
      : mode === "turn" ? `<p class="sm-hint">${d && d.state === "open" ? "هياخد الدور رقم " + fmt(d.turn) + (d.hours ? " (" + esc(d.hours) + ")" : "") : f.day ? "اليوم ده مش متاح للمرضى، ولو حجزت فيه هياخد الدور اللي بعده." : ""}</p>`
      : `<div class="sm-f"><label>الوقت (اختياري)</label>${SB.seg("pkPer", [["", "أي وقت"], ["am", "الصبح"], ["pm", "بعد الضهر"]], f.period)}<label for="pkOwn">أو ميعاد محدد</label><input type="time" id="pkOwn" value="${esc(f.time)}" data-ch="pkOwn"></div>`}`;
};
const whenActs = (f, draw) => ({ acts: { pkDay: d => { f.day = d; f.time = ""; draw(); }, pkTime: t => { f.time = t.replace(".", ":"); draw(); }, pkPer: v => { f.period = v || ""; draw(); } },
  ch: { pkDate: v => { if (v) { f.day = v; f.time = ""; draw(); } }, pkOwn: v => { f.time = v; draw(); } } });
const loadWhen = async (f, draw, keep) => {
  f.data = null; draw();
  const r = await get("book", { view: "free", p: f.p, ...(f.id ? { id: f.id } : {}) });
  f.data = r; const open = r.days.find(x => x.state === "open" || x.state === "ask");
  if (!keep || !r.days.some(x => x.d === f.day)) f.day = open ? open.d : r.days[0].d;
  f.time = ""; draw();
};
function whenPane(b) {
  if (!b.p) return say("الدكتور ده اتمسح. الغي الحجز وسجّله من جديد عند دكتور تاني.", true);
  const f = { p: b.p, id: b.id, day: b.day, time: "", period: "", data: null };
  let h;
  const p = pane({ title: b.time || b.turn ? "غيّر الميعاد" : "حدد ميعاد", cls: "mid", html: () => `<p><span data-raw>${esc(b.name)} · ${esc(b.doctor)}</span> · ${esc(b.dayText)} · ${esc(whenOf(b))}</p>${whenHtml(f)}`,
    foot: () => `<button type="button" class="btn" data-do="go">احفظ الميعاد</button><button type="button" class="btn ghost" data-do="paneClose">إلغاء</button>` });
  h = whenActs(f, () => p.draw()); p.ch = h.ch; Object.assign(p, { acts: { ...h.acts, go: btn => run(btn, async () => {
    if (!f.day) throw new Error("اختار اليوم.");
    if (f.data && f.data.mode === "time" && !f.time) throw new Error("اختار الميعاد.");
    const r = await ask2({ do: "status", id: b.id, what: "move", day: f.day, time: f.time }); if (!r) return; await p.close(true); told(r, "اتحدد الميعاد ✅"); await again();
  }) } });
  loadWhen(f, () => p.draw(), !!b.day).catch(e => say(e.message, true));
}
SB.acts.bkAdd = async btn => run(btn, async () => {
  const r = await get("book", { view: "docs" }), list = r.docs.filter(x => !x.hidden);
  if (!list.length) { say("ضيف دكتور الأول."); SB.show("doctors"); return; }
  const f = { p: list[0].id, v: list[0].visits[0] ? list[0].visits[0].id : 0, name: "", phone: "", note: "", day: "", time: "", period: "", data: null };
  const doc = () => list.find(x => x.id === f.p);
  const p = pane({ title: "حجز جديد", cls: "mid", dirty: () => !!(f.name || f.phone),
    html: () => `<div class="sm-form">
      <div class="sm-2"><div class="sm-f"><label>الدكتور</label><select data-ch="adDoc">${list.map(x => `<option value="${x.id}"${x.id === f.p ? " selected" : ""} data-raw>${esc(x.name)}</option>`).join("")}</select></div>
      <div class="sm-f"><label>نوع الزيارة</label><select data-ch="adVisit">${doc().visits.map(v => `<option value="${v.id}"${v.id === f.v ? " selected" : ""} data-raw>${esc(v.n)} · ${mny(v.price)}</option>`).join("")}</select></div></div>
      ${whenHtml(f)}
      <div class="sm-2"><div class="sm-f"><label>اسم المريض</label><input type="text" maxlength="80" value="${esc(f.name)}" data-in="ad:name"></div><div class="sm-f"><label>موبايله</label><input type="tel" inputmode="tel" dir="ltr" maxlength="20" value="${esc(f.phone)}" data-in="ad:phone" placeholder="01xxxxxxxxx"></div></div>
      <div class="sm-f"><label>ملاحظة (اختياري)</label><input type="text" maxlength="400" value="${esc(f.note)}" data-in="ad:note"></div></div>`,
    foot: () => `<button type="button" class="btn" data-do="go">سجّل الحجز</button><button type="button" class="btn ghost" data-do="paneClose">إلغاء</button>` });
  const h = whenActs(f, () => p.draw());
  p.inp = { ad: (v, k) => { f[k] = v; } };
  p.ch = { ...h.ch, adDoc: v => { f.p = +v; f.v = doc().visits[0] ? doc().visits[0].id : 0; loadWhen(f, () => p.draw()).catch(e => say(e.message, true)); }, adVisit: v => { f.v = +v; } };
  p.acts = { ...h.acts, go: b => run(b, async () => {
    const mode = f.data && f.data.mode;
    if (mode === "time" && !f.time) throw new Error("اختار الميعاد.");
    const kind = mode === "time" ? "time" : mode === "turn" ? "turn" : "ask";
    const x = await ask2({ do: "add", p: f.p, v: f.v, day: f.day, time: f.time, period: f.period, kind, name: f.name, phone: f.phone, note: f.note });
    if (!x) return; await p.close(true); told(x, "اتسجّل الحجز ✅"); await again();
  }) };
  await loadWhen(f, () => p.draw());
});

/* ---------- a closed day ---------- */
SB.acts.bkOff = btn => run(btn, () => offPane());
async function offPane(after) {
  const r = await get("book", { view: "docs" });
  const f = { p: 0, day: today(), cancel: true };
  let result = null;
  const p = pane({ title: "قفل يوم", cls: "small", html: () => result ? result : `<div class="sm-form">
      <div class="sm-f"><label>مين؟</label><select data-ch="ofP"><option value="0"${f.p === 0 ? " selected" : ""}>العيادة كلها</option>${r.docs.map(d => `<option value="${d.id}"${d.id === f.p ? " selected" : ""} data-raw>${esc(d.name)}</option>`).join("")}</select></div>
      <div class="sm-f"><label>يوم إيه؟</label><input type="date" value="${esc(f.day)}" min="${today()}" data-ch="ofD"></div>
      ${SB.tog("cancel", f.cancel, "الغي حجوزات اليوم ده وابلّغ المرضى", "لو شيلت العلامة، اليوم بيتقفل على الحجز الجديد بس", 'data-ch="ofC"')}</div>`,
    foot: () => result ? `<button type="button" class="btn" data-do="paneClose">تمام</button>` : `<button type="button" class="btn" data-do="go">اقفل اليوم</button><button type="button" class="btn ghost" data-do="paneClose">إلغاء</button>`,
    ch: { ofP: v => { f.p = +v; }, ofD: v => { f.day = v; }, ofC: v => { f.cancel = v; } },
    acts: { go: b => run(b, async () => {
      if (!f.day) throw new Error("اختار اليوم.");
      const x = await post("book", { do: "dayoff", p: f.p, day: f.day, off: true, cancel: f.cancel });
      const l = x.cancelled || [];
      if (!l.length) { await p.close(true); say("اتقفل اليوم ✅"); }
      else {
        result = `<p>اتقفل ${esc(dayName(f.day))}، واتلغى ${plural(l.length, "حجز واحد", "حجزين", "حجوزات", "حجز")}.${x.sent ? " المرضى هيوصلهم رسالة على الواتساب." : " واتساب العيادة مش مربوط، فابعتلهم من موبايلك:"}</p>
          <div class="sm-list">${l.map(y => `<div class="sm-row"><div class="grow"><b data-raw>${esc(y.name)}</b><small dir="ltr">${esc(y.phone)}</small></div>${y.wa ? `<a class="btn sm" target="_blank" rel="noopener" href="${esc(y.wa)}">ابعتله</a>` : ""}</div>`).join("")}</div>`;
        p.draw();
      }
      await again(); if (after) after();
    }) } });
}

/* ================= «الحجوزات» ================= */
let tab = "today", q = "", pg = 1, L = null, qT = 0;
const TABS = [["today", "النهارده"], ["requests", "طلبات"], ["upcoming", "جاية"], ["past", "اللي فات"], ["cancelled", "ملغية"], ["all", "الكل"]];
const load = async () => { L = await get("book", { view: "list", tab, q, page: pg }); pg = L.page; };
const EMPTY = { today: "مفيش حجوزات النهارده.", requests: "مفيش طلبات مستنية ردك ✅", upcoming: "مفيش حجوزات جاية.", past: "لسه مفيش حجوزات عدّت.", cancelled: "مفيش حجوزات ملغية.", all: "لسه مفيش حجوزات. ابعت لينك الحجز لمرضاك." };
const listHtml = () => {
  if (!L.rows.length) return `<div class="sm-empty"><p>${q ? "مفيش حجز بالكلام ده." : EMPTY[tab]}</p></div>`;
  return `${L.rows.map(card).join("")}<div class="sm-pg">${SB.pgNav(L.page - 1, L.pages, "bkPg", SB.pgFrom(L.page - 1, 10, L.total) + " حجز")}</div>`;
};
function drawBook() {
  if (SB.view() !== "book" || !L) return;
  const c = L.counts, n = k => k === "today" ? c.today : k === "requests" ? c.requests : k === "upcoming" ? c.upcoming : 0;
  SB.body().innerHTML = `<section class="card"><div class="row"><h3>الحجوزات</h3><span class="space"></span><button type="button" class="btn sm" data-do="bkAdd">${ico("plus")} حجز جديد</button><button type="button" class="btn ghost sm" data-do="bkOff">قفل يوم</button></div>
    ${c.unmarked ? `<p class="sm-hint">فيه ${plural(c.unmarked, "حجز واحد فات", "حجزين فاتوا", "حجوزات فاتت", "حجز فات")} ومتعلّمش «تم الكشف» ولا «ماحضرش». هتلاقيهم في «اللي فات».</p>` : ""}
    <div class="sm-seg ck-tabs" role="tablist">${TABS.map(t => `<button type="button" role="tab" aria-selected="${t[0] === tab}" class="${t[0] === tab ? "on" : ""}" data-do="bkTab:${t[0]}">${t[1]}${n(t[0]) ? `<em>${fmt(n(t[0]))}</em>` : ""}</button>`).join("")}</div>
    <div class="sm-f"><input type="search" value="${esc(q)}" data-in="bkQ" placeholder="دوّر بالاسم أو رقم الموبايل أو رقم الحجز" aria-label="بحث"></div>
    <div data-u="list">${listHtml()}</div></section>`;
}
const drawList = () => { const e = SB.body().querySelector('[data-u="list"]'); if (e && L) e.innerHTML = listHtml(); };
V.book = {
  async open(body, a) { if (a && TABS.some(t => t[0] === a)) { tab = a; pg = 1; q = ""; } await load(); drawBook(); },
  acts: {
    bkTab: (k, el) => run(el, async () => { tab = k; pg = 1; await load(); drawBook(); }),
    bkPg: (d, el) => run(el, async () => { pg = Math.max(1, pg + +d); await load(); drawList(); const e = SB.body().querySelector('[data-u="list"]'); if (e && e.getBoundingClientRect().top < 0) e.scrollIntoView({ behavior: "smooth", block: "start" }); })
  },
  inp: { bkQ: v => { clearTimeout(qT); qT = setTimeout(() => run(null, async () => { q = v.trim(); pg = 1; await load(); if (SB.view() === "book") drawList(); }), 350); } }
};

/* ================= the clinic's home ================= */
async function clinicHome(body) {
  const [h, l] = await Promise.all([get("home").catch(() => null), get("book", { view: "list", tab: "today" })]);
  if (SB.view() !== "home") return;
  const s = st(), c = l.counts, steps = s.steps || [], done = steps.filter(x => x.done).length, must = steps.filter(x => x.must && !x.done);
  const num = (t, n, k, hot) => `<button type="button" class="${hot && n ? "hot" : ""}" data-do="tab:book:${k}"><small>${t}</small><b>${fmt(n)}</b></button>`;
  body.innerHTML = `${SB.notes()}${SB.rentCard()}
    ${s.status !== "live" || must.length ? `<section class="card sm-steps"><div class="row"><h3>خطوات تجهيز العيادة</h3><span class="space"></span><b>${fmt(done)} من ${fmt(steps.length)}</b></div><div class="sm-bar" role="progressbar" aria-valuenow="${done}" aria-valuemin="0" aria-valuemax="${steps.length}"><i style="width:${Math.round(done / Math.max(1, steps.length) * 100)}%"></i></div><div class="sm-steps-l">${steps.map(SB.stepRow).join("")}</div>${!must.length && s.status === "draft" ? `<button type="button" class="btn" data-do="submit">خلصت المطلوب: ابعته للمراجعة</button>` : ""}</section>` : ""}
    ${s.wa && s.wa.linked ? "" : `<div class="sm-rc y"><span>⚠️</span><div><b>واتساب العيادة مش مربوط</b><small style="display:block">تأكيد الحجز والتذكير مابيوصلوش للمريض لوحدهم. تنبيه كل حجز بيوصلك إنت على الواتساب من رقم Sellybot.</small></div><button type="button" class="btn sm" data-do="ext:wa">اربطه</button></div>`}
    <div class="ck-nums">${num("حجوزات النهارده", c.today, "today")}${num("طلبات مستنية ردك", c.requests, "requests", true)}${num("حجوزات جاية", c.upcoming, "upcoming")}${c.unmarked ? num("فاتت ومتعلّمتش", c.unmarked, "past", true) : ""}</div>
    <section class="card"><div class="row"><h3>النهارده</h3><span class="space"></span><button type="button" class="btn sm" data-do="bkAdd">${ico("plus")} حجز جديد</button><button type="button" class="btn ghost sm" data-do="bkOff">قفل يوم</button></div>
      ${l.rows.length ? l.rows.map(card).join("") + (l.total > l.rows.length ? `<button type="button" class="btn ghost sm" data-do="tab:book:today">شوف الكل (${fmt(l.total)})</button>` : "") : `<div class="sm-empty"><p>مفيش حجوزات النهارده.</p></div>`}</section>
    ${h ? `<section class="card"><h3>زوار صفحة الحجز</h3><div class="sm-nums"><div><small>النهارده</small><b>${fmt(h.today.visitors)}</b></div><div><small>آخر 7 أيام</small><b>${fmt(h.week.visitors)}</b></div><div><small>آخر 30 يوم</small><b>${fmt(h.month.visitors)}</b></div></div>
      <div class="row"><button type="button" class="btn ghost sm" data-do="copy:${encodeURIComponent(s.url)}">${ico("copy")} انسخ لينك الحجز</button><button type="button" class="btn ghost sm" data-do="qr:${encodeURIComponent(s.url)}:${encodeURIComponent(s.name)}">كود QR للعيادة</button></div></section>` : ""}`;
}
SB.clinicHome = clinicHome;

/* ================= «الدكاترة» ================= */
let DOCS = null, docPg = 0;
const MODE = { time: "مواعيد بالساعة", turn: "بالدور", ask: "طلبات حجز بس" };
function drawDocs() {
  if (SB.view() !== "doctors" || !DOCS) return;
  const l = DOCS.docs, n = Math.max(1, Math.ceil(l.length / 10)); docPg = Math.min(n - 1, Math.max(0, docPg));
  SB.body().innerHTML = `<section class="card"><div class="row"><div><h3>الدكاترة والخدمات</h3><p class="sub">كل دكتور أو خدمة (حجامة، تحاليل، تمريض) بسعره وأيامه. التخصصات بتترتّب من «التخصصات».</p></div><span class="space"></span><button type="button" class="btn sm" data-do="dcNew">${ico("plus")} ضيف دكتور أو خدمة</button></div>
    ${l.length ? l.slice(docPg * 10, docPg * 10 + 10).map(d => `<div class="ck-doc">${d.pic ? `<img src="${esc(d.pic)}" alt="">` : `<span class="ck-av" aria-hidden="true">🩺</span>`}<div class="grow">
        <div class="ck-h"><b data-raw>${esc(d.name)}</b>${d.svc ? '<span class="sm-pill">خدمة</span>' : ""}${d.hidden ? '<span class="sm-pill">مخفي</span>' : ""}${d.sched.mode === "ask" ? '<span class="sm-pill y">طلبات بس</span>' : ""}</div>
        <p data-raw>${esc([d.title, d.specName].filter(Boolean).join(" · "))}</p>
        <p data-raw>${d.visits.map(v => esc(v.n) + " " + (DOCS.prices ? mny(v.price) : "")).join(" · ")}</p>
        <p>${d.sched.mode === "ask" ? "مفيش مواعيد: المريض بيبعت طلب حجز باليوم اللي يناسبه." : esc(d.hours)}</p>
        ${d.sched.mode === "ask" ? "" : `<p>${d.next ? "أقرب ميعاد: " + esc(d.next) : "مفيش ميعاد فاضي قريب: المريض بيبعت طلب حجز."}</p>`}
        <div class="ck-acts"><button type="button" class="btn ghost sm" data-do="dcEdit:${d.id}">${ico("pen")} عدّل</button></div></div></div>`).join("") + (n > 1 ? `<div class="sm-pg">${SB.pgNav(docPg, n, "dcPg", SB.pgFrom(docPg, 10, l.length) + " دكتور")}</div>` : "")
      : `<div class="sm-empty"><p>ضيف أول دكتور: اسمه، وسعر الكشف، وأيامه.</p><div class="row"><button type="button" class="btn" data-do="dcNew">${ico("plus")} ضيف دكتور</button></div></div>`}</section>`;
}
const loadDocs = async () => { DOCS = await get("book", { view: "docs" }); };
V.doctors = {
  async open(body, a) { await loadDocs(); drawDocs(); if (a === "new") docPane(0); },
  acts: { dcNew: () => docPane(0), dcEdit: id => docPane(+id), dcPg: d => { docPg += +d; drawDocs(); } }
};
function docPane(id) {
  const d = id ? DOCS.docs.find(x => x.id === id) : null; if (id && !d) return;
  const sc = d ? d.sched : { mode: "time", days: {}, slot: 30, cap: 1, max: 0, off: [], phone: "" }, en = !!DOCS.en;
  const f = {
    name: d ? d.name : "", title: d ? d.title : "", spec: d ? d.spec : (DOCS.specs[0] ? DOCS.specs[0].id : -1), specName: "", descr: d ? d.descr : "", nameEn: d ? d.nameEn : "", titleEn: d ? d.titleEn : "", descrEn: d ? d.descrEn : "",
    images: d ? d.images.slice() : [], pic: d ? d.pic : "", visits: d ? d.visits.map(v => ({ n: v.n, en: v.en, price: v.price })) : [{ n: "كشف", en: "", price: "" }],
    mode: sc.mode === "ask" && !d ? "time" : sc.mode, days: JSON.parse(JSON.stringify(sc.days || {})), slot: sc.slot, cap: sc.cap, max: sc.max || "", off: (sc.off || []).slice(), phone: sc.phone || "", hidden: d ? d.hidden : false, svc: d ? !!d.svc : false };
  if (!d && !f.spec) f.spec = -1;
  if (d && !d.spec) f.spec = 0;
  const gone = []; let dirty = false;
  const field = (k, label, x, hint) => `<div class="sm-f"><label>${label}</label><input value="${esc(f[k])}" data-in="df:${k}" ${x || ""}>${hint ? `<small class="sm-hint">${hint}</small>` : ""}</div>`;
  const area = (k, label, x) => `<div class="sm-f"><label>${label}</label><textarea rows="3" maxlength="4000" data-in="df:${k}" ${x || ""}>${esc(f[k])}</textarea></div>`;
  const daysHtml = () => ORDER.map(k => { const per = f.days[k]; return `<div class="ck-day">${SB.tog("", !!per, WD[k], "", `data-ch="dfDay:${k}"`)}${per ? per.map((r, i) => `<div class="ck-per"><span>من</span><input type="time" value="${esc(r[0])}" data-ch="dfT:${k}:${i}:0" aria-label="${WD[k]} من"><span>لـ</span><input type="time" value="${esc(r[1])}" data-ch="dfT:${k}:${i}:1" aria-label="${WD[k]} لحد">${per.length > 1 ? `<button type="button" class="sm-ic sm" data-do="dfDel:${k}:${i}" aria-label="شيل الفترة">${ico("x")}</button>` : ""}</div>`).join("") + (per.length < 3 ? `<button type="button" class="btn ghost sm" data-do="dfAdd:${k}">+ فترة تانية</button>` : "") : ""}</div>`; }).join("");
  const html = () => `<div class="sm-form">
      <section class="card"><h3>${f.svc ? "الخدمة" : "الدكتور"}</h3>${SB.tog("", f.svc, "دي خدمة مش دكتور", "زي الحجامة أو التحاليل أو التمريض: الصفحة بتعرض اسمها والخدمات اللي جواها، ومابتقولش عليها «دكتور»", 'data-ch="dfSvc"')}<div class="ck-pic">${f.pic ? `<img src="${esc(f.pic)}" alt="">` : `<span class="ck-av" aria-hidden="true">🩺</span>`}<div class="row"><button type="button" class="btn ghost sm" data-do="dfPic">${ico("img")} ${f.pic ? "غيّر الصورة" : "ارفع صورة"}</button>${f.pic ? `<button type="button" class="btn ghost sm" data-do="dfNoPic">شيلها</button>` : ""}</div></div>
        <div class="sm-2">${f.svc ? field("name", "اسم الخدمة <em>مطلوب</em>", 'maxlength="150" placeholder="جلسات الحجامة"') + field("title", "سطر تحت الاسم", 'maxlength="80" placeholder="بأدوات معقمة لمرة واحدة"') : field("name", "اسم الدكتور <em>مطلوب</em>", 'maxlength="150" placeholder="د. أحمد فؤاد"') + field("title", "اللقب", 'maxlength="80" placeholder="استشاري طب الأسنان"')}</div>
        <div class="sm-2"><div class="sm-f"><label>التخصص</label><select data-ch="dfSpec">${DOCS.specs.map(s => `<option value="${s.id}"${s.id === f.spec ? " selected" : ""} data-raw>${esc(s.name)}</option>`).join("")}<option value="-1"${f.spec === -1 ? " selected" : ""}>+ تخصص جديد</option><option value="0"${f.spec === 0 ? " selected" : ""}>من غير تخصص</option></select></div>${f.spec === -1 ? field("specName", "اسم التخصص", 'maxlength="80" placeholder="أسنان"') : ""}</div>
        ${f.svc ? area("descr", "تفاصيل الخدمة (اختياري)", 'placeholder="بتفيد في إيه، والتجهيز قبلها"') : area("descr", "نبذة عن الدكتور (اختياري)", 'placeholder="خبرته والشهادات"')}
        ${en ? `<div class="sm-2">${field("nameEn", "الاسم بالإنجليزي", 'dir="ltr" maxlength="150"')}${field("titleEn", "اللقب بالإنجليزي", 'dir="ltr" maxlength="80"')}</div>${area("descrEn", "النبذة بالإنجليزي", 'dir="ltr"')}` : ""}</section>
      <section class="card"><h3>${f.svc ? "الخدمات وأسعارها" : "الكشف وسعره"}</h3>${f.visits.map((v, i) => `<div class="ck-vis"><input type="text" maxlength="40" value="${esc(v.n)}" data-in="dfV:${i}:n" placeholder="كشف" aria-label="نوع الزيارة">${en ? `<input type="text" dir="ltr" maxlength="40" value="${esc(v.en || "")}" data-in="dfV:${i}:en" placeholder="Visit" aria-label="بالإنجليزي">` : ""}<input type="text" class="pr" inputmode="decimal" value="${esc(v.price)}" data-in="dfV:${i}:price" placeholder="السعر ج" aria-label="السعر">${f.visits.length > 1 ? `<button type="button" class="sm-ic sm" data-do="dfVx:${i}" aria-label="شيله">${ico("x")}</button>` : ""}</div>`).join("")}
        ${f.visits.length < 10 ? `<button type="button" class="btn ghost sm" data-do="dfVa">${f.svc ? "+ خدمة تانية" : "+ نوع زيارة (استشارة، إعادة...)"}</button>` : ""}</section>
      <section class="card"><h3>المواعيد</h3>${SB.seg("dfMode", [["time", MODE.time], ["turn", MODE.turn], ["ask", MODE.ask]], f.mode)}
        <p class="sm-hint">${f.mode === "time" ? "المريض بيختار يوم وساعة، وكل ميعاد بيتقفل لما يتملي." : f.mode === "turn" ? "المريض بيختار اليوم وياخد رقم دور، وبيعرف مواعيد الدكتور." : "مفيش مواعيد: المريض بيبعت طلب باليوم اللي يناسبه، وبيوصلك على الواتساب عشان تتواصل معاه."}</p>
        ${f.mode === "ask" ? "" : `${daysHtml()}<button type="button" class="btn ghost sm" data-do="dfCopy">انسخ مواعيد أول يوم لكل الأيام المختارة</button>
          ${f.mode === "time" ? `<div class="sm-2">${sel("مدة الكشف", "slot", [[10, "10 دقايق"], [15, "ربع ساعة"], [20, "20 دقيقة"], [30, "نص ساعة"], [45, "45 دقيقة"], [60, "ساعة"]].concat([10, 15, 20, 30, 45, 60].includes(f.slot) ? [] : [[f.slot, fmt(f.slot) + " دقيقة"]]), f.slot)}${sel("كام مريض في الميعاد الواحد", "cap", [1, 2, 3, 4, 5, 6, 8, 10].concat([1, 2, 3, 4, 5, 6, 8, 10].includes(f.cap) ? [] : [f.cap]).map(x => [x, fmt(x)]), f.cap)}</div>` : ""}
          ${field("max", "أقصى عدد مرضى في اليوم", 'inputmode="numeric"', f.mode === "turn" ? "فاضي أو صفر = 30" : "فاضي أو صفر = على قد المواعيد")}`}</section>
      <section class="card"><h3>التنبيهات والظهور</h3>${field("phone", "رقم واتساب الدكتور (اختياري)", 'inputmode="tel" dir="ltr" maxlength="20" placeholder="01xxxxxxxxx"', "كل حجز عنده بيوصله على الرقم ده، غير رقم العيادة.")}
        ${SB.tog("", f.hidden, "مخفي من الصفحة", "مابيظهرش للمرضى، وحجوزاته القديمة بتفضل", 'data-ch="dfHide"')}
        ${f.off.length ? `<div class="sm-f"><label>أيام مش شغال فيها</label><div class="ck-off">${f.off.map((k, i) => `<span>${esc(dayName(k))}<button type="button" class="sm-ic sm" data-do="dfOffX:${i}" aria-label="افتح اليوم">${ico("x")}</button></span>`).join("")}</div></div>` : ""}</section></div>`;
  const p = pane({ title: d ? (f.svc ? "عدّل الخدمة" : "عدّل الدكتور") : "دكتور أو خدمة جديدة", cls: "wide", dirty: () => dirty, html,
    foot: () => `<button type="button" class="btn" data-do="dfSave">${d ? "احفظ" : "ضيف"}</button>${d ? `<span class="space"></span><button type="button" class="btn danger sm" data-do="dfDelDoc">امسحه</button>` : ""}` });
  const touch = () => { dirty = true; };
  const redraw = () => { dirty = true; p.draw(); };
  // the selects the server's numbers come from (SB.sel writes data-k)
  p.el.addEventListener("change", e => { const s = e.target.closest("select[data-k]"); if (s && (s.dataset.k === "slot" || s.dataset.k === "cap")) { f[s.dataset.k] = +s.value; touch(); } });
  p.inp = { df: (v, k) => { f[k] = v; touch(); }, dfV: (v, i, k) => { f.visits[+i][k] = v; touch(); } };
  p.ch = {
    dfSpec: v => { f.spec = +v; redraw(); },
    dfDay: (on, k) => { if (on) { const first = ORDER.map(x => f.days[x]).find(Boolean); f.days[k] = first ? JSON.parse(JSON.stringify(first)) : [["17:00", "21:00"]]; } else delete f.days[k]; redraw(); },
    dfT: (v, k, i, j) => { f.days[k][+i][+j] = v; touch(); },
    dfSvc: v => { f.svc = v; if (v && !d && f.visits.length === 1 && f.visits[0].n === "كشف") f.visits[0].n = ""; redraw(); },
    dfHide: v => { f.hidden = v; touch(); }
  };
  p.acts = {
    dfMode: v => { f.mode = v; redraw(); },
    dfAdd: k => { const last = f.days[k][f.days[k].length - 1]; f.days[k].push([last[1] || "17:00", "23:00"]); redraw(); },
    dfDel: (k, i) => { f.days[k].splice(+i, 1); redraw(); },
    dfCopy: () => { const first = ORDER.map(x => f.days[x]).find(Boolean); if (!first) return say("اختار يوم الأول.", true); ORDER.forEach(k => { if (f.days[k]) f.days[k] = JSON.parse(JSON.stringify(first)); }); redraw(); say("اتنسخت ✅"); },
    dfVa: () => { f.visits.push({ n: f.svc || f.visits.some(v => v.n === "استشارة") ? "" : "استشارة", en: "", price: "" }); redraw(); },
    dfVx: i => { f.visits.splice(+i, 1); redraw(); },
    dfOffX: i => { f.off.splice(+i, 1); redraw(); },
    dfPic: async b => { const [file] = await SB.pick(false); if (file) run(b, async () => { const im = await SB.upload(file, 0, f.name); gone.push(...f.images); f.images = [im.path]; f.pic = SB.src(im.path); redraw(); }); },
    dfNoPic: () => { gone.push(...f.images); f.images = []; f.pic = ""; redraw(); },
    dfSave: b => run(b, async () => {
      if (f.name.trim().length < 2) throw new Error(f.svc ? "اكتب اسم الخدمة." : "اكتب اسم الدكتور.");
      const visits = f.visits.map(v => ({ n: v.n.trim(), en: (v.en || "").trim(), price: SB.num(v.price) })).filter(v => v.n);
      if (!visits.length || visits.some(v => v.price < 1)) throw new Error(f.svc ? "اكتب اسم كل خدمة وسعرها." : "اكتب سعر الكشف.");
      if (f.spec === -1 && !f.specName.trim()) throw new Error("اكتب اسم التخصص.");
      if (f.mode !== "ask") {
        const days = Object.values(f.days); if (!days.length) throw new Error("اختار أيام الدكتور، أو «طلبات حجز بس».");
        if (days.some(l => l.some(r => !r[0] || !r[1] || (r[1] !== "00:00" && r[1] <= r[0])))) throw new Error("فيه فترة ميعاد نهايتها قبل بدايتها أو فاضية.");
      }
      const body = { do: "doctor", id, name: f.name.trim(), title: f.title.trim(), svc: f.svc, spec: f.spec > 0 ? f.spec : 0, specName: f.spec === -1 ? f.specName.trim() : "", descr: f.descr.trim(), hidden: f.hidden, images: f.images, visits,
        sched: { mode: f.mode, days: f.days, slot: f.slot, cap: f.cap, max: SB.num(f.max), off: f.off, phone: f.phone.trim() } };
      if (en) Object.assign(body, { nameEn: f.nameEn.trim(), titleEn: f.titleEn.trim(), descrEn: f.descrEn.trim() });
      const r = await post("book", body);
      for (const x of gone) if (!f.images.includes(x)) try { await post("image-del", { path: x }); } catch (e) { }
      dirty = false; DOCS = r.data; await p.close(true); say("اتحفظ ✅"); try { await SB.reload(); } catch (e) { } drawDocs();
    }),
    dfDelDoc: async b => {
      const msg = d.coming ? `<b>عند الدكتور ده ${plural(d.coming, "حجز واحد جاي", "حجزين جايين", "حجوزات جاية", "حجز جاي")}.</b> الحجوزات مش هتتلغي لوحدها: لو مش هيحضر، الغيها أو غيّرها الأول. تمسحه؟` : "تمسح الدكتور ده؟";
      if (await sure(msg, "امسحه")) run(b, async () => { await post("prod-del", { ids: [id] }); dirty = false; await p.close(true); say("اتمسح"); try { await SB.reload(); } catch (e) { } await loadDocs(); drawDocs(); });
    }
  };
}

/* ================= the pages a shop shares with a clinic ================= */
// «بيانات العيادة»: no orders or returns cards (a missing part keeps what's saved: ShopLook.CleanSettings), no shop kind, a clinic's words
const info0 = V.info.open;
V.info.open = async function (body) {
  await info0.call(this, body);
  if (!isC()) return;
  const at = k => body.querySelector(`[data-k="${k}"]`), card = k => { const e = at(k); return e && e.closest("section.card"); };
  ["order.min", "returnsDays"].forEach(k => { const c = card(k); if (c) c.remove(); });
  const biz = at("i.biz"); if (biz) biz.closest(".sm-f").hidden = true;
  const lab = (k, t) => { const e = at(k); const l = e && body.querySelector(`label[for="${e.id}"]`); if (l) l.firstChild.nodeValue = t; };
  lab("legal.seller", "اسم العيادة أو الشركة"); lab("legal.phone", "رقم العيادة"); lab("legal.address", "عنوان العيادة"); lab("contact.hours", "مواعيد العيادة"); lab("contact.address", "عنوان العيادة");
  const h = at("contact.hours"); if (h) h.placeholder = "من 5 العصر لـ 10 بالليل";
  const lg = card("legal.seller"); if (lg) { const s = lg.querySelector("p.sub"); if (s) s.textContent = "بتظهر في آخر صفحة العيادة، عشان المريض يعرف هو بيحجز عند مين."; }
  const va = at("vacation.on"); if (va) { const t = va.closest("label").lastElementChild; t.innerHTML = 'العيادة في إجازة<small>المرضى بيشوفوا الدكاترة ومايقدروش يحجزوا لحد اليوم ده. الحجوزات اللي في الإجازة مابتتلغيش لوحدها: الغيها من «الحجوزات» أو «قفل يوم».</small>'; }
  const vm = card("vacation.on"); if (vm) vm.querySelectorAll("label").forEach(l => { if (/رسالة للزباين|رسالة للمرضى/.test(l.textContent)) l.firstChild.nodeValue = l.firstChild.nodeValue.replace(/للزباين|للمرضى/, "للمرضى"); });
};
// «شكل الصفحة»: a clinic's page has no product sections, badges or trust bar
if (SB.lookX) { const G = SB.lookX.G; ["secs", "badges", "trust"].forEach(k => { const v = G[k]; if (v) Object.defineProperty(G, k, { get: () => isC() ? undefined : v, enumerable: true, configurable: true }); }); }
// «الموظفين»: what has no meaning in a clinic isn't offered (the shipping and returns ticks, their ready roles)
const tcss = D.createElement("style"); tcss.textContent = `body.sm-clinic .toggle:has([data-ch="perm:ship"]),body.sm-clinic .toggle:has([data-ch="perm:returns"]),body.sm-clinic [data-do="role:orders,ship"],body.sm-clinic [data-do="role:orders,returns"],body.sm-clinic [data-do="role:products"],body.sm-clinic .sm-vb,body.sm-clinic .sm-steps .sm-vh[href*="reels"]{display:none!important}`; D.head.appendChild(tcss);

/* ================= «إعدادات الحجز» ================= */
let S0 = null, setDirty = false;
function drawSet() {
  if (SB.view() !== "bookset" || !S0) return; const s = S0.set;
  const opts = (list, v, u) => list.some(o => o[0] === v) ? list : list.concat([[v, fmt(v) + u]]);
  SB.body().innerHTML = `<div class="sm-form" data-form>
    <section class="card"><h3>الحجز</h3>
      ${SB.tog("auto", s.auto, "الحجز يتأكد لوحده", "المريض اللي يختار ميعاد يتحجزله على طول. لو قفلتها، الحجز بيستنى تأكيدك.")}
      ${SB.tog("request", s.request, "لو مفيش ميعاد مناسب، المريض يبعت طلب حجز", "بيختار اليوم اللي يناسبه، وبيوصلك على الواتساب عشان تتواصل معاه.")}
      <div class="sm-2">${sel("الحجز متاح قدام لحد", "ahead", opts([[7, "أسبوع"], [14, "أسبوعين"], [30, "شهر"], [60, "شهرين"]], s.ahead, " يوم"), s.ahead)}${sel("آخر وقت للحجز قبل الميعاد", "lead", opts([[0, "لحد الميعاد نفسه"], [30, "قبلها بنص ساعة"], [60, "قبلها بساعة"], [120, "قبلها بساعتين"], [180, "قبلها بـ 3 ساعات"], [720, "قبلها بـ 12 ساعة"], [1440, "قبلها بيوم"]], s.lead, " دقيقة"), s.lead)}</div>
      <div class="sm-2">${sel("المريض يقدر يلغي أو يغيّر ميعاده لحد", "cancel", opts([[0, "لحد الميعاد نفسه"], [1, "قبله بساعة"], [3, "قبله بـ 3 ساعات"], [6, "قبله بـ 6 ساعات"], [12, "قبله بـ 12 ساعة"], [24, "قبله بيوم"]], s.cancel, " ساعة"), s.cancel)}${sel("تذكير المريض بميعاده", "remind", opts([[0, "من غير تذكير"], [1, "قبلها بساعة"], [3, "قبلها بـ 3 ساعات"], [6, "قبلها بـ 6 ساعات"], [12, "قبلها بـ 12 ساعة"], [24, "قبلها بيوم"]], s.remind, " ساعة"), s.remind)}</div></section>
    <section class="card"><h3>تنبيهات الحجز</h3><div class="sm-f"><label for="bsPhone">رقم الواتساب اللي يوصله كل حجز</label><input type="tel" id="bsPhone" inputmode="tel" dir="ltr" maxlength="20" data-k="phone" value="${esc(s.phone)}" placeholder="${esc(S0.account || "01xxxxxxxxx")}"><small class="sm-hint">فاضي = رقم حسابك${S0.account ? " (" + esc(S0.account) + ")" : ""}. وكل دكتور تقدر تحط رقمه من صفحته فيوصله حجوزاته. التنبيهات بتوصل حتى لو واتساب العيادة مش مربوط (من رقم Sellybot).</small></div>
      ${sel("تقرير كل يوم على الواتساب", "daily", [[-1, "من غير تقرير"], [7, "الساعة 7 الصبح"], [8, "الساعة 8 الصبح"], [9, "الساعة 9 الصبح"], [10, "الساعة 10 الصبح"], [11, "الساعة 11 الصبح"], [12, "الساعة 12 الضهر"]], s.daily === undefined ? 9 : s.daily)}<p class="sm-hint">حجوزات اليوم وطلبات الحجز اللي مستنية تكلّمهم، على نفس الرقم. وكل دكتور ليه رقم بيوصله تقريره هو.</p>
      ${S0.wa ? `<p class="sm-hint">✓ تأكيد الحجز والتذكير بيوصلوا للمريض من واتساب العيادة.</p>` : `<div class="sm-rc y"><span>⚠️</span><div><b>واتساب العيادة مش مربوط</b><small style="display:block">المريض مش هيوصله تأكيد ولا تذكير لوحده.</small></div><button type="button" class="btn sm" data-do="ext:wa">اربطه</button></div>`}</section>
    <section class="card"><div class="row"><h3>أيام العيادة قافلة</h3><span class="space"></span><button type="button" class="btn ghost sm" data-do="bkOff2">قفل يوم</button></div>
      ${s.off.length ? `<div class="ck-off">${s.off.map(k => `<span>${esc(dayName(k))}<button type="button" class="sm-ic sm" data-do="bsOpen:${k}" aria-label="افتح اليوم">${ico("x")}</button></span>`).join("")}</div>` : `<p class="sm-hint">مفيش أيام مقفولة.</p>`}
      <p class="sm-hint">إجازة طويلة؟ من «بيانات العيادة» ← «إجازة».</p></section>
    <div class="row"><button type="button" class="btn" data-do="bsSave">احفظ</button></div></div>`;
  SB.body().querySelector("[data-form]").addEventListener("input", () => { setDirty = true; });
}
const loadSet = async () => { S0 = await get("book", { view: "docs" }); };
const readSet = () => { const d = SB.read(SB.body().querySelector("[data-form]")); return { auto: d.auto, request: d.request, ahead: +d.ahead, lead: +d.lead, cancel: +d.cancel, remind: +d.remind, daily: +d.daily, phone: d.phone }; };
V.bookset = {
  async open() { setDirty = false; await loadSet(); drawSet(); },
  async leave() { if (!setDirty) return true; if (!await sure("فيه تعديلات ماتحفظتش. تسيبها؟", "سيبها")) return false; setDirty = false; return true; },
  acts: {
    bsSave: b => run(b, async () => { const r = await post("book", { do: "set", set: readSet() }); S0 = r.data; setDirty = false; say("اتحفظ ✅"); drawSet(); }),
    bkOff2: b => run(b, () => offPane(async () => { await loadSet(); drawSet(); })),
    bsOpen: (k, b) => run(b, async () => { await post("book", { do: "dayoff", p: 0, day: k, off: false }); await loadSet(); drawSet(); say("اليوم رجع مفتوح ✅"); })
  }
};
})();
