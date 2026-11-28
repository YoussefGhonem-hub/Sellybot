// «منتج رقمي» in the product editor, the web's SB.digiUI / SB.digiSave (shop-admin/card.js, server ShopDigital.cs):
//   - GET digi&id= (a saved product) or GET card (a new one: is «المنتجات الرقمية» on in «الدفع والفروع»?)
//   - the kind: «منتج بيتشحن» (""), «ملف», «لينك», «أكواد»; «الزبون ياخد أكتر من واحد في الطلب»
//   - a file up to 50 MB in parts of `chunk` bytes: digi-up {id, up, i, n, size, name, data (base64)}, with a progress bar.
//     A file picked before the product has an id waits, and goes up right after «احفظ المنتج» (the web does the same)
//   - after prod-save: digi-save {id, kind, link, multi, codes}; «امسح الأكواد اللي لسه ماتباعتش»: digi-codes-del {id}
import 'dart:convert';
import 'dart:math';
import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';

class DigiCtl {
  int pid;
  final VoidCallback redraw;
  DigiCtl(this.pid, this.redraw);

  bool? on; // null until the server answered
  String kind = '', was = '', link = '', codes = '';
  bool multi = false;
  bool? pay;
  Json? file; // {name, size, type}
  ({Uint8List bytes, String name})? pend;
  int free = 0, used = 0, days = 7, max = 5, chunk = 1500000, maxFile = 52428800, pct = -1, gen = 0;

  bool get shown => on == true || kind.isNotEmpty;

  Future<void> load() async {
    try {
      if (pid > 0) {
        final d = asJson(await shopGet('digi', {'id': '$pid'}));
        on = d.b('on');
        kind = d.s('kind');
        was = kind;
        link = d.s('link');
        multi = d.b('multi');
        file = d.mOrNull('file');
        free = d.i('free');
        used = d.i('used');
        days = d.i('days', 7);
        max = d.i('max', 5);
        pay = d.b('pay');
        chunk = d.i('chunk', 1500000);
        maxFile = d.i('maxFile', 52428800);
      } else {
        final d = asJson(await shopGet('card'));
        final g = d.m('digi');
        on = g.b('on');
        days = g.i('days', 7);
        max = g.i('max', 5);
        pay = (d.b('on') && d.b('linked')) || d.i('transfer') > 0;
      }
    } catch (_) {}
    redraw();
  }

  /// the file in parts; the last answer is the product's digital info with its file
  Future<void> upload(BuildContext context, int id) async {
    final f = pend;
    if (f == null) return;
    final size = f.bytes.length, n = (size / chunk).ceil().clamp(1, 1000);
    final r = Random.secure();
    const abc = 'abcdefghijklmnopqrstuvwxyz0123456789';
    final up = String.fromCharCodes(List.generate(24, (_) => abc.codeUnitAt(r.nextInt(abc.length))));
    Json? d;
    try {
      for (var i = 0; i < n; i++) {
        pct = (i / n * 100).round();
        redraw();
        final part = Uint8List.sublistView(f.bytes, i * chunk, min(size, (i + 1) * chunk));
        d = await shopPost('digi-up', {'id': id, 'up': up, 'i': i, 'n': n, 'size': size, 'name': f.name, 'data': base64Encode(part)});
      }
    } finally {
      pct = -1;
      redraw();
    }
    if (d != null && d['file'] is Map) {
      file = d.m('file');
      pend = null;
      kind = 'file';
      free = d.i('free');
      used = d.i('used');
    }
    redraw();
    if (context.mounted) toast(context, 'الملف اترفع ✅');
  }

  /// after «احفظ المنتج»
  Future<void> save(BuildContext context, int id) async {
    if (on == null && kind.isEmpty) return;
    if (kind.isEmpty && was.isEmpty) return;
    pid = id;
    was = kind;
    final d = await shopPost('digi-save', {'id': id, 'kind': kind, 'link': link.trim(), 'multi': multi, 'codes': kind == 'codes' ? codes : ''});
    free = d.i('free');
    used = d.i('used');
    codes = '';
    gen++;
    if (kind == 'file' && pend != null && context.mounted) await upload(context, id);
  }
}

String fileSize(num b) => b >= 1048576 ? '${fmt((b / 104857.6).round() / 10, 1)} ميجا' : '${fmt(max(1, (b / 1024).round()))} كيلو';

class DigiPart extends StatelessWidget {
  final DigiCtl g;
  final VoidCallback mark;
  const DigiPart(this.g, this.mark, {super.key});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    void set(VoidCallback f) {
      f();
      mark();
      g.redraw();
    }

