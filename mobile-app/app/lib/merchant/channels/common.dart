// Pieces the channel and data screens share (phases 8 + 9, MERCHANT-PHASES.md):
//   - Poll: a timer that asks the server again every few seconds while the screen is open, and waits while the app is in the background
//   - fromComputer(): the «الأسهل من الكمبيوتر» note that sends the dashboard link to the owner
//   - Seg: the web's .seg row of choices; Warns: the web's .oc-warn lines; RecentRows: the web's .oc-list rows, 10 a page
//   - shopNote(): the line that says «متجري» is the source while it's open (the server ignores Shopify / EasyOrders data then)
//   - isUnknownAction(): a server that doesn't know an action yet (an older site): the screens fall back quietly
//   - localPhone(), digits(): phone numbers the way the web shows and sends them
import 'dart:async';

import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/config.dart';
import '../../core/me.dart';
import '../../core/session.dart';
import '../../ui/files.dart' show shareText;
import '../../ui/kit.dart';
import '../crm/paged_rows.dart';

/// the site's address the web calls BASE (".../dashboard.html" without the page): the chat link and widget.js live there
String get siteBase => '${Config.base}/';

/// the store's chat page (the web's chatLink)
String chatLink() => '$siteBase?store=${Me.I.slug}';

/// A timer that runs [tick] every [every] while it's on, and waits while the app is in the background (resumes when it comes back).
/// [tick] returns false to stop. One tick at a time.
class Poll {
  final Duration every;
  final Future<bool> Function() tick;
  Poll(this.every, this.tick);

  Timer? _t;
  bool _on = false, _busy = false, _bg = false;
  AppLifecycleListener? _life;

  bool get running => _on;

  void start({bool now = true}) {
    _life ??= AppLifecycleListener(onStateChange: (st) {
      final bg = st != AppLifecycleState.resumed;
      if (bg == _bg) return;
      _bg = bg;
      if (!_bg && _on) _later(Duration.zero);
    });
    _on = true;
    _later(now ? Duration.zero : every);
  }

  void stop() {
    _on = false;
    _t?.cancel();
    _t = null;
  }

  void dispose() {
    stop();
    _life?.dispose();
    _life = null;
  }

  void _later(Duration d) {
    _t?.cancel();
    _t = Timer(d, _run);
  }

  Future<void> _run() async {
    if (!_on || _bg || _busy) return;
    _busy = true;
    var go = true;
    try {
      go = await tick();
    } catch (_) {}
    _busy = false;
    if (!go) {
      _on = false;
      return;
    }
    if (_on && !_bg) _later(every);
  }
}

/// a server that doesn't have this action yet (unknown_action / bad_action / 404): the app goes the old way without a word
bool isUnknownAction(Object e) => e is ApiError && (e.status == 404 || e.code == 'unknown_action' || e.code == 'bad_action');

/// Arabic or Persian digits typed by the owner -> 0-9, everything that isn't a digit dropped
String digits(String s) {
  var t = s;
  const ar = ['٠', '١', '٢', '٣', '٤', '٥', '٦', '٧', '٨', '٩'];
  for (var i = 0; i < 10; i++) {
    t = t.replaceAll(ar[i], '$i').replaceAll(String.fromCharCode(0x06F0 + i), '$i');
  }
  return t.replaceAll(RegExp(r'\D'), '');
}

/// a phone the owner typed, with its plus and spaces as they wrote it but the digits in English (the server reads it)
String phoneTyped(String s) {
  var t = s.trim();
  const ar = ['٠', '١', '٢', '٣', '٤', '٥', '٦', '٧', '٨', '٩'];
  for (var i = 0; i < 10; i++) {
    t = t.replaceAll(ar[i], '$i').replaceAll(String.fromCharCode(0x06F0 + i), '$i');
  }
  return t;
}

/// 2010… -> 010… (the web's localPhone)
String localPhone(String p) => RegExp(r'^20\d{10}$').hasMatch(p) ? '0${p.substring(2)}' : p;

