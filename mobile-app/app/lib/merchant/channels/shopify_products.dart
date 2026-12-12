// «المنتجات» on /m/shopify?tab=products — the web's data-pfp="products" (dashboard.html spOpen / spLoad / spForm / spSave;
// api/shopify-products.ashx in ShopifyProducts.cs; the user, 2026-12-12): the store's live Shopify products with what each sold in
// the period (30 / 90 days / all), search by name or SKU, status, sort (الأحدث · الأكثر مبيعًا · الأقل · خلصان الأول); cards side by side, 10 a page
// with page numbers (PageNav; the user, 2026-12-12: «اعمل pagination 10 items واعملها شكل كاردز جنب بعض»). A tap opens the edit sheet: name, description (plain text), status, each variant's price / old price / stock (the location when the
// shop has several). Read-only links say why; Sellybot's own app without the edit scopes gets «حدّث الصلاحيات» (POST reauth -> url).
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../features/wa/widgets.dart' show PageNav;
import '../../ui/kit.dart';
import '../catalog/common.dart' show ProdPic, Sel;
import 'chat_kit.dart';

const _st = {'active': 'ظاهر', 'draft': 'مسودة', 'archived': 'متأرشف', 'unlisted': 'مش ظاهر في القوايم'};
const _api = 'shopify-products.ashx';
String _cur(String c) => c.isEmpty || c == 'EGP' || c == 'ج.م' ? 'ج.م' : c;
String _money(dynamic v, String c) => v is num ? '${fmt(v, 2)} ${_cur(c)}' : '';

/// "٤٥٠" / "450.5" / "1,200" -> "450.5"; null = not a price (two decimals at most)
String? _num(String s) {
  var t = s.trim().replaceAllMapped(RegExp('[٠-٩]'), (m) => '${'٠١٢٣٤٥٦٧٨٩'.indexOf(m[0]!)}').replaceAll('٫', '.').replaceAll(RegExp('[,٬]'), '');
  return RegExp(r'^\d+(\.\d{1,2})?$').hasMatch(t) ? t : null;
}

String _plain(dynamic v) => v is num ? (v == v.roundToDouble() ? v.round().toString() : v.toString()) : '';

class ShopifyProducts extends StatefulWidget {
  const ShopifyProducts({super.key});
  @override
  State<ShopifyProducts> createState() => _ShopifyProductsState();
}

class _ShopifyProductsState extends State<ShopifyProducts> {
  String p = '30d', q = '', status = 'all', sort = 'new', err = '';
  Json? info;
  final rows = <Json>[];
  bool loading = false, notLinked = false;
  int seq = 0, page = 1;
  final _top = GlobalKey();

  bool get full => Me.I.value.m('shopify').b('full');

  @override
  void initState() {
    super.initState();
    if (full) _load();
  }

