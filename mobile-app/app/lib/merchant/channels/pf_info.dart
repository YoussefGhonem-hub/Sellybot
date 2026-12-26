// «ℹ️ معلومات» on the Shopify / EasyOrders / WooCommerce screens, the parts the user asked for on 2026-12-03 (the web's cards in
// dashboard.html, [data-pfp="info"], and its pfInfoOpen):
//   - PfInfo + PfAcc: every card an accordion (the first open), «↕️ افتح الكل / ⬆️ اقفل الكل» on top (the web's .pf-acc / .pf-acc-all)
//   - pfInfoMore(context, plat): what the merchant gets from the messages, the shipping companies and the tracking, in each platform's words
//       «📲 الرسايل بتمشي إزاي؟»: the order's way, step by step, who gets each message (PfSteps, the web's .pf-steps), and what it
//         looks like on WhatsApp (WaPreviews: the web's WA_SAMPLE, in the store's name; only what the plan has)
//       «🚚 شركات الشحن: بتستفيد إيه؟»: when the carriers are open to the store (shipTab, the web's .pf-ship-only)
//       «📍 «طلبي فين؟»»: when the plan has "tracking"
//   - PfFlow: the web's .eo-flow (the store → its lines → the assistant → the customer, each line with its state once linked)
//   - PfNeedBox: the web's .eo-need (what the link needs, what each part gives)
//   - pfGets: «كل اللي بتاخده من ربط X», what that platform's link gives (the web's #shGets / #eoGets / #wooGets)
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'chat_kit.dart';
import 'common.dart' show goTo;
import 'ship_out.dart';
import 'shopify_screen.dart' show shipTab;

/// one step: its icon, its head, who gets it (cu = the customer, me = the owner, in = «زبايني»), the line, a sample message as text
/// ([quote]) and the WhatsApp previews under it ([wa]: keys of _waSample)
class PfStep {
  final String icon, title, text;
  final List<String> who, wa;
  final String? quote;
  final List<(String, String)> links;   // (label, a tab's key or a '/m/…' page)
  const PfStep(this.icon, this.title, this.who, this.text, {this.quote, this.wa = const [], this.links = const []});
}

const _sizeSample = '⚠️ أوردر #1043 (أحمد محمد): إنت شحنته «Small»، وبوسطة سجّلته «Large». ده ممكن يزوّد عليك مصاريف الشحن حوالي 25 ج.م. لو الحجم ده غلط، كلّم بوسطة واطلب مراجعته.';

/// 'shopify' | 'easyorders' | 'woocommerce' | 'zid' | 'salla' → its name
String pfName(String plat) => storeSys[plat] ?? const {'zid': 'Zid', 'salla': 'سلة'}[plat] ?? plat;

/// «💡 إزاي تستفيد من الربط؟» (the web's first card, the user, 2026-12-13): the steps in order, each with its way there
Widget pfBenefits(String plat) {
  final sh = plat == 'shopify', eo = plat == 'easyorders', wc = plat == 'woocommerce';
  const link = PfStep('🔗', 'اربط متجرك', [], 'المساعد يرد من منتجاتك وأسعارك والمخزون، من غير ما ترفع ملفات ولا تحدّثها بإيدك.', links: [('🔗 الربط ←', 'link')]);
  const wa = PfStep('📱', 'اربط واتساب متجرك', [], 'الزبون يسأل بالليل أو وإنت مشغول ويترد عليه في ثانية. ومن نفس الرقم بتطلع رسايل التأكيد والفاتورة والشحن.',
      links: [('💬 صفحة الواتساب ←', '/m/wa')]);
  final data = PfStep(
    '🎓',
    eo ? 'اكتب الشحن والاسترجاع' : 'كمّل اللي المساعد ماعرفوش',
    const [],
    eo
        ? 'دي مش بتيجي من EasyOrders. اكتب أسعار الشحن ومدة التوصيل وسياسة الاسترجاع مرة واحدة، والمساعد يرد بيهم. وأي سؤال ماعرفش يرد عليه بيظهرلك هناك تجاوبه.'
        : 'اكتب اللي مش مكتوب في متجرك (زي المقاس المناسب لكل وزن). وأي سؤال ماعرفش يرد عليه بيظهرلك هناك تجاوبه مرة واحدة.',
    links: const [('🎓 علّم مساعدك ←', '/m/data')],
  );
  final chat = PfStep('💬', 'شغّل الشات على متجرك', const [],
      'اللي بيتفرج على المنتجات يسأل عن المقاس أو الشحن قبل ما يمشي${sh && Me.I.can('chatorders') ? '، ويطلب وهو بيكلّم المساعد' : ''}.',
      links: const [('💬 الشات ←', 'chat')]);
  final orders = PfStep('📲', 'شغّل تأكيد الطلبات', const [],
      'الأوردر الوهمي بيتلغي قبل ما تشحنه${Me.I.can('tracking') ? '، واللي بيسأل «أوردري فين؟» يعرف لوحده من غير ما يكلّمك' : ''}.',
      links: const [('📲 الطلبات ←', 'orders')]);
  const ship = PfStep('🚚', 'اربط شركة الشحن', [], 'لو أوردر ماتسلّمش تعرف السبب وتلحقه قبل ما يرجع، والزبون بيوصله رقم التتبع.', links: [('🚚 الشحن ←', 'ship')]);
  final nums = PfStep(
    '📊',
    'تابع أرقامك كل أسبوع',
    const [],
    'تعرف أكتر منتج بيتباع${wc ? '' : ' واللي واقف'}، ومين بيشتري تاني ومين بيرجّع، فتقرر تشتري إيه وتبعت عرض لمين.',
    links: [
      if (!wc) ('📦 المنتجات ←', 'products'),
      if (Me.I.can('stats')) ('📊 التحليلات ←', 'stats'),
      ('👥 زبايني ←', '/m/crm'),
    ],
  );
  return PfAcc(
    key: const ValueKey('pf-use'),
    icon: '💡',
    title: 'إزاي تستفيد من الربط؟',
    sub: 'الربط أول خطوة بس. امشي على دول، وكل خطوة بتزوّدلك فايدة.',
    open: true,
    children: [
      PfSteps(vals: const {}, [
        link,
        wa,
        if (eo) data,
        chat,
        orders,
        if (shipTab()) ship,
        nums,
        if (!eo) data,
      ]),
    ],
  );
}

// ------------------------------------------------------------------ Zid and سلة

