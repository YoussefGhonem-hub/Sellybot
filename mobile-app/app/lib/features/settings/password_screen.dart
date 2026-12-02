// «باسورد الإدارة»: POST password {current, password, device} (every other device and web sign-in ends); the server says bad_current / weak_password / same_password in Arabic.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/session.dart';
import '../../ui/kit.dart';

class PasswordScreen extends StatefulWidget {
  const PasswordScreen({super.key});
  @override
  State<PasswordScreen> createState() => _PasswordScreenState();
}

class _PasswordScreenState extends State<PasswordScreen> {
  final cur = TextEditingController(), nw = TextEditingController(), again = TextEditingController();
  bool show = false;

  @override
  void dispose() {
    for (final c in [cur, nw, again]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> save() async {
    if (nw.text.length < 8) throw ApiError(400, 'weak_password', 'الباسورد الجديد لازم يكون ٨ حروف على الأقل.');
    if (nw.text != again.text) throw ApiError(400, 'mismatch', 'الباسورد الجديد مش زي اللي كتبته تاني.');
    await Api.I.sa('password', body: {'current': cur.text, 'password': nw.text, 'device': Api.I.deviceToken ?? ''});   // a new password ends the other devices; this one stays in
    Session.I.passwordChanged();
    if (mounted) {
      toast(context, 'اتغيّر الباسورد ✅');
      context.pop();
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'باسورد الإدارة',
      body: ListView(padding: const EdgeInsets.all(16), children: [
        if (Session.I.defaultPassword) ...[Note('انت داخل بالباسورد الافتراضي. غيّره دلوقتي.', color: s.warn, icon: '⚠️'), const SizedBox(height: 14)],
        Field(cur, 'الباسورد الحالي', obscure: !show, dir: TextDirection.ltr),
        const SizedBox(height: 12),
        Field(nw, 'الباسورد الجديد', obscure: !show, dir: TextDirection.ltr, helper: '٨ حروف على الأقل'),
        const SizedBox(height: 12),
        Field(again, 'اكتبه تاني', obscure: !show, dir: TextDirection.ltr),
        CheckboxListTile(contentPadding: EdgeInsets.zero, controlAffinity: ListTileControlAffinity.leading, value: show, onChanged: (v) => setState(() => show = v ?? false), title: const Text('اعرض الباسورد')),
        const SizedBox(height: 8),
        BusyButton('غيّر الباسورد', onPressed: save, expand: true),
        const SizedBox(height: 14),
        Text('الأجهزة التانية اللي داخلة هتفضل داخلة. لو عايز تخرّجها افتح «الأجهزة» في الإعدادات.', style: TextStyle(color: s.muted, fontSize: 13)),
      ]),
    );
  }
}