/// «كل متجر ليه صفحته / رقمه» (ShopBrands.Channels; the web's grpCh): a merchant with more than one store sees which one is open now
/// and what each one has linked. A Page, an Instagram account or a WhatsApp number answers with its own store's data only. Another
/// store opens from here (brands.ashx switch), back on this same screen.
class GroupChannels extends StatelessWidget {
  final List<Json> stores;
  final bool wa;
  const GroupChannels(this.stores, {super.key, this.wa = false});

  bool _has(Json x) => wa ? x.s('wa').isNotEmpty : x.s('fb').isNotEmpty;
  String _val(Json x) => wa
      ? (x.s('wa').isNotEmpty ? localPhone(x.s('wa')) : 'لسه مااتربطش')
      : x.s('fb').isNotEmpty
      ? '📄 ${x.s('fb')}${x.s('ig').isNotEmpty ? '، 📸 ${x.s('ig')}' : ''}'
      : x.b('asked')
      ? '⏳ طلب الربط وصلنا'
      : 'لسه مااتربطتش';

  Future<void> _open(BuildContext context, Json x) async {
    final here = GoRouterState.of(context).uri.toString();
    try {
      await Session.I.switchStore(x.i('id'));
      if (!context.mounted) return;
      toast(context, 'فتحنا «${x.s('name')}» ✅');
      context.go('/m/home');
      context.push(here);
    } catch (e) {
      if (context.mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final nm = stores.where((x) => x.b('current')).firstOrNull?.s('name') ?? '';
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text('🏪 ${wa ? 'كل متجر ليه رقم واتساب لوحده' : 'كل متجر ليه صفحته لوحده'}', style: const TextStyle(fontWeight: FontWeight.w700)),
        const SizedBox(height: 4),
        Text('انت دلوقتي في «$nm». ${wa ? 'الرقم اللي هتربطه هنا' : 'الصفحة اللي هتربطها هنا'} المساعد بيرد عليها من بيانات «$nm» بس. ${wa ? 'رقم' : 'صفحة'} المتجر التاني بتتربط من جواه.',
            style: TextStyle(color: s.muted, fontSize: 13, height: 1.5)),
        for (final x in stores) ...[
          const Divider(height: 18),
          Row(children: [
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text('${x.s('name')}${x.b('current') ? ' (المتجر ده)' : ''}', style: const TextStyle(fontWeight: FontWeight.w600)),
                Text(_val(x), style: TextStyle(color: s.muted, fontSize: 13), textDirection: wa && x.s('wa').isNotEmpty ? TextDirection.ltr : null),
              ]),
            ),
            if (!x.b('current')) TextButton(onPressed: () => _open(context, x), child: Text(_has(x) ? 'افتحه' : 'افتحه واربط')),
          ]),
        ],
      ]),
    );
  }
}

/// a size the way the web's fmtSize says it (a character is about 2 bytes)
String fmtSize(num chars) {
  var b = chars.toDouble() * 2;
  const u = ['بايت', 'كيلوبايت', 'ميجابايت', 'جيجابايت'];
  var i = 0;
  while (b >= 1000 && i < u.length - 1) {
    b /= 1000;
    i++;
  }
  return '${fmt(b, i > 0 && b < 10 ? 1 : 0)} ${u[i]}';
}

/// the dashboard on the computer, sent to the owner (MERCHANT-CONVENTIONS: «الأسهل من الكمبيوتر»)
Future<void> sendDashboardLink(BuildContext context) async {
  const link = 'https://sellybot.online/dashboard.html';
  final phone = Me.I.value.s('phone');
  if (phone.isNotEmpty) {
    await openWhatsApp(context, phone, link);
  } else {
    await shareText(context, link);
  }
}

/// «الأسهل من الكمبيوتر»: what [text] says is a computer job, and a button that sends the dashboard link
Widget fromComputer(BuildContext context, String text) => Note(
      '💻 الأسهل من الكمبيوتر: $text',
      color: Sb.of(context).info,
      action: TextButton(onPressed: () => sendDashboardLink(context), child: const Text('ابعتلي اللينك')),
    );

