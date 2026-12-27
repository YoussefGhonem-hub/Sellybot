// «علّم مساعدك» (api/knowledge.ashx, KnowledgeHandler.cs), the web's data-panel="data": the tab (MDataScreen, when «متجري» isn't open)
// and /m/data on top. The user, 2026-12-27 («ابسطها خاااالص»): three tabs, the web's #ddData + #dataTabs —
//   - «ملفاتك» (items): his files and texts as one list (the web's table) and «ضيف داتا», a sheet with the two ways in (the web's #dnAdd):
//     «ارفع ملف» from the phone's files / iCloud / Drive (upload, multipart "file" + "title"): txt, md, csv always, pdf / docx / xlsx when the
//     plan has «files», up to 10 MB; «اكتب نص» (add {title, content}) or a ready shape (_tpls: ?tpl=products|ship|ret|faq|info). A file's
//     result shows on top of the list. A part opens in /m/data/:id to read, edit (update {id, title, content}) or delete (delete {id})
//   - «أسئلة» (ask): the questions + the things written two ways, with their number
//   - «معلومات» (guide): how to teach the assistant, how it learns from the owner, and «إعدادات المساعد» — the web's data-pfp="guide", a
//     fact changed there changes here. Sellybot's WhatsApp for files is a line in it (its card left the page, the user, 2026-12-27)
//   - Shopify / EasyOrders / WooCommerce are in «ربط بحساباتك» (SyncedParts, types shopify / easyorders / woo); here only a line that says so
//   - ?tab=add (the old «ضيف داتا» tab) = «ملفاتك» with the sheet open
// /m/data/:id (0 = a new text; ?tpl= a ready shape) is the web's #editor.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import '../../ui/paged.dart';
import '../crm/paged_rows.dart';
import 'chat_kit.dart';
import 'common.dart';

bool _synced(String type) => type == 'shopify' || type == 'easyorders' || type == 'woo' || type == 'salla' || type == 'zid';

/// what a part is, in the list's words (the web's dnKind)
String _kind(Json it) => switch (it.s('type')) {
      'text' => 'نص كتبته',
      'pdf' => 'PDF',
      'docx' => 'Word',
      'xlsx' => 'Excel',
      'txt' => it.s('fileName').toLowerCase().endsWith('.csv') ? 'CSV' : 'ملف نص',
      _ => 'ملف',
    };

/// a name that doesn't say what's inside ("file1.pdf", "مستند جديد"): the web's vagueName
bool vagueName(String t) {
  final v = t.replaceFirst(RegExp(r'\.[a-z0-9]{2,5}$', caseSensitive: false), '').trim();
  if (v.length < 4) return true;
  if (RegExp(r'^[\s_\-().\d]+$').hasMatch(v)) return true;
  return RegExp(r'^(file|files|document|doc|docs|new|scan|scanned|img|image|photo|untitled|copy|data|test|final|book|sheet|ملف|مستند|جديد|صوره|صورة|بيانات|نسخه|نسخة|كتاب|ورقة)[\s_\-().\d]*(\(\d+\))?$',
          caseSensitive: false)
      .hasMatch(v);
}

/// «علّم مساعدك»: the bar's tab (MDataScreen in routes.dart, with its back) and /m/data (?tab=items|ask|guide, add = items + the sheet)
class DataScreen extends StatelessWidget {
  final String? tab;
  final Widget? leading;
  const DataScreen({super.key, this.tab, this.leading});
  @override
  Widget build(BuildContext context) => ValueListenableBuilder<Json>(
        valueListenable: Me.I,
        builder: (context, me, _) {
          final n = me.i('gaps') + me.i('conflicts');   // what waits for his answer (the web's #askNb)
          return PfPage(
            title: 'علّم مساعدك',
            leading: leading,
            tab: tab == 'add' ? 'items' : tab,
            onRefresh: () async {},
            tabs: [
              ('items', 'ملفاتك', (_) => const <Widget>[]),
              ('ask', n > 0 ? 'أسئلة (${fmt(n)})' : 'أسئلة', (_) => const <Widget>[]),
              ('guide', 'معلومات', (_) => const <Widget>[]),
            ],
            views: DataBody(openAdd: tab == 'add'),
          );
        },
      );
}

/// the three tabs' views: one load of the parts for all of them
class DataBody extends StatefulWidget {
  final bool openAdd;
  const DataBody({super.key, this.openAdd = false});
  @override
  State<DataBody> createState() => _DataBodyState();
}

class _DataBodyState extends State<DataBody> {
  final key = GlobalKey<LoadViewState<Json>>();
  final upTitle = TextEditingController();
  String upMsg = '';
  bool upOk = false, uploading = false;
  double? progress;

  @override
  void initState() {
    super.initState();
    if (widget.openAdd) WidgetsBinding.instance.addPostFrameCallback((_) { if (mounted) _addSheet(); });
  }

  @override
  void dispose() {
    upTitle.dispose();
    super.dispose();
  }

  Future<Json> _load() async {
    // the parts, and "me" again for the data's size on top (its failure doesn't stop the list)
    final r = await Future.wait<dynamic>([Api.I.get('knowledge.ashx'), Me.I.reload().catchError((_) => <String, dynamic>{})]);
    return asJson(r[0]);
  }

  Future<void> _open(int id, {String tpl = ''}) async {
    final changed = await context.push<bool>('/m/data/$id${tpl.isEmpty ? '' : '?tpl=$tpl'}');
    if (changed == true) await key.currentState?.reload();
    if (changed == true && id == 0 && mounted) pfGo(context, 'items');   // a new text: there it is, in «ملفاتك»
  }

  void _upSay(String t, [bool ok = false]) => setState(() {
        upMsg = t;
        upOk = ok;
      });

