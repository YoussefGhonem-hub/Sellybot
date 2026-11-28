// /m/install «ضيفه لمتجرك», the web's data-panel="install" (renderCode, renderInstall, renderOriginSugg):
//   - the whole picture: where the assistant's data comes from and where it answers, each with its state and the way to it
//   - the chat link and the embed line (widget.js with data-store) with «انسخ» / «شارك»
//   - the platform's steps (Shopify / EasyOrders / another site / no site). Pasting the line into a theme is a computer job
//     (MERCHANT-PHASES §4): «الأسهل من الكمبيوتر»
//   - the store's domains (POST api/store.ashx {allowedOrigins}), with the ones known from the Shopify / EasyOrders link one tap away
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'common.dart';

class MInstallScreen extends StatefulWidget {
  const MInstallScreen({super.key});
  @override
  State<MInstallScreen> createState() => _MInstallScreenState();
}

class _MInstallScreenState extends State<MInstallScreen> {
  final origins = TextEditingController();
  late String plat;
  String msg = '';
  bool msgOk = false;

  Json get me => Me.I.value;

  @override
  void initState() {
    super.initState();
    plat = me.m('easyorders').b('connected') ? 'easyorders' : 'shopify';
    origins.text = me.s('allowedOrigins').split(',').where((x) => x.isNotEmpty).join(', ');
    origins.addListener(() => setState(() {}));
  }

  @override
  void dispose() {
    origins.dispose();
    super.dispose();
  }

  String get embed => '<script src="${siteBase}widget.js" data-store="${Me.I.slug}" defer></script>';

  static String _host(String u) {
    final h = u.trim().toLowerCase().replaceFirst(RegExp(r'^https?://'), '').split(RegExp(r'[/?#:]')).first;
    return RegExp(r'^[a-z0-9.-]+\.[a-z]{2,}$').hasMatch(h) ? h : '';
  }

