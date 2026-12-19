// Phase 9: «الباقات والخصومات», GET superadmin.ashx?action=plans (Billing.PlanJson for the admin, and usdRate), like admin.html's
// renderPlans: a card per plan with its discount badge, its pills, the price before and after, the discount's end, the Claude
// budget, the lowest profit, the estimated messages and the features. Tapping a card opens the editor (/plans/<id>), «＋» a new
// plan (/plans/0); deleting and the discount are in the editor. «🔒 المميزات حسب الباقة» is its own screen (/locks).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../money/widgets.dart';

/// discountText(): the badge's own text, else «خصم ٢٠٪» / «خصم ٢٠٠ ج.م»
String discountText(Json p) {
  final d = p.mOrNull('discount');
  if (d == null) return '';
  if (d.s('label').isNotEmpty) return d.s('label');
  return d.s('type') == 'percent' ? 'خصم ${pct(d.n('value'))}' : 'خصم ${money(d.n('value'))}';
}

/// an icon for a feature line, by its words (feat-icons.js: the first match wins, anything else a check mark)
IconData featIcon(String text) {
  const rules = <(String, IconData)>[
    (r'واتس|whatsapp', Icons.chat_rounded),
    (r'أولوي|اولوي|سريع|فوري', Icons.bolt_rounded),
    (r'دعم|مساعدة فني|support', Icons.headset_mic_outlined),
    (r'كل مميزات|كل المميزات|زي باقة', Icons.layers_outlined),
    (r'رسا?يل|رسالة|رصيد|استهلاك', Icons.trending_up_rounded),
    (r'أوردر|اوردر|طلبات|طلب|شحن|تتبع', Icons.inventory_2_outlined),
    (r'shopify|شوبيفاي|متجر|woo|سلة|زد|zid', Icons.shopping_bag_outlined),
    (r'ملف|pdf|word|excel|رفع', Icons.description_outlined),
    (r'شكل|لون|ألوان|الوان|تصميم|ثيم', Icons.palette_outlined),
    (r'تقرير|تقارير|إحصائي|احصائي|تحليل', Icons.bar_chart_rounded),
    (r'أمان|امان|حماية|تشفير', Icons.lock_outline_rounded),
    (r'لغات|لغة|دومين|نطاق', Icons.language_rounded),
    (r'مساعد|ذكي|ذكاء|24|بوت|\bai\b', Icons.auto_awesome_outlined),
  ];
  for (final r in rules) {
    if (RegExp(r.$1, caseSensitive: false).hasMatch(text)) return r.$2;
  }
  return Icons.check_rounded;
}

class PlansScreen extends StatefulWidget {
  const PlansScreen({super.key});
  @override
  State<PlansScreen> createState() => _PlansScreenState();
}

