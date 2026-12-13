// Pieces of the product editor that the category editor uses too, from the web's catalog.js:
//   GuideEditor   SB.guide: a size chart {head, rows, note} (up to 8 columns), on a product or a whole category
//   ExtrasEditor  SB.fields: the template's own fields (meta.extras: bool, choice, many, range, num, text2, rows, image, text)
//   stockLog      «سجل الحركة» (GET stock&id=) and «تعديل بعد الجرد» (POST stock {product, variant, q, note})
//   pickColor     the web's <input type=color>: the named colours of COLORS, or a hex
//   ImgBox        SB.imgBox: one picture of the store (a category's, a template field's)
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';
import 'paged_list.dart';

// ---------------- colours ----------------
const colors = {
  'أسود': '#161616', 'أبيض': '#f4f4f2', 'أحمر': '#c8202a', 'أزرق': '#2f5fb0', 'كحلي': '#1f2c4d', 'سماوي': '#8fc1dd', 'أخضر': '#2f8a4a', 'زيتي': '#6b7340', 'فستقي': '#a9c88a', 'أصفر': '#f0c330',
  'برتقالي': '#e8812f', 'بيج': '#d9c4a0', 'بني': '#7a4e2f', 'جملي': '#b98a5a', 'هافان': '#9a5f35', 'رمادي': '#8f9196', 'فضي': '#c3c6ca', 'دهبي': '#c9a24b', 'ذهبي': '#c9a24b', 'بنفسجي': '#7a4a9c',
  'موف': '#b29bd0', 'وردي': '#e9a6b8', 'بينك': '#e9a6b8', 'فوشيا': '#c9307f', 'نبيتي': '#6f1f2f', 'تركواز': '#2fa39b', 'بترولي': '#1f5f6b', 'كشمير': '#c9a79a', 'أوف وايت': '#f0ebe0',
};
String normAr(String s) => s.replaceAll(RegExp('[أإآ]'), 'ا').replaceAll('ة', 'ه').replaceAll('ى', 'ي').trim();

/// the web's hexOf: a colour's name to its shade ("" = unknown)
String hexOf(String n) {
  final m = normAr(n);
  for (final k in colors.keys) {
    if (normAr(k) == m) return colors[k]!;
  }
  for (final k in colors.keys) {
    if (m.startsWith(normAr(k))) return colors[k]!;
  }
  return '';
}

Color? colorOf(String hex) {
  final h = hex.replaceFirst('#', '');
  if (!RegExp(r'^[0-9a-fA-F]{6}$').hasMatch(h)) return null;
  return Color(int.parse('ff$h', radix: 16));
}

/// a shade for a colour value: one of the named ones, or a hex typed in
Future<String?> pickColor(BuildContext context, String name, String now) async {
  final c = TextEditingController(text: now);
  final seen = <String>{};
  final r = await sheet<String>(context,
      title: 'درجة «$name»',
      builder: (x, set) => Gap([
            Wrap(spacing: 10, runSpacing: 10, children: [
              for (final e in colors.entries)
                if (seen.add(e.value))
                  InkWell(
                    onTap: () => Navigator.pop(x, e.value),
                    borderRadius: BorderRadius.circular(99),
                    child: Column(mainAxisSize: MainAxisSize.min, children: [
                      Container(
                          width: 34,
                          height: 34,
                          decoration: BoxDecoration(color: colorOf(e.value), shape: BoxShape.circle, border: Border.all(color: e.value == now ? Sb.of(x).brand : Sb.of(x).line, width: e.value == now ? 3 : 1))),
                      Text(e.key, style: const TextStyle(fontSize: 11)),
                    ]),
                  ),
            ]),
            Row(children: [
              Expanded(child: Fld('hex', 'أو اكتب الدرجة', now, (_) {}, controller: c, ltr: true, hint: '#999999', max: 7)),
              const SizedBox(width: 10),
              FilledButton(onPressed: () => Navigator.pop(x, c.text.trim()), child: const Text('تمام')),
            ]),
          ]));
  disposeLater(c);
  if (r == null) return null;
  final h = r.startsWith('#') ? r : '#$r';
  return colorOf(h) == null ? null : h.toLowerCase();
}

