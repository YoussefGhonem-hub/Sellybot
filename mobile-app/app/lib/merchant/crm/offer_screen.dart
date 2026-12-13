// One offer (the web's #bcNow card, or a row of «🗂️ العروض اللي بعتها»): /m/offers/<id>.
// Offers.State gives the offer going out now with its details (current: counts, note, failures) and the last 10 finished ones
// (history: counts only), so the screen reads GET offers.ashx and finds <id> in one of them. While it goes out the screen loads
// again every 15 s (stopped in the background), and the note says why it waits (the night 11pm–9am, the 250/day cap, the number).
//   POST offers.ashx?action=pause|resume|cancel {id}   «⏸️ وقّف الإرسال» / «▶️ كمّل الإرسال» / «إلغاء الباقي»
//   GET offers.ashx?image=<id>   the offer's picture (needs the cookie)
import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'common.dart';
import 'offers_common.dart';
import 'paged_rows.dart';

class OfferScreen extends StatefulWidget {
  final int id;
  const OfferScreen({super.key, required this.id});
  @override
  State<OfferScreen> createState() => _OfferScreenState();
}

class _OfferScreenState extends State<OfferScreen> with WidgetsBindingObserver, OffersPoll<OfferScreen> {
  Json? bc;
  Object? error;
  bool busy = false;
  Future<({List<int> bytes, String name, String type})>? pic;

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

  /// this offer: the current one (with its details) or one of the finished ones
  Json? get offer {
    final x = bc;
    if (x == null) return null;
    final cur = x.mOrNull('current');
    if (cur != null && cur.i('id') == widget.id) return cur;
    for (final h in x.ls('history')) {
      if (h.i('id') == widget.id) return h;
    }
    return null;
  }

  bool get isCurrent => bc?.mOrNull('current')?.i('id') == widget.id;

  @override
  bool get wantPoll => isCurrent;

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
      final o = offer;
      if (pic == null && o != null && o.b('image')) pic = Api.I.bytes('offers.ashx', q: {'image': '${widget.id}'});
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

