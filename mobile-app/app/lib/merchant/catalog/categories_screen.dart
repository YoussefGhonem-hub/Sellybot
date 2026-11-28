// Phase 7: «🗂️ الأقسام», the web's V.cats (shop-admin/catalog.js). The categories are the state's (GET state), two levels:
//   - the order by dragging the dots (cat-sort {ids}: each main one, then its subs), «+ قسم فرعي», «المنتجات», a tap to edit
//   - «أقسام جاهزة» (cat-ready {biz}, a store with its activity picked), «✨ رتّب منتجاتك في أقسام» (cats-ai, from 2 products)
//   CategoryScreen      cat-save {the category} / cat-del {id}: names, the parent, the picture and the cover, the switches, a time or link only,
//                       a size chart for the whole category, «شكله في جوجل»
//   CatProductsScreen   GET cat&id= then cat-products {id, ids, pins}: the order by dragging, the pin puts it first
//   CatsAiScreen        cats-ai {all} → {cats: [{id, name, en, items}], left}: the owner reads, renames, takes out; then cat-save + prod-bulk cat
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';
import 'product_parts.dart';

class CategoriesScreen extends StatefulWidget {
  const CategoriesScreen({super.key});
  @override
  State<CategoriesScreen> createState() => _CategoriesScreenState();
}

class _CategoriesScreenState extends State<CategoriesScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  Future<void> open(String path) async {
    await context.push(path);
    if (!mounted) return;
    try {
      await ShopSt.load();
    } catch (_) {}
    if (mounted) setState(() {});
  }

  /// the web's save(): every main one, then its subs, in the order on the screen
  Future<void> sort(List<int> ids) async {
    // drawn in the new order at once
    final by = {for (final k in ShopSt.cats) k.i('id'): k};
    ShopSt.state.value = {...ShopSt.st, 'cats': [for (final i in ids) if (by[i] != null) by[i]]};
    setState(() {});
    try {
      await shopPost('cat-sort', {'ids': ids});
      if (mounted) toast(context, 'الترتيب اتحفظ');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
      try {
        await ShopSt.load();
      } catch (_) {}
    }
    if (mounted) setState(() {});
  }

  List<int> order(List<Json> tops) => [for (final k in tops) ...[k.i('id'), for (final s in ShopSt.subsOf(k.i('id'))) s.i('id')]];

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'الأقسام',
      actions: [IconButton(tooltip: 'قسم جديد', icon: const Icon(Icons.add_rounded), onPressed: () => open('/m/categories/0'))],
      body: LoadView<Json>(
        key: key,
        load: ShopSt.load,
        builder: (context, _, reload) {
          final tops = ShopSt.tops;
          final biz = ShopSt.st.s('biz');
          final head = Padding(
            key: const ValueKey('head'),
            padding: const EdgeInsets.only(bottom: 12),
            child: Gap([
              Text('اسحب من النقط عشان ترتّبهم زي ما هيظهروا في المتجر.', style: TextStyle(color: Sb.of(context).muted)),
              Wrap(spacing: 8, runSpacing: 8, children: [
                if (ShopSt.products >= 2) SmallBtn('✨ رتّب منتجاتك في أقسام', () => open('/m/categories/ai')),
                if (biz.isNotEmpty && biz != 'other')
                  BusyButton('أقسام جاهزة', ghost: true, onPressed: () async {
                    await shopPost('cat-ready', {'biz': biz});
                    if (!context.mounted) return;
                    toast(context, 'اتضافوا ✅ عدّل اللي مش عاجبك.');
                    setState(() {});
                  }),
                FilledButton.icon(onPressed: () => open('/m/categories/0'), icon: const Icon(Icons.add_rounded), label: const Text('قسم جديد')),
              ]),
            ], gap: 10),
          );
          if (tops.isEmpty) {
            return ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 96), children: [head, const EmptyState('الأقسام بتسهّل على الزبون\nابدأ بأقسام جاهزة لنشاطك أو اعمل أقسامك.', icon: '🗂️')]);
          }
          return ReorderableListView.builder(
            padding: const EdgeInsets.fromLTRB(16, 8, 16, 96),
            buildDefaultDragHandles: false,
            header: head,
            itemCount: tops.length,
            onReorderItem: (a, b) {
              final l = [...tops];
              l.insert(b, l.removeAt(a));
              sort(order(l));
            },
            itemBuilder: (context, i) => Padding(key: ValueKey('t${tops[i].i('id')}'), padding: const EdgeInsets.only(bottom: 10), child: _group(tops, i)),
          );
        },
      ),
    );
  }

  Widget _group(List<Json> tops, int i) {
    final k = tops[i], subs = ShopSt.subsOf(k.i('id'));
    return CardBox(
      padding: const EdgeInsets.fromLTRB(4, 6, 10, 6),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        _row(k, ReorderableDragStartListener(index: i, child: const _Grip())),
        if (subs.isNotEmpty)
          Padding(
            padding: const EdgeInsetsDirectional.only(start: 22),
            child: ReorderableListView.builder(
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              buildDefaultDragHandles: false,
              itemCount: subs.length,
              onReorderItem: (a, b) {
                final l = [...subs];
                l.insert(b, l.removeAt(a));
                sort([for (final t in tops) ...[t.i('id'), for (final s in (t.i('id') == k.i('id') ? l : ShopSt.subsOf(t.i('id')))) s.i('id')]]);
              },
              itemBuilder: (_, j) => KeyedSubtree(key: ValueKey('s${subs[j].i('id')}'), child: _row(subs[j], ReorderableDragStartListener(index: j, child: const _Grip()))),
            ),
          ),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: TextButton.icon(onPressed: () => open('/m/categories/0?parent=${k.i('id')}'), icon: const Icon(Icons.add_rounded, size: 18), label: const Text('قسم فرعي')),
        ),
      ]),
    );
  }

  Widget _row(Json k, Widget grip) {
    final s = Sb.of(context);
    final sub = '${prods(k.i('count'))}${k.b('hidden') ? ' · مخفي' : ''}${k.b('inHome') || k.i('parent') > 0 ? '' : ' · مش في الرئيسية'}';
    return Opacity(
      opacity: k.b('hidden') ? .62 : 1,
      child: Row(children: [
        grip,
        ProdPic(ShopSt.src(k.s('image')), size: 40, radius: 8),
        const SizedBox(width: 10),
        Expanded(
          child: InkWell(
            onTap: () => open('/m/categories/${k.i('id')}'),
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 8),
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(k.s('name'), style: const TextStyle(fontWeight: FontWeight.w600)),
                Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5)),
              ]),
            ),
          ),
        ),
        SmallBtn('المنتجات', () => open('/m/categories/${k.i('id')}/products')),
      ]),
    );
  }
}

