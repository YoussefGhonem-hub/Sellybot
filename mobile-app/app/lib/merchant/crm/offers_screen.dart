// «📣 ابعت عرض» (dashboard.html's offers panel, api/offers.ashx → Offers.cs): /m/offers, in the web's three tabs (/m/offers?tab=list):
//   «عرض جديد» = the offer going out now (→ /m/offers/<id>), the three steps, who it can reach and «✍️ اكتب العرض» (→ /m/offers/new);
//   «قايمتك» = the owner's number list (POST ?action=add {text, consent} / ?action=import multipart file+consent / ?action=remove {phone} /
//   ?action=clear {source:"all"}) and «💬 اسأل زباين المسنجر والإنستجرام عن رقمهم» (?action=ask {enabled});
//   «اللي بعتها» = the past offers as cards (→ /m/offers/<id>). The offer going out shows on every tab.
// Every POST answers with the whole state again.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/files.dart';
import '../../ui/kit.dart';
import '../channels/chat_kit.dart';
import 'common.dart';
import 'offers_common.dart';
import 'paged_rows.dart';

class OffersScreen extends StatefulWidget {
  final String? tab;
  const OffersScreen({super.key, this.tab});
  @override
  State<OffersScreen> createState() => _OffersScreenState();
}

class _OffersScreenState extends State<OffersScreen> with WidgetsBindingObserver, OffersPoll<OffersScreen> {
  Json? bc;
  Object? error;
  bool askBusy = false;

  @override
  void initState() {
    super.initState();
    startPoll();
    _load();
  }

  @override
  void dispose() {
    stopPoll();
    super.dispose();
  }

  @override
  bool get wantPoll => bc?.mOrNull('current')?.s('status') == 'sending';

  @override
  Future<void> pollLoad() => _load(quiet: true);

  Future<void> _load({bool quiet = false}) async {
    try {
      final r = await loadOffers();
      if (!mounted) return;
      setState(() {
        bc = r;
        error = null;
      });
      schedulePoll();
    } catch (e) {
      if (!mounted) return;
      if (bc == null) {
        setState(() => error = e);
      } else if (!quiet) {
        toast(context, errText(e), error: true);
      }
    }
  }

  Future<bool> _post(String action, Json body, [String? ok]) async {
    try {
      final r = asJson(await Api.I.post('offers.ashx', body, q: {'action': action}));
      if (!mounted) return true;
      setState(() => bc = r);
      if (ok != null) toast(context, ok);
      schedulePoll();
      return true;
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
      return false;
    }
  }

  Future<void> _open(String path) async {
    await context.push(path);
    if (mounted) _load(quiet: true);
  }

  Future<void> _ask(bool want) async {
    setState(() => askBusy = true);
    await _post('ask', {'enabled': want}, want ? 'المساعد هيسأل زباين المسنجر والإنستجرام عن رقمهم ✅' : 'اتقفل السؤال');
    if (mounted) setState(() => askBusy = false);
  }

  Future<void> _clear() async {
    final total = bc!.m('list').i('total');
    if (!await confirm(context, title: 'تمسح كل الأرقام اللي في قايمتك (${fmt(total)})؟', body: 'اللي كلّموك على الواتساب هيفضلوا في «كل اللي كلّموك».', ok: 'امسحهم', cancel: 'سيبهم', danger: true)) return;
    await _post('clear', {'source': 'all'}, 'القايمة اتمسحت');
  }