// ---------------- a size chart ----------------
class GuideEditor extends StatelessWidget {
  final Json owner; // owner['guide']: {head, rows, note} or null
  final Ed ed;
  final String hint;
  const GuideEditor(this.owner, this.ed, {super.key, this.hint = 'بيظهر في صفحة المنتج جنب المقاسات.'});

  @override
  Widget build(BuildContext context) {
    final g = owner['guide'];
    if (g is! Map) {
      return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        SmallBtn(
            'جدول مقاسات',
            () => ed.redo(() => owner['guide'] = <String, dynamic>{
                  'head': <dynamic>['المقاس', 'الصدر', 'الطول'],
                  'rows': <dynamic>[
                    <dynamic>['S', '', ''],
                    <dynamic>['M', '', ''],
                    <dynamic>['L', '', '']
                  ],
                  'note': ''
                }),
            icon: Icons.add_rounded),
        Hint(hint),
      ]);
    }
    final m = g as Json;
    final head = m['head'] as List, rows = m['rows'] as List;
    Widget cell(String id, String v, ValueChanged<String> f) => SizedBox(width: 92, child: Fld(ed.k(id), '', v, (x) {
          f(x);
          ed.mark();
        }, max: 40, dense: true));
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            for (var c = 0; c < head.length; c++) Padding(padding: const EdgeInsetsDirectional.only(end: 6, bottom: 6), child: cell('gh$c', '${head[c] ?? ''}', (x) => head[c] = x)),
          ]),
          for (var r = 0; r < rows.length; r++)
            Row(children: [
              for (var c = 0; c < head.length; c++)
                Padding(
                    padding: const EdgeInsetsDirectional.only(end: 6, bottom: 6),
                    child: cell('g$r-$c', c < (rows[r] as List).length ? '${(rows[r] as List)[c] ?? ''}' : '', (x) {
                      final row = rows[r] as List;
                      while (row.length <= c) {
                        row.add('');
                      }
                      row[c] = x;
                    })),
              IconButton(tooltip: 'شيل السطر', icon: const Icon(Icons.close_rounded, size: 20), onPressed: () => ed.redo(() => rows.removeAt(r))),
            ]),
        ]),
      ),
      Wrap(spacing: 8, runSpacing: 8, children: [
        SmallBtn('سطر', () => ed.redo(() => rows.add([for (final _ in head) ''])), icon: Icons.add_rounded),
        if (head.length < 8)
          SmallBtn('عمود', () => ed.redo(() {
                head.add('');
                for (final r in rows) {
                  (r as List).add('');
                }
              }), icon: Icons.add_rounded),
        SmallBtn('شيل الجدول', () => ed.redo(() => owner['guide'] = null)),
      ]),
      const SizedBox(height: 10),
      Fld(ed.k('gn'), 'ملاحظة تحت الجدول', m.s('note'), (x) {
        m['note'] = x;
        ed.mark();
      }, hint: 'المقاسات بالسنتيمتر', max: 300),
    ]);
  }
}

// ---------------- one picture of the store ----------------
class ImgBox extends StatefulWidget {
  final String path, title;
  final String? hint;
  final String alt;
  final ValueChanged<String> onChanged; // the new path, "" = taken out
  const ImgBox({super.key, required this.path, required this.title, this.hint, this.alt = '', required this.onChanged});
  @override
  State<ImgBox> createState() => _ImgBoxState();
}

