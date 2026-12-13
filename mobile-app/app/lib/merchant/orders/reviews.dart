// «التقييمات» (desk.js V.reviews, ShopRevs.cs): every review of the products and of the store itself, from the order, WhatsApp, the product's
// page, the review link, or moved from EasyOrders / Shopify / a file. Every new one waits for the owner's OK before customers see it.
// The owner shows, hides, replies, and deletes the ones that aren't from a buyer (a buyer's can only be hidden); never writes or changes one.
//   GET  reviews {st: ''|new|shown|hidden, k: ''|p|s, src, r: 0|1..5, q, pg}
//        -> {list, found, page, pages, size (10 a page; a page past the end comes back as the last one), n, avg, all, waiting, hidden, hist[5], bySrc, link, eo, shopify}
//   POST review-do {id | ids, st: shown|hidden|del, reply?, f: the filters}   -> the same answer
//   POST review-import {from: eo|shopify}   -> {added, had, noProduct, missing, read}   (a CSV / Excel file: on the site only)
//   POST settings {settings: {reviews: {on|ask|anyone|store}}}   (the owner only; the server merges the keys it gets)
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../features/wa/widgets.dart' show PageNav;
import '../../ui/files.dart' show shareText;
import '../../ui/kit.dart';
import 'common.dart';
import '../shop/paged_rows.dart' show showTop;
import 'returns.dart' show Pics;

/// where a review came from (ShopRevs.Srcs)
const reviewSrc = <String, String>{
  'site': 'من الطلب',
  'wa': 'واتساب',
  'page': 'صفحة المنتج',
  'link': 'لينك التقييم',
  'eo': 'إيزي أوردرز',
  'shopify': 'شوبيفاي',
  'file': 'ملف',
};

const _stName = <String, (String, String)>{'new': ('مستني موافقتك', 'y'), 'shown': ('ظاهر', 'ok'), 'hidden': ('مخفي', 'g')};
const _stChip = <String, String>{'': 'الكل', 'new': 'مستنية موافقتك', 'shown': 'ظاهرة', 'hidden': 'مخفية'};
const _kName = <String, String>{'': 'الكل', 'p': 'منتجات', 's': 'المتجر نفسه'};

String _reviewsN(int n) => plural(n, 'تقييم واحد', 'تقييمين', 'تقييمات', 'تقييم');

class ReviewsScreen extends StatefulWidget {
  const ReviewsScreen({super.key});
  @override
  State<ReviewsScreen> createState() => _ReviewsScreenState();
}

class _ReviewsScreenState extends State<ReviewsScreen> {
  // the filters (the server's names)
  String st = '', k = '', src = '', q = '';
  int r = 0, pg = 1;
  int searchKey = 0;   // a new search box after «امسح الفلاتر»
  final _top = GlobalKey();   // the cards' top: a page turned brings it into view
  Json? L;
  Object? err;
  int seq = 0;
  bool busy = false;   // moving reviews in
  final sel = <int>{};
  bool picking = false;

  Map<String, String> get _f => {'st': st, 'k': k, 'src': src, 'r': '$r', 'q': q, 'pg': '$pg'};
  bool get _filtered => st.isNotEmpty || k.isNotEmpty || src.isNotEmpty || r > 0 || q.isNotEmpty;

  @override
  void initState() {
    super.initState();
    ShopState.I.load().then((_) {
      if (mounted) setState(() {});
    }).catchError((_) {});
    _load();
  }

  Future<void> _load() async {
    final n = ++seq;
    try {
      final res = asJson(await Api.I.get('shop.ashx', q: {'a': 'reviews', ..._f}));
      if (n != seq || !mounted) return;
      setState(() {
        _got(res);
        err = null;
        sel.removeWhere((id) => !res.ls('list').any((x) => x.i('id') == id));
      });
    } catch (e) {
      if (n != seq || !mounted) return;
      setState(() => err = e);
      if (L != null) toast(context, errText(e), error: true);
    }
  }

