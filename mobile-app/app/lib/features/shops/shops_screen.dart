// Phase 6: «المتاجر المؤجرة» (SellyStore), GET api/shop-admin.ashx, what super.js draws in admin.html.
// (2026-12-01, like the web: the page was too crowded) two tabs: «🏪 المتاجر» = the 4 KPIs, a row to «تشغيل المتاجر» (/shops/setup)
// and «كل المتاجر» with its search and «🔒 اقفل» / «🔓 افتحه تاني» on every store; «🚩 البلاغات والمشاكل» = the customers'
// reports («خلصت» = report) and «اللي فشل في آخر ٧ أيام». The stores waiting for review and the changes waiting for approval are
// on «طلبات الاشتراك» now (review_box.dart). A store opens /shops/<storeId>.
// (the paging sweep, 2026-12-13) the three lists are 10 a page from the server: ?page=&q= for the stores (the search goes there),
// &rp= for the new reports and &fp= for what failed, on every call, POSTs too. The KPIs come from `sum` (every store, not the page).
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import '../wa/widgets.dart' show PageNav;
import 'page_top.dart';
import 'widgets.dart';

class ShopsScreen extends StatefulWidget {
  const ShopsScreen({super.key});
  @override
  State<ShopsScreen> createState() => _ShopsScreenState();
}

class _ShopsScreenState extends State<ShopsScreen> with SingleTickerProviderStateMixin {
  late final tabs = TabController(length: 2, vsync: this);
  StreamSubscription<Json>? sub;
  String filt = '';
  bool own = false;   // «متاجر Sellybot»: the sample stores and the admin accounts', apart from the merchants (the user, 2026-12-17)
  int page = 1, rp = 1, fp = 1, seq = 0;
  int issues = 0;   // the new reports, on the second tab's name
  Json? data;
  Object? error;
  bool loading = false;
  final listTop = GlobalKey(), repTop = GlobalKey(), failTop = GlobalKey();

  @override
  void initState() {
    super.initState();
    load();
    // a store sent for review, a change or a customer's report arrives live: the lists follow (on the same pages)
    sub = Live.I.events.stream.listen((e) {
      final t = e.s('type');
      if (t == 'shop' || t == 'report') load();
    });
  }

  @override
  void dispose() {
    sub?.cancel();
    tabs.dispose();
    super.dispose();
  }

  /// the pages on screen and the search: every call carries them
  Map<String, String> get _q => {'page': '$page', 'rp': '$rp', 'fp': '$fp', if (filt.trim().isNotEmpty) 'q': filt.trim(), if (own) 'own': '1'};