class _Grip extends StatelessWidget {
  const _Grip();
  @override
  Widget build(BuildContext context) => Padding(padding: const EdgeInsets.all(8), child: Icon(Icons.drag_indicator_rounded, color: Sb.of(context).muted));
}

// ================= one category =================
class CategoryScreen extends StatefulWidget {
  final int id, parent;
  const CategoryScreen({super.key, required this.id, this.parent = 0});
  @override
  State<CategoryScreen> createState() => _CategoryScreenState();
}

class _CategoryScreenState extends State<CategoryScreen> {
  late final ed = Ed(setState);
  Json? k;
  Object? err;

  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() async {
    try {
      if (ShopSt.st.isEmpty || widget.id > 0 && !ShopSt.cats.any((x) => x.i('id') == widget.id)) await ShopSt.load();
      final had = ShopSt.cats.where((x) => x.i('id') == widget.id).firstOrNull;
      if (widget.id > 0 && had == null) fail('القسم ده مش موجود.');
      final d = had != null
          ? copyJson(had)
          : <String, dynamic>{
              'id': 0, 'name': '', 'nameEn': '', 'parent': widget.parent, 'descr': '', 'descrEn': '', 'image': '', 'cover': '', 'hidden': false, 'inMenu': true, 'inHome': true, 'slug': '', 'metaTitle': '',
              'metaDesc': '', 'guide': null, 'linkOnly': false, 'from': '', 'to': '',
            };
      if (d['guide'] is! Map) d['guide'] = null;
      if (mounted) setState(() => k = d);
    } catch (e) {
      if (mounted) setState(() => err = e);
    }
  }

