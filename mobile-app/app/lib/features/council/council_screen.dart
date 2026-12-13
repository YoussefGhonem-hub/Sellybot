// Phase 11: «🧠 فكّر معانا», api/council-admin.ashx (Council.AdminState), the same as admin.html's data-page="council":
//   GET = {waiting, settings{on, per1k, free, minEgp, packs}, avg, avgAsk, stats, topups, stores}
//   POST ?action=settings {on, per1k, free, minEgp, packs} | decide {id, approve, paid | note} | gift {slug, tokens, note}
//   (every POST answers with the whole state again).
//   «طلبات الشحن» and «أرصدة المتاجر»: 10 a page from the server, each with its own page and search (?tpage=&tq=&spage=&sq=, like
//   the web's cnTPage / #cnTq / cnSPage / #cnSq), sent with every call, the POSTs too. Another page or a search loads only the
//   lists again (the settings form keeps what was typed).
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import '../shops/page_top.dart';
import '../wa/widgets.dart' show PageNav;

class CouncilScreen extends StatefulWidget {
  const CouncilScreen({super.key});
  @override
  State<CouncilScreen> createState() => _CouncilScreenState();
}

class _CouncilScreenState extends State<CouncilScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final per = TextEditingController(), free = TextEditingController(), minEgp = TextEditingController(), packs = TextEditingController();
  final gSlug = TextEditingController(), gTokens = TextEditingController(), gNote = TextEditingController();
  bool on = false;
  Json? d;
  final Set<int> busy = {};

  /// the two lists' pages and searches
  int tpage = 1, spage = 1, seq = 0;
  String tq = '', sq = '';
  bool listing = false;
  final topsKey = GlobalKey(), storesKey = GlobalKey();

  Map<String, String> get _qs => {'tpage': '$tpage', 'tq': tq, 'spage': '$spage', 'sq': sq};

  @override
  void dispose() {
    for (final c in [per, free, minEgp, packs, gSlug, gTokens, gNote]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<Json> _load() async {
    final r = asJson(await Api.I.get('council-admin.ashx', q: _qs));
    _take(r, form: true);
    Badges.I.refresh();
    return r;
  }

  Future<Json> _post(String action, Json body) async => asJson(await Api.I.post('council-admin.ashx', body, q: {'action': action, ..._qs}));

  /// another page / search of one list ([tops]: «طلبات الشحن», else «أرصدة المتاجر»): only the lists change; a new page brings the
  /// list's top back into view when it is above the screen
  Future<void> _list(bool tops, {int? toPage, String? search}) async {
    final my = ++seq;
    setState(() {
      if (tops) {
        if (search != null) tq = search;
        tpage = toPage ?? 1;
      } else {
        if (search != null) sq = search;
        spage = toPage ?? 1;
      }
      listing = true;
    });
    try {
      final r = asJson(await Api.I.get('council-admin.ashx', q: _qs));
      if (!mounted || my != seq) return;
      setState(() {
        _take(r);
        listing = false;
      });
    } catch (e) {
      if (!mounted || my != seq) return;
      setState(() => listing = false);
      toast(context, errText(e), error: true);
      return;
    }
    if (toPage != null) pageTop(tops ? topsKey : storesKey);
  }

  /// the state from the server; [form] also fills the settings fields (after loading and after saving them, not after a decision or a gift)
  void _take(Json r, {bool form = false}) {
    d = r;
    tpage = r.i('topupsPage', 1);
    spage = r.i('storesPage', 1);
    if (!form) return;
    final st = r.m('settings');
    on = st.b('on');
    per.text = st.s('per1k');
    free.text = st.s('free');
    minEgp.text = st.s('minEgp');
    packs.text = st.s('packs');
  }

  // ---------- the settings ----------
  Future<void> _saveSettings() async {
    final x = d;
    if (x != null && on && !x.m('settings').b('on')) {
      final ok = await confirm(context,
          title: '«فكّر معانا» هتظهر لكل التجار دلوقتي', body: 'كل متجر هياخد ${fmt(readNumber(free.text) ?? 0)} توكن هدية أول ما يفتح الصفحة.', ok: 'افتحها للكل', cancel: 'لسه');
      if (!ok) return;
    }
    final r = await _post('settings', {'on': on, 'per1k': _numText(per.text), 'free': _numText(free.text), 'minEgp': _numText(minEgp.text), 'packs': _west(packs.text)});
    if (!mounted) return;
    setState(() => _take(r, form: true));
    toast(context, 'اتحفظ ✓');
  }

  // ---------- «🎁 زوّد توكنز لمتجر» ----------
  Future<void> _gift() async {
    if (gSlug.text.trim().isEmpty || gTokens.text.trim().isEmpty) throw ApiError(400, 'missing', 'اكتب لينك المتجر وعدد التوكنز.');
    final r = await _post('gift', {'slug': gSlug.text.trim(), 'tokens': _numText(gTokens.text), 'note': gNote.text.trim()});
    if (!mounted) return;
    setState(() {
      _take(r);
      gTokens.clear();
      gNote.clear();
    });
    toast(context, 'اتضافوا ✓');
  }

  // ---------- «طلبات الشحن»: ✓ وافق (how much really came) / ارفض (why) ----------
  Future<void> _decide(Json t, bool approve) async {
    final id = t.i('id');
    final body = <String, dynamic>{'id': id, 'approve': approve};
    if (approve) {
      final p = await prompt(context,
          title: 'وصلك كام جنيه فعلًا؟', body: 'التوكنز هتتحسب على المبلغ ده بالسعر اللي التاجر شافه.', initial: _plain(t.n('amount')), keyboard: TextInputType.number, required: true, ok: 'ضيف التوكنز');
      if (p == null || !mounted) return;
      body['paid'] = _numText(p);
    } else {
      final n = await prompt(context,
          title: 'ليه هترفض الطلب؟', body: 'هيظهر لصاحب المتجر.', initial: 'مالقيناش التحويل بالرقم المرجعي ده. اتأكد منه وابعت الطلب تاني.', multiline: true, required: true, ok: 'ارفض الطلب', danger: true);
      if (n == null || n.isEmpty || !mounted) return;
      body['note'] = n;
    }
    setState(() => busy.add(id));
    try {
      final r = await _post('decide', body);
      if (!mounted) return;
      setState(() => _take(r));
      toast(context, approve ? 'التوكنز اتضافت ✅' : 'اترفض الطلب');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      Badges.I.refresh();
      if (mounted) setState(() => busy.remove(id));
    }
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'فكّر معانا',
      actions: [IconButton(tooltip: 'تحديث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
      body: LoadView<Json>(
        key: key,
        load: _load,
        builder: (context, data, reload) {
          final x = d ?? data;
          final tops = x.ls('topups'), stores = x.ls('stores');
          final waiting = x.i('waiting');
          return Items([
            KpiGrid(_kpis(context, x)),
            _settings(context, x),
            _preview(context, x),
            _giftCard(context),
            Section(
              key: topsKey,
              title: 'طلبات الشحن',
              sub: waiting > 0 ? '${fmt(waiting)} مستني مراجعة' : null,
              trailing: TextButton(onPressed: reload, child: const Text('تحديث')),
              children: [
                SearchBox(hint: 'المتجر أو الرقم المرجعي', initial: tq, delay: const Duration(milliseconds: 350), onChanged: (v) => _list(true, search: v)),
                if (listing) const LinearProgressIndicator(minHeight: 2),
                if (tops.isEmpty)
                  CardBox(child: EmptyState(tq.trim().isNotEmpty ? 'مفيش طلبات مطابقة للبحث.' : 'لسه محدش طلب شحن.', icon: '💳'))
                else
                  for (final t in tops) _topup(context, t),
                PageNav(page: x.i('topupsPage', 1), pages: x.i('topupsPages', 1), total: x.i('topupsTotal'), say: (k) => '${fmt(k)} طلب', onGo: (pg) => _list(true, toPage: pg)),
              ],
            ),
            Section(
              key: storesKey,
              title: 'أرصدة المتاجر',
              children: [
                SearchBox(hint: 'اسم المتجر أو لينكه', initial: sq, delay: const Duration(milliseconds: 350), onChanged: (v) => _list(false, search: v)),
                if (stores.isEmpty)
                  CardBox(child: EmptyState(sq.trim().isNotEmpty ? 'مفيش متاجر مطابقة للبحث.' : 'لسه محدش فتح صفحة «فكّر معانا».', icon: '🧠'))
                else
                  for (final st in stores) _store(context, st),
                PageNav(page: x.i('storesPage', 1), pages: x.i('storesPages', 1), total: x.i('storesTotal'), say: (k) => '${fmt(k)} متجر', onGo: (pg) => _list(false, toPage: pg)),
              ],
            ),
          ]);
        },
      ),
    );
  }

  List<Widget> _kpis(BuildContext context, Json x) {
    final s = Sb.of(context);
    final st = x.m('stats');
    return [
      Kpi(icon: '💰', label: 'شحن الشهر ده', value: money(st.n('paidMonth')), sub: 'من الأول: ${money(st.n('paid'))}', color: s.brand),
      Kpi(icon: '🤖', label: 'تكلفة Claude الشهر ده', value: _egp2(st.n('costMonth')), sub: 'من الأول: ${_egp2(st.n('cost'))} (فيها الهدايا)'),
      Kpi(icon: '🧠', label: 'أفكار اتعرضت', value: fmt(st.i('sessions')), sub: '💬 رسايل في نفس الفكرة: ${fmt(st.i('asks'))} · ${fmt(st.n('tokens'))} توكن اتخصموا'),
      Kpi(icon: '🏪', label: 'متاجر جرّبت', value: fmt(st.i('stores')), sub: '${fmt(x.i('storesAll'))} متجر فتح الصفحة'),
    ];
  }

  Widget _settings(BuildContext context, Json x) {
    final s = Sb.of(context);
    final saved = x.m('settings').b('on');
    final p = _calc(x);
    return Expand(
      title: 'إعدادات «فكّر معانا»',
      sub: saved ? 'ظاهرة للتجار' : 'مقفولة',
      open: true,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('التاجر بيدفع الأول وبعدين يستخدم، والتوكنز مابتخلصش بوقت. السعر الجديد بيمشي على الطلبات الجديدة بس.', style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
        SwitchRow(
          title: on ? '«فكّر معانا» ظاهرة للتجار' : '«فكّر معانا» مقفولة',
          sub: on != saved
              ? 'اضغط «حفظ» علشان يتطبّق.'
              : saved
                  ? 'كل تاجر شايف «فكّر معانا» في لوحته، وSellybot بيرد على أسئلته عنها.'
                  : 'مش ظاهرة غير لحسابات الإدارة، عشان تجرّبها. أول ما تشغّلها بتظهر لكل التجار.',
          value: on,
          onChanged: (v) => setState(() => on = v),
        ),
        const SizedBox(height: 8),
        Field(per, 'سعر الـ 1000 توكن (ج.م)', keyboard: const TextInputType.numberWithOptions(decimal: true), dir: TextDirection.ltr, helper: p.perHint.isEmpty ? null : p.perHint, onChanged: (_) => setState(() {})),
        const SizedBox(height: 12),
        Field(free, 'توكنز هدية لكل متجر (مرة واحدة)', keyboard: TextInputType.number, dir: TextDirection.ltr, helper: p.freeHint, onChanged: (_) => setState(() {})),
        const SizedBox(height: 12),
        Field(minEgp, 'أقل شحنة (ج.م)', keyboard: TextInputType.number, dir: TextDirection.ltr),
        const SizedBox(height: 12),
        Field(packs, 'مبالغ الشحن المقترحة', hint: '100,300,500,1000', dir: TextDirection.ltr, helper: 'بينهم فاصلة، لحد 6 مبالغ.', onChanged: (_) => setState(() {})),
        const SizedBox(height: 14),
        BusyButton('حفظ', onPressed: _saveSettings, expand: true),
      ]),
    );
  }

  /// «اللي التاجر هيشوفه»: at the numbers typed, before saving too (the web's cnPreview)
  Widget _preview(BuildContext context, Json x) {
    final s = Sb.of(context);
    final p = _calc(x);
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('اللي التاجر هيشوفه', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
        const SizedBox(height: 4),
        Text('محسوب على السعر المكتوب. الفكرة الواحدة حوالي ${fmt(x.n('avg'))} توكن، ورسالة في نفس الفكرة حوالي ${fmt(x.n('avgAsk'))}.', style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.6)),
        if (p.perHint.isNotEmpty) ...[
          const SizedBox(height: 6),
          InfoRow('الفكرة الواحدة على التاجر', value: 'حوالي ${_egp2(p.owner)}', bold: true),
          InfoRow('وعليك انت (Claude)', value: 'حوالي ${_egp2(p.us)}'),
          Divider(height: 14, color: s.line),
        ],
        const SizedBox(height: 6),
        for (final r in p.rows)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 6),
            child: Row(children: [
              Expanded(child: Text(money(r.egp), style: const TextStyle(fontWeight: FontWeight.w600))),
              Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
                Text('${fmt(r.tokens)} توكن', style: const TextStyle(fontWeight: FontWeight.w700)),
                Text('حوالي ${_ideas(r.ideas)}', style: TextStyle(color: s.muted, fontSize: 12.5)),
              ]),
            ]),
          ),
      ]),
    );
  }

  ({String perHint, String freeHint, double owner, double us, List<({double egp, int tokens, int ideas})> rows}) _calc(Json x) {
    final perV = readNumber(per.text) ?? 0, freeV = readNumber(free.text) ?? 0;
    final avg = x.n('avg') > 0 ? x.n('avg') : 1.0;
    final st = x.m('stats');
    // what 1000 tokens cost us: the real average, else Haiku's estimate
    final cost1k = st.n('tokens') > 50000 ? st.n('cost') / st.n('tokens') * 1000 : 0.01;
    final perHint = perV > 0 ? 'الفكرة على التاجر حوالي ${_egp2(avg / 1000 * perV)}، وعليك حوالي ${_egp2(avg / 1000 * cost1k)}.' : '';
    final freeHint = freeV > 0
        ? 'حوالي ${_ideas(_max1((freeV / avg).floor()))}، وبتكلّفك حوالي ${_egp2(freeV / 1000 * cost1k)} لو خلّصها.'
        : 'من غير هدية: التاجر بيدفع قبل ما يجرّب.';
    final list = _west(packs.text).split(RegExp(r'[,،\s]+')).map((e) => double.tryParse(e) ?? 0).where((n) => n > 0).take(6);
    final rows = perV > 0
        ? [
            for (final pk in list)
              (egp: pk, tokens: (pk / perV * 1000).floor(), ideas: _max1(((pk / perV * 1000).floor() / avg).floor())),
          ]
        : <({double egp, int tokens, int ideas})>[];
    return (perHint: perHint, freeHint: freeHint, owner: avg / 1000 * perV, us: avg / 1000 * cost1k, rows: rows);
  }

  Widget _giftCard(BuildContext context) {
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('🎁 زوّد توكنز لمتجر', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
        const SizedBox(height: 10),
        Field(gSlug, 'لينك المتجر (slug)', hint: 'my-store', dir: TextDirection.ltr),
        const SizedBox(height: 12),
        Field(gTokens, 'كام توكن (بالسالب لو هتشيل)', hint: '20000', keyboard: const TextInputType.numberWithOptions(signed: true), dir: TextDirection.ltr),
        const SizedBox(height: 12),
        Field(gNote, 'السبب (بيظهر للتاجر)', hint: 'مثلًا: هدية عشان…'),
        const SizedBox(height: 14),
        BusyButton('زوّدهم', ghost: true, expand: true, onPressed: _gift),
      ]),
    );
  }

  Widget _topup(BuildContext context, Json t) {
    final s = Sb.of(context);
    final st = t.s('status');
    final pending = st == 'pending';
    final pill = switch (st) {
      'pending' => Pill('⏳ مستني مراجعة', color: s.warn),
      'approved' => Pill('✅ اتضاف', color: s.ok),
      'rejected' => Pill('❌ اترفض', color: s.err),
      'cancelled' => const Pill('التاجر لغاه'),
      _ => Pill(st),
    };
    final working = busy.contains(t.i('id'));
    Widget line(String text, {TextDirection? dir}) => Padding(
          padding: const EdgeInsets.only(top: 2),
          child: Text(text, textDirection: dir, style: TextStyle(color: s.muted, fontSize: 13)),
        );
    return CardBox(
      border: pending ? s.warn.withValues(alpha: .5) : null,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(t.s('store'), style: const TextStyle(fontWeight: FontWeight.w700)),
              Text(t.s('slug'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ),
          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            Text(money(t.n('amount')), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
            Text('${fmt(t.n('tokens'))} توكن', style: TextStyle(color: s.muted, fontSize: 12.5)),
          ]),
        ]),
        const SizedBox(height: 8),
        Text(t.s('method'), style: const TextStyle(fontWeight: FontWeight.w500)),
        line('🔖 ${t.s('refNo')}'),
        if (t.s('ref').isNotEmpty) line('من: ${t.s('ref')}'),
        if (t.s('note').isNotEmpty) line('📝 ${t.s('note')}'),
        const SizedBox(height: 8),
        Row(children: [
          pill,
          const SizedBox(width: 8),
          Expanded(child: Text(ago(pending ? t.s('at') : (t.s('decidedAt').isNotEmpty ? t.s('decidedAt') : t.s('at'))), style: TextStyle(color: s.muted, fontSize: 12.5))),
        ]),
        if (t.s('adminNote').isNotEmpty) line(t.s('adminNote')),
        if (pending) ...[
          const SizedBox(height: 12),
          if (working)
            const Center(child: SizedBox(width: 24, height: 24, child: CircularProgressIndicator(strokeWidth: 2.4)))
          else
            Row(children: [
              Expanded(
                child: FilledButton(style: FilledButton.styleFrom(backgroundColor: s.ok), onPressed: () => _decide(t, true), child: const Text('✓ وافق')),
              ),
              const SizedBox(width: 10),
              Expanded(child: OutlinedButton(onPressed: () => _decide(t, false), child: const Text('ارفض'))),
            ]),
        ],
      ]),
    );
  }

  Widget _store(BuildContext context, Json x) {
    final s = Sb.of(context);
    Widget cell(String label, String value, [String? sub]) => Expanded(
          child: Column(children: [
            Text(value, textAlign: TextAlign.center, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5)),
            Text(label, style: TextStyle(color: s.muted, fontSize: 12)),
            if (sub != null) Text(sub, textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 11.5)),
          ]),
        );
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(x.s('store'), style: const TextStyle(fontWeight: FontWeight.w700)),
              Text(x.s('slug'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ),
          Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
            Text('${fmt(x.n('balance'))} توكن', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16, color: s.brand)),
            if (x.n('free') > 0) Text('بدأ بهدية ${fmt(x.n('free'))}', style: TextStyle(color: s.muted, fontSize: 12)),
          ]),
        ]),
        const SizedBox(height: 10),
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          cell('أفكار', fmt(x.i('sessions')), x.i('asks') > 0 ? '💬 ${fmt(x.i('asks'))}' : null),
          cell('استهلك', fmt(x.n('used'))),
          cell('دفع', money(x.n('paid'))),
          cell('آخر مرة', x.s('lastAt').isEmpty ? '—' : ago(x.s('lastAt'))),
        ]),
      ]),
    );
  }
}

String _egp2(num n) => '${fmt(n, 2)} ج.م';
int _max1(int n) => n < 1 ? 1 : n;

/// the web's cnIdeas
String _ideas(int n) => n == 1 ? 'فكرة واحدة' : n == 2 ? 'فكرتين' : n >= 3 && n <= 10 ? '${fmt(n)} أفكار' : '${fmt(n)} فكرة';

/// Arabic / Persian digits and the Arabic decimal mark as the server reads them ("١٠٠،٣٠٠" -> "100،300")
String _west(String t) {
  var o = t;
  for (var i = 0; i < 10; i++) {
    o = o.replaceAll(String.fromCharCode(0x0660 + i), '$i').replaceAll(String.fromCharCode(0x06F0 + i), '$i');
  }
  return o.replaceAll('٫', '.').trim();
}

/// a typed number as the web would send its input's value: "0.5", "40000" (what isn't a number goes as typed, so the server says what's wrong)
String _numText(String t) {
  final n = readNumber(t);
  if (n == null) return _west(t);
  return _plain(n);
}

String _plain(num n) => n == n.roundToDouble() ? n.round().toString() : n.toString();