  Future<void> _addNumbers() async {
    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (_) => _AddNumbers(onState: (r) {
        if (mounted) setState(() => bc = r);
      }),
    );
  }

  @override
  Widget build(BuildContext context) {
    if (!Me.I.can('broadcast')) return const PlanLocked(title: '📣 ابعت عرض', what: 'ابعت عرض');
    final x = bc;
    if (x == null) {
      return SbPage(
        title: '📣 ابعت عرض',
        body: error == null
            ? const Center(child: CircularProgressIndicator())
            : ErrorState(
                message: errText(error!),
                onRetry: () {
                  setState(() => error = null);
                  _load();
                }),
      );
    }
    return PfPage(
      title: '📣 ابعت عرض',
      tab: widget.tab,
      onRefresh: _load,
      tabs: [
        ('new', 'عرض جديد', (context) => _newTab(context, x)),
        ('list', 'قايمتك', (context) => _listTab(context, x)),
        ('sent', 'اللي بعتها', (context) => _sentTab(context, x)),
      ],
    );
  }

  /// what shows on top of every tab: why it can't send yet, and the offer going out now
  List<Widget> _top(Json bc) {
    final cur = bc.mOrNull('current');
    return [
      if (bcNeed(bc) != null) NeedBar(bc),
      if (cur != null) OfferNowCard(bc: bc, cur: cur, onTap: () => _open('/m/offers/${cur.i('id')}')),
    ];
  }

  /// «عرض جديد»: the three steps, who it can reach now, and «✍️ اكتب العرض»
  List<Widget> _newTab(BuildContext context, Json bc) {
    final s = Sb.of(context);
    final au = bc.m('audiences');
    Widget step(int n, String title, String sub) => Padding(
          padding: const EdgeInsets.symmetric(vertical: 6),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Container(
              width: 30,
              height: 30,
              alignment: Alignment.center,
              decoration: BoxDecoration(shape: BoxShape.circle, gradient: LinearGradient(colors: [s.brand, s.brand2])),
              child: Text(fmt(n), style: const TextStyle(color: Colors.white, fontWeight: FontWeight.w800)),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
              ]),
            ),
          ]),
        );
    return [
      const PfLead('ابعت عرض أو خبر جديد لزباينك على الواتساب من رقم متجرك، وعلى التيليجرام من بوت متجرك، ومعاه صورة لو تحب.'),
      ..._top(bc),
      CardBox(
        padding: const EdgeInsets.fromLTRB(16, 12, 16, 16),
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          step(1, 'اكتب العرض', 'لحد 900 حرف، ومعاه صورة لو تحب، و«اسم الزبون» بيتكتب مكانه اسمه'),
          step(2, 'العرض يروح لمين؟', 'اختار واحدة أو أكتر، والرقم اللي في أكتر من واحدة بيوصله مرة واحدة'),
          step(3, 'شوفه وابعته', 'شوف شكله زي ما هيوصل، وجرّبه على رقمك، وبعدين ابعته'),
          const SizedBox(height: 10),
          FilledButton.icon(
            onPressed: () => _open('/m/offers/new'),
            style: FilledButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
            icon: const Icon(Icons.edit_outlined, size: 20),
            label: const Text('اكتب العرض', style: TextStyle(fontSize: 16)),
          ),
        ]),
      ),
      Section(title: '👥 تقدر تبعت لمين دلوقتي', children: [
        StatRow([
          (au.i('wa'), 'كلّموك على الواتساب', true),
          (au.i('orders'), 'عملوا أوردرات', false),
          (au.i('list'), 'في قايمتك', false),
        ]),
        if (bc.b('telegram') || bc.b('messenger'))
          StatRow([
            if (bc.b('telegram')) (au.i('tg'), 'على التيليجرام', false),
            if (bc.b('messenger')) (au.i('fb'), 'على الماسنجر آخر 24 ساعة', false),
          ]),
      ]),
    ];
  }

  /// «اللي بعتها»: the last 10 offers that ended, as cards
  List<Widget> _sentTab(BuildContext context, Json bc) {
    final hist = bc.ls('history');
    return [
      const PfLead('آخر 10 عروض خلصت: وصلت لكام، ومين ماوصلهوش، ومين بعت «وقف». دوس على أي عرض تشوف تفاصيله.'),
      ..._top(bc),
      if (hist.isEmpty)
        EmptyState('لسه مبعتش عروض. أول عرض تبعته هيظهر هنا، بعدد اللي وصلهم واللي ماوصلهمش.',
            icon: '📣', action: Builder(builder: (context) => FilledButton(onPressed: () => pfGo(context, 'new'), child: const Text('اكتب أول عرض'))))
      else
        for (final h in hist) _HistCard(h: h, onTap: () => _open('/m/offers/${h.i('id')}')),
    ];
  }

  /// «قايمتك»: the owner's own numbers, and asking Messenger / Instagram customers for theirs
  List<Widget> _listTab(BuildContext context, Json bc) {
    final s = Sb.of(context);
    final li = bc.m('list'), bs = li.m('bySource');
    final rows = li.ls('recent');
    final ask = bc.m('ask');
    final aw = <String>[
      if (ask.b('on') && !ask.b('linked')) 'ℹ️ لسه مش رابط صفحة المسنجر أو حساب الإنستجرام. اربطهم من «🔗 ربط بحساباتك ← مسنجر وإنستجرام».',
      if (ask.b('on') && !bc.b('service')) 'ℹ️ السؤال بيتسأل بس لما واتساب متجرك يكون شغال مع باقتك، عشان العروض هتوصلهم عليه.',
    ];
    return [
      ..._top(bc),
      // the owner's own list
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          const Text('📒 قايمتك', style: TextStyle(fontWeight: FontWeight.w700, fontSize: 16)),
          const SizedBox(height: 2),
          Text('أرقام زباينك اللي عندك برّه Sellybot: اكتبها أو ارفعها من ملف Excel، وابعتلهم العروض مع الباقيين.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
          const SizedBox(height: 10),
          StatRow([
            (li.i('total'), 'رقم في قايمتك', true),
            (bs.i('manual') + bs.i('excel'), 'ضفتهم انت', false),
            (bs.i('messenger') + bs.i('instagram'), 'من المسنجر والإنستجرام', false),
          ]),
          const SizedBox(height: 10),
          Align(alignment: AlignmentDirectional.centerStart, child: FilledButton(onPressed: _addNumbers, child: const Text('➕ ضيف لقايمتي'))),
          if (rows.isNotEmpty) ...[
            const SizedBox(height: 10),
            Expand(
              title: '📋 الأرقام اللي في قايمتك',
              sub: li.i('total') > rows.length ? 'بنعرض آخر ${fmt(rows.length)} رقم اتضافوا من ${fmt(li.i('total'))}' : numsN(rows.length),
              // the last 100 added, 10 a page (newest first: a new number takes the list back to page 1)
              child: PagedRows<Json>(
                items: rows,
                idOf: (r) => r.s('phone'),
                say: numsN,
                row: (context, r) => Padding(
                    padding: const EdgeInsets.symmetric(vertical: 2),
                    child: Row(children: [
                      Ltr(localPhone(r.s('phone')), style: const TextStyle(fontWeight: FontWeight.w700)),
                      const SizedBox(width: 8),
                      Expanded(child: Text(r.s('name'), maxLines: 1, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 13))),
                      Pill(bcSources[r.s('source')] ?? r.s('source')),
                      IconButton(
                        tooltip: 'شيله من القايمة',
                        visualDensity: VisualDensity.compact,
                        onPressed: () => _post('remove', {'phone': r.s('phone')}, 'اتشال من قايمتك'),
                        icon: Icon(Icons.close_rounded, size: 19, color: s.muted),
                      ),
                    ]),
                  ),
              ),
            ),
          ],
          if (li.i('total') > 0)
            Align(
              alignment: AlignmentDirectional.centerEnd,
              child: TextButton(onPressed: _clear, style: TextButton.styleFrom(foregroundColor: s.err), child: const Text('امسح القايمة كلها')),
            ),
        ]),
      ),
      // Messenger / Instagram: ask for the customer's WhatsApp number
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          SwitchRow(
            title: '💬 اسأل زباين المسنجر والإنستجرام عن رقمهم',
            sub: 'بعد ما المساعد يرد على زبون، يسأله مرة واحدة بس: «تحب يوصلك جديدنا وعروضنا على الواتساب؟». الزبون يدوس على رقمه (فيسبوك بيعرضهوله جاهز) أو يكتبه، فيتضاف لقايمتك بموافقته.',
            value: ask.b('on'),
            onChanged: askBusy ? null : _ask,
          ),
          const SizedBox(height: 6),
          StatRow([(ask.i('asked'), 'زبون اتسأل', false), (ask.i('yes'), 'ساب رقمه', true), (ask.i('no'), 'قال لأ', false)]),
          if (aw.isNotEmpty) ...[const SizedBox(height: 8), warnLines(context, aw)],
        ]),
      ),
    ];
  }
}