  Future<void> pickTime(String key) async {
    final d = k!;
    final now = DateTime.tryParse(d.s(key)) ?? DateTime.now();
    final day = await showDatePicker(context: context, initialDate: now, firstDate: DateTime(2024), lastDate: DateTime(2035));
    if (day == null || !mounted) return;
    final t = await showTimePicker(context: context, initialTime: TimeOfDay.fromDateTime(now));
    if (!mounted) return;
    final x = DateTime(day.year, day.month, day.day, t?.hour ?? 0, t?.minute ?? 0);
    String two(int n) => n.toString().padLeft(2, '0');
    ed.draw(() => d[key] = '${x.year}-${two(x.month)}-${two(x.day)}T${two(x.hour)}:${two(x.minute)}');
  }

  Future<void> save() async {
    final d = k!;
    if (d.s('name').trim().isEmpty) fail('اكتب اسم القسم.');
    await shopPost('cat-save', d);
    ed.dirty = false;
    if (!mounted) return;
    toast(context, 'اتحفظ ✅');
    Navigator.of(context).pop(true);
  }

  Future<void> del() async {
    if (!await confirm(context, title: 'تمسح القسم؟', body: 'منتجاته بتفضل موجودة من غيره.', ok: 'امسحه', danger: true)) return;
    try {
      await shopPost('cat-del', {'id': k!.i('id')});
      ed.dirty = false;
      if (!mounted) return;
      toast(context, 'اتمسح.');
      Navigator.of(context).pop(true);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final d = k;
    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        if (ed.dirty && !await confirm(context, title: 'فيه تعديلات ماتحفظتش. تقفل من غير حفظ؟', ok: 'اقفل من غير حفظ', danger: true)) return;
        ed.dirty = false;
        if (context.mounted) Navigator.of(context).pop();
      },
      child: SbPage(
        title: d == null || d.i('id') == 0 ? 'قسم جديد' : d.s('name'),
        actions: [if (d != null && d.i('id') > 0) IconButton(tooltip: 'امسح القسم', icon: Icon(Icons.delete_outline_rounded, color: Sb.of(context).err), onPressed: del)],
        body: d == null
            ? (err == null ? const Center(child: CircularProgressIndicator()) : ErrorState(message: errText(err!), onRetry: load))
            : Column(children: [
                Expanded(child: ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 24), children: [_form(d)])),
                Material(
                  color: Sb.of(context).card,
                  elevation: 8,
                  child: SafeArea(top: false, child: Padding(padding: const EdgeInsets.fromLTRB(16, 10, 16, 10), child: BusyButton('احفظ', expand: true, onPressed: save))),
                ),
              ]),
      ),
    );
  }

  Widget _form(Json d) {
    final en = ShopSt.en, id = d.i('id');
    final kids = id > 0 && ShopSt.cats.any((x) => x.i('parent') == id);
    final parents = [(0, 'لأ، قسم رئيسي'), for (final x in ShopSt.tops) if (x.i('id') != id) (x.i('id'), x.s('name'))];
    void t(String key, String v) {
      d[key] = v;
      ed.mark();
    }

    return Gap([
      Fld('name', 'اسم القسم', d.s('name'), (v) => t('name', v), max: 80),
      if (en) Fld('nameEn', 'الاسم بالإنجليزي', d.s('nameEn'), (v) => t('nameEn', v), max: 80, ltr: true),
      if (!kids) Sel<int>('جوه قسم', d.i('parent'), parents, (v) => ed.draw(() => d['parent'] = v)),
      ImgBox(path: d.s('image'), title: 'صورة القسم', hint: 'مربعة أحسن', alt: d.s('name'), onChanged: (p) => ed.draw(() => d['image'] = p)),
      ImgBox(path: d.s('cover'), title: 'غلاف صفحة القسم', hint: 'عريضة، اختياري', alt: d.s('name'), onChanged: (p) => ed.draw(() => d['cover'] = p)),
      Fld('descr', 'وصف قصير', d.s('descr'), (v) => t('descr', v), max: 1000, lines: 2),
      if (en) Fld('descrEn', 'الوصف بالإنجليزي', d.s('descrEn'), (v) => t('descrEn', v), max: 1000, lines: 2, ltr: true),
      SwitchRow(title: 'يظهر في الصفحة الرئيسية', value: d.b('inHome'), onChanged: (v) => ed.draw(() => d['inHome'] = v)),
      SwitchRow(title: 'يظهر في القايمة', value: d.b('inMenu'), onChanged: (v) => ed.draw(() => d['inMenu'] = v)),
      SwitchRow(title: 'مخفي عن الزباين', value: d.b('hidden'), onChanged: (v) => ed.draw(() => d['hidden'] = v)),
      Expand(
        title: 'قسم بموعد أو بلينك بس',
        open: d.b('linkOnly') || d.s('from').isNotEmpty || d.s('to').isNotEmpty,
        child: Gap([
          SwitchRow(title: 'بيفتح بلينكه بس', sub: 'للإعلانات: مش في القايمة ولا الرئيسية ولا جوجل', value: d.b('linkOnly'), onChanged: (v) => ed.draw(() => d['linkOnly'] = v)),
          _time(d, 'from', 'يظهر من', 'فاضي = من دلوقتي'),
          _time(d, 'to', 'لحد', 'فاضي = على طول'),
        ]),
      ),
      Expand(title: 'جدول مقاسات للقسم كله', child: GuideEditor(d, ed)),
      Expand(
        title: 'شكله في جوجل',
        child: Gap([
          Fld('metaTitle', 'العنوان', d.s('metaTitle'), (v) => t('metaTitle', v), max: 120),
          Fld('metaDesc', 'الوصف', d.s('metaDesc'), (v) => t('metaDesc', v), max: 300, lines: 2),
          Fld('slug', 'اللينك', d.s('slug'), (v) => t('slug', v), max: 60, ltr: true),
        ]),
      ),
    ]);
  }

  Widget _time(Json d, String key, String label, String hint) {
    final s = Sb.of(context), v = d.s(key);
    return Row(children: [
      Expanded(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(label, style: const TextStyle(fontWeight: FontWeight.w600)),
          Text(v.isEmpty ? hint : dateTime(v), style: TextStyle(color: v.isEmpty ? s.muted : s.ink, fontSize: 13.5)),
        ]),
      ),
      SmallBtn(v.isEmpty ? 'اختار' : 'غيّر', () => pickTime(key)),
      if (v.isNotEmpty) IconButton(tooltip: 'امسح', icon: const Icon(Icons.close_rounded), onPressed: () => ed.draw(() => d[key] = '')),
    ]);
  }
}

