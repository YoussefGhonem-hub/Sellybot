// /m/reports: «التقارير» (desk.js V.report + rew.js «الكروت والنقط»), the web's page since 2026-12-03 (the user: «التابس… وفيها charts
// وتفاصيل أكتر»): a period (today, 7, 30, 90 days or from/to) and what it's compared with, then the parts as buttons two in a row (the web's
// side menu on a phone), each part its charts, then its table and its Excel. The analytics' colours and charts (stats/charts.dart): sales violet,
// orders orange, the two on one time line in two panels (never two scales on one chart).
//   GET ?a=report {from, to} → {sum, prev (the period before, as far into it as this one has gone), days: [[day, orders, sales, delivered]],
//       statuses, pays, hours [24], weekdays, custs {all, fresh, back, again, freshEgp, backEgp, top}, prods, cats, govs, srcs, funnel, find,
//       miss, carts}
//   GET ?a=report-xls {k, from, to} → an Excel file to the share sheet · GET ?a=rew-report {from, to}
import 'dart:math' as math;

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import '../stats/charts.dart' show Sx, TrendPanels, StateBar, HourBars, HBars, legend;
import '../stats/stats_view.dart' show dayName;
import 'common.dart';
import 'paged_rows.dart';

const _parts = [
  ('sum', '📋', 'الملخص'),
  ('prods', '📦', 'المنتجات'),
  ('cats', '🗂️', 'الأقسام'),
  ('custs', '👥', 'العملاء'),
  ('govs', '📍', 'المحافظات'),
  ('srcs', '🧭', 'جايين منين'),
  ('time', '⏰', 'أوقات البيع'),
  ('fun', '🛤️', 'رحلة الشراء'),
  ('find', '🔎', 'دوّروا على إيه'),
];

String _ordN(num n) => plural(n.toInt(), 'أوردر واحد', 'أوردرين', 'أوردرات', 'أوردر');
String _pieces(num n) => plural(n.toInt(), 'قطعة واحدة', 'قطعتين', 'قطع', 'قطعة');
String _hourName(int h) =>
    'الساعة ${fmt(h % 12 == 0 ? 12 : h % 12)} ${h < 3 ? 'بالليل' : h < 6 ? 'الفجر' : h < 12 ? 'الصبح' : h < 15 ? 'الضهر' : h < 18 ? 'العصر' : h < 20 ? 'المغرب' : 'بالليل'}';

class ReportsScreen extends StatefulWidget {
  /// the part to open (/m/reports?p=srcs from «قياس الإعلانات»), «الملخص» when empty or unknown
  final String part;
  const ReportsScreen({super.key, this.part = ''});
  @override
  State<ReportsScreen> createState() => _ReportsScreenState();
}

