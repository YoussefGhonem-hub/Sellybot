// Phase 7: the products in Excel and moving them from an old store (the web's excel() in catalog.js and A.catMove in cat.js):
//   ExcelScreen  «نزّل الملف الجاهز / ملف مثال / منتجاتي» (GET export&what=template|example|products → the share sheet),
//                «ارفع الملف»: an xlsx or csv from the phone's files (multipart `file`, up to 5 MB, ShopExcel.Import) → {added, updated, cats, errors}
//   MoveScreen   «نقل منتجات من متجر قديم»: Shopify / WooCommerce CSV (multipart `file` + kind=move) or EasyOrders (cat-imp-eo {key?}),
//                then the preview (what will come), cat-imp-go {id, dup, cats}, and the progress: GET cat-imp&id= every 1.5 s while it runs;
//                «وقّف النقل»: cat-imp-stop {id}. The last import is read first (cat-imp&id=0) so a running one shows again.
import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';

class ExcelScreen extends StatefulWidget {
  const ExcelScreen({super.key});
  @override
  State<ExcelScreen> createState() => _ExcelScreenState();
}

class _ExcelScreenState extends State<ExcelScreen> {
  Json? res;
  // a big sheet running in the background (ShopXls.cs): GET cat-xls&id= every 1.5 s, like the web's excel()
  Json? job;
  Timer? t;
  bool get going => job != null && const ['queued', 'run'].contains(job!.s('state'));

  @override
  void initState() {
    super.initState();
    () async {
      try {
        final r = await shopGet('cat-xls', {'id': '0'});
        final j = r is Map ? asJson(r) : null;
        if (j != null && const ['queued', 'run'].contains(j.s('state')) && mounted) setState(() => job = j);
      } catch (_) {}
      tick();
    }();
  }

  @override
  void dispose() {
    t?.cancel();
    super.dispose();
  }

  void tick() {
    t?.cancel();
    if (!going) return;
    t = Timer(const Duration(milliseconds: 1500), () async {
      try {
        final r = await shopGet('cat-xls', {'id': '${job!.i('id')}'});
        if (r is Map) job = asJson(r);
      } catch (_) {}
      if (!mounted) return;
      if (!going) {
        final j = job!;
        job = null;
        if (j.s('state') == 'failed') {
          res = null;
          toast(context, '⚠️ ${j.s('error').isEmpty ? 'الرفع وقف' : j.s('error')}. ارفعه تاني، والمنتجات اللي اترفعت مش هتتكرر.', error: true);
        } else {
          res = j;
        }
        try {
          await ShopSt.load();
        } catch (_) {}
      }
      if (mounted) setState(() {});
      tick();
    });
  }

  Future<void> down(String what) => shareDownload(context, Api.I.bytes('shop.ashx', q: {'a': 'export', 'what': what}));

