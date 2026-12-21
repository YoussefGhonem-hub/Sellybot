// «🎯 من الإعلان للاشتراك» (CRO, the user 2026-12-03): the alerts first (what's wrong, why, what to do, a WhatsApp message to the
// stores it's about, or the screen that fixes it), then the numbers: the steps from a visit to a paid plan, where sign-ups came from,
// trials ending in 3 days, day by day, the sign-up form's errors, fast or slow. GET superadmin.ashx?action=funnel&days=7|14|30.
// The alerts, the trials ending, the days and the errors come whole and are shown 10 a page here (the paging sweep, 2026-12-13);
// another period starts them all at page 1, and «ابعتلهم كلهم» still messages every trial ending, not just the page.
// The web's twin: deploy/site/admin-funnel.js; the server: deploy/src/RiwaqChat/Funnel.cs (Json(), Alerts()). The home's red card
// (home_screen.dart) reads the same call with &brief=1.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../shops/page_top.dart';
import '../wa/widgets.dart' show PageNav;

/// the server writes its numbers in Latin digits («13.3%», «12 ساعة»); the admin reads Arabic ones everywhere else
String croAr(String s) => arDigits(s.replaceAll(RegExp(r'(?<=\d)\.(?=\d)'), '٫')).replaceAll('%', '٪');

/// the store ids an alert is about (its «ابعتلهم رسالة واتساب»)
List<int> croIds(Json a) => a.l('ids').map((e) => e is num ? e.toInt() : int.tryParse('$e')).whereType<int>().toList();

const _src = {
  'fb': ('📣', 'من إعلانات فيسبوك وإنستجرام', 'سجّلوا من الموقع وجايين من فيسبوك أو إنستجرام (إعلان أو بوست)'),
  'web': ('🌐', 'من الموقع (مش من فيسبوك)', 'جوجل، أو كتبوا العنوان، أو لينك من مكان تاني'),
  'other': ('📱', 'من الأبلكيشن أو الواتساب', 'أو اتسجلوا قبل ما نبدأ نعرف المصدر (٣٠ نوفمبر بالليل)'),
};
const _lvIcon = {'red': '🔴', 'amber': '🟠', 'green': '✅', 'info': 'ℹ️'};

class FunnelScreen extends StatefulWidget {
  const FunnelScreen({super.key});
  @override
  State<FunnelScreen> createState() => _FunnelScreenState();
}

class _FunnelScreenState extends State<FunnelScreen> {
  var key = GlobalKey<LoadViewState<Json>>();
  int days = 14;
  // the page of each list (10 a page), and each list's top for a page turn
  int alPg = 1, endPg = 1, dayPg = 1, errPg = 1;
  final alTop = GlobalKey(), endTop = GlobalKey(), dayTop = GlobalKey(), errTop = GlobalKey();

  /// the pager under a list of [n] rows, only when there's more than one page; [go] sets the page, then the list's top shows
  Widget _pager(int page, int n, String Function(int) say, void Function(int) go, GlobalKey top) => n <= 10
      ? const SizedBox.shrink()
      : Padding(
          padding: const EdgeInsets.only(top: 8),
          child: PageNav(
            page: page.clamp(1, pagesOf(n)),
            pages: pagesOf(n),
            total: n,
            say: say,
            onGo: (p) {
              setState(() => go(p));
              pageTop(top);
            },
          ),
        );

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'من الإعلان للاشتراك',
      actions: [IconButton(tooltip: 'حدّث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
      body: LoadView<Json>(
        key: key,
        load: () => Api.I.sa('funnel', q: {'days': '$days'}),
        builder: (context, d, reload) => _body(context, d),
      ),
    );
  }

  Color _lv(Sb s, String level) => switch (level) {
    'red' => s.err,
    'amber' => s.warn,
    'green' => s.ok,
    _ => s.info,
  };

  String _pctTxt(num a, num b) => b > 0 ? '${fmt((1000 * a / b).round() / 10)}٪' : '—';

