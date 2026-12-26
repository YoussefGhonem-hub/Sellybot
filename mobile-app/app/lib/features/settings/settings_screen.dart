// Phase 12: «الإعدادات», in two parts:
//   «إعدادات Sellybot» = admin.html's settings form: GET / POST superadmin.ashx?action=settings (SettingsGet / SettingsSave; the
//   server checks every field and saves all or nothing), and InstaPay's QR (GET pay-qr&v=<payQr> with the cookie; POST pay-qr
//   {data: "data:image/...;base64,..."} | {remove: true}, saved as soon as it's picked, like the web).
//   «التطبيق» = this phone: notifications, devices, Apple push, password, background jobs (links), the theme, the lock, the money screens.
import 'dart:convert';
import 'dart:io' show Platform;
import 'dart:typed_data';

import 'package:dio/dio.dart' show Options, ResponseType;
import 'package:flutter/foundation.dart' show kIsWeb;
import 'package:go_router/go_router.dart';
import 'package:image_picker/image_picker.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/lock.dart';
import '../../core/theme.dart' show ThemeChoice;
import '../../ui/kit.dart';
import 'jobs_screen.dart' show JobsPill;

class SettingsScreen extends StatefulWidget {
  const SettingsScreen({super.key});
  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  final key = GlobalKey<LoadViewState<Json>>();
  final rate = TextEditingController(), wa = TextEditingController();
  final us = TextEditingController(), um = TextEditingController(), ul = TextEditingController();
  final pay = TextEditingController(), payNum = TextEditingController();
  final adminPh = TextEditingController();   // «رقم واتساب التنبيهات (الأدمن)» (AppSettings AdminPhone, WaBridge.ToAdmin)
  final d4 = TextEditingController(), d6 = TextEditingController(), d12 = TextEditingController();
  final oldMonths = TextEditingController(), refEgp = TextEditingController();
  String oldDay = '';
  Json? d;

  // InstaPay's QR: its version (payQr, "" = none) and the picture of that version
  String qrV = '', qrFor = '';
  Uint8List? qrBytes;
  bool qrFailed = false;

  Json? jobs;
  bool canLock = false;

  List<TextEditingController> get _all => [rate, wa, adminPh, us, um, ul, pay, payNum, d4, d6, d12, oldMonths, refEgp];

  @override
  void initState() {
    super.initState();
    AppLock.I.available().then((v) {
      if (mounted) setState(() => canLock = v);
    });
  }

  @override
  void dispose() {
    for (final c in _all) {
      c.dispose();
    }
    super.dispose();
  }

  Future<Json> _load() async {
    final r = await Api.I.sa('settings');
    _take(r);
    _loadJobs();
    return r;
  }

  Future<void> _loadJobs() async {
    try {
      final j = await Api.I.sa('jobs');
      if (mounted) setState(() => jobs = j);
    } catch (_) {}
  }

  // the web's loadSettings
  void _take(Json s) {
    d = s;
    rate.text = s.s('usdRate');
    wa.text = s.s('whatsapp');
    adminPh.text = s.s('adminPhone');
    us.text = s.s('unitsSmall');
    um.text = s.s('unitsMedium');
    ul.text = s.s('unitsLarge');
    pay.text = s.s('paymentInfo');
    payNum.text = s.s('payNumber');
    final pd = s.m('periodDiscounts');
    d4.text = pd.s('4', '0');
    d6.text = pd.s('6', '0');
    d12.text = pd.s('12', '0');
    oldDay = s.s('oldPriceUntil');
    oldMonths.text = s.has('oldPriceMonths') ? s.s('oldPriceMonths') : '6';
    refEgp.text = s.has('referralEgp') ? s.s('referralEgp') : '50';
    _takeQr(s.s('payQr'));
  }

