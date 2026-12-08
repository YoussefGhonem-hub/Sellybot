// «📈 نشاط التجار» (admin-growth.js activity): last seen, days in the last 7 / 30, web or app and on what, the last sign-in, what
// they did, days left; filters and sorting; quick contact (their WhatsApp, or a message from Sellybot's number). GET merchants.
// «📡 مين مستخدم إيه» (2026-11-30 on the web): who linked WhatsApp, Messenger, Instagram, Telegram; a tile filters the list.
// «📱 الأبلكيشن» (2026-12-07): who signed in from the phone app, Android / iPhone, opened lately; the app gift codes made / used.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';

class MerchantsActivityScreen extends StatefulWidget {
  const MerchantsActivityScreen({super.key});
  @override
  State<MerchantsActivityScreen> createState() => _MerchantsActivityScreenState();
}

const _filters = ['all', 'today', 'daily', 'never', 'idle3', 'app', 'ending'];
const _fLabel = {
  'all': 'الكل', 'today': 'دخلوا النهارده', 'daily': 'بيفتحوا كل يوم', 'never': 'اتسجلوا ومارجعوش', 'idle3': 'مش داخلين من ٣ أيام+',
  'app': 'بيستخدموا التطبيق', 'ending': 'التجربة أو الباقة قرّبت تخلص',
};
const _sorts = ['last', 'days', 'new', 'left'];
const _sLabel = {'last': 'آخر ظهور', 'days': 'أيام النشاط', 'new': 'الأحدث تسجيل', 'left': 'الأيام الفاضلة'};

// «📡 مين مستخدم إيه» (admin-growth.js MA_CH, 19e44fe): what each store linked (MerchantReach.Channels); a tile filters the list
const _ch = [
  ('all', '🏪', 'عملوا متاجر'), ('wasvc', '💎', 'مشتركين في خدمة الواتساب'), ('wafree', '🎁', 'في يومين الواتساب ببلاش'), ('wa', '💬', 'رابطين واتساب'),
  ('fb', '📘', 'رابطين ماسنجر'), ('ig', '📸', 'رابطين إنستجرام'), ('wafb', '🔗', 'واتساب + ماسنجر'), ('tg', '✈️', 'رابطين تيليجرام'), ('none', '🚫', 'مش رابطين أي حاجة'),
];
bool _chOf(Json m, String k) => switch (k) {
      'wasvc' => m.s('waSvc') == 'paid',
      'wafree' => m.s('waSvc') == 'free',
      'wa' => m.s('waNumber').isNotEmpty,
      'fb' => m.s('fb').isNotEmpty,
      'ig' => m.s('ig').isNotEmpty,
      'wafb' => m.s('waNumber').isNotEmpty && m.s('fb').isNotEmpty,
      'tg' => m.s('tg').isNotEmpty,
      'none' => m.s('waNumber').isEmpty && m.s('fb').isEmpty && m.s('ig').isEmpty && m.s('tg').isEmpty,
      'appever' => m.b('appEver'),
      'appand' => m.b('appAndroid'),
      'appios' => m.b('appIos'),
      'app7' => m.i('app7') > 0,
      'app30' => m.i('app30') > 0,
      _ => true,
    };

// «📱 الأبلكيشن» (admin-growth.js MA_APP; the user, 2026-12-07: «كام واحد نزل الابلكيشن»): who signed in from the phone app
// (MerchantReach.List appEver), on which phone, who opened it lately; a tile filters the list like «📡 مين مستخدم إيه»'s
const _app = [
  ('appever', '📱', 'دخلوا من الأبلكيشن'), ('appand', '🤖', 'أندرويد'), ('appios', '🍎', 'آيفون'), ('app7', '📅', 'فتحوه آخر ٧ أيام'), ('app30', '🗓️', 'فتحوه آخر ٣٠ يوم'),
];

