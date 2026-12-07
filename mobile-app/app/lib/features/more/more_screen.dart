// «المزيد»: the rest of admin.html's menu, in its groups by subject (2026-12-04: التجار، الفلوس والباقات، الواتساب، السوشيال ميديا،
// خدمات Sellybot), each row with its count. «المتاجر» and «الطلبات» (requests + tickets) are tabs of their own; the 🔔 is in the header.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../core/session.dart';
import '../../ui/kit.dart';
import '../../ui/shell.dart' show TabBack;

class _Item {
  final String icon, title, route;
  final String? sub, badge;
  const _Item(this.icon, this.title, this.route, {this.sub, this.badge});
}

const _groups = <(String, List<_Item>)>[
  ('التجار', [
    _Item('📞', 'تجارب محتاجة مكالمة', '/merchants/calls', sub: 'تجارب جديدة من غير قناة، واللي طلبوا «ظبطهولي»: كلّمهم وظبطلهم المساعد', badge: 'calls'),
    _Item('📈', 'نشاط التجار', '/merchants/activity', sub: 'مين بيدخل، كل قد إيه، من فين، وعمل إيه'),
    _Item('🎯', 'من الإعلان للاشتراك', '/merchants/cro', sub: 'كل خطوة من أول زيارة لحد الدفع، وإيه اللي واقف وليه'),
    _Item('⭐', 'آراء التجار', '/merchants/reviews', sub: 'تقييماتهم لـ Sellybot، وانت بتوافق قبل ما تظهر', badge: 'reviews'),
  ]),
  ('الفلوس والباقات', [
    _Item('🧾', 'الاشتراكات والإيرادات', '/subs', sub: 'كل دفعة اتسجلت'),
    _Item('💎', 'الباقات والخصومات', '/plans'),
    _Item('🔒', 'المميزات حسب الباقة', '/locks'),
    _Item('💰', 'المكسب والتكلفة', '/money', sub: 'الإيرادات، تكلفة Claude، الحاسبة'),
  ]),
  ('الواتساب', [
    _Item('🖥️', 'سيرفر الواتساب', '/wa', sub: 'السيرفر، رقم Sellybot، وأرقام المتاجر', badge: 'wa'),
    _Item('📱', 'رسايل للتجار', '/merchants/phones', sub: 'رقم كل تاجر، ورسالة ليهم من واتساب Sellybot'),
  ]),
  ('السوشيال ميديا', [
    _Item('📨', 'مسنجر وإنستجرام', '/meta', sub: '«ضيفنا على صفحتك»', badge: 'meta'),
    _Item('✈️', 'تيليجرام', '/tg'),
  ]),
  ('خدمات Sellybot', [
    _Item('🛍️', 'المتاجر المؤجرة', '/shops', sub: 'SellyStore: المراجعة، البلاغات، التشغيل', badge: 'shops'),
    _Item('💬', 'محادثاتي', '/sellychat'),
    _Item('🧠', 'فكّر معانا', '/council', badge: 'council'),
  ]),
  ('الحساب', [
    _Item('⚙️', 'الإعدادات', '/settings', sub: 'الأسعار، الدفع، الإشعارات، الأجهزة'),
  ]),
];

class MoreScreen extends StatelessWidget {
  const MoreScreen({super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Scaffold(
      appBar: AppBar(leading: const TabBack(), title: const Text('المزيد'), actions: const [NotifBell()]),
      body: ValueListenableBuilder(
        valueListenable: Badges.I,
        builder: (context, _, _) => ListView(padding: const EdgeInsets.fromLTRB(16, 4, 16, 32), children: [
          for (final (title, items) in _groups) ...[
            Padding(padding: const EdgeInsets.fromLTRB(4, 14, 4, 8), child: Text(title, style: TextStyle(color: s.muted, fontWeight: FontWeight.w600, fontSize: 13.5))),
            CardBox(
              padding: EdgeInsets.zero,
              child: Column(children: [
                for (var i = 0; i < items.length; i++) ...[
                  if (i > 0) Divider(height: 1, indent: 56, color: s.line),
                  ListTile(
                    leading: Text(items[i].icon, style: const TextStyle(fontSize: 22)),
                    title: Text(items[i].title),
                    subtitle: items[i].sub == null ? null : Text(items[i].sub!, style: TextStyle(color: s.muted, fontSize: 12.5)),
                    trailing: Row(mainAxisSize: MainAxisSize.min, children: [
                      if (items[i].badge != null) CountDot(Badges.I.n(items[i].badge!)),
                      Icon(Icons.chevron_left_rounded, color: s.muted),
                    ]),
                    onTap: () => context.push(items[i].route),
                  ),
                ],
              ]),
            ),
          ],
          const SizedBox(height: 22),
          OutlinedButton.icon(
            style: OutlinedButton.styleFrom(foregroundColor: s.err),
            icon: const Icon(Icons.logout_rounded),
            label: const Text('اخرج'),
            onPressed: () async {
              if (await confirm(context, title: 'تخرج من التطبيق؟', body: 'هتحتاج تدخل تاني باسم المستخدم والباسورد، والإشعارات هتوقف على الموبايل ده.', ok: 'اخرج', danger: true)) {
                await Session.I.logout();
              }
            },
          ),
          const SizedBox(height: 10),
          Center(child: Text('Sellybot ${arDigits(Api.I.version)}', style: TextStyle(color: s.muted, fontSize: 12.5))),
        ]),
      ),
    );
  }
}