  String _trend(num now, num before) {
    if (before == 0) return '';
    final ch = (100 * (now - before) / before).round();
    return ' · ${ch >= 0 ? '▲ ' : '▼ '}${fmt(ch.abs())}٪ عن اللي قبلها';
  }

  Widget _body(BuildContext context, Json d) {
    final s = Sb.of(context);
    final t = d.m('totals'), p = d.m('prev'), v = d.m('visits');
    final since = d.m('since').s('visits');
    return Items([
      // the period, like the web's seg: a new period loads again from the start
      Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Wrap(
            spacing: 8,
            runSpacing: 8,
            children: [
              for (final k in const [7, 14, 30])
                ChoiceChip(
                  key: ValueKey('crDays$k'),
                  selected: k == days,
                  showCheckmark: false,
                  onSelected: (_) {
                    if (k == days) return;
                    setState(() {
                      days = k;
                      alPg = endPg = dayPg = errPg = 1;
                      key = GlobalKey<LoadViewState<Json>>();
                    });
                  },
                  label: Text(
                    'آخر ${fmt(k)} يوم',
                    style: TextStyle(fontWeight: k == days ? FontWeight.w700 : FontWeight.w500, color: k == days ? s.brand : s.ink),
                  ),
                ),
            ],
          ),
          const SizedBox(height: 6),
          Text('من ${date('${d.s('from')}T12:00:00Z')} لحد النهارده · مقارنة بالـ ${fmt(d.i('days'))} يوم اللي قبلهم', style: TextStyle(color: s.muted, fontSize: 12.5)),
        ],
      ),
      Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const Text('🚨 التنبيهات', style: TextStyle(fontSize: 17, fontWeight: FontWeight.w700)),
          const SizedBox(height: 2),
          Text('بتتحسب لوحدها من الأرقام كل ما تفتح الصفحة. اللي بالأحمر محتاج تتصرف فيه النهارده.', style: TextStyle(color: s.muted, fontSize: 13)),
        ],
      ),
      // the alerts, 10 a page (in the server's order)
      if (d.ls('alerts').isNotEmpty)
        Column(
        key: alTop,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          for (final (i, a) in pageOf(d.ls('alerts'), alPg).indexed) ...[if (i > 0) const SizedBox(height: 12), _alert(context, a)],
          _pager(alPg, d.ls('alerts').length, (k) => '${fmt(k)} تنبيه', (p) => alPg = p, alTop),
        ],
      ),
      _TileGrid(key: const ValueKey('crKpis'), [
        // «صفحة الإعلان» = go.html (/go), the ads' own landing page
        _Tile(icon: '👀', label: 'زيارات', value: fmt(v.i('total')), sub: 'منهم ${fmt(v.i('ad'))} من الإعلانات · ${fmt(v.i('go'))} على صفحة الإعلان${_trend(v.i('total'), v.i('prev'))}'),
        _Tile(icon: '🙋', label: 'سجّلوا', value: fmt(t.i('signups')), sub: '${fmt(t.i('fb'))} من فيسبوك/إنستجرام${_trend(t.i('signups'), p.i('signups'))}', color: s.brand),
        _Tile(icon: '🎁', label: 'بدأوا المجانية', value: fmt(t.i('trial')), sub: '${_pctTxt(t.i('trial'), t.i('signups'))} من اللي سجّلوا'),
        _Tile(icon: '📚', label: 'ضافوا داتا', value: fmt(t.i('data')), sub: '${_pctTxt(t.i('data'), t.i('trial'))} من اللي بدأوا'),
        _Tile(icon: '🔗', label: 'ربطوا قناة', value: fmt(t.i('linked')), sub: 'واتساب ${fmt(t.i('wa'))} · ماسنجر ${fmt(t.i('fbLinked'))} · إنستجرام ${fmt(t.i('ig'))} · تيليجرام ${fmt(t.i('tg'))}'),
        _Tile(icon: '💎', label: 'دفعوا', value: fmt(t.i('paid')), sub: '${fmt(t.i('asked'))} طلبوا باقة · ${money(t.n('paidEgp'))}'),
      ]),
      _card('🪜 الخطوات من أول زيارة لحد الدفع', sub: 'كل خطوة جنبها نسبتها من الخطوة اللي قبلها. أقصر عمود هو المكان اللي الناس بتقع فيه.', [
        _steps(context, d.ls('steps')),
        if (since.isNotEmpty) ...[const SizedBox(height: 10), Text('👀 الزيارات وفتح الفورم بيتسجلوا من ${date(since)}. قبلها الأرقام دي صفر. من 21 ديسمبر كل زائر بيتحسب مرة واحدة في اليوم، والروبوتات (زي روبوت فيسبوك) مش بتتحسب، فالأرقام من اليوم ده أقل من اللي قبلها.', style: TextStyle(color: s.muted, fontSize: 12.5))],
      ]),
      _card('📍 جايين منين', [_sources(context, d.ls('sources'))]),
      KeyedSubtree(key: endTop, child: _card('⏳ تجارب بتخلص خلال ٣ أيام', [_ending(context, d.ls('ending'))])),
      KeyedSubtree(key: dayTop, child: _card('📅 يوم بيوم', [_daily(context, d.ls('daily'))])),
      KeyedSubtree(key: errTop, child: _card('📝 أخطاء فورم التسجيل', [_errors(context, d.ls('errors'))])),
      _card('⏱️ بسرعة ولا ببطء؟', [_timing(context, d)]),
    ]);
  }

  Widget _card(String title, List<Widget> children, {String? sub}) {
    return Builder(
      builder: (context) {
        final s = Sb.of(context);
        return CardBox(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
              if (sub != null) ...[const SizedBox(height: 2), Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5))],
              const SizedBox(height: 10),
              ...children,
            ],
          ),
        );
      },
    );
  }

  // ---------- 🚨 an alert: the level's colour on its side, what, how much · the target, «ليه؟», «تعمل إيه؟», the actions ----------
  Widget _alert(BuildContext context, Json a) {
    final s = Sb.of(context);
    final c = _lv(s, a.s('level'));
    final ic = _lvIcon[a.s('level')] ?? 'ℹ️';
    final title = croAr(a.s('title'));
    final value = croAr(a.s('value')), target = croAr(a.s('target'));
    final why = a.ss('why'), fix = a.ss('fix');
    final ids = croIds(a);
    final go = a.s('go');
    Widget list(String label, List<String> items) => Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SizedBox(height: 8),
        Text(
          label,
          style: TextStyle(fontSize: 12.5, fontWeight: FontWeight.w700, color: s.muted),
        ),
        for (final w in items)
          Padding(
            padding: const EdgeInsets.only(top: 3),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Padding(
                  padding: const EdgeInsetsDirectional.only(end: 6),
                  child: Text('•', style: TextStyle(color: c, fontSize: 14, height: 1.6)),
                ),
                Expanded(child: Text(croAr(w), style: const TextStyle(fontSize: 13.5, height: 1.6))),
              ],
            ),
          ),
      ],
    );
    final small = FilledButton.styleFrom(
      minimumSize: const Size(0, 40),
      padding: const EdgeInsets.symmetric(horizontal: 14),
      textStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w600, fontSize: 14),
    );
    final actions = <Widget>[
      if (go == 'message' && ids.isNotEmpty)
        FilledButton(
          key: ValueKey('crMsg-${a.s('key')}'),
          style: small,
          onPressed: () => context.push('/merchants/phones?ids=${ids.join(',')}${a.s('idea').isEmpty ? '' : '&idea=${a.s('idea')}'}'),
          child: Text('✉️ ابعتلهم رسالة واتساب (${fmt(ids.length)})'),
        ),
      if (go == 'reqs') FilledButton(style: small, onPressed: () => context.go('/inbox?tab=requests'), child: const Text('📥 افتح طلبات الاشتراك')),
      if (go == 'meta') FilledButton(style: small, onPressed: () => context.push('/meta'), child: const Text('📨 افتح مسنجر وإنستجرام')),
    ];
    return Material(
      key: ValueKey('crAlert-${a.s('key')}'),
      color: s.card,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(16),
        side: BorderSide(color: s.line),
      ),
      clipBehavior: Clip.antiAlias,
      child: Container(
        decoration: BoxDecoration(
          border: BorderDirectional(start: BorderSide(color: c, width: 5)),
        ),
        padding: const EdgeInsetsDirectional.fromSTEB(12, 12, 14, 14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            // the server's titles start with their own emoji; a green or info one already is the level's
            Text(title.startsWith(ic) ? title : '$ic $title', style: const TextStyle(fontSize: 15.5, fontWeight: FontWeight.w700, height: 1.5)),
            if (value.isNotEmpty || target.isNotEmpty)
              Padding(
                padding: const EdgeInsets.only(top: 2),
                child: Text([value, target].where((x) => x.isNotEmpty).join(' · '), style: TextStyle(color: s.muted, fontSize: 13)),
              ),
            if (why.isNotEmpty) list('ليه؟', why),
            if (fix.isNotEmpty) list('تعمل إيه؟', fix),
            if (actions.isNotEmpty) ...[const SizedBox(height: 12), Wrap(spacing: 8, runSpacing: 8, children: actions)],
          ],
        ),
      ),
    );
  }

  // ---------- 🪜 the steps: a bar each, the number and its share of the step before ----------
  Widget _steps(BuildContext context, List<Json> steps) {
    final s = Sb.of(context);
    final max = steps.fold<int>(1, (m, x) => x.i('n') > m ? x.i('n') : m);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [for (final x in steps) _BarRow(label: x.s('label'), n: fmt(x.i('n')), note: x.has('pct') ? '(${fmt(x.n('pct'))}٪ من اللي قبلها)' : null, frac: x.i('n') / max, color: s.brand)],
    );
  }

  // ---------- 📍 where they came from: the web's table as a block per source ----------
  Widget _sources(BuildContext context, List<Json> list) {
    final s = Sb.of(context);
    Widget stat(String label, int a, int b) => Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 6),
      decoration: BoxDecoration(
        color: s.soft,
        borderRadius: BorderRadius.circular(10),
        border: Border.all(color: s.line),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(
            label,
            maxLines: 1,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(color: s.muted, fontSize: 11.5),
          ),
          Text.rich(
            TextSpan(
              children: [
                TextSpan(
                  text: fmt(a),
                  style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15),
                ),
                if (b > 0 && a != b)
                  TextSpan(
                    text: '  ${_pctTxt(a, b)}',
                    style: TextStyle(color: s.muted, fontSize: 11),
                  ),
              ],
            ),
          ),
        ],
      ),
    );
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        for (var i = 0; i < list.length; i++) ...[
          if (i > 0)
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 12),
              child: Divider(height: 1, color: s.line),
            ),
          Builder(
            builder: (context) {
              final x = list[i];
              final m = _src[x.s('key')] ?? ('', x.s('key'), '');
              final n = x.i('signups');
              return Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Text('${m.$1} ${m.$2}', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5)),
                  if (m.$3.isNotEmpty) Text(m.$3, style: TextStyle(color: s.muted, fontSize: 12)),
                  const SizedBox(height: 8),
                  LayoutBuilder(
                    builder: (context, box) {
                      final w = (box.maxWidth - 2 * 8) / 3;
                      return Wrap(
                        spacing: 8,
                        runSpacing: 8,
                        children: [
                          for (final c in [
                            stat('سجّلوا', n, 0),
                            stat('المجانية', x.i('trial'), n),
                            stat('داتا', x.i('data'), n),
                            stat('قناة', x.i('linked'), n),
                            stat('طلبوا باقة', x.i('asked'), n),
                            stat('دفعوا', x.i('paid'), n),
                          ])
                            SizedBox(width: w, child: c),
                        ],
                      );
                    },
                  ),
                ],
              );
            },
          ),
        ],
      ],
    );
  }

  // ---------- ⏳ trials ending in 3 days: what each one has, and one message to all of them ----------
  Widget _ending(BuildContext context, List<Json> list) {
    final s = Sb.of(context);
    if (list.isEmpty) return Text('مفيش تجارب بتخلص خلال ٣ أيام.', style: TextStyle(color: s.muted, fontSize: 13.5));
    Widget chip(bool ok, String t) => Pill(t, color: ok ? s.ok : s.err);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text('قبل ما الحساب يتقفل: اللي مش رابط قناة أو مفيش عنده داتا ماشافش المساعد بيشتغل.', style: TextStyle(color: s.muted, fontSize: 12.5)),
        for (final x in pageOf(list, endPg)) ...[
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 10),
            child: Divider(height: 1, color: s.line),
          ),
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5)),
                    Text(
                      x.s('slug'),
                      textDirection: TextDirection.ltr,
                      style: TextStyle(color: s.muted, fontSize: 12),
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 8),
              Text('بتخلص ${date(x.s('ends'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
            ],
          ),
          const SizedBox(height: 6),
          Wrap(
            spacing: 6,
            runSpacing: 6,
            children: [
              chip(x.b('data'), x.b('data') ? '📚 فيه داتا' : '📚 مفيش داتا'),
              chip(x.b('linked'), x.b('linked') ? '🔗 رابط قناة' : '🔗 مش رابط'),
              if (x.b('answered')) chip(true, '💬 المساعد رد'),
            ],
          ),
        ],
        _pager(endPg, list.length, (k) => '${fmt(k)} تجربة', (p) => endPg = p, endTop),
        const SizedBox(height: 14),
        // every trial ending, not just this page
        FilledButton(
          key: const ValueKey('crEndMsg'),
          onPressed: () => context.push('/merchants/phones?ids=${list.map((x) => x.i('id')).join(',')}'),
          child: Text('✉️ ابعتلهم كلهم رسالة واتساب (${fmt(list.length)})'),
        ),
      ],
    );
  }

  // ---------- 📅 day by day: the web's table; the day stays on the side while the numbers slide sideways on a phone ----------
  Widget _daily(BuildContext context, List<Json> list) {
    final s = Sb.of(context);
    final max = list.fold<int>(1, (m, x) => x.i('signups') > m ? x.i('signups') : m);
    final all = list.reversed.toList();
    // 10 days a page: the day column and the sliding numbers take the same rows, so they stay on the same lines
    final rows = pageOf(all, dayPg);
    String day(String ymd) {
      final p = DateTime.tryParse(ymd);
      return p == null ? ymd : arDigits('${p.day} ${months[p.month - 1]}');
    }

    const heads = ['زيارات', 'فتحوا الفورم', 'سجّلوا', '📣 فيسبوك', '🌐 موقع', '📱 تاني', 'المجانية', 'داتا', 'قناة', 'طلبوا', 'دفعوا'];
    const headH = 36.0, rowH = 40.0;
    // every cell the same height, so the day column and the sliding part stay on the same lines
    Widget cell(Widget c, {double h = rowH}) => Container(
      height: h,
      padding: const EdgeInsets.symmetric(horizontal: 9),
      alignment: AlignmentDirectional.centerStart,
      decoration: BoxDecoration(
        border: Border(bottom: BorderSide(color: s.line)),
      ),
      child: c,
    );
    Widget head(String h) => cell(
      Text(
        h,
        style: TextStyle(color: s.muted, fontSize: 12, fontWeight: FontWeight.w700),
      ),
      h: headH,
    );
    Text num(int n, [bool bold = false]) => Text(
      fmt(n),
      style: TextStyle(fontSize: 13, fontWeight: bold ? FontWeight.w700 : FontWeight.w400, color: n == 0 ? s.muted : s.ink),
    );
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text('اسحب الجدول يمين وشمال تشوف باقي الأرقام', style: TextStyle(color: s.muted, fontSize: 12)),
        const SizedBox(height: 6),
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            IntrinsicWidth(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  head('اليوم'),
                  for (final x in rows) cell(Text(day(x.s('day')), style: const TextStyle(fontSize: 13, fontWeight: FontWeight.w600))),
                ],
              ),
            ),
            Container(width: 1, height: headH + rowH * rows.length, color: s.line),
            Expanded(
              child: SingleChildScrollView(
                scrollDirection: Axis.horizontal,
                child: Table(
                  defaultColumnWidth: const IntrinsicColumnWidth(),
                  children: [
                    TableRow(children: [for (final h in heads) head(h)]),
                    for (final x in rows)
                      TableRow(
                        children: [
                          cell(num(x.i('visits'))),
                          cell(num(x.i('form'))),
                          cell(
                            Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                num(x.i('signups'), true),
                                const SizedBox(width: 6),
                                Container(
                                  width: (40 * x.i('signups') / max).roundToDouble(),
                                  height: 8,
                                  decoration: BoxDecoration(color: s.brand, borderRadius: BorderRadius.circular(4)),
                                ),
                              ],
                            ),
                          ),
                          cell(num(x.i('fb'))),
                          cell(num(x.i('web'))),
                          cell(num(x.i('other'))),
                          cell(num(x.i('trial'))),
                          cell(num(x.i('data'))),
                          cell(num(x.i('linked'))),
                          cell(num(x.i('asked'))),
                          cell(num(x.i('paid'))),
                        ],
                      ),
                  ],
                ),
              ),
            ),
          ],
        ),
        _pager(dayPg, all.length, (k) => '${fmt(k)} يوم', (p) => dayPg = p, dayTop),
      ],
    );
  }

  // ---------- 📝 the sign-up form's errors ----------
  Widget _errors(BuildContext context, List<Json> list) {
    final s = Sb.of(context);
    if (list.isEmpty) return Text('مفيش أخطاء اتسجلت في الفترة دي (بتتسجل من يوم ما الصفحة دي اتعملت).', style: TextStyle(color: s.muted, fontSize: 13.5));
    final tot = list.fold<int>(0, (a, x) => a + x.i('n'));
    final top = list.first.i('n') > 0 ? list.first.i('n') : 1;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text('كل مرة الفورم رفض التسجيل، وسببها. كتير «الإيميل عنده حساب» = ناس نسيوا إنهم سجّلوا قبل كده.', style: TextStyle(color: s.muted, fontSize: 12.5)),
        const SizedBox(height: 8),
        // 10 a page; the bars stay measured against the biggest of the whole list
        for (final x in pageOf(list, errPg)) _BarRow(label: x.s('text'), n: fmt(x.i('n')), note: '(${_pctTxt(x.i('n'), tot)})', frac: x.i('n') / top, color: s.warn),
        _pager(errPg, list.length, (k) => '${fmt(k)} سبب', (p) => errPg = p, errTop),
      ],
    );
  }

  // ---------- ⏱️ fast or slow ----------
  Widget _timing(BuildContext context, Json d) {
    final tm = d.m('timing'), en = d.m('ended'), w = d.m('waits');
    Widget line(String ic, List<(String, bool)> parts) => Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Padding(
            padding: const EdgeInsetsDirectional.only(end: 8),
            child: Text(ic, style: const TextStyle(fontSize: 15)),
          ),
          Expanded(
            child: Text.rich(
              TextSpan(
                children: [
                  for (final (t, b) in parts)
                    TextSpan(
                      text: t,
                      style: b ? const TextStyle(fontWeight: FontWeight.w700) : null,
                    ),
                ],
              ),
              style: const TextStyle(fontSize: 13.5, height: 1.6),
            ),
          ),
        ],
      ),
    );
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        line('🎁', [('اختاروا «المجانية» في أول ٥ دقايق: ', false), (fmt(tm.i('trial5m')), true), (' · بعدها: ', false), (fmt(tm.i('trialLater')), true)]),
        line('📚', [('ضافوا داتا في أول ٢٤ ساعة: ', false), (fmt(tm.i('data24')), true), (' · بعدها: ', false), (fmt(tm.i('dataLater')), true)]),
        line('🔒', [
          ('تجارب خلصت في الفترة دي: ', false),
          (fmt(en.i('n')), true),
          (' · طلبوا باقة أو دفعوا: ', false),
          (fmt(en.i('asked')), true),
          (' · من غير داتا خالص: ', false),
          (fmt(en.i('noData')), true),
        ]),
        line('📥', [('طلبات اشتراك مستنية من أكتر من ١٢ ساعة: ', false), (fmt(w.i('plan')), true), if (w.i('plan') > 0) (' (أقدمها من ${fmt(w.i('planHours'))} ساعة)', false)]),
        line('📨', [('طلبات ربط ماسنجر مستنية من أكتر من ١٢ ساعة: ', false), (fmt(w.i('meta')), true)]),
      ],
    );
  }
}

