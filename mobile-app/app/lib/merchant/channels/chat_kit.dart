// What the Shopify, EasyOrders, WooCommerce and «🌐 موقع تاني» screens share (the user, 2026-12-03: each store system's page holds all
// of it, in tabs; «ضيفه لمتجرك» is gone and «موقع تاني» has any other site + the chat link). The web's pages in dashboard.html do the same.
//   - storeSys / sysLinked / bothBlocked: the store systems with their own screen, and «one store system per plan» (the web's
//     STORE_SYS, sysLinked, lockOrNote + bothAlt): a plan without "bothstores" links one of the three
//   - PfPage: a screen in tabs (the web's .pf-tabs), [tab] picks the first one open (?tab=chat), each tab kept while you look at another;
//     [views] = a screen that loads once for all its tabs and builds them itself, each with pfPane («علّم مساعدك», data_screen.dart)
//   - PfNeed: «اربط متجرك الأول» on a tab that needs the store linked, with «🔗 روح للربط» (the first tab)
//   - «ℹ️ معلومات» (the user, 2026-12-03: «الربط» holds the linking only): PfMore = «ℹ️ الربط بيعمل إيه؟ ←» on the link card (the
//     last tab, the user later that day), PfWhy = the web's .why list (icon, bold line, small line), pfRule = which wins, the owner's
//     files or the store; pfGo(context, key) opens a tab by its key; the messages / shipping / tracking parts are in pf_info.dart
//   - ChatKit: the chat on the store's site = the embed line, the platform's steps and the store's domains (the web's #instCode, the
//     [data-plat-steps] cards and #instDomains: POST api/store.ashx {allowedOrigins}, with the ones known from the store link one tap away)
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'common.dart';

/// one tab: its key (for ?tab=), what the bar says, and its list
typedef PfTab = (String key, String label, List<Widget> Function(BuildContext) body);

class PfPage extends StatelessWidget {
  final String title;
  final List<Widget> actions;
  final List<PfTab> tabs;
  final String? tab;
  final Future<void> Function() onRefresh;
  final Widget? leading;   // a tab of the bar: its back (ui/shell.dart TabBack)
  /// the tabs' views, built by the screen itself (one pfPane per tab, in the same order); then each tab's list isn't used
  final Widget? views;
  final Widget? fab;   // «زبايني»: «ابعت لـ …» while customers are ticked
  const PfPage({super.key, required this.title, required this.tabs, required this.onRefresh, this.actions = const [], this.tab, this.leading, this.views, this.fab});
  @override
  Widget build(BuildContext context) {
    final c = Sb.of(context);
    final start = tabs.indexWhere((t) => t.$1 == tab);
    return DefaultTabController(
      key: ValueKey(tabs.map((t) => t.$1).join(',')),   // a tab that comes or goes (🚚 with me.shipOut): a new controller
      length: tabs.length,
      initialIndex: start < 0 ? 0 : start,
      child: _PfKeys(
        keys: [for (final t in tabs) t.$1],
        child: SbPage(
        title: title,
        leading: leading,
        actions: actions,
        fab: fab,
        bottom: TabBar(
          // short names that fit a phone side by side (the tab itself says the rest in its first line)
          labelColor: c.brand,
          unselectedLabelColor: c.muted,
          indicatorColor: c.brand,
          dividerColor: c.line,
          labelStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w700, fontSize: 14),
          unselectedLabelStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w500, fontSize: 14),
          // more than 4 don't fit a phone side by side (الربط · الشات · الطلبات · التحليلات · الشحن · معلومات): then the bar scrolls, from the right
          isScrollable: tabs.length > 4,
          tabAlignment: tabs.length > 4 ? TabAlignment.start : null,
          tabs: [for (final t in tabs) _PfTabLabel(key: ValueKey('pf-tab-${t.$1}'), tabKey: t.$1, label: t.$2)],
        ),
        body: views ??
            TabBarView(children: [
              for (final t in tabs) _Pane(key: PageStorageKey('pf-${t.$1}'), onRefresh: onRefresh, build: t.$3),
            ]),
        ),
      ),
    );
  }
}

