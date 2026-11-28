// «غيّر الباسورد» for a store owner: app.ashx password {old, new, device} (StoreApp.cs). Every other phone and browser signed in
// to the store goes out; this phone stays in.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

class MPasswordScreen extends StatefulWidget {
  const MPasswordScreen({super.key});
  @override
  State<MPasswordScreen> createState() => _MPasswordScreenState();
}

class _MPasswordScreenState extends State<MPasswordScreen> {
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
    if (cur.text.isEmpty) throw ApiError(400, 'bad_request', 'اكتب الباسورد الحالي.');
    if (nw.text.length < 8) throw ApiError(400, 'weak_password', 'الباسورد لازم يكون 8 حروف على الأقل.');
    if (nw.text != again.text) throw ApiError(400, 'mismatch', 'الباسورد الجديد مش زي اللي كتبته تاني.');
    await Api.I.app('password', body: {'old': cur.text, 'new': nw.text, 'device': Api.I.deviceToken ?? ''});
    if (mounted) {
      toast(context, 'اتغيّر الباسورد ✅');
      context.pop();
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'غيّر الباسورد',
      body: AutofillGroup(
        child: ListView(padding: const EdgeInsets.all(16), children: [
          Field(cur, 'الباسورد الحالي', obscure: !show, dir: TextDirection.ltr),
          const SizedBox(height: 12),
          Field(nw, 'الباسورد الجديد', obscure: !show, dir: TextDirection.ltr, helper: '8 حروف على الأقل'),
          const SizedBox(height: 12),
          Field(again, 'اكتبه تاني', obscure: !show, dir: TextDirection.ltr),
          CheckboxListTile(contentPadding: EdgeInsets.zero, controlAffinity: ListTileControlAffinity.leading, value: show, onChanged: (v) => setState(() => show = v ?? false), title: const Text('اعرض الباسورد')),
          const SizedBox(height: 8),
          BusyButton('غيّر الباسورد', onPressed: save, expand: true),
          const SizedBox(height: 14),
          Text('أي موبايل أو متصفح تاني داخل على متجرك هيخرج، والموبايل ده بس هيفضل داخل.', style: TextStyle(color: s.muted, fontSize: 13)),
        ]),
      ),
    );
  }
}
