// /m/stats/costs: «⚙️ حساب المكسب» (the web's costsForm in stats.js).
//   GET stats.ashx?a=costs → {conf: {margin, ship, ret, monthly}, products: [{name, qty, sales, avg, cost, shop}], cur}
//   POST ?action=conf {margin, ship, ret, monthly} (empty = not known) · POST ?action=cost {name, cost} (empty = remove)
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../crm/paged_rows.dart';

const _num = TextInputType.numberWithOptions(decimal: true);
String _plain(double n) => n == n.roundToDouble() ? n.toInt().toString() : n.toString();

class StatsCostsScreen extends StatefulWidget {
  const StatsCostsScreen({super.key});
  @override
  State<StatsCostsScreen> createState() => _StatsCostsScreenState();
}

class _StatsCostsScreenState extends State<StatsCostsScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final ship = TextEditingController(), ret = TextEditingController(), margin = TextEditingController(), monthly = TextEditingController();
  bool filled = false;

  Future<Json> load() async {
    final d = asJson(await Api.I.get('stats.ashx', q: {'a': 'costs'}));
    if (!filled) {
      final c = d.m('conf');
      String v(String k) => c.has(k) ? arDigits(_plain(c.n(k))) : '';
      ship.text = v('ship');
      ret.text = v('ret');
      margin.text = v('margin');
      monthly.text = v('monthly');
      filled = true;
    }
    return d;
  }

  @override
  void dispose() {
    for (final c in [ship, ret, margin, monthly]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> save() async {
    try {
      await Api.I.post('stats.ashx', {'ship': readDigits(ship.text), 'ret': readDigits(ret.text), 'margin': readDigits(margin.text), 'monthly': readDigits(monthly.text)}, q: {'action': 'conf'});
      if (mounted) toast(context, 'اتحفظ ✓');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> cost(Json p) async {
    final v = await prompt(context, title: 'سعر شرا «${p.s('name')}» للقطعة', initial: p.has('cost') ? _plain(p.n('cost')) : '', hint: 'مثلًا 150 (فاضي = امسحه)', keyboard: _num);
    if (v == null || !mounted) return;
    try {
      await Api.I.post('stats.ashx', {'name': p.s('name'), 'cost': readDigits(v)}, q: {'action': 'cost'});
      if (!mounted) return;
      toast(context, 'اتحفظ ✓');
      key.currentState?.reload();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: '⚙️ حساب المكسب',
        body: LoadView<Json>(
          key: key,
          load: load,
          builder: (context, d, reload) {
            final s = Sb.of(context);
            final cur = d.s('cur', 'ج.م');
            final list = d.ls('products');
            return Items([
              Text('اكتب تكاليفك، والمكسب يتحسب صح. سيب الخانة فاضية لو مش عارفها. الأرقام دي بتفضل عندك ومحدش بيشوفها.', style: TextStyle(color: s.muted, height: 1.5)),
              CardBox(
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Field(ship, '🚚 الشحن بيكلّفك كام على الأوردر؟ ($cur)', hint: 'مثلًا 60', keyboard: _num),
                  const SizedBox(height: 10),
                  Field(ret, '↩️ الأوردر اللي بيرجع بيكلّفك كام؟', hint: 'لو فاضي: زي الشحن', keyboard: _num),
                  const SizedBox(height: 10),
                  Field(margin, '📦 نسبة مكسبك في المنتج (%)', hint: 'مثلًا 30', keyboard: _num, helper: 'بتتحسب بس للمنتجات اللي مالهاش سعر شرا.'),
                  const SizedBox(height: 10),
                  Field(monthly, '🏠 مصاريف ثابتة في الشهر', hint: 'إعلانات، إيجار، مرتبات', keyboard: _num),
                  const SizedBox(height: 14),
                  BusyButton('💾 احفظ', onPressed: save),
                ]),
              ),
              Section(
                title: '📦 سعر شرا كل منتج',
                sub: 'المنتجات اللي اتباعت آخر 6 شهور. منتجات «متجري» بتاخد سعر الشرا اللي كاتبه في المنتج.',
                children: [
                  if (list.isEmpty) Text('لسه مفيش منتجات اتباعت آخر 6 شهور.', style: TextStyle(color: s.muted)),
                  // 10 a page; a cost saved reloads the list on the same page
                  if (list.isNotEmpty)
                    PagedRows<Json>(
                      items: list,
                      sep: const SizedBox(height: 10),
                      say: (n) => '${fmt(n)} منتج',
                      row: (context, p) => CardBox(
                        onTap: p.b('shop') && !p.has('cost') ? null : () => cost(p),
                        padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
                        child: Row(children: [
                          Expanded(
                            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                              Text(p.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
                              Text('اتباع ${fmt(p.i('qty'))} · متوسط سعر البيع ${fmt(p.n('avg').round())} $cur', style: TextStyle(color: s.muted, fontSize: 12.5)),
                            ]),
                          ),
                          const SizedBox(width: 8),
                          p.b('shop') && !p.has('cost')
                              ? Text('من «متجري»', style: TextStyle(color: s.muted, fontSize: 12.5))
                              : p.has('cost')
                                  ? Pill('${fmt(p.n('cost').round())} $cur', color: s.ok)
                                  : Pill('اكتبه', color: s.brand),
                        ]),
                      ),
                    ),
                ],
              ),
            ]);
          },
        ),
      );
}
