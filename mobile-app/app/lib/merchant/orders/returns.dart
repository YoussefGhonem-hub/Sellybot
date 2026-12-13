// «المرتجعات والاستبدال» (desk.js V.returns, ship2.js retCard / retShip): the customers' requests from their account or their order's
// link, approved / refused / received (the quantity and the money back) / done; why things come back (the last 90 days); when a
// shipping company is linked, «المندوب يجيب المرتجع»; and «📦 رجعت من الشحن» (desk.js backRow, ShopVisits.Back): the orders the
// customer didn't take, the last 90 days, and the ones on their way back. /m/returns?st=back opens on it (the home's card).
// Both lists 10 a page (PagedRows; the user, 2026-12-13); another tab starts on page 1, an answer keeps the page.
//   GET  returns {st}                               -> {list, waiting, reasons: {by, prod}, back: {list, n, got30, back30, lost30}}
//        (st="" while «رجعت من الشحن» is on, like the web)
//   POST return-do {id, st, f, note?, tell?, restock?, refund?}   -> the list again
//   POST sback-go {id, c, collect, note, area}  sback-ask {id}  sback-cancel {id}  sback-label {id} (a PDF)  sback-got {id, restock, refund?}
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import '../shop/paged_rows.dart';
import 'actions.dart' show fmtPlain;
import 'common.dart';
import 'print.dart';
import 'talk.dart';

const _rs = <String, (String, String)>{
  'new': ('جديد', 'y'),
  'approved': ('اتوافق عليه', 'b'),
  'rejected': ('اترفض', 'g'),
  'received': ('وصل', 'b'),
  'done': ('خلص', 'ok'),
  'cancelled': ('الزبون لغاه', 'g'),
};
/// BW: coming = on its way back · back = came back, «وصلتني» not pressed · got = in the owner's hands
const _bw = <String, (String, String)>{
  'coming': ('راجع في الطريق', 'b'),
  'back': ('رجع، دوس «وصلتني» لما يوصلك', 'y'),
  'got': ('وصلك', 'g'),
};
const _backTone = {'asked': 'b', 'made': 'b', 'picked': 'b', 'going': 'b', 'took': 'b', 'returning': 'y', 'returned': 'ok', 'attempt': 'bad', 'cancelled': 'g', 'lost': 'bad', 'hold': 'y'};

class ReturnsScreen extends StatefulWidget {
  /// the filter it opens on: new (the default), approved, received, done, "" (all) or back («رجعت من الشحن»)
  final String st;
  const ReturnsScreen({super.key, this.st = 'new'});
  @override
  State<ReturnsScreen> createState() => _ReturnsScreenState();
}

class _ReturnsScreenState extends State<ReturnsScreen> {
  late String f = const {'new', 'approved', 'received', 'done', '', 'back'}.contains(widget.st) ? widget.st : 'new';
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
      final r = asJson(await Api.I.get('shop.ashx', q: {'a': 'returns', 'st': f == 'back' ? '' : f}));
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

  void _after() {
    ShopState.I.refresh();
    Badges.I.refresh();
  }

