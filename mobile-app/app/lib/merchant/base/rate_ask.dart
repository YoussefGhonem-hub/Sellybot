// «⭐ قيّم Sellybot» as a window (the user, 2026-12-05: «يظهر زي بوب اب بعد تسجيل الدخول لاي تاجر يبقى فيه التقييم ورايه بس البوب اب دي
// تظهر فقط للي معملش تقييم والبوب اب دي تبقى للموبيل ابكيشن»): a store owner whose account has no review yet gets a window with the
// stars and a few words when the app opens, and right after signing in. «No review» is the server's (rate.ashx?action=mine → review
// null), so a review sent from the app, the website, the personal link or Sellybot's WhatsApp (WaRate.cs) all count.
//   - «بعدين» (or a tap outside) leaves them alone on this phone for 3 days; signing in again asks at once
//   - not the employees, not the admin, and not an account in its first 3 days (nothing to say yet)
//   - one window at a time: it waits for «فيه نسخة جديدة» (ui/update.dart), the app's own lock and the forced update screen, and
//     «الرئيسية»'s Messenger nudge (ui/guide.dart metaNudge) waits for it
//   - saved like «المزيد» → «⭐ قيّم Sellybot» (rate_screen.dart, the same rate.ashx save, via "app"): it waits for the admin's approval
// The website's dashboard has the same window with the same rules since 2026-12-17 (dashboard.html ratePop): keep both in step.
import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/lock.dart';
import '../../core/me.dart';
import '../../core/session.dart';
import '../../ui/kit.dart';
import '../../ui/nav.dart' show rootKey;
import '../../ui/update.dart';
import 'rate_screen.dart' show RateStars;

class RateAsk {
  RateAsk._();
  static final I = RateAsk._();

  static const later = Duration(days: 3), young = Duration(days: 3);

  /// checking or showing now (metaNudge stays away meanwhile)
  bool busy = false;
  bool _started = false, _asked = false;
  SessionState _was = SessionState.starting;
  /// how many times the window came up (the tests read it)
  int shown = 0;

  static String laterKey(int id) => 'sb.rate.later.$id';

  void start() {
    if (_started) return;
    _started = true;
    Session.I.addListener(_onSession);
    _onSession();
  }

  // once per opening of the app, and again after signing out and in
  void _onSession() {
    final was = _was;
    _was = Session.I.state;
    if (!Session.I.signedIn) {
      if (Session.I.state == SessionState.signedOut) _asked = false;
      return;
    }
    if (!Session.I.isMerchant || Session.I.isStaff || _asked) return;
    _asked = true;
    unawaited(check(fresh: was == SessionState.signedOut));
  }

  bool get _ready => AppUpdate.I.settled && !AppUpdate.I.open && rootKey.currentContext != null && !AppLock.I.locked && !Session.I.needsUpdate;

  /// [fresh] = they just signed in: «بعدين» doesn't hold it back
  Future<void> check({bool fresh = false}) async {
    if (busy) return;
    busy = true;
    try {
      final id = Me.I.id;
      if (id == 0) return;
      final created = DateTime.tryParse(Me.I.value.s('created'));
      if (created != null && DateTime.now().difference(created) < young) return;
      final p = await SharedPreferences.getInstance();
      final last = DateTime.tryParse(p.getString(laterKey(id)) ?? '');
      if (!fresh && last != null && DateTime.now().difference(last) < later) return;
      Json d;
      try {
        d = asJson(await Api.I.get('rate.ashx', q: {'action': 'mine'}));
      } catch (_) {
        return;   // no network, or not a merchant's account: next time
      }
      if (d['review'] != null) return;
      // the update window first, the app's own lock, the forced update screen; then a moment on the screen under it
      for (var i = 0; !_ready; i++) {
        if (i >= 120) return;
        await Future.delayed(const Duration(milliseconds: 500));
      }
      await Future.delayed(const Duration(milliseconds: 1200));
      if (!_ready || !Session.I.isMerchant || Session.I.isStaff || Me.I.id != id) return;
      final ctx = rootKey.currentContext;
      if (ctx == null || !ctx.mounted) return;
      shown++;
      final sent = await showDialog<bool>(context: ctx, builder: (_) => RateWindow(d));
      if (sent != true) await p.setString(laterKey(id), DateTime.now().toIso8601String());
    } finally {
      busy = false;
    }
  }
}

