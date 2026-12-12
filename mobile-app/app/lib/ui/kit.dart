// The pieces every admin screen is made of (the web's cards, pills, chips, sb-dialog, toasts), so they all look and behave alike.
//   LoadView      loading / error with «جرّب تاني» / pull to refresh around one request
//   SbPage        a screen: title, actions, a list of children with the right padding
//   CardBox, Section, Expand, InfoRow, Kpi, KpiGrid, Pill, Chips, SearchBox, UsageBar, EmptyState, Note, Avatar
//   toast(), confirm(), prompt(), pickFrom(), BusyButton (shows the server's message itself when it fails)
//   openUrl(), openWhatsApp(), copyText()
import 'dart:async';

import 'package:flutter/services.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:url_launcher/url_launcher.dart';

import '../core/api.dart';
import '../core/fmt.dart';
import '../core/json.dart';
import '../core/me.dart';
import '../core/theme.dart';
import 'bell.dart' show NotifBell;
import 'reels.dart' show ReelButton;
import 'guide.dart' show GuideButton, LockBody, lockedRoute;

export '../core/api.dart' show Api, ApiError;
export '../core/fmt.dart';
export '../core/json.dart';
export '../core/theme.dart' show Sb, BackBadge;
export 'bell.dart' show NotifBell;

// ---------- messages ----------
void toast(BuildContext context, String msg, {bool error = false}) {
  final m = ScaffoldMessenger.maybeOf(context);
  if (m == null) return;
  final s = Sb.of(context);
  m.hideCurrentSnackBar();
  m.showSnackBar(SnackBar(
    content: Text(msg),
    backgroundColor: error ? s.err : s.side,
    duration: Duration(milliseconds: error ? 4500 : 2600),
  ));
}

/// a plan decision (PlanTell.cs on the server): the owner gets a WhatsApp message from Sellybot's number; [why] = why it can't go ('' = it goes)
void waToast(BuildContext context, String msg, String why) => why.isEmpty
    ? toast(context, '$msg · وصاحب المتجر هتوصله رسالة على الواتساب')
    : toast(context, '$msg، بس رسالة الواتساب مش هتوصل لصاحب المتجر: $why', error: true);

String errText(Object e) => e is ApiError ? e.message : ApiError.fallback;

