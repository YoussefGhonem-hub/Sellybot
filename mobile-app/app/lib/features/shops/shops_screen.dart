// Phase 6: «المتاجر المؤجرة» (SellyStore), GET api/shop-admin.ashx, what super.js draws in admin.html.
// (2026-12-01, like the web: the page was too crowded) two tabs: «🏪 المتاجر» = the 4 KPIs, a row to «تشغيل المتاجر» (/shops/setup)
// and «كل المتاجر» with its search and «🔒 اقفل» / «🔓 افتحه تاني» on every store; «🚩 البلاغات والمشاكل» = the customers'
// reports («خلصت» = report) and «اللي فشل في آخر ٧ أيام». The stores waiting for review and the changes waiting for approval are
// on «طلبات الاشتراك» now (review_box.dart). A store opens /shops/<storeId>.
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import 'widgets.dart';

class ShopsScreen extends StatefulWidget {
  const ShopsScreen({super.key});
  @override
  State<ShopsScreen> createState() => _ShopsScreenState();
}

class _ShopsScreenState extends State<ShopsScreen> with SingleTickerProviderStateMixin {
  final key = GlobalKey<LoadViewState<Json>>();
  late final tabs = TabController(length: 2, vsync: this);
  StreamSubscription<Json>? sub;
  String filt = '';
  int issues = 0;   // the new reports, on the second tab's name

  @override
  void initState() {
    super.initState();
    // a store sent for review, a change or a customer's report arrives live: the lists follow
    sub = Live.I.events.stream.listen((e) {
      final t = e.s('type');
      if (t == 'shop' || t == 'report') key.currentState?.reload();
    });
  }

  @override
  void dispose() {
    sub?.cancel();
    tabs.dispose();
    super.dispose();
  }

  Future<Json> load() async {
    final d = asJson(await Api.I.get('shop-admin.ashx'));
    rememberTemplates(d);
    Badges.I.refresh();
    final n = d.ls('reports').where((r) => r.s('status') == 'new').length;
    if (mounted && n != issues) setState(() => issues = n);
    return d;
  }

  Future<void> reload() async => key.currentState?.reload();

  Future<void> open(int id) async {
    await context.push('/shops/$id');
    await reload();
  }