/// a tab's line icon + its name (the user, 2026-12-03: formal icons, not emoji, the web's #niSprite): the icon comes from the tab's
/// key, and an emoji the label starts with is dropped («🔗 الربط ✓» → link icon + «الربط ✓»)
class _PfTabLabel extends StatelessWidget {
  final String tabKey, label;
  const _PfTabLabel({super.key, required this.tabKey, required this.label});
  static const _icons = {
    'link': Icons.link_rounded,
    'products': Icons.inventory_2_outlined,
    'info': Icons.info_outline_rounded,
    'chat': Icons.chat_bubble_outline_rounded,
    'orders': Icons.receipt_long_outlined,
    'stats': Icons.bar_chart_rounded,
    'ship': Icons.local_shipping_outlined,
    // «علّم مساعدك» (data_screen.dart)
    'add': Icons.add_circle_outline_rounded,
    'items': Icons.folder_outlined,
    'ask': Icons.help_outline_rounded,
    'guide': Icons.info_outline_rounded,
    // «المساعد» (assistant_screen.dart)
    'who': Icons.smart_toy_outlined,
    'sugg': Icons.quiz_outlined,
    'ins': Icons.edit_note_rounded,
    'stop': Icons.pause_circle_outline_rounded,
    // «ابعت عرض» (offers_screen.dart)
    'new': Icons.edit_outlined,
    'list': Icons.contacts_outlined,
    'sent': Icons.history_rounded,
    // «زبايني» (crm_screen.dart): 'list' · 'add' · 'guide' as above, and «المرتجعات»
    'back': Icons.assignment_return_outlined,
    // «واتساب» (wa_screen.dart): 'link' · 'info' as above, and «الأرقام والفريق» · «رسايل البيع» · «تقارير وتنبيهات»
    'lines': Icons.groups_outlined,
    'sell': Icons.send_outlined,
    'alerts': Icons.notifications_none_rounded,
    // «مسنجر وإنستجرام» (meta_screen.dart): «صفحتك وحسابك»
    'pages': Icons.forum_outlined,
  };
  static final _lead = RegExp(r'^[^\p{L}\p{N}]+', unicode: true);
  @override
  Widget build(BuildContext context) {
    final icon = _icons[tabKey];
    final text = label.replaceFirst(_lead, '');
    return Tab(
      child: Row(mainAxisSize: MainAxisSize.min, children: [
        if (icon != null) ...[Icon(icon, size: 18), const SizedBox(width: 6)],
        Flexible(child: Text(text, maxLines: 1, softWrap: false, overflow: TextOverflow.fade)),   // three equal tabs on a small phone
      ]),
    );
  }
}

/// the tabs' keys, so a link opens a tab by its name (the tabs come and go with the plan: 📊, 🚚)
class _PfKeys extends InheritedWidget {
  final List<String> keys;
  const _PfKeys({required this.keys, required super.child});
  @override
  bool updateShouldNotify(_PfKeys old) => old.keys.join(',') != keys.join(',');
}

/// open the tab [key] of the PfPage around [context] (the web's data-pf-go); nothing when that tab isn't there
void pfGo(BuildContext context, String key) {
  final i = context.dependOnInheritedWidgetOfExactType<_PfKeys>()?.keys.indexOf(key) ?? -1;
  if (i >= 0) DefaultTabController.maybeOf(context)?.animateTo(i);
}

/// a tab of a PfPage (PfPage.views) that is a widget with its own load and list («واتساب»'s numbers and features): kept alive while
/// another tab is open, like pfPane
class PfKeep extends StatefulWidget {
  final Widget child;
  const PfKeep({super.key, required this.child});
  @override
  State<PfKeep> createState() => _PfKeepState();
}

class _PfKeepState extends State<PfKeep> with AutomaticKeepAliveClientMixin {
  @override
  bool get wantKeepAlive => true;
  @override
  Widget build(BuildContext context) {
    super.build(context);
    return widget.child;
  }
}

/// one tab of a PfPage that builds its own views (PfPage.views): its list, pull to refresh, kept alive like the others
Widget pfPane(String key, Future<void> Function() onRefresh, List<Widget> Function(BuildContext) build) =>
    _Pane(key: PageStorageKey('pf-$key'), onRefresh: onRefresh, build: build);

/// a tab's list, pull to refresh, kept alive while another tab is open (a half-typed field stays)
class _Pane extends StatefulWidget {
  final Future<void> Function() onRefresh;
  final List<Widget> Function(BuildContext) build;
  const _Pane({super.key, required this.onRefresh, required this.build});
  @override
  State<_Pane> createState() => _PaneState();
}