class _HistCard extends StatelessWidget {
  final Json h;
  final VoidCallback onTap;
  const _HistCard({required this.h, required this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final k = h.m('counts');
    final sent = k.i('sent') + k.i('delivered'), total = h.i('total');
    final line = 'اتبعتت لـ ${fmt(sent)} من ${fmt(total)}${k.i('delivered') > 0 ? ' · وصلت ${fmt(k.i('delivered'))}' : ''}'
        '${k.i('failed') > 0 ? ' · ماوصلتش ${fmt(k.i('failed'))}' : ''}${k.i('stopped') > 0 ? ' · بعتوا «وقف» ${fmt(k.i('stopped'))}' : ''}';
    return CardBox(
      onTap: onTap,
      child: Row(children: [
        Expanded(
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
            // the web's .bc-hc: status and when, the first lines, a bar of how many it reached, the numbers, its audiences
            Row(children: [
              Pill(bcStatuses[h.s('status')] ?? h.s('status'), color: h.s('status') == 'done' ? s.ok : s.muted),
              const SizedBox(width: 8),
              Expanded(child: Text('${ago(h.s('createdAt'))}${h.b('image') ? ' · 📷 بصورة' : ''}', style: TextStyle(color: s.muted, fontSize: 12.5))),
            ]),
            const SizedBox(height: 6),
            Text(h.s('text').trim(), maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w600, height: 1.5)),
            const SizedBox(height: 8),
            ClipRRect(
              borderRadius: BorderRadius.circular(99),
              child: LinearProgressIndicator(value: total > 0 ? (sent / total).clamp(0.0, 1.0) : 0, minHeight: 7, backgroundColor: s.soft, color: s.ok),
            ),
            const SizedBox(height: 6),
            Text(line, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
            if (h.ss('audience').isNotEmpty) ...[
              const SizedBox(height: 6),
              Wrap(spacing: 6, runSpacing: 6, children: [for (final a in h.ss('audience')) Pill(bcAudName(a))]),
            ],
          ]),
        ),
        Icon(Icons.chevron_left_rounded, color: s.muted),
      ]),
    );
  }
}

