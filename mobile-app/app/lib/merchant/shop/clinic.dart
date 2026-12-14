// «العيادة» (template meaad, ShopBooking.cs): the web's shop-admin/clinic.js on the phone.
//   /m/shop/bookings: «الحجوزات», tabs today / requests / upcoming / past / cancelled / all, search, 10 a page, and every move on a booking:
//   confirm, set or move its time, done, no-show, cancel with a reason, reopen, delete, the clinic's own note, a new booking.
//   The doctors and the booking settings open the dashboard's own pages (dashboard.html#shop/doctors | bookset).
//   GET  shop.ashx?a=book&view=list&tab=&q=&page= → {rows, total, page, pages, counts {today, upcoming, requests, unmarked}, today}
//        ?a=book&view=free&p=&id= → {mode time|turn|ask, days [{d, t, w, n, m, state open|full|off|closed|past|ask, hours, turn, times [{v, t}]}]}
//        ?a=book&view=docs → {docs [{id, name, hidden, visits [{id, n, price}]}], wa, ...}
//   POST {a: book, do: status {id, what confirm|move|done|noshow|cancel|reopen|delete, day, time, reason, force} | note {id, note} | add {...}}
//        answers {row, sent, wa, counts}; busy_time = «فيه حجز في الميعاد ده» → ask, then again with force
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import '../../ui/web_screen.dart';
import '../../features/wa/widgets.dart' show PageNav;
import 'common.dart';

const _stat = {'new': ('مستني تأكيدك', 'y'), 'ok': ('متأكد', 'ok'), 'done': ('تم الكشف', 'g'), 'noshow': ('ماحضرش', 'bad'), 'cancelled': ('ملغي', 'g')};
const _tabs = [('today', 'النهارده'), ('requests', 'طلبات من غير ميعاد'), ('upcoming', 'الجاية'), ('past', 'اللي فاتت'), ('cancelled', 'الملغية'), ('all', 'الكل')];

String whenOf(Json b) => b.s('timeText').isNotEmpty
    ? b.s('timeText')
    : b.i('turn') > 0
    ? 'الدور ${fmt(b.i('turn'))}'
    : b.s('period') == 'am'
    ? 'الصبح'
    : b.s('period') == 'pm'
    ? 'بعد الضهر'
    : 'من غير ميعاد';

String _today() {
  final n = DateTime.now();
  return '${n.year}-${n.month.toString().padLeft(2, '0')}-${n.day.toString().padLeft(2, '0')}';
}

/// the words of a shop's card on a clinic's screen (the web's word swap in clinic.js)
String clinicWords(String t) => t
    .replaceAll('متجرك', 'صفحة عيادتك')
    .replaceAll('المتجر', 'صفحة العيادة')
    .replaceAll('متجر', 'عيادة')
    .replaceAll('الزباين', 'المرضى')
    .replaceAll('الزبون', 'المريض')
    .replaceAll('منتجاتك وأوردراتك', 'بياناتك وحجوزاتك')
    .replaceAll('أوردراتك', 'حجوزاتك');

Widget? clinicCard(Widget? w) => w is RcCard ? RcCard(emoji: w.emoji, tone: w.tone, title: clinicWords(w.title), sub: w.sub == null ? null : clinicWords(w.sub!), action: w.action, onTap: w.onTap) : w;

/// a booking's POST; «فيه حجز في الميعاد ده» asks first, then goes on with force
Future<Json?> bookPost(BuildContext context, Json body) async {
  try {
    return await shopPost('book', body);
  } on ApiError catch (e) {
    if (e.code != 'busy_time' || !context.mounted) rethrow;
    if (!await confirm(context, title: 'فيه حجز في الميعاد ده', body: e.message, ok: 'أيوه، كمّل')) return null;
    return shopPost('book', {...body, 'force': true});
  }
}