  // ---------- «احفظ»: the same fields the web sends ----------
  Future<void> _save() async {
    String orZero(TextEditingController c) => c.text.trim().isEmpty ? '0' : _numText(c.text);
    Object numOrZero(TextEditingController c) => c.text.trim().isEmpty ? 0 : _numVal(c.text);
    final r = await Api.I.sa('settings', body: {
      'usdRate': _numText(rate.text),
      'whatsapp': _west(wa.text),
      'adminPhone': _west(adminPh.text),
      'unitsSmall': _numText(us.text),
      'unitsMedium': _numText(um.text),
      'unitsLarge': _numText(ul.text),
      'paymentInfo': pay.text,
      'payNumber': _west(payNum.text),
      'periodDiscounts': {'4': orZero(d4), '6': orZero(d6), '12': orZero(d12)},
      'oldPriceUntil': oldDay,
      'oldPriceMonths': numOrZero(oldMonths),
      'referralEgp': numOrZero(refEgp),
    });
    if (!mounted) return;
    setState(() => _take(r));
    toast(context, 'اتحفظت الإعدادات ✓');
  }

  Future<void> _pickDay() async {
    final now = DateTime.now();
    final first = DateTime(now.year - 2), last = DateTime(now.year + 5, 12, 31);
    var init = DateTime.tryParse(oldDay) ?? now;
    if (init.isBefore(first) || init.isAfter(last)) init = now;
    final p = await showDatePicker(context: context, initialDate: init, firstDate: first, lastDate: last, helpText: '🔒 السعر القديم: آخر يوم');
    if (p == null || !mounted) return;
    String two(int n) => n.toString().padLeft(2, '0');
    setState(() => oldDay = '${p.year}-${two(p.month)}-${two(p.day)}');
  }

  // ---------- InstaPay's QR ----------
  void _takeQr(String v) {
    qrV = v;
    if (v.isEmpty) {
      qrFor = '';
      qrBytes = null;
      qrFailed = false;
    } else if (v != qrFor) {
      _fetchQr(v);
    }
  }

  Future<void> _fetchQr(String v) async {
    qrFor = v;
    qrBytes = null;
    qrFailed = false;
    try {
      final r = await Api.I.dio.get('superadmin.ashx', queryParameters: {'action': 'pay-qr', 'v': v}, options: Options(responseType: ResponseType.bytes));
      if (!mounted || qrFor != v) return;
      final data = r.data;
      setState(() {
        if (r.statusCode == 200 && data is List<int> && data.isNotEmpty) {
          qrBytes = data is Uint8List ? data : Uint8List.fromList(data);
        } else {
          qrFailed = true;
        }
      });
    } catch (_) {
      if (mounted && qrFor == v) setState(() => qrFailed = true);
    }
  }

  Future<void> _pickQr() async {
    final f = await ImagePicker().pickImage(source: ImageSource.gallery, maxWidth: 1200, imageQuality: 85);
    if (f == null) return;
    final bytes = await f.readAsBytes();
    final type = _imgType(bytes);
    if (type == null) throw ApiError(400, 'bad_image', 'ارفع صورة PNG أو JPG');
    if (bytes.length > 1000000) throw ApiError(400, 'bad_image_size', 'الصورة لازم تكون أقل من 1 ميجا');
    // the web's FileReader.readAsDataURL: "data:image/png;base64,...."
    final r = await Api.I.sa('pay-qr', body: {'data': 'data:$type;base64,${base64Encode(bytes)}'});
    if (!mounted) return;
    setState(() => _takeQr(r.s('payQr')));
    toast(context, 'اتحفظت صورة الـ QR ✓');
  }

