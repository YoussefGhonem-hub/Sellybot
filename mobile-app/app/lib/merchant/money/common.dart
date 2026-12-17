// Phases 6 + 13: what «باقتي», the plan request form, «فكّر معانا»'s top-up and the support pages share:
//   - the dashboard's number and date helpers (fmt = toLocaleString("ar-EG"), dateAr, plural)
//   - waUs(): wa.me to Sellybot's own WhatsApp (me.whatsapp) with a ready text, like the web's waLink
//   - normRef(): the reference number as the server keeps it (Billing.NormRef)
//   - PayBox / RefBox / MethodField: «💳 طريقة الدفع» with the number to copy and InstaPay's QR (the owner can't scan a QR that is
//     on the same phone, so «احفظ الصورة» shares the picture and «انسخ الرقم» copies the number), and the reference number with «الصق»
//   - PlanReply: «رد جديد من الإدارة» (me.lastReply this phone hasn't shown in «باقتي» yet), for the badge and PlanReplyBanner
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../../core/me.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';

/// the dashboard's fmt (toLocaleString "ar-EG": up to 3 decimals)
String nf(num? n) => fmt(n, 3);

/// "١٬٢٠٠ ج.م" with the decimals the web would show
String egp(num? n) => '${nf(n)} ج.م';

/// money2: up to 2 decimals
String money2(num? n) => fmt(n, 2);

/// the web's dateAr: "٢٨ نوفمبر ٢٠٢٦", "—" when empty
String dateAr(String? iso) => date(iso);

/// «متجري»'s day(): the year only when it isn't this year
String dayAr(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '';
  return arDigits('${d.day} ${months[d.month - 1]}${d.year == DateTime.now().year ? '' : ' ${d.year}'}');
}

/// "٢٨ نوفمبر" (toLocaleDateString day numeric, month long)
String dayMonth(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '';
  return arDigits('${d.day} ${months[d.month - 1]}');
}

/// "نوفمبر ٢٠٢٦"
String monthYear(String? iso) {
  final d = parseIso(iso);
  if (d == null) return '';
  return arDigits('${months[d.month - 1]} ${d.year}');
}

/// the web's plural(n, one, two, few, many)
String plural(int n, String one, String two, String few, String many) => n == 1 ? one : n == 2 ? two : n >= 3 && n <= 10 ? '${fmt(n)} $few' : '${fmt(n)} $many';

/// the store as the web writes it in a WhatsApp text: "متجر التاجر (mtest)"
String storeTag() => '${Me.I.name} (${Me.I.slug})';

/// the web's waLink(text): Sellybot's WhatsApp (me.whatsapp, else 201041775955)
Future<void> waUs(BuildContext context, String text) {
  final n = Me.I.value.s('whatsapp');
  return openWhatsApp(context, n.isEmpty ? '201041775955' : n, text);
}

/// the reference number as the server keeps it: Arabic digits -> 0-9, letters upper case, spaces and dashes out
String normRef(String v) {
  final b = StringBuffer();
  for (final r in v.runes) {
    if (r >= 0x660 && r <= 0x669) {
      b.writeCharCode(0x30 + r - 0x660);
    } else if (r >= 0x6F0 && r <= 0x6F9) {
      b.writeCharCode(0x30 + r - 0x6F0);
    } else if ((r >= 0x30 && r <= 0x39) || (r >= 0x41 && r <= 0x5A)) {
      b.writeCharCode(r);
    } else if (r >= 0x61 && r <= 0x7A) {
      b.writeCharCode(r - 32);
    }
  }
  return b.toString();
}

/// [ref] is the [known] phone number, also with a digit more, less or wrong (012293911550 = our transfer number and a 0); Billing.NearPhone
bool nearPhone(String ref, String known) {
  final d = known.replaceAll(RegExp(r'\D'), '');
  if (!RegExp(r'^\d{9,15}$').hasMatch(ref) || d.length < 10) return false;
  final core = d.substring(d.length - 10), k = '0$core';
  if (ref.contains(core)) return true;
  final m = ref.length < k.length ? ref.length : k.length, big = ref.length > k.length ? ref.length : k.length;
  var p = 0, t = 0;
  while (p < m && ref[p] == k[p]) {
    p++;
  }
  while (t < m - p && ref[ref.length - 1 - t] == k[k.length - 1 - t]) {
    t++;
  }
  return big - p - t <= 1;
}

