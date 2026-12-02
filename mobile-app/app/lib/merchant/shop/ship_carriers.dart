// The shipping companies' own screens (ship.js): linking (ship-link: Bosta / ShipBlu one key, J&T 4 fields, Aramex 6), the settings
// (ship-set), asking for the courier (ship-pickup) and picking one of the company's areas (GET ?a=ship-areas {c, gov, q}).
// Each answers the shipping tab again (Carriers.Tab) by popping it; the shipping screen draws it.
import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'common.dart';

/// what linking does and what it needs (only what the companies' own pages say)
const carrierAbout = {
  'bosta': ['بتبعت الأوردر من هنا، وتطبع بوليصة بوسطة، وتطلب مندوب ييجي ياخد الشحنات، والحالة بتتحدّث لوحدها.', 'محتاج: مفتاح API من حسابك على بوسطة (Settings ثم API Integration).'],
  'shipblu': ['بتبعت الأوردر من هنا، وتطبع البوليصة، وتطلب مندوب الاستلام، والحالة بتتحدّث لوحدها كل ساعة.', 'محتاج: مفتاح من حسابك على ShipBlu (Integrations).'],
  'jt': ['بتبعت الأوردر من هنا وتطبع البوليصة، ومندوب J&T بييجي في الميعاد اللي تحدده، والحالة بتتحدّث لوحدها.', 'محتاج: apiAccount و privateKey من J&T Open Platform بعد اعتمادهم بسجلك التجاري، وكود العميل والباسورد من فرع J&T.'],
  'aramex': ['بتبعت الأوردر من هنا، وتطبع البوليصة، وتطلب مندوب الاستلام، والحالة بتتحدّث لوحدها كل ساعة.', 'محتاج: يوزر API من مندوب أرامكس: اسم المستخدم والباسورد ورقم الحساب والـ PIN وكود الفرع وكود الدولة.'],
};

const carrierWhy = '🔒 بنطلبها عشان نبعت الأوردرات لحسابك إنت. الشركة بتحصّل من الزبون وتحوّلك فلوسك على طول، ومش بتعدّي على Sellybot، والأسعار والتحصيل حسب اتفاقك معاهم. بتتحفظ متشفّرة ومابتظهرش تاني لحد ولا لينا، ولما تفصل الشركة بتتمسح.';

const jtSteps = '1. افتح J&T Open Platform بحسابك، وادخل على إعدادات الربط (API).\n'
    '2. في مكان عنوان إشعارات التتبع (Logistics track return)، الصق العنوان ده واحفظ.\n'
    '3. أول ما J&T تبعت أول تحديث، هتلاقي هنا «التحديثات بتوصل لحظتها». لحد ساعتها بنسألهم إحنا كل ساعتين.\n'
    'لو مش لاقي المكان، ابعت العنوان لمسؤول الربط في J&T.';