  /// one page of 10 (the server filters and sorts the whole catalog); a new search / filter / sort starts at page 1
  Future<void> _load({int to = 1}) async {
    final my = ++seq, turn = rows.isNotEmpty && to != page;
    setState(() {
      loading = true;
      err = '';
    });
    try {
      final r = asJson(await Api.I.get(_api, q: {'p': p, 'status': status, 'sort': sort, 'page': '$to', if (q.isNotEmpty) 'q': q}));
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

  Future<void> _reauth() async {
    final r = asJson(await Api.I.post(_api, {'action': 'reauth'}));
    if (mounted && r.s('url').isNotEmpty) await openUrl(context, r.s('url'));
  }

  Future<void> _edit(Json row) async {
    final res = await showModalBottomSheet<Json>(
        context: context, isScrollControlled: true, useSafeArea: true, showDragHandle: true, builder: (_) => _EditSheet(id: row.s('id'), period: p, shopCur: info?.s('shopCur') ?? ''));
    if (res == null || !mounted) return;
    final i = rows.indexWhere((x) => x.s('id') == row.s('id'));
    if (i >= 0) setState(() => rows[i] = res);
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    if (!full || notLinked) return const PfNeed('منتجاتك بتظهر هنا بعد الربط الكامل مع Shopify.');
    final r = info;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      if (r != null && (!r.b('canEdit') || !r.b('canStock'))) ...[_rights(r), const SizedBox(height: 12)],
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
            child: Sel<String>('الحالة', status, const [('all', 'كل الحالات'), ('active', 'ظاهر'), ('draft', 'مسودة'), ('archived', 'متأرشف')], (v) {
          status = v;
          _load();
        })),
        const SizedBox(width: 8),
        Expanded(
            child: Sel<String>('الترتيب', sort, const [('new', 'الأحدث'), ('top', 'الأكثر مبيعًا'), ('low', 'الأقل مبيعًا'), ('out', 'خلصان الأول')], (v) {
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
      if (r != null && r.b('partial'))
        Padding(
            padding: const EdgeInsets.only(top: 6),
            child: Text('متجرك فيه منتجات كتير: البحث والترتيب على أول ${fmt(r.i('total'))} منتج بس.', style: TextStyle(color: s.muted, fontSize: 12.5))),
      const SizedBox(height: 10),
      if (loading)
        const Padding(padding: EdgeInsets.all(24), child: Center(child: CircularProgressIndicator()))
      else if (err.isNotEmpty)
        Note(err, color: s.err, icon: '⚠️', action: TextButton(onPressed: _load, child: const Text('جرّب تاني')))
      else if (rows.isEmpty)
        EmptyState(q.isNotEmpty || status != 'all' ? 'مافيش منتجات بالبحث ده.' : 'مافيش منتجات في متجرك على Shopify لسه.', icon: '📦')
      else ...[
        _grid(r!),
        PageNav(page: page, pages: r.i('pages', 1), total: r.i('total'), per: r.i('per', 10), say: (n) => '${fmt(n)} منتج', onGo: (pg) => _load(to: pg)),
      ],
    ]);
  }

  Widget _rights(Json r) {
    final ro = !r.b('canEdit');
    final text = r.b('own')
        ? 'أبلكيشن Sellybot على متجرك محتاج صلاحية ${ro ? 'تعديل المنتجات' : 'تعديل الكميات'}. دوس «حدّث الصلاحيات» ووافق في Shopify، وارجع هنا.'
        : 'الربط اللي على متجرك بيقرا المنتجات بس. التعديل من هنا بيشتغل مع أبلكيشن Sellybot على Shopify: اطلبه من تاب «الربط» وهيوصلك لينك التسطيب على الواتساب.';
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Note('${ro ? 'بتشوف منتجاتك بس' : 'تقدر تعدّل الاسم والسعر، بس مش الكمية'}: $text', icon: ro ? '👀' : '✏️'),
      if (r.b('reauth')) ...[const SizedBox(height: 8), Align(alignment: AlignmentDirectional.centerStart, child: BusyButton('حدّث الصلاحيات', icon: Icons.lock_open_rounded, onPressed: _reauth))],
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

  /// a card: the picture with its state, the name, price · stock · variants, what it sold in the period, «تعديل»
  Widget _card(BuildContext context, Json x, Json r) {
    final s = Sb.of(context);
    final n = x.m('n'), cur = r.s('shopCur'), edit = r.b('canEdit');
    final price = !x.has('min') ? '' : x.n('min') == x.n('max') ? _money(x['min'], cur) : 'من ${_money(x['min'], cur)} لـ ${_money(x['max'], cur)}';
    final out = x.b('tracks') && x.i('inv') <= 0;
    final sub = [if (x.b('tracks') && !out) 'المخزون ${fmt(x.i('inv'))}', if (x.i('variants') > 1) '${fmt(x.i('variants'))} أنواع'].join(' · ');
    final sold = n.i('orders') > 0 || n.i('returned') > 0;
    Widget chip(String t, Color c, {bool soft = false}) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 2),
        decoration: BoxDecoration(color: soft ? s.soft : c.withValues(alpha: .12), borderRadius: BorderRadius.circular(99)),
        child: Text(t, style: TextStyle(color: c, fontSize: 12, fontWeight: soft ? FontWeight.w400 : FontWeight.w600)));
    final none = Center(child: Icon(Icons.inventory_2_outlined, color: s.muted, size: 36));
    return CardBox(
      onTap: () => _edit(x),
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
                  child: Pill(_st[x.s('status')] ?? x.s('status'), color: x.s('status') == 'active' ? s.ok : null))),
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
                      if (out) TextSpan(text: '${sub.isEmpty ? '' : ' · '}خلصان', style: TextStyle(color: s.err, fontWeight: FontWeight.w600)),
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
            onPressed: () => _edit(x),
            icon: Icon(edit ? Icons.edit_outlined : Icons.visibility_outlined, size: 16),
            label: Text(edit ? 'تعديل' : 'التفاصيل'),
            style: OutlinedButton.styleFrom(foregroundColor: s.brand, side: BorderSide(color: s.line), visualDensity: VisualDensity.compact),
          ),
        ),
      ]),
    );
  }
}

/// one product: loads ?id= (and &loc=), saves with POST {action:"edit"}; pops with the refreshed row
class _EditSheet extends StatefulWidget {
  final String id, period, shopCur;
  const _EditSheet({required this.id, required this.period, required this.shopCur});
  @override
  State<_EditSheet> createState() => _EditSheetState();
}