/// «معلومات» on the Zid and سلة screens (the web's #appPanesTpl, one text for both): all its cards
List<Widget> pfInfoApp(BuildContext context, String plat) {
  final s = Sb.of(context);
  final sys = pfName(plat), v = waVals(plat), ship = shipTab(), stats = Me.I.can('stats'), carts = Me.I.can('carts');
  Widget head(String t) => Text(t, style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13, color: s.brand));
  Widget foot(String t) => Text(t, style: TextStyle(color: s.muted, fontSize: 13, height: 1.55));
  Widget link(String label, String key) => Align(
        alignment: AlignmentDirectional.centerStart,
        child: TextButton(
          style: TextButton.styleFrom(padding: const EdgeInsets.symmetric(horizontal: 4), minimumSize: const Size(0, 36), visualDensity: VisualDensity.compact),
          onPressed: () => pfGo(context, key),
          child: Text(label),
        ),
      );
  return [
    PfAcc(key: const ValueKey('pf-use'), icon: 'i:idea', title: 'إزاي تستفيد من الربط؟', sub: 'الربط أول خطوة بس. امشي على دول، وكل خطوة بتزوّدلك فايدة.', open: true, children: [
      PfSteps(vals: const {}, [
        const PfStep('i:link', 'اربط متجرك', [], 'المساعد يرد من منتجاتك وأسعارك والمخزون، من غير ما ترفع ملفات. والشات بيظهر على متجرك لوحده من غير كود.', links: [('الربط ←', 'link')]),
        const PfStep('i:phone', 'اربط واتساب متجرك', [], 'الزبون يسأل بالليل أو وإنت مشغول ويترد عليه في ثانية. ومن نفس الرقم بتطلع رسايل التأكيد والشحن والسلة المتروكة.', links: [('صفحة الواتساب ←', '/m/wa')]),
        const PfStep('i:edit', 'اكتب الشحن والاسترجاع', [], 'اكتب أسعار الشحن ومدة التوصيل وسياسة الاسترجاع مرة واحدة، والمساعد يرد بيهم. وأي سؤال ماعرفش يرد عليه بيظهرلك هناك تجاوبه.', links: [('علّم مساعدك ←', '/m/data')]),
        const PfStep('i:orders', 'شغّل تأكيد الطلبات', [], 'الطلب الوهمي بيتلغي قبل ما تشحنه، والزبون اللي مردّش بيوصله تذكير.', links: [('الطلبات والواتساب ←', 'orders')]),
        if (ship) const PfStep('i:ship', 'اربط شركة الشحن', [], 'لو طلب ماتسلّمش تعرف السبب وتلحقه قبل ما يرجع.', links: [('شركات الشحن ←', 'ship')]),
        PfStep('i:stats', 'تابع أرقامك كل أسبوع', const [], 'تعرف أكتر منتج بيتباع واللي واقف، ومين بيشتري تاني، فتقرر تشتري إيه وتبعت عرض لمين.',
            links: [('المنتجات ←', 'products'), if (stats) ('التحليلات ←', 'stats'), ('زبايني ←', '/m/crm')]),
      ]),
    ]),
    PfAcc(key: const ValueKey('pf-gets'), icon: 'i:offer', title: 'كل اللي بتاخده من ربط $sys', sub: 'كل اللي بنوفرهولك بعد ما تربط متجرك.', children: [
      head('المساعد ومتجرك'),
      PfWhy([
        ('i:box', 'رد من منتجاتك', 'الأسعار والخصومات والخيارات (زي المقاس واللون) والمخزون، ومعاها لينك المنتج.'),
        ('i:more', 'تحديث لوحده', 'لما تغيّر سعر أو كمية أو تضيف منتج في $sys، التعديل بيوصل للمساعد من غير ما تعمل حاجة.'),
        ('i:chat', 'الشات على متجرك', 'بيظهر لوحده بعد الربط، من غير كود.'),
      ]),
      head('الطلبات والرسايل'),
      PfWhy([
        if (Me.I.can('tracking')) ('i:target', '«طلبي فين؟»', 'الزبون يعرف حالة طلبه لوحده، ورقم التتبع لو مكتوب على الطلب.'),
        ('i:phone', 'تأكيد الطلب على واتساب', 'الزبون يأكد أو يلغي برد واحد، والتغيير بيتكتب في $sys.'),
        ('i:ship', 'رسالة «طلبك اتشحن»', 'برقم التتبع واسم شركة الشحن، مرة واحدة لكل طلب.'),
        if (carts) ('i:inbox', 'تذكير السلة المتروكة', 'اللي حط منتجات ومشي يوصله تذكير واحد بلينك يكمّل منه.'),
        if (ship) ('i:target', 'متابعة الشحن', 'سبب فشل التسليم، ورسالة للزبون قبل ما الطلب يرجع.'),
      ]),
      head('الزباين والأرقام'),
      PfWhy([
        ('i:users', '«زبايني» بيتملي لوحده', 'كل زبون وطلباته على $sys، القديمة والجديدة.'),
        ('i:files', 'تاب «المنتجات»', 'منتجاتك ومخزونها ومبيعات كل منتج.'),
        if (stats) ('i:stats', 'تاب «التحليلات»', 'مبيعاتك وأكتر منتجاتك وأحسن زباينك.'),
      ]),
      foot('رسايل الزبون محتاجة رقم واتساب متجرك يكون مربوط.'),
    ]),
    PfAcc(key: const ValueKey('pf-msgs'), icon: 'i:chat', title: 'الرسايل بتمشي إزاي؟', sub: 'من ساعة ما الزبون يطلب من متجرك على $sys لحد ما الطلب يتسلّم: إمتى بتتبعت رسالة، ولمين.', children: [
      PfSteps(vals: v, [
        PfStep('i:orders', 'الزبون طلب', const ['cu'], 'يوصله من رقم متجرك رسالة فيها تفاصيل طلبه. يرد بـ 1 يأكد (وبنكتب ملاحظة على الطلب) أو 2 يلغي، والطلب بيتلغي في $sys لوحده.', wa: const ['confirm']),
        if (Me.I.can('returns'))
          const PfStep('i:shield', 'الطلب جاي من زبون بيرجّع كتير', ['me'], 'لو الزبون ده رجّع طلبات قبل كده، أو معلّم عليه «ماتشحنلوش» في «زبايني»، يوصلك تنبيه قبل ما تشحنله.', wa: ['returns']),
        const PfStep('i:bot', 'الزبون مردّش', ['cu', 'me'], 'تذكير واحد بعد ساعة أو 3 أو 6 ساعات، إنت بتختار. ولو فضل مردّش، يوصلك تنبيه تكلّمه.', wa: ['remind', 'silent']),
        PfStep('i:box', 'الطلب اتشحن', const ['cu'], 'أول ما الطلب يتشحن في $sys، يوصل للزبون رقم التتبع واسم شركة الشحن.', wa: const ['shipped']),
        const PfStep('i:ask', 'الزبون سأل «الطلب اتأخر ليه؟»', ['me'], 'المساعد يطمّنه من غير ما يوعده بميعاد، ويبلّغك على طول برقمه ورقم الطلب.', wa: ['late']),
        if (ship) ...[
          const PfStep('i:phone', 'التسليم فشل', ['cu', 'me'], 'يوصلك السبب اللي المندوب كتبه، والزبون يوصله رسالة يقولنا فيها إيه المشكلة، ولو ردّ بنبعتلك ردّه.', wa: ['rescue', 'rescueMe']),
          const PfStep('i:users', 'اتسلّم أو رجع', ['in'], 'حالة الطلب ونسبة استلام الزبون بتتحدث لوحدها من شركة الشحن.'),
        ],
        if (carts) const PfStep('i:inbox', 'ولو الزبون ساب السلة', ['cu'], 'يوصله تذكير واحد فيه اللي اختاره ولينك يكمّل منه.', wa: ['cart']),
      ]),
      foot('كل رسالة ليها زرار تشغّلها أو تقفلها بيه في:'),
      link('الطلبات والواتساب ←', 'orders'),
    ]),
    if (ship)
      PfAcc(key: const ValueKey('pf-ship'), icon: 'i:ship', title: 'شركات الشحن: بتستفيد إيه؟', sub: 'اربط حسابك على بوسطة أو ShipBlu أو J&T أو أرامكس، وإحنا نتابع شحنات طلبات $sys بتاعتك بدالك.', children: [
        PfWhy([
          ('i:target', 'من غير ما تكتب حاجة', 'رقم التتبع اللي على الطلب في $sys بناخده لوحدنا لو الشحنة مع شركة من دول. ولو مفيش رقم بندوّر على الشحنة عند بوسطة وShipBlu، ومع J&T وأرامكس بتكتبه بنفسك.'),
          ('i:phone', 'تعرف ليه الطلب مااتسلّمش', 'السبب يوصلك على الواتساب أول ما المندوب يكتبه، والزبون يوصله رسالة، فتلحق الطلب قبل ما يرجع.'),
          ('i:back', 'مفيش مرتجع يفوتك', 'لو الشحنة راجعة أو اتلغت أو ضاعت، يوصلك تنبيه.'),
          ('i:box', 'الشركة ماتكبّرش الحجم عليك', 'لو سجّلت الشحنة أكبر أو أتقل من اللي بعته، بنقولك رقم الطلب.'),
          ('i:shield', 'مفاتيحك في أمان', 'بتتحفظ متشفّرة، ولما تفصل الشركة بتتمسح.'),
        ]),
        link('اربط شركة الشحن ←', 'ship'),
      ]),
    if (Me.I.can('tracking'))
      PfAcc(key: const ValueKey('pf-track'), icon: 'i:ask', title: '«طلبي فين؟»: الزبون يعرف لوحده', sub: 'بدل ما يكلّمك ويسألك، يسأل المساعد في الشات أو على الواتساب.', children: [
        const PfWhy([
          ('i:chat', 'يسأل ويعرف في ثانية', 'المساعد يقوله حالة طلبه والمنتجات والإجمالي، واسم شركة الشحن ورقم التتبع لو مكتوبين على الطلب.'),
          ('i:shield', 'محدش يشوف طلب حد تاني', 'المساعد مابيقولش أي تفاصيل غير لما الزبون يكتب رقم الطلب والموبايل أو الإيميل اللي طلب بيه وتطابق.'),
        ]),
        WaPreviews(const ['lookup'], v),
      ]),
  ];
}

