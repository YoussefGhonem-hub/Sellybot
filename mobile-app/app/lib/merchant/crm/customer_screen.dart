// One customer's file (the web's #crFile sheet, Crm.File): /m/crm/<phone> from the list, /m/customer?phone=<digits> from a chat
// or an order (GET customers.ashx?phone=, which finds them by any way the number is written; 404 = no customer yet).
//   POST customers.ashx?action=note {phone, name | note | mark}   the name, the note, the mark («⭐ مهم» …)
//   ?action=order {phone, id, status}   an order's status (it stays as the owner set it)
//   ?action=log {phone, total, items, date, status}   «➕ سجّل أوردر بإيدك»; ?action=unlog {phone, id} deletes one (hand / Excel only)
//   ?action=stop {phone, on}   «ماتبعتلوش عروض ولا تذكيرات»; ?action=erase {phone}   «🗑️ امسح بياناته»
//   ?action=stage {phone, stage} | assign {phone, staff} | task-add {phone, text, due (Cairo), staff} | task-done {phone, id, done} | task-del {phone, id}
//   (CrmPlus.cs: «المرحلة», «مسؤول عنه», «⏰ المتابعات»)
// Each change answers with the file after it. Three tabs: the orders, what happened, the last 14 WhatsApp messages. The orders and what
// happened are 10 a page (PagedRows, the web's pgRows); the messages are one chat, so they stay whole.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import '../orders/talk.dart';
import 'common.dart';
import 'crm_tools.dart';
import 'paged_rows.dart';

class CustomerScreen extends StatefulWidget {
  final String phone;
  const CustomerScreen({super.key, required this.phone});
  @override
  State<CustomerScreen> createState() => _CustomerScreenState();
}