class _VarCtl {
  final Json v;
  final price = TextEditingController(), cmp = TextEditingController(), qty = TextEditingController();
  _VarCtl(this.v, bool canStock) {
    price.text = _plain(v['price']);
    cmp.text = _plain(v['cmp']);
    final q = canStock ? v['avail'] : v['qty'];
    qty.text = q is num ? q.round().toString() : '';
  }
  void dispose() {
    price.dispose();
    cmp.dispose();
    qty.dispose();
  }
}

class _EditSheetState extends State<_EditSheet> {
  Json? r;
  String err = '', msg = '', status = 'active';
  bool stale = false;
  final title = TextEditingController(), desc = TextEditingController();
  List<_VarCtl> vars = [];

  @override
  void initState() {
    super.initState();
    _open();
  }

  @override
  void dispose() {
    title.dispose();
    desc.dispose();
    for (final v in vars) {
      v.dispose();
    }
    super.dispose();
  }

  Future<void> _open([String? loc]) async {
    setState(() {
      err = '';
      msg = '';
      stale = false;
    });
    try {
      final d = asJson(await Api.I.get(_api, q: {'id': widget.id, 'loc': ?loc}));
      if (!mounted) return;
      final p = d.m('product');
      for (final v in vars) {
        v.dispose();
      }
      setState(() {
        r = d;
        title.text = p.s('title');
        desc.text = p.s('text');
        status = _st.containsKey(p.s('status')) && p.s('status') != 'unlisted' ? p.s('status') : 'active';
        vars = [for (final v in p.ls('variants')) _VarCtl(v, d.b('canStock'))];
      });
    } catch (e) {
      if (mounted) setState(() => err = errText(e));
    }
  }

  bool _qtyOk(Json v) => r!.b('canStock') && v.b('tracked') && v['avail'] is num;