/// after a move the patient hears it from the clinic's WhatsApp, or the message waits ready to send from the phone
Future<void> told(BuildContext context, Json? r, String done) async {
  if (r == null || !context.mounted) return;
  if (r.s('wa').isNotEmpty) {
    final send = await confirm(context, title: done, body: 'واتساب العيادة مش مربوط، فالرسالة مابتتبعتش للمريض لوحدها. ابعتها من موبايلك.', ok: 'ابعتها على الواتساب', cancel: 'بعدين');
    if (send && context.mounted) await openUrl(context, r.s('wa'));
    return;
  }
  toast(context, r.b('sent') ? '$done والمريض هيوصله رسالة على الواتساب.' : done);
}

// ---------------------------------------------------------------- «الحجوزات»

class BookingsScreen extends StatefulWidget {
  final String tab;
  const BookingsScreen({super.key, this.tab = ''});
  @override
  State<BookingsScreen> createState() => _BookingsScreenState();
}

class _BookingsScreenState extends State<BookingsScreen> {
  late String tab = widget.tab.isEmpty ? 'today' : widget.tab;
  String q = '';
  int page = 1;
  Json? data;
  Object? err;

  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() async {
    try {
      final r = await shopGet('book', {'view': 'list', 'tab': tab, 'q': q, 'page': '$page'});
      if (mounted)
        setState(() {
          data = r;
          err = null;
        });
    } catch (e) {
      if (mounted) setState(() => err = e);
    }
  }

  Future<void> again() async {
    ShopState.I.load().catchError((Object _) => <String, dynamic>{});
    await load();
  }