class _CustomerScreenState extends State<CustomerScreen> {
  late String phone = widget.phone;
  Json? d;
  Object? error;
  bool missing = false, noteSaved = false, stopBusy = false;
  int tab = 0, logGen = 0;
  final note = TextEditingController();
  String savedNote = '';
  // «➕ سجّل أوردر بإيدك»
  final logTotal = TextEditingController(), logItems = TextEditingController();
  DateTime? logDate;
  String logStatus = 'delivered';

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    note.dispose();
    logTotal.dispose();
    logItems.dispose();
    super.dispose();
  }

  void _take(Json f) {
    d = f;
    phone = f.s('phone');
    final t = f.s('noteText');
    if (note.text == savedNote) note.text = t;   // keep what the owner is typing
    savedNote = t;
  }

  Future<void> _load() async {
    try {
      final f = asJson(await Api.I.get('customers.ashx', q: {'phone': phone}));
      if (!mounted) return;
      setState(() {
        _take(f);
        error = null;
        missing = false;
      });
    } catch (e) {
      if (!mounted) return;
      if (d != null) {
        toast(context, errText(e), error: true);
        return;
      }
      setState(() {
        missing = e is ApiError && e.status == 404;
        error = e;
      });
    }
  }

  /// a change in the file: the answer is the file after it
  Future<bool> _save(String action, Json body, [String? ok]) async {
    try {
      final f = asJson(await Api.I.post('customers.ashx', {'phone': phone, ...body}, q: {'action': action}));
      if (!mounted) return true;
      setState(() => _take(f));
      if (ok != null) toast(context, ok);
      return true;
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
      return false;
    }
  }

  Future<void> _name() async {
    final v = await prompt(context, title: 'اسم الزبون', label: 'الاسم', initial: d!.s('name'), hint: 'اكتب اسمه', ok: 'احفظ', maxLength: 80);
    if (v == null || v == d!.s('name')) return;
    await _save('note', {'name': v}, 'الاسم اتحفظ ✓');
  }

  Future<void> _note() async {
    if (await _save('note', {'note': note.text.trim()}) && mounted) setState(() => noteSaved = true);
  }

  Future<void> _status(Json o) async {
    final v = await pickFrom<String>(context, title: 'حالة الأوردر', items: crStatuses.keys.toList(), selected: o.s('status'), label: (k) => crStatuses[k]!);
    if (v == null || v == o.s('status')) return;
    await _save('order', {'id': o.i('id'), 'status': v}, 'الحالة اتغيّرت ✓');
  }

  Future<void> _unlog(Json o) async {
    if (!await confirm(context, title: 'تمسح الأوردر ده من ملفه؟', ok: 'امسحه', cancel: 'سيبه', danger: true)) return;
    await _save('unlog', {'id': o.i('id')}, 'اتمسح');
  }

  Future<void> _log() async {
    final dd = logDate;
    final ok = await _save('log', {
      'total': logTotal.text.trim(),
      'items': logItems.text.trim(),
      'date': dd == null ? '' : '${dd.year}-${'${dd.month}'.padLeft(2, '0')}-${'${dd.day}'.padLeft(2, '0')}',
      'status': logStatus,
    }, 'الأوردر اتسجّل ✓');
    if (ok && mounted) {
      setState(() {
        logTotal.clear();
        logItems.clear();
        logDate = null;
        logStatus = 'delivered';
        logGen++;   // closes the box
      });
    }
  }

  Future<void> _stop(bool want) async {
    setState(() => stopBusy = true);
    await _save('stop', {'on': want}, want ? 'مش هيوصله عروض' : 'هيوصله العروض تاني');
    if (mounted) setState(() => stopBusy = false);
  }

  Future<void> _erase() async {
    if (!await confirm(context, title: 'تمسح كل اللي عندنا عن الزبون ده؟', body: 'اسمه ورقمه وأوردراته وكلامه وملاحظتك. مفيش رجوع.', ok: 'امسح كله', cancel: 'سيبه', danger: true)) return;
    try {
      await Api.I.post('customers.ashx', {'phone': phone}, q: {'action': 'erase'});
      if (!mounted) return;
      toast(context, 'بيانات الزبون اتمسحت');
      context.pop();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  // ---- «⏰ المتابعات» ----
  Future<void> _addTask() async {
    final text = await prompt(context, title: '⏰ متابعة جديدة', label: 'هتعمل إيه معاه؟', hint: 'مثلًا: كلّمه عن المقاس الجديد', ok: 'التالي', maxLength: 300);
    if (text == null || text.trim().isEmpty || !mounted) return;
    final now = DateTime.now();
    final picks = <String, String>{'tm': 'بكرة 10 الصبح', '1h': 'بعد ساعة', '3h': 'بعد 3 ساعات', 'd3': 'بعد 3 أيام', 'w1': 'بعد أسبوع', 'at': 'ميعاد تاني…'};
    final w = await pickFrom<String>(context, title: 'إمتى؟', items: picks.keys.toList(), label: (k) => picks[k]!);
    if (w == null || !mounted) return;
    DateTime? due;
    DateTime at10(int days) { final d = now.add(Duration(days: days)); return DateTime(d.year, d.month, d.day, 10); }
    switch (w) {
      case '1h': due = now.add(const Duration(hours: 1));
      case '3h': due = now.add(const Duration(hours: 3));
      case 'tm': due = at10(1);
      case 'd3': due = at10(3);
      case 'w1': due = at10(7);
      default:
        final day = await showDatePicker(context: context, initialDate: now.add(const Duration(days: 1)), firstDate: now, lastDate: now.add(const Duration(days: 365)));
        if (day == null || !mounted) return;
        final tm = await showTimePicker(context: context, initialTime: const TimeOfDay(hour: 10, minute: 0));
        if (tm == null || !mounted) return;
        due = DateTime(day.year, day.month, day.day, tm.hour, tm.minute);
    }
    var staff = d!.i('staff');
    final team = d!.ls('staffList');
    if (team.isNotEmpty) {
      final ids = [0, ...team.map((m) => m.i('id'))];
      final who = await pickFrom<int>(context, title: 'مين يعملها؟', items: ids, selected: staff, label: (id) => id == 0 ? 'إنت' : team.firstWhere((m) => m.i('id') == id).s('name'));
      if (who == null || !mounted) return;
      staff = who;
    }
    await _save('task-add', {'text': text.trim(), 'due': crCairo(due), 'staff': staff}, 'المتابعة اتضافت ✓ وهنفكّرك في ميعادها');
  }

  Future<void> _assign() async {
    final team = d!.ls('staffList');
    final ids = [0, ...team.map((m) => m.i('id'))];
    final who = await pickFrom<int>(context, title: '👤 مسؤول عنه', items: ids, selected: d!.i('staff'), label: (id) => id == 0 ? 'إنت (صاحب المتجر)' : team.firstWhere((m) => m.i('id') == id).s('name'),
        sub: (id) => id == 0 ? '' : 'محادثاته في «محادثاتي» هتروحله، والجديدة كمان');
    if (who == null || who == d!.i('staff')) return;
    await _save('assign', {'staff': who}, who == 0 ? 'رجع ليك ✓' : 'محادثاته هتروح لـ ${team.firstWhere((m) => m.i('id') == who).s('name')} ✓');
  }

  Widget _plus(BuildContext context, Json f) {
    final s = Sb.of(context);
    final tasks = f.ls('taskList'), open = tasks.where((t) => !t.b('done')).toList(), done = tasks.where((t) => t.b('done')).toList();
    final team = f.ls('staffList');
    final staffName = f.i('staff') == 0 ? 'إنت' : (team.where((m) => m.i('id') == f.i('staff')).map((m) => m.s('name')).firstOrNull ?? 'حد من الفريق');
    Widget task(Json t) => Padding(
          padding: const EdgeInsets.symmetric(vertical: 4),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            IconButton(
              tooltip: t.b('done') ? 'رجّعها مفتوحة' : 'خلصت',
              onPressed: () => _save('task-done', {'id': t.i('id'), 'done': !t.b('done')}, t.b('done') ? 'رجعت مفتوحة' : 'برافو ✓'),
              icon: Icon(t.b('done') ? Icons.undo_rounded : Icons.check_circle_outline_rounded, color: t.b('done') ? s.muted : s.ok),
            ),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(t.s('text'), style: TextStyle(fontWeight: FontWeight.w600, decoration: t.b('done') ? TextDecoration.lineThrough : null, color: t.b('done') ? s.muted : s.ink)),
                Text(
                  t.b('done')
                      ? 'خلصت ${crWhen(t.s('doneAt'))}${t.s('doneBy').isNotEmpty ? ' · ${t.s('doneBy')}' : ''}'
                      : '${t.b('late') ? '⏰ فات ميعادها: ' : '⏰ '}${crTime(t.s('due'))}${t.s('staffName').isNotEmpty ? ' · 👤 ${t.s('staffName')}' : ''}',
                  style: TextStyle(fontSize: 12.5, color: t.b('late') && !t.b('done') ? s.err : s.muted),
                ),
              ]),
            ),
            if (!t.b('done'))
              TextButton(
                onPressed: () async {
                  if (await confirm(context, title: 'تمسح المتابعة دي؟', ok: 'امسحها', cancel: 'سيبها', danger: true)) _save('task-del', {'id': t.i('id')}, 'اتمسحت');
                },
                child: const Text('امسحها'),
              ),
          ]),
        );
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      const Text('📍 المرحلة', style: TextStyle(fontWeight: FontWeight.w600)),
      const SizedBox(height: 6),
      Wrap(spacing: 8, runSpacing: 4, children: [
        for (final k in crStages.keys)
          ChoiceChip(
            showCheckmark: false,
            selected: f.s('stage') == k,
            selectedColor: crStageColors[k]!.withValues(alpha: .18),
            side: BorderSide(color: f.s('stage') == k ? crStageColors[k]! : s.line),
            label: Text(crStages[k]!),
            onSelected: (_) => f.s('stage') == k ? null : _save('stage', {'stage': k}, 'اتنقل لـ «${crStages[k]}» ✓'),
          ),
      ]),
      if (team.isNotEmpty) ...[
        const SizedBox(height: 8),
        Align(alignment: AlignmentDirectional.centerStart, child: OutlinedButton.icon(onPressed: _assign, icon: const Icon(Icons.person_outline_rounded), label: Text('مسؤول عنه: $staffName'))),
      ],
      const SizedBox(height: 12),
      Container(
        padding: const EdgeInsets.fromLTRB(4, 8, 12, 8),
        decoration: BoxDecoration(border: Border.all(color: s.line), borderRadius: BorderRadius.circular(14)),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Padding(padding: const EdgeInsetsDirectional.only(start: 8), child: Text('⏰ المتابعات${open.isNotEmpty ? ' (${fmt(open.length)})' : ''}', style: const TextStyle(fontWeight: FontWeight.w700))),
          if (open.isEmpty) Padding(padding: const EdgeInsetsDirectional.fromSTEB(8, 6, 0, 4), child: Text('مفيش متابعة. اكتب هتعمل إيه معاه وإمتى، وهنفكّرك في ميعادها على الواتساب.', style: TextStyle(color: s.muted, fontSize: 13))),
          for (final t in open) task(t),
          if (done.isNotEmpty)
            ExpansionTile(
              tilePadding: const EdgeInsetsDirectional.only(start: 8),
              title: Text('اللي خلص (${fmt(done.length)})', style: TextStyle(fontSize: 13, color: s.muted)),
              children: [for (final t in done) task(t)],
            ),
          Align(alignment: AlignmentDirectional.centerStart, child: Padding(padding: const EdgeInsetsDirectional.only(start: 8, top: 4), child: FilledButton(onPressed: _addTask, child: const Text('➕ ضيف متابعة')))),
        ]),
      ),
    ]);
  }

  Future<void> _addHim() async {
    final p = await addCustomer(context, phone: localPhone(phone.replaceAll(RegExp(r'\D'), '')));
    if (p == null || !mounted) return;
    setState(() {
      phone = p;
      error = null;
      missing = false;
    });
    _load();
  }

  @override
  Widget build(BuildContext context) {
    if (!Me.I.can('crm')) return const PlanLocked(title: '👤 ملف الزبون', what: 'زبايني');
    final f = d;
    Widget body;
    if (f != null) {
      body = RefreshIndicator(onRefresh: _load, child: _file(context, f));
    } else if (missing) {
      body = Items([
        EmptyState('مفيش زبون بالرقم ده عندك.', icon: '👤', action: Column(children: [
          Ltr(localPhone(phone.replaceAll(RegExp(r'\D'), '')), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
          const SizedBox(height: 4),
          Text('أول ما يكلّمك على الواتساب أو يعمل أوردر، هتلاقيله ملف هنا.', textAlign: TextAlign.center, style: TextStyle(color: Sb.of(context).muted)),
          const SizedBox(height: 14),
          FilledButton(onPressed: _addHim, child: const Text('➕ ضيف زبون')),
        ])),
      ]);
    } else if (error != null) {
      body = ErrorState(
          message: errText(error!),
          onRetry: () {
            setState(() => error = null);
            _load();
          });
    } else {
      body = const Center(child: CircularProgressIndicator());
    }
    return SbPage(title: '👤 ملف الزبون', body: body);
  }

  Widget _file(BuildContext context, Json f) {
    final s = Sb.of(context);
    final name = f.s('name');
    final ch = f.ss('ch').map((k) => crChannels[k] ?? '').join();
    final orders = f.ls('orderList'), events = f.ls('events'), chat = f.ls('chat');
    final groups = f.ss('groups');
    final tags = <Widget>[
      for (final g in groups)
        if (crGroups[g] != null) CrBadge('${crGroups[g]!.i} ${crGroups[g]!.n}'),
      if (f.s('wait').isNotEmpty) CrBadge('🔔 مستني: ${f.s('wait')}'),
      if (f.mOrNull('cart') != null && groups.contains('cart'))
        CrBadge('🛒 ${f.m('cart').s('items')}${f.m('cart').s('total').isNotEmpty ? ' · ${crAr(f.m('cart').s('total'))}' : ''}'),
    ];
    final stopped = f.b('stopped'), byOwner = f.b('stopByOwner');
    // a Messenger customer (no number): who, and until when an offer reaches him; the number's parts are left out
    final fb = f.b('fb');
    final fbLine = '📘 زبون كلّمك على الماسنجر${f.s('fbAt').isNotEmpty ? '، آخر رسالة منه ${crWhen(f.s('fbAt'))}' : ''}. '
        '${stopped ? 'بعت «وقف»، فمش هيوصله عروض.' : f.s('fbUntil').isNotEmpty ? 'تقدر تبعتله عرض لحد ${crTime(f.s('fbUntil'))} (فيسبوك بيسمح بس خلال 24 ساعة من آخر رسالة منه).' : 'عدّى 24 ساعة على آخر رسالة منه، فمش هيوصله عرض لحد ما يكتبلك تاني (ده شرط فيسبوك).'}';
    final kids = <Widget>[
      // who
      Row(children: [
        CrAvatar(name, f.s('phone'), size: 52),
        const SizedBox(width: 12),
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            InkWell(
              onTap: fb ? null : _name,
              borderRadius: BorderRadius.circular(8),
              child: Padding(
                padding: const EdgeInsets.symmetric(vertical: 2),
                child: Row(children: [
                  Flexible(
                    child: Text(name.isEmpty ? 'اكتب اسمه' : name,
                        style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700, color: name.isEmpty ? s.muted : s.ink), overflow: TextOverflow.ellipsis),
                  ),
                  if (!fb) ...[const SizedBox(width: 6), const Text('✏️', style: TextStyle(fontSize: 14))],
                ]),
              ),
            ),
            if (fb) Text('📘 ماسنجر', style: TextStyle(color: s.muted, fontSize: 13))
            else Text.rich(
              TextSpan(children: [
                WidgetSpan(alignment: PlaceholderAlignment.baseline, baseline: TextBaseline.alphabetic, child: Ltr(localPhone(f.s('phone')), style: TextStyle(color: s.muted, fontSize: 13))),
                if (f.s('city').isNotEmpty) TextSpan(text: ' · ${f.s('city')}'),
                if (f.s('firstOrder').isNotEmpty) TextSpan(text: ' · زبونك من ${date(f.s('firstOrder'))}'),
                if (ch.isNotEmpty) TextSpan(text: ' · $ch'),
              ]),
              style: TextStyle(color: s.muted, fontSize: 13, height: 1.5),
            ),
          ]),
        ),
      ]),
      if (fb) Note(crAr(fbLine), color: const Color(0xFF1877F2)),
      // his chat in «💬 محادثاتي» (the web's «افتح محادثته في محادثاتي»)
      if (fb && Me.I.can('inbox'))
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: FilledButton(
            onPressed: () => context.push('/m/chat?chan=fb&chat=${Uri.encodeQueryComponent(f.s('phone').replaceFirst('fb:', ''))}'),
            child: const Text('💬 افتح محادثته في محادثاتي'),
          ),
        ),
      if (!fb) Wrap(spacing: 8, runSpacing: 8, children: [
        TalkButton(f.s('phone')),   // «💬 كلّمه في محادثاتي» (the store's own number), when the inbox is open and WhatsApp linked
        FilledButton(onPressed: () => openWhatsApp(context, f.s('phone')), child: const Text('💬 واتساب')),
        OutlinedButton(onPressed: () => openUrl(context, 'tel:+${f.s('phone')}'), child: const Text('📞 اتصل')),
        OutlinedButton(onPressed: () => copyText(context, localPhone(f.s('phone')), 'الرقم اتنسخ'), child: const Text('📋 انسخ الرقم')),
      ]),
      if (f.s('risk').isNotEmpty) Note('⚠️ ${crAr(f.s('risk'))}\nأكّد معاه بمكالمة قبل ما تشحن، أو اطلب مصاريف الشحن مقدم.', color: s.err),
      _Nums([
        (fmt(f.i('orders')), f.i('orders') == 1 ? 'أوردر' : 'أوردرات', null),
        (fmt(f.n('spent').round()), 'اشترى بـ (${f.s('currency').isEmpty ? 'ج.م' : f.s('currency')})', null),
        (fmt(f.i('delivered')), 'اتسلم', f.i('delivered') > 0 ? s.ok : null),
        (fmt(f.i('returned')), 'رجع', f.i('returned') > 0 ? s.err : null),
      ]),
      if (tags.isNotEmpty) Wrap(spacing: 6, runSpacing: 6, children: tags),
      // the marks
      if (!fb) Wrap(spacing: 8, runSpacing: 4, children: [
        for (final k in crMarks.keys)
          FilterChip(
            showCheckmark: false,
            selected: f.s('mark') == k,
            label: Text(crMarks[k]!),
            onSelected: (_) => _save('note', {'mark': f.s('mark') == k ? '' : k}),
          ),
      ]),
      // the note
      if (!fb) Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Text('📝 ملاحظتك${noteSaved && note.text == savedNote ? ' · اتحفظت ✓' : ''}', style: const TextStyle(fontWeight: FontWeight.w600)),
        const SizedBox(height: 6),
        TextField(
          controller: note,
          minLines: 2,
          maxLines: 6,
          maxLength: 1000,
          decoration: const InputDecoration(hintText: 'أي حاجة تفتكرها عنه: مقاسه، ميعاد مناسب للتوصيل…'),
          onChanged: (_) => setState(() => noteSaved = false),
        ),
        if (note.text.trim() != savedNote.trim()) Align(alignment: AlignmentDirectional.centerStart, child: BusyButton('احفظ الملاحظة', onPressed: _note)),
      ]),
      _plus(context, f),
      // the three tabs
      Wrap(spacing: 8, runSpacing: 6, children: [
        for (final i in const [0, 1, 2])
          ChoiceChip(
            showCheckmark: false,
            selected: tab == i,
            onSelected: (_) => setState(() => tab = i),
            label: Text(
              '${const ['🧾 الأوردرات', '🕓 اللي حصل', '💬 كلامه'][i]}${[orders.length, events.length, chat.length][i] > 0 ? ' ${fmt([orders.length, events.length, chat.length][i])}' : ''}',
              style: TextStyle(fontWeight: tab == i ? FontWeight.w700 : FontWeight.w500, color: tab == i ? s.brand : s.ink),
            ),
          ),
      ]),
      if (tab == 0) ...[
        if (orders.isEmpty) _none(context, 'لسه مفيش أوردرات ليه.'),
        if (orders.isNotEmpty) PagedRows<Json>(key: const ValueKey('orders'), items: orders, sep: const SizedBox(height: 12), say: (n) => '${fmt(n)} أوردر', row: _order),
        if (!fb) Expand(
          key: ValueKey('log$logGen'),
          title: '➕ سجّل أوردر بإيدك',
          child: _logForm(context),
        ),
      ],
      if (tab == 1) ...[
        if (events.isEmpty) _none(context, 'لسه مفيش حاجة هنا: السلات والعروض و«بلّغني لما يرجع» وتأكيد الطلبات بتظهر هنا.'),
        if (events.isNotEmpty)
          PagedRows<Json>(
            key: const ValueKey('events'),
            items: events,
            sep: const SizedBox(height: 12),
            say: (n) => '${fmt(n)} حاجة',
            row: (context, e) => CardBox(
            padding: const EdgeInsets.all(12),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(crEvents[e.s('kind')] ?? '•', style: const TextStyle(fontSize: 18)),
              const SizedBox(width: 10),
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(crAr(e.s('title')), style: const TextStyle(fontWeight: FontWeight.w600)),
                  Text('${crWhen(e.s('at'))}${e.s('text').isNotEmpty ? ' · ${crAr(e.s('text'))}' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
                ]),
              ),
            ]),
            ),
          ),
      ],
      if (tab == 2) ...[
        if (chat.isEmpty) _none(context, fb ? 'مفيش رسايل ماسنجر معاه آخر 60 يوم.' : 'مفيش رسايل واتساب معاه آخر 60 يوم.'),
        for (final m in chat) _bubble(context, m),
        if (chat.isNotEmpty) Text(fb ? 'آخر رسايل الماسنجر (بتتحفظ 60 يوم).' : 'آخر رسايل الواتساب (بتتحفظ 60 يوم).', style: TextStyle(color: s.muted, fontSize: 12.5)),
      ],
      if (!fb) Divider(color: s.line),
      if (!fb) SwitchRow(
        title: 'ماتبعتلوش عروض ولا تذكيرات',
        sub: stopped
            ? (byOwner ? 'إنت وقّفت رسايله. المساعد لسه بيرد عليه لو كلّمك.' : 'هو اللي بعت «وقف»، فمينفعش نرجّعها غير لو هو طلب.')
            : 'العروض وتذكير السلة مش هيوصلوله. المساعد لسه بيرد عليه.',
        value: stopped,
        onChanged: stopBusy || (stopped && !byOwner) ? null : _stop,
      ),
      if (!fb) Align(alignment: AlignmentDirectional.centerStart, child: BusyButton('🗑️ امسح بياناته', danger: true, ghost: true, onPressed: _erase)),
    ];
    return Items(kids);
  }

  Widget _none(BuildContext context, String t) => Padding(
        padding: const EdgeInsets.symmetric(vertical: 14),
        child: Text(t, textAlign: TextAlign.center, style: TextStyle(color: Sb.of(context).muted, height: 1.6)),
      );

  Widget _order(BuildContext context, Json o) {
    final s = Sb.of(context);
    final st = o.s('status');
    final c = switch (st) { 'delivered' => s.ok, 'returned' => s.err, 'shipped' => s.info, 'cancelled' => s.muted, _ => s.warn };
    final mine = o.s('source') == 'hand' || o.s('source') == 'excel';
    return CardBox(
      padding: const EdgeInsets.all(12),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text.rich(TextSpan(children: [
                TextSpan(text: o.s('total').isNotEmpty ? crAr(o.s('total')) : 'أوردر'),
                if (o.s('name').isNotEmpty) ...[
                  const TextSpan(text: ' · '),
                  WidgetSpan(alignment: PlaceholderAlignment.baseline, baseline: TextBaseline.alphabetic, child: Ltr(o.s('name'), style: const TextStyle(fontWeight: FontWeight.w700))),
                ],
              ]), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
              const SizedBox(height: 2),
              Text('${date(o.s('at'))} · ${crSources[o.s('source')] ?? o.s('source')}${o.b('byHand') ? ' · حالته إنت حددتها' : ''}',
                  style: TextStyle(color: s.muted, fontSize: 12.5)),
              if (o.s('items').isNotEmpty) Text(o.s('items'), style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
            ]),
          ),
          const SizedBox(width: 8),
          OutlinedButton(
            onPressed: () => _status(o),
            style: OutlinedButton.styleFrom(foregroundColor: c, side: BorderSide(color: c.withValues(alpha: .5)), padding: const EdgeInsets.symmetric(horizontal: 10)),
            child: Row(mainAxisSize: MainAxisSize.min, children: [Text(crStatuses[st] ?? st), const Icon(Icons.expand_more_rounded, size: 18)]),
          ),
        ]),
        if (mine)
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: TextButton(onPressed: () => _unlog(o), style: TextButton.styleFrom(foregroundColor: s.err, padding: EdgeInsets.zero), child: const Text('امسحه')),
          ),
      ]),
    );
  }

  Widget _logForm(BuildContext context) {
    final dd = logDate;
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      TextField(
        controller: logTotal,
        keyboardType: const TextInputType.numberWithOptions(decimal: true),
        textDirection: TextDirection.ltr,
        maxLength: 12,
        decoration: const InputDecoration(labelText: 'المبلغ', hintText: '450', counterText: ''),
      ),
      const SizedBox(height: 10),
      Field(logItems, 'المنتج', hint: 'مثلًا: هودي أسود L', maxLength: 200),
      Row(children: [
        Expanded(
          child: OutlinedButton(
            onPressed: () async {
              final now = DateTime.now();
              final p = await showDatePicker(context: context, initialDate: dd ?? now, firstDate: DateTime(2010), lastDate: now, helpText: 'التاريخ');
              if (p != null) setState(() => logDate = p);
            },
            child: Text('📅 ${dd == null ? 'النهارده' : date(dd.toIso8601String())}'),
          ),
        ),
        const SizedBox(width: 8),
        Expanded(
          child: OutlinedButton(
            onPressed: () async {
              final v = await pickFrom<String>(context, title: 'الحالة', items: crStatuses.keys.toList(), selected: logStatus, label: (k) => crStatuses[k]!);
              if (v != null) setState(() => logStatus = v);
            },
            child: Text(crStatuses[logStatus]!),
          ),
        ),
      ]),
      const SizedBox(height: 10),
      Align(alignment: AlignmentDirectional.centerStart, child: BusyButton('سجّله', onPressed: _log)),
    ]);
  }

  Widget _bubble(BuildContext context, Json m) {
    final s = Sb.of(context);
    final me = m.b('me');
    return Align(
      alignment: me ? AlignmentDirectional.centerEnd : AlignmentDirectional.centerStart,
      child: ConstrainedBox(
        constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(context).width * .78),
        child: Container(
          padding: const EdgeInsets.fromLTRB(12, 8, 12, 6),
          decoration: BoxDecoration(
            color: me ? s.brand.withValues(alpha: .12) : s.card,
            borderRadius: BorderRadius.circular(14),
            border: Border.all(color: me ? s.brand.withValues(alpha: .3) : s.line),
          ),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Text(m.s('text'), style: const TextStyle(height: 1.5)),
            const SizedBox(height: 2),
            Text('${me ? (m.b('hand') ? 'إنت · ' : 'المساعد · ') : ''}${crWhen(m.s('at'))}', style: TextStyle(color: s.muted, fontSize: 11.5)),
          ]),
        ),
      ),
    );
  }
}

/// the four numbers of the file (orders, spent, delivered, returned)
class _Nums extends StatelessWidget {
  final List<(String, String, Color?)> cells;
  const _Nums(this.cells);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Row(children: [
      for (var i = 0; i < cells.length; i++) ...[
        if (i > 0) const SizedBox(width: 8),
        Expanded(
          child: Container(
            padding: const EdgeInsets.symmetric(vertical: 10, horizontal: 4),
            decoration: BoxDecoration(color: (cells[i].$3 ?? s.muted).withValues(alpha: .08), borderRadius: BorderRadius.circular(12)),
            child: Column(children: [
              FittedBox(fit: BoxFit.scaleDown, child: Text(cells[i].$1, style: TextStyle(fontSize: 19, fontWeight: FontWeight.w800, color: cells[i].$3 ?? s.ink))),
              Text(cells[i].$2, textAlign: TextAlign.center, maxLines: 2, style: TextStyle(color: s.muted, fontSize: 11.5, height: 1.3)),
            ]),
          ),
        ),
      ],
    ]);
  }
}