/// sb-dialog's sbConfirm: a title, a line or two, a clear button (red when [danger]). true = yes.
Future<bool> confirm(BuildContext context, {required String title, String? body, String ok = 'تمام', String cancel = 'إلغاء', bool danger = false}) async {
  final s = Sb.of(context);
  final r = await showDialog<bool>(
    context: context,
    builder: (c) => AlertDialog(
      title: Text(title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
      content: body == null ? null : Text(body, style: TextStyle(color: s.muted, height: 1.6)),
      actionsAlignment: MainAxisAlignment.start,
      actions: [
        FilledButton(style: danger ? FilledButton.styleFrom(backgroundColor: s.err) : null, onPressed: () => Navigator.pop(c, true), child: Text(ok)),
        TextButton(onPressed: () => Navigator.pop(c, false), child: Text(cancel, style: TextStyle(color: s.muted))),
      ],
    ),
  );
  return r == true;
}

/// sbPrompt: one field. null = cancelled. [required] keeps the button off until something is typed.
Future<String?> prompt(BuildContext context,
    {required String title, String? body, String label = '', String initial = '', String hint = '', String ok = 'تمام', bool multiline = false, bool required = false, bool danger = false, TextInputType? keyboard, int? maxLength}) {
  return showDialog<String>(
    context: context,
    builder: (c) => _PromptDialog(title: title, body: body, label: label, initial: initial, hint: hint, ok: ok, multiline: multiline, required: required, danger: danger, keyboard: keyboard, maxLength: maxLength),
  );
}

class _PromptDialog extends StatefulWidget {
  final String title, label, initial, hint, ok;
  final String? body;
  final bool multiline, required, danger;
  final TextInputType? keyboard;
  final int? maxLength;
  const _PromptDialog({required this.title, this.body, required this.label, required this.initial, required this.hint, required this.ok, required this.multiline, required this.required, required this.danger, this.keyboard, this.maxLength});
  @override
  State<_PromptDialog> createState() => _PromptDialogState();
}

class _PromptDialogState extends State<_PromptDialog> {
  late final c = TextEditingController(text: widget.initial);
  @override
  void dispose() {
    c.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final can = !widget.required || c.text.trim().isNotEmpty;
    return AlertDialog(
      title: Text(widget.title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
      content: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.start, children: [
        if (widget.body != null) Padding(padding: const EdgeInsets.only(bottom: 12), child: Text(widget.body!, style: TextStyle(color: s.muted, height: 1.6))),
        TextField(
          controller: c,
          autofocus: true,
          minLines: widget.multiline ? 3 : 1,
          maxLines: widget.multiline ? 6 : 1,
          maxLength: widget.maxLength,
          keyboardType: widget.keyboard ?? (widget.multiline ? TextInputType.multiline : TextInputType.text),
          decoration: InputDecoration(labelText: widget.label.isEmpty ? null : widget.label, hintText: widget.hint.isEmpty ? null : widget.hint),
          onChanged: (_) => setState(() {}),
        ),
      ]),
      actionsAlignment: MainAxisAlignment.start,
      actions: [
        FilledButton(style: widget.danger ? FilledButton.styleFrom(backgroundColor: s.err) : null, onPressed: can ? () => Navigator.pop(context, c.text.trim()) : null, child: Text(widget.ok)),
        TextButton(onPressed: () => Navigator.pop(context), child: Text('إلغاء', style: TextStyle(color: s.muted))),
      ],
    );
  }
}

/// a bottom sheet list to pick one of [items]; null = cancelled
Future<T?> pickFrom<T>(BuildContext context, {required String title, required List<T> items, required String Function(T) label, String Function(T)? sub, T? selected}) {
  return showModalBottomSheet<T>(
    context: context,
    isScrollControlled: true,
    builder: (c) => SafeArea(
      child: ConstrainedBox(
        constraints: BoxConstraints(maxHeight: MediaQuery.of(c).size.height * .75),
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          Padding(padding: const EdgeInsets.fromLTRB(20, 0, 20, 8), child: Align(alignment: AlignmentDirectional.centerStart, child: Text(title, style: Theme.of(c).textTheme.titleMedium))),
          Flexible(
            child: ListView(shrinkWrap: true, children: [
              for (final it in items)
                ListTile(
                  title: Text(label(it)),
                  subtitle: sub == null ? null : Text(sub(it)),
                  trailing: it == selected ? Icon(Icons.check_rounded, color: Sb.of(c).brand) : null,
                  onTap: () => Navigator.pop(c, it),
                ),
            ]),
          ),
        ]),
      ),
    ),
  );
}

// ---------- links ----------
Future<void> openUrl(BuildContext context, String url) async {
  final ok = await launchUrl(Uri.parse(url), mode: LaunchMode.externalApplication).catchError((_) => false);
  if (!ok && context.mounted) toast(context, 'مقدرتش أفتح اللينك.', error: true);
}

/// 01041775955 -> wa.me/201041775955
String waNumber(String local) {
  var d = local.replaceAll(RegExp(r'\D'), '');
  if (d.startsWith('00')) d = d.substring(2);
  if (d.length == 11 && d.startsWith('01')) d = '2$d';
  return d;
}

Future<void> openWhatsApp(BuildContext context, String phone, [String text = '']) =>
    openUrl(context, 'https://wa.me/${waNumber(phone)}${text.isEmpty ? '' : '?text=${Uri.encodeComponent(text)}'}');

Future<void> copyText(BuildContext context, String text, [String done = 'اتنسخ ✅']) async {
  await Clipboard.setData(ClipboardData(text: text));
  if (context.mounted) toast(context, done);
}

// ---------- loading ----------
/// One request around a screen: a spinner first, the error with «جرّب تاني», pull down to load again.
/// [builder] gets the data and reload(). Keep a `GlobalKey<LoadViewState>` to reload from outside (after an action).
class LoadView<T> extends StatefulWidget {
  final Future<T> Function() load;
  final Widget Function(BuildContext context, T data, Future<void> Function() reload) builder;
  /// a scrollable child gets pull-to-refresh; set false for a child that is not scrollable
  final bool refresh;
  const LoadView({super.key, required this.load, required this.builder, this.refresh = true});
  @override
  State<LoadView<T>> createState() => LoadViewState<T>();
}