class _ImgBoxState extends State<ImgBox> {
  bool busy = false;
  Future<void> up() async {
    final l = await pickPics(context, room: 1);
    if (l.isEmpty || !mounted) return;
    setState(() => busy = true);
    try {
      final im = await uploadPic(l.first, alt: widget.alt);
      widget.onChanged(im.s('path'));
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Row(children: [
      busy ? const SizedBox(width: 64, height: 64, child: Center(child: CircularProgressIndicator(strokeWidth: 2.4))) : ProdPic(ShopSt.src(widget.path), size: 64),
      const SizedBox(width: 12),
      Expanded(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(widget.title, style: const TextStyle(fontWeight: FontWeight.w600)),
          if (widget.hint != null) Text(widget.hint!, style: TextStyle(color: s.muted, fontSize: 12.5)),
          const SizedBox(height: 6),
          Wrap(spacing: 8, children: [
            SmallBtn(widget.path.isEmpty ? 'ارفع صورة' : 'غيّرها', busy ? null : up),
            if (widget.path.isNotEmpty) SmallBtn('شيلها', () => widget.onChanged('')),
          ]),
        ]),
      ),
    ]);
  }
}

// ---------------- the template's own fields ----------------
class ExtrasEditor extends StatelessWidget {
  final List<Json> defs;
  final Json val; // the product's extra
  final Ed ed;
  final bool en;
  const ExtrasEditor(this.defs, this.val, this.ed, {super.key, required this.en});

  @override
  Widget build(BuildContext context) => Gap([for (var i = 0; i < defs.length; i++) _one(context, i, defs[i])]);

  Widget _one(BuildContext context, int i, Json f) {
    final k = f.s('k'), t = f.s('t'), n = f.s('n'), hint = f.s('hint');
    final v = val[k];
    final help = hint.isEmpty ? null : hint;
    final opts = f.l('opts').whereType<List>().toList();
    switch (t) {
      case 'bool':
        return SwitchRow(title: n, sub: help, value: v == null ? f.b('def') : v == true, onChanged: (x) => ed.draw(() => val[k] = x));
      case 'choice':
        final now = v == null ? (f['def'] == null ? '' : '${f['def']}') : '$v';
        return Sel<String>(n, now, [('', '—'), for (final o in opts) ('${o[0]}', '${o.length > 1 ? o[1] : o[0]}')], (x) => ed.draw(() => putVal(val, k, x)), helper: help);
      case 'many':
        final have = (v is List ? v : const []).map((x) => '$x').toSet();
        return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(n, style: const TextStyle(fontWeight: FontWeight.w600)),
          Wrap(spacing: 8, children: [
            for (final o in opts)
              FilterChip(
                label: Text('${o.length > 1 ? o[1] : o[0]}'),
                selected: have.contains('${o[0]}'),
                onSelected: (on) => ed.draw(() {
                  final l = have.where((x) => x != '${o[0]}').toList();
                  if (on) l.add('${o[0]}');
                  putVal(val, k, l);
                }),
              ),
          ]),
          if (help != null) Hint(help),
        ]);
      case 'range':
        return _Range(f, val, ed);
      case 'num':
        return Fld(ed.k('x$i'), n, v == null ? '' : '$v', (x) {
          putVal(val, k, x.trim().isEmpty ? '' : tidy(numOf(x)));
          ed.mark();
        }, decimal: true, hint: f['def'] == null ? null : '${f['def']}', helper: help);
      case 'text2':
        final p = v is List ? [for (final x in v) '$x'] : ['${v ?? ''}', ''];
        final d = f['def'] is List ? [for (final x in f.l('def')) '$x'] : ['', ''];
        void set2(int j, String x) {
          final l = val[k] is List ? [for (final y in val[k] as List) '$y'] : ['${val[k] ?? ''}', ''];
          while (l.length < 2) {
            l.add('');
          }
          l[j] = x;
          if (l[0].isEmpty && l[1].isEmpty) {
            val.remove(k);
          } else {
            val[k] = [l[0], l[1]];
          }
          ed.mark();
        }

