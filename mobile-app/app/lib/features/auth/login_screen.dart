// Phase 1: one login for everyone. A user name = the admin (superadmin.ashx, 10 tries every quarter hour on the server);
// an email = a merchant: «تطبيق التاجر قريب» until their part of the app is built.
import 'package:material_ui/material_ui.dart';

import '../../core/session.dart';
import '../../ui/kit.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});
  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final user = TextEditingController(), pass = TextEditingController();
  bool show = false, busy = false;
  String? msg;
  bool merchant = false;

  @override
  void dispose() {
    user.dispose();
    pass.dispose();
    super.dispose();
  }

  Future<void> go() async {
    if (user.text.trim().isEmpty || pass.text.isEmpty) {
      setState(() => msg = 'اكتب اسم المستخدم والباسورد.');
      return;
    }
    setState(() {
      busy = true;
      msg = null;
      merchant = false;
    });
    try {
      final r = await Session.I.login(user.text, pass.text);
      if (!mounted) return;
      if (r == 'merchant') {
        setState(() => merchant = true);
      } else {
        pass.clear();
      }
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final notice = Session.I.notice;
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 420),
              child: AutofillGroup(
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  // Sellybot's «S», the same as the web's logo and the app icon
                  Center(
                    child: Container(
                      width: 84,
                      height: 84,
                      padding: const EdgeInsets.all(12),
                      decoration: BoxDecoration(color: s.card, borderRadius: BorderRadius.circular(24), border: Border.all(color: s.line), boxShadow: [BoxShadow(color: s.brand.withValues(alpha: .18), blurRadius: 24, offset: const Offset(0, 10))]),
                      child: Image.asset('assets/img/logo.png'),
                    ),
                  ),
                  const SizedBox(height: 18),
                  const Text('Sellybot', textAlign: TextAlign.center, style: TextStyle(fontSize: 26, fontWeight: FontWeight.w700)),
                  Text('ادخل بحسابك', textAlign: TextAlign.center, style: TextStyle(color: s.muted)),
                  const SizedBox(height: 26),
                  if (notice != null) ...[Note(notice, color: s.warn, icon: '⏳'), const SizedBox(height: 14)],
                  TextField(
                    controller: user,
                    autofillHints: const [AutofillHints.username, AutofillHints.email],
                    keyboardType: TextInputType.emailAddress,
                    textDirection: TextDirection.ltr,
                    textInputAction: TextInputAction.next,
                    decoration: const InputDecoration(labelText: 'اسم المستخدم أو الإيميل', prefixIcon: Icon(Icons.person_outline_rounded)),
                  ),
                  const SizedBox(height: 12),
                  TextField(
                    controller: pass,
                    obscureText: !show,
                    autofillHints: const [AutofillHints.password],
                    textDirection: TextDirection.ltr,
                    textInputAction: TextInputAction.go,
                    onSubmitted: (_) => go(),
                    decoration: InputDecoration(
                      labelText: 'الباسورد',
                      prefixIcon: const Icon(Icons.lock_outline_rounded),
                      suffixIcon: IconButton(
                        tooltip: show ? 'اخفي الباسورد' : 'اعرض الباسورد',
                        icon: Icon(show ? Icons.visibility_off_outlined : Icons.visibility_outlined),
                        onPressed: () => setState(() => show = !show),
                      ),
                    ),
                  ),
                  if (msg != null) ...[const SizedBox(height: 12), Text(msg!, style: TextStyle(color: s.err))],
                  if (merchant) ...[
                    const SizedBox(height: 14),
                    const Note('ده حساب تاجر. تطبيق التاجر قريب، ولحد ما يجهز ادخل على لوحتك من sellybot.online.', icon: '🛍️'),
                  ],
                  const SizedBox(height: 18),
                  FilledButton(
                    onPressed: busy ? null : go,
                    child: busy ? const SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : const Text('ادخل'),
                  ),
                  const SizedBox(height: 22),
                  Text('🔒 الدخول بيفضل شغال على الموبايل ده ٣٠ يوم من آخر استخدام.', textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 13)),
                ]),
              ),
            ),
          ),
        ),
      ),
    );
  }
}
