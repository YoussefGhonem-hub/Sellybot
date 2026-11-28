// What every «متجري» screen of this folder shares (the web's shop-admin/app.js frame):
//   - ShopState: GET api/shop.ashx?a=state (ShopOwner.State), kept here; a POST that answers {state} replaces it (app.js setState)
//   - shopGet / shopPost: api/shop.ashx?a=... and POST {a, ...}
//   - the words the web shares: BIZ (the 12 kinds of store), the status pill, plural()
//   - small form pieces: Two (Arabic + English), Pick (a choice from a bottom sheet), Seg (a few chips), NumField, ImageBox, SaveFab,
//     LeaveGuard («فيه تعديلات ماتحفظتش»), DeskNote («الأسهل من الكمبيوتر»), openPage (a screen on top without a route)
//   - uploadPicture: the web's SB.upload (POST {a:"image", data, small, w, h, alt})
import 'dart:async';
import 'dart:convert';

import 'package:flutter/foundation.dart';
import 'package:image/image.dart' as im;
import 'package:material_ui/material_ui.dart';

import '../../core/config.dart';
import '../../core/me.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';

// ---------------------------------------------------------------- the server

class ShopState extends ValueNotifier<Json> {
  ShopState._() : super(<String, dynamic>{});
  static final I = ShopState._();

  bool get loaded => value.isNotEmpty;

  Future<Json> load() async {
    final s = asJson(await Api.I.get('shop.ashx', q: {'a': 'state'}));
    value = s;
    return s;
  }

  Future<Json> ensure() async => loaded ? value : load();

  /// a POST's answer: {ok, state} replaces what we have (and {cats} the categories, like app.js post())
  void take(dynamic r) {
    final j = asJson(r);
    final s = j.mOrNull('state');
    if (s != null && s.isNotEmpty) {
      value = s;
    } else if (j['cats'] is List && loaded) {
      value = {...value, 'cats': j['cats']};
    }
  }

  /// the draft's look changed here (the server answered {dirty: true}); the state keeps the copy the screens read
  void setDraft(Json look) => value = {...value, 'draft': look, 'dirty': true};

  Json get settings => value.m('settings');
  Json get draft => value.m('draft');
  Json get service => value.m('service');
  String get status => value.s('status');
  bool get en => draft.s('langs', 'ar') != 'ar';
  Json? get carriers => value.mOrNull('carriers');

  /// a store picture: the small copy (name-s.ext) or the big one (SB.src)
  String img(String path, {bool big = false}) {
    if (path.isEmpty) return '';
    return value.s('img') + (big ? path : path.replaceFirstMapped(RegExp(r'(\.\w+)$'), (m) => '-s${m[1]}'));
  }

  /// the companies show only when the server sends them (the plan has them) and the plan doesn't hide them
  bool get hasCarriers => carriers != null && Me.I.can('carriers');
  List<Json> get linkedCarriers => (carriers?.ls('list') ?? const <Json>[]).where((x) => x.b('linked') && !x.b('soon')).toList();
}

Future<Json> shopGet(String a, [Map<String, String>? q]) async => asJson(await Api.I.get('shop.ashx', q: {'a': a, ...?q}));

Future<Json> shopPost(String a, [Json? body]) async {
  final r = asJson(await Api.I.post('shop.ashx', {'a': a, ...?body}));
  ShopState.I.take(r);
  return r;
}

/// the governorates (GET ?a=geo): {id, n: [ar, en], c: [cities]}
List<Json>? _geo;
Future<List<Json>> geoList() async {
  if (_geo != null) return _geo!;
  final r = await Api.I.get('shop.ashx', q: {'a': 'geo'});
  _geo = (r is List ? r : const []).whereType<Map>().map(asJson).toList();
  return _geo!;
}

String govName(List<Json> geo, int id) {
  for (final g in geo) {
    if (g.i('id') == id) return g.ss('n').firstOrNull ?? '';
  }
  return '';
}