const _linkSteps = {
  'bosta': [
    'افتح حسابك على بوسطة: Settings ثم API Integration، ودوس Request OTP واكتب الكود اللي جالك على موبايلك.',
    'دوس Create API key. اختار Full access لو عايز تلغي الشحنات من هنا، أو Read/Write وتلغيها من حسابك.',
    'المفتاح بيظهر مرة واحدة بس. انسخه والصقه هنا.',
  ],
  'shipblu': ['افتح حسابك على ShipBlu، وادخل Integrations.', 'دوس علامة + فوق على اليمين، هيطلع المفتاح.', 'انسخه والصقه هنا.'],
  'jt': [
    'سجّل على J&T Open Platform (open.jtjms-eg.com) واختار English من فوق.',
    'قدّم الاعتماد (Certification) بسجلك التجاري إنت. من غير سجل تجاري J&T مابتدّيش المفاتيح: اربط شركة تانية، أو وصّل بنفسك.',
    'بعد الاعتماد افتح Personal center وانسخ apiAccount و privateKey.',
    'قبل ما تربط، J&T لازم تفتحلك الواجهات: من Open Platform اطلب الواجهات دي وجرّب كل واحدة 3 مرات في الـ sandbox: getLocation، checkCusPwd، addOrder، printOrder، cancelOrder، logistics/trace، getOrders، وإشعار التتبع (物流轨迹回传) بعنوان الإشعارات اللي هيظهرلك هنا بعد الربط. بعدين دوس «发布上线» واستنى موافقتهم (يوم أو اتنين).',
    'من فرع J&T بتاعك خد كود العميل والباسورد، واتأكد إن التحصيل عند الاستلام متفعّل على حسابك.',
    'اكتبهم هنا. بعد الربط هيظهرلك عنوان إشعارات تسجّله في حسابك عندهم.',
  ],
  'aramex': [
    'كلّم مندوب أرامكس واطلب يوزر API للربط، منفصل عن يوزر دخولك العادي.',
    'هيدّيك 6 حاجات: اسم المستخدم، الباسورد، رقم الحساب، الـ PIN، كود الفرع (زي CAI)، كود الدولة (EG).',
    'اتأكد منه إن التحصيل عند الاستلام متفعّل على حسابك.',
    'اكتبهم هنا.',
  ],
};

Widget _numbered(List<String> l) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (var i = 0; i < l.length; i++) Padding(padding: const EdgeInsets.only(bottom: 6), child: Text('${i + 1}. ${l[i]}', style: const TextStyle(height: 1.6, fontSize: 14))),
    ]);

/// a company's POST: the answer is its tab ({list, look, ok})
/// api: shop.ashx («متجري»), or ship-out.ashx (the Shopify / EasyOrders pages: ../channels/ship_out.dart)
Future<Json> carrierPost(String a, Json body, {String api = 'shop.ashx'}) async => asJson(await Api.I.post(api, {'a': a, ...body}));

// ---------------------------------------------------------------- «ربط …» (ship-link)

class CarrierLinkScreen extends StatefulWidget {
  final Json k;
  final String api;
  const CarrierLinkScreen({super.key, required this.k, this.api = 'shop.ashx'});
  @override
  State<CarrierLinkScreen> createState() => _CarrierLinkScreenState();
}

class _CarrierLinkScreenState extends State<CarrierLinkScreen> {
  late final id = widget.k.s('id');
  final f = <String, TextEditingController>{};
  TextEditingController c(String k, [String v = '']) => f.putIfAbsent(k, () => TextEditingController(text: v));

  @override
  void dispose() {
    for (final x in f.values) {
      x.dispose();
    }
    super.dispose();
  }

  Widget field(String k, String label, {bool secret = false, String? hint, String? helper, int? max, String v = '', bool num = false}) => Field(c(k, v), label,
      obscure: secret, hint: hint, helper: helper, maxLength: max, dir: TextDirection.ltr, keyboard: num ? TextInputType.number : TextInputType.visiblePassword);

  List<Widget> form() {
    final k = widget.k, x = k.m('x');
    if (id == 'jt') {
      final keep = k.b('linked') && x.b('own'), opt = !keep && x.b('opt');
      return [
        field('acc', 'apiAccount${opt ? ' (اختياري)' : ''}', max: 40, num: true, hint: keep ? 'محفوظ ••••${x.s('keys')}' : null, helper: keep ? 'سيبه فاضي لو مش هتغيّره.' : null),
        field('pk', 'privateKey${opt ? ' (اختياري)' : ''}', secret: true, max: 200, hint: keep ? 'محفوظ' : null),
        field('code', 'كود العميل', max: 30, v: k.s('code')),
        field('key', 'الباسورد', secret: true, max: 100),
      ];
    }
    if (id == 'aramex') {
      return [
        field('u', 'اسم المستخدم (UserName)', max: 80),
        field('key', 'الباسورد (Password)', secret: true, max: 60),
        field('acc', 'رقم الحساب (AccountNumber)', max: 20, num: true),
        field('pin', 'الـ PIN (AccountPin)', secret: true, max: 12),
        field('ent', 'كود الفرع (AccountEntity)', max: 3, hint: 'CAI'),
        field('cc', 'كود الدولة (AccountCountryCode)', max: 2, v: 'EG'),
      ];
    }
    return [field('key', 'المفتاح', secret: true, max: 600)];
  }