class LoadViewState<T> extends State<LoadView<T>> {
  T? data;
  Object? error;
  bool loading = true;

  @override
  void initState() {
    super.initState();
    reload();
  }

  Future<void> reload() async {
    if (mounted && data == null) setState(() => loading = true);
    try {
      final d = await widget.load();
      if (!mounted) return;
      setState(() {
        data = d;
        error = null;
        loading = false;
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        error = e;
        loading = false;
      });
      if (data != null) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    if (data == null && loading) return const Center(child: Padding(padding: EdgeInsets.all(40), child: CircularProgressIndicator()));
    if (data == null) {
      return ErrorState(message: errText(error ?? ''), onRetry: reload);
    }
    final child = widget.builder(context, data as T, reload);
    if (!widget.refresh) return child;
    return RefreshIndicator(onRefresh: reload, child: child);
  }
}

class ErrorState extends StatelessWidget {
  final String message;
  final VoidCallback onRetry;
  const ErrorState({super.key, required this.message, required this.onRetry});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return ListView(padding: const EdgeInsets.all(32), children: [
      const SizedBox(height: 40),
      Icon(Icons.cloud_off_rounded, size: 46, color: s.muted),
      const SizedBox(height: 14),
      Text(message, textAlign: TextAlign.center, style: TextStyle(color: s.ink, fontSize: 15.5)),
      const SizedBox(height: 18),
      Center(child: OutlinedButton.icon(onPressed: onRetry, icon: const Icon(Icons.refresh_rounded), label: const Text('جرّب تاني'))),
    ]);
  }
}

class EmptyState extends StatelessWidget {
  final String text;
  final String icon;
  final Widget? action;
  const EmptyState(this.text, {super.key, this.icon = '📭', this.action});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 36, horizontal: 24),
      child: Column(children: [
        Text(icon, style: const TextStyle(fontSize: 38)),
        const SizedBox(height: 10),
        Text(text, textAlign: TextAlign.center, style: TextStyle(color: s.muted, fontSize: 15)),
        if (action != null) ...[const SizedBox(height: 14), action!],
      ]),
    );
  }
}

// ---------- layout ----------
/// the back of a tab of the bar (ui/shell.dart TabBack): a screen with it is a tab, and gets the 🔔
abstract interface class TabRoot {}

/// A plain screen: an app bar and a padded scrolling list. Wrap the list in LoadView for screens that load.
class SbPage extends StatelessWidget {
  final String title;
  final List<Widget> actions;
  final Widget body;
  final Widget? fab;
  final PreferredSizeWidget? bottom;
  final Widget? leading;   // a tab's back (ui/shell.dart TabBack); a screen opened on top gets its back by itself
  /// the 🔔 (ui/bell.dart) at the end of the bar; null = only on a tab of the bar (its leading is a TabRoot)
  final bool? bell;
  const SbPage({super.key, required this.title, required this.body, this.actions = const [], this.fab, this.bottom, this.leading, this.bell});
  @override
  Widget build(BuildContext context) {
    String? route;
    try {
      route = GoRouterState.of(context).fullPath;
    } catch (_) {}
    final top = bell ?? leading is TabRoot;
    // a closed account (me.lock): LockBody instead of the screen, but for the plan, support and the account (ui/guide.dart)
    return ValueListenableBuilder<Json>(
      valueListenable: Me.I,
      builder: (context, _, _) {
        final shut = lockedRoute(route);
        return Scaffold(
          appBar: AppBar(leading: leading, title: Text(title), actions: [
            if (!shut) const ReelButton(),
            if (!shut) ...actions,
            if (top) ...[const GuideButton(), const NotifBell()],   // 🧭 «ابدأ هنا» next to the 🔔
          ], bottom: shut ? null : bottom),
          floatingActionButton: shut ? null : fab,
          body: SafeArea(top: false, child: shut ? const LockBody() : _withConflicts(route, body)),
        );
      },
    );
  }