        final ar = Fld(ed.k('x$i-0'), n, p.isNotEmpty ? p[0] : '', (x) => set2(0, x), max: 300, hint: d.isNotEmpty && d[0].isNotEmpty ? d[0] : null, helper: en ? null : help);
        if (!en) return ar;
        return Gap([ar, Fld(ed.k('x$i-1'), '$n (English)', p.length > 1 ? p[1] : '', (x) => set2(1, x), max: 300, ltr: true, hint: d.length > 1 && d[1].isNotEmpty ? d[1] : 'English', helper: help)], gap: 8);
      case 'rows':
        final l = v is List ? v : const [];
        final cols = f.l('cols').whereType<List>().toList();
        return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(n, style: const TextStyle(fontWeight: FontWeight.w600)),
          const SizedBox(height: 6),
          for (var j = 0; j < l.length; j++)
            Padding(
              padding: const EdgeInsets.only(bottom: 8),
              child: CardBox(
                padding: const EdgeInsets.fromLTRB(10, 10, 4, 10),
                child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Expanded(
                      child: Gap([
                    for (final c in cols)
                      Fld(ed.k('x$i-$j-${c[0]}'), '${c.length > 1 ? c[1] : c[0]}', l[j] is Map ? '${(l[j] as Map)['${c[0]}'] ?? ''}' : '', (x) {
                        (l[j] as Map)['${c[0]}'] = x;
                        ed.mark();
                      }, max: 200),
                  ], gap: 8)),
                  IconButton(
                      tooltip: 'شيل السطر',
                      icon: const Icon(Icons.close_rounded),
                      onPressed: () => ed.redo(() {
                            (val[k] as List).removeAt(j);
                            if ((val[k] as List).isEmpty) val.remove(k);
                          })),
                ]),
              ),
            ),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: SmallBtn(
                'سطر',
                () => ed.redo(() {
                      final r = <String, dynamic>{for (final c in cols) '${c[0]}': ''};
                      val[k] = [...(val[k] is List ? val[k] as List : const []), r].take(30).toList();
                    }),
                icon: Icons.add_rounded),
          ),
          if (help != null) Hint(help),
        ]);
      case 'image':
        return ImgBox(path: v is String ? v : '', title: n, hint: help, onChanged: (x) => ed.draw(() => putVal(val, k, x)));
      default:
        return Fld(ed.k('x$i'), n, v == null ? '' : '$v', (x) {
          putVal(val, k, x);
          ed.mark();
        }, max: 300, hint: f['def'] == null ? null : '${f['def']}', helper: help);
    }
  }
}

class _Range extends StatefulWidget {
  final Json f, val;
  final Ed ed;
  const _Range(this.f, this.val, this.ed);
  @override
  State<_Range> createState() => _RangeState();
}

class _RangeState extends State<_Range> {
  @override
  Widget build(BuildContext context) {
    final f = widget.f, k = f.s('k'), v = widget.val[k];
    final mn = f['min'] is num ? (f['min'] as num).toDouble() : 0.0, mx = f['max'] is num ? (f['max'] as num).toDouble() : 100.0;
    final set = v is num;
    final now = (set ? v.toDouble() : ((mn + mx) / 2).roundToDouble()).clamp(mn, mx);
    final ends = f.l('ends');
    final s = Sb.of(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Row(children: [
        Expanded(child: Text(f.s('n'), style: const TextStyle(fontWeight: FontWeight.w600))),
        if (set) Text(fmt(now), style: TextStyle(color: s.brand, fontWeight: FontWeight.w700)),
        if (set)
          TextButton(
              onPressed: () {
                widget.val.remove(k);
                widget.ed.mark();
                setState(() {});
              },
              child: const Text('امسح')),
      ]),
      Row(children: [
        if (ends.length > 1) Text('${ends[0]}', style: TextStyle(color: s.muted, fontSize: 12.5)),
        Expanded(
          child: Slider(
            value: now,
            min: mn,
            max: mx,
            divisions: (mx - mn).round() > 0 ? (mx - mn).round() : null,
            onChanged: (x) => setState(() {
              widget.val[k] = tidy(x.roundToDouble());
              widget.ed.mark();
            }),
          ),
        ),
        if (ends.length > 1) Text('${ends[1]}', style: TextStyle(color: s.muted, fontSize: 12.5)),
      ]),
      if (f.s('hint').isNotEmpty) Hint(f.s('hint')),
    ]);
  }
}