  Future<void> _do(Json r, String to) async {
    final res = await showModalBottomSheet<Json>(context: context, isScrollControlled: true, useSafeArea: true, showDragHandle: true, builder: (_) => _DoSheet(r: r, to: to, f: f));
    if (res == null || !mounted) return;
    setState(() => L = res);
    toast(context, 'اتحفظ ✅');
    _after();
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'المرتجعات',
      body: L == null
          ? (err != null ? ErrorState(message: errText(err!), onRetry: _load) : const Center(child: CircularProgressIndicator()))
          : RefreshIndicator(onRefresh: _load, child: _body()),
    );
  }

  Widget _body() {
    final s = Sb.of(context);
    final list = L!.ls('list'), reasons = L!.m('reasons');
    final days = ShopState.I.settings.i('returnsDays', 14);
    final bk = L!.m('back'), isB = f == 'back', back = bk.ls('list');
    final chips = [('new', 'جديدة', L!.i('waiting')), ('approved', 'اتوافق عليها', 0), ('received', 'وصلت', 0), ('done', 'خلصت', 0), ('', 'الكل', 0), ('back', '📦 رجعت من الشحن', bk.i('n'))];
    return ListView(physics: const AlwaysScrollableScrollPhysics(), padding: const EdgeInsets.only(top: 8, bottom: 96), children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(16, 0, 16, 10),
        child: Hint(isB
            ? 'أوردرات الزبون مااستلمهاش: رجعت من شركة الشحن، أو إنت علّمت عليها «رجع». آخر 90 يوم.'
            : 'الزبون بيطلبها من حسابه أو من لينك طلبه، خلال ${fmt(days)} يوم من الاستلام. لما القطعة توصلك دوس «وصلتني» فالكمية ترجع.'),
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
      if (isB) ...[
        ?_rate(bk),
        if (back.isEmpty) const EmptyState('مفيش أوردرات رجعت من الشحن في آخر 90 يوم 👌', icon: '📦'),
        if (back.isNotEmpty)
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 0, 16, 10),
            child: PagedRows<Json>(key: const ValueKey('rt-back'), items: back, gap: 10, say: ordersN, row: (context, x) => _backRow(s, x)),
          ),
      ] else ...[
        if (list.isEmpty) EmptyState(f == 'new' ? 'مفيش طلبات مستنية ردك.' : 'مفيش حاجة هنا.', icon: '↩️'),
        if (list.isNotEmpty)
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 0, 16, 10),
            child: PagedRows<Json>(key: ValueKey('rt-$f'), items: list, gap: 10, say: (n) => plural(n, 'طلب واحد', 'طلبين', 'طلبات', 'طلب'), row: (context, r) => _card(s, r)),
          ),
      ],
      if (reasons.l('by').isNotEmpty)
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 6, 16, 0),
          child: Box(title: 'أسباب المرتجع', trailing: const Hint('آخر 90 يوم'), children: [
            _Bars(reasons.l('by')),
            if (reasons.l('prod').isNotEmpty) ...[const SizedBox(height: 12), const Text('أكتر منتجات بترجع', style: TextStyle(fontWeight: FontWeight.w700)), const SizedBox(height: 6), _Bars(reasons.l('prod'))],
          ]),
        ),
    ]);
  }

  Widget _card(Sb s, Json r) {
    final st = r.s('st'), ex = r.s('kind') == 'exchange';
    final pics = r.ss('pics');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(
            child: Wrap(crossAxisAlignment: WrapCrossAlignment.center, children: [
              Text(ex ? '🔁 استبدال · أوردر ' : '↩️ استرجاع · أوردر ', style: const TextStyle(fontWeight: FontWeight.w700)),
              InkWell(onTap: () => context.push('/m/orders/${r.i('order')}'), child: Ltr('#${r.i('no')}', style: TextStyle(color: s.brand, fontWeight: FontWeight.w700, decoration: TextDecoration.underline))),
            ]),
          ),
          const SizedBox(width: 8),
          toneP(context, _rs, st),
        ]),
        const SizedBox(height: 4),
        Wrap(crossAxisAlignment: WrapCrossAlignment.center, children: [Hint('${r.s('name')} · '), Ltr(r.s('phone'), style: TextStyle(color: s.muted, fontSize: 13.5)), Hint(' · ${dateTime(unixIso(r.n('at')))}')]),
        const SizedBox(height: 6),
        for (final i in r.ls('items'))
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 4),
            child: Row(children: [
              PicThumb(ShopState.I.img(i.s('im')), size: 42),
              const SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(i.s('n'), style: const TextStyle(fontWeight: FontWeight.w600)),
                  Hint([i.s('o'), '× ${fmt(i.i('q'))}', if (i.s('toText').isNotEmpty) 'بدله: ${i.s('toText')}'].where((x) => x.isNotEmpty).join(' · ')),
                ]),
              ),
              Text(egp(i.n('t')), style: const TextStyle(fontWeight: FontWeight.w700)),
            ]),
          ),
        const SizedBox(height: 4),
        Text.rich(TextSpan(children: [const TextSpan(text: 'السبب: ', style: TextStyle(fontWeight: FontWeight.w700)), TextSpan(text: r.s('why')), if (r.s('note').isNotEmpty) TextSpan(text: '\n${r.s('note')}')])),
        if (pics.isNotEmpty) ...[const SizedBox(height: 8), Pics(pics)],
        if (r.s('reply').isNotEmpty) Hint('ردك: ${r.s('reply')}'),
        if (r['refund'] != null && r.s('kind') == 'return') Hint('هيرجعله ${egp(r.n('refund'))}${r.b('restocked') ? '، والكمية رجعت' : ''}'),
        ..._retCard(s, r),
        const SizedBox(height: 8),
        Buttons([
          if (st == 'new') ...[
            FilledButton(onPressed: () => _do(r, 'approved'), child: const Text('وافق')),
            OutlinedButton(onPressed: () => _do(r, 'rejected'), child: const Text('ارفض')),
          ],
          if (st == 'approved') FilledButton(onPressed: () => _do(r, 'received'), child: const Text('وصلتني')),
          if (st == 'received') FilledButton(onPressed: () => _do(r, 'done'), child: Text(ex ? 'بعتّله البديل' : 'رجّعت الفلوس')),
          ?_retShip(r),
          if (inboxOn()) TalkButton(r.s('phone')),
          OutlinedButton.icon(onPressed: () => openWhatsApp(context, r.s('phone')), icon: const Icon(Icons.chat_rounded, size: 18), label: const Text('واتساب')),
        ]),
      ]),
    );
  }

  // ---------- «📦 رجعت من الشحن» ----------
  /// the last 30 days: how many came back out of what reached the customers
  Widget? _rate(Json bk) {
    final got = bk.i('got30'), back = bk.i('back30');
    if (back <= 0) return null;
    final rate = (back / (got + back) * 100).round();
    return Padding(
      padding: const EdgeInsets.fromLTRB(16, 0, 16, 10),
      child: Hint('آخر 30 يوم: رجع ${ordersN(back)} من ${fmt(got + back)} وصلوا للزباين (${fmt(rate)}٪).${rate >= 20 ? ' النسبة عالية: جرّب تأكيد الطلب على الواتساب قبل الشحن، أو عربون، من «الإعدادات».' : ''}'),
    );
  }

  /// desk.js backRow: the order, where it is, who, how much, the company, when, why; «افتح الأوردر» and «💬 كلّمه في محادثاتي»
  Widget _backRow(Sb s, Json x) {
    final way = x.s('way');
    void open() => context.push('/m/orders/${x.i('id')}');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Expanded(
            child: Wrap(crossAxisAlignment: WrapCrossAlignment.center, children: [
              const Text('📦 أوردر ', style: TextStyle(fontWeight: FontWeight.w700)),
              InkWell(onTap: open, child: Ltr('#${x.i('no')}', style: TextStyle(color: s.brand, fontWeight: FontWeight.w700, decoration: TextDecoration.underline))),
            ]),
          ),
          const SizedBox(width: 8),
          Flexible(child: toneP(context, _bw, way)),
        ]),
        const SizedBox(height: 4),
        Wrap(crossAxisAlignment: WrapCrossAlignment.center, children: [
          Hint('${x.s('name')} · '),
          Ltr(x.s('phone'), style: TextStyle(color: s.muted, fontSize: 13.5)),
          Hint(' · ${egp(x.n('total'))}${x.s('carrier').isNotEmpty ? ' · ${x.s('carrier')}' : ''} · ${dateTime(unixIso(x.n('at')))}'),
        ]),
        if (x.s('why').isNotEmpty) ...[
          const SizedBox(height: 4),
          Text.rich(TextSpan(children: [const TextSpan(text: 'السبب: ', style: TextStyle(fontWeight: FontWeight.w700)), TextSpan(text: x.s('why'))])),
        ],
        const SizedBox(height: 8),
        Buttons([
          way == 'back' ? FilledButton(onPressed: open, child: const Text('افتح الأوردر')) : OutlinedButton(onPressed: open, child: const Text('افتح الأوردر')),
          if (inboxOn()) TalkButton(x.s('phone')),
        ]),
      ]),
    );
  }

  // ---------- «المندوب يجيب المرتجع» (ship2.js) ----------
  Widget? _retShip(Json r) {
    final k = r.mOrNull('pk');
    if (k == null) return null;
    final x = k.mOrNull('ship');
    final st = x?.s('state') ?? '';
    if (x != null && (st == 'live' || st == 'making' || (st == 'done' && x.b('back')))) return null;
    if (x != null && st == 'unsure') return BusyButton('اسأل ${x.s('cName')}', onPressed: () => _sb('sback-ask', x.i('id'), 'اتحدّثت ✅'));
    if (k.b('can') && k.ls('cos').isNotEmpty) return FilledButton(onPressed: () => _go(r), child: Text('🚚 المندوب يجيب ${r.s('kind') == 'exchange' ? 'الاستبدال' : 'المرتجع'}'));
    return null;
  }

  List<Widget> _retCard(Sb s, Json r) {
    final x = r.mOrNull('pk')?.mOrNull('ship');
    if (x == null) return const [];
    final st = x.s('state');
    if (st == 'failed') return x.s('err').isNotEmpty ? [const SizedBox(height: 6), Risk(x.s('err'))] : const [];
    final tone = st == 'unsure' ? 'bad' : st == 'off' ? 'g' : _backTone[x.s('ours')] ?? 'b';
    return [
      const SizedBox(height: 8),
      Container(
        padding: const EdgeInsets.all(10),
        decoration: BoxDecoration(border: Border.all(color: s.line), borderRadius: BorderRadius.circular(12)),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            Expanded(child: Text('🚚 ${x.s('cName')}${x.s('tracking').isNotEmpty ? ' · ${x.s('tracking')}' : ''}', style: const TextStyle(fontWeight: FontWeight.w700))),
            Pill(x.s('text'), color: toneColor(context, tone)),
          ]),
          if (x.n('collect') > 0) Hint('المندوب بيحصّل الفرق: ${egp(x.n('collect'))}'),
          if (x.s('why').isNotEmpty) Hint(x.s('why')),
          if (st == 'unsure') Risk(x.s('err')),
          if (x.s('told').isNotEmpty)
            const Hint('الزبون عرف على الواتساب إن المندوب جاي.')
          else if (x.s('tellDue').isNotEmpty)
            Hint('رسالة الزبون هتتبعت ${dateTime(x.s('tellDue'))}.')
          else if (x.s('tellNote').isNotEmpty)
            Hint(x.s('tellNote'), color: s.warn),
          const SizedBox(height: 6),
          Buttons([
            if (x.b('back') && !x.b('got')) FilledButton(onPressed: () => _got(x, r), child: const Text('وصلتني')),
            if (x.s('tracking').isNotEmpty && st != 'off' && !(x.s('c') == 'bosta' && x.s('kind') != 'exchange')) OutlinedButton(onPressed: () => _label(x), child: const Text('البوليصة')),
            if (x.s('url').isNotEmpty) OutlinedButton(onPressed: () => openUrl(context, x.s('url')), child: const Text('صفحة التتبع')),
            if (st == 'live') BusyButton('حدّث الحالة', ghost: true, onPressed: () => _sb('sback-ask', x.i('id'), 'اتحدّثت ✅')),
            if (x.b('canCancel'))
              OutlinedButton(
                style: OutlinedButton.styleFrom(foregroundColor: s.err, side: BorderSide(color: s.err.withValues(alpha: .5))),
                onPressed: () async {
                  if (!await confirm(context, title: 'تلغي طلب المندوب؟', body: 'تلغي طلب المندوب؟ الطلب نفسه هيفضل زي ما هو، وتقدر تطلبه تاني.', ok: 'الغيه', danger: true)) return;
                  await _sb('sback-cancel', x.i('id'), 'اتلغى.');
                },
                child: const Text('الغيه'),
              ),
          ]),
          if (x.s('tracking').isNotEmpty && x.s('c') == 'bosta' && x.s('kind') != 'exchange' && st == 'live') const Hint('مندوب بوسطة بيجيب بوليصة المرتجع معاه.'),
          if (!x.b('canCancel') && x.b('noCancel') && st == 'live' && (x.s('ours') == 'asked' || x.s('ours') == 'made')) Hint('الإلغاء من حسابك على ${x.s('cName')}، وهنعرف لوحدنا خلال ساعة.'),
          if (x.ls('events').isNotEmpty) ...[
            const SizedBox(height: 6),
            Expand(
              title: 'حركة الشحنة',
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                for (final e in x.ls('events'))
                  Padding(padding: const EdgeInsets.symmetric(vertical: 4), child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [Text(e.s('t'), style: const TextStyle(fontWeight: FontWeight.w600)), Hint(dateTime(e.s('at')))])),
              ]),
            ),
          ],
        ]),
      ),
    ];
  }

  Future<void> _sb(String a, int id, String done) async {
    try {
      await Api.I.post('shop.ashx', {'a': a, 'id': id});
      if (!mounted) return;
      toast(context, done);
      _after();
      await _load();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _label(Json x) async {
    try {
      final f = await shopFile({'a': 'sback-label', 'id': x.i('id')});
      if (!mounted) return;
      await shareLabelFile(context, f.bytes, f.type, f.name.startsWith('labels') ? 'return-${x.s('tracking')}.pdf' : f.name);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _go(Json r) async {
    final done = await showModalBottomSheet<Json>(context: context, isScrollControlled: true, useSafeArea: true, showDragHandle: true, builder: (_) => _BackSheet(r: r));
    if (done == null || !mounted) return;
    toast(context, done.b('had') ? 'المندوب متطلب قبل كده.' : 'المندوب اتطلب ✅');
    _after();
    await _load();
  }

  Future<void> _got(Json x, Json r) async {
    final ok = await showModalBottomSheet<bool>(context: context, isScrollControlled: true, useSafeArea: true, showDragHandle: true, builder: (_) => _GotSheet(x: x, r: r));
    if (ok != true || !mounted) return;
    toast(context, 'اتسجّل ✅');
    _after();
    await _load();
  }
}

/// the return's pictures (paths of the store's pictures); a tap shows one big
class Pics extends StatelessWidget {
  final List<String> paths;
  const Pics(this.paths, {super.key});
  @override
  Widget build(BuildContext context) => Wrap(spacing: 8, runSpacing: 8, children: [
        for (final p in paths)
          GestureDetector(
            onTap: () => showDialog(
              context: context,
              builder: (c) => Dialog(insetPadding: const EdgeInsets.all(12), child: InteractiveViewer(child: Image.network(ShopState.I.img(p, big: true), fit: BoxFit.contain, errorBuilder: (_, _, _) => const Padding(padding: EdgeInsets.all(30), child: Icon(Icons.broken_image_outlined))))),
            ),
            child: PicThumb(ShopState.I.img(p), size: 72),
          ),
      ]);
}

class _Bars extends StatelessWidget {
  final List rows;
  const _Bars(this.rows);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final l = rows.whereType<List>().where((x) => x.length > 1).toList();
    final mx = l.fold<num>(1, (a, x) => x[1] is num && (x[1] as num) > a ? x[1] as num : a);
    return Column(children: [
      for (final x in l)
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 3),
          child: Row(children: [
            Expanded(flex: 4, child: Text('${x[0]}', maxLines: 1, overflow: TextOverflow.ellipsis)),
            const SizedBox(width: 8),
            Expanded(
              flex: 5,
              child: ClipRRect(
                borderRadius: BorderRadius.circular(99),
                child: LinearProgressIndicator(value: ((x[1] is num ? x[1] as num : 0) / mx).clamp(.03, 1).toDouble(), minHeight: 8, color: s.brand, backgroundColor: s.line),
              ),
            ),
            const SizedBox(width: 8),
            Text(fmt(x[1] is num ? x[1] as num : 0)),
          ]),
        ),
    ]);
  }
}