/// a template's card data (shop/t/ID.meta.json on the main site, like catalog.js SB.meta)
final _metas = <String, Json>{};
Future<Json> tplMeta(String id) async {
  if (_metas.containsKey(id)) return _metas[id]!;
  Json m;
  try {
    var r = await Api.I.get('${Config.base}/shop/t/$id.meta.json');
    if (r is String) r = jsonDecode(r);
    m = asJson(r);
  } catch (_) {
    m = {};
  }
  if (m.isEmpty) m = {'id': id, 'n': [id, id], 'look': <String>[], 'opts': <dynamic>[]};
  return _metas[id] = m;
}

String tplImage(String id) => '${Config.base}/shop/t/$id.webp';

// ---------------------------------------------------------------- words

/// the 12 kinds of store (app.js BIZ)
const bizInfo = <String, (String, String)>{
  'clothes': ('👗', 'لبس وشنط'),
  'home': ('🍳', 'أدوات منزلية'),
  'beauty': ('🧴', 'بشرة وتجميل'),
  'spices': ('🌿', 'عطارة'),
  'electronics': ('🎧', 'إلكترونيات'),
  'toys': ('🧸', 'ألعاب أطفال'),
  'sweets': ('🍫', 'حلويات'),
  'plants': ('🪴', 'نباتات'),
  'furniture': ('🛋️', 'أثاث وديكور'),
  'jewelry': ('💍', 'ساعات ومجوهرات'),
  'grocery': ('🥬', 'بقالة وخضار'),
  'other': ('🏪', 'حاجة تانية'),
};

/// the web's plural(n, one, two, few, many): 1 → one, 2 → two, 3..10 → "n few", else "n many"
String plural(int n, String one, String two, String few, String many) =>
    n == 1 ? one : n == 2 ? two : n >= 3 && n <= 10 ? '${fmt(n)} $few' : '${fmt(n)} $many';

/// the colour the web's pills use: ok / y (warn) / bad / g (grey) / b (info)
Color toneColor(BuildContext context, String t) {
  final s = Sb.of(context);
  return switch (t) { 'ok' => s.ok, 'y' => s.warn, 'bad' => s.err, 'b' => s.info, _ => s.muted };
}

/// an Egyptian mobile (deliver.js mobile())
bool isMobile(String v) {
  final d = latinDigits(v).replaceAll(RegExp(r'\D'), '');
  return RegExp(r'^(20)?0?1[0125]\d{8}$').hasMatch(d);
}

/// typed digits (Arabic too) as English digits, for fields the server reads as text
String latinDigits(String v) => v.replaceAllMapped(RegExp('[٠-٩]'), (m) => '${'٠١٢٣٤٥٦٧٨٩'.indexOf(m[0]!)}');

/// a number for a field: "" for 0/null when [blankZero]
String numText(num? n, {bool blankZero = false}) {
  if (n == null || (blankZero && n == 0)) return '';
  return n == n.roundToDouble() ? n.round().toString() : n.toString();
}

/// "2026-11-29" for a date picker's answer
String isoDay(DateTime d) => '${d.year.toString().padLeft(4, '0')}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';

/// a day of "2026-11-29" in words (seasons.js dayN)
String dayWords(String iso) => iso.isEmpty ? '' : date('${iso}T12:00:00');

Future<String?> pickDay(BuildContext context, String current, {DateTime? first, DateTime? last}) async {
  final now = DateTime.now();
  final init = DateTime.tryParse(current) ?? now;
  final f = first ?? DateTime(now.year - 1);
  final l = last ?? DateTime(now.year + 3);
  final d = await showDatePicker(context: context, initialDate: init.isBefore(f) ? f : init.isAfter(l) ? l : init, firstDate: f, lastDate: l);
  return d == null ? null : isoDay(d);
}

// ---------------------------------------------------------------- moving between screens

/// a screen on top of everything, with no address of its own (an editor that gets its data passed in)
Future<T?> openPage<T>(BuildContext context, Widget page) =>
    Navigator.of(context, rootNavigator: true).push<T>(MaterialPageRoute<T>(builder: (_) => page));

