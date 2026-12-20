// The switches Shopify, EasyOrders and WooCommerce share (the web's .oc-box parts in data-panel="data"):
//   - OcPart «📲 تأكيد الطلبات على واتساب»: on/off, all orders or cash on delivery, «لو الزبون مردّش» (FollowPart), the warnings,
//     the orders since it was switched on
//   - DnPart «🚚 رسالة يوم التوصيل»: on/off, how it works, the warnings, the orders that went out
//   - ExtPart «🧾 الفاتورة بعد التأكيد» and «📦 اتشحن برقم التتبع»: one setting for the store (me.orderExtras, knowledge.ashx order-extras, ExtInvoices.cs)
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../../core/me.dart';
import 'common.dart';
import 'growth_screen.dart' show FollowPart, saveFollow;

const ocStatus = {
  'pending': '⏳ مستني رد الزبون',
  'confirmed': '✅ اتأكد',
  'cancelled': '❌ الزبون لغاه',
  'failed': '⚠️ محتاج تبص عليه',
  'skipped': '— ماتبعتلوش',
  'reminded': '🔔 اتبعتله تذكير',
  'silent': '📵 مردّش',
};
const dnStatus = {'sent': '✅ اتبعتت', 'failed': '⚠️ محتاج تبص عليه', 'skipped': '— ماتبعتتش'};

/// «📵 مردّش» rows say who was told to call (the web's ocAlertNote)
String ocAlertNote(Json r) => r.s('status') != 'silent' || r.s('alertTo').isEmpty ? '' : r.s('alertTo') == 'انت' ? 'وصلك تنبيه تكلّمه' : 'اتبلّغ ${r.s('alertTo')} يكلّمه';

class OcPart extends StatelessWidget {
  final Json oc;
  final String sub;
  final List<String> warns;
  final Future<void> Function(bool on, String scope) onSave;
  const OcPart({super.key, required this.oc, required this.sub, required this.warns, required this.onSave});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final on = oc.b('on');
    final scope = oc.s('scope', 'all');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(title: '📲 تأكيد الطلبات على واتساب', sub: sub, value: on, onChanged: (v) => onSave(v, scope)),
        if (on) ...[
          Seg<String>(values: const ['all', 'cod'], selected: scope, label: (v) => v == 'all' ? 'كل الطلبات' : 'الدفع عند الاستلام بس', onPick: (v) => onSave(true, v)),
          const SizedBox(height: 10),
          FollowPart(follow: oc.m('follow'), onPick: (h) => saveFollow(context, h)),
          const SizedBox(height: 8),
          Warns(warns),
          RecentRows(
            rows: oc.ls('recent'),
            empty: 'لسه مفيش طلبات جديدة من ساعة ما فعّلته. أول طلب هيظهر هنا.',
            row: (r) => RecentRow(
              head: r.s('order'),
              line: [r.s('customer'), r.s('total')].where((x) => x.isNotEmpty).join(' · '),
              status: ocStatus[r.s('status')] ?? r.s('status'),
              tone: stTone(s, r.s('status')),
              small: [ago(r.s('at')), ocAlertNote(r), r.s('note')].where((x) => x.isNotEmpty).join(' · '),
            ),
          ),
        ],
      ]),
    );
  }
}

class DnPart extends StatelessWidget {
  final Json dn;
  final String sub, how;
  final List<String> warns;
  final Future<void> Function(bool on) onSave;
  /// under the switch, on or off (WooCommerce: which of the store's statuses means «خرج للتوصيل»)
  final Widget? extra;
  const DnPart({super.key, required this.dn, required this.sub, required this.how, required this.warns, required this.onSave, this.extra});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final on = dn.b('on');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        SwitchRow(title: '🚚 رسالة يوم التوصيل', sub: sub, value: on, onChanged: onSave),
        if (extra != null) ...[extra!, const SizedBox(height: 8)],
        Expand(title: '💡 إزاي بتشتغل؟ ولازمها إيه؟', child: Text(how, style: const TextStyle(height: 1.6, fontSize: 13.5))),
        if (on) ...[
          const SizedBox(height: 8),
          Warns(warns),
          RecentRows(
            rows: dn.ls('recent'),
            empty: 'لسه مفيش أوردرات خرجت للتوصيل من ساعة ما فعّلتها. أول واحد هيظهر هنا.',
            unit: 'أوردر',
            row: (r) => RecentRow(
              head: r.s('order'),
              line: [r.s('customer'), if (r.s('total').isNotEmpty) '💵 ${r.s('total')}'].where((x) => x.isNotEmpty).join(' · '),
              status: dnStatus[r.s('status')] ?? r.s('status'),
              tone: stTone(s, r.s('status')),
              small: [ago(r.s('at')), r.s('note')].where((x) => x.isNotEmpty).join(' · '),
            ),
          ),
        ],
      ]),
    );
  }
}

/// the web's .ext-box: the invoice's link in the «اتأكد» reply, and «📦 أوردرك اتشحن» with the tracking number
class ExtPart extends StatefulWidget {
  final bool salla;   // Salla and Zid: the order's own page there, and «اتشحن» when the platform says so
  final String sys;
  const ExtPart({super.key, this.salla = false, this.sys = 'سلة'});
  @override
  State<ExtPart> createState() => _ExtPartState();
}

class _ExtPartState extends State<ExtPart> {
  bool busy = false;
  Future<void> save(String k, bool v) async {
    setState(() => busy = true);
    try {
      await Api.I.post('knowledge.ashx', {k: v}, q: {'action': 'order-extras'});
      await Me.I.reload();
      if (mounted) toast(context, k == 'invoice' ? (v ? 'الفاتورة هتتبعت بعد التأكيد ✅' : 'الفاتورة مش هتتبعت') : (v ? '«اتشحن» برقم التتبع اتفعّل ✅' : '«اتشحن» اتقفل'));
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
    if (mounted) setState(() => busy = false);
  }

  @override
  Widget build(BuildContext context) {
    final x = Me.I.value.m('orderExtras');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (widget.salla) SwitchRow(title: 'تفاصيل الطلب بعد التأكيد', sub: 'لما الزبون يرد بـ 1، رد «اتأكد» بيبقى فيه لينك صفحة طلبه على ${widget.sys}.', value: x['invoice'] != false, onChanged: busy ? null : (v) => save('invoice', v)),
        if (!widget.salla) SwitchRow(title: '🧾 الفاتورة بعد التأكيد', sub: 'لما الزبون يرد بـ 1، رد «اتأكد» بيبقى فيه لينك لفاتورته: يطبعها أو ينزّلها صورة أو PDF.', value: x['invoice'] != false, onChanged: busy ? null : (v) => save('invoice', v)),
        if (widget.salla) SwitchRow(title: '«طلبك اتشحن» برقم التتبع', sub: 'أول ما الطلب يتشحن في ${widget.sys}، الزبون بيوصله على واتساب إن طلبه اتشحن، برقم التتبع واسم شركة الشحن ولينك المتابعة، مرة واحدة لكل طلب.', value: x['ship'] != false, onChanged: busy ? null : (v) => save('ship', v)),
        if (!widget.salla) SwitchRow(title: '📦 «اتشحن» برقم التتبع', sub: 'أول ما رقم التتبع يبان (Shopify لما الأوردر يتنفّذ، أو «🚚 شركات الشحن» لما تبدأ تتابع الشحنة)، الزبون بيوصله «أوردرك اتشحن» برقم التتبع واسم الشركة، مرة واحدة لكل أوردر.', value: x['ship'] != false, onChanged: busy ? null : (v) => save('ship', v)),
      ]),
    );
  }
}
