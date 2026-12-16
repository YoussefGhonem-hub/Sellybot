// «عرض الشهرين» as a window (the user, 2026-12-10: «عايزك تعرض بوب اب تظهر فيه العرض»), the phone app's twin of the website's offer.js popup.
// The offer is the plan the admin marks «مرة واحدة لكل تاجر» (plans.ashx: once). Nothing is hard-coded: its name, price, old price and lines
// come from that plan, and when the admin hides it the window never comes.
//   - only a store owner who isn't paying (no plan, the trial, or a plan that ended) and never took the offer (me.onceUsed)
//   - at most once in 24 hours on this phone, per account (SharedPreferences sb.offer.pop.<id>)
//   - one window at a time: it waits for «فيه نسخة جديدة» (ui/update.dart), the app's own lock, the forced update screen and «⭐ قيّم Sellybot»'s window
//   - the button opens «باقتي» (/m/plan), where the offer is the first card
import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/lock.dart';
import '../../core/me.dart';
import '../../core/session.dart';
import '../../router.dart' show router;
import '../../ui/kit.dart';
import '../../ui/nav.dart' show rootKey;
import '../../ui/update.dart';
import '../base/rate_ask.dart';
import 'common.dart' show nf;

class OfferAsk {
  OfferAsk._();
  static final I = OfferAsk._();

  static const every = Duration(hours: 24);

  /// checking or showing now
  bool busy = false;
  bool _started = false, _asked = false;
  SessionState _was = SessionState.starting;
  /// how many times the window came up (the tests read it)
  int shown = 0;

  static String key(int id) => 'sb.offer.pop.$id';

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

  bool get _ready =>
      AppUpdate.I.settled && !AppUpdate.I.open && rootKey.currentContext != null && !AppLock.I.locked && !Session.I.needsUpdate && !RateAsk.I.busy;

  /// the owner isn't paying: no plan, the trial, or a plan that ended
  static bool notPaying(Json me) {
    final pl = me.m('plan');
    return pl.s('name').isEmpty || pl.s('endsAt').isEmpty || pl.b('expired');
  }

  /// the first plan the admin marks once-only and that is on
  static Json? pick(List<Json> plans, Set<int> used) {
    for (final p in plans) {
      if (p.b('once') && p['isActive'] != false && !used.contains(p.i('id'))) return p;
    }
    return null;
  }

  Future<void> check({bool fresh = false}) async {
    if (busy) return;
    busy = true;
    try {
      // let the rate window (the first thing after signing in) and the update window go first
      await Future.delayed(const Duration(seconds: 4));
      for (var i = 0; !_ready; i++) {
        if (i >= 120) return;
        await Future.delayed(const Duration(milliseconds: 500));
      }
      final id = Me.I.id;
      if (id == 0) return;
      final me = Me.I.value;
      if (me.s('status') != 'active' && me['status'] != null) return;
      if (!notPaying(me)) return;
      // a clinic / beauty centre / service business uploads its services first (the web's bizWait)
      if (me.s('biz').isNotEmpty && me.m('knowledge').i('chars') == 0) return;
      final p = await SharedPreferences.getInstance();
      final last = DateTime.tryParse(p.getString(key(id)) ?? '');
      if (last != null && DateTime.now().difference(last) < every) return;
      Json plan;
      try {
        final d = asJson(await Api.I.get('plans.ashx'));
        final used = {for (final v in (me['onceUsed'] is List ? me['onceUsed'] as List : const []) ) if (v is num) v.toInt()};
        final o = pick(d.ls('plans'), used);
        if (o == null) return;
        plan = o;
      } catch (_) {
        return;   // no network: next time
      }
      for (var i = 0; !_ready; i++) {
        if (i >= 60) return;
        await Future.delayed(const Duration(milliseconds: 500));
      }
      if (!Session.I.isMerchant || Session.I.isStaff || Me.I.id != id) return;
      shown++;
      await p.setString(key(id), DateTime.now().toIso8601String());
      if (!_ready) return;   // the window gave way while it was saved
      final ctx = rootKey.currentContext;
      if (ctx == null || !ctx.mounted) return;
      final go = await showModalBottomSheet<bool>(
        context: ctx,
        isScrollControlled: true,
        backgroundColor: Colors.transparent,
        barrierColor: const Color(0xA3140A04),
        builder: (_) => OfferWindow(plan),
      );
      if (go == true) router.push('/m/plan');
    } finally {
      busy = false;
    }
  }
}

