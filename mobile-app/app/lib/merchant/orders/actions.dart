// What an order's buttons do, shared by the list and the order (sell.js setStatus / prepSet, desk.js SB.partial / SB.payReview):
//   POST order-status {ids, to, reason, restock}   cancelling and returning ask why first
//   POST order-prep {ids, on}                       «📦 بيتجهز»
//   POST order-part {id, items: [{i, q}]}           «تسليم جزئي»
//   POST pay-review {id, ok, amount, confirm, tell} / {id, ok: false, note, tell}
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'pickers.dart';

/// moves these orders; true when the server took it (each order the server refused is said, with its number)
Future<bool> setStatus(BuildContext context, List<int> ids, String to) async {
  var extra = <String, dynamic>{};
  if (to == 'cancelled' || to == 'returned') {
    final r = await askReason(context, to);
    if (r == null) return false;
    extra = r;
  }
  try {
    final r = asJson(await Api.I.post('shop.ashx', {'a': 'order-status', 'ids': ids, 'to': to, ...extra}));
    final errors = r.ss('errors');
    if (context.mounted) toast(context, errors.isNotEmpty ? errors.join(' · ') : '${statusName(to)} ✅', error: errors.isNotEmpty);
    ShopState.I.refresh();
    Badges.I.refresh();
    return true;
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
    return false;
  }
}

/// «بيتجهز» on or off
Future<bool> prepSet(BuildContext context, List<int> ids, bool on) async {
  try {
    final r = asJson(await Api.I.post('shop.ashx', {'a': 'order-prep', 'ids': ids, 'on': on}));
    final errors = r.ss('errors');
    if (context.mounted) toast(context, errors.isNotEmpty ? errors.join(' · ') : on ? 'بيتجهز ✅ والزبون بيشوفها في «طلبي فين؟»' : 'اتشال «بيتجهز»', error: errors.isNotEmpty);
    return true;
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
    return false;
  }
}

/// «تسليم جزئي»: how many of each line the customer took; the rest goes back to the stock. true = saved
Future<bool> partialDelivery(BuildContext context, Json o) async {
  final r = await showModalBottomSheet<bool>(context: context, isScrollControlled: true, useSafeArea: true, showDragHandle: true, builder: (_) => _PartSheet(o: o));
  return r == true;
}

class _PartSheet extends StatefulWidget {
  final Json o;
  const _PartSheet({required this.o});
  @override
  State<_PartSheet> createState() => _PartSheetState();
}

class _PartSheetState extends State<_PartSheet> {
  late final lines = widget.o.ls('lines').map((x) => {...x, 't': x.i('q')}).toList();
  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(20, 0, 20, 20),
      child: SingleChildScrollView(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
          Text('تسليم جزئي', style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 6),
          const Hint('الزبون خد كام من كل منتج؟ الباقي بيرجع للمخزون والإجمالي بيتحسب من تاني.'),
          const SizedBox(height: 10),
          for (final x in lines)
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 6),
              child: Row(children: [
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w600)),
                    Hint('${x.s('opts').isEmpty ? '' : '${x.s('opts')} · '}من ${fmt(x.i('q'))}'),
                  ]),
                ),
                Stepper1(
                  value: x.i('t'),
                  onLess: x.i('t') > 0 ? () => setState(() => x['t'] = x.i('t') - 1) : null,
                  onMore: x.i('t') < x.i('q') ? () => setState(() => x['t'] = x.i('t') + 1) : null,
                ),
              ]),
            ),
          const SizedBox(height: 12),
          BusyButton('اتسلّم كده', expand: true, onPressed: () async {
            await Api.I.post('shop.ashx', {
              'a': 'order-part',
              'id': widget.o.i('id'),
              'items': [for (final x in lines) {'i': x.i('i'), 'q': x.i('t')}],
            });
            if (!context.mounted) return;
            toast(context, 'اتسجّل ✅');
            ShopState.I.refresh();
            Badges.I.refresh();
            Navigator.pop(context, true);
          }),
        ]),
      ),
    );
  }
}

/// the transfer's picture: «التحويل وصل» (the amount, confirm the order) or «مش مظبوط» (what's wrong; the customer sees it). true = sent
Future<bool> payReview(BuildContext context, Json o, bool ok) async {
  final r = await showModalBottomSheet<bool>(context: context, isScrollControlled: true, useSafeArea: true, showDragHandle: true, builder: (_) => _PaySheet(o: o, ok: ok));
  return r == true;
}

class _PaySheet extends StatefulWidget {
  final Json o;
  final bool ok;
  const _PaySheet({required this.o, required this.ok});
  @override
  State<_PaySheet> createState() => _PaySheetState();
}

class _PaySheetState extends State<_PaySheet> {
  late final amount = TextEditingController(text: fmtPlain(widget.o.n('dep') > 0 ? widget.o.n('dep') : widget.o.n('total')));
  final note = TextEditingController();
  bool confirmIt = true, tell = true;
  @override
  void dispose() {
    amount.dispose();
    note.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final ok = widget.ok, o = widget.o;
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 0, 20, 20 + MediaQuery.of(context).viewInsets.bottom),
      child: SingleChildScrollView(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
          Text(ok ? 'التحويل وصل' : 'التحويل مش مظبوط', style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 12),
          if (ok) ...[
            Field(amount, 'المبلغ اللي وصلك', keyboard: const TextInputType.numberWithOptions(decimal: true), suffix: 'ج'),
            if (o.s('status') == 'new') SwitchRow(title: 'أكّد الأوردر', value: confirmIt, onChanged: (v) => setState(() => confirmIt = v)),
          ] else
            Field(note, 'إيه المشكلة؟ (الزبون هيشوفها)', hint: 'مثلًا: المبلغ ناقص 50 جنيه', multiline: true, maxLength: 200),
          SwitchRow(title: 'ابعتله على الواتساب', value: tell, onChanged: (v) => setState(() => tell = v)),
          const SizedBox(height: 8),
          BusyButton(ok ? 'وصل' : 'ابعتله', danger: !ok, expand: true, onPressed: () async {
            await Api.I.post('shop.ashx', {
              'a': 'pay-review',
              'id': o.i('id'),
              'ok': ok,
              if (ok) 'amount': readNumber(amount.text) ?? 0,
              if (ok && o.s('status') == 'new') 'confirm': confirmIt,
              if (!ok) 'note': note.text.trim(),
              'tell': tell,
            });
            ShopState.I.refresh();
            Badges.I.refresh();
            if (context.mounted) Navigator.pop(context, true);
          }),
        ]),
      ),
    );
  }
}

/// a number as the owner would type it back (no grouping, English digits): 1360 / 349.5
String fmtPlain(num n) => n == n.roundToDouble() ? n.round().toString() : n.toStringAsFixed(2).replaceFirst(RegExp(r'0+$'), '');
