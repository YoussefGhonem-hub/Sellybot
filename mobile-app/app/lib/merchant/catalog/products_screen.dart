// Phase 7: «📦 المنتجات», the web's V.products (shop-admin/catalog.js): GET shop.ashx?a=products {q, cat, st, sort, page}, 10 a page from
//   the server with page numbers (PageNav; the user, 2026-12-13): big stores reach 20,000 products. A page past the end comes back as the last.
//   - the filters (FILT), the sorts, the search (name or code), the category (catOpts with «من غير قسم»)
//   - a card per product (the web's row): picture, name, its categories / sizes / sold / offer, the price, the quantity, «مخفي»
//   - picking several: prod-bulk {ids, what: show|hide|cat|price|stock} and prod-del {ids} (red, the web's question)
//   - the toolbar: Excel, «نقل من متجر قديم» (when state.cat is there), «ترجمهم» (an English store with products missing it), «الأقسام»
//   - «عيار»: «سعر الجرام النهاردة» (settings.gold) on top and its window, shop.ashx a=gold {p: {karat: price}}: the server prices every
//     gold piece again (weight × gram price + workmanship), the web's goldCard / goldEdit in catalog.js
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../features/wa/widgets.dart' show PageNav;
import '../../ui/kit.dart';
import 'common.dart';

const _filters = [('', 'الكل'), ('active', 'ظاهر'), ('hidden', 'مخفي'), ('low', 'قرّب يخلص'), ('out', 'خلص'), ('nopic', 'من غير صورة')];
const _karats = [('21', 'عيار 21'), ('18', 'عيار 18'), ('24', 'عيار 24'), ('925', 'فضة 925')];
const _sorts = [('', 'الأحدث'), ('sold', 'الأكتر مبيعًا'), ('name', 'الاسم'), ('price', 'السعر: من الأقل'), ('-price', 'السعر: من الأعلى'), ('stock', 'الكمية: من الأقل')];

class ProductsScreen extends StatefulWidget {
  final String st;
  const ProductsScreen({super.key, this.st = ''});
  @override
  State<ProductsScreen> createState() => _ProductsScreenState();
}

class _ProductsScreenState extends State<ProductsScreen> {
  late String st = _filters.any((f) => f.$1 == widget.st) ? widget.st : '';
  String q = '', sort = '';
  int cat = 0, page = 0, seq = 0;
  Json? L;
  Object? err;
  final picked = <int>{};
  final scroll = ScrollController();

  @override
  void dispose() {
    scroll.dispose();
    super.dispose();
  }

  @override
  void initState() {
    super.initState();
    ShopSt.load().then((_) {
      if (mounted) setState(() {});
    }).catchError((Object e) {
      if (mounted) setState(() => err ??= e);
    });
    load();
  }

  Future<void> load({bool top = false}) async {
    final n = ++seq;
    try {
      final r = asJson(await shopGet('products', {'q': q, 'cat': '$cat', 'st': st, 'sort': sort, 'page': '$page'}));
      if (n != seq || !mounted) return;
      setState(() {
        L = r;
        page = r.i('page');
        err = null;
      });
      // a page turned: back to the list's top
      if (top && scroll.hasClients && scroll.offset > 0) scroll.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
    } catch (e) {
      if (!mounted || n != seq) return;
      if (L == null) {
        setState(() => err = e);
      } else {
        toast(context, errText(e), error: true);
      }
    }
  }

  Future<void> reloadAll() async {
    try {
      await ShopSt.load();
    } catch (_) {}
    await load();
  }

  Future<void> edit(int id) async {
    await context.push('/m/products/$id');
    if (mounted) reloadAll();
  }

  Future<void> open(String path) async {
    await context.push(path);
    if (mounted) reloadAll();
  }

  // ---------- picking several ----------
  Future<void> bulk(String what, [Json extra = const {}]) async {
    await shopPost('prod-bulk', {'ids': picked.toList(), 'what': what, ...extra});
    picked.clear();
    if (mounted) toast(context, 'اتعدّل ✅');
    await reloadAll();
  }