/// «شركات الشحن» on the Zid and سلة screens
List<Widget> pfShipApp(String plat) => [
      if (!Me.I.value.m(plat).b('connected')) PfNeed('بعد الربط، تابع شحنات طلبات ${pfName(plat)} مع شركة الشحن، وسبب أي طلب مااتسلّمش يوصلك على واتساب.') else ShipOutPart(src: plat),
    ];

// ------------------------------------------------------------------ what the link gives

/// ('g', heading, '', '') or (icon, title, line, plan feature | 'ship'), per platform (the web's cards)
const _gets = <String, List<(String, String, String, String)>>{
  'shopify': [
    ('g', 'المساعد ومتجرك', '', ''),
    ('📦', 'رد من منتجاتك', 'الأسعار والمقاسات والألوان والمخزون.', ''),
    ('📜', 'سياسات متجرك', 'الشحن والاسترجاع بيتقروا من متجرك لوحدهم.', ''),
    ('🔄', 'تحديث في ثواني', 'أي تغيير في سعر أو منتج المساعد بيعرفه على طول.', ''),
    ('💬', 'الشات على متجرك', 'بيتركّب بضغطة.', ''),
    ('g', 'الأوردرات والرسايل', '', ''),
    ('📍', '«أوردري فين؟»', 'حالة الأوردر وشركة الشحن ولينك التتبع.', 'tracking'),
    ('📲', 'تأكيد الطلب على واتساب', 'الزبون يأكد أو يلغي، واللي ماردّش بنتابعه.', ''),
    ('🧾', 'فاتورة للزبون', 'بيوصله لينكها بعد ما يأكد الأوردر.', ''),
    ('📦', 'رسالة «اتشحن»', 'برقم التتبع أول ما الأوردر يتعمله Fulfilled.', ''),
    ('📅', 'رسالة يوم التوصيل', 'الزبون يعرف إن أوردره خرج، ويجهّز المبلغ.', 'delivery'),
    ('🚚', 'متابعة الشحن', 'سبب فشل التسليم، ورسالة إنقاذ للزبون، وتنبيه المرتجع وحجم الشحنة.', 'ship'),
    ('🛒', 'الطلب من جوه الشات', 'الزبون يطلب وهو بيكلّم المساعد.', 'chatorders'),
    ('g', 'الزباين والأرقام', '', ''),
    ('🔔', '«بلّغني لما يرجع»', 'اللي سأل على منتج خلصان يوصله رسالة أول ما يرجع.', 'restock'),
    ('🧺', 'استرجاع السلة المتروكة', 'اللي ساب طلبه من غير ما يكمّل يوصله تذكير.', 'carts'),
    ('👥', '«زبايني» بيتملي لوحده', 'أوردرات آخر 60 يوم وكل جديد.', ''),
    ('✏️', 'تاب «المنتجات»', 'تشوف منتجاتك ومبيعاتها وتعدّلها من Sellybot.', ''),
    ('📊', 'تاب «التحليلات»', 'مبيعاتك وأكتر منتجاتك وأحسن زباينك.', 'stats'),
  ],
  'easyorders': [
    ('g', 'المساعد ومتجرك', '', ''),
    ('📦', 'رد من منتجاتك', 'الأسعار والخصومات والمقاسات والألوان والمخزون.', ''),
    ('🔄', 'تحديث لوحده', 'بعد كل أوردر جديد وكل 6 ساعات.', ''),
    ('💬', 'الشات على متجرك', 'كود بتلزقه مرة واحدة.', ''),
    ('g', 'الأوردرات والرسايل', '', ''),
    ('📍', '«أوردري فين؟»', 'الزبون يعرف حالة أوردره لوحده.', 'tracking'),
    ('📲', 'تأكيد الطلب على واتساب', 'الحالة بتتغيّر في EasyOrders لوحدها، واللي ماردّش بنتابعه.', ''),
    ('🧾', 'فاتورة للزبون', 'بيوصله لينكها بعد ما يأكد الأوردر.', ''),
    ('📦', 'رسالة «اتشحن»', 'برقم التتبع لما تربط شركة الشحن.', ''),
    ('📅', 'رسالة يوم التوصيل', 'الزبون يعرف إن أوردره خرج، ويجهّز المبلغ.', 'delivery'),
    ('🚚', 'متابعة الشحن', 'سبب فشل التسليم، ورسالة إنقاذ للزبون، وتنبيه المرتجع وحجم الشحنة.', 'ship'),
    ('g', 'الزباين والأرقام', '', ''),
    ('🔔', '«بلّغني لما يرجع»', 'اللي سأل على منتج خلصان يوصله رسالة أول ما يرجع.', 'restock'),
    ('👥', '«زبايني» بيتملي لوحده', 'بأوردراتك من يوم الربط.', ''),
    ('🗂️', 'تاب «المنتجات»', 'منتجاتك ومخزونها ومبيعات كل منتج.', ''),
    ('📊', 'تاب «التحليلات»', 'مبيعاتك وأكتر منتجاتك وأحسن زباينك.', 'stats'),
  ],
  'woocommerce': [
    ('g', 'المساعد ومتجرك', '', ''),
    ('📦', 'رد من منتجاتك', 'الأسعار والخصومات والمقاسات والكمية بالظبط.', ''),
    ('🚚', 'أسعار الشحن', 'لكل منطقة، من «مناطق الشحن» في متجرك.', ''),
    ('🔄', 'تحديث فوري', 'مع كل تغيير في منتج أو طلب.', ''),
    ('💬', 'الشات على متجرك', 'كود بتلزقه مرة واحدة.', ''),
    ('g', 'الأوردرات والرسايل', '', ''),
    ('📍', '«أوردري فين؟»', 'الزبون يعرف حالة أوردره لوحده.', 'tracking'),
    ('📲', 'تأكيد الطلب على واتساب', '2 بيلغي الأوردر في متجرك، و1 بيكتب عليه ملاحظة.', ''),
    ('🧾', 'فاتورة للزبون', 'بيوصله لينكها بعد ما يأكد الأوردر.', ''),
    ('📦', 'رسالة «اتشحن»', 'برقم التتبع لما تربط شركة الشحن.', ''),
    ('📅', 'رسالة يوم التوصيل', 'على الحالة اللي إنت بتختارها.', 'delivery'),
    ('🚚', 'متابعة الشحن', 'سبب فشل التسليم، ورسالة إنقاذ للزبون، وتنبيه المرتجع وحجم الشحنة.', 'ship'),
    ('g', 'الزباين والأرقام', '', ''),
    ('🔔', '«بلّغني لما يرجع»', 'اللي سأل على منتج خلصان يوصله رسالة أول ما يرجع.', 'restock'),
    ('👥', '«زبايني» بيتملي لوحده', 'أوردرات آخر 60 يوم وكل جديد.', ''),
    ('📊', 'تاب «التحليلات»', 'مبيعاتك وأكتر منتجاتك وأحسن زباينك.', 'stats'),
  ],
};
const _getsFoot = <String, String>{
  'shopify': '📌 المميزات دي محتاجة أبلكيشن Sellybot متسطّب على متجرك، ورسايل الزبون محتاجة رقم واتساب متجرك يكون مربوط.',
  'easyorders': '📌 رسايل الزبون محتاجة رقم واتساب متجرك يكون مربوط.',
  'woocommerce': '📌 رسايل الزبون محتاجة رقم واتساب متجرك يكون مربوط.',
};