class _PaneState extends State<_Pane> with AutomaticKeepAliveClientMixin {
  @override
  bool get wantKeepAlive => true;
  @override
  Widget build(BuildContext context) {
    super.build(context);
    return RefreshIndicator(onRefresh: widget.onRefresh, child: Items(widget.build(context)));
  }
}

/// the line on top of a tab: what it's for, in one sentence
class PfLead extends StatelessWidget {
  final String text;
  const PfLead(this.text, {super.key});
  @override
  Widget build(BuildContext context) => Text(text, style: TextStyle(color: Sb.of(context).muted, fontSize: 13.5, height: 1.6));
}

/// the files win over the store's data (the web's .src-rule); pfRuleWoo is the WooCommerce page's (it names the three)
const pfRule = '⚖️ لو نفس المعلومة موجودة في ملفاتك وفي متجرك (Shopify أو EasyOrders) ومختلفة، المساعد بياخد بكلام ملفاتك. ولو مش موجودة في ملفاتك، بياخدها من متجرك.';
const pfRuleWoo = '⚖️ لو نفس المعلومة موجودة في ملفاتك وفي متجرك (Shopify أو EasyOrders أو WooCommerce) ومختلفة، المساعد بياخد بكلام ملفاتك. ولو مش موجودة في ملفاتك، بياخدها من متجرك.';

/// the store systems that have their own screen: key (the plan feature, the route /m/key) → name (the web's STORE_SYS)
const storeSys = {'shopify': 'Shopify', 'easyorders': 'EasyOrders', 'woocommerce': 'WooCommerce'};

/// is that store system linked? (the web's sysLinked: Shopify by its domain or the full link)
bool sysLinked(String k) {
  final me = Me.I.value;
  return switch (k) {
    'shopify' => me.m('shopify').s('domain').isNotEmpty || me.m('shopify').b('full'),
    'easyorders' => me.m('easyorders').b('connected'),
    _ => me.m('woocommerce').b('connected'),
  };
}

/// one store system per plan: [which] isn't linked, another one is, and the plan has no "bothstores" → the rule and the way to the
/// other one (unlink it first); empty when [which] can be linked
List<Widget> bothBlocked(BuildContext context, String which) {
  final others = storeSys.keys.where((k) => k != which && sysLinked(k)).toList();
  if (sysLinked(which) || others.isEmpty || Me.I.can('bothstores')) return const [];
  final names = storeSys.keys.where((k) => k == which || Me.I.can(k) || sysLinked(k)).map((k) => storeSys[k]).join(' أو ');
  final other = others.first;
  return [
    Note('🔗 باقتك فيها ربط متجر واحد: $names. خليك على متجر واحد: ألغي ربط ${storeSys[other]} الأول، وبعدها اربط ${storeSys[which]} بداله.', color: Sb.of(context).warn),
    OutlinedButton(onPressed: () => goTo(context, '/m/$other'), child: Text('افتح ${storeSys[other]} ←')),
  ];
}

/// «ℹ️ الربط بيعمل إيه؟ ←» on the link card: the «ℹ️ معلومات» tab (the last one since 2026-12-03, the user)
class PfMore extends StatelessWidget {
  const PfMore({super.key});
  @override
  Widget build(BuildContext context) => Align(
        alignment: AlignmentDirectional.centerStart,
        child: TextButton(
          // a small link under the card's title, not a 48dp button with its own empty band
          style: TextButton.styleFrom(padding: const EdgeInsets.symmetric(horizontal: 4), minimumSize: const Size(0, 32), tapTargetSize: MaterialTapTargetSize.shrinkWrap, visualDensity: VisualDensity.compact),
          onPressed: () => pfGo(context, 'info'),
          child: const Text('ℹ️ الربط بيعمل إيه؟ ←'),
        ),
      );
}

/// a card's icon: 'i:ship' = the line icon (the web's #ni-ship), anything else as it is written
Widget pfIcon(BuildContext context, String icon, double size) => !icon.startsWith('i:')
    ? Text(icon, style: TextStyle(fontSize: size, height: 1.3))
    : Icon(_pfIcons[icon.substring(2)] ?? Icons.circle_outlined, size: size + 2, color: Sb.of(context).brand);
