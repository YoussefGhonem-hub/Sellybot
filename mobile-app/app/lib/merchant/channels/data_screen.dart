// «داتا المتجر» (api/knowledge.ashx, KnowledgeHandler.cs), the web's data-panel="data": the tab (MDataScreen, when «متجري» isn't open)
// and /m/data on top. Everything the assistant knows about the store:
//   - this month's use, the data's size, the chat link
//   - the owner's own data: «➕ اكتب نص» (add {title, content}), a file from the phone's files / iCloud / Drive (upload, multipart
//     "file" + "title"): txt, md, csv always, pdf / docx / xlsx when the plan has «files», up to 10 MB
//   - the list; a part opens in /m/data/:id to read, edit (update {id, title, content}) or delete (delete {id}, red)
//   - Shopify / EasyOrders: where each one stands (/m/shopify, /m/easyorders) and the parts pulled from it, read only
//   - when «متجري» is open, one line says the server leaves the Shopify / EasyOrders data out meanwhile (the web doesn't say it)
// /m/data/:id (0 = a new text; ?tpl=ship = EasyOrders' shipping template) is the web's #editor.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../core/sales.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import 'common.dart';

const _icon = {'text': '📝', 'txt': '📄', 'pdf': '📕', 'docx': '📘', 'xlsx': '📗', 'shopify': '🛍️', 'easyorders': '🟢'};
bool _synced(String type) => type == 'shopify' || type == 'easyorders';

/// a name that doesn't say what's inside ("file1.pdf", "مستند جديد"): the web's vagueName
bool vagueName(String t) {
  final v = t.replaceFirst(RegExp(r'\.[a-z0-9]{2,5}$', caseSensitive: false), '').trim();
  if (v.length < 4) return true;
  if (RegExp(r'^[\s_\-().\d]+$').hasMatch(v)) return true;
  return RegExp(r'^(file|files|document|doc|docs|new|scan|scanned|img|image|photo|untitled|copy|data|test|final|book|sheet|ملف|مستند|جديد|صوره|صورة|بيانات|نسخه|نسخة|كتاب|ورقة)[\s_\-().\d]*(\(\d+\))?$',
          caseSensitive: false)
      .hasMatch(v);
}

/// the list itself: the bar's tab (MDataScreen in routes.dart) and /m/data are this inside an SbPage
class DataBody extends StatefulWidget {
  const DataBody({super.key});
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
  void dispose() {
    upTitle.dispose();
    super.dispose();
  }

  Future<Json> _load() async {
    // the parts, and "me" again for the use and the data's size on top (its failure doesn't stop the list)
    final r = await Future.wait<dynamic>([Api.I.get('knowledge.ashx'), Me.I.reload().catchError((_) => <String, dynamic>{})]);
    return asJson(r[0]);
  }

  Future<void> _open(int id, {String tpl = ''}) async {
    final changed = await context.push<bool>('/m/data/$id${tpl.isEmpty ? '' : '?tpl=$tpl'}');
    if (changed == true) await key.currentState?.reload();
  }

