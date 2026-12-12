// «نسيت الباسورد؟» (phase 1, StoreApp.cs): the email → a 6-digit code on the owner's WhatsApp (app.ashx forgot; the server never
// says whether the email has an account) → the code and a new password (reset) → signed in with it.
// 2026-12-12: the email or the WhatsApp number, like the website (the sign-up's «رقم الواتساب ده عليه حساب» sends him here with
// it); signed in then with the account's own email from the reset's answer.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/session.dart';
import '../../ui/kit.dart';

class ForgotScreen extends StatefulWidget {
  final String email;
  const ForgotScreen({super.key, this.email = ''});
  @override
  State<ForgotScreen> createState() => _ForgotScreenState();
}

class _ForgotScreenState extends State<ForgotScreen> {
  late final email = TextEditingController(text: widget.email);
  final code = TextEditingController(), pass = TextEditingController();
  bool sent = false, show = false;
  String? note, msg;

  @override
  void dispose() {
    for (final c in [email, code, pass]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> ask() async {
    setState(() => msg = null);
    final who = email.text.trim();
    if (!who.contains('@') && readDigits(who).replaceAll(RegExp(r'\D'), '').length < 10) {
      return setState(() => msg = 'اكتب إيميل حسابك، أو رقم الواتساب اللي سجّلت بيه (مثلًا 01001234567).');
    }
    try {
      final r = await Api.I.app('forgot', body: {'email': email.text.trim()});
      if (mounted) {
        setState(() {
          sent = true;
          note = r.s('message', 'بعتنالك كود من 6 أرقام على الواتساب.');
        });
      }
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
  }

  Future<void> reset() async {
    setState(() => msg = null);
    final c = readDigits(code.text).replaceAll(RegExp(r'\D'), '');
    if (c.length != 6) return setState(() => msg = 'اكتب الكود اللي وصلك (6 أرقام).');
    if (pass.text.length < 8) return setState(() => msg = 'الباسورد لازم يكون 8 حروف على الأقل.');
    try {
      final r = await Api.I.app('reset', body: {'email': email.text.trim(), 'code': c, 'password': pass.text});
      await Session.I.login(r.s('email', email.text.trim()), pass.text);   // a number typed: the account's email signs in
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Scaffold(
      appBar: AppBar(title: const Text('نسيت الباسورد'), leading: IconButton(tooltip: 'رجوع', icon: const BackBadge(), onPressed: () => context.go('/login'))),
      body: SafeArea(
        child: ListView(padding: const EdgeInsets.all(20), children: [
          Text(sent ? 'اكتب الكود اللي وصلك على الواتساب والباسورد الجديد.' : 'اكتب إيميل حسابك أو رقم الواتساب اللي سجّلت بيه، وهنبعتلك كود على الواتساب.', style: TextStyle(color: s.muted)),
          const SizedBox(height: 16),
          TextField(
            controller: email,
            enabled: !sent,
            textDirection: TextDirection.ltr,
            keyboardType: TextInputType.emailAddress,
            autofillHints: const [AutofillHints.email],
            decoration: const InputDecoration(labelText: 'الإيميل أو رقم الواتساب', hintText: 'you@store.com أو 01001234567'),
          ),
          if (sent) ...[
            const SizedBox(height: 12),
            if (note != null) ...[Note(note!, icon: '💬', color: s.ok), const SizedBox(height: 12)],
            TextField(
              controller: code,
              textDirection: TextDirection.ltr,
              keyboardType: TextInputType.number,
              autofillHints: const [AutofillHints.oneTimeCode],
              maxLength: 6,
              decoration: const InputDecoration(labelText: 'الكود', counterText: ''),
            ),
            const SizedBox(height: 12),
            TextField(
              controller: pass,
              obscureText: !show,
              textDirection: TextDirection.ltr,
              autofillHints: const [AutofillHints.newPassword],
              decoration: InputDecoration(
                labelText: 'الباسورد الجديد (8 حروف على الأقل)',
                suffixIcon: IconButton(icon: Icon(show ? Icons.visibility_off_outlined : Icons.visibility_outlined), onPressed: () => setState(() => show = !show)),
              ),
            ),
          ],
          if (msg != null) ...[const SizedBox(height: 12), Note(msg!, color: s.err, icon: '⚠️')],
          const SizedBox(height: 18),
          BusyButton(sent ? 'غيّر الباسورد وادخل' : 'ابعتلي الكود', expand: true, onPressed: sent ? reset : ask),
          if (sent) TextButton(onPressed: () => setState(() => sent = false), child: const Text('الكود ماوصلش؟ ابعته تاني')),
        ]),
      ),
    );
  }
}