/// a mobile number typed as the reference number (2026-11-30: requests came in before paying, with our own transfer number in
/// it). The server refuses it too (Billing.RefPhoneWhy, ref_is_phone); this says so before sending, like the dashboard's
/// refPhoneWhy. [ref] is normRef'd, [payNum] the number shown to transfer to. null = fine.
String? refPhoneWhy(String ref, String payNum) {
  final pay = payNum.replaceAll(RegExp(r'\D'), '');
  if (pay.isNotEmpty && nearPhone(ref, pay)) {
    return '$pay ده رقمنا اللي بتحوّل عليه، مش الرقم المرجعي. حوّل المبلغ الأول، وبعد التحويل هيظهرلك «الرقم المرجعي» في InstaPay أو في رسالة التحويل: اكتبه هنا وابعت الطلب.';
  }
  if (RegExp(r'^01[0125]\d{8}$').hasMatch(ref)) {
    return 'ده رقم موبايل، مش الرقم المرجعي. الرقم المرجعي بيظهرلك بعد ما التحويل يتم، في InstaPay أو في رسالة التحويل. لو لسه ماحوّلتش، حوّل الأول وبعدين ابعت الطلب.';
  }
  return null;
}

/// Arabic digits typed in a phone field become 0-9 (the web's waPhonePaint)
String westDigits(String v) => v.replaceAllMapped(RegExp('[٠-٩]'), (m) => '${m[0]!.codeUnitAt(0) - 0x660}');

// ---------- a few small pieces ----------
/// the web's .msg line under a form: red, or green when [ok]
class FormMsg extends StatelessWidget {
  final String text;
  final bool ok;
  const FormMsg(this.text, {super.key, this.ok = false});
  @override
  Widget build(BuildContext context) {
    if (text.isEmpty) return const SizedBox.shrink();
    final s = Sb.of(context);
    return Padding(padding: const EdgeInsets.only(top: 10), child: Note(text, color: ok ? s.ok : s.err));
  }
}

/// a small heading inside a card ("💳 طريقة الدفع")
class SmallHead extends StatelessWidget {
  final String text;
  const SmallHead(this.text, {super.key});
  @override
  Widget build(BuildContext context) => Padding(padding: const EdgeInsets.only(bottom: 6), child: Text(text, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)));
}

/// a line with an icon at the start (the web's <li><span>📅</span><span>…</span></li>)
class IconLine extends StatelessWidget {
  final String icon;
  final Widget child;
  const IconLine(this.icon, this.child, {super.key});
  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.symmetric(vertical: 4),
        child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          SizedBox(width: 26, child: Text(icon, style: const TextStyle(fontSize: 15))),
          Expanded(child: DefaultTextStyle.merge(style: const TextStyle(height: 1.6, fontSize: 14), child: child)),
        ]),
      );
}

/// text with **bold** parts (the web writes some of its lines with <b>)
Text richText(BuildContext context, String text, {TextStyle? style, TextAlign? align}) {
  final spans = <TextSpan>[];
  final re = RegExp(r'\*\*(.+?)\*\*', dotAll: true);
  var at = 0;
  for (final m in re.allMatches(text)) {
    if (m.start > at) spans.add(TextSpan(text: text.substring(at, m.start).replaceAll('**', '')));
    spans.add(TextSpan(text: m.group(1), style: const TextStyle(fontWeight: FontWeight.w700)));
    at = m.end;
  }
  if (at < text.length) spans.add(TextSpan(text: text.substring(at).replaceAll('**', '')));
  return Text.rich(TextSpan(children: spans), style: style, textAlign: align);
}

