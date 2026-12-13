// «قايمة التجهيز» (sell.js prep): what is confirmed and not shipped yet, gathered by product; all of them marked «📦 بيتجهز» at once,
// and printed. The products 10 a page (PagedRows); «علّمهم كلهم» and the print still take every confirmed order.
//   GET prep -> {list: [{n, o, x, sku, q, im, nos, at?, pre?}], orders, ids, days}    POST order-prep {ids, on: true}
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../shop/paged_rows.dart';
import 'actions.dart';
import 'common.dart';
import 'print.dart';

class PrepScreen extends StatefulWidget {
  const PrepScreen({super.key});
  @override
  State<PrepScreen> createState() => _PrepScreenState();
}

class _PrepScreenState extends State<PrepScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'قايمة التجهيز',
      actions: [IconButton(tooltip: 'اطبع', icon: const Icon(Icons.print_rounded), onPressed: () => printPage(context, 'prep', const []))],
      body: LoadView<Json>(
        key: key,
        load: () async => asJson(await Api.I.get('shop.ashx', q: {'a': 'prep'})),
        builder: (context, r, reload) {
          final n = r.i('orders');
          if (n == 0) return ListView(children: const [EmptyState('مفيش أوردرات متأكدة مستنية الشحن.', icon: '📦')]);
          final days = r.ls('days');
          return Items([
            Hint('${plural(n, 'أوردر واحد متأكد', 'أوردرين متأكدين', 'أوردرات متأكدة', 'أوردر متأكد')}، مجمّعين بالمنتج.'),
            if (days.isNotEmpty) Hint('📅 ${days.map((x) => '${x.s('t')}: ${ordersN(x.i('n'))}').join(' · ')}'),
            BusyButton('📦 علّمهم كلهم بيتجهزوا', expand: true, onPressed: () async {
              final ids = r.l('ids').map((x) => x is num ? x.toInt() : int.tryParse('$x') ?? 0).where((x) => x > 0).toList();
              if (await prepSet(context, ids, true)) await reload();
            }),
            PagedRows<Json>(
              items: r.ls('list'),
              say: (n) => plural(n, 'منتج واحد', 'منتجين', 'منتجات', 'منتج'),
              row: (context, x) => CardBox(
                child: Row(children: [
                  PicThumb(x.s('im'), size: 48),
                  const SizedBox(width: 10),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(x.s('n'), style: const TextStyle(fontWeight: FontWeight.w700)),
                      Hint([
                        x.s('o'),
                        if (x.s('x').isNotEmpty) 'كتب: ${x.s('x')}',
                        x.l('nos').map((k) => '#$k').join('، '),
                        x.s('at'),
                        if (x.i('pre') > 0) 'مستني ${fmt(x.i('pre'))} حجز مسبق',
                      ].where((t) => t.isNotEmpty).join(' · ')),
                    ]),
                  ),
                  Text('× ${fmt(x.i('q'))}', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 17)),
                ]),
              ),
            ),
          ]);
        },
      ),
    );
  }
}
