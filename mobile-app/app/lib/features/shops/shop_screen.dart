// Phase 6: one rented store, GET api/shop-admin.ashx?id=<storeId>, what super.js's one() shows before customers see it:
// the automatic check's warnings, the waiting change («وافق على التغيير» / «ارفضه» = change), the data, the products (up to 60),
// «اختبار البوت», «خطوات التجهيز», and the actions: approve, reject {why}, close {why}, reopen, grant {days}, preview (a 24-hour link).
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import 'widgets.dart';

class ShopScreen extends StatefulWidget {
  final int storeId;
  const ShopScreen({super.key, required this.storeId});
  @override
  State<ShopScreen> createState() => _ShopScreenState();
}

class _ShopScreenState extends State<ShopScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  String title = 'متجر مؤجر';

  Future<Json> load() async {
    // the template's name comes from the list (admin.html has it already); opened from a notification, ask for it once
    final names = tplNames.isEmpty ? Api.I.get('shop-admin.ashx').then((v) => rememberTemplates(asJson(v))).catchError((Object _) {}) : Future<void>.value();
    final o = asJson(await Api.I.get('shop-admin.ashx', q: {'id': '${widget.storeId}'}));
    await names;
    if (mounted && o.s('name').isNotEmpty) setState(() => title = o.s('name'));
    return o;
  }

  /// one POST {a, id, ...}; then the badge, the toast and this page again (the list reloads when the admin goes back)
  Future<void> act(Json body, String msg) async {
    await Api.I.post('shop-admin.ashx', {...body, 'id': widget.storeId});
    Badges.I.refresh();
    if (!mounted) return;
    toast(context, msg);
    await key.currentState?.reload();
  }

  /// the reason the owner will read (super.js .sp-why: 3 to 400 letters)
  Future<String?> askWhy(String title, {String ok = 'ابعت', bool danger = false}) async {
    final w = await prompt(context, title: title, label: 'السبب', hint: 'اكتب السبب، صاحب المتجر هيشوفه', multiline: true, required: true, maxLength: 400, ok: ok, danger: danger);
    if (w == null) return null;
    if (w.trim().length < 3) {
      if (mounted) toast(context, 'اكتب السبب.', error: true);
      return null;
    }
    return w.trim();
  }

  Future<void> preview() async {
    final r = asJson(await Api.I.post('shop-admin.ashx', {'a': 'preview', 'id': widget.storeId}));
    if (!mounted || r.s('url').isEmpty) return;
    await openUrl(context, r.s('url'));
  }

  Future<void> grant() async {
    final t = await prompt(context, title: 'زوّد أيام إيجار', label: 'أيام', hint: 'مثلًا 30', keyboard: const TextInputType.numberWithOptions(signed: true), required: true, ok: 'زوّد');
    if (t == null || !mounted) return;
    final n = (readNumber(t) ?? 0).round();
    if (n == 0) {
      toast(context, 'اكتب عدد الأيام.', error: true);
      return;
    }
    await act({'a': 'grant', 'days': n}, 'اتزوّدت ✅');
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: title,
        body: LoadView<Json>(key: key, load: load, builder: (context, o, reload) => Items(_items(context, o))),
      );

  List<Widget> _items(BuildContext context, Json o) {
    final s = Sb.of(context);
    final st = o.s('status');
    final flags = o.l('flags').map((f) => f is Map ? (asJson(f).s('t').isNotEmpty ? asJson(f).s('t') : asJson(f).s('text')) : '${f ?? ''}').where((t) => t.isNotEmpty).toList();
    final test = o.ls('test');
    final good = test.where((t) => t.b('ok')).length;
    final products = o.ls('products');
    final contact = o.m('contact'), legal = o.m('legal'), social = o.m('social');
    final tpl = o.s('template');
    final rows = <List<String>>[
      ['الإيميل', o.s('email')],
      ['باقة Sellybot', o.s('plan')],
      ['القالب', tplNames[tpl] ?? tpl],
      ['موبايل', contact.s('phone')],
      ['واتساب', contact.s('wa')],
      ['البايع', legal.s('seller')],
      ['عنوانه', legal.s('address')],
      ['رقمه', legal.s('phone')],
      ['سجل تجاري', legal.s('reg')],
      ['ضريبي', legal.s('tax')],
      ['فيسبوك', social.s('fb')],
      ['إنستجرام', social.s('ig')],
      ['الأقسام', o.ss('cats').join('، ')],
      ['الإيجار', rentOne(o.m('service'))],
    ].where((r) => r[1].isNotEmpty).toList();

    return [
      // ---- the name, its state, the preview and the published store ----
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            Expanded(child: Text(o.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 18))),
            shopStatus(context, st),
          ]),
          const SizedBox(height: 2),
          Align(alignment: AlignmentDirectional.centerStart, child: ltr(o.s('url'), style: TextStyle(color: s.muted, fontSize: 13), select: true)),
          const SizedBox(height: 10),
          Row(children: [
            Expanded(child: BusyButton('افتح المعاينة', ghost: true, icon: Icons.visibility_outlined, expand: true, onPressed: preview)),
            const SizedBox(width: 8),
            Expanded(
              child: OutlinedButton.icon(
                onPressed: o.s('url').isEmpty ? null : () => openUrl(context, o.s('url')),
                icon: const Icon(Icons.open_in_new_rounded, size: 19),
                label: const Text('المنشور'),
              ),
            ),
          ]),
        ]),
      ),

      // ---- the automatic check ----
      if (flags.isEmpty)
        Note('الفحص التلقائي ماطلّعش حاجة مشكوك فيها.', color: s.ok, icon: '✅')
      else
        Container(
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(color: s.warn.withValues(alpha: .10), borderRadius: BorderRadius.circular(14), border: Border.all(color: s.warn.withValues(alpha: .35))),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            for (final f in flags) Padding(padding: const EdgeInsets.symmetric(vertical: 3), child: Text('⚠️ $f', style: const TextStyle(height: 1.55))),
          ]),
        ),

      // ---- a new name, link or logo waiting ----
      if (o.b('change'))
        Container(
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(color: s.warn.withValues(alpha: .10), borderRadius: BorderRadius.circular(14), border: Border.all(color: s.warn.withValues(alpha: .35))),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            if (o.s('pendName').isNotEmpty) Text('اسم جديد: ${o.s('pendName')}', style: const TextStyle(fontWeight: FontWeight.w600)),
            if (o.s('pendSlug').isNotEmpty)
              Wrap(children: [const Text('لينك جديد: ', style: TextStyle(fontWeight: FontWeight.w600)), ltr(o.s('pendSlug'), style: const TextStyle(fontWeight: FontWeight.w600))]),
            if (o.s('logoNew').isNotEmpty)
              Padding(
                padding: const EdgeInsets.only(top: 6),
                child: Row(children: [
                  const Text('لوجو جديد: ', style: TextStyle(fontWeight: FontWeight.w600)),
                  Container(
                    height: 56,
                    padding: const EdgeInsets.all(4),
                    decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(8)),
                    child: Image.network(o.s('logoNew'), height: 48, fit: BoxFit.contain, errorBuilder: (_, _, _) => Icon(Icons.broken_image_outlined, color: s.muted)),
                  ),
                ]),
              ),
            const SizedBox(height: 10),
            Row(children: [
              Expanded(child: BusyButton('وافق على التغيير', expand: true, onPressed: () => act({'a': 'change', 'ok': true}, 'اتغيّر ✅'))),
              const SizedBox(width: 8),
              Expanded(
                child: BusyButton('ارفضه', ghost: true, expand: true, onPressed: () async {
                  final why = await askWhy('ترفض التغيير؟');
                  if (why != null) await act({'a': 'change', 'ok': false, 'why': why}, 'اتبعت لصاحب المتجر.');
                }),
              ),
            ]),
          ]),
        ),

      // ---- the data ----
      Section(title: 'البيانات', children: [
        CardBox(
          child: Column(children: [
            for (final r in rows)
              InfoRow(r[0], child: SelectableText(r[1], textAlign: TextAlign.end, style: const TextStyle(fontSize: 14.5, fontWeight: FontWeight.w500))),
          ]),
        ),
      ]),

      // ---- the products ----
      Expand(
        title: 'المنتجات (${fmt(o.i('count'))})',
        sub: o.i('count') > products.length ? 'أول ${fmt(products.length)} بس' : null,
        open: true,
        child: products.isEmpty ? const EmptyState('لسه مفيش منتجات.', icon: '🛍️') : _Products(products),
      ),

      // ---- the bot's test ----
      Expand(
        title: test.isEmpty ? 'اختبار البوت (لسه ماتعملش)' : 'اختبار البوت: ${fmt(good)} من ${fmt(test.length)}',
        child: test.isEmpty
            ? Text('لسه ماتعملش', style: TextStyle(color: s.muted))
            : Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                for (final t in test)
                  Container(
                    margin: const EdgeInsets.symmetric(vertical: 5),
                    padding: const EdgeInsetsDirectional.fromSTEB(12, 4, 4, 4),
                    decoration: BoxDecoration(border: BorderDirectional(start: BorderSide(color: t.b('ok') ? s.ok : s.err, width: 3))),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text('${t.b('ok') ? '✓' : '✕'} ${t.s('q')}', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14)),
                      SelectableText(t.s('a'), style: const TextStyle(fontSize: 13.5, height: 1.55)),
                      if (!t.b('ok') && t.s('want').isNotEmpty) Text('كان المفروض: ${t.s('want')}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                    ]),
                  ),
              ]),
      ),

      // ---- what the owner did ----
      Expand(
        title: 'خطوات التجهيز',
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          for (final x in o.ls('steps'))
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 3),
              child: Text('${x.b('done') ? '✅' : x.b('must') ? '❌' : '▫️'} ${x.s('t')}', style: const TextStyle(fontSize: 14, height: 1.5)),
            ),
        ]),
      ),

      // ---- the actions ----
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          if (st == 'review') ...[
            BusyButton('وافق وافتحه للزباين', expand: true, icon: Icons.check_rounded, onPressed: () => act({'a': 'approve'}, 'اتفتح ✅ وبعتنا لصاحبه على واتساب.')),
            const SizedBox(height: 8),
            BusyButton('رجّعه بملاحظات', ghost: true, expand: true, onPressed: () async {
              final why = await askWhy('رجّعه بملاحظات');
              if (why != null) await act({'a': 'reject', 'why': why}, 'اتبعت لصاحب المتجر.');
            }),
            const SizedBox(height: 8),
          ],
          if (st == 'closed')
            BusyButton('افتحه تاني', expand: true, onPressed: () => act({'a': 'reopen'}, 'اتفتح تاني.'))
          else
            BusyButton('اقفل المتجر', ghost: true, danger: true, expand: true, icon: Icons.block_rounded, onPressed: () async {
              final why = await askWhy('تقفل «${o.s('name')}»؟', ok: 'اقفل المتجر', danger: true);
              if (why != null) await act({'a': 'close', 'why': why}, 'اتقفل.');
            }),
          const SizedBox(height: 8),
          BusyButton('زوّد أيام إيجار', ghost: true, expand: true, icon: Icons.more_time_rounded, onPressed: grant),
        ]),
      ),
    ];
  }
}