  Future<void> _act(String action, String ok) async {
    setState(() => busy = true);
    try {
      final r = asJson(await Api.I.post('offers.ashx', {'id': widget.id}, q: {'action': action}));
      if (!mounted) return;
      setState(() => bc = r);
      toast(context, ok);
      schedulePoll();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  Future<void> _cancel(Json o) async {
    final left = o.m('counts').i('waiting');
    if (!await confirm(context, title: 'توقّف باقي الإرسال؟', body: 'الأرقام اللي لسه ماوصلهاش العرض (${fmt(left)}) مش هيوصلها.', ok: 'وقّفه', cancel: 'كمّل الإرسال', danger: true)) return;
    await _act('cancel', 'اتلغى باقي الإرسال');
  }

  @override
  Widget build(BuildContext context) {
    if (!Me.I.can('broadcast')) return const PlanLocked(title: '📣 العرض', what: 'ابعت عرض');
    final x = bc, o = offer;
    Widget body;
    if (x == null) {
      body = error == null
          ? const Center(child: CircularProgressIndicator())
          : ErrorState(
              message: errText(error!),
              onRetry: () {
                setState(() => error = null);
                _load();
              });
    } else if (o == null) {
      body = Items([const EmptyState('مالقيناش العرض ده. بنعرض العرض اللي بيتبعت دلوقتي وآخر 10 عروض خلصوا.', icon: '🗂️')]);
    } else {
      body = RefreshIndicator(onRefresh: _load, child: _page(context, x, o));
    }
    return SbPage(title: '📣 العرض', body: body);
  }

  Widget _page(BuildContext context, Json bc, Json o) {
    final s = Sb.of(context);
    final st = o.s('status');
    final k = o.m('counts');
    final p = bcProgress(o);
    final total = o.i('total');
    final fails = o.ls('failures');
    final cur = isCurrent;
    final head = st == 'sending'
        ? '📤 عرضك بيتبعت'
        : st == 'paused'
            ? '⏸️ عرضك متوقف لحد ما تكمّله'
            : bcStatuses[st] ?? st;
    final ch = o.m('channels');
    return Items([
      if (cur && bcNeed(bc) != null) NeedBar(bc),
      CardBox(
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Row(children: [
            Expanded(child: Text(head, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 16.5))),
            Pill(bcStatuses[st] ?? st, color: st == 'sending' || st == 'done' ? s.ok : s.warn),
          ]),
          const SizedBox(height: 4),
          Text('${dateTime(o.s('createdAt'))} · ${o.ss('audience').map((a) => bcAudNames[a] ?? a).join(' + ')}', style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
          const SizedBox(height: 12),
          ClipRRect(
            borderRadius: BorderRadius.circular(99),
            child: LinearProgressIndicator(value: total > 0 ? p.done / total : 0, minHeight: 9, color: s.brand, backgroundColor: s.line),
          ),
          const SizedBox(height: 6),
          Text('${fmt(p.done)} من ${fmt(total)}${p.left > 0 ? ' · فاضل ${fmt(p.left)} ${st == 'sending' ? bcEta(bc, p.left) : ''}' : ''}', style: TextStyle(color: s.muted, fontSize: 13)),
          if ([ch.i('wa'), ch.i('tg'), ch.i('fb')].where((n) => n > 0).length > 1)
            Text([if (ch.i('wa') > 0) '💬 الواتساب ${fmt(ch.i('wa'))}', if (ch.i('tg') > 0) '✈️ التيليجرام ${fmt(ch.i('tg'))}', if (ch.i('fb') > 0) '📘 الماسنجر ${fmt(ch.i('fb'))}'].join(' · '), style: TextStyle(color: s.muted, fontSize: 12.5)),
          const SizedBox(height: 12),
          StatRow([
            (p.sent, 'اتبعتت', false),
            (k.i('delivered'), 'وصلت', true),
            (k.i('failed'), 'ماوصلتش', false),
            (k.i('stopped'), 'بعتوا «وقف»', false),
          ]),
          if (o.s('note').isNotEmpty) ...[const SizedBox(height: 10), Note(crAr(o.s('note')), color: s.warn)],
          if (!cur && o.s('finishedAt').isNotEmpty) ...[
            const SizedBox(height: 8),
            Text('${st == 'done' ? 'خلص' : 'اتلغى الباقي'} ${dateTime(o.s('finishedAt'))}', style: TextStyle(color: s.muted, fontSize: 12.5)),
          ],
        ]),
      ),
      if (cur)
        Row(children: [
          if (st == 'sending') Expanded(child: OutlinedButton(onPressed: busy ? null : () => _act('pause', 'الإرسال وقف ⏸️'), child: const Text('⏸️ وقّف الإرسال'))),
          if (st == 'paused') Expanded(child: FilledButton(onPressed: busy ? null : () => _act('resume', 'الإرسال كمّل ▶️'), child: const Text('▶️ كمّل الإرسال'))),
          const SizedBox(width: 10),
          Expanded(
            child: OutlinedButton(
              onPressed: busy ? null : () => _cancel(o),
              style: OutlinedButton.styleFrom(foregroundColor: s.err, side: BorderSide(color: s.err.withValues(alpha: .5))),
              child: const Text('إلغاء الباقي'),
            ),
          ),
        ]),
      // the message
      Expand(
        title: '💬 رسالة العرض',
        open: true,
        child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          if (pic != null)
            FutureBuilder(
              future: pic,
              builder: (context, snap) {
                final d = snap.data;
                if (d == null) return snap.hasError ? const SizedBox.shrink() : const Padding(padding: EdgeInsets.all(12), child: Center(child: CircularProgressIndicator()));
                return Padding(
                  padding: const EdgeInsets.only(bottom: 8),
                  child: ClipRRect(borderRadius: BorderRadius.circular(10), child: Image.memory(Uint8List.fromList(d.bytes), fit: BoxFit.contain)),
                );
              },
            ),
          Text.rich(TextSpan(children: bcFormat(o.s('text'))), style: const TextStyle(height: 1.6)),
          if (o.b('image') && pic == null) Text('\n📷 ومعاها صورة', style: TextStyle(color: s.muted)),
        ]),
      ),
      if (fails.isNotEmpty)
        Expand(
          title: '⚠️ الأرقام اللي ماوصلتهاش (${fmt(k.i('failed'))})',
          // 10 a page; the page stays while the offer goes out and the screen loads again every 15 s
          child: PagedRows<Json>(
            items: fails,
            idOf: (_) => 0,
            say: numsN,
            row: (context, f) => Padding(
                padding: const EdgeInsets.symmetric(vertical: 4),
                child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  f.s('channel') == 'tg' ? const Text('✈️ تيليجرام', style: TextStyle(fontWeight: FontWeight.w700))
                  : f.s('channel') == 'fb' ? const Text('📘 ماسنجر', style: TextStyle(fontWeight: FontWeight.w700)) : Ltr(localPhone(f.s('phone')), style: const TextStyle(fontWeight: FontWeight.w700)),
                  const SizedBox(width: 8),
                  Expanded(
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      if (f.s('name').isNotEmpty) Text(f.s('name')),
                      Text(crAr(f.s('note')), style: TextStyle(color: s.muted, fontSize: 12.5)),
                    ]),
                  ),
                ]),
              ),
          ),
        ),
    ]);
  }
}