    return Gap([
      Text('مفيش شحن: الزبون بيدفع الأول وبيوصله لينك خاص على الواتساب وفي صفحة الطلب، شغال ${fmt(g.days)} يوم ولحد ${fmt(g.max)} مرات.', style: TextStyle(color: s.muted, height: 1.6)),
      if (g.on != true) Note('«المنتجات الرقمية» مقفولة من «الدفع والفروع»، فالمنتج ده مش بيتباع دلوقتي.', color: s.err),
      if (g.pay == false) Note('فعّل الدفع بالكارت أو تحويل من «الدفع والفروع»، المنتجات الرقمية مابتتباعش كاش.', color: s.err),
      SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: SegmentedButton<String>(
          showSelectedIcon: false,
          segments: const [ButtonSegment(value: '', label: Text('منتج بيتشحن')), ButtonSegment(value: 'file', label: Text('ملف')), ButtonSegment(value: 'link', label: Text('لينك')), ButtonSegment(value: 'codes', label: Text('أكواد'))],
          selected: {g.kind},
          onSelectionChanged: (v) => set(() => g.kind = v.first),
        ),
      ),
      if (g.kind == 'file')
        CardBox(
          color: s.soft,
          child: Gap([
            if (g.file != null)
              Text.rich(TextSpan(children: [TextSpan(text: g.file!.s('name'), style: const TextStyle(fontWeight: FontWeight.w700)), TextSpan(text: '  ${fileSize(g.file!.n('size'))}', style: TextStyle(color: s.muted, fontSize: 13))]))
            else if (g.pend != null)
              Text.rich(TextSpan(children: [
                TextSpan(text: g.pend!.name, style: const TextStyle(fontWeight: FontWeight.w700)),
                TextSpan(text: '  ${fileSize(g.pend!.bytes.length)}${g.pid > 0 ? '' : ' · بيترفع بعد ما تحفظ المنتج'}', style: TextStyle(color: s.muted, fontSize: 13)),
              ]))
            else
              const Hint('لسه مفيش ملف. المنتج مش بيتباع من غيره.'),
            if (g.pct >= 0) ClipRRect(borderRadius: BorderRadius.circular(99), child: LinearProgressIndicator(value: g.pct / 100, minHeight: 8)),
            if (g.pct >= 0) Text('بيترفع… ${pct(g.pct)}', style: TextStyle(color: s.muted, fontSize: 13)),
            Wrap(spacing: 10, crossAxisAlignment: WrapCrossAlignment.center, children: [
              SmallBtn(g.file != null || g.pend != null ? 'غيّر الملف' : 'اختار ملف', g.pct >= 0 ? null : () => _pick(context)),
              Text('PDF و ZIP و EPUB و MP3 و MP4 وصور، لحد 50 ميجا', style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ], gap: 8),
        ),
      if (g.kind == 'link')
        Fld('dgLink#${g.gen}', 'اللينك اللي الزبون هيوصله', g.link, (x) {
          g.link = x.trim();
          mark();
        }, ltr: true, max: 600, hint: 'https://', helper: 'بيظهر للزبون بس بعد الدفع، من لينك خاص بيتعدّ'),
      if (g.kind == 'codes')
        CardBox(
          color: s.soft,
          child: Gap([
            Text('${fmt(g.free)} كود فاضل · ${fmt(g.used)} اتباع'),
            Fld('dgCodes#${g.gen}', 'ضيف أكواد (كود في كل سطر)', g.codes, (x) {
              g.codes = x;
              mark();
            }, lines: 4, ltr: true, max: 400000),
            const Hint('كل قطعة بتتباع بكود واحد، ولما الأكواد تخلص المنتج بيخلص. المنتج ده مايبقاش ليه مقاسات أو ألوان.'),
            if (g.free > 0)
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: BusyButton('امسح الأكواد اللي لسه ماتباعتش', ghost: true, danger: true, onPressed: () async {
                  if (!await confirm(context, title: 'تمسح الأكواد اللي لسه ماتباعتش؟', ok: 'امسحها', danger: true)) return;
                  final d = await shopPost('digi-codes-del', {'id': g.pid});
                  g.free = d.i('free');
                  g.used = d.i('used');
                  g.redraw();
                }),
              ),
          ], gap: 8),
        ),
      if (g.kind.isNotEmpty) SwitchRow(title: 'الزبون ياخد أكتر من واحد في الطلب', sub: 'من غيرها: واحد بس في كل طلب', value: g.multi, onChanged: (v) => set(() => g.multi = v)),
    ]);
  }

  Future<void> _pick(BuildContext context) async {
    final f = await pickFile(context, exts: const ['pdf', 'zip', 'epub', 'mp3', 'mp4', 'jpg', 'jpeg', 'png', 'webp', 'gif'], maxMB: 50);
    if (f == null) return;
    if (f.bytes.length > g.maxFile) {
      if (context.mounted) toast(context, 'الملف لازم يكون لحد 50 ميجا.', error: true);
      return;
    }
    g.pend = f;
    g.file = null;
    mark();
    g.redraw();
    if (g.pid > 0 && context.mounted) {
      try {
        await g.upload(context, g.pid);
      } catch (e) {
        if (context.mounted) toast(context, errText(e), error: true);
      }
    }
  }
}
