/* «متجري»: a QR code for the store's or a product's address (byte mode, level M, up to 213 characters). SbShop.qr(text) -> rows of 0/1 */
(() => {
"use strict";
const SbShop = window.SbShop || (window.SbShop = {});   // alone on the store's /menu/qr page (shop/menu-qr.js)
const ECC = [0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26], BLK = [0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5], RAW = [0, 26, 44, 70, 100, 134, 172, 196, 242, 292, 346], ALN = [[], [], [6, 18], [6, 22], [6, 26], [6, 30], [6, 34], [6, 22, 38], [6, 24, 42], [6, 26, 46], [6, 28, 50]];
const mul = (x, y) => { let z = 0; for (let i = 7; i >= 0; i--) { z = (z << 1) ^ ((z >>> 7) * 0x11d); z ^= ((y >>> i) & 1) * x; } return z & 255; };
const divisor = n => { const r = Array(n).fill(0); r[n - 1] = 1; let root = 1; for (let i = 0; i < n; i++) { for (let j = 0; j < n; j++) { r[j] = mul(r[j], root); if (j + 1 < n) r[j] ^= r[j + 1]; } root = mul(root, 2); } return r; };
const remainder = (data, div) => { const r = div.map(() => 0); for (const b of data) { const f = b ^ r.shift(); r.push(0); div.forEach((c, i) => { r[i] ^= mul(c, f); }); } return r; };
SbShop.qr = text => {
  const by = [...new TextEncoder().encode(text)]; let v = 1; for (; v <= 10; v++) if (4 + (v < 10 ? 8 : 16) + by.length * 8 <= (RAW[v] - ECC[v] * BLK[v]) * 8) break; if (v > 10) return null;
  const cap = (RAW[v] - ECC[v] * BLK[v]) * 8, bits = [], put = (x, n) => { for (let i = n - 1; i >= 0; i--) bits.push((x >>> i) & 1); };
  put(4, 4); put(by.length, v < 10 ? 8 : 16); by.forEach(b => put(b, 8)); put(0, Math.min(4, cap - bits.length)); put(0, (8 - bits.length % 8) % 8); for (let p = 0xec; bits.length < cap; p ^= 0xec ^ 0x11) put(p, 8);
  const data = []; for (let i = 0; i < bits.length; i += 8) data.push(parseInt(bits.slice(i, i + 8).join(""), 2));
  const nb = BLK[v], ec = ECC[v], raw = RAW[v], short = nb - raw % nb, len = Math.floor(raw / nb), div = divisor(ec), blocks = []; for (let i = 0, k = 0; i < nb; i++) { const d = data.slice(k, k + len - ec + (i < short ? 0 : 1)); k += d.length; const e = remainder(d, div); if (i < short) d.push(null); blocks.push(d.concat(e)); }
  const all = []; for (let i = 0; i < blocks[0].length; i++) blocks.forEach(b => { if (b[i] !== null) all.push(b[i]); });
  const n = v * 4 + 17, M = Array.from({ length: n }, () => Array(n).fill(0)), F = Array.from({ length: n }, () => Array(n).fill(false)), set = (x, y, d) => { M[y][x] = d ? 1 : 0; F[y][x] = true; };
  for (let i = 0; i < n; i++) { set(6, i, i % 2 === 0); set(i, 6, i % 2 === 0); }
  for (const [cx, cy] of [[3, 3], [n - 4, 3], [3, n - 4]]) for (let dy = -4; dy <= 4; dy++) for (let dx = -4; dx <= 4; dx++) { const x = cx + dx, y = cy + dy, r = Math.max(Math.abs(dx), Math.abs(dy)); if (x >= 0 && x < n && y >= 0 && y < n) set(x, y, r !== 2 && r !== 4); }
  const A = ALN[v]; A.forEach((a, i) => A.forEach((b, j) => { if ((i === 0 && j === 0) || (i === 0 && j === A.length - 1) || (i === A.length - 1 && j === 0)) return; for (let dy = -2; dy <= 2; dy++) for (let dx = -2; dx <= 2; dx++) set(a + dx, b + dy, Math.max(Math.abs(dx), Math.abs(dy)) !== 1); }));
  const format = m => { const d = 0 << 3 | m; let r = d; for (let i = 0; i < 10; i++) r = (r << 1) ^ ((r >>> 9) * 0x537); const b = (d << 10 | r) ^ 0x5412, g = i => (b >>> i) & 1; for (let i = 0; i <= 5; i++) set(8, i, g(i)); set(8, 7, g(6)); set(8, 8, g(7)); set(7, 8, g(8)); for (let i = 9; i < 15; i++) set(14 - i, 8, g(i)); for (let i = 0; i < 8; i++) set(n - 1 - i, 8, g(i)); for (let i = 8; i < 15; i++) set(8, n - 15 + i, g(i)); set(8, n - 8, 1); };
  format(0); if (v >= 7) { let r = v; for (let i = 0; i < 12; i++) r = (r << 1) ^ ((r >>> 11) * 0x1f25); const b = v << 12 | r; for (let i = 0; i < 18; i++) { const d = (b >>> i) & 1, x = n - 11 + i % 3, y = Math.floor(i / 3); set(x, y, d); set(y, x, d); } }
  let k = 0; for (let right = n - 1; right >= 1; right -= 2) { if (right === 6) right = 5; for (let vert = 0; vert < n; vert++) for (let j = 0; j < 2; j++) { const x = right - j, up = ((right + 1) & 2) === 0, y = up ? n - 1 - vert : vert; if (!F[y][x] && k < all.length * 8) { M[y][x] = (all[k >>> 3] >>> (7 - (k & 7))) & 1; k++; } } }
  const MK = [(x, y) => (x + y) % 2, (x, y) => y % 2, x => x % 3, (x, y) => (x + y) % 3, (x, y) => (Math.floor(x / 3) + Math.floor(y / 2)) % 2, (x, y) => x * y % 2 + x * y % 3, (x, y) => (x * y % 2 + x * y % 3) % 2, (x, y) => ((x + y) % 2 + x * y % 3) % 2];
  const apply = m => { for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) if (!F[y][x] && MK[m](x, y) === 0) M[y][x] ^= 1; };
  const score = () => { let s = 0, dark = 0; const run = g => { for (let a = 0; a < n; a++) { let c = -1, l = 0; for (let b = 0; b < n; b++) { const z = g(a, b); if (z === c) { l++; if (l === 5) s += 3; else if (l > 5) s++; } else { c = z; l = 1; } } } }; run((a, b) => M[a][b]); run((a, b) => M[b][a]); for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { dark += M[y][x]; if (x < n - 1 && y < n - 1) { const z = M[y][x]; if (z === M[y][x + 1] && z === M[y + 1][x] && z === M[y + 1][x + 1]) s += 3; } } return s + Math.floor(Math.abs(dark * 20 - n * n * 10) / (n * n)) * 10; };
  let best = 0, low = Infinity; for (let m = 0; m < 8; m++) { apply(m); format(m); const s = score(); if (s < low) { low = s; best = m; } apply(m); } apply(best); format(best); return M;
};
/* drawn on a canvas with its white edge (what scanners need), and a line of text under it */
SbShop.qrCanvas = (text, label, px) => { const m = SbShop.qr(text); if (!m) return null; const q = 4, n = m.length + q * 2, c = document.createElement("canvas"), k = Math.floor((px || 900) / n), h = label ? Math.round(n * k * .13) : 0; c.width = n * k; c.height = n * k + h; const g = c.getContext("2d"); g.fillStyle = "#fff"; g.fillRect(0, 0, c.width, c.height); g.fillStyle = "#111"; m.forEach((r, y) => r.forEach((d, x) => { if (d) g.fillRect((x + q) * k, (y + q) * k, k, k); })); if (label) { g.font = `600 ${Math.round(h * .46)}px "IBM Plex Sans Arabic",Tahoma,sans-serif`; g.textAlign = "center"; g.textBaseline = "middle"; g.direction = "rtl"; g.fillText(label, c.width / 2, n * k + h * .38, c.width * .92); } return c; };
/* the menu's table card: A6 at 300 dots an inch, in the menu's own colours. m: {qr, url, name, logo, colors {bg, fg, mut, ac}} */
const pic = u => new Promise(ok => { if (!u) return ok(null); const i = new Image(); i.crossOrigin = "anonymous"; i.onload = () => ok(i); i.onerror = () => ok(null); i.src = u; });
SbShop.menuCard = async m => {
  const D = document, k = m.colors, qr = SbShop.qr(m.qr); if (!qr) return null;
  const logo = await pic(m.logo); try { await D.fonts.ready; } catch (e) { }
  const W = 1240, H = 1748, c = D.createElement("canvas"), g = c.getContext("2d"), F = '"IBM Plex Sans Arabic",Tahoma,sans-serif'; c.width = W; c.height = H;
  const box = (x, y, w, h, r, f) => { g.fillStyle = f; g.beginPath(); g.roundRect(x, y, w, h, r); g.fill(); };
  const line = (t, y, px, w, col, dir) => { g.direction = dir || "rtl"; g.fillStyle = col; let z = px; do { g.font = `${w} ${z}px ${F}`; z -= 4; } while (z > 24 && g.measureText(t).width > W - 200); g.fillText(t, W / 2, y); };
  g.textAlign = "center"; g.textBaseline = "middle"; g.fillStyle = k.bg; g.fillRect(0, 0, W, H);
  /* «لقطة»: the card is a shot too: the place's photo on top like a story's first frame, its bars, the name on the photo, the code under it */
  if (k.trim === "shot") {
    const ph = await pic(k.pic), T = 760, cover = (im, x, y, w, h) => { const q = Math.max(w / im.naturalWidth, h / im.naturalHeight), sw = w / q, sh = h / q; g.drawImage(im, (im.naturalWidth - sw) / 2, (im.naturalHeight - sh) / 2, sw, sh, x, y, w, h); };
    if (ph) cover(ph, 0, 0, W, T); else { const r = g.createRadialGradient(W * .8, 120, 20, W * .8, 120, W); r.addColorStop(0, k.ac); r.addColorStop(.7, k.bg); g.fillStyle = r; g.fillRect(0, 0, W, T); }
    const fade = g.createLinearGradient(0, T * .35, 0, T); fade.addColorStop(0, "rgba(0,0,0,0)"); fade.addColorStop(1, k.bg); g.fillStyle = fade; g.fillRect(0, 0, W, T);
    for (let i = 0; i < 5; i++) box(70 + i * ((W - 140 + 16) / 5), 52, (W - 140 + 16) / 5 - 16, 10, 5, i ? "rgba(255,255,255,.4)" : "#ffffff");
    if (logo) { const q = Math.min(300 / logo.naturalWidth, 130 / logo.naturalHeight), w = logo.naturalWidth * q, h = logo.naturalHeight * q; box(W - 70 - w - 40, 98, w + 40, h + 32, 26, "#ffffff"); g.drawImage(logo, W - 70 - w - 20, 114, w, h); }
    line(m.name, T - 70, 112, 700, k.fg);
    const S = 640, x0 = (W - S) / 2, y = T + 30, n = qr.length + 8, u = Math.floor(S / n), o = Math.round((S - u * n) / 2); box(x0 - 18, y - 18, S + 36, S + 36, 46, k.ac); box(x0, y, S, S, 32, "#ffffff");
    g.fillStyle = "#111111"; qr.forEach((r, j) => r.forEach((v, i) => { if (v) g.fillRect(x0 + o + (i + 4) * u, y + o + (j + 4) * u, u, u); }));
    line("صوّر الكود وقلّب في المنيو", y + S + 100, 70, 700, k.fg); line("Scan for the menu", y + S + 176, 44, 400, k.mut, "ltr"); line(m.url.replace(/^https?:\/\//, ""), H - 66, 38, 600, k.mut, "ltr");
    return c;
  }
  /* a painted card (colours with a trim): the cart's triangles along its top and bottom, and a light plate behind the logo */
  if (k.trim) { const n = 20, t = W / n; g.fillStyle = k.ac; for (const [a, b] of [[0, 34], [H, H - 34]]) { for (let i = 0; i < n; i++) { g.beginPath(); g.moveTo(i * t, a); g.lineTo((i + 1) * t, a); g.lineTo((i + .5) * t, b); g.fill(); } } }
  let y = 96;
  if (logo) { const q = Math.min(520 / logo.naturalWidth, 210 / logo.naturalHeight), w = logo.naturalWidth * q, h = logo.naturalHeight * q; if (k.trim) box((W - w) / 2 - 24, y + (210 - h) / 2 - 16, w + 48, h + 32, 24, "#ffffff"); g.drawImage(logo, (W - w) / 2, y + (210 - h) / 2, w, h); y += 250; line(m.name, y + 34, 70, 600, k.fg); y += 110; }
  else { line(m.name, y + 130, 120, 700, k.fg); y += 330; }
  /* the code stays black on white: every phone's camera reads it */
  const S = 820, x0 = (W - S) / 2, n = qr.length + 8, u = Math.floor(S / n), o = Math.round((S - u * n) / 2); box(x0 - 22, y - 22, S + 44, S + 44, 52, k.ac); box(x0, y, S, S, 36, "#ffffff");
  g.fillStyle = "#111111"; qr.forEach((r, j) => r.forEach((v, i) => { if (v) g.fillRect(x0 + o + (i + 4) * u, y + o + (j + 4) * u, u, u); }));
  y += S + 118; line("صوّر الكود وشوف المنيو", y, 78, 700, k.fg); line("Scan for the menu", y + 86, 46, 400, k.mut, "ltr");
  line(m.url.replace(/^https?:\/\//, ""), Math.min(H - 70, y + 190), 40, 600, k.fg, "ltr");
  return c;
};
})();
