// «ℹ️ معلومات» on the Shopify / EasyOrders screens, the parts the user asked for on 2026-12-03 (the web's cards in dashboard.html,
// [data-pfp="info"]): what the merchant gets from the messages, the shipping companies and the tracking.
//   - «📲 الرسايل بتمشي إزاي؟»: the order's way, step by step, who gets each message (the web's .pf-steps)
//   - «🚚 شركات الشحن: بتستفيد إيه؟»: when the carriers are open to the store (shipTab, the web's .pf-ship-only)
//   - «📍 «طلبي فين؟»»: when the plan has "tracking"
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart';
import 'shopify_screen.dart' show shipTab;

/// one step: its icon, its head, who gets it (cu = the customer, me = the owner, in = «زبايني»), the line, and a sample message
typedef PfStep = (String icon, String title, List<String> who, String text, String? quote);

const _sizeSample = '⚠️ أوردر #1043 (أحمد محمد): إنت شحنته «Small»، وبوسطة سجّلته «Large». ده ممكن يزوّد عليك مصاريف الشحن حوالي 25 ج.م. لو الحجم ده غلط، كلّم بوسطة واطلب مراجعته.';

/// the three cards; [shopify] false = EasyOrders
List<Widget> pfInfoMore(BuildContext context, {required bool shopify}) {
  final s = Sb.of(context);
  final ship = shipTab();
  final name = shopify ? 'Shopify' : 'EasyOrders';
  final extras = [
    if (shopify && Me.I.can('carts')) '🛒 الزبون اللي ساب منتجات في السلة ومكمّلش الطلب يوصله تذكير.',
    if (Me.I.can('restock')) '🔔 الزبون اللي سأل على منتج خلصان يوصله رسالة أول ما يرجع.',
  ];
  Widget link(String label, String key) => Align(
        alignment: AlignmentDirectional.centerStart,
        child: TextButton(
          style: TextButton.styleFrom(padding: const EdgeInsets.symmetric(horizontal: 4), minimumSize: const Size(0, 36), visualDensity: VisualDensity.compact),
          onPressed: () => pfGo(context, key),
          child: Text(label),
        ),
      );
  return [
    Panel(
      icon: '📲',
      title: 'الرسايل بتمشي إزاي؟',
      sub: 'من ساعة ما الزبون يطلب من متجرك على $name لحد ما الأوردر يتسلّم: إمتى بتتبعت رسالة، ولمين.${shopify ? ' كلها محتاجة الربط الكامل.' : ''}',
      children: [
        PfSteps([
          (
            '🛒',
            'الزبون طلب',
            ['cu'],
            '${shopify ? '' : 'أول ما الـ Webhook يبلّغنا بالطلب، يوصل للزبون '}رسالة فيها تفاصيل طلبه. يرد بـ 1 يأكد أو 2 يلغي، ${shopify ? 'والإلغاء بيتنفذ في Shopify لوحده' : 'وحالة الأوردر بتتغيّر في EasyOrders لوحدها'}. أقل أوردرات وهمية ومرتجعات.',
            null
          ),
          ('⏰', 'الزبون مردّش', ['cu', 'me'], 'تذكير واحد بعد ساعة أو 3 أو 6 ساعات، إنت بتختار. ولو فضل مردّش، يوصلك تنبيه تكلّمه، أو يوصل لفريقك بالدور. ومش بنبعت بالليل.', null),
          if (Me.I.can('delivery'))
            (
              '🚚',
              'الأوردر خرج للتوصيل',
              ['cu'],
              shopify
                  ? 'رسالة إن المندوب جايله النهارده، يجهّز المبلغ ويخلّي موبايله جنبه. بتتبعت لما شركة الشحن تحدّث الشحنة في Shopify لـ «Out for delivery»، وبتقلّل الأوردرات اللي بترجع عشان الزبون مارَدّش على المندوب.'
                  : 'رسالة إن طلبه خرج مع شركة الشحن، والمبلغ اللي يجهّزه، ويخلّي موبايله جنبه. بتتبعت أول ما حالة الأوردر في EasyOrders تبقى «In delivery»، ولو شركة الشحن مش بتغيّرها لوحدها غيّرها إنت. بتقلّل الأوردرات اللي بترجع عشان الزبون مارَدّش على المندوب.',
              null
            ),
          if (ship) ...[
            ('📵', 'التسليم فشل', ['cu', 'me'], 'يوصلك السبب اللي المندوب كتبه، والزبون يوصله «رسالة الإنقاذ» يقولنا فيها إيه المشكلة، ولو ردّ بنبعتلك ردّه. فتلحق الأوردر قبل ما يرجع.', null),
            ('↩️', 'الشحنة راجعة أو اتلغت أو ضاعت', ['me'], 'تنبيه على الواتساب وفي الأبلكيشن 🔔، عشان مفيش مرتجع يفوتك.', null),
            ('📏', 'شركة الشحن كبّرت حجم الشحنة', ['me'], 'لو سجّلتها أكبر أو أتقل من اللي بعته، يوصلك:', _sizeSample),
            ('✅', 'اتسلّم أو رجع', ['in'], 'حالة الأوردر ونسبة استلام الزبون بتتحدث لوحدها من شركة الشحن، فتعرف مين بيستلم ومين بيرجّع.', null),
          ],
        ]),
        if (extras.isNotEmpty)
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Text('ومن «🚀 مميزات الواتساب» في صفحة الواتساب كمان:', style: TextStyle(fontWeight: FontWeight.w700, height: 1.5)),
              for (final x in extras) Padding(padding: const EdgeInsets.only(top: 4), child: Text(x, style: const TextStyle(fontSize: 13.5, height: 1.55))),
            ]),
          ),
        Text('💡 رسايل الزبون كلها بتطلع من رقم واتساب متجرك، فلازم يكون مربوط من صفحة الواتساب. وكل رسالة ليها زرار تشغّلها أو تقفلها بيه:',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        Wrap(spacing: 4, children: [link('📲 الطلبات والواتساب ←', 'orders'), if (ship) link('🚚 شركات الشحن ←', 'ship')]),
      ],
    ),
    if (ship)
      Panel(
        icon: '🚚',
        title: 'شركات الشحن: بتستفيد إيه؟',
        sub: 'اربط حسابك على بوسطة أو ShipBlu أو J&T أو أرامكس، وإحنا نتابع شحنات أوردرات $name بتاعتك بدالك.',
        children: [
          PfWhy([
            (
              '🔎',
              'من غير ما تكتب حاجة',
              shopify
                  ? 'بنلاقي الشحنة لوحدنا من رقم التتبع اللي أبلكيشن شركة الشحن بيكتبه على الأوردر في Shopify. ولو عندك رقم بوليصة تاني، تكتبه بنفسك.'
                  : 'أول ما الأوردر يبقى «في الشحن» على EasyOrders بندوّر على شحنته عند بوسطة وShipBlu لوحدنا. ومع J&T وأرامكس بتكتب رقم البوليصة بنفسك.'
            ),
            ('📵', 'تعرف ليه الأوردر مااتسلّمش', 'السبب يوصلك على الواتساب أول ما المندوب يكتبه، والزبون يوصله «رسالة الإنقاذ»، فتلحق الأوردر قبل ما يرجع.'),
            ('↩️', 'مفيش مرتجع يفوتك', 'لو الشحنة راجعة أو اتلغت أو ضاعت أو اتعطّلت عند الشركة، يوصلك تنبيه.'),
            ('📏', 'الشركة ماتكبّرش الحجم عليك', 'لو سجّلت الشحنة أكبر أو أتقل من اللي كانت عليه قبل ما تستلمها، بنقولك رقم الأوردر وقد إيه ممكن تزوّد عليك. وتقدر ترفع كشف حساب الشركة ونراجعه كله.'),
            ('👥', '«زبايني» من الشركة نفسها', 'حالة كل أوردر (اتشحن، اتسلّم، رجع) ونسبة استلام كل زبون بتتحدث من شركة الشحن.'),
            ('🔒', 'مفاتيحك في أمان', 'بتتحفظ متشفّرة، ولما تفصل الشركة بتتمسح. ولكل شركة زرار تقفل بيه رسالة الزبون، وزرار للتنبيهات.'),
          ]),
          link('🚚 اربط شركة الشحن ←', 'ship'),
        ],
      ),
    if (Me.I.can('tracking'))
      Panel(
        icon: '📍',
        title: '«طلبي فين؟»: الزبون يعرف لوحده',
        sub: 'بدل ما يكلّمك ويسألك، يسأل المساعد في الشات أو على الواتساب.',
        children: [
          PfWhy([
            (
              '💬',
              'يسأل ويعرف في ثانية',
              shopify
                  ? 'المساعد يقوله حالة أوردره وشركة الشحن ولينك التتبع.'
                  : 'المساعد يقوله حالة أوردره (اتأكد، بيتجهز، خرج مع شركة الشحن…) والمنتجات والإجمالي. EasyOrders مابتدّيناش اسم شركة الشحن ولا رقم التتبع.'
            ),
            (
              '🔒',
              'محدش يشوف أوردر حد تاني',
              'المساعد مابيقولش أي تفاصيل غير لما الزبون يكتب رقم الأوردر و${shopify ? 'الإيميل أو الموبايل' : 'الموبايل'} اللي طلب بيه وتطابق، ومحاولات التخمين ليها حد.'
            ),
            if (ship) ('🚚', 'وإنت كمان بتتابع', 'كل شحنة وحالتها وآخر تحديث من الشركة في «🚚 الشحن».'),
          ]),
          Text(shopify ? 'بيشتغل مع الربط الكامل، وبتشغّله من:' : 'بتشغّله من:', style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
          link('📲 الطلبات والواتساب ←', 'orders'),
        ],
      ),
  ];
}