// ================= a category's products =================
class CatProductsScreen extends StatefulWidget {
  final int id;
  const CatProductsScreen({super.key, required this.id});
  @override
  State<CatProductsScreen> createState() => _CatProductsScreenState();
}

class _CatProductsScreenState extends State<CatProductsScreen> {
  List<Json>? l;
  Object? err;
  bool dirty = false;

  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() async {
    try {
      if (ShopSt.st.isEmpty) await ShopSt.load();
      final r = asJson(await shopGet('cat', {'id': '${widget.id}'}));
      if (mounted) setState(() => l = r.ls('list'));
    } catch (e) {
      if (mounted) setState(() => err = e);
    }
  }

  void pin(Json x) => setState(() {
        x['pin'] = !x.b('pin');
        l = [...l!.where((y) => y.b('pin')), ...l!.where((y) => !y.b('pin'))];
        dirty = true;
      });

  Future<void> add() async {
    final name = ShopSt.catName(widget.id);
    final r = await pickProducts(context, title: 'ضيف لقسم «$name»', picked: [for (final x in l!) {'id': x.i('id'), 'name': x.s('name'), 'img': x.s('img')}]);
    if (r == null || !mounted) return;
    final had = {for (final x in l!) x.i('id'): x};
    setState(() {
      l = [
        ...l!.where((x) => r.any((y) => y.i('id') == x.i('id'))),
        for (final y in r)
          if (!had.containsKey(y.i('id'))) <String, dynamic>{'id': y.i('id'), 'name': y.s('name'), 'img': y.s('img'), 'pin': false, 'status': y.s('status', 'active')}
      ];
      dirty = true;
    });
  }