  @override
  Widget build(BuildContext context) {
    final c = data?.m('counts') ?? const <String, dynamic>{};
    final rows = data?.ls('rows') ?? const <Json>[];
    return SbPage(
      title: 'الحجوزات',
      actions: [IconButton(tooltip: 'قفل يوم', icon: const Icon(Icons.event_busy_outlined), onPressed: () => openWeb(context, 'dashboard.html#shop/bookset', 'إعدادات الحجز'))],
      fab: FloatingActionButton.extended(onPressed: () => _add(), icon: const Icon(Icons.add_rounded), label: const Text('حجز جديد')),
      body: Column(
        children: [
          const SizedBox(height: 8),
          Chips<String>(
            values: [for (final t in _tabs) t.$1],
            selected: tab,
            label: (v) => _tabs.firstWhere((t) => t.$1 == v).$2,
            count: (v) => v == 'requests'
                ? c.i('requests')
                : v == 'today'
                ? c.i('today')
                : 0,
            onSelect: (v) {
              setState(() {
                tab = v;
                page = 1;
                data = null;
              });
              load();
            },
          ),
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 8, 16, 0),
            child: SearchBox(
              hint: 'اسم المريض، موبايله، أو رقم الحجز',
              onChanged: (v) {
                q = v;
                page = 1;
                load();
              },
            ),
          ),
          Expanded(
            child: err != null && data == null
                ? ErrorState(message: errText(err!), onRetry: load)
                : data == null
                ? const Center(child: CircularProgressIndicator())
                : RefreshIndicator(
                    onRefresh: load,
                    child: Items([
                      if (c.i('unmarked') > 0 && tab != 'past')
                        RcCard(
                          emoji: '🕑',
                          tone: 'y',
                          title: plural(c.i('unmarked'), 'حجز فات ميعاده ومستني تقول حضر ولا لأ', 'حجزين فات ميعادهم', 'حجوزات فات ميعادها', 'حجز فات ميعاده'),
                          onTap: () {
                            setState(() {
                              tab = 'past';
                              page = 1;
                              data = null;
                            });
                            load();
                          },
                        ),
                      if (rows.isEmpty)
                        EmptyState(
                          q.isNotEmpty
                              ? 'مفيش حجز بالبحث ده'
                              : tab == 'requests'
                              ? 'مفيش طلبات مستنية'
                              : tab == 'today'
                              ? 'مفيش حجوزات النهارده'
                              : 'مفيش حجوزات هنا',
                          icon: '📅',
                        ),
                      for (final b in rows) _Card(b: b, onAct: (what) => act(b, what)),
                      PageNav(
                        page: data!.i('page'),
                        pages: data!.i('pages'),
                        total: data!.i('total'),
                        say: (n) => plural(n, 'حجز واحد', 'حجزين', 'حجوزات', 'حجز'),
                        onGo: (p) {
                          setState(() => page = p);
                          load();
                        },
                      ),
                    ]),
                  ),
          ),
        ],
      ),
    );
  }

  Future<void> act(Json b, String what) async {
    try {
      Json? r;
      switch (what) {
        case 'move':
          if (b.i('p') == 0) return toast(context, 'الدكتور ده اتمسح. الغي الحجز وسجّله من جديد عند دكتور تاني.', error: true);
          final f = await pickWhen(
            context,
            p: b.i('p'),
            id: b.i('id'),
            day: b.s('day'),
            title: b.s('time').isNotEmpty || b.i('turn') > 0 ? 'غيّر الميعاد' : 'حدد ميعاد',
            head: '${b.s('name')} · ${b.s('doctor')}',
          );
          if (f == null || !mounted) return;
          r = await bookPost(context, {'do': 'status', 'id': b.i('id'), 'what': 'move', 'day': f.day, 'time': f.time});
          if (mounted) await told(context, r, 'اتحدد الميعاد ✅');
        case 'cancel':
          final why = await prompt(
            context,
            title: 'إلغاء الحجز',
            body: '${b.s('name')} · ${b.s('doctor')} · ${b.s('dayText')} · ${whenOf(b)}',
            label: 'السبب (بيوصل للمريض، اختياري)',
            hint: 'مثلًا: الدكتور عنده ظرف طارئ',
            ok: 'الغي الحجز',
            danger: true,
            maxLength: 200,
          );
          if (why == null || !mounted) return;
          r = await bookPost(context, {'do': 'status', 'id': b.i('id'), 'what': 'cancel', 'reason': why});
          if (mounted) await told(context, r, 'اتلغى.');
        case 'note':
          final n = await prompt(context, title: 'ملاحظة على الحجز', label: 'ليك ولفريقك بس، المريض مابيشوفهاش', initial: b.s('staffNote'), multiline: true, maxLength: 400, ok: 'احفظ');
          if (n == null) return;
          await shopPost('book', {'do': 'note', 'id': b.i('id'), 'note': n});
          if (mounted) toast(context, 'اتحفظ ✅');
        case 'delete':
          if (!await confirm(context, title: 'تمسح الحجز ده خالص؟', ok: 'امسحه', danger: true)) return;
          await shopPost('book', {'do': 'status', 'id': b.i('id'), 'what': 'delete'});
          if (mounted) toast(context, 'اتمسح');
        default:
          if (what == 'noshow' && !await confirm(context, title: 'تسجّل إن المريض ماحضرش؟', ok: 'أيوه')) return;
          if (!mounted) return;
          r = await bookPost(context, {'do': 'status', 'id': b.i('id'), 'what': what});
          if (mounted) await told(context, r, what == 'confirm' ? 'اتأكد ✅' : 'اتحفظ ✅');
      }
      await again();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  // ---------- «حجز جديد» ----------
  Future<void> _add() async {
    try {
      final r = await shopGet('book', {'view': 'docs'});
      final list = r.ls('docs').where((x) => !x.b('hidden')).toList();
      if (!mounted) return;
      if (list.isEmpty) {
        toast(context, 'ضيف دكتور الأول.');
        openWeb(context, 'dashboard.html#shop/doctors', 'الدكاترة');
        return;
      }
      final done = await Navigator.of(context).push<Json>(MaterialPageRoute(builder: (_) => _NewBooking(docs: list)));
      if (done != null && mounted) {
        await told(context, done, 'اتسجّل الحجز ✅');
        await again();
      }
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }
}

class _Card extends StatelessWidget {
  final Json b;
  final void Function(String) onAct;
  const _Card({required this.b, required this.onAct});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final status = b.s('status');
    final timed = b.s('time').isNotEmpty || b.i('turn') > 0;
    final future = b.s('day').isNotEmpty && b.s('day').compareTo(_today()) > 0;
    final st = status == 'new' && !timed ? ('طلب حجز', 'y') : _stat[status] ?? (status, 'g');
    Widget btn(String a, String t, {bool main = false}) => main ? FilledButton(onPressed: () => onAct(a), child: Text(t)) : OutlinedButton(onPressed: () => onAct(a), child: Text(t));
    final acts = <Widget>[
      if (status == 'new') timed ? btn('confirm', 'أكّد الحجز', main: true) : btn('move', 'حدد ميعاد', main: true),
      if (status == 'ok' && !future) ...[btn('done', 'تم الكشف', main: true), btn('noshow', 'ماحضرش')],
      if ((status == 'new' && timed) || status == 'ok') btn('move', 'غيّر الميعاد'),
      if (status == 'new' || status == 'ok') btn('cancel', 'الغي') else btn('reopen', 'رجّعه'),
      if (status == 'cancelled' || b.b('test')) btn('delete', 'امسحه'),
      btn('note', b.s('staffNote').isNotEmpty ? 'عدّل ملاحظتك' : 'ملاحظة'),
    ];
    final what = [b.s('doctor'), if (b.s('spec').isNotEmpty) b.s('spec'), b.s('visit'), if (b.n('price') > 0) money(b.n('price'))].join(' · ');
    return CardBox(
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Text(whenOf(b), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15.5)),
              const SizedBox(width: 8),
              Expanded(
                child: Text(b.s('dayText'), style: TextStyle(color: s.muted, fontSize: 13)),
              ),
              Pill(st.$1, color: toneColor(context, st.$2)),
            ],
          ),
          const SizedBox(height: 8),
          Row(
            children: [
              Expanded(
                child: Text(b.s('name'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
              ),
              if (b.b('test')) const Pill('تجربة'),
              if (b.b('late')) ...[const SizedBox(width: 6), Pill('حضر ولا لأ؟', color: toneColor(context, 'y'))],
            ],
          ),
          Row(
            children: [
              InkWell(
                onTap: () => openUrl(context, 'tel:${b.s('phone')}'),
                child: Text(
                  b.s('phone'),
                  textDirection: TextDirection.ltr,
                  style: TextStyle(color: s.brand, fontWeight: FontWeight.w600),
                ),
              ),
              const SizedBox(width: 14),
              InkWell(
                onTap: () => openWhatsApp(context, b.s('phone')),
                child: Text(
                  'واتساب',
                  style: TextStyle(color: s.ok, fontWeight: FontWeight.w600),
                ),
              ),
            ],
          ),
          const SizedBox(height: 4),
          Text(what),
          if (b.s('note').isNotEmpty)
            Padding(
              padding: const EdgeInsets.only(top: 4),
              child: Text('«${b.s('note')}»', style: TextStyle(color: s.muted)),
            ),
          if (b.s('staffNote').isNotEmpty)
            Padding(
              padding: const EdgeInsets.only(top: 4),
              child: Text('ملاحظتك: ${b.s('staffNote')}', style: TextStyle(color: s.brand)),
            ),
          if (b.s('alert').isNotEmpty)
            Padding(
              padding: const EdgeInsets.only(top: 4),
              child: Text('⚠️ ${b.s('alert')}', style: TextStyle(color: s.err)),
            ),
          const SizedBox(height: 4),
          Hint('حجز رقم ${fmt(b.i('no'))} · من ${b.s('sourceText')} · ${ago(b.s('created'))}'),
          const SizedBox(height: 10),
          Btns(acts),
        ],
      ),
    );
  }
}

