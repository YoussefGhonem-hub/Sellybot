// An order paid online at the owner's Paymob, and its digital products (card.js SB.cardUI):
//   GET  card-order {id}                 -> {card, way, wait, mins, test, pays, refunds, left, canVoid, rets, dg}
//   POST card-refund {id, amount, ck}    (or {id, ret, ck: "ret-<id>"}: a return's money back on the card) -> the same JSON
//   POST card-mark {rid, done}           a refund Paymob didn't answer: the owner looked in their account
//   POST digi-send {id, force}           the download links again on WhatsApp
//   POST digi-new {lid}                  a new link for a line
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'actions.dart' show fmtPlain;
import 'common.dart';

const _payState = <String, (String, String)>{'new': ('بتتجهز', 'g'), 'made': ('فتح صفحة الدفع', 'g'), 'pending': ('مستنيين Paymob', 'y'), 'failed': ('مانجحتش', 'bad'), 'paid': ('اتدفع', 'ok')};
const _backState = <String, (String, String)>{'making': ('بتترجع دلوقتي', 'y'), 'done': ('رجعت', 'ok'), 'failed': ('مارجعتش', 'bad'), 'unsure': ('مش متأكدين', 'y')};

class CardSection extends StatefulWidget {
  final int id;
  final Future<void> Function() again;
  const CardSection({super.key, required this.id, required this.again});
  @override
  State<CardSection> createState() => CardSectionState();
}

class CardSectionState extends State<CardSection> {
  Json? d;
  String? ck;
  final amount = TextEditingController();

  @override
  void initState() {
    super.initState();
    load();
  }

  @override
  void dispose() {
    amount.dispose();
    super.dispose();
  }

  Future<void> load() async {
    try {
      final r = asJson(await Api.I.get('shop.ashx', q: {'a': 'card-order', 'id': '${widget.id}'}));
      if (!mounted) return;
      _take(r);
    } catch (_) {}
  }

  void _take(Json r) => setState(() {
        d = r;
        if (r.n('left') > 0) amount.text = fmtPlain(r.n('left'));
      });

