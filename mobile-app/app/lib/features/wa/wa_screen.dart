// Phase 7: «سيرفر الواتساب», api/wa-admin.ashx (WhatsAppAdminHandler in WhatsApp.cs, WaBridge.cs), the same as admin.html's
// data-page="wa":
//   - the bar on top: the server down («سيرفر الواتساب مش بيرد …») or numbers that lost their phone
//   - «سيرفر الواتساب»: the address and the secret (POST bridge {url, secret}; an empty secret keeps the saved one),
//     «🔌 جرّب الاتصال» (bridge-test): its 3 steps, the version, the RAM, the numbers out of the maximum
//   - «حالة السيرفر» (WaBridge.WatchJson, checked by itself every 3 minutes), the prices (settings {price} / {multiPrice})
//   - «متاجر مستنية رقم» with their ticket
//   - «الأرقام على السيرفر»: assign {instance, storeId}, unassign {instance, logout}, delete {instance} (a free number only)
// Every POST answers with the whole state, shown as it is (like renderWa). The QR is never shown here: the owner scans it.
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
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

Color _tone(Sb s, String k) => k == 'ok' ? s.ok : k == 'warn' ? s.warn : k == 'err' ? s.err : s.muted;

/// "من ٥ دقيقة" (or "—" when it never happened), like wbAgo on the web
String _ago(String iso) => iso.isEmpty ? '—' : ago(iso);

class WaScreen extends StatefulWidget {
  const WaScreen({super.key});
  @override
  State<WaScreen> createState() => _WaScreenState();
}

class _WaScreenState extends State<WaScreen> {
  final key = GlobalKey<LoadViewState<Json>>();

  /// the state an action answered with (newer than what LoadView loaded; cleared by the next load)
  Json? fresh;

  /// «جرّب الاتصال»'s result: only POST bridge / bridge-test give it, so it stays until the next try
  Json? test;

  /// the line under the form (the web's #wbMsg)
  String msg = '';
  bool msgOk = false;

  final url = TextEditingController(), secret = TextEditingController(), price = TextEditingController(), multi = TextEditingController();
  final _was = <TextEditingController, String>{};

  @override
  void dispose() {
    for (final c in [url, secret, price, multi]) {
      c.dispose();
    }
    super.dispose();
  }

  /// a field takes the server's value unless the admin has typed something else in it since ([force]: the one just saved)
  void _set(TextEditingController c, String v, {bool force = false}) {
    if (force || c.text == (_was[c] ?? '')) c.text = v;
    _was[c] = v;
  }

  void _fill(Json d, {TextEditingController? saved}) {
    _set(url, d.m('bridge').s('url'), force: saved == url);
    _set(price, d.i('price') > 0 ? '${d.i('price')}' : '', force: saved == price);
    _set(multi, d.i('multiPrice') > 0 ? '${d.i('multiPrice')}' : '', force: saved == multi);
  }

  Future<Json> _load() async {
    final d = asJson(await Api.I.get('wa-admin.ashx'));
    fresh = null;
    _fill(d);
    return d;
  }

