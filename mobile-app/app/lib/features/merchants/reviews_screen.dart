// «⭐ آراء التجار» (admin-reviews.js, SellyReviews.cs, the user 2026-12-02): merchants rate Sellybot (1-5 stars, a comment, their
// name or «تاجر على Sellybot»), and nothing shows on the public page (reviews.html) until the admin publishes it. The admin still sees
// which store wrote it, even when its name is hidden. 10 a page from the server (the paging sweep, 2026-12-13), with a search:
// GET reviews&status=new|approved|rejected|all&page=&q= → {reviews, counts (follow the search), waiting (every new one), avg,
// page = the public page's link, pg / pages / total = the page on screen}. POST review-set {id, status, show} and POST review-delete
// {id, show} carry the same ?status=&page=&q= and answer the page on screen again. «✉️ ابعت للتجار رسالة التقييم» opens «أرقام التجار»
// with the ready message whose {لينك التقييم} the server fills with each merchant's own link.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import '../shops/page_top.dart';
import '../wa/widgets.dart' show PageNav;

class MerchantReviewsScreen extends StatefulWidget {
  const MerchantReviewsScreen({super.key});
  @override
  State<MerchantReviewsScreen> createState() => _MerchantReviewsScreenState();
}

const _filters = ['new', 'approved', 'rejected', 'all'];
const _fLabel = {'new': 'مستنية موافقتك', 'approved': 'منشورة', 'rejected': 'مرفوضة', 'all': 'الكل'};
const _empty = {
  'new': 'مفيش تقييمات مستنية موافقتك 👌',
  'approved': 'لسه مفيش تقييمات منشورة.',
  'rejected': 'مفيش تقييمات مرفوضة.',
  'all': 'لسه محدش من التجار قيّم Sellybot. ابعتلهم رسالة التقييم.',
};
const _pageUrl = 'https://sellybot.online/reviews.html';

/// the name the public page shows for a merchant who hid theirs (the server's anonName)
const anonName = 'تاجر على Sellybot';

/// ★★★★☆ in the site's gold, the empty ones in the line colour
class Stars extends StatelessWidget {
  final int n;
  final double size;
  const Stars(this.n, {super.key, this.size = 17});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context), k = n.clamp(0, 5);
    return Semantics(
      label: '${fmt(k)} من ٥ نجوم',
      excludeSemantics: true,
      child: Text.rich(
        TextSpan(children: [
          TextSpan(text: '★' * k, style: const TextStyle(color: Color(0xFFF2B01E))),
          TextSpan(text: '★' * (5 - k), style: TextStyle(color: s.line)),
        ]),
        style: TextStyle(fontSize: size, height: 1.2, letterSpacing: 1),
      ),
    );
  }
}

class _MerchantReviewsScreenState extends State<MerchantReviewsScreen> {
  String f = 'new', q = '';
  int pg = 1, seq = 0;
  Json? d;
  Object? error;
  bool loading = false;
  final scroll = ScrollController(), top = GlobalKey();

  @override
  void initState() {
    super.initState();
    load();
  }

  @override
  void dispose() {
    scroll.dispose();
    super.dispose();
  }

  /// this kind, this search, this page: every call carries them, the POSTs too
  Map<String, String> get _q => {'status': f, 'page': '$pg', if (q.trim().isNotEmpty) 'q': q.trim()};

