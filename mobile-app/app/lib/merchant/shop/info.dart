// /m/shop-info: «البيانات» (app.js V.info): the name, the link and the kind of store; contact and social pages; the seller's data the law
// asks for; «مساعد المتجر» (settings.bot.on: the chat bubble on the store's pages, ShopFront chat.on); ordering; «التذكير والملخص اليومي» (desk.js V.feat: alerts.daily / dailyWa / remind / remindWa / delivered); the days to
// return; the vacation. «احفظ» = POST {a:"info", name, nameEn, slug, biz} then {a:"settings", settings}
// (ShopLook.CleanSettings merges each part with what the store had). A live store's new name or link waits for the admin.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';

class InfoScreen extends StatelessWidget {
  const InfoScreen({super.key});
  @override
  Widget build(BuildContext context) => StateView(fresh: true, title: 'بيانات المتجر', builder: (context, st) => _InfoForm(st: st));
}

class _InfoForm extends StatefulWidget {
  final Json st;
  const _InfoForm({required this.st});
  @override
  State<_InfoForm> createState() => _InfoFormState();
}

class _InfoFormState extends State<_InfoForm> {
  bool dirty = false;
  bool domOn = false;
  late Json st = widget.st;
  late Json set = st.m('settings');
  late final name = TextEditingController(text: st.s('pendName').isNotEmpty ? st.s('pendName') : st.s('name'));
  late final nameEn = TextEditingController(text: st.s('nameEn'));
  late final slug = TextEditingController(text: st.s('pendSlug').isNotEmpty ? st.s('pendSlug') : st.s('slug'));
  late String biz = st.s('biz');
  late final c = {for (final k in ['phone', 'wa', 'email', 'hours', 'address']) k: TextEditingController(text: set.m('contact').s(k))};
  late final so = {for (final k in ['fb', 'ig', 'tt', 'yt', 'th']) k: TextEditingController(text: set.m('social').s(k))};
  late final lg = {for (final k in ['seller', 'phone', 'address', 'reg', 'tax']) k: TextEditingController(text: set.m('legal').s(k))};
  late final min = TextEditingController(text: numText(set.m('order').n('min'), blankZero: true));
  late final maxQty = TextEditingController(text: numText(set.m('order').i('maxQty', 20) == 0 ? 20 : set.m('order').i('maxQty', 20)));
  late final returnsDays = TextEditingController(text: numText(set.i('returnsDays', 14) == 0 ? 14 : set.i('returnsDays', 14)));
  late final order = {for (final k in ['phone2', 'area', 'waBtn', 'confirm', 'invoice']) k: set.m('order')[k] != false};
  late bool alertWa = set.m('alerts')['wa'] != false;
  // «مساعد المتجر يظهر في المتجر»: on unless turned off
  late bool botOn = set.m('bot')['on'] != false;
  // «التذكير والملخص اليومي» (desk.js V.feat, ShopVisits.cs): on unless turned off
  late final remind = {for (final k in ['daily', 'dailyWa', 'remind', 'remindWa', 'delivered']) k: set.m('alerts')[k] != false};
  late bool vacOn = set.m('vacation').b('on');
  late String vacUntil = set.m('vacation').s('until');
  late final vacMsg = twoOf(set.m('vacation')['msg']);

  @override
  void initState() {
    super.initState();
    shopGet('dom').then((d) {
      if (mounted && d.b('on')) setState(() => domOn = true);
    }).catchError((Object _) {});
  }

  void mark() {
    if (!dirty) setState(() => dirty = true);
  }