  /// the three lists' pages from the server; the old ones stay on screen while the next ones load.
  /// [turn]: the list whose page was turned, its top comes back into view
  Future<void> load({GlobalKey? turn}) async {
    final my = ++seq;
    setState(() => loading = true);
    try {
      final d = asJson(await Api.I.get('shop-admin.ashx', q: _q));
      if (!mounted || my != seq) return;
      _take(d);
      if (turn != null) {
        pageTop(turn);
      } else {
        Badges.I.refresh();
      }
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() {
        error = e;
        loading = false;
      });
      if (data != null) toast(context, errText(e), error: true);
    }
  }

  void _take(Json d) {
    rememberTemplates(d);
    setState(() {
      data = d;
      page = d.i('page', 1);
      rp = d.i('rp', 1);
      fp = d.i('fp', 1);
      issues = d.m('sum').has('reports') ? d.m('sum').i('reports') : d.ls('reports').where((r) => r.s('status') == 'new').length;
      error = null;
      loading = false;
    });
  }

  Future<void> open(int id) async {
    await context.push('/shops/$id');
    await load();
  }

  Future<void> setup() async {
    await context.push('/shops/setup');
    await load();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final d = data;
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
      body: d == null
          ? (error != null && !loading
              ? ErrorState(message: errText(error!), onRetry: load)
              : const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator())))
          : Column(children: [
              SizedBox(height: 2, child: loading ? const LinearProgressIndicator(minHeight: 2) : null),
              Expanded(
                child: TabBarView(controller: tabs, children: [
                  // each tab pulls to refresh by itself
                  KeepTab(RefreshIndicator(onRefresh: load, child: Items(_list(context, d)))),
                  KeepTab(RefreshIndicator(onRefresh: load, child: Items(_issues(context, d)))),
                ]),
              ),
            ]),
    );
  }

  // ---------- 🏪 المتاجر ----------
  List<Widget> _list(BuildContext context, Json d) {
    final s = Sb.of(context);
    final l = d.ls('shops'), set = d.m('settings'), sum = d.m('sum');
    final wait = sum.i('review') + sum.i('change');
    final rep = sum.i('reports');
    final openTpl = set.ls('templates').where((t) => t.b('open')).length;
    final muted = TextStyle(color: s.muted, fontSize: 13);

    return [
      KpiGrid([
        Kpi(icon: '🏪', label: 'متاجر شغالة', value: fmt(sum.i('live')), sub: 'من ${fmt(sum.i('all'))}'),
        // the stores waiting for review are on «طلبات الاشتراك» now
        Kpi(icon: '⏳', label: 'مستنية مراجعتك', value: fmt(wait), sub: 'في «طلبات الاشتراك» ←', color: wait > 0 ? s.warn : null, onTap: () => context.go('/inbox?tab=requests')),
        Kpi(icon: '🧾', label: 'أوردرات ٣٠ يوم', value: fmt(sum.i('orders30')), sub: '${fmt(sum.i('visits30'))} زيارة'),
        Kpi(icon: '🚩', label: 'بلاغات جديدة', value: fmt(rep), sub: '${fmt(sum.i('fails'))} مشكلة في ٧ أيام ←', color: rep > 0 ? s.err : null, onTap: () => tabs.animateTo(1)),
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

      // ---- every store, 10 a page; the search goes to the server and starts at page 1 ----
      Section(key: listTop, title: own ? 'متاجر Sellybot' : 'متاجر التجار', sub: own ? 'المتاجر التجريبية اللي بتعرض القوالب، ومتاجر حسابات الأدمن.' : null, children: [
        Chips<bool>(
          values: const [false, true],
          selected: own,
          label: (v) => v ? 'متاجر Sellybot' : 'التجار',
          count: (v) => sum.i(v ? 'own' : 'all'),
          onSelect: (v) {
            own = v;
            page = 1;
            load();
          },
        ),
        SearchBox(
          hint: 'دوّر بالاسم أو اللينك أو الإيميل',
          initial: filt,
          delay: const Duration(milliseconds: 350),
          onChanged: (v) {
            filt = v;
            page = 1;
            load();
          },
        ),
        if (l.isEmpty) CardBox(child: EmptyState(filt.trim().isEmpty ? 'لسه مفيش متاجر.' : 'مفيش متجر بالاسم ده.', icon: '🏪')),
        for (final x in l)
          _ShopCard(x, key: ValueKey('sp-${x.i('id')}'), onTap: () => open(x.i('id')), onCloseOrOpen: () async {
            if (await shopCloseOrOpen(context, x)) await load();
          }),
        PageNav(
          page: d.i('page', 1),
          pages: d.i('pages', 1),
          total: d.i('total'),
          say: (k) => '${fmt(k)} متجر',
          onGo: (p) {
            page = p;
            load(turn: listTop);
          },
        ),
      ]),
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
      // ---- customers' reports (the new ones, 10 a page) ----
      if (rep.isNotEmpty)
        Section(key: repTop, title: '🚩 بلاغات الزباين', children: [
          for (final r in rep)
            CardBox(
              key: ValueKey('rep-${r.i('id')}'),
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
                    // the answer is the same pages again, without this report
                    final a = asJson(await Api.I.post('shop-admin.ashx', {'a': 'report', 'report': r.i('id')}, q: _q));
                    if (!mounted) return;
                    ++seq;
                    if (a.has('shops')) {
                      _take(a);
                    } else {
                      await load();
                    }
                    Badges.I.refresh();
                  }),
                ]),
              ]),
            ),
          PageNav(
            page: d.i('rp', 1),
            pages: d.i('rpages', 1),
            total: d.has('rtotal') ? d.i('rtotal') : rep.length,
            say: (k) => '${fmt(k)} بلاغ',
            onGo: (p) {
              rp = p;
              load(turn: repTop);
            },
          ),
        ]),

      // ---- what failed (10 a page) ----
      if (fails.isNotEmpty)
        Section(key: failTop, title: 'اللي فشل في آخر ٧ أيام', children: [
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
          PageNav(
            page: d.i('fp', 1),
            pages: d.i('fpages', 1),
            total: d.has('ftotal') ? d.i('ftotal') : fails.length,
            say: (k) => '${fmt(k)} مشكلة',
            onGo: (p) {
              fp = p;
              load(turn: failTop);
            },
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
  const _ShopCard(this.x, {super.key, required this.onTap, required this.onCloseOrOpen});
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
              if (x.b('demo')) Pill('تجريبي', color: s.info),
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