/// asks before going back with changes that weren't saved (app.js leave(): «فيه تعديلات ماتحفظتش. تسيبها؟»)
class LeaveGuard extends StatelessWidget {
  final bool dirty;
  final Widget child;
  const LeaveGuard({super.key, required this.dirty, required this.child});
  @override
  Widget build(BuildContext context) => PopScope(
        canPop: !dirty,
        onPopInvokedWithResult: (did, _) async {
          if (did) return;
          final nav = Navigator.of(context);
          if (await confirm(context, title: 'فيه تعديلات ماتحفظتش. تسيبها؟', ok: 'سيبها', cancel: 'لأ', danger: true)) nav.pop();
        },
        child: child,
      );
}

/// «احفظ» at the bottom while something changed (the web's .sm-save bar)
class SaveFab extends StatefulWidget {
  final Future<void> Function() onSave;
  final String label;
  const SaveFab({super.key, required this.onSave, this.label = 'احفظ'});
  @override
  State<SaveFab> createState() => _SaveFabState();
}

class _SaveFabState extends State<SaveFab> {
  bool busy = false;
  @override
  Widget build(BuildContext context) => FloatingActionButton.extended(
        onPressed: busy
            ? null
            : () async {
                setState(() => busy = true);
                try {
                  await widget.onSave();
                } catch (e) {
                  if (context.mounted) toast(context, errText(e), error: true);
                } finally {
                  if (mounted) setState(() => busy = false);
                }
              },
        icon: busy ? const SizedBox(width: 18, height: 18, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : const Icon(Icons.check_rounded),
        label: Text(widget.label),
      );
}

// ---------------------------------------------------------------- the computer

/// the dashboard's address, sent to the owner's own WhatsApp (MERCHANT-CONVENTIONS «الأسهل من الكمبيوتر»)
Future<void> sendDeskLink(BuildContext context) async {
  final url = '${Config.base}/dashboard.html';
  var phone = ShopState.I.value.m('cat').s('owner');
  if (phone.isEmpty) phone = Me.I.value.s('phone');
  if (phone.isNotEmpty) {
    await openWhatsApp(context, phone, url);
  } else {
    await shareText(context, url);
  }
}

class DeskNote extends StatelessWidget {
  final String text;
  const DeskNote(this.text, {super.key});
  @override
  Widget build(BuildContext context) => Note(
        '$text\nالأسهل من الكمبيوتر: افتح «متجري» من لوحة Sellybot.',
        icon: '💻',
        color: Sb.of(context).info,
        action: TextButton(onPressed: () => sendDeskLink(context), child: const Text('ابعتلي اللينك')),
      );
}

// ---------------------------------------------------------------- form pieces

/// a group title inside a card ("صفحات السوشيال")
class SubHead extends StatelessWidget {
  final String text;
  const SubHead(this.text, {super.key});
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(top: 6, bottom: 2),
        child: Text(text, style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w700)),
      );
}

/// a grey line under a title (the web's .sub / .sm-hint)
class Hint extends StatelessWidget {
  final String text;
  final Color? color;
  const Hint(this.text, {super.key, this.color});
  @override
  Widget build(BuildContext context) => Text(text, style: TextStyle(color: color ?? Sb.of(context).muted, fontSize: 13, height: 1.55));
}

/// a card made of a title, a line under it and its fields, 12 px apart
class FormCard extends StatelessWidget {
  final String title;
  final String? sub;
  final Widget? trailing;
  final List<Widget> children;
  const FormCard({super.key, required this.title, this.sub, this.trailing, required this.children});
  @override
  Widget build(BuildContext context) => CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            Expanded(child: Text(title, style: const TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700))),
            ?trailing,
          ]),
          if (sub != null) Padding(padding: const EdgeInsets.only(top: 4), child: Hint(sub!)),
          for (final c in children) Padding(padding: const EdgeInsets.only(top: 12), child: c),
        ]),
      );
}

