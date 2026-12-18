// «🔢 السيريالات والضمان» (Serials.cs, api/serials.ashx; the web's serials.js): optional. Each piece's serial with its product, supplier,
// the day it was bought and sold, to whom, and its warranty; typed one by one or from an Excel. The assistant reads a serial a customer
// sends (or its picture) and tells the store about a broken piece with its supplier. 10 a page from the server, search and the 3 filters.
//   /m/serials
import 'package:material_ui/material_ui.dart';

import '../../features/wa/widgets.dart' show PageNav;
import '../../ui/files.dart';
import '../../ui/kit.dart';

class SerialsScreen extends StatefulWidget {
  const SerialsScreen({super.key});
  @override
  State<SerialsScreen> createState() => _SerialsScreenState();
}

const _filters = {'all': 'الكل', 'stock': 'في المخزن', 'sold': 'اتباعت'};

String _day(String iso) {
  final p = iso.split('-');
  return p.length == 3 ? arDigits('${int.tryParse(p[2]) ?? p[2]}/${int.tryParse(p[1]) ?? p[1]}/${p[0]}') : iso;
}

String _local(String p) => p.length == 12 && p.startsWith('20') ? '0${p.substring(2)}' : p.isEmpty ? '' : '+$p';

class _SerialsScreenState extends State<SerialsScreen> {
  Json? d;
  Object? err;
  int page = 1;
  String f = 'all', q = '';
  bool busy = false;

