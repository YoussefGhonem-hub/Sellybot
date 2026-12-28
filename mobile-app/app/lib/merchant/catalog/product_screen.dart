// Phase 7: one product, the web's SB.editProduct (shop-admin/catalog.js), in parts that open and close:
//   GET product&id= (0 = new, the web's blank()), POST prod-save {the product}, prod-dup {id}, prod-del {ids}
//   - الصور: up to limits.images (8), the camera or the gallery, made smaller here (pic.dart), `image {id: 0, data, small, w, h, alt}`;
//     the order by a long press and drag, or «خلّيها الأولى»; a tap: the focus point and the alt text (image-alt {path, alt, focus});
//     taken out: image-del {path} after the save (the web's `gone`)
//   - المقاسات والألوان: up to 3 options, their values (a colour has its shade), the combinations (limits.variants) as cards
//   - الكمية: «عدّ الكمية», a quantity with stock0 (what it was when opened, so an order taken meanwhile isn't lost), «سجل الحركة» and the count
//   - الوصف with «✨ اكتبهولي من الصورة» (ai-desc), specs, «منتجات بتكمّله», «حاجة يكتبها الزبون», the template's fields, the visibility,
//     the categories (with the main one), the details, the size chart and «شكله في جوجل»
//   - «منتج رقمي» (digital.dart) when the store sells digital products
import 'dart:math';

import 'package:go_router/go_router.dart';
import 'package:image_picker/image_picker.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'digital.dart';
import 'product_data.dart';
import 'product_parts.dart';

bool _isColor(Json o) => RegExp(r'لون|ألوان|colou?r', caseSensitive: false).hasMatch((o['n'] as List).join(' '));

class ProductScreen extends StatefulWidget {
  final int id;
  const ProductScreen({super.key, required this.id});
  @override
  State<ProductScreen> createState() => _ProductScreenState();
}

class _ProductScreenState extends State<ProductScreen> {
  late final ed = Ed(setState);
  late int id = widget.id;
  Json? p;
  Object? err;
  Json meta = {};
  late DigiCtl digi;
  final gone = <String>[];
  int busy = 0, simpleId = 0;

  final c = <String, TextEditingController>{
    for (final k in ['name', 'nameEn', 'price', 'old', 'cost', 'descr', 'descrEn', 'brand', 'unit', 'sku', 'tags', 'min', 'max', 'metaTitle', 'metaDesc', 'slug', 'stock', 'vAll']) k: TextEditingController(),
  };
  final adds = <TextEditingController>[]; // a «ضيف» field for each option

  @override
  void initState() {
    super.initState();
    load();
  }

  @override
  void dispose() {
    for (final x in [...c.values, ...adds]) {
      x.dispose();
    }
    super.dispose();
  }

  // ---------------- the data ----------------
  List<Json> get images => p!['images'] as List<Json>;
  List<Json> get options => p!['options'] as List<Json>;
  List<Json> get vars => p!['vars'] as List<Json>;
  List<Json> get ask => p!['ask'] as List<Json>;
  List<List<dynamic>> get specs => p!['specs'] as List<List<dynamic>>;
  List<int> get cats => p!['cats'] as List<int>;
  List<int> get goes => p!['goes'] as List<int>;
  Json get extra => p!['extra'] as Json;
  bool get en => ShopSt.en;
  bool get track => p!['track'] == true;
  // «وكالة» (meta catalog + buy): the price is what the store pays, 0 = «السعر بعد المعاينة», nothing is counted (core.js BUY, ShopOwner.SaveProduct)
  bool get buy => meta['catalog'] == true && meta['buy'] == true;
  List<Json> get named => namedOptions(p!);

  Future<void> load() async {
    setState(() {
      p = null;
      err = null;
    });
    try {
      if (ShopSt.st.isEmpty) await ShopSt.load();
      final (d, one) = prepProduct(id > 0 ? copyJson(await shopGet('product', {'id': '$id'})) : blankProduct());
      meta = await tplMeta(ShopSt.template);
      if (buy && id == 0) d['track'] = false;
      simpleId = one;
      String t(String k) => d.s(k);
      String n(String k) => numText(d.n(k));
      c['name']!.text = t('name');
      c['nameEn']!.text = t('nameEn');
      c['price']!.text = n('price');
      c['old']!.text = n('old');
      c['cost']!.text = n('cost');
      c['descr']!.text = t('descr');
      c['descrEn']!.text = t('descrEn');
      c['brand']!.text = t('brand');
      c['unit']!.text = t('unit');
      c['sku']!.text = t('sku');
      c['tags']!.text = t('tags');
      c['min']!.text = '${d.i('min', 1)}';
      c['max']!.text = d.i('max') > 0 ? '${d.i('max')}' : '';
      c['metaTitle']!.text = t('metaTitle');
      c['metaDesc']!.text = t('metaDesc');
      c['slug']!.text = t('slug');
      c['stock']!.text = '${d.i('stock')}';
      c['vAll']!.clear();
      adds.forEach(disposeLater);
      adds
        ..clear()
        ..addAll([for (final _ in d['options'] as List) TextEditingController()]);
      gone.clear();
      digi = DigiCtl(id, () {
        if (mounted) setState(() {});
      });
      if (!mounted) return;
      setState(() {
        p = d;
        ed.dirty = false;
        ed.gen++;
      });
      digi.load();
    } catch (e) {
      if (mounted) setState(() => err = e);
    }
  }

  /// the fields kept in controllers, back into the product
  void pull() {
    final d = p!;
    for (final k in ['name', 'nameEn', 'descr', 'descrEn', 'brand', 'unit', 'sku', 'tags', 'metaTitle', 'metaDesc', 'slug']) {
      d[k] = k == 'descr' || k == 'descrEn' || k == 'metaDesc' ? c[k]!.text : c[k]!.text.trim();
    }
    for (final k in ['price', 'old', 'cost']) {
      d[k] = tidy(numOf(c[k]!.text));
    }
    d['min'] = max(1, numOf(c['min']!.text).round());
    d['max'] = max(0, numOf(c['max']!.text).round());
    d['stock'] = max(0, numOf(c['stock']!.text).round());
  }