/// «متجري» is open: the assistant answers from it and the server leaves the Shopify / EasyOrders data out (Search.cs), so say so once
Widget? shopNote(BuildContext context) => !Me.I.hasShop
    ? null
    : Note('«متجري» مفتوح عندك، فالمساعد بيرد من منتجات «متجري» وأوردراته، وبيتجاهل داتا Shopify وEasyOrders وWooCommerce لحد ما «متجري» يتقفل. ملفاتك ونصوصك شغالة عادي.',
        color: Sb.of(context).warn, icon: '🏪');

/// the web's .seg: a few choices in a row, the chosen one filled ([onPick] null = read only)
class Seg<T> extends StatelessWidget {
  final List<T> values;
  final T? selected;
  final String Function(T) label;
  final ValueChanged<T>? onPick;
  const Seg({super.key, required this.values, required this.selected, required this.label, this.onPick});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Wrap(spacing: 8, runSpacing: 8, children: [
      for (final v in values)
        ChoiceChip(
          selected: v == selected,
          showCheckmark: false,
          label: Text(label(v), style: TextStyle(fontWeight: v == selected ? FontWeight.w700 : FontWeight.w500, color: v == selected ? s.brand : s.ink)),
          onSelected: onPick == null || v == selected ? null : (_) => onPick!(v),
        ),
    ]);
  }
}

/// the web's .oc-warn: one warning per line (nothing when empty)
class Warns extends StatelessWidget {
  final List<String> lines;
  const Warns(this.lines, {super.key});
  @override
  Widget build(BuildContext context) {
    if (lines.isEmpty) return const SizedBox.shrink();
    return Note(lines.join('\n'), color: Sb.of(context).warn);
  }
}

/// one row of the web's .oc-list: a bold head, a line, a status pill, a small line under it (and a widget after it)
class RecentRow extends StatelessWidget {
  final String head, line, status, small;
  final Color? tone;
  final Widget? extra;
  const RecentRow({super.key, required this.head, required this.line, required this.status, required this.small, this.tone, this.extra});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.symmetric(vertical: 8),
      decoration: BoxDecoration(border: Border(bottom: BorderSide(color: s.line))),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          Expanded(child: Text(head, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontWeight: FontWeight.w700))),
          if (status.isNotEmpty) Pill(status, color: tone),
        ]),
        if (line.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 2), child: Text(line, style: const TextStyle(fontSize: 13.5))),
        if (small.isNotEmpty) Padding(padding: const EdgeInsets.only(top: 2), child: Text(small, style: TextStyle(color: s.muted, fontSize: 12.5))),
        ?extra,
      ]),
    );
  }
}

/// the colour of a status the way the web's .oc-st classes paint it
Color stTone(Sb s, String st) => switch (st) {
      'confirmed' || 'sent' || 'placed' || 'recovered' || 'ordered' => s.ok,
      'cancelled' || 'failed' || 'silent' => s.err,
      'pending' || 'waiting' || 'reminded' || 'awaiting_payment' => s.warn,
      _ => s.muted,
    };

/// a list of the web's .oc-list rows, 10 a page (the web's rowsPage), or its empty line; unit names what they are («١٥ طلب»)
class RecentRows extends StatelessWidget {
  final List<Json> rows;
  final String empty, unit;
  final Widget Function(Json) row;
  const RecentRows({super.key, required this.rows, required this.empty, required this.row, this.unit = 'طلب'});
  @override
  Widget build(BuildContext context) {
    if (rows.isEmpty) return Padding(padding: const EdgeInsets.symmetric(vertical: 8), child: Text(empty, style: TextStyle(color: Sb.of(context).muted, fontSize: 13.5)));
    return PagedRows<Json>(items: rows, row: (_, r) => row(r), say: (n) => '${fmt(n)} $unit');
  }
}

/// small stat tiles (the web's .gr-stats): [value, label, good]
class StatRow extends StatelessWidget {
  final List<(String, String, bool)> cells;
  const StatRow(this.cells, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Wrap(spacing: 8, runSpacing: 8, children: [
      for (final c in cells)
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
          decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12)),
          child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
            Text(c.$1, style: TextStyle(fontSize: 17, fontWeight: FontWeight.w700, color: c.$3 ? s.ok : s.ink)),
            Text(c.$2, style: TextStyle(color: s.muted, fontSize: 12)),
          ]),
        ),
    ]);
  }
}