// ---------- paying ----------
/// InstaPay's QR from `plans.ashx?payqr=1&v=` (it needs the cookie, so it comes through Api.I.bytes)
class PayQr extends StatefulWidget {
  final String version;
  const PayQr(this.version, {super.key});
  @override
  State<PayQr> createState() => _PayQrState();
}

class _PayQrState extends State<PayQr> {
  Uint8List? bytes;
  String type = 'image/png';
  bool failed = false;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    try {
      final r = await Api.I.bytes('plans.ashx', q: {'payqr': '1', 'v': widget.version});
      if (!mounted) return;
      setState(() {
        bytes = Uint8List.fromList(r.bytes);
        if (r.type.isNotEmpty) type = r.type.split(';').first;
      });
    } catch (_) {
      if (mounted) setState(() => failed = true);
    }
  }

  String get _ext => type.contains('jpeg') || type.contains('jpg') ? 'jpg' : type.contains('webp') ? 'webp' : 'png';

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    if (failed) return const SizedBox.shrink();
    final b = bytes;
    return Padding(
      padding: const EdgeInsets.only(top: 10),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Center(
          child: Container(
            padding: const EdgeInsets.all(8),
            decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
            child: b == null
                ? const SizedBox(width: 170, height: 170, child: Center(child: CircularProgressIndicator()))
                : Image.memory(b, width: 170, height: 170, fit: BoxFit.contain, semanticLabel: 'QR InstaPay للتحويل'),
          ),
        ),
        const SizedBox(height: 6),
        Text('امسح الكود من تطبيق InstaPay وحوّل على طول. ولو هتحوّل من نفس الموبايل، احفظ الصورة وافتحها من InstaPay، أو انسخ الرقم وحوّل عليه.',
            textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
        if (b != null) ...[
          const SizedBox(height: 6),
          Center(
            child: OutlinedButton.icon(
              onPressed: () => shareFile(context, b, 'instapay-qr.$_ext', mime: type),
              icon: const Icon(Icons.download_rounded, size: 19),
              label: const Text('احفظ الصورة'),
            ),
          ),
        ],
      ]),
    );
  }
}

/// «المبلغ المطلوب» and «💳 طريقة الدفع»: the number to transfer to (with «انسخ الرقم»), the admin's line, InstaPay's QR
class PayBox extends StatelessWidget {
  final String amount;
  final List<Widget> under;
  final String number, info, qr;
  const PayBox({super.key, required this.amount, this.under = const [], required this.number, required this.info, required this.qr});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.all(14),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(14), border: Border.all(color: s.line)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('المبلغ المطلوب', style: TextStyle(color: s.muted, fontSize: 13)),
        Text(amount, style: TextStyle(fontSize: 24, fontWeight: FontWeight.w800, color: s.brand)),
        ...under,
        const Divider(height: 22),
        const SmallHead('💳 طريقة الدفع'),
        if (number.isNotEmpty)
          Row(children: [
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text('حوّل على الرقم', style: TextStyle(color: s.muted, fontSize: 13)),
                Directionality(textDirection: TextDirection.ltr, child: Text(number, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 17))),
              ]),
            ),
            const SizedBox(width: 8),
            Flexible(
              child: OutlinedButton.icon(onPressed: () => copyText(context, number, 'اتنسخ الرقم ✅'), icon: const Icon(Icons.copy_rounded, size: 18), label: const Text('انسخ الرقم', overflow: TextOverflow.ellipsis)),
            ),
          ]),
        if (info.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 4), child: Text(info, style: const TextStyle(fontSize: 14, height: 1.55))),
        if (qr.isNotEmpty) PayQr(qr),
      ]),
    );
  }
}

/// a small line under the amount
class UnderAmount extends StatelessWidget {
  final String text;
  final Color? color;
  const UnderAmount(this.text, {super.key, this.color});
  @override
  Widget build(BuildContext context) =>
      text.isEmpty ? const SizedBox.shrink() : Padding(padding: const EdgeInsets.only(top: 2), child: Text(text, style: TextStyle(color: color ?? Sb.of(context).muted, fontSize: 13, height: 1.5)));
}

