// Phase 7: «سيرفر الواتساب», api/wa-admin.ashx (WhatsAppAdminHandler in WhatsApp.cs, WaBridge.cs), the same as admin.html's
// data-page="wa". In tabs since 2026-12-04 (the user: too much on one page), like the web's #waTabs:
//   «📱 الأرقام»       the bar on top (the server down / numbers that lost their phone), «متاجر مستنية رقم» with their ticket (10 a page, ?wpage=),
//                      «الأرقام على السيرفر» 10 a page from the server (?page=&f=&q= on every call, so every answer is the page on
//                      screen), the kind with its count (مربوط / مستني QR / اتفصل / خدمته خلصت / من غير متجر) and the search;
//                      assign {instance, storeId}, delete {instance} (a free number only), and «فك» = unassign {instance, logout, tell}:
//                      the admin reads the WhatsApp message its owner gets from Sellybot's number first (GET unlink-preview&instance=)
//                      and may take it off without it («شيله من غير رسالة» = tell:false)
//   «📜 سجل الفك»      unlinks.dart (WaUnlinks.cs): every number taken off a store, what it had, the message, and now
//   «⚙️ السيرفر»       (the prices too; short so the three tabs fit a phone) the address and the secret (POST bridge {url, secret}; an empty secret keeps the saved one), «🔌 جرّب الاتصال»
//                      (bridge-test), «حالة السيرفر» (WaBridge.WatchJson, every 3 minutes), the prices (settings {price} / {multiPrice});
//                      «السيرفر التاني» (2026-12-13): POST bridge2 {url, secret} (an empty url takes it out, after asking; a secret only
//                      when it isn't the first one's), bridge2-test, and its state (watch.second). A number on it shows «السيرفر التاني».
// Every POST answers with the whole state, shown as it is (like renderWa). The QR is never shown here: the owner scans it.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import '../shops/page_top.dart';
import 'unlinks.dart';
import 'widgets.dart';

/// a number's state on the server, in the web's words (WB_ST): its colour and its text
const _states = {
  'WORKING': ('ok', 'مربوط ✅'),
  'SCAN_QR_CODE': ('warn', 'مستني مسح الـ QR'),
  'STARTING': ('warn', 'بيبدأ…'),
  'LOGGED_OUT': ('err', 'اتفصل من الموبايل'),
  'DISCONNECTED': ('warn', 'الاتصال فاصل، بيرجع لوحده'),
  'FAILED': ('err', 'واتساب رفضه'),
  'STOPPED': ('', 'مستني صاحب المتجر يطلب الـ QR'),
};

/// the numbers' kinds (WhatsAppAdminHandler.Kinds), in the web's #waF order and words
const _kinds = {'all': 'الكل', 'linked': 'مربوط', 'waiting': 'مستني QR', 'lost': 'اتفصل', 'ended': 'خدمته خلصت', 'nostore': 'من غير متجر'};

Color _tone(Sb s, String k) => k == 'ok' ? s.ok : k == 'warn' ? s.warn : k == 'err' ? s.err : s.muted;

/// "من ٥ دقيقة" (or "—" when it never happened), like wbAgo on the web
String _ago(String iso) => iso.isEmpty ? '—' : ago(iso);

class WaScreen extends StatefulWidget {
  const WaScreen({super.key});
  @override
  State<WaScreen> createState() => _WaScreenState();
}

class _WaScreenState extends State<WaScreen> with SingleTickerProviderStateMixin {
  final key = GlobalKey<LoadViewState<Json>>();
  late final tabs = TabController(length: 3, vsync: this);

  /// the state an action answered with (newer than what LoadView loaded; cleared by the next load)
  Json? fresh;

  /// «جرّب الاتصال»'s result: only POST bridge / bridge-test give it, so it stays until the next try
  Json? test;

  /// the line under the form (the web's #wbMsg)
  String msg = '';
  bool msgOk = false;

  /// the second server's «جرّب الاتصال» and the line under its form (the web's #wb2Result / #wb2Msg)
  Json? test2;
  String msg2 = '';
  bool msg2Ok = false;

  /// the numbers' page, kind and search (the web's waPage / waF / #waQ), sent with every call
  int page = 1;
  String f = 'all', q = '';

  /// «متاجر مستنية رقم»: 10 a page from the server with its own page (?wpage=, the web's waWPage), sent with every call too
  int wpage = 1;
  final waitingKey = GlobalKey();

  /// the tabs' counts: every number on the server, every number in «سجل الفك»
  int nAll = 0, nLog = 0;

  /// bumped after a «فك» so «سجل الفك» loads again
  int logStamp = 0;