  Future<void> setup() async {
    await context.push('/shops/setup');
    await reload();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'المتاجر المؤجرة',
      actions: [IconButton(tooltip: 'تشغيل المتاجر', icon: const Icon(Icons.tune_rounded), onPressed: setup)],
      bottom: TabBar(
        controller: tabs,
        labelColor: s.brand,
        unselectedLabelColor: s.muted,
        indicatorColor: s.brand,
        tabs: [
          const Tab(text: '🏪 المتاجر'),
          Tab(child: Row(mainAxisSize: MainAxisSize.min, children: [const Text('🚩 البلاغات والمشاكل'), const SizedBox(width: 6), CountDot(issues)])),
        ],
      ),
      body: LoadView<Json>(
        key: key,
        load: load,
        refresh: false,   // each tab pulls to refresh by itself
        builder: (context, d, reload) => TabBarView(controller: tabs, children: [
          KeepTab(RefreshIndicator(onRefresh: reload, child: Items(_list(context, d)))),
          KeepTab(RefreshIndicator(onRefresh: reload, child: Items(_issues(context, d)))),
        ]),
      ),
    );
  }

  // ---------- 🏪 المتاجر ----------
  List<Widget> _list(BuildContext context, Json d) {
    final s = Sb.of(context);
    final l = d.ls('shops'), set = d.m('settings');
    final live = l.where((x) => x.b('open')).length;
    final wait = l.where((x) => x.s('status') == 'review').length + l.where((x) => x.b('change') && x.s('status') == 'live').length;
    final rep = d.ls('reports').where((r) => r.s('status') == 'new').length;
    final fails = d.ls('fails').length;
    final openTpl = set.ls('templates').where((t) => t.b('open')).length;
    final q = filt.toLowerCase();
    final list = q.isEmpty ? l : l.where((x) => [x.s('name'), x.s('slug'), x.s('store'), x.s('email')].join(' ').toLowerCase().contains(q)).toList();
    final muted = TextStyle(color: s.muted, fontSize: 13);

    return [
      KpiGrid([
        Kpi(icon: '🏪', label: 'متاجر شغالة', value: fmt(live), sub: 'من ${fmt(l.length)}'),
        // the stores waiting for review are on «طلبات الاشتراك» now
        Kpi(icon: '⏳', label: 'مستنية مراجعتك', value: fmt(wait), sub: 'في «طلبات الاشتراك» ←', color: wait > 0 ? s.warn : null, onTap: () => context.go('/inbox?tab=requests')),
        Kpi(icon: '🧾', label: 'أوردرات ٣٠ يوم', value: fmt(l.fold<int>(0, (a, x) => a + x.i('orders30'))), sub: '${fmt(l.fold<int>(0, (a, x) => a + x.i('visits30')))} زيارة'),
        Kpi(icon: '🚩', label: 'بلاغات جديدة', value: fmt(rep), sub: '${fmt(fails)} مشكلة في ٧ أيام ←', color: rep > 0 ? s.err : null, onTap: () => tabs.animateTo(1)),
      ]),

      // ---- «تشغيل المتاجر», shipping, domains, more than one store: on their own screen ----
      CardBox(
        onTap: setup,
        child: Row(children: [
          const Text('⚙️', style: TextStyle(fontSize: 22)),
          const SizedBox(width: 12),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Text('تشغيل المتاجر', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
              Text('${set.b('on') ? 'مفتوحة لكل التجار' : 'مقفولة: تجار التجربة بس'} · ${fmt(openTpl)} قالب مفتوح', style: muted),
              Text('🚚 شركات الشحن · 🌐 دومين التاجر · 🏪 أكتر من متجر', style: TextStyle(color: s.muted, fontSize: 12)),
            ]),
          ),
          Icon(Icons.chevron_left_rounded, color: s.muted),
        ]),
      ),

      // ---- every store ----
      Section(title: 'كل المتاجر', children: [
        SearchBox(hint: 'دوّر بالاسم أو اللينك أو الإيميل', initial: filt, onChanged: (v) => setState(() => filt = v)),
      ]),
      if (list.isEmpty) CardBox(child: EmptyState(l.isEmpty ? 'لسه مفيش متاجر.' : 'مفيش متجر بالاسم ده.', icon: '🏪')),
      for (final x in list)
        _ShopCard(x, onTap: () => open(x.i('id')), onCloseOrOpen: () async {
          if (await shopCloseOrOpen(context, x)) await reload();
        }),
    ];
  }

  // ---------- 🚩 البلاغات والمشاكل ----------
  List<Widget> _issues(BuildContext context, Json d) {
    final s = Sb.of(context);
    final rep = d.ls('reports').where((r) => r.s('status') == 'new').toList();
    final fails = d.ls('fails');
    final muted = TextStyle(color: s.muted, fontSize: 13);
    if (rep.isEmpty && fails.isEmpty) return [const CardBox(child: EmptyState('مفيش بلاغات جديدة، ومفيش حاجة فشلت في آخر ٧ أيام.', icon: '🎉'))];
    return [
      // ---- customers' reports ----
      if (rep.isNotEmpty)
        Section(title: '🚩 بلاغات الزباين', children: [
          for (final r in rep)
            CardBox(
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                Row(children: [
                  Expanded(child: Text(r.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15))),
                  const SizedBox(width: 8),
                  Pill(reportReason(r.s('reason')), color: s.warn),
                ]),
                if (r.s('text').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: SelectableText(r.s('text'), style: const TextStyle(height: 1.6))),
                const SizedBox(height: 4),
                if (r.s('contact').isNotEmpty) Align(alignment: AlignmentDirectional.centerStart, child: ltr(r.s('contact'), style: muted, select: true)),
                if (r.s('page').isNotEmpty) Align(alignment: AlignmentDirectional.centerStart, child: ltr(r.s('page'), style: muted, select: true)),
                Text(ago(r.s('at')), style: muted),
                const SizedBox(height: 8),
                Row(children: [
                  OutlinedButton(onPressed: () => open(r.i('store')), child: const Text('المتجر')),
                  const SizedBox(width: 8),
                  BusyButton('خلصت', ghost: true, onPressed: () async {
                    await Api.I.post('shop-admin.ashx', {'a': 'report', 'report': r.i('id')});
                    Badges.I.refresh();
                    await reload();
                  }),
                ]),
              ]),
            ),
        ]),

      // ---- what failed ----
      if (fails.isNotEmpty)
        Section(title: 'اللي فشل في آخر ٧ أيام', children: [
          for (final f in fails)
            CardBox(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Row(children: [
                  Expanded(child: Text(failWhat(f.s('what')), style: const TextStyle(fontWeight: FontWeight.w700))),
                  Text(ago(f.s('at')), style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
                if (f.s('name').isNotEmpty) Text(f.s('name'), style: const TextStyle(fontSize: 14)),
                if (f.s('detail').isNotEmpty) SelectableText(f.s('detail'), style: muted),
              ]),
            ),
        ]),
    ];
  }
}