  Future<void> save() async {
    await shopPost('cat-products', {
      'id': widget.id,
      'ids': [for (final x in l!) x.i('id')],
      'pins': [for (final x in l!) if (x.b('pin')) x.i('id')],
    });
    dirty = false;
    if (!mounted) return;
    toast(context, 'اتحفظ ✅');
    Navigator.of(context).pop(true);
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), list = l;
    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        if (dirty && !await confirm(context, title: 'فيه تعديلات ماتحفظتش. تقفل من غير حفظ؟', ok: 'اقفل من غير حفظ', danger: true)) return;
        dirty = false;
        if (context.mounted) Navigator.of(context).pop();
      },
      child: SbPage(
        title: 'منتجات «${ShopSt.catName(widget.id)}»',
        body: list == null
            ? (err == null ? const Center(child: CircularProgressIndicator()) : ErrorState(message: errText(err!), onRetry: load))
            : Column(children: [
                Expanded(
                  child: ReorderableListView.builder(
                    padding: const EdgeInsets.fromLTRB(16, 8, 16, 24),
                    buildDefaultDragHandles: false,
                    header: Padding(
                      padding: const EdgeInsets.only(bottom: 10),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text('اسحب للترتيب. الدبوس بيثبّت المنتج في الأول.', style: TextStyle(color: s.muted)),
                        if (list.isEmpty) const Hint('القسم فاضي.'),
                      ]),
                    ),
                    footer: Align(alignment: AlignmentDirectional.centerStart, child: SmallBtn('ضيف منتجات', add, icon: Icons.add_rounded)),
                    itemCount: list.length,
                    onReorderItem: (a, b) => setState(() {
                      list.insert(b, list.removeAt(a));
                      dirty = true;
                    }),
                    itemBuilder: (_, i) {
                      final x = list[i];
                      return Padding(
                        key: ValueKey('p${x.i('id')}'),
                        padding: const EdgeInsets.only(bottom: 8),
                        child: Opacity(
                          opacity: x.s('status') == 'active' ? 1 : .62,
                          child: CardBox(
                            padding: const EdgeInsets.fromLTRB(2, 4, 4, 4),
                            child: Row(children: [
                              ReorderableDragStartListener(index: i, child: const _Grip()),
                              ProdPic(x.s('img'), size: 40, radius: 8),
                              const SizedBox(width: 10),
                              Expanded(child: Text(x.s('name'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600))),
                              IconButton(tooltip: 'ثبّته في الأول', icon: Icon(x.b('pin') ? Icons.push_pin_rounded : Icons.push_pin_outlined, color: x.b('pin') ? s.brand : s.muted), onPressed: () => pin(x)),
                              IconButton(tooltip: 'شيله من القسم', icon: const Icon(Icons.close_rounded), onPressed: () => setState(() {
                                list.removeAt(i);
                                dirty = true;
                              })),
                            ]),
                          ),
                        ),
                      );
                    },
                  ),
                ),
                Material(
                  color: s.card,
                  elevation: 8,
                  child: SafeArea(top: false, child: Padding(padding: const EdgeInsets.fromLTRB(16, 10, 16, 10), child: BusyButton('احفظ', expand: true, onPressed: save))),
                ),
              ]),
      ),
    );
  }
}

// ================= «✨ رتّب منتجاتك في أقسام» =================
class CatsAiScreen extends StatefulWidget {
  const CatsAiScreen({super.key});
  @override
  State<CatsAiScreen> createState() => _CatsAiScreenState();
}

class _CatsAiScreenState extends State<CatsAiScreen> {
  List<Json>? l;
  List<Json> left = [];
  bool all = false;
  int gen = 0;

  Future<void> go() async {
    final r = await shopPost('cats-ai', {'all': all});
    if (!mounted) return;
    setState(() {
      l = [for (final k in r.ls('cats')) <String, dynamic>{...k, 'items': k.ls('items'), 'on': true}];
      left = r.ls('left');
      gen++;
    });
  }