class OfferWindow extends StatelessWidget {
  /// the offer plan (plans.ashx)
  final Json p;
  const OfferWindow(this.p, {super.key});

  static const _ring = LinearGradient(colors: [Color(0xFFFF7A3D), Color(0xFFFFC15E), Color(0xFFEC4A6A)], begin: Alignment.topRight, end: Alignment.bottomLeft);

  @override
  Widget build(BuildContext context) {
    final price = p['finalPrice'] != null ? p.n('finalPrice') : p.n('priceEgp'), old = p.n('priceEgp'), save = old > price ? old - price : 0;
    final dur = planDur(p.i('durationDays'));
    final lines = [for (final f in p.ss('features')) if (f.trim().isNotEmpty && !f.trim().startsWith('🎁')) f.trim()].take(3).toList();
    // «متجري» free for the first month: the ads promise it, so the window says it like the web's (offer.js giftBox, 2026-12-16)
    // a clinic gets the booking page named, a beauty centre or a service business no «متجر» at all (the web's bizGift)
    final biz = Me.I.value.s('biz');
    final gift = biz == 'clinic' ? 'صفحة حجز أونلاين باسم عيادتك ببلاش أول شهر' : biz.isNotEmpty ? '' : [for (final f in p.ss('features')) if (f.trim().startsWith('🎁')) f.trim().replaceFirst('🎁', '').trim()].firstOrNull ?? '';
    return Directionality(
      textDirection: TextDirection.rtl,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(12, 0, 12, 12),
          child: Container(
            padding: const EdgeInsets.all(2.5),
            decoration: BoxDecoration(
              gradient: _ring,
              borderRadius: BorderRadius.circular(28),
              boxShadow: const [BoxShadow(color: Color(0x8CFF6E32), blurRadius: 40, offset: Offset(0, 14))],
            ),
            child: ClipRRect(
              borderRadius: BorderRadius.circular(25.5),
              child: Container(
                decoration: const BoxDecoration(
                  gradient: LinearGradient(colors: [Color(0xFF2B1409), Color(0xFF4A1D0B), Color(0xFF331108)], begin: Alignment.topRight, end: Alignment.bottomLeft),
                ),
                child: Stack(children: [
                  Positioned(
                    top: -70,
                    right: -50,
                    child: Container(
                      width: 220,
                      height: 220,
                      decoration: const BoxDecoration(
                        shape: BoxShape.circle,
                        gradient: RadialGradient(colors: [Color(0x99FF7A3D), Color(0x00FF7A3D)]),
                      ),
                    ),
                  ),
                  SingleChildScrollView(
                    padding: const EdgeInsets.fromLTRB(22, 18, 22, 16),
                    child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                      Align(
                        alignment: AlignmentDirectional.centerStart,
                        child: IconButton(
                          onPressed: () => Navigator.of(context).pop(false),
                          icon: const Icon(Icons.close_rounded, color: Colors.white, size: 20),
                          style: IconButton.styleFrom(backgroundColor: const Color(0x24FFFFFF), minimumSize: const Size(36, 36), padding: EdgeInsets.zero),
                          tooltip: 'إغلاق',
                        ),
                      ),
                      Center(
                        child: Container(
                          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 6),
                          decoration: BoxDecoration(gradient: const LinearGradient(colors: [Color(0xFFFFD27A), Color(0xFFFFAB5C)]), borderRadius: BorderRadius.circular(99)),
                          child: const Row(mainAxisSize: MainAxisSize.min, children: [
                            Icon(Icons.local_offer_rounded, size: 14, color: Color(0xFF2B1409)),
                            SizedBox(width: 6),
                            Text('عرض لمرة واحدة لكل تاجر', style: TextStyle(color: Color(0xFF2B1409), fontWeight: FontWeight.w800, fontSize: 13)),
                          ]),
                        ),
                      ),
                      const SizedBox(height: 12),
                      Text(p.s('name'), textAlign: TextAlign.center, style: const TextStyle(color: Colors.white, fontSize: 25, fontWeight: FontWeight.w900, height: 1.25)),
                      const SizedBox(height: 2),
                      Text(p.s('description').isNotEmpty ? p.s('description') : 'باقة كاملة لـ$dur',
                          textAlign: TextAlign.center, style: const TextStyle(color: Color(0xFFFFD9BD), fontSize: 14.5, height: 1.5)),
                      const SizedBox(height: 12),
                      Row(mainAxisAlignment: MainAxisAlignment.center, crossAxisAlignment: CrossAxisAlignment.baseline, textBaseline: TextBaseline.alphabetic, children: [
                        ShaderMask(
                          shaderCallback: (r) => const LinearGradient(colors: [Colors.white, Color(0xFFFFD49E)], begin: Alignment.topCenter, end: Alignment.bottomCenter).createShader(r),
                          child: Text(nf(price), style: const TextStyle(color: Colors.white, fontSize: 58, fontWeight: FontWeight.w900, height: 1.05)),
                        ),
                        const SizedBox(width: 8),
                        Text('ج.م لـ$dur', style: const TextStyle(color: Color(0xFFFFD9BD), fontSize: 16, fontWeight: FontWeight.w800)),
                        if (save > 0) ...[
                          const SizedBox(width: 10),
                          Text(nf(old), style: const TextStyle(color: Color(0xFFFFB48A), fontSize: 20, fontWeight: FontWeight.w700, decoration: TextDecoration.lineThrough, decorationThickness: 2)),
                        ],
                      ]),
                      if (save > 0)
                        Center(
                          child: Container(
                            margin: const EdgeInsets.only(top: 4, bottom: 4),
                            padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 5),
                            decoration: BoxDecoration(color: const Color(0x24FFFFFF), borderRadius: BorderRadius.circular(12), border: Border.all(color: const Color(0xB3FFC896))),
                            child: Text('وفّرت ${nf(save)} ج.م', style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w900, fontSize: 14)),
                          ),
                        ),
                      const SizedBox(height: 10),
                      for (final t in lines)
                        Padding(
                          padding: const EdgeInsets.symmetric(vertical: 4),
                          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            Container(
                              width: 20,
                              height: 20,
                              margin: const EdgeInsets.only(top: 1),
                              decoration: const BoxDecoration(shape: BoxShape.circle, color: Color(0xFFFFC27A)),
                              child: const Icon(Icons.check_rounded, size: 15, color: Color(0xFF2B1409)),
                            ),
                            const SizedBox(width: 10),
                            Expanded(child: Text(t, style: const TextStyle(color: Color(0xFFFFF0E3), fontSize: 14.5, height: 1.5))),
                          ]),
                        ),
                      if (gift.isNotEmpty)
                        Container(
                          margin: const EdgeInsets.only(top: 8),
                          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                          decoration: BoxDecoration(color: const Color(0x1FFFFFFF), borderRadius: BorderRadius.circular(14), border: Border.all(color: const Color(0x99FFD296))),
                          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                            const Icon(Icons.card_giftcard_rounded, size: 22, color: Color(0xFFFFC27A)),
                            const SizedBox(width: 10),
                            Expanded(child: Text('هدية مع العرض: $gift', style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w800, fontSize: 14.5, height: 1.5))),
                          ]),
                        ),
                      const SizedBox(height: 14),
                      Material(
                        color: Colors.transparent,
                        child: Ink(
                          decoration: BoxDecoration(
                            gradient: const LinearGradient(colors: [Color(0xFFF2561D), Color(0xFFFF8A3D)]),
                            borderRadius: BorderRadius.circular(16),
                            boxShadow: const [BoxShadow(color: Color(0xCCFF6428), blurRadius: 22, offset: Offset(0, 10), spreadRadius: -6)],
                          ),
                          child: InkWell(
                            borderRadius: BorderRadius.circular(16),
                            onTap: () => Navigator.of(context).pop(true),
                            child: const SizedBox(
                              height: 52,
                              child: Row(mainAxisAlignment: MainAxisAlignment.center, children: [
                                Text('شوف العرض في «باقتي»', style: TextStyle(color: Colors.white, fontSize: 17, fontWeight: FontWeight.w900)),
                                SizedBox(width: 8),
                                Icon(Icons.arrow_back_rounded, color: Colors.white, size: 20),
                              ]),
                            ),
                          ),
                        ),
                      ),
                      TextButton(
                        onPressed: () => Navigator.of(context).pop(false),
                        child: const Text('مش دلوقتي', style: TextStyle(color: Color(0xFFFFCFAE), decoration: TextDecoration.underline)),
                      ),
                      if (p.b('noAppGift'))
                        const Text('كود هدية الأبلكيشن مش بيتطبق على العرض ده.', textAlign: TextAlign.center, style: TextStyle(color: Color(0xFFFFB995), fontSize: 12.5)),
                    ]),
                  ),
                ]),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