  /// «ضيف داتا»: the two ways in (the web's #dnAdd window); a file picked here shuts the sheet and its result shows over the list
  Future<void> _addSheet() async {
    final files = Me.I.can('files');
    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      showDragHandle: true,
      builder: (sc) {
        final s = Sb.of(sc);
        return SafeArea(
          child: SingleChildScrollView(
            padding: EdgeInsets.fromLTRB(16, 0, 16, 16 + MediaQuery.of(sc).viewInsets.bottom),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              const Text('ضيف داتا لمساعدك', key: ValueKey('dn-add-sheet'), style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
              Text('اختار طريقة: ارفع ملف عندك، أو اكتب المعلومة بنفسك.', style: TextStyle(color: s.muted, height: 1.5)),
              const SizedBox(height: 12),
              _way(sc, Icons.upload_file_rounded, 'ارفع ملف',
                  files ? 'PDF وWord وExcel وCSV وTXT، لحد 10 ميجا، من ملفات الموبايل أو iCloud أو Drive' : 'CSV وTXT بس، لحد 10 ميجا، من ملفات الموبايل أو iCloud أو Drive', [
                Field(upTitle, 'اسم واضح للملف (اختياري)', hint: 'مثلًا: كتالوج المنتجات والأسعار 2026', maxLength: 200, helper: 'لو فاضي هنستخدم اسم الملف'),
                FilledButton.icon(
                    onPressed: () {
                      Navigator.pop(sc);
                      _upload();
                    },
                    icon: const Icon(Icons.attach_file_rounded),
                    label: const Text('اختار ملف')),
              ]),
              const SizedBox(height: 10),
              _way(sc, Icons.edit_outlined, 'اكتب نص', 'معلومة مش في ملف؟ اكتبها بنفسك، أو ابدأ من نموذج جاهز.', [
                FilledButton.tonal(
                    onPressed: () {
                      Navigator.pop(sc);
                      _open(0);
                    },
                    child: const Text('اكتب نص جديد')),
                const SizedBox(height: 10),
                Wrap(spacing: 6, runSpacing: 6, children: [
                  for (final t in _tpls.entries)
                    ActionChip(
                        label: Text(t.value.$1.replaceFirst(RegExp(r'^[^\p{L}]+', unicode: true), '')),
                        onPressed: () {
                          Navigator.pop(sc);
                          _open(0, tpl: t.key);
                        }),
                ]),
              ]),
              const SizedBox(height: 10),
              Text('ملف شحنات من شركة شحن مش مربوطة معانا (زي Hashtag Express)؟ ارفعه هنا زي ما نزّلته منها: المساعد بيرد منه على «الأوردر بتاعي فين؟» لصاحب الشحنة بس، ومش بيتحط في معلوماته.',
                  style: TextStyle(color: s.muted, fontSize: 12, height: 1.5)),
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: TextButton(
                    onPressed: () {
                      Navigator.pop(sc);
                      pfGo(context, 'guide');
                    },
                    child: const Text('إزاي تكتب داتا المساعد يفهمها ويرد منها صح؟ ←')),
              ),
            ]),
          ),
        );
      },
    );
  }

  Future<void> _upload() async {
    final files = Me.I.can('files');
    final allowed = files ? const ['txt', 'md', 'csv', 'pdf', 'docx', 'xlsx'] : const ['txt', 'md', 'csv'];
    ({List<int> bytes, String name})? f;
    try {
      f = await pickFile(context, exts: allowed, maxMB: 10);
    } catch (_) {
      // some phones don't take a filter with these types: pick any file, and check its type here
      if (!mounted) return;
      f = await pickFile(context, maxMB: 10);
    }
    if (f == null || !mounted) return;
    pfGo(context, 'items');   // the result shows over the list
    final ext = f.name.contains('.') ? f.name.split('.').last.toLowerCase() : '';
    if (!const ['txt', 'md', 'csv', 'pdf', 'docx', 'xlsx'].contains(ext)) {
      _upSay('نوع الملف مش مدعوم. المسموح: txt, md, csv, pdf, docx, xlsx');
      return;
    }
    if (!files && const ['pdf', 'docx', 'xlsx'].contains(ext)) {
      _upSay('باقتك بترفع ملفات TXT و CSV، أو اكتب النص بنفسك من «اكتب نص جديد».');
      return;
    }
    Json? old;
    try {
      old = asJson(await Api.I.get('knowledge.ashx')).ls('items').where((x) => x.s('fileName').toLowerCase() == f!.name.toLowerCase() && x.s('fileName').isNotEmpty).firstOrNull;
    } catch (_) {}
    if (!mounted) return;
    if (old != null) {
      final r = await showDialog<bool>(
        context: context,
        builder: (c) => AlertDialog(
          title: const Text('فيه ملف بنفس الاسم', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          content: Text('«${old!.s('title')}» اترفع قبل كده من ملف بنفس الاسم. لو الأسعار أو المعلومات اتغيرت، بدّله عشان المساعد مايقراش نسختين مختلفين.', style: TextStyle(color: Sb.of(c).muted, height: 1.6)),
          actionsAlignment: MainAxisAlignment.start,
          actions: [
            FilledButton(onPressed: () => Navigator.pop(c, true), child: const Text('بدّله بالجديد')),
            TextButton(onPressed: () => Navigator.pop(c, false), child: Text('ضيفه جنبه', style: TextStyle(color: Sb.of(c).muted))),
          ],
        ),
      );
      if (r == null || !mounted) return;
      if (!r) old = null;
    }
    await _send(f, ext, old);
  }

  /// the upload itself; [old] = the part this file takes the place of («نسخة جديدة» on a row, or the same name answered «بدّله»)
  Future<void> _send(({List<int> bytes, String name}) f, String ext, Json? old) async {
    setState(() {
      uploading = true;
      progress = null;
    });
    _upSay(ext == 'pdf' ? 'بنقرا الـ PDF… ⏳' : 'بنقرا الملف… ⏳', true);
    final title = upTitle.text.trim().isNotEmpty ? upTitle.text.trim() : old?.s('title') ?? '';
    try {
      final it = asJson(await Api.I.multipart('knowledge.ashx',
          q: {'action': 'upload'},
          // the old copy goes on the server once the new one is in (a long PDF: when its read ends)
          fields: {if (title.isNotEmpty) 'title': title, if (old != null) 'replace': '${old.i('id')}'},
          files: {'file': (bytes: f.bytes, name: f.name, mime: _mime(ext))},
          onProgress: (sent, total) {
            if (mounted && total > 0) setState(() => progress = sent / total);
          }));
      if (!mounted) return;
      upTitle.clear();
      // a shipping company's sheet: its shipments were read (ShipSheet.cs), nothing went to the assistant's data
      if (it.b('ship')) {
        _upSay(it.s('say'), true);
        return;
      }
      // a long PDF is read in parts in the background (PdfReads.cs): a notice comes when it's in
      if (it.b('pending')) {
        _upSay('⏳ "${it.s('title')}" كبير وبيتقري على أجزاء، وده بياخد كام دقيقة. هيوصلك إشعار أول ما يخلص. لو الملف أصله Excel أو Word، ارفعه هو بدل الـ PDF: بيتقري كله في ساعتها.', true);
        await key.currentState?.reload();
        return;
      }
      final note = it.s('partial').isNotEmpty
          ? ' ⚠️ بس اتضاف ناقص: ${it.s('partial')}'
          : vagueName(it.s('title')) ? ' الاسم "${it.s('title')}" مش واضح، افتحه وسمّيه باسم بيوصف محتواه.' : ' افتحه وراجع النص لو حابب.';
      _upSay('${old != null && it.b('replaced') ? '✅ اتبدّل "${it.s('title')}" بالنسخة الجديدة' : '✅ اتضاف "${it.s('title')}"'} (${fmt(it.i('chars'))} حرف).$note', it.s('partial').isEmpty);
      await key.currentState?.reload();
    } catch (e) {
      if (mounted) _upSay(errText(e));
      if (e is ApiError && e.status == 507) Me.I.reload().ignore();
    } finally {
      if (mounted) {
        setState(() {
          uploading = false;
          progress = null;
        });
      }
    }
  }

  /// «نسخة جديدة» on a file's row: a file in its place, same title
  Future<void> _replace(Json it) async {
    final files = Me.I.can('files');
    ({List<int> bytes, String name})? f;
    try {
      f = await pickFile(context, exts: files ? const ['txt', 'md', 'csv', 'pdf', 'docx', 'xlsx'] : const ['txt', 'md', 'csv'], maxMB: 10);
    } catch (_) {
      if (!mounted) return;
      f = await pickFile(context, maxMB: 10);
    }
    if (f == null || !mounted) return;
    final ext = f.name.contains('.') ? f.name.split('.').last.toLowerCase() : '';
    if (!const ['txt', 'md', 'csv', 'pdf', 'docx', 'xlsx'].contains(ext) || (!files && const ['pdf', 'docx', 'xlsx'].contains(ext))) {
      _upSay(files ? 'نوع الملف مش مدعوم. المسموح: txt, md, csv, pdf, docx, xlsx' : 'باقتك بترفع ملفات TXT و CSV بس.');
      return;
    }
    await _send(f, ext, it);
  }

  static String _mime(String ext) => switch (ext) {
        'txt' => 'text/plain',
        'md' => 'text/markdown',
        'csv' => 'text/csv',
        'pdf' => 'application/pdf',
        'docx' => 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
        'xlsx' => 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
        _ => 'application/octet-stream',
      };

  @override
  Widget build(BuildContext context) => LoadView<Json>(
      key: key,
      load: _load,
      refresh: false,   // each tab pulls to refresh by itself (pfPane)
      builder: (context, d, reload) => TabBarView(children: [
            pfPane('items', reload, (context) => _itemsTab(context, d)),
            pfPane('ask', reload, (context) => _askTab(context, d)),
            pfPane('guide', reload, (context) => _guideTab(context)),
          ]));

  /// «ملفاتك»: the data's size and «ضيف داتا», a file's result, a linked store's line, and his files and texts (the web's table)
  List<Widget> _itemsTab(BuildContext context, Json d) {
    final s = Sb.of(context);
    final me = Me.I.value;
    final items = d.ls('items');
    final files = items.where((it) => !_synced(it.s('type'))).toList();
    final shop = items.where((it) => it.s('type') == 'shopify').length;
    final eoItems = items.where((it) => it.s('type') == 'easyorders').length;
    final wcItems = items.where((it) => it.s('type') == 'woo').length;
    final kn = me.m('knowledge');
    final dpct = kn.n('maxChars') > 0 ? (kn.n('chars') * 100 / kn.n('maxChars')).round().clamp(0, 100) : 0;
    return [
      Row(children: [
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Row(children: [
              Text('حجم الداتا ', style: TextStyle(color: s.muted, fontSize: 13)),
              Text(kn.n('chars') <= 0 ? 'لسه فاضية' : kn.n('chars') <= 40000 ? 'صغيرة' : kn.n('chars') <= 150000 ? 'متوسطة' : 'كبيرة', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
            ]),
            const SizedBox(height: 4),
            UsageBar(dpct.toDouble()),
          ]),
        ),
        const SizedBox(width: 12),
        FilledButton.icon(key: const ValueKey('dn-add'), onPressed: uploading ? null : _addSheet, icon: const Icon(Icons.add_rounded), label: const Text('ضيف داتا')),
      ]),
      if (uploading) LinearProgressIndicator(value: progress != null && progress! < 1 ? progress : null),
      if (upMsg.isNotEmpty) Msg(upMsg, ok: upOk),
      ?shopNote(context),
      ?_linked(context, me, shop, eoItems, wcItems),
      if (files.isEmpty)
        CardBox(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text('لسه مفيش داتا.', style: const TextStyle(fontWeight: FontWeight.w700)),
          const SizedBox(height: 4),
          Text(
              'المساعد مابيعرفش عن متجرك غير اللي هنا: ابدأ بمنتجاتك وأسعارها، وبعدها الشحن والاسترجاع والمواعيد.${shop > 0 ? ' (المساعد بيرد دلوقتي من داتا Shopify بس.)' : eoItems > 0 ? ' (المساعد بيرد دلوقتي من داتا EasyOrders بس.)' : wcItems > 0 ? ' (المساعد بيرد دلوقتي من داتا WooCommerce بس.)' : ''}',
              style: TextStyle(color: s.muted, height: 1.55)),
          const SizedBox(height: 8),
          Wrap(spacing: 8, runSpacing: 8, children: [
            FilledButton(onPressed: () => _open(0, tpl: 'products'), child: const Text('ابدأ بمنتجاتك وأسعارها')),
            OutlinedButton(onPressed: _addSheet, child: const Text('ارفع ملف')),
          ]),
        ]))
      else
        Section(
          title: 'الداتا اللي ضفتها (${fmt(files.length)})',
          sub: 'دوس على أي ملف أو نص عشان تشوفه أو تعدّله',
          children: [PagedCards(items: files, card: _item, say: (n) => '${fmt(n)} ملف ونص')],
        ),
    ];
  }

  /// «أسئلة»: the things written two ways, and what customers asked that the assistant had no answer for («لسه مفيش ✓» when none wait)
  List<Widget> _askTab(BuildContext context, Json d) => [
        PfLead('زباينك سألوها والمساعد ماكانش عنده إجابتها، أو معلومة مكتوبة عندك بطريقتين. اكتب الصح مرة واحدة، والمساعد هيرد بيه من دلوقتي.'),
        ConflictsCard(onAnswered: () => key.currentState?.reload()),
        GapsCard(hasData: true, onAnswered: () => key.currentState?.reload()),
      ];

  /// «معلومات» (the user, 2026-12-27): the web's data-pfp="guide", the same words
  List<Widget> _guideTab(BuildContext context) {
    final s = Sb.of(context);
    final me = Me.I.value;
    Widget dot(String t) => Padding(
          padding: const EdgeInsets.only(bottom: 6),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Padding(padding: const EdgeInsets.only(top: 9), child: Container(width: 5, height: 5, decoration: BoxDecoration(color: s.brand, shape: BoxShape.circle))),
            const SizedBox(width: 10),
            Expanded(child: Text(t, style: const TextStyle(height: 1.7, fontSize: 14))),
          ]),
        );
    Widget step(int n, String b, String t) => Padding(
          padding: const EdgeInsets.only(bottom: 10),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            CircleAvatar(radius: 13, backgroundColor: s.brand, child: Text('$n', style: const TextStyle(color: Colors.white, fontSize: 13, fontWeight: FontWeight.w700))),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(b, style: const TextStyle(fontWeight: FontWeight.w700)),
                Text(t, style: TextStyle(color: s.muted, fontSize: 13, height: 1.65)),
              ]),
            ),
          ]),
        );
    Widget ex(bool good, String tag, String t) => Container(
          margin: const EdgeInsets.only(top: 8),
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(color: s.card, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(tag, style: TextStyle(color: good ? s.ok : s.err, fontWeight: FontWeight.w700, fontSize: 12)),
            const SizedBox(height: 4),
            Text(t, style: const TextStyle(height: 1.7, fontSize: 13)),
          ]),
        );
    Widget sub(String title, List<Widget> children) => Container(
          margin: const EdgeInsets.only(bottom: 10),
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5)),
            const SizedBox(height: 4),
            ...children,
          ]),
        );
    final p = TextStyle(color: s.muted, fontSize: 13.5, height: 1.75);
    return [
      Panel(title: 'المساعد بيعرف إيه عن متجرك؟', children: [
        dot('بيعرف اللي انت بتعلّمهوله بس: الملفات والنصوص اللي في «ملفاتك»، ومنتجات متجرك لو ربطته من «ربط بحساباتك»، ومنتجات «متجري» لو متجرك مفتوح.'),
        dot('مابيألّفش سعر ولا عرض ولا ميعاد. لو المعلومة مش عنده، بيقول للزبون إنه هيتأكدله، والسؤال بيوصلك في «أسئلة».'),
        dot('لو نفس المعلومة مكتوبة هنا وفي متجرك المربوط ومختلفة، بياخد بكلام ملفاتك ونصوصك.'),
      ]),
      Panel(title: 'تضيف الداتا منين؟', children: [
        dot('ارفع ملف: PDF أو Word أو Excel أو CSV أو TXT، لحد 10 ميجا. ولو الملف أصله Excel أو Word، ارفعه هو بدل الـ PDF: بيتقري كله في ساعتها.'),
        dot('اكتب نص بنفسك، أو ابدأ من نموذج جاهز.'),
        // files sent to Sellybot's own WhatsApp go in by themselves (OwnerFiles.cs); its card left the page (the user, 2026-12-27)
        if (me.s('filesWa').isNotEmpty) ...[
          dot('ابعتها على واتساب Sellybot: Excel أو PDF أو Word أو نص، من رقمك اللي سجّلت بيه. بيسألك تتضاف هنا بس ولا منتجاتها تترفع على «متجري» كمان، وبيوصلك رد بالنتيجة.'),
          Align(
              alignment: AlignmentDirectional.centerStart,
              child: TextButton(
                  onPressed: () => openWhatsApp(context, me.s('filesWa'), me.s('filesText').isNotEmpty ? me.s('filesText') : 'عايز أبعت ملفات لمساعد متجري «${me.s('name')}»'),
                  child: const Text('ابعتها على الواتساب'))),
        ],
        Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: _addSheet, child: const Text('ضيف داتا دلوقتي'))),
      ]),
      Panel(title: 'ابدأ بالحاجات دي', sub: 'كل واحدة ليها نموذج جاهز: دوس عليها، واملا مكان الـ ___، واحفظ.', children: [
        for (final t in const [
          ('products', 'منتجاتك وأسعارها', 'الكود، الاسم، السعر، الشكل، المقاسات والألوان'),
          ('ship', 'الشحن والتوصيل', 'بتوصّل فين، وبكام، وفي كام يوم'),
          ('ret', 'الاستبدال والاسترجاع', 'خلال كام يوم، وبشروط إيه'),
          ('info', 'المواعيد والتواصل', 'مواعيد الشغل، العنوان، رقم التواصل، طرق الدفع'),
          ('faq', 'أسئلة بتتكرر', 'السؤال وإجابته، زي ما زباينك بيسألوا'),
        ])
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: CardBox(
              onTap: () => _open(0, tpl: t.$1),
              padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
              child: Row(children: [
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(t.$2, style: const TextStyle(fontWeight: FontWeight.w700)),
                    Text(t.$3, style: TextStyle(color: s.muted, fontSize: 12.5)),
                  ]),
                ),
                Icon(Icons.chevron_left_rounded, color: s.muted),
              ]),
            ),
          ),
      ]),
      Panel(title: 'إزاي تكتب داتا المساعد يفهمها ويرد منها صح؟', children: [
        dot('اكتب تفاصيل كل منتج. إحنا مش بنحفظ صور منتجاتك، حتى لو جوه الملف: المساعد بيعرف المنتج من الوصف اللي بتكتبه. فلما زبون يبعت صورة ويسأل «بكام؟»، بيقارن الصورة بالوصف ده.'),
        ex(false, '✗ كده مش كفاية', 'فستان أسود – 350 ج'),
        ex(true, '✓ كده المساعد يلاقيه على طول', 'كود 105 · فستان «ليلى» · 350 ج.م\nفستان سواريه أسود طويل، كُم شيفون طويل، حزام دهبي على الوسط، قماش كريب.\nالمقاسات: S – M – L – XL · الألوان: أسود، كحلي'),
        const SizedBox(height: 10),
        dot('في Excel خلّي لكل حاجة عمود: الكود · الاسم · السعر · الوصف · المقاسات · الألوان.'),
        dot('اكتب الكود على صور منتجاتك في الستوري والبوستات: لو زبون بعتلك سكرين شوت منها، المساعد بيقرا الكود من الصورة ويعرف المنتج على طول.'),
        dot('سمّي كل ملف ونص اسم واضح بيقول اللي جواه، زي «أسعار المنتجات - ديسمبر 2026» أو «الشحن والاسترجاع»، مش «file1.pdf» أو «مستند جديد».'),
        dot('المعلومة الواحدة في مكان واحد. لو السعر اتغير، عدّل النص القديم، أو دوس «نسخة جديدة» جنب الملف، بدل ما تضيف نسخة جنبه. ولو نفس المعلومة اتكتبت بقيمتين، هتلاقيها في «أسئلة» عشان تقول الصح.'),
        dot('اكتب المفيد بس. كل ما الداتا تكبر، كل رد بياخد من رسايلك أكتر.'),
      ]),
      Panel(title: 'المساعد بيتعلم منك إزاي؟', sub: 'مابيتعلمش لوحده من المحادثات: بيتعلم منك انت، وبعد ما توافق.', children: [
        step(1, 'زبون سأل حاجة مش في داتاك', 'المساعد بيقوله هيتأكدله، والسؤال بيظهرلك في «أسئلة» ومعاه مين سأل. تكتب الإجابة مرة واحدة، ومن ساعتها بيرد بيها على كل الزباين.'),
        step(2, 'رديت بنفسك على زبون، أو صحّحت كلام المساعد', 'ردّك بيظهرلك هناك مكتوب جاهز: راجعه، وعدّله لو حابب، ودوس «احفظها للمساعد».'),
        step(3, 'رد مش عاجبك في «محادثاتي»', 'تحت كل رد من المساعد فيه «الرد ده غلط؟»: اكتب الصح ويتحفظ على طول. ولو حد من فريقك صحّح، تصحيحه بيستنى موافقتك.'),
        step(4, 'لما الأسئلة تتجمع', 'لو بقى فيه 3 أسئلة أو أكتر مستنياك، بيوصلك تنبيه على الواتساب وفي الإشعارات.'),
        Note('مفيش حاجة بتتحفظ للمساعد من غير موافقتك، ومعلومات متجرك مابتروحش لأي متجر تاني.', color: s.ok),
        Align(alignment: AlignmentDirectional.centerStart, child: TextButton(onPressed: () => pfGo(context, 'ask'), child: const Text('أسئلة مستنية ردّك ←'))),
      ]),
      Panel(title: 'استفيد من «إعدادات المساعد»', sub: '«علّم مساعدك» بيقول للمساعد يعرف إيه. و«إعدادات المساعد» بتقوله يتكلم إزاي.', children: [
        sub('تعليمات إضافية للمساعد', [
          Text('هنا تقوله أسلوبه وقواعده: يتكلم إزاي، يعمل إيه، ومايقولش إيه. سطر لكل قاعدة، واكتبها زي ما بتكلّم موظف جديد عندك.', style: p),
          ex(true, '✓ أمثلة كويسة', 'ردودك قصيرة وبالمصري.\nزباينا ستات: كلّمهم بصيغة المؤنث.\nلو الزبون محتار بين منتجين، رشّحله الأغلى وقوله ليه.\nماتديش خصم من عندك، ولو حد طلب خصم قوله إنك هتسأل صاحب المتجر.'),
          ex(false, '✗ مكانها مش هنا', 'الأسعار والشحن ومواعيد الشغل: دي داتا، مكانها «ملفاتك»، عشان المعلومة ماتتكتبش في مكانين وبقيمتين.'),
        ]),
        sub('أسئلة مقترحة للزبون', [
          Text('لحد 4 أسئلة، بتظهر للزبون أزرار تحت أول رسالة في الشات على موقعك ولينك الشات: يدوس بدل ما يكتب، فيبدأ يسأل أسرع.', style: p),
          const SizedBox(height: 6),
          dot('اختار أكتر حاجات زباينك بيسألوا عليها، زي «التوصيل لإسكندرية بكام؟» أو «المقاس L متاح؟».'),
          dot('مش عارف تكتب إيه؟ دوس «اقترحلي من معلوماتك» ويكتبهالك من داتاك.'),
          dot('مهم: إجابة كل سؤال لازم تكون في «ملفاتك»، وإلا هيقول للزبون إنه هيتأكدله.'),
        ]),
        sub('اسمه ورسالة الترحيب', [
          Text('سيب اسم المساعد فاضي ويتكلم باسم متجرك، أو اكتب اسم (زي «سارة») ويعرّف نفسه بيه. ورسالة الترحيب هي أول حاجة الزبون بيشوفها لما يفتح الشات على موقعك أو لينك الشات (مش بتتبعت على الواتساب والماسنجر): خليها قصيرة، وقول فيها بتبيع إيه وأهم حاجة عندك، زي «التوصيل لكل المحافظات».', style: p),
        ]),
        sub('لما ترد بنفسك', [
          Text('لو رديت على زبون بإيدك، المساعد بيسيبلك المحادثة دي المدة اللي تختارها في «لما ترد بنفسك، المساعد يسكت قد إيه؟»، عشان مايدخلش في كلامك. ولو كان ردّك إجابة لسؤال، بيظهرلك في «أسئلة» عشان تحفظه للمساعد.', style: p),
        ]),
        Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: () => context.push('/m/assistant'), child: const Text('افتح إعدادات المساعد'))),
      ]),
      Panel(title: 'جرّبه بنفسك', children: [
        dot('أي إضافة أو تعديل بيوصل للمساعد من الرسالة اللي بعدها.'),
        dot('اسأله زي ما زبونك هيسأله: عن سعر منتج، أو التوصيل لمحافظتك. لو رد غلط، صلّح المعلومة هنا وجرّب تاني.'),
        Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: () => openUrl(context, chatLink()), child: const Text('جرّب مساعدك'))),
        Text('أي سؤال بتسأله بيتحسب من رسايلك.', style: TextStyle(color: s.muted, fontSize: 12)),
      ]),
    ];
  }

  /// a linked store: its products are on its own screen now («🔗 ربط بحساباتك»), and the files win when both say something
  Widget? _linked(BuildContext context, Json me, int shop, int eo, int wc) {
    final s = Sb.of(context);
    final sh = me.m('shopify').s('domain').isNotEmpty, e = me.m('easyorders').b('connected'), w = me.m('woocommerce').b('connected'), sa = me.m('salla').b('connected'), z = me.m('zid').b('connected');
    if (!sh && !e && !w && !sa && !z && shop == 0 && eo == 0 && wc == 0) return null;
    final names = [if (sh || shop > 0) 'Shopify', if (e || eo > 0) 'EasyOrders', if (w || wc > 0) 'WooCommerce', if (sa) 'سلة', if (z) 'Zid'].join(' و');
    String n(int k) => k > 0 ? ' · ${k == 1 ? 'حاجة واحدة' : k == 2 ? 'حاجتين' : '${fmt(k)} ${k <= 10 ? 'حاجات' : 'حاجة'}'}' : '';
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('🔗 منتجاتك اللي على $names بتتحدث لوحدها من صفحتها في «ربط بحساباتك». ولو نفس المعلومة موجودة هنا ومختلفة، المساعد بياخد بكلام ملفاتك ونصوصك.',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
        const SizedBox(height: 8),
        Wrap(spacing: 8, runSpacing: 8, children: [
          if (sh || shop > 0) OutlinedButton(onPressed: () => context.push('/m/shopify'), child: Text('Shopify${n(shop)} ←')),
          if (e || eo > 0) OutlinedButton(onPressed: () => context.push('/m/easyorders'), child: Text('EasyOrders${n(eo)} ←')),
          if (w || wc > 0) OutlinedButton(onPressed: () => context.push('/m/woocommerce'), child: Text('WooCommerce${n(wc)} ←')),
          if (z) OutlinedButton(onPressed: () => context.push('/m/zid'), child: const Text('Zid ←')),
          if (sa) OutlinedButton(onPressed: () => context.push('/m/salla'), child: const Text('سلة ←')),
        ]),
      ]),
    );
  }

  /// one of the two ways in: a card with its line icon, name and line
  Widget _way(BuildContext context, IconData icon, String title, String sub, List<Widget> children) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(16), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Container(
              width: 42, height: 42, alignment: Alignment.center,
              decoration: BoxDecoration(color: s.card, borderRadius: BorderRadius.circular(13), border: Border.all(color: s.line)),
              child: Icon(icon, color: s.brand, size: 21)),
          const SizedBox(width: 12),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
              Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.45)),
            ]),
          ),
        ]),
        const SizedBox(height: 12),
        ...children,
      ]),
    );
  }

  /// one row of «ملفاتك» (the web's table row): a line icon, the name, what it is · its size · its last change, and its buttons
  Widget _item(BuildContext context, Json it) {
    final s = Sb.of(context);
    final text = it.s('type') == 'text';
    return CardBox(
      onTap: () => _open(it.i('id')),
      child: Row(children: [
        Container(
            width: 36, height: 36, alignment: Alignment.center,
            decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(10)),
            child: Icon(text ? Icons.edit_outlined : Icons.description_outlined, size: 18, color: s.muted)),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(it.s('title'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
            if (vagueName(it.s('title'))) Padding(padding: const EdgeInsets.only(top: 3), child: Pill('⚠️ غيّر الاسم لاسم أوضح', color: s.warn)),
            Text.rich(
                TextSpan(children: [
                  TextSpan(text: '${_kind(it)} · ${fmt(it.i('chars'))} حرف · '),
                  TextSpan(text: it.s('updated'), style: const TextStyle(fontFamily: 'Plex')),
                ]),
                textDirection: TextDirection.rtl,
                style: TextStyle(color: s.muted, fontSize: 12.5)),
          ]),
        ),
        if (it.s('fileName').isNotEmpty)
          IconButton(tooltip: 'نسخة جديدة مكان الملف ده', onPressed: uploading ? null : () => _replace(it), icon: Icon(Icons.sync_rounded, color: s.muted, size: 20)),
        Text('فتح', style: TextStyle(color: s.brand, fontSize: 13)),
      ]),
    );
  }
}

