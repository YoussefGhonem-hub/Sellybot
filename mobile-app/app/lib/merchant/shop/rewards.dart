// /m/rewards: «الهدايا والنقط» (rew.js, ShopRew.cs): gift cards, customers' points and «هات صاحبك», each with its own switch (off by default).
//   GET ?a=rew {q} → {set: {gcard, points, refer}, ways, acct, wa, cards: {list, sold, soldEgp, hand, used, out, waiting}, pts: {given, used, left, worth, holders, top}, ref: {...}}
//   POST {a:"settings", settings: {gcard, points, refer}} · rew-card-new · rew-card-send {id} · rew-card-stop {id, stop} · rew-pts-add {phone, n, why}
//   GET ?a=rew-card {id} · ?a=rew-pts {phone}
//   The lists, 10 a page (PagedList; the user, 2026-12-13): the cards, the points' holders, the friends, a card's moves, a customer's points
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../catalog/paged_list.dart';
import 'common.dart';

const _months = [(0, 'من غير تاريخ انتهاء'), (3, '3 شهور'), (6, '6 شهور'), (12, 'سنة'), (24, 'سنتين')];
const _moves = {'issue': 'اتعمل', 'use': 'اتدفع بيه', 'back': 'رجع للكارت', 'stop': 'اتوقّف', 'start': 'اشتغل تاني', 'hand': 'عملته بإيدك'};
const _refSt = {'pending': ('مستني يتسلّم', 'y'), 'rewarded': ('خد مكافأته', 'ok'), 'capped': ('الشهر خلّص مكافآته', 'g'), 'void': ('اتلغى', 'g')};

class RewardsScreen extends StatefulWidget {
  const RewardsScreen({super.key});
  @override
  State<RewardsScreen> createState() => _RewardsScreenState();
}