class RateWindow extends StatefulWidget {
  /// rate.ashx?action=mine (the store's name, the anonymous name)
  final Json d;
  const RateWindow(this.d, {super.key});
  @override
  State<RateWindow> createState() => _RateWindowState();
}

class _RateWindowState extends State<RateWindow> {
  final text = TextEditingController();
  int stars = 0;
  late final String name;
  late bool anon;

  @override
  void initState() {
    super.initState();
    final n = widget.d.m('store').s('name').trim();
    name = n.length > 60 ? n.substring(0, 60).trim() : n;
    anon = name.length < 2;   // no name to show: «تاجر على Sellybot»
  }

  @override
  void dispose() {
    text.dispose();
    super.dispose();
  }

  Future<void> _send() async {
    if (stars < 1) throw ApiError(400, 'bad_stars', 'اختار عدد النجوم الأول ⭐');
    if (text.text.trim().length > 1000) throw ApiError(400, 'long_text', 'الكلام طويل، خليه ١٠٠٠ حرف بالكتير.');
    await Api.I.post('rate.ashx', {'stars': stars, 'text': text.text.trim(), 'name': anon ? '' : name, 'anon': anon}, q: {'action': 'save'});
    if (!mounted) return;
    Navigator.of(context).pop(true);
    final root = rootKey.currentContext;
    if (root != null && root.mounted) toast(root, 'شكرًا ليك 🙏 تقييمك وصلنا، وهيظهر بعد موافقة Sellybot');
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final anonName = widget.d.s('anonName', 'تاجر على Sellybot');
    return Dialog(
      insetPadding: const EdgeInsets.symmetric(horizontal: 20, vertical: 24),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(24)),
      clipBehavior: Clip.antiAlias,
      child: SingleChildScrollView(
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Container(
            padding: const EdgeInsets.fromLTRB(20, 20, 20, 16),
            decoration: BoxDecoration(gradient: s.grad),
            child: const Column(children: [
              Text('💬', style: TextStyle(fontSize: 36)),
              SizedBox(height: 4),
              Text('رأيك في Sellybot يهمنا', textAlign: TextAlign.center, style: TextStyle(color: Colors.white, fontSize: 19, fontWeight: FontWeight.w700)),
              SizedBox(height: 4),
              Text('إيه رأيك في خدمة Sellybot لحد دلوقتي؟ قيّمها في ثانية، وكلمتين لو حابب.',
                  textAlign: TextAlign.center, style: TextStyle(color: Colors.white, fontSize: 13, height: 1.6)),
            ]),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(18, 16, 18, 4),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              RateStars(stars, (i) => setState(() => stars = i), size: 40),
              const SizedBox(height: 12),
              Field(text, 'رأيك في كلمتين (لو حابب)', multiline: true, maxLength: 1000, hint: 'إيه اللي عجبك؟ وإيه اللي نحسّنه؟'),
              if (name.length >= 2)
                SwitchRow(
                  title: '🙈 من غير اسم',
                  sub: anon ? 'هيظهر: «$anonName»' : 'هيظهر باسم «$name»',
                  value: anon,
                  onChanged: (v) => setState(() => anon = v),
                ),
              const SizedBox(height: 4),
              Text('⏳ بيظهر في صفحة آراء التجار بعد موافقة Sellybot، وتقدر تعدّله بعدين من «المزيد» ← «⭐ قيّم Sellybot».',
                  style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.6)),
              const SizedBox(height: 14),
              BusyButton('ابعت تقييمك', expand: true, onPressed: _send),
            ]),
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(18, 0, 18, 10),
            child: TextButton(onPressed: () => Navigator.of(context).pop(false), child: Text('بعدين', style: TextStyle(color: s.muted))),
          ),
        ]),
      ),
    );
  }
}
