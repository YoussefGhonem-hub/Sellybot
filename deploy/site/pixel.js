// Meta Pixel (Facebook / Instagram ads) for Sellybot's OWN public pages: start, pricing, about, download.
// Never in widget.js (it runs on store owners' websites) or index.html with ?store= (their customers' chat page),
// and the dashboard only loads it to report a new account (data-quiet: no PageView). The privacy page says the same.
//   <script src="pixel.js"></script>              -> PageView now
//   <script src="pixel.js" data-quiet></script>   -> nothing until sbTrack(...) is called
//   window.sbTrack("CompleteRegistration")         -> a conversion (e.g. a new account, from the form or from the chat)
//   window.sbTrack("CompleteRegistration", {}, {eid, em, xid})
//        -> with the event id the server sent the same event with (SellyAds.cs, so Meta counts it once), and the owner's email
//           and account id for matching (the pixel hashes them itself; xid is the same external_id the server sends)
(function () {
  var ID = "2169409460277527";
  // only on the real site: a copy on this computer or a test site must not add visits and sign-ups to the real pixel
  if (!/^(www\.)?sellybot\.online$/.test(location.hostname)) { window.sbTrack = function () { }; return; }
  // the ad's click kept as Meta's own cookie (_fbc = fb.1.<ms>.<fbclid>, 90 days) when Meta's script hasn't written it: a blocked or late script
  // must not lose which ad brought the account (the sign-up keeps it, SellyAds.cs)
  try {
    var clk = /[?&]fbclid=([A-Za-z0-9_\-]{8,500})(?=&|#|$)/.exec(location.search);
    if (clk && !/(^|; )_fbc=/.test(document.cookie)) document.cookie = "_fbc=fb.1." + Date.now() + "." + clk[1] + "; domain=.sellybot.online; path=/; max-age=7776000; samesite=lax; secure";
  } catch (e) { }
  var me = document.currentScript;
  var quiet = !!(me && me.hasAttribute("data-quiet"));
  // start.html starts the pixel itself in the first bytes of the page (the same loader, init and PageView, inline, window.__sbPV): this file
  // then only gives it sbTrack, and does not count the visit again. Keep the ID and the host check above in step with that copy.
  var started = !!window.__sbPV;

  function start(who) {
    if (started) return;
    started = true;
    // Meta's standard loader (unchanged)
    !function (f, b, e, v, n, t, s) {
      if (f.fbq) return; n = f.fbq = function () { n.callMethod ? n.callMethod.apply(n, arguments) : n.queue.push(arguments); };
      if (!f._fbq) f._fbq = n; n.push = n; n.loaded = !0; n.version = '2.0';
      n.queue = []; t = b.createElement(e); t.async = !0;
      t.src = v; s = b.getElementsByTagName(e)[0];
      s.parentNode.insertBefore(t, s);
    }(window, document, 'script', 'https://connect.facebook.net/en_US/fbevents.js');
    if (who) window.fbq('init', ID, who); else window.fbq('init', ID);
  }

  window.sbTrack = function (event, data, opt) {
    try {
      opt = opt || {};
      var who = null;
      if (opt.em || opt.xid) { who = {}; if (opt.em) who.em = String(opt.em).trim().toLowerCase(); if (opt.xid) who.external_id = String(opt.xid); }
      if (!started) start(who); else if (who) window.fbq('init', ID, who);   // the page already counted a visit: init again with who it is
      var how = opt.custom ? 'trackCustom' : 'track';   // our own events (LinkChannel, FirstBotReply) aren't Meta's standard ones
      if (opt.eid) window.fbq(how, event, data || {}, { eventID: String(opt.eid) }); else window.fbq(how, event, data || {});
    } catch (e) { }
  };

  if (!quiet && !window.__sbPV) window.sbTrack("PageView", window.__sbData);   // __sbData: services.html says which kind of business (content_category)
})();
