// «📅 اللي سجّلوا يوم بيوم» on the admin's home, like admin.html's card (the user, 2026-12-06: «أيوه، ضيفه» for the app too):
// overview.signups (Funnel.Signups on the server): one bar per Cairo day for the last 14 days, today / yesterday / 7 / 14 days
// on top, tap a day to see who signed up: name, time, where from, their WhatsApp (opens the chat) and how far they got.
// The same people «🎯 من الإعلان للاشتراك» counts (no test e-mails, no second stores). A day's people show 10 a page (the web's
// #suPg; the list is the 14 days the server already sent, so it pages here); another day starts at page 1.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../shops/page_top.dart';
import '../wa/widgets.dart' show PageNav;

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

  /// the picked day's page of people (10 a page)
  int page = 1;
  final headKey = GlobalKey();

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final su = widget.su;
    final days = su.ls('days');
    if (days.isNotEmpty && (day == null || !days.any((d) => d.s('day') == day))) day = days.last.s('day');
    final picked = days.where((d) => d.s('day') == day).firstOrNull;
    final max = days.fold<int>(1, (m, d) => d.i('n') > m ? d.i('n') : m);
    final people = picked?.ls('people') ?? const <Json>[];
    final pages = people.isEmpty ? 1 : (people.length + 9) ~/ 10, pg = page.clamp(1, pages);
    final shown = people.sublist((pg - 1) * 10, pg * 10 > people.length ? people.length : pg * 10);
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
          KeyedSubtree(key: headKey, child: _head(context, picked)),
          const SizedBox(height: 4),
          if (people.isEmpty)
            EmptyState(picked.s('day') == days.last.s('day') ? 'محدش سجّل النهارده لسه' : 'محدش سجّل اليوم ده', icon: '🌱')
          else
            for (final x in shown) _person(context, x),
          // the head already says how many: the pager only when there is more than one page
          if (pages > 1) PageNav(page: pg, pages: pages, total: people.length, say: (k) => '${fmt(k)} تاجر', onGo: (k) {
              setState(() => page = k);
              pageTop(headKey);
            }),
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
        onTap: () => setState(() {
          if (day != d.s('day')) page = 1;
          day = d.s('day');
        }),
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
      // what the merchant linked, a round logo each (Funnel.Row.Links; the web's LINK_IC)
      if (x['links'] is List)
        for (final k in (x['links'] as List).whereType<String>())
          if (_linkIc[k] != null) _LinkDot(k)
      else if (x.b('linked'))
        Pill('🔗 ربط قناة', color: s.info),
      // «📚 ضاف داتا» only when no logo already says it (a store system or «متجري» is data too)
      if (x.b('data') && !x.b('linked') && !(x['links'] is List && (x['links'] as List).whereType<String>().any((k) => !const {'wa', 'fb', 'ig', 'tg'}.contains(k))))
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

/// «📅 اللي سجّلوا»: one round logo per thing the merchant linked, the same colours as the web
const _linkIc = <String, (String, IconData, List<Color>)>{
  'wa': ('واتساب', Icons.chat_rounded, [Color(0xFF25D366)]),
  'fb': ('ماسنجر', Icons.messenger, [Color(0xFF0A7CFF)]),
  'ig': ('إنستجرام', Icons.camera_alt_outlined, [Color(0xFFF58529), Color(0xFFDD2A7B), Color(0xFF8134AF)]),
  'tg': ('تيليجرام', Icons.telegram, [Color(0xFF229ED9)]),
  'shopify': ('شوبيفاي', Icons.shopping_bag_outlined, [Color(0xFF5E8E3E)]),
  'eo': ('إيزي أوردرز', Icons.inventory_2_outlined, [Color(0xFF3B3F9C)]),
  'woo': ('ووكومرس', Icons.shopping_cart_outlined, [Color(0xFF7F54B3)]),
  'shop': ('«متجري» شغّال', Icons.storefront_outlined, []),
  'shop-review': ('«متجري» في المراجعة', Icons.storefront_outlined, []),
};

class _LinkDot extends StatelessWidget {
  const _LinkDot(this.k);
  final String k;

  @override
  Widget build(BuildContext context) {
    final (name, icon, colors) = _linkIc[k]!;
    final c = colors.isEmpty ? [Sb.of(context).brand] : colors;
    return Tooltip(
      message: 'ربط $name',
      child: Semantics(
        label: name,
        child: Opacity(
          opacity: k == 'shop-review' ? .45 : 1,
          child: Container(
            key: ValueKey('link-$k'),
            width: 24,
            height: 24,
            decoration: BoxDecoration(
              shape: BoxShape.circle,
              color: c.length == 1 ? c.first : null,
              gradient: c.length > 1 ? LinearGradient(colors: c, begin: Alignment.bottomLeft, end: Alignment.topRight) : null,
            ),
            child: Icon(icon, size: 14, color: Colors.white),
          ),
        ),
      ),
    );
  }
}