  Future<void> up() async {
    final f = await pickFile(context, exts: const ['xlsx', 'csv'], maxMB: 5);
    if (f == null) return;
    final r = asJson(await Api.I.multipart('shop.ashx', files: {'file': (bytes: f.bytes, name: f.name, mime: f.name.toLowerCase().endsWith('.csv') ? 'text/csv' : 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet')}));
    try {
      await ShopSt.load();
    } catch (_) {}
    if (!mounted) return;
    if (r.has('job')) {
      setState(() {
        job = r.m('job');
        res = null;
      });
      tick();
      return;
    }
    setState(() => res = r);
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), r = res;
    return SbPage(
      title: 'المنتجات في Excel',
      body: ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 40), children: [
        if (going) ...[
          CardBox(
            child: Gap([
              Text('⏳ بنرفع «${job!.s('file')}»: ${fmt(job!.i('done'))} من ${fmt(job!.i('total'))} سطر', style: const TextStyle(fontWeight: FontWeight.w600)),
              LinearProgressIndicator(value: job!.i('total') > 0 ? (job!.i('done') / job!.i('total')).clamp(0.03, 1.0) : null),
              const Hint('الملف كبير فبيترفع في الخلفية. تقدر تقفل الصفحة وترجعلها، الرفع بيكمّل لوحده.'),
            ], gap: 8),
          ),
          const SizedBox(height: 16),
        ],
        if (r != null && !going) ...[
          CardBox(
            child: Gap([
              Text.rich(TextSpan(children: [
                TextSpan(text: fmt(r.i('added')), style: const TextStyle(fontWeight: FontWeight.w700)),
                const TextSpan(text: ' منتج اتضاف، '),
                TextSpan(text: fmt(r.i('updated')), style: const TextStyle(fontWeight: FontWeight.w700)),
                const TextSpan(text: ' اتعدّل'),
                if (r.i('cats') > 0) ...[const TextSpan(text: '، '), TextSpan(text: fmt(r.i('cats')), style: const TextStyle(fontWeight: FontWeight.w700)), const TextSpan(text: ' قسم اتعمل')],
                const TextSpan(text: '.'),
              ])),
              // what a limit left out (products past Shops.MaxProducts, lines past ShopExcel.MaxRows): ShopExcel.Imported.Note
              if (r.s('note').isNotEmpty) Text(r.s('note'), style: TextStyle(color: s.err, fontWeight: FontWeight.w600)),
              if (r.i('errorCount') > 0) ...[
                Text('${plural(r.i('errorCount'), 'سطر واحد فيه مشكلة', 'سطرين فيهم مشكلة', 'سطور فيها مشكلة', 'سطر فيه مشكلة')}، واتسابوا:', style: TextStyle(color: s.err, fontWeight: FontWeight.w600)),
                for (final e in r.l('errors')) Text('• ${e is Map ? (e['message'] ?? e).toString() : e}', style: const TextStyle(fontSize: 13.5)),
              ],
              const Hint('الصور بتتضاف من صفحة كل منتج.'),
              FilledButton(onPressed: () => Navigator.of(context).pop(true), child: const Text('تمام')),
            ], gap: 8),
          ),
          const SizedBox(height: 16),
        ],
        CardBox(
          child: Gap([
            const Text('١. نزّل الملف الجاهز وافتحه بـ Excel أو Google Sheets. مش عارف تملاه إزاي؟ شوف ملف المثال.'),
            Wrap(spacing: 8, runSpacing: 8, children: [
              SmallBtn('نزّل الملف الجاهز', () => down('template'), icon: Icons.download_rounded),
              SmallBtn('نزّل ملف مثال', () => down('example'), icon: Icons.download_rounded),
            ]),
            const _Sample(),
            const Hint('نفس الاسم في أكتر من سطر = منتج واحد بكذا لون أو مقاس، وكل سطر بسعره وكميته. فيه أعمدة تانية اختيارية: السعر قبل الخصم، الكود، الوصف، الوحدة، ظاهر... وشرحها في ملف المثال.'),
            const Text('٢. سطر لكل منتج. لو ليه مقاسات أو ألوان: سطر لكل مقاس بنفس الاسم.'),
            const Text('٣. احفظه وارفعه هنا. لو المنتج موجود بنفس الاسم أو الكود بيتعدّل، ومش بيتكرر.'),
            BusyButton('ارفع الملف', icon: Icons.upload_file_rounded, expand: true, onPressed: up),
          ], gap: 10),
        ),
        const SizedBox(height: 16),
        CardBox(
          child: Gap([
            const Text('عندك منتجات هنا وعايز تعدّل أسعارها أو كمياتها مرة واحدة؟ نزّلها، عدّل، وارفعها تاني.'),
            Align(alignment: AlignmentDirectional.centerStart, child: SmallBtn('نزّل منتجاتي', () => down('products'), icon: Icons.download_rounded)),
          ], gap: 10),
        ),
        const SizedBox(height: 16),
        const DesktopNote('تعديل ملف Excel كبير الأسهل من الكمبيوتر، والرفع ينفع من هنا أو من هناك.'),
      ]),
    );
  }
}

/// «شكل الملف»: the web's small table of what a filled file looks like
class _Sample extends StatelessWidget {
  const _Sample();
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    const head = ['الاسم', 'القسم', 'السعر', 'الكمية', 'اللون', 'المقاس'];
    const rows = [
      ['تيشيرت قطن بيزك', 'أزياء > تيشيرتات', '350', '6', 'أبيض', 'M'],
      ['تيشيرت قطن بيزك', '-', '350', '4', 'أبيض', 'L'],
      ['سماعة بلوتوث لاسلكي', 'إلكترونيات > سماعات', '1290', '12', '-', '-'],
      ['عسل نحل جبلي', 'بقالة > عسل', '150', '20', '-', 'نص كيلو'],
      ['عسل نحل جبلي', '-', '280', '15', '-', 'كيلو'],
    ];
    Widget cell(String t, {bool h = false}) => Padding(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 6),
        child: Text(t, style: TextStyle(fontSize: 12.5, fontWeight: h ? FontWeight.w700 : FontWeight.w400, color: t == '-' ? s.muted : s.ink)));
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      const Text('شكل الملف', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
      const SizedBox(height: 6),
      SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        child: Table(
          defaultColumnWidth: const IntrinsicColumnWidth(),
          border: TableBorder.all(color: s.line),
          children: [
            TableRow(decoration: BoxDecoration(color: s.soft), children: [for (final h in head) cell(h, h: true)]),
            for (final r in rows) TableRow(children: [for (final c in r) cell(c)]),
          ],
        ),
      ),
    ]);
  }
}