/// approve / refuse / received / done
class _DoSheet extends StatefulWidget {
  final Json r;
  final String to, f;
  const _DoSheet({required this.r, required this.to, required this.f});
  @override
  State<_DoSheet> createState() => _DoSheetState();
}

class _DoSheetState extends State<_DoSheet> {
  final note = TextEditingController();
  late final refund = TextEditingController(text: fmtPlain(widget.r.ls('items').fold<num>(0, (a, i) => a + i.n('t'))));
  bool restock = true, tell = true;
  @override
  void dispose() {
    note.dispose();
    refund.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final to = widget.to, r = widget.r, got = to == 'received';
    final title = to == 'approved' ? 'موافقة' : to == 'rejected' ? 'رفض الطلب' : got ? 'القطعة وصلت' : 'خلّص الطلب';
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 0, 20, 20 + MediaQuery.of(context).viewInsets.bottom),
      child: SingleChildScrollView(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
          Text(title, style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 10),
          if (got) ...[
            SwitchRow(title: 'رجّع الكمية للمخزون', sub: 'شيلها لو المنتج رجع تالف', value: restock, onChanged: (v) => setState(() => restock = v)),
            if (r.s('kind') == 'return') Field(refund, 'المبلغ اللي هترجعه للزبون', keyboard: const TextInputType.numberWithOptions(decimal: true), suffix: 'ج'),
          ] else ...[
            Field(note, to == 'rejected' ? 'سبب الرفض (الزبون هيشوفه)' : 'رسالة للزبون',
                hint: to == 'approved' ? 'مثلًا: المندوب هيعدّي عليك بكرة' : to == 'done' ? 'مثلًا: رجّعنالك الفلوس على إنستاباي' : null, multiline: true, maxLength: 300),
            SwitchRow(title: 'ابعتله على الواتساب', value: tell, onChanged: (v) => setState(() => tell = v)),
          ],
          const SizedBox(height: 10),
          BusyButton(to == 'approved' ? 'وافق' : to == 'rejected' ? 'ارفض' : got ? 'وصلتني' : 'خلص', danger: to == 'rejected', expand: true, onPressed: () async {
            final res = asJson(await Api.I.post('shop.ashx', {
              'a': 'return-do',
              'id': r.i('id'),
              'st': to,
              'f': widget.f,
              if (got) 'restock': restock,
              if (got && r.s('kind') == 'return') 'refund': readNumber(refund.text) ?? 0,
              if (!got) 'note': note.text.trim(),
              if (!got) 'tell': tell,
            }));
            if (context.mounted) Navigator.pop(context, res);
          }),
        ]),
      ),
    );
  }
}