  /// the server's answer, 10 a page: a page past the end (the last one emptied) comes back as the last page
  void _got(Json res) {
    L = res;
    if (res.i('page') > 0) pg = res.i('page');
  }

  void _stopPicking() => setState(() {
        sel.clear();
        picking = false;
      });

  /// a filter changed: back to the first page, nothing picked
  void _set(VoidCallback f) {
    setState(() {
      f();
      pg = 1;
      sel.clear();
      picking = false;
    });
    _load();
  }

  void _page(int to) {
    setState(() {
      pg = to;
      sel.clear();
    });
    showTop(_top);
    _load();
  }

  Future<bool> _do(Json body, {String? done}) async {
    try {
      final res = asJson(await Api.I.post('shop.ashx', {'a': 'review-do', 'f': _f, ...body}));
      if (!mounted) return false;
      setState(() => _got(res));
      ShopState.I.refresh();
      Badges.I.refresh();
      if (done != null) toast(context, done);
      return true;
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
      return false;
    }
  }

  Future<void> _reply(Json x) async {
    final about = x.s('t').isNotEmpty ? x.s('t') : x.s('ti').isNotEmpty ? x.s('ti') : 'من غير كلام';
    final t = await prompt(context, title: 'ردك على التقييم', body: about, label: 'الرد (بيظهر تحت التقييم)', initial: x.s('reply'), multiline: true, maxLength: 500, ok: 'احفظ');
    if (t == null) return;
    await _do({'id': x.i('id'), 'reply': t}, done: t.isEmpty ? 'اتشال الرد' : 'اتحفظ الرد ✅');
  }

  Future<void> _del(Json x) async {
    final ok = await confirm(context, title: 'تمسح التقييم ده؟', body: 'هيتمسح خالص ومش هيرجع. لو عايزه يفضل عندك ومايظهرش، اخفيه بس.', ok: 'امسحه', danger: true);
    if (ok) await _do({'id': x.i('id'), 'st': 'del'}, done: 'اتمسح');
  }

  Future<void> _bulk(String to) async {
    if (sel.isEmpty) return;
    final ok = await _do({'ids': sel.toList(), 'st': to}, done: to == 'shown' ? 'اتنشروا ✅' : 'اتخفوا');
    if (ok && mounted) _stopPicking();
  }

  // ---------------------------------------------------------------- the top menu
  Future<void> _menu(String v) async {
    switch (v) {
      case 'link':
        await _linkSheet();
      case 'eo':
      case 'shopify':
        await _import(v);
      case 'file':
        await _info('📄 من ملف CSV أو Excel',
            'نقل التقييمات من ملف بيتعمل من موقع Sellybot على الكمبيوتر: «متجري» › «التقييمات» › «📥 انقل التقييمات» › «من ملف». نزّل الملف من التطبيق اللي كانت عليه تقييماتك وارفعه هناك، وهتلاقيها هنا مستنية موافقتك.');
      case 'settings':
        await _settings();
    }
  }