  Future<void> _post(Json body, {String? done}) async {
    try {
      final r = asJson(await Api.I.post('shop.ashx', body));
      if (!mounted) return;
      _take(r);
      await widget.again();
      if (done != null && mounted) toast(context, done);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _refund() async {
    final v = readNumber(amount.text) ?? 0;
    if (v <= 0) {
      toast(context, 'اكتب المبلغ.', error: true);
      return;
    }
    if (!await confirm(context, title: 'ترجّع فلوس الكارت؟', body: 'هيرجع ${egp(v)} للزبون على كارته من حسابك على Paymob. متأكد؟', ok: 'رجّعه')) return;
    ck ??= freshKey('rf-');
    try {
      final r = asJson(await Api.I.post('shop.ashx', {'a': 'card-refund', 'id': widget.id, 'amount': v, 'ck': ck}));
      ck = null;
      if (!mounted) return;
      _take(r);
      final last = r.ls('refunds').lastOrNull;
      final st = last?.s('state') ?? '';
      toast(context, st == 'done' ? 'رجعت ✅' : st == 'unsure' ? 'Paymob مارّدتش. راجعها في حسابك.' : 'مارجعتش: ${last?.s('err') ?? ''}', error: st != 'done');
      await widget.again();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final d = this.d;
    if (d == null || (!d.b('card') && d.mOrNull('dg') == null)) return const SizedBox.shrink();
    final s = Sb.of(context);
    final pays = d.ls('pays'), backs = d.ls('refunds'), dg = d.mOrNull('dg');
    final paid = pays.any((p) => p.s('state') == 'paid' && !p.b('extra'));
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      if (d.b('card'))
        Box(
          title: 'الدفع أونلاين: ${d.s('way').isEmpty ? 'Paymob' : d.s('way')}',
          trailing: d.b('wait')
              ? Pill('مستني الدفع · ${plural(d.i('mins'), 'دقيقة', 'دقيقتين', 'دقايق', 'دقيقة')}', color: s.warn)
              : paid
                  ? Pill('اتدفع', color: s.ok)
                  : null,
          children: [
            if (d.b('test')) const Risk('وضع تجربة: الفلوس دي مش حقيقية.'),
            if (d.b('wait')) const Hint('الزبون لسه بيدفع. لو مادفعش خلال 30 دقيقة من الطلب، بيتلغى لوحده والكمية بترجع، ومفيش تنبيه بيوصلك غير لما يدفع.'),
            if (pays.isEmpty) const Hint('الزبون لسه مافتحش صفحة الدفع.'),
            for (final p in pays)
              Padding(
                padding: const EdgeInsets.symmetric(vertical: 6),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Wrap(spacing: 8, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                    Text('محاولة ${fmt(p.i('try'))}', style: const TextStyle(fontWeight: FontWeight.w700)),
                    toneP(context, _payState, p.s('state')),
                    Hint(dateTime(p.s('at'))),
                  ]),
                  Text('${p.s('way')} · ${egp(p.n('amount'))}'),
                  if (p.s('txn').isNotEmpty) Hint('عملية ${p.s('txn')}${p.s('pan').isNotEmpty ? ' · كارت آخره ${p.s('pan')}' : ''}'),
                  if (p.s('err').isNotEmpty) Hint(p.s('err'), color: s.err),
                  if (p.b('extra')) const Hint('دفع زيادة: بيرجع للزبون لوحده'),
                ]),
              ),
            if (backs.isNotEmpty) ...[
              const SizedBox(height: 8),
              const Text('الفلوس اللي رجعت', style: TextStyle(fontWeight: FontWeight.w700)),
              for (final r in backs)
                Padding(
                  padding: const EdgeInsets.symmetric(vertical: 6),
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Wrap(spacing: 8, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                      Text(egp(r.n('amount')), style: const TextStyle(fontWeight: FontWeight.w700)),
                      toneP(context, _backState, r.s('state')),
                      Hint(dateTime(r.s('at'))),
                    ]),
                    Text('${r.s('kind') == 'void' ? 'إلغاء العملية' : 'استرجاع'}${r.b('auto') ? ' · دفع زيادة' : r.i('ret') > 0 ? ' · مرتجع' : ''}'),
                    if (r.s('err').isNotEmpty) Hint(r.s('err'), color: s.err),
                    if (r.s('state') == 'unsure')
                      Buttons([
                        OutlinedButton(onPressed: () => _post({'a': 'card-mark', 'rid': r.i('id'), 'done': true}), child: const Text('رجعت فعلًا')),
                        OutlinedButton(onPressed: () => _post({'a': 'card-mark', 'rid': r.i('id'), 'done': false}), child: const Text('مارجعتش')),
                      ]),
                  ]),
                ),
              if (backs.any((r) => r.s('state') == 'unsure')) const Hint('Paymob مارّدتش. افتح العملية في حسابك على Paymob وقولنا رجعت ولا لأ.'),
            ],
            if (d.n('left') > 0) ...[
              const SizedBox(height: 10),
              const Text('رجّع فلوس الكارت', style: TextStyle(fontWeight: FontWeight.w700)),
              Row(crossAxisAlignment: CrossAxisAlignment.end, children: [
                Expanded(child: Field(amount, 'المبلغ', keyboard: const TextInputType.numberWithOptions(decimal: true), suffix: 'ج')),
                const SizedBox(width: 8),
                OutlinedButton(onPressed: _refund, child: const Text('رجّع')),
              ]),
              Hint('لحد ${egp(d.n('left'))}. ${d.b('canVoid') ? 'لو رجّعت المبلغ كله النهارده، العملية بتتلغي من غير رسوم.' : 'بيرجع على نفس الكارت أو المحفظة، والبنك بياخد كام يوم.'}'),
              for (final r in d.ls('rets'))
                OutlinedButton(
                  onPressed: () async {
                    if (!await confirm(context, title: 'ترجّع فلوس المرتجع؟', body: 'هيرجع مبلغ المرتجع للزبون على كارته. متأكد؟', ok: 'رجّعه')) return;
                    await _post({'a': 'card-refund', 'id': widget.id, 'ret': r.i('id'), 'ck': 'ret-${r.i('id')}'});
                  },
                  child: Text('رجّع فلوس المرتجع على الكارت (${egp(r.n('amount'))})'),
                ),
            ],
          ],
        ),
      if (dg != null) ...[
        if (d.b('card')) const SizedBox(height: 12),
        _digital(s, dg),
      ],
    ]);
  }

  Widget _digital(Sb s, Json dg) {
    final links = dg.ls('links').where((z) => !z.b('off')).toList();
    return Box(title: 'المنتجات الرقمية', children: [
      if (links.isNotEmpty) ...[
        for (final z in links)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 6),
            child: Row(children: [
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(z.s('n'), style: const TextStyle(fontWeight: FontWeight.w700)),
                  Text('${z.s('k') == 'codes' ? '${fmt(z.i('codes'))} من ${fmt(z.i('q'))} كود · ' : ''}اتفتح ${fmt(z.i('count'))} من ${fmt(z.i('max'))}'),
                  Hint('لحد ${dayAr(z.s('until'))}${z.s('sent').isNotEmpty ? ' · اتبعت على الواتساب' : ''}${z.i('refused') > 0 ? ' · اترفض ${fmt(z.i('refused'))}' : ''}'),
                ]),
              ),
              OutlinedButton(
                onPressed: () async {
                  if (!await confirm(context, title: 'لينك جديد؟', body: 'اللينك القديم هيقف، وهيتعمل لينك جديد بمدة وعدد مرات جديدين ويتبعت للزبون.', ok: 'اعمله')) return;
                  await _post({'a': 'digi-new', 'lid': z.i('id')}, done: 'اتعمل واتبعت ✅');
                },
                child: const Text('لينك جديد'),
              ),
            ]),
          ),
        Align(alignment: AlignmentDirectional.centerStart, child: OutlinedButton(onPressed: () => _post({'a': 'digi-send', 'id': widget.id, 'force': false}, done: 'اتبعت ✅'), child: const Text('ابعت اللينكات تاني'))),
      ] else if (dg.b('paid')) ...[
        const Hint('اللينكات بتتعمل لوحدها بعد الدفع.'),
        Align(alignment: AlignmentDirectional.centerStart, child: OutlinedButton(onPressed: () => _post({'a': 'digi-send', 'id': widget.id, 'force': false}, done: 'اتبعت ✅'), child: const Text('اعملها وابعتها'))),
      ] else ...[
        const Hint('لينك التحميل بيتعمل لوحده لما الأوردر يتدفع كله (كارت، أو تحويل توافق عليه).'),
        Align(alignment: AlignmentDirectional.centerStart, child: OutlinedButton(onPressed: () => _post({'a': 'digi-send', 'id': widget.id, 'force': true}, done: 'اتبعت ✅'), child: const Text('ابعته برضه'))),
      ],
    ]);
  }
}
