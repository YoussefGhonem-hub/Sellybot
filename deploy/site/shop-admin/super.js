/* The admin's page for the rented stores (SellyStore, api/shop-admin.ashx): opening it step by step, reviewing a store before customers
   see it, changes of name/link/logo, reports, what failed. admin.html mounts its parts: «المتاجر المؤجرة»'s tabs (list, issues, setup)
   and the stores waiting for review on «طلبات الاشتراك»: SbShops.open({ list, issues, setup, review }, { toast, counts, tab, go }).
   (2026-12-13, the user: every list 10 a page) «كل المتاجر», «🚩 بلاغات الزباين» and «اللي فشل» come 10 a page from the server (ShopSuper.All):
   every call, the POSTs too, carries ?page=&q=&rp=&fp= (&own=1: Sellybot's own stores in place of the merchants'); the numbers on top are d.sum; the queue to review (d.review) is paged here,
   and so are a store's products in its box (?id=&products=1&page=&q=). SbShops.pgHtml is the pager for brands-admin.js / domain-admin.js. */
(() => {
"use strict";
const D = document, esc = s => String(s == null ? "" : s).replace(/[&<>"']/g, c => "&#" + c.charCodeAt(0) + ";"), fmt = n => Number(n || 0).toLocaleString("ar-EG", { maximumFractionDigits: 1 });
const day = t => t ? new Date(t).toLocaleDateString("ar-EG", { day: "numeric", month: "short", year: "numeric" }) : "—", ago = t => { const m = Math.round((Date.now() - new Date(t)) / 6e4); return !t ? "—" : m < 60 ? "من " + fmt(Math.max(1, m)) + " دقيقة" : m < 1440 ? "من " + fmt(Math.round(m / 60)) + " ساعة" : "من " + fmt(Math.round(m / 1440)) + " يوم"; };
let root = null, X = null, d = null, worker = null, key = "", filt = "", asked = false, own = false, page = 1, rp = 1, fp = 1, rvP = 1, chP = 1, seq = 0, qT = null;
const API = "api/shop-admin.ashx";
// the pages on screen, on every call to the list (GET and POST)
const listQs = () => "?page=" + page + "&q=" + encodeURIComponent(filt.trim()) + "&rp=" + rp + "&fp=" + fp + (own ? "&own=1" : "");
// admin.html's pager (.st-pg): ‹ › around the page numbers, «١–١٠ من ٢٣ <unit>»
const pgHtml = (cur, pages, total, say) => {
  if (total <= 10) return total ? '<span class="hint">' + say(total) + "</span>" : "";
  const nums = [], btn = (p, t, dis) => '<button type="button" data-pg="' + p + '"' + (p === cur && !t ? ' class="on" aria-current="page"' : "") + (dis ? " disabled" : "") + ">" + (t || fmt(p)) + "</button>";
  for (let p = 1; p <= pages; p++) if (p === 1 || p === pages || Math.abs(p - cur) <= 1) nums.push(p); else if (nums[nums.length - 1] !== 0) nums.push(0);
  return btn(cur - 1, "› السابق", cur === 1) + nums.map(p => p ? btn(p) : '<span class="gap">…</span>').join("") + btn(cur + 1, "التالي ‹", cur === pages) + '<span class="hint">' + fmt((cur - 1) * 10 + 1) + "–" + fmt(Math.min(total, cur * 10)) + " من " + say(total) + "</span>";
};
const slice = (l, p) => l.slice((p - 1) * 10, p * 10), fit = (p, n) => Math.max(1, Math.min(p, Math.ceil(n / 10) || 1));
async function call(body, qs) { const r = await fetch(API + (qs == null ? listQs() : qs), body ? { method: "POST", credentials: "same-origin", headers: { "X-Requested-With": "fetch", "Content-Type": "application/json" }, body: JSON.stringify(body) } : { credentials: "same-origin", headers: { "X-Requested-With": "fetch" } }); let j = null; try { j = await r.json(); } catch (e) { } if (!r.ok) { const e = new Error(j && j.message || (r.status === 401 ? "سجّل دخول تاني." : "حصلت مشكلة، جرّب تاني.")); e.status = r.status; throw e; } return j; }
const ST = { draft: ["بيجهّز", ""], review: ["مستني مراجعتك", "warn"], live: ["شغال", "ok"], closed: ["مقفول", "err"] };
const TN = {};
const FL = { order: "طلب فشل", page: "صفحة وقعت", image: "صورة ماترفعتش", wa: "رسالة واتساب ماوصلتش", chat: "شات المتجر" };
const card = (t, sub, h) => `<div class="card anim" style="margin-bottom:14px"><h3>${t}</h3>${sub ? `<p class="sub">${sub}</p>` : ""}${h}</div>`;
const step = (n, ok, t, h) => `<li class="sp-st ${ok ? "ok" : ""}"><i>${ok ? "✓" : fmt(n)}</i><div><b>${t}</b>${h}</div></li>`;
// (2026-12-01, the user: the page was too crowded) each part draws in its own place: P.list «المتاجر», P.issues «البلاغات والمشاكل»,
// P.setup «التشغيل» (tabs in admin.html), and P.review = the stores waiting for review, on «طلبات الاشتراك». A part not mounted is skipped.
const P = {};
function draw() {
  const s = d.settings, list = d.shops, sm = d.sum || {}; (s.templates || []).forEach(t => { TN[t.id] = t.name; }); const q0 = d.review || [], wait = q0.filter(x => x.status === "review"), chg = q0.filter(x => x.change && x.status === "live"), rep = d.reports, tpls = s.templates || [], open = tpls.filter(t => t.open).length;
  page = d.page || 1; rp = d.rp || 1; fp = d.fp || 1; rvP = fit(rvP, wait.length); chP = fit(chP, chg.length);
  if (P.list) P.list.innerHTML = `<div class="kpis">${[["🏪", "متاجر شغالة", fmt(sm.live), "من " + fmt(sm.all), ""], ["⏳", "مستنية مراجعتك", fmt(wait.length + chg.length), "في «طلبات الاشتراك» ←", "goRev"], ["🧾", "أوردرات 30 يوم", fmt(sm.orders30), fmt(sm.visits30) + " زيارة", ""], ["🚩", "بلاغات جديدة", fmt(sm.reports), fmt(sm.fails) + " مشكلة في 7 أيام ←", "tab:issues"]].map(k => `<div class="card kpi${k[4] ? " sp-kl" : ""}"${k[4] ? ` data-a="${k[4]}" role="button" tabindex="0"` : ""}><div class="k-top"><span class="k-label">${k[1]}</span><span class="k-ic">${k[0]}</span></div><div class="k-val">${k[2]}</div><div class="k-sub">${k[3]}</div></div>`).join("")}</div>
  ${card(own ? "متاجر Sellybot" : "متاجر التجار", own ? "المتاجر التجريبية اللي بتعرض القوالب، ومتاجر حسابات الأدمن." : "", `<div class="seg" style="margin-bottom:10px"><button type="button" data-a="own:0"${own ? "" : ' class="on"'}>التجار <small>${fmt(sm.all)}</small></button><button type="button" data-a="own:1"${own ? ' class="on"' : ""}>متاجر Sellybot <small>${fmt(sm.own)}</small></button></div><input type="search" id="spQ" value="${esc(filt)}" placeholder="دوّر بالاسم أو اللينك أو الإيميل" style="margin-bottom:10px"><div class="tbl-wrap"><table><thead><tr><th>المتجر</th><th>الحالة</th><th>الإيجار</th><th>المنتجات</th><th>أوردرات 30 يوم</th><th>زيارات 30 يوم</th><th></th></tr></thead><tbody>${list.map(x => `<tr><td><b>${esc(x.name)}</b>${x.demo ? ' <span class="pill info">تجريبي</span>' : ""}${x.tester ? ' <span class="pill info">تجربة</span>' : ""}<div class="hint ltr" dir="ltr">${esc(x.slug)} · ${esc(x.email)}</div></td><td><span class="pill ${ST[x.status][1]}">${ST[x.status][0]}</span>${x.status === "live" && !x.open ? ' <span class="pill err">موقوف</span>' : ""}${x.reports ? ` <span class="pill warn">🚩 ${fmt(x.reports)}</span>` : ""}</td><td>${x.inPlan ? "جوه الباقة" : x.inFree && !x.on ? "🎁 مجاني لحد " + day(x.free) : x.until ? (x.days >= 0 ? "باقي " + fmt(x.days) + " يوم" : "خلص " + day(x.until)) : x.free ? "المجاني خلص " + day(x.free) : "—"}${x.wipe ? ' <span class="pill err">عدّى 90 يوم</span>' : ""}</td><td>${fmt(x.products)}</td><td>${fmt(x.orders30)}</td><td>${fmt(x.visits30)}</td><td class="sp-acts"><button class="btn ghost sm" data-a="one:${x.id}">افتح</button>${x.status === "closed" ? `<button class="btn ghost sm" data-a="reopen:${x.id}">🔓 افتحه تاني</button>` : `<button class="btn ghost sm sp-close" data-a="close:${x.id}">🔒 اقفل</button>`}</td></tr>`).join("") || `<tr><td colspan="7" class="hint">${filt.trim() ? "مفيش متجر بالاسم ده." : "لسه مفيش متاجر."}</td></tr>`}</tbody></table></div><div class="st-pg" data-pg-of="list">${pgHtml(page, d.pages || 1, d.total || 0, k => fmt(k) + " متجر")}</div>`)}`;
  if (P.review) P.review.innerHTML = `${wait.length ? card("🏪 متاجر مستنية مراجعتك", "راجع المتجر قبل ما الزباين يشوفوه.", slice(wait, rvP).map(x => `<div class="sp-row"><div class="grow"><b>${esc(x.name)}</b> <span class="hint ltr" dir="ltr">${esc(x.slug)}.${esc(d.domain)}</span><div class="hint">${esc(x.email)} · ${fmt(x.products)} منتج · اتبعت ${ago(x.submitted)}</div></div><button class="btn sm" data-a="one:${x.id}">راجعه</button></div>`).join("") + `<div class="st-pg" data-pg-of="rv">${pgHtml(rvP, Math.ceil(wait.length / 10), wait.length, k => fmt(k) + " متجر")}</div>`) : ""}
  ${chg.length ? card("✏️ تغييرات في متاجر شغالة محتاجة موافقة", "", slice(chg, chP).map(x => `<div class="sp-row"><div class="grow"><b>${esc(x.name)}</b><div class="hint">${[x.pendName && "الاسم الجديد: " + esc(x.pendName), x.pendSlug && "اللينك الجديد: " + esc(x.pendSlug), !x.pendName && !x.pendSlug && "لوجو جديد"].filter(Boolean).join(" · ")}</div></div><button class="btn sm" data-a="one:${x.id}">شوفه</button></div>`).join("") + `<div class="st-pg" data-pg-of="ch">${pgHtml(chP, Math.ceil(chg.length / 10), chg.length, k => fmt(k) + " تغيير")}</div>`) : ""}`;
  if (P.issues) P.issues.innerHTML = rep.length || d.fails.length || d.rtotal || d.ftotal ? `${rep.length ? card("🚩 بلاغات الزباين", "", rep.map(r => `<div class="sp-row"><div class="grow"><b>${esc(r.name)}</b> <span class="pill warn">${esc({ fraud: "نصب أو طلب ماوصلش", fake: "منتج مقلّد", banned: "منتج ممنوع", other: "حاجة تانية" }[r.reason] || r.reason)}</span><div class="hint" style="white-space:pre-line">${esc(r.text)}</div><div class="hint">${esc(r.contact)} · <span dir="ltr">${esc(r.page)}</span> · ${ago(r.at)}</div></div><button class="btn ghost sm" data-a="one:${r.store}">المتجر</button><button class="btn ghost sm" data-a="rep:${r.id}">خلصت</button></div>`).join("") + `<div class="st-pg" data-pg-of="rp">${pgHtml(rp, d.rpages || 1, d.rtotal || 0, k => fmt(k) + " بلاغ")}</div>`) : ""}
  ${d.fails.length ? card("اللي فشل في آخر 7 أيام", "", `<div class="tbl-wrap"><table><thead><tr><th>امتى</th><th>المتجر</th><th>إيه</th><th>التفاصيل</th></tr></thead><tbody>${d.fails.map(f => `<tr><td>${ago(f.at)}</td><td>${esc(f.name)}</td><td>${esc(FL[f.what] || f.what)}</td><td class="hint">${esc(f.detail)}</td></tr>`).join("")}</tbody></table></div><div class="st-pg" data-pg-of="fp">${pgHtml(fp, d.fpages || 1, d.ftotal || 0, k => fmt(k) + " مشكلة")}</div>`) : ""}`
    : '<div class="card"><div class="empty"><span class="e-ic">🎉</span>مفيش بلاغات جديدة، ومفيش حاجة فشلت في آخر 7 أيام.</div></div>';
  if (P.setup) P.setup.innerHTML = card("تشغيل المتاجر", "الخطوات بالترتيب. التجار مش بيشوفوا حاجة لحد آخر خطوة.", `<ol class="sp-steps">
    ${step(1, worker && worker.ok, "الـ Worker على Cloudflare", `<p class="hint">افتح Cloudflare ← Workers ← الـ Worker بتاع <span dir="ltr">${esc(d.domain)}</span> ← Edit code، وحط آخر نسخة من <span dir="ltr">deploy/store-worker/worker.js</span>. وفي Settings ← Variables and Secrets ضيف Secret اسمه <b dir="ltr">SHOP_KEY</b> بالقيمة دي:</p><div class="sp-key">${key ? `<input type="text" class="ltr" dir="ltr" readonly value="${esc(key)}"><button class="btn ghost sm" data-a="cpk">نسخ</button>` : `<button class="btn ghost sm" data-a="key">${s.key ? "اعرض المفتاح" : "اعمل مفتاح"}</button>`}${s.key ? '<button class="btn ghost sm" data-a="fresh">مفتاح جديد</button>' : ""}<button class="btn sm" data-a="worker">جرّب الاتصال</button></div>${worker ? `<p class="msg ${worker.ok ? "ok" : "err"}">${worker.ok ? "الـ Worker شغال ووصل لينا ✅" : "مش تمام (" + esc(worker.code || "") + "): " + esc(String(worker.answer || "").slice(0, 200))}</p>` : ""}`)}
    ${step(2, s.img === "r2", "صور المتاجر على R2", `<p class="hint">${s.img === "r2" ? "الصور الجديدة بتروح على R2." : "دلوقتي الصور على السيرفر بتاعنا. اعمل Bucket في R2 اسمه sellystore-images، واربطه بالـ Worker باسم IMAGES، وبعدين دوس هنا."} على السيرفر ${fmt(d.images.disk)}، على R2 ${fmt(d.images.r2)}، الكل ${fmt(d.images.mb)} ميجا.</p><button class="btn ghost sm" data-a="img:${s.img === "r2" ? "disk" : "r2"}">${s.img === "r2" ? "ارجع للسيرفر" : "جرّب R2 وشغّله"}</button>`)}
    ${step(3, +s.price > 0, "سعر إيجار المتجر في الشهر", `<div class="sp-key"><input type="number" min="0" step="10" class="ltr" id="spPrice" value="${+s.price || ""}" placeholder="مثلًا 250"><span>ج.م</span><button class="btn ghost sm" data-a="price">احفظ</button></div><p class="hint">من غير سعر التاجر يقدر يجهّز متجره، بس مايقدرش يطلب الإيجار.</p>`)}
    ${step(4, open > 0, "القوالب", `<div class="sp-tpl">${tpls.map(t => `<label class="${t.there ? "" : "dim"}"><input type="checkbox" data-c="tpl:${t.id}" ${t.open ? "checked" : ""} ${t.there ? "" : "disabled"}> ${esc(TN[t.id] || t.id)}${t.there ? "" : " (لسه)"}</label>`).join("")}</div><p class="hint">اللي عليه علامة بس هو اللي التاجر يقدر يختاره.</p>`)}
    ${step(5, !!s.testers, "تجار التجربة", `<div class="sp-key"><input type="text" class="ltr" dir="ltr" id="spTest" value="${esc((s.testers || "").split(",").filter(Boolean).join(", "))}" placeholder="slug1, slug2"><button class="btn ghost sm" data-a="testers">احفظ</button></div><p class="hint">لينكات متاجرهم في Sellybot (slug) أو إيميلاتهم، بينهم فاصلة. دول بس اللي هيشوفوا «متجري». <label class="switch" style="margin-top:6px"><input type="checkbox" data-c="adm" ${s.admin ? "checked" : ""}><span class="tg"></span><span>يظهر لحسابات الأدمن كمان</span></label></p>`)}
    ${step(6, s.on, "افتحها لكل التجار", `<label class="switch"><input type="checkbox" data-c="on" ${s.on ? "checked" : ""}><span class="tg"></span><span>${s.on ? "مفتوحة لكل التجار" : "مقفولة: تجار التجربة بس"}</span></label>`)}
  </ol>`);
  if (X.counts) X.counts({ review: wait.length + chg.length, reports: sm.reports || 0, fails: sm.fails || 0 });
}
// the list again with the pages on screen (a newer answer wins)
async function reload() { const my = ++seq; try { const r = await call(); if (my === seq) { d = r; draw(); } } catch (e) { X.toast(e.message, true); } }
async function run(b, fn) { if (b) b.disabled = true; try { const r = await fn(); if (r && r.shops) { seq++; d = r; draw(); } return r; } catch (e) { X.toast(e.message, true); } finally { if (b && b.isConnected) b.disabled = false; } }
const prods = l => l.map(p => `<figure>${p.img ? `<img src="${esc(p.img)}" alt="" loading="lazy">` : "<span>من غير صورة</span>"}<figcaption><b>${esc(p.name)}</b>${fmt(p.price)} ج${p.hidden ? " · مخفي" : ""}<small>${esc(p.descr)}</small></figcaption></figure>`).join("");
/* ---------- one store: what the admin checks before customers see it ---------- */
async function one(id) {
  let o; try { o = await call(null, "?id=" + id); } catch (e) { return X.toast(e.message, true); } const row = d.shops.find(x => x.id === id) || {};
  const m = D.createElement("div"); m.className = "sp-m"; const close = () => { m.remove(); D.removeEventListener("keydown", esck); }; const esck = e => { if (e.key === "Escape") close(); }; D.addEventListener("keydown", esck);
  const good = o.test.filter(t => t.ok).length, kv = (a, b) => b ? `<div><span>${a}</span><b dir="auto">${esc(b)}</b></div>` : "";
  m.innerHTML = `<div class="card"><div class="row"><h3>${esc(o.name)} <span class="pill ${ST[o.status][1]}">${ST[o.status][0]}</span></h3><span class="space"></span><button class="btn ghost sm" data-m="pv">افتح المعاينة</button><a class="btn ghost sm" href="${esc(o.url)}" target="_blank" rel="noopener">المنشور</a><button class="btn ghost sm" data-m="x">✕</button></div>
    ${o.flags.length ? `<div class="sp-fl">${o.flags.map(f => `<p>⚠️ ${esc(typeof f === "string" ? f : f.t || f.text || JSON.stringify(f))}</p>`).join("")}</div>` : '<p class="msg ok">الفحص التلقائي ماطلّعش حاجة مشكوك فيها.</p>'}
    ${o.change ? `<div class="sp-fl"><p>${[o.pendName && "اسم جديد: " + esc(o.pendName), o.pendSlug && "لينك جديد: <bdi>" + esc(o.pendSlug) + "</bdi>", o.logoNew && `لوجو جديد: <img src="${esc(o.logoNew)}" alt="" style="height:48px;vertical-align:middle;background:#fff;border-radius:8px;padding:4px">`].filter(Boolean).join("<br>")}</p><button class="btn sm" data-m="chY">وافق على التغيير</button> <button class="btn ghost sm" data-m="chN">ارفضه</button></div>` : ""}
    <div class="sp-kv">${kv("الإيميل", o.email)}${kv("باقة Sellybot", o.plan)}${kv("القالب", TN[o.template] || o.template)}${kv("موبايل", o.contact.phone)}${kv("واتساب", o.contact.wa)}${kv("البايع", o.legal.seller)}${kv("عنوانه", o.legal.address)}${kv("رقمه", o.legal.phone)}${kv("سجل تجاري", o.legal.reg)}${kv("ضريبي", o.legal.tax)}${kv("فيسبوك", o.social.fb)}${kv("إنستجرام", o.social.ig)}${kv("الأقسام", o.cats.join("، "))}${kv("الإيجار", o.service.inPlan ? "جوه الباقة" : o.service.inFree && !o.service.on ? "🎁 مجاني لحد " + day(o.service.free) : o.service.until ? "لحد " + day(o.service.until) : o.service.free ? "اليومين المجانيين خلصوا " + day(o.service.free) : "مش متفعّل (أول فتح بيدّيه يومين ببلاش)")}</div>
    <details open><summary>المنتجات (${fmt(o.count)})</summary>${o.count > 10 ? '<input type="search" data-pq placeholder="🔍 دوّر باسم المنتج" aria-label="دوّر في المنتجات" style="margin-top:10px">' : ""}<div class="sp-pr">${prods(o.products)}</div><div class="st-pg" data-ppg>${pgHtml(1, o.ppages || Math.ceil(o.count / 10), o.count, k => fmt(k) + " منتج")}</div></details>
    <details><summary>اختبار البوت${o.test.length ? ": " + fmt(good) + " من " + fmt(o.test.length) : " (لسه ماتعملش)"}</summary>${o.test.map(t => `<p class="sp-q ${t.ok ? "ok" : "bad"}"><b>${t.ok ? "✓" : "✕"} ${esc(t.q)}</b><br>${esc(t.a)}${t.ok ? "" : `<br><small>كان المفروض: ${esc(t.want)}</small>`}</p>`).join("")}</details>
    <details><summary>خطوات التجهيز</summary><ul>${o.steps.map(s => `<li>${s.done ? "✅" : s.must ? "❌" : "▫️"} ${esc(s.t)}</li>`).join("")}</ul></details>
    <div class="sp-ac">${o.status === "review" ? '<button class="btn" data-m="ok">وافق وافتحه للزباين</button><button class="btn ghost" data-m="no">رجّعه بملاحظات</button>' : ""}${o.status === "closed" ? '<button class="btn" data-m="reopen">افتحه تاني</button>' : '<button class="btn ghost" data-m="close" style="color:var(--err)">اقفل المتجر</button>'}<span class="space"></span><input type="number" class="ltr" id="spDays" placeholder="أيام" style="width:90px"><button class="btn ghost sm" data-m="grant">زوّد أيام إيجار</button></div>
    <div class="sp-why" hidden><textarea rows="3" maxlength="400" placeholder="اكتب السبب، صاحب المتجر هيشوفه"></textarea><button class="btn sm" data-m="whyGo">ابعت</button></div></div>`;
  // its products, 10 a page from the server (the search too)
  let pq = "", pqT = null, pseq = 0;
  const prodPage = async p => {
    const my = ++pseq; let r; try { r = await call(null, "?id=" + id + "&products=1&page=" + p + "&q=" + encodeURIComponent(pq)); } catch (e) { return X.toast(e.message, true); } if (my !== pseq) return;
    m.querySelector(".sp-pr").innerHTML = r.products.length ? prods(r.products) : '<p class="hint">مفيش منتج بالاسم ده.</p>';
    m.querySelector("[data-ppg]").innerHTML = pgHtml(r.page, r.pages, r.total, k => fmt(k) + " منتج");
  };
  m.addEventListener("input", e => { if (!e.target.matches("[data-pq]")) return; pq = e.target.value.trim(); clearTimeout(pqT); pqT = setTimeout(() => prodPage(1), 350); });
  let whyFor = ""; const askWhy = w => { whyFor = w; const e = m.querySelector(".sp-why"); e.hidden = false; e.querySelector("textarea").focus(); };
  m.onclick = async e => {
    if (e.target === m) return close();
    const pb = e.target.closest("[data-ppg] [data-pg]"); if (pb) { if (!pb.disabled) { await prodPage(+pb.dataset.pg); const t = m.querySelector("details"); if (t && t.getBoundingClientRect().top < 0) t.scrollIntoView({ behavior: "smooth", block: "start" }); } return; }
    const b = e.target.closest("[data-m]"); if (!b) return; const k = b.dataset.m, act = async (body, msg) => { const r = await run(b, () => call({ id, ...body })); if (r) { if (r.wa && /^(approve|reject|close)$/.test(body.a)) X.toast({ approve: "اتفتح ✅", reject: "رجّعناه للتعديل", close: "اتقفل" }[body.a] + "، بس رسالة الواتساب مش هتوصل لصاحبه: " + r.wa, true); else X.toast(msg); close(); } };   /* r.wa: why no WhatsApp message can go (ShopSuper.Tell) */
    if (k === "x") close(); else if (k === "pv") { const r = await run(b, () => call({ a: "preview", id })); if (r) open(r.url, "_blank", "noopener"); }
    else if (k === "ok") act({ a: "approve" }, "اتفتح ✅ وبعتنا لصاحبه على الواتساب."); else if (k === "no") askWhy("reject"); else if (k === "close") askWhy("close"); else if (k === "reopen") act({ a: "reopen" }, "اتفتح تاني.");
    else if (k === "chY") act({ a: "change", ok: true }, "اتغيّر ✅"); else if (k === "chN") askWhy("change"); else if (k === "grant") { const n = +m.querySelector("#spDays").value; if (!n) return X.toast("اكتب عدد الأيام.", true); act({ a: "grant", days: n }, "اتزوّدت ✅"); }
    else if (k === "whyGo") { const why = m.querySelector(".sp-why textarea").value.trim(); if (why.length < 3) return X.toast("اكتب السبب.", true); act(whyFor === "change" ? { a: "change", ok: false, why } : { a: whyFor, why }, whyFor === "close" ? "اتقفل، وبعتنا السبب لصاحبه." : whyFor === "reject" ? "رجّعناه، وبعتنا لصاحبه السبب على الواتساب." : "اتبعت لصاحب المتجر."); }
  };
  D.body.appendChild(m);
}
const A = {
  own(v) { own = v === "1"; page = 1; reload(); },
  one: id => one(+id), key: b => run(b, async () => { key = (await call({ a: "key" })).key; d.settings.key = true; draw(); }), fresh: async b => { if (!(await sbConfirm("ولازم تحط الجديد في الـ Worker.", { title: "المفتاح القديم هيقف فورًا", ok: "اعمل مفتاح جديد", no: "سيبه", danger: true }))) return; run(b, async () => { key = (await call({ a: "key", fresh: true })).key; worker = null; draw(); }); }, cpk: async () => { try { await navigator.clipboard.writeText(key); X.toast("اتنسخ"); } catch (e) { X.toast("انسخه بإيدك.", true); } }, worker: b => run(b, async () => { worker = await call({ a: "worker" }); draw(); }), img: (m, b) => run(b, () => call({ a: "img", mode: m })),
  goRev: () => X.go && X.go("reqs"), tab: n => X.tab && X.tab(n),
  // (2026-12-01) close / open again right from «كل المتاجر», like the store's box: the reason goes to the owner (in «متجري» and on WhatsApp)
  close: async (id, b) => {
    const x = d.shops.concat(d.review || []).find(y => y.id === +id) || {};
    const why = await sbPrompt("الزباين هيشوفوا «المتجر ده مقفول»، وصاحبه مش هيقدر يعدّل فيه. السبب ده هيظهرله في «متجري» وبيوصله على الواتساب.", "", { title: "تقفل «" + (x.name || "المتجر") + "»؟", multiline: true, required: true, max: 400, ok: "اقفل المتجر", no: "رجوع", danger: true, placeholder: "مثلًا: المتجر بيبيع منتجات ممنوعة", check: v => v.trim().length < 3 ? "اكتب السبب." : null });
    if (!why) return; const r = await run(b, () => call({ a: "close", id: +id, why: why.trim() })); if (r) X.toast("اتقفل 🔒 وبعتنا السبب لصاحبه.");
  },
  reopen: async (id, b) => {
    const x = d.shops.concat(d.review || []).find(y => y.id === +id) || {};
    if (!(await sbConfirm("بيرجع زي ما كان قبل القفل: لو كان شغال، الزباين يقدروا يفتحوه تاني طالما إيجاره أو أيامه المجانية لسه شغالة، ولو كان لسه بيجهّز، صاحبه يكمّل تجهيزه.", { title: "تفتح «" + (x.name || "المتجر") + "» تاني؟", ok: "افتحه", no: "رجوع" }))) return;
    const r = await run(b, () => call({ a: "reopen", id: +id })); if (r) X.toast("اتفتح تاني 🔓");
  },
  price: b => run(b, () => call({ a: "settings", price: +D.getElementById("spPrice").value || 0 })).then(r => r && X.toast("اتحفظ ✅")), testers: b => run(b, () => call({ a: "settings", testers: D.getElementById("spTest").value.split(/[,،\s]+/).filter(Boolean).join(",") })).then(r => r && X.toast("اتحفظ ✅")), rep: (id, b) => run(b, () => call({ a: "report", report: +id }))
};
// one listener set per place (the parts live in two pages)
function wire(el) {
  if (el._sp) return; el._sp = true;
  el.addEventListener("click", e => {
    const pb = e.target.closest("[data-pg-of] [data-pg]");
    if (pb) {
      if (pb.disabled) return; const k = pb.closest("[data-pg-of]").dataset.pgOf, v = +pb.dataset.pg, top = pb.closest(".card");
      if (k === "rv") { rvP = v; draw(); } else if (k === "ch") { chP = v; draw(); } else { if (k === "list") page = v; else if (k === "rp") rp = v; else fp = v; reload(); }
      const t = top && top.isConnected ? top : el; if (t.getBoundingClientRect().top < 0) t.scrollIntoView({ behavior: "smooth", block: "start" });
      return;
    }
    const b = e.target.closest("[data-a]"); if (!b) return; const [n, ...a] = b.dataset.a.split(":"); A[n](...a, b); });
  el.addEventListener("keydown", e => { if ((e.key === "Enter" || e.key === " ") && e.target.matches(".sp-kl")) { e.preventDefault(); e.target.click(); } });
  // the search goes to the server (page 1); the box keeps its focus and caret when the list comes back
  el.addEventListener("input", e => { if (e.target.id === "spQ") { filt = e.target.value; clearTimeout(qT); qT = setTimeout(async () => { page = 1; await reload(); const q = D.getElementById("spQ"); if (q && D.activeElement !== q) { const p = q.value.length; q.focus(); q.setSelectionRange(p, p); } }, 350); } });
  el.addEventListener("change", async e => { const c = e.target.dataset.c; if (!c) return; if (c === "on" && e.target.checked && !(await sbConfirm("كل التجار هيشوفوا «متجري» من دلوقتي.", { title: "تفتح «متجري» للكل؟", ok: "افتحها", no: "لسه" }))) { e.target.checked = false; return; } if (c === "on" || c === "adm") run(null, () => call({ a: "settings", [c === "on" ? "on" : "admin"]: e.target.checked })); else if (c.startsWith("tpl:")) { run(null, () => call({ a: "settings", tpl: c.slice(4), open: e.target.checked })); } });
}
window.SbShops = {
  pgHtml,
  // parts: { list, issues, setup, review } (an element alone = list, as before); ctx: { toast, counts({review, reports, fails}), tab(name), go(page) }
  async open(parts, ctx) {
    X = Object.assign(X || {}, ctx); if (parts && parts.nodeType) parts = { list: parts };
    const mine = Object.keys(parts).filter(k => parts[k]); mine.forEach(k => { P[k] = parts[k]; wire(parts[k]); });
    if (!d) mine.forEach(k => { if (k !== "review") P[k].innerHTML = '<div class="card hint">بنجيب المتاجر...</div>'; });
    try { const my = ++seq, r = await call(); if (my === seq) { d = r; draw(); } if (!asked && d && d.settings.key && P.setup) { asked = true; call({ a: "worker" }).then(w => { worker = w; draw(); }).catch(() => { }); } }
    catch (e) { mine.forEach(k => { P[k].innerHTML = k === "review" ? "" : `<div class="card hint">${esc(e.message)}</div>`; }); }
  }
};
})();