  Map<String, String> get _q => {'page': '$page', 'f': f, 'q': q};

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => busy = true);
    try {
      final r = asJson(await Api.I.get('serials.ashx', q: _q));
      if (mounted) {
        setState(() {
          d = r;
          err = null;
          page = r.i('page', 1);
        });
      }
    } catch (e) {
      if (mounted) setState(() => err = e);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> _upload() async {
    final file = await pickFile(context, exts: ['xlsx', 'csv'], maxMB: 5);
    if (file == null || !mounted) return;
    toast(context, 'بنقرا الملف…');
    try {
      final r = asJson(await Api.I.multipart('serials.ashx', q: {'action': 'import'}, files: {
        'file': (bytes: file.bytes, name: file.name, mime: file.name.toLowerCase().endsWith('.csv') ? 'text/csv' : 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet')
      }));
      final x = r.m('import');
      if (!mounted) return;
      setState(() {
        d = r;
        f = 'all';
        q = '';
        page = 1;
      });
      final bad = x.l('bad').map((e) => '$e').join('\n');
      await confirm(context,
          title: 'خلص رفع الملف ✅',
          body: 'اتضاف ${fmt(x.i('added'))} واتحدّث ${fmt(x.i('updated'))}${x.i('skipped') > 0 ? '، واتساب ${fmt(x.i('skipped'))} صف ناقص.${bad.isEmpty ? '' : '\n$bad'}' : '.'}',
          ok: 'تمام', cancel: 'رجوع');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _edit([Json? it]) async {
    final r = await showModalBottomSheet<Json>(context: context, isScrollControlled: true, useSafeArea: true, builder: (_) => _Form(it: it ?? const {}, q: _q));
    if (r != null && mounted) {
      setState(() => d = r);
      toast(context, it == null ? 'اتسجّل ✅' : 'اتعدّل ✅');
    }
  }

  Future<void> _del(Json it) async {
    if (!await confirm(context, title: 'تمسح القطعة دي؟', body: 'السيريال «${it.s('serial')}» هيتمسح، والمساعد مش هيعرفه تاني.', ok: 'امسح', cancel: 'سيبها', danger: true)) return;
    try {
      final r = asJson(await Api.I.post('serials.ashx', {'ids': [it['id']]}, q: {..._q, 'action': 'delete'}));
      if (mounted) {
        setState(() => d = r);
        toast(context, 'اتمسح ✅');
      }
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), v = d;
    return SbPage(
      title: 'السيريالات والضمان',
      actions: [
        PopupMenuButton<String>(
          tooltip: 'Excel',
          icon: const Icon(Icons.table_view_rounded),
          onSelected: (k) {
            if (k == 'up') _upload();
            if (k == 'tpl') shareDownload(context, Api.I.bytes('serials.ashx', q: {'template': '1'}), name: 'sellybot-serials-template.xlsx');
            if (k == 'all') shareDownload(context, Api.I.bytes('serials.ashx', q: {'export': '1'}), name: 'sellybot-serials.xlsx');
          },
          itemBuilder: (_) => [
            const PopupMenuItem(value: 'up', child: Text('⬆️ ارفع Excel')),
            const PopupMenuItem(value: 'tpl', child: Text('📄 نزّل النموذج')),
            if (v != null && v.i('every') > 0) const PopupMenuItem(value: 'all', child: Text('📥 نزّل الكل')),
          ],
        ),
      ],
      fab: FloatingActionButton.extended(onPressed: () => _edit(), icon: const Icon(Icons.add_rounded), label: const Text('ضيف سيريال')),
      body: v == null
          ? (err != null ? ErrorState(message: errText(err!), onRetry: _load) : const Center(child: CircularProgressIndicator()))
          : RefreshIndicator(
              onRefresh: _load,
              child: ListView(padding: const EdgeInsets.fromLTRB(0, 12, 0, 96), children: [
                if (v.i('every') == 0)
                  const Padding(
                    padding: EdgeInsets.symmetric(horizontal: 16),
                    child: Note(
                        'اختياري: لو بتبيع قطع ليها سيريال (موبايلات، أجهزة، إلكترونيات)، سجّل كل قطعة بالمورد بتاعها. لما زبون يبعت السيريال أو صورته، المساعد يقوله المنتج والضمان، ولو القطعة فيها مشكلة يبلّغك فورًا على الواتساب ومعاها اسم المورد. الزبون مابيعرفش اسم المورد.',
                        icon: '🔢'),
                  ),
                Padding(
                  padding: const EdgeInsets.fromLTRB(16, 12, 16, 8),
                  child: SearchBox(
                      hint: 'دوّر بالسيريال أو المنتج أو المورد أو الزبون',
                      initial: q,
                      delay: const Duration(milliseconds: 350),
                      onChanged: (t) {
                        q = t.trim();
                        page = 1;
                        _load();
                      }),
                ),
                Chips<String>(
                  values: _filters.keys.toList(),
                  selected: f,
                  label: (k) => _filters[k]!,
                  count: (k) => v.m('counts').i(k),
                  onSelect: (k) {
                    f = k;
                    page = 1;
                    _load();
                  },
                ),
                const SizedBox(height: 10),
                if (v.l('items').isEmpty)
                  EmptyState(v.i('every') > 0 ? 'مفيش سيريالات بالبحث ده.' : 'لسه مفيش سيريالات. دوس «ضيف سيريال» أو ارفع ملف Excel من فوق.', icon: '🔢'),
                for (final it in v.l('items').map(asJson))
                  Padding(padding: const EdgeInsets.fromLTRB(16, 0, 16, 10), child: _card(context, s, it)),
                PageNav(
                    page: v.i('page', 1),
                    pages: v.i('pages', 1),
                    total: v.i('total'),
                    say: (n) => '${fmt(n)} سيريال',
                    onGo: (p) {
                      if (busy) return;
                      page = p;
                      _load();
                    }),
              ]),
            ),
    );
  }

  Widget _card(BuildContext context, Sb s, Json it) {
    final w = it.s('warranty');
    final lines = <String>[
      if (it.s('supplier').isNotEmpty) '🏭 المورد: ${it.s('supplier')}${it.s('bought').isNotEmpty ? ' · اتشرت ${_day(it.s('bought'))}' : ''}'
      else if (it.s('bought').isNotEmpty) 'اتشرت ${_day(it.s('bought'))}',
      if (it.s('sold').isNotEmpty)
        '🧾 اتباعت ${_day(it.s('sold'))}${it.s('customer').isNotEmpty ? ' لـ ${it.s('customer')}' : ''}${it.s('phone').isNotEmpty ? ' ${_local(it.s('phone'))}' : ''}${it.s('order').isNotEmpty ? ' · أوردر ${it.s('order')}' : ''}',
      if (it.s('note').isNotEmpty) '📝 ${it.s('note')}',
    ];
    return CardBox(
      onTap: () => _edit(it),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          Expanded(
              child: Text(it.s('serial'),
                  textDirection: TextDirection.ltr, textAlign: TextAlign.right, style: const TextStyle(fontFamily: 'monospace', fontWeight: FontWeight.w700))),
          IconButton(tooltip: 'امسح', icon: Icon(Icons.delete_outline_rounded, color: s.err), onPressed: () => _del(it)),
        ]),
        Text(it.s('product'), style: const TextStyle(fontWeight: FontWeight.w600)),
        if (w == 'on' || w == 'off' || it.s('sold').isEmpty)
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: Pill(w == 'on' ? 'الضمان لحد ${_day(it.s('until'))}' : w == 'off' ? 'الضمان خلص ${_day(it.s('until'))}' : 'في المخزن',
                color: w == 'on' ? s.ok : w == 'off' ? s.err : s.muted),
          ),
        for (final l in lines) Padding(padding: const EdgeInsets.only(top: 4), child: Text(l, style: TextStyle(color: s.muted, fontSize: 12.5))),
      ]),
    );
  }
}