const _pfIcons = {
  'link': Icons.link_rounded,
  'phone': Icons.smartphone_rounded,
  'edit': Icons.edit_outlined,
  'orders': Icons.receipt_long_outlined,
  'ship': Icons.local_shipping_outlined,
  'stats': Icons.bar_chart_rounded,
  'idea': Icons.lightbulb_outline_rounded,
  'offer': Icons.campaign_outlined,
  'box': Icons.inventory_2_outlined,
  'more': Icons.sync_rounded,
  'chat': Icons.chat_bubble_outline_rounded,
  'target': Icons.location_on_outlined,
  'inbox': Icons.shopping_cart_outlined,
  'users': Icons.people_outline_rounded,
  'files': Icons.folder_outlined,
  'shield': Icons.shield_outlined,
  'bot': Icons.schedule_rounded,
  'ask': Icons.help_outline_rounded,
  'back': Icons.keyboard_return_rounded,
};

/// the web's .why list: an icon, a bold line and a small one under it
class PfWhy extends StatelessWidget {
  final List<(String, String, String)> rows;
  const PfWhy(this.rows, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (final r in rows)
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 6),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            pfIcon(context, r.$1, 19),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(r.$2, style: const TextStyle(fontWeight: FontWeight.w700, height: 1.45)),
                Text(r.$3, style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
              ]),
            ),
          ]),
        ),
    ]);
  }
}

/// a tab that needs the store linked first: what it'll do, and the way to the link tab
class PfNeed extends StatelessWidget {
  final String text;
  const PfNeed(this.text, {super.key});
  @override
  Widget build(BuildContext context) => Panel(title: 'اربط متجرك الأول', sub: text, children: [
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: FilledButton(onPressed: () => DefaultTabController.maybeOf(context)?.animateTo(0), child: const Text('🔗 روح للربط ←')),
        ),
      ]);
}

/// is the chat already on [plat]'s site? (a domain of it in allowedOrigins): the tab's ✓
bool chatOn(String plat) {
  final me = Me.I.value;
  final hosts = me.s('allowedOrigins').split(',').map(ChatKit.host).where((h) => h.isNotEmpty).toList();
  final sh = [me.m('shopify').s('domain'), me.m('shopify').s('shop')].map(ChatKit.host).where((h) => h.isNotEmpty).toSet();
  final eo = {ChatKit.host(me.m('easyorders').s('url'))}..remove('');
  final wc = {ChatKit.host(me.m('woocommerce').s('url'))}..remove('');
  bool isSh(String h) => h.endsWith('.myshopify.com') || sh.contains(h);
  bool isEo(String h) => h.endsWith('.myeasyorders.com') || eo.contains(h);
  // WooCommerce is the owner's own domain: with or without www
  bool isWc(String h) => wc.contains(h) || wc.contains('www.$h') || wc.contains(h.replaceFirst(RegExp(r'^www\.'), ''));
  return switch (plat) {
    'shopify' => hosts.any(isSh),
    'easyorders' => hosts.any(isEo),
    'woocommerce' => hosts.any(isWc),
    // «موقع تاني»: a domain of a store system with its own page counts there
    _ => hosts.any((h) => !(isSh(h) && Me.I.can('shopify')) && !(isEo(h) && Me.I.can('easyorders')) && !(isWc(h) && Me.I.can('woocommerce'))),
  };
}

/// the chat on the store's site: 1. the line to paste, 2. where to paste it on [plat] (shopify | easyorders | woocommerce | site), 3. the domains
class ChatKit extends StatefulWidget {
  final String plat;
  /// linked through Sellybot's own Shopify app (the one-click bubble): no code to paste, only the domains (the web's #shopKit.kit-embed)
  final bool domainsOnly;
  const ChatKit({super.key, required this.plat, this.domainsOnly = false});
  static String host(String u) {
    final h = u.trim().toLowerCase().replaceFirst(RegExp(r'^https?://'), '').split(RegExp(r'[/?#:]')).first;
    return RegExp(r'^[a-z0-9.-]+\.[a-z]{2,}$').hasMatch(h) ? h : '';
  }

  @override
  State<ChatKit> createState() => _ChatKitState();
}

class _ChatKitState extends State<ChatKit> {
  final origins = TextEditingController();
  String msg = '';
  bool msgOk = false;

  Json get me => Me.I.value;
  String get embed => '<script src="${siteBase}widget.js" data-store="${Me.I.slug}" defer></script>';

  @override
  void initState() {
    super.initState();
    origins.text = me.s('allowedOrigins').split(',').where((x) => x.isNotEmpty).join(', ');
    origins.addListener(() => setState(() {}));
  }

