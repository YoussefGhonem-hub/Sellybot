/* معرض: a showroom. Pieces to look at and ask about, never to buy here: no cart and no checkout (the engine's SH.cat), the prices only
   when the owner shows them (NOPR). Each piece has a label like a gallery's (its size, what it's made of), and the visitor gathers pieces
   in «قايمة الاستفسار» and sends them all in one WhatsApp message. */
(() => {
const F = { c: "all", so: "", n: 24 };
const t = T.maarad = {
  id: "maarad",
  f: "family=El+Messiri:wght@400;500;600;700&family=IBM+Plex+Sans+Arabic:wght@300;400;500;600&family=Cormorant+Garamond:wght@500;600;700&family=IBM+Plex+Sans:wght@400;500;600",
  fd: ["'El Messiri',serif", "'Cormorant Garamond',Georgia,serif"], ft: ["'IBM Plex Sans Arabic',Tahoma,sans-serif", "'IBM Plex Sans',Arial,sans-serif"],
  tk: { light: { bg: "#f5f2ec", fg: "#1e1b17", mut: "#675f54", line: "#e2dbcf", line2: "#bfb5a4", card: "#fffdf9", ac: "#6f4524", hi: "#a88347", r: "2px", rl: "3px" }, dark: { bg: "#12110f", fg: "#efe9df", mut: "#a99f90", line: "#2b2723", line2: "#4c453c", card: "#1a1815", ac: "#c9a46a", hi: "#d9b97f", r: "2px", rl: "3px" } },
  sw: ["#6f4524", "#2f4a43", "#5a5f6b", "#1e1b17"]
};
const LK = () => BOOT.look, SH = BOOT.shop, has2 = v => !!(v && (Array.isArray(v) ? v[0] || v[1] : v));
const opt = (k, d) => { const v = (LK().opts || {})["maarad." + k]; return v == null || v === "" || (Array.isArray(v) && !has2(v)) ? d : v; };
const lnk = p => `href="${url("p", p.id)}" data-a="go:p:${p.id}"`;
/* ---- a piece's label: its size in cm and what it's made of, as the owner wrote them ---- */
const cm = (p, k) => { const n = parseFloat(norm(p.x && p.x[k] != null ? p.x[k] : "").replace(/[^\d.]/g, "")); return n > 0 && n < 5000 ? n : 0; };
const dimT = p => { const l = [cm(p, "w"), cm(p, "d"), cm(p, "h")].filter(Boolean); return l.length ? l.map(num).join(" × ") + " " + _("سم", "cm") : ""; };
const xT = (p, k) => { const v = p.x && p.x[k]; return Array.isArray(v) ? (has2(v) ? _(v) : "") : v ? String(v) : ""; };
const bdg = p => !p.av ? `<em class="bdg out">${_("مش متاحة دلوقتي", "Not available now")}</em>` : NOPR ? "" : badge(p);
/* ---- «قايمة الاستفسار»: the engine's favourites (S.fav, kept on this phone only), so every heart in the store fills the same list ---- */
const mine = () => Object.keys(S.fav).filter(id => P(id));
const inL = id => !!S.fav[id];
const saveL = () => { ls.set("ss-fav", S.fav); document.querySelectorAll("#st [data-mn]").forEach(e => { const n = mine().length; e.textContent = n; e.hidden = !n; }); };
const chosen = p => { const s = sel(p); return p.o.map((o, i) => s[i] ? valN(p, i, s[i]) : "").filter(Boolean).join("، "); };
const listText = () => _("أهلًا، عايز أستفسر عن القطع دي:", "Hello, I'd like to ask about these pieces:") + "\n" + mine().map((id, i) => { const p = P(id), c = chosen(p); return `${i + 1}. ${_(p.n)}${c ? " (" + c + ")" : ""}: ${SH.url}${url("p", p.id)}`; }).join("\n");
const listS = () => { const l = mine().map(P); return l.length ? `<div class="in mlst"><ul>${l.map(p => `<li><a ${lnk(p)}>${im(p.im[0], "")}<span><b>${pn(p)}</b>${chosen(p) ? `<small>${esc(chosen(p))}</small>` : dimT(p) ? `<small>${dimT(p)}</small>` : ""}${NOPR ? "" : `<small>${pr(p)}</small>`}</span></a><button class="ic" data-a="mrm:${p.id}" aria-label="${_("شيل", "Remove")} ${esc(pnt(p))}">${ico("x")}</button></li>`).join("")}</ul><div class="mfoot">${SH.contact.wa ? `<a class="cta w" href="${esc(wa(listText()))}" target="_blank" rel="noopener">${ico("wa")} ${_(`ابعت القايمة على واتساب (${l.length})`, `Send the list on WhatsApp (${l.length})`)}</a>` : askWays(null)}<button class="lk" data-a="mclr">${_("فضّي القايمة", "Clear the list")}</button></div></div>` : `<div class="in mlst emp"><p>${ico("heart")}</p><p>${_("جمّع هنا القطع اللي عجبتك، وابعتها كلها للمحل في رسالة واحدة.", "Gather the pieces you like here, and send them all to the store in one message.")}</p><button class="gho" data-a="mgo">${_("شوف المعروضات", "See the pieces")}</button></div>`; };
const listBtn = () => `<button class="ic mlb" data-a="mlist" aria-label="${_("قايمة الاستفسار", "Your list")}">${ico("heart")}<span class="n" data-mn ${mine().length ? "" : "hidden"}>${mine().length}</span></button>`;
const keep = (p, big) => `<button class="${big ? "gho w mkb" : "mk"}" data-a="mtog:${p.id}" aria-pressed="${inL(p.id)}" aria-label="${inL(p.id) ? _("في قايمتك", "In your list") : _("ضيفها لقايمة الاستفسار", "Add to your list")} ${big ? "" : esc(pnt(p))}">${ico("heart")}${big ? ` ${inL(p.id) ? _("في قايمة الاستفسار", "In your list") : _("ضيفها لقايمة الاستفسار", "Add to your list")}` : ""}</button>`;
/* ---- the pieces ---- */
const card = (p, i) => { const d = dimT(p), mt = xT(p, "mat"); return `<article class="mc" data-p="${p.id}"><a class="ph" ${lnk(p)} tabindex="-1" aria-hidden="true">${im(p.im[0], "", "", "(min-width:900px) 30vw, 50vw")}${bdg(p)}</a>${keep(p)}<div class="lab"><h3><a ${lnk(p)}>${pn(p)}</a></h3>${d ? `<p class="dm">${d}</p>` : ""}${mt ? `<p class="mt">${esc(mt)}</p>` : ""}${NOPR ? "" : `<p class="pz">${pr(p)}</p>`}</div></article>`; };
const wall = l => `<div class="wall ${l.length < 4 ? "few" : ""}">${l.map(card).join("")}</div>`;
const sorts = () => SORTS.filter(x => !NOPR || (x[0] !== "cheap" && x[0] !== "dear"));
const sorter = () => `<select class="so" data-c="mso" aria-label="${_("الترتيب", "Sort")}">${sorts().map(x => `<option value="${x[0]}"${F.so === x[0] ? " selected" : ""}>${_(x[1], x[2])}</option>`).join("")}</select>`;
let CUR = [];
const gridIn = () => wall(CUR.slice(0, F.n)) + (CUR.length > F.n ? `<button class="gho mr" data-a="mmore">${_(`وريني كمان (${CUR.length - F.n})`, `Show more (${CUR.length - F.n})`)}</button>` : "");
const gridH = l => { CUR = l; return `<div id="mgrid">${gridIn()}</div>`; };
/* ---- the home page ---- */
const hero = () => {
  const h = LK().hero || {}, ti = has2(h.title) ? E(h.title) : E(SH.name), tx = has2(h.text) ? E(h.text) : "", go = h.link ? link(h.link) : `href="#mwall" data-a="mgo"`;
  const btn = `<a class="cta" ${go}>${E(has2(h.btn) ? h.btn : ["شوف المعروضات", "See the pieces"])}</a><button class="gho" data-a="ask">${ico("chat")} ${_("استفسر", "Ask us")}</button>`;
  return h.img ? `<section class="mhero"><div class="hi">${pict(h)}</div><div class="ht"><p class="ey">${_("المعرض", "The showroom")}</p><h1>${ti}</h1>${tx ? `<p>${tx}</p>` : ""}<div class="hb2">${btn}</div></div></section>` : `<section class="mhero plain"><div class="ht"><p class="ey">${_("المعرض", "The showroom")}</p><h1>${ti}</h1>${tx ? `<p>${tx}</p>` : ""}<div class="hb2">${btn}</div></div>${t.P.slice(0, 3).length ? `<div class="hs3">${t.P.filter(p => p.im[0]).slice(0, 3).map(p => `<a ${lnk(p)}>${im(p.im[0], "", "", "33vw")}</a>`).join("")}</div>` : ""}</section>`;
};
const rooms = () => { const l = t.cats.filter(k => inCat(k.id).length); return l.length > 1 ? `<section class="msec"><header class="sh"><h2>${_("المجموعات", "Collections")}</h2></header><div class="rooms ${l.length > 4 ? "many" : ""}">${l.map(k => { const ps = inCat(k.id), pic = k.im || (ps.find(p => p.im[0]) || {}).im && ps.find(p => p.im[0]).im[0]; return `<a class="room" href="${url("list", k.id)}" data-a="go:list:${k.id}">${im(pic, "", "", "(min-width:900px) 33vw, 80vw")}<span><b>${E(k.n)}</b><small>${_(`${ps.length} قطعة`, `${ps.length} pieces`)}</small></span></a>`; }).join("")}</div></section>` : ""; };
const chips = () => { const l = t.cats.filter(k => inCat(k.id).length); return l.length > 1 ? `<div class="mch" role="group" aria-label="${_("المجموعات", "Collections")}"><button data-a="mcat:all" aria-pressed="${F.c === "all"}">${_("الكل", "All")}</button>${l.map(k => `<button data-a="mcat:${k.id}" aria-pressed="${F.c === k.id}">${E(k.n)}</button>`).join("")}</div>` : ""; };
const wallSec = () => { const l = sortBy(inCat(F.c), F.so); return `<section class="msec" id="mwall"><header class="sh"><h2>${_("المعروضات", "On display")}</h2><span class="cn">${_(`${l.length} قطعة`, `${l.length} pieces`)}</span>${t.P.length > 8 ? sorter() : ""}</header>${chips()}${gridH(l)}</section>`; };
const visit = () => {
  const hrs = opt("hours", null), br = SH.branches || [], ways = askWays(null);
  if (!hrs && !br.length && !ways) return "";
  return `<section class="visit"><div class="vt"><p class="ey">${_("زورنا", "Visit us")}</p><h2>${_("القطع أحلى على الطبيعة", "The pieces look better in person")}</h2>${hrs ? `<p class="hrs">${ico("clock")} ${E(hrs)}</p>` : ""}${br.length ? `<div class="brs">${br.map(b => `<div><b>${esc(b.n)}</b>${b.ad ? `<p>${ico("pin")} ${esc(b.ad)}</p>` : ""}${b.hours ? `<p>${ico("clock")} ${esc(b.hours)}</p>` : ""}${b.map ? `<a class="lk" href="${esc(b.map)}" target="_blank" rel="noopener nofollow">${_("افتح الخريطة", "Open the map")}</a>` : ""}</div>`).join("")}</div>` : ""}</div>${ways ? `<div class="vw">${ways}</div>` : ""}</section>`;
};
/* ---- a piece's own page ---- */
const ui = p => S.ui.mP === p.id ? S.ui.m0 : (S.ui.mP = p.id, S.ui.m0 = { i: 0 });
const finishes = p => p.o.map((o, gi) => { const s = sel(p), c = isColor(o); return `<div class="fin" id="og${gi}"><p class="fh">${_("متاحة بـ", "Comes in")} <b>${E(o.n)}</b>${s[gi] ? `: <span>${esc(valN(p, gi, s[gi]))}</span>` : ""}</p><div class="${c ? "cs" : "zs"}">${o.v.map((v, vi) => { const can = canVal(p, gi, v[0]), at = `data-a="os:${p.id}:${gi}:${vi}" aria-pressed="${s[gi] === v[0]}" class="${can ? "" : "no"}"`; return c && v[2] ? `<button ${at} aria-label="${E(v)}" style="--c:${esc(v[2])}"></button>` : `<button ${at}>${E(v)}</button>`; }).join("")}</div></div>`; }).join("");
const facts = p => { const l = [[cm(p, "w"), "العرض", "Width"], [cm(p, "d"), "العمق", "Depth"], [cm(p, "h"), "الارتفاع", "Height"]].filter(x => x[0]), mt = xT(p, "mat"), ld = xT(p, "lead"); return l.length || mt || ld || p.sku ? `<dl class="facts">${l.map(x => `<div><dt>${_(x[1], x[2])}</dt><dd>${num(x[0])} <small>${_("سم", "cm")}</small></dd></div>`).join("")}${mt ? `<div class="wd"><dt>${_("الخامة", "Material")}</dt><dd>${esc(mt)}</dd></div>` : ""}${ld ? `<div class="wd"><dt>${_("التسليم", "Delivery")}</dt><dd>${esc(ld)}</dd></div>` : ""}${p.sku ? `<div class="wd"><dt>${_("كود الموديل", "Model code")}</dt><dd dir="ltr">${esc(p.sku)}</dd></div>` : ""}</dl>` : ""; };
const askBox = p => { const c = chosen(p); return `<div class="askb">${SH.contact.wa ? `<a class="cta w" href="${esc(wa(askText(p, c)))}" target="_blank" rel="noopener">${ico("wa")} ${_("اسأل عنها على واتساب", "Ask about it on WhatsApp")}</a>` : ""}${keep(p, true)}<div class="aw2">${SH.contact.phone ? `<a class="lk" href="tel:${esc(SH.contact.phone)}">${ico("phone")} ${_("اتصل بينا", "Call us")}</a>` : ""}${SH.chat.on ? `<button class="lk" data-a="bot:${esc(_(`عندي سؤال عن ${p.n[0]}`, `A question about ${pnt(p)}`).replace(/:/g, " "))}">${ico("chat")} ${_("اسأل المساعد", "Ask the assistant")}</button>` : ""}</div>${NOPR ? `<p class="pnote">${_("السعر والتفاصيل بتتقال عند الاستفسار.", "The price and details are given when you ask.")}</p>` : ""}</div>`; };
Object.assign(t, {
  init() { },
  hd: () => { const a = S.view === "list" ? S.arg || "all" : "", tp = CATS[a] && CATS[a].p || a; return `<header class="hd"><div class="h0"><div class="hl">${S.view === "home" ? hb.menu() : hb.back()}</div>${brand("wm")}<div class="hr">${hb.search()}${hb.lang()}${hb.theme()}${listBtn()}</div></div>${t.cats.length > 1 ? `<nav class="nv" data-k="nv" aria-label="${_("المجموعات", "Collections")}"><a href="${url("list", "all")}" data-a="go:list:all" class="${a === "all" ? "on" : ""}">${_("كل القطع", "All pieces")}</a>${menuItems().filter(x => x.t !== "home" && x.t !== "offers").map(x => mLink(x, x.cat && x.cat.id === tp ? "on" : "")).join("")}</nav>` : ""}</header>`; },
  home: () => `${hero()}${rooms()}<div class="msecs">${secs(["budget", "cats"])}</div>${wallSec()}${visit()}${revSec()}`,
  list: a => { const k = CATS[a], l = sortBy(inCat(a === "sale" ? "all" : a || "all"), F.so), sb = k ? (k.p && CATS[k.p] ? CATS[k.p].sub : k.sub) : []; return `<section class="msec lst">${k ? crumbs(null, k) : ""}<header class="lh"><div><p class="ey">${k ? _("مجموعة", "Collection") : _("المعرض", "The showroom")}</p><h1>${k ? E(k.n) : _("كل القطع", "All pieces")}</h1>${k && _(k.d || ["", ""]) ? `<p class="mutp">${E(k.d)}</p>` : ""}</div><div class="lr"><span class="cn">${_(`${l.length} قطعة`, `${l.length} pieces`)}</span>${l.length > 6 ? sorter() : ""}</div></header>${sb.length ? `<div class="mch">${sb.map(s => `<a class="${s.id === a ? "on" : ""}" href="${url("list", s.id)}" data-a="go:list:${s.id}">${E(s.n)}</a>`).join("")}</div>` : ""}${l.length ? gridH(l) : `<p class="mutp">${_("مافيش قطع هنا دلوقتي.", "Nothing here at the moment.")}</p>`}</section>${visit()}`; },
  pdp: p => {
    const u = ui(p), ims = p.im.length ? p.im : [null], k = Math.min(u.i, ims.length - 1), mr = (p.rel.length ? p.rel.map(P).filter(Boolean) : inCat(p.c).filter(x => x !== p)).filter(x => x !== p).slice(0, 8), top = CATS[p.top];
    return `${crumbs(p)}<div class="mp"><div class="gal"><button class="g0" data-a="zoom:${p.id}:${k}" aria-label="${_("كبّر الصورة", "Enlarge")}">${im(ims[k], pnt(p), "", "(min-width:900px) 58vw, 100vw")}</button>${ims.length > 1 ? `<div class="tn" data-k="tn">${ims.map((x, j) => `<button data-a="mi:${j}" aria-pressed="${j === k}" aria-label="${_("صورة", "Picture")} ${j + 1}">${im(x, "")}</button>`).join("")}</div>` : ""}</div><div class="mpi"><p class="ey">${top ? E(top.n) : _("المعرض", "The showroom")}</p><h1>${pn(p)}</h1>${NOPR ? "" : `<p class="pz">${pr(p, sel(p))}</p>`}${p.av ? "" : `<p class="na">${_("القطعة دي مش متاحة دلوقتي، اسأل على أقرب بديل.", "This piece isn't available now: ask for the closest one.")}</p>`}${facts(p)}${finishes(p)}${askBox(p)}<div class="de">${descr(p)}</div>${specs(p)}<div class="shr">${share(p)}</div></div></div>${revBox(p)}${mr.length ? `<section class="msec"><header class="sh"><h2>${top ? _(`من ${top.n[0]}`, `More from ${top.n[1] || top.n[0]}`) : _("قطع تانية", "More pieces")}</h2></header>${wall(mr)}</section>` : ""}`;
  },
  views: { cart: () => t.home() },
  after: () => saveL(),
  chg: { mso: v => { F.so = v; F.n = 24; R(true); } },
  act: {
    mlist: () => sheet(listS, "end", ["قايمة الاستفسار", "Your list"], "mlov"),
    mtog: id => { const k = String(id); if (inL(k)) delete S.fav[k]; else { S.fav[k] = 1; toast(_("اتضافت لقايمة الاستفسار", "Added to your list"), _("شوف القايمة", "View"), "mlist"); } saveL(); R(true); },
    fav: id => t.act.mtog(id),   /* the engine's hearts (its cards, «آخر حاجات شفتها») add to the same list, with the same toast */
    mrm: id => { delete S.fav[String(id)]; saveL(); W_RS(); R(true); },
    mclr: () => { for (const k in S.fav) delete S.fav[k]; saveL(); W_RS(); R(true); },
    mgo: () => { closeS(true); if (S.view !== "home") A.go("home"); setTimeout(() => HL("#mwall"), 60); },
    mcat: c => { F.c = c; F.n = 24; const e = document.getElementById("mwall"); if (e) { e.outerHTML = wallSec(); } else R(true); },
    mmore: () => { F.n += 24; U("mgrid", gridIn()); },
    mi: j => { ui(P(S.arg)).i = +j; R(true); },
    ask: () => A.ask(null)
  }
});
const W_RS = () => { if (window.RS && document.getElementById("ovl")) window.RS(); };
})();