// ---------------- the stock's record and the count of the shelf ----------------
const _reasons = {'set': 'تعديل', 'first': 'أول كمية', 'order': 'أوردر', 'back': 'رجع من أوردر', 'count': 'جرد', 'edit': 'تعديل أوردر', 'excel': 'Excel'};

/// «سجل الكمية»: [cnt] = the sizes that can be counted (saved ones: {id, o, stock}); [onSet] gets the variant and its new quantity
Future<void> stockLog(BuildContext context, {required int product, required List<Json> cnt, required void Function(int variant, int stock) onSet}) async {
  List<Json> l;
  try {
    l = asJson({'l': await shopGet('stock', {'id': '$product'})}).ls('l');
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
    return;
  }
  if (!context.mounted) return;
  var v = cnt.isEmpty ? 0 : cnt.first.i('id');
  final q = TextEditingController(), note = TextEditingController();
  String label(Json x) => [for (final o in x.l('o')) '$o'].join(' / ');
  await sheet<void>(context,
      title: 'سجل الكمية',
      builder: (c, set) {
        final s = Sb.of(c);
        return Gap([
          if (cnt.isNotEmpty)
            CardBox(
              color: s.soft,
              child: Gap([
                const Text('تعديل بعد الجرد', style: TextStyle(fontWeight: FontWeight.w700)),
                if (cnt.length > 1) Sel<int>('أنهي واحد؟', v, [for (final x in cnt) (x.i('id'), '${label(x)} (${fmt(x.i('stock'))})')], (x) => set(() => v = x)),
                Fld('sq', 'الكمية اللي لقيتها', '', (_) {}, controller: q, number: true),
                Fld('sn', 'ملاحظة', '', (_) {}, controller: note, hint: 'جرد نوفمبر', max: 120),
                Align(
                  alignment: AlignmentDirectional.centerStart,
                  child: BusyButton('سجّلها', ghost: true, onPressed: () async {
                    if (v == 0) return;
                    final r = await shopPost('stock', {'product': product, 'variant': v, 'q': numOf(q.text).round(), 'note': note.text.trim()});
                    final nv = r.m('product').ls('vars').where((x) => x.i('id') == v).firstOrNull;
                    if (nv != null) onSet(v, nv.i('stock'));
                    if (c.mounted) Navigator.pop(c);
                    if (context.mounted) toast(context, 'الكمية اتعدّلت ✅');
                  }),
                ),
              ], gap: 10),
            ),
          if (l.isEmpty) const Hint('لسه مفيش حركة.'),
          // 10 a page (the web's «سجل الكمية» pager)
          if (l.isNotEmpty)
            PagedList(items: l, say: (n) => '${fmt(n)} حركة', row: (_, x) => Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('${_reasons[x.s('r')] ?? x.s('r')}${x.i('no') > 0 ? ' #${x.i('no')}' : ''}', style: const TextStyle(fontWeight: FontWeight.w600)),
                  Text([dateTime(x.s('at')), if (x.s('o').isNotEmpty) x.s('o'), if (x.s('n').isNotEmpty) x.s('n')].join(' · '), style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ),
              Text('${x.i('d') > 0 ? '+' : ''}${x.i('d')}', textDirection: TextDirection.ltr, style: TextStyle(color: x.i('d') < 0 ? s.err : s.ok, fontWeight: FontWeight.w700)),
              const SizedBox(width: 12),
              SizedBox(width: 46, child: Text(fmt(x.i('a')), textAlign: TextAlign.end)),
            ])),
        ], gap: 10);
      });
  disposeLater(q);
  disposeLater(note);
}
