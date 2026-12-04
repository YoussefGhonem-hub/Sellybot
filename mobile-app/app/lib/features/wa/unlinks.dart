// «📜 سجل الفك» (WaUnlinks.cs, GET wa-admin.ashx?action=history&page=&k=&q=), the same as admin.html's data-wtp="log":
// every number taken off a store with «فك», 10 a page from the server: what the store had (still paid / paid and ended / its free
// days), the WhatsApp message to its owner (sent / on its way / didn't go, «اقرا الرسالة», «ابعتها تاني» = POST unlink-resend {id}),
// and now (linked again / subscribed after / still off). The kind («كان مشترك» / «الفترة المجانية») and the search with their counts.
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';
import 'widgets.dart';

const _kinds = {'all': 'الكل', 'paid': 'كان مشترك', 'free': 'الفترة المجانية'};

/// what the store had when its number was taken off (the web's WL_KIND): its colour and its words
(String, String) _kind(String k) => switch (k) {
      'running' => ('ok', 'مشترك والخدمة كانت شغالة'),
      'paid' => ('warn', 'كان مشترك وخلص'),
      'free' => ('', 'الفترة المجانية'),
      _ => ('', k),
    };

Color _tone(Sb s, String k) => k == 'ok' ? s.ok : k == 'warn' ? s.warn : k == 'err' ? s.err : s.muted;

/// the line under «كان» (the web's wlUntil): when the free days / the subscription ended (or ran to)
String _until(Json r) {
  if (r.s('kind') == 'free') {
    final fu = parseIso(r.s('freeUntil')), at = parseIso(r.s('at'));
    if (fu == null) return 'ماخدش أيام ببلاش';
    return '${at != null && fu.isBefore(at) ? 'خلصت ' : 'لحد '}${date(r.s('freeUntil'))}';
  }
  if (r.s('until').isEmpty) return '';
  return '${r.s('kind') == 'running' ? 'كانت لحد ' : 'خلص '}${date(r.s('until'))}';
}

class UnlinkLog extends StatefulWidget {
  /// bumped by the page after a «فك»: the log loads again
  final int stamp;

  /// how many numbers are in the log, for the tab's count
  final ValueChanged<int> onCount;
  const UnlinkLog({super.key, required this.stamp, required this.onCount});
  @override
  State<UnlinkLog> createState() => _UnlinkLogState();
}

class _UnlinkLogState extends State<UnlinkLog> with AutomaticKeepAliveClientMixin {
  int page = 1;
  String k = 'all', q = '';
  Json? d;
  Object? err;
  final scroll = ScrollController();
  Timer? again;

  @override
  bool get wantKeepAlive => true;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void didUpdateWidget(UnlinkLog old) {
    super.didUpdateWidget(old);
    if (old.stamp != widget.stamp) _load();
  }