/// «❓ أسئلة المساعد ماعرفش يرد عليها» (api/gaps.ashx, Gaps.cs), the web's gapsCard: what customers asked on WhatsApp / Messenger /
/// Instagram / Telegram that the assistant had no answer for. An answer goes into «علّم مساعدك» at once; «مش مهم» asks first.
/// With data and nothing waiting: one line saying where they'll show (the CRO review: the card was invisible until one came).
class GapsCard extends StatefulWidget {
  final bool hasData;
  final VoidCallback onAnswered;
  const GapsCard({super.key, required this.hasData, required this.onAnswered});
  @override
  State<GapsCard> createState() => _GapsCardState();
}

class _GapsCardState extends State<GapsCard> {
  static const _ch = {'wa': 'واتساب', 'fb': 'ماسنجر', 'ig': 'إنستجرام', 'tg': 'تيليجرام'};
  List<Json>? open;
  final busy = <int>{};
  final answers = <int, TextEditingController>{};

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    for (final c in answers.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final d = asJson(await Api.I.get('gaps.ashx'));
      if (mounted) setState(() => open = d.ls('open'));
    } catch (_) {}
  }

  // the answer ready from a chat («المساعد بيتعلم منك», Gaps.cs Suggest) fills the box the first time it shows
  TextEditingController _ctl(int id, [String ready = '']) => answers.putIfAbsent(id, () => TextEditingController(text: ready));

  Future<void> _do(Json g, bool answer) async {
    final id = g.i('id'), text = _ctl(id).text.trim();
    if (!answer && !await confirm(context, title: 'تشيل السؤال ده؟', body: 'مش هيظهر هنا تاني، والمساعد هيفضل مايعرفش إجابته لو حد سأله.', ok: 'شيله', cancel: 'سيبه')) return;
    if (!mounted) return;
    if (answer && text.length < 2) {
      toast(context, 'اكتب الإجابة الأول');
      return;
    }
    setState(() => busy.add(id));
    try {
      final r = asJson(await Api.I.post('gaps.ashx', answer ? {'id': id, 'answer': text} : {'id': id}, q: {'action': answer ? 'answer' : 'skip'}));
      if (!mounted) return;
      setState(() {
        open = r.ls('open');
        busy.remove(id);
        answers.remove(id)?.dispose();
      });
      toast(context, answer ? 'اتضافت لـ«${g.s('src') == 'fix' ? '✅ تصحيحات صاحب المتجر' : r.s('item').isEmpty ? 'علّم مساعدك' : r.s('item')}»، والمساعد هيرد بيها من دلوقتي' : 'تمام، مش هيظهر تاني');
      Me.I.reload().ignore();   // the number on «علّم مساعدك»
      if (answer) widget.onAnswered();
    } catch (e) {
      if (!mounted) return;
      setState(() => busy.remove(id));
      toast(context, errText(e), error: true);
    }
  }

  // who asked (Gaps.cs KbGapAsks, the web's gapWho): the name and the channel; a tap opens the chat in «محادثاتي» when the store has it
  Widget _who(BuildContext context, Json w) {
    final s = Sb.of(context), inbox = Me.I.can('inbox');
    final label = Text.rich(
      TextSpan(children: [
        TextSpan(text: w.s('name'), style: TextStyle(fontWeight: FontWeight.w600, color: s.ink, decoration: inbox ? TextDecoration.underline : null, decorationColor: s.line)),
        TextSpan(text: ' ${_ch[w.s('kind')] ?? ''}', style: TextStyle(color: s.muted, fontSize: 11.5)),
      ]),
      style: const TextStyle(fontSize: 13),
    );
    if (!inbox) return label;
    return InkWell(
      borderRadius: BorderRadius.circular(6),
      onTap: () => context.push(Uri(path: '/m/chat', queryParameters: {'chan': w.s('chan'), 'chat': w.s('chat')}).toString()),
      child: Padding(padding: const EdgeInsets.symmetric(vertical: 3, horizontal: 2), child: label),
    );
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final list = open;
    if (list == null || (list.isEmpty && !widget.hasData)) return const SizedBox.shrink();
    return Panel(
      title: '❓ أسئلة المساعد ماعرفش يرد عليها${list.isEmpty ? '' : ' (${fmt(list.length)})'}',
      sub: list.isEmpty
          ? 'لسه مفيش ✓ لو زبون سأل على الواتساب أو المسنجر أو الإنستجرام أو تيليجرام حاجة مش في معلوماتك، السؤال هيظهر هنا وتكتب إجابته مرة واحدة.'
          : 'زباينك سألوها على الواتساب أو المسنجر أو الإنستجرام أو تيليجرام، والمساعد ماكانش عنده إجابتها. اكتب الإجابة مرة واحدة، والمساعد هيرد بيها على طول من دلوقتي. ولو إنت رديت بنفسك على سؤال أو صحّحت المساعد، هتلاقي ردّك مكتوب جاهز: راجعه ودوس «احفظها للمساعد». مفيش حاجة بتتحفظ من غير ما توافق.',
      children: [
        // 10 a page (the user, 2026-12-13; the web's gapsPager); what he typed stays in answers while he turns pages
        if (list.isNotEmpty)
          PagedRows<Json>(
            items: list,
            say: (n) => '${fmt(n)} سؤال',
            sep: const SizedBox(height: 10),
            row: (context, g) => Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Text(g.s('q'), style: const TextStyle(fontWeight: FontWeight.w700, height: 1.5)),
              Text(
                  'سأله ${g.i('asks') == 1 ? 'زبون واحد' : '${fmt(g.i('asks'))} زباين'}'
                  '${() {
                    final ch = g.s('chan').split(',').map((x) => _ch[x]).whereType<String>().join(' و');
                    return ch.isEmpty ? '' : ' على $ch';
                  }()} · آخر مرة ${date(g.s('last'))}',
                  style: TextStyle(color: s.muted, fontSize: 12.5)),
              if (g.ls('who').isNotEmpty)
                Padding(
                  padding: const EdgeInsets.only(top: 4),
                  child: Wrap(spacing: 8, runSpacing: 2, crossAxisAlignment: WrapCrossAlignment.center, children: [
                    Text('مين سأل:', style: TextStyle(color: s.muted, fontSize: 12.5)),
                    for (final w in g.ls('who')) _who(context, w),
                    if (g.i('whoN') > g.ls('who').length) Text('و${fmt(g.i('whoN') - g.ls('who').length)} كمان', style: TextStyle(color: s.muted, fontSize: 12.5)),
                  ]),
                ),
              // «المساعد بيتعلم منك» (the web's .gp-learn): his own answer from a chat, or the assistant's wrong reply
              if (g.s('src') == 'fix' || (g.s('src') == 'hand' && g.s('suggest').isNotEmpty))
                Container(
                  margin: const EdgeInsets.only(top: 8),
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(color: s.card, borderRadius: BorderRadius.circular(10), border: Border.all(color: g.s('src') == 'fix' ? s.warn : s.line)),
                  child: Text(
                      g.s('src') == 'fix'
                          ? '✏️ المساعد قال كده وطلع غلط: «${g.s('wrong')}»\n${g.s('suggest').isNotEmpty ? 'والصح اللي اتقال في المحادثة مكتوب تحت، راجعه واحفظه.' : 'اكتب الصح، والمساعد هيقوله بعد كده بدل الغلط.'}'
                          : '🧠 إنت رديت على السؤال ده بنفسك في محادثة. ردّك مكتوب تحت، راجعه واحفظه، والمساعد هيرد بيه بعد كده.',
                      style: TextStyle(fontSize: 13, height: 1.6, color: s.ink)),
                ),
              const SizedBox(height: 8),
              Field(_ctl(g.i('id'), g.s('suggest')), 'الإجابة', hint: 'اكتب الإجابة زي ما تحب المساعد يقولها للزبون…', multiline: true, maxLength: 1500, enabled: !busy.contains(g.i('id'))),
              Wrap(spacing: 8, runSpacing: 8, children: [
                FilledButton(onPressed: busy.contains(g.i('id')) ? null : () => _do(g, true), child: Text(g.s('suggest').isNotEmpty ? '✓ احفظها للمساعد' : '✓ ضيف الإجابة')),
                TextButton(onPressed: busy.contains(g.i('id')) ? null : () => _do(g, false), child: Text('مش مهم', style: TextStyle(color: s.muted))),
              ]),
            ]),
          ),
          ),
      ],
    );
  }
}

