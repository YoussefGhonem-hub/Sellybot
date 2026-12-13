// The small choosers the orders screens open as bottom sheets:
//   pickProduct   SB.prods({one: true}): the store's products by name (GET products {q, page})
//   pickVariant   one size of a product (GET product {id}): the phone order's and the edit's sheet
//   pickGov       the governorates of SB.geo
//   askReason     sell.js reason(): why cancelled / returned, and «رجّع الكمية للمخزون»
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';

// ---------------------------------------------------------------- a product

/// one of the store's products ({id, name, now, img, ...}); null = cancelled
Future<Json?> pickProduct(BuildContext context, {String title = 'ضيف منتج'}) => showModalBottomSheet<Json>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      showDragHandle: true,
      builder: (_) => _ProductSheet(title: title),
    );

class _ProductSheet extends StatefulWidget {
  final String title;
  const _ProductSheet({required this.title});
  @override
  State<_ProductSheet> createState() => _ProductSheetState();
}

class _ProductSheetState extends State<_ProductSheet> {
  String q = '';
  int page = 0, seq = 0, total = 0, size = 50;
  List<Json>? list;
  bool more = false;
  String? err;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load({bool next = false}) async {
    final n = ++seq;
    try {
      final r = asJson(await Api.I.get('shop.ashx', q: {'a': 'products', 'q': q, 'page': '${next ? page + 1 : 0}', 'cat': '0', 'per': '50'}));
      if (n != seq || !mounted) return;
      setState(() {
        page = next ? page + 1 : 0;
        total = r.i('total');
        size = r.i('size', 50);
        list = [if (next) ...?list, ...r.ls('list')];
        more = total > (page + 1) * size;
        err = null;
      });
    } catch (e) {
      if (n == seq && mounted) setState(() => err = errText(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SizedBox(
      height: MediaQuery.of(context).size.height * .8,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Padding(padding: const EdgeInsets.fromLTRB(20, 0, 20, 8), child: Text(widget.title, style: Theme.of(context).textTheme.titleMedium)),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: 16),
          child: SearchBox(
              hint: 'دوّر باسم المنتج',
              onChanged: (v) {
                q = v;
                _load();
              }),
        ),
        const SizedBox(height: 8),
        Expanded(
          child: err != null && list == null
              ? ErrorState(message: err!, onRetry: _load)
              : list == null
                  ? const Center(child: CircularProgressIndicator())
                  : list!.isEmpty
                      ? EmptyState(q.isEmpty ? 'لسه مفيش منتجات في متجرك.' : 'مفيش منتجات بالاسم ده.', icon: '📦')
                      : ListView(padding: const EdgeInsets.only(bottom: 24), children: [
                          for (final x in list!)
                            ListTile(
                              leading: PicThumb(x.s('img'), size: 42),
                              title: Text(x.s('name')),
                              subtitle: Text(egp(x.n('now')), style: TextStyle(color: s.muted)),
                              trailing: x.has('stock') && x.i('stock') <= 0 ? Pill('خلص', color: s.err) : null,
                              onTap: () => Navigator.pop(context, x),
                            ),
                          if (more) Center(child: TextButton(onPressed: () => _load(next: true), child: const Text('المزيد'))),
                        ]),
        ),
      ]),
    );
  }
}

/// a line for an order: the product's size picked, with its price and picture.
/// [forEdit] = the edit's words (a size that ran out says «خلص») and only one active size adds by itself; the phone order adds a product with
/// one size or none at once, like desk.js
Future<Json?> pickLine(BuildContext context, {required String title, bool forEdit = false}) async {
  final x = await pickProduct(context, title: title);
  if (x == null || !context.mounted) return null;
  Json f;
  try {
    f = asJson(await Api.I.get('shop.ashx', q: {'a': 'product', 'id': '${x.i('id')}'}));
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
    return null;
  }
  final all = f.ls('vars'), vs = all.where((v) => v.b('active')).toList();
  final track = f.b('track');
  num priceOf(Json v) => v['price'] == null ? (forEdit ? x.n('now') : f.n('price')) : v.n('price');
  Json? v;
  if (forEdit ? vs.length == 1 : vs.length <= 1) {
    v = vs.firstOrNull ?? all.firstOrNull;
  } else {
    if (!context.mounted) return null;
    v = await pickFrom<Json>(context,
        title: f.s('name'),
        items: vs,
        label: (v) => v.ss('o').join(' / '),
        sub: (v) => forEdit ? (track ? (v.i('stock') > 0 ? 'باقي ${fmt(v.i('stock'))}' : 'خلص') : '') : '${egp(priceOf(v))} · ${track ? 'باقي ${fmt(v.i('stock'))}' : 'متاح'}');
  }
  if (v == null) return null;
  final imgs = f.ls('images');
  return {
    'v': v.i('id'),
    'p': f.i('id'),
    'name': f.s('name'),
    'opts': v.ss('o').join(' / '),
    'q': 1,
    'price': priceOf(v),
    'full': 0,
    'off': 0,
    'sku': v.s('sku'),
    'img': imgs.isEmpty ? '' : imgs.first.s('small'),
    'x': '',
  };
}

