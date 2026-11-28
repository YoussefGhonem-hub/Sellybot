// «تقييمات المنتجات» (desk.js V.reviews): from people who received the product only. The owner hides what isn't fit, shows it, and replies;
// they can't write or change a rating.
//   GET  reviews {st: ''|new|shown|hidden}     -> {list, n, avg, waiting}
//   POST review-do {id, st: shown|hidden, f} / {id, reply, f}   -> the list again
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'returns.dart' show Pics;

class ReviewsScreen extends StatefulWidget {
  const ReviewsScreen({super.key});
  @override
  State<ReviewsScreen> createState() => _ReviewsScreenState();
}

class _ReviewsScreenState extends State<ReviewsScreen> {
  String f = '';
  Json? L;
  Object? err;
  int seq = 0;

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
      final r = asJson(await Api.I.get('shop.ashx', q: {'a': 'reviews', 'st': f}));
      if (n != seq || !mounted) return;
      setState(() {
        L = r;
        err = null;
      });
    } catch (e) {
      if (n != seq || !mounted) return;
      setState(() => err = e);
      if (L != null) toast(context, errText(e), error: true);
    }
  }

  Future<void> _do(Json body) async {
    try {
      final r = asJson(await Api.I.post('shop.ashx', {'a': 'review-do', 'f': f, ...body}));
      if (!mounted) return;
      setState(() => L = r);
      ShopState.I.refresh();
      Badges.I.refresh();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _reply(Json r) async {
    final t = await prompt(context, title: 'ردك على التقييم', body: r.s('t').isEmpty ? 'من غير كلام' : r.s('t'), label: 'الرد (بيظهر تحت التقييم)', initial: r.s('reply'), multiline: true, maxLength: 500, ok: 'احفظ');
    if (t == null) return;
    await _do({'id': r.i('id'), 'reply': t});
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'التقييمات',
      body: L == null
          ? (err != null ? ErrorState(message: errText(err!), onRetry: _load) : const Center(child: CircularProgressIndicator()))
          : RefreshIndicator(onRefresh: _load, child: _body()),
    );
  }

  Widget _body() {
    final s = Sb.of(context);
    final list = L!.ls('list');
    final chips = [('', 'الكل', 0), ('new', 'مستنية مراجعتك', L!.i('waiting')), ('shown', 'ظاهرة', 0), ('hidden', 'مخفية', 0)];
    return ListView(physics: const AlwaysScrollableScrollPhysics(), padding: const EdgeInsets.only(top: 8, bottom: 96), children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(16, 0, 16, 10),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          const Expanded(child: Hint('من ناس استلمت المنتج بس. إنت تخفي اللي فيه كلام مش مناسب وترد، وماينفعش تكتب أو تغيّر تقييم.')),
          if (L!.i('n') > 0) ...[
            const SizedBox(width: 10),
            Column(children: [
              Text(fmt(L!.n('avg'), 1), style: const TextStyle(fontSize: 22, fontWeight: FontWeight.w700)),
              Stars(L!.n('avg').round()),
              Hint(plural(L!.i('n'), 'تقييم واحد', 'تقييمين', 'تقييمات', 'تقييم')),
            ]),
          ],
        ]),
      ),
      Chips<(String, String, int)>(
          values: chips,
          selected: chips.firstWhere((c) => c.$1 == f),
          label: (c) => c.$2,
          count: (c) => c.$3,
          onSelect: (c) {
            f = c.$1;
            _load();
          }),
      const SizedBox(height: 10),
      if (list.isEmpty) const EmptyState('لسه مفيش تقييمات. بعد يومين من كل استلام بنبعت للزبون يقيّم.', icon: '⭐'),
      for (final r in list)
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 0, 16, 10),
          child: CardBox(
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
              Row(children: [
                Stars(r.i('r')),
                const SizedBox(width: 8),
                Expanded(child: Text(r.s('name'), style: const TextStyle(fontWeight: FontWeight.w700))),
                if (r.s('st') == 'new') Pill('مستني', color: s.warn) else if (r.s('st') == 'hidden') Pill('مخفي', color: s.muted),
              ]),
              const SizedBox(height: 4),
              Wrap(crossAxisAlignment: WrapCrossAlignment.center, children: [
                Hint('${r.s('pn')}${r.s('opts').isNotEmpty ? ' · ${r.s('opts')}' : ''} · ${dateTime(unixIso(r.n('at')))}'),
                if (r.i('no') > 0) ...[
                  const Hint(' · أوردر '),
                  InkWell(onTap: () => context.push('/m/orders/${r.i('order')}'), child: Ltr('#${r.i('no')}', style: TextStyle(color: s.brand, fontSize: 13.5, decoration: TextDecoration.underline))),
                ],
              ]),
              if (r.s('t').isNotEmpty) ...[const SizedBox(height: 6), Text(r.s('t'))],
              if (r.ss('pics').isNotEmpty) ...[const SizedBox(height: 8), Pics(r.ss('pics'))],
              if (r.s('reply').isNotEmpty) ...[
                const SizedBox(height: 8),
                Container(
                  padding: const EdgeInsets.all(10),
                  decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(10)),
                  child: Text.rich(TextSpan(children: [const TextSpan(text: 'ردك: ', style: TextStyle(fontWeight: FontWeight.w700)), TextSpan(text: r.s('reply'))])),
                ),
              ],
              const SizedBox(height: 8),
              Buttons([
                if (r.s('st') == 'shown')
                  OutlinedButton(onPressed: () => _do({'id': r.i('id'), 'st': 'hidden'}), child: const Text('اخفيه'))
                else ...[
                  FilledButton(onPressed: () => _do({'id': r.i('id'), 'st': 'shown'}), child: const Text('اظهره')),
                  if (r.s('st') == 'new') OutlinedButton(onPressed: () => _do({'id': r.i('id'), 'st': 'hidden'}), child: const Text('اخفيه')),
                ],
                OutlinedButton(onPressed: () => _reply(r), child: Text(r.s('reply').isNotEmpty ? 'غيّر الرد' : 'رد عليه')),
              ]),
            ]),
          ),
        ),
    ]);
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
