// Phase 4: «＋ متجر جديد», POST superadmin.ashx?action=store-create {name, slug, email, password}, like admin.html's «متجر جديد».
// The slug keeps only [a-z0-9-] as it's typed. The server's messages (slug_taken, email_taken, weak_password…) show under the form.
// When it's made, the new store's page takes this page's place.
import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

class StoreNewScreen extends StatefulWidget {
  const StoreNewScreen({super.key});
  @override
  State<StoreNewScreen> createState() => _StoreNewScreenState();
}

/// the web's nsSlug.oninput: lower case, and nothing but a-z, 0-9 and "-"
class _SlugFormatter extends TextInputFormatter {
  @override
  TextEditingValue formatEditUpdate(TextEditingValue oldValue, TextEditingValue newValue) {
    final t = newValue.text.toLowerCase().replaceAll(RegExp(r'[^a-z0-9-]'), '');
    if (t == newValue.text) return newValue;
    return TextEditingValue(text: t, selection: TextSelection.collapsed(offset: t.length));
  }
}

class _StoreNewScreenState extends State<StoreNewScreen> {
  final name = TextEditingController(), slug = TextEditingController(), email = TextEditingController(), pass = TextEditingController();
  bool busy = false;
  String? error;

  @override
  void dispose() {
    for (final c in [name, slug, email, pass]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _create() async {
    FocusScope.of(context).unfocus();
    setState(() {
      busy = true;
      error = null;
    });
    try {
      final r = await Api.I.sa('store-create', body: {'name': name.text, 'slug': slug.text, 'email': email.text.trim(), 'password': pass.text});
      if (!mounted) return;
      toast(context, 'اتعمل المتجر 🎉');
      context.pushReplacement('/stores/${r.i('id')}');
    } catch (e) {
      if (mounted) {
        setState(() {
          error = errText(e);
          busy = false;
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'متجر جديد',
      body: Items([
        Text('بيتعمل بحد التجربة المجانية. سجّل له اشتراك بعد كده من صفحته.', style: TextStyle(color: s.muted)),
        Field(name, 'اسم المتجر', maxLength: 100),
        TextField(
          controller: slug,
          textDirection: TextDirection.ltr,
          keyboardType: TextInputType.visiblePassword,
          autocorrect: false,
          enableSuggestions: false,
          maxLength: 30,
          inputFormatters: [_SlugFormatter()],
          decoration: const InputDecoration(labelText: 'المعرّف (إنجليزي)', hintText: 'my-store', helperText: 'حروف إنجليزي صغيرة وأرقام وشرطة (-)'),
        ),
        Field(email, 'إيميل صاحب المتجر', keyboard: TextInputType.emailAddress, dir: TextDirection.ltr),
        Field(pass, 'باسورد (8 حروف على الأقل)', keyboard: TextInputType.visiblePassword, dir: TextDirection.ltr),
        if (error != null) Note(error!, color: s.err, icon: '⚠️'),
        SizedBox(
          width: double.infinity,
          child: FilledButton(
            onPressed: busy ? null : _create,
            child: busy ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: Colors.white)) : const Text('إنشاء المتجر'),
          ),
        ),
      ]),
    );
  }
}