  Future<void> save() async {
    await shopPost('info', {'name': name.text.trim(), 'nameEn': nameEn.text.trim(), 'slug': slug.text.trim().toLowerCase(), 'biz': biz});
    await shopPost('settings', {
      'settings': {
        'contact': {for (final e in c.entries) e.key: e.value.text.trim()},
        'social': {for (final e in so.entries) e.key: e.value.text.trim()},
        'legal': {for (final e in lg.entries) e.key: e.value.text.trim()},
        'order': {'min': numOf(min), 'maxQty': numOf(maxQty), ...order},
        'alerts': {'wa': alertWa, ...remind},
        'bot': {'on': botOn},
        'returnsDays': numOf(returnsDays),
        'vacation': {'on': vacOn, 'until': vacUntil, 'msg': twoText(vacMsg)},
      },
    });
    if (!mounted) return;
    setState(() => dirty = false);
    toast(context, 'اتحفظ ✅');
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final live = st.s('status') == 'live';
    final linked = st.m('wa').b('linked');
    final bizzes = st.ss('bizzes').isEmpty ? bizInfo.keys.toList() : st.ss('bizzes');
    Widget f(TextEditingController ctl, String label, {String? hint, String? helper, bool ltr = false, TextInputType? kb, int? max}) =>
        Field(ctl, label, hint: hint, helper: helper, dir: ltr ? TextDirection.ltr : null, keyboard: kb, maxLength: max, onChanged: (_) => mark());
    return LeaveGuard(
      dirty: dirty,
      child: SbPage(
        title: 'بيانات المتجر',
        fab: dirty ? SaveFab(onSave: save) : null,
        body: Items([
          FormCard(
            title: 'اسم المتجر ولينكه',
            sub: live ? 'متجرك شغال، فتغيير الاسم أو اللينك بيتراجع من الإدارة الأول. اللينك القديم بيفضل يوصّل للجديد.' : 'اختار اسم سهل يتكتب ويتقال.',
            children: [
              if (st.s('reviewNote').isNotEmpty && live) Note('الإدارة مارضيتش بالتغيير اللي طلبته\n${st.s('reviewNote')}', color: s.err, icon: '📝'),
              f(name, 'اسم المتجر', max: 60),
              f(nameEn, 'الاسم بالإنجليزي', ltr: true, max: 60),
              TextField(
                controller: slug,
                textDirection: TextDirection.ltr,
                maxLength: 30,
                autocorrect: false,
                keyboardType: TextInputType.url,
                onChanged: (_) => mark(),
                decoration: InputDecoration(labelText: 'لينك المتجر', suffixText: '.${st.s('domain')}'),
              ),
              Pick<String>(label: 'النشاط', value: biz, items: [for (final k in bizzes) (k, bizInfo[k]?.$2 ?? k)], onChanged: (v) => setState(() {
                    biz = v;
                    dirty = true;
                  })),
              if (domOn)
                CardBox(
                  color: s.soft,
                  onTap: () => context.push('/m/shop-domain'),
                  child: const Row(children: [
                    Text('🌐', style: TextStyle(fontSize: 18)),
                    SizedBox(width: 10),
                    Expanded(child: Text('دومين خاص بيك', style: TextStyle(fontWeight: FontWeight.w600))),
                    Icon(Icons.chevron_left_rounded),
                  ]),
                ),
            ],
          ),
          FormCard(title: 'التواصل', children: [
            f(c['phone']!, 'رقم الموبايل', hint: '01xxxxxxxxx', ltr: true, kb: TextInputType.phone),
            f(c['wa']!, 'رقم الواتساب', hint: '01xxxxxxxxx', ltr: true, kb: TextInputType.phone),
            f(c['email']!, 'الإيميل', ltr: true, kb: TextInputType.emailAddress, max: 100),
            f(c['hours']!, 'مواعيد الشغل', hint: 'من 10 الصبح لـ 10 بالليل', max: 100),
            f(c['address']!, 'العنوان', max: 200),
            const SubHead('صفحات السوشيال'),
            f(so['fb']!, 'فيسبوك', hint: 'facebook.com/...', ltr: true),
            f(so['ig']!, 'إنستجرام', hint: '@...', ltr: true),
            f(so['tt']!, 'تيك توك', hint: '@...', ltr: true),
            f(so['yt']!, 'يوتيوب', ltr: true),
            f(so['th']!, 'ثريدز', hint: '@...', ltr: true),
          ]),
          FormCard(title: 'بيانات البايع', sub: 'القانون بيطلب إن الزبون يعرف بيشتري من مين. بتظهر في آخر صفحة المتجر.', children: [
            f(lg['seller']!, 'اسم البايع أو الشركة (مطلوب)', max: 120),
            f(lg['phone']!, 'رقم البايع (مطلوب)', ltr: true, kb: TextInputType.phone),
            f(lg['address']!, 'عنوان البايع (مطلوب)', max: 200),
            f(lg['reg']!, 'رقم السجل التجاري', helper: 'لو عندك', ltr: true, max: 40),
            f(lg['tax']!, 'الرقم الضريبي', helper: 'لو عندك', ltr: true, max: 40),
          ]),
          FormCard(title: 'مساعد المتجر', children: [
            SwitchRow(
                title: 'المساعد يظهر في المتجر',
                sub: 'فقاعة الشات اللي بترد على زباينك في صفحات المتجر. لو قفلته بتختفي هي وأزرار «اسأل المساعد» من كل الصفحات خلال دقيقة، والواتساب ومسنجر مابيتأثروش.',
                value: botOn,
                onChanged: (v) => setState(() {
                      botOn = v;
                      dirty = true;
                    })),
            // hidden by itself while the account is locked (ShopOwner botLock: the trial ended, the plan wasn't renewed), back with the plan
            if (botOn && st.s('botLock').isNotEmpty)
              Note('المساعد مختفي من متجرك دلوقتي\n${const {'trial': 'الفترة المجانية خلصت', 'plan': 'معاد تجديد باقتك عدّى', 'none': 'مفيش باقة شغالة'}[st.s('botLock')] ?? 'حسابك مقفول'}، فالشات وأزرار «اسأل المساعد» اختفوا لوحدهم من صفحات المتجر عشان الزبون مايلاقيش شات مش بيرد. أول ما اشتراكك يتفعّل بيرجعوا لوحدهم.',
                  color: s.warn, icon: '🙈')
            // or the bot can't answer now (botCan: its messages used up) and the bubble is still on
            else if (st['botCan'] == false && botOn)
              Note('البوت مش بيرد على الزباين دلوقتي\nرسايل البوت خلصت. الزبون اللي يكتبله في المتجر هيلاقيه بيقول «مش متاح»، فاقفله لحد ما يرجع يرد.',
                  color: s.warn, icon: '⚠️'),
          ]),
          FormCard(title: 'إعدادات الطلبات', children: [
            NumField(min, 'أقل قيمة للطلب', suffix: 'ج', helper: 'فاضي = مفيش حد أدنى', onChanged: (_) => mark()),
            NumField(maxQty, 'أقصى كمية من المنتج في الطلب', onChanged: (_) => mark()),
            Column(children: [
              _sw('phone2', 'اسأل عن رقم تاني', 'رقم احتياطي للمندوب، مش إجباري'),
              _sw('area', 'اسأل عن المنطقة أو الشارع الرئيسي', 'العلامة المميزة بتتسأل دايمًا، ومش إجبارية'),
              _sw('waBtn', 'زرار «كمّل على واتساب»', 'للزبون اللي بيحب يطلب على واتساب'),
              _sw('confirm', 'رسالة تأكيد على واتساب', linked ? 'الزبون بيرد 1 يأكد أو 2 يلغي، والأوردر بيتغيّر لوحده' : 'محتاجة رقم واتساب مربوط من «ربط بحساباتك»'),
              _sw('invoice', 'ابعت للزبون فاتورته بعد ما يأكد', 'لينك لصفحة الفاتورة في رد «اتأكد»: يطبعها أو ينزّلها صورة أو PDF'),
              SwitchRow(title: 'ابعتلي رسالة واتساب مع كل أوردر', value: alertWa, onChanged: (v) => setState(() {
                    alertWa = v;
                    dirty = true;
                  })),
            ]),
          ]),
          FormCard(title: 'التذكير والملخص اليومي', sub: 'بيوصلوك في 🔔 لوحة التحكم وتطبيق Sellybot، وعلى الواتساب من رقم متجرك لو سايبه شغال.', children: [
            Column(children: [
              _rm('daily', 'ملخص آخر اليوم، الساعة 10 بالليل', 'كام زائر وكام أوردر، الأكتر مشاهدة، الزوار جم منين، واللي مستنيك'),
              _rm('dailyWa', 'ابعتهولي على الواتساب كمان${linked ? '' : ' (محتاجة رقم واتساب مربوط)'}'),
              _rm('remind', 'فكّرني بالأوردرات اللي مستنية، الساعة 11 الصبح', 'مستنية تأكيدك، أو متأكدة ولسه متشحنتش، أو الزبون اختار يستلمها النهارده. مابيجيش لو مفيش حاجة مستنية.'),
              _rm('remindWa', 'ابعتهولي على الواتساب كمان${linked ? '' : ' (محتاجة رقم واتساب مربوط)'}'),
              _rm('delivered', 'لما شركة الشحن تسلّم أوردر للزبون', 'إشعار بس، من غير واتساب'),
            ]),
          ]),
          FormCard(title: 'الاسترجاع', children: [
            NumField(returnsDays, 'الزبون يقدر يرجّع خلال كام يوم', helper: 'القانون: 14 يوم على الأقل', onChanged: (_) => mark()),
          ]),
          FormCard(title: 'إجازة', children: [
            SwitchRow(title: 'المتجر في إجازة', sub: 'الزبون بيشوف المنتجات ومايقدرش يطلب', value: vacOn, onChanged: (v) => setState(() {
                  vacOn = v;
                  dirty = true;
                })),
            InkWell(
              onTap: () async {
                final d = await pickDay(context, vacUntil, first: DateTime.now().subtract(const Duration(days: 1)));
                if (d != null) {
                  setState(() {
                    vacUntil = d;
                    dirty = true;
                  });
                }
              },
              child: InputDecorator(
                decoration: InputDecoration(
                  labelText: 'لحد يوم',
                  suffixIcon: vacUntil.isEmpty
                      ? const Icon(Icons.event_rounded)
                      : IconButton(
                          icon: const Icon(Icons.close_rounded),
                          onPressed: () => setState(() {
                                vacUntil = '';
                                dirty = true;
                              })),
                ),
                child: Text(vacUntil.isEmpty ? '—' : dayWords(vacUntil)),
              ),
            ),
            Two(vacMsg, 'رسالة للزباين', hint: 'راجعين يوم السبت', maxLength: 200, onChanged: (_) => mark()),
          ]),
        ]),
      ),
    );
  }

  Widget _rm(String k, String t, [String? sub]) => SwitchRow(
      title: t,
      sub: sub,
      value: remind[k]!,
      onChanged: (v) => setState(() {
            remind[k] = v;
            dirty = true;
          }));

  Widget _sw(String k, String t, String sub) => SwitchRow(
      title: t,
      sub: sub,
      value: order[k]!,
      onChanged: (v) => setState(() {
            order[k] = v;
            dirty = true;
          }));
}