// ---------------------------------------------------------------- picking a day and a time

class When {
  String day, time, period;
  When(this.day, {this.time = '', this.period = ''});
}

/// the doctor's free days and times (?view=free); null = closed without a pick
Future<When?> pickWhen(BuildContext context, {required int p, int id = 0, String day = '', required String title, String head = ''}) async {
  final r = await shopGet('book', {'view': 'free', 'p': '$p', if (id > 0) 'id': '$id'});
  if (!context.mounted) return null;
  return showModalBottomSheet<When>(
    context: context,
    isScrollControlled: true,
    builder: (c) => _WhenSheet(data: r, day: day, title: title, head: head),
  );
}

class _WhenSheet extends StatefulWidget {
  final Json data;
  final String day, title, head;
  const _WhenSheet({required this.data, required this.day, required this.title, required this.head});
  @override
  State<_WhenSheet> createState() => _WhenSheetState();
}

class _WhenSheetState extends State<_WhenSheet> {
  late final days = widget.data.ls('days');
  late final mode = widget.data.s('mode');
  late When f = When(_first());
  final own = TextEditingController();

  String _first() {
    if (widget.day.isNotEmpty && days.any((x) => x.s('d') == widget.day)) return widget.day;
    final open = days.where((x) => x.s('state') == 'open' || x.s('state') == 'ask').firstOrNull;
    return open?.s('d') ?? (days.isNotEmpty ? days.first.s('d') : _today());
  }