class _RewardsScreenState extends State<RewardsScreen> {
  Json? r;
  Object? error;
  bool dirty = false;
  String q = '';
  final ph = TextEditingController();
  // gift cards
  late bool gOn, gFree;
  late int gMonths;
  late TextEditingController gAmounts, gMin, gMax;
  // points
  late bool pOn;
  late int pMonths;
  late TextEditingController pPer, pPts, pEgp, pLeast, pCap;
  // «هات صاحبك»
  late bool fOn;
  late String fKind;
  late TextEditingController fValue, fLeast, fReward, fMonth;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => error = null);
    try {
      await ShopState.I.ensure();
      final x = await shopGet('rew', q.isEmpty ? null : {'q': q});
      _from(x);
      if (mounted) setState(() => r = x);
    } catch (e) {
      if (mounted) setState(() => error = e);
    }
  }

  void _from(Json x) {
    final s = x.m('set'), g = s.m('gcard'), p = s.m('points'), f = s.m('refer');
    gOn = g.b('on');
    gFree = g.b('free');
    gMonths = g.i('months');
    gAmounts = TextEditingController(text: g.l('amounts').map((a) => '$a').join('، '));
    gMin = TextEditingController(text: numText(g.n('min')));
    gMax = TextEditingController(text: numText(g.n('max')));
    pOn = p.b('on');
    pMonths = p.i('months');
    pPer = TextEditingController(text: numText(p.n('per')));
    pPts = TextEditingController(text: numText(p.n('pts')));
    pEgp = TextEditingController(text: numText(p.n('egp')));
    pLeast = TextEditingController(text: numText(p.n('least')));
    pCap = TextEditingController(text: numText(p.n('cap')));
    fOn = f.b('on');
    fKind = f.s('kind', 'amt').isEmpty ? 'amt' : f.s('kind', 'amt');
    fValue = TextEditingController(text: numText(f.n('value')));
    fLeast = TextEditingController(text: numText(f.n('least'), blankZero: true));
    fReward = TextEditingController(text: numText(f.n('reward')));
    fMonth = TextEditingController(text: numText(f.n('month')));
    dirty = false;
  }

  /// only the cards' list again, for a search (rew.js rwq)
  Future<void> search(String v) async {
    q = v;
    try {
      final x = await shopGet('rew', q.isEmpty ? null : {'q': q});
      if (mounted) setState(() => r = {...?r, 'cards': x['cards']});
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  void ch(VoidCallback f) => setState(() {
        f();
        dirty = true;
      });
  void mark(String _) => setState(() => dirty = true);

  Future<void> save() async {
    final amounts = latinDigits(gAmounts.text).split(RegExp(r'[^\d]+')).where((x) => x.isNotEmpty).map(int.parse).where((x) => x > 0).toList();
    if (gOn && amounts.isEmpty && !gFree) throw ApiError(400, 'amounts', 'اكتب مبلغ واحد على الأقل، أو خلّي الزبون يكتب المبلغ.');
    await shopPost('settings', {
      'settings': {
        'gcard': {'on': gOn, 'amounts': amounts, 'free': gFree, 'min': numOf(gMin), 'max': numOf(gMax), 'months': gMonths},
        'points': {'on': pOn, 'per': numOf(pPer), 'pts': numOf(pPts), 'egp': numOf(pEgp), 'least': numOf(pLeast), 'cap': numOf(pCap), 'months': pMonths},
        'refer': {'on': fOn, 'kind': fKind, 'value': numOf(fValue), 'least': numOf(fLeast), 'reward': numOf(fReward), 'month': numOf(fMonth)},
      },
    });
    if (!mounted) return;
    toast(context, 'اتحفظ ✅');
    await _load();
  }

  Future<void> openCard(int id) async {
    await openPage(context, _CardScreen(id: id));
    if (mounted) search(q);
  }

  Future<void> openPoints(String phone) async {
    final d = latinDigits(phone).replaceAll(RegExp(r'\D'), '').replaceFirst(RegExp(r'^(0020|20)(?=1)'), '0');
    if (!RegExp(r'^0?1[0125]\d{8}$').hasMatch(d)) return toast(context, 'اكتب رقم موبايل الزبون صح.', error: true);
    await openPage(context, _PointsScreen(phone: phone.trim()));
    if (mounted) _load();
  }

  @override
  Widget build(BuildContext context) => LeaveGuard(
        dirty: dirty,
        child: SbPage(
          title: 'الهدايا والنقط',
          fab: dirty ? SaveFab(onSave: save) : null,
          body: r == null
              ? error != null
                  ? ErrorState(message: errText(error!), onRetry: _load)
                  : const Center(child: CircularProgressIndicator())
              : Items(_items(context, r!)),
        ),
      );

  Widget _warn(String t) => Note(t, icon: '⚠️', color: Sb.of(context).warn);

  List<Widget> _items(BuildContext context, Json r) {
    final s = Sb.of(context);
    final c = r.m('cards'), p = r.m('pts'), f = r.m('ref');
    // the examples, from the owner's own numbers (rew.js ex())
    final per = numOf(pPer) > 0 ? numOf(pPer) : 10, pts = numOf(pPts) > 0 ? numOf(pPts) : 100, egp = numOf(pEgp) > 0 ? numOf(pEgp) : 10, cap = numOf(pCap) > 0 ? numOf(pCap) : 30, least = numOf(pLeast);
    final n = (1000 / per).floor(), w = (n * egp / pts * 100).floor() / 100;
    final exP = 'مثال: أوردر منتجاته بـ 1,000 ج يجيب ${fmt(n)} نقطة، تساوي ${fmt(w, 2)} ج. وفي أوردر بـ 1,000 ج يقدر يستخدم نقط لحد ${fmt((1000 * cap / 100).floor())} ج${least > 0 ? '، ومن ${fmt(least)} نقطة على الأقل' : ''}.';
    final gift = fKind == 'pct' ? '${fmt(numOf(fValue))}%' : '${fmt(numOf(fValue))} ج';
    final rw = numOf(fReward);
    final exR =
        'مثال: صاحب طلب بـ 600 ج${numOf(fLeast) > 0 ? ' (والحد ${fmt(numOf(fLeast))} ج)' : ''} ياخد خصم ${fKind == 'pct' ? '${fmt((600 * numOf(fValue) / 100).round())} ج ($gift)' : gift}، ولما يستلم، اللي بعتله ياخد ${pOn ? '${fmt((rw * pts / egp).floor())} نقطة (تساوي ${fmt(rw)} ج)' : 'كود خصم بـ ${fmt(rw)} ج'}.';
    return [
      FormCard(
        title: '🎁 كروت هدايا',
        sub: 'الزبون يشتري كارت بمبلغ ويبعته هدية لحد على الواتساب. بيدفعه تحويل وانت توافق على صورته، وبعدها الكارت يطلع ويتبعت. اللي معاه الكارت يدفع بيه جزء من أي طلب أو كله، والباقي يفضل عليه.',
        children: [
          SwitchRow(title: 'كروت هدايا في متجري', sub: 'صفحة «كروت هدايا» في القايمة وآخر الصفحة، وخانة «كارت هدية» في صفحة الطلب', value: gOn, onChanged: (v) => ch(() => gOn = v)),
          if (gOn && r.i('ways') == 0) _warn('الزبون بيدفع تمن الكارت تحويل: فعّل طريقة تحويل واحدة على الأقل من «الدفع والفروع»، وإلا الصفحة هتقول إن الكروت مش متاحة.'),
          if (gOn && !r.b('wa')) _warn('واتساب المتجر مش مربوط: الكارت مش هيتبعت لوحده. هتلاقي زرار تبعته بيه من موبايلك.'),
          Field(gAmounts, 'المبالغ اللي الزبون يختار منها', keyboard: TextInputType.number, dir: TextDirection.ltr, helper: 'افصل بينهم بفاصلة، لحد 8 مبالغ. فاضي = الزبون يكتب المبلغ', onChanged: mark),
          SwitchRow(title: 'الزبون يكتب أي مبلغ', sub: 'في الحدود دي', value: gFree, onChanged: (v) => ch(() => gFree = v)),
          Row(children: [
            Expanded(child: NumField(gMin, 'من', suffix: 'ج', onChanged: mark)),
            const SizedBox(width: 10),
            Expanded(child: NumField(gMax, 'لحد', suffix: 'ج', onChanged: mark)),
          ]),
          Pick<int>(label: 'الكارت صالح', value: gMonths, items: _months, onChanged: (v) => ch(() => gMonths = v)),
          KpiGrid([
            Kpi(label: 'كروت اتباعت', value: fmt(c.i('sold')), sub: money(c.n('soldEgp'))),
            Kpi(label: 'اتدفع بيها في طلبات', value: money(c.n('used'))),
            Kpi(label: 'رصيد لسه في الكروت', value: money(c.n('out')), sub: 'من غير الموقوف والمنتهي'),
            Kpi(label: 'كروت عملتها بإيدك', value: money(c.n('hand'))),
          ]),
          if (c.i('waiting') > 0)
            RcCard(
              emoji: '💸',
              tone: 'y',
              title: '${plural(c.i('waiting'), 'كارت واحد مستني', 'كارتين مستنيين', 'كروت مستنية', 'كارت مستني')} التحويل',
              sub: 'الكارت بيطلع لما توافق على صورة التحويل من الأوردر.',
              onTap: () => context.push('/m/orders?st=pay'),
            ),
          Row(children: [
            Expanded(child: SearchBox(hint: 'كود أو اسم أو رقم', initial: q, onChanged: search)),
            const SizedBox(width: 8),
            OutlinedButton.icon(
              onPressed: () async {
                final id = await openPage<int>(context, _IssueScreen(months: gMonths == 0 ? 12 : gMonths));
                if (id != null && mounted) {
                  await _load();
                  if (mounted) openCard(id);
                }
              },
              icon: const Icon(Icons.add_rounded, size: 18),
              label: const Text('كارت بإيدك'),
            ),
          ]),
          if (c.ls('list').isEmpty) EmptyState(q.isNotEmpty ? 'مفيش كارت بالكلام ده.' : 'لسه مفيش كروت.', icon: '🎁'),
          if (c.ls('list').isNotEmpty) PagedList(key: ValueKey('cards:$q'), items: c.ls('list'), gap: 12, say: (n) => '${fmt(n)} كارت', row: _cardRow),
        ],
      ),
      FormCard(
        title: '⭐ نقط الزباين',
        sub: 'الزبون بياخد نقط على اللي دفعه في المنتجات (من غير الشحن والرسوم) لما الأوردر يتسلّم، وبيشوفها «جاية» قبلها. لو الأوردر رجع النقط بتتشال. بيستخدمها وهو داخل حسابه كخصم في صفحة الطلب.',
        children: [
          SwitchRow(title: 'نقط في متجري', value: pOn, onChanged: (v) => ch(() => pOn = v)),
          if (pOn && !r.b('acct')) _warn('النقط محتاجة «حسابات الزباين» مفتوحة من «المميزات»، عشان الزبون يدخل ويستخدمها.'),
          NumField(pPer, 'كل كام جنيه = نقطة', suffix: 'ج', decimal: true, onChanged: mark),
          NumField(pPts, 'كام نقطة', suffix: 'نقطة', onChanged: mark),
          NumField(pEgp, 'يساووا كام جنيه', suffix: 'ج', decimal: true, onChanged: mark),
          NumField(pLeast, 'أقل نقط تتستخدم', suffix: 'نقطة', onChanged: mark),
          NumField(pCap, 'أقصى جزء من الطلب', suffix: '%', onChanged: mark),
          Pick<int>(label: 'النقط صالحة', value: pMonths, items: [for (final m in _months) m.$1 == 0 ? (0, 'على طول') : m], onChanged: (v) => ch(() => pMonths = v)),
          Note(exP, icon: '🧮'),
          KpiGrid([
            Kpi(label: 'نقط اتدّت', value: fmt(p.i('given'))),
            Kpi(label: 'اتستخدمت', value: fmt(p.i('used'))),
            Kpi(label: 'مع الزباين دلوقتي', value: fmt(p.i('left').clamp(0, 1 << 31)), sub: 'تساوي ${money(p.n('worth'))}'),
            Kpi(label: 'زباين معاهم نقط', value: fmt(p.i('holders'))),
          ]),
          Row(children: [
            Expanded(child: Field(ph, 'رقم الزبون', hint: '01xxxxxxxxx', dir: TextDirection.ltr, keyboard: TextInputType.phone)),
            const SizedBox(width: 8),
            OutlinedButton(onPressed: () => openPoints(ph.text), child: const Text('نقط زبون')),
          ]),
          if (p.ls('top').isNotEmpty)
            PagedList(items: p.ls('top'), gap: 12, say: (n) => '${fmt(n)} زبون', row: (_, x) => InkWell(
              onTap: () => openPoints(x.s('phone')),
              child: Padding(
                padding: const EdgeInsets.symmetric(vertical: 4),
                child: Row(children: [
                  const Text('⭐'),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(x.s('name').isNotEmpty ? x.s('name') : x.s('phone'), style: const TextStyle(fontWeight: FontWeight.w600)),
                      Text(x.s('phone'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
                    ]),
                  ),
                  Column(crossAxisAlignment: CrossAxisAlignment.end, children: [Text('${fmt(x.i('bal'))} نقطة', style: const TextStyle(fontWeight: FontWeight.w700)), Text(money(x.n('worth')), style: TextStyle(color: s.muted, fontSize: 12))]),
                ]),
              ),
            )),
        ],
      ),
      FormCard(
        title: '👥 هات صاحبك',
        sub: 'الزبون اللي داخل حسابه ياخد لينك خاص بيه يبعته لصحابه. صاحبه ياخد هدية على أول طلب (رقم عمره ماطلب منك، مش رقم اللي بعت ولا عنوانه)، واللي بعت ياخد مكافأة بعد ما الطلب يتسلّم بس.',
        children: [
          SwitchRow(title: '«هات صاحبك» في متجري', value: fOn, onChanged: (v) => ch(() => fOn = v)),
          if (fOn && !r.b('acct')) _warn('محتاجة «حسابات الزباين» مفتوحة من «المميزات»، عشان الزبون ياخد لينكه.'),
          Pick<String>(label: 'هدية الصاحب', value: fKind, items: const [('amt', 'خصم بمبلغ'), ('pct', 'خصم بنسبة %')], onChanged: (v) => ch(() => fKind = v)),
          NumField(fValue, fKind == 'pct' ? 'النسبة' : 'المبلغ', suffix: fKind == 'pct' ? '%' : 'ج', onChanged: mark),
          NumField(fLeast, 'للطلبات من', suffix: 'ج', helper: 'فاضي = أي طلب', onChanged: mark),
          NumField(fReward, 'مكافأة اللي بعت', suffix: 'ج', helper: pOn ? 'بتنزله نقط بنفس القيمة' : 'كود خصم بالمبلغ ده، صالح 90 يوم، لطلب واحد', onChanged: mark),
          NumField(fMonth, 'أقصى مكافآت لزبون في الشهر', onChanged: mark),
          Note(exR, icon: '🧮'),
          KpiGrid([
            Kpi(label: 'أصحاب طلبوا', value: fmt(f.i('friends')), sub: 'من ${plural(f.i('senders'), 'زبون واحد', 'زبونين', 'زباين', 'زبون')} معاهم لينك'),
            Kpi(label: 'مكافآت اتدّت', value: fmt(f.i('rewarded')), sub: money(f.n('rewards'))),
            Kpi(label: 'خصم لأصحاب', value: money(f.n('off'))),
            Kpi(label: 'من غير مكافأة (حد الشهر)', value: fmt(f.i('capped'))),
          ]),
          if (f.ls('list').isNotEmpty)
            PagedList(items: f.ls('list'), gap: 12, say: (n) => '${fmt(n)} أوردر', row: (_, x) => InkWell(
              onTap: () => context.push('/m/orders/${x.i('order')}'),
              child: Padding(
                padding: const EdgeInsets.symmetric(vertical: 4),
                child: Row(children: [
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text('أوردر #${x.s('no')} · ${x.s('friend')}', style: const TextStyle(fontWeight: FontWeight.w600)),
                      Text(
                        'من ${x.s('sender')} · خصم ${money(x.n('off'))}${x.s('st') == 'rewarded' ? ' · ${x.i('pts') > 0 ? '${fmt(x.i('pts'))} نقطة' : 'كود ${x.s('code')}${x.b('used') ? ' (اتستخدم)' : ''}'}' : ''} · ${date(x.s('at'))}',
                        style: TextStyle(color: s.muted, fontSize: 12.5),
                      ),
                    ]),
                  ),
                  Pill((_refSt[x.s('st')] ?? _refSt['void']!).$1, color: toneColor(context, (_refSt[x.s('st')] ?? _refSt['void']!).$2)),
                ]),
              ),
            )),
        ],
      ),
    ];
  }

  Widget _cardRow(BuildContext context, Json x) {
    final s = Sb.of(context);
    final dim = x.s('st') != 'active' || x.b('exp');
    final sendAt = parseIso(x.s('sendAt'));
    final sent = x.s('sentAt').isNotEmpty
        ? 'اتبعت ${dateTime(x.s('sentAt'))}'
        : x.s('err').isNotEmpty
            ? 'مابعتش: ${x.s('err')}'
            : x.s('toPhone').isNotEmpty
                ? (sendAt != null && sendAt.isAfter(DateTime.now()) ? 'هيتبعت ${dateTime(x.s('sendAt'))}' : 'بيتبعت دلوقتي')
                : 'مالوش رقم';
    return Opacity(
      opacity: dim ? .6 : 1,
      child: InkWell(
        onTap: () => openCard(x.i('id')),
        child: Padding(
          padding: const EdgeInsets.symmetric(vertical: 6),
          child: Row(children: [
            Text(x.s('kind') == 'hand' ? '🎀' : '🎁', style: const TextStyle(fontSize: 18)),
            const SizedBox(width: 8),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text('${x.s('code')} · ${x.s('to').isNotEmpty ? x.s('to') : 'من غير اسم'}', style: const TextStyle(fontWeight: FontWeight.w600)),
                Text('${x.s('kind') == 'hand' ? 'بإيدك: ${x.s('note')}' : 'من ${x.s('buyer')}${x.i('no') > 0 ? ' · أوردر #${x.i('no')}' : ''}'} · $sent', style: TextStyle(color: s.muted, fontSize: 12.5)),
              ]),
            ),
            Column(crossAxisAlignment: CrossAxisAlignment.end, children: [
              Text(money(x.n('bal')), style: const TextStyle(fontWeight: FontWeight.w700)),
              Text('من ${money(x.n('amount'))}', style: TextStyle(color: s.muted, fontSize: 12)),
              Pill(x.b('exp') ? 'خلص' : x.s('st') == 'active' ? 'شغال' : 'موقوف', color: x.b('exp') || x.s('st') != 'active' ? s.muted : s.ok),
            ]),
          ]),
        ),
      ),
    );
  }
}