/// «كل اللي بتاخده من ربط X»: only what [plat]'s own link gives, in three groups, less what the plan lacks; [more] above the note
Widget pfGets(BuildContext context, String plat, {List<Widget> more = const []}) {
  final s = Sb.of(context);
  final groups = <(String, List<(String, String, String)>)>[];
  for (final (icon, title, line, feat) in _gets[plat]!) {
    if (icon == 'g') {
      groups.add((title, []));
    } else if (feat.isEmpty || (feat == 'ship' ? shipTab() : Me.I.can(feat))) {
      groups.last.$2.add((icon, title, line));
    }
  }
  return PfAcc(
    key: const ValueKey('pf-gets'),
    icon: '🎁',
    title: 'كل اللي بتاخده من ربط ${pfName(plat)}',
    sub: 'كل اللي بنوفرهولك بعد ما تربط متجرك.',
    children: [
      for (final (head, rows) in groups) ...[
        Text(head, style: TextStyle(fontWeight: FontWeight.w700, fontSize: 13, color: s.brand)),
        PfWhy(rows),
      ],
      ...more,
      Text(_getsFoot[plat]!, style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
    ],
  );
}

/// the three cards, in [plat]'s words ('shopify' | 'easyorders' | 'woocommerce'), as accordions (closed)
List<Widget> pfInfoMore(BuildContext context, String plat) {
  final s = Sb.of(context);
  final ship = shipTab();
  final sh = plat == 'shopify', wc = plat == 'woocommerce';
  final name = pfName(plat);
  final v = waVals(plat);
  final extras = [
    if (sh && Me.I.can('carts')) '🛒 الزبون اللي ساب منتجات في السلة ومكمّلش الطلب يوصله تذكير.',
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
    PfAcc(
      key: const ValueKey('pf-msgs'),
      icon: '📲',
      title: 'الرسايل بتمشي إزاي؟',
      sub: 'من ساعة ما الزبون يطلب من متجرك على $name لحد ما الأوردر يتسلّم: إمتى بتتبعت رسالة، ولمين.${sh ? ' كلها محتاجة الربط الكامل.' : ''}',
      children: [
        PfSteps(vals: v, [
          PfStep(
            '🛒',
            'الزبون طلب',
            const ['cu'],
            switch (plat) {
              'shopify' => 'رسالة فيها تفاصيل طلبه. يرد بـ 1 يأكد أو 2 يلغي، والإلغاء بيتنفذ في Shopify لوحده. أقل أوردرات وهمية ومرتجعات. ولما يأكد، رد «اتأكد» بيبقى فيه لينك فاتورته.',
              'easyorders' => 'أول ما الـ Webhook يبلّغنا بالطلب، يوصل للزبون رسالة فيها تفاصيل طلبه. يرد بـ 1 يأكد أو 2 يلغي، وحالة الأوردر بتتغيّر في EasyOrders لوحدها. أقل أوردرات وهمية ومرتجعات. ولما يأكد، رد «اتأكد» بيبقى فيه لينك فاتورته.',
              _ => 'أول ما WooCommerce تبلّغنا بالطلب، يوصل للزبون رسالة فيها تفاصيل طلبه. يرد بـ 1 يأكد (وبنكتب ملاحظة على الأوردر) أو 2 يلغي، والأوردر بيتلغي في WooCommerce لوحده والمخزون يرجع. أقل أوردرات وهمية ومرتجعات. والدفع أونلاين بيستنى لحد ما الفلوس توصل. ولما يأكد، رد «اتأكد» بيبقى فيه لينك فاتورته.',
            },
            wa: const ['confirm'],
          ),
          if (Me.I.can('returns'))
            const PfStep('↩️', 'الطلب جاي من زبون بيرجّع كتير', ['me'],
                'لو الزبون ده رجّع أوردرات قبل كده، أو معلّم عليه «ماتشحنلوش» في «👥 زبايني»، يوصلك تنبيه قبل ما تشحنله، فتأكّد معاه بمكالمة أو تطلب الشحن مقدم.',
                wa: ['returns']),
          const PfStep('⏰', 'الزبون مردّش', ['cu', 'me'], 'تذكير واحد بعد ساعة أو 3 أو 6 ساعات، إنت بتختار. ولو فضل مردّش، يوصلك تنبيه تكلّمه، أو يوصل لفريقك بالدور. ومش بنبعت بالليل.',
              wa: ['remind', 'silent']),
          if (sh)
            const PfStep('📦', 'الأوردر اتشحن', ['cu'], 'أول ما الأوردر يتعمله Fulfilled برقم تتبع، يوصل للزبون رقم التتبع واسم شركة الشحن ولينك المتابعة.', wa: ['shipped'])
          else if (ship)
            const PfStep('📦', 'الأوردر اتشحن', ['cu'], 'أول ما شركة الشحن اللي رابطها تبدأ تتابع الشحنة، يوصل للزبون رقم التتبع واسم الشركة.', wa: ['shipped']),
          if (Me.I.can('delivery'))
            PfStep(
              '🚚',
              'الأوردر خرج للتوصيل',
              const ['cu'],
              switch (plat) {
                'shopify' => 'رسالة إن المندوب جايله النهارده، يجهّز المبلغ ويخلّي موبايله جنبه. بتتبعت لما شركة الشحن تحدّث الشحنة في Shopify لـ «Out for delivery»، وبتقلّل الأوردرات اللي بترجع عشان الزبون مارَدّش على المندوب.',
                'easyorders' => 'رسالة إن طلبه خرج مع شركة الشحن، والمبلغ اللي يجهّزه، ويخلّي موبايله جنبه. بتتبعت أول ما حالة الأوردر في EasyOrders تبقى «In delivery»، ولو شركة الشحن مش بتغيّرها لوحدها غيّرها إنت. بتقلّل الأوردرات اللي بترجع عشان الزبون مارَدّش على المندوب.',
                _ => 'رسالة إن طلبه خرج مع شركة الشحن، والمبلغ اللي يجهّزه، ويخلّي موبايله جنبه. WooCommerce مافيهاش حالة «خرج للتوصيل» لوحدها، فبتختار من «📲 الطلبات والواتساب» الحالة اللي إضافة شركة الشحن عندك بتعملها، أو بتغيّرها إنت لما تسلّم الأوردر للمندوب.',
              },
              wa: const ['delivery'],
            ),
          const PfStep('⏳', 'الزبون سأل «الأوردر اتأخر ليه؟»', ['me'], 'المساعد يطمّنه من غير ما يوعده بميعاد، ويبلّغك على طول برقمه ورقم الأوردر.', wa: ['late']),
          if (ship) ...[
            const PfStep('📵', 'التسليم فشل', ['cu', 'me'], 'يوصلك السبب اللي المندوب كتبه، والزبون يوصله «رسالة الإنقاذ» يقولنا فيها إيه المشكلة، ولو ردّ بنبعتلك ردّه. فتلحق الأوردر قبل ما يرجع.',
                wa: ['rescue', 'rescueMe']),
            const PfStep('↩️', 'الشحنة راجعة أو اتلغت أو ضاعت', ['me'], 'تنبيه على الواتساب وفي الأبلكيشن 🔔، عشان مفيش مرتجع يفوتك.'),
            const PfStep('📏', 'شركة الشحن كبّرت حجم الشحنة', ['me'], 'لو سجّلتها أكبر أو أتقل من اللي بعته، يوصلك:', quote: _sizeSample),
            PfStep('✅', 'اتسلّم أو رجع', const ['in'],
                'حالة الأوردر ونسبة استلام الزبون بتتحدث لوحدها من ${wc ? 'WooCommerce ومن ' : ''}شركة الشحن، فتعرف مين بيستلم ومين بيرجّع.'),
          ],
        ]),
        if (extras.isNotEmpty)
          Container(
            padding: const EdgeInsets.all(12),
            decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              const Text('ومن «🚀 مميزات الواتساب» في صفحة الواتساب كمان:', style: TextStyle(fontWeight: FontWeight.w700, height: 1.5)),
              for (final x in extras) Padding(padding: const EdgeInsets.only(top: 4), child: Text(x, style: const TextStyle(fontSize: 13.5, height: 1.55))),
              WaPreviews([if (sh) 'cart', 'restock'], v),
            ]),
          ),
        Text('💡 رسايل الزبون كلها بتطلع من رقم واتساب متجرك، فلازم يكون مربوط من صفحة الواتساب. وكل رسالة ليها زرار تشغّلها أو تقفلها بيه:',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
        Wrap(spacing: 4, children: [link('📲 الطلبات والواتساب ←', 'orders'), if (ship) link('🚚 شركات الشحن ←', 'ship')]),
      ],
    ),
    if (ship)
      PfAcc(
        key: const ValueKey('pf-ship'),
        icon: '🚚',
        title: 'شركات الشحن: بتستفيد إيه؟',
        sub: 'اربط حسابك على بوسطة أو ShipBlu أو J&T أو أرامكس، وإحنا نتابع شحنات أوردرات $name بتاعتك بدالك.',
        children: [
          PfWhy([
            (
              '🔎',
              'من غير ما تكتب حاجة',
              switch (plat) {
                'shopify' => 'بنلاقي الشحنة لوحدنا من رقم التتبع اللي أبلكيشن شركة الشحن بيكتبه على الأوردر في Shopify. ولو عندك رقم بوليصة تاني، تكتبه بنفسك.',
                'easyorders' => 'أول ما الأوردر يبقى «في الشحن» على EasyOrders بندوّر على شحنته عند بوسطة وShipBlu لوحدنا. ومع J&T وأرامكس بتكتب رقم البوليصة بنفسك.',
                _ => 'أول ما الأوردر يبقى «اتشحن» أو «خرج للتوصيل» بندوّر على شحنته عند بوسطة وShipBlu لوحدنا. ومع J&T وأرامكس بتكتب رقم البوليصة بنفسك.',
              }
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
      PfAcc(
        key: const ValueKey('pf-track'),
        icon: '📍',
        title: '«طلبي فين؟»: الزبون يعرف لوحده',
        sub: 'بدل ما يكلّمك ويسألك، يسأل المساعد في الشات أو على الواتساب.',
        children: [
          PfWhy([
            (
              '💬',
              'يسأل ويعرف في ثانية',
              switch (plat) {
                'shopify' => 'المساعد يقوله حالة أوردره وشركة الشحن ولينك التتبع.',
                'easyorders' => 'المساعد يقوله حالة أوردره (اتأكد، بيتجهز، خرج مع شركة الشحن…) والمنتجات والإجمالي. EasyOrders مابتدّيناش اسم شركة الشحن ولا رقم التتبع.',
                _ => 'المساعد يقوله حالة أوردره (بيتجهز، اتشحن، اكتمل…) والمنتجات والإجمالي. WooCommerce نفسها مافيهاش رقم تتبع، فبنقول الحالة بس.',
              }
            ),
            (
              '🔒',
              'محدش يشوف أوردر حد تاني',
              'المساعد مابيقولش أي تفاصيل غير لما الزبون يكتب رقم الأوردر و${switch (plat) { 'shopify' => 'الإيميل أو الموبايل', 'easyorders' => 'الموبايل', _ => 'الموبايل أو الإيميل' }} اللي طلب بيه وتطابق، ومحاولات التخمين ليها حد.'
            ),
            if (ship) ('🚚', 'وإنت كمان بتتابع', 'كل شحنة وحالتها وآخر تحديث من الشركة في «🚚 الشحن».'),
          ]),
          WaPreviews(const ['lookup'], v),
          Text(sh ? 'بيشتغل مع الربط الكامل، وبتشغّله من:' : 'بتشغّله من:', style: TextStyle(color: s.muted, fontSize: 13, height: 1.55)),
          link('📲 الطلبات والواتساب ←', 'orders'),
        ],
      ),
  ];
}

// ------------------------------------------------------------------ the accordions

/// the «ℹ️ معلومات» tab's cards (PfAcc, and anything else such as SyncedParts), with «↕️ افتح الكل / ⬆️ اقفل الكل» on top
class PfInfo extends StatefulWidget {
  final List<Widget> children;
  const PfInfo(this.children, {super.key});
  @override
  State<PfInfo> createState() => _PfInfoState();
}

class _PfInfoState extends State<PfInfo> {
  final _cards = <_PfAccState>{};

  @override
  void initState() {
    super.initState();
    // the cards say open or closed once they're built: the button's words follow
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) setState(() {});
    });
  }

  bool get _allOpen => _cards.isNotEmpty && _cards.every((c) => c.open);

  /// a card opened or closed by hand
  void _changed() {
    if (mounted) setState(() {});
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final all = _allOpen;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Row(children: [
        Expanded(child: Text('👇 دوس على أي جزء عشان يفتح', style: TextStyle(color: s.muted, fontSize: 13))),
        OutlinedButton(
          style: OutlinedButton.styleFrom(shape: const StadiumBorder(), visualDensity: VisualDensity.compact, padding: const EdgeInsets.symmetric(horizontal: 14)),
          onPressed: () {
            for (final c in _cards.toList()) {
              c.set(!all);
            }
            setState(() {});
          },
          child: Text(all ? '⬆️ اقفل الكل' : '↕️ افتح الكل'),
        ),
      ]),
      for (final c in widget.children) ...[const SizedBox(height: 12), c],
    ]);
  }
}

