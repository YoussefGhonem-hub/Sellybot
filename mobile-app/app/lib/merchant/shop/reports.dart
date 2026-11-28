// /m/reports: «التقارير» (desk.js V.report + rew.js «الكروت والنقط»): a period (today, 7, 30, 90 days or from/to) and a part:
// the summary, the products, the categories, the governorates, the sources, the buying journey and what customers searched for.
//   GET ?a=report {from, to} → {sum, days: [[day, orders, egp]], prods, cats, govs, srcs, funnel, find, miss, carts}
//   GET ?a=report-xls {k, from, to} → an Excel file to the share sheet · GET ?a=rew-report {from, to}
import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';

class ReportsScreen extends StatefulWidget {
  const ReportsScreen({super.key});
  @override
  State<ReportsScreen> createState() => _ReportsScreenState();
}

class _ReportsScreenState extends State<ReportsScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  String rk = '30', rt = 'sum', from = '', to = '';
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

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'التقارير',
        body: LoadView<Json>(key: key, load: load, builder: (context, rp, reload) => Items(_items(context, rp))),
      );

  String pctOf2(num a, num b) => b > 0 ? '${fmt((a / b * 1000).round() / 10, 1)}%' : '—';

  List<Widget> _items(BuildContext context, Json rp) {
    final s = Sb.of(context);
    return [
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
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
          const SizedBox(height: 10),
          Seg<String>(
            items: const [('sum', 'الملخص'), ('prods', 'المنتجات'), ('cats', 'الأقسام'), ('govs', 'المحافظات'), ('srcs', 'المصادر'), ('fun', 'رحلة الشراء'), ('find', 'دوّروا على إيه')],
            value: rt,
            onChanged: (v) => setState(() => rt = v),
          ),
        ]),
      ),
      ...switch (rt) {
        'sum' => _sum(context, rp),
        'prods' => _table(context, 'prods', 'المكسب من اللي اتسلّم بس، ومحتاج سعر الشرا في المنتج.', [
            for (final p in rp.ls('prods'))
              (p.s('n'), [
                'مشاهدات ${fmt(p.i('views'))}',
                'في السلة ${fmt(p.i('carts'))}',
                'قطع ${fmt(p.i('q'))}',
                'مبيعات ${money(p.n('egp'))}',
                'مكسب ${p['profit'] == null ? '—' : money(p.n('profit'))}',
                'رجع ${fmt(p.i('back'))}',
              ]),
          ]),
        'cats' => _table(context, 'cats', null, [
            for (final c in rp.l('cats').whereType<List>()) ('${c[0]}', ['مشاهدات ${fmt(_n(c, 1))}', 'قطع ${fmt(_n(c, 2))}', 'مبيعات ${money(_n(c, 3))}', 'رجع ${fmt(_n(c, 4))}']),
          ]),
        'govs' => _table(context, 'govs', null, [
            for (final g in rp.l('govs').whereType<List>()) ('${g[0]}', ['أوردرات ${fmt(_n(g, 1))}', 'مبيعات ${money(_n(g, 2))}', 'رجع ${fmt(_n(g, 3))}', 'نسبة الرجوع ${pctOf2(_n(g, 3), _n(g, 1))}']),
          ]),
        'srcs' => _table(context, 'srcs', 'حسب الصفحة أو الإعلان اللي الزبون دخل منه.', [
            for (final g in rp.l('srcs').whereType<List>()) ('${g[0]}', ['أوردرات ${fmt(_n(g, 1))}', 'مبيعات ${money(_n(g, 2))}', 'اتسلّم ${fmt(_n(g, 3))}']),
          ]),
        'fun' => [_funnel(context, rp)],
        _ => [
            FormCard(title: 'أكتر كلمات دوّروا عليها', children: [_bars(context, rp.l('find'), 'لسه محدش دوّر.', '🔎')]),
            FormCard(title: 'دوّروا ومالقوش', children: [_bars(context, rp.l('miss'), 'كله لقى حاجة.', '✅')]),
            Hint('اللي مالقوهوش يا إما منتج تجيبه، يا إما كلمة تضيفها في «كلمات البحث» بتاعة المنتج.', color: s.muted),
          ],
      },
    ];
  }

  double _n(List l, int i) => i < l.length && l[i] is num ? (l[i] as num).toDouble() : 0;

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

  List<Widget> _sum(BuildContext context, Json rp) {
    final s = rp.m('sum'), carts = rp.m('carts');
    final days = rp.l('days').whereType<List>().toList();
    final mx = days.fold<double>(1, (a, d) => _n(d, 2) > a ? _n(d, 2) : a);
    final c = Sb.of(context);
    return [
      KpiGrid([
        Kpi(label: 'أوردرات', value: fmt(s.i('orders')), sub: '${fmt(s.i('open'))} لسه شغالة'),
        Kpi(label: 'مبيعات', value: money(s.n('sales')), sub: 'من غير الملغي والمرتجع'),
        Kpi(label: 'اتسلّم فعلًا', value: money(s.n('gotEgp')), sub: plural(s.i('got'), 'أوردر واحد', 'أوردرين', 'أوردرات', 'أوردر')),
        Kpi(label: 'مكسبك من اللي اتسلّم', value: money(s.n('profit')), sub: s.n('noCost') > 0 ? 'من غير ${money(s.n('noCost'))} منتجاتها مالهاش سعر شرا' : 'بعد سعر الشرا ${money(s.n('cost'))}'),
        Kpi(label: 'خصومات', value: money(s.n('disc'))),
        Kpi(label: 'شحن اتحصّل', value: money(s.n('ship'))),
        Kpi(label: 'ملغي', value: fmt(s.i('cancelled')), sub: pctOf2(s.i('cancelled'), s.i('orders'))),
        Kpi(label: 'رجع', value: fmt(s.i('returned')), sub: s.n('refund') > 0 ? 'رجع للزباين ${money(s.n('refund'))}' : pctOf2(s.i('returned'), s.i('orders'))),
      ]),
      const Hint('المكسب = تمن اللي اتسلّم − سعر الشرا. مش محسوب فيه الإعلانات ومصاريف الشحن اللي بتدفعها للشركة.'),
      if (rew != null) ?_rew(context),
      if (days.isNotEmpty)
        FormCard(
          title: 'المبيعات كل يوم',
          trailing: TextButton.icon(onPressed: () => xls('days'), icon: const Icon(Icons.table_view_outlined, size: 18), label: const Text('Excel')),
          children: [
            SizedBox(
              height: 110,
              child: Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
                for (final d in days)
                  Expanded(
                    child: Tooltip(
                      message: '${d[0]}: ${fmt(_n(d, 1))} أوردر، ${money(_n(d, 2))}',
                      triggerMode: TooltipTriggerMode.tap,
                      child: Container(
                        margin: const EdgeInsets.symmetric(horizontal: 1),
                        height: (_n(d, 2) / mx * 100).clamp(2, 100).toDouble(),
                        decoration: BoxDecoration(color: c.brand, borderRadius: BorderRadius.circular(3)),
                      ),
                    ),
                  ),
              ]),
            ),
            Row(children: [Hint(dayWords('${days.first[0]}')), const Spacer(), Hint(dayWords('${days.last[0]}'))]),
          ],
        ),
      FormCard(title: 'السلة المتروكة', sub: 'آخر 30 يوم: ${fmt(carts.i('sent'))} تذكير اتبعت، ${fmt(carts.i('recovered'))} رجعوا اشتروا، ${fmt(carts.i('waiting'))} مستني ميعاده.', children: const []),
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

  List<Widget> _table(BuildContext context, String k, String? note, List<(String, List<String>)> rows) => [
        Row(children: [
          Expanded(child: note == null ? const SizedBox() : Hint(note)),
          TextButton.icon(onPressed: () => xls(k), icon: const Icon(Icons.table_view_outlined, size: 18), label: const Text('Excel')),
        ]),
        if (rows.isEmpty) const EmptyState('مفيش أرقام في الفترة دي.', icon: '📊'),
        for (final r in rows)
          CardBox(
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Text(r.$1, style: const TextStyle(fontWeight: FontWeight.w700)),
              const SizedBox(height: 4),
              Wrap(spacing: 12, runSpacing: 2, children: [for (final x in r.$2) Text(x, style: TextStyle(color: Sb.of(context).muted, fontSize: 13))]),
            ]),
          ),
      ];

  Widget _funnel(BuildContext context, Json rp) {
    final f = rp.l('funnel').map((x) => x is num ? x.toDouble() : 0.0).toList();
    double at(int i) => i < f.length ? f[i] : 0;
    final steps = [('دخلوا المتجر', at(0), '👣'), ('شافوا منتج', at(2), '👀'), ('حطوا في السلة', at(3), '🛒'), ('فتحوا تأكيد الطلب', at(4), '📝'), ('طلبوا', at(5), '✅')];
    final mx = steps.fold<double>(1, (a, x) => x.$2 > a ? x.$2 : a);
    return FormCard(title: 'رحلة الشراء', sub: 'الزباين بتقف فين قبل ما تطلب.', children: [
      for (var i = 0; i < steps.length; i++)
        Row(children: [
          Text(steps[i].$3, style: const TextStyle(fontSize: 18)),
          const SizedBox(width: 8),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(steps[i].$1, style: const TextStyle(fontWeight: FontWeight.w600)),
              const SizedBox(height: 4),
              Bar((steps[i].$2 / mx * 100).clamp(2, 100).toDouble(), height: 8),
            ]),
          ),
          const SizedBox(width: 10),
          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            Text(fmt(steps[i].$2), style: const TextStyle(fontWeight: FontWeight.w700)),
            if (i > 0) Text('${pctOf2(steps[i].$2, steps[0].$2)} من اللي دخلوا', style: TextStyle(color: Sb.of(context).muted, fontSize: 11.5)),
          ]),
        ]),
      const Hint('المشاهدات بتتعد كل مرة، فالرقم ممكن يزيد عن عدد الناس.'),
    ]);
  }

  Widget _bars(BuildContext context, List l, String empty, String icon) {
    final rows = l.whereType<List>().toList();
    if (rows.isEmpty) return EmptyState(empty, icon: icon);
    final mx = rows.fold<double>(1, (a, x) => _n(x, 1) > a ? _n(x, 1) : a);
    return Column(children: [
      for (final x in rows)
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 3),
          child: Row(children: [
            SizedBox(width: 110, child: Text('${x[0]}', overflow: TextOverflow.ellipsis)),
            Expanded(child: Bar((_n(x, 1) / mx * 100).clamp(3, 100).toDouble(), height: 8)),
            SizedBox(width: 40, child: Text(fmt(_n(x, 1)), textAlign: TextAlign.end)),
          ]),
        ),
    ]);
  }
}
