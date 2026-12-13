// admin.html «📣 النشر» (MetaPosts.cs, the user 2026-11-30): a post to Sellybot's own Facebook Page and / or Instagram account,
// now or at a time: text, a picture or a video from this device (sent in 4 MB pieces), or one of the site's how-to reels.
// Below: every post with its state on each (waiting for its time, Meta working on it, out with its link, or why not + «جرّب تاني»),
// and «🔎 اكشف الصلاحيات» (what Meta must give for posting).
// (2026-12-13, the user: every list 10 a page) the posts (Sellybot's own, the last 60) are paged here, 10 a page; a new post → page 1.
//   SbPosts.open(root, H)   H = admin.html's helpers: toast, esc, fmt, pgHtml
(function () {
  "use strict";
  var API = "api/posts.ashx", H, root, st = null, timer = null, lp = 1;
  var f = { fb: true, ig: true, media: "", file: null, jpeg: null, reel: "", when: "now" };   // the form

  var CSS = '' +
    '.ps-top{display:grid;grid-template-columns:1.35fr 1fr;gap:16px;align-items:start}@media (max-width:1000px){.ps-top{grid-template-columns:1fr}}' +
    '.ps-to{display:flex;flex-wrap:wrap;gap:8px;margin:4px 0 2px}' +
    '.ps-to button{display:flex;align-items:center;gap:8px;border:1px solid var(--line);background:var(--card);color:var(--ink);border-radius:14px;padding:9px 13px;font:inherit;font-size:14px;cursor:pointer;text-align:start;max-width:100%}' +
    '.ps-to button small{display:block;color:var(--muted);font-size:12px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;max-width:200px}' +
    '.ps-to button.on{border-color:var(--brand);box-shadow:0 0 0 2px color-mix(in srgb,var(--brand) 25%,transparent)}' +
    '.ps-to button[disabled]{opacity:.5;cursor:not-allowed}' +
    '.ps-to .ck{width:20px;height:20px;border-radius:6px;border:2px solid var(--line);display:grid;place-items:center;font-size:13px;color:#fff;flex:none}' +
    '.ps-to button.on .ck{background:var(--brand);border-color:var(--brand)}' +
    '.ps-cnt{font-size:12px;color:var(--muted);text-align:end;margin-top:3px}.ps-cnt.over{color:var(--err);font-weight:600}' +
    '.ps-drop{border:2px dashed var(--line);border-radius:14px;padding:18px;text-align:center;color:var(--muted);cursor:pointer;margin-top:10px;font-size:14px}' +
    '.ps-drop:hover,.ps-drop.over{border-color:var(--brand);color:var(--ink)}' +
    '.ps-prev{margin-top:10px;position:relative;border-radius:14px;overflow:hidden;border:1px solid var(--line);background:#000;max-width:360px}' +
    '.ps-prev img,.ps-prev video{display:block;width:100%;max-height:340px;object-fit:contain}' +
    '.ps-prev .x{position:absolute;top:8px;inset-inline-end:8px;border:0;border-radius:999px;background:rgba(0,0,0,.65);color:#fff;width:30px;height:30px;cursor:pointer;font-size:15px}' +
    '.ps-prev .cap{position:absolute;bottom:0;inset-inline:0;background:linear-gradient(transparent,rgba(0,0,0,.75));color:#fff;font-size:12.5px;padding:18px 10px 8px}' +
    '.ps-reels{display:grid;grid-template-columns:repeat(auto-fill,minmax(112px,1fr));gap:10px;margin-top:10px;max-height:360px;overflow:auto;padding:2px}' +
    '.ps-reel{border:1px solid var(--line);background:var(--card);border-radius:12px;overflow:hidden;cursor:pointer;padding:0;text-align:start;font:inherit;color:var(--ink)}' +
    '.ps-reel img{display:block;width:100%;aspect-ratio:9/16;object-fit:cover;background:var(--soft)}' +
    '.ps-reel span{display:block;font-size:12px;padding:6px 8px;line-height:1.4;max-height:3.6em;overflow:hidden}' +
    '.ps-reel.on{border-color:var(--brand);box-shadow:0 0 0 2px color-mix(in srgb,var(--brand) 30%,transparent)}' +
    '.ps-when{display:flex;flex-wrap:wrap;gap:10px;align-items:center;margin-top:6px}.ps-when input{width:auto;flex:0 1 240px}' +
    '.ps-bar{height:8px;border-radius:999px;background:var(--soft);border:1px solid var(--line);overflow:hidden;margin-top:10px}.ps-bar i{display:block;height:100%;width:0;background:var(--brand);transition:width .2s}' +
    '.ps-go{display:flex;gap:10px;align-items:center;flex-wrap:wrap;margin-top:16px}' +
    '.ps-ck{display:flex;flex-direction:column;gap:8px;margin-top:12px}.ps-ck div{display:flex;gap:8px;font-size:13.5px;line-height:1.6}.ps-ck div b{flex:none}' +
    '.ps-list{display:flex;flex-direction:column;gap:12px;margin-top:10px}' +
    '.ps-it{display:grid;grid-template-columns:88px 1fr;gap:12px;border:1px solid var(--line);border-radius:16px;padding:12px;background:var(--card)}@media (max-width:520px){.ps-it{grid-template-columns:64px 1fr}}' +
    '.ps-th{width:100%;aspect-ratio:1;border-radius:12px;background:var(--soft);display:grid;place-items:center;font-size:28px;overflow:hidden;position:relative}' +
    '.ps-th img,.ps-th video{width:100%;height:100%;object-fit:cover}.ps-th .pl{position:absolute;font-size:22px;color:#fff;text-shadow:0 1px 6px rgba(0,0,0,.6)}' +
    '.ps-tx{white-space:pre-wrap;overflow-wrap:anywhere;font-size:14px;line-height:1.65;max-height:6.6em;overflow:hidden}' +
    '.ps-when2{font-size:12.5px;color:var(--muted);margin-top:4px}' +
    '.ps-st{display:flex;flex-direction:column;gap:6px;margin-top:8px}.ps-st>div{display:flex;flex-wrap:wrap;gap:6px;align-items:center;font-size:13px}' +
    '.ps-st .why{color:var(--err);font-size:12.5px;line-height:1.6;flex-basis:100%}' +
    '.ps-st a{color:var(--brand);font-weight:600;text-decoration:none}' +
    '.ps-acts{display:flex;gap:8px;flex-wrap:wrap;margin-top:10px}';
  function css() { if (document.getElementById("psCss")) return; var s = document.createElement("style"); s.id = "psCss"; s.textContent = CSS; document.head.appendChild(s); }
  function e(s) { return H.esc(s == null ? "" : String(s)); }
  function $(id) { return document.getElementById(id); }

  async function call(action, body) {
    var init = { method: body ? "POST" : "GET", credentials: "same-origin", headers: { "X-Requested-With": "fetch" } };
    if (body) { init.headers["Content-Type"] = "application/json"; init.body = JSON.stringify(body); }
    var r = await fetch(API + (action ? "?action=" + action : ""), init), d = null;
    try { d = await r.json(); } catch (x) {}
    if (!r.ok) throw new Error((d && d.message) || "حصلت مشكلة، جرّب تاني.");
    return d;
  }

  function mb(b) { return H.fmt(Math.round((b || 0) / 1048576 * 10) / 10) + " ميجا"; }
  function when(iso) {
    try { return new Date(iso).toLocaleString("ar-EG", { weekday: "long", day: "numeric", month: "long", hour: "numeric", minute: "2-digit" }); } catch (x) { return ""; }
  }
  function localInput(d) { var z = new Date(d.getTime() - d.getTimezoneOffset() * 60000); return z.toISOString().slice(0, 16); }

  // ---------- the page ----------
  function open(r, helpers) {
    H = helpers; root = r; css();
    root.innerHTML =
      '<div class="ps-top">' +
      '<div class="card"><h3 style="margin:0 0 4px">✍️ بوست جديد</h3><div class="hint" style="margin:0 0 10px">بينزل على صفحة Sellybot وحساب الإنستجرام بتاعه، دلوقتي أو في ميعاد تختاره.</div>' +
      '<label>هينزل فين؟</label><div class="ps-to" id="psTo"></div>' +
      '<label for="psText">كلام البوست</label><textarea id="psText" maxlength="5000" placeholder="اكتب البوست هنا… الهاشتاجات والإيموجي تمام."></textarea><div class="ps-cnt" id="psCnt"></div>' +
      '<label>صورة أو فيديو</label><div class="seg" role="group" aria-label="صورة أو فيديو" id="psMedia">' +
      '<button type="button" data-m="">من غير</button><button type="button" data-m="upload">📎 من جهازك</button><button type="button" data-m="reel">🎬 من فيديوهات الشرح</button></div>' +
      '<div id="psMediaBox"></div>' +
      '<label>إمتى؟</label><div class="seg" role="group" aria-label="إمتى" id="psWhen"><button type="button" data-w="now">انشر دلوقتي</button><button type="button" data-w="at">⏰ في ميعاد</button></div>' +
      '<div class="ps-when" id="psAtBox" hidden><input type="datetime-local" id="psAt"><span class="hint" style="margin:0">بتوقيت جهازك. بينزل في خلال كام دقيقة من الميعاد.</span></div>' +
      '<div class="ps-bar" id="psBar" hidden><i></i></div>' +
      '<div class="ps-go"><button class="btn" type="button" id="psSend">📣 انشر</button><span class="msg" id="psMsg" style="margin:0"></span></div>' +
      '</div>' +
      '<div class="card"><h3 style="margin:0 0 4px">🔎 الصلاحيات</h3><div class="hint" style="margin:0">فيسبوك لازم يدّي تطبيق Sellybot صلاحية النشر على الصفحة (pages_manage_posts)، وإنستجرام صلاحية النشر (instagram_content_publish). اكشف هنا قبل أول بوست.</div>' +
      '<div class="row" style="margin-top:12px"><button class="btn ghost sm" type="button" id="psCheck">🔎 اكشف الصلاحيات</button></div><div class="ps-ck" id="psCk"></div>' +
      '<div class="hint" style="margin-top:14px;line-height:1.7">📏 <b>إنستجرام:</b> صورة أو فيديو بس (مش كلام لوحده)، والفيديو بينزل Reel: MP4 أو MOV، من 3 ثواني لـ 15 دقيقة، والأحسن طولي 9:16. لحد 2,200 حرف و30 هاشتاج.<br>📏 <b>الملفات:</b> الصورة لحد 8 ميجا، والفيديو لحد 250 ميجا. الملف بيتمسح من السيرفر عندنا أول ما فيسبوك وإنستجرام ياخدوه (ولو النشر فشل بيفضل 3 أيام عشان «جرّب تاني»).</div></div>' +
      '</div>' +
      '<div class="card" style="margin-top:16px"><div class="row"><h3 style="margin:0">🗂️ البوستات</h3><span class="space" style="flex:1"></span><button class="btn ghost sm" type="button" id="psReload">↻ حدّث</button></div><div class="ps-list" id="psList"><div class="skel"></div></div><div class="st-pg" id="psPg"></div></div>';

    $("psText").oninput = count;
    $("psMedia").onclick = function (ev) { var b = ev.target.closest("[data-m]"); if (b) { f.media = b.getAttribute("data-m"); paintMedia(); count(); } };
    $("psWhen").onclick = function (ev) { var b = ev.target.closest("[data-w]"); if (b) { f.when = b.getAttribute("data-w"); paintWhen(); } };
    $("psSend").onclick = send;
    $("psCheck").onclick = check;
    $("psReload").onclick = function () { load(); };
    $("psPg").onclick = function (ev) {
      var b = ev.target.closest("[data-pg]"); if (!b || b.disabled) return;
      lp = +b.dataset.pg; paintList();
      var top = $("psList").closest(".card"); if (top.getBoundingClientRect().top < 0) top.scrollIntoView({ behavior: "smooth", block: "start" });
    };
    lp = 1; paintWhen(); paintMedia();
    load();
  }

  async function load(quiet) {
    try { st = await call(""); paint(); }
    catch (x) { if (!quiet) H.toast(x.message, true); }
  }

  function paint() {
    if (!st) return;
    var fb = st.fb, ig = st.ig;
    if (!fb) f.fb = false; if (!ig) f.ig = false;
    $("psTo").innerHTML =
      '<button type="button" data-t="fb"' + (fb ? "" : " disabled") + (f.fb ? ' class="on" aria-pressed="true"' : ' aria-pressed="false"') + '><span class="ck">' + (f.fb ? "✓" : "") + '</span><span>📘 فيسبوك<small dir="auto">' + (fb ? e(fb.name) : "مش مربوطة") + "</small></span></button>" +
      '<button type="button" data-t="ig"' + (ig ? "" : " disabled") + (f.ig ? ' class="on" aria-pressed="true"' : ' aria-pressed="false"') + '><span class="ck">' + (f.ig ? "✓" : "") + '</span><span>📸 إنستجرام<small dir="auto">' + (ig ? e(ig.name) : "مش مربوط") + "</small></span></button>";
    $("psTo").onclick = function (ev) { var b = ev.target.closest("[data-t]"); if (!b || b.disabled) return; var t = b.getAttribute("data-t"); f[t] = !f[t]; paint(); count(); };
    if (!fb && !ig) $("psTo").insertAdjacentHTML("beforeend", '<div class="hint" style="flex-basis:100%">اربط صفحة Sellybot وحسابه من «📨 مسنجر وإنستجرام» ← «صفحة Sellybot نفسها» الأول.</div>');
    if (f.media === "reel") paintMedia();
    paintList(); count();
    clearTimeout(timer);
    // while something is on its way, look again every few seconds (only while this page shows)
    if ((st.posts || []).some(function (p) { return busy(p) || releasing(p); })) timer = setTimeout(function () { if (root && root.offsetParent) load(true); }, 8000);
  }
  // out everywhere, and its uploaded file about to go from our server (a Facebook video once Facebook has it): look again for a while
  function releasing(p) {
    var failed = (p.fb && p.fb.state === "fail") || (p.ig && p.ig.state === "fail");
    return !failed && !p.fileGone && /posts\.ashx\?f=/.test(p.mediaUrl || "") && Date.now() - new Date(p.at).getTime() < 20 * 60000;
  }
  function busy(p) { return (p.fb && (p.fb.state === "wait" || p.fb.state === "proc")) || (p.ig && (p.ig.state === "wait" || p.ig.state === "proc")); }

  function count() {
    var n = $("psText").value.length, max = f.ig ? 2200 : 5000, tags = ($("psText").value.match(/#[\p{L}\p{N}_]+/gu) || []).length;
    var el = $("psCnt");
    el.textContent = H.fmt(n) + " / " + H.fmt(max) + " حرف" + (f.ig && tags ? " · " + H.fmt(tags) + " / ٣٠ هاشتاج" : "");
    el.className = "ps-cnt" + (n > max || (f.ig && tags > 30) ? " over" : "");
  }

  function paintWhen() {
    [].forEach.call($("psWhen").children, function (b) { var on = b.getAttribute("data-w") === f.when; b.classList.toggle("on", on); b.setAttribute("aria-pressed", on); });
    $("psAtBox").hidden = f.when !== "at";
    if (f.when === "at" && !$("psAt").value) { var d = new Date(Date.now() + 3600000); d.setMinutes(0, 0, 0); $("psAt").value = localInput(d); }
    $("psAt").min = localInput(new Date());
    $("psSend").textContent = f.when === "at" ? "⏰ جدوله" : "📣 انشر";
  }

  // ---------- the picture / video ----------
  function paintMedia() {
    [].forEach.call($("psMedia").children, function (b) { var on = b.getAttribute("data-m") === f.media; b.classList.toggle("on", on); b.setAttribute("aria-pressed", on); });
    var box = $("psMediaBox");
    if (f.media === "upload") {
      if (f.file) {
        var url = URL.createObjectURL(f.jpeg || f.file), vid = !f.jpeg;
        box.innerHTML = '<div class="ps-prev">' + (vid ? '<video src="' + url + '" controls muted playsinline></video>' : '<img src="' + url + '" alt="">') +
          '<button class="x" type="button" id="psClear" aria-label="شيل الملف">✕</button><div class="cap">' + e(f.file.name) + " · " + mb((f.jpeg || f.file).size) + "</div></div>";
        $("psClear").onclick = function () { f.file = null; f.jpeg = null; paintMedia(); };
      } else {
        box.innerHTML = '<label class="ps-drop" id="psDrop">📎 دوس هنا واختار صورة أو فيديو، أو اسحبه وحطه هنا<br><small>صورة (JPG / PNG / WebP) لحد 8 ميجا، أو فيديو MP4 / MOV لحد 250 ميجا</small>' +
          '<input type="file" id="psFile" accept="image/jpeg,image/png,image/webp,video/mp4,video/quicktime" hidden></label>';
        $("psFile").onchange = function () { if (this.files[0]) take(this.files[0]); };
        var d = $("psDrop");
        d.ondragover = function (ev) { ev.preventDefault(); d.classList.add("over"); };
        d.ondragleave = function () { d.classList.remove("over"); };
        d.ondrop = function (ev) { ev.preventDefault(); d.classList.remove("over"); if (ev.dataTransfer.files[0]) take(ev.dataTransfer.files[0]); };
      }
    } else if (f.media === "reel") {
      var reels = (st && st.reels) || [];
      box.innerHTML = reels.length ? '<div class="ps-reels" id="psReels">' + reels.map(function (r) {
        return '<button type="button" class="ps-reel' + (r.file === f.reel ? " on" : "") + '" data-r="' + e(r.file) + '">' + (r.poster ? '<img loading="lazy" src="' + e(r.poster) + '" alt="">' : "") +
          "<span>" + e(r.title || r.file) + "</span></button>";
      }).join("") + "</div>" : '<div class="hint">مفيش فيديوهات شرح على الموقع.</div>';
      if (reels.length) $("psReels").onclick = function (ev) {
        var b = ev.target.closest("[data-r]"); if (!b) return;
        f.reel = b.getAttribute("data-r");
        var r = reels.filter(function (x) { return x.file === f.reel; })[0], t = $("psText");
        // an empty post takes the reel's own words and the reels page
        if (r && !t.value.trim() && (r.title || r.text)) { t.value = (r.title ? r.title + "\n\n" : "") + (r.text ? r.text + "\n\n" : "") + "شوف كل الشروحات: https://sellybot.online/reels.html"; count(); }
        paintMedia();
      };
    } else box.innerHTML = "";
  }

  // a picture becomes a JPEG (Instagram takes JPEG only), at most 2048 px on its long side; a video goes as it is
  async function take(file) {
    $("psMsg").textContent = ""; $("psMsg").className = "msg";
    var isVid = /^video\//.test(file.type) || /\.(mp4|mov)$/i.test(file.name), isImg = /^image\/(jpeg|png|webp)$/.test(file.type);
    if (!isVid && !isImg) { say("الملف ده مش صورة ولا فيديو MP4 / MOV.", true); return; }
    if (isVid && file.size > ((st && st.maxVideo) || 262144000)) { say("الفيديو أكبر من 250 ميجا. صغّره الأول.", true); return; }
    f.file = file; f.jpeg = null;
    if (isImg) {
      try { f.jpeg = await toJpeg(file); } catch (x) { f.file = null; say("مقدرناش نفتح الصورة دي. جرّب صورة تانية.", true); return; }
      if (f.jpeg.size > ((st && st.maxImage) || 8388608)) { f.file = null; f.jpeg = null; say("الصورة أكبر من 8 ميجا حتى بعد التصغير.", true); return; }
    }
    paintMedia();
  }
  function toJpeg(file) {
    return new Promise(function (ok, no) {
      var img = new Image(), url = URL.createObjectURL(file);
      img.onload = function () {
        var k = Math.min(1, 2048 / Math.max(img.naturalWidth, img.naturalHeight)), w = Math.round(img.naturalWidth * k), h = Math.round(img.naturalHeight * k);
        var cv = document.createElement("canvas"); cv.width = w; cv.height = h;
        var g = cv.getContext("2d"); g.fillStyle = "#fff"; g.fillRect(0, 0, w, h); g.drawImage(img, 0, 0, w, h);
        URL.revokeObjectURL(url);
        cv.toBlob(function (b) { b ? ok(b) : no(new Error("jpeg")); }, "image/jpeg", 0.9);
      };
      img.onerror = function () { URL.revokeObjectURL(url); no(new Error("img")); };
      img.src = url;
    });
  }

  // the file in pieces, one after the other
  async function upload(blob, key) {
    var size = (st && st.chunk) || 4194304, n = Math.max(1, Math.ceil(blob.size / size)), bar = $("psBar"), fill = bar.firstChild;
    bar.hidden = false; fill.style.width = "0";
    for (var i = 0; i < n; i++) {
      var r, d = null, tries = 0;
      for (;;) {
        try { r = await fetch(API + "?action=piece&key=" + key + "&i=" + i, { method: "POST", credentials: "same-origin", headers: { "X-Requested-With": "fetch", "Content-Type": "application/octet-stream" }, body: blob.slice(i * size, (i + 1) * size) }); }
        catch (x) { r = null; }
        if (r && r.ok) break;
        try { d = r && await r.json(); } catch (x) {}
        if (r && r.status === 400) throw new Error((d && d.message) || "الرفع وقف. جرّب تاني.");
        if (++tries >= 3) throw new Error("النت قطع والملف مارفعش. جرّب تاني.");
        await new Promise(function (ok) { setTimeout(ok, 1500 * tries); });
      }
      fill.style.width = Math.round((i + 1) / n * 100) + "%";
      say("بنرفع الملف… " + H.fmt(Math.round((i + 1) / n * 100)) + "%");
    }
  }

  function say(t, bad) { var m = $("psMsg"); m.textContent = t; m.className = "msg" + (bad ? " err" : ""); }

  async function send() {
    var btn = $("psSend"), text = $("psText").value.trim(), body = { text: text, fb: f.fb, ig: f.ig, media: "" };
    if (!f.fb && !f.ig) return say("اختار هتنشر فين: فيسبوك أو إنستجرام أو الاتنين.", true);
    if (f.media === "upload") { if (!f.file) return say("اختار الصورة أو الفيديو الأول.", true); body.media = "upload"; body.name = f.file.name; }
    else if (f.media === "reel") { if (!f.reel) return say("اختار فيديو من فيديوهات الشرح.", true); body.media = "reel"; body.reel = f.reel; }
    if (!body.media && !text) return say("اكتب كلام البوست أو حط صورة أو فيديو.", true);
    if (f.ig && !body.media) return say("إنستجرام مش بيقبل بوست كلام بس. حط صورة أو فيديو، أو شيل علامة إنستجرام.", true);
    if (f.when === "at") {
      var v = $("psAt").value; if (!v) return say("اختار الميعاد.", true);
      var at = new Date(v); if (isNaN(at)) return say("الميعاد مش مفهوم.", true);
      if (at.getTime() < Date.now() - 60000) return say("الميعاد ده فات. اختار ميعاد جاي.", true);
      body.at = at.toISOString();
    }
    btn.disabled = true; btn.classList.add("loading");
    try {
      if (body.media === "upload") { body.key = st.newKey; await upload(f.jpeg || f.file, body.key); say("بنجهّز البوست…"); }
      st = await call("create", body); lp = 1;
      var where = [f.fb ? "فيسبوك" : "", f.ig ? "إنستجرام" : ""].filter(Boolean).join(" و");
      say(body.at ? "✓ اتجدول: هينزل على " + where + " " + when(body.at) + "." : "✓ بينزل دلوقتي على " + where + ". تابع حالته تحت.");
      H.toast(body.at ? "اتجدول البوست ✓" : "البوست بينزل ✓");
      $("psText").value = ""; f.file = null; f.jpeg = null; f.reel = ""; f.media = ""; f.when = "now";
      paintMedia(); paintWhen(); paint();
    } catch (x) { say(x.message, true); }
    finally { btn.disabled = false; btn.classList.remove("loading"); $("psBar").hidden = true; }
  }

  async function check() {
    var b = $("psCheck"); b.disabled = true; b.classList.add("loading");
    try {
      var d = await call("check", {}); st = d; paint();
      $("psCk").innerHTML = (d.check || []).map(function (x) { return "<div><b>" + (x.ok ? "✅" : "❌") + "</b><span>" + e(x.text) + "</span></div>"; }).join("");
    } catch (x) { H.toast(x.message, true); }
    finally { b.disabled = false; b.classList.remove("loading"); }
  }

  // ---------- the posts ----------
  var STATE = { wait: ["warn", "⏳ مستني ميعاده"], proc: ["info", "🔄 إنستجرام بيجهّز الفيديو"], done: ["ok", "✅ اتنشر"], fail: ["err", "❌ مانزلش"] };
  function target(name, t, p) {
    if (!t) return "";
    var s = STATE[t.state] || ["", t.state];
    var label = t.state === "wait" && new Date(p.at).getTime() <= Date.now() + 30000 ? "🔄 بينزل دلوقتي" : s[1];
    return "<div><b>" + name + "</b><span class=\"pill " + s[0] + "\">" + label + "</span>" +
      (t.url ? '<a href="' + e(t.url) + '" target="_blank" rel="noopener">افتحه ←</a>' : "") +
      (t.error ? '<span class="why">' + e(t.error) + "</span>" : "") + "</div>";
  }
  function paintList() {
    var all = (st && st.posts) || [], box = $("psList"), pages = Math.max(1, Math.ceil(all.length / 10));
    lp = Math.max(1, Math.min(lp, pages));
    var l = all.slice((lp - 1) * 10, lp * 10);
    $("psPg").innerHTML = H.pgHtml ? H.pgHtml(lp, pages, all.length, function (k) { return H.fmt(k) + " بوست"; }) : "";
    if (!l.length) { box.innerHTML = '<div class="empty">لسه مفيش بوستات. اكتب أول بوست فوق 👆</div>'; return; }
    box.innerHTML = l.map(function (p) {
      var th = p.media === "image" && p.mediaUrl ? '<img loading="lazy" src="' + e(p.mediaUrl) + '" alt="">'
        : p.media === "video" && p.mediaUrl ? '<video src="' + e(p.mediaUrl) + '#t=1" preload="metadata" muted playsinline></video><span class="pl">▶</span>'
        : p.media === "video" ? "🎬" : p.media === "image" ? "🖼️" : "📝";
      var failed = (p.fb && p.fb.state === "fail") || (p.ig && p.ig.state === "fail"), waiting = busy(p);
      var future = new Date(p.at).getTime() > Date.now() + 30000;
      return '<div class="ps-it"><div class="ps-th">' + th + "</div><div style=\"min-width:0\">" +
        '<div class="ps-tx">' + (p.text ? e(p.text) : '<span class="hint">من غير كلام</span>') + "</div>" +
        '<div class="ps-when2">' + (future ? "⏰ هينزل " : "🗓️ ") + e(when(p.at)) + (p.mediaName ? ' · <bdi dir="ltr">' + e(p.mediaName) + "</bdi>" : "") + (p.fileGone ? " · الملف اتمسح من عندنا" : "") + "</div>" +
        '<div class="ps-st">' + target("📘 فيسبوك", p.fb, p) + target("📸 إنستجرام", p.ig, p) + "</div>" +
        '<div class="ps-acts">' + (failed ? '<button class="btn sm" type="button" data-retry="' + p.id + '">↻ جرّب تاني</button>' : "") +
        '<button class="btn ghost sm" type="button" data-del="' + p.id + '" data-wait="' + (waiting ? 1 : 0) + '">' + (waiting && future ? "🗑️ الغي الجدولة" : "🗑️ امسحه من هنا") + "</button></div>" +
        "</div></div>";
    }).join("");
    box.onclick = async function (ev) {
      var r = ev.target.closest("[data-retry]"), d = ev.target.closest("[data-del]");
      if (r) {
        r.disabled = true;
        try { st = await call("retry", { id: +r.getAttribute("data-retry") }); paint(); H.toast("بنجرّب تاني ✓"); } catch (x) { H.toast(x.message, true); r.disabled = false; }
      } else if (d) {
        var wait = d.getAttribute("data-wait") === "1";
        var ok = await window.sbConfirm(wait ? "مش هينزل على فيسبوك ولا إنستجرام." : "هيتمسح من هنا بس. اللي نزل على فيسبوك أو إنستجرام بيفضل زي ما هو، ولو عايز تشيله امسحه من هناك.",
          { title: wait ? "تلغي البوست ده؟" : "تمسحه من القايمة؟", ok: wait ? "الغيه" : "امسحه", no: "سيبه", danger: true });
        if (!ok) return;
        try { st = await call("delete", { id: +d.getAttribute("data-del") }); paint(); } catch (x) { H.toast(x.message, true); }
      }
    };
  }

  window.SbPosts = { open: open };
})();