// ---------------------------------------------------------------- a card: its movements, stop it, send it again

class _CardScreen extends StatefulWidget {
  final int id;
  const _CardScreen({required this.id});
  @override
  State<_CardScreen> createState() => _CardScreenState();
}

class _CardScreenState extends State<_CardScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'كارت',
        body: LoadView<Json>(
          key: key,
          load: () => shopGet('rew-card', {'id': '${widget.id}'}),
          builder: (context, g, reload) {
            final s = Sb.of(context);
            final active = g.s('st') == 'active';
            final waText = g.s('text');
            return Items([
              Text('كارت ${g.s('code')}', textDirection: TextDirection.ltr, textAlign: TextAlign.start, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w800)),
              KpiGrid([
                Kpi(label: 'الرصيد', value: money(g.n('bal')), sub: 'من ${money(g.n('amount'))}'),
                Kpi(label: 'صالح لحد', value: g.s('until').isNotEmpty ? date(g.s('until')) : 'على طول', sub: g.b('exp') ? 'خلص' : null),
              ]),
              Hint([
                g.s('kind') == 'hand' ? 'عملته بإيدك: ${g.s('note')}' : 'اشتراه ${g.s('buyer')} ${g.s('buyerPhone')}${g.i('no') > 0 ? ' · أوردر #${g.i('no')}' : ''}',
                'لـ ${g.s('to').isNotEmpty ? g.s('to') : '—'} ${g.s('toPhone')}',
                if (g.s('msg').isNotEmpty) '«${g.s('msg')}»',
                g.s('sentAt').isNotEmpty ? 'اتبعت على الواتساب ${dateTime(g.s('sentAt'))}' : g.s('err').isNotEmpty ? 'مابعتش: ${g.s('err')}' : g.s('toPhone').isNotEmpty ? 'هيتبعت ${dateTime(g.s('sendAt'))}' : '',
              ].where((x) => x.isNotEmpty).join('\n')),
              Btns([
                if (g.s('toPhone').isNotEmpty && active) ...[
                  BusyButton('ابعته تاني', ghost: true, onPressed: () async {
                    await shopPost('rew-card-send', {'id': widget.id});
                    if (context.mounted) {
                      toast(context, 'هيتبعت خلال دقيقة ✅');
                      Navigator.pop(context);
                    }
                  }),
                  OutlinedButton(onPressed: () => openWhatsApp(context, g.s('toPhone'), waText), child: const Text('ابعته من موبايلك')),
                ],
                BusyButton(active ? 'وقّفه' : 'شغّله تاني', danger: active, onPressed: () async {
                  if (active && !await confirm(context, title: 'توقّف الكارت ده؟', body: 'مش هينفع يتدفع بيه لحد ما تشغّله تاني.', ok: 'وقّفه', danger: true)) return;
                  await shopPost('rew-card-stop', {'id': widget.id, 'stop': active});
                  if (context.mounted) Navigator.pop(context);
                }),
              ]),
              const SubHead('حركة الرصيد'),
              if (g.ls('moves').isNotEmpty)
                PagedList(items: g.ls('moves'), gap: 12, say: (n) => '${fmt(n)} حركة', row: (_, m) => Row(children: [
                  SizedBox(
                    width: 56,
                    child: m.i('order') > 0
                        ? TextButton(onPressed: () => context.push('/m/orders/${m.i('order')}'), child: Text('#${m.i('no')}'))
                        : const Text('—'),
                  ),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(_moves[m.s('k')] ?? m.s('k')),
                      if (m.s('note').isNotEmpty) Text(m.s('note'), style: TextStyle(color: s.muted, fontSize: 12.5)),
                      Text(dateTime(m.s('at')), style: TextStyle(color: s.muted, fontSize: 12)),
                    ]),
                  ),
                  if (m.n('d') != 0) Text('${m.n('d') > 0 ? '+' : ''}${fmt(m.n('d'))}', textDirection: TextDirection.ltr, style: TextStyle(fontWeight: FontWeight.w700, color: m.n('d') > 0 ? s.ok : s.ink)),
                ])),
            ]);
          },
        ),
      );
}