  /// the page on screen from the server; the old page stays on screen while the next one loads
  Future<void> load({bool turn = false}) async {
    final my = ++seq;
    setState(() => loading = true);
    try {
      final r = await Api.I.sa('reviews', q: _q);
      if (!mounted || my != seq) return;
      _take(r);
      if (turn) pageTop(top, fallback: scroll);
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() {
        error = e;
        loading = false;
      });
      if (d != null) toast(context, errText(e), error: true);
    }
  }

  void _take(Json r) => setState(() {
        d = r;
        pg = r.i('pg', 1);
        error = null;
        loading = false;
      });

  void _filter(String v) {
    if (v == f) return;
    f = v;
    pg = 1;
    load();
  }

  Future<void> _set(Json r, String status, String done) async {
    final j = await Api.I.sa('review-set', body: {'id': r.i('id'), 'status': status, 'show': f}, q: _q);
    if (!mounted) return;
    ++seq;   // an older page still loading doesn't come over this answer
    _take(j);
    toast(context, done);
    Badges.I.refresh();
  }

  Future<void> _delete(Json r) async {
    final who = r.b('anon') ? anonName : r.s('name');
    if (!await confirm(context, title: 'تمسح التقييم ده؟', body: 'تقييم «$who» (${r.m('store').s('name')}) هيتمسح خالص ومش هيرجع، والتاجر يقدر يقيّم تاني.', ok: 'امسح التقييم', danger: true)) return;
    final j = await Api.I.sa('review-delete', body: {'id': r.i('id'), 'show': f}, q: _q);
    if (!mounted) return;
    ++seq;
    _take(j);
    toast(context, 'التقييم اتمسح');
    Badges.I.refresh();
  }

  @override
  Widget build(BuildContext context) {
    final x = d;
    return SbPage(
      title: 'آراء التجار',
      actions: [TextButton(onPressed: load, child: const Text('حدّث'))],
      body: x == null
          ? (error != null && !loading
              ? ErrorState(message: errText(error!), onRetry: load)
              : const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator())))
          : RefreshIndicator(onRefresh: load, child: _body(context, x)),
    );
  }

  Widget _body(BuildContext context, Json d) {
    final s = Sb.of(context);
    final counts = d.m('counts');
    final list = d.ls('reviews');
    final page = d.s('page', _pageUrl);
    final waiting = d.has('waiting') ? d.i('waiting') : counts.i('new');
    final approved = d.has('approved') ? d.i('approved') : counts.i('approved');   // the average is of every published one (not the search)
    return ListView(controller: scroll, physics: const AlwaysScrollableScrollPhysics(), padding: const EdgeInsets.only(top: 12, bottom: 28), children: [
      Padding(
        padding: const EdgeInsets.symmetric(horizontal: 16),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text('التجار بيقيّموا Sellybot بالنجوم وكلمتين، ويقدروا يخفوا اسمهم. أي تقييم مابيظهرش في صفحة التقييمات لحد ما توافق عليه.',
              style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
          const SizedBox(height: 12),
          KpiGrid([
            Kpi(label: 'المتوسط (المنشورة)', value: approved > 0 ? '${fmt(d.n('avg'), 1)} ★' : '—', icon: '⭐'),
            Kpi(label: 'منشورة', value: fmt(counts.i('approved')), icon: '✅', onTap: () => _filter('approved')),
            Kpi(label: 'مستنية موافقتك', value: fmt(waiting), icon: '⏳', color: waiting > 0 ? s.warn : null, onTap: () => _filter('new')),
            Kpi(label: 'كل التقييمات', value: fmt(counts.i('all')), icon: '🗂️', onTap: () => _filter('all')),
          ]),
          const SizedBox(height: 12),
          Wrap(spacing: 8, runSpacing: 8, children: [
            OutlinedButton.icon(onPressed: () => openUrl(context, page), icon: const Text('🔗'), label: const Text('صفحة التقييمات')),
            FilledButton.icon(onPressed: () => context.push('/merchants/phones?idea=rate'), icon: const Text('✉️'), label: const Text('ابعت للتجار رسالة التقييم')),
          ]),
          const SizedBox(height: 14),
          // the search goes to the server (the store's name, link and number, the review's words) and starts again at page 1
          SearchBox(
            key: top,
            hint: 'اسم المتجر، اللينك، الرقم، أو كلام التقييم',
            initial: q,
            delay: const Duration(milliseconds: 350),
            onChanged: (v) {
              q = v;
              pg = 1;
              load();
            },
          ),
        ]),
      ),
      const SizedBox(height: 8),
      Chips<String>(values: _filters, selected: f, label: (v) => _fLabel[v]!, count: (v) => counts.i(v), onSelect: _filter),
      SizedBox(height: 10, child: loading ? const Align(alignment: Alignment.bottomCenter, child: LinearProgressIndicator(minHeight: 2)) : null),
      if (list.isEmpty) q.trim().isNotEmpty ? const EmptyState('مفيش تقييمات مطابقة للبحث', icon: '🔍') : EmptyState(_empty[f]!, icon: '⭐'),
      for (final r in list) Padding(key: ValueKey('rv-${r.i('id')}'), padding: const EdgeInsets.fromLTRB(16, 0, 16, 10), child: _card(context, r)),
      Padding(
        padding: const EdgeInsets.symmetric(horizontal: 16),
        child: PageNav(
          page: d.i('pg', 1),
          pages: d.i('pages', 1),
          total: d.i('total'),
          say: (k) => '${fmt(k)} تقييم',
          onGo: (p) {
            pg = p;
            load(turn: true);
          },
        ),
      ),
    ]);
  }

  Widget _card(BuildContext context, Json r) {
    final s = Sb.of(context);
    final st = r.s('status'), anon = r.b('anon'), store = r.m('store');
    final via = switch (r.s('via')) { 'link' => 'من لينك الواتساب', 'app' => 'من التطبيق', 'wa' => 'من واتساب Sellybot', _ => 'من لوحة التحكم' };
    final (stLabel, stColor) = switch (st) {
      'approved' => ('✅ منشور', s.ok),
      'rejected' => ('مرفوض', s.err),
      _ => ('⏳ مستني موافقتك', s.warn),
    };
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Stars(r.i('stars'), size: 19),
          const SizedBox(width: 8),
          Expanded(child: Text(ago(r.s('updated', r.s('at'))), style: TextStyle(color: s.muted, fontSize: 12.5), overflow: TextOverflow.ellipsis)),
          Pill(stLabel, color: stColor),
        ]),
        const SizedBox(height: 8),
        Wrap(spacing: 6, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
          Text(anon ? anonName : r.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
          if (anon) Pill('🙈 مخفي الاسم', color: s.info),
          if (r.b('edited')) Pill('✏️ اتعدّل', color: s.muted),
        ]),
        const SizedBox(height: 6),
        r.s('text').trim().isEmpty
            ? Text('نجوم من غير كلام', style: TextStyle(color: s.muted, fontStyle: FontStyle.italic, fontSize: 13.5))
            : Text(r.s('text'), style: const TextStyle(fontSize: 14, height: 1.65)),
        const SizedBox(height: 10),
        // who really wrote it: the admin sees it even when the name is hidden
        InkWell(
          onTap: r.i('storeId') > 0 ? () => context.push('/stores/${r.i('storeId')}') : null,
          borderRadius: BorderRadius.circular(10),
          child: Container(
            padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 8),
            decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(10), border: Border.all(color: s.line)),
            child: Row(children: [
              const Text('🏪', style: TextStyle(fontSize: 15)),
              const SizedBox(width: 8),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(store.s('name'), style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 13.5)),
                  Text([store.s('slug'), if (store.s('phone').isNotEmpty) store.s('phone'), via, date(r.s('at'))].where((x) => x.isNotEmpty).join(' · '),
                      style: TextStyle(color: s.muted, fontSize: 12)),
                ]),
              ),
              if (r.i('storeId') > 0) Icon(Icons.chevron_left_rounded, color: s.muted),
            ]),
          ),
        ),
        const SizedBox(height: 10),
        Wrap(spacing: 8, runSpacing: 8, children: [
          if (st != 'approved') BusyButton('✅ انشر', onPressed: () => _set(r, 'approved', 'اتنشر في صفحة التقييمات ✅')),
          if (st == 'new') BusyButton('❌ ارفض', ghost: true, danger: true, onPressed: () => _set(r, 'rejected', 'اترفض، ومش هيظهر في صفحة التقييمات')),
          if (st == 'approved') BusyButton('🙈 اخفيها', ghost: true, onPressed: () => _set(r, 'rejected', 'اتشال من صفحة التقييمات')),
          if (st != 'new') BusyButton('↩️ رجّعها للمراجعة', ghost: true, onPressed: () => _set(r, 'new', 'رجع يستنى موافقتك')),
          BusyButton('🗑️ امسح', ghost: true, danger: true, onPressed: () => _delete(r)),
        ]),
      ]),
    );
  }
}