  @override
  void dispose() {
    own.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final d = days.where((x) => x.s('d') == f.day).firstOrNull;
    const why = {'full': 'مليان', 'off': 'مش شغال', 'closed': 'إجازة', 'past': 'خلص'};
    String note(Json x) =>
        why[x.s('state')] ??
        (mode == 'turn'
            ? 'الدور ${fmt(x.i('turn'))}'
            : mode == 'time'
            ? plural(x.l('times').length, 'ميعاد واحد', 'ميعادين', 'مواعيد', 'ميعاد')
            : '');
    return SafeArea(
      child: Padding(
        padding: EdgeInsets.fromLTRB(16, 8, 16, 16 + MediaQuery.of(context).viewInsets.bottom),
        child: SingleChildScrollView(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(widget.title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
              if (widget.head.isNotEmpty) Hint(widget.head),
              const SizedBox(height: 12),
              const Text('اليوم', style: TextStyle(fontWeight: FontWeight.w600)),
              const SizedBox(height: 6),
              SizedBox(
                height: 78,
                child: ListView(
                  scrollDirection: Axis.horizontal,
                  children: [
                    for (final x in days.take(30))
                      Padding(
                        padding: const EdgeInsetsDirectional.only(end: 8),
                        child: InkWell(
                          borderRadius: BorderRadius.circular(12),
                          onTap: () => setState(() => f = When(x.s('d'))),
                          child: Container(
                            width: 74,
                            padding: const EdgeInsets.symmetric(vertical: 6),
                            decoration: BoxDecoration(
                              color: x.s('d') == f.day ? s.brand.withValues(alpha: .12) : null,
                              borderRadius: BorderRadius.circular(12),
                              border: Border.all(color: x.s('d') == f.day ? s.brand : s.line),
                            ),
                            child: Column(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                Text(x.s('w'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
                                Text('${fmt(x.i('n'))} ${x.s('m')}', style: const TextStyle(fontSize: 12.5)),
                                Text(note(x), style: TextStyle(fontSize: 11.5, color: why.containsKey(x.s('state')) ? s.err : s.muted)),
                              ],
                            ),
                          ),
                        ),
                      ),
                  ],
                ),
              ),
              const SizedBox(height: 12),
              if (mode == 'time') ...[
                const Text('الميعاد', style: TextStyle(fontWeight: FontWeight.w600)),
                const SizedBox(height: 6),
                if (d != null && d.l('times').isNotEmpty)
                  Wrap(
                    spacing: 8,
                    runSpacing: 8,
                    children: [
                      for (final t in d.ls('times'))
                        ChoiceChip(
                          label: Text(t.s('t')),
                          selected: f.time == t.s('v'),
                          onSelected: (_) => setState(() {
                            f.time = t.s('v');
                            own.clear();
                          }),
                        ),
                    ],
                  )
                else
                  const Hint('مفيش مواعيد فاضية في اليوم ده. تقدر تكتب ميعاد بنفسك.'),
                const SizedBox(height: 10),
                OutlinedButton.icon(onPressed: _ownTime, icon: const Icon(Icons.schedule_rounded), label: Text(own.text.isEmpty ? 'أو اختار ميعاد بنفسك' : 'ميعادك: ${own.text}')),
              ] else if (mode == 'turn')
                Hint(
                  d != null && d.s('state') == 'open'
                      ? 'هياخد الدور رقم ${fmt(d.i('turn'))}${d.s('hours').isNotEmpty ? ' (${d.s('hours')})' : ''}'
                      : 'اليوم ده مش متاح للمرضى، ولو حجزت فيه هياخد الدور اللي بعده.',
                )
              else ...[
                const Text('الوقت (اختياري)', style: TextStyle(fontWeight: FontWeight.w600)),
                const SizedBox(height: 6),
                Seg<String>(items: const [('', 'أي وقت'), ('am', 'الصبح'), ('pm', 'بعد الضهر')], value: f.period, onChanged: (v) => setState(() => f.period = v)),
                const SizedBox(height: 8),
                OutlinedButton.icon(onPressed: _ownTime, icon: const Icon(Icons.schedule_rounded), label: Text(f.time.isEmpty ? 'أو ميعاد محدد' : 'ميعاد محدد: ${f.time}')),
              ],
              const SizedBox(height: 16),
              FilledButton(
                onPressed: () {
                  if (mode == 'time' && f.time.isEmpty) return toast(context, 'اختار الميعاد.', error: true);
                  Navigator.pop(context, f);
                },
                child: const Text('تمام'),
              ),
            ],
          ),
        ),
      ),
    );
  }