  Future<void> _save() async {
    setState(() => msg = '');
    try {
      final r = asJson(await Api.I.post('store.ashx', {'allowedOrigins': origins.text}));
      if (r.has('slug')) {
        Me.I.set(r);
      } else {
        await Me.I.reload();
      }
      if (!mounted) return;
      origins.text = me.s('allowedOrigins').split(',').where((x) => x.isNotEmpty).join(', ');
      setState(() {
        msg = 'اتحفظ ✅';
        msgOk = true;
      });
    } catch (e) {
      if (mounted) {
        setState(() {
          msg = errText(e);
          msgOk = false;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final canSh = Me.I.can('shopify'), canEo = Me.I.can('easyorders');
    final plats = ['shopify', 'easyorders', 'site', 'link'];
    return SbPage(
      title: 'ضيفه لمتجرك',
      body: Items([
        Text('على Shopify أو EasyOrders أو أي موقع: كود واحد بتحطه مرة، والمساعد يرد على زباينك من الداتا اللي بتوصله بأكتر من طريقة.', style: TextStyle(color: s.muted, height: 1.55)),
        _hub(context, canSh, canEo),
        Panel(title: '🔗 لينك الشات', sub: 'صفحة شات كاملة باسم متجرك، من غير ما تركّب أي حاجة. حطه في البايو وفي إعلاناتك وابعته على الواتساب.', children: [
          CopyBox(chatLink(), share: true),
          Align(alignment: AlignmentDirectional.centerStart, child: TextButton(onPressed: () => openUrl(context, chatLink()), child: const Text('افتحه ↗'))),
        ]),
        Panel(title: 'متجرك على إيه؟', sub: 'اختار، وهنوريك الخطوات بالظبط.', children: [
          Seg<String>(
            values: plats,
            selected: plat,
            label: (v) => switch (v) { 'shopify' => 'Shopify', 'easyorders' => 'EasyOrders', 'site' => '🌐 موقع تاني', _ => '🔗 من غير موقع' },
            onPick: (v) => setState(() => plat = v),
          ),
          ..._platform(context),
        ]),
        if (plat != 'link') ...[
          Panel(title: '1. الكود بتاعك', sub: 'ده كود متجرك بالظبط، انسخه زي ما هو.', children: [
            CopyBox(embed, share: true),
            Text('💡 الجزء data-store="${Me.I.slug}" ده معرّف متجرك، ماتغيرهوش. انسخ الكود كله زي ما هو.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
          ]),
          _domains(context),
        ],
      ]),
    );
  }

  Widget _hub(BuildContext context, bool canSh, bool canEo) {
    final s = Sb.of(context);
    final sh = me.m('shopify'), eo = me.m('easyorders'), kn = me.m('knowledge');
    final shopOn = sh.s('domain').isNotEmpty || sh.b('full');
    final n = me.s('allowedOrigins').split(',').where((x) => x.isNotEmpty).length;
    Widget row(String icon, String title, String sub, bool live, String on, String off, VoidCallback? tap) => ListTile(
          contentPadding: EdgeInsets.zero,
          onTap: tap,
          leading: Text(icon, style: const TextStyle(fontSize: 22)),
          title: Text(title, style: const TextStyle(fontWeight: FontWeight.w600)),
          subtitle: Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5)),
          trailing: Pill(live ? on : off, color: live ? s.ok : s.muted),
        );
    return Expand(
      title: 'الصورة كاملة',
      sub: 'الداتا بتوصل للمساعد منين، وبيرد على زباينك فين',
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('📥 الداتا بتوصل للمساعد منين', style: TextStyle(color: s.muted, fontWeight: FontWeight.w600)),
        if (canSh) row('🛍️', 'Shopify', 'بلينك متجرك أو ربط كامل · المنتجات والسياسات والأوردرات', shopOn, '✓ مربوط', 'اربطه ←', () => goTo(context, '/m/shopify')),
        if (canEo) row('🟢', 'EasyOrders', 'بضغطة أو بـ API Key · المنتجات والأوردرات وتأكيدها', eo.b('connected'), '✓ مربوط', 'اربطه ←', () => goTo(context, '/m/easyorders')),
        row('📄', 'ملفاتك ونصوصك', 'PDF · Word · Excel · CSV، أو نص تكتبه', kn.i('items') > 0, '✓ فيه داتا', 'ضيف ←', () => goTo(context, '/m/data')),
        const Divider(),
        Text('📤 وبيرد على زباينك فين', style: TextStyle(color: s.muted, fontWeight: FontWeight.w600)),
        row('💬', 'فقاعة في متجرك', 'بالكود اللي تحت', n > 0, '✓ ${fmt(n)} دومين', '⏳ ضيف الكود', null),
        row('📲', 'واتساب متجرك', 'نفس المساعد على رقمك', me.m('orderConfirm').b('whatsapp'), '✓ مربوط', 'اربطه ←', () => goTo(context, '/m/wa')),
        row('🔗', 'لينك الشات', 'للبايو والإعلانات والواتساب', true, 'انسخ', 'انسخ', () => copyText(context, chatLink(), 'اتنسخ لينك الشات ✅')),
      ]),
    );
  }

  List<Widget> _platform(BuildContext context) {
    final s = Sb.of(context);
    final List<(String, String)> steps;
    String? tip;
    switch (plat) {
      case 'shopify':
        steps = const [
          ('افتح لوحة Shopify', 'من Online Store (المتجر الإلكتروني) ← Themes (القوالب).'),
          ('افتح تعديل الكود', 'جنب القالب الحالي دوس على … ← Edit code.'),
          ('افتح ملف theme.liquid', 'من قسم layout على الشمال ← theme.liquid.'),
          ('الصق الكود', 'دوّر على </body> والصق الكود في السطر اللي قبله على طول.'),
          ('احفظ', 'دوس Save فوق على اليمين.'),
          ('ضيف دومين متجرك هنا', 'في خانة الدومينات تحت، عشان الشات يقبل يشتغل على موقعك.'),
          ('اقفل شات Shopify لو شغال', 'لو مفعّل Shopify Inbox هيظهر شاتين: من Online Store ← Themes ← Customize افتح App embeds واقفل Shopify Inbox ← Save.'),
          ('جرّب', 'افتح متجرك، هتلاقي الفقاعة في الركن. ممكن تاخد دقيقة لحد ما تظهر.'),
        ];
      case 'easyorders':
        steps = const [
          ('افتح «إضافة كود مخصص»', 'من لوحة EasyOrders افتح صفحة Add Custom Code (إضافة كود للهيدر).'),
          ('الصق الكود', 'الصقه في المربع زي ما هو. هو أصلًا جوه <script>، فمش محتاج تزود حاجة.'),
          ('احفظ', 'دوس Save.'),
          ('ضيف دومين متجرك هنا', 'لينك متجرك على EasyOrders، في خانة الدومينات، عشان الشات يقبل يشتغل عليه.'),
          ('جرّب', 'افتح متجرك، هتلاقي الفقاعة في الركن. ممكن تاخد دقيقة لحد ما تظهر.'),
        ];
        tip = 'الكود بيحط الشات بس: عشان المساعد يعرف منتجاتك وأوردراتك ويأكد الطلبات على واتساب، اربط داتا EasyOrders من صفحة الداتا، بضغطة واحدة.';
      case 'site':
        steps = const [
          ('افتح مكان الأكواد المخصصة', 'في WordPress استخدم إضافة زي WPCode. وفي أي منصة تانية دوّر في الإعدادات على Custom Code أو «أكواد مخصصة».'),
          ('الصق الكود', 'قبل </body>، أو في الهيدر لو ده المتاح. الاتنين شغالين.'),
          ('احفظ وضيف الدومين', 'ضيف دومين موقعك في خانة الدومينات.'),
          ('جرّب', 'افتح موقعك، هتلاقي الفقاعة في الركن.'),
        ];
        tip = '📄 الداتا من ملفاتك: ارفع كتالوج المنتجات والأسعار والشحن (PDF أو Excel أو Word) من صفحة الداتا، والمساعد يرد منه.';
      default:
        steps = const [
          ('حطه في البايو', 'انستجرام وتيك توك وفيسبوك: الزبون يدوس ويسأل على طول.'),
          ('ابعته على الواتساب', 'في الرد السريع أو رسالة الترحيب في واتساب بيزنس.'),
          ('حطه في إعلاناتك', 'زرار «اسألنا» يفتح الشات، بدل ما الزبون يستنى رد.'),
        ];
        tip = '💡 عايز المساعد يرد على الواتساب نفسه؟ اربط رقمك من صفحة الواتساب، ويرد على زباينك هناك من غير لينك.';
    }
    return [
      Text(plat == 'link' ? 'شارك لينك الشات اللي فوق:' : '2. حطه في ${plat == 'shopify' ? 'Shopify' : plat == 'easyorders' ? 'EasyOrders' : 'موقعك'}', style: const TextStyle(fontWeight: FontWeight.w700)),
      Steps(steps),
      if (tip != null) Note(tip, color: s.info),
      if (plat != 'link') fromComputer(context, 'لزق الكود في ثيم المتجر أو الموقع أسهل من الكمبيوتر. ابعت لنفسك اللينك وكمّل من هناك، أو انسخ الكود من هنا.'),
    ];
  }

  Widget _domains(BuildContext context) {
    final s = Sb.of(context);
    final n = me.s('allowedOrigins').split(',').where((x) => x.isNotEmpty).length;
    final have = origins.text.split(RegExp(r'[\s,]+')).map(_host).toSet();
    final sh = me.m('shopify'), eo = me.m('easyorders');
    final want = <String>{};
    for (final u in [sh.s('domain'), sh.s('shop'), eo.s('url')]) {
      final h = _host(u);
      if (h.isNotEmpty && !have.contains(h)) want.add(h);
    }
    final ph = plat == 'easyorders' ? 'my-shop.myeasyorders.com, www.mystore.com' : plat == 'site' ? 'mystore.com, www.mystore.com' : 'my-shop.myshopify.com, www.mystore.com';
    final hint = plat == 'easyorders'
        ? 'حط لينك متجرك على EasyOrders (اللي آخره .myeasyorders.com) وكمان دومينك الخاص لو مربوط. افصل بينهم بفاصلة.'
        : plat == 'site'
            ? 'حط دومين موقعك، ولو بيفتح بـ www ومن غيرها حط الاتنين. افصل بينهم بفاصلة.'
            : 'حط دومين Shopify بتاعك (اللي آخره .myshopify.com) وكمان دومينك الخاص لو عندك. افصل بينهم بفاصلة.';
    return Panel(title: '3. دومينات متجرك', sub: 'الشات مش هيشتغل غير على المواقع اللي هنا (عشان محدش ياخد الكود ويستخدمه على حسابك).', children: [
      Align(
        alignment: AlignmentDirectional.centerStart,
        child: n > 0 ? Pill('✅ مضاف ${fmt(n)} دومين', color: s.ok) : Pill('⚠️ لسه مفيش دومين، الفقاعة مش هترد على موقعك لحد ما تضيفه', color: s.warn),
      ),
      Field(origins, 'الدومينات', hint: ph, multiline: true, dir: TextDirection.ltr, keyboard: TextInputType.url, helper: hint),
      if (want.isNotEmpty) ...[
        Text('عرفناهم من ربط متجرك، دوس عشان تضيفه:', style: TextStyle(color: s.muted, fontSize: 13)),
        Wrap(spacing: 8, runSpacing: 8, children: [
          for (final x in want)
            ActionChip(
              label: Text('+ $x', textDirection: TextDirection.ltr),
              onPressed: () {
                final v = origins.text.trim().replaceFirst(RegExp(r'[,\s]+$'), '');
                origins.text = v.isEmpty ? x : '$v, $x';
                _save();
              },
            ),
        ]),
      ],
      if (msg.isNotEmpty) Msg(msg, ok: msgOk),
      BusyButton('حفظ الدومينات', onPressed: _save),
    ]);
  }
}