/// the web's .cr-step on a phone: the label and the number on one line, the bar under them
class _BarRow extends StatelessWidget {
  final String label, n;
  final String? note;
  final double frac;
  final Color color;
  const _BarRow({required this.label, required this.n, required this.frac, required this.color, this.note});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 5),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(child: Text(label, style: const TextStyle(fontSize: 13.5, height: 1.45))),
              const SizedBox(width: 8),
              Text.rich(
                TextSpan(
                  children: [
                    TextSpan(
                      text: n,
                      style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14),
                    ),
                    if (note != null)
                      TextSpan(
                        text: ' $note',
                        style: TextStyle(color: s.muted, fontSize: 11.5),
                      ),
                  ],
                ),
              ),
            ],
          ),
          const SizedBox(height: 4),
          LayoutBuilder(
            builder: (context, box) {
              final w = (box.maxWidth * frac.clamp(0, 1)).clamp(2.0, box.maxWidth);
              return Container(
                height: 12,
                alignment: AlignmentDirectional.centerStart,
                decoration: BoxDecoration(
                  color: s.soft,
                  borderRadius: BorderRadius.circular(6),
                  border: Border.all(color: s.line, width: .5),
                ),
                child: Container(
                  width: w,
                  decoration: BoxDecoration(color: color, borderRadius: BorderRadius.circular(6)),
                ),
              );
            },
          ),
        ],
      ),
    );
  }
}