// ---------------------------------------------------------------- a governorate

Future<int?> pickGov(BuildContext context, List<Json> geo, int selected) async {
  final g = await pickFrom<Json>(context, title: 'المحافظة', items: geo, label: (g) => g.ss('n').firstOrNull ?? '', selected: geo.where((g) => g.i('id') == selected).firstOrNull);
  return g?.i('id');
}

/// a field that looks like the others and opens [onTap] (a governorate, a day)
class TapField extends StatelessWidget {
  final String label, value;
  final VoidCallback onTap;
  final Widget? trailing;
  const TapField({super.key, required this.label, required this.value, required this.onTap, this.trailing});
  @override
  Widget build(BuildContext context) => InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(12),
        child: InputDecorator(
          decoration: InputDecoration(labelText: label, suffixIcon: trailing ?? const Icon(Icons.expand_more_rounded)),
          child: Text(value.isEmpty ? '—' : value),
        ),
      );
}

// ---------------------------------------------------------------- why cancelled / returned

/// {reason, restock} or null when the owner changed their mind
Future<Json?> askReason(BuildContext context, String to) => showModalBottomSheet<Json>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      showDragHandle: true,
      builder: (_) => _ReasonSheet(to: to),
    );

class _ReasonSheet extends StatefulWidget {
  final String to;
  const _ReasonSheet({required this.to});
  @override
  State<_ReasonSheet> createState() => _ReasonSheetState();
}

class _ReasonSheetState extends State<_ReasonSheet> {
  final c = TextEditingController();
  bool restock = true;
  bool get cancel => widget.to == 'cancelled';
  @override
  void dispose() {
    c.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 0, 20, 20 + MediaQuery.of(context).viewInsets.bottom),
      child: SingleChildScrollView(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
          Text(cancel ? 'سبب الإلغاء' : 'سبب الرجوع', style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 12),
          Wrap(spacing: 8, runSpacing: 8, children: [
            for (final x in cancel ? cancelReasons : returnReasons)
              ChoiceChip(
                label: Text(x),
                selected: c.text == x,
                showCheckmark: false,
                onSelected: (_) => setState(() => c.text = x),
              ),
          ]),
          const SizedBox(height: 12),
          Field(c, 'أو اكتب السبب', maxLength: 120, onChanged: (_) => setState(() {})),
          SwitchRow(title: 'رجّع الكمية للمخزون', sub: cancel ? null : 'شيلها لو المنتج رجع تالف', value: restock, onChanged: (v) => setState(() => restock = v)),
          const SizedBox(height: 8),
          FilledButton(
            style: FilledButton.styleFrom(backgroundColor: s.err),
            onPressed: () => Navigator.pop(context, <String, dynamic>{'reason': c.text.trim(), 'restock': restock}),
            child: Text(cancel ? 'الغي الأوردر' : 'سجّله مرتجع'),
          ),
        ]),
      ),
    );
  }
}

/// a number stepper (− n +)
class Stepper1 extends StatelessWidget {
  final int value;
  final VoidCallback? onLess, onMore;
  const Stepper1({super.key, required this.value, this.onLess, this.onMore});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      decoration: BoxDecoration(border: Border.all(color: s.line), borderRadius: BorderRadius.circular(99)),
      child: Row(mainAxisSize: MainAxisSize.min, children: [
        IconButton(visualDensity: VisualDensity.compact, tooltip: 'قلّل', onPressed: onLess, icon: const Icon(Icons.remove_rounded, size: 18)),
        Text(fmt(value), style: const TextStyle(fontWeight: FontWeight.w700)),
        IconButton(visualDensity: VisualDensity.compact, tooltip: 'زوّد', onPressed: onMore, icon: const Icon(Icons.add_rounded, size: 18)),
      ]),
    );
  }
}
