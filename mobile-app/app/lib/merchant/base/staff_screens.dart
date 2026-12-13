// Phase 14: a store's employees in the app.
//   - StaffLoginScreen («أنا موظف» on the login): «محادثات» (the email and password the owner made in «فريق المحادثات») or «متجر»
//     (the store's id and the WhatsApp number the owner added in «فريق المتجر», then the code that comes on WhatsApp)
//   - StaffHomeScreen: who is in, and only their part: the chats, or the «متجري» parts their ticks open (orders, products, returns,
//     money, shipping). Each screen is the owner's own; the server checks every call against the ticks (ShopStaff.GetOk / PostOk).
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../core/session.dart';
import '../../ui/kit.dart';
import '../../ui/logo.dart';

class StaffLoginScreen extends StatefulWidget {
  const StaffLoginScreen({super.key});
  @override
  State<StaffLoginScreen> createState() => _StaffLoginScreenState();
}

class _StaffLoginScreenState extends State<StaffLoginScreen> {
  String kind = 'inbox';
  final email = TextEditingController(), pass = TextEditingController(), store = TextEditingController(), phone = TextEditingController(), code = TextEditingController();
  bool sent = false, show = false;
  String? note, msg;

  @override
  void dispose() {
    for (final c in [email, pass, store, phone, code]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> go() async {
    setState(() => msg = null);
    FocusScope.of(context).unfocus();
    try {
      if (kind == 'inbox') {
        if (!email.text.contains('@') || pass.text.isEmpty) return setState(() => msg = 'اكتب الإيميل والباسورد اللي صاحب المتجر اداهولك.');
        await Session.I.inboxStaffLogin(email.text, pass.text);
      } else if (!sent) {
        if (store.text.trim().length < 3) return setState(() => msg = 'اكتب معرّف المتجر (اللي في لينك الدخول بعد ?s=).');
        if (readDigits(phone.text).replaceAll(RegExp(r'\D'), '').length < 10) return setState(() => msg = 'اكتب رقم الواتساب صح، مثلًا 01001234567.');
        final m = await Session.I.shopStaffCode(store.text, readDigits(phone.text));
        if (mounted) {
          setState(() {
            sent = true;
            note = m;
          });
        }
      } else {
        final c = readDigits(code.text).replaceAll(RegExp(r'\D'), '');
        if (c.length < 4) return setState(() => msg = 'اكتب الكود اللي وصلك.');
        await Session.I.shopStaffLogin(store.text, readDigits(phone.text), c);
      }
    } catch (e) {
      if (mounted) setState(() => msg = errText(e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Scaffold(
      appBar: AppBar(title: const Text('دخول الموظفين'), leading: IconButton(tooltip: 'رجوع', icon: const BackBadge(), onPressed: () => context.go('/login'))),
      body: SafeArea(
        child: ListView(padding: const EdgeInsets.all(20), children: [
          const Center(child: SbLogo(size: 52)),
          const SizedBox(height: 16),
          SegmentedButton<String>(
            showSelectedIcon: false,
            segments: const [
              ButtonSegment(value: 'inbox', label: Text('💬 المحادثات')),
              ButtonSegment(value: 'shop', label: Text('🛍️ المتجر')),
            ],
            selected: {kind},
            onSelectionChanged: (v) => setState(() {
              kind = v.first;
              msg = null;
            }),
          ),
          const SizedBox(height: 16),
          if (kind == 'inbox') ...[
            Text('بالإيميل والباسورد اللي صاحب المتجر عملهولك في «فريق المحادثات».', style: TextStyle(color: s.muted)),
            const SizedBox(height: 12),
            TextField(controller: email, textDirection: TextDirection.ltr, keyboardType: TextInputType.emailAddress, autofillHints: const [AutofillHints.email], decoration: const InputDecoration(labelText: 'الإيميل')),
            const SizedBox(height: 12),
            TextField(
              controller: pass,
              obscureText: !show,
              textDirection: TextDirection.ltr,
              autofillHints: const [AutofillHints.password],
              onSubmitted: (_) => go(),
              decoration: InputDecoration(labelText: 'الباسورد', suffixIcon: IconButton(icon: Icon(show ? Icons.visibility_off_outlined : Icons.visibility_outlined), onPressed: () => setState(() => show = !show))),
            ),
          ] else ...[
            Text('اكتب رقم الواتساب اللي صاحب المتجر ضافك بيه، وهيوصلك عليه كود.', style: TextStyle(color: s.muted)),
            const SizedBox(height: 12),
            TextField(controller: store, enabled: !sent, textDirection: TextDirection.ltr, decoration: const InputDecoration(labelText: 'معرّف المتجر', hintText: 'my-store', helperText: 'اللي في لينك الدخول اللي صاحب المتجر بعتهولك، بعد ?s=')),
            const SizedBox(height: 12),
            TextField(controller: phone, enabled: !sent, textDirection: TextDirection.ltr, keyboardType: TextInputType.phone, decoration: const InputDecoration(labelText: 'رقم الواتساب', hintText: '01001234567')),
            if (sent) ...[
              const SizedBox(height: 12),
              if (note != null) ...[Note(note!, icon: '💬', color: s.ok), const SizedBox(height: 12)],
              TextField(
                controller: code,
                textDirection: TextDirection.ltr,
                keyboardType: TextInputType.number,
                autofillHints: const [AutofillHints.oneTimeCode],
                maxLength: 6,
                onSubmitted: (_) => go(),
                decoration: const InputDecoration(labelText: 'الكود اللي وصلك', counterText: ''),
              ),
              Row(children: [
                TextButton(onPressed: () => setState(() => sent = false), child: const Text('غيّر الرقم')),
                const Spacer(),
                TextButton(
                    onPressed: () async {
                      setState(() => sent = false);
                      await go();
                    },
                    child: const Text('ابعت كود تاني')),
              ]),
            ],
          ],
          if (msg != null) ...[const SizedBox(height: 12), Note(msg!, color: s.err, icon: '⚠️')],
          const SizedBox(height: 18),
          BusyButton(kind == 'shop' && !sent ? 'ابعتلي الكود' : 'ادخل', expand: true, onPressed: go),
        ]),
      ),
    );
  }
}

class StaffHomeScreen extends StatelessWidget {
  const StaffHomeScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final st = Session.I.staff;
    final inbox = st.s('kind') == 'inbox';
    final perms = st.ss('perms').toSet();
    final items = <(String, String, String, String)>[
      if (inbox) ('💬', 'المحادثات', 'رد على الزباين، والمحادثات اللي اتحوّلتلك', '/s/chats'),
      if (!inbox && (perms.contains('orders') || perms.contains('money') || perms.contains('ship'))) ('📦', 'الطلبات', 'الطلبات وحالتها', '/m/orders'),
      if (!inbox && perms.contains('orders')) ('🧺', 'لستة التجهيز', 'المنتجات اللي محتاجة تتجهز', '/m/prep'),
      if (!inbox && perms.contains('products')) ('🛍️', 'المنتجات', 'المنتجات والمخزون', '/m/products'),
      if (!inbox && perms.contains('products')) ('🗂️', 'الأقسام', '', '/m/categories'),
      if (!inbox && perms.contains('returns')) ('↩️', 'المرتجعات', '', '/m/returns'),
      if (!inbox && perms.contains('returns')) ('⭐', 'التقييمات', '', '/m/reviews'),
      if (!inbox && perms.contains('money')) ('📊', 'لوحة الإحصائيات', 'المبيعات والفلوس', '/m/reports'),
    ];
    return Scaffold(
      appBar: AppBar(title: Text(Me.I.name.isEmpty ? 'Sellybot' : Me.I.name)),
      body: SafeArea(
        child: ListView(padding: const EdgeInsets.all(16), children: [
          CardBox(
            child: Row(children: [
              Avatar(st.s('name', 'م')),
              const SizedBox(width: 12),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text('أهلًا ${st.s('name')} 👋', style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
                  Text(inbox ? 'فريق المحادثات في «${Me.I.name}»' : 'فريق المتجر في «${Me.I.name}»', style: TextStyle(color: s.muted, fontSize: 13)),
                ]),
              ),
            ]),
          ),
          const SizedBox(height: 12),
          if (items.isEmpty) const EmptyState('صاحب المتجر لسه ماادّاكش صلاحيات.', icon: '🔒'),
          for (final it in items)
            Padding(
              padding: const EdgeInsets.only(bottom: 10),
              child: CardBox(
                onTap: () => context.push(it.$4),
                child: Row(children: [
                  Text(it.$1, style: const TextStyle(fontSize: 24)),
                  const SizedBox(width: 12),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      Text(it.$2, style: const TextStyle(fontWeight: FontWeight.w600)),
                      if (it.$3.isNotEmpty) Text(it.$3, style: TextStyle(color: s.muted, fontSize: 12.5)),
                    ]),
                  ),
                  Icon(Icons.chevron_left_rounded, color: s.muted),
                ]),
              ),
            ),
          const SizedBox(height: 8),
          Text(inbox ? 'الإشعارات بتوصل لصاحب المتجر. افتح التطبيق علشان تشوف الجديد.' : 'الدخول بيفضل 12 ساعة، وبعدها هيوصلك كود جديد.', style: TextStyle(color: s.muted, fontSize: 12.5)),
          const SizedBox(height: 16),
          BusyButton('خروج', ghost: true, danger: true, expand: true, icon: Icons.logout_rounded, onPressed: () => Session.I.logout()),
        ]),
      ),
    );
  }
}
