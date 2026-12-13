// «📏 حجم الشحنات» (the web's ship-size.js, CarrierSize.cs, api/ship-size.ashx): a shipping company sometimes writes a parcel down bigger or
// heavier than the merchant sent it and charges more. Sellybot compares, tells the owner on WhatsApp, and lists them here: each linked company's
// WhatsApp switch and the owner's prices for each size (or kilo), «ارفع كشف الحساب» (the company's statement, Excel or CSV), the parcels written
// down bigger (copy the message, «خلاص، شيلها»). Opened from «متجري»'s «الشحن» (src shop) and the Shopify / EasyOrders «🚚 شركات الشحن».
import 'package:material_ui/material_ui.dart';

import '../../ui/files.dart';
import '../../ui/kit.dart';
import '../base/paged_rows.dart';
import 'common.dart';

const _em = {'bosta': '🔴', 'shipblu': '🔵', 'jt': '🟥', 'aramex': '🟧'};
const _step = {'S': 'Small', 'M': 'Medium', 'L': 'Large', 'XL': 'X-Large', 'LB': 'Light Bulky', 'HB': 'Heavy Bulky'};

/// a shipments list's row (its «size»): «📏 إنت بعته «Small»، وبوسطة سجّلته «Large» · زوّد عليك 25 ج.م»
String shipSizeLine(Json z, String company) {
  final t = z.s('kind') == 'fee'
      ? 'مصاريف الشحن بقت ${z.s('now')} بدل ${z.s('decl')}'
      : '${z.s('kind') == 'kg' ? 'إنت بعته بوزن' : 'إنت بعته'} «${z.s('decl')}»، و$company سجّلته «${z.s('now')}»';
  final x = z['extra'];
  return '📏 $t${x == null ? '' : '${z.b('sure') ? ' · زوّد عليك ' : ' · حوالي '}${money(z.n('extra'))}'}';
}

/// the entry under the shipments: opens the screen
class ShipSizeEntry extends StatelessWidget {
  final String src; // shop | shopify | eo
  const ShipSizeEntry({super.key, required this.src});
  @override
  Widget build(BuildContext context) => CardBox(
        child: InkWell(
          onTap: () => openPage(context, ShipSizeScreen(src: src)),
          child: Row(children: [
            const Text('📏', style: TextStyle(fontSize: 22)),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                const Text('حجم الشحنات', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                Text('لو شركة الشحن سجّلت شحنة أكبر من اللي بعته بنقولك، وتقدر ترفع كشف حسابها', style: TextStyle(color: Sb.of(context).muted, fontSize: 12.5, height: 1.5)),
              ]),
            ),
            const Icon(Icons.chevron_left_rounded),
          ]),
        ),
      );
}

class ShipSizeScreen extends StatefulWidget {
  final String src;
  const ShipSizeScreen({super.key, required this.src});
  @override
  State<ShipSizeScreen> createState() => _ShipSizeScreenState();
}

