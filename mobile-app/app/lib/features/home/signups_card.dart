// «📅 اللي سجّلوا يوم بيوم» on the admin's home, like admin.html's card (the user, 2026-12-06: «أيوه، ضيفه» for the app too):
// overview.signups (Funnel.Signups on the server): one bar per Cairo day for the last 14 days, today / yesterday / 7 / 14 days
// on top, tap a day to see who signed up: name, time, where from, their WhatsApp (opens the chat) and how far they got.
// The same people «🎯 من الإعلان للاشتراك» counts (no test e-mails, no second stores).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

const suSrc = {'fb': '📣 إعلان فيسبوك', 'web': '🌐 من الموقع', 'other': '📱 الأبلكيشن أو الواتساب'};

class SignupsCard extends StatefulWidget {
  final Json su;
  const SignupsCard(this.su, {super.key});
  @override
  State<SignupsCard> createState() => _SignupsCardState();
}

class _SignupsCardState extends State<SignupsCard> {
  /// the day picked ('2026-12-05'); today until the admin taps another
  String? day;

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final su = widget.su;
    final days = su.ls('days');
    if (days.isNotEmpty && (day == null || !days.any((d) => d.s('day') == day))) day = days.last.s('day');
    final picked = days.where((d) => d.s('day') == day).firstOrNull;
    final max = days.fold<int>(1, (m, d) => d.i('n') > m ? d.i('n') : m);
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          const Expanded(child: Text('📅 اللي سجّلوا يوم بيوم', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16))),
          TextButton(onPressed: () => context.push('/merchants/cro'), child: const Text('من الإعلان للاشتراك')),
        ]),
        Text(
          'النهارده ${fmt(su.i('today'))} · امبارح ${fmt(su.i('yesterday'))} · آخر ${fmt(7)} أيام ${fmt(su.i('week'))} · آخر ${fmt(14)} يوم ${fmt(su.i('total'))}',
          style: TextStyle(color: s.muted, fontSize: 12.5),
        ),
        const SizedBox(height: 14),
        SizedBox(
          height: 140,
          child: Directionality(
            // the days run left to right like the revenue chart above, today last
            textDirection: TextDirection.ltr,
            child: Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
              for (var i = 0; i < days.length; i++) Expanded(child: _bar(context, days[i], max, i == days.length - 1)),
            ]),
          ),
        ),
        if (picked != null) ...[
          const SizedBox(height: 16),
          _head(context, picked),
          const SizedBox(height: 4),
          if (picked.ls('people').isEmpty)
            EmptyState(picked.s('day') == days.last.s('day') ? 'محدش سجّل النهارده لسه' : 'محدش سجّل اليوم ده', icon: '🌱')
          else
            for (final x in picked.ls('people')) _person(context, x),
        ],
      ]),
    );
  }

  Widget _bar(BuildContext context, Json d, int max, bool today) {
    final s = Sb.of(context);
    final on = d.s('day') == day;
    final n = d.i('n');
    final dd = DateTime.tryParse(d.s('day'));
    return Semantics(
      button: true,
      selected: on,
      label: '${d.s('label')}: ${fmt(n)}',
      excludeSemantics: true,
      child: InkWell(
        key: ValueKey('su-${d.s('day')}'),
        borderRadius: BorderRadius.circular(8),
        onTap: () => setState(() => day = d.s('day')),
        child: LayoutBuilder(builder: (context, c) {
          // the count and the day's name take ~44 of the height; the bar gets the rest
          final room = c.maxHeight - 46;
          final h = n == 0 ? 3.0 : (room * n / max).clamp(6.0, room);
          return Column(mainAxisAlignment: MainAxisAlignment.end, children: [
            Text(fmt(n), style: TextStyle(fontSize: 12, fontWeight: n == 0 ? FontWeight.w400 : FontWeight.w700, color: n == 0 ? s.muted : s.ink)),
            const SizedBox(height: 3),
            AnimatedContainer(
              duration: const Duration(milliseconds: 400),
              curve: Curves.easeOut,
              height: h,
              width: 18,
              decoration: BoxDecoration(
                color: on ? null : s.brand.withValues(alpha: .3),
                gradient: on ? LinearGradient(begin: Alignment.topCenter, end: Alignment.bottomCenter, colors: [s.brand2, s.brand]) : null,
                borderRadius: const BorderRadius.vertical(top: Radius.circular(6), bottom: Radius.circular(2)),
              ),
            ),
            const SizedBox(height: 4),
            FittedBox(
              fit: BoxFit.scaleDown,
              child: Text(
                today ? 'النهارده' : (dd == null ? '' : fmt(dd.day)),
                maxLines: 1,
                style: TextStyle(fontSize: 10.5, color: on ? s.brand : s.muted, fontWeight: on ? FontWeight.w700 : FontWeight.w400),
              ),
            ),
          ]);
        }),
      ),
    );
  }

  Widget _head(BuildContext context, Json d) {
    final s = Sb.of(context);
    final dd = DateTime.tryParse(d.s('day'));
    // DateTime.weekday: 1 = Monday … 7 = Sunday, the same order as fmt.dart's weekdays
    final name = dd == null ? d.s('label') : arDigits('${weekdays[dd.weekday - 1]}، ${dd.day} ${months[dd.month - 1]}');
    final n = d.i('n');
    final parts = [
      for (final k in ['fb', 'web', 'other'])
        if (d.i(k) > 0) '${suSrc[k]} ${fmt(d.i(k))}',
    ];
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Text('$name: ${n == 0 ? 'محدش سجّل' : n == 1 ? '${fmt(n)} سجّل' : '${fmt(n)} سجّلوا'}', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5)),
      if (parts.isNotEmpty) Text(parts.join(' · '), style: TextStyle(color: s.muted, fontSize: 12)),
    ]);
  }

  Widget _person(BuildContext context, Json x) {
    final s = Sb.of(context);
    final phone = x.s('phone');
    final pills = <Widget>[
      if (x.b('paid'))
        Pill('💎 دفع', color: s.ok)
      else if (x.b('asked'))
        Pill('📥 طلب باقة', color: s.warn),
      if (x.b('trial') && !x.b('paid')) Pill('🎁 بيجرّب', color: s.brand),
      if (x.b('linked'))
        Pill('🔗 ربط قناة', color: s.info)
      else if (x.b('data'))
        const Pill('📚 ضاف داتا'),
    ];
    return Container(
      padding: const EdgeInsets.symmetric(vertical: 10),
      decoration: BoxDecoration(border: Border(bottom: BorderSide(color: s.line))),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        InkWell(
          onTap: () => context.push('/stores/${x.i('id')}'),
          borderRadius: BorderRadius.circular(20),
          child: Avatar(x.s('name'), size: 34),
        ),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            InkWell(
              onTap: () => context.push('/stores/${x.i('id')}'),
              child: Text(x.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
            ),
            Text('${clock(x.s('at'))} · ${suSrc[x.s('src')] ?? ''}', style: TextStyle(color: s.muted, fontSize: 12.5)),
            if (phone.isNotEmpty)
              InkWell(
                onTap: () => openWhatsApp(context, phone),
                child: Padding(
                  padding: const EdgeInsets.symmetric(vertical: 2),
                  child: Text('+$phone', textDirection: TextDirection.ltr, style: TextStyle(color: s.brand, fontSize: 13, decoration: TextDecoration.underline, decorationColor: s.brand)),
                ),
              ),
            const SizedBox(height: 4),
            Wrap(spacing: 6, runSpacing: 4, children: pills.isEmpty ? [const Pill('لسه مابدأش')] : pills),
          ]),
        ),
      ]),
    );
  }
}