  // ---------------- sizes and colours ----------------
  List<List<String>> combos() => combosOf(p!);

  /// the web's sync(): one size per combination, the old ones kept by their values
  void sync() => syncVars(p!, ShopSt.limit('variants', 100));

  void addOption(String ar, String e) => ed.redo(() {
        options.add(<String, dynamic>{'n': <dynamic>[ar, e], 'v': <dynamic>[]});
        adds.add(TextEditingController());
      });

  void delOption(int i) => ed.redo(() {
        options.removeAt(i);
        disposeLater(adds.removeAt(i));
        sync();
      });

  void addValues(int i) {
    final o = options[i], col = _isColor(o), t = adds[i].text;
    if (t.trim().isEmpty) return;
    ed.redo(() {
      for (final s in t.split(RegExp(r'[,،\n]')).map((x) => x.trim()).where((x) => x.isNotEmpty)) {
        final v = o['v'] as List;
        if (v.length < 40 && !v.any((y) => (y as List)[0] == s)) v.add([s.length > 40 ? s.substring(0, 40) : s, '', col ? (hexOf(s).isEmpty ? '#999999' : hexOf(s)) : '']);
      }
      adds[i].clear();
      sync();
    });
    if (combos().length > ShopSt.limit('variants', 100)) toast(context, 'أقصى عدد للمقاسات والألوان ${fmt(ShopSt.limit('variants', 100))}.', error: true);
  }

  Future<void> editValue(int oi, int vi) async {
    final o = options[oi], v = (o['v'] as List)[vi] as List, col = _isColor(o);
    if (col && !en) {
      final h = await pickColor(context, '${v[0]}', '${v[2]}');
      if (h != null) ed.redo(() => v[2] = h);
      return;
    }
    final e = TextEditingController(text: '${v[1]}');
    final was = '${v[1]}|${v[2]}';
    await sheet<void>(context,
        title: '${v[0]}',
        builder: (x, set) => Gap([
              Fld('ve', 'بالإنجليزي', '${v[1]}', (_) {}, controller: e, ltr: true, max: 40, hint: 'EN'),
              if (col)
                Row(children: [
                  Container(width: 28, height: 28, decoration: BoxDecoration(color: colorOf('${v[2]}'), shape: BoxShape.circle, border: Border.all(color: Sb.of(x).line))),
                  const SizedBox(width: 10),
                  SmallBtn('غيّر الدرجة', () async {
                    final h = await pickColor(x, '${v[0]}', '${v[2]}');
                    if (h != null) set(() => v[2] = h);
                  }),
                ]),
              FilledButton(
                  onPressed: () {
                    v[1] = e.text.trim();
                    Navigator.pop(x);
                  },
                  child: const Text('تمام')),
            ]));
    disposeLater(e);
    if ('${v[1]}|${v[2]}' != was) ed.redo();
  }

  // ---------------- pictures ----------------
  Future<void> addPics() async {
    final room = ShopSt.limit('images', 8) - images.length;
    if (room <= 0) return;
    List<XFile> l;
    try {
      l = await pickPics(context, room: room);
    } catch (e) {
      if (mounted) toast(context, 'مقدرتش أفتح الصور: $e', error: true);
      return;
    }
    if (l.isEmpty) return;
    for (final f in l.take(room)) {
      if (!mounted) return;
      setState(() => busy++);
      try {
        final im = await uploadPic(f);
        if (mounted) ed.draw(() => images.add(im));
      } catch (e) {
        if (mounted) toast(context, errText(e), error: true);
      }
      if (mounted) setState(() => busy--);
    }
    if (l.length > room && mounted) toast(context, 'أقصى عدد ${fmt(ShopSt.limit('images', 8))} صور للمنتج.', error: true);
  }

  (double, double) focusOf(Json x) {
    final f = x.s('focus').split(',');
    if (f.length != 2) return (50, 50);
    return (double.tryParse(f[0]) ?? 50, double.tryParse(f[1]) ?? 50);
  }

  Future<void> editPic(int i) async {
    final x = images[i];
    var f = focusOf(x);
    final alt = TextEditingController(text: x.s('alt'));
    final ratio = x.i('w') > 0 && x.i('h') > 0 ? x.i('w') / x.i('h') : 1.0;
    await sheet<void>(context,
        title: 'الصورة',
        builder: (c2, set) {
          final s = Sb.of(c2);
          return Gap([
            Text('دوس على أهم حاجة في الصورة، عشان القص في أي قالب يمشي عليها.', style: TextStyle(color: s.muted)),
            Center(
              child: ConstrainedBox(
                constraints: BoxConstraints(maxHeight: MediaQuery.of(c2).size.height * .45),
                child: AspectRatio(
                  aspectRatio: ratio,
                  child: LayoutBuilder(
                    builder: (_, box) => GestureDetector(
                      onTapDown: (d) => set(() => f = ((d.localPosition.dx / box.maxWidth * 100).clamp(0, 100).roundToDouble(), (d.localPosition.dy / box.maxHeight * 100).clamp(0, 100).roundToDouble())),
                      child: Directionality(
                        textDirection: TextDirection.ltr,
                        child: Stack(children: [
                          Positioned.fill(child: ClipRRect(borderRadius: BorderRadius.circular(12), child: Image.network(x.s('url'), fit: BoxFit.fill, errorBuilder: (_, _, _) => Container(color: s.soft)))),
                          Positioned(
                            left: box.maxWidth * f.$1 / 100 - 13,
                            top: box.maxHeight * f.$2 / 100 - 13,
                            child: Container(width: 26, height: 26, decoration: BoxDecoration(shape: BoxShape.circle, border: Border.all(color: Colors.white, width: 3), color: s.brand.withValues(alpha: .55), boxShadow: const [BoxShadow(blurRadius: 6, color: Colors.black38)])),
                          ),
                        ]),
                      ),
                    ),
                  ),
                ),
              ),
            ),
            if (x.s('note').isNotEmpty) Hint('${x.s('note')}.', bad: true),
            Fld('alt', 'وصف الصورة', '', (_) {}, controller: alt, max: 160, hint: c['name']!.text, helper: 'لجوجل وللي مابيشوفش الصور. فاضي = اسم المنتج'),
            BusyButton('تمام', expand: true, onPressed: () async {
              final focus = f.$1 == 50 && f.$2 == 50 ? '' : '${f.$1.round()},${f.$2.round()}';
              await shopPost('image-alt', {'path': x.s('path'), 'alt': alt.text.trim(), 'focus': focus});
              x['focus'] = focus;
              x['alt'] = alt.text.trim();
              if (c2.mounted) Navigator.pop(c2);
              if (mounted) setState(() {});
            }),
          ]);
        });
    disposeLater(alt);
  }