  final scroll = ScrollController();
  final url = TextEditingController(), secret = TextEditingController(), price = TextEditingController(), multi = TextEditingController();
  final url2 = TextEditingController(), secret2 = TextEditingController();
  final _was = <TextEditingController, String>{};

  @override
  void dispose() {
    tabs.dispose();
    scroll.dispose();
    for (final c in [url, secret, price, multi, url2, secret2]) {
      c.dispose();
    }
    super.dispose();
  }

  Map<String, String> get _qs => {'page': '$page', 'f': f, 'q': q, 'wpage': '$wpage'};

  /// a field takes the server's value unless the admin has typed something else in it since ([force]: the one just saved)
  void _set(TextEditingController c, String v, {bool force = false}) {
    if (force || c.text == (_was[c] ?? '')) c.text = v;
    _was[c] = v;
  }

  void _fill(Json d, {TextEditingController? saved}) {
    _set(url, d.m('bridge').s('url'), force: saved == url);
    _set(url2, d.m('bridge').s('url2'), force: saved == url2);
    _set(price, d.i('price') > 0 ? '${d.i('price')}' : '', force: saved == price);
    _set(multi, d.i('multiPrice') > 0 ? '${d.i('multiPrice')}' : '', force: saved == multi);
  }

  /// the page, the kind and the counts as the server answered them (it moves a page that is past the end back)
  void _took(Json d) {
    page = d.i('page', 1);
    if (_kinds.containsKey(d.s('f'))) f = d.s('f');
    nAll = d.i('all');
    nLog = d.i('unlinks');
    wpage = d.i('waitingPage', 1);
  }

  Future<Json> _load() async {
    final d = asJson(await Api.I.get('wa-admin.ashx', q: _qs));
    if (mounted) {
      setState(() {
        fresh = null;
        _took(d);
      });
    }
    _fill(d);
    return d;
  }

  /// POST ?action=…: the answer is the whole page again (the numbers' page, kind and search with it)
  Future<Json> _post(String action, Json body, {TextEditingController? saved}) async {
    final d = asJson(await Api.I.post('wa-admin.ashx', body, q: {'action': action, ..._qs}));
    if (mounted) {
      setState(() {
        fresh = d;
        _took(d);
        if (d.has('test')) test = d.m('test');
        if (d.has('test2')) test2 = d.m('test2');
      });
      _fill(d, saved: saved);
    }
    Badges.I.refresh();
    return d;
  }

  /// another page / kind / search: loaded with the old list still on screen (LoadView keeps it while it loads)
  void _list({int? toPage, String? kind, String? search}) {
    setState(() {
      if (kind != null) f = kind;
      if (search != null) q = search;
      page = toPage ?? 1;
    });
    key.currentState?.reload();
    if (scroll.hasClients) scroll.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
  }

  /// another page of «متاجر مستنية رقم»: its top comes back into view when it is above the screen
  Future<void> _waitingPage(int p) async {
    setState(() => wpage = p);
    await key.currentState?.reload();
    pageTop(waitingKey);
  }

  void _say(String text, [bool ok = false]) => setState(() {
        msg = text;
        msgOk = ok;
      });

  Future<void> _saveBridge(Json d) async {
    _say('');
    final sec = secret.text.trim();
    if (sec.isEmpty && !d.m('bridge').b('secretSet')) {
      _say('الصق المفتاح الأول.');
      return;
    }
    try {
      final r = await _post('bridge', {'url': url.text.trim(), 'secret': sec}, saved: url);
      secret.clear();
      final ok = r.m('test').b('ok');
      if (mounted) _say(ok ? '✓ اتحفظ، والاتصال شغال.' : 'اتحفظ. بس الاتصال فيه مشكلة، شوف التفاصيل تحت.', ok);
    } catch (e) {
      if (mounted) _say(errText(e));
    }
  }

  Future<void> _test() async {
    setState(() {
      msg = '';
      test = null;
    });
    try {
      await _post('bridge-test', {});
    } catch (e) {
      if (mounted) _say(errText(e));
    }
  }

  void _say2(String text, [bool ok = false]) => setState(() {
        msg2 = text;
        msg2Ok = ok;
      });

