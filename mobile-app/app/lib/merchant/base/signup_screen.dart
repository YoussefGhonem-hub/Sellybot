// «يلا نبدأ 🚀»: a new store owner's account from the phone (phase 1), the dashboard's sign-up form: auth.ashx signup
// {name, slug, email, phone, password} (+ ref from an invite link, «دعوة تاجر»). The server's errors come as they are
// (bad_slug, reserved_slug, slug_taken, email_taken, bad_phone, weak_password; 5 accounts an hour from one address).
// Signed in right after: the router opens the merchant's home and the free trial starts.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/config.dart';
import '../../core/session.dart';
import '../../ui/kit.dart';
import '../../ui/logo.dart';

class SignupScreen extends StatefulWidget {
  final String ref;
  const SignupScreen({super.key, this.ref = ''});
  @override
  State<SignupScreen> createState() => _SignupScreenState();
}

class _SignupScreenState extends State<SignupScreen> {
  final name = TextEditingController(), slug = TextEditingController(), email = TextEditingController(), phone = TextEditingController(), pass = TextEditingController();
  bool show = false, slugTouched = false;
  String? msg;

  @override
  void initState() {
    super.initState();
    // the id follows the name while it's written in English letters, until the owner types their own
    name.addListener(() {
      if (slugTouched) return;
      final s = name.text.toLowerCase().replaceAll(RegExp(r'[^a-z0-9]+'), '-').replaceAll(RegExp(r'^-+|-+$'), '');
      if (s.length >= 3) slug.text = s.length > 30 ? s.substring(0, 30) : s;
    });
  }

  @override
  void dispose() {
    for (final c in [name, slug, email, phone, pass]) {
      c.dispose();
    }
    super.dispose();
  }

  /// the same check as the web's signupPhone (the server checks it again)
  static String? _phone(String v) {
    var d = readDigits(v).replaceAll(RegExp(r'\D'), '');
    if (d.startsWith('00')) d = d.substring(2);
    if (RegExp(r'^01[0125]\d{8}$').hasMatch(d)) {
      d = '2$d';
    } else if (RegExp(r'^1[0125]\d{8}$').hasMatch(d)) {
      d = '20$d';
    }
    if (d.startsWith('0') || d.length < 10 || d.length > 15) return null;
    return d.startsWith('20') && !RegExp(r'^201[0125]\d{8}$').hasMatch(d) ? null : d;
  }

  Future<void> go() async {
    setState(() => msg = null);
    if (name.text.trim().length < 2) return setState(() => msg = 'اكتب اسم المتجر.');
    if (!RegExp(r'^[a-z0-9-]{3,30}$').hasMatch(slug.text.trim())) return setState(() => msg = 'معرّف المتجر لازم يكون حروف إنجليزي صغيرة وأرقام وشرطة (-)، من 3 لـ 30 حرف.');
    if (_phone(phone.text) == null) return setState(() => msg = 'اكتب رقمك على الواتساب صح، مثلًا 01001234567 (أو برمز الدولة لو برّه مصر).');
    if (pass.text.length < 8) return setState(() => msg = 'الباسورد لازم يكون 8 حروف على الأقل.');
    FocusScope.of(context).unfocus();
    try {
      await Session.I.signup(name: name.text, slug: slug.text, email: email.text, phone: phone.text, password: pass.text, ref: widget.ref);
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Scaffold(
      appBar: AppBar(leading: IconButton(tooltip: 'رجوع', icon: const BackBadge(), onPressed: () => context.go('/login'))),
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.fromLTRB(20, 0, 20, 24),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 440),
              child: AutofillGroup(
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  const Center(child: SbLogoDraw(size: 56, duration: Duration(milliseconds: 900))),
                  const SizedBox(height: 12),
                  const Text('يلا نبدأ 🚀', textAlign: TextAlign.center, style: TextStyle(fontSize: 24, fontWeight: FontWeight.w700)),
                  Text('اعمل حساب لمتجرك في أقل من دقيقة', textAlign: TextAlign.center, style: TextStyle(color: s.muted)),
                  if (widget.ref.isNotEmpty) ...[const SizedBox(height: 12), Note('جاي من دعوة تاجر 🎁 الحساب هيتسجّل من دعوته.', color: s.ok, icon: '🤝')],
                  const SizedBox(height: 20),
                  Field(name, 'اسم المتجر', hint: 'مثلًا: رِواق'),
                  const SizedBox(height: 12),
                  TextField(
                    controller: slug,
                    textDirection: TextDirection.ltr,
                    keyboardType: TextInputType.url,
                    onChanged: (v) {
                      slugTouched = true;
                      final clean = v.toLowerCase().replaceAll(RegExp(r'[^a-z0-9-]'), '');
                      if (clean != v) slug.value = TextEditingValue(text: clean, selection: TextSelection.collapsed(offset: clean.length));
                      setState(() {});
                    },
                    decoration: InputDecoration(
                      labelText: 'معرّف المتجر (بيظهر في لينك الشات)',
                      helperText: 'حروف إنجليزي صغيرة وأرقام وشرطة (-) بس. لينكك: ${Config.base}/?store=${slug.text.isEmpty ? 'my-store' : slug.text}',
                      helperMaxLines: 3,
                    ),
                  ),
                  const SizedBox(height: 12),
                  TextField(
                    controller: email,
                    textDirection: TextDirection.ltr,
                    keyboardType: TextInputType.emailAddress,
                    autofillHints: const [AutofillHints.email],
                    decoration: const InputDecoration(labelText: 'الإيميل', hintText: 'you@store.com'),
                  ),
                  const SizedBox(height: 12),
                  TextField(
                    controller: phone,
                    textDirection: TextDirection.ltr,
                    keyboardType: TextInputType.phone,
                    autofillHints: const [AutofillHints.telephoneNumber],
                    decoration: const InputDecoration(
                      labelText: 'رقمك على الواتساب',
                      hintText: '01001234567',
                      helperText: 'رقمك الشخصي (مش لازم يكون رقم المتجر): عليه بيوصلك التقرير الأسبوعي والتنبيهات المهمة، ونتواصل معاك منه لو احتجت مساعدة. مش بيظهر لزباينك.',
                      helperMaxLines: 4,
                    ),
                  ),
                  const SizedBox(height: 12),
                  TextField(
                    controller: pass,
                    obscureText: !show,
                    textDirection: TextDirection.ltr,
                    autofillHints: const [AutofillHints.newPassword],
                    onSubmitted: (_) => go(),
                    decoration: InputDecoration(
                      labelText: 'الباسورد (8 حروف على الأقل)',
                      suffixIcon: IconButton(
                          tooltip: show ? 'اخفي الباسورد' : 'اظهر الباسورد',
                          icon: Icon(show ? Icons.visibility_off_outlined : Icons.visibility_outlined),
                          onPressed: () => setState(() => show = !show)),
                    ),
                  ),
                  if (msg != null) ...[const SizedBox(height: 12), Note(msg!, color: s.err, icon: '⚠️')],
                  const SizedBox(height: 18),
                  BusyButton('إنشاء الحساب ←', expand: true, onPressed: go),
                  const SizedBox(height: 10),
                  Text('🔒 اتصال آمن، والباسورد بيتخزن متشفّر', textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 12.5)),
                  const SizedBox(height: 8),
                  TextButton(onPressed: () => context.go('/login'), child: const Text('عندك حساب؟ ادخل ←')),
                ]),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