  @override
  void dispose() {
    again?.cancel();
    scroll.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final r = asJson(await Api.I.get('wa-admin.ashx', q: {'action': 'history', 'page': '$page', 'k': k, 'q': q}));
      if (!mounted) return;
      setState(() {
        d = r;
        err = null;
        page = r.i('page', 1);
      });
      widget.onCount(r.m('counts').i('all'));
    } catch (e) {
      if (!mounted) return;
      setState(() => err = e);
      if (d != null) toast(context, errText(e), error: true);
    }
  }

  void _go(int p) {
    setState(() => page = p);
    _load();
    if (scroll.hasClients) scroll.animateTo(0, duration: const Duration(milliseconds: 250), curve: Curves.easeOut);
  }

  @override
  Widget build(BuildContext context) {
    super.build(context);
    final d = this.d;
    if (d == null) {
      return err == null ? const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator())) : ErrorState(message: errText(err!), onRetry: _load);
    }
    final s = Sb.of(context);
    final rows = d.ls('rows'), c = d.m('counts');
    final sum = d.i('total') > 0
        ? '${fmt(d.i('total'))} رقم اتفك'
            '${d.i('back') > 0 ? '، رجع منهم ${fmt(d.i('back'))} اتربط تاني' : ''}'
            '${d.i('paidAfter') > 0 ? '، ${fmt(d.i('paidAfter'))} اشترك بعدها' : ''}'
        : '';
    return Column(children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(16, 10, 16, 10),
        child: SearchBox(hint: 'اسم المتجر أو لينكه أو الرقم', initial: q, onChanged: (v) {
          q = v;
          _go(1);
        }),
      ),
      Chips<String>(
        values: _kinds.keys.toList(),
        selected: k,
        label: (x) => _kinds[x]!,
        count: (x) => c.i(x),
        onSelect: (x) {
          k = x;
          _go(1);
        },
      ),
      Expanded(
        child: RefreshIndicator(
          onRefresh: _load,
          child: ListView(
            controller: scroll,
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.fromLTRB(16, 10, 16, 96),
            children: [
              Text('كل رقم شيلته من متجر بـ«فك»: المتجر كان مشترك في الواتساب ولا كان في الفترة المجانية، والرسالة اللي وصلت صاحبه، ورجع اشترك بعدها ولا لأ.',
                  style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
              if (sum.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Text(sum, style: TextStyle(color: s.muted, fontSize: 13, fontWeight: FontWeight.w600))),
              const SizedBox(height: 10),
              if (rows.isEmpty)
                CardBox(
                  child: EmptyState(
                    q.isNotEmpty || k != 'all' ? 'مفيش حاجة مطابقة في السجل' : 'لسه مفيش أرقام اتفكّت. أول ما تدوس «فك» على رقم في «📱 الأرقام» هيتسجل هنا.',
                    icon: '📜',
                  ),
                )
              else
                for (final r in rows) Padding(padding: const EdgeInsets.only(bottom: 10), child: _row(context, r)),
              PageNav(page: d.i('page', 1), pages: d.i('pages', 1), total: d.i('total'), say: (n) => '${fmt(n)} رقم', onGo: _go),
            ],
          ),
        ),
      ),
    ]);
  }

  Widget _row(BuildContext context, Json r) {
    final s = Sb.of(context);
    final kd = _kind(r.s('kind'));
    final until = _until(r);
    Widget small(String t, [Color? c]) => Text(t, textAlign: TextAlign.end, style: TextStyle(color: c ?? s.muted, fontSize: 12.5, height: 1.5));
    Widget end(List<Widget> kids) => Column(crossAxisAlignment: CrossAxisAlignment.end, children: kids);
    return CardBox(
      key: ValueKey('wl-${r.i('id')}'),
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Expanded(
            child: InkWell(
              onTap: r.i('storeId') > 0 ? () => context.push('/stores/${r.i('storeId')}') : null,
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(r.s('store'), style: TextStyle(fontWeight: FontWeight.w700, fontSize: 15, color: s.brand)),
                if (r.s('slug').isNotEmpty) Text(r.s('slug'), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12)),
              ]),
            ),
          ),
          if (r.b('extra')) Pill('رقم إضافي', color: s.brand),
        ]),
        const SizedBox(height: 6),
        InfoRow('الرقم',
            child: end([
              Text(r.s('number').isEmpty ? '—' : waLocal(r.s('number')), textDirection: TextDirection.ltr, style: const TextStyle(fontSize: 14.5, fontWeight: FontWeight.w500)),
              small(r.b('deleted') ? 'اتحذف من السيرفر' : 'فضل على السيرفر'),
            ])),
        InfoRow('كان', child: end([Pill(kd.$2, color: _tone(s, kd.$1)), if (until.isNotEmpty) small(until)])),
        InfoRow('دلوقتي', child: _now(context, r)),
        InfoRow('اتفك', child: end([Text(date(r.s('at')), style: const TextStyle(fontSize: 14.5, fontWeight: FontWeight.w500)), small('${ago(r.s('at'))}${r.s('by').isNotEmpty ? '، ${r.s('by')}' : ''}')])),
        Divider(height: 18, color: s.line),
        Text('الرسالة لصاحبه', style: TextStyle(color: s.muted, fontSize: 13)),
        const SizedBox(height: 6),
        _msg(context, r),
      ]),
    );
  }

  /// the web's wlNow: linked again (its number) / subscribed after (to when) / still off
  Widget _now(BuildContext context, Json r) {
    final s = Sb.of(context);
    Widget col(List<Widget> kids) => Column(crossAxisAlignment: CrossAxisAlignment.end, children: kids);
    if (r.b('back')) {
      return col([
        Pill('✅ رجع اتربط', color: s.ok),
        if (r.s('backNumber').isNotEmpty) Text(waLocal(r.s('backNumber')), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 12.5)),
      ]);
    }
    if (r.b('paidAfter')) return col([Pill('💳 اشترك بعدها', color: s.brand), Text('لحد ${date(r.s('nowUntil'))}', style: TextStyle(color: s.muted, fontSize: 12.5))]);
    return Text('لسه مفكوك', style: TextStyle(color: s.muted, fontSize: 14));
  }

  /// the web's wlMsg: sent (to whom, when) / on its way / didn't go (why, «ابعتها تاني») / none asked
  Widget _msg(BuildContext context, Json r) {
    final s = Sb.of(context);
    final m = r.m('msg'), st = m.s('state');
    final read = m.s('text').isEmpty
        ? null
        : OutlinedButton(
            onPressed: () => showText(context, title: 'الرسالة لـ «${r.s('store')}»', text: m.s('text')),
            child: const Text('اقرا الرسالة'),
          );
    if (st != 'sent' && st != 'sending' && st != 'failed') return Text('من غير رسالة', style: TextStyle(color: s.muted, fontSize: 14));
    final pill = switch (st) {
      'sent' => Pill('✅ اتبعتت', color: s.ok),
      'sending' => Pill('⏳ بتتبعت', color: s.warn),
      _ => Pill('⚠️ ماوصلتش', color: s.err),
    };
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      Wrap(spacing: 8, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
        pill,
        if (st == 'sent' && m.s('to').isNotEmpty) Text(waLocal(m.s('to')), textDirection: TextDirection.ltr, style: TextStyle(color: s.muted, fontSize: 13)),
        if (st == 'sent' && m.s('at').isNotEmpty) Text(ago(m.s('at')), style: TextStyle(color: s.muted, fontSize: 13)),
      ]),
      if (st == 'failed' && m.s('note').isNotEmpty) Padding(padding: const EdgeInsets.only(top: 6), child: Text(m.s('note'), style: TextStyle(color: s.err, fontSize: 13, height: 1.5))),
      const SizedBox(height: 8),
      Wrap(spacing: 8, runSpacing: 8, children: [
        ?read,
        if (st == 'failed')
          BusyButton('ابعتها تاني', ghost: true, onPressed: () async {
            await Api.I.post('wa-admin.ashx', {'id': r.i('id')}, q: {'action': 'unlink-resend'});
            if (!mounted) return;
            toast(this.context, 'الرسالة رايحة ✅');
            await _load();
            // it goes in the background: look again once it had the time to go
            again?.cancel();
            again = Timer(const Duration(milliseconds: 2500), _load);
          }),
      ]),
    ]);
  }
}
