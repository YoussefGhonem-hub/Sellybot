// «متجري»: what the products and categories screens share, from the web's shop-admin/app.js and catalog.js:
//   ShopSt        the store's state (GET shop.ashx?a=state, the web's st()): cats, counts, limits, draft.langs, noEn, cat, biz, img
//   shopGet/Post  api/shop.ashx (?a= / {a, ...}); a POST's answer with cats or state updates ShopSt, like the web's post()
//   pickPics / uploadPic   the camera or the gallery, made smaller here (pic.dart) and sent as `image {id: 0, data, small, w, h, alt}`
//   pickProducts  the web's SB.prods: search, pick one or several products
//   plural, mny, catOpts, ProdPic, Sel, Fld, DesktopNote and the small pieces the screens use
import 'dart:convert';
import 'dart:math';

import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:image_picker/image_picker.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/config.dart';
import '../../core/me.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'pic.dart';

// ---------------- the store's state ----------------
class ShopSt {
  ShopSt._();
  static final state = ValueNotifier<Json>(<String, dynamic>{});
  static Json get st => state.value;

  static Future<Json> load() async {
    final s = asJson(await Api.I.get('shop.ashx', q: {'a': 'state'}));
    state.value = s;
    return s;
  }

  /// the answer of a POST: `state` replaces it, `cats` replaces the categories (the web's post())
  static Json take(dynamic r) {
    final j = asJson(r);
    if (j['state'] is Map) {
      state.value = asJson(j['state']);
    } else if (j['cats'] is List && st.isNotEmpty) {
      state.value = {...st, 'cats': j['cats']};
    }
    return j;
  }

  static List<Json> get cats => st.ls('cats');
  static List<Json> get tops => cats.where((k) => k.i('parent') == 0).toList();
  static List<Json> subsOf(int id) => cats.where((k) => k.i('parent') == id).toList();
  static bool get en => st.m('draft').s('langs', 'ar') != 'ar';
  static int limit(String k, int or) => st.m('limits').i(k, or);
  static int get products => st.m('counts').i('products');
  static String get template => st.m('draft').s('template', 'selly');

  /// SB.src: a stored path (17/abc.jpg) as its picture's address, the small copy unless [big]
  static String src(String path, {bool big = false}) => path.isEmpty ? '' : st.s('img') + (big ? path : path.replaceFirstMapped(RegExp(r'(\.\w+)$'), (m) => '-s${m[1]}'));

  static String catName(int id) {
    for (final k in cats) {
      if (k.i('id') == id) return k.s('name');
    }
    return '';
  }

  /// the web's catOpts: [0, all], each main one and its subs under it ("— "), and [-1, none] when given
  static List<(int, String)> catOpts(String all, [String? none]) => [
        (0, all),
        for (final k in tops) ...[(k.i('id'), k.s('name')), for (final s in subsOf(k.i('id'))) (s.i('id'), '— ${s.s('name')}')],
        if (none != null) (-1, none),
      ];
}

Future<dynamic> shopGet(String a, [Map<String, String>? q]) => Api.I.get('shop.ashx', q: {'a': a, ...?q});
Future<Json> shopPost(String a, [Json? body]) async => ShopSt.take(await Api.I.post('shop.ashx', {'a': a, ...?body}));

/// a check before sending, shown like the server's own messages (BusyButton shows it)
Never fail(String message) => throw ApiError(400, 'form', message);

/// the web's plural(n, one, two, few, many)
String plural(num n, String one, String two, String few, String many) => n == 1 ? one : n == 2 ? two : n >= 3 && n <= 10 ? '${fmt(n)} $few' : '${fmt(n)} $many';
String prods(num n) => plural(n, 'منتج واحد', 'منتجين', 'منتجات', 'منتج');

/// the web's mny: "٣٥٠ ج"
String mny(num? n) => '${fmt(n ?? 0, 2)} ج';

/// a number field's value (Arabic digits too), 0 when empty
double numOf(String s) => readNumber(s) ?? 0;
String numText(num? n) => n == null || n == 0 ? '' : (n == n.roundToDouble() ? n.round().toString() : n.toString());

/// a deep copy that can be changed freely (the server's JSON as plain maps and lists)
Json copyJson(Object? o) => asJson(jsonDecode(jsonEncode(o)));