  Future<void> _removeQr() async {
    if (!await confirm(context, title: 'تشيل صورة الـ QR؟', body: 'أصحاب المتاجر هيشوفوا رقم التحويل بس.', ok: 'شيل الصورة', danger: true)) return;
    final r = await Api.I.sa('pay-qr', body: {'remove': true});
    if (!mounted) return;
    setState(() => _takeQr(r.s('payQr')));
    toast(context, 'اتشالت الصورة');
  }

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'الإعدادات',
      body: LoadView<Json>(
        key: key,
        load: _load,
        builder: (context, data, reload) {
          final x = d ?? data;
          return Items([
            Section(title: 'إعدادات Sellybot', children: _sellybot(context, x)),
            const SizedBox(height: 6),
            Section(title: 'التطبيق', sub: 'إعدادات الموبايل ده', children: _app(context)),
          ]);
        },
      ),
    );
  }

  // ---------- «إعدادات Sellybot» ----------
  List<Widget> _sellybot(BuildContext context, Json x) {
    final s = Sb.of(context);
    const dec = TextInputType.numberWithOptions(decimal: true);
    Widget gap([double h = 12]) => SizedBox(height: h);
    Widget hint(String t) => Text(t, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.55));
    Widget three(Widget a, Widget b, Widget c) => Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(child: a),
          const SizedBox(width: 8),
          Expanded(child: b),
          const SizedBox(width: 8),
          Expanded(child: c),
        ]);
    return [
      Expand(
        title: 'الحسابات والتواصل',
        sub: 'بتستخدم في حساب الربح وفي صفحة الأسعار.',
        open: true,
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          gap(4),
          Field(rate, 'سعر الدولار بالجنيه', keyboard: dec, dir: TextDirection.ltr, helper: 'السعر اللي بتدفع بيه لـ Anthropic (ضيف رسوم الكارت).'),
          gap(),
          Field(wa, 'رقم واتساب للتواصل', hint: '01xxxxxxxxx', keyboard: TextInputType.phone, dir: TextDirection.ltr, helper: 'بيظهر لأصحاب المتاجر في صفحة الأسعار والدعم.'),
          gap(),
          Field(adminPh, 'رقم واتساب التنبيهات (الأدمن)', hint: '01xxxxxxxxx', keyboard: TextInputType.phone, dir: TextDirection.ltr,
              helper: 'تنبيهات الفريق (التكلفة، السيرفر، طلبات شوبي فاي…) بتوصله من رقم Sellybot. فاضي = على أرقام متاجر الإدارة زي الأول.'),
        ]),
      ),
      Expand(
        title: 'استهلاك الرسالة الواحدة (تقديري)',
        sub: 'عدد الوحدات اللي الرسالة بتاخدها حسب حجم داتا المتجر. بيتستخدم في حساب "تقريبًا كام رسالة" لكل باقة.',
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          gap(4),
          three(
            Field(us, 'داتا صغيرة', keyboard: TextInputType.number, dir: TextDirection.ltr),
            Field(um, 'داتا متوسطة', keyboard: TextInputType.number, dir: TextDirection.ltr),
            Field(ul, 'داتا كبيرة', keyboard: TextInputType.number, dir: TextDirection.ltr),
          ),
        ]),
      ),
      Expand(
        title: 'الدفع وخصومات المدة',
        sub: 'بيظهروا لصاحب المتجر وهو بيطلب باقة.',
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          gap(4),
          Field(pay, 'طريقة الدفع (اللي هيحوّل عليها)', hint: 'مثلًا: InstaPay على youssef@instapay أو أورانج كاش على 012…', multiline: true),
          gap(),
          Field(payNum, 'رقم التحويل', hint: '01xxxxxxxxx', keyboard: TextInputType.phone, dir: TextDirection.ltr),
          gap(16),
          const Text('صورة QR بتاعة InstaPay', style: TextStyle(fontWeight: FontWeight.w600)),
          gap(8),
          _qr(context),
          gap(18),
          three(
            Field(d4, 'خصم 4 شهور %', keyboard: dec, dir: TextDirection.ltr),
            Field(d6, 'خصم 6 شهور %', keyboard: dec, dir: TextDirection.ltr),
            Field(d12, 'خصم سنة %', keyboard: dec, dir: TextDirection.ltr),
          ),
        ]),
      ),
      Expand(
        title: '🔒 السعر القديم و🎁 دعوة تاجر',
        sub: oldDay.isEmpty ? 'السعر القديم مقفول' : 'السعر القديم لحد ${date(oldDay)}',
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          gap(4),
          Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Expanded(flex: 3, child: _dayField(context)),
            const SizedBox(width: 8),
            Expanded(flex: 2, child: Field(oldMonths, 'لأول كام شهر', keyboard: TextInputType.number, dir: TextDirection.ltr)),
          ]),
          gap(6),
          hint('اللي يدفع لباقة لحد آخر اليوم ده بيجدد بنفس السعر لحد ما يكمّل أول الشهور دي فيها. فاضي أو 0 = مقفول.'),
          gap(16),
          Field(refEgp, '🎁 دعوة تاجر: جنيه خصم لكل تاجر يشترك', keyboard: TextInputType.number, dir: TextDirection.ltr),
          gap(6),
          hint('كل تاجر يسجّل من لينك تاجر تاني ويدفع أول باقة = شهر بالخصم ده للي دعاه، شهر في كل تجديد. 0 = مقفول.'),
        ]),
      ),
      CardBox(
        child: Column(children: [
          InfoRow('1 دولار في Claude', value: '${fmt(10000000)} وحدة'),
          InfoRow('باقة التجربة المجانية (للمتاجر الجديدة)', value: '${fmt(x.i('freeMessages'))} رسالة لأول ${fmt(x.i('freeDays'))} يوم من التسجيل (مرة واحدة)'),
        ]),
      ),
      BusyButton('احفظ', onPressed: _save, expand: true),
      hint('كل الخانات اللي فوق بتتحفظ مع بعض: لو فيه خانة غلط، مفيش حاجة بتتحفظ لحد ما تصلّحها. صورة الـ QR بتتحفظ لوحدها أول ما تختارها.'),
    ];
  }

  Widget _dayField(BuildContext context) {
    final s = Sb.of(context);
    return InkWell(
      onTap: _pickDay,
      borderRadius: BorderRadius.circular(12),
      child: InputDecorator(
        decoration: InputDecoration(
          labelText: '🔒 السعر القديم: آخر يوم',
          suffixIcon: oldDay.isEmpty
              ? Icon(Icons.event_rounded, color: s.muted)
              : IconButton(tooltip: 'امسح (يتقفل)', icon: const Icon(Icons.close_rounded), onPressed: () => setState(() => oldDay = '')),
        ),
        child: Text(oldDay.isEmpty ? 'مقفول' : date(oldDay), style: TextStyle(color: oldDay.isEmpty ? s.muted : s.ink)),
      ),
    );
  }

  Widget _qr(BuildContext context) {
    final s = Sb.of(context);
    final has = qrV.isNotEmpty;
    final box = Container(
      width: 120,
      height: 120,
      alignment: Alignment.center,
      decoration: BoxDecoration(color: Colors.white, border: Border.all(color: s.line), borderRadius: BorderRadius.circular(12)),
      clipBehavior: Clip.antiAlias,
      child: !has
          ? Icon(Icons.qr_code_2_rounded, size: 44, color: Colors.black.withValues(alpha: .18))
          : qrBytes != null
              ? Image.memory(qrBytes!, fit: BoxFit.contain, gaplessPlayback: true, semanticLabel: 'QR InstaPay')
              : qrFailed
                  ? Padding(
                      padding: const EdgeInsets.all(8),
                      child: TextButton(
                          onPressed: () {
                            setState(() => qrFailed = false);
                            _fetchQr(qrV);
                          },
                          child: const Text('مظهرتش، جرّب تاني', textAlign: TextAlign.center)))
                  : const SizedBox(width: 24, height: 24, child: CircularProgressIndicator(strokeWidth: 2.4)),
    );
    return Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
      box,
      const SizedBox(width: 12),
      Expanded(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text('بتظهر لصاحب المتجر في الطلب جنب الرقم. بتتحفظ أول ما تختارها.', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.55)),
          const SizedBox(height: 8),
          BusyButton(has ? 'غيّر الصورة' : 'اختار صورة', ghost: true, icon: Icons.image_outlined, onPressed: _pickQr),
          if (has) ...[
            const SizedBox(height: 8),
            BusyButton('شيل الصورة', ghost: true, danger: true, onPressed: _removeQr),
          ],
        ]),
      ),
    ]);
  }

  // ---------- «التطبيق»: this phone ----------
  List<Widget> _app(BuildContext context) {
    final s = Sb.of(context);
    Widget link(String icon, String title, String route, {String? sub, Widget? extra}) => ListTile(
          leading: Text(icon, style: const TextStyle(fontSize: 22)),
          title: Text(title),
          subtitle: sub == null ? null : Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5)),
          trailing: Row(mainAxisSize: MainAxisSize.min, children: [?extra, Icon(Icons.chevron_left_rounded, color: s.muted)]),
          onTap: () async {
            await context.push(route);
            if (route == '/settings/jobs') _loadJobs();
          },
        );
    final rows = [
      link('🔔', 'الإشعارات', '/settings/notify'),
      link('📱', 'الأجهزة اللي داخلة', '/settings/devices'),
      link('🍎', 'إشعارات iPhone (Apple)', '/settings/apns'),
      link('🔑', 'باسورد الإدارة', '/settings/password'),
      link('👋', 'رسالة الترحيب', '/settings/welcome', sub: 'واتساب لكل حساب جديد'),
      link('🔗', 'رسايل الترحيب بعد الربط', '/settings/hellos', sub: 'واتساب لما التاجر يربط حساب أو يعمل متجر'),
      link('⏱️', 'الشغل التلقائي', '/settings/jobs', extra: jobs == null ? null : Padding(padding: const EdgeInsetsDirectional.only(end: 4), child: JobsPill(jobs!))),
    ];
    final android = !kIsWeb && Platform.isAndroid;
    return [
      CardBox(
        padding: EdgeInsets.zero,
        child: Column(children: [
          for (var i = 0; i < rows.length; i++) ...[if (i > 0) Divider(height: 1, indent: 56, color: s.line), rows[i]],
        ]),
      ),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const Text('شكل التطبيق', style: TextStyle(fontWeight: FontWeight.w600)),
          const SizedBox(height: 10),
          ValueListenableBuilder<ThemeMode>(
            valueListenable: ThemeChoice.I,
            builder: (context, m, _) => SegmentedButton<ThemeMode>(
              showSelectedIcon: false,
              segments: const [
                ButtonSegment(value: ThemeMode.system, label: Text('زي الموبايل'), icon: Icon(Icons.brightness_auto_rounded)),
                ButtonSegment(value: ThemeMode.light, label: Text('فاتح'), icon: Icon(Icons.light_mode_rounded)),
                ButtonSegment(value: ThemeMode.dark, label: Text('غامق'), icon: Icon(Icons.dark_mode_rounded)),
              ],
              selected: {m},
              onSelectionChanged: (v) => ThemeChoice.I.set(v.first),
            ),
          ),
        ]),
      ),
      if (canLock || android)
        CardBox(
          padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 4),
          child: ListenableBuilder(
            listenable: AppLock.I,
            builder: (context, _) => Column(children: [
              if (canLock)
                SwitchRow(
                  title: 'قفل التطبيق بالبصمة',
                  sub: 'بيطلب البصمة أو الوش أو رمز الموبايل لما التطبيق يفتح، ولما ترجعله بعد دقيقة.',
                  value: AppLock.I.on,
                  onChanged: (v) async {
                    final ok = await AppLock.I.setOn(v);
                    if (!ok && context.mounted) toast(context, 'الموبايل مأكّدش إنه انت، فالقفل ماشتغلش.', error: true);
                  },
                ),
              if (canLock && android) Divider(height: 1, color: s.line),
              if (android)
                SwitchRow(
                  title: 'اخفي صفحات الفلوس من الصور',
                  sub: 'صفحات الفلوس مابتتصوّرش سكرين شوت، ومابتبانش في الأبلكيشنز المفتوحة.',
                  value: AppLock.I.hideMoney,
                  onChanged: (v) => AppLock.I.setHideMoney(v),
                ),
            ]),
          ),
        ),
    ];
  }
}