/// «🔖 الرقم المرجعي *» with «الصق» (the number InstaPay shows after the transfer, pasted from the other app)
class RefBox extends StatelessWidget {
  final TextEditingController controller;
  final String hint;
  const RefBox(this.controller, {super.key, this.hint = 'الرقم اللي بيظهرلك في InstaPay بعد ما التحويل يتم، جنب «الرقم المرجعي». كل دفعة ليها رقم واحد، ومينفعش يتبعت في طلبين.'});
  @override
  Widget build(BuildContext context) {
    return TextField(
      controller: controller,
      maxLength: 40,
      autocorrect: false,
      enableSuggestions: false,
      textDirection: TextDirection.ltr,
      keyboardType: TextInputType.visiblePassword,
      decoration: InputDecoration(
        labelText: '🔖 الرقم المرجعي *',
        hintText: 'مثلًا: 123456789012',
        helperText: hint,
        helperMaxLines: 4,
        counterText: '',
        suffixIcon: TextButton(
          onPressed: () async {
            final d = await Clipboard.getData(Clipboard.kTextPlain);
            final t = (d?.text ?? '').trim();
            if (t.isEmpty) {
              if (context.mounted) toast(context, 'مفيش حاجة منسوخة. انسخ الرقم المرجعي من InstaPay الأول.', error: true);
              return;
            }
            controller.text = t.length > 40 ? t.substring(0, 40) : t;
          },
          child: const Text('الصق'),
        ),
      ),
    );
  }
}

/// «دفعت بإيه؟»: the server's methods ("" = «اختار…»)
class MethodField extends StatelessWidget {
  final List<String> methods;
  final String value;
  final ValueChanged<String> onChanged;
  final bool pickFirst;
  const MethodField({super.key, required this.methods, required this.value, required this.onChanged, this.pickFirst = false});
  @override
  Widget build(BuildContext context) {
    final v = methods.contains(value) ? value : '';
    return DropdownButtonFormField<String>(
      key: ValueKey('method:$v'),   // a value set from outside (a request sent again) redraws it
      initialValue: v,
      isExpanded: true,
      decoration: const InputDecoration(labelText: 'دفعت بإيه؟'),
      items: [
        if (!pickFirst) const DropdownMenuItem(value: '', child: Text('اختار…')),
        for (final m in methods) DropdownMenuItem(value: m, child: Text(m)),
      ],
      onChanged: (x) => onChanged(x ?? ''),
    );
  }
}

/// the transfer's other fields: «الرقم أو الحساب اللي حوّلت منه» and «ملاحظة (اختياري)»
class FromField extends StatelessWidget {
  final TextEditingController controller;
  final String label;
  const FromField(this.controller, {super.key, this.label = 'الرقم أو الحساب اللي حوّلت منه'});
  @override
  Widget build(BuildContext context) => TextField(
        controller: controller,
        maxLength: 100,
        textDirection: TextDirection.ltr,
        keyboardType: TextInputType.emailAddress,
        autocorrect: false,
        decoration: InputDecoration(labelText: label, hintText: 'مثلًا: 0101234567 أو name@instapay', counterText: ''),
      );
}

// ---------- «رد جديد من الإدارة» ----------
/// me.lastReply (a plan request the admin approved or rejected in the last 14 days) that this phone hasn't shown in «باقتي» yet.
/// The web keeps the same in localStorage (`sb-reply-seen:` + the slug), so the phone and the computer each keep their own.
/// `ValueListenableBuilder(valueListenable: PlanReply.I, ...)` for a dot; «باقتي» marks it seen when it opens.
class PlanReply extends ValueNotifier<bool> {
  PlanReply._() : super(false) {
    Me.I.addListener(check);
    check();
  }
  static final I = PlanReply._();