  Future<void> _linkSheet() async {
    final link = L?.s('link') ?? '';
    if (link.isEmpty) return;
    await showModalBottomSheet<void>(
      context: context,
      showDragHandle: true,
      useSafeArea: true,
      builder: (c) => Padding(
        padding: const EdgeInsets.fromLTRB(20, 0, 20, 24),
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const Text('🔗 لينك التقييم', style: TextStyle(fontSize: 17, fontWeight: FontWeight.w700)),
          const SizedBox(height: 6),
          const Hint('ابعته لزباينك على الواتساب أو حطه على صفحتك: يقيّموا منتج أو المتجر نفسه، والتقييم بيستنى موافقتك قبل ما يظهر.'),
          const SizedBox(height: 10),
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(color: Sb.of(c).soft, borderRadius: BorderRadius.circular(12)),
            child: SelectableText(link, textDirection: TextDirection.ltr),
          ),
          const SizedBox(height: 12),
          Buttons([
            FilledButton.icon(onPressed: () => copyText(c, link), icon: const Icon(Icons.copy_rounded, size: 19), label: const Text('انسخ')),
            OutlinedButton.icon(onPressed: () => shareText(c, link), icon: const Icon(Icons.share_outlined, size: 19), label: const Text('ابعته')),
          ]),
        ]),
      ),
    );
  }

  Future<void> _import(String from) async {
    final name = from == 'eo' ? 'إيزي أوردرز' : 'شوبيفاي';
    final ok = await confirm(context,
        title: 'تنقل التقييمات من $name؟', body: 'بنجيب تقييماتك من هناك ونربطها بمنتجاتك بالاسم. اللي اتنقل قبل كده مش بيتكرر، وكلها بتستنى موافقتك قبل ما تظهر.', ok: 'انقلها');
    if (!ok || !mounted) return;
    setState(() => busy = true);
    try {
      final x = asJson(await Api.I.post('shop.ashx', {'a': 'review-import', 'from': from}));
      if (!mounted) return;
      final missing = x.ss('missing');
      final lines = <String>[
        x.i('added') > 0 ? 'اتنقل ${_reviewsN(x.i('added'))}، ومستنيين موافقتك.' : 'مفيش تقييمات جديدة اتنقلت.',
        if (x.i('had') > 0) 'كان متنقل قبل كده: ${_reviewsN(x.i('had'))}.',
        if (x.i('noProduct') > 0) 'مالقيناش منتجهم عندك: ${_reviewsN(x.i('noProduct'))}${missing.isEmpty ? '' : '\n${missing.map((m) => '• $m').join('\n')}'}',
        if (x.has('read')) 'قريت من $name: ${_reviewsN(x.i('read'))}.',
      ];
      await _info('📥 من $name', lines.join('\n\n'));
      if (!mounted) return;
      if (x.i('added') > 0) {
        _set(() => st = 'new');
        Badges.I.refresh();
      }
    } catch (e) {
      if (mounted) await _info('مقدرناش ننقل من $name', errText(e));
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  /// sbAlert: a title, the words, one button
  Future<void> _info(String title, String body) => showDialog<void>(
        context: context,
        builder: (c) => AlertDialog(
          title: Text(title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          content: SingleChildScrollView(child: Text(body, style: TextStyle(color: Sb.of(c).muted, height: 1.6))),
          actionsAlignment: MainAxisAlignment.start,
          actions: [FilledButton(onPressed: () => Navigator.pop(c), child: const Text('تمام'))],
        ),
      );

  /// «⚙️ إعدادات التقييمات»: the store's switches (desk.js V.feat «التقييمات»); each one saves by itself
  Future<void> _settings() async {
    try {
      await ShopState.I.load();
    } catch (_) {}
    if (!mounted) return;
    final rv = ShopState.I.settings.m('reviews');
    final v = <String, bool>{for (final key in const ['on', 'ask', 'anyone', 'store']) key: rv.b(key, true)};
    final wa = ShopState.I.value.m('wa').b('linked');
    await showModalBottomSheet<void>(
      context: context,
      showDragHandle: true,
      useSafeArea: true,
      isScrollControlled: true,
      builder: (c) => StatefulBuilder(builder: (c, set) {
        Future<void> save(String key, bool to) async {
          set(() => v[key] = to);
          try {
            await Api.I.post('shop.ashx', {
              'a': 'settings',
              'settings': {
                'reviews': {key: to},
              },
            });
            await ShopState.I.refresh();
          } catch (e) {
            set(() => v[key] = !to);
            if (c.mounted) toast(c, errText(e), error: true);
          }
        }

        final on = v['on']!;
        return SingleChildScrollView(
          padding: const EdgeInsets.fromLTRB(20, 0, 20, 24),
          child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            const Text('⚙️ إعدادات التقييمات', style: TextStyle(fontSize: 17, fontWeight: FontWeight.w700)),
            const SizedBox(height: 4),
            const Hint('كل تقييم جديد بيستنى موافقتك قبل ما يظهر في المتجر.'),
            const SizedBox(height: 6),
            SwitchRow(title: 'تقييمات المنتجات', sub: 'بتظهر في المتجر بعد ما توافق عليها', value: on, onChanged: (x) => save('on', x)),
            SwitchRow(title: 'أي حد يقدر يقيّم من صفحة المنتج', sub: 'من غيرها: اللي استلم بس، من الطلب أو الواتساب', value: v['anyone']!, onChanged: on ? (x) => save('anyone', x) : null),
            SwitchRow(title: 'تقييم المتجر نفسه', sub: 'الزبون يقيّم المتجر كله مش منتج واحد', value: v['store']!, onChanged: on ? (x) => save('store', x) : null),
            SwitchRow(title: 'اطلب تقييم على الواتساب بعد الاستلام بيومين${wa ? '' : ' (محتاجة رقم واتساب مربوط)'}', value: v['ask']!, onChanged: on ? (x) => save('ask', x) : null),
          ]),
        );
      }),
    );
  }

  // ---------------------------------------------------------------- the screen
  @override
  Widget build(BuildContext context) {
    final owner = !Api.I.staff;
    return PopScope(
      canPop: !picking,
      onPopInvokedWithResult: (did, _) {
        if (!did && picking) _stopPicking();
      },
      child: SbPage(
        title: picking ? (sel.isEmpty ? 'اختار تقييمات' : 'اخترت ${fmt(sel.length)}') : 'التقييمات',
        leading: picking ? IconButton(tooltip: 'إلغاء', icon: const Icon(Icons.close_rounded), onPressed: _stopPicking) : null,
        actions: [
          if (picking && L != null)
            TextButton(
                onPressed: () => setState(() {
                      final ids = L!.ls('list').map((x) => x.i('id')).toList();
                      if (sel.containsAll(ids)) {
                        sel.clear();
                      } else {
                        sel.addAll(ids);
                      }
                    }),
                child: const Text('الكل'))
          else if (L != null) ...[
            IconButton(tooltip: 'اختار كذا تقييم', icon: const Icon(Icons.checklist_rounded), onPressed: () => setState(() => picking = true)),
            PopupMenuButton<String>(
              tooltip: 'أكتر',
              onSelected: _menu,
              itemBuilder: (_) => [
                if (L!.s('link').isNotEmpty) const PopupMenuItem(value: 'link', child: Text('🔗 لينك التقييم')),
                const PopupMenuItem(enabled: false, height: 32, child: Text('📥 انقل التقييمات')),
                if (L!.b('eo')) const PopupMenuItem(value: 'eo', child: Text('     من إيزي أوردرز')),
                if (L!.b('shopify')) const PopupMenuItem(value: 'shopify', child: Text('     من شوبيفاي')),
                const PopupMenuItem(value: 'file', child: Text('     من ملف (من الموقع)')),
                if (owner) const PopupMenuItem(value: 'settings', child: Text('⚙️ إعدادات التقييمات')),
              ],
            ),
          ],
        ],
        body: L == null
            ? (err != null ? ErrorState(message: errText(err!), onRetry: _load) : const Center(child: CircularProgressIndicator()))
            : Column(children: [
                if (busy) const LinearProgressIndicator(minHeight: 3),
                Expanded(child: RefreshIndicator(onRefresh: _load, child: _body())),
                if (picking) _bulkBar(),
              ]),
      ),
    );
  }

  Widget _bulkBar() {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
      decoration: BoxDecoration(color: s.card, border: Border(top: BorderSide(color: s.line))),
      child: Row(children: [
        Expanded(child: FilledButton(onPressed: sel.isEmpty ? null : () => _bulk('shown'), child: const Text('انشر المحدد'))),
        const SizedBox(width: 10),
        Expanded(child: OutlinedButton(onPressed: sel.isEmpty ? null : () => _bulk('hidden'), child: const Text('اخفي المحدد'))),
      ]),
    );
  }

  Widget _body() {
    final s = Sb.of(context);
    final l = L!;
    final list = l.ls('list');
    final bySrc = l.m('bySrc');
    String srcLabel(String x) => x.isEmpty ? 'الكل' : reviewSrc[x] ?? x;
    return ListView(physics: const AlwaysScrollableScrollPhysics(), padding: const EdgeInsets.only(top: 8, bottom: 96), children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(16, 0, 16, 10),
        child: KpiGrid([
          Kpi(icon: '⭐', label: 'كل التقييمات', value: fmt(l.i('all')), onTap: () => _set(() => st = '')),
          Kpi(icon: '✅', label: 'ظاهرة', value: fmt(l.i('n')), color: s.ok, onTap: () => _set(() => st = 'shown')),
          Kpi(icon: '⏳', label: 'مستنية موافقتك', value: fmt(l.i('waiting')), color: l.i('waiting') > 0 ? s.warn : null, onTap: () => _set(() => st = 'new')),
          Kpi(icon: '🙈', label: 'مخفية', value: fmt(l.i('hidden')), onTap: () => _set(() => st = 'hidden')),
          Kpi(icon: '📊', label: 'المتوسط', value: l.i('n') > 0 ? '${fmt(l.n('avg'), 1)} ⭐' : '—', sub: l.i('n') > 0 ? 'من ${_reviewsN(l.i('n'))} ظاهرة' : 'لسه مفيش تقييم ظاهر'),
        ]),
      ),
      if (l.i('n') > 0) Padding(padding: const EdgeInsets.fromLTRB(16, 0, 16, 10), child: _Hist(l.l('hist'), l.i('n'))),
      const Padding(
          padding: EdgeInsets.fromLTRB(16, 0, 16, 10), child: Hint('كل تقييم جديد بيستنى موافقتك قبل ما يظهر في المتجر. ماينفعش تكتب أو تغيّر تقييم: تنشره أو تخفيه أو ترد عليه.')),
      Chips<String>(values: _stChip.keys.toList(), selected: st, label: (x) => _stChip[x]!, count: (x) => x == 'new' ? l.i('waiting') : 0, onSelect: (x) => _set(() => st = x)),
      const SizedBox(height: 8),
      SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        padding: const EdgeInsets.symmetric(horizontal: 16),
        child: Row(children: [
          _Drop(
              label: 'النوع',
              value: _kName[k]!,
              on: k.isNotEmpty,
              onTap: () async {
                final x = await pickFrom<String>(context, title: 'النوع', items: _kName.keys.toList(), selected: k, label: (x) => _kName[x]!);
                if (x != null) _set(() => k = x);
              }),
          _Drop(
              label: 'المصدر',
              value: srcLabel(src),
              on: src.isNotEmpty,
              onTap: () async {
                final x = await pickFrom<String>(context,
                    title: 'المصدر', items: ['', ...reviewSrc.keys], selected: src, label: srcLabel, sub: (x) => x.isEmpty ? 'من كل مكان' : bySrc.i(x) > 0 ? _reviewsN(bySrc.i(x)) : 'مفيش');
                if (x != null) _set(() => src = x);
              }),
          _Drop(
              label: 'النجوم',
              value: r == 0 ? 'الكل' : '$r ★',
              on: r > 0,
              onTap: () async {
                final x = await pickFrom<int>(context, title: 'النجوم', items: const [0, 5, 4, 3, 2, 1], selected: r, label: (x) => x == 0 ? 'الكل' : '${'★' * x}  ($x)');
                if (x != null) _set(() => r = x);
              }),
          if (_filtered)
            TextButton(
                onPressed: () => _set(() {
                      st = k = src = q = '';
                      r = 0;
                      searchKey++;
                    }),
                child: const Text('امسح الفلاتر')),
        ]),
      ),
      Padding(
        padding: const EdgeInsets.fromLTRB(16, 8, 16, 10),
        child: SearchBox(
            key: ValueKey(searchKey), initial: q, hint: 'دوّر بالاسم أو الكلام أو الرقم أو المنتج…', delay: const Duration(milliseconds: 450), onChanged: (v) => _set(() => q = v)),
      ),
      if (_filtered && list.isNotEmpty) Padding(padding: const EdgeInsets.fromLTRB(16, 0, 16, 8), child: Hint('لقينا ${_reviewsN(l.i('found'))}')),
      if (list.isEmpty)
        _filtered
            ? const EmptyState('مفيش تقييمات بالفلاتر دي.', icon: '🔎')
            : const EmptyState('لسه مفيش تقييمات. بعد يومين من كل استلام بنبعت للزبون يقيّم، وتقدر تبعت «لينك التقييم» لزباينك من القايمة فوق.', icon: '⭐'),
      if (list.isNotEmpty)
        Column(key: _top, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          for (final x in list) Padding(padding: const EdgeInsets.fromLTRB(16, 0, 16, 10), child: _card(x)),
          // 10 a page with the pages' numbers (the user, 2026-12-13)
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 0, 16, 8),
            child: PageNav(page: l.i('page') < 1 ? 1 : l.i('page'), pages: l.i('pages') < 1 ? 1 : l.i('pages'), total: l.i('found'), per: l.i('size') > 0 ? l.i('size') : 10, say: _reviewsN, onGo: _page),
          ),
        ]),
    ]);
  }

  Widget _card(Json x) {
    final s = Sb.of(context);
    final id = x.i('id'), on = sel.contains(id), status = x.s('st');
    final store = x.i('product') == 0;
    void toggle() => setState(() {
          if (!sel.remove(id)) sel.add(id);
          picking = true;
        });
    return GestureDetector(
      onLongPress: toggle,
      child: CardBox(
        border: on ? s.brand : null,
        onTap: picking ? toggle : null,
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            if (picking) Padding(padding: const EdgeInsetsDirectional.only(end: 4), child: Checkbox(value: on, onChanged: (_) => toggle())),
            if (store)
              Container(width: 40, height: 40, alignment: Alignment.center, decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(10)), child: const Text('⭐', style: TextStyle(fontSize: 18)))
            else
              PicThumb(ShopState.I.img(x.s('im')), size: 40),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(store ? 'المتجر نفسه' : x.s('pn'), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700)),
                if (x.s('opts').isNotEmpty) Hint(x.s('opts')),
              ]),
            ),
            const SizedBox(width: 6),
            toneP(context, _stName, status),
          ]),
          const SizedBox(height: 8),
          Row(children: [
            Stars(x.i('r')),
            if (x.s('ti').isNotEmpty) ...[const SizedBox(width: 8), Expanded(child: Text(x.s('ti'), style: const TextStyle(fontWeight: FontWeight.w700)))],
          ]),
          if (x.s('t').isNotEmpty) ...[const SizedBox(height: 6), Text(x.s('t'), style: const TextStyle(height: 1.55))],
          if (x.ss('pics').isNotEmpty) ...[const SizedBox(height: 8), Pics(x.ss('pics'))],
          const SizedBox(height: 8),
          Wrap(spacing: 6, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
            Text(x.b('anon') ? 'من غير اسم' : x.s('name'), style: TextStyle(fontWeight: FontWeight.w600, color: x.b('anon') ? s.muted : s.ink)),
            if (x.b('buyer')) Pill('✓ اشترى فعلًا', color: s.ok),
            Pill(reviewSrc[x.s('src')] ?? x.s('src')),
          ]),
          const SizedBox(height: 2),
          Wrap(crossAxisAlignment: WrapCrossAlignment.center, children: [
            Hint(dateTime(unixIso(x.n('at')))),
            if (x.s('phone').isNotEmpty) ...[const Hint(' · '), Ltr(x.s('phone'), style: TextStyle(color: s.muted, fontSize: 13.5))],
            if (x.i('order') > 0 && x.i('no') > 0) ...[
              const Hint(' · أوردر '),
              InkWell(onTap: () => context.push('/m/orders/${x.i('order')}'), child: Ltr('#${x.i('no')}', style: TextStyle(color: s.brand, fontSize: 13.5, decoration: TextDecoration.underline))),
            ],
          ]),
          if (x.s('reply').isNotEmpty) ...[
            const SizedBox(height: 8),
            Container(
              padding: const EdgeInsets.all(10),
              decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(10)),
              child: Text.rich(TextSpan(children: [const TextSpan(text: 'ردك: ', style: TextStyle(fontWeight: FontWeight.w700)), TextSpan(text: x.s('reply'))])),
            ),
          ],
          if (!picking) ...[
            const SizedBox(height: 10),
            Buttons([
              if (status != 'shown') FilledButton(onPressed: () => _do({'id': id, 'st': 'shown'}, done: 'اتنشر ✅'), child: const Text('انشره')),
              if (status != 'hidden') OutlinedButton(onPressed: () => _do({'id': id, 'st': 'hidden'}, done: 'اتخفى'), child: const Text('اخفيه')),
              OutlinedButton(onPressed: () => _reply(x), child: Text(x.s('reply').isNotEmpty ? 'غيّر الرد' : 'رد')),
              if (!x.b('buyer'))
                OutlinedButton(
                    onPressed: () => _del(x), style: OutlinedButton.styleFrom(foregroundColor: s.err, side: BorderSide(color: s.err.withValues(alpha: .5))), child: const Text('امسحه')),
            ]),
          ],
        ]),
      ),
    );
  }
}