  // «⚠️ حاجات مكتوبة بطريقتين» (DataConflicts.cs, me.conflicts): the web's cfBanner on every merchant screen but «علّم مساعدك» itself,
  // where its card is (merchant/channels/data_screen.dart ConflictsCard)
  static Widget _withConflicts(String? route, Widget body) {
    final n = Me.I.value.i('conflicts');
    if (n <= 0 || route == null || !route.startsWith('/m/') || route.startsWith('/m/data')) return body;
    return Column(children: [ConflictStrip(n), Expanded(child: body)]);
  }
}

/// 1 حاجة متناقضة, 2 حاجتين متناقضين, 3–10 «N حاجات متناقضة», 11+ «N حاجة متناقضة» (the web's cfMany, DataConflicts.cs Many)
String conflictsMany(int n) => n == 1 ? 'حاجة متناقضة' : n == 2 ? 'حاجتين متناقضين' : n <= 10 ? '${fmt(n)} حاجات متناقضة' : '${fmt(n)} حاجة متناقضة';

/// the strip on top of a merchant screen while the store's data says something two ways; a tap opens «علّم مساعدك»
class ConflictStrip extends StatelessWidget {
  final int n;
  const ConflictStrip(this.n, {super.key});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Material(
      color: s.warn.withValues(alpha: .12),
      child: InkWell(
        onTap: () => context.push('/m/data'),
        child: Container(
          padding: const EdgeInsets.fromLTRB(14, 10, 14, 10),
          decoration: BoxDecoration(border: Border(bottom: BorderSide(color: s.warn.withValues(alpha: .35)))),
          child: Row(children: [
            const Text('⚠️', style: TextStyle(fontSize: 18)),
            const SizedBox(width: 10),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text('داتا متجرك فيها ${conflictsMany(n)}، والمساعد ممكن يرد غلط على زباينك', style: TextStyle(color: s.ink, fontWeight: FontWeight.w700, fontSize: 13.5, height: 1.45)),
                Text('لحد ما تقول الصح، المساعد بيقول للزبون إنه هيتأكدله منك.', style: TextStyle(color: s.muted, fontSize: 12, height: 1.4)),
              ]),
            ),
            const SizedBox(width: 8),
            Text('صلّحها', style: TextStyle(color: s.brand, fontWeight: FontWeight.w700, fontSize: 13)),
          ]),
        ),
      ),
    );
  }
}

/// the padded list most screens are (16 px sides, 12 px between items, room at the bottom)
class Items extends StatelessWidget {
  final List<Widget> children;
  final EdgeInsetsGeometry? padding;
  const Items(this.children, {super.key, this.padding});
  @override
  Widget build(BuildContext context) => ListView.separated(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: padding ?? const EdgeInsets.fromLTRB(16, 8, 16, 96),
        itemCount: children.length,
        separatorBuilder: (_, _) => const SizedBox(height: 12),
        itemBuilder: (_, i) => children[i],
      );
}

class CardBox extends StatelessWidget {
  final Widget child;
  final VoidCallback? onTap;
  final EdgeInsetsGeometry padding;
  final Color? color, border;
  const CardBox({super.key, required this.child, this.onTap, this.padding = const EdgeInsets.all(14), this.color, this.border});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Material(
      color: color ?? s.card,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16), side: BorderSide(color: border ?? s.line)),
      clipBehavior: Clip.antiAlias,
      child: InkWell(onTap: onTap, child: Padding(padding: padding, child: child)),
    );
  }
}

/// a titled group of rows/cards ("آخر الاشتراكات", "تشغيل المتاجر")
class Section extends StatelessWidget {
  final String title;
  final String? sub;
  final Widget? trailing;
  final List<Widget> children;
  const Section({super.key, required this.title, this.sub, this.trailing, required this.children});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
      Padding(
        padding: const EdgeInsets.only(bottom: 8, top: 4),
        child: Row(children: [
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(title, style: const TextStyle(fontSize: 16.5, fontWeight: FontWeight.w700)),
              if (sub != null) Text(sub!, style: TextStyle(color: s.muted, fontSize: 13)),
            ]),
          ),
          if (trailing != null) trailing!,
        ]),
      ),
      ...[for (var i = 0; i < children.length; i++) ...[if (i > 0) const SizedBox(height: 10), children[i]]],
    ]);
  }
}