/// a card that opens and closes (the web's details.pf-acc): its icon, title and line in the head, the chevron, the body under a line
class PfAcc extends StatefulWidget {
  final String icon, title;
  final String? sub;
  final bool open;
  final List<Widget> children;
  const PfAcc({super.key, required this.icon, required this.title, this.sub, this.open = false, this.children = const []});
  @override
  State<PfAcc> createState() => _PfAccState();
}

class _PfAccState extends State<PfAcc> with SingleTickerProviderStateMixin {
  late bool open = widget.open;
  late final AnimationController _c = AnimationController(vsync: this, duration: const Duration(milliseconds: 240), value: widget.open ? 1.0 : 0.0)
    ..addStatusListener((st) {
      if (st == AnimationStatus.dismissed && mounted) setState(() {});   // closed: the body leaves the tree
    });
  late final Animation<double> _size = CurvedAnimation(parent: _c, curve: Curves.easeInOutCubic);
  _PfInfoState? _group;

  @override
  void initState() {
    super.initState();
    _group = context.findAncestorStateOfType<_PfInfoState>();
    _group?._cards.add(this);
  }

  @override
  void dispose() {
    _group?._cards.remove(this);
    _c.dispose();
    super.dispose();
  }

  void set(bool v) {
    if (v == open) return;
    setState(() => open = v);
    if (v) {
      _c.forward();
    } else {
      _c.reverse();
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      padding: EdgeInsets.zero,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        InkWell(
          onTap: () {
            set(!open);
            _group?._changed();
          },
          child: Padding(
            padding: const EdgeInsets.fromLTRB(14, 14, 12, 14),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Container(
                width: 40,
                height: 40,
                alignment: Alignment.center,
                decoration: BoxDecoration(color: s.brand.withValues(alpha: .10), borderRadius: BorderRadius.circular(12)),
                child: pfIcon(context, widget.icon, 20),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(widget.title, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700, height: 1.4)),
                  if (widget.sub != null) Padding(padding: const EdgeInsets.only(top: 2), child: Text(widget.sub!, style: TextStyle(color: s.muted, fontSize: 13, height: 1.5))),
                ]),
              ),
              const SizedBox(width: 6),
              Padding(
                padding: const EdgeInsets.only(top: 8),
                child: AnimatedRotation(
                    turns: open ? .5 : 0, duration: const Duration(milliseconds: 240), child: Icon(Icons.expand_more_rounded, color: open ? s.brand : s.muted)),
              ),
            ]),
          ),
        ),
        SizeTransition(
          sizeFactor: _size,
          alignment: AlignmentDirectional.topCenter,
          child: _c.isDismissed
              ? const SizedBox(width: double.infinity)
              : Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  Divider(height: 1, thickness: 1, color: s.line),
                  Padding(
                    padding: const EdgeInsets.fromLTRB(14, 14, 14, 16),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                      for (var i = 0; i < widget.children.length; i++) ...[if (i > 0) const SizedBox(height: 10), widget.children[i]],
                    ]),
                  ),
                ]),
        ),
      ]),
    );
  }
}

