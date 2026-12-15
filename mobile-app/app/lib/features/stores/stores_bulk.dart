// «⏸️ وقّفهم» / «▶️ رجّعهم» and «🗑️ احذفهم» for the stores ticked in «المتاجر» (admin.html #stPause / #stDel, the user 2026-12-15).
// Stopping = stores-pause (Pause.AdminMany): nothing is deleted. Deleting: stores-wipe says what goes with each one (25 at a time), the
// ones with something that matters first and in red, × takes one off the list; the number of stores is typed to confirm; then store-delete
// one by one, so one that fails doesn't stop the rest. Both give true when something changed (the list loads again).
import 'package:material_ui/material_ui.dart';

import '../../core/live.dart';
import '../../ui/kit.dart';
import 'widgets.dart';

String storesN(int k) => k == 1 ? 'متجر واحد' : k == 2 ? 'متجرين' : '${fmt(k)}${k >= 3 && k <= 10 ? ' متاجر' : ' متجر'}';

Future<bool> pauseStores(BuildContext context, List<Json> list, {required bool on}) async {
  final names = '${list.take(5).map((s) => '«${s.s('name')}»').join('، ')}${list.length > 5 ? ' و${fmt(list.length - 5)} كمان' : ''}';
  var why = '';
  if (on) {
    final t = await prompt(context,
        title: 'توقف ${storesN(list.length)} مؤقتًا؟',
        body: '$names. البوت مش هيرد على زباينهم على أي قناة، و«متجري» بتاعهم هيتقفل، والرسايل اللي بتتبعت لوحدها هتقف. مفيش حاجة بتتمسح، وترجّعهم في أي وقت.',
        hint: 'السبب (اختياري)',
        maxLength: 300,
        ok: 'وقّفهم');
    if (t == null) return false;
    why = t;
  } else if (!await confirm(context, title: 'ترجّع ${storesN(list.length)}؟', body: '$names. البوت والمتجر والرسايل التلقائية هيرجعوا يشتغلوا على طول.', ok: 'رجّعهم')) {
    return false;
  }
  try {
    final r = await Api.I.sa('stores-pause', body: {'ids': [for (final s in list) s.i('id')], 'on': on, 'why': why});
    final failed = r.ls('failed');
    if (context.mounted) {
      toast(context, failed.isEmpty ? '${on ? 'اتوقف' : 'رجع يشتغل'} ${storesN(r.i('done'))} ${on ? '⏸️' : '✅'}' : 'ماتغيّرش: ${failed.map((x) => '«${x.s('name')}» ${x.s('why')}').join('، ')}',
          error: failed.isNotEmpty);
    }
    return true;
  } catch (e) {
    if (context.mounted) toast(context, errText(e), error: true);
    return false;
  }
}

Future<bool> deleteStores(BuildContext context, List<Json> list) async {
  final r = await showModalBottomSheet<(int, List<String>)>(
      context: context, isScrollControlled: true, useSafeArea: true, isDismissible: false, enableDrag: false, builder: (_) => _DeleteMany(list));
  if (r == null) return false;
  Badges.I.refresh();
  if (context.mounted) {
    final (n, bad) = r;
    toast(context, '${n == 0 ? 'ماتمسحش حاجة' : 'اتمسح ${storesN(n)} ✓'}${bad.isEmpty ? '' : '. اللي ماتمسحش: ${bad.join('، ')}'}', error: bad.isNotEmpty);
  }
  return true;
}

class _DeleteMany extends StatefulWidget {
  final List<Json> stores;
  const _DeleteMany(this.stores);
  @override
  State<_DeleteMany> createState() => _DeleteManyState();
}