/// a filter button: «المصدر: واتساب ▾»
class _Drop extends StatelessWidget {
  final String label, value;
  final bool on;
  final VoidCallback onTap;
  const _Drop({required this.label, required this.value, required this.on, required this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsetsDirectional.only(end: 8),
      child: OutlinedButton(
        onPressed: onTap,
        style: OutlinedButton.styleFrom(
            visualDensity: VisualDensity.compact, foregroundColor: on ? s.brand : s.ink, side: BorderSide(color: on ? s.brand : s.line), padding: const EdgeInsets.symmetric(horizontal: 12)),
        child: Row(mainAxisSize: MainAxisSize.min, children: [
          Text('$label: ', style: TextStyle(color: s.muted, fontWeight: FontWeight.w500)),
          Text(value, style: TextStyle(fontWeight: on ? FontWeight.w700 : FontWeight.w500)),
          const Icon(Icons.arrow_drop_down_rounded, size: 20),
        ]),
      ),
    );
  }
}

/// how many shown reviews have 5, 4, ... 1 stars (hist[0] = 1 star)
class _Hist extends StatelessWidget {
  final List hist;
  final int n;
  const _Hist(this.hist, this.n);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    int at(int i) => i < hist.length && hist[i] is num ? (hist[i] as num).toInt() : 0;
    return CardBox(
      padding: const EdgeInsets.fromLTRB(14, 10, 14, 10),
      child: Column(children: [
        for (var star = 5; star >= 1; star--)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 2),
            child: Row(children: [
              SizedBox(width: 34, child: Text('$star ★', style: TextStyle(color: s.muted, fontSize: 13))),
              Expanded(
                child: ClipRRect(
                  borderRadius: BorderRadius.circular(99),
                  child: LinearProgressIndicator(value: n == 0 ? 0 : at(star - 1) / n, minHeight: 7, color: const Color(0xFFF2B01E), backgroundColor: s.line),
                ),
              ),
              SizedBox(width: 38, child: Text(fmt(at(star - 1)), textAlign: TextAlign.end, style: TextStyle(color: s.muted, fontSize: 13))),
            ]),
          ),
      ]),
    );
  }
}

/// ★★★★☆
class Stars extends StatelessWidget {
  final int n;
  const Stars(this.n, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Semantics(
      label: '${fmt(n)} من 5',
      child: Text.rich(TextSpan(children: [
        TextSpan(text: '★' * n.clamp(0, 5), style: const TextStyle(color: Color(0xFFF2B01E))),
        TextSpan(text: '★' * (5 - n.clamp(0, 5)), style: TextStyle(color: s.line)),
      ])),
    );
  }
}
