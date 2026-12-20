// «المنتجات» on /m/easyorders?tab=products — the web's EasyOrders data-pfp="products" (dashboard.html epOpen / epLoad / epPaint / epDetail;
// api/easyorders-products.ashx in EoProducts.cs; the user, 2026-12-13: «ضيف تاب المنتجات»): the Shopify tab's cards (shopify_products.dart)
// for EasyOrders — what each product sold in the period (30 / 90 days / all), search by name or SKU, ظاهر / مخفي, sort (زي ترتيب متجرك ·
// الأكثر مبيعًا · الأقل · خلصان الأول), 10 a page with page numbers. Read-only (the link reads products only): a tap opens the details
// sheet (each option's price and stock, the categories, the description, «شوفه في المتجر»); the edits are made in EasyOrders itself.
// plat 'salla' | 'zid': the same tab on their pages (2026-12-20), from api/app-products.ashx?src= (AppProducts.cs).
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../features/wa/widgets.dart' show PageNav;
import '../../ui/kit.dart';
import '../catalog/common.dart' show ProdPic, Sel;
import 'chat_kit.dart';
import 'pf_info.dart' show pfName;

(String, Map<String, String>) _api(String plat) => plat == 'easyorders' ? ('easyorders-products.ashx', const {}) : ('app-products.ashx', {'src': plat});
String _cur(String c) => c.isEmpty || c == 'EGP' || c == 'ج.م' ? 'ج.م' : c;
String _money(dynamic v, String c) => v is num ? '${fmt(v, 2)} ${_cur(c)}' : '';
String _price(Json x) => !x.has('min') ? '' : x.n('min') == x.n('max') ? _money(x['min'], x.s('cur')) : 'من ${_money(x['min'], x.s('cur'))} لـ ${_money(x['max'], x.s('cur'))}';
String _out(Json x) => x.b('stop') ? 'خلصان' : 'خلصان (والطلب لسه مفتوح)';

class EasyOrdersProducts extends StatefulWidget {
  final String plat;   // easyorders | salla | zid
  const EasyOrdersProducts({super.key, this.plat = 'easyorders'});
  @override
  State<EasyOrdersProducts> createState() => _EasyOrdersProductsState();
}

class _EasyOrdersProductsState extends State<EasyOrdersProducts> {
  String p = '30d', q = '', status = 'all', sort = 'store', err = '';
  Json? info;
  final rows = <Json>[];
  bool loading = false, notLinked = false;
  int seq = 0, page = 1;
  final _top = GlobalKey();

  bool get linked => Me.I.value.m(widget.plat).b('connected');
  String get sys => pfName(widget.plat);

  @override
  void initState() {
    super.initState();
    if (linked) _load();
  }