/// «➕ ضيف لقايمتي»: typed numbers or an Excel / CSV file, with the owner's consent
class _AddNumbers extends StatefulWidget {
  final ValueChanged<Json> onState;
  const _AddNumbers({required this.onState});
  @override
  State<_AddNumbers> createState() => _AddNumbersState();
}

class _AddNumbersState extends State<_AddNumbers> {
  String mode = 'type';
  final nums = TextEditingController();
  ({List<int> bytes, String name})? file;
  bool consent = false, busy = false, good = false;
  String msg = '';

  @override
  void dispose() {
    nums.dispose();
    super.dispose();
  }

  String _added(Json a) {
    if (a.isEmpty) return '';
    var t = a.i('added') > 0 ? '✅ اتضاف ${plural(a.i('added'), 'رقم جديد', 'رقمين جداد', 'أرقام جديدة', 'رقم جديد')} لقايمتك.' : 'مفيش أرقام جديدة.';
    if (a.i('already') > 0) t += ' ${numsN(a.i('already'))} كانوا موجودين قبل كده.';
    if (a.i('stopped') > 0) t += ' ${numsN(a.i('stopped'))} بعتوا «وقف» قبل كده، فمش هيوصلهم عروض.';
    if (a.i('bad') > 0) t += ' ${plural(a.i('bad'), 'سطر واحد', 'سطرين', 'سطور', 'سطر')} فيهم أرقام مش مفهومة واتسابوا.';
    return t;
  }

  void _say(String t, bool ok) {
    if (!mounted) return;
    setState(() {
      msg = t;
      good = ok;
    });
  }