  /// POST ?action=…: the answer is the whole page again
  Future<Json> _post(String action, Json body, {TextEditingController? saved}) async {
    final d = asJson(await Api.I.post('wa-admin.ashx', body, q: {'action': action}));
    if (mounted) {
      setState(() {
        fresh = d;
        if (d.has('test')) test = d.m('test');
      });
      _fill(d, saved: saved);
    }
    Badges.I.refresh();
    return d;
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

  @override
  Widget build(BuildContext context) {
    return SbPage(
      title: 'سيرفر الواتساب',
      actions: [IconButton(tooltip: 'تحديث', icon: const Icon(Icons.refresh_rounded), onPressed: () => key.currentState?.reload())],
      body: LoadView<Json>(
        key: key,
        load: _load,
        builder: (context, data, reload) => _page(context, fresh ?? data),
      ),
    );
  }

  Widget _page(BuildContext context, Json d) {
    final s = Sb.of(context);
    final w = d.m('bridge').m('watch');
    final waiting = d.ls('waiting');
    return Items([
      // the bar on top of every page on the web (wbWarn)
      if (w.s('downSince').isNotEmpty)
        Note('سيرفر الواتساب مش بيرد ${ago(w.s('downSince'))}. رسايل الواتساب مش بتوصل ومش بتطلع لحد ما يرجع.', color: s.err, icon: '📵')
      else if (w.i('lost') > 0)
        Note('${fmt(w.i('lost'))} رقم واتساب اتفصل من الموبايل. أصحاب المتاجر شايفين تنبيه يربطوه تاني بالـ QR.', color: s.warn, icon: '📵'),
      _server(context, d),
      _health(context, d),
      _prices(context, d),
      if (waiting.isNotEmpty) _waiting(context, waiting),
      Section(title: 'الأرقام على السيرفر', children: _numbers(context, d)),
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
              child: v('${fmt(w.i('numbers'))} (مربوط منهم ${fmt(w.i('linked'))})${w.i('lost') > 0 ? ' · ${fmt(w.i('lost'))} اتفصل' : ''}', w.i('lost') > 0 ? s.err : null)),
          if (w.i('rss') > 0) InfoRow('الرام', value: '${fmt(w.i('rss'))} ميجا'),
          if (w.s('version').isNotEmpty) InfoRow('النسخة', value: w.s('version')),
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
  Widget _waiting(BuildContext context, List<Json> waiting) {
    final s = Sb.of(context);
    return Section(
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
      ],
    );
  }

  // ---------- «الأرقام على السيرفر» ----------
  List<Widget> _numbers(BuildContext context, Json d) {
    if (!d.b('tokenSet')) return const [CardBox(child: EmptyState('احفظ عنوان السيرفر ومفتاحه الأول', icon: '🔑'))];
    if (d.s('error').isNotEmpty) return [CardBox(child: EmptyState(d.s('error'), icon: '⚠️'))];
    final list = d.ls('instances');
    if (list.isEmpty) return const [CardBox(child: EmptyState('مفيش أرقام على السيرفر لسه. أول ما صاحب متجر يدوس «اربط واتساب المتجر» هيظهر هنا.', icon: '📱'))];
    return [for (final i in list) _number(context, d, i)];
  }

  Widget _number(BuildContext context, Json d, Json i) {
    final s = Sb.of(context);
    final status = i.s('status');
    final st = _states[status.toUpperCase()] ?? ('', status.isEmpty ? 'مش معروف' : status);
    final sid = i.i('storeId'), until = i.s('waUntil');
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(i.s('store').isEmpty ? 'رقم فاضي' : i.s('store'), style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15, color: sid > 0 ? s.ink : s.muted)),
              Text(i.s('id'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12)),
            ]),
          ),
          const SizedBox(width: 8),
          Pill(st.$2, color: _tone(s, st.$1)),
        ]),
        const SizedBox(height: 6),
        InfoRow('الموبايل المربوط',
            child: Text(i.s('number').isEmpty ? '—' : '+${i.s('number')}', textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 14.5, fontWeight: FontWeight.w500))),
        if (sid > 0 && i['service'] == false)
          Padding(
            padding: const EdgeInsets.only(top: 4),
            child: Text('⏳ خدمة الواتساب خلصت${until.isNotEmpty ? ' يوم ${date(until)}' : ''}. لو مش هيجدد، فكّه واحذفه.', style: TextStyle(color: s.err, fontSize: 13, height: 1.5)),
          )
        else if (sid > 0 && until.isNotEmpty && !i.b('always'))
          Padding(
            padding: const EdgeInsets.only(top: 4),
            child: Text('الخدمة لحد ${date(until)}', style: TextStyle(color: s.muted, fontSize: 13)),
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

  Future<void> _unassign(Json i) async {
    final logout = await askTwoWays(context,
        title: 'تحذف الرقم من السيرفر كمان؟',
        body: 'لو حذفته، الموبايل هيتفك والرقم هيتمسح. لو سبته هيفضل على السيرفر من غير متجر، وتقدر تخصّصه لمتجر تاني.',
        ok: 'احذفه',
        no: 'سيبه على السيرفر');
    if (logout == null || !mounted) return;
    final go = await confirm(context, title: 'تشيل الرقم من «${i.s('store')}»؟', body: 'المساعد هيبطّل يرد عليه.', ok: 'شيله', cancel: 'سيبه', danger: true);
    if (!go) return;
    await _post('unassign', {'instance': i.s('id'), 'logout': logout});
    if (mounted) toast(context, logout ? 'الرقم اتشال من المتجر واتحذف.' : 'الرقم اتشال من المتجر.');
  }

  Future<void> _delete(Json i) async {
    final go = await confirm(context, title: 'تحذف الرقم ده؟', body: 'الرقم ده مش مع أي متجر. هيتمسح من السيرفر خالص.', ok: 'احذفه', cancel: 'سيبه', danger: true);
    if (!go) return;
    await _post('delete', {'instance': i.s('id')});
    if (mounted) toast(context, 'اتحذف الرقم من السيرفر.');
  }
}