class _ShipSizeScreenState extends State<ShipSizeScreen> {
  Json? p, last;
  String err = '';
  final fees = <String, TextEditingController>{};

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    for (final c in fees.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final d = asJson(await Api.I.get('ship-size.ashx', q: {'src': widget.src}));
      if (mounted) setState(() { p = d; err = ''; });
    } catch (e) {
      if (mounted) setState(() => err = errText(e));
    }
  }

  Future<void> _post(Json body) async {
    final d = asJson(await Api.I.post('ship-size.ashx', {'src': widget.src, ...body}));
    if (mounted) setState(() => p = d);
  }

  TextEditingController _fee(String c, String k, Json f) => fees.putIfAbsent('$c:$k', () => TextEditingController(text: f[k] == null ? '' : fmt(f.n(k), 2).replaceAll(RegExp(r'[٬,]'), '')));

  Future<void> _upload() async {
    final f = await pickFile(context, exts: ['xlsx', 'csv'], maxMB: 5);
    if (f == null || !mounted) return;
    try {
      final r = asJson(await Api.I.multipart('ship-size.ashx', fields: {'src': widget.src}, files: {
        'file': (bytes: f.bytes, name: f.name, mime: f.name.toLowerCase().endsWith('.csv') ? 'text/csv' : 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'),
      }));
      if (!mounted) return;
      setState(() => last = r);
      await _load();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  String _parcels(int n) => plural(n, 'شحنة واحدة', 'شحنتين', 'شحنات', 'شحنة');

  Widget _company(BuildContext context, Json k) {
    final s = Sb.of(context), id = k.s('id'), f = k.m('fees'), size = k.s('kind') == 'size';
    final steps = size ? k.l('steps').map((e) => '$e').toList() : ['kg'];
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('${_em[id] ?? '🚚'} ${k.s('name')}', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
        Text(size ? 'بنقارن حجم الشحنة (Small / Medium / Large ...) والمصاريف.' : 'بنقارن وزن الشحنة بالكيلو.', style: TextStyle(color: s.muted, fontSize: 13)),
        SwitchRow(
          title: 'ابعتلي على الواتساب',
          sub: 'لما ${k.s('name')} تسجّل شحنة أكبر من اللي بعته',
          value: k.b('on'),
          onChanged: (v) async {
            try {
              await _post({'a': 'set', 'c': id, 'on': v});
              if (mounted) toast(this.context, v ? 'هنبعتلك ✓' : 'مش هنبعتلك، وهتلاقيها هنا بس.');
            } catch (e) {
              if (mounted) toast(this.context, errText(e), error: true);
            }
          },
        ),
        Expand(
          title: '💰 أسعار ${k.s('name')} عندك (اختياري)',
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            for (final st in steps)
              Padding(
                padding: const EdgeInsets.only(bottom: 8),
                child: Field(_fee(id, st, f), st == 'kg' ? 'كل كيلو زيادة عندهم بكام؟' : (id == 'shipblu' && st == 'XL' ? 'Extra Large' : _step[st] ?? st),
                    suffix: 'ج.م', keyboard: const TextInputType.numberWithOptions(decimal: true), dir: TextDirection.ltr),
              ),
            Text('عشان نقولك الفرق بالجنيه. لو ${k.s('name')} نفسها قالت المصاريف، بنحسب برقمها هي.', style: TextStyle(color: s.muted, fontSize: 12.5)),
            const SizedBox(height: 8),
            BusyButton('احفظ الأسعار', ghost: true, onPressed: () async {
              final o = <String, double>{};
              for (final st in steps) {
                final v = double.tryParse(latinDigits(fees['$id:$st']?.text ?? '').replaceAll(',', '.').trim());
                if (v != null && v > 0) o[st] = v;
              }
              try {
                await _post({'a': 'set', 'c': id, 'fees': o});
                if (mounted) toast(this.context, 'اتحفظت ✓');
              } catch (e) {
                if (mounted) toast(this.context, errText(e), error: true);
              }
            }),
          ]),
        ),
      ]),
    );
  }

  Widget _row(BuildContext context, Json x) {
    final s = Sb.of(context);
    final extra = x['extra'] == null ? (x.s('kind') == 'fee' ? '' : 'ممكن يزوّد عليك المصاريف') : x.b('sure') ? 'زوّد عليك ${money(x.n('extra'))}' : 'حوالي ${money(x.n('extra'))} زيادة';
    final what = x.s('kind') == 'fee'
        ? 'مصاريف الشحن كانت ${x.s('decl')} وبقت ${x.s('now')}'
        : '${x.s('kind') == 'kg' ? 'إنت بعته بوزن' : 'إنت بعته'} «${x.s('decl')}»، و${x.s('cName')} سجّلته «${x.s('now')}»';
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(child: Text('أوردر ${x.s('name')}${x.s('customer').isNotEmpty ? ' · ${x.s('customer')}' : ''}', style: const TextStyle(fontWeight: FontWeight.w700))),
          if (extra.isNotEmpty) Pill(extra, color: s.warn),
        ]),
        Padding(padding: const EdgeInsets.only(top: 4), child: Text(what, style: const TextStyle(height: 1.6))),
        Text('${_em[x.s('c')] ?? '🚚'} ${x.s('cName')}${x.s('tracking').isNotEmpty ? ' · ${x.s('tracking')}' : ''}${x.s('from') == 'sheet' ? ' · من كشف الحساب' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5)),
        Wrap(spacing: 6, children: [
          TextButton(onPressed: () => copyText(context, '${x.s('text')}${x.s('tracking').isNotEmpty ? '\nرقم التتبع: ${x.s('tracking')}' : ''}', 'اتنسخت ✓'), child: const Text('📋 انسخ الرسالة')),
          TextButton(
            onPressed: () async {
              try {
                await _post({'a': 'hide', 'id': x.i('id')});
                if (!mounted) return;
                setState(() => last?['list'] = last!.ls('list').where((y) => y.i('id') != x.i('id')).toList());
                toast(this.context, 'اتشالت.');
              } catch (e) {
                if (mounted) toast(this.context, errText(e), error: true);
              }
            },
            child: const Text('خلاص، شيلها'),
          ),
        ]),
      ]),
    );
  }

  Widget _result(Json r) {
    final l = r.ls('list');
    final t = [
      'راجعنا الكشف: ${_parcels(r.i('matched'))} من شحناتك${l.isNotEmpty ? '، منهم ${_parcels(l.length)} اتسجّلت أكبر من اللي بعته.' : '، ومفيش ولا واحدة اتسجّلت أكبر 👌'}',
      if (r.i('compared') < r.i('matched')) '${_parcels(r.i('matched') - r.i('compared'))} ماكانش عندنا حجمها وقت ما بعتها، فمقدرناش نقارنها.',
      if (r.i('other') > 0) '${_parcels(r.i('other'))} في الكشف مش من الشحنات اللي بنتابعها هنا.',
      if (r.i('told') > 0) 'بعتنالك اللي لقيناه على الواتساب.',
    ].join('\n');
    return Note(t, icon: '📄');
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), links = p?.ls('links') ?? const <Json>[], list = p?.ls('list') ?? const <Json>[];
    return SbPage(
      title: '📏 حجم الشحنات',
      body: err.isNotEmpty
          ? ErrorState(message: err, onRetry: _load)
          : p == null
              ? const Center(child: CircularProgressIndicator())
              : RefreshIndicator(
                  onRefresh: _load,
                  child: Items([
                    const Hint('ساعات شركة الشحن بتسجّل الشحنة أكبر أو أتقل من اللي بعته، وبتحاسبك عليها أكتر. إحنا بنقارن اللي بعته باللي الشركة سجّلته، ولو فيه فرق بنبعتلك على الواتساب برقم الأوردر عشان تكلّمهم.'),
                    Text('🔎 بنشوف الحجم والوزن والمصاريف كل ما نسأل الشركة عن الشحنة، ومرة أخيرة بعد ما تتسلّم.\n📄 لو الشركة مش بتقولنا الحجم، ارفع «كشف الحساب» بتاعها وإحنا نراجعه.',
                        style: TextStyle(color: s.muted, fontSize: 13, height: 1.7)),
                    if (links.isEmpty) EmptyState('اربط شركة شحن الأول، وبعدها هنبدأ نقارن.', icon: '🚚'),
                    for (final k in links) _company(context, k),
                    if (links.isNotEmpty)
                      CardBox(
                        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                          const Text('📄 ارفع كشف الحساب', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                          Text('ملف Excel (xlsx) أو CSV من حسابك عند شركة الشحن. لازم يبقى فيه رقم الشحنة، والحجم أو الوزن أو مصاريف الشحن.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
                          const SizedBox(height: 8),
                          BusyButton('اختار الملف وراجعه', icon: Icons.upload_file_rounded, onPressed: _upload),
                          if (last != null) ...[const SizedBox(height: 8), _result(last!)],
                        ]),
                      ),
                    SubHead('شحنات اتسجّلت أكبر${list.isNotEmpty ? ' (${fmt(list.length)})' : ''}'),
                    if (list.isEmpty)
                      EmptyState('مفيش ولا شحنة اتسجّلت أكبر من اللي بعته 👌${p!.i('checked') > 0 ? '\n(قارنّا ${_parcels(p!.i('checked'))})' : ''}', icon: '📏')
                    else
                      PagedRows<Json>(items: list, gap: 12, say: (n) => '${fmt(n)} شحنة', row: (context, x, _) => _row(context, x)),   // 10 a page
                  ]),
                ),
    );
  }
}
