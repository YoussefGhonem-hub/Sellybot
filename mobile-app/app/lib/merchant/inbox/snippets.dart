// «⚡ الردود الجاهزة» (inbox.html's snipDlg): replies written once and sent fast by typing «/» in the reply box.
//   GET ?action=snippets -> {snippets:[{id, title, body}]} (by title)
//   POST snippet-save {id (0 = new), title (40), body (1000)}  ·  snippet-delete {id}  (up to 100 per store)
// The manager shows them 10 a page (PagedRows, like the web's #snPg); a saved reply opens the page it landed on (the list goes by name).
import 'package:material_ui/material_ui.dart';

import '../../core/me.dart';
import '../../ui/kit.dart';
import 'common.dart';
import '../crm/paged_rows.dart';

/// the store's saved replies, asked once (per store) and again after they change
class InboxSnippets {
  InboxSnippets._();
  static List<Json>? _list;
  static int _for = -1;

  static List<Json>? get cached => _for == Me.I.id ? _list : null;

  static Future<List<Json>> load({bool fresh = false}) async {
    final have = cached;
    if (!fresh && have != null) return have;
    final store = Me.I.id;
    try {
      final l = (await inboxGet('snippets')).ls('snippets');
      _list = l;
      _for = store;
      return l;
    } catch (e) {
      final old = cached;
      if (old == null) rethrow;
      return old;
    }
  }

  /// the replies that match what's typed after «/» (the title or the words)
  static List<Json> match(List<Json> all, String q) => all.where((s) => q.isEmpty || s.s('title').contains(q) || s.s('body').contains(q)).take(20).toList();
}

/// the manager: the list with «تعديل» and «امسح», and a form to add or change one
Future<void> openSnippets(BuildContext context) => showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (_) => const _SnippetsSheet(),
    );

class _SnippetsSheet extends StatefulWidget {
  const _SnippetsSheet();
  @override
  State<_SnippetsSheet> createState() => _SnippetsSheetState();
}

class _SnippetsSheetState extends State<_SnippetsSheet> {
  final title = TextEditingController(), body = TextEditingController();
  List<Json>? list;
  Object? error;
  int editing = 0;
  final pager = GlobalKey<PagedRowsState<Json>>();

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    title.dispose();
    body.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    try {
      final l = await InboxSnippets.load(fresh: true);
      if (mounted) setState(() => list = l);
    } catch (e) {
      if (mounted) setState(() => error = e);
    }
  }

  void _edit(Json? s) => setState(() {
        editing = s?.i('id') ?? 0;
        title.text = s?.s('title') ?? '';
        body.text = s?.s('body') ?? '';
      });

  Future<void> _save() async {
    final id = editing, t = title.text.trim();
    await inboxPost('snippet-save', {'id': id, 'title': title.text, 'body': body.text});
    await _load();
    // the list goes by name: open the page the saved reply landed on
    final l = list ?? const <Json>[];
    pager.currentState?.show(l.indexWhere((x) => id != 0 ? x.i('id') == id : x.s('title') == t));
    _edit(null);
  }

  Future<void> _delete(Json s) async {
    final yes = await confirm(context, title: 'نمسح «${s.s('title')}»؟', ok: 'امسحه', cancel: 'سيبه', danger: true);
    if (!yes) return;
    try {
      await inboxPost('snippet-delete', {'id': s.i('id')});
      if (editing == s.i('id')) _edit(null);
      await _load();
    } catch (e) {
      if (mounted) toast(context, errText(e), error: true);
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = Sb.of(context);
    final l = list;
    return Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
      child: ConstrainedBox(
        constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(context).height * .88),
        child: ListView(shrinkWrap: true, padding: const EdgeInsets.fromLTRB(18, 0, 18, 18), children: [
          const Text('⚡ الردود الجاهزة', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          const SizedBox(height: 4),
          Text('ردود بتكتبها مرة، وتبعتها بسرعة: اكتب / في خانة الرد واختار.', style: TextStyle(color: s.muted, fontSize: 13.5, height: 1.5)),
          const SizedBox(height: 12),
          if (l == null && error == null) const Center(child: Padding(padding: EdgeInsets.all(18), child: CircularProgressIndicator())),
          if (l == null && error != null) Note(errText(error!), color: s.err),
          if (l != null && l.isEmpty) Text('لسه مفيش ردود. اكتب واحد تحت.', style: TextStyle(color: s.muted)),
          if (l != null && l.isNotEmpty)
            PagedRows<Json>(
              key: pager,
              items: l,
              idOf: (_) => 0,   // by name: a new one isn't always first, so the page stays (and _save opens its page)
              say: (n) => '${fmt(n)} رد',
              row: (context, x) => Padding(
                padding: const EdgeInsets.only(bottom: 8),
                child: CardBox(
                  padding: const EdgeInsets.fromLTRB(12, 8, 8, 8),
                  border: editing == x.i('id') ? s.brand : null,
                  child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(x.s('title'), style: const TextStyle(fontWeight: FontWeight.w700)),
                        Text(x.s('body'), maxLines: 4, overflow: TextOverflow.ellipsis, style: TextStyle(color: s.muted, fontSize: 12.5, height: 1.5)),
                      ]),
                    ),
                    TextButton(onPressed: () => _edit(x), child: const Text('تعديل')),
                    TextButton(onPressed: () => _delete(x), style: TextButton.styleFrom(foregroundColor: s.err), child: const Text('امسح')),
                  ]),
                ),
              ),
            ),
          const SizedBox(height: 8),
          TextField(controller: title, maxLength: 40, decoration: const InputDecoration(hintText: 'اسم الرد (مثلًا: الشحن)', counterText: '')),
          const SizedBox(height: 8),
          TextField(controller: body, maxLength: 1000, minLines: 3, maxLines: 6, keyboardType: TextInputType.multiline, decoration: const InputDecoration(hintText: 'الكلام اللي هيتبعت')),
          const SizedBox(height: 8),
          Row(children: [
            Expanded(child: BusyButton('حفظ', onPressed: _save, done: 'اتحفظ ✓', expand: true)),
            const SizedBox(width: 8),
            if (editing != 0) TextButton(onPressed: () => _edit(null), child: const Text('إلغاء')),
            OutlinedButton(onPressed: () => Navigator.pop(context), child: const Text('قفل')),
          ]),
        ]),
      ),
    );
  }
}