// ---------------- pictures ----------------
/// the web's «ارفع صور المنتج»: the camera, or several from the gallery (at most [room])
Future<List<XFile>> pickPics(BuildContext context, {int room = 8}) async {
  final cam = await pickFrom<bool>(context, title: 'الصورة منين؟', items: const [true, false], label: (v) => v ? '📷 صوّر دلوقتي' : '🖼️ من الصور');
  if (cam == null) return [];
  final p = ImagePicker();
  // the phone makes it smaller first (and a HEIC a JPEG); pic.dart then makes the web's sizes
  if (cam) {
    final x = await p.pickImage(source: ImageSource.camera, maxWidth: 2600, maxHeight: 2600, imageQuality: 92, requestFullMetadata: false);
    return x == null ? [] : [x];
  }
  if (room <= 1) {
    final x = await p.pickImage(source: ImageSource.gallery, maxWidth: 2600, maxHeight: 2600, imageQuality: 92, requestFullMetadata: false);
    return x == null ? [] : [x];
  }
  return p.pickMultiImage(limit: max(2, room), maxWidth: 2600, maxHeight: 2600, imageQuality: 92, requestFullMetadata: false);
}

/// SB.upload: made smaller here, then `image {id: 0, data, small, w, h, alt}`; the answer's image ({id, path, url, small, w, h, alt}) with the web's note
Future<Json> uploadPic(XFile f, {String alt = ''}) async {
  final pic = await compute(shrinkPic, await f.readAsBytes());
  if (pic == null) fail('الصورة دي مش بتتفتح. احفظها JPG وجرّب.');
  final r = asJson(await Api.I.post('shop.ashx', {'a': 'image', 'id': 0, 'data': pic.data, 'small': pic.small, 'w': pic.w, 'h': pic.h, 'alt': alt}));
  final im = r.m('image');
  im['note'] = pic.note;
  return im;
}

// ---------------- the template's own fields ----------------
final _metas = <String, Json>{};

/// SB.meta: the template's meta file (`shop/t/ID.meta.json`, on the site, not under api/)
Future<Json> tplMeta(String id) async {
  final had = _metas[id];
  if (had != null) return had;
  Json m;
  try {
    final r = await Api.I.get('${Config.base}/shop/t/$id.meta.json');
    m = r is String ? asJson(jsonDecode(r)) : asJson(r);
  } catch (_) {
    m = <String, dynamic>{};
  }
  if (m['extras'] is! List) m = {'id': id, 'n': [id, id], 'extras': <dynamic>[], 'opts': <dynamic>[], 'look': <dynamic>[]};
  return _metas[id] = m;
}

// ---------------- small pieces ----------------
/// a picture from the server, or the web's picture icon when there's none
class ProdPic extends StatelessWidget {
  final String url;
  final double size;
  final Alignment align;
  final double radius;
  const ProdPic(this.url, {super.key, this.size = 52, this.align = Alignment.center, this.radius = 10});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final none = Container(color: s.soft, alignment: Alignment.center, child: Icon(Icons.image_outlined, color: s.muted, size: size * .42));
    return ClipRRect(
      borderRadius: BorderRadius.circular(radius),
      child: SizedBox(
        width: size,
        height: size,
        child: url.isEmpty
            ? none
            : Image.network(url, fit: BoxFit.cover, alignment: align, cacheWidth: (size * 3).round(), errorBuilder: (_, _, _) => none, loadingBuilder: (c, child, p) => p == null ? child : Container(color: s.soft)),
      ),
    );
  }
}

/// the web's <select>: one of a few, with its label
class Sel<T> extends StatelessWidget {
  final String label;
  final T value;
  final List<(T, String)> items;
  final ValueChanged<T> onChanged;
  final String? helper;
  const Sel(this.label, this.value, this.items, this.onChanged, {super.key, this.helper});
  @override
  Widget build(BuildContext context) {
    final has = items.any((x) => x.$1 == value);
    return DropdownButtonFormField<T>(
      key: ValueKey('$label=$value'),
      initialValue: has ? value : null,
      isExpanded: true,
      decoration: InputDecoration(labelText: label.isEmpty ? null : label, helperText: helper, helperMaxLines: 3),
      items: [for (final x in items) DropdownMenuItem<T>(value: x.$1, child: Text(x.$2, overflow: TextOverflow.ellipsis))],
      onChanged: (v) {
        if (v != null) onChanged(v);
      },
    );
  }
}