/// «⚠️ حاجات مكتوبة بطريقتين في داتا متجرك» (api/conflicts.ashx, DataConflicts.cs), the web's cfCard: the same thing written with two
/// values in his texts, «متجري» or his instructions. «✓ دي الصح» writes his answer into «✅ تصحيحات صاحب المتجر» (the assistant takes it
/// over the rest); «صلّحتها بنفسي» closes it (the next read opens it again if it's still there); «مش متناقضة» asks first. Each value
/// says where it's written, and a tap opens that place. Shown only while some are open; the strip on the other screens is ui/kit.dart's.
/// Each one is a card, side by side where there is room, 10 a page; what he typed stays while he turns pages.
class ConflictsCard extends StatefulWidget {
  final VoidCallback onAnswered;
  const ConflictsCard({super.key, required this.onAnswered});
  @override
  State<ConflictsCard> createState() => _ConflictsCardState();
}

class _ConflictsCardState extends State<ConflictsCard> {
  static const _perPage = 10;
  List<Json>? open;
  int page = 0;
  final busy = <int>{};
  final answers = <int, TextEditingController>{};

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    for (final c in answers.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final d = asJson(await Api.I.get('conflicts.ashx'));
      if (mounted) setState(() => open = d.ls('open'));
    } catch (_) {}
  }

  TextEditingController _ctl(int id) => answers.putIfAbsent(id, TextEditingController.new);

  Future<void> _do(Json o, String act) async {
    final id = o.i('id'), text = _ctl(id).text.trim();
    if (act == 'answer' && text.isEmpty) {
      toast(context, 'اكتب الصح الأول');
      return;
    }
    if (act == 'skip' && !await confirm(context, title: 'مش متناقضة؟', body: 'المساعد هيرد من الداتا زي ما هي مكتوبة.', ok: 'أيوه، مش متناقضة', cancel: 'رجوع')) return;
    if (!mounted) return;
    setState(() => busy.add(id));
    try {
      final r = asJson(await Api.I.post('conflicts.ashx', act == 'answer' ? {'id': id, 'answer': text} : {'id': id}, q: {'action': act}));
      if (!mounted) return;
      setState(() {
        open = r.ls('open');
        busy.remove(id);
        answers.remove(id)?.dispose();
      });
      toast(
          context,
          act == 'answer'
              ? 'اتسجّلت في «${r.s('item').isEmpty ? 'تصحيحات صاحب المتجر' : r.s('item')}»، والمساعد هيرد بيها من دلوقتي${r.s('shopNote').isEmpty ? '' : '. ${r.s('shopNote')}'}'
              : act == 'fixed'
                  ? 'تمام، اتقفلت'
                  : 'تمام، مش هتظهر تاني');
      Me.I.reload().ignore();   // the strip on the other screens
      if (act == 'answer') widget.onAnswered();
    } catch (e) {
      if (!mounted) return;
      setState(() => busy.remove(id));
      toast(context, errText(e), error: true);
    }
  }

  // where a value is written: his text (/m/data/:id), «متجري»'s shipping / payment / data, or his instructions to the assistant
  String? _where(Json x) {
    if ((x.s('kind') == 'item' || x.s('kind') == 'fix') && x.i('item') > 0) return '/m/data/${x.i('item')}';
    final l = x.s('link');
    if (l.endsWith('#shop/ship')) return '/m/ship';
    if (l.endsWith('#shop/pay')) return '/m/pay-settings';
    if (l.endsWith('#shop/info')) return '/m/shop-info';
    if (l.endsWith('#settings')) return '/m/assistant?tab=ins';   // the owner's instructions (DataConflicts.cs)
    return null;
  }

  Widget _side(BuildContext context, Json x) {
    final s = Sb.of(context), to = _where(x);
    final line = Text.rich(
      TextSpan(children: [
        TextSpan(text: '«${x.s('said')}»', style: const TextStyle(fontWeight: FontWeight.w700)),
        const TextSpan(text: ' في '),
        TextSpan(text: x.s('title'), style: TextStyle(color: to == null ? s.ink : s.brand, decoration: to == null ? null : TextDecoration.underline, decorationColor: s.brand.withValues(alpha: .4))),
      ]),
      style: TextStyle(color: s.ink, fontSize: 13.5, height: 1.6),
    );
    return Material(
      color: s.card,
      borderRadius: BorderRadius.circular(10),
      child: InkWell(
        borderRadius: BorderRadius.circular(10),
        onTap: to == null
            ? null
            : () async {
                await context.push(to);
                _load();   // he may have fixed it there
              },
        child: Padding(padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 7), child: line),
      ),
    );
  }

  Widget _card(BuildContext context, Json o) {
    final s = Sb.of(context), off = busy.contains(o.i('id'));
    return Container(
      key: ValueKey('cf-${o.i('id')}'),
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(color: s.warn.withValues(alpha: .07), borderRadius: BorderRadius.circular(14), border: Border.all(color: s.warn.withValues(alpha: .35))),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text(o.s('q'), style: const TextStyle(fontWeight: FontWeight.w700, height: 1.5)),
        const SizedBox(height: 6),
        for (final x in o.ls('sides')) Padding(padding: const EdgeInsets.only(bottom: 4), child: _side(context, x)),
        const SizedBox(height: 4),
        Field(_ctl(o.i('id')), 'الصح', hint: o.ls('sides').isEmpty ? 'اكتب الصح' : 'اكتب الصح، مثلًا: ${o.ls('sides').first.s('said')}', multiline: true, maxLength: 600, enabled: !off),
        FilledButton(onPressed: off ? null : () => _do(o, 'answer'), child: const Text('✓ دي الصح')),
        const SizedBox(height: 6),
        Wrap(alignment: WrapAlignment.center, spacing: 8, runSpacing: 6, children: [
          OutlinedButton(onPressed: off ? null : () => _do(o, 'fixed'), child: const Text('صلّحتها بنفسي')),
          OutlinedButton(onPressed: off ? null : () => _do(o, 'skip'), child: Text('مش متناقضة', style: TextStyle(color: s.muted))),
        ]),
      ]),
    );
  }

  /// another page: back to the card's top, the pager sits under it
  void _turn(int to) {
    setState(() => page = to);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) Scrollable.ensureVisible(context, duration: const Duration(milliseconds: 250));
    });
  }

  @override
  Widget build(BuildContext context) {
    final list = open;
    if (list == null || list.isEmpty) return const SizedBox.shrink();
    final pages = (list.length + _perPage - 1) ~/ _perPage;
    if (page >= pages) page = pages - 1;   // the last page emptied
    final shown = list.skip(page * _perPage).take(_perPage).toList();
    return Panel(
      title: '⚠️ حاجات مكتوبة بطريقتين في داتا متجرك (${fmt(list.length)})',
      sub: 'نفس المعلومة مكتوبة بقيمتين مختلفتين، فالمساعد ممكن يقول للزبون حاجة غلط. ولحد ما تقول الصح، بيقول للزبون إنه هيتأكدله منك. '
          'اكتب الصح مرة واحدة، أو افتح المكان الغلط وصلّحه بنفسك.',
      children: [
        LayoutBuilder(builder: (context, box) {
          final two = box.maxWidth >= 620;
          final width = two ? (box.maxWidth - 10) / 2 : box.maxWidth;
          return Wrap(spacing: 10, runSpacing: 10, children: [for (final o in shown) SizedBox(width: width, child: _card(context, o))]);
        }),
        if (pages > 1)
          // a Wrap, so the buttons never run off a narrow phone
          Wrap(alignment: WrapAlignment.center, crossAxisAlignment: WrapCrossAlignment.center, spacing: 14, runSpacing: 6, children: [
            OutlinedButton(onPressed: page > 0 ? () => _turn(page - 1) : null, child: const Text('السابق')),
            Text('${fmt(page + 1)} من ${fmt(pages)}'),
            OutlinedButton(onPressed: page < pages - 1 ? () => _turn(page + 1) : null, child: const Text('التالي')),
          ]),
      ],
    );
  }
}