class _DeleteManyState extends State<_DeleteMany> {
  List<Json>? rows, refused;
  String? error;
  String at = '';
  bool running = false, stop = false;
  final typed = TextEditingController();

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    typed.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final got = <Json>[], ids = [for (final s in widget.stores) s.i('id')];
      for (var i = 0; i < ids.length; i += 25) {
        got.addAll((await Api.I.sa('stores-wipe', body: {'ids': ids.skip(i).take(25).toList()})).ls('stores'));
      }
      final ok = got.where((w) => w.s('refuse').isEmpty).toList();
      if (mounted) setState(() { refused = got.where((w) => w.s('refuse').isNotEmpty).toList(); rows = [...ok.where(_big), ...ok.where((w) => !_big(w))]; });
    } catch (e) {
      if (mounted) setState(() => error = errText(e));
    }
  }

  // what's in the store: (the words, it matters)
  static List<(String, bool)> _chips(Json w) {
    final shops = w.ls('shops'), live = shops.any((x) => x.s('status') == 'live');
    final links = [if (w.i('wa') > 0) 'واتساب', if (w.i('meta') > 0) 'ماسنجر / إنستجرام', if (w.i('tg') > 0) 'تليجرام'];
    return [
      if (w.b('planOn')) ('💎 باقته شغالة', true),
      if (live) ('🏪 متجره شغال للزباين', true) else if (shops.isNotEmpty) ('🏪 متجر لسه مش شغال', false),
      if (w.n('paidEgp') > 0) ('💰 دفع ${money(w.n('paidEgp'))}', true),
      if (w.i('orders') > 0) ('📦 ${fmt(w.i('orders'))} أوردر', true),
      if (w.i('products') > 0) ('${fmt(w.i('products'))} منتج', false),
      if (links.isNotEmpty) ('🔗 رابط ${links.join(' و')}', true),
      if (w.i('chats') > 0) ('${fmt(w.i('chats'))} محادثة', false),
      if (w.i('knowledge') > 0) ('🧠 ${fmt(w.i('knowledge'))} داتا', false),
    ];
  }

  static bool _big(Json w) => _chips(w).any((x) => x.$2);
  static String _latin(String v) => v.replaceAllMapped(RegExp('[٠-٩]'), (m) => '${m[0]!.codeUnitAt(0) - 0x660}').trim();

  Future<void> _go() async {
    final l = rows!.toList(), gone = <int>{}, bad = <String>[];
    var n = 0;
    setState(() => running = true);
    for (var i = 0; i < l.length && !stop; i++) {
      final w = l[i];
      if (mounted) setState(() => at = 'بيمسح ${fmt(i + 1)} من ${fmt(l.length)}… «${w.s('name')}»');
      if (!gone.contains(w.i('id'))) {
        try {
          await Api.I.sa('store-delete', body: {'id': w.i('id'), 'confirm': w.s('slug')});
          gone.addAll([w.i('id'), for (final x in w.ls('linked')) x.i('id')]);   // its other stores went with it
        } catch (e) {
          bad.add('«${w.s('name')}» (${errText(e)})');
          continue;
        }
      }
      n++;
    }
    if (mounted) Navigator.pop(context, (n, bad));
  }

  @override
  Widget build(BuildContext context) {
    final c = Sb.of(context), l = rows;
    final close = OutlinedButton(onPressed: () => Navigator.pop(context), child: const Text('إلغاء'));
    return PopScope(
      canPop: !running,
      child: Padding(
        padding: EdgeInsets.fromLTRB(20, 20, 20, 20 + MediaQuery.viewInsetsOf(context).bottom),
        child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
          Text('🗑️ حذف ${storesN(l?.length ?? widget.stores.length)} نهائيًا', style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          const SizedBox(height: 10),
          if (error != null) ...[
            Note(error!, color: c.err, icon: '⚠️'),
            const SizedBox(height: 10),
            close,
          ] else if (l == null)
            const Center(child: Padding(padding: EdgeInsets.all(24), child: CircularProgressIndicator()))
          else if (l.isEmpty) ...[
            Text('مفيش متاجر في القايمة تتحذف.', style: TextStyle(color: c.muted)),
            const SizedBox(height: 10),
            close,
          ] else ..._list(context, l, close),
        ]),
      ),
    );
  }

  List<Widget> _list(BuildContext context, List<Json> l, Widget close) {
    final c = Sb.of(context);
    final big = l.where(_big).length, ids = {for (final w in l) w.i('id')};
    final paid = l.fold<num>(0, (a, w) => a + w.n('paidEgp'));
    final extra = [for (final w in l) for (final x in w.ls('linked')) if (!ids.contains(x.i('id'))) x.s('name')];
    final match = _latin(typed.text) == '${l.length}';
    return [
      Flexible(
        child: ListView(shrinkWrap: true, children: [
          const Text('هيتمسح الحساب وكل حاجة جواه (الداتا والمحادثات والمتجر والصور والربط)، ومش هينفع يرجع.', style: TextStyle(height: 1.6)),
          const SizedBox(height: 10),
          if (big > 0) ...[
            Note('${storesN(big)} عندهم حاجات مهمة (أول القايمة، باللون الأحمر). راجعهم، ودوس × لو عايز تشيل حد من القايمة.${paid > 0 ? ' وهيتشال ${money(paid)} من حساب الإيرادات.' : ''}', color: c.err, icon: '⚠️'),
            const SizedBox(height: 10),
          ],
          if (extra.isNotEmpty) ...[
            Note('متاجر تانية لنفس التجار هتتمسح معاهم: ${extra.join('، ')}', color: c.warn, icon: '🔗'),
            const SizedBox(height: 10),
          ],
          for (final w in l)
            Padding(
              padding: const EdgeInsets.only(bottom: 10),
              child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Expanded(
                  child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Text(w.s('name'), style: const TextStyle(fontWeight: FontWeight.w700)),
                    Ltr(w.s('slug'), style: TextStyle(color: c.muted, fontSize: 12.5)),
                    const SizedBox(height: 4),
                    if (_chips(w).isEmpty)
                      Text('حساب فاضي', style: TextStyle(color: c.muted, fontSize: 12.5))
                    else
                      Wrap(spacing: 6, runSpacing: 4, children: [for (final (t, hot) in _chips(w)) Pill(t, color: hot ? c.err : c.muted)]),
                  ]),
                ),
                IconButton(tooltip: 'شيله من القايمة', icon: const Icon(Icons.close_rounded), onPressed: running ? null : () => setState(() => rows!.remove(w))),
              ]),
            ),
          if (refused!.isNotEmpty) Text('مش هيتحذفوا: ${refused!.map((w) => '${w.s('name')} (${w.s('refuse')})').join('، ')}', style: TextStyle(color: c.muted, fontSize: 12.5)),
        ]),
      ),
      const SizedBox(height: 12),
      if (running) ...[
        Text(at, style: const TextStyle(fontWeight: FontWeight.w600)),
        const SizedBox(height: 8),
        const LinearProgressIndicator(),
        const SizedBox(height: 10),
        OutlinedButton(onPressed: stop ? null : () => setState(() => stop = true), child: const Text('وقّف الباقي')),
      ] else ...[
        TextField(
          key: const ValueKey('delManyN'),
          controller: typed,
          keyboardType: TextInputType.number,
          decoration: InputDecoration(labelText: 'اكتب عدد المتاجر ${fmt(l.length)} عشان تأكد'),
          onChanged: (_) => setState(() {}),
        ),
        const SizedBox(height: 10),
        Row(children: [
          Expanded(child: FilledButton(style: FilledButton.styleFrom(backgroundColor: c.err), onPressed: match ? _go : null, child: const Text('🗑️ امسحهم نهائيًا'))),
          const SizedBox(width: 8),
          close,
        ]),
      ],
    ];
  }
}