// ---------------------------------------------------------------- «كارت بإيدك»

class _IssueScreen extends StatefulWidget {
  final int months;
  const _IssueScreen({required this.months});
  @override
  State<_IssueScreen> createState() => _IssueScreenState();
}

class _IssueScreenState extends State<_IssueScreen> {
  final amount = TextEditingController(), note = TextEditingController(), toName = TextEditingController(), toPhone = TextEditingController(), msg = TextEditingController();
  late int months = widget.months;

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'كارت بإيدك',
        body: Items([
          const Hint('تعويض عن مشكلة أو هدية لزبون. الكارت بيتعمل على طول، ولو كتبت رقم بيتبعتله على الواتساب.'),
          NumField(amount, 'المبلغ (مطلوب)', suffix: 'ج'),
          Field(note, 'السبب (مطلوب)', hint: 'مثلًا: تعويض عن أوردر اتأخر', maxLength: 200),
          Field(toName, 'اسمه', maxLength: 80),
          Field(toPhone, 'رقم الواتساب', hint: '01xxxxxxxxx', dir: TextDirection.ltr, keyboard: TextInputType.phone),
          Field(msg, 'رسالة معاه (اختياري)', multiline: true, maxLength: 300),
          Pick<int>(label: 'صالح', value: months, items: _months, onChanged: (v) => setState(() => months = v)),
          BusyButton('اعمل الكارت', expand: true, onPressed: () async {
            final r = await shopPost('rew-card-new', {'amount': numOf(amount), 'note': note.text.trim(), 'toName': toName.text.trim(), 'toPhone': latinDigits(toPhone.text.trim()), 'msg': msg.text.trim(), 'months': months});
            if (!context.mounted) return;
            toast(context, 'الكارت اتعمل ✅');
            Navigator.pop(context, r.i('id'));
          }),
        ]),
      );
}

