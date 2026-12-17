// «📣 ابعت عرض»'s shared pieces (dashboard.html's bcNeed / bcWaOk / bcEta / bcCompose / bcFormat / the bcNow card):
// the state is GET api/offers.ashx (Offers.State): plan, service, whatsapp, telegram, limits, audiences, list, ask, current, history.
import 'dart:async';
import 'dart:math' show max, min;

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/sales.dart';
import '../../ui/kit.dart';
import 'common.dart';

Future<Json> loadOffers() async => asJson(await Api.I.get('offers.ashx'));

/// «زبايني»'s ticked customers went out in an offer: the list clears them when it's back
bool bcSelSent = false;

/// WhatsApp can send: the service is on and the number is linked
bool bcWaOk(Json bc) => bc.b('service') && bc.b('whatsapp');

/// what stands in the way, as the web's bcNeed: (the line, where its button goes, the button), or null
(String, String, String)? bcNeed(Json bc) {
  if (!bc.b('plan')) return ('🔒 «ابعت عرض» مش في باقتك.', '/m/plan', '💎 شوف الباقات');
  if ((bc.b('telegram') || bc.b('messenger')) && !bcWaOk(bc)) return null;   // the bot or the Page alone can send: the WhatsApp choices are switched off instead
  if (!bc.b('service')) return (noSales ? '⚠️ العروض بتتبعت من رقم واتساب متجرك، والواتساب مش شغال دلوقتي.' : '⚠️ العروض بتتبعت من رقم واتساب متجرك، والواتساب جوه كل الباقات: اشترك في باقة الأول.', '/m/plan?kind=plans', '💎 شوف الباقات');
  if (!bc.b('whatsapp')) return ('⚠️ اربط واتساب المتجر الأول، عشان العروض تتبعت من رقمك.', '/m/wa', '💬 اربط الواتساب');
  return null;
}

/// the warning bar at the top (the web's .bc-need)
class NeedBar extends StatelessWidget {
  final Json bc;
  const NeedBar(this.bc, {super.key});
  @override
  Widget build(BuildContext context) {
    final n = bcNeed(bc);
    if (n == null) return const SizedBox.shrink();
    final s = Sb.of(context);
    return CardBox(
      color: s.warn.withValues(alpha: .10),
      border: s.warn.withValues(alpha: .45),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(n.$1, style: const TextStyle(fontWeight: FontWeight.w600, height: 1.55)),
        // the phone: no button that leads to buying (../../core/sales.dart)
        if (!(noSales && n.$2.startsWith('/m/plan'))) ...[
          const SizedBox(height: 10),
          Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: () => context.push(n.$2), child: Text(n.$3))),
        ],
      ]),
    );
  }
}

/// how long n numbers take: one every gapMin-gapMax seconds, at most `daily` a day, which grows day by day for a newly linked number
/// (ramp: the limits of the coming days, from today), nothing at night
String bcEta(Json bc, int n) {
  final l = bc.m('limits');
  final ramp = [for (final x in (l['ramp'] as List? ?? const [])) (x as num).toInt()];
  if (ramp.isEmpty) ramp.add(l.i('daily', 100));
  final top = l.i('dailyMax', ramp.last);
  if (n <= 0) return '';
  if (n > ramp.first) {
    var left = n, days = 0;
    while (left > 0) {
      left -= max(1, ramp[min(days, ramp.length - 1)]);
      days++;
    }
    final more = ramp.first < top ? ' دلوقتي، وبتزيد كل يوم لحد ${fmt(top)}' : ' بالكتير';
    return 'على حوالي ${plural(days, 'يوم', 'يومين', 'أيام', 'يوم')} (${fmt(ramp.first)} رسالة في اليوم$more)';
  }
  final mins = bcEtaMin(l, n);
  if (mins < 60) return 'في حوالي ${plural(mins, 'دقيقة', 'دقيقتين', 'دقايق', 'دقيقة')}';
  final h = (mins / 60).round();
  return 'في حوالي ${plural(h < 1 ? 1 : h, 'ساعة', 'ساعتين', 'ساعات', 'ساعة')}';
}

/// minutes for n WhatsApp messages (Offers.Pace on the server)
int bcEtaMin(Json l, int n) => max(1, ((n - 1) * (l.i('gapMin', 60) + l.i('gapMax', 180)) / 120).ceil());

/// seconds as words: «40 ثانية», «دقيقة», «دقيقتين», «5 دقايق»
String bcSecs(int s) {
  final m = (s / 60).round();
  return s < 60 ? '${fmt(s)} ثانية' : m == 1 ? 'دقيقة' : m == 2 ? 'دقيقتين' : '${fmt(m)} ${m <= 10 ? 'دقايق' : 'دقيقة'}';
}