/// a form field that keeps its own text ([id] makes a new one when the value was changed from outside)
class Fld extends StatelessWidget {
  final String id, label;
  final String initial;
  final ValueChanged<String> onChanged;
  final String? hint, helper, suffix;
  final int? max, lines;
  final bool number, decimal, ltr, dense;
  final TextEditingController? controller;
  const Fld(this.id, this.label, this.initial, this.onChanged, {super.key, this.hint, this.helper, this.suffix, this.max, this.lines, this.number = false, this.decimal = false, this.ltr = false, this.dense = false, this.controller});
  @override
  Widget build(BuildContext context) => TextFormField(
        key: controller == null ? ValueKey(id) : null,
        controller: controller,
        initialValue: controller == null ? initial : null,
        minLines: lines ?? 1,
        maxLines: lines == null ? 1 : lines! + 4,
        textDirection: ltr ? TextDirection.ltr : null,
        keyboardType: number || decimal ? TextInputType.numberWithOptions(decimal: decimal) : (lines != null ? TextInputType.multiline : null),
        inputFormatters: [if (max != null) LengthLimitingTextInputFormatter(max)],
        onChanged: onChanged,
        decoration: InputDecoration(labelText: label.isEmpty ? null : label, hintText: hint, helperText: helper, helperMaxLines: 3, suffixText: suffix, isDense: true),
      );
}

/// a hint line under a part (the web's .sm-hint)
class Hint extends StatelessWidget {
  final String text;
  final bool bad;
  const Hint(this.text, {super.key, this.bad = false});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(padding: const EdgeInsets.only(top: 6), child: Text(text, style: TextStyle(color: bad ? s.err : s.muted, fontSize: 13, height: 1.5)));
  }
}

/// a column of fields with room between them
class Gap extends StatelessWidget {
  final List<Widget> children;
  final double gap;
  const Gap(this.children, {super.key, this.gap = 12});
  @override
  Widget build(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        for (var i = 0; i < children.length; i++) ...[if (i > 0) SizedBox(height: gap), children[i]],
      ]);
}

/// two fields side by side (the web's .sm-2)
class Two extends StatelessWidget {
  final Widget a, b;
  const Two(this.a, this.b, {super.key});
  @override
  Widget build(BuildContext context) => Row(crossAxisAlignment: CrossAxisAlignment.start, children: [Expanded(child: a), const SizedBox(width: 10), Expanded(child: b)]);
}

/// a small outlined button (the web's .btn.ghost.sm)
class SmallBtn extends StatelessWidget {
  final String label;
  final VoidCallback? onPressed;
  final IconData? icon;
  final bool danger;
  const SmallBtn(this.label, this.onPressed, {super.key, this.icon, this.danger = false});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final st = OutlinedButton.styleFrom(minimumSize: const Size(0, 38), padding: const EdgeInsets.symmetric(horizontal: 12), foregroundColor: danger ? s.err : null, side: danger ? BorderSide(color: s.err.withValues(alpha: .5)) : null);
    return icon == null ? OutlinedButton(style: st, onPressed: onPressed, child: Text(label)) : OutlinedButton.icon(style: st, onPressed: onPressed, icon: Icon(icon, size: 18), label: Text(label));
  }
}

/// «الأسهل من الكمبيوتر»: the dashboard's link to the owner's WhatsApp (or the share sheet)
Future<void> sendDashboardLink(BuildContext context) async {
  const url = 'https://sellybot.online/dashboard.html';
  var phone = Me.I.value.s('phone');
  if (phone.isEmpty) phone = ShopSt.st.m('cat').s('owner');
  if (phone.isNotEmpty) return openWhatsApp(context, phone, url);
  return shareText(context, url);
}

class DesktopNote extends StatelessWidget {
  final String text;
  const DesktopNote(this.text, {super.key});
  @override
  Widget build(BuildContext context) => Note(text, icon: '💻', action: TextButton(onPressed: () => sendDashboardLink(context), child: const Text('ابعتلي اللينك')));
}

/// a controller given to a sheet's fields, let go a little after the sheet closed (it may still be drawing)
void disposeLater(TextEditingController c) => Future<void>.delayed(const Duration(seconds: 1), c.dispose);

/// what an editor screen keeps besides its data: [gen] makes its fields new after a change from outside
class Ed {
  final void Function(VoidCallback) setState;
  int gen = 0;
  bool dirty = false;
  Ed(this.setState);

  /// a value typed in: nothing to draw again. An assignment can be passed in: `ed.mark(v['sku'] = x)`
  void mark([Object? _]) => dirty = true;

  /// a change of what the screen shows (a row added, a switch): drawn again, the fields keep their state
  void draw([VoidCallback? f]) => setState(() {
        f?.call();
        dirty = true;
      });

  /// a change that moves fields (a row taken out, values filled in): every field made again from the data
  void redo([VoidCallback? f]) => setState(() {
        f?.call();
        gen++;
        dirty = true;
      });
  String k(String s) => '$s#$gen';
}

/// the web's put(): an empty value takes the key out
void putVal(Json o, String k, Object? v) {
  if (v == null || v == '' || (v is List && v.isEmpty)) {
    o.remove(k);
  } else {
    o[k] = v;
  }
}