// ------------------------------------------------------------------ the steps

/// the web's .pf-steps: an icon in a circle on a line, the head with who gets it in pills, the line, a sample message, the previews
class PfSteps extends StatelessWidget {
  final List<PfStep> steps;
  final Map<String, String> vals;
  const PfSteps(this.steps, {super.key, required this.vals});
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
                  child: pfIcon(context, steps[i].icon, 17),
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
                    Text(steps[i].title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14.5)),
                    for (final w in steps[i].who) who(w),
                  ]),
                  const SizedBox(height: 4),
                  Text(steps[i].text, style: TextStyle(color: s.muted, fontSize: 13, height: 1.6)),
                  if (steps[i].quote != null)
                    Container(
                      margin: const EdgeInsets.only(top: 8),
                      padding: const EdgeInsets.all(10),
                      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
                      child: Text(steps[i].quote!, style: const TextStyle(fontSize: 13, height: 1.65)),
                    ),
                  if (steps[i].wa.isNotEmpty) WaPreviews(steps[i].wa, vals),
                  if (steps[i].links.isNotEmpty)
                    Wrap(spacing: 4, children: [
                      for (final (label, to) in steps[i].links)
                        TextButton(
                          style: TextButton.styleFrom(padding: const EdgeInsets.symmetric(horizontal: 4), minimumSize: const Size(0, 36), visualDensity: VisualDensity.compact),
                          onPressed: () => to.startsWith('/') ? goTo(context, to) : pfGo(context, to),
                          child: Text(label),
                        ),
                    ]),
                ]),
              ),
            ),
          ]),
        ),
    ]);
  }
}

// ------------------------------------------------------------------ what it looks like on WhatsApp

/// what the customer and the owner really get (the texts are the server's own: OrderConfirm, Followup, Delivery, CarrierOuter, Crm,
/// Restock, Carts), the web's WA_SAMPLE: who reads it (cu = the customer, me = the owner, chat = the assistant's answer) and the
/// bubbles (in = what we send, out = their answer, the time); {store} {sys} {link} {dn} {lookup} are filled by waVals
const _waSample = <String, (String, List<(String, String, String)>)>{
  'confirm': ('cu', [
    ('in', 'أهلًا سارة 👋\nشكرًا إنك طلبت من *{store}*!\n\n🧾 *طلب رقم #1052*\n• فستان سواريه (المقاس: M) × 1\n💰 الإجمالي: *950 ج.م*\n💵 الدفع: كاش عند الاستلام\n📍 التوصيل: 12 شارع النصر، مدينة نصر\n\nمن فضلك أكّد طلبك عشان نبدأ نجهّزه:\nاكتب *1* لتأكيد الطلب ✅\nاكتب *2* لإلغاء الطلب ❌', '7:41 م'),
    ('out', '1', '7:43 م'),
    ('in', 'تمام ✅ طلبك #1052 اتأكد، وهنبدأ نجهّزه على طول. شكرًا لثقتك في *{store}* 🙏\n{inv}', '7:43 م'),
  ]),
  'shipped': ('cu', [
    ('in', '📦 أوردرك #1052 من *{store}* اتشحن.\nرقم التتبع: *5803••••* (بوسطة)', '11:30 ص'),
  ]),
  'late': ('me', [
    ('in', '⏰ *زبون بيسأل عن تأخر أوردر* (على الواتساب)\n\n🧾 الأوردر: *#1052*\n📝 قال: عدّى 5 أيام ولسه ماوصلش\n\n📱 رقمه: +20 10 •••• 5678\n👈 كلّمه على الواتساب\n\n💡 المساعد طمّنه وقاله إنك هتتابع، ومحددش ميعاد.', '3:15 م'),
  ]),
  'remind': ('cu', [
    ('in', 'أهلًا سارة 👋\nطلبك *#1052* من *{store}* لسه مستني تأكيدك عشان نبدأ نجهّزه. (الإجمالي: 950 ج.م)\n\nاكتب *1* لتأكيد الطلب ✅\nاكتب *2* لإلغاء الطلب ❌', '10:41 م'),
  ]),
  'silent': ('me', [
    ('in', '📵 *أوردر مردّش على التأكيد*\n🧾 طلب #1052 · سارة · 950 ج.م ({sys})\nبعتناله رسالة التأكيد وتذكير بعدها، ولسه مارَدّش.\n\n📱 رقمه: +20 10 •••• 5678\n👈 كلّمه واتساب\n📞 أو اتصل بيه وأكّد معاه الطلب.\n\n💡 لو رد على الواتساب بـ 1 أو 2 بعد كده، بيتأكد أو يتلغي لوحده.', '1:41 ص'),
  ]),
  'returns': ('me', [
    ('in', '⚠️ *خد بالك من الأوردر ده قبل ما تشحنه*\n🧾 طلب #1052 · سارة · 950 ج.م ({sys})\n↩️ الزبون ده *رجّع أوردرين من 3* عندك قبل كده.\n\n👈 كلّمه واتساب · 👤 ملفه في «زبايني»\n\n💡 أكّد معاه بمكالمة، أو اطلب مصاريف الشحن مقدم قبل ما تشحن.', '7:42 م'),
  ]),
  'delivery': ('cu', [
    ('in', 'أهلًا سارة 👋\nطلبك *#1052* من *{store}* {dn}\n\n💵 المطلوب للمندوب: *950 ج.م* كاش\n📱 يا ريت الموبايل يكون جنبك عشان مكالمة المندوب\n\nولو فيه تغيير في العنوان أو الميعاد، أو مش هيبقى فيه حد موجود، إحنا هنا 🙏', '9:05 ص'),
    ('out', 'تمام، أنا في البيت لحد العصر 👍', '9:07 ص'),
  ]),
  'rescue': ('cu', [
    ('in', 'أهلًا سارة 👋\nبخصوص أوردرك *#1052* من *{store}*: مندوب بوسطة كلّمك ومقدرش يوصلك.\n\nإيه اليوم والوقت اللي يناسبوك؟ ويا ريت الموبايل يكون جنبك 🙏', '2:10 م'),
    ('out', 'بكرة بعد الساعة 5 لو سمحت', '2:14 م'),
  ]),
  'rescueMe': ('me', [
    ('in', '💬 *الزبون ردّ على رسالة الإنقاذ: أوردر #1052* (بوسطة، {sys})\n«بكرة بعد الساعة 5 لو سمحت»\n\n👈 كلّمه واتساب\nرقم التتبع: 5803••••\n\nلو اتفقتوا على ميعاد أو عنوان، بلّغ بوسطة برقم التتبع ده.', '2:14 م'),
  ]),
  'restock': ('cu', [
    ('in', '🔔 خبر حلو! *فستان سواريه (M / أسود)* رجع تاني في *{store}* 🎉\n\nوالطلب من هنا قبل ما يخلص تاني 👇\n{link}\n\n_ولو الرسايل دي مش مناسبة، كلمة «وقف» هنا بتوقفها._', '11:20 ص'),
  ]),
  'cart': ('cu', [
    ('in', 'أهلًا سارة 👋\nشفنا إن طلبك من *{store}* لسه ماكملش:\n🛒 فستان سواريه\n💰 الإجمالي: *950 ج.م*\n\nطلبك محفوظ، وتكملته من هنا بتاخد دقيقة 👇\n{link}\n\nلو عندك أي سؤال عن المقاس أو الشحن، إحنا هنا وهنرد عليك على طول.\n_ولو الرسايل دي مش مناسبة، كلمة «وقف» هنا بتوقفها._', '6:30 م'),
  ]),
  'lookup': ('chat', [
    ('out', 'أوردري فين؟ رقمه 1052 والموبايل 010••••5678', '4:02 م'),
    ('in', '{lookup}', '4:02 م'),
  ]),
};

