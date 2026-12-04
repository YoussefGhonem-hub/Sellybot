// Pieces of «سيرفر الواتساب» the kit doesn't have:
//   pickStore()    the store search sheet behind «خصّصه لمتجر» (the web's <select> of every store, as a search on a phone)
//   askTwoWays()   sb-dialog's SbDialog.ask with two answers and a way out («تحذف الرقم من السيرفر كمان؟»: yes / no / closed),
//                  with the WhatsApp message under the question when there is one («فك»: «شيله وابعت الرسالة» / «شيله من غير رسالة»)
//   showText()     sbAlert of a long text («اقرا الرسالة» in «📜 سجل الفك»)
//   PageNav        ‹ ١ ٢ … ٦ › and «١–١٠ من ٢٣ رقم» under a list the server gives 10 a page (the web's pgHtml)
//   waLocal()      2010xxxxxxxx → 010xxxxxxxx (the web's waLocal)
import 'package:material_ui/material_ui.dart';

import '../../ui/kit.dart';

/// The store to give a number to: every store from superadmin.ashx?action=stores, searched by name / link / email / phone,
/// each with what the WhatsApp page knows about it ([wa] = wa-admin.ashx's `stores`: service, instance).
/// The answer is the stores row with the WhatsApp row under 'wa' (null when the WhatsApp page doesn't list it). null = cancelled.
Future<Json?> pickStore(BuildContext context, {required List<Json> wa, int current = 0}) {
  return showModalBottomSheet<Json>(
    context: context,
    isScrollControlled: true,
    builder: (c) => Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.of(c).viewInsets.bottom),
      child: SizedBox(height: MediaQuery.of(c).size.height * .8, child: _StorePicker(wa: wa, current: current)),
    ),
  );
}

class _StorePicker extends StatefulWidget {
  final List<Json> wa;
  final int current;
  const _StorePicker({required this.wa, required this.current});
  @override
  State<_StorePicker> createState() => _StorePickerState();
}

class _StorePickerState extends State<_StorePicker> {
  late Future<List<Json>> all = _load();
  String q = '';

  Future<List<Json>> _load() async {
    final byId = {for (final w in widget.wa) w.i('id'): w};
    List<Json> list;
    try {
      list = (await Api.I.sa('stores')).ls('stores');
    } catch (_) {
      // the WhatsApp page's own list has every store too (id, name, slug): enough to pick from
      if (widget.wa.isEmpty) rethrow;
      list = widget.wa;
    }
    return [for (final x in list) {...x, 'wa': byId[x.i('id')]}];
  }

  bool _match(Json x) {
    if (q.isEmpty) return true;
    final t = q.toLowerCase();
    return [x.s('name'), x.s('slug'), x.s('email'), x.s('phone')].any((v) => v.toLowerCase().contains(t));
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return SafeArea(
      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        const Padding(
          padding: EdgeInsets.fromLTRB(20, 0, 20, 4),
          child: Text('خصّصه لمتجر', style: TextStyle(fontSize: 17, fontWeight: FontWeight.w700)),
        ),
        Padding(
          padding: const EdgeInsets.fromLTRB(20, 0, 20, 8),
          child: Text('صاحب المتجر هيلاقي الـ QR في لوحته ويمسحه منها.', style: TextStyle(color: s.muted, fontSize: 13)),
        ),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: 16),
          child: SearchBox(hint: 'دوّر باسم المتجر أو لينكه…', onChanged: (v) => setState(() => q = v)),
        ),
        const SizedBox(height: 6),
        Expanded(
          child: FutureBuilder<List<Json>>(
            future: all,
            builder: (c, snap) {
              if (snap.connectionState != ConnectionState.done) return const Center(child: CircularProgressIndicator());
              if (snap.hasError) return ErrorState(message: errText(snap.error!), onRetry: () => setState(() => all = _load()));
              final list = (snap.data ?? const <Json>[]).where(_match).toList();
              if (list.isEmpty) return ListView(children: const [EmptyState('مفيش متجر بالاسم ده.', icon: '🔎')]);
              return ListView.builder(
                itemCount: list.length,
                itemBuilder: (c, n) {
                  final x = list[n], w = x.mOrNull('wa'), id = x.i('id');
                  final sub = [
                    x.s('slug'),
                    if (w != null && w.s('instance').isNotEmpty && id != widget.current) 'معاه رقم',
                    if (w != null && !w.b('service')) 'من غير خدمة الواتساب',
                  ].where((t) => t.isNotEmpty).join(' · ');
                  return ListTile(
                    leading: Avatar(x.s('name'), size: 34),
                    title: Text(x.s('name')),
                    subtitle: sub.isEmpty ? null : Text(sub, style: TextStyle(color: s.muted, fontSize: 12.5)),
                    trailing: id == widget.current ? Icon(Icons.check_rounded, color: s.brand) : null,
                    onTap: () => Navigator.pop(c, x),
                  );
                },
              );
            },
          ),
        ),
      ]),
    );
  }
}

/// SbDialog.ask on the web: true = [ok], false = [no], null = closed without choosing (nothing happens then).
/// [quote]: a WhatsApp message shown as it will go, in its own box under [body] (the dialog scrolls when it's long).
Future<bool?> askTwoWays(BuildContext context, {required String title, String? body, String? quote, required String ok, required String no, bool danger = false}) {
  final s = Sb.of(context);
  return showDialog<bool>(
    context: context,
    builder: (c) => AlertDialog(
      title: Text(title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
      content: body == null && quote == null
          ? null
          : SingleChildScrollView(
              child: Column(mainAxisSize: MainAxisSize.min, crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                if (body != null) Text(body, style: TextStyle(color: s.muted, height: 1.6)),
                if (quote != null) ...[const SizedBox(height: 10), _Quote(quote)],
              ]),
            ),
      actionsAlignment: MainAxisAlignment.start,
      actions: [
        FilledButton(style: danger ? FilledButton.styleFrom(backgroundColor: s.err) : null, onPressed: () => Navigator.pop(c, true), child: Text(ok)),
        OutlinedButton(onPressed: () => Navigator.pop(c, false), child: Text(no)),
        TextButton(onPressed: () => Navigator.pop(c), child: Text('إلغاء', style: TextStyle(color: s.muted))),
      ],
    ),
  );
}