  Future<void> bulkDel() async {
    final n = picked.length;
    if (!await confirm(context, title: 'تمسح ${plural(n, 'المنتج ده', 'المنتجين دول', 'منتجات', 'منتج')} بصورهم؟', body: 'الأوردرات القديمة بتفضل زي ما هي.', ok: 'امسحهم', danger: true)) return;
    try {
      await shopPost('prod-del', {'ids': picked.toList()});
      picked.clear();
      if (mounted) toast(context, 'اتمسحوا.');
      await reloadAll();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> bulkCat() async {
    var k = 0, move = false;
    await sheet<void>(context,
        title: 'القسم',
        builder: (c, set) => Gap([
              Sel<int>('ضيفهم لقسم', k, ShopSt.catOpts('اختار القسم'), (v) => set(() => k = v)),
              SwitchRow(title: 'وشيلهم من أقسامهم القديمة', value: move, onChanged: (v) => set(() => move = v)),
              BusyButton('تمام', expand: true, onPressed: () async {
                if (k <= 0) fail('اختار القسم.');
                await bulk('cat', {'cat': k, 'move': move});
                if (c.mounted) Navigator.pop(c);
              }),
            ]));
  }

  Future<void> bulkStock() async {
    var kind = 'add';
    final v = TextEditingController();
    await sheet<void>(context,
        title: 'تعديل الكمية',
        builder: (c, set) => Gap([
              Text('هيتطبق على ${plural(picked.length, 'منتج واحد', 'منتجين', 'منتجات', 'منتج')} بكل مقاساتهم.'),
              Two(Sel<String>('التعديل', kind, const [('add', 'زوّد'), ('sub', 'نزّل'), ('set', 'خليها')], (x) => set(() => kind = x)),
                  Fld('bs', 'كام', '', (_) {}, controller: v, number: true)),
              BusyButton('تمام', expand: true, onPressed: () async {
                final n = numOf(v.text).abs().round();
                await bulk('stock', {'kind': kind == 'set' ? 'set' : 'add', 'value': kind == 'sub' ? -n : n});
                if (c.mounted) Navigator.pop(c);
              }),
            ]));
    disposeLater(v);
  }

  // ---------- «عيار»: today's gram price ----------
  Json get _gold => ShopSt.st.m('settings').m('gold').m('p');
  bool get _goldOn => ShopSt.template == 'eyar' || _gold.isNotEmpty;
  String get _goldAt {
    final a = DateTime.tryParse(ShopSt.st.m('settings').m('gold').s('at'));
    if (a == null) return '';
    final l = a.toLocal();
    return '${fmt(l.day)}/${fmt(l.month)} ${fmt(l.hour)}:${l.minute.toString().padLeft(2, '0')}';
  }

  Widget _goldCard() {
    final g = _gold, any = _karats.any((k) => g.n(k.$1) > 0);
    return CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Row(children: [
        const Expanded(child: Text('سعر الجرام النهاردة', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w700))),
        SmallBtn(any ? 'حدّث' : 'اكتبه', goldEdit),
      ]),
      const SizedBox(height: 4),
      Text(any ? 'آخر تحديث: $_goldAt. القطع اللي ليها عيار ووزن سعرها بيتحسب منه لوحده.' : 'اكتب سعر الجرام لكل عيار بتبيعه، وكل قطعة ليها عيار ووزن هيتحسب سعرها لوحده (الوزن × سعر الجرام + المصنعية).',
          style: TextStyle(color: Sb.of(context).muted, fontSize: 13)),
      if (any) ...[
        const SizedBox(height: 8),
        Wrap(spacing: 6, runSpacing: 6, children: [for (final k in _karats) if (g.n(k.$1) > 0) Pill('${k.$2}: ${fmt(g.n(k.$1))} ج')]),
      ],
    ]));
  }

  Future<void> goldEdit() async {
    final g = _gold, c0 = {for (final k in _karats) k.$1: TextEditingController(text: g.n(k.$1) > 0 ? fmt(g.n(k.$1)).replaceAll(',', '') : '')};
    await sheet<void>(context,
        title: 'سعر الجرام النهاردة',
        builder: (c, set) => Gap([
              for (final k in _karats) Fld('g${k.$1}', '${k.$2} (سعر الجرام بالجنيه)', '', (_) {}, controller: c0[k.$1], decimal: true),
              const Hint('سيب العيار اللي مابتبيعوش فاضي. لما تحفظ، كل قطعة ليها «العيار» و«الوزن بالجرام» هيتحسب سعرها من جديد هي ومقاساتها، والزبون اللي سلته مفتوحة هيشوف السعر الجديد قبل ما يأكد الطلب.'),
              BusyButton('احفظ وحدّث الأسعار', expand: true, onPressed: () async {
                final p = <String, double>{};
                for (final k in _karats) {
                  final v = numOf(c0[k.$1]!.text);
                  if (v > 0) p[k.$1] = v.toDouble();
                }
                if (p.isEmpty) fail('اكتب سعر جرام عيار واحد على الأقل.');
                final r = asJson(await shopPost('gold', {'p': p}));
                if (c.mounted) Navigator.pop(c);
                final n = r.i('n');
                if (mounted) toast(context, n > 0 ? 'اتحدّث سعر ${plural(n, 'قطعة واحدة', 'قطعتين', 'قطع', 'قطعة')} ✅' : 'سعر الجرام اتحفظ ✅');
                await reloadAll();
              }),
            ]));
    for (final x in c0.values) {
      disposeLater(x);
    }
  }

  Future<void> bulkPrice() async {
    var dir = 1, kind = 'pct';
    final v = TextEditingController();
    await sheet<void>(context,
        title: 'تعديل السعر',
        builder: (c, set) => Gap([
              Text('هيتطبق على ${plural(picked.length, 'منتج واحد', 'منتجين', 'منتجات', 'منتج')} بكل مقاساتهم.'),
              Two(Sel<int>('التعديل', dir, const [(1, 'زوّد'), (-1, 'نزّل')], (x) => set(() => dir = x)),
                  Sel<String>('بإيه', kind, const [('pct', 'نسبة %'), ('amt', 'مبلغ بالجنيه')], (x) => set(() => kind = x))),
              Fld('bp', 'قد إيه', '', (_) {}, controller: v, decimal: true),
              const Hint('مثلًا: زوّد 10% على منتج بـ 500 = 550. ده بيغيّر السعر نفسه. لو عايز خصم مؤقت، اعمل «عرض» أحسن: بيرجع لوحده.'),
              BusyButton('طبّق', expand: true, onPressed: () async {
                final n = numOf(v.text);
                if (!(n > 0)) fail('اكتب الرقم.');
                await bulk('price', {'kind': kind, 'value': n * dir});
                if (c.mounted) Navigator.pop(c);
              }),
            ]));
    disposeLater(v);
  }

  Future<void> bulkTags() => sheet<void>(context,
      title: 'تيكت السعر والباركود',
      builder: (c, set) => const Gap([
            Text('تيكت لكل مقاس ولون، بالسعر وباركود كود المنتج.'),
            DesktopNote('طباعة التيكتات الأسهل من الكمبيوتر: افتح «المنتجات» هناك وعلّم على المنتجات دي.'),
          ]));

  // ---------- drawing ----------
  @override
  Widget build(BuildContext context) {
    final state = ShopSt.st;
    final en = ShopSt.en, noEn = state.i('noEn');
    return SbPage(
      title: 'المنتجات',
      actions: [
        IconButton(tooltip: 'منتج جديد', icon: const Icon(Icons.add_rounded), onPressed: () => edit(0)),
        PopupMenuButton<String>(
          onSelected: (v) => v == 'cats' ? open('/m/categories') : open('/m/products/$v'),
          itemBuilder: (_) => [
            const PopupMenuItem(value: 'excel', child: Text('📗 Excel')),
            if (state['cat'] != null) const PopupMenuItem(value: 'move', child: Text('🚚 نقل من متجر قديم')),
            if (en && noEn > 0) PopupMenuItem(value: 'translate', child: Text('🌐 ${fmt(noEn)} من غير إنجليزي، ترجمهم')),
            const PopupMenuItem(value: 'cats', child: Text('🗂️ الأقسام')),
          ],
        ),
      ],
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 4, 16, 8),
          child: Column(children: [
            SearchBox(
                hint: 'دوّر باسم المنتج أو الكود',
                delay: const Duration(milliseconds: 280),
                onChanged: (v) {
                  q = v;
                  page = 0;
                  load();
                }),
            const SizedBox(height: 8),
            Row(children: [
              Expanded(
                  child: Sel<int>('القسم', cat, ShopSt.catOpts('كل الأقسام', 'من غير قسم'), (v) {
                cat = v;
                page = 0;
                load();
              })),
              const SizedBox(width: 10),
              Expanded(
                  child: Sel<String>('الترتيب', sort, _sorts, (v) {
                sort = v;
                page = 0;
                load();
              })),
            ]),
          ]),
        ),
        Chips<String>(
            values: [for (final f in _filters) f.$1],
            selected: st,
            label: (v) => _filters.firstWhere((f) => f.$1 == v).$2,
            onSelect: (v) {
              setState(() => st = v);
              page = 0;
              load();
            }),
        const SizedBox(height: 6),
        Expanded(child: _list()),
        if (picked.isNotEmpty) _selbar(),
      ]),
      fab: picked.isEmpty && (L?.ls('list').isNotEmpty ?? false) ? FloatingActionButton.extended(onPressed: () => edit(0), icon: const Icon(Icons.add_rounded), label: const Text('منتج جديد')) : null,
    );
  }

  Widget _list() {
    final l = L;
    if (l == null) return err == null ? const Center(child: CircularProgressIndicator()) : ErrorState(message: errText(err!), onRetry: reloadAll);
    final list = l.ls('list'), total = l.i('total'), size = l.i('size', 10), pages = (total / size).ceil();
    final any = ShopSt.products > 0 || total > 0;
    return RefreshIndicator(
      onRefresh: reloadAll,
      child: ListView(controller: scroll, physics: const AlwaysScrollableScrollPhysics(), padding: const EdgeInsets.fromLTRB(16, 4, 16, 96), children: [
        if (_goldOn) Padding(padding: const EdgeInsets.only(bottom: 10), child: _goldCard()),
        if (list.isEmpty && any) const EmptyState('مفيش منتجات بالفلتر ده.'),
        if (list.isEmpty && !any)
          EmptyState('ابدأ بأول منتج\nصورة واسم وسعر، والباقي براحتك. وعندك 50 منتج في ملف Excel؟ ارفعه مرة واحدة.',
              icon: '📦',
              action: Wrap(spacing: 8, runSpacing: 8, alignment: WrapAlignment.center, children: [
                FilledButton.icon(onPressed: () => edit(0), icon: const Icon(Icons.add_rounded), label: const Text('منتج جديد')),
                OutlinedButton(onPressed: () => open('/m/products/excel'), child: const Text('رفع من Excel')),
              ])),
        for (final p in list) Padding(padding: const EdgeInsets.only(bottom: 10), child: _row(p)),
        // «‹ 1 2 … ›» and «١–١٠ من ٢٥ منتج» (one page: the count only)
        PageNav(
            page: page + 1,
            pages: pages,
            total: total,
            per: size,
            say: prods,
            onGo: (k) {
              page = k - 1;
              load(top: true);
            }),
      ]),
    );
  }

  Widget _row(Json p) {
    final s = Sb.of(context);
    final id = p.i('id'), on = picked.contains(id), off = p.n('old') > p.n('now'), hidden = p.s('status') != 'active';
    final cats = p.l('cats').map((x) => x is num ? x.toInt() : 0).toList();
    final sub = [
      cats.isNotEmpty ? cats.take(2).map(ShopSt.catName).where((x) => x.isNotEmpty).join('، ') : 'من غير قسم',
      if (p.i('vars') > 1) '${fmt(p.i('vars'))} مقاس/لون',
      if (p.i('sold') > 0) 'اتباع ${fmt(p.i('sold'))}',
      if (p.s('offer').isNotEmpty) 'عليه عرض: ${p.s('offer')}',
    ].where((x) => x.isNotEmpty).join(' · ');
    final stock = p['stock'];
    final n = stock is num ? stock.toInt() : null;
    final (stockText, stockColor) = n == null
        ? ('متاح', s.muted)
        : n <= 0
            ? (p.s('out') == 'order' ? 'بالطلب' : 'خلص', s.err)
            : (fmt(n), n <= 3 ? s.warn : s.ok);
    return Opacity(
      opacity: hidden ? .62 : 1,
      child: CardBox(
        padding: const EdgeInsets.fromLTRB(4, 8, 12, 8),
        border: on ? s.brand : null,
        color: on ? s.brand.withValues(alpha: .06) : null,
        onTap: () => edit(id),
        child: Row(children: [
          Checkbox(value: on, onChanged: (v) => setState(() => v == true ? picked.add(id) : picked.remove(id))),
          ProdPic(p.s('img'), size: 54),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(p.s('name'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 15)),
              const SizedBox(height: 2),
              Text(sub, maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.4)),
            ]),
          ),
          const SizedBox(width: 8),
          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            Text(mny(p.n('now')), style: const TextStyle(fontWeight: FontWeight.w700)),
            if (off) Text(mny(p.n('old')), style: TextStyle(color: s.muted, fontSize: 12, decoration: TextDecoration.lineThrough)),
            const SizedBox(height: 4),
            Pill(stockText, color: stockColor),
            if (hidden) ...[const SizedBox(height: 4), const Pill('مخفي')],
          ]),
        ]),
      ),
    );
  }

  Widget _selbar() {
    final s = Sb.of(context);
    Widget b(String t, VoidCallback f, {bool danger = false}) => Padding(padding: const EdgeInsetsDirectional.only(end: 8), child: SmallBtn(t, f, danger: danger));
    Future<void> run(Future<void> Function() f) async {
      try {
        await f();
      } catch (e) {
        if (mounted) toast(context, errText(e), error: true);
      }
    }

    return Material(
      color: s.card,
      elevation: 8,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(8, 8, 16, 8),
          child: Row(children: [
            IconButton(tooltip: 'شيل التعليم', icon: const Icon(Icons.close_rounded), onPressed: () => setState(picked.clear)),
            Text('${fmt(picked.length)} متعلّم', style: const TextStyle(fontWeight: FontWeight.w700)),
            const SizedBox(width: 10),
            Expanded(
              child: SingleChildScrollView(
                scrollDirection: Axis.horizontal,
                child: Row(children: [
                  b('أظهرهم', () => run(() => bulk('show'))),
                  b('أخفيهم', () => run(() => bulk('hide'))),
                  b('القسم', bulkCat),
                  b('السعر', bulkPrice),
                  b('الكمية', bulkStock),
                  b('تيكت وباركود', bulkTags),
                  b('امسحهم', bulkDel, danger: true),
                ]),
              ),
            ),
          ]),
        ),
      ),
    );
  }
}