/// a card that opens and closes (the web's long cards split into parts)
class Expand extends StatefulWidget {
  final String title;
  final String? sub;
  final Widget child;
  final bool open;
  final Widget? trailing;
  const Expand({super.key, required this.title, required this.child, this.sub, this.open = false, this.trailing});
  @override
  State<Expand> createState() => _ExpandState();
}

class _ExpandState extends State<Expand> {
  late bool open = widget.open;
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      padding: EdgeInsets.zero,
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        InkWell(
          onTap: () => setState(() => open = !open),
          child: Padding(
            padding: const EdgeInsets.fromLTRB(14, 12, 10, 12),
            child: Row(children: [
              Expanded(
                child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                  Text(widget.title, style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 15)),
                  if (widget.sub != null) Text(widget.sub!, style: TextStyle(color: s.muted, fontSize: 13)),
                ]),
              ),
              if (widget.trailing != null) widget.trailing!,
              AnimatedRotation(turns: open ? .5 : 0, duration: const Duration(milliseconds: 200), child: Icon(Icons.expand_more_rounded, color: s.muted)),
            ]),
          ),
        ),
        AnimatedCrossFade(
          duration: const Duration(milliseconds: 200),
          crossFadeState: open ? CrossFadeState.showSecond : CrossFadeState.showFirst,
          firstChild: const SizedBox(width: double.infinity),
          secondChild: Padding(padding: const EdgeInsets.fromLTRB(14, 0, 14, 14), child: widget.child),
        ),
      ]),
    );
  }
}

/// "label ........ value" (value may be a widget)
class InfoRow extends StatelessWidget {
  final String label;
  final String? value;
  final Widget? child;
  final bool bold;
  const InfoRow(this.label, {super.key, this.value, this.child, this.bold = false});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Expanded(flex: 4, child: Text(label, style: TextStyle(color: s.muted, fontSize: 14))),
        const SizedBox(width: 10),
        Expanded(
          flex: 6,
          child: Align(
            alignment: AlignmentDirectional.centerEnd,
            child: child ?? Text(value ?? '—', textAlign: TextAlign.end, style: TextStyle(fontSize: 14.5, fontWeight: bold ? FontWeight.w700 : FontWeight.w500)),
          ),
        ),
      ]),
    );
  }
}

/// a KPI tile: icon, big value, label, a small line under it
class Kpi extends StatelessWidget {
  final String label, value;
  final String? sub, icon;
  final Color? color;
  final VoidCallback? onTap;
  const Kpi({super.key, required this.label, required this.value, this.sub, this.icon, this.color, this.onTap});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return CardBox(
      onTap: onTap,
      padding: const EdgeInsets.all(12),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
        Row(children: [
          if (icon != null) Text(icon!, style: const TextStyle(fontSize: 16)),
          if (icon != null) const SizedBox(width: 6),
          Expanded(child: Text(label, maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.3))),
        ]),
        const SizedBox(height: 6),
        FittedBox(
          fit: BoxFit.scaleDown,
          alignment: AlignmentDirectional.centerStart,
          child: Text(value, style: TextStyle(fontSize: 21, fontWeight: FontWeight.w700, color: color ?? s.ink)),
        ),
        if (sub != null) Text(sub!, maxLines: 2, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12, height: 1.3)),
      ]),
    );
  }
}

/// KPIs two per row on a phone, more on a wide screen
class KpiGrid extends StatelessWidget {
  final List<Widget> children;
  const KpiGrid(this.children, {super.key});
  @override
  Widget build(BuildContext context) => LayoutBuilder(builder: (c, box) {
        final cols = box.maxWidth > 900 ? 4 : box.maxWidth > 560 ? 3 : 2;
        final w = (box.maxWidth - (cols - 1) * 10) / cols;
        return Wrap(spacing: 10, runSpacing: 10, children: [for (final k in children) SizedBox(width: w, child: k)]);
      });
}

/// a small rounded label ("مشترك", "⭐ الأكثر طلبًا")
class Pill extends StatelessWidget {
  final String text;
  final Color? color;
  final bool solid;
  const Pill(this.text, {super.key, this.color, this.solid = false});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final c = color ?? s.muted;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 2.5),
      decoration: BoxDecoration(color: solid ? c : c.withValues(alpha: .13), borderRadius: BorderRadius.circular(999)),
      child: Text(text, style: TextStyle(fontSize: 12.5, fontWeight: FontWeight.w600, color: solid ? Colors.white : c, height: 1.4)),
    );
  }
}