class _PlansScreenState extends State<PlansScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  Future<void> _open(int id) async {
    await context.push('/plans/$id');
    key.currentState?.reload();
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'الباقات والخصومات',
      actions: [IconButton(tooltip: 'باقة جديدة', icon: const Icon(Icons.add_rounded), onPressed: () => _open(0))],
      body: LoadView<Json>(
        key: key,
        load: () => Api.I.sa('plans'),
        builder: (context, o, reload) {
          final s = Sb.of(context);
          final plans = o.ls('plans');
          return Items([
            Text('كل باقة ليها سعر بالجنيه ورصيد شهري في Claude بالدولار. الرصيد هو حد الاستهلاك اللي بيتحط للمتجر، وعدد الرسايل المكتوب تقديري حسب حجم داتا المتجر.',
                style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
            CardBox(
              onTap: () => context.push('/locks'),
              child: Row(children: [
                const Text('🔒', style: TextStyle(fontSize: 20)),
                const SizedBox(width: 10),
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    const Text('المميزات حسب الباقة', style: TextStyle(fontWeight: FontWeight.w700)),
                    Text('أول باقة فيها كل ميزة، والباقات اللي أعلى منها بتاخدها معاها', style: TextStyle(color: s.muted, fontSize: 12.5)),
                  ]),
                ),
                Icon(Icons.chevron_left_rounded, color: s.muted),
              ]),
            ),
            if (plans.isEmpty) const CardBox(child: EmptyState('مفيش باقات', icon: '💎')),
            for (final p in plans) _card(context, p),
            CardBox(
              onTap: () => _open(0),
              child: Padding(
                padding: const EdgeInsets.symmetric(vertical: 10),
                child: Column(children: [
                  Text('＋', style: TextStyle(fontSize: 26, color: s.brand, fontWeight: FontWeight.w700)),
                  const Text('باقة جديدة', style: TextStyle(fontWeight: FontWeight.w700)),
                ]),
              ),
            ),
          ]);
        },
      ),
    );
  }

  Widget _card(BuildContext context, Json p) {
    final s = Sb.of(context);
    final disc = p.mOrNull('discount');
    final days = p.i('durationDays');
    final card = CardBox(
      onTap: () => _open(p.i('id')),
      border: p.b('isFeatured') ? s.brand : null,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        if (disc != null || p.b('isFeatured') || !p.b('isActive') || p.b('includesWa') || p.b('noDiscounts') || p.b('once') || p.b('noAppGift'))
          Padding(
            padding: const EdgeInsets.only(bottom: 8),
            child: Wrap(spacing: 6, runSpacing: 6, children: [
              if (disc != null) Pill(discountText(p), color: s.err, solid: true),
              if (p.b('isFeatured')) Pill('⭐ الأكثر طلبًا', color: s.brand),
              if (!p.b('isActive')) Pill('مخفية', color: s.err),
              if (p.b('includesWa')) Pill('📱 الواتساب جوه الباقة', color: s.ok),
              if (p.b('noDiscounts')) Pill(p.b('noAppGift') ? '💰 سعر ثابت: من غير كوبونات ولا خصومات' : '💰 سعر ثابت: الكوبون الوحيد هدية الأبلكيشن'),
              if (p.b('once')) Pill('🔁 مرة واحدة لكل تاجر', color: s.info),
              if (p.b('noAppGift')) const Pill('📲 من غير كود الأبلكيشن'),
            ]),
          ),
        Row(children: [
          Expanded(child: Text(p.s('name'), style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700))),
          Icon(Icons.edit_outlined, size: 19, color: s.muted),
        ]),
        if (p.s('description').isNotEmpty) Text(p.s('description'), style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.5)),
        const SizedBox(height: 8),
        Wrap(crossAxisAlignment: WrapCrossAlignment.end, spacing: 6, children: [
          Text(fmt(p.n('finalPrice')), style: TextStyle(fontSize: 26, fontWeight: FontWeight.w700, color: s.ink, height: 1.1)),
          Padding(
            padding: const EdgeInsets.only(bottom: 3),
            child: Text('ج.م / ${planDur(days)}', style: TextStyle(color: s.muted, fontSize: 13)),
          ),
          if (disc != null)
            Padding(
              padding: const EdgeInsets.only(bottom: 3),
              child: Text(fmt(p.n('priceEgp')), style: TextStyle(color: s.muted, fontSize: 15, decoration: TextDecoration.lineThrough)),
            ),
        ]),
        // the day typed in the editor (discountRaw); discount.endsAt is 23:59:59 UTC, already the next day in Cairo
        if (disc != null && disc.s('endsAt').isNotEmpty)
          Padding(
            padding: const EdgeInsets.only(top: 2),
            child: Text('⏰ الخصم لحد ${date(p.m('discountRaw').s('endsAt').isNotEmpty ? p.m('discountRaw').s('endsAt') : disc.s('endsAt'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
          ),
        const SizedBox(height: 10),
        StatGrid([
          (p.b('pool') ? 'رصيد Claude للمدة كلها' : 'رصيد Claude', StatGrid.v('${fmt(p.n('usdBudget'), 2)}\$')),
          ('أقل ربح لو استهلك كله', signedText(context, p.n('minProfitEgp'))),
          (p.b('pool') ? 'رسالة للمدة · صغيرة' : 'رسالة · داتا صغيرة', StatGrid.v('~${fmt(p.m('messages').n('small'))}')),
          (p.b('pool') ? 'رسالة للمدة · كبيرة' : 'رسالة · داتا كبيرة', StatGrid.v('~${fmt(p.m('messages').n('large'))}')),
        ]),
        if (p.ss('features').isNotEmpty) ...[
          const SizedBox(height: 10),
          for (final f in p.ss('features'))
            Padding(
              padding: const EdgeInsets.symmetric(vertical: 3),
              child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Padding(padding: const EdgeInsets.only(top: 2), child: Icon(featIcon(f), size: 17, color: s.brand)),
                const SizedBox(width: 8),
                Expanded(child: Text(f, style: const TextStyle(fontSize: 14, height: 1.45))),
              ]),
            ),
        ],
      ]),
    );
    return p.b('isActive') ? card : Opacity(opacity: .7, child: card);
  }
}