class _Form extends StatefulWidget {
  final Json it;
  final Map<String, String> q;
  const _Form({required this.it, required this.q});
  @override
  State<_Form> createState() => _FormState();
}

class _FormState extends State<_Form> {
  late final c = {
    for (final k in ['serial', 'product', 'supplier', 'bought', 'sold', 'months', 'order', 'customer', 'phone', 'note'])
      k: TextEditingController(text: k == 'phone' ? _local(widget.it.s('phone')) : widget.it[k] == null ? '' : '${widget.it[k]}')
  };
  String msg = '';

  @override
  void dispose() {
    for (final x in c.values) {
      x.dispose();
    }
    super.dispose();
  }

  Future<void> _date(String k) async {
    final now = DateTime.now(), cur = DateTime.tryParse(c[k]!.text);
    final p = await showDatePicker(context: context, initialDate: cur ?? now, firstDate: DateTime(2000), lastDate: now.add(const Duration(days: 1)));
    if (p != null) setState(() => c[k]!.text = '${p.year}-${p.month.toString().padLeft(2, '0')}-${p.day.toString().padLeft(2, '0')}');
  }

  Widget _dateField(String k, String label) => TextField(
        controller: c[k],
        readOnly: true,
        onTap: () => _date(k),
        decoration: InputDecoration(
            labelText: label,
            suffixIcon: c[k]!.text.isEmpty
                ? const Icon(Icons.event_rounded)
                : IconButton(icon: const Icon(Icons.close_rounded), tooltip: 'امسح التاريخ', onPressed: () => setState(() => c[k]!.text = ''))),
      );

  Future<void> _save() async {
    setState(() => msg = '');
    if (c['serial']!.text.trim().isEmpty || c['product']!.text.trim().isEmpty) {
      setState(() => msg = 'اكتب السيريال والمنتج.');
      return;
    }
    try {
      final r = asJson(await Api.I.post('serials.ashx', {'id': widget.it['id'] ?? 0, for (final e in c.entries) e.key: e.value.text.trim()}, q: {...widget.q, 'action': 'save'}));
      if (mounted) Navigator.pop(context, r);
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
      child: SingleChildScrollView(
        padding: const EdgeInsets.fromLTRB(16, 16, 16, 20),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text(widget.it['id'] == null ? 'سيريال جديد' : 'تعديل القطعة', style: Theme.of(context).textTheme.titleLarge),
          const SizedBox(height: 4),
          Text('السيريال والمنتج بس اللي لازمين. لو كتبت رقم أوردر من «متجري»، اسم الزبون وموبايله وتاريخ البيع بيتملوا لوحدهم.', style: TextStyle(color: s.muted, fontSize: 13)),
          const SizedBox(height: 8),
          Field(c['serial']!, 'السيريال *', hint: 'مثلًا 356789104512345', maxLength: 80, dir: TextDirection.ltr),
          Field(c['product']!, 'المنتج *', hint: 'مثلًا iPhone 15 Pro 256GB', maxLength: 200),
          Field(c['supplier']!, 'المورد', hint: 'اسم المورد اللي جبتها منه', maxLength: 120),
          Row(children: [Expanded(child: _dateField('bought', 'تاريخ الشرا')), const SizedBox(width: 10), Expanded(child: _dateField('sold', 'تاريخ البيع'))]),
          const SizedBox(height: 8),
          Field(c['months']!, 'الضمان بالشهور', hint: 'مثلًا 12', keyboard: TextInputType.number, maxLength: 3),
          Field(c['order']!, 'رقم الأوردر', maxLength: 40),
          Field(c['customer']!, 'اسم الزبون', maxLength: 120),
          Field(c['phone']!, 'موبايل الزبون', keyboard: TextInputType.phone, maxLength: 20, dir: TextDirection.ltr),
          Field(c['note']!, 'ملاحظة', multiline: true, maxLength: 300),
          if (msg.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Text(msg, style: TextStyle(color: s.err))),
          const SizedBox(height: 10),
          BusyButton('حفظ', onPressed: _save, expand: true),
        ]),
      ),
    );
  }
}
