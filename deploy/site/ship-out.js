/* «🚚 شركات الشحن» inside the Shopify page and the EasyOrders page (CarrierOuter.cs, api/ship-out.ashx): the merchant links Bosta, ShipBlu, J&T
   or Aramex, and Sellybot follows the parcels of that platform's orders: a failed attempt and its reason on WhatsApp, «رسالة الإنقاذ» to the
   customer, returns, «زبايني» from the company itself. The links are the store's own (the same rows as «متجري»'s «الشحن»).
   dashboard.html loads this file when one of the two pages opens: SbShipOut.open(root, ctx, src)   src: "shopify" | "eo" | "wc" (WooCommerce)
   ctx: { api, fmt, esc, toast, agoAr, file(phone), wa(), pg (dashboard.html pgDraw: the parcels' pager) } */
(function () {
  "use strict";
  var API = "api/ship-out.ashx", C, css = false;
  var EM = { bosta: "🔴", shipblu: "🔵", jt: "🟥", aramex: "🟧" };
  var TONE = { made: "b", picked: "b", transit: "b", out: "b", attempt: "bad", delivered: "ok", returning: "y", returned: "y", cancelled: "g", lost: "bad", hold: "y" };
  var STEPS = {
    bosta: ["افتح حسابك على بوسطة: Settings ثم API Integration، ودوس Request OTP واكتب الكود اللي جالك على موبايلك.", "دوس Create API key. اختار <b dir=\"ltr\">Full access</b> أو <b dir=\"ltr\">Read/Write</b>.", "المفتاح بيظهر مرة واحدة بس. انسخه والصقه هنا."],
    shipblu: ["افتح حسابك على ShipBlu، وادخل Integrations.", "دوس علامة + فوق على اليمين، هيطلع المفتاح.", "انسخه والصقه هنا."],
    jt: ["سجّل على J&T Open Platform (<bdi dir=\"ltr\">open.jtjms-eg.com</bdi>) واختار English من فوق.", "قدّم الاعتماد (Certification) بسجلك التجاري إنت. <b>من غير سجل تجاري J&T مابتدّيش المفاتيح</b>.", "بعد الاعتماد افتح Personal center وانسخ <b dir=\"ltr\">apiAccount</b> و<b dir=\"ltr\">privateKey</b>، واطلب فتح الواجهات (منها <bdi dir=\"ltr\">logistics/trace</bdi>).", "من فرع J&T بتاعك خد <b>كود العميل</b> و<b>الباسورد</b>، واكتبهم هنا."],
    aramex: ["كلّم مندوب أرامكس واطلب <b>يوزر API</b> للربط، منفصل عن يوزر دخولك العادي.", "هيدّيك 6 حاجات: اسم المستخدم، الباسورد، رقم الحساب، الـ PIN، كود الفرع (زي <bdi dir=\"ltr\">CAI</bdi>)، كود الدولة (<bdi dir=\"ltr\">EG</bdi>).", "اكتبهم هنا."]
  };
  var WHY = "🔒 بنطلبها عشان نسأل شركة الشحن عن شحناتك إنت. بتتحفظ متشفّرة ومابتظهرش تاني لحد ولا لينا، ولما تفصل الشركة بتتمسح.";
  var NAME = { shopify: "Shopify", eo: "EasyOrders", wc: "WooCommerce", zid: "Zid", salla: "سلة" }, APP = { zid: 1, salla: 1 };   // APP: these write the parcel's number on the order

  function e(t) { return C.esc(t); }
  function ar(t) { return String(t == null ? "" : t).replace(/[0-9]/g, function (d) { return "٠١٢٣٤٥٦٧٨٩"[d]; }); }
  function local(p) { p = String(p || ""); return p.length === 12 && p.indexOf("20") === 0 ? "0" + p.slice(2) : p ? "+" + p : ""; }
  function plural(v, one, two, few, many) { return v === 1 ? one : v === 2 ? two : C.fmt(v) + " " + (v <= 10 ? few : (many || few)); }
  function parcels(v) { return plural(v, "شحنة واحدة", "شحنتين", "شحنات", "شحنة"); }
  // «📏 حجم الشحنات» (CarrierSize.cs): the company wrote the parcel down bigger than it was sent
  function sizeLine(z, co) {
    var t = z.kind === "fee" ? "مصاريف الشحن بقت " + e(z.now) + " بدل " + e(z.decl) : (z.kind === "kg" ? "إنت بعته بوزن " : "إنت بعته ") + '«<bdi dir="ltr">' + e(z.decl) + "</bdi>»، و" + e(co) + ' سجّلته «<bdi dir="ltr">' + e(z.now) + "</bdi>»";
    return "📏 " + t + (z.extra != null ? (z.sure ? " · زوّد عليك " : " · حوالي ") + C.fmt(z.extra) + " ج.م" : "");
  }
  function get(q) { return C.api(API + "?" + q); }
  function post(body) { return C.api(API, { method: "POST", json: body }); }
  function fld(name, label, o) {
    o = o || {};
    return '<label class="so-f"><span>' + label + '</span><input name="' + name + '" type="' + (o.secret ? "password" : "text") + '" dir="ltr" autocomplete="' + (o.secret ? "new-password" : "off") + '" spellcheck="false"' +
      (o.max ? ' maxlength="' + o.max + '"' : "") + (o.ph ? ' placeholder="' + e(o.ph) + '"' : "") + (o.num ? ' inputmode="numeric"' : "") + ' value="' + e(o.v || "") + '"></label>';
  }
  function form(k) {
    if (k.id === "jt") { var x = k.x || {}, keep = k.linked && x.own; return fld("acc", "apiAccount", { max: 40, num: true, ph: keep ? "محفوظ ••••" + (x.keys || "") : "" }) + fld("pk", "privateKey", { secret: true, max: 200, ph: keep ? "محفوظ" : "" }) + fld("code", "كود العميل", { max: 30, v: k.code || "" }) + fld("key", "الباسورد", { secret: true, max: 100 }); }
    if (k.id === "aramex") return fld("u", "اسم المستخدم (UserName)", { max: 80 }) + fld("key", "الباسورد (Password)", { secret: true, max: 60 }) + '<div class="so-2">' + fld("acc", "رقم الحساب (AccountNumber)", { max: 20, num: true }) + fld("pin", "الـ PIN (AccountPin)", { secret: true, max: 12 }) + '</div><div class="so-2">' + fld("ent", "كود الفرع (AccountEntity)", { max: 3, ph: "CAI" }) + fld("cc", "كود الدولة (AccountCountryCode)", { max: 2, v: "EG" }) + "</div>";
    return fld("key", "المفتاح", { secret: true, max: 600 });
  }

  function style() {
    if (css) return; css = true;
    var s = document.createElement("style");
    s.textContent = ".so{margin-top:12px}.so-head{display:flex;gap:12px;align-items:flex-start}.so-head .so-ic{flex:none;width:42px;height:42px;border-radius:12px;display:grid;place-items:center;font-size:21px;background:var(--soft)}" +
      ".so-head h3{margin:0 0 4px}.so-head p{margin:0;color:var(--muted);font-size:13.5px;line-height:1.7}.so-how{margin:12px 0 0;padding:0;list-style:none;display:grid;gap:6px;font-size:13.5px;line-height:1.7}" +
      ".so-how li{display:flex;gap:8px}.so-warn{margin-top:12px;padding:10px 12px;border-radius:12px;font-size:13.5px;line-height:1.7;background:color-mix(in srgb,#e8a33d 12%,var(--card));border:1px solid color-mix(in srgb,#e8a33d 40%,var(--line))}" +
      ".so-grid{display:grid;gap:10px;grid-template-columns:repeat(auto-fill,minmax(250px,1fr));margin-top:14px}.so-c{border:1px solid var(--line);border-radius:14px;padding:12px 14px;display:grid;gap:8px;align-content:start;background:var(--card)}" +
      ".so-c .so-row1{display:flex;align-items:center;gap:8px}.so-c .so-row1 b{font-size:15px}.so-c .sp{flex:1}.so-c p{margin:0;font-size:13px;line-height:1.7;color:var(--muted)}.so-c .so-err{color:var(--err)}" +
      ".so-pill{display:inline-block;padding:2px 9px;border-radius:999px;font-size:12px;font-weight:700;background:var(--soft);color:var(--muted);white-space:nowrap}.so-pill.ok{background:color-mix(in srgb,var(--ok) 15%,var(--card));color:var(--ok)}" +
      ".so-pill.bad{background:color-mix(in srgb,var(--err) 14%,var(--card));color:var(--err)}.so-pill.y{background:color-mix(in srgb,#e8a33d 18%,var(--card));color:#b7791f}.so-pill.b{background:color-mix(in srgb,#5b6bd6 15%,var(--card));color:#5b6bd6}" +
      ".so-tg{display:flex;gap:8px;align-items:flex-start;font-size:13.5px;line-height:1.6;cursor:pointer}.so-tg input{margin-top:4px;width:auto}.so-btns{display:flex;gap:6px;flex-wrap:wrap}" +
      ".so-form{display:grid;gap:10px;margin-top:4px}.so-form ol{margin:0;padding-inline-start:20px;font-size:13px;line-height:1.8;color:var(--muted)}.so-f{display:grid;gap:4px;font-size:13px}.so-f input{width:100%;box-sizing:border-box}" +
      ".so-2{display:grid;gap:10px;grid-template-columns:1fr 1fr}.so-hand{margin-top:14px;border:1px dashed var(--line);border-radius:14px;padding:10px 14px}.so-hand summary{cursor:pointer;font-weight:700;font-size:14px}" +
      ".so-hand .so-hf{display:grid;gap:10px;grid-template-columns:1.2fr 1fr 1.2fr auto;align-items:end;margin-top:10px}.so-hand select{width:100%}" +
      ".so-chips{display:flex;gap:6px;flex-wrap:wrap;margin:16px 0 10px}.so-chips button{border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:999px;padding:5px 12px;font:inherit;font-size:13px;cursor:pointer}" +
      ".so-chips button.on{background:var(--brand);border-color:var(--brand);color:#fff}.so-list{display:grid;gap:8px}.so-r{border:1px solid var(--line);border-radius:12px;padding:10px 12px;display:grid;gap:4px;background:var(--card)}" +
      ".so-r .so-r1{display:flex;gap:8px;align-items:center;flex-wrap:wrap}.so-r .so-r2{font-size:12.5px;color:var(--muted);line-height:1.7}.so-r .so-why{font-size:13px;line-height:1.6}.so-r .so-btns{margin-top:4px}" +
      ".so-empty{color:var(--muted);font-size:13.5px;padding:8px 2px}" +
      "@media (max-width:640px){.so-hand .so-hf{grid-template-columns:1fr}.so-2{grid-template-columns:1fr}}" +
      // a big screen (2026-12-03): the companies on one side, the parcels on the other
      "@media (min-width:1400px){.so{display:grid;grid-template-columns:minmax(0,1.05fr) minmax(0,1fr);column-gap:24px;align-items:start}.so-grid{grid-template-columns:repeat(2,minmax(0,1fr))}" +
      ".so-b{border-inline-start:1px solid var(--line);padding-inline-start:24px;min-height:100%}.so-b .so-chips{margin-top:0}}";
    document.head.appendChild(s);
  }

  // one page's section; the two pages each have their own (state per root)
  function Section(root, src) {
    var T = null, LF = "", LP = 0, LL = null, LS = 0, opened = null, self = this;
    function linked() { return T ? T.list.filter(function (k) { return k.linked && !k.soon; }) : []; }
    function how() {
      var find = (T.outer.find || []).map(function (id) { var k = T.list.filter(function (x) { return x.id === id; })[0]; return k ? k.name : id; });
      if (APP[src]) return ['<li><span>🔎</span><span>أول ما الطلب يتشحن على ' + NAME[src] + ' بناخد رقم التتبع اللي مكتوب عليه لوحدنا، لو الشحنة مع شركة من اللي تحت. ولو مفيش رقم بندوّر على الشحنة عند ' + e(find.join(" و")) + '، أو اكتب رقم البوليصة تحت.</span></li>'];
      return src === "shopify"
        ? ['<li><span>🔎</span><span>بنلاقي الشحنة لوحدنا من رقم التتبع اللي أبلكيشن شركة الشحن بيكتبه على الأوردر في Shopify.</span></li>']
        : ['<li><span>🔎</span><span>أول ما الأوردر يبقى «' + (src === "wc" ? "اتشحن» أو «خرج للتوصيل" : "في الشحن") + '» على ' + NAME[src] + ' بندوّر على شحنته عند ' + e(find.join(" و")) + ' لوحدنا. J&T وأرامكس: اكتب رقم البوليصة تحت.</span></li>'];
    }
    function draw() {
      var lk = linked();
      root.innerHTML = '<section class="card so"><div class="so-a"><div class="so-head"><span class="so-ic" aria-hidden="true">🚚</span><div><h3>شركات الشحن</h3>' +
        '<p>اربط حسابك على شركة الشحن، وإحنا نتابع شحنات أوردرات ' + NAME[src] + ' بتاعتك. لو التسليم فشل بنقولك السبب على الواتساب، ونبعت للزبون رسالة يقولنا فيها إيه المشكلة، ولو ردّ بنبعتلك ردّه. ونسبة استلام كل زبون في «زبايني» بتبقى من شركة الشحن نفسها.</p></div></div>' +
        (T.outer.whatsapp ? "" : '<div class="so-warn">⚠️ التنبيهات ورسالة الزبون بيطلعوا من رقم واتساب متجرك، وهو مش مربوط دلوقتي. <button type="button" class="btn ghost sm" data-so="wa">اربطه</button></div>') +
        '<ul class="so-how">' + how().join("") + '<li><span>📲</span><span>التنبيه بيوصلك على الواتساب وفي الأبلكيشن 🔔، وكل شركة ليها زرارها تحت.</span></li></ul>' +
        '<div class="so-grid">' + T.list.map(card).join("") + "</div>" +
        (lk.length ? hand(lk) : "") + '</div><div class="so-b">' +   // a big screen: the companies | the parcels
        '<div class="so-chips" role="group" aria-label="الشحنات">' + [["", "كل الشحنات"], ["look", "محتاجة تبص" + (T.outer.look ? " (" + C.fmt(T.outer.look) + ")" : "")], ["open", "في الطريق" + (T.outer.open ? " (" + C.fmt(T.outer.open) + ")" : "")]]
          .map(function (x) { return '<button type="button" data-so="f:' + x[0] + '" class="' + (LF === x[0] ? "on" : "") + '">' + x[1] + "</button>"; }).join("") + "</div>" +
        '<div class="so-list" aria-live="polite"><div class="so-empty">ثانية واحدة...</div></div><nav class="cr-pager sp-pager so-pgn" aria-label="صفحات الشحنات" hidden></nav></div></section>';
      root.hidden = false;
    }
    function card(k) {
      var set = k.set || {}, rescue = set.rescue !== false, tell = set.tell !== false, open = opened === k.id;
      var head = '<div class="so-row1"><b>' + (EM[k.id] || "🚚") + " " + e(k.name) + '</b><span class="sp"></span>' +
        (k.linked ? '<span class="so-pill ' + (k.err ? "bad" : "ok") + '">' + (k.err ? "الربط وقف" : "مربوط") + "</span>" : k.soon ? '<span class="so-pill">قريب</span>' : '<span class="so-pill">مش مربوط</span>') + "</div>";
      if (k.soon) return '<div class="so-c" data-c="' + k.id + '">' + head + "<p>" + e(k.soon) + "</p></div>";
      if (!k.linked && !open) {
        var finds = (T.outer.find || []).indexOf(k.id) >= 0;
        return '<div class="so-c" data-c="' + k.id + '">' + head + "<p>" + (APP[src] ? "بنتابع الشحنات اللي رقمها مكتوب على طلباتك" + (finds ? "، وبندوّر على الباقي لوحدنا." : ".") : src === "eo" || src === "wc" ? (finds ? "بنلاقي شحنات أوردراتك عندها لوحدنا." : "بتكتب رقم البوليصة بنفسك، وإحنا نتابعها.") : "بنتابع الشحنات اللي أبلكيشنها كتب رقمها على أوردراتك.") +
          '</p><div class="so-btns"><button type="button" class="btn sm" data-so="open:' + k.id + '">اربطها</button></div></div>';
      }
      if (!k.linked) return '<div class="so-c" data-c="' + k.id + '">' + head + '<form class="so-form" data-so-link="' + k.id + '"><ol>' + (STEPS[k.id] || []).map(function (x) { return "<li>" + x + "</li>"; }).join("") + "</ol>" + form(k) +
        "<p>" + WHY + '</p><div class="so-btns"><button class="btn sm" type="submit">اربط</button><button type="button" class="btn ghost sm" data-so="close">رجوع</button></div></form></div>';
      return '<div class="so-c" data-c="' + k.id + '">' + head +
        "<p>" + [k.acc ? e(k.acc) : "", k.last4 ? (k.id === "jt" ? "الباسورد" : k.id === "aramex" ? "الحساب" : "المفتاح") + ' <bdi dir="ltr">••••' + e(k.last4) + "</bdi>" : "", k.open ? parcels(k.open) + " في الطريق" : ""].filter(Boolean).join(" · ") + "</p>" +
        (k.err ? '<p class="so-err">' + e(k.err) + ' <button type="button" class="btn ghost sm" data-so="open:' + k.id + '">اربطه تاني</button></p>' : "") +
        '<label class="so-tg"><input type="checkbox" data-so-pref="rescue:' + k.id + '"' + (rescue ? " checked" : "") + "><span>لما التسليم يفشل، ابعت للزبون رسالة من رقم متجرك يقولنا فيها إيه المشكلة</span></label>" +
        '<label class="so-tg"><input type="checkbox" data-so-pref="tell:' + k.id + '"' + (tell ? " checked" : "") + "><span>ابعتلي التنبيهات على الواتساب (الأبلكيشن بيوصله دايمًا)</span></label>" +
        '<div class="so-btns"><button type="button" class="btn ghost sm" data-so="off:' + k.id + '">افصلها</button></div></div>';
    }
    function hand(lk) {
      return '<details class="so-hand"' + ((src === "eo" || src === "wc") && lk.some(function (k) { return (T.outer.find || []).indexOf(k.id) < 0; }) ? " open" : "") + '><summary>✍️ عندك رقم بوليصة؟ تابعه بنفسك</summary>' +
        '<form class="so-hf" data-so-hand="1"><label class="so-f"><span>رقم الأوردر أو موبايل الزبون</span><input name="order" type="text" maxlength="40" placeholder="' + (src === "shopify" ? "#1001" : "1234") + '" autocomplete="off"></label>' +
        '<label class="so-f"><span>الشركة</span><select name="c">' + lk.map(function (k) { return '<option value="' + k.id + '">' + e(k.name) + "</option>"; }).join("") + "</select></label>" +
        '<label class="so-f"><span>رقم البوليصة</span><input name="tracking" type="text" dir="ltr" maxlength="60" autocomplete="off" spellcheck="false"></label><button class="btn sm" type="submit">تابعها</button></form></details>';
    }
    function row(x) {
      var why = x.reason ? x.reason : "";
      return '<div class="so-r"><div class="so-r1"><b>أوردر ' + e(x.name) + "</b>" + (x.customer ? "<span>· " + e(x.customer) + "</span>" : "") +
        '<span class="sp"></span><span class="so-pill ' + (x.state === "off" ? "g" : TONE[x.ours] || "b") + '">' + e(x.text) + "</span></div>" +
        (why && (x.ours === "attempt" || x.ours === "returning" || x.ours === "returned") ? '<div class="so-why">السبب: ' + e(why) + (x.attempts ? " · المحاولة " + ar(x.attempts) : "") + "</div>" : "") +
        (x.size ? '<div class="so-why">' + sizeLine(x.size, x.cName) + "</div>" : "") +
        '<div class="so-r2">' + (EM[x.c] || "🚚") + " " + e(x.cName) + ' · <bdi dir="ltr">' + e(x.tracking) + "</bdi>" + (x.last ? " · آخر تحديث " + e(C.agoAr(x.last)) : "") + (x.phone ? ' · <bdi dir="ltr">' + e(local(x.phone)) + "</bdi>" : "") + "</div>" +
        '<div class="so-btns">' + (x.state === "live" ? '<button type="button" class="btn ghost sm" data-so="ask:' + x.id + '">🔄 حدّث</button>' : "") +
        (x.phone ? '<button type="button" class="btn ghost sm" data-so="file:' + e(x.phone) + '">👤 ملف الزبون</button>' : "") +
        (x.state === "live" ? '<button type="button" class="btn ghost sm" data-so="stop:' + x.id + '">وقّف المتابعة</button>' : "") + "</div></div>";
    }
    // the parcels, 10 a page from the server (page counts from 0 there); a page past the end comes back as the last one. The last
    // call wins: a page turned while another answer is on its way drops that answer
    async function list() {
      var box = root.querySelector(".so-list"), nav = root.querySelector(".so-pgn"), my = ++LS; if (!box) return;
      try {
        var r = await get("a=ship-list&src=" + src + "&f=" + LF + "&page=" + LP); if (my !== LS) return;
        LL = r; LP = LL.page || 0;
        box.innerHTML = LL.list.length ? LL.list.map(row).join("")
          : '<div class="so-empty">' + (linked().length ? (LF ? "مفيش شحنات هنا." : "لسه مفيش شحنات بنتابعها. أول ما أوردر يتشحن هيظهر هنا.") : "اربط شركة الشحن الأول، وشحناتك هتظهر هنا.") + "</div>";
        if (nav && C.pg) C.pg(nav, { page: LP + 1, pages: Math.max(1, Math.ceil(LL.total / LL.size)), total: LL.total, per: LL.size }, LL.list.length, LP + 1, function () { return false; }, function (n) {
          LP = n - 1;
          list().then(function () { if (box.getBoundingClientRect().top < 60) box.scrollIntoView({ behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth", block: "start" }); });
        }, "شحنة");
      } catch (x) { if (my !== LS) return; box.innerHTML = '<div class="so-empty">' + e(x.message) + "</div>"; if (nav) nav.hidden = true; }
    }
    async function refresh() { T = await get("src=" + src); var on = APP[src] ? T.outer[src] : src === "shopify" ? T.outer.shopify : src === "wc" ? T.outer.wc : T.outer.eo; if (!on) { root.hidden = true; root.innerHTML = ""; return; } draw(); await list(); }
    function busy(b, on) { if (b) { b.disabled = on; b.setAttribute("aria-busy", on ? "true" : "false"); } }
    root.onclick = async function (ev) {
      var b = ev.target.closest("[data-so]"); if (!b) return;
      var p = b.dataset.so.split(":"), act = p[0], v = p.slice(1).join(":");
      try {
        if (act === "wa") return C.wa();
        if (act === "f") { LF = v; LP = 0; draw(); return list(); }
        if (act === "open") { opened = v; draw(); list(); var f = root.querySelector('[data-so-link="' + v + '"] input'); if (f) f.focus(); return; }
        if (act === "close") { opened = null; draw(); return list(); }
        if (act === "file") return C.file(v);
        if (act === "off") {
          var k = T.list.filter(function (x) { return x.id === v; })[0];
          if (!(await window.sbConfirm("الربط ده بتاع متجرك كله، فلو عندك «متجري» أو Shopify وEasyOrders مع بعض هيتفصل عندهم كمان." + (k && k.open ? " وعندك " + parcels(k.open) + " في الطريق مش هنعرف حالتهم بعد كده." : ""), { title: "تفصل " + (k ? k.name : "") + "؟", ok: "افصلها", no: "سيبها", danger: true }))) return;
          busy(b, true); await post({ a: "ship-unlink", c: v }); C.toast("اتفصلت."); return refresh();
        }
        if (act === "ask") { busy(b, true); await post({ a: "ship-ask", id: +v }); C.toast("اتحدّثت ✓"); return list(); }
        if (act === "stop") {
          if (!(await window.sbConfirm("مش هنسأل عنها تاني، ومش هيوصلك عنها تنبيهات. بتفضل في القايمة.", { title: "توقّف متابعة الشحنة دي؟", ok: "وقّفها", no: "سيبها", danger: true }))) return;
          busy(b, true); await post({ a: "ship-stop", id: +v, src: src }); C.toast("اتوقفت متابعتها."); return refresh();
        }
      } catch (x) { busy(b, false); C.toast(x.message); }
    };
    root.onchange = async function (ev) {
      var t = ev.target.closest("[data-so-pref]"); if (!t) return;
      var p = t.dataset.soPref.split(":"), body = { a: "ship-prefs", c: p[1], src: src }; body[p[0]] = t.checked;
      t.disabled = true;
      try { T = await post(body); C.toast(t.checked ? "اتفعّلت ✓" : "اتقفلت"); } catch (x) { t.checked = !t.checked; C.toast(x.message); }
      t.disabled = false;
    };
    root.onsubmit = async function (ev) {
      var f = ev.target; ev.preventDefault(); var b = f.querySelector('[type="submit"]'), d = {};
      f.querySelectorAll("input,select").forEach(function (i) { d[i.name] = i.value.trim(); });
      busy(b, true);
      try {
        if (f.dataset.soLink) { d.a = "ship-link"; d.c = f.dataset.soLink; await post(d); opened = null; C.toast("اتربطت ✅"); await refresh(); return; }
        if (f.dataset.soHand) {
          if (!d.order || !d.tracking) { C.toast("اكتب رقم الأوردر ورقم البوليصة."); busy(b, false); return; }
          d.a = "ship-watch"; await post(d); C.toast("هنتابعها ✓"); LF = ""; LP = 0; await refresh(); return;
        }
      } catch (x) { C.toast(x.message); }
      busy(b, false);
    };
    self.refresh = refresh;
  }

  var parts = new WeakMap();
  window.SbShipOut = {
    open: function (root, ctx, src) {
      C = ctx; style();
      var s = parts.get(root); if (!s) { s = new Section(root, src); parts.set(root, s); }
      return s.refresh().catch(function (x) { if (x && x.status === 403) { root.hidden = true; root.innerHTML = ""; } else { root.hidden = false; root.innerHTML = '<div class="card so"><p class="so-empty">' + e(x.message) + "</p></div>"; } });
    }
  };
})();
