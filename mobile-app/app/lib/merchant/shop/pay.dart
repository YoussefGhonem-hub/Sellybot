// /m/pay-settings: «الدفع والفروع» (desk.js V.pay + card.js SB.cardTab):
//   cash on delivery and its fee, the transfer ways (InstaPay, a mobile wallet, a bank), a deposit before preparing, the gift wrap and
//   «حد تاني يستلم», and the branches (pickup from the shop): POST {a:"settings", settings: {pay: {cod, ways, deposit}, order: {codFee, gift, recv}, branches}}
//   Paymob (GET ?a=card): its state and its switch (card-set {on}) here; linking the keys (card-link) is easier from the computer.
//   Digital products: their switch and limits (card-set {digi} / {days, max}).
import 'package:material_ui/material_ui.dart';

import '../../core/lock.dart';
import '../../ui/kit.dart';
import 'common.dart';

const _ways = {
  'insta': ('إنستاباي', 'الاسم على إنستاباي أو الرقم', 'name@instapay'),
  'vf': ('محفظة موبايل (فودافون كاش وغيرها)', 'رقم المحفظة', '01xxxxxxxxx'),
  'bank': ('تحويل بنكي', 'رقم الحساب أو الـ IBAN', 'EG...'),
};

class PaySettingsScreen extends StatefulWidget {
  const PaySettingsScreen({super.key});
  @override
  State<PaySettingsScreen> createState() => _PaySettingsScreenState();
}

class _Way {
  final String k;
  bool on;
  final TextEditingController to, name;
  _Way(Json w)
      : k = w.s('k'),
        on = w.b('on'),
        to = TextEditingController(text: w.s('to')),
        name = TextEditingController(text: w.s('name'));
}

class _Branch {
  final String id;
  int gov;
  bool pickup;
  final TextEditingController n, ad, ph, hours, map;
  _Branch(Json b)
      : id = b.s('id'),
        gov = b.i('gov', 1) == 0 ? 1 : b.i('gov', 1),
        pickup = b['pickup'] != false,
        n = TextEditingController(text: b.s('n')),
        ad = TextEditingController(text: b.s('ad')),
        ph = TextEditingController(text: b.s('ph')),
        hours = TextEditingController(text: b.s('hours')),
        map = TextEditingController(text: b.s('map'));
  Json get json => {'id': id, 'n': n.text.trim(), 'gov': gov, 'ad': ad.text.trim(), 'ph': latinDigits(ph.text.trim()), 'hours': hours.text.trim(), 'map': map.text.trim(), 'pickup': pickup};
}

class _PaySettingsScreenState extends State<PaySettingsScreen> {
  bool ready = false, dirty = false;
  Object? error;
  List<Json> geo = [];
  Json? card;
  late bool cod, depOn, giftOn, recv;
  late String depKind, depWho;
  late TextEditingController codFee, depValue, depOver, giftPrice;
  late List<_Way> ways;
  late List<_Branch> br;
  late TextEditingController dgDays, dgMax;

  @override
  void initState() {
    super.initState();
    AppLock.secure(true);
    _load();
  }