class _ReportsScreenState extends State<ReportsScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  String rk = '30', from = '', to = '';
  late String rt = _parts.any((p) => p.$1 == widget.part) ? widget.part : 'sum';
  Json? rew;

  ({String from, String to}) range() {
    if (rk == 'x') return (from: from, to: to);
    final t = DateTime.now();
    return (from: isoDay(t.subtract(Duration(days: int.parse(rk) - 1))), to: isoDay(t));
  }

  Future<Json> load() async {
    await ShopState.I.ensure();
    final r = range();
    final q = {'from': r.from, 'to': r.to};
    final rep = await shopGet('report', q);
    rew = null;
    shopGet('rew-report', q).then((v) {
      if (mounted) setState(() => rew = v);
    }).catchError((Object _) {});
    return rep;
  }

  void again() => key.currentState?.reload();

  Future<void> xls(String k) {
    final r = range();
    return shareDownload(context, Api.I.bytes('shop.ashx', q: {'a': 'report-xls', 'k': k, 'from': r.from, 'to': r.to}));
  }

  Widget _xlsBtn(String k) => TextButton.icon(onPressed: () => xls(k), icon: const Icon(Icons.table_view_outlined, size: 18), label: const Text('Excel'));

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'لوحة الإحصائيات',
        body: LoadView<Json>(key: key, load: load, builder: (context, rp, reload) => Items(_items(context, rp))),
      );

  String pctOf2(num a, num b) => b > 0 ? '${fmt((a / b * 1000).round() / 10, 1)}%' : '—';
  double _n(List l, int i) => i < l.length && l[i] is num ? (l[i] as num).toDouble() : 0;

  // ---------------- the period, what it's compared with, the parts ----------------
  int _span(Json rp) {
    final a = DateTime.tryParse(rp.s('from')), b = DateTime.tryParse(rp.s('to'));
    return a == null || b == null ? 1 : b.difference(a).inDays + 1;
  }

  bool _cmp(Json rp) => rp.m('prev').i('orders') > 0;
  String _cmpWord(Json rp) {
    final n = _span(rp);
    return rk == '1' ? 'امبارح لحد نفس الساعة' : n == 2 ? 'اليومين اللي قبلهم' : 'الـ${plural(n, 'يوم واحد', 'يومين', 'أيام', 'يوم')} اللي قبلهم';
  }

  List<Widget> _items(BuildContext context, Json rp) {
    return [
      _head(context, rp),
      _tabs(context),
      ...switch (rt) {
        'prods' => _prods(context, rp),
        'cats' => _cats(context, rp),
        'custs' => _custs(context, rp),
        'govs' => _govs(context, rp),
        'srcs' => _srcs(context, rp),
        'time' => _time(context, rp),
        'fun' => _fun(context, rp),
        'find' => _find(context, rp),
        _ => _sum(context, rp),
      },
    ];
  }

  Widget _head(BuildContext context, Json rp) => CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const Text('📊 لوحة الإحصائيات', style: TextStyle(fontSize: 17, fontWeight: FontWeight.w800)),
          const SizedBox(height: 2),
          Hint('أرقام «متجري» من ${dayWords(rp.s('from'))} لحد ${dayWords(rp.s('to'))}${_cmp(rp) ? '، ومقارنة بـ${_cmpWord(rp)}' : ''}.'),
          const SizedBox(height: 10),
          Seg<String>(
            items: const [('1', 'النهارده'), ('7', '7 أيام'), ('30', '30 يوم'), ('90', '90 يوم'), ('x', 'فترة')],
            value: rk,
            onChanged: (v) {
              setState(() {
                if (v == 'x' && from.isEmpty) {
                  final t = DateTime.now();
                  from = isoDay(t.subtract(const Duration(days: 29)));
                  to = isoDay(t);
                }
                rk = v;
              });
              again();
            },
          ),
          if (rk == 'x') ...[
            const SizedBox(height: 10),
            Row(children: [
              Expanded(child: _day(context, 'من', from, (v) => from = v)),
              const SizedBox(width: 10),
              Expanded(child: _day(context, 'لحد', to, (v) => to = v)),
            ]),
          ],
        ]),
      );

  /// the parts: two in a row (three on a tablet), the open one filled orange like the web's side menu
  Widget _tabs(BuildContext context) {
    final s = Sb.of(context);
    return LayoutBuilder(builder: (c, box) {
      final cols = box.maxWidth > 700 ? 3 : 2;
      final w = (box.maxWidth - (cols - 1) * 8) / cols;
      final lone = _parts.length % cols == 1;
      return Wrap(spacing: 8, runSpacing: 8, children: [
        for (final p in _parts)
          SizedBox(
            width: lone && p == _parts.last ? box.maxWidth : w,
            child: Semantics(
              button: true,
              selected: rt == p.$1,
              child: Material(
                color: rt == p.$1 ? s.brand : s.card,
                borderRadius: BorderRadius.circular(13),
                child: InkWell(
                  key: ValueKey('rp-${p.$1}'),
                  borderRadius: BorderRadius.circular(13),
                  onTap: () => setState(() => rt = p.$1),
                  child: Container(
                    padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 9),
                    decoration: BoxDecoration(borderRadius: BorderRadius.circular(13), border: Border.all(color: rt == p.$1 ? s.brand : s.line)),
                    child: Row(mainAxisAlignment: lone && p == _parts.last ? MainAxisAlignment.center : MainAxisAlignment.start, children: [
                      Container(
                        width: 28,
                        height: 28,
                        alignment: Alignment.center,
                        decoration: BoxDecoration(color: rt == p.$1 ? Colors.white.withValues(alpha: .2) : s.soft, borderRadius: BorderRadius.circular(9)),
                        child: Text(p.$2, style: const TextStyle(fontSize: 14)),
                      ),
                      const SizedBox(width: 8),
                      Flexible(child: Text(p.$3, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5, color: rt == p.$1 ? Colors.white : s.ink))),
                    ]),
                  ),
                ),
              ),
            ),
          ),
      ]);
    });
  }

  Widget _day(BuildContext context, String label, String v, void Function(String) set) => InkWell(
        onTap: () async {
          final d = await pickDay(context, v, last: DateTime.now());
          if (d != null) {
            setState(() => set(d));
            if (from.isNotEmpty && to.isNotEmpty) again();
          }
        },
        child: InputDecorator(decoration: InputDecoration(labelText: label, suffixIcon: const Icon(Icons.event_rounded)), child: Text(v.isEmpty ? '—' : dayWords(v))),
      );

  // ---------------- the pieces ----------------
  /// ▲ 12٪ green / ▼ 8٪ red against the period before ([bad]: lower is better); nothing when there's nothing to compare
  Widget? _chg(BuildContext context, Json rp, num now, num was, {bool bad = false}) {
    if (!_cmp(rp) || was <= 0) return null;
    final s = Sb.of(context);
    final v = (now - was) / was * 100, a = v.abs();
    Widget chip(Color fg, Color bg, String t) => Container(
          padding: const EdgeInsets.symmetric(horizontal: 7, vertical: 1),
          decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(999)),
          child: Text(t, style: TextStyle(color: fg, fontSize: 11.5, fontWeight: FontWeight.w700, height: 1.5)),
        );
    if (a < .5) return chip(s.muted, s.soft, 'زي ما هو');
    final up = v > 0, c = (bad ? !up : up) ? s.ok : s.err;
    return chip(c, c.withValues(alpha: .13), '${up ? '▲' : '▼'} ${a >= 10 ? fmt(a.round()) : fmt((a * 10).round() / 10, 1)}%');
  }

  Widget _tile(BuildContext context, String t, String v, {Widget? chg, String? sub}) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.fromLTRB(12, 10, 12, 10),
      decoration: BoxDecoration(color: s.soft, border: Border.all(color: s.line), borderRadius: BorderRadius.circular(14)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
        Text(t, maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5)),
        const SizedBox(height: 3),
        FittedBox(fit: BoxFit.scaleDown, alignment: AlignmentDirectional.centerStart, child: Text(v, style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w700))),
        if (chg != null || sub != null) ...[
          const SizedBox(height: 3),
          Wrap(spacing: 6, runSpacing: 3, crossAxisAlignment: WrapCrossAlignment.center, children: [
            ?chg,
            if (sub != null) Text(sub, style: TextStyle(color: s.muted, fontSize: 11.5, height: 1.35)),
          ]),
        ],
      ]),
    );
  }

  /// tiles two in a row, each row as tall as its tallest
  Widget _grid(List<Widget> tiles) => Column(children: [
        for (var i = 0; i < tiles.length; i += 2) ...[
          if (i > 0) const SizedBox(height: 10),
          IntrinsicHeight(
            child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Expanded(child: tiles[i]),
              const SizedBox(width: 10),
              Expanded(child: i + 1 < tiles.length ? tiles[i + 1] : const SizedBox()),
            ]),
          ),
        ],
      ]);

  Widget _say(BuildContext context, List<InlineSpan> spans) => Text.rich(TextSpan(children: spans), style: TextStyle(fontSize: 15, height: 1.7, color: Sb.of(context).ink));
  TextSpan _b(String t) => TextSpan(text: t, style: const TextStyle(fontWeight: FontWeight.w800));
  Widget _sayCard(BuildContext context, List<InlineSpan> spans) => CardBox(child: _say(context, spans));
  Widget _none(BuildContext context, String t) => Text(t, style: TextStyle(color: Sb.of(context).muted));

  /// [day, orders, sales, delivered]: every day of the period (up to three months), a longer period by month
  bool _byMonth(Json rp) => _span(rp) > 92;
  List<List> _series(Json rp) {
    final days = [for (final d in rp.l('days').whereType<List>()) <Object>[d[0].toString(), _n(d, 1), _n(d, 2), _n(d, 3)]];
    final n = _span(rp);
    if (_byMonth(rp)) {
      final m = <String, List<Object>>{};
      for (final d in days) {
        final k = (d[0] as String).substring(0, 7), x = m.putIfAbsent(k, () => <Object>[k, 0.0, 0.0, 0.0]);
        for (var i = 1; i < 4; i++) {
          x[i] = (x[i] as double) + (d[i] as double);
        }
      }
      return m.values.toList();
    }
    if (n < 2) return days;
    final by = {for (final d in days) d[0] as String: d}, a = DateTime.parse('${rp.s('from')}T12:00:00Z');
    return [
      for (var i = 0; i < n; i++) by[isoDay(a.add(Duration(days: i)))] ?? <Object>[isoDay(a.add(Duration(days: i))), 0.0, 0.0, 0.0],
    ];
  }

  String _mon(String k, bool long) => '${months[(int.parse(k.substring(5)) - 1).clamp(0, 11)]} ${fmt(int.parse(long ? k.substring(0, 4) : k.substring(2, 4)))}';
  String _xName(String k) => k.length == 7 ? _mon(k, false) : dayName(k);
  String _xLong(String k) => k.length == 7 ? _mon(k, true) : dayWords(k);

  // ---------------- «الملخص» ----------------
  List<Widget> _sum(BuildContext context, Json rp) {
    final s = rp.m('sum'), p = rp.m('prev'), c = rp.m('custs'), carts = rp.m('carts'), x = Sx.of(context), sb = Sb.of(context);
    final avg = s.i('good') > 0 ? s.n('sales') / s.i('good') : 0.0, pavg = p.i('good') > 0 ? p.n('sales') / p.i('good') : 0.0;
    final rows = _series(rp), byM = _byMonth(rp);
    final say = <InlineSpan>[];
    if (s.i('orders') == 0) {
      say.add(const TextSpan(text: 'مفيش أوردرات في الفترة دي لسه.'));
    } else {
      say.addAll([const TextSpan(text: 'بعت بـ '), _b(money(s.n('sales'))), TextSpan(text: ' من ${_ordN(s.i('good'))}')]);
      if (_cmp(rp) && p.n('sales') > 0) {
        final v = ((s.n('sales') - p.n('sales')) / p.n('sales') * 100).round();
        say.addAll(v.abs() < 1 ? [TextSpan(text: '، زي ${_cmpWord(rp)} تقريبًا')] : [TextSpan(text: '، ${v > 0 ? 'أكتر' : 'أقل'} بـ '), _b('${fmt(v.abs())}%'), TextSpan(text: ' من ${_cmpWord(rp)}')]);
      }
      say.add(const TextSpan(text: '.'));
    }
    final hours = [for (final h in rp.l('hours')) (h as num).toInt()];
    final pays = rp.ls('pays');
    Widget mini(String v, String t) => Expanded(
          child: Container(
            padding: const EdgeInsets.fromLTRB(10, 8, 10, 8),
            decoration: BoxDecoration(color: sb.soft, border: Border.all(color: sb.line), borderRadius: BorderRadius.circular(12)),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(v, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
              Text(t, maxLines: 2, style: TextStyle(color: sb.muted, fontSize: 12)),
            ]),
          ),
        );
    return [
      CardBox(
        key: const ValueKey('rp-sum'),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          _say(context, say),
          const SizedBox(height: 12),
          _grid([
            _tile(context, '💰 المبيعات', money(s.n('sales')), chg: _chg(context, rp, s.n('sales'), p.n('sales')), sub: 'من غير الملغي والمرتجع'),
            _tile(context, '🧾 الأوردرات', fmt(s.i('orders')), chg: _chg(context, rp, s.i('orders'), p.i('orders')), sub: '${fmt(s.i('open'))} لسه شغالة'),
            _tile(context, '🧺 متوسط الأوردر', money(avg), chg: _chg(context, rp, avg, pavg)),
            _tile(context, '✅ اتسلّم فعلًا', money(s.n('gotEgp')), chg: _chg(context, rp, s.n('gotEgp'), p.n('gotEgp')), sub: _ordN(s.i('got'))),
            _tile(context, '💚 مكسبك من اللي اتسلّم', money(s.n('profit')),
                chg: _chg(context, rp, s.n('profit'), p.n('profit')),
                sub: s.n('noCost') > 0 ? 'من غير ${money(s.n('noCost'))} منتجاتها مالهاش سعر شرا' : 'بعد سعر الشرا ${money(s.n('cost'))}'),
            _tile(context, '👥 الزباين', fmt(s.i('custs')), chg: _chg(context, rp, s.i('custs'), p.i('custs')), sub: c.i('all') > 0 ? '${fmt(c.i('fresh'))} جداد · ${fmt(c.i('back'))} رجعوا' : null),
            _tile(context, '❌ ملغي', fmt(s.i('cancelled')), sub: '${pctOf2(s.i('cancelled'), s.i('orders'))} من الأوردرات'),
            _tile(context, '↩️ رجع', fmt(s.i('returned')), sub: s.n('refund') > 0 ? 'رجع للزباين ${money(s.n('refund'))}' : '${pctOf2(s.i('returned'), s.i('orders'))} من الأوردرات'),
          ]),
          const SizedBox(height: 10),
          Wrap(spacing: 16, runSpacing: 4, children: [
            Hint('🏷️ خصومات ${money(s.n('disc'))}'),
            Hint('🚚 شحن اتحصّل ${money(s.n('ship'))}'),
            if (_cmp(rp)) Hint('🔁 المقارنة بـ${_cmpWord(rp)}'),
          ]),
          const SizedBox(height: 6),
          const Hint('المكسب = تمن اللي اتسلّم − سعر الشرا. مش محسوب فيه الإعلانات ومصاريف الشحن اللي بتدفعها للشركة.'),
        ]),
      ),
      if (rew != null) ?_rew(context),
      if (rows.length >= 2)
        FormCard(
          key: const ValueKey('rp-trend'),
          title: '📈 المبيعات والأوردرات ${byM ? 'كل شهر' : 'كل يوم'}',
          trailing: _xlsBtn('days'),
          children: [
            legend([(x.v, 'المبيعات'), (x.o, 'الأوردرات')]),
            TrendPanels(
              rows: rows,
              labels: [for (final r in rows) _xName(r[0] as String)],
              cur: 'ج',
              months: byM,
              tip: (i) => [
                (null, _xLong(rows[i][0] as String)),
                (x.v, 'المبيعات: ${money(rows[i][2] as num)}'),
                (sb.ok, 'اتسلّم منها: ${money(rows[i][3] as num)}'),
                (x.o, _ordN(rows[i][1] as num)),
              ],
            ),
          ],
        )
      else
        FormCard(title: '⏰ الأوردرات بالساعة', sub: 'بتوقيت مصر.', children: [HourBars(hours: hours)]),
      FormCard(key: const ValueKey('rp-state'), title: '📋 حالة الأوردرات', children: [StateBar(parts: rp.ls('statuses'), orders: _ordN, money: money)]),
      FormCard(
        title: '💳 دفعوا إزاي',
        sub: 'من غير الملغي والمرتجع.',
        children: [pays.isEmpty ? _none(context, 'مفيش أوردرات في الفترة دي.') : HBars([for (final y in pays) (y.s('name'), y.n('n'), '${_ordN(y.i('n'))} · ${money(y.n('egp'))}', null)])],
      ),
      FormCard(title: '🛒 السلة المتروكة', sub: 'آخر 30 يوم، أيًا كانت الفترة اللي فوق.', children: [
        Row(children: [
          mini(fmt(carts.i('sent')), 'تذكير اتبعت'),
          const SizedBox(width: 8),
          mini(fmt(carts.i('recovered')), 'رجعوا اشتروا${carts.i('sent') > 0 ? ' · ${pctOf2(carts.i('recovered'), carts.i('sent'))}' : ''}'),
          const SizedBox(width: 8),
          mini(fmt(carts.i('waiting')), 'مستني ميعاده'),
        ]),
      ]),
    ];
  }

  /// «🎁 الكروت والنقط» (rew.js): only when one of them is on or has numbers
  Widget? _rew(BuildContext context) {
    final st = ShopState.I.settings;
    final on = ['gcard', 'points', 'refer'].any((k) => st.m(k).b('on'));
    final c = rew!.m('cards'), p = rew!.m('pts'), f = rew!.m('ref');
    if (!on && c.i('sold') == 0 && c.n('used') == 0 && p.i('given') == 0 && f.i('friends') == 0) return null;
    return FormCard(title: '🎁 الكروت والنقط', sub: 'برّه المبيعات: فلوس الكارت بتتحسب مرة واحدة لما يتباع، واللي اتدفع بيه في الطلبات مش فلوس جديدة.', children: [
      KpiGrid([
        Kpi(label: 'كروت اتباعت', value: fmt(c.i('sold')), sub: money(c.n('soldEgp'))),
        Kpi(label: 'اتدفع بالكروت في طلبات', value: money(c.n('used'))),
        if (c.n('hand') > 0) Kpi(label: 'كروت بإيدك', value: money(c.n('hand'))),
        Kpi(label: 'نقط اتدّت', value: fmt(p.i('given'))),
        Kpi(label: 'خصم بالنقط', value: money(p.n('off')), sub: '${fmt(p.i('used'))} نقطة'),
        Kpi(label: 'أصحاب طلبوا', value: fmt(f.i('friends')), sub: 'خصم ${money(f.n('off'))}'),
      ]),
    ]);
  }

  /// a part's full list as cards (name, then its numbers), with its Excel (every row); 10 cards a page (desk.js tbl, the user 2026-12-13)
  List<Widget> _table(BuildContext context, String title, String k, String? note, List<(String, List<String>)> rows) => [
        Row(children: [
          Expanded(child: Text(title, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700))),
          if (k.isNotEmpty) _xlsBtn(k),
        ]),
        if (note != null) Hint(note),
        if (rows.isEmpty)
          const EmptyState('مفيش أرقام في الفترة دي.', icon: '📊')
        else
          PagedRows<(String, List<String>)>(
            key: ValueKey('rt-$k-${rk == 'x' ? '$from-$to' : rk}'),   // another period starts on page 1
            items: rows,
            say: (n) => switch (k) {
              'cats' => plural(n, 'قسم واحد', 'قسمين', 'أقسام', 'قسم'),
              'govs' => plural(n, 'محافظة واحدة', 'محافظتين', 'محافظات', 'محافظة'),
              'srcs' => plural(n, 'مصدر واحد', 'مصدرين', 'مصادر', 'مصدر'),
              _ => plural(n, 'منتج واحد', 'منتجين', 'منتجات', 'منتج'),
            },
            row: (context, r) => CardBox(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                Text(r.$1, style: const TextStyle(fontWeight: FontWeight.w700)),
                const SizedBox(height: 4),
                Wrap(spacing: 12, runSpacing: 2, children: [for (final x in r.$2) Text(x, style: TextStyle(color: Sb.of(context).muted, fontSize: 13))]),
              ]),
            ),
          ),
      ];

  // ---------------- the other parts ----------------
  List<Widget> _prods(BuildContext context, Json rp) {
    final l = rp.ls('prods'), x = Sx.of(context);
    final top = l.where((p) => p.n('egp') > 0).take(8).toList();
    // «seen a lot, sold little»: 10 views or more, and bought by less than half the store's own rate (pieces ÷ views)
    final vw = l.fold<double>(0, (a, p) => a + p.n('views')), rate = vw > 0 ? l.fold<double>(0, (a, p) => a + p.n('q')) / vw : 0.0;
    final seen = l.where((p) => p.n('views') >= 10 && p.n('q') / p.n('views') < rate / 2).toList()
      ..sort((a, b) {
        final d = a.n('q') / a.n('views') - b.n('q') / b.n('views');
        return d != 0 ? d.sign.toInt() : b.n('views').compareTo(a.n('views'));
      });
    return [
      FormCard(
        key: const ValueKey('rp-top'),
        title: '💰 أكتر منتجات جابت فلوس',
        children: [top.isEmpty ? const EmptyState('مفيش مبيعات في الفترة دي.', icon: '📦') : HBars([for (final p in top) (p.s('n'), p.n('egp'), '${_pieces(p.i('q'))} · ${money(p.n('egp'))}', null)])],
      ),
      FormCard(
        title: '👀 اتفرجوا عليها كتير وبتتباع قليل',
        sub: seen.isEmpty ? null : 'في متجرك بيتباع حوالي ${fmt(math.max(.1, (rate * 1000).round() / 10), 1)} قطعة من كل 100 مشاهدة، والمنتجات دي أقل من نصهم: ممكن السعر أو الصور أو الوصف محتاجين يتظبطوا.',
        children: [
          seen.isEmpty
              ? _none(context, 'كل منتج بيتباع زي باقي منتجاتك.')
              : HBars([for (final p in seen.take(6)) (p.s('n'), p.n('views'), '${fmt(p.i('views'))} مشاهدة · ${p.i('q') > 0 ? _pieces(p.i('q')) : 'ماتباعش'}', x.o)]),
        ],
      ),
      ..._table(context, '📋 كل المنتجات', 'prods', 'المكسب من اللي اتسلّم بس، ومحتاج سعر الشرا في المنتج.', [
        for (final p in l)
          (p.s('n'), [
            'مشاهدات ${fmt(p.i('views'))}',
            'في السلة ${fmt(p.i('carts'))}',
            'قطع ${fmt(p.i('q'))}',
            'مبيعات ${money(p.n('egp'))}',
            'مكسب ${p['profit'] == null ? '—' : money(p.n('profit'))}',
            'رجع ${fmt(p.i('back'))}',
          ]),
      ]),
    ];
  }

  List<Widget> _cats(BuildContext context, Json rp) {
    final l = rp.l('cats').whereType<List>().toList(), tot = l.fold<double>(0, (a, c) => a + _n(c, 3));
    final on = l.where((c) => _n(c, 3) > 0).take(10).toList();
    return [
      FormCard(
        title: '🗂️ مبيعات كل قسم',
        children: [on.isEmpty ? const EmptyState('مفيش مبيعات في الفترة دي.', icon: '🗂️') : HBars([for (final c in on) ('${c[0]}', _n(c, 3), '${money(_n(c, 3))} · ${pctOf2(_n(c, 3), tot)}', null)])],
      ),
      ..._table(context, '📋 كل الأقسام', 'cats', null, [
        for (final c in l) ('${c[0]}', ['مشاهدات ${fmt(_n(c, 1))}', 'قطع ${fmt(_n(c, 2))}', 'مبيعات ${money(_n(c, 3))}', 'رجع ${fmt(_n(c, 4))}']),
      ]),
    ];
  }

  List<Widget> _custs(BuildContext context, Json rp) {
    final c = rp.m('custs'), p = rp.m('prev'), x = Sx.of(context), s = Sb.of(context);
    if (c.i('all') == 0) return [const EmptyState('مفيش زباين طلبوا في الفترة دي.', icon: '👥')];
    final parts = [(x.p[0], 'زباين جداد', c.i('fresh'), c.n('freshEgp')), (x.p[1], 'رجعوا اشتروا تاني', c.i('back'), c.n('backEgp'))].where((y) => y.$3 > 0).toList();
    final tot = parts.fold<double>(0, (a, y) => a + y.$4);
    return [
      CardBox(
        key: const ValueKey('rp-custs'),
        child: _grid([
          _tile(context, '👥 زباين طلبوا', fmt(c.i('all')), chg: _chg(context, rp, c.i('all'), p.i('custs'))),
          _tile(context, '🆕 زباين جداد', fmt(c.i('fresh')), sub: '${pctOf2(c.i('fresh'), c.i('all'))} · أول مرة يطلبوا'),
          _tile(context, '🔁 رجعوا اشتروا تاني', fmt(c.i('back')), sub: '${pctOf2(c.i('back'), c.i('all'))} · طلبوا قبل كده'),
          _tile(context, '✨ طلبوا أكتر من مرة', fmt(c.i('again')), sub: 'في نفس الفترة'),
        ]),
      ),
      FormCard(
        title: '💰 فلوس الجداد واللي رجعوا',
        sub: 'الزبون اللي رجع واشترى تاني أرخص من إنك تجيب زبون جديد.',
        children: [
          if (tot <= 0)
            _none(context, 'مفيش فلوس من أوردرات اتمّت في الفترة دي.')
          else ...[
            ClipRRect(
              borderRadius: BorderRadius.circular(8),
              child: SizedBox(
                height: 28,
                child: Row(children: [
                  for (var i = 0; i < parts.length; i++) ...[
                    if (i > 0) const SizedBox(width: 2),
                    Expanded(
                      flex: math.max(1, parts[i].$4.round()),
                      child: Tooltip(
                        triggerMode: TooltipTriggerMode.tap,
                        message: '${parts[i].$2}: ${money(parts[i].$4)} (${pctOf2(parts[i].$4, tot)}) · ${fmt(parts[i].$3)} زبون',
                        child: Container(
                          color: parts[i].$1,
                          alignment: Alignment.center,
                          child: parts[i].$4 / tot >= .09 ? Text(pctOf2(parts[i].$4, tot), style: const TextStyle(color: Colors.white, fontSize: 11.5, fontWeight: FontWeight.w700)) : null,
                        ),
                      ),
                    ),
                  ],
                ]),
              ),
            ),
            for (final y in parts)
              Row(children: [
                Container(width: 10, height: 10, decoration: BoxDecoration(color: y.$1, borderRadius: BorderRadius.circular(3))),
                const SizedBox(width: 8),
                Text(y.$2),
                const SizedBox(width: 8),
                Expanded(child: Text(plural(y.$3, 'زبون واحد', 'زبونين', 'زباين', 'زبون'), style: TextStyle(color: s.muted, fontSize: 12.5))),
                Text(money(y.$4), style: const TextStyle(fontWeight: FontWeight.w700)),
              ]),
          ],
        ],
      ),
      FormCard(
        title: '🏆 أحسن زباينك في الفترة',
        sub: 'من غير الملغي والمرتجع. تفاصيل كل زبون في «العملاء».',
        children: [
          for (final (i, y) in c.ls('top').indexed)
            Row(children: [
              Container(
                width: 24,
                height: 24,
                alignment: Alignment.center,
                decoration: BoxDecoration(color: x.vs, shape: BoxShape.circle),
                child: Text(fmt(i + 1), style: TextStyle(color: x.v, fontSize: 12, fontWeight: FontWeight.w800)),
              ),
              const SizedBox(width: 10),
              Expanded(child: Text(y.s('name').isEmpty ? '—' : y.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600))),
              Text('${_ordN(y.i('n'))} · ', style: TextStyle(color: s.muted, fontSize: 12.5)),
              Text(money(y.n('egp')), style: const TextStyle(fontWeight: FontWeight.w700)),
            ]),
        ],
      ),
    ];
  }

  List<Widget> _govs(BuildContext context, Json rp) {
    final l = rp.l('govs').whereType<List>().toList(), s = Sb.of(context);
    bool bad(List g) => _n(g, 1) >= 3 && _n(g, 3) / _n(g, 1) >= .25;
    return [
      FormCard(
        title: '📍 الأوردرات من أنهي محافظة',
        sub: l.any(bad) ? 'الأحمر = محافظة المرتجع فيها ربع الأوردرات أو أكتر.' : null,
        children: [
          l.isEmpty
              ? const EmptyState('مفيش أوردرات في الفترة دي.', icon: '📍')
              : HBars([
                  for (final g in l.take(12))
                    ('${g[0]}${bad(g) ? ' ⚠️' : ''}', _n(g, 1), '${_ordN(_n(g, 1))} · ${money(_n(g, 2))}${_n(g, 3) > 0 ? ' · رجع ${pctOf2(_n(g, 3), _n(g, 1))}' : ''}', bad(g) ? s.err : null),
                ]),
        ],
      ),
      ..._table(context, '📋 كل المحافظات', 'govs', null, [
        for (final g in l) ('${g[0]}', ['أوردرات ${fmt(_n(g, 1))}', 'مبيعات ${money(_n(g, 2))}', 'رجع ${fmt(_n(g, 3))}', 'نسبة الرجوع ${pctOf2(_n(g, 3), _n(g, 1))}']),
      ]),
    ];
  }

  List<Widget> _srcs(BuildContext context, Json rp) {
    final l = rp.l('srcs').whereType<List>().toList(), tot = l.fold<double>(0, (a, g) => a + _n(g, 1));
    return [
      FormCard(
        title: '🧭 الأوردرات جاية منين',
        sub: 'حسب الصفحة أو الإعلان اللي الزبون دخل منه.',
        trailing: TextButton(onPressed: () => context.push('/m/shop-ads'), child: const Text('📣 أدوات التتبع')),
        children: [
          l.isEmpty ? const EmptyState('مفيش أوردرات في الفترة دي.', icon: '🧭') : HBars([for (final g in l) ('${g[0]}', _n(g, 1), '${_ordN(_n(g, 1))} · ${pctOf2(_n(g, 1), tot)} · اتسلّم ${fmt(_n(g, 3))}', null)]),
        ],
      ),
      ..._table(context, '📋 كل المصادر', 'srcs', null, [
        for (final g in l) ('${g[0]}', ['أوردرات ${fmt(_n(g, 1))}', 'مبيعات ${money(_n(g, 2))}', 'اتسلّم ${fmt(_n(g, 3))}', 'نسبة التسليم ${pctOf2(_n(g, 3), _n(g, 1))}']),
      ]),
    ];
  }

  List<Widget> _time(BuildContext context, Json rp) {
    final h = [for (final v in rp.l('hours')) (v as num).toInt()], w = rp.ls('weekdays'), x = Sx.of(context);
    if (h.fold<int>(0, (a, b) => a + b) == 0) return [const EmptyState('مفيش أوردرات في الفترة دي.', icon: '⏰')];
    final bh = h.indexOf(h.reduce(math.max));
    var bw = 0;
    for (var i = 1; i < w.length; i++) {
      if (w[i].i('orders') > w[bw].i('orders')) bw = i;
    }
    return [
      _sayCard(context, [const TextSpan(text: 'أكتر وقت بييجي فيه أوردرات: '), _b(_hourName(bh)), const TextSpan(text: '، وأكتر يوم: '), _b(w.isEmpty ? '' : w[bw].s('name')), const TextSpan(text: '. نزّل البوست أو ابعت العرض قبلهم بشوية.')]),
      FormCard(key: const ValueKey('rp-hours'), title: '⏰ الأوردرات بالساعة', sub: 'بتوقيت مصر.', children: [HourBars(hours: h)]),
      FormCard(title: '📅 الأوردرات بأيام الأسبوع', children: [
        HBars([for (final (i, d) in w.indexed) (d.s('name'), d.n('orders'), _ordN(d.i('orders')), i == bw ? x.o : null)]),
      ]),
    ];
  }

  /// people from step to step: «دخلوا» → «حطوا في السلة» → «فتحوا تأكيد الطلب» → «طلبوا»; the product views are counted each time, so they're
  /// told per visitor and left out of «أكتر مكان بيقفوا فيه»; every bar against the people who came in
  List<Widget> _fun(BuildContext context, Json rp) {
    final f = rp.l('funnel').map((x) => x is num ? x.toDouble() : 0.0).toList(), s = Sb.of(context), x = Sx.of(context);
    double at(int i) => i < f.length ? f[i] : 0;
    final v = at(0);
    final st = [('👣', 'دخلوا المتجر', v), ('👀', 'شافوا منتجات', at(2)), ('🛒', 'حطوا في السلة', at(3)), ('📝', 'فتحوا تأكيد الطلب', at(4)), ('✅', 'طلبوا', at(5))];
    const from = [0, 0, 0, 2, 3];
    var worst = 0;
    var wr = 2.0;
    for (final i in [2, 3, 4]) {
      final b = st[from[i]].$3;
      if (b > 0 && st[i].$3 / b < wr) {
        wr = st[i].$3 / b;
        worst = i;
      }
    }
    String sub(int i) => i == 0
        ? plural(at(1).toInt(), 'زيارة واحدة', 'زيارتين', 'زيارات', 'زيارة')
        : i == 1
            ? (v > 0 ? 'حوالي ${fmt((st[1].$3 / v * 10).round() / 10, 1)} مشاهدة لكل واحد دخل' : '')
            : '${i > 2 ? '${pctOf2(st[i].$3, st[from[i]].$3)} من اللي ${i == 3 ? 'حطوا في السلة' : 'فتحوا التأكيد'} · ' : ''}${pctOf2(st[i].$3, v)} من اللي دخلوا';
    return [
      _sayCard(
          context,
          v > 0
              ? [
                  const TextSpan(text: 'من كل '),
                  _b(fmt(100)),
                  const TextSpan(text: ' دخلوا المتجر، '),
                  _b(fmt((st[4].$3 / v * 1000).round() / 10, 1)),
                  TextSpan(text: ' طلبوا.${worst > 0 ? ' أكتر مكان بيقفوا فيه: بين «${st[from[worst]].$2}» و«${st[worst].$2}».' : ''}'),
                ]
              : [const TextSpan(text: 'لسه محدش دخل المتجر في الفترة دي.')]),
      FormCard(key: const ValueKey('rp-fun'), title: '🛤️ الزباين بتقف فين قبل ما تطلب', children: [
        for (var i = 0; i < st.length; i++)
          Container(
            padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 6),
            decoration: BoxDecoration(color: i == worst ? x.o.withValues(alpha: .09) : null, borderRadius: BorderRadius.circular(10)),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(st[i].$1, style: const TextStyle(fontSize: 18)),
              const SizedBox(width: 8),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Row(children: [
                    Expanded(child: Text(st[i].$2, style: const TextStyle(fontWeight: FontWeight.w600))),
                    Text(fmt(st[i].$3), style: const TextStyle(fontWeight: FontWeight.w700)),
                  ]),
                  const SizedBox(height: 5),
                  ClipRRect(
                    borderRadius: BorderRadius.circular(99),
                    child: LinearProgressIndicator(value: v > 0 ? (st[i].$3 / v).clamp(.015, 1.0) : 0, minHeight: 9, backgroundColor: x.vs, color: i == worst ? x.o : x.v),
                  ),
                  if (sub(i).isNotEmpty) Padding(padding: const EdgeInsets.only(top: 4), child: Text(sub(i), style: TextStyle(color: s.muted, fontSize: 12))),
                ]),
              ),
            ]),
          ),
        const Hint('«شافوا منتجات» بتتعد كل مرة حد بيفتح منتج، فممكن تبقى أكتر من عدد اللي دخلوا.'),
      ]),
    ];
  }

  List<Widget> _find(BuildContext context, Json rp) {
    final x = Sx.of(context);
    List<(String, double, String, Color?)> rows(String k, Color? c) => [for (final y in rp.l(k).whereType<List>()) ('${y[0]}', _n(y, 1), fmt(_n(y, 1)), c)];
    return [
      FormCard(title: '🔎 أكتر كلمات دوّروا عليها', children: [rp.l('find').isEmpty ? const EmptyState('لسه محدش دوّر.', icon: '🔎') : HBars(rows('find', null))]),
      FormCard(title: '🚫 دوّروا ومالقوش', children: [rp.l('miss').isEmpty ? const EmptyState('كله لقى حاجة.', icon: '✅') : HBars(rows('miss', x.o))]),
      const Hint('اللي مالقوهوش يا إما منتج تجيبه، يا إما كلمة تضيفها في «كلمات البحث» بتاعة المنتج.'),
    ];
  }
}