/// «اكتب نص» from a ready shape (the web's DN_TPL): ?tpl= key → (the chip, the title, the text); ship is also EasyOrders' missing pieces
const _tpls = <String, (String, String, String)>{
  // the products and their prices first (the CRO review, 2026-12-03: no template for them)
  'products': ('🛍️ منتجاتك وأسعارها', 'منتجاتك وأسعارها',
      'كود ___ · ___ (اسم المنتج)\nالسعر: ___ جنيه\nالمقاسات أو الأحجام: ___\nالألوان: ___\nالوصف: ___ (الخامة، المقاس بالظبط، أي حاجة الزبون بيسأل عليها)\nمتاح: أيوه\n\nكود ___ · ___ (اسم المنتج)\nالسعر: ___ جنيه\nالمقاسات أو الأحجام: ___\nالألوان: ___\nالوصف: ___\nمتاح: أيوه\n'),
  'ship': ('🚚 الشحن والتوصيل', 'معلومات الشحن والتوصيل والاسترجاع', _shipTpl),
  'ret': ('↩️ الاستبدال والاسترجاع', 'سياسة الاستبدال والاسترجاع',
      'الاستبدال:\n- خلال ___ يوم من الاستلام\n- شرط المنتج: ___\n- مصاريف الشحن في الاستبدال على: ___\n\nالاسترجاع:\n- خلال ___ يوم من الاستلام\n- الفلوس بترجع خلال ___ يوم، عن طريق: ___\n- منتجات مش بتترجع: ___\n'),
  'faq': ('❓ أسئلة بتتكرر', 'أسئلة بتتكرر وإجاباتها', 'س: ___؟\nج: ___\n\nس: ___؟\nج: ___\n\nس: ___؟\nج: ___\n'),
  'info': ('🕒 المواعيد والتواصل', 'المواعيد والتواصل', 'مواعيد الشغل: من ___ لـ ___، أيام ___\nالعنوان أو الفروع: ___\nرقم التواصل: ___\nطرق الدفع: ___\n'),
};

