/* <store>/menu/qr (ShopMenu.QrPage): the menu's table card for the owner: save it, or print four on a sheet. Drawn by shop-admin/qr.js */
(() => {
"use strict";
const D = document, B = D.body.dataset, SB = window.SbShop, box = D.querySelector(".qc"), card = { qr: B.qr, url: B.url, name: B.name, logo: B.logo, colors: { bg: B.bg, fg: B.fg, mut: B.mut, ac: B.ac, trim: B.trim, pic: B.pic } };
const down = (c, name) => { const a = D.createElement("a"); a.href = c.toDataURL("image/png"); a.download = name + "-" + B.slug + ".png"; D.body.append(a); a.click(); a.remove(); };
SB.menuCard(card).then(c => {
  if (!c) { box.textContent = "اللينك طويل على الـ QR."; return; }
  const u = c.toDataURL("image/png"), img = () => { const i = new Image(); i.src = u; i.alt = "كارت المنيو بكود QR"; return i; };
  box.replaceChildren(img()); D.querySelector(".q4").replaceChildren(img(), img(), img(), img());
  const on = { card: () => down(c, "menu-card"), qr: () => down(SB.qrCanvas(B.qr, "", 1200), "menu-qr"), print: () => window.print() };
  D.querySelectorAll("[data-do]").forEach(b => { b.disabled = false; b.addEventListener("click", on[b.dataset.do]); });
});
})();