  void _upSay(String t, [bool ok = false]) => setState(() {
        upMsg = t;
        upOk = ok;
      });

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
    final ext = f.name.contains('.') ? f.name.split('.').last.toLowerCase() : '';
    if (!const ['txt', 'md', 'csv', 'pdf', 'docx', 'xlsx'].contains(ext)) {
      _upSay('نوع الملف مش مدعوم. المسموح: txt, md, csv, pdf, docx, xlsx');
      return;
    }
    if (!files && const ['pdf', 'docx', 'xlsx'].contains(ext)) {
      _upSay('باقتك بترفع ملفات TXT و CSV، أو اكتب النص بنفسك من «➕ اكتب نص».');
      return;
    }
    setState(() {
      uploading = true;
      progress = null;
    });
    _upSay(ext == 'pdf' ? 'بنقرا الـ PDF بالذكاء الاصطناعي، ممكن ياخد دقيقة… ⏳' : 'بنقرا الملف… ⏳', true);
    final title = upTitle.text.trim();
    try {
      final it = asJson(await Api.I.multipart('knowledge.ashx',
          q: {'action': 'upload'},
          fields: {if (title.isNotEmpty) 'title': title},
          files: {'file': (bytes: f.bytes, name: f.name, mime: _mime(ext))},
          onProgress: (sent, total) {
            if (mounted && total > 0) setState(() => progress = sent / total);
          }));
      if (!mounted) return;
      final note = vagueName(it.s('title')) ? ' 💡 الاسم "${it.s('title')}" مش واضح، افتحه وسمّيه باسم بيوصف محتواه.' : ' افتحه وراجع النص لو حابب.';
      upTitle.clear();
      _upSay('✅ اتضاف "${it.s('title')}" (${fmt(it.i('chars'))} حرف).$note', true);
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
  Widget build(BuildContext context) => LoadView<Json>(key: key, load: _load, builder: (context, d, reload) => _page(context, d));

  Widget _page(BuildContext context, Json d) {
    final s = Sb.of(context);
    final me = Me.I.value;
    final items = d.ls('items');
    final files = items.where((it) => !_synced(it.s('type'))).toList();
    final shop = items.where((it) => it.s('type') == 'shopify').toList();
    final eoItems = items.where((it) => it.s('type') == 'easyorders').toList();
    final canSh = Me.I.can('shopify'), canEo = Me.I.can('easyorders');
    return Items([
      Text('كل اللي المساعد بيعرفه عن متجرك، ومنه بيرد على زباينك', style: TextStyle(color: s.muted)),
      ?shopNote(context),
      _stats(context, me),
      if (canSh || canEo) ...[
        const Text('مصادر الداتا', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
        if (canSh) _source(context, '🛍️', 'متجرك على Shopify', _shopInfo(me), '/m/shopify'),
        if (canEo) _source(context, '🟢', 'متجرك على EasyOrders', _eoInfo(me), '/m/easyorders'),
        Text('⚖️ لو نفس المعلومة موجودة في ملفاتك وفي متجرك (Shopify أو EasyOrders) ومختلفة، المساعد بياخد بكلام ملفاتك. ولو مش موجودة في ملفاتك، بياخدها من متجرك.',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
      ],
      _add(context),
      Section(
        title: '📁 الداتا اللي ضفتها${files.isNotEmpty ? ' (${fmt(files.length)})' : ''}',
        sub: files.isNotEmpty ? 'دوس على أي جزء عشان تشوفه أو تعدّله' : null,
        children: files.isEmpty
            ? [
                CardBox(
                    child: Text(
                        'لسه مفيش ملفات. ارفع ملف أو اكتب نص فيه المنتجات والأسعار والشحن والأسئلة الشائعة، والمساعد هيرد منها.${shop.isNotEmpty ? ' (المساعد بيرد دلوقتي من داتا Shopify بس.)' : eoItems.isNotEmpty ? ' (المساعد بيرد دلوقتي من داتا EasyOrders بس.)' : ''}',
                        style: TextStyle(color: s.muted, height: 1.55))),
              ]
            : [for (final it in files) _item(context, it)],
      ),
      if (shop.isNotEmpty)
        Section(title: '🛍️ الداتا اللي اتسحبت من Shopify', sub: 'بتتحدث لوحدها، ومش بتتعدّل من هنا', children: [for (final it in shop) _item(context, it)]),
      if (eoItems.isNotEmpty)
        Section(title: '🟢 الداتا اللي اتسحبت من EasyOrders', sub: 'بتتحدث لوحدها، ومش بتتعدّل من هنا', children: [for (final it in eoItems) _item(context, it)]),
    ]);
  }

  Widget _stats(BuildContext context, Json me) {
    final mu = me.m('usage'), kn = me.m('knowledge'), pl = me.m('plan');
    final pctUsed = mu.n('pct').round();
    final hint = mu.b('trial')
        ? (mu.b('trialEnded') ? (noSales ? 'التجربة المجانية خلصت، والمساعد واقف' : 'التجربة المجانية خلصت، اشترك في باقة عشان المساعد يرجع يرد') : 'فاضل ${fmt(mu.i('msgLeft'))} رسالة من ${fmt(mu.i('msgLimit'))} في التجربة المجانية')
        : pl.b('expired')
            ? (noSales ? 'الباقة خلصت، والمساعد واقف' : 'الباقة خلصت، جدّدها عشان المساعد يرجع يرد')
            : 'فاضل حوالي ${fmt(mu.i('msgLeft'))} رسالة في باقتك';
    final dpct = kn.n('maxChars') > 0 ? (kn.n('chars') * 100 / kn.n('maxChars')).round().clamp(0, 100) : 0;
    final s = Sb.of(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      KpiGrid([
        Kpi(label: 'الاستهلاك الشهر ده', value: 'استخدمت ${fmt(mu.b('trial') ? mu.i('trialUsed') : mu.i('messages'))} رسالة', sub: '${pctUsed >= 80 ? '⚠️ ' : ''}$hint', color: pctUsed >= 80 ? s.err : null),
        Kpi(
            label: 'حجم داتا المتجر',
            value: fmtSize(kn.n('chars')),
            sub: 'من أصل ${fmtSize(kn.n('maxChars'))} · ${kn.s('mode') == 'search' ? '🔎 وضع البحث: الداتا كبيرة، فالمساعد بيدوّر فيها مع كل سؤال' : 'كل الداتا بتتقري مع كل سؤال'}'),
      ]),
      const SizedBox(height: 8),
      UsageBar(dpct.toDouble()),
      const SizedBox(height: 12),
      Text('لينك الشات بتاعك', style: TextStyle(color: s.muted, fontSize: 13)),
      const SizedBox(height: 4),
      CopyBox(chatLink(), share: true),
    ]);
  }

  String _shopInfo(Json me) {
    final sh = me.m('shopify');
    if (sh.s('domain').isEmpty) return 'مش مربوط · اربطه في دقايق';
    if (sh.s('status').startsWith('⚠️')) return '⚠️ مربوط، بس آخر تحديث فشل';
    return '${sh.b('full') ? 'ربط كامل' : 'ربط سريع'} · ${sh.s('status')}${sh.s('syncedAt').isNotEmpty ? ' · ${ago(sh.s('syncedAt'))}' : ''}';
  }

  String _eoInfo(Json me) {
    final eo = me.m('easyorders');
    if (!eo.b('connected')) return 'مش مربوط · اربطه بضغطة';
    if (eo.s('status').startsWith('⚠️')) return '⚠️ مربوط، بس آخر تحديث فشل';
    return '${eo.s('status', 'مربوط')}${eo.s('syncedAt').isNotEmpty ? ' · ${ago(eo.s('syncedAt'))}' : ''}';
  }

  Widget _source(BuildContext context, String icon, String title, String info, String path) {
    final s = Sb.of(context);
    return CardBox(
      onTap: () async {
        await context.push(path);
        if (mounted) await key.currentState?.reload();
      },
      child: Row(children: [
        Text(icon, style: const TextStyle(fontSize: 22)),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(title, style: const TextStyle(fontWeight: FontWeight.w700)),
            Text(info, style: TextStyle(color: s.muted, fontSize: 13)),
          ]),
        ),
        Icon(Icons.chevron_left_rounded, color: s.muted),
      ]),
    );
  }

  Widget _add(BuildContext context) {
    final s = Sb.of(context);
    final files = Me.I.can('files');
    return Panel(
      title: 'ضيف داتا جديدة',
      sub: 'ارفع ملف أو اكتب نص: منتجات، أسعار، شحن، أسئلة شائعة، أي حاجة عايز المساعد يعرفها.',
      children: [
        Field(upTitle, 'اسم واضح للملف اللي هترفعه (اختياري)', hint: 'مثلًا: كتالوج المنتجات والأسعار 2026', maxLength: 200, helper: 'لو فاضي هنستخدم اسم الملف'),
        Row(children: [
          Expanded(child: FilledButton.icon(onPressed: uploading ? null : _upload, icon: const Icon(Icons.attach_file_rounded), label: const Text('📎 اختار ملف'))),
          const SizedBox(width: 8),
          Expanded(child: OutlinedButton(onPressed: () => _open(0), child: const Text('➕ اكتب نص'))),
        ]),
        Text(files ? 'TXT · CSV · PDF · Word (.docx) · Excel (.xlsx) — لحد 10 ميجا، من ملفات الموبايل أو iCloud أو Drive' : 'TXT · CSV — لحد 10 ميجا، من ملفات الموبايل أو iCloud أو Drive',
            style: TextStyle(color: s.muted, fontSize: 12.5)),
        if (uploading) LinearProgressIndicator(value: progress != null && progress! < 1 ? progress : null),
        if (upMsg.isNotEmpty) Msg(upMsg, ok: upOk),
        const Expand(
          title: '📝 مهم: اكتب تفاصيل كل منتج',
          child: Text('إحنا مش بنحفظ صور منتجاتك، حتى لو جوه الملف: المساعد بيعرف منتجاتك من الوصف اللي انت بتكتبه بس. فلما زبون يبعت صورة منتج ويسأل «بكام؟»، المساعد بيقارن الصورة بالوصف ده.\n'
              'كل ما تكتب لكل منتج الكود والاسم والسعر وشكله (اللون، الخامة، أي تفصيلة مميزة) والمقاسات والألوان المتاحة، كل ما المساعد يلاقي المنتج الصح أسرع ويرد صح.\n\n'
              '❌ كده مش كفاية: فستان أسود – 350 ج\n'
              '✅ كده المساعد يلاقيه على طول: كود 105 · فستان «ليلى» · 350 ج.م. فستان سواريه أسود طويل، كُم شيفون طويل، حزام دهبي على الوسط، قماش كريب. المقاسات: S – M – L – XL · الألوان: أسود، كحلي\n\n'
              'في Excel خلّي لكل حاجة عمود: الكود · الاسم · السعر · الوصف · المقاسات · الألوان.\n'
              '💡 اكتب نفس الكود على صور المنتجات اللي بتنزّلها في الستوري والبوستات. لو زبون بعتلك سكرين شوت منها على الواتساب، المساعد بيقرا الكود من الصورة ويعرف المنتج على طول.',
              style: TextStyle(height: 1.6, fontSize: 13.5)),
        ),
        const Expand(
          title: '💡 إزاي تسمّي ملفاتك عشان المساعد يلاقي المعلومة أسرع؟',
          child: Text('سمّي كل ملف أو نص باسم بيوصف اللي جواه، مثلًا "أسعار منتجات التنظيف - نوفمبر 2026" أو "سياسة الشحن والاسترجاع" بدل "file1.pdf" أو "مستند جديد". ولو المعلومة اتغيرت، عدّل الملف القديم بدل ما ترفع نسخة جديدة جنبه.',
              style: TextStyle(height: 1.6, fontSize: 13.5)),
        ),
      ],
    );
  }

  Widget _item(BuildContext context, Json it) {
    final s = Sb.of(context);
    final type = it.s('type'), synced = _synced(type);
    return CardBox(
      onTap: () => _open(it.i('id')),
      child: Row(children: [
        Text(_icon[type] ?? '📄', style: const TextStyle(fontSize: 22)),
        const SizedBox(width: 10),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(it.s('title'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600)),
            if (!synced && vagueName(it.s('title'))) Padding(padding: const EdgeInsets.only(top: 3), child: Pill('⚠️ غيّر الاسم لاسم أوضح', color: s.warn)),
            Text('${fmt(it.i('chars'))} حرف · ${it.s('fileName').isNotEmpty ? '${it.s('fileName')} · ' : ''}${synced ? 'اتحدثت ' : 'آخر تعديل '}${it.s('updated')}',
                style: TextStyle(color: s.muted, fontSize: 12.5)),
          ]),
        ),
        Text(synced ? 'عرض' : 'عرض / تعديل', style: TextStyle(color: s.brand, fontSize: 13)),
      ]),
    );
  }
}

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
    if (isNew && widget.tpl == 'ship') {
      // the first blank chosen, ready to type over (the web's eoShipTpl)
      title.text = 'معلومات الشحن والتوصيل والاسترجاع';
      content.text = _shipTpl;
      final i = _shipTpl.indexOf('___');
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
    if (!await confirm(context, title: 'تمسح الجزء ده؟', body: 'مش هينفع ترجعه.', ok: 'امسحه', cancel: 'سيبه', danger: true)) return;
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
    final head = isNew ? 'إضافة نص' : type == 'shopify' ? 'داتا Shopify' : type == 'easyorders' ? 'داتا EasyOrders' : 'تعديل الداتا';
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
            if (!isNew) ...[const SizedBox(width: 8), BusyButton('امسح الجزء ده', ghost: true, danger: true, onPressed: _delete)],
          ]),
      ]);
    }
    return SbPage(title: head, body: body);
  }
}