/// what the server accepts as a picture (it checks the same bytes): PNG, JPEG, WEBP
String? _imgType(Uint8List b) {
  if (b.length > 3 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return 'image/png';
  if (b.length > 2 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return 'image/jpeg';
  if (b.length > 11 && b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46 && b[8] == 0x57 && b[9] == 0x45 && b[10] == 0x42 && b[11] == 0x50) return 'image/webp';
  return null;
}

/// Arabic / Persian digits and the Arabic decimal mark as the server reads them
String _west(String t) {
  var o = t;
  for (var i = 0; i < 10; i++) {
    o = o.replaceAll(String.fromCharCode(0x0660 + i), '$i').replaceAll(String.fromCharCode(0x06F0 + i), '$i');
  }
  return o.replaceAll('٫', '.').trim();
}

/// a typed number as the web sends its input's value ("50.5"); what isn't a number goes as typed, so the server says what's wrong
String _numText(String t) {
  final n = readNumber(t);
  return n == null ? _west(t) : _plain(n);
}

/// the web's +input.value: a number (whole when it is whole)
Object _numVal(String t) {
  final n = readNumber(t);
  if (n == null) return _west(t);
  return n == n.roundToDouble() ? n.round() : n;
}

String _plain(num n) => n == n.roundToDouble() ? n.round().toString() : n.toString();