/// Arabic and English side by side (SB.two): the English only when the store has it; [c] is [ar, en]
class Two extends StatelessWidget {
  final List<TextEditingController> c;
  final String label;
  final String? hint, helper;
  final int? maxLength;
  final bool multiline;
  final ValueChanged<String>? onChanged;
  /// the store's languages when they changed on this screen and aren't saved yet (look.dart)
  final bool? en;
  const Two(this.c, this.label, {super.key, this.hint, this.helper, this.maxLength, this.multiline = false, this.onChanged, this.en});
  @override
  Widget build(BuildContext context) {
    final en = this.en ?? ShopState.I.en;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Field(c[0], label, hint: hint, helper: en ? null : helper, maxLength: maxLength, multiline: multiline, onChanged: onChanged),
      if (en) ...[
        const SizedBox(height: 8),
        Field(c[1], '$label (إنجليزي)', maxLength: maxLength, multiline: multiline, onChanged: onChanged, dir: TextDirection.ltr, helper: helper),
      ],
    ]);
  }
}

List<TextEditingController> twoOf(dynamic v) {
  final l = v is List ? v : const [];
  return [TextEditingController(text: l.isNotEmpty ? '${l[0] ?? ''}' : ''), TextEditingController(text: l.length > 1 ? '${l[1] ?? ''}' : '')];
}

List<String> twoText(List<TextEditingController> c) => [c[0].text.trim(), c[1].text.trim()];

/// a number field that reads Arabic digits too
class NumField extends StatelessWidget {
  final TextEditingController c;
  final String label;
  final String? suffix, helper, hint;
  final bool decimal;
  final ValueChanged<String>? onChanged;
  const NumField(this.c, this.label, {super.key, this.suffix, this.helper, this.hint, this.decimal = false, this.onChanged});
  @override
  Widget build(BuildContext context) => Field(c, label,
      suffix: suffix, helper: helper, hint: hint, onChanged: onChanged, dir: TextDirection.ltr, keyboard: TextInputType.numberWithOptions(decimal: decimal, signed: false));
}

double numOf(TextEditingController c) => readNumber(c.text) ?? 0;

/// one choice from a bottom sheet, shown like a field
class Pick<T> extends StatelessWidget {
  final String label;
  final T value;
  final List<(T, String)> items;
  final ValueChanged<T> onChanged;
  final String? helper;
  const Pick({super.key, required this.label, required this.value, required this.items, required this.onChanged, this.helper});
  @override
  Widget build(BuildContext context) {
    final cur = items.where((x) => x.$1 == value).firstOrNull ?? items.firstOrNull;
    return InkWell(
      borderRadius: BorderRadius.circular(12),
      onTap: () async {
        final r = await pickFrom<(T, String)>(context, title: label, items: items, label: (x) => x.$2, selected: cur);
        if (r != null) onChanged(r.$1);
      },
      child: InputDecorator(
        decoration: InputDecoration(labelText: label, helperText: helper, helperMaxLines: 3, suffixIcon: const Icon(Icons.expand_more_rounded)),
        child: Text(cur?.$2 ?? '', overflow: TextOverflow.ellipsis),
      ),
    );
  }
}

/// a few choices as chips in rows (SB.seg)
class Seg<T> extends StatelessWidget {
  final List<(T, String)> items;
  final T value;
  final ValueChanged<T> onChanged;
  const Seg({super.key, required this.items, required this.value, required this.onChanged});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Wrap(spacing: 8, runSpacing: 8, children: [
      for (final x in items)
        ChoiceChip(
          selected: x.$1 == value,
          showCheckmark: false,
          onSelected: (_) => onChanged(x.$1),
          label: Text(x.$2, style: TextStyle(fontWeight: x.$1 == value ? FontWeight.w700 : FontWeight.w500, color: x.$1 == value ? s.brand : s.ink)),
        ),
    ]);
  }
}

/// a row of small buttons that wraps on a narrow phone
class Btns extends StatelessWidget {
  final List<Widget> children;
  const Btns(this.children, {super.key});
  @override
  Widget build(BuildContext context) => Wrap(spacing: 8, runSpacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: children);
}