  @override
  void dispose() {
    origins.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    setState(() => msg = '');
    try {
      final r = asJson(await Api.I.post('store.ashx', {'allowedOrigins': origins.text}));
      if (r.has('slug')) {
        Me.I.set(r);
      } else {
        await Me.I.reload();
      }
      if (!mounted) return;
      origins.text = me.s('allowedOrigins').split(',').where((x) => x.isNotEmpty).join(', ');
      setState(() {
        msg = 'اتحفظ ✅';
        msgOk = true;
      });
    } catch (e) {
      if (mounted) {
        setState(() {
          msg = errText(e);
          msgOk = false;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    if (widget.domainsOnly) return _domains(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Panel(title: '1. الكود بتاعك', sub: 'ده كود متجرك بالظبط، انسخه زي ما هو.', children: [
        CopyBox(embed, share: true),
        Text('💡 الجزء data-store="${Me.I.slug}" ده معرّف متجرك، ماتغيرهوش. انسخ الكود كله زي ما هو.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
      ]),
      const SizedBox(height: 12),
      _steps(context),
      const SizedBox(height: 12),
      _domains(context),
    ]);
  }

  Widget _steps(BuildContext context) {
    final s = Sb.of(context);
    final List<(String, String)> steps;
    String? tip;
    switch (widget.plat) {
      case 'shopify':
        steps = const [
          ('افتح لوحة Shopify', 'من Online Store (المتجر الإلكتروني) ← Themes (القوالب).'),
          ('افتح تعديل الكود', 'جنب القالب الحالي دوس على … ← Edit code.'),
          ('افتح ملف theme.liquid', 'من قسم layout على الشمال ← theme.liquid.'),
          ('الصق الكود', 'دوّر على </body> والصق الكود في السطر اللي قبله على طول.'),
          ('احفظ', 'دوس Save فوق على اليمين.'),
          ('ضيف دومين متجرك هنا', 'في خانة الدومينات تحت، عشان الشات يقبل يشتغل على موقعك.'),
          ('اقفل شات Shopify لو شغال', 'لو مفعّل Shopify Inbox هيظهر شاتين: من Online Store ← Themes ← Customize افتح App embeds واقفل Shopify Inbox ← Save.'),
          ('جرّب', 'افتح متجرك، هتلاقي الفقاعة في الركن. ممكن تاخد دقيقة لحد ما تظهر.'),
        ];
        if (Me.I.can('shopify')) tip = 'الكود بيحط الشات بس: عشان المساعد يعرف منتجاتك والكمية بالظبط ويتابع الأوردرات، اربط متجرك من تاب «🔗 الربط».';
      case 'easyorders':
        steps = const [
          ('افتح «اضافة كود للهيد»', 'من لوحة EasyOrders: الإعدادات ← اضافة كود للهيد (Add Header Code). لو فتحتلك «الصفحة غير موجودة»، اعمل Refresh أو ادخلها من القايمة بنفسك.'),
          ('الصق الكود', 'الصقه في مربع «كود الهيد» زي ما هو. هو أصلًا جوه <script>، فمش محتاج تزود حاجة.'),
          ('احفظ', 'دوس Save.'),
          ('لينك متجرك بيتضاف لوحده', 'لو متجرك متربط من تاب «الربط»، أول ما الفقاعة تفتح على لينك متجرك (اللي آخره .myeasyorders.com) بنضيفه للدومينات لوحدنا. دومينك الخاص (زي www.mystore.com) اكتبه في «لينك متجرك» في تاب «الربط» ودوس «حدّث دلوقتي». ولو متجرك مش متربط، حط لينكه في خانة الدومينات.'),
          ('جرّب', 'افتح متجرك، هتلاقي الفقاعة في الركن. ممكن تاخد دقيقة لحد ما تظهر.'),
        ];
        if (Me.I.can('easyorders')) tip = 'الكود بيحط الشات بس: عشان المساعد يعرف منتجاتك وأوردراتك ويأكد الطلبات على واتساب، اربط متجرك من تاب «🔗 الربط»، بضغطة واحدة.';
      case 'woocommerce':
        steps = const [
          ('نزّل إضافة WPCode', 'من لوحة WordPress ← إضافات ← إضافة إضافة (Plugins ← Add New Plugin)، دوّر على WPCode، ودوس «التثبيت الآن» (Install Now) وبعدين «تفعيل» (Activate).'),
          ('افتح Header & Footer', 'من القايمة: Code Snippets ← Header & Footer. (القايمة دي بتفضل بالإنجليزي حتى لو WordPress عندك عربي.)'),
          ('الصق الكود في الـ Footer', 'الصقه زي ما هو في خانة Footer، ودوس Save Changes.'),
          ('دومين متجرك بيتضاف لوحده', 'لو متجرك متربط من تاب «الربط»، لينك متجرك (هو واللي بـ www) بيتضاف للدومينات لوحده أول ما الربط يخلص. لو متجرك بيفتح كمان على دومين تاني ضيفه بإيدك. ولو مش متربط، حط دومينك في خانة الدومينات، ولو بيفتح بـ www ومن غيرها حط الاتنين.'),
          ('جرّب', 'افتح متجرك، هتلاقي الفقاعة في الركن. لو عندك إضافة كاش (زي LiteSpeed أو WP Rocket) امسح الكاش الأول.'),
        ];
        if (Me.I.can('woocommerce')) tip = 'الكود بيحط الشات بس: عشان المساعد يعرف منتجاتك وأسعار الشحن ويأكد الطلبات على واتساب، اربط متجرك من تاب «🔗 الربط».';
      default:
        steps = const [
          ('افتح مكان الأكواد المخصصة', 'في WordPress استخدم إضافة زي WPCode. وفي أي منصة تانية دوّر في الإعدادات على Custom Code أو «أكواد مخصصة».'),
          ('الصق الكود', 'قبل </body>، أو في الهيدر لو ده المتاح. الاتنين شغالين.'),
          ('احفظ وضيف الدومين', 'ضيف دومين موقعك في خانة الدومينات.'),
          ('جرّب', 'افتح موقعك، هتلاقي الفقاعة في الركن.'),
        ];
        tip = '📄 الداتا من ملفاتك: ارفع كتالوج المنتجات والأسعار والشحن (PDF أو Excel أو Word) من «🎓 علّم مساعدك»، والمساعد يرد منه.';
    }
    final tabs = DefaultTabController.maybeOf(context);
    final toLink = widget.plat != 'site' && tabs != null && tip != null;
    final where = switch (widget.plat) { 'shopify' => 'Shopify', 'easyorders' => 'EasyOrders', 'woocommerce' => 'WordPress', _ => 'موقعك' };
    return Panel(title: '2. حطه في $where', sub:widget.plat == 'site' ? 'نفس الكود بيشتغل على أي موقع:' : 'بياخد دقيقتين:', children: [
      Steps(steps),
      // «موقع تاني»: the steps for each kind of site (the CRO review: «دوّر على Custom Code» only)
      if (widget.plat == 'site')
        Note('موقعك على إيه؟\n• WordPress: إضافة WPCode ← Code Snippets ← Header & Footer ← الصق الكود في Footer ← Save Changes.\n• Wix: Settings ← Custom Code ← + Add Custom Code ← الصق الكود، واختار All pages و Body - end ← Apply (Wix بيطلب دومين مربوط بالموقع).\n• سلة وZid ومنصات تانية: دوّر في إعدادات المتجر على «كود مخصص» أو Custom Code أو Scripts. ولو مش لاقيه، ابعتلنا لينك موقعك ونقولك فين أو نحطه لك.', color: s.info),
      if (tip != null)
        Note(tip, color: s.info, action: toLink ? TextButton(onPressed: () => tabs.animateTo(0), child: const Text('🔗 الربط ←')) : widget.plat == 'site' ? TextButton(onPressed: () => goTo(context, '/m/data'), child: const Text('🎓 علّم مساعدك ←')) : null),
      fromComputer(context, 'لزق الكود في ثيم المتجر أو الموقع أسهل من الكمبيوتر. ابعت لنفسك اللينك وكمّل من هناك، أو انسخ الكود من هنا.'),
    ]);
  }

  Widget _domains(BuildContext context) {
    final s = Sb.of(context);
    final n = me.s('allowedOrigins').split(',').where((x) => x.isNotEmpty).length;
    final have = origins.text.split(RegExp(r'[\s,]+')).map(ChatKit.host).toSet();
    final sh = me.m('shopify'), eo = me.m('easyorders'), wc = me.m('woocommerce');
    final want = <String>{};
    for (final u in [sh.s('domain'), sh.s('shop'), eo.s('url'), wc.s('url')]) {
      final h = ChatKit.host(u);
      if (h.isNotEmpty && !have.contains(h)) want.add(h);
    }
    final p = widget.plat;
    final ph = p == 'easyorders'
        ? 'my-shop.myeasyorders.com, www.mystore.com'
        : p == 'site' || p == 'woocommerce'
            ? 'mystore.com, www.mystore.com'
            : 'my-shop.myshopify.com, www.mystore.com';
    final hint = p == 'easyorders'
        ? 'لينك متجرك على EasyOrders (اللي آخره .myeasyorders.com) بيتضاف هنا لوحده لو متجرك متربط. دومينك الخاص لو مربوط ضيفه بإيدك، وافصل بينهم بفاصلة.'
        : p == 'site'
            ? 'حط دومين موقعك، ولو بيفتح بـ www ومن غيرها حط الاتنين. افصل بينهم بفاصلة.'
            : p == 'woocommerce'
                ? 'لينك متجرك (هو واللي بـ www) بيتضاف هنا لوحده لو متجرك متربط. أي دومين تاني بيفتح عليه متجرك ضيفه بإيدك، وافصل بينهم بفاصلة.'
                : 'حط دومين Shopify بتاعك (اللي آخره .myshopify.com) وكمان دومينك الخاص لو عندك. افصل بينهم بفاصلة.';
    return Panel(title: widget.domainsOnly ? 'دومينات متجرك' : '3. دومينات متجرك', sub: 'الشات مش هيشتغل غير على المواقع اللي هنا (عشان محدش ياخد الكود ويستخدمه على حسابك).', children: [
      Align(
        alignment: AlignmentDirectional.centerStart,
        child: n > 0 ? Pill('✅ مضاف ${fmt(n)} دومين', color: s.ok) : Pill('⚠️ لسه مفيش دومين، الفقاعة مش هترد على موقعك لحد ما تضيفه', color: s.warn),
      ),
      Field(origins, 'الدومينات', hint: ph, multiline: true, dir: TextDirection.ltr, keyboard: TextInputType.url, helper: hint),
      if (want.isNotEmpty) ...[
        Text('عرفناهم من ربط متجرك، دوس عشان تضيفه:', style: TextStyle(color: s.muted, fontSize: 13)),
        Wrap(spacing: 8, runSpacing: 8, children: [
          for (final x in want)
            ActionChip(
              label: Text('+ $x', textDirection: TextDirection.ltr),
              onPressed: () {
                final v = origins.text.trim().replaceFirst(RegExp(r'[,\s]+$'), '');
                origins.text = v.isEmpty ? x : '$v, $x';
                _save();
              },
            ),
        ]),
      ],
      if (msg.isNotEmpty) Msg(msg, ok: msgOk),
      BusyButton('حفظ الدومينات', onPressed: _save),
    ]);
  }
}

/// «الشات على موقعك» (the home): the linked store's own screen, on its chat tab, else «🌐 موقع تاني» (the web's chatHome)
String chatHome() {
  final me = Me.I.value;
  if (Me.I.can('shopify') && me.m('shopify').s('domain').isNotEmpty) return '/m/shopify?tab=chat';
  if (Me.I.can('easyorders') && me.m('easyorders').b('connected')) return '/m/easyorders?tab=chat';
  if (Me.I.can('woocommerce') && me.m('woocommerce').b('connected')) return '/m/woocommerce?tab=chat';
  return '/m/install';
}

/// «📊 التحليلات» in the Shopify / EasyOrders / WooCommerce screens (the web's tab in those pages): what it shows, and the button to the numbers of
/// that source only (/m/stats?src=…; the app's menus have no «تحليلات متجري» since 2026-12-03)
class StatsLink extends StatelessWidget {
  final String src, name;
  /// false: the store isn't linked yet; the analytics screen then says «اربط متجرك الأول» with a way back to «🔗 الربط»
  final bool linked;
  const StatsLink({super.key, required this.src, required this.name, this.linked = true});
  @override
  Widget build(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        PfLead('📊 أرقام متجرك على $name بس: مبيعاتك وأوردراتك كل يوم أو أسبوع أو شهر، أكتر منتجات بتجيب فلوس، أحسن زباينك، وهدفك للشهر.'),
        const SizedBox(height: 12),
        FilledButton.icon(
          onPressed: () => GoRouter.of(context).push('/m/stats?src=$src${linked ? '' : '&off=1'}'),
          icon: const Text('📊', style: TextStyle(fontSize: 18)),
          label: Text('افتح تحليلات $name'),
        ),
      ]);
}