/// a number as the web's num() leaves it: whole numbers as int
num tidy(double n) => n == n.roundToDouble() ? n.round() : n;

/// a bottom sheet with a title, its content and its buttons (the web's small panes)
Future<T?> sheet<T>(BuildContext context, {required String title, required Widget Function(BuildContext c, StateSetter set) builder}) {
  return showModalBottomSheet<T>(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    builder: (c) => Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.of(c).viewInsets.bottom),
      child: StatefulBuilder(
        builder: (c, set) => SingleChildScrollView(
          padding: const EdgeInsets.fromLTRB(20, 4, 20, 20),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
            Text(title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
            const SizedBox(height: 14),
            builder(c, set),
          ]),
        ),
      ),
    ),
  );
}

// ---------------- choosing products (SB.prods) ----------------
/// several products ([one] = the first one tapped); null = cancelled
Future<List<Json>?> pickProducts(BuildContext context, {String title = 'اختار المنتجات', List<Json> picked = const [], bool one = false, int cat = 0}) {
  return Navigator.of(context, rootNavigator: true).push<List<Json>>(MaterialPageRoute(fullscreenDialog: true, builder: (_) => _Picker(title: title, picked: picked, one: one, cat: cat)));
}

/// SB.prodNames: the names and pictures of these products
Future<List<Json>> prodNames(List<int> ids) async => ids.isEmpty ? <Json>[] : asJson(await shopGet('products', {'ids': ids.join(',')})).ls('list');

class _Picker extends StatefulWidget {
  final String title;
  final List<Json> picked;
  final bool one;
  final int cat;
  const _Picker({required this.title, required this.picked, required this.one, required this.cat});
  @override
  State<_Picker> createState() => _PickerState();
}

class _PickerState extends State<_Picker> {
  late final sel = <int, Json>{for (final x in widget.picked) x.i('id'): x};
  String q = '';
  int page = 0, total = 0, size = 50, seq = 0;
  List<Json>? list;
  Object? err;

  @override
  void initState() {
    super.initState();
    go();
  }

  Future<void> go({bool more = false}) async {
    final n = ++seq;
    try {
      final r = asJson(await shopGet('products', {'q': q, 'page': '$page', 'cat': '${widget.cat}', 'per': '50'}));   // the picker keeps 50 a «المزيد»
      if (n != seq || !mounted) return;
      setState(() {
        list = more ? [...?list, ...r.ls('list')] : r.ls('list');
        total = r.i('total');
        size = r.i('size', 50);
        err = null;
      });
    } catch (e) {
      if (mounted) setState(() => err = e);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final l = list;
    return Scaffold(
      appBar: AppBar(title: Text(widget.title), actions: [
        if (!widget.one) TextButton(onPressed: () => Navigator.pop(context, sel.values.toList()), child: Text(sel.isEmpty ? 'تمام' : 'تمام (${fmt(sel.length)})')),
      ]),
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 4, 16, 8),
          child: SearchBox(
              hint: 'دوّر باسم المنتج',
              delay: const Duration(milliseconds: 250),
              onChanged: (v) {
                q = v;
                page = 0;
                go();
              }),
        ),
        Expanded(
          child: l == null
              ? (err == null ? const Center(child: CircularProgressIndicator()) : ErrorState(message: errText(err!), onRetry: go))
              : l.isEmpty
                  ? const EmptyState('مفيش منتجات بالاسم ده.')
                  : ListView(padding: const EdgeInsets.fromLTRB(16, 0, 16, 40), children: [
                      for (final x in l)
                        Padding(
                          padding: const EdgeInsets.only(bottom: 8),
                          child: CardBox(
                            padding: const EdgeInsets.all(10),
                            border: sel.containsKey(x.i('id')) ? s.brand : null,
                            onTap: () {
                              if (widget.one) {
                                Navigator.pop(context, [x]);
                                return;
                              }
                              setState(() => sel.containsKey(x.i('id')) ? sel.remove(x.i('id')) : sel[x.i('id')] = x);
                            },
                            child: Row(children: [
                              ProdPic(x.s('img'), size: 44),
                              const SizedBox(width: 10),
                              Expanded(
                                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                                Text(x.s('name'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
                                Text(mny(x.n('now')), style: TextStyle(color: s.muted, fontSize: 13)),
                              ])),
                              if (sel.containsKey(x.i('id'))) Icon(Icons.check_circle_rounded, color: s.brand),
                            ]),
                          ),
                        ),
                      if (total > (page + 1) * size)
                        Center(
                            child: SmallBtn('المزيد', () {
                          page++;
                          go(more: true);
                        })),
                    ]),
        ),
      ]),
    );
  }
}