/// the pace in one line, for the safety notes
String bcPace(Json l) => 'رسالة كل ${bcSecs(l.i('gapMin', 60))} لـ ${bcSecs(l.i('gapMax', 180))}';

/// the message as the customer sees it: {الاسم} -> a sample name (or nothing)
String bcCompose(String text, String name) {
  var t = text.replaceAll('{الاسم}', name);
  if (name.isEmpty) t = t.replaceAllMapped(RegExp(r'[ \t]+([،,.!؟?:])'), (m) => m[1]!).replaceAll(RegExp(r'[ \t]{2,}'), ' ');
  return t.trim();
}

/// WhatsApp's *bold* and _italic_
List<InlineSpan> bcFormat(String t) {
  final out = <InlineSpan>[];
  var at = 0;
  for (final m in RegExp(r'\*([^*\n]+)\*|_([^_\n]+)_').allMatches(t)) {
    if (m.start > at) out.add(TextSpan(text: t.substring(at, m.start)));
    out.add(m[1] != null ? TextSpan(text: m[1], style: const TextStyle(fontWeight: FontWeight.w700)) : TextSpan(text: m[2], style: const TextStyle(fontStyle: FontStyle.italic)));
    at = m.end;
  }
  if (at < t.length) out.add(TextSpan(text: t.substring(at)));
  return out;
}

/// sent / left of an offer
({int done, int left, int sent}) bcProgress(Json o) {
  final k = o.m('counts');
  return (
    done: k.i('sent') + k.i('delivered') + k.i('failed') + k.i('skipped'),
    left: k.i('waiting') + k.i('sending'),
    sent: k.i('sent') + k.i('delivered'),
  );
}

/// the offer going out now, as a card (/m/offers shows it, the offer's own screen has it all)
class OfferNowCard extends StatelessWidget {
  final Json bc, cur;
  final VoidCallback? onTap;
  const OfferNowCard({super.key, required this.bc, required this.cur, this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final p = bcProgress(cur);
    final total = cur.i('total');
    final sending = cur.s('status') == 'sending';
    return CardBox(
      onTap: onTap,
      border: s.brand.withValues(alpha: .45),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(child: Text(sending ? '📤 عرضك بيتبعت' : '⏸️ عرضك متوقف لحد ما تكمّله', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5))),
          Pill(bcStatuses[cur.s('status')] ?? cur.s('status'), color: sending ? s.ok : s.warn),
        ]),
        const SizedBox(height: 10),
        ClipRRect(
          borderRadius: BorderRadius.circular(99),
          child: LinearProgressIndicator(value: total > 0 ? p.done / total : 0, minHeight: 8, color: s.brand, backgroundColor: s.line),
        ),
        const SizedBox(height: 6),
        Text('${fmt(p.done)} من ${fmt(total)}${p.left > 0 ? ' · فاضل ${fmt(p.left)} ${sending ? bcEta(bc, p.left) : ''}' : ''}', style: TextStyle(color: s.muted, fontSize: 13)),
        if (cur.s('note').isNotEmpty) ...[const SizedBox(height: 8), Note(crAr(cur.s('note')), color: s.warn)],
        if (onTap != null)
          Align(alignment: AlignmentDirectional.centerEnd, child: Padding(padding: const EdgeInsets.only(top: 6), child: Text('تابعه ‹', style: TextStyle(color: s.brand, fontWeight: FontWeight.w600)))),
      ]),
    );
  }
}

/// a screen that loads the offers' state again every 15 s while an offer is going out and the app is open (the web's bcPoll)
mixin OffersPoll<T extends StatefulWidget> on State<T>, WidgetsBindingObserver {
  Timer? _pollT;
  bool _bg = false;

  /// true when this screen should keep loading
  bool get wantPoll;
  Future<void> pollLoad();

  void startPoll() {
    WidgetsBinding.instance.addObserver(this);
  }

  void stopPoll() {
    _pollT?.cancel();
    WidgetsBinding.instance.removeObserver(this);
  }

  void schedulePoll() {
    _pollT?.cancel();
    if (!mounted || _bg || !wantPoll) return;
    _pollT = Timer(const Duration(seconds: 15), () async {
      if (!mounted || _bg) return;
      await pollLoad();
      schedulePoll();
    });
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    final bg = state != AppLifecycleState.resumed;
    if (bg == _bg) return;
    _bg = bg;
    if (bg) {
      _pollT?.cancel();
    } else {
      pollLoad().then((_) => schedulePoll());
    }
  }
}