  @override
  Widget build(BuildContext context) => SbPage(
        title: 'ربط ${widget.k.s('name')}',
        body: Items([
          CardBox(child: _numbered(_linkSteps[id] ?? const [])),
          ...form(),
          const Hint('🔒 بيتحفظوا متشفّرين، ومابيظهروش تاني لأي حد ولا لينا، ولما تفصل الشركة بيتمسحوا.'),
          BusyButton('اربط', expand: true, onPressed: () async {
            final t = await carrierPost('ship-link', {'c': id, for (final e in f.entries) e.key: e.value.text.trim()}, api: widget.api);
            if (!mounted) return;
            toast(this.context, 'اتربطت ✅');
            Navigator.pop(this.context, t);
          }),
        ]),
      );
}

// ---------------------------------------------------------------- «إعدادات …» (ship-set)

const _size = {
  'bosta': [('SMALL', 'صغير'), ('MEDIUM', 'وسط'), ('LARGE', 'كبير'), ('Light Bulky', 'Light Bulky (حجم كبير خفيف)'), ('Heavy Bulky', 'Heavy Bulky (حجم كبير تقيل)')],
  'shipblu': [('1', 'صغير'), ('2', 'وسط'), ('3', 'كبير'), ('4', 'كبير جدًا')],
};
const _goods = [('ITN16', 'حاجات تانية'), ('ITN1', 'هدوم'), ('ITN6', 'استخدام يومي'), ('ITN5', 'أجهزة وإلكترونيات'), ('ITN3', 'أكل'), ('ITN7', 'قابل للكسر'), ('ITN8', 'أدوات وعدد'), ('ITN9', 'أدوات مكتبية'), ('ITN10', 'أثاث'), ('ITN13', 'هاند ميد'), ('ITN15', 'كتب'), ('ITN2', 'أوراق')];
const _ptype = [('ONP', 'طرود، اليوم اللي بعده (ONP)'), ('CDS', 'تجارة إلكترونية (CDS)'), ('SMP', 'طرود في نفس اليوم (SMP)')];
List<(int, String)> get _hours => [for (var i = 0; i < 24; i++) (i, '${i % 12 == 0 ? 12 : i % 12} ${i < 12 ? 'ص' : 'م'}')];

class CarrierSetScreen extends StatefulWidget {
  final Json k;
  const CarrierSetScreen({super.key, required this.k});
  @override
  State<CarrierSetScreen> createState() => _CarrierSetScreenState();
}

class _CarrierSetScreenState extends State<CarrierSetScreen> {
  late final k = widget.k;
  late final id = k.s('id');
  late final s = Map<String, dynamic>.of(k.m('set'));
  late String sa = s.s('sa'), sl = k.s('sender');
  late final sn = TextEditingController(text: s.s('sn'));
  late final sp = TextEditingController(text: s.s('sp').replaceFirst(RegExp(r'^20'), '0'));
  late final ss = TextEditingController(text: s.s('ss'));
  late final weight = TextEditingController(text: numText(s.n('weight') == 0 ? 1 : s.n('weight')));
  late final email = TextEditingController(text: s.s('email'));
  late final note = TextEditingController(text: s.s('note'));
  late int from = s['from'] == null ? 10 : s.i('from'), to = s['to'] == null ? 18 : s.i('to');
  bool dirty = false;

  void mark() {
    if (!dirty) setState(() => dirty = true);
  }

  void put(String key, dynamic v) => setState(() {
        s[key] = v;
        dirty = true;
      });

