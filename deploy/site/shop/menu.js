/* «المنيو» (ShopMenu.cs): the page is whole without this. Here: the visitor's dark mode, the tab of the section on screen, a dish's
   big picture, and the visit's count with where it came from (as core.js; the QR comes with utm_source=qr-menu) */
(() => {
"use strict";
const D = document, R = D.documentElement, en = R.lang === "en";
const ls = { get: (k, d) => { try { const v = JSON.parse(localStorage.getItem(k)); return v == null ? d : v; } catch (e) { return d; } }, set: (k, v) => { try { localStorage.setItem(k, JSON.stringify(v)); } catch (e) { } } };
if (R.hasAttribute("data-auto") && ls.get("ss-th", "") === "dark") R.dataset.th = "dark";

const tabs = [...D.querySelectorAll(".mt a")], bar = D.querySelector(".mt div");
if (tabs.length) {
  let cur = null, wait = 0, pin = null, until = 0;
  const secs = tabs.map(a => D.getElementById(a.hash.slice(1))), still = matchMedia("(prefers-reduced-motion:reduce)").matches;
  const draw = () => {
    wait = 0; const line = bar.getBoundingClientRect().bottom + 24; let i = 0;
    secs.forEach((s, j) => { if (s && s.getBoundingClientRect().top <= line) i = j; });
    if (scrollY > 0 && innerHeight + scrollY >= R.scrollHeight - 2) i = secs.length - 1;   // the last, short section can't reach the top
    if (pin != null) { if (Date.now() < until) i = pin; else pin = null; }                 // the tab pressed stays while the page moves to it
    if (i === cur) return; cur = i;
    tabs.forEach((a, j) => a.setAttribute("aria-current", j === i));
    const r = tabs[i].getBoundingClientRect(), q = bar.getBoundingClientRect(); bar.scrollBy({ left: r.left - q.left - (q.width - r.width) / 2, behavior: still ? "auto" : "smooth" });
  };
  tabs.forEach((a, j) => a.addEventListener("click", () => { pin = j; until = Date.now() + 1200; draw(); }));
  addEventListener("scroll", () => { if (!wait) wait = requestAnimationFrame(draw); }, { passive: true }); draw();
}

D.addEventListener("click", e => {
  const b = e.target.closest("[data-big]"); if (!b) return;
  const g = D.createElement("dialog"), i = D.createElement("img"), p = D.createElement("p"), x = D.createElement("button"), h = b.parentNode.querySelector("h3");
  g.className = "zm"; i.src = b.dataset.big; i.alt = ""; p.textContent = h ? h.textContent : ""; x.type = "button"; x.textContent = "×"; x.setAttribute("aria-label", en ? "Close" : "اقفل");
  g.append(i, p, x); D.body.append(g);
  g.addEventListener("click", () => g.close()); g.addEventListener("close", () => { g.remove(); b.focus(); }); g.showModal();
});

if (!D.body.dataset.pv) try {
  const q = new URLSearchParams(location.search), r = D.referrer ? new URL(D.referrer).hostname : "", s = ["utm_source", "utm_campaign"].map(k => q.get(k)).filter(Boolean).join("/") || (q.get("fbclid") ? "facebook" : "") || (r && r !== location.hostname ? r : "");
  if (s) ls.set("ss-src", s.slice(0, 120));
  const day = new Date().toISOString().slice(0, 10); let h = "";
  if (!sessionStorage.getItem("ss-v")) { sessionStorage.setItem("ss-v", "1"); h += "v"; }
  if (ls.get("ss-day", "") !== day) { ls.set("ss-day", day); h += "d"; }
  if (h) navigator.sendBeacon("/_a/hit", h.includes("v") ? h + "\n" + s.slice(0, 120) : h);
} catch (e) { }
})();