  /// the second server: save (an empty address takes it out, after asking)
  Future<void> _saveBridge2(Json d) async {
    _say2('');
    final u = url2.text.trim(), had = d.m('bridge').s('url2').isNotEmpty;
    if (u.isEmpty && !had) {
      _say2('اكتب عنوان السيرفر التاني.');
      return;
    }
    if (u.isEmpty) {
      final go = await confirm(context, title: 'تشيل السيرفر التاني؟', body: 'الأرقام الجديدة هتروح كلها للسيرفر الأول تاني.', ok: 'شيله', cancel: 'سيبه', danger: true);
      if (!go) return;
    }
    try {
      final r = await _post('bridge2', {'url': u, 'secret': secret2.text.trim()}, saved: url2);
      secret2.clear();
      final ok = r.m('test2').b('ok');
      if (mounted) {
        if (u.isEmpty) setState(() => test2 = null);
        _say2(u.isEmpty ? '✓ اتشال السيرفر التاني.' : ok ? '✓ اتحفظ، والاتصال شغال.' : 'اتحفظ. بس الاتصال فيه مشكلة، شوف التفاصيل تحت.', u.isEmpty || ok);
      }
    } catch (e) {
      if (mounted) _say2(errText(e));
    }
  }

  Future<void> _test2() async {
    setState(() {
      msg2 = '';
      test2 = null;
    });
    try {
      await _post('bridge2-test', {});
    } catch (e) {
      if (mounted) _say2(errText(e));
    }
  }

  // (2026-12-05, like the web's .vtabs and the store pages' tabs) a line icon, the name, its count; keyed wa-tab-<part>
  Widget _tab(String k, IconData icon, String t, [int? n]) => Tab(
        key: ValueKey('wa-tab-$k'),
        child: Row(mainAxisSize: MainAxisSize.min, children: [Icon(icon, size: 18), const SizedBox(width: 6), Text(t), if (n != null) TabCount(n)]),
      );

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SbPage(
      title: 'سيرفر الواتساب',
      actions: [IconButton(tooltip: 'تحديث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
      bottom: TabBar(
        controller: tabs,
        isScrollable: true,
        tabAlignment: TabAlignment.start,
        labelColor: s.brand,
        unselectedLabelColor: s.muted,
        indicatorColor: s.brand,
        dividerColor: s.line,
        labelStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w700, fontSize: 14.5),
        unselectedLabelStyle: const TextStyle(fontFamily: 'Plex', fontWeight: FontWeight.w500, fontSize: 14.5),
        tabs: [
          _tab('nums', Icons.smartphone_outlined, 'الأرقام', nAll),
          _tab('log', Icons.history_rounded, 'سجل الفك', nLog),
          _tab('server', Icons.dns_outlined, 'السيرفر'),
        ],
      ),
      body: LoadView<Json>(
        key: key,
        load: _load,
        // each tab pulls to refresh on its own (a RefreshIndicator around the tabs never hears their lists)
        refresh: false,
        builder: (context, data, reload) {
          final d = fresh ?? data;
          return TabBarView(controller: tabs, children: [
            _numbersTab(context, d, reload),
            UnlinkLog(stamp: logStamp, onCount: (n) {
              if (n != nLog) setState(() => nLog = n);
            }),
            RefreshIndicator(
              onRefresh: reload,
              child: Items([
                ?_warn(context, d),
                _server(context, d),
                _health(context, d),
                _server2(context, d),
                _prices(context, d),
              ]),
            ),
          ]);
        },
      ),
    );
  }

  /// the bar on top of every page on the web (wbWarn): the server down, or numbers that lost their phone
  Widget? _warn(BuildContext context, Json d) {
    final s = Sb.of(context);
    final w = d.m('bridge').m('watch');
    final two = w.m('second');
    final hasTwo = d.m('bridge').s('url2').isNotEmpty;
    if (w.s('downSince').isNotEmpty) {
      return Note('سيرفر الواتساب${hasTwo ? ' الأول' : ''} مش بيرد ${ago(w.s('downSince'))}. رسايل الواتساب${hasTwo ? ' على الأرقام اللي عليه' : ''} مش بتوصل ومش بتطلع لحد ما يرجع.', color: s.err, icon: '📵');
    }
    if (hasTwo && two.s('downSince').isNotEmpty) {
      return Note('سيرفر الواتساب التاني مش بيرد ${ago(two.s('downSince'))}. رسايل الواتساب على الأرقام اللي عليه مش بتوصل ومش بتطلع لحد ما يرجع.', color: s.err, icon: '📵');
    }
    if (w.i('lost') > 0) return Note('${fmt(w.i('lost'))} رقم واتساب اتفصل من الموبايل. أصحاب المتاجر شايفين تنبيه يربطوه تاني بالـ QR.', color: s.warn, icon: '📵');
    return null;
  }