  Future<void> save() async {
    final t = await carrierPost('ship-set', {
      'c': id,
      'set': {
        ...s,
        'sn': sn.text.trim(),
        'sp': latinDigits(sp.text.trim()),
        'ss': ss.text.trim(),
        'weight': numOf(weight),
        'email': email.text.trim(),
        'note': note.text.trim(),
        'sa': sa,
        'from': from,
        'to': to,
      },
    });
    if (!mounted) return;
    dirty = false;
    toast(context, 'اتحفظ ✅');
    Navigator.pop(context, t);
  }

  @override
  Widget build(BuildContext context) {
    final places = k.ls('places');
    final size = _size[id];
    final pickupFrom = id == 'jt' || id == 'aramex';
    final c = Sb.of(context);
    return LeaveGuard(
      dirty: dirty,
      child: SbPage(
        title: 'إعدادات ${k.s('name')}',
        body: Items([
          if (pickupFrom)
            FormCard(title: 'عنوان الاستلام منك', children: [
              Field(sn, 'الاسم (مطلوب)', maxLength: 50, onChanged: (_) => mark()),
              Field(sp, 'الموبايل (مطلوب)', dir: TextDirection.ltr, keyboard: TextInputType.phone, onChanged: (_) => mark()),
              InkWell(
                onTap: () async {
                  final x = await openPage<Json>(context, AreaPicker(c: id, gov: 0, title: 'منطقة الاستلام منك'));
                  if (x != null) {
                    setState(() {
                      sa = x.s('k');
                      sl = x.s('t');
                      dirty = true;
                    });
                  }
                },
                child: InputDecorator(
                  decoration: InputDecoration(labelText: '${id == 'aramex' ? 'المدينة' : 'المنطقة'} (مطلوب)', suffixIcon: const Icon(Icons.search_rounded)),
                  child: Text(sl.isEmpty ? 'لسه ماخترتش' : sl),
                ),
              ),
              Field(ss, 'الشارع والعمارة (مطلوب)', maxLength: 150, onChanged: (_) => mark()),
              Row(children: [
                Expanded(child: Pick<int>(label: 'المندوب ييجي من', value: from, items: _hours, onChanged: (v) => setState(() {
                      from = v;
                      dirty = true;
                    }))),
                const SizedBox(width: 10),
                Expanded(child: Pick<int>(label: 'لحد', value: to, items: _hours, onChanged: (v) => setState(() {
                      to = v;
                      dirty = true;
                    }))),
              ]),
              if (id == 'jt')
                Pick<String>(label: 'نوع المنتجات', value: s.s('goods', 'ITN16').ifBlank('ITN16'), items: _goods, onChanged: (v) => put('goods', v))
              else
                Pick<String>(label: 'الخدمة على حسابك', value: s.s('pt', 'ONP').ifBlank('ONP'), items: _ptype, helper: 'اسأل مندوب أرامكس لو مش متأكد.', onChanged: (v) => put('pt', v)),
              NumField(weight, 'وزن الشحنة', suffix: 'كجم', decimal: true, helper: 'لو المنتج مالوش وزن في الكتالوج', onChanged: (_) => mark()),
            ]),
          if (id == 'bosta' && places.isNotEmpty)
            Pick<String>(
              label: 'عنوان الاستلام منك',
              value: s.s('place').isNotEmpty ? s.s('place') : (places.where((x) => x.b('def')).firstOrNull ?? places.first).s('id'),
              items: [for (final x in places) (x.s('id'), '${x.s('n')}${x.s('ad').isNotEmpty ? ' · ${x.s('ad')}' : ''}')],
              onChanged: (v) => put('place', v),
            )
          else if (id == 'bosta')
            Text('مالقيناش عنوان استلام في حسابك على بوسطة. ضيفه عندهم، وبعدين «غيّر المفتاح» عشان نقراه.', style: TextStyle(color: c.warn)),
          if (size != null) Pick<String>(label: 'مقاس الشحنة', value: s.s('size').isNotEmpty ? s.s('size') : size.first.$1, items: size, onChanged: (v) => put('size', v)),
          if (id == 'shipblu') Field(email, 'إيميل يتكتب على الشحنات', dir: TextDirection.ltr, maxLength: 120, helper: 'اكتبه بس لو ShipBlu طلبته.', keyboard: TextInputType.emailAddress, onChanged: (_) => mark()),
          if (id == 'aramex')
            Field(email, 'إيميل يتكتب على الشحنات (مطلوب)', dir: TextDirection.ltr, maxLength: 120, helper: 'أرامكس بتطلب إيميل للراسل والمستلم في كل شحنة، فبنكتب إيميلك.', keyboard: TextInputType.emailAddress, onChanged: (_) => mark()),
          Field(note, 'ملاحظة للمندوب في كل شحنة', hint: 'مثلًا: اتصل قبلها بنص ساعة', maxLength: 150, onChanged: (_) => mark()),
          if (!pickupFrom) SwitchRow(title: 'مسموح للزبون يفتح الشحنة قبل ما يستلم', sub: id == 'bosta' ? 'بوسطة بتطلب صور المنتج، وبنبعتلها صور متجرك' : null, value: s.b('open'), onChanged: (v) => put('open', v)),
          if (id != 'aramex')
            SwitchRow(
              title: id == 'jt' ? 'ابعت قيمة المنتجات (تأمين)' : 'ابعت قيمة المنتجات للشركة',
              sub: id == 'bosta' ? 'من غيرها بوسطة مابتحسبش التأمين' : null,
              value: s['value'] != false,
              onChanged: (v) => put('value', v),
            ),
          SwitchRow(title: 'إنقاذ الأوردر', sub: 'لو محاولة فشلت، الزبون يوصله رسالة واحدة على واتساب المتجر تناسب السبب، ومش بالليل', value: s['rescue'] != false, onChanged: (v) => put('rescue', v)),
          if (id == 'aramex')
            const Hint('البوليصة A4 زي ما أرامكس بتطلعها.')
          else ...[
            const SubHead('البوليصة'),
            Seg<String>(
              items: [('A4', id == 'shipblu' ? 'A4 (اتنين في الصفحة)' : 'A4'), ('A6', id == 'shipblu' ? 'بوليصة في كل صفحة' : 'A6 (طابعة بوليصات)')],
              value: s.s('label', 'A4').ifBlank('A4'),
              onChanged: (v) => put('label', v),
            ),
          ],
          BusyButton('احفظ', expand: true, onPressed: save),
        ]),
      ),
    );
  }
}