  void picFirst(int i) => ed.draw(() => images.insert(0, images.removeAt(i)));

  void picOut(int i) => ed.draw(() {
        final x = images.removeAt(i);
        gone.add(x.s('path'));
        for (final v in vars) {
          if (v['image'] == x.s('path')) v['image'] = '';
        }
      });

  Future<void> varPic(int i) async {
    final v = vars[i], ci = named.indexWhere(_isColor), o = v['o'] as List;
    final r = await sheet<String>(context,
        title: 'صورة ${o.join(' / ')}',
        builder: (x, set) => Gap([
              Wrap(spacing: 8, runSpacing: 8, children: [
                for (final im in images)
                  InkWell(
                    onTap: () => Navigator.pop(x, im.s('path')),
                    child: Container(
                      decoration: BoxDecoration(borderRadius: BorderRadius.circular(12), border: Border.all(color: v['image'] == im.s('path') ? Sb.of(x).brand : Colors.transparent, width: 3)),
                      child: ProdPic(im.s('small').isEmpty ? im.s('url') : im.s('small'), size: 74),
                    ),
                  ),
              ]),
              if (ci >= 0) Hint('هتتحط لكل مقاسات لون «${o[ci]}».'),
              if ('${v['image'] ?? ''}'.isNotEmpty) Align(alignment: AlignmentDirectional.centerStart, child: SmallBtn('من غير صورة', () => Navigator.pop(x, ''))),
            ]));
    if (r == null) return;
    ed.draw(() {
      for (final w in vars) {
        if (ci >= 0 ? (w['o'] as List)[ci] == o[ci] : identical(w, v)) w['image'] = r;
      }
    });
  }

  String picOfPath(String path) {
    for (final im in images) {
      if (im.s('path') == path) return im.s('small').isEmpty ? im.s('url') : im.s('small');
    }
    return ShopSt.src(path);
  }

  // ---------------- actions ----------------
  Future<void> aiDesc() async {
    pull();
    if (p!.s('name').trim().isEmpty) fail('اكتب اسم المنتج الأول.');
    if (c['descr']!.text.trim().isNotEmpty && !await confirm(context, title: 'فيه وصف مكتوب. نكتب بداله؟', ok: 'اكتب بداله')) return;
    if (mounted) toast(context, 'المساعد بيكتب...');
    final r = await shopPost('ai-desc', {'name': p!.s('name'), 'specs': specs, 'image': images.isEmpty ? '' : images.first.s('path'), 'notes': p!.s('tags'), 'en': en});
    c['descr']!.text = r.s('ar');
    if (en && r.s('en').isNotEmpty && c['descrEn']!.text.trim().isEmpty) c['descrEn']!.text = r.s('en');
    if (c['tags']!.text.trim().isEmpty && r.s('tags').isNotEmpty) c['tags']!.text = r.s('tags');
    ed.draw();
    if (mounted) toast(context, 'راجعه وعدّل فيه قبل ما تحفظ ✅');
  }

  Future<void> save({bool more = false}) async {
    if (busy > 0) fail('استنى الصور تخلص رفع.');
    for (var i = 0; i < options.length; i++) {
      if (adds[i].text.trim().isNotEmpty) addValues(i);
    }
    pull();
    final d = p!;
    if (d.s('name').trim().length < 2) fail('اكتب اسم المنتج.');
    if (buy) {
      if (!(d.n('price') > 0)) d['price'] = 0;
      d['old'] = 0;
    } else if (!(d.n('price') > 0)) {
      fail('اكتب السعر.');
    }
    if (named.any((o) => '${(o['n'] as List)[0]}'.trim().isEmpty)) fail('اكتب اسم الاختيار (مقاس، لون...).');
    final r = await shopPost('prod-save', saveBody(d));
    // saved: from here on it's this product, with the quantities the server has now (a second save mustn't move them again)
    id = r.i('id');
    d['id'] = id;
    final one = takeSaved(d, r.m('product'));
    if (one > 0) {
      simpleId = one;
      c['stock']!.text = '${d.i('stock')}';
    }
    ed.gen++;
    if (!mounted) return;
    await digi.save(context, id);
    for (final x in gone) {
      try {
        await shopPost('image-del', {'path': x});
      } catch (_) {}
    }
    gone.clear();
    ed.dirty = false;
    if (!mounted) return;
    toast(context, 'اتحفظ ✅');
    if (more) {
      id = 0;
      await load();
    } else {
      Navigator.of(context).pop(true);
    }
  }

  Future<void> dup() async {
    if (ed.dirty) fail('احفظ تعديلاتك الأول.');
    final r = await shopPost('prod-dup', {'id': id});
    if (!mounted) return;
    toast(context, 'اتعمل نسخة مخفية. عدّلها وأظهرها.');
    id = r.i('id');
    await load();
  }