  /// one page of 10 (the server filters and sorts the whole catalog); a new search / filter / sort starts at page 1
  Future<void> _load({int to = 1}) async {
    final my = ++seq, turn = rows.isNotEmpty && to != page;
    setState(() {
      loading = true;
      err = '';
    });
    try {
      final r = asJson(await Api.I.get(_api(widget.plat).$1, q: {..._api(widget.plat).$2, 'p': p, 'status': status, 'sort': sort, 'page': '$to', if (q.isNotEmpty) 'q': q}));
      if (!mounted || my != seq) return;
      setState(() {
        info = r;
        notLinked = false;
        page = r.i('page', 1);
        rows
          ..clear()
          ..addAll(r.ls('products'));
      });
      final top = _top.currentContext;
      if (turn && top != null && top.mounted) Scrollable.ensureVisible(top, duration: const Duration(milliseconds: 250));   // a new page: back to the top of the list
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() {
        notLinked = e is ApiError && e.code == 'not_linked';
        err = errText(e);
      });
    } finally {
      if (mounted && my == seq) setState(() => loading = false);
    }
  }

  void _open(Json row) => showModalBottomSheet<void>(
      context: context, isScrollControlled: true, useSafeArea: true, showDragHandle: true, builder: (_) => _Details(plat: widget.plat, id: row.s('id'), period: p, salesCur: info?.s('cur') ?? ''));

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    if (!linked || notLinked) return PfNeed('منتجاتك بتظهر هنا بعد ما تربط متجرك على $sys.');
    final r = info;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      SearchBox(
          key: _top,
          hint: 'دوّر باسم المنتج أو الـ SKU',
          delay: const Duration(milliseconds: 450),
          initial: q,
          onChanged: (v) {
            if (v == q) return;
            q = v;
            _load();
          }),
      const SizedBox(height: 10),
      Row(children: [
        Expanded(
            child: Sel<String>('الحالة', status, const [('all', 'كل الحالات'), ('shown', 'ظاهر'), ('hidden', 'مخفي')], (v) {
          status = v;
          _load();
        })),
        const SizedBox(width: 8),
        Expanded(
            child: Sel<String>('الترتيب', sort, const [('store', 'زي ترتيب متجرك'), ('top', 'الأكثر مبيعًا'), ('low', 'الأقل مبيعًا'), ('out', 'خلصان الأول')], (v) {
          sort = v;
          _load();
        })),
      ]),
      const SizedBox(height: 8),
      Wrap(spacing: 8, children: [
        for (final e in const {'30d': '30 يوم', '90d': '90 يوم', 'all': 'من الأول'}.entries)
          ChoiceChip(
              label: Text(e.value),
              selected: p == e.key,
              showCheckmark: false,
              onSelected: (_) {
                if (p == e.key) return;
                setState(() => p = e.key);
                _load(to: page);   // the same page, the numbers for the new period
              }),
      ]),
      if (r != null && (r.b('partial') || r.b('plain')))
        Padding(
            padding: const EdgeInsets.only(top: 6),
            child: Text(
                r.b('partial') ? 'متجرك فيه منتجات كتير: البحث والترتيب على أول ${fmt(r.i('total'))} منتج بس.' : '$sys بعتت قايمة مختصرة، فممكن الصور أو الأنواع ماتظهرش كلها.',
                style: TextStyle(color: s.muted, fontSize: 12.5))),
      const SizedBox(height: 10),
      if (loading)
        const Padding(padding: EdgeInsets.all(24), child: Center(child: CircularProgressIndicator()))
      else if (err.isNotEmpty)
        Note(err, color: s.err, icon: '⚠️', action: TextButton(onPressed: _load, child: const Text('جرّب تاني')))
      else if (rows.isEmpty)
        EmptyState(q.isNotEmpty || status != 'all' ? 'مافيش منتجات بالبحث ده.' : 'مافيش منتجات في متجرك على $sys لسه.', icon: '📦')
      else ...[
        _grid(r!),
        PageNav(page: page, pages: r.i('pages', 1), total: r.i('total'), per: r.i('per', 10), say: (n) => '${fmt(n)} منتج', onGo: (pg) => _load(to: pg)),
      ],
      const SizedBox(height: 10),
      Text(widget.plat == 'easyorders' ? '✏️ تعديل المنتجات بيبقى من لوحة EasyOrders نفسها. التعديل بيظهر هنا في خلال 10 دقايق، أو على طول لو دوست «🔄 حدّث دلوقتي» في تاب «الربط».' : 'تعديل المنتجات بيبقى من لوحة $sys نفسها. التعديل بيظهر هنا لوحده بعد شوية.',
          style: TextStyle(color: s.muted, fontSize: 12.5)),
    ]);
  }

  /// cards side by side: two on a phone, more on a tablet; the cards of a line share its height
  Widget _grid(Json r) => LayoutBuilder(builder: (context, box) {
        final cols = (box.maxWidth / 210).floor().clamp(2, 5);
        return Column(children: [
          for (var i = 0; i < rows.length; i += cols)
            Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: IntrinsicHeight(
                child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  for (var k = 0; k < cols; k++) ...[
                    if (k > 0) const SizedBox(width: 8),
                    Expanded(child: i + k < rows.length ? _card(context, rows[i + k], r) : const SizedBox.shrink()),
                  ],
                ]),
              ),
            ),
        ]);
      });

  /// a card: the picture with ظاهر / مخفي, the name, price · stock · options, what it sold in the period, «التفاصيل»
  Widget _card(BuildContext context, Json x, Json r) {
    final s = Sb.of(context);
    final n = x.m('n'), price = _price(x);
    final out = x.b('tracks') && x.i('inv') <= 0;
    final sub = [if (x.b('tracks') && !out) 'المخزون ${fmt(x.i('inv'))}', if (x.i('variants') > 1) '${fmt(x.i('variants'))} أنواع'].join(' · ');
    final sold = n.i('orders') > 0 || n.i('returned') > 0;
    Widget chip(String t, Color c, {bool soft = false}) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
        decoration: BoxDecoration(color: soft ? s.soft : c.withValues(alpha: .12), borderRadius: BorderRadius.circular(99)),
        child: Text(t, style: TextStyle(color: c, fontSize: 12, fontWeight: soft ? FontWeight.w400 : FontWeight.w600)));
    final none = Center(child: Icon(Icons.inventory_2_outlined, color: s.muted, size: 36));
    return CardBox(
      onTap: () => _open(x),
      padding: EdgeInsets.zero,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Stack(children: [
          Container(
            height: 120,
            decoration: BoxDecoration(color: x.s('image').isEmpty ? s.soft : Colors.white, border: Border(bottom: BorderSide(color: s.line))),
            child: x.s('image').isEmpty
                ? none
                : Image.network(x.s('image'), fit: BoxFit.contain, cacheWidth: 480, errorBuilder: (_, _, _) => none, loadingBuilder: (c, child, p) => p == null ? child : Container(color: s.soft)),
          ),
          PositionedDirectional(
              top: 6,
              start: 6,
              child: DecoratedBox(
                  decoration: BoxDecoration(color: s.card, borderRadius: BorderRadius.circular(99)),
                  child: Pill(x.b('hidden') ? 'مخفي' : 'ظاهر', color: x.b('hidden') ? null : s.ok))),
        ]),
        Padding(
          padding: const EdgeInsets.fromLTRB(10, 8, 10, 0),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(x.s('title'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 14, height: 1.35)),
            if (price.isNotEmpty) ...[const SizedBox(height: 3), Text(price, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14))],
            if (sub.isNotEmpty || out)
              Padding(
                padding: const EdgeInsets.only(top: 2),
                child: Text.rich(
                    TextSpan(children: [
                      TextSpan(text: sub),
                      if (out) TextSpan(text: '${sub.isEmpty ? '' : ' · '}${_out(x)}', style: TextStyle(color: s.err, fontWeight: FontWeight.w600)),
                    ]),
                    style: TextStyle(color: s.muted, fontSize: 12.5)),
              ),
            const SizedBox(height: 6),
            Wrap(spacing: 4, runSpacing: 4, children: [
              if (sold) ...[
                chip('${fmt(n.i('orders'))} أوردر', s.ok),
                chip('${fmt(n.i('qty'))} قطعة', s.ok),
                chip(_money(n['sales'], r.s('cur')), s.ok),
                if (n.i('returned') > 0) chip('رجع ${fmt(n.i('returned'))}', s.err),
              ] else
                chip('مااتباعش في المدة دي', s.muted, soft: true),
            ]),
            if (n.s('last').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 4), child: Text('آخر بيع ${n.s('last')}', style: TextStyle(color: s.muted, fontSize: 11.5))),
          ]),
        ),
        const Spacer(),
        Padding(
          padding: const EdgeInsets.all(10),
          child: OutlinedButton.icon(
            onPressed: () => _open(x),
            icon: const Icon(Icons.visibility_outlined, size: 16),
            label: const Text('التفاصيل'),
            style: OutlinedButton.styleFrom(foregroundColor: s.brand, side: BorderSide(color: s.line), visualDensity: VisualDensity.compact),
          ),
        ),
      ]),
    );
  }
}

