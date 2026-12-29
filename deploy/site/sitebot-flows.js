/*
 * Sellybot's own chat: forms inside the chat. widget.js loads this for store "sellybot" only, when the assistant opens a form
 * (the open_form tool -> an SSE "action" event) or the page asks for one (window.storeChat.flow("signup")).
 * Each form asks one question at a time, checks the answer, and sends everything to the same APIs the dashboard uses
 * (api/auth.ashx, api/plans.ashx, api/support.ashx, api/sitebot.ashx). Passwords and payment numbers never reach the assistant.
 * h = the host from widget.js: say, html, ask, choose, api, busy, note, err.
 */
(function () {
  var TITLES = { signup: "إنشاء حساب", login: "تسجيل الدخول", plan: "الاشتراك في باقة", whatsapp: "أرقام الواتساب", ticket: "تذكرة دعم" };
  var SUPPORT = "https://wa.me/201041775955";

  function en(v) {   // Arabic and Persian digits -> 0-9
    return String(v == null ? "" : v).replace(/[٠-٩]/g, function (d) { return String(d.charCodeAt(0) - 0x660); }).replace(/[۰-۹]/g, function (d) { return String(d.charCodeAt(0) - 0x6F0); });
  }
  function fmt(n) { return Number(n || 0).toLocaleString("en-US"); }
  function normRef(v) { return en(v).toUpperCase().replace(/[^A-Z0-9]/g, ""); }
  // a phone number typed as «الرقم المرجعي» (2026-11-30: requests sent before paying, with our transfer number in it); the server says the same
  // ref is the known phone number, also with a digit more, less or wrong (012293911550 = our transfer number and a 0); Billing.NearPhone
  function nearPhone(ref, known) {
    var d = String(known || "").replace(/\D/g, ""); if (!/^\d{9,15}$/.test(ref) || d.length < 10) return false;
    var core = d.slice(-10), k = "0" + core, m = Math.min(ref.length, k.length), p = 0, t = 0;
    if (ref.indexOf(core) >= 0) return true;
    while (p < m && ref[p] === k[p]) p++;
    while (t < m - p && ref[ref.length - 1 - t] === k[k.length - 1 - t]) t++;
    return Math.max(ref.length, k.length) - p - t <= 1;
  }
  function refPhone(x, pay) {
    if (pay && nearPhone(x, pay)) return pay + " ده رقمنا اللي بتحوّل عليه، مش الرقم المرجعي. حوّل المبلغ الأول، وبعد التحويل هيظهرلك «الرقم المرجعي» في InstaPay أو في رسالة التحويل.";
    return /^01[0125]\d{8}$/.test(x) ? "ده رقم موبايل، مش الرقم المرجعي. الرقم المرجعي بيظهرلك بعد ما التحويل يتم، في InstaPay أو في رسالة التحويل." : null;
  }
  function mobile(v) {   // an Egyptian mobile in any common form -> 01xxxxxxxxx, or null
    var d = en(v).replace(/\D/g, "");
    if (/^201[0125]\d{8}$/.test(d)) d = "0" + d.slice(2);
    else if (/^1[0125]\d{8}$/.test(d)) d = "0" + d;
    return /^01[0125]\d{8}$/.test(d) ? d : null;
  }
  function ownerPhone(v) {   // the owner's WhatsApp at sign-up (the server checks the same): Egyptian mobile, or a country code + 10-15 digits
    var d = en(v).replace(/\D/g, "");
    if (d.indexOf("00") === 0) d = d.slice(2);
    if (/^01[0125]\d{8}$/.test(d)) d = "2" + d; else if (/^1[0125]\d{8}$/.test(d)) d = "20" + d;
    if (d.charAt(0) === "0" || d.length < 10 || d.length > 15) return null;
    return d.indexOf("20") === 0 && !/^201[0125]\d{8}$/.test(d) ? null : d;
  }
  function dateAr(iso) { try { return new Date(iso).toLocaleDateString("ar-EG-u-nu-latn", { day: "numeric", month: "long", year: "numeric" }); } catch (e) { return ""; } }
  function dashUrl(h) { return h.base + "dashboard.html"; }
  function goDash(h) { if (/dashboard\.html$/i.test(location.pathname)) location.reload(); else location.href = dashUrl(h); }
  // «المجانية» (FreeTrial.cs): starts the free trial, and Meta's StartTrial from this page too (the server's id: counted once)
  async function startFree(h) {
    var r = await h.api("api/plans.ashx?action=trial", {});
    if (!r.ok) { await h.say("⚠️ " + msgOf(r, "مقدرناش نبدأ التجربة دلوقتي.")); return false; }
    try {
      var a = await h.api("api/auth.ashx?action=ads");
      if (a.ok && a.data && a.data.eid && window.sbTrack) {
        var td = { currency: "EGP", value: 0, content_name: "المجانية" }; if (a.data.cat) td.content_category = a.data.cat; if (a.data.lp) td.landing_page = a.data.lp;
        window.sbTrack("StartTrial", td, { eid: a.data.eid, xid: a.data.xid, em: a.data.em });
        await h.api("api/auth.ashx?action=ads-sent", {});
      }
    } catch (e) { }
    var d = r.data || {};
    h.note("الزائر بدأ التجربة المجانية («المجانية») دلوقتي");
    await h.say("🎉 **التجربة المجانية بدأت!** " + (d.days || 3) + " أيام بكل المميزات، ولحد " + fmt(d.messages || 500) + " رسالة. ابدأ ضيف داتا متجرك من لوحة التحكم عشان المساعد يعرف يرد.");
    return true;
  }
  async function whoAmI(h) { var r = await h.api("api/auth.ashx?action=me"); return r.ok && r.data && r.data.slug ? r.data : null; }
  function msgOf(r, fallback) { return (r && r.data && r.data.message) || fallback || "حصلت مشكلة، جرّب تاني."; }

  // the buttons after an account is ready
  async function afterAccount(h, stop, store, isNew) {
    await h.say(isNew
      ? "🎉 **حسابك اتعمل، وانت مسجّل دخول دلوقتي!**\nابدأ «المجانية»: **3 أيام بكل المميزات و500 رسالة** تجرّب بيها المساعد على داتا متجرك، ببلاش.\nلينك الشات بتاعك: " + h.base + "?store=" + store.slug
      : "أهلاً بيك تاني يا **" + store.name + "** 👋 انت مسجّل دخول دلوقتي.");
    if (stop()) return { done: true };
    var meNow = isNew ? await whoAmI(h) : null, canFree = !!(meNow && meNow.usage && meNow.usage.trialCan);
    if (canFree) {
      var f0 = await h.choose([{ label: "🎁 ابدأ التجربة المجانية", sub: "3 أيام بكل المميزات · 500 رسالة", v: "free" }, { label: "💎 اشترك في باقة", v: "plan" }]);
      if (stop()) return { done: true };
      if (f0.v === "plan") return plan(h, stop, {});
      await startFree(h);
      if (stop()) return { done: true };
    }
    var pick = await h.choose([
      { label: "افتح لوحة التحكم ←", v: "dash" },
      { label: "💎 اشترك في باقة", v: "plan" },
      { label: "تمام كده 👍", v: "ok" }]);
    if (pick.v === "dash") { goDash(h); return { done: true }; }
    if (pick.v === "plan") return plan(h, stop, {});
    await h.say("تمام 🙌 لو عايز أي حاجة تانية اسألني هنا. ولما تفتح لوحة التحكم ابدأ بـ «🎓 علّم مساعدك» (ارفع ملف منتجاتك أو اكتب نص)، أو اربط متجرك من «🔗 ربط بحساباتك».");
    return { done: true };
  }

  // ---------------------------------------------------------------- sign up
  // the same rule as WaSignup.NotAName: the email / a link, more than 10 words, or 5+ words with «انا», «ده», «عشان»…
  function looksLikeTalk(v) {
    var words = v.split(/\s+/).filter(Boolean).length;
    if (/@|https?:\/\/|www\.|(^|\s)(ال|و)?(ايميل|إيميل|اميل|إميل|ايميلي|إيميلي|جيميل|جيميلي|جي ميل|gmail|email|e-mail|باسورد|الباسورد|password)(\s|$)/i.test(v)) return true;
    return words > 10 || (words >= 5 && /(^|\s)(و)?(انا|أنا|احنا|إحنا|ده|دي|دا|عامل|عاملة|عامله|عندي|عندنا|بيه|بيها|كذا|عشان|علشان|لان|لأن|بس|يعني|ممكن|ازاي|إزاي|ليه|كنت|كان|مش|لازم|محتاج|عايز|عاوز|حضرتك)(\s|$)/.test(v));
  }
  async function signup(h, stop, a) {
    var cur = await whoAmI(h);
    if (cur) { await h.say("انت مسجّل دخول بالفعل بحساب **" + cur.name + "** 👋"); return afterAccount(h, stop, cur, false); }
    // 4 questions: no «معرّف المتجر» since 2026-12-05 (the CRO review: an English-only must-answer scares a phone owner off), the
    // server makes it from the name (AccountHandlers FreeSlug), like the website's form and the app
    await h.say("يلا بينا 🚀 هعملك حسابك في **4 أسئلة** بس، وبعدها تبدأ «المجانية» بدوسة واحدة (3 أيام و500 رسالة، من غير كارت).\nأولًا: **اسم متجرك أو نشاطك** إيه؟");
    var f = { name: "", email: "", phone: "", password: "", sent: false }, step = "name", notName = "";
    while (!stop()) {
      if (step === "name") {
        // a sentence or words about the email aren't a name (2026-12-28, WaSignup.NotAName: store 299 was named «الجيميل ده انا عامل بيه
        // كذا نشاط…»); the same words sent again are taken as they are
        f.name = (await h.ask({ placeholder: "مثلًا: متجر النور", max: 100, check: function (v) {
          v = v.trim().replace(/\s+/g, " ");
          if (v.length < 2) return "اكتب اسم المتجر أو النشاط (حرفين على الأقل) 🙏";
          if (v !== notName && looksLikeTalk(v)) { notName = v; return "ده شكله كلام مش اسم 🙂 اكتب اسم المتجر أو النشاط بس، زي ما الزباين يعرفوه (مثلًا: جزارة النور). ولو ده فعلًا الاسم ابعته تاني."; }
          return null; } })).trim().replace(/\s+/g, " ").replace(/^((هو|هي)\s+)?(اسمه|اسمها|اسمو|الاسم|اسم\s+(المحل|المتجر|النشاط|البراند|الصفحة|الصفحه|الشركة|الشركه|البيدج|البيج))(\s*[:\-–]\s*|\s+)(?=\S)/, "");
        await h.say("حلو 👌 **إيميلك** إيه؟ هتسجّل بيه الدخول بعد كده.");
        step = "email"; continue;
      }
      if (step === "email") {
        var em = (await h.ask({ type: "email", placeholder: "name@gmail.com", max: 200, autocomplete: "email",
          check: function (v) { return /^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(v.trim()) ? null : "الإيميل ده شكله مش مظبوط. اكتبه كامل، مثلًا name@gmail.com"; } })).trim();
        if (stop()) break;
        var r = await h.api("api/sitebot.ashx?action=check&email=" + encodeURIComponent(em));
        if (!r.ok) { await h.say(msgOf(r, "مقدرناش نتأكد من الإيميل. اكتبه تاني.")); continue; }
        if (!r.data.ok) {
          if (!r.data.taken) { await h.say(r.data.message); continue; }
          await h.say("الإيميل ده عنده حساب على Sellybot بالفعل 🙂");
          var p = await h.choose([{ label: "ده حسابي، سجّلني دخول", v: "login" }, { label: "هكتب إيميل تاني", v: "again" }]);
          if (p.v === "login") return login(h, stop, { email: em, cont: a && a.cont });
          await h.say("تمام، اكتب الإيميل التاني:"); continue;
        }
        f.email = em;
        if (!f.phone) {
          await h.say("تمام ✅ **رقم الواتساب بتاعك** إيه؟\nلازم يكون رقم **عليه واتساب**، وكل رقم ليه حساب واحد بس. عليه بيوصلك كود «نسيت الباسورد؟» والتقرير الأسبوعي والتنبيهات المهمة. ممكن يكون رقمك الشخصي (مش لازم رقم المتجر)، ومش بيظهر لزباينك.");
          step = "phone"; continue;
        }
        step = f.sent ? "passagain" : "passask"; continue;
      }
      if (step === "phone") {
        var ph = ownerPhone(await h.ask({ type: "tel", placeholder: "مثلًا: 01001234567", max: 20, autocomplete: "tel",
          check: function (v) { return ownerPhone(v) ? null : "اكتب رقم واتساب صح، مثلًا 01001234567 (أو برمز الدولة لو برّه مصر)."; } }));
        if (stop()) break;
        // one WhatsApp number, one account (2026-12-12): said here, before the password. The server checks it again at the end
        var pc = await h.api("api/sitebot.ashx?action=check&phone=" + encodeURIComponent(ph));
        if (pc.ok && pc.data && !pc.data.ok) {
          await h.say(pc.data.message);
          if (pc.data.taken) {
            var pp = await h.choose([{ label: "ده حسابي، سجّلني دخول", v: "login" }, { label: "هكتب رقم تاني", v: "again" }]);
            if (pp.v === "login") return login(h, stop, { cont: a && a.cont });
            await h.say("تمام، اكتب رقم الواتساب التاني:");
          }
          continue;
        }
        f.phone = ph;
        step = f.sent ? "passagain" : "passask"; continue;   // after the server refused the number: only the password again
      }
      if (step === "passask") {
        await h.say("آخر سؤال 🔒 اختار **باسورد** لحسابك (8 حروف أو أرقام على الأقل).\nالباسورد مش بيتبعت للمساعد ولا بيتحفظ في المحادثة.");
        step = "password"; continue;
      }
      if (step === "passagain") { await h.say("تمام ✅ اكتب **الباسورد** تاني 🔒"); step = "password"; continue; }
      if (step === "password") {
        f.password = await h.ask({ type: "password", placeholder: "الباسورد (8 على الأقل)", max: 100, autocomplete: "new-password",
          check: function (v) { return v.length < 8 ? "الباسورد لازم يكون 8 حروف أو أرقام على الأقل." : null; } });
        step = "send"; continue;
      }
      if (step === "send") {
        if (stop()) break;
        h.busy(true); await h.say("⏳ بعمل حسابك…");
        var res = await h.api("api/auth.ashx?action=signup", { name: f.name, email: f.email, phone: f.phone, password: f.password, type: (window.__sbData && window.__sbData.content_category) || "", lp: location.pathname });   // the ads' pages: the kind of business, and the page (SellyAds.Landing)
        h.busy(false); f.password = ""; f.sent = true;
        if (res.ok && res.data && res.data.slug) {
          var ads = res.data.ads || {};
          if (window.sbTrack) window.sbTrack("CompleteRegistration", {}, { eid: ads.eid, xid: ads.xid, em: f.email });   // Sellybot's ads (pixel.js, SellyAds.cs): a new account
          h.note("الزائر عمل حساب جديد على Sellybot من الشات: متجر «" + res.data.name + "» بالمعرّف " + res.data.slug + "، وهو مسجّل دخول دلوقتي. التجربة المجانية لسه مابدأتش: بتبدأ لما يختار «المجانية»");
          if (a && a.cont) { await h.say("🎉 حسابك اتعمل وانت مسجّل دخول دلوقتي! نكمّل 👇"); return { store: res.data }; }
          return afterAccount(h, stop, res.data, true);
        }
        var code = res.data && res.data.error;
        await h.say("⚠️ " + msgOf(res));
        // the id the server picked was taken in the same second (it picks a free one): it picks again with the password typed again
        if (code === "slug_taken" || code === "reserved_slug" || code === "bad_slug") { step = "passagain"; continue; }
        if (code === "email_taken" || code === "bad_email") { step = "email"; await h.say("اكتب إيميل تاني:"); continue; }
        if (code === "bad_phone" || code === "phone_taken") { step = "phone"; await h.say("اكتب رقم الواتساب بتاعك تاني:"); continue; }
        if (code === "weak_password") { step = "password"; continue; }
        if (code === "bad_name") { step = "name"; continue; }
        return { done: false };
      }
    }
    return { cancelled: true, silent: true };
  }

  // ---------------------------------------------------------------- log in
  async function login(h, stop, a) {
    var cur = await whoAmI(h);
    if (cur) { await h.say("انت مسجّل دخول بالفعل بحساب **" + cur.name + "** 👋"); return afterAccount(h, stop, cur, false); }
    var id = a && a.email;
    if (!id) {
      await h.say("تمام 🔑 اكتب **الإيميل أو رقم الواتساب** اللي سجّلت بيه (أو معرّف المتجر):");
      id = (await h.ask({ placeholder: "الإيميل أو رقم الواتساب", max: 200, autocomplete: "username", check: function (v) { return v.trim().length < 3 ? "اكتب الإيميل أو رقم الواتساب." : null; } })).trim();
    }
    for (var tries = 0; tries < 3 && !stop(); tries++) {
      await h.say(tries ? "اكتب الباسورد تاني:" : "اكتب **الباسورد** 🔒 (مش بيتبعت للمساعد):");
      var pw = await h.ask({ type: "password", placeholder: "الباسورد", max: 100, autocomplete: "current-password" });
      if (stop()) break;
      h.busy(true);
      var r = await h.api("api/auth.ashx?action=login", { email: id, password: pw });
      h.busy(false); pw = "";
      if (r.ok && r.data && r.data.role === "superadmin") { await h.say("ده حساب الإدارة 👑 افتح لوحة الإدارة من هنا: " + h.base + "admin.html"); return { done: true }; }
      if (r.ok && r.data && r.data.slug) {
        h.note("الزائر سجّل دخول من الشات بحساب متجر «" + r.data.name + "»");
        if (a && a.cont) { await h.say("أهلاً يا **" + r.data.name + "** 👋 انت مسجّل دخول دلوقتي. نكمّل 👇"); return { store: r.data }; }
        return afterAccount(h, stop, r.data, false);
      }
      if (r.status === 429) { await h.say("⚠️ " + msgOf(r)); return { done: false }; }
      await h.say("⚠️ " + msgOf(r, "الإيميل أو الباسورد مش مظبوطين."));
      var p = await h.choose([{ label: "جرّب تاني", v: "again" }, { label: "نسيت الباسورد", v: "forgot" }]);
      if (p.v === "forgot") {
        await h.say("ولا يهمك 🙏 افتح صفحة الدخول " + h.base + "dashboard.html ودوس «نسيت الباسورد؟» واكتب إيميلك أو رقم الواتساب اللي سجّلت بيه: هيوصلك كود على الواتساب وتعمل باسورد جديد.\nولو الكود ماوصلش كلّمنا على واتساب الدعم: " + SUPPORT);
        return { done: true };
      }
    }
    return { done: false };
  }

  // ---------------------------------------------------------------- an account first (plan, WhatsApp, ticket)
  async function needAccount(h, stop, why) {
    var cur = await whoAmI(h);
    if (cur) return cur;
    await h.say(why + " لازم تكون مسجّل دخول على حسابك الأول.");
    var p = await h.choose([{ label: "عندي حساب، سجّلني دخول", v: "login" }, { label: "🚀 اعمل حساب جديد", v: "signup" }]);
    if (stop()) return null;
    var res = p.v === "login" ? await login(h, stop, { cont: true }) : await signup(h, stop, { cont: true });
    return res && res.store ? res.store : null;   // signed in: the form that asked carries on
  }

  // the payment part of a request: total, where to pay, then method / reference / the number paid from / note
  async function pay(h, stop, total, extraWhat, lines) {
    var pub = (await h.api("api/plans.ashx")).data || {};
    var num = en(pub.payNumber || "").replace(/\D/g, "") || "01229391155";
    var box = h.html("💳 <b>المطلوب تحوّله: " + fmt(total) + " ج.م</b>" + (extraWhat ? "<br><small>" + h.esc(extraWhat) + "</small>" : "") +
      (lines || []).map(function (x) { return "<br><small>" + h.esc(x) + "</small>"; }).join("") +
      "<br>حوّل على <b>InstaPay</b> أو <b>أورانج كاش</b> للرقم: <b dir=\"ltr\">" + num + "</b> <button type=\"button\" class=\"copy\">نسخ</button>" +
      (pub.payQr ? "<img class=\"qr\" alt=\"InstaPay QR\" src=\"" + h.base + "api/plans.ashx?payqr=1&v=" + encodeURIComponent(pub.payQr) + "\">" : "") +
      (pub.paymentInfo ? "<div>" + h.md(String(pub.paymentInfo)) + "</div>" : ""));
    var cp = box.querySelector(".copy");
    if (cp) cp.onclick = function () { try { navigator.clipboard.writeText(num); cp.textContent = "اتنسخ ✓"; } catch (e) {} };
    var p = await h.choose([{ label: "✅ حوّلت", v: "paid" }, { label: "⏸️ هحوّل بعدين", v: "later" }]);
    if (p.v === "later") {
      await h.say("تمام 👍 لما تحوّل، قولّي «حوّلت» هنا أو كمّل الطلب من «باقتي» في لوحة التحكم.");
      return null;
    }
    var f = {};
    await h.say("حوّلت بإيه؟");
    var m = await h.choose([{ label: "InstaPay", v: "InstaPay" }, { label: "أورانج كاش", v: "أورانج كاش" }, { label: "كاش", v: "كاش" }]);
    f.method = m.v;
    await h.say("اكتب **الرقم المرجعي** اللي ظهرلك بعد التحويل (في رسالة InstaPay أو أورانج كاش):");
    f.refNo = normRef(await h.ask({ placeholder: "الرقم المرجعي", max: 40,
      check: function (v) { var x = normRef(v); return x.length < 6 || x.length > 30 ? "الرقم المرجعي لازم يكون من 6 لـ 30 حرف أو رقم (إنجليزي). هتلاقيه في رسالة التحويل." : refPhone(x, num); } }));
    await h.say("وإيه **الرقم أو الحساب** اللي حوّلت منه؟");
    f.ref = (await h.ask({ placeholder: "مثلًا: 01001234567", max: 100, check: function (v) { return v.trim().length < 3 ? "اكتب الرقم أو الحساب اللي حوّلت منه." : null; } })).trim();
    await h.say("أي ملاحظة للإدارة؟ (اختياري)");
    var n = await h.choose([{ label: "مفيش", v: "" }], { typed: true, placeholder: "اكتب ملاحظتك أو دوس «مفيش»" });
    f.note = n.typed != null ? n.typed.slice(0, 500) : "";
    return stop() ? null : f;
  }

  // sends a request; on a fixable error asks that one thing again
  async function sendRequest(h, stop, body, payInfo, doneText) {
    for (var i = 0; i < 4 && !stop(); i++) {
      h.busy(true); await h.say("⏳ ببعت الطلب…");
      var r = await h.api("api/plans.ashx?action=request", Object.assign({}, body, payInfo));
      h.busy(false);
      if (r.ok && r.data && r.data.ok) { await h.say(doneText); return true; }
      var code = r.data && r.data.error;
      await h.say("⚠️ " + msgOf(r));
      if (code === "need_refno" || code === "ref_used" || code === "ref_is_phone") {
        payInfo.refNo = normRef(await h.ask({ placeholder: "الرقم المرجعي", max: 40,
          check: function (v) { var x = normRef(v); return x.length < 6 || x.length > 30 ? "الرقم المرجعي لازم يكون من 6 لـ 30 حرف أو رقم (إنجليزي)." : refPhone(x); } }));
        continue;
      }
      if (code === "need_ref") { payInfo.ref = (await h.ask({ placeholder: "الرقم أو الحساب اللي حوّلت منه", max: 100 })).trim(); continue; }
      if (code === "bad_wa_phone") { body.waPhone = await askPhone(h); continue; }
      return false;   // has_pending, next_waiting, no_plan, wa_running...: the message says it all
    }
    return false;
  }

  // what a request comes to, from the server (the same sum that will be recorded): the old price, «دعوة تاجر» pounds, the WhatsApp numbers
  async function quote(h, body) {
    h.busy(true);
    var r = await h.api("api/plans.ashx?action=request", Object.assign({ dry: true }, body));
    h.busy(false);
    if (r.ok && r.data && r.data.dry) return r.data;
    await h.say("⚠️ " + msgOf(r, "مقدرناش نحسب المبلغ دلوقتي. جرّب تاني، أو ابعت الطلب من «باقتي» في لوحة التحكم."));
    return null;
  }
  function numbersAr(n) { return n === 1 ? "رقم واحد" : n === 2 ? "رقمين" : fmt(n) + (n <= 10 ? " أرقام" : " رقم"); }
  // the lines under the amount: why it's this much
  function why(q) {
    var l = [];
    if (q.oldPrice != null && q.regular > q.oldPrice) l.push("🔒 بسعرك القديم " + fmt(q.oldPrice) + " ج.م بدل " + fmt(q.regular));
    if (q.refAmount > 0) l.push("🎁 خصم دعوة تاجر: −" + fmt(q.refAmount) + " ج.م");
    if (q.couponValue > 0) l.push("🎟️ كوبون " + q.couponCode + ": −" + fmt(q.couponValue) + " ج.م");
    if (q.waAmount > 0) l.push("📱 الواتساب: " + (q.waAdd ? numbersAr(q.waCount) + " × " + fmt(q.waUnit) + " ج.م × " + fmt(q.waDays) + " يوم من 30 = " + fmt(q.waAmount) + " ج.م"
      : q.waCount > 1 || q.waTotal > 1 ? numbersAr(q.waCount) + " × " + fmt(q.waUnit) + " = " + fmt(q.waAmount) + " ج.م في الشهر" : fmt(q.waAmount) + " ج.م في الشهر"));
    return l;
  }

  async function askPhone(h) {
    return mobile(await h.ask({ type: "tel", placeholder: "01001234567", max: 20, check: function (v) { return mobile(v) ? null : "اكتب رقم موبايل مصري صح، مثلًا 01001234567."; } }));
  }

  async function pendingStop(h, mine) {
    var p = (mine.requests || []).filter(function (x) { return x.status === "pending"; })[0];
    if (!p) return false;
    await h.say("عندك طلب لسه بيتراجع" + (p.at ? " من يوم " + dateAr(p.at) : "") + " ⏳ أول ما الإدارة ترد هتلاقي الرد في «باقتي»، وتقدر تسألني عنه هنا.\nلو عايز تغيّره، الغيه من «باقتي» وابعت طلب جديد.");
    return true;
  }

  // an account outside Egypt (Money.cs): prices in dollars, paid from «باقتي» only (by card; while cards are off, a transfer from abroad)
  function abroad(me) { return !!(me && me.money && me.money.cur === "USD"); }
  async function byCard(h, me) {
    if (!me.money.card) await h.say("الأسعار عندك بالدولار، والدفع بتحويل من تطبيق التحويل بتاعك (زي urpay أو الراجحي أو STC Bank). اختار من «باقتي» في لوحتك وهتلاقي بيانات التحويل هناك، وبنفعّلها أول ما التحويل يوصل 💎\n[افتح «باقتي»](" + h.base + "dashboard.html#plan)");
    else await h.say("الأسعار عندك بالدولار، والدفع بالكارت من «باقتي» في لوحتك: اختار وادفع، وبيشتغل لوحده أول ما الدفع يتم 💎\n[افتح «باقتي»](" + h.base + "dashboard.html#plan)");
    return { done: true };
  }

  // ---------------------------------------------------------------- a plan: new, renew, upgrade or a lower one
  async function plan(h, stop, a) {
    var me = await needAccount(h, stop, "عشان تشترك في باقة،");
    if (!me) return { done: true };
    var pub = (await h.api("api/plans.ashx")).data || {}, mineR = await h.api("api/plans.ashx?mine=1"), mine = mineR.data || {};
    if (!mineR.ok) { await h.say("⚠️ " + msgOf(mineR, "مقدرناش نجيب بيانات حسابك دلوقتي.")); return { done: false }; }
    if (await pendingStop(h, mine)) return { done: true };
    // an account outside Egypt pays in dollars by card, on XPay's page: from «باقتي»
    if (abroad(me)) {
      if (me.usage && me.usage.trialCan && !(me.plan && me.plan.name)) {
        await h.say("تبدأ بإيه؟");
        var fp = await h.choose([{ label: "المجانية 🎁", sub: "3 أيام بكل المميزات · 500 رسالة · ببلاش", v: "free" }, { label: "💎 باقة مدفوعة", v: "paid" }]);
        if (fp.v === "free") { await startFree(h); return { done: true }; }
      }
      return byCard(h, me);
    }
    // «عرض الشهرين» (p.once): once per merchant; one they already asked for (me.onceUsed) isn't offered again
    var used = me.onceUsed || [], plans = (pub.plans || []).filter(function (p) { return !p.once || used.indexOf(p.id) < 0; }), changes = {};
    (mine.changes || []).forEach(function (c) { changes[c.planId] = c; });
    if (!plans.length) { await h.say("مفيش باقات متاحة دلوقتي 🙏 كلّمنا: " + SUPPORT); return { done: false }; }
    function price(p) { return p.finalPrice != null ? p.finalPrice : p.priceEgp; }
    function sub(p) {
      var c = changes[p.id] || {}, mineP = c.newPrice != null ? c.newPrice : price(p), wa = p.includesWa ? " · الواتساب جواها" : "";   // mineP: with the store's old price, if it has one
      if (c.blocked) return "مش متاحة دلوقتي";
      if (c.kind === "upgrade") return "ترقية · تدفع " + fmt(c.amount) + " ج.م بس" + wa;
      if (c.kind === "renew") return "تجديد · " + fmt(mineP) + " ج.م" + wa;
      if (c.kind === "downgrade") return "تبدأ بعد باقتك · " + fmt(mineP) + " ج.م" + wa;
      var len = p.durationDays && p.durationDays !== 30 ? " لـ " + (p.durationDays === 60 ? "شهرين" : fmt(p.durationDays) + " يوم") : " في الشهر";
      return fmt(mineP) + " ج.م" + len + (p.once ? " · عرض لمرة واحدة" : "") + (p.pool && p.messages ? " · لحد " + fmt(p.messages.small) + " رسالة رصيد واحد" : "") + wa;
    }
    // «المجانية»: first, while this store can still take it
    var canFree = !!(me.usage && me.usage.trialCan) && !(me.plan && me.plan.name);
    if (canFree && /مجان|تجرب|free/i.test(String((a && a.plan) || ""))) { await startFree(h); return { done: true }; }
    var chosen = null, want = String((a && a.plan) || "").replace(/\s/g, "");
    if (want) chosen = plans.filter(function (p) { var n = String(p.name).replace(/\s/g, ""); return n === want || n.indexOf(want) >= 0 || want.indexOf(n) >= 0; })[0] || null;
    if (!chosen) {
      await h.say("اختار الباقة 💎" + (me.plan && me.plan.name ? " (انت دلوقتي على باقة " + me.plan.name + ")" : ""));
      var pk = await h.choose((canFree ? [{ label: "المجانية 🎁", sub: "3 أيام بكل المميزات · 500 رسالة · ببلاش", free: true }] : [])
        .concat(plans.map(function (p) { return { label: p.name + (p.isFeatured ? " ⭐" : ""), sub: sub(p), plan: p }; })));
      if (pk.free) { await startFree(h); return { done: true }; }
      chosen = pk.plan;
    } else await h.say("باقة **" + chosen.name + "**: " + sub(chosen));
    if (stop()) return { cancelled: true, silent: true };
    var ch = changes[chosen.id] || { kind: "new" };
    if (ch.blocked) { await h.say("⚠️ " + ch.blocked); return { done: false }; }
    if (ch.kind === "upgrade") await h.say("⬆️ الترقية بتشتغل أول ما نأكد الدفع، وبتدفع " + (me.usage && me.usage.pool ? "**تمن الـ " + fmt(ch.days) + " يوم اللي فاضلين بعد خصم اللي فاضلك في باقتك**: " : "**فرق السعر عن الـ " + fmt(ch.days) + " يوم اللي فاضلين** بس: ") + fmt(ch.amount) + " ج.م. وميعاد التجديد بيفضل زي ما هو.");
    else if (ch.kind === "downgrade") await h.say("⬇️ هتفضل على باقة " + (ch.curName || "الحالية") + " لحد آخر يوم فيها، وباقة " + chosen.name + " تبدأ لوحدها يوم " + dateAr(ch.startsAt) + ".");
    else if (ch.kind === "renew") await h.say("🔁 التجديد بيبدأ بعد ما مدتك الحالية تخلص، فمش هتخسر ولا يوم.");
    var body = { planId: chosen.id, months: 1 };
    // WhatsApp is inside every plan: the number is only so we know it
    await h.say("📱 **الواتساب جوه الباقة**، من غير أي زيادة: بيتفعّل لوحده أول ما الإدارة توافق ويتجدد معاها. تحب تكتب رقم الواتساب اللي هتربطه؟ (اختياري)");
    var wn = await h.choose([{ label: "📲 أكتب الرقم", v: "yes" }, { label: "بعدين", v: "no" }]);
    if (wn.v === "yes") { await h.say("اكتب **رقم الواتساب** اللي هتربطه بالمساعد:"); body.waPhone = await askPhone(h); }
    if (stop()) return { cancelled: true, silent: true };
    // «🎟️ كوبون الخصم» (PlanCoupons.cs): something to pay. The code the visitor wrote in the chat (the assistant passes it), or
    // asked here; the server checks it (dry) and the reason it's refused is said as it is. A fixed-price plan («الاقتصادية») takes
    // only the owner's «🎁 هدية الأبلكيشن» code (me.appGift, 2026-12-05): used by itself, nothing asked
    if (!(ch.kind === "upgrade" && !(ch.amount > 0))) {
      var cpWant = String((a && a.coupon) || "").trim();
      if (!cpWant && chosen.noDiscounts && !chosen.noAppGift) {
        var meG = await whoAmI(h), gift = meG && meG.appGift;
        if (gift && gift.code) { cpWant = gift.code; await h.say("🎁 عندك **كود هدية الأبلكيشن**، وده الخصم الوحيد اللي بيتطبق على باقة " + chosen.name + ". هنطبّقه:"); }
      }
      // «عرض الشهرين» (chosen.noAppGift): no coupon is asked, and an owner with the app code hears it waits for another plan (2026-12-28)
      if (!cpWant && chosen.noAppGift) {
        var meN = await whoAmI(h), giftN = meN && meN.appGift;
        if (giftN && giftN.code) await h.say("📲 كود هدية الأبلكيشن بتاعك مابيتطبقش على **" + chosen.name + "**، ولا أي كوبون تاني، لأنه سعر عرض ثابت. الكود هيفضل معاك تستخدمه على أي باقة تانية.");
      }
      if (!cpWant && !chosen.noDiscounts) {
        await h.say("🎟️ عندك **كوبون خصم**؟");
        var cq = await h.choose([{ label: "مفيش", v: "" }], { typed: true, placeholder: "اكتب كود الكوبون أو دوس «مفيش»" });
        cpWant = cq.typed != null ? cq.typed.trim() : "";
      }
      for (var ct = 0; cpWant && ct < 3 && !stop(); ct++) {
        h.busy(true);
        var cr = await h.api("api/plans.ashx?action=request", Object.assign({ dry: true }, body, { coupon: cpWant }));
        h.busy(false);
        if (cr.ok && cr.data && cr.data.couponCode) { body.coupon = cr.data.couponCode; await h.say("✅ الكوبون **" + cr.data.couponCode + "** اتطبق: خصم " + fmt(cr.data.couponValue) + " ج.م"); break; }
        await h.say("⚠️ " + msgOf(cr));
        if (!(cr.data && cr.data.error === "bad_coupon")) break;
        var cq2 = await h.choose([{ label: "كمّل من غير كوبون", v: "" }], { typed: true, placeholder: "اكتب الكود تاني" });
        cpWant = cq2.typed != null ? cq2.typed.trim() : "";
      }
      if (stop()) return { cancelled: true, silent: true };
    }
    var q = await quote(h, body);
    if (!q) return { done: false };
    var payInfo = { method: "—", ref: "—", refNo: "", note: "" };
    if (q.total > 0) {
      var pi = await pay(h, stop, q.total, "باقة " + chosen.name + " (الواتساب جواها)", why(q));
      if (!pi) return { done: true };
      payInfo = pi;
    }
    var ok = await sendRequest(h, stop, body, payInfo,
      "✅ **اتبعت طلبك!** " + (ch.kind === "downgrade" ? "باقة " + chosen.name + " هتبدأ بعد ما باقتك الحالية تخلص." : "هنفعّل باقة " + chosen.name + " والواتساب أول ما نتأكد من التحويل، وعادةً في نفس اليوم.") +
      " وبعدها تربط رقمك من «🔗 ربط بحساباتك» ← «💬 واتساب»." +
      "\nهتلاقي حالة الطلب ورد الإدارة في «باقتي»، وتقدر تسألني عنه هنا في أي وقت.");
    if (ok) h.note("الزائر بعت من الشات طلب اشتراك في باقة " + chosen.name + (body.coupon ? " بكوبون الخصم " + body.coupon : "") + "، والطلب مستني مراجعة الإدارة");
    return { done: ok };
  }

  // ---------------------------------------------------------------- more WhatsApp numbers on a running plan (WhatsApp itself is inside every plan)
  async function whatsapp(h, stop) {
    var me = await needAccount(h, stop, "عشان نشوف الواتساب في حسابك،");
    if (!me) return { done: true };
    if (abroad(me)) return byCard(h, me);
    var pub = (await h.api("api/plans.ashx")).data || {}, mineR = await h.api("api/plans.ashx?mine=1"), mine = mineR.data || {};
    if (!mineR.ok) { await h.say("⚠️ " + msgOf(mineR, "مقدرناش نجيب بيانات حسابك دلوقتي.")); return { done: false }; }
    if (await pendingStop(h, mine)) return { done: true };
    var wa = me.waService || {};
    if (wa.always) { await h.say("الواتساب شغال عندك على طول ✅ مش محتاج اشتراك."); return { done: true }; }
    // WhatsApp is inside every plan, with nothing to buy on its own: no plan running = the plan's form
    if (!wa.inPlan) {
      await h.say("📱 الواتساب **جوه كل الباقات**، من غير أي زيادة على سعرها. اشترك في أي باقة، والمساعد يرد على زباينك على رقم واتساب متجرك." +
        (wa.paidOn ? " وأرقامك اللي دفعتها قبل كده شغالة لحد يوم " + dateAr(wa.paidUntil || wa.until) + "." : ""));
      if (stop()) return { cancelled: true, silent: true };
      return plan(h, stop);
    }
    // the plan has its first number; each one more has a monthly price (WaLines.cs)
    var multi = wa.multi || (pub.waAddon && pub.waAddon.multi) || 80, free = Math.max(0, 10 - Math.max(wa.lines || 0, wa.allowed || 0));
    var body = { kind: "wa" };
    await h.say("📱 الواتساب **جوه باقتك «" + (wa.planName || "الحالية") + "»**" + (wa.until ? " لحد يوم " + dateAr(wa.until) : "") + "، وبيتجدد معاها ✅\nلو عندك موظفين على أرقام تانية، كل **رقم زيادة** بـ " + fmt(multi) + " ج.م في الشهر.");
    var extra = Math.max(wa.count || 1, (wa.lines || 1) - 1, 1), oA = [];   // the paid numbers on top of the plan's own
    if (wa.paidOn) oA.push({ label: "🔁 جدّد أرقامك الزيادة", sub: numbersAr(extra) + " × " + fmt(multi) + " = " + fmt(extra * multi) + " ج.م، شغالة لحد يوم " + dateAr(wa.paidUntil), v: "renew" });
    if (free > 0) oA.push({ label: "➕ ضيف رقم زيادة", sub: wa.paidOn ? "بتدفع الأيام الباقية بس لحد ميعاد تجديدها" : "", v: "add" });
    if (!oA.length) return { done: true };
    var pA = await h.choose(oA.concat([{ label: "تمام كده 👍", v: "ok" }]));
    if (pA.v === "ok") { await h.say("تمام 🙌 رقمك بتربطه من «🔗 ربط بحساباتك» ← «💬 واتساب»."); return { done: true }; }
    var mode = pA.v;
    if (stop()) return { cancelled: true, silent: true };
    var n = mode === "renew" ? extra : 1;
    if (mode !== "renew") {
      var most = Math.min(free, 10), cs = [];
      await h.say("كام رقم زيادة؟");
      for (var i = 1; i <= Math.min(3, most); i++) cs.push({ label: numbersAr(i), sub: fmt(i * multi) + " ج.م في الشهر", v: i });
      if (most > 3) cs.push({ label: "أكتر", v: 0 });
      n = (await h.choose(cs)).v;
      if (!n) {
        await h.say("اكتب **عدد الأرقام** (من 4 لـ " + fmt(most) + "):");
        n = +en(await h.ask({ type: "number", placeholder: "مثلًا 5", max: 2, check: function (v) { var x = +en(v); return x >= 1 && x <= most && x === Math.floor(x) ? null : "اكتب رقم من 1 لـ " + fmt(most) + "."; } }));
      }
    }
    body.count = n; if (mode === "add" && wa.paidOn) body.mode = "add";
    // the number to link: known already on a renewal; more numbers may be linked later
    var known = wa.number || ((mine.requests || []).filter(function (r) { return r.waPhone; })[0] || {}).waPhone || "";
    if (mode === "renew" && known) body.waPhone = known;
    else if (mode !== "renew") {
      await h.say("تحب تكتب الرقم الجديد اللي هتربطه؟ (اختياري، وتقدر تربطه بعدين من «👥 أرقام الواتساب والفريق»)");
      var pn = await h.choose([{ label: "📲 أكتب الرقم", v: "yes" }, { label: "بعدين", v: "no" }]);
      if (pn.v === "yes") { await h.say("اكتب **رقم الواتساب** الجديد:"); body.waPhone = await askPhone(h); }
    }
    if (stop()) return { cancelled: true, silent: true };
    var q = await quote(h, body);
    if (!q) return { done: false };
    var what = mode === "add" ? "أرقام واتساب زيادة" : "تجديد أرقام الواتساب الزيادة شهر", pi = await pay(h, stop, q.total, what + " (" + numbersAr(q.waCount) + ")", why(q));
    if (!pi) return { done: true };
    var ok = await sendRequest(h, stop, body, pi,
      mode === "add" ? "✅ **اتبعت طلبك!** الأرقام الزيادة بتشتغل أول ما نتأكد من التحويل، وبعدها تربطها من «💬 واتساب» ← «👥 أرقام الواتساب والفريق»."
      : "✅ **اتبعت طلب التجديد!** الشهر الجديد هيتضاف بعد آخر يوم أول ما نتأكد من التحويل.");
    if (ok) h.note("الزائر بعت من الشات طلب " + what + " (" + numbersAr(q.waCount) + ")، والطلب مستني مراجعة الإدارة");
    return { done: ok };
  }

  // ---------------------------------------------------------------- a support ticket
  async function ticket(h, stop) {
    var me = await needAccount(h, stop, "عشان نفتحلك تذكرة دعم،");
    if (!me) return { done: true };
    await h.say("تمام 🎧 المشكلة في إيه؟");
    var c = await h.choose([{ label: "🛠️ مشكلة تقنية", v: "technical" }, { label: "💳 الدفع والاشتراك", v: "billing" }, { label: "🎓 علّم مساعدك", v: "data" },
                            { label: "💡 اقتراح", v: "suggestion" }, { label: "حاجة تانية", v: "other" }]);
    await h.say("اكتب **عنوان قصير** للمشكلة:");
    var subject = (await h.ask({ placeholder: "مثلًا: المساعد مش بيرد على الواتساب", max: 150, check: function (v) { return v.trim().length < 3 ? "اكتب عنوان للمشكلة." : null; } })).trim();
    await h.say("اشرحلي **التفاصيل** (إيه اللي حصل، وامتى):");
    var body = (await h.ask({ placeholder: "التفاصيل", max: 4000, check: function (v) { return v.trim().length < 5 ? "اكتب تفاصيل أكتر شوية 🙏" : null; } })).trim();
    if (stop()) return { cancelled: true, silent: true };
    h.busy(true);
    var r = await h.api("api/support.ashx?action=create", { subject: subject, body: body, category: c.v });
    h.busy(false);
    if (r.ok && r.data && r.data.ok) {
      await h.say("✅ **اتفتحت تذكرة رقم #" + r.data.id + "**. هنرد عليك في «الدعم الفني» في لوحة التحكم، وهيظهرلك تنبيه أول ما نرد.\nولو مستعجل، كلّمنا على واتساب: " + SUPPORT);
      h.note("الزائر فتح من الشات تذكرة دعم رقم " + r.data.id + " بعنوان «" + subject + "»");
      return { done: true };
    }
    await h.say("⚠️ " + msgOf(r));
    return { done: false };
  }

  var FLOWS = { signup: signup, login: login, plan: plan, whatsapp: whatsapp, ticket: ticket };
  window.SellybotFlows = {
    title: function (form) { return TITLES[form] || ""; },
    run: function (act, h, stop) { var f = FLOWS[act && act.form]; return f ? f(h, stop, act) : Promise.resolve({ done: false }); }
  };
})();