/// «المندوب يجيب المرتجع»: the company, a difference to collect (an exchange), a note, and the customer's area when the company asks
class _BackSheet extends StatefulWidget {
  final Json r;
  const _BackSheet({required this.r});
  @override
  State<_BackSheet> createState() => _BackSheetState();
}

class _BackSheetState extends State<_BackSheet> {
  Json get pk => widget.r.m('pk');
  late final cos = pk.ls('cos');
  late String c = () {
    final ok = cos.where((x) => x.s('no').isEmpty).toList();
    return ok.any((x) => x.s('id') == pk.s('def')) ? pk.s('def') : ok.isNotEmpty ? ok.first.s('id') : '';
  }();
  final collect = TextEditingController(), note = TextEditingController();
  List<Json>? more;
  String area = '';
  bool get ex => widget.r.s('kind') == 'exchange';

  @override
  void dispose() {
    collect.dispose();
    note.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 0, 20, 20 + MediaQuery.of(context).viewInsets.bottom),
      child: SingleChildScrollView(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
          Text(ex ? 'المندوب يجيب الاستبدال' : 'المندوب يجيب المرتجع', style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 10),
          if (cos.length > 1)
            Wrap(spacing: 8, children: [
              for (final x in cos)
                ChoiceChip(
                  label: Text(x.s('name')),
                  selected: x.s('id') == c,
                  showCheckmark: false,
                  onSelected: (_) => setState(() {
                    c = x.s('id');
                    more = null;
                    area = '';
                  }),
                ),
            ]),
          for (final x in cos.where((x) => x.s('no').isNotEmpty)) Hint('${x.s('name')}: ${x.s('no')}', color: s.warn),
          const SizedBox(height: 6),
          Hint('${ex ? 'المندوب هيستلم منك البديل، ويسلّمه للزبون وياخد القديم.' : 'المندوب هيروح للزبون ياخد المنتج ويرجّعهولك، من غير ما يحصّل حاجة.'} والزبون هيعرف على الواتساب ومعاه رقم التتبع.'),
          if (ex) Field(collect, 'فرق يحصّله من الزبون (اختياري)', helper: 'سيبه فاضي لو مفيش فرق', keyboard: const TextInputType.numberWithOptions(decimal: true), suffix: 'ج'),
          Field(note, 'ملاحظة للمندوب', maxLength: 150),
          if (more != null) ...[
            const Text('منطقة الزبون عند الشركة', style: TextStyle(fontWeight: FontWeight.w700)),
            const SizedBox(height: 6),
            Wrap(spacing: 6, runSpacing: 6, children: [
              for (final m in more!) ChoiceChip(label: Text(m.s('t')), selected: area == m.s('k'), showCheckmark: false, onSelected: (_) => setState(() => area = m.s('k'))),
            ]),
          ],
          const SizedBox(height: 12),
          if (c.isEmpty || (more != null && area.isEmpty))
            const FilledButton(onPressed: null, child: Text('اطلب المندوب'))
          else
            BusyButton('اطلب المندوب', expand: true, onPressed: () async {
              try {
                final x = await shopPost({'a': 'sback-go', 'id': widget.r.i('id'), 'c': c, 'collect': readNumber(collect.text) ?? 0, 'note': note.text.trim(), 'area': area});
                if (context.mounted) Navigator.pop(context, x);
              } on ShopError catch (e) {
                final m = asJson(e.data).ls('more');
                if (e.code == 'area' && m.isNotEmpty) {
                  setState(() {
                    more = m;
                    area = '';
                  });
                }
                rethrow;
              }
            }),
        ]),
      ),
    );
  }
}

