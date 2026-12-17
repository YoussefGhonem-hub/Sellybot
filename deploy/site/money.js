/* Pounds for a visitor from Egypt, dollars for one from any other country (Money.cs; the user, 2026-12-17). The public pages ask
   api/plans.ashx through SBMoney.url, so the prices in the answer are already in the visitor's currency; SBMoney.set(answer) then puts
   the right word next to them.
   - SBMoney.url          the plans' address for this visitor (?cc=SA in the page's address shows another country's prices)
   - SBMoney.set(d)       the answer is in: [data-cu] gets the currency's word, [data-abroad] gets its words for a visitor abroad (how to pay by card;
                          [data-abroad-tr] while cards are off: a transfer from abroad)
   - SBMoney.cu()         «ج.م» / «دولار»
   - SBMoney.amt(n)       a price still in pounds (the dashboard's plans), in the account's currency: dashboard.html sets SBMoney.rate
   - SBMoney.text(s)      the same for a price inside a sentence («شهرين بـ 700 ج.م») */
(function () {
  "use strict";
  var cc = /[?&]cc=([A-Za-z]{2})(&|$)/.exec(location.search), D = document;
  // the previewed country stays for this tab's visit: the links to the sign-up form don't carry ?cc=
  cc = cc ? cc[1].toUpperCase() : "";
  try { if (cc) sessionStorage.setItem("sb-cc", cc); else cc = sessionStorage.getItem("sb-cc") || ""; } catch (e) { }
  if (!/^[A-Z]{2}$/.test(cc)) cc = "";
  var M = window.SBMoney = {
    usd: false, rate: 0, cc: "", card: false,
    url: "/api/plans.ashx?m=1" + (cc ? "&cc=" + cc : ""),
    cu: function () { return M.usd ? "دولار" : "ج.م"; },
    amt: function (n) { n = +n || 0; return M.usd && M.rate ? (n > 0 ? Math.ceil(n / M.rate) : 0) : n; },
    text: function (s) {
      return !(M.usd && M.rate) ? s : String(s == null ? "" : s).replace(/(\d[\d,]*)\s*ج\.م/g, function (x, n) { return M.amt(n.replace(/,/g, "")) + " دولار"; });
    },
    // the numbers typed in the page (in pounds, for when the plans don't say): turned before their word changes, so none is left as «230 دولار»
    typed: function (rate) {
      D.querySelectorAll('[data-v="offer"],[data-v="was"],[data-v="from"],[data-v="rent"]').forEach(function (e) {
        var n = +e.textContent.replace(/,/g, ""); if (n > 0 && rate > 0 && !e.sbUsd) { e.sbUsd = 1; e.textContent = Math.ceil(n / rate); }
      });
    },
    words: function () {
      if (!M.usd) return;
      D.querySelectorAll("[data-cu]").forEach(function (e) { e.textContent = M.cu(); });
      D.querySelectorAll("[data-abroad]").forEach(function (e) { e.textContent = e.getAttribute(M.card ? "data-abroad" : "data-abroad-tr") || e.textContent; });
    },
    set: function (d) { var m = d && d.money; if (m) { M.usd = m.cur === "USD"; M.cc = m.cc || ""; M.card = !!m.card; if (M.usd) M.typed(m.rate); M.words(); } return d; }
  };
})();
