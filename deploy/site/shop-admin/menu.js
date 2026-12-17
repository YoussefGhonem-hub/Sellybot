/* «المنيو والـ QR» (the user, 2026-12-17): the menu page of a restaurant template (<store>/menu, ShopMenu.cs), its link, its QR code and a
   card for the table, ready to print. Only while the store's template has a menu page (state.menu). The page itself is made from the
   products, so the owner types nothing here but three choices: settings.menu {pics, order, note}. */
(() => {
"use strict";
const SB = window.SbShop, V = SB.v, D = document, { esc, fmt, ico, say, plural } = SB, st = () => SB.state();
let dirty = false, card = null;

/* ---------- the table card: A6 at 300 dots an inch, in the menu's own colours ---------- */
const pic = u => new Promise(ok => { if (!u) return ok(null); const i = new Image(); i.crossOrigin = "anonymous"; i.onload = () => ok(i); i.onerror = () => ok(null); i.src = u; });
async function drawCard() {
  const s = st(), m = s.menu, k = m.colors, qr = SB.qr(m.qr); if (!qr) return null;
  const logo = await pic(s.draft.logo ? SB.src(s.draft.logo, true) : ""); try { await D.fonts.ready; } catch (e) { }
  const W = 1240, H = 1748, c = D.createElement("canvas"), g = c.getContext("2d"), F = '"IBM Plex Sans Arabic",Tahoma,sans-serif'; c.width = W; c.height = H;
  const box = (x, y, w, h, r, f) => { g.fillStyle = f; g.beginPath(); g.roundRect(x, y, w, h, r); g.fill(); };
  const line = (t, y, px, w, col, dir) => { g.direction = dir || "rtl"; g.fillStyle = col; let z = px; do { g.font = `${w} ${z}px ${F}`; z -= 4; } while (z > 24 && g.measureText(t).width > W - 200); g.fillText(t, W / 2, y); };
  g.textAlign = "center"; g.textBaseline = "middle"; g.fillStyle = k.bg; g.fillRect(0, 0, W, H);
  let y = 96;
  if (logo) { const q = Math.min(520 / logo.naturalWidth, 210 / logo.naturalHeight), w = logo.naturalWidth * q, h = logo.naturalHeight * q; g.drawImage(logo, (W - w) / 2, y + (210 - h) / 2, w, h); y += 250; line(s.name, y + 34, 70, 600, k.fg); y += 110; }
  else { line(s.name, y + 130, 120, 700, k.fg); y += 330; }
  /* the code stays black on white: every phone's camera reads it */
  const S = 820, x0 = (W - S) / 2, n = qr.length + 8, u = Math.floor(S / n), o = Math.round((S - u * n) / 2); box(x0 - 22, y - 22, S + 44, S + 44, 52, k.ac); box(x0, y, S, S, 36, "#ffffff");
  g.fillStyle = "#111111"; qr.forEach((r, j) => r.forEach((v, i) => { if (v) g.fillRect(x0 + o + (i + 4) * u, y + o + (j + 4) * u, u, u); }));
  y += S + 118; line("صوّر الكود وشوف المنيو", y, 78, 700, k.fg); line("Scan for the menu", y + 86, 46, 400, k.mut, "ltr");
  line(m.url.replace(/^https?:\/\//, ""), Math.min(H - 70, y + 190), 40, 600, k.fg, "ltr");
  return c;
}
const down = (c, name) => { const a = D.createElement("a"); a.href = c.toDataURL("image/png"); a.download = name; D.body.appendChild(a); a.click(); a.remove(); };
const file = t => t + "-" + (st().slug || "menu") + ".png";

const draw = () => {
  const s = st(), m = s.menu, body = SB.body(); if (!m) { body.innerHTML = `<section class="card"><h3>المنيو والـ QR</h3><p class="sub">صفحة المنيو بتيجي مع قوالب المطاعم: «سُفرة» و«قعدة». اختار واحد منهم وهي هتتعمل لوحدها من منتجاتك.</p><button type="button" class="btn" data-do="tab:look">شوف القوالب</button></section>`; return; }
  const o = s.settings.menu || {}, host = m.url.replace(/^https?:\/\//, ""), wa = "https://wa.me/?text=" + encodeURIComponent("منيو " + s.name + ":\n" + m.url);
  const off = m.open ? "" : `<div class="sm-rc y"><span>⏳</span><div><b>اللينك لسه مش مفتوح للزباين</b><small style="display:block">${s.status !== "live" ? "هيفتح أول ما متجرك يتنشر. تقدر تجهّز الكود وتطبعه من دلوقتي، اللينك مش هيتغيّر." : !m.published ? "القالب الجديد لسه ماتنشرش. دوس «انشر التعديلات» والمنيو هيفتح." : "متجرك واقف دلوقتي. أول ما يرجع يشتغل المنيو هيفتح."}</small></div></div>`;
  body.innerHTML = `${off}<div class="sm-mn"><section class="card">
      <h3>المنيو بتاعك</h3><p class="sub">بيتعمل لوحده من أقسامك ومنتجاتك${m.items ? ` (${plural(m.items, "صنف واحد", "صنفين", "أصناف", "صنف")})` : ""}. أي سعر أو صنف تغيّره بيتغيّر في المنيو خلال دقيقة، والكود المطبوع بيفضل شغال.</p>
      <p class="sm-url"><span class="sm-chip"><a href="${esc(m.url)}" target="_blank" rel="noopener" dir="ltr">${esc(host)}</a><button type="button" class="sm-ic sm" data-do="copy:${encodeURIComponent(m.url)}" aria-label="انسخ لينك المنيو" title="انسخ اللينك">${ico("copy")}</button></span></p>
      <div class="row"><button type="button" class="btn" data-do="mnSee">${ico("eye")} شوف المنيو</button><a class="btn ghost" href="${esc(wa)}" target="_blank" rel="noopener">ابعته على واتساب</a></div>
      ${m.items ? "" : `<p class="sm-hint">لسه مفيش أصناف ظاهرة. ضيف منتجاتك والمنيو هيتملي لوحده.</p>`}
      <form class="sm-mnf" data-sub="mnSave"><h4>شكل المنيو</h4>${SB.tog("menu.pics", o.pics !== false, "صور الأصناف", "الزبون يدوس على الصورة تكبر")}${SB.tog("menu.order", o.order !== false, "زرار «اطلب أونلاين»", "بيفتح متجرك. اقفله لو المنيو للي قاعدين في المكان بس")}${SB.two("menu.note", "سطر تحت اسم المكان (اختياري)", o.note, { max: 160, ph: "زي: الأسعار شاملة الضريبة" })}<div class="row"><button type="submit" class="btn" ${dirty ? "" : "disabled"}>احفظ</button></div></form>
    </section><section class="card sm-mnq"><h3>كود الـ QR</h3><p class="sub">حطّه على الترابيزات أو الباب أو الكيس. الزبون يصوّره بالموبايل والمنيو يفتح.</p>
      <div class="sm-mnc" aria-live="polite"><div class="sm-load" role="status"><i></i> بنجهّز الكارت...</div></div>
      <div class="row"><button type="button" class="btn" data-do="mnPrint">اطبع 4 كروت في ورقة</button><button type="button" class="btn ghost" data-do="mnCard">نزّل الكارت</button><button type="button" class="btn ghost" data-do="mnQr">نزّل الكود لوحده</button></div>
      <p class="sm-hint">${m.scans ? `الكود جاب ${plural(m.scans, "زيارة واحدة", "زيارتين", "زيارات", "زيارة")} في آخر 30 يوم.` : "كل زيارة من الكود بتتعدّ هنا، وفي «الزوار جم منين» باسم «كود المنيو (QR)»."}</p></section></div>`;
  body.querySelector(".sm-mnf").addEventListener("input", mark); body.querySelector(".sm-mnf").addEventListener("change", mark);
  drawCard().then(c => { card = c; const e = SB.view() === "menu" && SB.body().querySelector(".sm-mnc"); if (!e) return; if (!c) { e.innerHTML = '<p class="sm-hint">اللينك طويل على الـ QR.</p>'; return; } e.innerHTML = ""; const i = new Image(); i.src = c.toDataURL("image/png"); i.alt = "كارت الترابيزة: كود QR لمنيو " + st().name; i.width = 1240; i.height = 1748; e.appendChild(i); });
};
const mark = () => { dirty = true; const b = SB.body().querySelector(".sm-mnf button[type=submit]"); if (b) b.disabled = false; };

V.menu = {
  async open() { dirty = false; card = null; try { await SB.reload(); } catch (e) { } if (SB.view() === "menu") draw(); },
  leave: async () => { if (!dirty) return true; if (!await SB.sure("فيه تعديلات ماتحفظتش. تسيبها؟", "سيبها")) return false; dirty = false; return true; },
  acts: {
    /* an open store: its page. A draft: the owner's private preview first (its cookie), then the menu in the same tab */
    mnSee: async b => { const m = st().menu, w = window.open("", "_blank"); if (!w) return say("المتصفح منع الصفحة. اسمح بيها وجرّب تاني.", true); if (m.open) { w.location = m.url; return; } await SB.run(b, async () => { try { const r = await SB.post("preview", {}); w.location = r.url + "/menu"; } catch (e) { w.close(); throw e; } }); },
    mnSave: f => SB.run(f.querySelector("button[type=submit]"), async () => { const r = SB.read(f); await SB.post("settings", { settings: { menu: r.menu } }); dirty = false; say("اتحفظ. المنيو هيتغيّر خلال دقيقة."); draw(); }),
    mnCard: () => card ? down(card, file("menu-card")) : say("ثانية، الكارت بيجهز.", true),
    mnQr: () => { const c = SB.qrCanvas(st().menu.qr, "", 1200); if (c) down(c, file("menu-qr")); },
    mnPrint: () => {
      if (!card) return say("ثانية، الكارت بيجهز.", true); const w = window.open("", "_blank"); if (!w) return say("المتصفح منع صفحة الطباعة. اسمح بيها وجرّب تاني.", true);
      const u = card.toDataURL("image/png"); w.document.write(`<!doctype html><html lang="ar" dir="rtl"><head><meta charset="utf-8"><title>كروت المنيو</title><style>@page{size:A4 portrait;margin:0}body{margin:0;display:grid;grid-template-columns:105mm 105mm;grid-auto-rows:148mm}img{width:105mm;height:148mm;display:block;outline:1px dashed #bbb;outline-offset:-1px}</style></head><body>${`<img src="${u}" alt="">`.repeat(4)}</body></html>`);
      w.document.close(); const go = () => { w.focus(); w.print(); }; w.document.readyState === "complete" ? setTimeout(go, 300) : w.addEventListener("load", () => setTimeout(go, 100));
    }
  }
};
})();
