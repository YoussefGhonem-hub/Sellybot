// «المزيد» for a store owner: everything that isn't in the bar, grouped like the dashboard's tabs, showing only what the plan has
// (me.hide) and what's open to the store (me.shop, me.meta): the assistant, the channels, the customers, «متجري», «فكّر معانا»,
// «باقتي» and support, and the account.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../core/me.dart';
import '../../core/sales.dart';
import '../../core/session.dart';
import '../../ui/kit.dart';
import '../../ui/reels.dart' show openReels;
import '../../ui/shell.dart' show TabBack;

class _Item {
  final String icon, title, route;
  final String? sub, badge;
  /// a Material line icon instead of the emoji [icon]
  final IconData? mi;
  /// the platform's own icon (an asset) instead of the emoji
  final String? img;
  const _Item(this.icon, this.title, this.route, {this.sub, this.badge, this.mi, this.img});
}

class MMoreScreen extends StatelessWidget {
  const MMoreScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'المزيد',
      leading: const TabBack(),
      body: ListenableBuilder(
        listenable: Listenable.merge([Me.I, Badges.I]),
        builder: (context, _) {
          final me = Me.I;
          final v = me.value;
          final inboxTab = me.can('inbox');
          final groups = <(String, List<_Item>)>[
            ('المساعد', [
              const _Item('🎓', 'علّم مساعدك', '/m/data', sub: 'ملفاتك ونصوصك اللي المساعد بيرد منها'),
              const _Item('⚙️', 'المساعد', '/m/assistant', sub: 'اسمه وترحيبه وتعليماتك ليه'),
              const _Item('🎨', 'شكل الشات', '/m/chat-look'),
            ]),
            // (the user, 2026-12-18) «ربط Claude» on its own, outside «ربط بحساباتك»: the owner's own sign-in, so not for staff
            if (!Session.I.isStaff) ('Claude', [
              const _Item('✨', 'Claude يجهّزلك', '/m/claude', sub: 'يملى حسابك ومساعدك لوحده', mi: Icons.auto_awesome),
            ]),
            ('ربط بحساباتك', [
              // linked or not, like the web's menu (the CRO review)
              _Item('💬', 'واتساب', '/m/wa', sub: v.m('orderConfirm').b('whatsapp') ? '✅ مربوط · المساعد بيرد على رقمك' : 'دقيقة من موبايل المتجر، بكود أو QR'),
              const _Item('📱', 'أرقام زيادة والفريق', '/m/wa-lines'),
              const _Item('🚀', 'مميزات الواتساب', '/m/growth', sub: 'السلة المتروكة، التقارير، «زبون محتاجك»'),
              if (v.b('meta') && (me.can('messenger') || me.can('instagram'))) _Item('🔗', 'مسنجر وإنستجرام', '/m/meta', sub: v.m('linked').b('fb') || v.m('linked').b('ig') ? '✅ مربوط · المساعد بيرد على صفحتك' : 'المساعد يرد على صفحتك والدايركت'),
              if (me.can('telegram')) _Item('✈️', 'تيليجرام', '/m/tg', sub: v.m('linked').b('tg') ? '✅ مربوط · المساعد بيرد في البوت' : 'المساعد يرد على بوت متجرك'),
              if (me.can('shopify') || v.m('shopify').s('domain').isNotEmpty) const _Item('🛍️', 'Shopify', '/m/shopify', sub: 'الربط، والشات على متجرك، والطلبات'),
              if (me.can('easyorders') || v.m('easyorders').b('connected')) const _Item('🟢', 'EasyOrders', '/m/easyorders', sub: 'الربط، والشات على متجرك، والطلبات'),
              if (me.can('woocommerce') || v.m('woocommerce').b('connected')) const _Item('🟣', 'WooCommerce', '/m/woocommerce', sub: 'الربط، والشات على متجرك، والطلبات'),
              if (v['zid'] is Map && (me.can('woocommerce') || v.m('zid').b('connected'))) _Item('🛍️', 'Zid', '/m/zid', sub: v.m('zid').b('connected') ? '✅ مربوط · المساعد بيرد من منتجاتك' : 'الربط، والشات على متجرك', img: 'assets/img/zid.png'),
              if (v['salla'] != null) const _Item('🛒', 'سلة', '/m/salla', sub: 'الربط، والشات على متجرك، والطلبات'),
              const _Item('🌐', 'موقع تاني', '/m/install', sub: 'الشات على أي موقع، أو لينك الشات'),
            ]),
            ('الزباين', [
              if (!Session.I.isStaff || me.can('stats')) const _Item('🧮', 'احسبها الأول', '/m/calc', sub: 'الأوردر هيكسّبك كام بجد، قبل ما تسعّر أو تعلن'),
              if (inboxTab && me.can('crm')) const _Item('👥', 'زبايني', '/m/crm'),
              if (!inboxTab && me.can('inbox')) const _Item('📥', 'محادثاتي', '/m/chats'),
              if (!Session.I.isStaff) const _Item('🙋', 'زباين محتاجينك', '/m/needs', sub: 'اللي المساعد حوّلهم ليك', badge: 'needs'),
              if (me.can('broadcast')) const _Item('📣', 'ابعت عرض', '/m/offers'),
              if (!Session.I.isStaff) const _Item('🔢', 'السيريالات والضمان', '/m/serials', sub: 'اختياري: كل قطعة بالمورد والضمان بتاعها'),
              // «فريقك» and «معلومات» (the user, 2026-12-27): the web's #team and #salesinfo under «زباينك»
              if (me.can('inbox') && !Session.I.isStaff) const _Item('🎧', 'فريقك', '/m/inbox-team', sub: 'موظفين بيردّوا معاك على الزباين', mi: Icons.headset_mic_outlined),
              if (!Session.I.isStaff) const _Item('ℹ️', 'معلومات', '/m/sales-info', sub: 'كل صفحة هنا بتعمل إيه، وتستفيد منها إزاي', mi: Icons.info_outline_rounded),
            ]),
            // outside «متجري», like the web's menu (the user, 2026-12-13)
            if (me.hasShop)
              ('الإعلانات', [
                const _Item('🎯', 'أدوات التتبع', '/m/shop-ads', sub: 'البيكسل، والقياس من السيرفر، والإعلانات جابت كام'),
              ]),
            if (me.hasShop)
              ('متجري', [
                const _Item('🏪', 'إعداد متجري', '/m/shop-home', sub: 'الحالة، اللينك، النشر، والتجهيز'),
                const _Item('🛍️', 'المنتجات', '/m/products'),
                const _Item('🗂️', 'الأقسام', '/m/categories'),
                _Item('↩️', 'المرتجعات', '/m/returns', badge: 'returns'),
                _Item('⭐', 'التقييمات', '/m/reviews', badge: 'reviews'),
                const _Item('🚚', 'الشحن', '/m/ship'),
                const _Item('💳', 'طرق الدفع', '/m/pay-settings'),
                const _Item('👥', 'فريق المتجر', '/m/team'),
                const _Item('🎁', 'الهدايا والنقط', '/m/rewards'),
                const _Item('📊', 'لوحة الإحصائيات', '/m/reports'),
              ]),
            ('اتعلّم', [
              const _Item('🎬', 'فيديوهات الشرح', '!reels', sub: 'إزاي تستخدم Sellybot خطوة بخطوة'),
              if (me.hasShop) const _Item('🎬', 'شرح «متجري»', '!matjari', sub: 'فيديو لكل صفحة في متجرك'),
            ]),
            ('حسابي', [
              if (me.can('council')) const _Item('🧠', 'فكّر معانا', '/m/council', sub: 'اعرض فكرتك على 7 مستشارين'),
              _Item('💎', 'باقتي', '/m/plan', sub: noSales ? 'الاستهلاك والباقة' : 'الاستهلاك والباقة والتجديد'),
              const _Item('🎧', 'الدعم الفني', '/m/support', badge: 'support'),
              if (!Session.I.isStaff) const _Item('⭐', 'قيّم Sellybot', '/m/rate', sub: 'رأيك بيفرق معانا، ولو حابب من غير اسم'),
              const _Item('👤', 'الحساب', '/m/account', sub: 'متاجرك، الأجهزة، الباسورد، الإشعارات'),
            ]),
          ];
          return ListView(padding: const EdgeInsets.fromLTRB(16, 12, 16, 28), children: [
            CardBox(
              onTap: () => context.push('/m/account'),
              child: Row(children: [
                Avatar(me.name.isEmpty ? 'م' : me.name),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(me.name, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
                    Text(me.email, textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
                  ]),
                ),
                Icon(Icons.chevron_left_rounded, color: s.muted),
              ]),
            ),
            for (final g in groups)
              if (g.$2.isNotEmpty) ...[
                Padding(padding: const EdgeInsetsDirectional.fromSTEB(4, 18, 4, 8), child: Text(g.$1, style: TextStyle(color: s.muted, fontWeight: FontWeight.w600))),
                CardBox(
                  padding: EdgeInsets.zero,
                  child: Column(children: [
                    for (var i = 0; i < g.$2.length; i++) ...[
                      if (i > 0) Divider(height: 1, indent: 56, color: s.line),
                      ListTile(
                        leading: g.$2[i].img != null ? Image.asset(g.$2[i].img!, width: 26, height: 26) : g.$2[i].mi != null ? Icon(g.$2[i].mi, size: 24, color: s.brand) : Text(g.$2[i].icon, style: const TextStyle(fontSize: 22)),
                        title: Text(g.$2[i].title),
                        subtitle: g.$2[i].sub == null ? null : Text(g.$2[i].sub!, style: TextStyle(color: s.muted, fontSize: 12.5)),
                        trailing: Row(mainAxisSize: MainAxisSize.min, children: [
                          if (g.$2[i].badge != null) CountDot(Badges.I.n(g.$2[i].badge!)),
                          Icon(Icons.chevron_left_rounded, color: s.muted),
                        ]),
                        onTap: () => g.$2[i].route == '!reels'
                            ? openReels(context)
                            : g.$2[i].route == '!matjari'
                                ? openReels(context, 'reels.html?app=1&list=matjari', 'شرح «متجري»')
                                : g.$2[i].route == '/m/chats' ? context.go(g.$2[i].route) : context.push(g.$2[i].route),
                      ),
                    ],
                  ]),
                ),
              ],
            const SizedBox(height: 20),
            BusyButton('اخرج', ghost: true, danger: true, expand: true, icon: Icons.logout_rounded, onPressed: () async {
              if (!await confirm(context, title: 'تخرج من التطبيق؟', body: 'هتحتاج تدخل تاني بالإيميل والباسورد، والإشعارات هتوقف على الموبايل ده.', ok: 'اخرج', danger: true)) return;
              await Session.I.logout();
            }),
          ]);
        },
      ),
    );
  }
}