  @override
  void dispose() {
    AppLock.secure(false);
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => error = null);
    try {
      await ShopState.I.load();
      geo = await geoList();
      _fromState();
      try {
        card = await shopGet('card');
        _fromCard();
      } catch (_) {
        card = null;
      }
      if (mounted) setState(() => ready = true);
    } catch (e) {
      if (mounted) setState(() => error = e);
    }
  }

  void _fromState() {
    final s = ShopState.I.settings, p = s.m('pay'), o = s.m('order'), dp = p.m('deposit'), g = o.m('gift');
    cod = p['cod'] != false;
    codFee = TextEditingController(text: numText(o.n('codFee'), blankZero: true));
    ways = [for (final k in _ways.keys) _Way(p.ls('ways').where((w) => w.s('k') == k).firstOrNull ?? {'k': k, 'on': false, 'to': '', 'name': ''})];
    depOn = dp.b('on');
    depKind = dp.s('kind', 'pct').isEmpty ? 'pct' : dp.s('kind', 'pct');
    depValue = TextEditingController(text: numText(dp.n('value'), blankZero: true));
    depOver = TextEditingController(text: numText(dp.n('over'), blankZero: true));
    depWho = dp.s('who', 'all').isEmpty ? 'all' : dp.s('who', 'all');
    giftOn = g.b('on');
    giftPrice = TextEditingController(text: numText(g.n('price'), blankZero: true));
    recv = o.b('recv');
    br = [for (final b in s.ls('branches')) _Branch(b)];
    dirty = false;
  }

  void _fromCard() {
    final d = card!.m('digi');
    dgDays = TextEditingController(text: '${d.i('days')}');
    dgMax = TextEditingController(text: '${d.i('max')}');
  }

  void ch(VoidCallback f) => setState(() {
        f();
        dirty = true;
      });
  void mark(String _) {
    if (!dirty) setState(() => dirty = true);
  }

  Future<void> save() async {
    final bad = br.where((b) => b.n.text.trim().isEmpty).firstOrNull;
    if (bad != null) throw ApiError(400, 'branch', 'اكتب اسم الفرع.');
    await shopPost('settings', {
      'settings': {
        'pay': {
          'cod': cod,
          'ways': [for (final w in ways) {'k': w.k, 'on': w.on, 'to': w.to.text.trim(), 'name': w.name.text.trim()}],
          'deposit': {'on': depOn, 'kind': depKind, 'value': numOf(depValue), 'over': numOf(depOver), 'who': depWho},
        },
        'order': {
          'codFee': numOf(codFee),
          'gift': {'on': giftOn, 'price': numOf(giftPrice)},
          'recv': recv,
        },
        'branches': [for (final b in br) b.json],
      },
    });
    if (!mounted) return;
    setState(_fromState);
    toast(context, 'اتحفظ ✅');
  }

  Future<void> cardSet(Json body, {String? done}) async {
    try {
      final t = asJson(await Api.I.post('shop.ashx', {'a': 'card-set', ...body}));
      if (!mounted) return;
      setState(() {
        card = t;
        _fromCard();
      });
      if (done != null) toast(context, done);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) => LeaveGuard(
        dirty: dirty,
        child: SbPage(
          title: 'الدفع والفروع',
          fab: dirty ? SaveFab(onSave: save) : null,
          body: !ready
              ? error != null
                  ? ErrorState(message: errText(error!), onRetry: _load)
                  : const Center(child: CircularProgressIndicator())
              : Items([
                  FormCard(title: 'طرق الدفع', sub: 'الفلوس بتوصلك إنت على طول. إحنا بنظهر للزبون تحوّل فين، وهو بيبعت صورة التحويل، وانت تراجعها من الأوردر.', children: [
                    SwitchRow(title: 'كاش عند الاستلام', value: cod, onChanged: (v) => ch(() => cod = v)),
                    NumField(codFee, 'رسوم الدفع عند الاستلام', suffix: 'ج', decimal: true, helper: 'فاضي = من غير رسوم', onChanged: mark),
                    for (final w in ways)
                      CardBox(
                        color: Sb.of(context).soft,
                        child: Column(children: [
                          SwitchRow(title: _ways[w.k]!.$1, value: w.on, onChanged: (v) => ch(() => w.on = v)),
                          Field(w.to, _ways[w.k]!.$2, hint: _ways[w.k]!.$3, dir: TextDirection.ltr, maxLength: 80, onChanged: mark),
                          Field(w.name, 'الاسم اللي هيظهر', maxLength: 60, onChanged: mark),
                        ]),
                      ),
                  ]),
                  FormCard(title: 'عربون قبل التجهيز', sub: 'للطلبات كاش عند الاستلام: الزبون يحوّل جزء الأول، والباقي للمندوب. بيقلل الطلبات اللي بترجع.', children: [
                    SwitchRow(title: 'اطلب عربون', value: depOn, onChanged: (v) => ch(() => depOn = v)),
                    Pick<String>(label: 'نوعه', value: depKind, items: const [('pct', 'نسبة %'), ('amt', 'مبلغ')], onChanged: (v) => ch(() => depKind = v)),
                    NumField(depValue, 'كام', decimal: true, suffix: depKind == 'pct' ? '%' : 'ج', onChanged: mark),
                    NumField(depOver, 'للطلبات من', suffix: 'ج', decimal: true, helper: 'فاضي = كل الطلبات', onChanged: mark),
                    Pick<String>(label: 'من مين', value: depWho, items: const [('all', 'كل الزباين'), ('new', 'اللي لسه ماستلمش منك قبل كده')], onChanged: (v) => ch(() => depWho = v)),
                  ]),
                  FormCard(title: 'الهدايا والمستلم', children: [
                    SwitchRow(title: 'تغليف هدية ورسالة', sub: 'الزبون يختارها في صفحة الطلب', value: giftOn, onChanged: (v) => ch(() => giftOn = v)),
                    NumField(giftPrice, 'سعر التغليف', suffix: 'ج', decimal: true, helper: 'فاضي = مجاني', onChanged: mark),
                    SwitchRow(title: 'حد تاني يستلم', sub: 'الزبون يكتب اسم ورقم المستلم، مفيدة للهدايا', value: recv, onChanged: (v) => ch(() => recv = v)),
                  ]),
                  FormCard(
                    title: 'الفروع والاستلام من المحل',
                    sub: 'بتظهر في صفحة «تواصل معنا»، ولو فعّلت الاستلام الزبون يختارها من غير شحن.',
                    trailing: TextButton.icon(onPressed: () => ch(() => br.add(_Branch({'gov': 1, 'pickup': true}))), icon: const Icon(Icons.add_rounded), label: const Text('فرع')),
                    children: [
                      if (br.isEmpty) const Hint('مفيش فروع. لو بتبيع أونلاين بس، سيبها فاضية.'),
                      for (final b in br) _branch(context, b),
                    ],
                  ),
                  if (card != null) _card(context),
                ]),
        ),
      );

  Widget _branch(BuildContext context, _Branch b) => CardBox(
        color: Sb.of(context).soft,
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Field(b.n, 'اسم الفرع (مطلوب)', maxLength: 60, onChanged: mark),
          Pick<int>(label: 'المحافظة', value: b.gov, items: [for (final g in geo) (g.i('id'), g.ss('n').firstOrNull ?? '')], onChanged: (v) => ch(() => b.gov = v)),
          const SizedBox(height: 8),
          Field(b.ad, 'العنوان', maxLength: 200, onChanged: mark),
          Field(b.ph, 'التليفون', dir: TextDirection.ltr, keyboard: TextInputType.phone, onChanged: mark),
          Field(b.hours, 'المواعيد', hint: 'من 10 الصبح لـ 10 بالليل', maxLength: 100, onChanged: mark),
          Field(b.map, 'لينك الخريطة', hint: 'https://maps.app.goo.gl/...', helper: 'من خرائط جوجل: مشاركة ثم نسخ الرابط', dir: TextDirection.ltr, maxLength: 300, onChanged: mark),
          SwitchRow(title: 'ينفع الزبون يستلم منه', value: b.pickup, onChanged: (v) => ch(() => b.pickup = v)),
          Align(
            alignment: AlignmentDirectional.centerEnd,
            child: TextButton(
              style: TextButton.styleFrom(foregroundColor: Sb.of(context).err),
              onPressed: () async {
                if (await confirm(context, title: 'تمسح الفرع ده؟', ok: 'امسح الفرع', danger: true)) ch(() => br.remove(b));
              },
              child: const Text('امسح الفرع'),
            ),
          ),
        ]),
      );

  // ---------- Paymob and the digital products (card.js) ----------
  Widget _card(BuildContext context) {
    final s = Sb.of(context);
    final t = card!;
    final linked = t.b('linked');
    final pill = !linked
        ? ('مش مربوط', s.muted)
        : t.s('err').isNotEmpty
            ? ('وقف', s.err)
            : t.s('worked').isNotEmpty
                ? ('شغال', s.ok)
                : ('لسه ماتجربش', s.warn);
    final dg = t.m('digi');
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      FormCard(
        title: 'الدفع بالكارت والتقسيط (Paymob)',
        trailing: Pill(pill.$1, color: pill.$2),
        sub: 'الزبون يدفع بالكارت أو المحفظة أو التقسيط على صفحة Paymob، والفلوس بتروح لحسابك إنت عند Paymob على طول. Sellybot مابياخدش منها حاجة، ورسوم Paymob بينك وبينهم.',
        children: [
          if (linked && !t.b('live')) Text('مفاتيح تجربة: الزباين مش هيدفعوا فلوس حقيقية. حط مفاتيح Live قبل ما تفتح الدفع للزباين.', style: TextStyle(color: s.err)),
          if (t.s('err').isNotEmpty) Text(t.s('err'), style: TextStyle(color: s.err)),
          if (linked && t.s('worked').isEmpty && t.s('err').isEmpty)
            const Hint('المفاتيح اتحفظت. بيبان إنها شغالة مع أول دفع ناجح (جرّب بنفسك بأوردر صغير).')
          else if (t.s('worked').isNotEmpty)
            Hint('أول دفع نجح ${date(t.s('worked'))}.'),
          SwitchRow(
            title: 'الدفع أونلاين في المتجر',
            sub: linked ? 'الزبون يختار الكارت أو المحفظة أو التقسيط وهو بيأكد الطلب' : 'اربط حسابك الأول',
            value: t.b('on'),
            onChanged: linked ? (v) => cardSet({'on': v}) : null,
          ),
          if (t.i('waiting') > 0)
            Hint('${plural(t.i('waiting'), 'أوردر واحد مستني الدفع دلوقتي', 'أوردرين مستنيين الدفع دلوقتي', 'أوردرات مستنية الدفع دلوقتي', 'أوردر مستني الدفع دلوقتي')}. اللي مايتدفعش خلال 30 دقيقة بيتلغى لوحده والكمية بترجع.'),
          DeskNote(linked ? 'تغيير مفاتيح Paymob أو فصل الحساب.' : 'ربط حسابك على Paymob بالمفاتيح (Secret Key و Public Key و HMAC ورقم الـ Integration).'),
        ],
      ),
      const SizedBox(height: 12),
      FormCard(
        title: 'المنتجات الرقمية',
        trailing: Pill(dg.b('on') ? 'شغالة' : 'مقفولة', color: dg.b('on') ? s.ok : s.muted),
        sub: 'ملف (PDF، ZIP، كتاب، صوت، فيديو، صور لحد 50 ميجا) أو لينك (كورس، فولدر) أو أكواد. مفيش شحن: الزبون بيدفع الأول (كارت أو تحويل) وبيوصله لينك خاص على الواتساب وفي صفحة الطلب.',
        children: [
          SwitchRow(title: 'بيع منتجات رقمية', sub: 'بتختار من المنتج نفسه إنه رقمي', value: dg.b('on'), onChanged: (v) => cardSet({'digi': v})),
          if (dg.b('on') && !(t.b('on') && linked) && t.i('transfer') == 0)
            Text('مفيش طريقة دفع مقدّم في متجرك (كارت أو تحويل)، فالمنتجات الرقمية مش هتتباع. فعّل واحدة منهم.', style: TextStyle(color: s.err)),
          Row(children: [
            Expanded(child: NumField(dgDays, 'اللينك شغال كام يوم', suffix: 'يوم')),
            const SizedBox(width: 10),
            Expanded(child: NumField(dgMax, 'كام مرة تحميل', suffix: 'مرة')),
          ]),
          Row(children: [
            BusyButton('احفظ', ghost: true, onPressed: () => cardSet({'days': numOf(dgDays).round(), 'max': numOf(dgMax).round()}, done: 'اتحفظ ✅')),
            const SizedBox(width: 10),
            Expanded(
              child: Hint('${dg.i('count') > 0 ? '${plural(dg.i('count'), 'منتج رقمي واحد', 'منتجين رقميين', 'منتجات رقمية', 'منتج رقمي')} · ' : ''}الملفات: ${fmt(dg.n('mb'), 1)} من ${fmt(dg.i('maxMb'))} ميجا'),
            ),
          ]),
        ],
      ),
    ]);
  }
}