/// a WhatsApp message as it goes: a tinted box, the text as it is (its *bold* marks too), copyable
class _Quote extends StatelessWidget {
  final String text;
  const _Quote(this.text);
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(color: s.ok.withValues(alpha: .08), borderRadius: BorderRadius.circular(12), border: Border.all(color: s.ok.withValues(alpha: .3))),
      child: SelectableText(text, style: TextStyle(color: s.ink, height: 1.6, fontSize: 14)),
    );
  }
}

/// sbAlert of a long text: the title, the text in a box, «انسخها» and «تمام»
Future<void> showText(BuildContext context, {required String title, required String text}) {
  final s = Sb.of(context);
  return showDialog<void>(
    context: context,
    builder: (c) => AlertDialog(
      title: Text(title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
      content: SingleChildScrollView(child: _Quote(text)),
      actionsAlignment: MainAxisAlignment.start,
      actions: [
        FilledButton(onPressed: () => Navigator.pop(c), child: const Text('تمام')),
        TextButton(
          onPressed: () => copyText(c, text, 'اتنسخت ✅'),
          child: Text('انسخها', style: TextStyle(color: s.muted)),
        ),
      ],
    ),
  );
}

/// 2010xxxxxxxx → 010xxxxxxxx; any other number with a «+»; "" for none (the web's waLocal)
String waLocal(String n) => n.length == 12 && n.startsWith('201') ? '0${n.substring(2)}' : n.isEmpty ? '' : '+$n';

/// ‹ ١ ٢ … ٦ › and «١–١٠ من ٢٣ رقم» (the web's pgHtml / «المتاجر»' pager): the first, the last, one each side of [page], «…» in the gaps.
/// One page: only how many. [say] names a count («٢٣ رقم»).
class PageNav extends StatelessWidget {
  final int page, pages, total, per;
  final String Function(int n) say;
  final ValueChanged<int> onGo;
  const PageNav({super.key, required this.page, required this.pages, required this.total, required this.say, required this.onGo, this.per = 10});
  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    if (total <= 0) return const SizedBox.shrink();
    final from = (page - 1) * per + 1, to = page * per > total ? total : page * per;
    void go(int p) {
      if (p >= 1 && p <= pages && p != page) onGo(p);
    }

    final nums = <int>[];
    for (var p = 1; p <= pages; p++) {
      if (p == 1 || p == pages || (p - page).abs() <= 1) {
        nums.add(p);
      } else if (nums.isNotEmpty && nums.last != 0) {
        nums.add(0);
      }
    }
    Widget btn(Widget child, VoidCallback? on, {bool cur = false, String? tip}) {
      final b = SizedBox(
        width: 38,
        height: 38,
        child: TextButton(
          onPressed: on,
          style: TextButton.styleFrom(
            padding: EdgeInsets.zero,
            backgroundColor: cur ? s.brand : null,
            foregroundColor: cur ? Colors.white : s.ink,
            disabledForegroundColor: s.line,
            shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10), side: BorderSide(color: cur ? s.brand : s.line)),
          ),
          child: child,
        ),
      );
      return Padding(padding: const EdgeInsets.symmetric(horizontal: 2), child: tip == null ? b : Tooltip(message: tip, child: b));
    }

    return Padding(
      padding: const EdgeInsets.only(top: 4),
      child: Column(children: [
        if (pages > 1)
          Wrap(alignment: WrapAlignment.center, runSpacing: 4, children: [
            btn(const Icon(Icons.chevron_right_rounded), page > 1 ? () => go(page - 1) : null, tip: 'السابق'),
            for (final p in nums)
              p == 0
                  ? SizedBox(width: 22, height: 38, child: Center(child: Text('…', style: TextStyle(color: s.muted))))
                  : btn(Text(fmt(p), style: const TextStyle(fontWeight: FontWeight.w700)), () => go(p), cur: p == page),
            btn(const Icon(Icons.chevron_left_rounded), page < pages ? () => go(page + 1) : null, tip: 'التالي'),
          ]),
        const SizedBox(height: 6),
        Text(pages > 1 ? '${fmt(from)}–${fmt(to)} من ${say(total)}' : say(total), style: TextStyle(color: s.muted, fontSize: 12.5)),
      ]),
    );
  }
}

/// a small count on a tab, in the brand colour (a red CountDot would read as something wrong)
class TabCount extends StatelessWidget {
  final int n;
  const TabCount(this.n, {super.key});
  @override
  Widget build(BuildContext context) {
    if (n <= 0) return const SizedBox.shrink();
    return Container(
      constraints: const BoxConstraints(minWidth: 20),
      margin: const EdgeInsetsDirectional.only(start: 6),
      padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 1),
      decoration: BoxDecoration(color: Sb.of(context).brand, borderRadius: BorderRadius.circular(999)),
      child: Text(fmt(n), textAlign: TextAlign.center, style: const TextStyle(color: Colors.white, fontSize: 12, fontWeight: FontWeight.w700)),
    );
  }
}