/// a value with «انسخ» (the domain's records, the J&T address, the staff link)
class CopyLine extends StatelessWidget {
  final String text;
  final String? label;
  const CopyLine(this.text, {super.key, this.label});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsetsDirectional.fromSTEB(12, 6, 4, 6),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(10)),
      child: Row(children: [
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            if (label != null) Text(label!, style: TextStyle(color: s.muted, fontSize: 12)),
            SelectableText(text, textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 13.5, fontFamily: 'monospace')),
          ]),
        ),
        TextButton.icon(onPressed: () => copyText(context, text), icon: const Icon(Icons.copy_rounded, size: 17), label: const Text('انسخ')),
      ]),
    );
  }
}

// ---------------------------------------------------------------- pictures

/// the web's SB.upload: the picture made smaller here, then POST {a:"image", id:0, data, small, w, h, alt} → {path, ...}.
/// The big copy and the small one must be the same kind (ShopImages.Save), so a PNG gets a PNG small copy.
Future<Json> uploadPicture(PickedImage p, {String alt = ''}) async {
  var big = p;
  // the web shrinks again when the picture is still heavy (app.js SB.shrink: 1300 → 1100 → 900)
  var side = big.width > big.height ? big.width : big.height;
  while (big.dataUrl.length > 1700000 && side > 320) {
    side = (side * .8).round();
    big = await resizeImage(big.bytes, maxSide: side, png: big.mime == 'image/png', quality: 74);
  }
  final small = await resizeImage(big.bytes, maxSide: 480, png: big.mime == 'image/png', quality: 80);
  final r = await shopPost('image', {'id': 0, 'data': big.dataUrl, 'small': small.dataUrl, 'w': big.width, 'h': big.height, 'alt': alt});
  return r.m('image');
}

/// the strongest colour of a logo, not its white, black or grey (look.js logoColor); "" when it has none
Future<String> logoColorOf(Uint8List bytes) => compute(_logoColor, bytes);

String _logoColor(Uint8List data) {
  var p = im.decodeImage(data);
  if (p == null) return '';
  final k = 72 / (p.width > p.height ? p.width : p.height);
  if (k < 1) p = im.copyResize(p, width: (p.width * k).round().clamp(1, 72), height: (p.height * k).round().clamp(1, 72));
  final m = <int, List<double>>{};
  for (final px in p) {
    final a = p.hasAlpha ? px.a.toInt() : 255;
    if (a < 140) continue;
    final r = px.r.toInt(), g = px.g.toInt(), b = px.b.toInt();
    final mx = [r, g, b].reduce((x, y) => x > y ? x : y), mn = [r, g, b].reduce((x, y) => x < y ? x : y);
    final s = mx > 0 ? (mx - mn) / mx : 0.0;
    if (s < .25 || mx < 45 || mn > 225) continue;
    final key = ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4);
    final e = m.putIfAbsent(key, () => [0, 0, 0, 0, 0]);
    e[0] += s;
    e[1] += r;
    e[2] += g;
    e[3] += b;
    e[4]++;
  }
  if (m.isEmpty) return '';
  final best = m.values.reduce((x, y) => y[0] > x[0] ? y : x);
  String h(double v) => (v / best[4]).round().clamp(0, 255).toRadixString(16).padLeft(2, '0');
  return '#${h(best[1])}${h(best[2])}${h(best[3])}';
}

/// "#e8774a" → a Color (null when it isn't one)
Color? hexColor(String v) {
  final m = RegExp(r'^#?([0-9a-fA-F]{6})$').firstMatch(v.trim());
  return m == null ? null : Color(int.parse('ff${m[1]}', radix: 16));
}