/// EasyOrders' missing pieces, written once by the owner (the web's EO_SHIP_TPL)
const _shipTpl = 'أسعار الشحن:\n- القاهرة والجيزة: ___\n- الإسكندرية: ___\n- الدلتا والقناة: ___\n- الصعيد: ___\n\n'
    'مدة التوصيل:\n- القاهرة والجيزة: من ___ لـ ___ أيام\n- باقي المحافظات: من ___ لـ ___ أيام\n\n'
    'شركة الشحن: ___\nلو الزبون عايز يتابع شحنته: ___\n\n'
    'الاسترجاع والاستبدال:\n- خلال ___ يوم من الاستلام\n- شرط المنتج: ___\n- مصاريف الشحن في الاسترجاع على: ___\n';

/// /m/data/:id: one part to read, edit or delete; 0 = a new text. Pops true when something changed.
class KnowledgeEditor extends StatefulWidget {
  final int id;
  final String tpl;
  const KnowledgeEditor({super.key, required this.id, this.tpl = ''});
  @override
  State<KnowledgeEditor> createState() => _KnowledgeEditorState();
}

class _KnowledgeEditorState extends State<KnowledgeEditor> {
  final title = TextEditingController(), content = TextEditingController();
  String type = 'text', msg = '';
  bool loading = false;
  Object? error;