/// the web's .pf-steps: an icon in a circle on a line, the head with who gets it in pills, the line, and a sample message
class PfSteps extends StatelessWidget {
  final List<PfStep> steps;
  const PfSteps(this.steps, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    Widget who(String w) {
      final (t, c) = switch (w) { 'cu' => ('للزبون', s.ok), 'me' => ('ليك', s.brand), _ => ('في «زبايني»', s.muted) };
      return Pill(t, color: c);
    }

    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (var i = 0; i < steps.length; i++)
        IntrinsicHeight(
          child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            SizedBox(
              width: 38,
              child: Column(children: [
                Container(
                  width: 38,
                  height: 38,
                  alignment: Alignment.center,
                  decoration: BoxDecoration(color: s.brand.withValues(alpha: .12), shape: BoxShape.circle),
                  child: Text(steps[i].$1, style: const TextStyle(fontSize: 17)),
                ),
                if (i < steps.length - 1) Expanded(child: Container(width: 2, margin: const EdgeInsets.symmetric(vertical: 3), color: s.line)),
              ]),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Padding(
                padding: EdgeInsets.only(top: 7, bottom: i < steps.length - 1 ? 16 : 0),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Wrap(spacing: 6, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                    Text(steps[i].$2, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5)),
                    for (final w in steps[i].$3) who(w),
                  ]),
                  const SizedBox(height: 4),
                  Text(steps[i].$4, style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
                  if (steps[i].$5 != null)
                    Container(
                      margin: const EdgeInsets.only(top: 8),
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
                      child: Text(steps[i].$5!, style: const TextStyle(fontSize: 13, height: 1.65)),
                    ),
                ]),
              ),
            ),
          ]),
        ),
    ]);
  }
}
