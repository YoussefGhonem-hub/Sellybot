// Pieces of «سيرفر الواتساب» the kit doesn't have:
//   pickStore()    the store search sheet behind «خصّصه لمتجر» (the web's <select> of every store, as a search on a phone)
//   askTwoWays()   sb-dialog's SbDialog.ask with two answers and a way out («تحذف الرقم من السيرفر كمان؟»: yes / no / closed)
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

/// SbDialog.ask on the web: true = [ok], false = [no], null = closed without choosing (nothing happens then)
Future<bool?> askTwoWays(BuildContext context, {required String title, String? body, required String ok, required String no, bool danger = false}) {
  final s = Sb.of(context);
  return showDialog<bool>(
    context: context,
    builder: (c) => AlertDialog(
      title: Text(title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
      content: body == null ? null : Text(body, style: TextStyle(color: s.muted, height: 1.6)),
      actionsAlignment: MainAxisAlignment.start,
      actions: [
        FilledButton(style: danger ? FilledButton.styleFrom(backgroundColor: s.err) : null, onPressed: () => Navigator.pop(c, true), child: Text(ok)),
        OutlinedButton(onPressed: () => Navigator.pop(c, false), child: Text(no)),
        TextButton(onPressed: () => Navigator.pop(c), child: Text('إلغاء', style: TextStyle(color: s.muted))),
      ],
    ),
  );
}