  String get _key => 'sb-reply-seen:${Me.I.slug}';
  Json? get reply => Me.I.value.mOrNull('lastReply');
  String _seen = '';   // marked seen on this run (a check that was already on its way doesn't bring it back)

  Future<void> check() async {
    final r = reply;
    if (r == null) {
      value = false;
      return;
    }
    try {
      final p = await SharedPreferences.getInstance();
      value = p.getString(_key) != r.s('id') && _seen != '${Me.I.slug}:${r.s('id')}';
    } catch (_) {}
  }

  Future<void> seen() async {
    final r = reply;
    value = false;
    if (r == null) return;
    _seen = '${Me.I.slug}:${r.s('id')}';
    try {
      (await SharedPreferences.getInstance()).setString(_key, r.s('id'));
    } catch (_) {}
  }
}

/// the web's replyBanner (on every page while the reply is unseen): «الإدارة وافقت على طلبك: …» / «طلبك اترفض: …», to «باقتي»
class PlanReplyBanner extends StatelessWidget {
  const PlanReplyBanner({super.key});
  @override
  Widget build(BuildContext context) => ValueListenableBuilder<bool>(
        valueListenable: PlanReply.I,
        builder: (context, unseen, _) {
          final r = PlanReply.I.reply;
          if (!unseen || r == null) return const SizedBox.shrink();
          final s = Sb.of(context);
          final bad = r.s('status') == 'rejected', top = r.s('kind') == 'topup';
          final sub = bad
              ? 'السبب: ${r.s('adminNote').isEmpty ? '—' : r.s('adminNote')}'
              : r.s('adminNote').isNotEmpty
                  ? 'رسالة الإدارة: ${r.s('adminNote')}'
                  : r.s('kind') == 'wa'
                      ? 'أرقام الواتساب الزيادة اشتغلت.'
                      : top
                          ? (Me.I.value.m('usage').b('pool') ? 'الرسايل اتضافت لرصيد باقتك.' : 'الرسايل اتضافت لرصيد الشهر ده.')
                          : 'باقتك اشتغلت.';
          return CardBox(
            color: (bad ? s.err : s.ok).withValues(alpha: .09),
            border: (bad ? s.err : s.ok).withValues(alpha: .4),
            onTap: () => context.push('/m/plan'),
            child: Row(children: [
              Text(bad ? '✕' : '✅', style: TextStyle(fontSize: 20, color: bad ? s.err : s.ok)),
              const SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('${bad ? 'طلبك اترفض: ' : 'الإدارة وافقت على طلبك: '}${reqTitle(r)}', style: const TextStyle(fontWeight: FontWeight.w700)),
                  Text(sub, style: TextStyle(color: s.muted, fontSize: 13)),
                ]),
              ),
              const SizedBox(width: 6),
              Text(bad ? 'شوف الرد وابعته تاني' : 'شوف التفاصيل', style: TextStyle(color: s.brand, fontWeight: FontWeight.w600, fontSize: 13)),
            ]),
          );
        },
      );
}

/// a plan and its period; «عرض الشهرين» says its own period (the web's planPer)
String planPer(String name, int months) => months == 1 && name.contains('شهر') ? name : '$name · ${monthsAr(months)}';

/// the web's reqTitle(r): what a plan request was for
String reqTitle(Json r) {
  final k = r.s('kind');
  final t = k == 'shop'
      ? '🏪 إيجار المتجر · ${monthsAr(r.i('months'))}'
      : k == 'wa'
          ? '📱 أرقام واتساب زيادة · ${monthsAr(r.i('months'))}'
          : k == 'topup'
              ? (r.i('msgs') > 0 ? '${fmt(r.i('msgs'))} رسالة إضافية' : 'رصيد إضافي لباقة ${r.s('plan')}')
              : k == 'upgrade'
                  ? 'ترقية لباقة ${r.s('plan')}'
                  : 'باقة ${planPer(r.s('plan'), r.i('months'))}';
  return t + (r.b('wa') && k != 'wa' ? ' + 📱 الواتساب' : '');
}
