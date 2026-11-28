// «امسح حسابي» (Apple asks every app with sign-up to let people delete their account from inside it): app.ashx delete-account
// {password, reason}. The server records the request and opens a ticket; the admin deletes the store and all its data within
// 7 days (StoreWipe.cs). The server's own message says what happens next.
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../core/session.dart';
import '../../ui/kit.dart';

class DeleteAccountScreen extends StatefulWidget {
  const DeleteAccountScreen({super.key});
  @override
  State<DeleteAccountScreen> createState() => _DeleteAccountScreenState();
}

class _DeleteAccountScreenState extends State<DeleteAccountScreen> {
  final pass = TextEditingController(), why = TextEditingController();
  String? done;

  @override
  void dispose() {
    pass.dispose();
    why.dispose();
    super.dispose();
  }

  Future<void> send() async {
    if (pass.text.isEmpty) throw ApiError(400, 'bad_request', 'اكتب الباسورد بتاعك علشان نتأكد إنه انت.');
    if (!await confirm(context,
        title: 'تمسح حساب «${Me.I.name}»؟',
        body: 'المتجر وكل الداتا والمحادثات والأوردرات هتتمسح نهائي، ومش هينفع ترجّعها.',
        ok: 'امسح حسابي',
        danger: true)) {
      return;
    }
    final r = await Api.I.app('delete-account', body: {'password': pass.text, 'reason': why.text.trim()});
    try {
      await Me.I.reload();
    } catch (_) {}
    if (mounted) setState(() => done = r.s('message', 'طلبك وصل، والإدارة هتمسح الحساب وكل بياناته خلال 7 أيام.'));
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'امسح حسابي',
      body: ListView(padding: const EdgeInsets.all(16), children: [
        if (done == null && Me.I.value.s('deleteAsked').isNotEmpty) ...[
          Note('طلب مسح الحساب اتبعت يوم ${date(Me.I.value.s('deleteAsked'))}، والإدارة هتمسحه خلال 7 أيام. لو غيّرت رأيك كلّم الدعم.', color: s.warn, icon: '⏳'),
          const SizedBox(height: 16),
        ],
        if (done != null) ...[
          Note(done!, color: s.ok, icon: '✅'),
          const SizedBox(height: 16),
          BusyButton('اخرج', icon: Icons.logout_rounded, expand: true, onPressed: () => Session.I.logout()),
        ] else ...[
          Note('مسح الحساب بيمسح متجر «${Me.I.name}» وكل حاجة فيه: الداتا، والمحادثات، والأوردرات، والزباين، والاشتراك. مش هينفع ترجّعه بعد كده.', color: s.err, icon: '⚠️'),
          const SizedBox(height: 16),
          Field(why, 'ليه عايز تمسحه؟ (اختياري)', multiline: true, hint: 'رأيك بيساعدنا نتحسّن'),
          const SizedBox(height: 12),
          Field(pass, 'الباسورد بتاعك', obscure: true, dir: TextDirection.ltr),
          const SizedBox(height: 16),
          BusyButton('امسح حسابي', danger: true, expand: true, icon: Icons.delete_forever_rounded, onPressed: send),
          const SizedBox(height: 12),
          Text('لو عندك مشكلة نقدر نساعدك فيها، كلّم الدعم الأول من «المزيد > الدعم».', style: TextStyle(color: s.muted, fontSize: 13)),
        ],
      ]),
    );
  }
}
