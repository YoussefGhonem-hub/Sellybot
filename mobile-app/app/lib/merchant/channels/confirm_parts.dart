// The switches Shopify, EasyOrders and WooCommerce share (the web's .oc-box parts in data-panel="data"):
//   - OcPart «📲 تأكيد الطلبات على واتساب»: on/off, all orders or cash on delivery, «لو الزبون مردّش» (FollowPart), the warnings,
//     the orders since it was switched on
//   - DnPart «🚚 رسالة يوم التوصيل»: on/off, how it works, the warnings, the orders that went out
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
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