/// the kit's KpiGrid (2 a row on a phone, 3 or 4 wider), each row's tiles as tall as its tallest
class _TileGrid extends StatelessWidget {
  final List<Widget> children;
  const _TileGrid(this.children, {super.key});
  @override
  Widget build(BuildContext context) => LayoutBuilder(
    builder: (c, box) {
      final cols = box.maxWidth > 900
          ? 4
          : box.maxWidth > 560
          ? 3
          : 2;
      return Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          for (var i = 0; i < children.length; i += cols) ...[
            if (i > 0) const SizedBox(height: 10),
            IntrinsicHeight(
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  for (var j = i; j < i + cols; j++) ...[if (j > i) const SizedBox(width: 10), Expanded(child: j < children.length ? children[j] : const SizedBox.shrink())],
                ],
              ),
            ),
          ],
        ],
      );
    },
  );
}

/// a KPI tile like the kit's Kpi, with room for the web's longer lines under the value (the channels, the trend)
class _Tile extends StatelessWidget {
  final String label, value, sub, icon;
  final Color? color;
  const _Tile({required this.icon, required this.label, required this.value, required this.sub, this.color});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      padding: const EdgeInsets.all(12),
      border: color,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        mainAxisSize: MainAxisSize.min,
        children: [
          Row(
            children: [
              Text(icon, style: const TextStyle(fontSize: 16)),
              const SizedBox(width: 6),
              Expanded(
                child: Text(
                  label,
                  maxLines: 2,
                  overflow: TextOverflow.ellipsis,
                  style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.3),
                ),
              ),
            ],
          ),
          const SizedBox(height: 6),
          FittedBox(
            fit: BoxFit.scaleDown,
            alignment: AlignmentDirectional.centerStart,
            child: Text(
              value,
              style: TextStyle(fontSize: 21, fontWeight: FontWeight.w700, color: color ?? s.ink),
            ),
          ),
          Text(
            sub,
            maxLines: 4,
            overflow: TextOverflow.ellipsis,
            style: TextStyle(color: s.muted, fontSize: 12, height: 1.35),
          ),
        ],
      ),
    );
  }
}