  Future<void> _save() async {
    final d = r!, p = d.m('product');
    final body = <String, dynamic>{'action': 'edit', 'id': p.s('id'), 'p': widget.period};
    final t = title.text.trim();
    if (t.isEmpty) return setState(() => msg = 'اسم المنتج مايبقاش فاضي.');
    if (t != p.s('title')) body['title'] = t;
    if (desc.text.trim() != p.s('text').trim()) body['description'] = desc.text;
    if (status != p.s('status')) body['status'] = status.toUpperCase();
    final list = <Json>[];
    for (final c in vars) {
      final v = c.v, o = <String, dynamic>{'id': v.s('id')};
      final pr = _num(c.price.text);
      if (pr == null) return setState(() => msg = 'السعر لازم يبقى رقم (صفر أو أكتر).');
      if (v['price'] is! num || double.parse(pr) != v.n('price')) o['price'] = pr;
      final cm = c.cmp.text.trim();
      if (cm.isEmpty) {
        if (v['cmp'] != null) o['compareAtPrice'] = null;
      } else {
        final x = _num(cm);
        if (x == null) return setState(() => msg = 'السعر قبل الخصم لازم يبقى رقم، أو سيبه فاضي.');
        if (v['cmp'] is! num || double.parse(x) != v.n('cmp')) o['compareAtPrice'] = x;
      }
      if (_qtyOk(v)) {
        final x = _num(c.qty.text);
        if (x == null || x.contains('.')) return setState(() => msg = 'الكمية لازم تبقى رقم صحيح.');
        final was = (v['avail'] as num).round();
        if (int.parse(x) != was) {
          o['qty'] = int.parse(x);
          o['from'] = was;
          if (d.s('loc').isNotEmpty) o['loc'] = d.s('loc');
        }
      }
      if (o.length > 1) list.add(o);
    }
    if (list.isNotEmpty) body['variants'] = list;
    if (body.length <= 3) return setState(() => msg = 'مافيش حاجة اتغيرت عشان تتحفظ.');
    if (body['status'] == 'ARCHIVED' &&
        !await confirm(context, title: 'تأرشف «${p.s('title')}»؟', body: 'المنتج هيختفي من متجرك على Shopify، والمساعد مش هيعرضه على الزباين. تقدر ترجّعه بعدين من هنا.', ok: 'أرشفه', cancel: 'سيبه', danger: true)) {
      return;
    }
    setState(() {
      msg = '';
      stale = false;
    });
    try {
      final res = asJson(await Api.I.post(_api, body));
      if (!mounted) return;
      toast(context, 'اتحفظ في Shopify ✓');
      Navigator.pop(context, res.mOrNull('product'));
    } catch (e) {
      if (!mounted) return;
      setState(() {
        msg = errText(e);
        stale = e is ApiError && e.code == 'stale';
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final d = r;
    final kb = MediaQuery.of(context).viewInsets.bottom;
    if (d == null) {
      return Padding(
          padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
          child: err.isEmpty ? const Center(child: CircularProgressIndicator()) : Note(err, color: s.err, icon: '⚠️', action: TextButton(onPressed: _open, child: const Text('جرّب تاني'))));
    }
    final p = d.m('product'), ro = !d.b('canEdit'), locs = d.ls('locations');
    final one = vars.length == 1 && vars.first.v.s('title').toLowerCase() == 'default title';
    return Padding(
      padding: EdgeInsets.only(bottom: kb),
      child: ListView(shrinkWrap: true, padding: const EdgeInsets.fromLTRB(16, 0, 16, 24), children: [
        Row(children: [
          ProdPic(p.s('image'), size: 48),
          const SizedBox(width: 10),
          Expanded(child: Text(p.s('title'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16))),
        ]),
        const SizedBox(height: 14),
        Field(title, 'اسم المنتج', maxLength: 255, enabled: !ro),
        const SizedBox(height: 8),
        Field(desc, 'الوصف', multiline: true, enabled: !ro),
        if (p.b('rich'))
          Padding(
              padding: const EdgeInsets.only(top: 6),
              child: Text('الوصف ده فيه تنسيق (صور أو جداول أو لينكات). لو عدّلته من هنا هيتحفظ كلام عادي من غير التنسيق، فالأحسن تعدّله من Shopify.',
                  style: TextStyle(color: s.muted, fontSize: 12.5))),
        const SizedBox(height: 12),
        IgnorePointer(
            ignoring: ro,
            child: Sel<String>('الحالة', status, const [('active', 'ظاهر في المتجر'), ('draft', 'مسودة (مستخبي)'), ('archived', 'متأرشف')], (v) => setState(() => status = v))),
        if (d.b('canStock') && locs.length > 1) ...[
          const SizedBox(height: 12),
          Sel<String>('الفرع (الكمية بتاعته)', d.s('loc'), [for (final l in locs) (l.s('id'), l.s('name'))], (v) => _open(v)),
        ],
        const SizedBox(height: 12),
        for (final c in vars) _variant(context, c, one, ro),
        if (p.i('count') > vars.length) Text('بيظهر أول ${fmt(vars.length)} نوع بس، والباقي تعدّله من Shopify.', style: TextStyle(color: s.muted, fontSize: 12.5)),
        if (msg.isNotEmpty) ...[
          const SizedBox(height: 10),
          Note(msg, color: s.err, icon: '⚠️', action: stale ? TextButton(onPressed: () => _open(d.s('loc').isEmpty ? null : d.s('loc')), child: const Text('هات الكمية الجديدة')) : null),
        ],
        const SizedBox(height: 14),
        if (!ro) BusyButton('احفظ في Shopify', icon: Icons.save_outlined, expand: true, onPressed: _save),
        const SizedBox(height: 8),
        Wrap(spacing: 8, children: [
          if (p.s('admin').isNotEmpty) TextButton.icon(onPressed: () => openUrl(context, p.s('admin')), icon: const Icon(Icons.open_in_new_rounded, size: 18), label: const Text('افتحه في Shopify')),
          if (p.s('url').isNotEmpty) TextButton.icon(onPressed: () => openUrl(context, p.s('url')), icon: const Icon(Icons.storefront_outlined, size: 18), label: const Text('شوفه في المتجر')),
        ]),
      ]),
    );
  }

  Widget _variant(BuildContext context, _VarCtl c, bool one, bool ro) {
    final s = Sb.of(context);
    final v = c.v, qOk = _qtyOk(v);
    final why = qOk ? '' : !v.b('tracked') ? 'Shopify مش بتعدّ كمية النوع ده (Track quantity مقفول).' : !r!.b('canStock') ? 'تعديل الكمية محتاج صلاحية من Shopify.' : 'النوع ده مش متسجل في الفرع ده.';
    const num = TextInputType.numberWithOptions(decimal: true);
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: CardBox(
        padding: const EdgeInsets.all(10),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          if (!one) Padding(padding: const EdgeInsets.only(bottom: 8), child: Text(v.s('sku').isEmpty ? v.s('title') : '${v.s('title')} · ${v.s('sku')}', style: const TextStyle(fontWeight: FontWeight.w600))),
          Row(children: [
            Expanded(child: Field(c.price, 'السعر', keyboard: num, enabled: !ro, dir: TextDirection.ltr)),
            const SizedBox(width: 8),
            Expanded(child: Field(c.cmp, 'قبل الخصم', hint: 'مافيش', keyboard: num, enabled: !ro, dir: TextDirection.ltr)),
            const SizedBox(width: 8),
            Expanded(child: Field(c.qty, 'الكمية', keyboard: TextInputType.number, enabled: !ro && qOk, dir: TextDirection.ltr)),
          ]),
          if (why.isNotEmpty && !ro) Padding(padding: const EdgeInsets.only(top: 6), child: Text(why, style: TextStyle(color: s.muted, fontSize: 12))),
        ]),
      ),
    );
  }
}
