// The three kinds of business the ads bring besides shops (services.html?t=…, dashboard.html?signup=1&type=…; the ads person, 2026-12-16): their words,
// and the WhatsApp message with the visit's code. The server side is AdVisits.cs.
//   SBBiz.kind("clinic")  → its words, or null when it isn't one of the three
//   SBBiz.code()          → this visit's code (SB-48213), the same for the whole tab session
//   SBBiz.waLink(n, kind) → wa.me link with the ready message
//   SBBiz.tapped(kind)    → the button was tapped: Meta's Contact, and the code kept on the server with this visit's cookies (nothing before a tap)
(function () {
  "use strict";
  var K = {
    clinic: { label: "اسم العيادة", it: "العيادة", your: "عيادتك", wa: "عندي عيادة", cust: "مرضاك" },
    beauty: { label: "اسم السنتر", it: "السنتر", your: "سنترك", wa: "عندي سنتر تجميل", cust: "عميلاتك" },
    services: { label: "اسم النشاط", it: "النشاط", your: "نشاطك", wa: "عندي نشاط خدمات", cust: "عملائك" }
  };
  var mem = "";
  function kind(k) { return Object.prototype.hasOwnProperty.call(K, k || "") ? K[k] : null; }
  function code() {
    if (mem) return mem;
    try { mem = sessionStorage.getItem("sb-code") || ""; } catch (e) { }
    if (!/^SB-\d{5}$/.test(mem)) { mem = "SB-" + (10000 + Math.floor(Math.random() * 90000)); try { sessionStorage.setItem("sb-code", mem); } catch (e) { } }
    return mem;
  }
  function waLink(n, k) { return "https://wa.me/" + n + "?text=" + encodeURIComponent("أهلًا، " + K[k].wa + " وعايز أجرب Sellybot. كود " + code()); }
  function tapped(k) {
    try { fetch("/api/plans.ashx?action=visit", { method: "POST", credentials: "same-origin", keepalive: true, headers: { "Content-Type": "application/json", "X-Requested-With": "fetch" }, body: JSON.stringify({ code: code(), type: k }) }).catch(function () { }); } catch (e) { }
    if (window.sbTrack) window.sbTrack("Contact", { content_name: "whatsapp", content_category: k });
  }
  window.SBBiz = { kind: kind, code: code, waLink: waLink, tapped: tapped };
})();