/// a preview shows only when the plan has its feature (the web's WA_FEAT)
const _waFeat = {'returns': 'returns', 'delivery': 'delivery', 'restock': 'restock', 'cart': 'carts', 'lookup': 'tracking'};

/// the values the previews are written with, in this store's name and [plat]'s words (the web's pfInfoOpen)
Map<String, String> waVals(String plat) {
  final me = Me.I.value;
  final store = me.s('name').trim().isEmpty ? 'متجرك' : me.s('name').trim();
  final site = switch (plat) {
    'shopify' => me.m('shopify').s('domain').isNotEmpty ? 'https://${me.m('shopify').s('domain')}' : '',
    'easyorders' => me.m('easyorders').s('url'),
    'zid' || 'salla' => me.m(plat).s('url'),
    _ => me.m('woocommerce').s('url'),
  };
  final base = (site.isEmpty ? 'https://mystore.com' : site).replaceFirst(RegExp(r'/$'), '');
  return {
    'store': store,
    'sys': pfName(plat),
    'inv': plat == 'zid' || plat == 'salla' ? '🧾 تفاصيل طلبك: $base/…' : '🧾 فاتورتك: https://sellybot.online/api/invoice.ashx?x=…',   // theirs is the order's own page there
    'link': '$base${plat == 'salla' ? '/…' : plat == 'woocommerce' ? '/product/…' : '/products/…'}',
    'dn': plat == 'shopify' ? 'خرج مع المندوب، وهيوصلك النهارده 🚚' : 'خرج مع شركة الشحن وفي الطريق 🚚',
    'lookup': switch (plat) {
      'shopify' => 'طلبك #1052 خرج مع بوسطة 🚚 ورقم التتبع 5803•••• تقدر تتابعه من لينك التتبع، ومتوقع يوصلك بكرة إن شاء الله.',
      'easyorders' => 'طلبك #1052 خرج مع شركة الشحن للتوصيل 🚚 وفيه فستان سواريه (المقاس M)، والإجمالي 950 ج.م.',
      _ => 'طلبك #1052 اتشحن 🚚 وفيه فستان سواريه (المقاس M)، والإجمالي 950 ج.م.',
    },
  };
}

/// the previews [keys] (those the plan has), each a green pill «👀 …» that opens a phone-like WhatsApp chat
class WaPreviews extends StatelessWidget {
  final List<String> keys;
  final Map<String, String> vals;
  const WaPreviews(this.keys, this.vals, {super.key});
  @override
  Widget build(BuildContext context) {
    final shown = keys.where((k) => _waSample.containsKey(k) && (_waFeat[k] == null || Me.I.can(_waFeat[k]!))).toList();
    if (shown.isEmpty) return const SizedBox.shrink();
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [for (final k in shown) _WaOne(key: ValueKey('wa-$k'), k: k, vals: vals)]);
  }
}

class _WaOne extends StatefulWidget {
  final String k;
  final Map<String, String> vals;
  const _WaOne({super.key, required this.k, required this.vals});
  @override
  State<_WaOne> createState() => _WaOneState();
}

class _WaOneState extends State<_WaOne> {
  bool open = false;

  static const _green = Color(0xFF25D366);