  bool get isNew => widget.id == 0;
  bool get readOnly => _synced(type);

  @override
  void initState() {
    super.initState();
    final t = _tpls[widget.tpl];
    if (isNew && t != null) {
      // the first blank chosen, ready to type over (the web's dnTpl)
      title.text = t.$2;
      content.text = t.$3;
      final i = t.$3.indexOf('___');
      content.selection = TextSelection(baseOffset: i, extentOffset: i + 3);
    }
    content.addListener(() {
      if (mounted) setState(() {}); // the character count
    });
    if (!isNew) {
      loading = true;
      _load();
    }
  }

  @override
  void dispose() {
    title.dispose();
    content.dispose();
    super.dispose();
  }

  void _retry() {
    setState(() {
      loading = true;
      error = null;
    });
    _load();
  }

  Future<void> _load() async {
    try {
      final it = asJson(await Api.I.get('knowledge.ashx', q: {'id': '${widget.id}'}));
      if (!mounted) return;
      setState(() {
        title.text = it.s('title');
        content.text = it.s('content');
        type = it.s('type', 'text');
        loading = false;
      });
    } catch (e) {
      if (mounted) {
        setState(() {
          error = e;
          loading = false;
        });
      }
    }
  }

  Future<void> _save() async {
    setState(() => msg = '');
    final t = title.text.trim();
    if (t.isEmpty || content.text.trim().isEmpty) {
      setState(() => msg = 'اكتب عنوان ومحتوى.');
      return;
    }
    if (vagueName(t) &&
        !await confirm(context, title: 'الاسم «$t» مش بيوصف المحتوى', body: 'الأسماء الواضحة بتخلّي المساعد يلاقي المعلومة أسرع.', ok: 'احفظ بالاسم ده برضه', cancel: 'هغيّره')) {
      return;
    }
    try {
      final body = {'title': title.text, 'content': content.text, if (!isNew) 'id': widget.id};
      await Api.I.post('knowledge.ashx', body, q: {'action': isNew ? 'add' : 'update'});
      await Me.I.reload().catchError((_) => <String, dynamic>{});
      if (!mounted) return;
      toast(context, 'اتحفظ ✅ المساعد هيستخدم الداتا الجديدة على طول');
      context.pop(true);
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
      if (e is ApiError && e.status == 507) Me.I.reload().ignore();
    }
  }