/// a red count ("3") for tabs and menu rows; nothing when 0
class CountDot extends StatelessWidget {
  final int n;
  const CountDot(this.n, {super.key});
  @override
  Widget build(BuildContext context) {
    if (n <= 0) return const SizedBox.shrink();
    return Container(
      constraints: const BoxConstraints(minWidth: 20),
      padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 1),
      decoration: BoxDecoration(color: Sb.of(context).err, borderRadius: BorderRadius.circular(999)),
      child: Text(fmt(n), textAlign: TextAlign.center, style: const TextStyle(color: Colors.white, fontSize: 12, fontWeight: FontWeight.w700)),
    );
  }
}

/// one choice of a few, as chips in a row that scrolls ("محتاجة مراجعة ٣ · اتوافق عليها · الكل")
class Chips<T> extends StatelessWidget {
  final List<T> values;
  final T selected;
  final String Function(T) label;
  final int Function(T)? count;
  final ValueChanged<T> onSelect;
  const Chips({super.key, required this.values, required this.selected, required this.label, required this.onSelect, this.count});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SingleChildScrollView(
      scrollDirection: Axis.horizontal,
      padding: const EdgeInsets.symmetric(horizontal: 16),
      child: Row(children: [
        for (final v in values)
          Padding(
            padding: const EdgeInsetsDirectional.only(end: 8),
            child: ChoiceChip(
              selected: v == selected,
              showCheckmark: false,
              onSelected: (_) => onSelect(v),
              label: Text(count != null && count!(v) > 0 ? '${label(v)} ${fmt(count!(v))}' : label(v),
                  style: TextStyle(fontWeight: v == selected ? FontWeight.w700 : FontWeight.w500, color: v == selected ? s.brand : s.ink)),
            ),
          ),
      ]),
    );
  }
}

/// a search field that waits until the admin stops typing ([delay])
class SearchBox extends StatefulWidget {
  final String hint;
  final ValueChanged<String> onChanged;
  final Duration delay;
  final String initial;
  const SearchBox({super.key, required this.onChanged, this.hint = 'دوّر…', this.delay = const Duration(milliseconds: 300), this.initial = ''});
  @override
  State<SearchBox> createState() => _SearchBoxState();
}

class _SearchBoxState extends State<SearchBox> {
  late final c = TextEditingController(text: widget.initial);
  Timer? t;
  @override
  void dispose() {
    t?.cancel();
    c.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => TextField(
        controller: c,
        textInputAction: TextInputAction.search,
        decoration: InputDecoration(
          hintText: widget.hint,
          prefixIcon: const Icon(Icons.search_rounded),
          suffixIcon: c.text.isEmpty
              ? null
              : IconButton(
                  icon: const Icon(Icons.close_rounded),
                  onPressed: () {
                    c.clear();
                    setState(() {});
                    widget.onChanged('');
                  }),
        ),
        onChanged: (v) {
          setState(() {});
          t?.cancel();
          t = Timer(widget.delay, () => widget.onChanged(v.trim()));
        },
      );
}

/// usage bar 0..100 (red from 85 like the web, orange from 60)
class UsageBar extends StatelessWidget {
  final double pct;
  final double height;
  const UsageBar(this.pct, {super.key, this.height = 7});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final p = pct.clamp(0, 100) / 100;
    final c = pct >= 85 ? s.err : pct >= 60 ? s.warn : s.ok;
    return ClipRRect(
      borderRadius: BorderRadius.circular(99),
      child: LinearProgressIndicator(value: p.toDouble(), minHeight: height, color: c, backgroundColor: s.line),
    );
  }
}