  Future<void> _ownTime() async {
    final t = await showTimePicker(context: context, initialTime: const TimeOfDay(hour: 17, minute: 0));
    if (t == null) return;
    final v = '${t.hour.toString().padLeft(2, '0')}:${t.minute.toString().padLeft(2, '0')}';
    setState(() {
      f.time = v;
      own.text = v;
    });
  }
}

// ---------------------------------------------------------------- «حجز جديد»

class _NewBooking extends StatefulWidget {
  final List<Json> docs;
  const _NewBooking({required this.docs});
  @override
  State<_NewBooking> createState() => _NewBookingState();
}

class _NewBookingState extends State<_NewBooking> {
  late Json doc = widget.docs.first;
  late int visit = doc.ls('visits').firstOrNull?.i('id') ?? 0;
  When? when;
  String mode = '';
  final name = TextEditingController(), phone = TextEditingController(), note = TextEditingController();

  @override
  void dispose() {
    name.dispose();
    phone.dispose();
    note.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final visits = doc.ls('visits');
    return SbPage(
      title: 'حجز جديد',
      body: Items([
        FormCard(
          title: 'الدكتور والزيارة',
          children: [
            OutlinedButton(
              onPressed: () async {
                final d = await pickFrom<Json>(context, title: 'الدكتور', items: widget.docs, label: (x) => x.s('name'), selected: doc);
                if (d != null)
                  setState(() {
                    doc = d;
                    visit = d.ls('visits').firstOrNull?.i('id') ?? 0;
                    when = null;
                  });
              },
              child: Text('الدكتور: ${doc.s('name')}'),
            ),
            if (visits.length > 1)
              Seg<int>(items: [for (final v in visits) (v.i('id'), '${v.s('n')} · ${money(v.n('price'))}')], value: visit, onChanged: (v) => setState(() => visit = v))
            else if (visits.isNotEmpty)
              Hint('${visits.first.s('n')} · ${money(visits.first.n('price'))}'),
          ],
        ),
        FormCard(
          title: 'الميعاد',
          children: [
            OutlinedButton.icon(
              onPressed: () async {
                final r = await shopGet('book', {'view': 'free', 'p': '${doc.i('id')}'});
                if (!context.mounted) return;
                final w = await showModalBottomSheet<When>(
                  context: context,
                  isScrollControlled: true,
                  builder: (c) => _WhenSheet(data: r, day: when?.day ?? '', title: 'اختار اليوم والميعاد', head: doc.s('name')),
                );
                if (w != null)
                  setState(() {
                    when = w;
                    mode = r.s('mode');
                  });
              },
              icon: const Icon(Icons.event_rounded),
              label: Text(
                when == null
                    ? 'اختار اليوم والميعاد'
                    : '${when!.day}${when!.time.isNotEmpty
                          ? ' · ${when!.time}'
                          : when!.period == 'am'
                          ? ' · الصبح'
                          : when!.period == 'pm'
                          ? ' · بعد الضهر'
                          : ''}',
              ),
            ),
          ],
        ),
        FormCard(
          title: 'المريض',
          children: [
            Field(name, 'اسم المريض', maxLength: 80),
            Field(phone, 'موبايله', hint: '01xxxxxxxxx', keyboard: TextInputType.phone, dir: TextDirection.ltr, maxLength: 20),
            Field(note, 'ملاحظة (اختياري)', maxLength: 400),
          ],
        ),
        BusyButton(
          'سجّل الحجز',
          expand: true,
          onPressed: () async {
            final w = when;
            if (w == null) throw ApiError(400, 'day', 'اختار اليوم.');
            final r = await bookPost(context, {
              'do': 'add',
              'p': doc.i('id'),
              'v': visit,
              'day': w.day,
              'time': w.time,
              'period': w.period,
              'kind': mode == 'time'
                  ? 'time'
                  : mode == 'turn'
                  ? 'turn'
                  : 'ask',
              'name': name.text.trim(),
              'phone': phone.text.trim(),
              'note': note.text.trim(),
            });
            if (r != null && context.mounted) Navigator.pop(context, r);
          },
        ),
      ]),
    );
  }
}