extension _Blank on String {
  String ifBlank(String or) => isEmpty ? or : this;
}

// ---------------------------------------------------------------- one of the company's areas

class AreaPicker extends StatefulWidget {
  final String c, title;
  final int gov;
  const AreaPicker({super.key, required this.c, required this.gov, this.title = 'اختار المنطقة'});
  @override
  State<AreaPicker> createState() => _AreaPickerState();
}

class _AreaPickerState extends State<AreaPicker> {
  List<Json>? l;
  String q = '';
  late int g = widget.gov;
  int n = 0;

  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() async {
    final k = ++n;
    try {
      final r = await shopGet('ship-areas', {'c': widget.c, 'gov': '$g', 'q': q});
      if (mounted && k == n) setState(() => l = r.ls('list'));
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: widget.title,
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 8, 16, 4),
          child: SearchBox(hint: 'المدينة أو الحي', delay: const Duration(milliseconds: 220), onChanged: (v) {
            q = v;
            load();
          }),
        ),
        if (widget.gov > 0)
          Padding(
            padding: const EdgeInsets.symmetric(horizontal: 16),
            child: SwitchRow(title: 'دوّر في كل المحافظات', value: g == 0, onChanged: (on) {
              setState(() => g = on ? 0 : widget.gov);
              load();
            }),
          ),
        Expanded(
          child: l == null
              ? const Center(child: CircularProgressIndicator())
              : l!.isEmpty
                  ? const EmptyState('مالقيناش. جرّب كلمة تانية.', icon: '🔎')
                  : ListView.builder(
                      itemCount: l!.length,
                      itemBuilder: (_, i) {
                        final x = l![i];
                        return ListTile(
                          enabled: !x.b('off'),
                          title: Text(x.s('t')),
                          subtitle: x.b('off') ? Text('مابيوصّلوش هنا', style: TextStyle(color: s.muted)) : null,
                          onTap: () => Navigator.pop(context, x),
                        );
                      },
                    ),
        ),
      ]),
    );
  }
}