/// one product's details (?id=): the state, price, stock, SKU, categories, free shipping, what it sold; each option; the description
class _Details extends StatefulWidget {
  final String plat, id, period, salesCur;
  const _Details({required this.plat, required this.id, required this.period, required this.salesCur});
  @override
  State<_Details> createState() => _DetailsState();
}

class _DetailsState extends State<_Details> {
  Json? p;
  String err = '';

  @override
  void initState() {
    super.initState();
    _open();
  }

  Future<void> _open() async {
    setState(() => err = '');
    try {
      final d = asJson(await Api.I.get(_api(widget.plat).$1, q: {..._api(widget.plat).$2, 'id': widget.id, 'p': widget.period}));
      if (mounted) setState(() => p = d.m('product'));
    } catch (e) {
      if (mounted) setState(() => err = errText(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final x = p;
    if (x == null) {
      return Padding(
          padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
          child: err.isEmpty ? const Center(child: CircularProgressIndicator()) : Note(err, color: s.err, icon: '⚠️', action: TextButton(onPressed: _open, child: const Text('جرّب تاني'))));
    }
    final n = x.m('n'), vars = x.ls('vars'), cur = x.s('cur'), track = x.b('tracks');
    final cats = [if (x['cats'] is List) for (final c in x['cats'] as List) '$c'];
    String qty(dynamic q, [bool? count]) => !(count ?? track) ? 'مش بتتعدّ' : q is! num ? '—' : q > 0 ? fmt(q) : _out(x);
    final facts = <(String, String)>[
      ('الحالة', x.b('hidden') ? 'مخفي من المتجر' : 'ظاهر في المتجر'),
      ('السعر', vars.isNotEmpty ? _price(x) : x.has('min') ? '${_money(x['min'], cur)}${x['cmp'] is num ? ' (بدل ${_money(x['cmp'], cur)})' : ''}' : 'مش محدد'),
      ('المخزون', !track ? '${pfName(widget.plat)} مش بتعدّ كميته' : vars.isNotEmpty ? (x.i('inv') > 0 ? '${fmt(x.i('inv'))} قطعة في كل الأنواع' : _out(x)) : qty(x['qty'])),
      if (vars.isEmpty && x.s('sku').isNotEmpty) ('SKU', x.s('sku')),
      if (cats.isNotEmpty) ('القسم', cats.join('، ')),
      if (x.b('free')) ('الشحن', 'مجاني للمنتج ده'),
      (
        'اتباع منه',
        n.i('orders') > 0 || n.i('returned') > 0
            ? '${fmt(n.i('orders'))} أوردر · ${fmt(n.i('qty'))} قطعة · ${_money(n['sales'], widget.salesCur)}${n.i('returned') > 0 ? ' · رجع ${fmt(n.i('returned'))}' : ''}'
            : 'مااتباعش في المدة دي'
      ),
    ];
    return ListView(shrinkWrap: true, padding: const EdgeInsets.fromLTRB(16, 0, 16, 24), children: [
      Row(children: [
        ProdPic(x.s('image'), size: 48),
        const SizedBox(width: 10),
        Expanded(child: Text(x.s('title'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16))),
      ]),
      const SizedBox(height: 12),
      for (final f in facts)
        Padding(
          padding: const EdgeInsets.only(bottom: 6),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            SizedBox(width: 84, child: Text(f.$1, style: TextStyle(color: s.muted, fontSize: 13.5))),
            Expanded(child: Text(f.$2, style: const TextStyle(fontSize: 13.5))),
          ]),
        ),
      if (vars.isNotEmpty) ...[
        const SizedBox(height: 8),
        for (final v in vars)
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: CardBox(
              padding: const EdgeInsets.all(10),
              child: Row(children: [
                Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(v.s('label').isEmpty ? '—' : v.s('label'), style: const TextStyle(fontWeight: FontWeight.w600)),
                  if (v.s('sku').isNotEmpty) Text(v.s('sku'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12)),
                ])),
                Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
                  Text(v['price'] is num ? _money(v['price'], cur) : '—', style: const TextStyle(fontWeight: FontWeight.w700)),
                  if (v['cmp'] is num) Text(_money(v['cmp'], cur), style: TextStyle(color: s.muted, fontSize: 12, decoration: TextDecoration.lineThrough)),
                  Text('الكمية: ${qty(v['qty'], v['count'] is bool ? v.b('count') : null)}', style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ]),
            ),
          ),
      ],
      if (x.s('desc').isNotEmpty) ...[
        const SizedBox(height: 8),
        Container(
          padding: const EdgeInsets.all(10),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
          child: Text(x.s('desc'), style: const TextStyle(fontSize: 13.5, height: 1.7)),
        ),
      ],
      const SizedBox(height: 12),
      if (x.s('url').isNotEmpty)
        Align(
            alignment: AlignmentDirectional.centerStart,
            child: TextButton.icon(onPressed: () => openUrl(context, x.s('url')), icon: const Icon(Icons.storefront_outlined, size: 18), label: const Text('شوفه في المتجر')))
      else if (widget.plat == 'easyorders')
        Text('حط لينك متجرك في تاب «الربط» عشان يظهر لينك كل منتج.', style: TextStyle(color: s.muted, fontSize: 12.5)),
    ]);
  }
}