  Future<void> _go() async {
    if (!consent) {
      _say('علّم على «الناس دي زباين متجري ووافقوا…» الأول.', false);
      return;
    }
    Json r;
    setState(() {
      busy = true;
      msg = '';
    });
    try {
      if (mode == 'type') {
        final t = nums.text.trim();
        if (t.isEmpty) {
          _say('اكتب الأرقام الأول، كل رقم في سطر.', false);
          return;
        }
        r = asJson(await Api.I.post('offers.ashx', {'text': t, 'consent': true}, q: {'action': 'add'}));
        nums.clear();
      } else {
        final f = file;
        if (f == null) {
          _say('اختار الملف الأول.', false);
          return;
        }
        final ext = f.name.split('.').last.toLowerCase();
        r = asJson(await Api.I.multipart('offers.ashx',
            q: {'action': 'import'},
            fields: {'consent': '1'},
            files: {'file': (bytes: f.bytes, name: f.name, mime: ext == 'xlsx' ? 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' : ext == 'csv' ? 'text/csv' : 'text/plain')}));
        file = null;
      }
      widget.onState(r);
      _say(_added(r.m('added')), true);
    } catch (e) {
      _say(errText(e), false);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: EdgeInsets.fromLTRB(20, 4, 20, 20 + MediaQuery.viewInsetsOf(context).bottom),
      child: SingleChildScrollView(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, mainAxisSize: MainAxisSize.min, children: [
          Row(children: [
            const Expanded(child: Text('📒 ضيف لقايمتك', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700))),
            IconButton(tooltip: 'اقفل', onPressed: busy ? null : () => Navigator.pop(context), icon: const Icon(Icons.close_rounded)),
          ]),
          SegmentedButton<String>(
            showSelectedIcon: false,
            segments: const [ButtonSegment(value: 'type', label: Text('✍️ اكتب الأرقام')), ButtonSegment(value: 'file', label: Text('📄 ارفع ملف Excel'))],
            selected: {mode},
            onSelectionChanged: busy
                ? null
                : (v) => setState(() {
                      mode = v.first;
                      msg = '';
                    }),
          ),
          const SizedBox(height: 12),
          if (mode == 'type')
            TextField(
              controller: nums,
              minLines: 4,
              maxLines: 10,
              keyboardType: TextInputType.multiline,
              decoration: const InputDecoration(hintText: 'كل رقم في سطر، والاسم جنبه لو تحب:\n01001234567 أحمد\n01112345678 - منى'),
            )
          else
            OutlinedButton(
              onPressed: busy
                  ? null
                  : () async {
                      final f = await pickFile(context, exts: ['xlsx', 'csv', 'txt'], maxMB: 5);
                      if (f != null && mounted) setState(() => file = (bytes: f.bytes, name: f.name));
                    },
              style: OutlinedButton.styleFrom(padding: const EdgeInsets.all(14)),
              child: Column(children: [
                Text(file == null ? '📄 اختار ملف Excel (.xlsx) أو CSV' : '📄 ${file!.name}', textAlign: TextAlign.center, style: const TextStyle(fontWeight: FontWeight.w600)),
                const SizedBox(height: 4),
                Text('الأرقام في أي عمود، والاسم جنبها لو موجود. صف العناوين اللي فوق عادي، ولو Excel شال الصفر من أول الرقم بنرجّعه.',
                    textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 12, height: 1.5)),
              ]),
            ),
          const SizedBox(height: 6),
          CheckRow(title: 'الناس دي زباين متجري، ووافقوا يوصلهم رسايل منه.', value: consent, onChanged: busy ? null : (v) => setState(() => consent = v)),
          if (msg.isNotEmpty) ...[const SizedBox(height: 6), Note(crAr(msg), color: good ? s.ok : s.err)],
          const SizedBox(height: 12),
          FilledButton(onPressed: busy ? null : _go, child: Text(busy ? '⏳ …' : '➕ ضيف لقايمتي')),
        ]),
      ),
    );
  }
}