  Future<void> _delete() async {
    if (!await confirm(context, title: 'تمسح الملف أو النص ده؟', body: 'مش هينفع ترجعه.', ok: 'امسحه', cancel: 'سيبه', danger: true)) return;
    try {
      await Api.I.post('knowledge.ashx', {'id': widget.id}, q: {'action': 'delete'});
      await Me.I.reload().catchError((_) => <String, dynamic>{});
      if (!mounted) return;
      toast(context, 'اتمسح');
      context.pop(true);
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final head = isNew ? 'إضافة نص' : type == 'shopify' ? 'داتا Shopify' : type == 'easyorders' ? 'داتا EasyOrders' : type == 'woo' ? 'داتا WooCommerce' : type == 'salla' ? 'داتا سلة' : type == 'zid' ? 'داتا Zid' : 'تعديل الداتا';
    Widget body;
    if (loading) {
      body = const Center(child: CircularProgressIndicator());
    } else if (error != null) {
      body = ErrorState(message: errText(error!), onRetry: _retry);
    } else {
      body = ListView(padding: const EdgeInsets.fromLTRB(16, 8, 16, 96), children: [
        if (readOnly)
          Note(
              type == 'shopify'
                  ? '🛍️ الجزء ده بيتسحب من متجرك على Shopify وبيتحدث لوحده. عدّل منتجاتك على Shopify ودوس "حدّث دلوقتي".'
                  : type == 'woo'
                      ? '🟣 الجزء ده بيتسحب من متجرك على WooCommerce وبيتحدث لوحده. عدّل منتجاتك على WooCommerce، والتغيير بيوصلنا لوحده.'
                      : type == 'zid'
                          ? 'الجزء ده بيتسحب من متجرك على Zid وبيتحدث لوحده. عدّل منتجاتك على Zid، والتعديل بيوصل لوحده.'
                      : type == 'salla'
                      ? 'الجزء ده بيتسحب من متجرك على سلة وبيتحدث لوحده. عدّل منتجاتك على سلة، والتعديل بيوصل لوحده.'
                          : 'الجزء ده بيتسحب من متجرك على EasyOrders وبيتحدث لوحده. عدّل منتجاتك على EasyOrders ودوس "حدّث دلوقتي".',
              color: s.info),
        if (readOnly && Me.I.hasShop) ...[const SizedBox(height: 8), ?shopNote(context)],
        const SizedBox(height: 10),
        TextField(
          controller: title,
          readOnly: readOnly,
          maxLength: 200,
          decoration: const InputDecoration(labelText: 'العنوان (اسم واضح بيوصف المحتوى)', hintText: 'مثلًا: أسعار المنتجات ومصاريف الشحن'),
        ),
        const SizedBox(height: 8),
        TextField(
          controller: content,
          readOnly: readOnly,
          autofocus: isNew && widget.tpl.isNotEmpty,
          minLines: 12,
          maxLines: null,
          keyboardType: TextInputType.multiline,
          decoration: const InputDecoration(
            labelText: 'المحتوى',
            alignLabelWithHint: true,
            hintText: 'اكتب أو الصق أي معلومات عن المنتجات، الأسعار، الشحن، الأسئلة الشائعة...\nولكل منتج: الكود، الاسم، السعر، شكله (اللون، الخامة)، المقاسات والألوان.',
          ),
        ),
        const SizedBox(height: 6),
        Text('${fmt(content.text.length)} حرف', style: TextStyle(color: s.muted, fontSize: 12.5)),
        if (msg.isNotEmpty) ...[const SizedBox(height: 8), Msg(msg)],
        const SizedBox(height: 12),
        if (!readOnly)
          Row(children: [
            Expanded(child: BusyButton('حفظ', onPressed: _save)),
            if (!isNew) ...[const SizedBox(width: 8), BusyButton('امسحه', ghost: true, danger: true, onPressed: _delete)],
          ]),
      ]);
    }
    return SbPage(title: head, body: body);
  }
}

/// the parts pulled from Shopify / EasyOrders, read only: on the store's own screen (they left «علّم مساعدك» on 2026-12-02)
class SyncedParts extends StatefulWidget {
  final String type, title;
  const SyncedParts({super.key, required this.type, required this.title});
  @override
  State<SyncedParts> createState() => _SyncedPartsState();
}

class _SyncedPartsState extends State<SyncedParts> {
  List<Json>? items;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    try {
      final d = asJson(await Api.I.get('knowledge.ashx'));
      if (mounted) setState(() => items = d.ls('items').where((it) => it.s('type') == widget.type).toList());
    } catch (_) {}
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final l = items;
    if (l == null || l.isEmpty) return const SizedBox.shrink();
    return Section(title: widget.title, sub: 'بتتحدث لوحدها، ومش بتتعدّل من هنا', children: [
      PagedCards(
        items: l,
        say: (n) => '${fmt(n)} جزء',
        card: (context, it) => CardBox(
          onTap: () => context.push('/m/data/${it.i('id')}'),
          child: Row(children: [
            Icon(Icons.storefront_outlined, size: 20, color: s.muted),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(it.s('title'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
                Text('${fmt(it.i('chars'))} حرف · اتحدثت ${it.s('updated')}', style: TextStyle(color: s.muted, fontSize: 12.5)),
              ]),
            ),
            Text('عرض', style: TextStyle(color: s.brand, fontSize: 13)),
          ]),
        ),
      ),
    ]);
  }
}