// ---------------------------------------------------------------- the clinic's home (app.js V.home → SB.clinicHome)

/// what the clinic's home shows under its head: what waits, today's numbers, and the way to every page
class ClinicHome extends StatefulWidget {
  final Json st;
  final Future<void> Function(String) onGo;
  const ClinicHome({super.key, required this.st, required this.onGo});
  @override
  State<ClinicHome> createState() => _ClinicHomeState();
}

class _ClinicHomeState extends State<ClinicHome> {
  Json? today;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void didUpdateWidget(ClinicHome old) {
    super.didUpdateWidget(old);
    if (!identical(old.st, widget.st)) _load();
  }

  Future<void> _load() async {
    try {
      final r = await shopGet('book', {'view': 'list', 'tab': 'today'});
      if (mounted) setState(() => today = r);
    } catch (_) {}
  }

  Future<void> go(String path) async {
    await widget.onGo(path);
    _load();
  }

  void web(String view, String title) => openWeb(context, 'dashboard.html#shop/$view', title);

  @override
  Widget build(BuildContext context) {
    final st = widget.st;
    final c = today?.m('counts') ?? const <String, dynamic>{};
    final rows = today?.ls('rows') ?? const <Json>[];
    final s = Sb.of(context);
    final wa = st.ls('steps').where((x) => x.s('k') == 'wa').firstOrNull;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (wa != null && !wa.b('done')) ...[
          RcCard(emoji: '📱', tone: 'y', title: 'اربط واتساب العيادة', sub: 'تأكيد الحجز والتذكير بيوصلوا للمريض منه. من غيره بنبعتلك الرسالة جاهزة تبعتها بنفسك.', onTap: () => go('/m/wa')),
          const SizedBox(height: 12),
        ],
        if (c.i('requests') > 0) ...[
          RcCard(
            emoji: '📩',
            tone: 'y',
            title: plural(c.i('requests'), 'طلب حجز مستني ميعاد', 'طلبين حجز مستنيين ميعاد', 'طلبات حجز مستنية ميعاد', 'طلب حجز مستني ميعاد'),
            sub: 'كلّم المريض وحدد له ميعاد.',
            onTap: () => go('/m/shop/bookings?tab=requests'),
          ),
          const SizedBox(height: 12),
        ],
        if (c.i('unmarked') > 0) ...[
          RcCard(
            emoji: '🕑',
            tone: 'y',
            title: plural(c.i('unmarked'), 'حجز فات ميعاده ومستني تقول حضر ولا لأ', 'حجزين فات ميعادهم', 'حجوزات فات ميعادها', 'حجز فات ميعاده'),
            onTap: () => go('/m/shop/bookings?tab=past'),
          ),
          const SizedBox(height: 12),
        ],
        FormCard(
          title: 'الحجوزات',
          children: [
            KpiGrid([
              Kpi(label: 'النهارده', value: fmt(c.i('today')), onTap: () => go('/m/shop/bookings?tab=today')),
              Kpi(label: 'الجاية', value: fmt(c.i('upcoming')), onTap: () => go('/m/shop/bookings?tab=upcoming')),
              Kpi(label: 'طلبات من غير ميعاد', value: fmt(c.i('requests')), onTap: () => go('/m/shop/bookings?tab=requests')),
            ]),
            if (today != null && rows.isEmpty) const Hint('مفيش حجوزات النهارده.'),
            for (final b in rows.take(5))
              InkWell(
                onTap: () => go('/m/shop/bookings?tab=today'),
                child: Padding(
                  padding: const EdgeInsets.symmetric(vertical: 4),
                  child: Row(
                    children: [
                      SizedBox(
                        width: 92,
                        child: Text(whenOf(b), style: const TextStyle(fontWeight: FontWeight.w700)),
                      ),
                      Expanded(child: Text('${b.s('name')} · ${b.s('doctor')}', maxLines: 1, overflow: TextOverflow.ellipsis)),
                      Pill((_stat[b.s('status')] ?? (b.s('status'), 'g')).$1, color: toneColor(context, (_stat[b.s('status')] ?? ('', 'g')).$2)),
                    ],
                  ),
                ),
              ),
            FilledButton(onPressed: () => go('/m/shop/bookings'), child: const Text('كل الحجوزات')),
          ],
        ),
        const SizedBox(height: 16),
        Section(
          title: 'العيادة',
          children: [
            _Row(icon: Icons.event_note_outlined, title: 'الحجوزات', n: c.i('requests'), onTap: () => go('/m/shop/bookings')),
            _Row(icon: Icons.medical_services_outlined, title: 'الدكاترة', sub: 'المواعيد والأسعار وأنواع الزيارة', onTap: () => web('doctors', 'الدكاترة')),
            _Row(icon: Icons.category_outlined, title: 'التخصصات', onTap: () => go('/m/categories')),
            _Row(icon: Icons.tune_rounded, title: 'إعدادات الحجز', sub: 'التأكيد، التذكير، رقم التنبيه، الإجازات', onTap: () => web('bookset', 'إعدادات الحجز')),
          ],
        ),
        const SizedBox(height: 16),
        Section(
          title: 'تصميم الصفحة',
          children: [
            _Row(icon: Icons.palette_outlined, title: 'شكل الصفحة', sub: 'اللوجو، الألوان، أول الصفحة', onTap: () => go('/m/shop-look')),
            _Row(icon: Icons.description_outlined, title: 'صفحات المعلومات', onTap: () => go('/m/shop-pages')),
          ],
        ),
        const SizedBox(height: 16),
        Section(
          title: 'الإعدادات',
          children: [
            _Row(icon: Icons.local_hospital_outlined, title: 'بيانات العيادة', sub: 'الاسم، التليفون، العنوان', onTap: () => web('info', 'بيانات العيادة')),
            _Row(icon: Icons.groups_outlined, title: 'الفريق', onTap: () => go('/m/team')),
          ],
        ),
        const SizedBox(height: 8),
        Hint('صفحة العيادة: ${st.s('url')}', color: s.muted),
      ],
    );
  }
}

class _Row extends StatelessWidget {
  final IconData icon;
  final String title;
  final String? sub;
  final int n;
  final VoidCallback onTap;
  const _Row({required this.icon, required this.title, this.sub, this.n = 0, required this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      onTap: onTap,
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 12),
      child: Row(
        children: [
          Icon(icon, color: s.brand, size: 22),
          const SizedBox(width: 12),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(title, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 15)),
                if (sub != null) Text(sub!, style: TextStyle(color: s.muted, fontSize: 12.5)),
              ],
            ),
          ),
          CountDot(n),
          Icon(Icons.chevron_left_rounded, color: s.muted),
        ],
      ),
    );
  }
}

/// a route helper for shop/routes.dart
Widget bookingsRoute(GoRouterState s) => BookingsScreen(tab: s.uri.queryParameters['tab'] ?? '');
