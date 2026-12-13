// «🏪 متاجر مستنية مراجعتك» and «✏️ تغييرات في متاجر شغالة محتاجة موافقة», on «طلبات الاشتراك» above the plan requests
// (2026-12-01, like admin.html's #rqShops: super.js P.review). GET api/shop-admin.ashx; nothing at all when no store is waiting.
// A store opens /shops/<storeId>, where the admin approves it or sends it back. The answer's `review` has every store waiting
// (the stores list itself is paged now); each part shows 10 a page here (the paging sweep, 2026-12-13).
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import '../wa/widgets.dart' show PageNav;
import 'page_top.dart';
import 'widgets.dart';

class ShopReviewBox extends StatefulWidget {
  /// goes up each time the requests list loads again (pull to refresh, a new request): the stores load again too
  final int gen;
  const ShopReviewBox({super.key, this.gen = 0});
  @override
  State<ShopReviewBox> createState() => _ShopReviewBoxState();
}

class _ShopReviewBoxState extends State<ShopReviewBox> {
  Json? d;
  StreamSubscription<Json>? sub;
  int wPg = 1, cPg = 1;   // the page of each part
  final wTop = GlobalKey(), cTop = GlobalKey();

  @override
  void initState() {
    super.initState();
    load();
    // a store sent for review, or a change, arrives live
    sub = Live.I.events.stream.listen((e) {
      if (e.s('type') == 'shop') load();
    });
  }

  @override
  void didUpdateWidget(ShopReviewBox old) {
    super.didUpdateWidget(old);
    if (old.gen != widget.gen) load();
  }

  @override
  void dispose() {
    sub?.cancel();
    super.dispose();
  }

  Future<void> load() async {
    try {
      final x = asJson(await Api.I.get('shop-admin.ashx'));
      rememberTemplates(x);
      if (mounted) setState(() => d = x);
    } catch (_) {
      // «متجري» off on this server, or no connection: the requests stay as they are
    }
  }

  Future<void> open(int id) async {
    await context.push('/shops/$id');
    if (!mounted) return;
    Badges.I.refresh();
    await load();
  }

  /// another page of one part, then its top back into view
  void go(VoidCallback set, GlobalKey top) {
    setState(set);
    pageTop(top);
  }

  @override
  Widget build(BuildContext context) {
    final x = d;
    if (x == null) return const SizedBox.shrink();
    final s = Sb.of(context);
    // every store waiting (an older server: the stores list, which had them all)
    final l = x.has('review') ? x.ls('review') : x.ls('shops');
    final wait = l.where((r) => r.s('status') == 'review').toList();
    final chg = l.where((r) => r.b('change') && r.s('status') == 'live').toList();
    if (wait.isEmpty && chg.isEmpty) return const SizedBox.shrink();
    final muted = TextStyle(color: s.muted, fontSize: 13);
    Widget row(Json r, List<Widget> lines, String btn, {bool main = true}) => CardBox(
          onTap: () => open(r.i('id')),
          child: Row(children: [
            Expanded(child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(r.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)), ...lines])),
            const SizedBox(width: 8),
            main ? FilledButton(onPressed: () => open(r.i('id')), child: Text(btn)) : OutlinedButton(onPressed: () => open(r.i('id')), child: Text(btn)),
          ]),
        );
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      if (wait.isNotEmpty)
        Section(key: wTop, title: '🏪 متاجر مستنية مراجعتك', sub: 'راجع المتجر قبل ما الزباين يشوفوه.', children: [
          for (final r in pageOf(wait, wPg))
            row(r, [
              ltr('${r.s('slug')}.${x.s('domain')}', style: muted, maxLines: 1),
              Text([r.s('email'), '${fmt(r.i('products'))} منتج', if (r.s('submitted').isNotEmpty) 'اتبعت ${ago(r.s('submitted'))}'].where((t) => t.isNotEmpty).join(' · '), style: muted),
            ], 'راجعه'),
          if (wait.length > 10) PageNav(page: wPg.clamp(1, pagesOf(wait.length)), pages: pagesOf(wait.length), total: wait.length, say: (k) => '${fmt(k)} متجر', onGo: (p) => go(() => wPg = p, wTop)),
        ]),
      if (wait.isNotEmpty && chg.isNotEmpty) const SizedBox(height: 12),
      if (chg.isNotEmpty)
        Section(key: cTop, title: '✏️ تغييرات في متاجر شغالة محتاجة موافقة', children: [
          for (final r in pageOf(chg, cPg))
            row(r, [
              Text(
                [
                  if (r.s('pendName').isNotEmpty) 'الاسم الجديد: ${r.s('pendName')}',
                  if (r.s('pendSlug').isNotEmpty) 'اللينك الجديد: ${r.s('pendSlug')}',
                  if (r.s('pendName').isEmpty && r.s('pendSlug').isEmpty) 'لوجو جديد',
                ].join(' · '),
                style: muted,
              ),
            ], 'شوفه', main: false),
          if (chg.length > 10) PageNav(page: cPg.clamp(1, pagesOf(chg.length)), pages: pagesOf(chg.length), total: chg.length, say: (k) => '${fmt(k)} تغيير', onGo: (p) => go(() => cPg = p, cTop)),
        ]),
    ]);
  }
}