/// a card with a title, a line under it and its body (the web's .card .shop-head)
class Panel extends StatelessWidget {
  final String title;
  final String? sub, icon;
  final Widget? trailing;
  final List<Widget> children;
  const Panel({super.key, required this.title, this.sub, this.icon, this.trailing, this.children = const []});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
          if (icon != null) Padding(padding: const EdgeInsetsDirectional.only(end: 8), child: Text(icon!, style: const TextStyle(fontSize: 22))),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(title, style: const TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
              if (sub != null) Padding(padding: const EdgeInsets.only(top: 2), child: Text(sub!, style: TextStyle(color: s.muted, fontSize: 13, height: 1.5))),
            ]),
          ),
          ?trailing,
        ]),
        for (final c in children) ...[const SizedBox(height: 10), c],
      ]),
    );
  }
}

/// the web's numbered steps (ol.steps): a bold head and a line under each
class Steps extends StatelessWidget {
  final List<(String, String)> steps;
  const Steps(this.steps, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      for (var i = 0; i < steps.length; i++)
        Padding(
          padding: const EdgeInsets.symmetric(vertical: 5),
          child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
            Container(
              width: 24,
              height: 24,
              alignment: Alignment.center,
              decoration: BoxDecoration(color: s.brand.withValues(alpha: .14), shape: BoxShape.circle),
              child: Text(fmt(i + 1), style: TextStyle(color: s.brand, fontWeight: FontWeight.w700, fontSize: 13)),
            ),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                if (steps[i].$1.isNotEmpty) Text(steps[i].$1, style: const TextStyle(fontWeight: FontWeight.w600, height: 1.5)),
                if (steps[i].$2.isNotEmpty) Text(steps[i].$2, style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.55)),
              ]),
            ),
          ]),
        ),
    ]);
  }
}

/// a line of text in the web's .msg: green when [ok], red otherwise (nothing when empty)
class Msg extends StatelessWidget {
  final String text;
  final bool ok;
  const Msg(this.text, {super.key, this.ok = false});
  @override
  Widget build(BuildContext context) {
    if (text.isEmpty) return const SizedBox.shrink();
    final s = Sb.of(context);
    return Text(text, style: TextStyle(color: ok ? s.ok : s.err, fontWeight: FontWeight.w600, height: 1.5));
  }
}

/// a code or a link to copy (the web's .scope-box): left to right, with «انسخ» (and «شارك» when [share])
class CopyBox extends StatelessWidget {
  final String text;
  final bool share;
  const CopyBox(this.text, {super.key, this.share = false});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.fromLTRB(12, 8, 8, 8),
      decoration: BoxDecoration(color: s.soft, borderRadius: BorderRadius.circular(12), border: Border.all(color: s.line)),
      child: Row(children: [
        Expanded(child: SelectableText(text, textDirection: TextDirection.ltr, style: const TextStyle(fontFamily: 'monospace', fontSize: 13))),
        IconButton(tooltip: 'انسخ', icon: const Icon(Icons.copy_rounded, size: 20), onPressed: () => copyText(context, text)),
        if (share) IconButton(tooltip: 'شارك', icon: const Icon(Icons.ios_share_rounded, size: 20), onPressed: () => shareText(context, text)),
      ]),
    );
  }
}

/// go to another screen of the app (another folder's path from the routes table)
void goTo(BuildContext context, String path) => context.push(path);

/// «عندك تعديلات ماتحفظتش» (the web's leaveAsk, the CRO review 2026-12-03): true = save them, false = leave them, null = stay
Future<bool?> askLeave(BuildContext context, String body) {
  final s = Sb.of(context);
  return showDialog<bool>(
    context: context,
    builder: (c) => AlertDialog(
      title: const Text('عندك تعديلات ماتحفظتش', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
      content: Text(body, style: TextStyle(color: s.muted, height: 1.6)),
      actionsAlignment: MainAxisAlignment.start,
      actions: [
        FilledButton(onPressed: () => Navigator.pop(c, true), child: const Text('احفظها')),
        TextButton(onPressed: () => Navigator.pop(c, false), child: Text('سيبها', style: TextStyle(color: s.muted))),
      ],
    ),
  );
}