/// a coloured note box (the web's .warn-bar / hints)
class Note extends StatelessWidget {
  final String text;
  final Color? color;
  final String? icon;
  final Widget? action;
  const Note(this.text, {super.key, this.color, this.icon, this.action});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final c = color ?? s.info;
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(color: c.withValues(alpha: .10), borderRadius: BorderRadius.circular(14), border: Border.all(color: c.withValues(alpha: .35))),
      child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
        if (icon != null) Padding(padding: const EdgeInsetsDirectional.only(end: 8), child: Text(icon!, style: const TextStyle(fontSize: 16))),
        Expanded(child: Text(text, style: TextStyle(color: s.ink, height: 1.55, fontSize: 14))),
        if (action != null) action!,
      ]),
    );
  }
}

class Avatar extends StatelessWidget {
  final String name;
  final double size;
  const Avatar(this.name, {super.key, this.size = 38});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      width: size,
      height: size,
      alignment: Alignment.center,
      decoration: BoxDecoration(gradient: s.grad, shape: BoxShape.circle),
      child: Text(initial(name), style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: size * .42)),
    );
  }
}

/// A button that runs [onPressed] with a spinner, and shows the server's message itself if it fails.
/// [done] is shown as a toast when it works (null = nothing).
class BusyButton extends StatefulWidget {
  final String label;
  final Future<void> Function() onPressed;
  final String? done;
  final IconData? icon;
  final bool danger, ghost, expand;
  const BusyButton(this.label, {super.key, required this.onPressed, this.done, this.icon, this.danger = false, this.ghost = false, this.expand = false});
  @override
  State<BusyButton> createState() => _BusyButtonState();
}

class _BusyButtonState extends State<BusyButton> {
  bool busy = false;
  Future<void> run() async {
    setState(() => busy = true);
    try {
      await widget.onPressed();
      if (mounted && widget.done != null) toast(context, widget.done!);
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    } finally {
      if (mounted) setState(() => busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final kid = busy
        ? SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.4, color: widget.ghost ? s.brand : Colors.white))
        : Row(mainAxisSize: MainAxisSize.min, children: [
            if (widget.icon != null) ...[Icon(widget.icon, size: 19), const SizedBox(width: 6)],
            Flexible(child: Text(widget.label, overflow: TextOverflow.ellipsis)),
          ]);
    final b = widget.ghost
        ? OutlinedButton(onPressed: busy ? null : run, style: widget.danger ? OutlinedButton.styleFrom(foregroundColor: s.err, side: BorderSide(color: s.err.withValues(alpha: .5))) : null, child: kid)
        : FilledButton(onPressed: busy ? null : run, style: widget.danger ? FilledButton.styleFrom(backgroundColor: s.err) : null, child: kid);
    return widget.expand ? SizedBox(width: double.infinity, child: b) : b;
  }
}

/// a labelled text field for forms
class Field extends StatelessWidget {
  final TextEditingController controller;
  final String label;
  final String? hint, helper, suffix;
  final TextInputType? keyboard;
  final bool multiline, obscure, enabled;
  final int? maxLength;
  final ValueChanged<String>? onChanged;
  final TextDirection? dir;
  const Field(this.controller, this.label, {super.key, this.hint, this.helper, this.suffix, this.keyboard, this.multiline = false, this.obscure = false, this.enabled = true, this.maxLength, this.onChanged, this.dir});
  @override
  Widget build(BuildContext context) => TextField(
        controller: controller,
        enabled: enabled,
        obscureText: obscure,
        maxLength: maxLength,
        textDirection: dir,
        minLines: multiline ? 3 : 1,
        maxLines: multiline ? 8 : 1,
        keyboardType: keyboard ?? (multiline ? TextInputType.multiline : null),
        onChanged: onChanged,
        decoration: InputDecoration(labelText: label, hintText: hint, helperText: helper, helperMaxLines: 3, suffixText: suffix),
      );
}

/// a switch row with a title and a line under it
class SwitchRow extends StatelessWidget {
  final String title;
  final String? sub;
  final bool value;
  final ValueChanged<bool>? onChanged;
  const SwitchRow({super.key, required this.title, this.sub, required this.value, this.onChanged});
  @override
  Widget build(BuildContext context) => SwitchListTile(
        contentPadding: EdgeInsets.zero,
        title: Text(title, style: const TextStyle(fontWeight: FontWeight.w500)),
        subtitle: sub == null ? null : Text(sub!, style: TextStyle(color: Sb.of(context).muted, fontSize: 13)),
        value: value,
        onChanged: onChanged,
      );
}