// ---------------------------------------------------------------- a customer's points

class _PointsScreen extends StatefulWidget {
  final String phone;
  const _PointsScreen({required this.phone});
  @override
  State<_PointsScreen> createState() => _PointsScreenState();
}

class _PointsScreenState extends State<_PointsScreen> {
  Json? x;
  Object? error;
  final n = TextEditingController(), why = TextEditingController();

  @override
  void initState() {
    super.initState();
    shopGet('rew-pts', {'phone': latinDigits(widget.phone)}).then((v) {
      if (mounted) setState(() => x = v);
    }).catchError((Object e) {
      if (mounted) setState(() => error = e);
    });
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: x == null ? 'نقط زبون' : 'نقط ${x!.s('name').isNotEmpty ? x!.s('name') : x!.s('phone')}',
      body: x == null
          ? error != null
              ? ErrorState(message: errText(error!), onRetry: () => Navigator.pop(context))
              : const Center(child: CircularProgressIndicator())
          : Items([
              KpiGrid([Kpi(label: 'رصيده', value: '${fmt(x!.i('bal'))} نقطة', sub: 'تساوي ${money(x!.n('worth'))}')]),
              Field(n, 'زوّد أو شيل', helper: 'بالسالب عشان تشيل، زي -50', dir: TextDirection.ltr, keyboard: const TextInputType.numberWithOptions(signed: true)),
              Field(why, 'السبب (الزبون بيشوفه)', maxLength: 200),
              BusyButton('سجّل', onPressed: () async {
                final v = readNumber(n.text) ?? 0;
                if (v == 0) throw ApiError(400, 'n', 'اكتب عدد النقط.');
                final r = await shopPost('rew-pts-add', {'phone': x!.s('phone'), 'n': v.round(), 'why': why.text.trim()});
                if (!context.mounted) return;
                setState(() {
                  x = r;
                  n.clear();
                  why.clear();
                });
                toast(context, 'اتسجّل ✅');
              }),
              const SubHead('حركة النقط'),
              if (x!.ls('list').isEmpty) const Hint('مفيش حركة.'),
              if (x!.ls('list').isNotEmpty)
                PagedList(items: x!.ls('list'), gap: 12, say: (n) => '${fmt(n)} حركة', row: (_, m) => Row(children: [
                  SizedBox(width: 48, child: Text(m.i('no') > 0 ? '#${m.i('no')}' : '—')),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(m.s('t')),
                      if (m.s('note').isNotEmpty) Text(m.s('note'), style: TextStyle(color: s.muted, fontSize: 12.5)),
                      Text('${dateTime(m.s('at'))}${m.s('exp').isNotEmpty && m.i('n') > 0 ? ' · صالحة لحد ${date(m.s('exp'))}' : ''}', style: TextStyle(color: s.muted, fontSize: 12)),
                    ]),
                  ),
                  Text('${m.i('n') > 0 ? '+' : ''}${fmt(m.i('n'))}', textDirection: TextDirection.ltr, style: TextStyle(fontWeight: FontWeight.w700, color: m.i('n') > 0 ? s.ok : s.ink)),
                ])),
            ]),
    );
  }
}