/// one row of «كل المتاجر»: the name, its state, the rent, products, orders and visits over 30 days, and «افتح» +
/// «🔒 اقفل» / «🔓 افتحه تاني» (super.js .sp-acts)
class _ShopCard extends StatelessWidget {
  final Json x;
  final VoidCallback onTap;
  final Future<void> Function() onCloseOrOpen;
  const _ShopCard(this.x, {required this.onTap, required this.onCloseOrOpen});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final st = x.s('status');
    return CardBox(
      onTap: onTap,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(
            child: Wrap(spacing: 6, crossAxisAlignment: WrapCrossAlignment.center, children: [
              Text(x.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
              if (x.b('tester')) Pill('تجربة', color: s.info),
            ]),
          ),
          Icon(Icons.chevron_left_rounded, color: s.muted),
        ]),
        Align(alignment: AlignmentDirectional.centerStart, child: ltr('${x.s('slug')} · ${x.s('email')}', style: TextStyle(color: s.muted, fontSize: 12.5), maxLines: 1)),
        const SizedBox(height: 8),
        Wrap(spacing: 6, runSpacing: 6, children: [
          shopStatus(context, st),
          if (st == 'live' && !x.b('open')) Pill('موقوف', color: s.err),
          if (x.i('reports') > 0) Pill('🚩 ${fmt(x.i('reports'))}', color: s.warn),
          if (x.b('wipe')) Pill('عدّى ${fmt(90)} يوم', color: s.err),
        ]),
        const SizedBox(height: 6),
        Text.rich(TextSpan(children: [
          TextSpan(text: 'الإيجار: ', style: TextStyle(color: s.muted)),
          TextSpan(text: rentText(x), style: const TextStyle(fontWeight: FontWeight.w600)),
        ]), style: const TextStyle(fontSize: 13.5)),
        const SizedBox(height: 8),
        StatRow([
          MiniStat('المنتجات', fmt(x.i('products'))),
          MiniStat('أوردرات ٣٠ يوم', fmt(x.i('orders30'))),
          MiniStat('زيارات ٣٠ يوم', fmt(x.i('visits30'))),
        ]),
        const SizedBox(height: 10),
        Row(children: [
          Expanded(child: OutlinedButton(onPressed: onTap, child: const Text('افتح'))),
          const SizedBox(width: 8),
          Expanded(
            child: st == 'closed'
                ? BusyButton('🔓 افتحه تاني', ghost: true, onPressed: onCloseOrOpen)
                : BusyButton('🔒 اقفل', ghost: true, danger: true, onPressed: onCloseOrOpen),
          ),
        ]),
      ]),
    );
  }
}