// ---------------------------------------------------------------- «اطلب مندوب» (ship-pickup)

class PickupScreen extends StatefulWidget {
  final Json k;
  const PickupScreen({super.key, required this.k});
  @override
  State<PickupScreen> createState() => _PickupScreenState();
}

class _PickupScreenState extends State<PickupScreen> {
  late final k = widget.k;
  late final id = k.s('id');
  late String day = _first();
  late final n = TextEditingController(text: '${k.i('wait') > 0 ? k.i('wait') : 1}');
  final note = TextEditingController();
  late String place = k.m('set').s('place').isNotEmpty ? k.m('set').s('place') : (k.ls('places').where((x) => x.b('def')).firstOrNull ?? k.ls('places').firstOrNull)?.s('id') ?? '';

  /// after 1 pm it's tomorrow, and never a Friday (ship.js shPick)
  String _first() {
    var d = DateTime.now();
    if (d.hour >= 13) d = d.add(const Duration(days: 1));
    if (d.weekday == DateTime.friday) d = d.add(const Duration(days: 1));
    return isoDay(d);
  }

  @override
  Widget build(BuildContext context) {
    final places = k.ls('places');
    final now = DateTime.now();
    return SbPage(
      title: 'اطلب مندوب ${k.s('name')}',
      body: Items([
        if (id == 'bosta' && places.length > 1)
          Pick<String>(label: 'ييجي فين', value: place, items: [for (final x in places) (x.s('id'), '${x.s('n')}${x.s('ad').isNotEmpty ? ' · ${x.s('ad')}' : ''}')], onChanged: (v) => setState(() => place = v)),
        if (id != 'shipblu') ...[
          InkWell(
            onTap: () async {
              final d = await pickDay(context, day, first: DateTime(now.year, now.month, now.day), last: now.add(Duration(days: id == 'aramex' ? 7 : 30)));
              if (d != null) setState(() => day = d);
            },
            child: InputDecorator(decoration: const InputDecoration(labelText: 'اليوم', suffixIcon: Icon(Icons.event_rounded)), child: Text(dayWords(day))),
          ),
          NumField(n, 'عدد الشحنات'),
        ],
        Field(note, 'ملاحظة', maxLength: 200),
        Hint(id == 'shipblu'
            ? 'هيستلم ${plural(k.i('wait'), 'شحنة واحدة', 'شحنتين', 'شحنات', 'شحنة')} مستنية عندك.'
            : id == 'aramex'
                ? 'من النهارده لحد 7 أيام، ومفيش يوم الجمعة. المندوب ييجي في المواعيد اللي في إعدادات أرامكس.'
                : 'مفيش يوم الجمعة، ومرة واحدة في اليوم لكل عنوان.'),
        BusyButton('اطلبه', expand: true, onPressed: () async {
          final r = await carrierPost('ship-pickup', {
            'c': id,
            'n': id == 'shipblu' ? (k.i('wait') > 0 ? k.i('wait') : 1) : numOf(n).round().clamp(1, 500),
            'date': day,
            'note': note.text.trim(),
            if (id == 'bosta' && places.length > 1) 'place': place,
          });
          if (!mounted) return;
          toast(this.context, r.s('warn').isNotEmpty ? r.s('warn') : 'المندوب اتطلب ✅${r.s('no').isNotEmpty ? ' رقم ${r.s('no')}' : ''}');
          final t = await shopGet('ship').catchError((Object _) => <String, dynamic>{});
          if (mounted) Navigator.pop(this.context, t.isEmpty ? null : t);
        }),
      ]),
    );
  }
}
