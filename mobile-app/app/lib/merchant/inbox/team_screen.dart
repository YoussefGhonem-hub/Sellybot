// /m/inbox-team: «فريقك» of SellyChat (the dashboard's own «فريقك» page under «زباينك» since 2026-12-27, the owner only).
//   GET ?action=team -> {on, seats, counts:{waiting, mine, all, unread}, staff:[{id, name, email, createdAt, lastAt}]}
//   POST staff-add {name, email} / staff-reset {id} -> the same + {password, for} (the password is shown once) · staff-remove {id}
//   Each employee signs in on inbox.html with their email and that password (rc_staff, the inbox only); seats = the admin's
//   setting (5 unless changed).
import 'package:material_ui/material_ui.dart';

import '../../core/config.dart';
import '../../ui/kit.dart';
import 'common.dart';

class InboxTeamScreen extends StatelessWidget {
  const InboxTeamScreen({super.key});
  @override
  Widget build(BuildContext context) => InboxGate(title: 'فريقك', child: () => const _Team());
}

class _Team extends StatefulWidget {
  const _Team();
  @override
  State<_Team> createState() => _TeamState();
}

class _TeamState extends State<_Team> {
  final key = GlobalKey<LoadViewState<Json>>();
  final name = TextEditingController(), email = TextEditingController();
  Json? st;
  // an employee's new password, shown once
  ({String email, String password})? pw;

  @override
  void dispose() {
    name.dispose();
    email.dispose();
    super.dispose();
  }

  Future<Json> _load() async {
    final d = await inboxGet('team');
    st = d;
    return d;
  }

  Future<void> _post(String action, Json body, String ok) async {
    final d = await inboxPost(action, body);
    InboxWho.forget();
    if (!mounted) return;
    setState(() {
      st = d;
      if (d.s('password').isNotEmpty) pw = (email: d.s('for'), password: d.s('password'));
    });
    toast(context, ok);
  }

  Future<void> _add() async {
    final n = name.text.trim(), e = email.text.trim();
    if (n.length < 2) {
      toast(context, 'اكتب اسم الموظف.', error: true);
      return;
    }
    if (!RegExp(r'^[^@\s]+@[^@\s]+\.[a-z]{2,}$', caseSensitive: false).hasMatch(e)) {
      toast(context, 'الإيميل شكله مش مظبوط.', error: true);
      return;
    }
    await _post('staff-add', {'name': n, 'email': e}, '✅ اتضاف');
    name.clear();
    email.clear();
  }