/// the products as pictures, 2 a row on a phone (super.js .sp-pr)
class _Products extends StatelessWidget {
  final List<Json> items;
  const _Products(this.items);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return LayoutBuilder(builder: (c, box) {
      final cols = box.maxWidth > 700 ? 4 : box.maxWidth > 460 ? 3 : 2;
      final w = (box.maxWidth - (cols - 1) * 10) / cols;
      final ts = MediaQuery.textScalerOf(context).scale(14) / 14;
      return GridView.builder(
        shrinkWrap: true,
        physics: const NeverScrollableScrollPhysics(),
        padding: EdgeInsets.zero,
        itemCount: items.length,
        gridDelegate: SliverGridDelegateWithFixedCrossAxisCount(crossAxisCount: cols, crossAxisSpacing: 10, mainAxisSpacing: 10, mainAxisExtent: w + 84 * ts),
        itemBuilder: (_, i) {
          final p = items[i];
          final none = Container(color: s.soft, alignment: Alignment.center, child: Text('من غير صورة', style: TextStyle(color: s.muted, fontSize: 12.5)));
          return Container(
            clipBehavior: Clip.antiAlias,
            decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              SizedBox(
                height: w,
                child: p.s('img').isEmpty
                    ? none
                    : Image.network(
                        p.s('img'),
                        fit: BoxFit.cover,
                        errorBuilder: (_, _, _) => none,
                        loadingBuilder: (_, child, prog) => prog == null ? child : Container(color: s.soft),
                      ),
              ),
              Padding(
                padding: const EdgeInsets.fromLTRB(8, 6, 8, 0),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(p.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
                  Text('${fmt(p.n('price'), 2)} ج${p.b('hidden') ? ' · مخفي' : ''}', style: TextStyle(fontSize: 12.5, color: p.b('hidden') ? s.muted : s.ink)),
                  Text(p.s('descr'), maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 11.5, height: 1.35)),
                ]),
              ),
            ]),
          );
        },
      );
    });
  }
}