/// a store picture in a form (SB.imgBox): the picture or an icon, «ارفع صورة» / «غيّرها» / «شيلها»
class ImageBox extends StatelessWidget {
  final String path, title;
  final String? hint;
  final bool wide, dark;
  final VoidCallback onUpload;
  final VoidCallback onRemove;
  final bool busy;
  const ImageBox({super.key, required this.path, required this.title, this.hint, this.wide = false, this.dark = false, required this.onUpload, required this.onRemove, this.busy = false});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final w = wide ? 120.0 : 72.0;
    return Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Container(
        width: w,
        height: 72,
        clipBehavior: Clip.antiAlias,
        decoration: BoxDecoration(color: dark ? const Color(0xff1f1f1f) : s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
        child: path.isEmpty
            ? Icon(Icons.image_outlined, color: s.muted)
            : Image.network(ShopState.I.img(path), fit: BoxFit.contain, errorBuilder: (_, _, _) => Icon(Icons.broken_image_outlined, color: s.muted)),
      ),
      const SizedBox(width: 12),
      Expanded(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(title, style: const TextStyle(fontWeight: FontWeight.w600)),
          if (hint != null) Hint(hint!),
          const SizedBox(height: 6),
          busy
              ? const SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.4))
              : Btns([
                  OutlinedButton(onPressed: onUpload, child: Text(path.isEmpty ? 'ارفع صورة' : 'غيّرها')),
                  if (path.isNotEmpty) TextButton(onPressed: onRemove, child: const Text('شيلها')),
                ]),
        ]),
      ),
    ]);
  }
}

/// a coloured line with an emoji and a title (the web's .sm-rc cards: notes from the admin, the rent, what waits)
class RcCard extends StatelessWidget {
  final String emoji, title;
  final String? sub;
  final String tone;
  final Widget? action;
  final VoidCallback? onTap;
  const RcCard({super.key, required this.emoji, required this.title, this.sub, this.tone = 'g', this.action, this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final c = toneColor(context, tone);
    return CardBox(
      onTap: onTap,
      color: Color.alphaBlend(c.withValues(alpha: .09), s.card),
      border: c.withValues(alpha: .35),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(emoji, style: const TextStyle(fontSize: 20)),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5, height: 1.45)),
            if (sub != null && sub!.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 3), child: Text(sub!, style: TextStyle(color: s.muted, fontSize: 13, height: 1.55))),
            if (action != null) Padding(padding: const EdgeInsets.only(top: 8), child: action!),
          ]),
        ),
        if (onTap != null) Icon(Icons.chevron_left_rounded, color: s.muted),
      ]),
    );
  }
}

/// the body of a screen that needs the state: a spinner, the error with «جرّب تاني», then [builder] (kept fresh when the state changes)
class StateView extends StatefulWidget {
  final Widget Function(BuildContext context, Json st) builder;
  final bool fresh;
  /// a whole screen: while it loads it is a page with this title (the builder then gives its own SbPage)
  final String? title;
  const StateView({super.key, required this.builder, this.fresh = false, this.title});
  @override
  State<StateView> createState() => _StateViewState();
}

class _StateViewState extends State<StateView> {
  Object? error;
  bool loading = false;

  @override
  void initState() {
    super.initState();
    if (widget.fresh || !ShopState.I.loaded) _load();
  }

  Future<void> _load() async {
    setState(() => loading = true);
    try {
      await ShopState.I.load();
      error = null;
    } catch (e) {
      error = e;
    }
    if (mounted) setState(() => loading = false);
  }

  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json>(
        valueListenable: ShopState.I,
        builder: (context, st, _) {
          Widget wrap(Widget w) => widget.title == null ? w : SbPage(title: widget.title!, body: w);
          if ((st.isEmpty || (widget.fresh && widget.title != null && loading && error == null)) && (loading || error == null)) return wrap(const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator())));
          if (st.isEmpty) return wrap(ErrorState(message: errText(error ?? ''), onRetry: _load));
          return widget.builder(context, st);
        },
      );
}

/// a plain bar in the brand's colour (a funnel, a list of words); UsageBar turns red near the top, which reads as a warning here
class Bar extends StatelessWidget {
  final double pct;
  final double height;
  const Bar(this.pct, {super.key, this.height = 8});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return ClipRRect(
      borderRadius: BorderRadius.circular(99),
      child: LinearProgressIndicator(value: (pct.clamp(0, 100) / 100).toDouble(), minHeight: height, color: s.brand, backgroundColor: s.line),
    );
  }
}