/// the returned parcel is in the owner's hands: the quantity back (unless damaged), the money to give back
class _GotSheet extends StatefulWidget {
  final Json x, r;
  const _GotSheet({required this.x, required this.r});
  @override
  State<_GotSheet> createState() => _GotSheetState();
}

class _GotSheetState extends State<_GotSheet> {
  bool restock = true;
  late final refund = TextEditingController(text: fmtPlain(widget.r.ls('items').fold<num>(0, (a, i) => a + i.n('t'))));
  @override
  void dispose() {
    refund.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final ret = widget.r.s('kind') == 'return';
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 0, 20, 20 + MediaQuery.of(context).viewInsets.bottom),
      child: SingleChildScrollView(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
          Text('المرتجع وصلك', style: Theme.of(context).textTheme.titleMedium),
          SwitchRow(title: 'رجّع الكمية للمخزون', sub: 'شيلها لو المنتج رجع تالف', value: restock, onChanged: (v) => setState(() => restock = v)),
          if (ret) Field(refund, 'المبلغ اللي هترجعه للزبون', keyboard: const TextInputType.numberWithOptions(decimal: true), suffix: 'ج'),
          const SizedBox(height: 10),
          BusyButton('وصلتني', expand: true, onPressed: () async {
            await Api.I.post('shop.ashx', {'a': 'sback-got', 'id': widget.x.i('id'), 'restock': restock, if (ret) 'refund': readNumber(refund.text) ?? 0});
            if (context.mounted) Navigator.pop(context, true);
          }),
        ]),
      ),
    );
  }
}