  Future<void> _reset(Json a) async {
    final yes = await confirm(context, title: 'نعمل باسورد جديد لـ ${a.s('name')}؟', body: 'القديم هيبطل يشتغل، وهيخرج من أي جهاز داخل منه.', ok: 'اعمل باسورد جديد', cancel: 'لأ');
    if (!yes) return;
    try {
      await _post('staff-reset', {'id': a.i('id')}, 'اتعمل باسورد جديد');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  Future<void> _remove(Json a) async {
    final yes = await confirm(context,
        title: 'نمسح ${a.s('name')} من فريقك؟', body: 'مش هيقدر يدخل SellyChat تاني، والمحادثات اللي كانت معاه هترجع لمحدش.', ok: 'امسحه', cancel: 'سيبه', danger: true);
    if (!yes) return;
    setState(() => pw = null);
    try {
      await _post('staff-remove', {'id': a.i('id')}, 'اتمسح');
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    // an employee can't change the team (the server's own words); the app signs in owners only today
    if (InboxWho.cached != null && !InboxWho.owner) {
      return const SbPage(title: '👥 فريقك', body: EmptyState('صاحب المتجر بس اللي يقدر يغيّر الفريق.', icon: '👥'));
    }
    return SbPage(
      title: '👥 فريقك',
      body: LoadView<Json>(
        key: key,
        load: _load,
        builder: (context, d, reload) => _body(context, st ?? d),
      ),
    );
  }

  Widget _body(BuildContext context, Json d) {
    final s = Sb.of(context);
    final k = d.m('counts');
    final staff = d.ls('staff');
    final seats = d.i('seats', 5);
    final p = pw;
    return Items([
      KpiGrid([
        Kpi(icon: '⏳', label: 'مستنية رد', value: fmt(k.i('waiting'))),
        Kpi(icon: '💬', label: 'مفتوحة', value: fmt(k.i('all'))),
        if (k.i('unread') > 0) Kpi(icon: '🔴', label: 'فيها رسايل جديدة', value: fmt(k.i('unread')), color: s.err),
      ]),
      Section(
        title: '👥 فريقك',
        sub: 'كل موظف بيدخل SellyChat بإيميله وباسورد بنعمله احنا، ويشوف المحادثات ويرد. مايقدرش يفتح لوحة التحكم ولا إعدادات متجرك.',
        trailing: Pill('${fmt(staff.length)} / ${fmt(seats)}', color: staff.length >= seats ? s.warn : s.muted),
        children: [
          if (staff.isEmpty) Text('لسه مفيش موظفين. ضيف أول واحد تحت.', style: TextStyle(color: s.muted)),
          for (final a in staff) _agent(context, a),
        ],
      ),
      if (p != null) _password(context, p),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Field(name, 'اسم الموظف', hint: 'مثلًا: منى', maxLength: 60),
          const SizedBox(height: 8),
          Field(email, 'إيميله', hint: 'mona@example.com', keyboard: TextInputType.emailAddress, dir: TextDirection.ltr, maxLength: 150),
          const SizedBox(height: 10),
          BusyButton('➕ ضيفه', onPressed: _add, expand: true),
          const SizedBox(height: 8),
          Text('تقدر تضيف لحد ${fmt(seats)} موظفين.', style: TextStyle(color: s.muted, fontSize: 13)),
        ]),
      ),
      Note('شات الموقع مش جوه SellyChat: الزبون على موقعك بيكلّم المساعد على طول. ولو عايز توقّف المساعد على قناة كلها، اقفله من صفحتها في «🔗 ربط بحساباتك».', color: s.muted),
    ]);
  }

  Widget _agent(BuildContext context, Json a) {
    final s = Sb.of(context);
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(children: [
          Avatar(a.s('name')),
          const SizedBox(width: 10),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(a.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
              Text(a.s('email'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 13)),
              if (a.s('lastAt').isNotEmpty) Text('آخر دخول: ${ago(a.s('lastAt'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
            ]),
          ),
        ]),
        const SizedBox(height: 10),
        Row(children: [
          Expanded(child: OutlinedButton(onPressed: () => _reset(a), child: const Text('🔑 باسورد جديد'))),
          const SizedBox(width: 8),
          OutlinedButton(
            onPressed: () => _remove(a),
            style: OutlinedButton.styleFrom(foregroundColor: s.err, side: BorderSide(color: s.err.withValues(alpha: .5))),
            child: const Text('امسحه'),
          ),
        ]),
      ]),
    );
  }

  Widget _password(BuildContext context, ({String email, String password}) p) {
    final s = Sb.of(context);
    final text = 'ادخل SellyChat من ${Config.base}/inbox.html\nالإيميل: ${p.email}\nالباسورد: ${p.password}';
    return CardBox(
      color: s.ok.withValues(alpha: .08),
      border: s.ok.withValues(alpha: .4),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('🔑 ابعت البيانات دي للموظف (مش هتظهر تاني):', style: TextStyle(fontWeight: FontWeight.w700)),
        const SizedBox(height: 8),
        Container(
          padding: const EdgeInsets.all(12),
          decoration: BoxDecoration(color: s.card, border: Border.all(color: s.line), borderRadius: BorderRadius.circular(12)),
          child: SelectableText(text, style: const TextStyle(height: 1.8)),
        ),
        const SizedBox(height: 10),
        Row(children: [
          Expanded(child: OutlinedButton.icon(onPressed: () => copyText(context, text, '✓ اتنسخ'), icon: const Icon(Icons.copy_rounded, size: 18), label: const Text('نسخ'))),
          const SizedBox(width: 8),
          Expanded(child: FilledButton(onPressed: () => openWhatsApp(context, '', text), child: const Text('ابعته واتساب'))),
        ]),
        const SizedBox(height: 6),
        Text('لو نسيه، دوس «🔑 باسورد جديد» جنب اسمه.', style: TextStyle(color: s.muted, fontSize: 12.5)),
      ]),
    );
  }
}