// ================= «نقل منتجات من متجر قديم» =================
const _src = {
  'shopify': ('Shopify', 'من Shopify: Products ← Export ← All products ← «CSV for Excel» أو «Plain CSV». هيوصلك على الإيميل، ارفعه هنا زي ما هو.'),
  'woo': ('WooCommerce', 'من WooCommerce: Products ← Export ← Export. ارفع الملف زي ما هو.'),
  'eo': ('EasyOrders', ''),
};

class MoveScreen extends StatefulWidget {
  const MoveScreen({super.key});
  @override
  State<MoveScreen> createState() => _MoveScreenState();
}

class _MoveScreenState extends State<MoveScreen> with WidgetsBindingObserver {
  Json? imp;
  String src = '', dup = 'update', cats = 'type';
  bool loading = true;
  Timer? t;
  final key = TextEditingController();

  bool get running => imp != null && const ['fetch', 'queued', 'run'].contains(imp!.s('state'));

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    () async {
      try {
        if (ShopSt.st.isEmpty) await ShopSt.load();
        final r = await shopGet('cat-imp', {'id': '0'});
        final j = r is Map ? asJson(r) : null;
        imp = j == null || j.isEmpty || const ['done', 'failed', 'stopped'].contains(j.s('state')) ? null : j;
      } catch (_) {}
      if (!mounted) return;
      setState(() => loading = false);
      tick();
    }();
  }

  @override
  void dispose() {
    t?.cancel();
    WidgetsBinding.instance.removeObserver(this);
    key.dispose();
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState s) {
    if (s == AppLifecycleState.resumed) {
      tick();
    } else {
      t?.cancel();
    }
  }

  /// the web's tick(): every 1.5 s while it reads or moves
  void tick() {
    t?.cancel();
    if (!running) return;
    t = Timer(const Duration(milliseconds: 1500), () async {
      try {
        final r = await shopGet('cat-imp', {'id': '${imp!.i('id')}'});
        if (r is Map && mounted) imp = asJson(r);
      } catch (_) {}
      if (!mounted) return;
      setState(() {});
      if (imp != null && const ['done', 'stopped'].contains(imp!.s('state'))) {
        try {
          await ShopSt.load();
        } catch (_) {}
      }
      tick();
    });
  }

  Future<void> file() async {
    final f = await pickFile(context, exts: const ['csv'], maxMB: 8);
    if (f == null || !mounted) return;
    toast(context, 'بنقرا الملف...');
    final r = asJson(await Api.I.multipart('shop.ashx', fields: {'kind': 'move'}, files: {'file': (bytes: f.bytes, name: f.name, mime: 'text/csv')}));
    if (mounted) setState(() => imp = r.mOrNull('imp'));
  }

  Future<void> eo() async {
    final k = key.text.trim();
    final r = await shopPost('cat-imp-eo', k.isEmpty ? {} : {'key': k});
    if (!mounted) return;
    setState(() => imp = {'id': r.i('id'), 'state': 'fetch', 'total': 0});
    tick();
  }

  Future<void> go() async {
    final r = await shopPost('cat-imp-go', {'id': imp!.i('id'), 'dup': dup, 'cats': cats});
    if (!mounted) return;
    setState(() => imp = r.mOrNull('imp') ?? imp);
    tick();
  }

  Future<void> stop() async {
    if (!await confirm(context, title: 'توقّف النقل؟', body: 'اللي اتنقل بيفضل.', ok: 'وقّف', danger: true)) return;
    try {
      final r = await shopPost('cat-imp-stop', {'id': imp!.i('id')});
      if (mounted) setState(() => imp = r.mOrNull('imp') ?? imp);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  void again() => setState(() {
        imp = null;
        src = '';
        t?.cancel();
      });

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'نقل منتجات من متجر قديم',
      body: loading
          ? const Center(child: CircularProgressIndicator())
          : Column(children: [
              Expanded(child: ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 24), children: _body())),
              if (_foot() != null)
                Material(
                  color: Sb.of(context).card,
                  elevation: 8,
                  child: SafeArea(top: false, child: Padding(padding: const EdgeInsets.fromLTRB(16, 10, 16, 10), child: _foot())),
                ),
            ]),
    );
  }

  Widget? _foot() {
    final i = imp;
    if (i != null && i.s('state') == 'preview') {
      final v = i.m('preview');
      return Row(children: [
        Expanded(child: BusyButton('انقل ${prods(v.i('ok') - v.i('over'))}', expand: true, onPressed: go)),
        const SizedBox(width: 10),
        OutlinedButton(onPressed: again, child: const Text('ملف تاني')),
      ]);
    }
    if (running) return BusyButton('وقّف النقل', danger: true, ghost: true, expand: true, onPressed: stop);
    if (i != null) return OutlinedButton(onPressed: again, child: const Text('نقل تاني'));
    if (src.isNotEmpty) return OutlinedButton(onPressed: () => setState(() => src = ''), child: const Text('رجوع'));
    return null;
  }

  Widget _n(num v, String t) => Kpi(label: t, value: fmt(v));

  List<Widget> _body() {
    final s = Sb.of(context), i = imp;
    final cat = ShopSt.st.m('cat');
    if (i == null) {
      if (src == 'eo') {
        return [
          Text('بنقرا منتجاتك من EasyOrders نفسها${cat.b('eo') ? '، بالمفتاح اللي ربطته قبل كده' : ''}.', style: TextStyle(color: s.muted)),
          const SizedBox(height: 12),
          Fld('key', cat.b('eo') ? 'مفتاح تاني (اختياري)' : 'الـ API Key', '', (_) {}, controller: key, ltr: true, max: 200, hint: 'من EasyOrders: Settings ← Public API', helper: 'بيتستخدم للقراية دي بس، ومش بيتحفظ'),
          const SizedBox(height: 12),
          BusyButton('اقرا المنتجات', expand: true, onPressed: eo),
        ];
      }
      if (src.isNotEmpty) {
        return [
          Text('١. ${_src[src]!.$2}'),
          const SizedBox(height: 6),
          const Text('٢. ارفع الملف، وهتشوف قبل أي حاجة إيه اللي هييجي.'),
          const SizedBox(height: 14),
          BusyButton('ارفع الملف', icon: Icons.upload_file_rounded, expand: true, onPressed: file),
        ];
      }
      return [
        Text('عندك متجر على Shopify أو WooCommerce أو EasyOrders؟ منتجاتك بأسعارها ومقاساتها وصورها تيجي هنا مرة واحدة، وتشوف قبلها إيه اللي هييجي وإيه لأ.', style: TextStyle(color: s.muted, height: 1.6)),
        const SizedBox(height: 12),
        const Text('منين؟', style: TextStyle(fontWeight: FontWeight.w700)),
        for (final e in _src.entries)
          Padding(
            padding: const EdgeInsets.only(top: 10),
            child: CardBox(
              onTap: () => setState(() => src = e.key),
              child: Row(children: [
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(e.value.$1, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                    Text(e.key == 'eo' ? 'من حسابك عليها مباشرة' : 'ملف المنتجات (CSV)', style: TextStyle(color: s.muted, fontSize: 13)),
                  ]),
                ),
                Icon(Icons.chevron_left_rounded, color: s.muted),
              ]),
            ),
          ),
      ];
    }
    final st = i.s('state');
    if (st == 'preview') return _preview(i);
    if (running) return _progress(i);
    return _report(i);
  }

  List<Widget> _preview(Json i) {
    final s = Sb.of(context), v = i.m('preview');
    List<Widget> pairs(String k) => [for (final x in v.l(k)) if (x is List && x.isNotEmpty) Text('• ${x[0]}${x.length > 1 ? ' (${x[1]})' : ''}', style: const TextStyle(fontSize: 13.5))];
    return [
      Text('${i.s('file')}: ده اللي هيحصل لما تدوس «انقل». لسه مفيش حاجة اتغيّرت في متجرك.', style: TextStyle(color: s.muted)),
      const SizedBox(height: 10),
      KpiGrid([_n(v.i('ok'), 'منتج هييجي'), _n(v.i('vars'), 'مقاس ولون'), _n(v.i('pics'), 'صورة'), _n(v.i('newCats'), 'قسم جديد'), _n(v.i('hidden'), 'مخفي زي ما كان'), _n(v.i('dup'), 'موجود عندك قبل كده')]),
      if (v.i('over') > 0) Padding(padding: const EdgeInsets.only(top: 10), child: Note('متجرك ياخد ${fmt(v.i('room'))} منتج كمان بس (الحد ${fmt(ShopSt.limit('products', 1000))}). اللي بعدهم مش هييجي.', color: s.warn)),
      if (v.i('skipN') > 0) Padding(padding: const EdgeInsets.only(top: 10), child: Expand(title: plural(v.i('skipN'), 'منتج مش هييجي', 'منتجين مش هييجوا', 'منتجات مش هتيجي', 'منتج مش هييجي'), child: Gap(pairs('skip'), gap: 4))),
      if (v.l('notes').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 10), child: Expand(title: 'ملاحظات على ${plural(v.l('notes').length, 'منتج', 'منتجين', 'منتجات', 'منتج')}', child: Gap(pairs('notes'), gap: 4))),
      const SizedBox(height: 14),
      const Text('أول منتجات في الملف', style: TextStyle(fontWeight: FontWeight.w700)),
      for (final x in v.ls('sample'))
        Padding(
          padding: const EdgeInsets.only(top: 8),
          child: CardBox(
            padding: const EdgeInsets.all(10),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(x.s('n'), style: const TextStyle(fontWeight: FontWeight.w600)),
              Text(
                  [
                    mny(x.n('pr')),
                    if (x.i('v') > 0) plural(x.i('v'), 'اختيار', 'اختيارين', 'اختيارات', 'اختيار'),
                    if (x.s('k').isNotEmpty) x.s('k'),
                    if (x.b('h')) 'مخفي',
                    if (x.b('d')) 'موجود عندك',
                  ].join(' · '),
                  style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ),
        ),
      const SizedBox(height: 14),
      Sel<String>('المنتج الموجود عندك قبل كده', dup, const [('update', 'حدّثه من الملف'), ('skip', 'سيبه زي ما هو')], (x) => setState(() => dup = x)),
      const SizedBox(height: 10),
      Sel<String>('الأقسام من', cats, [('type', 'النوع أو التصنيف'), if (v.b('tags')) ('tags', 'الكلمات (Tags)'), ('none', 'من غير أقسام')], (x) => setState(() => cats = x)),
      const Hint('الصور بتتنقل بعد المنتجات، كام صورة في المرة. تقدر تقفل الصفحة والنقل شغال.'),
    ];
  }

  List<Widget> _progress(Json i) {
    final s = Sb.of(context);
    if (i.s('state') == 'fetch') {
      return [
        Text('بنقرا منتجاتك من EasyOrders... ${i.i('total') > 0 ? '${fmt(i.i('total'))} لحد دلوقتي' : ''}'),
        const SizedBox(height: 10),
        const ClipRRect(borderRadius: BorderRadius.all(Radius.circular(99)), child: LinearProgressIndicator(minHeight: 8)),
      ];
    }
    final a = i.i('total') > 0 ? i.i('done') / i.i('total') : 0.0, b = i.i('pics') > 0 ? i.i('picsDone') / i.i('pics') : 0.0;
    Widget bar(double v) => ClipRRect(borderRadius: BorderRadius.circular(99), child: LinearProgressIndicator(value: v, minHeight: 8));
    return [
      Text.rich(TextSpan(children: [const TextSpan(text: 'المنتجات: '), TextSpan(text: fmt(i.i('done')), style: const TextStyle(fontWeight: FontWeight.w700)), TextSpan(text: ' من ${fmt(i.i('total'))}')])),
      const SizedBox(height: 6),
      bar(a),
      const SizedBox(height: 14),
      Text.rich(TextSpan(children: [const TextSpan(text: 'الصور: '), TextSpan(text: fmt(i.i('picsDone')), style: const TextStyle(fontWeight: FontWeight.w700)), TextSpan(text: ' من ${fmt(i.i('pics'))}')])),
      const SizedBox(height: 6),
      bar(b),
      const SizedBox(height: 10),
      Text('اتضاف ${fmt(i.i('added'))} · اتحدّث ${fmt(i.i('updated'))} · اتساب ${fmt(i.i('skipped'))}. تقدر تقفل الصفحة.', style: TextStyle(color: s.muted, fontSize: 13)),
    ];
  }

  List<Widget> _report(Json i) {
    final s = Sb.of(context), r = i.m('report');
    final skip = [for (final x in r.l('skip')) if (x is List) x], bad = [for (final x in r.l('bad')) if (x is List) x];
    final st = i.s('state');
    return [
      if (st == 'failed')
        Note(i.s('error'), color: s.err)
      else if (st == 'stopped')
        Note('النقل وقف. اللي اتنقل فضل في متجرك.', color: s.warn)
      else
        const Text('النقل خلص ✅', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
      const SizedBox(height: 10),
      KpiGrid([_n(i.i('added'), 'منتج اتضاف'), _n(i.i('updated'), 'اتحدّث'), _n(i.i('skipped'), 'اتساب'), _n(i.i('picsDone') - bad.length, 'صورة اتنقلت')]),
      if (skip.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 10), child: Expand(title: 'اللي اتساب وليه', open: true, child: Gap([for (final x in skip) Text('• ${x[0]}${x.length > 1 ? ' (${x[1]})' : ''}', style: const TextStyle(fontSize: 13.5))], gap: 4))),
      if (bad.isNotEmpty)
        Padding(
            padding: const EdgeInsets.only(top: 10),
            child: Expand(
                title: plural(bad.length, 'صورة ماجتش', 'صورتين ماجوش', 'صور ماجتش', 'صورة ماجتش'),
                child: Gap([for (final x in bad) Text('• ${x[0]}: ${x.length > 2 ? x[2] : ''}', style: const TextStyle(fontSize: 13.5))], gap: 4))),
      const Hint('المنتجات المخفية في الملف فضلت مخفية. راجعها من «المنتجات».'),
    ];
  }
}