  Future<void> del() async {
    if (!await confirm(context, title: 'تمسح المنتج ده وصوره؟', body: 'الأوردرات القديمة بتفضل زي ما هي.', ok: 'امسحه', danger: true)) return;
    try {
      await shopPost('prod-del', {
        'ids': [id]
      });
      ed.dirty = false;
      if (!mounted) return;
      toast(context, 'اتمسح.');
      Navigator.of(context).pop(true);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> showQr() => sheet<void>(context,
      title: 'QR',
      builder: (x, set) => Gap([
            Center(child: QrBox(p!.s('url'))),
            Text(p!.s('name'), textAlign: TextAlign.center, style: const TextStyle(fontWeight: FontWeight.w600)),
            Text(p!.s('url'), textAlign: TextAlign.center, textDirection: TextDirection.ltr, style: TextStyle(color: Sb.of(x).muted, fontSize: 12.5)),
            Row(children: [
              Expanded(child: OutlinedButton(onPressed: () => copyText(x, p!.s('url')), child: const Text('انسخ اللينك'))),
              const SizedBox(width: 10),
              Expanded(child: FilledButton(onPressed: () => shareText(x, p!.s('url')), child: const Text('شارك'))),
            ]),
          ]));

  // ---------------- drawing ----------------
  @override
  Widget build(BuildContext context) {
    final d = p;
    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        if (ed.dirty && !await confirm(context, title: 'فيه تعديلات ماتحفظتش. تقفل من غير حفظ؟', ok: 'اقفل من غير حفظ', danger: true)) return;
        ed.dirty = false;
        if (context.mounted) Navigator.of(context).pop();
      },
      child: SbPage(
        title: d == null ? (id > 0 ? 'المنتج' : 'منتج جديد') : (id > 0 ? (c['name']!.text.isEmpty ? 'المنتج' : c['name']!.text) : 'منتج جديد'),
        actions: [
          if (d != null && id > 0)
            PopupMenuButton<String>(
              onSelected: (v) async {
                try {
                  if (v == 'open') await openUrl(context, d.s('url'));
                  if (v == 'qr') await showQr();
                  if (v == 'dup') await dup();
                  if (v == 'del') await del();
                } catch (e) {
                  if (context.mounted) toast(context, errText(e), error: true);
                }
              },
              itemBuilder: (_) => [
                if (d.s('url').isNotEmpty) const PopupMenuItem(value: 'open', child: Text('↗️ شوفه')),
                if (d.s('url').isNotEmpty) const PopupMenuItem(value: 'qr', child: Text('🔳 QR')),
                const PopupMenuItem(value: 'dup', child: Text('📄 نسخة')),
                PopupMenuItem(value: 'del', child: Text('🗑️ امسحه', style: TextStyle(color: Sb.of(context).err))),
              ],
            ),
        ],
        body: d == null
            ? (err == null ? const Center(child: CircularProgressIndicator()) : ErrorState(message: errText(err!), onRetry: load))
            : Column(children: [
                Expanded(child: ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 24), children: _parts())),
                _bar(),
              ]),
      ),
    );
  }

  Widget _bar() {
    final s = Sb.of(context);
    return Material(
      color: s.card,
      elevation: 8,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
          child: Row(children: [
            Expanded(child: BusyButton('احفظ المنتج', expand: true, onPressed: save)),
            if (id == 0) ...[const SizedBox(width: 10), Expanded(child: BusyButton('احفظ وضيف غيره', ghost: true, expand: true, onPressed: () => save(more: true)))],
          ]),
        ),
      ),
    );
  }

  List<Widget> _parts() {
    final d = p!;
    final limit = ShopSt.limit('images', 8);
    final tot = vars.fold<int>(0, (a, v) => a + (v['active'] != false ? v.i('stock') : 0));
    final x = <Widget>[
      Expand(key: const ValueKey('pics'), title: 'الصور', sub: '${fmt(images.length)} من ${fmt(limit)}', open: true, child: _pics()),
      Expand(key: const ValueKey('basic'), title: 'الأساسيات', open: true, child: _basics()),
      Expand(key: const ValueKey('opts'), title: 'المقاسات والألوان', sub: vars.isEmpty ? 'لو المنتج بمقاس ولون واحد، سيبها فاضية.' : '${fmt(vars.length)} مقاس/لون', child: _options()),
      if (digi.shown) Expand(key: const ValueKey('digi'), title: 'منتج رقمي', sub: digi.kind.isEmpty ? null : {'file': 'ملف', 'link': 'لينك', 'codes': 'أكواد'}[digi.kind], open: digi.kind.isNotEmpty, child: DigiPart(digi, ed.mark)),
      Expand(key: const ValueKey('stock'), title: 'الكمية', sub: !track ? 'مش بتتعدّ' : vars.isEmpty ? 'عندك ${fmt(d.i('stock'))}' : 'المجموع ${fmt(tot)}', child: _stock(tot)),
      Expand(key: const ValueKey('descr'), title: 'الوصف', sub: c['descr']!.text.trim().isEmpty ? 'لسه مفيش وصف' : null, child: _descr()),
      Expand(key: const ValueKey('specs'), title: 'المواصفات', sub: specs.isEmpty ? null : fmt(specs.length), child: _specs()),
      Expand(key: const ValueKey('goes'), title: 'منتجات بتكمّله', sub: goes.isEmpty ? 'لسه ماخترتش.' : prods(goes.length), child: _goes()),
      Expand(key: const ValueKey('ask'), title: 'حاجة يكتبها الزبون', sub: ask.isEmpty ? null : fmt(ask.length), child: _ask()),
      if (meta.l('extras').isNotEmpty)
        Expand(
            key: const ValueKey('extra'),
            title: 'خانات قالب «${meta.l('n').isEmpty ? ShopSt.template : meta.l('n')[0]}»',
            sub: 'كلها اختيارية. اللي تسيبه فاضي مابيظهرش.',
            child: ExtrasEditor([for (final e in meta.l('extras')) if (e is Map) e.cast<String, dynamic>()], extra, ed, en: en)),
      Expand(key: const ValueKey('show'), title: 'الظهور', sub: d.s('status') == 'hidden' ? 'مخفي' : 'ظاهر للزباين', child: _visible()),
      Expand(key: const ValueKey('cats'), title: 'الأقسام', sub: cats.isEmpty ? 'من غير قسم' : cats.map(ShopSt.catName).where((x) => x.isNotEmpty).join('، '), child: _cats()),
      Expand(key: const ValueKey('more'), title: 'تفاصيل', sub: 'الماركة، الوحدة، الكود، كلمات البحث، الكمية في الطلب', child: _details()),
      Expand(key: const ValueKey('guide'), title: 'جدول المقاسات', sub: d['guide'] == null ? null : 'فيه جدول', child: GuideEditor(d, ed)),
      Expand(key: const ValueKey('seo'), title: 'شكله في جوجل', child: _seo()),
    ];
    return [for (var i = 0; i < x.length; i++) Padding(key: (x[i].key), padding: EdgeInsets.only(top: i == 0 ? 0 : 12), child: x[i])];
  }

  Widget _pics() {
    final s = Sb.of(context);
    final room = ShopSt.limit('images', 8) - images.length;
    final add = room > 0
        ? InkWell(
            onTap: busy > 0 ? null : addPics,
            borderRadius: BorderRadius.circular(12),
            child: Container(
              width: 100,
              height: 100,
              decoration: BoxDecoration(borderRadius: BorderRadius.circular(12), border: Border.all(color: s.brand.withValues(alpha: .5), width: 1.4), color: s.brand.withValues(alpha: .05)),
              child: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
                busy > 0 ? const SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.4)) : Icon(Icons.add_a_photo_outlined, color: s.brand),
                const SizedBox(height: 6),
                Text(busy > 0 ? 'بنرفع...' : images.isEmpty ? 'ارفع صور المنتج' : 'صور كمان', textAlign: TextAlign.center, style: TextStyle(fontSize: 12, color: s.brand, fontWeight: FontWeight.w600)),
              ]),
            ),
          )
        : null;
    final notes = [for (var i = 0; i < images.length; i++) if (images[i].s('note').isNotEmpty) 'صورة ${fmt(i + 1)} ${images[i].s('note')}'];
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      SizedBox(
        height: 104,
        child: ReorderableListView.builder(
          scrollDirection: Axis.horizontal,
          itemCount: images.length,
          footer: add,
          proxyDecorator: (child, _, _) => Material(color: Colors.transparent, elevation: 6, borderRadius: BorderRadius.circular(12), child: child),
          onReorderItem: (a, b) => ed.draw(() => images.insert(b, images.removeAt(a))),
          itemBuilder: (_, i) => _pic(i),
        ),
      ),
      const Hint('أول صورة هي اللي بتظهر في القايمة. دوس مطوّل على الصورة واسحبها عشان ترتّبها، ودوس عليها تحدد المهم فيها. بنصغّرها لوحدنا.'),
      if (notes.isNotEmpty) Hint('${notes.join('. ')}.', bad: true),
    ]);
  }

  Widget _pic(int i) {
    final x = images[i], f = focusOf(x);
    return Padding(
      key: ValueKey('pic-${x.s('path')}'),
      padding: const EdgeInsetsDirectional.only(end: 8),
      child: SizedBox(
        width: 100,
        height: 100,
        child: Stack(children: [
          GestureDetector(onTap: () => editPic(i), child: ProdPic(x.s('small').isEmpty ? x.s('url') : x.s('small'), size: 100, radius: 12, align: Alignment(f.$1 / 50 - 1, f.$2 / 50 - 1))),
          if (x.s('note').isNotEmpty)
            PositionedDirectional(
                top: 4, start: 4, child: Container(width: 20, height: 20, alignment: Alignment.center, decoration: BoxDecoration(color: Sb.of(context).warn, shape: BoxShape.circle), child: const Text('!', style: TextStyle(color: Colors.white, fontWeight: FontWeight.w800)))),
          Positioned(
            left: 0,
            right: 0,
            bottom: 0,
            child: Container(
              decoration: const BoxDecoration(borderRadius: BorderRadius.vertical(bottom: Radius.circular(12)), gradient: LinearGradient(begin: Alignment.topCenter, end: Alignment.bottomCenter, colors: [Colors.transparent, Colors.black54])),
              padding: const EdgeInsets.symmetric(horizontal: 2),
              child: Row(children: [
                i == 0
                    ? const Padding(padding: EdgeInsets.symmetric(horizontal: 6, vertical: 6), child: Text('الأساسية', style: TextStyle(color: Colors.white, fontSize: 11.5, fontWeight: FontWeight.w600)))
                    : _picBtn(Icons.arrow_upward_rounded, 'خلّيها الأولى', () => picFirst(i)),
                const Spacer(),
                _picBtn(Icons.close_rounded, 'شيلها', () => picOut(i)),
              ]),
            ),
          ),
        ]),
      ),
    );
  }

  Widget _picBtn(IconData icon, String tip, VoidCallback f) => IconButton(
      tooltip: tip, onPressed: f, visualDensity: VisualDensity.compact, padding: EdgeInsets.zero, constraints: const BoxConstraints(minWidth: 32, minHeight: 32), icon: Icon(icon, color: Colors.white, size: 19));

  Widget _basics() {
    final s = Sb.of(context);
    final pr = numOf(c['price']!.text), co = numOf(c['cost']!.text), g = pr - co;
    return Gap([
      Fld('name', 'اسم المنتج', '', (_) => setState(() => ed.mark()), controller: c['name'], max: 150),
      if (en) Fld('nameEn', 'الاسم بالإنجليزي', '', (_) => ed.mark(), controller: c['nameEn'], max: 150, ltr: true),
      if (buy)
        Fld('price', 'بتشتريه من كام؟', '', (_) => ed.mark(), controller: c['price'], decimal: true, suffix: 'ج',
            helper: 'للوحدة اللي في «خانات قالب «${meta.l('n').isEmpty ? ShopSt.template : meta.l('n')[0]}»» (الكيلو لو ماختارتش). سيبه فاضي لو السعر بعد المعاينة')
      else
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(child: Fld('price', 'السعر', '', (_) => setState(() => ed.mark()), controller: c['price'], decimal: true, suffix: 'ج')),
        const SizedBox(width: 8),
        Expanded(child: Fld('old', 'قبل الخصم', '', (_) => ed.mark(), controller: c['old'], decimal: true, suffix: 'ج', helper: 'اختياري، ولازم يكون سعر حقيقي')),
        const SizedBox(width: 8),
        Expanded(child: Fld('cost', 'التكلفة عليك', '', (_) => setState(() => ed.mark()), controller: c['cost'], decimal: true, suffix: 'ج', helper: 'ليك إنت بس')),
      ]),
      if (!buy && co > 0 && pr > 0)
        g > 0
            ? Text('مكسبك ${mny(g)} في القطعة (${fmt((g / pr * 100).round())}%)', style: TextStyle(color: s.ok, fontWeight: FontWeight.w600))
            : Text('السعر أقل من التكلفة بـ ${mny(-g)}', style: TextStyle(color: s.err, fontWeight: FontWeight.w600)),
    ]);
  }

  Widget _options() {
    final s = Sb.of(context);
    final hasColor = options.any(_isColor), hasSize = options.any((o) => normAr('${(o['n'] as List)[0]}') == 'مقاس');
    return Gap([
      for (var oi = 0; oi < options.length; oi++) _option(oi),
      if (options.length < 3)
        Wrap(spacing: 8, runSpacing: 8, children: [
          if (!hasColor) SmallBtn('ألوان', () => addOption('لون', 'Color'), icon: Icons.add_rounded),
          if (!hasSize) SmallBtn('مقاسات', () => addOption('مقاس', 'Size'), icon: Icons.add_rounded),
          SmallBtn('حاجة تانية (وزن، سعة، خامة...)', () => addOption('', ''), icon: Icons.add_rounded),
        ]),
      if (vars.isNotEmpty) ...[
        Divider(color: s.line),
        for (var i = 0; i < vars.length; i++) _var(i),
        if (track)
          Row(children: [
            Expanded(child: Fld('vAll', 'كمية واحدة للكل', '', (_) {}, controller: c['vAll'], number: true)),
            const SizedBox(width: 8),
            SmallBtn('حطها', () {
              final q = max(0, numOf(c['vAll']!.text).round());
              ed.redo(() {
                for (final v in vars) {
                  v['stock'] = q;
                }
              });
            }),
            const SizedBox(width: 10),
            Text('المجموع ${fmt(vars.fold<int>(0, (a, v) => a + (v['active'] != false ? v.i('stock') : 0)))}', style: const TextStyle(fontWeight: FontWeight.w700)),
          ]),
      ],
    ]);
  }

  Widget _option(int oi) {
    final s = Sb.of(context);
    final o = options[oi], col = _isColor(o), n = o['n'] as List, v = o['v'] as List;
    return CardBox(
      color: s.soft,
      padding: const EdgeInsets.fromLTRB(12, 12, 4, 12),
      child: Gap([
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: Fld(ed.k('on$oi'), 'اسم الاختيار', '${n[0]}', (x) => n[0] = x, max: 30, hint: 'مقاس، لون، وزن')),
          if (en) ...[const SizedBox(width: 8), Expanded(child: Fld(ed.k('onE$oi'), 'English', '${n[1]}', (x) => n[1] = x, max: 30, ltr: true))],
          IconButton(tooltip: 'شيل الاختيار', icon: Icon(Icons.delete_outline_rounded, color: s.muted), onPressed: () => delOption(oi)),
        ]),
        if (v.isNotEmpty)
          Wrap(spacing: 6, runSpacing: 6, children: [
            for (var vi = 0; vi < v.length; vi++)
              InputChip(
                avatar: col ? Container(width: 18, height: 18, decoration: BoxDecoration(color: colorOf('${(v[vi] as List)[2]}') ?? Colors.grey, shape: BoxShape.circle, border: Border.all(color: s.line))) : null,
                label: Text('${(v[vi] as List)[0]}${en && '${(v[vi] as List)[1]}'.isNotEmpty ? ' · ${(v[vi] as List)[1]}' : ''}'),
                onPressed: col || en ? () => editValue(oi, vi) : null,
                onDeleted: () => ed.redo(() {
                  v.removeAt(vi);
                  sync();
                }),
                deleteButtonTooltipMessage: 'شيل ${(v[vi] as List)[0]}',
              ),
          ]),
        Padding(
          padding: const EdgeInsetsDirectional.only(end: 8),
          child: Row(children: [
            Expanded(
              child: TextField(
                controller: adds[oi],
                textInputAction: TextInputAction.done,
                onSubmitted: (_) => addValues(oi),
                decoration: InputDecoration(isDense: true, hintText: '${col ? 'أسود، أبيض...' : 'S، M، L...'} وبعدين «ضيف»'),
              ),
            ),
            const SizedBox(width: 8),
            SmallBtn('ضيف', () => addValues(oi)),
          ]),
        ),
        if (col && !en && v.isNotEmpty) const Hint('دوس على اللون تختار درجته.'),
      ], gap: 10),
    );
  }

  Widget _var(int i) {
    final s = Sb.of(context);
    final v = vars[i], on = v['active'] != false, img = '${v['image'] ?? ''}';
    return Padding(
      padding: const EdgeInsets.only(bottom: 10),
      child: CardBox(
        color: on ? null : s.soft,
        padding: const EdgeInsets.fromLTRB(12, 8, 8, 12),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            Expanded(child: Text((v['o'] as List).join(' / '), style: TextStyle(fontWeight: FontWeight.w700, color: on ? s.ink : s.muted))),
            if (images.isNotEmpty)
              InkWell(
                onTap: () => varPic(i),
                borderRadius: BorderRadius.circular(8),
                child: Padding(padding: const EdgeInsets.all(2), child: ProdPic(img.isEmpty ? '' : picOfPath(img), size: 34, radius: 8)),
              ),
            const SizedBox(width: 4),
            Text('بيتباع', style: TextStyle(color: s.muted, fontSize: 12.5)),
            Switch(value: on, onChanged: (x) => ed.draw(() => v['active'] = x)),
          ]),
          Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            if (track) ...[
              Expanded(child: Fld(ed.k('vs$i'), 'الكمية', '${v.i('stock')}', (x) => ed.mark(v['stock'] = max(0, numOf(x).round())), number: true)),
              const SizedBox(width: 8),
            ],
            Expanded(
                child: Fld(ed.k('vp$i'), 'سعر مختلف', v['price'] == null ? '' : numText(v.n('price')), (x) {
              v['price'] = x.trim().isEmpty ? null : tidy(numOf(x));
              ed.mark();
            }, decimal: true, hint: c['price']!.text)),
            const SizedBox(width: 8),
            Expanded(
                child: Fld(ed.k('vk$i'), 'كود', '${v['sku'] ?? ''}', (x) {
              v['sku'] = x.trim();
              ed.mark();
            }, ltr: true, max: 60)),
          ]),
        ]),
      ),
    );
  }

  Widget _stock(int tot) {
    final d = p!;
    final cnt = vars.isNotEmpty ? <Json>[for (final v in vars) if (v.i('id') > 0) v] : <Json>[if (simpleId > 0) <String, dynamic>{'id': simpleId, 'o': <dynamic>[], 'stock': d.i('stock')}];
    void onSet(int vid, int stock) => ed.redo(() {
          if (vars.isNotEmpty) {
            final w = vars.where((x) => x.i('id') == vid).firstOrNull;
            if (w != null) w['stock'] = w['stock0'] = stock;
          } else {
            d['stock'] = d['stock0'] = stock;
            c['stock']!.text = '$stock';
          }
        });
    final log = id > 0 ? SmallBtn('سجل الحركة', () => stockLog(context, product: id, cnt: cnt, onSet: onSet), icon: Icons.history_rounded) : null;
    return Gap([
      SwitchRow(title: 'عدّ الكمية', sub: 'لما تخلص، المنتج بيقف لوحده', value: track, onChanged: (x) => ed.draw(() => d['track'] = x)),
      if (track && vars.isEmpty)
        Row(crossAxisAlignment: CrossAxisAlignment.center, children: [
          Expanded(child: Fld('stock', 'الكمية عندك', '', (_) => ed.mark(), controller: c['stock'], number: true)),
          if (log != null) ...[const SizedBox(width: 10), log],
        ])
      else if (track && log != null)
        Align(alignment: AlignmentDirectional.centerStart, child: log),
      if (track && vars.isNotEmpty) Hint('الكمية لكل مقاس ولون في «المقاسات والألوان». المجموع ${fmt(tot)}.'),
      if (track) Sel<String>('لما يخلص', d.s('out', 'show'), const [('show', 'يفضل ظاهر ومكتوب عليه «خلص»'), ('hide', 'يختفي من المتجر'), ('order', 'الزبون يقدر يطلبه (بالطلب)')], (x) => ed.draw(() => d['out'] = x)),
    ]);
  }

  Widget _descr() => Gap([
        Row(children: [
          BusyButton('✨ اكتبهولي من الصورة', ghost: true, onPressed: aiDesc),
        ]),
        const Hint('المساعد بيكتبه من الاسم والمواصفات وأول صورة، وإنت تراجعه. بيتحسب من رصيد رسايل باقتك.'),
        Fld('descr', 'اكتب اللي الزبون بيسأل عنه', '', (_) => ed.mark(), controller: c['descr'], lines: 7, max: 8000, helper: 'البوت بيرد من الكلام ده. سطر يبدأ بـ - بيبقى نقطة.'),
        if (en) Fld('descrEn', 'الوصف بالإنجليزي', '', (_) => ed.mark(), controller: c['descrEn'], lines: 5, max: 8000, ltr: true),
      ]);

  Widget _specs() => Gap([
        for (var i = 0; i < specs.length; i++)
          CardBox(
            padding: const EdgeInsets.fromLTRB(12, 12, 4, 12),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Expanded(
                child: Gap([
                  Two(Fld(ed.k('s0$i'), 'المواصفة', '${specs[i][0]}', (x) => ed.mark(specs[i][0] = x), max: 60, hint: 'الخامة'),
                      Fld(ed.k('s1$i'), 'قيمتها', '${specs[i][1]}', (x) => ed.mark(specs[i][1] = x), max: 120, hint: 'قطن 100%')),
                  if (en)
                    Two(Fld(ed.k('s2$i'), 'بالإنجليزي', '${specs[i][2]}', (x) => ed.mark(specs[i][2] = x), ltr: true, hint: 'Fabric'),
                        Fld(ed.k('s3$i'), 'قيمتها بالإنجليزي', '${specs[i][3]}', (x) => ed.mark(specs[i][3] = x), ltr: true, hint: '100% cotton')),
                ], gap: 8),
              ),
              IconButton(tooltip: 'شيلها', icon: const Icon(Icons.close_rounded), onPressed: () => ed.redo(() => specs.removeAt(i))),
            ]),
          ),
        Align(alignment: AlignmentDirectional.centerStart, child: SmallBtn('مواصفة', () => ed.redo(() => specs.add(['', '', '', ''])), icon: Icons.add_rounded)),
      ]);

  Widget _goes() => Gap([
        const Text('بتظهر للزبون في السلة، والبوت بيرشّح منها.'),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: BusyButton('اختار', ghost: true, onPressed: () async {
            final had = await prodNames(goes);
            if (!mounted) return;
            final l = await pickProducts(context, title: 'منتجات بتكمّله', picked: had);
            if (l == null) return;
            ed.draw(() => p!['goes'] = <int>[for (final x in l) if (x.i('id') != id) x.i('id')].take(8).toList());
          }),
        ),
        Hint(goes.isEmpty ? 'لسه ماخترتش.' : prods(goes.length)),
      ]);

  Widget _ask() => Gap([
        const Text('للمنتج المعمول مخصوص: اسم محفور، رسالة، أو صورة. بتظهر في صفحة المنتج وتوصلك مع الأوردر.'),
        for (var i = 0; i < ask.length; i++) _askOne(i),
        if (ask.length < 4)
          Align(
              alignment: AlignmentDirectional.centerStart,
              child: SmallBtn('ضيف خانة', () => ed.redo(() => ask.add(<String, dynamic>{'k': 'text', 'n': <dynamic>['', ''], 'req': false, 'max': 40})), icon: Icons.add_rounded)),
      ]);

  Widget _askOne(int i) {
    final a = ask[i], n = a['n'] as List;
    return CardBox(
      color: Sb.of(context).soft,
      child: Gap([
        Fld(ed.k('ak0$i'), 'العنوان', '${n[0]}', (x) => ed.mark(n[0] = x), max: 60, hint: 'الاسم المحفور'),
        if (en) Fld(ed.k('ak1$i'), 'بالإنجليزي', '${n[1]}', (x) => ed.mark(n[1] = x), max: 60, ltr: true),
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: Sel<String>('نوعه', a.s('k', 'text'), const [('text', 'سطر'), ('long', 'كلام أطول'), ('pic', 'صورة')], (x) => ed.draw(() => a['k'] = x))),
          if (a.s('k') != 'pic') ...[
            const SizedBox(width: 8),
            Expanded(
                child: Fld(ed.k('akm$i'), 'أقصى حروف', '${a.i('max', 40)}', (x) {
              a['max'] = numOf(x) > 0 ? numOf(x).round() : 40;
              ed.mark();
            }, number: true)),
          ],
        ]),
        SwitchRow(title: 'إجباري', value: a.b('req'), onChanged: (x) => ed.draw(() => a['req'] = x)),
        Align(alignment: AlignmentDirectional.centerStart, child: SmallBtn('شيله', () => ed.redo(() => ask.removeAt(i)))),
      ], gap: 8),
    );
  }

  Widget _visible() {
    final d = p!;
    return Gap([
      Sel<String>('', d.s('status', 'active'), const [('active', 'ظاهر للزباين'), ('hidden', 'مخفي')], (x) => ed.draw(() => d['status'] = x)),
      SwitchRow(title: 'منتج مميز', sub: 'بيتقدّم في «الأكتر طلبًا» والبوت بيرشّحه', value: d.b('feat'), onChanged: (x) => ed.draw(() => d['feat'] = x)),
    ]);
  }

  Widget _cats() {
    final d = p!, s = Sb.of(context);
    final tops = ShopSt.tops;
    if (tops.isEmpty) {
      return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        const Hint('لسه مفيش أقسام. تقدر تضيفها من «الأقسام» وترجع.'),
        const SizedBox(height: 8),
        SmallBtn('الأقسام', () async {
          await context.push('/m/categories');
          try {
            await ShopSt.load();
          } catch (_) {}
          if (mounted) setState(() {});
        }),
      ]);
    }
    Widget row(Json k, bool sub) {
      final kid = k.i('id'), on = cats.contains(kid), main = d.i('main') == kid;
      return InkWell(
        onTap: () => pick(kid, !on),
        child: Padding(
          padding: EdgeInsetsDirectional.only(start: sub ? 26 : 0),
          child: Row(children: [
            Checkbox(value: on, onChanged: (x) => pick(kid, x == true)),
            Expanded(child: Text(k.s('name'), style: TextStyle(fontWeight: sub ? FontWeight.w400 : FontWeight.w600))),
            if (on && cats.length > 1)
              main ? Pill('الأساسي', color: s.brand) : TextButton(onPressed: () => ed.draw(() => d['main'] = kid), child: const Text('خلّيه الأساسي')),
          ]),
        ),
      );
    }

    return Column(children: [
      for (final k in tops) ...[row(k, false), for (final x in ShopSt.subsOf(k.i('id'))) row(x, true)],
    ]);
  }

  void pick(int kid, bool on) {
    final d = p!;
    if (on && !cats.contains(kid) && cats.length >= 10) {
      toast(context, 'أقصى 10 أقسام للمنتج الواحد.', error: true);
      return;
    }
    ed.draw(() {
      if (on) {
        if (!cats.contains(kid)) cats.add(kid);
        if (d.i('main') == 0) d['main'] = kid;
      } else {
        cats.remove(kid);
        if (d.i('main') == kid) d['main'] = cats.isEmpty ? 0 : cats.first;
      }
    });
  }

  Widget _details() => Gap([
        Fld('brand', 'الماركة', '', (_) => ed.mark(), controller: c['brand'], max: 60),
        Fld('unit', 'الوحدة', '', (_) => ed.mark(), controller: c['unit'], max: 20, hint: 'قطعة، كيلو، علبة'),
        if (vars.isEmpty) Fld('sku', 'كود المنتج', '', (_) => ed.mark(), controller: c['sku'], max: 60, ltr: true),
        Fld('tags', 'كلمات بحث', '', (_) => ed.mark(), controller: c['tags'], max: 300, hint: 'عباية، خروج، كريب', helper: 'الأسماء التانية اللي الزبون بيقولها'),
        Two(Fld('min', 'أقل كمية', '', (_) => ed.mark(), controller: c['min'], number: true), Fld('max', 'أقصى كمية', '', (_) => ed.mark(), controller: c['max'], number: true)),
      ]);

  Widget _seo() => Gap([
        Fld('metaTitle', 'العنوان', '', (_) => ed.mark(), controller: c['metaTitle'], max: 120, hint: c['name']!.text),
        Fld('metaDesc', 'الوصف', '', (_) => ed.mark(), controller: c['metaDesc'], max: 300, lines: 3),
        Fld('slug', 'اللينك', '', (_) => ed.mark(), controller: c['slug'], max: 80, ltr: true),
      ]);
}