  Future<void> save() async {
    final use = [for (final k in l!) if (k.b('on') && (k['items'] as List).isNotEmpty) k];
    if (use.any((k) => k.i('id') == 0 && k.s('name').trim().length < 2)) fail('اكتب اسم كل قسم.');
    var n = 0;
    for (final k in use) {
      final id = k.i('id') > 0 ? k.i('id') : (await shopPost('cat-save', {'name': k.s('name').trim(), 'nameEn': k.s('en')})).i('id');
      await shopPost('prod-bulk', {'ids': [for (final x in k['items'] as List<Json>) x.i('id')], 'what': 'cat', 'cat': id});
      n += (k['items'] as List).length;
    }
    try {
      await ShopSt.load();
    } catch (_) {}
    if (!mounted) return;
    toast(context, 'اتعملت ${plural(use.length, 'قسم واحد', 'قسمين', 'أقسام', 'قسم')} واتحط فيها ${prods(n)} ✅');
    Navigator.of(context).pop(true);
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), list = l;
    final ready = list?.where((k) => k.b('on') && (k['items'] as List).isNotEmpty).length ?? 0;
    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        if (list != null && list.any((k) => k.b('on')) && !await confirm(context, title: 'فيه تعديلات ماتحفظتش. تقفل من غير حفظ؟', ok: 'اقفل من غير حفظ', danger: true)) return;
        if (context.mounted) Navigator.of(context).pop();
      },
      child: SbPage(
        title: 'رتّب منتجاتك في أقسام',
        body: Column(children: [
          Expanded(
            child: ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 24), children: [
              if (list == null) ...[
                const Text('المساعد بيقرا أسماء منتجاتك ويقترح أقسام، وبيحط كل منتج في قسم. إنت تراجع وتعدّل قبل ما حاجة تتعمل.'),
                const SizedBox(height: 8),
                SwitchRow(title: 'كل المنتجات', sub: 'حتى اللي في أقسام بالفعل: بيتضافوا لقسم كمان، ومش بيخرجوا من أقسامهم.', value: all, onChanged: (v) => setState(() => all = v)),
                const Hint('بتتحسب من رصيد رسايل باقتك.'),
              ] else ...[
                if (list.isNotEmpty) Text('شيل العلامة من القسم اللي مش عايزه، وغيّر اسمه لو حابب، ودوس ✕ على أي منتج مش مكانه.', style: TextStyle(color: s.muted)),
                for (var i = 0; i < list.length; i++) Padding(padding: const EdgeInsets.only(top: 10), child: _cat(i)),
                if (left.isNotEmpty) Hint('من غير قسم: ${left.map((x) => x.s('name')).join('، ')}'),
              ],
            ]),
          ),
          Material(
            color: s.card,
            elevation: 8,
            child: SafeArea(
              top: false,
              child: Padding(
                padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
                child: list == null
                    ? BusyButton('✨ اقترح الأقسام', expand: true, onPressed: go)
                    : Row(children: [
                        Expanded(child: ready > 0 ? BusyButton('اعمل الأقسام (${fmt(ready)})', expand: true, onPressed: save) : const FilledButton(onPressed: null, child: Text('اعمل الأقسام (٠)'))),
                        const SizedBox(width: 10),
                        OutlinedButton(
                            onPressed: () => setState(() {
                                  l = null;
                                  left = [];
                                }),
                            child: const Text('اقترح تاني')),
                      ]),
              ),
            ),
          ),
        ]),
      ),
    );
  }

  Widget _cat(int i) {
    final s = Sb.of(context), k = l![i], items = k['items'] as List<Json>;
    return Opacity(
      opacity: k.b('on') ? 1 : .55,
      child: CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            Checkbox(value: k.b('on'), onChanged: (v) => setState(() => k['on'] = v == true)),
            Expanded(
              child: k.i('id') > 0
                  ? Row(children: [Flexible(child: Text(k.s('name'), style: const TextStyle(fontWeight: FontWeight.w700))), const SizedBox(width: 6), const Pill('قسم موجود')])
                  : Fld('k$i#$gen', 'اسم القسم', k.s('name'), (v) => k['name'] = v, max: 40),
            ),
            const SizedBox(width: 8),
            Text(prods(items.length), style: TextStyle(color: s.muted, fontSize: 12.5)),
          ]),
          const SizedBox(height: 6),
          Wrap(spacing: 6, runSpacing: 6, children: [
            for (var j = 0; j < items.length; j++)
              InputChip(
                label: Text(items[j].s('name')),
                onDeleted: () => setState(() {
                  left.add(items.removeAt(j));
                  if (items.isEmpty) k['on'] = false;
                }),
                deleteButtonTooltipMessage: 'شيل ${items[j].s('name')} من القسم ده',
              ),
          ]),
        ]),
      ),
    );
  }
}