  // ---------- «📱 الأرقام» ----------
  Widget _numbersTab(BuildContext context, Json d, Future<void> Function() reload) {
    final waiting = d.ls('waiting'), c = d.m('counts');
    final ready = d.b('tokenSet') && d.s('error').isEmpty;
    return Column(children: [
      if (ready) ...[
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
          child: SearchBox(hint: 'اسم المتجر أو الرقم', initial: q, onChanged: (v) => _list(search: v)),
        ),
        Chips<String>(
          values: _kinds.keys.toList(),
          selected: f,
          label: (k) => _kinds[k]!,
          count: (k) => c.i(k),
          onSelect: (k) => _list(kind: k),
        ),
      ],
      Expanded(
        child: RefreshIndicator(
          onRefresh: reload,
          child: ListView(
            controller: scroll,
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.fromLTRB(16, 10, 16, 96),
            children: [
              if (_warn(context, d) case final w?) ...[w, const SizedBox(height: 12)],
              // two servers, one didn't answer: its numbers aren't in the list (d.warn)
              if (d.s('warn').isNotEmpty) ...[Note('${d.s('warn')}. أرقام السيرفر ده مش ظاهرة لحد ما يرد.', color: Sb.of(context).warn, icon: '⚠️'), const SizedBox(height: 12)],
              if (waiting.isNotEmpty) ...[_waiting(context, d, waiting), const SizedBox(height: 12)],
              ..._numbers(context, d),
              if (ready) PageNav(page: d.i('page', 1), pages: d.i('pages', 1), total: d.i('total'), say: (n) => '${fmt(n)} رقم', onGo: (p) => _list(toPage: p)),
            ],
          ),
        ),
      ),
    ]);
  }

  // ---------- «سيرفر الواتساب»: the address, the secret, «جرّب الاتصال» ----------
  Widget _server(BuildContext context, Json d) {
    final s = Sb.of(context);
    final set = d.m('bridge').b('secretSet');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('سيرفر الواتساب', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        Text('السيرفر بتاعنا اللي بيربط أرقام واتساب المتاجر. صاحب المتجر بيدوس «اربط واتساب المتجر» ويمسح الـ QR من لوحته، وسيلّي بيعمل الرقم على السيرفر لوحده.',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
        const SizedBox(height: 10),
        Wrap(spacing: 8, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
          set ? Pill('✓ المفتاح محفوظ (متشفّر)', color: s.ok) : Pill('لسه مفيش مفتاح', color: s.warn),
          Text(set ? 'الصق مفتاح جديد بس لو غيّرته على السيرفر.' : 'الصق المفتاح اللي اتعمل على السيرفر ودوس «حفظ».', style: TextStyle(color: s.muted, fontSize: 13)),
        ]),
        const SizedBox(height: 12),
        Field(url, 'عنوان السيرفر', hint: 'https://wa.sellybot.online', keyboard: TextInputType.url, dir: TextDirection.ltr),
        const SizedBox(height: 12),
        Field(secret, 'مفتاح السيرفر',
            hint: 'الصق المفتاح هنا',
            obscure: true,
            dir: TextDirection.ltr,
            helper: 'نفس المفتاح اللي في ملف الإعدادات على السيرفر (٣٢ حرف أو أكتر). بيتحفظ متشفّر ومحدش يقدر يقراه تاني. لو بتغيّر العنوان بس، سيبه فاضي.'),
        if (msg.isNotEmpty) ...[
          const SizedBox(height: 10),
          Text(msg, style: TextStyle(color: msgOk ? s.ok : s.err, fontWeight: FontWeight.w600, height: 1.5)),
        ],
        const SizedBox(height: 12),
        Wrap(spacing: 8, runSpacing: 8, children: [
          BusyButton('حفظ', onPressed: () => _saveBridge(d)),
          set ? BusyButton('🔌 جرّب الاتصال', ghost: true, onPressed: _test) : const OutlinedButton(onPressed: null, child: Text('🔌 جرّب الاتصال')),
        ]),
        if (test != null) ...[const SizedBox(height: 12), _testBox(context, test!)],
      ]),
    );
  }

  /// wbTestBox: the sum, then each of the 3 steps (reach / key / hook), then the version, the RAM and the numbers
  Widget _testBox(BuildContext context, Json t) {
    final s = Sb.of(context);
    final ok = t.b('ok');
    final c = ok ? s.ok : s.err;
    final rss = num.tryParse(t.s('rss')), max = num.tryParse(t.s('max'));
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(color: c.withValues(alpha: .08), borderRadius: BorderRadius.circular(14), border: Border.all(color: c.withValues(alpha: .35))),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(ok ? '✅ كله تمام: السيرفر شغال، والمفتاح صح، ورسايل الواتساب بتوصل لسيلّي.' : '⚠️ فيه مشكلة في الاتصال، التفاصيل تحت.',
            style: TextStyle(fontWeight: FontWeight.w700, color: c, height: 1.5)),
        for (final st in t.ls('steps'))
          Padding(
            padding: const EdgeInsets.only(top: 8),
            child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(st.b('ok') ? '✅' : '❌'),
              const SizedBox(width: 8),
              Expanded(child: Text(st.s('text'), style: const TextStyle(height: 1.5))),
            ]),
          ),
        if (ok && t.s('version').isNotEmpty)
          Padding(
            padding: const EdgeInsets.only(top: 8),
            child: Text(
              'نسخة السيرفر ${t.s('version')}'
              '${rss != null && rss > 0 ? ' · بيستخدم ${fmt(rss)} ميجا رام' : ''}'
              ' · ${fmt(num.tryParse(t.s('numbers')) ?? 0)} رقم من ${max == null ? '?' : fmt(max)}',
              style: TextStyle(color: s.muted, fontSize: 13),
            ),
          ),
      ]),
    );
  }

  // ---------- «حالة السيرفر» (WaBridge.WatchJson) ----------
  Widget _health(BuildContext context, Json d) {
    final s = Sb.of(context);
    final w = d.m('bridge').m('watch');
    final set = d.m('bridge').b('secretSet');
    final down = w.s('downSince');
    Widget v(String t, [Color? c]) => Text(t, textAlign: TextAlign.end, style: TextStyle(fontSize: 14.5, fontWeight: FontWeight.w600, color: c));
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('حالة السيرفر', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        Text('سيلّي بيكشف عليه لوحده كل ٣ دقايق، ولو وقع أو رقم اتفصل بيبلّغك هنا وعلى الواتساب.', style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
        const SizedBox(height: 8),
        if (!set)
          const InfoRow('الحالة', value: 'مستني المفتاح')
        else if (w.s('at').isEmpty)
          const InfoRow('الحالة', value: 'لسه ماتكشفش عليه (خلال ٣ دقايق)')
        else ...[
          InfoRow('الحالة',
              child: down.isNotEmpty
                  ? v('مش بيرد ${ago(down)}${w.s('error').isNotEmpty ? ' (${w.s('error')})' : ''}', s.err)
                  : v('شغال ✓', s.ok)),
          InfoRow('آخر كشف', value: _ago(w.s('at'))),
          if (w.s('okAt').isNotEmpty && down.isNotEmpty) InfoRow('آخر مرة كان شغال', value: _ago(w.s('okAt'))),
          InfoRow('الأرقام',
              child: v('${fmt(w.i('numbers'))}${w.i('max') > 0 ? ' من ${fmt(w.i('max'))}' : ''} (مربوط منهم ${fmt(w.i('linked'))})${w.i('lost') > 0 ? '، ${fmt(w.i('lost'))} اتفصل' : ''}', w.i('lost') > 0 ? s.err : null)),
          if (w.i('rss') > 0) InfoRow('الرام', value: '${fmt(w.i('rss'))} ميجا'),
          if (w.s('version').isNotEmpty) InfoRow('النسخة', value: w.s('version')),
        ],
      ]),
    );
  }

  // ---------- «السيرفر التاني» (WaBridge.cs Url2): the address, its own secret if any, «جرّب الاتصال», its state ----------
  Widget _server2(BuildContext context, Json d) {
    final s = Sb.of(context);
    final b = d.m('bridge');
    final has = b.s('url2').isNotEmpty;
    final w = b.m('watch').m('second');
    final down = w.s('downSince');
    Widget v(String t, [Color? c]) => Text(t, textAlign: TextAlign.end, style: TextStyle(fontSize: 14.5, fontWeight: FontWeight.w600, color: c));
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Text('السيرفر التاني', style: TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        Text('سيرفر واتساب تاني شغال جنب الأول. كل رقم جديد بيروح للسيرفر اللي فيه مكان أكتر، وكل رقم بيفضل على السيرفر اللي اتعمل عليه.',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
        const SizedBox(height: 12),
        Field(url2, 'عنوان السيرفر التاني', hint: 'https://wa2.sellybot.online', keyboard: TextInputType.url, dir: TextDirection.ltr),
        const SizedBox(height: 12),
        Field(secret2, 'مفتاحه، لو مختلف عن مفتاح السيرفر الأول',
            hint: 'سيبه فاضي لو نفس المفتاح',
            obscure: true,
            dir: TextDirection.ltr,
            helper: 'عشان تشيل السيرفر التاني: امسح العنوان ودوس «حفظ». مينفعش طول ما فيه أرقام متاجر عليه.'),
        if (msg2.isNotEmpty) ...[
          const SizedBox(height: 10),
          Text(msg2, style: TextStyle(color: msg2Ok ? s.ok : s.err, fontWeight: FontWeight.w600, height: 1.5)),
        ],
        const SizedBox(height: 12),
        Wrap(spacing: 8, runSpacing: 8, children: [
          BusyButton('حفظ', onPressed: () => _saveBridge2(d)),
          has && b.b('secretSet') ? BusyButton('🔌 جرّب الاتصال', ghost: true, onPressed: _test2) : const OutlinedButton(onPressed: null, child: Text('🔌 جرّب الاتصال')),
        ]),
        if (test2 != null) ...[const SizedBox(height: 12), _testBox(context, test2!)],
        const SizedBox(height: 14),
        const Text('حالة السيرفر التاني', style: TextStyle(fontSize: 15, fontWeight: FontWeight.w700)),
        const SizedBox(height: 6),
        if (!has)
          const InfoRow('الحالة', value: 'مفيش سيرفر تاني')
        else if (w.s('at').isEmpty)
          const InfoRow('الحالة', value: 'لسه ماتكشفش عليه (خلال ٣ دقايق)')
        else ...[
          InfoRow('الحالة', child: down.isNotEmpty ? v('مش بيرد ${ago(down)}${w.s('error').isNotEmpty ? ' (${w.s('error')})' : ''}', s.err) : v('شغال ✓', s.ok)),
          InfoRow('آخر كشف', value: _ago(w.s('at'))),
          if (w.s('okAt').isNotEmpty && down.isNotEmpty) InfoRow('آخر مرة كان شغال', value: _ago(w.s('okAt'))),
          InfoRow('الأرقام', value: '${fmt(w.i('numbers'))}${w.i('max') > 0 ? ' من ${fmt(w.i('max'))}' : ''} (مربوط منهم ${fmt(w.i('linked'))})'),
          if (w.i('rss') > 0) InfoRow('الرام', value: '${fmt(w.i('rss'))} ميجا'),
          if (w.s('version').isNotEmpty) InfoRow('النسخة', value: w.s('version')),
          InfoRow('المفتاح', value: w.b('ownSecret') ? 'مفتاح خاص بيه (متشفّر)' : 'نفس مفتاح السيرفر الأول'),
        ],
      ]),
    );
  }

  // ---------- the prices (settings {price} / {multiPrice}) ----------
  Widget _prices(BuildContext context, Json d) {
    final s = Sb.of(context);
    String typed(TextEditingController c) {
      final n = readNumber(c.text);
      // nothing / not a number: sent as typed, and the server says what's wrong
      return n == null ? c.text.trim() : (n == n.roundToDouble() ? '${n.round()}' : '$n');
    }

    Widget one(TextEditingController c, String label, String hint, String field, String done) => Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Expanded(child: Field(c, label, keyboard: TextInputType.number, suffix: 'ج.م', dir: TextDirection.ltr)),
            const SizedBox(width: 8),
            Padding(
              padding: const EdgeInsets.only(top: 6),
              child: BusyButton('حفظ', ghost: true, onPressed: () async {
                await _post('settings', {field: typed(c)}, saved: c);
                if (mounted) toast(this.context, done);
              }),
            ),
          ]),
          const SizedBox(height: 4),
          Text(hint, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
        ]);

    return Expand(
      title: 'الأسعار',
      sub: 'الخدمة ${money(d.n('price'))} في الشهر · الرقم ${money(d.n('multiPrice'))} لما يبقى أكتر من رقم',
      open: true,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        one(
            price,
            'سعر خدمة الواتساب في الشهر',
            'خدمة بيضيفها صاحب المتجر على أي باقة: بيعلّم عليها في طلب الباقة، أو بيطلبها لوحدها لو باقته شغالة، وتوافق عليها من «الطلبات». كل شهر مدفوع = ${fmt(d.i('days', 30))} يوم واتساب. الطلبات اللي اتبعتت قبل كده بتفضل بسعرها.',
            'price',
            'اتحفظ ✓ الطلبات الجديدة هتتحسب بالسعر ده'),
        const SizedBox(height: 14),
        one(
            multi,
            'سعر الرقم في الشهر لما المتجر يبقى عنده أكتر من رقم',
            'متجر عنده كذا رقم واتساب (موظفين على أرقام مختلفة) بيدفع السعر ده لكل رقم بدل سعر الرقم الواحد. ولو ضاف رقم وخدمته شغالة، بيدفع بس الأيام الباقية لحد تجديدها.',
            'multiPrice',
            'اتحفظ ✓ سعر الرقم لما يبقى أكتر من رقم'),
      ]),
    );
  }

  // ---------- «متاجر مستنية رقم»: the server was full when they asked ----------
  Widget _waiting(BuildContext context, Json d, List<Json> waiting) {
    final s = Sb.of(context);
    return Section(
      key: waitingKey,
      title: 'متاجر مستنية رقم',
      sub: 'السيرفر كان مليان لما طلبوا. لما يبقى فيه مكان، صاحب المتجر يدوس «جرّب تاني» في لوحته وهياخد رقم على طول.',
      children: [
        for (final x in waiting)
          CardBox(
            child: Row(children: [
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Wrap(spacing: 8, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
                    Text(x.s('store'), style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 15)),
                    if (x.b('extra')) Pill('رقم إضافي', color: s.brand),
                  ]),
                  Text(ago(x.s('at')), style: TextStyle(color: s.muted, fontSize: 12.5)),
                ]),
              ),
              OutlinedButton(
                onPressed: () => context.push(x.i('ticketId') > 0 ? '/tickets/${x.i('ticketId')}' : '/inbox?tab=tickets'),
                child: const Text('التذكرة'),
              ),
            ]),
          ),
        if (d.i('waitingPages', 1) > 1)
          PageNav(page: d.i('waitingPage', 1), pages: d.i('waitingPages', 1), total: d.i('waitingTotal'), say: (n) => '${fmt(n)} متجر', onGo: _waitingPage),
      ],
    );
  }

  // ---------- «الأرقام على السيرفر» (this page of them) ----------
  List<Widget> _numbers(BuildContext context, Json d) {
    if (!d.b('tokenSet')) return const [CardBox(child: EmptyState('احفظ عنوان السيرفر ومفتاحه الأول', icon: '🔑'))];
    if (d.s('error').isNotEmpty) return [CardBox(child: EmptyState(d.s('error'), icon: '⚠️'))];
    final list = d.ls('instances');
    if (list.isEmpty && d.i('all') > 0) return [CardBox(child: EmptyState('مفيش أرقام ${q.isNotEmpty ? 'بالاسم أو الرقم ده' : 'من النوع ده'}', icon: '🔍'))];
    if (list.isEmpty) return const [CardBox(child: EmptyState('مفيش أرقام على السيرفر لسه. أول ما صاحب متجر يدوس «اربط واتساب المتجر» هيظهر هنا.', icon: '📱'))];
    return [for (final i in list) Padding(padding: const EdgeInsets.only(bottom: 10), child: _number(context, d, i))];
  }

  Widget _number(BuildContext context, Json d, Json i) {
    final s = Sb.of(context);
    final status = i.s('status');
    final st = _states[status.toUpperCase()] ?? ('', status.isEmpty ? 'مش معروف' : status);
    final sid = i.i('storeId'), until = i.s('waUntil');
    return CardBox(
      key: ValueKey('wa-${i.s('id')}'),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(i.s('store').isEmpty ? 'رقم فاضي' : i.s('store'), style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15, color: sid > 0 ? s.ink : s.muted)),
              Text(i.s('id'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12)),
              if (i.i('server') == 2) Padding(padding: const EdgeInsets.only(top: 4), child: Pill('السيرفر التاني', color: s.brand)),
            ]),
          ),
          const SizedBox(width: 8),
          Flexible(child: Pill(st.$2, color: _tone(s, st.$1))),
        ]),
        const SizedBox(height: 6),
        InfoRow('الموبايل المربوط',
            child: Text(i.s('number').isEmpty ? '—' : '+${i.s('number')}', textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 14.5, fontWeight: FontWeight.w500))),
        // never had WhatsApp, no number yet: its free days start with the first number it links (WaAccount.FreeAvail)
        if (sid > 0 && i.b('freeAvail'))
          Padding(
            padding: const EdgeInsets.only(top: 4),
            child: Text('🎁 لسه ماربطش رقم، وأول ما يربطه بياخد ${_days(d.i('freeDays'))} واتساب ببلاش', style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
          )
        else if (sid > 0 && i['service'] == false)
          Padding(
            padding: const EdgeInsets.only(top: 4),
            child: Text('⏳ خدمة الواتساب خلصت${until.isNotEmpty ? ' يوم ${date(until)}' : ''}. لو مش هيجدد، فكّه واحذفه.', style: TextStyle(color: s.err, fontSize: 13, height: 1.5)),
          )
        else if (sid > 0 && until.isNotEmpty && !i.b('always'))
          Padding(
            padding: const EdgeInsets.only(top: 4),
            child: Text('${i.b('free') ? '🎁 الأيام المجانية لحد' : 'الخدمة لحد'} ${date(until)}', style: TextStyle(color: s.muted, fontSize: 13)),
          ),
        const SizedBox(height: 10),
        Wrap(spacing: 8, runSpacing: 8, children: [
          BusyButton(sid > 0 ? 'خصّصه لمتجر تاني' : 'خصّصه لمتجر', ghost: true, icon: Icons.storefront_rounded, onPressed: () => _assign(d, i)),
          if (sid > 0)
            BusyButton('فك', ghost: true, onPressed: () => _unassign(i))
          else
            BusyButton('احذفه', ghost: true, danger: true, onPressed: () => _delete(i)),
        ]),
      ]),
    );
  }

  Future<void> _assign(Json d, Json i) async {
    final cur = i.i('storeId');
    final pick = await pickStore(context, wa: d.ls('stores'), current: cur);
    if (pick == null || !mounted) return;
    final sid = pick.i('id');
    if (sid == cur) return;
    // like the web: asked only when the store has no WhatsApp service
    final w = pick.mOrNull('wa');
    if (w != null && !w.b('service')) {
      final go = await confirm(context, title: '${pick.s('name')} مش مشترك في خدمة الواتساب', body: 'المساعد مش هيرد على الرقم ده لحد ما يشترك.', ok: 'خصّصه برضه', cancel: 'لأ');
      if (!go) return;
    }
    await _post('assign', {'instance': i.s('id'), 'storeId': sid});
    if (mounted) toast(context, 'الرقم اتخصص للمتجر. صاحب المتجر هيلاقي الـ QR في لوحته.');
  }

  /// «فك» (the web's unassignWa): delete it from the server too?, then the message its owner gets from Sellybot's number
  /// (the user, 2026-12-04): read first, and «شيله من غير رسالة» takes it off without it. When it can't go now (no phone,
  /// «وقف», Sellybot's number down) the admin is told why, and it waits in «📜 سجل الفك» with «ابعتها تاني».
  Future<void> _unassign(Json i) async {
    final store = i.s('store');
    final logout = await askTwoWays(context,
        title: 'تحذف الرقم من السيرفر كمان؟',
        body: 'لو حذفته، الموبايل هيتفك والرقم هيتمسح. لو سبته هيفضل على السيرفر من غير متجر، وتقدر تخصّصه لمتجر تاني.',
        ok: 'احذفه',
        no: 'سيبه على السيرفر');
    if (logout == null || !mounted) return;
    Json? pv;
    try {
      pv = asJson(await Api.I.get('wa-admin.ashx', q: {'action': 'unlink-preview', 'instance': i.s('id')}));
    } catch (_) {}
    if (!mounted) return;
    var tell = true;
    if (pv != null && pv.s('to').isNotEmpty) {
      final ans = await askTwoWays(context,
          title: 'تشيل الرقم من «$store»؟',
          body: 'المساعد هيبطّل يرد عليه، والرسالة دي هتروح لصاحب المتجر على ${waLocal(pv.s('to'))} من رقم Sellybot:',
          quote: pv.s('text'),
          ok: 'شيله وابعت الرسالة',
          no: 'شيله من غير رسالة');
      if (ans == null) return;
      tell = ans;
    } else {
      final why = pv?.s('why') ?? '';
      final go = await confirm(context,
          title: 'تشيل الرقم من «$store»؟',
          body: 'المساعد هيبطّل يرد عليه.${why.isNotEmpty ? '\n\nومش هتروح رسالة لصاحب المتجر دلوقتي: $why. هتلاقيها في «سجل الفك» وتقدر تبعتها من هناك بعدين.' : ''}',
          ok: 'شيله',
          cancel: 'سيبه',
          danger: true);
      if (!go) return;
    }
    final d = await _post('unassign', {'instance': i.s('id'), 'logout': logout, 'tell': tell});
    if (!mounted) return;
    setState(() => logStamp++);
    final told = d.ls('told');
    final m = told.isEmpty ? <String, dynamic>{} : told.first;
    final done = logout ? 'الرقم اتشال من المتجر واتحذف' : 'الرقم اتشال من المتجر';
    switch (m.s('state')) {
      case 'sending':
        toast(context, '$done، والرسالة رايحة لصاحبه على ${waLocal(m.s('to'))} ✅');
      case 'failed':
        toast(context, '$done، بس الرسالة ماراحتش: ${m.s('why')}. تقدر تبعتها من «سجل الفك».', error: true);
      default:
        toast(context, '$done من غير رسالة.');
    }
  }

  Future<void> _delete(Json i) async {
    final go = await confirm(context, title: 'تحذف الرقم ده؟', body: 'الرقم ده مش مع أي متجر. هيتمسح من السيرفر خالص.', ok: 'احذفه', cancel: 'سيبه', danger: true);
    if (!go) return;
    await _post('delete', {'instance': i.s('id')});
    if (mounted) toast(context, 'اتحذف الرقم من السيرفر.');
  }
}

/// 1 «يوم»، 2 «يومين»، 3-10 «٣ أيام»، more «١٥ يوم» (the web's waDaysAr)
String _days(int n) => n == 1 ? 'يوم' : n == 2 ? 'يومين' : n >= 3 && n <= 10 ? '${fmt(n)} أيام' : '${fmt(n)} يوم';