class _MerchantsActivityScreenState extends State<MerchantsActivityScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  String f = 'all', sort = 'last', q = '', ch = 'all';
  /// 10 a page (the web's #maPg; the user, 2026-12-08: «عايز يبقى فيه paggination 10 items»); back to 1 when the filter, search, tile or sort changes
  int page = 1;
  String _pgKey = '';
  /// the ticked stores (the 2026-12-01 ask: «تحديد الكل وابعت رساله واتس»): «ابعتلهم رسالة واتساب» opens «رسالة للتجار» with them ticked
  final pick = <int>{};

  bool _match(BuildContext context, Json m, String filter) {
    switch (filter) {
      case 'today': return seenToday(m);
      case 'daily': return m.i('d7') >= 5;
      case 'never': return neverBack(m);
      case 'idle3': return idleDays(m) >= 3;
      case 'app': return m.i('app30') > 0 || m.s('via') == 'app';
      case 'ending':
        final l = leftOf(context, m);
        return l.days >= 0 && l.days <= 3;
    }
    return true;
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'نشاط التجار',
      actions: [
        PopupMenuButton<String>(
          tooltip: 'رتّب',
          icon: const Icon(Icons.sort_rounded),
          initialValue: sort,
          onSelected: (v) => setState(() => sort = v),
          itemBuilder: (_) => [for (final v in _sorts) PopupMenuItem(value: v, child: Text('رتّب بـ ${_sLabel[v]}'))],
        ),
      ],
      body: LoadView<Json>(key: key, load: () => Api.I.sa('merchants'), builder: (context, d, reload) => _body(context, d)),
    );
  }

  Widget _body(BuildContext context, Json d) {
    final all = d.ls('merchants');
    final list = all.where((m) => matches(m, q) && _chOf(m, ch) && _match(context, m, f)).toList();
    list.sort((a, b) {
      switch (sort) {
        case 'days':
          final x = b.i('d30').compareTo(a.i('d30'));
          return x != 0 ? x : b.i('d7').compareTo(a.i('d7'));
        case 'new': return createdMs(b).compareTo(createdMs(a));
        case 'left': return leftOf(context, a).days.compareTo(leftOf(context, b).days);
      }
      return lastMs(b).compareTo(lastMs(a));
    });
    final sendable = list.where(canSend).toList();
    final allOn = sendable.isNotEmpty && sendable.every((m) => pick.contains(m.i('id')));
    final chosen = all.where((m) => pick.contains(m.i('id')) && canSend(m)).toList();
    return Column(children: [
      Expanded(child: _list(context, d, all, list, sendable, allOn)),
      _selBar(context, chosen),
    ]);
  }

  Widget _list(BuildContext context, Json d, List<Json> all, List<Json> list, List<Json> sendable, bool allOn) {
    final s = Sb.of(context);
    final pk = '$f|$q|$ch|$sort';
    if (pk != _pgKey) {
      _pgKey = pk;
      page = 1;
    }
    final pages = list.isEmpty ? 1 : (list.length + 9) ~/ 10;
    if (page > pages) page = pages;
    final shown = list.skip((page - 1) * 10).take(10).toList();
    return ListView(padding: const EdgeInsets.only(top: 12, bottom: 32), children: [
      Padding(
        padding: const EdgeInsets.symmetric(horizontal: 16),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          KpiGrid([
            Kpi(label: 'دخلوا النهارده', value: fmt(all.where(seenToday).length), sub: 'من ${tj(all.length)}', icon: '🟢', color: s.ok, onTap: () => setState(() => f = 'today')),
            Kpi(label: 'دخلوا آخر ٧ أيام', value: fmt(all.where((m) => m.i('d7') > 0).length), sub: 'يوم واحد على الأقل', icon: '📅'),
            Kpi(label: 'اتسجلوا ومارجعوش', value: fmt(all.where(neverBack).length), sub: 'بعد أول يوم', icon: '👻', onTap: () => setState(() => f = 'never')),
            Kpi(label: 'مش داخلين من ٣ أيام+', value: fmt(all.where((m) => idleDays(m) >= 3).length), sub: 'محتاجين رسالة', icon: '😴', color: s.warn, onTap: () => setState(() => f = 'idle3')),
          ]),
          if (d.s('since').isNotEmpty) ...[
            const SizedBox(height: 10),
            Text('📅 الأيام بتتحسب من ${date('${d.s('since')}T12:00:00Z')}، أول يوم اتسجل فيه النشاط. قبلها بنعرف بس آخر مرة التطبيق اتفتح.', style: TextStyle(color: s.muted, fontSize: 12.5)),
          ],
          const SizedBox(height: 12),
          _apps(context, d, all),
          const SizedBox(height: 12),
          _uses(context, all),
          const SizedBox(height: 12),
          SearchBox(hint: 'دوّر بالاسم أو الرقم أو الإيميل', onChanged: (v) => setState(() => q = v.trim())),
        ]),
      ),
      const SizedBox(height: 10),
      Chips<String>(values: _filters, selected: f, label: (v) => _fLabel[v]!, count: (v) => all.where((m) => _match(context, m, v)).length, onSelect: (v) => setState(() => f = v)),
      Padding(
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 4),
        child: Text('مترتبين بـ ${_sLabel[sort]} · ${tj(list.length)}', style: TextStyle(color: s.muted, fontSize: 12.5)),
      ),
      // «علّم على الكل»: everyone in this filter and search who can get a message (a number, and never sent «وقف»)
      Padding(
        padding: const EdgeInsets.fromLTRB(8, 0, 16, 0),
        child: CheckboxListTile(
          contentPadding: EdgeInsets.zero,
          controlAffinity: ListTileControlAffinity.leading,
          value: allOn,
          onChanged: sendable.isEmpty ? null : (v) => setState(() { for (final m in sendable) { v == true ? pick.add(m.i('id')) : pick.remove(m.i('id')); } }),
          title: Text('علّم على الكل (${tj(sendable.length)})', style: const TextStyle(fontSize: 14)),
          subtitle: Text('كل اللي في الفلتر ده وعندهم رقم', style: TextStyle(color: s.muted, fontSize: 12)),
        ),
      ),
      if (list.isEmpty) const EmptyState('مفيش تجار مطابقين', icon: '🔍'),
      for (final m in shown) Padding(padding: const EdgeInsets.fromLTRB(16, 0, 16, 10), child: _card(context, m)),
      if (pages > 1)
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 4, 16, 0),
          child: Row(children: [
            OutlinedButton(key: const ValueKey('ma-prev'), onPressed: page > 1 ? () => setState(() => page--) : null, child: const Text('› السابق')),
            Expanded(
              child: Text('${fmt((page - 1) * 10 + 1)}–${fmt(page * 10 > list.length ? list.length : page * 10)} من ${tj(list.length)}',
                  textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 12.5)),
            ),
            OutlinedButton(key: const ValueKey('ma-next'), onPressed: page < pages ? () => setState(() => page++) : null, child: const Text('التالي ‹')),
          ]),
        ),
    ]);
  }

  /// the bar under the list: how many are ticked, «شيل العلامات», and «ابعتلهم رسالة واتساب» (→ «رسالة للتجار» with them ticked)
  Widget _selBar(BuildContext context, List<Json> chosen) {
    final s = Sb.of(context);
    final k = chosen.length;
    return Material(
      color: s.card,
      elevation: 8,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
          child: Row(children: [
            Expanded(
              child: Text(k == 0 ? 'علّم على التجار اللي عايز تبعتلهم رسالة' : 'معلّم على ${tj(k)}',
                  style: TextStyle(fontWeight: k == 0 ? FontWeight.w400 : FontWeight.w700, color: k == 0 ? s.muted : s.ink, fontSize: k == 0 ? 13 : 14)),
            ),
            if (k > 0) TextButton(onPressed: () => setState(pick.clear), child: const Text('شيل العلامات')),
            const SizedBox(width: 4),
            FilledButton(
              onPressed: k == 0 ? null : () => context.push('/merchants/phones?ids=${chosen.map((m) => m.i('id')).join(',')}'),
              child: Text(k == 0 ? '✉️ ابعت رسالة' : '✉️ ابعتلهم (${fmt(k)})'),
            ),
          ]),
        ),
      ),
    );
  }

  /// «📡 مين مستخدم إيه»: a tile per channel with how many; a tap filters the list under it, and the line under the tiles
  /// sends them a message from Sellybot's number or copies their numbers
  Widget _uses(BuildContext context, List<Json> all) =>
      _group(context, all, '📡 مين مستخدم إيه', 'دوس على أي رقم يفلتر القايمة تحت على التجار دول، وتشوف أرقامهم وتبعتلهم رسالة.', _ch);

  /// «📱 الأبلكيشن»: the same tiles for the phone app, and the app's gift codes (AppGift.Counts) under them
  Widget _apps(BuildContext context, Json d, List<Json> all) {
    final g = d.m('appGift');
    return _group(context, all, '📱 الأبلكيشن',
        'كل تاجر دخل بحسابه من أبلكيشن الموبايل ولو مرة. اللي نزّله ومادخلش بحسابه مش بيبان هنا، وعدد التحميلات كله في Google Play Console و App Store Connect.', _app,
        note: d.has('appGift')
            ? '🎁 أكواد هدية الأبلكيشن: اتعمل ${fmt(g.i('made'))} كود، ${g.i('used') > 0 ? 'واتستخدم منهم ${fmt(g.i('used'))} في باقة' : 'ولسه مااتستخدمش ولا واحد في باقة'}${g.i('waiting') > 0 ? '، و${fmt(g.i('waiting'))} في طلب مستني' : ''}.'
            : null);
  }

  /// a card of tiles; the line under them (and its buttons) only in the card whose tile is on
  Widget _group(BuildContext context, List<Json> all, String title, String sub, List<(String, String, String)> defs, {String? note}) {
    final s = Sb.of(context);
    final mine = defs.any((x) => x.$1 == ch);
    final c = defs.firstWhere((x) => x.$1 == ch, orElse: () => defs.first);
    final them = all.where((m) => _chOf(m, ch)).toList();
    final ph = them.where((m) => m.s('phone').isNotEmpty).toList();
    final can = them.where(canSend).toList();
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
        const SizedBox(height: 2),
        Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5)),
        const SizedBox(height: 10),
        Wrap(spacing: 8, runSpacing: 8, children: [
          for (final x in defs)
            InkWell(
              borderRadius: BorderRadius.circular(12),
              onTap: () => setState(() => ch = x.$1),
              child: Container(
                padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7),
                decoration: BoxDecoration(
                  color: ch == x.$1 ? s.brand.withValues(alpha: .12) : s.soft,
                  borderRadius: BorderRadius.circular(12),
                  border: Border.all(color: ch == x.$1 ? s.brand : s.line),
                ),
                child: Column(mainAxisSize: MainAxisSize.min, children: [
                  Text(fmt(all.where((m) => _chOf(m, x.$1)).length), style: TextStyle(fontWeight: FontWeight.w800, fontSize: 16, color: ch == x.$1 ? s.brand : s.ink)),
                  Text('${x.$2} ${x.$3}', style: TextStyle(fontSize: 11.5, color: s.muted)),
                ]),
              ),
            ),
        ]),
        if (note != null) ...[
          const SizedBox(height: 10),
          Text(note, key: const ValueKey('ma-app-gift'), style: TextStyle(color: s.muted, fontSize: 12.5)),
        ],
        if (mine) ...[
          const SizedBox(height: 10),
          Text('${c.$2} ${c.$3}: ${tj(them.length)}${ph.length < them.length ? '، منهم ${fmt(ph.length)} بأرقامهم' : ''}. القايمة تحت بقت فيهم بس.',
              style: TextStyle(color: s.muted, fontSize: 12.5)),
        ],
        if (mine && (can.isNotEmpty || ph.isNotEmpty)) ...[
          const SizedBox(height: 8),
          Wrap(spacing: 8, runSpacing: 8, children: [
            if (can.isNotEmpty)
              FilledButton(onPressed: () => context.push('/merchants/phones?ids=${can.map((m) => m.i('id')).join(',')}'), child: Text('✉️ ابعتلهم رسالة (${fmt(can.length)})')),
            if (ph.isNotEmpty)
              OutlinedButton(
                onPressed: () => copyText(context, ph.map((m) => '+${m.s('phone')} - ${m.s('name')}').join('\n'), 'اتنسخ ${fmt(ph.length)} رقم ✓'),
                child: const Text('📋 انسخ أرقامهم'),
              ),
          ]),
        ],
      ]),
    );
  }

  Widget _card(BuildContext context, Json m) {
    final s = Sb.of(context);
    final idle = idleDays(m);
    Widget chip(bool on, String t) => Opacity(opacity: on ? 1 : .45, child: Pill(t, color: on ? s.ok : null));
    final id = m.i('id'), ok = canSend(m);
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          SizedBox(
            width: 32,
            height: 28,
            child: Checkbox(
              value: ok && pick.contains(id),
              visualDensity: VisualDensity.compact,
              onChanged: ok ? (v) => setState(() => v == true ? pick.add(id) : pick.remove(id)) : null,
            ),
          ),
          const SizedBox(width: 4),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(m.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
              Text('${m.s('slug')} · اتسجل ${date(m.s('created'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ),
          planPill(context, m),
        ]),
        const SizedBox(height: 10),
        InfoRow('آخر ظهور',
            child: Wrap(spacing: 6, runSpacing: 4, alignment: WrapAlignment.end, children: [
              if (m.s('lastAt').isEmpty) Pill('مادخلش', color: s.err) else Text(ago(m.s('lastAt')), style: const TextStyle(fontWeight: FontWeight.w600)),
              if (idle >= 3 && idle < 9999) Pill('${fmt(idle)} يوم', color: s.warn),
              if (neverBack(m)) Pill('👻 مارجعش', color: s.err),
            ])),
        if (whereText(m).isNotEmpty) InfoRow('من', value: whereText(m)),
        InfoRow('أيام النشاط', value: '${fmt(m.i('d7'))} من ٧ · ${fmt(m.i('d30'))} من ٣٠'),
        if (m.i('web30') + m.i('app30') + m.i('desk30') > 0)
          InfoRow('آخر ٣٠ يوم', value: '🌐 ${fmt(m.i('web30'))} · 📱 ${fmt(m.i('app30'))}${m.i('desk30') > 0 ? ' · 🖥️ ${fmt(m.i('desk30'))}' : ''}'),
        InfoRow('آخر تسجيل دخول', value: m.s('loginAt').isEmpty ? '—' : '${ago(m.s('loginAt'))}${m.s('loginVia').isEmpty ? '' : ' · ${via[m.s('loginVia')] ?? ''}'}'),
        const SizedBox(height: 8),
        Wrap(spacing: 6, runSpacing: 6, children: [
          chip(m.i('items') > 0, '📚 داتا${m.i('items') > 0 ? ' ${fmt(m.i('items'))}' : ''}'),
          chip(m.s('waNumber').isNotEmpty, '💬 واتساب${m.s('waNumber').isNotEmpty ? ' ${phoneText(m.s('waNumber'))}' : ''}${m.i('waLines') > 0 ? ' +${fmt(m.i('waLines'))} رقم' : ''}'),
          if (m.s('waSvc').isNotEmpty) Pill(m.s('waSvc') == 'paid' ? '💎 مشترك واتساب' : '🎁 واتساب ببلاش', color: m.s('waSvc') == 'paid' ? s.ok : s.warn),
          chip(m.s('fb').isNotEmpty, '📘 ماسنجر${m.s('fb').isNotEmpty ? ' · ${m.s('fb')}' : ''}'),
          chip(m.s('ig').isNotEmpty, '📸 إنستجرام${m.s('ig').isNotEmpty ? ' · ${m.s('ig')}' : ''}'),
          if (m.s('tg').isNotEmpty) chip(true, '✈️ تيليجرام'),
          chip(m.s('shop') == 'live', '🛍️ متجره شغال'),
          chip(m.i('orders') > 0, '🧾 ${fmt(m.i('orders'))} أوردر'),
          chip(m.i('messages') > 0, '✉️ ${fmt(m.i('messages'))} رسالة الشهر ده'),
          chip(m.i('requests') > 0, '📥 ${fmt(m.i('requests'))} طلب باقة${m.s('lastRequest') == 'pending' ? ' (مستني)' : ''}'),
        ]),
        if (m.s('welcomeNote').isNotEmpty) ...[
          const SizedBox(height: 8),
          Text('👋 رسالة الترحيب ماوصلتش: ${m.s('welcomeNote')}', style: TextStyle(color: s.muted, fontSize: 12.5)),
        ],
        const SizedBox(height: 10),
        Row(children: [
          if (m.s('phone').isNotEmpty)
            Expanded(child: OutlinedButton(onPressed: () => openWhatsApp(context, m.s('phone'), 'أهلًا، معاك فريق Sellybot 👋'), child: const Text('💬 واتساب'))),
          if (m.s('phone').isNotEmpty) const SizedBox(width: 8),
          if (canSend(m))
            Expanded(child: OutlinedButton(onPressed: () => context.push('/merchants/phones?ids=${m.i('id')}'), child: const Text('✉️ رسالة')))
          else if (m.b('optOut'))
            Pill('بعت «وقف»', color: s.err),
        ]),
      ]),
    );
  }
}