  @override
  Widget build(BuildContext context) {
    final dark = Theme.of(context).brightness == Brightness.dark;
    final who = _waSample[widget.k]!.$1;
    final label = switch (who) { 'cu' => 'ده اللي بيوصل لزبونك على الواتساب', 'me' => 'ده التنبيه اللي بيوصلك', _ => 'كده المساعد بيرد على زبونك' };
    final ink = dark ? _green : const Color(0xFF0F7D6C);
    return Padding(
      padding: const EdgeInsets.only(top: 8),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Material(
          type: MaterialType.transparency,
          child: InkWell(
            borderRadius: BorderRadius.circular(99),
            onTap: () => setState(() => open = !open),
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 5),
              decoration: BoxDecoration(
                color: _green.withValues(alpha: dark ? .16 : .12),
                borderRadius: BorderRadius.circular(99),
                border: Border.all(color: _green.withValues(alpha: .32)),
              ),
              child: Row(mainAxisSize: MainAxisSize.min, children: [
                Flexible(child: Text('👀 $label', style: TextStyle(fontSize: 12.5, fontWeight: FontWeight.w700, color: ink))),
                const SizedBox(width: 2),
                AnimatedRotation(turns: open ? .5 : 0, duration: const Duration(milliseconds: 200), child: Icon(Icons.expand_more_rounded, size: 18, color: ink)),
              ]),
            ),
          ),
        ),
        AnimatedSize(
          duration: const Duration(milliseconds: 220),
          curve: Curves.easeInOut,
          alignment: AlignmentDirectional.topStart,
          child: open ? _phone(context, dark) : const SizedBox(width: double.infinity),
        ),
      ]),
    );
  }

  Widget _phone(BuildContext context, bool dark) {
    final s = Sb.of(context);
    final (who, bubbles) = _waSample[widget.k]!;
    final store = widget.vals['store'] ?? 'متجرك';
    final (head, sub, av) = switch (who) {
      'cu' => (store, 'من رقم واتساب متجرك', store.characters.first),
      'me' => ('تنبيه ليك من Sellybot', 'على موبايلك أو لفريقك', '🔔'),
      _ => ('المساعد', 'في الشات أو على الواتساب', '🤖'),
    };
    final top = switch (who) {
      'cu' => const BoxDecoration(color: Color(0xFF075E54)),
      'me' => BoxDecoration(gradient: s.grad),
      _ => const BoxDecoration(color: Color(0xFF3B3486)),
    };
    String fill(String t) => t.replaceAllMapped(RegExp(r'\{(\w+)\}'), (m) => widget.vals[m.group(1)] ?? m.group(0)!);
    return Container(
      margin: const EdgeInsets.only(top: 8),
      constraints: const BoxConstraints(maxWidth: 430),
      clipBehavior: Clip.antiAlias,
      decoration: BoxDecoration(borderRadius: BorderRadius.circular(16), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
          decoration: top,
          child: Row(children: [
            Container(
              width: 30,
              height: 30,
              alignment: Alignment.center,
              decoration: BoxDecoration(color: Colors.white.withValues(alpha: .22), shape: BoxShape.circle),
              child: Text(av, style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: 13)),
            ),
            const SizedBox(width: 9),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(head, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: 13.5, height: 1.3)),
                Text(sub, style: TextStyle(color: Colors.white.withValues(alpha: .85), fontSize: 11, height: 1.3)),
              ]),
            ),
          ]),
        ),
        Container(
          color: dark ? const Color(0xFF0B141A) : const Color(0xFFEFEAE2),
          padding: const EdgeInsets.fromLTRB(12, 12, 12, 14),
          // a bubble is at most 90% wide: a Row with a tenth left empty (no LayoutBuilder: the steps around it measure their height)
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            for (var i = 0; i < bubbles.length; i++)
              Padding(
                padding: EdgeInsets.only(top: i > 0 ? 6 : 0),
                child: Row(
                  mainAxisAlignment: bubbles[i].$1 == 'in' ? MainAxisAlignment.start : MainAxisAlignment.end,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    if (bubbles[i].$1 != 'in') const Spacer(),
                    Flexible(flex: 9, child: _bubble(bubbles[i].$1 == 'in', fill(bubbles[i].$2), bubbles[i].$3, dark)),
                    if (bubbles[i].$1 == 'in') const Spacer(),
                  ],
                ),
              ),
          ]),
        ),
      ]),
    );
  }

  Widget _bubble(bool inn, String text, String time, bool dark) {
    const r = Radius.circular(10), tip = Radius.circular(3);
    return Container(
      padding: const EdgeInsets.fromLTRB(10, 6, 10, 4),
      decoration: BoxDecoration(
        color: inn ? (dark ? const Color(0xFF202C33) : Colors.white) : (dark ? const Color(0xFF005C4B) : const Color(0xFFD9FDD3)),
        borderRadius: BorderRadiusDirectional.only(topStart: inn ? tip : r, topEnd: inn ? r : tip, bottomStart: r, bottomEnd: r),
        boxShadow: const [BoxShadow(color: Color(0x210B141A), offset: Offset(0, 1), blurRadius: .5)],
      ),
      child: IntrinsicWidth(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text.rich(TextSpan(children: _waSpans(text, dark ? const Color(0xFF53BDEB) : const Color(0xFF027EB5))),
              style: TextStyle(fontSize: 13, height: 1.7, color: dark ? const Color(0xFFE9EDEF) : const Color(0xFF111B21))),
          Text.rich(
            TextSpan(text: time, children: [if (!inn) const TextSpan(text: ' ✓✓', style: TextStyle(color: Color(0xFF53BDEB)))]),
            textAlign: TextAlign.end,
            style: TextStyle(fontSize: 10.5, color: dark ? const Color(0xFF8696A0) : const Color(0xFF667781)),
          ),
        ]),
      ),
    );
  }
}

/// WhatsApp's own marks: *bold*, _italic_ (a whole line), and links in blue (the web's waText)
List<InlineSpan> _waSpans(String t, Color link) {
  final out = <InlineSpan>[];
  var at = 0;
  for (final m in RegExp(r'\*([^*\n]+)\*|(^|\n)_([^_\n]+)_|(https?://[^\s]+)').allMatches(t)) {
    if (m.start > at) out.add(TextSpan(text: t.substring(at, m.start)));
    if (m.group(1) != null) {
      out.add(TextSpan(text: m.group(1), style: const TextStyle(fontWeight: FontWeight.w700)));
    } else if (m.group(3) != null) {
      if ((m.group(2) ?? '').isNotEmpty) out.add(TextSpan(text: m.group(2)));
      out.add(TextSpan(text: m.group(3), style: const TextStyle(fontStyle: FontStyle.italic)));
    } else {
      out.add(TextSpan(text: m.group(4), style: TextStyle(color: link)));
    }
    at = m.end;
  }
  if (at < t.length) out.add(TextSpan(text: t.substring(at)));
  return out;
}

// ------------------------------------------------------------------ the link's diagram, its needs, the comparison

/// one line of PfFlow: its name, what it carries, its state once linked ('' = not linked yet), and whether that state is a problem
typedef PfLane = (String name, String what, String state, bool warn);

/// the web's .eo-flow, top to bottom: the store, its lines to the assistant, the assistant, its line to the customer, the customer
class PfFlow extends StatelessWidget {
  final (String, String, String) store;
  final List<PfLane> lanes;
  final PfLane cust;
  const PfFlow({super.key, required this.store, required this.lanes, required this.cust});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    Widget node(String icon, String title, String sub, {bool me = false}) => Container(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 10),
          decoration: BoxDecoration(
            color: me ? s.brand.withValues(alpha: .08) : s.soft,
            borderRadius: BorderRadius.circular(14),
            border: Border.all(color: me ? s.brand.withValues(alpha: .35) : s.line),
          ),
          child: Row(children: [
            Text(icon, style: const TextStyle(fontSize: 20)),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 14, height: 1.4)),
                Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.4)),
              ]),
            ),
          ]),
        );
    Widget lane(PfLane l) {
      final c = l.$4 ? s.warn : l.$3.startsWith('✅') ? s.ok : l.$3.isEmpty ? s.brand.withValues(alpha: .5) : s.muted;
      return Padding(
        padding: const EdgeInsetsDirectional.only(start: 22),
        child: IntrinsicHeight(
          child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Container(width: 3, decoration: BoxDecoration(color: c, borderRadius: BorderRadius.circular(2))),
            const SizedBox(width: 12),
            Expanded(
              child: Padding(
                padding: const EdgeInsets.symmetric(vertical: 8),
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(l.$1, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13.5)),
                  Text(l.$2, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.45)),
                  if (l.$3.isNotEmpty)
                    Padding(padding: const EdgeInsets.only(top: 3), child: Text(l.$3, style: TextStyle(color: l.$4 ? s.warn : l.$3.startsWith('✅') ? s.ok : s.muted, fontSize: 12.5, fontWeight: FontWeight.w600, height: 1.45))),
                ]),
              ),
            ),
          ]),
        ),
      );
    }

    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      node(store.$1, store.$2, store.$3),
      for (final l in lanes) lane(l),
      node('🤖', 'المساعد', 'Sellybot', me: true),
      lane(cust),
      node('🙋', 'زبونك', 'بيسأل ويطلب ويأكد'),
    ]);
  }
}

/// the web's .eo-need: one thing the link needs, a tag (must have / comes by itself), what it is, what it gives, small lines under it
class PfNeedBox extends StatelessWidget {
  final String icon, title, sub, tag, text;
  final bool must;
  final List<String> gets, foot;
  const PfNeedBox({super.key, required this.icon, required this.title, required this.sub, required this.tag, required this.text, this.must = true, this.gets = const [], this.foot = const []});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(icon, style: const TextStyle(fontSize: 20)),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(title, style: const TextStyle(fontWeight: FontWeight.w700, height: 1.4)),
              Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.4)),
            ]),
          ),
          const SizedBox(width: 6),
          Pill(tag, color: must ? s.brand : s.ok),
        ]),
        const SizedBox(height: 8),
        Text(text, style: const TextStyle(fontSize: 13.5, height: 1.55)),
        for (final g in gets) Padding(padding: const EdgeInsets.only(top: 4), child: Text(g, style: const TextStyle(fontSize: 13, height: 1.5))),
        for (final f in foot) Padding(padding: const EdgeInsets.only(top: 6), child: Text(f, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5))),
      ]),
    );
  }
}

/// one row of the comparison: [icon, feature, the store system has it, its note, Shopify's note, the plan feature it needs ('' = none)]
